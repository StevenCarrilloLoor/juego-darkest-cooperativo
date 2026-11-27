using Xunit;

namespace DDCoop.Juego.Pruebas;

/// <summary>
/// ProcesoJuego: lanzar con CreateProcessW (directorio de trabajo y USERPROFILE propios) y cierre normal con
/// WM_CLOSE sobre ventanas de pega que abre y cierra la propia prueba. Nunca mata procesos ajenos.
/// </summary>
public class ProcesoJuegoPruebas
{
    [Fact]
    public void LanzarAplicaDirectorioYUserProfile()
    {
        string raiz = Path.Combine(Path.GetTempPath(), "ddcoop-cwd-" + Guid.NewGuid().ToString("N"));
        string usuario = Path.Combine(Path.GetTempPath(), "ddcoop-user-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(raiz);
        Directory.CreateDirectory(usuario);
        string guion = Path.Combine(raiz, "prueba.cmd");
        // El guion escribe en salida.tmp y al final lo RENOMBRA a salida.txt (atomico en NTFS): asi la prueba, que
        // espera a que exista salida.txt, nunca lo lee a medias. Antes escribia salida.txt en dos veces y la prueba
        // lo leia entre las dos (IndexOutOfRange en lineas[1], intermitente; 2026-10-07 y 2026-10-20). La pausa entre
        // las dos escrituras es a proposito: ensancha la ventana para que, si se vuelve a escribir salida.txt
        // directamente, la prueba falle SIEMPRE en vez de a veces.
        File.WriteAllText(guion,
            "@echo off\r\n" +
            "> \"%~dp0salida.tmp\" echo %USERPROFILE%\r\n" +
            "ping -n 2 127.0.0.1 >nul\r\n" +
            ">> \"%~dp0salida.tmp\" echo %CD%\r\n" +
            "move /y \"%~dp0salida.tmp\" \"%~dp0salida.txt\" >nul\r\n");
        string cmd = Environment.GetEnvironmentVariable("ComSpec") ?? @"C:\Windows\System32\cmd.exe";
        try
        {
            using var p = ProcesoJuego.Lanzar(cmd, raiz, new[] { "/c", guion }, userProfile: usuario);
            Assert.True(p.Pid > 0);

            string salida = Path.Combine(raiz, "salida.txt");
            var reloj = System.Diagnostics.Stopwatch.StartNew();
            while (!File.Exists(salida) && reloj.ElapsedMilliseconds < 8000) Thread.Sleep(50);
            Assert.True(File.Exists(salida), "el proceso no escribio su salida: no se aplico cwd o no arranco");

            string[] lineas = File.ReadAllLines(salida);
            Assert.True(lineas.Length >= 2, $"salida.txt incompleta ({lineas.Length} lineas): se leyo antes de acabar");
            Assert.Equal(usuario, lineas[0].Trim());          // %USERPROFILE% = el que pasamos
            Assert.Equal(raiz.TrimEnd('\\'), lineas[1].Trim()); // %CD% = el directorio de trabajo
            Assert.True(p.CierreNormal(8000), "el proceso de pega no termino");
            Assert.False(p.Vive);
        }
        finally { try { Directory.Delete(raiz, true); Directory.Delete(usuario, true); } catch { /* limpieza */ } }
    }

    [Fact]
    public void EncuentraLaVentanaYLaCierraConWmClose()
    {
        using var vp = VentanaDePega.Abrir();
        Assert.True(vp.Proceso.Vive);
        Assert.NotEqual(0, vp.Hwnd);
        Assert.Equal(vp.Hwnd, vp.Proceso.VentanaPrincipal());

        Assert.True(vp.Proceso.CierreNormal(8000), "WM_CLOSE no cerro la ventana de pega");
        Assert.False(vp.Proceso.Vive);
    }
}
