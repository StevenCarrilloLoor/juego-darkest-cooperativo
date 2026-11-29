// Lanzador de un clic: las piezas de la ventana dibujadas como el lienzo (C# 5, WinForms/GDI+). [28-nov-2026]
// Contrato con las pruebas (herramientas\lanzador\Probador, CompararVentana, que lee la ventana desde fuera con WM_GETTEXT):
//   - el titular y la indicacion son Label (clase STATIC) con su texto ENTERO en Text, como antes: la prueba busca un hijo visible
//     con ese texto y, si no hay indicacion, que no se vea ningun STATIC con otro texto;
//   - los botones son Button (clase BUTTON) con su texto en Text; la «✕» de la barra no lleva texto (su nombre accesible es «Cerrar»);
//   - lo que la ventana SACA de la lista de pasos (la tarjeta, «Paso N de 5», el texto del estado Listo, el aviso de «no la cierres»)
//     son controles propios (no STATIC): solo ensenan lineas que ya estan en el registro, o el numero de paso. [29-nov-2026] Cada uno
//     lleva en su Text (WM_GETTEXT) lo que ensena, ENTERO aunque en pantalla vaya recortado con «…»: la tarjeta, cada paso «N. Nombre»
//     y su ultima linea separados por CRLF. Las pruebas comparan todo lo visible con el registro (herramientas\lanzador\Probador\LoQueSeVe.cs).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace DDCoop.Lanzador
{
    /// <summary>Lo comun de las piezas: paleta, letras y pintado propio con doble bufer.</summary>
    internal interface IPieza
    {
        void Aplicar(Paleta p, Letras l);
    }

    /// <summary>El titular (Palatino, oro o rojo). Label: su Text es el titular tal cual.</summary>
    internal sealed class Titular : Label, IPieza
    {
        private Paleta _p;
        public Font Fuente;
        public Color Tinta;
        public bool Centrado;

        public Titular()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            AutoSize = false;
            UseMnemonic = false;
        }

        public void Aplicar(Paleta p, Letras l)
        {
            _p = p;
            BackColor = p.Fondo;
            if (Fuente == null) Fuente = l.Titular;
            Invalidate();
        }

        public int Medir(int ancho)
        {
            return Texto.Alto(Text, Fuente, ancho);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(_p == null ? BackColor : _p.Fondo);
            Texto.Pintar(e.Graphics, Text, Fuente, ClientRectangle, Tinta, Centrado ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Left);
        }
    }

    /// <summary>La indicacion (lo que tiene que hacer la persona). Label: su Text es la indicacion ENTERA tal cual; se pinta por
    /// parrafos con el papel que les da <see cref="VistaDePasos.Papeles"/> (cuerpo, recuadro, nota o caja de error).</summary>
    internal sealed class Indicacion : Label, IPieza
    {
        private Paleta _p;
        private Letras _l;
        public Aspecto Aspecto;
        private int _anchoMedido = -1;
        private string _textoMedido;
        private Aspecto _aspectoMedido;
        private readonly List<string> _parrafos = new List<string>();
        private readonly List<PapelDelParrafo> _papeles = new List<PapelDelParrafo>();
        private readonly List<Rectangle> _cajas = new List<Rectangle>();
        private readonly List<Rectangle> _textos = new List<Rectangle>();
        private int _alto;

        public Indicacion()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            AutoSize = false;
            UseMnemonic = false;
        }

        public void Aplicar(Paleta p, Letras l)
        {
            _p = p;
            _l = l;
            BackColor = p.Fondo;
            _anchoMedido = -1;
            Invalidate();
        }

        private Font FuenteDe(PapelDelParrafo papel)
        {
            return papel == PapelDelParrafo.Nota ? _l.Tenue : _l.Cuerpo;
        }

        /// <summary>El interlineado del lienzo: 14 px x 1,45 en el cuerpo y la caja de error, x 1,4 en el recuadro y 13 px x 1,4 en la nota.</summary>
        private int AvanceDe(PapelDelParrafo papel)
        {
            if (papel == PapelDelParrafo.Nota) return _l.Px(13 * 1.4f);
            return papel == PapelDelParrafo.Recuadro ? _l.Px(14 * 1.4f) : _l.Px(14 * 1.45f);
        }

        /// <summary>Alto que necesita a ese ancho (y deja apuntado donde va cada parrafo).</summary>
        public int Medir(int ancho)
        {
            if (_l == null) return 0;
            if (ancho == _anchoMedido && Text == _textoMedido && Aspecto == _aspectoMedido) return _alto;
            _parrafos.Clear();
            _parrafos.AddRange(VistaDePasos.Parrafos(Text));
            _papeles.Clear();
            _papeles.AddRange(VistaDePasos.Papeles(Aspecto, _parrafos.Count));
            _cajas.Clear();
            _textos.Clear();
            int y = 0;
            int hueco = _l.Px(14);
            int rellenoV = _l.Px(12), rellenoH = Aspecto == Aspecto.Aviso ? _l.Px(16) : _l.Px(14);
            for (int k = 0; k < _parrafos.Count; k++)
            {
                if (k > 0) y += hueco;
                var papel = _papeles[k];
                bool enCaja = papel == PapelDelParrafo.Recuadro || papel == PapelDelParrafo.Error;
                int dentro = enCaja ? ancho - 2 * rellenoH : ancho;
                int h = Texto.Alto(_parrafos[k], FuenteDe(papel), dentro, AvanceDe(papel));
                if (enCaja)
                {
                    _cajas.Add(new Rectangle(0, y, ancho, h + 2 * rellenoV));
                    _textos.Add(new Rectangle(rellenoH, y + rellenoV, dentro, h + 1));
                    y += h + 2 * rellenoV;
                }
                else
                {
                    _cajas.Add(Rectangle.Empty);
                    _textos.Add(new Rectangle(0, y, ancho, h + 1));
                    y += h;
                }
            }

            _anchoMedido = ancho;
            _textoMedido = Text;
            _aspectoMedido = Aspecto;
            _alto = y;
            return y;
        }

        protected override void OnTextChanged(EventArgs e)
        {
            _anchoMedido = -1;
            base.OnTextChanged(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(_p == null ? BackColor : _p.Fondo);
            if (_l == null) return;
            Medir(ClientSize.Width);
            for (int k = 0; k < _parrafos.Count; k++)
            {
                var papel = _papeles[k];
                Color color = _p.Cuerpo;
                if (papel == PapelDelParrafo.Error)
                {
                    Dibujo.Caja(g, _cajas[k], _l.Px(8), _p.ErrorFondo, _p.ErrorBorde, Math.Max(1f, _l.Zoom));
                    color = _p.ErrorTexto;
                }
                else if (papel == PapelDelParrafo.Recuadro)
                {
                    Dibujo.Caja(g, _cajas[k], _l.Px(8), _p.Panel, _p.Borde, Math.Max(1f, _l.Zoom));
                    color = _p.Texto;
                }
                else if (papel == PapelDelParrafo.Nota)
                {
                    color = _p.Tenue;
                }

                Texto.Pintar(g, _parrafos[k], FuenteDe(papel), _textos[k], color, TextFormatFlags.Left, AvanceDe(papel));
            }
        }
    }

    /// <summary>Un texto que la ventana saca de la lista de pasos (no es STATIC): «Paso 4 de 5», la linea del estado Listo,
    /// el resumen del Listo (con su marca delante: ✓ si los 5 estan comprobados, «no se sabe» si no; 29-nov-2026) o, en un recuadro, el
    /// aviso de «no la cierres» (ConCaja).</summary>
    internal sealed class TextoSuelto : Control, IPieza
    {
        private Paleta _p;
        public Font Fuente;
        public Func<Paleta, Color> ColorDe;
        public HorizontalAlignment Alineacion = HorizontalAlignment.Left;
        public bool ConMarca;
        public EstadoDelPaso EstadoDeLaMarca { get; set; }   // [29-nov-2026] el icono delante (ConMarca): ✓ (Hecho, el de siempre) o «no se sabe» (VistaDePasos.MarcaDelResumen)
        public bool ConCaja;         // [29-nov-2026] en un recuadro (fondo de tarjeta, borde oro apagado) a todo lo ancho, con relleno
        public float Interlineado;   // multiplica el tamano de la letra (1,45 = el del lienzo); 0 = el de la letra
        private Letras _l;

        /// <summary>[29-nov-2026] Donde se pinto el icono delante (ConMarca); vacio si no lleva. Solo lo leen las pruebas.</summary>
        internal Rectangle IconoPintado { get; private set; }

        private int RellenoH() { return ConCaja && _l != null ? _l.Px(16) : 0; }
        private int RellenoV() { return ConCaja && _l != null ? _l.Px(12) : 0; }

        public TextoSuelto()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            AccessibleRole = AccessibleRole.StaticText;
        }

        public void Aplicar(Paleta p, Letras l)
        {
            _p = p;
            _l = l;
            BackColor = p.Fondo;
            Invalidate();
        }

        private int Avance()
        {
            return Interlineado > 0 && Fuente != null ? (int)Math.Round(Fuente.Size * Interlineado) : 0;
        }

        private int AnchoDeLaMarca()
        {
            return ConMarca && _l != null ? _l.Px(20) + _l.Px(10) : 0;
        }

        public Size Medir(int ancho)
        {
            if (ConCaja)
            {
                int rh = RellenoH(), rv = RellenoV();
                return new Size(ancho, Texto.Alto(Text, Fuente, ancho - 2 * rh, Avance()) + 2 * rv);
            }

            int m = AnchoDeLaMarca();
            int h = Texto.Alto(Text, Fuente, ancho - m, Avance());
            int w = Math.Min(ancho - m, Texto.Ancho(Text, Fuente));
            if (m > 0) h = Math.Max(h, _l.Px(20));
            return new Size(w + m, h);
        }

        protected override void OnTextChanged(EventArgs e)
        {
            AccessibleName = Text;
            Invalidate();
            base.OnTextChanged(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(_p == null ? BackColor : _p.Fondo);
            if (_p == null || Fuente == null) return;
            if (ConCaja)
            {
                Dibujo.Caja(g, new Rectangle(0, 0, ClientSize.Width, ClientSize.Height), _l.Px(8), _p.Panel, _p.OroApagado, Math.Max(1f, _l.Zoom));
                int rh = RellenoH(), rv = RellenoV();
                Texto.Pintar(g, Text, Fuente, new Rectangle(rh, rv, ClientSize.Width - 2 * rh, ClientSize.Height - 2 * rv), ColorDe == null ? _p.Texto : ColorDe(_p), TextFormatFlags.Left, Avance());
                return;
            }

            int m = AnchoDeLaMarca();
            var r = new Rectangle(m, 0, ClientSize.Width - m, ClientSize.Height);
            if (m > 0)
            {
                int lado = _l.Px(20);
                int h = Texto.Alto(Text, Fuente, r.Width, Avance());
                IconoPintado = new Rectangle(0, Math.Max(0, (Math.Max(h, lado) - lado) / 2), lado, lado);
                Dibujo.IconoDePaso(g, IconoPintado, EstadoDeLaMarca, _p);
                r = new Rectangle(m, Math.Max(0, (lado - h) / 2), r.Width, Math.Max(h, lado));
            }

            var al = Alineacion == HorizontalAlignment.Center ? TextFormatFlags.HorizontalCenter : (Alineacion == HorizontalAlignment.Right ? TextFormatFlags.Right : TextFormatFlags.Left);
            Texto.Pintar(g, Text, Fuente, r, ColorDe == null ? _p.Tenue : ColorDe(_p), al, Avance());
        }
    }

    /// <summary>El logo o el icono de fallo, cuadrado.</summary>
    internal sealed class Emblema : Control, IPieza
    {
        private Paleta _p;
        private bool _deFallo;

        public bool DeFallo
        {
            get { return _deFallo; }
            set
            {
                _deFallo = value;
                AccessibleName = value ? "Error" : "Logo del Cooperativo Darkest Dungeon";
                Invalidate();
            }
        }

        public Emblema()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            AccessibleRole = AccessibleRole.Graphic;
            DeFallo = false;
        }

        public void Aplicar(Paleta p, Letras l)
        {
            _p = p;
            BackColor = p.Fondo;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(_p == null ? BackColor : _p.Fondo);
            if (_p == null) return;
            int lado = Math.Min(ClientSize.Width, ClientSize.Height);
            if (DeFallo)
            {
                Dibujo.IconoDeFallo(g, new RectangleF(0, 0, lado, lado), _p);
                return;
            }

            var img = Marca.Imagen(lado);
            if (img != null) g.DrawImage(img, new Rectangle(0, 0, lado, lado), 0, 0, img.Width, img.Height, GraphicsUnit.Pixel);
        }
    }

    /// <summary>La tarjeta con los pasos empezados (icono, nombre, su ultima linea y, en el que esta en curso, la barra de avance SIN
    /// porcentaje: el trabajo no sabe cuanto le falta). El nombre y la ultima linea de cada paso van en UNA linea con «…» si no caben
    /// (como el lienzo; enteros en «Ver detalles» y en el registro): asi la tarjeta no cambia de alto mientras se trabaja. [29-nov-2026]
    /// Salvo la de un paso que «no se sabe» (VistaDePasos.LineasVisibles): esa se parte en las lineas que haga falta y nunca lleva «…».
    /// El icono de cada paso es el de su estado, que dice el TRABAJO (VistaDePasos.Filas con los resultados del registro).</summary>
    internal sealed class TarjetaDePasos : Control, IPieza
    {
        private Paleta _p;
        private Letras _l;
        private List<FilaDePaso> _filas = new List<FilaDePaso>();
        public float Fase = 0.35f;            // donde va el trozo de la barra (0..1); quieta = 0,35
        public bool BarraConRayas;           // sin animaciones de Windows: rayas quietas en vez del trozo que se mueve
        private Rectangle _barra = Rectangle.Empty;

        /// <summary>[29-nov-2026] Lo ultimo que se midio o pinto de cada paso: su estado, donde va su icono y su ultima linea tal como se
        /// pinta (con «…» si se recorto). Solo lo leen las pruebas (herramientas\lanzador\Arnes): no cambia nada.</summary>
        internal readonly List<EstadoDelPaso> EstadosPintados = new List<EstadoDelPaso>();
        internal readonly List<Rectangle> IconosPintados = new List<Rectangle>();
        internal readonly List<string> UltimasPintadas = new List<string>();

        /// <summary>[29-nov-2026] Los pasos que ensena (para las pruebas).</summary>
        internal IList<FilaDePaso> Filas
        {
            get { return _filas.AsReadOnly(); }
        }

        /// <summary>Donde esta la barra de avance (vacio si no hay paso en curso): solo se repinta eso al moverla.</summary>
        public Rectangle Barra
        {
            get { return _barra; }
        }

        public TarjetaDePasos()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            AccessibleRole = AccessibleRole.List;
        }

        public void Aplicar(Paleta p, Letras l)
        {
            _p = p;
            _l = l;
            BackColor = p.Fondo;
            Invalidate();
        }

        public void Poner(List<FilaDePaso> filas)
        {
            _filas = filas ?? new List<FilaDePaso>();
            // [29-nov-2026] Un paso por linea: «Paso N, <estado>: Nombre. Ultima». El estado es el mismo con el que se pinta su icono;
            // lo lee el Narrador y lo comparan las pruebas con los «# resultado» del registro (LoQueSeVe.ProblemaDeLosPasos).
            var s = new System.Text.StringBuilder();
            foreach (var f in _filas)
            {
                if (s.Length > 0) s.Append("\r\n");
                s.Append("Paso ").Append(f.Numero).Append(", ").Append(VistaDePasos.Llano(f.Estado)).Append(": ").Append(f.Nombre).Append(f.Ultima.Length > 0 ? ". " + f.Ultima : "");
            }

            AccessibleName = s.ToString();
            AccessibilityNotifyClients(AccessibleEvents.NameChange, -1);
            // [29-nov-2026] Lo que ensena, ENTERO y como en el registro (WM_GETTEXT): las pruebas lo comparan con las lineas «paso:».
            var t = new System.Text.StringBuilder();
            foreach (var f in _filas)
            {
                if (t.Length > 0) t.Append("\r\n");
                t.Append(f.Numero).Append(". ").Append(f.Nombre);
                if (f.Ultima.Length > 0) t.Append("\r\n").Append(f.Ultima);
            }

            Text = t.ToString();
            Invalidate();
        }

        public bool HayEnCurso
        {
            get
            {
                foreach (var f in _filas)
                    if (f.Estado == EstadoDelPaso.EnCurso) return true;
                return false;
            }
        }

        private int Relleno() { return _l.Px(16); }

        /// <summary>Recorre las filas y dice (o pinta) donde va cada cosa. Devuelve el alto total.</summary>
        private int Recorrer(int ancho, Graphics g)
        {
            if (_l == null || _filas.Count == 0) return 0;
            int rh = Relleno(), rv = _l.Px(14), icono = _l.Px(20), hueco = _l.Px(12), separacion = _l.Px(12);
            int x = rh + icono + hueco;
            int dentro = Math.Max(10, ancho - x - rh);
            int y = rv;
            Rectangle barra = Rectangle.Empty;
            EstadosPintados.Clear();
            IconosPintados.Clear();
            UltimasPintadas.Clear();
            for (int k = 0; k < _filas.Count; k++)
            {
                var f = _filas[k];
                if (k > 0) y += separacion;
                string nombre = Texto.Recortar(f.Nombre, _l.Nombre, dentro, 1);
                string ultima = Texto.Recortar(f.Ultima, _l.Tenue, dentro, VistaDePasos.LineasVisibles(f.Estado));
                int hn = Texto.Alto(nombre, _l.Nombre, dentro);
                int hu = Texto.Alto(ultima, _l.Tenue, dentro);
                int hb = f.Estado == EstadoDelPaso.EnCurso ? _l.Px(6) + Math.Max(4, _l.Px(6)) : 0;
                EstadosPintados.Add(f.Estado);
                IconosPintados.Add(new Rectangle(rh, y + _l.Px(1), icono, icono));
                UltimasPintadas.Add(ultima);
                if (g != null)
                {
                    Dibujo.IconoDePaso(g, new RectangleF(rh, y + _l.Px(1), icono, icono), f.Estado, _p);
                    Texto.Pintar(g, nombre, _l.Nombre, new Rectangle(x, y, dentro, hn + 1), _p.Texto, TextFormatFlags.Left);
                    Texto.Pintar(g, ultima, _l.Tenue, new Rectangle(x, y + hn + _l.Px(1), dentro, hu + 1), _p.Tenue, TextFormatFlags.Left);
                }

                if (hb > 0) barra = new Rectangle(x, y + hn + _l.Px(1) + hu + _l.Px(6), dentro, Math.Max(4, _l.Px(6)));
                y += Math.Max(icono, hn + _l.Px(1) + hu + hb);
            }

            _barra = barra;
            return y + rv;
        }

        public int Medir(int ancho)
        {
            return Recorrer(ancho, null);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(_p == null ? BackColor : _p.Fondo);
            if (_p == null || _filas.Count == 0) return;
            Dibujo.Caja(g, new Rectangle(0, 0, ClientSize.Width, ClientSize.Height), _l.Px(8), _p.Panel, _p.Borde, Math.Max(1f, _l.Zoom));
            Recorrer(ClientSize.Width, g);
            if (!Barra.IsEmpty) PintarBarra(g, Barra);
        }

        private void PintarBarra(Graphics g, Rectangle r)
        {
            float radio = r.Height / 2f;
            // [29-nov-2026] Con Contraste alto la pista y el trozo eran los dos WindowText (una barra llena y quieta, como «terminado»):
            // ahora la pista es el fondo con borde y el trozo el color de resaltado del sistema (Primario). Sin Contraste alto, igual que
            // antes: pista Divisor y trozo OroApagado (= Primario en la paleta del lienzo).
            Color pista = _p.ContrasteAlto ? _p.Panel : _p.Divisor;
            Color trozoColor = _p.ContrasteAlto ? _p.Primario : _p.OroApagado;
            var antes = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var camino = Dibujo.Redondeado(r, radio))
            {
                using (var b = new SolidBrush(pista)) g.FillPath(b, camino);
                var recorte = g.Clip;
                g.SetClip(camino, CombineMode.Intersect);
                if (BarraConRayas)
                {
                    using (var b = new HatchBrush(HatchStyle.WideUpwardDiagonal, trozoColor, pista)) g.FillRectangle(b, r);
                }
                else
                {
                    // Un trozo del 30 % que cruza la pista: «trabajando», sin decir cuanto (no se sabe).
                    float trozo = r.Width * 0.3f;
                    float x = r.X - trozo + (r.Width + trozo) * Fase;
                    using (var b = new SolidBrush(trozoColor)) g.FillRectangle(b, x, r.Y, trozo, r.Height);
                }

                g.Clip = recorte;
                recorte.Dispose();
            }

            g.SmoothingMode = antes;
            if (_p.ContrasteAlto) Dibujo.Caja(g, r, radio, Color.Empty, _p.Borde, Math.Max(1f, _l.Zoom));
        }
    }

    internal enum ClaseDeBoton
    {
        Primario,
        Secundario,
        Enlace,
        CerrarVentana,
    }

    /// <summary>Un boton del lienzo (sigue siendo un Button de Windows: Tab, Intro, Esc, lector de pantalla). El anillo de foco va por
    /// fuera de lo pintado, dentro del control: por eso el control es <see cref="Margen"/> px mas grande por cada lado.</summary>
    internal sealed class BotonLienzo : Button, IPieza
    {
        public ClaseDeBoton Clase;
        private Paleta _p;
        private Letras _l;
        private bool _encima, _pulsado;

        public BotonLienzo(ClaseDeBoton clase)
        {
            Clase = clase;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            UseVisualStyleBackColor = false;
            UseMnemonic = false;
            Cursor = Cursors.Hand;
        }

        public void Aplicar(Paleta p, Letras l)
        {
            _p = p;
            _l = l;
            BackColor = Clase == ClaseDeBoton.CerrarVentana ? p.Barra : p.Fondo;
            Invalidate();
        }

        public int Margen
        {
            get { return Clase == ClaseDeBoton.CerrarVentana || _l == null ? 0 : Math.Max(2, _l.Px(3)); }
        }

        private Font Fuente
        {
            get { return Clase == ClaseDeBoton.Primario ? _l.BotonFuerte : _l.Boton; }
        }

        /// <summary>El tamano del control (con su margen) para su texto; <paramref name="anchoMaximo"/> limita y entonces parte el texto.</summary>
        public Size Medir(int anchoMaximo)
        {
            if (_l == null) return Size.Empty;
            if (Clase == ClaseDeBoton.CerrarVentana) return new Size(_l.Px(46), _l.Px(32));
            int relleno = Clase == ClaseDeBoton.Enlace ? _l.Px(4) : _l.Px(18);
            int m = Margen;
            int w = Texto.Ancho(Text, Fuente) + 2 * relleno + 2 * m + 1;
            int h = Math.Max(_l.Px(44), Texto.AltoDeLinea(Fuente) + _l.Px(12)) + 2 * m;
            if (anchoMaximo > 0 && w > anchoMaximo)
            {
                w = anchoMaximo;
                h = Math.Max(h, Texto.Alto(Text, Fuente, w - 2 * relleno - 2 * m) + _l.Px(12) + 2 * m);
            }

            return new Size(w, h);
        }

        protected override void OnMouseEnter(EventArgs e) { _encima = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _encima = false; _pulsado = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _pulsado = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _pulsado = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        /// <summary>El anillo de foco sale cuando el boton tiene el foco y Windows ensena las marcas de foco (en cuanto se usa el teclado,
        /// como :focus-visible). <see cref="FocoDibujado"/> = un boton que se pinta como enfocado sin quitarle el foco a nadie: solo lo
        /// usa el arnes de capturas (herramientas/lanzador/Arnes); en el lanzador es siempre null.</summary>
        internal static BotonLienzo FocoDibujado { get; set; }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Clase == ClaseDeBoton.CerrarVentana ? (_p == null ? BackColor : _p.Barra) : (_p == null ? BackColor : _p.Fondo));
            if (_p == null || _l == null) return;
            int m = Margen;
            var r = new Rectangle(m, m, ClientSize.Width - 2 * m, ClientSize.Height - 2 * m);
            bool foco = (Focused && ShowFocusCues) || ReferenceEquals(FocoDibujado, this);
            float grosor = Math.Max(1f, _l.Zoom);
            switch (Clase)
            {
                case ClaseDeBoton.CerrarVentana:
                    if (_pulsado) using (var b = new SolidBrush(_p.Borde)) g.FillRectangle(b, r);
                    else if (_encima) using (var b = new SolidBrush(_p.Divisor)) g.FillRectangle(b, r);
                    float lado = _l.Px(10);
                    var aspa = new RectangleF(r.X + (r.Width - lado) / 2f, r.Y + (r.Height - lado) / 2f, lado, lado);
                    Dibujo.Aspa(g, aspa, _encima || foco ? _p.Texto : _p.Tenue, grosor);
                    if (foco) Dibujo.AnilloDeFoco(g, Rectangle.Inflate(r, -_l.Px(3), -_l.Px(3)), _l.Px(4), _p.Oro, Math.Max(2f, 2f * _l.Zoom));
                    return;
                case ClaseDeBoton.Primario:
                    Dibujo.Caja(g, r, _l.Px(6), _pulsado ? _p.PrimarioPulsado : (_encima ? _p.PrimarioEncima : _p.Primario), Color.Empty, 0);
                    break;
                case ClaseDeBoton.Secundario:
                    Dibujo.Caja(g, r, _l.Px(6), _pulsado ? _p.SecundarioPulsado : (_encima ? _p.SecundarioEncima : _p.Fondo), _p.BordeDeBoton, grosor);
                    break;
            }

            Color color = Clase == ClaseDeBoton.Primario ? _p.TextoPrimario : (Clase == ClaseDeBoton.Enlace ? _p.Enlace : _p.Texto);
            int relleno = Clase == ClaseDeBoton.Enlace ? _l.Px(4) : _l.Px(18);
            var rt = new Rectangle(r.X + relleno, r.Y, r.Width - 2 * relleno, r.Height);
            var banderas = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter;
            if (Clase == ClaseDeBoton.Enlace)
            {
                using (var subrayada = new Font(Fuente, Fuente.Style | FontStyle.Underline))
                    Texto.Pintar(g, Text, subrayada, rt, _encima ? _p.Texto : color, banderas);
            }
            else
            {
                Texto.Pintar(g, Text, Fuente, rt, color, banderas);
            }

            if (foco) Dibujo.AnilloDeFoco(g, new Rectangle(0, 0, ClientSize.Width, ClientSize.Height), _l.Px(8), _p.Oro, Math.Max(2f, 2f * _l.Zoom));
        }
    }

    /// <summary>La barra de titulo propia (32 px del lienzo): logo de 16, el nombre de la ventana y la «✕». Arrastrandola se mueve la
    /// ventana: le dice a Windows que esa zona es la barra de titulo (WM_NCHITTEST). El menu de la ventana (Alt+Espacio) lo da
    /// WS_SYSMENU. [29-nov-2026] Aero Snap (arrastrar al borde para acoplarla) NO se ha probado y sin WS_THICKFRAME no es de esperar.</summary>
    internal sealed class BarraDeTitulo : Control, IPieza
    {
        private Paleta _p;
        private Letras _l;
        public readonly BotonLienzo Cerrar;

        public BarraDeTitulo()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            AccessibleRole = AccessibleRole.TitleBar;
            Cerrar = new BotonLienzo(ClaseDeBoton.CerrarVentana);
            Cerrar.Text = "";
            Cerrar.AccessibleName = "Cerrar";
            Cerrar.AccessibleDescription = "Cierra esta ventana";
            Controls.Add(Cerrar);
        }

        public void Aplicar(Paleta p, Letras l)
        {
            _p = p;
            _l = l;
            BackColor = p.Barra;
            Cerrar.Aplicar(p, l);
            Invalidate();
        }

        public void Maquetar()
        {
            if (_l == null) return;
            var s = Cerrar.Medir(0);
            int linea = Math.Max(1, (int)Math.Round(_l.Zoom));
            Cerrar.Bounds = new Rectangle(ClientSize.Width - s.Width, 0, s.Width, Math.Max(1, ClientSize.Height - linea));   // la linea de abajo sigue a todo lo ancho
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Maquetar();
        }

        protected override void OnTextChanged(EventArgs e)
        {
            AccessibleName = Text;
            Invalidate();
            base.OnTextChanged(e);
        }

        protected override void WndProc(ref Message m)
        {
            const int WM_NCHITTEST = 0x0084, HTTRANSPARENT = -1;
            if (m.Msg == WM_NCHITTEST)
            {
                m.Result = new IntPtr(HTTRANSPARENT);   // que lo conteste la ventana: «esto es la barra de titulo»
                return;
            }

            base.WndProc(ref m);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(_p == null ? BackColor : _p.Barra);
            if (_p == null || _l == null) return;
            int linea = Math.Max(1, (int)Math.Round(_l.Zoom));
            using (var b = new SolidBrush(_p.Divisor)) g.FillRectangle(b, 0, ClientSize.Height - linea, ClientSize.Width, linea);
            int lado = _l.Px(16);
            int x = _l.Px(12);
            var img = Marca.Imagen(lado);
            if (img != null) g.DrawImage(img, new Rectangle(x, (ClientSize.Height - lado) / 2, lado, lado), 0, 0, img.Width, img.Height, GraphicsUnit.Pixel);
            x += lado + _l.Px(8);
            var r = new Rectangle(x, 0, Math.Max(0, Cerrar.Left - x - _l.Px(8)), ClientSize.Height);
            TextRenderer.DrawText(g, Text, _l.Barra, r, _p.Tenue, Texto.Linea | TextFormatFlags.VerticalCenter);
        }
    }

    /// <summary>La vista de detalles: el TextBox con la lista de pasos ENTERA (clase EDIT; la prueba compara su texto con las lineas
    /// «paso:» del registro, letra a letra), dentro de un marco redondeado.</summary>
    internal sealed class MarcoDelDetalle : Control, IPieza
    {
        private Paleta _p;
        private Letras _l;
        public readonly TextBox Lista;

        public MarcoDelDetalle()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            Lista = new TextBox();
            Lista.Multiline = true;
            Lista.ReadOnly = true;
            Lista.WordWrap = true;
            Lista.ScrollBars = ScrollBars.Vertical;
            Lista.BorderStyle = BorderStyle.None;
            Lista.MaxLength = 0;   // sin tope (por defecto WinForms corta en 32767)
            Lista.AccessibleName = "Detalles: todo lo que ha dicho el lanzador";
            Controls.Add(Lista);
        }

        public void Aplicar(Paleta p, Letras l)
        {
            _p = p;
            _l = l;
            BackColor = p.Fondo;
            Lista.BackColor = p.Barra;      // de solo lectura, pero con su color (si no, Windows la pinta de gris)
            Lista.ForeColor = p.Detalle;
            Lista.Font = l.Detalle;
            Maquetar();
            Invalidate();
        }

        public void Maquetar()
        {
            if (_l == null) return;
            int rv = _l.Px(12), rh = _l.Px(14), b = Math.Max(1, (int)Math.Round(_l.Zoom));
            // La barra de desplazamiento, pegada al borde derecho del marco (el texto sigue con su relleno a la izquierda).
            Lista.Bounds = new Rectangle(rh, rv, Math.Max(1, ClientSize.Width - rh - Math.Max(b, _l.Px(4))), Math.Max(1, ClientSize.Height - 2 * rv));
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Maquetar();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(_p == null ? BackColor : _p.Fondo);
            if (_p == null || _l == null) return;
            Dibujo.Caja(g, new Rectangle(0, 0, ClientSize.Width, ClientSize.Height), _l.Px(8), _p.Barra, _p.Borde, Math.Max(1f, _l.Zoom));
        }
    }

    /// <summary>El cuerpo de la ventana. Si no cabe ni creciendo la ventana (letra muy grande), se desplaza: con la rueda y, para quien
    /// usa el teclado, siendo una parada de Tab mas (solo entonces) que se mueve con las flechas, Re Pag / Av Pag, Inicio y Fin.</summary>
    internal sealed class CuerpoDesplazable : Panel
    {
        public Color Anillo = Color.Empty;
        public float Grosor = 2f;

        public CuerpoDesplazable()
        {
            SetStyle(ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
            TabStop = false;
            AccessibleRole = AccessibleRole.Pane;
            AccessibleName = "Contenido de la ventana";
        }

        protected override bool IsInputKey(Keys keyData)
        {
            switch (keyData & Keys.KeyCode)
            {
                case Keys.Up:
                case Keys.Down:
                case Keys.PageUp:
                case Keys.PageDown:
                case Keys.Home:
                case Keys.End:
                    return AutoScroll || base.IsInputKey(keyData);
            }

            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (AutoScroll)
            {
                int y = -AutoScrollPosition.Y, linea = Math.Max(16, ClientSize.Height / 10), pagina = Math.Max(linea, ClientSize.Height * 9 / 10);
                bool movido = true;
                switch (e.KeyCode)
                {
                    case Keys.Up: y -= linea; break;
                    case Keys.Down: y += linea; break;
                    case Keys.PageUp: y -= pagina; break;
                    case Keys.PageDown: y += pagina; break;
                    case Keys.Home: y = 0; break;
                    case Keys.End: y = int.MaxValue / 2; break;
                    default: movido = false; break;
                }

                if (movido)
                {
                    AutoScrollPosition = new Point(0, Math.Max(0, y));
                    Invalidate();
                    e.Handled = true;
                }
            }

            base.OnKeyDown(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (AutoScroll && TabStop) Focus();
            base.OnMouseDown(e);
        }

        protected override void OnScroll(ScrollEventArgs se)
        {
            base.OnScroll(se);
            Invalidate();
        }

        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (Focused && ShowFocusCues && Anillo.A > 0)
                using (var lapiz = new Pen(Anillo, Grosor))
                    e.Graphics.DrawRectangle(lapiz, Grosor / 2f, Grosor / 2f, ClientSize.Width - Grosor, ClientSize.Height - Grosor);
        }
    }
}
