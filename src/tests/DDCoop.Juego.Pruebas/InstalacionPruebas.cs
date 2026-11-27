using System.Text.Json;
using Xunit;

namespace DDCoop.Juego.Pruebas;

/// <summary>
/// Instalacion: raiz espejo sobre una carpeta de juego SINTETICA (nunca se escribe en la real), siembra de la
/// carpeta de usuario, y localizacion + hash sobre el juego REAL (solo lectura).
/// </summary>
public class InstalacionPruebas
{
    [Theory]
    [InlineData(@"%USERPROFILE%\Documents", true)]
    [InlineData(@"%userprofile%\Documentos", true)]
    [InlineData(@"C:\Users\ana\OneDrive\Documents", false)]          // Documentos movidos a OneDrive
    [InlineData(@"D:\Documentos", false)]
    [InlineData(@"%OneDrive%\Documents", false)]
    [InlineData(null, false)]
    public void ElPerfilPropioSoloAislaSiDocumentosCuelgaDeUserprofile(string? valor, bool esperado)
        => Assert.Equal(esperado, Instalacion.ValorSigueAlPerfil(valor));

    [Fact]
    public void EnEstaMaquinaDocumentosSigueAlPerfil()
    {
        var (sigue, valor) = Instalacion.DocumentosSiguenAlPerfil();
        Assert.True(sigue, "en esta maquina Documentos esta fijado en: " + valor);   // si falla, el laboratorio NO aisla
    }

    [Fact]
    public void RaizEspejoSobreJuegoSintetico()
    {
        string tmp = Path.Combine(Path.GetTempPath(), "ddcoop-inst-" + Guid.NewGuid().ToString("N"));
        string juego = Path.Combine(tmp, "juego"), destino = Path.Combine(tmp, "raiz");
        try
        {
            // Juego sintetico: ejecutable sin Steam, carpeta de datos (se enlaza), _windows (se copia),
            // mods (se crea vacia), un fichero suelto (se copia), app.log y respaldo-* (no se llevan).
            Directory.CreateDirectory(Path.Combine(juego, "_windowsnosteam", "win64"));
            File.WriteAllBytes(Path.Combine(juego, "_windowsnosteam", "win64", "Darkest.exe"), new byte[] { 1, 2, 3, 4, 5 });
            Directory.CreateDirectory(Path.Combine(juego, "heroes"));
            File.WriteAllText(Path.Combine(juego, "heroes", "crusader.json"), "{}");
            Directory.CreateDirectory(Path.Combine(juego, "_windows"));
            File.WriteAllText(Path.Combine(juego, "_windows", "algo.txt"), "x");
            Directory.CreateDirectory(Path.Combine(juego, "mods"));
            File.WriteAllText(Path.Combine(juego, "mods", "no_copiar.txt"), "x");
            File.WriteAllText(Path.Combine(juego, "pin"), "#root folder#");
            File.WriteAllText(Path.Combine(juego, "app.log"), "viejo");
            Directory.CreateDirectory(Path.Combine(juego, "respaldo-x"));

            var inst = Instalacion.Localizar(juego);
            Assert.True(File.Exists(inst.Ejecutable));
            Assert.Null(inst.Build);                                  // sin appmanifest de Steam
            Assert.Equal(Instalacion.Sha256(inst.Ejecutable), inst.ShaEjecutable);

            var (enlazadas, copiadas) = inst.CrearRaizEspejo(destino);
            Assert.True(enlazadas >= 1);                              // heroes se enlaza
            Assert.Contains("_windows", copiadas);
            Assert.Contains("pin", copiadas);

            // heroes es un enlace de directorio (reparse point) y se ve a traves de el.
            Assert.True((new DirectoryInfo(Path.Combine(destino, "heroes")).Attributes & FileAttributes.ReparsePoint) != 0);
            Assert.True(File.Exists(Path.Combine(destino, "heroes", "crusader.json")));
            // mods existe pero VACIA (no se copia su contenido).
            Assert.True(Directory.Exists(Path.Combine(destino, "mods")));
            Assert.Empty(Directory.GetFileSystemEntries(Path.Combine(destino, "mods")));
            // _windows copiado; fichero suelto copiado.
            Assert.True(File.Exists(Path.Combine(destino, "_windows", "algo.txt")));
            Assert.True(File.Exists(Path.Combine(destino, "pin")));
            // app.log y respaldo-* NO se llevan.
            Assert.False(File.Exists(Path.Combine(destino, "app.log")));
            Assert.False(Directory.Exists(Path.Combine(destino, "respaldo-x")));
        }
        finally { try { Directory.Delete(tmp, true); } catch { /* limpieza (enlaces: borra el enlace, no el destino) */ } }
    }

    [Fact]
    public void PrepararUsuarioSiembraLasOpciones()
    {
        string tmp = Path.Combine(Path.GetTempPath(), "ddcoop-user-" + Guid.NewGuid().ToString("N"));
        string usuario = Path.Combine(tmp, "A");
        string plantilla = Path.Combine(tmp, "persist.options.json");
        try
        {
            Directory.CreateDirectory(tmp);
            File.WriteAllText(plantilla,
                "{\"version\":1,\"data\":{\"values\":{\"resolution\":[1920,1080],\"mute\":[0],\"language\":\"spanish\"}}}");

            string destino = Instalacion.PrepararUsuario(usuario, plantilla);
            Assert.True(Directory.Exists(Path.Combine(usuario, "Documents", "Darkest")));
            Assert.True(Directory.Exists(Path.Combine(usuario, "AppData", "Roaming")));
            Assert.True(Directory.Exists(Path.Combine(usuario, "AppData", "Local")));

            using var doc = JsonDocument.Parse(File.ReadAllText(destino));
            var valores = doc.RootElement.GetProperty("data").GetProperty("values");
            Assert.Equal(1280, valores.GetProperty("resolution")[0].GetInt32());
            Assert.Equal(720, valores.GetProperty("resolution")[1].GetInt32());
            Assert.Equal(1, valores.GetProperty("mute")[0].GetInt32());
            Assert.Equal(0, valores.GetProperty("fullscreen")[0].GetInt32());
            Assert.Equal("spanish", valores.GetProperty("language").GetString());   // el idioma se respeta
        }
        finally { try { Directory.Delete(tmp, true); } catch { /* limpieza */ } }
    }

    [Fact]
    public void LocalizaElJuegoRealYCalculaSuHash()
    {
        if (!Directory.Exists(Rutas.JuegoReal)) return;   // si no esta el juego real, no se puede comprobar
        var inst = Instalacion.Localizar(Rutas.JuegoReal);
        Assert.True(File.Exists(inst.Ejecutable));
        Assert.Equal(64, inst.ShaEjecutable.Length);
        Assert.Matches("^[0-9a-f]{64}$", inst.ShaEjecutable);
        // [27-nov-2026] Antes: Assert.Equal(25463639, inst.Build). Steam actualiza el juego cuando quiere (el 4-nov-2026 a la
        // 26437048): lo que tiene que cumplirse es que el cooperativo CONOZCA el ejecutable instalado (si no, el lanzador se
        // niega) y que el build que dice Steam sea el de la fila de ese ejecutable (ni un ejecutable de otra compilacion
        // con el manifiesto de esta, ni al reves).
        var c = Compilaciones.Buscar(inst.ShaEjecutable);
        Assert.True(c != null, $"el ejecutable sin Steam del juego real (SHA-256 {inst.ShaEjecutable}, build de Steam {inst.Build?.ToString() ?? "?"}) " +
            "no esta en Compilaciones: Steam ha actualizado el juego y hay que portar el cooperativo (docs\\PORT-26437048.md)");
        Assert.NotNull(inst.Build);                       // el juego real es de Steam: su appmanifest dice el build
        Assert.Equal(c!.BuildSteam, inst.Build);
        Assert.Equal("_windowsnosteam", c.Variante);
    }
}
