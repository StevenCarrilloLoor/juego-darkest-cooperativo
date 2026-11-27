using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;

namespace DDCoop.Nucleo.Componentes;

// MODELO DE HILOS (docs\DISENO-DEMONIO.md, seccion 3): cada demonio tiene UN bucle de actor de un solo hilo.
// Todo el estado de los componentes se toca SOLO desde ese hilo. Los hilos de entrada/salida (sockets, disco,
// calculo de huellas) nunca tocan estado: encolan un trabajo en el bucle. El tiempo y los temporizadores salen
// SIEMPRE de aqui (IReloj / IBucle), nunca de DateTime.Now, Stopwatch, Task.Delay ni System.Threading.Timer:
// asi las pruebas mueven el reloj a mano y son deterministas.

/// <summary>Reloj. <c>AhoraMs</c> es monotono (plazos, latidos, expiraciones); <c>AhoraUtc</c> es el de pared
/// (solo para sellar entradas del diario y ensenar fechas: jamas para decidir nada).</summary>
public interface IReloj
{
    long AhoraMs { get; }
    DateTimeOffset AhoraUtc { get; }
}

/// <summary>Un temporizador programado en el bucle. <c>Dispose</c> = <c>Cancelar</c>.</summary>
public interface ITemporizador : IDisposable
{
    /// <summary>True mientras pueda dispararse todavia.</summary>
    bool Pendiente { get; }

    /// <summary>Lo anula. Si ya esta en ejecucion, esa ejecucion termina; no habra mas.</summary>
    void Cancelar();
}

/// <summary>
/// El bucle de actor del demonio. <c>Encolar</c> y los <c>Programar*</c> se pueden llamar desde cualquier hilo;
/// el trabajo y los temporizadores se ejecutan SIEMPRE en el hilo del bucle, de uno en uno y en orden.
/// Un <c>await</c> hecho desde el bucle reanuda en el bucle (instala un SynchronizationContext).
/// Implementaciones: <see cref="BucleDeHilo"/> (real) y <c>DDCoop.Nucleo.Dobles.BucleManual</c> (pruebas).
/// </summary>
public interface IBucle
{
    IReloj Reloj { get; }

    /// <summary>True si el que pregunta esta en el hilo del bucle.</summary>
    bool EnElBucle { get; }

    void Encolar(Action trabajo);

    /// <summary>Ejecuta <paramref name="accion"/> una vez, pasado <paramref name="retraso"/>.</summary>
    ITemporizador Programar(TimeSpan retraso, Action accion);

    /// <summary>Ejecuta <paramref name="accion"/> cada <paramref name="periodo"/> (el primero, tras un periodo).</summary>
    ITemporizador ProgramarPeriodico(TimeSpan periodo, Action accion);
}

public static class ExtensionesDeBucle
{
    /// <summary>Lanza si no se esta en el hilo del bucle. Ponerlo al principio de todo metodo publico de un
    /// componente que toque estado: convierte una carrera silenciosa en un fallo ruidoso.</summary>
    public static void ExigirBucle(this IBucle bucle, [CallerMemberName] string quien = "")
    {
        if (!bucle.EnElBucle)
            throw new InvalidOperationException($"{quien} debe llamarse desde el hilo del bucle del demonio.");
    }

    /// <summary>Encola y devuelve una tarea que termina cuando el trabajo se ha ejecutado en el bucle (o falla
    /// con su excepcion). Para quien llama desde fuera: la consola, un hilo de E/S, una prueba.</summary>
    public static Task<T> EncolarAsync<T>(this IBucle bucle, Func<T> trabajo)
    {
        var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        bucle.Encolar(() =>
        {
            try
            {
                tcs.SetResult(trabajo());
            }
            catch (Exception ex)
            {
                tcs.SetException(ex);
            }
        });
        return tcs.Task;
    }

    public static Task EncolarAsync(this IBucle bucle, Action trabajo) =>
        bucle.EncolarAsync(() =>
        {
            trabajo();
            return true;
        });
}

/// <summary>Reloj real: monotono por <see cref="Stopwatch"/> (0 al crearlo) y de pared por el sistema.</summary>
public sealed class RelojSistema : IReloj
{
    private readonly long _origen = Stopwatch.GetTimestamp();
    public long AhoraMs => (long)Stopwatch.GetElapsedTime(_origen).TotalMilliseconds;
    public DateTimeOffset AhoraUtc => DateTimeOffset.UtcNow;
}

/// <summary>Temporizador comun a los dos bucles.</summary>
internal sealed class Temporizador(Action accion, long venceMs, long periodoMs) : ITemporizador
{
    private volatile bool _cancelado;
    private volatile bool _agotado;

    public Action Accion { get; } = accion;
    public long VenceMs { get; set; } = venceMs;
    public long PeriodoMs { get; } = periodoMs;
    public bool Cancelado => _cancelado;
    public bool Pendiente => !_cancelado && !_agotado;
    public void MarcarAgotado() => _agotado = true;
    public void Cancelar() => _cancelado = true;
    public void Dispose() => Cancelar();
}

/// <summary>Cola de temporizadores por vencimiento; a igual vencimiento, por orden de alta. NO es segura entre
/// hilos: cada bucle la protege con su candado.</summary>
internal sealed class ColaDeTemporizadores
{
    private readonly PriorityQueue<Temporizador, (long Vence, long Orden)> _cola = new();
    private long _orden;

    public void Anadir(Temporizador t) => _cola.Enqueue(t, (t.VenceMs, _orden++));

    /// <summary>Vencimiento del proximo temporizador vivo, si hay alguno.</summary>
    public bool ProximoVencimiento(out long venceMs)
    {
        while (_cola.TryPeek(out var t, out var prioridad))
        {
            if (t.Cancelado)
            {
                _cola.Dequeue();
                continue;
            }

            venceMs = prioridad.Vence;
            return true;
        }

        venceMs = 0;
        return false;
    }

    /// <summary>Saca el siguiente temporizador vivo ya vencido (y reprograma el periodico), o null.</summary>
    public Temporizador? SacarVencido(long ahoraMs)
    {
        while (_cola.TryPeek(out var t, out var prioridad))
        {
            if (t.Cancelado)
            {
                _cola.Dequeue();
                continue;
            }

            if (prioridad.Vence > ahoraMs) return null;
            _cola.Dequeue();
            if (t.PeriodoMs > 0)
            {
                // Tras un atasco no se recuperan los disparos perdidos: uno ahora y el siguiente dentro de un periodo.
                var siguiente = prioridad.Vence + t.PeriodoMs;
                if (siguiente <= ahoraMs) siguiente = ahoraMs + t.PeriodoMs;
                t.VenceMs = siguiente;
                Anadir(t);
            }
            else
            {
                t.MarcarAgotado();
            }

            return t;
        }

        return null;
    }
}

/// <summary>Hace que un <c>await</c> iniciado en el bucle reanude en el bucle.</summary>
internal sealed class ContextoDeBucle(IBucle bucle) : SynchronizationContext
{
    public override void Post(SendOrPostCallback d, object? state) => bucle.Encolar(() => d(state));

    public override void Send(SendOrPostCallback d, object? state)
    {
        if (bucle.EnElBucle)
        {
            d(state);
            return;
        }

        using var hecho = new ManualResetEventSlim();
        ExceptionDispatchInfo? error = null;
        bucle.Encolar(() =>
        {
            try
            {
                d(state);
            }
            catch (Exception ex)
            {
                error = ExceptionDispatchInfo.Capture(ex);
            }
            finally
            {
                hecho.Set();
            }
        });
        hecho.Wait();
        error?.Throw();
    }

    public override SynchronizationContext CreateCopy() => this;
}

/// <summary>
/// El bucle real: un hilo propio que ejecuta, en orden, los temporizadores vencidos y el trabajo encolado.
/// Necesita un reloj de tiempo real (<see cref="RelojSistema"/>). Una excepcion en un trabajo NO mata el bucle:
/// se entrega a <c>alFallar</c> y se sigue con el siguiente.
/// </summary>
public sealed class BucleDeHilo : IBucle, IDisposable
{
    private readonly object _candado = new();
    private readonly Queue<Action> _cola = new();
    private readonly ColaDeTemporizadores _temporizadores = new();
    private readonly Action<Exception>? _alFallar;
    private readonly Thread _hilo;
    private bool _iniciado;
    private bool _detener;

    public BucleDeHilo(IReloj? reloj = null, string nombre = "ddcoop-bucle", Action<Exception>? alFallar = null)
    {
        Reloj = reloj ?? new RelojSistema();
        _alFallar = alFallar;
        _hilo = new Thread(Correr) { IsBackground = true, Name = nombre };
    }

    public IReloj Reloj { get; }
    public bool EnElBucle => Thread.CurrentThread == _hilo;

    /// <summary>Arranca el hilo. Lo encolado antes de arrancar se ejecuta al arrancar.</summary>
    public void Iniciar()
    {
        lock (_candado)
        {
            if (_iniciado) return;
            _iniciado = true;
        }

        _hilo.Start();
    }

    public void Encolar(Action trabajo)
    {
        ArgumentNullException.ThrowIfNull(trabajo);
        lock (_candado)
        {
            if (_detener) return;
            _cola.Enqueue(trabajo);
            Monitor.Pulse(_candado);
        }
    }

    public ITemporizador Programar(TimeSpan retraso, Action accion) => Crear(retraso, 0, accion);

    public ITemporizador ProgramarPeriodico(TimeSpan periodo, Action accion)
    {
        if (periodo < TimeSpan.FromMilliseconds(1))
            throw new ArgumentOutOfRangeException(nameof(periodo), "El periodo minimo es 1 ms.");
        return Crear(periodo, (long)periodo.TotalMilliseconds, accion);
    }

    private Temporizador Crear(TimeSpan retraso, long periodoMs, Action accion)
    {
        ArgumentNullException.ThrowIfNull(accion);
        var t = new Temporizador(accion, Reloj.AhoraMs + Math.Max(0, (long)retraso.TotalMilliseconds), periodoMs);
        lock (_candado)
        {
            _temporizadores.Anadir(t);
            Monitor.Pulse(_candado);
        }

        return t;
    }

    /// <summary>Pide parar y espera a que el hilo termine el trabajo en curso. Lo que quede encolado se pierde.</summary>
    public void Detener(TimeSpan? espera = null)
    {
        bool iniciado;
        lock (_candado)
        {
            _detener = true;
            iniciado = _iniciado;
            Monitor.PulseAll(_candado);
        }

        if (iniciado && !EnElBucle) _hilo.Join(espera ?? TimeSpan.FromSeconds(5));
    }

    public void Dispose() => Detener();

    private void Correr()
    {
        SynchronizationContext.SetSynchronizationContext(new ContextoDeBucle(this));
        while (true)
        {
            Action trabajo;
            lock (_candado)
            {
                while (true)
                {
                    if (_detener) return;
                    var ahora = Reloj.AhoraMs;
                    var vencido = _temporizadores.SacarVencido(ahora);
                    if (vencido is not null)
                    {
                        trabajo = vencido.Accion;
                        break;
                    }

                    if (_cola.Count > 0)
                    {
                        trabajo = _cola.Dequeue();
                        break;
                    }

                    var espera = _temporizadores.ProximoVencimiento(out var vence)
                        ? (int)Math.Clamp(vence - ahora, 1, int.MaxValue)
                        : Timeout.Infinite;
                    Monitor.Wait(_candado, espera);
                }
            }

            try
            {
                trabajo();
            }
            catch (Exception ex)
            {
                try
                {
                    _alFallar?.Invoke(ex);
                }
                catch
                {
                    // El avisador de fallos no puede tumbar el bucle.
                }
            }
        }
    }
}
