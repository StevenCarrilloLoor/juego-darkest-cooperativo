using System.Buffers.Binary;
using System.Text.RegularExpressions;

namespace DDCoop.Juego;

/// <summary>
/// Operaciones de ALTO NIVEL sobre una instancia del juego para el cooperativo: entrar en la campana sin pulsar a
/// ciegas, navegar la mazmorra, leer el estado del combate por el registro, aplicar una decision con un solo
/// camino de codigo (tecla de habilidad + clic en el objetivo) verificada por el registro, y leer y SELLAR el
/// estado del azar `Rules` (por el agente, que escribe desde el hilo principal). Porte de `darkest.Partida` del
/// laboratorio sobre <see cref="RegistroDelJuego"/>, <see cref="Captura"/> y un <see cref="ICanalDeEventos"/>.
///
/// Todo lo que afirma esta clase del juego esta MEDIDO en el laboratorio (build 25463639); aqui se porta a C#.
/// Coordenadas para ventana 1280x720 (las opciones propias del laboratorio). La entrada va por el canal: con el
/// agente dentro, son eventos PROPIOS que pasan la porteria.
/// </summary>
public sealed partial class Operaciones
{
    // Geometria del combate a 1280x720 (darkest.py, trampa 13): anclar en el heroe de rango 1 (se pinta en x=520).
    public const double MundoX0 = 564.0, MundoEscala = 0.747, EscalaMonstruo = 0.65;
    public const int ActorY = 400, Heroe1X = 520;
    public static readonly (int X, int Y) MenuCampana = (640, 630);
    public static readonly (int X, int Y) CartaRanura1 = (313, 423);
    public static readonly (int X, int Y) SalirAlMenuPrincipal = (639, 484);
    public static readonly (int X0, int Y0, int X1, int Y1) Mapa = (650, 495, 1086, 706);
    public const int PasoMapa = 55;
    public static readonly string[] EsperaJugador = { "bs_turn_select_skill", "bs_turn_select_targets" };
    private static readonly string[] CargaLista = { "Total Time loading", " heroes = " };
    private const string EntradaActiva = "m_IsInputActive=1";
    private const long ParkMillerM = 2147483647;             // 2^31 - 1

    [GeneratedRegex(@"Battle: state change to (\w+), \(from (\w+)\)")]
    private static partial Regex ReEstado();
    [GeneratedRegex(@"\[CB\] RERANK-POS guid=(\d+) \((\w+)\) spacingIndex=(\d+) rank=0x(\w+) pos=(\d+) curX=([\d.]+) -> targetX=([\d.]+)")]
    private static partial Regex ReActor();

    public sealed record Actor(int Guid, string Clase, string Bando, int Rango, double X);

    private readonly nint _hwnd;
    private readonly string _rutaRaiz;
    private readonly string _plantillas;
    private readonly ICanalDeEventos _canal;
    private readonly ClienteAgente? _agente;
    private readonly uint _ventana;
    private readonly Compilacion? _compilacion;
    private HashSet<string>? _clasesHeroe;
    private nint _baseJuego;

    /// <param name="compilacion">La fila de <see cref="Compilaciones"/> del ejecutable que se maneja: de ahi salen
    /// las direcciones (la de `Rules`). Sin ella, lo que necesita una direccion falla diciendolo.</param>
    public Operaciones(nint hwnd, string rutaRaiz, string plantillas, ICanalDeEventos canal,
        ClienteAgente? agente = null, uint ventana = 1, Compilacion? compilacion = null)
    {
        _hwnd = hwnd;
        _rutaRaiz = rutaRaiz;
        _plantillas = plantillas;
        _canal = canal;
        _agente = agente;
        _ventana = ventana;
        _compilacion = compilacion;
    }

    /// <summary>RVA del estado de `Rules` en ESTA compilacion (tabla <see cref="Compilaciones"/>; antes era una
    /// constante suelta de esta clase). Direccion = base de Darkest.exe + esta RVA.</summary>
    private long RvaRules => (_compilacion ?? throw new FalloNativo(
        "hace falta saber la compilacion del ejecutable (tabla Compilaciones) para situar el azar Rules")).RvaRules;

    // ---- registro ------------------------------------------------------------------------------------------
    public List<string> Log()
    {
        string ruta = Path.Combine(_rutaRaiz, "app.log");
        return File.Exists(ruta) ? RegistroDelJuego.LeerLineas(ruta).ToList() : new List<string>();
    }

    public int EsperarLog(string texto, int desde = 0, int plazoMs = 30000)
    {
        var reloj = System.Diagnostics.Stopwatch.StartNew();
        while (reloj.ElapsedMilliseconds < plazoMs)
        {
            var log = Log();
            for (int i = desde; i < log.Count; i++)
                if (log[i].Contains(texto, StringComparison.OrdinalIgnoreCase)) return i;
            Thread.Sleep(100);
        }
        throw new FalloNativo($"el registro no dijo «{texto}» en {plazoMs} ms");
    }

    // ---- plantillas ----------------------------------------------------------------------------------------
    public double Diferencia(string plantilla)
    {
        var (ancho, _, bgra, _) = Captura.Pixeles(_hwnd);
        return Captura.Diferencia(Plantilla.Cargar(Path.Combine(_plantillas, plantilla)), bgra, ancho);
    }

    public bool Coincide(string plantilla, double tolerancia = 10.0)
    {
        try { return Diferencia(plantilla) <= tolerancia; }
        catch (FalloNativo) { return false; }                 // ventana de otro tamano, etc.
    }

    /// <summary>Cuantas pantallas "Assert Failed ... ESC to skip" se han saltado (el ejecutable sin Steam trae las
    /// aserciones de desarrollo activadas; con datos de mods descuidados se para ahi hasta pulsar ESC).</summary>
    public int AsercionesSaltadas { get; private set; }

    private Plantilla? _plantillaAssert;
    private bool _sinPlantillaAssert;

    /// <summary>Si la pantalla es la de asercion (plantilla `assert`), pulsa ESC y devuelve true. Lo llaman todas
    /// las esperas largas. Si no existe la plantilla, no hace nada.</summary>
    public bool SaltarAsercion(byte[]? bgra = null, int ancho = 0)
    {
        if (_sinPlantillaAssert) return false;
        if (_plantillaAssert == null)
        {
            string ruta = Path.Combine(_plantillas, "assert");
            if (!File.Exists(ruta + ".bin")) { _sinPlantillaAssert = true; return false; }
            _plantillaAssert = Plantilla.Cargar(ruta);
        }
        try
        {
            if (bgra == null) (ancho, _, bgra, _) = Captura.Pixeles(_hwnd);
            if (Captura.Diferencia(_plantillaAssert, bgra, ancho) > 6.0) return false;
        }
        catch (FalloNativo) { return false; }
        Tecla("esc");
        AsercionesSaltadas++;
        Thread.Sleep(250);
        return true;
    }

    public string EsperarPlantilla(string[] nombres, int plazoMs = 30000, double tolerancia = 10.0)
    {
        var cargadas = nombres.ToDictionary(n => n, n => Plantilla.Cargar(Path.Combine(_plantillas, n)));
        var reloj = System.Diagnostics.Stopwatch.StartNew();
        while (true)
        {
            var (ancho, _, bgra, _) = Captura.Pixeles(_hwnd);
            if (SaltarAsercion(bgra, ancho) && reloj.ElapsedMilliseconds <= plazoMs) continue;
            string mejor = nombres[0];
            double min = double.MaxValue;
            foreach (var (n, p) in cargadas)
            {
                double d = Captura.Diferencia(p, bgra, ancho);
                if (d < min) { min = d; mejor = n; }
            }
            if (min <= tolerancia) return mejor;
            if (reloj.ElapsedMilliseconds > plazoMs)
                throw new FalloNativo($"la pantalla no llego a {string.Join('/', nombres)} en {plazoMs} ms (min {min:F1})");
            Thread.Sleep(100);
        }
    }

    public string EsperarMenu(int plazoMs = 60000)
    {
        EsperarLog("Music - ", 0, plazoMs);                   // ultima linea del arranque
        return EsperarPlantilla(new[] { "menu" }, 30000);
    }

    // ---- entrada por el canal ------------------------------------------------------------------------------
    public void Clic(int x, int y) => Secuencia(ConFoco(RecetasSdl.Clic(x, y, ventana: _ventana)));

    public void Tecla(string nombre) => Secuencia(ConFoco(RecetasSdl.Pulsar(nombre, ventana: _ventana)));

    /// <summary>Antepone a una receta los dos eventos de ventana de `foco` (raton dentro + foco de teclado).
    /// TRAMPA [MEDIDO 2026-10-05, plataforma_foco.py]: tras un FOCUS_LOST (otra instancia que arranca, el dueno
    /// que pulsa en otra cosa) el juego deja de atender teclas Y clics hasta el siguiente FOCUS_GAINED. Un espacio
    /// en la pantalla de carga se perdio 70 s seguidos. Por eso el foco se reafirma delante de CADA receta, no
    /// una vez por conexion. La solucion de raiz es el foco fijo del agente (ClienteAgente.FocoFijo).</summary>
    private List<RecetasSdl.Paso> ConFoco(List<RecetasSdl.Paso> pasos)
    {
        var todo = RecetasSdl.Foco(_ventana);
        todo.AddRange(pasos);
        return todo;
    }

    private void EmpujarFoco()
    {
        foreach (var p in RecetasSdl.Foco(_ventana)) _canal.Empujar(p.Evento);
    }

    // Para canales que no son el agente: se empuja cada evento respetando la espera (equivale a EmisorSdl).
    private int EmpujarPasos(IReadOnlyList<RecetasSdl.Paso> pasos)
    {
        int ultimo = 1;
        foreach (var p in pasos)
        {
            if (p.EsperaMs > 0) Thread.Sleep(p.EsperaMs);
            ultimo = _canal.Empujar(p.Evento);
        }
        return ultimo;
    }

    // ---- entrar / cargar / salir ---------------------------------------------------------------------------
    public string Entrar(int ranura = 1, int plazoMs = 90000)
    {
        if (ranura != 1) throw new FalloNativo("de momento solo hay plantilla de la ranura 1");
        int marca = Log().Count;
        if (EsperarPlantilla(new[] { "menu", "ranuras" }, plazoMs) == "menu")
        {
            bool enRanuras = false;
            for (int k = 0; k < 20 && !enRanuras; k++)        // recien pintado, el menu aun no atiende: se insiste
            {
                Clic(MenuCampana.X, MenuCampana.Y);
                try { EsperarPlantilla(new[] { "ranuras" }, 1500); enRanuras = true; }
                catch (FalloNativo) { if (!Coincide("menu")) { EsperarPlantilla(new[] { "ranuras" }, plazoMs); enRanuras = true; } }
            }
            if (!enRanuras) throw new FalloNativo("el menu no respondio al boton de campana");
        }
        EsperarPlantilla(new[] { "ranura1_ocupada" }, 5000);  // las ranuras se pintan despues que la cabecera
        for (int k = 0; k < 4; k++)                           // a veces no atiende el primer clic en la carta
        {
            Thread.Sleep(400);
            Clic(CartaRanura1.X, CartaRanura1.Y);
            var reloj = System.Diagnostics.Stopwatch.StartNew();
            while (reloj.ElapsedMilliseconds < 4000)
            {
                if (Log().Skip(marca).Any(l => l.Contains("as_load_campaign", StringComparison.Ordinal)))
                    return PasarCarga(marca, plazoMs);
                Thread.Sleep(100);
            }
            if (!Coincide("ranuras")) break;                  // ya no es ranuras: no volver a pulsar
        }
        return PasarCarga(marca, plazoMs);
    }

    public string PasarCarga(int desde, int plazoMs = 90000)
    {
        var reloj = System.Diagnostics.Stopwatch.StartNew();
        while (reloj.ElapsedMilliseconds < plazoMs)
        {
            var nuevas = Log().Skip(desde).ToList();
            foreach (var l in nuevas)
                if (l.Contains(EntradaActiva, StringComparison.Ordinal)) return l;
            if (SaltarAsercion()) continue;                   // pantalla "Assert Failed": ESC y seguir
            if (nuevas.Any(l => CargaLista.Any(m => l.Contains(m, StringComparison.Ordinal))))
            {
                Tecla("space");
                Thread.Sleep(400);
            }
            else Thread.Sleep(100);
        }
        throw new FalloNativo($"la carga no termino en {plazoMs} ms");
    }

    public void SalirAlMenu(int plazoMs = 20000)
    {
        bool enPausa = false;
        for (int k = 0; k < 3 && !enPausa; k++)
        {
            Tecla("esc");
            try { EsperarPlantilla(new[] { "pausa" }, 3000); enPausa = true; }
            catch (FalloNativo) { if (Coincide("menu")) return; }
        }
        if (!enPausa) throw new FalloNativo("no consigo abrir el menu de pausa");
        Thread.Sleep(300);
        Clic(SalirAlMenuPrincipal.X, SalirAlMenuPrincipal.Y);
        EsperarPlantilla(new[] { "menu" }, plazoMs);
    }

    public string Recargar(int ranura = 1, int plazoMs = 90000)
    {
        SalirAlMenu();
        Thread.Sleep(500);
        return Entrar(ranura, plazoMs);
    }

    /// <summary>REPARACION por trasplante (porte de resincronizar.py): este juego sale al menu, se le pone la
    /// partida buena (<see cref="Trasplante.Instalar"/>; la suya se aparta, no se borra), vuelve a entrar y se
    /// sella su azar `Rules` con el del juego bueno (ese estado no va en la partida). `semillaBuena` se llama al
    /// final, con este juego ya dentro. El juego bueno NO recarga ni debe avanzar mientras tanto. Devuelve la
    /// huella de la partida instalada.</summary>
    public string Reparar(string perfilBueno, string perfilPropio, string apartados, Func<uint> semillaBuena,
        int ranura = 1, int plazoMs = 90000)
    {
        SalirAlMenu();
        Thread.Sleep(500);
        string huella = Trasplante.Instalar(perfilBueno, perfilPropio, apartados);
        Entrar(ranura, plazoMs);
        Thread.Sleep(1500);                                   // como en el guion medido: la escena acaba de colocarse
        SellarAzarRules(semillaBuena());
        return huella;
    }

    // ---- lectura del combate -------------------------------------------------------------------------------
    public string? EstadoDeCombate()
    {
        var log = Log();
        for (int i = log.Count - 1; i >= 0; i--)
        {
            var m = ReEstado().Match(log[i]);
            if (m.Success) return m.Groups[1].Value == "bs_none" ? null : m.Groups[1].Value;
        }
        return null;
    }

    public Dictionary<int, Actor> Actores()
    {
        var log = Log();
        int inicio = 0;
        for (int i = log.Count - 1; i >= 0; i--)
            if (log[i].Contains("state change to bs_create", StringComparison.Ordinal)) { inicio = i; break; }
        var clases = ClasesHeroe();
        var salida = new Dictionary<int, Actor>();
        for (int i = inicio; i < log.Count; i++)
        {
            var m = ReActor().Match(log[i]);
            if (!m.Success) continue;
            int guid = int.Parse(m.Groups[1].Value);
            string clase = m.Groups[2].Value;
            string baseClase = Regex.Replace(clase, "_[A-Z]$", "");
            bool heroe = clases.Contains(baseClase) && !baseClase.StartsWith("corpse", StringComparison.Ordinal);
            salida[guid] = new Actor(guid, clase, heroe ? "heroe" : "monstruo", int.Parse(m.Groups[5].Value),
                double.Parse(m.Groups[7].Value, System.Globalization.CultureInfo.InvariantCulture));
        }
        return salida;
    }

    public string EsperarEstado(string[] nombres, int plazoMs = 40000, int desde = -1)
    {
        if (desde < 0) desde = Log().Count;
        var reloj = System.Diagnostics.Stopwatch.StartNew();
        while (reloj.ElapsedMilliseconds < plazoMs)
        {
            foreach (var l in Log().Skip(desde))
            {
                var m = ReEstado().Match(l);
                if (m.Success && nombres.Contains(m.Groups[1].Value)) return m.Groups[1].Value;
            }
            Thread.Sleep(50);
        }
        throw new FalloNativo($"el combate no llego a {string.Join('/', nombres)} en {plazoMs} ms (estado: {EstadoDeCombate()})");
    }

    /// <summary>Espera a que el combate quede esperando una orden del jugador (o termine). Devuelve el estado.</summary>
    public string? EsperarTurno(int plazoMs = 40000)
    {
        string? estado = EstadoDeCombate();
        if (estado != null && EsperaJugador.Contains(estado)) return estado;
        EsperarEstado(EsperaJugador.Append("bs_none").ToArray(), plazoMs, Math.Max(0, Log().Count - 400));
        return EstadoDeCombate();
    }

    public int PosicionEnPantalla(double xMundo, IReadOnlyDictionary<int, Actor> actores, string bando)
    {
        var ancla = actores.Values.Where(a => a.Bando == "heroe" && a.Rango == 1).Select(a => a.X).ToList();
        if (ancla.Count == 0) return (int)Math.Round((xMundo - MundoX0) * MundoEscala);
        double escala = bando == "heroe" ? MundoEscala : EscalaMonstruo;
        return (int)Math.Round(Heroe1X + (xMundo - ancla[0]) * escala);
    }

    /// <summary>Aplica una decision de combate: elige la habilidad (1..4) y pulsa sobre el actor, todo en UNA
    /// secuencia por el agente. Devuelve true si el juego la ejecuto (paso por bs_turn_do_skill).</summary>
    public bool AplicarDecision(int habilidad, int guid, int plazoMs = 40000)
    {
        var actores = Actores();
        if (!actores.TryGetValue(guid, out var objetivo)) return false;
        int x = PosicionEnPantalla(objetivo.X, actores, objetivo.Bando);
        int marca = Log().Count;
        Secuencia(ConFoco(RecetasSdl.HabilidadSobreObjetivo(habilidad, x, ActorY, _ventana)));
        var reloj = System.Diagnostics.Stopwatch.StartNew();
        while (reloj.ElapsedMilliseconds < 1500)
        {
            if (Log().Skip(marca).Any(l => l.Contains("bs_turn_do_skill", StringComparison.Ordinal)))
            {
                EsperarEstado(new[] { "bs_turn_select_skill", "bs_none" }, plazoMs, marca);
                return true;
            }
            Thread.Sleep(50);
        }
        return false;
    }

    /// <summary>Manda una receta (lista de pasos) por el canal, en una sola orden si el canal es el agente.</summary>
    public int Secuencia(IReadOnlyList<RecetasSdl.Paso> pasos)
        => _canal is CanalPorAgente a ? a.Secuencia(pasos) : EmpujarPasos(pasos);

    // ---- navegacion de la mazmorra -------------------------------------------------------------------------
    public void Andar(int ms, string tecla = "right")
    {
        EmpujarFoco();
        _canal.Empujar(EntradaSdl.Tecla(0, _ventana, tecla, true));
        Thread.Sleep(ms);
        _canal.Empujar(EntradaSdl.Tecla(0, _ventana, tecla, false));
    }

    /// <summary>Mantiene la tecla de andar hasta que el registro diga algo NUEVO (desde `desde`) con una de las
    /// marcas, o venza el plazo. Devuelve la linea o null.</summary>
    public string? AndarHasta(string[] marcas, int plazoMs = 30000, string tecla = "right", int desde = -1)
    {
        if (desde < 0) desde = Log().Count;
        EmpujarFoco();
        _canal.Empujar(EntradaSdl.Tecla(0, _ventana, tecla, true));
        try
        {
            var reloj = System.Diagnostics.Stopwatch.StartNew();
            while (reloj.ElapsedMilliseconds < plazoMs)
            {
                foreach (var l in Log().Skip(desde))
                    if (marcas.Any(m => l.Contains(m, StringComparison.Ordinal))) return l;
                Thread.Sleep(50);
            }
            return null;
        }
        finally { _canal.Empujar(EntradaSdl.Tecla(0, _ventana, tecla, false)); }
    }

    /// <summary>(x, y) del icono de la sala actual en el panel del mapa (la llama naranja), o null si el mapa no
    /// esta a la vista. El mapa se desplaza: se busca cada vez por el color.</summary>
    public (int X, int Y)? SalaActual()
    {
        var (ancho, _, bgra, _) = Captura.Pixeles(_hwnd);
        var xs = new List<int>();
        var ys = new List<int>();
        for (int y = Mapa.Y0; y < Mapa.Y1; y++)
        {
            int fila = y * ancho * 4;
            for (int x = Mapa.X0; x < Mapa.X1; x++)
            {
                byte b = bgra[fila + x * 4], g = bgra[fila + x * 4 + 1], r = bgra[fila + x * 4 + 2];
                if (r >= 150 && g is >= 50 and <= 135 && b < 45 && r - g > 80) { xs.Add(x); ys.Add(y); }
            }
        }
        if (xs.Count < 12 || xs.Max() - xs.Min() > 30 || ys.Max() - ys.Min() > 30) return null;
        return (xs.Sum() / xs.Count, ys.Sum() / ys.Count);
    }

    /// <summary>Va a la sala a (dx, dy) casillas de la actual: abre el mapa si hace falta, pulsa la sala y sigue
    /// andando hasta entrar en ella o empezar un combate. Devuelve la linea del registro que lo dice.</summary>
    public string IrASala(int dx, int dy, int plazoMs = 90000)
    {
        int inicio = Log().Count;
        // [27-nov-2026] Con la compilacion 26437048 el panel derecho ensena el INVENTARIO al entrar en la mazmorra, no el
        // mapa [MEDIDO 27-nov-2026 15:44, instancia P con ruinas-entrada: cuatro capturas en 4 s con 0 pixeles de llama;
        // un `tab` no lo cambio y el segundo si]. Antes se esperaba al mapa y se alternaba con `tab` (pulsarlo de mas lo
        // esconde): asi fallaba e2e_h3 («no encuentro la sala actual en el mapa»). Ahora, como `darkest.ir_a_sala` del
        // laboratorio (trampa 24), se pulsa la PESTANA del mapa (si ya se ve, no cambia nada) hasta ver la llama con el
        // detector de la mazmorra (<see cref="MostrarMapa"/>), que tambien vale mientras la mazmorra aun se pinta.
        // Plazo de 20 s, no 8: recien entrado, el juego tarda en atender la pestana [MEDIDO 27-nov-2026, registros de P: de
        // `m_IsInputActive=1` al primer `move to area 'cor...` 5-9 s en las 8 idas por aqui que salieron bien; con 8 s,
        // JuegoRealPruebas.D (dos juegos a la vez) fallo 3 de 5 veces sin que P llegara a andar]. Si el mapa sale antes, no
        // se espera nada de mas.
        // [28-nov-2026, seguimiento 7 b del port] Antes se daba por buena la PRIMERA llama estable y se hacia un solo clic, sin
        // mirar si el viaje arrancaba: con el inventario a la vista el detector ya tomo por llama otra cosa (6-oct, «817,700») y
        // el clic en falso dejaba a Seguir 90 s esperando para nada. Ahora es el camino de H4 (InterfazDeMazmorra.PulsarSala):
        // tras cada clic, 3 s para ver en el registro que el grupo echa a andar (`move to area` o `Battle!`); si no, se vuelve a
        // ensenar el mapa y se repite (6 intentos; el primero con el plazo largo, los demas con el normal).
        int vistas = 0;
        var r = InterfazDeMazmorra.PulsarSala(() => MostrarMapa(vistas++ == 0 ? 20000 : 5000), dx * PasoMapa, 4 + dy * PasoMapa, Clic,
            () => EsperarArranque(inicio, 3000), $"a ({dx},{dy}) de la actual");
        if (r.Clics == 0) throw new FalloNativo("no encuentro la sala actual en el mapa" + (r.Porque.StartsWith("la sala", StringComparison.Ordinal) ? ": " + r.Porque : ""));
        if (!r.Arranco) throw new FalloNativo($"el clic en la sala a ({dx},{dy}) no arranco el viaje en {r.Clics} intentos ({string.Join("; ", r.Relato)})");
        Thread.Sleep(600);
        return Seguir(inicio, plazoMs);
    }

    /// <summary>¿Ha echado a andar el grupo desde la linea <paramref name="inicio"/> del registro (`move to area` o `Battle!`)?
    /// Espera como mucho <paramref name="plazoMs"/>.</summary>
    private bool EsperarArranque(int inicio, int plazoMs)
    {
        var reloj = System.Diagnostics.Stopwatch.StartNew();
        do
        {
            if (Log().Skip(inicio).Any(l => l.Contains("move to area '", StringComparison.Ordinal) || l.Contains("Battle!", StringComparison.Ordinal)))
                return true;
            Thread.Sleep(150);
        } while (reloj.ElapsedMilliseconds < plazoMs);

        return false;
    }

    public string Seguir(int inicio = -1, int plazoMs = 90000)
    {
        if (inicio < 0) inicio = Log().Count;
        var reloj = System.Diagnostics.Stopwatch.StartNew();
        while (reloj.ElapsedMilliseconds < plazoMs)
        {
            int baldosas = Log().Skip(inicio).Count(l => l.Contains("Moved onto areatile", StringComparison.Ordinal));
            string? linea = AndarHasta(new[] { "Battle!", "move to area 'roo", "m_IsInputActive=0" }, 4000, "right", inicio);
            if (linea != null) return linea.Trim();
            if (Log().Skip(inicio).Count(l => l.Contains("Moved onto areatile", StringComparison.Ordinal)) == baldosas)
            {
                Tecla("up");                                   // parados al final del pasillo: la puerta
                Thread.Sleep(800);
            }
        }
        throw new FalloNativo($"no llegue a la sala en {plazoMs} ms");
    }

    // ---- azar Rules (por el agente: lectura y escritura desde el hilo principal) ----------------------------
    public nint BaseJuego()
    {
        if (_baseJuego == 0)
        {
            if (_agente == null) throw new FalloNativo("hace falta el agente para la base del juego");
            _baseJuego = (nint)long.Parse(_agente.Estado()["base"], System.Globalization.NumberStyles.HexNumber);
        }
        return _baseJuego;
    }

    /// <summary>Lee el estado (semilla) del generador `Rules` de la memoria del juego, por el agente.</summary>
    public uint LeerAzarRules()
    {
        if (_agente == null) throw new FalloNativo("hace falta el agente para leer el azar");
        return BinaryPrimitives.ReadUInt32LittleEndian(_agente.Leer(BaseJuego() + (nint)RvaRules, 4));
    }

    /// <summary>SELLA el azar `Rules`: escribe esa semilla en la memoria del juego (el agente lo hace desde el
    /// hilo principal). Es la regla 3 del protocolo (sellar el azar por accion).</summary>
    public void SellarAzarRules(uint semilla)
    {
        if (_agente == null) throw new FalloNativo("hace falta el agente para sellar el azar");
        byte[] b = new byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(b, semilla);
        _agente.Escribir(BaseJuego() + (nint)RvaRules, b);
    }

    /// <summary>Lo que deja el generador tras una tirada: s * 16807 mod (2^31 - 1). Para comprobar Park-Miller.</summary>
    public static uint SiguienteParkMiller(uint s) => (uint)((long)s * 16807 % ParkMillerM);

    /// <summary>[E3b] ¿Esa clase del registro (`crusader`, `skeleton_common_A`...) es de heroe? Las clases de heroe
    /// son las carpetas de `heroes\` del juego y de sus DLC; un cadaver no lo es nunca.</summary>
    public bool EsClaseDeHeroe(string clase)
    {
        string baseClase = Regex.Replace(clase, "_[A-Z]$", "");
        return !baseClase.StartsWith("corpse", StringComparison.Ordinal) && (ClasesHeroe().Contains(clase) || ClasesHeroe().Contains(baseClase));
    }

    private HashSet<string> ClasesHeroe()
    {
        if (_clasesHeroe != null) return _clasesHeroe;
        var clases = new HashSet<string>(StringComparer.Ordinal);
        string heroes = Path.Combine(_rutaRaiz, "heroes");
        if (Directory.Exists(heroes))
            foreach (var d in Directory.GetDirectories(heroes)) clases.Add(Path.GetFileName(d));
        string dlc = Path.Combine(_rutaRaiz, "dlc");
        if (Directory.Exists(dlc))
            foreach (var paquete in Directory.GetDirectories(dlc))
            {
                string h = Path.Combine(paquete, "heroes");
                if (Directory.Exists(h))
                    foreach (var d in Directory.GetDirectories(h)) clases.Add(Path.GetFileName(d));
            }
        return _clasesHeroe = clases;
    }
}
