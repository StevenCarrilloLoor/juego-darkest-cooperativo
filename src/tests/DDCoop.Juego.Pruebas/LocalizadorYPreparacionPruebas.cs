using Xunit;

namespace DDCoop.Juego.Pruebas;

/// <summary>
/// Encontrar el juego de un amigo (registro + libraryfolders.vdf) y preparar su cooperativo. La detección real se
/// prueba SOLO LECTURA sobre esta máquina; la preparación, contra un juego y un paquete SINTÉTICOS en una carpeta
/// temporal (nunca se escribe sobre el juego real).
/// </summary>
public class LocalizadorYPreparacionPruebas
{
    private const string VdfNuevo = """
        "libraryfolders"
        {
            "0"
            {
                "path"		"C:\\Program Files (x86)\\Steam"
                "apps" { "262060" "123" }
            }
            "1"
            {
                "path"		"D:\\SteamLibrary"
            }
        }
        """;

    private const string VdfViejo = """
        "LibraryFolders"
        {
            "TimeNextStatsReport"		"170000000"
            "ContentStatsID"		"-123456789"
            "1"		"D:\\SteamLibrary"
            "2"		"E:\\Juegos de Steam"
        }
        """;

    [Fact]
    public void BibliotecasDeVdf_lee_el_formato_nuevo()
    {
        var b = LocalizadorDeSteam.BibliotecasDeVdf(VdfNuevo);
        Assert.Equal([@"C:\Program Files (x86)\Steam", @"D:\SteamLibrary"], b);
    }

    [Fact]
    public void BibliotecasDeVdf_lee_el_formato_viejo()
    {
        var b = LocalizadorDeSteam.BibliotecasDeVdf(VdfViejo);
        Assert.Equal([@"D:\SteamLibrary", @"E:\Juegos de Steam"], b);
    }

    [Fact]
    public void CarpetasCandidatas_pone_la_de_steam_primero_y_no_repite()
    {
        var c = LocalizadorDeSteam.CarpetasCandidatas(@"C:\Program Files (x86)\Steam", VdfNuevo);
        Assert.Equal([
            @"C:\Program Files (x86)\Steam\steamapps\common\DarkestDungeon",
            @"D:\SteamLibrary\steamapps\common\DarkestDungeon",
        ], c);
    }

    [Fact]
    public void ElegirCandidata_toma_la_primera_que_tiene_el_juego()
    {
        var candidatas = new[] { @"C:\a\DarkestDungeon", @"D:\b\DarkestDungeon" };
        Assert.Equal(@"D:\b\DarkestDungeon", LocalizadorDeSteam.ElegirCandidata(candidatas, c => c.StartsWith(@"D:\", StringComparison.Ordinal)));
        Assert.Null(LocalizadorDeSteam.ElegirCandidata(candidatas, _ => false));
    }

    [Fact]
    public void Detectar_en_esta_maquina_no_falla_y_si_encuentra_algo_existe()
    {
        var r = LocalizadorDeSteam.Detectar();   // solo lectura: registro + .vdf, no crea nada
        Assert.NotNull(r);
        if (r.Encontrado) Assert.True(Directory.Exists(r.Carpeta), "la carpeta encontrada debe existir: " + r.Carpeta);
    }

    [Fact]
    public void PrepararContraUnJuegoSintetico()
    {
        string tmp = Path.Combine(Path.GetTempPath(), "ddcoop-prep-" + Guid.NewGuid().ToString("N"));
        string juego = Path.Combine(tmp, "steamapps", "common", "DarkestDungeon");
        string paquete = Path.Combine(tmp, "paquete");
        string destino = Path.Combine(tmp, "datos-cooperativo");
        try
        {
            // Juego sintético: ejecutable sin Steam + una carpeta de datos (se enlaza en la raíz espejo).
            Directory.CreateDirectory(Path.Combine(juego, "_windowsnosteam", "win64"));
            File.WriteAllBytes(Path.Combine(juego, "_windowsnosteam", "win64", "Darkest.exe"), new byte[] { 1, 2, 3 });
            Directory.CreateDirectory(Path.Combine(juego, "heroes"));
            File.WriteAllText(Path.Combine(juego, "heroes", "crusader.json"), "{}");
            // Paquete sintético: App y demonio de pega (solo para comprobar que están).
            Directory.CreateDirectory(paquete);
            File.WriteAllText(Path.Combine(paquete, "DDCoop.App.exe"), "x");
            File.WriteAllText(Path.Combine(paquete, "DDCoop.Demonio.exe"), "x");

            var informe = PreparacionCooperativa.Preparar(juego, destino, paquete);

            Assert.True(informe.PaqueteCompleto);
            Assert.True(Directory.Exists(informe.RaizEspejo));
            Assert.True(File.Exists(Path.Combine(informe.RaizEspejo, "_windowsnosteam", "win64", "Darkest.exe")));
            Assert.True(File.Exists(Path.Combine(informe.RaizEspejo, "heroes", "crusader.json")));  // enlazada
            Assert.True(Directory.Exists(informe.Perfil));
            Assert.True(File.Exists(informe.Lanzador));
            Assert.True(File.Exists(informe.Leeme));

            // El juego real NO se toca: la raíz espejo es otra carpeta y el juego sintético sigue intacto.
            Assert.True(File.Exists(Path.Combine(juego, "heroes", "crusader.json")));

            // El LÉEME es honesto sobre el antivirus y NO promete desactivarlo ni añadir excepciones.
            var leeme = File.ReadAllText(informe.Leeme);
            Assert.Contains("NO desactiva tu antivirus", leeme);
            Assert.Contains("NO añade excepciones", leeme);
            Assert.DoesNotContain("exclusión", leeme.ToLowerInvariant());
        }
        finally { try { Directory.Delete(tmp, true); } catch { /* enlaces: borra el enlace, no el destino */ } }
    }

    [Fact]
    public void PrepararNoExigeUnPaqueteCompletoParaNoRomper()
    {
        string tmp = Path.Combine(Path.GetTempPath(), "ddcoop-prep2-" + Guid.NewGuid().ToString("N"));
        string juego = Path.Combine(tmp, "DarkestDungeon");
        try
        {
            Directory.CreateDirectory(Path.Combine(juego, "_windowsnosteam", "win64"));
            File.WriteAllBytes(Path.Combine(juego, "_windowsnosteam", "win64", "Darkest.exe"), new byte[] { 9 });
            Directory.CreateDirectory(Path.Combine(juego, "scripts"));
            File.WriteAllText(Path.Combine(juego, "scripts", "x.txt"), "y");

            var informe = PreparacionCooperativa.Preparar(juego, Path.Combine(tmp, "datos"), Path.Combine(tmp, "paquete-vacio"), crearLanzador: false);
            Assert.False(informe.PaqueteCompleto);           // sin App ni demonio, lo dice pero no revienta
            Assert.True(Directory.Exists(informe.Perfil));
            Assert.Equal("", informe.Lanzador);
        }
        finally { try { Directory.Delete(tmp, true); } catch { } }
    }
}
