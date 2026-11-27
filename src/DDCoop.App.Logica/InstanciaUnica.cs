using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace DDCoop.App.Logica;

/// <summary>Una App abierta, segun su ficha: su proceso y su ventana principal (cero si aun no la tiene).</summary>
public sealed record AppAbierta(int Pid, IntPtr Ventana);

/// <summary>
/// [Lanzador, 20-oct-2026; defecto M de su revision] UNA SOLA App por carpeta de datos. Dos App sobre el mismo <c>app\datos</c>
/// se pisan la configuracion (<c>app.json</c>), el registro y la identidad y la partida de su demonio. La primera toma un
/// cerrojo con nombre (<see cref="NombreDelCerrojo"/>) y deja en una FICHA con nombre (memoria compartida: no hay fichero en
/// disco, desaparece sola cuando la App se cierra o muere) su pid y su ventana. La segunda ve el cerrojo tomado, pone delante
/// a la primera (<see cref="PonerDelante"/>), se lo pide tambien a ella (<see cref="PedirQueSeVea"/>: restaura la ventana si
/// estaba minimizada) y se cierra con <see cref="CodigoYaAbierta"/>.
/// <para>El lanzador (<c>src\DDCoop.Lanzador\Logica.cs</c>, C# 5) calcula LOS MISMOS nombres y lee la misma ficha para no abrir
/// una segunda App: el contrato (normalizacion de la ruta, nombres, ficha) lo fija una prueba en cada lado con la misma ruta y
/// la misma clave (<c>InstanciaUnicaPruebas</c> y <c>PruebasDeLogica</c> del probador del lanzador).</para>
/// </summary>
public sealed class InstanciaUnica : IDisposable
{
    /// <summary>Codigo de salida de la segunda App: la que encuentra otra abierta con sus datos, la pone delante y se cierra.</summary>
    public const int CodigoYaAbierta = 3;

    /// <summary>«DDCP» en little-endian: la ficha es de esta App y esta escrita entera.</summary>
    public const int MarcaDeLaFicha = 0x50434444;

    public const int VersionDeLaFicha = 1;

    /// <summary>marca (4) + version (4) + pid (8) + ventana (8) + libre (8).</summary>
    public const int TamanoDeLaFicha = 32;

    private readonly Mutex _cerrojo;
    private readonly Thread _duena;
    private readonly MemoryMappedFile _ficha;
    private readonly MemoryMappedViewAccessor _vista;
    private readonly EventWaitHandle _aviso;
    private readonly RegisteredWaitHandle _espera;
    private int _cerrada;

    private InstanciaUnica(string carpetaDeDatos, Mutex cerrojo)
    {
        Carpeta = Path.GetFullPath(carpetaDeDatos);
        _cerrojo = cerrojo;
        _duena = Thread.CurrentThread;
        _ficha = MemoryMappedFile.CreateOrOpen(NombreDeLaFicha(carpetaDeDatos), TamanoDeLaFicha);
        _vista = _ficha.CreateViewAccessor(0, TamanoDeLaFicha);
        _vista.Write(8, (long)Environment.ProcessId);
        _vista.Write(16, 0L);
        _vista.Write(4, VersionDeLaFicha);
        _vista.Write(0, MarcaDeLaFicha);   // la marca, la ultima: quien lea una ficha a medias no la da por buena
        _aviso = new EventWaitHandle(false, EventResetMode.AutoReset, NombreDelAviso(carpetaDeDatos));
        _espera = ThreadPool.RegisterWaitForSingleObject(_aviso, (_, _) =>
        {
            if (Volatile.Read(ref _cerrada) == 0) AlPedirQueSeVea?.Invoke();
        }, null, Timeout.Infinite, executeOnlyOnce: false);
    }

    /// <summary>La carpeta de datos de esta App (ruta completa).</summary>
    public string Carpeta { get; }

    /// <summary>Otra App con estos datos (o el lanzador) pide que esta se vea. Llega en un hilo del sistema.</summary>
    public event Action? AlPedirQueSeVea;

    // ---- El contrato con el lanzador: los mismos nombres a partir de la misma carpeta -------------------------------------

    /// <summary>La ruta completa, sin la barra del final (salvo en la raiz de un disco) y en mayusculas (Windows no distingue).</summary>
    public static string Normalizar(string carpetaDeDatos) =>
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(carpetaDeDatos)).ToUpperInvariant();

    /// <summary>SHA-256 (hex en mayusculas) del UTF-8 de <see cref="Normalizar"/>: una clave fija por carpeta de datos.</summary>
    public static string Clave(string carpetaDeDatos) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Normalizar(carpetaDeDatos))));

    public static string NombreDelCerrojo(string carpetaDeDatos) => @"Local\DDCoop.App." + Clave(carpetaDeDatos);
    public static string NombreDeLaFicha(string carpetaDeDatos) => NombreDelCerrojo(carpetaDeDatos) + ".Ficha";
    public static string NombreDelAviso(string carpetaDeDatos) => NombreDelCerrojo(carpetaDeDatos) + ".Delante";

    // ---- La primera ----------------------------------------------------------------------------------------------------

    /// <summary>Toma la carpeta de datos para esta App: la instancia (que hay que soltar con <see cref="Dispose"/> EN EL MISMO HILO)
    /// o null si otra App ya la tiene. Espera un poco (<paramref name="espera"/>, medio segundo) por si el lanzador la estaba mirando
    /// en ese momento (lo hace en microsegundos). Si la anterior murio sin soltarla, es de esta.</summary>
    public static InstanciaUnica? Tomar(string carpetaDeDatos, TimeSpan? espera = null)
    {
        var cerrojo = new Mutex(false, NombreDelCerrojo(carpetaDeDatos));
        bool mio;
        try
        {
            mio = cerrojo.WaitOne(espera ?? TimeSpan.FromMilliseconds(500));
        }
        catch (AbandonedMutexException)
        {
            mio = true;   // la App anterior murio sin soltarlo: ahora es de esta
        }

        if (!mio)
        {
            cerrojo.Dispose();
            return null;
        }

        try
        {
            return new InstanciaUnica(carpetaDeDatos, cerrojo);
        }
        catch
        {
            cerrojo.ReleaseMutex();
            cerrojo.Dispose();
            throw;
        }
    }

    /// <summary>Apunta en la ficha la ventana principal (en cuanto tiene manejador; otra vez si se rehace).</summary>
    public void PonerVentana(IntPtr ventana)
    {
        if (Volatile.Read(ref _cerrada) != 0) return;
        _vista.Write(16, ventana.ToInt64());
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _cerrada, 1) != 0) return;
        _espera.Unregister(null);
        _aviso.Dispose();
        try
        {
            _vista.Write(0, 0);   // la ficha deja de valer aunque alguien la tenga abierta
        }
        catch (Exception ex) when (ex is ObjectDisposedException or UnauthorizedAccessException)
        {
        }

        _vista.Dispose();
        _ficha.Dispose();
        if (Thread.CurrentThread == _duena)
        {
            try
            {
                _cerrojo.ReleaseMutex();
            }
            catch (ApplicationException)
            {
            }
        }

        _cerrojo.Dispose();
    }

    // ---- La segunda (y el lanzador) -------------------------------------------------------------------------------------

    /// <summary>¿Hay una App viva con esta carpeta de datos? Mira el cerrojo SIN quedarselo (lo toma y lo suelta en el acto si esta
    /// libre). OJO: desde el MISMO hilo que lo tiene tomado diria que no (un cerrojo de Windows se puede volver a tomar en su hilo).</summary>
    public static bool EstaAbierta(string carpetaDeDatos)
    {
        if (!Mutex.TryOpenExisting(NombreDelCerrojo(carpetaDeDatos), out var m)) return false;
        using (m)
        {
            try
            {
                if (!m.WaitOne(0)) return true;
            }
            catch (AbandonedMutexException)
            {
                // murio sin soltarlo: ahora es nuestro; se suelta abajo
            }

            m.ReleaseMutex();
            return false;
        }
    }

    /// <summary>Lo que dice la ficha de la App abierta con estos datos, o null si no hay ficha (o no es de esta version).</summary>
    public static AppAbierta? LeerLaFicha(string carpetaDeDatos)
    {
        try
        {
            using var f = MemoryMappedFile.OpenExisting(NombreDeLaFicha(carpetaDeDatos), MemoryMappedFileRights.Read);
            using var v = f.CreateViewAccessor(0, TamanoDeLaFicha, MemoryMappedFileAccess.Read);
            if (v.ReadInt32(0) != MarcaDeLaFicha || v.ReadInt32(4) != VersionDeLaFicha) return null;
            return new AppAbierta((int)v.ReadInt64(8), new IntPtr(v.ReadInt64(16)));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    /// <summary>Espera (hasta <paramref name="plazo"/>) a que la App abierta con estos datos tenga ventana: la ficha con ventana, la
    /// ultima ficha leida (aun sin ventana) o null si no hay ficha.</summary>
    public static AppAbierta? EsperarLaOtra(string carpetaDeDatos, TimeSpan plazo)
    {
        var reloj = System.Diagnostics.Stopwatch.StartNew();
        AppAbierta? ultima;
        while (true)
        {
            ultima = LeerLaFicha(carpetaDeDatos);
            if (ultima is { Ventana: var v } && v != IntPtr.Zero) return ultima;
            if (reloj.Elapsed >= plazo) return ultima;
            Thread.Sleep(100);
        }
    }

    /// <summary>Le pide a la App abierta con estos datos que se vea (su ventana se restaura si estaba minimizada y se pone delante,
    /// salvo con --fuera-de-pantalla). False si no hay ninguna que escuche.</summary>
    public static bool PedirQueSeVea(string carpetaDeDatos)
    {
        if (!EventWaitHandle.TryOpenExisting(NombreDelAviso(carpetaDeDatos), out var aviso)) return false;
        using (aviso) return aviso.Set();
    }

    /// <summary>Pone delante la ventana de otra App. Lo hace quien acaba de abrir la persona (la segunda App o el lanzador), que es
    /// quien tiene permiso de Windows para cambiar la ventana de delante; ademas le da ese permiso a la otra (para que se restaure).
    /// No se usa con --fuera-de-pantalla (las pruebas no le quitan el foco a quien usa el PC).</summary>
    public static void PonerDelante(AppAbierta otra)
    {
        if (otra.Pid > 0) AllowSetForegroundWindow(otra.Pid);
        if (otra.Ventana == IntPtr.Zero || !IsWindow(otra.Ventana)) return;
        if (IsIconic(otra.Ventana)) ShowWindow(otra.Ventana, 9 /* SW_RESTORE */);
        SetForegroundWindow(otra.Ventana);
    }

    [DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(int pid);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hwnd, int mostrar);
}
