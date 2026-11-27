using DDCoop.Blobs;
using DDModManager.Core.Dson;

namespace DDCoop.Blobs.Pruebas;

/// <summary>
/// Pruebas minimas del esqueleto: siguen valiendo cuando los blobs esten implementados. La segunda comprueba
/// que las partidas de laboratorio copiadas en tests\datos estan y que el codec DSON (binario del Gestor) las
/// lee y las reescribe byte a byte: es el suelo sobre el que se construye el blob de incursion.
/// </summary>
public class EsqueletoPruebas
{
    [Fact]
    public void Las_clases_previstas_cumplen_sus_contratos_y_se_construyen_sin_tocar_el_disco()
    {
        Assert.True(typeof(IAlmacenBlobs).IsAssignableFrom(typeof(AlmacenBlobsEnDisco)));
        Assert.True(typeof(ITransferenciaDeBlobs).IsAssignableFrom(typeof(TransferenciaDeBlobs)));
        Assert.True(typeof(IEmpaquetadorIncursion).IsAssignableFrom(typeof(EmpaquetadorIncursion)));

        var bucle = new BucleManual();
        var registro = new RegistroEnMemoria(bucle.Reloj);
        var carpeta = Path.Combine(Path.GetTempPath(), "ddcoop-pruebas", "blobs-no-se-crea");
        var almacen = new AlmacenBlobsEnDisco(carpeta, bucle.Reloj, registro);
        var estrella = new EstrellaEnMemoria(bucle, new IdJugador(1));
        var transferencia = new TransferenciaDeBlobs(almacen, estrella.Unir(new IdJugador(1)), bucle, Tiempos.PorDefecto, registro);
        Assert.Equal(ConstantesProtocolo.TamTrozoBlob, transferencia.TamTrozo);
        Assert.NotNull(new EmpaquetadorIncursion(bucle.Reloj, registro));
        Assert.False(Directory.Exists(carpeta));
    }

    [Theory]
    [InlineData("pueblo-semana1", false)]
    [InlineData("ruinas-3-salas", true)]
    public void Las_partidas_de_prueba_estan_y_el_codec_dson_las_reescribe_identicas(string perfil, bool enIncursion)
    {
        var carpeta = DatosDePruebas.Perfil(typeof(EsqueletoPruebas).Assembly, perfil);
        Assert.Equal(enIncursion, File.Exists(Path.Combine(carpeta, "persist.raid.json")));
        Assert.Equal(enIncursion, File.Exists(Path.Combine(carpeta, "persist.map.json")));

        var binarios = 0;
        foreach (var fichero in Directory.GetFiles(carpeta, "persist.*.json"))
        {
            var bytes = File.ReadAllBytes(fichero);
            if (!DsonFile.LooksLikeDson(bytes)) continue; // el juego deja algunos en texto plano hasta que los guarda
            binarios++;
            Assert.True(DsonFile.Parse(bytes).Write().AsSpan().SequenceEqual(bytes), Path.GetFileName(fichero));
        }

        Assert.True(binarios >= 10, $"Solo {binarios} ficheros DSON en {perfil}.");
    }
}
