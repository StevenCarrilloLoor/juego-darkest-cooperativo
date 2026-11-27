using System.Globalization;

namespace DDCoop.Demonio;

/// <summary>
/// [E3a] La maquina de estados «expedicion» del registro ordenado (maquina
/// <see cref="MaquinasDelDiario.Expediciones"/>): lo LENTO de la expedicion cooperativa, lo que TODOS tienen que ver
/// igual, tambien el que entra despues (al ponerse al dia con el registro): si hay expedicion abierta, el REPARTO de
/// heroes y el modo. Lo rapido (turnos, acciones, barreras) va por mensajes directos (grupo 0x4). Entradas:
/// <code>0x0301 REPARTO   u16 n · n x (i32 heroe · u16 jugador), por id de heroe; SUSTITUYE la tabla entera
/// 0x0302 ABIERTA   u32 sesion · u32 mision          (abre; el modo vuelve a Normal)
/// 0x0303 MODO      u8 modo · cadena causa
/// 0x0304 CERRADA   u32 sesion · cadena motivo</code>
/// Instantanea: <c>u8 version (=1) · u32 sesion · u32 mision · u8 modo · cadena causa · reparto</c>.
/// </summary>
public sealed class LibroDeExpedicion : IMaquinaDeEstados
{
    public const byte NumReparto = 0x01, NumAbierta = 0x02, NumModo = 0x03, NumCerrada = 0x04, NumLider = 0x05;
    private const byte VersionInstantanea = 2; // [H4a] 2: ademas del reparto, el token de LIDER de la mazmorra
    private SortedDictionary<int, IdJugador> _reparto = new();
    private IdJugador _lider = IdJugador.Ninguno;

    public byte IdMaquina => MaquinasDelDiario.Expediciones;

    /// <summary>La expedicion abierta, o <c>Ninguna</c>.</summary>
    public IdSesion Sesion { get; private set; } = IdSesion.Ninguna;

    public bool Abierta => !Sesion.EsNinguna;

    /// <summary>Cuantas expediciones se han abierto (la vigente es la de este numero).</summary>
    public uint Mision { get; private set; }

    public ModoDeExpedicion Modo { get; private set; }
    public string CausaDelModo { get; private set; } = "";

    /// <summary>Quien maneja cada heroe, por id de plantel. El que no esta es del Guardian.</summary>
    public IReadOnlyDictionary<UidHeroe, IdJugador> Reparto => _reparto.ToDictionary(p => new UidHeroe(p.Key), p => p.Value);

    public IdJugador? DuenoDe(UidHeroe heroe) => _reparto.TryGetValue(heroe.Valor, out var j) ? j : null;

    /// <summary>[H4a] TOKEN DE LIDER: quien lleva la mazmorra FUERA de combate. <c>Ninguno</c> = sin lider designado
    /// (cada juego navega por su cuenta, como antes de H4a; no hay navegacion coordinada). Lo fija el Guardian en el
    /// registro ordenado (entrada LIDER), igual que el reparto; se cede con la orden de consola o el mensaje TOKEN_SET.
    /// EN COMBATE manda el REPARTO por turno; FUERA de combate, el LIDER: conviven sin pisarse.</summary>
    public IdJugador Lider => _lider;

    /// <summary>Cambio algo. Se dispara DENTRO de <c>Aplicar</c>: quien escuche encola su reaccion.</summary>
    public event Action? AlCambiar;

    public static TipoEntradaDiario Tipo(byte numero) => new(MaquinasDelDiario.Expediciones, numero);

    public static byte[] DatosDeReparto(IReadOnlyDictionary<UidHeroe, IdJugador> reparto)
    {
        var e = new EscritorBinario();
        EscribirReparto(e, reparto.OrderBy(p => p.Key.Valor).Select(p => (p.Key.Valor, p.Value)).ToArray());
        return e.ABytes();
    }

    public static byte[] DatosDeAbierta(IdSesion sesion, uint mision)
    {
        var e = new EscritorBinario();
        e.Sesion(sesion);
        e.U32(mision);
        return e.ABytes();
    }

    public static byte[] DatosDeModo(ModoDeExpedicion modo, string causa)
    {
        var e = new EscritorBinario();
        e.U8((byte)modo);
        e.Cadena(causa);
        return e.ABytes();
    }

    public static byte[] DatosDeCerrada(IdSesion sesion, string motivo)
    {
        var e = new EscritorBinario();
        e.Sesion(sesion);
        e.Cadena(motivo);
        return e.ABytes();
    }

    public static byte[] DatosDeLider(IdJugador lider)
    {
        var e = new EscritorBinario();
        e.Jugador(lider);
        return e.ABytes();
    }

    private static void EscribirReparto(EscritorBinario e, IReadOnlyList<(int Heroe, IdJugador Jugador)> reparto) =>
        e.Lista(reparto, static (w, p) =>
        {
            w.I32(p.Heroe);
            w.Jugador(p.Jugador);
        });

    private static SortedDictionary<int, IdJugador> LeerReparto(LectorBinario l)
    {
        var r = new SortedDictionary<int, IdJugador>();
        foreach (var (heroe, jugador) in l.Lista(static x => (x.I32(), x.Jugador()), 6))
            if (!r.TryAdd(heroe, jugador))
                throw new ProtocoloException(CodigoErrorProtocolo.ValorFueraDeRango, $"El heroe {heroe} sale dos veces en el reparto.");
        return r;
    }

    public void Aplicar(in EntradaDiario entrada)
    {
        // Como toda maquina: se lee TODO antes de cambiar nada.
        var l = new LectorBinario(entrada.Datos);
        switch (entrada.Tipo.Numero)
        {
            case NumReparto:
                var reparto = LeerReparto(l);
                l.ExigirFin();
                _reparto = reparto;
                break;
            case NumAbierta:
                var sesion = l.Sesion();
                var mision = l.U32();
                l.ExigirFin();
                Sesion = sesion;
                Mision = mision;
                Modo = ModoDeExpedicion.Normal;
                CausaDelModo = "";
                break;
            case NumModo:
                var modo = (ModoDeExpedicion)l.U8();
                var causa = l.Cadena();
                l.ExigirFin();
                Modo = modo;
                CausaDelModo = causa;
                break;
            case NumCerrada:
                l.Sesion();
                l.Cadena();
                l.ExigirFin();
                Sesion = IdSesion.Ninguna;
                break;
            case NumLider:
                var lider = l.Jugador();
                l.ExigirFin();
                _lider = lider;
                break;
            default:
                return; // de un binario mas nuevo
        }

        AlCambiar?.Invoke();
    }

    public byte[] TomarInstantanea()
    {
        var e = new EscritorBinario();
        e.U8(VersionInstantanea);
        e.Sesion(Sesion);
        e.U32(Mision);
        e.U8((byte)Modo);
        e.Cadena(CausaDelModo);
        e.Jugador(_lider);
        EscribirReparto(e, _reparto.Select(p => (p.Key, p.Value)).ToArray());
        return e.ABytes();
    }

    public void RestaurarInstantanea(ReadOnlySpan<byte> datos)
    {
        var sesion = IdSesion.Ninguna;
        uint mision = 0;
        var modo = ModoDeExpedicion.Normal;
        var causa = "";
        var lider = IdJugador.Ninguno;
        var reparto = new SortedDictionary<int, IdJugador>();
        if (!datos.IsEmpty)
        {
            var l = new LectorBinario(datos.ToArray());
            var version = l.U8();
            if (version != VersionInstantanea)
                throw new ProtocoloException(CodigoErrorProtocolo.VersionInvalida, $"Instantanea de expedicion de version {version}; se conoce la {VersionInstantanea}.");
            sesion = l.Sesion();
            mision = l.U32();
            modo = (ModoDeExpedicion)l.U8();
            causa = l.Cadena();
            lider = l.Jugador();
            reparto = LeerReparto(l);
            l.ExigirFin();
        }

        (Sesion, Mision, Modo, CausaDelModo, _lider, _reparto) = (sesion, mision, modo, causa, lider, reparto);
        AlCambiar?.Invoke();
    }
}

/// <summary>En que esta el Guardian de la expedicion (<see cref="CoordinadorDeExpedicion.Fase"/>).</summary>
public enum FaseDeExpedicion : byte
{
    /// <summary>No hay expedicion abierta, o este demonio no es el Guardian.</summary>
    Inactiva = 0,

    /// <summary>Ronda de sincronizacion en curso (LOAD_BARRIER mandado, RESUME aun no).</summary>
    Sincronizando = 1,

    /// <summary>Esperando las barreras del punto siguiente (hay una accion aplicandose, o nadie tiene turno).</summary>
    EsperandoBarreras = 2,

    /// <summary>Turno concedido: se espera la intencion de su dueno.</summary>
    Concedido = 3,

    /// <summary>Cortacircuitos: nadie tiene turno hasta que una persona la reanude.</summary>
    Detenida = 4,
}

/// <summary>
/// [E3a] LA EXPEDICION COOPERATIVA POR DECISIONES (hito H3'; ARQUITECTURA-v2 seccion 0 y 3.3; maquina de estados,
/// mensajes y plazos: docs\DISENO-EXPEDICION.md). Un mismo objeto en cada demonio, con DOS papeles:
///
/// PARTICIPANTE (todo demonio con juego, tambien el del Guardian; UN solo camino de codigo):
///  - cada vez que su juego se para en un punto (<c>IJuego.AlLlegarAPunto</c>) manda su RAID_BARRIER al Guardian;
///  - con RAID_TURN_GRANT, si el dueno es el, activa la captura; lo capturado sale como RAID_INTENT;
///  - con RAID_COMMIT, sella el conjunto de generadores y aplica la accion (<c>SellarAzarAsync</c> +
///    <c>AplicarAccionAsync</c>); si no puede, lo dice en una barrera con <c>Aplicada</c> false;
///  - con LOAD_BARRIER deja de capturar y de aplicar hasta el RESUME; con RESUME dice donde ha quedado su juego.
///
/// GUARDIAN (solo el anfitrion): concede turnos segun el reparto, valida y ORDENA las intenciones (seq), compara las
/// barreras de todos con la de SU juego y, si difieren, lo anota con atribucion y REPARA con una ronda de
/// sincronizacion (publica la partida con <see cref="CoordinadorDePartida"/>); lleva el CORTACIRCUITOS (modo
/// degradado y parada) y las pausas de los jugadores.
///
/// Todo en el hilo del bucle. No lanza hacia fuera: lo que falla se anota y se cuenta por los eventos.
/// </summary>
public sealed class CoordinadorDeExpedicion : IManejadorDeMensajes
{
    private const string Comp = "expedic";
    private const int MaxDiferenciasEnElCable = 64;

    private static readonly TipoMensaje[] Tipos =
    [
        TipoMensaje.TurnoConcede, TipoMensaje.IncursionIntento, TipoMensaje.IncursionConfirma, TipoMensaje.IncursionBarrera,
        TipoMensaje.IncursionDesinc, TipoMensaje.IncursionRechaza, TipoMensaje.BarreraCarga, TipoMensaje.Reanudar,
        TipoMensaje.JugadorEnPausa, TipoMensaje.Pausa, TipoMensaje.MazmorraConcede, TipoMensaje.TestigoFija,
    ];

    private readonly ISesion _sesion;
    private readonly IDiario _diario;
    private readonly LibroDeExpedicion _libro;
    private readonly CoordinadorDePartida _partida;
    private readonly IBucle _bucle;
    private readonly IRegistro _registro;
    private readonly IJuego? _juego;
    private readonly Tiempos _tiempos;
    private readonly OpcionesDeExpedicion _opciones;
    private bool _detenido = true;
    private bool _cambioEncolado;
    private bool _eraAbierta;
    private string _libroContado = FirmaDelLibro(new LibroDeExpedicion());

    // --- participante (todos) ---
    private bool _sincronizando = true; // hasta el primer RESUME no se captura ni se aplica nada
    private uint _ronda;
    private int _punto = -1;
    private uint _seqAplicado;
    private ulong _ultimoNumero;
    private uint _seqCliente;
    private MsjTurnoConcede? _turnoLocal;

    /// <summary>[H4a] El ultimo RAID_LEAD_GRANT visto (null si se consumio o no hay): le toca al LIDER.</summary>
    private MsjMazmorraConcede? _liderLocal;

    /// <summary>[H4a] La expedicion esta DETENIDA (cortacircuitos): este juego tiene la entrada re-retenida hasta reanudar.</summary>
    private bool _bloqueadoPorDetener;

    /// <summary>Mi juego aviso de una pausa: hasta ese instante del reloj no se le vence el plazo de aplicar.</summary>
    private long _noVencerAntesDeMs;

    // --- Guardian ---
    private readonly HashSet<IdJugador> _participantes = new();
    private readonly HashSet<IdJugador> _altas = new();
    private readonly Dictionary<uint, Dictionary<IdJugador, MsjIncursionBarrera>> _barreras = new();
    private readonly Dictionary<IdJugador, long> _pausados = new();
    private uint _seq;
    private uint _turno;
    private uint _puntoEsperado;
    private ITemporizador? _plazo;

    /// <summary>[H4a] Plazo de turno (combate) o de LIDER (mazmorra): a los <c>AvisoDeTurno</c> AVISO, a los
    /// <c>PlazoDeTurno</c> el turno PASA AL GUARDIAN. Null = sin plazo armado.</summary>
    private ITemporizador? _plazoTurno;

    private Concedido? _concedido;
    private IdJugador _liderContado = IdJugador.Ninguno;
    private MsjIncursionBarrera? _referencia;
    private MsjIncursionConfirma? _ultimoCommit;
    private bool _enCombate;
    private int _reparaciones;
    private int _durasEnDegradado;
    private string _ultimaCausa = "";

    /// <summary>[H4a] El turno concedido: de un HEROE (combate o campamento, <c>Actor</c> no null; decide su dueno) o
    /// del LIDER de la mazmorra (<c>Actor</c> null; decide el lider). <c>Clase</c> = el punto en que se concedio.</summary>
    private sealed record Concedido(uint Turno, UidHeroe? Actor, IdJugador Dueno, ConjuntoDeAzar Azar, ClaseDePunto Clase);

    public CoordinadorDeExpedicion(ISesion sesion, IDiario diario, LibroDeExpedicion libro, CoordinadorDePartida partida, IBucle bucle,
        IRegistro registro, IJuego? juego, Tiempos tiempos, OpcionesDeExpedicion opciones)
    {
        _sesion = sesion;
        _diario = diario;
        _libro = libro;
        _partida = partida;
        _bucle = bucle;
        _registro = registro;
        _juego = juego;
        _tiempos = tiempos;
        _opciones = opciones;
        _libro.AlCambiar += EncolarCambioDeLibro; // dentro de Aplicar no se hace nada: se reacciona en la vuelta siguiente
        _partida.AlConfirmar += AlConfirmarPerfil;
    }

    public IReadOnlyCollection<TipoMensaje> TiposAtendidos => Tipos;

    public LibroDeExpedicion Libro => _libro;
    public bool Abierta => _libro.Abierta;

    /// <summary>En que esta el Guardian (en un seguidor, siempre <c>Inactiva</c>).</summary>
    public FaseDeExpedicion Fase { get; private set; }

    /// <summary>Guardian: el ultimo seq ordenado.</summary>
    public uint Seq => _seq;

    /// <summary>Participante: el ultimo commit que este demonio ha mandado aplicar a su juego.</summary>
    public uint SeqAplicado => _seqAplicado;

    public uint Ronda => _ronda;

    /// <summary>Participante: entre un LOAD_BARRIER (o el arranque) y su RESUME.</summary>
    public bool Sincronizando => _sincronizando;

    /// <summary>El ultimo RAID_TURN_GRANT visto (null si se consumio o no hay).</summary>
    public MsjTurnoConcede? TurnoVigente => _turnoLocal;

    /// <summary>[H4a] El ultimo RAID_LEAD_GRANT visto (null si se consumio o no hay): le toca al LIDER.</summary>
    public MsjMazmorraConcede? LiderVigente => _liderLocal;

    /// <summary>[H4a] El token de lider de la mazmorra (<c>Ninguno</c> = sin lider designado).</summary>
    public IdJugador Lider => _libro.Lider;

    /// <summary>Guardian: los seguidores sincronizados en la ronda vigente (el Guardian no se cuenta).</summary>
    public IReadOnlyCollection<IdJugador> Participantes => _participantes;

    /// <summary>Guardian: reparaciones de esta mision.</summary>
    public int Reparaciones => _reparaciones;

    // --- Lo que pasa, para quien lo cuente (la consola, la App, las pruebas). Todo en el bucle. ---

    /// <summary>Cambio el registro: reparto, expedicion abierta o cerrada, modo.</summary>
    public event Action<LibroDeExpedicion>? AlCambiarElLibro;

    /// <summary>Empieza una ronda de sincronizacion (LOAD_BARRIER).</summary>
    public event Action<MsjBarreraCarga>? AlSincronizar;

    /// <summary>Este demonio reanuda (RESUME): ronda y seq.</summary>
    public event Action<uint, uint>? AlReanudar;

    public event Action<MsjTurnoConcede>? AlConcederTurno;

    /// <summary>[H4a] Le toca al LIDER de la mazmorra (RAID_LEAD_GRANT).</summary>
    public event Action<MsjMazmorraConcede>? AlConcederLider;

    /// <summary>[H4a] Cambio el token de lider en el registro ordenado (quien lleva la mazmorra).</summary>
    public event Action<IdJugador>? AlCambiarLider;

    /// <summary>[H4a] Guardian: un turno (o el token de lider) va lento: (dueno, turno, <c>vencido</c>). <c>vencido</c>
    /// false = AVISO (a los AvisoDeTurno s); true = VENCIDO (paso al Guardian a los PlazoDeTurno s).</summary>
    public event Action<IdJugador, uint, bool>? AlAvisarTurno;

    /// <summary>Este demonio ha mandado una intencion.</summary>
    public event Action<MsjIncursionIntento>? AlProponer;

    /// <summary>Al dueno: su intencion no vale (motivo y detalle).</summary>
    public event Action<MsjIncursionRechaza>? AlRechazar;

    /// <summary>Ha llegado una accion ordenada (antes de aplicarla).</summary>
    public event Action<MsjIncursionConfirma>? AlOrdenar;

    /// <summary>Este demonio ha terminado de mandar aplicar una accion: (commit, aplicada, detalle).</summary>
    public event Action<MsjIncursionConfirma, bool, string>? AlAplicar;

    /// <summary>Este demonio ha mandado su barrera.</summary>
    public event Action<MsjIncursionBarrera>? AlMandarBarrera;

    /// <summary>Guardian: las barreras de un punto coinciden (la del Guardian y cuantos jugadores).</summary>
    public event Action<MsjIncursionBarrera, int>? AlCoincidir;

    /// <summary>Hay diferencias (en el Guardian al decidir; en los demas al llegar RAID_DESYNC).</summary>
    public event Action<MsjIncursionDesinc>? AlDiferir;

    public event Action<MsjJugadorEnPausa>? AlPausar;

    /// <summary>Guardian: el combate ha terminado en todos los juegos (seq).</summary>
    public event Action<uint>? AlAcabarCombate;

    /// <summary>La expedicion se ha detenido (cortacircuitos o una sincronizacion imposible): el porque.</summary>
    public event Action<string>? AlDetener;

    private IdJugador Yo => _sesion.Yo;
    private bool SoyGuardian => _sesion.SoyGuardian;
    private bool HayJuego => _juego is { Estado.Conectado: true };
    private IdSesion Sesion => _libro.Sesion;

    internal void Iniciar()
    {
        _detenido = false;
        _sesion.Presencia.AlCambiar += AlCambiarPresencia;
        if (_juego is null) return;
        _juego.AlLlegarAPunto += AlLlegarAPunto;
        _juego.AlCapturarAccion += AlCapturar;
        _juego.AlCambiarPausa += AlCambiarPausa;
    }

    internal void Detener()
    {
        _detenido = true;
        _plazo?.Cancelar();
        _plazo = null;
        CancelarPlazoDeTurno();
        _sesion.Presencia.AlCambiar -= AlCambiarPresencia;
        if (_juego is null) return;
        _juego.AlLlegarAPunto -= AlLlegarAPunto;
        _juego.AlCapturarAccion -= AlCapturar;
        _juego.AlCambiarPausa -= AlCambiarPausa;
        if (Abierta) FijarCaptura(CapturaDeTurno.Libre); // al apagar no se deja al jugador sin poder jugar
    }

    // -----------------------------------------------------------------------------------------------------
    // El registro ordenado: reparto, abrir, cerrar, modo
    // -----------------------------------------------------------------------------------------------------

    /// <summary>SOLO EL GUARDIAN. Fija el reparto entero (quien no salga es del Guardian).</summary>
    public (bool Ok, string Detalle) FijarReparto(IReadOnlyDictionary<UidHeroe, IdJugador> reparto)
    {
        _bucle.ExigirBucle();
        if (!SoyGuardian) return (false, "Solo el Guardian fija el reparto.");
        _diario.Proponer(LibroDeExpedicion.Tipo(LibroDeExpedicion.NumReparto), LibroDeExpedicion.DatosDeReparto(reparto));
        _registro.Info(Comp, "REPARTO", RepartoDeHeroes.Describir(reparto));
        if (Fase == FaseDeExpedicion.Concedido && _concedido is { Actor: { } actor } c && DuenoEfectivo(actor) != c.Dueno) ConcederHeroe(actor, c.Azar, c.Clase);
        return (true, "");
    }

    /// <summary>SOLO EL GUARDIAN. [H4a] Fija el token de LIDER de la mazmorra (<c>Ninguno</c> = sin lider). Si ahora
    /// mismo le toca decidir al lider y el lider efectivo cambia, se vuelve a conceder al nuevo.</summary>
    public (bool Ok, string Detalle) FijarLider(IdJugador lider)
    {
        _bucle.ExigirBucle();
        if (!SoyGuardian) return (false, "Solo el Guardian fija el lider de la mazmorra.");
        if (!lider.EsNinguno && lider != Yo && !_participantes.Contains(lider))
            return (false, $"{lider} no esta en la expedicion: no puede llevar la mazmorra.");
        _diario.Proponer(LibroDeExpedicion.Tipo(LibroDeExpedicion.NumLider), LibroDeExpedicion.DatosDeLider(lider));
        _registro.Info(Comp, "LIDER", lider.EsNinguno ? "sin lider: cada juego navega por su cuenta" : $"{lider} lleva la mazmorra.");

        // Si ahora mismo decide el lider y cambia, se vuelve a conceder al nuevo. Y si el grupo esta en REPOSO sin
        // conceder (no habia lider y ahora si), empieza la navegacion desde ese punto.
        if (Fase == FaseDeExpedicion.Concedido && _concedido is { Actor: null } c && LiderEfectivo() != c.Dueno)
            ConcederLider(c.Azar, c.Clase);
        else if (Fase == FaseDeExpedicion.EsperandoBarreras && _plazo is null && !LiderEfectivo().EsNinguno
                 && _referencia is { } r && EsClaseDeLider(r.Clase))
            ConcederLider(r.Posterior, r.Clase);
        return (true, "");
    }

    /// <summary>Guardian: alguien pide CEDER el testigo de lider (TOKEN_SET). Solo lo admite del lider actual (que
    /// cede a otro) o del propio Guardian. Lo que vale es lo que el Guardian anota en el registro (como el reparto).</summary>
    private void RecibirTestigo(IdJugador origen, MsjTestigoFija testigo)
    {
        if (!SoyGuardian || !Abierta || testigo.Sesion != Sesion) return;
        if (origen != LiderEfectivo() && origen != Yo)
        {
            _registro.Aviso(Comp, "TESTIGO_NO_ADMITIDO", $"{origen} quiso ceder el testigo a {testigo.Jugador} sin ser el lider ({LiderEfectivo()}).");
            return;
        }

        FijarLider(testigo.Jugador);
    }

    /// <summary>[H4a] El lider del reparto si esta dentro de la expedicion; si no (caido), el Guardian. <c>Ninguno</c>
    /// = no hay lider designado (no se concede navegacion: cada juego navega por su cuenta, legado de E3a).</summary>
    private IdJugador LiderEfectivo()
    {
        var l = _libro.Lider;
        if (l.EsNinguno) return IdJugador.Ninguno;
        return l == Yo || _participantes.Contains(l) ? l : Yo;
    }

    /// <summary>SOLO EL GUARDIAN, con juego. Abre la expedicion: lo anota y hace la primera ronda de sincronizacion.</summary>
    public async Task<(bool Ok, string Detalle)> AbrirAsync()
    {
        _bucle.ExigirBucle();
        if (!SoyGuardian) return (false, "Solo el Guardian abre la expedicion.");
        if (Abierta) return (false, "Ya hay una expedicion abierta.");
        if (!HayJuego) return (false, "El Guardian necesita su juego para llevar la expedicion: es la referencia.");
        (_seq, _turno, _reparaciones, _durasEnDegradado, _ultimaCausa, _enCombate) = (0, 0, 0, 0, "", false);
        _participantes.Clear();
        _altas.Clear();
        _pausados.Clear();
        CancelarPlazoDeTurno();
        _concedido = null;
        _referencia = null;
        _ultimoCommit = null;
        _partida.AdmisionAjena = true;
        _diario.Proponer(LibroDeExpedicion.Tipo(LibroDeExpedicion.NumAbierta), LibroDeExpedicion.DatosDeAbierta(IdSesion.Primera, _libro.Mision + 1));
        _registro.Info(Comp, "EXPEDICION_ABIERTA", $"Mision {_libro.Mision}, reparto {RepartoDeHeroes.Describir(_libro.Reparto)}; recargan {_opciones.QuienRecarga}; limite de reparaciones {_opciones.MaxReparacionesPorMision}.");
        return await SincronizarAsync(MotivoDeSincronizacion.Apertura, [], "apertura de la expedicion");
    }

    /// <summary>SOLO EL GUARDIAN. Cierra la expedicion: todos vuelven a jugar con normalidad.</summary>
    public (bool Ok, string Detalle) Cerrar(string motivo)
    {
        _bucle.ExigirBucle();
        if (!SoyGuardian) return (false, "Solo el Guardian cierra la expedicion.");
        if (!Abierta) return (false, "No hay expedicion abierta.");
        _plazo?.Cancelar();
        _plazo = null;
        CancelarPlazoDeTurno();
        Fase = FaseDeExpedicion.Inactiva;
        _concedido = null;
        _barreras.Clear();
        if (_bloqueadoPorDetener)
        {
            _bloqueadoPorDetener = false;
            BloquearEntrada(false, "expedicion cerrada");
        }

        _diario.Proponer(LibroDeExpedicion.Tipo(LibroDeExpedicion.NumCerrada), LibroDeExpedicion.DatosDeCerrada(Sesion, motivo));
        _partida.AdmisionAjena = false;
        _registro.Info(Comp, "EXPEDICION_CERRADA", motivo);
        return (true, "");
    }

    /// <summary>SOLO EL GUARDIAN. Tras una parada: vuelve a intentarlo (en modo degradado) con una ronda nueva.</summary>
    public async Task<(bool Ok, string Detalle)> ReanudarAsync()
    {
        _bucle.ExigirBucle();
        if (!SoyGuardian || !Abierta) return (false, "No hay expedicion que reanudar en este demonio.");
        if (Fase != FaseDeExpedicion.Detenida) return (false, "La expedicion no esta detenida.");
        _durasEnDegradado = 0;
        CambiarModo(ModoDeExpedicion.Degradado, "reanudada a mano tras una parada");
        return await SincronizarAsync(MotivoDeSincronizacion.Manual, [], "reanudada a mano");
    }

    private void CambiarModo(ModoDeExpedicion modo, string causa)
    {
        if (_libro.Modo == modo) return;
        _diario.Proponer(LibroDeExpedicion.Tipo(LibroDeExpedicion.NumModo), LibroDeExpedicion.DatosDeModo(modo, Recortar(causa)));
        _registro.Aviso(Comp, modo == ModoDeExpedicion.Degradado ? "MODO_DEGRADADO" : modo == ModoDeExpedicion.Detenida ? "EXPEDICION_DETENIDA" : "MODO_NORMAL", causa);
    }

    private void EncolarCambioDeLibro()
    {
        if (_cambioEncolado) return;
        _cambioEncolado = true;
        _bucle.Encolar(() =>
        {
            _cambioEncolado = false;
            if (_detenido) return;
            var abierta = Abierta;
            _partida.AdmisionAjena = abierta && SoyGuardian;
            if (abierta != _eraAbierta)
            {
                _eraAbierta = abierta;
                if (abierta)
                {
                    // Hasta el primer RESUME nadie confirma nada en su juego (los contadores los pone el RESUME).
                    if (_sincronizando) FijarCaptura(CapturaDeTurno.Retenida("Expedicion abierta: sincronizando"));
                }
                else
                {
                    (_sincronizando, _punto, _seqAplicado, _ultimoNumero, _turnoLocal) = (true, -1, 0, 0, null);
                    _partida.CancelarExencion();
                    if (!SoyGuardian) Fase = FaseDeExpedicion.Inactiva;
                    FijarCaptura(CapturaDeTurno.Libre);
                }
            }

            // [H4a] El token de lider cambia aparte (no va en la firma del libro: no retoca la linea EXPEDICION).
            if (_libro.Lider != _liderContado)
            {
                _liderContado = _libro.Lider;
                AlCambiarLider?.Invoke(_libro.Lider);
            }

            // Solo se cuenta si cambia algo que se ve (al recuperar el registro vacio no hay nada que contar).
            var firma = FirmaDelLibro(_libro);
            if (firma == _libroContado) return;
            _libroContado = firma;
            AlCambiarElLibro?.Invoke(_libro);
        });
    }

    private static string FirmaDelLibro(LibroDeExpedicion l) =>
        $"{l.Sesion}/{l.Mision}/{l.Modo}/{l.CausaDelModo}/{RepartoDeHeroes.Describir(l.Reparto)}";

    // -----------------------------------------------------------------------------------------------------
    // Altas y bajas (las cuenta la sesion, a traves de la composicion)
    // -----------------------------------------------------------------------------------------------------

    internal void AlAdmitir(IdJugador jugador)
    {
        if (_detenido) return;
        if (!SoyGuardian)
        {
            // Me han (re)admitido: lo que tenia a medias con el enlace anterior ya no vale. Espero el RESUME.
            if (jugador == Yo && Abierta) PerderElPaso("Recien admitido: esperando la sincronizacion");
            return;
        }

        // En el Guardian el alta en curso no se decide aqui: aun no se sabe si el que llega trae juego. Lo dira su
        // PRESENCE (AlCambiarPresencia).
    }

    /// <summary>Guardian: un seguidor conectado, CON juego y que no esta dentro de la expedicion (acaba de llegar o
    /// de volver) = ALTA EN CURSO = una ronda de sincronizacion en cuanto se pueda. Un demonio sin juego no participa.</summary>
    private void AlCambiarPresencia(FichaPresencia ficha)
    {
        if (_detenido || !SoyGuardian || !Abierta || ficha.Jugador == Yo) return;
        if (Fase is FaseDeExpedicion.Inactiva or FaseDeExpedicion.Sincronizando or FaseDeExpedicion.Detenida) return;
        if (!ConJuego(ficha, estricto: true) || _participantes.Contains(ficha.Jugador)) return;
        if (_altas.Add(ficha.Jugador))
            _registro.Info(Comp, "ALTA_EN_CURSO", $"{ficha.Jugador} entra con la expedicion en marcha: se le sincroniza en cuanto se pueda.");
        IntentarAltas();
    }

    /// <summary>¿Ese jugador esta conectado y lleva juego? Lo dice su presencia. <paramref name="estricto"/>: tampoco
    /// vale «Desconocido» (recien admitido, antes de su primer PRESENCE, aun no se sabe).</summary>
    private static bool ConJuego(FichaPresencia? ficha, bool estricto) =>
        ficha is { Conectado: true } && ficha.Estado is not (EstadoJugador.SinJuego or EstadoJugador.Caido)
        && (!estricto || ficha.Estado != EstadoJugador.Desconocido);

    internal void AlPerder(IdJugador jugador)
    {
        if (_detenido || !Abierta) return;
        if (!SoyGuardian)
        {
            if (jugador == _sesion.Guardian || _sesion.Estado != EstadoSesion.Seguidor) PerderElPaso("Sin enlace con el Guardian");
            return;
        }

        _altas.Remove(jugador);
        _pausados.Remove(jugador);
        if (!_participantes.Remove(jugador)) return;
        _registro.Aviso(Comp, "JUGADOR_FUERA", $"{jugador} ha caido: sus heroes (y la mazmorra, si la llevaba) los lleva el Guardian hasta que vuelva.");
        if (Fase == FaseDeExpedicion.Concedido && _concedido is { } c && c.Dueno == jugador)
        {
            // Su turno (o el token de lider) pasa al Guardian (DuenoEfectivo / LiderEfectivo ya no lo cuentan).
            if (c.Actor is { } actor) ConcederHeroe(actor, c.Azar, c.Clase);
            else ConcederLider(c.Azar, c.Clase);
        }
        else if (Fase == FaseDeExpedicion.EsperandoBarreras) Evaluar(false);
    }

    /// <summary>Participante: este demonio deja de capturar y de aplicar hasta el proximo RESUME.</summary>
    private void PerderElPaso(string motivo)
    {
        _sincronizando = true;
        _turnoLocal = null;
        FijarCaptura(CapturaDeTurno.Retenida(motivo));
    }

    /// <summary>Guardian: un seguidor que NO era participante dice que ya tiene el perfil vigente (reintento de una
    /// instalacion fallida, o recien llegado): le hace falta una ronda para entrar en la expedicion.</summary>
    private void AlConfirmarPerfil(IdJugador jugador, uint version, IdBlob blob, bool ok, string detalle)
    {
        if (_detenido || !SoyGuardian || !Abierta || !ok || Fase == FaseDeExpedicion.Sincronizando) return;
        if (_participantes.Contains(jugador) || !ConJuego(_sesion.Presencia.De(jugador), estricto: true)) return;
        if (_altas.Add(jugador)) _registro.Info(Comp, "ALTA_EN_CURSO", $"{jugador} ya tiene la partida y no esta en la expedicion: se le sincroniza.");
        IntentarAltas();
    }

    private bool HayAltas() => _altas.Any(j => _sesion.Presencia.De(j) is { Conectado: true });

    /// <summary>Si se puede AHORA (no hay una accion aplicandose), ronda de sincronizacion para los que llegan.</summary>
    private void IntentarAltas()
    {
        if (!HayAltas()) return;
        var libre = Fase == FaseDeExpedicion.Concedido || (Fase == FaseDeExpedicion.EsperandoBarreras && _plazo is null);
        if (!libre) return; // se mira otra vez al comparar las barreras del punto en curso
        _ = SincronizarAsync(MotivoDeSincronizacion.Alta, [], "alta de " + string.Join(", ", _altas.OrderBy(j => j)));
    }

    // -----------------------------------------------------------------------------------------------------
    // PARTICIPANTE: puntos, capturas, acciones ordenadas, rondas
    // -----------------------------------------------------------------------------------------------------

    /// <summary>El juego se ha parado en un punto: se manda la barrera.</summary>
    private void AlLlegarAPunto(PuntoDeExpedicion p)
    {
        if (_detenido || !Abierta || _sincronizando || p.Numero <= _ultimoNumero) return;
        _ultimoNumero = p.Numero;
        _punto++;
        var barrera = new MsjIncursionBarrera(_seqAplicado, Sesion, _ronda, (uint)_punto, true, p.Clase, p.Actor, p.Azar, p.Resumen.Esquema,
            p.Resumen.Huella, (uint)p.Resumen.Lineas.Count, p.Resumen.ParaElCable(), p.Estado, Recortar(p.Descripcion));
        MandarBarrera(barrera);
    }

    /// <summary>No se pudo aplicar la accion <paramref name="seq"/>: se dice en la barrera del punto que tocaba.</summary>
    private void MandarFallo(uint seq, string detalle)
    {
        _punto++;
        _registro.Aviso(Comp, "ACCION_NO_APLICADA", $"Accion {seq}: {detalle}");
        MandarBarrera(new MsjIncursionBarrera(seq, Sesion, _ronda, (uint)_punto, false, ClaseDePunto.Desconocido, null, ConjuntoDeAzar.Vacio,
            ResumenDeTramo.EsquemaActual, ResumenDeTramo.Vacio.Huella, 0, [], HuellaDeEstado.Ninguna, Recortar(detalle)));
    }

    private void MandarBarrera(MsjIncursionBarrera barrera)
    {
        _registro.Traza(Comp, "BARRERA_MANDADA", $"Ronda {barrera.Ronda}, punto {barrera.Punto}, seq {barrera.Seq}: {Describir(barrera)}");
        AlMandarBarrera?.Invoke(barrera);
        if (!_sesion.EnviarAlGuardian(barrera)) _registro.Aviso(Comp, "BARRERA_SIN_ENLACE", $"Punto {barrera.Punto}: no hay enlace con el Guardian.");
    }

    /// <summary>El jugador local ha decidido: sale como intencion (no se ejecuta nada).</summary>
    private void AlCapturar(AccionCapturada captura)
    {
        if (_detenido || !Abierta || _sincronizando) return;
        // Vale tanto el turno de un heroe (combate / campamento) como el del LIDER (navegacion).
        var (dueno, turno) = _turnoLocal is { } th ? (th.Dueno, th.Turno)
            : _liderLocal is { } lh ? (lh.Lider, lh.Turno)
            : (IdJugador.Ninguno, 0u);
        if (dueno != Yo) return;
        if (captura.Turno != 0 && captura.Turno != turno) return; // de un turno que ya paso
        ProponerIntento(captura.Accion);
    }

    /// <summary>
    /// Manda al Guardian una intencion para el turno vigente SIN pasar por la captura del juego (la consola, la App,
    /// las pruebas). No comprueba que sea mi turno ni mi heroe: eso lo valida el Guardian, que contesta con
    /// RAID_COMMIT a todos o con RAID_REJECT a mi.
    /// </summary>
    public (bool Ok, string Detalle) ProponerIntento(AccionIncursion accion)
    {
        _bucle.ExigirBucle();
        if (!Abierta) return (false, "No hay expedicion abierta.");
        var intento = new MsjIncursionIntento(Sesion, ++_seqCliente, _turnoLocal?.Turno ?? _liderLocal?.Turno ?? 0, accion);
        _registro.Info(Comp, "INTENTO", $"Turno {intento.Turno}: {accion.Describir()}");
        AlProponer?.Invoke(intento);
        return _sesion.EnviarAlGuardian(intento) ? (true, "") : (false, "No hay enlace con el Guardian.");
    }

    private void ProcesarTurno(MsjTurnoConcede turno)
    {
        if (!Abierta || turno.Sesion != Sesion) return;
        _turnoLocal = turno;
        _liderLocal = null;
        AlConcederTurno?.Invoke(turno);
        if (_sincronizando) return; // aun no participo: solo me entero
        FijarCaptura(turno.Dueno == Yo
            ? new CapturaDeTurno(ModoDeCaptura.Captura, turno.Actor, turno.Turno, $"Turno de {turno.Actor}")
            : CapturaDeTurno.Retenida($"Turno de {turno.Actor}: decide {turno.Dueno}"));
    }

    /// <summary>[H4a] RAID_LEAD_GRANT: le toca al LIDER. Si el lider soy yo, mi juego captura la INTENCION DE
    /// NAVEGACION (captura con actor null); si no, se retiene. El mismo camino que <see cref="ProcesarTurno"/>.</summary>
    private void ProcesarMazmorraConcede(MsjMazmorraConcede concede)
    {
        if (!Abierta || concede.Sesion != Sesion) return;
        _liderLocal = concede;
        _turnoLocal = null;
        AlConcederLider?.Invoke(concede);
        if (_sincronizando) return;
        FijarCaptura(concede.Lider == Yo
            ? new CapturaDeTurno(ModoDeCaptura.Captura, null, concede.Turno, $"Lider: tu decides ({concede.Punto})")
            : CapturaDeTurno.Retenida($"Lider: decide {concede.Lider} ({concede.Punto})"));
    }

    private void ProcesarRechazo(MsjIncursionRechaza rechazo)
    {
        if (!Abierta || rechazo.Sesion != Sesion) return;
        _registro.Aviso(Comp, "INTENTO_RECHAZADO", $"Turno {rechazo.Turno}: {rechazo.Motivo}. {rechazo.Detalle}");
        AlRechazar?.Invoke(rechazo);
        // Si el turno (de heroe o de lider) sigue siendo mio, se puede volver a decidir.
        if (_sincronizando) return;
        if (_turnoLocal is { } turno && turno.Dueno == Yo && turno.Turno == rechazo.Turno)
            FijarCaptura(new CapturaDeTurno(ModoDeCaptura.Captura, turno.Actor, turno.Turno, $"Turno de {turno.Actor}"));
        else if (_liderLocal is { } lider && lider.Lider == Yo && lider.Turno == rechazo.Turno)
            FijarCaptura(new CapturaDeTurno(ModoDeCaptura.Captura, null, lider.Turno, $"Lider: tu decides ({lider.Punto})"));
    }

    /// <summary>UNA accion ordenada: sellar y aplicar. El mismo camino para la propia, la ajena y la del Guardian.</summary>
    private async Task ProcesarCommitAsync(MsjIncursionConfirma commit)
    {
        if (_detenido || !Abierta || commit.Sesion != Sesion || _sincronizando || !HayJuego) return;
        if (commit.Seq <= _seqAplicado) return; // repetida
        AlOrdenar?.Invoke(commit);
        _turnoLocal = null;
        _liderLocal = null;
        if (commit.Seq != _seqAplicado + 1)
        {
            MandarFallo(commit.Seq, $"falta la accion {_seqAplicado + 1}: ha llegado la {commit.Seq} y aqui se aplico hasta la {_seqAplicado}");
            return;
        }

        _seqAplicado = commit.Seq; // antes de aplicar: el punto siguiente ya es «tras esta accion»
        var ronda = _ronda;
        string? fallo = null;
        try
        {
            await ConPlazo(async c =>
            {
                await _juego!.SellarAzarAsync(commit.Previa, c);
                return true;
            }, "sellar el azar");
            var resultado = await ConPlazo(c => _juego!.AplicarAccionAsync(commit.Accion, c), "aplicar la accion");
            if (!resultado.Aplicada) fallo = resultado.Detalle.Length > 0 ? resultado.Detalle : "el juego no confirmo la accion";
        }
        catch (JuegoException ex)
        {
            fallo = $"({ex.Codigo}) {ex.Message}";
        }
        catch (NotSupportedException ex)
        {
            fallo = ex.Message;
        }

        if (fallo is null) _registro.Info(Comp, "ACCION_APLICADA", $"Accion {commit.Seq} de {commit.Origen}: {commit.Accion.Describir()}, sellado {commit.Previa}.");
        AlAplicar?.Invoke(commit, fallo is null, fallo ?? "");
        if (fallo is not null && !_detenido && Abierta && !_sincronizando && ronda == _ronda) MandarFallo(commit.Seq, fallo);
    }

    private void ProcesarBarreraDeCarga(MsjBarreraCarga barrera)
    {
        if (!Abierta || barrera.Sesion != Sesion) return;
        _sincronizando = true;
        _ronda = barrera.Ronda;
        _turnoLocal = null;
        if (!SoyGuardian)
        {
            if (barrera.Recargan.Contains(Yo)) _partida.CancelarExencion();
            else _partida.DarPorInstaladaLaSiguiente(); // este juego no difiere: la partida nueva se da por buena
        }

        FijarCaptura(CapturaDeTurno.Retenida($"Sincronizando ({barrera.Motivo})"));
        _registro.Info(Comp, "SINCRONIZANDO", $"Ronda {barrera.Ronda} por {barrera.Motivo} en el seq {barrera.Seq}; recargan {Lista(barrera.Recargan)}. {barrera.Detalle}");
        AlSincronizar?.Invoke(barrera);
    }

    private void ProcesarReanudar(MsjReanudar reanudar)
    {
        if (!Abierta || reanudar.Sesion != Sesion) return;
        (_ronda, _seqAplicado, _punto, _ultimoNumero, _sincronizando, _turnoLocal) = (reanudar.RondaDeTick(), reanudar.SeqDeTick(), -1, 0, false, null);
        _liderLocal = null;
        if (_bloqueadoPorDetener)
        {
            // RESUME tras una parada reanudada a mano: se libera la entrada que se retuvo al detener.
            _bloqueadoPorDetener = false;
            BloquearEntrada(false, "expedicion reanudada");
        }

        _partida.CancelarExencion();
        _registro.Info(Comp, "REANUDADA", $"Ronda {_ronda}: se reanuda en el seq {_seqAplicado}.");
        AlReanudar?.Invoke(_ronda, _seqAplicado);
        _ = AlinearAsync(_ronda);
    }

    /// <summary>Tras el RESUME: donde ha quedado mi juego (si esta en transito, lo dira el al llegar).</summary>
    private async Task AlinearAsync(uint ronda)
    {
        if (!HayJuego) return;
        try
        {
            var punto = await _juego!.ConsultarPuntoAsync();
            if (punto is null || ronda != _ronda) return;

            // Donde ESTA un juego nunca es «fin de combate» (eso es el final de un tramo): acabado el combate, esta en
            // reposo. Quien no recargo lo diria con la clase de su ultimo anuncio y no casaria con quien si recargo.
            AlLlegarAPunto(punto.Clase == ClaseDePunto.FinDeCombate ? punto with { Clase = ClaseDePunto.Reposo } : punto);
        }
        catch (JuegoException ex)
        {
            _registro.Aviso(Comp, "PUNTO_SIN_CONSULTAR", $"({ex.Codigo}) {ex.Message}");
        }
        catch (NotSupportedException ex)
        {
            _registro.Aviso(Comp, "PUNTO_SIN_CONSULTAR", ex.Message);
        }
    }

    private void AlCambiarPausa(PausaDeJuego pausa)
    {
        if (_detenido || !Abierta) return;
        var plazo = pausa.Plazo > TimeSpan.Zero && pausa.Plazo < _tiempos.PlazoMaximoDePausa ? pausa.Plazo : _tiempos.PlazoMaximoDePausa;

        // Mientras dure la pausa (y, al acabar, un plazo de aplicacion entero) no se da por fallida la accion en curso.
        _noVencerAntesDeMs = _bucle.Reloj.AhoraMs + (long)(pausa.EnPausa ? plazo : _tiempos.PlazoDeAplicacion).TotalMilliseconds;
        _sesion.EnviarAlGuardian(new MsjJugadorEnPausa(Yo, Sesion, pausa.EnPausa, pausa.Motivo, (uint)plazo.TotalMilliseconds, Recortar(pausa.Detalle)));
    }

    private void FijarCaptura(CapturaDeTurno captura)
    {
        if (!HayJuego) return;
        _ = Hacer();

        async Task Hacer()
        {
            try
            {
                await _juego!.FijarCapturaAsync(captura);
            }
            catch (Exception ex) when (ex is JuegoException or NotSupportedException)
            {
                _registro.Aviso(Comp, "CAPTURA_SIN_FIJAR", $"{captura.Modo}: {ex.Message}");
            }
        }
    }

    // -----------------------------------------------------------------------------------------------------
    // Mensajes
    // -----------------------------------------------------------------------------------------------------

    public void Atender(IdJugador origen, IMensaje mensaje)
    {
        if (_detenido) return;
        var delGuardian = origen == _sesion.Guardian;
        switch (mensaje)
        {
            case MsjIncursionBarrera barrera:
                RecibirBarrera(origen, barrera);
                break;
            case MsjIncursionIntento intento:
                RecibirIntento(origen, intento);
                break;
            case MsjJugadorEnPausa pausa:
                RecibirPausa(origen, pausa);
                break;
            case MsjTestigoFija testigo: // [H4a] TOKEN_SET: ceder el testigo de lider (solo lo decide el Guardian)
                RecibirTestigo(origen, testigo);
                break;

            // Lo que solo dice el Guardian (en el propio Guardian estos se procesan en directo, no por aqui).
            case MsjTurnoConcede turno when delGuardian && !SoyGuardian:
                ProcesarTurno(turno);
                break;
            case MsjMazmorraConcede concede when delGuardian && !SoyGuardian: // [H4a] le toca al lider
                ProcesarMazmorraConcede(concede);
                break;
            case MsjIncursionConfirma commit when delGuardian && !SoyGuardian:
                _ = ProcesarCommitAsync(commit);
                break;
            case MsjBarreraCarga carga when delGuardian && !SoyGuardian:
                ProcesarBarreraDeCarga(carga);
                break;
            case MsjReanudar reanudar when delGuardian && !SoyGuardian:
                ProcesarReanudar(reanudar);
                break;
            case MsjIncursionRechaza rechazo when delGuardian:
                ProcesarRechazo(rechazo);
                break;
            case MsjIncursionDesinc desinc when delGuardian && !SoyGuardian:
                if (Abierta && desinc.Sesion == Sesion) AlDiferir?.Invoke(desinc);
                break;
            case MsjPausa pausa when delGuardian && !SoyGuardian:
                // PAUSE de la expedicion: el Guardian la ha detenido (cortacircuitos). [H4a] se RE-RETIENE la entrada
                // (defecto LEVE de V3): nadie juega hasta que el Guardian reanude.
                if (Abierta && pausa.Sesion == Sesion && pausa.Motivo == MotivoPausa.Desincronizacion)
                {
                    _bloqueadoPorDetener = true;
                    BloquearEntrada(true, "Expedicion detenida: " + pausa.Detalle);
                    AlDetener?.Invoke(pausa.Detalle);
                }

                break;
            default:
                _registro.Traza(Comp, "MENSAJE_FUERA_DE_SITIO", $"{mensaje.Info.Nombre} de {origen}: no viene del Guardian o no toca.");
                break;
        }
    }

    // -----------------------------------------------------------------------------------------------------
    // GUARDIAN: sincronizar
    // -----------------------------------------------------------------------------------------------------

    private IdJugador[] SeguidoresConectados() =>
        _sesion.Presencia.Tabla.Where(f => f.Conectado && f.Jugador != Yo).Select(f => f.Jugador).OrderBy(j => j).ToArray();

    /// <summary>
    /// UNA RONDA DE SINCRONIZACION (el trasplante como primitivo: apertura, alta en curso, reparacion, y en modo
    /// degradado el principio y el fin de cada combate): LOAD_BARRIER -> el juego del Guardian en un punto de
    /// reparacion y su partida publicada con version nueva -> los que tocan la instalan -> RESUME en el MISMO seq ->
    /// cada juego dice donde ha quedado (barrera de alineacion, punto 0).
    /// </summary>
    private async Task<(bool Ok, string Detalle)> SincronizarAsync(MotivoDeSincronizacion motivo, IReadOnlyCollection<IdJugador> difieren, string detalle)
    {
        Fase = FaseDeExpedicion.Sincronizando;
        _plazo?.Cancelar();
        _plazo = null;
        CancelarPlazoDeTurno();
        _concedido = null;
        _barreras.Clear();
        var ronda = _ronda + 1;
        var conectados = SeguidoresConectados();

        // Quien instala la partida que se va a publicar.
        IEnumerable<IdJugador> recargan;
        if (_opciones.QuienRecarga == PoliticaDeReparacion.Todos) recargan = conectados.Append(Yo);
        else
        {
            var tocan = motivo switch
            {
                MotivoDeSincronizacion.Reparacion => difieren.Contains(Yo) ? conectados : conectados.Where(difieren.Contains),
                MotivoDeSincronizacion.Alta => conectados.Where(_altas.Contains),
                _ => conectados,
            };
            recargan = tocan.Union(conectados.Where(j => !_participantes.Contains(j))); // quien aun no estaba dentro, siempre
        }

        var lista = recargan.Distinct().OrderBy(j => j).ToArray();
        var barrera = new MsjBarreraCarga(Sesion, ronda, motivo, _seq, lista, Recortar(detalle));
        _sesion.Difundir(barrera);
        ProcesarBarreraDeCarga(barrera);

        var publicada = await _partida.PublicarAsync($"expedicion ronda {ronda} ({motivo})", forzarVersion: true, recargarOrigen: lista.Contains(Yo));
        if (_detenido || !Abierta || _ronda != ronda) return (false, "La ronda se abandono (la expedicion se cerro o empezo otra).");
        if (publicada.Perfil is null) return Parar($"Ronda {ronda}: no se pudo publicar la partida del Guardian. {publicada.Detalle}");
        await publicada.Cargas; // los demas han contestado, han caido o ha vencido su plazo
        if (_detenido || !Abierta || _ronda != ronda) return (false, "La ronda se abandono (la expedicion se cerro o empezo otra).");
        if (!publicada.Ok) return Parar($"Ronda {ronda}: {publicada.Detalle}");

        // Participan los seguidores conectados que han confirmado ESTA version. Los demas se quedan fuera (sin RESUME
        // no aplican nada) hasta que confirmen: entonces otra ronda (alta en curso).
        var version = publicada.Perfil.Version;
        _participantes.Clear();
        foreach (var j in SeguidoresConectados())
            if (ConJuego(_sesion.Presencia.De(j), estricto: false) && _partida.Confirmaciones.TryGetValue(j, out var c) && c.Version == version && c.Ok)
                _participantes.Add(j);
        _altas.Clear();
        var fuera = SeguidoresConectados().Where(j => !_participantes.Contains(j) && ConJuego(_sesion.Presencia.De(j), estricto: false)).ToArray();
        if (fuera.Length > 0) _registro.Aviso(Comp, "FUERA_DE_LA_RONDA", $"Ronda {ronda}: {Lista(fuera)} no ha(n) confirmado la version {version}; no participan hasta que la confirmen.");

        var reanudar = MsjReanudar.Componer(Sesion, ronda, _seq);
        foreach (var j in _participantes) _sesion.EnviarA(j, reanudar);
        _puntoEsperado = 0;
        Fase = FaseDeExpedicion.EsperandoBarreras;
        ArmarPlazo();
        ProcesarReanudar(reanudar);
        return (true, $"Ronda {ronda}: version {version}, participan {Lista(_participantes.OrderBy(j => j).Prepend(Yo))}.");
    }

    private (bool Ok, string Detalle) Parar(string detalle)
    {
        _plazo?.Cancelar();
        _plazo = null;
        CancelarPlazoDeTurno();
        _concedido = null;
        Fase = FaseDeExpedicion.Detenida;
        CambiarModo(ModoDeExpedicion.Detenida, detalle);
        _registro.Error(Comp, "EXPEDICION_PARADA", detalle + " Nadie tiene turno hasta que el anfitrion la reanude (orden «expedicion reanudar»).");
        _sesion.Difundir(new MsjPausa(Sesion, MotivoPausa.Desincronizacion, Recortar(detalle)));
        // [H4a, defecto LEVE de V3] Re-RETENER la entrada (no basta la captura por turno): nadie juega hasta reanudar.
        _bloqueadoPorDetener = true;
        BloquearEntrada(true, "Expedicion detenida: " + detalle);
        AlDetener?.Invoke(detalle);
        return (false, detalle);
    }

    /// <summary>[H4a] Bloquea o libera la ENTERA entrada del juego local (<see cref="IJuego.FijarBloqueoDeEntradaAsync"/>),
    /// mas fuerte que la captura por turno. Se usa al DETENER por cortacircuitos y se libera al reanudar.</summary>
    private void BloquearEntrada(bool bloquear, string motivo)
    {
        if (!HayJuego) return;
        _ = Hacer();

        async Task Hacer()
        {
            try
            {
                await _juego!.FijarBloqueoDeEntradaAsync(bloquear, motivo);
            }
            catch (Exception ex) when (ex is JuegoException or NotSupportedException)
            {
                _registro.Aviso(Comp, "ENTRADA_SIN_BLOQUEAR", $"{(bloquear ? "bloquear" : "liberar")}: {ex.Message}");
            }
        }
    }

    // -----------------------------------------------------------------------------------------------------
    // GUARDIAN: barreras
    // -----------------------------------------------------------------------------------------------------

    private void RecibirBarrera(IdJugador origen, MsjIncursionBarrera barrera)
    {
        if (!SoyGuardian || !Abierta || barrera.Sesion != Sesion) return;
        if (Fase is not (FaseDeExpedicion.EsperandoBarreras or FaseDeExpedicion.Concedido)) return;
        if (barrera.Ronda != _ronda || barrera.Punto < _puntoEsperado || (origen != Yo && !_participantes.Contains(origen)))
        {
            _registro.Traza(Comp, "BARRERA_DESCARTADA", $"De {origen}: ronda {barrera.Ronda}, punto {barrera.Punto} (se espera ronda {_ronda}, punto {_puntoEsperado}).");
            return;
        }

        if (!_barreras.TryGetValue(barrera.Punto, out var grupo)) _barreras[barrera.Punto] = grupo = new Dictionary<IdJugador, MsjIncursionBarrera>();
        if (!grupo.TryAdd(origen, barrera) || barrera.Punto != _puntoEsperado) return;

        if (Fase == FaseDeExpedicion.Concedido)
        {
            // Hay un turno concedido y NADIE ha ordenado nada: un juego que llega a otro punto se ha movido solo.
            _barreras.Remove(barrera.Punto);
            _puntoEsperado++;
            var texto = origen == Yo
                ? $"El juego del Guardian se ha movido solo a {Describir(barrera)} con el turno {_turno} concedido y sin ninguna accion ordenada."
                : $"El juego de {origen} se ha movido solo a {Describir(barrera)} con el turno {_turno} concedido y sin ninguna accion ordenada.";
            AnteDiferencias(barrera.Punto, origen == Yo ? barrera : _referencia,
                [new DiferenciaDeBarrera(origen, ClaseDesincronizacion.Punto, "sin-orden", "esperando la orden del turno", Describir(barrera), -1, texto)]);
            return;
        }

        if (_plazo is null) ArmarPlazo();
        Evaluar(false);
    }

    private void ArmarPlazo(TimeSpan? cuanto = null)
    {
        _plazo?.Cancelar();
        _plazo = _bucle.Programar(cuanto ?? _tiempos.PlazoDeBarrera, () =>
        {
            _plazo = null;
            Evaluar(true);
        });
    }

    /// <summary>¿Estan ya las barreras del punto esperado? Si estan todas (o vencio el plazo), se comparan.</summary>
    private void Evaluar(bool vencido)
    {
        if (_detenido || Fase != FaseDeExpedicion.EsperandoBarreras) return;
        var grupo = _barreras.GetValueOrDefault(_puntoEsperado) ?? new Dictionary<IdJugador, MsjIncursionBarrera>();
        var propia = grupo.GetValueOrDefault(Yo);
        var faltan = _participantes.Where(j => !grupo.ContainsKey(j)).ToList();
        if (propia is null) faltan.Add(Yo);
        if (faltan.Count > 0)
        {
            if (!vencido) return;

            // JUGADOR EN PAUSA: no es una desincronizacion. Se le espera hasta el plazo de su pausa.
            var ahora = _bucle.Reloj.AhoraMs;
            var hasta = faltan.Select(j => _pausados.GetValueOrDefault(j)).Max();
            if (hasta > ahora)
            {
                _registro.Info(Comp, "BARRERA_EN_PAUSA", $"Punto {_puntoEsperado}: falta(n) {Lista(faltan)}, en pausa; se le(s) espera {(hasta - ahora) / 1000.0:0} s mas.");
                ArmarPlazo(TimeSpan.FromMilliseconds(hasta - ahora));
                return;
            }
        }

        _plazo?.Cancelar();
        _plazo = null;
        var punto = _puntoEsperado++;
        _barreras.Remove(punto);

        if (propia is null)
        {
            // El juego de REFERENCIA no ha llegado: no hay con que comparar. Se sincroniza desde donde este.
            AnteDiferencias(punto, null, [new DiferenciaDeBarrera(Yo, ClaseDesincronizacion.SinBarrera, "guardian", "un punto", "nada", -1,
                $"El juego del Guardian no ha llegado al punto {punto} de la ronda {_ronda} en el plazo.")]);
            return;
        }

        var diferencias = new List<DiferenciaDeBarrera>();
        foreach (var j in _participantes.OrderBy(j => j))
            diferencias.AddRange(ComparadorDeBarreras.Comparar(j, grupo.GetValueOrDefault(j), propia, compararResumen: punto > 0));

        if (diferencias.Count > 0) AnteDiferencias(punto, propia, diferencias);
        else if (!propia.Aplicada) AccionNoAplicable(propia);
        else BarrerasIguales(punto, propia);
    }

    /// <summary>La accion ordenada no la pudo aplicar NINGUN juego (ni el de referencia): no ha cambiado nada en
    /// ninguno, asi que no es una desincronizacion. Se avisa a quien la propuso y el turno se concede otra vez.</summary>
    private void AccionNoAplicable(MsjIncursionBarrera propia)
    {
        _registro.Aviso(Comp, "ACCION_NO_APLICABLE", $"Accion {propia.Seq}: ningun juego la aplico ({propia.Detalle}). El turno vuelve a concederse.");
        if (_ultimoCommit is { } commit && commit.Seq == propia.Seq)
            _sesion.EnviarA(commit.Origen, new MsjIncursionRechaza(Sesion, 0, commit.Turno, MotivoRechazoIncursion.NoAplicable, Recortar(propia.Detalle)));
        ReconcederDesde(_referencia);
    }

    /// <summary>[H4a] Vuelve a conceder desde el ultimo punto en que las barreras coincidieron: un heroe (combate o
    /// campamento) o el LIDER (navegacion), segun la clase de ese punto.</summary>
    private void ReconcederDesde(MsjIncursionBarrera? referencia)
    {
        if (referencia is { Clase: ClaseDePunto.TurnoDeHeroe or ClaseDePunto.TurnoDeCampamento, Actor: { } actor } r)
            ConcederHeroe(actor, r.Posterior, r.Clase);
        else if (referencia is { } r2 && EsClaseDeLider(r2.Clase))
            ConcederLider(r2.Posterior, r2.Clase);
        else
            Fase = FaseDeExpedicion.EsperandoBarreras;
    }

    private static bool EsClaseDeLider(ClaseDePunto clase) => clase is ClaseDePunto.Reposo or ClaseDePunto.FinDeCombate
        or ClaseDePunto.CuriosidadPendiente or ClaseDePunto.TrampaPendiente or ClaseDePunto.ObstaculoPendiente
        or ClaseDePunto.HambrePendiente or ClaseDePunto.BotinPendiente or ClaseDePunto.DescansoDeCampamento;

    private void BarrerasIguales(uint punto, MsjIncursionBarrera propia)
    {
        _referencia = propia;
        _registro.Traza(Comp, "BARRERAS_IGUALES", $"Ronda {_ronda}, punto {punto}, seq {propia.Seq}: {Describir(propia)}; {_participantes.Count + 1} juego(s).");
        AlCoincidir?.Invoke(propia, _participantes.Count + 1);

        // Alta en curso que esperaba a que acabara la accion: ahora.
        if (HayAltas())
        {
            if (propia.Clase == ClaseDePunto.TurnoDeHeroe) _enCombate = true;
            _ = SincronizarAsync(MotivoDeSincronizacion.Alta, [], "alta de " + string.Join(", ", _altas.OrderBy(j => j)));
            return;
        }

        var degradado = _libro.Modo == ModoDeExpedicion.Degradado;
        switch (propia.Clase)
        {
            case ClaseDePunto.TurnoDeHeroe when propia.Actor is { } actor:
                var empieza = !_enCombate;
                _enCombate = true;
                if (degradado && empieza && punto > 0) _ = SincronizarAsync(MotivoDeSincronizacion.InicioDeCombate, [], "modo degradado: empieza un combate");
                else ConcederHeroe(actor, propia.Posterior, ClaseDePunto.TurnoDeHeroe);
                break;

            case ClaseDePunto.TurnoDeCampamento when propia.Actor is { } actor:
                // [H4a] ACAMPADA: la habilidad de cada heroe la decide SU dueno (el reparto), no el lider.
                _enCombate = false;
                ConcederHeroe(actor, propia.Posterior, ClaseDePunto.TurnoDeCampamento);
                break;

            case ClaseDePunto.FinDeCombate:
                _enCombate = false;
                _registro.Info(Comp, "COMBATE_TERMINADO", $"Seq {propia.Seq}: el combate ha terminado igual en {_participantes.Count + 1} juego(s).");
                AlAcabarCombate?.Invoke(propia.Seq);
                if (degradado) _ = SincronizarAsync(MotivoDeSincronizacion.FinDeCombate, [], "modo degradado: acaba un combate");
                else ConcederLider(propia.Posterior, ClaseDePunto.FinDeCombate); // el lider sigue llevando la mazmorra
                break;

            case ClaseDePunto.Pueblo:
                // [H4a] FIN o RETIRARSE: la mision ha terminado y el grupo esta en el pueblo. El Guardian cierra.
                _enCombate = false;
                _registro.Info(Comp, "MISION_TERMINADA", $"Seq {propia.Seq}: la mision ha terminado en {_participantes.Count + 1} juego(s); se cierra la expedicion.");
                Cerrar("mision terminada");
                break;

            case ClaseDePunto.Reposo:
            case ClaseDePunto.CuriosidadPendiente:
            case ClaseDePunto.TrampaPendiente:
            case ClaseDePunto.ObstaculoPendiente:
            case ClaseDePunto.HambrePendiente:
            case ClaseDePunto.BotinPendiente:
            case ClaseDePunto.DescansoDeCampamento:
                // [H4a] FUERA de combate: decide el LIDER (si no hay lider, ConcederLider deja EsperandoBarreras y
                // cada juego navega por su cuenta, como en E3a).
                _enCombate = false;
                ConcederLider(propia.Posterior, propia.Clase);
                break;

            default:
                _enCombate = false;
                Fase = FaseDeExpedicion.EsperandoBarreras; // nadie tiene turno: se espera a que los juegos lleguen a otro punto
                break;
        }
    }

    /// <summary>LA ATRIBUCION Y EL CORTACIRCUITOS: se anota quien difiere y en que, y se decide.</summary>
    private void AnteDiferencias(uint punto, MsjIncursionBarrera? propia, IReadOnlyList<DiferenciaDeBarrera> diferencias)
    {
        CancelarPlazoDeTurno();
        var causa = ComparadorDeBarreras.Causa(diferencias);
        foreach (var d in diferencias)
            _registro.Aviso(Comp, "DESINCRONIZACION", $"Ronda {_ronda}, punto {punto}, seq {_seq}: {d.Jugador} difiere en {d.Causa}. {d.Texto}");

        var blandas = diferencias.All(d => !d.EsDura);
        DecisionAnteDiferencia decision;
        if (_libro.Modo == ModoDeExpedicion.Degradado && blandas && propia is not null)
        {
            decision = DecisionAnteDiferencia.SoloAnotar; // la arregla el trasplante del principio o del fin del combate
        }
        else
        {
            _reparaciones++;
            decision = DecisionAnteDiferencia.Reparar;
            if (_libro.Modo == ModoDeExpedicion.Normal)
            {
                if (_reparaciones > _opciones.MaxReparacionesPorMision)
                    CambiarModo(ModoDeExpedicion.Degradado, $"{_reparaciones} reparaciones en esta mision (el limite es {_opciones.MaxReparacionesPorMision}); la ultima por {causa}");
                else if (causa == _ultimaCausa)
                    CambiarModo(ModoDeExpedicion.Degradado, $"dos reparaciones seguidas por la misma causa: {causa}");
            }
            else if (++_durasEnDegradado > _opciones.MaxReparacionesPorMision)
            {
                decision = DecisionAnteDiferencia.Detener;
            }

            _ultimaCausa = causa;
        }

        var parada = $"En modo degradado y con {_durasEnDegradado} reparaciones mas (la ultima por {causa}): la partida no se sostiene sincronizada.";
        if (decision == DecisionAnteDiferencia.Detener) CambiarModo(ModoDeExpedicion.Detenida, parada);
        var aviso = new MsjIncursionDesinc(_seq, Sesion, _ronda, punto, diferencias.Take(MaxDiferenciasEnElCable).Select(RecortarDiferencia).ToArray(),
            (uint)_reparaciones, _libro.Modo, decision);
        _sesion.Difundir(aviso);
        AlDiferir?.Invoke(aviso);

        switch (decision)
        {
            case DecisionAnteDiferencia.SoloAnotar:
                BarrerasIguales(punto, propia!);
                break;
            case DecisionAnteDiferencia.Detener:
                Parar(parada);
                break;
            default:
                _registro.Aviso(Comp, "REPARACION", $"Numero {_reparaciones} de esta mision, por {causa}, en el seq {_seq}; modo {_libro.Modo}.");
                _ = SincronizarAsync(MotivoDeSincronizacion.Reparacion, diferencias.Select(d => d.Jugador).Distinct().ToArray(), $"reparacion {_reparaciones} por {causa}");
                break;
        }
    }

    // -----------------------------------------------------------------------------------------------------
    // GUARDIAN: turnos e intenciones
    // -----------------------------------------------------------------------------------------------------

    /// <summary>El del reparto si esta dentro de la expedicion; si no (sin dueno, caido, aun sin sincronizar), el Guardian.</summary>
    private IdJugador DuenoEfectivo(UidHeroe heroe) =>
        _libro.DuenoDe(heroe) is { EsNinguno: false } dueno && (dueno == Yo || _participantes.Contains(dueno)) ? dueno : Yo;

    /// <summary>[H4a] Una orden de mazmorra del LIDER: para el grupo (sin heroe actor) y de un tipo de navegacion,
    /// evento, acampar/descanso, objeto, retirada o fin. La habilidad de CAMPAMENTO (con heroe) NO lo es: va por el
    /// turno de su dueno.</summary>
    private static bool EsOrdenDeLider(AccionIncursion a) => a.Actor is null && a.Tipo is
        TipoAccion.IrASala or TipoAccion.AndarHasta or TipoAccion.Puerta or TipoAccion.Curio or TipoAccion.Trampa
        or TipoAccion.Obstaculo or TipoAccion.Hambre or TipoAccion.Botin or TipoAccion.Antorcha or TipoAccion.Objeto
        or TipoAccion.Retirada or TipoAccion.FinDeMision or TipoAccion.Campamento;

    /// <summary>Concede el turno de un HEROE (combate o campamento) a su dueno (o al <paramref name="forzarDueno"/>,
    /// p. ej. el Guardian cuando vence el plazo).</summary>
    private void ConcederHeroe(UidHeroe actor, ConjuntoDeAzar azar, ClaseDePunto clase = ClaseDePunto.TurnoDeHeroe, IdJugador? forzarDueno = null)
    {
        var dueno = forzarDueno ?? DuenoEfectivo(actor);
        _turno++;
        _concedido = new Concedido(_turno, actor, dueno, azar, clase);
        Fase = FaseDeExpedicion.Concedido;
        var turno = new MsjTurnoConcede(Sesion, _turno, actor, dueno, _seq, null);
        _registro.Info(Comp, "TURNO", $"Turno {_turno}: {actor} ({clase}), decide {dueno} (tras el seq {_seq}).");
        ArmarPlazoDeTurno(dueno);
        _sesion.Difundir(turno);
        ProcesarTurno(turno);
    }

    /// <summary>[H4a] Concede el turno de NAVEGACION al LIDER (o al <paramref name="forzarDueno"/>). Si no hay lider
    /// designado, nadie decide: se queda esperando (legado de E3a: cada juego navega por su cuenta).</summary>
    private void ConcederLider(ConjuntoDeAzar azar, ClaseDePunto clase, IdJugador? forzarDueno = null)
    {
        var lider = forzarDueno ?? LiderEfectivo();
        if (lider.EsNinguno)
        {
            _concedido = null;
            Fase = FaseDeExpedicion.EsperandoBarreras;
            return;
        }

        _turno++;
        _concedido = new Concedido(_turno, null, lider, azar, clase);
        Fase = FaseDeExpedicion.Concedido;
        var concede = new MsjMazmorraConcede(Sesion, _turno, lider, clase, _seq, null);
        _registro.Info(Comp, "TURNO_LIDER", $"Turno {_turno} de lider ({clase}), decide {lider} (tras el seq {_seq}).");
        ArmarPlazoDeTurno(lider);
        _sesion.Difundir(concede);
        ProcesarMazmorraConcede(concede);
    }

    // [H4a, defecto MEDIO de V3] Plazo de turno: un jugador (o lider) que no decide no para a todos para siempre.
    private void CancelarPlazoDeTurno()
    {
        _plazoTurno?.Cancelar();
        _plazoTurno = null;
    }

    private void ArmarPlazoDeTurno(IdJugador dueno)
    {
        CancelarPlazoDeTurno();
        if (dueno == Yo || _opciones.PlazoDeTurno <= TimeSpan.Zero) return; // el Guardian decide sin plazo; 0 = sin plazo
        var hayAviso = _opciones.AvisoDeTurno > TimeSpan.Zero && _opciones.AvisoDeTurno < _opciones.PlazoDeTurno;
        _plazoTurno = _bucle.Programar(hayAviso ? _opciones.AvisoDeTurno : _opciones.PlazoDeTurno, () => VencerTurno(trasAviso: !hayAviso));
    }

    private void VencerTurno(bool trasAviso)
    {
        _plazoTurno = null;
        if (_detenido || Fase != FaseDeExpedicion.Concedido || _concedido is not { } c || c.Dueno == Yo) return;
        if (!trasAviso)
        {
            // AVISO a todos de que va lento; todavia no se le quita el turno.
            _registro.Aviso(Comp, "TURNO_LENTO", $"{c.Dueno} no ha decidido el turno {c.Turno}; a los {_opciones.PlazoDeTurno.TotalSeconds:0} s pasa al Guardian.");
            AlAvisarTurno?.Invoke(c.Dueno, c.Turno, false);
            _plazoTurno = _bucle.Programar(_opciones.PlazoDeTurno - _opciones.AvisoDeTurno, () => VencerTurno(trasAviso: true));
            return;
        }

        // VENCIDO: el turno (o el token de lider) PASA AL GUARDIAN, que decide el. NO se decide por el jugador.
        _registro.Aviso(Comp, "TURNO_VENCIDO", $"{c.Dueno} no decidio el turno {c.Turno} en {_opciones.PlazoDeTurno.TotalSeconds:0} s: pasa al Guardian.");
        AlAvisarTurno?.Invoke(c.Dueno, c.Turno, true);
        if (c.Actor is { } actor) ConcederHeroe(actor, c.Azar, c.Clase, forzarDueno: Yo);
        else ConcederLider(c.Azar, c.Clase, forzarDueno: Yo);
    }

    private void RecibirIntento(IdJugador origen, MsjIncursionIntento intento)
    {
        if (!SoyGuardian) return;
        var accion = intento.Accion;
        (MotivoRechazoIncursion Motivo, string Detalle)? rechazo = null;
        if (!Abierta || intento.Sesion != Sesion) rechazo = (MotivoRechazoIncursion.SesionInvalida, "No hay ninguna expedicion abierta con esa sesion.");
        else if (Fase == FaseDeExpedicion.Detenida) rechazo = (MotivoRechazoIncursion.ExpedicionDetenida, "La expedicion esta detenida: " + _libro.CausaDelModo);
        else if (Fase == FaseDeExpedicion.Sincronizando) rechazo = (MotivoRechazoIncursion.Sincronizando, "Hay una ronda de sincronizacion en curso.");
        else if (Fase != FaseDeExpedicion.Concedido || _concedido is not { } c)
            rechazo = (MotivoRechazoIncursion.BarreraPendiente, "Ahora no se espera ninguna intencion: hay una accion aplicandose o barreras por comparar.");
        else if (c.Actor is { } heroeDeTurno)
        {
            // TURNO DE HEROE (combate o campamento): lo decide el dueno de ese heroe.
            if (accion.Actor is not { } actor || accion.Tipo == TipoAccion.Desconocida) rechazo = (MotivoRechazoIncursion.AccionInvalida, "La accion no dice que heroe actua o su tipo no se conoce.");
            else if (DuenoEfectivo(actor) != origen) rechazo = (MotivoRechazoIncursion.HeroeAjeno, $"{actor} no es de {origen}: lo maneja {DuenoEfectivo(actor)}.");
            else if (actor != heroeDeTurno) rechazo = (MotivoRechazoIncursion.FueraDeTurno, $"Ahora le toca a {heroeDeTurno}, no a {actor}.");
            else if (origen != c.Dueno) rechazo = (MotivoRechazoIncursion.HeroeAjeno, $"El turno de {heroeDeTurno} lo decide {c.Dueno}.");
            else if (intento.Turno != c.Turno) rechazo = (MotivoRechazoIncursion.TurnoPasado, $"La intencion es del turno {intento.Turno} y va el {c.Turno}.");
        }
        else
        {
            // TURNO DE LIDER (navegacion fuera de combate): lo decide el lider; la orden va con Actor null.
            if (origen != c.Dueno) rechazo = (MotivoRechazoIncursion.NoEresLider, $"La mazmorra la lleva {c.Dueno}, no {origen}.");
            else if (!EsOrdenDeLider(accion)) rechazo = (MotivoRechazoIncursion.AccionInvalida, $"«{accion.Describir()}» no es una orden de mazmorra del lider.");
            else if (intento.Turno != c.Turno) rechazo = (MotivoRechazoIncursion.TurnoPasado, $"La orden es del turno {intento.Turno} y va el {c.Turno}.");
        }

        if (rechazo is { } r)
        {
            _registro.Aviso(Comp, "INTENTO_NO_ADMITIDO", $"De {origen}, turno {intento.Turno}, {accion.Describir()}: {r.Motivo}. {r.Detalle}");
            _sesion.EnviarA(origen, new MsjIncursionRechaza(intento.Sesion, intento.SeqCliente, intento.Turno, r.Motivo, r.Detalle));
            return;
        }

        // ORDENAR: seq + el conjunto de generadores del juego del Guardian en el punto de decision.
        var concedido = _concedido!;
        _seq++;
        _concedido = null;
        CancelarPlazoDeTurno();
        Fase = FaseDeExpedicion.EsperandoBarreras;
        var commit = new MsjIncursionConfirma(_seq, Sesion, origen, concedido.Turno, accion, concedido.Azar);
        _ultimoCommit = commit;
        _registro.Info(Comp, "COMMIT", $"Seq {_seq}, turno {concedido.Turno}, de {origen}: {accion.Describir()}; sellan {concedido.Azar}.");
        ArmarPlazo();
        _sesion.Difundir(commit);
        _ = ProcesarCommitAsync(commit);
    }

    // -----------------------------------------------------------------------------------------------------
    // GUARDIAN y demas: pausas
    // -----------------------------------------------------------------------------------------------------

    private void RecibirPausa(IdJugador origen, MsjJugadorEnPausa pausa)
    {
        if (!SoyGuardian)
        {
            if (origen == _sesion.Guardian) AlPausar?.Invoke(pausa); // lo cuenta el Guardian: «Esperando a Beto: cargando»
            return;
        }

        if (pausa.Jugador != origen)
        {
            _registro.Aviso(Comp, "AUTORIA_FALSA", $"{origen} mando un PLAYER_PAUSED en nombre de {pausa.Jugador}: descartado.");
            return;
        }

        if (pausa.EnPausa)
        {
            var plazo = Math.Min(pausa.PlazoMs == 0 ? long.MaxValue : pausa.PlazoMs, (long)_tiempos.PlazoMaximoDePausa.TotalMilliseconds);
            _pausados[origen] = _bucle.Reloj.AhoraMs + plazo;
            _registro.Info(Comp, "JUGADOR_EN_PAUSA", $"{origen}: {pausa.Motivo}, como mucho {plazo / 1000.0:0} s. {pausa.Detalle} No es una desincronizacion: se le espera.");
        }
        else
        {
            _pausados.Remove(origen);
            _registro.Info(Comp, "JUGADOR_SIN_PAUSA", $"{origen} vuelve a seguir el paso. {pausa.Detalle}");
            if (Fase == FaseDeExpedicion.EsperandoBarreras && _plazo is not null) ArmarPlazo(); // su plazo de barrera empieza de nuevo
        }

        _sesion.Difundir(pausa, excepto: origen);
        AlPausar?.Invoke(pausa);
    }

    // -----------------------------------------------------------------------------------------------------
    // Utiles
    // -----------------------------------------------------------------------------------------------------

    /// <summary>Espera una operacion del juego con plazo medido por el reloj del bucle (como en la partida). Si mi
    /// juego ha avisado de que esta en pausa (cargando, en una asercion), el plazo no vence mientras dure.</summary>
    private async Task<T> ConPlazo<T>(Func<CancellationToken, Task<T>> operacion, string que)
    {
        var limite = _tiempos.PlazoDeAplicacion;
        var fuente = new CancellationTokenSource(); // no se suelta: la operacion puede mirarla despues
        var vencido = new TaskCompletionSource<bool>();
        ITemporizador temporizador = null!;
        void Vencer()
        {
            var falta = _noVencerAntesDeMs - _bucle.Reloj.AhoraMs;
            if (falta > 0)
            {
                temporizador = _bucle.Programar(TimeSpan.FromMilliseconds(falta), Vencer);
                return;
            }

            vencido.TrySetResult(true);
            fuente.Cancel();
        }

        temporizador = _bucle.Programar(limite, Vencer);
        try
        {
            var tarea = operacion(fuente.Token);
            if (await Task.WhenAny(tarea, vencido.Task) != tarea)
            {
                _ = tarea.ContinueWith(static t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted); // nadie la espera ya
                throw new JuegoException(CodigoErrorJuego.TiempoAgotado, $"El juego no termino de {que} en {limite.TotalSeconds:0} s.");
            }

            return await tarea;
        }
        catch (OperationCanceledException) when (vencido.Task.IsCompleted)
        {
            throw new JuegoException(CodigoErrorJuego.TiempoAgotado, $"El juego no termino de {que} en {limite.TotalSeconds:0} s.");
        }
        finally
        {
            temporizador.Cancelar();
        }
    }

    private static string Describir(MsjIncursionBarrera b) =>
        !b.Aplicada ? "accion no aplicada" : b.Clase == ClaseDePunto.TurnoDeHeroe ? $"TurnoDeHeroe {b.Actor?.ToString() ?? "-"}" : b.Clase.ToString();

    private static string Lista(IEnumerable<IdJugador> jugadores) => string.Join(",", jugadores) is { Length: > 0 } texto ? texto : "nadie";

    private static string Recortar(string texto, int maximo = 600) =>
        (texto.Length > maximo ? texto[..maximo] : texto).Replace('\r', ' ').Replace('\n', ' ');

    private static DiferenciaDeBarrera RecortarDiferencia(DiferenciaDeBarrera d) =>
        d with { Esperado = Recortar(d.Esperado, 300), Obtenido = Recortar(d.Obtenido, 300), Texto = Recortar(d.Texto, 900) };

    /// <summary>Estado para la consola y las pruebas: <c>fase=Concedido ronda=1 seq=3 aplicado=3 turno=4 ...</c>.</summary>
    public string Describir() => string.Create(CultureInfo.InvariantCulture,
        $"abierta={(Abierta ? "si" : "no")} mision={_libro.Mision} modo={_libro.Modo} fase={Fase} ronda={_ronda} seq={_seq} aplicado={_seqAplicado} " +
        $"turno={(_turnoLocal is { } t ? $"{t.Turno}:{t.Actor}:{t.Dueno}" : "-")} sincronizando={(_sincronizando ? "si" : "no")} " +
        $"participantes={Lista(_participantes.OrderBy(j => j))} reparaciones={_reparaciones}");
}
