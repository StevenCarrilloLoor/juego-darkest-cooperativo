using DDCoop.Demonio;

namespace DDCoop.Demonio.Pruebas;

/// <summary>
/// [E3a] Varios demonios ENTEROS (la composicion de verdad sobre la red en memoria y un bucle manual), cada uno con
/// un <see cref="JuegoDoble"/> que lleva dentro una mazmorra simulada determinista. Ana es el anfitrion (Guardian).
/// </summary>
internal sealed class MesaDeExpedicion
{
    private static readonly string[] Hosts = ["a", "b", "c", "d"];
    private static readonly string[] Nombres = ["Ana", "Beto", "Caro", "Dani"];

    public Mesa M { get; } = new();
    public Maquina Ana { get; }
    public List<Maquina> Todos { get; } = new();

    /// <summary>Lo que ve el Guardian, en orden.</summary>
    public List<MsjTurnoConcede> Turnos { get; } = new();
    public List<MsjIncursionConfirma> Ordenadas { get; } = new();
    public List<MsjIncursionDesinc> Desincronizaciones { get; } = new();
    public List<MsjBarreraCarga> Rondas { get; } = new();
    public List<uint> CombatesTerminados { get; } = new();
    public List<string> Paradas { get; } = new();

    /// <summary>Los rechazos que recibe cada jugador (por su id).</summary>
    public Dictionary<IdJugador, List<MsjIncursionRechaza>> Rechazos { get; } = new();

    /// <summary>Las pausas de las que se entera cada jugador.</summary>
    public Dictionary<IdJugador, List<MsjJugadorEnPausa>> Pausas { get; } = new();

    public MesaDeExpedicion(int jugadores, string reparto, Func<ConfiguracionDemonio, ConfiguracionDemonio>? ajustar = null, int derivaDeGuid = 0)
    {
        Ana = M.Iniciar(M.Crear(Hosts[0], Nombres[0], ModoDeArranque.Crear, ajustar: ajustar));
        Ana.Juego!.DerivaDeGuidAlCargar = derivaDeGuid;
        M.Bucle.Ejecutar(() => Ana.Juego.EmpezarMazmorra(Ana.Perfil, 1, 2, 7, 8)); // Ana ya esta dentro de la mazmorra
        Escuchar(Ana);
        for (var i = 1; i < jugadores; i++) Unir(i, ajustar, derivaDeGuid);
        if (reparto.Length > 0)
            M.Bucle.Ejecutar(() => Assert.True(Ana.D.Expedicion.FijarReparto(RepartoDeHeroes.Analizar(reparto.Split(' '))).Ok));

        var e = Ana.D.Expedicion;
        e.AlConcederTurno += Turnos.Add;
        e.AlOrdenar += Ordenadas.Add;
        e.AlDiferir += Desincronizaciones.Add;
        e.AlSincronizar += Rondas.Add;
        e.AlAcabarCombate += CombatesTerminados.Add;
        e.AlDetener += Paradas.Add;
    }

    public Maquina Unir(int indice, Func<ConfiguracionDemonio, ConfiguracionDemonio>? ajustar = null, int derivaDeGuid = 0)
    {
        var x = M.Arrancar(Hosts[indice], Nombres[indice], ModoDeArranque.Unirse, ajustar: ajustar);
        x.Juego!.DerivaDeGuidAlCargar = derivaDeGuid;
        Escuchar(x);
        return x;
    }

    private void Escuchar(Maquina x)
    {
        Todos.Add(x);
        x.D.Expedicion.AlRechazar += r => De(Rechazos, x.D.Sesion.Yo).Add(r);
        x.D.Expedicion.AlPausar += p => De(Pausas, x.D.Sesion.Yo).Add(p);
    }

    private static List<T> De<T>(Dictionary<IdJugador, List<T>> tabla, IdJugador jugador)
    {
        if (!tabla.TryGetValue(jugador, out var lista)) tabla[jugador] = lista = new List<T>();
        return lista;
    }

    public CoordinadorDeExpedicion Expedicion => Ana.D.Expedicion;

    public Maquina De(IdJugador jugador) => Todos.Single(x => x.D.Sesion.Yo == jugador);

    /// <summary>Los que tienen el juego dentro de la mazmorra simulada.</summary>
    public IEnumerable<Maquina> Dentro => Todos.Where(x => x.Juego!.Mazmorra is not null);

    public void Abrir()
    {
        var r = M.Esperar(Ana.D.Bucle.EncolarAsync(() => Ana.D.Expedicion.AbrirAsync()).Unwrap());
        M.Bucle.Drenar();
        Assert.True(r.Ok, r.Detalle + Environment.NewLine + M.Registro.Volcado());
    }

    /// <summary>El grupo entra en una sala con monstruos: en CADA juego (cada uno anda hasta ella por su cuenta).</summary>
    public void EmpezarCombate(int monstruos = 2) =>
        M.Bucle.Ejecutar(() =>
        {
            foreach (var x in Dentro.ToArray()) x.Juego!.EmpezarCombate(monstruos);
        });

    /// <summary>El dueno del turno vigente «pulsa» en SU juego. False si nadie tiene turno.</summary>
    public bool Jugar()
    {
        if (Expedicion.Fase != FaseDeExpedicion.Concedido || Expedicion.TurnoVigente is not { } turno) return false;
        var dueno = De(turno.Dueno);
        M.Bucle.Ejecutar(() => Assert.NotNull(dueno.Juego!.JugarTurnoLocal()));
        return true;
    }

    // ---------------------------------------------------------------------------------------------------------
    // [H4a] MAZMORRA FUERA DE COMBATE
    // ---------------------------------------------------------------------------------------------------------

    /// <summary>[H4a] El Guardian fija el token de lider.</summary>
    public void FijarLider(IdJugador lider) =>
        M.Bucle.Ejecutar(() => Assert.True(Ana.D.Expedicion.FijarLider(lider).Ok, Volcado));

    /// <summary>[H4a] El LIDER vigente «pulsa» una orden de mazmorra en SU juego (como si navegara). False si ahora no
    /// le toca al lider.</summary>
    public bool OrdenDeLider(AccionIncursion orden)
    {
        if (Expedicion.Fase != FaseDeExpedicion.Concedido || Expedicion.LiderVigente is not { } concede) return false;
        var lider = De(concede.Lider);
        M.Bucle.Ejecutar(() => Assert.NotNull(lider.Juego!.JugarOrdenDeLider(orden)));
        return true;
    }

    /// <summary>[H4a] La clase del punto en que decide el lider ahora mismo (null si ahora no decide el lider).</summary>
    public ClaseDePunto? PuntoDeLider => Expedicion.Fase == FaseDeExpedicion.Concedido ? Expedicion.LiderVigente?.Punto : null;

    /// <summary>Juega turnos hasta que el combate en curso termina (en el Guardian y en todos).</summary>
    public void JugarElCombate(int maximo = 200)
    {
        var antes = CombatesTerminados.Count;
        for (var i = 0; i < maximo && CombatesTerminados.Count == antes; i++)
            Assert.True(Jugar(), $"Nadie tiene turno y el combate no ha terminado: {Expedicion.Describir()}{Environment.NewLine}{M.Registro.Volcado()}");
        Assert.True(CombatesTerminados.Count > antes, "El combate no termino." + Environment.NewLine + M.Registro.Volcado());
    }

    /// <summary>Todos los juegos que estan dentro tienen la misma mazmorra, la misma huella de estado y el mismo azar.</summary>
    public void ExigirJuegosIguales()
    {
        var referencia = Ana.Juego!;
        foreach (var x in Dentro)
        {
            Assert.Equal(referencia.Mazmorra!.Describir(), x.Juego!.Mazmorra!.Describir());
            Assert.Equal(referencia.Mazmorra.Huella(), x.Juego.Mazmorra.Huella());
            Assert.Equal(referencia.Azar, x.Juego.Azar);
        }
    }

    public string Volcado => M.Registro.Volcado();
}

/// <summary>
/// [E3a] LA EXPEDICION POR DECISIONES, con dobles: el demonio entero (sesion, registro ordenado, blobs, partida y
/// expedicion) y un juego de mentira determinista por jugador. Lo mismo con dos PROCESOS:
/// <c>herramientas\e2e_h3_dobles\e2e_h3_dobles.ps1</c>. Con el juego real: paquete E3b.
/// </summary>
public class ExpedicionPruebas
{
    private static readonly IdJugador J1 = Mesa.J1, J2 = Mesa.J2, J3 = Mesa.J3, J4 = Mesa.J4;
    private static readonly UidHeroe H1 = new(1), H2 = new(2), H7 = new(7), H8 = new(8);

    [Fact]
    public void Un_combate_entero_con_dos_jugadores_sale_igual_en_los_dos_juegos_y_cada_uno_decide_por_sus_heroes()
    {
        var t = new MesaDeExpedicion(2, "J1=1,2 J2=7,8");
        var (a, b) = (t.Ana, t.Todos[1]);
        Assert.Null(b.Juego!.Mazmorra); // Beto esta en el menu, sin la partida

        t.Abrir();

        // ABRIR = una ronda de sincronizacion: por defecto recargan TODOS, tambien el Guardian (quedan como gemelas).
        var ronda = Assert.Single(t.Rondas);
        Assert.Equal((1u, MotivoDeSincronizacion.Apertura, 0u), (ronda.Ronda, ronda.Motivo, ronda.Seq));
        Assert.Equal(new[] { J1, J2 }, ronda.Recargan);
        Assert.Equal(new[] { "guardar", "bloquear", "soltar-perfil", "cargar", "sellar", "desbloquear" }, a.Juego!.Llamadas.Where(l => !l.StartsWith("captura")));
        Assert.Equal(new[] { "bloquear", "soltar-perfil", "cargar", "sellar", "desbloquear" }, b.Juego.Llamadas.Where(l => !l.StartsWith("captura")));
        Assert.All(new[] { a, b }, x => Assert.Equal("captura-retenida", x.Juego!.Llamadas[0])); // lo primero: nadie confirma nada en su juego
        Assert.All(new[] { a, b }, x => Assert.Equal(ModoDeCaptura.Retenida, x.Juego!.Captura.Modo));
        Assert.Equal(new[] { J2 }, t.Expedicion.Participantes);
        Assert.All(new[] { a, b }, x => Assert.False(x.D.Expedicion.Sincronizando));
        Assert.All(new[] { a, b }, x => Assert.Equal((true, 1u), (x.D.LibroDeExpedicion.Abierta, x.D.LibroDeExpedicion.Mision)));
        Assert.Equal("H1=J1 H2=J1 H7=J2 H8=J2", RepartoDeHeroes.Describir(b.D.LibroDeExpedicion.Reparto)); // el reparto lo ven todos: va en el registro
        t.ExigirJuegosIguales();
        Assert.Equal(FaseDeExpedicion.EsperandoBarreras, t.Expedicion.Fase); // en reposo: nadie tiene turno
        Assert.Empty(t.Turnos);

        t.EmpezarCombate();
        Assert.Equal(FaseDeExpedicion.Concedido, t.Expedicion.Fase);
        t.JugarElCombate();

        // Lo mismo en los dos juegos: la mazmorra, la huella de estado, los generadores y lo que se les mando aplicar.
        t.ExigirJuegosIguales();
        Assert.False(a.Juego.Mazmorra!.EnCombate);
        Assert.NotEmpty(t.Ordenadas);
        Assert.Equal(a.Juego.Aplicadas.Select(x => x.Describir()), b.Juego.Aplicadas.Select(x => x.Describir()));
        Assert.Equal(t.Ordenadas.Select(c => c.Accion.Describir()), a.Juego.Aplicadas.Select(x => x.Describir()));
        Assert.Equal(Enumerable.Range(1, t.Ordenadas.Count).Select(i => (uint)i), t.Ordenadas.Select(c => c.Seq)); // seq sin huecos
        Assert.Equal((uint)t.Ordenadas.Count, a.D.Expedicion.SeqAplicado);
        Assert.Equal((uint)t.Ordenadas.Count, b.D.Expedicion.SeqAplicado);

        // PROPIEDAD Y TURNO: cada turno se concedio al dueno del reparto y la accion la propuso el.
        Assert.All(t.Turnos, x => Assert.Equal(x.Actor == H1 || x.Actor == H2 ? J1 : J2, x.Dueno));
        Assert.All(t.Ordenadas, c => Assert.Equal(c.Accion.Actor == H1 || c.Accion.Actor == H2 ? J1 : J2, c.Origen));
        Assert.Contains(t.Ordenadas, c => c.Origen == J1);
        Assert.Contains(t.Ordenadas, c => c.Origen == J2);

        // AZAR: antes de cada accion TODOS sellaron el conjunto del commit (ademas del de la apertura).
        Assert.All(new[] { a, b }, x => Assert.Equal(t.Ordenadas.Select(c => c.Previa), x.Juego!.Sellados.Skip(1)));
        Assert.All(t.Ordenadas, c => Assert.NotNull(c.Previa[ConjuntoDeAzar.Nombres.Battle]));

        // Ni una diferencia, ni una reparacion; y nadie confirmo nada fuera de su turno.
        Assert.Empty(t.Desincronizaciones);
        Assert.Equal(0, t.Expedicion.Reparaciones);
        Assert.False(t.M.Registro.Hay("DESINCRONIZACION"));
        Assert.Single(t.Rondas);
        Assert.Equal(ModoDeExpedicion.Normal, a.D.LibroDeExpedicion.Modo);
        Assert.Empty(a.Juego.Retenidas);
        Assert.Empty(b.Juego.Retenidas);

        // Cerrar: todos vuelven a jugar con normalidad.
        t.M.Bucle.Ejecutar(() => Assert.True(t.Expedicion.Cerrar("fin de la prueba").Ok));
        Assert.All(new[] { a, b }, x => Assert.False(x.D.LibroDeExpedicion.Abierta));
        Assert.All(new[] { a, b }, x => Assert.Equal(ModoDeCaptura.Libre, x.Juego!.Captura.Modo));
    }

    [Fact]
    public void Dos_combates_seguidos_con_cuatro_jugadores_un_heroe_cada_uno()
    {
        var t = new MesaDeExpedicion(4, "J1=1 J2=2 J3=7 J4=8");
        t.Abrir();
        Assert.Equal(new[] { J2, J3, J4 }, t.Expedicion.Participantes.OrderBy(j => j));
        Assert.Equal(new[] { J1, J2, J3, J4 }, Assert.Single(t.Rondas).Recargan);

        t.EmpezarCombate(3);
        t.JugarElCombate();
        t.ExigirJuegosIguales();
        var delPrimero = t.Ordenadas.Count;
        Assert.Equal(FaseDeExpedicion.EsperandoBarreras, t.Expedicion.Fase);

        t.EmpezarCombate(2); // el siguiente: el seq sigue
        t.JugarElCombate();
        t.ExigirJuegosIguales();
        Assert.True(t.Ordenadas.Count > delPrimero);
        Assert.Equal(2, t.CombatesTerminados.Count);
        Assert.Equal(2, t.Ana.Juego!.Mazmorra!.Combates);

        // Cada heroe lo llevo SU jugador, y los cuatro juegos aplicaron exactamente lo mismo.
        var dueno = new Dictionary<UidHeroe, IdJugador> { [H1] = J1, [H2] = J2, [H7] = J3, [H8] = J4 };
        Assert.All(t.Ordenadas, c => Assert.Equal(dueno[c.Accion.Actor!.Value], c.Origen));
        Assert.True(t.Ordenadas.Select(c => c.Origen).Distinct().Count() >= 3, "Tendrian que haber decidido al menos tres jugadores.");
        var aplicadas = t.Ana.Juego.Aplicadas.Select(x => x.Describir()).ToArray();
        Assert.All(t.Todos, x => Assert.Equal(aplicadas, x.Juego!.Aplicadas.Select(y => y.Describir())));
        Assert.All(t.Todos, x => Assert.Equal((uint)t.Ordenadas.Count, x.D.Expedicion.SeqAplicado));
        Assert.Empty(t.Desincronizaciones);
        Assert.Single(t.Rondas);
    }

    [Fact]
    public void Una_intencion_fuera_de_turno_o_de_un_heroe_ajeno_se_rechaza_con_su_motivo_y_no_cambia_nada()
    {
        var t = new MesaDeExpedicion(2, "J1=1,2 J2=7,8");
        var (a, b) = (t.Ana, t.Todos[1]);
        t.Abrir();
        t.EmpezarCombate();
        var turno = t.Expedicion.TurnoVigente!;
        var (duenoDelTurno, elOtro) = turno.Dueno == J1 ? (a, b) : (b, a);
        var (mio, ajeno) = turno.Dueno == J1 ? (turno.Actor == H1 ? H2 : H1, H7) : (turno.Actor == H7 ? H8 : H7, H1);
        var estado = a.Juego!.Mazmorra!.Describir();
        var rechazosDelOtro = () => t.Rechazos.GetValueOrDefault(elOtro.D.Sesion.Yo) ?? [];
        var rechazosDelDueno = () => t.Rechazos.GetValueOrDefault(duenoDelTurno.D.Sesion.Yo) ?? [];

        // 1) El que NO tiene el turno pulsa en su juego: su juego lo retiene y no sale ninguna intencion.
        t.M.Bucle.Ejecutar(() => elOtro.Juego!.JugarTurnoLocal());
        Assert.Single(elOtro.Juego!.Retenidas);
        Assert.Empty(rechazosDelOtro());

        // 2) Aunque su demonio la mandara (un cliente con fallos o tramposo): HEROE AJENO.
        t.M.Bucle.Ejecutar(() => elOtro.D.Expedicion.ProponerIntento(AccionIncursion.DePasar(turno.Actor)));
        Assert.Equal(MotivoRechazoIncursion.HeroeAjeno, rechazosDelOtro()[^1].Motivo);

        // 3) Con un heroe SUYO, pero al que no le toca: FUERA DE TURNO.
        var suyo = turno.Dueno == J1 ? H7 : H1;
        t.M.Bucle.Ejecutar(() => elOtro.D.Expedicion.ProponerIntento(AccionIncursion.DePasar(suyo)));
        Assert.Equal(MotivoRechazoIncursion.FueraDeTurno, rechazosDelOtro()[^1].Motivo);
        Assert.Contains(turno.Actor.ToString(), rechazosDelOtro()[^1].Detalle);

        // 4) El dueno del turno, con OTRO heroe suyo (fuera de turno) y con uno que no es suyo (ajeno).
        t.M.Bucle.Ejecutar(() => duenoDelTurno.D.Expedicion.ProponerIntento(AccionIncursion.DePasar(mio)));
        Assert.Equal(MotivoRechazoIncursion.FueraDeTurno, rechazosDelDueno()[^1].Motivo);
        t.M.Bucle.Ejecutar(() => duenoDelTurno.D.Expedicion.ProponerIntento(AccionIncursion.DePasar(ajeno)));
        Assert.Equal(MotivoRechazoIncursion.HeroeAjeno, rechazosDelDueno()[^1].Motivo);

        // 5) Una intencion de un turno que ya paso, y una sin heroe.
        t.M.Bucle.Ejecutar(() => duenoDelTurno.D.Sesion.EnviarAlGuardian(new MsjIncursionIntento(IdSesion.Primera, 99, turno.Turno + 7, AccionIncursion.DePasar(turno.Actor))));
        Assert.Equal((MotivoRechazoIncursion.TurnoPasado, 99u), (rechazosDelDueno()[^1].Motivo, rechazosDelDueno()[^1].SeqCliente));
        t.M.Bucle.Ejecutar(() => duenoDelTurno.D.Sesion.EnviarAlGuardian(new MsjIncursionIntento(IdSesion.Primera, 100, turno.Turno, new AccionIncursion(TipoAccion.Pasar, null, "", [], "", "", 0, []))));
        Assert.Equal(MotivoRechazoIncursion.AccionInvalida, rechazosDelDueno()[^1].Motivo);

        // NADA HA CAMBIADO: ninguna accion ordenada ni aplicada, el mismo turno, la misma mazmorra; y el dueno puede decidir.
        Assert.Empty(t.Ordenadas);
        Assert.All(new[] { a, b }, x => Assert.Empty(x.Juego!.Aplicadas));
        Assert.Equal((FaseDeExpedicion.Concedido, 0u), (t.Expedicion.Fase, t.Expedicion.Seq));
        Assert.Equal(turno, t.Expedicion.TurnoVigente);
        Assert.Equal(estado, a.Juego.Mazmorra.Describir());
        t.ExigirJuegosIguales();
        Assert.Equal(ModoDeCaptura.Captura, duenoDelTurno.Juego!.Captura.Modo);
        Assert.Equal(ModoDeCaptura.Retenida, elOtro.Juego.Captura.Modo);
        Assert.Equal(6, t.M.Registro.Cuenta("INTENTO_NO_ADMITIDO"));

        // 6) Con una accion ORDENADA y a medio aplicar (barrera pendiente), otra intencion no entra.
        var aplicando = new TaskCompletionSource();
        elOtro.Juego.Pausa = paso => paso == "aplicar" ? aplicando.Task : null;
        Assert.True(t.Jugar());
        Assert.Single(t.Ordenadas);
        Assert.Equal(FaseDeExpedicion.EsperandoBarreras, t.Expedicion.Fase);
        t.M.Bucle.Ejecutar(() => duenoDelTurno.D.Expedicion.ProponerIntento(AccionIncursion.DePasar(turno.Actor)));
        Assert.Equal(MotivoRechazoIncursion.BarreraPendiente, rechazosDelDueno()[^1].Motivo);
        elOtro.Juego.Pausa = null;
        aplicando.SetResult();
        Assert.True(t.M.Bucle.DrenarHasta(() => elOtro.Juego.Aplicadas.Count == 1, TimeSpan.FromSeconds(10)), t.Volcado);
        t.M.Bucle.Drenar();
        t.ExigirJuegosIguales();
        Assert.Empty(t.Desincronizaciones);

        // Y la partida sigue hasta el final.
        t.JugarElCombate();
        t.ExigirJuegosIguales();
    }

    [Fact]
    public void Una_accion_perdida_se_detecta_por_el_plazo_de_la_barrera_se_repara_sola_y_se_sigue_en_el_mismo_seq()
    {
        var t = new MesaDeExpedicion(2, "J1=1,2 J2=7,8");
        var (a, b) = (t.Ana, t.Todos[1]);
        t.Abrir();
        t.EmpezarCombate();

        // El juego de Beto se TRAGA la proxima accion: dice que la aplico y no hace nada.
        b.Juego!.FalloSiguiente = FalloDeAplicacion.Perder;
        Assert.True(t.Jugar());
        Assert.Single(t.Ordenadas);
        Assert.NotEqual(a.Juego!.Mazmorra!.Huella(), b.Juego.Mazmorra!.Huella()); // ya no estan igual
        Assert.Equal(FaseDeExpedicion.EsperandoBarreras, t.Expedicion.Fase);
        Assert.Empty(t.Desincronizaciones); // aun no ha vencido el plazo: puede que solo vaya lento

        t.M.Bucle.Avanzar(a.D.Configuracion.Tiempos.PlazoDeBarrera - TimeSpan.FromSeconds(1));
        Assert.Empty(t.Desincronizaciones);
        t.M.Bucle.Avanzar(TimeSpan.FromSeconds(2));
        Assert.True(t.M.Bucle.DrenarHasta(() => t.Expedicion.Fase is FaseDeExpedicion.Concedido or FaseDeExpedicion.EsperandoBarreras && t.Rondas.Count == 2 && !b.D.Expedicion.Sincronizando,
            TimeSpan.FromSeconds(10)), t.Volcado);
        t.M.Bucle.Drenar();

        // ATRIBUCION: quien (J2) y en que (no mando su barrera).
        var aviso = Assert.Single(t.Desincronizaciones);
        var diferencia = Assert.Single(aviso.Diferencias);
        Assert.Equal((J2, ClaseDesincronizacion.SinBarrera, "sinbarrera"), (diferencia.Jugador, diferencia.Clase, diferencia.Causa));
        Assert.Equal((1u, DecisionAnteDiferencia.Reparar, ModoDeExpedicion.Normal, 1u), (aviso.Reparacion, aviso.Decision, aviso.Modo, aviso.Seq));
        Assert.Contains(t.M.Registro.Sucesos, s => s.Codigo == "DESINCRONIZACION" && s.Texto.Contains("J2 difiere en sinbarrera"));

        // REPARACION: ronda 2, en el MISMO seq; los dos juegos vuelven a estar iguales y el siguiente turno se concede.
        var ronda = t.Rondas[1];
        Assert.Equal((2u, MotivoDeSincronizacion.Reparacion, 1u), (ronda.Ronda, ronda.Motivo, ronda.Seq));
        Assert.Equal((1u, 1u), (a.D.Expedicion.SeqAplicado, b.D.Expedicion.SeqAplicado));
        Assert.Equal(1, t.Expedicion.Reparaciones);
        t.ExigirJuegosIguales();
        Assert.Equal(FaseDeExpedicion.Concedido, t.Expedicion.Fase);

        t.JugarElCombate();
        t.ExigirJuegosIguales();
        Assert.Single(t.Desincronizaciones);
        Assert.Equal(ModoDeExpedicion.Normal, a.D.LibroDeExpedicion.Modo);
        Assert.Equal(Enumerable.Range(1, t.Ordenadas.Count).Select(i => (uint)i), t.Ordenadas.Select(c => c.Seq));
    }

    [Fact]
    public void Si_un_juego_dice_que_no_pudo_aplicar_se_repara_en_el_acto_y_si_no_pudo_ninguno_el_turno_se_concede_otra_vez()
    {
        var t = new MesaDeExpedicion(2, "J1=1,2 J2=7,8");
        var (a, b) = (t.Ana, t.Todos[1]);
        t.Abrir();
        t.EmpezarCombate();

        // Uno no puede: reparacion inmediata (no hace falta esperar al plazo).
        b.Juego!.FalloSiguiente = FalloDeAplicacion.NoAplicar;
        Assert.True(t.Jugar());
        var diferencia = Assert.Single(Assert.Single(t.Desincronizaciones).Diferencias);
        Assert.Equal((J2, ClaseDesincronizacion.NoAplicada), (diferencia.Jugador, diferencia.Clase));
        Assert.Contains("fallo provocado", diferencia.Obtenido);
        Assert.Equal(2, t.Rondas.Count);
        t.ExigirJuegosIguales();

        // NINGUNO puede (un objetivo que no existe en ningun juego): no es una desincronizacion. Se avisa y se repite el turno.
        var turno = t.Expedicion.TurnoVigente!;
        var dueno = t.De(turno.Dueno);
        var estado = a.Juego!.Mazmorra!.Describir();
        t.M.Bucle.Ejecutar(() => dueno.D.Expedicion.ProponerIntento(AccionIncursion.DeHabilidad(turno.Actor, 1, "golpe", RefActor.DeMonstruo(999, 1))));
        Assert.Single(t.Desincronizaciones);
        Assert.Equal(2, t.Rondas.Count);
        var rechazo = t.Rechazos[turno.Dueno][^1];
        Assert.Equal(MotivoRechazoIncursion.NoAplicable, rechazo.Motivo);
        Assert.Contains("guid 999", rechazo.Detalle);
        Assert.Equal(estado, a.Juego.Mazmorra.Describir());
        var repetido = t.Expedicion.TurnoVigente!;
        Assert.Equal((turno.Actor, turno.Dueno, turno.Turno + 1), (repetido.Actor, repetido.Dueno, repetido.Turno));
        Assert.Equal(1, t.M.Registro.Cuenta("ACCION_NO_APLICABLE"));

        // Y un objetivo que SI existe pero no esta en el rango que dice quien lo capturo: tampoco se aplica en ninguno.
        var monstruo = a.Juego.Mazmorra.MonstruosVivos.First();
        t.M.Bucle.Ejecutar(() => dueno.D.Expedicion.ProponerIntento(
            AccionIncursion.DeHabilidad(turno.Actor, 1, "golpe", RefActor.DeMonstruo(monstruo.Guid, (byte)(monstruo.Rango + 1)))));
        Assert.Contains("no en el", t.Rechazos[turno.Dueno][^1].Detalle);
        Assert.Single(t.Desincronizaciones);

        t.JugarElCombate();
        t.ExigirJuegosIguales();
    }

    [Fact]
    public void Una_deriva_de_generador_antes_del_commit_la_corrige_el_sellado_y_despues_la_canta_la_barrera_y_se_repara()
    {
        var t = new MesaDeExpedicion(2, "J1=1,2 J2=7,8");
        var (a, b) = (t.Ana, t.Todos[1]);
        t.Abrir();
        t.EmpezarCombate();

        // ANTES del commit: el generador de Beto ha tirado de mas (un ladrido, un reloj). El sellado lo iguala.
        t.M.Bucle.Ejecutar(() => b.Juego!.Derivar(ConjuntoDeAzar.Nombres.Rules));
        Assert.NotEqual(a.Juego!.Azar, b.Juego!.Azar);
        Assert.True(t.Jugar());
        Assert.Empty(t.Desincronizaciones);
        t.ExigirJuegosIguales();

        // DESPUES de sellar (durante el tramo): ya no lo corrige nadie; la barrera lo canta con su NOMBRE.
        b.Juego.DerivarTrasSellar = ConjuntoDeAzar.Nombres.Rules;
        Assert.True(t.Jugar());
        var aviso = Assert.Single(t.Desincronizaciones);
        Assert.All(aviso.Diferencias, d => Assert.Equal(J2, d.Jugador));
        var delGenerador = aviso.Diferencias.First(d => d.Clase == ClaseDesincronizacion.Generador);
        Assert.Equal(("rules", "generador:rules"), (delGenerador.Clave, delGenerador.Causa));
        Assert.NotEqual(delGenerador.Esperado, delGenerador.Obtenido);
        Assert.Equal(DecisionAnteDiferencia.Reparar, aviso.Decision);
        Assert.Contains(t.M.Registro.Sucesos, s => s.Codigo == "DESINCRONIZACION" && s.Texto.Contains("El generador rules de J2 vale"));

        // Reparada: ronda 2 en el mismo seq, y los dos juegos iguales otra vez.
        Assert.Equal((2, 2u, 2u), (t.Rondas.Count, t.Rondas[1].Seq, b.D.Expedicion.SeqAplicado));
        t.ExigirJuegosIguales();
        t.JugarElCombate();
        t.ExigirJuegosIguales();
        Assert.Single(t.Desincronizaciones);
        Assert.Equal(ModoDeExpedicion.Normal, a.D.LibroDeExpedicion.Modo);
    }

    [Fact]
    public void Aplicar_mal_una_accion_lo_canta_el_resumen_del_tramo_con_su_primera_linea_distinta()
    {
        var t = new MesaDeExpedicion(2, "J1=1,2 J2=7,8");
        var (a, b) = (t.Ana, t.Todos[1]);
        t.Abrir();
        t.EmpezarCombate();
        b.Juego!.FalloSiguiente = FalloDeAplicacion.AplicarMal; // su juego PASA en vez de golpear
        Assert.True(t.Jugar());

        var aviso = Assert.Single(t.Desincronizaciones);
        var delResumen = aviso.Diferencias.First(d => d.Clase == ClaseDesincronizacion.Resumen);
        Assert.Equal((J2, "resumen"), (delResumen.Jugador, delResumen.Causa));
        Assert.True(delResumen.Linea >= 0);
        Assert.NotEqual(delResumen.Esperado, delResumen.Obtenido);
        Assert.Contains($"difiere en la linea {delResumen.Linea}", delResumen.Texto);
        Assert.Contains(aviso.Diferencias, d => d.Clase == ClaseDesincronizacion.Estado); // y la huella de estado tambien

        Assert.Equal(2, t.Rondas.Count);
        t.ExigirJuegosIguales();
        t.JugarElCombate();
        t.ExigirJuegosIguales();
    }

    [Fact]
    public void Dos_reparaciones_seguidas_por_la_misma_causa_pasan_a_modo_degradado_con_trasplante_al_empezar_y_al_acabar_cada_combate()
    {
        var t = new MesaDeExpedicion(2, "J1=1,2 J2=7,8");
        var (a, b) = (t.Ana, t.Todos[1]);
        t.Abrir();
        t.EmpezarCombate(4); // largo: que de tiempo

        // Dos derivas seguidas del mismo generador.
        b.Juego!.DerivarTrasSellar = ConjuntoDeAzar.Nombres.Rules;
        Assert.True(t.Jugar());
        Assert.Equal((1, ModoDeExpedicion.Normal), (t.Desincronizaciones.Count, a.D.LibroDeExpedicion.Modo));
        b.Juego.DerivarTrasSellar = ConjuntoDeAzar.Nombres.Rules;
        Assert.True(t.Jugar());

        // CORTACIRCUITOS: la segunda se repara igual, pero la expedicion queda DEGRADADA, y lo saben todos.
        Assert.Equal(2, t.Desincronizaciones.Count);
        Assert.Equal((2u, DecisionAnteDiferencia.Reparar, ModoDeExpedicion.Degradado), (t.Desincronizaciones[1].Reparacion, t.Desincronizaciones[1].Decision, t.Desincronizaciones[1].Modo));
        Assert.All(new[] { a, b }, x => Assert.Equal(ModoDeExpedicion.Degradado, x.D.LibroDeExpedicion.Modo));
        Assert.Contains("dos reparaciones seguidas por la misma causa: generador:rules", b.D.LibroDeExpedicion.CausaDelModo);
        Assert.Equal(1, t.M.Registro.Cuenta("MODO_DEGRADADO"));
        Assert.Equal(3, t.Rondas.Count); // apertura + dos reparaciones
        t.ExigirJuegosIguales();

        // EN DEGRADADO una diferencia BLANDA (un generador) se anota con su atribucion y NO se repara...
        b.Juego.DerivarTrasSellar = ConjuntoDeAzar.Nombres.Rules;
        Assert.True(t.Jugar());
        Assert.Equal(3, t.Desincronizaciones.Count);
        Assert.Equal(DecisionAnteDiferencia.SoloAnotar, t.Desincronizaciones[2].Decision);
        Assert.Equal(3, t.Rondas.Count);
        Assert.Equal(2, t.Expedicion.Reparaciones);

        // ... la arregla el trasplante del FIN del combate.
        t.JugarElCombate();
        Assert.Equal(MotivoDeSincronizacion.FinDeCombate, t.Rondas[^1].Motivo);
        t.ExigirJuegosIguales();
        var rondas = t.Rondas.Count;

        // Y el combate siguiente EMPIEZA con otro trasplante (ya con los monstruos creados), y despues se juega.
        t.EmpezarCombate();
        Assert.Equal(rondas + 1, t.Rondas.Count);
        Assert.Equal(MotivoDeSincronizacion.InicioDeCombate, t.Rondas[^1].Motivo);
        Assert.Equal(FaseDeExpedicion.Concedido, t.Expedicion.Fase);
        t.ExigirJuegosIguales();
        t.JugarElCombate();
        Assert.Equal(MotivoDeSincronizacion.FinDeCombate, t.Rondas[^1].Motivo);
        Assert.Equal(rondas + 2, t.Rondas.Count);
        t.ExigirJuegosIguales();
    }

    [Fact]
    public void Mas_reparaciones_que_el_limite_en_una_mision_tambien_degradan_y_si_ni_asi_se_sostiene_la_expedicion_se_detiene()
    {
        var t = new MesaDeExpedicion(2, "J1=1,2 J2=7,8", c => c with { Expedicion = c.Expedicion with { MaxReparacionesPorMision = 1 } });
        var (a, b) = (t.Ana, t.Todos[1]);
        t.Abrir();
        t.EmpezarCombate(4);

        // Dos reparaciones por causas DISTINTAS: la segunda pasa del limite (1).
        b.Juego!.DerivarTrasSellar = ConjuntoDeAzar.Nombres.Rules;
        Assert.True(t.Jugar());
        Assert.Equal(ModoDeExpedicion.Normal, a.D.LibroDeExpedicion.Modo);
        b.Juego.FalloSiguiente = FalloDeAplicacion.NoAplicar;
        Assert.True(t.Jugar());
        Assert.Equal(ModoDeExpedicion.Degradado, a.D.LibroDeExpedicion.Modo);
        Assert.Contains("2 reparaciones en esta mision (el limite es 1)", a.D.LibroDeExpedicion.CausaDelModo);

        // En degradado las diferencias DURAS se siguen reparando (ese juego no puede seguir el paso)...
        b.Juego.FalloSiguiente = FalloDeAplicacion.NoAplicar;
        Assert.True(t.Jugar());
        Assert.Equal((DecisionAnteDiferencia.Reparar, FaseDeExpedicion.Concedido), (t.Desincronizaciones[^1].Decision, t.Expedicion.Fase));
        Assert.Empty(t.Paradas);

        // ... hasta el limite: entonces se DETIENE, se avisa y nadie tiene turno.
        b.Juego.FalloSiguiente = FalloDeAplicacion.NoAplicar;
        Assert.True(t.Jugar());
        Assert.Equal(DecisionAnteDiferencia.Detener, t.Desincronizaciones[^1].Decision);
        Assert.Equal(FaseDeExpedicion.Detenida, t.Expedicion.Fase);
        Assert.All(new[] { a, b }, x => Assert.Equal(ModoDeExpedicion.Detenida, x.D.LibroDeExpedicion.Modo));
        Assert.Single(t.Paradas);
        Assert.True(t.M.Registro.Hay("EXPEDICION_PARADA"));
        Assert.False(t.Jugar());
        t.M.Bucle.Ejecutar(() => a.D.Expedicion.ProponerIntento(AccionIncursion.DePasar(H1)));
        Assert.Equal(MotivoRechazoIncursion.ExpedicionDetenida, t.Rechazos[J1][^1].Motivo);

        // El anfitrion la reanuda a mano: ronda nueva, en degradado, y se puede acabar el combate.
        var r = t.M.Esperar(a.D.Bucle.EncolarAsync(() => a.D.Expedicion.ReanudarAsync()).Unwrap());
        t.M.Bucle.Drenar();
        Assert.True(r.Ok, r.Detalle);
        Assert.Equal(MotivoDeSincronizacion.Manual, t.Rondas[^1].Motivo);
        Assert.Equal(ModoDeExpedicion.Degradado, b.D.LibroDeExpedicion.Modo);
        t.ExigirJuegosIguales();
        t.JugarElCombate();
        t.ExigirJuegosIguales();
    }

    [Fact]
    public void Un_jugador_que_se_cae_a_mitad_cede_sus_heroes_al_Guardian_y_al_volver_entra_por_trasplante()
    {
        var t = new MesaDeExpedicion(2, "J1=1,2 J2=7,8");
        var (a, b) = (t.Ana, t.Todos[1]);
        t.Abrir();
        t.EmpezarCombate(4);

        // Se juega hasta que le toca a un heroe de Beto.
        for (var i = 0; i < 50 && t.Expedicion.TurnoVigente!.Dueno != J2; i++) Assert.True(t.Jugar());
        var deBeto = t.Expedicion.TurnoVigente!;
        Assert.Equal(J2, deBeto.Dueno);
        var ordenadasAntes = t.Ordenadas.Count;

        // El cable de Beto se corta en silencio: el latido lo descubre y SU turno pasa al Guardian.
        t.M.Red.Cortar("a", "b");
        t.M.Bucle.Avanzar(TimeSpan.FromSeconds(8));
        Assert.Equal("J2 Beto ausente Caido", a.Tabla[1]);
        Assert.Empty(t.Expedicion.Participantes);
        var delGuardian = t.Expedicion.TurnoVigente!;
        Assert.Equal((deBeto.Actor, J1, deBeto.Turno + 1), (delGuardian.Actor, delGuardian.Dueno, delGuardian.Turno));
        Assert.True(b.D.Expedicion.Sincronizando); // Beto, sin enlace, ni captura ni aplica
        Assert.Equal(ModoDeCaptura.Retenida, b.Juego!.Captura.Modo);
        Assert.True(t.M.Registro.Hay("JUGADOR_FUERA"));
        Assert.Empty(t.Desincronizaciones); // caerse no es una desincronizacion

        // Ana sigue SOLA: decide por los heroes de Beto, y sus acciones las ordena y las aplica como siempre.
        Assert.True(t.Jugar());
        Assert.True(t.Jugar());
        Assert.Equal(ordenadasAntes + 2, t.Ordenadas.Count);
        Assert.All(t.Ordenadas.Skip(ordenadasAntes), c => Assert.Equal(J1, c.Origen));
        Assert.Equal(ordenadasAntes, b.Juego.Aplicadas.Count); // a Beto no le ha llegado nada
        Assert.Single(t.Rondas);

        // Beto vuelve: ALTA EN CURSO = una ronda de sincronizacion (trasplante) y entra otra vez en la expedicion.
        t.M.Red.Reparar("a", "b");
        t.M.Bucle.Avanzar(TimeSpan.FromSeconds(30));
        Assert.True(t.M.Bucle.DrenarHasta(() => t.Expedicion.Participantes.Contains(J2) && !b.D.Expedicion.Sincronizando && t.Expedicion.Fase == FaseDeExpedicion.Concedido,
            TimeSpan.FromSeconds(10)), t.Volcado);
        t.M.Bucle.Drenar();
        Assert.Equal("J2 Beto conectado EnMazmorra", a.Tabla[1]);
        Assert.Contains(t.Rondas, r => r.Motivo == MotivoDeSincronizacion.Alta);
        Assert.Equal(t.Expedicion.Seq, b.D.Expedicion.SeqAplicado); // se reanuda en el seq del Guardian
        Assert.True(t.M.Registro.Hay("ALTA_EN_CURSO"));
        t.ExigirJuegosIguales();
        Assert.Empty(t.Desincronizaciones);

        // Y sus heroes vuelven a ser suyos.
        t.JugarElCombate();
        t.ExigirJuegosIguales();
        var trasVolver = t.Turnos.SkipWhile(x => x.Turno <= delGuardian.Turno + 2).ToArray();
        Assert.Contains(trasVolver, x => x.Dueno == J2);
        Assert.All(trasVolver, x => Assert.Equal(x.Actor == H1 || x.Actor == H2 ? J1 : J2, x.Dueno));
    }

    [Fact]
    public void Un_jugador_en_pausa_no_es_una_desincronizacion_se_avisa_a_todos_y_se_le_espera_hasta_su_plazo()
    {
        var t = new MesaDeExpedicion(3, "J1=1,2 J2=7 J3=8");
        var (a, b, c) = (t.Ana, t.Todos[1], t.Todos[2]);
        t.Abrir();
        t.EmpezarCombate(4);
        var plazoDeBarrera = a.D.Configuracion.Tiempos.PlazoDeBarrera;

        // El juego de Beto se queda parado en una asercion justo cuando le llega la accion; su demonio lo cuenta.
        var parado = new TaskCompletionSource();
        b.Juego!.Pausa = paso => paso == "aplicar" ? parado.Task : null;
        Assert.True(t.Jugar());
        t.M.Bucle.Ejecutar(() => b.Juego.SimularPausa(true, MotivoPausaDeJugador.Asercion, TimeSpan.FromSeconds(200), "Assert Failed"));

        // AVISO A LOS DEMAS: lo ven el Guardian y Caro (el propio Beto no necesita que se lo cuenten).
        var enAna = Assert.Single(t.Pausas[J1]);
        Assert.Equal((J2, true, MotivoPausaDeJugador.Asercion, 200_000u), (enAna.Jugador, enAna.EnPausa, enAna.Motivo, enAna.PlazoMs));
        Assert.Equal(enAna, Assert.Single(t.Pausas[J3]));
        Assert.False(t.Pausas.ContainsKey(J2));

        // Pasa el plazo de la barrera y MAS: no es una desincronizacion, se le espera.
        t.M.Bucle.Avanzar(plazoDeBarrera + TimeSpan.FromSeconds(30));
        Assert.Empty(t.Desincronizaciones);
        Assert.Equal(FaseDeExpedicion.EsperandoBarreras, t.Expedicion.Fase);
        Assert.True(t.M.Registro.Hay("BARRERA_EN_PAUSA"));
        Assert.Empty(b.Juego.Aplicadas.Skip(t.Ordenadas.Count - 1)); // su juego aun no la ha aplicado

        // Beto sale de la asercion: aplica, manda su barrera y todo coincide.
        b.Juego.Pausa = null;
        parado.SetResult();
        t.M.Bucle.Ejecutar(() => b.Juego.SimularPausa(false, MotivoPausaDeJugador.Asercion, TimeSpan.Zero));
        Assert.True(t.M.Bucle.DrenarHasta(() => t.Expedicion.Fase == FaseDeExpedicion.Concedido, TimeSpan.FromSeconds(10)), t.Volcado);
        t.M.Bucle.Drenar();
        Assert.Empty(t.Desincronizaciones);
        Assert.Equal(new[] { true, false }, t.Pausas[J3].Select(p => p.EnPausa));
        t.ExigirJuegosIguales();

        // Pero la pausa tiene PLAZO: si no vuelve, pasado el suyo ya es «sin barrera» y se repara.
        var nunca = new TaskCompletionSource();
        c.Juego!.Pausa = paso => paso == "aplicar" ? nunca.Task : null;
        Assert.True(t.Jugar());
        t.M.Bucle.Ejecutar(() => c.Juego.SimularPausa(true, MotivoPausaDeJugador.SinResponder, TimeSpan.FromSeconds(150)));
        t.M.Bucle.Avanzar(TimeSpan.FromSeconds(149));
        Assert.Empty(t.Desincronizaciones);
        c.Juego.Pausa = null; // (para que la reparacion pueda cargar)
        t.M.Bucle.Avanzar(TimeSpan.FromSeconds(3));
        Assert.True(t.M.Bucle.DrenarHasta(() => t.Desincronizaciones.Count == 1 && t.Expedicion.Fase == FaseDeExpedicion.Concedido, TimeSpan.FromSeconds(10)), t.Volcado);
        var diferencia = Assert.Single(t.Desincronizaciones[0].Diferencias);
        Assert.Equal(J3, diferencia.Jugador);
        Assert.Contains(diferencia.Clase, new[] { ClaseDesincronizacion.SinBarrera, ClaseDesincronizacion.NoAplicada });
    }

    [Fact]
    public void Con_el_contador_de_guid_desfasado_al_cargar_solo_recargar_todos_deja_los_juegos_como_gemelas()
    {
        // Lo que midio la verificacion V2 de E2 en el juego real: CARGAR una partida sube el contador de guid (2).
        // POLITICA «TODOS» (por defecto): todos cargan la misma partida, el contador sube igual en todos. Sin diferencias.
        var todos = new MesaDeExpedicion(2, "J1=1,2 J2=7,8", derivaDeGuid: 2);
        todos.Abrir();
        Assert.Equal(new[] { J1, J2 }, todos.Rondas[0].Recargan);
        for (var combate = 0; combate < 3; combate++)
        {
            todos.EmpezarCombate();
            todos.JugarElCombate();
        }

        Assert.Empty(todos.Desincronizaciones);
        Assert.Single(todos.Rondas);
        Assert.Equal(todos.Ana.Juego!.Mazmorra!.SiguienteGuid, todos.Todos[1].Juego!.Mazmorra!.SiguienteGuid);

        // POLITICA «SOLO LOS QUE DIFIEREN»: el Guardian no recarga; el invitado, que si cargo, da OTROS guid a los
        // monstruos del combate siguiente. La barrera lo canta, se repara (a mitad de combate los guid ya coinciden),
        // vuelve a pasar en el combate siguiente por la MISMA causa y el cortacircuitos deja la expedicion degradada.
        var difieren = new MesaDeExpedicion(2, "J1=1,2 J2=7,8",
            c => c with { Expedicion = c.Expedicion with { QuienRecarga = PoliticaDeReparacion.SoloLosQueDifieren } }, derivaDeGuid: 2);
        var (a, b) = (difieren.Ana, difieren.Todos[1]);
        difieren.Abrir();
        Assert.Equal(new[] { J2 }, difieren.Rondas[0].Recargan);
        Assert.DoesNotContain("soltar-perfil", a.Juego!.Llamadas); // el Guardian no recarga
        Assert.Equal(a.Juego.Mazmorra!.SiguienteGuid + 2, b.Juego!.Mazmorra!.SiguienteGuid);

        difieren.EmpezarCombate();
        var primera = Assert.Single(difieren.Desincronizaciones);
        Assert.Contains(primera.Diferencias, d => d.Clase == ClaseDesincronizacion.Resumen && d.Esperado.Contains("guid=20") && d.Obtenido.Contains("guid=22"));
        Assert.Equal(new[] { J2 }, difieren.Rondas[1].Recargan);
        difieren.ExigirJuegosIguales(); // reparado: los monstruos ya creados tienen el guid del Guardian
        difieren.JugarElCombate();
        Assert.Single(difieren.Desincronizaciones);

        difieren.EmpezarCombate(); // el siguiente: otra vez, misma causa -> degradado
        Assert.Equal(2, difieren.Desincronizaciones.Count);
        Assert.Equal(ModoDeExpedicion.Degradado, a.D.LibroDeExpedicion.Modo);
        difieren.JugarElCombate();
        difieren.ExigirJuegosIguales();

        // En degradado (trasplante al empezar cada combate, con los monstruos ya creados) si se sostiene.
        var reparaciones = difieren.Expedicion.Reparaciones;
        difieren.EmpezarCombate();
        difieren.JugarElCombate();
        difieren.ExigirJuegosIguales();
        Assert.Equal(reparaciones, difieren.Expedicion.Reparaciones);
        Assert.Equal(FaseDeExpedicion.EsperandoBarreras, difieren.Expedicion.Fase);
    }

    [Fact]
    public void Con_solo_los_que_difieren_quien_no_difiere_da_la_partida_por_buena_sin_recargar()
    {
        var t = new MesaDeExpedicion(3, "J1=1,2 J2=7 J3=8",
            c => c with { Expedicion = c.Expedicion with { QuienRecarga = PoliticaDeReparacion.SoloLosQueDifieren } });
        var (a, b, c) = (t.Ana, t.Todos[1], t.Todos[2]);
        t.Abrir();
        Assert.Equal(new[] { J2, J3 }, t.Rondas[0].Recargan); // al abrir, los que llegan
        t.EmpezarCombate(4);
        var cargasDeCaro = c.Juego!.PerfilesCargados.Count;
        var instalacionesDeCaro = c.Instalaciones.Count;

        b.Juego!.DerivarTrasSellar = ConjuntoDeAzar.Nombres.Rules;
        Assert.True(t.Jugar());

        // Solo recarga Beto. Caro (que no diferia) confirma la version nueva sin tocar su juego, y el Guardian tampoco recarga.
        Assert.Equal(new[] { J2 }, t.Rondas[1].Recargan);
        Assert.Equal(cargasDeCaro, c.Juego.PerfilesCargados.Count);
        Assert.Equal(instalacionesDeCaro, c.Instalaciones.Count);
        Assert.Equal(1, t.M.Registro.Cuenta("PERFIL_EQUIVALENTE"));
        Assert.Empty(a.Juego!.PerfilesCargados);
        Assert.Equal(2, b.Juego.PerfilesCargados.Count);
        Assert.Equal(new[] { J2, J3 }, t.Expedicion.Participantes.OrderBy(j => j));
        t.ExigirJuegosIguales();
        t.JugarElCombate();
        t.ExigirJuegosIguales();
        Assert.Single(t.Desincronizaciones);
    }

    [Fact]
    public void El_que_llega_con_la_expedicion_abierta_entra_por_una_ronda_de_alta_y_el_que_no_tiene_juego_no_participa()
    {
        var t = new MesaDeExpedicion(2, "J1=1,2 J2=7 J3=8");
        t.Abrir();
        t.EmpezarCombate(4);
        Assert.True(t.Jugar());
        var turno = t.Expedicion.TurnoVigente!;

        // H8 es de J3, que aun no ha llegado: mientras, lo lleva el Guardian.
        for (var i = 0; i < 50 && t.Expedicion.TurnoVigente!.Actor != H8; i++) Assert.True(t.Jugar());
        Assert.Equal((H8, J1), (t.Expedicion.TurnoVigente!.Actor, t.Expedicion.TurnoVigente.Dueno));

        // Llega Caro (J3) a mitad del combate: ronda de alta, y el turno de H8 se concede otra vez... ya a ella.
        var caro = t.Unir(2);
        Assert.True(t.M.Bucle.DrenarHasta(() => t.Expedicion.Participantes.Contains(J3) && t.Expedicion.Fase == FaseDeExpedicion.Concedido, TimeSpan.FromSeconds(10)), t.Volcado);
        t.M.Bucle.Drenar();
        Assert.Equal(MotivoDeSincronizacion.Alta, t.Rondas[^1].Motivo);
        Assert.Equal((H8, J3), (t.Expedicion.TurnoVigente!.Actor, t.Expedicion.TurnoVigente.Dueno));
        Assert.Equal(t.Expedicion.Seq, caro.D.Expedicion.SeqAplicado);
        Assert.True(caro.D.LibroDeExpedicion.Abierta); // lo sabe por el registro ordenado
        t.ExigirJuegosIguales();
        Assert.True(turno.Turno < t.Expedicion.TurnoVigente.Turno);

        // Un demonio SIN juego (un espectador) recibe la partida pero no participa: no se le espera ninguna barrera.
        var dani = t.M.Arrancar("d", "Dani", ModoDeArranque.Unirse, conJuego: false);
        t.M.Bucle.Drenar();
        t.JugarElCombate();
        t.ExigirJuegosIguales();
        Assert.Empty(t.Desincronizaciones);
        Assert.True(dani.D.LibroDeExpedicion.Abierta);
        Assert.True(dani.D.Expedicion.Sincronizando || dani.Juego is null);
    }

    [Fact]
    public void Solo_el_Guardian_con_juego_abre_la_expedicion_y_el_libro_va_y_vuelve_por_instantanea()
    {
        var m = new Mesa();
        var a = m.Arrancar("a", "Ana", ModoDeArranque.Crear, conJuego: false);
        var b = m.Arrancar("b", "Beto", ModoDeArranque.Unirse);
        (bool Ok, string Detalle) Abrir(Maquina x) => m.Esperar(x.D.Bucle.EncolarAsync(() => x.D.Expedicion.AbrirAsync()).Unwrap());
        Assert.Contains("Solo el Guardian", Abrir(b).Detalle);
        Assert.Contains("necesita su juego", Abrir(a).Detalle);
        m.Bucle.Ejecutar(() => Assert.False(b.D.Expedicion.FijarReparto(RepartoDeHeroes.Analizar(["J1=1"])).Ok));
        m.Bucle.Ejecutar(() => Assert.False(a.D.Expedicion.Cerrar("x").Ok));
        Assert.False(a.D.LibroDeExpedicion.Abierta);
        Assert.Equal(FaseDeExpedicion.Inactiva, a.D.Expedicion.Fase);

        // El libro: entradas, instantanea, y lo que no se entiende no se aplica a medias.
        var libro = new LibroDeExpedicion();
        var cambios = 0;
        libro.AlCambiar += () => cambios++;
        EntradaDiario Entrada(byte numero, byte[] datos) => new(1, new Termino(1), LibroDeExpedicion.Tipo(numero), 0, datos);
        var reparto = RepartoDeHeroes.Analizar(["J2=8,7", "J1=h1,2"]);
        libro.Aplicar(Entrada(LibroDeExpedicion.NumReparto, LibroDeExpedicion.DatosDeReparto(reparto)));
        libro.Aplicar(Entrada(LibroDeExpedicion.NumAbierta, LibroDeExpedicion.DatosDeAbierta(IdSesion.Primera, 3)));
        libro.Aplicar(Entrada(LibroDeExpedicion.NumModo, LibroDeExpedicion.DatosDeModo(ModoDeExpedicion.Degradado, "por probar")));
        libro.Aplicar(Entrada(0x70, [1, 2, 3])); // de un binario mas nuevo: se ignora
        Assert.Equal((true, 3u, ModoDeExpedicion.Degradado, "por probar", 3), (libro.Abierta, libro.Mision, libro.Modo, libro.CausaDelModo, cambios));
        Assert.Equal("H1=J1 H2=J1 H7=J2 H8=J2", RepartoDeHeroes.Describir(libro.Reparto));
        Assert.Equal((J2, (IdJugador?)null), (libro.DuenoDe(H7), libro.DuenoDe(new UidHeroe(99))));
        Assert.Throws<ProtocoloException>(() => libro.Aplicar(Entrada(LibroDeExpedicion.NumAbierta, [1])));
        Assert.Equal(3u, libro.Mision);

        var otro = new LibroDeExpedicion();
        otro.RestaurarInstantanea(libro.TomarInstantanea());
        Assert.Equal((true, 3u, ModoDeExpedicion.Degradado, "por probar"), (otro.Abierta, otro.Mision, otro.Modo, otro.CausaDelModo));
        Assert.Equal(RepartoDeHeroes.Describir(libro.Reparto), RepartoDeHeroes.Describir(otro.Reparto));
        otro.Aplicar(Entrada(LibroDeExpedicion.NumCerrada, LibroDeExpedicion.DatosDeCerrada(IdSesion.Primera, "fin")));
        Assert.False(otro.Abierta);
        otro.RestaurarInstantanea([]);
        Assert.Equal(new LibroDeExpedicion().TomarInstantanea(), otro.TomarInstantanea());
        Assert.Throws<ProtocoloException>(() => otro.RestaurarInstantanea(new byte[] { 9 }));
        Assert.Throws<FormatException>(() => RepartoDeHeroes.Analizar(["J1=1", "J2=1"])); // un heroe, un dueno
        Assert.Throws<FormatException>(() => RepartoDeHeroes.Analizar(["Ana=1"]));
    }

    [Fact]
    public void La_consola_lee_las_opciones_de_la_expedicion_el_juego_de_mentira_y_las_acciones_de_la_orden_intento()
    {
        var raiz = DatosDePruebas.CarpetaTemporal("config-expedicion");
        string[] comunes = ["--nombre", "Ana", "--datos", Path.Combine(raiz, "datos")];
        var (c, o) = LectorDeConfiguracion.Leer(ModoDeArranque.Crear,
            [.. comunes, "--perfil", Path.Combine(raiz, "profile_0"), "--juego-doble", "Mazmorra", "--doble-heroes", "3,4", "--reparaciones", "5",
                "--reparacion", "difieren", "--plazo-barrera", "7.5"]);
        Assert.Equal((5, PoliticaDeReparacion.SoloLosQueDifieren, TimeSpan.FromSeconds(7.5), true),
            (c.Expedicion.MaxReparacionesPorMision, c.Expedicion.QuienRecarga, c.Tiempos.PlazoDeBarrera, c.PublicarAlAdmitir));
        Assert.Equal("mazmorra", o.JuegoDoble);
        Assert.Equal(new[] { 3, 4 }, o.HeroesDelDoble);
        Assert.Null(o.Juego);

        // Por defecto: sin juego de mentira, tres reparaciones, recargan todos, 120 s de barrera.
        (c, o) = LectorDeConfiguracion.Leer(ModoDeArranque.Crear, comunes);
        Assert.Equal((3, PoliticaDeReparacion.Todos, TimeSpan.FromSeconds(120), false, (string?)null),
            (c.Expedicion.MaxReparacionesPorMision, c.Expedicion.QuienRecarga, c.Tiempos.PlazoDeBarrera, c.PublicarAlAdmitir, o.JuegoDoble));

        foreach (var (malas, dice) in new (string[], string)[]
                 {
                     (["--juego-doble", "menu"], "--perfil"),
                     (["--perfil", Path.Combine(raiz, "p"), "--juego-doble", "pueblo"], "--juego-doble"),
                     (["--doble-heroes", "1,2"], "--juego-doble"),
                     (["--perfil", Path.Combine(raiz, "p"), "--juego-doble", "menu", "--doble-heroes", "1,1"], "--doble-heroes"),
                     (["--reparaciones", "0"], "--reparaciones"),
                     (["--reparacion", "nadie"], "--reparacion"),
                     (["--plazo-barrera", "0"], "--plazo-barrera"),
                 })
            Assert.Contains(dice, Assert.Throws<FormatException>(() => LectorDeConfiguracion.Leer(ModoDeArranque.Crear, [.. comunes, .. malas])).Message);

        // La orden «intento»: por id de plantel, ranura e id de habilidad, guid y rango. Nunca nombres ni coordenadas.
        Assert.Equal("Pasar H7", Programa.LeerAccion(["H7", "pasar"]).Describir());
        Assert.Equal("Mover H2 -> 3", Programa.LeerAccion(["2", "mover", "3"]).Describir());
        Assert.Equal("Habilidad H1 smite#2 -> M21@1", Programa.LeerAccion(["h1", "habilidad", "2", "smite", "M21@1"]).Describir());
        Assert.Equal("Habilidad H1 smite#2 -> M21", Programa.LeerAccion(["1", "habilidad", "2", "smite", "21"]).Describir());
        foreach (var mala in new[] { new[] { "pasar" }, ["H1", "bailar"], ["H1", "mover"], ["H1", "habilidad", "2", "smite"], ["H1", "habilidad", "2", "smite", "21@x"] })
            Assert.Throws<FormatException>(() => Programa.LeerAccion(mala));
    }
}
