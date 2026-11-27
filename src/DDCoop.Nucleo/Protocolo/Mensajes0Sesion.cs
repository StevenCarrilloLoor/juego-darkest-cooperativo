namespace DDCoop.Nucleo.Protocolo;

// GRUPO 0x0 — Sesion y paridad (antes de nada mas). Catalogo de ARQUITECTURA 3.6 + extensiones [EXT].
// El orden de los campos en Escribir/Leer ES el formato del cable. Para anadir un campo: al final, subiendo
// Version en el Descriptor y leyendolo solo si `version >= N` (ver IMensaje<TSelf>).

/// <summary>
/// HELLO. Lo primero que se dice por una conexion, en los dos sentidos: el que llama lo manda al abrir y el
/// Guardian contesta con el suyo. Quien no es Guardian contesta WARDEN_ANNOUNCE (si sabe quien lo es) + REJECT.
/// </summary>
/// <param name="Proto"><c>ConstantesProtocolo.Proto</c>. Distinto = REJECT(ProtoIncompatible).</param>
/// <param name="VersionMod">Version del cooperativo, para ensenarla.</param>
/// <param name="Jugador">Id que el que llama dice tener; <c>Ninguno</c> = "soy nuevo, asigname uno".</param>
/// <param name="ExeSha256">SHA-256 del ejecutable del juego; vacia si el demonio va sin juego.</param>
/// <param name="BuildId">Compilacion del juego tal como la reporta la paridad; vacia si no se sabe.</param>
/// <param name="Coven">[EXT] Partida a la que se quiere entrar; <c>Ninguno</c> = la que tenga el Guardian.</param>
/// <param name="HostEscucha">[EXT] Donde escucha MI demonio (para el directorio y para llamarme si cae el Guardian).</param>
/// <param name="UltimoTermino">[EXT] Mayor termino que he visto.</param>
/// <param name="UltimoIndiceDiario">[EXT] Ultima entrada de mi diario durable (0 = vacio).</param>
/// <param name="TerminoUltimaEntrada">[EXT] Termino de esa entrada: junto con el indice permite al Guardian saber
/// si mi diario es un prefijo del suyo o diverge.</param>
/// <param name="Nonce">[EXT] Numero al azar por intento de conexion; distingue una reconexion de un duplicado.</param>
public sealed record MsjHola(uint Proto, string VersionMod, IdJugador Jugador, string Nombre, Huella256 ExeSha256,
    string BuildId, IdCoven Coven, string HostEscucha, ushort PuertoEscucha, Termino UltimoTermino,
    ulong UltimoIndiceDiario, Termino TerminoUltimaEntrada, ulong Nonce) : IMensaje<MsjHola>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.Hola, 1, Canal.Control, "HELLO");

    public void Escribir(EscritorBinario e)
    {
        e.U32(Proto);
        e.Cadena(VersionMod);
        e.Jugador(Jugador);
        e.Cadena(Nombre);
        e.Huella(ExeSha256);
        e.Cadena(BuildId);
        e.Coven(Coven);
        e.Cadena(HostEscucha);
        e.U16(PuertoEscucha);
        e.Term(UltimoTermino);
        e.U64(UltimoIndiceDiario);
        e.Term(TerminoUltimaEntrada);
        e.U64(Nonce);
    }

    public static MsjHola Leer(LectorBinario l, ushort version) =>
        new(l.U32(), l.Cadena(), l.Jugador(), l.Cadena(), l.Huella(), l.Cadena(), l.Coven(), l.Cadena(), l.U16(),
            l.Term(), l.U64(), l.Term(), l.U64());
}

/// <summary>
/// PARITY_MANIFEST. Todo lo que entra en la huella de contenido de una maquina (ARQUITECTURA 3.10), completo
/// en si mismo: con esto y nada mas se calcula el veredicto. Lo manda el aspirante tras el HELLO, y cualquier
/// miembro otra vez antes de embarcar o de instalar un blob (la puerta de paridad se pasa tres veces).
/// </summary>
/// <param name="Variante">Carpeta del ejecutable: <c>_windows</c> o <c>_windowsnosteam</c>.</param>
/// <param name="DlcEnPartida">DLC que la PARTIDA declara, en forma canonica y ordenados. [FICHERO] en el build
/// actual es la lista <c>dlc/&lt;n&gt;/{name, source}</c> de <c>persist.game.json</c>; en el de agosto eran
/// banderas <c>has_dlc_*</c>. El formato canonico lo fija DDCoop.Paridad.</param>
/// <param name="CarpetasDlc">Carpetas presentes en <c>dlc\</c> del juego, ordenadas.</param>
/// <param name="DlcPresentados">Contenido de <c>presented_dlc</c>, ordenado (instalado != presentado).</param>
/// <param name="Mods">Todos los mods de la lista persistente, EN ORDEN, mas los activos que no esten en ella y,
/// [D1] detras, los INSTALADOS en la maquina que no estan en ninguna lista (<c>Orden</c> y <c>OrdenActivo</c> -1,
/// inactivos): asi una maquina que aun no tiene la partida declara lo que tiene instalado.</param>
/// <param name="HuellaListaAplicada">SHA-256 de la lista aplicada, en orden.</param>
/// <param name="HuellaListaPersistente">SHA-256 de la lista persistente, en orden.</param>
/// <param name="HuellaOverlayEfectivo">SHA-256 del conjunto RESUELTO: por cada ruta relativa, el fichero que
/// gana con ese orden. Es la que contesta "simularan igual estas dos maquinas?".</param>
/// <param name="InformeNoAscii">Carpetas de mod con nombre no ASCII, que el juego ignora en silencio.</param>
/// <param name="HuellaTotal">SHA-256 de la serializacion canonica de todo lo anterior. El receptor la RECALCULA;
/// si no cuadra con lo declarado, el manifiesto se rechaza.</param>
public sealed record MsjManifiestoParidad(Huella256 ExeSha256, string BuildId, string Variante,
    IReadOnlyList<string> DlcEnPartida, IReadOnlyList<string> CarpetasDlc, IReadOnlyList<string> DlcPresentados,
    IReadOnlyList<ModDeclarado> Mods, Huella256 HuellaListaAplicada, Huella256 HuellaListaPersistente,
    Huella256 HuellaOverlayEfectivo, IReadOnlyList<VersionPersist> VersionesPersist,
    IReadOnlyList<string> InformeNoAscii, Huella256 HuellaTotal) : IMensaje<MsjManifiestoParidad>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.ManifiestoParidad, 1, Canal.Control, "PARITY_MANIFEST");

    public void Escribir(EscritorBinario e)
    {
        e.Huella(ExeSha256);
        e.Cadena(BuildId);
        e.Cadena(Variante);
        e.ListaCadenas(DlcEnPartida);
        e.ListaCadenas(CarpetasDlc);
        e.ListaCadenas(DlcPresentados);
        e.Lista(Mods, static (w, m) => m.Escribir(w));
        e.Huella(HuellaListaAplicada);
        e.Huella(HuellaListaPersistente);
        e.Huella(HuellaOverlayEfectivo);
        e.Lista(VersionesPersist, static (w, v) => v.Escribir(w));
        e.ListaCadenas(InformeNoAscii);
        e.Huella(HuellaTotal);
    }

    public static MsjManifiestoParidad Leer(LectorBinario l, ushort version) =>
        new(l.Huella(), l.Cadena(), l.Cadena(), l.ListaCadenas(), l.ListaCadenas(), l.ListaCadenas(),
            l.Lista(ModDeclarado.Leer, ModDeclarado.TamMinimo), l.Huella(), l.Huella(), l.Huella(),
            l.Lista(VersionPersist.Leer, VersionPersist.TamMinimo), l.ListaCadenas(), l.Huella());
}

/// <summary>
/// PARITY_VERDICT. Respuesta del Guardian a un PARITY_MANIFEST. <c>Ok</c> = no hay ninguna diferencia que
/// bloquee. Las diferencias vienen ya redactadas y con su remedio; las mas importantes primero.
/// </summary>
/// <param name="HuellaEsperada">Huella total del Guardian.</param>
/// <param name="HuellaObtenida">Huella total (recalculada) del aspirante.</param>
/// <param name="DiferenciasOmitidas">[EXT] Cuantas diferencias mas habia y no se mandan (se corta la lista para
/// que el veredicto quepa en una trama).</param>
public sealed record MsjVeredictoParidad(bool Ok, Huella256 HuellaEsperada, Huella256 HuellaObtenida,
    IReadOnlyList<DiferenciaParidad> Diferencias, uint DiferenciasOmitidas) : IMensaje<MsjVeredictoParidad>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.VeredictoParidad, 1, Canal.Control, "PARITY_VERDICT");

    public void Escribir(EscritorBinario e)
    {
        e.Bool(Ok);
        e.Huella(HuellaEsperada);
        e.Huella(HuellaObtenida);
        e.Lista(Diferencias, static (w, d) => d.Escribir(w));
        e.U32(DiferenciasOmitidas);
    }

    public static MsjVeredictoParidad Leer(LectorBinario l, ushort version) =>
        new(l.Bool(), l.Huella(), l.Huella(), l.Lista(DiferenciaParidad.Leer, DiferenciaParidad.TamMinimo), l.U32());
}

/// <summary>
/// WELCOME. El aspirante queda ADMITIDO. A partir de aqui puede mandar y recibir cualquier mensaje.
/// </summary>
/// <param name="Jugador">Id definitivo del aspirante (el que pidio, o uno nuevo). Lo guarda para siempre.</param>
/// <param name="IndiceDiario">[EXT] Ultima entrada del diario del Guardian: el seguidor sabe cuanto le falta.</param>
/// <param name="IntervaloLatidoMs">[EXT] Cada cuanto late el enlace (lo dicta el Guardian para que todos midan igual).</param>
/// <param name="TiempoSinLatidoMs">[EXT] Silencio a partir del cual se da el enlace por muerto.</param>
public sealed record MsjBienvenida(IdJugador Jugador, IdCoven Coven, string NombreCoven, IdJugador Guardian,
    Termino Termino, ulong IndiceDiario, uint IntervaloLatidoMs, uint TiempoSinLatidoMs) : IMensaje<MsjBienvenida>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.Bienvenida, 1, Canal.Control, "WELCOME");

    public void Escribir(EscritorBinario e)
    {
        e.Jugador(Jugador);
        e.Coven(Coven);
        e.Cadena(NombreCoven);
        e.Jugador(Guardian);
        e.Term(Termino);
        e.U64(IndiceDiario);
        e.U32(IntervaloLatidoMs);
        e.U32(TiempoSinLatidoMs);
    }

    public static MsjBienvenida Leer(LectorBinario l, ushort version) =>
        new(l.Jugador(), l.Coven(), l.Cadena(), l.Jugador(), l.Term(), l.U64(), l.U32(), l.U32());
}

/// <summary>REJECT. No se admite al aspirante; tras mandarlo, el que rechaza cierra la conexion.</summary>
public sealed record MsjRechazo(MotivoRechazo Motivo, string Detalle) : IMensaje<MsjRechazo>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.Rechazo, 1, Canal.Control, "REJECT");

    public void Escribir(EscritorBinario e)
    {
        e.U8((byte)Motivo);
        e.Cadena(Detalle);
    }

    public static MsjRechazo Leer(LectorBinario l, ushort version) => new((MotivoRechazo)l.U8(), l.Cadena());
}

/// <summary>
/// HEARTBEAT, 1 Hz. Lo genera y lo consume el TRANSPORTE (no llega a los componentes): sirve para dar un enlace
/// por muerto y para medir el retardo.
/// </summary>
/// <param name="TMs">Reloj monotono del emisor, en ms.</param>
/// <param name="EcoTMs">[EXT] El ultimo <c>TMs</c> que el emisor recibio del otro MAS los ms que lo ha retenido
/// antes de contestar (0 si aun no recibio ninguno). El que lo recibe mide el retardo de ida y vuelta como
/// <c>su reloj - EcoTMs</c>, sin que cuente la espera hasta el siguiente latido.</param>
public sealed record MsjLatido(ulong TMs, ulong EcoTMs) : IMensaje<MsjLatido>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.Latido, 1, Canal.Control, "HEARTBEAT");

    public void Escribir(EscritorBinario e)
    {
        e.U64(TMs);
        e.U64(EcoTMs);
    }

    public static MsjLatido Leer(LectorBinario l, ushort version) => new(l.U64(), l.U64());
}

/// <summary>
/// WARDEN_ANNOUNCE. "El Guardian es este, en este termino". Lo manda: (a) el recien elegido a quienes le
/// votaron; (b) cualquiera que reciba un HELLO o un voto sin ser el Guardian, para redirigir. Un anuncio con
/// termino MENOR que el conocido se ignora.
/// </summary>
/// <param name="Host">[EXT] Donde escucha ese Guardian; vacio si no se sabe.</param>
public sealed record MsjAnuncioGuardian(IdJugador Guardian, Termino Termino, ulong UltimoSeqPueblo,
    ulong UltimoIndiceDiario, string Host, ushort Puerto) : IMensaje<MsjAnuncioGuardian>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.AnuncioGuardian, 1, Canal.Control, "WARDEN_ANNOUNCE");

    public void Escribir(EscritorBinario e)
    {
        e.Jugador(Guardian);
        e.Term(Termino);
        e.U64(UltimoSeqPueblo);
        e.U64(UltimoIndiceDiario);
        e.Cadena(Host);
        e.U16(Puerto);
    }

    public static MsjAnuncioGuardian Leer(LectorBinario l, ushort version) =>
        new(l.Jugador(), l.Term(), l.U64(), l.U64(), l.Cadena(), l.U16());
}

/// <summary>
/// WARDEN_ELECT. "He perdido al Guardian; por id te toca a ti". Lo manda cada superviviente al de id mas bajo
/// que cree vivo, por una conexion nueva. El candidato contesta WARDEN_ANNOUNCE (el suyo si acepta, o el del
/// Guardian que el todavia ve vivo).
/// </summary>
/// <param name="Termino">Termino que propone el votante (el mayor que ha visto + 1).</param>
/// <param name="Votante">[EXT] Quien vota.</param>
/// <param name="UltimoIndiceDiario">[EXT] Hasta donde llega el diario del votante: el candidato se pone al dia
/// con quien mas tenga antes de anunciarse.</param>
public sealed record MsjVotoGuardian(IdJugador Candidato, Termino Termino, ulong UltimoSeqPueblo, IdJugador Votante,
    ulong UltimoIndiceDiario, Termino TerminoUltimaEntrada) : IMensaje<MsjVotoGuardian>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.VotoGuardian, 1, Canal.Control, "WARDEN_ELECT");

    public void Escribir(EscritorBinario e)
    {
        e.Jugador(Candidato);
        e.Term(Termino);
        e.U64(UltimoSeqPueblo);
        e.Jugador(Votante);
        e.U64(UltimoIndiceDiario);
        e.Term(TerminoUltimaEntrada);
    }

    public static MsjVotoGuardian Leer(LectorBinario l, ushort version) =>
        new(l.Jugador(), l.Term(), l.U64(), l.Jugador(), l.U64(), l.Term());
}

/// <summary>[EXT] DIRECTORIO. El Guardian lo difunde cada vez que cambia quien esta: cada demonio lo guarda en
/// disco y es lo que le permite encontrar a los demas cuando el Guardian cae.</summary>
public sealed record MsjDirectorio(Termino Termino, IReadOnlyList<EntradaDirectorio> Miembros) : IMensaje<MsjDirectorio>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.Directorio, 1, Canal.Control, "DIRECTORY");

    public void Escribir(EscritorBinario e)
    {
        e.Term(Termino);
        e.Lista(Miembros, static (w, m) => m.Escribir(w));
    }

    public static MsjDirectorio Leer(LectorBinario l, ushort version) =>
        new(l.Term(), l.Lista(EntradaDirectorio.Leer, EntradaDirectorio.TamMinimo));
}

/// <summary>[EXT] ADIOS. Salida voluntaria: evita esperar al plazo del latido para dar al par por ido.</summary>
public sealed record MsjAdios(MotivoAdios Motivo, string Detalle) : IMensaje<MsjAdios>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.Adios, 1, Canal.Control, "BYE");

    public void Escribir(EscritorBinario e)
    {
        e.U8((byte)Motivo);
        e.Cadena(Detalle);
    }

    public static MsjAdios Leer(LectorBinario l, ushort version) => new((MotivoAdios)l.U8(), l.Cadena());
}

/// <summary>
/// [EXT] DIARIO_REPLICA. Una entrada del diario durable. La manda el Guardian a todos en cuanto la anota (en
/// orden y sin huecos), y cualquier demonio en respuesta a un DIARIO_PIDE.
/// </summary>
/// <param name="Termino">Termino en el que se anoto la entrada.</param>
/// <param name="Tipo">Tipo de entrada (<c>TipoEntradaDiario</c>): el byte alto dice que maquina de estados la aplica.</param>
public sealed record MsjDiarioReplica(ulong Indice, Termino Termino, ushort Tipo, long MarcaUtcMs, byte[] Datos)
    : IMensaje<MsjDiarioReplica>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.DiarioReplica, 1, Canal.Control, "JOURNAL_APPEND");

    public void Escribir(EscritorBinario e)
    {
        e.U64(Indice);
        e.Term(Termino);
        e.U16(Tipo);
        e.I64(MarcaUtcMs);
        e.Bloque(Datos);
    }

    public static MsjDiarioReplica Leer(LectorBinario l, ushort version) =>
        new(l.U64(), l.Term(), l.U16(), l.I64(), l.Bloque());
}

/// <summary>[EXT] DIARIO_ACUSE. "Tengo el diario en disco hasta este indice".</summary>
public sealed record MsjDiarioAcuse(ulong Indice) : IMensaje<MsjDiarioAcuse>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.DiarioAcuse, 1, Canal.Control, "JOURNAL_ACK");
    public void Escribir(EscritorBinario e) => e.U64(Indice);
    public static MsjDiarioAcuse Leer(LectorBinario l, ushort version) => new(l.U64());
}

/// <summary>[EXT] DIARIO_PIDE. "Mandame las entradas desde este indice (incluido)".</summary>
public sealed record MsjDiarioPide(ulong DesdeIndice, uint MaxEntradas) : IMensaje<MsjDiarioPide>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.DiarioPide, 1, Canal.Control, "JOURNAL_FETCH");

    public void Escribir(EscritorBinario e)
    {
        e.U64(DesdeIndice);
        e.U32(MaxEntradas);
    }

    public static MsjDiarioPide Leer(LectorBinario l, ushort version) => new(l.U64(), l.U32());
}

/// <summary>
/// [EXT] DIARIO_INSTANTANEA. Estado completo de las maquinas de estado en un indice. El Guardian lo manda a un
/// seguidor cuyo diario diverge del suyo o esta mas atras de lo que el conserva: el seguidor ARCHIVA su diario
/// y adopta este estado ("no reconciliar, imponer"). Va en linea: debe caber en una trama.
/// </summary>
public sealed record MsjDiarioInstantanea(ulong Indice, Termino Termino, byte[] Datos) : IMensaje<MsjDiarioInstantanea>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.DiarioInstantanea, 1, Canal.Control, "JOURNAL_SNAPSHOT");

    public void Escribir(EscritorBinario e)
    {
        e.U64(Indice);
        e.Term(Termino);
        e.Bloque(Datos);
    }

    public static MsjDiarioInstantanea Leer(LectorBinario l, ushort version) => new(l.U64(), l.Term(), l.Bloque());
}
