using DDCoop.Sesion;

namespace DDCoop.Sesion.Pruebas;

/// <summary>
/// Prueba minima del esqueleto: sigue valiendo cuando la sesion este implementada. Ensena ademas como se monta
/// una sesion sobre los dobles del nucleo (red en memoria, bucle manual, diario en memoria, paridad de pega).
/// </summary>
public class EsqueletoPruebas
{
    [Fact]
    public void Las_clases_previstas_cumplen_sus_contratos()
    {
        Assert.True(typeof(ISesion).IsAssignableFrom(typeof(ServicioSesion)));
        Assert.True(typeof(IMensajeria).IsAssignableFrom(typeof(ServicioSesion)));
        Assert.True(typeof(IOyenteDeTransporte).IsAssignableFrom(typeof(ServicioSesion)));
        Assert.True(typeof(IDiarioReplicado).IsAssignableFrom(typeof(DiarioEnDisco)));
    }

    [Fact]
    public void Una_sesion_se_construye_sobre_los_dobles_sin_tocar_red_ni_disco()
    {
        var bucle = new BucleManual();
        var registro = new RegistroEnMemoria(bucle.Reloj);
        var red = new RedEnMemoria(bucle);
        var paridad = new ParidadDoble();
        var configuracion = new ConfiguracionDemonio
        {
            Modo = ModoDeArranque.Crear,
            NombreJugador = "Ana",
            Escucha = new PuntoFinal("a", ConstantesProtocolo.PuertoPorDefecto),
            CarpetaDeDatos = Path.Combine(Path.GetTempPath(), "ddcoop-pruebas", "sesion-no-se-crea"),
        };
        var sesion = new ServicioSesion(configuracion, bucle, red.Crear("a"), new DiarioEnMemoria(bucle.Reloj),
            new MemoriaDeSesion(configuracion.CarpetaDeDatos, registro), paridad, () => paridad.Manifiesto, registro);
        Assert.Same(configuracion, sesion.Configuracion);

        using var diario = new DiarioEnDisco(configuracion.CarpetaDeDatos, bucle.Reloj, registro);
        Assert.False(Directory.Exists(configuracion.CarpetaDeDatos)); // construir no crea nada: eso es de Recuperar
    }
}
