using System.Runtime.CompilerServices;

namespace DDCoop.Sesion;

// LO QUE QUEDA EN ESQUELETO de DDCoop.Sesion tras el paquete D1 (docs\DISENO-DEMONIO.md, seccion «Sesion»).
// Hecho en D1, cada uno en su fichero: ServicioSesion (saludo, presencia y mensajeria con Guardian FIJO),
// DiarioVolatil (el registro ordenado, en memoria), MaquinaDeMiembros y MemoriaDeSesion.
// Lo de aqui abajo es del hito H7 (paquete P7): el diario DURABLE y la ELECCION de Guardian. Se dejan las clases
// y sus firmas tal como las previo el arquitecto. El original de este fichero esta en
// respaldos\d1-20261005\src\DDCoop.Sesion\Esqueleto.cs.

internal static class Pendiente
{
    public static NotImplementedException De(string clase, [CallerMemberName] string miembro = "") =>
        new($"{clase}.{miembro}: pendiente de implementar (hito H7: ver docs\\DISENO-DEMONIO.md, «Que queda fuera»).");
}

/// <summary>
/// SIN IMPLEMENTAR (H7). El diario durable (WAL) en disco: implementaria <see cref="IDiarioReplicado"/>. Una
/// carpeta por demonio. Mientras no exista, el demonio usa <see cref="DiarioVolatil"/>.
/// </summary>
public sealed class DiarioEnDisco : IDiarioReplicado, IDisposable
{
    /// <param name="carpeta">Carpeta propia del diario (se crea si no existe). Nunca se borra nada de ella.</param>
    /// <param name="sincrono">True = cada entrada llega al disco fisico antes de que <c>Proponer</c> vuelva.</param>
    /// <param name="entradasPorInstantanea">Cada cuantas entradas se compacta solo.</param>
    public DiarioEnDisco(string carpeta, IReloj reloj, IRegistro registro, bool sincrono = true, int entradasPorInstantanea = 2000)
    {
        Carpeta = carpeta;
        Reloj = reloj;
        Registro = registro;
        Sincrono = sincrono;
        EntradasPorInstantanea = entradasPorInstantanea;
    }

    internal string Carpeta { get; }
    internal IReloj Reloj { get; }
    internal IRegistro Registro { get; }
    internal bool Sincrono { get; }
    internal int EntradasPorInstantanea { get; }

    public ulong UltimoIndice => throw Pendiente.De(nameof(DiarioEnDisco));
    public Termino TerminoUltimaEntrada => throw Pendiente.De(nameof(DiarioEnDisco));
    public bool PuedeProponer => throw Pendiente.De(nameof(DiarioEnDisco));

    public event Action<EntradaDiario>? AlAnotar
    {
        add => throw Pendiente.De(nameof(DiarioEnDisco));
        remove => throw Pendiente.De(nameof(DiarioEnDisco));
    }

    public void Registrar(IMaquinaDeEstados maquina) => throw Pendiente.De(nameof(DiarioEnDisco));
    public ResultadoRecuperacion Recuperar() => throw Pendiente.De(nameof(DiarioEnDisco));
    public ulong Proponer(TipoEntradaDiario tipo, ReadOnlySpan<byte> datos) => throw Pendiente.De(nameof(DiarioEnDisco));
    public IReadOnlyList<EntradaDiario> Leer(ulong desdeIndice, int maximo) => throw Pendiente.De(nameof(DiarioEnDisco));
    public Termino? TerminoDe(ulong indice) => throw Pendiente.De(nameof(DiarioEnDisco));
    public void Compactar() => throw Pendiente.De(nameof(DiarioEnDisco));
    public void FijarPapel(bool puedeProponer, Termino termino) => throw Pendiente.De(nameof(DiarioEnDisco));
    public bool AplicarReplica(EntradaDiario entrada) => throw Pendiente.De(nameof(DiarioEnDisco));
    public byte[] EmpaquetarInstantanea() => throw Pendiente.De(nameof(DiarioEnDisco));

    public void AdoptarInstantanea(ulong indice, Termino termino, ReadOnlySpan<byte> datos) =>
        throw Pendiente.De(nameof(DiarioEnDisco));

    /// <summary>Cierra los ficheros. Debe poder llamarse sin haber abierto nada (hoy no hace nada).</summary>
    public void Dispose()
    {
    }
}

/// <summary>
/// SIN IMPLEMENTAR (H7). Regla de la eleccion, como funciones puras: «id mas bajo vivo gana, termino monotono,
/// sin desalojo». En D1 el Guardian es FIJO (el anfitrion) y nadie llama a esto.
/// </summary>
public static class EleccionDeGuardian
{
    /// <summary>El candidato: el id mas bajo de <paramref name="miembros"/> que no este en <paramref name="descartados"/>
    /// (caidos en esta eleccion). <c>Ninguno</c> si no queda nadie.</summary>
    public static IdJugador Candidato(IEnumerable<IdJugador> miembros, IReadOnlySet<IdJugador> descartados) =>
        throw Pendiente.De(nameof(EleccionDeGuardian));

    /// <summary>Entre dos Guardianes que se encuentran, cual sigue: el de termino MAYOR; a igual termino, el de id
    /// MENOR. Devuelve true si gana el primero.</summary>
    public static bool GanaElPrimero(IdJugador a, Termino terminoA, IdJugador b, Termino terminoB) =>
        throw Pendiente.De(nameof(EleccionDeGuardian));

    /// <summary>Termino con el que se anuncia un candidato: el mayor de los vistos (propio y de los votos) + 1.</summary>
    public static Termino TerminoDeAnuncio(Termino mayorVisto, IEnumerable<Termino> propuestos) =>
        throw Pendiente.De(nameof(EleccionDeGuardian));
}
