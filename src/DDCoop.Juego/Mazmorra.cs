using System.Globalization;
using System.Text;

namespace DDCoop.Juego;

// =====================================================================================================================
// [H4b] LA MAZMORRA FUERA DE COMBATE VISTA DESDE FUERA (docs\DISENO-MAZMORRA-COOP.md, secciones 0.0 y 9). Porte a C#
// de lo que este hito usa de `..\Darkest Laboratorio\mazmorra.py` (clases `Mapa` y `Mazmorra`), medido alli sobre
// `ruinas-entrada` (investigacion\mazmorra\INFORME.md). Todo lo de este fichero es PURO: se prueba sin el juego.
//   - MAPA: el grafo de salas y pasillos de la PARTIDA (`persist.map.json`; lo lee el demonio con el codec DSON y
//     lo construye aqui) y la conversion «id de sala -> punto del panel del mapa» (llama + diferencia de `mappos` x
//     55/7 px, +4 en y). Ninguna coordenada viaja por la red: viaja el id de sala.
//   - VENTANAS: que pergamino lateral hay abierto, por PIXELES (ni la curiosidad, ni el botin, ni el hambre dejan
//     linea en el registro): rotulo dorado + mano clara del boton + X roja.
//   - ORDENES: lo que el demonio manda aplicar (traduccion de `AccionIncursion`, que DDCoop.Juego no conoce).
// =====================================================================================================================

/// <summary>Una casilla del mapa (la de una sala, o una baldosa de pasillo) con lo que dice la PARTIDA.</summary>
/// <param name="N">Indice FIJO de la baldosa en el pasillo (0 = extremo <c>De</c>).</param>
/// <param name="X">`mappos` x (unidades del mapa: dos salas contiguas distan 7).</param>
/// <param name="Contenido">`content`: 0 nada, 1 combate, 3 trampa, 4 obstaculo, 6 combate+curio, 7 curio, 8 hambre,
/// 9 tesoro, 10 combate+tesoro.</param>
/// <param name="Curio">Hash (base 53 del nombre) de la curiosidad (`curio_prop`, o `cur` de la parte fija); 0 = ninguna.</param>
/// <param name="Trampa">Hash de la trampa (`trap`); 0 = ninguna.</param>
/// <param name="Obstaculo">Hash del obstaculo (`obstacle`, parte fija); 0 = ninguno.</param>
/// <param name="Conocimiento">`knowledge`: 1 se sabe que existe, 2 explorada de lejos, 3 pisada.</param>
public sealed record CasillaDeMapa(int N, double X, double Y, int Contenido, uint Curio, uint Trampa, uint Obstaculo, int Conocimiento)
{
    /// <summary>Curiosidad SIN usar: lleva curiosidad y su `content` no es 0 (la `curio_prop` no se borra al usarla;
    /// [MEDIDO, laboratorio] una sala 10 pasa a 9 al ganar su combate y a 0 al abrir el tesoro).</summary>
    public bool CurioPendiente => Curio != 0 && Contenido != 0;

    public bool ConCombate => Contenido is 1 or 6 or 10;
    public bool Hambre => Contenido == 8;

    /// <summary>[H4c] Trampa sin resolver: `content` 3 con su `trap` (desarmada o saltada queda `content` 0 y la `trap`
    /// fija sigue [MEDIDO 2026-10-16, coPQ]).</summary>
    public bool TrampaPendiente => Contenido == 3 && Trampa != 0;

    /// <summary>[H4c] Trampa pendiente que el grupo VE (`knowledge` 2 o 3): la que se puede desarmar. Una oculta (1) se
    /// pisa sin remedio al andar.</summary>
    public bool TrampaVista => TrampaPendiente && Conocimiento >= 2;
}

/// <summary>[H4c] Un monton del inventario del grupo segun la PARTIDA (`raid/party/inventory/items`, en orden y SIN los
/// huecos vacios). <paramref name="Id"/> = el `id` del objeto, o su `type` si no lleva (la comida es `provision`, el oro
/// `gold`).</summary>
public sealed record ObjetoDeInventario(string Id, int Cantidad);

/// <summary>[H4c] Lo que la partida dice de la incursion ademas del mapa (lo lee el mismo lector, de
/// `persist.raid.json` y `persist.roster.json`).</summary>
/// <param name="Grupo">Ids de plantel de `raid/party/heroes`, de rango 1 a 4 (el orden al guardar).</param>
/// <param name="FaseDeAcampada">`raid/camp/phase`: 0 sin acampada, 3 eligiendo la racion, 6 en la tregua [MEDIDO].</param>
/// <param name="PuntosDeAcampada">`raid/camp/camping_skill_points` (la tregua NO lo reescribe al gastar: solo al empezar
/// y al descansar [MEDIDO]).</param>
/// <param name="HabilidadesDeAcampada">Id de plantel -> `selected_camping_skills` en orden = ranuras del estandarte.</param>
/// <param name="BufferDeHambre">`raid/party/hunger_room_buffer` (2 al entrar en la mision, 1 tras otra sala; con el no
/// salta el hambre [MEDIDO 2026-10-16]).</param>
public sealed record DatosDeIncursion(IReadOnlyList<int> Grupo, IReadOnlyList<ObjetoDeInventario> Inventario, int FaseDeAcampada,
    int PuntosDeAcampada, IReadOnlyDictionary<int, IReadOnlyList<string>> HabilidadesDeAcampada, int BufferDeHambre)
{
    public static readonly DatosDeIncursion Vacios = new([], [], 0, 0, new Dictionary<int, IReadOnlyList<string>>(), 0);

    public int Cuantos(string objeto) => Inventario.Where(o => o.Id == objeto).Sum(o => o.Cantidad);
}

/// <summary>[H4c] Los SUB-TURNOS de una acampada (PURO): un heroe vivo por rango, en el orden en que estaban al acampar;
/// cada uno usa UNA habilidad (o pasa) que decide su dueno; agotados, falta el DESCANSO del lider. Lleva los puntos de la
/// tregua (la partida no los reescribe al gastar [MEDIDO 2026-10-16]: se cuentan aqui).</summary>
public sealed class TurnosDeAcampada(IReadOnlyList<int> orden, int puntos)
{
    public int[] Orden { get; } = orden.ToArray();
    public int Indice { get; private set; }
    public int Puntos { get; private set; } = puntos;
    public List<string> Hecho { get; } = new();

    /// <summary>El heroe cuyo sub-turno toca, o null si ya decidieron todos.</summary>
    public int? DeTurno => Indice < Orden.Length ? Orden[Indice] : null;

    public bool FaltaElDescanso => Indice >= Orden.Length;

    /// <summary>Su sitio junto al fuego: 0 = rango 1 (la barra de la derecha); -1 si no esta.</summary>
    public int RangoDe(int heroe) => Array.IndexOf(Orden, heroe);

    /// <summary>Por que ESE heroe no puede usar ahora esa habilidad (null = puede). Sin habilidad: si puede pasar.</summary>
    public string? PorQueNo(int heroe, HabilidadDeAcampada? habilidad = null, int objetivo = 0)
    {
        if (FaltaElDescanso) return "ya han decidido todos los heroes: falta el DESCANSO del lider";
        if (Orden[Indice] != heroe) return $"en la acampada le toca a H{Orden[Indice]}, no a H{heroe}";
        if (habilidad is null) return null;
        if (habilidad.Coste > Puntos) return $"«{habilidad.Id}» cuesta {habilidad.Coste} y quedan {Puntos} puntos";
        if (!habilidad.ConObjetivo) return null;
        if (objetivo == 0 || objetivo == heroe) return $"«{habilidad.Id}» se usa sobre OTRO heroe: falta el objetivo (campamento H{heroe} {habilidad.Id} H<objetivo>)";
        return RangoDe(objetivo) < 0 ? $"H{objetivo} no esta en la acampada" : null;
    }

    public void Pasar(int heroe)
    {
        if (PorQueNo(heroe) is { } porque) throw new InvalidOperationException(porque);
        Indice++;
        Hecho.Add($"H{heroe} pasa");
    }

    public void Usar(int heroe, HabilidadDeAcampada habilidad, int objetivo = 0)
    {
        if (PorQueNo(heroe, habilidad, objetivo) is { } porque) throw new InvalidOperationException(porque);
        Puntos -= habilidad.Coste;
        Indice++;
        Hecho.Add($"H{heroe} {habilidad.Id}{(habilidad.ConObjetivo ? " -> H" + objetivo : "")}");
    }
}

/// <summary>[H4c] Una habilidad de ACAMPADA segun los datos del juego (`raid\camping\default.camping_skills.json`).</summary>
/// <param name="ConObjetivo">Algun efecto es `individual`: se aplica con un clic en OTRO heroe (corchete verde). Las
/// `self`, `party` y `party_other` se aplican con el clic en su ranura [MEDIDO 2026-10-16].</param>
public sealed record HabilidadDeAcampada(string Id, int Coste, bool ConObjetivo)
{
    /// <summary>Lee el fichero de habilidades de acampada del juego (JSON de texto). Lo que no se entienda, fuera.</summary>
    public static IReadOnlyDictionary<string, HabilidadDeAcampada> Leer(string json)
    {
        var salida = new Dictionary<string, HabilidadDeAcampada>(StringComparer.Ordinal);
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("skills", out var lista) || lista.ValueKind != System.Text.Json.JsonValueKind.Array) return salida;
        foreach (var s in lista.EnumerateArray())
        {
            if (!s.TryGetProperty("id", out var id) || id.GetString() is not { Length: > 0 } nombre) continue;
            int coste = s.TryGetProperty("cost", out var c) && c.TryGetInt32(out int v) ? v : 0;
            bool objetivo = s.TryGetProperty("effects", out var efectos) && efectos.ValueKind == System.Text.Json.JsonValueKind.Array
                && efectos.EnumerateArray().Any(e => e.TryGetProperty("selection", out var sel) && sel.GetString() == "individual");
            salida[nombre] = new HabilidadDeAcampada(nombre, coste, objetivo);
        }

        return salida;
    }
}

public sealed record SalaDeMapa(string Id, double X, double Y, CasillaDeMapa Casilla)
{
    public bool CurioPendiente => Casilla.CurioPendiente;
    public bool ConCombate => Casilla.ConCombate;
    public bool Visitada => Casilla.Conocimiento == 3;
}

public sealed record PasilloDeMapa(string Id, string De, string A, IReadOnlyList<CasillaDeMapa> Casillas, bool Invertido)
{
    public int NCasillas => Casillas.Count;
}

/// <summary>[28-nov-2026] Lo que el andador tiene a mano cuando el registro dice un botin sin que nadie abra nada (el robo de
/// un cleptomano), para <see cref="MapaDeMazmorra.CurioRobada"/>. <paramref name="Rastro"/> son los sucesos de mazmorra del
/// registro en orden (llegan IGUALES y en el mismo orden a los dos juegos) y <paramref name="PrimeroNuevo"/> el indice del
/// primero que aun no se habia mirado. <paramref name="AlEmpezar"/> son las baldosas del pasillo en orden de marcha segun la
/// partida leida AL EMPEZAR a andar (la barrera la igualo en los dos juegos). <paramref name="Ahora"/> (la partida leida
/// ahora: cada juego la escribe a su ritmo) y <paramref name="X"/> (la X del grupo ahora) dependen del momento en que cada
/// juego mira: la decision no debe salir de ellas.</summary>
public sealed record LoQueVeElAndador(IReadOnlyList<Suceso> Rastro, int PrimeroNuevo, string Pasillo,
    IReadOnlyList<BaldosaEnMarcha> AlEmpezar, IReadOnlyList<BaldosaEnMarcha> Ahora, double X, IReadOnlySet<string> Pasadas)
{
    /// <summary>[28-nov-2026, A-1 de la revision en limpio] La zona en la que el juego CARGO la partida: la de la partida leida al
    /// empezar a andar (`raid/in_area` de <c>alEmpezar</c>), la misma en los dos juegos tras la barrera o el trasplante. Al
    /// cargar una partida con el grupo en un pasillo el juego NO escribe `move to area` (solo `Moved onto areatile`).</summary>
    public string ZonaDeLaCarga { get; init; } = "";
}

/// <summary>Una baldosa de pasillo en el ORDEN DE MARCHA (el que escribe el registro en `Moved onto areatile N`):
/// si se entra por el extremo <c>A</c> el juego numera el pasillo al reves.</summary>
public sealed record BaldosaEnMarcha(int Marcha, CasillaDeMapa Casilla)
{
    /// <summary>X del CENTRO de la baldosa en el mundo (unidades de mundo; la baldosa de marcha = int((X + 360) / 720)).</summary>
    public double Centro => Marcha * MapaDeMazmorra.AnchoDeBaldosa;
}

/// <summary>EL MAPA de la incursion en curso (porte de <c>mazmorra.Mapa</c>): grafo de salas por pasillos, camino mas
/// corto (anchura, vecinas por id: el MISMO camino ante el mismo mapa), y donde esta el grupo segun la partida.</summary>
public sealed class MapaDeMazmorra
{
    /// <summary>px (a 1280) por unidad del mapa: dos salas contiguas distan 7 unidades y 55 px [MEDIDO, laboratorio].</summary>
    public const double PxPorUnidad = 55.0 / 7.0;

    /// <summary>Unidades de mundo por baldosa de pasillo [MEDIDO]: baldosa de marcha = int((X + 360) / 720).</summary>
    public const double AnchoDeBaldosa = 720.0;

    private readonly Dictionary<string, List<(string Vecina, string Pasillo)>> _ady = new(StringComparer.Ordinal);

    public MapaDeMazmorra(string entrada, IEnumerable<SalaDeMapa> salas, IEnumerable<PasilloDeMapa> pasillos,
        string zona = "", int baldosa = 0, string salaAnterior = "", int version = 0)
    {
        Entrada = entrada;
        Salas = salas.ToDictionary(s => s.Id, StringComparer.Ordinal);
        Pasillos = pasillos.ToDictionary(p => p.Id, StringComparer.Ordinal);
        Zona = zona;
        Baldosa = baldosa;
        SalaAnterior = salaAnterior;
        Version = version;
        foreach (var s in Salas.Keys) _ady[s] = new();
        foreach (var p in Pasillos.Values)
        {
            if (!_ady.ContainsKey(p.De) || !_ady.ContainsKey(p.A)) continue;
            _ady[p.De].Add((p.A, p.Id));
            _ady[p.A].Add((p.De, p.Id));
        }

        foreach (var l in _ady.Values) l.Sort((a, b) => string.CompareOrdinal(a.Vecina, b.Vecina));
    }

    public string Entrada { get; }
    public IReadOnlyDictionary<string, SalaDeMapa> Salas { get; }
    public IReadOnlyDictionary<string, PasilloDeMapa> Pasillos { get; }

    /// <summary>Donde esta el grupo segun la PARTIDA (`raid/in_area`): una sala <c>rooX</c> o un pasillo <c>corX</c>.</summary>
    public string Zona { get; }

    /// <summary>`raid/areatile`: la baldosa de marcha en un pasillo.</summary>
    public int Baldosa { get; }

    /// <summary>`raid/last_room_id`: la ultima sala en la que estuvo el grupo (de donde entro al pasillo).</summary>
    public string SalaAnterior { get; }

    /// <summary>Marca de la lectura (para no releer la partida si no ha cambiado).</summary>
    public long Version { get; }

    /// <summary>[H4c] Grupo, inventario, acampada y hambre segun la partida (vacio si el lector no los da).</summary>
    public DatosDeIncursion Incursion { get; init; } = DatosDeIncursion.Vacios;

    public IReadOnlyList<string> Vecinas(string sala) =>
        _ady.TryGetValue(sala, out var l) ? l.Select(v => v.Vecina).ToArray() : [];

    public string? PasilloEntre(string a, string b) =>
        _ady.TryGetValue(a, out var l) ? l.FirstOrDefault(v => v.Vecina == b).Pasillo : null;

    /// <summary>Salas del camino mas corto de <paramref name="a"/> a <paramref name="b"/> (las dos incluidas), o null.</summary>
    public IReadOnlyList<string>? Camino(string a, string b)
    {
        if (!_ady.ContainsKey(a) || !_ady.ContainsKey(b)) return null;
        var previa = new Dictionary<string, string?>(StringComparer.Ordinal) { [a] = null };
        var cola = new Queue<string>();
        cola.Enqueue(a);
        while (cola.Count > 0)
        {
            var s = cola.Dequeue();
            if (s == b)
            {
                var salida = new List<string>();
                for (string? x = s; x is not null; x = previa[x]) salida.Add(x);
                salida.Reverse();
                return salida;
            }

            foreach (var (v, _) in _ady[s])
                if (previa.TryAdd(v, s)) cola.Enqueue(v);
        }

        return null;
    }

    public string OtroExtremo(string pasillo, string sala)
    {
        var p = Pasillos[pasillo];
        return sala == p.De ? p.A : p.De;
    }

    /// <summary>Las baldosas del pasillo en el ORDEN EN QUE SE PISAN saliendo de la sala <paramref name="desde"/>.</summary>
    public IReadOnlyList<BaldosaEnMarcha> CasillasEnMarcha(string pasillo, string desde)
    {
        var p = Pasillos[pasillo];
        IEnumerable<CasillaDeMapa> orden = desde == p.A && desde != p.De ? p.Casillas.Reverse() : p.Casillas;
        return orden.Select((c, k) => new BaldosaEnMarcha(k, c)).ToArray();
    }

    /// <summary>Posicion en el mapa (unidades del mapa) de una sala, o de la baldosa de marcha de un pasillo.</summary>
    public (double X, double Y) Posicion(string zona, int marcha = 0, string? desde = null)
    {
        if (Salas.TryGetValue(zona, out var s)) return (s.X, s.Y);
        var casillas = CasillasEnMarcha(zona, desde ?? Pasillos[zona].De);
        var c = casillas[Math.Clamp(marcha, 0, casillas.Count - 1)].Casilla;
        return (c.X, c.Y);
    }

    /// <summary>De donde a donde, en PIXELES del panel del mapa (a 1280), hay que mover el raton desde la LLAMA del
    /// grupo para pulsar la sala <paramref name="sala"/> estando el grupo en <paramref name="aqui"/> (porte de
    /// <c>Mazmorra.punto_de_sala</c>: llama + diferencia de `mappos` x 55/7, y ademas +4 en y).</summary>
    public (int Dx, int Dy) DesdeLaLlama(string aqui, string sala, int marcha = 0, string? desde = null)
    {
        var (px, py) = Posicion(aqui, marcha, desde);
        var s = Salas[sala];
        return ((int)Math.Round((s.X - px) * PxPorUnidad, MidpointRounding.AwayFromZero),
            (int)Math.Round((s.Y - py) * PxPorUnidad, MidpointRounding.AwayFromZero) + 4);
    }

    /// <summary>La sala cuyo punto en el panel cae a menos de <paramref name="radio"/> px de (x, y), con la llama en
    /// <paramref name="llama"/> y el grupo en la sala <paramref name="aqui"/>; null si ninguna. Es la inversa de
    /// <see cref="DesdeLaLlama"/>: sirve para INTERPRETAR el clic del lider en el mapa.</summary>
    public string? SalaEnElPunto(string aqui, (int X, int Y) llama, int x, int y, int radio = 22)
    {
        string? mejor = null;
        double distancia = double.MaxValue;
        foreach (var s in Salas.Values.OrderBy(s => s.Id, StringComparer.Ordinal))
        {
            var (dx, dy) = DesdeLaLlama(aqui, s.Id);
            double d = Math.Sqrt(Math.Pow(llama.X + dx - x, 2) + Math.Pow(llama.Y + dy - y, 2));
            if (d < distancia) (distancia, mejor) = (d, s.Id);
        }

        return distancia <= radio ? mejor : null;
    }

    /// <summary>[H4c] La trampa VISTA (y no decidida aun) justo delante de la X <paramref name="x"/> del grupo: su borde de
    /// entrada (centro − 360) a mas de 0 y como mucho <paramref name="alcance"/> por delante. <paramref name="decididas"/>
    /// = claves «pasillo:marcha» de las que ya se desarmaron, pisaron o saltaron.</summary>
    public static BaldosaEnMarcha? TrampaVistaDelante(IReadOnlyList<BaldosaEnMarcha> casillas, string pasillo, double x,
        IReadOnlySet<string> decididas, double alcance = 400.0) =>
        casillas.FirstOrDefault(c => c.Casilla.TrampaVista && !decididas.Contains(pasillo + ":" + c.Marcha)
                                     && c.Centro - 360.0 - x > 0 && c.Centro - 360.0 - x <= alcance);

    /// <summary>La curiosidad de pasillo que acaba de ROBAR un heroe cleptomano con el grupo en <paramref name="x"/>: la
    /// pendiente (y no pasada) mas cercana, a menos de una baldosa. [MEDIDO 27-nov-2026, e2e_h4b, juegos P y Q: al volver
    /// de rooQ a rooP por coPQ el registro dice `Loot: ...` sin que nadie abra la curiosidad de la marcha 4, sale un rotulo
    /// sin botones y la partida pasa su `content` de 7 a 0, pero ESCRIBE eso tarde (hasta ~6 s despues): quien decide por
    /// la partida la sigue viendo pendiente un rato.] <paramref name="pasadas"/> = claves «pasillo:marcha». [28-nov-2026] El
    /// andador ya no la usa: decide <see cref="CurioRobada"/> (esta, con la partida y la X del momento, podia dar una curiosidad
    /// distinta en cada juego). Se deja con su prueba de entonces.</summary>
    public static BaldosaEnMarcha? CurioDelRobo(IReadOnlyList<BaldosaEnMarcha> casillas, string pasillo, double x,
        IReadOnlySet<string> pasadas) =>
        casillas.Where(c => c.Casilla.CurioPendiente && !pasadas.Contains(pasillo + ":" + c.Marcha) && Math.Abs(c.Centro - x) <= AnchoDeBaldosa)
            .OrderBy(c => Math.Abs(c.Centro - x)).ThenBy(c => c.Marcha).FirstOrDefault();

    /// <summary>
    /// [28-nov-2026, seguimiento 7 a del port] La decision del andador ante un botin nuevo en el registro: que curiosidad del
    /// pasillo ha robado un cleptomano (null si ninguna). Sale SOLO de lo que es igual en los dos juegos: el registro y la
    /// partida de al empezar a andar. <see cref="CurioDelRobo"/> (la de antes, por la partida y la X del momento) con dos
    /// curiosidades contiguas podia dar una en cada juego: cada juego escribe la partida a su ritmo.
    /// Un robo es un botin JUSTO tras pisar una baldosa: entre medias solo tiradas (y quiza otros botines o narraciones)
    /// [MEDIDO en las 20 vistas: `e2e_h4b` del 16-oct y del 27-nov, los dos juegos: `Moved onto areatile 4` y, 3-6 s despues,
    /// `Loot:`, sin nada mas]. La curiosidad robada es la de esa baldosa de marcha (o la de entrada, si el botin sigue al
    /// `move to area` del pasillo por uno de sus extremos), si estaba pendiente al empezar y no pasada. Un botin tras otra
    /// cosa (combate, carga de la partida, otra zona) no es un robo.
    /// [28-nov-2026, A-1 de la revision en limpio] La zona de la pisada es la del ultimo `move to area` desde la ultima CARGA de la
    /// campana; si desde la carga no hubo ninguno (al cargar con el grupo en un pasillo el juego no lo escribe: tras cualquier
    /// relanzamiento, reparacion o trasplante), la de la carga, <see cref="LoQueVeElAndador.ZonaDeLaCarga"/> (de la partida leida
    /// al empezar, igual en los dos juegos). Nunca de la X ni de la partida del momento.
    /// </summary>
    public static BaldosaEnMarcha? CurioRobada(LoQueVeElAndador v)
    {
        for (int i = Math.Max(0, v.PrimeroNuevo); i < v.Rastro.Count; i++)
        {
            if (v.Rastro[i].Tipo != TipoSuceso.Botin) continue;
            int marcha = BaldosaPisadaAntes(v.Rastro, i, v.Pasillo, v.AlEmpezar.Count, v.ZonaDeLaCarga);
            if (PendienteAlEmpezar(v, marcha) is { } c) return c;
        }

        return null;
    }

    /// <summary>[28-nov-2026, A-2 de la revision en limpio] La curiosidad cuyo ROBO se esta esperando: el rastro acaba (saltando
    /// narraciones) en la pisada de su baldosa, estaba pendiente al empezar a andar y no se ha pasado, y aun no hay botin. El robo
    /// PARA al grupo al pisar esa baldosa y su botin llega 3-6 s despues [MEDIDO, segundos enteros del registro: 58 robos en coPQ
    /// marcha 4 y 10 en la marcha 1 nada mas cargar]; el andador parado ahi lo espera en vez de darlo a los 6 s por «parado sin
    /// motivo» y seguir hasta pararse ante una curiosidad ya robada. Sale solo del registro y de la partida de al empezar.</summary>
    public static BaldosaEnMarcha? RoboPorLlegar(LoQueVeElAndador v)
    {
        int ultimo = v.Rastro.Count - 1;
        while (ultimo >= 0 && v.Rastro[ultimo].Tipo == TipoSuceso.Narracion) ultimo--;
        if (ultimo < 0 || v.Rastro[ultimo].Tipo != TipoSuceso.Baldosa) return null;
        return PendienteAlEmpezar(v, BaldosaPisadaAntes(v.Rastro, ultimo + 1, v.Pasillo, v.AlEmpezar.Count, v.ZonaDeLaCarga));
    }

    private static BaldosaEnMarcha? PendienteAlEmpezar(LoQueVeElAndador v, int marcha)
    {
        if (marcha < 0 || marcha >= v.AlEmpezar.Count) return null;
        var c = v.AlEmpezar[marcha];
        return c.Casilla.CurioPendiente && !v.Pasadas.Contains(v.Pasillo + ":" + marcha) ? c : null;
    }

    /// <summary>La baldosa de marcha del pasillo <paramref name="pasillo"/> (de <paramref name="n"/> baldosas) que el grupo
    /// acababa de pisar segun el registro cuando salio el botin <paramref name="botin"/>, o -1 si el botin no sigue a una pisada
    /// en ese pasillo. La zona de la pisada: el ultimo `move to area` antes de ella o, si antes llega una carga de la campana,
    /// <paramref name="zonaDeLaCarga"/>.</summary>
    private static int BaldosaPisadaAntes(IReadOnlyList<Suceso> rastro, int botin, string pasillo, int n, string zonaDeLaCarga)
    {
        for (int j = botin - 1; j >= 0; j--)
        {
            var s = rastro[j];
            if (s.Tipo is TipoSuceso.Botin or TipoSuceso.Narracion) continue;
            if (s.Tipo == TipoSuceso.Zona)
                return s["zona"] == pasillo && (s["baldosa"] == "0" || s["baldosa"] == (n - 1).ToString(System.Globalization.CultureInfo.InvariantCulture)) ? 0 : -1;
            if (s.Tipo != TipoSuceso.Baldosa || !int.TryParse(s["baldosa"], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int marcha))
                return -1;                                                   // un combate, una carga, una puerta: no es un robo
            for (int k = j - 1; k >= 0; k--)
            {
                if (rastro[k].Tipo == TipoSuceso.Zona) return rastro[k]["zona"] == pasillo ? marcha : -1;
                if (rastro[k].EsCargaDeCampana) return zonaDeLaCarga == pasillo ? marcha : -1;   // [A-1] sin `move to area` desde la carga
            }

            return -1;   // nada dice la zona (el rastro del andador empieza en una carga o lleva delante su ultima marca): no se adivina
        }

        return -1;
    }

    /// <summary>[H4c] La baldosa de la trampa que acaba de saltar con el grupo en <paramref name="x"/>: la suya o, si esa no
    /// lleva trampa pendiente, la de delante [MEDIDO 2026-10-16: tras un desarme fallido salto al echar a andar con la X
    /// del grupo aun en la baldosa anterior: el heroe de rango 1 va ~180 por delante].</summary>
    public static int BaldosaDeLaTrampa(IReadOnlyList<BaldosaEnMarcha> casillas, double x)
    {
        int n = casillas.Count, aqui = Math.Clamp((int)((x + 360.0) / AnchoDeBaldosa), 0, n - 1);
        return !casillas[aqui].Casilla.TrampaPendiente && aqui + 1 < n && casillas[aqui + 1].Casilla.TrampaPendiente ? aqui + 1 : aqui;
    }

    /// <summary>El hash que el juego guarda para un nombre (`curio_prop`, `trap`...): polinomio de base 53 sobre los
    /// bytes UTF-8, con desbordamiento de 32 bits (igual que <c>DDModManager.Core.Dson.DsonHash</c>).</summary>
    public static uint HashDeNombre(string nombre)
    {
        uint hash = 0;
        foreach (byte b in Encoding.UTF8.GetBytes(nombre)) hash = unchecked(hash * 53 + b);
        return hash;
    }

    /// <summary>¿El nombre que da una orden («sconce», o «aqui» / «?» / «» = el que haya) es esa curiosidad?</summary>
    public static bool EsLaCuriosidad(string nombre, uint curio) =>
        nombre is "" or "?" or "-" or "aqui" || HashDeNombre(nombre) == curio;

    public string Texto()
    {
        var sb = new StringBuilder();
        sb.Append(CultureInfo.InvariantCulture, $"entrada {Entrada}; grupo en {Zona} baldosa {Baldosa} (antes {SalaAnterior})\n");
        foreach (var s in Salas.Values.OrderBy(s => s.Id, StringComparer.Ordinal))
            sb.Append(CultureInfo.InvariantCulture, $"SALA {s.Id} pos={s.X},{s.Y} contenido={s.Casilla.Contenido} curio={s.Casilla.Curio:X8} puertas={string.Join(',', Vecinas(s.Id))}\n");
        foreach (var p in Pasillos.Values.OrderBy(p => p.Id, StringComparer.Ordinal))
            sb.Append(FormattableString.Invariant($"PASILLO {p.Id} {p.De}-{p.A} n={p.NCasillas} ") +
                string.Join(' ', p.Casillas.Where(c => c.Contenido != 0 || c.Curio != 0 || c.Trampa != 0 || c.Obstaculo != 0)
                    .Select(c => $"{c.N}:c{c.Contenido}{(c.Curio != 0 ? "/curio" : "")}{(c.Trampa != 0 ? "/trampa" : "")}{(c.Obstaculo != 0 ? "/obstaculo" : "")}")) + "\n");
        return sb.ToString();
    }
}

/// <summary>Que pergamino (ventana lateral) hay abierto en la mazmorra, mirado en la PANTALLA.</summary>
public enum VentanaDeMazmorra
{
    Ninguna,

    /// <summary>«¡Tesoro!»: coger todo (mano) / dejar (X roja).</summary>
    Botin,

    /// <summary>Curiosidad «completa» o escombros: investigar a mano / objeto / pasar.</summary>
    Curio,

    /// <summary>El pergamino «basico» de dos botones abajo (hambre: comer / ayunar).</summary>
    Pergamino,

    /// <summary>«Mision completada»: volver al pueblo / seguir (plantilla `combate_mision_completa`).</summary>
    Mision,

    /// <summary>Un rotulo sin botones (el botin que roba un heroe cleptomano se cierra solo; o un pergamino entrando).</summary>
    Otro,
}

/// <summary>Donde se pulsa en la mazmorra (a 1280x720; elementos de `mapa_ui.py` pantalla `mazmorra`, punto = centro
/// del rectangulo, y lo MEDIDO en `investigacion\mazmorra\INFORME.md` seccion 2) y como se reconoce cada pergamino.</summary>
public static class InterfazDeMazmorra
{
    public static readonly (int X0, int Y0, int X1, int Y1) RectTitulo = (775, 158, 1028, 205);
    public static readonly (int X0, int Y0, int X1, int Y1) RectTituloBasico = (775, 122, 1028, 168);
    public static readonly (int X0, int Y0, int X1, int Y1) RectDibujoBasico = (790, 195, 1010, 285);
    public static readonly (int X0, int Y0, int X1, int Y1) RectBotinTomarTodo = (785, 365, 868, 411);
    public static readonly (int X0, int Y0, int X1, int Y1) RectBotinCerrar = (936, 365, 1019, 411);
    public static readonly (int X0, int Y0, int X1, int Y1) RectCurioInvestigar = (783, 287, 865, 333);
    public static readonly (int X0, int Y0, int X1, int Y1) RectCurioObjeto = (876, 287, 929, 393);
    public static readonly (int X0, int Y0, int X1, int Y1) RectCurioPasar = (934, 287, 1017, 333);
    public static readonly (int X0, int Y0, int X1, int Y1) RectPergaminoAceptar = (780, 353, 863, 399);
    public static readonly (int X0, int Y0, int X1, int Y1) RectPergaminoCancelar = (932, 353, 1015, 399);
    public static readonly (int X0, int Y0, int X1, int Y1) RectMisionVolver = (512, 465, 595, 511);
    public static readonly (int X0, int Y0, int X1, int Y1) RectMisionSeguir = (685, 465, 768, 511);
    public static readonly (int X0, int Y0, int X1, int Y1) RectRetirada = (32, 72, 75, 115);
    public static readonly (int X0, int Y0, int X1, int Y1) RectMapa = (651, 493, 1083, 707);
    public static readonly (int X0, int Y0, int X1, int Y1) RectPestanaMapa = (1088, 588, 1120, 648);
    public static readonly (int X0, int Y0, int X1, int Y1) RectPestanaInventario = (1088, 648, 1120, 708);
    public static readonly (int X0, int Y0, int X1, int Y1) RectCentrarMapa = (1091, 496, 1117, 527);

    public const int UmbralTitulo = 400;            // px dorados del rotulo (medido 787..1475; sin ventana 0..22)
    public const int UmbralDibujo = 3000;           // px claros del dibujo del pergamino basico (medido 6387)
    public const int UmbralMano = 120;              // px claros de la mano de un boton (medido 226..232; sin boton < 75)
    public const int UmbralRojo = 250;              // px rojos de la X de cerrar el botin

    public static (int X, int Y) Centro((int X0, int Y0, int X1, int Y1) r) => ((r.X0 + r.X1) / 2, (r.Y0 + r.Y1) / 2);

    public static (int X, int Y) CurioInvestigar => Centro(RectCurioInvestigar);
    public static (int X, int Y) CurioObjeto => Centro(RectCurioObjeto);
    public static (int X, int Y) CurioPasar => Centro(RectCurioPasar);
    public static (int X, int Y) BotinTomarTodo => Centro(RectBotinTomarTodo);
    public static (int X, int Y) BotinCerrar => Centro(RectBotinCerrar);
    public static (int X, int Y) PergaminoAceptar => Centro(RectPergaminoAceptar);
    public static (int X, int Y) PergaminoCancelar => Centro(RectPergaminoCancelar);
    public static (int X, int Y) MisionVolver => Centro(RectMisionVolver);
    public static (int X, int Y) MisionSeguir => Centro(RectMisionSeguir);
    public static (int X, int Y) Retirada => Centro(RectRetirada);
    public static (int X, int Y) PestanaMapa => Centro(RectPestanaMapa);
    public static (int X, int Y) PestanaInventario => Centro(RectPestanaInventario);
    public static readonly (int X, int Y) SelloDeMision = (51, 52);          // `mazmorra` / `mision`
    public static readonly (int X, int Y) ConfirmarSi = (632, 392);          // `confirmar` / `respuesta_1`
    public static readonly (int X, int Y) ConfirmarNo = (632, 429);          // `confirmar` / `respuesta_2`
    public static readonly (int X, int Y) ResultadosAvanzar = (638, 673);    // `resultados` / `avanzar`
    public static readonly (int X, int Y) Aparcado = (640, 215);             // el raton donde no hay nada (combate.aparcar)

    // ---- [H4c] acampada, inventario y barras de los heroes (a 1280; MEDIDO 2026-10-16 en la campana, en espanol) ----

    /// <summary>X de cada racion del pergamino «Agape» (y = <see cref="YDeRacion"/>): 0, 2, 4 y 8 de comida.</summary>
    public static readonly IReadOnlyDictionary<int, int> XDeRacion = new Dictionary<int, int> { [0] = 567, [2] = 617, [4] = 667, [8] = 717 };
    public const int YDeRacion = 145;

    /// <summary>Boton DESCANSO del pergamino «Tregua» (solo se pinta con el raton fuera del pergamino).</summary>
    public static readonly (int X, int Y) Descanso = (640, 193);

    /// <summary>Donde se deja el raton durante la acampada (fuera del pergamino: si no, el boton DESCANSO no se pinta).</summary>
    public static readonly (int X, int Y) FueraDelPergamino = (640, 300);

    /// <summary>Barra de vida (y clic para elegirlo, a y = <see cref="YDelSuelo"/>) de cada heroe SENTADO junto al fuego, de
    /// rango 1 a 4.</summary>
    public static readonly int[] BarrasDeAcampada = { 866, 742, 535, 413 };

    /// <summary>Barras de los heroes de pie en una SALA y en un PASILLO, de rango 1 a 4 (laboratorio, INFORME mazmorra 6).</summary>
    public static readonly int[] BarrasEnSala = { 519, 415, 312, 208 };
    public static readonly int[] BarrasEnPasillo = { 579, 454, 327, 202 };

    /// <summary>Clic sobre un heroe (a ras de suelo: acierta siempre).</summary>
    public const int YDelSuelo = 400;

    /// <summary>Ranuras 1..4 del estandarte (habilidades de acampada del heroe elegido; `habilidad_1..4` de mapa_ui).</summary>
    public static (int X, int Y) RanuraDelEstandarte(int k) => (new[] { 371, 421, 472, 523 }[Math.Clamp(k, 1, 4) - 1], 527);

    public static (int X0, int Y0, int X1, int Y1) RectRanuraDelEstandarte(int k)
    {
        var (x, y) = RanuraDelEstandarte(k);
        return (x - 22, y - 22, x + 22, y + 22);
    }

    /// <summary>Casilla (columna 1..8, fila 1..2) del inventario del panel derecho (`inventario_C_F` de mapa_ui).</summary>
    public static (int X0, int Y0, int X1, int Y1) RectCasilla(int columna, int fila)
    {
        int x0 = (int)Math.Round(656 + (columna - 1) * 53.3, MidpointRounding.AwayFromZero);
        int y0 = fila == 1 ? 499 : 605;
        return (x0, y0, x0 + 48, y0 + 96);
    }

    public static (int X, int Y) Casilla(int columna, int fila) => Centro(RectCasilla(columna, fila));

    /// <summary>¿Hay un objeto pintado en esa casilla? Su interior no es negro (un objeto que ahora no se puede usar se
    /// pinta APAGADO: umbral bajo). Porte de <c>mazmorra.casilla_ocupada</c>.</summary>
    public static bool CasillaOcupada(byte[] bgra, int ancho, int columna, int fila)
    {
        double f = ancho / 1280.0;
        var (x0, y0, x1, y1) = RectCasilla(columna, fila);
        int alto = bgra.Length / 4 / Math.Max(1, ancho), n = 0;
        int ya = (int)Math.Round((y0 + 16) * f), yb = Math.Min(alto, (int)Math.Round((y1 - 16) * f));
        int xa = (int)Math.Round((x0 + 10) * f), xb = Math.Min(ancho, (int)Math.Round((x1 - 10) * f));
        for (int y = ya; y < yb; y += 2)
            for (int x = xa; x < xb; x += 2)
            {
                int o = (y * ancho + x) * 4;
                if (bgra[o + 2] + bgra[o + 1] + bgra[o] > 66) n++;
            }

        return n >= (int)Math.Round(25 * f * f);
    }

    /// <summary>Las casillas ocupadas que se VEN (columna, fila), en el orden en que el juego las llena (fila 1 primero).</summary>
    public static IReadOnlyList<(int Columna, int Fila)> CasillasOcupadas(byte[] bgra, int ancho) =>
        (from fila in new[] { 1, 2 } from c in Enumerable.Range(1, 8) where CasillaOcupada(bgra, ancho, c, fila) select (c, fila)).ToArray();

    /// <summary>La casilla EN PANTALLA de cada monton de la partida (porte de <c>mazmorra.hueco_de</c>): la partida
    /// guarda los montones en orden pero SIN huecos, asi que se casan en orden con las casillas ocupadas que se ven. Null
    /// si no cuadran en numero (no se adivina).</summary>
    public static IReadOnlyList<(ObjetoDeInventario Objeto, int Columna, int Fila)>? CasarInventario(
        IReadOnlyList<ObjetoDeInventario> partida, IReadOnlyList<(int Columna, int Fila)> vistas) =>
        partida.Count == vistas.Count ? partida.Zip(vistas, (o, v) => (o, v.Columna, v.Fila)).ToArray() : null;

    public static bool EsOro(byte r, byte g, byte b) => r >= 0xB0 && g is >= 0x80 and <= 0xD0 && b <= 0x70;
    public static bool EsClaro(byte r, byte g, byte b) => r + g + b >= 330;
    public static bool EsRojo(byte r, byte g, byte b) => r >= 0x30 && g <= 0x18 && b <= 0x18 && r - g >= 0x28;
    public static bool EsLlama(byte r, byte g, byte b) => r >= 150 && g is >= 50 and <= 135 && b < 45 && r - g > 80;

    /// <summary>Cuantos pixeles de <paramref name="r"/> (en coordenadas a 1280, escaladas al ancho real) cumplen la prueba.</summary>
    public static int Contar(byte[] bgra, int ancho, (int X0, int Y0, int X1, int Y1) r, Func<byte, byte, byte, bool> prueba)
    {
        double f = ancho / 1280.0;
        int alto = bgra.Length / 4 / Math.Max(1, ancho);
        int x0 = (int)Math.Round(r.X0 * f), y0 = (int)Math.Round(r.Y0 * f), x1 = Math.Min(ancho, (int)Math.Round(r.X1 * f)), y1 = Math.Min(alto, (int)Math.Round(r.Y1 * f));
        int n = 0;
        for (int y = Math.Max(0, y0); y < y1; y++)
        {
            int o = (y * ancho + Math.Max(0, x0)) * 4;
            for (int x = Math.Max(0, x0); x < x1; x++, o += 4)
                if (prueba(bgra[o + 2], bgra[o + 1], bgra[o])) n++;
        }

        return n;
    }

    /// <summary>Que pergamino hay abierto (porte de <c>Mazmorra.ventana</c>). <paramref name="misionCompleta"/> lo da la
    /// plantilla `combate_mision_completa` (la mira quien tiene las plantillas). Con poca luz toda la escena se tine
    /// de rojo: por eso se mira el ROTULO dorado, no los rojos de la escena.</summary>
    public static VentanaDeMazmorra Clasificar(byte[] bgra, int ancho, bool misionCompleta = false)
    {
        if (misionCompleta) return VentanaDeMazmorra.Mision;
        double f2 = Math.Pow(ancho / 1280.0, 2);
        int Umbral(int u) => (int)Math.Round(u * f2);
        if (Contar(bgra, ancho, RectTitulo, EsOro) < Umbral(UmbralTitulo))
        {
            // El rotulo del pergamino basico va MAS ARRIBA, donde tambien cae la segunda linea de las frases doradas del
            // narrador [MEDIDO: 506 px con un botin debajo]: se exige ademas su dibujo a pluma.
            return Contar(bgra, ancho, RectTituloBasico, EsOro) >= Umbral(UmbralTitulo) && Contar(bgra, ancho, RectDibujoBasico, EsClaro) >= Umbral(UmbralDibujo)
                ? VentanaDeMazmorra.Pergamino
                : VentanaDeMazmorra.Ninguna;
        }

        if (Contar(bgra, ancho, RectBotinTomarTodo, EsClaro) >= Umbral(UmbralMano) && Contar(bgra, ancho, RectBotinCerrar, EsRojo) >= Umbral(UmbralRojo))
            return VentanaDeMazmorra.Botin;
        if (Contar(bgra, ancho, RectCurioInvestigar, EsClaro) >= Umbral(UmbralMano)) return VentanaDeMazmorra.Curio;
        return VentanaDeMazmorra.Otro;
    }

    /// <summary>(x, y) de la LLAMA del grupo en el panel del mapa, o null si el panel ensena el inventario (porte de
    /// <c>Mazmorra.llama</c>: naranja de la llama, ~40 px juntos).</summary>
    public static (int X, int Y)? Llama(byte[] bgra, int ancho)
    {
        double f = ancho / 1280.0;
        var r = RectMapa;
        int x0 = (int)Math.Round(r.X0 * f), y0 = (int)Math.Round(r.Y0 * f), x1 = (int)Math.Round(r.X1 * f), y1 = (int)Math.Round(r.Y1 * f);
        int alto = bgra.Length / 4 / Math.Max(1, ancho);
        long sx = 0, sy = 0;
        int n = 0, minX = int.MaxValue, maxX = int.MinValue, minY = int.MaxValue, maxY = int.MinValue;
        for (int y = y0; y < Math.Min(y1, alto); y++)
        {
            int o = (y * ancho + x0) * 4;
            for (int x = x0; x < Math.Min(x1, ancho); x++, o += 4)
            {
                if (!EsLlama(bgra[o + 2], bgra[o + 1], bgra[o])) continue;
                n++;
                sx += x;
                sy += y;
                minX = Math.Min(minX, x);
                maxX = Math.Max(maxX, x);
                minY = Math.Min(minY, y);
                maxY = Math.Max(maxY, y);
            }
        }

        int tope = (int)Math.Round(30 * f);
        if (n < 12 || maxX - minX > tope || maxY - minY > tope) return null;
        var centro = ((int)(sx / n), (int)(sy / n));
        return EnLaCifraDeUnaCasilla(centro.Item1 / f, centro.Item2 / f) ? null : centro;
    }

    /// <summary>Lo que salio de <see cref="PulsarSala"/>: si el viaje arranco, cuantos clics se dieron en el mapa, lo apuntado
    /// y el porque del ultimo intento sin clic.</summary>
    public sealed record ClicEnElMapa(bool Arranco, int Clics, IReadOnlyList<string> Relato, string Porque);

    /// <summary>
    /// [28-nov-2026, seguimiento 7 b del port] Pulsar la sala a (<paramref name="dx"/>, <paramref name="dy"/>) px de la llama del
    /// grupo en el panel del mapa hasta que el viaje ARRANQUE: el camino comun de la orden de mazmorra de H4
    /// (<c>JuegoEnMarcha.IrASala</c>) y de la orden «sala» (<c>Operaciones.IrASala</c>), que antes daba por buena la primera llama y
    /// hacia un solo clic. En CADA intento se vuelve a ensenar el mapa (<paramref name="mostrarMapa"/>: pestana del mapa y
    /// llama) y se lee la llama; si el punto cae fuera del panel no se pulsa; tras el clic, <paramref name="arranco"/> dice si el
    /// juego echo a andar (en el registro). [MEDIDO 2026-10-06/07, e2e_h4, los dos juegos] con el INVENTARIO a la vista el
    /// detector tomo por llama la cifra naranja de una casilla (817,700) y el clic no arranco el viaje; con la 26437048 el panel
    /// entra ensenando el inventario y el juego ignora la pestana 5-9 s recien entrado [MEDIDO 27-nov]. Con un clic en falso,
    /// el siguiente intento lo arregla.
    /// </summary>
    public static ClicEnElMapa PulsarSala(Func<(int X, int Y)?> mostrarMapa, int dx, int dy, Action<int, int> clic, Func<bool> arranco,
        string sala, int intentos = 6)
    {
        var relato = new List<string>();
        var r = RectMapa;
        string porque = "";
        int clics = 0;
        for (int intento = 0; intento < intentos; intento++)
        {
            var llama = mostrarMapa();
            if (llama is null) { porque = "no veo la llama del grupo en el panel del mapa"; continue; }
            int x = llama.Value.X + dx, y = llama.Value.Y + dy;
            if (x < r.X0 + 10 || x > r.X1 - 10 || y < r.Y0 + 10 || y > r.Y1 - 10)
            {
                porque = $"la sala {sala} cae fuera del panel del mapa ({x},{y}; llama {llama.Value.X},{llama.Value.Y}): centrar o arrastrar el mapa esta SIN PORTAR";
                relato.Add(porque);
                continue;
            }

            clic(x, y);
            clics++;
            relato.Add($"clic en el mapa ({x},{y}) = llama {llama.Value.X},{llama.Value.Y} + ({dx},{dy})");
            if (arranco()) return new ClicEnElMapa(true, clics, relato, "");
        }

        return new ClicEnElMapa(false, clics, relato, porque);
    }

    /// <summary>[MEDIDO 2026-10-07, e2e_h4, los dos juegos] con el INVENTARIO a la vista, la cifra NARANJA del monton de
    /// un objeto (esquina inferior izquierda de su casilla) pasa por «llama»: se vio en (817,700), la esquina de
    /// `inventario_4_2` (816..864, 605..701), y el clic «en el mapa» caia sobre el inventario. Una «llama» en esa franja
    /// de cualquier casilla (filas 1 y 2) no se acepta. (Si la de verdad cayera justo ahi, se vuelve a pulsar la pestana
    /// y, si no, la orden dice que no en todos los juegos por igual.) Coordenadas a 1280.</summary>
    public static bool EnLaCifraDeUnaCasilla(double x, double y)
    {
        foreach (var (y0, y1) in new[] { (499, 595), (605, 701) })
            for (int c = 0; c < 8; c++)
            {
                double x0 = 656 + c * 53.3;
                if (x >= x0 - 4 && x <= x0 + 24 && y >= y1 - 16 && y <= y1 + 4) return true;
            }

        return false;
    }

    /// <summary>Las ZONAS de la porteria en modo <c>mazmorra</c> (lista blanca; a 1280): <c>c_*</c> = lo que CONFIRMA una
    /// orden del lider (se retiene y se apunta), <c>p_*</c> = lo que no compromete y pasa (cambiar de pestana,
    /// centrar el mapa). Lo que no esta aqui, no pasa. Las de combate (hab, h, m, pasar) no llevan prefijo.</summary>
    public static IReadOnlyList<(string Nombre, int X0, int Y0, int X1, int Y1)> ZonasDeLaPorteria()
    {
        static (string, int, int, int, int) Z(string n, (int X0, int Y0, int X1, int Y1) r) => (n, r.X0, r.Y0, r.X1, r.Y1);
        return
        [
            Z("p_pestana_mapa", RectPestanaMapa), Z("p_pestana_inventario", RectPestanaInventario), Z("p_centrar", RectCentrarMapa),
            Z("c_mapa", RectMapa), Z("c_retirada", RectRetirada),
            Z("c_mision_volver", RectMisionVolver), Z("c_mision_seguir", RectMisionSeguir),
            Z("c_curio_investigar", RectCurioInvestigar), Z("c_curio_objeto", RectCurioObjeto), Z("c_curio_pasar", RectCurioPasar),
            Z("c_boton_izquierdo", (780, 353, 868, 411)), Z("c_boton_derecho", (932, 353, 1019, 411)),
        ];
    }
}

/// <summary>[H4b] Una orden de MAZMORRA para aplicar en el juego (traduccion de <c>AccionIncursion</c>, que esta
/// biblioteca no conoce). <paramref name="Tipo"/>: <c>ir</c>, <c>andar</c>, <c>puerta</c>, <c>curio</c>,
/// <c>trampa</c>, <c>obstaculo</c>, <c>hambre</c>, <c>botin</c>, <c>antorcha</c>, <c>objeto</c>, <c>acampar</c>,
/// <c>campamento</c> (habilidad de un heroe), <c>descanso</c>, <c>retirar</c>, <c>fin</c>.</summary>
/// <param name="Opcion">Sala destino (ir), eleccion (mano/objeto/pasar, coger/dejar, comer/ayunar, pala/mano, pisar/desarmar).</param>
/// <param name="Contenido">Id de curiosidad (curio), de objeto (objeto) o de habilidad de campamento.</param>
/// <param name="Heroe">Id de plantel del heroe que actua (campamento) o sobre el que se usa un objeto; 0 = ninguno.</param>
public sealed record OrdenDeMazmorra(string Tipo, string Opcion = "", string Contenido = "", int Cantidad = 0, int Heroe = 0, int Objetivo = 0)
{
    public override string ToString() =>
        Tipo + (Opcion.Length > 0 ? " " + Opcion : "") + (Contenido.Length > 0 ? " " + Contenido : "") +
        (Cantidad != 0 ? " " + Cantidad.ToString(CultureInfo.InvariantCulture) : "") + (Heroe != 0 ? $" H{Heroe}" : "") + (Objetivo != 0 ? $" ->H{Objetivo}" : "");
}
