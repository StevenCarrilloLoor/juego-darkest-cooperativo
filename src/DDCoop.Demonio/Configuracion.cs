using System.Globalization;
using System.Text;
using System.Text.Json;
using DDCoop.Blobs;
using DDCoop.Juego;

namespace DDCoop.Demonio;

/// <summary>
/// El REGISTRO DE DIAGNOSTICO del ejecutable: un fichero de texto, una linea por suceso
/// (<c>fecha UTC · ms del reloj del demonio · nivel · componente · CODIGO · texto</c>), que se puede seguir con
/// cualquier herramienta mientras el demonio corre (se abre en modo compartido y se vuelca en cada linea).
/// Seguro entre hilos; no lanza: si el disco falla, deja de escribir y lo dice una vez por el eco de errores.
/// Los avisos y errores salen ademas por <c>eco</c> (la salida de errores de la consola).
/// </summary>
public sealed class RegistroDeFichero : IRegistro, IDisposable
{
    private readonly object _candado = new();
    private readonly IReloj _reloj;
    private readonly TextWriter? _eco;
    private StreamWriter? _fichero;

    public RegistroDeFichero(string ruta, NivelSuceso nivelMinimo = NivelSuceso.Info, IReloj? reloj = null, TextWriter? eco = null)
    {
        Ruta = ruta;
        NivelMinimo = nivelMinimo;
        _reloj = reloj ?? new RelojSistema();
        _eco = eco;
        try
        {
            var carpeta = Path.GetDirectoryName(Path.GetFullPath(ruta));
            if (!string.IsNullOrEmpty(carpeta)) Directory.CreateDirectory(carpeta);
            _fichero = new StreamWriter(new FileStream(ruta, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete), new UTF8Encoding(false));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            _eco?.WriteLine($"ddcoop-demonio: no se puede escribir el registro en «{ruta}»: {ex.Message}");
        }
    }

    public string Ruta { get; }
    public NivelSuceso NivelMinimo { get; }
    public bool Activo(NivelSuceso nivel) => nivel >= NivelMinimo;

    public void Anotar(NivelSuceso nivel, string componente, string codigo, string texto)
    {
        if (!Activo(nivel)) return;
        var linea = string.Create(CultureInfo.InvariantCulture,
            $"{DateTimeOffset.UtcNow:yyyy-MM-ddTHH:mm:ss.fffZ} {_reloj.AhoraMs,9} {nivel.ToString().ToUpperInvariant(),-5} {componente,-8} {codigo,-26} {texto.Replace("\r", "").Replace('\n', ' ')}");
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
                _eco?.WriteLine($"ddcoop-demonio: el registro «{Ruta}» ha dejado de escribirse: {ex.Message}");
            }

            if (nivel >= NivelSuceso.Aviso) _eco?.WriteLine($"{nivel.ToString().ToUpperInvariant()} {componente} {codigo} {texto}");
        }
    }

    public void Dispose()
    {
        lock (_candado)
        {
            _fichero?.Dispose();
            _fichero = null;
        }
    }
}

/// <summary>Lo que el ejecutable necesita saber ademas de la <see cref="ConfiguracionDemonio"/> del nucleo.</summary>
public sealed record OpcionesDeEjecucion
{
    /// <summary>Fichero del registro de diagnostico. Por defecto, <c>demonio.log</c> en la carpeta de datos.</summary>
    public string RutaDelRegistro { get; init; } = "";

    public NivelSuceso Nivel { get; init; } = NivelSuceso.Info;

    /// <summary>Solo el anfitrion: publicar la carpeta de perfil como la partida nada mas arrancar.</summary>
    public bool PublicarAlArrancar { get; init; }

    /// <summary>Si no es null, el demonio se apaga solo pasado ese tiempo (para que una prueba que muere no deje
    /// demonios vivos).</summary>
    public TimeSpan? VidaMaxima { get; init; }

    /// <summary>[E2] Si no es null, este demonio LANZA su juego con esto (opciones <c>--juego-*</c>) y lo maneja:
    /// <c>Programa.Correr</c> construye un <see cref="JuegoReal"/> y lo pasa a la composicion.</summary>
    public OpcionesDeLanzamiento? Juego { get; init; }

    /// <summary>[E2] Con juego: entrar en la campana de la ranura nada mas lanzarlo, antes de abrir la sesion.</summary>
    public bool EntrarAlArrancar { get; init; }

    /// <summary>[E3b] Con juego: dejar en <c>&lt;datos&gt;\puntos\</c> un fichero por cada punto de la expedicion (resumen del
    /// tramo y forma canonica de la partida), para comparar dos juegos campo a campo.</summary>
    public bool TrazasDeJuego { get; init; }

    /// <summary>[Modo manual, X-10] Con juego: contar por la salida lo que el JUGADOR hace en su juego durante una
    /// expedicion: <c>EVT ENTRADA_JUGADOR</c> (los eventos de raton y teclado que vio la porteria, pasaran o no) y
    /// <c>EVT CONFIRMACION</c> (cada clic retenido como confirmacion y lo que se interpreto de el).</summary>
    public bool EntradaDelJugador { get; init; }

    /// <summary>[E3a, SOLO PRUEBAS] Si no es null, este demonio lleva un JUEGO DE MENTIRA (<c>Dobles.JuegoDoble</c>) en
    /// vez del real: <c>menu</c> (conectado, en el menu) o <c>mazmorra</c> (dentro de una mazmorra simulada, en
    /// reposo, con <see cref="HeroesDelDoble"/>). Es lo que usa herramientas\e2e_h3_dobles.</summary>
    public string? JuegoDoble { get; init; }

    /// <summary>[E3a] Ids de plantel de los heroes de la mazmorra simulada.</summary>
    public IReadOnlyList<int> HeroesDelDoble { get; init; } = [1, 2, 7, 8];
}

/// <summary>
/// Lee la linea de ordenes (y, si se da <c>--config fichero.json</c>, un JSON plano con las mismas claves sin los
/// guiones; lo de la linea de ordenes manda) a una <see cref="ConfiguracionDemonio"/>, validandola: puerto
/// valido, nunca 0.0.0.0, carpeta de datos y de perfil fuera de las carpetas prohibidas (regla 1 de AGENTS.md).
/// Opciones: ver <see cref="Ayuda"/>.
/// </summary>
public static class LectorDeConfiguracion
{
    public const string Ayuda = """
          --nombre <texto>           como te ven los demas (obligatorio)
          --datos <carpeta>          carpeta PROPIA de este demonio: registro, blobs, identidad (obligatoria)
          --escucha <ip:puerto>      [anfitrion] donde escucha. Por defecto 127.0.0.1:34333; puerto 0 = el sistema elige.
                                     La ip es la de UN adaptador (la de ZeroTier para jugar en red); nunca 0.0.0.0.
          --semilla <ip:puerto>      [unirse] direccion del anfitrion (obligatoria; se puede repetir)
          --partida <texto>          [anfitrion] nombre de la partida al crearla
          --perfil <carpeta>         carpeta profile_N de la partida cooperativa: el anfitrion la publica, los demas
                                     reciben ahi la del anfitrion (lo que hubiera se aparta a <datos>\respaldos-perfil)
          --publicar                 [anfitrion] publica --perfil nada mas arrancar (tambien: orden «publicar»)
          --juego-carpeta <carpeta>  raiz del juego (dlc\, mods\), solo lectura, para la paridad
          --juego-exe <fichero>      ejecutable del juego, solo lectura, para la paridad
          --variante <texto>         _windowsnosteam o _windows (por defecto se deduce de --juego-exe)
          --manifiesto-steam <acf>   appmanifest_262060.acf, de donde sale la compilacion
          --workshop <carpeta>       carpeta de Workshop (steamapps\workshop\content\262060)
          --sin-comparar-ejecutable  [anfitrion, pruebas] la paridad no compara ejecutable ni compilacion
          --max-jugadores <n>        [anfitrion] jugadores conectados como mucho (2 a 4; por defecto 4)
          --registro <fichero>       registro de diagnostico (por defecto <datos>\demonio.log)
          --nivel <traza|info|aviso|error>
          --vida-maxima <segundos>   el demonio se apaga solo pasado ese tiempo
          --juego-raiz <carpeta>     CON JUEGO: raiz espejo del juego. El demonio LANZA su ejecutable sin Steam
                                     (<raiz>\_windowsnosteam\win64\Darkest.exe), carga el agente dentro y lo maneja.
                                     Se niega con un ejecutable que no este en su tabla de compilaciones.
          --juego-usuario <carpeta>  perfil de usuario cooperativo: sera el USERPROFILE del juego (obligatorio con
                                     --juego-raiz). --perfil pasa a ser <usuario>\Documents\Darkest\profile_<ranura-1>
          --juego-plantillas <carpeta>  plantillas de pantalla (menu, ranuras, ranura1_ocupada, pausa; 1280x720, espanol)
          --juego-agente <dll>       DDCoop.Agente.dll en Release (por defecto, agente\DDCoop.Agente.dll junto al demonio)
          --juego-ranura <n>         ranura de campana (por defecto 1; hoy solo la 1)
          --juego-semilla <n>        -randomseed del juego (opcional: el azar se sella despues con el del anfitrion)
          --juego-ventana <x,y>      -window_pos del juego (6000,200 = fuera de la pantalla)
          --juego-entrar             entra en la campana de la ranura nada mas lanzar el juego (tambien: orden «entrar»)
          --juego-trazas             expedicion: un fichero por punto en <datos>\puntos (resumen del tramo y partida canonica)
          --juego-entrada            expedicion: contar por la salida lo que hace el JUGADOR en su juego (lineas ENTRADA_JUGADOR,
                                     con los eventos de raton y teclado que vio la porteria, y CONFIRMACION, con lo que se
                                     interpreto de cada clic retenido). Para el modo manual (herramientas\probar).
          --plazo-carga <segundos>   cuanto puede tardar el juego en cargar la campana (por defecto 180)
          --reparaciones <n>         [anfitrion] expedicion: reparaciones por mision antes del modo degradado (por defecto 3)
          --reparacion <todos|difieren>  [anfitrion] expedicion: quien recarga la partida en cada sincronizacion
                                     (por defecto todos, tambien el anfitrion: es lo que deja los juegos como gemelas)
          --plazo-barrera <segundos> [anfitrion] expedicion: cuanto se esperan las barreras de un punto (por defecto 120)
          --aviso-turno <segundos>   [anfitrion] expedicion: aviso de turno (o lider) lento (por defecto 60; 0 = sin aviso)
          --plazo-turno <segundos>   [anfitrion] expedicion: a los N s el turno (o el token de lider) pasa al Guardian
                                     (por defecto 180; 0 = sin plazo, un jugador que no decide para a todos)
          --juego-doble <menu|mazmorra>  SOLO PRUEBAS: un juego de mentira determinista en vez del real (necesita --perfil)
          --doble-heroes <id,id,...> ids de plantel de la mazmorra simulada (por defecto 1,2,7,8)
          --config <fichero.json>    las mismas opciones en un JSON plano: {"nombre": "Ana", "semilla": ["10.1.2.3:34333"]}
        """;

    private static readonly HashSet<string> Conocidas = new(StringComparer.Ordinal)
    {
        "nombre", "datos", "escucha", "semilla", "partida", "perfil", "publicar", "juego-carpeta", "juego-exe", "variante",
        "manifiesto-steam", "workshop", "sin-comparar-ejecutable", "max-jugadores", "registro", "nivel", "vida-maxima", "config",
        "juego-raiz", "juego-usuario", "juego-plantillas", "juego-agente", "juego-ranura", "juego-semilla", "juego-ventana",
        "juego-entrar", "plazo-carga", "reparaciones", "reparacion", "plazo-barrera", "juego-doble", "doble-heroes", "juego-trazas",
        "juego-entrada", "plazo-turno", "aviso-turno",
    };

    private static readonly HashSet<string> Banderas = new(StringComparer.Ordinal) { "publicar", "sin-comparar-ejecutable", "juego-entrar", "juego-trazas", "juego-entrada" };

    /// <summary>Devuelve la configuracion o lanza <see cref="FormatException"/> con un texto que dice QUE opcion
    /// esta mal y por que.</summary>
    public static (ConfiguracionDemonio Configuracion, OpcionesDeEjecucion Opciones) Leer(ModoDeArranque modo, IReadOnlyList<string> argumentos)
    {
        var valores = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        LeerArgumentos(argumentos, valores);
        if (Uno(valores, "config") is { } json)
        {
            var delFichero = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            LeerJson(json, delFichero);
            foreach (var (clave, lista) in delFichero) valores.TryAdd(clave, lista); // lo de la linea de ordenes manda
        }

        var nombre = Uno(valores, "nombre")?.Trim() ?? "";
        if (nombre.Length is 0 or > 64) throw new FormatException("--nombre: hace falta un nombre de 1 a 64 caracteres.");

        var datos = Uno(valores, "datos") ?? throw new FormatException("--datos: hace falta la carpeta de datos propia de este demonio.");
        datos = RutaCompleta("datos", datos);
        if (CarpetasProhibidas.EstaProhibida(datos, out var motivo)) throw new FormatException("--datos: " + motivo);

        // [E2] Con juego: la carpeta de la partida es la de la ranura del perfil de usuario cooperativo.
        var juego = LeerJuego(valores);
        var perfil = Uno(valores, "perfil") is { } p ? RutaCompleta("perfil", p) : "";
        if (juego is not null)
        {
            if (perfil.Length > 0 && !string.Equals(Path.TrimEndingDirectorySeparator(perfil), Path.TrimEndingDirectorySeparator(juego.CarpetaPerfil), StringComparison.OrdinalIgnoreCase))
                throw new FormatException($"--perfil: con --juego-raiz la carpeta de la partida es la de la ranura del juego («{juego.CarpetaPerfil}»); no hace falta darla, y no puede ser otra.");
            perfil = juego.CarpetaPerfil;
        }

        if (perfil.Length > 0 && CarpetasProhibidas.EstaProhibida(perfil, out motivo)) throw new FormatException("--perfil: " + motivo);
        if (perfil.Length > 0 && CarpetasProhibidas.EsLaMismaODentro(datos, perfil))
            throw new FormatException("--datos no puede estar dentro de --perfil (los respaldos de la partida van en la carpeta de datos).");

        var escucha = new PuntoFinal("127.0.0.1", ConstantesProtocolo.PuertoPorDefecto);
        if (Uno(valores, "escucha") is { } e)
        {
            if (modo != ModoDeArranque.Crear) throw new FormatException("--escucha solo vale para el anfitrion: quien se une no escucha.");
            escucha = LeerPuntoFinal("escucha", e);
            if (escucha.Host is "0.0.0.0" or "::" or "*" or "+")
                throw new FormatException("--escucha: no se escucha en todas las interfaces; da la direccion de UN adaptador (127.0.0.1, la de ZeroTier...).");
        }

        var semillas = valores.GetValueOrDefault("semilla", []).Select(s => LeerPuntoFinal("semilla", s)).ToArray();
        if (modo == ModoDeArranque.Unirse && semillas.Length == 0) throw new FormatException("--semilla: para unirse hace falta la direccion del anfitrion (ip:puerto).");
        if (modo == ModoDeArranque.Unirse && semillas.Any(s => s.Puerto == 0)) throw new FormatException("--semilla: el puerto no puede ser 0.");

        var maxJugadores = ConstantesProtocolo.MaxJugadores;
        if (Uno(valores, "max-jugadores") is { } mj && (!int.TryParse(mj, NumberStyles.None, CultureInfo.InvariantCulture, out maxJugadores) || maxJugadores is < 2 or > 4))
            throw new FormatException("--max-jugadores: tiene que ser 2, 3 o 4.");

        var exe = Uno(valores, "juego-exe") is { } x ? RutaCompleta("juego-exe", x) : juego?.Ejecutable ?? "";
        var tiempos = Tiempos.PorDefecto;
        if (Uno(valores, "plazo-carga") is { } pc)
        {
            if (!double.TryParse(pc, NumberStyles.Float, CultureInfo.InvariantCulture, out var segundosDeCarga) || segundosDeCarga is < 10 or > 3600)
                throw new FormatException("--plazo-carga: segundos, entre 10 y 3600.");
            tiempos = tiempos with { PlazoDeCarga = TimeSpan.FromSeconds(segundosDeCarga) };
        }

        // [E3a] La expedicion cooperativa y el juego de mentira de las pruebas.
        if (Uno(valores, "plazo-barrera") is { } pb)
        {
            if (!double.TryParse(pb, NumberStyles.Float, CultureInfo.InvariantCulture, out var segundosDeBarrera) || segundosDeBarrera is < 1 or > 3600)
                throw new FormatException("--plazo-barrera: segundos, entre 1 y 3600.");
            tiempos = tiempos with { PlazoDeBarrera = TimeSpan.FromSeconds(segundosDeBarrera) };
        }

        var expedicion = OpcionesDeExpedicion.PorDefecto;
        if (Uno(valores, "reparaciones") is { } rep)
        {
            if (!int.TryParse(rep, NumberStyles.None, CultureInfo.InvariantCulture, out var maximo) || maximo is < 1 or > 100)
                throw new FormatException("--reparaciones: un entero de 1 a 100.");
            expedicion = expedicion with { MaxReparacionesPorMision = maximo };
        }

        if (Uno(valores, "reparacion") is { } politica)
            expedicion = expedicion with
            {
                QuienRecarga = politica.ToLowerInvariant() switch
                {
                    "todos" => PoliticaDeReparacion.Todos,
                    "difieren" => PoliticaDeReparacion.SoloLosQueDifieren,
                    _ => throw new FormatException("--reparacion: «todos» o «difieren»."),
                },
            };

        if (Uno(valores, "plazo-turno") is { } pt)
        {
            if (!int.TryParse(pt, NumberStyles.None, CultureInfo.InvariantCulture, out var s) || s is < 0 or > 3600)
                throw new FormatException("--plazo-turno: segundos, de 0 (sin plazo) a 3600.");
            expedicion = expedicion with { PlazoDeTurno = TimeSpan.FromSeconds(s) };
        }

        if (Uno(valores, "aviso-turno") is { } at)
        {
            if (!int.TryParse(at, NumberStyles.None, CultureInfo.InvariantCulture, out var s) || s is < 0 or > 3600)
                throw new FormatException("--aviso-turno: segundos, de 0 (sin aviso) a 3600.");
            expedicion = expedicion with { AvisoDeTurno = TimeSpan.FromSeconds(s) };
        }

        var doble = Uno(valores, "juego-doble")?.ToLowerInvariant();
        if (doble is not null)
        {
            if (doble is not ("menu" or "mazmorra")) throw new FormatException("--juego-doble: «menu» o «mazmorra».");
            if (juego is not null) throw new FormatException("--juego-doble no vale con --juego-raiz: o el juego real o el de mentira.");
            if (perfil.Length == 0) throw new FormatException("--juego-doble: hace falta --perfil (donde el juego de mentira guarda su partida).");
        }

        IReadOnlyList<int> heroesDelDoble = [1, 2, 7, 8];
        if (Uno(valores, "doble-heroes") is { } dh)
        {
            if (doble is null) throw new FormatException("--doble-heroes solo vale con --juego-doble.");
            var ids = dh.Split(',', StringSplitOptions.RemoveEmptyEntries);
            if (ids.Length is 0 or > 4 || ids.Any(t => !int.TryParse(t, NumberStyles.None, CultureInfo.InvariantCulture, out _)) || ids.Distinct().Count() != ids.Length)
                throw new FormatException("--doble-heroes: de 1 a 4 ids de plantel distintos, separados por comas.");
            heroesDelDoble = ids.Select(t => int.Parse(t, CultureInfo.InvariantCulture)).ToArray();
        }

        var variante = Uno(valores, "variante") ?? "";
        if (variante.Length == 0 && exe.Length > 0)
            variante = exe.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                .FirstOrDefault(t => t.StartsWith("_windows", StringComparison.OrdinalIgnoreCase)) ?? "";

        var hayContenido = perfil.Length > 0 || exe.Length > 0 || valores.ContainsKey("juego-carpeta") || valores.ContainsKey("workshop");
        var configuracion = new ConfiguracionDemonio
        {
            Modo = modo,
            NombreJugador = nombre,
            NombreCoven = Uno(valores, "partida")?.Trim() is { Length: > 0 } partida ? partida : "Partida de " + nombre,
            Escucha = escucha,
            Semillas = semillas,
            CarpetaDeDatos = datos,
            MaxJugadores = maxJugadores,
            Tiempos = tiempos,
            PublicarAlAdmitir = modo == ModoDeArranque.Crear && (juego is not null || doble is not null), // alta en curso: trasplante al que llega
            Expedicion = expedicion,
            Paridad = new PoliticaParidad { CompararEjecutable = !valores.ContainsKey("sin-comparar-ejecutable") },
            Contenido = hayContenido
                ? new OrigenContenido
                {
                    RutaEjecutable = exe,
                    Variante = variante,
                    CarpetaJuego = Uno(valores, "juego-carpeta") is { } jc ? RutaCompleta("juego-carpeta", jc) : juego?.Raiz ?? "",
                    CarpetaWorkshop = Uno(valores, "workshop") is { } w ? RutaCompleta("workshop", w) : "",
                    RutaManifiestoSteam = Uno(valores, "manifiesto-steam") is { } ms ? RutaCompleta("manifiesto-steam", ms) : "",
                    CarpetaPerfil = perfil,
                }
                : null,
        };

        var nivel = NivelSuceso.Info;
        if (Uno(valores, "nivel") is { } n && !Enum.TryParse(n, ignoreCase: true, out nivel)) throw new FormatException("--nivel: traza, info, aviso o error.");
        TimeSpan? vida = null;
        if (Uno(valores, "vida-maxima") is { } v)
        {
            if (!double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var segundos) || segundos is <= 0 or > 86_400)
                throw new FormatException("--vida-maxima: segundos, entre 0 y 86400.");
            vida = TimeSpan.FromSeconds(segundos);
        }

        if (valores.ContainsKey("publicar") && modo != ModoDeArranque.Crear) throw new FormatException("--publicar solo vale para el anfitrion.");
        if (valores.ContainsKey("publicar") && perfil.Length == 0) throw new FormatException("--publicar: hace falta --perfil (la carpeta que se publica).");

        var opciones = new OpcionesDeEjecucion
        {
            RutaDelRegistro = Uno(valores, "registro") is { } r ? RutaCompleta("registro", r) : Path.Combine(datos, "demonio.log"),
            Nivel = nivel,
            PublicarAlArrancar = valores.ContainsKey("publicar"),
            VidaMaxima = vida,
            Juego = juego,
            EntrarAlArrancar = valores.ContainsKey("juego-entrar"),
            TrazasDeJuego = valores.ContainsKey("juego-trazas"),
            EntradaDelJugador = valores.ContainsKey("juego-entrada"),
            JuegoDoble = doble,
            HeroesDelDoble = heroesDelDoble,
        };
        return (configuracion, opciones);
    }

    /// <summary>[E2] Las opciones <c>--juego-*</c>: null si el demonio va sin juego. Solo comprueba la forma y que
    /// nada apunte a la carpeta real del juego ni a las partidas reales (regla 1 de AGENTS.md); que el ejecutable
    /// este en la tabla de compilaciones lo comprueba el lanzador al arrancar.</summary>
    private static OpcionesDeLanzamiento? LeerJuego(Dictionary<string, List<string>> valores)
    {
        if (Uno(valores, "juego-raiz") is not { } jr)
        {
            foreach (var clave in new[] { "juego-usuario", "juego-plantillas", "juego-agente", "juego-ranura", "juego-semilla", "juego-ventana", "juego-entrar", "juego-trazas", "juego-entrada" })
                if (valores.ContainsKey(clave)) throw new FormatException($"--{clave} solo vale con --juego-raiz (la raiz espejo del juego que este demonio lanza).");
            return null;
        }

        var raiz = RutaCompleta("juego-raiz", jr);
        if (CarpetasProhibidas.EstaProhibida(raiz, out var motivo))
            throw new FormatException("--juego-raiz: tiene que ser una RAIZ ESPEJO (el juego escribe ahi su registro), no la carpeta del juego. " + motivo);
        var usuario = Uno(valores, "juego-usuario") is { } ju
            ? RutaCompleta("juego-usuario", ju)
            : throw new FormatException("--juego-usuario: con --juego-raiz hace falta el perfil de usuario cooperativo (sera el USERPROFILE del juego).");
        if (CarpetasProhibidas.EstaProhibida(Path.Combine(usuario, "Documents", "Darkest"), out motivo))
            throw new FormatException("--juego-usuario: tiene que ser un perfil PROPIO del cooperativo, no el del usuario de la maquina. " + motivo);
        var plantillas = Uno(valores, "juego-plantillas") is { } jp
            ? RutaCompleta("juego-plantillas", jp)
            : throw new FormatException("--juego-plantillas: con --juego-raiz hace falta la carpeta de plantillas de pantalla.");
        var agente = Uno(valores, "juego-agente") is { } ja ? RutaCompleta("juego-agente", ja) : Path.Combine(AppContext.BaseDirectory, "agente", "DDCoop.Agente.dll");

        var ranura = 1;
        if (Uno(valores, "juego-ranura") is { } r && (!int.TryParse(r, NumberStyles.None, CultureInfo.InvariantCulture, out ranura) || ranura != 1))
            throw new FormatException("--juego-ranura: de momento solo se maneja la ranura 1.");
        uint? semilla = null;
        if (Uno(valores, "juego-semilla") is { } s)
        {
            if (!uint.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out var n) || n is 0 or >= 2147483647)
                throw new FormatException("--juego-semilla: un entero de 1 a 2147483646.");
            semilla = n;
        }

        (int X, int Y)? ventana = null;
        if (Uno(valores, "juego-ventana") is { } v)
        {
            var xy = v.Split(',');
            if (xy.Length != 2 || !int.TryParse(xy[0], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var vx)
                || !int.TryParse(xy[1], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var vy))
                throw new FormatException("--juego-ventana: «x,y» en pixeles (p. ej. 6000,200).");
            ventana = (vx, vy);
        }

        return new OpcionesDeLanzamiento
        {
            Raiz = raiz, Usuario = usuario, Plantillas = plantillas, AgenteDll = agente, Ranura = ranura, Semilla = semilla, PosicionDeVentana = ventana,
        };
    }

    private static void LeerArgumentos(IReadOnlyList<string> argumentos, Dictionary<string, List<string>> valores)
    {
        for (var i = 0; i < argumentos.Count; i++)
        {
            var a = argumentos[i];
            if (!a.StartsWith("--", StringComparison.Ordinal)) throw new FormatException($"No se entiende «{a}»: las opciones empiezan por --.");
            var clave = a[2..];
            if (!Conocidas.Contains(clave)) throw new FormatException($"Opcion desconocida: --{clave}.");
            if (Banderas.Contains(clave))
            {
                valores[clave] = ["si"];
                continue;
            }

            if (i + 1 >= argumentos.Count) throw new FormatException($"--{clave}: falta su valor.");
            Anadir(valores, clave, argumentos[++i]);
        }
    }

    private static void LeerJson(string ruta, Dictionary<string, List<string>> valores)
    {
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(ruta));
            if (doc.RootElement.ValueKind != JsonValueKind.Object) throw new FormatException("--config: el JSON tiene que ser un objeto.");
            foreach (var propiedad in doc.RootElement.EnumerateObject())
            {
                if (!Conocidas.Contains(propiedad.Name) || propiedad.Name == "config") throw new FormatException($"--config: clave desconocida «{propiedad.Name}».");
                var elementos = propiedad.Value.ValueKind == JsonValueKind.Array ? propiedad.Value.EnumerateArray().ToArray() : [propiedad.Value];
                foreach (var elemento in elementos)
                {
                    switch (elemento.ValueKind)
                    {
                        case JsonValueKind.String:
                            Anadir(valores, propiedad.Name, elemento.GetString()!);
                            break;
                        case JsonValueKind.Number:
                            Anadir(valores, propiedad.Name, elemento.GetRawText());
                            break;
                        case JsonValueKind.True when Banderas.Contains(propiedad.Name):
                            valores[propiedad.Name] = ["si"];
                            break;
                        case JsonValueKind.False when Banderas.Contains(propiedad.Name):
                            break;
                        default:
                            throw new FormatException($"--config: «{propiedad.Name}» tiene un valor que no se entiende.");
                    }
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            throw new FormatException($"--config: no se pudo leer «{ruta}»: {ex.Message}");
        }
    }

    private static void Anadir(Dictionary<string, List<string>> valores, string clave, string valor)
    {
        if (!valores.TryGetValue(clave, out var lista)) valores[clave] = lista = new List<string>();
        lista.Add(valor);
    }

    /// <summary>El valor de una opcion que solo se puede dar una vez (o null si no esta).</summary>
    private static string? Uno(Dictionary<string, List<string>> valores, string clave)
    {
        if (!valores.TryGetValue(clave, out var lista)) return null;
        if (lista.Count > 1 && clave != "semilla") throw new FormatException($"--{clave}: se ha dado {lista.Count} veces.");
        return lista[0];
    }

    private static string RutaCompleta(string clave, string ruta)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(ruta)) throw new ArgumentException("ruta vacia");
            return Path.GetFullPath(ruta);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new FormatException($"--{clave}: «{ruta}» no es una ruta valida ({ex.Message}).");
        }
    }

    /// <summary>«ip:puerto» o «nombre:puerto» (la ultima «:» separa el puerto).</summary>
    internal static PuntoFinal LeerPuntoFinal(string clave, string texto)
    {
        var corte = texto.LastIndexOf(':');
        if (corte <= 0 || !int.TryParse(texto[(corte + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out var puerto) || puerto is < 0 or > 65535)
            throw new FormatException($"--{clave}: «{texto}» no es una direccion ip:puerto (puerto de 0 a 65535).");
        return new PuntoFinal(texto[..corte].Trim('[', ']'), puerto);
    }
}
