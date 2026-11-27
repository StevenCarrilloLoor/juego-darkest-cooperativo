using DDCoop.Reservas;

namespace DDCoop.Reservas.Pruebas;

/// <summary>
/// Prueba minima del esqueleto: sigue valiendo cuando el libro este implementado. Ensena como se monta el libro
/// sobre el diario en memoria y el servicio sobre la estrella en memoria (Guardian + clientes sin sesion).
/// </summary>
public class EsqueletoPruebas
{
    [Fact]
    public void Las_clases_previstas_cumplen_sus_contratos()
    {
        foreach (var contrato in new[] { typeof(ILibroReservas), typeof(ILeasesDePueblo), typeof(ICajaDeDepositos), typeof(IMaquinaDeEstados) })
            Assert.True(contrato.IsAssignableFrom(typeof(LibroReservas)), contrato.Name);
        Assert.True(typeof(IServicioReservas).IsAssignableFrom(typeof(ServicioReservas)));
        Assert.True(typeof(IManejadorDeMensajes).IsAssignableFrom(typeof(ServicioReservas)));
    }

    [Fact]
    public void El_libro_es_la_maquina_de_reservas_y_se_monta_sobre_los_dobles()
    {
        var bucle = new BucleManual();
        var registro = new RegistroEnMemoria(bucle.Reloj);
        var diario = new DiarioEnMemoria(bucle.Reloj);
        var libro = new LibroReservas(diario, bucle.Reloj, Tiempos.PorDefecto, registro);
        Assert.Equal(MaquinasDelDiario.Reservas, libro.IdMaquina);
        diario.Registrar(libro); // registrar no llama a la maquina: eso es de Recuperar y de Proponer

        var guardian = new IdJugador(1);
        var estrella = new EstrellaEnMemoria(bucle, guardian);
        var servicio = new ServicioReservas(libro, estrella.Unir(guardian), bucle, Tiempos.PorDefecto, registro);
        Assert.Same(libro, servicio.Libro);
    }
}
