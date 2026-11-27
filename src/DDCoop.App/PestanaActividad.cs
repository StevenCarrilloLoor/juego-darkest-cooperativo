using DDCoop.App.Logica;

namespace DDCoop.App;

/// <summary>
/// Pestana ACTIVIDAD EN VIVO: para una persona que no sabe como funciona por dentro. Arriba, el indicador grande de
/// a quien le toca (con su color); debajo, UNA FILA POR JUGADOR con su nombre + etiqueta (J1..J4) y lo que hace ahora
/// mismo; y abajo, el relato en lenguaje llano de lo que ha ido pasando (acciones de cada jugador con el nombre del
/// heroe, ordenes de mazmorra del lider, reparaciones, quien esta cargando), lo ultimo arriba. Todo sale de las
/// lineas EVT del demonio (VistaDeLaSala): la ventana solo lo pinta.
/// </summary>
internal sealed class PestanaActividad : UserControl
{
    private readonly Panel _indicador = new() { Dock = DockStyle.Top, Height = 66, Padding = new Padding(16, 8, 8, 8) };
    private readonly Label _texto = new() { Dock = DockStyle.Fill, Font = Ui.Fuente(16f, negrita: true), ForeColor = Color.White, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
    private readonly ListView _ahora = Ui.Lista(("", 22), ("Jugador", 150), ("Qué está haciendo", 420));
    private readonly ListView _relato = Ui.Lista(("Hora", 74), ("", 20), ("Quién", 130), ("Qué ha pasado", 560));
    private int _actividadPintada = -1;
    private string _ahoraPintado = "";

    public PestanaActividad()
    {
        Dock = DockStyle.Fill;
        _indicador.Controls.Add(_texto);

        _ahora.Dock = DockStyle.None;
        _ahora.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
        _ahora.Height = 132;
        _ahora.FullRowSelect = true;
        var arriba = Ui.Columna(
            Ui.Etiqueta("Quién está haciendo qué", negrita: true),
            _ahora,
            Ui.Etiqueta("Lo que ha pasado (lo último arriba)", negrita: true));
        arriba.Dock = DockStyle.Top;

        Controls.Add(_relato);
        Controls.Add(arriba);
        Controls.Add(_indicador);
    }

    /// <summary>[Pruebas] El texto del relato, lo último arriba.</summary>
    internal IReadOnlyList<string> Relato => _relato.Items.Cast<ListViewItem>().Select(i => i.SubItems[3].Text).ToArray();

    /// <summary>[Pruebas] Lo que hace cada jugador ahora, «Ana (J1): en la mazmorra».</summary>
    internal IReadOnlyList<string> Ahora => _ahora.Items.Cast<ListViewItem>().Select(i => $"{i.SubItems[1].Text}: {i.SubItems[2].Text}").ToArray();

    public void Pintar(VistaDeLaSala v)
    {
        _texto.Text = v.Indicador;
        _indicador.BackColor = Colores.DelIndicador(v);

        var firmaAhora = string.Join("|", v.Jugadores.Where(j => j.Conectado).Select(j => $"{j.Id}:{v.QueHace(j)}"));
        if (firmaAhora != _ahoraPintado)
        {
            _ahoraPintado = firmaAhora;
            _ahora.BeginUpdate();
            _ahora.Items.Clear();
            foreach (var j in v.Jugadores.Where(j => j.Conectado))
            {
                var it = new ListViewItem("■") { ForeColor = Colores.De(j.Id), UseItemStyleForSubItems = false };
                it.SubItems.Add(j.Etiqueta);
                it.SubItems.Add(v.QueHace(j));
                _ahora.Items.Add(it);
            }

            _ahora.EndUpdate();
        }

        if (v.Actividad.Count != _actividadPintada)
        {
            _actividadPintada = v.Actividad.Count;
            _relato.BeginUpdate();
            _relato.Items.Clear();
            foreach (var a in v.Actividad.Reverse())
            {
                var color = a.Jugador.Length > 0 ? Colores.De(a.Jugador) : Colores.Neutro;
                var it = new ListViewItem(a.Hora.ToString("HH:mm:ss")) { UseItemStyleForSubItems = false };
                it.SubItems.Add("■", color, _relato.BackColor, _relato.Font);
                it.SubItems.Add(a.Jugador.Length > 0 ? v.EtiquetaDe(a.Jugador) : Icono(a.Clase));
                var sub = it.SubItems.Add(a.Texto);
                if (a.Clase == ClaseDeActividad.Problema) sub.ForeColor = Colores.Problema;
                _relato.Items.Add(it);
            }

            _relato.EndUpdate();
        }
    }

    private static string Icono(ClaseDeActividad clase) => clase switch
    {
        ClaseDeActividad.Sistema => "partida",
        ClaseDeActividad.Mazmorra => "grupo",
        ClaseDeActividad.Problema => "aviso",
        ClaseDeActividad.Carga => "carga",
        _ => "",
    };
}
