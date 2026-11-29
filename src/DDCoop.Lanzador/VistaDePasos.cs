// Lanzador de un clic: lo que la ventana saca de lo que YA dice el trabajo (C# 5, sin ventanas, sin disco). [28-nov-2026, lienzo]
// La ventana solo ensena textos que van al registro tal cual (lanzador.log); esta parte decide COMO se ensenan:
//   - la tarjeta de pasos: cada linea «N. …» de la lista abre un paso (N mayor que el anterior); su ultima linea con texto
//     es lo que se ve debajo de su nombre. El estado sale del ORDEN, nunca de la redaccion: un paso esta hecho si despues
//     empezo otro (el trabajo solo pasa al siguiente si el anterior salio bien); el ultimo esta en curso mientras se
//     trabaja, y al terminar toma el tono del ultimo titular (Bien = hecho, Mal = fallo, Aviso = falta algo de la persona,
//     Normal = sin confirmar, p. ej. la App que tarda en abrirse);
//   - el aspecto de la ventana (trabajando, listo, fallo, aviso o informe) por si termino, si se cierra sola y el tono;
//   - el papel de cada parrafo de la indicacion (cuerpo, recuadro, nota o caja de error) por su posicion.
// No inventa datos: lo que el lienzo aprobado ensena y la logica no da (porcentaje de avance, «Paso N de 4») no sale.
// Este fichero lo compila tambien el probador (herramientas\lanzador\Probador, PruebasDeLaVentana.cs).
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace DDCoop.Lanzador
{
    /// <summary>El tono del titular. [28-nov-2026] Aviso: falta algo que hace la persona (otro usuario de Windows, el programa de Microsoft,
    /// el juego, cerrar la App); no es un fallo del cooperativo. No va al registro: solo cambia el aspecto.</summary>
    internal enum Tono
    {
        Normal,
        Bien,
        Mal,
        Aviso,
    }

    internal enum EstadoDelPaso
    {
        Hecho,
        EnCurso,
        Fallo,
        Aviso,
        SinConfirmar,
    }

    /// <summary>Un paso de la tarjeta: su numero, su nombre (la linea «N. …» sin el numero) y su ultima linea con texto (o "").</summary>
    internal sealed class FilaDePaso
    {
        public int Numero;
        public string Nombre;
        public string Ultima;
        public EstadoDelPaso Estado;
    }

    /// <summary>Los estados del lienzo aprobado: Trabajando = «Main» (primera vez), Listo, Fallo, Aviso = OneDrive / FaltaPrograma /
    /// FaltaJuego (y los demas en que la persona tiene que hacer algo) e Informe = terminado sin cerrarse solo y sin fallo (los
    /// resultados de --comprobar y la ayuda; el lienzo no los dibuja: se ensenan como «Main» con botones).</summary>
    internal enum Aspecto
    {
        Trabajando,
        Listo,
        Fallo,
        Aviso,
        Informe,
    }

    internal enum PapelDelParrafo
    {
        Cuerpo,
        Recuadro,
        Nota,
        Error,
    }

    internal static class VistaDePasos
    {
        private static readonly Regex Cabecera = new Regex("^(\\d{1,2})\\. (\\S.*)$", RegexOptions.CultureInvariant);

        /// <summary>¿Es «N. Nombre» (sin espacios delante)? El instalador va sangrado y las notas de la ventana tambien.</summary>
        public static bool EsCabecera(string linea, out int numero, out string nombre)
        {
            numero = 0;
            nombre = null;
            if (linea == null) return false;
            var m = Cabecera.Match(linea);
            if (!m.Success) return false;
            numero = int.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
            nombre = m.Groups[2].Value.TrimEnd();
            return true;
        }

        /// <summary>Los pasos empezados, en orden. Una linea «N. …» con N que no sube no abre paso (cuenta como linea del paso abierto).</summary>
        public static List<FilaDePaso> Filas(IList<string> lineas, bool terminado, Tono tonoFinal)
        {
            var filas = new List<FilaDePaso>();
            FilaDePaso actual = null;
            if (lineas != null)
            {
                foreach (var l in lineas)
                {
                    int n;
                    string nombre;
                    if (EsCabecera(l, out n, out nombre) && (actual == null || n > actual.Numero))
                    {
                        actual = new FilaDePaso { Numero = n, Nombre = nombre, Ultima = "", Estado = EstadoDelPaso.Hecho };
                        filas.Add(actual);
                        continue;
                    }

                    if (actual == null) continue;   // lo de antes del paso 1 (usuario de Windows, modo comprobar) va solo a los detalles
                    string t = (l ?? "").Trim();
                    if (t.Length > 0) actual.Ultima = t;
                }
            }

            if (filas.Count > 0)
            {
                var ultima = filas[filas.Count - 1];
                if (!terminado) ultima.Estado = EstadoDelPaso.EnCurso;
                else if (tonoFinal == Tono.Bien) ultima.Estado = EstadoDelPaso.Hecho;
                else if (tonoFinal == Tono.Mal) ultima.Estado = EstadoDelPaso.Fallo;
                else if (tonoFinal == Tono.Aviso) ultima.Estado = EstadoDelPaso.Aviso;
                else ultima.Estado = EstadoDelPaso.SinConfirmar;
            }

            return filas;
        }

        public static Aspecto AspectoDe(bool terminado, bool cerrarSola, Tono tono)
        {
            if (!terminado) return Aspecto.Trabajando;
            if (cerrarSola) return Aspecto.Listo;
            if (tono == Tono.Mal) return Aspecto.Fallo;
            if (tono == Tono.Aviso) return Aspecto.Aviso;
            return Aspecto.Informe;
        }

        /// <summary>«Paso 4 de 5» (el del ultimo paso empezado); "" si aun no empezo ninguno.</summary>
        public static string Progreso(IList<FilaDePaso> filas, int total)
        {
            if (filas == null || filas.Count == 0) return "";
            return "Paso " + filas[filas.Count - 1].Numero + " de " + total;
        }

        /// <summary>Si estan los <paramref name="total"/> pasos y todos hechos («Los 5 pasos están bien» del estado Listo).</summary>
        public static bool TodosBien(IList<FilaDePaso> filas, int total)
        {
            if (filas == null || filas.Count != total) return false;
            foreach (var f in filas)
                if (f.Estado != EstadoDelPaso.Hecho) return false;
            return true;
        }

        /// <summary>Lo que dice el estado Listo debajo del titular: la ultima linea del ultimo paso (p. ej. «Abierta. Esta ventana se
        /// cierra sola.») o, si no tiene, su nombre (p. ej. «La App del cooperativo ya estaba abierta: …»).</summary>
        public static string TextoDelListo(IList<FilaDePaso> filas)
        {
            if (filas == null || filas.Count == 0) return "";
            var f = filas[filas.Count - 1];
            return f.Ultima.Length > 0 ? f.Ultima : f.Nombre;
        }

        /// <summary>Los parrafos de una indicacion: separados por una linea en blanco; dentro de cada uno se conservan sus saltos.</summary>
        public static List<string> Parrafos(string indicacion)
        {
            var r = new List<string>();
            if (string.IsNullOrEmpty(indicacion)) return r;
            foreach (var p in indicacion.Replace("\r\n", "\n").Split(new[] { "\n\n" }, StringSplitOptions.None))
            {
                string t = p.Trim('\n');
                if (t.Trim().Length > 0) r.Add(t.Replace("\n", "\r\n"));
            }

            return r;
        }

        /// <summary>El papel de cada parrafo. Fallo: el primero (lo que fallo) en la caja roja y el resto, cuerpo. Aviso: el primero,
        /// cuerpo; los del medio, en recuadro (como la lista del lienzo); con tres o mas, el ultimo es la nota tenue. El resto: cuerpo.</summary>
        public static List<PapelDelParrafo> Papeles(Aspecto aspecto, int parrafos)
        {
            var r = new List<PapelDelParrafo>();
            for (int k = 0; k < parrafos; k++)
            {
                if (aspecto == Aspecto.Fallo) r.Add(k == 0 ? PapelDelParrafo.Error : PapelDelParrafo.Cuerpo);
                else if (aspecto == Aspecto.Aviso && k > 0) r.Add(parrafos >= 3 && k == parrafos - 1 ? PapelDelParrafo.Nota : PapelDelParrafo.Recuadro);
                else r.Add(PapelDelParrafo.Cuerpo);
            }

            return r;
        }
    }
}
