using Xunit;

namespace DDCoop.Juego.Pruebas;

/// <summary>Trasplante de partida, la parte de ficheros, sobre carpetas temporales (sin juego).</summary>
public class TrasplantePruebas : IDisposable
{
    private readonly string _base = Path.Combine(Path.GetTempPath(), "ddcoop-trasplante-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_base, true); } catch { /* carpeta temporal de la prueba */ }
    }

    private string Partida(string nombre, params (string Fichero, string Texto)[] ficheros)
    {
        string carpeta = Path.Combine(_base, nombre);
        foreach (var (fichero, texto) in ficheros)
        {
            string ruta = Path.Combine(carpeta, fichero);
            Directory.CreateDirectory(Path.GetDirectoryName(ruta)!);
            File.WriteAllText(ruta, texto);
        }
        return carpeta;
    }

    [Fact]
    public void LaHuellaDependeDeNombresYContenido()
    {
        string a = Partida("a", ("persist.game.json", "uno"), ("persist.raid.json", "dos"));
        string b = Partida("b", ("persist.game.json", "uno"), ("persist.raid.json", "dos"));
        string c = Partida("c", ("persist.game.json", "uno"), ("persist.raid.json", "DOS"));
        string d = Partida("d", ("persist.game.json", "uno"), ("persist.otro.json", "dos"));
        Assert.Equal(Trasplante.Huella(a), Trasplante.Huella(b));
        Assert.NotEqual(Trasplante.Huella(a), Trasplante.Huella(c));
        Assert.NotEqual(Trasplante.Huella(a), Trasplante.Huella(d));
        Assert.Equal(64, Trasplante.Huella(a).Length);
    }

    [Fact]
    public void InstalarCopiaIdenticoYApartaLoQueHabia()
    {
        string buena = Partida("anfitrion", ("persist.game.json", "bueno"), (@"sub\persist.x.json", "mas"));
        string propia = Partida("cliente", ("persist.game.json", "viejo"), ("sobra.json", "fuera"));
        string apartados = Path.Combine(_base, "anteriores");

        string huella = Trasplante.Instalar(buena, propia, apartados);

        Assert.Equal(Trasplante.Huella(buena), huella);
        Assert.Equal(huella, Trasplante.Huella(propia));
        Assert.False(File.Exists(Path.Combine(propia, "sobra.json")));          // no se mezcla con lo que habia
        string[] guardadas = Directory.GetFiles(apartados, "persist.game.json", SearchOption.AllDirectories);
        Assert.Single(guardadas);                                               // lo de antes esta apartado, no borrado
        Assert.Equal("viejo", File.ReadAllText(guardadas[0]));
        Assert.Single(Directory.GetFiles(apartados, "sobra.json", SearchOption.AllDirectories));
        Assert.False(Directory.Exists(propia + ".entrando"));
    }

    [Fact]
    public void InstalarEnUnDestinoQueNoExiste()
    {
        string buena = Partida("anfitrion2", ("persist.game.json", "bueno"));
        string propia = Path.Combine(_base, "nuevo", "profile_0");
        Directory.CreateDirectory(Path.GetDirectoryName(propia)!);
        Assert.Equal(Trasplante.Huella(buena), Trasplante.Instalar(buena, propia, Path.Combine(_base, "anteriores2")));
        Assert.Equal("bueno", File.ReadAllText(Path.Combine(propia, "persist.game.json")));
    }

    [Fact]
    public void DiscoQuietoConUnaCarpetaQueNoCambia()
    {
        string a = Partida("quieta", ("persist.game.json", "uno"));
        Assert.True(Trasplante.DiscoQuieto(a, calmaMs: 200, plazoMs: 3000));
    }
}
