using DDCoop.App.Logica;

namespace DDCoop.App;

/// <summary>Pestana DIAGNOSTICO: las lineas EVT tal cual, la salida de errores del demonio, una consola para darle
/// ordenes a mano (la via de reserva de todo) y el paquete de diagnostico para mandar al dueno.</summary>
internal sealed class PestanaDiagnostico : UserControl
{
    private const int MaxCaracteres = 400_000;

    private readonly AppCooperativa _app;
    private readonly TextBox _lineas = new()
    {
        Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Dock = DockStyle.Fill,
        Font = new Font("Consolas", 9f), BackColor = Color.FromArgb(0xFB, 0xFB, 0xFB),
    };

    private readonly TextBox _orden = Ui.Texto(420);
    private readonly Label _rutas = Ui.Parrafo("", 1100);
    private int _pintadas;
    private int _errores;
    private object? _sesionPintada;

    public PestanaDiagnostico(AppCooperativa app)
    {
        _app = app;
        Dock = DockStyle.Fill;
        _orden.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            Enviar();
        };
        var abajo = Ui.Columna(
            Ui.Fila(Ui.Etiqueta("Orden al demonio:"), _orden, Ui.Boton("Enviar", (_, _) => Enviar()),
                Ui.Etiqueta("(estado, paridad, expedicion estado, intento …; ver «DDCoop.Demonio ayuda»)")),
            Ui.Fila(Ui.Boton("Abrir la carpeta de registros", (_, _) => Ui.AbrirCarpeta(_app.Carpetas.Diagnostico)),
                Ui.Boton("Guardar paquete de diagnóstico", (_, _) => GuardarPaquete())),
            _rutas);
        abajo.Dock = DockStyle.Bottom;
        Controls.Add(_lineas);
        Controls.Add(abajo);
    }

    internal string Texto => _lineas.Text;

    public void Pintar(VistaDeLaSala v)
    {
        var sesion = _app.Sesion;
        if (!ReferenceEquals(_sesionPintada, sesion.Canal))
        {
            _sesionPintada = sesion.Canal;
            _pintadas = 0;
            _errores = 0;
            _lineas.Clear();
        }

        var nuevas = sesion.Lineas(_pintadas);
        var errores = sesion.Errores();
        if (nuevas.Count > 0 || errores.Count > _errores)
        {
            var texto = string.Join(Environment.NewLine, nuevas.Concat(errores.Skip(_errores).Select(e => "!! " + e)));
            _pintadas += nuevas.Count;
            _errores = errores.Count;
            if (_lineas.TextLength + texto.Length > MaxCaracteres) _lineas.Text = _lineas.Text[^(MaxCaracteres / 2)..];
            _lineas.AppendText((_lineas.TextLength > 0 ? Environment.NewLine : "") + texto);
        }

        _rutas.Text = $"Registro de la App: {_app.Registro.Ruta}" +
                      (_app.Registro.RutaDeEventos.Length > 0 ? $"   ·   Líneas de esta sesión: {_app.Registro.RutaDeEventos}" : "") +
                      (v.RegistroDelDemonio.Length > 0 ? $"   ·   Registro del demonio: {v.RegistroDelDemonio}" : "") +
                      $"   ·   Demonio: {_app.RutaDelDemonio ?? "NO ENCONTRADO"}" + (sesion.Canal?.Pid is { } pid ? $" (pid {pid})" : "");
    }

    private void Enviar()
    {
        var r = _app.Sesion.Enviar(_orden.Text.Trim());
        if (r.Hecha) _orden.Clear();
        else Ui.Decir(FindForm(), r, "Orden");
    }

    private void GuardarPaquete()
    {
        try
        {
            var ruta = _app.GuardarPaqueteDeDiagnostico();
            MessageBox.Show(FindForm(), "Paquete guardado (sin partidas ni identidades):\n" + ruta, "Diagnóstico");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(FindForm(), "No se pudo guardar el paquete: " + ex.Message, "Diagnóstico");
        }
    }
}
