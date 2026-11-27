using System.Globalization;

namespace DDCoop.Juego;

// =====================================================================================================================
// [E3b] EL COMBATE VISTO DESDE FUERA: lo que el cooperativo necesita saber de un combate en curso para la expedicion
// por decisiones (docs\DISENO-EXPEDICION.md, seccion 9 «lo que IJuego debe cumplir» y seccion 14 «E3b»). Tres
// fuentes, cada una para lo que esta MEDIDO que dice bien:
//   - la MEMORIA del juego, leida por el agente en el hilo principal (orden `combate`): estado de la maquina de
//     combate, A QUIEN LE TOCA, que habilidad tiene elegida y sobre quien. Verificado en vivo por el laboratorio
//     (`..\Darkest Laboratorio\investigacion\re\vivo-verificado.json`, 50 turnos);
//   - el REGISTRO (`app.log`): la formacion (lineas RERANK-POS, con cadaveres), los sucesos del tramo (resumen) y la
//     confirmacion de que una accion se ejecuto (`bs_turn_do_skill`);
//   - la GEOMETRIA de la interfaz (ficheros de diseno + lo medido por el apartado de combate del laboratorio): donde
//     se pulsa y que zona es cada punto.
// Todo lo de este fichero es PURO (no abre nada): se prueba sin el juego.
// =====================================================================================================================

/// <summary>Un actor de combate por su identificador comun a todas las maquinas: heroe = id de plantel (= su guid en
/// el registro); monstruo = guid del registro (= battle_guid).</summary>
public readonly record struct RefDeActor(bool EsHeroe, int Id)
{
    public override string ToString() => (EsHeroe ? "h:" : "m:") + Id.ToString(CultureInfo.InvariantCulture);

    public static RefDeActor? Analizar(string texto)
    {
        if (texto.Length < 3 || texto[1] != ':' || texto[0] is not ('h' or 'm')) return null;
        return int.TryParse(texto.AsSpan(2), NumberStyles.None, CultureInfo.InvariantCulture, out int id) ? new RefDeActor(texto[0] == 'h', id) : null;
    }
}

/// <summary>
/// LO QUE DICE LA MEMORIA del combate (orden `combate` del agente). <c>Estado</c> es el indice del estado <c>bs_*</c>
/// de ESTA compilacion (los numeros de eleccion estan en la tabla: <see cref="Compilacion.BsElige"/>...).
/// <c>DeTurno</c> = actor del turno por el indice sobre el vector de turnos; <c>Directo</c> = el puntero directo al
/// actor del turno: en la espera de una orden tienen que coincidir.
/// </summary>
public sealed record LecturaDeCombate(bool EnIncursion, int App, int Arena, int Estado, int Ronda, int Indice, int Turnos,
    RefDeActor? DeTurno, RefDeActor? Directo, int Mascara, string Habilidad, IReadOnlyList<RefDeActor> Objetivos, IReadOnlyList<RefDeActor?> Orden)
{
    public static LecturaDeCombate Fuera { get; } = new(false, -1, -1, 0, 0, 0, 0, null, null, 0, "", [], []);

    /// <summary>Lee la respuesta de la orden `combate`: <c>raid=1 app=8 arena=0 estado=30 ronda=1 indice=2 turnos=6
    /// actor=h:1 directo=h:1 mascara=1 habilidad=smite objetivos=m:21 orden=h:7,m:21,...</c>.</summary>
    public static LecturaDeCombate Analizar(string respuesta)
    {
        var p = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string par in respuesta.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            int corte = par.IndexOf('=');
            if (corte > 0) p[par[..corte]] = par[(corte + 1)..];
        }

        int Num(string clave) => p.TryGetValue(clave, out string? v) && int.TryParse(v, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int n) ? n : 0;
        if (p.GetValueOrDefault("raid") != "1") return Fuera with { App = p.ContainsKey("app") ? Num("app") : -1, Arena = p.ContainsKey("arena") ? Num("arena") : -1 };
        string habilidad = p.GetValueOrDefault("habilidad", "-");
        var objetivos = new List<RefDeActor>();
        foreach (string o in p.GetValueOrDefault("objetivos", "-").Split(',', StringSplitOptions.RemoveEmptyEntries))
            if (RefDeActor.Analizar(o) is { } r) objetivos.Add(r);
        var orden = new List<RefDeActor?>();
        if (p.GetValueOrDefault("orden", "-") is { } textoDeOrden && textoDeOrden != "-")
            foreach (string o in textoDeOrden.Split(',', StringSplitOptions.RemoveEmptyEntries)) orden.Add(RefDeActor.Analizar(o));
        return new LecturaDeCombate(true, Num("app"), Num("arena"), Num("estado"), Num("ronda"), Num("indice"), Num("turnos"),
            RefDeActor.Analizar(p.GetValueOrDefault("actor", "-")), RefDeActor.Analizar(p.GetValueOrDefault("directo", "-")),
            int.TryParse(p.GetValueOrDefault("mascara", "0"), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int m) ? m : 0,
            habilidad is "-" or "?" ? "" : habilidad, objetivos, orden);
    }

    /// <summary>¿El combate espera la orden de un HEROE? Estado de eleccion (de habilidad o de objetivo) y el actor del
    /// turno, por las dos vias, es un heroe. Es la senal FIRME (los monstruos pasan por los mismos estados: trampa 22
    /// del laboratorio) [MEDIDO por el laboratorio: 24 de 24 turnos de heroe].</summary>
    public bool EsperaOrdenDeHeroe(Compilacion c) =>
        EnIncursion && (Estado == c.BsElige || Estado == c.BsObjetivo) && DeTurno is { EsHeroe: true } && Directo == DeTurno;

    /// <summary>¿Hay un combate en marcha? (cualquier estado que no sea <c>bs_none</c>).</summary>
    public bool EnCombate => EnIncursion && Estado != 0;
}

/// <summary>LA COSTURA de «de donde sale el estado del combate» (encargo E3b, punto 1): hoy la memoria por el agente
/// (verificada en vivo). Si una compilacion nueva no tuviera esas direcciones verificadas, se cambia SOLO esto (p. ej.
/// por la iniciativa de <c>persist.raid.json</c> tras el guardado del turno, cruzada con el registro).</summary>
public interface IFuenteDeCombate
{
    LecturaDeCombate Leer();
}

/// <summary>La memoria del juego, por el agente (orden `combate`, en el hilo principal del juego).</summary>
public sealed class FuenteDeCombatePorAgente(ClienteAgente agente) : IFuenteDeCombate
{
    public LecturaDeCombate Leer() => LecturaDeCombate.Analizar(agente.Orden("combate"));
}

/// <summary>Un actor colocado en el combate, segun el registro.</summary>
/// <param name="Rangos">Los rangos (1..4) que ocupa: de la MASCARA <c>rank=0xM</c> (un monstruo de dos huecos, dos).</param>
public sealed record ActorEnCombate(int Guid, string Clase, bool EsHeroe, IReadOnlyList<int> Rangos, bool Cadaver)
{
    /// <summary>El rango mas bajo que ocupa (0 si el registro no dio mascara).</summary>
    public int Rango => Rangos.Count > 0 ? Rangos[0] : 0;

    public override string ToString() => $"{Guid}:{Clase}:{(EsHeroe ? "heroe" : "monstruo")}:{Rango}";
}

/// <summary>Como se ha parado el juego (DDCoop.Juego no conoce los contratos del demonio: este enumerado se traduce a
/// <c>ClaseDePunto</c> en <c>JuegoReal</c>).</summary>
public enum ClaseDeParada
{
    TurnoDeHeroe,
    FinDeCombate,
    Reposo,

    // [H4b] Paradas de MAZMORRA fuera de combate (docs\DISENO-MAZMORRA-COOP.md seccion 9 punto 1). Se anaden al final.
    CuriosidadPendiente,
    TrampaPendiente,
    ObstaculoPendiente,
    HambrePendiente,
    BotinPendiente,
    TurnoDeCampamento,
    DescansoDeCampamento,
    Pueblo,
}

/// <summary>UN PUNTO VISTO: el juego se ha parado. <c>Clave</c> identifica el punto dentro de ESTE proceso del juego
/// (dos sondeos del mismo punto dan la misma). <c>Resumen</c> = las lineas normalizadas del tramo que acaba aqui.</summary>
public sealed record PuntoVisto(ClaseDeParada Clase, int Heroe, string Clave, IReadOnlyList<string> Resumen, string Descripcion);

/// <summary>Una confirmacion del jugador RETENIDA por la porteria en modo captura (orden `captura` del agente), con lo
/// que la memoria decia en ese instante.</summary>
/// <param name="Zona"><c>pasar</c>, <c>h1</c>..<c>h4</c> (puesto de heroe) o <c>m1</c>..<c>m4</c> (puesto de monstruo).</param>
/// <param name="Ranura">La ultima ranura 1..4 que el jugador eligio en esta captura (tecla o icono); 0 = ninguna.</param>
public sealed record ConfirmacionRetenida(string Zona, int X, int Y, int Heroe, int Estado, string Habilidad, int Ranura, int Ronda, int Indice)
{
    /// <summary>Lee un elemento <c>c=zona:m1,x:761,y:400,heroe:3,estado:30,habilidad:incision,ranura:3,ronda:1,indice:0</c>.</summary>
    public static ConfirmacionRetenida? Analizar(string campos)
    {
        var p = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string par in campos.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            int corte = par.IndexOf(':');
            if (corte > 0) p[par[..corte]] = par[(corte + 1)..];
        }

        int Num(string clave) => p.TryGetValue(clave, out string? v) && int.TryParse(v, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int n) ? n : 0;
        if (!p.TryGetValue("zona", out string? zona) || zona.Length == 0) return null;
        string habilidad = p.GetValueOrDefault("habilidad", "-");
        return new ConfirmacionRetenida(zona, Num("x"), Num("y"), Num("heroe"), Num("estado"), habilidad is "-" or "?" ? "" : habilidad, Num("ranura"), Num("ronda"), Num("indice"));
    }
}

/// <summary>A quien se senala al aplicar una habilidad: heroe (id de plantel) o monstruo (guid), y el rango mas bajo
/// que ocupaba en el juego de quien la capturo (0 = no se sabe: no se comprueba).</summary>
public readonly record struct ObjetivoDeAccion(bool EsHeroe, int Id, int Rango)
{
    public override string ToString() => $"{(EsHeroe ? "H" : "M")}{Id}{(Rango > 0 ? "@" + Rango : "")}";
}

/// <param name="Aplicada">El juego EMPEZO a ejecutarla y el registro lo confirmo. False = el juego sigue donde estaba.</param>
/// <param name="Verificada">Ademas, la memoria dijo que la habilidad y el objetivo ejecutados eran los pedidos.</param>
public sealed record ResultadoDeAplicar(bool Aplicada, bool Verificada, string Detalle, int Ms);

/// <summary>
/// GEOMETRIA DEL COMBATE en una ventana 16:9 (todo se escala con el ancho; base 1280x720). De donde sale cada numero
/// [FICHERO + MEDIDO; no a ojo]:
///  - iconos de habilidad 1..4 y la X de pasar: rectangulos de la pantalla `combate` de
///    `..\Darkest Laboratorio\investigacion\interfaz\mapa_ui.py` (ficheros de diseno del juego) a 1280x720;
///  - puestos de los actores SIN giro de camara (campana con `combat_pivot_camera` = 0, que es como lanza el
///    cooperativo): heroe de rango r en x = k*(960 - c*(180 + 154*(r-1))), monstruo en x = k*(960 + c*(180 + 154*(r-1))),
///    c = 1251,1/1240, k = ancho/1920 [MEDIDO por el apartado de combate del laboratorio en sala y en pasillo:
///    heroes 519, 415, 312, 208 y monstruos 761, 865, 968, 1072; `investigacion\combate\INFORME.md` seccion 4];
///  - el clic sobre un actor va a y = 400 (vale tambien para cadaveres); la zona de un puesto es la franja de su
///    retrato de cuerpo entero (y de 227 a 465, +-47 px de su centro: los rectangulos `heroe_N` / `monstruo_N`).
/// LIMITE: con la camara girada (los escenarios de pega, o `combat_pivot_camera` = 1) los puestos son otros.
/// </summary>
public sealed class GeometriaDeCombate
{
    private const double Focal = 1251.1, Desvio = 180.0, Paso = 154.0;
    private readonly double _f;      // ancho / 1280
    private readonly double _k;      // ancho / 1920

    public GeometriaDeCombate(int ancho = 1280)
    {
        if (ancho < 320) throw new ArgumentOutOfRangeException(nameof(ancho));
        Ancho = ancho;
        _f = ancho / 1280.0;
        _k = ancho / 1920.0;
    }

    public int Ancho { get; }

    private int E(double v) => (int)Math.Round(v * _f);

    /// <summary>X del centro del puesto de ese rango (1..4).</summary>
    public double XDePuesto(bool heroe, int rango)
    {
        double d = Focal / 1240.0 * (Desvio + Paso * (rango - 1));
        return _k * (heroe ? 960 - d : 960 + d);
    }

    /// <summary>Donde se pulsa para senalar a un actor que ocupa esos rangos (la media de sus puestos, y = 400).</summary>
    public (int X, int Y) PuntoDeActor(bool heroe, IReadOnlyList<int> rangos)
    {
        if (rangos.Count == 0) throw new ArgumentException("el actor no ocupa ningun rango");
        return ((int)Math.Round(rangos.Average(r => XDePuesto(heroe, r))), E(400));
    }

    /// <summary>Centro del icono de la habilidad de esa ranura (1..4).</summary>
    public (int X, int Y) PuntoDeHabilidad(int ranura)
    {
        var z = ZonaDeHabilidad(ranura);
        return ((z.X0 + z.X1) / 2, (z.Y0 + z.Y1) / 2);
    }

    /// <summary>Centro de la X de pasar del estandarte.</summary>
    public (int X, int Y) PuntoDePasar => ((E(600) + E(613)) / 2, (E(503) + E(551)) / 2);

    /// <summary>Donde se deja el raton para que no este encima de nada (entre los dos grupos, arriba).</summary>
    public (int X, int Y) Aparcado => (E(640), E(215));

    private (int X0, int Y0, int X1, int Y1) ZonaDeHabilidad(int ranura) => ranura switch
    {
        1 => (E(347), E(503), E(395), E(551)),
        2 => (E(397), E(503), E(445), E(551)),
        3 => (E(448), E(503), E(496), E(551)),
        4 => (E(499), E(503), E(547), E(551)),
        _ => throw new ArgumentOutOfRangeException(nameof(ranura)),
    };

    /// <summary>Las zonas de la porteria: `hab1`..`hab4`, `pasar`, `h1`..`h4`, `m1`..`m4`.</summary>
    public IReadOnlyList<(string Nombre, int X0, int Y0, int X1, int Y1)> Zonas()
    {
        var zonas = new List<(string, int, int, int, int)>();
        for (int r = 1; r <= 4; r++)
        {
            var h = ZonaDeHabilidad(r);
            zonas.Add(("hab" + r, h.X0, h.Y0, h.X1, h.Y1));
        }

        zonas.Add(("pasar", E(600), E(503), E(613), E(551)));
        foreach (bool heroe in new[] { true, false })
            for (int r = 1; r <= 4; r++)
            {
                int cx = (int)Math.Round(XDePuesto(heroe, r));
                zonas.Add(((heroe ? "h" : "m") + r, cx - E(47), E(227), cx + E(47), E(465)));
            }

        return zonas;
    }

    /// <summary>Que zona es ese punto («» si ninguna): la misma cuenta que hace el agente.</summary>
    public string ZonaDe(int x, int y)
    {
        foreach (var z in Zonas())
            if (x >= z.X0 && x < z.X1 && y >= z.Y0 && y < z.Y1) return z.Nombre;
        return "";
    }
}

/// <summary>
/// SEGUIMIENTO DEL COMBATE por el registro: la FORMACION (quien ocupa cada rango, con cadaveres), contadores para
/// confirmar que una accion entro, y el RESUMEN DEL TRAMO en curso. Maquina PURA: recibe los <see cref="Suceso"/> de
/// <see cref="RegistroDelJuego"/>. No es segura entre hilos: quien la comparte la protege.
///
/// FORMACION [MEDIDO por el apartado de combate del laboratorio; porte de `combate.Analisis`]: el juego escribe un
/// BLOQUE de lineas `[CB] RERANK-POS` por bando cada vez que recoloca; el bloque sustituye la formacion de ese bando
/// (asi desaparece el que murio sin dejar cadaver; el que lo deja sigue con el MISMO guid y clase `corpse_*`). Las
/// lineas de tiradas de azar pueden caer en medio de un bloque; cualquier otra lo cierra.
///
/// RESUMEN DEL TRAMO, ESQUEMA 2 (docs\DISENO-EXPEDICION.md seccion 5; es el esquema 1 de E3a con dos cambios de E3b):
///   `estado bs_X` (los dos estados de eleccion se escriben `estado bs_turn_select` y las repetidas seguidas se
///   funden en una, TAMBIEN a traves de la frontera de un tramo: la que abre un tramo se quita si el anterior acabo
///   en eleccion, porque elegir o cambiar de habilidad antes de confirmar depende de cada jugador y no es estado);
///   `combate`; `actor guid=N clase=C rango=0xM pos=P`; `acierto p=..`; `tirada r=..`; `muerte guid=N start|finish`;
///   `monstruos derrotados`; `botin clase:N objeto tabla=Y`; `zona A baldosa=T`; `baldosa N`; `puerta`.
///   SIN la narracion (no es senal firme: si el narrador esta ocupado la linea no sale [MEDIDO por el laboratorio])
///   y SIN tiradas de azar (las cubre el conjunto posterior de generadores).
/// </summary>
public sealed class SeguimientoDeCombate(Func<string, bool> esClaseDeHeroe)
{
    public const byte EsquemaDelResumen = 2;
    private static readonly string[] Eleccion = { "bs_turn_select_skill", "bs_turn_select_targets" };

    private readonly Dictionary<int, ActorEnCombate> _heroes = new(), _monstruos = new();
    private readonly List<ActorEnCombate> _bloque = new();
    private List<string> _tramo = new();
    private bool _ultimaFueEleccion;

    /// <summary>Combates empezados (`Battle!`).</summary>
    public int Combates { get; private set; }

    /// <summary>Turnos que han llegado a pedir orden (`bs_turn_start`), de heroe o de monstruo.</summary>
    public int Turnos { get; private set; }

    /// <summary>Habilidades ejecutadas (`bs_turn_do_skill`), de heroe o de monstruo.</summary>
    public int Habilidades { get; private set; }

    /// <summary>Turnos gastados SIN habilidad: `bs_after_turn` viniendo de un estado de eleccion (pasar, mover...).</summary>
    public int TurnosSinHabilidad { get; private set; }

    /// <summary>Combates terminados (cambio a `bs_none`).</summary>
    public int Finales { get; private set; }

    /// <summary>`Monsters defeated!`.</summary>
    public int Victorias { get; private set; }

    /// <summary>Cambios de zona (`move to area`).</summary>
    public int Zonas { get; private set; }

    /// <summary>Ultimo estado `bs_*` («» fuera de combate).</summary>
    public string Estado { get; private set; } = "";

    /// <summary>Lineas del tramo abierto (para diagnostico; <see cref="CerrarTramo"/> las entrega).</summary>
    public int LineasDelTramo => _tramo.Count;

    public IReadOnlyCollection<ActorEnCombate> Heroes => _heroes.Values;
    public IReadOnlyCollection<ActorEnCombate> Monstruos => _monstruos.Values;

    public IEnumerable<ActorEnCombate> Actores => _heroes.Values.Concat(_monstruos.Values).OrderBy(a => a.Guid);

    public ActorEnCombate? Buscar(bool heroe, int id) => (heroe ? _heroes : _monstruos).GetValueOrDefault(id);

    /// <summary>El actor de ese bando que ocupa ese rango (un monstruo de dos huecos ocupa dos).</summary>
    public ActorEnCombate? EnRango(bool heroe, int rango) =>
        (heroe ? _heroes : _monstruos).Values.FirstOrDefault(a => a.Rangos.Contains(rango));

    public void Procesar(IEnumerable<Suceso> sucesos)
    {
        foreach (var s in sucesos) Procesar(s);
    }

    public void Procesar(Suceso s)
    {
        if (s.Tipo == TipoSuceso.PosicionActor)
        {
            int guid = int.Parse(s["guid"], CultureInfo.InvariantCulture);
            string clase = s["clase"];
            bool cadaver = clase.StartsWith("corpse", StringComparison.Ordinal);
            bool heroe = !cadaver && esClaseDeHeroe(clase);
            int mascara = int.TryParse(s["mascara"], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int m) ? m : 0;
            var rangos = new List<int>();
            for (int r = 1; r <= 4; r++)
                if ((mascara & (1 << (r - 1))) != 0) rangos.Add(r);
            if (_bloque.Any(a => a.Guid == guid && a.EsHeroe == heroe)) CerrarBloque();
            _bloque.Add(new ActorEnCombate(guid, clase, heroe, rangos, cadaver));
            Anotar($"actor guid={guid} clase={clase} rango=0x{s["mascara"]} pos={s["rango"]}");
            return;
        }

        if (s.EsTiradaDeAzar) return;                                // caen en medio de un bloque y no lo cierran; no van al resumen
        CerrarBloque();
        switch (s.Tipo)
        {
            case TipoSuceso.InicioCombate:
                Combates++;
                _heroes.Clear();
                _monstruos.Clear();
                Anotar("combate");
                break;

            case TipoSuceso.CambioEstadoCombate:
            {
                string a = s["a"], de = s["de"];
                if (a == "bs_none")
                {
                    if (de != "bs_none") Finales++;
                    Estado = "";
                }
                else
                {
                    Estado = a;
                    if (a == "bs_turn_start") Turnos++;
                    else if (a == "bs_turn_do_skill") Habilidades++;
                    else if (a == "bs_after_turn" && Eleccion.Contains(de)) TurnosSinHabilidad++;
                }

                if (Eleccion.Contains(a))
                {
                    if (!_ultimaFueEleccion) _tramo.Add("estado bs_turn_select");
                    _ultimaFueEleccion = true;
                }
                else
                {
                    Anotar("estado " + a);
                }

                break;
            }

            case TipoSuceso.Probabilidad:
                Anotar("acierto p=" + s["probabilidad"]);
                break;
            case TipoSuceso.TiradaAcierto:
                Anotar("tirada r=" + s["tirada"]);
                break;
            case TipoSuceso.MuerteActor:
                Anotar($"muerte guid={s["guid"]} {s["fase"]}");
                break;
            case TipoSuceso.MonstruosDerrotados:
                Victorias++;
                Anotar("monstruos derrotados");
                break;
            case TipoSuceso.Botin:
                Anotar($"botin {s["clase"]}:{s["id"]} {s["objeto"]} tabla={s["tabla"]}");
                break;
            case TipoSuceso.Zona:
                Zonas++;
                Anotar($"zona {s["zona"]} baldosa={s["baldosa"]}");
                break;
            case TipoSuceso.Baldosa:
                Anotar("baldosa " + s["baldosa"]);
                break;
            case TipoSuceso.Puerta:
                Anotar("puerta");
                break;
        }
    }

    private void Anotar(string linea)
    {
        _tramo.Add(linea);
        _ultimaFueEleccion = false;
    }

    private void CerrarBloque()
    {
        if (_bloque.Count == 0) return;
        foreach (bool heroe in new[] { true, false })
        {
            var delBando = _bloque.Where(a => a.EsHeroe == heroe).ToList();
            if (delBando.Count == 0) continue;
            var destino = heroe ? _heroes : _monstruos;
            destino.Clear();
            foreach (var a in delBando) destino[a.Guid] = a;
        }

        _bloque.Clear();
    }

    /// <summary>Da por cerrado el bloque de formacion a medias (el registro ya no esta escribiendo).</summary>
    public void Asentar() => CerrarBloque();

    /// <summary>Entrega las lineas del tramo y abre otro. La fusion de los estados de eleccion sigue a traves de la
    /// frontera.</summary>
    public IReadOnlyList<string> CerrarTramo()
    {
        CerrarBloque();
        var lineas = _tramo;
        _tramo = new List<string>();
        return lineas;
    }

    /// <summary>Un proceso NUEVO del juego ha cargado la partida: lo de antes ya no cuenta (el tramo empieza de cero).</summary>
    public void Olvidar()
    {
        _bloque.Clear();
        _heroes.Clear();
        _monstruos.Clear();
        _tramo = new List<string>();
        _ultimaFueEleccion = false;
        Estado = "";
    }
}
