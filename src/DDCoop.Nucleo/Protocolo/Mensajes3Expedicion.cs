namespace DDCoop.Nucleo.Protocolo;

// GRUPO 0x3 — Expedicion y reparto (Pantalla de Expedicion, ARQUITECTURA 3.8 y 3.9).
// `Ranura` (0..3) es la ranura LOGICA de la sesion, la que fija EXPED_CREATE y es igual en todas las maquinas.
// No es el indice de ranura del juego (ese es local a cada maquina y no viaja nunca).

/// <summary>EXPED_CREATE. Abre (o redefine mientras esta en FORMANDO) una expedicion con sus 4 ranuras.</summary>
/// <param name="IdMision">Id de contenido de la mision (cadena, nunca indice).</param>
/// <param name="AdmiteUniones">[EXT] Si se puede uno unir con la expedicion ya en curso (modo JOIN).</param>
public sealed record MsjExpedCrea(IdSesion Sesion, IdJugador Anfitrion, string IdMision, string Mazmorra, int Dificultad,
    IReadOnlyList<RanuraExpedicion> Ranuras, PoliticaExpedicion Politica, bool AdmiteUniones) : IMensaje<MsjExpedCrea>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.ExpedCrea, 1, Canal.Control, "EXPED_CREATE");

    public void Escribir(EscritorBinario e)
    {
        e.Sesion(Sesion);
        e.Jugador(Anfitrion);
        e.Cadena(IdMision);
        e.Cadena(Mazmorra);
        e.I32(Dificultad);
        RanuraExpedicion.EscribirCuatro(e, Ranuras);
        e.U8((byte)Politica);
        e.Bool(AdmiteUniones);
    }

    public static MsjExpedCrea Leer(LectorBinario l, ushort version) =>
        new(l.Sesion(), l.Jugador(), l.Cadena(), l.Cadena(), l.I32(), RanuraExpedicion.LeerCuatro(l),
            (PoliticaExpedicion)l.U8(), l.Bool());
}

/// <summary>EXPED_LIST. Todas las expediciones abiertas. El Guardian la difunde cuando cambia y al admitir a
/// alguien: nadie la pide.</summary>
public sealed record MsjExpedLista(IReadOnlyList<ResumenExpedicion> Sesiones) : IMensaje<MsjExpedLista>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.ExpedLista, 1, Canal.Control, "EXPED_LIST");
    public void Escribir(EscritorBinario e) => e.Lista(Sesiones, static (w, s) => s.Escribir(w));

    public static MsjExpedLista Leer(LectorBinario l, ushort version) =>
        new(l.Lista(ResumenExpedicion.Leer, ResumenExpedicion.TamMinimo));
}

/// <summary>EXPED_JOIN_OFFER. "X esta EN MAZMORRA y tiene ranuras libres": la pantalla unirse / ignorar.</summary>
public sealed record MsjExpedOfertaUnion(IdSesion Sesion, IdJugador DeJugador, IReadOnlyList<byte> RanurasLibres)
    : IMensaje<MsjExpedOfertaUnion>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.ExpedOfertaUnion, 1, Canal.Control, "EXPED_JOIN_OFFER");

    public void Escribir(EscritorBinario e)
    {
        e.Sesion(Sesion);
        e.Jugador(DeJugador);
        e.Lista(RanurasLibres, static (w, r) => w.U8(r));
    }

    public static MsjExpedOfertaUnion Leer(LectorBinario l, ushort version) =>
        new(l.Sesion(), l.Jugador(), l.Lista(static x => x.U8()));
}

/// <summary>EXPED_JOIN_REQ. "Me uno y reclamo estas ranuras" (traspaso de propiedad: 3.9-A).</summary>
public sealed record MsjExpedPideUnion(IdSesion Sesion, IdJugador Jugador, IReadOnlyList<byte> Ranuras) : IMensaje<MsjExpedPideUnion>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.ExpedPideUnion, 1, Canal.Control, "EXPED_JOIN_REQ");

    public void Escribir(EscritorBinario e)
    {
        e.Sesion(Sesion);
        e.Jugador(Jugador);
        e.Lista(Ranuras, static (w, r) => w.U8(r));
    }

    public static MsjExpedPideUnion Leer(LectorBinario l, ushort version) =>
        new(l.Sesion(), l.Jugador(), l.Lista(static x => x.U8()));
}

/// <summary>EXPED_JOIN_GRANT. Concedido: carga este blob (alta en curso).</summary>
public sealed record MsjExpedConcedeUnion(IdSesion Sesion, IdJugador Jugador, IdBlob Blob) : IMensaje<MsjExpedConcedeUnion>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.ExpedConcedeUnion, 1, Canal.Control, "EXPED_JOIN_GRANT");

    public void Escribir(EscritorBinario e)
    {
        e.Sesion(Sesion);
        e.Jugador(Jugador);
        e.Blob(Blob);
    }

    public static MsjExpedConcedeUnion Leer(LectorBinario l, ushort version) => new(l.Sesion(), l.Jugador(), l.Blob());
}

/// <summary>EXPED_JOIN_DENY.</summary>
public sealed record MsjExpedDeniegaUnion(IdSesion Sesion, IdJugador Jugador, string Motivo) : IMensaje<MsjExpedDeniegaUnion>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.ExpedDeniegaUnion, 1, Canal.Control, "EXPED_JOIN_DENY");

    public void Escribir(EscritorBinario e)
    {
        e.Sesion(Sesion);
        e.Jugador(Jugador);
        e.Cadena(Motivo);
    }

    public static MsjExpedDeniegaUnion Leer(LectorBinario l, ushort version) => new(l.Sesion(), l.Jugador(), l.Cadena());
}

/// <summary>EXPED_IGNORE. "No me uno": se anota y no se vuelve a preguntar por esa sesion.</summary>
public sealed record MsjExpedIgnora(IdSesion Sesion, IdJugador Jugador) : IMensaje<MsjExpedIgnora>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.ExpedIgnora, 1, Canal.Control, "EXPED_IGNORE");

    public void Escribir(EscritorBinario e)
    {
        e.Sesion(Sesion);
        e.Jugador(Jugador);
    }

    public static MsjExpedIgnora Leer(LectorBinario l, ushort version) => new(l.Sesion(), l.Jugador());
}

/// <summary>OWNERSHIP_SET. Quien maneja un heroe. [E3a] ALINEADO: por <c>UidHeroe</c> (id de plantel), no por
/// ranura (C-4; el reparto de H3' es fijo y por id de plantel). Es la PETICION de un jugador al Guardian
/// («<c>Dueno</c> maneja a <c>Heroe</c>»; <c>IdJugador.Ninguno</c> = sin dueno, lo lleva el Guardian); lo que vale
/// es lo que el Guardian anota en el registro ordenado (maquina <c>MaquinasDelDiario.Expediciones</c>, entrada
/// REPARTO), que es lo que ven todos. En H3' el reparto se fija en la consola del Guardian y este mensaje no lo
/// atiende nadie todavia (H5, App).</summary>
public sealed record MsjPropiedadFija(IdSesion Sesion, UidHeroe Heroe, IdJugador Dueno) : IMensaje<MsjPropiedadFija>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.PropiedadFija, 1, Canal.Control, "OWNERSHIP_SET");

    public void Escribir(EscritorBinario e)
    {
        e.Sesion(Sesion);
        e.Heroe(Heroe);
        e.Jugador(Dueno);
    }

    public static MsjPropiedadFija Leer(LectorBinario l, ushort version) => new(l.Sesion(), l.Heroe(), l.Jugador());
}

/// <summary>READY.</summary>
public sealed record MsjListo(IdSesion Sesion, IdJugador Jugador, bool Listo) : IMensaje<MsjListo>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.Listo, 1, Canal.Control, "READY");

    public void Escribir(EscritorBinario e)
    {
        e.Sesion(Sesion);
        e.Jugador(Jugador);
        e.Bool(Listo);
    }

    public static MsjListo Leer(LectorBinario l, ushort version) => new(l.Sesion(), l.Jugador(), l.Bool());
}

/// <summary>
/// EMBARK_COMMIT. Punto de no retorno del embarque: el conjunto de generadores (C-2; antes «las tres semillas»), la
/// huella de las reglas congeladas (I5) y el blob de incursion que todos cargan. [E3a] Sin usar hasta H4'.
/// </summary>
public sealed record MsjEmbarqueConfirma(IdSesion Sesion, ConjuntoDeAzar Semillas, Huella256 HuellaReglasCongeladas,
    IdBlob Blob, IReadOnlyList<Provision> Provisiones) : IMensaje<MsjEmbarqueConfirma>
{
    public static DescriptorMensaje Descriptor { get; } = new(TipoMensaje.EmbarqueConfirma, 1, Canal.Control, "EMBARK_COMMIT");

    public void Escribir(EscritorBinario e)
    {
        e.Sesion(Sesion);
        e.Azar(Semillas);
        e.Huella(HuellaReglasCongeladas);
        e.Blob(Blob);
        e.Lista(Provisiones, static (w, p) => p.Escribir(w));
    }

    public static MsjEmbarqueConfirma Leer(LectorBinario l, ushort version) =>
        new(l.Sesion(), l.Azar(), l.Huella(), l.Blob(), l.Lista(Provision.Leer, Provision.TamMinimo));
}
