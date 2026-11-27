using System.Buffers.Binary;
using Xunit;

namespace DDCoop.Juego.Pruebas;

/// <summary>
/// Captura: comparacion de plantillas REALES del laboratorio consigo mismas (diferencia 0) y PrintWindow a PNG
/// sobre la ventana de un proceso de pega (una ventana WinForms alojada por powershell, que es nuestra).
/// </summary>
public class CapturaPruebas
{
    public static IEnumerable<object[]> PlantillasReales()
    {
        foreach (var n in new[] { "menu", "ranuras", "ranura1_ocupada", "ranura2_vacia" })
            yield return new object[] { n };
    }

    [Theory]
    [MemberData(nameof(PlantillasReales))]
    public void PlantillaRealComparadaConsigoMismaDaCero(string nombre)
    {
        var p = Plantilla.Cargar(Path.Combine(Rutas.Plantillas, nombre));
        Assert.Equal(p.Ancho * p.Alto * 4, p.Bgra.Length);               // el .bin descomprime a BGRA del rect
        Assert.Equal(0.0, Captura.DiferenciaMedia(p.Bgra, p.Bgra));

        // Metida en una ventana sintetica en su rect, la diferencia tambien es 0; cambiar un byte la sube.
        int ancho = p.Ventana[0], alto = p.Ventana[1];
        byte[] ventana = new byte[ancho * alto * 4];
        int destino = 0;
        for (int y = p.Rect[1]; y < p.Rect[3]; y++)
        {
            int fila = (y * ancho + p.Rect[0]) * 4, bytes = p.Ancho * 4;
            Array.Copy(p.Bgra, destino, ventana, fila, bytes);
            destino += bytes;
        }
        Assert.Equal(0.0, Captura.Diferencia(p, ventana, ancho));
        ventana[(p.Rect[1] * ancho + p.Rect[0]) * 4] ^= 0xFF;
        Assert.True(Captura.Diferencia(p, ventana, ancho) > 0);
    }

    [Fact]
    public void PrintWindowAPngSobreVentanaDePega()
    {
        using var vp = VentanaDePega.Abrir();
        nint hwnd = vp.Hwnd;

        string png = Path.Combine(Path.GetTempPath(), "ddcoop-cap-" + Guid.NewGuid().ToString("N") + ".png");
        try
        {
            var (ancho, alto, _, _) = Captura.Pixeles(hwnd);
            Assert.True(ancho > 200 && alto > 200, $"area cliente inesperada: {ancho}x{alto}");
            var (ruta, _) = Captura.GuardarVentana(hwnd, png);

            byte[] datos = File.ReadAllBytes(ruta);
            Assert.True(datos.Length > 100, "el PNG salio vacio");
            Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, datos[..8]);
            // IHDR: ancho y alto a partir del byte 16 (8 firma + 4 largo + 4 "IHDR").
            Assert.Equal((uint)ancho, BinaryPrimitives.ReadUInt32BigEndian(datos.AsSpan(16)));
            Assert.Equal((uint)alto, BinaryPrimitives.ReadUInt32BigEndian(datos.AsSpan(20)));
        }
        finally { try { File.Delete(png); } catch { /* limpieza */ } }
    }
}
