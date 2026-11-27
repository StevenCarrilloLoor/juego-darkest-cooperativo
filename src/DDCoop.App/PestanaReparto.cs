using DDCoop.App.Logica;

namespace DDCoop.App;

/// <summary>
/// Pestana REPARTO, tipo Baldur's Gate 3: una columna por jugador (con su color) y una ficha por heroe; el anfitrion
/// ARRASTRA cada ficha a la columna de quien lo va a llevar (o lo elige en el desplegable de la ficha) y aplica el
/// reparto, que el Guardian anota en el registro ordenado: todos ven el mismo. Aqui tambien el testigo de LIDER y
/// abrir, cerrar o reanudar la expedicion. Los demas ven lo mismo sin poder tocarlo.
/// </summary>
internal sealed class PestanaReparto : UserControl
{
    private readonly AppCooperativa _app;
    private readonly FlowLayoutPanel _columnas = new() { Dock = DockStyle.Fill, AutoScroll = true, WrapContents = false, Padding = new Padding(6), BackColor = Color.FromArgb(0xF4, 0xF4, 0xF6) };
    private readonly Label _confirmado = Ui.Parrafo("", 1000);
    private readonly Label _problemas = Ui.Parrafo("", 1000);
    private readonly Label _quien = Ui.Parrafo("", 1000);
    private readonly ComboBox _lider = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
    private readonly Button _equitativo;
    private readonly Button _todoMio;
    private readonly Button _aplicar;
    private readonly Button _pasarTestigo;
    private readonly Button _abrir;
    private readonly Button _cerrar;
    private readonly Button _reanudar;
    private PlanDeReparto? _plan;
    private VistaDeLaSala _ultima = VistaDeLaSala.Inicial;
    private string _firma = "";
    private string _firmaLider = "";
    private bool _sucio;
    private bool _editable;

    public PestanaReparto(AppCooperativa app)
    {
        _app = app;
        Dock = DockStyle.Fill;
        _equitativo = Ui.Boton("Repartir equitativo", (_, _) => Cambiar(p => p.RepartirEquitativo()));
        _todoMio = Ui.Boton("Todos para mí", (_, _) => Cambiar(p => p.TodoA(_ultima.Yo)));
        _aplicar = Ui.Boton("Aplicar reparto", (_, _) => Aplicar());
        _pasarTestigo = Ui.Boton("Pasar el testigo", (_, _) => PasarTestigo());
        _abrir = Ui.Boton("Abrir expedición", (_, _) => Ui.Decir(FindForm(), _app.Sesion.AbrirExpedicion()));
        _cerrar = Ui.Boton("Cerrar expedición", (_, _) => Ui.Decir(FindForm(), _app.Sesion.CerrarExpedicion()));
        _reanudar = Ui.Boton("Reanudar", (_, _) => Ui.Decir(FindForm(), _app.Sesion.ReanudarExpedicion()));

        var arriba = Ui.Columna(
            Ui.Parrafo("Arrastra cada héroe a la columna de quien lo vaya a llevar (o elígelo en su ficha), como en Baldur's Gate 3, y pulsa «Aplicar reparto». " +
                       "En combate, cada héroe lo decide su dueño; fuera de combate decide quien lleve el testigo de LÍDER. Solo el anfitrión reparte.", 1000),
            _quien);
        arriba.Dock = DockStyle.Top;
        var abajo = Ui.Columna(
            _confirmado, _problemas,
            Ui.Fila(_equitativo, _todoMio, _aplicar, new Label { Width = 24 }, Ui.Etiqueta("Líder:"), _lider, _pasarTestigo),
            Ui.Fila(_abrir, _cerrar, _reanudar));
        abajo.Dock = DockStyle.Bottom;
        Controls.Add(_columnas);
        Controls.Add(arriba);
        Controls.Add(abajo);
    }

    /// <summary>El borrador actual (las pruebas lo miran).</summary>
    internal PlanDeReparto? Plan => _plan;

    internal int Columnas => _columnas.Controls.Count;

    public void Pintar(VistaDeLaSala v)
    {
        _ultima = v;
        _editable = v.SoyAnfitrion && v.Fase == FaseDeSala.EnSala;
        var firma = string.Join(",", v.Jugadores.Select(j => $"{j.Id}:{j.Nombre}:{j.Conectado}")) + "|" + string.Join(",", v.Heroes.Select(h => $"{h.Id}:{h.Nombre}:{h.Rango}"))
                    + "|" + string.Join(",", v.Reparto.OrderBy(p => p.Key).Select(p => $"{p.Key}={p.Value}")) + "|" + _editable;
        if (firma != _firma || _plan is null)
        {
            var nuevo = PlanDeReparto.Desde(v);
            if (_sucio && _plan is not null)
            {
                foreach (var h in nuevo.Heroes)
                {
                    var d = _plan.DuenoDe(h.Id);
                    if (nuevo.Jugadores.Any(j => j.Id == d)) nuevo.Asignar(h.Id, d);
                }
            }

            _plan = nuevo;
            _firma = firma;
            Reconstruir();
        }

        _equitativo.Enabled = _todoMio.Enabled = _aplicar.Enabled = _editable && _plan.Heroes.Count > 0;
        _pasarTestigo.Enabled = _lider.Enabled = _editable;
        _abrir.Enabled = _editable && !v.ExpedicionAbierta && v.Reparto.Count > 0;
        _cerrar.Enabled = _editable && v.ExpedicionAbierta;
        _reanudar.Enabled = _editable && v.ExpedicionAbierta && v.Detenida.Length > 0;
        _quien.Text = v.Fase != FaseDeSala.EnSala ? "Entra en una partida para repartir." : _editable ? "Eres el anfitrión: tú repartes." : "Solo el anfitrión reparte: aquí ves lo que ha decidido.";

        _confirmado.Text = (v.Reparto.Count == 0
                               ? "Aún no hay reparto confirmado."
                               : "Reparto confirmado (lo ven todos): " + string.Join(",  ", v.Reparto.OrderBy(p => p.Key).Select(p => $"{v.NombreDeHeroe("H" + p.Key)} → {v.NombreDe(p.Value)}")))
                           + (_sucio && !_plan.IgualA(v.Reparto) ? "     ·  Tienes cambios SIN APLICAR." : "")
                           + (v.Lider.Length > 0 ? $"     ·  Testigo de líder: {v.NombreDe(v.Lider)}" : "");
        var problemas = _plan.Problemas().Concat(_plan.Avisos()).ToArray();
        _problemas.Text = _editable && problemas.Length > 0 ? string.Join("  ", problemas) : "";
        _problemas.ForeColor = _plan.Problemas().Count > 0 ? Colores.Problema : Color.FromArgb(0x80, 0x60, 0x00);

        var firmaLider = string.Join(",", v.Jugadores.Select(j => j.Id + j.Nombre)) + "|" + v.Lider;
        if (firmaLider != _firmaLider)
        {
            _firmaLider = firmaLider;
            _lider.Items.Clear();
            _lider.Items.Add(new OpcionLider("", "Nadie (cada juego navega por su cuenta)"));
            foreach (var j in v.Jugadores) _lider.Items.Add(new OpcionLider(j.Id, j.Etiqueta));
            _lider.SelectedItem = _lider.Items.Cast<OpcionLider>().FirstOrDefault(o => o.Id == v.Lider) ?? _lider.Items[0];
        }
    }

    private sealed record OpcionLider(string Id, string Texto)
    {
        public override string ToString() => Texto;
    }

    private void Cambiar(Action<PlanDeReparto> cambio)
    {
        if (_plan is null || !_editable) return;
        try
        {
            cambio(_plan);
        }
        catch (ArgumentException ex)
        {
            MessageBox.Show(FindForm(), ex.Message, "Reparto");
            return;
        }

        _sucio = true;
        Reconstruir();
        Pintar(_ultima);
    }

    private void Aplicar()
    {
        if (_plan is null) return;
        var r = _app.Sesion.FijarReparto(_plan);
        Ui.Decir(FindForm(), r, "Reparto");
        if (r.Hecha) _sucio = false;
    }

    private void PasarTestigo()
    {
        if (_lider.SelectedItem is OpcionLider o) Ui.Decir(FindForm(), _app.Sesion.FijarLider(o.Id), "Testigo de líder");
    }

    /// <summary>Rehace las columnas y las fichas desde el borrador.</summary>
    private void Reconstruir()
    {
        if (_plan is null) return;
        _columnas.SuspendLayout();
        foreach (Control c in _columnas.Controls) c.Dispose();
        _columnas.Controls.Clear();
        if (_plan.Heroes.Count == 0)
        {
            _columnas.Controls.Add(Ui.Parrafo("Aún no se sabe qué héroes van en la expedición: lo dice el juego del anfitrión cuando está en la mazmorra (con el juego de mentira, nada más crear la partida).", 700));
        }

        foreach (var j in _plan.Jugadores) _columnas.Controls.Add(ColumnaDe(j));
        _columnas.ResumeLayout();
    }

    private Control ColumnaDe(JugadorDelPlan j)
    {
        var color = Colores.De(j.Id);
        var columna = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown, WrapContents = false, Width = 236, Height = 430, Margin = new Padding(6), Padding = new Padding(6),
            BackColor = Color.White, AllowDrop = _editable, AutoScroll = true, Tag = j.Id,
        };
        var cabecera = new Label
        {
            Text = j.Etiqueta + (j.Id == _plan!.Guardian ? "  · anfitrión" : "") + (j.Conectado ? "" : "  · desconectado"),
            AutoSize = false, Width = 218, Height = 34, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(8, 0, 0, 0),
            BackColor = color, ForeColor = Color.White, Font = Ui.Fuente(10.5f, negrita: true), Margin = new Padding(0, 0, 0, 8),
        };
        columna.Controls.Add(cabecera);
        foreach (var h in _plan.HeroesDe(j.Id)) columna.Controls.Add(FichaDe(h, color));
        if (_plan.HeroesDe(j.Id).Count == 0)
            columna.Controls.Add(new Label { Text = _editable ? "Suelta aquí un héroe" : "Sin héroes", AutoSize = false, Width = 218, Height = 40, ForeColor = Color.Gray, TextAlign = ContentAlignment.MiddleCenter });
        columna.DragEnter += (_, e) =>
        {
            if (_editable && LeerHeroe(e.Data) is not null) e.Effect = DragDropEffects.Move;
        };
        columna.DragDrop += (_, e) =>
        {
            if (LeerHeroe(e.Data) is { } id) BeginInvoke(new Action(() => Cambiar(p => p.Asignar(id, j.Id))));
        };
        return columna;
    }

    private Control FichaDe(HeroeDelPlan h, Color color)
    {
        var ficha = new Panel { Width = 218, Height = 92, BackColor = Colores.Suave(color), Margin = new Padding(0, 0, 0, 8), Cursor = _editable ? Cursors.SizeAll : Cursors.Default, Tag = h.Id };
        var franja = new Panel { Dock = DockStyle.Left, Width = 6, BackColor = color };
        var nombre = new Label { Text = h.Etiqueta, Location = new Point(14, 6), AutoSize = true, Font = Ui.Fuente(10.5f, negrita: true), BackColor = Color.Transparent };
        var detalle = new Label { Text = h.Detalle, Location = new Point(14, 28), AutoSize = true, ForeColor = Color.FromArgb(0x50, 0x50, 0x50), BackColor = Color.Transparent };
        var lleva = new Label { Text = "Lo lleva:", Location = new Point(14, 59), AutoSize = true, BackColor = Color.Transparent };
        var quien = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(76, 55), Width = 132, Enabled = _editable };
        foreach (var j in _plan!.Jugadores) quien.Items.Add(new OpcionLider(j.Id, j.Etiqueta));
        quien.SelectedItem = quien.Items.Cast<OpcionLider>().FirstOrDefault(o => o.Id == _plan.DuenoDe(h.Id));
        quien.SelectionChangeCommitted += (_, _) =>
        {
            if (quien.SelectedItem is OpcionLider o) BeginInvoke(new Action(() => Cambiar(p => p.Asignar(h.Id, o.Id))));
        };
        ficha.Controls.AddRange([franja, nombre, detalle, lleva, quien]);
        foreach (var c in new Control[] { ficha, nombre, detalle, lleva, franja })
        {
            c.MouseDown += (_, e) =>
            {
                if (_editable && e.Button == MouseButtons.Left) ficha.DoDragDrop(PrefijoDeArrastre + h.Id.ToString(System.Globalization.CultureInfo.InvariantCulture), DragDropEffects.Move);
            };
        }

        return ficha;
    }

    private const string PrefijoDeArrastre = "ddcoop-heroe:";

    /// <summary>El id de heroe que se esta arrastrando (texto «ddcoop-heroe:N»), o null.</summary>
    private static int? LeerHeroe(IDataObject? datos) =>
        datos?.GetData(DataFormats.UnicodeText) is string s && s.StartsWith(PrefijoDeArrastre, StringComparison.Ordinal)
        && int.TryParse(s.AsSpan(PrefijoDeArrastre.Length), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var id)
            ? id
            : null;
}