using System.Text.Json;
using Xunit;

namespace DDCoop.Juego.Pruebas;

/// <summary>[Paquete] Las opciones del perfil COOPERATIVO que necesitan hoy las plantillas y la porteria por zonas
/// (espanol, 1280x720, ventana, camara de combate fija), con la forma del <c>persist.options.json</c> de verdad (texto
/// JSON, MEDIDO en usuarios\P del laboratorio el 16-oct-2026).</summary>
public class OpcionesDelCooperativoPruebas
{
    private static string Opciones(string valores)
    {
        var d = Path.Combine(Path.GetTempPath(), "ddcoop-opciones-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(d);
        var f = Path.Combine(d, "persist.options.json");
        File.WriteAllText(f, "{\"version\":1,\"data\":{\"values\":{" + valores + "}}}");
        return f;
    }

    [Fact]
    public void Las_del_laboratorio_cuadran()
    {
        var f = Opciones("\"fullscreen\":[0],\"resolution\":[1280,720],\"combat_pivot_camera\":[0],\"language\":\"spanish\",\"gamma\":[1]");
        Assert.Empty(OpcionesDelCooperativo.QueNoCuadra(f));
        Assert.Empty(OpcionesDelCooperativo.Ajustar(f));
        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(f)!, "*.antes-del-cooperativo-*"));     // sin cambios no hay copia
    }

    [Fact]
    public void Lo_que_no_cuadra_se_dice_y_se_corrige_con_copia_dejando_lo_demas()
    {
        var f = Opciones("\"fullscreen\":[1],\"resolution\":[1920,1080],\"language\":\"german\",\"master_volume\":[30]");
        var falta = OpcionesDelCooperativo.QueNoCuadra(f);
        Assert.Equal(["language", "resolution", "fullscreen", "combat_pivot_camera"], falta.Select(x => x.Clave).OrderBy(c => Array.IndexOf(OpcionesDelCooperativo.Necesarias.Keys.ToArray(), c)));
        Assert.Contains(falta, x => x.Clave == "combat_pivot_camera" && x.Tiene == "(no está)");
        var hecho = OpcionesDelCooperativo.Ajustar(f);
        Assert.Equal(4, hecho.Count);
        Assert.Contains(hecho, h => h.StartsWith("El juego del cooperativo estaba en «german» y se ha puesto en español", StringComparison.Ordinal));
        Assert.Empty(OpcionesDelCooperativo.QueNoCuadra(f));
        using var doc = JsonDocument.Parse(File.ReadAllText(f));
        var v = doc.RootElement.GetProperty("data").GetProperty("values");
        Assert.Equal(30, v.GetProperty("master_volume")[0].GetInt32());
        Assert.Equal("spanish", v.GetProperty("language").GetString());
        var copia = Assert.Single(Directory.GetFiles(Path.GetDirectoryName(f)!, "persist.options.json.antes-del-cooperativo-*"));
        Assert.Contains("german", File.ReadAllText(copia));
    }

    [Fact]
    public void Sin_fichero_no_hace_nada_y_dice_que_falta_todo()
    {
        var f = Path.Combine(Path.GetTempPath(), "ddcoop-opciones-no-" + Guid.NewGuid().ToString("N"), "persist.options.json");
        Assert.Equal(OpcionesDelCooperativo.Necesarias.Count + 1, OpcionesDelCooperativo.QueNoCuadra(f).Count);   // las opciones y la version
        Assert.Empty(OpcionesDelCooperativo.Ajustar(f));
        Assert.False(File.Exists(f));
    }

    [Fact]
    public void Un_fichero_de_otra_version_lo_ignora_el_juego_y_se_corrige()
    {
        // MEDIDO 16-oct-2026 (e2e_paquete, juego F): con "version":2 el juego dice «nothing will be loaded» y abre a 2560.
        var d = Path.Combine(Path.GetTempPath(), "ddcoop-opciones-v2-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(d);
        var f = Path.Combine(d, "persist.options.json");
        File.WriteAllText(f, "{\"version\":2,\"data\":{\"values\":{\"resolution\":[1280,720],\"fullscreen\":[0],\"language\":\"spanish\",\"combat_pivot_camera\":[0]}}}");
        var falta = Assert.Single(OpcionesDelCooperativo.QueNoCuadra(f));
        Assert.Equal(("version", "2", "1"), falta);
        var hecho = Assert.Single(OpcionesDelCooperativo.Ajustar(f));
        Assert.Contains("la única que carga el juego", hecho);
        Assert.Empty(OpcionesDelCooperativo.QueNoCuadra(f));
        using var doc = JsonDocument.Parse(File.ReadAllText(f));
        Assert.Equal(1, doc.RootElement.GetProperty("version").GetInt32());
        Assert.Single(Directory.GetFiles(d, "persist.options.json.antes-del-cooperativo-*"));
    }

    [Fact]
    public void La_plantilla_con_la_que_se_siembra_el_perfil_ya_cuadra()
    {
        var d = Path.Combine(Path.GetTempPath(), "ddcoop-opciones-plantilla-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(d);
        var plantilla = Path.Combine(d, "plantilla.json");
        File.WriteAllText(plantilla, PreparacionCooperativa.PlantillaOpciones);
        var opciones = Instalacion.PrepararUsuario(Path.Combine(d, "usuario"), plantilla);
        Assert.Empty(OpcionesDelCooperativo.QueNoCuadra(opciones));
    }

    [Fact]
    public void El_espanol_se_mira_en_el_fichero_de_textos_del_juego()
    {
        var d = Path.Combine(Path.GetTempPath(), "ddcoop-espanol-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(d, "localization"));
        Assert.False(OpcionesDelCooperativo.TieneEspanol(d));
        File.WriteAllText(Path.Combine(d, "localization", "spanish.loc2"), "x");
        Assert.True(OpcionesDelCooperativo.TieneEspanol(d));
        if (Directory.Exists(Path.Combine(Rutas.JuegoReal, "localization"))) Assert.True(OpcionesDelCooperativo.TieneEspanol(Rutas.JuegoReal));   // MEDIDO: el del dueno lo trae
    }
}
