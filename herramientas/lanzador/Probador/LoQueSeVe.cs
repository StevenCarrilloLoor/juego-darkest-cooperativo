// Lo que la ventana del lanzador ENSENA sin abrir «Ver detalles», comparado con su registro (lanzador.log). [29-nov-2026] Defecto 4
// del revisor en contexto limpio: desde el lienzo, la lista entera de pasos (el EDIT) va tras «Ver detalles» y lo que se ve es una
// tarjeta con los pasos, «Paso N de 5», la linea del estado Listo y el aviso de «no la cierres»; las pruebas solo comparaban el EDIT.
// Esto compara lo que se lee desde fuera de cada hija VISIBLE (WM_GETTEXT e IsWindowVisible):
//   1. todo texto visible sale del registro (el titular, la indicacion, un boton, una linea «paso:» o el nombre de un paso, la lista
//      entera) o es un rotulo fijo de la ventana («Cerrar», «Ver detalles», «Ver los pasos», «Ver la explicación», su nombre,
//      «Paso N de 5» con N de un paso del registro, «Los 5 pasos están bien» solo si el registro tiene los pasos 1 a 5); la tarjeta
//      lleva en su texto cada paso («N. Nombre» y su ultima linea con texto) ENTERO, tal cual;
//   2. se ve lo que tiene que verse: trabajando o en un informe (codigo 0 sin cerrarse sola), la tarjeta; trabajando, «Paso N de 5»;
//      en Listo (se cierra sola), la ultima linea del ultimo paso (o su nombre si no tiene).
// La regla de la tarjeta (que linea abre un paso) se reescribe aqui A PROPOSITO, sin llamar a VistaDePasos.cs: si las dos se separan,
// falla. El aviso de «no la cierres» lo dice la propia ventana (no el trabajo): va en la lista y en el registro, pero no en la tarjeta.
// [29-nov-2026] Y el ESTADO de cada paso (su icono): lo dice el trabajo en el registro («# resultado paso=N <clave>») y la tarjeta lo
// lleva en su nombre accesible (lo que lee el Narrador, un paso por linea: «Paso N, <estado>: …»), que se lee desde fuera con MSAA.
// ProblemaDeLosPasos compara las dos cosas (con las palabras escritas aqui otra vez A PROPOSITO, sin VistaDePasos), y que el Listo
// diga «Los 5 pasos están bien» solo si el registro tiene los cinco «comprobado» y, si no, la frase con el numero real (ResumenEsperado).
// Lo compilan el probador (probar-lanzador.ps1 y Arnes\mutantes-vista.ps1) y el arnes (Arnes\correr-arnes.ps1). C# 5.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace DDCoop.Lanzador.Probador
{
    /// <summary>Una hija visible de la ventana: su clase de Windows y su texto (WM_GETTEXT).</summary>
    internal sealed class Visto
    {
        public string Clase;
        public string Texto;
        public string Accesible;   // [29-nov-2026] su nombre accesible (MSAA accName), o null si no se leyo
    }

    internal static class LoQueSeVe
    {
        public const string Nombre = "Cooperativo de Darkest Dungeon";

        /// <summary>La linea que dice la ventana si se intenta cerrar mientras instala (Ventana.OnFormClosing), tal cual va al registro.</summary>
        public const string AvisoDeNoCerrar = "   (Espera, no la cierres todavía: estoy instalando el cooperativo y quedaría a medias. Esta ventana se podrá cerrar en cuanto acabe.)";

        private static readonly Regex Cabecera = new Regex("^(\\d{1,2})\\. (\\S.*)$", RegexOptions.CultureInvariant);

        /// <summary>Los pasos del registro, en orden: {«N. Nombre», su ultima linea con texto (sin espacios delante) o "", el nombre, N}.
        /// Abre paso una linea «N. …» sin espacios delante con N mayor que el del paso anterior; lo de antes del paso 1 no cuenta.</summary>
        public static List<string[]> Pasos(IEnumerable<string> lineasPaso)
        {
            var filas = new List<string[]>();
            int previo = 0;
            foreach (var l in lineasPaso)
            {
                if (l == AvisoDeNoCerrar) continue;
                var m = Cabecera.Match(l ?? "");
                if (m.Success)
                {
                    int n = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                    if (n > previo)
                    {
                        previo = n;
                        string nombre = m.Groups[2].Value.TrimEnd();
                        filas.Add(new[] { n.ToString(CultureInfo.InvariantCulture) + ". " + nombre, "", nombre, n.ToString(CultureInfo.InvariantCulture) });
                        continue;
                    }
                }

                if (filas.Count == 0) continue;
                string t = (l ?? "").Trim();
                if (t.Length > 0) filas[filas.Count - 1][1] = t;
            }

            return filas;
        }

        /// <summary>El texto de la tarjeta para esos pasos: cada «N. Nombre» y, debajo, su ultima linea (si tiene), separados por CRLF.</summary>
        public static string Tarjeta(List<string[]> filas)
        {
            var b = new StringBuilder();
            foreach (var f in filas)
            {
                if (b.Length > 0) b.Append("\r\n");
                b.Append(f[0]);
                if (f[1].Length > 0) b.Append("\r\n").Append(f[1]);
            }

            return b.ToString();
        }

        private static string Corto(string t)
        {
            t = (t ?? "").Replace("\r\n", " | ");
            return t.Length <= 120 ? t : t.Substring(0, 117) + "...";
        }

        private static string Ultimo(IList<string> r, string prefijo)
        {
            var l = r.LastOrDefault(x => x.StartsWith(prefijo, StringComparison.Ordinal));
            return l == null ? "" : l.Substring(prefijo.Length);
        }

        private static string Bloque(IList<string> r, string prefijo)
        {
            int fin = -1;
            for (int k = r.Count - 1; k >= 0; k--)
                if (r[k].StartsWith(prefijo, StringComparison.Ordinal)) { fin = k; break; }
            if (fin < 0) return "";
            int ini = fin;
            while (ini > 0 && r[ini - 1].StartsWith(prefijo, StringComparison.Ordinal)) ini--;
            var partes = new List<string>();
            for (int k = ini; k <= fin; k++) partes.Add(r[k].Substring(prefijo.Length));
            return string.Join("\r\n", partes.ToArray());
        }

        /// <summary>null si lo que se ve cuadra con el registro; si no, que no cuadra. <paramref name="aMitad"/> = la ventana se leyo
        /// mientras trabajaba y el registro DESPUES (puede llevar lineas que la ventana aun no ensena): valen la tarjeta, «Paso N de …» y
        /// la lista de cualquier trozo del principio del registro. <paramref name="total"/> = los pasos del trabajo (Trabajo.Pasos).</summary>
        public static string Problema(IEnumerable<Visto> visibles, IList<string> registro, bool aMitad, int total)
        {
            var vistos = visibles.Where(v => !string.IsNullOrEmpty(v.Texto)).ToList();
            var pasos = registro.Where(l => l.StartsWith("paso: ", StringComparison.Ordinal)).Select(l => l.Substring(6)).ToList();
            string titular = Ultimo(registro, "titular: ");
            string indicacion = Bloque(registro, "indicación: ");
            var botones = new HashSet<string>(registro.Where(l => l.StartsWith("botón: «", StringComparison.Ordinal) && l.IndexOf("» (abre ", StringComparison.Ordinal) > 8)
                .Select(l => l.Substring(8, l.IndexOf("» (abre ", StringComparison.Ordinal) - 8)));
            var rotulos = new HashSet<string> { Nombre, "Cerrar", "Ver detalles", "Ver los pasos", "Ver la explicación" };
            var filas = Pasos(pasos);
            var lineas = new HashSet<string>(pasos.Select(p => p.Trim()).Where(t => t.Length > 0));
            foreach (var f in filas) lineas.Add(f[2]);

            // Lo que vale para la tarjeta, «Paso N de …» y la lista: lo de todo el registro (o, a mitad, lo de cualquier trozo del principio).
            var tarjetas = new HashSet<string>();
            var progresos = new HashSet<string>();
            var listas = new HashSet<string>();
            for (int k = aMitad ? 0 : pasos.Count; k <= pasos.Count; k++)
            {
                var trozo = pasos.Take(k).ToList();
                var ft = Pasos(trozo);
                if (ft.Count > 0)
                {
                    tarjetas.Add(Tarjeta(ft));
                    progresos.Add("Paso " + ft[ft.Count - 1][3] + " de " + total.ToString(CultureInfo.InvariantCulture));
                }

                listas.Add(string.Concat(trozo.Select(p => p + "\r\n").ToArray()));
            }

            bool todos = filas.Count == total;
            for (int k = 0; k < filas.Count && todos; k++) todos = filas[k][3] == (k + 1).ToString(CultureInfo.InvariantCulture);
            string resumen = "Los " + total.ToString(CultureInfo.InvariantCulture) + " pasos están bien";

            // 1. Todo lo visible sale del registro (o es un rotulo de la ventana).
            foreach (var v in vistos)
            {
                bool esEdit = v.Clase.IndexOf("EDIT", StringComparison.OrdinalIgnoreCase) >= 0;
                if (esEdit)
                {
                    if (listas.Contains(v.Texto)) continue;
                    return "la lista visible (EDIT) no es la de sus lineas «paso:» (" + v.Texto.Length + " letras)";
                }

                if (v.Texto == titular || v.Texto == indicacion || botones.Contains(v.Texto) || rotulos.Contains(v.Texto) || lineas.Contains(v.Texto)) continue;
                if (tarjetas.Contains(v.Texto) || progresos.Contains(v.Texto)) continue;
                // [29-nov-2026] El resumen del Listo con el numero real («4 de 5 pasos comprobados; …»): solo el que sale de SU registro.
                if (!aMitad && v.Texto == ResumenEsperado(registro, total)) continue;
                if (v.Texto == resumen && todos) continue;
                if (v.Texto == resumen) return "ensena «" + resumen + "» y su registro no tiene los pasos 1 a " + total + " (" + filas.Count + " pasos)";
                return "ensena «" + Corto(v.Texto) + "» (" + v.Clase + "), que no esta en su registro";
            }

            // 2. Se ve lo que tiene que verse (si «Ver detalles» esta abierto, se ve la lista entera: ya comparada arriba).
            if (filas.Count == 0 || vistos.Any(v => v.Clase.IndexOf("EDIT", StringComparison.OrdinalIgnoreCase) >= 0)) return null;
            string fin = registro.FirstOrDefault(l => l.StartsWith("# fin ", StringComparison.Ordinal));
            bool listo = fin != null && fin.EndsWith(" cierre=solo", StringComparison.Ordinal);
            bool informe = fin != null && fin.StartsWith("# fin codigo=0 ", StringComparison.Ordinal) && fin.EndsWith(" cierre=persona", StringComparison.Ordinal);
            if ((fin == null || informe) && !vistos.Any(v => tarjetas.Contains(v.Texto)))
                return "no se ve la tarjeta de pasos (esperada: «" + Corto(Tarjeta(filas)) + "»)";
            if (fin == null && !vistos.Any(v => progresos.Contains(v.Texto)))
                return "no se ve «Paso N de " + total + "» mientras trabaja";
            if (listo)
            {
                var u = filas[filas.Count - 1];
                string t = u[1].Length > 0 ? u[1] : u[2];
                if (!vistos.Any(v => v.Texto == t)) return "en Listo no se ve la ultima linea del ultimo paso: «" + Corto(t) + "»";
            }

            return null;
        }

        // ---- [29-nov-2026] Lo que dice el trabajo de cada paso (leves 5 y 6 de las rondas 1 y 2 del revisor) -----------------------

        private static readonly Regex Resultado = new Regex("^# resultado paso=(\\d{1,2}) (comprobado|no-se-sabe|simulado|falta|fallo)$", RegexOptions.CultureInvariant);

        /// <summary>Lo que dijo el trabajo de cada paso en este registro: N -> clave («comprobado», «no-se-sabe», «simulado», «falta», «fallo»).</summary>
        public static Dictionary<int, string> Resultados(IEnumerable<string> registro)
        {
            var d = new Dictionary<int, string>();
            foreach (var l in registro)
            {
                var m = Resultado.Match(l ?? "");
                if (m.Success) d[int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)] = m.Groups[2].Value;
            }

            return d;
        }

        /// <summary>Las palabras con que la tarjeta dice el estado de un paso con ese resultado (escritas aqui A PROPOSITO otra vez).</summary>
        public static string Palabras(string clave)
        {
            switch (clave)
            {
                case "comprobado": return "hecho y comprobado";
                case "no-se-sabe": return "sin poder comprobarlo";
                case "simulado": return "simulado (modo comprobar)";
                case "falta": return "falta algo";
                case "fallo": return "ha fallado";
                default: return "?";
            }
        }

        /// <summary>Lo que tiene que decir la tarjeta de cada paso segun ese trozo de registro: su resultado; si acabo (empezo otro) sin
        /// resultado, «sin poder comprobarlo»; el ultimo sin resultado, «en curso» si no ha terminado o null (al terminar lo decide el tono
        /// del titular, que no va al registro: vale cualquiera MENOS «hecho y comprobado», ProblemaDeLosPasos). [29-nov-2026, ronda 4] Leve 4
        /// de la ronda 3 del revisor: antes valia cualquiera, tambien el ✓; y en Listo (se cierra sola, tono Bien o Normal) ese ultimo
        /// cuenta como «sin poder comprobarlo» para el resumen.</summary>
        private static List<string> Esperado(IList<string> registro, List<string[]> filas)
        {
            var res = Resultados(registro);
            string lineaFin = registro.FirstOrDefault(l => l.StartsWith("# fin ", StringComparison.Ordinal));
            bool fin = lineaFin != null;
            bool listo = fin && lineaFin.EndsWith(" cierre=solo", StringComparison.Ordinal);
            var r = new List<string>();
            for (int k = 0; k < filas.Count; k++)
            {
                int n = int.Parse(filas[k][3], CultureInfo.InvariantCulture);
                string clave;
                if (res.TryGetValue(n, out clave)) r.Add(Palabras(clave));
                else if (k < filas.Count - 1) r.Add("sin poder comprobarlo");
                else r.Add(fin ? (listo ? "sin poder comprobarlo" : null) : "en curso");
            }

            return r;
        }

        /// <summary>El resumen del Listo que corresponde a este registro: «Los 5 pasos están bien» SOLO si los pasos 1 a 5 tienen su
        /// «comprobado»; si no, «N de 5 pasos comprobados» y, si alguno no se pudo comprobar, «; M sin poder comprobarlo(s)». "" sin pasos;
        /// null si el ultimo paso no tiene resultado (no se puede saber desde el registro).</summary>
        public static string ResumenEsperado(IList<string> registro, int total)
        {
            var filas = Pasos(registro.Where(l => l.StartsWith("paso: ", StringComparison.Ordinal)).Select(l => l.Substring(6)));
            if (filas.Count == 0) return "";
            var esperado = Esperado(registro, filas);
            if (esperado.Any(e => e == null)) return null;
            int comprobados = esperado.Count(e => e == "hecho y comprobado");
            int noSe = esperado.Count(e => e == "sin poder comprobarlo");
            bool cinco = filas.Count == total;
            for (int k = 0; k < filas.Count && cinco; k++) cinco = filas[k][3] == (k + 1).ToString(CultureInfo.InvariantCulture);
            if (cinco && comprobados == total) return "Los " + total.ToString(CultureInfo.InvariantCulture) + " pasos están bien";
            return comprobados.ToString(CultureInfo.InvariantCulture) + " de " + total.ToString(CultureInfo.InvariantCulture) + " pasos comprobados" +
                   (noSe == 0 ? "" : "; " + noSe.ToString(CultureInfo.InvariantCulture) + (noSe == 1 ? " sin poder comprobarlo" : " sin poder comprobarlos"));
        }

        private static readonly Regex LineaAccesible = new Regex("^Paso (\\d{1,2}), ([^:]+): ", RegexOptions.CultureInvariant);

        /// <summary>null si (1) la tarjeta visible dice de cada paso, en su nombre accesible (el estado con el que pinta su icono), lo que
        /// dice el registro y (2) en Listo se ve el resumen que corresponde al registro (y no otro: «Los 5 pasos están bien» con un paso
        /// sin comprobar es un fallo). <paramref name="aMitad"/>: vale cualquier trozo del principio del registro (leido despues).</summary>
        public static string ProblemaDeLosPasos(IEnumerable<Visto> visibles, IList<string> registro, bool aMitad, int total)
        {
            var vistos = visibles.Where(v => !string.IsNullOrEmpty(v.Texto)).ToList();
            string conTarjeta = null, problema = null;
            for (int k = aMitad ? 0 : registro.Count; k <= registro.Count; k++)
            {
                var trozo = registro.Take(k).ToList();
                var filas = Pasos(trozo.Where(l => l.StartsWith("paso: ", StringComparison.Ordinal)).Select(l => l.Substring(6)));
                if (filas.Count == 0) continue;
                string tarjeta = Tarjeta(filas);
                var v = vistos.FirstOrDefault(x => x.Texto == tarjeta);
                if (v == null) continue;
                conTarjeta = tarjeta;
                if (v.Accesible == null)
                {
                    problema = "no se pudo leer el nombre accesible de la tarjeta (MSAA)";
                    continue;
                }

                var dichos = v.Accesible.Replace("\r\n", "\n").Split('\n').Select(l => LineaAccesible.Match(l)).ToList();
                var esperado = Esperado(trozo, filas);
                bool igual = dichos.Count == filas.Count && dichos.All(m => m.Success);
                // [29-nov-2026, ronda 4] Mas estricta (leve 4 de la ronda 3 del revisor): donde vale «cualquiera» (el ultimo, terminado y sin
                // resultado), ya no vale «hecho y comprobado»: ningun ✓ sin su «comprobado» en el registro.
                for (int j = 0; j < filas.Count && igual; j++)
                    igual = dichos[j].Groups[1].Value == filas[j][3] && (esperado[j] == null ? dichos[j].Groups[2].Value != "hecho y comprobado" : dichos[j].Groups[2].Value == esperado[j]);
                if (igual)
                {
                    problema = null;
                    break;
                }

                problema = "la tarjeta dice de sus pasos «" + Corto(string.Join(" | ", dichos.Select(m => m.Success ? m.Groups[1].Value + ": " + m.Groups[2].Value : "?").ToArray())) +
                           "» y su registro dice «" + string.Join(" | ", filas.Select((f, j) => f[3] + ": " + (esperado[j] ?? "(cualquiera menos «hecho y comprobado»)")).ToArray()) + "»";
            }

            if (problema != null) return problema;
            if (conTarjeta == null && vistos.Any(v => v.Accesible != null && v.Accesible.StartsWith("Paso ", StringComparison.Ordinal) && LineaAccesible.IsMatch(v.Accesible)))
                return "se ve una tarjeta de pasos que no es la de su registro";

            // (2) El resumen del Listo.
            string fin = registro.FirstOrDefault(l => l.StartsWith("# fin ", StringComparison.Ordinal));
            bool listo = fin != null && fin.EndsWith(" cierre=solo", StringComparison.Ordinal);
            string resumen = ResumenEsperado(registro, total);
            // [29-nov-2026, ronda 4] Mas estricta (leve 4 de la ronda 3 del revisor): «Los N pasos están bien» SOLO si el registro tiene los
            // N «comprobado», aunque no se pueda calcular el resumen (antes, sin resumen, valia cualquier frase).
            string todosBien = "Los " + total.ToString(CultureInfo.InvariantCulture) + " pasos están bien";
            var dicho = Resultados(registro);
            bool losN = Enumerable.Range(1, total).All(n => dicho.ContainsKey(n) && dicho[n] == "comprobado");
            if (!losN && vistos.Any(v => v.Texto == todosBien)) return "ensena «" + todosBien + "» y su registro no tiene los " + total + " «comprobado»";
            var frase = new Regex("^(Los \\d+ pasos están bien|\\d+ de \\d+ pasos comprobados.*)$", RegexOptions.CultureInvariant);
            foreach (var v in vistos)
                if (frase.IsMatch(v.Texto) && resumen != null && v.Texto != resumen)
                    return "ensena «" + v.Texto + "» y su registro dice «" + resumen + "»";
            if (listo && !string.IsNullOrEmpty(resumen) && !vistos.Any(v => v.Texto == resumen)) return "en Listo no se ve «" + resumen + "»";
            return null;
        }

        // ---- [29-nov-2026, ronda 4] En Listo, cual no se pudo comprobar y por que (leve 2 de la ronda 3 del revisor) ----------------

        /// <summary>Lo que el Listo tiene que ensenar ENTERO, ademas de su resumen («4 de 5 pasos comprobados; 1 sin poder comprobarlo» no
        /// dice cual ni por que): la ultima linea con texto de cada paso que, segun el registro, no se pudo comprobar (su «# resultado» es
        /// «no-se-sabe», o acabo sin resultado), en orden; menos la del ultimo paso, que ya es la linea del Listo. Son lineas «paso:» del
        /// registro tal cual (p. ej. «Lo que no he podido comprobar: que el paquete sea el que preparó Steven (…)»). Vacia si el registro no
        /// acaba en Listo (cierre=solo).</summary>
        public static List<string> PorQueEsperado(IList<string> registro)
        {
            var r = new List<string>();
            string fin = registro.FirstOrDefault(l => l.StartsWith("# fin ", StringComparison.Ordinal));
            if (fin == null || !fin.EndsWith(" cierre=solo", StringComparison.Ordinal)) return r;
            var filas = Pasos(registro.Where(l => l.StartsWith("paso: ", StringComparison.Ordinal)).Select(l => l.Substring(6)));
            var esperado = Esperado(registro, filas);
            for (int k = 0; k < filas.Count - 1; k++)
                if (esperado[k] == "sin poder comprobarlo" && filas[k][1].Length > 0) r.Add(filas[k][1]);
            return r;
        }

        /// <summary>null si cada linea de <see cref="PorQueEsperado"/> se ve, entera y tal cual, en un control visible; si no, cual falta.</summary>
        public static string ProblemaDelPorQue(IEnumerable<Visto> visibles, IList<string> registro)
        {
            var vistos = visibles.Where(v => !string.IsNullOrEmpty(v.Texto)).ToList();
            foreach (var t in PorQueEsperado(registro))
                if (!vistos.Any(v => v.Texto == t)) return "en Listo no se ve, entero, lo que no se pudo comprobar: «" + Corto(t) + "»";
            return null;
        }
    }
}
