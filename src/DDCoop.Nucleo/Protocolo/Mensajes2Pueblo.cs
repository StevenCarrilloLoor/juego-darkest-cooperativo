namespace DDCoop.Nucleo.Protocolo;

// GRUPO 0x2 — Pueblo (orden total, replicacion de EFECTOS: ARQUITECTURA 3.7). Los mensajes existen y se
// codifican desde el dia uno; su uso real llega con la Fase 8. En la Fase 3 solo se ejercitan los leases y los
// depositos contra el libro de reservas.

/// <summary>
/// TOWN_LEASE_REQ. Pide en exclusiva un objeto del pueblo.
/// </summary>
/// <param name="Objeto"><c>hero:&lt;uid&gt;</c> | <c>building:&lt;id&gt;</c> | <c>slot:&lt;building&gt;:&lt;n&gt;</c> |
/// <c>coach:&lt;i&gt;</c> | <c>upgrade:&lt;id&gt;</c>. La gramatica la valida el libro de reservas.</param>
public sealed record MsjLeasePuebloPide(IdPeticion Peticion, string Objeto) : IMensaje<MsjLeasePuebloPide>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.LeasePuebloPide, 1, Canal.Control, "TOWN_LEASE_REQ");

    public void Escribir(EscritorBinario e)
    {
        e.Peticion(Peticion);
        e.Cadena(Objeto);
    }

    public static MsjLeasePuebloPide Leer(LectorBinario l, ushort version) => new(l.Peticion(), l.Cadena());
}

/// <summary>TOWN_LEASE_GRANT. TTL corto (~20 s), se renueva con actividad.</summary>
public sealed record MsjLeasePuebloConcede(IdPeticion Peticion, string Objeto, IdLease Lease, uint ExpiraEnMs)
    : IMensaje<MsjLeasePuebloConcede>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.LeasePuebloConcede, 1, Canal.Control, "TOWN_LEASE_GRANT");

    public void Escribir(EscritorBinario e)
    {
        e.Peticion(Peticion);
        e.Cadena(Objeto);
        e.Lease(Lease);
        e.U32(ExpiraEnMs);
    }

    public static MsjLeasePuebloConcede Leer(LectorBinario l, ushort version) =>
        new(l.Peticion(), l.Cadena(), l.Lease(), l.U32());
}

/// <summary>TOWN_LEASE_DENY. <c>RetenidoPor</c> = quien lo tiene ("Ana esta usando a Reynauld").</summary>
public sealed record MsjLeasePuebloDeniega(IdPeticion Peticion, string Objeto, IdJugador RetenidoPor,
    MotivoDenegacionLease Motivo) : IMensaje<MsjLeasePuebloDeniega>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.LeasePuebloDeniega, 1, Canal.Control, "TOWN_LEASE_DENY");

    public void Escribir(EscritorBinario e)
    {
        e.Peticion(Peticion);
        e.Cadena(Objeto);
        e.Jugador(RetenidoPor);
        e.U8((byte)Motivo);
    }

    public static MsjLeasePuebloDeniega Leer(LectorBinario l, ushort version) =>
        new(l.Peticion(), l.Cadena(), l.Jugador(), (MotivoDenegacionLease)l.U8());
}

/// <summary>[EXT] Latido de un lease de pueblo.</summary>
public sealed record MsjLeasePuebloRenueva(IdLease Lease) : IMensaje<MsjLeasePuebloRenueva>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.LeasePuebloRenueva, 1, Canal.Control, "TOWN_LEASE_RENEW");
    public void Escribir(EscritorBinario e) => e.Lease(Lease);
    public static MsjLeasePuebloRenueva Leer(LectorBinario l, ushort version) => new(l.Lease());
}

/// <summary>[EXT] Soltar un lease de pueblo (o aviso del Guardian de que se ha perdido).</summary>
public sealed record MsjLeasePuebloLibera(IdLease Lease, MotivoLiberacion Motivo) : IMensaje<MsjLeasePuebloLibera>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.LeasePuebloLibera, 1, Canal.Control, "TOWN_LEASE_RELEASE");

    public void Escribir(EscritorBinario e)
    {
        e.Lease(Lease);
        e.U8((byte)Motivo);
    }

    public static MsjLeasePuebloLibera Leer(LectorBinario l, ushort version) => new(l.Lease(), (MotivoLiberacion)l.U8());
}

/// <summary>ESCROW_REQ. Aparta moneda antes de entrar en una pantalla de gasto. Multi-divisa.</summary>
public sealed record MsjDepositoPide(IdPeticion Peticion, IReadOnlyList<CantidadDivisa> Divisas) : IMensaje<MsjDepositoPide>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.DepositoPide, 1, Canal.Control, "ESCROW_REQ");

    public void Escribir(EscritorBinario e)
    {
        e.Peticion(Peticion);
        e.Lista(Divisas, static (w, d) => d.Escribir(w));
    }

    public static MsjDepositoPide Leer(LectorBinario l, ushort version) =>
        new(l.Peticion(), l.Lista(CantidadDivisa.Leer, CantidadDivisa.TamMinimo));
}

/// <summary>ESCROW_GRANT.</summary>
public sealed record MsjDepositoConcede(IdPeticion Peticion, IdDeposito Deposito, uint ExpiraEnMs) : IMensaje<MsjDepositoConcede>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.DepositoConcede, 1, Canal.Control, "ESCROW_GRANT");

    public void Escribir(EscritorBinario e)
    {
        e.Peticion(Peticion);
        e.Deposito(Deposito);
        e.U32(ExpiraEnMs);
    }

    public static MsjDepositoConcede Leer(LectorBinario l, ushort version) => new(l.Peticion(), l.Deposito(), l.U32());
}

/// <summary>[EXT] No hay fondo disponible para el deposito. <c>Faltan</c> = cuanto falta de cada divisa.</summary>
public sealed record MsjDepositoDeniega(IdPeticion Peticion, IReadOnlyList<CantidadDivisa> Faltan) : IMensaje<MsjDepositoDeniega>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.DepositoDeniega, 1, Canal.Control, "ESCROW_DENY");

    public void Escribir(EscritorBinario e)
    {
        e.Peticion(Peticion);
        e.Lista(Faltan, static (w, d) => d.Escribir(w));
    }

    public static MsjDepositoDeniega Leer(LectorBinario l, ushort version) =>
        new(l.Peticion(), l.Lista(CantidadDivisa.Leer, CantidadDivisa.TamMinimo));
}

/// <summary>ESCROW_RELEASE. Cierra el deposito: <c>GastadoReal</c> se descuenta del fondo y el resto vuelve.</summary>
public sealed record MsjDepositoLibera(IdDeposito Deposito, IReadOnlyList<CantidadDivisa> GastadoReal) : IMensaje<MsjDepositoLibera>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.DepositoLibera, 1, Canal.Control, "ESCROW_RELEASE");

    public void Escribir(EscritorBinario e)
    {
        e.Deposito(Deposito);
        e.Lista(GastadoReal, static (w, d) => d.Escribir(w));
    }

    public static MsjDepositoLibera Leer(LectorBinario l, ushort version) =>
        new(l.Deposito(), l.Lista(CantidadDivisa.Leer, CantidadDivisa.TamMinimo));
}

/// <summary>
/// TOWN_INTENT. El jugador ya hizo la accion en SU juego; manda la intencion con el EFECTO ya resuelto.
/// </summary>
/// <param name="Comando">Clase de comando (cadena estable; el vocabulario se fija en la Fase 8).</param>
/// <param name="Efecto">El efecto resuelto, OPACO para el demonio de la Fase 3.</param>
public sealed record MsjPuebloIntento(IdIntento Intento, IdJugador Jugador, string Comando, byte[] Efecto,
    IdDeposito? Deposito, IReadOnlyList<IdLease> Leases) : IMensaje<MsjPuebloIntento>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.PuebloIntento, 1, Canal.Control, "TOWN_INTENT");

    public void Escribir(EscritorBinario e)
    {
        e.Intento(Intento);
        e.Jugador(Jugador);
        e.Cadena(Comando);
        e.Bloque(Efecto);
        e.DepositoOpc(Deposito);
        e.Lista(Leases, static (w, x) => w.Lease(x));
    }

    public static MsjPuebloIntento Leer(LectorBinario l, ushort version) =>
        new(l.Intento(), l.Jugador(), l.Cadena(), l.Bloque(), l.DepositoOpc(), l.Lista(static x => x.Lease(), 8));
}

/// <summary>TOWN_COMMIT. Difusion del Guardian: el efecto, con su lugar en el orden total (<c>SeqPueblo</c>
/// monotono y sin huecos; un hueco es fatal y dispara resincronizacion).</summary>
public sealed record MsjPuebloConfirma(ulong SeqPueblo, IdIntento Intento, IdJugador Jugador, string Comando, byte[] Efecto)
    : IMensaje<MsjPuebloConfirma>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.PuebloConfirma, 1, Canal.Control, "TOWN_COMMIT");

    public void Escribir(EscritorBinario e)
    {
        e.U64(SeqPueblo);
        e.Intento(Intento);
        e.Jugador(Jugador);
        e.Cadena(Comando);
        e.Bloque(Efecto);
    }

    public static MsjPuebloConfirma Leer(LectorBinario l, ushort version) =>
        new(l.U64(), l.Intento(), l.Jugador(), l.Cadena(), l.Bloque());
}

/// <summary>TOWN_REJECT.</summary>
public sealed record MsjPuebloRechaza(IdIntento Intento, MotivoRechazoPueblo Motivo, string Detalle) : IMensaje<MsjPuebloRechaza>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.PuebloRechaza, 1, Canal.Control, "TOWN_REJECT");

    public void Escribir(EscritorBinario e)
    {
        e.Intento(Intento);
        e.U8((byte)Motivo);
        e.Cadena(Detalle);
    }

    public static MsjPuebloRechaza Leer(LectorBinario l, ushort version) =>
        new(l.Intento(), (MotivoRechazoPueblo)l.U8(), l.Cadena());
}

/// <summary>TOWN_HASH. Cada cliente, cada N commits: hash de 64 bits de su estado de pueblo en ese seq.</summary>
public sealed record MsjPuebloHuella(ulong SeqPueblo, ulong Hash) : IMensaje<MsjPuebloHuella>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.PuebloHuella, 1, Canal.Control, "TOWN_HASH");

    public void Escribir(EscritorBinario e)
    {
        e.U64(SeqPueblo);
        e.U64(Hash);
    }

    public static MsjPuebloHuella Leer(LectorBinario l, ushort version) => new(l.U64(), l.U64());
}

/// <summary>TOWN_CHECKPOINT. El estado del pueblo en <c>SeqPueblo</c> es el blob indicado.</summary>
public sealed record MsjPuebloPuntoControl(ulong SeqPueblo, IdBlob Blob, ulong Tam) : IMensaje<MsjPuebloPuntoControl>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.PuebloPuntoControl, 1, Canal.Control, "TOWN_CHECKPOINT");

    public void Escribir(EscritorBinario e)
    {
        e.U64(SeqPueblo);
        e.Blob(Blob);
        e.U64(Tam);
    }

    public static MsjPuebloPuntoControl Leer(LectorBinario l, ushort version) => new(l.U64(), l.Blob(), l.U64());
}

/// <summary>WEEK_PROPOSE. Alguien quiere avanzar la semana. Abre una barrera: solo prospera con cero leases
/// vivos y cero expediciones en vuelo.</summary>
public sealed record MsjSemanaPropone(IdPeticion Propuesta, IdJugador Jugador) : IMensaje<MsjSemanaPropone>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.SemanaPropone, 1, Canal.Control, "WEEK_PROPOSE");

    public void Escribir(EscritorBinario e)
    {
        e.Peticion(Propuesta);
        e.Jugador(Jugador);
    }

    public static MsjSemanaPropone Leer(LectorBinario l, ushort version) => new(l.Peticion(), l.Jugador());
}

/// <summary>WEEK_VOTE.</summary>
public sealed record MsjSemanaVota(IdPeticion Propuesta, IdJugador Jugador, bool AFavor) : IMensaje<MsjSemanaVota>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.SemanaVota, 1, Canal.Control, "WEEK_VOTE");

    public void Escribir(EscritorBinario e)
    {
        e.Peticion(Propuesta);
        e.Jugador(Jugador);
        e.Bool(AFavor);
    }

    public static MsjSemanaVota Leer(LectorBinario l, ushort version) => new(l.Peticion(), l.Jugador(), l.Bool());
}

/// <summary>WEEK_COMMIT. La semana avanzo: el estado nuevo del pueblo es el blob (trasplante de punto de control).</summary>
public sealed record MsjSemanaConfirma(IdPeticion Propuesta, ulong SeqPueblo, IdBlob Blob) : IMensaje<MsjSemanaConfirma>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.SemanaConfirma, 1, Canal.Control, "WEEK_COMMIT");

    public void Escribir(EscritorBinario e)
    {
        e.Peticion(Propuesta);
        e.U64(SeqPueblo);
        e.Blob(Blob);
    }

    public static MsjSemanaConfirma Leer(LectorBinario l, ushort version) => new(l.Peticion(), l.U64(), l.Blob());
}
