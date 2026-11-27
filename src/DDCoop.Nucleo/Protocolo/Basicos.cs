namespace DDCoop.Nucleo.Protocolo;

/// <summary>
/// Canales del framing (ARQUITECTURA 3.6). Los tres viajan por la MISMA conexion TCP; el canal decide la
/// prioridad de salida (0 antes que 1 antes que 2) y lo que se puede descartar.
/// </summary>
public enum Canal : byte
{
    /// <summary>Control y comandos: fiable y ordenado. Nunca se descarta.</summary>
    Control = 0,

    /// <summary>Blobs troceados. Fiable; cede el paso al canal 0 entre trozo y trozo.</summary>
    Blobs = 1,

    /// <summary>Cosmetico: se puede fundir o descartar ANTES de escribirlo en el cable. JAMAS afecta a la
    /// simulacion.</summary>
    Cosmetico = 2,
}

/// <summary>
/// Tipo de mensaje: u16 = (grupo &lt;&lt; 8) | numero. Los grupos son los del catalogo de ARQUITECTURA 3.6
/// (0x0 sesion y paridad, 0x1 presencia y plantel, 0x2 pueblo, 0x3 expedicion, 0x4 incursion, 0x5 blobs,
/// 0x6 salud). El 0 no es un tipo valido. Los marcados [EXT] no estan en el catalogo de la v1.0: los anade
/// este diseno (ver docs\DISENO-DEMONIO.md, seccion "Catalogo"). Los numeros NO se reutilizan nunca.
/// </summary>
public enum TipoMensaje : ushort
{
    // --- 0x0 Sesion y paridad ---
    Hola = 0x0001,               // HELLO
    ManifiestoParidad = 0x0002,  // PARITY_MANIFEST
    VeredictoParidad = 0x0003,   // PARITY_VERDICT
    Bienvenida = 0x0004,         // WELCOME
    Rechazo = 0x0005,            // REJECT
    Latido = 0x0006,             // HEARTBEAT
    AnuncioGuardian = 0x0007,    // WARDEN_ANNOUNCE
    VotoGuardian = 0x0008,       // WARDEN_ELECT
    Directorio = 0x0009,         // [EXT] quien es quien y donde escucha
    Adios = 0x000A,              // [EXT] salida voluntaria
    DiarioReplica = 0x000B,      // [EXT] una entrada del diario durable, del Guardian a los demas
    DiarioAcuse = 0x000C,        // [EXT] hasta que indice tiene el seguidor
    DiarioPide = 0x000D,         // [EXT] "mandame el diario desde este indice"
    DiarioInstantanea = 0x000E,  // [EXT] estado completo cuando el diario del otro no sirve

    // --- 0x1 Presencia y plantel ---
    Presencia = 0x0101,          // PRESENCE
    InstantaneaPlantel = 0x0102, // ROSTER_SNAPSHOT
    ReservaPide = 0x0103,        // RESERVE_REQ
    ReservaConcede = 0x0104,     // RESERVE_GRANT
    ReservaDeniega = 0x0105,     // RESERVE_DENY
    ReservaRenueva = 0x0106,     // RESERVE_RENEW
    ReservaLibera = 0x0107,      // RESERVE_RELEASE

    // --- 0x2 Pueblo ---
    LeasePuebloPide = 0x0201,    // TOWN_LEASE_REQ
    LeasePuebloConcede = 0x0202, // TOWN_LEASE_GRANT
    LeasePuebloDeniega = 0x0203, // TOWN_LEASE_DENY
    DepositoPide = 0x0204,       // ESCROW_REQ
    DepositoConcede = 0x0205,    // ESCROW_GRANT
    DepositoLibera = 0x0206,     // ESCROW_RELEASE
    PuebloIntento = 0x0207,      // TOWN_INTENT
    PuebloConfirma = 0x0208,     // TOWN_COMMIT
    PuebloRechaza = 0x0209,      // TOWN_REJECT
    PuebloHuella = 0x020A,       // TOWN_HASH
    PuebloPuntoControl = 0x020B, // TOWN_CHECKPOINT
    SemanaPropone = 0x020C,      // WEEK_PROPOSE
    SemanaVota = 0x020D,         // WEEK_VOTE
    SemanaConfirma = 0x020E,     // WEEK_COMMIT
    LeasePuebloRenueva = 0x020F, // [EXT] latido de un lease de pueblo
    LeasePuebloLibera = 0x0210,  // [EXT] soltar un lease de pueblo
    DepositoDeniega = 0x0211,    // [EXT] no hay fondo para el deposito

    // --- 0x3 Expedicion y reparto ---
    ExpedCrea = 0x0301,          // EXPED_CREATE
    ExpedLista = 0x0302,         // EXPED_LIST
    ExpedOfertaUnion = 0x0303,   // EXPED_JOIN_OFFER
    ExpedPideUnion = 0x0304,     // EXPED_JOIN_REQ
    ExpedConcedeUnion = 0x0305,  // EXPED_JOIN_GRANT
    ExpedDeniegaUnion = 0x0306,  // EXPED_JOIN_DENY
    ExpedIgnora = 0x0307,        // EXPED_IGNORE
    PropiedadFija = 0x0308,      // OWNERSHIP_SET
    Listo = 0x0309,              // READY
    EmbarqueConfirma = 0x030A,   // EMBARK_COMMIT

    // --- 0x4 Incursion y combate ---
    TurnoConcede = 0x0401,       // RAID_TURN_GRANT
    IncursionIntento = 0x0402,   // RAID_INTENT
    IncursionConfirma = 0x0403,  // RAID_COMMIT
    MonstruoConfirma = 0x0404,   // MONSTER_COMMIT
    TestigoFija = 0x0405,        // TOKEN_SET ("la antorcha")
    IncursionBarrera = 0x0406,   // RAID_BARRIER
    IncursionDesinc = 0x0407,    // RAID_DESYNC
    IncursionFin = 0x0408,       // RAID_END
    Liquidacion = 0x0409,        // SETTLEMENT
    IncursionRechaza = 0x040A,   // [EXT, E3a] RAID_REJECT: la intencion no vale y por que (nada cambia)
    MazmorraConcede = 0x040B,    // [H4a] RAID_LEAD_GRANT: le toca decidir al LIDER (navegacion y eventos fuera de combate)

    // --- 0x5 Blobs ---
    BlobOferta = 0x0501,         // BLOB_OFFER
    BlobQuiero = 0x0502,         // BLOB_WANT
    BlobTrozo = 0x0503,          // BLOB_CHUNK
    BlobFin = 0x0504,            // BLOB_DONE
    BarreraCarga = 0x0505,       // LOAD_BARRIER
    CargaLista = 0x0506,         // LOAD_READY
    Reanudar = 0x0507,           // RESUME (el de 0x5 y el de 0x6 son el MISMO mensaje)

    // --- 0x6 Salud ---
    ParCaido = 0x0601,           // PEER_LOST
    AnfitrionReclama = 0x0602,   // HOST_CLAIM
    AnfitrionAsigna = 0x0603,    // HOST_ASSIGN
    Pausa = 0x0604,              // PAUSE
    JugadorEnPausa = 0x0605,     // [EXT, E3a] PLAYER_PAUSED: un juego esta cargando, en una asercion o sin responder
}

/// <summary>Por que no se pudo leer o escribir algo del protocolo. Codigo estable: las pruebas y el registro de
/// sucesos lo usan, no el texto.</summary>
public enum CodigoErrorProtocolo
{
    Ninguno = 0,

    /// <summary>El campo pide mas bytes de los que quedan (cadena cortada, lista que promete mas de lo que hay).</summary>
    DatosInsuficientes,

    /// <summary>La longitud declarada de la trama pasa del limite. Se detecta con solo 4 bytes leidos.</summary>
    TramaDemasiadoGrande,

    /// <summary>La longitud declarada no llega ni para la cabecera (9 bytes).</summary>
    TramaDemasiadoCorta,

    /// <summary>Canal fuera de 0..2.</summary>
    CanalInvalido,

    /// <summary>El tipo existe pero llego por un canal que no es el suyo.</summary>
    CanalIncorrecto,

    /// <summary>Tipo 0.</summary>
    TipoInvalido,

    /// <summary>Tipo que este binario no conoce. NO es fatal: se anota y se sigue (un par mas nuevo).</summary>
    TipoDesconocido,

    /// <summary>schemaVer 0.</summary>
    VersionInvalida,

    CadenaDemasiadoLarga,

    /// <summary>La cadena no es UTF-8 valido (o, al escribir, es nula o tiene sustitutos sueltos).</summary>
    CadenaInvalida,

    ListaDemasiadoLarga,
    BloqueDemasiadoGrande,

    /// <summary>Un valor que el formato no admite (un booleano que no es 0 ni 1, un numero de ranuras distinto de 4...).</summary>
    ValorFueraDeRango,

    /// <summary>Sobran bytes tras leer un mensaje de la MISMA version que conocemos.</summary>
    BasuraAlFinal,

    /// <summary>El seq de trama no es el anterior + 1.</summary>
    SecuenciaInvalida,

    /// <summary>Al escribir: el mensaje no cabe en una trama.</summary>
    MensajeDemasiadoGrande,
}

/// <summary>Un error de protocolo como valor (para las API que no lanzan).</summary>
public readonly record struct ErrorProtocolo(CodigoErrorProtocolo Codigo, string Texto)
{
    public static readonly ErrorProtocolo Ninguno = new(CodigoErrorProtocolo.Ninguno, "");
    public bool Hay => Codigo != CodigoErrorProtocolo.Ninguno;
    public override string ToString() => Hay ? $"{Codigo}: {Texto}" : "sin error";
}

/// <summary>
/// La UNICA excepcion que pueden lanzar el lector, el escritor y los codecs de mensajes. Regla del nucleo: ante
/// bytes hostiles o al azar, nada de lo que hay en <c>DDCoop.Nucleo.Protocolo</c> lanza otra cosa (ni
/// IndexOutOfRange, ni OutOfMemory por una longitud inventada). Las API <c>Intentar*</c> y
/// <c>RegistroDeMensajes.Decodificar</c> ni siquiera lanzan esta: devuelven el error como valor.
/// </summary>
public sealed class ProtocoloException(CodigoErrorProtocolo codigo, string mensaje) : Exception(mensaje)
{
    public CodigoErrorProtocolo Codigo { get; } = codigo;
    public ErrorProtocolo ComoError() => new(Codigo, Message);
}

/// <summary>
/// Limites de tamano. Nunca se confia en una longitud que viene de la red: toda longitud se compara con estos
/// limites Y con los bytes que quedan de verdad ANTES de reservar memoria.
/// </summary>
public sealed record LimitesProtocolo
{
    /// <summary>Maximo del campo <c>len</c> de una trama (cabecera de 9 bytes + carga). 1 MiB.</summary>
    public int MaxLongitudTrama { get; init; } = 1 << 20;

    /// <summary>Maximo de bytes UTF-8 de una cadena (el formato admite hasta 65535).</summary>
    public int MaxBytesCadena { get; init; } = 8192;

    /// <summary>Maximo de elementos de una lista (el formato admite hasta 65535). 229 mods hoy; 8192 da margen.</summary>
    public int MaxElementosLista { get; init; } = 8192;

    /// <summary>Maximo de un bloque de bytes (trozo de blob, efecto de pueblo, instantanea del diario).</summary>
    public int MaxBytesBloque { get; init; } = (1 << 20) - 64;

    /// <summary>Carga maxima de un mensaje: lo que cabe en una trama.</summary>
    public int MaxCarga => MaxLongitudTrama - CodecDeTramas.TamCabecera;

    public static LimitesProtocolo PorDefecto { get; } = new();
}

/// <summary>Constantes del protocolo que no son limites.</summary>
public static class ConstantesProtocolo
{
    /// <summary>Version global del protocolo (campo <c>proto</c> de HELLO). Si no coincide EXACTAMENTE, REJECT.
    /// La evolucion compatible se hace con el schemaVer de cada mensaje, no subiendo esto.</summary>
    public const uint Proto = 1;

    /// <summary>Puerto TCP por defecto del cooperativo (regla 3 de AGENTS.md). El 33333 UDP es del juego.</summary>
    public const int PuertoPorDefecto = 34333;

    /// <summary>Jugadores con juego por partida.</summary>
    public const int MaxJugadores = 4;

    /// <summary>Ranuras de una expedicion: EXACTAMENTE 4 (invariante I3).</summary>
    public const int RanurasPorExpedicion = 4;

    /// <summary>Tamano por defecto de un trozo de blob. Pequeno a proposito: entre trozo y trozo se cuelan los
    /// mensajes de control.</summary>
    public const int TamTrozoBlob = 32 * 1024;
}
