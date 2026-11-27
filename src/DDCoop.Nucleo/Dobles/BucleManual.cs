using System.Diagnostics;
using System.Reflection;

namespace DDCoop.Nucleo.Dobles;

// DOBLES DE PRUEBA del nucleo. Viven en el ensamblado del nucleo (y no en un proyecto aparte) para que cada
// proyecto de pruebas los tenga con solo referenciar DDCoop.Nucleo. No hacen E/S (salvo DatosDePruebas, que
// lee y copia las partidas de prueba, y JuegoDoble, que con una mazmorra simulada guarda su partida en la carpeta de
// perfil). NO usarlos en el ejecutable, con UNA excepcion desde E3a: JuegoDoble detras de la opcion --juego-doble del
// demonio, que existe para las pruebas de punta a punta sin el juego (herramientas\e2e_h3_dobles).

/// <summary>Reloj que solo avanza cuando la prueba lo dice.</summary>
public sealed class RelojManual : IReloj
{
    private readonly DateTimeOffset _origenUtc;
    private long _ms;

    public RelojManual(long inicialMs = 1_000, DateTimeOffset? origenUtc = null)
    {
        _ms = inicialMs;
        _origenUtc = origenUtc ?? new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    }

    public long AhoraMs => Interlocked.Read(ref _ms);
    public DateTimeOffset AhoraUtc => _origenUtc.AddMilliseconds(AhoraMs);

    /// <summary>Pone el reloj en <paramref name="ms"/> SIN disparar temporizadores (eso lo hace
    /// <see cref="BucleManual.Avanzar"/>). Un reloj monotono no retrocede.</summary>
    public void FijarMs(long ms)
    {
        if (ms < AhoraMs) throw new ArgumentException("El reloj monotono no retrocede.", nameof(ms));
        Interlocked.Exchange(ref _ms, ms);
    }
}

/// <summary>
/// Bucle de actor para pruebas: nada se ejecuta hasta que la prueba llama a <see cref="Drenar"/>,
/// <see cref="Ejecutar"/> o <see cref="Avanzar"/>, y el tiempo solo pasa con <see cref="Avanzar"/>. Un unico
/// <c>BucleManual</c> puede servir a VARIOS demonios de la misma prueba: todo queda en una sola cola y el orden
/// es siempre el mismo (determinista). Una excepcion en un trabajo sale por <c>Drenar</c> y rompe la prueba.
/// </summary>
public sealed class BucleManual : IBucle
{
    private readonly object _candado = new();
    private readonly Queue<Action> _cola = new();
    private readonly ColaDeTemporizadores _temporizadores = new();
    private readonly ContextoDeBucle _contexto;
    private int _hiloDueno = Environment.CurrentManagedThreadId;

    public BucleManual(RelojManual? reloj = null)
    {
        RelojManual = reloj ?? new RelojManual();
        _contexto = new ContextoDeBucle(this);
    }

    public RelojManual RelojManual { get; }
    public IReloj Reloj => RelojManual;

    /// <summary>True en el hilo que creo el bucle o que lo dreno por ultima vez (el de la prueba).</summary>
    public bool EnElBucle => Environment.CurrentManagedThreadId == Volatile.Read(ref _hiloDueno);

    /// <summary>Trabajos encolados que aun no se han ejecutado.</summary>
    public int Pendientes
    {
        get
        {
            lock (_candado) return _cola.Count;
        }
    }

    public void Encolar(Action trabajo)
    {
        ArgumentNullException.ThrowIfNull(trabajo);
        lock (_candado) _cola.Enqueue(trabajo);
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
        var t = new Temporizador(accion, RelojManual.AhoraMs + Math.Max(0, (long)retraso.TotalMilliseconds), periodoMs);
        lock (_candado) _temporizadores.Anadir(t);
        return t;
    }

    /// <summary>
    /// Ejecuta, sin mover el reloj, los temporizadores ya vencidos y todo lo encolado (incluido lo que se encole
    /// mientras tanto) hasta que no quede nada. Devuelve cuantos trabajos ejecuto.
    /// </summary>
    public int Drenar(int maxPasos = 1_000_000)
    {
        Volatile.Write(ref _hiloDueno, Environment.CurrentManagedThreadId);
        var previo = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(_contexto);
        try
        {
            var pasos = 0;
            while (true)
            {
                Action? trabajo = null;
                lock (_candado)
                {
                    var vencido = _temporizadores.SacarVencido(RelojManual.AhoraMs);
                    if (vencido is not null) trabajo = vencido.Accion;
                    else if (_cola.Count > 0) trabajo = _cola.Dequeue();
                }

                if (trabajo is null) return pasos;
                if (++pasos > maxPasos)
                    throw new InvalidOperationException("El bucle no se vacia: hay trabajo que se reencola sin fin.");
                trabajo();
            }
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previo);
        }
    }

    /// <summary>Encola y drena: la forma de llamar a un componente "desde el bucle" en una prueba.</summary>
    public void Ejecutar(Action trabajo)
    {
        Encolar(trabajo);
        Drenar();
    }

    /// <summary>
    /// Hace pasar el tiempo: salta de vencimiento en vencimiento (en orden), disparando cada temporizador a su
    /// hora exacta y drenando despues, hasta llegar a ahora + <paramref name="cuanto"/>.
    /// </summary>
    public void Avanzar(TimeSpan cuanto)
    {
        if (cuanto < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(cuanto));
        var destino = RelojManual.AhoraMs + (long)cuanto.TotalMilliseconds;
        Drenar();
        while (true)
        {
            long vence;
            lock (_candado)
            {
                if (!_temporizadores.ProximoVencimiento(out vence) || vence > destino) break;
            }

            if (vence > RelojManual.AhoraMs) RelojManual.FijarMs(vence);
            Drenar();
        }

        RelojManual.FijarMs(destino);
        Drenar();
    }

    /// <summary>
    /// Para lo que depende de hilos de verdad (un <c>Task.Run</c>, un socket): drena en bucle hasta que se cumpla
    /// la condicion o pase el plazo de reloj REAL. No mueve el reloj manual.
    /// </summary>
    public bool DrenarHasta(Func<bool> condicion, TimeSpan plazoReal)
    {
        var cronometro = Stopwatch.StartNew();
        while (true)
        {
            Drenar();
            if (condicion()) return true;
            if (cronometro.Elapsed > plazoReal) return false;
            Thread.Sleep(1);
        }
    }
}

/// <summary>Registro de sucesos que lo guarda todo en memoria, para afirmar sobre ello en las pruebas.</summary>
public sealed class RegistroEnMemoria(IReloj? reloj = null) : IRegistro
{
    private readonly List<Suceso> _sucesos = new();

    public NivelSuceso NivelMinimo { get; set; } = NivelSuceso.Traza;

    public IReadOnlyList<Suceso> Sucesos
    {
        get
        {
            lock (_sucesos) return _sucesos.ToArray();
        }
    }

    public bool Activo(NivelSuceso nivel) => nivel >= NivelMinimo;

    public void Anotar(NivelSuceso nivel, string componente, string codigo, string texto)
    {
        if (!Activo(nivel)) return;
        lock (_sucesos) _sucesos.Add(new Suceso(reloj?.AhoraMs ?? 0, nivel, componente, codigo, texto));
    }

    public bool Hay(string codigo) => Sucesos.Any(s => s.Codigo == codigo);
    public int Cuenta(string codigo) => Sucesos.Count(s => s.Codigo == codigo);

    /// <summary>Todo el registro como texto, para pegarlo en el mensaje de una afirmacion fallida.</summary>
    public string Volcado() =>
        string.Join(Environment.NewLine, Sucesos.Select(s => $"{s.TMs,8} {s.Nivel,-5} {s.Componente,-9} {s.Codigo,-28} {s.Texto}"));
}

/// <summary>
/// Donde estan las partidas de laboratorio COPIADAS para las pruebas (<c>src\tests\datos</c>). La ruta la mete
/// <c>tests\Directory.Build.props</c> en cada ensamblado de pruebas como metadato.
/// </summary>
public static class DatosDePruebas
{
    /// <summary>Carpeta <c>tests\datos</c>. Pasar <c>typeof(UnaClaseDePrueba).Assembly</c>.</summary>
    public static string Carpeta(Assembly ensambladoDePruebas)
    {
        var ruta = ensambladoDePruebas.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(a => a.Key == "CarpetaDatosDePruebas")?.Value;
        if (string.IsNullOrEmpty(ruta) || !Directory.Exists(ruta))
            throw new InvalidOperationException(
                "No se encuentra la carpeta de datos de pruebas (metadato CarpetaDatosDePruebas): " + (ruta ?? "(sin metadato)"));
        return ruta;
    }

    /// <summary>Un perfil de laboratorio copiado: <c>pueblo-semana1</c> (en el pueblo, sin incursion) o
    /// <c>ruinas-3-salas</c> (dentro de una mazmorra, con <c>persist.raid.json</c> y <c>persist.map.json</c>).</summary>
    public static string Perfil(Assembly ensambladoDePruebas, string nombre)
    {
        var ruta = Path.Combine(Carpeta(ensambladoDePruebas), "perfiles", nombre);
        if (!Directory.Exists(ruta)) throw new DirectoryNotFoundException(ruta);
        return ruta;
    }

    /// <summary>Copia un perfil a una carpeta temporal nueva y devuelve su ruta (para pruebas que escriben).</summary>
    public static string CopiaTemporalDePerfil(Assembly ensambladoDePruebas, string nombre)
    {
        var origen = Perfil(ensambladoDePruebas, nombre);
        var destino = Path.Combine(Path.GetTempPath(), "ddcoop-pruebas", Guid.NewGuid().ToString("N"), "profile_0");
        Directory.CreateDirectory(destino);
        foreach (var fichero in Directory.GetFiles(origen))
            File.Copy(fichero, Path.Combine(destino, Path.GetFileName(fichero)));
        return destino;
    }

    /// <summary>[D1] Una carpeta temporal NUEVA y vacia para una prueba (<c>%TEMP%\ddcoop-pruebas\&lt;nombre&gt;-&lt;azar&gt;</c>),
    /// ya creada. No se borra al acabar: queda de evidencia, como las copias de perfil.</summary>
    public static string CarpetaTemporal(string nombre = "prueba")
    {
        var ruta = Path.Combine(Path.GetTempPath(), "ddcoop-pruebas", nombre + "-" + Guid.NewGuid().ToString("N")[..12]);
        Directory.CreateDirectory(ruta);
        return ruta;
    }
}
