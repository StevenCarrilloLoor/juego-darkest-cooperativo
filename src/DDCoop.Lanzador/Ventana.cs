// Lanzador de un clic: la ventana que dice en cada momento que hace (C# 5, WinForms de .NET Framework 4.8).
// Todo lo que ensena lo apunta tambien, tal cual, en su registro (lanzador.log): las pruebas comparan las dos cosas.
// [28-nov-2026] Con el aspecto del lienzo aprobado por el dueno («Dale con todo»): ventana oscura sin el marco de Windows, barra de
// titulo propia (se arrastra, Alt+Espacio, Alt+F4 y la «✕»), el logo del .exe, titulares en Palatino, la tarjeta con los pasos y una
// vista de detalles con la lista entera. Que ensena en cada estado: docs\LANZADOR-LIENZO.md. Piezas: Controles.cs; colores, letras y
// logo: Lienzo.cs; lo que se saca de la lista de pasos: VistaDePasos.cs.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DDCoop.Lanzador
{
    /// <summary>Lo que el trabajo le pide a la ventana. Cada llamada sale en la ventana Y en el registro.</summary>
    internal interface IPantalla
    {
        /// <summary>La frase grande de arriba: el estado de ahora.</summary>
        void Titular(string texto, Tono tono);

        /// <summary>Una linea mas en la lista de pasos.</summary>
        void Decir(string linea);

        /// <summary>Lo que tiene que hacer la persona (debajo del titular); "" lo quita.</summary>
        void Indicar(string texto);

        /// <summary>Un boton que abre <paramref name="destino"/> (una pagina, Steam o Configuracion) solo si la persona lo pulsa.</summary>
        void Boton(string texto, string destino);

        /// <summary>Solo al registro (lineas «# …» para las pruebas; no salen en la ventana).</summary>
        void Anotar(string texto);

        /// <summary>[29-nov-2026] Como acabo el paso <paramref name="paso"/> (1 a 5), segun el trabajo: comprobado, no se sabe, simulado
        /// (--comprobar), falta algo de la persona o fallo. Va al registro como «# resultado paso=N &lt;clave&gt;» y la ventana pinta con eso
        /// el icono del paso (no lo deduce del orden). Se dice antes del titular final.</summary>
        void Resultado(int paso, ResultadoDelPaso resultado);

        /// <summary>Se acabo: el codigo de salida, el motivo (para el registro) y si la ventana se cierra sola.</summary>
        void Terminar(int codigo, string motivo, bool cerrarSola);

        /// <summary>[20-oct-2026] Mientras copia, descomprime, hereda los datos o instala: la persona no puede cerrar la ventana (lo
        /// que quedara a medias se repetiria, pero no hace falta arriesgarlo). Se dice en la lista si lo intenta.</summary>
        void Ocupado(bool ocupado);
    }

    internal sealed class Ventana : Form, IPantalla
    {
        private const string Nombre = "Cooperativo de Darkest Dungeon";

        private readonly Opciones _op;
        private readonly Registro _registro;
        private readonly string _junto;
        private readonly string _carpeta;
        private readonly bool _yaAbierto;

        private Paleta _paleta;
        private Letras _letras;
        private readonly float _zoom;
        private int _altoBase;

        private readonly BarraDeTitulo _barra;
        private readonly CuerpoDesplazable _cuerpo;
        private readonly Emblema _emblema;
        private readonly Titular _titular;
        private readonly Indicacion _indicacion;
        private readonly TarjetaDePasos _tarjeta;
        private readonly MarcoDelDetalle _detalle;
        private readonly TextoSuelto _textoListo;
        private readonly TextoSuelto _resumenListo;
        private readonly TextoSuelto[] _porQueListo = new TextoSuelto[Trabajo.Pasos - 1];   // [ronda 4] cual no se pudo comprobar y por que (Listo)
        private readonly TextoSuelto _progreso;
        private readonly TextoSuelto _avisoDeCierre;
        private readonly BotonLienzo _enlace;
        private readonly BotonLienzo _accion;
        private readonly BotonLienzo _cerrar;
        private readonly List<string> _lineas = new List<string>();
        private readonly Dictionary<int, ResultadoDelPaso> _resultados = new Dictionary<int, ResultadoDelPaso>();   // [29-nov-2026] lo que dijo el trabajo de cada paso

        private Tono _tono = Tono.Normal;
        private Aspecto _aspecto = Aspecto.Trabajando;
        private bool _terminado, _cerrarSola, _verDetalles, _maquetando;
        private string _destinoDelBoton;
        private System.Windows.Forms.Timer _cierre;
        private readonly System.Windows.Forms.Timer _reloj;
        private volatile bool _ocupado;
        private bool _avisadoDeQueNoSeCierra;
        private bool _avisoALaVista;   // [29-nov-2026] se intento cerrar mientras instala: el aviso se ve hasta que acaba (Ocupado(false))

        /// <summary>Lo que dice la ventana (no el trabajo) si se intenta cerrar mientras instala; va a la lista y al registro como una
        /// linea «paso:» mas (las pruebas la buscan tal cual) y, ademas, se ve entera en su recuadro hasta que se pueda cerrar.</summary>
        private const string AvisoDeNoCerrar = "   (Espera, no la cierres todavía: estoy instalando el cooperativo y quedaría a medias. Esta ventana se podrá cerrar en cuanto acabe.)";

        /// <summary>El codigo con el que sale el programa: 1 hasta que el trabajo diga otra cosa.</summary>
        public int CodigoDeSalida = 1;

        // ---- Para el arnes de capturas (herramientas\lanzador\Arnes; docs\LANZADOR-LIENZO.md). No se pueden tocar desde la linea de
        // ordenes y lo unico que hacen es NO arrancar el trabajo y pintar a otro zoom: ni copian, ni instalan, ni abren nada. ----

        /// <summary>false = la ventana no arranca el trabajo al ensenarse (el arnes le dicta los pasos).</summary>
        internal bool ArrancarTrabajo = true;

        /// <summary>&gt; 0 = este zoom en vez del de Windows (escala x «Hacer el texto mas grande»).</summary>
        internal static float ZoomForzado { get; set; }

        public Ventana(Opciones op, Registro registro, string junto, string carpeta, bool yaAbierto)
        {
            _op = op;
            _registro = registro;
            _junto = junto;
            _carpeta = carpeta;
            _yaAbierto = yaAbierto;
            _zoom = ZoomForzado > 0 ? ZoomForzado : EscalaDeWindows() * TextoDeWindows();
            _paleta = Paleta.Actual();
            _letras = new Letras(_zoom);

            SuspendLayout();
            AutoScaleMode = AutoScaleMode.None;   // las medidas ya llevan el zoom (Letras.Px)
            FormBorderStyle = FormBorderStyle.None;
            MaximizeBox = false;
            Text = Nombre;
            Font = _letras.Cuerpo;
            DoubleBuffered = true;
            SetStyle(ControlStyles.ResizeRedraw, true);
            var icono = Marca.Icono();
            if (icono != null) Icon = icono;

            if (op.FueraDePantalla)
            {
                StartPosition = FormStartPosition.Manual;
                Location = new Point(-32000, -32000);
                ShowInTaskbar = false;
            }
            else
            {
                StartPosition = FormStartPosition.CenterScreen;
            }

            _barra = new BarraDeTitulo();
            _barra.Text = Nombre;
            _barra.TabIndex = 4;
            _barra.Cerrar.Click += delegate { Close(); };

            _cuerpo = new CuerpoDesplazable();
            _cuerpo.TabIndex = 0;
            _emblema = new Emblema();
            _titular = new Titular();
            _titular.Text = "Comprobando que está todo listo…";
            _indicacion = new Indicacion();
            _indicacion.Visible = false;
            _tarjeta = new TarjetaDePasos();
            _tarjeta.Visible = false;
            _detalle = new MarcoDelDetalle();
            _detalle.Visible = false;
            _textoListo = new TextoSuelto();
            _textoListo.Alineacion = HorizontalAlignment.Center;
            _textoListo.ColorDe = delegate(Paleta p) { return p.Cuerpo; };
            _textoListo.Interlineado = 1.45f;
            _textoListo.Visible = false;
            _resumenListo = new TextoSuelto();
            _resumenListo.ConMarca = true;
            _resumenListo.Visible = false;
            // [29-nov-2026, ronda 4] Debajo del resumen del Listo, la ultima linea (entera, del registro) de cada paso que no se pudo comprobar.
            for (int k = 0; k < _porQueListo.Length; k++)
            {
                var t = new TextoSuelto();
                t.Alineacion = HorizontalAlignment.Center;
                t.Interlineado = 1.4f;
                t.Visible = false;
                _porQueListo[k] = t;
            }

            _avisoDeCierre = new TextoSuelto();
            _avisoDeCierre.ConCaja = true;
            _avisoDeCierre.ColorDe = delegate(Paleta p) { return p.Texto; };
            _avisoDeCierre.Interlineado = 1.45f;
            _avisoDeCierre.Visible = false;
            _cuerpo.Controls.AddRange(new Control[] { _emblema, _titular, _indicacion, _avisoDeCierre, _tarjeta, _detalle, _textoListo, _resumenListo });
            _cuerpo.Controls.AddRange(_porQueListo);

            _enlace = new BotonLienzo(ClaseDeBoton.Enlace);
            _enlace.Text = "Ver detalles";
            _enlace.TabIndex = 1;
            _enlace.Click += delegate { CambiarVista(); };
            _progreso = new TextoSuelto();
            _progreso.Alineacion = HorizontalAlignment.Right;
            _progreso.Visible = false;
            _cerrar = new BotonLienzo(ClaseDeBoton.Secundario);
            _cerrar.Text = "Cerrar";
            _cerrar.TabIndex = 2;
            _cerrar.Visible = false;   // mientras trabaja no hay «Cerrar» (como el lienzo); la «✕» y Alt+F4 si (salvo mientras instala)
            _cerrar.Click += delegate { Close(); };
            _accion = new BotonLienzo(ClaseDeBoton.Primario);
            _accion.TabIndex = 3;
            _accion.Visible = false;
            _accion.Click += delegate { AbrirDestino(); };

            Controls.AddRange(new Control[] { _barra, _cuerpo, _enlace, _progreso, _cerrar, _accion });
            CancelButton = _cerrar;

            _reloj = new System.Windows.Forms.Timer();
            _reloj.Interval = 33;
            _reloj.Tick += delegate
            {
                _tarjeta.Fase = (_tarjeta.Fase + 33f / 1600f) % 1f;
                if (!_tarjeta.Barra.IsEmpty) _tarjeta.Invalidate(_tarjeta.Barra);
            };

            AplicarPaleta(false);
            ClientSize = TamanoInicial();
            _altoBase = ClientSize.Height;
            ResumeLayout(false);
            Actualizar();
            SystemEvents.UserPreferenceChanged += AlCambiarPreferencias;
        }

        // ---- Zoom, tamano y colores -----------------------------------------------------------------------------------------

        /// <summary>La escala de Windows (100 % = 1). El proceso declara que entiende la escala (Programa.cs), asi que es la de verdad.</summary>
        internal static float EscalaDeWindows()
        {
            try
            {
                using (var g = Graphics.FromHwnd(IntPtr.Zero))
                    return Math.Max(1f, g.DpiX / 96f);
            }
            catch (Exception ex)
            {
                if (!(ex is ExternalException || ex is ArgumentException || ex is OutOfMemoryException)) throw;
                return 1f;
            }
        }

        /// <summary>«Hacer el texto mas grande» de Windows (Accesibilidad > Tamano del texto, 100 a 225 %): el valor guardado o, si la
        /// letra de los mensajes de Windows es mayor que la de fabrica (9 pt), esa proporcion. Entre 1 y 2,25.</summary>
        internal static float TextoDeWindows()
        {
            float t = 1f;
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Accessibility"))
                {
                    object v = k == null ? null : k.GetValue("TextScaleFactor");
                    if (v is int) t = (int)v / 100f;
                }
            }
            catch (Exception ex)
            {
                if (!(ex is System.Security.SecurityException || ex is System.IO.IOException || ex is UnauthorizedAccessException)) throw;
            }

            float letra = SystemFonts.MessageBoxFont.SizeInPoints / 9f;
            return Math.Max(1f, Math.Min(2.25f, Math.Max(t, letra)));
        }

        private Rectangle AreaDeTrabajo()
        {
            try
            {
                return _op.FueraDePantalla ? Screen.PrimaryScreen.WorkingArea : Screen.FromRectangle(Bounds).WorkingArea;
            }
            catch (ArgumentException)
            {
                return Screen.PrimaryScreen.WorkingArea;
            }
        }

        /// <summary>640 x 460 del lienzo por el zoom; si no cabe en la pantalla, lo que quepa (y lo que sobre se desplaza).</summary>
        private Size TamanoInicial()
        {
            var a = AreaDeTrabajo();
            return new Size(Math.Min(_letras.Px(640), (int)(a.Width * 0.92)), Math.Min(_letras.Px(460), (int)(a.Height * 0.92)));
        }

        private IEnumerable<IPieza> Piezas()
        {
            var piezas = new List<IPieza> { _barra, _emblema, _titular, _indicacion, _avisoDeCierre, _tarjeta, _detalle, _textoListo, _resumenListo, _enlace, _progreso, _cerrar, _accion };
            piezas.AddRange(_porQueListo);
            return piezas;
        }

        private void AplicarPaleta(bool rehacer)
        {
            if (rehacer) _paleta = Paleta.Actual();
            BackColor = _paleta.Fondo;
            _cuerpo.BackColor = _paleta.Fondo;
            _cuerpo.Anillo = _paleta.Oro;
            _cuerpo.Grosor = Math.Max(2f, 2f * _zoom);
            _textoListo.Fuente = _letras.Listo;
            _resumenListo.Fuente = _letras.Tenue;
            foreach (var t in _porQueListo) t.Fuente = _letras.Tenue;
            _progreso.Fuente = _letras.Tenue;
            _avisoDeCierre.Fuente = _letras.Cuerpo;
            foreach (var p in Piezas()) p.Aplicar(_paleta, _letras);
            _tarjeta.BarraConRayas = !AnimacionesDeWindows();
            if (rehacer)
            {
                Actualizar();
                Invalidate(true);
            }
        }

        private void AlCambiarPreferencias(object s, UserPreferenceChangedEventArgs e)
        {
            // Contraste alto puesto o quitado con la ventana abierta: cambia de colores sin reiniciar.
            if (e.Category != UserPreferenceCategory.Accessibility && e.Category != UserPreferenceCategory.Color && e.Category != UserPreferenceCategory.General) return;
            if (IsDisposed || !IsHandleCreated) return;
            try
            {
                BeginInvoke((MethodInvoker)delegate { if (!IsDisposed) AplicarPaleta(true); });
            }
            catch (InvalidOperationException)
            {
            }
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SystemParametersInfo(uint accion, uint param, ref bool valor, uint ini);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hwnd, string app, string lista);

        /// <summary>«Mostrar animaciones en Windows» (SPI_GETCLIENTAREAANIMATION). Si esta apagado, la barra de avance no se mueve.</summary>
        private static bool AnimacionesDeWindows()
        {
            try
            {
                bool si = true;
                return !SystemParametersInfo(0x1042, 0, ref si, 0) || si;
            }
            catch (Exception ex)
            {
                if (!(ex is DllNotFoundException || ex is EntryPointNotFoundException)) throw;
                return true;
            }
        }

        /// <summary>Barras de desplazamiento oscuras (tema «DarkMode_Explorer» de Windows 10 1809 y posteriores; si no existe, Windows
        /// deja las de siempre). Con Contraste alto, las del sistema.</summary>
        private void BarrasOscuras(Control c)
        {
            if (_paleta.ContrasteAlto || !c.IsHandleCreated) return;
            try
            {
                SetWindowTheme(c.Handle, "DarkMode_Explorer", null);
            }
            catch (Exception ex)
            {
                if (!(ex is DllNotFoundException || ex is EntryPointNotFoundException)) throw;
            }
        }

        // ---- La ventana sin el marco de Windows: se sigue moviendo, cerrando con el teclado y viendo en la barra de tareas ------

        protected override CreateParams CreateParams
        {
            get
            {
                const int WS_SYSMENU = 0x00080000, WS_MINIMIZEBOX = 0x00020000, CS_DROPSHADOW = 0x00020000;
                var cp = base.CreateParams;
                cp.Style |= WS_SYSMENU | WS_MINIMIZEBOX;   // menu de la ventana (Alt+Espacio: Mover, Minimizar, Cerrar) y minimizar desde la barra de tareas
                cp.ClassStyle |= CS_DROPSHADOW;           // una sombra para que se separe del escritorio
                return cp;
            }
        }

        protected override void WndProc(ref Message m)
        {
            const int WM_NCHITTEST = 0x0084, HTCLIENT = 1, HTCAPTION = 2;
            base.WndProc(ref m);
            if (m.Msg == WM_NCHITTEST && m.Result.ToInt64() == HTCLIENT)
            {
                long lp = m.LParam.ToInt64();
                var punto = PointToClient(new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF)));
                if (punto.Y >= 0 && punto.Y < _barra.Bottom && punto.X < _barra.Cerrar.Left + _barra.Left) m.Result = new IntPtr(HTCAPTION);
            }
        }

        /// <summary>Alt+F4 cierra (pasa por OnFormClosing: mientras instala no). Sin el marco de Windows no se deja a la suerte.</summary>
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Alt | Keys.F4))
            {
                Close();
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            // La lista de pasos (EDIT) existe desde el principio aunque no se vea: la prueba la lee desde fuera y AppendText la necesita.
            if (!_detalle.IsHandleCreated) GC.KeepAlive(_detalle.Handle);
            if (!_detalle.Lista.IsHandleCreated) GC.KeepAlive(_detalle.Lista.Handle);
            BarrasOscuras(_detalle.Lista);
            BarrasOscuras(_cuerpo);
        }

        /// <summary>Con --fuera-de-pantalla la ventana sale sin coger el foco (las pruebas no molestan a quien usa el PC).</summary>
        protected override bool ShowWithoutActivation
        {
            get { return _op.FueraDePantalla; }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (!ArrancarTrabajo) return;
            if (_op.Error != null)
            {
                Titular("No entiendo lo que se me pide", Tono.Mal);
                Indicar(_op.Error + "\r\n\r\n" + Opciones.Uso);
                Terminar(2, "uso", false);
                return;
            }

            if (_op.Ayuda)
            {
                Titular("Cómo se usa el lanzador", Tono.Normal);
                Indicar(Opciones.Uso);
                Terminar(0, "ayuda", false);
                return;
            }

            if (_yaAbierto)
            {
                Titular("El lanzador ya está abierto", Tono.Aviso);
                Indicar("Ya hay otra ventana del lanzador del cooperativo trabajando. Usa esa; si no la ves, espera un minuto y vuelve a hacer doble clic en «Cooperativo Darkest Dungeon».");
                Terminar(1, "ya-abierto", false);
                return;
            }

            var trabajo = new Trabajo(_op, this, _junto, _carpeta);
            var hilo = new Thread(trabajo.Hacer);
            hilo.IsBackground = true;
            hilo.Name = "Trabajo del lanzador";
            hilo.Start();
        }

        /// <summary>[29-nov-2026] Defecto medio de la ronda 2 del revisor: si mientras estaba minimizada cambio lo que necesita de alto (el
        /// aviso de «no la cierres», las lineas del paso 5, un fallo largo, o un fallo que la encoge), maquetar DENTRO de la restauracion
        /// (el WM_SIZE de SC_RESTORE) cambiaba ahi el tamano de la ventana y las ventanas hijas de verdad (Win32) se quedaban donde estaban
        /// aunque WinForms guardara los Bounds nuevos: se cortaba la tarjeta o la explicacion, o los botones quedaban fuera, y no se arreglaba
        /// solo (MEDIDO con GetWindowRect en el arnes, seccion 7). Ahora la restauracion no maqueta: lo hace un mensaje aparte en cuanto
        /// acaba, como cualquier otro cambio.</summary>
        private bool _minimizada, _maquetarAlVolver;

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (WindowState == FormWindowState.Minimized || (IsHandleCreated && (ClientSize.Width <= 0 || ClientSize.Height <= 0)))
            {
                _minimizada = true;
                return;
            }

            if (_minimizada)
            {
                _minimizada = false;
                if (!_maquetarAlVolver && IsHandleCreated)
                {
                    _maquetarAlVolver = true;
                    BeginInvoke((MethodInvoker)delegate
                    {
                        _maquetarAlVolver = false;
                        if (!IsDisposed) Maquetar();
                    });
                }

                return;
            }

            if (_maquetarAlVolver) return;   // aun dentro de la restauracion: lo hace el mensaje aplazado
            Maquetar();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(_paleta.Fondo);
            int b = Grosor();
            using (var br = new SolidBrush(_paleta.Borde))
            {
                g.FillRectangle(br, 0, 0, ClientSize.Width, b);
                g.FillRectangle(br, 0, ClientSize.Height - b, ClientSize.Width, b);
                g.FillRectangle(br, 0, 0, b, ClientSize.Height);
                g.FillRectangle(br, ClientSize.Width - b, 0, b, ClientSize.Height);
            }
        }

        private int Grosor()
        {
            return Math.Max(1, (int)Math.Round(_zoom));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                SystemEvents.UserPreferenceChanged -= AlCambiarPreferencias;
                _reloj.Dispose();
                if (_cierre != null) _cierre.Dispose();
            }

            base.Dispose(disposing);
            if (disposing && _letras != null) _letras.Dispose();
        }

        // ---- Que se ve en cada estado ---------------------------------------------------------------------------------------

        /// <summary>[29-nov-2026, ronda 4] Cuanto estaba desplazado el cuerpo al abrir «Ver detalles»: al cerrarlos con el enlace vuelve ahi;
        /// si los cierra la indicacion o el final, Indicar y Terminar lo ponen a 0 (el titular a la vista). Leve 1 de la ronda 3 del revisor: a zoom 4,5 en OneDrive, abrirlos desplazaba el
        /// cuerpo 461 px para poner el marco a la vista y, al cerrarlos, se quedaba asi (el titular fuera de la vista y el recuadro cortado).</summary>
        private int _desplazadoAntesDeLosDetalles;
        private bool _detallesPuestos;   // lo que dejo puesto el ultimo Actualizar (los detalles a la vista o no)

        private void CambiarVista()
        {
            if (!_verDetalles) _desplazadoAntesDeLosDetalles = _cuerpo.AutoScroll ? -_cuerpo.AutoScrollPosition.Y : 0;
            _verDetalles = !_verDetalles;
            Actualizar();
            if (_verDetalles) AlFinalDeLaLista();
            if (_verDetalles && _cuerpo.AutoScroll) _cuerpo.ScrollControlIntoView(_detalle);   // [29-nov-2026] el marco entero a la vista
        }

        /// <summary>Vuelve a decidir que se ve (aspecto, tarjeta, textos derivados, botones) a partir de lo dicho, y lo coloca.</summary>
        private void Actualizar()
        {
            var filas = VistaDePasos.Filas(_lineas, _resultados, _terminado, _tono);
            _aspecto = VistaDePasos.AspectoDe(_terminado, _cerrarSola, _tono);
            bool listo = _aspecto == Aspecto.Listo;
            bool hayPasos = false;
            foreach (var l in _lineas)
                if (l.Trim().Length > 0) hayPasos = true;
            if (listo || (_terminado && !hayPasos)) _verDetalles = false;
            bool vuelveDeLosDetalles = _detallesPuestos && !_verDetalles;   // [ronda 4] se cierran ahora: el cuerpo, a donde estaba
            _detallesPuestos = _verDetalles;

            _tarjeta.Poner(filas);
            _indicacion.Aspecto = _aspecto;
            _emblema.DeFallo = _aspecto == Aspecto.Fallo || (!_terminado && _tono == Tono.Mal);
            _titular.Tinta = _emblema.DeFallo ? _paleta.Error : _paleta.Oro;
            _titular.Centrado = listo;
            _progreso.Text = _aspecto == Aspecto.Trabajando ? VistaDePasos.Progreso(filas, Trabajo.Pasos) : "";
            _textoListo.Text = listo ? VistaDePasos.TextoDelListo(filas) : "";
            // [29-nov-2026] «Los 5 pasos están bien» solo si el trabajo dijo «comprobado» de los cinco; si no, la frase con el numero real.
            _resumenListo.Text = listo ? VistaDePasos.Resumen(filas, Trabajo.Pasos) : "";
            _resumenListo.EstadoDeLaMarca = VistaDePasos.MarcaDelResumen(filas, Trabajo.Pasos);
            // [29-nov-2026, ronda 4] Y debajo, cual no se pudo comprobar y por que: la linea del trabajo de cada uno, entera.
            var porQue = listo ? VistaDePasos.PorQueDelListo(filas) : new List<string>();
            for (int k = 0; k < _porQueListo.Length; k++)
            {
                _porQueListo[k].Text = k < porQue.Count ? porQue[k] : "";
                _porQueListo[k].Visible = _porQueListo[k].Text.Length > 0;
            }

            bool conTarjeta = _aspecto == Aspecto.Trabajando || _aspecto == Aspecto.Informe;
            _indicacion.Visible = _indicacion.Text.Length > 0 && !_verDetalles;
            _avisoDeCierre.Visible = _avisoALaVista && !_terminado && !_verDetalles && _avisoDeCierre.Text.Length > 0;
            _tarjeta.Visible = conTarjeta && filas.Count > 0 && !_verDetalles;
            _detalle.Visible = _verDetalles;
            _textoListo.Visible = listo && _textoListo.Text.Length > 0;
            _resumenListo.Visible = listo && _resumenListo.Text.Length > 0;
            _progreso.Visible = _progreso.Text.Length > 0;
            _enlace.Visible = !listo && (!_terminado || hayPasos);
            _enlace.Text = !_verDetalles ? "Ver detalles" : (conTarjeta ? "Ver los pasos" : "Ver la explicación");
            _cerrar.Visible = _terminado;

            bool animar = _aspecto == Aspecto.Trabajando && _tarjeta.Visible && _tarjeta.HayEnCurso && !_tarjeta.BarraConRayas && !_op.FueraDePantalla;
            if (animar && !_reloj.Enabled) _reloj.Start();
            if (!animar && _reloj.Enabled) _reloj.Stop();
            Maquetar();
            if (vuelveDeLosDetalles && _cuerpo.AutoScroll) _cuerpo.AutoScrollPosition = new Point(0, _desplazadoAntesDeLosDetalles);
        }

        private static void Colocar(Control c, Rectangle visual, int margen)
        {
            c.Bounds = Rectangle.Inflate(visual, margen, margen);
        }

        /// <summary>Coloca todo a la medida de ahora: barra arriba, pie abajo (enlace a la izquierda; «Paso N de 5» o los botones a la
        /// derecha) y el cuerpo en medio. Si el cuerpo no cabe, la ventana crece (hasta el 92 % de la pantalla) y, si aun no cabe, el
        /// cuerpo se desplaza: nunca se corta nada. Al terminar, si sobra sitio, vuelve a encoger (nunca por debajo de 640 x 460 del
        /// lienzo); mientras trabaja no encoge, para que no de saltos.</summary>
        private void Maquetar()
        {
            if (_letras == null || _maquetando || _barra == null) return;
            // [29-nov-2026] Minimizada, WinForms da 0 de ancho: maquetar con eso «crecia» la ventana a 0 x algo y Windows lo guardaba
            // como su tamano al restaurarla (volvia de 2 px de ancho: defecto grave del revisor). Minimizada no se maqueta; al volver,
            // OnResize lo aplaza a un mensaje propio, DESPUES de la restauracion (ronda 2 del revisor: dentro de ella, cambiar el alto
            // dejaba las hijas Win32 donde estaban), con el tamano de verdad y lo que llego mientras estaba minimizada.
            if (WindowState == FormWindowState.Minimized || ClientSize.Width <= 0 || ClientSize.Height <= 0) return;
            _maquetando = true;
            try
            {
                MaquetarUnaVez();
            }
            finally
            {
                _maquetando = false;
            }
        }

        private void MaquetarUnaVez()
        {
            var l = _letras;
            int b = Grosor();
            int W = ClientSize.Width, H = ClientSize.Height;
            int alturaBarra = l.Px(32);
            _barra.Bounds = new Rectangle(b, b, W - 2 * b, alturaBarra);
            int lado = l.Px(28);
            int x0 = b + lado;
            int ancho = Math.Max(l.Px(120), W - 2 * b - 2 * lado);
            int hueco = l.Px(12);

            // ---- Pie ----
            int abajo = H - b - l.Px(20);
            var botones = new List<BotonLienzo>();
            if (_cerrar.Visible) botones.Add(_cerrar);
            if (_accion.Visible) botones.Add(_accion);
            int anchoDerecha = 0, altoDerecha = 0;
            var tam = new Dictionary<Control, Size>();
            foreach (var bt in botones)
            {
                var s = bt.Medir(ancho + 2 * bt.Margen);
                var v = new Size(s.Width - 2 * bt.Margen, s.Height - 2 * bt.Margen);
                tam[bt] = v;
                anchoDerecha += v.Width + (anchoDerecha > 0 ? hueco : 0);
                altoDerecha = Math.Max(altoDerecha, v.Height);
            }

            bool apilados = anchoDerecha > ancho;
            if (apilados)
            {
                altoDerecha = 0;
                foreach (var bt in botones)
                {
                    var s = bt.Medir(ancho + 2 * bt.Margen);
                    tam[bt] = new Size(ancho, s.Height - 2 * bt.Margen);
                    altoDerecha += tam[bt].Height + (altoDerecha > 0 ? hueco : 0);
                }

                anchoDerecha = ancho;
            }

            if (_progreso.Visible)
            {
                var s = _progreso.Medir(ancho);
                tam[_progreso] = s;
                anchoDerecha = s.Width;
                altoDerecha = Math.Max(altoDerecha, s.Height);
            }

            Size enlace = Size.Empty;
            if (_enlace.Visible)
            {
                var s = _enlace.Medir(ancho + 2 * _enlace.Margen);
                enlace = new Size(s.Width - 2 * _enlace.Margen, s.Height - 2 * _enlace.Margen);
            }

            bool enlaceAparte = _enlace.Visible && anchoDerecha > 0 && enlace.Width + hueco + anchoDerecha > ancho;
            int filaAlto = Math.Max(altoDerecha, enlaceAparte ? 0 : enlace.Height);
            int arribaPie = abajo - filaAlto;
            if (apilados)
            {
                // El principal arriba y «Cerrar» debajo, a todo lo ancho.
                int y = arribaPie;
                for (int k = botones.Count - 1; k >= 0; k--)
                {
                    var bt = botones[k];
                    Colocar(bt, new Rectangle(x0, y, ancho, tam[bt].Height), bt.Margen);
                    y += tam[bt].Height + hueco;
                }
            }
            else
            {
                int x = x0 + ancho;
                for (int k = botones.Count - 1; k >= 0; k--)
                {
                    var bt = botones[k];
                    var v = tam[bt];
                    x -= v.Width;
                    Colocar(bt, new Rectangle(x, arribaPie + (filaAlto - v.Height) / 2, v.Width, v.Height), bt.Margen);
                    x -= hueco;
                }
            }

            if (_progreso.Visible)
            {
                var s = tam[_progreso];
                _progreso.Bounds = new Rectangle(x0 + ancho - s.Width, arribaPie + (filaAlto - s.Height) / 2, s.Width, s.Height);
            }

            if (_enlace.Visible)
            {
                int y = enlaceAparte ? arribaPie - hueco - enlace.Height : arribaPie + (filaAlto - enlace.Height) / 2;
                Colocar(_enlace, new Rectangle(x0, y, enlace.Width, enlace.Height), _enlace.Margen);
                if (enlaceAparte) arribaPie = y;
            }

            if (filaAlto == 0 && !_enlace.Visible) arribaPie = abajo;

            // ---- Cuerpo ----
            int arribaCuerpo = b + alturaBarra;
            int altoCuerpo = Math.Max(l.Px(40), arribaPie - l.Px(16) - arribaCuerpo);
            _cuerpo.Bounds = new Rectangle(b, arribaCuerpo, W - 2 * b, altoCuerpo);
            int necesita = MaquetarCuerpo(lado, ancho, altoCuerpo, false);
            if (necesita > altoCuerpo)
            {
                // Primero crece la ventana (sin pasar del 92 % del alto de la pantalla); luego, si aun falta, se desplaza.
                int tope = (int)(AreaDeTrabajo().Height * 0.92);
                if (H < tope)
                {
                    int nuevo = Math.Min(tope, H + (necesita - altoCuerpo));
                    // [29-nov-2026, ronda 4] Entera dentro del area de trabajo de su pantalla (Colocacion; leve 7 de la ronda 3 del revisor).
                    // Con --fuera-de-pantalla no se mueve: se queda en -32000 (las pruebas no ensenan nada en el escritorio).
                    if (!_op.FueraDePantalla && Visible) Top = Colocacion.AlCambiarDeAlto(Bounds, Height + (nuevo - H), AreaDeTrabajo()).Top;
                    _maquetando = false;
                    ClientSize = new Size(W, nuevo);   // vuelve a maquetar desde OnResize
                    return;
                }

                int barraDesplazar = SystemInformation.VerticalScrollBarWidth;
                necesita = MaquetarCuerpo(lado, ancho - barraDesplazar, altoCuerpo, true);
                _cuerpo.AutoScroll = true;
                _cuerpo.TabStop = true;   // que se pueda desplazar con el teclado
                _cuerpo.AutoScrollMinSize = new Size(0, necesita);
                MaquetarCuerpo(lado, ancho - barraDesplazar, altoCuerpo, true);
            }
            else
            {
                if (_terminado && H > _altoBase && necesita < altoCuerpo)
                {
                    int nuevo = Math.Max(_altoBase, H - (altoCuerpo - necesita));
                    if (nuevo < H)
                    {
                        if (!_op.FueraDePantalla && Visible) Top = Colocacion.AlCambiarDeAlto(Bounds, Height - (H - nuevo), AreaDeTrabajo()).Top;   // [ronda 4]
                        _maquetando = false;
                        ClientSize = new Size(W, nuevo);   // vuelve a maquetar desde OnResize
                        return;
                    }
                }

                if (_cuerpo.AutoScroll)
                {
                    _cuerpo.AutoScrollMinSize = Size.Empty;
                    _cuerpo.AutoScroll = false;
                    _cuerpo.TabStop = false;
                    MaquetarCuerpo(lado, ancho, altoCuerpo, false);
                }
            }

            Invalidate();
        }

        /// <summary>Coloca lo de dentro del cuerpo (coordenadas del panel, con su desplazamiento) y devuelve el alto que necesita.</summary>
        private int MaquetarCuerpo(int x, int ancho, int alto, bool desplazable)
        {
            var l = _letras;
            int dy = desplazable ? _cuerpo.AutoScrollPosition.Y : 0;
            int y = l.Px(22);
            int hueco = l.Px(16);

            if (_aspecto == Aspecto.Listo)
            {
                // Como el lienzo «Listo»: logo grande, titular y la linea de lo hecho, centrados en el cuerpo.
                int logo = l.Px(96);
                int anchoTexto = Math.Min(ancho, l.Px(440));
                _titular.Fuente = l.TitularListo;
                int ht = _titular.Medir(ancho);
                var st = _textoListo.Visible ? _textoListo.Medir(anchoTexto) : Size.Empty;
                int hTexto = _textoListo.Visible ? _textoListo.Medir(anchoTexto).Height : 0;
                var sr = _resumenListo.Visible ? _resumenListo.Medir(ancho) : Size.Empty;
                int hi = _indicacion.Visible ? _indicacion.Medir(ancho) : 0;
                var hPorQue = new int[_porQueListo.Length];   // [ronda 4] cual no se pudo comprobar y por que, debajo del resumen
                int totalPorQue = 0;
                for (int k = 0; k < _porQueListo.Length; k++)
                {
                    hPorQue[k] = _porQueListo[k].Visible ? _porQueListo[k].Medir(anchoTexto).Height : 0;
                    if (hPorQue[k] > 0) totalPorQue += l.Px(8) + hPorQue[k];
                }

                int total = logo + l.Px(18) + ht + (hTexto > 0 ? l.Px(18) + hTexto : 0) + (hi > 0 ? l.Px(18) + hi : 0) + (sr.Height > 0 ? l.Px(18) + sr.Height : 0) + totalPorQue;
                int ya = Math.Max(l.Px(16), (alto - total) / 2);
                _emblema.Bounds = new Rectangle(x + (ancho - logo) / 2, ya + dy, logo, logo);
                ya += logo + l.Px(18);
                _titular.Bounds = new Rectangle(x, ya + dy, ancho, ht + 1);
                ya += ht;
                if (hTexto > 0)
                {
                    ya += l.Px(18);
                    _textoListo.Bounds = new Rectangle(x + (ancho - anchoTexto) / 2, ya + dy, anchoTexto, hTexto + 1);
                    ya += hTexto;
                }

                if (hi > 0)
                {
                    ya += l.Px(18);
                    _indicacion.Bounds = new Rectangle(x, ya + dy, ancho, hi + 1);
                    ya += hi;
                }

                if (sr.Height > 0)
                {
                    ya += l.Px(18);
                    _resumenListo.Bounds = new Rectangle(x + (ancho - sr.Width) / 2, ya + dy, sr.Width + 1, sr.Height + 1);
                    ya += sr.Height;
                }

                for (int k = 0; k < _porQueListo.Length; k++)
                {
                    if (hPorQue[k] == 0) continue;
                    ya += l.Px(8);
                    _porQueListo[k].Bounds = new Rectangle(x + (ancho - anchoTexto) / 2, ya + dy, anchoTexto, hPorQue[k] + 1);
                    ya += hPorQue[k];
                }

                GC.KeepAlive(st);
                return total + 2 * l.Px(16);
            }

            // Cabecera: logo (o el icono de fallo) de 48 y el titular a 26 px; si no cabe en una linea, a 24 (como el titular largo del
            // lienzo «OneDrive», que va a 24 en dos lineas).
            int emblema = l.Px(48);
            int anchoTitular = Math.Max(l.Px(80), ancho - emblema - l.Px(16));
            _titular.Fuente = Texto.Ancho(_titular.Text, l.Titular) > anchoTitular ? l.TitularMenor : l.Titular;
            int hTitular = _titular.Medir(anchoTitular);
            int cabecera = Math.Max(emblema, hTitular);
            _emblema.Bounds = new Rectangle(x, y + (cabecera - emblema) / 2 + dy, emblema, emblema);
            _titular.Bounds = new Rectangle(x + emblema + l.Px(16), y + (cabecera - hTitular) / 2 + dy, anchoTitular, hTitular + 1);
            y += cabecera;

            if (_detalle.Visible)
            {
                y += hueco;
                // [29-nov-2026] Leve 3 de la ronda 2 del revisor: el marco nunca se sale de lo que se ve del cuerpo (con la letra enorme,
                // su minimo de 120 px x zoom lo sacaba por abajo y habia que desplazar el cuerpo Y la lista). Si debajo de la cabecera caben
                // 120 px o al menos tres lineas de la lista, ocupa justo eso; si no, todo el alto que se ve y, al abrirlo, se pone a la vista
                // (CambiarVista): en los dos casos solo se desplaza la lista.
                int queda = alto - y;
                int tresLineas = 3 * Texto.AltoDeLinea(l.Detalle) + 2 * l.Px(12);
                int h = queda >= l.Px(120) || queda >= tresLineas ? queda : alto;
                _detalle.Bounds = new Rectangle(x, y + dy, ancho, h);
                return y + h;
            }

            if (_indicacion.Visible)
            {
                y += hueco;
                int h = _indicacion.Medir(ancho);
                _indicacion.Bounds = new Rectangle(x, y + dy, ancho, h + 1);
                y += h;
            }

            if (_avisoDeCierre.Visible)
            {
                y += hueco;
                int h = _avisoDeCierre.Medir(ancho).Height;
                _avisoDeCierre.Bounds = new Rectangle(x, y + dy, ancho, h + 1);
                y += h;
            }

            if (_tarjeta.Visible)
            {
                y += hueco;
                int h = _tarjeta.Medir(ancho);
                _tarjeta.Bounds = new Rectangle(x, y + dy, ancho, h);
                y += h;
            }

            return y + l.Px(4);
        }

        // ---- IPantalla: cada cosa a la ventana (en su hilo) y al registro, cada linea con su clase delante: «titular: »,
        // «indicación: », «paso: », «botón: », «pulsado: » o «# » (estas ultimas, solo para las pruebas; salvo «# resultado paso=N …», que
        // [29-nov-2026] tambien pinta el icono de ese paso: Resultado) ----

        private void AlRegistro(string clase, string texto)
        {
            foreach (var l in (texto ?? "").Replace("\r\n", "\n").Split('\n')) _registro.Anotar(clase + l);
        }

        public void Titular(string texto, Tono tono)
        {
            EnLaVentana("titular: ", texto, delegate
            {
                _titular.Text = texto;
                _tono = tono;
                Actualizar();
            });
        }

        public void Decir(string linea)
        {
            EnLaVentana("paso: ", linea, delegate
            {
                _detalle.Lista.AppendText(linea + "\r\n");
                _lineas.Add(linea ?? "");
                Actualizar();
                AlFinalDeLaLista();
            });
        }

        public void Indicar(string texto)
        {
            EnLaVentana("indicación: ", texto, delegate
            {
                _indicacion.Text = texto;
                // [29-nov-2026] Lo que tiene que hacer la persona se ve aunque estuviera mirando «Ver detalles» (defecto del revisor:
                // con los detalles abiertos, el fallo acababa sin explicacion a la vista). Los puede volver a abrir.
                // [29-nov-2026, tras la ronda 4] Si los cierra la indicacion, el cuerpo sube arriba (titular a la vista) y no vuelve a donde
                // estaba: con letra enorme, la persona que lo habia bajado se quedaba sin ver «No se ha podido...» (leve 1 del revisor 4).
                if (!string.IsNullOrEmpty(texto))
                {
                    if (_verDetalles) _desplazadoAntesDeLosDetalles = 0;
                    _verDetalles = false;
                }

                Actualizar();
                BeginInvoke((MethodInvoker)AlFinalDeLaLista);
            });
        }

        public void Boton(string texto, string destino)
        {
            EnLaVentana("botón: ", "«" + texto + "» (abre " + destino + " si se pulsa)", delegate
            {
                _destinoDelBoton = destino;
                _accion.Text = texto;
                _accion.Visible = true;
                Actualizar();
            });
        }

        public void Anotar(string texto)
        {
            _registro.Anotar(texto);
        }

        public void Resultado(int paso, ResultadoDelPaso resultado)
        {
            EnLaVentana("# ", VistaDePasos.Anotacion(paso, resultado), delegate
            {
                _resultados[paso] = resultado;
                Actualizar();
            });
        }

        public void Terminar(int codigo, string motivo, bool cerrarSola)
        {
            EnLaVentana(delegate
            {
                CodigoDeSalida = codigo;
                _terminado = true;
                _cerrarSola = cerrarSola;
                if (_verDetalles) _desplazadoAntesDeLosDetalles = 0;   // [tras la ronda 4] y, si los cierra el final, el cuerpo arriba
                _verDetalles = false;   // [29-nov-2026] al terminar, el estado final (la explicacion, el boton) a la vista
                _avisoALaVista = false;
                Actualizar();
                AcceptButton = _accion.Visible ? _accion : _cerrar;
                if (!_op.FueraDePantalla)
                {
                    if (_accion.Visible) _accion.Focus();
                    else _cerrar.Focus();
                }

                if (cerrarSola)
                {
                    _cierre = new System.Windows.Forms.Timer();
                    _cierre.Interval = 1500;
                    _cierre.Tick += delegate
                    {
                        _cierre.Stop();
                        Close();
                    };
                    _cierre.Start();
                }
            });
            // Despues de pintar: quien lea el registro y despues la ventana la encuentra ya como queda.
            _registro.Anotar("# fin codigo=" + codigo + " motivo=" + motivo + (cerrarSola ? " cierre=solo" : " cierre=persona"));
        }

        public void Ocupado(bool ocupado)
        {
            _ocupado = ocupado;
            if (ocupado) _avisadoDeQueNoSeCierra = false;
            _registro.Anotar("# ocupado=" + (ocupado ? "si" : "no"));
            // [29-nov-2026] Ya se puede cerrar: se quita el aviso de «no la cierres» (si se llego a ensenar).
            if (!ocupado && IsHandleCreated)
                EnLaVentana(delegate
                {
                    if (!_avisoALaVista) return;
                    _avisoALaVista = false;
                    Actualizar();
                });
        }

        /// <summary>[20-oct-2026] Mientras instala, la «✕» (y Alt+F4, y «Cerrar», que ademas no se ve) no cierran: se dice y se sigue. Un
        /// apagado de Windows o el Administrador de tareas si cierran (no se le puede negar a Windows; lo que quede a medias se repite la
        /// proxima vez sin borrar nada). [29-nov-2026] El aviso va a la lista y al registro UNA vez (como antes) y, ademas, se ve ENTERO
        /// en su recuadro, encima de la tarjeta, hasta que acaba de instalar; no va a la tarjeta (que sigue con la ultima linea del
        /// trabajo). Cada intento vuelve a la vista principal y lo pone a la vista (defecto del revisor: en la tarjeta salia recortado y
        /// la linea siguiente del trabajo lo borraba).</summary>
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_ocupado && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                _registro.Anotar("# cierre impedido: ocupado");
                if (!_avisadoDeQueNoSeCierra)
                {
                    _avisadoDeQueNoSeCierra = true;
                    EnLaVentana("paso: ", AvisoDeNoCerrar, delegate
                    {
                        _detalle.Lista.AppendText(AvisoDeNoCerrar + "\r\n");
                        _avisoDeCierre.Text = AvisoDeNoCerrar.Trim();
                        AlFinalDeLaLista();
                    });
                }

                _avisoALaVista = true;
                _verDetalles = false;
                Actualizar();
                if (_avisoDeCierre.Visible) _cuerpo.ScrollControlIntoView(_avisoDeCierre);
            }

            base.OnFormClosing(e);
        }

        /// <summary>Que se vea la ultima linea de la lista de pasos aunque no tenga el foco.</summary>
        private void AlFinalDeLaLista()
        {
            var lista = _detalle.Lista;
            if (lista.IsDisposed || !lista.IsHandleCreated) return;
            lista.Select(lista.TextLength, 0);
            lista.ScrollToCaret();
        }

        private void AbrirDestino()
        {
            string destino = _destinoDelBoton;
            if (string.IsNullOrEmpty(destino)) return;
            AlRegistro("pulsado: ", "«" + _accion.Text + "»: abro " + destino);
            try
            {
                Process.Start(new ProcessStartInfo(destino) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Decir("No he podido abrir «" + destino + "» (" + ex.Message + "). Ábrelo tú: cópialo de aquí.");
            }
        }

        /// <summary>[20-oct-2026] Apunta en el registro Y pinta en la ventana DENTRO del hilo de la ventana, uno detras de otro: asi el
        /// orden del registro es siempre el de la ventana aunque hablen a la vez el trabajo y la propia ventana (lo que dice al
        /// intentar cerrarla mientras instala). Si la ventana ya no esta, solo se apunta.</summary>
        private void EnLaVentana(string clase, string texto, MethodInvoker pintar)
        {
            bool apuntado = false;
            MethodInvoker ambas = delegate
            {
                AlRegistro(clase, texto);
                apuntado = true;
                if (!IsDisposed) pintar();
            };
            if (IsDisposed || !IsHandleCreated)
            {
                AlRegistro(clase, texto);
                return;
            }

            EnLaVentana(ambas);
            if (!apuntado) AlRegistro(clase, texto);   // la ventana se cerro antes de llegar: lo dicho queda en el registro
        }

        private void EnLaVentana(MethodInvoker accion)
        {
            if (IsDisposed) return;
            try
            {
                if (InvokeRequired) Invoke(accion);
                else accion();
            }
            catch (ObjectDisposedException)
            {
            }
            catch (InvalidOperationException)
            {
                // la ventana se cerro mientras trabajaba: lo dicho queda en el registro
            }
        }
    }
}
