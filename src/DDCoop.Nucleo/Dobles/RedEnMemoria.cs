namespace DDCoop.Nucleo.Dobles;

/// <summary>
/// Una red de mentira para probar la sesion y la integracion SIN sockets y de forma determinista. Cada demonio
/// de la prueba pide su <see cref="TransporteEnMemoria"/> con un nombre de host distinto ("a", "b"...). Todo
/// pasa por el bucle que se le da (normalmente un <see cref="BucleManual"/> compartido): un mensaje enviado se
/// CODIFICA a bytes y se DECODIFICA al entregarlo (ejercita los codecs y nadie comparte instancias), el seq de
/// trama se comprueba, y el latido usa los temporizadores del bucle. Se pueden simular cortes y caidas:
///  - <see cref="Cortar"/>: los dos hosts dejan de verse EN SILENCIO (nadie recibe cierre; las tramas se quedan
///    retenidas como haria TCP). Solo el latido lo descubre. <see cref="Reparar"/> entrega lo retenido.
///  - <see cref="TransporteEnMemoria.SimularCaida"/>: el proceso muere; los pares ven <c>ErrorDeRed</c>.
/// </summary>
public sealed class RedEnMemoria
{
    private readonly Dictionary<string, TransporteEnMemoria> _porHost = new(StringComparer.Ordinal);
    private readonly HashSet<(string, string)> _cortes = new();
    private long _siguienteConexion;
    private int _siguientePuerto = 49152;

    public RedEnMemoria(IBucle bucle, RegistroDeMensajes? registro = null, LimitesProtocolo? limites = null)
    {
        Bucle = bucle;
        Registro = registro ?? RegistroDeMensajes.Predeterminado;
        Limites = limites ?? LimitesProtocolo.PorDefecto;
    }

    public IBucle Bucle { get; }
    public RegistroDeMensajes Registro { get; }
    public LimitesProtocolo Limites { get; }

    /// <summary>Lo que tarda en llegar cada trama y cada aviso (tiempo del bucle). Cero = en la siguiente vuelta.</summary>
    public TimeSpan Retardo { get; set; } = TimeSpan.Zero;

    public long TramasEntregadas { get; internal set; }

    /// <summary>Crea el transporte del host <paramref name="host"/> (nombre unico en esta red).
    /// <paramref name="registro"/> permite que ESE host hable con otro catalogo (simular un binario mas viejo
    /// o mas nuevo): codifica y decodifica con el suyo.</summary>
    public TransporteEnMemoria Crear(string host, RegistroDeMensajes? registro = null)
    {
        var t = new TransporteEnMemoria(this, host, registro ?? Registro);
        if (!_porHost.TryAdd(host, t))
            throw new InvalidOperationException($"Ya hay un transporte con el host '{host}'.");
        return t;
    }

    public void Cortar(string a, string b) => _cortes.Add(Par(a, b));

    public void Reparar(string a, string b)
    {
        if (!_cortes.Remove(Par(a, b))) return;
        if (_porHost.TryGetValue(a, out var ta)) ta.SoltarRetenidas(b);
        if (_porHost.TryGetValue(b, out var tb)) tb.SoltarRetenidas(a);
    }

    public bool EstaCortado(string a, string b) => _cortes.Contains(Par(a, b));

    private static (string, string) Par(string a, string b) => string.CompareOrdinal(a, b) <= 0 ? (a, b) : (b, a);

    internal IdConexion NuevaConexion() => new(++_siguienteConexion);
    internal int PuertoEfimero() => _siguientePuerto++;
    internal TransporteEnMemoria? Buscar(string host) => _porHost.GetValueOrDefault(host);

    internal void Diferir(TimeSpan cuanto, Action accion)
    {
        if (cuanto <= TimeSpan.Zero) Bucle.Encolar(accion);
        else Bucle.Programar(cuanto, accion);
    }

    internal void Entregar(Action accion) => Diferir(Retardo, accion);
}

/// <summary>El <see cref="ITransporte"/> de un host de la <see cref="RedEnMemoria"/>.</summary>
public sealed class TransporteEnMemoria : ITransporte
{
    private sealed class Extremo(TransporteEnMemoria dueno, IdConexion id, SentidoConexion sentido, PuntoFinal remoto)
    {
        public TransporteEnMemoria Dueno { get; } = dueno;
        public IdConexion Id { get; } = id;
        public SentidoConexion Sentido { get; } = sentido;
        public PuntoFinal Remoto { get; } = remoto;
        public Extremo? Par;
        public bool Abierta;
        public bool AperturaAvisada;
        public bool Cerrada;
        public uint SeqSalida;
        public uint SeqEntrada;
        public long AbiertaEnMs;
        public long UltimoRecibidoMs;
        public long UltimoEnviadoMs;
        public ulong TramasEnviadas, TramasRecibidas, BytesEnviados, BytesRecibidos;
        public ITemporizador? Latido;
        public ulong UltimoTMsDelPar;
        public long UltimoTMsRecibidoEnMs;
        public int RttMs = -1;
        public readonly List<byte[]> Retenidas = new();
    }

    private readonly RedEnMemoria _red;
    private readonly Dictionary<IdConexion, Extremo> _conexiones = new();
    private IOyenteDeTransporte? _oyente;
    private int? _puertoEscucha;
    private bool _apagado;

    internal TransporteEnMemoria(RedEnMemoria red, string host, RegistroDeMensajes registro)
    {
        _red = red;
        Host = host;
        Registro = registro;
    }

    public string Host { get; }

    /// <summary>Catalogo con el que ESTE host codifica y decodifica.</summary>
    public RegistroDeMensajes Registro { get; }
    public PuntoFinal? EscuchandoEn => _puertoEscucha is { } p ? new PuntoFinal(Host, p) : null;
    private long Ahora => _red.Bucle.Reloj.AhoraMs;

    private IOyenteDeTransporte Oyente =>
        _oyente ?? throw new InvalidOperationException("Falta llamar a Iniciar(oyente) antes de usar el transporte.");

    public void Iniciar(IOyenteDeTransporte oyente)
    {
        if (_oyente is not null) throw new InvalidOperationException("El transporte ya tiene oyente.");
        _oyente = oyente;
    }

    /// <summary>El host de <paramref name="local"/> se ignora: siempre es el de este transporte.</summary>
    public PuntoFinal Escuchar(PuntoFinal local)
    {
        _ = Oyente;
        if (_apagado) throw new TransporteException("El transporte esta apagado.");
        if (_puertoEscucha is not null) throw new TransporteException($"{Host} ya esta escuchando en el puerto {_puertoEscucha}.");
        _puertoEscucha = local.Puerto == 0 ? _red.PuertoEfimero() : local.Puerto;
        return new PuntoFinal(Host, _puertoEscucha.Value);
    }

    public void DejarDeEscuchar() => _puertoEscucha = null;

    public IdConexion Conectar(PuntoFinal remoto, TimeSpan plazo)
    {
        var oyente = Oyente;
        var id = _red.NuevaConexion();
        var destino = _red.Buscar(remoto.Host);
        var cortado = _red.EstaCortado(Host, remoto.Host);
        if (_apagado || cortado || destino is null || destino._apagado || destino._puertoEscucha != remoto.Puerto)
        {
            // Rechazada en el acto si alguien contesta que no; si no contesta nadie (corte), al agotar el plazo.
            _red.Diferir(cortado ? plazo : _red.Retardo,
                () => oyente.AlCerrar(id, MotivoCierre.FalloAlConectar, $"No se pudo conectar con {remoto}."));
            return id;
        }

        TransporteEnMemoria alla = destino;
        var mio = new Extremo(this, id, SentidoConexion.Saliente, remoto);
        var suyo = new Extremo(alla, _red.NuevaConexion(), SentidoConexion.Entrante, new PuntoFinal(Host, _red.PuertoEfimero()));
        mio.Par = suyo;
        suyo.Par = mio;
        _conexiones[id] = mio;
        _red.Entregar(() =>
        {
            if (mio.Cerrada) return; // se cerro antes de abrir: ya se aviso
            if (alla._apagado || alla._puertoEscucha != remoto.Puerto || _apagado)
            {
                mio.Cerrada = true;
                _conexiones.Remove(id);
                if (!_apagado) oyente.AlCerrar(id, MotivoCierre.FalloAlConectar, $"No se pudo conectar con {remoto}.");
                return;
            }

            var ahora = Ahora;
            alla._conexiones[suyo.Id] = suyo;
            mio.Abierta = suyo.Abierta = true;
            mio.AperturaAvisada = suyo.AperturaAvisada = true;
            mio.AbiertaEnMs = suyo.AbiertaEnMs = ahora;
            mio.UltimoRecibidoMs = suyo.UltimoRecibidoMs = ahora;
            alla.Oyente.AlAbrir(suyo.Id, SentidoConexion.Entrante, suyo.Remoto);
            oyente.AlAbrir(id, SentidoConexion.Saliente, remoto);
        });
        return id;
    }

    public ResultadoEnvio Enviar(IdConexion conexion, IMensaje mensaje)
    {
        if (!_conexiones.TryGetValue(conexion, out var x) || !x.Abierta) return ResultadoEnvio.ConexionDesconocida;
        byte[] trama;
        try
        {
            trama = Registro.CodificarTrama(mensaje, x.SeqSalida + 1, _red.Limites);
        }
        catch (ProtocoloException)
        {
            return ResultadoEnvio.MensajeInvalido;
        }

        x.SeqSalida++;
        x.TramasEnviadas++;
        x.BytesEnviados += (ulong)trama.Length;
        x.UltimoEnviadoMs = Ahora;
        Extremo par = x.Par!;
        if (_red.EstaCortado(Host, par.Dueno.Host))
        {
            x.Retenidas.Add(trama);
            return ResultadoEnvio.Encolado;
        }

        _red.Entregar(() => par.Dueno.Recibir(par, trama));
        return ResultadoEnvio.Encolado;
    }

    internal void SoltarRetenidas(string otroHost)
    {
        foreach (var x in _conexiones.Values.ToArray())
        {
            if (x.Par is null || x.Par.Dueno.Host != otroHost || x.Retenidas.Count == 0) continue;
            Extremo par = x.Par;
            var tramas = x.Retenidas.ToArray();
            x.Retenidas.Clear();
            foreach (var trama in tramas) _red.Entregar(() => par.Dueno.Recibir(par, trama));
        }
    }

    private void Recibir(Extremo x, byte[] bytes)
    {
        if (!x.Abierta || _apagado) return;
        var estado = CodecDeTramas.IntentarLeer(bytes, _red.Limites, out var trama, out _, out var error);
        if (estado != EstadoLectura.Completa)
        {
            CerrarExtremo(x, MotivoCierre.ErrorDeProtocolo, error.ToString(), MotivoCierre.Remoto);
            return;
        }

        if (trama.Seq != x.SeqEntrada + 1)
        {
            CerrarExtremo(x, MotivoCierre.ErrorDeProtocolo,
                $"{CodigoErrorProtocolo.SecuenciaInvalida}: llego el seq {trama.Seq} y tocaba el {x.SeqEntrada + 1}.", MotivoCierre.Remoto);
            return;
        }

        x.SeqEntrada = trama.Seq;
        x.TramasRecibidas++;
        x.BytesRecibidos += (ulong)bytes.Length;
        x.UltimoRecibidoMs = Ahora;
        _red.TramasEntregadas++;

        var r = Registro.Decodificar(trama, _red.Limites);
        if (!r.Ok)
        {
            if (r.Error.Codigo == CodigoErrorProtocolo.TipoDesconocido)
                Oyente.AlNoEntender(x.Id, (ushort)trama.Tipo, trama.VersionEsquema, trama.Carga.Length);
            else
                CerrarExtremo(x, MotivoCierre.ErrorDeProtocolo, r.Error.ToString(), MotivoCierre.Remoto);
            return;
        }

        if (r.Mensaje is MsjLatido latido)
        {
            x.UltimoTMsDelPar = latido.TMs;
            x.UltimoTMsRecibidoEnMs = Ahora;
            if (latido.EcoTMs != 0) x.RttMs = (int)Math.Clamp(Ahora - (long)latido.EcoTMs, 0, int.MaxValue);
            return;
        }

        Oyente.AlRecibir(x.Id, r.Mensaje!, new MetadatosTrama(trama.Canal, trama.Seq, trama.VersionEsquema, r.VersionMayor));
    }

    public void VigilarLatido(IdConexion conexion, TimeSpan intervalo, TimeSpan tiempoSinRecibir)
    {
        if (!_conexiones.TryGetValue(conexion, out var x) || !x.Abierta) return;
        x.Latido?.Cancelar();
        x.UltimoRecibidoMs = Ahora;
        var intervaloMs = (long)intervalo.TotalMilliseconds;
        var silencioMs = (long)tiempoSinRecibir.TotalMilliseconds;
        x.Latido = _red.Bucle.ProgramarPeriodico(intervalo, () =>
        {
            if (!x.Abierta) return;
            var ahora = Ahora;
            if (ahora - x.UltimoRecibidoMs >= silencioMs)
            {
                CerrarExtremo(x, MotivoCierre.SinLatido, $"Sin recibir nada en {silencioMs} ms.", MotivoCierre.Remoto);
                return;
            }

            if (ahora - x.UltimoEnviadoMs >= intervaloMs)
            {
                // Eco = el TMs del par + lo que lo he retenido: asi el par mide ida y vuelta pura (ver MsjLatido).
                var eco = x.UltimoTMsDelPar == 0 ? 0 : x.UltimoTMsDelPar + (ulong)(ahora - x.UltimoTMsRecibidoEnMs);
                Enviar(x.Id, new MsjLatido((ulong)ahora, eco));
            }
        });
    }

    public void Cerrar(IdConexion conexion, string detalle = "")
    {
        if (!_conexiones.TryGetValue(conexion, out var x)) return;
        CerrarExtremo(x, MotivoCierre.Local, detalle, MotivoCierre.Remoto);
    }

    /// <summary>Cierra este extremo, avisa a su oyente (encolado, nunca reentrante) y, si el otro lado es
    /// alcanzable, le hace llegar el cierre DESPUES de lo que ya iba en camino.</summary>
    private void CerrarExtremo(Extremo x, MotivoCierre motivo, string detalle, MotivoCierre motivoParaElPar)
    {
        if (x.Cerrada) return;
        x.Cerrada = true;
        var estabaAbierta = x.Abierta;
        x.Abierta = false;
        x.Latido?.Cancelar();
        _conexiones.Remove(x.Id);

        // El que llamo recibe su AlCerrar aunque no llegara a abrir; el que escuchaba, solo si se le aviso de la apertura.
        if (!_apagado && (x.AperturaAvisada || x.Sentido == SentidoConexion.Saliente))
            _red.Bucle.Encolar(() => Oyente.AlCerrar(x.Id, motivo, detalle));

        if (x.Par is null || !estabaAbierta || _red.EstaCortado(Host, x.Par.Dueno.Host)) return;
        Extremo par = x.Par;
        _red.Entregar(() => par.Dueno.CerrarExtremo(par, motivoParaElPar, "El otro lado cerro la conexion.", MotivoCierre.Remoto));
    }

    public InfoConexion? Info(IdConexion conexion) =>
        _conexiones.TryGetValue(conexion, out var x) && x.Abierta ? Describir(x) : null;

    public IReadOnlyList<InfoConexion> Conexiones => _conexiones.Values.Where(x => x.Abierta).Select(Describir).ToArray();

    private static InfoConexion Describir(Extremo x) =>
        new(x.Id, x.Sentido, x.Remoto, x.AbiertaEnMs, x.UltimoRecibidoMs, x.RttMs, x.TramasEnviadas, x.TramasRecibidas,
            x.BytesEnviados, x.BytesRecibidos, x.Retenidas.Count);

    /// <summary>
    /// El proceso de este host MUERE de golpe: deja de escuchar, sus conexiones desaparecen sin avisar a su propio
    /// oyente (esta muerto) y los pares alcanzables ven <c>ErrorDeRed</c>. No se puede volver a usar.
    /// </summary>
    public void SimularCaida()
    {
        _apagado = true;
        _puertoEscucha = null;
        foreach (var x in _conexiones.Values.ToArray())
        {
            var estabaAbierta = x.Abierta;
            x.Cerrada = true;
            x.Abierta = false;
            x.Latido?.Cancelar();
            if (x.Par is null || !estabaAbierta || _red.EstaCortado(Host, x.Par.Dueno.Host)) continue;
            Extremo par = x.Par;
            _red.Entregar(() => par.Dueno.CerrarExtremo(par, MotivoCierre.ErrorDeRed, "Conexion reiniciada por el otro lado.", MotivoCierre.Remoto));
        }

        _conexiones.Clear();
    }

    /// <summary>Apagado ordenado: como cerrar todas las conexiones, pero sin mas avisos a este oyente.</summary>
    public void Dispose()
    {
        if (_apagado) return;
        _apagado = true;
        _puertoEscucha = null;
        foreach (var x in _conexiones.Values.ToArray())
        {
            var estabaAbierta = x.Abierta;
            x.Cerrada = true;
            x.Abierta = false;
            x.Latido?.Cancelar();
            if (x.Par is null || !estabaAbierta || _red.EstaCortado(Host, x.Par.Dueno.Host)) continue;
            Extremo par = x.Par;
            _red.Entregar(() => par.Dueno.CerrarExtremo(par, MotivoCierre.Remoto, "El otro lado se apago.", MotivoCierre.Remoto));
        }

        _conexiones.Clear();
    }
}
