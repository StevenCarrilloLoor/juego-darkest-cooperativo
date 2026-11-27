using System.Collections;
using System.Reflection;

namespace DDCoop.Nucleo.Pruebas;

/// <summary>
/// Fabrica instancias AL AZAR de cualquier mensaje del catalogo (y de sus piezas) por reflexion: asi cada
/// mensaje nuevo queda cubierto por las pruebas de ida y vuelta sin escribir un ejemplo a mano.
/// </summary>
internal static class Generador
{
    private static readonly string[] Trozos =
    [
        "", "a", "Reynauld", "crusader", "烈阳之眸 ", " espacio delante", "con\ttabulador", "ñandú", "persist.raid.json",
        "2874561023", "mod_local_source", "Steam", "😀 cara", "hero:7", "slot:sanitarium:2", "línea\nnueva", "Ω≈ç√∫",
    ];

    private static readonly float[] Reales = [0f, -0f, 1f, 33.0f, 17.5f, -1234.5f, float.MaxValue, float.Epsilon, float.NaN,
        float.PositiveInfinity, float.NegativeInfinity];

    public static IMensaje Mensaje(Type clase, Random azar) => (IMensaje)Crear(clase, azar, null)!;

    public static object? Crear(Type t, Random azar, string? nombre)
    {
        if (t == typeof(bool)) return azar.Next(2) == 1;
        if (t == typeof(byte)) return (byte)azar.Next(256);
        if (t == typeof(ushort)) return (ushort)azar.Next(65536);
        if (t == typeof(uint)) return (uint)azar.NextInt64(0, 1L << 32);
        if (t == typeof(ulong)) return unchecked((ulong)azar.NextInt64(long.MinValue, long.MaxValue));
        if (t == typeof(int)) return azar.Next(int.MinValue, int.MaxValue);
        if (t == typeof(long)) return azar.NextInt64(long.MinValue, long.MaxValue);
        if (t == typeof(float)) return Reales[azar.Next(Reales.Length)];
        if (t == typeof(string)) return Cadena(azar);
        if (t == typeof(Guid)) return new Guid(Bytes(azar, 16));
        if (t == typeof(Huella256)) return azar.Next(8) == 0 ? Huella256.Vacia : Huella256.DeBytes(Bytes(azar, 32));
        if (t == typeof(byte[])) return Bytes(azar, azar.Next(0, 48));
        if (t == typeof(ConjuntoDeAzar))
        {
            // [E3a] El conjunto de generadores va en los mensajes de expedicion: nombres canonicos, sin repetir.
            string[] nombres = ["rules", "presentacion", "anonimo", "battle", "raid_2", "x"];
            var cuantos = azar.Next(0, nombres.Length + 1);
            return new ConjuntoDeAzar((byte)azar.Next(1, 4),
                nombres.OrderBy(_ => azar.Next()).Take(cuantos).Select(n => new EstadoDeGenerador(n, (uint)azar.NextInt64(0, 1L << 32))).ToArray());
        }

        if (t.IsEnum)
        {
            var valores = Enum.GetValues(t);
            return valores.GetValue(azar.Next(valores.Length));
        }

        var subyacente = Nullable.GetUnderlyingType(t);
        if (subyacente is not null) return azar.Next(3) == 0 ? null : Crear(subyacente, azar, nombre);

        if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(IReadOnlyList<>))
        {
            var elemento = t.GetGenericArguments()[0];
            // I3: las ranuras de una expedicion son exactamente 4 y van sin cuenta en el cable.
            var n = nombre == "Ranuras" && elemento == typeof(RanuraExpedicion) ? ConstantesProtocolo.RanurasPorExpedicion : azar.Next(0, 4);
            var lista = Array.CreateInstance(elemento, n);
            for (var i = 0; i < n; i++) lista.SetValue(Crear(elemento, azar, null), i);
            return lista;
        }

        // Registro (o registro-estructura) del nucleo: su constructor posicional.
        var ctor = t.GetConstructors(BindingFlags.Public | BindingFlags.Instance)
            .OrderByDescending(c => c.GetParameters().Length)
            .FirstOrDefault() ?? throw new InvalidOperationException($"No se como fabricar un {t.FullName}.");
        var argumentos = ctor.GetParameters().Select(p => Crear(p.ParameterType, azar, p.Name)).ToArray();
        return ctor.Invoke(argumentos);
    }

    public static string Cadena(Random azar)
    {
        var n = azar.Next(0, 4);
        return string.Concat(Enumerable.Range(0, n).Select(_ => Trozos[azar.Next(Trozos.Length)]));
    }

    public static byte[] Bytes(Random azar, int n)
    {
        var b = new byte[n];
        azar.NextBytes(b);
        return b;
    }

    /// <summary>Semilla estable por nombre (string.GetHashCode cambia de un proceso a otro).</summary>
    public static int Semilla(string texto) => texto.Aggregate(17, (h, c) => unchecked(h * 31 + c));
}

/// <summary>
/// Igualdad ESTRUCTURAL entre dos mensajes: los registros comparan sus listas por referencia, asi que su
/// <c>Equals</c> no sirve para comprobar una ida y vuelta. Devuelve null si son iguales, o donde difieren.
/// </summary>
internal static class Igualdad
{
    public static string? Diferencia(object? a, object? b, string ruta = "mensaje")
    {
        if (a is null || b is null) return a is null && b is null ? null : $"{ruta}: uno de los dos es null";
        if (a is float fa && b is float fb)
            return BitConverter.SingleToUInt32Bits(fa) == BitConverter.SingleToUInt32Bits(fb) ? null : $"{ruta}: {fa:R} != {fb:R}";
        if (a is string sa && b is string sb) return string.Equals(sa, sb, StringComparison.Ordinal) ? null : $"{ruta}: «{sa}» != «{sb}»";

        if (a is IEnumerable ea && b is IEnumerable eb)
        {
            var la = ea.Cast<object?>().ToList();
            var lb = eb.Cast<object?>().ToList();
            if (la.Count != lb.Count) return $"{ruta}: {la.Count} elementos frente a {lb.Count}";
            for (var i = 0; i < la.Count; i++)
            {
                var d = Diferencia(la[i], lb[i], $"{ruta}[{i}]");
                if (d is not null) return d;
            }

            return null;
        }

        var t = a.GetType();
        if (t != b.GetType()) return $"{ruta}: tipos {t.Name} y {b.GetType().Name}";

        // Primitivos, enumerados, Guid, Huella256 y los identificadores (registros-estructura): su Equals vale.
        if (t.IsValueType) return a.Equals(b) ? null : $"{ruta}: {a} != {b}";

        foreach (var p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (p.GetIndexParameters().Length > 0) continue;
            var d = Diferencia(p.GetValue(a), p.GetValue(b), ruta + "." + p.Name);
            if (d is not null) return d;
        }

        return null;
    }
}

/// <summary>Los tipos del catalogo como datos de teoria.</summary>
public static class TiposDelCatalogo
{
    public static IEnumerable<object[]> Todos() =>
        RegistroDeMensajes.Predeterminado.Clases.OrderBy(t => t.Name, StringComparer.Ordinal).Select(t => new object[] { t });
}
