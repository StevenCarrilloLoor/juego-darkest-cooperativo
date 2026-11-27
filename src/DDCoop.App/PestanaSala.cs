using DDCoop.App.Logica;

namespace DDCoop.App;

/// <summary>Pestana SALA: quien eres, que juego, crear (adaptador y puerto) o unirse, y la tabla de jugadores.</summary>
internal sealed class PestanaSala : UserControl
{
    private readonly AppCooperativa _app;
    private readonly GestorDeDescubrimiento _descubrimiento;
    private readonly TextBox _nombre = Ui.Texto(220);
    private readonly RadioButton _sinJuego = new() { Text = "Sin juego: sala, paridad y partida compartida", AutoSize = true };
    private readonly RadioButton _doble = new() { Text = "Juego de mentira (pruebas: no es Darkest; sirve para probar la App y el reparto)", AutoSize = true };
    private readonly RadioButton _real = new() { Text = "Juego real: la App abre tu Darkest Dungeon (sin Steam, en una copia aparte) con el mod dentro", AutoSize = true };
    private readonly TextBox _carpetaJuego = Ui.Texto(420);
    private readonly ComboBox _adaptador = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 360 };
    private readonly NumericUpDown _puerto = new() { Minimum = 1, Maximum = 65535, Value = Puertos.PorDefecto, Width = 80 };
    private readonly NumericUpDown _maxJugadores = new() { Minimum = 2, Maximum = 4, Value = 4, Width = 50 };
    private readonly TextBox _nombrePartida = Ui.Texto(220);
    private readonly Label _consejo = Ui.Parrafo("", 420);
    private readonly TextBox _direccion = Ui.Texto(200);
    private readonly Label _compartir = Ui.Etiqueta("", negrita: true);
    private readonly Label _compartirCodigo = Ui.Etiqueta("", negrita: true);
    private readonly Button _copiar;
    private readonly Button _crear;
    private readonly Button _unirse;
    private readonly Button _salir;
    private readonly Button _amigo;
    private readonly CheckBox _jugarSola = new() { Text = "Jugar sola mis turnos (juego de mentira)", AutoSize = true };
    private readonly Label _estado = Ui.Etiqueta("", negrita: true);
    private readonly ListView _jugadores = Ui.Lista(("", 22), ("Jugador", 54), ("Nombre", 100), ("Dónde está", 128), ("Paridad", 76), ("Latencia", 58), ("", 70));
    private readonly CheckBox _buscarRed = new() { Text = "Buscar partidas en la red local", AutoSize = true };
    private readonly ListView _partidas = Ui.Lista(("Partida", 240), ("Jugadores", 70), ("Dirección", 150));
    private readonly Button _unirseElegida;
    private readonly Button _copiarCodigo;
    private readonly System.Windows.Forms.Timer _refrescoRed = new() { Interval = 1000 };

    public PestanaSala(AppCooperativa app, GestorDeDescubrimiento descubrimiento)
    {
        _app = app;
        _descubrimiento = descubrimiento;
        Dock = DockStyle.Fill;
        AutoScroll = true;
        _copiar = Ui.Boton("Copiar", (_, _) => Copiar());
        _copiarCodigo = Ui.Boton("Copiar código", (_, _) => CopiarCodigo());
        _crear = Ui.Boton("Crear partida", (_, _) => Crear());
        _unirse = Ui.Boton("Unirse", (_, _) => Unirse());
        _unirseElegida = Ui.Boton("Unirse a la elegida", (_, _) => UnirseAElegida());
        _salir = Ui.Boton("Salir de la partida", async (_, _) => await SalirAsync());
        _amigo = Ui.Boton("Añadir amigo simulado", (_, _) => Ui.Decir(FindForm(), _app.AnadirAmigoSimulado()));
        _jugarSola.CheckedChanged += (_, _) => _app.JugarSola(_jugarSola.Checked, comoLider: true);

        _nombre.Text = app.Config.Nombre;
        _nombre.TextChanged += (_, _) => app.Config.Nombre = _nombre.Text.Trim();
        _sinJuego.Checked = app.Config.Juego == JuegoDeLaSala.SinJuego;
        _doble.Checked = app.Config.Juego == JuegoDeLaSala.Doble;
        _real.Checked = app.Config.Juego == JuegoDeLaSala.Real;
        void ElegirJuego() => app.Config.Juego = _doble.Checked ? JuegoDeLaSala.Doble : _real.Checked ? JuegoDeLaSala.Real : JuegoDeLaSala.SinJuego;
        _sinJuego.CheckedChanged += (_, _) => ElegirJuego();
        _doble.CheckedChanged += (_, _) => ElegirJuego();
        _real.CheckedChanged += (_, _) => ElegirJuego();
        _carpetaJuego.Text = app.Config.CarpetaJuego;
        _carpetaJuego.TextChanged += (_, _) => app.Config.CarpetaJuego = _carpetaJuego.Text.Trim();
        _puerto.Value = Math.Clamp(app.Config.Puerto, 1, 65535);
        _maxJugadores.Value = Math.Clamp(app.Config.MaxJugadores, 2, 4);
        _maxJugadores.ValueChanged += (_, _) => app.Config.MaxJugadores = (int)_maxJugadores.Value;
        _nombrePartida.Text = app.Config.NombrePartida;
        _nombrePartida.TextChanged += (_, _) => app.Config.NombrePartida = _nombrePartida.Text.Trim();
        _direccion.Text = app.Config.UltimoAnfitrion;
        _adaptador.SelectedIndexChanged += (_, _) =>
        {
            _consejo.Text = Adaptadores.Consejo(_adaptador.SelectedItem as AdaptadorDeRed);
            if (_adaptador.SelectedItem is AdaptadorDeRed a) app.Config.Adaptador = a.Nombre;
        };
        CargarAdaptadores();

        var tu = Ui.Grupo("Tú", Ui.Columna(
            Ui.Fila(Ui.Etiqueta("Tu nombre:"), _nombre, new Label { Width = 24 },
                Ui.Boton("Abrir la carpeta de datos de esta App", (_, _) => Ui.AbrirCarpeta(app.Carpetas.Base)))));
        var juego = Ui.Grupo("Juego", Ui.Columna(_sinJuego, _doble, _real,
            Ui.Fila(Ui.Etiqueta("Carpeta de Darkest Dungeon (solo se lee; vacía = buscarla en Steam):"), _carpetaJuego,
                Ui.Boton("…", (_, _) => ElegirCarpeta(_carpetaJuego)),
                Ui.Boton("Comprobar el juego real", (_, _) => ComprobarJuegoReal()))));
        var crear = Ui.Grupo("Crear partida (eres el anfitrión)", Ui.Columna(
            Ui.Fila(Ui.Etiqueta("Adaptador:"), _adaptador, Ui.Boton("Actualizar", (_, _) => CargarAdaptadores())),
            _consejo,
            Ui.Fila(Ui.Etiqueta("Puerto TCP:"), _puerto, Ui.Etiqueta("Jugadores:"), _maxJugadores),
            Ui.Fila(Ui.Etiqueta("Nombre de la partida:"), _nombrePartida),
            Ui.Fila(_crear),
            Ui.Fila(_compartir, _copiar),
            Ui.Fila(_compartirCodigo, _copiarCodigo)));
        _partidas.Dock = DockStyle.None;
        _partidas.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
        _partidas.Height = 96;
        _partidas.FullRowSelect = true;
        _partidas.DoubleClick += (_, _) => UnirseAElegida();
        _buscarRed.CheckedChanged += (_, _) => BuscarRed(_buscarRed.Checked);
        _refrescoRed.Tick += (_, _) => RefrescarPartidas();

        var unirse = Ui.Grupo("Unirse a un amigo", Ui.Columna(
            Ui.Etiqueta("1) Conectar por IP o código", negrita: true),
            Ui.Fila(Ui.Etiqueta("Dirección (ip:puerto) o código:"), _direccion, _unirse),
            Ui.Parrafo("Te la pasa el anfitrión: la de su adaptador de ZeroTier y su puerto (por ejemplo 10.147.17.5:34333), o el código corto que aparece al crear la partida.", 360),
            Ui.Etiqueta("2) Buscar en la red local", negrita: true),
            Ui.Fila(_buscarRed, _unirseElegida),
            _partidas,
            Ui.Parrafo("El anfitrión anuncia su partida por la red (LAN o ZeroTier) mientras la sala está abierta. Elige una y pulsa «Unirse a la elegida».", 360)));

        // Izquierda: crear. Derecha: unirse y, debajo, la tabla de jugadores (asi cabe todo sin desplazarse).
        _jugadores.Dock = DockStyle.None;
        _jugadores.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
        _jugadores.Height = 150;
        var derecha = Ui.Columna(unirse, Ui.Etiqueta("Jugadores en la partida", negrita: true), _jugadores);
        derecha.Dock = DockStyle.Fill;
        var dos = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Dock = DockStyle.Top };
        dos.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52));
        dos.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48));
        dos.Controls.Add(crear, 0, 0);
        dos.Controls.Add(derecha, 1, 0);

        _copiar.Visible = _copiarCodigo.Visible = false;
        _unirseElegida.Enabled = false;
        var todo = Ui.Columna(tu, juego, dos, Ui.Fila(_salir, _amigo, _jugarSola), _estado);
        todo.Dock = DockStyle.Top;
        Controls.Add(todo);
    }

    /// <summary>Nombres de la tabla de jugadores, en orden (las pruebas lo miran).</summary>
    internal IReadOnlyList<string> NombresEnLaTabla => _jugadores.Items.Cast<ListViewItem>().Select(i => i.SubItems[2].Text).ToArray();

    internal string Compartir => _compartir.Text;

    public void Pintar(VistaDeLaSala v)
    {
        var dentro = v.Fase is FaseDeSala.Arrancando or FaseDeSala.Buscando or FaseDeSala.EnSala || _app.Sesion.EnMarcha;
        _crear.Enabled = _unirse.Enabled = !dentro;
        _salir.Enabled = dentro;
        _sinJuego.Enabled = _doble.Enabled = _real.Enabled = !dentro;
        var esDoble = _app.Sesion.Plan is { Juego: JuegoDeLaSala.Doble };
        _amigo.Visible = _jugarSola.Visible = esDoble || _doble.Checked;
        _amigo.Enabled = esDoble && v.SoyAnfitrion && v.Escuchando.Length > 0;

        _estado.Text = Textos.FaseDeLaSala(v); // [D9] antes aqui, con «Arrancando el demonio…»
        _estado.ForeColor = v.Fase == FaseDeSala.Rechazado ? Colores.Problema : Color.Black;

        var compartir = v.SoyAnfitrion && v.Escuchando.Length > 0 && v.Fase == FaseDeSala.EnSala;
        _compartir.Text = compartir ? "Pásales a tus amigos: " + v.Escuchando : "";
        _copiar.Visible = compartir;
        var codigo = compartir ? CodigoCorto.Empaquetar(v.Escuchando) : null;
        _compartirCodigo.Text = codigo is not null ? "o este código corto: " + codigo : "";
        _copiarCodigo.Visible = codigo is not null;

        // El descubrimiento solo tiene sentido como invitado que aún no está dentro.
        _buscarRed.Enabled = !dentro;
        if (dentro && _buscarRed.Checked) _buscarRed.Checked = false; // dispara BuscarRed(false)
        _unirseElegida.Enabled = !dentro && _partidas.Items.Count > 0;

        _jugadores.BeginUpdate();
        _jugadores.Items.Clear();
        foreach (var j in v.Jugadores)
        {
            var color = Colores.De(j.Id);
            var it = new ListViewItem("■") { ForeColor = color, UseItemStyleForSubItems = false };
            it.SubItems.Add(j.Id);
            it.SubItems.Add(j.Nombre);
            it.SubItems.Add(!j.Conectado ? "desconectado" : j.Donde.Length > 0 ? Textos.DondeEsta(j.Donde) : "conectado");
            it.SubItems.Add(j.EsGuardian ? "referencia" : Textos.SiNo(j.ParidadOk));
            it.SubItems.Add(j.RttMs is { } rtt && !j.EsYo ? $"{rtt} ms" : "");
            it.SubItems.Add(j.EsYo && j.EsGuardian ? "tú, anf." : j.EsYo ? "tú" : j.EsGuardian ? "anfitrión" : "");
            _jugadores.Items.Add(it);
        }

        _jugadores.EndUpdate();
    }

    private void CargarAdaptadores()
    {
        var lista = Adaptadores.Listar();
        _adaptador.Items.Clear();
        foreach (var a in lista) _adaptador.Items.Add(a);
        var preferido = lista.FirstOrDefault(a => a.Nombre == _app.Config.Adaptador) ?? Adaptadores.Recomendado(lista);
        if (preferido is not null) _adaptador.SelectedItem = preferido;
    }

    private void Crear()
    {
        if (_adaptador.SelectedItem is not AdaptadorDeRed a)
        {
            MessageBox.Show(FindForm(), "Elige un adaptador de red.", "Cooperativo DD1");
            return;
        }

        if (_app.Config.Juego == JuegoDeLaSala.SinJuego && !_app.HayCampanaImportada &&
            MessageBox.Show(FindForm(), "Aún no has importado ninguna campaña (pestaña Campaña): la partida se creará sin campaña y los demás no recibirán nada.\n\n¿Crearla igualmente?",
                "Cooperativo DD1", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;
        if (!a.EsZeroTier && !a.EsBucle &&
            MessageBox.Show(FindForm(), Adaptadores.Consejo(a) + "\n\nAl escuchar fuera de este PC, Windows puede preguntar por el cortafuegos: la App no lo toca.\n\n¿Crear la partida igualmente?",
                "Cooperativo DD1", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;
        Ui.Decir(FindForm(), _app.Crear(a.Ipv4, (int)_puerto.Value));
    }

    private void Unirse()
    {
        var dir = CodigoCorto.ADireccion(_direccion.Text);
        if (dir is null)
        {
            MessageBox.Show(FindForm(), "No reconozco eso como una dirección ip:puerto ni como un código corto. Escribe por ejemplo 10.147.17.5:34333, o el código que te pasó el anfitrión.", "Cooperativo DD1");
            return;
        }

        Ui.Decir(FindForm(), _app.Unirse(dir));
    }

    private void UnirseAElegida()
    {
        if (_partidas.SelectedItems.Count == 0 || _partidas.SelectedItems[0].Tag is not string dir)
        {
            MessageBox.Show(FindForm(), "Elige una partida de la lista.", "Cooperativo DD1");
            return;
        }

        _buscarRed.Checked = false; // deja de buscar al unirse
        Ui.Decir(FindForm(), _app.Unirse(dir));
    }

    private void BuscarRed(bool si)
    {
        try
        {
            _descubrimiento.Buscar(si);
        }
        catch (System.Net.Sockets.SocketException ex)
        {
            MessageBox.Show(FindForm(), $"No se pudo empezar a buscar en la red (¿otro programa usa el puerto UDP {Descubrimiento.PuertoDescubrimiento}?): {ex.Message}", "Cooperativo DD1");
            _buscarRed.Checked = false;
            return;
        }

        if (si)
        {
            _refrescoRed.Start();
            RefrescarPartidas();
        }
        else
        {
            _refrescoRed.Stop();
            _partidas.Items.Clear();
            _unirseElegida.Enabled = false;
        }
    }

    private void RefrescarPartidas()
    {
        var sel = _partidas.SelectedItems.Count > 0 ? _partidas.SelectedItems[0].Tag as string : null;
        _partidas.BeginUpdate();
        _partidas.Items.Clear();
        foreach (var p in _descubrimiento.Partidas())
        {
            var it = new ListViewItem(p.NombrePartida.Length > 0 ? p.NombrePartida : "Partida de " + (p.NombreAnfitrion.Length > 0 ? p.NombreAnfitrion : "?")) { Tag = p.Direccion };
            it.SubItems.Add(p.MaxJugadores > 0 ? $"{p.Jugadores}/{p.MaxJugadores}" + (p.Llena ? " (llena)" : "") : p.Jugadores.ToString());
            it.SubItems.Add(p.Direccion);
            if (p.Direccion == sel) it.Selected = true;
            _partidas.Items.Add(it);
        }

        _partidas.EndUpdate();
        _unirseElegida.Enabled = _partidas.Items.Count > 0 && !_app.Sesion.EnMarcha;
    }

    private void CopiarCodigo()
    {
        try
        {
            if (CodigoCorto.Empaquetar(_app.Sesion.Vista.Escuchando) is { } c) Clipboard.SetText(c);
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
        }
    }

    private async Task SalirAsync()
    {
        _salir.Enabled = false;
        _jugarSola.Checked = false;
        var ok = await _app.SalirAsync(TimeSpan.FromSeconds(30));
        if (!ok) MessageBox.Show(FindForm(), "Algún demonio no terminó en 30 s. Se ha dejado (la App nunca mata procesos); termina solo al cerrar la App.", "Cooperativo DD1");
    }

    private void Copiar()
    {
        try
        {
            Clipboard.SetText(_app.Sesion.Vista.Escuchando);
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
        }
    }

    /// <summary>[H5b] Mira (sin crear nada) si el juego real esta listo y lo dice en llano: que falta y como arreglarlo.</summary>
    private void ComprobarJuegoReal()
    {
        var r = _app.ComprobarJuego();
        MessageBox.Show(FindForm(), r.Listo ? r.Resumen : "Antes de jugar con el juego real:\n\n• " + string.Join("\n\n• ", r.Problemas), "Cooperativo DD1 · juego real",
            MessageBoxButtons.OK, r.Listo ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
    }

    private void ElegirCarpeta(TextBox destino)
    {
        using var d = new FolderBrowserDialog { Description = "Carpeta del juego (solo se lee: dlc\\ y mods\\)", UseDescriptionForTitle = true };
        if (d.ShowDialog(FindForm()) == DialogResult.OK) destino.Text = d.SelectedPath;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _refrescoRed.Dispose();
            _descubrimiento.Buscar(false); // deja de escuchar (el gestor lo cierra; aquí solo nos aseguramos)
        }

        base.Dispose(disposing);
    }
}
