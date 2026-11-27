using System.Diagnostics;

namespace DDCoop.Juego;

/// <summary>Con que y como lanza el cooperativo SU juego. Ninguna ruta por defecto del dueno: todo se pasa.</summary>
public sealed record OpcionesDeLanzamiento
{
    /// <summary>RAIZ ESPEJO: directorio de trabajo del juego (ahi escribe `app.log`); su ejecutable es
    /// `<see cref="Instalacion.SubEjecutable"/>` dentro de ella.</summary>
    public required string Raiz { get; init; }

    /// <summary>Perfil de USUARIO cooperativo: sera el USERPROFILE del juego (sus partidas van a
    /// `Documents\Darkest\profile_N` de aqui dentro).</summary>
    public required string Usuario { get; init; }

    /// <summary>Carpeta de las plantillas de pantalla (`menu`, `ranuras`, `ranura1_ocupada`, `pausa`...).
    /// Hoy son para ventana de 1280x720 en espanol (ARQUITECTURA-v2 seccion 0, C-6).</summary>
    public required string Plantillas { get; init; }

    /// <summary>`DDCoop.Agente.dll` compilado en Release (con su `.runtimeconfig.json` al lado).</summary>
    public required string AgenteDll { get; init; }

    /// <summary>Ranura de campana (1..): hoy solo la 1 tiene plantilla.</summary>
    public int Ranura { get; init; } = 1;

    /// <summary>`-randomseed N` si se da (los generadores se sellan despues con los del anfitrion igualmente).</summary>
    public uint? Semilla { get; init; }

    /// <summary>`-window_pos X Y` si se da (6000,200 = fuera de la pantalla, como el laboratorio).</summary>
    public (int X, int Y)? PosicionDeVentana { get; init; }

    /// <summary>Mas opciones del juego, tal cual.</summary>
    public IReadOnlyList<string> ArgumentosExtra { get; init; } = [];

    public int PlazoDeVentanaMs { get; init; } = 60000;
    public int PlazoDeMenuMs { get; init; } = 90000;

    /// <summary>Variables de entorno que se ponen SOLO al proceso del juego (ademas de USERPROFILE). Por defecto
    /// <see cref="EntornoGrafico"/>.</summary>
    public IReadOnlyDictionary<string, string> Entorno { get; init; } = EntornoGrafico;

    /// <summary>[27-nov-2026] En un portatil con dos graficas cuya pantalla va por la integrada (Intel), el juego usa el
    /// OpenGL de la integrada y, con la ventana fuera de la pantalla, su hilo principal se queda en `SDL_GL_SwapWindow`:
    /// no pasa del fondo del menu (`app.log` parado tras `Music`; es el «no llega al menu» de e2e_paquete del 20-oct-2026).
    /// Con `SHIM_MCCOMPAT=0x800000001` en el entorno del proceso, el atajo de NVIDIA Optimus le da su OpenGL
    /// (`nvoglv64.dll`) y pinta el menu [MEDIDO en el laboratorio el 27-nov-2026: trampa 42, `lab.ENTORNO_GRAFICA`;
    /// `..\..\..\Darkest Laboratorio\investigacion\PORT-26437048.md` 4 a]. Lo mismo que pone `lab.py lanzar`. No cambia
    /// ningun ajuste de Windows ni del controlador. En un PC sin NVIDIA no hace nada [SUPUESTO: es la variable del
    /// controlador de NVIDIA; sin medir en un PC asi].</summary>
    public static readonly IReadOnlyDictionary<string, string> EntornoGrafico =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["SHIM_MCCOMPAT"] = "0x800000001" };

    public string Ejecutable => Path.Combine(Raiz, Instalacion.SubEjecutable);
    public string CarpetaPerfil => Path.Combine(Usuario, "Documents", "Darkest", "profile_" + (Ranura - 1));
    public string RutaDelRegistro => Path.Combine(Raiz, "app.log");

    /// <summary>La linea de opciones del juego: siempre `-skipfeflowintro` (menu en ~14 s) y `-enet_mp` (sin ella una
    /// segunda instancia en la misma maquina se cierra sola) [MEDIDO, AGENTS.md del laboratorio].</summary>
    public IReadOnlyList<string> Argumentos()
    {
        var args = new List<string>();
        if (Semilla is { } s) { args.Add("-randomseed"); args.Add(s.ToString(System.Globalization.CultureInfo.InvariantCulture)); }
        args.Add("-skipfeflowintro");
        args.Add("-enet_mp");
        if (PosicionDeVentana is { } p) { args.Add("-window_pos"); args.Add(p.X.ToString()); args.Add(p.Y.ToString()); }
        args.AddRange(ArgumentosExtra);
        return args;
    }
}

/// <summary>
/// EL LANZADOR DEL COOPERATIVO: arranca el juego (<see cref="ProcesoJuego"/>), carga el agente dentro
/// (<see cref="Inyector.CargarAgente"/>) con la configuracion de SU compilacion (donde estan los generadores de
/// azar, foco fijo) y aplica sus parches de codigo. Devuelve el juego ya en el menu y manejable
/// (<see cref="JuegoEnMarcha"/>). SE NIEGA, explicandolo, si el ejecutable no esta en <see cref="Compilaciones"/>,
/// si Documentos no cuelga de %USERPROFILE% (lo comprueba <see cref="ProcesoJuego.Lanzar"/>: el juego guardaria en
/// las partidas reales) o si falta algo. Si falla con el juego ya abierto, lo CIERRA con WM_CLOSE (nunca lo mata).
/// </summary>
public static class LanzadorCooperativo
{
    /// <summary>Comprobaciones que no abren nada: devuelve la compilacion del ejecutable o lanza diciendo que falta.</summary>
    public static Compilacion Comprobar(OpcionesDeLanzamiento o)
    {
        if (!Directory.Exists(o.Raiz)) throw new FalloNativo("no existe la raiz espejo del juego: " + o.Raiz);
        var compilacion = Compilaciones.DeEjecutable(o.Ejecutable);          // se niega con otro ejecutable
        if (!Directory.Exists(o.Usuario)) throw new FalloNativo("no existe el perfil de usuario cooperativo: " + o.Usuario);
        if (o.Ranura != 1) throw new FalloNativo("de momento solo se maneja la ranura 1 (no hay plantilla de las demas)");
        foreach (string plantilla in new[] { "menu", "ranuras", "ranura1_ocupada", "pausa" })
            if (!File.Exists(Path.Combine(o.Plantillas, plantilla + ".bin")))
                throw new FalloNativo($"falta la plantilla «{plantilla}» en {o.Plantillas}");
        if (!File.Exists(o.AgenteDll)) throw new FalloNativo("no existe el agente: " + o.AgenteDll);
        if (!File.Exists(o.AgenteDll[..^4] + ".runtimeconfig.json"))
            throw new FalloNativo("al agente le falta su .runtimeconfig.json (compilarlo en Release): " + o.AgenteDll);
        return compilacion;
    }

    public static JuegoEnMarcha Lanzar(OpcionesDeLanzamiento o, Action<string>? progreso = null)
    {
        var compilacion = Comprobar(o);
        progreso ??= _ => { };

        // El registro anterior se aparta (nunca se pierde uno): el juego empieza `app.log` de cero.
        string log = o.RutaDelRegistro;
        if (File.Exists(log))
        {
            try { File.Move(log, Path.Combine(o.Raiz, $"app-{DateTime.UtcNow:yyyyMMdd-HHmmss}-ddcoop.log")); }
            catch (IOException) { /* lo tiene abierto otro: el juego lo reutilizara */ }
        }

        var args = o.Argumentos();
        var proceso = ProcesoJuego.Lanzar(o.Ejecutable, o.Raiz, args, userProfile: o.Usuario, entornoExtra: o.Entorno);
        progreso($"lanzado pid={proceso.Pid}");
        Inyector? inyector = null;
        ClienteAgente? agente = null;
        try
        {
            nint hwnd = proceso.EsperarVentana(o.PlazoDeVentanaMs);
            if (hwnd == 0) throw new FalloNativo($"el juego no saco ventana en {o.PlazoDeVentanaMs} ms");
            using (var canalDePaso = new CanalDePrueba())           // EsperarMenu solo lee el registro y la pantalla
                new Operaciones(hwnd, o.Raiz, o.Plantillas, canalDePaso).EsperarMenu(o.PlazoDeMenuMs);
            Thread.Sleep(1000);                                     // recien pintado, el menu aun no atiende
            progreso("en el menu");

            inyector = new Inyector(proceso.Pid);
            string tuberia = $"ddcoop-{proceso.Pid}";
            int iniciado = inyector.CargarAgente(o.AgenteDll, tuberia, Path.Combine(o.Raiz, "agente.log"),
                compilacion.ConfiguracionDelAgente(focoFijo: true));
            if (iniciado != 1)
                throw new FalloNativo($"el agente no arranco con su gancho del hilo principal (Iniciar devolvio {iniciado}: " +
                    "1 = con gancho, 2 = sin gancho, 3 = ya estaba arrancado, negativo = fallo; ver agente.log en la raiz)");
            agente = new ClienteAgente(tuberia);
            if (agente.Ping() != "pong " + proceso.Pid) throw new FalloNativo("el agente no contesta por su tuberia");

            // Parches de codigo de ESTA compilacion (solo si los bytes son los esperados: si no, el agente lo dice).
            var parches = new List<string>();
            foreach (var parche in compilacion.Parches)
            {
                bool aplicado = agente.Parche(parche.Rva, parche.Antes, parche.Despues);
                parches.Add($"{parche.Nombre}={(aplicado ? "aplicado" : "ya")}");
            }

            // Los generadores globales tienen que leerse ya en el menu (los tres valen la -randomseed al arrancar).
            var azar = agente.AzarDeTodos();
            foreach (string nombre in new[] { Compilaciones.Rules, Compilaciones.Presentacion, Compilaciones.Anonimo })
                if (!azar.TryGetValue(nombre, out uint? estado) || estado is null)
                    throw new FalloNativo($"el agente no lee el generador «{nombre}» en el menu");
            agente.DarFoco();                                       // el juego recien lanzado no tiene el foco de verdad
            progreso("agente dentro; " + string.Join(' ', parches));

            var ops = new Operaciones(hwnd, o.Raiz, o.Plantillas, new CanalPorAgente(agente), agente, compilacion: compilacion);
            return new JuegoEnMarcha(o, compilacion, proceso, hwnd, inyector, agente, ops, args, parches);
        }
        catch
        {
            try { agente?.Dispose(); } catch { /* cierre */ }
            try { inyector?.Dispose(); } catch { /* cierre */ }
            try { proceso.CierreNormal(30000); } catch { /* cierre */ }   // WM_CLOSE y esperar; NUNCA matar
            proceso.Dispose();
            throw;
        }
    }
}

/// <summary>
/// El juego del cooperativo EN MARCHA: proceso, ventana, agente dentro y <see cref="Operaciones"/> sobre el canal
/// del agente, mas el seguimiento de su registro. Implementa <see cref="IJuegoControlado"/>, que es lo que el
/// demonio usa. Todo lo que hace esta MEDIDO suelto en las pruebas A-E de `DDCoop.Juego.Pruebas` y junto en
/// `herramientas\e2e_h2`.
/// </summary>
public sealed partial class JuegoEnMarcha : IJuegoControlado
{
    private static readonly string[] TeclasDeAndar = { "right", "left", "up", "down" };

    private readonly object _cerrojo = new();
    private readonly SeguimientoDePantalla _seguimiento = new();
    private readonly Inyector _inyector;
    private RegistroDelJuego.Seguidor? _seguidor;
    private bool _retenida;
    private bool _cerrado;

    // [E3b] El combate: seguimiento por el registro (formacion, contadores, resumen del tramo), la fuente de memoria
    // y los puntos en que el juego se para. Todo bajo _cerrojo salvo las ordenes al agente (que lleva el suyo).
    private readonly SeguimientoDeCombate _combate;
    private readonly IFuenteDeCombate _fuente;
    private GeometriaDeCombate? _geometria;
    private bool _zonasPuestas;
    private (string Clave, long Actividad, long Disco)? _candidato;     // lo visto en el sondeo anterior
    private long _candidatoDesdeMs;
    private string _claveAnunciada = "";
    private int _finalesAlAnunciar;
    private PuntoVisto? _puntoVigente;

    internal JuegoEnMarcha(OpcionesDeLanzamiento opciones, Compilacion compilacion, ProcesoJuego proceso, nint hwnd,
        Inyector inyector, ClienteAgente agente, Operaciones ops, IReadOnlyList<string> argumentos, IReadOnlyList<string> parches)
    {
        Opciones = opciones;
        Compilacion = compilacion;
        Proceso = proceso;
        Hwnd = hwnd;
        _inyector = inyector;
        Agente = agente;
        Ops = ops;
        Argumentos = argumentos;
        Parches = parches;
        _combate = new SeguimientoDeCombate(ops.EsClaseDeHeroe);
        _fuente = new FuenteDeCombatePorAgente(agente);
    }

    public OpcionesDeLanzamiento Opciones { get; }
    public Compilacion Compilacion { get; }
    public ProcesoJuego Proceso { get; }
    public nint Hwnd { get; }
    public ClienteAgente Agente { get; }
    public Operaciones Ops { get; }
    public IReadOnlyList<string> Argumentos { get; }

    /// <summary>`nombre=aplicado|ya` de cada parche de codigo de la compilacion.</summary>
    public IReadOnlyList<string> Parches { get; }

    public uint Pid => Proceso.Pid;
    public string CarpetaPerfil => Opciones.CarpetaPerfil;

    // ---- situacion ---------------------------------------------------------------------------------------------
    public SituacionDelJuego Situacion()
    {
        lock (_cerrojo)
        {
            if (_cerrado || !Proceso.Vive) return SituacionDelJuego.Muerto;
            try
            {
                _seguidor ??= File.Exists(Opciones.RutaDelRegistro) ? new RegistroDelJuego.Seguidor(Opciones.RutaDelRegistro) : null;
                if (_seguidor != null)
                {
                    foreach (var suceso in _seguidor.LeerNuevos())
                    {
                        _seguimiento.Procesar(suceso);
                        // [E3b] Una carga de campana empieza el tramo de cero (lo anterior era el menu u otra partida).
                        if (suceso.Linea.Contains("as_load_campaign", StringComparison.Ordinal)) _combate.Olvidar();
                        _combate.Procesar(suceso);
                        AnotarSucesoDeMazmorra(suceso);              // [H4b]
                    }
                }
            }
            catch (IOException) { /* el registro no se deja leer ahora: vale lo ultimo sabido */ }
            return Foto();
        }
    }

    private SituacionDelJuego Foto() => new(true, _seguimiento.Pantalla, _seguimiento.Zona, _seguimiento.Baldosa,
        _seguimiento.EstadoCombate, _seguimiento.EntradaActiva, _retenida, _seguimiento.Actividad, _seguimiento.Cargas);

    public void IdentificarPantalla()
    {
        if (Situacion() is not { Vivo: true, Pantalla: PantallaDelJuego.Desconocida }) return;
        if (Ops.Coincide("menu"))
            lock (_cerrojo) _seguimiento.Forzar(PantallaDelJuego.Menu);
    }

    // ---- entrada del jugador -----------------------------------------------------------------------------------
    public void RetenerEntrada(bool retenida)
    {
        Agente.Bloquear(retenida);
        lock (_cerrojo) _retenida = retenida;
        if (!retenida) return;
        // Si el jugador tenia una tecla de andar ABAJO al cerrarse la porteria, su «arriba» se anulara y el juego
        // seguiria andando: se le suelta con eventos propios [PLAUSIBLE; sin medir con un jugador de verdad].
        var pasos = new List<RecetasSdl.Paso>();
        foreach (string tecla in TeclasDeAndar) pasos.Add(new RecetasSdl.Paso(0, EntradaSdl.Tecla(0, 1, tecla, false)));
        Ops.Secuencia(pasos);
    }

    // ---- punto de reposo ---------------------------------------------------------------------------------------
    /// <summary>¿Esa situacion PUEDE ser un punto de reposo? (falta ver que nada se mueve y que el disco esta
    /// quieto). Puntos limpios hoy [MEDIDO, docs\EXPERIMENTOS.md X-3]: el menu, el pueblo o una sala aceptando
    /// entrada, y un combate esperando orden. Un pasillo NO (el orden de las tiradas alli aun no esta limpio).</summary>
    public static (bool Candidato, string Descripcion) CandidatoAReposo(SituacionDelJuego s) => s.Pantalla switch
    {
        _ when !s.Vivo => (false, "el juego no esta vivo"),
        PantallaDelJuego.Menu => (true, "menu"),
        PantallaDelJuego.Pueblo => s.EntradaActiva ? (true, "pueblo") : (false, "pueblo con un dialogo abierto o saliendo"),
        PantallaDelJuego.Mazmorra when !s.EntradaActiva => (false, "mazmorra con un dialogo abierto"),
        PantallaDelJuego.Mazmorra when s.Zona.StartsWith("co", StringComparison.Ordinal) =>
            (false, $"pasillo {s.Zona} baldosa {s.Baldosa} (un pasillo no es punto de reposo: hay que llegar a una sala)"),
        PantallaDelJuego.Mazmorra => (true, s.Zona.Length > 0 ? "sala " + s.Zona : "mazmorra, donde quedo al cargar"),
        PantallaDelJuego.Combate => Operaciones.EsperaJugador.Contains(s.EstadoCombate)
            ? (true, "combate en " + s.EstadoCombate) : (false, "combate en " + s.EstadoCombate + " (aun no espera orden)"),
        PantallaDelJuego.Cargando => (false, "cargando"),
        _ => (false, "pantalla desconocida"),
    };

    public PuntoDeReposo EsperarReposo(int plazoMs, CancellationToken cancelacion)
    {
        var reloj = Stopwatch.StartNew();
        string ultimo = "sin mirar";
        bool retenidaAlLlegar = Situacion().EntradaRetenida;
        while (true)
        {
            cancelacion.ThrowIfCancellationRequested();
            IdentificarPantalla();
            var antes = Situacion();
            var (candidato, descripcion) = CandidatoAReposo(antes);
            ultimo = descripcion;
            // [E3b] PUNTO DE REPARACION (B-3): en combate no basta el estado de eleccion (los monstruos pasan por el,
            // trampa 22 del laboratorio): tiene que ser la orden de un HEROE lo que se espera, segun la memoria.
            if (candidato && antes.Pantalla == PantallaDelJuego.Combate && Compilacion.TieneCombate)
            {
                var m = _fuente.Leer();
                if (!m.EsperaOrdenDeHeroe(Compilacion))
                {
                    candidato = false;
                    ultimo = descripcion + $", pero no es el turno de un heroe (estado {m.Estado}, turno de {m.DeTurno?.ToString() ?? "nadie"})";
                }
                else
                {
                    descripcion += $", turno de H{m.DeTurno!.Value.Id}";
                }
            }

            // [H4b] El juego guarda en CADA baldosa [MEDIDO, laboratorio X-3]: una parada de mazmorra anunciada (pasillo,
            // pergamino abierto, curiosidad pendiente) tambien es un punto de reparacion valido.
            if (!candidato && antes.Pantalla == PantallaDelJuego.Mazmorra && PuntoVigente() is { } vigente)
            {
                candidato = true;
                descripcion = vigente.Descripcion;
            }

            if (candidato)
            {
                // Se retiene la entrada y se mira que, con el jugador parado, ni el registro ni el disco se mueven.
                RetenerEntrada(true);
                bool quieto = !Directory.Exists(CarpetaPerfil) ||
                    Trasplante.DiscoQuieto(CarpetaPerfil, calmaMs: 1500, plazoMs: 6000);
                var despues = Situacion();
                if (quieto && despues.Vivo && despues.Actividad == antes.Actividad && despues.Pantalla == antes.Pantalla
                    && despues.EstadoCombate == antes.EstadoCombate && despues.Zona == antes.Zona && despues.Baldosa == antes.Baldosa)
                    return new PuntoDeReposo(CarpetaPerfil, LeerAzar(), descripcion);
                ultimo = descripcion + (quieto ? ", pero el juego seguia haciendo cosas" : ", pero el disco no se quedo quieto");
                if (!retenidaAlLlegar) RetenerEntrada(false);       // no era reposo: se deja jugar y se vuelve a mirar
            }

            if (reloj.ElapsedMilliseconds > plazoMs)
                throw new FalloNativo($"el juego no llego a un punto de reposo en {plazoMs / 1000} s: {ultimo}");
            Thread.Sleep(250);
        }
    }

    // ---- salir / entrar ----------------------------------------------------------------------------------------
    public void SalirAlMenu(int plazoMs, CancellationToken cancelacion)
    {
        cancelacion.ThrowIfCancellationRequested();
        if (!Ops.Coincide("menu"))
        {
            if (Ops.Coincide("ranuras"))
            {
                // En la pantalla de ranuras: un esc vuelve al menu (solo se repite si SIGUE siendo ranuras).
                for (int k = 0; k < 3 && !Ops.Coincide("menu"); k++)
                {
                    Ops.Tecla("esc");
                    try { Ops.EsperarPlantilla(new[] { "menu" }, 3000); }
                    catch (FalloNativo) { if (!Ops.Coincide("ranuras")) Ops.EsperarPlantilla(new[] { "menu" }, plazoMs); }
                }
            }
            else
            {
                Ops.SalirAlMenu(plazoMs);                           // esc -> pausa -> «Salir al menu principal»
            }

            if (!Ops.Coincide("menu")) throw new FalloNativo("el juego no ha vuelto al menu principal");
        }

        lock (_cerrojo) _seguimiento.Forzar(PantallaDelJuego.Menu);
        cancelacion.ThrowIfCancellationRequested();
        // Al salir el juego puede guardar: hasta que el disco no este quieto no se le cambia la carpeta.
        if (Directory.Exists(CarpetaPerfil) && !Trasplante.DiscoQuieto(CarpetaPerfil, calmaMs: 1000, plazoMs: Math.Max(3000, plazoMs)))
            throw new FalloNativo("la carpeta de partida no se queda quieta con el juego en el menu");
    }

    public string Entrar(int plazoMs, CancellationToken cancelacion)
    {
        cancelacion.ThrowIfCancellationRequested();
        var reloj = Stopwatch.StartNew();
        // Lo que la carpeta dice que tiene que salir: con `persist.raid.json` hay una incursion en curso (el juego
        // lo quita al acabarla [FICHERO: las instantaneas de pueblo no lo traen]).
        bool conIncursion = File.Exists(Path.Combine(CarpetaPerfil, "persist.raid.json"));
        string activa = Ops.Entrar(Opciones.Ranura, plazoMs);       // hasta `m_IsInputActive=1`
        if (conIncursion && !activa.Contains("DungeonController", StringComparison.Ordinal))
            throw new FalloNativo("la partida de la carpeta tiene una incursion en curso (persist.raid.json) y el juego ha cargado " +
                "el PUEBLO («" + activa.Trim() + "»): no ha adoptado la partida instalada");
        // La escena acaba de colocarse (1,5 s en el guion medido); si la partida estaba a mitad de un combate, el
        // juego lo monta ahora (`Battle!` ~1 s despues): se espera a que pida orden. Despues, a que el registro calle.
        Thread.Sleep(1500);
        if (Situacion().Pantalla == PantallaDelJuego.Combate || Ops.EstadoDeCombate() != null)
            Ops.EsperarTurno((int)Math.Max(5000, plazoMs - reloj.ElapsedMilliseconds));
        long actividad = Situacion().Actividad;
        for (int k = 0; k < 20; k++)
        {
            cancelacion.ThrowIfCancellationRequested();
            Thread.Sleep(400);
            long ahora = Situacion().Actividad;
            if (ahora == actividad) break;
            actividad = ahora;
        }

        return CandidatoAReposo(Situacion()).Descripcion;
    }

    // ---- azar --------------------------------------------------------------------------------------------------
    public IReadOnlyDictionary<string, uint> LeerAzar()
    {
        var salida = new SortedDictionary<string, uint>(StringComparer.Ordinal);
        foreach (var (nombre, estado) in Agente.AzarDeTodos())
            if (estado is { } valor) salida[nombre] = valor;          // null = su objeto no existe ahora (battle fuera de combate)
        return salida;
    }

    public void SellarAzar(IReadOnlyDictionary<string, uint> semillas)
    {
        foreach (string nombre in semillas.Keys)
            if (!Compilacion.Generadores.ContainsKey(nombre))
                throw new FalloNativo($"no se donde esta el generador «{nombre}» en esta compilacion ({Compilacion.Nombre})");
        if (semillas.Count > 0) Agente.SellarAzar(semillas);
    }

    // ---- ordenes de laboratorio --------------------------------------------------------------------------------
    public string IrASala(int dx, int dy, int plazoMs) => Ops.IrASala(dx, dy, plazoMs);

    public (int Habilidad, int Guid)? PrimeraAccionValida()
    {
        var reloj = Stopwatch.StartNew();                           // recien dicho `Battle!`, el estado tarda un instante
        while (Ops.EstadoDeCombate() == null && reloj.ElapsedMilliseconds < 8000) Thread.Sleep(100);
        if (Ops.EstadoDeCombate() == null || Ops.EsperarTurno() is null) return null;
        var monstruos = Ops.Actores().Values.Where(a => a.Bando == "monstruo").OrderBy(a => a.Rango).ThenBy(a => a.Guid).ToList();
        foreach (int habilidad in new[] { 1, 2, 3, 4 })
            foreach (var m in monstruos)
                if (Ops.AplicarDecision(habilidad, m.Guid)) return (habilidad, m.Guid);
        return null;
    }

    public IReadOnlyList<string> Actores() => Formacion().Select(a => a.ToString()).ToArray();

    // ---- [E3b] combate: memoria, puntos, porteria por zonas, aplicar --------------------------------------------

    /// <summary>Cuanto tiene que llevar el juego parado (mismo punto, registro y disco sin moverse) para darlo por
    /// llegado a un punto. El juego guarda al llegar al turno [MEDIDO, X-3]: se espera a que el disco calle.</summary>
    public const int CalmaDePuntoMs = 300;

    public LecturaDeCombate LeerCombate() => Compilacion.TieneCombate ? _fuente.Leer() : LecturaDeCombate.Fuera;

    private GeometriaDeCombate Geometria()
    {
        if (_geometria is null)
        {
            int ancho = 1280;                                       // la ventana cooperativa (C-6); se mide por si no
            try { ancho = Captura.Pixeles(Hwnd).ancho; } catch (FalloNativo) { /* minimizada: vale la de referencia */ }
            _geometria = new GeometriaDeCombate(ancho >= 320 ? ancho : 1280);
        }

        return _geometria;
    }

    /// <summary>Lo que el disco dice de «cuando se guardo por ultima vez»: la fecha mas reciente y el tamano total de
    /// los ficheros de la partida. Si no cambia entre dos sondeos y no es de hace un instante, el juego no esta guardando.</summary>
    private (long Marca, long UltimaEscrituraUtc) MarcaDelDisco()
    {
        long ultima = 0, tamano = 0;
        try
        {
            if (Directory.Exists(CarpetaPerfil))
                foreach (var f in new DirectoryInfo(CarpetaPerfil).EnumerateFiles("persist.*"))
                {
                    ultima = Math.Max(ultima, f.LastWriteTimeUtc.Ticks);
                    tamano += f.Length;
                }
        }
        catch (IOException) { /* a medio escribir: en el sondeo siguiente */ }
        return (unchecked(ultima * 31 + tamano), ultima);
    }

    /// <summary>¿Donde esta PARADO el juego, si lo esta? En combate cruza la memoria (a quien le toca: fuente firme)
    /// con el registro (que tiene que haber llegado al mismo sitio). [H4b] Fuera de combate, <see cref="ParadaDeMazmorra"/>
    /// (pantalla, memoria y mapa: se calcula SIN el cerrojo). Null = en transito.</summary>
    private (ClaseDeParada Clase, int Heroe, string Clave, string Descripcion)? DondeEsta(SituacionDelJuego s, LecturaDeCombate m)
    {
        if (!s.Vivo) return null;
        lock (_cerrojo)
        {
            if (m.EnIncursion && m.EsperaOrdenDeHeroe(Compilacion))
            {
                if (!Operaciones.EsperaJugador.Contains(_combate.Estado)) return null;  // el registro aun no ha llegado ahi
                int heroe = m.DeTurno!.Value.Id;
                return (ClaseDeParada.TurnoDeHeroe, heroe, $"t:{s.Cargas}:{_combate.Combates}:{_combate.Turnos}:{m.Ronda}:{m.Indice}:{heroe}",
                    $"combate {_combate.Combates} ronda {m.Ronda}, turno de H{heroe}");
            }

            if (m.EnCombate || _combate.Estado.Length > 0) return null;          // turno de monstruo, animacion
        }

        if (ParadaDeMazmorra(s, m) is not { } p) return null;
        // Tras un combate, la primera parada es FIN DE COMBATE (con la MISMA clave que la parada que queda despues:
        // asi, anunciado el fin, el juego sigue «en ese punto» para PuntoVigente y no se anuncia otra vez).
        bool finNuevo;
        lock (_cerrojo) finNuevo = _combate.Finales != _finalesAlAnunciar;
        // [H4c] Una emboscada tras el descanso termina en un combate: su fin vuelve a ser FIN DE COMBATE (la acampada ya
        // se cerro al levantarse el grupo). Un sub-turno de acampada lleva su heroe.
        return (finNuevo && p.Clase != ClaseDeParada.Pueblo ? ClaseDeParada.FinDeCombate : p.Clase, finNuevo ? 0 : p.Heroe, p.Clave, p.Descripcion);
    }

    public PuntoVisto? Sondear()
    {
        if (!Compilacion.TieneCombate) return null;
        var s = Situacion();                                        // lee lo nuevo del registro
        if (!s.Vivo) return null;
        LecturaDeCombate m;
        try { m = _fuente.Leer(); }
        catch (Exception e) when (e is FalloNativo or IOException or ObjectDisposedException)
        {
            lock (_cerrojo) _candidato = null;                      // el agente no contesta ahora (cargando): se vuelve a mirar
            return null;
        }

        var (marca, ultimaEscritura) = MarcaDelDisco();
        var donde = _cerrado ? null : DondeEsta(s, m);                   // [H4b] fuera del cerrojo: mira pantalla y memoria
        long ahoraMs = Environment.TickCount64;
        lock (_cerrojo)
        {
            if (_cerrado || donde is not { } aqui)
            {
                _candidato = null;
                return null;
            }

            if (aqui.Clave == _claveAnunciada) return null;         // ya entregado: sigue parado en el
            var visto = (aqui.Clave, s.Actividad, marca);
            if (_candidato != visto)
            {
                _candidato = visto;                                 // primera vez que se ve asi: se confirma en otro sondeo
                _candidatoDesdeMs = ahoraMs;
                return null;
            }

            if (ahoraMs - _candidatoDesdeMs < (aqui.Clase == ClaseDeParada.TurnoDeHeroe ? CalmaDePuntoMs : CalmaDeMazmorraMs)) return null;
            if (ultimaEscritura != 0 && (DateTime.UtcNow.Ticks - ultimaEscritura) / TimeSpan.TicksPerMillisecond < CalmaDePuntoMs) return null;
            _claveAnunciada = aqui.Clave;
            _finalesAlAnunciar = _combate.Finales;
            _candidato = null;
            _puntoVigente = new PuntoVisto(aqui.Clase, aqui.Heroe, aqui.Clave, _combate.CerrarTramo(), aqui.Descripcion);
            return _puntoVigente;
        }
    }

    public PuntoVisto? PuntoVigente()
    {
        if (!Compilacion.TieneCombate) return null;
        var s = Situacion();
        if (!s.Vivo) return null;
        var m = _fuente.Leer();
        var aqui = DondeEsta(s, m);                                       // [H4b] fuera del cerrojo
        lock (_cerrojo)
            return _puntoVigente is { } p && aqui is { } a && a.Clave == p.Clave ? p : null;
    }

    public void FijarPorteria(string modo, int heroe)
    {
        if (modo is not ("libre" or "retenida" or "captura" or "mazmorra")) throw new FalloNativo("modo de porteria desconocido: " + modo);
        if (modo != "libre" && !_zonasPuestas)
        {
            // [H4b] Las de combate (sin prefijo) y las de mazmorra (c_ confirma, p_ pasa): una vez por proceso del juego.
            Agente.Zonas(Geometria().Zonas().Concat(InterfazDeMazmorra.ZonasDeLaPorteria()));
            _zonasPuestas = true;
        }

        Agente.Porteria(modo, heroe);
    }

    public IReadOnlyList<ConfirmacionRetenida> SacarConfirmaciones() => Agente.Capturas();

    public IReadOnlyList<ActorEnCombate> Formacion()
    {
        Situacion();
        lock (_cerrojo)
        {
            _combate.Asentar();
            return _combate.Actores.ToArray();
        }
    }

    private (int Habilidades, int SinHabilidad) Contadores()
    {
        Situacion();
        lock (_cerrojo) return (_combate.Habilidades, _combate.TurnosSinHabilidad);
    }

    /// <summary>Sondea <paramref name="condicion"/> cada 30 ms hasta que de algo o venza el plazo.</summary>
    private static T? Hasta<T>(Func<T?> condicion, int plazoMs) where T : class
    {
        var reloj = Stopwatch.StartNew();
        while (true)
        {
            if (condicion() is { } valor) return valor;
            if (reloj.ElapsedMilliseconds > plazoMs) return null;
            Thread.Sleep(30);
        }
    }

    public ResultadoDeAplicar AplicarHabilidad(int heroe, int ranura, string habilidad, IReadOnlyList<ObjetivoDeAccion> objetivos)
    {
        var reloj = Stopwatch.StartNew();
        ResultadoDeAplicar No(string porque) => new(false, false, porque, (int)reloj.ElapsedMilliseconds);
        if (!Compilacion.TieneCombate) return No("esta compilacion del juego no tiene fuente verificada del estado del combate");
        if (ranura is < 1 or > 4) return No($"la ranura {ranura} no es de 1 a 4");
        if (habilidad.Length == 0 || objetivos.Count == 0) return No("la accion no dice que habilidad ni a quien se senala");

        // ANTES de tocar nada: le toca a ese heroe y cada objetivo existe y esta donde dice.
        var (h0, _) = Contadores();
        var m = _fuente.Leer();
        if (!m.EsperaOrdenDeHeroe(Compilacion)) return No($"el combate no espera la orden de un heroe (estado {m.Estado}, turno de {m.DeTurno?.ToString() ?? "nadie"})");
        if (m.DeTurno!.Value.Id != heroe) return No($"le toca a H{m.DeTurno.Value.Id}, no a H{heroe}");
        ActorEnCombate? senalado = null;
        lock (_cerrojo)
        {
            _combate.Asentar();
            foreach (var o in objetivos)
            {
                string quien = (o.EsHeroe ? "el heroe " : "el monstruo ") + o.Id;
                if (_combate.Buscar(o.EsHeroe, o.Id) is not { } actor) return No(quien + " no esta en el combate");
                if (o.Rango != 0 && actor.Rango != o.Rango) return No($"{quien} esta en el rango {actor.Rango}, no en el {o.Rango}");
                senalado ??= actor;
            }
        }

        // 1) ELEGIR la ranura, salvo que esa habilidad ya este elegida (el juego recuerda la del turno anterior), y
        //    comprobar EN MEMORIA que lo elegido es la habilidad del commit [fuente verificada: habilidad_elegida].
        //    OJO [MEDIDO, e2e_h3 de las 19:01, accion 7]: el juego RECUERDA la ultima habilidad de ese heroe y entra en el
        //    turno con ella elegida. Hay que esperar a que la memoria CAMBIE a la pedida: mirar «hay alguna elegida» da
        //    por buena la vieja antes de que la tecla haya entrado (el juego del que no era dueno del heroe se nego a
        //    aplicar un `judgement` porque seguia viendo el `divine_grace` del turno anterior).
        var geo = Geometria();
        string habilidadAntes = m.Estado == Compilacion.BsObjetivo ? m.Habilidad : "";
        LecturaDeCombate? elegida = habilidadAntes == habilidad ? m : null;
        foreach (string intento in new[] { "tecla", "tecla", "icono" })
        {
            if (elegida is not null) break;
            if (intento == "tecla") Ops.Tecla(ranura.ToString(System.Globalization.CultureInfo.InvariantCulture));
            else Ops.Clic(geo.PuntoDeHabilidad(ranura).X, geo.PuntoDeHabilidad(ranura).Y);
            elegida = Hasta(() => _fuente.Leer() is { } l && l.Estado == Compilacion.BsObjetivo && l.Habilidad == habilidad ? l : null, 600);
        }

        if (elegida is null)
        {
            // No se pulsa NADA mas: con otra habilidad elegida, el clic sobre el objetivo ejecutaria la que no es.
            var hay = _fuente.Leer();
            string ahora = hay.Estado == Compilacion.BsObjetivo ? hay.Habilidad : "";
            return No(ahora.Length > 0 && ahora != habilidadAntes
                ? $"la ranura {ranura} de H{heroe} tiene «{ahora}» en este juego, no «{habilidad}»"
                : $"la ranura {ranura} («{habilidad}») no se deja elegir (apagada desde ese rango, o agotada){(ahora.Length > 0 ? $"; sigue elegida «{ahora}»" : "")}");
        }

        // 2) PULSAR sobre el objetivo y esperar a que el registro diga bs_turn_do_skill.
        var (x, y) = geo.PuntoDeActor(senalado!.EsHeroe, senalado.Rangos);
        bool hecha = false;
        for (int intento = 0; intento < 2 && !hecha; intento++)
        {
            Ops.Clic(x, y);
            hecha = Hasta(() => Contadores().Habilidades > h0 ? "si" : null, 1500) is not null;
            if (!hecha && !(_fuente.Leer() is { } sigue && sigue.EsperaOrdenDeHeroe(Compilacion) && sigue.DeTurno!.Value.Id == heroe)) break;
        }

        if (!hecha) return No($"el clic sobre {senalado} no ejecuto «{habilidad}» (objetivo fuera de su alcance o no valido)");

        // 3) VERIFICAR con la memoria que lo ejecutado es lo del commit (la decision sigue legible hasta el fin del turno).
        var despues = _fuente.Leer();
        var esperado = new RefDeActor(senalado.EsHeroe, senalado.Guid);
        bool mismoTurno = despues.DeTurno == new RefDeActor(true, heroe);
        bool verificada = mismoTurno && despues.Habilidad == habilidad && despues.Objetivos.Contains(esperado);
        string detalle = verificada ? ""
            : !mismoTurno ? "ejecutada segun el registro; la memoria ya iba por otro turno y no se pudo contrastar"
            : $"ejecutada segun el registro, pero la memoria dice «{despues.Habilidad}» sobre [{string.Join(',', despues.Objetivos)}] y se pidio «{habilidad}» sobre {esperado}";
        return new ResultadoDeAplicar(true, verificada, detalle, (int)reloj.ElapsedMilliseconds);
    }

    public ResultadoDeAplicar AplicarPasar(int heroe)
    {
        var reloj = Stopwatch.StartNew();
        ResultadoDeAplicar No(string porque) => new(false, false, porque, (int)reloj.ElapsedMilliseconds);
        if (!Compilacion.TieneCombate) return No("esta compilacion del juego no tiene fuente verificada del estado del combate");
        var (h0, s0) = Contadores();
        var m = _fuente.Leer();
        if (!m.EsperaOrdenDeHeroe(Compilacion)) return No($"el combate no espera la orden de un heroe (estado {m.Estado}, turno de {m.DeTurno?.ToString() ?? "nadie"})");
        if (m.DeTurno!.Value.Id != heroe) return No($"le toca a H{m.DeTurno.Value.Id}, no a H{heroe}");
        var p = Geometria().PuntoDePasar;
        bool hecha = false;
        for (int intento = 0; intento < 2 && !hecha; intento++)
        {
            Ops.Clic(p.X, p.Y);
            hecha = Hasta(() => Contadores().SinHabilidad > s0 ? "si" : null, 1500) is not null;
            if (!hecha && !(_fuente.Leer() is { } sigue && sigue.EsperaOrdenDeHeroe(Compilacion) && sigue.DeTurno!.Value.Id == heroe)) break;
        }

        if (!hecha) return No("el clic en la X de pasar no gasto el turno");
        bool sinHabilidad = Contadores().Habilidades == h0;         // paso de la eleccion a «despues del turno» sin bs_turn_do_skill
        return new ResultadoDeAplicar(true, sinHabilidad, sinHabilidad ? "" : "el turno se gasto, pero el registro dice que se ejecuto una habilidad", (int)reloj.ElapsedMilliseconds);
    }

    // ---- cierre ------------------------------------------------------------------------------------------------
    public bool Cerrar(int plazoMs)
    {
        lock (_cerrojo)
        {
            if (_cerrado) return !Proceso.Vive;
            _cerrado = true;
            try { _seguidor?.Dispose(); } catch { /* cierre */ }
        }

        if (Proceso.Vive)
        {
            try { Agente.Bloquear(false); } catch { /* cierre */ }
            try { Agente.Desinstalar(); } catch { /* cierre */ }
        }

        try { Agente.Dispose(); } catch { /* cierre */ }
        try { _inyector.Dispose(); } catch { /* cierre */ }
        bool cerrado;
        try { cerrado = Proceso.CierreNormal(plazoMs); }            // WM_CLOSE y esperar; NUNCA matar
        catch { cerrado = !Proceso.Vive; }
        return cerrado;
    }

    /// <summary>Suelta los recursos SIN cerrar el juego si aun vive (para cerrarlo: <see cref="Cerrar"/>).</summary>
    public void Dispose()
    {
        lock (_cerrojo)
        {
            if (!_cerrado)
            {
                _cerrado = true;
                try { _seguidor?.Dispose(); } catch { /* cierre */ }
                try { Agente.Dispose(); } catch { /* cierre */ }
                try { _inyector.Dispose(); } catch { /* cierre */ }
            }
        }

        Proceso.Dispose();
    }
}
