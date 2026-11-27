using System.Globalization;

namespace DDCoop.Nucleo.Dobles;

/// <summary>Un actor de la mazmorra simulada. Como en el juego: el guid de un heroe es su id de plantel; los
/// monstruos reciben el suyo de un contador al nacer.</summary>
public sealed class ActorSimulado
{
    public int Guid { get; init; }
    public string Clase { get; init; } = "";
    public int Rango { get; set; }
    public int Vida { get; set; }
    public bool Vivo => Vida > 0;
}

/// <summary>[H4a] Lo que para al grupo en un pasillo (frontera de un tramo de mazmorra, fuera de combate).</summary>
public enum EventoDeMazmorra : byte
{
    Ninguno = 0,
    Curiosidad = 1,
    Trampa = 2,
    Obstaculo = 3,
    Hambre = 4,
    Botin = 5,
}

/// <summary>
/// [E3a] UNA MAZMORRA DE MENTIRA, DETERMINISTA, para probar la expedicion por decisiones sin el juego: es lo que
/// <see cref="JuegoDoble"/> «tiene dentro». NO es Darkest Dungeon ni lo imita en sus reglas; imita lo que al demonio
/// le importa de el [MEDIDO en el laboratorio, AGENTS.md del laboratorio 3.4 y 4]:
///  - el combate va por rondas con iniciativa tirada; los turnos de MONSTRUO se resuelven solos y los de HEROE son
///    puntos de decision;
///  - el combate tira de su generador <c>battle</c> (que nace de <c>rules</c> al empezar y SE GUARDA en la partida)
///    y algunas cosas tiran de <c>rules</c> (que NO se guarda): por eso hay que sellar;
///  - todo lo que pasa deja lineas en un «registro» (el tramo), con guid y nunca con nombres;
///  - la partida se guarda en cada punto y con ella se puede seguir en otro juego (<see cref="Guardar"/> /
///    <see cref="Cargar"/>); el contador de guid NO entra en la huella de estado pero decide el guid de los monstruos
///    que nazcan despues (el desfase de la verificacion V2 de E2 se provoca con <c>JuegoDoble.DerivaDeGuidAlCargar</c>).
/// Misma partida + mismos generadores + mismas acciones = mismas lineas y misma huella, en cualquier maquina.
/// </summary>
public sealed class MazmorraSimulada
{
    /// <summary>El fichero de la «partida» dentro de la carpeta de perfil (viaja en el blob como uno mas).</summary>
    public const string NombreDeFichero = "persist.ddcoop_doble.bin";

    private const byte Version = 2; // [H4a] 2: ademas del combate, el estado de navegacion fuera de combate
    private const uint Modulo = 2147483647; // 2^31 - 1: Park-Miller, como el juego

    public List<ActorSimulado> Heroes { get; } = new();
    public List<ActorSimulado> Monstruos { get; } = new();
    public bool EnCombate { get; private set; }

    /// <summary>El generador del combate. Se guarda con la partida.</summary>
    public uint Battle { get; set; } = 1;

    public int Ronda { get; private set; }

    /// <summary>Guid de los actores de la ronda en curso, por iniciativa.</summary>
    public List<int> Orden { get; } = new();

    public int Indice { get; private set; }

    /// <summary>De aqui sale el guid del proximo monstruo (como <c>nextGuid</c> del plantel).</summary>
    public int SiguienteGuid { get; set; } = 20;

    public int Combates { get; private set; }

    /// <summary>Cuantas veces se ha cargado esta partida (como los contadores de estadisticas): no entra en la huella.</summary>
    public int Cargas { get; set; }

    public int Oro { get; private set; }

    // -----------------------------------------------------------------------------------------------------
    // [H4a] Navegacion fuera de combate: un mapa FIJO y determinista (no es el de Darkest; imita lo que al demonio
    // le importa: salas, pasillos con baldosas, eventos por baldosa, combate de sala, sala final). El LIDER navega.
    // -----------------------------------------------------------------------------------------------------

    public const string SalaInicial = "rooENTRADA";

    private sealed record DefSala(string Id, int Monstruos, bool Final);
    private sealed record DefCorredor(string Id, int Baldosas, IReadOnlyDictionary<int, EventoDeMazmorra> Eventos);

    private static readonly Dictionary<string, DefSala> Salas = new()
    {
        ["rooENTRADA"] = new("rooENTRADA", 0, false),
        ["rooSALA1"] = new("rooSALA1", 2, false),
        ["rooFINAL"] = new("rooFINAL", 0, true),
    };

    private static readonly Dictionary<(string, string), DefCorredor> Corredores = new()
    {
        [("rooENTRADA", "rooSALA1")] = new("corA", 4, new Dictionary<int, EventoDeMazmorra>
        {
            [1] = EventoDeMazmorra.Curiosidad, [2] = EventoDeMazmorra.Trampa, [3] = EventoDeMazmorra.Hambre,
        }),
        [("rooSALA1", "rooFINAL")] = new("corB", 3, new Dictionary<int, EventoDeMazmorra> { [1] = EventoDeMazmorra.Obstaculo }),
    };

    /// <summary>Sala en la que esta el grupo, u ORIGEN del pasillo que recorre.</summary>
    public string Sala { get; private set; } = SalaInicial;

    /// <summary>Sala a la que va (vacio = quieto en una sala, sin navegar).</summary>
    public string Destino { get; private set; } = "";

    /// <summary>Baldosa del pasillo en curso (0 en una sala).</summary>
    public int Baldosa { get; private set; }

    /// <summary>Hasta que baldosa anda el grupo: un numero grande (>= largo del pasillo) = hasta la puerta (IR_A_SALA,
    /// CRUZAR_PUERTA); uno menor = para ahi (ANDAR_HASTA). Se para igual en cada evento.</summary>
    private int _baldosaObjetivo;

    public int Comida { get; set; } = 8;
    public int Antorcha { get; set; } = 75;
    public bool MisionTerminada { get; private set; }

    /// <summary>El evento que ha parado al grupo (o <c>Ninguno</c>).</summary>
    public EventoDeMazmorra Evento { get; private set; }

    public bool EnCampamento { get; private set; }
    private readonly List<int> _ordenCamp = new();
    private int _indiceCamp;
    public int Acampadas { get; private set; }

    /// <summary>La prueba lo pone a true para que el DESCANSO termine en una EMBOSCADA (combate).</summary>
    public bool EmboscadaTrasDescanso { get; set; }

    /// <summary>Para el registro: la zona (sala o pasillo) donde esta el grupo.</summary>
    public string Zona => Destino.Length > 0 ? Corredores[(Sala, Destino)].Id : Sala;

    private static DefCorredor? Corredor(string desde, string hacia) => Corredores.GetValueOrDefault((desde, hacia));

    private static ClaseDePunto ClaseDeEvento(EventoDeMazmorra ev) => ev switch
    {
        EventoDeMazmorra.Curiosidad => ClaseDePunto.CuriosidadPendiente,
        EventoDeMazmorra.Trampa => ClaseDePunto.TrampaPendiente,
        EventoDeMazmorra.Obstaculo => ClaseDePunto.ObstaculoPendiente,
        EventoDeMazmorra.Hambre => ClaseDePunto.HambrePendiente,
        EventoDeMazmorra.Botin => ClaseDePunto.BotinPendiente,
        _ => ClaseDePunto.Reposo,
    };

    public static MazmorraSimulada Nueva(IEnumerable<int> heroes)
    {
        var m = new MazmorraSimulada();
        var rango = 0;
        foreach (var id in heroes) m.Heroes.Add(new ActorSimulado { Guid = id, Clase = "heroe", Rango = ++rango, Vida = 30 });
        if (m.Heroes.Count is 0 or > 4) throw new ArgumentException("Un grupo lleva de 1 a 4 heroes.");
        return m;
    }

    /// <summary>A quien le toca (su guid), o null si no hay combate o la ronda aun no se ha tirado.</summary>
    public int? ActorDeTurno => EnCombate && Indice < Orden.Count ? Orden[Indice] : null;

    /// <summary>[H4a] La clase del punto en que esta PARADO el grupo AHORA, SIN avanzar: para anunciar donde quedo el
    /// juego tras cargar una partida (trasplante). No camina.</summary>
    public ClaseDePunto ClaseDePuntoActual =>
        MisionTerminada ? ClaseDePunto.Pueblo
        : EnCombate ? (ActorDeTurno is not null ? ClaseDePunto.TurnoDeHeroe : ClaseDePunto.FinDeCombate)
        : EnCampamento ? (_indiceCamp < _ordenCamp.Count ? ClaseDePunto.TurnoDeCampamento : ClaseDePunto.DescansoDeCampamento)
        : Evento != EventoDeMazmorra.Ninguno ? ClaseDeEvento(Evento)
        : ClaseDePunto.Reposo;

    /// <summary>[H4a] El heroe cuyo turno (de combate o de campamento) espera orden AHORA, o 0.</summary>
    public int ActorActual =>
        EnCombate ? (ActorDeTurno ?? 0)
        : EnCampamento && _indiceCamp < _ordenCamp.Count ? _ordenCamp[_indiceCamp]
        : 0;

    public IEnumerable<ActorSimulado> HeroesVivos => Heroes.Where(h => h.Vivo).OrderBy(h => h.Rango);
    public IEnumerable<ActorSimulado> MonstruosVivos => Monstruos.Where(m => m.Vivo).OrderBy(m => m.Rango);

    // -----------------------------------------------------------------------------------------------------
    // El azar: Park-Miller
    // -----------------------------------------------------------------------------------------------------

    public static uint Paso(uint estado) => (uint)((ulong)(estado % Modulo == 0 ? 1 : estado % Modulo) * 16807 % Modulo);

    private static double Tirar(ref uint estado)
    {
        estado = Paso(estado);
        return estado / (double)Modulo;
    }

    // -----------------------------------------------------------------------------------------------------
    // El combate
    // -----------------------------------------------------------------------------------------------------

    /// <summary>Empieza un combate: nacen los monstruos (con guid del contador) y <c>battle</c> se siembra con el
    /// estado de <c>rules</c>. No avanza: despues, <see cref="Avanzar"/>.</summary>
    public void EmpezarCombate(int monstruos, uint rules, List<string> tramo)
    {
        if (EnCombate) throw new InvalidOperationException("Ya hay un combate en curso.");
        if (monstruos is < 1 or > 4) throw new ArgumentOutOfRangeException(nameof(monstruos));
        EnCombate = true;
        Combates++;
        Battle = rules;
        Ronda = 0;
        Indice = 0;
        Orden.Clear();
        Monstruos.Clear();
        tramo.Add("combate");
        tramo.Add("estado bs_create");
        for (var i = 0; i < monstruos; i++)
        {
            var m = new ActorSimulado { Guid = SiguienteGuid++, Clase = "esqueleto", Rango = i + 1, Vida = 12 };
            Monstruos.Add(m);
            tramo.Add(Inv($"actor guid={m.Guid} clase={m.Clase} rango={m.Rango}"));
        }
    }

    /// <summary>
    /// Resuelve lo que no decide nadie hasta el siguiente PUNTO (frontera de tramo): combate (ronda, turnos de
    /// monstruo, fin), acampada (turno de campamento por heroe o descanso), NAVEGACION (andar el pasillo hasta un
    /// evento, la puerta o la sala) o reposo. <paramref name="actor"/> = el heroe de turno (combate o campamento), 0
    /// si no aplica. [H4a].
    /// </summary>
    public ClaseDePunto Avanzar(ref uint rules, List<string> tramo, out int actor)
    {
        actor = 0;
        while (true)
        {
            if (EnCombate) return AvanzarCombate(ref rules, tramo, out actor);
            if (MisionTerminada) return ClaseDePunto.Pueblo;
            if (EnCampamento)
            {
                if (_indiceCamp < _ordenCamp.Count) { actor = _ordenCamp[_indiceCamp]; return ClaseDePunto.TurnoDeCampamento; }
                return ClaseDePunto.DescansoDeCampamento;
            }

            if (Evento != EventoDeMazmorra.Ninguno) return ClaseDeEvento(Evento);
            if (Destino.Length > 0)
            {
                if (PasoDeNavegacion(ref rules, tramo) is { } clase) return clase;
                continue; // ha entrado en una sala CON combate: la vuelta siguiente lo resuelve
            }

            return ClaseDePunto.Reposo;
        }
    }

    /// <summary>Anda el pasillo en curso hasta el siguiente PARON: un evento (lo deja en <see cref="Evento"/>) o la
    /// puerta (entra en la sala destino). Devuelve la clase del punto, o null si entro en una sala CON combate (que
    /// resuelve <see cref="Avanzar"/> en la vuelta siguiente).</summary>
    private ClaseDePunto? PasoDeNavegacion(ref uint rules, List<string> tramo)
    {
        var cor = Corredor(Sala, Destino) ?? throw new InvalidOperationException($"No hay pasillo de {Sala} a {Destino}.");
        var tope = Math.Min(_baldosaObjetivo, cor.Baldosas - 1);
        while (Baldosa < tope)
        {
            Baldosa++;
            tramo.Add(Inv($"baldosa {Baldosa} estres r={Tirar(ref rules):F4}")); // una tirada de rules por baldosa (como el juego)
            if (cor.Eventos.TryGetValue(Baldosa, out var ev))
            {
                Evento = ev;
                tramo.Add(Inv($"evento {ev}"));
                return ClaseDeEvento(ev);
            }
        }

        if (_baldosaObjetivo < cor.Baldosas) return ClaseDePunto.Reposo; // ANDAR_HASTA: para en el pasillo, sin cruzar

        // Se cruza la puerta del final y se entra en la sala destino.
        tramo.Add("puerta");
        var sala = Destino;
        (Sala, Destino, Baldosa) = (sala, "", 0);
        tramo.Add(Inv($"zona {sala}"));
        var def = Salas[sala];
        if (def.Monstruos > 0)
        {
            EmpezarCombate(def.Monstruos, rules, tramo);
            return null; // combate: Avanzar lo resuelve
        }

        return ClaseDePunto.Reposo;
    }

    private ClaseDePunto AvanzarCombate(ref uint rules, List<string> tramo, out int actor)
    {
        actor = 0;
        while (true)
        {
            if (!MonstruosVivos.Any())
            {
                tramo.Add("monstruos derrotados");
                var botin = 100 + (int)(Tirar(ref rules) * 400);
                Oro += botin;
                tramo.Add(Inv($"botin oro={botin}"));
                return Terminar(tramo);
            }

            if (!HeroesVivos.Any())
            {
                tramo.Add("grupo derrotado");
                return Terminar(tramo);
            }

            if (Indice >= Orden.Count) TirarRonda(tramo);
            var guid = Orden[Indice];
            var heroe = Heroes.FirstOrDefault(h => h.Guid == guid && h.Vivo);
            if (heroe is not null)
            {
                tramo.Add("estado bs_turn_select_skill");
                actor = guid;
                return ClaseDePunto.TurnoDeHeroe;
            }

            var monstruo = Monstruos.FirstOrDefault(m => m.Guid == guid && m.Vivo);
            if (monstruo is not null) TurnoDeMonstruo(monstruo, ref rules, tramo);
            Indice++; // los muertos pierden el turno
        }
    }

    private ClaseDePunto Terminar(List<string> tramo)
    {
        tramo.Add("estado bs_none");
        EnCombate = false;
        Monstruos.Clear();
        Orden.Clear();
        Indice = 0;
        return ClaseDePunto.FinDeCombate;
    }

    private void TirarRonda(List<string> tramo)
    {
        Ronda++;
        var battle = Battle;
        var tiradas = new List<(int Guid, int Iniciativa)>();
        foreach (var a in HeroesVivos.Select(h => (Actor: h, Base: 5)).Concat(MonstruosVivos.Select(m => (Actor: m, Base: 4))))
            tiradas.Add((a.Actor.Guid, a.Base + (int)(Tirar(ref battle) * 8)));
        Battle = battle;
        Orden.Clear();
        Orden.AddRange(tiradas.OrderByDescending(t => t.Iniciativa).ThenBy(t => t.Guid).Select(t => t.Guid));
        Indice = 0;
        tramo.Add(Inv($"ronda {Ronda}"));
        tramo.Add("iniciativa " + string.Join(',', Orden));
    }

    private void TurnoDeMonstruo(ActorSimulado monstruo, ref uint rules, List<string> tramo)
    {
        var battle = Battle;
        var vivos = HeroesVivos.ToArray();
        var objetivo = vivos[Math.Min(vivos.Length - 1, (int)(Tirar(ref battle) * vivos.Length))];
        tramo.Add("estado bs_turn_do_skill");
        var tirada = Tirar(ref battle);
        tramo.Add(Inv($"acierto p=0.750 r={tirada:F4}"));
        if (tirada < 0.75)
        {
            var dano = 2 + (int)(Tirar(ref battle) * 5);
            objetivo.Vida -= dano;
            tramo.Add(Inv($"dano guid={objetivo.Guid} valor={dano}"));
            tramo.Add(Inv($"estres guid={objetivo.Guid} valor={(int)(Tirar(ref rules) * 10)}")); // de rules: no se guarda
            if (!objetivo.Vivo) Matar(objetivo, Heroes, tramo);
        }

        Battle = battle;
        tramo.Add("estado bs_after_turn");
    }

    /// <summary>
    /// Aplica la decision del heroe de turno. Devuelve null si se aplico (y el turno pasa), o el PORQUE si no (y nada
    /// cambia): no le toca a ese heroe, el objetivo no existe o no esta en el rango que dice, ranura invalida...
    /// </summary>
    public string? Aplicar(AccionIncursion accion, ref uint rules, List<string> tramo)
    {
        // [H4a] Fuera de combate: las ORDENES DE MAZMORRA (del lider) y las de CAMPAMENTO (de cada dueno).
        if (EsOrdenDeMazmorra(accion)) return AplicarOrdenDeMazmorra(accion, ref rules, tramo);

        if (ActorDeTurno is not { } deTurno || Heroes.FirstOrDefault(h => h.Guid == deTurno && h.Vivo) is not { } heroe)
            return "no hay ningun heroe esperando orden";
        if (accion.Actor?.Valor != deTurno) return Inv($"le toca a H{deTurno}, no a {accion.Actor?.ToString() ?? "nadie"}");

        switch (accion.Tipo)
        {
            case TipoAccion.Habilidad:
                if (accion.Cantidad is < 1 or > 4) return Inv($"ranura de habilidad {accion.Cantidad}: van de 1 a 4");
                if (accion.Objetivos.Count == 0 || accion.Objetivos[0].Bando != BandoActor.Monstruo) return "la habilidad simulada necesita un monstruo como objetivo";
                var senalado = accion.Objetivos[0];
                var monstruo = Monstruos.FirstOrDefault(m => m.Guid == senalado.Valor && m.Vivo);
                if (monstruo is null)
                    return Inv($"no hay ningun monstruo vivo con guid {senalado.Valor} (vivos: {string.Join(',', MonstruosVivos.Select(m => Inv($"{m.Guid}@{m.Rango}")))})");
                if (senalado.Rango != 0 && senalado.Rango != monstruo.Rango)
                    return Inv($"el monstruo {monstruo.Guid} esta en el rango {monstruo.Rango}, no en el {senalado.Rango}");
                var battle = Battle;
                tramo.Add("estado bs_turn_do_skill");
                var probabilidad = 0.85 + 0.02 * accion.Cantidad;
                var tirada = Tirar(ref battle);
                tramo.Add(Inv($"acierto p={probabilidad:F3} r={tirada:F4}"));
                if (tirada < probabilidad)
                {
                    var dano = 4 + accion.Cantidad + (int)(Tirar(ref battle) * 6);
                    monstruo.Vida -= dano;
                    tramo.Add(Inv($"dano guid={monstruo.Guid} valor={dano}"));
                    if (!monstruo.Vivo) Matar(monstruo, Monstruos, tramo);
                }

                Battle = battle;
                break;

            case TipoAccion.Pasar:
                tramo.Add("turno sin habilidad");
                tramo.Add(Inv($"estres guid={heroe.Guid} valor={(int)(Tirar(ref rules) * 10)}"));
                break;

            case TipoAccion.Mover:
                var vivos = HeroesVivos.ToArray();
                if (accion.Cantidad < 1 || accion.Cantidad > vivos.Length) return Inv($"rango de destino {accion.Cantidad}: hay {vivos.Length} heroes");
                if (accion.Cantidad == heroe.Rango) return "ya esta en ese rango";
                var otro = vivos.First(h => h.Rango == accion.Cantidad);
                (otro.Rango, heroe.Rango) = (heroe.Rango, otro.Rango);
                tramo.Add("turno sin habilidad");
                tramo.Add(Inv($"mover guid={heroe.Guid} rango={heroe.Rango}"));
                break;

            default:
                return $"la mazmorra simulada no sabe aplicar acciones de tipo {accion.Tipo}";
        }

        tramo.Add("estado bs_after_turn");
        Indice++;
        return null;
    }

    // -----------------------------------------------------------------------------------------------------
    // [H4a] Ordenes de MAZMORRA fuera de combate (del lider) y de CAMPAMENTO (de cada dueno)
    // -----------------------------------------------------------------------------------------------------

    /// <summary>Si esta accion es una orden de mazmorra o de campamento (y NO una accion de combate).</summary>
    public static bool EsOrdenDeMazmorra(AccionIncursion a) => a.Tipo switch
    {
        TipoAccion.IrASala or TipoAccion.AndarHasta or TipoAccion.Puerta or TipoAccion.Curio or TipoAccion.Trampa
            or TipoAccion.Obstaculo or TipoAccion.Hambre or TipoAccion.Botin or TipoAccion.Antorcha
            or TipoAccion.FinDeMision or TipoAccion.Campamento => true,
        TipoAccion.Objeto or TipoAccion.Retirada => a.Actor is null, // en combate (con heroe) NO lo es
        _ => false,
    };

    private string? AplicarOrdenDeMazmorra(AccionIncursion a, ref uint rules, List<string> tramo)
    {
        if (EnCombate) return "no se puede dar una orden de mazmorra en combate";
        switch (a.Tipo)
        {
            case TipoAccion.IrASala:
                if (Destino.Length > 0) return "el grupo ya esta andando un pasillo";
                if (Evento != EventoDeMazmorra.Ninguno || EnCampamento || MisionTerminada) return "ahora no se puede navegar";
                if (Corredor(Sala, a.Opcion) is null) return Inv($"no hay pasillo de {Sala} a {a.Opcion}");
                (Destino, Baldosa, _baldosaObjetivo) = (a.Opcion, 0, int.MaxValue);
                tramo.Add(Inv($"ir a {a.Opcion}"));
                return null;

            case TipoAccion.AndarHasta:
                if (Destino.Length == 0) return "el grupo no esta en un pasillo";
                if (Evento != EventoDeMazmorra.Ninguno) return "hay un evento sin resolver";
                _baldosaObjetivo = Math.Max(Baldosa, a.Cantidad);
                tramo.Add(Inv($"andar hasta {a.Cantidad}"));
                return null;

            case TipoAccion.Puerta:
                if (Destino.Length == 0) return "el grupo no esta en un pasillo";
                if (Evento != EventoDeMazmorra.Ninguno) return "hay un evento sin resolver antes de la puerta";
                _baldosaObjetivo = int.MaxValue;
                tramo.Add("cruzar puerta");
                return null;

            case TipoAccion.Curio:
                if (Evento != EventoDeMazmorra.Curiosidad) return "no hay ninguna curiosidad delante";
                Evento = EventoDeMazmorra.Ninguno;
                tramo.Add(Inv($"curio {a.IdContenido} {a.Opcion}"));
                if (a.Opcion == "pasar") return null;
                if (a.Opcion == "objeto") tramo.Add(Inv($"usa {a.ItemUsado}"));
                Evento = EventoDeMazmorra.Botin; // una curiosidad completa abre el pergamino de botin
                tramo.Add("botin ofrecido");
                return null;

            case TipoAccion.Botin:
                if (Evento != EventoDeMazmorra.Botin) return "no hay botin ofrecido";
                Evento = EventoDeMazmorra.Ninguno;
                if (a.Opcion == "coger") { var oro = 50 + (int)(Tirar(ref rules) * 100); Oro += oro; tramo.Add(Inv($"botin coger oro={oro}")); }
                else tramo.Add("botin dejar");
                return null;

            case TipoAccion.Trampa:
                if (Evento != EventoDeMazmorra.Trampa) return "no hay ninguna trampa delante";
                Evento = EventoDeMazmorra.Ninguno;
                if (a.Opcion == "desarmar") tramo.Add(Inv($"trampa desarmar r={Tirar(ref rules):F4}"));
                else { var h = HeroesVivos.First(); h.Vida -= 5; tramo.Add(Inv($"trampa pisar dano guid={h.Guid} valor=5")); if (!h.Vivo) Matar(h, Heroes, tramo); }
                return null;

            case TipoAccion.Obstaculo:
                if (Evento != EventoDeMazmorra.Obstaculo) return "no hay ningun obstaculo delante";
                Evento = EventoDeMazmorra.Ninguno;
                if (a.Opcion == "pala") tramo.Add("obstaculo pala");
                else { Antorcha = Math.Max(0, Antorcha - 20); tramo.Add("obstaculo mano"); }
                return null;

            case TipoAccion.Hambre:
                if (Evento != EventoDeMazmorra.Hambre) return "no hay pergamino de hambre";
                Evento = EventoDeMazmorra.Ninguno;
                if (a.Opcion == "comer") { var n = HeroesVivos.Count(); Comida = Math.Max(0, Comida - n); tramo.Add(Inv($"hambre comer n={n}")); }
                else { foreach (var h in HeroesVivos) h.Vida -= 3; tramo.Add("hambre ayunar"); }
                return null;

            case TipoAccion.Antorcha:
                Antorcha = Math.Min(100, Antorcha + 25);
                tramo.Add(Inv($"antorcha {Antorcha}"));
                return null;

            case TipoAccion.Objeto: // OBJETO_MAZMORRA sobre un heroe
                if (a.Objetivos.Count == 0 || a.Objetivos[0].Bando != BandoActor.Heroe) return "el objeto de mazmorra necesita un heroe objetivo";
                var sobre = Heroes.FirstOrDefault(x => x.Guid == a.Objetivos[0].Valor && x.Vivo);
                if (sobre is null) return Inv($"no hay heroe vivo con guid {a.Objetivos[0].Valor}");
                sobre.Vida = Math.Min(30, sobre.Vida + 8);
                tramo.Add(Inv($"objeto {a.IdContenido} guid={sobre.Guid}"));
                return null;

            case TipoAccion.FinDeMision:
            case TipoAccion.Retirada:
                if (Destino.Length > 0 || EnCampamento) return "ahora no se puede terminar la mision";
                MisionTerminada = true;
                tramo.Add(a.Tipo == TipoAccion.FinDeMision ? "mision completada" : "mision abandonada");
                return null;

            case TipoAccion.Campamento:
                return AplicarCampamento(a, ref rules, tramo);

            default:
                return Inv($"la mazmorra simulada no sabe aplicar la orden {a.Tipo}");
        }
    }

    private string? AplicarCampamento(AccionIncursion a, ref uint rules, List<string> tramo)
    {
        if (a.Actor is null) // el lider: abrir el campamento o cerrarlo con el descanso
        {
            if (a.Opcion == "acampar")
            {
                if (EnCampamento || Destino.Length > 0 || Evento != EventoDeMazmorra.Ninguno || MisionTerminada) return "ahora no se puede acampar";
                if (Comida < 1) return "no hay lena/comida para acampar";
                EnCampamento = true;
                Acampadas++;
                _ordenCamp.Clear();
                _ordenCamp.AddRange(HeroesVivos.Select(h => h.Guid)); // por rango
                _indiceCamp = 0;
                tramo.Add("acampar");
                return null;
            }

            if (a.Opcion == "rest")
            {
                if (!EnCampamento) return "no hay campamento que cerrar";
                EnCampamento = false;
                _ordenCamp.Clear();
                _indiceCamp = 0;
                tramo.Add("descanso");
                if (EmboscadaTrasDescanso)
                {
                    EmboscadaTrasDescanso = false;
                    tramo.Add("emboscada");
                    EmpezarCombate(2, rules, tramo);
                }

                return null;
            }

            return "orden de campamento del lider no reconocida (acampar|rest)";
        }

        // Habilidad de campamento de un heroe: la decide SU dueno, no el lider.
        if (!EnCampamento) return "no hay campamento abierto";
        if (_indiceCamp >= _ordenCamp.Count) return "ya han pasado todos los heroes del campamento";
        if (a.Actor.Value.Valor != _ordenCamp[_indiceCamp]) return Inv($"en el campamento le toca a H{_ordenCamp[_indiceCamp]}, no a {a.Actor}");
        var heroe = Heroes.FirstOrDefault(h => h.Guid == a.Actor.Value.Valor && h.Vivo);
        if (heroe is null) return Inv($"no hay heroe vivo con guid {a.Actor.Value.Valor}");
        var objetivo = a.Objetivos.Count > 0 && a.Objetivos[0].Bando == BandoActor.Heroe
            ? Heroes.FirstOrDefault(h => h.Guid == a.Objetivos[0].Valor && h.Vivo) ?? heroe
            : heroe;
        objetivo.Vida = Math.Min(30, objetivo.Vida + 5);
        tramo.Add(Inv($"campamento guid={heroe.Guid} {a.IdContenido} -> guid={objetivo.Guid}"));
        _indiceCamp++;
        return null;
    }

    private static void Matar(ActorSimulado muerto, List<ActorSimulado> bando, List<string> tramo)
    {
        tramo.Add(Inv($"muerte guid={muerto.Guid}"));
        foreach (var detras in bando.Where(a => a.Vivo && a.Rango > muerto.Rango)) detras.Rango--; // los de detras avanzan
        muerto.Rango = 0;
    }

    // -----------------------------------------------------------------------------------------------------
    // La partida: guardar, cargar y su huella
    // -----------------------------------------------------------------------------------------------------

    public byte[] Guardar() => Escribir(paraLaHuella: false);

    /// <summary>La huella de estado (esquema 1 del doble): <c>battle</c> y el SHA-256 de la partida SIN lo que no es
    /// estado de juego: el contador de cargas y el contador de guid (que en el juego va en otro fichero).</summary>
    public HuellaDeEstado Huella() => new(HuellaDeEstado.EsquemaActual, EnCombate ? Battle : 0, Huella256.Calcular(Escribir(paraLaHuella: true)));

    private byte[] Escribir(bool paraLaHuella)
    {
        var e = new EscritorBinario();
        e.U8(Version);
        e.Bool(EnCombate);
        e.U32(Battle);
        e.I32(Ronda);
        e.I32(Indice);
        e.I32(paraLaHuella ? 0 : SiguienteGuid);
        e.I32(Combates);
        e.I32(paraLaHuella ? 0 : Cargas);
        e.I32(Oro);
        foreach (var bando in new[] { Heroes, Monstruos })
        {
            e.Cuenta(bando.Count);
            foreach (var a in bando)
            {
                e.I32(a.Guid);
                e.Cadena(a.Clase);
                e.I32(a.Rango);
                e.I32(a.Vida);
            }
        }

        e.Lista(Orden, static (w, g) => w.I32(g));

        // [H4a] Estado de navegacion fuera de combate (todo entra en la huella: dos juegos sincronizados lo tienen
        // igual; EmboscadaTrasDescanso NO, es una bandera de prueba como FalloSiguiente, no viaja).
        e.Cadena(Sala);
        e.Cadena(Destino);
        e.I32(Baldosa);
        e.I32(_baldosaObjetivo);
        e.I32(Comida);
        e.I32(Antorcha);
        e.Bool(MisionTerminada);
        e.U8((byte)Evento);
        e.Bool(EnCampamento);
        e.I32(_indiceCamp);
        e.I32(Acampadas);
        e.Lista(_ordenCamp, static (w, g) => w.I32(g));
        return e.ABytes();
    }

    /// <summary>Lanza <see cref="ProtocoloException"/> si los datos no son una partida simulada.</summary>
    public static MazmorraSimulada Cargar(ReadOnlyMemory<byte> datos)
    {
        var l = new LectorBinario(datos);
        if (l.U8() != Version) throw new ProtocoloException(CodigoErrorProtocolo.VersionInvalida, "Partida simulada de otra version.");
        var m = new MazmorraSimulada { EnCombate = l.Bool(), Battle = l.U32(), Ronda = l.I32(), Indice = l.I32(), SiguienteGuid = l.I32() };
        m.Combates = l.I32();
        m.Cargas = l.I32();
        m.Oro = l.I32();
        foreach (var bando in new[] { m.Heroes, m.Monstruos })
        {
            var n = l.Cuenta(14);
            for (var i = 0; i < n; i++) bando.Add(new ActorSimulado { Guid = l.I32(), Clase = l.Cadena(), Rango = l.I32(), Vida = l.I32() });
        }

        m.Orden.AddRange(l.Lista(static x => x.I32(), 4));
        m.Sala = l.Cadena();
        m.Destino = l.Cadena();
        m.Baldosa = l.I32();
        m._baldosaObjetivo = l.I32();
        m.Comida = l.I32();
        m.Antorcha = l.I32();
        m.MisionTerminada = l.Bool();
        m.Evento = (EventoDeMazmorra)l.U8();
        m.EnCampamento = l.Bool();
        m._indiceCamp = l.I32();
        m.Acampadas = l.I32();
        m._ordenCamp.AddRange(l.Lista(static x => x.I32(), 4));
        l.ExigirFin();
        return m;
    }

    /// <summary>Para el registro y las pruebas. En combate: <c>H1:1:30 | M20:1:12</c>; fuera: zona, baldosa, oro...</summary>
    public string Describir()
    {
        var actores = string.Join(' ', HeroesVivos.Select(h => Inv($"H{h.Guid}:{h.Rango}:{h.Vida}"))) + " | " +
                      string.Join(' ', MonstruosVivos.Select(m => Inv($"M{m.Guid}:{m.Rango}:{m.Vida}")));
        if (EnCombate) return actores;
        var sitio = MisionTerminada ? "pueblo" : EnCampamento ? Inv($"campamento idx={_indiceCamp}") : Inv($"zona={Zona} baldosa={Baldosa}") + (Evento != EventoDeMazmorra.Ninguno ? Inv($" evento={Evento}") : "");
        return Inv($"{sitio} oro={Oro} comida={Comida} antorcha={Antorcha} | ") + actores;
    }

    private static string Inv(FormattableString texto) => texto.ToString(CultureInfo.InvariantCulture);
}
