using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using System.Text;
using System.Text.Json;
using DDCoop.App.Logica;

namespace DDCoop.E2ePaquete.Beto;

/// <summary>
/// «BETO» DE e2e_paquete: la App DEL PAQUETE (su <c>DDCoop.App.Logica.dll</c> y todo lo de su carpeta <c>app\</c>), sin
/// ventana, manejada por el conductor de la prueba por la entrada y la salida de este proceso. Nada de la logica viene de
/// <c>src</c>: lo comprueba al arrancar (si la logica no sale de la carpeta del paquete, se niega). La App se crea como la
/// crea <c>DDCoop.App.exe</c> del paquete: su carpeta es la del paquete, el demonio el de junto a ella, y la configuracion
/// la que dejo <c>Instalar.bat</c> en <c>app\datos\app.json</c>; solo se le cambia lo de la prueba (nombre, ventana del juego
/// fuera de la pantalla, semilla, sin superposicion).
/// Uso: e2e_paquete_beto --app &lt;paquete&gt;\app [--datos &lt;carpeta&gt;]
/// Entrada: «&lt;id&gt; info | config &lt;json&gt; | comprobar | unirse &lt;ip:puerto&gt; | orden &lt;texto&gt; | vista | salir &lt;segundos&gt; | fin».
/// Salida: «R &lt;id&gt; ok|no &lt;json o texto&gt;», «L &lt;linea EVT del demonio&gt;», «I &lt;indicador&gt;», «J &lt;estado del juego&gt;»,
/// «M si|no» (demonio en marcha). Nunca mata nada: «salir» es la salida ordenada de la App.
/// </summary>
internal static class Programa
{
    private static string _app = "";

    private static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        Console.InputEncoding = new UTF8Encoding(false);
        string? datos = null;
        for (var i = 0; i + 1 < args.Length; i += 2)
        {
            if (args[i] == "--app") _app = Path.GetFullPath(args[i + 1]);
            else if (args[i] == "--datos") datos = Path.GetFullPath(args[i + 1]);
        }

        if (_app.Length == 0 || !File.Exists(Path.Combine(_app, "DDCoop.App.Logica.dll")))
        {
            Console.WriteLine("R 0 no falta --app <paquete>\\app con DDCoop.App.Logica.dll");
            return 3;
        }

        // Todo lo que no es del marco de .NET sale de la carpeta app\ del paquete.
        AssemblyLoadContext.Default.Resolving += (contexto, nombre) =>
        {
            var f = Path.Combine(_app, nombre.Name + ".dll");
            return File.Exists(f) ? contexto.LoadFromAssemblyPath(f) : null;
        };
        return Correr(datos ?? Path.Combine(_app, "datos"));
    }

    private static readonly object Salida = new();

    private static void Escribir(string linea)
    {
        lock (Salida)
        {
            Console.Out.WriteLine(linea.Replace('\r', ' ').Replace('\n', ' '));
            Console.Out.Flush();
        }
    }

    /// <summary>Aparte de Main para que los tipos de la logica se carguen DESPUES de enganchar la resolucion.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int Correr(string datos)
    {
        var logica = typeof(AppCooperativa).Assembly.Location;
        if (!logica.StartsWith(_app, StringComparison.OrdinalIgnoreCase))
        {
            Escribir($"R 0 no la logica de la App viene de «{logica}» y no del paquete «{_app}»");
            return 3;
        }

        using var app = new AppCooperativa(new CarpetasDeLaApp(datos), null, _app);
        var impresas = 0;
        var indicador = "";
        var estado = "";
        bool? enMarcha = null;
        var candado = new object();
        void Volcar(VistaDeLaSala v)
        {
            lock (candado)
            {
                foreach (var l in app.Sesion.Lineas(impresas))
                {
                    Escribir("L " + l);
                    impresas++;
                }

                if (v.Indicador != indicador)
                {
                    indicador = v.Indicador;
                    Escribir("I " + indicador);
                }

                if (v.JuegoReal.ToString() != estado)
                {
                    estado = v.JuegoReal.ToString();
                    Escribir("J " + estado);
                }

                if (enMarcha != app.Sesion.EnMarcha)
                {
                    enMarcha = app.Sesion.EnMarcha;
                    Escribir("M " + (enMarcha == true ? "si" : "no"));
                }
            }
        }

        app.Sesion.AlCambiar += Volcar;
        Escribir("X lista: logica de " + logica);
        string? linea;
        while ((linea = Console.In.ReadLine()) is not null)
        {
            var partes = linea.TrimStart('﻿').Split(' ', 3);   // PowerShell 5.1 antepone una marca BOM a lo que escribe
            if (partes.Length < 2) continue;
            var id = partes[0];
            var orden = partes[1];
            var resto = partes.Length > 2 ? partes[2] : "";
            try
            {
                switch (orden)
                {
                    case "info":
                        var r = app.RutasDelJuego;
                        Escribir($"R {id} ok " + JsonSerializer.Serialize(new
                        {
                            Logica = logica, Demonio = app.RutaDelDemonio ?? "", Datos = app.Carpetas.Base, CarpetaDeLaApp = app.CarpetaDeLaApp,
                            r.Plantillas, r.AgenteDll, r.RaizEspejo, r.Usuario, Juego = app.Config.Juego.ToString(), ConfigPlantillas = app.Config.Plantillas,
                            ConfigAgente = app.Config.AgenteDll, DemonioLog = Path.Combine(app.Carpetas.Demonio, "demonio.log"),
                        }));
                        break;
                    case "config":
                        using (var doc = JsonDocument.Parse(resto))
                        {
                            foreach (var p in doc.RootElement.EnumerateObject())
                            {
                                switch (p.Name)
                                {
                                    case "Nombre": app.Config.Nombre = p.Value.GetString() ?? ""; break;
                                    case "VentanaDelJuego": app.Config.VentanaDelJuego = p.Value.GetString() ?? ""; break;
                                    case "SemillaDelJuego": app.Config.SemillaDelJuego = p.Value.GetUInt32(); break;
                                    case "Superposicion": app.Config.Superposicion = p.Value.GetBoolean(); break;
                                    default: throw new ArgumentException("no se cambia por la prueba: " + p.Name);
                                }
                            }
                        }

                        app.VidaMaximaDeDemonios = 5400;
                        app.GuardarConfig();
                        Escribir($"R {id} ok config guardada");
                        break;
                    case "comprobar":
                        var c = app.ComprobarJuego();
                        Escribir($"R {id} {(c.Listo ? "ok" : "no")} " + c.Resumen);
                        break;
                    case "unirse":
                        var u = app.Unirse(resto.Trim());
                        Escribir($"R {id} {(u.Hecha ? "ok" : "no")} {u.Detalle}");
                        break;
                    case "orden":
                        var o = app.Sesion.Enviar(resto);
                        Escribir($"R {id} {(o.Hecha ? "ok" : "no")} {o.Detalle}");
                        break;
                    case "vista":
                        Escribir($"R {id} ok " + JsonSerializer.Serialize(app.Sesion.Vista));
                        break;
                    case "salir":
                        var segundos = double.TryParse(resto, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var s) ? s : 180;
                        var bien = app.SalirAsync(TimeSpan.FromSeconds(segundos)).GetAwaiter().GetResult();
                        Volcar(app.Sesion.Vista);
                        Escribir($"R {id} {(bien ? "ok" : "no")} salir");
                        break;
                    case "fin":
                        Volcar(app.Sesion.Vista);
                        Escribir($"R {id} ok fin");
                        return 0;
                    default:
                        Escribir($"R {id} no orden desconocida: {orden}");
                        break;
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                Escribir($"R {id} no {ex.GetType().Name}: {ex.Message}");
            }
        }

        return 0;
    }
}
