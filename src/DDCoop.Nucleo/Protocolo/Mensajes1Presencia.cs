namespace DDCoop.Nucleo.Protocolo;

// GRUPO 0x1 — Presencia y plantel.
// REGLA DE AUTORIA (vale para todos los grupos): el campo `Jugador` de un mensaje NUNCA se cree. Quien lo
// recibe compara con el jugador de la conexion por la que llego (lo da la capa de sesion) y descarta el
// mensaje si no coincide. El unico que puede hablar "en nombre de otro" es el Guardian al difundir.

/// <summary>
/// PRESENCE. Donde esta un jugador. Cada demonio manda la suya al Guardian cuando cambia; el Guardian la
/// difunde a los demas. Es el indicador "EN MAZMORRA" (regla 5 de ARQUITECTURA 3.2: existe desde el dia uno).
/// </summary>
/// <param name="Sesion">Expedicion en la que esta, si esta en alguna.</param>
/// <param name="HeroesPropios">Heroes que maneja en esa expedicion.</param>
/// <param name="DesdeUtcMs">Desde cuando esta en ese estado (reloj de pared UTC en ms; solo para ensenar).</param>
public sealed record MsjPresencia(IdJugador Jugador, EstadoJugador Estado, IdSesion? Sesion,
    IReadOnlyList<UidHeroe> HeroesPropios, long DesdeUtcMs) : IMensaje<MsjPresencia>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.Presencia, 1, Canal.Control, "PRESENCE");

    public void Escribir(EscritorBinario e)
    {
        e.Jugador(Jugador);
        e.U8((byte)Estado);
        e.SesionOpc(Sesion);
        e.Lista(HeroesPropios, static (w, h) => w.Heroe(h));
        e.I64(DesdeUtcMs);
    }

    public static MsjPresencia Leer(LectorBinario l, ushort version) =>
        new(l.Jugador(), (EstadoJugador)l.U8(), l.SesionOpc(), l.Lista(static x => x.Heroe(), 4), l.I64());
}

/// <summary>
/// ROSTER_SNAPSHOT. El libro de reservas entero: un registro por heroe. Lo difunde el Guardian tras cada
/// cambio (y al admitir a alguien). El receptor comprueba I1 (cada uid una sola vez): si falla, es un fallo
/// DURO que nunca se autorresuelve.
/// </summary>
/// <param name="Seq">Contador de cambios del libro: sube de uno en uno. Una instantanea con seq menor que la
/// que ya se tiene se ignora.</param>
public sealed record MsjInstantaneaPlantel(ulong Seq, IReadOnlyList<EntradaPlantel> Entradas) : IMensaje<MsjInstantaneaPlantel>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.InstantaneaPlantel, 1, Canal.Control, "ROSTER_SNAPSHOT");

    public void Escribir(EscritorBinario e)
    {
        e.U64(Seq);
        e.Lista(Entradas, static (w, x) => x.Escribir(w));
    }

    public static MsjInstantaneaPlantel Leer(LectorBinario l, ushort version) =>
        new(l.U64(), l.Lista(EntradaPlantel.Leer, EntradaPlantel.TamMinimo));
}

/// <summary>
/// RESERVE_REQ. "Quiero estos heroes (y estas baratijas del fondo comun) para la expedicion S". Todo o nada.
/// </summary>
/// <param name="Baratijas">Baratijas del FONDO que se quieren llevar, por id y cantidad (las ya equipadas viajan
/// con su heroe sin pedirlas).</param>
public sealed record MsjReservaPide(IdPeticion Peticion, IdSesion Sesion, IReadOnlyList<UidHeroe> Heroes,
    IReadOnlyList<RefBaratija> Baratijas) : IMensaje<MsjReservaPide>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.ReservaPide, 1, Canal.Control, "RESERVE_REQ");

    public void Escribir(EscritorBinario e)
    {
        e.Peticion(Peticion);
        e.Sesion(Sesion);
        e.Lista(Heroes, static (w, h) => w.Heroe(h));
        e.Lista(Baratijas, static (w, b) => b.Escribir(w));
    }

    public static MsjReservaPide Leer(LectorBinario l, ushort version) =>
        new(l.Peticion(), l.Sesion(), l.Lista(static x => x.Heroe(), 4), l.Lista(RefBaratija.Leer, RefBaratija.TamMinimo));
}

/// <summary>RESERVE_GRANT.</summary>
/// <param name="ExpiraEnMs">Cuanto dura sin renovar, en ms DESDE que se recibe (duracion, no hora: los relojes
/// de dos maquinas no se comparan).</param>
public sealed record MsjReservaConcede(IdPeticion Peticion, IdLease Lease, uint ExpiraEnMs) : IMensaje<MsjReservaConcede>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.ReservaConcede, 1, Canal.Control, "RESERVE_GRANT");

    public void Escribir(EscritorBinario e)
    {
        e.Peticion(Peticion);
        e.Lease(Lease);
        e.U32(ExpiraEnMs);
    }

    public static MsjReservaConcede Leer(LectorBinario l, ushort version) => new(l.Peticion(), l.Lease(), l.U32());
}

/// <summary>RESERVE_DENY. Lleva la peticion a la que contesta ([EXT]: el catalogo solo traia los conflictos).</summary>
public sealed record MsjReservaDeniega(IdPeticion Peticion, IReadOnlyList<ConflictoReserva> Conflictos) : IMensaje<MsjReservaDeniega>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.ReservaDeniega, 1, Canal.Control, "RESERVE_DENY");

    public void Escribir(EscritorBinario e)
    {
        e.Peticion(Peticion);
        e.Lista(Conflictos, static (w, c) => c.Escribir(w));
    }

    public static MsjReservaDeniega Leer(LectorBinario l, ushort version) =>
        new(l.Peticion(), l.Lista(ConflictoReserva.Leer, ConflictoReserva.TamMinimo));
}

/// <summary>RESERVE_RENEW. Latido de la reserva: sin el, expira. No tiene respuesta.</summary>
public sealed record MsjReservaRenueva(IdLease Lease) : IMensaje<MsjReservaRenueva>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.ReservaRenueva, 1, Canal.Control, "RESERVE_RENEW");
    public void Escribir(EscritorBinario e) => e.Lease(Lease);
    public static MsjReservaRenueva Leer(LectorBinario l, ushort version) => new(l.Lease());
}

/// <summary>RESERVE_RELEASE. Del cliente al Guardian (suelto la reserva) o del Guardian al cliente (te la
/// quito: expiro, cayo tu enlace...).</summary>
public sealed record MsjReservaLibera(IdLease Lease, MotivoLiberacion Motivo) : IMensaje<MsjReservaLibera>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.ReservaLibera, 1, Canal.Control, "RESERVE_RELEASE");

    public void Escribir(EscritorBinario e)
    {
        e.Lease(Lease);
        e.U8((byte)Motivo);
    }

    public static MsjReservaLibera Leer(LectorBinario l, ushort version) => new(l.Lease(), (MotivoLiberacion)l.U8());
}
