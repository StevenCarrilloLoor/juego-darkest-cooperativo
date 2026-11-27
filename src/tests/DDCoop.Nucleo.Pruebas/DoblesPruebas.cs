namespace DDCoop.Nucleo.Pruebas;

/// <summary>
/// El doble de red cumple el contrato de <see cref="ITransporte"/> / <see cref="IOyenteDeTransporte"/>. Estas
/// pruebas son tambien la ESPECIFICACION ejecutable de lo que debe hacer el transporte TCP de verdad.
/// </summary>
public class RedEnMemoriaPruebas
{
    private static readonly TimeSpan Plazo = TimeSpan.FromSeconds(4);

    private sealed class Montaje
    {
        public BucleManual Bucle { get; } = new();
        public RedEnMemoria Red { get; }
        public TransporteEnMemoria A { get; }
        public TransporteEnMemoria B { get; }
        public OyenteGrabador OyeA { get; } = new();
        public OyenteGrabador OyeB { get; } = new();
        public PuntoFinal EscuchaB { get; }

        public Montaje()
        {
            Red = new RedEnMemoria(Bucle);
            A = Red.Crear("a");
            B = Red.Crear("b");
            A.Iniciar(OyeA);
            B.Iniciar(OyeB);
            EscuchaB = B.Escuchar(new PuntoFinal("b", 0));
        }

        /// <summary>Conecta a -> b y devuelve (conexion vista por a, conexion vista por b).</summary>
        public (IdConexion EnA, IdConexion EnB) Conectar()
        {
            var enA = A.Conectar(EscuchaB, Plazo);
            Bucle.Drenar();
            return (enA, OyeB.Aperturas[^1].Conexion);
        }
    }

    [Fact]
    public void Conectar_abre_en_los_dos_lados_y_los_mensajes_llegan_en_orden_con_su_seq()
    {
        var m = new Montaje();
        Assert.Equal(m.EscuchaB, m.B.EscuchandoEn);
        Assert.Null(m.A.EscuchandoEn);
        var enA = m.A.Conectar(m.EscuchaB, Plazo);
        Assert.Empty(m.OyeA.Aperturas); // nunca dentro de la llamada
        Assert.Equal(ResultadoEnvio.ConexionDesconocida, m.A.Enviar(enA, new MsjLatido(1, 0))); // aun no esta abierta
        m.Bucle.Drenar();

        var abiertaEnA = Assert.Single(m.OyeA.Aperturas);
        var abiertaEnB = Assert.Single(m.OyeB.Aperturas);
        Assert.Equal(enA, abiertaEnA.Conexion);
        Assert.Equal(SentidoConexion.Saliente, abiertaEnA.Sentido);
        Assert.Equal(SentidoConexion.Entrante, abiertaEnB.Sentido);
        Assert.Equal(m.EscuchaB, abiertaEnA.Remoto);
        Assert.Equal("a", abiertaEnB.Remoto.Host);
        Assert.NotEqual(abiertaEnA.Conexion, abiertaEnB.Conexion);

        for (var i = 0; i < 5; i++)
            Assert.Equal(ResultadoEnvio.Encolado, m.A.Enviar(enA, new MsjRechazo(MotivoRechazo.Lleno, "n" + i)));
        Assert.Equal(ResultadoEnvio.Encolado, m.B.Enviar(abiertaEnB.Conexion, new MsjAdios(MotivoAdios.Voluntario, "hasta luego")));
        Assert.Empty(m.OyeB.Recibidos);
        m.Bucle.Drenar();

        Assert.Equal(new[] { "n0", "n1", "n2", "n3", "n4" }, m.OyeB.Recibidos.Select(r => ((MsjRechazo)r.Mensaje).Detalle));
        Assert.Equal(new uint[] { 1, 2, 3, 4, 5 }, m.OyeB.Recibidos.Select(r => r.Meta.Seq));
        Assert.All(m.OyeB.Recibidos, r => Assert.Equal(abiertaEnB.Conexion, r.Conexion));
        Assert.Equal(1u, Assert.Single(m.OyeA.Recibidos).Meta.Seq); // cada sentido cuenta por su lado
        Assert.Equal(5ul, m.A.Info(enA)!.TramasEnviadas);
        Assert.Equal(5ul, m.B.Info(abiertaEnB.Conexion)!.TramasRecibidas);
        Assert.Single(m.A.Conexiones);
    }

    [Fact]
    public void El_mensaje_que_llega_es_una_copia_decodificada_no_la_misma_instancia()
    {
        var m = new Montaje();
        var (enA, _) = m.Conectar();
        var enviado = new MsjDirectorio(new Termino(2), [new EntradaDirectorio(new IdJugador(1), "Ana", "a", 34333, true)]);
        m.A.Enviar(enA, enviado);
        m.Bucle.Drenar();
        var recibido = Assert.IsType<MsjDirectorio>(Assert.Single(m.OyeB.Recibidos).Mensaje);
        Assert.NotSame(enviado, recibido);
        Assert.Null(Igualdad.Diferencia(enviado, recibido));
    }

    [Fact]
    public void Cerrar_avisa_una_vez_a_cada_lado_y_lo_enviado_antes_llega_antes_del_cierre()
    {
        var m = new Montaje();
        var (enA, enB) = m.Conectar();
        m.A.Enviar(enA, new MsjAdios(MotivoAdios.Voluntario, "me voy"));
        m.A.Cerrar(enA, "fin");
        Assert.Empty(m.OyeA.Cierres); // nunca dentro de la llamada
        Assert.Equal(ResultadoEnvio.ConexionDesconocida, m.A.Enviar(enA, new MsjLatido(1, 0)));
        m.Bucle.Drenar();

        var cierreA = Assert.Single(m.OyeA.Cierres);
        var cierreB = Assert.Single(m.OyeB.Cierres);
        Assert.Equal((enA, MotivoCierre.Local), (cierreA.Conexion, cierreA.Motivo));
        Assert.Equal((enB, MotivoCierre.Remoto), (cierreB.Conexion, cierreB.Motivo));
        Assert.Equal(new[] { $"abrir {enB} Entrante", $"recibir {enB} BYE", $"cerrar {enB} Remoto" }, m.OyeB.Orden);
        Assert.Empty(m.A.Conexiones);
        Assert.Empty(m.B.Conexiones);

        m.A.Cerrar(enA); // cerrar otra vez no hace nada
        m.B.Cerrar(enB);
        m.Bucle.Drenar();
        Assert.Single(m.OyeA.Cierres);
        Assert.Single(m.OyeB.Cierres);
    }

    [Fact]
    public void Conectar_a_donde_nadie_escucha_da_FalloAlConectar_sin_AlAbrir()
    {
        var m = new Montaje();
        var sinPuerto = m.A.Conectar(new PuntoFinal("b", 1), Plazo);
        var sinHost = m.A.Conectar(new PuntoFinal("no-existe", 34333), Plazo);
        m.Bucle.Drenar();
        Assert.Empty(m.OyeA.Aperturas);
        Assert.Equal(new[] { sinPuerto, sinHost }, m.OyeA.Cierres.Select(c => c.Conexion));
        Assert.All(m.OyeA.Cierres, c => Assert.Equal(MotivoCierre.FalloAlConectar, c.Motivo));
        Assert.Empty(m.OyeB.Orden);

        m.B.DejarDeEscuchar();
        m.A.Conectar(m.EscuchaB, Plazo);
        m.Bucle.Drenar();
        Assert.Equal(3, m.OyeA.Cierres.Count);
    }

    [Fact]
    public void Con_la_red_cortada_conectar_falla_al_agotar_el_plazo()
    {
        var m = new Montaje();
        m.Red.Cortar("a", "b");
        m.A.Conectar(m.EscuchaB, Plazo);
        m.Bucle.Avanzar(Plazo - TimeSpan.FromMilliseconds(1));
        Assert.Empty(m.OyeA.Cierres);
        m.Bucle.Avanzar(TimeSpan.FromMilliseconds(1));
        Assert.Equal(MotivoCierre.FalloAlConectar, Assert.Single(m.OyeA.Cierres).Motivo);
    }

    [Fact]
    public void El_latido_mantiene_viva_la_conexion_sin_llegar_al_oyente_y_mide_el_retardo()
    {
        var m = new Montaje();
        m.Red.Retardo = TimeSpan.FromMilliseconds(20);
        var enA = m.A.Conectar(m.EscuchaB, Plazo);
        m.Bucle.Avanzar(TimeSpan.FromMilliseconds(50));
        var enB = m.OyeB.Aperturas[0].Conexion;
        m.A.VigilarLatido(enA, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5));
        m.B.VigilarLatido(enB, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5));

        m.Bucle.Avanzar(TimeSpan.FromSeconds(60));
        Assert.Empty(m.OyeA.Cierres);
        Assert.Empty(m.OyeB.Cierres);
        Assert.Empty(m.OyeA.Recibidos); // los HEARTBEAT no se entregan
        Assert.Empty(m.OyeB.Recibidos);
        Assert.True(m.A.Info(enA)!.TramasEnviadas >= 55);
        Assert.Equal(40, m.A.Info(enA)!.RttMs); // ida y vuelta pura: 2 x 20 ms
        Assert.Equal(40, m.B.Info(enB)!.RttMs);
    }

    [Fact]
    public void Un_corte_silencioso_solo_lo_descubre_el_latido()
    {
        var m = new Montaje();
        var (enA, enB) = m.Conectar();
        m.A.VigilarLatido(enA, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5));
        m.B.VigilarLatido(enB, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5));
        m.Bucle.Avanzar(TimeSpan.FromSeconds(3));

        m.Red.Cortar("a", "b");
        m.A.Enviar(enA, new MsjAdios(MotivoAdios.Voluntario, "no llega"));
        m.Bucle.Avanzar(TimeSpan.FromSeconds(4));
        Assert.Empty(m.OyeA.Cierres);
        Assert.Empty(m.OyeB.Cierres);
        Assert.Empty(m.OyeB.Recibidos);

        m.Bucle.Avanzar(TimeSpan.FromSeconds(3));
        Assert.Equal(MotivoCierre.SinLatido, Assert.Single(m.OyeA.Cierres).Motivo);
        Assert.Equal(MotivoCierre.SinLatido, Assert.Single(m.OyeB.Cierres).Motivo);
        Assert.Empty(m.OyeB.Recibidos);
    }

    [Fact]
    public void Un_corte_breve_que_se_repara_no_pierde_ni_desordena_nada()
    {
        var m = new Montaje();
        var (enA, _) = m.Conectar();
        m.A.Enviar(enA, new MsjRechazo(MotivoRechazo.Lleno, "antes"));
        m.Bucle.Drenar();
        m.Red.Cortar("a", "b");
        m.A.Enviar(enA, new MsjRechazo(MotivoRechazo.Lleno, "durante-1"));
        m.A.Enviar(enA, new MsjRechazo(MotivoRechazo.Lleno, "durante-2"));
        m.Bucle.Drenar();
        Assert.Single(m.OyeB.Recibidos);
        Assert.Equal(2, m.A.Info(enA)!.TramasEnCola);

        m.Red.Reparar("a", "b");
        m.A.Enviar(enA, new MsjRechazo(MotivoRechazo.Lleno, "despues"));
        m.Bucle.Drenar();
        Assert.Equal(new[] { "antes", "durante-1", "durante-2", "despues" }, m.OyeB.Recibidos.Select(r => ((MsjRechazo)r.Mensaje).Detalle));
        Assert.Empty(m.OyeB.Cierres);
    }

    [Fact]
    public void Si_un_proceso_muere_el_otro_ve_ErrorDeRed_y_el_muerto_no_recibe_nada()
    {
        var m = new Montaje();
        var (_, enB) = m.Conectar();
        m.A.SimularCaida();
        m.Bucle.Drenar();
        var cierre = Assert.Single(m.OyeB.Cierres);
        Assert.Equal((enB, MotivoCierre.ErrorDeRed), (cierre.Conexion, cierre.Motivo));
        Assert.Empty(m.OyeA.Cierres);
        Assert.Empty(m.A.Conexiones);

        m.B.Dispose(); // apagado ordenado: sin mas avisos a su oyente
        m.Bucle.Drenar();
        Assert.Single(m.OyeB.Cierres);
    }

    [Fact]
    public void Un_mensaje_que_no_se_puede_codificar_no_tumba_la_conexion()
    {
        var m = new Montaje();
        var (enA, _) = m.Conectar();
        var enorme = new MsjBlobTrozo(IdBlob.De([1]), 0, new byte[LimitesProtocolo.PorDefecto.MaxBytesBloque + 1]);
        Assert.Equal(ResultadoEnvio.MensajeInvalido, m.A.Enviar(enA, enorme));
        Assert.Equal(ResultadoEnvio.Encolado, m.A.Enviar(enA, new MsjLatido(1, 0)));
        Assert.Equal(ResultadoEnvio.ConexionDesconocida, m.A.Enviar(new IdConexion(999), new MsjLatido(1, 0)));
        m.Bucle.Drenar();
        Assert.Empty(m.OyeA.Cierres);
        Assert.Equal(1ul, m.A.Info(enA)!.TramasEnviadas); // el seq no avanzo con el mensaje invalido
    }

    [Fact]
    public void Un_tipo_que_el_receptor_no_conoce_se_avisa_y_no_es_fatal()
    {
        var bucle = new BucleManual();
        var red = new RedEnMemoria(bucle);
        // El emisor es "mas nuevo" (catalogo completo); el receptor solo conoce REJECT.
        var catalogoViejo = new RegistroDeMensajes();
        catalogoViejo.Registrar<MsjRechazo>();
        var a = red.Crear("a");
        var b = red.Crear("b", catalogoViejo);
        var oyeA = new OyenteGrabador();
        var oyeB = new OyenteGrabador();
        a.Iniciar(oyeA);
        b.Iniciar(oyeB);
        var enA = a.Conectar(b.Escuchar(new PuntoFinal("b", 7000)), Plazo);
        bucle.Drenar();

        a.Enviar(enA, new MsjReanudar(IdSesion.Primera, 99));
        a.Enviar(enA, new MsjRechazo(MotivoRechazo.Lleno, "sigue viva"));
        bucle.Drenar();
        var noEntendido = Assert.Single(oyeB.NoEntendidos);
        Assert.Equal(((ushort)TipoMensaje.Reanudar, (ushort)1, 12), (noEntendido.Tipo, noEntendido.Version, noEntendido.BytesDeCarga));
        Assert.Equal("sigue viva", ((MsjRechazo)Assert.Single(oyeB.Recibidos).Mensaje).Detalle);
        Assert.Equal(2u, oyeB.Recibidos[0].Meta.Seq); // el seq cuenta tambien la trama no entendida
        Assert.Empty(oyeB.Cierres);
        Assert.Empty(oyeA.Cierres);
    }

    [Fact]
    public void Usar_el_transporte_sin_oyente_o_escuchar_dos_veces_es_un_error()
    {
        var red = new RedEnMemoria(new BucleManual());
        var t = red.Crear("x");
        Assert.Throws<InvalidOperationException>(() => t.Escuchar(new PuntoFinal("x", 0)));
        Assert.Throws<InvalidOperationException>(() => red.Crear("x"));
        t.Iniciar(new OyenteGrabador());
        Assert.Throws<InvalidOperationException>(() => t.Iniciar(new OyenteGrabador()));
        var primero = t.Escuchar(new PuntoFinal("x", 0));
        Assert.True(primero.Puerto > 0);
        Assert.Throws<TransporteException>(() => t.Escuchar(new PuntoFinal("x", 0)));
    }
}

public class EstrellaEnMemoriaPruebas
{
    private sealed class Manejador(params TipoMensaje[] tipos) : IManejadorDeMensajes
    {
        public List<(IdJugador Origen, IMensaje Mensaje)> Atendidos { get; } = new();
        public IReadOnlyCollection<TipoMensaje> TiposAtendidos => tipos;
        public void Atender(IdJugador origen, IMensaje mensaje) => Atendidos.Add((origen, mensaje));
    }

    [Fact]
    public void Solo_hablan_los_vecinos_y_el_guardian_tiene_bucle_local()
    {
        var bucle = new BucleManual();
        var j1 = new IdJugador(1);
        var j2 = new IdJugador(2);
        var j3 = new IdJugador(3);
        var estrella = new EstrellaEnMemoria(bucle, guardian: j1);
        var n1 = estrella.Unir(j1);
        var n2 = estrella.Unir(j2);
        var n3 = estrella.Unir(j3);
        var m1 = new Manejador(TipoMensaje.ReservaPide, TipoMensaje.ReservaRenueva);
        var m2 = new Manejador(TipoMensaje.ReservaConcede, TipoMensaje.InstantaneaPlantel);
        n1.Registrar(m1);
        n2.Registrar(m2);
        Assert.Throws<InvalidOperationException>(() => n1.Registrar(new Manejador(TipoMensaje.ReservaPide)));

        Assert.True(n1.SoyGuardian);
        Assert.False(n2.SoyGuardian);
        Assert.Equal(j1, n2.Guardian);

        var peticion = new MsjReservaPide(new IdPeticion(7), IdSesion.Primera, [new UidHeroe(1)], []);
        Assert.True(n2.EnviarAlGuardian(peticion));
        Assert.True(n1.EnviarAlGuardian(peticion)); // bucle local del Guardian
        Assert.False(n2.EnviarA(j3, peticion)); // 2 y 3 no son vecinos
        Assert.Empty(m1.Atendidos); // nunca reentrante
        bucle.Drenar();
        Assert.Equal(new[] { j2, j1 }, m1.Atendidos.Select(a => a.Origen));
        Assert.NotSame(peticion, m1.Atendidos[0].Mensaje);

        Assert.True(n1.EnviarA(j2, new MsjReservaConcede(new IdPeticion(7), new IdLease(1), 30_000)));
        Assert.Equal(2, n1.Difundir(new MsjInstantaneaPlantel(1, [])));
        Assert.Equal(1, n1.Difundir(new MsjInstantaneaPlantel(2, []), excepto: j2));
        Assert.Throws<InvalidOperationException>(() => n2.Difundir(new MsjInstantaneaPlantel(3, [])));
        bucle.Drenar();
        Assert.Equal(2, m2.Atendidos.Count);
        Assert.Equal(2, n3.SinManejador.Count); // nadie atiende ROSTER_SNAPSHOT en el 3
        Assert.Equal(6, estrella.Historial.Count);

        n2.Conectado = false;
        Assert.False(n2.EnviarAlGuardian(peticion));
        Assert.False(n1.EnviarA(j2, peticion));
        Assert.Equal(1, n1.Difundir(new MsjInstantaneaPlantel(4, [])));

        estrella.CambiarGuardian(j3);
        Assert.True(n3.SoyGuardian);
        Assert.Equal(new Termino(2), n1.Termino);
    }
}

public class DiarioEnMemoriaPruebas
{
    /// <summary>Maquina de estados minima: una lista de numeros a la que se anade.</summary>
    private sealed class Sumadora : IMaquinaDeEstados
    {
        public List<int> Valores { get; private set; } = new();
        public byte IdMaquina => MaquinasDelDiario.Reservas;
        public void Aplicar(in EntradaDiario entrada) => Valores.Add(BitConverter.ToInt32(entrada.Datos.Span));
        public byte[] TomarInstantanea() => Valores.SelectMany(v => BitConverter.GetBytes(v)).ToArray();

        public void RestaurarInstantanea(ReadOnlySpan<byte> datos)
        {
            Valores = new List<int>();
            for (var i = 0; i + 4 <= datos.Length; i += 4) Valores.Add(BitConverter.ToInt32(datos.Slice(i, 4)));
        }
    }

    private static readonly TipoEntradaDiario Tipo = new(MaquinasDelDiario.Reservas, 1);

    [Fact]
    public void Proponer_aplica_en_el_acto_y_recuperar_reconstruye_el_mismo_estado()
    {
        var diario = new DiarioEnMemoria(new RelojManual());
        var maquina = new Sumadora();
        diario.Registrar(maquina);
        Assert.Throws<InvalidOperationException>(() => diario.Registrar(new Sumadora()));
        Assert.Equal(0ul, diario.UltimoIndice);

        Assert.Equal(1ul, diario.Proponer(Tipo, BitConverter.GetBytes(10)));
        Assert.Equal(2ul, diario.Proponer(Tipo, BitConverter.GetBytes(20)));
        Assert.Equal(new[] { 10, 20 }, maquina.Valores);

        diario.Compactar();
        diario.Termino = new Termino(2);
        Assert.Equal(3ul, diario.Proponer(Tipo, BitConverter.GetBytes(30)));
        Assert.Equal(new Termino(2), diario.TerminoUltimaEntrada);
        Assert.Equal(new Termino(2), diario.TerminoDe(3));
        Assert.Null(diario.TerminoDe(2)); // compactada
        Assert.Null(diario.TerminoDe(4));
        Assert.Empty(diario.Leer(1, 10)); // lo compactado ya no se puede leer: toca instantanea
        Assert.Single(diario.Leer(3, 10));

        maquina.Valores.Clear(); // "reinicio"
        var r = diario.Recuperar();
        Assert.Equal(new[] { 10, 20, 30 }, maquina.Valores);
        Assert.Equal((2ul, 3ul, 1), (r.IndiceInstantanea, r.UltimoIndice, r.EntradasReaplicadas));

        diario.PuedeProponer = false;
        Assert.Throws<InvalidOperationException>(() => diario.Proponer(Tipo, BitConverter.GetBytes(40)));
        Assert.Throws<InvalidOperationException>(() => diario.Proponer(new TipoEntradaDiario(0x7700), []));
    }

    [Fact]
    public void Un_seguidor_se_mantiene_al_dia_por_replica_o_por_instantanea()
    {
        var reloj = new RelojManual();
        var guardian = new DiarioEnMemoria(reloj);
        var seguidor = new DiarioEnMemoria(reloj);
        var tardio = new DiarioEnMemoria(reloj);
        var mg = new Sumadora();
        var ms = new Sumadora();
        var mt = new Sumadora();
        guardian.Registrar(mg);
        seguidor.Registrar(ms);
        tardio.Registrar(mt);
        seguidor.FijarPapel(false, new Termino(1));
        tardio.FijarPapel(false, new Termino(1));
        guardian.AlAnotar += e => Assert.True(seguidor.AplicarReplica(e));

        for (var i = 1; i <= 5; i++) guardian.Proponer(Tipo, BitConverter.GetBytes(i));
        Assert.Equal(mg.Valores, ms.Valores);
        Assert.Equal(guardian.UltimoIndice, seguidor.UltimoIndice);

        // Una entrada repetida o con hueco se rechaza sin tocar nada.
        Assert.False(seguidor.AplicarReplica(guardian.Leer(3, 1)[0]));
        Assert.False(tardio.AplicarReplica(guardian.Leer(3, 1)[0]));
        Assert.Empty(mt.Valores);

        // El que llega tarde adopta la instantanea del Guardian y sigue desde ahi.
        tardio.AdoptarInstantanea(guardian.UltimoIndice, guardian.TerminoUltimaEntrada, guardian.EmpaquetarInstantanea());
        Assert.Equal(mg.Valores, mt.Valores);
        Assert.Equal(5ul, tardio.UltimoIndice);
        guardian.AlAnotar += e => Assert.True(tardio.AplicarReplica(e));
        guardian.Proponer(Tipo, BitConverter.GetBytes(6));
        Assert.Equal(new[] { 1, 2, 3, 4, 5, 6 }, mt.Valores);
        Assert.Equal(mg.Valores, ms.Valores);
    }
}

public class JuegoDoblePruebas
{
    private static AccionIncursion Golpe(int heroe) =>
        new(TipoAccion.Habilidad, new UidHeroe(heroe), "smite", [RefActor.DeMonstruo(0)], "", "", 0, []);

    [Fact]
    public async Task Sin_juego_o_en_el_circo_toda_operacion_falla_con_su_codigo()
    {
        var juego = new JuegoDoble();
        Assert.Equal(EstadoJuego.SinJuego, await juego.ConsultarEstadoAsync());
        var ex = await Assert.ThrowsAsync<JuegoException>(() => juego.LeerAzarAsync());
        Assert.Equal(CodigoErrorJuego.SinJuego, ex.Codigo);

        var estados = new List<EstadoJuego>();
        juego.AlCambiarEstado += estados.Add;
        juego.Poner(PantallaJuego.Circo);
        Assert.True(juego.Estado.EnCirco);
        Assert.Single(estados);
        ex = await Assert.ThrowsAsync<JuegoException>(() => juego.AplicarAccionAsync(Golpe(1)));
        Assert.Equal(CodigoErrorJuego.EnCirco, ex.Codigo);
        ex = await Assert.ThrowsAsync<JuegoException>(() => juego.ForzarGuardadoAsync());
        Assert.Equal(CodigoErrorJuego.EnCirco, ex.Codigo);
        Assert.Empty(juego.Aplicadas);

        juego.Poner(PantallaJuego.Combate, @"C:\perfil-de-prueba", enIncursion: true);
        juego.FalloForzado = CodigoErrorJuego.TiempoAgotado;
        ex = await Assert.ThrowsAsync<JuegoException>(() => juego.SellarAzarAsync(ConjuntoDeAzar.Vacio));
        Assert.Equal(CodigoErrorJuego.TiempoAgotado, ex.Codigo);
    }

    [Fact]
    public async Task Captura_sin_aplicar_y_aplica_sellando_antes()
    {
        var juego = new JuegoDoble { Azar = ConjuntoDeAzar.De(("rules", 100), ("anonimo", 200), ("battle", 300)) };
        juego.Poner(PantallaJuego.Combate, @"C:\perfil-de-prueba", enIncursion: true);
        var capturadas = new List<AccionCapturada>();
        juego.AlCapturarAccion += capturadas.Add;

        juego.SimularAccionLocal(Golpe(1));
        var capturada = Assert.Single(capturadas);
        Assert.Equal(ConjuntoDeAzar.De(("anonimo", 200), ("battle", 300), ("rules", 100)), capturada.Previa); // por nombre, no por orden
        Assert.Empty(juego.Aplicadas); // cero prediccion local

        var sellado = ConjuntoDeAzar.De(("rules", 7), ("anonimo", 8), ("battle", 9));
        await juego.SellarAzarAsync(sellado);
        var resultado = await juego.AplicarAccionAsync(capturada.Accion);
        Assert.True(resultado.Aplicada);
        Assert.Equal(ConjuntoDeAzar.De(("rules", 8), ("anonimo", 8), ("battle", 9)), resultado.Posterior);
        Assert.Equal(resultado.Posterior, await juego.LeerAzarAsync());
        Assert.Equal(new[] { sellado }, juego.Sellados);
        Assert.Same(capturada.Accion, Assert.Single(juego.Aplicadas));

        await juego.FijarBloqueoDeEntradaAsync(true, "Esperando a Beto");
        Assert.True(juego.EntradaBloqueada);
        Assert.Equal("Esperando a Beto", juego.MotivoDeBloqueo);
        await juego.FijarBloqueoDeEntradaAsync(false, "");
        var guardado = await juego.ForzarGuardadoAsync();
        Assert.Equal(@"C:\perfil-de-prueba", guardado.CarpetaPerfil);
        Assert.Equal(resultado.Posterior, guardado.Azar); // [E2] el guardado trae los generadores de ese instante...
        Assert.True(juego.EntradaBloqueada);               // ... y devuelve con la entrada RETENIDA
        await juego.SoltarPerfilAsync();
        Assert.Equal(PantallaJuego.Menu, juego.Estado.Pantalla);
        Assert.True((await juego.CargarPerfilAsync(@"C:\otro")).Cargado);
        Assert.Equal(@"C:\otro", juego.Estado.CarpetaPerfil);
        Assert.Equal(1, juego.GuardadosForzados);
        Assert.Equal(new[] { "sellar", "aplicar", "bloquear", "desbloquear", "guardar", "soltar-perfil", "cargar" }, juego.Llamadas);

        // Un esquema de azar que el juego no conoce no se sella a medias: se rechaza.
        var ex = await Assert.ThrowsAsync<JuegoException>(() => juego.SellarAzarAsync(new ConjuntoDeAzar(99, [])));
        Assert.Equal(CodigoErrorJuego.NoAhora, ex.Codigo);
    }
}
