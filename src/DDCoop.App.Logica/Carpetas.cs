using System.Globalization;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Text.Json;

namespace DDCoop.App.Logica;

/// <summary>
/// Donde guarda sus cosas la App de UNA maquina (o de un jugador, si hay dos Apps en el mismo PC: cada una con su
/// <c>--datos</c>). Todo cuelga de <see cref="Base"/>; por defecto <c>datos\</c> junto a la App (carpeta portable).
/// </summary>
public sealed record CarpetasDeLaApp(string Base)
{
    public string Configuracion => Path.Combine(Base, "app.json");

    /// <summary><c>--datos</c> del demonio en partidas de verdad (identidad, registro, blobs, respaldos).</summary>
    public string Demonio => Path.Combine(Base, "demonio");

    /// <summary>[H5b] El USERPROFILE del juego cooperativo; su <c>Documents\Darkest\profile_0</c> es la partida.</summary>
    public string UsuarioCooperativo => Path.Combine(Base, "usuario-coop");

    /// <summary>[H5b] Lo que la App prepara para el juego real: la RAIZ ESPEJO (enlaces a los datos del juego + copia
    /// del ejecutable sin Steam; la carpeta del juego no se toca) y la plantilla de opciones del perfil.</summary>
    public string JuegoReal => Path.Combine(Base, "juego");

    public string RaizEspejo => Path.Combine(JuegoReal, "raiz-espejo");
    public string PlantillaDeOpciones => Path.Combine(JuegoReal, "persist.options.json");

    /// <summary>La partida cooperativa (donde se importa la campana y donde se recibe la del anfitrion).</summary>
    public string Perfil => Path.Combine(UsuarioCooperativo, "Documents", "Darkest", "profile_0");

    /// <summary>Con el juego de mentira, aparte: el doble ESCRIBE su partida y no debe pisar la campana importada.</summary>
    public string Pruebas => Path.Combine(Base, "pruebas");

    public string DemonioDePruebas => Path.Combine(Pruebas, "demonio");
    public string PerfilDePruebas => Path.Combine(Pruebas, "profile_0");
    public string AmigosSimulados => Path.Combine(Pruebas, "amigos");
    public string Diagnostico => Path.Combine(Base, "diagnostico");
    public string Paquetes => Path.Combine(Diagnostico, "paquetes");
    public string Respaldos => Path.Combine(Base, "respaldos");
    public string Importaciones => Path.Combine(Base, "importaciones");

    public static CarpetasDeLaApp PorDefecto() => new(Path.Combine(AppContext.BaseDirectory, "datos"));
}

/// <summary>Lo que la App recuerda entre una vez y otra (<c>app.json</c>). Si el fichero esta roto se aparta y se
/// empieza de cero (nunca se borra).</summary>
public sealed class ConfiguracionDeLaApp
{
    public string Nombre { get; set; } = "";
    public string UltimoAnfitrion { get; set; } = "";
    public int Puerto { get; set; } = Puertos.PorDefecto;
    public string Adaptador { get; set; } = "";
    public string NombrePartida { get; set; } = "";
    public int MaxJugadores { get; set; } = 4;
    public string CarpetaJuego { get; set; } = "";
    public string EjecutableJuego { get; set; } = "";
    public string RutaDemonio { get; set; } = "";
    public JuegoDeLaSala Juego { get; set; } = JuegoDeLaSala.SinJuego;
    public bool Superposicion { get; set; } = true;
    public string CarpetaUserdata { get; set; } = "";

    // --- [H5b] juego real: vacio = lo de por defecto (ver AppCooperativa.RutasDelJuego) ---

    /// <summary>Raiz espejo del juego (vacio = <c>&lt;datos&gt;\juego\raiz-espejo</c>, que la App crea si falta).</summary>
    public string RaizEspejo { get; set; } = "";

    /// <summary>USERPROFILE del juego cooperativo (vacio = <c>&lt;datos&gt;\usuario-coop</c>).</summary>
    public string UsuarioDelJuego { get; set; } = "";

    /// <summary>Plantillas de pantalla (vacio = <c>plantillas\</c> junto a la App).</summary>
    public string Plantillas { get; set; } = "";

    /// <summary>El mod que va dentro del juego (vacio = <c>agente\DDCoop.Agente.dll</c> junto al demonio).</summary>
    public string AgenteDll { get; set; } = "";

    /// <summary>Donde se abre la ventana del juego, «x,y» (vacio = donde la ponga Windows; «6000,200» = fuera de la
    /// pantalla, lo que usan las pruebas para no sacar ventanas en el escritorio de nadie).</summary>
    public string VentanaDelJuego { get; set; } = "";

    /// <summary><c>-randomseed</c> del juego (null = la de siempre; el azar se sella despues con el del anfitrion).</summary>
    public uint? SemillaDelJuego { get; set; }

    private static readonly JsonSerializerOptions Opciones = new() { WriteIndented = true, Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } };

    public static ConfiguracionDeLaApp Cargar(string ruta)
    {
        if (!File.Exists(ruta)) return new ConfiguracionDeLaApp();
        try
        {
            return JsonSerializer.Deserialize<ConfiguracionDeLaApp>(File.ReadAllText(ruta), Opciones) ?? new ConfiguracionDeLaApp();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            try
            {
                File.Move(ruta, ruta + ".roto-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture));
            }
            catch (Exception ex2) when (ex2 is IOException or UnauthorizedAccessException)
            {
            }

            return new ConfiguracionDeLaApp();
        }
    }

    public void Guardar(string ruta)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(ruta))!);
        var temporal = ruta + ".nuevo";
        File.WriteAllText(temporal, JsonSerializer.Serialize(this, Opciones), new UTF8Encoding(false));
        File.Move(temporal, ruta, overwrite: true);
    }
}

/// <summary>
/// EL REGISTRO DE DIAGNOSTICO de la App: <c>diagnostico\app.log</c>, una linea por suceso
/// (<c>fecha · nivel · componente · texto</c>), abierto compartido (se puede leer con la App en marcha). Guarda las
/// ordenes que la App da al demonio, sus avisos y fallos, y lo que hace la persona. Las lineas EVT van aparte
/// (<c>eventos-*.txt</c>, una por sesion). No lanza nunca.
/// </summary>
public sealed class RegistroDeLaApp : IDisposable
{
    private readonly object _candado = new();
    private StreamWriter? _fichero;
    private StreamWriter? _eventos;

    public RegistroDeLaApp(string carpeta)
    {
        Carpeta = carpeta;
        Ruta = Path.Combine(carpeta, "app.log");
        try
        {
            Directory.CreateDirectory(carpeta);
            _fichero = Abrir(Ruta);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _fichero = null;
        }
    }

    public string Carpeta { get; }
    public string Ruta { get; }

    /// <summary>El fichero de lineas EVT de la sesion en curso, o "".</summary>
    public string RutaDeEventos { get; private set; } = "";

    public void Anotar(string nivel, string componente, string texto)
    {
        var linea = string.Create(CultureInfo.InvariantCulture, $"{DateTimeOffset.Now:yyyy-MM-ddTHH:mm:ss.fffzzz} {nivel.ToUpperInvariant(),-5} {componente,-9} {texto.Replace('\r', ' ').Replace('\n', ' ')}");
        lock (_candado)
        {
            try
            {
                _fichero?.WriteLine(linea);
                _fichero?.Flush();
            }
            catch (Exception ex) when (ex is IOException or ObjectDisposedException)
            {
                _fichero = null;
            }
        }
    }

    /// <summary>Empieza un fichero de lineas EVT nuevo para una sesion.</summary>
    public void EmpezarEventos(string etiqueta)
    {
        lock (_candado)
        {
            _eventos?.Dispose();
            _eventos = null;
            try
            {
                RutaDeEventos = Path.Combine(Carpeta, $"eventos-{DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)}-{etiqueta}.txt");
                _eventos = Abrir(RutaDeEventos);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                RutaDeEventos = "";
            }
        }
    }

    public void Evento(string linea)
    {
        lock (_candado)
        {
            try
            {
                _eventos?.WriteLine(linea);
                _eventos?.Flush();
            }
            catch (Exception ex) when (ex is IOException or ObjectDisposedException)
            {
                _eventos = null;
            }
        }
    }

    public void Dispose()
    {
        lock (_candado)
        {
            _fichero?.Dispose();
            _eventos?.Dispose();
            _fichero = _eventos = null;
        }
    }

    private static StreamWriter Abrir(string ruta) =>
        new(new FileStream(ruta, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete), new UTF8Encoding(false));
}

/// <summary>
/// EL PAQUETE DE DIAGNOSTICO: un .zip para mandar al dueno cuando algo falla en casa de un amigo. Lleva el registro de
/// la App, los ficheros de lineas EVT, el registro del demonio y un resumen del entorno (versiones, adaptadores sin
/// MAC, rutas). NO lleva partidas, ni blobs, ni la identidad del demonio (<c>sesion.json</c>).
/// </summary>
public static class PaqueteDeDiagnostico
{
    public static string Crear(CarpetasDeLaApp carpetas, string entorno, IEnumerable<string>? registrosDeDemonio = null, DateTimeOffset? cuando = null)
    {
        var marca = (cuando ?? DateTimeOffset.Now).ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        Directory.CreateDirectory(carpetas.Paquetes);
        var destino = Path.Combine(carpetas.Paquetes, $"diagnostico-{marca}.zip");
        using var zip = ZipFile.Open(destino, ZipArchiveMode.Create);
        Anadir(zip, "entorno.txt", Encoding.UTF8.GetBytes(entorno));
        if (Directory.Exists(carpetas.Diagnostico))
            foreach (var f in Directory.GetFiles(carpetas.Diagnostico, "*.log").Concat(Directory.GetFiles(carpetas.Diagnostico, "eventos-*.txt")))
                AnadirFichero(zip, "app/" + Path.GetFileName(f), f);
        var n = 0;
        foreach (var log in (registrosDeDemonio ?? []).Where(File.Exists).Distinct(StringComparer.OrdinalIgnoreCase))
            AnadirFichero(zip, $"demonio/{++n}-{Path.GetFileName(log)}", log);
        return destino;
    }

    /// <summary>Resumen del entorno para el paquete (sin datos personales: ni MAC ni nombre del equipo).</summary>
    public static string DescribirEntorno(CarpetasDeLaApp carpetas, string? rutaDemonio)
    {
        var s = new StringBuilder();
        s.AppendLine("App: " + (typeof(PaqueteDeDiagnostico).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "?"));
        s.AppendLine("Windows: " + Environment.OSVersion.VersionString);
        s.AppendLine(".NET: " + Environment.Version);
        s.AppendLine("Carpeta de datos: " + carpetas.Base);
        s.AppendLine("Demonio: " + (rutaDemonio ?? "NO ENCONTRADO"));
        s.AppendLine("Adaptadores:");
        foreach (var a in Adaptadores.Listar()) s.AppendLine($"  {a.Etiqueta} ({a.Descripcion})");
        s.AppendLine($"TCP {Puertos.PorDefecto} en escucha por otro: {(Puertos.ProblemaParaEscuchar("127.0.0.1", Puertos.PorDefecto) is { } p ? p : "no")}");
        return s.ToString();
    }

    private static void Anadir(ZipArchive zip, string nombre, byte[] contenido)
    {
        var e = zip.CreateEntry(nombre, CompressionLevel.Optimal);
        using var w = e.Open();
        w.Write(contenido);
    }

    private static void AnadirFichero(ZipArchive zip, string nombre, string ruta)
    {
        try
        {
            using var f = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var e = zip.CreateEntry(nombre, CompressionLevel.Optimal);
            using var w = e.Open();
            f.CopyTo(w);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Anadir(zip, nombre + ".ilegible.txt", Encoding.UTF8.GetBytes(ex.Message));
        }
    }
}
