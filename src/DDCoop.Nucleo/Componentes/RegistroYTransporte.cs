namespace DDCoop.Nucleo.Componentes;

// ---------------------------------------------------------------------------------------------------------
// REGISTRO DE SUCESOS
// ---------------------------------------------------------------------------------------------------------

public enum NivelSuceso : byte
{
    Traza = 0,
    Info = 1,
    Aviso = 2,
    Error = 3,
}

/// <summary>Un suceso anotado. <c>Codigo</c> es un identificador ESTABLE en mayusculas (GUARDIAN_ELEGIDO,
/// PARIDAD_RECHAZADA...): las pruebas y las herramientas buscan por codigo, nunca por el texto.</summary>
public readonly record struct Suceso(long TMs, NivelSuceso Nivel, string Componente, string Codigo, string Texto);

/// <summary>
/// Registro de sucesos del demonio. Se puede llamar desde CUALQUIER hilo. No lanza. Implementaciones:
/// <see cref="RegistroNulo"/>, <c>Dobles.RegistroEnMemoria</c> (pruebas) y la de fichero del ejecutable.
/// Cada componente anota con su nombre corto en <c>componente</c>: red, sesion, reservas, blobs, paridad, demonio.
/// </summary>
public interface IRegistro
{
    bool Activo(NivelSuceso nivel);
    void Anotar(NivelSuceso nivel, string componente, string codigo, string texto);
}

public static class ExtensionesDeRegistro
{
    public static void Traza(this IRegistro r, string componente, string codigo, string texto)
    {
        if (r.Activo(NivelSuceso.Traza)) r.Anotar(NivelSuceso.Traza, componente, codigo, texto);
    }

    public static void Info(this IRegistro r, string componente, string codigo, string texto) =>
        r.Anotar(NivelSuceso.Info, componente, codigo, texto);

    public static void Aviso(this IRegistro r, string componente, string codigo, string texto) =>
        r.Anotar(NivelSuceso.Aviso, componente, codigo, texto);

    public static void Error(this IRegistro r, string componente, string codigo, string texto) =>
        r.Anotar(NivelSuceso.Error, componente, codigo, texto);
}

/// <summary>No anota nada.</summary>
public sealed class RegistroNulo : IRegistro
{
    public static RegistroNulo Instancia { get; } = new();
    public bool Activo(NivelSuceso nivel) => false;

    public void Anotar(NivelSuceso nivel, string componente, string codigo, string texto)
    {
    }
}

// ---------------------------------------------------------------------------------------------------------
// TRANSPORTE (lo implementa DDCoop.Red; doble: Dobles.RedEnMemoria)
// ---------------------------------------------------------------------------------------------------------

public enum SentidoConexion : byte
{
    /// <summary>Nos llamaron (estabamos escuchando).</summary>
    Entrante = 0,

    /// <summary>Llamamos nosotros con <c>Conectar</c>.</summary>
    Saliente = 1,
}

public enum MotivoCierre : byte
{
    /// <summary>La cerro este lado con <c>Cerrar</c>.</summary>
    Local = 0,

    /// <summary>La cerro el otro lado de forma ordenada.</summary>
    Remoto = 1,
    ErrorDeRed = 2,

    /// <summary>Trama mal formada, seq con hueco o mensaje ilegible: no se puede seguir leyendo el flujo.</summary>
    ErrorDeProtocolo = 3,

    /// <summary><c>Conectar</c> no llego a abrir (rechazada, inalcanzable o fuera de plazo). No hubo <c>AlAbrir</c>.</summary>
    FalloAlConectar = 4,

    /// <summary>Paso el plazo de <c>VigilarLatido</c> sin recibir nada.</summary>
    SinLatido = 5,

    /// <summary>El otro no lee: la cola de salida paso de su limite.</summary>
    ColaDesbordada = 6,

    /// <summary>El transporte se esta apagando (<c>Dispose</c>).</summary>
    Apagado = 7,
}

public enum ResultadoEnvio : byte
{
    /// <summary>En la cola de salida. No garantiza que llegue: si la conexion cae, llega <c>AlCerrar</c>.</summary>
    Encolado = 0,
    ConexionDesconocida = 1,

    /// <summary>El mensaje no se pudo codificar (no cabe, cadena nula...). La conexion sigue viva.</summary>
    MensajeInvalido = 2,
    ColaLlena = 3,
}

/// <summary>Datos de la trama en la que llego un mensaje.</summary>
/// <param name="VersionMayor">El emisor usa un schemaVer mayor que el nuestro para ese mensaje.</param>
public readonly record struct MetadatosTrama(Canal Canal, uint Seq, ushort VersionRecibida, bool VersionMayor);

public sealed record InfoConexion(IdConexion Id, SentidoConexion Sentido, PuntoFinal Remoto, long AbiertaEnMs,
    long UltimoRecibidoMs, int RttMs, ulong TramasEnviadas, ulong TramasRecibidas, ulong BytesEnviados,
    ulong BytesRecibidos, int TramasEnCola);

/// <summary>
/// Quien recibe lo que pasa en el transporte (la capa de sesion). TODAS las llamadas llegan en el hilo del
/// bucle, de una en una y en orden. Garantias del transporte:
///  - por cada conexion: como mucho un <c>AlAbrir</c>, luego cero o mas <c>AlRecibir</c>/<c>AlNoEntender</c>, y
///    EXACTAMENTE un <c>AlCerrar</c> (tambien si la cerro este lado, y tambien si <c>Conectar</c> fallo: en ese
///    caso llega <c>AlCerrar(FalloAlConectar)</c> sin <c>AlAbrir</c>);
///  - nada de una conexion despues de su <c>AlCerrar</c>;
///  - ninguna de estas llamadas ocurre DENTRO de una llamada a <c>ITransporte</c> (siempre se encolan).
/// </summary>
public interface IOyenteDeTransporte
{
    void AlAbrir(IdConexion conexion, SentidoConexion sentido, PuntoFinal remoto);
    void AlRecibir(IdConexion conexion, IMensaje mensaje, MetadatosTrama meta);

    /// <summary>Llego una trama bien formada de un tipo que este binario no conoce. No es fatal.</summary>
    void AlNoEntender(IdConexion conexion, ushort tipo, ushort version, int bytesDeCarga);

    void AlCerrar(IdConexion conexion, MotivoCierre motivo, string detalle);
}

/// <summary>
/// Transporte de tramas: conexiones TCP punto a punto, sin saber nada de jugadores ni de quien es el Guardian
/// (la topologia en estrella la decide la capa de sesion: quien llama a quien). Responsabilidades:
/// framing (<see cref="CodecDeTramas"/>), seq de trama por conexion y sentido (1, 2, 3... sin huecos; si no
/// cuadra, cierra con <c>ErrorDeProtocolo</c>), prioridad de salida por canal (0 &gt; 1 &gt; 2), latido y plazo
/// de silencio, y limites (trama maxima, cola de salida). TCP_NODELAY siempre.
/// HILOS: todos los metodos se llaman desde el bucle y ninguno bloquea; el resultado llega por el oyente.
/// </summary>
public interface ITransporte : IDisposable
{
    /// <summary>Fija el oyente. Una sola vez, antes de escuchar o conectar.</summary>
    void Iniciar(IOyenteDeTransporte oyente);

    /// <summary>Empieza a aceptar conexiones en <paramref name="local"/> (puerto 0 = efimero). Devuelve el punto
    /// final REAL. Lanza <see cref="TransporteException"/> si no puede (puerto ocupado...). NUNCA 0.0.0.0 por
    /// defecto: la direccion la elige el usuario (selector de adaptador, ARQUITECTURA 3.6).</summary>
    PuntoFinal Escuchar(PuntoFinal local);

    void DejarDeEscuchar();

    /// <summary>Donde se esta escuchando, o null.</summary>
    PuntoFinal? EscuchandoEn { get; }

    /// <summary>Inicia una conexion saliente y vuelve en el acto con su id. El desenlace llega por el oyente:
    /// <c>AlAbrir</c>, o <c>AlCerrar(FalloAlConectar)</c> al agotar <paramref name="plazo"/>.</summary>
    IdConexion Conectar(PuntoFinal remoto, TimeSpan plazo);

    /// <summary>Encola un mensaje para esa conexion. No bloquea.</summary>
    ResultadoEnvio Enviar(IdConexion conexion, IMensaje mensaje);

    /// <summary>Activa el latido en esa conexion: manda HEARTBEAT cada <paramref name="intervalo"/> si no se ha
    /// mandado otra cosa, y cierra con <c>SinLatido</c> si pasa <paramref name="tiempoSinRecibir"/> sin recibir
    /// NADA. Los HEARTBEAT no se entregan al oyente. Sin esta llamada la conexion no late ni caduca.</summary>
    void VigilarLatido(IdConexion conexion, TimeSpan intervalo, TimeSpan tiempoSinRecibir);

    /// <summary>Cierra de forma ordenada: primero sale lo que ya estaba encolado. Llegara <c>AlCerrar(Local)</c>.</summary>
    void Cerrar(IdConexion conexion, string detalle = "");

    InfoConexion? Info(IdConexion conexion);
    IReadOnlyList<InfoConexion> Conexiones { get; }
}

/// <summary>Fallo del transporte al escuchar (puerto ocupado, direccion invalida).</summary>
public sealed class TransporteException(string mensaje, Exception? causa = null) : Exception(mensaje, causa);

/// <summary>Opciones del transporte TCP. Los valores por defecto valen para la partida real.</summary>
public sealed record OpcionesTransporte
{
    /// <summary>Tramas que pueden esperar en la cola de salida de UNA conexion antes de darla por atascada.</summary>
    public int MaxTramasEnCola { get; init; } = 4096;

    /// <summary>Bytes que pueden esperar en la cola de salida de una conexion.</summary>
    public int MaxBytesEnCola { get; init; } = 32 * 1024 * 1024;

    /// <summary>Conexiones simultaneas (entrantes + salientes). 4 jugadores + sondas de eleccion + margen.</summary>
    public int MaxConexiones { get; init; } = 32;

    /// <summary>Tamano del bufer de lectura del socket.</summary>
    public int TamBuferLectura { get; init; } = 64 * 1024;

    public LimitesProtocolo Limites { get; init; } = LimitesProtocolo.PorDefecto;
}
