namespace DDCoop.Nucleo.Componentes;

// ---------------------------------------------------------------------------------------------------------
// MENSAJERIA POR JUGADOR (la da DDCoop.Sesion; doble: Dobles.EstrellaEnMemoria)
// Los demas componentes NO ven conexiones: ven jugadores ya admitidos.
// ---------------------------------------------------------------------------------------------------------

/// <summary>
/// Un componente que atiende ciertos tipos de mensaje. La sesion le entrega SOLO mensajes de jugadores ya
/// ADMITIDOS (tras WELCOME), en el hilo del bucle. <paramref name="origen"/> es el jugador de la conexion por
/// la que llego: es la UNICA identidad fiable (el campo <c>Jugador</c> de dentro del mensaje se compara con
/// ella y, si no coincide, el mensaje se descarta y se anota).
/// </summary>
public interface IManejadorDeMensajes
{
    /// <summary>Tipos que atiende. Cada tipo tiene UN solo manejador en todo el demonio.</summary>
    IReadOnlyCollection<TipoMensaje> TiposAtendidos { get; }

    void Atender(IdJugador origen, IMensaje mensaje);
}

/// <summary>
/// Envio de mensajes entre jugadores admitidos, sobre la estrella. Solo se habla con los VECINOS: un seguidor,
/// con el Guardian; el Guardian, con todos. Todo desde el hilo del bucle; nada bloquea.
/// BUCLE LOCAL: en el demonio que es Guardian, <c>EnviarAlGuardian</c> y <c>EnviarA(Yo, ...)</c> entregan el
/// mensaje a los manejadores locales con <c>origen = Yo</c> (encolado, nunca reentrante). Asi el codigo cliente
/// de un componente es el mismo sea o no Guardian su demonio.
/// </summary>
public interface IMensajeria
{
    /// <summary>Mi id de jugador; <c>Ninguno</c> hasta que me admiten por primera vez.</summary>
    IdJugador Yo { get; }

    /// <summary>El Guardian actual; <c>Ninguno</c> si no hay o no se sabe.</summary>
    IdJugador Guardian { get; }

    bool SoyGuardian { get; }
    Termino Termino { get; }

    /// <summary>False si ahora mismo no hay enlace admitido con el Guardian (el mensaje se pierde: el que llama
    /// reintenta cuando la sesion avise de que vuelve a haber Guardian).</summary>
    bool EnviarAlGuardian(IMensaje mensaje);

    /// <summary>A un vecino concreto. False si no es vecino o no esta conectado.</summary>
    bool EnviarA(IdJugador destino, IMensaje mensaje);

    /// <summary>Solo el Guardian: a todos los DEMAS admitidos (no a si mismo), salvo <paramref name="excepto"/>.
    /// Devuelve a cuantos se encolo.</summary>
    int Difundir(IMensaje mensaje, IdJugador excepto = default);

    /// <summary>Da de alta un manejador. Lanza si alguno de sus tipos ya tiene manejador. Antes de <c>Iniciar</c>.</summary>
    void Registrar(IManejadorDeMensajes manejador);
}

// ---------------------------------------------------------------------------------------------------------
// SESION, PRESENCIA Y GUARDIAN (lo implementa DDCoop.Sesion)
// ---------------------------------------------------------------------------------------------------------

public enum EstadoSesion : byte
{
    Detenida = 0,

    /// <summary>Llamando a las semillas o al Guardian conocido.</summary>
    Buscando = 1,

    /// <summary>Conectado a un Guardian, en mitad del saludo (HELLO -> PARITY_MANIFEST -> PARITY_VERDICT -> WELCOME | REJECT).</summary>
    Saludando = 2,

    /// <summary>Sin Guardian: votando o esperando votos.</summary>
    Eligiendo = 3,

    /// <summary>Admitido por un Guardian.</summary>
    Seguidor = 4,
    Guardian = 5,

    /// <summary>El Guardian nos rechazo por algo que no se arregla reintentando (paridad, proto, coven). Se queda
    /// asi hasta <c>Reintentar</c>.</summary>
    Rechazada = 6,
}

/// <summary>Lo que se sabe de un jugador.</summary>
/// <param name="Conectado">Si su enlace esta vivo ahora (visto desde el Guardian).</param>
/// <param name="ParidadOk">Si su ultimo PARITY_MANIFEST dio veredicto <c>Ok</c>.</param>
public sealed record FichaPresencia(IdJugador Jugador, string Nombre, bool Conectado, EstadoJugador Estado,
    IdSesion? Sesion, IReadOnlyList<UidHeroe> HeroesPropios, long DesdeUtcMs, bool ParidadOk, int RttMs);

/// <summary>Tabla de presencia: la misma en todos los demonios (el Guardian la difunde con PRESENCE,
/// DIRECTORIO y PEER_LOST).</summary>
public interface IPresencia
{
    IReadOnlyList<FichaPresencia> Tabla { get; }
    FichaPresencia? De(IdJugador jugador);

    /// <summary>Publica donde estoy YO. Si no cambia nada respecto a lo ultimo publicado, no manda nada.</summary>
    void PublicarLocal(EstadoJugador estado, IdSesion? sesion, IReadOnlyList<UidHeroe> heroesPropios);

    /// <summary>Cambio la ficha de alguien (alta, baja, estado). En el hilo del bucle.</summary>
    event Action<FichaPresencia>? AlCambiar;
}

/// <summary>Avisos de la sesion a quien compone el demonio. En el hilo del bucle.</summary>
public interface IObservadorDeSesion
{
    /// <summary>Cambio el estado de la sesion (incluye ganar o perder el papel de Guardian y cambiar de termino).</summary>
    void AlCambiarEstado(EstadoSesion anterior, EstadoSesion nuevo, Termino termino, IdJugador guardian);

    /// <summary>En el Guardian: se admitio a <paramref name="jugador"/>. En un seguidor: me admitieron a mi
    /// (<paramref name="jugador"/> == Yo).</summary>
    void AlAdmitir(IdJugador jugador);

    /// <summary>Un jugador admitido ha caido (en el Guardian: su enlace; en un seguidor: lo dijo PEER_LOST o
    /// cayo el propio Guardian).</summary>
    void AlPerder(IdJugador jugador, MotivoCaida motivo);

    /// <summary>Un Guardian nos rechazo. Si fue por paridad, <paramref name="veredicto"/> trae el porque.</summary>
    void AlSerRechazado(MsjRechazo rechazo, MsjVeredictoParidad? veredicto);
}

/// <summary>
/// La sesion del demonio: saludo, presencia, eleccion de Guardian y mensajeria por jugador. Maquinas de
/// estados y algoritmo: docs\DISENO-DEMONIO.md, secciones 5 y 6. Todo en el hilo del bucle.
/// </summary>
public interface ISesion : IMensajeria
{
    EstadoSesion Estado { get; }
    IdCoven Coven { get; }
    IPresencia Presencia { get; }

    /// <summary>Miembros conocidos y donde escuchan (lo ultimo que dijo un Guardian; se guarda en disco).</summary>
    IReadOnlyList<EntradaDirectorio> Directorio { get; }

    /// <summary>El ultimo veredicto de paridad recibido (como aspirante), o null.</summary>
    MsjVeredictoParidad? UltimoVeredicto { get; }

    void Observar(IObservadorDeSesion observador);

    /// <summary>Arranca segun la configuracion: crear partida (ser Guardian) o unirse a las semillas.</summary>
    void Iniciar();

    /// <summary>Tras <c>Rechazada</c>: vuelve a intentarlo (el usuario ha arreglado sus mods).</summary>
    void Reintentar();

    /// <summary>Solo como Guardian o seguidor admitido: vuelve a pasar la puerta de paridad con el manifiesto
    /// actual (antes de embarcar o de instalar un blob). El resultado llega por <paramref name="alResolver"/>.</summary>
    void RevalidarParidad(Action<MsjVeredictoParidad> alResolver);

    /// <summary>Manda ADIOS, cierra las conexiones y deja la sesion en <c>Detenida</c>.</summary>
    void Detener(MotivoAdios motivo);
}

// ---------------------------------------------------------------------------------------------------------
// DIARIO DURABLE (lo implementa DDCoop.Sesion; doble: Dobles.DiarioEnMemoria)
// ---------------------------------------------------------------------------------------------------------

/// <summary>
/// Tipo de una entrada del diario: u16 = (maquina &lt;&lt; 8) | numero. El byte alto dice que maquina de estados
/// la aplica (ver <see cref="MaquinasDelDiario"/>); el bajo lo define esa maquina, en privado.
/// </summary>
public readonly record struct TipoEntradaDiario(ushort Valor)
{
    public TipoEntradaDiario(byte maquina, byte numero) : this((ushort)((maquina << 8) | numero))
    {
    }

    public byte Maquina => (byte)(Valor >> 8);
    public byte Numero => (byte)Valor;
    public override string ToString() => $"0x{Valor:X4}";
}

/// <summary>Reparto del byte alto de <see cref="TipoEntradaDiario"/>. No se reutilizan.</summary>
public static class MaquinasDelDiario
{
    /// <summary>Miembros, directorio, termino (DDCoop.Sesion).</summary>
    public const byte Sesion = 0x00;

    /// <summary>Libro de reservas, leases de pueblo y depositos (DDCoop.Reservas).</summary>
    public const byte Reservas = 0x01;

    /// <summary>Orden total del pueblo (Fase 8).</summary>
    public const byte Pueblo = 0x02;

    /// <summary>Registro de expediciones (Fase 4).</summary>
    public const byte Expediciones = 0x03;

    /// <summary>[D1] La partida compartida: que blob de perfil completo es el vigente (DDCoop.Demonio).</summary>
    public const byte Partida = 0x04;
}

/// <summary>Una entrada del diario. Los indices empiezan en 1 y no tienen huecos.</summary>
public readonly record struct EntradaDiario(ulong Indice, Termino Termino, TipoEntradaDiario Tipo, long MarcaUtcMs,
    ReadOnlyMemory<byte> Datos);

/// <summary>
/// Una maquina de estados replicada por el diario (el libro de reservas, la lista de miembros...). REGLAS:
///  - <c>Aplicar</c> es DETERMINISTA y sin efectos fuera de la maquina: nada de reloj, azar, red ni disco. Todo
///    lo que dependa del momento (expirar una reserva) lo decide el Guardian y lo anota como una entrada mas;
///  - <c>Aplicar</c> no puede fallar con una entrada que la propia maquina propuso (se valida ANTES de proponer);
///  - el estado tras restaurar una instantanea y aplicar las entradas siguientes es identico en todos los demonios.
/// </summary>
public interface IMaquinaDeEstados
{
    /// <summary>Su byte de <see cref="MaquinasDelDiario"/>: recibe las entradas cuyo tipo empieza por el.</summary>
    byte IdMaquina { get; }

    void Aplicar(in EntradaDiario entrada);

    /// <summary>Estado completo, en un formato propio y versionado.</summary>
    byte[] TomarInstantanea();

    /// <summary>Sustituye el estado por el de la instantanea. Vacio = estado inicial.</summary>
    void RestaurarInstantanea(ReadOnlySpan<byte> datos);
}

public sealed record ResultadoRecuperacion(ulong IndiceInstantanea, ulong UltimoIndice, Termino UltimoTermino,
    int EntradasReaplicadas, bool ColaTruncada, string Detalle);

/// <summary>
/// El diario durable (WAL) del demonio. En el Guardian es la fuente de verdad: una orden queda hecha cuando
/// <c>Proponer</c> vuelve. En los seguidores es una replica que se va rellenando sola. Formato en disco,
/// recuperacion y replicacion: docs\DISENO-DEMONIO.md, seccion 4.
/// </summary>
public interface IDiario
{
    /// <summary>Indice de la ultima entrada (0 = vacio).</summary>
    ulong UltimoIndice { get; }

    Termino TerminoUltimaEntrada { get; }

    /// <summary>True solo en el Guardian.</summary>
    bool PuedeProponer { get; }

    /// <summary>Da de alta una maquina. Antes de <c>Recuperar</c>.</summary>
    void Registrar(IMaquinaDeEstados maquina);

    /// <summary>Lee el disco: restaura la ultima instantanea valida y reaplica las entradas posteriores en las
    /// maquinas registradas. Una cola a medio escribir se aparta (no se borra) y se anota.</summary>
    ResultadoRecuperacion Recuperar();

    /// <summary>
    /// SOLO EL GUARDIAN. Anota la entrada (en disco antes de volver), la APLICA a su maquina y la manda a los
    /// seguidores. Cuando vuelve, el estado ya refleja la entrada. Devuelve su indice.
    /// Lanza <see cref="InvalidOperationException"/> si este demonio no es el Guardian.
    /// </summary>
    ulong Proponer(TipoEntradaDiario tipo, ReadOnlySpan<byte> datos);

    /// <summary>Entradas desde <paramref name="desdeIndice"/> (incluido), como mucho <paramref name="maximo"/>.
    /// Vacio si ese indice ya se compacto: entonces hay que mandar una instantanea.</summary>
    IReadOnlyList<EntradaDiario> Leer(ulong desdeIndice, int maximo);

    /// <summary>Termino de la entrada <paramref name="indice"/>, o null si no esta (ya compactada, o posterior a
    /// la ultima). Con el, el Guardian sabe si el diario de un seguidor es un prefijo del suyo.</summary>
    Termino? TerminoDe(ulong indice);

    /// <summary>Guarda una instantanea de todas las maquinas en el indice actual y archiva lo anterior.</summary>
    void Compactar();
}

/// <summary>
/// Lo que la sesion necesita del diario para REPLICARLO (el protocolo DIARIO_* del grupo 0x0). Lo cumplen el
/// diario durable de DDCoop.Sesion y el doble <c>Dobles.DiarioEnMemoria</c>.
/// </summary>
public interface IDiarioReplicado : IDiario
{
    /// <summary>En el Guardian, tras anotar y aplicar cada entrada propuesta: la sesion la manda a los seguidores.</summary>
    event Action<EntradaDiario>? AlAnotar;

    /// <summary>La sesion dice si este demonio es el Guardian y con que termino se anotan las entradas nuevas.</summary>
    void FijarPapel(bool puedeProponer, Termino termino);

    /// <summary>En un seguidor: anota y aplica una entrada que viene del Guardian. False (sin tocar nada) si no
    /// es exactamente la siguiente: el que llama pide el tramo que falta (DIARIO_PIDE).</summary>
    bool AplicarReplica(EntradaDiario entrada);

    /// <summary>Estado completo de todas las maquinas en <c>UltimoIndice</c> (formato de
    /// <see cref="InstantaneaDeMaquinas"/>), para mandarlo en DIARIO_INSTANTANEA.</summary>
    byte[] EmpaquetarInstantanea();

    /// <summary>En un seguidor cuyo diario no sirve (diverge o esta demasiado atras): ARCHIVA el diario actual
    /// (no lo borra), restaura las maquinas desde la instantanea y sigue a partir de <paramref name="indice"/>.</summary>
    void AdoptarInstantanea(ulong indice, Termino termino, ReadOnlySpan<byte> datos);
}

/// <summary>
/// Formato comun de una instantanea de varias maquinas de estado (en disco y en DIARIO_INSTANTANEA):
/// <c>u8 version (=1) · u16 n · n x { u8 idMaquina · bloque }</c>, ordenado por idMaquina.
/// </summary>
public static class InstantaneaDeMaquinas
{
    public const byte Version = 1;

    public static byte[] Empaquetar(IEnumerable<KeyValuePair<byte, byte[]>> secciones)
    {
        var ordenadas = secciones.OrderBy(s => s.Key).ToArray();
        var e = new EscritorBinario();
        e.U8(Version);
        e.Cuenta(ordenadas.Length);
        foreach (var (id, datos) in ordenadas)
        {
            e.U8(id);
            e.Bloque(datos);
        }

        return e.ABytes();
    }

    /// <summary>Lanza <see cref="ProtocoloException"/> si el formato no es valido.</summary>
    public static IReadOnlyDictionary<byte, byte[]> Desempaquetar(ReadOnlySpan<byte> datos)
    {
        var l = new LectorBinario(datos.ToArray());
        var version = l.U8();
        if (version != Version)
            throw new ProtocoloException(CodigoErrorProtocolo.VersionInvalida, $"Instantanea de version {version}; se conoce la {Version}.");
        var n = l.Cuenta(5);
        var r = new Dictionary<byte, byte[]>(n);
        for (var i = 0; i < n; i++)
        {
            var id = l.U8();
            var bloque = l.Bloque();
            if (!r.TryAdd(id, bloque))
                throw new ProtocoloException(CodigoErrorProtocolo.ValorFueraDeRango, $"Maquina 0x{id:X2} repetida en la instantanea.");
        }

        l.ExigirFin();
        return r;
    }
}
