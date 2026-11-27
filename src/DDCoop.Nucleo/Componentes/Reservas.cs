namespace DDCoop.Nucleo.Componentes;

// ---------------------------------------------------------------------------------------------------------
// LIBRO DE RESERVAS, LEASES DE PUEBLO Y DEPOSITOS (lo implementa DDCoop.Reservas)
// Es UNA maquina de estados replicada por el diario (IMaquinaDeEstados, maquina MaquinasDelDiario.Reservas).
// Las LECTURAS valen en cualquier demonio (todos tienen la replica). Las ORDENES solo en el Guardian: validan,
// anotan en el diario (IDiario.Proponer) y devuelven el resultado ya aplicado. En un seguidor lanzan
// InvalidOperationException. Regla 3 de ARQUITECTURA 3.2: la disponibilidad de un heroe se pregunta SIEMPRE
// aqui, jamas al plantel del juego.
// ---------------------------------------------------------------------------------------------------------

/// <summary>Resultado generico de una orden: hecha, o por que no.</summary>
public sealed record ResultadoOperacion(bool Ok, string Motivo)
{
    public static ResultadoOperacion Hecho { get; } = new(true, "");
    public static ResultadoOperacion Fallo(string motivo) => new(false, motivo);
}

/// <summary>Concedida (con su lease y su duracion) o denegada (con todos los conflictos, no solo el primero).</summary>
public sealed record ResultadoReserva(bool Concedida, IdLease Lease, uint ExpiraEnMs, IReadOnlyList<ConflictoReserva> Conflictos);

/// <summary>Una reserva viva.</summary>
/// <param name="Embarcada">True desde <c>Embarcar</c>: ya no expira; solo la cierra la liquidacion.</param>
public sealed record FichaReserva(IdLease Lease, IdJugador Titular, IdSesion Sesion, IReadOnlyList<UidHeroe> Heroes,
    IReadOnlyList<RefBaratija> Baratijas, bool Embarcada);

/// <summary>Una expedicion vista desde el libro: sus 4 ranuras, las reservas que la sostienen y la huella de
/// las reglas que congelo al embarcar (I5).</summary>
public sealed record FichaExpedicion(IdSesion Sesion, EstadoExpedicion Estado, IReadOnlyList<RanuraExpedicion> Ranuras,
    Huella256 HuellaReglasCongeladas, IReadOnlyList<IdLease> Reservas);

public enum Invariante : byte
{
    /// <summary>Cada uid aparece exactamente una vez en pueblo + expediciones. Su violacion DUPLICA heroes: fallo
    /// duro que nunca se autorresuelve.</summary>
    I1Unicidad = 1,

    /// <summary>Las baratijas viajan con el heroe; lo apartado del fondo nunca supera lo que hay.</summary>
    I2Baratijas = 2,

    /// <summary>Una expedicion tiene exactamente 4 ranuras y ningun heroe repetido.</summary>
    I3CuatroRanuras = 3,

    /// <summary>La liquidacion entra por el orden total: ningun heroe en LIQUIDANDO tiene lease de pueblo.</summary>
    I4Liquidacion = 4,

    /// <summary>Toda expedicion en vuelo tiene su huella de reglas congeladas.</summary>
    I5ReglasCongeladas = 5,
}

public sealed record ViolacionInvariante(Invariante Invariante, string Texto, UidHeroe? Heroe, IdSesion? Sesion);

/// <summary>El libro de reservas de heroes y baratijas, y el registro de expediciones que lo acompana.</summary>
public interface ILibroReservas
{
    // --- lecturas (cualquier demonio) ---

    /// <summary>Contador de cambios (el <c>Seq</c> de ROSTER_SNAPSHOT).</summary>
    ulong Seq { get; }

    IReadOnlyList<EntradaPlantel> Plantel { get; }
    EntradaPlantel? Heroe(UidHeroe uid);

    /// <summary>True solo si el heroe existe, esta LIBRE y nadie lo tiene cogido en el pueblo.</summary>
    bool EstaDisponible(UidHeroe uid);

    IReadOnlyList<FichaReserva> Reservas { get; }
    IReadOnlyList<FichaExpedicion> Expediciones { get; }

    /// <summary>Unidades de esa baratija en el fondo comun que nadie tiene apartadas.</summary>
    int BaratijasDisponibles(string idBaratija);

    MsjInstantaneaPlantel Instantanea();

    /// <summary>Comprueba I1 a I5 sobre el estado actual. Lista vacia = todo bien.</summary>
    IReadOnlyList<ViolacionInvariante> ComprobarInvariantes();

    // --- ordenes (solo el Guardian) ---

    /// <summary>Carga o sustituye el plantel y el fondo de baratijas a partir de la partida canonica. No toca a
    /// los heroes RESERVADOS, EN_EXPEDICION o LIQUIDANDO: si la partida nueva los contradice, falla.</summary>
    ResultadoOperacion CargarPlantel(IReadOnlyList<EntradaPlantel> plantel, IReadOnlyList<RefBaratija> baratijasDelFondo);

    /// <summary>Todo o nada. Deniega con la lista completa de conflictos.</summary>
    ResultadoReserva Reservar(IdJugador titular, IdSesion sesion, IReadOnlyList<UidHeroe> heroes, IReadOnlyList<RefBaratija> baratijas);

    /// <summary>Latido de una reserva sin embarcar. False si no existe o no es de ese titular. No se anota en el
    /// diario (los plazos son estado volatil del Guardian).</summary>
    bool Renovar(IdLease lease, IdJugador titular);

    ResultadoOperacion Liberar(IdLease lease, MotivoLiberacion motivo);

    /// <summary>Libera las reservas sin embarcar cuyo plazo ha pasado (segun el reloj). Devuelve cuales.</summary>
    IReadOnlyList<IdLease> ExpirarVencidas();

    /// <summary>Libera todas las reservas sin embarcar de un jugador (cayo y paso su gracia).</summary>
    IReadOnlyList<IdLease> LiberarTodoDe(IdJugador titular, MotivoLiberacion motivo);

    /// <summary>RESERVADO -> EN_EXPEDICION para los heroes de las ranuras. Exige: 4 ranuras, cada heroe con
    /// reserva viva de esa sesion, huella de reglas no vacia (I3, I5).</summary>
    ResultadoOperacion Embarcar(IdSesion sesion, IReadOnlyList<RanuraExpedicion> ranuras, Huella256 huellaReglasCongeladas);

    /// <summary>EN_EXPEDICION -> LIQUIDANDO.</summary>
    ResultadoOperacion IniciarLiquidacion(IdSesion sesion);

    /// <summary>LIQUIDANDO -> LIBRE o MUERTO, suma el botin (baratijas al fondo, divisas a la caja) y cierra la
    /// expedicion y sus reservas (I4).</summary>
    ResultadoOperacion Liquidar(MsjLiquidacion liquidacion);

    /// <summary>Tras ganar el papel de Guardian: da un plazo nuevo y entero a todas las reservas, leases de
    /// pueblo y depositos vivos (los plazos del Guardian anterior no se conocen).</summary>
    void RearmarPlazos();
}

public sealed record ResultadoLeasePueblo(bool Concedido, IdLease Lease, uint ExpiraEnMs, IdJugador RetenidoPor,
    MotivoDenegacionLease Motivo);

public sealed record FichaLeasePueblo(IdLease Lease, string Objeto, IdJugador Titular);

/// <summary>
/// Leases de objetos del pueblo (ARQUITECTURA 3.7-a): un solo escritor por objeto, TTL corto y latido.
/// Objeto = <c>hero:&lt;uid&gt;</c> | <c>building:&lt;id&gt;</c> | <c>slot:&lt;building&gt;:&lt;n&gt;</c> |
/// <c>coach:&lt;i&gt;</c> | <c>upgrade:&lt;id&gt;</c>. Un <c>hero:&lt;uid&gt;</c> se deniega si el heroe no esta LIBRE.
/// </summary>
public interface ILeasesDePueblo
{
    IReadOnlyList<FichaLeasePueblo> LeasesDePueblo { get; }

    /// <summary>Quien tiene el objeto, o <c>Ninguno</c>.</summary>
    IdJugador TitularDe(string objeto);

    ResultadoLeasePueblo PedirLeasePueblo(IdJugador titular, string objeto);
    bool RenovarLeasePueblo(IdLease lease, IdJugador titular);
    ResultadoOperacion LiberarLeasePueblo(IdLease lease, MotivoLiberacion motivo);
    IReadOnlyList<IdLease> ExpirarLeasesDePuebloVencidos();

    /// <summary>Barrera de las acciones globales (avance de semana, compra de mejora): solo con cero leases de
    /// pueblo vivos, cero reservas sin embarcar y cero expediciones en vuelo.</summary>
    bool AccionGlobalPosible(out string impedimento);
}

public sealed record ResultadoDeposito(bool Concedido, IdDeposito Deposito, uint ExpiraEnMs, IReadOnlyList<CantidadDivisa> Faltan);

public sealed record FichaDeposito(IdDeposito Deposito, IdJugador Titular, IReadOnlyList<CantidadDivisa> Divisas);

/// <summary>
/// Caja comun y depositos en garantia multi-divisa (ARQUITECTURA 3.7-b). Regla: para cada divisa,
/// fondo &gt;= suma de depositos vivos, SIEMPRE.
/// </summary>
public interface ICajaDeDepositos
{
    /// <summary>El fondo autoritativo, divisa por divisa.</summary>
    IReadOnlyList<CantidadDivisa> Fondo { get; }

    IReadOnlyList<FichaDeposito> Depositos { get; }

    /// <summary>Lo que <paramref name="para"/> puede gastar de esa divisa: fondo menos los depositos AJENOS.</summary>
    long Disponible(string divisa, IdJugador para);

    /// <summary>Fija el fondo a partir de la partida canonica. Falla si deja algun deposito vivo sin respaldo.</summary>
    ResultadoOperacion FijarFondo(IReadOnlyList<CantidadDivisa> fondo);

    /// <summary>Todo o nada. Denegado dice cuanto falta de cada divisa.</summary>
    ResultadoDeposito PedirDeposito(IdJugador titular, IReadOnlyList<CantidadDivisa> divisas);

    bool RenovarDeposito(IdDeposito deposito, IdJugador titular);

    /// <summary>Cierra el deposito: descuenta del fondo lo gastado de verdad (nunca mas que lo apartado; si se
    /// pide mas, falla y el deposito sigue vivo) y devuelve el resto.</summary>
    ResultadoOperacion CerrarDeposito(IdDeposito deposito, IReadOnlyList<CantidadDivisa> gastadoReal);

    IReadOnlyList<IdDeposito> ExpirarDepositosVencidos();
}

/// <summary>
/// La cara de red del libro: traduce los mensajes 0x1 (RESERVE_*) y los de leases y depositos de 0x2 a ordenes
/// del libro (en el Guardian) y da al resto del demonio una API de cliente que funciona igual sea o no Guardian
/// (usa el bucle local de <see cref="IMensajeria"/>). Renueva sola los leases que el cliente mantiene vivos y
/// difunde ROSTER_SNAPSHOT tras cada cambio. Las respuestas llegan en el hilo del bucle.
/// </summary>
public interface IServicioReservas : IManejadorDeMensajes
{
    // --- cliente ---
    void PedirReserva(IdSesion sesion, IReadOnlyList<UidHeroe> heroes, IReadOnlyList<RefBaratija> baratijas,
        Action<ResultadoReserva> alResolver);

    void SoltarReserva(IdLease lease);
    void PedirLeasePueblo(string objeto, Action<ResultadoLeasePueblo> alResolver);
    void SoltarLeasePueblo(IdLease lease);
    void PedirDeposito(IReadOnlyList<CantidadDivisa> divisas, Action<ResultadoDeposito> alResolver);
    void CerrarDeposito(IdDeposito deposito, IReadOnlyList<CantidadDivisa> gastadoReal);

    /// <summary>Me quitaron algo que tenia (expiro, lo libero el Guardian).</summary>
    event Action<IdLease, MotivoLiberacion>? AlPerderLease;

    /// <summary>Cambio el plantel (llego o se produjo una instantanea nueva).</summary>
    event Action<MsjInstantaneaPlantel>? AlCambiarPlantel;

    // --- lo que le cuenta el demonio (desde IObservadorDeSesion) ---

    /// <summary>Este demonio gana o pierde el papel de Guardian. Al ganarlo: <c>RearmarPlazos</c> y arrancar el
    /// barrido de expiraciones. Al perderlo: pararlo.</summary>
    void AlCambiarDeGuardian(bool soyGuardian);

    /// <summary>En el Guardian: un jugador cayo. Sus reservas sin embarcar, leases de pueblo y depositos se
    /// liberan tras el plazo de gracia si no ha vuelto.</summary>
    void AlPerderJugador(IdJugador jugador);

    /// <summary>En el Guardian: un jugador (re)entro. Se le manda la instantanea y se cancela su gracia.</summary>
    void AlAdmitirJugador(IdJugador jugador);
}
