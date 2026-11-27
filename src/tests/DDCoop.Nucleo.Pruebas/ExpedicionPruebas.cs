using System.Buffers.Binary;
using System.Text;

namespace DDCoop.Nucleo.Pruebas;

/// <summary>[E3a] Las piezas PURAS de la expedicion por decisiones: el resumen de un tramo, la comparacion de
/// barreras (la atribucion), el reparto y la forma en el cable de los mensajes alineados.</summary>
public class ExpedicionPuraPruebas
{
    private static readonly IdJugador J1 = new(1), J2 = new(2);
    private static readonly ConjuntoDeAzar Azar = ConjuntoDeAzar.De(("rules", 100), ("presentacion", 200), ("anonimo", 300), ("battle", 400));

    private static MsjIncursionBarrera Barrera(uint seq = 5, ClaseDePunto clase = ClaseDePunto.TurnoDeHeroe, int? actor = 7, ConjuntoDeAzar? azar = null,
        ResumenDeTramo? resumen = null, HuellaDeEstado? estado = null, bool aplicada = true, string detalle = "")
    {
        resumen ??= ResumenDeTramo.De("estado bs_turn_do_skill", "acierto p=0.870 r=0.4555", "dano guid=21 valor=7", "estado bs_after_turn");
        return new MsjIncursionBarrera(seq, IdSesion.Primera, 2, 3, aplicada, clase, actor is { } a ? new UidHeroe(a) : null, azar ?? Azar, resumen.Esquema,
            resumen.Huella, (uint)resumen.Lineas.Count, resumen.ParaElCable(), estado ?? new HuellaDeEstado(1, 400, Huella256.Calcular("partida"u8)), detalle);
    }

    [Fact]
    public void El_resumen_se_normaliza_y_su_huella_es_la_del_formato_documentado()
    {
        var r = new ResumenDeTramo(1, ["  estado bs_turn_do_skill ", "", "muerte guid=21 nombre=Cadáver", "   ", "zona rooG baldosa=0"]);
        Assert.Equal(new[] { "estado bs_turn_do_skill", "muerte guid=21 nombre=Cad?ver", "zona rooG baldosa=0" }, r.Lineas); // ASCII, sin vacias, sin extremos

        // Huella = SHA-256 de u8 esquema · u32 n · n x (u32 largo · bytes ASCII), little-endian: calculada aqui a mano.
        var bytes = new List<byte> { 1 };
        void U32(uint v)
        {
            var b = new byte[4];
            BinaryPrimitives.WriteUInt32LittleEndian(b, v);
            bytes.AddRange(b);
        }

        U32(3);
        foreach (var linea in r.Lineas)
        {
            U32((uint)linea.Length);
            bytes.AddRange(Encoding.ASCII.GetBytes(linea));
        }

        Assert.Equal(Huella256.Calcular(bytes.ToArray()), r.Huella);
        Assert.Equal(r, new ResumenDeTramo(1, r.Lineas));
        Assert.NotEqual(r.Huella, new ResumenDeTramo(2, r.Lineas).Huella); // el esquema cuenta
        Assert.NotEqual(r.Huella, new ResumenDeTramo(1, r.Lineas.Reverse()).Huella); // el orden cuenta
        Assert.NotEqual(ResumenDeTramo.De("ab", "c").Huella, ResumenDeTramo.De("a", "bc").Huella); // y donde se corta cada linea
        Assert.Empty(ResumenDeTramo.Vacio.Lineas);

        // Lo que viaja en la barrera: las primeras lineas, recortadas; la huella sigue siendo la del resumen ENTERO.
        var largo = new ResumenDeTramo(1, Enumerable.Range(0, ResumenDeTramo.MaxLineasEnElCable + 40).Select(i => $"linea {i} " + new string('x', 300)));
        var cable = largo.ParaElCable();
        Assert.Equal(ResumenDeTramo.MaxLineasEnElCable, cable.Count);
        Assert.All(cable, l => Assert.Equal(ResumenDeTramo.MaxCaracteresEnElCable, l.Length));
        Assert.Equal(ResumenDeTramo.MaxLineasEnElCable + 40, largo.Lineas.Count);
    }

    [Fact]
    public void La_primera_diferencia_de_dos_resumenes_dice_el_indice_y_las_dos_lineas()
    {
        string[] a = ["uno", "dos", "tres"];
        Assert.Null(ResumenDeTramo.PrimeraDiferencia(a, ["uno", "dos", "tres"]));
        Assert.Equal((1, "dos", "DOS"), ResumenDeTramo.PrimeraDiferencia(a, ["uno", "DOS", "tres"]));
        Assert.Equal((3, "", "cuatro"), ResumenDeTramo.PrimeraDiferencia(a, ["uno", "dos", "tres", "cuatro"])); // sobra en el otro
        Assert.Equal((2, "tres", ""), ResumenDeTramo.PrimeraDiferencia(a, ["uno", "dos"])); // falta en el otro
    }

    [Fact]
    public void Dos_barreras_iguales_no_difieren_y_cada_diferencia_sale_con_su_atribucion()
    {
        var guardian = Barrera();
        Assert.Empty(ComparadorDeBarreras.Comparar(J2, Barrera(), guardian, compararResumen: true));

        // DURAS: cortan (una sola diferencia).
        var d = Assert.Single(ComparadorDeBarreras.Comparar(J2, null, guardian, true));
        Assert.Equal((J2, ClaseDesincronizacion.SinBarrera, "sinbarrera", true), (d.Jugador, d.Clase, d.Causa, d.EsDura));
        d = Assert.Single(ComparadorDeBarreras.Comparar(J2, Barrera(aplicada: false, detalle: "no hay monstruo 21"), guardian, true));
        Assert.Equal((ClaseDesincronizacion.NoAplicada, "noaplicada"), (d.Clase, d.Causa));
        Assert.Contains("no hay monstruo 21", d.Obtenido);
        d = Assert.Single(ComparadorDeBarreras.Comparar(J2, Barrera(seq: 4), guardian, true));
        Assert.Equal((ClaseDesincronizacion.Punto, "punto:seq", "5", "4"), (d.Clase, d.Causa, d.Esperado, d.Obtenido));
        d = Assert.Single(ComparadorDeBarreras.Comparar(J2, Barrera(clase: ClaseDePunto.FinDeCombate, actor: null), guardian, true));
        Assert.Equal((ClaseDesincronizacion.Punto, "punto:clase", "TurnoDeHeroe H7", "FinDeCombate"), (d.Clase, d.Causa, d.Esperado, d.Obtenido));
        d = Assert.Single(ComparadorDeBarreras.Comparar(J2, Barrera(actor: 8), guardian, true));
        Assert.Equal((ClaseDesincronizacion.Punto, "punto:actor"), (d.Clase, d.Causa));

        // Si el juego del GUARDIAN no aplico: quien tampoco aplico esta igual que el; quien si, difiere.
        var sinAplicar = Barrera(aplicada: false, detalle: "objetivo fuera de sitio");
        Assert.Empty(ComparadorDeBarreras.Comparar(J2, Barrera(aplicada: false, detalle: "lo mismo"), sinAplicar, true));
        d = Assert.Single(ComparadorDeBarreras.Comparar(J2, Barrera(), sinAplicar, true));
        Assert.Equal((ClaseDesincronizacion.NoAplicada, true), (d.Clase, d.EsDura));
        Assert.Contains("El juego del Guardian no aplico", d.Texto);
    }

    [Fact]
    public void El_generador_de_presentacion_no_se_compara_en_la_barrera_pero_los_demas_si()
    {
        // [H4b] Medido en dos juegos reales: mismo rules, misma huella y mismo resumen, distinto presentacion.
        var guardian = Barrera();
        var soloPresentacion = Barrera().Posterior.Generadores.Select(g => (g.Nombre, g.Nombre == "presentacion" ? g.Estado + 7 : g.Estado)).ToArray();
        Assert.Empty(ComparadorDeBarreras.Comparar(J2, Barrera(azar: ConjuntoDeAzar.De(soloPresentacion)), guardian, true));
        Assert.False(ConjuntoDeAzar.SeComparaEnLaBarrera(ConjuntoDeAzar.Nombres.Presentacion));
        foreach (var n in new[] { ConjuntoDeAzar.Nombres.Rules, ConjuntoDeAzar.Nombres.Battle, ConjuntoDeAzar.Nombres.Anonimo })
            Assert.True(ConjuntoDeAzar.SeComparaEnLaBarrera(n));
        var conRules = soloPresentacion.Select(g => g.Nombre == "rules" ? (g.Nombre, g.Item2 + 1) : g).ToArray();
        Assert.Equal("generador:rules", Assert.Single(ComparadorDeBarreras.Comparar(J2, Barrera(azar: ConjuntoDeAzar.De(conRules)), guardian, true)).Causa);
    }

    [Fact]
    public void Las_diferencias_blandas_salen_todas_generador_por_nombre_resumen_con_su_linea_y_estado()
    {
        var guardian = Barrera();

        // GENERADOR: por NOMBRE; uno distinto, uno que falta y uno que sobra.
        var azar = ConjuntoDeAzar.De(("rules", 101), ("presentacion", 200), ("battle", 400), ("raid", 9));
        var deAzar = ComparadorDeBarreras.Comparar(J2, Barrera(azar: azar), guardian, true);
        Assert.Equal(new[] { "generador:anonimo", "generador:raid", "generador:rules" }, deAzar.Select(x => x.Causa));
        Assert.All(deAzar, x => Assert.False(x.EsDura));
        Assert.Equal(("300", "no existe"), (deAzar[0].Esperado, deAzar[0].Obtenido));
        Assert.Equal(("no existe", "9"), (deAzar[1].Esperado, deAzar[1].Obtenido));
        Assert.Equal(("100", "101"), (deAzar[2].Esperado, deAzar[2].Obtenido));
        Assert.Contains("El generador rules de J2 vale 101 y el del Guardian 100", deAzar[2].Texto);

        // RESUMEN: la primera linea distinta, con las dos versiones.
        var otro = ResumenDeTramo.De("estado bs_turn_do_skill", "acierto p=0.870 r=0.4555", "dano guid=22 valor=7", "estado bs_after_turn");
        var deResumen = Assert.Single(ComparadorDeBarreras.Comparar(J2, Barrera(resumen: otro), guardian, true));
        Assert.Equal((ClaseDesincronizacion.Resumen, "resumen", 2, "dano guid=21 valor=7", "dano guid=22 valor=7"),
            (deResumen.Clase, deResumen.Causa, deResumen.Linea, deResumen.Esperado, deResumen.Obtenido));
        Assert.Empty(ComparadorDeBarreras.Comparar(J2, Barrera(resumen: otro), guardian, compararResumen: false)); // en la alineacion no se compara
        var masCorto = ResumenDeTramo.De("estado bs_turn_do_skill");
        Assert.Equal(1, Assert.Single(ComparadorDeBarreras.Comparar(J2, Barrera(resumen: masCorto), guardian, true)).Linea);

        // ESTADO: primero battle; si coincide, la partida.
        var deBattle = Assert.Single(ComparadorDeBarreras.Comparar(J2, Barrera(estado: new HuellaDeEstado(1, 401, Huella256.Calcular("partida"u8))), guardian, true));
        Assert.Equal((ClaseDesincronizacion.Estado, "estado:battle", "400", "401"), (deBattle.Clase, deBattle.Causa, deBattle.Esperado, deBattle.Obtenido));
        var dePartida = Assert.Single(ComparadorDeBarreras.Comparar(J2, Barrera(estado: new HuellaDeEstado(1, 400, Huella256.Calcular("otra"u8))), guardian, true));
        Assert.Equal("estado:partida", dePartida.Causa);

        // Todas a la vez, y la CAUSA del conjunto (para el cortacircuitos) es la de la mas grave.
        var todas = ComparadorDeBarreras.Comparar(J2, Barrera(azar: azar, resumen: otro, estado: new HuellaDeEstado(1, 401, default)), guardian, true);
        Assert.Equal(5, todas.Count);
        Assert.Equal("generador:anonimo", ComparadorDeBarreras.Causa(todas));
        Assert.Equal("sinbarrera", ComparadorDeBarreras.Causa(todas.Concat(ComparadorDeBarreras.Comparar(J1, null, guardian, true))));
        Assert.Equal("", ComparadorDeBarreras.Causa([]));
    }

    [Fact]
    public void El_reparto_se_lee_de_la_consola_y_un_heroe_solo_puede_ir_con_un_jugador()
    {
        var r = RepartoDeHeroes.Analizar(["J2=7,8", "j1=H1,2"]);
        Assert.Equal("H1=J1 H2=J1 H7=J2 H8=J2", RepartoDeHeroes.Describir(r));
        Assert.Equal(J2, r[new UidHeroe(8)]);
        foreach (var malo in new[] { "J1", "1=2", "J0=1", "J1=uno", "Jx=1", "=1" })
            Assert.Throws<FormatException>(() => RepartoDeHeroes.Analizar([malo]));
        Assert.Throws<FormatException>(() => RepartoDeHeroes.Analizar([]));
        Assert.Throws<FormatException>(() => RepartoDeHeroes.Analizar(["J1=1", "J2=2,1"]));
    }

    [Fact]
    public void El_commit_y_la_barrera_tienen_en_el_cable_la_forma_documentada()
    {
        // RAID_COMMIT: u32 seq · u32 sesion · u16 origen · u32 turno · accion · conjunto de generadores.
        var commit = new MsjIncursionConfirma(1, IdSesion.Primera, J2, 3, AccionIncursion.DePasar(new UidHeroe(7)), ConjuntoDeAzar.De(("rules", 5)));
        byte[] esperado =
        [
            1, 0, 0, 0, // seq
            1, 0, 0, 0, // sesion
            2, 0, // origen J2
            3, 0, 0, 0, // turno
            3, // accion: tipo Pasar
            1, 7, 0, 0, 0, // actor presente, H7
            0, 0, // idContenido ""
            0, 0, // 0 objetivos
            0, 0, 0, 0, // opcion "", itemUsado ""
            0, 0, 0, 0, // cantidad 0
            0, 0, 0, 0, // opaco: 0 bytes
            1, 1, // azar: esquema 1, 1 generador
            5, 0, (byte)'r', (byte)'u', (byte)'l', (byte)'e', (byte)'s', 5, 0, 0, 0,
        ];
        Assert.Equal(esperado, RegistroDeMensajes.Predeterminado.CodificarCarga(commit));

        // Un objetivo lleva bando, guid y RANGO.
        var golpe = AccionIncursion.DeHabilidad(new UidHeroe(1), 3, "smite", RefActor.DeMonstruo(21, 2));
        var e = new EscritorBinario();
        golpe.Escribir(e);
        var leido = AccionIncursion.Leer(new LectorBinario(e.ABytes()));
        Assert.Equal((TipoAccion.Habilidad, "smite", 3), (leido.Tipo, leido.IdContenido, leido.Cantidad));
        Assert.Equal(new RefActor(BandoActor.Monstruo, 21, 2), Assert.Single(leido.Objetivos));
        Assert.Equal("Habilidad H1 smite#3 -> M21@2", leido.Describir());
        Assert.Equal("Mover H2 -> 4", AccionIncursion.DeMover(new UidHeroe(2), 4).Describir());

        // RAID_BARRIER ida y vuelta con todo; y el RESUME de una ronda lleva ronda y seq en su Tick.
        var barrera = Barrera();
        var trama = RegistroDeMensajes.Predeterminado.Entramar(barrera, 1);
        var vuelta = Assert.IsType<MsjIncursionBarrera>(RegistroDeMensajes.Predeterminado.Decodificar(trama).Mensaje);
        Assert.Null(Igualdad.Diferencia(barrera, vuelta));
        Assert.Empty(ComparadorDeBarreras.Comparar(J2, vuelta, barrera, true));
        var reanudar = MsjReanudar.Componer(IdSesion.Primera, 7, 123456);
        Assert.Equal((7u, 123456u, (7UL << 32) | 123456), (reanudar.RondaDeTick(), reanudar.SeqDeTick(), reanudar.Tick));
        Assert.Equal(new HuellaDeEstado(1, 400, Huella256.Calcular("partida"u8)), vuelta.Estado);
    }
}

/// <summary>[E3a] La mazmorra simulada y el <see cref="JuegoDoble"/> que la lleva dentro: deterministas.</summary>
public class MazmorraSimuladaPruebas
{
    private static (MazmorraSimulada M, List<string> Lineas, uint Rules) Jugar(Func<MazmorraSimulada, int, AccionIncursion> decidir, int turnos, uint rules = 12345)
    {
        var m = MazmorraSimulada.Nueva([1, 2, 7, 8]);
        var lineas = new List<string>();
        m.EmpezarCombate(3, rules, lineas);
        var clase = m.Avanzar(ref rules, lineas, out var actor);
        for (var i = 0; i < turnos && clase == ClaseDePunto.TurnoDeHeroe; i++)
        {
            Assert.Null(m.Aplicar(decidir(m, actor), ref rules, lineas));
            clase = m.Avanzar(ref rules, lineas, out actor);
        }

        return (m, lineas, rules);
    }

    private static AccionIncursion Golpe(MazmorraSimulada m, int actor)
    {
        var objetivo = m.MonstruosVivos.First();
        return AccionIncursion.DeHabilidad(new UidHeroe(actor), 1, "golpe", RefActor.DeMonstruo(objetivo.Guid, (byte)objetivo.Rango));
    }

    [Fact]
    public void Misma_partida_mismos_generadores_y_mismas_acciones_dan_las_mismas_lineas_y_la_misma_huella()
    {
        var (a, lineasA, rulesA) = Jugar(Golpe, 200);
        var (b, lineasB, rulesB) = Jugar(Golpe, 200);
        Assert.False(a.EnCombate); // el combate termina
        Assert.Equal(lineasA, lineasB);
        Assert.Equal((a.Huella(), a.Battle, rulesA, a.Describir()), (b.Huella(), b.Battle, rulesB, b.Describir()));
        Assert.Contains("estado bs_none", lineasA);
        Assert.Contains(lineasA, l => l.StartsWith("acierto p="));
        Assert.Contains(lineasA, l => l.StartsWith("muerte guid=2"));
        Assert.All(lineasA, l => Assert.Equal(ResumenDeTramo.Normalizar(l), l)); // ya van como pide el resumen: ASCII, sin nombres

        // Con OTRO generador de reglas el combate es otro (battle nace de rules): de ahi que haya que sellar.
        var (c, lineasC, _) = Jugar(Golpe, 200, rules: 54321);
        Assert.NotEqual(lineasA, lineasC);
        Assert.NotEqual(a.Huella(), c.Huella());

        // Y con otra decision, tambien.
        var (d, lineasD, _) = Jugar((_, actor) => AccionIncursion.DePasar(new UidHeroe(actor)), 3);
        Assert.NotEqual(lineasA.Take(lineasD.Count), lineasD);
        Assert.Contains("turno sin habilidad", lineasD);
        Assert.True(d.EnCombate);
    }

    [Fact]
    public void La_partida_guardada_se_carga_en_otro_juego_y_sigue_igual_y_la_huella_no_mira_los_contadores_de_carga()
    {
        var (a, _, rules) = Jugar(Golpe, 2);
        var b = MazmorraSimulada.Cargar(a.Guardar());
        Assert.Equal((a.Huella(), a.Describir(), a.ActorDeTurno, a.SiguienteGuid), (b.Huella(), b.Describir(), b.ActorDeTurno, b.SiguienteGuid));

        // Lo que cambia al CARGAR en el juego real (contador de cargas, contador de guid) no entra en la huella...
        b.Cargas += 1;
        b.SiguienteGuid += 2;
        Assert.Equal(a.Huella(), b.Huella());
        Assert.NotEqual(a.Guardar(), b.Guardar());

        // ... y las dos siguen igual con las mismas decisiones.
        uint ra = rules, rb = rules;
        var (la, lb) = (new List<string>(), new List<string>());
        for (var i = 0; i < 100 && a.EnCombate; i++)
        {
            Assert.Null(a.Aplicar(Golpe(a, a.ActorDeTurno!.Value), ref ra, la));
            Assert.Null(b.Aplicar(Golpe(b, b.ActorDeTurno!.Value), ref rb, lb));
            a.Avanzar(ref ra, la, out _);
            b.Avanzar(ref rb, lb, out _);
        }

        Assert.Equal(la, lb);
        Assert.Equal(a.Huella(), b.Huella());

        // ... hasta el combate SIGUIENTE: los monstruos nuevos nacen con otro guid en quien cargo (el desfase de V2).
        a.EmpezarCombate(2, ra, la = new List<string>());
        b.EmpezarCombate(2, rb, lb = new List<string>());
        Assert.NotEqual(la, lb);
        Assert.Equal(a.MonstruosVivos.Select(m => m.Guid + 2), b.MonstruosVivos.Select(m => m.Guid));
        Assert.NotEqual(a.Huella(), b.Huella());
        Assert.Throws<ProtocoloException>(() => MazmorraSimulada.Cargar(new byte[] { 9, 9, 9 }));
    }

    [Fact]
    public void Una_accion_que_no_vale_no_se_aplica_y_no_cambia_nada()
    {
        var (m, _, rules) = Jugar(Golpe, 1);
        var actor = m.ActorDeTurno!.Value;
        var otroHeroe = m.HeroesVivos.First(h => h.Guid != actor).Guid;
        var monstruo = m.MonstruosVivos.First();
        var antes = (m.Huella(), rules);
        var lineas = new List<string>();
        string? Intentar(AccionIncursion accion) => m.Aplicar(accion, ref rules, lineas);

        Assert.Contains($"le toca a H{actor}", Intentar(AccionIncursion.DePasar(new UidHeroe(otroHeroe))));
        Assert.Contains("guid 999", Intentar(AccionIncursion.DeHabilidad(new UidHeroe(actor), 1, "golpe", RefActor.DeMonstruo(999))));
        Assert.Contains("no en el", Intentar(AccionIncursion.DeHabilidad(new UidHeroe(actor), 1, "golpe", RefActor.DeMonstruo(monstruo.Guid, (byte)(monstruo.Rango + 1)))));
        Assert.Contains("ranura", Intentar(AccionIncursion.DeHabilidad(new UidHeroe(actor), 9, "golpe", RefActor.DeMonstruo(monstruo.Guid))));
        Assert.Contains("rango de destino", Intentar(AccionIncursion.DeMover(new UidHeroe(actor), 9)));
        Assert.Contains("no sabe aplicar", Intentar(new AccionIncursion(TipoAccion.Retirada, new UidHeroe(actor), "", [], "", "", 0, [])));
        Assert.Equal(antes, (m.Huella(), rules));
        Assert.Empty(lineas);

        // Sin el rango (0 = no se sabe) el guid basta; y mover cambia el rango y gasta el turno.
        Assert.Null(Intentar(AccionIncursion.DeHabilidad(new UidHeroe(actor), 2, "golpe", RefActor.DeMonstruo(monstruo.Guid))));
        Assert.NotEqual(antes.Item1, m.Huella());
    }

    [Fact]
    public async Task El_doble_con_mazmorra_se_para_en_puntos_los_anuncia_guarda_la_partida_y_respeta_la_captura()
    {
        var carpeta = Path.Combine(DatosDePruebas.CarpetaTemporal("doble"), "profile_0");
        var juego = new JuegoDoble();
        var puntos = new List<PuntoDeExpedicion>();
        var capturas = new List<AccionCapturada>();
        var pausas = new List<PausaDeJuego>();
        juego.AlLlegarAPunto += puntos.Add;
        juego.AlCapturarAccion += capturas.Add;
        juego.AlCambiarPausa += pausas.Add;

        juego.EmpezarMazmorra(carpeta, 1, 2, 7, 8);
        var reposo = Assert.Single(puntos);
        Assert.Equal((1UL, ClaseDePunto.Reposo, (UidHeroe?)null), (reposo.Numero, reposo.Clase, reposo.Actor));
        Assert.Equal((PantallaJuego.Mazmorra, true, carpeta), (juego.Estado.Pantalla, juego.Estado.EnIncursion, juego.Estado.CarpetaPerfil));
        Assert.True(File.Exists(Path.Combine(carpeta, MazmorraSimulada.NombreDeFichero))); // «el juego guarda en cada punto»
        Assert.NotNull(juego.Azar[ConjuntoDeAzar.Nombres.Battle]); // battle cuelga de la incursion

        juego.EmpezarCombate(2);
        var turno = puntos[^1];
        Assert.Equal((2UL, ClaseDePunto.TurnoDeHeroe, PantallaJuego.Combate), (turno.Numero, turno.Clase, juego.Estado.Pantalla));
        Assert.Equal(turno.Actor!.Value.Valor, juego.Mazmorra!.ActorDeTurno);
        Assert.Contains("combate", turno.Resumen.Lineas);
        Assert.Equal(juego.Mazmorra.Huella(), turno.Estado);
        Assert.Equal(juego.Azar, turno.Azar);
        Assert.Equal(turno.Numero, (await juego.ConsultarPuntoAsync())!.Numero); // la consulta da el MISMO punto

        // CAPTURA. Retenida: lo que el jugador confirma no sale. Captura: sale UNA vez, sin ejecutarse, con su turno.
        await juego.FijarCapturaAsync(CapturaDeTurno.Retenida("turno de otro"));
        Assert.NotNull(juego.JugarTurnoLocal());
        Assert.Empty(capturas);
        Assert.Single(juego.Retenidas);
        await juego.FijarCapturaAsync(new CapturaDeTurno(ModoDeCaptura.Captura, turno.Actor, 41, "tu turno"));
        juego.SimularAccionLocal(AccionIncursion.DePasar(new UidHeroe(turno.Actor.Value.Valor == 1 ? 2 : 1))); // de OTRO heroe: retenida
        Assert.Empty(capturas);
        var jugada = juego.JugarTurnoLocal()!;
        var captura = Assert.Single(capturas);
        Assert.Equal((jugada, 41u), (captura.Accion, captura.Turno));
        Assert.Equal(ModoDeCaptura.Retenida, juego.Captura.Modo); // entregada una, vuelve a retener
        Assert.Empty(juego.Aplicadas); // cero prediccion local
        Assert.Equal(2, puntos.Count); // y el juego no se ha movido

        // APLICAR: sella, aplica y se para en el punto siguiente; un generador derivado antes lo corrige el sellado.
        var antes = juego.Azar;
        juego.Derivar(ConjuntoDeAzar.Nombres.Rules);
        Assert.NotEqual(antes, juego.Azar);
        await juego.SellarAzarAsync(antes);
        Assert.Equal(antes, juego.Azar);
        Assert.True((await juego.AplicarAccionAsync(jugada)).Aplicada);
        Assert.Equal(3, puntos.Count);
        Assert.Contains("estado bs_turn_do_skill", puntos[^1].Resumen.Lineas);
        Assert.NotEqual(turno.Estado, puntos[^1].Estado);

        // FALLOS PROVOCADOS: no aplicar (lo dice), perder (dice que si y no se mueve).
        await juego.FijarCapturaAsync(CapturaDeTurno.Libre);
        juego.FalloSiguiente = FalloDeAplicacion.NoAplicar;
        var accion = AccionIncursion.DePasar(puntos[^1].Actor!.Value);
        Assert.False((await juego.AplicarAccionAsync(accion)).Aplicada);
        juego.FalloSiguiente = FalloDeAplicacion.Perder;
        Assert.True((await juego.AplicarAccionAsync(accion)).Aplicada);
        Assert.Equal(3, puntos.Count);
        Assert.Equal(FalloDeAplicacion.Ninguno, juego.FalloSiguiente);

        // OTRO juego carga esa partida de la carpeta: entra en el mismo punto, con battle de la partida y con SUS
        // generadores no guardados (hay que sellarlos); y la consulta devuelve los generadores de AHORA.
        var otro = new JuegoDoble { DerivaDeGuidAlCargar = 2 };
        otro.Poner(PantallaJuego.Menu);
        var suyos = new List<PuntoDeExpedicion>();
        otro.AlLlegarAPunto += suyos.Add;
        Assert.True((await otro.CargarPerfilAsync(carpeta)).Cargado);
        var cargado = Assert.Single(suyos);
        Assert.Equal((puntos[^1].Clase, puntos[^1].Actor, puntos[^1].Estado), (cargado.Clase, cargado.Actor, cargado.Estado));
        Assert.Equal(juego.Mazmorra.SiguienteGuid + 2, otro.Mazmorra!.SiguienteGuid);
        Assert.Equal(juego.Azar[ConjuntoDeAzar.Nombres.Battle], otro.Azar[ConjuntoDeAzar.Nombres.Battle]);
        Assert.NotEqual(juego.Azar[ConjuntoDeAzar.Nombres.Rules], otro.Azar[ConjuntoDeAzar.Nombres.Rules]);
        await otro.SellarAzarAsync(juego.Azar);
        var consultado = (await otro.ConsultarPuntoAsync())!;
        Assert.Equal((cargado.Numero, juego.Azar), (consultado.Numero, consultado.Azar));
        Assert.NotEqual(cargado.Azar, consultado.Azar);

        // Soltar el perfil = salir de la mazmorra; y la pausa del juego se anuncia.
        await otro.SoltarPerfilAsync();
        Assert.Null(otro.Mazmorra);
        Assert.Null(await otro.ConsultarPuntoAsync());
        juego.SimularPausa(true, MotivoPausaDeJugador.Carga, TimeSpan.FromSeconds(20), "cargando");
        Assert.Equal(new PausaDeJuego(true, MotivoPausaDeJugador.Carga, TimeSpan.FromSeconds(20), "cargando"), Assert.Single(pausas));
    }
}
