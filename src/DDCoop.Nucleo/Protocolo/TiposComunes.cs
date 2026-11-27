namespace DDCoop.Nucleo.Protocolo;

// Enumerados y piezas que comparten varios mensajes. REGLAS:
//  - Los valores de los enumerados son parte del cable: NO se renumeran; se anaden al final.
//  - Un valor desconocido no rompe la lectura (un par mas nuevo puede mandar uno que no conocemos): quien lo
//    usa decide que hacer con el.
//  - Los identificadores de CONTENIDO del juego (clase, habilidad, baratija, mision, divisa...) van SIEMPRE como
//    cadena y nunca como indice: los indices dependen del orden de los mods (ARQUITECTURA 3.6).
//  - Lo que el demonio no entiende del juego viaja OPACO (bloques de bytes): cero datos inventados.

/// <summary>Donde esta un jugador (PRESENCE). Es lo que pinta el indicador "EN MAZMORRA".</summary>
public enum EstadoJugador : byte
{
    Desconocido = 0,

    /// <summary>Demonio sin juego conectado (el Guardian puede correr asi, en una quinta maquina).</summary>
    SinJuego = 1,
    Menu = 2,
    Pueblo = 3,
    Repartiendo = 4,
    Embarcando = 5,
    EnMazmorra = 6,
    Caido = 7,

    /// <summary>[E2] Recibiendo la partida del anfitrion: su juego ha salido al menu y esta cargando (tarda de 23
    /// a 83 s). NO esta caido: el anfitrion le espera con su entrada retenida.</summary>
    Cargando = 8,
}

/// <summary>Estado de un heroe en el libro de reservas (ARQUITECTURA 3.2).</summary>
public enum EstadoHeroe : byte
{
    Libre = 0,
    Reservado = 1,
    EnExpedicion = 2,
    Liquidando = 3,
    Muerto = 4,
}

/// <summary>Por que el Guardian (o quien conteste) no admite a un aspirante (REJECT).</summary>
public enum MotivoRechazo : byte
{
    Desconocido = 0,

    /// <summary><c>proto</c> distinto: hay que actualizar el cooperativo en una de las dos maquinas.</summary>
    ProtoIncompatible = 1,

    /// <summary>El contenido no coincide: el porque va en el PARITY_VERDICT que se mando justo antes.</summary>
    Paridad = 2,

    /// <summary>Has llamado a un demonio que no es el Guardian. Antes de este REJECT llega un WARDEN_ANNOUNCE
    /// con quien lo es y donde escucha, si se sabe.</summary>
    NoSoyGuardian = 3,
    CovenDistinto = 4,
    Lleno = 5,

    /// <summary>Ese id de jugador ya esta conectado y vivo.</summary>
    IdEnUso = 6,

    /// <summary>Llego un mensaje que no tocaba en ese paso del saludo.</summary>
    Protocolo = 7,
    TiempoAgotado = 8,
    Expulsado = 9,

    /// <summary>El demonio se esta apagando.</summary>
    Cerrando = 10,

    /// <summary>Vienes con un termino mayor que el mio: el Guardian depuesto soy yo (dejo de serlo).</summary>
    TerminoAntiguo = 11,
}

public enum MotivoAdios : byte
{
    Voluntario = 0,
    Apagado = 1,
    CambioDeGuardian = 2,

    /// <summary>El jugador entro en el Butcher's Circus: el mod se desactiva solo (ARQUITECTURA 6.2).</summary>
    Circo = 3,
    Error = 4,
}

/// <summary>Que parte de la huella de contenido difiere (PARITY_VERDICT).</summary>
public enum ClaseDiferencia : ushort
{
    Desconocida = 0,
    Ejecutable = 1,
    Compilacion = 2,
    Variante = 3,
    DlcEnPartida = 4,
    DlcCarpeta = 5,
    DlcPresentado = 6,

    /// <summary>Un mod que el Guardian tiene activo y aqui no esta (o no esta activo).</summary>
    ModFalta = 7,

    /// <summary>Un mod activo aqui que el Guardian no tiene activo.</summary>
    ModSobra = 8,

    /// <summary>Mismo mod, distinta posicion en la lista: gana otro fichero los conflictos.</summary>
    ModOrden = 9,

    /// <summary>Mismo mod y posicion, distinto contenido (otra version, ficheros tocados).</summary>
    ModContenido = 10,
    ListaAplicada = 11,
    ListaPersistente = 12,

    /// <summary>El conjunto RESUELTO (que fichero gana cada ruta) difiere: es la que decide de verdad.</summary>
    OverlayEfectivo = 13,
    VersionPersist = 14,
    NombreNoAscii = 15,
    VersionCooperativo = 16,
}

public enum GravedadDiferencia : byte
{
    /// <summary>Se ensena pero no impide entrar.</summary>
    Aviso = 0,

    /// <summary>Impide entrar: el veredicto sale con <c>Ok = false</c>.</summary>
    Bloquea = 1,
}

/// <summary>Que puede hacer el jugador (o el gestor de mods por el) para arreglar una diferencia.</summary>
public enum RemedioParidad : ushort
{
    Ninguno = 0,
    CopiarOrdenDelGuardian = 1,
    ActivarMod = 2,
    DesactivarSobrante = 3,
    InstalarMod = 4,

    /// <summary>Copiar el mod de Workshop a <c>mods\</c> para que Steam no lo actualice solo.</summary>
    LocalizarMod = 5,
    ActualizarJuego = 6,
    IgualarDlc = 7,
    RenombrarCarpeta = 8,
    ActualizarCooperativo = 9,
    IgualarContenidoDeMod = 10,
}

public enum TipoConflicto : byte
{
    Desconocido = 0,
    HeroeReservado = 1,
    HeroeEnExpedicion = 2,
    HeroeLiquidando = 3,
    HeroeMuerto = 4,
    HeroeDesconocido = 5,

    /// <summary>Alguien lo tiene cogido en el pueblo (lease <c>hero:&lt;uid&gt;</c>).</summary>
    HeroeConLeaseDePueblo = 6,
    BaratijaInsuficiente = 7,

    /// <summary>La sesion acabaria con mas de 4 heroes (I3).</summary>
    GrupoExcedido = 8,
    SesionInvalida = 9,
    HeroeRepetido = 10,
}

public enum MotivoLiberacion : byte
{
    Voluntaria = 0,
    Expirada = 1,
    ParCaido = 2,
    Cancelada = 3,
    Liquidada = 4,
    PorElGuardian = 5,
}

public enum MotivoDenegacionLease : byte
{
    Desconocido = 0,
    Retenido = 1,
    HeroeReservado = 2,
    ObjetoInvalido = 3,

    /// <summary>Hay una accion global en curso (avance de semana, compra de mejora).</summary>
    Barrera = 4,
}

/// <summary>TOWN_REJECT.</summary>
public enum MotivoRechazoPueblo : byte
{
    Desconocido = 0,
    SinLease = 1,
    Fondos = 2,
    Obsoleto = 3,
    Invariante = 4,
}

public enum PoliticaExpedicion : byte
{
    Manual = 0,
    RepartoEquitativo = 1,
    AnfitrionControlaTodo = 2,
}

public enum EstadoExpedicion : byte
{
    Formando = 0,
    Repartiendo = 1,
    Embarcando = 2,
    EnCurso = 3,
    Liquidando = 4,
    Terminada = 5,
}

/// <summary>Clases de accion de incursion (ARQUITECTURA 3.6, linea "tipo ∈ ...").</summary>
public enum TipoAccion : byte
{
    Desconocida = 0,
    Habilidad = 1,
    Objeto = 2,
    Pasar = 3,
    Retirada = 4,
    Mover = 5,
    Puerta = 6,
    Curio = 7,
    Provision = 8,
    Botin = 9,
    Campamento = 10,
    Antorcha = 11,

    // [H4a] Ordenes de mazmorra FUERA de combate (se anaden al final; el numero es parte del cable).
    /// <summary>[H4a] IR_A_SALA: el lider manda al grupo a una sala (<c>Opcion</c> = id de la sala destino).</summary>
    IrASala = 12,

    /// <summary>[H4a] ANDAR_HASTA: avanzar por el pasillo hasta una baldosa (<c>Cantidad</c> = indice de baldosa).</summary>
    AndarHasta = 13,

    /// <summary>[H4a] TRAMPA: <c>Opcion</c> = <c>desarmar</c> o <c>pisar</c>.</summary>
    Trampa = 14,

    /// <summary>[H4a] OBSTACULO (escombros): <c>Opcion</c> = <c>pala</c> o <c>mano</c>.</summary>
    Obstaculo = 15,

    /// <summary>[H4a] HAMBRE: <c>Opcion</c> = <c>comer</c> o <c>ayunar</c>.</summary>
    Hambre = 16,

    /// <summary>[H4a] FIN de la mision (completada): volver al pueblo.</summary>
    FinDeMision = 17,
}

public enum BandoActor : byte
{
    /// <summary><c>Valor</c> es el uid del heroe (= su guid en el registro del juego = su id de plantel).</summary>
    Heroe = 0,

    /// <summary>[E3a] <c>Valor</c> es el <c>guid</c> del monstruo en el registro del juego (C-4; antes: «el indice de
    /// combate que decide el anfitrion»). Nunca un nombre: salen traducidos.</summary>
    Monstruo = 1,
}

public enum ResultadoIncursion : byte
{
    Desconocido = 0,
    Exito = 1,
    Retirada = 2,
    Aniquilacion = 3,
    Abortada = 4,
}

public enum TipoBlob : byte
{
    Desconocido = 0,

    /// <summary>Blob de incursion (ARQUITECTURA 3.4): mapa + incursion + heroes + baratijas + banderas.</summary>
    Incursion = 1,
    PuntoControlPueblo = 2,
    InstantaneaDiario = 3,
    Trazas = 4,

    /// <summary>[D1] La carpeta de partida ENTERA (<c>profile_N</c>), fichero a fichero y como bytes: es lo que se
    /// trasplanta al empezar la sesion y al reparar (ARQUITECTURA-v2 3.6). Formato: <c>IEmpaquetadorDePerfil</c>.</summary>
    PerfilCompleto = 5,
}

public enum ResultadoBlob : byte
{
    /// <summary>Recibido entero y con el SHA-256 correcto.</summary>
    Completo = 0,
    HashIncorrecto = 1,

    /// <summary>El que lo ofrecia ya no lo tiene.</summary>
    NoDisponible = 2,
    Cancelado = 3,
    TamanoIncorrecto = 4,
    ErrorDeDisco = 5,

    /// <summary>El receptor no lo quiere (tipo desconocido, demasiado grande, paridad en rojo).</summary>
    Rechazado = 6,
}

public enum MotivoCaida : byte
{
    Desconexion = 0,
    SinLatido = 1,
    Adios = 2,
    ErrorDeProtocolo = 3,
    Expulsado = 4,
}

public enum MotivoPausa : byte
{
    Desconocido = 0,
    Barrera = 1,
    ParCaido = 2,
    Desincronizacion = 3,
    Carga = 4,
    Manual = 5,
    CambioDeAnfitrion = 6,
}

// --- [E3a] Expedicion por decisiones (docs\DISENO-EXPEDICION.md) ---

/// <summary>[E3a] Donde se ha parado un juego: la frontera de un TRAMO. Lo dice <c>IJuego</c>.
/// [H4a] Los valores 4..11 son puntos de MAZMORRA FUERA de combate: donde decide el LIDER (navegacion y eventos) o,
/// en acampada, el dueno de cada heroe (<see cref="TurnoDeCampamento"/>). Un valor desconocido no rompe la lectura.</summary>
public enum ClaseDePunto : byte
{
    Desconocido = 0,

    /// <summary>Combate: le toca a un HEROE y el juego espera orden (ya ha guardado el turno).</summary>
    TurnoDeHeroe = 1,

    /// <summary>El combate ha terminado (victoria, derrota o retirada) y el juego vuelve a estar quieto.</summary>
    FinDeCombate = 2,

    /// <summary>Fuera de combate y en reposo (sala o pasillo aceptando entrada, sin nada en curso): el LIDER navega
    /// (IR_A_SALA, ANDAR_HASTA, CRUZAR_PUERTA, ANTORCHA, OBJETO_MAZMORRA, ACAMPAR, RETIRARSE, FIN).</summary>
    Reposo = 3,

    /// <summary>[H4a] El grupo se ha parado ante una CURIOSIDAD: el LIDER decide (a mano, con un objeto, o pasar).</summary>
    CuriosidadPendiente = 4,

    /// <summary>[H4a] El grupo se ha parado ante una TRAMPA: el LIDER decide (desarmar o pisar).</summary>
    TrampaPendiente = 5,

    /// <summary>[H4a] El grupo se ha parado ante un OBSTACULO (escombros): el LIDER decide (pala o a mano).</summary>
    ObstaculoPendiente = 6,

    /// <summary>[H4a] Pergamino de HAMBRE: el LIDER decide (comer o ayunar).</summary>
    HambrePendiente = 7,

    /// <summary>[H4a] Pergamino de BOTIN (tras una curiosidad o un combate): el LIDER decide (coger o dejar).</summary>
    BotinPendiente = 8,

    /// <summary>[H4a] En una ACAMPADA, le toca una habilidad de campamento a un HEROE (<c>Actor</c>): lo decide su
    /// DUENO (el reparto), no el lider. Varios duenos comparten la pantalla; el orden lo pone el Guardian por rango.</summary>
    TurnoDeCampamento = 9,

    /// <summary>[H4a] En una ACAMPADA, ya han pasado todos los heroes: el LIDER da el DESCANSO (REST) que la cierra.</summary>
    DescansoDeCampamento = 10,

    /// <summary>[H4a] La mision ha terminado (completada o abandonada) y el grupo esta en el PUEBLO: no se concede
    /// nada mas; el Guardian cierra la expedicion.</summary>
    Pueblo = 11,
}

/// <summary>[E3a] Por que el Guardian no admite una intencion (RAID_REJECT). Nada cambia en ningun juego.</summary>
public enum MotivoRechazoIncursion : byte
{
    Desconocido = 0,

    /// <summary>No hay expedicion abierta, o la sesion del mensaje no es la vigente.</summary>
    SesionInvalida = 1,

    /// <summary>El Guardian no espera ninguna intencion ahora: hay una accion aplicandose o barreras por comparar.</summary>
    BarreraPendiente = 2,

    /// <summary>Hay una ronda de sincronizacion (trasplante) en curso.</summary>
    Sincronizando = 3,

    /// <summary>El numero de turno no es el vigente (la intencion llega tarde).</summary>
    TurnoPasado = 4,

    /// <summary>El heroe de la accion NO es de quien la manda.</summary>
    HeroeAjeno = 5,

    /// <summary>El heroe es suyo, pero ahora no le toca a ese heroe.</summary>
    FueraDeTurno = 6,

    /// <summary>La accion no trae heroe o su tipo no se conoce.</summary>
    AccionInvalida = 7,

    /// <summary>Se ordeno y NINGUN juego pudo aplicarla (ni el del Guardian): el turno vuelve a concederse.</summary>
    NoAplicable = 8,

    /// <summary>La expedicion esta detenida por el cortacircuitos.</summary>
    ExpedicionDetenida = 9,

    /// <summary>[H4a] Una ORDEN DE MAZMORRA (navegacion, evento, acampar, fin) la mando quien NO es el lider.</summary>
    NoEresLider = 10,
}

/// <summary>[E3a] En que difiere la barrera de un jugador de la del Guardian (RAID_DESYNC), de mas a menos grave.
/// Las tres primeras son DURAS (ese juego no puede seguir el paso); las otras tres, BLANDAS.</summary>
public enum ClaseDesincronizacion : byte
{
    Desconocida = 0,

    /// <summary>No mando su barrera en el plazo.</summary>
    SinBarrera = 1,

    /// <summary>Dijo que no pudo sellar o aplicar la accion.</summary>
    NoAplicada = 2,

    /// <summary>Se paro en OTRO punto (otro heroe de turno, fin de combate en vez de turno, otro seq).</summary>
    Punto = 3,

    /// <summary>Un generador de azar quedo con otro estado (<c>Clave</c> = su nombre).</summary>
    Generador = 4,

    /// <summary>El resumen del tramo difiere (<c>Linea</c> = la primera linea distinta).</summary>
    Resumen = 5,

    /// <summary>La huella de estado difiere (<c>Clave</c> = <c>battle</c> o <c>partida</c>).</summary>
    Estado = 6,
}

/// <summary>[E3a] Que hace el Guardian ante una diferencia (RAID_DESYNC).</summary>
public enum DecisionAnteDiferencia : byte
{
    /// <summary>Ronda de sincronizacion ya: los que tocan instalan la partida del Guardian.</summary>
    Reparar = 0,

    /// <summary>Modo degradado y diferencia blanda: se anota y se sigue (la arregla el proximo trasplante de combate).</summary>
    SoloAnotar = 1,

    /// <summary>Cortacircuitos: la expedicion se detiene y hace falta una persona.</summary>
    Detener = 2,
}

/// <summary>[E3a] Como va la expedicion (ARQUITECTURA-v2 seccion 0, B-3).</summary>
public enum ModoDeExpedicion : byte
{
    Normal = 0,

    /// <summary>Saltaron los limites de reparacion: trasplante al empezar y al acabar cada combate.</summary>
    Degradado = 1,

    /// <summary>Ni degradada se sostiene: nadie tiene turno hasta que una persona la reanude.</summary>
    Detenida = 2,
}

/// <summary>[E3a] Por que hay una ronda de sincronizacion (LOAD_BARRIER).</summary>
public enum MotivoDeSincronizacion : byte
{
    Desconocido = 0,
    Apertura = 1,

    /// <summary>Alta en curso: alguien ha entrado (o vuelto) con la expedicion en marcha.</summary>
    Alta = 2,
    Reparacion = 3,

    /// <summary>Modo degradado: al empezar un combate.</summary>
    InicioDeCombate = 4,

    /// <summary>Modo degradado: al acabar un combate.</summary>
    FinDeCombate = 5,
    Manual = 6,
}

/// <summary>[E3a] Por que el juego de un jugador no contesta (PLAYER_PAUSED). NO es una desincronizacion.</summary>
public enum MotivoPausaDeJugador : byte
{
    Desconocido = 0,

    /// <summary>Pantalla de carga.</summary>
    Carga = 1,

    /// <summary>Pantalla «Assert Failed ... ESC to skip» del ejecutable sin Steam.</summary>
    Asercion = 2,

    /// <summary>El juego vive pero no atiende (su hilo principal no pasa por el agente).</summary>
    SinResponder = 3,
    Otro = 4,
}

/// <summary>Un mod tal como lo declara una maquina en su PARITY_MANIFEST.</summary>
/// <param name="NombreEnPartida">Identidad con la que la partida guarda el mod: el id de Workshop o el
/// <c>Title</c> CRUDO sin recortar del <c>project.xml</c> (regla <c>NameInSave</c> del gestor).</param>
/// <param name="Origen">Tal cual esta en la partida: <c>Steam</c> o <c>mod_local_source</c>.</param>
/// <param name="Orden">Posicion (desde 0) en la lista persistente; -1 si no esta en ella.</param>
/// <param name="Activo">Si esta en la lista aplicada a la campana.</param>
/// <param name="OrdenActivo">Posicion (desde 0) en la lista aplicada; -1 si no esta activo.</param>
/// <param name="HuellaContenido">Merkle de (ruta relativa, SHA-256) de sus ficheros; vacia si el mod no esta
/// instalado en esta maquina.</param>
/// <param name="Titulo">Nombre para ensenar a una persona.</param>
public sealed record ModDeclarado(string NombreEnPartida, string Origen, int Orden, bool Activo, int OrdenActivo,
    Huella256 HuellaContenido, uint NumFicheros, ulong Bytes, string Titulo)
{
    internal const int TamMinimo = 2 + 2 + 4 + 1 + 4 + 32 + 4 + 8 + 2;

    public void Escribir(EscritorBinario e)
    {
        e.Cadena(NombreEnPartida);
        e.Cadena(Origen);
        e.I32(Orden);
        e.Bool(Activo);
        e.I32(OrdenActivo);
        e.Huella(HuellaContenido);
        e.U32(NumFicheros);
        e.U64(Bytes);
        e.Cadena(Titulo);
    }

    public static ModDeclarado Leer(LectorBinario l) =>
        new(l.Cadena(), l.Cadena(), l.I32(), l.Bool(), l.I32(), l.Huella(), l.U32(), l.U64(), l.Cadena());
}

/// <summary>El entero <c>version</c> de un fichero de partida (<c>raid</c> = 40993, <c>estate</c> = 34...).</summary>
public sealed record VersionPersist(string Fichero, int Version)
{
    internal const int TamMinimo = 2 + 4;

    public void Escribir(EscritorBinario e)
    {
        e.Cadena(Fichero);
        e.I32(Version);
    }

    public static VersionPersist Leer(LectorBinario l) => new(l.Cadena(), l.I32());
}

/// <summary>Una diferencia de contenido, ya redactada para una persona.</summary>
/// <param name="Sujeto">De que se habla: el nombre del mod, del DLC, del fichero...</param>
/// <param name="Esperado">Lo que tiene el Guardian.</param>
/// <param name="Obtenido">Lo que tiene el aspirante.</param>
/// <param name="TextoHumano">Frase completa en espanol, sin jerga, que se puede ensenar tal cual.</param>
public sealed record DiferenciaParidad(ClaseDiferencia Clase, GravedadDiferencia Gravedad, string Sujeto,
    string Esperado, string Obtenido, string TextoHumano, RemedioParidad Remedio)
{
    internal const int TamMinimo = 2 + 1 + 2 + 2 + 2 + 2 + 2;

    public void Escribir(EscritorBinario e)
    {
        e.U16((ushort)Clase);
        e.U8((byte)Gravedad);
        e.Cadena(Sujeto);
        e.Cadena(Esperado);
        e.Cadena(Obtenido);
        e.Cadena(TextoHumano);
        e.U16((ushort)Remedio);
    }

    public static DiferenciaParidad Leer(LectorBinario l) =>
        new((ClaseDiferencia)l.U16(), (GravedadDiferencia)l.U8(), l.Cadena(), l.Cadena(), l.Cadena(), l.Cadena(),
            (RemedioParidad)l.U16());
}

/// <summary>Un miembro de la partida y donde escucha su demonio (para poder llamarle si cae el Guardian).</summary>
public sealed record EntradaDirectorio(IdJugador Jugador, string Nombre, string Host, ushort Puerto, bool Conectado)
{
    internal const int TamMinimo = 2 + 2 + 2 + 2 + 1;

    public PuntoFinal PuntoFinal => new(Host, Puerto);

    public void Escribir(EscritorBinario e)
    {
        e.Jugador(Jugador);
        e.Cadena(Nombre);
        e.Cadena(Host);
        e.U16(Puerto);
        e.Bool(Conectado);
    }

    public static EntradaDirectorio Leer(LectorBinario l) =>
        new(l.Jugador(), l.Cadena(), l.Cadena(), l.U16(), l.Bool());
}

/// <summary>Un heroe en la instantanea del plantel (ROSTER_SNAPSHOT).</summary>
/// <param name="Posicion">Posicion en el plantel de quien hizo la instantanea. SOLO informativa: nadie
/// identifica a un heroe por ella. -1 = desconocida.</param>
/// <param name="Baratijas">Ids de contenido de las baratijas que lleva EQUIPADAS (viajan con el: I2).</param>
public sealed record EntradaPlantel(UidHeroe Uid, int Posicion, string IdClase, string Nombre, EstadoHeroe Estado,
    IdSesion? Sesion, IdLease? Lease, IReadOnlyList<string> Baratijas)
{
    internal const int TamMinimo = 4 + 4 + 2 + 2 + 1 + 1 + 1 + 2;

    public void Escribir(EscritorBinario e)
    {
        e.Heroe(Uid);
        e.I32(Posicion);
        e.Cadena(IdClase);
        e.Cadena(Nombre);
        e.U8((byte)Estado);
        e.SesionOpc(Sesion);
        e.LeaseOpc(Lease);
        e.ListaCadenas(Baratijas);
    }

    public static EntradaPlantel Leer(LectorBinario l) =>
        new(l.Heroe(), l.I32(), l.Cadena(), l.Cadena(), (EstadoHeroe)l.U8(), l.SesionOpc(), l.LeaseOpc(), l.ListaCadenas());
}

/// <summary>
/// Baratijas del fondo comun, por id de contenido y cantidad. [FICHERO] En <c>persist.estate.json</c> las
/// baratijas NO tienen uid de instancia: son <c>trinkets/items/&lt;n&gt;/{id, type, amount}</c>. Por eso el
/// <c>trinketUids[]</c> del catalogo 3.6 se sustituye por esto.
/// </summary>
public sealed record RefBaratija(string Id, ushort Cantidad)
{
    internal const int TamMinimo = 2 + 2;

    public void Escribir(EscritorBinario e)
    {
        e.Cadena(Id);
        e.U16(Cantidad);
    }

    public static RefBaratija Leer(LectorBinario l) => new(l.Cadena(), l.U16());
}

/// <summary>Por que no se concede una reserva, cosa por cosa.</summary>
/// <param name="Baratija">Id de la baratija en conflicto, o cadena vacia.</param>
/// <param name="Texto">Frase para ensenar ("Ana ya tiene reservado a Reynauld").</param>
public sealed record ConflictoReserva(TipoConflicto Tipo, UidHeroe? Heroe, string Baratija, IdJugador RetenidoPor,
    IdLease? Lease, IdSesion? Sesion, string Texto)
{
    internal const int TamMinimo = 1 + 1 + 2 + 2 + 1 + 1 + 2;

    public void Escribir(EscritorBinario e)
    {
        e.U8((byte)Tipo);
        e.HeroeOpc(Heroe);
        e.Cadena(Baratija);
        e.Jugador(RetenidoPor);
        e.LeaseOpc(Lease);
        e.SesionOpc(Sesion);
        e.Cadena(Texto);
    }

    public static ConflictoReserva Leer(LectorBinario l) =>
        new((TipoConflicto)l.U8(), l.HeroeOpc(), l.Cadena(), l.Jugador(), l.LeaseOpc(), l.SesionOpc(), l.Cadena());
}

/// <summary>Una cantidad de una divisa. El tipo es una cadena porque los mods anaden divisas propias
/// ([FICHERO] base: gold, bust, portrait, deed, crest, shard, memory, blueprint).</summary>
public sealed record CantidadDivisa(string Tipo, long Cantidad)
{
    internal const int TamMinimo = 2 + 8;

    public void Escribir(EscritorBinario e)
    {
        e.Cadena(Tipo);
        e.I64(Cantidad);
    }

    public static CantidadDivisa Leer(LectorBinario l) => new(l.Cadena(), l.I64());
}

/// <summary>Una de las 4 ranuras de una expedicion: que heroe va (o ninguno) y quien lo maneja
/// (<c>IdJugador.Ninguno</c> = SIN DUENO).</summary>
public readonly record struct RanuraExpedicion(UidHeroe? Heroe, IdJugador Dueno)
{
    public static readonly RanuraExpedicion Vacia = new(null, IdJugador.Ninguno);

    public void Escribir(EscritorBinario e)
    {
        e.HeroeOpc(Heroe);
        e.Jugador(Dueno);
    }

    public static RanuraExpedicion Leer(LectorBinario l) => new(l.HeroeOpc(), l.Jugador());

    /// <summary>Escribe EXACTAMENTE 4 ranuras, sin cuenta delante (I3 en el propio formato).</summary>
    public static void EscribirCuatro(EscritorBinario e, IReadOnlyList<RanuraExpedicion> ranuras)
    {
        if (ranuras is null || ranuras.Count != ConstantesProtocolo.RanurasPorExpedicion)
            throw new ProtocoloException(CodigoErrorProtocolo.ValorFueraDeRango,
                $"Una expedicion tiene exactamente {ConstantesProtocolo.RanurasPorExpedicion} ranuras (I3).");
        for (var i = 0; i < ranuras.Count; i++) ranuras[i].Escribir(e);
    }

    public static IReadOnlyList<RanuraExpedicion> LeerCuatro(LectorBinario l)
    {
        var r = new RanuraExpedicion[ConstantesProtocolo.RanurasPorExpedicion];
        for (var i = 0; i < r.Length; i++) r[i] = Leer(l);
        return r;
    }
}

public sealed record ResumenExpedicion(IdSesion Sesion, IdJugador Anfitrion, string IdMision, string Mazmorra,
    int Dificultad, EstadoExpedicion Estado, IReadOnlyList<RanuraExpedicion> Ranuras)
{
    internal const int TamMinimo = 4 + 2 + 2 + 2 + 4 + 1 + 4 * 3;

    public void Escribir(EscritorBinario e)
    {
        e.Sesion(Sesion);
        e.Jugador(Anfitrion);
        e.Cadena(IdMision);
        e.Cadena(Mazmorra);
        e.I32(Dificultad);
        e.U8((byte)Estado);
        RanuraExpedicion.EscribirCuatro(e, Ranuras);
    }

    public static ResumenExpedicion Leer(LectorBinario l) =>
        new(l.Sesion(), l.Jugador(), l.Cadena(), l.Cadena(), l.I32(), (EstadoExpedicion)l.U8(), RanuraExpedicion.LeerCuatro(l));
}

/// <summary>Un objeto del inventario de la expedicion. [FICHERO] <c>{id, tipo, cantidad}</c> (el oro y la
/// comida vienen con id vacio y solo tipo).</summary>
public sealed record Provision(string Id, string Tipo, int Cantidad)
{
    internal const int TamMinimo = 2 + 2 + 4;

    public void Escribir(EscritorBinario e)
    {
        e.Cadena(Id);
        e.Cadena(Tipo);
        e.I32(Cantidad);
    }

    public static Provision Leer(LectorBinario l) => new(l.Cadena(), l.Cadena(), l.I32());
}

/// <summary>Un actor de combate: un heroe (por uid) o un monstruo (por su guid del registro del juego).</summary>
/// <param name="Rango">[E3a] El rango mas bajo (1..4) que ocupaba en el juego de quien CAPTURO la accion, o 0 si no
/// se sabe. Es una comprobacion cruzada para quien la aplica: el estado es el mismo en todos los juegos, asi que el
/// actor de ese guid tiene que estar en ese rango; si no, la accion NO se aplica y se dice cual habia (los contadores
/// de guid se desfasan al cargar una partida [MEDIDO, V2]: docs\DISENO-EXPEDICION.md).</param>
public readonly record struct RefActor(BandoActor Bando, int Valor, byte Rango = 0)
{
    internal const int TamMinimo = 1 + 4 + 1;

    public static RefActor DeHeroe(UidHeroe uid, byte rango = 0) => new(BandoActor.Heroe, uid.Valor, rango);
    public static RefActor DeMonstruo(int guid, byte rango = 0) => new(BandoActor.Monstruo, guid, rango);

    public void Escribir(EscritorBinario e)
    {
        e.U8((byte)Bando);
        e.I32(Valor);
        e.U8(Rango);
    }

    public static RefActor Leer(LectorBinario l) => new((BandoActor)l.U8(), l.I32(), l.U8());

    public override string ToString() => $"{(Bando == BandoActor.Heroe ? "H" : "M")}{Valor}{(Rango > 0 ? "@" + Rango : "")}";
}

/// <summary>
/// Una accion de incursion (la "decision" que se replica en lockstep). El demonio NO interpreta su contenido:
/// lo captura y lo aplica <c>IJuego</c>. Los campos comunes cubren el catalogo de 3.6; lo que no quepa en ellos
/// va en <c>Opaco</c>.
/// [E3a] EN COMBATE (lo que <c>IJuego</c> captura y aplica; identificadores = id de plantel y guid del registro, nunca
/// nombres): <c>Habilidad</c> = <c>IdContenido</c> el id de la habilidad, <c>Cantidad</c> su RANURA 1..4 en la barra
/// del heroe y <c>Objetivos</c> a quien se senala; <c>Pasar</c> = sin mas campos; <c>Mover</c> = <c>Cantidad</c> el
/// RANGO de destino 1..4. Fabricas: <see cref="DeHabilidad"/>, <see cref="DePasar"/>, <see cref="DeMover"/>.
/// </summary>
/// <param name="Actor">Heroe que actua, por uid (regla 1 de 3.2: nunca por ranura). Null en las acciones del
/// grupo (mover, puerta, antorcha...), que emite quien tiene "la antorcha".</param>
/// <param name="IdContenido">Id de la habilidad, del objeto o del curio, segun <c>Tipo</c>; vacio si no aplica.</param>
/// <param name="Opcion">Opcion elegida en un curio, destino de un movimiento...; vacio si no aplica.</param>
/// <param name="ItemUsado">Objeto usado sobre un curio; vacio si ninguno.</param>
public sealed record AccionIncursion(TipoAccion Tipo, UidHeroe? Actor, string IdContenido,
    IReadOnlyList<RefActor> Objetivos, string Opcion, string ItemUsado, int Cantidad, byte[] Opaco)
{
    /// <summary>[E3a] El heroe usa la habilidad de esa ranura (1..4) sobre esos objetivos.</summary>
    public static AccionIncursion DeHabilidad(UidHeroe actor, int ranura, string idHabilidad, params RefActor[] objetivos) =>
        new(TipoAccion.Habilidad, actor, idHabilidad, objetivos, "", "", ranura, []);

    /// <summary>[E3a] El heroe pasa el turno.</summary>
    public static AccionIncursion DePasar(UidHeroe actor) => new(TipoAccion.Pasar, actor, "", [], "", "", 0, []);

    /// <summary>[E3a] El heroe se mueve a ese rango (1..4) y gasta el turno.</summary>
    public static AccionIncursion DeMover(UidHeroe actor, int rangoDestino) => new(TipoAccion.Mover, actor, "", [], "", "", rangoDestino, []);

    // --- [H4a] ORDENES DE MAZMORRA FUERA DE COMBATE. Todas con Actor NULL (las da el LIDER para el grupo), salvo
    // la habilidad de campamento, que va por su heroe (la decide su dueno). Ni coordenadas ni nombres: id de sala,
    // id de curiosidad, id de habilidad e id de plantel. ---

    /// <summary>[H4a] IR_A_SALA: lleva al grupo a la sala <paramref name="destino"/> (id de contenido/mapa).</summary>
    public static AccionIncursion DeIrASala(string destino) => new(TipoAccion.IrASala, null, "", [], destino, "", 0, []);

    /// <summary>[H4a] ANDAR_HASTA la baldosa <paramref name="baldosa"/> del pasillo en curso.</summary>
    public static AccionIncursion DeAndarHasta(int baldosa) => new(TipoAccion.AndarHasta, null, "", [], "", "", baldosa, []);

    /// <summary>[H4a] CRUZAR_PUERTA: pasar la puerta del extremo del pasillo a la sala siguiente.</summary>
    public static AccionIncursion DeCruzarPuerta() => new(TipoAccion.Puerta, null, "", [], "", "", 0, []);

    /// <summary>[H4a] CURIOSIDAD: <paramref name="eleccion"/> = <c>mano</c> | <c>objeto</c> | <c>pasar</c>;
    /// <paramref name="item"/> = id del objeto si es con objeto.</summary>
    public static AccionIncursion DeCuriosidad(string idCurio, string eleccion, string item = "") => new(TipoAccion.Curio, null, idCurio, [], eleccion, item, 0, []);

    /// <summary>[H4a] TRAMPA: <paramref name="eleccion"/> = <c>desarmar</c> | <c>pisar</c>.</summary>
    public static AccionIncursion DeTrampa(string eleccion) => new(TipoAccion.Trampa, null, "", [], eleccion, "", 0, []);

    /// <summary>[H4a] OBSTACULO (escombros): <paramref name="eleccion"/> = <c>pala</c> | <c>mano</c>.</summary>
    public static AccionIncursion DeObstaculo(string eleccion) => new(TipoAccion.Obstaculo, null, "", [], eleccion, "", 0, []);

    /// <summary>[H4a] HAMBRE: <paramref name="eleccion"/> = <c>comer</c> | <c>ayunar</c>.</summary>
    public static AccionIncursion DeHambre(string eleccion) => new(TipoAccion.Hambre, null, "", [], eleccion, "", 0, []);

    /// <summary>[H4a] BOTIN: <paramref name="eleccion"/> = <c>coger</c> | <c>dejar</c>.</summary>
    public static AccionIncursion DeBotin(string eleccion) => new(TipoAccion.Botin, null, "", [], eleccion, "", 0, []);

    /// <summary>[H4a] ANTORCHA: <paramref name="eleccion"/> = <c>subir</c> (usar una antorcha) | <c>elegir</c>
    /// (<paramref name="nivel"/>).</summary>
    public static AccionIncursion DeAntorcha(string eleccion = "subir", int nivel = 0) => new(TipoAccion.Antorcha, null, "", [], eleccion, "", nivel, []);

    /// <summary>[H4a] OBJETO_MAZMORRA: usar el objeto <paramref name="item"/> sobre el heroe <paramref name="sobre"/>.</summary>
    public static AccionIncursion DeObjetoDeMazmorra(string item, UidHeroe sobre) => new(TipoAccion.Objeto, null, item, [RefActor.DeHeroe(sobre)], "", "", 0, []);

    /// <summary>[H4a] ACAMPAR: el lider abre el campamento (empiezan los turnos de campamento por rango). [H4c] La racion
    /// del pergamino «Agape» va en <c>Cantidad</c>: 0 = la de por defecto (4 de comida, una por heroe); 2, 4 u 8 = esa;
    /// <see cref="AcamparSinComer"/> = no comer (la racion de 0).</summary>
    public static AccionIncursion DeAcampar() => new(TipoAccion.Campamento, null, "", [], "acampar", "", 0, []);

    /// <summary>[H4c] ACAMPAR con una racion dada (0, 2, 4 u 8 de comida).</summary>
    public static AccionIncursion DeAcampar(int comida) =>
        new(TipoAccion.Campamento, null, "", [], "acampar", "", comida == 0 ? AcamparSinComer : comida, []);

    /// <summary>[H4c] <c>Cantidad</c> de ACAMPAR que pide la racion de 0 (el 0 es «la de por defecto»).</summary>
    public const int AcamparSinComer = -1;

    /// <summary>[H4c] La comida de la racion que pide una orden ACAMPAR (su <c>Cantidad</c>).</summary>
    public static int RacionDeAcampada(int cantidad) => cantidad switch { 0 => 4, AcamparSinComer => 0, _ => cantidad };

    /// <summary>[H4a] HABILIDAD DE CAMPAMENTO de un heroe, decidida por SU dueno (no por el lider).</summary>
    public static AccionIncursion DeHabilidadDeCampamento(UidHeroe actor, string idHabilidad, params RefActor[] objetivos) =>
        new(TipoAccion.Campamento, actor, idHabilidad, objetivos, "", "", 0, []);

    /// <summary>[H4a] DESCANSO (REST): el lider cierra el campamento.</summary>
    public static AccionIncursion DeDescanso() => new(TipoAccion.Campamento, null, "", [], "rest", "", 0, []);

    /// <summary>[H4a] RETIRARSE_DE_MISION: el lider abandona (vuelta al pueblo sin cumplir).</summary>
    public static AccionIncursion DeRetirarDeMision() => new(TipoAccion.Retirada, null, "", [], "", "", 0, []);

    /// <summary>[H4a] FIN: mision completada, volver al pueblo.</summary>
    public static AccionIncursion DeFin() => new(TipoAccion.FinDeMision, null, "", [], "", "", 0, []);

    /// <summary>Para registros y la consola: <c>Habilidad H1 smite#3 -> M21@1</c>, <c>Pasar H7</c>, <c>Mover H2 -> 3</c>,
    /// <c>IrASala rooB</c>, <c>Curio altar mano</c>, <c>Campamento H2 wound_care -> H1</c>, <c>Acampar</c>...</summary>
    public string Describir() => Tipo switch
    {
        TipoAccion.Habilidad => $"Habilidad {Actor?.ToString() ?? "-"} {IdContenido}#{Cantidad} -> {string.Join(',', Objetivos)}",
        TipoAccion.Mover => $"Mover {Actor?.ToString() ?? "-"} -> {Cantidad}",
        TipoAccion.IrASala => $"IrASala {Opcion}",
        TipoAccion.AndarHasta => $"AndarHasta {Cantidad}",
        TipoAccion.Puerta => "CruzarPuerta",
        TipoAccion.Curio => $"Curio {IdContenido} {Opcion}{(ItemUsado.Length > 0 ? " con " + ItemUsado : "")}",
        TipoAccion.Trampa => $"Trampa {Opcion}",
        TipoAccion.Obstaculo => $"Obstaculo {Opcion}",
        TipoAccion.Hambre => $"Hambre {Opcion}",
        TipoAccion.Botin => $"Botin {Opcion}",
        TipoAccion.Antorcha => $"Antorcha {Opcion}{(Cantidad > 0 ? " " + Cantidad : "")}",
        TipoAccion.Objeto when Actor is null => $"ObjetoMazmorra {IdContenido} -> {string.Join(',', Objetivos)}",
        TipoAccion.Campamento when Actor is { } ca => $"Campamento {ca} {IdContenido} -> {string.Join(',', Objetivos)}",
        TipoAccion.Campamento => Opcion == "rest" ? "Descanso" : Cantidad == 0 ? "Acampar" : $"Acampar comida={RacionDeAcampada(Cantidad)}",
        TipoAccion.Retirada when Actor is null => "RetirarDeMision",
        TipoAccion.FinDeMision => "FinDeMision",
        _ => $"{Tipo} {Actor?.ToString() ?? "-"}{(IdContenido.Length > 0 ? " " + IdContenido : "")}",
    };

    public void Escribir(EscritorBinario e)
    {
        e.U8((byte)Tipo);
        e.HeroeOpc(Actor);
        e.Cadena(IdContenido);
        e.Lista(Objetivos, static (w, o) => o.Escribir(w));
        e.Cadena(Opcion);
        e.Cadena(ItemUsado);
        e.I32(Cantidad);
        e.Bloque(Opaco);
    }

    public static AccionIncursion Leer(LectorBinario l) =>
        new((TipoAccion)l.U8(), l.HeroeOpc(), l.Cadena(), l.Lista(RefActor.Leer, RefActor.TamMinimo), l.Cadena(),
            l.Cadena(), l.I32(), l.Bloque());
}

/// <summary>
/// [E3a] LA HUELLA DE ESTADO de un juego en un punto (ARQUITECTURA-v2 seccion 0, fila «nuevo»): el numero del
/// generador <c>battle</c> y la huella de la partida de incursion NORMALIZADA, leida tras el guardado del turno. La
/// produce <c>IJuego</c> (que quita y como normaliza: docs\DISENO-EXPEDICION.md seccion 5); el demonio solo la
/// compara. En el cable: <c>u8 esquema · u32 battle · 32 bytes</c>.
/// </summary>
/// <param name="Esquema">Version de la normalizacion (0 = no hay huella: fuera de una incursion).</param>
/// <param name="Battle">Estado del generador <c>battle</c> (0 si no existe).</param>
/// <param name="Partida">SHA-256 de la partida de incursion normalizada.</param>
public readonly record struct HuellaDeEstado(byte Esquema, uint Battle, Huella256 Partida)
{
    public const byte EsquemaActual = 1;
    internal const int TamMinimo = 1 + 4 + 32;

    public static readonly HuellaDeEstado Ninguna = default;

    public void Escribir(EscritorBinario e)
    {
        e.U8(Esquema);
        e.U32(Battle);
        e.Huella(Partida);
    }

    public static HuellaDeEstado Leer(LectorBinario l) => new(l.U8(), l.U32(), l.Huella());

    public override string ToString() => $"e{Esquema}/battle={Battle}/{Partida.AHex()[..12]}";
}

/// <summary>[E3a] En que difiere la barrera de UN jugador de la del Guardian (RAID_DESYNC): la ATRIBUCION.</summary>
/// <param name="Clave">Segun la clase: nombre del generador, <c>battle</c> / <c>partida</c>, <c>seq</c> /
/// <c>clase</c> / <c>actor</c>; vacia si no aplica. Con la clase forma la CAUSA (<see cref="Causa"/>).</param>
/// <param name="Esperado">Lo que tiene el Guardian.</param>
/// <param name="Obtenido">Lo que dijo ese jugador.</param>
/// <param name="Linea">En <c>Resumen</c>: indice (desde 0) de la primera linea distinta; -1 si no aplica.</param>
/// <param name="Texto">Frase completa para el registro y para una persona.</param>
public sealed record DiferenciaDeBarrera(IdJugador Jugador, ClaseDesincronizacion Clase, string Clave, string Esperado,
    string Obtenido, int Linea, string Texto)
{
    internal const int TamMinimo = 2 + 1 + 2 + 2 + 2 + 4 + 2;

    /// <summary>Lo que se compara para «dos reparaciones seguidas por la misma causa»: <c>generador:rules</c>,
    /// <c>resumen</c>, <c>estado:battle</c>, <c>sinbarrera</c>...</summary>
    public string Causa => Clave.Length > 0 && Clase is ClaseDesincronizacion.Generador or ClaseDesincronizacion.Estado or ClaseDesincronizacion.Punto
        ? $"{Clase.ToString().ToLowerInvariant()}:{Clave}"
        : Clase.ToString().ToLowerInvariant();

    /// <summary>Dura = ese juego no puede seguir el paso (no hay barrera, no aplico, o esta en otro punto).</summary>
    public bool EsDura => Clase is ClaseDesincronizacion.SinBarrera or ClaseDesincronizacion.NoAplicada or ClaseDesincronizacion.Punto
        or ClaseDesincronizacion.Desconocida;

    public void Escribir(EscritorBinario e)
    {
        e.Jugador(Jugador);
        e.U8((byte)Clase);
        e.Cadena(Clave);
        e.Cadena(Esperado);
        e.Cadena(Obtenido);
        e.I32(Linea);
        e.Cadena(Texto);
    }

    public static DiferenciaDeBarrera Leer(LectorBinario l) =>
        new(l.Jugador(), (ClaseDesincronizacion)l.U8(), l.Cadena(), l.Cadena(), l.Cadena(), l.I32(), l.Cadena());
}

/// <summary>Como vuelve un heroe de una expedicion (SETTLEMENT). [FICHERO] vida y estres son reales (33.0, 17.0).</summary>
public sealed record DeltaHeroe(UidHeroe Uid, float Vida, float Estres, IReadOnlyList<string> RarezasNuevas,
    IReadOnlyList<string> RarezasQuitadas, IReadOnlyList<string> Enfermedades, string AfliccionOVirtud,
    int XpResolucion, IReadOnlyList<string> BaratijasEquipadas, bool Muerto)
{
    internal const int TamMinimo = 4 + 4 + 4 + 2 + 2 + 2 + 2 + 4 + 2 + 1;

    public void Escribir(EscritorBinario e)
    {
        e.Heroe(Uid);
        e.F32(Vida);
        e.F32(Estres);
        e.ListaCadenas(RarezasNuevas);
        e.ListaCadenas(RarezasQuitadas);
        e.ListaCadenas(Enfermedades);
        e.Cadena(AfliccionOVirtud);
        e.I32(XpResolucion);
        e.ListaCadenas(BaratijasEquipadas);
        e.Bool(Muerto);
    }

    public static DeltaHeroe Leer(LectorBinario l) =>
        new(l.Heroe(), l.F32(), l.F32(), l.ListaCadenas(), l.ListaCadenas(), l.ListaCadenas(), l.Cadena(), l.I32(),
            l.ListaCadenas(), l.Bool());
}

public sealed record Botin(IReadOnlyList<CantidadDivisa> Divisas, IReadOnlyList<RefBaratija> BaratijasGanadas,
    IReadOnlyList<Provision> ObjetosGanados)
{
    public static Botin Vacio { get; } = new([], [], []);

    public void Escribir(EscritorBinario e)
    {
        e.Lista(Divisas, static (w, x) => x.Escribir(w));
        e.Lista(BaratijasGanadas, static (w, x) => x.Escribir(w));
        e.Lista(ObjetosGanados, static (w, x) => x.Escribir(w));
    }

    public static Botin Leer(LectorBinario l) =>
        new(l.Lista(CantidadDivisa.Leer, CantidadDivisa.TamMinimo), l.Lista(RefBaratija.Leer, RefBaratija.TamMinimo),
            l.Lista(Provision.Leer, Provision.TamMinimo));
}

/// <summary>Un tramo de trozos de un blob: <c>Cuantos</c> trozos a partir del <c>Primero</c> (desde 0).</summary>
public readonly record struct RangoTrozos(uint Primero, uint Cuantos)
{
    internal const int TamMinimo = 8;

    public void Escribir(EscritorBinario e)
    {
        e.U32(Primero);
        e.U32(Cuantos);
    }

    public static RangoTrozos Leer(LectorBinario l) => new(l.U32(), l.U32());
}
