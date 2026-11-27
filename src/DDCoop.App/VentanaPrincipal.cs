using DDCoop.App.Logica;

namespace DDCoop.App;

/// <summary>
/// LA VENTANA de la App (compañera del juego, no dentro de el): seis pestanas (Sala, Paridad, Reparto, Expedicion,
/// Campana, Diagnostico), una barra de estado con el indicador de turno y la superposicion. Se pinta SOLO con la
/// <see cref="VistaDeLaSala"/> que publica la sesion: los cambios llegan en hilos del sistema y se juntan en un solo
/// repintado en el hilo de la ventana. Al cerrar, sale de la partida de forma ordenada (nunca mata un demonio).
/// </summary>
internal sealed class VentanaPrincipal : Form
{
    private readonly AppCooperativa _app;
    private readonly TabControl _pestanas = new() { Dock = DockStyle.Fill };
    private readonly ToolStripStatusLabel _fase = new() { BorderSides = ToolStripStatusLabelBorderSides.Right };
    private readonly ToolStripStatusLabel _indicador = new() { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
    private readonly Superposicion _superposicion = new();
    private readonly GestorDeDescubrimiento _descubrimiento = new();

    /// <summary>[H5b] Cada medio segundo, la superposicion se pega a la ventana del juego real (si la hay).</summary>
    private readonly System.Windows.Forms.Timer _seguirAlJuego = new() { Interval = 500 };

    private bool _ocultaPorElJuego;
    private int _repintadoPendiente;
    private bool _cerrando;

    public VentanaPrincipal(AppCooperativa app)
    {
        _app = app;
        Text = "Cooperativo DD1 · Darkest Dungeon en compañía";
        Size = new Size(1120, 760);
        MinimumSize = new Size(900, 600);
        StartPosition = FormStartPosition.CenterScreen;
        Sala = new PestanaSala(app, _descubrimiento);
        Paridad = new PestanaParidad(app);
        Reparto = new PestanaReparto(app);
        Expedicion = new PestanaExpedicion(app, MostrarSuperposicion);
        Actividad = new PestanaActividad();
        Campana = new PestanaCampana(app);
        Diagnostico = new PestanaDiagnostico(app);
        foreach (var (titulo, control) in new (string, Control)[]
                 {
                     ("Sala", Sala), ("Paridad", Paridad), ("Reparto", Reparto), ("Expedición", Expedicion), ("Actividad", Actividad), ("Campaña", Campana), ("Diagnóstico", Diagnostico),
                 })
        {
            var pagina = new TabPage(titulo) { Padding = new Padding(6), UseVisualStyleBackColor = true };
            pagina.Controls.Add(control);
            _pestanas.TabPages.Add(pagina);
        }

        var barra = new StatusStrip();
        barra.Items.AddRange([_fase, _indicador]);
        Controls.Add(_pestanas);
        Controls.Add(barra);
        app.Sesion.AlCambiar += AlCambiarLaVista;
        foreach (var a in app.Amigos) a.Sesion.AlCambiar += AlCambiarLaVista;
        _seguirAlJuego.Tick += (_, _) => SeguirAlJuego();
        _seguirAlJuego.Start();
        PintarAhora(app.Sesion.Vista);
    }

    /// <summary>[H5b] Pega la superposicion a la ventana del juego real (arriba a la derecha) y la sigue si se mueve; si el
    /// juego esta minimizado o reiniciandose, la esconde hasta que vuelva. Sin juego real no hace nada.</summary>
    internal void SeguirAlJuego()
    {
        var v = _app.Sesion.Vista;
        if (v.PidDelJuego is not { } pid || v.JuegoReal is EstadoDelJuego.Ninguno or EstadoDelJuego.Cerrado or EstadoDelJuego.NoSePudo) return;
        if (!_superposicion.Visible && !_ocultaPorElJuego) return;
        var area = VentanaDeJuego.AreaDeJuego(pid);
        if (area is null)
        {
            if (_superposicion.Visible)
            {
                _superposicion.Hide();
                _ocultaPorElJuego = true;
            }

            return;
        }

        _superposicion.Seguir(area);
        if (_ocultaPorElJuego)
        {
            _ocultaPorElJuego = false;
            if (!SinActivar) _superposicion.Show();
        }
    }

    internal AppCooperativa App => _app;

    internal PestanaSala Sala { get; }
    internal PestanaParidad Paridad { get; }
    internal PestanaReparto Reparto { get; }
    internal PestanaExpedicion Expedicion { get; }
    internal PestanaActividad Actividad { get; }
    internal PestanaCampana Campana { get; }
    internal PestanaDiagnostico Diagnostico { get; }
    internal Superposicion LaSuperposicion => _superposicion;
    internal TabControl Pestanas => _pestanas;

    /// <summary>[Pruebas] Mostrarse sin coger el foco (para hacer capturas sin molestar a quien usa el PC).</summary>
    internal bool SinActivar;

    /// <summary>[Pruebas] Cerrar la ventana SIN salir de la partida (la App sigue con su demonio).</summary>
    internal bool CerrarSinSalir;

    protected override bool ShowWithoutActivation => SinActivar;

    /// <summary>Pinta YA con una vista (en el hilo de la ventana).</summary>
    internal void PintarAhora(VistaDeLaSala v)
    {
        Sala.Pintar(v);
        Paridad.Pintar(v);
        Reparto.Pintar(v);
        Expedicion.Pintar(v);
        Actividad.Pintar(v);
        Campana.Pintar(v);
        Diagnostico.Pintar(v);
        _superposicion.Pintar(v);

        // El anuncio por la red se apaga en pruebas (como la superposicion) y solo se enciende mientras la sala
        // esta abierta (lo decide GestorDeDescubrimiento.DebeAnunciar: para al embarcar o cerrar).
        _descubrimiento.Activo = !SinActivar;
        _descubrimiento.VersionMod = v.HuellaPropia.Length >= 8 ? v.HuellaPropia[..8] : v.HuellaPropia;
        _descubrimiento.AlCambiarVista(v, _app.Config.Nombre, _app.Config.NombrePartida, _app.Sesion.Plan?.MaxJugadores ?? _app.Config.MaxJugadores);
        _fase.Text = v.Fase switch
        {
            FaseDeSala.SinDemonio => "Sin partida",
            FaseDeSala.Arrancando => "Arrancando",
            FaseDeSala.Buscando => "Buscando",
            FaseDeSala.EnSala => v.SoyAnfitrion ? $"Anfitrión ({v.Jugadores.Count(j => j.Conectado)}/{_app.Sesion.Plan?.MaxJugadores ?? 4})" : $"Dentro como {v.Yo}",
            FaseDeSala.Rechazado => "Rechazado",
            FaseDeSala.Terminado => "Partida cerrada",
            _ => "",
        };
        _indicador.Text = v.Indicador;
        _indicador.ForeColor = Colores.DelIndicador(v) == Colores.Neutro ? Color.Black : Colores.DelIndicador(v);
        var enPartida = v.Fase is FaseDeSala.EnSala && (v.ExpedicionAbierta || v.Turno is not null);
        if (_app.Config.Superposicion && enPartida && !_superposicion.Visible && !_ocultaPorElJuego && IsHandleCreated && !SinActivar)
        {
            _superposicion.Show();
            SeguirAlJuego();
        }
        else if (v.Fase is FaseDeSala.SinDemonio or FaseDeSala.Terminado && (_superposicion.Visible || _ocultaPorElJuego))
        {
            _superposicion.Hide();
            _ocultaPorElJuego = false;
        }
    }

    private void MostrarSuperposicion(bool si)
    {
        if (si) _superposicion.Show();
        else _superposicion.Hide();
    }

    private void AlCambiarLaVista(VistaDeLaSala _)
    {
        if (_cerrando || !IsHandleCreated) return;
        // Se juntan los cambios: como mucho un repintado pendiente a la vez.
        if (Interlocked.Exchange(ref _repintadoPendiente, 1) == 1) return;
        try
        {
            BeginInvoke(new Action(() =>
            {
                Interlocked.Exchange(ref _repintadoPendiente, 0);
                if (!_cerrando) PintarAhora(_app.Sesion.Vista);
            }));
        }
        catch (InvalidOperationException)
        {
            Interlocked.Exchange(ref _repintadoPendiente, 0);
        }
    }

    protected override async void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        if (_cerrando || CerrarSinSalir || !_app.Sesion.EnMarcha && _app.Amigos.Count == 0)
        {
            _cerrando = true;
            _app.GuardarConfig();
            return;
        }

        // Primero se sale de la partida (ADIOS a los demas); despues se cierra la ventana.
        e.Cancel = true;
        _cerrando = true;
        Text = "Cooperativo DD1 · saliendo de la partida…";
        await _app.SalirAsync(TimeSpan.FromSeconds(30));
        _app.GuardarConfig();
        Close();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _app.Sesion.AlCambiar -= AlCambiarLaVista;
            _seguirAlJuego.Dispose();
            _superposicion.Dispose();
            _descubrimiento.Dispose();
        }

        base.Dispose(disposing);
    }
}
