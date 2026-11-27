using System.Buffers.Binary;
using System.IO.Compression;
using System.Text.Json;

namespace DDCoop.Juego;

/// <summary>Una plantilla del laboratorio: un rectangulo de una pantalla, guardado como .bin (zlib de BGRA) y
/// .json (rectangulo y tamano de ventana). Compatible con Darkest Laboratorio\plantillas\*.{bin,json}.</summary>
public sealed class Plantilla
{
    public int[] Rect { get; init; } = new int[4];     // x0, y0, x1, y1
    public int[] Ventana { get; init; } = new int[2];  // ancho, alto de la ventana de la que se saco
    public byte[] Bgra { get; init; } = Array.Empty<byte>();

    public int Ancho => Rect[2] - Rect[0];
    public int Alto => Rect[3] - Rect[1];

    /// <summary>Carga una plantilla por su ruta base (sin extension): lee base.bin y base.json.</summary>
    public static Plantilla Cargar(string rutaBase)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(rutaBase + ".json"));
        var raiz = doc.RootElement;
        int[] rect = raiz.GetProperty("rect").EnumerateArray().Select(e => e.GetInt32()).ToArray();
        int[] ventana = raiz.GetProperty("ventana").EnumerateArray().Select(e => e.GetInt32()).ToArray();
        byte[] comprimido = File.ReadAllBytes(rutaBase + ".bin");
        byte[] bgra = Zlib.Descomprimir(comprimido);
        return new Plantilla { Rect = rect, Ventana = ventana, Bgra = bgra };
    }

    /// <summary>Saca de una ventana (BGRA de arriba abajo, `ancho` px de ancho) los bytes del rectangulo de la
    /// plantilla, para compararlos (equivale a lab.Instancia._trozo con el rect de la plantilla).</summary>
    public byte[] Recortar(byte[] bgraVentana, int anchoVentana)
    {
        int x0 = Rect[0], y0 = Rect[1], x1 = Rect[2], y1 = Rect[3];
        byte[] salida = new byte[(x1 - x0) * (y1 - y0) * 4];
        int destino = 0;
        for (int y = y0; y < y1; y++)
        {
            int fila = (y * anchoVentana + x0) * 4;
            int bytes = (x1 - x0) * 4;
            Array.Copy(bgraVentana, fila, salida, destino, bytes);
            destino += bytes;
        }
        return salida;
    }
}

/// <summary>
/// Captura de una ventana con PrintWindow (vale tapada) y comparacion con una plantilla por diferencia media por
/// canal. Porte de la parte de captura y plantillas de lab.py (pixeles, guardar_png, diferencia).
/// </summary>
public static class Captura
{
    /// <summary>(ancho, alto, BGRA de arriba abajo, hecho) del area cliente de la ventana, con
    /// PrintWindow(PW_CLIENTONLY | PW_RENDERFULLCONTENT). Vale aunque la ventana este tapada.</summary>
    public static (int ancho, int alto, byte[] bgra, bool hecho) Pixeles(nint hwnd)
    {
        using var ppp = new Nativo.AmbitoPpp();               // pixeles reales aunque la pantalla este escalada
        Nativo.GetClientRect(hwnd, out var r);
        int ancho = r.Right, alto = r.Bottom;
        if (ancho <= 0 || alto <= 0) throw new FalloNativo("la ventana no tiene area cliente");
        nint origen = Nativo.GetDC(hwnd);
        nint memoria = Nativo.CreateCompatibleDC(origen);
        nint mapa = Nativo.CreateCompatibleBitmap(origen, ancho, alto);
        Nativo.SelectObject(memoria, mapa);
        bool hecho = Nativo.PrintWindow(hwnd, memoria, 0x1 | 0x2);     // PW_CLIENTONLY | PW_RENDERFULLCONTENT
        var cabecera = new Nativo.BITMAPINFOHEADER
        {
            biSize = (uint)System.Runtime.InteropServices.Marshal.SizeOf<Nativo.BITMAPINFOHEADER>(),
            biWidth = ancho, biHeight = -alto, biPlanes = 1, biBitCount = 32, biCompression = 0
        };
        byte[] datos = new byte[ancho * alto * 4];
        Nativo.GetDIBits(memoria, mapa, 0, (uint)alto, datos, ref cabecera, 0);
        Nativo.DeleteObject(mapa);
        Nativo.DeleteDC(memoria);
        Nativo.ReleaseDC(hwnd, origen);
        return (ancho, alto, datos, hecho);
    }

    /// <summary>Captura la ventana y la guarda como PNG. Devuelve la ruta y si PrintWindow dijo que pudo.</summary>
    public static (string ruta, bool hecho) GuardarVentana(nint hwnd, string destino)
    {
        var (ancho, alto, bgra, hecho) = Pixeles(hwnd);
        destino = Path.GetFullPath(destino);
        Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
        GuardarPng(destino, ancho, alto, bgra);
        return (destino, hecho);
    }

    /// <summary>Diferencia media por canal (0..255) entre la plantilla y el rectangulo correspondiente de una
    /// ventana (BGRA, `ancho` px). 0 = identicos. Equivale a lab.Instancia.diferencia.</summary>
    public static double Diferencia(Plantilla plantilla, byte[] bgraVentana, int anchoVentana)
    {
        if (plantilla.Ventana[0] != anchoVentana)
            throw new FalloNativo($"la plantilla es de una ventana de {plantilla.Ventana[0]} px de ancho y esta es de {anchoVentana}");
        return DiferenciaMedia(plantilla.Bgra, plantilla.Recortar(bgraVentana, anchoVentana));
    }

    /// <summary>Diferencia media por byte entre dos bloques BGRA del mismo tamano.</summary>
    public static double DiferenciaMedia(byte[] a, byte[] b)
    {
        if (a.Length != b.Length) throw new ArgumentException("los dos bloques deben medir lo mismo");
        if (a.Length == 0) return 0;
        long suma = 0;
        for (int i = 0; i < a.Length; i++) suma += Math.Abs(a[i] - b[i]);
        return (double)suma / a.Length;
    }

    /// <summary>Guarda BGRA (de arriba abajo) como PNG RGB de 24 bits. Mismo esquema que lab.guardar_png
    /// (filtro 0 por fila, zlib, CRC32 por trozo).</summary>
    public static void GuardarPng(string ruta, int ancho, int alto, byte[] bgra)
    {
        byte[] filas = new byte[alto * (1 + ancho * 3)];
        int o = 0;
        for (int y = 0; y < alto; y++)
        {
            filas[o++] = 0;                                 // tipo de filtro: ninguno
            int fila = y * ancho * 4;
            for (int x = 0; x < ancho; x++)
            {
                int p = fila + x * 4;
                filas[o++] = bgra[p + 2];                   // R
                filas[o++] = bgra[p + 1];                   // G
                filas[o++] = bgra[p];                       // B
            }
        }
        using var f = new FileStream(ruta, FileMode.Create, FileAccess.Write);
        f.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
        Span<byte> ihdr = stackalloc byte[13];
        BinaryPrimitives.WriteUInt32BigEndian(ihdr[0..], (uint)ancho);
        BinaryPrimitives.WriteUInt32BigEndian(ihdr[4..], (uint)alto);
        ihdr[8] = 8; ihdr[9] = 2; ihdr[10] = 0; ihdr[11] = 0; ihdr[12] = 0;   // 8 bits, color tipo 2 (RGB)
        Trozo(f, "IHDR"u8.ToArray(), ihdr.ToArray());
        Trozo(f, "IDAT"u8.ToArray(), Zlib.Comprimir(filas));
        Trozo(f, "IEND"u8.ToArray(), Array.Empty<byte>());
    }

    private static void Trozo(Stream f, byte[] tipo, byte[] cuerpo)
    {
        Span<byte> largo = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(largo, (uint)cuerpo.Length);
        f.Write(largo);
        f.Write(tipo);
        f.Write(cuerpo);
        uint crc = Crc32.De(tipo, cuerpo);
        Span<byte> bcrc = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(bcrc, crc);
        f.Write(bcrc);
    }
}

/// <summary>zlib (RFC 1950) con la biblioteca estandar, para ser compatible con los .bin del laboratorio
/// (zlib.compress / zlib.decompress de Python).</summary>
internal static class Zlib
{
    public static byte[] Descomprimir(byte[] comprimido)
    {
        using var entrada = new MemoryStream(comprimido);
        using var z = new ZLibStream(entrada, CompressionMode.Decompress);
        using var salida = new MemoryStream();
        z.CopyTo(salida);
        return salida.ToArray();
    }

    public static byte[] Comprimir(byte[] crudo)
    {
        using var salida = new MemoryStream();
        using (var z = new ZLibStream(salida, CompressionLevel.Optimal, leaveOpen: true))
            z.Write(crudo, 0, crudo.Length);
        return salida.ToArray();
    }
}

/// <summary>CRC-32 (el de PNG/zlib) sin dependencias externas.</summary>
internal static class Crc32
{
    private static readonly uint[] Tabla = Construir();

    private static uint[] Construir()
    {
        var t = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            uint c = n;
            for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
            t[n] = c;
        }
        return t;
    }

    public static uint De(params byte[][] trozos)
    {
        uint c = 0xFFFFFFFF;
        foreach (byte[] t in trozos)
            foreach (byte b in t)
                c = Tabla[(c ^ b) & 0xFF] ^ (c >> 8);
        return c ^ 0xFFFFFFFF;
    }
}
