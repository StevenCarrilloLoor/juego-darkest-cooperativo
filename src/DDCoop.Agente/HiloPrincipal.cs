using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace DDCoop.Agente;

/// <summary>
/// Ejecucion de trabajo en el HILO PRINCIPAL del juego. El juego lee toda su entrada con SDL_PollEvent, una o
/// varias veces por fotograma y siempre desde su hilo principal: se cambia la entrada de la tabla de
/// importaciones (IAT) por la que Darkest.exe llama a SDL2.dll!SDL_PollEvent para que pase antes por aqui. No se
/// toca ni un byte de codigo del juego ni de SDL: solo un puntero de 8 bytes de la IAT.
/// Regla de hilos del proyecto: las estructuras del juego solo se tocan desde aqui (cola que se vacia en cada
/// llamada); nunca desde el hilo de la tuberia.
/// </summary>
internal static unsafe class HiloPrincipal
{
    private static delegate* unmanaged[Cdecl]<nint, int> _original;
    private static nint _entrada;
    private static readonly ConcurrentQueue<Action> Cola = new();
    private static long _llamadas;
    private static long _trabajos;
    private static long _fallos;
    private static uint _hilo;

    public static bool Instalado => _entrada != 0;
    public static long Llamadas => Interlocked.Read(ref _llamadas);
    public static long Trabajos => Interlocked.Read(ref _trabajos);
    public static long Fallos => Interlocked.Read(ref _fallos);
    public static uint Hilo => _hilo;

    public static bool Instalar()
    {
        if (_entrada != 0) return true;
        nint exe = Nativo.GetModuleHandleW(null);
        nint entrada = Nativo.EntradaDeImportacion(exe, "SDL2.dll", "SDL_PollEvent");
        if (entrada == 0) return false;
        _original = (delegate* unmanaged[Cdecl]<nint, int>)(*(nint*)entrada);
        delegate* unmanaged[Cdecl]<nint, int> mio = &Interceptado;
        if (!Nativo.VirtualProtect(entrada, 8, Nativo.PaginaLecturaEscritura, out uint anterior)) return false;
        Volatile.Write(ref *(nint*)entrada, (nint)mio);          // 8 bytes alineados: escritura atomica en x64
        Nativo.VirtualProtect(entrada, 8, anterior, out _);
        _entrada = entrada;
        return true;
    }

    /// <summary>Devuelve la IAT a como estaba. El juego sigue funcionando igual que sin agente.</summary>
    public static bool Desinstalar()
    {
        if (_entrada == 0) return true;
        if (!Nativo.VirtualProtect(_entrada, 8, Nativo.PaginaLecturaEscritura, out uint anterior)) return false;
        Volatile.Write(ref *(nint*)_entrada, (nint)_original);
        Nativo.VirtualProtect(_entrada, 8, anterior, out _);
        _entrada = 0;
        return true;
    }

    /// <summary>Encola un trabajo y espera a que el hilo principal lo ejecute. Lanza TimeoutException si el
    /// juego no pasa por SDL_PollEvent en ese plazo (p. ej. esta cargando) y relanza lo que lance el trabajo.</summary>
    public static T Ejecutar<T>(Func<T> trabajo, int plazoMs = 5000)
    {
        if (_entrada == 0) throw new InvalidOperationException("el gancho del hilo principal no esta instalado");
        if (_hilo != 0 && Nativo.GetCurrentThreadId() == _hilo) return trabajo();
        var hecho = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        Cola.Enqueue(() =>
        {
            try { hecho.SetResult(trabajo()); }
            catch (Exception e) { hecho.SetException(e); }
        });
        if (!hecho.Task.Wait(plazoMs)) throw new TimeoutException($"el hilo principal no atendio en {plazoMs} ms");
        return hecho.Task.GetAwaiter().GetResult();
    }

    /// <summary>Encola un trabajo SIN esperar a que se haga (el hilo principal lo ejecuta en su proxima pasada).</summary>
    public static void Encolar(Action trabajo)
    {
        if (_entrada == 0) throw new InvalidOperationException("el gancho del hilo principal no esta instalado");
        Cola.Enqueue(trabajo);
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    private static int Interceptado(nint evento)
    {
        try
        {
            if (_hilo == 0) _hilo = Nativo.GetCurrentThreadId();
            Interlocked.Increment(ref _llamadas);
            int tope = 64;                                       // como mucho 64 trabajos por llamada: no congelar el juego
            while (tope-- > 0 && Cola.TryDequeue(out Action? trabajo))
            {
                trabajo();
                Interlocked.Increment(ref _trabajos);
            }
            Entradas.MeterVencidos();                            // eventos propios programados cuyo momento ha llegado
        }
        catch (Exception e)
        {
            Interlocked.Increment(ref _fallos);
            Registro.Apunta("FALLO en el hilo principal: " + e);
        }
        int hay = _original(evento);
        if (hay != 0 && evento != 0)
        {
            try { Entradas.Examinar((byte*)evento); }
            catch (Exception e)
            {
                Interlocked.Increment(ref _fallos);
                Registro.Apunta("FALLO en la porteria de entrada: " + e);
            }
        }
        return hay;
    }
}
