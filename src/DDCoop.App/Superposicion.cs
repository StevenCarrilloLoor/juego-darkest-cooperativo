using DDCoop.App.Logica;

namespace DDCoop.App;

/// <summary>
/// LA SUPERPOSICION FINA siempre encima del juego (ARQUITECTURA-v2 3.2): una ventana aparte, sin bordes, translucida,
/// que NO coge el foco ni los clics (WS_EX_NOACTIVATE + WS_EX_TRANSPARENT: el raton la atraviesa hasta el juego) y no
/// sale en la barra de tareas ni en Alt+Tab. Dice de quien es el turno, con su color, y quien lleva el testigo de lider.
/// No dibuja dentro del juego. Sin juego real va arriba en el centro de la pantalla principal; [H5b] con el juego real
/// se pega a la esquina de arriba a la derecha de SU ventana y la sigue (<see cref="Seguir"/>, <see cref="VentanaDeJuego"/>).
/// </summary>
internal sealed class Superposicion : Form
{
    private const int WsExTopmost = 0x00000008;
    private const int WsExTransparent = 0x00000020;
    private const int WsExToolwindow = 0x00000080;
    private const int WsExLayered = 0x00080000;
    private const int WsExNoactivate = 0x08000000;

    private string _linea1 = "Sin partida";
    private string _linea2 = "";
    private Color _color = Colores.Neutro;

    public Superposicion()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        BackColor = Color.FromArgb(24, 24, 28);
        Opacity = 0.88;
        Size = new Size(460, 62);
        DoubleBuffered = true;
        Text = "Cooperativo DD1 · turno";
        ColocarArribaEnElCentro(Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1280, 720));
    }

    /// <summary>Lo que dice ahora mismo (para las pruebas).</summary>
    public string Linea1 => _linea1;

    public string Linea2 => _linea2;

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= WsExTopmost | WsExTransparent | WsExToolwindow | WsExLayered | WsExNoactivate;
            return cp;
        }
    }

    /// <summary>Estilos extendidos con los que se crea (las pruebas comprueban que no coge foco ni clics).</summary>
    internal int EstilosExtendidos => CreateParams.ExStyle;

    public void ColocarArribaEnElCentro(Rectangle zona) => Location = new Point(zona.Left + (zona.Width - Width) / 2, zona.Top + 8);

    /// <summary>[H5b] Encima del juego: arriba a la derecha de su area de juego. Con <paramref name="juego"/> null (no
    /// hay juego real, o esta minimizado) vuelve arriba en el centro de la pantalla principal. True si la ha movido.</summary>
    public bool Seguir(Rectangle? juego)
    {
        var destino = VentanaDeJuego.PosicionDeLaSuperposicion(juego, Size);
        var donde = destino ?? new Point(((Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1280, 720)).Width - Width) / 2 + (Screen.PrimaryScreen?.WorkingArea.Left ?? 0),
            (Screen.PrimaryScreen?.WorkingArea.Top ?? 0) + 8);
        if (Location == donde) return false;
        Location = donde;
        return true;
    }

    public void Pintar(VistaDeLaSala v)
    {
        _linea1 = v.Indicador;
        var partes = new List<string>();
        if (v.Lider.Length > 0) partes.Add("Líder: " + v.NombreDe(v.Lider));
        if (v.Mision > 0) partes.Add($"Misión {v.Mision}");
        if (v.ModoDeExpedicion is { Length: > 0 } modo && modo != "Normal") partes.Add("modo " + modo);
        if (v.Yo.Length > 0) partes.Add("Tú: " + v.NombreDe(v.Yo));
        _linea2 = string.Join("  ·  ", partes);
        _color = Colores.DelIndicador(v);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        using (var franja = new SolidBrush(_color)) g.FillRectangle(franja, 0, 0, 14, Height);
        using var f1 = Ui.Fuente(13f, negrita: true);
        using var f2 = Ui.Fuente(9f);
        TextRenderer.DrawText(g, _linea1, f1, new Rectangle(24, 6, Width - 30, 28), Color.White, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(g, _linea2, f2, new Rectangle(24, 36, Width - 30, 20), Color.FromArgb(200, 200, 200), TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
}
