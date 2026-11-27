using System.Drawing;
using System.Runtime.InteropServices;

namespace DDCoop.App.Logica;

/// <summary>
/// [H5b] LA SUPERPOSICION PEGADA AL JUEGO: donde esta la ventana del juego real (por el pid que da su demonio en
/// JUEGO_LANZADO / JUEGO_RELANZADO) y donde va la superposicion encima de ella. Solo MIRA ventanas (user32): no mueve,
/// no activa ni toca la del juego. La superposicion va en la esquina de ARRIBA A LA DERECHA del area de juego: arriba
/// en el centro esta la barra de la antorcha y arriba a la izquierda el objetivo de la mision [visto en las capturas
/// de 1280x720 de `herramientas\e2e_h4\medir\capturas\`].
/// </summary>
public static class VentanaDeJuego
{
    /// <summary>Margen (pixeles) entre la superposicion y el borde del area de juego.</summary>
    public const int Margen = 12;

    /// <summary>Donde va la esquina de arriba a la izquierda de una superposicion de <paramref name="tamano"/> sobre el area
    /// de juego <paramref name="juego"/> (coordenadas de pantalla). Null si no hay juego (la superposicion vuelve a su
    /// sitio de siempre). Si el juego es mas estrecho que la superposicion, centrada.</summary>
    public static Point? PosicionDeLaSuperposicion(Rectangle? juego, Size tamano)
    {
        if (juego is not { Width: > 0, Height: > 0 } j) return null;
        var x = j.Width >= tamano.Width + 2 * Margen ? j.Right - tamano.Width - Margen : j.Left + (j.Width - tamano.Width) / 2;
        return new Point(x, j.Top + Margen);
    }

    /// <summary>El AREA DE JUEGO (zona cliente, sin marco) de la ventana principal visible del proceso
    /// <paramref name="pid"/>, en coordenadas de pantalla; null si ese proceso no tiene ventana visible o esta
    /// minimizada.</summary>
    public static Rectangle? AreaDeJuego(int pid)
    {
        if (pid <= 0) return null;
        nint mejor = 0;
        long mejorArea = 0;
        Enumerar mirar = (h, _) =>
        {
            if (GetWindowThreadProcessId(h, out var suyo) == 0 || suyo != (uint)pid) return true;
            if (!IsWindowVisible(h) || GetWindow(h, GwOwner) != 0) return true;
            if (!GetClientRect(h, out var r)) return true;
            long area = (long)(r.Right - r.Left) * (r.Bottom - r.Top);
            if (area > mejorArea)
            {
                mejorArea = area;
                mejor = h;
            }

            return true;
        };
        EnumWindows(mirar, 0);
        GC.KeepAlive(mirar);
        if (mejor == 0 || IsIconic(mejor) || !GetClientRect(mejor, out var cliente)) return null;
        var origen = new PUNTO { X = 0, Y = 0 };
        if (!ClientToScreen(mejor, ref origen)) return null;
        return new Rectangle(origen.X, origen.Y, cliente.Right - cliente.Left, cliente.Bottom - cliente.Top);
    }

    private const uint GwOwner = 4;

    private delegate bool Enumerar(nint hwnd, nint parametro);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECTANGULO
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PUNTO
    {
        public int X, Y;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(Enumerar retrollamada, nint parametro);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint hwnd, out uint pid);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(nint hwnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsIconic(nint hwnd);

    [DllImport("user32.dll")]
    private static extern nint GetWindow(nint hwnd, uint orden);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetClientRect(nint hwnd, out RECTANGULO rect);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ClientToScreen(nint hwnd, ref PUNTO punto);
}
