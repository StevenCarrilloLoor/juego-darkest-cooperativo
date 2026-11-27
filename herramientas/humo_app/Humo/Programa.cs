using System.Diagnostics;
using System.Drawing.Imaging;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using DDCoop.Juego;

namespace DDCoop.HumoApp;

/// <summary>
/// PRUEBA DE HUMO del <c>DDCoop.App.exe</c> DEL PAQUETE (D4). Sin juego. Uso:
/// <c>humo_app --zip &lt;paquete.zip&gt; --laboratorio &lt;Darkest Laboratorio&gt; --salida &lt;carpeta nueva&gt;</c>.
/// (1) Descomprime el zip en una carpeta nueva y ejecuta SU <c>Instalar.bat</c> con la raiz y el perfil del amigo simulado F del
/// laboratorio (<c>--raiz/--usuario/--sin-escritorio</c>, como e2e_paquete: no crea enlaces nuevos al juego). (2) A su
/// <c>app\datos\app.json</c> solo se le pone el nombre de la prueba y se quita la superposicion. (3) Arranca SU App con
/// <c>--fuera-de-pantalla</c> (ventana en -32000,-32000, sin foco, sin barra de tareas ni avisos) y, desde fuera (Win32), mira:
/// su ventana fuera de la pantalla, la pestana Sala visible (las demas no), el nombre y la carpeta del juego de su app.json en
/// la Sala, «No estás en ninguna partida.», y en su registro que leyo ESE app.json con el juego real. Hace una captura con
/// PrintWindow. (4) La cierra con WM_CLOSE y exige que termine sola con codigo 0 (nunca se fuerza). (5) Otra copia descomprimida
/// SIN Instalar.bat: la App dice en su registro que no esta instalada (D1) y tambien se cierra con WM_CLOSE.
/// Sale con 0 si todo bien.
/// </summary>
internal static class Programa
{
    private static int _fallos;
    private static StreamWriter? _salida;

    private static void Decir(string t)
    {
        Console.WriteLine(t);
        _salida?.WriteLine(t);
        _salida?.Flush();
    }

    private static void Ok(string t) => Decir("  [ok] " + t);

    private static void Mal(string t)
    {
        Decir("  [FALLO] " + t);
        _fallos++;
    }

    private static void Comprobar(bool si, string texto)
    {
        if (si) Ok(texto);
        else Mal(texto);
    }

    private static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        string zip = "", lab = "", carpeta = "";
        for (var i = 0; i + 1 < args.Length; i += 2)
        {
            switch (args[i])
            {
                case "--zip": zip = Path.GetFullPath(args[i + 1]); break;
                case "--laboratorio": lab = Path.GetFullPath(args[i + 1]); break;
                case "--salida": carpeta = Path.GetFullPath(args[i + 1]); break;
            }
        }

        if (!File.Exists(zip) || !Directory.Exists(lab) || carpeta.Length == 0 || Directory.Exists(carpeta))
        {
            Console.WriteLine("uso: humo_app --zip <paquete.zip> --laboratorio <Darkest Laboratorio> --salida <carpeta NUEVA>");
            return 2;
        }

        Directory.CreateDirectory(carpeta);
        _salida = new StreamWriter(Path.Combine(carpeta, "salida-humo.txt"), false, new UTF8Encoding(false));
        SetProcessDPIAware(); // medir la ventana en pixeles de verdad (como los conductores de e2e)
        Decir($"=== humo_app: el DDCoop.App.exe del paquete {Path.GetFileName(zip)} ({DateTime.Now:yyyy-MM-dd HH:mm:ss}) ===");

        // (1) El paquete descomprimido en una carpeta nueva y SU Instalar.bat con la raiz F.
        var paquete = Descomprimir(zip, Path.Combine(carpeta, "amigo"));
        var app = Path.Combine(paquete, "app");
        var exe = Path.Combine(app, "DDCoop.App.exe");
        if (!ConoceLaOpcion(app)) return Fin();
        var raiz = Path.Combine(lab, "raices", "F");
        var usuario = Path.Combine(lab, "usuarios", "F");
        var (codigo, texto) = Instalar(paquete, raiz, usuario);
        File.WriteAllText(Path.Combine(carpeta, "instalar.txt"), texto, new UTF8Encoding(false));
        Comprobar(codigo == 0 && texto.Contains("LISTO", StringComparison.Ordinal), $"(1) Instalar.bat del paquete (raiz F, sin escritorio): codigo {codigo}{(texto.Contains("LISTO", StringComparison.Ordinal) ? ", LISTO" : "")} (instalar.txt)");
        var json = Path.Combine(app, "datos", "app.json");
        if (!File.Exists(json))
        {
            Mal("(1) Instalar.bat no dejo app\\datos\\app.json");
            return Fin();
        }

        // (2) Su app.json: lo que dejo Instalar.bat + el nombre de la prueba, sin superposicion.
        var nodo = JsonNode.Parse(File.ReadAllText(json))!.AsObject();
        var carpetaJuego = nodo["CarpetaJuego"]?.GetValue<string>() ?? "";
        Comprobar(nodo["Juego"]?.GetValue<string>() == "Real" && string.Equals(nodo["RaizEspejo"]?.GetValue<string>(), raiz, StringComparison.OrdinalIgnoreCase),
            $"(2) app.json de Instalar.bat: juego {nodo["Juego"]}, copia del juego {nodo["RaizEspejo"]}, carpeta del juego {carpetaJuego}");
        nodo["Nombre"] = "Humo";
        nodo["Superposicion"] = false;
        File.WriteAllText(json, nodo.ToJsonString(new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));

        // (3) y (4) Su App, de verdad.
        Decir("(3) Arrancando " + exe + " --fuera-de-pantalla");
        Correr(exe, app, sinInstalar: false, nombre: "Humo", carpetaJuego: carpetaJuego, captura: Path.Combine(carpeta, "humo-sala.png"));
        var despues = JsonNode.Parse(File.ReadAllText(json))!.AsObject();
        Comprobar(despues["Nombre"]?.GetValue<string>() == "Humo" && despues["Juego"]?.GetValue<string>() == "Real", "(4) al cerrarse guardo su configuracion (nombre Humo, juego real)");

        // (5) Otra copia SIN Instalar.bat (lo que pasaba al volver a descomprimir, D1).
        var sinInstalar = Descomprimir(zip, Path.Combine(carpeta, "sin-instalar"));
        Decir("(5) Arrancando la App de una copia SIN Instalar.bat: " + sinInstalar);
        Correr(Path.Combine(sinInstalar, "app", "DDCoop.App.exe"), Path.Combine(sinInstalar, "app"), sinInstalar: true, nombre: "", carpetaJuego: "", captura: Path.Combine(carpeta, "humo-sin-instalar.png"));
        return Fin();
    }

    private static int Fin()
    {
        Decir(_fallos == 0 ? "RESULTADO: BIEN" : $"RESULTADO: MAL ({_fallos})");
        _salida?.Dispose();
        return _fallos == 0 ? 0 : 1;
    }

    private static string Descomprimir(string zip, string destino)
    {
        ZipFile.ExtractToDirectory(zip, destino);
        var paquete = Directory.GetDirectories(destino, "DDCoop-para-amigos-*").Single();
        Ok("zip descomprimido en una carpeta nueva: " + paquete);
        return paquete;
    }

    /// <summary>Si el .exe no conoce --fuera-de-pantalla, sacaria un aviso EN LA PANTALLA del dueno: entonces no se arranca.</summary>
    private static bool ConoceLaOpcion(string app)
    {
        var dll = File.ReadAllBytes(Path.Combine(app, "DDCoop.App.dll"));
        var aguja = Encoding.Unicode.GetBytes("--fuera-de-pantalla");
        var si = dll.AsSpan().IndexOf(aguja) >= 0;
        Comprobar(si, "la App del paquete conoce --fuera-de-pantalla (si no, no se arranca: abriria un aviso en la pantalla)");
        return si;
    }

    private static (int Codigo, string Texto) Instalar(string paquete, string raiz, string usuario)
    {
        var bat = Path.Combine(paquete, "Instalar.bat");
        // Trampa 7 de 0.e: con cmd la linea va tal cual en Arguments (ArgumentList escapa a la manera de C y cmd no lo entiende).
        var psi = new ProcessStartInfo(Environment.GetEnvironmentVariable("ComSpec") ?? @"C:\Windows\System32\cmd.exe")
        {
            Arguments = $"/d /c \"\"{bat}\" --raiz \"{raiz}\" --usuario \"{usuario}\" --sin-escritorio\"",
            WorkingDirectory = paquete,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = new UTF8Encoding(false),
            StandardErrorEncoding = new UTF8Encoding(false),
        };
        psi.Environment["DDCOOP_SIN_PAUSA"] = "1";
        using var p = Process.Start(psi)!;
        var error = p.StandardError.ReadToEndAsync();
        var salida = p.StandardOutput.ReadToEnd();
        p.WaitForExit();
        return (p.ExitCode, salida + error.Result);
    }

    private static void Correr(string exe, string carpetaApp, bool sinInstalar, string nombre, string carpetaJuego, string captura)
    {
        var etiqueta = sinInstalar ? "(5)" : "(3)";
        var log = Path.Combine(carpetaApp, "datos", "diagnostico", "app.log");
        using var proceso = ProcesoJuego.Lanzar(exe, carpetaApp, ["--fuera-de-pantalla"]);   // SW_SHOWNOACTIVATE: no roba el foco
        using var p = Process.GetProcessById((int)proceso.Pid);
        _ = p.Handle;                                                                          // para leer su codigo al acabar
        var reloj = Stopwatch.StartNew();
        nint ventana = 0;
        while (reloj.Elapsed < TimeSpan.FromSeconds(40) && !p.HasExited && (ventana = VentanaPrincipal(proceso.Pid)) == 0) Thread.Sleep(200);
        if (ventana == 0)
        {
            Mal($"{etiqueta} la App (pid {proceso.Pid}) no saco su ventana en 40 s{(p.HasExited ? $" (termino con {p.ExitCode})" : "")}");
            Cerrar(p, proceso, 0, etiqueta);
            return;
        }

        Ok($"{etiqueta} la App (pid {proceso.Pid}) saco su ventana «{Texto(ventana)}» en {reloj.Elapsed.TotalSeconds:0.0} s");
        GetWindowRect(ventana, out var r);
        var pantalla = new RECT
        {
            Left = GetSystemMetrics(76), Top = GetSystemMetrics(77),
            Right = GetSystemMetrics(76) + GetSystemMetrics(78), Bottom = GetSystemMetrics(77) + GetSystemMetrics(79),
        };
        var fuera = r.Right <= pantalla.Left || r.Left >= pantalla.Right || r.Bottom <= pantalla.Top || r.Top >= pantalla.Bottom;
        Comprobar(fuera, $"{etiqueta} su ventana esta fuera de la pantalla: {{{r.Left},{r.Top},{r.Right - r.Left}x{r.Bottom - r.Top}}}; pantallas {{{pantalla.Left},{pantalla.Top},{pantalla.Right - pantalla.Left}x{pantalla.Bottom - pantalla.Top}}}");
        Comprobar(GetForegroundWindow() != ventana, $"{etiqueta} no se ha puesto delante (la ventana de delante no es la suya)");

        // La pestana Sala: su pagina visible, las demas escondidas, y lo que pinta de la configuracion.
        List<Hija> hijas = [];
        reloj.Restart();
        while (reloj.Elapsed < TimeSpan.FromSeconds(15))
        {
            hijas = Hijas(ventana);
            if (hijas.Any(h => h.Texto == "Sala" && h.Visible) && hijas.Any(h => h.Visible && h.Texto == "No estás en ninguna partida.")) break;
            Thread.Sleep(250);
        }

        File.WriteAllLines(Path.ChangeExtension(captura, ".controles.txt"), hijas.Select(h => $"{(h.Visible ? "V" : "-")} {h.Clase} «{h.Texto}»"), new UTF8Encoding(false));
        // WinForms solo crea la ventana de la pestana SELECCIONADA (MEDIDO 20-oct-2026: las otras seis no existen hasta elegirlas).
        // Se mira: la pagina «Sala» visible, ninguna otra pagina visible, y al control de pestanas (mensajes sin punteros, validos
        // entre procesos) cuantas tiene y cual esta elegida.
        var otras = new[] { "Paridad", "Reparto", "Expedición", "Actividad", "Campaña", "Diagnóstico" };
        var pestanas = hijas.FirstOrDefault(h => h.Clase.Contains("SysTabControl32", StringComparison.OrdinalIgnoreCase));
        var cuantas = pestanas is null ? -1 : (int)Mensaje(pestanas.Hwnd, 0x1304 /* TCM_GETITEMCOUNT */);
        var elegida = pestanas is null ? -1 : (int)Mensaje(pestanas.Hwnd, 0x130B /* TCM_GETCURSEL */);
        Comprobar(hijas.Any(h => h.Texto == "Sala" && h.Visible) && !hijas.Any(h => h.Visible && otras.Contains(h.Texto)) && cuantas == 7 && elegida == 0,
            $"{etiqueta} ensena la pestana Sala: su pagina visible, ninguna otra; el control de pestanas tiene {cuantas} y la elegida es la {elegida} (Sala = 0); {hijas.Count} controles");
        Comprobar(hijas.Any(h => h.Visible && h.Texto == "No estás en ninguna partida."), $"{etiqueta} la Sala dice «No estás en ninguna partida.»");
        if (!sinInstalar)
        {
            Comprobar(hijas.Any(h => h.Visible && h.Clase.Contains("EDIT", StringComparison.OrdinalIgnoreCase) && h.Texto == nombre), $"{etiqueta} la Sala ensena el nombre de su app.json («{nombre}»)");
            Comprobar(carpetaJuego.Length > 0 && hijas.Any(h => h.Visible && h.Clase.Contains("EDIT", StringComparison.OrdinalIgnoreCase) && h.Texto == carpetaJuego),
                $"{etiqueta} la Sala ensena la carpeta del juego de su app.json («{carpetaJuego}»)");
        }

        Capturar(ventana, captura, etiqueta);
        var registro = Leer(log);
        var datos = Path.Combine(carpetaApp, "datos");
        Comprobar(registro.Contains($"App en marcha. Datos: {datos}.", StringComparison.OrdinalIgnoreCase) && registro.Contains("Demonio: " + Path.Combine(carpetaApp, "DDCoop.Demonio.exe"), StringComparison.OrdinalIgnoreCase),
            $"{etiqueta} su registro: datos en {datos} y el demonio de junto a ella");
        Comprobar(registro.Contains("Ventana fuera de la pantalla", StringComparison.Ordinal), $"{etiqueta} su registro: «Ventana fuera de la pantalla (--fuera-de-pantalla)»");
        if (sinInstalar)
        {
            Comprobar(registro.Contains("Sin configuración", StringComparison.Ordinal) && registro.Contains("aún no está instalada", StringComparison.Ordinal) && registro.Contains("Instalar.bat", StringComparison.Ordinal),
                $"{etiqueta} [D1] sin Instalar.bat dice que esta copia aún no está instalada y que hay que hacer doble clic en Instalar.bat");
        }
        else
        {
            Comprobar(registro.Contains($"Configuración leída de {Path.Combine(datos, "app.json")}; juego Real", StringComparison.OrdinalIgnoreCase), $"{etiqueta} su registro: leyo SU app.json con el juego real");
            Comprobar(!registro.Contains("aún no está instalada", StringComparison.Ordinal), $"{etiqueta} instalada: no pide instalar");
        }

        Cerrar(p, proceso, ventana, etiqueta);
    }

    private static void Cerrar(Process p, ProcesoJuego proceso, nint ventana, string etiqueta)
    {
        if (p.HasExited)
        {
            Mal($"{etiqueta} la App termino sola antes de cerrarla (codigo {p.ExitCode})");
            return;
        }

        PostMessageW(ventana != 0 ? ventana : VentanaPrincipal(proceso.Pid), 0x0010 /* WM_CLOSE */, 0, 0);
        var acabo = p.WaitForExit(30000);
        if (!acabo) Mal($"{etiqueta} la App (pid {proceso.Pid}) no se cerro en 30 s con WM_CLOSE: se deja viva (nunca se fuerza)");
        else Comprobar(p.ExitCode == 0, $"{etiqueta} se cerro con WM_CLOSE y termino sola con codigo {p.ExitCode}");
    }

    private static string Leer(string ruta)
    {
        if (!File.Exists(ruta)) return "";
        using var f = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);   // la App lo tiene abierto
        using var r = new StreamReader(f, Encoding.UTF8);
        return r.ReadToEnd();
    }

    private static void Capturar(nint ventana, string ruta, string etiqueta)
    {
        GetWindowRect(ventana, out var r);
        using var bmp = new Bitmap(Math.Max(1, r.Right - r.Left), Math.Max(1, r.Bottom - r.Top));
        using (var g = Graphics.FromImage(bmp))
        {
            var hdc = g.GetHdc();
            var bien = PrintWindow(ventana, hdc, 2 /* PW_RENDERFULLCONTENT */);
            g.ReleaseHdc(hdc);
            if (!bien) Decir($"  (captura: PrintWindow no pudo; {etiqueta})");
        }

        bmp.Save(ruta, ImageFormat.Png);
        Decir($"  captura de la ventana (solo para verla; los datos salen de los controles y del registro): {ruta}");
    }

    private sealed record Hija(nint Hwnd, string Clase, string Texto, bool Visible);

    private static List<Hija> Hijas(nint padre)
    {
        var lista = new List<Hija>();
        EnumChildWindows(padre, (h, _) =>
        {
            var clase = new StringBuilder(256);
            GetClassNameW(h, clase, clase.Capacity);
            lista.Add(new Hija(h, clase.ToString(), Texto(h), IsWindowVisible(h)));
            return true;
        }, 0);
        return lista;
    }

    /// <summary>El texto de una ventana de OTRO proceso: WM_GETTEXT (GetWindowText no lo pide a los controles ajenos).</summary>
    private static string Texto(nint h)
    {
        var b = new StringBuilder(1024);
        SendMessageTimeoutW(h, 0x000D /* WM_GETTEXT */, b.Capacity, b, 0x0002 /* SMTO_ABORTIFHUNG */, 2000, out _);
        return b.ToString();
    }

    /// <summary>Un mensaje sin punteros a una ventana de otro proceso (su respuesta, o -1 si no contesta en 2 s).</summary>
    private static nint Mensaje(nint h, uint msg) => SendMessageTimeoutW(h, msg, 0, 0, 0x0002 /* SMTO_ABORTIFHUNG */, 2000, out var r) == 0 ? -1 : r;

    private static nint VentanaPrincipal(uint pid)
    {
        nint encontrada = 0;
        EnumWindows((h, _) =>
        {
            GetWindowThreadProcessId(h, out var suyo);
            if (suyo == pid && IsWindowVisible(h) && Texto(h).StartsWith("Cooperativo DD1", StringComparison.Ordinal))
            {
                encontrada = h;
                return false;
            }

            return true;
        }, 0);
        return encontrada;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left, Top, Right, Bottom;
    }

    private delegate bool EnumProc(nint hwnd, nint lParam);

    [DllImport("user32.dll")] private static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc proc, nint lParam);
    [DllImport("user32.dll")] private static extern bool EnumChildWindows(nint padre, EnumProc proc, nint lParam);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint hwnd, out uint pid);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint hwnd);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(nint hwnd, out RECT r);
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int indice);
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool PrintWindow(nint hwnd, nint hdc, uint flags);
    [DllImport("user32.dll")] private static extern bool PostMessageW(nint hwnd, uint msg, nint w, nint l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassNameW(nint hwnd, StringBuilder clase, int max);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint SendMessageTimeoutW(nint hwnd, uint msg, nint w, StringBuilder l, uint flags, uint ms, out nint resultado);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint SendMessageTimeoutW(nint hwnd, uint msg, nint w, nint l, uint flags, uint ms, out nint resultado);
}
