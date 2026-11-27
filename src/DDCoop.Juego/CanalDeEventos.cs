using System.Runtime.InteropServices;

namespace DDCoop.Juego;

/// <summary>
/// Por donde se MANDAN los eventos de SDL al juego. Hoy hay una implementacion por hilo remoto a
/// SDL2.dll!SDL_PushEvent (como el laboratorio). Esta detras de una interfaz para poder cambiarla luego por el
/// agente gestionado (que los meteria desde el hilo principal) sin tocar <see cref="EmisorSdl"/>.
/// </summary>
public interface ICanalDeEventos : IDisposable
{
    /// <summary>Mete un evento (56 bytes) en la cola de SDL del juego. Devuelve 1 si SDL lo acepto.</summary>
    int Empujar(ReadOnlySpan<byte> evento);
}

/// <summary>
/// Implementacion por HILO REMOTO: escribe el evento en la memoria del juego y llama a SDL2.dll!SDL_PushEvent con
/// CreateRemoteThread (funcion exportada de UN argumento). Porte de sdl_remoto.Juego.empujar. Funciona sin foco,
/// con la ventana tapada y sin mover el raton del dueno. No inyecta ninguna DLL ni codigo: solo datos y una
/// llamada a una funcion que SDL ya exporta.
/// </summary>
public sealed class CanalPorHiloRemoto : ICanalDeEventos
{
    private readonly nint _h;
    private readonly nint _bloque;
    private readonly nint _pushEvent;
    private bool _cerrado;

    public CanalPorHiloRemoto(uint pid)
    {
        _h = Nativo.OpenProcess(Nativo.AccesoInyeccion, false, pid);
        if (_h == 0) throw new FalloNativo($"no puedo abrir el proceso {pid} (error {Marshal.GetLastWin32Error()})");
        try
        {
            (nint baseSdl, string ruta) = ModuloSdl();
            uint rva = Pe.Exportaciones(ruta).TryGetValue("SDL_PushEvent", out uint r)
                ? r : throw new FalloNativo("SDL2.dll no exporta SDL_PushEvent");
            _pushEvent = baseSdl + (nint)rva;
            _bloque = Nativo.VirtualAllocEx(_h, 0, 4096, Nativo.MemReservarConfirmar, Nativo.PaginaLecturaEscritura);
            if (_bloque == 0) throw new FalloNativo("no puedo reservar memoria en el juego");
        }
        catch
        {
            Nativo.CloseHandle(_h);
            throw;
        }
    }

    private (nint, string) ModuloSdl()
    {
        nint[] tabla = new nint[1024];
        if (!Nativo.EnumProcessModulesEx(_h, tabla, (uint)(tabla.Length * nint.Size), out uint necesario, 3))
            throw new FalloNativo("no puedo listar los modulos del juego");
        int cuantos = (int)(necesario / (uint)nint.Size);
        var texto = new System.Text.StringBuilder(1024);
        for (int i = 0; i < cuantos && i < tabla.Length; i++)
        {
            texto.Clear();
            Nativo.GetModuleFileNameExW(_h, tabla[i], texto, 1024);
            string ruta = texto.ToString();
            if (ruta.EndsWith("\\SDL2.dll", StringComparison.OrdinalIgnoreCase)) return (tabla[i], ruta);
        }
        throw new FalloNativo("el juego no tiene cargado SDL2.dll");
    }

    public int Empujar(ReadOnlySpan<byte> evento)
    {
        byte[] datos = new byte[EntradaSdl.Tamano];
        evento[..Math.Min(evento.Length, datos.Length)].CopyTo(datos);
        if (!Nativo.WriteProcessMemory(_h, _bloque, datos, (nuint)datos.Length, out _))
            throw new FalloNativo("no puedo escribir el evento en el juego");
        nint hilo = Nativo.CreateRemoteThread(_h, 0, 0, _pushEvent, _bloque, 0, 0);
        if (hilo == 0) throw new FalloNativo($"no puedo crear el hilo en el juego (error {Marshal.GetLastWin32Error()})");
        try
        {
            Nativo.WaitForSingleObject(hilo, 3000);
            Nativo.GetExitCodeThread(hilo, out uint codigo);
            return (int)codigo;
        }
        finally { Nativo.CloseHandle(hilo); }
    }

    public void Dispose()
    {
        if (_cerrado) return;
        _cerrado = true;
        if (_bloque != 0) Nativo.VirtualFreeEx(_h, _bloque, 0, Nativo.MemLiberar);
        if (_h != 0) Nativo.CloseHandle(_h);
    }
}

/// <summary>
/// Canal que solo APUNTA los eventos (no los manda a ningun proceso). Para generar y comparar vectores en pruebas.
/// </summary>
public sealed class CanalDePrueba : ICanalDeEventos
{
    public List<byte[]> Eventos { get; } = new();
    public int Empujar(ReadOnlySpan<byte> evento) { Eventos.Add(evento.ToArray()); return 1; }
    public void Dispose() { }
}
