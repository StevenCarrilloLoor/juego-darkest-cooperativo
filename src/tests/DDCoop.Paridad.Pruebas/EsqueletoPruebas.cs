using DDCoop.Paridad;
using DDModManager.Core.LoadOrder;

namespace DDCoop.Paridad.Pruebas;

/// <summary>
/// Pruebas minimas del esqueleto: siguen valiendo cuando la paridad este implementada. La segunda comprueba que
/// el servicio de orden de carga del Gestor (binario) lee la partida de laboratorio copiada en tests\datos.
/// </summary>
public class EsqueletoPruebas
{
    [Fact]
    public void CalculadorDeParidad_cumple_el_contrato()
    {
        Assert.True(typeof(IParidad).IsAssignableFrom(typeof(CalculadorDeParidad)));
        Assert.NotNull(new CalculadorDeParidad(new RegistroEnMemoria()));
    }

    [Fact]
    public void La_partida_de_prueba_se_lee_con_el_orden_de_carga_del_gestor()
    {
        var perfil = DatosDePruebas.Perfil(typeof(EsqueletoPruebas).Assembly, "pueblo-semana1");
        Assert.False(LoadOrderService.IsUnwrittenSeed(perfil));
        var documento = LoadOrderService.Read(perfil);
        Assert.True(documento.RoundTripVerified);
        Assert.Empty(documento.ActiveOrder); // la partida de laboratorio no tiene mods
        Assert.Empty(documento.KnownOrder);
    }
}
