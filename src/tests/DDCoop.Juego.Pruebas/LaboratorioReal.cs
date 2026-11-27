using System.Diagnostics;
using System.Text.Json;

namespace DDCoop.Juego.Pruebas;

/// <summary>
/// Operaciones del laboratorio que las pruebas CON JUEGO necesitan: consultar memoria, restaurar instantaneas,
/// huella de las partidas reales y cierre, todo por `lab.py` (fuente de verdad de las reglas de memoria y
/// aislamiento); y lanzar una instancia con <see cref="ProcesoJuego"/> escribiendo su `instancia.json` como hace
/// `lab.py lanzar`, para que `lab.py estado`/`cerrar` la vean. Nunca mata procesos; deja P y Q cerradas.
/// </summary>
internal static class LaboratorioReal
{
    public static string Py(params string[] args)
    {
        var psi = new ProcessStartInfo("python") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        psi.ArgumentList.Add(Rutas.LabPy);
        foreach (var a in args) psi.ArgumentList.Add(a);
        using var p = Process.Start(psi)!;
        string salida = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
        p.WaitForExit(60000);
        return salida.Trim();
    }

    public static (int disponible, double compromiso, string[] vivas, bool puedoLanzar) Memoria()
    {
        using var doc = JsonDocument.Parse(Py("memoria"));
        var r = doc.RootElement;
        return (r.GetProperty("disponible_mb").GetInt32(), r.GetProperty("compromiso_pct").GetDouble(),
            r.GetProperty("instancias_vivas").EnumerateArray().Select(e => e.GetString()!).ToArray(),
            r.GetProperty("puedo_lanzar").GetBoolean());
    }

    public static string Huella()
    {
        using var doc = JsonDocument.Parse(Py("huella"));
        return doc.RootElement.GetProperty("huella").GetString()!;
    }

    public static void RestaurarInstantanea(string n, string etiqueta)
    {
        string r = Py("instantanea", "restaurar", n, etiqueta);
        if (r.Contains("ERROR", StringComparison.Ordinal)) throw new InvalidOperationException("no pude restaurar: " + r);
    }

    public static void CerrarConLab(string n) => Py("cerrar", n);   // ignora errores (si ya estaba parada)

    /// <summary>Guarda de memoria (la pone la prueba porque el lanzador C# no pasa por `lab.py lanzar`): espera a
    /// que haya holgura para lanzar una instancia mas; con la que va a ser la TERCERA viva pide 10 GB y &lt;90 %.</summary>
    public static void EsperarMemoria(int plazoMs = 300000)
    {
        var reloj = Stopwatch.StartNew();
        while (true)
        {
            var (disp, compromiso, vivas, puedo) = Memoria();
            bool seraTercera = vivas.Length >= 2;            // la nueva haria 3 (p. ej. A viva + P + Q)
            bool ok = seraTercera ? (disp >= 10000 && compromiso < 90.0) : puedo;
            if (ok) return;
            if (reloj.ElapsedMilliseconds > plazoMs)
                throw new InvalidOperationException($"sin memoria para lanzar tras {plazoMs/1000}s (disp {disp} MB, compromiso {compromiso:F1}%, vivas {vivas.Length})");
            Thread.Sleep(10000);
        }
    }

    /// <summary>Lanza la instancia `n` con <see cref="ProcesoJuego"/> (raiz y usuario del laboratorio, ventana
    /// fuera de pantalla y sin activar) y escribe su `instancia.json`. Argumentos estandar del cooperativo.</summary>
    public static ProcesoJuego Lanzar(string n, string huellaAlLanzar)
    {
        EsperarMemoria();
        string[] args = { "-randomseed", "12345", "-skipfeflowintro", "-enet_mp", "-window_pos", "6000", "200" };
        string raiz = Rutas.LabRaiz(n), usuario = Rutas.LabUsuario(n), exe = Rutas.ExeDe(n);
        // Guardar el app.log anterior como hace lab.py (nunca se pierde un registro).
        string log = Path.Combine(raiz, "app.log");
        if (File.Exists(log))
            try { File.Move(log, Path.Combine(raiz, $"app-{DateTime.UtcNow:yyyyMMdd-HHmmss}-cs.log")); } catch { /* lo reusa el juego */ }
        // El mismo entorno que el lanzador del cooperativo (y que `lab.py lanzar`): sin el, en este portatil el juego no pasa
        // del fondo del menu (trampa 42 del laboratorio).
        var proc = ProcesoJuego.Lanzar(exe, raiz, args, userProfile: usuario, entornoExtra: OpcionesDeLanzamiento.EntornoGrafico);
        var ficha = new Dictionary<string, object>
        {
            ["pid"] = (int)proc.Pid, ["exe"] = exe, ["args"] = args, ["usuario"] = usuario,
            ["lanzada_utc"] = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss"), ["huella_real_al_lanzar"] = huellaAlLanzar,
        };
        File.WriteAllText(Path.Combine(raiz, "instancia.json"),
            JsonSerializer.Serialize(ficha, new JsonSerializerOptions { WriteIndented = true }));
        return proc;
    }
}
