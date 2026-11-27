using DDCoop.Juego;

namespace DDCoop.Demonio.Pruebas;

/// <summary>
/// [Paquete, M1 y m1] Lo que el demonio le cuenta solo a la App en cada punto de la expedicion: el ORDEN del grupo (en
/// combate, el del combate), que ENEMIGO es cada numero de combate y donde queda cada SALA desde el grupo. Puro: sin juego.
/// La formacion de abajo es la de verdad de e2e_h5b (16-oct-2026, orden «actores» en el combate de rooF).
/// </summary>
public class FormacionParaLaAppPruebas
{
    private static readonly ActorEnCombate[] Combate =
    [
        new(1, "crusader", true, [3], false), new(2, "highwayman", true, [4], false), new(7, "plague_doctor", true, [1], false), new(8, "vestal", true, [2], false),
        new(25, "skeleton_defender_A", false, [1], false), new(26, "skeleton_militia_A", false, [2], false),
        new(27, "skeleton_courtier_A", false, [3], false), new(28, "skeleton_arbalist_A", false, [4], false),
    ];

    private static MapaDeMazmorra Mapa(string zona = "rooC", IReadOnlyList<int>? grupo = null)
    {
        static CasillaDeMapa C(int n, double x, double y) => new(n, x, y, 0, 0, 0, 0, 1);
        var salas = new[] { new SalaDeMapa("rooC", 10, 10, C(0, 10, 10)), new SalaDeMapa("rooF", 17, 10, C(0, 17, 10)), new SalaDeMapa("rooB", 10, 3, C(0, 10, 3)) };
        var pasillos = new[] { new PasilloDeMapa("corA", "rooC", "rooF", Enumerable.Range(0, 6).Select(i => C(i, 11 + i, 10)).ToArray(), false) };
        return new MapaDeMazmorra("rooC", salas, pasillos, zona, zona.StartsWith("cor", StringComparison.Ordinal) ? 2 : 0, "rooC")
        {
            Incursion = DatosDeIncursion.Vacios with { Grupo = grupo ?? new[] { 1, 2, 7, 8 } },
        };
    }

    [Fact]
    public void En_combate_el_orden_es_el_del_combate_y_se_cuentan_los_enemigos()
    {
        var l = FormacionParaLaApp.Calcular(ClaseDePunto.TurnoDeHeroe, Combate, null);
        Assert.Equal("heroes=7,8,1,2", l.Grupo);                                   // la partida decia 1,2,7,8 (emboscada)
        Assert.Equal("lista=\"25:skeleton_defender_A:1;26:skeleton_militia_A:2;27:skeleton_courtier_A:3;28:skeleton_arbalist_A:4\"", l.Enemigos);
        Assert.Null(l.Salas);
    }

    [Fact]
    public void Al_acabar_el_combate_el_orden_sigue_siendo_el_del_combate_y_no_se_repiten_los_enemigos()
    {
        var l = FormacionParaLaApp.Calcular(ClaseDePunto.FinDeCombate, Combate, null);
        Assert.Equal("heroes=7,8,1,2", l.Grupo);
        Assert.Null(l.Enemigos);
    }

    [Fact]
    public void Un_heroe_muerto_y_un_cadaver_no_cuentan_como_grupo()
    {
        ActorEnCombate[] f = [new(7, "plague_doctor", true, [1], false), new(8, "vestal", true, [2], false), new(1, "crusader", true, [], false), new(30, "corpse_A", false, [3], true)];
        var l = FormacionParaLaApp.Calcular(ClaseDePunto.TurnoDeHeroe, f, null);
        Assert.Equal("heroes=7,8", l.Grupo);
        Assert.Equal("lista=\"30:corpse_A:3\"", l.Enemigos);
    }

    [Fact]
    public void Fuera_de_combate_el_orden_es_el_de_la_partida_y_se_dice_donde_queda_cada_sala()
    {
        var l = FormacionParaLaApp.Calcular(ClaseDePunto.Reposo, null, Mapa());
        Assert.Equal("heroes=1,2,7,8", l.Grupo);
        Assert.Null(l.Enemigos);
        Assert.Equal("aqui=rooC salas=\"rooB:0,-7;rooC:0,0;rooF:7,0\"", l.Salas);    // rooF a la derecha, rooB arriba
    }

    [Fact]
    public void En_un_pasillo_las_salas_se_dicen_desde_la_baldosa_del_grupo()
    {
        var l = FormacionParaLaApp.Calcular(ClaseDePunto.ObstaculoPendiente, null, Mapa("corA"));
        Assert.Equal("aqui=corA salas=\"rooB:-3,-7;rooC:-3,0;rooF:4,0\"", l.Salas);
    }

    [Fact]
    public void Sin_mapa_ni_formacion_no_se_cuenta_nada_y_nunca_falla()
    {
        Assert.True(FormacionParaLaApp.Calcular(ClaseDePunto.Reposo, null, null).Vacia);
        Assert.True(FormacionParaLaApp.Calcular(ClaseDePunto.TurnoDeHeroe, null, null).Vacia);
        Assert.Null(FormacionParaLaApp.LineaDeSalas(new MapaDeMazmorra("rooA", [], [], "", 0, "")));
    }

    [Fact]
    public void Solo_se_repite_lo_que_cambia()
    {
        var dicho = LineasParaLaApp.Nada;
        var a = FormacionParaLaApp.Calcular(ClaseDePunto.TurnoDeHeroe, Combate, null);
        var nuevo = FormacionParaLaApp.SoloLoNuevo(a, dicho);
        Assert.Equal(a, nuevo);
        dicho = FormacionParaLaApp.Recordar(dicho, nuevo);
        Assert.True(FormacionParaLaApp.SoloLoNuevo(a, dicho).Vacia);                // el mismo turno otra vez: nada
        // Un heroe se mueve: solo el grupo.
        ActorEnCombate[] movido = [.. Combate.Select(x => x.Guid switch { 7 => x with { Rangos = [2] }, 8 => x with { Rangos = [1] }, _ => x })];
        var b = FormacionParaLaApp.SoloLoNuevo(FormacionParaLaApp.Calcular(ClaseDePunto.TurnoDeHeroe, movido, null), dicho);
        Assert.Equal("heroes=8,7,1,2", b.Grupo);
        Assert.Null(b.Enemigos);
        Assert.Null(b.Salas);
    }

    [Fact]
    public void Ningun_identificador_raro_rompe_la_linea()
    {
        ActorEnCombate[] f = [new(5, "raro \"x\";y:z", false, [1], false)];
        Assert.Equal("lista=\"5:raroxyz:1\"", FormacionParaLaApp.LineaDeEnemigos(f));
    }
}

/// <summary>
/// [D10, 16-oct-2026] Lo ya contado a la App lo comparten el vigia (apunta en cada punto) y la carga de una partida (lo
/// olvida). El defecto: el vigia leia lo dicho, la carga lo olvidaba, y el vigia escribia encima lo de antes; tras la carga
/// no se volvia a contar nada. Las pruebas reproducen ese cruce en orden fijo (sin hilos ni relojes).
/// </summary>
public class LoContadoALaAppPruebas
{
    private static readonly LineasParaLaApp EnCombate = new("heroes=7,8,1,2", "lista=\"25:skeleton_defender_A:1\"", null);

    [Fact]
    public void Una_carga_entre_leer_el_juego_y_apuntar_no_se_pierde_y_tras_la_carga_se_cuenta_todo()
    {
        var c = new LoContadoALaApp();
        Assert.Equal(EnCombate, c.Anotar(EnCombate, c.Vuelta));            // primer punto: todo es nuevo
        var vuelta = c.Vuelta;                                              // el vigia empieza un punto (lee el juego...)
        c.Olvidar();                                                        // ...y mientras tanto la cola carga una partida
        c.Anotar(EnCombate, vuelta);                                        // el vigia acaba ese punto (lo que devuelva se cuenta; no se apunta)
        Assert.Equal(LineasParaLaApp.Nada, c.Dicho);                        // el olvido de la carga sigue en pie
        Assert.Equal(EnCombate, c.Anotar(EnCombate, c.Vuelta));            // el primer punto tras la carga lo cuenta TODO
    }

    [Fact]
    public void Sin_cargas_lo_ya_dicho_no_se_repite_y_lo_que_cambia_si()
    {
        var c = new LoContadoALaApp();
        Assert.Equal(EnCombate, c.Anotar(EnCombate, c.Vuelta));
        Assert.True(c.Anotar(EnCombate, c.Vuelta).Vacia);
        var movido = EnCombate with { Grupo = "heroes=8,7,1,2" };
        Assert.Equal(new LineasParaLaApp("heroes=8,7,1,2", null, null), c.Anotar(movido, c.Vuelta));
        Assert.Equal(movido, c.Dicho);
    }

    [Fact]
    public void Olvidar_sube_la_vuelta_y_vacia_lo_dicho()
    {
        var c = new LoContadoALaApp();
        c.Anotar(EnCombate, c.Vuelta);
        var antes = c.Vuelta;
        c.Olvidar();
        Assert.Equal(antes + 1, c.Vuelta);
        Assert.Equal(LineasParaLaApp.Nada, c.Dicho);
    }

    [Fact]
    public async Task Con_vigia_y_cargas_a_la_vez_tras_cada_olvido_se_vuelve_a_contar_todo()
    {
        // Muchos puntos y cargas cruzados de verdad (dos hilos); lo que se comprueba no depende del orden en que caigan.
        var c = new LoContadoALaApp();
        using var fin = new CancellationTokenSource();
        var vigia = Task.Run(() =>
        {
            while (!fin.IsCancellationRequested) c.Anotar(EnCombate, c.Vuelta);
        });
        for (var i = 0; i < 2000; i++) c.Olvidar();
        fin.Cancel();
        await vigia.WaitAsync(TimeSpan.FromSeconds(10));                    // el bucle del vigia acaba solo al cancelarse
        Assert.True(vigia.IsCompletedSuccessfully);
        c.Olvidar();
        Assert.Equal(EnCombate, c.Anotar(EnCombate, c.Vuelta));
    }
}
