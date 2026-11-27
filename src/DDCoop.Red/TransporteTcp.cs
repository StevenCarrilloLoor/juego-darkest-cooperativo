using System.Net;
using System.Net.Sockets;

namespace DDCoop.Red;

/// <summary>
/// Transporte TCP real: implementa <see cref="ITransporte"/> con sockets de la BCL. Diseno y decisiones:
/// docs\DISENO-DEMONIO.md, seccion «Red». El comportamiento observable es el del doble
/// <c>DDCoop.Nucleo.Dobles.TransporteEnMemoria</c> (mismas garantias de <see cref="IOyenteDeTransporte"/>): las
/// pruebas de la sesion corren contra el doble y la integracion contra esta clase.
///
/// HILOS. Todo el ESTADO (conexiones, colas, seq, latido, desentramado) se toca solo en el hilo del bucle. Los
/// hilos de E/S hacen tres cosas y nada mas: aceptar, leer bytes y escribir bytes; el resultado lo PUBLICAN en el
/// bucle. La lectura espera a que el bucle procese cada pedazo antes de leer el siguiente (un pedazo pendiente
/// por conexion como mucho): si el demonio va lento, es TCP quien frena al par.
///
/// SEQ DE TRAMA. Se asigna AL ESCRIBIR en el cable, no al encolar: la cola de salida tiene prioridad por canal
/// (0 antes que 1 antes que 2) y por tanto reordena; el receptor exige anterior + 1 sea cual sea el canal.
/// </summary>
public sealed class TransporteTcp : ITransporte
{
    private const string Comp = "red";

    /// <summary>Bytes de tramas que se juntan como mucho en una escritura (dos trozos de blob): entre escritura y
    /// escritura se cuelan los mensajes de control que hayan llegado a la cola.</summary>
    private const int TamLote = 64 * 1024;

    private enum EstadoConexion : byte
    {
        /// <summary>Saliente que aun no ha conectado. Invisible para <c>Enviar</c>, <c>Info</c> y <c>Conexiones</c>.</summary>
        Conectando,
        Abierta,

        /// <summary>Cerrada por este lado y ya avisada al oyente: solo queda vaciar la cola de salida, mandar el
        /// FIN y esperar el del par (o el plazo de cierre).</summary>
        Cerrando,
        Cerrada,
    }

    private sealed class Conexion(IdConexion id, SentidoConexion sentido, PuntoFinal remoto, LimitesProtocolo limites)
    {
        public IdConexion Id { get; } = id;
        public SentidoConexion Sentido { get; } = sentido;
        public PuntoFinal Remoto { get; } = remoto;
        public EstadoConexion Estado = EstadoConexion.Conectando;
        public Socket? Socket;

        // --- E/S (lo unico que comparten el bucle y los hilos de E/S) ---
        public readonly CancellationTokenSource Cancelacion = new();
        public readonly SemaphoreSlim Turno = new(0);
        public volatile bool SoloVaciar;
        public Task TareaDeLectura = Task.CompletedTask;
        public Task TareaDeEscritura = Task.CompletedTask;

        // --- solo el bucle ---
        public readonly Desentramador Desentramador = new(limites);
        public readonly Queue<Trama>[] Colas = [new(), new(), new()];
        public int TramasEnCola;
        public long BytesEnCola;
        public bool EscrituraEnCurso;
        public bool EnvioApagado;
        public uint SeqSalida;
        public uint SeqEntrada;
        public long AbiertaEnMs;
        public long UltimoRecibidoMs;
        public long UltimoEnviadoMs;
        public ulong TramasEnviadas, TramasRecibidas, BytesEnviados, BytesRecibidos;
        public ITemporizador? Latido;
        public ITemporizador? PlazoDeConexion;
        public ITemporizador? PlazoDeCierre;
        public ulong UltimoTMsDelPar;
        public long UltimoTMsRecibidoEnMs;
        public int RttMs = -1;
    }

    private readonly Dictionary<IdConexion, Conexion> _conexiones = new();
    private readonly HashSet<Conexion> _cerrando = new();
    private readonly List<Task> _vaciados = new();
    private readonly TimeSpan _plazoDeCierre;
    private IOyenteDeTransporte? _oyente;
    private Socket? _escucha;
    private CancellationTokenSource? _cancelacionEscucha;
    private PuntoFinal? _escuchandoEn;
    private long _siguienteConexion;
    private volatile bool _apagado;

    /// <param name="bucle">Bucle del demonio: TODO aviso al oyente se encola aqui; los hilos de E/S no tocan estado.</param>
    /// <param name="mensajes">Catalogo de mensajes (por defecto, el completo).</param>
    /// <param name="plazoDeCierre">Cuanto se espera, tras mandar nuestro FIN, a que el par cierre su lado antes
    /// de soltar el socket a la fuerza. Por defecto 2 s.</param>
    public TransporteTcp(IBucle bucle, IRegistro registro, RegistroDeMensajes? mensajes = null, OpcionesTransporte? opciones = null,
        TimeSpan? plazoDeCierre = null)
    {
        Bucle = bucle;
        Registro = registro;
        Mensajes = mensajes ?? RegistroDeMensajes.Predeterminado;
        Opciones = opciones ?? new OpcionesTransporte();
        _plazoDeCierre = plazoDeCierre ?? TimeSpan.FromSeconds(2);
    }

    internal IBucle Bucle { get; }
    internal IRegistro Registro { get; }
    internal RegistroDeMensajes Mensajes { get; }
    internal OpcionesTransporte Opciones { get; }

    private long Ahora => Bucle.Reloj.AhoraMs;

    private IOyenteDeTransporte Oyente =>
        _oyente ?? throw new InvalidOperationException("Falta llamar a Iniciar(oyente) antes de usar el transporte.");

    public PuntoFinal? EscuchandoEn => _escuchandoEn;

    /// <summary>Conexiones cerradas por este lado que aun estan vaciando su cola o esperando el FIN del par.</summary>
    internal int ConexionesCerrando => _cerrando.Count;

    /// <summary>
    /// Tras <see cref="Dispose"/>: termina cuando todos los sockets han acabado su cierre ordenado (el par ha
    /// leido lo que quedaba y ha cerrado, o ha pasado el plazo de cierre). Quien va a terminar el PROCESO la espera
    /// (con un tope) para no cortar el ultimo mensaje a medio camino. Antes de <c>Dispose</c> ya esta terminada.
    /// </summary>
    public Task CierresPendientes { get; private set; } = Task.CompletedTask;

    public void Iniciar(IOyenteDeTransporte oyente)
    {
        ArgumentNullException.ThrowIfNull(oyente);
        if (_oyente is not null) throw new InvalidOperationException("El transporte ya tiene oyente.");
        _oyente = oyente;
    }

    // -----------------------------------------------------------------------------------------------------
    // Escuchar
    // -----------------------------------------------------------------------------------------------------

    public PuntoFinal Escuchar(PuntoFinal local)
    {
        Bucle.ExigirBucle();
        _ = Oyente;
        if (_apagado) throw new TransporteException("El transporte esta apagado.");
        if (_escucha is not null) throw new TransporteException($"Ya se esta escuchando en {_escuchandoEn}.");
        if (local.Puerto is < 0 or > 65535) throw new TransporteException($"Puerto invalido: {local.Puerto}.");
        if (!IPAddress.TryParse(local.Host, out var ip))
            throw new TransporteException($"Para escuchar hace falta una direccion IP literal (la del adaptador elegido), no «{local.Host}».");
        if (ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.IPv6Any))
            throw new TransporteException(
                $"No se escucha en todas las interfaces ({local.Host}): hay que dar la direccion de UN adaptador (127.0.0.1, la de ZeroTier...).");

        var socket = new Socket(ip.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
        try
        {
            socket.ExclusiveAddressUse = true;
            socket.Bind(new IPEndPoint(ip, local.Puerto));
            socket.Listen(16);
        }
        catch (Exception ex) when (ex is SocketException or ObjectDisposedException or System.Security.SecurityException)
        {
            socket.Dispose();
            throw new TransporteException($"No se puede escuchar en {local}: {ex.Message}", ex);
        }

        var real = new PuntoFinal(ip.ToString(), ((IPEndPoint)socket.LocalEndPoint!).Port);
        _escucha = socket;
        _escuchandoEn = real;
        _cancelacionEscucha = new CancellationTokenSource();
        var ct = _cancelacionEscucha.Token;
        _ = Task.Run(() => AceptarAsync(socket, ct));
        Registro.Info(Comp, "ESCUCHANDO", $"Escuchando en {real}.");
        return real;
    }

    public void DejarDeEscuchar()
    {
        Bucle.ExigirBucle();
        if (_escucha is null) return;
        Registro.Info(Comp, "ESCUCHA_CERRADA", $"Se deja de escuchar en {_escuchandoEn}.");
        SoltarEscucha();
    }

    private void SoltarEscucha()
    {
        try
        {
            _cancelacionEscucha?.Cancel();
            _escucha?.Dispose();
        }
        catch (Exception)
        {
            // Soltar un socket de escucha no puede fallar de forma que importe.
        }

        _escucha = null;
        _escuchandoEn = null;
    }

    private async Task AceptarAsync(Socket escucha, CancellationToken ct)
    {
        var fallosSeguidos = 0;
        while (!ct.IsCancellationRequested)
        {
            Socket socket;
            try
            {
                socket = await escucha.AcceptAsync(ct).ConfigureAwait(false);
                fallosSeguidos = 0;
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (ObjectDisposedException)
            {
                return;
            }
            catch (SocketException ex)
            {
                // Una conexion abortada antes de aceptarla no es motivo para dejar de escuchar; un socket de
                // escucha roto de verdad, si.
                if (ct.IsCancellationRequested) return;
                if (++fallosSeguidos > 20)
                {
                    Registro.Error(Comp, "ESCUCHA_ROTA", $"Se deja de aceptar conexiones: {ex.Message}");
                    return;
                }

                Registro.Aviso(Comp, "ACEPTAR_FALLO", ex.Message);
                continue;
            }

            Bucle.Encolar(() => AlAceptar(escucha, socket));
        }
    }

    private void AlAceptar(Socket escucha, Socket socket)
    {
        if (_apagado || !ReferenceEquals(_escucha, escucha))
        {
            SoltarSocket(socket);
            return;
        }

        if (_conexiones.Count + _cerrando.Count >= Opciones.MaxConexiones)
        {
            Registro.Aviso(Comp, "CONEXION_RECHAZADA", $"Ya hay {Opciones.MaxConexiones} conexiones: se rechaza una entrante.");
            SoltarSocket(socket);
            return;
        }

        PuntoFinal remoto;
        try
        {
            socket.NoDelay = true;
            var ep = (IPEndPoint)socket.RemoteEndPoint!;
            remoto = new PuntoFinal(ep.Address.ToString(), ep.Port);
        }
        catch (Exception ex) when (ex is SocketException or ObjectDisposedException)
        {
            SoltarSocket(socket);
            return;
        }

        var c = new Conexion(new IdConexion(++_siguienteConexion), SentidoConexion.Entrante, remoto, Opciones.Limites)
        {
            Socket = socket,
        };
        Abrir(c);
    }

    // -----------------------------------------------------------------------------------------------------
    // Conectar
    // -----------------------------------------------------------------------------------------------------

    public IdConexion Conectar(PuntoFinal remoto, TimeSpan plazo)
    {
        Bucle.ExigirBucle();
        var oyente = Oyente;
        var id = new IdConexion(++_siguienteConexion);
        if (_apagado) return id;
        if (_conexiones.Count + _cerrando.Count >= Opciones.MaxConexiones)
        {
            Publicar(() => oyente.AlCerrar(id, MotivoCierre.FalloAlConectar,
                $"No se pudo conectar con {remoto}: ya hay {Opciones.MaxConexiones} conexiones."));
            return id;
        }

        var c = new Conexion(id, SentidoConexion.Saliente, remoto, Opciones.Limites);
        _conexiones[id] = c;
        c.PlazoDeConexion = Bucle.Programar(plazo, () =>
        {
            if (_apagado || c.Estado != EstadoConexion.Conectando) return;
            CerrarConexion(c, MotivoCierre.FalloAlConectar,
                $"No se pudo conectar con {remoto} en {(long)plazo.TotalMilliseconds} ms.");
        });
        var ct = c.Cancelacion.Token;
        _ = Task.Run(() => ConectarAsync(c, remoto, ct));
        return id;
    }

    private async Task ConectarAsync(Conexion c, PuntoFinal remoto, CancellationToken ct)
    {
        Socket? socket = null;
        string? error = null;
        try
        {
            if (!IPAddress.TryParse(remoto.Host, out var ip))
            {
                var direcciones = await Dns.GetHostAddressesAsync(remoto.Host, ct).ConfigureAwait(false);
                ip = direcciones.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork)
                     ?? direcciones.FirstOrDefault()
                     ?? throw new SocketException((int)SocketError.HostNotFound);
            }

            socket = new Socket(ip.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            await socket.ConnectAsync(new IPEndPoint(ip, remoto.Puerto), ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            // Rechazada, inalcanzable, nombre que no resuelve, puerto fuera de rango o cancelada por el plazo.
            error = ex.Message;
            socket?.Dispose();
            socket = null;
        }

        var resultado = socket;
        Bucle.Encolar(() => AlTerminarDeConectar(c, resultado, error));
    }

    private void AlTerminarDeConectar(Conexion c, Socket? socket, string? error)
    {
        if (_apagado || c.Estado != EstadoConexion.Conectando)
        {
            // El plazo vencio, la cerraron o el transporte se apago mientras conectaba: ya se aviso.
            if (socket is not null) SoltarSocket(socket);
            return;
        }

        c.PlazoDeConexion?.Cancelar();
        if (socket is null)
        {
            CerrarConexion(c, MotivoCierre.FalloAlConectar, $"No se pudo conectar con {c.Remoto}: {error}");
            return;
        }

        c.Socket = socket;
        Abrir(c);
    }

    /// <summary>Comun a entrantes y salientes: la conexion pasa a <c>Abierta</c>, empieza a leer y se avisa.</summary>
    private void Abrir(Conexion c)
    {
        var ahora = Ahora;
        c.Estado = EstadoConexion.Abierta;
        c.AbiertaEnMs = ahora;
        c.UltimoRecibidoMs = ahora;
        _conexiones[c.Id] = c;
        var socket = c.Socket!;
        c.TareaDeLectura = Task.Run(() => LeerAsync(c, socket));
        Registro.Traza(Comp, "CONEXION_ABIERTA", $"{c.Id} {c.Sentido} con {c.Remoto}.");
        Oyente.AlAbrir(c.Id, c.Sentido, c.Remoto);
    }

    // -----------------------------------------------------------------------------------------------------
    // Lectura
    // -----------------------------------------------------------------------------------------------------

    private async Task LeerAsync(Conexion c, Socket socket)
    {
        var bufer = new byte[Math.Max(1024, Opciones.TamBuferLectura)];
        var ct = c.Cancelacion.Token;
        string? error = null;
        try
        {
            while (true)
            {
                var n = await socket.ReceiveAsync(bufer.AsMemory(), SocketFlags.None, ct).ConfigureAwait(false);
                if (n == 0) break;
                if (c.SoloVaciar) continue; // apagado: se lee y se tira hasta que el par cierre
                var pedazo = bufer.AsSpan(0, n).ToArray();
                Bucle.Encolar(() => AlLlegarBytes(c, pedazo));
                await c.Turno.WaitAsync(ct).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            return; // la cerro este lado, o vencio el plazo de cierre del apagado
        }
        catch (Exception ex)
        {
            error = ex.Message;
        }

        if (c.SoloVaciar) return; // apagado: el socket lo suelta quien espera esta tarea (VaciarYApagar)
        Bucle.Encolar(() => AlFinDeLectura(c, error));
    }

    private void AlLlegarBytes(Conexion c, byte[] pedazo)
    {
        try
        {
            if (_apagado || c.Estado != EstadoConexion.Abierta) return; // cerrando: lo que llega se tira
            c.BytesRecibidos += (ulong)pedazo.Length;
            c.UltimoRecibidoMs = Ahora;
            c.Desentramador.Agregar(pedazo);
            while (!_apagado && c.Estado == EstadoConexion.Abierta)
            {
                var estado = c.Desentramador.Siguiente(out var trama, out var error);
                if (estado == EstadoLectura.FaltanDatos) break;
                if (estado == EstadoLectura.Error)
                {
                    CerrarConexion(c, MotivoCierre.ErrorDeProtocolo, error.ToString());
                    break;
                }

                ProcesarTrama(c, trama);
            }
        }
        finally
        {
            c.Turno.Release();
        }
    }

    private void ProcesarTrama(Conexion c, in Trama trama)
    {
        if (trama.Seq != c.SeqEntrada + 1)
        {
            CerrarConexion(c, MotivoCierre.ErrorDeProtocolo,
                $"{CodigoErrorProtocolo.SecuenciaInvalida}: llego el seq {trama.Seq} y tocaba el {c.SeqEntrada + 1}.");
            return;
        }

        c.SeqEntrada = trama.Seq;
        c.TramasRecibidas++;

        var r = Mensajes.Decodificar(trama, Opciones.Limites);
        if (!r.Ok)
        {
            if (r.Error.Codigo == CodigoErrorProtocolo.TipoDesconocido)
                Oyente.AlNoEntender(c.Id, (ushort)trama.Tipo, trama.VersionEsquema, trama.Carga.Length);
            else
                CerrarConexion(c, MotivoCierre.ErrorDeProtocolo, r.Error.ToString());
            return;
        }

        if (r.Mensaje is MsjLatido latido)
        {
            var ahora = Ahora;
            c.UltimoTMsDelPar = latido.TMs;
            c.UltimoTMsRecibidoEnMs = ahora;
            if (latido.EcoTMs != 0) c.RttMs = (int)Math.Clamp(ahora - (long)latido.EcoTMs, 0, int.MaxValue);
            return;
        }

        Oyente.AlRecibir(c.Id, r.Mensaje!, new MetadatosTrama(trama.Canal, trama.Seq, trama.VersionEsquema, r.VersionMayor));
    }

    private void AlFinDeLectura(Conexion c, string? error)
    {
        if (_apagado) return;
        switch (c.Estado)
        {
            case EstadoConexion.Abierta:
                if (error is null) CerrarConexion(c, MotivoCierre.Remoto, "El otro lado cerro la conexion.");
                else CerrarConexion(c, MotivoCierre.ErrorDeRed, error);
                break;
            case EstadoConexion.Cerrando:
                Liquidar(c); // el par ya ha cerrado su lado (o se ha roto): no queda nada que esperar
                break;
        }
    }

    // -----------------------------------------------------------------------------------------------------
    // Escritura
    // -----------------------------------------------------------------------------------------------------

    public ResultadoEnvio Enviar(IdConexion conexion, IMensaje mensaje)
    {
        Bucle.ExigirBucle();
        if (_apagado || !_conexiones.TryGetValue(conexion, out var c) || c.Estado != EstadoConexion.Abierta)
            return ResultadoEnvio.ConexionDesconocida;

        Trama trama;
        try
        {
            trama = Mensajes.Entramar(mensaje, 0, Opciones.Limites); // el seq se pone al escribir
        }
        catch (ProtocoloException)
        {
            return ResultadoEnvio.MensajeInvalido;
        }

        var tam = CodecDeTramas.TamMinimoTrama + trama.Carga.Length;
        if (c.TramasEnCola >= Opciones.MaxTramasEnCola || c.BytesEnCola + tam > Opciones.MaxBytesEnCola)
        {
            // Lo cosmetico se tira sin mas; lo demas no se puede perder: el par no lee y la conexion se corta.
            if (trama.Canal != Canal.Cosmetico)
                CerrarConexion(c, MotivoCierre.ColaDesbordada,
                    $"La cola de salida llego a {c.TramasEnCola} tramas y {c.BytesEnCola} bytes: el otro lado no lee.");
            return ResultadoEnvio.ColaLlena;
        }

        c.Colas[(int)trama.Canal].Enqueue(trama);
        c.TramasEnCola++;
        c.BytesEnCola += tam;
        c.UltimoEnviadoMs = Ahora;
        Bombear(c);
        return ResultadoEnvio.Encolado;
    }

    /// <summary>Si no hay una escritura en curso, saca el siguiente lote de la cola y lo manda al socket.</summary>
    private void Bombear(Conexion c)
    {
        if (c.EscrituraEnCurso || c.Socket is null || c.Estado is EstadoConexion.Cerrada or EstadoConexion.Conectando) return;
        if (c.TramasEnCola == 0)
        {
            if (c.Estado == EstadoConexion.Cerrando) ApagarEnvio(c);
            return;
        }

        var lote = ArmarLote(c);
        var socket = c.Socket;
        var ct = c.Cancelacion.Token;
        c.EscrituraEnCurso = true;
        c.TareaDeEscritura = Task.Run(() => EscribirAsync(c, socket, lote, ct));
    }

    /// <summary>Las siguientes tramas por prioridad de canal, ya con su seq, hasta llenar un lote.</summary>
    private byte[] ArmarLote(Conexion c)
    {
        var partes = new List<byte[]>();
        var total = 0;
        while (total < TamLote && c.TramasEnCola > 0)
        {
            var cola = c.Colas[0].Count > 0 ? c.Colas[0] : c.Colas[1].Count > 0 ? c.Colas[1] : c.Colas[2];
            var trama = cola.Dequeue() with { Seq = ++c.SeqSalida };
            var bytes = CodecDeTramas.Codificar(trama, Opciones.Limites);
            c.TramasEnCola--;
            c.BytesEnCola -= bytes.Length;
            c.TramasEnviadas++;
            c.BytesEnviados += (ulong)bytes.Length;
            partes.Add(bytes);
            total += bytes.Length;
        }

        if (partes.Count == 1) return partes[0];
        var lote = new byte[total];
        var pos = 0;
        foreach (var parte in partes)
        {
            parte.CopyTo(lote, pos);
            pos += parte.Length;
        }

        return lote;
    }

    private async Task EscribirAsync(Conexion c, Socket socket, byte[] lote, CancellationToken ct)
    {
        string? error = null;
        try
        {
            var enviados = 0;
            while (enviados < lote.Length)
                enviados += await socket.SendAsync(lote.AsMemory(enviados), SocketFlags.None, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            error = ex.Message;
        }

        Bucle.Encolar(() => AlTerminarEscritura(c, error));
    }

    private void AlTerminarEscritura(Conexion c, string? error)
    {
        c.EscrituraEnCurso = false;
        if (_apagado || c.Estado == EstadoConexion.Cerrada) return;
        if (error is not null)
        {
            if (c.Estado == EstadoConexion.Cerrando) Liquidar(c);
            else CerrarConexion(c, MotivoCierre.ErrorDeRed, "Fallo al escribir: " + error);
            return;
        }

        Bombear(c);
    }

    // -----------------------------------------------------------------------------------------------------
    // Latido
    // -----------------------------------------------------------------------------------------------------

    public void VigilarLatido(IdConexion conexion, TimeSpan intervalo, TimeSpan tiempoSinRecibir)
    {
        Bucle.ExigirBucle();
        if (_apagado || !_conexiones.TryGetValue(conexion, out var c) || c.Estado != EstadoConexion.Abierta) return;
        c.Latido?.Cancelar();
        c.UltimoRecibidoMs = Ahora;
        var intervaloMs = (long)intervalo.TotalMilliseconds;
        var silencioMs = (long)tiempoSinRecibir.TotalMilliseconds;
        c.Latido = Bucle.ProgramarPeriodico(intervalo, () =>
        {
            if (_apagado || c.Estado != EstadoConexion.Abierta) return;
            var ahora = Ahora;
            if (ahora - c.UltimoRecibidoMs >= silencioMs)
            {
                CerrarConexion(c, MotivoCierre.SinLatido, $"Sin recibir nada en {silencioMs} ms.");
                return;
            }

            if (ahora - c.UltimoEnviadoMs >= intervaloMs)
            {
                // Eco = el TMs del par + lo que lo he retenido: asi el par mide ida y vuelta pura (ver MsjLatido).
                // TMs nunca vale 0 (0 significa «aun no he recibido ninguno»).
                var eco = c.UltimoTMsDelPar == 0 ? 0 : c.UltimoTMsDelPar + (ulong)(ahora - c.UltimoTMsRecibidoEnMs);
                Enviar(c.Id, new MsjLatido((ulong)Math.Max(1, ahora), eco));
            }
        });
    }

    // -----------------------------------------------------------------------------------------------------
    // Cierre
    // -----------------------------------------------------------------------------------------------------

    public void Cerrar(IdConexion conexion, string detalle = "")
    {
        Bucle.ExigirBucle();
        if (_apagado || !_conexiones.TryGetValue(conexion, out var c)) return;
        CerrarConexion(c, MotivoCierre.Local, detalle);
    }

    /// <summary>
    /// El unico sitio donde una conexion deja de existir para el oyente: la quita de la tabla y ENCOLA su unico
    /// <c>AlCerrar</c> (nunca dentro de la llamada). Si la cierra este lado estando abierta, el socket sigue vivo
    /// por debajo hasta vaciar la cola (cierre ordenado); en cualquier otro caso se suelta en el acto.
    /// </summary>
    private void CerrarConexion(Conexion c, MotivoCierre motivo, string detalle)
    {
        if (c.Estado is EstadoConexion.Cerrando or EstadoConexion.Cerrada) return;
        var estabaAbierta = c.Estado == EstadoConexion.Abierta;
        c.Latido?.Cancelar();
        c.PlazoDeConexion?.Cancelar();
        _conexiones.Remove(c.Id);
        Registro.Traza(Comp, "CONEXION_CERRADA", $"{c.Id} {motivo}: {detalle}");

        var oyente = Oyente;
        var id = c.Id;
        if (motivo == MotivoCierre.Local && estabaAbierta)
        {
            c.Estado = EstadoConexion.Cerrando;
            _cerrando.Add(c);
            Publicar(() => oyente.AlCerrar(id, motivo, detalle));
            Bombear(c);
            return;
        }

        c.Estado = EstadoConexion.Cerrada;
        Soltar(c);
        Publicar(() => oyente.AlCerrar(id, motivo, detalle));
    }

    /// <summary>Cola vacia en una conexion que se esta cerrando: se manda el FIN y se espera el del par.</summary>
    private void ApagarEnvio(Conexion c)
    {
        if (c.EnvioApagado) return;
        c.EnvioApagado = true;
        try
        {
            c.Socket!.Shutdown(SocketShutdown.Send);
        }
        catch (Exception ex) when (ex is SocketException or ObjectDisposedException)
        {
            Liquidar(c);
            return;
        }

        c.PlazoDeCierre = Bucle.Programar(_plazoDeCierre, () => Liquidar(c));
    }

    /// <summary>Fin de una conexion que se estaba cerrando por este lado.</summary>
    private void Liquidar(Conexion c)
    {
        if (c.Estado == EstadoConexion.Cerrada) return;
        c.Estado = EstadoConexion.Cerrada;
        _cerrando.Remove(c);
        c.PlazoDeCierre?.Cancelar();
        Soltar(c);
    }

    private static void Soltar(Conexion c)
    {
        try
        {
            c.Cancelacion.Cancel();
        }
        catch (Exception)
        {
            // Un token ya soltado no importa.
        }

        if (c.Socket is not null) SoltarSocket(c.Socket);
    }

    private static void SoltarSocket(Socket socket)
    {
        try
        {
            socket.Dispose();
        }
        catch (Exception)
        {
            // Soltar un socket no puede fallar de forma que importe.
        }
    }

    private void Publicar(Action aviso) =>
        Bucle.Encolar(() =>
        {
            if (!_apagado) aviso();
        });

    // -----------------------------------------------------------------------------------------------------
    // Consulta y apagado
    // -----------------------------------------------------------------------------------------------------

    public InfoConexion? Info(IdConexion conexion)
    {
        Bucle.ExigirBucle();
        return !_apagado && _conexiones.TryGetValue(conexion, out var c) && c.Estado == EstadoConexion.Abierta ? Describir(c) : null;
    }

    public IReadOnlyList<InfoConexion> Conexiones
    {
        get
        {
            Bucle.ExigirBucle();
            return _apagado ? [] : _conexiones.Values.Where(c => c.Estado == EstadoConexion.Abierta).Select(Describir).ToArray();
        }
    }

    private static InfoConexion Describir(Conexion c) =>
        new(c.Id, c.Sentido, c.Remoto, c.AbiertaEnMs, c.UltimoRecibidoMs, c.RttMs, c.TramasEnviadas, c.TramasRecibidas,
            c.BytesEnviados, c.BytesRecibidos, c.TramasEnCola);

    /// <summary>
    /// Apagado: deja de escuchar y cierra todo. Tras volver no llega ningun aviso mas al oyente. Es un cierre
    /// ORDENADO para los pares: lo que estaba encolado sale (con un tope de tiempo), luego el FIN, y cada socket se
    /// suelta cuando el par cierra su lado o pasa el plazo de cierre (<see cref="CierresPendientes"/>).
    /// Se llama desde el hilo del bucle, o con el bucle ya parado. Se puede llamar sin haber llamado a nada antes.
    /// </summary>
    public void Dispose()
    {
        if (_apagado) return;
        _apagado = true;
        SoltarEscucha();
        foreach (var c in _conexiones.Values.Concat(_cerrando).ToArray())
        {
            c.Latido?.Cancelar();
            c.PlazoDeConexion?.Cancelar();
            c.PlazoDeCierre?.Cancelar();
            if (c.Estado is EstadoConexion.Abierta or EstadoConexion.Cerrando) VaciarYApagar(c);
            else Soltar(c);
            c.Estado = EstadoConexion.Cerrada;
        }

        _conexiones.Clear();
        _cerrando.Clear();
        CierresPendientes = Task.WhenAll(_vaciados.ToArray());
        _vaciados.Clear();
    }

    /// <summary>Cierre ordenado SIN bucle: lo que queda en la cola se escribe aqui mismo (con tope), se manda el
    /// FIN y la tarea de lectura pasa a «leer y tirar» hasta que el par cierre o venza el plazo.</summary>
    private void VaciarYApagar(Conexion c)
    {
        var socket = c.Socket!;
        var tope = (int)Math.Clamp(_plazoDeCierre.TotalMilliseconds, 1, 30_000);
        try
        {
            if (!c.EnvioApagado)
            {
                if (c.TareaDeEscritura.Wait(tope) && c.TramasEnCola > 0)
                {
                    socket.SendTimeout = tope;
                    while (c.TramasEnCola > 0)
                    {
                        var lote = ArmarLote(c);
                        var enviados = 0;
                        while (enviados < lote.Length) enviados += socket.Send(lote, enviados, lote.Length - enviados, SocketFlags.None);
                    }
                }

                c.EnvioApagado = true;
                socket.Shutdown(SocketShutdown.Send);
            }
        }
        catch (Exception)
        {
            // El par ya no esta o no lee: se suelta el socket abajo, cuando venza el plazo.
        }

        c.SoloVaciar = true;
        try
        {
            c.Cancelacion.CancelAfter(tope);
            c.Turno.Release(); // por si la lectura esperaba su turno
        }
        catch (Exception)
        {
            // Token ya soltado: la lectura ya habia terminado.
        }

        // Pase lo que pase con la lectura (el par cerro, error o plazo vencido), al terminar se suelta el socket.
        _vaciados.Add(c.TareaDeLectura.ContinueWith(_ => SoltarSocket(socket), CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default));
    }
}
