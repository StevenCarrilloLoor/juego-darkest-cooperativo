// Lanzador de un clic: el aspecto del lienzo aprobado por el dueno el 28-nov-2026 (C# 5, WinForms/GDI+ de .NET Framework 4.8,
// sin bibliotecas). Colores, letras, el logo y los iconos. Las medidas del lienzo van en pixeles a 96 ppp y se multiplican por el
// ZOOM de la ventana (escala de Windows x «Hacer el texto mas grande»). Siempre oscuro, como el juego (no sigue el tema claro de
// Windows: decision del 28-nov-2026); con Contraste alto de Windows usa los colores del sistema. Contraste medido de cada par en
// docs\LANZADOR-LIENZO.md.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DDCoop.Lanzador
{
    /// <summary>Los colores con nombre y funcion. <see cref="DelLienzo"/> = los del lienzo; <see cref="DelSistema"/> = Contraste alto.</summary>
    internal sealed class Paleta
    {
        public bool ContrasteAlto;
        public Color Fondo;          // la ventana
        public Color Barra;          // barra de titulo y vista de detalles
        public Color Panel;          // tarjeta de pasos y recuadros
        public Color Borde;          // borde de la ventana y de las tarjetas
        public Color Divisor;        // linea bajo la barra; pista de la barra de avance; boton de la barra al pasar
        public Color Texto;          // texto principal
        public Color Cuerpo;         // parrafos
        public Color Tenue;          // lineas secundarias y notas
        public Color Oro;            // titulares, enlace, marca de hecho, anillo de foco
        public Color OroApagado;     // aro de hecho, avance
        public Color Primario;       // relleno del boton principal
        public Color BordeDeBoton;   // borde del boton secundario
        public Color Error;          // titular de fallo y aspa
        public Color ErrorFuerte;    // aro del icono de fallo
        public Color ErrorBorde, ErrorFondo, ErrorTexto;   // la caja de lo que fallo
        public Color Detalle;        // texto de la vista de detalles
        public Color TextoPrimario;  // texto del boton principal
        public Color PrimarioEncima, PrimarioPulsado, SecundarioEncima, SecundarioPulsado;
        public Color Enlace;

        public static Paleta Actual()
        {
            return SystemInformation.HighContrast || ContrasteAltoForzado ? DelSistema() : DelLienzo();
        }

        /// <summary>true = los colores del sistema aunque Contraste alto este apagado. Solo lo usa el arnes de capturas
        /// (herramientas\lanzador\Arnes) para ver ese camino sin cambiar un ajuste de Windows; en el lanzador es siempre false.</summary>
        internal static bool ContrasteAltoForzado { get; set; }

        public static Paleta DelLienzo()
        {
            var p = new Paleta();
            p.Fondo = Hex(0x120D0B);
            p.Barra = Hex(0x0B0807);
            p.Panel = Hex(0x17110E);
            p.Borde = Hex(0x4A3826);
            p.Divisor = Hex(0x2B201A);
            p.Texto = Hex(0xE8DDC8);
            p.Cuerpo = Hex(0xD9CDB6);
            p.Tenue = Hex(0xBFB29C);
            p.Oro = Hex(0xE8A531);
            p.OroApagado = Hex(0xB08A3E);
            p.Primario = p.OroApagado;
            p.BordeDeBoton = p.OroApagado;
            p.Error = Hex(0xE0574A);
            p.ErrorFuerte = Hex(0xC8352A);
            p.ErrorBorde = Hex(0x6B2620);
            p.ErrorFondo = Hex(0x1E0F0D);
            p.ErrorTexto = Hex(0xF0C9C2);
            p.Detalle = Hex(0xCFC3AE);
            p.TextoPrimario = Hex(0x120D0B);
            p.PrimarioEncima = Hex(0xC49A4A);     // 7,4:1 con su texto
            p.PrimarioPulsado = Hex(0x9C7934);
            p.SecundarioEncima = Hex(0x221912);   // 12,8:1 con #E8DDC8
            p.SecundarioPulsado = Hex(0x2B201A);
            p.Enlace = p.Oro;
            return p;
        }

        /// <summary>Contraste alto de Windows: los colores que eligio la persona (fondo, texto, resaltado, enlace). El color deja de
        /// distinguir fallo de aviso: lo distinguen el icono y las palabras.</summary>
        public static Paleta DelSistema()
        {
            var p = new Paleta();
            p.ContrasteAlto = true;
            p.Fondo = SystemColors.Window;
            p.Barra = SystemColors.Window;
            p.Panel = SystemColors.Window;
            p.Borde = SystemColors.WindowText;
            p.Divisor = SystemColors.WindowText;
            p.Texto = SystemColors.WindowText;
            p.Cuerpo = SystemColors.WindowText;
            p.Tenue = SystemColors.WindowText;
            p.Oro = SystemColors.WindowText;
            p.OroApagado = SystemColors.WindowText;
            p.Error = SystemColors.WindowText;
            p.ErrorFuerte = SystemColors.WindowText;
            p.ErrorBorde = SystemColors.WindowText;
            p.ErrorFondo = SystemColors.Window;
            p.ErrorTexto = SystemColors.WindowText;
            p.Detalle = SystemColors.WindowText;
            p.TextoPrimario = SystemColors.HighlightText;
            p.Primario = SystemColors.Highlight;
            p.BordeDeBoton = SystemColors.WindowText;
            p.PrimarioEncima = SystemColors.Highlight;
            p.PrimarioPulsado = SystemColors.Highlight;
            p.SecundarioEncima = SystemColors.Window;
            p.SecundarioPulsado = SystemColors.Window;
            p.Enlace = SystemColors.HotTrack;
            return p;
        }

        private static Color Hex(int rgb)
        {
            return Color.FromArgb((rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);
        }
    }

    /// <summary>Las letras del lienzo a un zoom: Segoe UI para el texto, Palatino Linotype para los titulares (las dos vienen con
    /// Windows) y Consolas para los detalles. Tamanos en pixeles del lienzo x zoom.</summary>
    internal sealed class Letras : IDisposable
    {
        public readonly float Zoom;
        public readonly Font Barra, Cuerpo, Tenue, Nombre, Boton, BotonFuerte, Titular, TitularMenor, TitularListo, Listo, Detalle;

        public Letras(float zoom)
        {
            Zoom = zoom;
            Barra = Fuente(12, FontStyle.Regular, "Segoe UI");
            Cuerpo = Fuente(14, FontStyle.Regular, "Segoe UI");
            Tenue = Fuente(13, FontStyle.Regular, "Segoe UI");
            Nombre = Fuente(14, FontStyle.Regular, "Segoe UI Semibold");
            Boton = Fuente(14, FontStyle.Regular, "Segoe UI");
            BotonFuerte = Fuente(14, FontStyle.Regular, "Segoe UI Semibold");
            Titular = Fuente(26, FontStyle.Bold, "Palatino Linotype", "Book Antiqua", "Georgia");
            TitularMenor = Fuente(24, FontStyle.Bold, "Palatino Linotype", "Book Antiqua", "Georgia");
            TitularListo = Fuente(28, FontStyle.Bold, "Palatino Linotype", "Book Antiqua", "Georgia");
            Listo = Fuente(15, FontStyle.Regular, "Segoe UI");
            Detalle = Fuente(12, FontStyle.Regular, "Consolas", "Cascadia Mono", "Courier New");
        }

        /// <summary>La primera familia instalada de la lista (GDI+ cambia en silencio una que no esta por otra: se mira su nombre); si
        /// no hay ninguna, la letra de los mensajes de Windows.</summary>
        private Font Fuente(float px, FontStyle estilo, params string[] familias)
        {
            float tam = Math.Max(1f, px * Zoom);
            foreach (var f in familias)
            {
                var fuente = new Font(f, tam, estilo, GraphicsUnit.Pixel);
                if (string.Equals(fuente.Name, f, StringComparison.OrdinalIgnoreCase)) return fuente;
                fuente.Dispose();
            }

            // «Segoe UI Semibold» que no este: la negrita de Segoe UI.
            if (familias.Length == 1 && familias[0] == "Segoe UI Semibold") return Fuente(px, FontStyle.Bold, "Segoe UI");
            return new Font(SystemFonts.MessageBoxFont.FontFamily, tam, estilo, GraphicsUnit.Pixel);
        }

        public int Px(float medidaDelLienzo)
        {
            return (int)Math.Round(medidaDelLienzo * Zoom);
        }

        public void Dispose()
        {
            foreach (var f in new[] { Barra, Cuerpo, Tenue, Nombre, Boton, BotonFuerte, Titular, TitularMenor, TitularListo, Listo, Detalle })
                if (f != null) f.Dispose();
        }
    }

    /// <summary>Texto: partir en lineas, medir y pintar con GDI (TextRenderer). Las lineas las parte esta clase (no DrawText) para que
    /// una ruta larga se parta despues de «\», «/» o «-» como en el lienzo, y no en mitad de una palabra; medir y pintar usan las
    /// MISMAS lineas, asi que lo medido es lo pintado.</summary>
    internal static class Texto
    {
        public const TextFormatFlags Linea = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;
        private const TextFormatFlags Medida = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
        private static readonly Dictionary<string, List<string>> _hechas = new Dictionary<string, List<string>>();

        public static int AltoDeLinea(Font f)
        {
            return TextRenderer.MeasureText("Ág", f, new Size(int.MaxValue, int.MaxValue), Medida).Height;
        }

        public static int Ancho(string texto, Font f)
        {
            if (string.IsNullOrEmpty(texto)) return 0;
            return TextRenderer.MeasureText(texto, f, new Size(int.MaxValue, int.MaxValue), Medida).Width;
        }

        /// <summary>Las lineas de <paramref name="texto"/> a ese ancho: respeta sus saltos de linea; parte en los espacios (que no se
        /// pintan al final ni al principio de una linea) y despues de «\», «/» y «-»; solo una palabra mas ancha que la linea se parte
        /// por letras.</summary>
        public static List<string> Lineas(string texto, Font f, int ancho)
        {
            var r = new List<string>();
            if (string.IsNullOrEmpty(texto)) return r;
            ancho = Math.Max(1, ancho);
            string clave = f.Name + "|" + f.Size.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|" + (int)f.Style + "|" + ancho + "|" + texto;
            List<string> hecha;
            if (_hechas.TryGetValue(clave, out hecha)) return hecha;
            foreach (var dura in texto.Replace("\r\n", "\n").Split('\n')) Partir(dura, f, ancho, r);
            if (_hechas.Count > 400) _hechas.Clear();
            _hechas[clave] = r;
            return r;
        }

        private static void Partir(string dura, Font f, int ancho, List<string> r)
        {
            if (dura.TrimEnd().Length == 0 || Ancho(dura.TrimEnd(), f) <= ancho)
            {
                r.Add(dura.TrimEnd());
                return;
            }

            // Trozos que acaban donde se puede partir: tras un espacio (el espacio va con el trozo) o tras «\», «/» o «-».
            var trozos = new List<string>();
            int desde = 0;
            for (int k = 0; k < dura.Length; k++)
            {
                char c = dura[k];
                bool corte = c == ' ' ? (k + 1 >= dura.Length || dura[k + 1] != ' ') : (c == '\\' || c == '/' || c == '-');
                if (corte)
                {
                    trozos.Add(dura.Substring(desde, k + 1 - desde));
                    desde = k + 1;
                }
            }

            if (desde < dura.Length) trozos.Add(dura.Substring(desde));
            string linea = "";
            foreach (var t in trozos)
            {
                string prueba = linea + t;
                if (Ancho(prueba.TrimEnd(), f) <= ancho)
                {
                    linea = prueba;
                    continue;
                }

                if (linea.TrimEnd().Length > 0)
                {
                    r.Add(linea.TrimEnd());
                    linea = "";
                }

                string resto = t;
                while (Ancho(resto.TrimEnd(), f) > ancho)
                {
                    // Una palabra que no cabe ni sola: por letras (lo mas largo que quepa).
                    int bajo = 1, alto = resto.Length;
                    while (bajo < alto)
                    {
                        int medio = (bajo + alto + 1) / 2;
                        if (Ancho(resto.Substring(0, medio), f) <= ancho) bajo = medio;
                        else alto = medio - 1;
                    }

                    r.Add(resto.Substring(0, bajo));
                    resto = resto.Substring(bajo);
                }

                linea = resto;
            }

            if (linea.TrimEnd().Length > 0) r.Add(linea.TrimEnd());
        }

        /// <summary>El alto de <paramref name="texto"/> partido a ese ancho. <paramref name="avance"/> = la distancia entre lineas del
        /// lienzo en pixeles ya con el zoom (p. ej. 14 px con interlineado 1,45 = 20); 0 o menos que la de la letra = la de la letra.</summary>
        public static int Alto(string texto, Font f, int ancho, int avance = 0)
        {
            if (string.IsNullOrEmpty(texto)) return 0;
            return Lineas(texto, f, ancho).Count * Math.Max(AltoDeLinea(f), avance);
        }

        /// <summary>El ancho de la linea mas larga de <paramref name="texto"/> partido a ese ancho.</summary>
        public static int AnchoPartido(string texto, Font f, int ancho)
        {
            int m = 0;
            foreach (var l in Lineas(texto, f, ancho)) m = Math.Max(m, Ancho(l, f));
            return m;
        }

        /// <summary>El texto que cabe en <paramref name="lineas"/> lineas de ese ancho: entero, o recortado con «…» al final (lo que
        /// falta esta entero en «Ver detalles» y en el registro).</summary>
        public static string Recortar(string texto, Font f, int ancho, int lineas)
        {
            if (string.IsNullOrEmpty(texto)) return "";
            if (Lineas(texto, f, ancho).Count <= lineas) return texto;
            int bajo = 0, alto = texto.Length;
            while (bajo < alto)
            {
                int medio = (bajo + alto + 1) / 2;
                if (Lineas(texto.Substring(0, medio).TrimEnd() + "…", f, ancho).Count <= lineas) bajo = medio;
                else alto = medio - 1;
            }

            return texto.Substring(0, bajo).TrimEnd() + "…";
        }

        /// <summary>Pinta las lineas de <paramref name="texto"/> desde arriba de <paramref name="r"/> (a la izquierda, centradas o a la
        /// derecha segun <paramref name="alineacion"/>: HorizontalCenter o Right de TextFormatFlags, o nada = izquierda; VerticalCenter
        /// centra el bloque en el alto).</summary>
        public static void Pintar(Graphics g, string texto, Font f, Rectangle r, Color c, TextFormatFlags alineacion, int avance = 0)
        {
            if (string.IsNullOrEmpty(texto)) return;
            int alto = AltoDeLinea(f), paso = Math.Max(alto, avance), y = r.Y + (paso - alto) / 2;   // medio interlineado arriba, como CSS
            var banderas = Medida | (alineacion & (TextFormatFlags.HorizontalCenter | TextFormatFlags.Right));
            var lineas = Lineas(texto, f, r.Width);
            if ((alineacion & TextFormatFlags.VerticalCenter) != 0) y = r.Y + (r.Height - lineas.Count * paso) / 2 + (paso - alto) / 2;
            foreach (var l in lineas)
            {
                if (l.Length > 0) TextRenderer.DrawText(g, l, f, new Rectangle(r.X, y, r.Width, alto), c, banderas);
                y += paso;
            }
        }
    }

    /// <summary>Formas e iconos del lienzo (los SVG de 20x20 y 48x48 de los .dc.html), dibujados a cualquier tamano.</summary>
    internal static class Dibujo
    {
        public static GraphicsPath Redondeado(RectangleF r, float radio)
        {
            var p = new GraphicsPath();
            float d = Math.Min(radio * 2, Math.Min(r.Width, r.Height));
            if (d <= 0.5f)
            {
                p.AddRectangle(r);
                return p;
            }

            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        /// <summary>Una caja redondeada con relleno y borde de 1 px (el borde por dentro del rectangulo).</summary>
        public static void Caja(Graphics g, Rectangle r, float radio, Color relleno, Color borde, float grosor)
        {
            var antes = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float m = grosor / 2f;
            var rf = new RectangleF(r.X + m, r.Y + m, r.Width - grosor, r.Height - grosor);
            using (var camino = Redondeado(rf, radio))
            {
                if (relleno.A > 0)
                    using (var b = new SolidBrush(relleno)) g.FillPath(b, camino);
                if (grosor > 0 && borde.A > 0)
                    using (var lapiz = new Pen(borde, grosor)) g.DrawPath(lapiz, camino);
            }

            g.SmoothingMode = antes;
        }

        private static Pen Lapiz(Color c, float ancho)
        {
            var p = new Pen(c, ancho);
            p.StartCap = LineCap.Round;
            p.EndCap = LineCap.Round;
            p.LineJoin = LineJoin.Round;
            return p;
        }

        /// <summary>Icono de 20x20 del lienzo (paso hecho, en curso, fallo, aviso o sin confirmar) en el cuadrado <paramref name="r"/>.
        /// [29-nov-2026] Y dos que el lienzo no tenia, con su paleta y su trazo: «no se sabe» (y sin confirmar) = aro DISCONTINUO y «?» en
        /// el oro del lienzo (#E8A531: 8,78:1 sobre la tarjeta), distinto del aviso (aro entero y «!») y del hecho (aro apagado y ✓); y
        /// «simulado» (--comprobar) = aro y tres puntos en el tono tenue (#BFB29C: 8,96:1), neutro: ni hecho ni en curso. Con Contraste
        /// alto los dos son WindowText y se distinguen por la forma.</summary>
        public static void IconoDePaso(Graphics g, RectangleF r, EstadoDelPaso estado, Paleta p)
        {
            var antes = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float k = r.Width / 20f;
            var circulo = new RectangleF(r.X + 1.5f * k, r.Y + 1.5f * k, 17f * k, 17f * k);
            switch (estado)
            {
                case EstadoDelPaso.Hecho:
                    using (var a = Lapiz(p.OroApagado, 1.5f * k)) g.DrawEllipse(a, circulo);
                    using (var m = Lapiz(p.Oro, 1.8f * k))
                        g.DrawLines(m, new[] { new PointF(r.X + 6f * k, r.Y + 10.2f * k), new PointF(r.X + 8.6f * k, r.Y + 12.8f * k), new PointF(r.X + 14f * k, r.Y + 7.4f * k) });
                    break;
                case EstadoDelPaso.Fallo:
                    using (var a = Lapiz(p.ErrorFuerte, 1.5f * k)) g.DrawEllipse(a, circulo);
                    using (var m = Lapiz(p.Error, 1.8f * k))
                    {
                        g.DrawLine(m, r.X + 7f * k, r.Y + 7f * k, r.X + 13f * k, r.Y + 13f * k);
                        g.DrawLine(m, r.X + 13f * k, r.Y + 7f * k, r.X + 7f * k, r.Y + 13f * k);
                    }

                    break;
                case EstadoDelPaso.Aviso:
                    using (var a = Lapiz(p.Oro, 1.5f * k)) g.DrawEllipse(a, circulo);
                    using (var m = Lapiz(p.Oro, 1.8f * k))
                    {
                        g.DrawLine(m, r.X + 10f * k, r.Y + 5.8f * k, r.X + 10f * k, r.Y + 11f * k);
                        g.DrawLine(m, r.X + 10f * k, r.Y + 14f * k, r.X + 10f * k, r.Y + 14.1f * k);
                    }

                    break;
                case EstadoDelPaso.NoSeSabe:
                case EstadoDelPaso.SinConfirmar:
                    // [29-nov-2026] No se sabe: aro discontinuo y «?» (gancho, palo y punto), en oro.
                    using (var a = Lapiz(p.Oro, 1.5f * k))
                    {
                        a.DashStyle = DashStyle.Custom;
                        a.DashPattern = new[] { 1.5f, 1.3f };
                        a.DashCap = DashCap.Flat;
                        g.DrawEllipse(a, circulo);
                    }

                    using (var m = Lapiz(p.Oro, 1.8f * k))
                    using (var gancho = new GraphicsPath())
                    {
                        gancho.AddArc(r.X + 7.4f * k, r.Y + 4.9f * k, 5.2f * k, 4.8f * k, 180, 250);
                        gancho.AddLine(r.X + 10.4f * k, r.Y + 9.7f * k, r.X + 10f * k, r.Y + 11.3f * k);
                        g.DrawPath(m, gancho);
                        g.DrawLine(m, r.X + 10f * k, r.Y + 14.2f * k, r.X + 10f * k, r.Y + 14.3f * k);
                    }

                    break;
                case EstadoDelPaso.Simulado:
                    // [29-nov-2026] Simulado (--comprobar): aro y tres puntos en el tono tenue, neutro.
                    using (var a = Lapiz(p.Tenue, 1.5f * k)) g.DrawEllipse(a, circulo);
                    using (var m = Lapiz(p.Tenue, 2f * k))
                        foreach (var x in new[] { 6.4f, 10f, 13.6f })
                            g.DrawLine(m, r.X + x * k, r.Y + 10f * k, r.X + (x + 0.1f) * k, r.Y + 10f * k);
                    break;
                default:   // en curso: el aro apagado con un cuarto en oro
                    using (var a = Lapiz(p.Borde, 1.5f * k)) g.DrawEllipse(a, circulo);
                    using (var m = Lapiz(p.Oro, 1.8f * k)) g.DrawArc(m, circulo, 270, 90);
                    break;
            }

            g.SmoothingMode = antes;
        }

        /// <summary>El icono de fallo de 48x48 del lienzo (aro rojo y aspa).</summary>
        public static void IconoDeFallo(Graphics g, RectangleF r, Paleta p)
        {
            var antes = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float k = r.Width / 48f;
            using (var a = Lapiz(p.ErrorFuerte, 3f * k)) g.DrawEllipse(a, r.X + 3f * k, r.Y + 3f * k, 42f * k, 42f * k);
            using (var m = Lapiz(p.Error, 3.2f * k))
            {
                g.DrawLine(m, r.X + 16.5f * k, r.Y + 16.5f * k, r.X + 31.5f * k, r.Y + 31.5f * k);
                g.DrawLine(m, r.X + 31.5f * k, r.Y + 16.5f * k, r.X + 16.5f * k, r.Y + 31.5f * k);
            }

            g.SmoothingMode = antes;
        }

        /// <summary>La «✕» del boton de cerrar de la barra, dibujada (no es un caracter: sale igual con cualquier letra).</summary>
        public static void Aspa(Graphics g, RectangleF r, Color c, float grosor)
        {
            var antes = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var m = new Pen(c, grosor))
            {
                g.DrawLine(m, r.Left, r.Top, r.Right, r.Bottom);
                g.DrawLine(m, r.Right, r.Top, r.Left, r.Bottom);
            }

            g.SmoothingMode = antes;
        }

        /// <summary>El anillo de foco: 2 px de oro alrededor de lo enfocado (9,1:1 sobre el fondo).</summary>
        public static void AnilloDeFoco(Graphics g, Rectangle r, float radio, Color c, float grosor)
        {
            Caja(g, r, radio, Color.Empty, c, grosor);
        }
    }

    /// <summary>El logo: el MISMO recursos\logo.ico que lleva el .exe (compilar-lanzador.ps1 lo mete tambien como recurso
    /// «DDCoop.Lanzador.logo.ico»). Sus marcos son PNG de 256, 48, 32 y 16 px; para cada tamano se usa el menor marco que llega
    /// y se reduce con bicubica. Sin el recurso (p. ej. compilado sin logo), el icono del .exe; sin nada, no se dibuja.</summary>
    internal static class Marca
    {
        public const string Recurso = "DDCoop.Lanzador.logo.ico";
        private static SortedDictionary<int, Bitmap> _marcos;
        private static readonly Dictionary<int, Bitmap> _hechas = new Dictionary<int, Bitmap>();
        private static byte[] _ico;

        private static void Cargar()
        {
            if (_marcos != null) return;
            _marcos = new SortedDictionary<int, Bitmap>();
            try
            {
                using (var s = typeof(Marca).Assembly.GetManifestResourceStream(Recurso))
                {
                    if (s != null)
                    {
                        var ms = new MemoryStream();
                        s.CopyTo(ms);
                        _ico = ms.ToArray();
                    }
                }

                if (_ico != null) LeerMarcos(_ico);
                if (_marcos.Count == 0)
                {
                    var icono = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                    if (icono != null) _marcos[icono.Width] = icono.ToBitmap();
                }
            }
            catch (Exception ex)
            {
                if (!(ex is IOException || ex is ArgumentException || ex is ExternalException || ex is UnauthorizedAccessException)) throw;
            }
        }

        private static void LeerMarcos(byte[] d)
        {
            if (d.Length < 6 || BitConverter.ToUInt16(d, 2) != 1) return;
            int n = BitConverter.ToUInt16(d, 4);
            for (int i = 0; i < n && 6 + 16 * (i + 1) <= d.Length; i++)
            {
                int e = 6 + 16 * i;
                int lado = d[e] == 0 ? 256 : d[e];
                int largo = BitConverter.ToInt32(d, e + 8);
                int desde = BitConverter.ToInt32(d, e + 12);
                if (desde < 0 || largo <= 0 || desde + largo > d.Length) continue;
                Bitmap b = null;
                bool png = largo > 8 && d[desde] == 0x89 && d[desde + 1] == 0x50 && d[desde + 2] == 0x4E && d[desde + 3] == 0x47;
                if (png)
                {
                    using (var ms = new MemoryStream(d, desde, largo))
                    using (var img = Image.FromStream(ms))
                        b = new Bitmap(img);
                }
                else
                {
                    // Marco BMP: un .ico de una sola entrada y que lo lea Windows.
                    var uno = new byte[6 + 16 + largo];
                    Array.Copy(d, 0, uno, 0, 6);
                    uno[4] = 1;
                    uno[5] = 0;
                    Array.Copy(d, e, uno, 6, 12);
                    BitConverter.GetBytes(22).CopyTo(uno, 18);
                    Array.Copy(d, desde, uno, 22, largo);
                    using (var ms = new MemoryStream(uno))
                    using (var ic = new Icon(ms))
                        b = ic.ToBitmap();
                }

                if (b != null && !_marcos.ContainsKey(lado)) _marcos[lado] = b;
                else if (b != null) b.Dispose();
            }
        }

        /// <summary>El logo a <paramref name="lado"/> px (cuadrado), o null si no hay logo.</summary>
        public static Bitmap Imagen(int lado)
        {
            Cargar();
            if (lado <= 0 || _marcos.Count == 0) return null;
            Bitmap hecha;
            if (_hechas.TryGetValue(lado, out hecha)) return hecha;
            Bitmap fuente = null;
            foreach (var par in _marcos)
            {
                fuente = par.Value;
                if (par.Key >= lado) break;
            }

            if (fuente.Width == lado && fuente.Height == lado)
            {
                hecha = fuente;
            }
            else
            {
                hecha = new Bitmap(lado, lado, PixelFormat.Format32bppPArgb);
                using (var g = Graphics.FromImage(hecha))
                using (var atributos = new ImageAttributes())
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.CompositingQuality = CompositingQuality.HighQuality;
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    atributos.SetWrapMode(WrapMode.TileFlipXY);
                    g.DrawImage(fuente, new Rectangle(0, 0, lado, lado), 0, 0, fuente.Width, fuente.Height, GraphicsUnit.Pixel, atributos);
                }
            }

            _hechas[lado] = hecha;
            return hecha;
        }

        /// <summary>El icono de la ventana (barra de tareas, Alt+Tab): el .ico entero con todos sus tamanos; null si no hay.</summary>
        public static Icon Icono()
        {
            Cargar();
            try
            {
                if (_ico != null)
                    using (var ms = new MemoryStream(_ico))
                        return new Icon(ms);
                return Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch (Exception ex)
            {
                if (!(ex is IOException || ex is ArgumentException || ex is ExternalException)) throw;
                return null;
            }
        }
    }
}
