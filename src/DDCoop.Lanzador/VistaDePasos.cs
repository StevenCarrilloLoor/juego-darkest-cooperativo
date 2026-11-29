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
// [29-nov-2026] Leves 5 y 6 de las rondas 1 y 2 del revisor: el ✓ salia del ORDEN y afirmaba mas que el registro (el paso 3 con
// «Steam no dice si está entero», lo simulado de --comprobar, el paso 4 sin su «.sha256»). Ahora el TRABAJO dice como acabo cada paso
// (IPantalla.Resultado, que va al registro como «# resultado paso=N <clave>») y la ventana solo lo pinta: comprobado (✓), no se sabe
// (otro icono, oro), simulado (otro icono, neutro), falta algo de la persona y fallo (✕). Un paso que ya acabo y del que el trabajo no
// dijo nada se pinta como «no se sabe», nunca con ✓ (Filas con resultados). «Los 5 pasos están bien» solo si los cinco estan
// comprobados; si no, la frase dice el numero real (Resumen). La linea de un paso que «no se sabe» no se recorta (LineasVisibles).
// Este fichero lo compila tambien el probador (herramientas\lanzador\Probador, PruebasDeLaVentana.cs).
using System;
using System.Collections.Generic;
using System.Drawing;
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
        Hecho,          // hecho y comprobado (✓)
        EnCurso,
        Fallo,
        Aviso,          // falta algo que hace la persona
        SinConfirmar,   // el ultimo paso, terminado con tono Normal y sin resultado del trabajo: no se sabe
        NoSeSabe,       // [29-nov-2026] hecho (o mirado) sin poder comprobarlo
        Simulado,       // [29-nov-2026] --comprobar: lo haria, no se ha hecho
    }

    /// <summary>[29-nov-2026] Como acabo un paso, segun el TRABAJO (Trabajo.cs llama a IPantalla.Resultado). Va al registro como
    /// «# resultado paso=N &lt;clave&gt;» (<see cref="VistaDePasos.Anotacion"/>); la ventana solo lo pinta.</summary>
    internal enum ResultadoDelPaso
    {
        Comprobado,   // hecho y comprobado
        NoSeSabe,     // hecho o mirado, pero sin poder comprobarlo (p. ej. Steam no dice si el juego esta entero; el paquete sin su .sha256)
        Simulado,     // --comprobar: lo haria, no se ha hecho
        Falta,        // falta algo que hace la persona (otro usuario, el programa de Microsoft, el juego, cerrar la App)
        Fallo,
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

        // ---- [29-nov-2026] Lo que dice el trabajo de cada paso ----------------------------------------------------------------

        /// <summary>Lo que va al registro detras de «# »: «resultado paso=N &lt;clave&gt;».</summary>
        public static string Anotacion(int paso, ResultadoDelPaso resultado)
        {
            return "resultado paso=" + paso.ToString(System.Globalization.CultureInfo.InvariantCulture) + " " + Clave(resultado);
        }

        public static string Clave(ResultadoDelPaso r)
        {
            switch (r)
            {
                case ResultadoDelPaso.Comprobado: return "comprobado";
                case ResultadoDelPaso.NoSeSabe: return "no-se-sabe";
                case ResultadoDelPaso.Simulado: return "simulado";
                case ResultadoDelPaso.Falta: return "falta";
                default: return "fallo";
            }
        }

        private static readonly Regex LineaDeResultado = new Regex("^# resultado paso=(\\d{1,2}) (comprobado|no-se-sabe|simulado|falta|fallo)$", RegexOptions.CultureInvariant);

        /// <summary>Lee una linea del registro «# resultado paso=N &lt;clave&gt;» (sin la hora delante). false si no lo es.</summary>
        public static bool LeerResultado(string linea, out int paso, out ResultadoDelPaso resultado)
        {
            paso = 0;
            resultado = ResultadoDelPaso.Fallo;
            if (linea == null) return false;
            var m = LineaDeResultado.Match(linea);
            if (!m.Success) return false;
            paso = int.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
            foreach (ResultadoDelPaso r in Enum.GetValues(typeof(ResultadoDelPaso)))
                if (Clave(r) == m.Groups[2].Value) resultado = r;
            return true;
        }

        /// <summary>El estado (el icono) de cada resultado.</summary>
        public static EstadoDelPaso EstadoDe(ResultadoDelPaso r)
        {
            switch (r)
            {
                case ResultadoDelPaso.Comprobado: return EstadoDelPaso.Hecho;
                case ResultadoDelPaso.NoSeSabe: return EstadoDelPaso.NoSeSabe;
                case ResultadoDelPaso.Simulado: return EstadoDelPaso.Simulado;
                case ResultadoDelPaso.Falta: return EstadoDelPaso.Aviso;
                default: return EstadoDelPaso.Fallo;
            }
        }

        /// <summary>Los pasos con el estado que dice el TRABAJO: el de su resultado si lo dijo; si un paso ya acabo (empezo otro) y no lo
        /// dijo, «no se sabe» (no se afirma lo que nadie comprobo); el ultimo sin resultado, como <see cref="Filas(IList{string},bool,Tono)"/>
        /// (en curso mientras trabaja; al terminar, por el tono del ultimo titular), salvo el ✓: [ronda 4] con tono Bien y sin su
        /// «comprobado», «sin confirmar». Ningun paso lleva ✓ sin su «# resultado paso=N comprobado».</summary>
        public static List<FilaDePaso> Filas(IList<string> lineas, IDictionary<int, ResultadoDelPaso> resultados, bool terminado, Tono tonoFinal)
        {
            var filas = Filas(lineas, terminado, tonoFinal);
            if (resultados == null) return filas;
            for (int k = 0; k < filas.Count; k++)
            {
                ResultadoDelPaso r;
                if (resultados.TryGetValue(filas[k].Numero, out r)) filas[k].Estado = EstadoDe(r);
                else if (k < filas.Count - 1) filas[k].Estado = EstadoDelPaso.NoSeSabe;
            }

            // [29-nov-2026, ronda 4] Leve 4 de la ronda 3 del revisor: ningun paso con ✓ sin su «comprobado», tampoco el ultimo (sin
            // resultado tomaba el ✓ del tono Bien del titular y contaba para «Los 5 pasos están bien»): el tono no comprueba nada.
            foreach (var f in filas)
            {
                ResultadoDelPaso dicho;
                if (f.Estado == EstadoDelPaso.Hecho && !(resultados.TryGetValue(f.Numero, out dicho) && dicho == ResultadoDelPaso.Comprobado)) f.Estado = EstadoDelPaso.SinConfirmar;
            }

            return filas;
        }

        /// <summary>¿Es un «no se sabe»? (sin poder comprobarlo, o el ultimo sin confirmar)</summary>
        public static bool NoSeSabe(EstadoDelPaso e)
        {
            return e == EstadoDelPaso.NoSeSabe || e == EstadoDelPaso.SinConfirmar;
        }

        /// <summary>Cuantas lineas ensena la tarjeta de la ultima linea de un paso: una (con «…» si no cabe) o, si «no se sabe», todas las
        /// que necesite: lo que no se sabe nunca se recorta.</summary>
        public static int LineasVisibles(EstadoDelPaso e)
        {
            return NoSeSabe(e) ? int.MaxValue : 1;
        }

        /// <summary>Lo que dicen del estado de cada paso el nombre accesible de la tarjeta (lo que lee el Narrador) y las pruebas.</summary>
        public static string Llano(EstadoDelPaso e)
        {
            switch (e)
            {
                case EstadoDelPaso.Hecho: return "hecho y comprobado";
                case EstadoDelPaso.EnCurso: return "en curso";
                case EstadoDelPaso.Fallo: return "ha fallado";
                case EstadoDelPaso.Aviso: return "falta algo";
                case EstadoDelPaso.NoSeSabe: return "sin poder comprobarlo";
                case EstadoDelPaso.Simulado: return "simulado (modo comprobar)";
                default: return "sin confirmar";
            }
        }

        /// <summary>La frase del estado Listo bajo el texto: «Los 5 pasos están bien» SOLO si estan los <paramref name="total"/> y todos
        /// hechos y comprobados; si no, el numero real: «4 de 5 pasos comprobados; 1 sin poder comprobarlo». Sin pasos, "".</summary>
        public static string Resumen(IList<FilaDePaso> filas, int total)
        {
            if (filas == null || filas.Count == 0) return "";
            if (TodosBien(filas, total)) return "Los " + total + " pasos están bien";
            int hechos = 0, noSe = 0;
            foreach (var f in filas)
            {
                if (f.Estado == EstadoDelPaso.Hecho) hechos++;
                else if (NoSeSabe(f.Estado)) noSe++;
            }

            return hechos + " de " + total + " pasos comprobados" + (noSe == 0 ? "" : "; " + noSe + (noSe == 1 ? " sin poder comprobarlo" : " sin poder comprobarlos"));
        }

        /// <summary>[29-nov-2026, ronda 4] Lo que el Listo ensena debajo de <see cref="Resumen"/> para decir CUAL no se pudo comprobar y POR
        /// QUE (leve 2 de la ronda 3 del revisor: «4 de 5 pasos comprobados; 1 sin poder comprobarlo» no lo decia y la ventana se cierra
        /// sola): la ultima linea de cada paso que «no se sabe», tal cual la dijo el trabajo (p. ej. «Lo que no he podido comprobar: que el
        /// paquete sea el que preparó Steven (…)»), en orden; menos la del ultimo paso, que ya es <see cref="TextoDelListo"/>. Sin
        /// texto propio: solo lineas del registro.</summary>
        public static List<string> PorQueDelListo(IList<FilaDePaso> filas)
        {
            var r = new List<string>();
            if (filas == null) return r;
            for (int k = 0; k < filas.Count - 1; k++)
                if (NoSeSabe(filas[k].Estado) && filas[k].Ultima.Length > 0) r.Add(filas[k].Ultima);
            return r;
        }

        /// <summary>El icono delante de <see cref="Resumen"/>: ✓ si estan todos bien; si no, el de «no se sabe».</summary>
        public static EstadoDelPaso MarcaDelResumen(IList<FilaDePaso> filas, int total)
        {
            return TodosBien(filas, total) ? EstadoDelPaso.Hecho : EstadoDelPaso.NoSeSabe;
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

    /// <summary>[29-nov-2026, ronda 4] Donde queda la ventana cuando cambia de alto (crece porque no cabe lo que dice, o encoge al terminar).
    /// Logica pura (la prueba el probador sin ensenar ninguna ventana); la usa Ventana.MaquetarUnaVez. Con --fuera-de-pantalla la ventana
    /// no la llama: se queda en -32000.</summary>
    internal static class Colocacion
    {
        /// <summary>La ventana <paramref name="ventana"/> con el alto <paramref name="altoNuevo"/>: crece (o encoge) por igual arriba y
        /// abajo, sin moverse de lado ni cambiar de ancho, y se queda ENTERA dentro del area de trabajo <paramref name="area"/> (la de su
        /// pantalla, sin la barra de tareas): ni el pie con los botones por debajo (leve 7 de la ronda 3 del revisor: arrastrada hacia
        /// abajo, crecer la sacaba) ni la barra de titulo por arriba. Si no cabe entera, el pie a la vista (acaba en el borde de abajo).</summary>
        public static Rectangle AlCambiarDeAlto(Rectangle ventana, int altoNuevo, Rectangle area)
        {
            int arriba = ventana.Top - (altoNuevo - ventana.Height) / 2;
            if (altoNuevo > area.Height) arriba = area.Bottom - altoNuevo;       // no cabe entera: el pie a la vista
            else if (arriba + altoNuevo > area.Bottom) arriba = area.Bottom - altoNuevo;   // el pie, dentro
            else if (arriba < area.Top) arriba = area.Top;                       // la barra de titulo, dentro
            return new Rectangle(ventana.Left, arriba, ventana.Width, altoNuevo);
        }
    }
}
