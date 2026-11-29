using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace DDCoop.Juego;

/// <summary>Tipo de cada suceso reconocido en app.log.</summary>
public enum TipoSuceso
{
    TiradaAzar,            // Name: GEN Random ...: ... [Value: ...] Seed: N
    Resiembra,            // Name: GEN Reseed seed N
    LecturaSemilla,       // Name: GEN Get seed N
    SemillaInicial,       // Setting random seed: N (0xN)
    CambioEstadoCombate,  // Battle: state change to bs_X, (from bs_Y)
    PosicionActor,        // [CB] RERANK-POS guid=N (clase) ... pos=P ... targetX=X
    Zona,                 // move to area 'coAB', tile N
    Baldosa,              // Moved onto areatile N
    Puerta,               // Door!
    InicioCombate,        // Battle!
    MonstruosDerrotados,  // Monsters defeated!
    MuerteActor,          // Actor with GUID N and name X death start/finish
    Probabilidad,         // Chance to hit: 0.725
    TiradaAcierto,        // Roll to hit: 0.4555
    EntradaActiva,        // TownController/DungeonController: m_IsInputActive=0|1
    Narracion,            // Narration: entry type: ...
    Botin,                // Loot: Rolled ...
    CargaTerminada,       // Total Time loading / "heroes = 0.000000"
    Enet,                 // ENET: ...
    OpcionArranque,       // option: X
    ReclutaGenerado,      // Roster::GenerateRandomHero: Generating hero of class X
    Otro
}

/// <summary>Un suceso del registro. `Datos` lleva los campos parseados segun el tipo; `Linea` es el texto crudo
/// (sin el salto final). Equivale a las tiradas y sucesos que leen darkest.py y comparar_trazas.py.</summary>
public sealed class Suceso
{
    public TipoSuceso Tipo { get; init; }
    public string Linea { get; init; } = "";
    public IReadOnlyDictionary<string, string> Datos { get; init; } = Vacio;
    private static readonly Dictionary<string, string> Vacio = new();

    /// <summary>¿Cuenta como "tirada del azar" en el sentido de comparar_trazas (Random, Reseed o Get seed)?</summary>
    public bool EsTiradaDeAzar => Tipo is TipoSuceso.TiradaAzar or TipoSuceso.Resiembra or TipoSuceso.LecturaSemilla;

    /// <summary>[28-nov-2026] ¿Es la CARGA de una campana (`as_load_campaign - LoadProfile()`)? Lo que el juego sabia antes
    /// (zona, combate) era de otra partida o del menu.</summary>
    public bool EsCargaDeCampana => Tipo == TipoSuceso.Otro && Linea.Contains("as_load_campaign", StringComparison.Ordinal);

    /// <summary>¿Cuenta como "suceso de juego" en el sentido de comparar_trazas?</summary>
    public bool EsSucesoDeJuego => Tipo is TipoSuceso.Zona or TipoSuceso.Baldosa or TipoSuceso.InicioCombate
        or TipoSuceso.Puerta or TipoSuceso.MonstruosDerrotados or TipoSuceso.Probabilidad or TipoSuceso.TiradaAcierto
        or TipoSuceso.CambioEstadoCombate or TipoSuceso.PosicionActor;

    public string this[string clave] => Datos.TryGetValue(clave, out string? v) ? v : "";

    public override string ToString() => $"{Tipo}: {Linea}";
}

/// <summary>
/// Reconoce lineas de app.log y las convierte en <see cref="Suceso"/>. Las expresiones vienen de darkest.py,
/// guiones\comparar_trazas.py y la seccion 3.4 del AGENTS.md del laboratorio. Lo no reconocido sale como
/// <see cref="TipoSuceso.Otro"/> con el texto. Dos usos: analisis de un fichero entero
/// (<see cref="AnalizarFichero"/>) y seguimiento incremental de un fichero que crece (<see cref="Seguidor"/>).
/// </summary>
public static partial class RegistroDelJuego
{
    // El generador puede ser vacio (anonimo): se devuelve "-" como en comparar_trazas (m.group(1) or "-").
    [GeneratedRegex(@"Name: (\w*) (Random .*|Reseed seed \d+|Get seed \d+)$")]
    private static partial Regex ReTirada();

    [GeneratedRegex(@"Name:\s*(\w*)\s*Random\s+([^:]+):\s*(.*?)\s*Seed:\s*(\d+)\s*$")]
    private static partial Regex ReRandom();

    [GeneratedRegex(@"Name: (\w*) (Reseed|Get) seed (\d+)")]
    private static partial Regex ReSemillaGen();

    [GeneratedRegex(@"Setting random seed: (\d+) \(0x([0-9a-fA-F]+)\)")]
    private static partial Regex ReSemillaInicial();

    [GeneratedRegex(@"Battle: state change to (\w+), \(from (\w+)\)")]
    private static partial Regex ReEstado();

    [GeneratedRegex(@"\[CB\] RERANK-POS guid=(\d+) \((\w+)\) spacingIndex=(\d+) rank=0x(\w+) pos=(\d+) curX=([\d.]+) -> targetX=([\d.]+)")]
    private static partial Regex ReActor();

    [GeneratedRegex(@"move to area '(\w+)', tile (\d+)")]
    private static partial Regex ReZona();

    [GeneratedRegex(@"Moved onto areatile (\d+)")]
    private static partial Regex ReBaldosa();

    [GeneratedRegex(@"Actor with GUID (\d+) and name (.+?) (?:: .+ )?death (start|finish)")]
    private static partial Regex ReMuerte();

    [GeneratedRegex(@"Chance to hit: ([\d.]+)")]
    private static partial Regex ReProbabilidad();

    [GeneratedRegex(@"Roll to hit: ([\d.]+)")]
    private static partial Regex ReTiradaAcierto();

    [GeneratedRegex(@"(\w+Controller): m_IsInputActive=(\d)")]
    private static partial Regex ReEntrada();

    [GeneratedRegex(@"Narration: entry type: (\S+)")]
    private static partial Regex ReNarracion();

    [GeneratedRegex(@"Loot: Rolled (\w+):(\S+) (.+?) in LootTable:(\w+)")]
    private static partial Regex ReBotin();

    [GeneratedRegex(@"Roster::GenerateRandomHero: Generating hero of class (\w+)")]
    private static partial Regex ReRecluta();

    /// <summary>Clasifica UNA linea de app.log. Nunca lanza.</summary>
    public static Suceso Clasificar(string linea)
    {
        linea = linea.TrimEnd('\r', '\n');
        Match m;

        if ((m = ReTirada().Match(linea)).Success)
        {
            string gen = m.Groups[1].Value.Length == 0 ? "-" : m.Groups[1].Value;
            string resto = m.Groups[2].Value;
            if (resto.StartsWith("Reseed", StringComparison.Ordinal) || resto.StartsWith("Get", StringComparison.Ordinal))
            {
                Match ms = ReSemillaGen().Match(linea);
                return new Suceso
                {
                    Tipo = resto.StartsWith("Reseed", StringComparison.Ordinal) ? TipoSuceso.Resiembra : TipoSuceso.LecturaSemilla,
                    Linea = linea,
                    Datos = new Dictionary<string, string> { ["generador"] = gen, ["semilla"] = ms.Success ? ms.Groups[3].Value : "" }
                };
            }
            var datos = new Dictionary<string, string> { ["generador"] = gen };
            Match mr = ReRandom().Match(linea);
            if (mr.Success)
            {
                datos["clase"] = mr.Groups[2].Value.Trim();
                datos["semilla"] = mr.Groups[4].Value;
                string cola = mr.Groups[3].Value.Trim();
                int v = cola.LastIndexOf("Value:", StringComparison.Ordinal);
                if (v >= 0) datos["valor"] = cola[(v + 6)..].Trim();
                else datos["valor"] = cola;       // "Random uniform: 0.096" no trae Value:
            }
            return new Suceso { Tipo = TipoSuceso.TiradaAzar, Linea = linea, Datos = datos };
        }

        if ((m = ReEstado().Match(linea)).Success)
            return new Suceso { Tipo = TipoSuceso.CambioEstadoCombate, Linea = linea,
                Datos = new Dictionary<string, string> { ["a"] = m.Groups[1].Value, ["de"] = m.Groups[2].Value } };

        if ((m = ReActor().Match(linea)).Success)
            return new Suceso { Tipo = TipoSuceso.PosicionActor, Linea = linea, Datos = new Dictionary<string, string>
            {
                ["guid"] = m.Groups[1].Value, ["clase"] = m.Groups[2].Value, ["rango"] = m.Groups[5].Value,
                ["x"] = m.Groups[7].Value, ["mascara"] = m.Groups[4].Value   // [E3b] rank=0xM: mascara de los rangos que ocupa
            } };

        if ((m = ReZona().Match(linea)).Success)
            return new Suceso { Tipo = TipoSuceso.Zona, Linea = linea,
                Datos = new Dictionary<string, string> { ["zona"] = m.Groups[1].Value, ["baldosa"] = m.Groups[2].Value } };

        if ((m = ReBaldosa().Match(linea)).Success)
            return new Suceso { Tipo = TipoSuceso.Baldosa, Linea = linea,
                Datos = new Dictionary<string, string> { ["baldosa"] = m.Groups[1].Value } };

        if (linea.Contains("Door!", StringComparison.Ordinal))
            return new Suceso { Tipo = TipoSuceso.Puerta, Linea = linea };

        if (linea.Contains("Battle!", StringComparison.Ordinal))
            return new Suceso { Tipo = TipoSuceso.InicioCombate, Linea = linea };

        if (linea.Contains("Monsters defeated!", StringComparison.Ordinal))
            return new Suceso { Tipo = TipoSuceso.MonstruosDerrotados, Linea = linea };

        if ((m = ReProbabilidad().Match(linea)).Success)
            return new Suceso { Tipo = TipoSuceso.Probabilidad, Linea = linea,
                Datos = new Dictionary<string, string> { ["probabilidad"] = m.Groups[1].Value } };

        if ((m = ReTiradaAcierto().Match(linea)).Success)
            return new Suceso { Tipo = TipoSuceso.TiradaAcierto, Linea = linea,
                Datos = new Dictionary<string, string> { ["tirada"] = m.Groups[1].Value } };

        // --- de aqui para abajo, tipos que NO cuentan ni como tirada ni como suceso de juego ---
        if ((m = ReMuerte().Match(linea)).Success)
            return new Suceso { Tipo = TipoSuceso.MuerteActor, Linea = linea, Datos = new Dictionary<string, string>
                { ["guid"] = m.Groups[1].Value, ["nombre"] = m.Groups[2].Value, ["fase"] = m.Groups[3].Value } };

        if ((m = ReEntrada().Match(linea)).Success)
            return new Suceso { Tipo = TipoSuceso.EntradaActiva, Linea = linea, Datos = new Dictionary<string, string>
            {
                ["donde"] = m.Groups[1].Value.StartsWith("Town", StringComparison.Ordinal) ? "pueblo" : "mazmorra",
                ["activa"] = m.Groups[2].Value == "1" ? "si" : "no"
            } };

        if ((m = ReNarracion().Match(linea)).Success)
            return new Suceso { Tipo = TipoSuceso.Narracion, Linea = linea,
                Datos = new Dictionary<string, string> { ["tipo"] = m.Groups[1].Value } };

        if ((m = ReBotin().Match(linea)).Success)
            return new Suceso { Tipo = TipoSuceso.Botin, Linea = linea, Datos = new Dictionary<string, string>
                { ["clase"] = m.Groups[1].Value, ["id"] = m.Groups[2].Value, ["objeto"] = m.Groups[3].Value, ["tabla"] = m.Groups[4].Value } };

        if ((m = ReSemillaInicial().Match(linea)).Success)
            return new Suceso { Tipo = TipoSuceso.SemillaInicial, Linea = linea,
                Datos = new Dictionary<string, string> { ["semilla"] = m.Groups[1].Value, ["hex"] = m.Groups[2].Value } };

        if ((m = ReRecluta().Match(linea)).Success)
            return new Suceso { Tipo = TipoSuceso.ReclutaGenerado, Linea = linea,
                Datos = new Dictionary<string, string> { ["clase"] = m.Groups[1].Value } };

        if (linea.Contains("Total Time loading", StringComparison.Ordinal) || Regex.IsMatch(linea, @"^\s*Time loading heroes\b")
            || linea.Contains("heroes = 0.000000", StringComparison.Ordinal) || linea.Contains("Continue pressed in Loading Screen", StringComparison.Ordinal))
            return new Suceso { Tipo = TipoSuceso.CargaTerminada, Linea = linea };

        int enet = linea.IndexOf("ENET:", StringComparison.Ordinal);
        if (enet >= 0)
            return new Suceso { Tipo = TipoSuceso.Enet, Linea = linea,
                Datos = new Dictionary<string, string> { ["texto"] = linea[(enet + 5)..].Trim() } };

        int op = linea.IndexOf("option: ", StringComparison.Ordinal);
        if (op >= 0)
            return new Suceso { Tipo = TipoSuceso.OpcionArranque, Linea = linea,
                Datos = new Dictionary<string, string> { ["opcion"] = linea[(op + 8)..].Trim() } };

        return new Suceso { Tipo = TipoSuceso.Otro, Linea = linea };
    }

    /// <summary>Clasifica todas las lineas no vacias de un fichero de registro (como lab.leer_log + clasificar).</summary>
    public static List<Suceso> AnalizarFichero(string ruta)
    {
        var salida = new List<Suceso>();
        foreach (string linea in LeerLineas(ruta))
            salida.Add(Clasificar(linea));
        return salida;
    }

    /// <summary>Lineas no vacias de un fichero, en lectura compartida (vale con el juego escribiendo).</summary>
    public static IEnumerable<string> LeerLineas(string ruta)
    {
        using var f = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var lector = new StreamReader(f, Encoding.UTF8);
        string? linea;
        while ((linea = lector.ReadLine()) != null)
            if (linea.Trim().Length > 0)
                yield return linea;
    }

    /// <summary>
    /// Sigue un app.log de forma INCREMENTAL: abierto en lectura compartida mientras el juego escribe, solo entrega
    /// lineas COMPLETAS (las que acaban en salto); lo que quede a medias se guarda hasta que llegue su salto.
    /// </summary>
    public sealed class Seguidor : IDisposable
    {
        private readonly FileStream _f;
        private readonly StringBuilder _resto = new();
        private readonly byte[] _buz = new byte[1 << 16];
        private readonly Decoder _dec = Encoding.UTF8.GetDecoder();

        public Seguidor(string ruta)
        {
            _f = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        }

        /// <summary>Devuelve los sucesos de las lineas NUEVAS completas desde la ultima llamada.</summary>
        public List<Suceso> LeerNuevos()
        {
            var sucesos = new List<Suceso>();
            int leidos;
            while ((leidos = _f.Read(_buz, 0, _buz.Length)) > 0)
            {
                int tope = _dec.GetCharCount(_buz, 0, leidos);
                char[] chars = new char[tope];
                int n = _dec.GetChars(_buz, 0, leidos, chars, 0);
                _resto.Append(chars, 0, n);
            }
            string texto = _resto.ToString();
            int inicio = 0, salto;
            while ((salto = texto.IndexOf('\n', inicio)) >= 0)
            {
                string linea = texto[inicio..salto].TrimEnd('\r');
                if (linea.Trim().Length > 0) sucesos.Add(Clasificar(linea));
                inicio = salto + 1;
            }
            _resto.Clear();
            _resto.Append(texto[inicio..]);          // la cola sin salto queda para la proxima
            return sucesos;
        }

        public void Dispose() => _f.Dispose();
    }

    /// <summary>Recuento de tiradas por generador (como el resumen de comparar_trazas): {generador: cuantas}.</summary>
    public static Dictionary<string, int> TiradasPorGenerador(IEnumerable<Suceso> sucesos)
    {
        var cuenta = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var s in sucesos)
            if (s.EsTiradaDeAzar)
            {
                string g = s["generador"];
                cuenta[g] = cuenta.GetValueOrDefault(g) + 1;
            }
        return cuenta;
    }
}
