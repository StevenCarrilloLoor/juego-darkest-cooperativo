using DDCoop.Demonio;

namespace DDCoop.Demonio.Pruebas;

/// <summary>
/// [H4a] LA MISION COOPERATIVA FUERA DE COMBATE, con dobles: el demonio entero y una mazmorra simulada determinista
/// por jugador. Token de lider, ordenes de navegacion con sentido (IR_A_SALA, curiosidad, trampa, obstaculo, hambre,
/// botin, acampar con varios duenos, fin), reparacion por trasplante en navegacion, plazo de turno de lider. Reutiliza
/// el arnes <see cref="MesaDeExpedicion"/>. Lo mismo con dos PROCESOS: <c>herramientas\e2e_h4_dobles\</c>.
/// </summary>
public class MazmorraPruebas
{
    private static readonly IdJugador J1 = Mesa.J1, J2 = Mesa.J2, J3 = Mesa.J3, J4 = Mesa.J4;
    private static readonly UidHeroe H1 = new(1), H2 = new(2), H7 = new(7), H8 = new(8);

    private const string Sala1 = "rooSALA1", SalaFinal = "rooFINAL";

    /// <summary>Lleva la mazmorra de principio a fin con el LIDER actual dando cada orden y cada dueno jugando sus
    /// turnos de combate y de campamento. Devuelve cuantas acciones de lider se dieron.</summary>
    private static int LlevarLaMision(MesaDeExpedicion t, bool acampar = true)
    {
        var ordenes = 0;
        for (var paso = 0; paso < 200 && t.Expedicion.Abierta; paso++)
        {
            // Turno de HEROE (combate o campamento): lo juega su dueno.
            if (t.Expedicion.Fase == FaseDeExpedicion.Concedido && t.Expedicion.TurnoVigente is not null)
            {
                Assert.True(t.Jugar(), t.Volcado);
                continue;
            }

            if (t.PuntoDeLider is not { } punto) break; // ni heroe ni lider: la mision se acabo o se espera algo
            ordenes++;
            var orden = punto switch
            {
                ClaseDePunto.Reposo when t.Ana.Juego!.Mazmorra!.Sala == MazmorraSimulada.SalaInicial => AccionIncursion.DeIrASala(Sala1),
                ClaseDePunto.Reposo => AccionIncursion.DeIrASala(SalaFinal), // en rooSALA1 tras acampar
                ClaseDePunto.CuriosidadPendiente => AccionIncursion.DeCuriosidad("altar", "mano"),
                ClaseDePunto.BotinPendiente => AccionIncursion.DeBotin("coger"),
                ClaseDePunto.TrampaPendiente => AccionIncursion.DeTrampa("desarmar"),
                ClaseDePunto.ObstaculoPendiente => AccionIncursion.DeObstaculo("pala"),
                ClaseDePunto.HambrePendiente => AccionIncursion.DeHambre("comer"),
                ClaseDePunto.FinDeCombate => acampar ? AccionIncursion.DeAcampar() : AccionIncursion.DeIrASala(SalaFinal),
                ClaseDePunto.DescansoDeCampamento => AccionIncursion.DeDescanso(),
                _ => throw new Xunit.Sdk.XunitException($"Punto de lider inesperado: {punto}.{Environment.NewLine}{t.Volcado}"),
            };

            // En rooFINAL (ya acampado y pasado el obstaculo): la orden es FIN.
            if (punto == ClaseDePunto.Reposo && t.Ana.Juego!.Mazmorra!.Sala == SalaFinal) orden = AccionIncursion.DeFin();
            Assert.True(t.OrdenDeLider(orden), t.Volcado);
            acampar &= punto != ClaseDePunto.FinDeCombate; // acampar solo la primera vez
        }

        return ordenes;
    }

    [Fact]
    public void Una_mision_entera_con_dos_jugadores_sale_igual_en_los_dos_juegos_y_la_lleva_el_lider()
    {
        var t = new MesaDeExpedicion(2, "J1=1,2 J2=7,8");
        t.FijarLider(J1);          // el anfitrion lleva la mazmorra (token antes de abrir: solo vale el Guardian/participante)
        t.Abrir();

        // Nada mas abrir, en la sala de entrada (reposo), le toca decidir al LIDER (no a un heroe).
        Assert.Equal(ClaseDePunto.Reposo, t.PuntoDeLider);
        Assert.Equal(J1, t.Expedicion.LiderVigente!.Lider);
        Assert.Empty(t.Turnos);    // todavia ningun turno de heroe
        t.ExigirJuegosIguales();

        var ordenes = LlevarLaMision(t);

        // La mision termino: la expedicion se cerro sola al llegar al pueblo.
        Assert.False(t.Expedicion.Abierta, t.Volcado);
        Assert.True(ordenes >= 8, $"Se esperaban al menos 8 ordenes de lider (navegacion + eventos + fin), hubo {ordenes}.");

        // Los dos juegos hicieron EXACTAMENTE lo mismo (orden a orden), y ninguna desincronizacion ni reparacion.
        var aplicadas = t.Ana.Juego!.Aplicadas.Select(a => a.Describir()).ToArray();
        Assert.Equal(aplicadas, t.Todos[1].Juego!.Aplicadas.Select(a => a.Describir()));
        Assert.Equal(t.Ordenadas.Select(c => c.Accion.Describir()), aplicadas);
        Assert.Equal(Enumerable.Range(1, t.Ordenadas.Count).Select(i => (uint)i), t.Ordenadas.Select(c => c.Seq)); // seq sin huecos
        Assert.Empty(t.Desincronizaciones);
        Assert.Equal(0, t.Expedicion.Reparaciones);

        // Paso por todos los eventos de mazmorra: curiosidad, botin, trampa, hambre, un combate, acampada, obstaculo.
        Assert.Contains(aplicadas, a => a.StartsWith("IrASala"));
        Assert.Contains(aplicadas, a => a.StartsWith("Curio"));
        Assert.Contains(aplicadas, a => a.StartsWith("Botin"));
        Assert.Contains(aplicadas, a => a.StartsWith("Trampa"));
        Assert.Contains(aplicadas, a => a.StartsWith("Hambre"));
        Assert.Contains(aplicadas, a => a.StartsWith("Obstaculo"));
        Assert.Contains(aplicadas, a => a == "Acampar");
        Assert.Contains(aplicadas, a => a == "Descanso");
        Assert.Contains(aplicadas, a => a == "FinDeMision");
        Assert.Contains(t.Ordenadas, c => c.Accion.Tipo == TipoAccion.Habilidad); // hubo combate por el camino
        Assert.Single(t.CombatesTerminados);
    }

    [Fact]
    public void Una_mision_entera_con_cuatro_jugadores_un_heroe_cada_uno()
    {
        var t = new MesaDeExpedicion(4, "J1=1 J2=2 J3=7 J4=8");
        t.FijarLider(J1);
        t.Abrir();
        Assert.Equal(ClaseDePunto.Reposo, t.PuntoDeLider);

        LlevarLaMision(t);

        Assert.False(t.Expedicion.Abierta, t.Volcado);
        var aplicadas = t.Ana.Juego!.Aplicadas.Select(a => a.Describir()).ToArray();
        Assert.All(t.Todos, x => Assert.Equal(aplicadas, x.Juego!.Aplicadas.Select(a => a.Describir())));
        Assert.Empty(t.Desincronizaciones);

        // En la acampada cada heroe lo llevo SU dueno: los COMMIT de campamento repartidos entre los cuatro.
        var dueno = new Dictionary<UidHeroe, IdJugador> { [H1] = J1, [H2] = J2, [H7] = J3, [H8] = J4 };
        var campamento = t.Ordenadas.Where(c => c.Accion.Tipo == TipoAccion.Campamento && c.Accion.Actor is not null).ToArray();
        Assert.Equal(4, campamento.Length); // cuatro heroes, cuatro habilidades de campamento
        Assert.All(campamento, c => Assert.Equal(dueno[c.Accion.Actor!.Value], c.Origen));
        Assert.Equal(4, campamento.Select(c => c.Origen).Distinct().Count()); // los cuatro jugadores decidieron en el campamento
    }

    [Fact]
    public void Una_orden_de_mazmorra_de_quien_no_es_lider_se_rechaza_con_su_motivo()
    {
        var t = new MesaDeExpedicion(2, "J1=1,2 J2=7,8");
        t.FijarLider(J1); // lleva Ana (J1)
        t.Abrir();
        Assert.Equal(J1, t.Expedicion.LiderVigente!.Lider);
        var beto = t.Todos[1];
        var rechazos = () => t.Rechazos.GetValueOrDefault(J2) ?? [];

        // Beto (no es lider) manda una orden de navegacion: NO_ERES_LIDER, y nada cambia.
        var antes = t.Ana.Juego!.Aplicadas.Count;
        t.M.Bucle.Ejecutar(() => beto.D.Expedicion.ProponerIntento(AccionIncursion.DeIrASala(Sala1)));
        Assert.Equal(MotivoRechazoIncursion.NoEresLider, rechazos()[^1].Motivo);
        Assert.Equal(antes, t.Ana.Juego.Aplicadas.Count);

        // Y una accion de COMBATE (con heroe) cuando lo que toca es decidir el lider: AccionInvalida.
        t.M.Bucle.Ejecutar(() => t.Ana.D.Expedicion.ProponerIntento(AccionIncursion.DePasar(H1)));
        Assert.Equal(MotivoRechazoIncursion.AccionInvalida, (t.Rechazos.GetValueOrDefault(J1) ?? [])[^1].Motivo);
        Assert.True(t.Expedicion.Fase == FaseDeExpedicion.Concedido, t.Volcado); // sigue esperando la orden del lider
    }

    [Fact]
    public void El_token_de_lider_se_cede_a_otro_jugador_que_pasa_a_llevar_la_mazmorra()
    {
        var t = new MesaDeExpedicion(2, "J1=1,2 J2=7,8");
        t.FijarLider(J1);
        t.Abrir();
        Assert.Equal(J1, t.Expedicion.LiderVigente!.Lider);

        // Ana cede el testigo a Beto (TOKEN_SET). El Guardian lo anota y, como ahora mismo decide el lider, re-concede.
        t.M.Bucle.Ejecutar(() => Assert.True(t.Ana.D.Sesion.EnviarAlGuardian(new MsjTestigoFija(IdSesion.Primera, J2))));
        t.M.Bucle.Drenar();
        Assert.Equal(J2, t.Expedicion.Lider);
        Assert.Equal(J2, t.Expedicion.LiderVigente!.Lider); // ahora decide Beto

        // Ahora la orden de Ana (ya NO lider) se rechaza, y la de Beto vale.
        t.M.Bucle.Ejecutar(() => t.Ana.D.Expedicion.ProponerIntento(AccionIncursion.DeIrASala(Sala1)));
        Assert.Equal(MotivoRechazoIncursion.NoEresLider, (t.Rechazos.GetValueOrDefault(J1) ?? [])[^1].Motivo);

        Assert.True(t.OrdenDeLider(AccionIncursion.DeIrASala(Sala1)), t.Volcado); // la da Beto, el lider vigente
        Assert.Contains(t.Ordenadas, c => c.Accion.Tipo == TipoAccion.IrASala && c.Origen == J2);
    }

    [Fact]
    public void Una_desincronizacion_en_navegacion_se_detecta_con_su_atribucion_y_se_repara()
    {
        var t = new MesaDeExpedicion(2, "J1=1,2 J2=7,8");
        t.FijarLider(J1);
        t.Abrir();
        var beto = t.Todos[1];

        // El juego de Beto deriva 'rules' TRAS sellar, en la proxima orden (una tirada que en el del Guardian no hubo).
        t.M.Bucle.Ejecutar(() => beto.Juego!.DerivarTrasSellar = ConjuntoDeAzar.Nombres.Rules);
        Assert.True(t.OrdenDeLider(AccionIncursion.DeIrASala(Sala1)), t.Volcado);

        // La barrera del siguiente punto (la curiosidad) lo canta: Beto difiere en el generador rules, y se repara.
        Assert.Contains(t.Desincronizaciones, d => d.Diferencias.Any(x => x.Jugador == J2 && x.Clase == ClaseDesincronizacion.Generador));
        Assert.True(t.Expedicion.Reparaciones >= 1, t.Volcado);
        Assert.True(t.Rondas.Count >= 2, t.Volcado); // apertura + reparacion

        // Tras la reparacion los dos juegos vuelven a ir iguales y la mision puede seguir.
        t.ExigirJuegosIguales();
        LlevarLaMision(t);
        Assert.False(t.Expedicion.Abierta, t.Volcado);
    }

    [Fact]
    public void Acampada_con_dos_duenos_cada_heroe_lo_decide_el_suyo_en_una_sola_pantalla()
    {
        var t = new MesaDeExpedicion(2, "J1=1,2 J2=7,8");
        t.FijarLider(J1);
        t.Abrir();

        // Llegar hasta el fin del primer combate (donde se puede acampar).
        Assert.True(t.OrdenDeLider(AccionIncursion.DeIrASala(Sala1)));
        Assert.True(t.OrdenDeLider(AccionIncursion.DeCuriosidad("altar", "mano")));
        Assert.True(t.OrdenDeLider(AccionIncursion.DeBotin("coger")));
        Assert.True(t.OrdenDeLider(AccionIncursion.DeTrampa("desarmar")));
        Assert.True(t.OrdenDeLider(AccionIncursion.DeHambre("comer")));
        t.JugarElCombate();
        Assert.Equal(ClaseDePunto.FinDeCombate, t.PuntoDeLider);

        // El lider acampa: ahora le toca a CADA heroe, por rango, y lo decide SU dueno (el reparto).
        Assert.True(t.OrdenDeLider(AccionIncursion.DeAcampar()), t.Volcado);
        var duenos = new List<IdJugador>();
        for (var i = 0; i < 4 && t.Expedicion.Fase == FaseDeExpedicion.Concedido && t.Expedicion.TurnoVigente is { } turno; i++)
        {
            Assert.True(t.Ana.Juego!.Mazmorra!.EnCampamento, t.Volcado); // es un turno de CAMPAMENTO, no de combate
            duenos.Add(turno.Dueno);
            Assert.True(t.Jugar(), t.Volcado);
        }

        // Pasaron los cuatro heroes, cada uno con su dueno (H1,H2 -> J1; H7,H8 -> J2), y luego el lider da el descanso.
        var campamento = t.Ordenadas.Where(c => c.Accion.Tipo == TipoAccion.Campamento && c.Accion.Actor is not null).ToArray();
        Assert.Equal(4, campamento.Length);
        Assert.All(campamento, c => Assert.Equal(c.Accion.Actor!.Value == H1 || c.Accion.Actor.Value == H2 ? J1 : J2, c.Origen));
        Assert.Contains(J1, campamento.Select(c => c.Origen));
        Assert.Contains(J2, campamento.Select(c => c.Origen));
        Assert.Equal(ClaseDePunto.DescansoDeCampamento, t.PuntoDeLider);
        t.ExigirJuegosIguales();
        Assert.Equal(1, t.Ana.Juego!.Mazmorra!.Acampadas);
    }

    [Fact]
    public void El_turno_del_lider_que_no_decide_avisa_y_pasa_al_Guardian_y_una_orden_tardia_se_rechaza()
    {
        // Plazo corto: aviso a los 2 s, cesion al Guardian a los 5 s.
        var t = new MesaDeExpedicion(2, "J1=1,2 J2=7,8",
            ajustar: c => c with { Expedicion = c.Expedicion with { AvisoDeTurno = TimeSpan.FromSeconds(2), PlazoDeTurno = TimeSpan.FromSeconds(5) } });
        t.FijarLider(J1); // Ana abre siendo lider para arrancar la navegacion
        t.Abrir();

        // Ana cede el testigo a Beto: ahora decide Beto (un FOLLOWER, al que si se le aplica el plazo).
        t.M.Bucle.Ejecutar(() => Assert.True(t.Ana.D.Sesion.EnviarAlGuardian(new MsjTestigoFija(IdSesion.Primera, J2))));
        t.M.Bucle.Drenar();
        Assert.Equal(J2, t.Expedicion.LiderVigente!.Lider);
        var turnoVencido = t.Expedicion.LiderVigente.Turno;

        // Beto NO decide. A los 2 s: AVISO. A los 5 s: el token pasa al Guardian (Ana), que ahora decide.
        var avisos = new List<(IdJugador, uint, bool)>();
        t.Expedicion.AlAvisarTurno += (d, turno, vencido) => avisos.Add((d, turno, vencido));
        t.M.Bucle.Avanzar(TimeSpan.FromSeconds(3));
        t.M.Bucle.Drenar();
        Assert.Contains(avisos, a => a == (J2, turnoVencido, false)); // aviso, todavia de Beto
        Assert.Equal(J2, t.Expedicion.LiderVigente!.Lider);          // sigue siendo suyo
        t.M.Bucle.Avanzar(TimeSpan.FromSeconds(3));
        t.M.Bucle.Drenar();
        Assert.Contains(avisos, a => a == (J2, turnoVencido, true));  // vencido
        Assert.Equal(J1, t.Expedicion.LiderVigente!.Lider);          // ahora decide el Guardian (Ana)
        Assert.True(t.Expedicion.LiderVigente.Turno > turnoVencido);

        // Una orden TARDIA de Beto (del turno vencido) se rechaza con un motivo claro: ya NO es el que decide (el
        // turno lo tiene el Guardian), asi que NoEresLider. El token sigue siendo de Beto: el proximo punto vuelve a el.
        t.M.Bucle.Ejecutar(() => t.Todos[1].D.Expedicion.ProponerIntento(AccionIncursion.DeIrASala(Sala1)));
        var motivo = (t.Rechazos.GetValueOrDefault(J2) ?? [])[^1].Motivo;
        Assert.True(motivo is MotivoRechazoIncursion.NoEresLider or MotivoRechazoIncursion.TurnoPasado, $"motivo {motivo}");
    }

    [Fact]
    public void Al_detener_por_cortacircuitos_se_re_retiene_la_entrada_hasta_reanudar()
    {
        // Como la prueba de combate que detiene (limite 1), pero ademas se comprueba la RE-RETENCION de la entrada.
        var t = new MesaDeExpedicion(2, "J1=1,2 J2=7,8", c => c with { Expedicion = c.Expedicion with { MaxReparacionesPorMision = 1 } });
        var (a, b) = (t.Ana, t.Todos[1]);
        t.Abrir();
        t.EmpezarCombate(4);

        // Varias diferencias DURAS seguidas (Beto no aplica): degradado y, pasado el limite, DETENIDA.
        for (var i = 0; i < 5 && t.Paradas.Count == 0; i++)
        {
            b.Juego!.FalloSiguiente = FalloDeAplicacion.NoAplicar;
            Assert.True(t.Jugar(), t.Volcado);
        }

        Assert.Single(t.Paradas);
        Assert.Equal(FaseDeExpedicion.Detenida, t.Expedicion.Fase);

        // [H4a] Al DETENER, la entrada de los dos juegos queda RE-RETENIDA (lo ultimo mandado: bloquear).
        Assert.All(new[] { a, b }, x => Assert.True(x.Juego!.EntradaBloqueada, $"{x.D.Sesion.Yo} deberia tener la entrada bloqueada.{Environment.NewLine}{t.Volcado}"));
        Assert.All(new[] { a, b }, x => Assert.Equal("bloquear", x.Juego!.Llamadas.Last(l => l is "bloquear" or "desbloquear")));

        // Reanudar a mano: la entrada se libera (ultimo = desbloquear) y la expedicion deja de estar detenida.
        var r = t.M.Esperar(a.D.Bucle.EncolarAsync(() => a.D.Expedicion.ReanudarAsync()).Unwrap());
        t.M.Bucle.Drenar();
        Assert.True(r.Ok, r.Detalle + Environment.NewLine + t.Volcado);
        Assert.All(new[] { a, b }, x => Assert.False(x.Juego!.EntradaBloqueada, $"{x.D.Sesion.Yo} deberia tener la entrada libre tras reanudar.{Environment.NewLine}{t.Volcado}"));
        Assert.NotEqual(FaseDeExpedicion.Detenida, t.Expedicion.Fase);
    }
}
