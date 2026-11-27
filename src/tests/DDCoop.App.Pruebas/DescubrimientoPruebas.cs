using System.Diagnostics;
using System.Net;
using DDCoop.App.Logica;

namespace DDCoop.App.Pruebas;

/// <summary>
/// Descubrimiento de partidas por UDP: formato del anuncio, código corto, y la vuelta ANUNCIAR -> BUSCAR en el bucle
/// (127.0.0.1), sin tocar el cortafuegos (nunca se escucha en 0.0.0.0 en las pruebas).
/// </summary>
public class DescubrimientoPruebas
{
    [Fact]
    public void Serializar_y_analizar_da_la_vuelta()
    {
        var a = new AnuncioDePartida("idabc", "Ana", "La de Ana", 2, 4, "10.147.17.5:34333", "1.0", "sin juego");
        var b = Descubrimiento.Analizar(Descubrimiento.Serializar(a))!;
        Assert.Equal("idabc", b.IdAnfitrion);
        Assert.Equal("Ana", b.NombreAnfitrion);
        Assert.Equal("La de Ana", b.NombrePartida);
        Assert.Equal(2, b.Jugadores);
        Assert.Equal(4, b.MaxJugadores);
        Assert.Equal("10.147.17.5:34333", b.Direccion);
        Assert.Equal("sin juego", b.Juego);
    }

    [Fact]
    public void Un_paquete_cualquiera_o_de_otra_version_no_es_un_anuncio()
    {
        Assert.Null(Descubrimiento.Analizar(System.Text.Encoding.UTF8.GetBytes("hola mundo")));
        Assert.Null(Descubrimiento.Analizar([1, 2, 3, 0xFF]));
        Assert.Null(Descubrimiento.Analizar(System.Text.Encoding.UTF8.GetBytes("DDCOOP-DESCUBRIR\u001fv=99\u001fdir=1.2.3.4:5")));
    }

    [Fact]
    public void Sin_direccion_usa_la_ip_de_donde_llego_con_el_puerto_por_defecto()
    {
        var datos = System.Text.Encoding.UTF8.GetBytes("DDCOOP-DESCUBRIR\u001fv=1\u001fanf=Ana");
        var a = Descubrimiento.Analizar(datos, IPAddress.Parse("10.147.17.9"))!;
        Assert.Equal($"10.147.17.9:{Puertos.PorDefecto}", a.Direccion);
    }

    [Theory]
    [InlineData("127.0.0.1:34333")]
    [InlineData("10.147.17.5:34333")]
    [InlineData("192.168.1.20:1")]
    [InlineData("255.255.255.255:65535")]
    public void Codigo_corto_da_la_vuelta(string dir)
    {
        var codigo = CodigoCorto.Empaquetar(dir)!;
        Assert.Matches("^[0-9A-Z]{10}$", codigo);
        Assert.Equal(dir, CodigoCorto.Desempaquetar(codigo));
    }

    [Fact]
    public void Codigo_corto_tolera_minusculas_y_letras_confusas_y_rechaza_lo_que_no_vale()
    {
        var codigo = CodigoCorto.Empaquetar("10.147.17.5:34333")!;
        Assert.Equal("10.147.17.5:34333", CodigoCorto.Desempaquetar(codigo.ToLowerInvariant()));
        Assert.Null(CodigoCorto.Empaquetar("no-es-ip"));
        Assert.Null(CodigoCorto.Empaquetar("mipc:34333"));   // un nombre de equipo no cabe en el código
        Assert.Null(CodigoCorto.Desempaquetar("!!!"));
        Assert.Null(CodigoCorto.Desempaquetar(""));
    }

    [Fact]
    public void ADireccion_acepta_ip_puerto_o_codigo()
    {
        Assert.Equal("10.147.17.5:34333", CodigoCorto.ADireccion("  10.147.17.5:34333 "));
        Assert.Equal("mipc:34333", CodigoCorto.ADireccion("mipc:34333"));
        var codigo = CodigoCorto.Empaquetar("10.147.17.5:34333")!;
        Assert.Equal("10.147.17.5:34333", CodigoCorto.ADireccion(codigo));
        Assert.Null(CodigoCorto.ADireccion("ni idea"));
    }

    [Fact]
    public void Anunciar_en_el_bucle_lo_ve_el_buscador()
    {
        // Buscador en 127.0.0.1 con puerto efímero (nunca 0.0.0.0): el anunciador le manda a ESE puerto.
        using var buscador = new BuscadorDePartidas(IPAddress.Loopback, puerto: 0, caducidad: TimeSpan.FromSeconds(30));
        var destino = new IPEndPoint(IPAddress.Loopback, buscador.PuertoLocal);
        using var anunciador = new AnunciadorDePartida([destino], difusion: false, bindLocal: IPAddress.Loopback, intervalo: TimeSpan.FromMilliseconds(100));
        anunciador.Anunciar(new AnuncioDePartida("id1", "Ana", "La de Ana", 2, 4, "127.0.0.1:34333", "1.0", "sin juego"));

        var reloj = Stopwatch.StartNew();
        IReadOnlyList<AnuncioDePartida> vistas = [];
        while (reloj.Elapsed < TimeSpan.FromSeconds(5) && vistas.Count == 0)
        {
            anunciador.Latir();
            Thread.Sleep(50);
            vistas = buscador.Partidas();
        }

        Assert.Single(vistas);
        Assert.Equal("La de Ana", vistas[0].NombrePartida);
        Assert.Equal("127.0.0.1:34333", vistas[0].Direccion);
        Assert.Equal(2, vistas[0].Jugadores);
    }

    [Fact]
    public void El_buscador_caduca_lo_que_deja_de_anunciarse()
    {
        var ahora = DateTimeOffset.Now;
        using var buscador = new BuscadorDePartidas(IPAddress.Loopback, puerto: 0, caducidad: TimeSpan.FromSeconds(5), reloj: () => ahora);
        var destino = new IPEndPoint(IPAddress.Loopback, buscador.PuertoLocal);
        using var anunciador = new AnunciadorDePartida([destino], difusion: false, bindLocal: IPAddress.Loopback);
        anunciador.Anunciar(new AnuncioDePartida("id1", "Ana", "", 1, 4, "127.0.0.1:34333", "1.0", "sin juego"));

        var reloj = Stopwatch.StartNew();
        while (reloj.Elapsed < TimeSpan.FromSeconds(5) && buscador.Partidas().Count == 0)
        {
            anunciador.Latir();
            Thread.Sleep(30);
        }

        Assert.Single(buscador.Partidas());
        ahora = ahora.AddSeconds(10); // el reloj de prueba salta: el anuncio caduca
        Assert.Empty(buscador.Partidas());
    }

    [Fact]
    public void El_anfitrion_anuncia_mientras_la_sala_esta_abierta_y_no_embarcada()
    {
        var hostListo = new VistaDeLaSala { Modo = "anfitrion", Fase = FaseDeSala.EnSala, Escuchando = "10.147.17.5:34333" };
        Assert.True(GestorDeDescubrimiento.DebeAnunciar(hostListo));
        Assert.False(GestorDeDescubrimiento.DebeAnunciar(hostListo with { ExpedicionAbierta = true }));  // al embarcar, se calla
        Assert.False(GestorDeDescubrimiento.DebeAnunciar(hostListo with { MisionTerminada = true }));
        Assert.False(GestorDeDescubrimiento.DebeAnunciar(hostListo with { Escuchando = "" }));            // aún no escucha
        Assert.False(GestorDeDescubrimiento.DebeAnunciar(new VistaDeLaSala { Modo = "unirse", Fase = FaseDeSala.EnSala, Escuchando = "x:1" })); // un invitado no anuncia
    }

    [Fact]
    public void El_anuncio_sale_de_la_vista()
    {
        var e = new EstadoDeLaSala();
        var v = e.Vista;
        foreach (var l in Grabado.AnaAnfitrion) v = e.Aplicar(LineaEvt.Leer(l)!);
        var anuncio = GestorDeDescubrimiento.Desde(v, "idX", "Ana", "La de Ana", 4, "1.0");
        Assert.Equal("Ana", anuncio.NombreAnfitrion);
        Assert.Equal("La de Ana", anuncio.NombrePartida);
        Assert.Equal(2, anuncio.Jugadores);       // Ana y Beto conectados
        Assert.Equal(4, anuncio.MaxJugadores);
        Assert.Equal("127.0.0.1:58613", anuncio.Direccion);
    }
}
