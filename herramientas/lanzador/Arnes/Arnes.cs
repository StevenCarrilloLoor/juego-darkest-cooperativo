// Arnes de capturas de la ventana del lanzador (28-nov-2026; docs\LANZADOR-LIENZO.md). Lo compila y corre correr-arnes.ps1 con TODAS
// las fuentes de src\DDCoop.Lanzador y /main:DDCoop.Lanzador.Arnes.Principal (C# 5, csc de Windows). No arranca el trabajo (Ventana.ArrancarTrabajo =
// false): le DICTA a la ventana las mismas llamadas que hizo el trabajo de verdad, leidas de un lanzador.log real de probar-lanzador.ps1
// (titular, paso, indicacion, boton, # ocupado, # fin). Ventana fuera de la pantalla y sin coger el foco; PNG con Control.DrawToBitmap.
// Ademas: el contrato con las pruebas (lo mismo que CompararVentana del probador, por WM_GETTEXT), que nada se corte, el orden de Tab,
// la barra de titulo (WM_NCHITTEST), la «✕»/SC_CLOSE, Alt+F4, Esc e Intro, y los estilos de la ventana para la barra de tareas.
// [29-nov-2026] Y lo que encontro el revisor en contexto limpio: lo que se VE sin abrir «Ver detalles» sale del registro
// (Probador\LoQueSeVe.cs, el mismo que usa probar-lanzador), minimizar y restaurar, el aviso de «no la cierres» y «Ver detalles»
// abierto cuando acaba en fallo o aviso (seccion 6), y la barra de avance con Contraste alto (seccion 4).
// [29-nov-2026, ronda 2 del revisor] Restaurar cuando, minimizada, cambio lo que necesita de alto (seccion 7), y «nada cortado» mira
// tambien donde esta DE VERDAD cada hija (GetWindowRect frente a Bounds: FueraDeSuSitio). Seccion 8: el estado de cada paso sale de
// lo que dijo el trabajo («# resultado»), iconos pixel a pixel, la linea de «no se sabe» entera, el resumen del Listo y el contraste
// (necesita los registros de una e2e de la ronda 3). Seccion 9: «Ver detalles» con letra grande sin dos desplazamientos anidados.
// Uso: arnes.exe <registro.log> <registro-paquete-roto.log> <carpeta lienzo png> <salida>
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using DDCoop.Lanzador.Probador;

namespace DDCoop.Lanzador.Arnes
{
    internal static class Principal
    {
        private static int _fallos, _oks;
        private static StreamWriter _informe;

        private static void Decir(string t)
        {
            Console.WriteLine(t);
            _informe.WriteLine(t);
            _informe.Flush();
        }

        private static bool Comprobar(bool si, string t)
        {
            if (si) { _oks++; Decir("  [ok] " + t); }
            else { _fallos++; Decir("  [FALLO] " + t); }
            return si;
        }

        [STAThread]
        private static int Main(string[] args)
        {
            Console.OutputEncoding = new UTF8Encoding(false);
            Nativo.SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            string log = args[0], logRoto = args[1], lienzo = args[2], salida = args[3];
            Directory.CreateDirectory(salida);
            _informe = new StreamWriter(Path.Combine(salida, "arnes.txt"), false, new UTF8Encoding(false));
            Decir("=== arnes de la ventana del lanzador (" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + ") ===");
            Decir("Este PC: escala de Windows " + Ventana.EscalaDeWindows().ToString("0.00", CultureInfo.InvariantCulture) + ", texto " +
                  Ventana.TextoDeWindows().ToString("0.00", CultureInfo.InvariantCulture) + ", Contraste alto " + SystemInformation.HighContrast +
                  ", area de trabajo " + Screen.PrimaryScreen.WorkingArea + ", MessageBoxFont " + SystemFonts.MessageBoxFont.Name + " " + SystemFonts.MessageBoxFont.SizeInPoints + " pt");

            var sesiones = Sesiones(log);
            var rotas = Sesiones(logRoto);
            Decir("registro: " + sesiones.Count + " sesiones; paquete roto: " + rotas.Count + " sesiones");
            // [29-nov-2026] «solo-resultados» (5.º argumento): solo la seccion 8, para los mutantes de la ventana (Arnes\mutantes-vista.ps1).
            if (args.Length > 4 && args[4] == "solo-resultados")
            {
                LoQueNoSeSabe(sesiones, salida);
                Decir("");
                Decir("RESULTADO: " + (_fallos == 0 ? "BIEN" : "MAL") + " (" + _oks + " comprobaciones, " + _fallos + " fallos; solo la seccion 8)");
                _informe.Dispose();
                return _fallos == 0 ? 0 : 1;
            }

            // [29-nov-2026, ronda 4] «solo-volver»: solo la seccion 10 (cerrar «Ver detalles» con letra enorme), para probarla rapido.
            if (args.Length > 4 && args[4] == "solo-volver")
            {
                VolverDeLosDetalles(sesiones, rotas, salida);
                Decir("");
                Decir("RESULTADO: " + (_fallos == 0 ? "BIEN" : "MAL") + " (" + _oks + " comprobaciones, " + _fallos + " fallos; solo la seccion 10)");
                _informe.Dispose();
                return _fallos == 0 ? 0 : 1;
            }

            var instalacion = sesiones.First(s => s.Any(l => l.StartsWith("titular: Preparando", StringComparison.Ordinal)) && Motivo(s) == "app-abierta");
            int copiando = instalacion.FindIndex(l => l.StartsWith("paso:    Copiando el paquete a", StringComparison.Ordinal));
            var estados = new List<Estado>
            {
                new Estado("Main", instalacion, copiando + 1),
                new Estado("Listo", instalacion, -1),
                new Estado("Fallo", rotas.First(s => Motivo(s).StartsWith("instalador codigo=", StringComparison.Ordinal)), -1),
                new Estado("OneDrive", sesiones.First(s => Motivo(s) == "documentos"), -1),
                new Estado("FaltaPrograma", sesiones.First(s => Motivo(s) == "runtime"), -1),
                new Estado("FaltaJuego", sesiones.First(s => Motivo(s) == "juego"), -1),
            };

            // 1. Los seis estados del lienzo a 96, 144 y 192 ppp, con su par lado a lado.
            foreach (var z in new[] { 1f, 1.25f, 1.5f, 2f })
            {
                int ppp = (int)Math.Round(96 * z);
                Decir("");
                Decir("--- zoom " + z.ToString("0.##", CultureInfo.InvariantCulture) + " (" + ppp + " ppp) ---");
                foreach (var e in estados)
                {
                    string png = Path.Combine(salida, e.Nombre + "-ventana-" + ppp + ".png");
                    using (var v = Reproducir(e, z, salida))
                    {
                        Capturar(v, png);
                        Contrato(e, v, e.Nombre + " a " + ppp + " ppp");
                        SeVe(e, v, e.Nombre + " a " + ppp + " ppp");
                        NadaCortado(v, e.Nombre + " a " + ppp + " ppp");
                        Decir("    " + e.Nombre + ": ventana " + v.Width + "x" + v.Height + " -> " + png);
                    }

                    string pngLienzo = Path.Combine(lienzo, e.Nombre + "-lienzo-" + ppp + ".png");
                    if (File.Exists(pngLienzo)) Par(pngLienzo, png, Path.Combine(salida, "par-" + e.Nombre + "-" + ppp + ".png"), e.Nombre, ppp);
                }
            }

            // 2. Letra grande: «Hacer el texto mas grande» al 225 % con escala 100 %, 150 % (la de este PC) y 200 %.
            Decir("");
            Decir("--- letra grande (zoom = escala x texto) ---");
            foreach (var z in new[] { 2.25f, 3.375f, 4.5f })
            {
                foreach (var e in estados)
                {
                    string png = Path.Combine(salida, "grande-" + e.Nombre + "-zoom" + z.ToString("0.###", CultureInfo.InvariantCulture) + ".png");
                    using (var v = Reproducir(e, z, salida))
                    {
                        Capturar(v, png);
                        Contrato(e, v, e.Nombre + " a zoom " + z.ToString("0.###", CultureInfo.InvariantCulture));
                        SeVe(e, v, e.Nombre + " a zoom " + z.ToString("0.###", CultureInfo.InvariantCulture));
                        NadaCortado(v, e.Nombre + " a zoom " + z.ToString("0.###", CultureInfo.InvariantCulture));
                        var cuerpo = v.Controls.OfType<Panel>().First();
                        Decir("    " + e.Nombre + " zoom " + z.ToString("0.###", CultureInfo.InvariantCulture) + ": ventana " + v.Width + "x" + v.Height + ", cuerpo desplazable=" + cuerpo.AutoScroll + " -> " + Path.GetFileName(png));
                    }
                }
            }

            // 3. Todas las demas sesiones de los dos registros (estados que el lienzo no dibuja), a 96 ppp.
            Decir("");
            Decir("--- el resto de estados de los registros, a 96 ppp ---");
            int k = 0;
            foreach (var s in sesiones.Concat(rotas))
            {
                k++;
                var e = new Estado("sesion" + k.ToString("00", CultureInfo.InvariantCulture) + "-" + Motivo(s).Replace(' ', '_').Replace('=', '-'), s, -1);
                string png = Path.Combine(salida, "otros-" + e.Nombre + ".png");
                using (var v = Reproducir(e, 1f, salida))
                {
                    Capturar(v, png);
                    Contrato(e, v, e.Nombre);
                    SeVe(e, v, e.Nombre);
                    NadaCortado(v, e.Nombre);
                }
            }

            // 4. Contraste alto (forzado: los colores del sistema de ahora, sin tocar el ajuste de Windows).
            Decir("");
            Decir("--- contraste alto (colores del sistema) ---");
            Paleta.ContrasteAltoForzado = true;
            foreach (var e in estados)
                using (var v = Reproducir(e, 1f, salida))
                    Capturar(v, Path.Combine(salida, "contraste-" + e.Nombre + ".png"));
            // [29-nov-2026] Defecto 7 del revisor: con Contraste alto la pista y el trozo eran los dos WindowText (una barra llena y
            // quieta, como «terminado»). Se miran los pixeles de la barra en la captura: tiene que haber trozo Y pista, de colores distintos.
            using (var v = Reproducir(estados.First(e => e.Nombre == "Main"), 1f, salida))
                Comprobar(BarraConDosColores(v, SystemColors.Highlight, SystemColors.Window, "Contraste alto"),
                    "Contraste alto: la barra de avance tiene trozo (Highlight) y pista (Window): no parece llena ni terminada");
            Paleta.ContrasteAltoForzado = false;
            using (var v = Reproducir(estados.First(e => e.Nombre == "Main"), 1f, salida))
            {
                var p = Paleta.DelLienzo();
                Comprobar(BarraConDosColores(v, p.OroApagado, p.Divisor, "lienzo"), "sin Contraste alto la barra sigue como el lienzo: trozo oro apagado sobre la pista");
            }

            // Sin «Mostrar animaciones en Windows»: la barra de avance son rayas quietas (sin porcentaje ni movimiento).
            using (var v = Reproducir(estados.First(e => e.Nombre == "Main"), 1f, salida))
            {
                var t = Todos(v).OfType<TarjetaDePasos>().First();
                t.BarraConRayas = true;
                t.Invalidate();
                Capturar(v, Path.Combine(salida, "Main-sin-animaciones-96.png"));
                Comprobar(t.HayEnCurso && !t.Barra.IsEmpty, "Main sin animaciones: el paso en curso tiene su barra (rayas quietas)");
            }

            // 5. Vista de detalles, foco visible y teclado.
            Decir("");
            Decir("--- detalles, foco y teclado ---");
            Teclado(estados, salida);

            // 6. Lo que encontro el revisor en contexto limpio (29-nov-2026).
            Decir("");
            Decir("--- lo que encontro el revisor: minimizar, el aviso de no cerrar, detalles y fallo ---");
            DelRevisor(estados, salida);

            // 7. [29-nov-2026] Lo que encontro el revisor en su ronda 2: restaurar cuando, minimizada, cambio lo que necesita de alto.
            Decir("");
            Decir("--- restaurar con otro alto: cada hija donde de verdad esta (Win32) = donde dice WinForms (ronda 2 del revisor) ---");
            RestaurarConOtroAlto(estados, salida);

            // 8. [29-nov-2026] Lo que dice el trabajo de cada paso: «no se sabe», lo simulado y el resumen del Listo (leves 5 y 6).
            Decir("");
            Decir("--- lo que no se sabe y lo simulado: el icono de cada paso sale de su «# resultado» del registro ---");
            LoQueNoSeSabe(sesiones, salida);

            // 9. [29-nov-2026] Leve 3 de la ronda 2 del revisor: «Ver detalles» con la letra enorme dejaba dos desplazamientos anidados.
            Decir("");
            Decir("--- «Ver detalles» con letra grande: se lee sin desplazar dos cosas a la vez (ronda 2 del revisor) ---");
            DetallesConLetraGrande(estados, salida);

            // 10. [29-nov-2026, ronda 4] Leve 1 de la ronda 3 del revisor: cerrar «Ver detalles» con letra enorme dejaba el cuerpo desplazado.
            Decir("");
            Decir("--- cerrar «Ver detalles» devuelve el cuerpo a donde estaba (ronda 3 del revisor, leve 1) ---");
            VolverDeLosDetalles(sesiones, rotas, salida);

            Decir("");
            Decir("RESULTADO: " + (_fallos == 0 ? "BIEN" : "MAL") + " (" + _oks + " comprobaciones, " + _fallos + " fallos)");
            _informe.Dispose();
            return _fallos == 0 ? 0 : 1;
        }

        // ---- Registro -> sesiones -> llamadas a la ventana ------------------------------------------------------------------------

        private sealed class Estado
        {
            public readonly string Nombre;
            public readonly List<string> Lineas;

            public Estado(string nombre, List<string> sesion, int hasta)
            {
                Nombre = nombre;
                Lineas = hasta < 0 ? sesion : sesion.Take(hasta).ToList();
            }
        }

        private static List<List<string>> Sesiones(string log)
        {
            var r = new List<List<string>>();
            List<string> actual = null;
            foreach (var crudo in File.ReadAllLines(log, Encoding.UTF8))
            {
                string l = crudo.Length >= 22 && crudo.Substring(19, 3) == " | " ? crudo.Substring(22) : crudo;
                if (l.StartsWith("# inicio pid=", StringComparison.Ordinal))
                {
                    actual = new List<string>();
                    r.Add(actual);
                }

                if (actual != null) actual.Add(l);
            }

            return r;
        }

        private static string Motivo(List<string> s)
        {
            var fin = s.FirstOrDefault(l => l.StartsWith("# fin ", StringComparison.Ordinal));
            if (fin == null) return "";
            int a = fin.IndexOf(" motivo=", StringComparison.Ordinal) + 8, b = fin.LastIndexOf(" cierre=", StringComparison.Ordinal);
            return fin.Substring(a, b - a);
        }

        /// <summary>El tono del ULTIMO titular segun el motivo del «# fin» (la misma tabla que Trabajo.cs); los de antes, Normal.</summary>
        private static Tono TonoFinal(string motivo)
        {
            switch (motivo)
            {
                case "documentos": case "runtime": case "steam": case "juego": case "juego-a-medias": case "app-anterior-abierta": case "ya-abierto":
                    return Tono.Aviso;
                case "comprobado-preparar": case "comprobado-abierta": case "comprobado-abrir": case "app-ya-abierta": case "app-abierta":
                    return Tono.Bien;
                case "app-lenta": case "ayuda":
                    return Tono.Normal;
                default:
                    return Tono.Mal;
            }
        }

        /// <summary><paramref name="abrirDetallesEn"/> &gt;= 0: pulsa «Ver detalles» justo antes de dictar esa linea (la persona lo abre
        /// mientras trabaja). [29-nov-2026, tras la ronda 4] Con <paramref name="bajarAntes"/>, antes de abrirlos baja el cuerpo del todo, como
        /// la persona que mira los pasos con la rueda.</summary>
        private static Ventana Reproducir(Estado e, float zoom, string salida, int abrirDetallesEn = -1, bool bajarAntes = false)
        {
            Ventana.ZoomForzado = zoom;
            var v = new Ventana(Opciones.Leer(new[] { "--fuera-de-pantalla" }), new Registro(Path.Combine(salida, "arnes-lanzador.log")), @"C:\junto", @"C:\carpeta", false);
            v.ArrancarTrabajo = false;
            v.Show();
            var s = e.Lineas;
            int ultimoTitular = s.FindLastIndex(l => l.StartsWith("titular: ", StringComparison.Ordinal));
            bool conFin = s.Any(l => l.StartsWith("# fin ", StringComparison.Ordinal));
            var tono = TonoFinal(Motivo(s));
            for (int i = 0; i < s.Count; i++)
            {
                if (i == abrirDetallesEn)
                {
                    if (bajarAntes)
                    {
                        Bombear();
                        Todos(v).OfType<CuerpoDesplazable>().First().AutoScrollPosition = new Point(0, 100000);
                        Bombear();
                    }

                    Todos(v).OfType<BotonLienzo>().First(b => b.Clase == ClaseDeBoton.Enlace).PerformClick();
                }
                string l = s[i];
                if (l.StartsWith("titular: ", StringComparison.Ordinal)) v.Titular(l.Substring(9), conFin && i == ultimoTitular ? tono : Tono.Normal);
                else if (l.StartsWith("paso: ", StringComparison.Ordinal)) v.Decir(l.Substring(6));
                else if (l.StartsWith("indicación: ", StringComparison.Ordinal))
                {
                    var bloque = new List<string>();
                    while (i < s.Count && s[i].StartsWith("indicación: ", StringComparison.Ordinal)) bloque.Add(s[i++].Substring(12));
                    i--;
                    v.Indicar(string.Join("\r\n", bloque.ToArray()));
                }
                else if (l.StartsWith("botón: «", StringComparison.Ordinal))
                {
                    int fin = l.IndexOf("» (abre ", StringComparison.Ordinal);
                    v.Boton(l.Substring(8, fin - 8), l.Substring(fin + 8, l.Length - (fin + 8) - " si se pulsa)".Length));
                }
                else if (l == "# ocupado=si") v.Ocupado(true);
                else if (l == "# ocupado=no") v.Ocupado(false);
                else if (l.StartsWith("# resultado ", StringComparison.Ordinal))
                {
                    // [29-nov-2026] Lo que dijo el trabajo de cada paso (IPantalla.Resultado).
                    int paso;
                    ResultadoDelPaso r;
                    if (VistaDePasos.LeerResultado(l, out paso, out r)) v.Resultado(paso, r);
                }
                else if (l.StartsWith("# fin codigo=", StringComparison.Ordinal))
                {
                    int codigo = int.Parse(l.Substring(13, l.IndexOf(' ', 13) - 13), CultureInfo.InvariantCulture);
                    v.Terminar(codigo, Motivo(s), l.EndsWith(" cierre=solo", StringComparison.Ordinal));
                }
            }

            v.Ocupado(false);
            return v;
        }

        private static void Capturar(Form v, string png)
        {
            using (var bmp = new Bitmap(v.Width, v.Height, PixelFormat.Format24bppRgb))
            {
                v.DrawToBitmap(bmp, new Rectangle(0, 0, v.Width, v.Height));
                bmp.Save(png, ImageFormat.Png);
            }
        }

        // ---- El contrato con probar-lanzador (lo mismo que su CompararVentana, por WM_GETTEXT) ----------------------------------

        private sealed class Hija
        {
            public IntPtr Hwnd;
            public string Clase, Texto;
            public bool Visible;
        }

        private static List<Hija> Hijas(IntPtr padre)
        {
            var lista = new List<Hija>();
            EnumChildWindows(padre, delegate(IntPtr h, IntPtr l)
            {
                var clase = new StringBuilder(256);
                GetClassNameW(h, clase, clase.Capacity);
                lista.Add(new Hija { Hwnd = h, Clase = clase.ToString(), Texto = TextoDe(h), Visible = IsWindowVisible(h) });
                return true;
            }, IntPtr.Zero);
            return lista;
        }

        private static string TextoDe(IntPtr h)
        {
            int largo = SendMessageW(h, 0x000E, IntPtr.Zero, IntPtr.Zero).ToInt32();
            var b = new StringBuilder(Math.Max(16, largo + 2));
            SendMessageW(h, 0x000D, new IntPtr(b.Capacity), b);
            return b.ToString();
        }

        private static string Ultimo(List<string> r, string prefijo)
        {
            var l = r.LastOrDefault(x => x.StartsWith(prefijo, StringComparison.Ordinal));
            return l == null ? "" : l.Substring(prefijo.Length);
        }

        private static string Bloque(List<string> r, string prefijo)
        {
            int fin = r.FindLastIndex(x => x.StartsWith(prefijo, StringComparison.Ordinal));
            if (fin < 0) return "";
            int ini = fin;
            while (ini > 0 && r[ini - 1].StartsWith(prefijo, StringComparison.Ordinal)) ini--;
            return string.Join("\r\n", r.GetRange(ini, fin - ini + 1).Select(x => x.Substring(prefijo.Length)).ToArray());
        }

        private static void Contrato(Estado e, Ventana v, string et)
        {
            var r = e.Lineas;
            var hijas = Hijas(v.Handle);
            string titular = Ultimo(r, "titular: ");
            string ind = Bloque(r, "indicación: ");
            var pasos = r.Where(l => l.StartsWith("paso: ", StringComparison.Ordinal)).Select(l => l.Substring(6)).ToList();
            var edit = hijas.Where(h => h.Clase.IndexOf("EDIT", StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            string esperado = string.Concat(pasos.Select(p => p + "\r\n").ToArray());
            bool ok = TextoDe(v.Handle) == "Cooperativo de Darkest Dungeon"
                      && hijas.Any(h => h.Visible && h.Texto == titular)
                      && (ind.Length == 0 ? !hijas.Any(h => h.Visible && h.Clase.IndexOf("STATIC", StringComparison.OrdinalIgnoreCase) >= 0 && h.Texto.Length > 0 && h.Texto != titular)
                                          : hijas.Any(h => h.Visible && h.Texto == ind))
                      && edit.Count == 1 && edit[0].Texto == esperado;
            var boton = r.FirstOrDefault(l => l.StartsWith("botón: «", StringComparison.Ordinal));
            if (boton != null)
            {
                string texto = boton.Substring(8, boton.IndexOf("» (abre ", StringComparison.Ordinal) - 8);
                ok = ok && hijas.Any(h => h.Visible && h.Clase.IndexOf("BUTTON", StringComparison.OrdinalIgnoreCase) >= 0 && h.Texto == texto);
            }

            bool fin = r.Any(l => l.StartsWith("# fin ", StringComparison.Ordinal));
            if (fin) ok = ok && hijas.Any(h => h.Visible && h.Clase.IndexOf("BUTTON", StringComparison.OrdinalIgnoreCase) >= 0 && h.Texto == "Cerrar");
            Comprobar(ok, et + ": contrato con probar-lanzador (titular, indicacion " + ind.Length + " letras, lista de " + pasos.Count + " pasos = EDIT, botones" + (fin ? " y «Cerrar»" : "") + ")");
        }

        // ---- [29-nov-2026] Lo que se VE sin abrir «Ver detalles» = lo que dice el registro (defecto 4 del revisor) ---------------

        private static string Problema(Ventana v, List<string> r, bool aMitad)
        {
            var vistos = Hijas(v.Handle).Where(h => h.Visible).Select(h => new Visto { Clase = h.Clase, Texto = h.Texto }).ToList();
            return LoQueSeVe.Problema(vistos, r, aMitad, Trabajo.Pasos);
        }

        /// <summary>Probador\LoQueSeVe.cs (el mismo que usa probar-lanzador con el .exe de verdad): todo texto visible sale del registro o
        /// es un rotulo de la ventana, la tarjeta lleva los pasos del registro enteros, y se ve lo que tiene que verse en ese estado.</summary>
        private static void SeVe(Estado e, Ventana v, string et)
        {
            string problema = Problema(v, e.Lineas, false);
            Comprobar(problema == null, et + ": lo que se ve sin «Ver detalles» sale de su registro" + (problema == null ? "" : ": " + problema));
            // [29-nov-2026] Y el estado (el icono) de cada paso y el resumen del Listo salen de los «# resultado» del registro.
            string pasos = ProblemaDeLosPasos(v, e.Lineas, false);
            Comprobar(pasos == null, et + ": el icono de cada paso y el resumen salen de lo que dijo el trabajo" + (pasos == null ? "" : ": " + pasos));
            // [29-nov-2026, ronda 4] En Listo, cual no se pudo comprobar y por que, entero (leve 2 de la ronda 3 del revisor).
            var porQue = LoQueSeVe.PorQueEsperado(e.Lineas);
            if (porQue.Count > 0)
            {
                string falta = LoQueSeVe.ProblemaDelPorQue(Hijas(v.Handle).Where(h => h.Visible).Select(h => new Visto { Clase = h.Clase, Texto = h.Texto }).ToList(), e.Lineas);
                Comprobar(falta == null, et + ": en Listo se ve cual no se pudo comprobar y por que (" + porQue.Count + " linea(s) del registro)" + (falta == null ? "" : ": " + falta));
            }
        }

        /// <summary>[29-nov-2026] LoQueSeVe.ProblemaDeLosPasos con el nombre accesible de cada hija visible (el mismo que lee MSAA desde fuera).</summary>
        private static string ProblemaDeLosPasos(Ventana v, List<string> r, bool aMitad)
        {
            var vistos = Hijas(v.Handle).Where(h => h.Visible).Select(h =>
            {
                var c = Control.FromHandle(h.Hwnd);
                return new Visto { Clase = h.Clase, Texto = h.Texto, Accesible = c == null ? null : c.AccessibilityObject.Name };
            }).ToList();
            return LoQueSeVe.ProblemaDeLosPasos(vistos, r, aMitad, Trabajo.Pasos);
        }

        /// <summary>En una captura de la ventana, por el medio de la barra de avance de la tarjeta: hay pixeles del color del trozo y del de
        /// la pista (al menos un 15 % de cada uno).</summary>
        private static bool BarraConDosColores(Ventana v, Color trozo, Color pista, string et)
        {
            var t = Todos(v).OfType<TarjetaDePasos>().First();
            if (t.Barra.IsEmpty)
            {
                Decir("    (" + et + ": la tarjeta no tiene barra)");
                return false;
            }

            var o = v.PointToClient(t.PointToScreen(Point.Empty));
            var r = new Rectangle(o.X + t.Barra.X, o.Y + t.Barra.Y, t.Barra.Width, t.Barra.Height);
            int deTrozo = 0, dePista = 0, total = 0;
            using (var bmp = new Bitmap(v.Width, v.Height, PixelFormat.Format24bppRgb))
            {
                v.DrawToBitmap(bmp, new Rectangle(0, 0, v.Width, v.Height));
                int y = r.Y + r.Height / 2;
                for (int x = r.X + r.Height; x < r.Right - r.Height; x++)
                {
                    var c = bmp.GetPixel(x, y);
                    total++;
                    if (c.R == trozo.R && c.G == trozo.G && c.B == trozo.B) deTrozo++;
                    else if (c.R == pista.R && c.G == pista.G && c.B == pista.B) dePista++;
                }
            }

            Decir("    barra (" + et + "): " + total + " pixeles por el medio; trozo #" + trozo.ToArgb().ToString("X8").Substring(2) + " " + deTrozo + ", pista #" + pista.ToArgb().ToString("X8").Substring(2) + " " + dePista);
            return total > 0 && deTrozo * 100 >= total * 15 && dePista * 100 >= total * 15;
        }

        private const int WM_SYSCOMMAND = 0x0112, SC_MINIMIZE = 0xF020, SC_RESTORE = 0xF120, SC_CLOSE = 0xF060;

        /// <summary>El control que ensena exactamente <paramref name="texto"/> y se ve (IsWindowVisible: el y todos sus padres); o null.</summary>
        private static Control ALaVista(Ventana v, string texto)
        {
            return Todos(v).FirstOrDefault(c => c.Text == texto && c.IsHandleCreated && IsWindowVisible(c.Handle));
        }

        /// <summary>Dentro de lo que se ve del cuerpo (que puede estar desplazado): entero si cabe; si no, al menos su principio.</summary>
        private static bool DentroDelCuerpo(Control c, CuerpoDesplazable cuerpo)
        {
            int alto = cuerpo.ClientSize.Height;
            return c.Parent == cuerpo && c.Top >= 0 && c.Top < alto && (c.Bottom <= alto || c.Height > alto);
        }

        private static void DelRevisor(List<Estado> estados, string salida)
        {
            var main = estados.First(e => e.Nombre == "Main");
            var listo = estados.First(e => e.Nombre == "Listo");
            var fallo = estados.First(e => e.Nombre == "Fallo");
            var oneDrive = estados.First(e => e.Nombre == "OneDrive");
            // Las dos lineas con texto que siguen a «Main» en la sesion real (la copia y su comprobacion).
            var siguientes = listo.Lineas.Skip(main.Lineas.Count).Where(l => l.StartsWith("paso: ", StringComparison.Ordinal) && l.Substring(6).Trim().Length > 0)
                .Select(l => l.Substring(6)).Take(2).ToList();
            Decir("    lineas siguientes de la sesion real: " + string.Join(" | ", siguientes.Select(l => l.Trim()).ToArray()));

            // Defecto 1 (grave): minimizar y restaurar. Minimizada, WinForms da 0 de ancho: la ventana tiene que volver con su tamano
            // (o, si mientras estaba minimizada llegaron lineas, con el mismo ancho y lo que necesite de alto), nunca de 2 px.
            foreach (var z in new[] { 1f, 1.5f })
            {
                string zz = z.ToString("0.##", CultureInfo.InvariantCulture);
                foreach (var caso in new[] { "trabajando", "trabajando, con lineas nuevas mientras esta minimizada", "terminada en fallo" })
                {
                    bool terminada = caso.StartsWith("terminada", StringComparison.Ordinal), conLineas = caso.Contains("con lineas");
                    using (var v = Reproducir(terminada ? fallo : main, z, salida))
                    {
                        if (!terminada) v.Ocupado(true);
                        var antes = v.ClientSize;
                        PostMessageW(v.Handle, WM_SYSCOMMAND, new IntPtr(SC_MINIMIZE), IntPtr.Zero);
                        Bombear();
                        bool minimizada = v.WindowState == FormWindowState.Minimized;
                        var enMinimizada = v.ClientSize;
                        if (conLineas)
                        {
                            foreach (var l in siguientes) v.Decir(l);
                            Bombear();
                        }

                        PostMessageW(v.Handle, WM_SYSCOMMAND, new IntPtr(SC_RESTORE), IntPtr.Zero);
                        Bombear();
                        var despues = v.ClientSize;
                        bool bien = minimizada && v.WindowState == FormWindowState.Normal && despues.Width == antes.Width && despues.Height >= antes.Height &&
                                    (conLineas || despues.Height == antes.Height);
                        Comprobar(bien, "minimizar y restaurar (" + caso + ", zoom " + zz + "): " + antes.Width + "x" + antes.Height + " -> minimizada=" + minimizada +
                                        " (" + enMinimizada.Width + "x" + enMinimizada.Height + ") -> " + v.WindowState + " " + despues.Width + "x" + despues.Height);
                        NadaCortado(v, "tras minimizar y restaurar (" + caso + ", zoom " + zz + ")");
                        Capturar(v, Path.Combine(salida, "restaurada-" + (terminada ? "fallo" : conLineas ? "con-lineas" : "trabajando") + "-zoom" + zz + ".png"));
                        v.Ocupado(false);
                    }
                }
            }

            // Defecto 2 (medio): la «✕» mientras instala. El aviso se ve ENTERO y a la vista mientras instala (la tarjeta sigue con la
            // ultima linea del trabajo), tambien tras la linea siguiente y en un segundo intento con «Ver detalles» abierto (vuelve a la
            // vista del aviso, sin repetirlo en la lista); al acabar de instalar, se quita.
            string aviso = LoQueSeVe.AvisoDeNoCerrar.Trim();
            foreach (var z in new[] { 1f, 3.375f })
            {
                string zz = z.ToString("0.###", CultureInfo.InvariantCulture);
                using (var v = Reproducir(main, z, salida))
                {
                    bool cerrada = false;
                    v.FormClosed += delegate { cerrada = true; };
                    var tarjeta = Todos(v).OfType<TarjetaDePasos>().First();
                    var cuerpo = Todos(v).OfType<CuerpoDesplazable>().First();
                    var marco = Todos(v).OfType<MarcoDelDetalle>().First();
                    var enlace = Todos(v).OfType<BotonLienzo>().First(b => b.Clase == ClaseDeBoton.Enlace);
                    v.Ocupado(true);
                    if (cuerpo.AutoScroll)
                    {
                        cuerpo.AutoScrollPosition = new Point(0, 100000);   // con la letra enorme, el cuerpo abajo del todo
                        Bombear();
                    }

                    PostMessageW(v.Handle, WM_SYSCOMMAND, new IntPtr(SC_CLOSE), IntPtr.Zero);
                    Bombear();
                    var visto = ALaVista(v, aviso);
                    Comprobar(!cerrada && visto != null && DentroDelCuerpo(visto, cuerpo) && !tarjeta.Text.Contains("(Espera"),
                        "la «✕» mientras instala (zoom " + zz + "): no se cierra y el aviso se ve entero" + (visto == null ? " [no se ve]" : ", dentro de lo que se ve del cuerpo (" + visto.Bounds + ")") + ", fuera de la tarjeta");
                    string problema = Problema(v, main.Lineas.Concat(new[] { "paso: " + LoQueSeVe.AvisoDeNoCerrar }).ToList(), false);
                    Comprobar(problema == null, "con el aviso (zoom " + zz + "): lo que se ve sale del registro" + (problema == null ? "" : ": " + problema));
                    NadaCortado(v, "con el aviso de no cerrar (zoom " + zz + ")");
                    Capturar(v, Path.Combine(salida, "aviso-no-cerrar-1-zoom" + zz + ".png"));

                    v.Decir(siguientes[0]);
                    Bombear();
                    visto = ALaVista(v, aviso);
                    Comprobar(visto != null && tarjeta.Text.EndsWith("\r\n" + siguientes[0].Trim(), StringComparison.Ordinal),
                        "tras la linea siguiente del trabajo (zoom " + zz + "): el aviso sigue a la vista y la tarjeta ensena esa linea");

                    enlace.PerformClick();
                    Bombear();
                    bool enDetalles = marco.Visible;
                    int lineas = marco.Lista.Lines.Length;
                    PostMessageW(v.Handle, WM_SYSCOMMAND, new IntPtr(SC_CLOSE), IntPtr.Zero);
                    Bombear();
                    visto = ALaVista(v, aviso);
                    Comprobar(!cerrada && enDetalles && !marco.Visible && visto != null && DentroDelCuerpo(visto, cuerpo) && marco.Lista.Lines.Length == lineas,
                        "2.º intento con «Ver detalles» abierto (zoom " + zz + "): no se cierra, vuelve a la vista con el aviso a la vista y no lo repite en la lista (" + lineas + " -> " + marco.Lista.Lines.Length + " lineas)");
                    Capturar(v, Path.Combine(salida, "aviso-no-cerrar-2-zoom" + zz + ".png"));

                    v.Ocupado(false);
                    Bombear();
                    Comprobar(!cerrada && ALaVista(v, aviso) == null, "al acabar de instalar (ocupado=no, zoom " + zz + ") el aviso se quita: ya se puede cerrar");
                }
            }

            // Defecto 3 (medio): «Ver detalles» abierto mientras trabaja y el trabajo acaba en fallo o en aviso: al terminar se ensena la
            // explicacion (la indicacion entera, el boton) y no la lista; los detalles se pueden volver a abrir.
            foreach (var e in new[] { fallo, oneDrive })
            {
                int ultimoTitular = e.Lineas.FindLastIndex(l => l.StartsWith("titular: ", StringComparison.Ordinal));
                using (var v = Reproducir(e, 1f, salida, ultimoTitular))
                {
                    Bombear();
                    var marco = Todos(v).OfType<MarcoDelDetalle>().First();
                    var enlace = Todos(v).OfType<BotonLienzo>().First(b => b.Clase == ClaseDeBoton.Enlace);
                    string ind = Bloque(e.Lineas, "indicación: ");
                    bool indicacion = Hijas(v.Handle).Any(h => h.Visible && h.Texto == ind);
                    Comprobar(indicacion && !marco.Visible && enlace.Text == "Ver detalles",
                        e.Nombre + " con «Ver detalles» abierto al terminar: se ensena la explicacion (indicacion visible=" + indicacion + ", detalles visibles=" + marco.Visible + ", enlace «" + enlace.Text + "»)");
                    Contrato(e, v, e.Nombre + " con «Ver detalles» abierto al terminar");
                    SeVe(e, v, e.Nombre + " con «Ver detalles» abierto al terminar");
                    Capturar(v, Path.Combine(salida, "detalles-y-" + e.Nombre + ".png"));
                    enlace.PerformClick();
                    Bombear();
                    Comprobar(marco.Visible && enlace.Text == "Ver la explicación", e.Nombre + ": los detalles se pueden volver a abrir («" + enlace.Text + "»)");
                }
            }
        }

        /// <summary>[29-nov-2026] Lo que se cambia mientras la ventana esta minimizada (en el hilo de la ventana, como el trabajo).</summary>
        private sealed class CasoDeRestaurar
        {
            public string Nombre, Corto;
            public bool AvisoAntes, Minimizar, Testigo;
            public Action<Ventana> Mientras;
        }

        /// <summary>[29-nov-2026] Defecto medio de la ronda 2 del revisor (Diag3.cs): si mientras la ventana esta minimizada cambia el alto
        /// que necesita (un intento de cerrarla, que pone el aviso; las lineas del paso 5 a 150 %; un fallo con una explicacion larga; un
        /// fallo despues de que creciera por el aviso, que la encoge), al restaurarla WinForms guardaba la maquetacion nueva en Bounds y las
        /// ventanas hijas de verdad (Win32) se quedaban donde estaban: se cortaba la tarjeta o la explicacion, o los botones quedaban fuera.
        /// Se mira donde esta DE VERDAD cada hija (GetWindowRect) frente a su Bounds, con testigos (sin minimizar; minimizada sin cambiar de
        /// alto; minimizar y restaurar sin nada), a zoom 1 y 1,5. Tambien que no se arregla sola despues (la linea siguiente y acabar).</summary>
        private static void RestaurarConOtroAlto(List<Estado> estados, string salida)
        {
            var main = estados.First(e => e.Nombre == "Main");
            var listo = estados.First(e => e.Nombre == "Listo");
            var fallo = estados.First(e => e.Nombre == "Fallo");
            // Lo que sigue a «Main» en la sesion real de la primera instalacion, hasta «titular: Abriendo la App…» incluido.
            var resto = listo.Lineas.Skip(main.Lineas.Count).ToList();
            int abriendo = resto.FindIndex(l => l.StartsWith("titular: Abriendo", StringComparison.Ordinal));
            var hastaPaso5 = resto.Take(abriendo + 1).ToList();
            // El fallo real del paquete roto (titular, explicacion, boton) y uno con la explicacion larga: siete «✗» como los del
            // instalador, con una ruta larga y con tildes (inventada).
            string titFallo = Ultimo(fallo.Lineas, "titular: ");
            string indFallo = Bloque(fallo.Lineas, "indicación: ");
            string boton = fallo.Lineas.First(l => l.StartsWith("botón: «", StringComparison.Ordinal));
            int fb = boton.IndexOf("» (abre ", StringComparison.Ordinal);
            string textoBoton = boton.Substring(8, fb - 8), destinoBoton = boton.Substring(fb + 8, boton.Length - (fb + 8) - " si se pulsa)".Length);
            var larga = new StringBuilder("Lo que falla, según el instalador:");
            for (int k = 1; k <= 7; k++)
                larga.Append("\r\n" + Logica.Aspa + " A la carpeta «app» del paquete («C:\\Users\\José María Núñez-Íñiguez de la Peña\\AppData\\Local\\DDCoop\\DDCoop-para-amigos-20261128b\\app») le falta el fichero DDCoop.Pieza" + k + ".dll.");
            larga.Append("\r\n\r\n" + VistaDePasos.Parrafos(indFallo).Last());
            Action<Ventana, string> fallar = delegate(Ventana v, string ind)
            {
                v.Titular(titFallo, Tono.Mal);
                v.Indicar(ind);
                v.Boton(textoBoton, destinoBoton);
                v.Terminar(1, Motivo(fallo.Lineas), false);
                v.Ocupado(false);
            };
            Decir("    paso 5 de la sesion real: " + hastaPaso5.Count + " lineas tras «Main»; fallo real: «" + titFallo + "» (" + indFallo.Length + " letras); largo: " + larga.Length + " letras");

            var casos = new[]
            {
                new CasoDeRestaurar { Nombre = "(a) intento de cerrarla estando minimizada, mientras instala (pone el aviso: crece)", Corto = "a-cierre-minimizada", Minimizar = true,
                                      Mientras = delegate(Ventana v) { PostMessageW(v.Handle, WM_SYSCOMMAND, new IntPtr(SC_CLOSE), IntPtr.Zero); } },
                new CasoDeRestaurar { Nombre = "(b) la sesion real hasta «5. Abriendo la App…» estando minimizada", Corto = "b-real-hasta-paso5", Minimizar = true,
                                      Mientras = delegate(Ventana v) { DictarLineas(v, hastaPaso5); } },
                new CasoDeRestaurar { Nombre = "(c) un fallo con la explicacion larga (siete «✗») estando minimizada", Corto = "c-fallo-largo", Minimizar = true,
                                      Mientras = delegate(Ventana v) { fallar(v, larga.ToString()); } },
                new CasoDeRestaurar { Nombre = "(d) el aviso (crece), minimizarla, falla (cabe: encoge) y restaurar", Corto = "d-aviso-minimiza-falla", AvisoAntes = true, Minimizar = true,
                                      Mientras = delegate(Ventana v) { fallar(v, indFallo); } },
                new CasoDeRestaurar { Nombre = "testigo: el aviso y el fallo SIN minimizar", Corto = "t-sin-minimizar", AvisoAntes = true, Testigo = true,
                                      Mientras = delegate(Ventana v) { fallar(v, indFallo); } },
                new CasoDeRestaurar { Nombre = "testigo: falla estando minimizada sin cambiar de alto", Corto = "t-fallo-minimizada", Minimizar = true, Testigo = true,
                                      Mientras = delegate(Ventana v) { fallar(v, indFallo); } },
                new CasoDeRestaurar { Nombre = "testigo: minimizar y restaurar sin que cambie nada", Corto = "t-nada", Minimizar = true, Testigo = true,
                                      Mientras = delegate(Ventana v) { } },
            };

            foreach (var z in new[] { 1f, 1.5f })
            {
                string zz = z.ToString("0.##", CultureInfo.InvariantCulture);
                foreach (var caso in casos)
                {
                    using (var v = Reproducir(main, z, salida))
                    {
                        v.Ocupado(true);   // instalando, como cuando llega «Copiando el paquete…»
                        Bombear();
                        var antes = v.ClientSize;
                        if (caso.AvisoAntes)
                        {
                            PostMessageW(v.Handle, WM_SYSCOMMAND, new IntPtr(SC_CLOSE), IntPtr.Zero);
                            Bombear();
                        }

                        var conAviso = v.ClientSize;
                        if (caso.Minimizar)
                        {
                            PostMessageW(v.Handle, WM_SYSCOMMAND, new IntPtr(SC_MINIMIZE), IntPtr.Zero);
                            Bombear();
                        }

                        bool minimizada = v.WindowState == FormWindowState.Minimized;
                        caso.Mientras(v);
                        Bombear();
                        if (caso.Minimizar)
                        {
                            PostMessageW(v.Handle, WM_SYSCOMMAND, new IntPtr(SC_RESTORE), IntPtr.Zero);
                            Bombear();
                        }

                        var despues = v.ClientSize;
                        var mal = FueraDeSuSitio(v);
                        Comprobar((minimizada == caso.Minimizar) && v.WindowState == FormWindowState.Normal && mal.Count == 0,
                            "restaurar con otro alto, " + caso.Nombre + " (zoom " + zz + "): " + antes.Width + "x" + antes.Height + (caso.AvisoAntes ? " -> aviso " + conAviso.Width + "x" + conAviso.Height : "") +
                            (caso.Minimizar ? " -> minimizada=" + minimizada : "") + " -> " + v.WindowState + " " + despues.Width + "x" + despues.Height +
                            "; cada hija donde dice WinForms" + (mal.Count == 0 ? "" : ": NO, " + mal.Count + " fuera de su sitio: " + string.Join("; ", mal.Take(4).ToArray())));
                        NadaCortado(v, "tras restaurar, " + caso.Corto + " (zoom " + zz + ")");
                        Capturar(v, Path.Combine(salida, "restaurar-" + caso.Corto + "-zoom" + zz + ".png"));

                        // No se queda mal ni se arregla «por suerte» con lo siguiente: una linea mas y acabar de instalar.
                        if (!v.IsDisposed && v.Visible && !caso.Testigo)
                        {
                            if (Todos(v).OfType<Indicacion>().First().Text.Length == 0) v.Decir("   Instalado. La próxima vez, «Cooperativo Darkest Dungeon» del escritorio va directo a la App.");
                            v.Ocupado(false);
                            Bombear();
                            mal = FueraDeSuSitio(v);
                            Comprobar(mal.Count == 0, "  y despues (una linea mas y ocupado=no), " + caso.Corto + " (zoom " + zz + "): " + v.ClientSize.Width + "x" + v.ClientSize.Height + "; cada hija donde dice WinForms" +
                                                      (mal.Count == 0 ? "" : ": NO, " + string.Join("; ", mal.Take(4).ToArray())));
                        }

                        v.Ocupado(false);
                    }
                }
            }
        }

        /// <summary>[29-nov-2026] Seccion 8. Leves 5 y 6 de las rondas 1 y 2 del revisor: el ✓ salia del orden de los pasos. Con las sesiones
        /// REALES de probar-lanzador (d2) (un paquete sin su .sha256: paso 4 «no-se-sabe»), (f4) (Steam que no dice si el juego esta entero:
        /// paso 3 «no-se-sabe») y (a2) (--comprobar: pasos 4 y 5 «simulado»), a 96, 144 y 192 ppp (y a zoom 4,5): el contrato, lo que se
        /// ve, nada cortado; el estado de cada paso = su «# resultado»; el icono PINTADO de cada paso = el de su estado (pixel a pixel) y
        /// los iconos de los estados, distintos entre si; la linea de lo que «no se sabe», entera (sin «…»); el resumen del Listo con el
        /// numero real y su marca; y el contraste de los colores nuevos.</summary>
        private static void LoQueNoSeSabe(List<List<string>> sesiones, string salida)
        {
            var d2 = sesiones.FirstOrDefault(s => Motivo(s) == "app-abierta" && s.Contains("# resultado paso=4 no-se-sabe"));
            var f4 = sesiones.FirstOrDefault(s => Motivo(s) == "comprobado-preparar" && s.Contains("# resultado paso=3 no-se-sabe"));
            var a2 = sesiones.FirstOrDefault(s => Motivo(s) == "comprobado-preparar" && s.Contains("# resultado paso=3 comprobado"));
            if (!Comprobar(d2 != null && f4 != null && a2 != null,
                    "el registro trae las sesiones (d2) (paquete sin .sha256), (f4) (Steam que no dice si esta entero) y (a2) (--comprobar) con sus «# resultado» (d2=" + (d2 != null) + ", f4=" + (f4 != null) + ", a2=" + (a2 != null) + ")")) return;
            int abriendo = d2.FindIndex(l => l.StartsWith("titular: Abriendo", StringComparison.Ordinal));
            var estados = new List<Estado>
            {
                new Estado("NoLoSe-trabajando", d2, abriendo + 1),
                new Estado("NoLoSe-listo", d2, -1),
                new Estado("NoLoSe-comprobar", f4, -1),
                new Estado("Comprobar", a2, -1),
            };
            var esperados = new Dictionary<string, string>
            {
                { "NoLoSe-trabajando", "Hecho,Hecho,Hecho,NoSeSabe,EnCurso" },
                { "NoLoSe-listo", "" },   // en Listo no hay tarjeta: el resumen
                { "NoLoSe-comprobar", "Hecho,Hecho,NoSeSabe,Simulado,Simulado" },
                { "Comprobar", "Hecho,Hecho,Hecho,Simulado,Simulado" },
            };
            // [29-nov-2026, ronda 4] Leve 3 de la ronda 3 del revisor: el SEGUNDO arranque con el paquete sin su .sha256 ((d3) de la e2e,
            // «Ya está preparado…») tampoco pinta ✓ en el paso 4 ni dice en Listo «Los 5 pasos están bien».
            var d3 = sesiones.FirstOrDefault(s => Motivo(s) == "app-abierta" && s.Contains("# resultado paso=4 no-se-sabe") && s.Any(l => l.StartsWith("paso:    Ya está preparado", StringComparison.Ordinal)));
            if (Comprobar(d3 != null, "el registro trae el segundo arranque (d3) con el paquete sin .sha256 y su paso 4 «no-se-sabe» (e2e de la ronda 4)"))
            {
                estados.Add(new Estado("NoLoSe-segundo-trabajando", d3, d3.FindIndex(l => l.StartsWith("titular: Abriendo", StringComparison.Ordinal)) + 1));
                estados.Add(new Estado("NoLoSe-segundo-listo", d3, -1));
                esperados["NoLoSe-segundo-trabajando"] = "Hecho,Hecho,Hecho,NoSeSabe,EnCurso";
                esperados["NoLoSe-segundo-listo"] = "";
            }

            foreach (var z in new[] { 1f, 1.5f, 2f, 4.5f })
            {
                int ppp = (int)Math.Round(96 * z);
                foreach (var e in estados)
                {
                    string et = e.Nombre + (z > 2f ? " a zoom " + z.ToString("0.#", CultureInfo.InvariantCulture) : " a " + ppp + " ppp");
                    using (var v = Reproducir(e, z, salida))
                    {
                        Bombear();
                        Capturar(v, Path.Combine(salida, e.Nombre + (z > 2f ? "-zoom" + z.ToString("0.#", CultureInfo.InvariantCulture) : "-" + ppp) + ".png"));
                        Contrato(e, v, et);
                        SeVe(e, v, et);
                        NadaCortado(v, et);
                        var t = Todos(v).OfType<TarjetaDePasos>().First();
                        string estadosPintados = t.Visible ? string.Join(",", t.EstadosPintados.Select(x => x.ToString()).ToArray()) : "";
                        Comprobar(estadosPintados == esperados[e.Nombre], et + ": el estado de cada paso pintado en la tarjeta = el de su «# resultado»: «" + estadosPintados + "»");
                        IconosDeSuEstado(v, et);
                        if (t.Visible)
                        {
                            var enteras = new List<string>();
                            bool bien = true;
                            for (int k = 0; k < t.EstadosPintados.Count; k++)
                            {
                                if (!VistaDePasos.NoSeSabe(t.EstadosPintados[k])) continue;
                                bien &= t.UltimasPintadas[k] == t.Filas[k].Ultima && !t.UltimasPintadas[k].EndsWith("…", StringComparison.Ordinal) && t.Filas[k].Ultima.Length > 0;
                                enteras.Add(t.Filas[k].Numero + ": «" + t.UltimasPintadas[k] + "»");
                            }

                            Comprobar(bien && enteras.Count == (e.Nombre == "Comprobar" ? 0 : 1),
                                et + ": la linea de lo que «no se sabe» se ve ENTERA, sin «…» (" + (enteras.Count == 0 ? "no hay" : string.Join("; ", enteras.ToArray())) + ")");
                        }

                        var resumen = Todos(v).OfType<TextoSuelto>().FirstOrDefault(x => x.ConMarca);
                        if (e.Nombre == "NoLoSe-listo")
                            Comprobar(resumen != null && resumen.Visible && resumen.Text == "4 de 5 pasos comprobados; 1 sin poder comprobarlo" && resumen.EstadoDeLaMarca == EstadoDelPaso.NoSeSabe,
                                et + ": el Listo NO dice «Los 5 pasos están bien»: «" + (resumen == null ? "" : resumen.Text) + "», con la marca de «no se sabe» (" + (resumen == null ? "" : resumen.EstadoDeLaMarca.ToString()) + ")");
                        if (e.Nombre == "NoLoSe-listo") PorQueEntero(v, e, et);
                        if (e.Nombre == "NoLoSe-segundo-listo")
                        {
                            Comprobar(resumen != null && resumen.Visible && resumen.Text == "4 de 5 pasos comprobados; 1 sin poder comprobarlo" && resumen.EstadoDeLaMarca == EstadoDelPaso.NoSeSabe,
                                et + ": el segundo arranque NO dice «Los 5 pasos están bien»: «" + (resumen == null ? "" : resumen.Text) + "», con la marca de «no se sabe»");
                            PorQueEntero(v, e, et);
                        }
                    }
                }
            }

            // Los iconos de los estados, distintos entre si (el de «sin confirmar» es el de «no se sabe» a proposito), a 20 y 30 px.
            var p = Paleta.Actual();
            foreach (var lado in new[] { 20, 30 })
            {
                var todos = new[] { EstadoDelPaso.Hecho, EstadoDelPaso.EnCurso, EstadoDelPaso.Fallo, EstadoDelPaso.Aviso, EstadoDelPaso.NoSeSabe, EstadoDelPaso.Simulado };
                var iguales = new List<string>();
                for (int a = 0; a < todos.Length; a++)
                    for (int b = a + 1; b < todos.Length; b++)
                    {
                        int distintos = Distintos(Referencia(todos[a], new Size(lado, lado), p.Panel, p), Referencia(todos[b], new Size(lado, lado), p.Panel, p));
                        if (distintos < 10) iguales.Add(todos[a] + "=" + todos[b] + " (" + distintos + " pixeles distintos)");
                    }

                Comprobar(iguales.Count == 0, "a " + lado + " px, los iconos de hecho, en curso, fallo, falta algo, no se sabe y simulado son distintos entre si" + (iguales.Count == 0 ? "" : ": " + string.Join("; ", iguales.ToArray())));
                Comprobar(Distintos(Referencia(EstadoDelPaso.SinConfirmar, new Size(lado, lado), p.Panel, p), Referencia(EstadoDelPaso.NoSeSabe, new Size(lado, lado), p.Panel, p)) == 0,
                    "a " + lado + " px, «sin confirmar» lleva el icono de «no se sabe» (no el de en curso)");
            }

            SinResultadoDelUltimo(sesiones, a2, salida);   // [29-nov-2026, ronda 4] leve 4 de la ronda 3 del revisor

            // El contraste de lo nuevo (WCAG, luminancia relativa), con los colores del lienzo.
            var lz = Paleta.DelLienzo();
            foreach (var par in new[]
            {
                Tuple.Create("icono «no se sabe» (oro) sobre la tarjeta", lz.Oro, lz.Panel, 3.0),
                Tuple.Create("icono «simulado» (tenue) sobre la tarjeta", lz.Tenue, lz.Panel, 3.0),
                Tuple.Create("marca «no se sabe» del resumen (oro) sobre el fondo", lz.Oro, lz.Fondo, 3.0),
                Tuple.Create("texto del resumen (tenue) sobre el fondo", lz.Tenue, lz.Fondo, 4.5),
                Tuple.Create("linea entera de lo que «no se sabe» (tenue) sobre la tarjeta", lz.Tenue, lz.Panel, 4.5),
            })
            {
                double c = Contraste(par.Item2, par.Item3);
                Comprobar(c >= par.Item4, "contraste: " + par.Item1 + " #" + Hex(par.Item2) + " / #" + Hex(par.Item3) + " = " + c.ToString("0.00", CultureInfo.InvariantCulture) + ":1 (minimo " + par.Item4.ToString("0.0", CultureInfo.InvariantCulture) + ":1)");
            }
        }

        /// <summary>[29-nov-2026] Seccion 9. Leve 3 de la ronda 2 del revisor: a zoom 4,5 el marco de «Ver detalles» media mas que lo que se
        /// ve del cuerpo (minimo 120 px x zoom), asi que su parte de abajo y la mitad de su barra solo aparecian desplazando tambien el cuerpo.
        /// Al abrir los detalles, el marco tiene que caber en lo que se ve del cuerpo y estar entero a la vista (donde de verdad esta, Win32):
        /// asi solo se desplaza la lista. A zoom 1, 2,25, 3,375 y 4,5, en Main y en Fallo (con las lineas de la sesion real).</summary>
        private static void DetallesConLetraGrande(List<Estado> estados, string salida)
        {
            foreach (var z in new[] { 1f, 2.25f, 3.375f, 4.5f })
            {
                string zz = z.ToString("0.###", CultureInfo.InvariantCulture);
                foreach (var e in estados.Where(x => x.Nombre == "Main" || x.Nombre == "Fallo"))
                {
                    using (var v = Reproducir(e, z, salida))
                    {
                        var enlace = Todos(v).OfType<BotonLienzo>().First(b => b.Clase == ClaseDeBoton.Enlace);
                        var marco = Todos(v).OfType<MarcoDelDetalle>().First();
                        var cuerpo = Todos(v).OfType<CuerpoDesplazable>().First();
                        enlace.PerformClick();
                        Bombear();
                        int visible = cuerpo.ClientSize.Height;
                        var mal = FueraDeSuSitio(v);
                        bool cabe = marco.Visible && marco.Height <= visible && marco.Top >= 0 && marco.Bottom <= visible;
                        var lista = marco.Lista;
                        bool listaEntera = lista.Top >= 0 && lista.Bottom <= marco.ClientSize.Height;
                        Comprobar(cabe && listaEntera && mal.Count == 0,
                            e.Nombre + " con «Ver detalles» a zoom " + zz + ": el marco (" + marco.Height + " px, de " + marco.Top + " a " + marco.Bottom + ") cabe entero en lo que se ve del cuerpo (" + visible +
                            " px; desplazado " + (-cuerpo.AutoScrollPosition.Y) + "), con la lista y su barra dentro: solo se desplaza la lista" + (mal.Count == 0 ? "" : "; hijas fuera de su sitio: " + string.Join("; ", mal.Take(3).ToArray())));
                        Capturar(v, Path.Combine(salida, "detalles-" + e.Nombre + "-zoom" + zz + ".png"));
                        enlace.PerformClick();
                        Bombear();
                        NadaCortado(v, e.Nombre + " tras cerrar «Ver detalles» a zoom " + zz);
                    }
                }
            }
        }

        /// <summary>[29-nov-2026, ronda 4] Leve 4 de la ronda 3 del revisor (latente): el ULTIMO paso terminado sin su «# resultado» tomaba el ✓
        /// del tono Bien del titular, contaba para «Los 5 pasos están bien» y las comprobaciones lo dejaban pasar. Hoy el trabajo siempre lo
        /// dice, asi que se prueba con sesiones REALES a las que se les quita esa linea (lo que pasaria si el trabajo se olvidara): el Listo de
        /// la primera instalacion (b) sin «# resultado paso=5 comprobado» y el informe de --comprobar (a2) sin «# resultado paso=5 simulado».
        /// A 96 y 144 ppp: lo que se ve sale del registro (LoQueSeVe, que ya no acepta «hecho y comprobado» ni «Los 5 pasos están bien» sin
        /// su «comprobado»), el paso 5 no se pinta con ✓ y el Listo dice el numero real.</summary>
        private static void SinResultadoDelUltimo(List<List<string>> sesiones, List<string> a2, string salida)
        {
            var b = sesiones.FirstOrDefault(s => Motivo(s) == "app-abierta" && s.Any(l => l.StartsWith("titular: Preparando", StringComparison.Ordinal)) &&
                                                 Enumerable.Range(1, 5).All(n => s.Contains("# resultado paso=" + n + " comprobado")));
            if (!Comprobar(b != null, "el registro trae la primera instalacion (b) con sus cinco «comprobado»")) return;
            var casos = new[]
            {
                Tuple.Create(new Estado("SinResultado-listo", b.Where(l => l != "# resultado paso=5 comprobado").ToList(), -1), ""),
                Tuple.Create(new Estado("SinResultado-informe", a2.Where(l => l != "# resultado paso=5 simulado").ToList(), -1), "Hecho,Hecho,Hecho,Simulado,SinConfirmar"),
            };
            foreach (var z in new[] { 1f, 1.5f })
            {
                int ppp = (int)Math.Round(96 * z);
                foreach (var c in casos)
                {
                    var e = c.Item1;
                    string et = e.Nombre + " a " + ppp + " ppp";
                    using (var v = Reproducir(e, z, salida))
                    {
                        Bombear();
                        Capturar(v, Path.Combine(salida, e.Nombre + "-" + ppp + ".png"));
                        SeVe(e, v, et);
                        NadaCortado(v, et);
                        var t = Todos(v).OfType<TarjetaDePasos>().First();
                        string pintados = t.Visible ? string.Join(",", t.EstadosPintados.Select(x => x.ToString()).ToArray()) : "";
                        Comprobar(pintados == c.Item2, et + ": el paso 5 sin su «# resultado» no se pinta con ✓: «" + pintados + "»");
                        var resumen = Todos(v).OfType<TextoSuelto>().FirstOrDefault(x => x.ConMarca && x.Visible);
                        if (e.Nombre == "SinResultado-listo")
                            Comprobar(resumen != null && resumen.Text == "4 de 5 pasos comprobados; 1 sin poder comprobarlo" && resumen.EstadoDeLaMarca == EstadoDelPaso.NoSeSabe,
                                et + ": el Listo no dice «Los 5 pasos están bien»: «" + (resumen == null ? "" : resumen.Text) + "»");
                    }
                }
            }
        }

        /// <summary>[29-nov-2026, ronda 4] Leve 2 de la ronda 3 del revisor: en Listo, «4 de 5 pasos comprobados; 1 sin poder comprobarlo» no
        /// decia cual ni por que. Debajo del resumen tiene que verse, ENTERA (sus letras todas, sin «…», a la vista en el cuerpo y en el alto
        /// que mide), la linea del trabajo que lo dice («Lo que no he podido comprobar: …», del registro tal cual).</summary>
        private static void PorQueEntero(Ventana v, Estado e, string et)
        {
            string linea = LoQueSeVe.PorQueEsperado(e.Lineas).FirstOrDefault() ?? "";
            var c = linea.Length == 0 ? null : Todos(v).OfType<TextoSuelto>().FirstOrDefault(x => x.Visible && x.Text == linea);
            bool entera = false;
            string como = "no se ve";
            if (c != null)
            {
                var cuerpo = Todos(v).OfType<CuerpoDesplazable>().First();
                if (cuerpo.AutoScroll)
                {
                    cuerpo.ScrollControlIntoView(c);   // con la letra enorme: lo que haria la persona con la rueda
                    Bombear();
                }

                var partes = Texto.Lineas(c.Text, c.Fuente, c.ClientSize.Width);
                int alto = c.Medir(c.Width).Height;
                Func<string, string> sinEspacios = delegate(string s) { return new string(s.Where(ch => !char.IsWhiteSpace(ch)).ToArray()); };
                bool aLaVista = ALaVistaEnElCuerpo(c, cuerpo);
                entera = aLaVista && sinEspacios(string.Concat(partes.ToArray())) == sinEspacios(c.Text) && !partes.Any(p => p.EndsWith("…", StringComparison.Ordinal)) && alto <= c.Height;
                como = partes.Count + " lineas de " + c.Width + " px, alto " + alto + " de " + c.Height + ", a la vista=" + aLaVista;
            }

            Comprobar(linea.StartsWith("Lo que no he podido comprobar: ", StringComparison.Ordinal) && entera,
                et + ": debajo del resumen, ENTERA y sin «…», cual no se pudo comprobar y por que («" + linea + "»): " + como);
        }

        /// <summary>[29-nov-2026, ronda 4] Seccion 10. Leve 1 de la ronda 3 del revisor (su caso E): a zoom 4,5 en OneDrive, abrir y cerrar
        /// «Ver detalles» dejaba el cuerpo desplazado 461 px (el titular fuera de la vista y el recuadro cortado abajo). Con las sesiones
        /// reales que lo recorren (OneDrive, FaltaJuego y juego-a-medias) a zoom 1, 2,25, 3,375 y 4,5: (a) abrirlos y cerrarlos con el
        /// enlace deja el cuerpo donde estaba y el titular a la vista (donde de verdad esta: RectangleToScreen); (b) si la persona lo habia
        /// bajado del todo, al cerrarlos vuelve abajo; (c) abiertos mientras trabaja, el final que los cierra (Indicar y Terminar) deja el
        /// titular a la vista. (d) [tras la ronda 4; leve 1 del revisor de la ronda 4] Lo mismo que (c) pero con el cuerpo bajado del todo
        /// antes de abrirlos, y tambien con la sesion real del Fallo: con 7bef23c el final los cerraba y devolvia el cuerpo a donde
        /// estaba (542 a zoom 4,5), con el titular «No se ha podido instalar el cooperativo» fuera de la vista.</summary>
        private static void VolverDeLosDetalles(List<List<string>> sesiones, List<List<string>> rotas, string salida)
        {
            foreach (var motivo in new[] { "documentos", "juego", "juego-a-medias", "fallo" })
            {
                var s = motivo == "fallo"
                    ? rotas.FirstOrDefault(x => Motivo(x).StartsWith("instalador codigo=", StringComparison.Ordinal))
                    : sesiones.FirstOrDefault(x => Motivo(x) == motivo);
                string nombre = motivo == "documentos" ? "OneDrive" : motivo == "juego" ? "FaltaJuego" : motivo == "fallo" ? "Fallo" : "juego-a-medias";
                if (!Comprobar(s != null, "el registro trae la sesion «" + motivo + "» (" + nombre + ")")) continue;
                var e = new Estado(nombre, s, -1);
                int ultimoTitular = s.FindLastIndex(l => l.StartsWith("titular: ", StringComparison.Ordinal));
                foreach (var z in new[] { 1f, 2.25f, 3.375f, 4.5f })
                {
                    string zz = z.ToString("0.###", CultureInfo.InvariantCulture);
                    using (var v = Reproducir(e, z, salida))
                    {
                        Bombear();
                        var enlace = Todos(v).OfType<BotonLienzo>().First(b => b.Clase == ClaseDeBoton.Enlace);
                        var cuerpo = Todos(v).OfType<CuerpoDesplazable>().First();
                        var titular = Todos(v).OfType<Titular>().First();
                        var marco = Todos(v).OfType<MarcoDelDetalle>().First();
                        int antes = -cuerpo.AutoScrollPosition.Y;
                        bool titularAntes = ALaVistaEnElCuerpo(titular, cuerpo);
                        enlace.PerformClick();
                        Bombear();
                        int abierto = -cuerpo.AutoScrollPosition.Y;
                        bool abiertos = marco.Visible;
                        enlace.PerformClick();
                        Bombear();
                        int cerrado = -cuerpo.AutoScrollPosition.Y;
                        bool titularDespues = ALaVistaEnElCuerpo(titular, cuerpo);
                        Comprobar(abiertos && !marco.Visible && cerrado == antes && titularAntes && titularDespues,
                            nombre + " a zoom " + zz + ": abrir y cerrar «Ver detalles» (cuerpo desplazable=" + cuerpo.AutoScroll + "): desplazado " + antes + " -> abierto " + abierto + " -> cerrado " + cerrado +
                            "; titular a la vista antes=" + titularAntes + ", despues=" + titularDespues);
                        NadaCortado(v, nombre + " tras abrir y cerrar «Ver detalles» a zoom " + zz);
                        Capturar(v, Path.Combine(salida, "volver-de-detalles-" + nombre + "-zoom" + zz + ".png"));
                        if (cuerpo.AutoScroll)
                        {
                            cuerpo.AutoScrollPosition = new Point(0, 100000);   // la persona lo baja del todo con la rueda
                            Bombear();
                            int abajo = -cuerpo.AutoScrollPosition.Y;
                            enlace.PerformClick();
                            Bombear();
                            enlace.PerformClick();
                            Bombear();
                            int otraVez = -cuerpo.AutoScrollPosition.Y;
                            Comprobar(abajo > 0 && otraVez == abajo, nombre + " a zoom " + zz + ": bajado del todo (" + abajo + "), abrir y cerrar «Ver detalles» lo deja ahi (" + otraVez + ")");
                        }
                    }

                    using (var v = Reproducir(e, z, salida, ultimoTitular))
                    {
                        Bombear();
                        var cuerpo = Todos(v).OfType<CuerpoDesplazable>().First();
                        var titular = Todos(v).OfType<Titular>().First();
                        var marco = Todos(v).OfType<MarcoDelDetalle>().First();
                        bool aLaVista = ALaVistaEnElCuerpo(titular, cuerpo);
                        Comprobar(!marco.Visible && aLaVista, nombre + " a zoom " + zz + ": con «Ver detalles» abierto mientras trabaja, al terminar (la explicacion a la vista): desplazado " +
                                                             (-cuerpo.AutoScrollPosition.Y) + ", titular a la vista=" + aLaVista);
                        if (z == 4.5f) Capturar(v, Path.Combine(salida, "volver-de-detalles-al-terminar-" + nombre + "-zoom" + zz + ".png"));
                    }

                    using (var v = Reproducir(e, z, salida, ultimoTitular, true))
                    {
                        Bombear();
                        var cuerpo = Todos(v).OfType<CuerpoDesplazable>().First();
                        var titular = Todos(v).OfType<Titular>().First();
                        var marco = Todos(v).OfType<MarcoDelDetalle>().First();
                        bool aLaVista = ALaVistaEnElCuerpo(titular, cuerpo);
                        Comprobar(!marco.Visible && aLaVista, nombre + " a zoom " + zz + ": bajado del todo, «Ver detalles» abierto y llega el final (que los cierra): desplazado " +
                                                             (-cuerpo.AutoScrollPosition.Y) + ", titular a la vista=" + aLaVista);
                        if (z == 4.5f) Capturar(v, Path.Combine(salida, "volver-de-detalles-bajado-al-terminar-" + nombre + "-zoom" + zz + ".png"));
                    }
                }
            }
        }

        /// <summary>El control se ve ENTERO dentro de lo que se ve del cuerpo (rectangulos de pantalla de verdad: RectangleToScreen).</summary>
        private static bool ALaVistaEnElCuerpo(Control c, CuerpoDesplazable cuerpo)
        {
            if (!c.Visible || !c.IsHandleCreated) return false;
            var visto = cuerpo.RectangleToScreen(cuerpo.ClientRectangle);
            var r = c.RectangleToScreen(c.ClientRectangle);
            return visto.Contains(r);
        }

        /// <summary>[29-nov-2026] El icono PINTADO de cada paso de la tarjeta (y la marca del resumen) es, pixel a pixel, el de su estado.</summary>
        private static void IconosDeSuEstado(Ventana v, string et)
        {
            var p = Paleta.Actual();
            var malos = new List<string>();
            int mirados = 0, ocultos = 0;
            var cuerpo = Todos(v).OfType<CuerpoDesplazable>().First();
            var tarjeta = Todos(v).OfType<TarjetaDePasos>().First();
            var conMarca = Todos(v).OfType<TextoSuelto>().FirstOrDefault(x => x.ConMarca && x.Visible);
            Control aLaVista = tarjeta.Visible ? (Control)tarjeta : conMarca;
            if (aLaVista != null && cuerpo.AutoScroll)
            {
                cuerpo.ScrollControlIntoView(aLaVista);   // con la letra enorme, la tarjeta (o el resumen) a la vista: lo que haria la persona con la rueda
                Bombear();
            }

            var seVe = new Rectangle(v.PointToClient(cuerpo.PointToScreen(Point.Empty)), cuerpo.ClientSize);   // lo que se ve del cuerpo
            using (var bmp = new Bitmap(v.Width, v.Height, PixelFormat.Format32bppArgb))
            {
                v.DrawToBitmap(bmp, new Rectangle(0, 0, v.Width, v.Height));
                var t = Todos(v).OfType<TarjetaDePasos>().First();
                if (t.Visible)
                {
                    var o = v.PointToClient(t.PointToScreen(Point.Empty));
                    for (int k = 0; k < t.IconosPintados.Count; k++)
                    {
                        var r = t.IconosPintados[k];
                        var enVentana = new Rectangle(o.X + r.X, o.Y + r.Y, r.Width, r.Height);
                        if (!seVe.Contains(enVentana))
                        {
                            ocultos++;   // desplazado fuera de la vista (letra enorme): no se pinta ahi
                            continue;
                        }

                        int d = Distintos(Trozo(bmp, enVentana), Referencia(t.EstadosPintados[k], r.Size, p.Panel, p));
                        mirados++;
                        if (d > 3) malos.Add("paso " + t.Filas[k].Numero + " (" + t.EstadosPintados[k] + "): " + d + " pixeles distintos");
                    }
                }

                var resumen = Todos(v).OfType<TextoSuelto>().FirstOrDefault(x => x.ConMarca && x.Visible);
                if (resumen != null && !resumen.IconoPintado.IsEmpty)
                {
                    var o = v.PointToClient(resumen.PointToScreen(Point.Empty));
                    var r = resumen.IconoPintado;
                    var enVentana = new Rectangle(o.X + r.X, o.Y + r.Y, r.Width, r.Height);
                    if (seVe.Contains(enVentana))
                    {
                        int d = Distintos(Trozo(bmp, enVentana), Referencia(resumen.EstadoDeLaMarca, r.Size, p.Fondo, p));
                        mirados++;
                        if (d > 3) malos.Add("marca del resumen (" + resumen.EstadoDeLaMarca + "): " + d + " pixeles distintos");
                    }
                    else ocultos++;
                }
            }

            Comprobar(malos.Count == 0 && mirados > 0, et + ": cada icono pintado es el de su estado (" + mirados + " mirados pixel a pixel" + (ocultos > 0 ? ", " + ocultos + " fuera de la vista" : "") + ")" +
                                                       (malos.Count == 0 ? "" : ": " + string.Join("; ", malos.ToArray())));
        }

        private static Bitmap Referencia(EstadoDelPaso e, Size s, Color fondo, Paleta p)
        {
            var b = new Bitmap(Math.Max(1, s.Width), Math.Max(1, s.Height), PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(b))
            {
                g.Clear(fondo);
                Dibujo.IconoDePaso(g, new RectangleF(0, 0, s.Width, s.Height), e, p);
            }

            return b;
        }

        private static Bitmap Trozo(Bitmap b, Rectangle r)
        {
            return b.Clone(Rectangle.Intersect(r, new Rectangle(Point.Empty, b.Size)), PixelFormat.Format32bppArgb);
        }

        /// <summary>Cuantos pixeles se distinguen (alguno de sus tres colores difiere en mas de 24). Libera las dos imagenes.</summary>
        private static int Distintos(Bitmap a, Bitmap b)
        {
            using (a)
            using (b)
            {
                if (a.Size != b.Size) return int.MaxValue;
                int n = 0;
                for (int y = 0; y < a.Height; y++)
                    for (int x = 0; x < a.Width; x++)
                    {
                        Color c = a.GetPixel(x, y), d = b.GetPixel(x, y);
                        if (Math.Abs(c.R - d.R) > 24 || Math.Abs(c.G - d.G) > 24 || Math.Abs(c.B - d.B) > 24) n++;
                    }

                return n;
            }
        }

        private static double Luminancia(Color c)
        {
            Func<int, double> canal = delegate(int v)
            {
                double s = v / 255.0;
                return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
            };
            return 0.2126 * canal(c.R) + 0.7152 * canal(c.G) + 0.0722 * canal(c.B);
        }

        private static double Contraste(Color a, Color b)
        {
            double la = Luminancia(a), lb = Luminancia(b);
            return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
        }

        private static string Hex(Color c)
        {
            return c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2");
        }

        /// <summary>Le dicta a la ventana lineas de una sesion real (paso, titular, # ocupado y, desde el 29-nov-2026, # resultado), con
        /// el tono Normal en los titulares (las de antes del ultimo).</summary>
        private static void DictarLineas(Ventana v, List<string> lineas)
        {
            foreach (var l in lineas)
            {
                if (l.StartsWith("titular: ", StringComparison.Ordinal)) v.Titular(l.Substring(9), Tono.Normal);
                else if (l.StartsWith("paso: ", StringComparison.Ordinal) && l != "paso: " + LoQueSeVe.AvisoDeNoCerrar) v.Decir(l.Substring(6));
                else if (l == "# ocupado=si") v.Ocupado(true);
                else if (l == "# ocupado=no") v.Ocupado(false);
                else
                {
                    int paso;
                    ResultadoDelPaso r;
                    if (VistaDePasos.LeerResultado(l, out paso, out r)) v.Resultado(paso, r);
                }
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int L, T, R, B;
        }

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr h, out RECT r);

        [DllImport("user32.dll")]
        private static extern bool GetClientRect(IntPtr h, out RECT r);

        /// <summary>[29-nov-2026] Donde esta DE VERDAD cada hija visible (GetWindowRect pasado al cliente de su padre) frente a su Bounds de
        /// WinForms, y el cliente de la ventana (GetClientRect) frente a su ClientSize. Vacia = todo donde WinForms dice (leve 5 de la ronda 2
        /// del revisor: «nada cortado» solo leia Bounds, y daba bien con las hijas fuera de su sitio).</summary>
        private static List<string> FueraDeSuSitio(Ventana v)
        {
            var r = new List<string>();
            RECT cr;
            GetClientRect(v.Handle, out cr);
            if (cr.R - cr.L != v.ClientSize.Width || cr.B - cr.T != v.ClientSize.Height)
                r.Add("la ventana: cliente Win32 " + (cr.R - cr.L) + "x" + (cr.B - cr.T) + " y ClientSize " + v.ClientSize.Width + "x" + v.ClientSize.Height);
            foreach (var c in Todos(v))
            {
                if (!c.Visible || !c.IsHandleCreated || c.Parent == null || !IsWindowVisible(c.Handle)) continue;
                RECT w;
                GetWindowRect(c.Handle, out w);
                var a = c.Parent.PointToClient(new Point(w.L, w.T));
                var real = new Rectangle(a.X, a.Y, w.R - w.L, w.B - w.T);
                if (real != c.Bounds) r.Add(Nombre(c) + " Win32 " + real + " y WinForms " + c.Bounds);
            }

            return r;
        }

        /// <summary>Nada se sale de su contenedor (salvo dentro del cuerpo desplazable, que entonces desplaza) y cada texto cabe en
        /// su control (el alto que mide = el que tiene). [29-nov-2026] Y cada hija esta DE VERDAD donde dice WinForms (FueraDeSuSitio): asi
        /// lo de arriba, que mira Bounds, vale tambien para lo que se ve.</summary>
        private static void NadaCortado(Ventana v, string et)
        {
            var problemas = new List<string>();
            problemas.AddRange(FueraDeSuSitio(v));
            Recorrer(v, problemas);
            var cuerpo = v.Controls.OfType<Panel>().First();
            int contenido = cuerpo.Controls.Cast<Control>().Where(c => c.Visible).Select(c => c.Bottom - cuerpo.AutoScrollPosition.Y).DefaultIfEmpty(0).Max();
            if (contenido > cuerpo.ClientSize.Height && !cuerpo.AutoScroll) problemas.Add("el cuerpo necesita " + contenido + " px y tiene " + cuerpo.ClientSize.Height + " sin desplazarse");
            Comprobar(problemas.Count == 0, et + ": nada cortado" + (problemas.Count == 0 ? "" : ": " + string.Join("; ", problemas.ToArray())));
        }

        private static void Recorrer(Control padre, List<string> problemas)
        {
            foreach (Control c in padre.Controls)
            {
                if (!c.Visible) continue;
                bool enDesplazable = padre is ScrollableControl && ((ScrollableControl)padre).AutoScroll;
                if (!enDesplazable && (c.Left < 0 || c.Top < 0 || c.Right > padre.ClientSize.Width || c.Bottom > padre.ClientSize.Height))
                    problemas.Add(Nombre(c) + " " + c.Bounds + " fuera de " + Nombre(padre) + " " + padre.ClientSize);
                if (enDesplazable && (c.Left < 0 || c.Right > padre.ClientSize.Width)) problemas.Add(Nombre(c) + " se sale a lo ancho");
                var t = c as Titular;
                if (t != null && t.Medir(t.Width) > t.Height) problemas.Add("titular: necesita " + t.Medir(t.Width) + " px de alto y tiene " + t.Height);
                var ind = c as Indicacion;
                if (ind != null && ind.Medir(ind.Width) > ind.Height) problemas.Add("indicacion: necesita " + ind.Medir(ind.Width) + " y tiene " + ind.Height);
                var ts = c as TextoSuelto;
                if (ts != null && ts.Medir(ts.Width).Height > ts.Height) problemas.Add("texto «" + ts.Text + "»: necesita " + ts.Medir(ts.Width).Height + " y tiene " + ts.Height);
                var tj = c as TarjetaDePasos;
                if (tj != null && tj.Medir(tj.Width) > tj.Height) problemas.Add("tarjeta: necesita " + tj.Medir(tj.Width) + " y tiene " + tj.Height);
                var b = c as BotonLienzo;
                if (b != null && b.Clase != ClaseDeBoton.CerrarVentana)
                {
                    var s = b.Medir(b.Width);
                    if (s.Height > b.Height) problemas.Add("boton «" + b.Text + "»: necesita " + s + " y tiene " + b.Size);
                }

                Recorrer(c, problemas);
            }
        }

        private static string Nombre(Control c)
        {
            return c.GetType().Name + (c.Text.Length > 0 && c.Text.Length < 30 ? "«" + c.Text + "»" : "");
        }

        // ---- El par lado a lado ---------------------------------------------------------------------------------------------

        private static void Par(string lienzo, string ventana, string png, string estado, int ppp)
        {
            using (var a = Image.FromFile(lienzo))
            using (var b = Image.FromFile(ventana))
            using (var f = new Font("Segoe UI", 15, FontStyle.Bold, GraphicsUnit.Pixel))
            {
                int cab = 34, m = 16;
                int w = a.Width + b.Width + 3 * m, h = Math.Max(a.Height, b.Height) + cab + 2 * m;
                using (var bmp = new Bitmap(w, h, PixelFormat.Format24bppRgb))
                using (var g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.FromArgb(0x55, 0x55, 0x5A));
                    TextRenderer.DrawText(g, "Lienzo aprobado (Edge) - " + estado + " - " + ppp + " ppp", f, new Point(m, m), Color.White);
                    TextRenderer.DrawText(g, "Ventana del lanzador (WinForms) - " + ppp + " ppp", f, new Point(2 * m + a.Width, m), Color.White);
                    g.DrawImage(a, m, m + cab, a.Width, a.Height);
                    g.DrawImage(b, 2 * m + a.Width, m + cab, b.Width, b.Height);
                    bmp.Save(png, ImageFormat.Png);
                }
            }
        }

        // ---- Teclado, barra de titulo y barra de tareas ---------------------------------------------------------------------

        private static void Bombear()
        {
            for (int i = 0; i < 5; i++)
            {
                Application.DoEvents();
                System.Threading.Thread.Sleep(20);
            }
        }

        private static List<Control> Todos(Control c)
        {
            var r = new List<Control>();
            foreach (Control h in c.Controls)
            {
                r.Add(h);
                r.AddRange(Todos(h));
            }

            return r;
        }

        private static void Teclado(List<Estado> estados, string salida)
        {
            var programa = estados.First(e => e.Nombre == "FaltaPrograma");
            var main = estados.First(e => e.Nombre == "Main");

            // Orden de Tab: los controles que se pueden enfocar, en el orden de la ventana.
            using (var v = Reproducir(programa, 1f, salida))
            {
                var orden = new List<string>();
                Control c = null;
                for (int i = 0; i < 20; i++)
                {
                    c = v.GetNextControl(c, true);
                    if (c == null) break;
                    // GetNextControl recorre el orden de Tab entero, contenedores incluidos (como la tecla Tab).
                    if (c.CanSelect && c.TabStop) orden.Add(c is Button ? "«" + (c.Text.Length > 0 ? c.Text : c.AccessibleName) + "»" + (c.Parent is BarraDeTitulo ? " (dentro de BarraDeTitulo)" : "") : c.GetType().Name);
                }

                Decir("    Tab (FaltaPrograma): " + string.Join(" -> ", orden.ToArray()));
                Comprobar(orden.Count == 4 && orden[0] == "«Ver detalles»" && orden[1] == "«Cerrar»" && orden[2] == "«Abrir la página de Microsoft»" && orden[3].StartsWith("«Cerrar» (dentro de BarraDeTitulo", StringComparison.Ordinal),
                    "Tab llega a los cuatro botones en orden: Ver detalles, Cerrar, la accion y la «✕» de la barra");
                var x = Todos(v).OfType<BotonLienzo>().First(b => b.Clase == ClaseDeBoton.CerrarVentana);
                Comprobar(x.Text == "" && x.AccessibleName == "Cerrar" && x.AccessibilityObject.Name == "Cerrar" && x.AccessibilityObject.Role == AccessibleRole.PushButton,
                    "la «✕» de la barra: boton sin texto, nombre accesible «" + x.AccessibilityObject.Name + "», papel " + x.AccessibilityObject.Role);
                Comprobar(v.AcceptButton == Todos(v).OfType<BotonLienzo>().First(b => b.Clase == ClaseDeBoton.Primario) && v.CancelButton != null && ((Control)v.CancelButton).Text == "Cerrar",
                    "Intro = la accion y Esc = «Cerrar» en un estado con boton");

                // Foco visible: el anillo, pintado sin quitarle el foco a nadie (BotonLienzo.FocoDibujado).
                foreach (var b in new[] { Todos(v).OfType<BotonLienzo>().First(q => q.Clase == ClaseDeBoton.Primario), Todos(v).OfType<BotonLienzo>().First(q => q.Clase == ClaseDeBoton.Secundario), Todos(v).OfType<BotonLienzo>().First(q => q.Clase == ClaseDeBoton.Enlace), x })
                {
                    BotonLienzo.FocoDibujado = b;
                    b.Invalidate();
                    Capturar(v, Path.Combine(salida, "foco-" + b.Clase + ".png"));
                }

                BotonLienzo.FocoDibujado = null;

                // Barra de titulo: se arrastra (Windows la toma por barra de titulo) y la «✕» no.
                var barra = Todos(v).OfType<BarraDeTitulo>().First();
                var enBarra = v.PointToScreen(new Point(barra.Left + 120, barra.Top + barra.Height / 2));
                var enCuerpo = v.PointToScreen(new Point(v.Width / 2, v.Height / 2));
                int htForm = SendMessageW(v.Handle, 0x0084, IntPtr.Zero, Punto(enBarra)).ToInt32();
                int htBarra = SendMessageW(barra.Handle, 0x0084, IntPtr.Zero, Punto(enBarra)).ToInt32();
                int htCuerpo = SendMessageW(v.Handle, 0x0084, IntPtr.Zero, Punto(enCuerpo)).ToInt32();
                Comprobar(htForm == 2 && htBarra == -1 && htCuerpo == 1, "WM_NCHITTEST: la barra le dice a Windows HTTRANSPARENT (" + htBarra + ") y la ventana HTCAPTION (" + htForm + ") en la barra y HTCLIENT (" + htCuerpo + ") en el cuerpo: se mueve arrastrando la barra");
                int estilo = GetWindowLongW(v.Handle, -16);
                Comprobar((estilo & 0x00080000) != 0 && (estilo & 0x00020000) != 0 && (estilo & 0x00C00000) != 0x00C00000,
                    "estilo 0x" + estilo.ToString("X8") + ": con menu de la ventana (Alt+Espacio) y minimizar, sin marco de Windows");
            }

            // Barra de tareas: con ShowInTaskbar (el doble clic de verdad, sin --fuera-de-pantalla) la ventana no tiene dueno ni es de herramientas.
            Ventana.ZoomForzado = 1f;
            using (var v = new Ventana(Opciones.Leer(new string[0]), new Registro(Path.Combine(salida, "arnes-lanzador.log")), @"C:\junto", @"C:\carpeta", false))
            {
                v.ArrancarTrabajo = false;
                IntPtr h = v.Handle;   // se crea la ventana sin ensenarla
                int ex = GetWindowLongW(h, -20);
                IntPtr dueno = GetWindow(h, 4);
                Comprobar(v.ShowInTaskbar && dueno == IntPtr.Zero && (ex & 0x00000080) == 0,
                    "barra de tareas: ShowInTaskbar, sin dueno (" + dueno + ") y sin WS_EX_TOOLWINDOW (estilo extendido 0x" + ex.ToString("X8") + ")");
                Comprobar(v.Icon != null && v.Icon.Width > 0, "la ventana lleva el icono del logo (" + (v.Icon == null ? "ninguno" : v.Icon.Width + "x" + v.Icon.Height) + ")");
            }

            // La «✕» (WM_SYSCOMMAND SC_CLOSE, lo mismo que pulsa probar-lanzador) mientras instala: no cierra y lo dice.
            using (var v = Reproducir(main, 1f, salida))
            {
                bool cerrada = false;
                v.FormClosed += delegate { cerrada = true; };
                v.Ocupado(true);
                PostMessageW(v.Handle, 0x0112, new IntPtr(0xF060), IntPtr.Zero);
                Bombear();
                var lista = Hijas(v.Handle).First(q => q.Clase.IndexOf("EDIT", StringComparison.OrdinalIgnoreCase) >= 0).Texto;
                Comprobar(!cerrada && lista.Contains("(Espera, no la cierres todavía"), "SC_CLOSE mientras instala: la ventana sigue y lo dice en la lista");
                Capturar(v, Path.Combine(salida, "main-cierre-impedido.png"));
                // La «✕» de la barra, pulsada (su Click): tampoco cierra.
                Todos(v).OfType<BotonLienzo>().First(b => b.Clase == ClaseDeBoton.CerrarVentana).PerformClick();
                Bombear();
                Comprobar(!cerrada, "la «✕» de la barra mientras instala: tampoco cierra");
                v.Ocupado(false);
                // Vista de detalles en Main.
                Todos(v).OfType<BotonLienzo>().First(b => b.Clase == ClaseDeBoton.Enlace).PerformClick();
                Bombear();
                Capturar(v, Path.Combine(salida, "Main-detalles-96.png"));
                var enlace = Todos(v).OfType<BotonLienzo>().First(b => b.Clase == ClaseDeBoton.Enlace);
                Comprobar(enlace.Text == "Ver los pasos" && Todos(v).OfType<MarcoDelDetalle>().First().Visible, "«Ver detalles» cambia a la lista entera y el enlace pasa a «Ver los pasos»");
                PostMessageW(v.Handle, 0x0112, new IntPtr(0xF060), IntPtr.Zero);
                Bombear();
                Comprobar(cerrada, "SC_CLOSE sin estar instalando: se cierra");
            }

            // Alt+F4 (WM_SYSKEYDOWN F4 con la tecla Alt, enviado a la ventana y al boton). Calibracion: lo mismo a un Form normal con
            // marco de Windows (el lanzador de antes): si ese tampoco se cierra, la simulacion no vale y se dice.
            using (var normal = new Form())
            {
                normal.FormBorderStyle = FormBorderStyle.FixedDialog;
                normal.StartPosition = FormStartPosition.Manual;
                normal.Location = new Point(-32000, -32000);
                normal.ShowInTaskbar = false;
                var bn = new Button();
                bn.Text = "x";
                normal.Controls.Add(bn);
                bool cerradaNormal = false;
                normal.FormClosed += delegate { cerradaNormal = true; };
                normal.Show();
                AltF4(bn.Handle);
                Decir("    calibracion: un Form normal con marco " + (cerradaNormal ? "SI" : "NO") + " se cierra con este Alt+F4 simulado");
            }

            foreach (var objetivo in new[] { "ventana", "boton" })
            {
                using (var v = Reproducir(estados.First(e => e.Nombre == "OneDrive"), 1f, salida))
                {
                    bool cerrada = false;
                    v.FormClosed += delegate { cerrada = true; };
                    IntPtr h = objetivo == "ventana" ? v.Handle : Todos(v).OfType<BotonLienzo>().First(b => b.Clase == ClaseDeBoton.Secundario).Handle;
                    AltF4(h);
                    Comprobar(cerrada, "Alt+F4 (a la " + objetivo + "): se cierra");
                }
            }

            // Letra enorme (zoom 4,5): el cuerpo se desplaza y es una parada de Tab que baja con Av Pag.
            using (var v = Reproducir(estados.First(e => e.Nombre == "Fallo"), 4.5f, salida))
            {
                var c = v.Controls.OfType<CuerpoDesplazable>().First();
                int antes = c.AutoScrollPosition.Y;
                PostMessageW(c.Handle, 0x0100, new IntPtr(0x22), new IntPtr(1));
                PostMessageW(c.Handle, 0x0101, new IntPtr(0x22), new IntPtr(1 | (1 << 30) | (1 << 31)));
                Bombear();
                int despues = c.AutoScrollPosition.Y;
                Comprobar(c.AutoScroll && c.TabStop && despues < antes, "cuerpo desplazable: parada de Tab y Av Pag lo baja (" + antes + " -> " + despues + ")");
                Capturar(v, Path.Combine(salida, "grande-Fallo-zoom4.5-avpag.png"));
                NadaCortado(v, "Fallo a zoom 4,5 tras Av Pag");
            }

            // Esc: «Cerrar» (CancelButton). Intro sin accion: «Cerrar» (AcceptButton).
            foreach (var tecla in new[] { 0x1B, 0x0D })
            {
                using (var v = Reproducir(estados.First(e => e.Nombre == "Listo"), 1f, salida))
                {
                    bool cerrada = false;
                    v.FormClosed += delegate { cerrada = true; };
                    var cerrar = Todos(v).OfType<BotonLienzo>().First(b => b.Clase == ClaseDeBoton.Secundario);
                    PostMessageW(cerrar.Handle, 0x0100, new IntPtr(tecla), new IntPtr(1));
                    PostMessageW(cerrar.Handle, 0x0101, new IntPtr(tecla), new IntPtr(1 | (1 << 30) | (1 << 31)));
                    Bombear();
                    Comprobar(cerrada, (tecla == 0x1B ? "Esc" : "Intro") + " en Listo: se cierra con «Cerrar»");
                }
            }
        }

        /// <summary>Alt pulsada SOLO en el estado de teclado de este hilo (SetKeyboardState no toca el de nadie mas), WM_SYSKEYDOWN y
        /// WM_SYSKEYUP de F4 con el bit de Alt, y que se procesen.</summary>
        private static void AltF4(IntPtr h)
        {
            var estado = new byte[256];
            GetKeyboardState(estado);
            var antes = (byte[])estado.Clone();
            estado[0x12] = 0x80;
            estado[0xA4] = 0x80;
            SetKeyboardState(estado);
            PostMessageW(h, 0x0104, new IntPtr(0x73), new IntPtr(1 | (0x3E << 16) | (1 << 29)));
            PostMessageW(h, 0x0105, new IntPtr(0x73), new IntPtr(1 | (0x3E << 16) | (1 << 29) | (1 << 30) | (1 << 31)));
            Bombear();
            SetKeyboardState(antes);
        }

        private static IntPtr Punto(Point p)
        {
            return new IntPtr(((p.Y & 0xFFFF) << 16) | (p.X & 0xFFFF));
        }

        private delegate bool EnumProc(IntPtr hwnd, IntPtr l);

        [DllImport("user32.dll")]
        private static extern bool EnumChildWindows(IntPtr padre, EnumProc proc, IntPtr l);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassNameW(IntPtr h, StringBuilder s, int max);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr h);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessageW(IntPtr h, int msg, IntPtr w, StringBuilder l);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessageW(IntPtr h, int msg, IntPtr w, IntPtr l);

        [DllImport("user32.dll")]
        private static extern bool PostMessageW(IntPtr h, int msg, IntPtr w, IntPtr l);

        [DllImport("user32.dll")]
        private static extern int GetWindowLongW(IntPtr h, int i);

        [DllImport("user32.dll")]
        private static extern IntPtr GetWindow(IntPtr h, int cmd);

        [DllImport("user32.dll")]
        private static extern bool GetKeyboardState(byte[] estado);

        [DllImport("user32.dll")]
        private static extern bool SetKeyboardState(byte[] estado);
    }
}
