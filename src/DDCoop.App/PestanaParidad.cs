using DDCoop.App.Logica;

namespace DDCoop.App;

/// <summary>Pestana PARIDAD: el veredicto con sus diferencias dichas para una persona (que es, el detalle y como
/// arreglarlo). Al que se une le dice si su juego vale para la partida del anfitrion; al anfitrion, como esta cada
/// jugador.</summary>
internal sealed class PestanaParidad : UserControl
{
    private readonly AppCooperativa _app;
    private readonly Label _resumen = Ui.Etiqueta("Sin comprobar todavía.", negrita: true, tam: 13f);
    private readonly Label _huellas = Ui.Parrafo("");
    private readonly Label _porJugador = Ui.Parrafo("");
    private readonly ListView _diferencias = Ui.Lista(("Gravedad", 80), ("Qué", 210), ("Detalle", 430), ("Cómo arreglarlo", 330));
    private readonly Button _comprobar;

    public PestanaParidad(AppCooperativa app)
    {
        _app = app;
        Dock = DockStyle.Fill;
        _comprobar = Ui.Boton("Volver a comprobar", (_, _) => Ui.Decir(FindForm(), _app.Sesion.RevalidarParidad()));
        var arriba = Ui.Columna(
            Ui.Parrafo("La partida que se juega es la del anfitrión: aquí se comprueba que tu instalación (ejecutable, DLC y mods) puede jugarla igual. " +
                       "Lo que BLOQUEA impide entrar; los avisos no."),
            Ui.Fila(_resumen, _comprobar), _huellas, _porJugador);
        arriba.Dock = DockStyle.Top;
        Controls.Add(_diferencias);
        Controls.Add(arriba);
    }

    internal string Resumen => _resumen.Text;

    internal IReadOnlyList<string> Filas =>
        _diferencias.Items.Cast<ListViewItem>().Select(i => string.Join(" | ", i.SubItems.Cast<ListViewItem.ListViewSubItem>().Select(s => s.Text))).ToArray();

    public void Pintar(VistaDeLaSala v)
    {
        var p = v.Paridad;
        _resumen.Text = v.SoyAnfitrion && p.Ok is null ? "Eres el anfitrión: tu instalación es la referencia." : p.Resumen;
        _resumen.ForeColor = p.Ok switch { true => Colores.Bien, false => Colores.Problema, _ => Color.Black };
        _comprobar.Enabled = v.Fase == FaseDeSala.EnSala && !v.SoyAnfitrion;
        _huellas.Text = (v.HuellaPropia.Length > 0 ? $"Tu huella de contenido: {v.HuellaPropia[..Math.Min(16, v.HuellaPropia.Length)]}…" : "")
                        + (p.HuellaEsperada.Length > 0 ? $"   La del anfitrión: {p.HuellaEsperada[..Math.Min(16, p.HuellaEsperada.Length)]}…" : "");
        var otros = v.Jugadores.Where(j => !j.EsGuardian).ToArray();
        _porJugador.Text = v.SoyAnfitrion && otros.Length > 0
            ? "Paridad de cada jugador: " + string.Join(", ", otros.Select(j => $"{j.Etiqueta} {(j.ParidadOk switch { true => "compatible", false => "NO compatible", null => "sin saber" })}"))
            : "";

        _diferencias.BeginUpdate();
        _diferencias.Items.Clear();
        foreach (var d in p.Diferencias)
        {
            var it = new ListViewItem(d.Bloquea ? "BLOQUEA" : "aviso") { ForeColor = d.Bloquea ? Colores.Problema : Color.FromArgb(0x80, 0x60, 0x00) };
            it.SubItems.Add(d.QueEs);
            it.SubItems.Add(d.Texto);
            it.SubItems.Add(d.ComoArreglarlo);
            _diferencias.Items.Add(it);
        }

        _diferencias.EndUpdate();
    }
}
