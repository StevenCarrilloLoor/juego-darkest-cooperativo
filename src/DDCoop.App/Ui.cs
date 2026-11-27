using System.Globalization;
using DDCoop.App.Logica;

namespace DDCoop.App;

/// <summary>
/// Colores de jugador SEGUROS PARA DALTONISMO (paleta Okabe-Ito; ARQUITECTURA 3.x: «el color viaja a la incursion»):
/// J1 azul, J2 naranja, J3 verde azulado, J4 rosa. El mismo color en la sala, el reparto, el indicador y la
/// superposicion.
/// </summary>
internal static class Colores
{
    private static readonly Color[] DeJugador =
    [
        Color.FromArgb(0x00, 0x72, 0xB2),
        Color.FromArgb(0xE6, 0x9F, 0x00),
        Color.FromArgb(0x00, 0x9E, 0x73),
        Color.FromArgb(0xCC, 0x79, 0xA7),
    ];

    public static readonly Color Neutro = Color.FromArgb(0x5A, 0x5A, 0x5A);
    public static readonly Color Problema = Color.FromArgb(0xB0, 0x2A, 0x2A);
    public static readonly Color Bien = Color.FromArgb(0x1E, 0x7B, 0x3A);

    public static Color De(string jugador)
    {
        if (jugador.Length > 1 && int.TryParse(jugador.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n >= 1)
            return DeJugador[(n - 1) % DeJugador.Length];
        return Neutro;
    }

    /// <summary>El color mezclado con blanco (fondos suaves).</summary>
    public static Color Suave(Color c, double cuanto = 0.82) =>
        Color.FromArgb((int)(c.R + (255 - c.R) * cuanto), (int)(c.G + (255 - c.G) * cuanto), (int)(c.B + (255 - c.B) * cuanto));

    public static Color DelIndicador(VistaDeLaSala v) => v.ClaseIndicador switch
    {
        ClaseDeIndicador.TeToca or ClaseDeIndicador.LeToca => De(v.JugadorDelIndicador),
        ClaseDeIndicador.Problema => Problema,
        _ => Neutro,
    };
}

/// <summary>Fabricas pequenas para montar la ventana en codigo (sin disenador).</summary>
internal static class Ui
{
    public static Label Etiqueta(string texto, bool negrita = false, float? tam = null)
    {
        var l = new Label { Text = texto, AutoSize = true, Margin = new Padding(3, 6, 3, 3) };
        if (negrita || tam is not null) l.Font = Fuente(tam ?? 9f, negrita);
        return l;
    }

    public static Font Fuente(float tam, bool negrita = false) => new("Segoe UI", tam, negrita ? FontStyle.Bold : FontStyle.Regular);

    public static Label Parrafo(string texto, int ancho = 760) => new()
    {
        Text = texto,
        AutoSize = true,
        MaximumSize = new Size(ancho, 0),
        Margin = new Padding(3, 4, 3, 6),
        ForeColor = Color.FromArgb(0x40, 0x40, 0x40),
    };

    public static Button Boton(string texto, EventHandler alPulsar)
    {
        var b = new Button { Text = texto, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(6, 2, 6, 2), Margin = new Padding(3) };
        b.Click += alPulsar;
        return b;
    }

    public static TextBox Texto(int ancho = 220, string texto = "") => new() { Width = ancho, Text = texto, Margin = new Padding(3, 3, 3, 3) };

    public static GroupBox Grupo(string titulo, Control contenido)
    {
        var g = new GroupBox { Text = titulo, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill, Padding = new Padding(8), Margin = new Padding(6) };
        // Arriba y no rellenando: asi el grupo mide lo que su contenido.
        contenido.Dock = DockStyle.Top;
        g.Controls.Add(contenido);
        return g;
    }

    /// <summary>Una fila de controles que fluye de izquierda a derecha.</summary>
    public static FlowLayoutPanel Fila(params Control[] controles)
    {
        // Sin saltos de linea: un FlowLayoutPanel que se ajusta solo Y salta de linea calcula su alto con un ancho
        // estrecho (todo en columna) y deja huecos enormes debajo [visto en las capturas de la ventana].
        var f = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = new Padding(0), FlowDirection = FlowDirection.LeftToRight };
        f.Controls.AddRange(controles);
        return f;
    }

    /// <summary>Una columna de filas.</summary>
    public static TableLayoutPanel Columna(params Control[] filas)
    {
        var t = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, Margin = new Padding(0) };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        foreach (var f in filas)
        {
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.Controls.Add(f);
        }

        return t;
    }

    public static ListView Lista(params (string Titulo, int Ancho)[] columnas)
    {
        var l = new ListView { View = View.Details, FullRowSelect = true, GridLines = true, HideSelection = false, Dock = DockStyle.Fill, MultiSelect = false };
        foreach (var (titulo, ancho) in columnas) l.Columns.Add(titulo, ancho);
        return l;
    }

    /// <summary>Avisa a la persona del resultado de una orden que no se pudo dar.</summary>
    public static void Decir(IWin32Window? duena, ResultadoDeOrden r, string titulo = "Cooperativo DD1")
    {
        if (!r.Hecha) MessageBox.Show(duena, r.Detalle, titulo, MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    public static void AbrirCarpeta(string carpeta)
    {
        try
        {
            Directory.CreateDirectory(carpeta);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe") { ArgumentList = { carpeta }, UseShellExecute = false });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            MessageBox.Show("No se pudo abrir la carpeta: " + ex.Message, "Cooperativo DD1");
        }
    }
}
