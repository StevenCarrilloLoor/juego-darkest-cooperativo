using System.Globalization;
using System.Text.Json;
using System.Xml;

namespace DDCoop.App.Logica;

/// <summary>
/// [Paquete, M1] LOS NOMBRES DEL MUNDO REAL de habilidades, monstruos y objetos, sacados de los ficheros de idioma del
/// PROPIO juego del jugador: <c>localization\*.string_table.xml</c> de su instalacion (o de la raiz espejo, que lo enlaza) y
/// de cada <c>dlc\*\localization\</c>. Solo se LEEN. Cada fichero trae todos los idiomas
/// (<c>&lt;language id="spanish"&gt;&lt;entry id="combat_skill_name_vestal_gods_hand"&gt;Mano de luz&lt;/entry&gt;</c>, MEDIDO
/// en la instalacion del dueno el 16-oct-2026): se usa el idioma del juego y, si una entrada falta en el, la inglesa.
/// Lo que no se encuentra devuelve null: quien cuenta la accion dice entonces una forma llana generica («una habilidad»,
/// «un enemigo»), nunca el identificador.
/// Claves (MEDIDAS): habilidad de combate <c>combat_skill_name_&lt;clase&gt;_&lt;id&gt;</c>, de campamento
/// <c>camping_skill_name_&lt;id&gt;</c> (en MAYUSCULAS), monstruo <c>str_monstername_&lt;clase&gt;</c> (con su variante
/// <c>_A</c>), objeto <c>str_inventory_title_&lt;tipo&gt;&lt;id&gt;</c> y clase de heroe <c>hero_class_name_&lt;clase&gt;</c>.
/// </summary>
public sealed class NombresDelJuego
{
    public const string Ingles = "english";

    /// <summary>Los prefijos de clave que se guardan (el resto de los ~170 000 textos del juego no hace falta).</summary>
    private static readonly string[] Prefijos = ["combat_skill_name_", "camping_skill_name_", "str_monstername_", "str_inventory_title_", "hero_class_name_"];

    private readonly Dictionary<string, string> _idioma;
    private readonly Dictionary<string, string> _ingles;
    private readonly Task<(Dictionary<string, string>, Dictionary<string, string>, int)>? _carga;

    private NombresDelJuego(string idioma, Dictionary<string, string> textos, Dictionary<string, string> ingles, int ficheros, string origen)
    {
        Idioma = idioma;
        _idioma = textos;
        _ingles = ingles;
        Ficheros = ficheros;
        Origen = origen;
    }

    private NombresDelJuego(string idioma, string origen, Task<(Dictionary<string, string>, Dictionary<string, string>, int)> carga)
        : this(idioma, new(), new(), 0, origen)
    {
        _carga = carga;
    }

    /// <summary>Sin ningun nombre (sin juego real, o el juego de mentira): todo sale en su forma generica.</summary>
    public static NombresDelJuego Ninguno { get; } = new(Ingles, new(), new(), 0, "");

    /// <summary>El idioma del juego (<c>spanish</c>, <c>english</c>...).</summary>
    public string Idioma { get; }

    /// <summary>De donde se leyeron (la carpeta del juego o de la raiz espejo), o "" si de ninguna parte.</summary>
    public string Origen { get; }

    /// <summary>Cuantos ficheros de idioma se leyeron.</summary>
    public int Ficheros { get; private set; }

    /// <summary>¿Ya estan leidos? (la carga en segundo plano tarda menos de un segundo).</summary>
    public bool Listos => _carga is null || _carga.IsCompleted;

    /// <summary>Cuantos textos se tienen en el idioma del juego (0 = solo ingles o nada).</summary>
    public int EnSuIdioma => Diccionarios().Idioma.Count;

    public int EnIngles => Diccionarios().Ingles.Count;

    /// <summary>Nombre de una habilidad de COMBATE de un heroe de esa clase (<c>vestal</c>, <c>gods_hand</c> -> «Mano de luz»).</summary>
    public string? Habilidad(string? claseDeHeroe, string id)
    {
        if (string.IsNullOrWhiteSpace(claseDeHeroe) || string.IsNullOrWhiteSpace(id)) return null;
        return Buscar($"combat_skill_name_{claseDeHeroe}_{id}");
    }

    /// <summary>Nombre de una habilidad de CAMPAMENTO (<c>first_aid</c> -> «Cuidar heridas»; el juego las guarda en mayusculas).</summary>
    public string? HabilidadDeCampamento(string id) =>
        string.IsNullOrWhiteSpace(id) ? null : Capitalizar(Buscar("camping_skill_name_" + id));

    /// <summary>Nombre de un monstruo por su clase (<c>skeleton_militia_A</c> -> «Soldado óseo»). Si esa variante no tiene
    /// nombre propio se prueba la <c>_A</c> de la misma familia.</summary>
    public string? Monstruo(string? clase)
    {
        if (string.IsNullOrWhiteSpace(clase)) return null;
        if (Buscar("str_monstername_" + clase) is { } n) return n;
        var corte = clase.LastIndexOf('_');
        if (corte > 0 && clase.Length - corte == 2 && char.IsUpper(clase[^1])) return Buscar("str_monstername_" + clase[..corte] + "_A");
        return Buscar("str_monstername_" + clase + "_A");
    }

    /// <summary>Nombre de un objeto del inventario (<c>bandage</c> -> «Venda»): <c>str_inventory_title_supply&lt;id&gt;</c> o
    /// <c>str_inventory_title_&lt;id&gt;</c>.</summary>
    public string? Objeto(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        return Buscar("str_inventory_title_supply" + id) ?? Buscar("str_inventory_title_" + id);
    }

    /// <summary>Nombre de la clase de un heroe (<c>plague_doctor</c> -> «Doctora de la peste»).</summary>
    public string? ClaseDeHeroe(string clase) => string.IsNullOrWhiteSpace(clase) ? null : Buscar("hero_class_name_" + clase);

    private string? Buscar(string clave)
    {
        var (idioma, ingles) = Diccionarios();
        return idioma.TryGetValue(clave, out var t) && t.Trim().Length > 0 ? t.Trim()
            : ingles.TryGetValue(clave, out var e) && e.Trim().Length > 0 ? e.Trim() : null;
    }

    private (Dictionary<string, string> Idioma, Dictionary<string, string> Ingles) Diccionarios()
    {
        if (_carga is null) return (_idioma, _ingles);
        if (!_carga.IsCompletedSuccessfully) return (_idioma, _ingles);   // aun leyendo (o fallo): generico
        var (a, b, n) = _carga.Result;
        Ficheros = n;
        return (a, b);
    }

    /// <summary>«WOUND CARE» -> «Wound care» (solo si viene entero en mayusculas).</summary>
    private static string? Capitalizar(string? texto)
    {
        if (texto is null) return null;
        if (texto.Any(char.IsLower) || !texto.Any(char.IsLetter)) return texto;
        var bajo = texto.ToLower(CultureInfo.InvariantCulture);
        return char.ToUpper(bajo[0], CultureInfo.InvariantCulture) + bajo[1..];
    }

    // ------------------------------------------------------------------------------------------------------------
    // Leer
    // ------------------------------------------------------------------------------------------------------------

    /// <summary>Los ficheros de idioma de un juego (o de su raiz espejo): los de <c>localization\</c> y los de cada
    /// <c>dlc\*\localization\</c>, el juego base primero y el Butcher's Circus (<c>arena</c>) el ultimo. Solo mira esas
    /// carpetas, sin recorrer nada mas (la raiz espejo esta llena de enlaces al juego).</summary>
    public static IReadOnlyList<string> FicherosDeIdioma(string carpetaDelJuego)
    {
        var salida = new List<string>();
        void De(string carpeta)
        {
            if (!Directory.Exists(carpeta)) return;
            salida.AddRange(Directory.GetFiles(carpeta, "*.string_table.xml", SearchOption.TopDirectoryOnly).OrderBy(f => f, StringComparer.OrdinalIgnoreCase));
        }

        try
        {
            De(Path.Combine(carpetaDelJuego, "localization"));
            var dlc = Path.Combine(carpetaDelJuego, "dlc");
            if (Directory.Exists(dlc))
                foreach (var d in Directory.GetDirectories(dlc, "*", SearchOption.TopDirectoryOnly)
                             .OrderBy(d => Path.GetFileName(d).Contains("arena", StringComparison.OrdinalIgnoreCase) ? 1 : 0).ThenBy(d => d, StringComparer.OrdinalIgnoreCase))
                    De(Path.Combine(d, "localization"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // sin permiso o carpeta rara: se queda con lo que haya podido listar
        }

        return salida;
    }

    /// <summary>Lee los nombres del juego en <paramref name="carpetaDelJuego"/> en <paramref name="idioma"/> (null = ingles),
    /// ya mismo. Lo que no se pueda leer se salta (nunca falla: en el peor caso, sin nombres).</summary>
    public static NombresDelJuego Leer(string carpetaDelJuego, string? idioma)
    {
        var i = NormalizarIdioma(idioma);
        var (a, b, n) = LeerFicheros(FicherosDeIdioma(carpetaDelJuego), i);
        return new NombresDelJuego(i, a, b, n, carpetaDelJuego);
    }

    /// <summary>Como <see cref="Leer"/>, pero en segundo plano: los nombres estan en cuanto acaba (menos de un segundo) y,
    /// mientras, todo sale en su forma generica.</summary>
    public static NombresDelJuego EnSegundoPlano(string carpetaDelJuego, string? idioma)
    {
        var i = NormalizarIdioma(idioma);
        return new NombresDelJuego(i, carpetaDelJuego, Task.Run(() => LeerFicheros(FicherosDeIdioma(carpetaDelJuego), i)));
    }

    /// <summary>Espera a que termine la carga en segundo plano (pruebas y diagnostico). True si ya estan.</summary>
    public bool Esperar(TimeSpan plazo)
    {
        if (_carga is null) return true;
        try
        {
            return _carga.Wait(plazo);
        }
        catch (AggregateException)
        {
            return true;
        }
    }

    /// <summary>Desde textos ya conocidos (pruebas): (idioma, clave, texto).</summary>
    public static NombresDelJuego Desde(string idioma, IEnumerable<(string Idioma, string Clave, string Texto)> textos)
    {
        var i = NormalizarIdioma(idioma);
        var a = new Dictionary<string, string>(StringComparer.Ordinal);
        var b = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (l, c, t) in textos)
        {
            if (l == i) a.TryAdd(c, t);
            if (l == Ingles) b.TryAdd(c, t);
        }

        return new NombresDelJuego(i, a, b, 0, "");
    }

    /// <summary>Lee uno o varios ficheros <c>.string_table.xml</c> (o flujos en las pruebas). El primero que da una clave
    /// gana (el juego base antes que los DLC).</summary>
    internal static (Dictionary<string, string> Idioma, Dictionary<string, string> Ingles, int Ficheros) LeerFicheros(IEnumerable<string> rutas, string idioma,
        IReadOnlyList<string>? prefijos = null)
    {
        var a = new Dictionary<string, string>(StringComparer.Ordinal);
        var b = new Dictionary<string, string>(StringComparer.Ordinal);
        var n = 0;
        foreach (var ruta in rutas)
        {
            try
            {
                using var f = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16);
                LeerTabla(f, idioma, a, b, prefijos);
                n++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or XmlException)
            {
                // un fichero que no se puede leer no impide los demas
            }
        }

        return (a, b, n);
    }

    internal static void LeerTabla(Stream flujo, string idioma, Dictionary<string, string> enSuIdioma, Dictionary<string, string> ingles,
        IReadOnlyList<string>? prefijos = null)
    {
        var claves = prefijos ?? Prefijos;
        var ajustes = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, IgnoreComments = true, IgnoreWhitespace = true, IgnoreProcessingInstructions = true, CheckCharacters = false };
        using var x = XmlReader.Create(flujo, ajustes);
        Dictionary<string, string>? destino = null;
        // Ojo: Skip() y ReadElementContentAsString() ya dejan el lector en el nodo SIGUIENTE; tras ellos no se llama a
        // Read() (si no, se saltaria una entrada de cada dos).
        x.Read();
        while (!x.EOF)
        {
            if (x.NodeType != XmlNodeType.Element)
            {
                x.Read();
                continue;
            }

            if (x.Name == "language")
            {
                var id = x.GetAttribute("id") ?? "";
                destino = id == idioma ? enSuIdioma : id == Ingles ? ingles : null;
                if (destino is null) x.Skip();       // otro idioma: entero fuera
                else x.Read();
                continue;
            }

            if (x.Name == "entry" && destino is not null)
            {
                var clave = x.GetAttribute("id") ?? "";
                if (claves.Any(p => clave.StartsWith(p, StringComparison.Ordinal))) destino.TryAdd(clave, x.ReadElementContentAsString());
                else x.Skip();
                continue;
            }

            x.Read();
        }
    }

    // ------------------------------------------------------------------------------------------------------------
    // [Lanzador, 20-oct-2026] Los contenidos descargables (DLC) con el nombre que les da el juego
    // ------------------------------------------------------------------------------------------------------------

    /// <summary>El prefijo de clave del nombre de un DLC en la pantalla «Activar contenido adicional» del juego.</summary>
    public const string PrefijoDeContenido = "str_dlc_title_";

    /// <summary>La clave de un DLC a partir de su carpeta en <c>dlc\</c>: lo que va detras del numero de Steam
    /// (<c>580100_crimson_court</c> -> <c>crimson_court</c>, <c>1117860_arena_mp</c> -> <c>arena_mp</c>); sin numero, el nombre entero.</summary>
    public static string ClaveDeContenido(string carpeta)
    {
        var n = Path.GetFileName(Path.TrimEndingDirectorySeparator(carpeta.Trim()));
        var corte = n.IndexOf('_');
        return corte > 0 && n[..corte].All(char.IsAsciiDigit) ? n[(corte + 1)..] : n;
    }

    /// <summary>Los nombres de los DLC tal como los ensena el juego (<c>str_dlc_title_&lt;clave&gt;</c> de SUS ficheros de idioma, en
    /// <paramref name="idioma"/> y si no en ingles), por clave de <see cref="ClaveDeContenido"/>. MEDIDO en la instalacion del dueno
    /// (20-oct-2026, solo lectura), en espanol: arena_mp «The Butcher's Circus», musketeer «Mosquetera», fires_edge «The Fire's Edge»,
    /// crimson_court «Crimson Court», shieldbreaker «Rompescudos» (en su propio fichero, <c>dlc\702540_shieldbreaker\localization</c>),
    /// color_of_madness «Color of Madness». Solo se LEE; lo que no se pueda leer se salta.</summary>
    public static IReadOnlyDictionary<string, string> NombresDeContenidos(string carpetaDelJuego, string? idioma)
    {
        var (a, b, _) = LeerFicheros(FicherosDeIdioma(carpetaDelJuego), NormalizarIdioma(idioma), [PrefijoDeContenido]);
        var nombres = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (clave, texto) in a.Concat(b))
            if (texto.Trim().Length > 0) nombres.TryAdd(clave[PrefijoDeContenido.Length..], texto.Trim());   // su idioma primero
        return nombres;
    }

    /// <summary>El idioma del juego del perfil cooperativo: <c>data.values.language</c> de su
    /// <c>Documents\Darkest\persist.options.json</c> (texto JSON, MEDIDO). Null si no hay o no se puede leer.</summary>
    public static string? IdiomaDelPerfil(string carpetaDeUsuario)
    {
        try
        {
            var ruta = Path.Combine(carpetaDeUsuario, "Documents", "Darkest", "persist.options.json");
            if (!File.Exists(ruta)) return null;
            using var doc = JsonDocument.Parse(File.ReadAllText(ruta));
            return doc.RootElement.TryGetProperty("data", out var d) && d.TryGetProperty("values", out var v) && v.TryGetProperty("language", out var l)
                   && l.ValueKind == JsonValueKind.String ? l.GetString() : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    private static string NormalizarIdioma(string? idioma) =>
        string.IsNullOrWhiteSpace(idioma) ? Ingles : idioma.Trim().ToLowerInvariant();
}
