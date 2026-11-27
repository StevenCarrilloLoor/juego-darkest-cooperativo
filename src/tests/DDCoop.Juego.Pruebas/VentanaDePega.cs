using System.Text;

namespace DDCoop.Juego.Pruebas;

/// <summary>
/// Una ventana de PEGA para las pruebas: un formulario WinForms alojado por powershell (proceso NUESTRO, que
/// podemos abrir y cerrar). Su propio pid es dueno de una ventana visible de ~404x301, y se cierra con WM_CLOSE.
/// Se lanza con la MISMA API de produccion (ProcesoJuego) para no depender de notepad (en Windows 11 el notepad
/// clasico cede el proceso al de la Tienda y el pid lanzado muere en el acto).
/// </summary>
internal sealed class VentanaDePega : IDisposable
{
    public ProcesoJuego Proceso { get; }
    public nint Hwnd { get; }

    private VentanaDePega(ProcesoJuego p, nint hwnd) { Proceso = p; Hwnd = hwnd; }

    public static VentanaDePega Abrir(int plazoMs = 15000)
    {
        string guion = """
            Add-Type -AssemblyName System.Windows.Forms
            $f = New-Object System.Windows.Forms.Form
            $f.Text = "DDCoopPrueba"; $f.Width = 420; $f.Height = 340
            [System.Windows.Forms.Application]::Run($f)
            """;
        string b64 = Convert.ToBase64String(Encoding.Unicode.GetBytes(guion));
        string exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),
            "WindowsPowerShell", "v1.0", "powershell.exe");
        var args = new[] { "-NoProfile", "-STA", "-WindowStyle", "Hidden", "-EncodedCommand", b64 };
        var proceso = ProcesoJuego.Lanzar(exe, Path.GetTempPath(), args);
        nint hwnd = proceso.EsperarVentana(plazoMs);
        if (hwnd == 0) { proceso.CierreNormal(3000); proceso.Dispose(); throw new InvalidOperationException("la ventana de pega no aparecio"); }
        return new VentanaDePega(proceso, hwnd);
    }

    public void Dispose()
    {
        try { Proceso.CierreNormal(5000); } catch { /* limpieza */ }
        Proceso.Dispose();
    }
}
