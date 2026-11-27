using System.Text;
using Xunit;

namespace DDCoop.Juego.Pruebas;

/// <summary>
/// RegistroDelJuego contra los registros REALES de las gemelas (solo lectura) y en seguimiento incremental de un
/// fichero que crece. Los recuentos deben ser los de guiones\comparar_trazas.py: 297 tiradas (Rules 253,
/// Battle 43, anonimo 1) y 182 sucesos de juego.
/// </summary>
public class RegistroPruebas
{
    [Fact]
    public void RecuentosIgualesAComparaTrazas_LogA()
    {
        var sucesos = RegistroDelJuego.AnalizarFichero(Rutas.LogA);
        int tiradas = sucesos.Count(s => s.EsTiradaDeAzar);
        var porGen = RegistroDelJuego.TiradasPorGenerador(sucesos);
        int juego = sucesos.Count(s => s.EsSucesoDeJuego);

        Assert.Equal(297, tiradas);
        Assert.Equal(253, porGen["Rules"]);
        Assert.Equal(43, porGen["Battle"]);
        Assert.Equal(1, porGen["-"]);
        Assert.Equal(182, juego);
    }

    [Fact]
    public void RecuentosIgualesEnLasDosGemelas()
    {
        var a = RegistroDelJuego.AnalizarFichero(Rutas.LogA);
        var b = RegistroDelJuego.AnalizarFichero(Rutas.LogB);
        Assert.Equal(a.Count(s => s.EsTiradaDeAzar), b.Count(s => s.EsTiradaDeAzar));
        Assert.Equal(a.Count(s => s.EsSucesoDeJuego), b.Count(s => s.EsSucesoDeJuego));
        Assert.Equal(297, b.Count(s => s.EsTiradaDeAzar));
        Assert.Equal(182, b.Count(s => s.EsSucesoDeJuego));
    }

    [Fact]
    public void ClasificaCadaTipoDeLineaConSusCampos()
    {
        Assert.Equal(TipoSuceso.TiradaAzar, RegistroDelJuego.Clasificar(
            "[.] PID: 50788 Name: Rules Random uniform: 0.0966165289 Seed: 207482415").Tipo);

        var est = RegistroDelJuego.Clasificar("[.] Battle: state change to bs_turn_do_skill, (from bs_turn_wait_to_do_skill). 50788");
        Assert.Equal(TipoSuceso.CambioEstadoCombate, est.Tipo);
        Assert.Equal("bs_turn_do_skill", est["a"]);
        Assert.Equal("bs_turn_wait_to_do_skill", est["de"]);

        var act = RegistroDelJuego.Clasificar(
            "[.] [CB] RERANK-POS guid=1 (crusader) spacingIndex=0 rank=0x1 pos=1 curX=780.0 -> targetX=780.0 tween=0");
        Assert.Equal(TipoSuceso.PosicionActor, act.Tipo);
        Assert.Equal("1", act["guid"]);
        Assert.Equal("crusader", act["clase"]);
        Assert.Equal("1", act["rango"]);
        Assert.Equal("780.0", act["x"]);

        var zona = RegistroDelJuego.Clasificar("[.] move to area 'rooG', tile 0");
        Assert.Equal(TipoSuceso.Zona, zona.Tipo);
        Assert.Equal("rooG", zona["zona"]);

        var ent = RegistroDelJuego.Clasificar("[.] DungeonController: m_IsInputActive=1");
        Assert.Equal(TipoSuceso.EntradaActiva, ent.Tipo);
        Assert.Equal("mazmorra", ent["donde"]);
        Assert.Equal("si", ent["activa"]);

        var muerte = RegistroDelJuego.Clasificar("[.] Actor with GUID 21 and name Chusma ósea death finish");
        Assert.Equal(TipoSuceso.MuerteActor, muerte.Tipo);
        Assert.Equal("21", muerte["guid"]);

        var enet = RegistroDelJuego.Clasificar("[.] ENET: Connection to 127.0.0.1:33333 succeeded.");
        Assert.Equal(TipoSuceso.Enet, enet.Tipo);

        var op = RegistroDelJuego.Clasificar("[.] option: randomseed");
        Assert.Equal(TipoSuceso.OpcionArranque, op.Tipo);
        Assert.Equal("randomseed", op["opcion"]);

        Assert.Equal(TipoSuceso.SemillaInicial, RegistroDelJuego.Clasificar("[.] Setting random seed: 12345 (0x3039)").Tipo);
        Assert.Equal(TipoSuceso.Otro, RegistroDelJuego.Clasificar("[.] algo que no reconocemos").Tipo);
    }

    [Fact]
    public void SeguimientoIncrementalConLineasAMedias()
    {
        string dir = Path.Combine(Path.GetTempPath(), "ddcoop-reg-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string ruta = Path.Combine(dir, "app.log");
        try
        {
            File.WriteAllText(ruta, "", new UTF8Encoding(false));
            using var seg = new RegistroDelJuego.Seguidor(ruta);

            // Dos lineas completas y una tercera a MEDIAS (sin salto).
            Anexar(ruta, "move to area 'corH', tile 5\r\nBattle!\r\nMoved onto area");
            var tanda1 = seg.LeerNuevos();
            Assert.Equal(2, tanda1.Count);
            Assert.Equal(TipoSuceso.Zona, tanda1[0].Tipo);
            Assert.Equal(TipoSuceso.InicioCombate, tanda1[1].Tipo);

            // Se completa la tercera y llega una cuarta.
            Anexar(ruta, "tile 2\r\nDoor!\r\n");
            var tanda2 = seg.LeerNuevos();
            Assert.Equal(2, tanda2.Count);
            Assert.Equal(TipoSuceso.Baldosa, tanda2[0].Tipo);
            Assert.Equal("2", tanda2[0]["baldosa"]);
            Assert.Equal(TipoSuceso.Puerta, tanda2[1].Tipo);

            Assert.Empty(seg.LeerNuevos());   // nada nuevo
        }
        finally { try { Directory.Delete(dir, true); } catch { /* limpieza */ } }
    }

    private static void Anexar(string ruta, string texto)
    {
        using var f = new FileStream(ruta, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
        byte[] b = Encoding.UTF8.GetBytes(texto);
        f.Write(b, 0, b.Length);
    }
}
