using DDCoop.Demonio;
using DDCoop.Juego;

namespace DDCoop.Demonio.Pruebas;

/// <summary>Un <see cref="IJuegoControlado"/> de pega: apunta lo que se le pide y en que hilo, y deja cambiar su
/// situacion desde la prueba. No abre nada.</summary>
internal sealed class JuegoDePega : IJuegoControlado
{
    private readonly object _candado = new();
    private readonly List<string> _llamadas = new();
    private volatile SituacionDelJuego _ahora = new(true, PantallaDelJuego.Menu, "", 0, "", false, false, 0);

    public uint Pid => 4242;
    public string CarpetaPerfil { get; init; } = @"C:\coop\usuario\Documents\Darkest\profile_0";
    public Compilacion Compilacion => Compilaciones.SinSteam25463639;

    public SituacionDelJuego Ahora
    {
        get => _ahora;
        set => _ahora = value;
    }

    public Dictionary<string, uint> Azar { get; } = new() { ["rules"] = 163898678, ["presentacion"] = 12345, ["anonimo"] = 12345 };

    /// <summary>Si devuelve algo para una operacion (por su nombre de <see cref="Llamadas"/>), esa operacion lo lanza.</summary>
    public Func<string, Exception?>? Fallo { get; set; }

    public int HiloDeLaUltimaLlamada { get; private set; }
    public bool Cerrado { get; private set; }

    public string[] Llamadas
    {
        get
        {
            lock (_candado) return _llamadas.ToArray();
        }
    }

    private void Apuntar(string llamada)
    {
        lock (_candado) _llamadas.Add(llamada);
        HiloDeLaUltimaLlamada = Environment.CurrentManagedThreadId;
        if (Fallo?.Invoke(llamada.Split(' ')[0]) is { } ex) throw ex;
    }

    public SituacionDelJuego Situacion() => _ahora;

    public void IdentificarPantalla() => Apuntar("identificar");

    public void RetenerEntrada(bool retenida)
    {
        Apuntar(retenida ? "retener" : "soltar");
        _ahora = _ahora with { EntradaRetenida = retenida };
    }

    public PuntoDeReposo EsperarReposo(int plazoMs, CancellationToken cancelacion)
    {
        Apuntar($"reposo {plazoMs}");
        _ahora = _ahora with { EntradaRetenida = true };
        return new PuntoDeReposo(CarpetaPerfil, new Dictionary<string, uint>(Azar), "sala rooG");
    }

    public void SalirAlMenu(int plazoMs, CancellationToken cancelacion)
    {
        Apuntar($"menu {plazoMs}");
        _ahora = _ahora with { Pantalla = PantallaDelJuego.Menu, EstadoCombate = "", Zona = "" };
    }

    public string Entrar(int plazoMs, CancellationToken cancelacion)
    {
        Apuntar($"entrar {plazoMs}");
        _ahora = _ahora with { Pantalla = PantallaDelJuego.Combate, EstadoCombate = "bs_turn_select_skill", EntradaActiva = true };
        return "combate en bs_turn_select_skill";
    }

    public IReadOnlyDictionary<string, uint> LeerAzar()
    {
        Apuntar("leer-azar");
        return new Dictionary<string, uint>(Azar);
    }

    public void SellarAzar(IReadOnlyDictionary<string, uint> semillas)
    {
        Apuntar("sellar " + string.Join(',', semillas.OrderBy(s => s.Key, StringComparer.Ordinal).Select(s => $"{s.Key}={s.Value}")));
        foreach (var (nombre, estado) in semillas) Azar[nombre] = estado;
    }

    public string IrASala(int dx, int dy, int plazoMs)
    {
        Apuntar($"sala {dx} {dy}");
        return "Battle!";
    }

    public (int Habilidad, int Guid)? PrimeraAccionValida()
    {
        Apuntar("accion");
        return (1, 5);
    }

    public IReadOnlyList<string> Actores()
    {
        Apuntar("actores");
        return ["1:crusader:heroe:1", "22:skeleton_common_A:monstruo:1"];
    }

    // --- [E3b] expedicion: lo que la prueba pone y lo que se le pide ---

    /// <summary>Lo que «dice la memoria» del combate.</summary>
    public LecturaDeCombate Combate { get; set; } = LecturaDeCombate.Fuera;

    /// <summary>El punto que el siguiente sondeo entregara (una sola vez), como si el juego acabara de pararse.</summary>
    public PuntoVisto? PuntoPorEntregar
    {
        get { lock (_candado) return _porEntregar; }
        set { lock (_candado) _porEntregar = value; }
    }

    private PuntoVisto? _porEntregar;
    private PuntoVisto? _vigente;
    private readonly List<ConfirmacionRetenida> _confirmaciones = new();

    /// <summary>El jugador «confirma» algo con la porteria en captura: queda retenido hasta que lo recojan.</summary>
    public void Confirmar(ConfirmacionRetenida c)
    {
        lock (_candado) _confirmaciones.Add(c);
    }

    public List<ActorEnCombate> ActoresEnCombate { get; } = new()
    {
        new ActorEnCombate(1, "crusader", true, [1], false), new ActorEnCombate(7, "plague_doctor", true, [2], false),
        new ActorEnCombate(21, "skeleton_common_A", false, [1], false), new ActorEnCombate(22, "skeleton_common_A", false, [2], false),
    };

    public ResultadoDeAplicar ResultadoAlAplicar { get; set; } = new(true, true, "", 5);

    /// <summary>El juego deja de estar parado donde estaba (el punto vigente ya no vale).</summary>
    public void Moverse()
    {
        lock (_candado) _vigente = null;
    }

    public LecturaDeCombate LeerCombate() => Combate;

    public PuntoVisto? Sondear()
    {
        lock (_candado)
        {
            if (_porEntregar is not { } p) return null;
            _porEntregar = null;
            _vigente = p;
            return p;
        }
    }

    public PuntoVisto? PuntoVigente()
    {
        lock (_candado) return _vigente;
    }

    public void FijarPorteria(string modo, int heroe) => Apuntar(modo == "captura" ? $"porteria captura {heroe}" : "porteria " + modo);

    public IReadOnlyList<ConfirmacionRetenida> SacarConfirmaciones()
    {
        lock (_candado)
        {
            var salida = _confirmaciones.ToArray();
            _confirmaciones.Clear();
            return salida;
        }
    }

    public ResultadoDeAplicar AplicarHabilidad(int heroe, int ranura, string habilidad, IReadOnlyList<ObjetivoDeAccion> objetivos)
    {
        Apuntar($"habilidad H{heroe} {ranura} {habilidad} {string.Join(',', objetivos)}");
        return ResultadoAlAplicar;
    }

    public ResultadoDeAplicar AplicarPasar(int heroe)
    {
        Apuntar($"pasar H{heroe}");
        return ResultadoAlAplicar;
    }

    public IReadOnlyList<ActorEnCombate> Formacion() => ActoresEnCombate.ToArray();

    // --- [H4b] mazmorra: lo que el demonio le pide al juego fuera de combate ---

    public List<OrdenDeMazmorra> OrdenesDeMazmorra { get; } = new();

    public Func<string, MapaDeMazmorra?>? Lector { get; private set; }

    public ResultadoDeAplicar AplicarOrdenDeMazmorra(OrdenDeMazmorra orden)
    {
        Apuntar("mazmorra " + orden);
        lock (_candado) OrdenesDeMazmorra.Add(orden);
        return ResultadoAlAplicar;
    }

    public void FijarLectorDeMapa(Func<string, MapaDeMazmorra?> lector) => Lector = lector;

    /// <summary>Un clic en el mapa (zona c_mapa) se lee como «ir a rooG»; lo demas, no se entiende.</summary>
    public (OrdenDeMazmorra? Orden, string Porque) InterpretarConfirmacionDeMazmorra(ConfirmacionRetenida c) =>
        c.Zona == "c_mapa" ? (new OrdenDeMazmorra("ir", "rooG"), "") : (null, $"«{c.Zona}» no es una orden.");

    public bool Cerrar(int plazoMs)
    {
        Apuntar($"cerrar {plazoMs}");
        Cerrado = true;
        _ahora = SituacionDelJuego.Muerto;
        return true;
    }

    /// <summary>El «mismo» juego vuelto a lanzar: otra vez vivo y en el menu.</summary>
    public JuegoDePega Relanzado()
    {
        Cerrado = false;
        Relanzamientos++;
        _ahora = new SituacionDelJuego(true, PantallaDelJuego.Menu, "", 0, "", false, false, 0);
        return this;
    }

    public int Relanzamientos { get; private set; } = -1;

    public void Dispose()
    {
    }
}

/// <summary>
/// [E2] <see cref="JuegoReal"/>, la implementacion de <see cref="IJuego"/> sobre <c>DDCoop.Juego</c>, SIN abrir el
/// juego (con <see cref="JuegoDePega"/> por debajo): que cada operacion corre en su hilo de trabajo y no en el
/// bucle, que los cambios de pantalla llegan como eventos EN el bucle, la traduccion de contratos y de errores, los
/// plazos que le pasa al juego y el cierre (nunca mata).
/// </summary>
public class JuegoRealAdaptadorPruebas
{
    private static readonly TimeSpan PlazoReal = TimeSpan.FromSeconds(10);

    private static (JuegoReal Juego, JuegoDePega Pega, BucleManual Bucle, RegistroEnMemoria Registro) Montar(Tiempos? tiempos = null)
    {
        var bucle = new BucleManual();
        var registro = new RegistroEnMemoria(bucle.Reloj);
        var pega = new JuegoDePega();
        var juego = new JuegoReal(registro, tiempos ?? Tiempos.PorDefecto, progreso =>
        {
            progreso("lanzado pid=4242");
            return pega.Relanzado(); // la primera vez lo lanza; las demas, lo RElanza (trasplante)
        });
        juego.Enlazar(bucle);
        return (juego, pega, bucle, registro);
    }

    private static T Esperar<T>(Task<T> tarea)
    {
        Assert.True(tarea.Wait(PlazoReal), "la operacion del juego no termino");
        return tarea.Result;
    }

    /// <summary>Espera (bloqueando: el juego trabaja en su propio hilo) a que una operacion termine bien.</summary>
    private static void Hecho(Task tarea)
    {
        Assert.True(tarea.Wait(PlazoReal), "la operacion del juego no termino");
    }

    private static JuegoException Falla(Func<Task> operacion)
    {
        var tarea = operacion();
        var ex = Assert.Throws<AggregateException>(() => tarea.Wait(PlazoReal));
        return Assert.IsType<JuegoException>(ex.InnerException);
    }

    [Fact]
    public void Lanza_el_juego_en_su_hilo_y_los_cambios_de_pantalla_llegan_como_eventos_en_el_bucle()
    {
        var (juego, pega, bucle, registro) = Montar();
        using var _ = juego;
        Assert.Equal(EstadoJuego.SinJuego, juego.Estado);
        Assert.Equal(CodigoErrorJuego.SinJuego, Falla(() => juego.LeerAzarAsync()).Codigo); // antes de lanzar no hay juego

        var progreso = new List<string>();
        Hecho(juego.ArrancarAsync(progreso.Add));
        Assert.Equal(new[] { "lanzado pid=4242" }, progreso);
        Assert.Same(pega, juego.Controlado);
        Assert.Equal((true, PantallaJuego.Menu, pega.CarpetaPerfil, false), (juego.Estado.Conectado, juego.Estado.Pantalla, juego.Estado.CarpetaPerfil, juego.Estado.EnIncursion));
        Assert.True(registro.Hay("JUEGO_LANZADO"));
        Assert.Equal(CodigoErrorJuego.NoAhora, Falla(() => juego.ArrancarAsync()).Codigo); // dos veces no

        // El vigia ve cambiar la pantalla y lo ENCOLA en el bucle: hasta que el bucle no corre, nadie se entera.
        var estados = new List<EstadoJuego>();
        juego.AlCambiarEstado += e =>
        {
            Assert.True(bucle.EnElBucle);
            estados.Add(e);
        };
        pega.Ahora = pega.Ahora with { Pantalla = PantallaDelJuego.Combate, EstadoCombate = "bs_turn_select_skill", Zona = "rooG" };
        Assert.True(SpinWait.SpinUntil(() => bucle.Pendientes > 0, PlazoReal));
        Assert.Empty(estados);
        Assert.Equal(PantallaJuego.Menu, juego.Estado.Pantalla);
        bucle.Drenar();
        Assert.Equal((PantallaJuego.Combate, true, true), (estados[0].Pantalla, estados[0].EnIncursion, estados[0].Conectado));
        Assert.Same(estados[0], juego.Estado);
        Assert.True(estados[0].Pulso > 1);

        pega.Ahora = pega.Ahora with { Pantalla = PantallaDelJuego.Pueblo, EstadoCombate = "" };
        Assert.True(bucle.DrenarHasta(() => estados.Count == 2, PlazoReal));
        Assert.Equal((PantallaJuego.Pueblo, false), (estados[1].Pantalla, estados[1].EnIncursion));

        // El juego muere (el jugador lo cierra): el demonio se queda «sin juego» y las operaciones lo dicen.
        pega.Ahora = SituacionDelJuego.Muerto;
        Assert.True(bucle.DrenarHasta(() => estados.Count == 3, PlazoReal));
        Assert.Equal((false, PantallaJuego.SinJuego), (estados[2].Conectado, estados[2].Pantalla));
        Assert.Equal(CodigoErrorJuego.SinJuego, Falla(() => juego.SoltarPerfilAsync()).Codigo);
        Assert.DoesNotContain(estados, e => e.EnCirco); // el Circus no se detecta aun
    }

    [Fact]
    public void Cada_operacion_corre_en_el_hilo_de_trabajo_con_su_plazo_y_quien_la_espera_desde_el_bucle_reanuda_en_el_bucle()
    {
        var tiempos = Tiempos.PorDefecto with { PlazoDeReposo = TimeSpan.FromSeconds(7), PlazoDeSalidaAlMenu = TimeSpan.FromSeconds(8), PlazoDeCarga = TimeSpan.FromSeconds(9) };
        var (juego, pega, bucle, _) = Montar(tiempos);
        using var __ = juego;
        Hecho(juego.ArrancarAsync());
        var hiloDeLaPrueba = Environment.CurrentManagedThreadId;

        // El trasplante entero, pedido DESDE el bucle como lo pide el coordinador de la partida.
        var hilosAlReanudar = new List<int>();
        ResultadoGuardado? guardado = null;
        ResultadoCarga? carga = null;
        async Task Trasplante()
        {
            guardado = await juego.ForzarGuardadoAsync();
            hilosAlReanudar.Add(Environment.CurrentManagedThreadId);
            await juego.FijarBloqueoDeEntradaAsync(true, "Recibiendo la partida del anfitrion");
            await juego.SoltarPerfilAsync();
            hilosAlReanudar.Add(Environment.CurrentManagedThreadId);
            carga = await juego.CargarPerfilAsync(pega.CarpetaPerfil + Path.DirectorySeparatorChar); // la misma, con barra
            await juego.SellarAzarAsync(ConjuntoDeAzar.De(("rules", 7), ("battle", 9), ("anonimo", 8)));
            await juego.FijarBloqueoDeEntradaAsync(false, "");
            hilosAlReanudar.Add(Environment.CurrentManagedThreadId);
        }

        Task tarea = Task.CompletedTask;
        bucle.Ejecutar(() => tarea = Trasplante());
        Assert.True(bucle.DrenarHasta(() => tarea.IsCompleted, PlazoReal));
        Hecho(tarea);

        // Soltar el perfil CIERRA el juego (con el plazo de soltar) y cargar lo RELANZA, le vuelve a retener la entrada y entra.
        Assert.Equal(new[] { "reposo 7000", "retener", "cerrar 8000", "retener", "entrar 9000", "leer-azar", "sellar anonimo=8,battle=9,rules=7", "soltar" }, pega.Llamadas);
        Assert.Equal(1, pega.Relanzamientos);
        Assert.NotEqual(hiloDeLaPrueba, pega.HiloDeLaUltimaLlamada); // el juego se maneja FUERA del bucle
        Assert.All(hilosAlReanudar, h => Assert.Equal(hiloDeLaPrueba, h)); // y lo esperado se reanuda EN el bucle

        Assert.Equal(pega.CarpetaPerfil, guardado!.CarpetaPerfil);
        Assert.Equal("sala rooG", guardado.Punto);
        Assert.Equal(ConjuntoDeAzar.De(("anonimo", 12345), ("presentacion", 12345), ("rules", 163898678)), guardado.Azar);
        Assert.True(carga!.Cargado);
        Assert.Equal((PantallaJuego.Combate, true), (carga.Estado.Pantalla, carga.Estado.EnIncursion));
        Assert.StartsWith("combate en bs_turn_select_skill (", carga.Detalle);
        Assert.Equal(ConjuntoDeAzar.De(("anonimo", 8), ("battle", 9), ("presentacion", 12345), ("rules", 7)), Esperar(juego.LeerAzarAsync()));
        Assert.Equal(PantallaJuego.Combate, Esperar(juego.ConsultarEstadoAsync()).Pantalla);

        // Ordenes de laboratorio (las de la consola del demonio).
        Assert.Equal("combate en bs_turn_select_skill", Esperar(juego.EntrarAsync()));
        Assert.Equal("Battle!", Esperar(juego.IrASalaAsync(0, -1)));
        Assert.Equal((1, 5), Esperar(juego.AccionAsync()));
        Assert.Equal(new[] { "1:crusader:heroe:1", "22:skeleton_common_A:monstruo:1" }, Esperar(juego.ActoresAsync()));
        Hecho(juego.SalirAlMenuAsync()); // la orden de laboratorio «menu» SI sale al menu sin cerrar
        Assert.Equal("menu 8000", pega.Llamadas[^1]);
        Assert.True(Esperar(juego.SituacionAsync()).Vivo);
        Assert.Contains("sala 0 -1", pega.Llamadas);
    }

    [Fact]
    public void Los_fallos_del_juego_salen_como_JuegoException_con_su_codigo()
    {
        var (juego, pega, _, _) = Montar();
        using var __ = juego;
        Hecho(juego.ArrancarAsync());

        pega.Fallo = paso => paso switch
        {
            "reposo" => new FalloNativo("el juego no llego a un punto de reposo en 60 s: pasillo corH baldosa 3"),
            "entrar" => new FalloNativo("la carga no termino en 180000 ms"),
            "sellar" => new FalloNativo("InvalidOperationException: el generador «battle» no existe ahora"),
            "cerrar" => new FalloNativo("la ventana no responde"),
            "retener" => new IOException("la tuberia del agente se ha roto"),
            _ => null,
        };
        var ex = Falla(() => juego.ForzarGuardadoAsync());
        Assert.Equal(CodigoErrorJuego.NoAhora, ex.Codigo);
        Assert.Contains("pasillo corH", ex.Message); // el porque llega entero
        Assert.Equal(CodigoErrorJuego.TiempoAgotado, Falla(() => juego.CargarPerfilAsync(pega.CarpetaPerfil)).Codigo);
        Assert.Equal(CodigoErrorJuego.NoAhora, Falla(() => juego.SellarAzarAsync(ConjuntoDeAzar.De(("battle", 9)))).Codigo);
        Assert.Equal(CodigoErrorJuego.Fallo, Falla(() => juego.SoltarPerfilAsync()).Codigo);
        Assert.Equal(CodigoErrorJuego.Fallo, Falla(() => juego.FijarBloqueoDeEntradaAsync(true, "x")).Codigo);

        // Lo que se rechaza sin llegar a tocar el juego.
        pega.Fallo = null;
        var antes = pega.Llamadas.Length;
        Assert.Equal(CodigoErrorJuego.NoAhora, Falla(() => juego.SellarAzarAsync(new ConjuntoDeAzar(9, []))).Codigo); // otro esquema
        var otra = Falla(() => juego.CargarPerfilAsync(@"C:\otra\profile_0"));
        Assert.Equal(CodigoErrorJuego.Fallo, otra.Codigo);
        Assert.Contains("solo carga su ranura cooperativa", otra.Message);
        // [E3b] Aplicar ya existe sobre el juego real: una accion que no dice que heroe actua NO lanza; contesta que no
        // se aplico y por que, sin tocar el juego (antes de E3b lanzaba NoAhora: «es del paquete E3»).
        var sinHeroe = Esperar(juego.AplicarAccionAsync(new AccionIncursion(TipoAccion.Pasar, null, "", [], "", "", 0, [])));
        Assert.False(sinHeroe.Aplicada);
        Assert.Contains("que heroe actua", sinHeroe.Detalle);
        Assert.Equal(antes, pega.Llamadas.Length);

        // Una operacion cancelada antes de empezar no llega al juego.
        using var cancelada = new CancellationTokenSource();
        cancelada.Cancel();
        Assert.Equal(CodigoErrorJuego.TiempoAgotado, Falla(() => juego.SoltarPerfilAsync(cancelada.Token)).Codigo);
        Assert.Equal(antes, pega.Llamadas.Length);
    }

    [Fact]
    public void Si_el_lanzador_se_niega_se_dice_por_que_y_al_cerrar_el_juego_se_le_pide_que_termine_el_solo()
    {
        var registro = new RegistroEnMemoria();
        using (var negado = new JuegoReal(registro, Tiempos.PorDefecto, _ => throw new CompilacionDesconocida("no manejo este ejecutable: «X» tiene SHA-256 abc")))
        {
            var ex = Falla(() => negado.ArrancarAsync());
            Assert.Equal(CodigoErrorJuego.Fallo, ex.Codigo);
            Assert.Contains("no manejo este ejecutable", ex.Message);
            Assert.Null(negado.Controlado);
            Assert.False(negado.Estado.Conectado);
            Assert.True(Esperar(negado.CerrarAsync(TimeSpan.FromSeconds(1)))); // sin juego, cerrar no hace nada
        }

        var (juego, pega, bucle, _) = Montar();
        Hecho(juego.ArrancarAsync());
        Assert.True(Esperar(juego.CerrarAsync(TimeSpan.FromSeconds(30))));
        Assert.True(pega.Cerrado);
        Assert.Equal("cerrar 30000", pega.Llamadas[^1]); // WM_CLOSE con su plazo: nunca se mata
        Assert.True(bucle.DrenarHasta(() => !juego.Estado.Conectado, PlazoReal));
        Assert.Equal(CodigoErrorJuego.SinJuego, Falla(() => juego.LeerAzarAsync()).Codigo);
        juego.Dispose();
        Assert.Equal(CodigoErrorJuego.SinJuego, Falla(() => juego.LeerAzarAsync()).Codigo);
        juego.Dispose(); // dos veces no hace nada
    }

    [Fact]
    public void Para_el_trasplante_el_juego_se_CIERRA_y_se_vuelve_a_lanzar_y_mientras_tanto_el_demonio_no_se_queda_sin_juego()
    {
        // [MEDIDO con e2e_h2] El juego guarda en memoria la cabecera de la campana: con la carpeta cambiada por debajo
        // y volviendo a entrar desde el menu NO la adopta. Soltar el perfil = cerrarlo; cargar = relanzarlo y entrar.
        var bucle = new BucleManual();
        var registro = new RegistroEnMemoria(bucle.Reloj);
        var lanzados = new List<JuegoDePega>();
        var fallaElLanzador = false;
        using var juego = new JuegoReal(registro, Tiempos.PorDefecto, _ =>
        {
            if (fallaElLanzador) throw new FalloNativo("el juego no saco ventana en 60000 ms");
            var pega = new JuegoDePega().Relanzado();
            lanzados.Add(pega);
            return pega;
        });
        juego.Enlazar(bucle);
        Hecho(juego.ArrancarAsync());
        var relanzados = new List<IJuegoControlado>();
        juego.AlRelanzar += relanzados.Add;
        var perfil = lanzados[0].CarpetaPerfil;
        lanzados[0].Ahora = lanzados[0].Ahora with { Pantalla = PantallaDelJuego.Pueblo, Cargas = 1 }; // estaba dentro de SU campana

        Hecho(juego.FijarBloqueoDeEntradaAsync(true, "Recibiendo la partida del anfitrion"));
        Hecho(juego.SoltarPerfilAsync()); // no sale al menu: se CIERRA (WM_CLOSE con su plazo)
        Assert.Equal(new[] { "retener", "cerrar 45000" }, lanzados[0].Llamadas);
        Assert.True(lanzados[0].Cerrado);
        Assert.Null(juego.Controlado);
        Assert.True(registro.Hay("JUEGO_CERRADO_PARA_TRASPLANTE"));

        // Mientras esta cerrado A PROPOSITO el demonio no se queda «sin juego»: conectado y cargando.
        Assert.True(bucle.DrenarHasta(() => juego.Estado.Pantalla == PantallaJuego.Cargando, PlazoReal));
        Assert.True(juego.Estado.Conectado);
        Hecho(juego.SoltarPerfilAsync()); // otra vez: ya esta soltado, nada
        Hecho(juego.FijarBloqueoDeEntradaAsync(true, "sigue"));
        Assert.Single(lanzados);

        // Si el relanzamiento falla, se dice y el intento siguiente vuelve a lanzar (no se queda a medias).
        fallaElLanzador = true;
        Assert.Equal(CodigoErrorJuego.TiempoAgotado, Falla(() => juego.CargarPerfilAsync(perfil)).Codigo);
        Assert.True(juego.Estado.Conectado);
        fallaElLanzador = false;

        // Cargar: se relanza (la carpeta nueva ya esta en disco), se le vuelve a retener la entrada y entra.
        var carga = Esperar(juego.CargarPerfilAsync(perfil));
        Assert.True(carga.Cargado);
        Assert.Equal(2, lanzados.Count);
        Assert.Same(lanzados[1], juego.Controlado);
        Assert.Same(lanzados[1], Assert.Single(relanzados));
        Assert.Equal(new[] { "retener", "entrar 180000" }, lanzados[1].Llamadas);
        Assert.True(bucle.DrenarHasta(() => juego.Estado.Pantalla == PantallaJuego.Combate, PlazoReal));
        Hecho(juego.FijarBloqueoDeEntradaAsync(false, ""));
        Assert.Equal("soltar", lanzados[1].Llamadas[^1]);

        // Si el juego no se cierra (WM_CLOSE sin efecto), NO se fuerza: se dice y el trasplante falla.
        lanzados[1].Fallo = paso => paso == "cerrar" ? new FalloNativo("la ventana no responde") : null;
        Assert.Equal(CodigoErrorJuego.Fallo, Falla(() => juego.SoltarPerfilAsync()).Codigo);
        Assert.False(lanzados[1].Cerrado);
        lanzados[1].Fallo = null;
        Assert.True(Esperar(juego.CerrarAsync(TimeSpan.FromSeconds(30))));
    }

    [Fact]
    public void Si_el_demonio_se_apaga_mientras_RELANZA_el_juego_el_recien_lanzado_se_cierra_y_no_queda_huerfano()
    {
        // [Verificacion de H2, defecto 1 «juego huerfano»] Si «salir» llegaba durante los ~5 s en que el invitado
        // relanza su juego para un trasplante, el demonio miraba «¿tengo juego?» (no: esta relanzandose), terminaba
        // sin cerrar nada y el Darkest.exe recien lanzado se quedaba vivo. Ahora el cierre espera en la cola de
        // trabajo a que acabe el relanzamiento y cierra lo que salga de el; y la carga ya no entra en la campana.
        var bucle = new BucleManual();
        var registro = new RegistroEnMemoria(bucle.Reloj);
        var lanzados = new List<JuegoDePega>();
        using var lanzando = new ManualResetEventSlim(false);
        using var seguir = new ManualResetEventSlim(true);
        using var juego = new JuegoReal(registro, Tiempos.PorDefecto, _ =>
        {
            lanzando.Set();
            Assert.True(seguir.Wait(PlazoReal));
            var pega = new JuegoDePega().Relanzado();
            lock (lanzados) lanzados.Add(pega);
            return pega;
        });
        juego.Enlazar(bucle);
        Hecho(juego.ArrancarAsync());
        var perfil = lanzados[0].CarpetaPerfil;
        Hecho(juego.SoltarPerfilAsync());                            // cerrado A PROPOSITO para el trasplante
        Assert.Null(juego.Controlado);
        Assert.False(juego.HuboQueCerrar);

        lanzando.Reset();
        seguir.Reset();
        var carga = juego.CargarPerfilAsync(perfil);                 // empieza a relanzar (el lanzador se queda a medias)...
        Assert.True(lanzando.Wait(PlazoReal));
        var cierre = juego.CerrarAsync(TimeSpan.FromSeconds(30));    // ...y en ese hueco llega «salir»
        Assert.Null(juego.Controlado);                               // el hueco del defecto: aun no hay juego que mirar
        Assert.False(cierre.IsCompleted);                            // el cierre ESPERA al relanzamiento: no da «sin juego»
        seguir.Set();

        Assert.True(Esperar(cierre));
        Assert.Equal(2, lanzados.Count);
        Assert.True(lanzados[1].Cerrado);                            // el recien lanzado se cerro (WM_CLOSE con su plazo)
        Assert.Contains("cerrar 30000", lanzados[1].Llamadas);
        Assert.DoesNotContain(lanzados[1].Llamadas, l => l.StartsWith("entrar", StringComparison.Ordinal));   // ni llego a cargar la campana
        Assert.True(juego.HuboQueCerrar);
        Assert.True(registro.Hay("JUEGO_CERRADO"));
        Assert.Equal(CodigoErrorJuego.NoAhora, Falla(() => carga).Codigo);

        // Apagandose ya no se relanza nada, aunque se pida otra carga.
        Assert.Equal(CodigoErrorJuego.NoAhora, Falla(() => juego.CargarPerfilAsync(perfil)).Codigo);
        Assert.Equal(2, lanzados.Count);
    }

    [Fact]
    public void Las_traducciones_de_pantalla_y_de_azar()
    {
        var combate = new SituacionDelJuego(true, PantallaDelJuego.Combate, "rooG", 0, "bs_turn_select_skill", true, false, 10);
        Assert.Equal(new EstadoJuego(true, PantallaJuego.Combate, @"C:\p", true, 7), JuegoReal.Convertir(combate, @"C:\p", 7));
        Assert.Equal(PantallaJuego.Mazmorra, JuegoReal.Convertir(combate with { Pantalla = PantallaDelJuego.Mazmorra }, "", 1).Pantalla);
        Assert.Equal((PantallaJuego.Pueblo, false), (JuegoReal.Convertir(combate with { Pantalla = PantallaDelJuego.Pueblo }, "", 1).Pantalla,
            JuegoReal.Convertir(combate with { Pantalla = PantallaDelJuego.Pueblo }, "", 1).EnIncursion));
        Assert.Equal(PantallaJuego.Cargando, JuegoReal.Convertir(combate with { Pantalla = PantallaDelJuego.Cargando }, "", 1).Pantalla);
        Assert.Equal(PantallaJuego.Menu, JuegoReal.Convertir(combate with { Pantalla = PantallaDelJuego.Menu }, "", 1).Pantalla);
        Assert.Equal(PantallaJuego.Desconocida, JuegoReal.Convertir(combate with { Pantalla = PantallaDelJuego.Desconocida }, "", 1).Pantalla);
        Assert.Equal((false, PantallaJuego.SinJuego, 3ul), (JuegoReal.Convertir(SituacionDelJuego.Muerto, @"C:\p", 3).Conectado,
            JuegoReal.Convertir(SituacionDelJuego.Muerto, @"C:\p", 3).Pantalla, JuegoReal.Convertir(SituacionDelJuego.Muerto, @"C:\p", 3).Pulso));

        Assert.Equal(ConjuntoDeAzar.De(("anonimo", 2), ("rules", 1)), JuegoReal.AConjunto(new Dictionary<string, uint> { ["rules"] = 1, ["anonimo"] = 2 }));
        Assert.Equal(CodigoErrorJuego.TiempoAgotado, JuegoReal.Clasificar(new FalloNativo("el registro no dijo «x» en 30000 ms")));
        Assert.Equal(CodigoErrorJuego.TiempoAgotado, JuegoReal.Clasificar(new TimeoutException("sin respuesta")));
        Assert.Equal(CodigoErrorJuego.Fallo, JuegoReal.Clasificar(new FalloNativo("el agente cerro la tuberia")));
    }
}
