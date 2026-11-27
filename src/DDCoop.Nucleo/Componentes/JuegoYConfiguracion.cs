namespace DDCoop.Nucleo.Componentes;

// ---------------------------------------------------------------------------------------------------------
// IJuego — lo que el demonio necesitara del juego (Fases 4 a 8). En la Fase 3 NO hay juego: solo existe esta
// interfaz y su doble (Dobles.JuegoDoble). La implementacion real hablara con el lanzador / agente gestionado
// (docs\PLATAFORMA.md). CERO datos del juego aqui: ni direcciones, ni nombres de pantalla, ni formatos.
// ---------------------------------------------------------------------------------------------------------

/// <summary>En que esta el juego, a grandes rasgos. Quien lo averigua es la implementacion de <see cref="IJuego"/>.</summary>
public enum PantallaJuego : byte
{
    Desconocida = 0,

    /// <summary>No hay juego conectado a este demonio.</summary>
    SinJuego = 1,
    Menu = 2,
    Cargando = 3,
    Pueblo = 4,
    Mazmorra = 5,
    Combate = 6,

    /// <summary>Butcher's Circus: el cooperativo se desactiva entero (ARQUITECTURA 6.2).</summary>
    Circo = 7,
}

/// <param name="Conectado">Hay un juego vivo y controlable.</param>
/// <param name="CarpetaPerfil">Carpeta del perfil cargado, o vacia.</param>
/// <param name="Pulso">Contador que sube cada vez que el juego cambia de estado (para descartar lecturas viejas).</param>
public sealed record EstadoJuego(bool Conectado, PantallaJuego Pantalla, string CarpetaPerfil, bool EnIncursion, ulong Pulso)
{
    public static EstadoJuego SinJuego { get; } = new(false, PantallaJuego.SinJuego, "", false, 0);
    public bool EnCirco => Pantalla == PantallaJuego.Circo;
}

public enum CodigoErrorJuego : byte
{
    Ninguno = 0,
    SinJuego = 1,

    /// <summary>El jugador esta en el Butcher's Circus: TODA operacion se niega (regla 2 de AGENTS.md).</summary>
    EnCirco = 2,

    /// <summary>La operacion no tiene sentido en la pantalla actual (sellar el azar en el menu...).</summary>
    NoAhora = 3,
    TiempoAgotado = 4,

    /// <summary>El juego rechazo o no confirmo la operacion.</summary>
    Fallo = 5,
}

/// <summary>La unica excepcion que lanzan las operaciones de <see cref="IJuego"/> (ademas de la cancelacion).</summary>
public sealed class JuegoException(CodigoErrorJuego codigo, string mensaje) : Exception(mensaje)
{
    public CodigoErrorJuego Codigo { get; } = codigo;
}

/// <summary>Una accion del jugador local que el juego ha INTERCEPTADO sin ejecutarla (cero prediccion local).</summary>
/// <param name="Previa">El conjunto de generadores de azar en el momento de capturarla (informativo: el que se sella
/// es el del RAID_COMMIT, que pone el Guardian).</param>
public sealed record AccionCapturada(AccionIncursion Accion, ConjuntoDeAzar Previa, ulong Pulso)
{
    /// <summary>[E3a] El turno con el que se activo la captura (<see cref="CapturaDeTurno.Turno"/>); 0 si la
    /// implementacion no lo sabe.</summary>
    public uint Turno { get; init; }
}

/// <param name="Aplicada">[E3a] True = el juego ha EMPEZADO a ejecutar la accion y lo ha confirmado (no que el tramo
/// haya acabado: eso llega por <see cref="IJuego.AlLlegarAPunto"/>). False = no la ejecuto y el juego sigue donde
/// estaba; el porque, en <c>Detalle</c>.</param>
/// <param name="Posterior">Informativo (puede ir vacio): el conjunto que vale para la barrera es el del PUNTO siguiente.</param>
public sealed record ResultadoAplicacion(bool Aplicada, ConjuntoDeAzar Posterior, string Detalle);

/// <param name="CarpetaPerfil">Carpeta donde quedo el guardado, ya QUIETO (tamano y fecha estables).</param>
public sealed record ResultadoGuardado(string CarpetaPerfil, IReadOnlyList<string> Ficheros, long TerminadoUtcMs)
{
    /// <summary>[E2] Los generadores de azar leidos EN EL MISMO punto de reposo que el guardado (vacio si la
    /// implementacion no los da): viajan con el perfil publicado y el que lo instala los sella al entrar.</summary>
    public ConjuntoDeAzar Azar { get; init; } = ConjuntoDeAzar.Vacio;

    /// <summary>[E2] Que punto de reposo era, para el registro («sala rooG», «combate bs_turn_select_skill»...).</summary>
    public string Punto { get; init; } = "";
}

public sealed record ResultadoCarga(bool Cargado, EstadoJuego Estado, string Detalle);

/// <summary>
/// El juego visto desde el demonio. REGLAS:
///  - los eventos se disparan en el hilo del bucle; las tareas, esperadas desde el bucle, reanudan en el bucle;
///  - las operaciones fallan con <see cref="JuegoException"/> y un <see cref="CodigoErrorJuego"/>; nunca devuelven
///    datos inventados cuando no hay juego;
///  - con <c>Estado.EnCirco</c> TODA operacion (menos consultar el estado) lanza <c>EnCirco</c>, y el demonio, al
///    ver ese estado, se despide de la partida (ADIOS con motivo Circo) hasta que el jugador salga;
///  - nada de esto escribe en la partida real del dueno: la implementacion solo trabaja con perfiles gestionados.
///
/// [E2] EL TRASPLANTE CON JUEGO (docs\DISENO-DEMONIO.md, seccion 15). El juego guarda en cada baldosa y en cada
/// turno, asi que su carpeta de perfil solo se puede cambiar con el juego FUERA de la campana. Orden en quien recibe:
/// <c>FijarBloqueoDeEntradaAsync(true)</c> -> <c>SoltarPerfilAsync</c> (el juego deja la carpeta: la implementacion
/// real lo CIERRA, porque salir al menu no basta [MEDIDO]) -> [el demonio cambia la carpeta] ->
/// <c>CargarPerfilAsync</c> (lo relanza y entra) -> <c>SellarAzarAsync</c> (con el conjunto que publico el
/// anfitrion) -> <c>FijarBloqueoDeEntradaAsync(false)</c>. En quien publica: <c>ForzarGuardadoAsync</c> (espera un
/// punto de reposo y el disco quieto, y devuelve con la entrada RETENIDA) -> [el demonio empaqueta y publica] ->
/// <c>FijarBloqueoDeEntradaAsync(false)</c> cuando los demas han cargado. Las que tardan (soltar, cargar, guardar)
/// llevan su plazo en la implementacion y ademas respetan la cancelacion.
///
/// [E3a] LA EXPEDICION POR DECISIONES (docs\DISENO-EXPEDICION.md; la lista numerada «lo que IJuego debe cumplir»
/// esta en su seccion 9). El juego avisa de cada PUNTO en que se para (<c>AlLlegarAPunto</c>); el demonio manda con
/// el su barrera. Cuando el Guardian concede el turno de un heroe, el demonio de su dueno activa la captura
/// (<c>FijarCapturaAsync</c>) y el juego entrega la intencion SIN ejecutarla (<c>AlCapturarAccion</c>). Con el
/// RAID_COMMIT, CADA demonio hace <c>SellarAzarAsync</c> + <c>AplicarAccionAsync</c> y espera el punto siguiente. Si
/// las barreras difieren, ronda de sincronizacion: las mismas llamadas del trasplante de arriba, y al acabar
/// <c>ConsultarPuntoAsync</c> dice donde ha quedado cada juego. <c>ForzarGuardadoAsync</c> solo vuelve en un PUNTO
/// DE REPARACION (B-3): sala o pueblo en reposo, o combate esperando la orden de un heroe con el turno ya guardado.
///
/// [H4a] LA MISION COOPERATIVA FUERA DE COMBATE (docs\DISENO-MAZMORRA-COOP.md). NO se anaden metodos: la mazmorra
/// reutiliza esta misma superficie, con contratos nuevos sobre los tipos:
///  - <see cref="AlLlegarAPunto"/> / <see cref="ConsultarPuntoAsync"/> producen tambien los PUNTOS de mazmorra de
///    <see cref="ClaseDePunto"/> 4..11 (reposo, curiosidad, trampa, obstaculo, hambre, botin, turno de campamento,
///    descanso, pueblo): el juego se para asi cada vez que el grupo queda a la espera de una decision del LIDER (o,
///    en acampada, del dueno del heroe de <see cref="PuntoDeExpedicion.Actor"/>).
///  - <see cref="FijarCapturaAsync"/> con <see cref="CapturaDeTurno.Actor"/> NULL y <see cref="ModoDeCaptura.Captura"/>
///    = capturar la INTENCION DE NAVEGACION del lider (elegir sala, abrir una curiosidad, acampar...). Con un heroe
///    en <c>Actor</c> sigue siendo captura de combate o de una habilidad de campamento.
///  - <see cref="AlCapturarAccion"/> entrega esas ordenes de mazmorra como <see cref="AccionIncursion"/> con el
///    <see cref="TipoAccion"/> que toque (<c>IrASala</c>, <c>Curio</c>, <c>Campamento</c>...), con identificadores
///    que valen en todas las maquinas (id de sala, de curiosidad, de habilidad, de plantel): nunca coordenadas.
///  - <see cref="AplicarAccionAsync"/> aplica tambien una orden de mazmorra (con <c>Actor</c> null, salvo la
///    habilidad de campamento): valida que el grupo este en el punto que esa orden resuelve y, si no, <c>Aplicada</c>
///    false con el porque; nada cambia. Lo que de verdad hace cada orden en el juego lo implementa H4b.
/// La lista numerada «lo que IJuego debe cumplir para H4b» esta en docs\DISENO-MAZMORRA-COOP.md.
/// </summary>
public interface IJuego
{
    /// <summary>Ultimo estado conocido. No hace E/S.</summary>
    EstadoJuego Estado { get; }

    event Action<EstadoJuego>? AlCambiarEstado;

    /// <summary>Pregunta al juego ahora mismo.</summary>
    Task<EstadoJuego> ConsultarEstadoAsync(CancellationToken cancelacion = default);

    /// <summary>[E2, antes LeerTripletaAsync] Lee el conjunto de generadores de azar que existen AHORA (fuera de
    /// un combate no trae <c>battle</c>).</summary>
    Task<ConjuntoDeAzar> LeerAzarAsync(CancellationToken cancelacion = default);

    /// <summary>[E2, antes SellarTripletaAsync] Escribe ("sella") esos generadores, todos en el mismo instante del
    /// juego o ninguno: justo antes de aplicar una accion confirmada y al entrar tras un trasplante. Falla
    /// (<c>NoAhora</c>) si el esquema no es el de esta implementacion o si alguno no existe ahora.</summary>
    Task SellarAzarAsync(ConjuntoDeAzar azar, CancellationToken cancelacion = default);

    /// <summary>El jugador local ha decidido una accion: el juego la retiene y la entrega aqui. [E3a] SOLO con la
    /// captura en <see cref="ModoDeCaptura.Captura"/> y solo acciones del heroe indicado; entregada UNA, el juego
    /// vuelve a <see cref="ModoDeCaptura.Retenida"/>. La accion va ENTERA y con identificadores que valen en todas
    /// las maquinas (id de plantel, guid del registro, id y ranura de habilidad): nunca coordenadas ni nombres.</summary>
    event Action<AccionCapturada>? AlCapturarAccion;

    /// <summary>Aplica una accion ya confirmada (propia o ajena: un unico camino de codigo). [E3a] Se llama justo
    /// despues de <see cref="SellarAzarAsync"/>, con el juego parado en el turno de <c>accion.Actor</c>. Vuelve en
    /// cuanto el juego CONFIRMA que la ha empezado (o que no): <c>Aplicada</c> false = el juego sigue donde estaba.
    /// Si el actor de turno no es ese, o un objetivo no esta donde dice (<see cref="RefActor.Rango"/>), NO se aplica.
    /// No espera al final del tramo: eso es <see cref="AlLlegarAPunto"/>. Tiene plazo propio.</summary>
    Task<ResultadoAplicacion> AplicarAccionAsync(AccionIncursion accion, CancellationToken cancelacion = default);

    /// <summary>
    /// [E3a] El juego se ha PARADO en un punto (docs\DISENO-EXPEDICION.md, seccion 3): le toca a un heroe y espera
    /// orden, el combate ha terminado, o ha quedado en reposo fuera de combate (tambien tras
    /// <see cref="CargarPerfilAsync"/>). Se dispara UNA vez por punto, en el bucle, y DESPUES de que el juego haya
    /// guardado: el punto trae los generadores, el resumen del tramo que acaba y la huella de estado, leidos con el
    /// juego quieto. Los turnos de MONSTRUO no son puntos: el juego los resuelve solo y caen dentro del tramo.
    /// </summary>
    event Action<PuntoDeExpedicion>? AlLlegarAPunto;

    /// <summary>[E3a] Donde esta parado el juego AHORA: el mismo punto (mismo <c>Numero</c>, mismo resumen) que
    /// anuncio <see cref="AlLlegarAPunto"/> si sigue en el, pero con los generadores y la huella de estado LEIDOS EN
    /// ESTE MOMENTO (tras un trasplante el demonio sella el azar DESPUES del anuncio y pregunta aqui); o null si esta
    /// en transito (animacion, turno de monstruo, cargando, pasillo) o fuera de una incursion. Acabado un combate
    /// la clase es <c>Reposo</c> (<c>FinDeCombate</c> solo se anuncia). No espera: quien necesite el punto siguiente
    /// escucha el evento.</summary>
    Task<PuntoDeExpedicion?> ConsultarPuntoAsync(CancellationToken cancelacion = default);

    /// <summary>[E3a] Fija que hace el juego con lo que el jugador local CONFIRMA (<see cref="ModoDeCaptura"/>). No
    /// es <see cref="FijarBloqueoDeEntradaAsync"/> (que lo retiene TODO durante un trasplante y manda sobre esto).
    /// Sobrevive a un cierre y relanzamiento del juego.</summary>
    Task FijarCapturaAsync(CapturaDeTurno captura, CancellationToken cancelacion = default);

    /// <summary>[E3a] El juego deja de poder seguir el paso (esta cargando, parado en una asercion, o no contesta) o
    /// vuelve a poder. En el bucle. El demonio lo cuenta a los demas (PLAYER_PAUSED): no es una desincronizacion.</summary>
    event Action<PausaDeJuego>? AlCambiarPausa;

    /// <summary>Espera a un PUNTO DE REPOSO (el juego no fuerza guardados: guarda solo) y a que el disco se quede
    /// quieto, y devuelve la carpeta y los generadores de ese instante. [E2] Vuelve con la entrada del jugador
    /// RETENIDA (si no, lo devuelto caducaria al momento): quien llama la suelta.</summary>
    Task<ResultadoGuardado> ForzarGuardadoAsync(CancellationToken cancelacion = default);

    /// <summary>[E2] Hace que el juego DEJE de usar su carpeta de perfil, de modo que al cargar despues adopte lo
    /// que haya en ella. Desde que vuelve y hasta <see cref="CargarPerfilAsync"/> el juego no escribe en la
    /// carpeta: es la ventana para cambiarla. COMO lo hace es cosa de la implementacion: la real CIERRA el juego
    /// (salir al menu no basta: el juego guarda en memoria la cabecera de la campana [MEDIDO]) y lo relanza al
    /// cargar; mientras tanto su <see cref="Estado"/> sigue «conectado», en <c>Cargando</c>.</summary>
    Task SoltarPerfilAsync(CancellationToken cancelacion = default);

    /// <summary>Hace que el juego cargue (o recargue) ese perfil: entra en la campana y espera a que acepte entrada
    /// y a que la escena se asiente. Tarda (de 23 a 83 s medidos): tiene plazo.</summary>
    Task<ResultadoCarga> CargarPerfilAsync(string carpetaPerfil, CancellationToken cancelacion = default);

    /// <summary>Bloquea o libera la entrada del jugador local ("Esperando a Beto").</summary>
    Task FijarBloqueoDeEntradaAsync(bool bloqueada, string motivo, CancellationToken cancelacion = default);
}

// ---------------------------------------------------------------------------------------------------------
// CONFIGURACION DEL DEMONIO (valores por defecto y su porque: docs\DISENO-DEMONIO.md, seccion 8)
// ---------------------------------------------------------------------------------------------------------

public enum ModoDeArranque : byte
{
    /// <summary>Este demonio crea (o retoma) la partida: arranca como Guardian si no encuentra a otro.</summary>
    Crear = 0,

    /// <summary>Se une a una partida que ya existe llamando a las semillas.</summary>
    Unirse = 1,
}

/// <summary>Plazos e intervalos. Todos se miden con <see cref="IReloj.AhoraMs"/>.</summary>
public sealed record Tiempos
{
    /// <summary>Cada cuanto late un enlace. 1 Hz (ARQUITECTURA 3.6).</summary>
    public TimeSpan IntervaloLatido { get; init; } = TimeSpan.FromSeconds(1);

    /// <summary>Silencio tras el cual un enlace se da por muerto.</summary>
    public TimeSpan TiempoSinLatido { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>Plazo para que una llamada TCP conecte.</summary>
    public TimeSpan PlazoDeConexion { get; init; } = TimeSpan.FromSeconds(4);

    /// <summary>Plazo de CADA paso del saludo (los manifiestos ya van calculados de antemano).</summary>
    public TimeSpan PlazoDeSaludo { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>Cuanto espera un candidato a que le lleguen votos antes de anunciarse.</summary>
    public TimeSpan VentanaDeEleccion { get; init; } = TimeSpan.FromSeconds(2);

    /// <summary>Cuanto espera un votante el anuncio de su candidato antes de pasar al siguiente id.</summary>
    public TimeSpan PlazoDeAnuncio { get; init; } = TimeSpan.FromSeconds(6);

    public TimeSpan ReintentoMinimo { get; init; } = TimeSpan.FromSeconds(1);
    public TimeSpan ReintentoMaximo { get; init; } = TimeSpan.FromSeconds(15);

    /// <summary>Duracion de una reserva de heroes sin renovar.</summary>
    public TimeSpan DuracionDeReserva { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>Duracion de un lease de pueblo sin renovar (~20 s, ARQUITECTURA 3.7).</summary>
    public TimeSpan DuracionDeLeaseDePueblo { get; init; } = TimeSpan.FromSeconds(20);

    public TimeSpan DuracionDeDeposito { get; init; } = TimeSpan.FromSeconds(60);

    /// <summary>Cuanto se guarda lo de un jugador caido antes de liberarlo (por si vuelve).</summary>
    public TimeSpan GraciaTrasCaida { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>Cada cuanto barre el Guardian lo vencido.</summary>
    public TimeSpan IntervaloDeBarrido { get; init; } = TimeSpan.FromSeconds(1);

    /// <summary>Si en este tiempo no llega ningun trozo de un blob en curso, la transferencia se da por parada.</summary>
    public TimeSpan PlazoDeTrozo { get; init; } = TimeSpan.FromSeconds(15);

    /// <summary>[E2] Cuanto espera el anfitrion a que su juego llegue a un punto de reposo con el disco quieto
    /// antes de publicar la partida.</summary>
    public TimeSpan PlazoDeReposo { get; init; } = TimeSpan.FromSeconds(60);

    /// <summary>[E2] Cuanto puede tardar el juego en SOLTAR su carpeta de partida (cerrarse con normalidad; el
    /// nombre viene de cuando se creia que bastaba salir al menu).</summary>
    public TimeSpan PlazoDeSalidaAlMenu { get; init; } = TimeSpan.FromSeconds(45);

    /// <summary>[E2] Cuanto puede tardar el juego en cargar la campana y aceptar entrada. Medido: de 23 a 83 s
    /// segun la carga del PC, sin mods; con 229 mods, unos 2,5 min (por eso es configurable: --plazo-carga).</summary>
    public TimeSpan PlazoDeCarga { get; init; } = TimeSpan.FromSeconds(180);

    /// <summary>[E2] Cuanto retiene el anfitrion su entrada esperando a que los demas confirmen la partida publicada
    /// (soltar la carpeta + instalar + cargar + sellar, con holgura). Pasado, la suelta y avisa: no expulsa a nadie.</summary>
    public TimeSpan PlazoDeConfirmacion => PlazoDeSalidaAlMenu + PlazoDeCarga + TimeSpan.FromSeconds(30);

    /// <summary>[E3a] Cuanto puede tardar un juego en sellar el azar y EMPEZAR una accion confirmada (no en acabar
    /// el tramo). Medido en E2: aplicar una decision tarda unos segundos.</summary>
    public TimeSpan PlazoDeAplicacion { get; init; } = TimeSpan.FromSeconds(60);

    /// <summary>[E3a] Cuanto espera el Guardian las barreras de un punto desde que ordena la accion (o desde que
    /// llega la primera barrera de un punto sin accion). Cubre aplicar y el tramo entero: la animacion, los turnos de
    /// monstruo que sigan (2-4 s cada uno) y una afliccion (~17 s). Pasado, quien falte es una desincronizacion
    /// («sin barrera»), salvo que haya avisado de que esta en pausa.</summary>
    public TimeSpan PlazoDeBarrera { get; init; } = TimeSpan.FromSeconds(120);

    /// <summary>[E3a] Lo mas que se le aguanta a un jugador en pausa (cargando, asercion, sin responder) sin
    /// tratarlo como una desincronizacion, diga lo que diga su aviso.</summary>
    public TimeSpan PlazoMaximoDePausa { get; init; } = TimeSpan.FromSeconds(300);

    public static Tiempos PorDefecto { get; } = new();
}

/// <summary>
/// Todo lo que un demonio necesita saber para arrancar. El ejecutable la lee de un JSON
/// (<c>ddcoop.json</c>) y de la linea de ordenes; las pruebas la construyen a mano.
/// </summary>
public sealed record ConfiguracionDemonio
{
    public ModoDeArranque Modo { get; init; } = ModoDeArranque.Crear;

    /// <summary>Nombre que ven los demas.</summary>
    public string NombreJugador { get; init; } = "Jugador";

    /// <summary>Nombre de la partida al crearla.</summary>
    public string NombreCoven { get; init; } = "Partida";

    /// <summary>
    /// Donde escucha ESTE demonio. La direccion es la del adaptador que elija el usuario (el de ZeroTier); por
    /// defecto solo la maquina local. NUNCA se escucha en 0.0.0.0 sin que el usuario lo pida.
    /// </summary>
    public PuntoFinal Escucha { get; init; } = new("127.0.0.1", ConstantesProtocolo.PuertoPorDefecto);

    /// <summary>Direccion que se anuncia a los demas en HELLO y en el directorio, si no es la de <c>Escucha</c>
    /// (vacia = la misma).</summary>
    public string HostAnunciado { get; init; } = "";

    /// <summary>A quien llamar para unirse (normalmente la IP de ZeroTier del que creo la partida).</summary>
    public IReadOnlyList<PuntoFinal> Semillas { get; init; } = [];

    /// <summary>
    /// Carpeta de datos PROPIA de este demonio: diario, blobs, directorio y su id. Cada demonio la suya (cuatro
    /// demonios en una maquina = cuatro carpetas). Nunca dentro de la carpeta del juego ni de la partida real.
    /// </summary>
    public string CarpetaDeDatos { get; init; } = "";

    /// <summary>De donde sale la huella de contenido; null = demonio sin juego (no puede ser aspirante con
    /// paridad, pero si Guardian de pruebas).</summary>
    public OrigenContenido? Contenido { get; init; }

    public PoliticaParidad Paridad { get; init; } = PoliticaParidad.PorDefecto;
    public Tiempos Tiempos { get; init; } = Tiempos.PorDefecto;
    public LimitesProtocolo Limites { get; init; } = LimitesProtocolo.PorDefecto;
    public OpcionesTransporte Transporte { get; init; } = new();

    /// <summary>Jugadores con juego que admite la partida.</summary>
    public int MaxJugadores { get; init; } = ConstantesProtocolo.MaxJugadores;

    /// <summary>Version del cooperativo que se anuncia en HELLO.</summary>
    public string VersionMod { get; init; } = "0.3.0-fase3";

    /// <summary>[E2] El Guardian publica su partida (trasplante de alta en curso) cada vez que admite a un jugador.
    /// Lo activa el ejecutable cuando el anfitrion lleva juego; sin juego la partida se publica a mano.</summary>
    public bool PublicarAlAdmitir { get; init; }

    /// <summary>[E3a] La expedicion cooperativa: limite de reparaciones y quien recarga en cada sincronizacion.</summary>
    public OpcionesDeExpedicion Expedicion { get; init; } = OpcionesDeExpedicion.PorDefecto;

    /// <summary>Si el diario fuerza la escritura fisica en cada entrada (true en la partida real).</summary>
    public bool DiarioSincrono { get; init; } = true;

    /// <summary>Entradas del diario entre instantanea e instantanea.</summary>
    public int EntradasPorInstantanea { get; init; } = 2000;
}
