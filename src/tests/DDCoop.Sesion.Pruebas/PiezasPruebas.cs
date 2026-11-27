using DDCoop.Sesion;
using static DDCoop.Sesion.Pruebas.Montaje;

namespace DDCoop.Sesion.Pruebas;

/// <summary>Las piezas de la sesion que se prueban solas: el registro en memoria, la maquina de miembros y la memoria en disco.</summary>
public class PiezasPruebas
{
    private static (DiarioVolatil Diario, MaquinaDePega Pega, MaquinaDeMiembros Miembros) Registro(bool guardian)
    {
        var diario = new DiarioVolatil(new RelojManual());
        var pega = new MaquinaDePega();
        var miembros = new MaquinaDeMiembros();
        diario.Registrar(pega);
        diario.Registrar(miembros);
        diario.Recuperar();
        diario.FijarPapel(guardian, new Termino(1));
        return (diario, pega, miembros);
    }

    [Fact]
    public void El_registro_en_memoria_numera_sin_huecos_y_el_seguidor_solo_acepta_la_siguiente()
    {
        var (g, pegaG, _) = Registro(guardian: true);
        var (s, pegaS, _) = Registro(guardian: false);
        var anotadas = new List<EntradaDiario>();
        g.AlAnotar += anotadas.Add;
        Assert.Equal((0ul, Termino.Cero, true, false), (g.UltimoIndice, g.TerminoUltimaEntrada, g.PuedeProponer, s.PuedeProponer));

        for (var i = 1; i <= 5; i++) Assert.Equal((ulong)i, g.Proponer(MaquinaDePega.Tipo, MaquinaDePega.Datos("e" + i)));
        g.FijarPapel(true, new Termino(2));
        g.Proponer(MaquinaDePega.Tipo, MaquinaDePega.Datos("e6"));
        Assert.Equal(new[] { "1:e1", "2:e2", "3:e3", "4:e4", "5:e5", "6:e6" }, pegaG.Aplicadas);
        Assert.Equal(Enumerable.Range(1, 6).Select(i => (ulong)i), anotadas.Select(e => e.Indice));
        Assert.Equal((6ul, new Termino(2), new Termino(1), new Termino(2)), (g.UltimoIndice, g.TerminoUltimaEntrada, g.TerminoDe(5)!.Value, g.TerminoDe(6)!.Value));
        Assert.Null(g.TerminoDe(0));
        Assert.Null(g.TerminoDe(7));
        Assert.Equal(new ulong[] { 3, 4 }, g.Leer(3, 2).Select(e => e.Indice));
        Assert.Empty(g.Leer(7, 10));
        Assert.Empty(g.Leer(0, 10));

        // Seguidor: fuera de orden no entra (y no cambia nada); en orden, si.
        Assert.Throws<InvalidOperationException>(() => s.Proponer(MaquinaDePega.Tipo, []));
        Assert.False(s.AplicarReplica(anotadas[1]));
        Assert.Empty(pegaS.Aplicadas);
        foreach (var e in anotadas) Assert.True(s.AplicarReplica(e));
        Assert.False(s.AplicarReplica(anotadas[5])); // repetida
        Assert.Equal(pegaG.Aplicadas, pegaS.Aplicadas);
        Assert.Equal((g.UltimoIndice, g.TerminoUltimaEntrada), (s.UltimoIndice, s.TerminoUltimaEntrada));

        // Sin maquina que la atienda: proponerla es un error del que llama; replicada, se guarda sin aplicar.
        var huerfana = new TipoEntradaDiario(0x55, 1);
        Assert.Throws<InvalidOperationException>(() => g.Proponer(huerfana, []));
        Assert.Equal(6ul, g.UltimoIndice);
        Assert.True(s.AplicarReplica(new EntradaDiario(7, new Termino(2), huerfana, 0, new byte[] { 1, 2 })));
        Assert.Equal((7ul, 1), (s.UltimoIndice, s.EntradasSinMaquina));
        Assert.Throws<InvalidOperationException>(() => g.Registrar(new MaquinaDePega())); // cada maquina, una vez
    }

    [Fact]
    public void Compactar_e_instantanea_dejan_a_otro_registro_en_el_mismo_estado()
    {
        var (g, pegaG, miembrosG) = Registro(guardian: true);
        var coven = new IdCoven(Guid.NewGuid());
        g.Proponer(MaquinaDeMiembros.TipoPartida, MaquinaDeMiembros.DatosDePartida(coven, "Partida"));
        g.Proponer(MaquinaDeMiembros.TipoAlta, MaquinaDeMiembros.DatosDeAlta(J1, "Ana"));
        g.Proponer(MaquinaDePega.Tipo, MaquinaDePega.Datos("x"));
        g.Compactar();
        Assert.Equal((3ul, new Termino(1)), (g.UltimoIndice, g.TerminoUltimaEntrada));
        Assert.Empty(g.Leer(1, 10)); // compactado: ya no se sirve entrada a entrada
        Assert.Null(g.TerminoDe(3));
        g.Proponer(MaquinaDeMiembros.TipoAlta, MaquinaDeMiembros.DatosDeAlta(J2, "Beto"));
        Assert.Equal(4ul, Assert.Single(g.Leer(4, 10)).Indice);

        var (s, pegaS, miembrosS) = Registro(guardian: false);
        s.AplicarReplica(new EntradaDiario(1, new Termino(1), MaquinaDePega.Tipo, 0, MaquinaDePega.Datos("lo suyo, que se pierde")));
        s.AdoptarInstantanea(g.UltimoIndice, g.TerminoUltimaEntrada, g.EmpaquetarInstantanea());
        Assert.Equal((4ul, new Termino(1)), (s.UltimoIndice, s.TerminoUltimaEntrada));
        Assert.Equal(pegaG.Aplicadas, pegaS.Aplicadas);
        Assert.Equal((coven, "Partida"), (miembrosS.Coven, miembrosS.NombreCoven));
        Assert.Equal(miembrosG.Miembros, miembrosS.Miembros);

        // Una instantanea que no se entiende no cambia nada.
        Assert.Throws<ProtocoloException>(() => s.AdoptarInstantanea(99, new Termino(9), new byte[] { 7, 7, 7 }));
        Assert.Equal(4ul, s.UltimoIndice);
        Assert.Equal(2, miembrosS.Miembros.Count);
    }

    [Fact]
    public void La_maquina_de_miembros_no_se_queda_a_medias_con_una_entrada_ilegible()
    {
        var m = new MaquinaDeMiembros();
        var cambios = 0;
        m.AlCambiar += () => cambios++;
        Assert.Equal(MaquinasDelDiario.Sesion, m.IdMaquina);
        var coven = new IdCoven(Guid.NewGuid());
        m.Aplicar(new EntradaDiario(1, new Termino(1), MaquinaDeMiembros.TipoPartida, 0, MaquinaDeMiembros.DatosDePartida(coven, "烈阳 Partida ")));
        m.Aplicar(new EntradaDiario(2, new Termino(1), MaquinaDeMiembros.TipoAlta, 0, MaquinaDeMiembros.DatosDeAlta(J2, "Beto")));
        m.Aplicar(new EntradaDiario(3, new Termino(1), MaquinaDeMiembros.TipoAlta, 0, MaquinaDeMiembros.DatosDeAlta(J1, "Ana")));
        m.Aplicar(new EntradaDiario(4, new Termino(1), MaquinaDeMiembros.TipoAlta, 0, MaquinaDeMiembros.DatosDeAlta(J2, "Beto II"))); // cambio de nombre
        m.Aplicar(new EntradaDiario(5, new Termino(1), new TipoEntradaDiario(MaquinasDelDiario.Sesion, 0x77), 0, new byte[] { 1 })); // del futuro: se ignora
        Assert.Equal(4, cambios);
        Assert.Equal((coven, "烈阳 Partida "), (m.Coven, m.NombreCoven));
        Assert.Equal(new[] { (J1, "Ana"), (J2, "Beto II") }, m.Miembros.Select(p => (p.Key, p.Value)));

        // Cortada, o con bytes de sobra: lanza y NO cambia nada.
        var buena = MaquinaDeMiembros.DatosDePartida(new IdCoven(Guid.NewGuid()), "otra");
        Assert.Throws<ProtocoloException>(() => m.Aplicar(new EntradaDiario(6, new Termino(1), MaquinaDeMiembros.TipoPartida, 0, buena.AsMemory(0, 17))));
        Assert.Throws<ProtocoloException>(() => m.Aplicar(new EntradaDiario(6, new Termino(1), MaquinaDeMiembros.TipoAlta, 0, (byte[])[.. MaquinaDeMiembros.DatosDeAlta(J3, "Caro"), 0])));
        Assert.Equal((coven, 2, 4), (m.Coven, m.Miembros.Count, cambios));

        // Instantanea: ida y vuelta, y vacia = estado inicial.
        var otra = new MaquinaDeMiembros();
        otra.RestaurarInstantanea(m.TomarInstantanea());
        Assert.Equal((m.Coven, m.NombreCoven), (otra.Coven, otra.NombreCoven));
        Assert.Equal(m.Miembros, otra.Miembros);
        Assert.Equal(m.TomarInstantanea(), otra.TomarInstantanea());
        Assert.Throws<ProtocoloException>(() => otra.RestaurarInstantanea(new byte[] { 9 }));
        Assert.Equal(2, otra.Miembros.Count);
        otra.RestaurarInstantanea([]);
        Assert.True(otra.Coven.EsNinguno);
        Assert.Empty(otra.Miembros);
    }

    [Fact]
    public void La_memoria_de_sesion_guarda_y_recupera_la_identidad_sin_perder_la_version_anterior()
    {
        var registro = new RegistroEnMemoria();
        var carpeta = Path.Combine(DatosDePruebas.CarpetaTemporal("memoria"), "datos");
        var memoria = new MemoriaDeSesion(carpeta, registro);
        memoria.Cargar();
        Assert.False(Directory.Exists(carpeta)); // cargar de donde no hay nada no crea nada
        Assert.True(memoria.Yo.EsNinguno && memoria.Coven.EsNinguno);
        Assert.Equal((Termino.Cero, "", 0), (memoria.MayorTerminoVisto, memoria.NombreCoven, memoria.Directorio.Count));

        var coven = new IdCoven(Guid.NewGuid());
        memoria.GuardarIdentidad(J2, coven, "La partida «ñ»");
        memoria.GuardarTermino(new Termino(5));
        memoria.GuardarTermino(new Termino(3)); // solo sube
        memoria.GuardarDirectorio(
        [
            new EntradaDirectorio(J2, "Beto", "", 0, true), new EntradaDirectorio(J1, "Ana", "10.1.2.3", 34333, true),
            new EntradaDirectorio(IdJugador.Ninguno, "nadie", "", 0, false),
        ]);

        var otra = new MemoriaDeSesion(carpeta, registro);
        otra.Cargar();
        Assert.Equal((J2, coven, "La partida «ñ»", new Termino(5)), (otra.Yo, otra.Coven, otra.NombreCoven, otra.MayorTerminoVisto));
        Assert.Equal(new[] { (J1, "Ana", "10.1.2.3", (ushort)34333, false), (J2, "Beto", "", (ushort)0, false) },
            otra.Directorio.Select(d => (d.Jugador, d.Nombre, d.Host, d.Puerto, d.Conectado)));
        Assert.True(File.Exists(otra.Ruta + ".bak")); // la escritura anterior sigue ahi
        Assert.Empty(Directory.GetFiles(carpeta, "*.tmp"));

        // Guardar lo mismo no reescribe el fichero.
        var fecha = File.GetLastWriteTimeUtc(otra.Ruta);
        otra.GuardarIdentidad(J2, coven, "La partida «ñ»");
        otra.GuardarTermino(new Termino(5));
        otra.GuardarDirectorio(otra.Directorio);
        Assert.Equal(fecha, File.GetLastWriteTimeUtc(otra.Ruta));

        // Un fichero ilegible se APARTA (no se pisa) y se empieza de cero.
        File.WriteAllText(otra.Ruta, "{ esto no es json");
        var rota = new MemoriaDeSesion(carpeta, registro);
        rota.Cargar();
        Assert.True(rota.Yo.EsNinguno);
        Assert.True(registro.Hay("MEMORIA_ILEGIBLE"));
        Assert.False(File.Exists(rota.Ruta));
        Assert.Equal("{ esto no es json", File.ReadAllText(Assert.Single(Directory.GetFiles(carpeta, "sesion.json.ilegible-*"))));

        // Sin carpeta de datos: vive solo en memoria.
        var volatil = new MemoriaDeSesion("", registro);
        volatil.Cargar();
        volatil.GuardarIdentidad(J3, coven, "x");
        Assert.Equal(J3, volatil.Yo);
    }
}
