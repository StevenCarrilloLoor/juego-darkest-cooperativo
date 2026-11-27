using System.Drawing.Imaging;
using System.Runtime.ExceptionServices;
using DDCoop.App.Logica;

namespace DDCoop.App.Pruebas;

/// <summary>Corre codigo de ventanas en un hilo STA (las pruebas de xunit van en MTA).</summary>
internal static class Sta
{
    public static void Correr(Action accion)
    {
        Exception? fallo = null;
        var hilo = new Thread(() =>
        {
            try
            {
                accion();
            }
            catch (Exception ex)
            {
                fallo = ex;
            }
        });
        hilo.SetApartmentState(ApartmentState.STA);
        hilo.Start();
        hilo.Join();
        if (fallo is not null) ExceptionDispatchInfo.Capture(fallo).Throw();
    }
}

/// <summary>
/// Capturas de la ventana SIN molestar a quien usa el PC: la ventana se muestra FUERA de la pantalla
/// (-32000,-32000), sin coger el foco y sin boton en la barra de tareas, y cada pestana se dibuja en un PNG.
/// </summary>
internal static class Capturador
{
    public static void Preparar(VentanaPrincipal v)
    {
        v.SinActivar = true;
        v.StartPosition = FormStartPosition.Manual;
        v.Location = new Point(-32000, -32000);
        v.ShowInTaskbar = false;
    }

    public static IReadOnlyList<string> Pestanas(VentanaPrincipal v, string carpeta, string prefijo, params string[] cuales)
    {
        var rutas = new List<string>();
        for (var i = 0; i < v.Pestanas.TabPages.Count; i++)
        {
            var titulo = v.Pestanas.TabPages[i].Text;
            if (cuales.Length > 0 && !cuales.Contains(titulo)) continue;
            v.Pestanas.SelectedIndex = i;
            Application.DoEvents();
            using var bmp = new Bitmap(v.Width, v.Height);
            v.DrawToBitmap(bmp, new Rectangle(0, 0, v.Width, v.Height));
            var ruta = Path.Combine(carpeta, $"{prefijo}-{i + 1}-{Sin(titulo)}.png");
            bmp.Save(ruta, ImageFormat.Png);
            rutas.Add(ruta);
        }

        return rutas;
    }

    public static string Superposicion(VentanaPrincipal v, string carpeta, string prefijo)
    {
        var s = v.LaSuperposicion;
        s.Location = new Point(-32000, -32000);
        s.Show();
        Application.DoEvents();
        using var bmp = new Bitmap(s.Width, s.Height);
        s.DrawToBitmap(bmp, new Rectangle(0, 0, s.Width, s.Height));
        var ruta = Path.Combine(carpeta, $"{prefijo}-superposicion.png");
        bmp.Save(ruta, ImageFormat.Png);
        s.Hide();
        return ruta;
    }

    private static string Sin(string t) => t.Replace('ó', 'o').Replace('ñ', 'n').Replace('í', 'i').ToLowerInvariant();
}

/// <summary>La ventana con su propio bucle de mensajes en un hilo STA, enganchada a una App con demonios de verdad.</summary>
internal sealed class VentanaEnVivo : IDisposable
{
    private readonly Thread _hilo;
    private readonly ManualResetEventSlim _lista = new();
    private VentanaPrincipal? _ventana;

    public VentanaEnVivo(AppCooperativa app)
    {
        _hilo = new Thread(() =>
        {
            _ventana = new VentanaPrincipal(app);
            Capturador.Preparar(_ventana);
            _ventana.Shown += (_, _) => _lista.Set();
            Application.Run(_ventana);
        });
        _hilo.SetApartmentState(ApartmentState.STA);
        _hilo.IsBackground = true;
        _hilo.Start();
        Assert.True(_lista.Wait(TimeSpan.FromSeconds(20)), "La ventana no llego a mostrarse.");
    }

    public T En<T>(Func<VentanaPrincipal, T> que)
    {
        var v = _ventana!;
        return (T)v.Invoke(new Func<T>(() =>
        {
            v.PintarAhora(v.App.Sesion.Vista);
            return que(v);
        }))!;
    }

    public void Dispose()
    {
        if (_ventana is { IsDisposed: false } v)
        {
            try
            {
                v.Invoke(new Action(() =>
                {
                    v.CerrarSinSalir = true; // cerrar la captura no es salir de la partida
                    v.Close();
                }));
            }
            catch (InvalidOperationException)
            {
            }
        }

        _hilo.Join(TimeSpan.FromSeconds(60));
    }
}

public class VentanaPruebas
{
    private static (AppCooperativa App, CanalDePrueba Canal) AppConCanal(string nombre)
    {
        var app = new AppCooperativa(new CarpetasDeLaApp(Temporal.Nueva(nombre)), carpetaDeLaApp: AppContext.BaseDirectory);
        var canal = new CanalDePrueba();
        Assert.True(app.Sesion.Conectar(canal, new PlanDeSesion { Juego = JuegoDeLaSala.Doble, Modo = ModoDeSala.Crear, MaxJugadores = 4 }).Hecha);
        return (app, canal);
    }

    [Fact]
    public void La_ventana_del_anfitrion_pinta_la_sala_el_reparto_el_turno_y_la_superposicion() => Sta.Correr(() =>
    {
        var (app, canal) = AppConCanal("ventana-anfitrion");
        using (app)
        using (var v = new VentanaPrincipal(app))
        {
            Capturador.Preparar(v);
            canal.Dar(Grabado.AnaAnfitrion);
            v.Show();
            v.PintarAhora(app.Sesion.Vista);

            Assert.Equal(["Ana", "Beto"], v.Sala.NombresEnLaTabla);
            Assert.Equal("Pásales a tus amigos: 127.0.0.1:58613", v.Sala.Compartir);
            Assert.Equal(2, v.Reparto.Columnas);
            Assert.Equal("reparto J1=1,2 J2=7,8", v.Reparto.Plan!.OrdenDeConsola());
            Assert.StartsWith("LIDERAS: decide en reposo", v.Expedicion.TextoDelIndicador);
            Assert.Equal(Colores.De("J1"), v.Expedicion.ColorDelIndicador);
            Assert.Contains("Acampar", v.Expedicion.Decisiones);
            Assert.Contains("Ir a la sala…", v.Expedicion.Decisiones);
            Assert.Equal(v.Expedicion.TextoDelIndicador, v.LaSuperposicion.Linea1);
            Assert.Contains("Líder: Ana", v.LaSuperposicion.Linea2);
            Assert.Contains("EVT TURNO_LIDER", v.Diagnostico.Texto);

            // La superposicion no coge el foco ni los clics (WS_EX_NOACTIVATE y WS_EX_TRANSPARENT) y no sale en Alt+Tab.
            var estilos = v.LaSuperposicion.EstilosExtendidos;
            Assert.NotEqual(0, estilos & 0x08000000);
            Assert.NotEqual(0, estilos & 0x00000020);
            Assert.NotEqual(0, estilos & 0x00000080);

            var capturas = Temporal.Capturas();
            Assert.Equal(7, Capturador.Pestanas(v, capturas, "anfitrion-grabado").Count); // Sala, Paridad, Reparto, Expedición, Actividad, Campaña, Diagnóstico
            Assert.True(new FileInfo(Capturador.Superposicion(v, capturas, "anfitrion-grabado")).Length > 0);

            // Turno de otro: color de ese jugador y sin decisiones de lider.
            canal.Dar(Grabado.AnaSigue);
            canal.Dar(Grabado.AnaTurnoDeBeto);
            v.PintarAhora(app.Sesion.Vista);
            Assert.Equal("Turno de Beto (J2): Héroe 7", v.Expedicion.TextoDelIndicador);
            Assert.Equal(Colores.De("J2"), v.Expedicion.ColorDelIndicador);
            Assert.Equal("Turno de Beto (J2): Héroe 7", v.LaSuperposicion.Linea1);
            Assert.DoesNotContain("Acampar", v.Expedicion.Decisiones);
        }
    });

    [Fact]
    public void La_ventana_de_quien_es_rechazado_explica_la_paridad() => Sta.Correr(() =>
    {
        var (app, canal) = AppConCanal("ventana-rechazo");
        using (app)
        using (var v = new VentanaPrincipal(app))
        {
            Capturador.Preparar(v);
            canal.Dar(Grabado.BetoRechazado);
            v.Show();
            v.PintarAhora(app.Sesion.Vista);
            Assert.StartsWith("NO COMPATIBLE", v.Paridad.Resumen);
            Assert.Equal(2, v.Paridad.Filas.Count);
            Assert.StartsWith("BLOQUEA | DLC instalados | El anfitrion tiene instalado", v.Paridad.Filas[0]);
            Assert.EndsWith("Instala o quita DLC hasta tener los mismos que el anfitrión.", v.Paridad.Filas[0]);
            Assert.Contains("no es compatible", v.Expedicion.TextoDelIndicador);
            Capturador.Pestanas(v, Temporal.Capturas(), "rechazado-grabado", "Paridad");
        }
    });

    [Fact]
    public void Repartir_desde_la_ventana_manda_la_orden_de_consola() => Sta.Correr(() =>
    {
        var (app, canal) = AppConCanal("ventana-reparto");
        using (app)
        using (var v = new VentanaPrincipal(app))
        {
            Capturador.Preparar(v);
            canal.Dar(Grabado.AnaAnfitrion.Take(16).ToArray()); // sin reparto confirmado todavia
            v.Show();
            v.PintarAhora(app.Sesion.Vista);
            Assert.Equal("reparto J1=1,2,7,8", v.Reparto.Plan!.OrdenDeConsola()); // sin reparto: todo del anfitrion
            v.Reparto.Plan.RepartirEquitativo();
            Assert.True(app.Sesion.FijarReparto(v.Reparto.Plan).Hecha);
            Assert.Contains("reparto J1=1,2 J2=7,8", canal.Escritas);
        }
    });
}
