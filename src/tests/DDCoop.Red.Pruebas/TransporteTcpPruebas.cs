using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using DDCoop.Red;

namespace DDCoop.Red.Pruebas;

/// <summary>
/// El transporte TCP de verdad cumple el contrato de <see cref="ITransporte"/> / <see cref="IOyenteDeTransporte"/>
/// igual que el doble (<c>RedEnMemoriaPruebas</c> del nucleo es la especificacion). SIEMPRE en 127.0.0.1 y con
/// puerto 0 (el sistema elige uno efimero). Casi todas usan un <see cref="BucleManual"/> compartido por los dos
/// extremos: los sockets van por hilos de verdad, pero todo el protocolo se ejecuta al drenar, en el hilo de la
/// prueba, y el reloj (latido, plazos) lo mueve la prueba.
/// </summary>
public class TransporteTcpPruebas
{
    private static readonly TimeSpan Plazo = TimeSpan.FromSeconds(4);
    private static readonly TimeSpan PlazoReal = TimeSpan.FromSeconds(15);
    private static readonly RegistroDeMensajes Catalogo = RegistroDeMensajes.Predeterminado;

    private sealed class Montaje : IDisposable
    {
        public BucleManual Bucle { get; } = new();
        public RegistroEnMemoria Registro { get; }
        public TransporteTcp A { get; }
        public TransporteTcp B { get; }
        public OyenteGrabador OyeA { get; } = new();
        public OyenteGrabador OyeB { get; } = new();
        public PuntoFinal EscuchaB { get; }

        public Montaje(OpcionesTransporte? opciones = null, RegistroDeMensajes? mensajes = null)
        {
            Registro = new RegistroEnMemoria(Bucle.Reloj);
            A = new TransporteTcp(Bucle, Registro, mensajes, opciones, TimeSpan.FromMilliseconds(300));
            B = new TransporteTcp(Bucle, Registro, mensajes, opciones, TimeSpan.FromMilliseconds(300));
            A.Iniciar(OyeA);
            B.Iniciar(OyeB);
            EscuchaB = B.Escuchar(new PuntoFinal("127.0.0.1", 0));
        }

        /// <summary>Drena el bucle hasta que se cumpla la condicion (los sockets van a su ritmo).</summary>
        public void Esperar(Func<bool> condicion, string que)
        {
            if (!Bucle.DrenarHasta(condicion, PlazoReal))
                Assert.Fail($"No ocurrio a tiempo: {que}.{Environment.NewLine}A: {string.Join(" | ", OyeA.Orden)}" +
                            $"{Environment.NewLine}B: {string.Join(" | ", OyeB.Orden)}{Environment.NewLine}{Registro.Volcado()}");
        }

        /// <summary>Deja pasar tiempo REAL drenando, para comprobar que algo NO ocurre.</summary>
        public void Reposar(int ms = 150) => Bucle.DrenarHasta(() => false, TimeSpan.FromMilliseconds(ms));

        /// <summary>Conecta a -> b y devuelve (conexion vista por a, conexion vista por b).</summary>
        public (IdConexion EnA, IdConexion EnB) Conectar()
        {
            var antesA = OyeA.Aperturas.Count;
            var antesB = OyeB.Aperturas.Count;
            var enA = A.Conectar(EscuchaB, Plazo);
            Esperar(() => OyeA.Aperturas.Count == antesA + 1 && OyeB.Aperturas.Count == antesB + 1, "abrir en los dos lados");
            return (enA, OyeB.Aperturas[^1].Conexion);
        }

        public void Dispose()
        {
            A.Dispose();
            B.Dispose();
        }
    }

    /// <summary>Un cliente TCP a pelo, para mandarle al transporte los bytes que la prueba quiera.</summary>
    private sealed class ClienteCrudo : IDisposable
    {
        public Socket Socket { get; }

        public ClienteCrudo(PuntoFinal destino)
        {
            Socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            Socket.Connect(IPAddress.Parse(destino.Host), destino.Puerto);
        }

        public void Mandar(ReadOnlySpan<byte> bytes)
        {
            while (bytes.Length > 0) bytes = bytes[Socket.Send(bytes)..];
        }

        /// <summary>Lee hasta que el otro lado cierre o corte, o pase el plazo. Devuelve lo leido y si se cerro.</summary>
        public (byte[] Leido, bool Cerrada) LeerHastaCierre(int plazoMs)
        {
            var leido = new MemoryStream();
            var bufer = new byte[8192];
            Socket.ReceiveTimeout = plazoMs;
            try
            {
                while (true)
                {
                    var n = Socket.Receive(bufer);
                    if (n == 0) return (leido.ToArray(), true);
                    leido.Write(bufer, 0, n);
                }
            }
            catch (SocketException ex) when (ex.SocketErrorCode == SocketError.TimedOut)
            {
                return (leido.ToArray(), false);
            }
            catch (SocketException)
            {
                return (leido.ToArray(), true); // RST: tambien es un cierre
            }
        }

        /// <summary>Cierre abortivo (RST): lo que ve el otro lado cuando un proceso muere de golpe.</summary>
        public void Reventar()
        {
            Socket.LingerState = new LingerOption(true, 0);
            Socket.Dispose();
        }

        public void Dispose() => Socket.Dispose();
    }

    private static byte[] Trama(IMensaje mensaje, uint seq) => Catalogo.CodificarTrama(mensaje, seq);

    private static byte[] TramaCruda(uint len, byte canal, ushort tipo, ushort version, uint seq, int bytesDeCarga)
    {
        var b = new byte[CodecDeTramas.TamMinimoTrama + bytesDeCarga];
        BinaryPrimitives.WriteUInt32LittleEndian(b, len);
        b[4] = canal;
        BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(5), tipo);
        BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(7), version);
        BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(9), seq);
        return b;
    }

    /// <summary>Espera (con tope) una tarea de cierre desde una prueba sincrona.</summary>
    private static bool Termina(Task tarea) => tarea.Wait(TimeSpan.FromSeconds(5));

    private static int PuertoLibreYCerrado()
    {
        using var s = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        s.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        return ((IPEndPoint)s.LocalEndPoint!).Port;
    }

    // -----------------------------------------------------------------------------------------------------

    [Fact]
    public void Conectar_abre_en_los_dos_lados_y_los_mensajes_llegan_en_orden_con_su_seq()
    {
        using var m = new Montaje();
        Assert.Equal(m.EscuchaB, m.B.EscuchandoEn);
        Assert.Equal("127.0.0.1", m.EscuchaB.Host);
        Assert.InRange(m.EscuchaB.Puerto, 1, 65535);
        Assert.Null(m.A.EscuchandoEn);

        var enA = m.A.Conectar(m.EscuchaB, Plazo);
        Assert.Empty(m.OyeA.Aperturas); // nunca dentro de la llamada
        Assert.Equal(ResultadoEnvio.ConexionDesconocida, m.A.Enviar(enA, new MsjLatido(1, 0))); // aun no esta abierta
        Assert.Null(m.A.Info(enA));
        m.Esperar(() => m.OyeA.Aperturas.Count == 1 && m.OyeB.Aperturas.Count == 1, "abrir");

        var abiertaEnA = Assert.Single(m.OyeA.Aperturas);
        var abiertaEnB = Assert.Single(m.OyeB.Aperturas);
        Assert.Equal(enA, abiertaEnA.Conexion);
        Assert.Equal(SentidoConexion.Saliente, abiertaEnA.Sentido);
        Assert.Equal(SentidoConexion.Entrante, abiertaEnB.Sentido);
        Assert.Equal(m.EscuchaB, abiertaEnA.Remoto);
        Assert.Equal("127.0.0.1", abiertaEnB.Remoto.Host);

        for (var i = 0; i < 5; i++)
            Assert.Equal(ResultadoEnvio.Encolado, m.A.Enviar(enA, new MsjRechazo(MotivoRechazo.Lleno, "n" + i)));
        Assert.Equal(ResultadoEnvio.Encolado, m.B.Enviar(abiertaEnB.Conexion, new MsjAdios(MotivoAdios.Voluntario, "hasta luego")));
        Assert.Empty(m.OyeB.Recibidos);
        m.Esperar(() => m.OyeB.Recibidos.Count == 5 && m.OyeA.Recibidos.Count == 1, "los seis mensajes");

        Assert.Equal(new[] { "n0", "n1", "n2", "n3", "n4" }, m.OyeB.Recibidos.Select(r => ((MsjRechazo)r.Mensaje).Detalle));
        Assert.Equal(new uint[] { 1, 2, 3, 4, 5 }, m.OyeB.Recibidos.Select(r => r.Meta.Seq));
        Assert.All(m.OyeB.Recibidos, r => Assert.Equal(abiertaEnB.Conexion, r.Conexion));
        Assert.Equal(1u, Assert.Single(m.OyeA.Recibidos).Meta.Seq); // cada sentido cuenta por su lado
        Assert.Equal(5ul, m.A.Info(enA)!.TramasEnviadas);
        Assert.Equal(5ul, m.B.Info(abiertaEnB.Conexion)!.TramasRecibidas);
        Assert.Equal(m.A.Info(enA)!.BytesEnviados, m.B.Info(abiertaEnB.Conexion)!.BytesRecibidos);
        Assert.Single(m.A.Conexiones);
        Assert.Single(m.B.Conexiones);
    }

    [Fact]
    public void Cerrar_avisa_una_vez_a_cada_lado_y_lo_enviado_antes_llega_antes_del_cierre()
    {
        using var m = new Montaje();
        var (enA, enB) = m.Conectar();
        m.A.Enviar(enA, new MsjAdios(MotivoAdios.Voluntario, "me voy"));
        m.A.Cerrar(enA, "fin");
        Assert.Empty(m.OyeA.Cierres); // nunca dentro de la llamada
        Assert.Equal(ResultadoEnvio.ConexionDesconocida, m.A.Enviar(enA, new MsjLatido(1, 0)));
        Assert.Empty(m.A.Conexiones);
        m.Esperar(() => m.OyeA.Cierres.Count == 1 && m.OyeB.Cierres.Count == 1, "cierre en los dos lados");

        var cierreA = Assert.Single(m.OyeA.Cierres);
        var cierreB = Assert.Single(m.OyeB.Cierres);
        Assert.Equal((enA, MotivoCierre.Local, "fin"), (cierreA.Conexion, cierreA.Motivo, cierreA.Detalle));
        Assert.Equal((enB, MotivoCierre.Remoto), (cierreB.Conexion, cierreB.Motivo));
        Assert.Equal(new[] { $"abrir {enB} Entrante", $"recibir {enB} BYE", $"cerrar {enB} Remoto" }, m.OyeB.Orden);
        Assert.Empty(m.B.Conexiones);
        m.Esperar(() => m.A.ConexionesCerrando == 0, "el socket de A se suelta al llegar el FIN de B");

        m.A.Cerrar(enA); // cerrar otra vez no hace nada
        m.B.Cerrar(enB);
        m.Reposar();
        Assert.Single(m.OyeA.Cierres);
        Assert.Single(m.OyeB.Cierres);
    }

    [Fact]
    public void Muchos_mensajes_grandes_y_pequenos_llegan_integros_y_en_orden_en_los_dos_sentidos()
    {
        using var m = new Montaje();
        var (enA, enB) = m.Conectar();
        var azar = new Random(20261005);
        var blob = new IdBlob(Huella256.Calcular("blob de prueba"u8));
        var deA = new List<byte[]>();
        var deB = new List<byte[]>();
        for (var ronda = 0; ronda < 20; ronda++)
        {
            for (var i = 0; i < 6; i++)
            {
                // Trozos de 0 a ~200 KB: mayores que el bufer de lectura (64 KB) y que el lote de escritura.
                var datosA = new byte[azar.Next(0, 4) == 0 ? azar.Next(0, 200_000) : azar.Next(0, 3000)];
                azar.NextBytes(datosA);
                deA.Add(datosA);
                Assert.Equal(ResultadoEnvio.Encolado, m.A.Enviar(enA, new MsjBlobTrozo(blob, (uint)deA.Count, datosA)));
                var datosB = new byte[azar.Next(0, 50_000)];
                azar.NextBytes(datosB);
                deB.Add(datosB);
                Assert.Equal(ResultadoEnvio.Encolado, m.B.Enviar(enB, new MsjBlobTrozo(blob, (uint)deB.Count, datosB)));
            }

            m.Bucle.Drenar();
        }

        m.Esperar(() => m.OyeB.Recibidos.Count == deA.Count && m.OyeA.Recibidos.Count == deB.Count, "todos los trozos");
        Comprobar(m.OyeB.Recibidos, deA);
        Comprobar(m.OyeA.Recibidos, deB);
        Assert.Empty(m.OyeA.Cierres);
        Assert.Empty(m.OyeB.Cierres);

        static void Comprobar(IReadOnlyList<OyenteGrabador.Recepcion> recibidos, List<byte[]> enviados)
        {
            for (var i = 0; i < enviados.Count; i++)
            {
                var trozo = Assert.IsType<MsjBlobTrozo>(recibidos[i].Mensaje);
                Assert.Equal((uint)(i + 1), trozo.Indice);
                Assert.Equal((uint)(i + 1), recibidos[i].Meta.Seq);
                Assert.Equal(Canal.Blobs, recibidos[i].Meta.Canal);
                Assert.True(trozo.Datos.AsSpan().SequenceEqual(enviados[i]), $"trozo {i + 1} distinto");
            }
        }
    }

    [Fact]
    public void Una_trama_que_llega_byte_a_byte_se_entrega_entera_y_varias_pegadas_llegan_todas()
    {
        using var m = new Montaje();
        using var crudo = new ClienteCrudo(m.EscuchaB);
        m.Esperar(() => m.OyeB.Aperturas.Count == 1, "abrir");

        // 1) Una trama, de byte en byte: nada llega al oyente hasta el ultimo.
        var primera = Trama(new MsjAdios(MotivoAdios.Voluntario, "de byte en byte: ñ 烈阳"), 1);
        for (var i = 0; i < primera.Length - 1; i++)
        {
            crudo.Mandar(primera.AsSpan(i, 1));
            if (i % 8 == 0) m.Reposar(2);
        }

        m.Reposar(60);
        Assert.Empty(m.OyeB.Recibidos);
        Assert.Empty(m.OyeB.Cierres);
        crudo.Mandar(primera.AsSpan(primera.Length - 1, 1));
        m.Esperar(() => m.OyeB.Recibidos.Count == 1, "la trama partida");
        Assert.Equal("de byte en byte: ñ 烈阳", ((MsjAdios)m.OyeB.Recibidos[0].Mensaje).Detalle);

        // 2) Tres tramas enteras y media cuarta en UNA escritura; luego la otra media.
        var pegadas = new MemoryStream();
        for (uint seq = 2; seq <= 4; seq++) pegadas.Write(Trama(new MsjRechazo(MotivoRechazo.Lleno, "pegada " + seq), seq));
        var quinta = Trama(new MsjRechazo(MotivoRechazo.Lleno, "partida por la cabecera"), 5);
        pegadas.Write(quinta, 0, 6); // se corta EN MEDIO de la cabecera
        crudo.Mandar(pegadas.ToArray());
        m.Esperar(() => m.OyeB.Recibidos.Count == 4, "las tres pegadas");
        m.Reposar(40);
        Assert.Equal(4, m.OyeB.Recibidos.Count);
        crudo.Mandar(quinta.AsSpan(6));
        m.Esperar(() => m.OyeB.Recibidos.Count == 5, "la quinta");

        Assert.Equal(new uint[] { 1, 2, 3, 4, 5 }, m.OyeB.Recibidos.Select(r => r.Meta.Seq));
        Assert.Equal(new[] { "pegada 2", "pegada 3", "pegada 4", "partida por la cabecera" },
            m.OyeB.Recibidos.Skip(1).Select(r => ((MsjRechazo)r.Mensaje).Detalle));
        Assert.Empty(m.OyeB.Cierres);
    }

    public static IEnumerable<object[]> TramasInvalidas()
    {
        var limite = (uint)LimitesProtocolo.PorDefecto.MaxLongitudTrama;
        yield return ["longitud menor que la cabecera", TramaCruda(8, 0, 0x0006, 1, 1, 0), CodigoErrorProtocolo.TramaDemasiadoCorta];
        yield return ["longitud mayor que el limite (con solo 4 bytes)", TramaCruda(limite + 1, 0, 0x0006, 1, 1, 0).AsSpan(0, 4).ToArray(), CodigoErrorProtocolo.TramaDemasiadoGrande];
        yield return ["canal 7", TramaCruda(9, 7, 0x0006, 1, 1, 0), CodigoErrorProtocolo.CanalInvalido];
        yield return ["tipo 0", TramaCruda(9, 0, 0, 1, 1, 0), CodigoErrorProtocolo.TipoInvalido];
        yield return ["schemaVer 0", TramaCruda(9, 0, 0x0006, 0, 1, 0), CodigoErrorProtocolo.VersionInvalida];
        yield return ["seq que no empieza en 1", Catalogo.CodificarTrama(new MsjAdios(MotivoAdios.Voluntario, ""), 2), CodigoErrorProtocolo.SecuenciaInvalida];
        yield return ["mensaje conocido con la carga cortada", TramaCruda(9 + 2, 0, (ushort)TipoMensaje.Adios, 1, 1, 2), CodigoErrorProtocolo.DatosInsuficientes];
        yield return ["mensaje conocido con bytes de sobra", TramaCruda(9 + 4, 0, (ushort)TipoMensaje.Adios, 1, 1, 4), CodigoErrorProtocolo.BasuraAlFinal];
        yield return ["mensaje por el canal que no es el suyo", TramaCruda(9, 1, (ushort)TipoMensaje.Latido, 1, 1, 0), CodigoErrorProtocolo.CanalIncorrecto];
    }

    [Theory]
    [MemberData(nameof(TramasInvalidas))]
    public void Bytes_hostiles_cierran_la_conexion_con_ErrorDeProtocolo_y_nada_mas(string caso, byte[] bytes, CodigoErrorProtocolo codigo)
    {
        using var m = new Montaje();
        using var crudo = new ClienteCrudo(m.EscuchaB);
        m.Esperar(() => m.OyeB.Aperturas.Count == 1, "abrir");
        crudo.Mandar(bytes);
        m.Esperar(() => m.OyeB.Cierres.Count == 1, caso);

        var cierre = Assert.Single(m.OyeB.Cierres);
        Assert.Equal(MotivoCierre.ErrorDeProtocolo, cierre.Motivo);
        Assert.Contains(codigo.ToString(), cierre.Detalle);
        Assert.Empty(m.OyeB.Recibidos);
        Assert.Empty(m.B.Conexiones);
        Assert.True(crudo.LeerHastaCierre(5000).Cerrada, "el otro lado debe ver la conexion cortada");

        // El transporte sigue sirviendo a los demas.
        var (enA, _) = m.Conectar();
        m.A.Enviar(enA, new MsjAdios(MotivoAdios.Voluntario, "sigo vivo"));
        m.Esperar(() => m.OyeB.Recibidos.Count == 1, "mensaje por una conexion nueva");
    }

    [Fact]
    public void Un_tipo_desconocido_no_es_fatal_se_avisa_y_se_sigue()
    {
        using var m = new Montaje();
        using var crudo = new ClienteCrudo(m.EscuchaB);
        m.Esperar(() => m.OyeB.Aperturas.Count == 1, "abrir");
        var enB = m.OyeB.Aperturas[0].Conexion;
        crudo.Mandar(TramaCruda(9 + 5, 0, 0x7F01, 3, 1, 5));
        crudo.Mandar(Trama(new MsjAdios(MotivoAdios.Voluntario, "despues del desconocido"), 2));
        m.Esperar(() => m.OyeB.Recibidos.Count == 1, "el mensaje siguiente");

        var raro = Assert.Single(m.OyeB.NoEntendidos);
        Assert.Equal((enB, (ushort)0x7F01, (ushort)3, 5), (raro.Conexion, raro.Tipo, raro.Version, raro.BytesDeCarga));
        Assert.Equal(new[] { $"abrir {enB} Entrante", $"no-entender {enB} 0x7F01", $"recibir {enB} BYE" }, m.OyeB.Orden);
        Assert.Empty(m.OyeB.Cierres);
    }

    [Fact]
    public void Si_el_otro_proceso_muere_se_ve_ErrorDeRed_y_si_cierra_bien_Remoto()
    {
        using var m = new Montaje();
        var muere = new ClienteCrudo(m.EscuchaB);
        m.Esperar(() => m.OyeB.Aperturas.Count == 1, "abrir 1");
        muere.Reventar();
        m.Esperar(() => m.OyeB.Cierres.Count == 1, "cierre por RST");
        Assert.Equal(MotivoCierre.ErrorDeRed, m.OyeB.Cierres[0].Motivo);

        var educado = new ClienteCrudo(m.EscuchaB);
        m.Esperar(() => m.OyeB.Aperturas.Count == 2, "abrir 2");
        educado.Mandar(Trama(new MsjAdios(MotivoAdios.Voluntario, "adios"), 1));
        educado.Socket.Shutdown(SocketShutdown.Send);
        m.Esperar(() => m.OyeB.Cierres.Count == 2, "cierre ordenado");
        Assert.Equal(MotivoCierre.Remoto, m.OyeB.Cierres[1].Motivo);
        Assert.Single(m.OyeB.Recibidos); // lo mandado antes del FIN llego
        Assert.True(educado.LeerHastaCierre(5000).Cerrada);
        educado.Dispose();
        Assert.Empty(m.B.Conexiones);
    }

    [Fact]
    public void Conectar_a_donde_nadie_escucha_da_FalloAlConectar_sin_AlAbrir()
    {
        using var m = new Montaje();
        var puerto = PuertoLibreYCerrado();

        // a) Lo rechaza el sistema (en Windows tarda ~2 s en decidirlo): el plazo del bucle no llega a vencer.
        var rechazada = m.A.Conectar(new PuntoFinal("127.0.0.1", puerto), TimeSpan.FromMinutes(5));
        m.Esperar(() => m.OyeA.Cierres.Count == 1, "rechazo del sistema");
        Assert.Equal((rechazada, MotivoCierre.FalloAlConectar), (m.OyeA.Cierres[0].Conexion, m.OyeA.Cierres[0].Motivo));

        // b) Vence el plazo (reloj del bucle) antes de que el sistema conteste: un unico aviso, tambien despues.
        var fueraDePlazo = m.A.Conectar(new PuntoFinal("127.0.0.1", puerto), TimeSpan.FromMilliseconds(100));
        m.Bucle.Avanzar(TimeSpan.FromMilliseconds(100));
        Assert.Equal(2, m.OyeA.Cierres.Count);
        Assert.Equal((fueraDePlazo, MotivoCierre.FalloAlConectar), (m.OyeA.Cierres[1].Conexion, m.OyeA.Cierres[1].Motivo));
        m.Reposar(2500);
        Assert.Equal(2, m.OyeA.Cierres.Count);

        // c) Un puerto imposible tampoco lanza: llega como FalloAlConectar.
        m.A.Conectar(new PuntoFinal("127.0.0.1", 70000), Plazo);
        m.Esperar(() => m.OyeA.Cierres.Count == 3, "puerto imposible");
        Assert.All(m.OyeA.Cierres, c => Assert.Equal(MotivoCierre.FalloAlConectar, c.Motivo));
        Assert.Empty(m.OyeA.Aperturas);
        Assert.Empty(m.OyeB.Orden);
        Assert.Empty(m.A.Conexiones);

        // d) Tras DejarDeEscuchar, el que escuchaba ya no acepta.
        m.B.DejarDeEscuchar();
        Assert.Null(m.B.EscuchandoEn);
        m.A.Conectar(m.EscuchaB, TimeSpan.FromMinutes(5));
        m.Esperar(() => m.OyeA.Cierres.Count == 4, "rechazo tras dejar de escuchar");
        Assert.Empty(m.OyeB.Orden);
    }

    [Fact]
    public void Cerrar_mientras_conecta_da_un_unico_AlCerrar_Local_sin_AlAbrir()
    {
        using var m = new Montaje();
        var enA = m.A.Conectar(m.EscuchaB, Plazo);
        m.A.Cerrar(enA, "me arrepiento");
        m.Esperar(() => m.OyeA.Cierres.Count == 1, "cierre local");
        m.Reposar();
        Assert.Empty(m.OyeA.Aperturas);
        var cierre = Assert.Single(m.OyeA.Cierres);
        Assert.Equal((enA, MotivoCierre.Local), (cierre.Conexion, cierre.Motivo));
        Assert.Empty(m.A.Conexiones);
    }

    [Fact]
    public void El_latido_mantiene_viva_la_conexion_sin_llegar_al_oyente_y_mide_el_retardo()
    {
        using var m = new Montaje();
        var (enA, enB) = m.Conectar();
        m.A.VigilarLatido(enA, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5));
        m.B.VigilarLatido(enB, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5));
        Assert.Equal(-1, m.A.Info(enA)!.RttMs);

        for (var segundo = 1; segundo <= 30; segundo++)
        {
            m.Bucle.Avanzar(TimeSpan.FromSeconds(1));
            var esperadas = (ulong)segundo;
            m.Esperar(() => m.A.Info(enA)?.TramasRecibidas == esperadas && m.B.Info(enB)?.TramasRecibidas == esperadas,
                $"latido del segundo {segundo}");
        }

        Assert.Empty(m.OyeA.Cierres);
        Assert.Empty(m.OyeB.Cierres);
        Assert.Empty(m.OyeA.Recibidos); // los HEARTBEAT no se entregan
        Assert.Empty(m.OyeB.Recibidos);
        Assert.Equal(30ul, m.A.Info(enA)!.TramasEnviadas);
        Assert.Equal(0, m.A.Info(enA)!.RttMs); // mismo reloj en los dos lados y entrega inmediata: ida y vuelta 0
        Assert.Equal(0, m.B.Info(enB)!.RttMs);

        // Con trafico propio no hace falta latir: no se manda HEARTBEAT si ya se mando otra cosa en el intervalo.
        m.Bucle.Avanzar(TimeSpan.FromMilliseconds(500));
        m.A.Enviar(enA, new MsjAdios(MotivoAdios.Voluntario, "trafico"));
        m.Bucle.Avanzar(TimeSpan.FromMilliseconds(500));
        m.Esperar(() => m.B.Info(enB)?.TramasRecibidas == 31, "el mensaje propio");
        Assert.Equal(31ul, m.A.Info(enA)!.TramasEnviadas);
    }

    [Fact]
    public void Un_par_mudo_solo_lo_descubre_el_latido()
    {
        using var m = new Montaje();
        using var mudo = new ClienteCrudo(m.EscuchaB);
        m.Esperar(() => m.OyeB.Aperturas.Count == 1, "abrir");
        var enB = m.OyeB.Aperturas[0].Conexion;
        m.B.VigilarLatido(enB, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5));

        m.Bucle.Avanzar(TimeSpan.FromSeconds(4));
        m.Reposar();
        Assert.Empty(m.OyeB.Cierres);
        m.Bucle.Avanzar(TimeSpan.FromSeconds(1));
        m.Esperar(() => m.OyeB.Cierres.Count == 1, "cierre por silencio");
        Assert.Equal((enB, MotivoCierre.SinLatido), (m.OyeB.Cierres[0].Conexion, m.OyeB.Cierres[0].Motivo));

        // El mudo recibio cuatro HEARTBEAT bien formados (seq 1..4) y luego el corte.
        var (leido, cerrada) = mudo.LeerHastaCierre(5000);
        Assert.True(cerrada);
        var d = new Desentramador();
        d.Agregar(leido);
        for (uint seq = 1; seq <= 4; seq++)
        {
            Assert.Equal(EstadoLectura.Completa, d.Siguiente(out var trama, out _));
            Assert.Equal((TipoMensaje.Latido, seq), (trama.Tipo, trama.Seq));
        }

        Assert.Equal(EstadoLectura.FaltanDatos, d.Siguiente(out _, out _));
    }

    [Fact]
    public void El_canal_de_control_adelanta_a_los_trozos_de_blob_y_el_seq_sigue_sin_huecos()
    {
        using var m = new Montaje();
        var (enA, _) = m.Conectar();
        var blob = new IdBlob(Huella256.Calcular("x"u8));
        var trozo = new byte[ConstantesProtocolo.TamTrozoBlob];
        for (uint i = 0; i < 40; i++) Assert.Equal(ResultadoEnvio.Encolado, m.A.Enviar(enA, new MsjBlobTrozo(blob, i, trozo)));
        Assert.Equal(ResultadoEnvio.Encolado, m.A.Enviar(enA, new MsjAdios(MotivoAdios.Voluntario, "urgente")));
        Assert.True(m.A.Info(enA)!.TramasEnCola >= 39);
        m.Esperar(() => m.OyeB.Recibidos.Count == 41, "todo");

        var orden = m.OyeB.Recibidos;
        var posicion = orden.Select((r, i) => (r, i)).Single(x => x.r.Mensaje is MsjAdios).i;
        Assert.InRange(posicion, 0, 2); // solo le adelanta lo que ya estaba escribiendose
        Assert.Equal(Enumerable.Range(1, 41).Select(i => (uint)i), orden.Select(r => r.Meta.Seq));
        Assert.Equal(Enumerable.Range(0, 40).Select(i => (uint)i), orden.Where(r => r.Mensaje is MsjBlobTrozo).Select(r => ((MsjBlobTrozo)r.Mensaje).Indice));
        Assert.Equal(0, m.A.Info(enA)!.TramasEnCola);
    }

    /// <summary>Mensaje del canal cosmetico que solo existe en esta prueba (el catalogo aun no tiene ninguno).</summary>
    private sealed record MsjCosmeticoDePrueba(uint Numero) : IMensaje<MsjCosmeticoDePrueba>
    {
        public static DescriptorMensaje Descriptor { get; } = new((TipoMensaje)0x7E01, 1, Canal.Cosmetico, "COSMETICO_DE_PRUEBA");
        public void Escribir(EscritorBinario e) => e.U32(Numero);
        public static MsjCosmeticoDePrueba Leer(LectorBinario l, ushort version) => new(l.U32());
    }

    [Fact]
    public void Con_la_cola_llena_lo_cosmetico_se_descarta_y_lo_demas_corta_la_conexion()
    {
        var catalogo = DDCoop.Nucleo.Protocolo.Catalogo.Crear();
        catalogo.Registrar<MsjCosmeticoDePrueba>();
        using var m = new Montaje(new OpcionesTransporte { MaxTramasEnCola = 8 }, catalogo);
        using var noLee = new ClienteCrudo(m.EscuchaB);
        m.Esperar(() => m.OyeB.Aperturas.Count == 1, "abrir");
        var enB = m.OyeB.Aperturas[0].Conexion;

        // Sin drenar entre envio y envio: la primera trama se esta escribiendo y las ocho siguientes llenan la cola.
        var blob = new IdBlob(Huella256.Calcular("y"u8));
        var grande = new byte[512 * 1024];
        for (uint i = 0; i < 9; i++) Assert.Equal(ResultadoEnvio.Encolado, m.B.Enviar(enB, new MsjBlobTrozo(blob, i, grande)));
        Assert.Equal(8, m.B.Info(enB)!.TramasEnCola);

        Assert.Equal(ResultadoEnvio.ColaLlena, m.B.Enviar(enB, new MsjCosmeticoDePrueba(1)));
        Assert.NotNull(m.B.Info(enB)); // lo cosmetico se tira y la conexion sigue
        Assert.Equal(ResultadoEnvio.ColaLlena, m.B.Enviar(enB, new MsjAdios(MotivoAdios.Voluntario, "no cabe")));
        Assert.Null(m.B.Info(enB));
        Assert.Equal(ResultadoEnvio.ConexionDesconocida, m.B.Enviar(enB, new MsjAdios(MotivoAdios.Voluntario, "ya no")));
        m.Esperar(() => m.OyeB.Cierres.Count == 1, "cierre por cola desbordada");
        Assert.Equal(MotivoCierre.ColaDesbordada, m.OyeB.Cierres[0].Motivo);
        m.Reposar();
        Assert.Single(m.OyeB.Cierres);
    }

    [Fact]
    public void Un_mensaje_que_no_se_puede_codificar_no_rompe_la_conexion_ni_gasta_seq()
    {
        using var m = new Montaje();
        var (enA, _) = m.Conectar();
        Assert.Equal(ResultadoEnvio.MensajeInvalido, m.A.Enviar(enA, new MsjRechazo(MotivoRechazo.Lleno, null!)));
        Assert.Equal(ResultadoEnvio.MensajeInvalido,
            m.A.Enviar(enA, new MsjBlobTrozo(new IdBlob(Huella256.Vacia), 0, new byte[LimitesProtocolo.PorDefecto.MaxBytesBloque + 1])));
        Assert.Equal(ResultadoEnvio.Encolado, m.A.Enviar(enA, new MsjRechazo(MotivoRechazo.Lleno, "valido")));
        m.Esperar(() => m.OyeB.Recibidos.Count == 1, "el valido");
        Assert.Equal(1u, m.OyeB.Recibidos[0].Meta.Seq);
        Assert.Empty(m.OyeA.Cierres);
    }

    [Fact]
    public void Dispose_cierra_de_forma_ordenada_lo_encolado_llega_y_el_oyente_propio_no_recibe_nada_mas()
    {
        using var m = new Montaje();
        var (enA, enB) = m.Conectar();
        // Poco volumen a proposito: aqui los dos extremos comparten hilo y B no lee mientras A se apaga, asi que
        // todo tiene que caber en los buferes del sistema (el caso grande va en la prueba con bucles de hilo).
        var blob = new IdBlob(Huella256.Calcular("z"u8));
        for (uint i = 0; i < 10; i++) m.A.Enviar(enA, new MsjBlobTrozo(blob, i, new byte[1024]));
        m.A.Enviar(enA, new MsjAdios(MotivoAdios.Apagado, "me apago"));
        m.A.Dispose();
        var ordenDeA = m.OyeA.Orden.Count;

        m.Esperar(() => m.OyeB.Cierres.Count == 1, "cierre visto por B");
        Assert.Equal((enB, MotivoCierre.Remoto), (m.OyeB.Cierres[0].Conexion, m.OyeB.Cierres[0].Motivo));
        Assert.Equal(11, m.OyeB.Recibidos.Count); // los diez trozos y el ADIOS llegaron ANTES del cierre
        Assert.Contains(m.OyeB.Recibidos.Take(2), r => r.Mensaje is MsjAdios); // el de control, delante de lo que no estaba ya escribiendose
        Assert.Equal(Enumerable.Range(1, 11).Select(i => (uint)i), m.OyeB.Recibidos.Select(r => r.Meta.Seq));
        Assert.True(Termina(m.A.CierresPendientes), "el socket de A debe soltarse al cerrar B");

        m.Reposar();
        Assert.Equal(ordenDeA, m.OyeA.Orden.Count); // ni AlCerrar ni nada tras Dispose
        Assert.Empty(m.OyeA.Cierres);
        Assert.Equal(ResultadoEnvio.ConexionDesconocida, m.A.Enviar(enA, new MsjLatido(1, 0)));
        Assert.Empty(m.A.Conexiones);
        Assert.Null(m.A.EscuchandoEn);
        Assert.Throws<TransporteException>(() => m.A.Escuchar(new PuntoFinal("127.0.0.1", 0)));
        m.A.Dispose(); // dos veces no hace nada
    }

    [Fact]
    public void Dispose_del_que_escucha_suelta_el_puerto_y_los_pares_ven_el_cierre()
    {
        using var m = new Montaje();
        var (enA, _) = m.Conectar();
        m.B.Dispose();
        m.Esperar(() => m.OyeA.Cierres.Count == 1, "cierre visto por A");
        Assert.Equal((enA, MotivoCierre.Remoto), (m.OyeA.Cierres[0].Conexion, m.OyeA.Cierres[0].Motivo));
        Assert.Empty(m.OyeB.Cierres);
        Assert.Null(m.B.EscuchandoEn);
        Assert.True(Termina(m.B.CierresPendientes), "el socket de B debe soltarse al cerrar A");

        // El puerto queda libre de verdad: otro transporte puede escuchar en el mismo.
        using var c = new TransporteTcp(m.Bucle, m.Registro);
        c.Iniciar(new OyenteGrabador());
        Assert.Equal(m.EscuchaB, c.Escuchar(m.EscuchaB));
    }

    [Fact]
    public void Escuchar_solo_en_una_direccion_concreta_y_con_el_puerto_libre()
    {
        using var m = new Montaje();
        Assert.Throws<TransporteException>(() => m.A.Escuchar(new PuntoFinal("0.0.0.0", 0)));
        Assert.Throws<TransporteException>(() => m.A.Escuchar(new PuntoFinal("::", 0)));
        Assert.Throws<TransporteException>(() => m.A.Escuchar(new PuntoFinal("localhost", 0)));
        Assert.Throws<TransporteException>(() => m.A.Escuchar(new PuntoFinal("127.0.0.1", 65536)));
        var ocupado = Assert.Throws<TransporteException>(() => m.A.Escuchar(m.EscuchaB));
        Assert.Contains(m.EscuchaB.ToString(), ocupado.Message);
        Assert.Null(m.A.EscuchandoEn);

        var enA = m.A.Escuchar(new PuntoFinal("127.0.0.1", 0));
        Assert.NotEqual(m.EscuchaB.Puerto, enA.Puerto);
        Assert.Throws<TransporteException>(() => m.A.Escuchar(new PuntoFinal("127.0.0.1", 0))); // ya escucha
        m.A.DejarDeEscuchar();
        m.A.DejarDeEscuchar(); // dos veces no hace nada
        Assert.NotNull(m.A.Escuchar(new PuntoFinal("127.0.0.1", 0)).Host);

        using var sinOyente = new TransporteTcp(m.Bucle, m.Registro);
        Assert.Throws<InvalidOperationException>(() => sinOyente.Escuchar(new PuntoFinal("127.0.0.1", 0)));
        Assert.Throws<InvalidOperationException>(() => m.A.Iniciar(new OyenteGrabador())); // el oyente se fija una vez
    }

    [Fact]
    public void Pasado_el_maximo_de_conexiones_las_entrantes_se_rechazan_sin_avisar_al_oyente()
    {
        using var m = new Montaje(new OpcionesTransporte { MaxConexiones = 2 });
        using var uno = new ClienteCrudo(m.EscuchaB);
        using var dos = new ClienteCrudo(m.EscuchaB);
        m.Esperar(() => m.OyeB.Aperturas.Count == 2, "las dos primeras");
        using var tres = new ClienteCrudo(m.EscuchaB);
        m.Esperar(() => m.Registro.Hay("CONEXION_RECHAZADA"), "rechazo de la tercera");
        Assert.True(tres.LeerHastaCierre(5000).Cerrada);
        m.Reposar();
        Assert.Equal(2, m.OyeB.Aperturas.Count);
        Assert.Empty(m.OyeB.Cierres);

        // Al irse una de las dos, vuelve a haber sitio.
        uno.Reventar();
        m.Esperar(() => m.OyeB.Cierres.Count == 1, "cierre de la primera");
        using var cuatro = new ClienteCrudo(m.EscuchaB);
        m.Esperar(() => m.OyeB.Aperturas.Count == 3, "la cuarta entra");
    }

    [Fact]
    public async Task Con_bucles_de_hilo_de_verdad_mil_idas_y_vueltas_llegan_en_orden()
    {
        var registro = new RegistroEnMemoria();
        var fallos = new List<Exception>();
        using var bucleA = new BucleDeHilo(nombre: "prueba-a", alFallar: ex => { lock (fallos) fallos.Add(ex); });
        using var bucleB = new BucleDeHilo(nombre: "prueba-b", alFallar: ex => { lock (fallos) fallos.Add(ex); });
        bucleA.Iniciar();
        bucleB.Iniciar();
        var a = new TransporteTcp(bucleA, registro);
        var b = new TransporteTcp(bucleB, registro);
        var oyeA = new OyenteGrabador();
        var oyeB = new OyenteGrabador();
        const int Total = 1000;
        var listo = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        // B devuelve cada mensaje (desde su bucle, que es donde llega); A cuenta los ecos.
        oyeB.AlRecibirHacer = (conexion, mensaje) => b.Enviar(conexion, mensaje);
        var ecos = 0;
        oyeA.AlRecibirHacer = (_, _) =>
        {
            if (++ecos == Total) listo.TrySetResult();
        };

        var escucha = await bucleB.EncolarAsync(() =>
        {
            b.Iniciar(oyeB);
            return b.Escuchar(new PuntoFinal("127.0.0.1", 0));
        });
        var enA = await bucleA.EncolarAsync(() =>
        {
            a.Iniciar(oyeA);
            return a.Conectar(escucha, Plazo);
        });
        await EsperarAsync(() => oyeA.Aperturas.Count == 1, "abrir");
        Assert.Throws<InvalidOperationException>(() => a.Enviar(enA, new MsjLatido(1, 0))); // fuera del bucle: fallo ruidoso

        for (var i = 0; i < Total; i += 50)
        {
            var desde = i;
            await bucleA.EncolarAsync(() =>
            {
                for (var k = desde; k < desde + 50; k++)
                    Assert.Equal(ResultadoEnvio.Encolado, a.Enviar(enA, new MsjRechazo(MotivoRechazo.Lleno, "ida " + k)));
            });
        }

        Assert.Same(listo.Task, await Task.WhenAny(listo.Task, Task.Delay(PlazoReal)));
        Assert.Equal(Enumerable.Range(0, Total).Select(i => "ida " + i), oyeA.Recibidos.Select(r => ((MsjRechazo)r.Mensaje).Detalle));
        Assert.Equal(Enumerable.Range(1, Total).Select(i => (uint)i), oyeA.Recibidos.Select(r => r.Meta.Seq));

        // Apagado con MUCHO encolado (640 KB de trozos + un ADIOS): B lo recibe todo, y despues el cierre ordenado.
        var recibidosAntes = oyeB.Recibidos.Count;
        await bucleA.EncolarAsync(() =>
        {
            var blob = new IdBlob(Huella256.Calcular("apagado"u8));
            for (uint i = 0; i < 20; i++) a.Enviar(enA, new MsjBlobTrozo(blob, i, new byte[ConstantesProtocolo.TamTrozoBlob]));
            a.Enviar(enA, new MsjAdios(MotivoAdios.Apagado, "me apago"));
            a.Dispose();
        });
        await EsperarAsync(() => oyeB.Cierres.Count == 1, "cierre visto por B");
        Assert.Equal(MotivoCierre.Remoto, oyeB.Cierres[0].Motivo);
        Assert.Equal(recibidosAntes + 21, oyeB.Recibidos.Count);
        Assert.Single(oyeB.Recibidos, r => r.Mensaje is MsjAdios);
        Assert.Empty(oyeA.Cierres);
        await bucleB.EncolarAsync(b.Dispose);
        var cierres = Task.WhenAll(a.CierresPendientes, b.CierresPendientes);
        Assert.Same(cierres, await Task.WhenAny(cierres, Task.Delay(TimeSpan.FromSeconds(5))));
        lock (fallos) Assert.Empty(fallos);

        static async Task EsperarAsync(Func<bool> condicion, string que)
        {
            var limite = DateTime.UtcNow + PlazoReal;
            while (!condicion())
            {
                Assert.True(DateTime.UtcNow < limite, "No ocurrio a tiempo: " + que);
                await Task.Delay(5);
            }
        }
    }
}
