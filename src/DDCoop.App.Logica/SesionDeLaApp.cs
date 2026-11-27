using System.ComponentModel;

namespace DDCoop.App.Logica;

public sealed record ResultadoDeOrden(bool Hecha, string Detalle)
{
    public static ResultadoDeOrden Bien(string detalle = "") => new(true, detalle);
    public static ResultadoDeOrden No(string detalle) => new(false, detalle);
}

/// <summary>
/// LA SESION DE LA APP CON SU DEMONIO: lo lanza (o se engancha a un canal dado), aplica cada linea EVT al
/// <see cref="EstadoDeLaSala"/> y publica la <see cref="VistaDeLaSala"/> nueva (<see cref="AlCambiar"/>), da las
/// ordenes con sentido (reparto, lider, expedicion, decisiones del lider, paridad...) comprobando antes lo que se
/// puede comprobar aqui, y pide <c>estado</c> cada poco para tener nombres y latencias. Seguro entre hilos: las lineas
/// llegan en un hilo del sistema y la ventana lee <see cref="Vista"/> cuando quiere. Se puede reutilizar: cada
/// <see cref="Conectar"/> empieza de cero.
/// </summary>
public sealed class SesionDeLaApp : IDisposable
{
    private const int MaxLineas = 50_000;

    private readonly object _candado = new();
    private readonly List<string> _lineas = new();
    private readonly List<string> _errores = new();
    private EstadoDeLaSala _estado = new();
    private VistaDeLaSala _vista = VistaDeLaSala.Inicial;
    private ICanalDelDemonio? _canal;
    private Timer? _refresco;
    private int _generacion;
    private int _descartadas;
    private long _ultimoEstado;

    public SesionDeLaApp(RegistroDeLaApp? registro = null, TimeSpan? refresco = null)
    {
        Registro = registro;
        Refresco = refresco ?? TimeSpan.FromSeconds(5);
    }

    public RegistroDeLaApp? Registro { get; }

    /// <summary>Cada cuanto se pide <c>estado</c> estando en la sala.</summary>
    public TimeSpan Refresco { get; }

    public PlanDeSesion? Plan { get; private set; }

    /// <summary>[M1] Los nombres del juego real (habilidades, enemigos, objetos) para contar las acciones en llano; se
    /// fijan ANTES de <see cref="Conectar"/> (los pone <see cref="AppCooperativa"/> con el juego real).</summary>
    public NombresDelJuego Nombres { get; set; } = NombresDelJuego.Ninguno;

    public ICanalDelDemonio? Canal => _canal;

    public VistaDeLaSala Vista => Volatile.Read(ref _vista);

    public bool EnMarcha => _canal is { Vivo: true };

    /// <summary>La vista ha cambiado (en el hilo de quien la cambio: la ventana debe pasar a su hilo).</summary>
    public event Action<VistaDeLaSala>? AlCambiar;

    /// <summary>Una linea EVT ya aplicada, con la vista resultante (para los jugadores automaticos y las pruebas).</summary>
    public event Action<LineaEvt, VistaDeLaSala>? AlEvento;

    /// <summary>Total de lineas recibidas en esta sesion (tambien las que ya no se guardan).</summary>
    public int NumeroDeLineas
    {
        get
        {
            lock (_candado) return _descartadas + _lineas.Count;
        }
    }

    /// <summary>Las lineas recibidas desde la numero <paramref name="desde"/> (0 = la primera de la sesion).</summary>
    public IReadOnlyList<string> Lineas(int desde = 0)
    {
        lock (_candado)
        {
            var i = Math.Max(0, desde - _descartadas);
            return i >= _lineas.Count ? [] : _lineas.GetRange(i, _lineas.Count - i).ToArray();
        }
    }

    public IReadOnlyList<string> Errores()
    {
        lock (_candado) return _errores.ToArray();
    }

    // -------------------------------------------------------------------------------------------------------------
    // Arrancar y terminar
    // -------------------------------------------------------------------------------------------------------------

    /// <summary>Valida el plan y lanza <c>DDCoop.Demonio.exe</c> con el. [H5b] Con el juego real el demonio lo abre
    /// antes de abrir la sala; preparar la raiz espejo y el perfil es cosa de <see cref="AppCooperativa"/>
    /// (<see cref="PreparacionDelJuego"/>), que lo hace antes de llamar aqui.</summary>
    public ResultadoDeOrden Arrancar(PlanDeSesion plan, string ejecutableDelDemonio)
    {
        var problemas = ArgumentosDelDemonio.Validar(plan);
        if (problemas.Count > 0) return ResultadoDeOrden.No(string.Join(" ", problemas));
        return Conectar(new ProcesoDelDemonio(ejecutableDelDemonio, ArgumentosDelDemonio.Construir(plan)), plan);
    }

    /// <summary>Se engancha a un canal (el de un proceso, o uno de pega en las pruebas) y lo arranca.</summary>
    public ResultadoDeOrden Conectar(ICanalDelDemonio canal, PlanDeSesion? plan = null)
    {
        int generacion;
        lock (_candado)
        {
            if (_canal is { Vivo: true }) return ResultadoDeOrden.No("Ya hay una partida en marcha: sal de ella antes.");
            _refresco?.Dispose();
            _refresco = null;
            _canal?.Dispose();
            generacion = ++_generacion;
            _estado = new EstadoDeLaSala(nombres: Nombres);
            _lineas.Clear();
            _errores.Clear();
            _descartadas = 0;
            Plan = plan;
            _canal = canal;
        }

        canal.AlRecibirLinea += l => Recibir(generacion, l);
        canal.AlRecibirError += e => RecibirError(generacion, e);
        canal.AlTerminar += c => AlTerminarElDemonio(generacion, c);
        Registro?.EmpezarEventos(plan is null ? "sesion" : plan.Modo == ModoDeSala.Crear ? "anfitrion" : "unirse");
        Registro?.Anotar("info", "sesion", "Arranca el demonio: " + canal.Descripcion);
        try
        {
            canal.Arrancar();
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or Win32Exception or UnauthorizedAccessException)
        {
            Registro?.Anotar("error", "sesion", "No se pudo arrancar el demonio: " + ex.Message);
            lock (_candado) Publicar(_estado.Anotar(AvisoDeSala.Error, "No se pudo arrancar el demonio: " + ex.Message));
            DispararCambio();
            lock (_candado) _canal = null;
            return ResultadoDeOrden.No("No se pudo arrancar el demonio: " + ex.Message);
        }

        lock (_candado)
        {
            Publicar(_estado.Arrancado(canal.Pid is { } pid ? $"pid {pid}" : canal.Descripcion, juegoEntraAlAbrir: plan is not { Juego: JuegoDeLaSala.Real, EntrarEnLaCampana: false }));
            _refresco = new Timer(_ => PedirEstadoSiToca(generacion), null, Refresco, Refresco);
        }

        DispararCambio();
        return ResultadoDeOrden.Bien();
    }

    /// <summary>Pide al demonio que termine y espera (nunca lo mata). True si termino dentro del plazo.</summary>
    public async Task<bool> TerminarAsync(TimeSpan plazo)
    {
        ICanalDelDemonio? canal;
        lock (_candado)
        {
            _refresco?.Dispose();
            _refresco = null;
            canal = _canal;
        }

        if (canal is null) return true;
        Registro?.Anotar("info", "sesion", "Se pide al demonio que termine.");
        var ok = await canal.TerminarAsync(plazo).ConfigureAwait(false);
        if (!ok) Registro?.Anotar("aviso", "sesion", $"El demonio no terminó en {plazo.TotalSeconds:0} s; se deja (nunca se mata un proceso).");
        return ok;
    }

    public void Dispose()
    {
        lock (_candado)
        {
            _refresco?.Dispose();
            _refresco = null;
            _canal?.Dispose(); // cierra su entrada: el demonio termina solo
        }
    }

    // -------------------------------------------------------------------------------------------------------------
    // Ordenes
    // -------------------------------------------------------------------------------------------------------------

    /// <summary>Una orden de consola tal cual (la consola de la pestana Diagnostico y la via de reserva).</summary>
    public ResultadoDeOrden Enviar(string orden)
    {
        var c = _canal;
        if (c is null || !c.Vivo) return ResultadoDeOrden.No("No hay ningún demonio en marcha.");
        if (orden.Contains('\n') || orden.Contains('\r')) return ResultadoDeOrden.No("Una orden es una sola línea.");
        if (orden.Trim().Length == 0) return ResultadoDeOrden.No("La orden está vacía.");
        Registro?.Anotar("info", "orden", orden);
        return c.Escribir(orden) ? ResultadoDeOrden.Bien() : ResultadoDeOrden.No("El demonio no ha aceptado la orden (¿ha terminado?).");
    }

    public ResultadoDeOrden PedirEstado() => Enviar("estado");

    public ResultadoDeOrden RevalidarParidad() => Enviar("paridad");

    public ResultadoDeOrden Publicar() => SoloAnfitrion("publicar la partida") ?? Enviar("publicar");

    public ResultadoDeOrden FijarReparto(PlanDeReparto plan)
    {
        if (SoloAnfitrion("repartir los héroes") is { } no) return no;
        var problemas = plan.Problemas();
        if (problemas.Count > 0) return ResultadoDeOrden.No(string.Join(" ", problemas));
        return Enviar(plan.OrdenDeConsola());
    }

    /// <summary>Pasa el testigo de lider a <paramref name="jugador"/> (<c>J2</c>), o a nadie con "" o <c>0</c>.</summary>
    public ResultadoDeOrden FijarLider(string jugador)
    {
        if (SoloAnfitrion("pasar el testigo de líder") is { } no) return no;
        var j = jugador.Trim();
        return Enviar("lider " + (j.Length == 0 ? "0" : j));
    }

    public ResultadoDeOrden AbrirExpedicion()
    {
        if (SoloAnfitrion("abrir la expedición") is { } no) return no;
        var v = Vista;
        if (v.ExpedicionAbierta) return ResultadoDeOrden.No("La expedición ya está abierta.");
        if (v.Reparto.Count == 0) return ResultadoDeOrden.No("Reparte los héroes (y aplica el reparto) antes de abrir la expedición.");
        return Enviar("expedicion abrir");
    }

    public ResultadoDeOrden CerrarExpedicion() => SoloAnfitrion("cerrar la expedición") ?? Enviar("expedicion cerrar");

    public ResultadoDeOrden ReanudarExpedicion() => SoloAnfitrion("reanudar la expedición") ?? Enviar("expedicion reanudar");

    /// <summary>Una decision de LIDER desde la App (via de reserva; en el juego real se decide en el juego).</summary>
    public ResultadoDeOrden DarOrdenDeLider(OpcionDeLider opcion, string? dato = null)
    {
        if (Vista.Turno is not { DeLider: true, Mio: true }) return ResultadoDeOrden.No("Ahora no te toca decidir como líder.");
        try
        {
            return Enviar(OrdenesDelLider.Componer(opcion, dato));
        }
        catch (ArgumentException ex)
        {
            return ResultadoDeOrden.No(ex.Message);
        }
    }

    /// <summary>[Juego de mentira] Juega el turno de tu heroe en el juego de mentira (lo que haria el jugador).</summary>
    public ResultadoDeOrden JugarTurnoDelDoble()
    {
        if (Plan is not { Juego: JuegoDeLaSala.Doble }) return ResultadoDeOrden.No("Solo con el juego de mentira.");
        if (Vista.Turno is not { DeLider: false, Mio: true }) return ResultadoDeOrden.No("Ahora no le toca a ningún héroe tuyo.");
        return Enviar("doble jugar");
    }

    // -------------------------------------------------------------------------------------------------------------
    // Esperas (pruebas y jugadores automaticos)
    // -------------------------------------------------------------------------------------------------------------

    /// <summary>Espera a que la vista cumpla una condicion. Lanza <see cref="TimeoutException"/> con lo ultimo que se
    /// vio si no llega en el plazo.</summary>
    public async Task<VistaDeLaSala> EsperarAsync(Func<VistaDeLaSala, bool> condicion, TimeSpan plazo, string que = "")
    {
        var tcs = new TaskCompletionSource<VistaDeLaSala>(TaskCreationOptions.RunContinuationsAsynchronously);
        void Mirar(VistaDeLaSala v)
        {
            if (condicion(v)) tcs.TrySetResult(v);
        }

        AlCambiar += Mirar;
        try
        {
            Mirar(Vista);
            var gana = await Task.WhenAny(tcs.Task, Task.Delay(plazo)).ConfigureAwait(false);
            if (gana != tcs.Task)
            {
                var v = Vista;
                throw new TimeoutException($"No llegó «{que}» en {plazo.TotalSeconds:0} s. Fase {v.Fase}, indicador «{v.Indicador}». Últimas líneas: "
                                           + string.Join(" | ", Lineas(Math.Max(0, NumeroDeLineas - 6))));
            }

            return await tcs.Task.ConfigureAwait(false);
        }
        finally
        {
            AlCambiar -= Mirar;
        }
    }

    /// <summary>Espera una linea EVT que cumpla una condicion (mirando tambien las ya recibidas desde
    /// <paramref name="desde"/>).</summary>
    public async Task<LineaEvt> EsperarLineaAsync(Func<LineaEvt, bool> condicion, TimeSpan plazo, string que = "", int desde = 0)
    {
        var tcs = new TaskCompletionSource<LineaEvt>(TaskCreationOptions.RunContinuationsAsynchronously);
        void Mirar(LineaEvt l, VistaDeLaSala _)
        {
            if (condicion(l)) tcs.TrySetResult(l);
        }

        AlEvento += Mirar;
        try
        {
            foreach (var cruda in Lineas(desde))
                if (LineaEvt.Leer(cruda) is { } l && condicion(l))
                    tcs.TrySetResult(l);
            var gana = await Task.WhenAny(tcs.Task, Task.Delay(plazo)).ConfigureAwait(false);
            if (gana != tcs.Task)
                throw new TimeoutException($"No llegó la línea «{que}» en {plazo.TotalSeconds:0} s. Últimas: " + string.Join(" | ", Lineas(Math.Max(0, NumeroDeLineas - 6))));
            return await tcs.Task.ConfigureAwait(false);
        }
        finally
        {
            AlEvento -= Mirar;
        }
    }

    // -------------------------------------------------------------------------------------------------------------
    // Lo que llega del demonio
    // -------------------------------------------------------------------------------------------------------------

    private void Recibir(int generacion, string cruda)
    {
        LineaEvt? linea;
        VistaDeLaSala antes;
        ICanalDelDemonio? canal;
        lock (_candado)
        {
            if (generacion != _generacion) return;
            _lineas.Add(cruda);
            if (_lineas.Count > MaxLineas)
            {
                _lineas.RemoveRange(0, 5_000);
                _descartadas += 5_000;
            }

            Registro?.Evento(cruda);
            antes = _vista;
            canal = _canal;
            linea = LineaEvt.Leer(cruda);
            if (linea is not null) Publicar(_estado.Aplicar(linea));
        }

        if (linea is not null)
        {
            var v = Vista;
            if (linea.Codigo is "ADMITIDO" or "JUGADOR_ADMITIDO" or "JUGADOR_PERDIDO" or "ESCUCHANDO") PedirEstadoSiToca(generacion, forzar: true);
            if (DebePedirHeroes(linea, antes, v) && canal is not null)
            {
                // [H5b] Los nombres y las clases de los heroes salen de la PARTIDA del juego (orden «heroes» del demonio:
                // lineas HEROES y GRUPO). Se piden solos cuando el juego acaba de entrar en una partida.
                Registro?.Anotar("info", "sesion", "Se piden al juego los nombres de los héroes (heroes).");
                canal.Escribir("heroes");
            }

            AlEvento?.Invoke(linea, v);
        }

        DispararCambio();
    }

    /// <summary>[H5b] ¿Hay que pedir al juego los nombres de los heroes tras esta linea? Cuando el juego del anfitrion
    /// entra en su campana (JUEGO_DENTRO), cuando el de quien se une carga la partida del anfitrion (PERFIL_INSTALADO
    /// con juego real) y al abrirse la expedicion (el grupo de la mazmorra es ya el definitivo).</summary>
    internal static bool DebePedirHeroes(LineaEvt l, VistaDeLaSala antes, VistaDeLaSala despues) => l.Codigo switch
    {
        "JUEGO_DENTRO" => true,
        "PERFIL_INSTALADO" => despues.JuegoReal != EstadoDelJuego.Ninguno,
        "EXPEDICION" => despues.ExpedicionAbierta && !antes.ExpedicionAbierta && despues.JuegoReal != EstadoDelJuego.Ninguno,
        _ => false,
    };

    private void RecibirError(int generacion, string cruda)
    {
        lock (_candado)
        {
            if (generacion != _generacion) return;
            _errores.Add(cruda);
            var nivel = cruda.StartsWith("ERROR", StringComparison.Ordinal) || cruda.StartsWith("ddcoop-demonio:", StringComparison.Ordinal) ? AvisoDeSala.Error : AvisoDeSala.Aviso;
            Registro?.Anotar(nivel, "demonio", cruda);
            Publicar(_estado.Anotar(nivel, "Demonio: " + cruda));
        }

        DispararCambio();
    }

    private void AlTerminarElDemonio(int generacion, int? codigo)
    {
        lock (_candado)
        {
            if (generacion != _generacion) return;
            _refresco?.Dispose();
            _refresco = null;
            Registro?.Anotar(codigo == 0 ? "info" : "aviso", "sesion", $"El demonio ha terminado (código {codigo?.ToString() ?? "?"}).");
            Publicar(_estado.Terminado(codigo));
        }

        DispararCambio();
    }

    private void PedirEstadoSiToca(int generacion, bool forzar = false)
    {
        ICanalDelDemonio? canal;
        lock (_candado)
        {
            if (generacion != _generacion) return;
            if (_vista.Fase != FaseDeSala.EnSala) return;
            var ahora = Environment.TickCount64;
            if (!forzar && ahora - _ultimoEstado < Refresco.TotalMilliseconds / 2) return;
            _ultimoEstado = ahora;
            canal = _canal;
        }

        canal?.Escribir("estado");
    }

    private ResultadoDeOrden? SoloAnfitrion(string que) =>
        Vista.SoyAnfitrion ? null : ResultadoDeOrden.No($"Solo el anfitrión puede {que}.");

    private void Publicar(VistaDeLaSala v) => Volatile.Write(ref _vista, v);

    private void DispararCambio() => AlCambiar?.Invoke(Vista);
}

/// <summary>
/// JUGADOR AUTOMATICO para el juego de mentira: en cuanto a esta sesion le toca un heroe suyo (<c>TURNO ... mio=si</c>)
/// juega con <c>doble jugar</c> (combate: golpe; campamento: su habilidad); y, si se le da una politica de lider y
/// lleva el testigo, decide la mazmorra. Es lo que hacen los amigos simulados de la App y las pruebas de punta a punta.
/// </summary>
public sealed class AutoJugador : IDisposable
{
    private readonly SesionDeLaApp _sesion;
    private readonly HashSet<int> _turnos = new();
    private readonly HashSet<int> _turnosDeLider = new();
    private readonly object _candado = new();

    public AutoJugador(SesionDeLaApp sesion, PoliticaDelDoble? comoLider = null)
    {
        _sesion = sesion;
        ComoLider = comoLider;
        sesion.AlEvento += AlEvento;
    }

    public PoliticaDelDoble? ComoLider { get; set; }
    public int TurnosJugados { get; private set; }
    public int OrdenesDeLider { get; private set; }

    /// <summary>Los heroes (actor <c>H7</c>) cuyos turnos jugo, en orden.</summary>
    public List<string> Heroes { get; } = new();

    private void AlEvento(LineaEvt l, VistaDeLaSala v)
    {
        if (!l.Si("mio")) return;
        string? orden = null;
        lock (_candado)
        {
            if (l.Codigo == "TURNO" && _turnos.Add(l.Entero("turno")))
            {
                orden = "doble jugar";
                TurnosJugados++;
                Heroes.Add(l["actor"]);
            }
            else if (l.Codigo == "TURNO_LIDER" && ComoLider is { } politica && _turnosDeLider.Add(l.Entero("turno")))
            {
                orden = politica.Orden(l["punto"]);
                if (orden is not null) OrdenesDeLider++;
            }
        }

        if (orden is not null) _sesion.Enviar(orden);
    }

    public void Dispose() => _sesion.AlEvento -= AlEvento;
}
