using System.Net;
using DDCoop.App.Logica;

namespace DDCoop.App.Pruebas;

public class LineaEvtPruebas
{
    [Fact]
    public void Lee_codigo_valores_sueltos_y_entre_comillas()
    {
        var l = LineaEvt.Leer("EVT PERFIL_INSTALADO version=2 blob=ab12 bytes=234 carpeta=\"C:\\a b\\profile_0\" detalle=\"1 ficheros, 155 bytes.\"")!;
        Assert.Equal("PERFIL_INSTALADO", l.Codigo);
        Assert.Equal(2, l.Entero("version"));
        Assert.Equal("C:\\a b\\profile_0", l["carpeta"]);
        Assert.Equal("1 ficheros, 155 bytes.", l["detalle"]);
        Assert.Equal("", l["no-esta"]);
    }

    [Fact]
    public void Varios_valores_entre_comillas_y_comillas_vacias()
    {
        var l = LineaEvt.Leer("EVT DESINCRONIZACION seq=6 esperado=\"16807\" obtenido=\"\" texto=\"rules distinto: 'a' y 'b'\"")!;
        Assert.Equal("16807", l["esperado"]);
        Assert.Equal("", l["obtenido"]);
        Assert.Equal("rules distinto: 'a' y 'b'", l["texto"]);
        Assert.True(l.Tiene("obtenido"));
    }

    [Fact]
    public void Trozos_sin_igual_van_a_sueltos_y_la_marca_de_orden_no_cuenta()
    {
        var l = LineaEvt.Leer("\uFEFFEVT ACTORES H1@1 M5@2 x=1")!;
        Assert.Equal("ACTORES", l.Codigo);
        Assert.Equal(["H1@1", "M5@2"], l.Sueltos);
        Assert.Equal("1", l["x"]);
        Assert.Equal("H1@1 M5@2 x=1", l.Resto);
    }

    [Theory]
    [InlineData("")]
    [InlineData("hola")]
    [InlineData("EVT ")]
    [InlineData("ERROR red ALGO texto")]
    public void Lo_que_no_es_EVT_no_es_suceso(string linea) => Assert.Null(LineaEvt.Leer(linea));
}

public class EstadoDeLaSalaPruebas
{
    private static VistaDeLaSala Aplicar(EstadoDeLaSala e, IEnumerable<string> lineas)
    {
        var v = e.Vista;
        foreach (var l in lineas) v = e.Aplicar(LineaEvt.Leer(l)!);
        return v;
    }

    [Fact]
    public void El_anfitrion_ve_la_sala_el_reparto_el_testigo_y_su_turno_de_lider()
    {
        var e = new EstadoDeLaSala();
        var v = Aplicar(e, Grabado.AnaAnfitrion);
        Assert.Equal(FaseDeSala.EnSala, v.Fase);
        Assert.True(v.SoyAnfitrion);
        Assert.Equal("127.0.0.1:58613", v.Escuchando);
        Assert.Equal(["J1", "J2"], v.Jugadores.Select(j => j.Id));
        Assert.Equal(["Ana", "Beto"], v.Jugadores.Select(j => j.Nombre));
        Assert.All(v.Jugadores, j => Assert.True(j.Conectado));
        Assert.Equal(3, v.Jugadores.Single(j => j.Id == "J2").RttMs);
        Assert.True(v.Jugadores.Single(j => j.Id == "J1").EsYo);
        Assert.Equal([1, 2, 7, 8], v.Heroes.Select(h => h.Id));
        Assert.Equal(new Dictionary<int, string> { [1] = "J1", [2] = "J1", [7] = "J2", [8] = "J2" }, v.Reparto);
        Assert.Equal("J1", v.Lider);
        Assert.True(v.ExpedicionAbierta);
        Assert.Equal(1, v.Mision);
        Assert.False(v.Sincronizando);
        Assert.Equal(new TurnoEnCurso(true, 1, "", "J1", "Reposo", 0, true), v.Turno);
        Assert.Equal(ClaseDeIndicador.TeToca, v.ClaseIndicador);
        Assert.StartsWith("LIDERAS: decide en reposo", v.Indicador);
        Assert.Equal("J1", v.JugadorDelIndicador);

        v = Aplicar(e, Grabado.AnaSigue);
        Assert.Null(v.Turno);
        // [M1] Antes «Aplicando: IrASala rooSALA1» y «#1 Ana: IrASala rooSALA1»: el texto del cable. Ahora en llano (sin mapa,
        // «otra sala»).
        Assert.Equal("Ana (J1) lleva al grupo a otra sala", v.Indicador);
        Assert.Equal(1, v.Commits);
        Assert.Equal("Ana (J1) lleva al grupo a otra sala", v.UltimoCommit);

        v = Aplicar(e, Grabado.AnaTurnoDeBeto);
        Assert.Equal("Turno de Beto (J2): Héroe 7", v.Indicador);
        Assert.Equal(ClaseDeIndicador.LeToca, v.ClaseIndicador);
        Assert.Equal("J2", v.JugadorDelIndicador);
    }

    [Fact]
    public void Lento_vencido_pausa_desincronizacion_y_fin_de_mision()
    {
        var e = new EstadoDeLaSala();
        Aplicar(e, Grabado.AnaAnfitrion.Concat(Grabado.AnaSigue).Concat(Grabado.AnaTurnoDeBeto));
        var v = e.Aplicar(LineaEvt.Leer("EVT TURNO_LENTO dueno=J2 turno=5")!);
        Assert.EndsWith("(va lento)", v.Indicador);
        v = e.Aplicar(LineaEvt.Leer("EVT TURNO_VENCIDO dueno=J2 turno=5")!);
        Assert.EndsWith("(el turno ha pasado al anfitrión)", v.Indicador);
        Assert.Contains(v.Avisos, a => a.Texto.Contains("Beto no decidió a tiempo"));

        v = e.Aplicar(LineaEvt.Leer("EVT JUGADOR_EN_PAUSA jugador=J2 pausa=si motivo=Carga plazo=180 detalle=\"cargando\"")!);
        Assert.Equal("Esperando a Beto (J2): cargando", v.Indicador);
        Assert.Equal(ClaseDeIndicador.Esperando, v.ClaseIndicador);
        v = e.Aplicar(LineaEvt.Leer("EVT JUGADOR_EN_PAUSA jugador=J2 pausa=no motivo=Carga plazo=0 detalle=\"\"")!);
        Assert.Empty(v.Pausas);

        v = e.Aplicar(LineaEvt.Leer("EVT DESINCRONIZACION seq=6 ronda=1 punto=6 jugador=J2 clase=Generador causa=rules linea=0 esperado=\"1\" obtenido=\"2\" texto=\"rules distinto\"")!);
        v = e.Aplicar(LineaEvt.Leer("EVT REPARACION numero=1 decision=Reparar modo=Normal seq=6")!);
        Assert.Equal(1, v.Desincronizaciones);
        Assert.Equal(1, v.Reparaciones);
        v = e.Aplicar(LineaEvt.Leer("EVT COMBATE_TERMINADO seq=9")!);
        Assert.Equal(1, v.CombatesTerminados);

        v = e.Aplicar(LineaEvt.Leer("EVT EXPEDICION abierta=no mision=1 modo=Normal reparto=\"H1=J1 H2=J1 H7=J2 H8=J2\" causa=\"\"")!);
        Assert.False(v.ExpedicionAbierta);
        Assert.True(v.MisionTerminada);
        Assert.Null(v.Turno);
        Assert.Equal("Misión 1 terminada", v.Indicador);
        Assert.Contains(v.Avisos, a => a.Texto.Contains("La misión 1 ha terminado"));

        v = e.Aplicar(LineaEvt.Leer("EVT FIN codigo=0")!);
        Assert.Equal(FaseDeSala.Terminado, v.Fase);
        Assert.Equal(0, v.CodigoDeSalida);
    }

    [Fact]
    public void Quien_se_une_ve_su_turno_y_la_paridad_buena()
    {
        var v = Aplicar(new EstadoDeLaSala(), Grabado.BetoUnirse);
        Assert.Equal(FaseDeSala.EnSala, v.Fase);
        Assert.False(v.SoyAnfitrion);
        Assert.Equal("J2", v.Yo);
        Assert.Equal("J1", v.Guardian);
        Assert.True(v.Paridad.Ok);
        Assert.StartsWith("COMPATIBLE", v.Paridad.Resumen);
        Assert.Equal("f1f176827e213f451df423cea3a111519e86603d19cebf71331d23be2f0dde84", v.PartidaInstalada);
        Assert.Equal("TE TOCA: Héroe 7", v.Indicador);
        Assert.Equal(ClaseDeIndicador.TeToca, v.ClaseIndicador);
        Assert.Equal("J2", v.JugadorDelIndicador);
    }

    [Fact]
    public void Un_rechazo_por_paridad_queda_con_sus_diferencias_dichas_para_una_persona()
    {
        var v = Aplicar(new EstadoDeLaSala(), Grabado.BetoRechazado);
        Assert.Equal(FaseDeSala.Rechazado, v.Fase);
        Assert.Equal("Paridad", v.Rechazo);
        Assert.Equal(ClaseDeIndicador.Problema, v.ClaseIndicador);
        Assert.Contains("no es compatible", v.Indicador);
        Assert.False(v.Paridad.Ok);
        Assert.Equal(2, v.Paridad.Diferencias.Count);
        var dlc = v.Paridad.Diferencias[0];
        Assert.True(dlc.Bloquea);
        Assert.Equal("DLC instalados", dlc.QueEs);
        Assert.Contains("mismos que el anfitrión", dlc.ComoArreglarlo);
        Assert.False(v.Paridad.Diferencias[1].Bloquea);
        Assert.Equal(1, v.Paridad.Bloqueantes);
        Assert.StartsWith("NO COMPATIBLE: 1 diferencia(s)", v.Paridad.Resumen);
        Assert.Contains(v.Avisos, a => a.Nivel == AvisoDeSala.Error && a.Texto.Contains("no te deja entrar"));
    }

    [Fact]
    public void Los_heroes_con_nombre_de_la_linea_HEROES_mandan_sobre_los_del_doble()
    {
        var e = new EstadoDeLaSala();
        e.Aplicar(LineaEvt.Leer("EVT HEROES lista=\"7:highwayman:Dismas;1:crusader:Reynauld\"")!);
        var v = e.Aplicar(LineaEvt.Leer("EVT JUEGO_DOBLE modo=menu perfil=\"x\" heroes=1,2,7,8")!);
        Assert.Equal([7, 1], v.Heroes.Select(h => h.Id));
        Assert.Equal("Dismas", v.Heroes[0].Nombre);
        Assert.Equal(1, v.Heroes[0].Rango);
        Assert.Equal("Dismas (H7)", v.NombreDeHeroe("H7"));
        Assert.Equal("Héroe 9", v.NombreDeHeroe("H9"));
    }

    [Fact]
    public void Codigos_desconocidos_no_rompen_y_cuentan_como_linea()
    {
        var e = new EstadoDeLaSala();
        var v = e.Aplicar(LineaEvt.Leer("EVT ALGO_NUEVO x=1")!);
        Assert.Equal(1, v.Lineas);
        Assert.Equal(FaseDeSala.SinDemonio, v.Fase);
    }
}

public class PlanDeRepartoPruebas
{
    private static PlanDeReparto Plan(int jugadores, IReadOnlyDictionary<int, string>? actual = null, bool todosConectados = true) =>
        new([new HeroeDelPlan(1, "Reynauld", "crusader", 1), new HeroeDelPlan(2, "Dismas", "highwayman", 2), new HeroeDelPlan(7, "", "", 3), new HeroeDelPlan(8, "", "", 4)],
            Enumerable.Range(1, jugadores).Select(n => new JugadorDelPlan("J" + n, "N" + n, todosConectados || n == 1)), "J1", actual);

    [Theory]
    [InlineData(1, "reparto J1=1,2,7,8")]
    [InlineData(2, "reparto J1=1,2 J2=7,8")]
    [InlineData(3, "reparto J1=1,2 J2=7 J3=8")]
    [InlineData(4, "reparto J1=1 J2=2 J3=7 J4=8")]
    public void Equitativo_en_bloques_por_rango(int jugadores, string orden)
    {
        var p = Plan(jugadores);
        p.RepartirEquitativo();
        Assert.Equal(orden, p.OrdenDeConsola());
        Assert.Empty(p.Problemas());
        // Lo que sale lo entiende el nucleo del demonio, y dice lo mismo.
        var analizado = RepartoDeHeroes.Analizar(orden.Split(' ').Skip(1));
        Assert.Equal(4, analizado.Count);
        Assert.All(p.Heroes, h => Assert.Equal(p.DuenoDe(h.Id), analizado[new UidHeroe(h.Id)].ToString()));
    }

    [Fact]
    public void Sin_reparto_previo_todo_es_del_anfitrion_y_se_arrastra_uno_a_uno()
    {
        var p = Plan(2);
        Assert.Equal("reparto J1=1,2,7,8", p.OrdenDeConsola());
        Assert.Equal(["N2 (J2) no lleva ningún héroe: solo mirará."], p.Avisos());
        p.Asignar(8, "J2");
        Assert.Equal("reparto J1=1,2,7 J2=8", p.OrdenDeConsola());
        Assert.Equal(1, p.Version);
        Assert.Throws<ArgumentException>(() => p.Asignar(3, "J2"));
        Assert.Throws<ArgumentException>(() => p.Asignar(1, "J4"));
    }

    [Fact]
    public void Parte_del_reparto_confirmado_y_sabe_si_hay_cambios_sin_aplicar()
    {
        var confirmado = new Dictionary<int, string> { [1] = "J1", [2] = "J1", [7] = "J2", [8] = "J2" };
        var p = Plan(2, confirmado);
        Assert.True(p.IgualA(confirmado));
        p.TodoA("J1");
        Assert.False(p.IgualA(confirmado));
    }

    [Fact]
    public void Un_heroe_de_alguien_desconectado_impide_aplicar()
    {
        var p = Plan(2, new Dictionary<int, string> { [7] = "J2" }, todosConectados: false);
        Assert.Contains(p.Problemas(), t => t.Contains("no está conectado"));
        p.RepartirEquitativo(); // solo entre los conectados
        Assert.Empty(p.Problemas());
        Assert.Equal("reparto J1=1,2,7,8", p.OrdenDeConsola());
    }

    [Fact]
    public void Desde_la_vista_toma_heroes_jugadores_y_reparto()
    {
        var e = new EstadoDeLaSala();
        VistaDeLaSala v = e.Vista;
        foreach (var l in Grabado.AnaAnfitrion) v = e.Aplicar(LineaEvt.Leer(l)!);
        var p = PlanDeReparto.Desde(v);
        Assert.Equal("reparto J1=1,2 J2=7,8", p.OrdenDeConsola());
        Assert.Equal("J1", p.Guardian);
    }
}

public class ArgumentosPruebas
{
    private static readonly string Base = Path.Combine(Path.GetTempPath(), "ddcoop-pruebas", "args");

    private static PlanDeSesion Crear() => new()
    {
        Modo = ModoDeSala.Crear, Nombre = "Ana", CarpetaDeDatos = Path.Combine(Base, "datos"), CarpetaPerfil = Path.Combine(Base, "perfil"),
        IpEscucha = "10.147.17.5", Puerto = 34333, NombrePartida = "La de Ana", MaxJugadores = 3,
    };

    [Fact]
    public void Crear_sin_juego_publica_y_escucha_en_el_adaptador()
    {
        var a = ArgumentosDelDemonio.Construir(Crear() with { PublicarAlArrancar = true, PlazoDeTurno = 90 });
        Assert.Equal("anfitrion", a[0]);
        Assert.Equal(["--escucha", "10.147.17.5:34333"], a.SkipWhile(x => x != "--escucha").Take(2));
        Assert.Contains("--publicar", a);
        Assert.Equal(["--max-jugadores", "3"], a.SkipWhile(x => x != "--max-jugadores").Take(2));
        Assert.Equal(["--plazo-turno", "90"], a.SkipWhile(x => x != "--plazo-turno").Take(2));
        Assert.DoesNotContain("--juego-doble", a);
    }

    [Fact]
    public void Con_el_doble_el_anfitrion_va_en_mazmorra_y_quien_se_une_en_el_menu()
    {
        var anf = ArgumentosDelDemonio.Construir(Crear() with { Juego = JuegoDeLaSala.Doble, PublicarAlArrancar = true, HeroesDelDoble = [3, 4] });
        Assert.Equal(["--juego-doble", "mazmorra", "--doble-heroes", "3,4"], anf.SkipWhile(x => x != "--juego-doble").Take(4));
        Assert.DoesNotContain("--publicar", anf); // el doble publica solo al admitir
        var uni = ArgumentosDelDemonio.Construir(new PlanDeSesion
        {
            Modo = ModoDeSala.Unirse, Nombre = "Beto", CarpetaDeDatos = Path.Combine(Base, "b"), CarpetaPerfil = Path.Combine(Base, "bp"),
            Anfitrion = "127.0.0.1:5000", Juego = JuegoDeLaSala.Doble, VidaMaxima = 60,
        });
        Assert.Equal(["unirse", "--nombre", "Beto"], uni.Take(3));
        Assert.Equal(["--semilla", "127.0.0.1:5000"], uni.SkipWhile(x => x != "--semilla").Take(2));
        Assert.Equal(["--juego-doble", "menu"], uni.SkipWhile(x => x != "--juego-doble").Take(2));
        Assert.Equal(["--vida-maxima", "60"], uni.SkipWhile(x => x != "--vida-maxima").Take(2));
        Assert.DoesNotContain("--escucha", uni);
    }

    [Fact]
    public void El_juego_real_se_construye_sin_perfil_propio()
    {
        var a = ArgumentosDelDemonio.Construir(Crear() with { Juego = JuegoDeLaSala.Real, RaizEspejo = Path.Combine(Base, "raiz"), UsuarioCooperativo = Path.Combine(Base, "u"), Plantillas = Path.Combine(Base, "pl") });
        Assert.Contains("--juego-raiz", a);
        Assert.Contains("--juego-usuario", a);
        Assert.DoesNotContain("--perfil", a);
    }

    [Theory]
    [InlineData("0.0.0.0", "todas las interfaces")]
    [InlineData("no-es-ip", "no es una dirección ip")]
    public void Nunca_escucha_en_todas_las_interfaces_ni_en_algo_que_no_es_ip(string ip, string dice) =>
        Assert.Contains(ArgumentosDelDemonio.Validar(Crear() with { IpEscucha = ip }), p => p.Contains(dice));

    [Fact]
    public void Las_carpetas_prohibidas_no_valen_ni_para_datos_ni_para_la_partida()
    {
        var steam = Path.Combine(Base, "Steam", "userdata", "123456789", "262060", "remote", "profile_0");
        var juego = Path.Combine(Base, "steamapps", "common", "DarkestDungeon");
        var raizFalsa = Path.Combine(Base, "Documentos", "Darkest");
        Assert.Contains(ArgumentosDelDemonio.Validar(Crear() with { CarpetaPerfil = steam }), p => p.Contains("partidas de Steam"));
        Assert.Contains(ArgumentosDelDemonio.Validar(Crear() with { CarpetaDeDatos = juego }), p => p.Contains("carpeta del juego"));
        Assert.Contains(ArgumentosDelDemonio.Validar(Crear() with { CarpetaPerfil = Path.Combine(raizFalsa, "profile_0") }, [raizFalsa]), p => p.Contains("partidas reales"));
        Assert.Contains(ArgumentosDelDemonio.Validar(Crear() with { CarpetaDeDatos = Path.Combine(Base, "perfil", "datos") }), p => p.Contains("dentro de la carpeta de la partida"));
        Assert.Throws<ArgumentException>(() => ArgumentosDelDemonio.Construir(Crear() with { CarpetaPerfil = steam }));
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("10.147.17.5", false)]
    [InlineData("10.147.17.5:0", false)]
    [InlineData("10.147.17.5:34333", true)]
    [InlineData("mipc:34333", true)]
    [InlineData("10.1.1.1 :34333", false)]
    public void Direccion_del_anfitrion(string texto, bool vale)
    {
        Assert.Equal(vale, ArgumentosDelDemonio.EsDireccion(texto));
        var problemas = ArgumentosDelDemonio.Validar(new PlanDeSesion { Modo = ModoDeSala.Unirse, Nombre = "B", CarpetaDeDatos = Path.Combine(Base, "b"), Anfitrion = texto });
        Assert.Equal(vale, problemas.Count == 0);
    }

    [Fact]
    public void Nombre_obligatorio_y_sin_comillas()
    {
        Assert.Contains(ArgumentosDelDemonio.Validar(Crear() with { Nombre = " " }), p => p.Contains("Pon tu nombre"));
        Assert.Contains(ArgumentosDelDemonio.Validar(Crear() with { Nombre = "A\"na" }), p => p.Contains("comillas"));
    }

    [Fact]
    public void Localiza_el_demonio_junto_a_las_pruebas()
    {
        var ruta = ArgumentosDelDemonio.LocalizarDemonio(null, AppContext.BaseDirectory);
        Assert.NotNull(ruta);
        Assert.True(File.Exists(ruta));
        Assert.Null(ArgumentosDelDemonio.LocalizarDemonio(null, Path.GetPathRoot(Path.GetTempPath())!));
    }
}

public class RedPruebas
{
    [Fact]
    public void ZeroTier_primero_el_bucle_al_final_y_los_apagados_fuera()
    {
        var ordenados = Adaptadores.Ordenar([
            new AdaptadorDeRed("Bucle", "Loopback", "127.0.0.1", true, false, true),
            new AdaptadorDeRed("Wi-Fi", "Intel", "192.168.1.20", true, false, false),
            new AdaptadorDeRed("ZeroTier One [abc]", "ZeroTier Virtual Port", "10.147.17.5", true, true, false),
            new AdaptadorDeRed("Ethernet", "Realtek", "192.168.1.21", false, false, false),
        ]);
        Assert.Equal(["10.147.17.5", "192.168.1.20", "127.0.0.1"], ordenados.Select(a => a.Ipv4));
        Assert.Equal("10.147.17.5", Adaptadores.Recomendado(ordenados)!.Ipv4);
        Assert.Contains("ZeroTier", Adaptadores.Consejo(ordenados[0]));
        Assert.Contains("misma red local", Adaptadores.Consejo(ordenados[1]));
        Assert.Contains("Solo este PC", Adaptadores.Consejo(ordenados[2]));
    }

    [Fact]
    public void Sin_ZeroTier_recomienda_el_bucle_y_no_una_LAN_cualquiera()
    {
        var ordenados = Adaptadores.Ordenar([
            new AdaptadorDeRed("Wi-Fi", "Intel", "192.168.1.20", true, false, false),
            new AdaptadorDeRed("Bucle", "Loopback", "127.0.0.1", true, false, true),
        ]);
        Assert.True(Adaptadores.Recomendado(ordenados)!.EsBucle);
        Assert.True(Adaptadores.PareceZeroTier("x", "ZeroTier Virtual Port"));
        Assert.False(Adaptadores.PareceZeroTier("Wi-Fi", "Intel"));
    }

    [Fact]
    public void Listar_de_verdad_siempre_trae_el_bucle()
    {
        Assert.Contains(Adaptadores.Listar(), a => a.EsBucle);
    }

    [Fact]
    public void Puerto_ocupado_por_otro_en_esa_ip_o_en_todas()
    {
        IReadOnlyList<IPEndPoint> escuchas = [new(IPAddress.Parse("10.147.17.5"), 34333), new(IPAddress.Any, 40000)];
        Assert.Contains("ya lo usa otro programa", Puertos.ProblemaParaEscuchar("10.147.17.5", 34333, escuchas));
        Assert.Null(Puertos.ProblemaParaEscuchar("127.0.0.1", 34333, escuchas));
        Assert.NotNull(Puertos.ProblemaParaEscuchar("127.0.0.1", 40000, escuchas));
        Assert.Null(Puertos.ProblemaParaEscuchar("127.0.0.1", 0, escuchas));
    }
}

public class OrdenesDelLiderPruebas
{
    [Theory]
    [InlineData("Reposo", "Acampar")]
    [InlineData("CuriosidadPendiente", "Abrirla a mano")]
    [InlineData("TrampaPendiente", "Desarmarla")]
    [InlineData("ObstaculoPendiente", "Con la pala")]
    [InlineData("HambrePendiente", "Comer")]
    [InlineData("BotinPendiente", "Cogerlo")]
    [InlineData("FinDeCombate", "Acampar")]
    [InlineData("DescansoDeCampamento", "Descansar y levantar el campamento")]
    public void Cada_punto_de_lider_tiene_sus_ordenes(string punto, string una) =>
        Assert.Contains(OrdenesDelLider.Para(punto), o => o.Texto == una);

    [Fact]
    public void Un_turno_de_heroe_no_es_de_lider() => Assert.Empty(OrdenesDelLider.Para("TurnoDeHeroe"));

    [Fact]
    public void Las_que_piden_dato_lo_exigen_sin_espacios()
    {
        var ir = OrdenesDelLider.Para("Reposo")[0];
        Assert.True(ir.NecesitaDato);
        Assert.Equal("intento ir rooSALA1", OrdenesDelLider.Componer(ir, " rooSALA1 "));
        Assert.Throws<ArgumentException>(() => OrdenesDelLider.Componer(ir, ""));
        Assert.Throws<ArgumentException>(() => OrdenesDelLider.Componer(ir, "roo SALA"));
        Assert.Equal("intento acampar", OrdenesDelLider.Componer(OrdenesDelLider.Para("Reposo")[1], null));
    }

    [Fact]
    public void La_politica_del_doble_recorre_el_mapa_fijo()
    {
        var p = new PoliticaDelDoble();
        Assert.Equal("intento ir rooSALA1", p.Orden("Reposo"));
        Assert.Equal("intento curio altar mano", p.Orden("CuriosidadPendiente"));
        Assert.Equal("intento ir rooFINAL", p.Orden("Reposo"));
        Assert.Equal("intento fin", p.Orden("Reposo"));
        Assert.Null(p.Orden("TurnoDeHeroe"));
    }
}
