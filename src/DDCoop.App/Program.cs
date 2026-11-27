using DDCoop.App.Logica;

namespace DDCoop.App;

/// <summary>
/// Punto de entrada de la App. Opciones (todas opcionales):
/// <c>--datos &lt;carpeta&gt;</c> (por defecto <c>datos\</c> junto a la App; dos Apps en el mismo PC = dos carpetas),
/// <c>--demonio &lt;DDCoop.Demonio.exe&gt;</c>, <c>--nombre &lt;texto&gt;</c>,
/// <c>--fuera-de-pantalla</c> ([D4] para las pruebas: la ventana se abre fuera de la pantalla, sin coger el foco, sin boton en la
/// barra de tareas, sin superposicion ni anuncio por la red, y sin ventanas de aviso; asi una prueba no molesta a quien usa el PC).
/// [Lanzador, 20-oct-2026] Una sola App por carpeta de datos (<see cref="InstanciaUnica"/>): si ya hay otra abierta con los mismos
/// datos, esta la pone delante y sale con el codigo 3 sin tocar nada. Codigos de salida: 0 normal, 1 opcion desconocida, 3 ya abierta.
/// </summary>
internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        string? datos = null, demonio = null, nombre = null;
        var fueraDePantalla = false;
        for (var i = 0; i < args.Length; i++)
        {
            var valor = i + 1 < args.Length ? args[i + 1] : null;
            switch (args[i].ToLowerInvariant())
            {
                case "--datos" when valor is not null: datos = valor; i++; break;
                case "--demonio" when valor is not null: demonio = valor; i++; break;
                case "--nombre" when valor is not null: nombre = valor; i++; break;
                case "--fuera-de-pantalla": fueraDePantalla = true; break;
                default:
                    MessageBox.Show($"Opción desconocida: {args[i]}\n\nUso: DDCoop.App.exe [--datos <carpeta>] [--demonio <DDCoop.Demonio.exe>] [--nombre <texto>] [--fuera-de-pantalla]",
                        "Cooperativo DD1", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return 1;
            }
        }

        ApplicationConfiguration.Initialize();
        var carpetas = datos is null ? CarpetasDeLaApp.PorDefecto() : new CarpetasDeLaApp(Path.GetFullPath(datos));
        // [Lanzador, 20-oct-2026] Una sola App por carpeta de datos: dos se pisarian app.json, el registro y el demonio. La
        // segunda pone delante a la primera y se cierra (codigo 3). Se suelta al acabar Main, en este mismo hilo.
        using var unica = InstanciaUnica.Tomar(carpetas.Base);
        if (unica is null) return OtraYaAbierta(carpetas, fueraDePantalla);
        using var app = new AppCooperativa(carpetas, demonio);
        if (nombre is not null) app.Config.Nombre = nombre;
        // [D1] Una carpeta del paquete sin su Instalar.bat (p. ej. tras volver a descomprimir el .zip): se dice al abrir. Tambien
        // queda en el registro y Crear/Unirse lo repiten si se intenta.
        if (app.SinInstalar is { } aviso && !fueraDePantalla)
            MessageBox.Show(aviso, "Cooperativo DD1 · falta instalar", MessageBoxButtons.OK, MessageBoxIcon.Information);
        using var ventana = new VentanaPrincipal(app);
        try
        {
            ventana.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);   // [Logo] el del .exe (recursos\logo.ico)
        }
        catch (Exception ex) when (ex is ArgumentException or IOException)
        {
        }

        if (fueraDePantalla)
        {
            ventana.SinActivar = true;
            ventana.StartPosition = FormStartPosition.Manual;
            ventana.Location = new Point(-32000, -32000);
            ventana.ShowInTaskbar = false;
            app.Registro.Anotar("info", "app", "Ventana fuera de la pantalla (--fuera-de-pantalla).");
        }

        ventana.HandleCreated += (_, _) => unica.PonerVentana(ventana.Handle);
        if (ventana.IsHandleCreated) unica.PonerVentana(ventana.Handle);
        unica.AlPedirQueSeVea += () =>
        {
            try
            {
                if (!ventana.IsDisposed && ventana.IsHandleCreated) ventana.BeginInvoke(() => Verse(app, ventana, fueraDePantalla));
            }
            catch (Exception ex) when (ex is InvalidOperationException or ObjectDisposedException)
            {
                // la ventana se esta cerrando: nada que poner delante
            }
        };
        Application.Run(ventana);
        return 0;
    }

    /// <summary>[Lanzador] Otra App con estos datos (o el lanzador) ha pedido que esta se vea: se restaura si estaba minimizada y
    /// se pone delante (quien lo pide ya le dio permiso a Windows para ello). Con --fuera-de-pantalla solo se apunta.</summary>
    private static void Verse(AppCooperativa app, Form ventana, bool fueraDePantalla)
    {
        if (ventana.IsDisposed) return;
        if (fueraDePantalla)
        {
            app.Registro.Anotar("info", "app", "Otra App con estos datos (o el lanzador) ha pedido verme: no me pongo delante (--fuera-de-pantalla).");
            return;
        }

        app.Registro.Anotar("info", "app", "Otra App con estos datos (o el lanzador) ha pedido verme: me pongo delante.");
        if (ventana.WindowState == FormWindowState.Minimized) ventana.WindowState = FormWindowState.Normal;
        ventana.Show();
        ventana.Activate();
    }

    /// <summary>[Lanzador] Ya hay una App abierta con estos mismos datos: se pone delante (y se le pide que se vea: lo apunta ELLA en su
    /// registro, «… ha pedido verme …») y esta se cierra SIN TOCAR NADA de los datos con <see cref="InstanciaUnica.CodigoYaAbierta"/>.
    /// Esta no escribe en el registro: dos procesos anadiendo al mismo app.log se pisan las lineas (MEDIDO 20-oct-2026 18:13 en la
    /// prueba de la App de verdad: la linea de la segunda salio cortada por la de la primera).</summary>
    private static int OtraYaAbierta(CarpetasDeLaApp carpetas, bool fueraDePantalla)
    {
        var otra = InstanciaUnica.EsperarLaOtra(carpetas.Base, TimeSpan.FromSeconds(10));
        if (!fueraDePantalla && otra is not null) InstanciaUnica.PonerDelante(otra);
        InstanciaUnica.PedirQueSeVea(carpetas.Base);
        if (!fueraDePantalla && (otra is null || otra.Ventana == IntPtr.Zero))
            MessageBox.Show("La App del cooperativo ya está abierta y aún se está abriendo. Espera un momento: aparecerá sola.",
                "Cooperativo DD1", MessageBoxButtons.OK, MessageBoxIcon.Information);
        return InstanciaUnica.CodigoYaAbierta;
    }
}
