using System.Runtime.CompilerServices;

namespace DDCoop.Reservas;

// ESQUELETO de DDCoop.Reservas. Alcance, invariantes I1-I5, entradas del diario y plan de pruebas: LEEME.md de
// este proyecto y docs\DISENO-DEMONIO.md (secciones 4.5, 7 y 9).

internal static class Pendiente
{
    public static NotImplementedException De(string clase, [CallerMemberName] string miembro = "") =>
        new($"{clase}.{miembro}: pendiente de implementar (ver DDCoop.Reservas\\LEEME.md).");
}

/// <summary>
/// El libro: UNA maquina de estados replicada por el diario (maquina <see cref="MaquinasDelDiario.Reservas"/>)
/// que lleva el plantel, las reservas, las expediciones, los leases de pueblo, el fondo y los depositos.
/// Las lecturas valen en cualquier demonio; las ordenes solo donde <c>diario.PuedeProponer</c> (el Guardian).
/// Los PLAZOS (cuando expira que) no son estado replicado: son memoria volatil del Guardian.
/// </summary>
public sealed class LibroReservas : ILibroReservas, ILeasesDePueblo, ICajaDeDepositos, IMaquinaDeEstados
{
    /// <param name="diario">El constructor NO registra la maquina: lo hace quien compone
    /// (<c>diario.Registrar(libro)</c>) antes de <c>diario.Recuperar()</c>.</param>
    public LibroReservas(IDiario diario, IReloj reloj, Tiempos tiempos, IRegistro registro)
    {
        Diario = diario;
        Reloj = reloj;
        Tiempos = tiempos;
        Registro = registro;
    }

    internal IDiario Diario { get; }
    internal IReloj Reloj { get; }
    internal Tiempos Tiempos { get; }
    internal IRegistro Registro { get; }

    // --- IMaquinaDeEstados ---
    public byte IdMaquina => MaquinasDelDiario.Reservas;
    public void Aplicar(in EntradaDiario entrada) => throw Pendiente.De(nameof(LibroReservas));
    public byte[] TomarInstantanea() => throw Pendiente.De(nameof(LibroReservas));
    public void RestaurarInstantanea(ReadOnlySpan<byte> datos) => throw Pendiente.De(nameof(LibroReservas));

    // --- ILibroReservas: lecturas ---
    public ulong Seq => throw Pendiente.De(nameof(LibroReservas));
    public IReadOnlyList<EntradaPlantel> Plantel => throw Pendiente.De(nameof(LibroReservas));
    public EntradaPlantel? Heroe(UidHeroe uid) => throw Pendiente.De(nameof(LibroReservas));
    public bool EstaDisponible(UidHeroe uid) => throw Pendiente.De(nameof(LibroReservas));
    public IReadOnlyList<FichaReserva> Reservas => throw Pendiente.De(nameof(LibroReservas));
    public IReadOnlyList<FichaExpedicion> Expediciones => throw Pendiente.De(nameof(LibroReservas));
    public int BaratijasDisponibles(string idBaratija) => throw Pendiente.De(nameof(LibroReservas));
    public MsjInstantaneaPlantel Instantanea() => throw Pendiente.De(nameof(LibroReservas));
    public IReadOnlyList<ViolacionInvariante> ComprobarInvariantes() => throw Pendiente.De(nameof(LibroReservas));

    // --- ILibroReservas: ordenes ---
    public ResultadoOperacion CargarPlantel(IReadOnlyList<EntradaPlantel> plantel, IReadOnlyList<RefBaratija> baratijasDelFondo) =>
        throw Pendiente.De(nameof(LibroReservas));

    public ResultadoReserva Reservar(IdJugador titular, IdSesion sesion, IReadOnlyList<UidHeroe> heroes, IReadOnlyList<RefBaratija> baratijas) =>
        throw Pendiente.De(nameof(LibroReservas));

    public bool Renovar(IdLease lease, IdJugador titular) => throw Pendiente.De(nameof(LibroReservas));
    public ResultadoOperacion Liberar(IdLease lease, MotivoLiberacion motivo) => throw Pendiente.De(nameof(LibroReservas));
    public IReadOnlyList<IdLease> ExpirarVencidas() => throw Pendiente.De(nameof(LibroReservas));
    public IReadOnlyList<IdLease> LiberarTodoDe(IdJugador titular, MotivoLiberacion motivo) => throw Pendiente.De(nameof(LibroReservas));

    public ResultadoOperacion Embarcar(IdSesion sesion, IReadOnlyList<RanuraExpedicion> ranuras, Huella256 huellaReglasCongeladas) =>
        throw Pendiente.De(nameof(LibroReservas));

    public ResultadoOperacion IniciarLiquidacion(IdSesion sesion) => throw Pendiente.De(nameof(LibroReservas));
    public ResultadoOperacion Liquidar(MsjLiquidacion liquidacion) => throw Pendiente.De(nameof(LibroReservas));
    public void RearmarPlazos() => throw Pendiente.De(nameof(LibroReservas));

    // --- ILeasesDePueblo ---
    public IReadOnlyList<FichaLeasePueblo> LeasesDePueblo => throw Pendiente.De(nameof(LibroReservas));
    public IdJugador TitularDe(string objeto) => throw Pendiente.De(nameof(LibroReservas));
    public ResultadoLeasePueblo PedirLeasePueblo(IdJugador titular, string objeto) => throw Pendiente.De(nameof(LibroReservas));
    public bool RenovarLeasePueblo(IdLease lease, IdJugador titular) => throw Pendiente.De(nameof(LibroReservas));
    public ResultadoOperacion LiberarLeasePueblo(IdLease lease, MotivoLiberacion motivo) => throw Pendiente.De(nameof(LibroReservas));
    public IReadOnlyList<IdLease> ExpirarLeasesDePuebloVencidos() => throw Pendiente.De(nameof(LibroReservas));
    public bool AccionGlobalPosible(out string impedimento) => throw Pendiente.De(nameof(LibroReservas));

    // --- ICajaDeDepositos ---
    public IReadOnlyList<CantidadDivisa> Fondo => throw Pendiente.De(nameof(LibroReservas));
    public IReadOnlyList<FichaDeposito> Depositos => throw Pendiente.De(nameof(LibroReservas));
    public long Disponible(string divisa, IdJugador para) => throw Pendiente.De(nameof(LibroReservas));
    public ResultadoOperacion FijarFondo(IReadOnlyList<CantidadDivisa> fondo) => throw Pendiente.De(nameof(LibroReservas));
    public ResultadoDeposito PedirDeposito(IdJugador titular, IReadOnlyList<CantidadDivisa> divisas) => throw Pendiente.De(nameof(LibroReservas));
    public bool RenovarDeposito(IdDeposito deposito, IdJugador titular) => throw Pendiente.De(nameof(LibroReservas));

    public ResultadoOperacion CerrarDeposito(IdDeposito deposito, IReadOnlyList<CantidadDivisa> gastadoReal) =>
        throw Pendiente.De(nameof(LibroReservas));

    public IReadOnlyList<IdDeposito> ExpirarDepositosVencidos() => throw Pendiente.De(nameof(LibroReservas));
}

/// <summary>
/// Comprobaciones puras sobre una instantanea RECIBIDA (lo que hace cada demonio con cada ROSTER_SNAPSHOT).
/// </summary>
public static class VerificadorDePlantel
{
    /// <summary>I1 sobre una instantanea: ningun uid repetido, y coherencia entre estado, sesion y lease de cada
    /// entrada (RESERVADO lleva lease y sesion; EN_EXPEDICION y LIQUIDANDO llevan sesion; LIBRE y MUERTO, nada).
    /// Lista vacia = bien.</summary>
    public static IReadOnlyList<ViolacionInvariante> Comprobar(MsjInstantaneaPlantel instantanea) =>
        throw Pendiente.De(nameof(VerificadorDePlantel));
}

/// <summary>
/// La cara de red del libro: implementa <see cref="IServicioReservas"/>. Atiende los mensajes del grupo 0x1
/// (menos PRESENCE) y los de leases y depositos del 0x2. En el Guardian traduce peticiones a ordenes del libro y
/// contesta; en todos ofrece la API de cliente (con renovacion automatica) y guarda la ultima instantanea.
/// </summary>
public sealed class ServicioReservas : IServicioReservas
{
    public ServicioReservas(LibroReservas libro, IMensajeria mensajeria, IBucle bucle, Tiempos tiempos, IRegistro registro)
    {
        Libro = libro;
        Mensajeria = mensajeria;
        Bucle = bucle;
        Tiempos = tiempos;
        Registro = registro;
    }

    internal LibroReservas Libro { get; }
    internal IMensajeria Mensajeria { get; }
    internal IBucle Bucle { get; }
    internal Tiempos Tiempos { get; }
    internal IRegistro Registro { get; }

    public IReadOnlyCollection<TipoMensaje> TiposAtendidos => throw Pendiente.De(nameof(ServicioReservas));
    public void Atender(IdJugador origen, IMensaje mensaje) => throw Pendiente.De(nameof(ServicioReservas));

    public void PedirReserva(IdSesion sesion, IReadOnlyList<UidHeroe> heroes, IReadOnlyList<RefBaratija> baratijas,
        Action<ResultadoReserva> alResolver) => throw Pendiente.De(nameof(ServicioReservas));

    public void SoltarReserva(IdLease lease) => throw Pendiente.De(nameof(ServicioReservas));
    public void PedirLeasePueblo(string objeto, Action<ResultadoLeasePueblo> alResolver) => throw Pendiente.De(nameof(ServicioReservas));
    public void SoltarLeasePueblo(IdLease lease) => throw Pendiente.De(nameof(ServicioReservas));

    public void PedirDeposito(IReadOnlyList<CantidadDivisa> divisas, Action<ResultadoDeposito> alResolver) =>
        throw Pendiente.De(nameof(ServicioReservas));

    public void CerrarDeposito(IdDeposito deposito, IReadOnlyList<CantidadDivisa> gastadoReal) => throw Pendiente.De(nameof(ServicioReservas));

    public event Action<IdLease, MotivoLiberacion>? AlPerderLease
    {
        add => throw Pendiente.De(nameof(ServicioReservas));
        remove => throw Pendiente.De(nameof(ServicioReservas));
    }

    public event Action<MsjInstantaneaPlantel>? AlCambiarPlantel
    {
        add => throw Pendiente.De(nameof(ServicioReservas));
        remove => throw Pendiente.De(nameof(ServicioReservas));
    }

    public void AlCambiarDeGuardian(bool soyGuardian) => throw Pendiente.De(nameof(ServicioReservas));
    public void AlPerderJugador(IdJugador jugador) => throw Pendiente.De(nameof(ServicioReservas));
    public void AlAdmitirJugador(IdJugador jugador) => throw Pendiente.De(nameof(ServicioReservas));
}
