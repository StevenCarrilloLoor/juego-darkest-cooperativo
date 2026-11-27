using System.Globalization;
using System.Net;
using System.Net.Sockets;
using DDCoop.App.Logica;
using DDCoop.Juego;

namespace DDCoop.Instalador;

/// <summary>
/// La herramienta de consola del cooperativo. Órdenes: <c>preparar</c>, <c>detectar</c>, <c>red anunciar|buscar</c>,
/// <c>ayuda</c>. Códigos de salida: 0 bien, 1 no se cumplió lo pedido (no encontrado / nada descubierto), 2 error de uso.
/// </summary>
internal static class Programa
{
    public static int Main(string[] args)
    {
        // Lo lee una persona en la consola que abre Instalar.bat (que pone la pagina de codigos UTF-8): tildes bien.
        try
        {
            Console.OutputEncoding = new System.Text.UTF8Encoding(false);
        }
        catch (Exception ex) when (ex is IOException or System.Security.SecurityException)
        {
        }

        try
        {
            var orden = args.Length == 0 ? "ayuda" : args[0].TrimStart('-').ToLowerInvariant();
            return orden switch
            {
                "instalar" => Instalar(Opciones(args[1..])),
                "detectar" => Detectar(),
                "preparar" => Preparar(Opciones(args[1..])),
                "red" => Red(args[1..]),
                "ayuda" or "h" or "?" => Ayuda(),
                _ => Error($"orden desconocida «{args[0]}»"),
            };
        }
        catch (FalloNativo ex)
        {
            Console.Error.WriteLine("No se pudo: " + ex.Message);
            return 1;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine("Error de ficheros: " + ex.Message);
            return 1;
        }
    }

    // --------------------------------------------------------------------------------------------------------------

    /// <summary>[Paquete] Lo que hace Instalar.bat en el PC de un amigo (<see cref="InstalacionDelAmigo"/>). El paquete es la
    /// carpeta de encima de la de este programa (<c>&lt;paquete&gt;\app\DDCoop.Instalador.exe</c>) salvo que se diga otra.</summary>
    private static int Instalar(IReadOnlyDictionary<string, string> op)
    {
        var paquete = op.GetValueOrDefault("paquete", "");
        if (paquete.Trim().Length == 0) paquete = Directory.GetParent(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory))?.FullName ?? ".";
        var o = new OpcionesDeInstalacion
        {
            Paquete = paquete,                                       // «…\.» de Instalar.bat: GetFullPath lo normaliza
            Juego = op.GetValueOrDefault("juego", ""),
            Destino = op.GetValueOrDefault("destino", ""),
            Raiz = op.GetValueOrDefault("raiz", ""),
            Usuario = op.GetValueOrDefault("usuario", ""),
            Datos = op.GetValueOrDefault("datos", ""),
            AccesoEnEscritorio = !op.ContainsKey("sin-escritorio"),
            // [Lanzador, 20-oct-2026] Lo llama «Cooperativo Darkest Dungeon.exe»: frases sin Instalar.bat (un instalador viejo ignora la opcion).
            DesdeElLanzador = op.ContainsKey("desde-el-lanzador"),
        };
        var informe = InstalacionDelAmigo.Instalar(o);
        Console.WriteLine(InstalacionDelAmigo.Contar(informe));
        return informe.Listo ? 0 : 1;
    }

    private static int Detectar()
    {
        var r = LocalizadorDeSteam.Detectar();
        Console.WriteLine("Steam (del registro): " + (r.SteamPath ?? "no encontrado"));
        Console.WriteLine("Carpetas donde busqué Darkest Dungeon:");
        foreach (var c in r.Candidatas) Console.WriteLine("  - " + c);
        if (r.Encontrado)
        {
            Console.WriteLine("ENCONTRADO: " + r.Carpeta);
            return 0;
        }

        Console.WriteLine("NO ENCONTRADO: " + r.Motivo);
        Console.WriteLine("Dímelo tú: preparar --juego \"<ruta a ...\\steamapps\\common\\DarkestDungeon>\"");
        return 1;
    }

    private static int Preparar(IReadOnlyDictionary<string, string> op)
    {
        var paquete = op.GetValueOrDefault("paquete", AppContext.BaseDirectory);
        var destino = op.GetValueOrDefault("datos", Path.Combine(paquete, "datos-cooperativo"));
        var juego = op.GetValueOrDefault("juego", "");
        if (juego.Length == 0)
        {
            var r = LocalizadorDeSteam.Detectar();
            if (!r.Encontrado)
            {
                Console.Error.WriteLine("No encontré Darkest Dungeon solo. " + r.Motivo);
                Console.Error.WriteLine("Pásame la ruta: preparar --juego \"<...\\steamapps\\common\\DarkestDungeon>\"");
                return 1;
            }

            juego = r.Carpeta!;
            Console.WriteLine("Juego encontrado solo: " + juego);
        }

        var informe = PreparacionCooperativa.Preparar(juego, destino, paquete, crearLanzador: !op.ContainsKey("sin-lanzador"));
        Console.WriteLine("Preparado el cooperativo en: " + destino);
        foreach (var p in informe.Pasos) Console.WriteLine("  · " + p);
        Console.WriteLine();
        Console.WriteLine(PreparacionCooperativa.AvisoAntivirus);
        if (!informe.PaqueteCompleto) return 1;
        Console.WriteLine();
        Console.WriteLine("Listo. Abre " + (informe.Lanzador.Length > 0 ? informe.Lanzador : "DDCoop.App.exe") + " para jugar.");
        return 0;
    }

    // --------------------------------------------------------------------------------------------------------------
    // red: arnés del descubrimiento para la prueba de DOS PROCESOS en loopback (sin tocar el cortafuegos).
    // --------------------------------------------------------------------------------------------------------------

    private static int Red(string[] args)
    {
        if (args.Length == 0) return Error("uso: red anunciar|buscar ...");
        var op = Opciones(args[1..]);
        return args[0].ToLowerInvariant() switch
        {
            "anunciar" => RedAnunciar(op),
            "buscar" => RedBuscar(op),
            _ => Error($"red: «{args[0]}» no es anunciar ni buscar"),
        };
    }

    private static int RedAnunciar(IReadOnlyDictionary<string, string> op)
    {
        var dir = op.GetValueOrDefault("dir", "127.0.0.1:34333");
        var destino = PuntoFinal(op.GetValueOrDefault("destino", "127.0.0.1:" + Descubrimiento.PuertoDescubrimiento));
        if (destino is null) return Error("destino inválido (ip:puerto)");
        var segundos = Doble(op, "segundos", 3);
        var difundir = op.ContainsKey("difundir");
        var anuncio = new AnuncioDePartida(
            op.GetValueOrDefault("id", Guid.NewGuid().ToString("N")),
            op.GetValueOrDefault("nombre", "Ana"), op.GetValueOrDefault("partida", "Partida de prueba"),
            Entero(op, "jug", 1), Entero(op, "max", 4), dir, op.GetValueOrDefault("ver", "pruebas"),
            op.GetValueOrDefault("juego", "sin juego"));
        using var anunciador = new AnunciadorDePartida([destino], difusion: difundir, intervalo: TimeSpan.FromSeconds(1));
        anunciador.Anunciar(anuncio);
        Console.WriteLine($"Anunciando «{anuncio.Etiqueta}» a {destino} durante {segundos:0} s…");
        Thread.Sleep(TimeSpan.FromSeconds(segundos));
        return 0;
    }

    private static int RedBuscar(IReadOnlyDictionary<string, string> op)
    {
        var bind = IPAddress.TryParse(op.GetValueOrDefault("bind", "127.0.0.1"), out var ip) ? ip : IPAddress.Loopback;
        var puerto = Entero(op, "puerto", Descubrimiento.PuertoDescubrimiento);
        var segundos = Doble(op, "segundos", 4);
        var vistas = new HashSet<string>(StringComparer.Ordinal);
        using var buscador = new BuscadorDePartidas(bind, puerto);
        buscador.AlCambiar += partidas =>
        {
            foreach (var p in partidas)
                if (vistas.Add(p.IdAnfitrion))
                    Console.WriteLine($"PARTIDA dir={p.Direccion} anf=\"{p.NombreAnfitrion}\" partida=\"{p.NombrePartida}\" jug={p.Jugadores}/{p.MaxJugadores} juego=\"{p.Juego}\"");
        };
        Console.WriteLine($"Buscando en {bind}:{puerto} durante {segundos:0} s…");
        Thread.Sleep(TimeSpan.FromSeconds(segundos));
        Console.WriteLine($"ENCONTRADAS={vistas.Count}");
        return vistas.Count > 0 ? 0 : 1;
    }

    // --------------------------------------------------------------------------------------------------------------

    private static int Ayuda()
    {
        Console.WriteLine("DDCoop.Instalador — herramienta de consola del cooperativo de Darkest Dungeon 1");
        Console.WriteLine("  instalar [--juego <ruta>] [--destino <carpeta>] [--raiz <carpeta>] [--usuario <carpeta>] [--datos <carpeta>] [--paquete <carpeta>] [--sin-escritorio] [--desde-el-lanzador]");
        Console.WriteLine("                                   lo que hace Instalar.bat: comprueba el paquete y el runtime, encuentra TU juego (solo lo lee),");
        Console.WriteLine("                                   prepara la raíz espejo y el perfil cooperativo (por defecto en %USERPROFILE%\\DDCoop-Darkest),");
        Console.WriteLine("                                   configura la App y deja un acceso para abrirla");
        Console.WriteLine("  detectar                         dice qué Darkest Dungeon encontraría (solo lectura)");
        Console.WriteLine("  preparar [--juego <ruta>] [--datos <carpeta>] [--paquete <carpeta>] [--sin-lanzador]");
        Console.WriteLine("                                   prepara la raíz espejo y el perfil cooperativo desde TU juego");
        Console.WriteLine("  red anunciar --dir <ip:puerto> [--destino <ip:puerto>] [--nombre N] [--partida P] [--jug J] [--max M] [--segundos S] [--difundir]");
        Console.WriteLine("  red buscar [--bind <ip>] [--puerto P] [--segundos S]");
        Console.WriteLine($"El descubrimiento usa UDP {Descubrimiento.PuertoDescubrimiento} (NO el 34333 del cooperativo ni el 33333 del juego).");
        return 0;
    }

    private static int Error(string texto)
    {
        Console.Error.WriteLine("DDCoop.Instalador: " + texto);
        Ayuda();
        return 2;
    }

    /// <summary>Lee <c>--clave valor</c> y <c>--bandera</c> (sin valor) en un diccionario.</summary>
    private static IReadOnlyDictionary<string, string> Opciones(string[] args)
    {
        var d = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 0; i < args.Length; i++)
        {
            if (!args[i].StartsWith("--", StringComparison.Ordinal)) continue;
            var clave = args[i][2..].ToLowerInvariant();
            if (i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal)) { d[clave] = args[++i]; }
            else d[clave] = "";
        }

        return d;
    }

    private static int Entero(IReadOnlyDictionary<string, string> op, string clave, int porDefecto) =>
        op.TryGetValue(clave, out var s) && int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : porDefecto;

    private static double Doble(IReadOnlyDictionary<string, string> op, string clave, double porDefecto) =>
        op.TryGetValue(clave, out var s) && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? n : porDefecto;

    private static IPEndPoint? PuntoFinal(string ipPuerto)
    {
        var corte = ipPuerto.LastIndexOf(':');
        if (corte <= 0 || !IPAddress.TryParse(ipPuerto[..corte], out var ip)
                       || !int.TryParse(ipPuerto[(corte + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out var p) || p is < 1 or > 65535)
            return null;
        return new IPEndPoint(ip, p);
    }
}
