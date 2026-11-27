namespace DDCoop.Nucleo.Protocolo;

// GRUPO 0x4 — Incursion y combate (lockstep). Regla 2 de ARQUITECTURA 3.2: TODOS llevan la sesion y el
// receptor la valida (el catalogo la omitia en MONSTER_COMMIT, RAID_BARRIER y RAID_DESYNC: aqui la llevan).
// El heroe que actua va por uid, nunca por ranura (regla 1).
// [E3a] ALINEADOS con ARQUITECTURA-v2 seccion 0 (C-2, C-3, C-4): el azar viaja como CONJUNTO DE GENERADORES con
// nombre y version de esquema (ya no la tripleta de la v1), la barrera lleva el resumen del tramo y la huella de
// estado, y los actores van por guid del registro. Quien manda que, cuando y que se compara:
// docs\DISENO-EXPEDICION.md. Los NUMEROS de tipo no cambian; la FORMA de 0x0401, 0x0402, 0x0403, 0x0404, 0x0406 y
// 0x0407 si (nadie los habia mandado nunca por un cable).

/// <summary>RAID_TURN_GRANT. Le toca a este heroe, que maneja este jugador. Lo publica el Guardian cuando SU juego
/// llega al turno de un heroe y las barreras de todos coinciden. Solo se conceden turnos de HEROE: los de monstruo
/// no los decide nadie (cada juego los resuelve solo y la barrera siguiente los compara).</summary>
/// <param name="Turno">Contador del Guardian (1, 2, 3...): una intencion vale para UN turno.</param>
/// <param name="Actor">El heroe, por su id de plantel (= su guid en el registro del juego).</param>
/// <param name="Dueno">Quien decide: el del reparto, o el Guardian si ese jugador no esta o el heroe no tiene dueno.</param>
/// <param name="Seq">[E3a] El ultimo seq ordenado: la accion de este turno sera <c>Seq + 1</c>.</param>
public sealed record MsjTurnoConcede(IdSesion Sesion, uint Turno, UidHeroe Actor, IdJugador Dueno, uint Seq, uint? PlazoMs)
    : IMensaje<MsjTurnoConcede>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.TurnoConcede, 1, Canal.Control, "RAID_TURN_GRANT");

    public void Escribir(EscritorBinario e)
    {
        e.Sesion(Sesion);
        e.U32(Turno);
        e.Heroe(Actor);
        e.Jugador(Dueno);
        e.U32(Seq);
        e.U32Opc(PlazoMs);
    }

    public static MsjTurnoConcede Leer(LectorBinario l, ushort version) =>
        new(l.Sesion(), l.U32(), l.Heroe(), l.Jugador(), l.U32(), l.U32Opc());
}

/// <summary>
/// RAID_LEAD_GRANT. [H4a] FUERA DE COMBATE: le toca decidir al LIDER de la mazmorra (el token de
/// <c>LibroDeExpedicion.Lider</c>). El analogo de <see cref="MsjTurnoConcede"/> pero para la NAVEGACION: no hay
/// heroe actor; decide el lider (o el Guardian, si el lider no esta o se le vencio el plazo de turno). Lo publica el
/// Guardian cuando su juego llega a un punto de REPOSO / evento de mazmorra y las barreras de todos coinciden. La
/// orden que proponga el lider viaja por el MISMO RAID_INTENT y, ordenada, por el MISMO RAID_COMMIT que una accion de
/// combate (reutiliza el camino): el commit lleva la <c>AccionIncursion</c> de mazmorra con <c>Actor</c> null.
/// </summary>
/// <param name="Punto">La clase del punto en que decide (para que el cliente sepe que ordenes valen); informativa.</param>
/// <param name="Seq">El ultimo seq ordenado: la orden de este turno sera <c>Seq + 1</c>.</param>
public sealed record MsjMazmorraConcede(IdSesion Sesion, uint Turno, IdJugador Lider, ClaseDePunto Punto, uint Seq, uint? PlazoMs)
    : IMensaje<MsjMazmorraConcede>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.MazmorraConcede, 1, Canal.Control, "RAID_LEAD_GRANT");

    public void Escribir(EscritorBinario e)
    {
        e.Sesion(Sesion);
        e.U32(Turno);
        e.Jugador(Lider);
        e.U8((byte)Punto);
        e.U32(Seq);
        e.U32Opc(PlazoMs);
    }

    public static MsjMazmorraConcede Leer(LectorBinario l, ushort version) =>
        new(l.Sesion(), l.U32(), l.Jugador(), (ClaseDePunto)l.U8(), l.U32(), l.U32Opc());
}

/// <summary>RAID_INTENT. El dueno del heroe propone la accion y NO la ejecuta: espera el RAID_COMMIT (cero
/// prediccion local, regla 2 de 3.6). Del dueno al Guardian.</summary>
/// <param name="SeqCliente">Contador de quien la manda, para casar el RAID_REJECT con su intencion.</param>
/// <param name="Turno">[E3a] El turno (de RAID_TURN_GRANT) al que contesta.</param>
public sealed record MsjIncursionIntento(IdSesion Sesion, uint SeqCliente, uint Turno, AccionIncursion Accion) : IMensaje<MsjIncursionIntento>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.IncursionIntento, 1, Canal.Control, "RAID_INTENT");

    public void Escribir(EscritorBinario e)
    {
        e.Sesion(Sesion);
        e.U32(SeqCliente);
        e.U32(Turno);
        Accion.Escribir(e);
    }

    public static MsjIncursionIntento Leer(LectorBinario l, ushort version) =>
        new(l.Sesion(), l.U32(), l.U32(), AccionIncursion.Leer(l));
}

/// <summary>
/// RAID_COMMIT. La accion ya ordenada (<c>Seq</c> monotono y sin huecos, lo pone el Guardian) con el CONJUNTO DE
/// GENERADORES con el que TODOS sellan antes de aplicarla (regla 3 de 3.6; C-2): el del juego del Guardian en el
/// punto de decision. Del Guardian a todos (tambien a si mismo y al dueno: un solo camino de codigo).
/// </summary>
/// <param name="Origen">[EXT] Jugador que propuso la accion.</param>
/// <param name="Turno">[E3a] El turno que consume.</param>
/// <param name="Previa">[E3a] Antes una <c>TripletaAzar</c>.</param>
public sealed record MsjIncursionConfirma(uint Seq, IdSesion Sesion, IdJugador Origen, uint Turno, AccionIncursion Accion, ConjuntoDeAzar Previa)
    : IMensaje<MsjIncursionConfirma>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.IncursionConfirma, 1, Canal.Control, "RAID_COMMIT");

    public void Escribir(EscritorBinario e)
    {
        e.U32(Seq);
        e.Sesion(Sesion);
        e.Jugador(Origen);
        e.U32(Turno);
        Accion.Escribir(e);
        e.Azar(Previa);
    }

    public static MsjIncursionConfirma Leer(LectorBinario l, ushort version) =>
        new(l.U32(), l.Sesion(), l.Jugador(), l.U32(), AccionIncursion.Leer(l), l.Azar());
}

/// <summary>MONSTER_COMMIT. El anfitrion decide el turno del monstruo y lo difunde; los demas no lo calculan.
/// [E3a] NO SE USA: los turnos de monstruo los resuelve cada juego (ARQUITECTURA-v2 3.3). Se conserva alineado.</summary>
/// <param name="Previa">[EXT] El conjunto sellado, igual que en RAID_COMMIT.</param>
public sealed record MsjMonstruoConfirma(uint Seq, IdSesion Sesion, int IndiceActor, string IdHabilidad,
    IReadOnlyList<RefActor> Objetivos, ConjuntoDeAzar Previa) : IMensaje<MsjMonstruoConfirma>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.MonstruoConfirma, 1, Canal.Control, "MONSTER_COMMIT");

    public void Escribir(EscritorBinario e)
    {
        e.U32(Seq);
        e.Sesion(Sesion);
        e.I32(IndiceActor);
        e.Cadena(IdHabilidad);
        e.Lista(Objetivos, static (w, o) => o.Escribir(w));
        e.Azar(Previa);
    }

    public static MsjMonstruoConfirma Leer(LectorBinario l, ushort version) =>
        new(l.U32(), l.Sesion(), l.I32(), l.Cadena(), l.Lista(RefActor.Leer, RefActor.TamMinimo), l.Azar());
}

/// <summary>TOKEN_SET. Quien tiene "la antorcha" (el control fuera de combate). [E3a] Sin usar hasta H4'.</summary>
public sealed record MsjTestigoFija(IdSesion Sesion, IdJugador Jugador) : IMensaje<MsjTestigoFija>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.TestigoFija, 1, Canal.Control, "TOKEN_SET");

    public void Escribir(EscritorBinario e)
    {
        e.Sesion(Sesion);
        e.Jugador(Jugador);
    }

    public static MsjTestigoFija Leer(LectorBinario l, ushort version) => new(l.Sesion(), l.Jugador());
}

/// <summary>
/// RAID_BARRIER. [E3a] «Mi juego se ha parado AQUI»: lo manda CADA demonio con juego (tambien el del Guardian) al
/// Guardian cada vez que su juego llega a un punto (turno de heroe, fin de combate, reposo), y tambien si no pudo
/// aplicar una accion. El Guardian compara cada una con la SUYA. Quien la manda es el jugador de la conexion.
/// Clave de comparacion: (<c>Ronda</c>, <c>Punto</c>).
/// </summary>
/// <param name="Seq">El ultimo RAID_COMMIT que este demonio ha aplicado (o el que NO pudo aplicar, con <c>Aplicada</c> false).</param>
/// <param name="Ronda">La ronda de sincronizacion vigente (la del ultimo LOAD_BARRIER / RESUME).</param>
/// <param name="Punto">Cuantos puntos lleva este juego desde el RESUME de esa ronda: 0 = donde quedo tras
/// sincronizar (ALINEACION: no se compara el resumen), 1, 2, 3... los siguientes.</param>
/// <param name="Aplicada">False = no pudo sellar o aplicar el commit <c>Seq</c>; el porque, en <c>Detalle</c>.</param>
/// <param name="Actor">En <c>TurnoDeHeroe</c>, a quien le toca.</param>
/// <param name="Posterior">Los generadores EN el punto (los que el Guardian sellara en el commit siguiente).</param>
/// <param name="HuellaResumen">SHA-256 del resumen del tramo ENTERO (<c>LineasResumen</c> lineas).</param>
/// <param name="Lineas">Las primeras lineas del resumen (como mucho <c>ResumenDeTramo.MaxLineasEnElCable</c>), para
/// que el Guardian pueda decir cual es la primera distinta sin otra ida y vuelta.</param>
public sealed record MsjIncursionBarrera(uint Seq, IdSesion Sesion, uint Ronda, uint Punto, bool Aplicada, ClaseDePunto Clase,
    UidHeroe? Actor, ConjuntoDeAzar Posterior, byte EsquemaResumen, Huella256 HuellaResumen, uint LineasResumen,
    IReadOnlyList<string> Lineas, HuellaDeEstado Estado, string Detalle) : IMensaje<MsjIncursionBarrera>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.IncursionBarrera, 1, Canal.Control, "RAID_BARRIER");

    public void Escribir(EscritorBinario e)
    {
        e.U32(Seq);
        e.Sesion(Sesion);
        e.U32(Ronda);
        e.U32(Punto);
        e.Bool(Aplicada);
        e.U8((byte)Clase);
        e.HeroeOpc(Actor);
        e.Azar(Posterior);
        e.U8(EsquemaResumen);
        e.Huella(HuellaResumen);
        e.U32(LineasResumen);
        e.ListaCadenas(Lineas);
        Estado.Escribir(e);
        e.Cadena(Detalle);
    }

    public static MsjIncursionBarrera Leer(LectorBinario l, ushort version) =>
        new(l.U32(), l.Sesion(), l.U32(), l.U32(), l.Bool(), (ClaseDePunto)l.U8(), l.HeroeOpc(), l.Azar(), l.U8(), l.Huella(), l.U32(),
            l.ListaCadenas(), HuellaDeEstado.Leer(l), l.Cadena());
}

/// <summary>RAID_DESYNC. [E3a] Las barreras de (<c>Ronda</c>, <c>Punto</c>) no coinciden: QUIEN difiere del Guardian
/// y EN QUE (la atribucion), y que se hace. Del Guardian a todos.</summary>
/// <param name="Reparacion">Cuantas reparaciones lleva esta mision, contando esta.</param>
/// <param name="Modo">El modo en que QUEDA la expedicion.</param>
public sealed record MsjIncursionDesinc(uint Seq, IdSesion Sesion, uint Ronda, uint Punto, IReadOnlyList<DiferenciaDeBarrera> Diferencias,
    uint Reparacion, ModoDeExpedicion Modo, DecisionAnteDiferencia Decision) : IMensaje<MsjIncursionDesinc>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.IncursionDesinc, 1, Canal.Control, "RAID_DESYNC");

    public void Escribir(EscritorBinario e)
    {
        e.U32(Seq);
        e.Sesion(Sesion);
        e.U32(Ronda);
        e.U32(Punto);
        e.Lista(Diferencias, static (w, d) => d.Escribir(w));
        e.U32(Reparacion);
        e.U8((byte)Modo);
        e.U8((byte)Decision);
    }

    public static MsjIncursionDesinc Leer(LectorBinario l, ushort version) =>
        new(l.U32(), l.Sesion(), l.U32(), l.U32(), l.Lista(DiferenciaDeBarrera.Leer, DiferenciaDeBarrera.TamMinimo), l.U32(),
            (ModoDeExpedicion)l.U8(), (DecisionAnteDiferencia)l.U8());
}

/// <summary>RAID_REJECT. [EXT, E3a] La intencion <c>SeqCliente</c> no vale: el motivo, para el dueno. Nada cambia en
/// ningun juego. Del Guardian a quien la mando.</summary>
public sealed record MsjIncursionRechaza(IdSesion Sesion, uint SeqCliente, uint Turno, MotivoRechazoIncursion Motivo, string Detalle)
    : IMensaje<MsjIncursionRechaza>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.IncursionRechaza, 1, Canal.Control, "RAID_REJECT");

    public void Escribir(EscritorBinario e)
    {
        e.Sesion(Sesion);
        e.U32(SeqCliente);
        e.U32(Turno);
        e.U8((byte)Motivo);
        e.Cadena(Detalle);
    }

    public static MsjIncursionRechaza Leer(LectorBinario l, ushort version) =>
        new(l.Sesion(), l.U32(), l.U32(), (MotivoRechazoIncursion)l.U8(), l.Cadena());
}

/// <summary>RAID_END.</summary>
public sealed record MsjIncursionFin(IdSesion Sesion, ResultadoIncursion Resultado) : IMensaje<MsjIncursionFin>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.IncursionFin, 1, Canal.Control, "RAID_END");

    public void Escribir(EscritorBinario e)
    {
        e.Sesion(Sesion);
        e.U8((byte)Resultado);
    }

    public static MsjIncursionFin Leer(LectorBinario l, ushort version) => new(l.Sesion(), (ResultadoIncursion)l.U8());
}

/// <summary>
/// SETTLEMENT. Lo que vuelve de una expedicion. Entra por el MISMO orden total que cualquier comando de pueblo
/// (I4): asi un heroe no puede ser tocado a la vez por la liquidacion y por la Abadia.
/// </summary>
public sealed record MsjLiquidacion(IdSesion Sesion, IdLease Lease, IReadOnlyList<DeltaHeroe> Heroes, Botin Botin,
    string IdMision, ResultadoIncursion ResultadoMision) : IMensaje<MsjLiquidacion>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.Liquidacion, 1, Canal.Control, "SETTLEMENT");

    public void Escribir(EscritorBinario e)
    {
        e.Sesion(Sesion);
        e.Lease(Lease);
        e.Lista(Heroes, static (w, h) => h.Escribir(w));
        Botin.Escribir(e);
        e.Cadena(IdMision);
        e.U8((byte)ResultadoMision);
    }

    public static MsjLiquidacion Leer(LectorBinario l, ushort version) =>
        new(l.Sesion(), l.Lease(), l.Lista(DeltaHeroe.Leer, DeltaHeroe.TamMinimo), Botin.Leer(l), l.Cadena(),
            (ResultadoIncursion)l.U8());
}

// GRUPO 0x5 — Blobs. La transferencia es entre VECINOS de la estrella (par <-> Guardian); el Guardian guarda
// lo que recibe y lo vuelve a ofrecer a los demas.

/// <summary>BLOB_OFFER. "Tengo este blob". El id ES su SHA-256.</summary>
/// <param name="TamTrozo">[EXT] Tamano de cada trozo (el ultimo puede ser menor).</param>
/// <param name="Etiqueta">[EXT] Texto para registros ("incursion S1 embarque").</param>
public sealed record MsjBlobOferta(IdBlob Blob, ulong Tam, uint TamTrozo, uint NumTrozos, TipoBlob Tipo, string Etiqueta)
    : IMensaje<MsjBlobOferta>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.BlobOferta, 1, Canal.Control, "BLOB_OFFER");

    public void Escribir(EscritorBinario e)
    {
        e.Blob(Blob);
        e.U64(Tam);
        e.U32(TamTrozo);
        e.U32(NumTrozos);
        e.U8((byte)Tipo);
        e.Cadena(Etiqueta);
    }

    public static MsjBlobOferta Leer(LectorBinario l, ushort version) =>
        new(l.Blob(), l.U64(), l.U32(), l.U32(), (TipoBlob)l.U8(), l.Cadena());
}

/// <summary>BLOB_WANT. "Mandame estos trozos". Lista vacia = todos. Es lo que permite REANUDAR: tras un corte
/// se piden solo los que faltan.</summary>
public sealed record MsjBlobQuiero(IdBlob Blob, IReadOnlyList<RangoTrozos> Rangos) : IMensaje<MsjBlobQuiero>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.BlobQuiero, 1, Canal.Control, "BLOB_WANT");

    public void Escribir(EscritorBinario e)
    {
        e.Blob(Blob);
        e.Lista(Rangos, static (w, r) => r.Escribir(w));
    }

    public static MsjBlobQuiero Leer(LectorBinario l, ushort version) =>
        new(l.Blob(), l.Lista(RangoTrozos.Leer, RangoTrozos.TamMinimo));
}

/// <summary>BLOB_CHUNK. Un trozo. Unico mensaje del canal 1.</summary>
public sealed record MsjBlobTrozo(IdBlob Blob, uint Indice, byte[] Datos) : IMensaje<MsjBlobTrozo>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.BlobTrozo, 1, Canal.Blobs, "BLOB_CHUNK");

    public void Escribir(EscritorBinario e)
    {
        e.Blob(Blob);
        e.U32(Indice);
        e.Bloque(Datos);
    }

    public static MsjBlobTrozo Leer(LectorBinario l, ushort version) => new(l.Blob(), l.U32(), l.Bloque());
}

/// <summary>BLOB_DONE. Cierre de una transferencia, en cualquiera de los dos sentidos: el receptor dice
/// <c>Completo</c> o <c>HashIncorrecto</c>; el emisor dice <c>NoDisponible</c> o <c>Cancelado</c>.</summary>
public sealed record MsjBlobFin(IdBlob Blob, ResultadoBlob Resultado, string Detalle) : IMensaje<MsjBlobFin>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.BlobFin, 1, Canal.Control, "BLOB_DONE");

    public void Escribir(EscritorBinario e)
    {
        e.Blob(Blob);
        e.U8((byte)Resultado);
        e.Cadena(Detalle);
    }

    public static MsjBlobFin Leer(LectorBinario l, ushort version) => new(l.Blob(), (ResultadoBlob)l.U8(), l.Cadena());
}

/// <summary>LOAD_BARRIER. Todos paran: empieza una RONDA DE SINCRONIZACION (ARQUITECTURA 3.4). [E3a] El Guardian
/// la manda ANTES de publicar la partida (el blob aun no existe; llega despues por el registro ordenado, entrada
/// PERFIL): desde aqui nadie captura ni aplica nada hasta el RESUME de esa ronda. Los de <c>Recargan</c> instalan la
/// partida que se publique; los demas la dan por instalada sin tocar su juego (ya estaban igual que el Guardian).</summary>
/// <param name="Ronda">Numero de ronda (sube de uno en uno mientras viva el Guardian).</param>
/// <param name="Seq">El ultimo seq ordenado: se reanuda en ese mismo.</param>
public sealed record MsjBarreraCarga(IdSesion Sesion, uint Ronda, MotivoDeSincronizacion Motivo, uint Seq,
    IReadOnlyList<IdJugador> Recargan, string Detalle) : IMensaje<MsjBarreraCarga>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.BarreraCarga, 1, Canal.Control, "LOAD_BARRIER");

    public void Escribir(EscritorBinario e)
    {
        e.Sesion(Sesion);
        e.U32(Ronda);
        e.U8((byte)Motivo);
        e.U32(Seq);
        e.Lista(Recargan, static (w, j) => w.Jugador(j));
        e.Cadena(Detalle);
    }

    public static MsjBarreraCarga Leer(LectorBinario l, ushort version) =>
        new(l.Sesion(), l.U32(), (MotivoDeSincronizacion)l.U8(), l.U32(), l.Lista(static x => x.Jugador(), 2), l.Cadena());
}

/// <summary>LOAD_READY. "Ya lo he cargado" (o no he podido: [EXT] <c>Ok</c> y <c>Detalle</c>).
/// [D1, PROVISIONAL] Con <c>Sesion = Ninguna</c> confirma al Guardian la instalacion del PERFIL de la sesion (no
/// la de una expedicion) y <c>Detalle</c> es <c>"perfil &lt;version&gt; &lt;sha256&gt; &lt;texto&gt;"</c>
/// (DDCoop.Demonio, <c>CoordinadorDePartida</c>).</summary>
public sealed record MsjCargaLista(IdSesion Sesion, IdJugador Jugador, bool Ok, string Detalle) : IMensaje<MsjCargaLista>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.CargaLista, 1, Canal.Control, "LOAD_READY");

    public void Escribir(EscritorBinario e)
    {
        e.Sesion(Sesion);
        e.Jugador(Jugador);
        e.Bool(Ok);
        e.Cadena(Detalle);
    }

    public static MsjCargaLista Leer(LectorBinario l, ushort version) => new(l.Sesion(), l.Jugador(), l.Bool(), l.Cadena());
}

/// <summary>RESUME. Se levanta la barrera o la pausa. Es el mismo mensaje para el RESUME del grupo 0x5 y el
/// del 0x6. [E3a] En una expedicion cierra una ronda de sincronizacion y <c>Tick</c> = (ronda &lt;&lt; 32) | seq en el
/// que se reanuda (<see cref="Componer"/>). El Guardian lo manda SOLO a los que han cargado bien.</summary>
public sealed record MsjReanudar(IdSesion Sesion, ulong Tick) : IMensaje<MsjReanudar>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.Reanudar, 1, Canal.Control, "RESUME");

    public void Escribir(EscritorBinario e)
    {
        e.Sesion(Sesion);
        e.U64(Tick);
    }

    public static MsjReanudar Leer(LectorBinario l, ushort version) => new(l.Sesion(), l.U64());

    /// <summary>[E3a] El RESUME de una ronda de sincronizacion de expedicion.</summary>
    public static MsjReanudar Componer(IdSesion sesion, uint ronda, uint seq) => new(sesion, ((ulong)ronda << 32) | seq);

    /// <summary>[E3a] La ronda que cierra (los 32 bits altos de <c>Tick</c>).</summary>
    public uint RondaDeTick() => (uint)(Tick >> 32);

    /// <summary>[E3a] El seq en el que se reanuda (los 32 bits bajos de <c>Tick</c>).</summary>
    public uint SeqDeTick() => (uint)Tick;
}

// GRUPO 0x6 — Salud.

/// <summary>PEER_LOST. El Guardian avisa a todos de que un jugador ha caido.</summary>
public sealed record MsjParCaido(IdJugador Jugador, MotivoCaida Motivo, Termino Termino) : IMensaje<MsjParCaido>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.ParCaido, 1, Canal.Control, "PEER_LOST");

    public void Escribir(EscritorBinario e)
    {
        e.Jugador(Jugador);
        e.U8((byte)Motivo);
        e.Term(Termino);
    }

    public static MsjParCaido Leer(LectorBinario l, ushort version) => new(l.Jugador(), (MotivoCaida)l.U8(), l.Term());
}

/// <summary>HOST_CLAIM. El anfitrion de la expedicion ha caido: "yo tengo aplicado hasta este seq".</summary>
public sealed record MsjAnfitrionReclama(IdSesion Sesion, IdJugador Jugador, uint UltimoSeqAplicado) : IMensaje<MsjAnfitrionReclama>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.AnfitrionReclama, 1, Canal.Control, "HOST_CLAIM");

    public void Escribir(EscritorBinario e)
    {
        e.Sesion(Sesion);
        e.Jugador(Jugador);
        e.U32(UltimoSeqAplicado);
    }

    public static MsjAnfitrionReclama Leer(LectorBinario l, ushort version) => new(l.Sesion(), l.Jugador(), l.U32());
}

/// <summary>HOST_ASSIGN. Nuevo anfitrion (el de mayor seq aplicado) y, si hace falta, el blob con el que todos
/// se resincronizan.</summary>
public sealed record MsjAnfitrionAsigna(IdSesion Sesion, IdJugador NuevoAnfitrion, IdBlob? BlobResinc) : IMensaje<MsjAnfitrionAsigna>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.AnfitrionAsigna, 1, Canal.Control, "HOST_ASSIGN");

    public void Escribir(EscritorBinario e)
    {
        e.Sesion(Sesion);
        e.Jugador(NuevoAnfitrion);
        e.BlobOpc(BlobResinc);
    }

    public static MsjAnfitrionAsigna Leer(LectorBinario l, ushort version) => new(l.Sesion(), l.Jugador(), l.BlobOpc());
}

/// <summary>PAUSE. <c>Sesion</c> = la expedicion que se pausa; <c>IdSesion.Ninguna</c> = el pueblo.</summary>
public sealed record MsjPausa(IdSesion Sesion, MotivoPausa Motivo, string Detalle) : IMensaje<MsjPausa>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.Pausa, 1, Canal.Control, "PAUSE");

    public void Escribir(EscritorBinario e)
    {
        e.Sesion(Sesion);
        e.U8((byte)Motivo);
        e.Cadena(Detalle);
    }

    public static MsjPausa Leer(LectorBinario l, ushort version) => new(l.Sesion(), (MotivoPausa)l.U8(), l.Cadena());
}

/// <summary>
/// PLAYER_PAUSED. [EXT, E3a] El juego de un jugador no puede seguir el paso AHORA (esta cargando, parado en una
/// asercion o sin responder) o ya puede (<c>EnPausa</c> false). NO es una desincronizacion: mientras dure, y como
/// mucho <c>PlazoMs</c>, el Guardian no le cuenta el plazo de la barrera; pasado, si. Del jugador al Guardian, que
/// comprueba la autoria y lo difunde a los demas para que lo vean («Esperando a Beto: cargando»).
/// </summary>
public sealed record MsjJugadorEnPausa(IdJugador Jugador, IdSesion Sesion, bool EnPausa, MotivoPausaDeJugador Motivo, uint PlazoMs, string Detalle)
    : IMensaje<MsjJugadorEnPausa>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.JugadorEnPausa, 1, Canal.Control, "PLAYER_PAUSED");

    public void Escribir(EscritorBinario e)
    {
        e.Jugador(Jugador);
        e.Sesion(Sesion);
        e.Bool(EnPausa);
        e.U8((byte)Motivo);
        e.U32(PlazoMs);
        e.Cadena(Detalle);
    }

    public static MsjJugadorEnPausa Leer(LectorBinario l, ushort version) =>
        new(l.Jugador(), l.Sesion(), l.Bool(), (MotivoPausaDeJugador)l.U8(), l.U32(), l.Cadena());
}

/// <summary>El catalogo completo. Cada tipo nuevo se anade AQUI (una prueba del nucleo falla si falta alguno).</summary>
public static class Catalogo
{
    public static RegistroDeMensajes Crear()
    {
        var r = new RegistroDeMensajes();

        // 0x0 Sesion y paridad
        r.Registrar<MsjHola>();
        r.Registrar<MsjManifiestoParidad>();
        r.Registrar<MsjVeredictoParidad>();
        r.Registrar<MsjBienvenida>();
        r.Registrar<MsjRechazo>();
        r.Registrar<MsjLatido>();
        r.Registrar<MsjAnuncioGuardian>();
        r.Registrar<MsjVotoGuardian>();
        r.Registrar<MsjDirectorio>();
        r.Registrar<MsjAdios>();
        r.Registrar<MsjDiarioReplica>();
        r.Registrar<MsjDiarioAcuse>();
        r.Registrar<MsjDiarioPide>();
        r.Registrar<MsjDiarioInstantanea>();

        // 0x1 Presencia y plantel
        r.Registrar<MsjPresencia>();
        r.Registrar<MsjInstantaneaPlantel>();
        r.Registrar<MsjReservaPide>();
        r.Registrar<MsjReservaConcede>();
        r.Registrar<MsjReservaDeniega>();
        r.Registrar<MsjReservaRenueva>();
        r.Registrar<MsjReservaLibera>();

        // 0x2 Pueblo
        r.Registrar<MsjLeasePuebloPide>();
        r.Registrar<MsjLeasePuebloConcede>();
        r.Registrar<MsjLeasePuebloDeniega>();
        r.Registrar<MsjDepositoPide>();
        r.Registrar<MsjDepositoConcede>();
        r.Registrar<MsjDepositoLibera>();
        r.Registrar<MsjPuebloIntento>();
        r.Registrar<MsjPuebloConfirma>();
        r.Registrar<MsjPuebloRechaza>();
        r.Registrar<MsjPuebloHuella>();
        r.Registrar<MsjPuebloPuntoControl>();
        r.Registrar<MsjSemanaPropone>();
        r.Registrar<MsjSemanaVota>();
        r.Registrar<MsjSemanaConfirma>();
        r.Registrar<MsjLeasePuebloRenueva>();
        r.Registrar<MsjLeasePuebloLibera>();
        r.Registrar<MsjDepositoDeniega>();

        // 0x3 Expedicion y reparto
        r.Registrar<MsjExpedCrea>();
        r.Registrar<MsjExpedLista>();
        r.Registrar<MsjExpedOfertaUnion>();
        r.Registrar<MsjExpedPideUnion>();
        r.Registrar<MsjExpedConcedeUnion>();
        r.Registrar<MsjExpedDeniegaUnion>();
        r.Registrar<MsjExpedIgnora>();
        r.Registrar<MsjPropiedadFija>();
        r.Registrar<MsjListo>();
        r.Registrar<MsjEmbarqueConfirma>();

        // 0x4 Incursion y combate
        r.Registrar<MsjTurnoConcede>();
        r.Registrar<MsjIncursionIntento>();
        r.Registrar<MsjIncursionConfirma>();
        r.Registrar<MsjMonstruoConfirma>();
        r.Registrar<MsjTestigoFija>();
        r.Registrar<MsjIncursionBarrera>();
        r.Registrar<MsjIncursionDesinc>();
        r.Registrar<MsjIncursionFin>();
        r.Registrar<MsjLiquidacion>();
        r.Registrar<MsjIncursionRechaza>();
        r.Registrar<MsjMazmorraConcede>();

        // 0x5 Blobs
        r.Registrar<MsjBlobOferta>();
        r.Registrar<MsjBlobQuiero>();
        r.Registrar<MsjBlobTrozo>();
        r.Registrar<MsjBlobFin>();
        r.Registrar<MsjBarreraCarga>();
        r.Registrar<MsjCargaLista>();
        r.Registrar<MsjReanudar>();

        // 0x6 Salud
        r.Registrar<MsjParCaido>();
        r.Registrar<MsjAnfitrionReclama>();
        r.Registrar<MsjAnfitrionAsigna>();
        r.Registrar<MsjPausa>();
        r.Registrar<MsjJugadorEnPausa>();

        return r;
    }
}
