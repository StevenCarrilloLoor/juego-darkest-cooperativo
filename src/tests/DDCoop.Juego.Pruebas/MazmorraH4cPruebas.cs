using DDCoop.Juego;
using Xunit;

namespace DDCoop.Juego.Pruebas;

/// <summary>
/// [H4c] Lo PURO de las ordenes de mazmorra nuevas (Mazmorra.cs), sin el juego: las habilidades de acampada leidas de un
/// trozo COPIADO del fichero del juego (`raid\camping\default.camping_skills.json`, 2026-10-16: encourage, clean_guns,
/// pray, first_aid), las casillas del inventario y su casamiento con la partida (porte de `mazmorra.hueco_de`), que
/// trampa se puede desarmar, y la geometria MEDIDA de la acampada.
/// </summary>
public class MazmorraH4cPruebas
{
    private const int Ancho = 1280, Alto = 720;

    /// <summary>Copia literal de cuatro habilidades del fichero del juego (recortadas solo en `upgrade_requirements`).</summary>
    private const string Habilidades = """
        { "configuration": { "class_specific_number_of_classes_threshold": 4 }, "skills": [
          { "id": "encourage", "level": 0, "cost": 2, "use_limit": 1, "effects": [ { "selection": "individual", "requirements": [], "chance": { "code": "a", "amount": 1.0 }, "type": "stress_heal_amount", "sub_type": "", "amount": 15 } ], "hero_classes": [ "crusader", "vestal" ] },
          { "id": "clean_guns", "level": 0, "cost": 4, "use_limit": 1, "effects": [ { "selection": "self", "requirements": [], "chance": { "code": "a", "amount": 1.0 }, "type": "buff", "sub_type": "campingACCBuffRanged", "amount": 0.1 } ], "hero_classes": [ "highwayman" ] },
          { "id": "pray", "level": 0, "cost": 3, "use_limit": 1, "effects": [ { "selection": "party_other", "requirements": [ "religious" ], "chance": { "code": "a", "amount": 1.0 }, "type": "stress_heal_amount", "sub_type": "", "amount": 15 } ], "hero_classes": [ "vestal" ] },
          { "id": "first_aid", "level": 0, "cost": 2, "use_limit": 1, "effects": [ { "selection": "individual", "requirements": [], "chance": { "code": "a", "amount": 1.0 }, "type": "health_heal_max_health_percent", "sub_type": "", "amount": 0.15 }, { "selection": "individual", "requirements": [], "chance": { "code": "b", "amount": 1.0 }, "type": "remove_bleeding", "sub_type": "", "amount": 0 } ], "hero_classes": [ "plague_doctor" ] },
          { "level": 0, "cost": 9 }
        ] }
        """;

    [Fact]
    public void Las_habilidades_de_acampada_traen_su_coste_y_si_se_usan_sobre_otro_heroe()
    {
        var h = HabilidadDeAcampada.Leer(Habilidades);
        Assert.Equal(4, h.Count);                                    // la que no lleva id no cuenta
        Assert.Equal(new HabilidadDeAcampada("encourage", 2, true), h["encourage"]);
        Assert.Equal(new HabilidadDeAcampada("clean_guns", 4, false), h["clean_guns"]);   // sobre uno mismo
        Assert.Equal(new HabilidadDeAcampada("pray", 3, false), h["pray"]);               // a todo el grupo
        Assert.Equal(new HabilidadDeAcampada("first_aid", 2, true), h["first_aid"]);
        Assert.Empty(HabilidadDeAcampada.Leer("{}"));
    }

    [Fact]
    public void Las_casillas_del_inventario_son_las_de_mapa_ui()
    {
        Assert.Equal((656, 499, 704, 595), InterfazDeMazmorra.RectCasilla(1, 1));
        Assert.Equal((923, 499, 971, 595), InterfazDeMazmorra.RectCasilla(6, 1));
        Assert.Equal((1029, 499, 1077, 595), InterfazDeMazmorra.RectCasilla(8, 1));
        Assert.Equal((656, 605, 704, 701), InterfazDeMazmorra.RectCasilla(1, 2));
        Assert.Equal((680, 547), InterfazDeMazmorra.Casilla(1, 1));     // donde se hizo clic derecho en la lena [MEDIDO]
        Assert.Equal((840, 547), InterfazDeMazmorra.Casilla(4, 1));     // la comida de la medida del objeto
    }

    [Fact]
    public void Se_ven_ocupadas_las_casillas_con_algo_pintado_y_se_casan_en_orden_con_la_partida()
    {
        var bgra = new byte[Ancho * Alto * 4];
        foreach (var (c, f) in new[] { (2, 1), (3, 1), (4, 1), (1, 2) })
        {
            var (x0, y0, x1, y1) = InterfazDeMazmorra.RectCasilla(c, f);
            for (int y = y0 + 20; y < y1 - 20; y++)
                for (int x = x0 + 12; x < x1 - 12; x++)
                {
                    int o = (y * Ancho + x) * 4;
                    (bgra[o], bgra[o + 1], bgra[o + 2]) = (40, 40, 40);  // apagado (objeto que ahora no se puede usar)
                }
        }

        var vistas = InterfazDeMazmorra.CasillasOcupadas(bgra, Ancho);
        Assert.Equal([(2, 1), (3, 1), (4, 1), (1, 2)], vistas);

        // La partida guarda los montones SIN huecos: el primero va a la primera casilla ocupada que se ve.
        var partida = new[] { new ObjetoDeInventario("holy_water", 1), new ObjetoDeInventario("provision", 12), new ObjetoDeInventario("torch", 8), new ObjetoDeInventario("gold", 25) };
        var casadas = InterfazDeMazmorra.CasarInventario(partida, vistas);
        Assert.NotNull(casadas);
        Assert.Equal((3, 1), casadas.Where(c => c.Objeto.Id == "provision").Select(c => (c.Columna, c.Fila)).Single());
        Assert.Equal((1, 2), casadas.Where(c => c.Objeto.Id == "gold").Select(c => (c.Columna, c.Fila)).Single());
        // Si no cuadran en numero no se adivina.
        Assert.Null(InterfazDeMazmorra.CasarInventario(partida.Take(3).ToArray(), vistas));
    }

    [Theory]
    [InlineData(3, 1747513427u, 2, true, true)]      // pinchos vistos: se pueden desarmar
    [InlineData(3, 1747513427u, 3, true, true)]
    [InlineData(3, 1747513427u, 1, true, false)]     // ocultos: se pisan sin remedio
    [InlineData(0, 1747513427u, 3, false, false)]    // ya desarmada o saltada: content 0, la trap fija sigue [MEDIDO]
    [InlineData(3, 0u, 2, false, false)]
    public void Una_trampa_se_puede_desarmar_si_esta_pendiente_y_el_grupo_la_ve(int contenido, uint trampa, int conocimiento, bool pendiente, bool vista)
    {
        var c = new CasillaDeMapa(3, -11, 10.5, contenido, 0, trampa, 0, conocimiento);
        Assert.Equal(pendiente, c.TrampaPendiente);
        Assert.Equal(vista, c.TrampaVista);
    }

    [Fact]
    public void Los_sub_turnos_de_la_acampada_van_por_rango_cuentan_los_puntos_y_acaban_en_el_descanso()
    {
        var h = HabilidadDeAcampada.Leer(Habilidades);
        // La de la medida del 2026-10-16: grupo [1,2,7,8] (rango 1..4), tregua de 12.
        var a = new TurnosDeAcampada([1, 2, 7, 8], 12);
        Assert.Equal(1, a.DeTurno);
        Assert.Equal(3, a.RangoDe(8));
        Assert.Contains("le toca a H1", a.PorQueNo(2, h["clean_guns"]));             // fuera de turno
        Assert.Contains("OTRO heroe", a.PorQueNo(1, h["encourage"]));                 // individual sin objetivo
        Assert.Contains("OTRO heroe", a.PorQueNo(1, h["encourage"], 1));              // ni sobre si mismo
        Assert.Contains("no esta en la acampada", a.PorQueNo(1, h["encourage"], 5));
        Assert.Null(a.PorQueNo(1, h["encourage"], 8));
        a.Usar(1, h["encourage"], 8);                                                  // 12 -> 10
        Assert.Throws<InvalidOperationException>(() => a.Usar(1, h["encourage"], 8)); // ya paso su turno
        a.Usar(2, h["clean_guns"]);                                                    // 10 -> 6 (sobre si mismo: sin objetivo)
        a.Pasar(7);
        Assert.Equal(8, a.DeTurno);
        Assert.False(a.FaltaElDescanso);
        a.Usar(8, h["pray"]);                                                          // 6 -> 3
        Assert.Null(a.DeTurno);
        Assert.True(a.FaltaElDescanso);
        Assert.Equal(3, a.Puntos);
        Assert.Equal(["H1 encourage -> H8", "H2 clean_guns", "H7 pasa", "H8 pray"], a.Hecho);
        Assert.Contains("DESCANSO", a.PorQueNo(8));
        // Sin puntos para una habilidad: no se deja (y en el juego tampoco: su ranura queda apagada).
        Assert.Contains("cuesta 4 y quedan 3", new TurnosDeAcampada([2], 3).PorQueNo(2, h["clean_guns"]));
    }

    [Fact]
    public void La_trampa_vista_se_ve_delante_hasta_400_y_la_que_salta_se_atribuye_a_su_baldosa()
    {
        // coPQ entrando por rooP (como en la medida): marcha 0..5, pinchos VISTOS en la marcha 2 (borde 1080).
        var vista = new CasillaDeMapa(3, -11, 10.5, 3, 0, 1747513427u, 0, 2);
        var nada = new CasillaDeMapa(0, 0, 0, 0, 0, 0, 0, 1);
        var casillas = new[] { nada, nada, vista, nada, nada, nada }.Select((c, k) => new BaldosaEnMarcha(k, c)).ToArray();
        var ninguna = new HashSet<string>();
        Assert.Null(MapaDeMazmorra.TrampaVistaDelante(casillas, "coPQ", 600, ninguna));          // a 480 del borde: aun no
        Assert.Equal(2, MapaDeMazmorra.TrampaVistaDelante(casillas, "coPQ", 811, ninguna)!.Marcha); // a 269 (`up` aun no llega)
        Assert.Equal(2, MapaDeMazmorra.TrampaVistaDelante(casillas, "coPQ", 990, ninguna)!.Marcha); // a 90: ahi se desarma
        Assert.Null(MapaDeMazmorra.TrampaVistaDelante(casillas, "coPQ", 1130, ninguna));         // ya dentro: salto
        Assert.Null(MapaDeMazmorra.TrampaVistaDelante(casillas, "coPQ", 990, new HashSet<string> { "coPQ:2" }));   // ya decidida
        // Salto con la X en la baldosa 1 (980): es la de delante, la 2; con la X en la 2, la 2.
        Assert.Equal(2, MapaDeMazmorra.BaldosaDeLaTrampa(casillas, 980));
        Assert.Equal(2, MapaDeMazmorra.BaldosaDeLaTrampa(casillas, 1130));
        Assert.Equal(4, MapaDeMazmorra.BaldosaDeLaTrampa(casillas, 2900));                         // sin trampa: la del grupo
    }

    [Fact]
    public void El_robo_de_un_cleptomano_gasta_la_curiosidad_mas_cercana_aunque_la_partida_aun_la_diga_pendiente()
    {
        // coPQ entrando por rooQ (la vuelta de e2e_h4b del 27-nov-2026): curiosidad SIN usar en la marcha 4 (`content` 7,
        // `curio_prop` 0x3072A60D, copiados de la partida de Ana en el punto 33), centro 2880. El grupo se paro al entrar en
        // la baldosa 4 (X >= 2520) y el registro dijo `Loot:` sin que nadie la abriera.
        var curio = new CasillaDeMapa(7, 0, 0, 7, 0x3072A60Du, 0, 0, 3);
        var nada = new CasillaDeMapa(0, 0, 0, 0, 0, 0, 0, 3);
        var casillas = new[] { nada, nada, nada, nada, curio, nada }.Select((c, k) => new BaldosaEnMarcha(k, c)).ToArray();
        var ninguna = new HashSet<string>();
        Assert.True(casillas[4].Casilla.CurioPendiente);                                               // la partida aun la da por pendiente
        Assert.Equal(4, MapaDeMazmorra.CurioDelRobo(casillas, "coPQ", 2560, ninguna)!.Marcha);
        Assert.Equal(4, MapaDeMazmorra.CurioDelRobo(casillas, "coPQ", 2620, ninguna)!.Marcha);   // donde se para el andador
        Assert.Null(MapaDeMazmorra.CurioDelRobo(casillas, "coPQ", 2560, new HashSet<string> { "coPQ:4" }));   // ya pasada
        Assert.Null(MapaDeMazmorra.CurioDelRobo(casillas, "coPQ", 1100, ninguna));               // a mas de una baldosa: no es esa
        // Dos curiosidades: la mas cercana al grupo.
        var dos = new[] { nada, nada, curio, nada, curio, nada }.Select((c, k) => new BaldosaEnMarcha(k, c)).ToArray();
        Assert.Equal(4, MapaDeMazmorra.CurioDelRobo(dos, "coPQ", 2600, ninguna)!.Marcha);
        Assert.Equal(2, MapaDeMazmorra.CurioDelRobo(dos, "coPQ", 1500, ninguna)!.Marcha);
        // Una ya usada (`content` 0) no se roba otra vez.
        var usada = new CasillaDeMapa(7, 0, 0, 0, 0x3072A60Du, 0, 0, 3);
        Assert.Null(MapaDeMazmorra.CurioDelRobo(new[] { nada, nada, nada, nada, usada, nada }.Select((c, k) => new BaldosaEnMarcha(k, c)).ToArray(), "coPQ", 2560, ninguna));
    }

    // ---- [28-nov-2026, seguimiento 7 a del port] el robo, decidido solo con lo que es IGUAL en los dos juegos -------------

    /// <summary>Lineas COPIADAS del registro del juego de Ana en `e2e_h4b` (27-nov-2026 18:40, ejecucion
    /// `20261127-183402-media-derivar`, `app-P.log`; las de Beto, iguales): vuelta de rooQ a rooP por coPQ, el grupo pisa las
    /// baldosas 1 a 4 y un cleptomano saquea la curiosidad de la 4 (botin sin que nadie la abra). Sin las tiradas; el rastro
    /// se arma con el mismo filtro que el andador (<see cref="JuegoEnMarcha.EntraEnElRastro"/>).</summary>
    private static readonly string[] RoboDeVerdad =
    [
        "[2026-11-27 18:40:35] [INFO] [General] move to area 'coPQ', tile 0",
        "[2026-11-27 18:40:37] [INFO] [General] Moved onto areatile 1",
        "[2026-11-27 18:40:39] [INFO] [General] Moved onto areatile 2",
        "[2026-11-27 18:40:41] [INFO] [General] Moved onto areatile 3",
        "[2026-11-27 18:40:41] [INFO] [General] Narration: entry type: deaths_door audio event type: /vo/bad/deaths_door_02 ",
        "[2026-11-27 18:40:50] [INFO] [General] Moved onto areatile 4",
        "[2026-11-27 18:40:53] [INFO] [General] Loot: Rolled ItemEntry:2 provision- in LootTable:S",
        "[2026-11-27 18:40:53] [INFO] [General] Loot: Rolled TableEntry:C in LootTable:B",
        "[2026-11-27 18:40:53] [INFO] [General] Loot: Rolled ItemEntry:250 gold- in LootTable:C",
        "[2026-11-27 18:40:53] [INFO] [General] Loot: Rolled TableEntry:G in LootTable:B",
        "[2026-11-27 18:40:53] [INFO] [General] Loot: Rolled ItemEntry:1 gem-citrine in LootTable:G",
    ];

    private static List<Suceso> Rastro(IEnumerable<string> lineas) =>
        lineas.Select(RegistroDelJuego.Clasificar).Where(JuegoEnMarcha.EntraEnElRastro).ToList();

    private static BaldosaEnMarcha[] Marcha(params CasillaDeMapa[] c) => c.Select((x, k) => new BaldosaEnMarcha(k, x)).ToArray();

    // Curiosidad sin usar (`content` 7, `curio_prop` 0x3072A60D: copiados de la partida de Ana en el punto 33) y la misma ya
    // usada (`content` 0, como queda tras el robo cuando el juego lo escribe).
    private static readonly CasillaDeMapa Curio = new(7, 0, 0, 7, 0x3072A60Du, 0, 0, 3), Usada = new(7, 0, 0, 0, 0x3072A60Du, 0, 0, 3),
        Nada = new(0, 0, 0, 0, 0, 0, 0, 3);

    /// <summary>Dos curiosidades pendientes en baldosas CONTIGUAS (la de la marcha 4, la de verdad, y otra en la 5, de pega).
    /// Los dos juegos reciben el mismo registro y empezaron a andar con la misma partida, pero cada uno escribe la partida a su
    /// ritmo: cuando mira el botin, Ana ya escribio el robo (la 4 a `content` 0) y Beto aun no, y cada uno ve al grupo en una
    /// X algo distinta. Decidido por la partida y la X del momento, Ana gastaba la 5 y Beto la 4 (desincronizacion); decidido
    /// por el registro (la ultima baldosa pisada antes del botin) y la partida de al empezar, los dos gastan la 4.</summary>
    [Fact]
    public void El_robo_con_dos_curiosidades_contiguas_sale_igual_en_los_dos_juegos_aunque_escriban_la_partida_a_destiempo()
    {
        var rastro = Rastro(RoboDeVerdad);
        int primerBotin = rastro.FindIndex(s => s.Tipo == TipoSuceso.Botin);
        var alEmpezar = Marcha(Nada, Nada, Nada, Nada, Curio, Curio);
        var ninguna = new HashSet<string>();
        var ana = new LoQueVeElAndador(rastro, primerBotin, "coPQ", alEmpezar, Marcha(Nada, Nada, Nada, Nada, Usada, Curio), 2900, ninguna);
        var beto = new LoQueVeElAndador(rastro, primerBotin, "coPQ", alEmpezar, Marcha(Nada, Nada, Nada, Nada, Curio, Curio), 2950, ninguna);

        var deAna = MapaDeMazmorra.CurioRobada(ana);
        var deBeto = MapaDeMazmorra.CurioRobada(beto);

        Assert.Equal(deBeto?.Marcha, deAna?.Marcha);                                              // la misma en los dos juegos
        Assert.Equal(4, deAna?.Marcha);                                                           // la de la baldosa pisada
        Assert.Equal(4, MapaDeMazmorra.CurioRobada(ana with { PrimeroNuevo = 0 })?.Marcha);        // mirado desde antes: igual
        Assert.Equal(4, MapaDeMazmorra.CurioRobada(ana with { X = 0, Ahora = Marcha(Nada, Nada, Nada, Nada, Nada, Nada) })?.Marcha);
        Assert.Null(MapaDeMazmorra.CurioRobada(ana with { Pasadas = new HashSet<string> { "coPQ:4" } }));     // ya pasada: ni esa ni la de al lado
        Assert.Null(MapaDeMazmorra.CurioRobada(ana with { AlEmpezar = Marcha(Nada, Nada, Nada, Nada, Usada, Curio) }));   // ya usada al empezar
        Assert.Null(MapaDeMazmorra.CurioRobada(ana with { Pasillo = "coKP" }));                    // el registro dice otro pasillo
        Assert.Null(MapaDeMazmorra.CurioRobada(ana with { PrimeroNuevo = rastro.Count }));         // nada nuevo que mirar
        // Si el juego solo habia dejado leer el primer `Loot: Rolled` cuando se miro, los siguientes siguen siendo de la baldosa 4.
        Assert.Equal(4, MapaDeMazmorra.CurioRobada(ana with { PrimeroNuevo = primerBotin + 2 })?.Marcha);
        // (De pega) una narracion entre la pisada y el botin no cambia la baldosa.
        var conNarracion = Rastro([.. RoboDeVerdad.Take(6), RoboDeVerdad[4], .. RoboDeVerdad.Skip(6)]);
        Assert.Equal(4, MapaDeMazmorra.CurioRobada(ana with { Rastro = conNarracion, PrimeroNuevo = 0 })?.Marcha);
    }

    /// <summary>¿Puede salir un botin mientras se anda por otra cosa que un robo? En el registro, el robo es SIEMPRE un botin
    /// justo tras pisar la baldosa (entre medias solo tiradas: las 20 vistas, 16-oct y 27-nov, los dos juegos). El botin de
    /// un combate (lineas COPIADAS de la misma ejecucion, 18:40:11-13) y el que el juego reparte al cargar la partida (de
    /// `raices\P\app-20261007-045548-ddcoop.log` del laboratorio) van tras otras cosas: no gastan ninguna curiosidad, aunque
    /// haya una pendiente donde esta el grupo. Y un robo nada mas entrar en el pasillo (aun sin `Moved onto areatile`) es
    /// el de la baldosa de entrada.</summary>
    [Fact]
    public void Un_botin_que_no_sigue_a_una_pisada_no_es_un_robo()
    {
        var alEmpezar = Marcha(Nada, Nada, Nada, Curio, Curio, Nada);
        var ninguna = new HashSet<string>();
        LoQueVeElAndador Ve(List<Suceso> r) => new(r, 0, "coPQ", alEmpezar, alEmpezar, 2160, ninguna);

        var combate = Rastro(RoboDeVerdad.Take(4).Concat([
            "[2026-11-27 18:40:11] [INFO] [General] Narration: entry type: kill_monster audio event type: /vo/good/kill_first_04 ",
            "[2026-11-27 18:40:13] [INFO] [General] [CB] RERANK-POS guid=1 (crusader) spacingIndex=0 rank=0x1 pos=1 curX=780.0 -> targetX=780.0 tween=0",
            "[2026-11-27 18:40:13] [INFO] [General] [CB] RERANK-POS guid=37 (corpse_A) spacingIndex=0 rank=0x1 pos=1 curX=1140.0 -> targetX=1140.0 tween=0",
            "[2026-11-27 18:40:13] [INFO] [General] Loot: Rolled TableEntry:G in LootTable:A",
            "[2026-11-27 18:40:13] [INFO] [General] Loot: Rolled ItemEntry:1 gem-citrine in LootTable:G",
        ]));
        Assert.Null(MapaDeMazmorra.CurioRobada(Ve(combate)));

        var carga = Rastro(RoboDeVerdad.Take(4).Concat([
            "[2026-10-06 23:48:44] [INFO] [General] DungeonController: m_IsInputActive=1",
            "[2026-10-06 23:48:49] [INFO] [General] Loot: Rolled ItemEntry:1 supply-torch in LootTable:TORCHONLY",
            "[2026-10-06 23:48:49] [INFO] [General] Narration: entry type: loot audio event type: /vo/good/loot_first_02",
        ]));
        Assert.Null(MapaDeMazmorra.CurioRobada(Ve(carga)));

        // Robo nada mas entrar (por cualquiera de los dos extremos: `tile 0` o `tile 5` en un pasillo de 6): la de la marcha 0.
        var entrada = Marcha(Curio, Curio, Nada, Nada, Nada, Nada);
        foreach (string tile in new[] { "0", "5" })
        {
            var nadaMasEntrar = Rastro([$"[2026-11-27 18:40:35] [INFO] [General] move to area 'coPQ', tile {tile}", RoboDeVerdad[6]]);
            Assert.Equal(0, MapaDeMazmorra.CurioRobada(Ve(nadaMasEntrar) with { AlEmpezar = entrada, Ahora = entrada, X = 600 })?.Marcha);
        }

        // (De pega) un `move to area` a media baldosa (como al cargar la partida en un pasillo) no es entrar: no se sabe cual.
        var aMedias = Rastro(["[2026-11-27 18:40:35] [INFO] [General] move to area 'coPQ', tile 3", RoboDeVerdad[6]]);
        var todas = Marcha(Curio, Curio, Curio, Curio, Curio, Curio);
        Assert.Null(MapaDeMazmorra.CurioRobada(Ve(aMedias) with { AlEmpezar = todas, Ahora = todas }));

        // Un botin en una SALA (la ultima zona del registro no es el pasillo) no es de este pasillo.
        var enSala = Rastro([.. RoboDeVerdad.Take(6), "[2026-11-27 18:41:04] [INFO] [General] move to area 'rooP', tile 0", RoboDeVerdad[6]]);
        Assert.Null(MapaDeMazmorra.CurioRobada(Ve(enSala)));
    }

    [Fact]
    public void La_acampada_tiene_sus_raciones_su_descanso_y_cuatro_heroes_junto_al_fuego()
    {
        Assert.Equal([0, 2, 4, 8], InterfazDeMazmorra.XDeRacion.Keys.Order());
        Assert.Equal(667, InterfazDeMazmorra.XDeRacion[4]);              // la racion pulsada en la medida (comida 16 -> 12)
        Assert.Equal((640, 193), InterfazDeMazmorra.Descanso);
        Assert.Equal([866, 742, 535, 413], InterfazDeMazmorra.BarrasDeAcampada);
        Assert.Equal((371, 527), InterfazDeMazmorra.RanuraDelEstandarte(1));
        Assert.Equal((472, 527), InterfazDeMazmorra.RanuraDelEstandarte(3));
        // El raton se aparca FUERA del pergamino (con el encima el boton DESCANSO no se pinta) y fuera de las barras.
        var (fx, fy) = InterfazDeMazmorra.FueraDelPergamino;
        Assert.True(fy > 193 + 30 && fy < InterfazDeMazmorra.YDelSuelo);
        Assert.Equal(640, fx);
    }
}
