using DDCoop.App.Logica;

namespace DDCoop.App;

/// <summary>Pestana CAMPANA: importar una campana de Steam a la partida cooperativa, SIEMPRE COMO COPIA. La campana
/// original solo se lee; lo que hubiera en la partida cooperativa se aparta a los respaldos; nada vuelve a Steam.</summary>
internal sealed class PestanaCampana : UserControl
{
    private readonly AppCooperativa _app;
    private readonly TextBox _userdata = Ui.Texto(520);
    private readonly ListView _campanas = Ui.Lista(("Ranura", 90), ("Cuenta", 110), ("Ficheros", 70), ("KB", 70), ("Último cambio", 130), ("¿Partida?", 70), ("Ruta", 420));
    private readonly Label _destino = Ui.Parrafo("", 1000);
    private readonly Label _resultado = Ui.Parrafo("", 1000);
    private readonly Button _importar;

    public PestanaCampana(AppCooperativa app)
    {
        _app = app;
        Dock = DockStyle.Fill;
        _userdata.Text = app.Config.CarpetaUserdata;
        _importar = Ui.Boton("Importar una COPIA de la campaña elegida", (_, _) => Importar());
        var arriba = Ui.Columna(
            Ui.Parrafo("La partida cooperativa es una COPIA: la campaña de Steam solo se LEE, nunca se escribe. Si en la partida cooperativa ya había algo, " +
                       "se aparta a los respaldos (no se borra nada). Cierra el juego y Steam antes de importar. Con muchos mods, primero hay que pasar la " +
                       "puerta X-4 (probar la copia con mods), que decide el dueño.", 1000),
            Ui.Fila(Ui.Etiqueta("Carpeta userdata de Steam:"), _userdata,
                Ui.Boton("Detectar", (_, _) => Detectar()),
                Ui.Boton("Elegir…", (_, _) => Elegir()),
                Ui.Boton("Buscar campañas", (_, _) => Buscar())));
        arriba.Dock = DockStyle.Top;
        var abajo = Ui.Columna(_destino, Ui.Fila(_importar, Ui.Boton("Abrir la carpeta de la partida", (_, _) => Ui.AbrirCarpeta(_app.Carpetas.Perfil))), _resultado);
        abajo.Dock = DockStyle.Bottom;
        Controls.Add(_campanas);
        Controls.Add(arriba);
        Controls.Add(abajo);
    }

    public void Pintar(VistaDeLaSala v)
    {
        _destino.Text = $"Destino (partida cooperativa): {_app.Carpetas.Perfil}   ·   " +
                        (_app.HayCampanaImportada ? "ya hay una campaña importada." : "aún no hay ninguna campaña importada.");
        _importar.Enabled = !_app.Sesion.EnMarcha && _campanas.SelectedItems.Count == 1;
    }

    private void Detectar()
    {
        var d = ImportadorDeCampana.CarpetaUserdataDeSteam();
        if (d is null) MessageBox.Show(FindForm(), "No encuentro la carpeta userdata de Steam. Elígela a mano.", "Campaña");
        else _userdata.Text = d;
    }

    private void Elegir()
    {
        using var dialogo = new FolderBrowserDialog { Description = "Carpeta userdata de Steam (solo se lee)", UseDescriptionForTitle = true };
        if (dialogo.ShowDialog(FindForm()) == DialogResult.OK) _userdata.Text = dialogo.SelectedPath;
    }

    private void Buscar()
    {
        _app.Config.CarpetaUserdata = _userdata.Text.Trim();
        _app.GuardarConfig();
        _campanas.BeginUpdate();
        _campanas.Items.Clear();
        foreach (var c in ImportadorDeCampana.Buscar(_userdata.Text.Trim()))
        {
            var it = new ListViewItem(c.Ranura) { Tag = c };
            it.SubItems.Add(c.Cuenta);
            it.SubItems.Add(c.Ficheros.ToString(System.Globalization.CultureInfo.CurrentCulture));
            it.SubItems.Add((c.Bytes / 1024).ToString(System.Globalization.CultureInfo.CurrentCulture));
            it.SubItems.Add(c.UltimoCambio.ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.CurrentCulture));
            it.SubItems.Add(c.TienePartida ? "sí" : "no");
            it.SubItems.Add(c.Ruta);
            _campanas.Items.Add(it);
        }

        _campanas.EndUpdate();
        _resultado.Text = _campanas.Items.Count == 0 ? "No hay campañas de Darkest Dungeon en esa carpeta." : "Elige una y pulsa Importar.";
        _campanas.SelectedIndexChanged -= AlElegir;
        _campanas.SelectedIndexChanged += AlElegir;
    }

    private void AlElegir(object? sender, EventArgs e) => _importar.Enabled = !_app.Sesion.EnMarcha && _campanas.SelectedItems.Count == 1;

    private void Importar()
    {
        if (_campanas.SelectedItems.Count != 1 || _campanas.SelectedItems[0].Tag is not CampanaEncontrada c) return;
        if (MessageBox.Show(FindForm(), $"Se COPIARÁ\n  {c.Ruta}\na la partida cooperativa\n  {_app.Carpetas.Perfil}\n\nLa campaña original no se toca. ¿Seguir?",
                "Importar campaña", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;
        Cursor = Cursors.WaitCursor;
        try
        {
            var r = _app.ImportarCampana(c.Ruta);
            _resultado.Text = r.Detalle;
            _resultado.ForeColor = r.Ok ? Colores.Bien : Colores.Problema;
        }
        finally
        {
            Cursor = Cursors.Default;
        }

        Pintar(_app.Sesion.Vista);
    }
}
