using System.Buffers.Binary;
using System.Security.Cryptography;

namespace DDCoop.Nucleo;

/// <summary>
/// Un SHA-256 (32 bytes) como VALOR: se compara con ==, sirve de clave de diccionario y no reserva memoria.
/// Se usa para el ejecutable, el contenido de un mod, el conjunto resuelto de mods, los blobs y las reglas
/// congeladas. En el cable son 32 bytes crudos; en texto, 64 digitos hexadecimales en minusculas.
/// </summary>
public readonly struct Huella256 : IEquatable<Huella256>, IComparable<Huella256>
{
    public const int Tam = 32;

    private readonly ulong _a, _b, _c, _d;

    private Huella256(ulong a, ulong b, ulong c, ulong d)
    {
        _a = a; _b = b; _c = c; _d = d;
    }

    /// <summary>Todo ceros: "sin huella".</summary>
    public static Huella256 Vacia => default;

    public bool EsVacia => (_a | _b | _c | _d) == 0;

    /// <summary>Construye la huella a partir de exactamente 32 bytes.</summary>
    public static Huella256 DeBytes(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length != Tam)
            throw new ArgumentException("Una huella SHA-256 son exactamente 32 bytes.", nameof(bytes));
        return new Huella256(
            BinaryPrimitives.ReadUInt64BigEndian(bytes),
            BinaryPrimitives.ReadUInt64BigEndian(bytes[8..]),
            BinaryPrimitives.ReadUInt64BigEndian(bytes[16..]),
            BinaryPrimitives.ReadUInt64BigEndian(bytes[24..]));
    }

    /// <summary>SHA-256 de los datos.</summary>
    public static Huella256 Calcular(ReadOnlySpan<byte> datos)
    {
        Span<byte> h = stackalloc byte[Tam];
        SHA256.HashData(datos, h);
        return DeBytes(h);
    }

    /// <summary>SHA-256 de un flujo entero (para ficheros grandes, sin cargarlos en memoria).</summary>
    public static Huella256 Calcular(Stream flujo) => DeBytes(SHA256.HashData(flujo));

    public void CopiarA(Span<byte> destino)
    {
        if (destino.Length < Tam) throw new ArgumentException("Hacen falta 32 bytes.", nameof(destino));
        BinaryPrimitives.WriteUInt64BigEndian(destino, _a);
        BinaryPrimitives.WriteUInt64BigEndian(destino[8..], _b);
        BinaryPrimitives.WriteUInt64BigEndian(destino[16..], _c);
        BinaryPrimitives.WriteUInt64BigEndian(destino[24..], _d);
    }

    public byte[] ABytes()
    {
        var b = new byte[Tam];
        CopiarA(b);
        return b;
    }

    /// <summary>64 digitos hexadecimales en minusculas.</summary>
    public string AHex() => Convert.ToHexString(ABytes()).ToLowerInvariant();

    /// <summary>Lee 64 digitos hexadecimales (mayusculas o minusculas). No lanza.</summary>
    public static bool IntentarDeHex(string? texto, out Huella256 huella)
    {
        huella = default;
        if (texto is null || texto.Length != Tam * 2) return false;
        foreach (var c in texto)
            if (!Uri.IsHexDigit(c)) return false;
        huella = DeBytes(Convert.FromHexString(texto));
        return true;
    }

    public bool Equals(Huella256 otra) => _a == otra._a && _b == otra._b && _c == otra._c && _d == otra._d;
    public override bool Equals(object? obj) => obj is Huella256 h && Equals(h);
    public override int GetHashCode() => HashCode.Combine(_a, _b, _c, _d);
    public static bool operator ==(Huella256 x, Huella256 y) => x.Equals(y);
    public static bool operator !=(Huella256 x, Huella256 y) => !x.Equals(y);

    /// <summary>Orden lexicografico de los 32 bytes (el mismo que el de su texto hexadecimal).</summary>
    public int CompareTo(Huella256 otra)
    {
        var r = _a.CompareTo(otra._a);
        if (r != 0) return r;
        r = _b.CompareTo(otra._b);
        if (r != 0) return r;
        r = _c.CompareTo(otra._c);
        return r != 0 ? r : _d.CompareTo(otra._d);
    }

    public override string ToString() => AHex();
}

/// <summary>CRC-32 (IEEE 802.3, polinomio reflejado 0xEDB88320), el de zip y png. Lo usa el diario durable para
/// detectar una entrada a medio escribir. La BCL no lo trae sin un paquete aparte, por eso esta aqui.</summary>
public static class Crc32
{
    private static readonly uint[] Tabla = CrearTabla();

    private static uint[] CrearTabla()
    {
        var t = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            var c = i;
            for (var k = 0; k < 8; k++)
                c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            t[i] = c;
        }

        return t;
    }

    public static uint Calcular(ReadOnlySpan<byte> datos) => Continuar(0, datos);

    /// <summary>Permite calcularlo por partes: <c>Continuar(Continuar(0, a), b) == Calcular(a + b)</c>.</summary>
    public static uint Continuar(uint crcAnterior, ReadOnlySpan<byte> datos)
    {
        var c = ~crcAnterior;
        foreach (var b in datos)
            c = Tabla[(c ^ b) & 0xFF] ^ (c >> 8);
        return ~c;
    }
}
