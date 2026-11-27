namespace DDCoop.Juego;

/// <summary>Foto de la situacion del juego (lo que dice su registro, mas si vive y si su entrada esta retenida).</summary>
/// <param name="Zona">`rooX` / `corX`, o vacia si no se sabe (tras cargar, hasta que el grupo se mueva).</param>
/// <param name="EstadoCombate">`bs_...`, o vacio fuera de combate.</param>
/// <param name="Actividad">Contador de lineas del registro que cuentan como actividad: si no sube, nada ha pasado.</param>
/// <param name="Cargas">Campanas cargadas por ESTE proceso del juego desde que arranco. Con 0, el juego aun tiene en
/// memoria la partida que leyo al arrancar y NO adopta una carpeta cambiada despues [MEDIDO, e2e_h2 2026-10-05: Q
/// arrancado con una partida de pueblo, carpeta cambiada por una de mazmorra con el juego en el menu, y al entrar
/// cargo el PUEBLO y quito del disco los ficheros de la incursion]: para cambiarle la carpeta hay que reiniciarlo.</param>
public sealed record SituacionDelJuego(bool Vivo, PantallaDelJuego Pantalla, string Zona, int Baldosa, string EstadoCombate,
    bool EntradaActiva, bool EntradaRetenida, long Actividad, int Cargas = 0)
{
    public static SituacionDelJuego Muerto { get; } = new(false, PantallaDelJuego.Desconocida, "", 0, "", false, false, 0);

    public bool EnIncursion => Pantalla is PantallaDelJuego.Mazmorra or PantallaDelJuego.Combate;
}

/// <summary>Un punto de reposo del juego: su carpeta de partida quieta y sus generadores de azar de ESE instante.</summary>
/// <param name="Azar">nombre del generador (rules, presentacion, anonimo; battle solo en combate) -> estado.</param>
/// <param name="Descripcion">Para una persona: «sala rooG», «combate en bs_turn_select_skill», «menu»...</param>
public sealed record PuntoDeReposo(string CarpetaPerfil, IReadOnlyDictionary<string, uint> Azar, string Descripcion);

/// <summary>
/// UN JUEGO EN MARCHA manejado por el cooperativo: lo que el demonio necesita de el, en operaciones SINCRONAS que
/// bloquean hasta que el juego lo ha hecho (o lanzan <see cref="FalloNativo"/>). Es la costura que deja probar la
/// implementacion de <c>IJuego</c> del demonio sin abrir el juego. La de verdad es <see cref="JuegoEnMarcha"/>.
/// HILOS: todo se llama desde UN solo hilo (el de trabajo de quien lo maneja), salvo <see cref="Situacion"/>, que
/// vale desde cualquiera.
/// </summary>
public interface IJuegoControlado : IDisposable
{
    uint Pid { get; }

    /// <summary>La carpeta `profile_N` de la ranura cooperativa de este juego.</summary>
    string CarpetaPerfil { get; }

    Compilacion Compilacion { get; }

    /// <summary>Lee lo nuevo del registro y dice como esta el juego. Barata; desde cualquier hilo.</summary>
    SituacionDelJuego Situacion();

    /// <summary>Si la pantalla es <see cref="PantallaDelJuego.Desconocida"/>, mira si es el menu principal (plantilla).</summary>
    void IdentificarPantalla();

    /// <summary>Retiene (o suelta) la entrada del jugador: porteria del agente.</summary>
    void RetenerEntrada(bool retenida);

    /// <summary>Espera a que el juego este en un PUNTO DE REPOSO (menu; pueblo o sala aceptando entrada y sin
    /// moverse; combate esperando orden), retiene la entrada, espera a que el disco se quede quieto y lee los
    /// generadores. Vuelve con la entrada RETENIDA. Si no llega en el plazo lanza <see cref="FalloNativo"/> (y deja
    /// la entrada como estaba).</summary>
    PuntoDeReposo EsperarReposo(int plazoMs, CancellationToken cancelacion);

    /// <summary>Deja el juego en el menu principal (si ya esta, nada) y su carpeta de partida quieta. OJO: NO sirve
    /// para cambiarle la carpeta por otra partida: el juego guarda en memoria la cabecera de la campana y al volver
    /// a entrar no adopta la nueva [MEDIDO]; para eso hay que cerrarlo (<see cref="Cerrar"/>) y relanzarlo.</summary>
    void SalirAlMenu(int plazoMs, CancellationToken cancelacion);

    /// <summary>Entra en la campana de la ranura cooperativa, espera a que acepte entrada y a que la escena se
    /// asiente (si aparece en un combate, hasta que espere una orden). Devuelve donde ha quedado.</summary>
    string Entrar(int plazoMs, CancellationToken cancelacion);

    /// <summary>Los generadores de azar que existen ahora (el agente los lee en el hilo principal del juego).</summary>
    IReadOnlyDictionary<string, uint> LeerAzar();

    /// <summary>Sella esos generadores en la misma pasada del hilo principal del juego, o ninguno.</summary>
    void SellarAzar(IReadOnlyDictionary<string, uint> semillas);

    // --- ordenes de laboratorio (las usa la consola del demonio para llevar el juego a una situacion) ---

    /// <summary>Va a la sala a (dx, dy) casillas de la actual en el mapa; devuelve la linea del registro de llegada.</summary>
    string IrASala(int dx, int dy, int plazoMs);

    /// <summary>En combate: aplica la primera (habilidad 1..4, monstruo por rango) que el juego acepte y espera al
    /// turno siguiente. Null si no acepto ninguna.</summary>
    (int Habilidad, int Guid)? PrimeraAccionValida();

    /// <summary>Los actores que el registro ha colocado en el combate en curso, por guid: <c>guid:clase:bando:rango</c>.
    /// Un actor que murio sin dejar cadaver sigue saliendo con su ultimo rango (el registro no lo retira).</summary>
    IReadOnlyList<string> Actores();

    // --- [E3b] la expedicion por decisiones (docs\DISENO-EXPEDICION.md, secciones 9 y 14) ---

    /// <summary>Lo que la MEMORIA del juego dice del combate ahora (fuente verificada en vivo; <see cref="IFuenteDeCombate"/>).
    /// Desde cualquier hilo.</summary>
    LecturaDeCombate LeerCombate();

    /// <summary>SONDEO PERIODICO (lo llama el vigia, cada 100-250 ms; desde cualquier hilo): lee lo nuevo del registro
    /// y la memoria y, si el juego ACABA DE PARARSE en un punto que aun no se habia entregado (combate esperando la
    /// orden de un HEROE; combate terminado; sala en reposo), con el registro y el disco quietos, lo devuelve con el
    /// resumen del tramo que acaba ahi. Si no, null. Cada punto se entrega UNA vez.</summary>
    PuntoVisto? Sondear();

    /// <summary>El ultimo punto que <see cref="Sondear"/> entrego, si el juego SIGUE parado en el; si no, null (en
    /// transito, o parado en un punto que el sondeo aun no ha entregado). No espera.</summary>
    PuntoVisto? PuntoVigente();

    /// <summary>PORTERIA POR ZONAS (lista blanca): <c>libre</c> = todo pasa; <c>retenida</c> = solo pasa el movimiento
    /// del raton; <c>captura</c> = turno de ese heroe: pasa elegir habilidad y se RETIENE y apunta lo que confirma
    /// (clic sobre un actor, X de pasar). <see cref="RetenerEntrada"/> (cierre total) manda sobre esto.</summary>
    void FijarPorteria(string modo, int heroe);

    /// <summary>Las confirmaciones del jugador retenidas en modo captura desde la ultima vez (la porteria vuelve sola
    /// a <c>retenida</c> al retener una).</summary>
    IReadOnlyList<ConfirmacionRetenida> SacarConfirmaciones();

    /// <summary>APLICA una habilidad por sintesis de entrada (eventos propios: pasan la porteria): comprueba ANTES que
    /// el heroe de turno es ese y que cada objetivo existe y esta en su rango; elige la ranura (y comprueba en memoria
    /// que la habilidad elegida es <paramref name="habilidad"/>), pulsa sobre el primer objetivo y vuelve en cuanto el
    /// registro confirma <c>bs_turn_do_skill</c> (o no, en su plazo corto). NO espera al final del tramo.</summary>
    ResultadoDeAplicar AplicarHabilidad(int heroe, int ranura, string habilidad, IReadOnlyList<ObjetivoDeAccion> objetivos);

    /// <summary>APLICA «pasar» (un clic propio en la X del estandarte) y vuelve en cuanto el registro confirma que el
    /// turno se gasto sin habilidad.</summary>
    ResultadoDeAplicar AplicarPasar(int heroe);

    /// <summary>La formacion del combate en curso segun el registro (heroes y monstruos, con cadaveres).</summary>
    IReadOnlyList<ActorEnCombate> Formacion();

    /// <summary>Cierre NORMAL (WM_CLOSE) y espera. Nunca mata. True si el proceso termino.</summary>
    bool Cerrar(int plazoMs);

    // --- [H4b] la mazmorra fuera de combate (docs\DISENO-MAZMORRA-COOP.md seccion 9). Con implementacion por defecto:
    //     un juego que no la sepa dice que no, sin romper a nadie. La de verdad: JuegoEnMarchaMazmorra.cs. ---

    /// <summary>APLICA una orden de mazmorra por entrada sintetica: ANTES comprueba que el grupo esta en el punto que la
    /// orden resuelve (si no, <c>Aplicada</c> false y nada cambia) y vuelve con el juego PARADO en la parada siguiente.
    /// La modalidad <c>mazmorra</c> de <see cref="FijarPorteria"/> no la estorba (son eventos propios).</summary>
    ResultadoDeAplicar AplicarOrdenDeMazmorra(OrdenDeMazmorra orden) => new(false, false, "este juego no sabe aplicar ordenes de mazmorra", 0);

    /// <summary>De lo que el LIDER confirmo en su juego (porteria en modo <c>mazmorra</c>) a una orden, o null y el porque.</summary>
    (OrdenDeMazmorra? Orden, string Porque) InterpretarConfirmacionDeMazmorra(ConfirmacionRetenida c) =>
        (null, "este juego no interpreta confirmaciones de mazmorra.");

    /// <summary>Quien lee el MAPA de la partida (lo pone el demonio, que tiene el codec DSON).</summary>
    void FijarLectorDeMapa(Func<string, MapaDeMazmorra?> lector) { }

    /// <summary>El mapa de la incursion en curso (null sin lector o sin incursion).</summary>
    MapaDeMazmorra? Mapa() => null;
}
