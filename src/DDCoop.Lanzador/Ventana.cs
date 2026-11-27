// Lanzador de un clic: la ventana pequena que dice en cada momento que hace (C# 5, WinForms de .NET Framework 4.8).
// Todo lo que ensena lo apunta tambien, tal cual, en su registro (lanzador.log): las pruebas comparan las dos cosas.
// Diseno visual PENDIENTE de /design (regla 9 del CLAUDE.md global): esto es la version funcional, con colores del sistema.
using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace DDCoop.Lanzador
{
    internal enum Tono
    {
        Normal,
        Bien,
        Mal,
    }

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

        /// <summary>Se acabo: el codigo de salida, el motivo (para el registro) y si la ventana se cierra sola.</summary>
        void Terminar(int codigo, string motivo, bool cerrarSola);

        /// <summary>[20-oct-2026] Mientras copia, descomprime, hereda los datos o instala: la persona no puede cerrar la ventana (lo
        /// que quedara a medias se repetiria, pero no hace falta arriesgarlo). Se dice en la lista si lo intenta.</summary>
        void Ocupado(bool ocupado);
    }

    internal sealed class Ventana : Form, IPantalla
    {
        private static readonly Color VerdeBien = Color.FromArgb(0x0B, 0x6A, 0x0B);   // 6,0:1 sobre el gris de Windows
        private static readonly Color RojoMal = Color.FromArgb(0xA4, 0x26, 0x2C);     // 6,4:1 sobre el gris de Windows

        private readonly Opciones _op;
        private readonly Registro _registro;
        private readonly string _junto;
        private readonly string _carpeta;
        private readonly bool _yaAbierto;
        private readonly Label _titular;
        private readonly Label _indicacion;
        private readonly TextBox _pasos;
        private readonly Button _accion;
        private readonly Button _cerrar;
        private string _destinoDelBoton;
        private System.Windows.Forms.Timer _cierre;
        private volatile bool _ocupado;
        private bool _avisadoDeQueNoSeCierra;

        /// <summary>El codigo con el que sale el programa: 1 hasta que el trabajo diga otra cosa.</summary>
        public int CodigoDeSalida = 1;

        public Ventana(Opciones op, Registro registro, string junto, string carpeta, bool yaAbierto)
        {
            _op = op;
            _registro = registro;
            _junto = junto;
            _carpeta = carpeta;
            _yaAbierto = yaAbierto;

            var familia = SystemFonts.MessageBoxFont.FontFamily;
            SuspendLayout();
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font(familia, 10F);
            Text = "Cooperativo de Darkest Dungeon";
            ClientSize = new Size(660, 470);
            MinimumSize = new Size(520, 400);
            MaximizeBox = false;
            try
            {
                Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);   // el logo del .exe cuando lo tenga
            }
            catch (Exception)
            {
            }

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

            var tabla = new TableLayoutPanel();
            tabla.Dock = DockStyle.Fill;
            tabla.ColumnCount = 1;
            tabla.RowCount = 4;
            tabla.Padding = new Padding(16);
            tabla.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tabla.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tabla.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tabla.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            tabla.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            _titular = new Label();
            _titular.AutoSize = true;
            _titular.Dock = DockStyle.Fill;
            _titular.UseMnemonic = false;
            _titular.Font = new Font(familia, 14F, FontStyle.Bold);
            _titular.Margin = new Padding(0, 0, 0, 8);
            _titular.Text = "Comprobando que está todo listo…";

            _indicacion = new Label();
            _indicacion.AutoSize = true;
            _indicacion.Dock = DockStyle.Fill;
            _indicacion.UseMnemonic = false;
            _indicacion.Margin = new Padding(0, 0, 0, 12);
            _indicacion.Visible = false;

            _pasos = new TextBox();
            _pasos.Multiline = true;
            _pasos.ReadOnly = true;
            _pasos.WordWrap = true;
            _pasos.ScrollBars = ScrollBars.Vertical;
            _pasos.Dock = DockStyle.Fill;
            _pasos.MaxLength = 0;                                 // sin tope (por defecto WinForms corta en 32767)
            _pasos.BackColor = SystemColors.Window;               // de solo lectura, pero que no parezca apagada
            _pasos.ForeColor = SystemColors.WindowText;
            _pasos.Margin = new Padding(0, 0, 0, 12);

            var botones = new FlowLayoutPanel();
            botones.FlowDirection = FlowDirection.RightToLeft;   // «Cerrar» a la derecha y la accion a su izquierda
            botones.WrapContents = false;
            botones.AutoSize = true;
            botones.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            botones.Dock = DockStyle.Fill;
            botones.Margin = Padding.Empty;

            _cerrar = NuevoBoton("Cerrar");
            _cerrar.Enabled = false;                               // mientras trabaja; la X de la ventana si cierra
            _cerrar.Click += delegate { Close(); };
            _accion = NuevoBoton("");
            _accion.Visible = false;
            _accion.Click += delegate { AbrirDestino(); };
            botones.Controls.Add(_cerrar);
            botones.Controls.Add(_accion);

            tabla.Controls.Add(_titular, 0, 0);
            tabla.Controls.Add(_indicacion, 0, 1);
            tabla.Controls.Add(_pasos, 0, 2);
            tabla.Controls.Add(botones, 0, 3);
            Controls.Add(tabla);
            CancelButton = _cerrar;
            ResumeLayout(false);
            PerformLayout();
        }

        private static Button NuevoBoton(string texto)
        {
            var b = new Button();
            b.Text = texto;
            b.AutoSize = true;
            b.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            b.Padding = new Padding(12, 4, 12, 4);
            b.Margin = new Padding(8, 0, 0, 0);
            b.UseMnemonic = false;
            return b;
        }

        /// <summary>Con --fuera-de-pantalla la ventana sale sin coger el foco (las pruebas no molestan a quien usa el PC).</summary>
        protected override bool ShowWithoutActivation
        {
            get { return _op.FueraDePantalla; }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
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
                Titular("El lanzador ya está abierto", Tono.Mal);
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

        // ---- IPantalla: cada cosa a la ventana (en su hilo) y al registro, cada linea con su clase delante: «titular: »,
        // «indicación: », «paso: », «botón: », «pulsado: » o «# » (estas ultimas, solo para las pruebas) ----

        private void AlRegistro(string clase, string texto)
        {
            foreach (var l in (texto ?? "").Replace("\r\n", "\n").Split('\n')) _registro.Anotar(clase + l);
        }

        public void Titular(string texto, Tono tono)
        {
            EnLaVentana("titular: ", texto, delegate
            {
                _titular.Text = texto;
                _titular.ForeColor = SystemInformation.HighContrast || tono == Tono.Normal
                    ? SystemColors.ControlText
                    : (tono == Tono.Bien ? VerdeBien : RojoMal);
            });
        }

        public void Decir(string linea)
        {
            EnLaVentana("paso: ", linea, delegate
            {
                _pasos.AppendText(linea + "\r\n");
                AlFinalDeLaLista();
            });
        }

        public void Indicar(string texto)
        {
            EnLaVentana("indicación: ", texto, delegate
            {
                _indicacion.Text = texto;
                _indicacion.Visible = texto.Length > 0;
                BeginInvoke((MethodInvoker)AlFinalDeLaLista);   // la lista encoge al crecer esto: que siga viendose su final
            });
        }

        public void Boton(string texto, string destino)
        {
            EnLaVentana("botón: ", "«" + texto + "» (abre " + destino + " si se pulsa)", delegate
            {
                _destinoDelBoton = destino;
                _accion.Text = texto;
                _accion.Visible = true;
            });
        }

        public void Anotar(string texto)
        {
            _registro.Anotar(texto);
        }

        public void Terminar(int codigo, string motivo, bool cerrarSola)
        {
            EnLaVentana(delegate
            {
                CodigoDeSalida = codigo;
                _cerrar.Enabled = true;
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
        }

        /// <summary>[20-oct-2026] Mientras instala, la X (y Alt+F4, y «Cerrar», que ademas esta apagado) no cierran: se dice en la lista
        /// y se sigue. Un apagado de Windows o el Administrador de tareas si cierran (no se le puede negar a Windows; lo que quede a medias
        /// se repite la proxima vez sin borrar nada).</summary>
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_ocupado && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                _registro.Anotar("# cierre impedido: ocupado");
                if (!_avisadoDeQueNoSeCierra)
                {
                    _avisadoDeQueNoSeCierra = true;
                    Decir("   (Espera, no la cierres todavía: estoy instalando el cooperativo y quedaría a medias. Esta ventana se podrá cerrar en cuanto acabe.)");
                }
            }

            base.OnFormClosing(e);
        }

        /// <summary>Que se vea la ultima linea de la lista de pasos aunque no tenga el foco.</summary>
        private void AlFinalDeLaLista()
        {
            if (_pasos.IsDisposed) return;
            _pasos.Select(_pasos.TextLength, 0);
            _pasos.ScrollToCaret();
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
