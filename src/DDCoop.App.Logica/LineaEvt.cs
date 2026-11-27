using System.Globalization;

namespace DDCoop.App.Logica;

/// <summary>
/// Una linea de la SALIDA del demonio (docs\DISENO-DEMONIO.md, seccion 8): <c>EVT CODIGO clave=valor clave="valor con
/// espacios" ...</c>. Los valores entre comillas no llevan comillas dentro (el demonio las cambia por <c>'</c>), asi
/// que una comilla seguida de espacio o del final cierra el valor. Lo que no es <c>clave=valor</c> va a
/// <see cref="Sueltos"/> (p. ej. la linea ACTORES). Una linea que no empieza por <c>EVT </c> no es un suceso.
/// </summary>
public sealed class LineaEvt
{
    private LineaEvt(string codigo, IReadOnlyDictionary<string, string> campos, IReadOnlyList<string> sueltos, string resto, string cruda)
    {
        Codigo = codigo;
        Campos = campos;
        Sueltos = sueltos;
        Resto = resto;
        Cruda = cruda;
    }

    public string Codigo { get; }
    public IReadOnlyDictionary<string, string> Campos { get; }
    public IReadOnlyList<string> Sueltos { get; }

    /// <summary>Todo lo que va detras del codigo, tal cual.</summary>
    public string Resto { get; }

    public string Cruda { get; }

    /// <summary>El valor de una clave, o "" si no esta.</summary>
    public string this[string clave] => Campos.TryGetValue(clave, out var v) ? v : "";

    public bool Tiene(string clave) => Campos.ContainsKey(clave);

    public bool Si(string clave) => this[clave] == "si";

    public int Entero(string clave, int porDefecto = 0) =>
        int.TryParse(this[clave], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n) ? n : porDefecto;

    public long Largo(string clave, long porDefecto = 0) =>
        long.TryParse(this[clave], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n) ? n : porDefecto;

    public override string ToString() => Cruda;

    /// <summary>Lee una linea; null si no es <c>EVT CODIGO ...</c>.</summary>
    public static LineaEvt? Leer(string? linea)
    {
        if (linea is null) return null;
        var t = linea.Trim();
        // Quien escribe por una tuberia desde PowerShell 5.1 puede anteponer una marca de orden de bytes (trampa 2 de
        // DISENO-DEMONIO): no se cuenta.
        t = t.TrimStart('﻿');
        if (!t.StartsWith("EVT ", StringComparison.Ordinal)) return null;
        var i = 4;
        while (i < t.Length && t[i] == ' ') i++;
        var inicio = i;
        while (i < t.Length && t[i] != ' ') i++;
        var codigo = t[inicio..i];
        if (codigo.Length == 0) return null;
        var resto = i < t.Length ? t[(i + 1)..] : "";

        var campos = new Dictionary<string, string>(StringComparer.Ordinal);
        var sueltos = new List<string>();
        while (i < t.Length)
        {
            while (i < t.Length && t[i] == ' ') i++;
            if (i >= t.Length) break;
            var k0 = i;
            while (i < t.Length && t[i] != '=' && t[i] != ' ') i++;
            if (i >= t.Length || t[i] == ' ' || i == k0)
            {
                // Sin «=» (o «=» al principio): es un trozo suelto hasta el siguiente espacio.
                while (i < t.Length && t[i] != ' ') i++;
                sueltos.Add(t[k0..i]);
                continue;
            }

            var clave = t[k0..i];
            i++; // el «=»
            string valor;
            if (i < t.Length && t[i] == '"')
            {
                i++;
                var v0 = i;
                var fin = -1;
                for (var j = i; j < t.Length; j++)
                {
                    if (t[j] == '"' && (j + 1 == t.Length || t[j + 1] == ' '))
                    {
                        fin = j;
                        break;
                    }
                }

                if (fin < 0)
                {
                    valor = t[v0..];
                    i = t.Length;
                }
                else
                {
                    valor = t[v0..fin];
                    i = fin + 1;
                }
            }
            else
            {
                var v0 = i;
                while (i < t.Length && t[i] != ' ') i++;
                valor = t[v0..i];
            }

            campos[clave] = valor;
        }

        return new LineaEvt(codigo, campos, sueltos, resto, linea);
    }
}
