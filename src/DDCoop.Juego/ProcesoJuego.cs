using System.Runtime.InteropServices;
using System.Text;

namespace DDCoop.Juego;

/// <summary>
/// Lanza y maneja el proceso del juego. La primera ventana se muestra SIN activarse: con Process.Start no se puede
/// (no deja poner wShowWindow), asi que se usa CreateProcessW por P/Invoke con STARTUPINFO.wShowWindow =
/// SW_SHOWNOACTIVATE. Directorio de trabajo = raiz espejo; entorno con USERPROFILE cambiado solo para este
/// proceso (asi las partidas van a la carpeta de usuario propia). Cierre SIEMPRE normal (WM_CLOSE y esperar);
/// nunca se mata un proceso (regla dura del proyecto). Porte de lab.py cmd_lanzar + ventana_de + cmd_cerrar.
/// </summary>
public sealed class ProcesoJuego : IDisposable
{
    private const uint CreateUnicodeEnvironment = 0x00000400;
    private const int StartfUseShowWindow = 0x00000001;
    private const short SwShowNoActivate = 4;

    private nint _hProceso;
    private bool _cerrado;

    public uint Pid { get; private set; }

    private ProcesoJuego() { }

    /// <summary>
    /// Lanza `ejecutable` con directorio de trabajo `directorioTrabajo`, los argumentos dados y, si se pasa,
    /// `userProfile` como variable USERPROFILE (y cualquier `entornoExtra`). Si `activarVentana` es false (lo
    /// normal), la primera ventana sale sin robar el foco.
    /// </summary>
    public static ProcesoJuego Lanzar(string ejecutable, string directorioTrabajo, IEnumerable<string> argumentos,
        string? userProfile = null, bool activarVentana = false, IReadOnlyDictionary<string, string>? entornoExtra = null)
    {
        if (!File.Exists(ejecutable)) throw new FalloNativo("no existe el ejecutable: " + ejecutable);
        if (userProfile != null)
        {
            // El perfil propio solo aisla si Windows saca Documentos de %USERPROFILE% (Instalacion.DocumentosSiguenAlPerfil).
            var (sigue, valor) = Instalacion.DocumentosSiguenAlPerfil();
            if (!sigue)
                throw new FalloNativo("no lanzo el juego: la carpeta Documentos de este usuario esta fijada en «" + valor +
                    "» (movida a OneDrive o a otro disco) y el juego guardaria en las partidas REALES en vez de en el " +
                    "perfil cooperativo. Hay que devolver Documentos a su sitio de fabrica o usar otro usuario de Windows.");
        }
        string lineaOrden = ComponerLinea(ejecutable, argumentos);

        var arranque = new Nativo.STARTUPINFO { cb = Marshal.SizeOf<Nativo.STARTUPINFO>() };
        if (!activarVentana) { arranque.dwFlags = StartfUseShowWindow; arranque.wShowWindow = SwShowNoActivate; }

        uint banderas = 0;
        nint bloqueEntorno = 0;
        var entorno = ConstruirEntorno(userProfile, entornoExtra);
        if (entorno != null) { bloqueEntorno = ReservarEntorno(entorno); banderas |= CreateUnicodeEnvironment; }

        try
        {
            if (!Nativo.CreateProcessW(null, lineaOrden, 0, 0, false, banderas, bloqueEntorno, directorioTrabajo,
                    ref arranque, out var info))
                throw new FalloNativo($"CreateProcessW fallo (error {Marshal.GetLastWin32Error()})");
            Nativo.CloseHandle(info.hThread);
            return new ProcesoJuego { _hProceso = info.hProcess, Pid = info.dwProcessId };
        }
        finally { if (bloqueEntorno != 0) Marshal.FreeHGlobal(bloqueEntorno); }
    }

    /// <summary>¿El proceso sigue vivo?</summary>
    public bool Vive => Nativo.Vivo(Pid);

    /// <summary>La ventana principal del juego (la de SDL), o 0 si aun no la hay.</summary>
    public nint VentanaPrincipal() => Nativo.VentanaDe(Pid);

    /// <summary>Espera hasta `plazoMs` a que el proceso saque su ventana principal. Devuelve el hwnd o 0.</summary>
    public nint EsperarVentana(int plazoMs = 60000)
    {
        var reloj = System.Diagnostics.Stopwatch.StartNew();
        while (reloj.ElapsedMilliseconds < plazoMs)
        {
            if (!Vive) throw new FalloNativo("el proceso termino antes de sacar ventana");
            nint hwnd = VentanaPrincipal();
            if (hwnd != 0) return hwnd;
            Thread.Sleep(100);
        }
        return 0;
    }

    /// <summary>Cierre NORMAL: manda WM_CLOSE a la ventana principal y espera a que el proceso muera. Nunca lo
    /// mata. Devuelve true si murio dentro del plazo.</summary>
    public bool CierreNormal(int plazoMs = 20000)
    {
        nint hwnd = VentanaPrincipal();
        if (hwnd != 0) Nativo.PostMessageW(hwnd, Nativo.WmClose, 0, 0);
        var reloj = System.Diagnostics.Stopwatch.StartNew();
        while (reloj.ElapsedMilliseconds < plazoMs)
        {
            if (!Vive) return true;
            Thread.Sleep(200);
        }
        return !Vive;
    }

    private static string ComponerLinea(string ejecutable, IEnumerable<string> argumentos)
    {
        var sb = new StringBuilder();
        sb.Append(Entrecomillar(ejecutable));
        foreach (string a in argumentos) { sb.Append(' '); sb.Append(Entrecomillar(a)); }
        return sb.ToString();
    }

    private static string Entrecomillar(string s)
        => s.Length > 0 && !s.Contains(' ') && !s.Contains('"') ? s : "\"" + s.Replace("\"", "\\\"") + "\"";

    /// <summary>Entorno del proceso = el actual con USERPROFILE cambiado y lo que diga `entornoExtra`; null si no
    /// hay que cambiar nada (se hereda el del padre).</summary>
    private static SortedDictionary<string, string>? ConstruirEntorno(string? userProfile,
        IReadOnlyDictionary<string, string>? entornoExtra)
    {
        if (userProfile == null && entornoExtra == null) return null;
        // Windows exige el bloque de entorno ordenado sin distinguir mayusculas.
        var env = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (System.Collections.DictionaryEntry e in Environment.GetEnvironmentVariables())
            env[(string)e.Key] = (string)(e.Value ?? "");
        if (userProfile != null) env["USERPROFILE"] = userProfile;
        if (entornoExtra != null) foreach (var (k, v) in entornoExtra) env[k] = v;
        return env;
    }

    private static nint ReservarEntorno(SortedDictionary<string, string> env)
    {
        var sb = new StringBuilder();
        foreach (var (k, v) in env) sb.Append(k).Append('=').Append(v).Append('\0');
        sb.Append('\0');
        byte[] bytes = Encoding.Unicode.GetBytes(sb.ToString());
        nint p = Marshal.AllocHGlobal(bytes.Length);
        Marshal.Copy(bytes, 0, p, bytes.Length);
        return p;
    }

    public void Dispose()
    {
        if (_cerrado) return;
        _cerrado = true;
        if (_hProceso != 0) Nativo.CloseHandle(_hProceso);  // cierra el handle; NO mata el proceso
    }
}
