using System.Buffers.Binary;
using System.IO.Compression;

namespace DDCoop.Juego.Pruebas;

/// <summary>[28-nov-2026] Lector minimo de PNG (8 bits, RGB o RGBA, sin entrelazar: como las capturas del laboratorio) a BGRA
/// de arriba abajo, el formato de <see cref="Captura.Pixeles"/>. Para pasar capturas de verdad por los detectores sin el juego
/// y sin dependencias nuevas.</summary>
internal static class Png
{
    public static (int Ancho, int Alto, byte[] Bgra) Leer(string ruta)
    {
        byte[] f = File.ReadAllBytes(ruta);
        if (f.Length < 33 || f[1] != (byte)'P' || f[2] != (byte)'N' || f[3] != (byte)'G') throw new InvalidDataException("no es un PNG: " + ruta);
        int ancho = 0, alto = 0, canales = 0;
        using var idat = new MemoryStream();
        for (int o = 8; o + 8 <= f.Length;)
        {
            int largo = BinaryPrimitives.ReadInt32BigEndian(f.AsSpan(o));
            string tipo = System.Text.Encoding.ASCII.GetString(f, o + 4, 4);
            var datos = f.AsSpan(o + 8, largo);
            if (tipo == "IHDR")
            {
                ancho = BinaryPrimitives.ReadInt32BigEndian(datos);
                alto = BinaryPrimitives.ReadInt32BigEndian(datos[4..]);
                if (datos[8] != 8 || datos[12] != 0 || datos[9] is not (2 or 6)) throw new InvalidDataException("PNG no soportado (solo 8 bits RGB/RGBA sin entrelazar): " + ruta);
                canales = datos[9] == 2 ? 3 : 4;
            }
            else if (tipo == "IDAT") idat.Write(datos);
            else if (tipo == "IEND") break;
            o += 12 + largo;
        }

        idat.Position = 0;
        using var z = new ZLibStream(idat, CompressionMode.Decompress);
        int fila = ancho * canales;
        byte[] crudo = new byte[(fila + 1) * alto];
        int leido = 0;
        while (leido < crudo.Length && z.Read(crudo, leido, crudo.Length - leido) is int n && n > 0) leido += n;
        if (leido != crudo.Length) throw new InvalidDataException("PNG corto: " + ruta);

        byte[] actual = new byte[fila], previa = new byte[fila];
        byte[] bgra = new byte[ancho * alto * 4];
        for (int y = 0; y < alto; y++)
        {
            int baseFila = y * (fila + 1);
            byte filtro = crudo[baseFila];
            for (int i = 0; i < fila; i++)
            {
                int a = i >= canales ? actual[i - canales] : 0, b = previa[i], c = i >= canales ? previa[i - canales] : 0;
                int x = crudo[baseFila + 1 + i];
                actual[i] = (byte)(filtro switch
                {
                    0 => x,
                    1 => x + a,
                    2 => x + b,
                    3 => x + (a + b) / 2,
                    4 => x + Paeth(a, b, c),
                    _ => throw new InvalidDataException("filtro PNG desconocido " + filtro),
                });
            }

            for (int px = 0; px < ancho; px++)
            {
                int o = (y * ancho + px) * 4, s = px * canales;
                bgra[o] = actual[s + 2];
                bgra[o + 1] = actual[s + 1];
                bgra[o + 2] = actual[s];
                bgra[o + 3] = canales == 4 ? actual[s + 3] : (byte)255;
            }

            (actual, previa) = (previa, actual);
        }

        return (ancho, alto, bgra);
    }

    private static int Paeth(int a, int b, int c)
    {
        int p = a + b - c, pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
        return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
    }
}
