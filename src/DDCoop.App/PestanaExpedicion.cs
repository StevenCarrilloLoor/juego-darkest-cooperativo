using DDCoop.App.Logica;

namespace DDCoop.App;

/// <summary>
/// Pestana EXPEDICION: el INDICADOR DE TURNO grande con el color de quien decide, el testigo de lider y los contadores
/// (acciones, combates, reparaciones), las decisiones del LIDER como via de reserva (en el juego real se decide en el
/// juego) y la lista de avisos. Con el juego de mentira, botones para jugar el turno propio.
/// </summary>
internal sealed class PestanaExpedicion : UserControl
{
    private readonly AppCooperativa _app;
    private readonly Panel _indicador = new() { Dock = DockStyle.Top, Height = 74, Padding = new Padding(16, 8, 8, 8) };
    private readonly Label _texto = new() { Dock = DockStyle.Fill, Font = Ui.Fuente(17f, negrita: true), ForeColor = Color.White, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
    private readonly Label _detalle = Ui.Parrafo("", 1000);
    private readonly FlowLayoutPanel _decisiones = new() { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false };
    private readonly TextBox _dato = Ui.Texto(180);
    private readonly Label _queDato = Ui.Etiqueta("");
    private readonly GroupBox _grupoLider;
    private readonly Button _jugarTurno;
    private readonly CheckBox _superposicion = new() { Text = "Mostrar la superposición encima del juego", AutoSize = true };
    private readonly ListBox _avisos = new() { Dock = DockStyle.Fill, IntegralHeight = false, HorizontalScrollbar = true };
    private string _puntoPintado = "-";
    private int _avisosPintados = -1;

    public PestanaExpedicion(AppCooperativa app, Action<bool> mostrarSuperposicion)
    {
        _app = app;
        Dock = DockStyle.Fill;
        _indicador.Controls.Add(_texto);
        _jugarTurno = Ui.Boton("Jugar mi turno (juego de mentira)", (_, _) => Ui.Decir(FindForm(), _app.Sesion.JugarTurnoDelDoble()));
        _superposicion.Checked = app.Config.Superposicion;
        _superposicion.CheckedChanged += (_, _) =>
        {
            app.Config.Superposicion = _superposicion.Checked;
            mostrarSuperposicion(_superposicion.Checked);
        };
        _grupoLider = Ui.Grupo("Decide el líder (vía de reserva: en el juego real se decide en el juego)", Ui.Columna(_decisiones, Ui.Fila(_queDato, _dato)));
        var arriba = Ui.Columna(_detalle, _grupoLider, Ui.Fila(_jugarTurno, _superposicion), Ui.Etiqueta("Lo que ha pasado (lo último arriba)", negrita: true));
        arriba.Dock = DockStyle.Top;
        Controls.Add(_avisos);
        Controls.Add(arriba);
        Controls.Add(_indicador);
    }

    internal string TextoDelIndicador => _texto.Text;

    internal Color ColorDelIndicador => _indicador.BackColor;

    internal IReadOnlyList<string> Decisiones => _decisiones.Controls.OfType<Button>().Select(b => b.Text).ToArray();

    public void Pintar(VistaDeLaSala v)
    {
        _texto.Text = v.Indicador;
        _indicador.BackColor = Colores.DelIndicador(v);
        var partes = new List<string>
        {
            v.Lider.Length > 0 ? $"Testigo de líder: {v.NombreDe(v.Lider)}" : "Nadie lleva el testigo de líder",
            v.ExpedicionAbierta ? $"Misión {v.Mision} en marcha (modo {v.ModoDeExpedicion})" : v.MisionTerminada ? $"Misión {v.Mision} terminada" : "Expedición cerrada",
            $"acciones ordenadas: {v.Commits}",
            $"combates: {v.CombatesTerminados}",
            $"desincronizaciones: {v.Desincronizaciones} · reparaciones: {v.Reparaciones}",
        };
        if (v.UltimoCommit.Length > 0) partes.Add("última: " + v.UltimoCommit);
        if (v.Sincronizando && v.DetalleDeSincronizacion.Length > 0) partes.Add("sincronizando " + v.DetalleDeSincronizacion);
        _detalle.Text = string.Join("   ·   ", partes);

        var punto = v.Turno is { DeLider: true, Mio: true } t ? t.Punto : "";
        if (punto != _puntoPintado)
        {
            _puntoPintado = punto;
            _decisiones.Controls.Clear();
            _queDato.Text = "";
            foreach (var opcion in OrdenesDelLider.Para(punto))
            {
                _decisiones.Controls.Add(Ui.Boton(opcion.Texto, (_, _) => Ui.Decir(FindForm(), _app.Sesion.DarOrdenDeLider(opcion, _dato.Text), "Decisión del líder")));
                if (opcion.NecesitaDato) _queDato.Text = "Dato (" + opcion.Pide + "):";
            }

            if (punto.Length == 0) _decisiones.Controls.Add(Ui.Etiqueta("Ahora no te toca decidir como líder."));
        }

        _dato.Visible = _queDato.Text.Length > 0;
        _jugarTurno.Visible = _app.Sesion.Plan is { Juego: JuegoDeLaSala.Doble };
        _jugarTurno.Enabled = v.Turno is { DeLider: false, Mio: true };

        if (v.Avisos.Count != _avisosPintados)
        {
            _avisosPintados = v.Avisos.Count;
            _avisos.BeginUpdate();
            _avisos.Items.Clear();
            foreach (var a in v.Avisos.Reverse()) _avisos.Items.Add($"{a.Hora:HH:mm:ss}  {(a.Nivel == AvisoDeSala.Info ? "" : a.Nivel.ToUpperInvariant() + ": ")}{a.Texto}");
            _avisos.EndUpdate();
        }
    }
}
