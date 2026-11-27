using DDCoop.Red;

namespace DDCoop.Red.Pruebas;

/// <summary>
/// Prueba minima del esqueleto: sigue valiendo cuando el transporte este implementado. El implementador anade
/// aqui (o en ficheros nuevos) las pruebas del LEEME.md; SIEMPRE en 127.0.0.1 y con puerto 0.
/// </summary>
public class EsqueletoPruebas
{
    [Fact]
    public void TransporteTcp_cumple_el_contrato_y_se_construye_y_se_suelta_sin_abrir_nada()
    {
        Assert.True(typeof(ITransporte).IsAssignableFrom(typeof(TransporteTcp)));
        using var transporte = new TransporteTcp(new BucleManual(), new RegistroEnMemoria());
        Assert.Same(RegistroDeMensajes.Predeterminado, transporte.Mensajes);
        Assert.Equal(LimitesProtocolo.PorDefecto, transporte.Opciones.Limites);
    }
}
