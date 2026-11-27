using System.Runtime.CompilerServices;

namespace DDCoop.Blobs;

// LO QUE QUEDA EN ESQUELETO de DDCoop.Blobs tras el paquete D1 (docs\DISENO-DEMONIO.md, seccion «Blobs»).
// Hecho en D1, cada uno en su fichero: AlmacenBlobsEnDisco, TransferenciaDeBlobs y EmpaquetadorDePerfil (el blob
// de PERFIL COMPLETO, que es el primitivo de ARQUITECTURA-v2 3.6). El original de este fichero, con las cuatro
// clases en esqueleto, esta en respaldos\d1-20261005\src\DDCoop.Blobs\Esqueleto.cs.

internal static class Pendiente
{
    public static NotImplementedException De(string clase, [CallerMemberName] string miembro = "") =>
        new($"{clase}.{miembro}: pendiente de implementar (fuera del paquete D1: ver docs\\DISENO-DEMONIO.md, «Que queda fuera»).");
}

/// <summary>
/// SIN IMPLEMENTAR (no es de D1). Blob de incursion PODADO con el codec DSON de DDModManager.Core: implementaria
/// <see cref="IEmpaquetadorIncursion"/>. Era el primitivo de la arquitectura v1 (3.4); la v2 trasplanta el perfil
/// ENTERO (<see cref="EmpaquetadorDePerfil"/>), que es lo que el laboratorio ha medido que el juego adopta. Se
/// deja el contrato y esta clase por si «traigo mis heroes» (experimento E10) lo necesita.
/// </summary>
public sealed class EmpaquetadorIncursion : IEmpaquetadorIncursion
{
    public EmpaquetadorIncursion(IReloj reloj, IRegistro registro)
    {
        Reloj = reloj;
        Registro = registro;
    }

    internal IReloj Reloj { get; }
    internal IRegistro Registro { get; }

    public ResultadoEmpaquetado Empaquetar(string carpetaPerfil, IdSesion sesion, IReadOnlyList<UidHeroe> heroes) =>
        throw Pendiente.De(nameof(EmpaquetadorIncursion));

    public ResultadoDesempaquetado Desempaquetar(ReadOnlySpan<byte> blob) => throw Pendiente.De(nameof(EmpaquetadorIncursion));

    public ResultadoInstalacion Instalar(ContenidoBlobIncursion contenido, string carpetaPerfilDestino) =>
        throw Pendiente.De(nameof(EmpaquetadorIncursion));
}
