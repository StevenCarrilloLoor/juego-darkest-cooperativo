using System.Runtime.InteropServices;

namespace DDCoop.Agente;

/// <summary>
/// Punto de entrada del agente gestionado. Lo llama el lanzador desde fuera, DENTRO del proceso del juego, con
/// hostfxr (load_assembly_and_get_function_pointer + UnmanagedCallersOnly). Ningun metodo de aqui puede dejar
/// escapar una excepcion: una excepcion no controlada en codigo llamado desde nativo tumba el proceso del juego.
/// </summary>
public static class Entrada
{
    private static int _iniciado;

    /// <summary>Prueba de vida: recibe la ruta (UTF-16) de un fichero y escribe en el quien es. 1234 si pudo.</summary>
    [UnmanagedCallersOnly]
    public static int Hola(IntPtr argumento)
    {
        try
        {
            string ruta = Marshal.PtrToStringUni(argumento) ?? "";
            if (ruta.Length == 0) return -2;
            using var proceso = System.Diagnostics.Process.GetCurrentProcess();
            File.AppendAllText(ruta,
                $"hola desde dentro: pid {Environment.ProcessId} | {Environment.ProcessPath} | .NET {Environment.Version} | " +
                $"hilo gestionado {Environment.CurrentManagedThreadId} | modulos {proceso.Modules.Count} | {DateTime.Now:HH:mm:ss.fff}\n");
            return 1234;
        }
        catch
        {
            return -1;
        }
    }

    /// <summary>
    /// Arranca el agente (una sola vez por proceso). Argumento: cadena UTF-16 "clave=valor;clave=valor":
    ///   tuberia=nombre     tuberia con nombre en la que el agente ATIENDE ordenes (obligatoria)
    ///   registro=ruta      fichero de registro del agente (opcional)
    ///   ganchos=0|1        instalar el gancho del hilo principal (SDL_PollEvent por la IAT); por defecto 1
    ///   rules=HEX          RVA del estado del generador Rules en este build (opcional; orden `azar`)
    ///   azar_NOMBRE=SITIO  donde esta otro generador (presentacion, anonimo, battle...): "HEX" o "HEX+HEX"
    ///   mapa_NOMBRE=HEX    [E3b] una entrada del mapa de memoria (orden `combate` y porteria por zonas; Combate.cs)
    ///   foco_fijo=0|1      anular las perdidas de foco que no meta el agente (opcional; orden `foco fijo`)
    /// Devuelve: 1 arrancado con gancho, 2 arrancado sin gancho (no hay SDL_PollEvent importado o ganchos=0),
    /// 3 ya estaba arrancado, negativo si fallo (-1 excepcion, -2 falta la tuberia).
    /// </summary>
    [UnmanagedCallersOnly]
    public static int Iniciar(IntPtr argumento)
    {
        try
        {
            if (Interlocked.Exchange(ref _iniciado, 1) == 1) return 3;
            var opciones = Opciones(Marshal.PtrToStringUni(argumento) ?? "");
            if (!opciones.TryGetValue("tuberia", out string? tuberia) || tuberia.Length == 0)
            {
                _iniciado = 0;
                return -2;
            }
            if (opciones.TryGetValue("registro", out string? registro)) Registro.Abrir(registro);
            Registro.Apunta($"agente arrancando en pid {Environment.ProcessId} ({Environment.ProcessPath}), .NET {Environment.Version}");
            if (opciones.TryGetValue("rules", out string? rules)) Azar.Situar("rules", rules);
            foreach (var (clave, sitio) in opciones)
                if (clave.StartsWith("azar_", StringComparison.OrdinalIgnoreCase)) Azar.Situar(clave[5..], sitio);
            foreach (var (clave, valor) in opciones)                                 // [E3b] mapa de memoria de este build
                if (clave.StartsWith("mapa_", StringComparison.OrdinalIgnoreCase)) Mapa.Fijar(clave[5..], valor);
            Entradas.FocoFijo = opciones.GetValueOrDefault("foco_fijo", "0") == "1";
            bool gancho = opciones.GetValueOrDefault("ganchos", "1") != "0" && HiloPrincipal.Instalar();
            Canal.Arrancar(tuberia);
            Registro.Apunta(gancho ? "gancho del hilo principal instalado (SDL_PollEvent)" : "sin gancho del hilo principal");
            return gancho ? 1 : 2;
        }
        catch (Exception e)
        {
            Registro.Apunta("FALLO al arrancar: " + e);
            _iniciado = 0;
            return -1;
        }
    }

    private static Dictionary<string, string> Opciones(string texto)
    {
        var salida = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string par in texto.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            int corte = par.IndexOf('=');
            if (corte > 0) salida[par[..corte].Trim()] = par[(corte + 1)..].Trim();
        }
        return salida;
    }
}
