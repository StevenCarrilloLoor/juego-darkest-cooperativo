using DDCoop.Sesion;
using static DDCoop.Sesion.Pruebas.Montaje;

namespace DDCoop.Sesion.Pruebas;

/// <summary>
/// La sesion con Guardian fijo sobre los dobles del nucleo (<see cref="RedEnMemoria"/>, <see cref="BucleManual"/>,
/// <see cref="ParidadDoble"/>): saludo, presencia, registro ordenado, mensajeria, caidas y vueltas.
/// </summary>
public class SesionPruebas
{
    private static readonly Tiempos T = Tiempos.PorDefecto;

    [Fact]
    public void El_anfitrion_arranca_como_Guardian_J1_y_anota_la_partida_y_a_si_mismo()
    {
        var m = new Montaje();
        var a = m.Crear("a", "Ana", ModoDeArranque.Crear);
        Assert.Equal(EstadoSesion.Detenida, a.Sesion.Estado);
        Assert.False(Directory.Exists(a.Config.CarpetaDeDatos)); // construir no toca el disco
        a.Sesion.Iniciar();
        m.Bucle.Drenar();

        Assert.Equal((EstadoSesion.Guardian, J1, J1, true, new Termino(1)),
            (a.Sesion.Estado, a.Sesion.Yo, a.Sesion.Guardian, a.Sesion.SoyGuardian, a.Sesion.Termino));
        Assert.False(a.Sesion.Coven.EsNinguno);
        Assert.Equal("La partida de Ana", a.Sesion.NombreCoven);
        Assert.Equal(Anfitrion, a.Sesion.EscuchandoEn);
        Assert.Equal(new[] { "J1 Ana conectado SinJuego" }, a.Tabla);
        Assert.Equal(new[] { (EstadoSesion.Detenida, EstadoSesion.Guardian) }, a.Obs.Estados);

        // El registro ordenado: 1 = la partida, 2 = el alta del anfitrion.
        Assert.Equal(2ul, a.Diario.UltimoIndice);
        Assert.Equal(a.Sesion.Coven, a.Sesion.Miembros.Coven);
        Assert.Equal("Ana", a.Sesion.Miembros.Miembros[J1]);
        var entrada = Assert.Single(a.Sesion.Directorio);
        Assert.Equal((J1, "Ana", "a", (ushort)34333, true), (entrada.Jugador, entrada.Nombre, entrada.Host, entrada.Puerto, entrada.Conectado));

        // Y la identidad queda en disco para la proxima vez.
        var otra = new MemoriaDeSesion(a.Config.CarpetaDeDatos, m.Registro);
        otra.Cargar();
        Assert.Equal((J1, a.Sesion.Coven, "La partida de Ana", new Termino(1)), (otra.Yo, otra.Coven, otra.NombreCoven, otra.MayorTerminoVisto));

        a.Sesion.Iniciar(); // dos veces no hace nada
        Assert.Equal(2ul, a.Diario.UltimoIndice);
    }

    [Fact]
    public void Los_invitados_saludan_pasan_la_paridad_y_todos_acaban_con_la_misma_tabla_y_el_mismo_registro()
    {
        var m = new Montaje();
        var a = m.Ana();
        var b = m.Beto();

        Assert.Equal((EstadoSesion.Seguidor, J2, J1, false, a.Sesion.Coven, new Termino(1)),
            (b.Sesion.Estado, b.Sesion.Yo, b.Sesion.Guardian, b.Sesion.SoyGuardian, b.Sesion.Coven, b.Sesion.Termino));
        Assert.Equal(PasoDeAspirante.Admitido, b.Sesion.Paso);
        Assert.True(b.Sesion.UltimoVeredicto!.Ok);
        Assert.Equal(new[] { (EstadoSesion.Detenida, EstadoSesion.Buscando), (EstadoSesion.Buscando, EstadoSesion.Saludando), (EstadoSesion.Saludando, EstadoSesion.Seguidor) },
            b.Obs.Estados);
        Assert.Equal(new[] { J2 }, a.Obs.Admitidos);
        Assert.Equal(new[] { J2 }, b.Obs.Admitidos);
        Assert.Equal(1, a.Paridad.Comparaciones);
        Assert.True(m.Registro.Hay("PARIDAD_OK"));

        var c = m.Caro();
        Assert.Equal((EstadoSesion.Seguidor, J3), (c.Sesion.Estado, c.Sesion.Yo));
        string[] tabla = ["J1 Ana conectado SinJuego", "J2 Beto conectado SinJuego", "J3 Caro conectado SinJuego"];
        Assert.Equal(tabla, a.Tabla);
        Assert.Equal(tabla, b.Tabla);
        Assert.Equal(tabla, c.Tabla);
        Assert.All(new[] { a, b, c }, d => Assert.Equal(3, d.Sesion.Directorio.Count(x => x.Conectado)));
        Assert.True(a.Sesion.Presencia.De(J3)!.ParidadOk);
        Assert.Null(a.Sesion.Presencia.De(J4));

        // Registro: partida, Ana, Beto, Caro. Los tres lo tienen entero y el Guardian sabe que lo tienen.
        Assert.All(new[] { a, b, c }, d => Assert.Equal(4ul, d.Diario.UltimoIndice));
        Assert.All(new[] { b, c }, d => Assert.Equal(new[] { "Ana", "Beto", "Caro" }, d.Sesion.Miembros.Miembros.Values));
        Assert.Equal((4ul, 4ul), (a.Sesion.IndiceAcusadoPor(J2), a.Sesion.IndiceAcusadoPor(J3)));
        Assert.False(b.Diario.PuedeProponer);

        // Cada invitado guarda quien es para volver con el mismo id.
        var memoria = new MemoriaDeSesion(c.Config.CarpetaDeDatos, m.Registro);
        memoria.Cargar();
        Assert.Equal((J3, a.Sesion.Coven), (memoria.Yo, memoria.Coven));
        Assert.Equal(3, memoria.Directorio.Count);
    }

    [Fact]
    public void La_presencia_de_cada_uno_llega_a_todos_y_nadie_habla_en_nombre_de_otro()
    {
        var m = new Montaje();
        var a = m.Ana();
        var b = m.Beto();
        var c = m.Caro();

        a.Sesion.Presencia.PublicarLocal(EstadoJugador.Pueblo, null, []);
        b.Sesion.Presencia.PublicarLocal(EstadoJugador.EnMazmorra, IdSesion.Primera, [new UidHeroe(7), new UidHeroe(8)]);
        m.Bucle.Drenar();
        string[] tabla = ["J1 Ana conectado Pueblo", "J2 Beto conectado EnMazmorra", "J3 Caro conectado SinJuego"];
        Assert.All(new[] { a, b, c }, d => Assert.Equal(tabla, d.Tabla));
        var deBeto = c.Sesion.Presencia.De(J2)!;
        Assert.Equal(((IdSesion?)IdSesion.Primera, 2), (deBeto.Sesion, deBeto.HeroesPropios.Count));
        Assert.Equal(new[] { new UidHeroe(7), new UidHeroe(8) }, deBeto.HeroesPropios);

        // Publicar lo mismo otra vez no manda nada.
        var entregadas = m.Red.TramasEntregadas;
        b.Sesion.Presencia.PublicarLocal(EstadoJugador.EnMazmorra, IdSesion.Primera, [new UidHeroe(7), new UidHeroe(8)]);
        m.Bucle.Drenar();
        Assert.Equal(entregadas, m.Red.TramasEntregadas);

        // Regla de autoria: Beto no puede decir donde esta Caro.
        Assert.True(b.Sesion.EnviarAlGuardian(new MsjPresencia(J3, EstadoJugador.Caido, null, [], 0)));
        m.Bucle.Drenar();
        Assert.All(new[] { a, b, c }, d => Assert.Equal(tabla, d.Tabla));
        Assert.True(m.Registro.Hay("AUTORIA_FALSA"));

        // Un invitado que llega tarde recibe donde esta cada uno.
        var dd = m.Arrancar("d", "Dani", ModoDeArranque.Unirse);
        Assert.Equal(J4, dd.Sesion.Yo);
        Assert.Equal(tabla.Append("J4 Dani conectado SinJuego"), dd.Tabla);
        Assert.Contains(c.Cambios, f => f.Jugador == J4 && f.Conectado);
    }

    [Fact]
    public void Con_el_contenido_distinto_no_se_entra_y_el_porque_llega_legible()
    {
        var m = new Montaje();
        var a = m.Ana();
        var b = m.Crear("b", "Beto", ModoDeArranque.Unirse);
        a.Paridad.Manifiesto = ParidadDoble.ManifiestoDePrueba("mod-a", "mod-b");
        b.Paridad.Manifiesto = ParidadDoble.ManifiestoDePrueba("mod-b", "mod-a");
        b.Sesion.Iniciar();
        m.Bucle.Drenar();

        Assert.Equal(EstadoSesion.Rechazada, b.Sesion.Estado);
        var (rechazo, veredicto) = Assert.Single(b.Obs.Rechazos);
        Assert.Equal(MotivoRechazo.Paridad, rechazo.Motivo);
        Assert.Contains("orden de los mods", rechazo.Detalle);
        Assert.False(veredicto!.Ok);
        Assert.Equal(ClaseDiferencia.ModOrden, Assert.Single(veredicto.Diferencias).Clase);
        Assert.Same(veredicto, b.Sesion.UltimoVeredicto);
        Assert.Empty(a.Obs.Admitidos);
        Assert.Equal(new[] { "J1 Ana conectado SinJuego" }, a.Tabla);
        Assert.Equal(2ul, a.Diario.UltimoIndice); // ni se le dio de alta en el registro
        Assert.True(b.Sesion.Yo.EsNinguno);
        Assert.False(b.Sesion.EnviarAlGuardian(new MsjPausa(IdSesion.Ninguna, MotivoPausa.Manual, "")));
        Assert.True(m.Registro.Hay("PARIDAD_RECHAZADA"));

        // No se arregla reintentando solo: se queda asi hasta que alguien llame a Reintentar.
        var llamadas = m.Registro.Cuenta("BUSCANDO");
        m.Bucle.Avanzar(TimeSpan.FromMinutes(2));
        Assert.Equal(llamadas, m.Registro.Cuenta("BUSCANDO"));
        Assert.Equal(EstadoSesion.Rechazada, b.Sesion.Estado);

        b.Paridad.Manifiesto = a.Paridad.Manifiesto; // el jugador ha arreglado sus mods
        b.Sesion.Reintentar();
        m.Bucle.Drenar();
        Assert.Equal((EstadoSesion.Seguidor, J2), (b.Sesion.Estado, b.Sesion.Yo));
        Assert.True(b.Sesion.UltimoVeredicto!.Ok);
    }

    [Fact]
    public void Otra_version_del_cooperativo_avisa_pero_deja_entrar()
    {
        var m = new Montaje();
        var a = m.Ana();
        var b = m.Arrancar("b", "Beto", ModoDeArranque.Unirse, versionMod: "0.4.0");
        Assert.Equal(EstadoSesion.Seguidor, b.Sesion.Estado);
        var aviso = Assert.Single(b.Sesion.UltimoVeredicto!.Diferencias);
        Assert.Equal((ClaseDiferencia.VersionCooperativo, GravedadDiferencia.Aviso, "0.3.0-fase3", "0.4.0"),
            (aviso.Clase, aviso.Gravedad, aviso.Esperado, aviso.Obtenido));
        Assert.True(b.Sesion.UltimoVeredicto.Ok);
        Assert.Single(a.Obs.Admitidos);
    }

    // --- aspirantes a mano: lo que el Guardian NO deja pasar -------------------------------------------------------

    private sealed class Aspirante
    {
        public TransporteEnMemoria Transporte { get; }
        public OyenteGrabador Oye { get; } = new();
        public IdConexion Conexion { get; }

        public Aspirante(Montaje m, string host)
        {
            Transporte = m.Red.Crear(host);
            Transporte.Iniciar(Oye);
            Conexion = Transporte.Conectar(Anfitrion, TimeSpan.FromSeconds(4));
            m.Bucle.Drenar();
        }

        public void Decir(IMensaje mensaje) => Assert.Equal(ResultadoEnvio.Encolado, Transporte.Enviar(Conexion, mensaje));
        public MsjRechazo? Rechazo => Oye.Recibidos.Select(r => r.Mensaje).OfType<MsjRechazo>().SingleOrDefault();
        public bool Cerrada => Oye.Cierres.Count == 1;
    }

    private static MsjHola Hola(IdCoven coven = default, IdJugador jugador = default, uint proto = ConstantesProtocolo.Proto) =>
        new(proto, "0.3.0-fase3", jugador, "Intruso", Huella256.Vacia, "", coven, "", 0, Termino.Cero, 0, Termino.Cero, 42);

    [Fact]
    public void El_Guardian_rechaza_lo_que_no_cumple_el_saludo_y_cierra()
    {
        var m = new Montaje();
        var a = m.Ana();
        var b = m.Beto();

        void Exigir(Aspirante x, MotivoRechazo motivo)
        {
            m.Bucle.Drenar();
            Assert.Equal(motivo, x.Rechazo?.Motivo);
            Assert.True(x.Cerrada, "tras el REJECT el Guardian cierra");
            Assert.Equal(MotivoCierre.Remoto, x.Oye.Cierres[0].Motivo);
        }

        var proto = new Aspirante(m, "x1");
        proto.Decir(Hola(proto: 2));
        Exigir(proto, MotivoRechazo.ProtoIncompatible);
        Assert.Contains("actualizar el cooperativo", proto.Rechazo!.Detalle);

        var otraPartida = new Aspirante(m, "x2");
        otraPartida.Decir(Hola(coven: new IdCoven(Guid.NewGuid())));
        Exigir(otraPartida, MotivoRechazo.CovenDistinto);

        var suplantador = new Aspirante(m, "x3");
        suplantador.Decir(Hola(coven: a.Sesion.Coven, jugador: J2)); // J2 es Beto y esta conectado
        Exigir(suplantador, MotivoRechazo.IdEnUso);
        var elGuardian = new Aspirante(m, "x4");
        elGuardian.Decir(Hola(coven: a.Sesion.Coven, jugador: J1));
        Exigir(elGuardian, MotivoRechazo.IdEnUso);

        var fueraDeTurno = new Aspirante(m, "x5");
        fueraDeTurno.Decir(new MsjPresencia(J2, EstadoJugador.Pueblo, null, [], 0)); // antes del HELLO
        Exigir(fueraDeTurno, MotivoRechazo.Protocolo);

        var sinManifiesto = new Aspirante(m, "x6");
        sinManifiesto.Decir(Hola());
        m.Bucle.Drenar();
        Assert.IsType<MsjHola>(sinManifiesto.Oye.Recibidos[0].Mensaje); // el Guardian contesta con su HELLO
        sinManifiesto.Decir(new MsjPausa(IdSesion.Ninguna, MotivoPausa.Manual, "me cuelo")); // y antes del WELCOME no vale nada mas
        Exigir(sinManifiesto, MotivoRechazo.Protocolo);

        var manifiestoFalso = new Aspirante(m, "x7");
        manifiestoFalso.Decir(Hola());
        manifiestoFalso.Decir(a.Paridad.Manifiesto with { Variante = "_windows" }); // la huella total declarada ya no cuadra
        Exigir(manifiestoFalso, MotivoRechazo.Protocolo);

        var mudo = new Aspirante(m, "x8");
        m.Bucle.Avanzar(T.PlazoDeSaludo - TimeSpan.FromMilliseconds(1));
        Assert.Null(mudo.Rechazo);
        m.Bucle.Avanzar(TimeSpan.FromMilliseconds(1));
        Exigir(mudo, MotivoRechazo.TiempoAgotado);

        // Nada de esto ha cambiado la partida.
        Assert.Equal(new[] { "J1 Ana conectado SinJuego", "J2 Beto conectado SinJuego" }, a.Tabla);
        Assert.Equal(new[] { J2 }, a.Obs.Admitidos);
        Assert.Empty(a.Obs.Perdidos);
        Assert.Equal(EstadoSesion.Seguidor, b.Sesion.Estado);
        Assert.Equal(8, m.Registro.Cuenta("RECHAZADO"));
    }

    [Fact]
    public void Con_la_partida_llena_el_siguiente_espera_y_entra_cuando_alguien_se_va()
    {
        var m = new Montaje();
        var a = m.Ana(maxJugadores: 2);
        var b = m.Beto();
        var c = m.Caro();
        Assert.Equal(EstadoSesion.Buscando, c.Sesion.Estado); // rechazado con Lleno: no es definitivo, reintenta
        Assert.Equal(MotivoRechazo.Lleno, Assert.Single(c.Obs.Rechazos).Rechazo.Motivo);
        m.Bucle.Avanzar(TimeSpan.FromSeconds(10));
        Assert.Equal(EstadoSesion.Buscando, c.Sesion.Estado);
        Assert.True(c.Obs.Rechazos.Count >= 3);

        b.Sesion.Detener(MotivoAdios.Voluntario);
        m.Bucle.Avanzar(T.ReintentoMaximo);
        Assert.Equal((EstadoSesion.Seguidor, J3), (c.Sesion.Estado, c.Sesion.Yo));
        Assert.Equal(new[] { "J1 Ana conectado SinJuego", "J2 Beto ausente Caido", "J3 Caro conectado SinJuego" }, a.Tabla);
    }

    // --- registro ordenado ------------------------------------------------------------------------------------

    [Fact]
    public void El_registro_ordenado_llega_a_todos_en_orden_y_el_que_entra_tarde_lo_recibe_entero()
    {
        var m = new Montaje();
        var a = m.Ana();
        var b = m.Beto();
        for (var i = 0; i < 30; i++) a.Diario.Proponer(MaquinaDePega.Tipo, MaquinaDePega.Datos("orden-" + i));
        m.Bucle.Drenar();
        var c = m.Caro();
        for (var i = 30; i < 60; i++) a.Diario.Proponer(MaquinaDePega.Tipo, MaquinaDePega.Datos("orden-" + i));
        m.Bucle.Drenar();

        Assert.Equal(60, a.Pega.Aplicadas.Count);
        Assert.Equal(a.Pega.Aplicadas, b.Pega.Aplicadas);
        Assert.Equal(a.Pega.Aplicadas, c.Pega.Aplicadas);
        Assert.Equal("4:orden-0", a.Pega.Aplicadas[0]); // 1 partida, 2 Ana, 3 Beto; el indice es el seq, sin huecos
        Assert.Equal(a.Diario.UltimoIndice, b.Diario.UltimoIndice);
        Assert.Equal(a.Diario.UltimoIndice, c.Diario.UltimoIndice);
        Assert.Equal((a.Diario.UltimoIndice, a.Diario.UltimoIndice), (a.Sesion.IndiceAcusadoPor(J2), a.Sesion.IndiceAcusadoPor(J3)));
        Assert.Throws<InvalidOperationException>(() => b.Diario.Proponer(MaquinaDePega.Tipo, MaquinaDePega.Datos("yo no puedo")));
    }

    /// <summary>Un Guardian de PEGA, manejado a mano por la prueba, para mandarle a un seguidor de verdad lo que haga falta.</summary>
    private sealed class GuardianDePega
    {
        public TransporteEnMemoria Transporte { get; }
        public OyenteGrabador Oye { get; } = new();
        public IdConexion Conexion => Oye.Aperturas[^1].Conexion;
        public IdCoven Coven { get; } = new(Guid.NewGuid());

        public GuardianDePega(Montaje m, MsjManifiestoParidad manifiesto)
        {
            Transporte = m.Red.Crear("a");
            Transporte.Iniciar(Oye);
            Transporte.Escuchar(Anfitrion);
            Oye.AlRecibirHacer = (conexion, mensaje) =>
            {
                switch (mensaje)
                {
                    case MsjHola:
                        Transporte.Enviar(conexion, new MsjHola(ConstantesProtocolo.Proto, "0.3.0-fase3", J1, "Pega", Huella256.Vacia, "", Coven,
                            "a", 34333, new Termino(1), 0, Termino.Cero, 1));
                        break;
                    case MsjManifiestoParidad:
                        var total = HuellasDeParidad.Total(manifiesto);
                        Transporte.Enviar(conexion, new MsjVeredictoParidad(true, total, total, [], 0));
                        Transporte.Enviar(conexion, new MsjBienvenida(J2, Coven, "De pega", J1, new Termino(1), 0, 1000, 5000));
                        break;
                }
            };
        }

        public void Decir(IMensaje mensaje) => Assert.Equal(ResultadoEnvio.Encolado, Transporte.Enviar(Conexion, mensaje));
        public IEnumerable<T> Oidos<T>() where T : IMensaje => Oye.Recibidos.Select(r => r.Mensaje).OfType<T>();

        public static MsjDiarioReplica Entrada(ulong indice, string texto) =>
            new(indice, new Termino(1), MaquinaDePega.Tipo.Valor, 0, MaquinaDePega.Datos(texto));
    }

    [Fact]
    public void Un_seguidor_solo_aplica_la_entrada_siguiente_pide_lo_que_falta_y_adopta_una_instantanea()
    {
        var m = new Montaje();
        var b = m.Crear("b", "Beto", ModoDeArranque.Unirse);
        var g = new GuardianDePega(m, b.Paridad.Manifiesto);
        b.Sesion.Iniciar();
        m.Bucle.Drenar();
        Assert.Equal((EstadoSesion.Seguidor, J2), (b.Sesion.Estado, b.Sesion.Yo));

        g.Decir(GuardianDePega.Entrada(1, "uno"));
        g.Decir(GuardianDePega.Entrada(3, "tres")); // hueco: falta la 2
        g.Decir(GuardianDePega.Entrada(4, "cuatro"));
        m.Bucle.Drenar();
        Assert.Equal(new[] { "1:uno" }, b.Pega.Aplicadas);
        var peticion = Assert.Single(g.Oidos<MsjDiarioPide>()); // una sola peticion, no una por cada entrada adelantada
        Assert.Equal(2ul, peticion.DesdeIndice);
        Assert.Equal(1, m.Registro.Cuenta("DIARIO_HUECO"));

        g.Decir(GuardianDePega.Entrada(2, "dos"));
        g.Decir(GuardianDePega.Entrada(3, "tres"));
        g.Decir(GuardianDePega.Entrada(4, "cuatro"));
        g.Decir(GuardianDePega.Entrada(2, "dos OTRA VEZ")); // repetida: se ignora
        m.Bucle.Drenar();
        Assert.Equal(new[] { "1:uno", "2:dos", "3:tres", "4:cuatro" }, b.Pega.Aplicadas);
        Assert.Equal(4ul, g.Oidos<MsjDiarioAcuse>().Last().Indice);
        Assert.Single(g.Oidos<MsjDiarioPide>());

        // Instantanea: el Guardian impone su estado y el seguidor sigue desde ahi.
        var impuesta = new MaquinaDePega();
        impuesta.Aplicadas.AddRange(["7:siete", "9:nueve"]);
        var miembros = new MaquinaDeMiembros();
        miembros.Aplicar(new EntradaDiario(1, new Termino(1), MaquinaDeMiembros.TipoAlta, 0, MaquinaDeMiembros.DatosDeAlta(J1, "Pega")));
        var datos = InstantaneaDeMaquinas.Empaquetar(
        [
            new(MaquinaDePega.Id, impuesta.TomarInstantanea()), new(MaquinasDelDiario.Sesion, miembros.TomarInstantanea()),
        ]);
        g.Decir(new MsjDiarioInstantanea(20, new Termino(1), datos));
        g.Decir(GuardianDePega.Entrada(21, "veintiuno"));
        m.Bucle.Drenar();
        Assert.Equal(new[] { "7:siete", "9:nueve", "21:veintiuno" }, b.Pega.Aplicadas);
        Assert.Equal(21ul, b.Diario.UltimoIndice);
        Assert.Equal("Pega", b.Sesion.Presencia.De(J1)!.Nombre);
        Assert.True(m.Registro.Hay("DIARIO_ADOPTADO"));

        // Algo del registro que no se entiende: se corta el enlace (y se reintentara), sin aplicar nada a medias.
        g.Decir(new MsjDiarioReplica(22, new Termino(1), MaquinaDeMiembros.TipoAlta.Valor, 0, [1]));
        m.Bucle.Drenar();
        Assert.True(m.Registro.Hay("DIARIO_ILEGIBLE"));
        Assert.Equal(21ul, b.Diario.UltimoIndice);
        Assert.Equal(EstadoSesion.Buscando, b.Sesion.Estado);
        Assert.Equal((J1, MotivoCaida.Desconexion), Assert.Single(b.Obs.Perdidos));
    }

    // --- caidas y vueltas -------------------------------------------------------------------------------------

    [Fact]
    public void Si_un_invitado_cae_los_demas_se_enteran_y_al_volver_recupera_su_id()
    {
        var m = new Montaje();
        var a = m.Ana();
        var b = m.Beto();
        var c = m.Caro();
        b.Transporte.SimularCaida();
        m.Bucle.Drenar();

        string[] tabla = ["J1 Ana conectado SinJuego", "J2 Beto ausente Caido", "J3 Caro conectado SinJuego"];
        Assert.Equal(tabla, a.Tabla);
        Assert.Equal(tabla, c.Tabla);
        Assert.Equal(new[] { (J2, MotivoCaida.Desconexion) }, a.Obs.Perdidos);
        Assert.Equal(new[] { (J2, MotivoCaida.Desconexion) }, c.Obs.Perdidos);
        Assert.False(a.Sesion.EnviarA(J2, new MsjPausa(IdSesion.Ninguna, MotivoPausa.Manual, "")));
        Assert.Equal(1, a.Sesion.Difundir(new MsjPausa(IdSesion.Ninguna, MotivoPausa.Manual, "solo a Caro")));

        // Beto arranca otro demonio sobre SU carpeta de datos: vuelve como J2, no como un jugador nuevo.
        var b2 = m.Arrancar("b2", "Beto", ModoDeArranque.Unirse, carpeta: b.Config.CarpetaDeDatos);
        Assert.Equal((EstadoSesion.Seguidor, J2), (b2.Sesion.Estado, b2.Sesion.Yo));
        tabla[1] = "J2 Beto conectado SinJuego";
        Assert.All(new[] { a, b2, c }, d => Assert.Equal(tabla, d.Tabla));
        Assert.Equal(4ul, a.Diario.UltimoIndice); // ningun alta nueva
        Assert.Equal(4ul, b2.Diario.UltimoIndice);
        Assert.Equal(new[] { J2, J3, J2 }, a.Obs.Admitidos);
    }

    [Fact]
    public void Un_corte_silencioso_lo_descubre_el_latido_y_al_repararse_el_invitado_vuelve_solo()
    {
        var m = new Montaje();
        var a = m.Ana();
        var b = m.Beto();
        m.Bucle.Avanzar(TimeSpan.FromSeconds(30)); // el latido mantiene el enlace
        Assert.Empty(a.Obs.Perdidos);
        Assert.Equal(EstadoSesion.Seguidor, b.Sesion.Estado);

        m.Red.Cortar("a", "b");
        a.Diario.Proponer(MaquinaDePega.Tipo, MaquinaDePega.Datos("durante el corte"));
        m.Bucle.Avanzar(T.TiempoSinLatido + T.IntervaloLatido);
        Assert.Equal(new[] { (J2, MotivoCaida.SinLatido) }, a.Obs.Perdidos);
        Assert.Equal(new[] { (J1, MotivoCaida.SinLatido) }, b.Obs.Perdidos);
        Assert.Equal(EstadoSesion.Buscando, b.Sesion.Estado);
        Assert.Equal(new[] { "J1 Ana ausente Caido", "J2 Beto conectado SinJuego" }, b.Tabla);
        Assert.False(b.Sesion.EnviarAlGuardian(new MsjPausa(IdSesion.Ninguna, MotivoPausa.Manual, "")));

        // Mientras dura el corte reintenta con espera creciente (1, 2, 4, 8, 15, 15... s), sin rendirse.
        var antes = m.Registro.Cuenta("BUSCANDO");
        m.Bucle.Avanzar(TimeSpan.FromSeconds(60));
        Assert.InRange(m.Registro.Cuenta("BUSCANDO") - antes, 3, 8);

        m.Red.Reparar("a", "b");
        m.Bucle.Avanzar(TimeSpan.FromSeconds(30)); // como mucho: una llamada en vuelo que aun falla + la espera maxima
        Assert.Equal((EstadoSesion.Seguidor, J2), (b.Sesion.Estado, b.Sesion.Yo));
        Assert.Equal(new[] { "J1 Ana conectado SinJuego", "J2 Beto conectado SinJuego" }, b.Tabla);
        Assert.Equal(a.Tabla, b.Tabla);
        Assert.Equal(a.Pega.Aplicadas, b.Pega.Aplicadas); // lo anotado durante el corte le llega al volver
        Assert.Equal(a.Diario.UltimoIndice, b.Diario.UltimoIndice);
        Assert.False(m.Registro.Hay("DIARIO_INSTANTANEA")); // su registro era un prefijo: solo las entradas que faltaban
    }

    [Fact]
    public void Si_cae_el_Guardian_los_invitados_reintentan_y_cuando_vuelve_les_impone_su_registro()
    {
        var m = new Montaje();
        var a = m.Ana();
        // La semilla de Beto tiene dos direcciones: la del anfitrion y la de su demonio nuevo tras el reinicio.
        var b = m.Arrancar("b", "Beto", ModoDeArranque.Unirse, semillas: [Anfitrion, new PuntoFinal("a2", 34333)]);
        a.Diario.Proponer(MaquinaDePega.Tipo, MaquinaDePega.Datos("antes de caer"));
        m.Bucle.Drenar();
        Assert.Equal(new[] { "4:antes de caer" }, b.Pega.Aplicadas);

        a.Transporte.SimularCaida();
        m.Bucle.Drenar();
        Assert.Equal(EstadoSesion.Buscando, b.Sesion.Estado);
        Assert.Equal(new[] { (J1, MotivoCaida.Desconexion) }, b.Obs.Perdidos);
        Assert.Equal(J1, b.Sesion.Guardian); // sigue siendo el suyo: Guardian fijo, no se elige a otro
        m.Bucle.Avanzar(TimeSpan.FromSeconds(40));
        Assert.Equal(EstadoSesion.Buscando, b.Sesion.Estado);

        // El anfitrion vuelve a arrancar (otro proceso, misma carpeta de datos): misma partida, termino siguiente.
        var a2 = m.Arrancar("a2", "Ana", ModoDeArranque.Crear, carpeta: a.Config.CarpetaDeDatos);
        Assert.Equal((a.Sesion.Coven, new Termino(2), J1), (a2.Sesion.Coven, a2.Sesion.Termino, a2.Sesion.Yo));
        Assert.Equal(new[] { "J1 Ana conectado SinJuego", "J2 Beto ausente Desconocido" }, a2.Tabla); // recuerda a Beto
        m.Bucle.Avanzar(TimeSpan.FromSeconds(40)); // dos esperas maximas: la llamada alterna entre las dos semillas

        Assert.Equal((EstadoSesion.Seguidor, J2, new Termino(2)), (b.Sesion.Estado, b.Sesion.Yo, b.Sesion.Termino));
        Assert.Equal(a2.Tabla, b.Tabla);
        Assert.True(m.Registro.Hay("DIARIO_INSTANTANEA")); // el registro del Guardian nuevo no continua el viejo: se impone
        Assert.Equal(a2.Diario.UltimoIndice, b.Diario.UltimoIndice);
        Assert.Empty(b.Pega.Aplicadas); // lo del registro viejo se fue con el (no es durable: H7)
        Assert.Equal(new[] { "Ana", "Beto" }, b.Sesion.Miembros.Miembros.Values);
    }

    [Fact]
    public void Detener_se_despide_los_demas_lo_ven_como_Adios_y_se_puede_volver_a_iniciar()
    {
        var m = new Montaje();
        var a = m.Ana();
        var b = m.Beto();
        var c = m.Caro();

        b.Sesion.Detener(MotivoAdios.Voluntario);
        Assert.Equal(EstadoSesion.Detenida, b.Sesion.Estado);
        m.Bucle.Drenar();
        Assert.Equal(new[] { (J2, MotivoCaida.Adios) }, a.Obs.Perdidos);
        Assert.Equal(new[] { (J2, MotivoCaida.Adios) }, c.Obs.Perdidos);
        Assert.Empty(b.Obs.Perdidos);
        m.Bucle.Avanzar(TimeSpan.FromMinutes(1));
        Assert.Equal(EstadoSesion.Detenida, b.Sesion.Estado); // detenida es detenida: no reintenta

        b.Sesion.Iniciar();
        m.Bucle.Drenar();
        Assert.Equal((EstadoSesion.Seguidor, J2), (b.Sesion.Estado, b.Sesion.Yo));

        // El Guardian se va: los invitados lo ven como una despedida y se quedan llamando.
        a.Sesion.Detener(MotivoAdios.Apagado);
        m.Bucle.Drenar();
        Assert.Equal(EstadoSesion.Detenida, a.Sesion.Estado);
        Assert.Null(a.Sesion.EscuchandoEn);
        Assert.Equal((J1, MotivoCaida.Adios), b.Obs.Perdidos[^1]);
        Assert.Equal((J1, MotivoCaida.Adios), c.Obs.Perdidos[^1]);
        Assert.All(new[] { b, c }, d => Assert.Equal(EstadoSesion.Buscando, d.Sesion.Estado));

        // Y si vuelve a iniciar (mismo proceso), es la misma partida con el termino siguiente y todos regresan.
        a.Sesion.Iniciar();
        m.Bucle.Avanzar(T.ReintentoMaximo + T.ReintentoMaximo);
        Assert.Equal((EstadoSesion.Guardian, new Termino(2)), (a.Sesion.Estado, a.Sesion.Termino));
        string[] tabla = ["J1 Ana conectado SinJuego", "J2 Beto conectado SinJuego", "J3 Caro conectado SinJuego"];
        Assert.All(new[] { a, b, c }, d => Assert.Equal(tabla, d.Tabla));
        Assert.All(new[] { b, c }, d => Assert.Equal(new Termino(2), d.Sesion.Termino));
    }

    // --- mensajeria -------------------------------------------------------------------------------------------

    private static MsjPausa Nota(string texto) => new(IdSesion.Ninguna, MotivoPausa.Manual, texto);

    [Fact]
    public void La_mensajeria_solo_une_vecinos_de_la_estrella_y_el_Guardian_se_habla_a_si_mismo_por_el_bucle()
    {
        var m = new Montaje();
        var suelto = m.Crear("z", "Zoe", ModoDeArranque.Unirse);
        Assert.False(suelto.Sesion.EnviarAlGuardian(Nota("sin iniciar")));
        Assert.Throws<InvalidOperationException>(() => suelto.Sesion.Registrar(suelto.Buzon)); // PAUSE ya tiene manejador
        Assert.Throws<InvalidOperationException>(() => suelto.Sesion.Registrar(new ManejadorDe(TipoMensaje.Presencia))); // es de la sesion

        var a = m.Ana();
        var b = m.Beto();
        var c = m.Caro();
        Assert.Throws<InvalidOperationException>(() => a.Sesion.Registrar(new ManejadorDe(TipoMensaje.TestigoFija))); // ya iniciada

        Assert.True(b.Sesion.EnviarAlGuardian(Nota("de Beto al Guardian")));
        Assert.True(c.Sesion.EnviarA(J1, Nota("de Caro al Guardian")));
        Assert.True(a.Sesion.EnviarA(J2, Nota("del Guardian a Beto")));
        Assert.Equal(2, a.Sesion.Difundir(Nota("a todos")));
        Assert.Equal(1, a.Sesion.Difundir(Nota("a todos menos a Beto"), excepto: J2));
        Assert.True(a.Sesion.EnviarAlGuardian(Nota("del Guardian a si mismo")));
        Assert.True(a.Sesion.EnviarA(J1, Nota("y otra vez")));
        Assert.Empty(a.Buzon.Recibidos); // el bucle local nunca es reentrante: llega en la vuelta siguiente
        m.Bucle.Drenar();

        Assert.Equal(new[] { "J1:del Guardian a si mismo", "J1:y otra vez", "J2:de Beto al Guardian", "J3:de Caro al Guardian" },
            a.Buzon.Textos.OrderBy(x => x, StringComparer.Ordinal));
        Assert.Equal(new[] { "J1:del Guardian a Beto", "J1:a todos" }, b.Buzon.Textos);
        Assert.Equal(new[] { "J1:a todos", "J1:a todos menos a Beto" }, c.Buzon.Textos);

        // Lo que no es vecino, no existe o no se puede codificar: false, sin trafico.
        Assert.False(b.Sesion.EnviarA(J3, Nota("de seguidor a seguidor")));
        Assert.False(b.Sesion.EnviarA(J2, Nota("a mi mismo sin ser Guardian")));
        Assert.False(a.Sesion.EnviarA(J4, Nota("a quien no esta")));
        Assert.False(a.Sesion.EnviarA(IdJugador.Ninguno, Nota("a nadie")));
        Assert.False(a.Sesion.EnviarAlGuardian(Nota(null!)));
        Assert.False(b.Sesion.EnviarAlGuardian(Nota(null!)));
        Assert.Throws<InvalidOperationException>(() => b.Sesion.Difundir(Nota("solo difunde el Guardian")));

        // Un tipo que nadie atiende se anota y no rompe; uno que solo manda el Guardian se descarta si viene de otro.
        Assert.True(b.Sesion.EnviarAlGuardian(new MsjTestigoFija(IdSesion.Primera, J2)));
        Assert.True(b.Sesion.EnviarAlGuardian(new MsjDirectorio(new Termino(9), [])));
        m.Bucle.Drenar();
        Assert.True(m.Registro.Hay("SIN_MANEJADOR"));
        Assert.True(m.Registro.Hay("MENSAJE_FUERA_DE_LUGAR"));
        Assert.Equal(3, a.Sesion.Directorio.Count);
        Assert.Empty(a.Obs.Perdidos);
    }

    private sealed class ManejadorDe(TipoMensaje tipo) : IManejadorDeMensajes
    {
        public IReadOnlyCollection<TipoMensaje> TiposAtendidos { get; } = [tipo];

        public void Atender(IdJugador origen, IMensaje mensaje)
        {
        }
    }

    [Fact]
    public void La_paridad_se_puede_volver_a_pasar_con_el_enlace_ya_admitido()
    {
        var m = new Montaje();
        var a = m.Ana();
        var b = m.Beto();
        var veredictos = new List<MsjVeredictoParidad>();

        b.Sesion.RevalidarParidad(veredictos.Add);
        a.Sesion.RevalidarParidad(veredictos.Add);
        Assert.Empty(veredictos); // siempre llega despues, nunca dentro de la llamada
        m.Bucle.Drenar();
        Assert.Equal(new[] { true, true }, veredictos.Select(v => v.Ok));

        // Beto cambia sus mods a media sesion: la revalidacion lo dice y el Guardian lo apunta en su ficha.
        b.Paridad.Manifiesto = ParidadDoble.ManifiestoDePrueba("un-mod-nuevo");
        b.Sesion.RevalidarParidad(veredictos.Add);
        m.Bucle.Drenar();
        Assert.False(veredictos[2].Ok);
        Assert.Same(veredictos[2], b.Sesion.UltimoVeredicto);
        Assert.False(a.Sesion.Presencia.De(J2)!.ParidadOk);
        Assert.False(b.Sesion.Presencia.De(J2)!.ParidadOk);
        Assert.Equal(EstadoSesion.Seguidor, b.Sesion.Estado); // revalidar no expulsa: decide quien pregunta

        // Sin respuesta (corte): al vencer el plazo, o al caer el enlace, la respuesta es «no».
        m.Red.Cortar("a", "b");
        b.Sesion.RevalidarParidad(veredictos.Add);
        m.Bucle.Avanzar(T.TiempoSinLatido + T.IntervaloLatido);
        Assert.Equal(4, veredictos.Count);
        Assert.False(veredictos[3].Ok);
        Assert.Contains("No hubo respuesta", Assert.Single(veredictos[3].Diferencias).TextoHumano);
        Assert.Throws<InvalidOperationException>(() => b.Sesion.RevalidarParidad(veredictos.Add)); // ya no esta admitido
    }
}
