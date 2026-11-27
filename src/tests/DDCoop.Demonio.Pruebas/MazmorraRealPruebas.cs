using DDCoop.Juego;

namespace DDCoop.Demonio.Pruebas;

/// <summary>
/// [H4b] La mision fuera de combate sobre el juego real, SIN abrir el juego: (1) el MAPA leido de partidas REALES del
/// laboratorio (copias en tests\datos\perfiles: ruinas-entrada y ruinas-3-salas) contra lo que da el lector de Python
/// del laboratorio (`mazmorra.py Mapa.texto()`, volcado el 2026-10-06); (2) la conversion «id de sala -> clic»
/// contra el clic MEDIDO de e2e_h3 (`IrASala(0, -1)` lleva de rooH a rooG); (3) la traduccion de ordenes y de clases
/// de punto; (4) que <see cref="JuegoReal"/> despacha las ordenes de mazmorra al juego y captura la del lider.
/// </summary>
public class MazmorraRealPruebas
{
    private static string Perfil(string nombre) =>
        Path.Combine(DatosDePruebas.Carpeta(typeof(MazmorraRealPruebas).Assembly), "perfiles", nombre);

    [Fact]
    public void El_mapa_de_ruinas_entrada_sale_de_la_partida_igual_que_en_el_laboratorio()
    {
        var m = PartidaEnDisco.Mapa(Perfil("ruinas-entrada"));
        Assert.NotNull(m);
        Assert.Equal("rooH", m.Entrada);
        Assert.Equal(["rooA", "rooB", "rooC", "rooD", "rooE", "rooF", "rooG", "rooH"], m.Salas.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(8, m.Pasillos.Count);
        Assert.Equal("rooH", m.Zona);
        Assert.Equal("rooH", m.SalaAnterior);

        // SALA rooG pos=[1.0, 15.0] contenido=10 curio=tutorial_shovel combate=1 puertas=['rooD', 'rooH']
        var g = m.Salas["rooG"];
        Assert.Equal((1.0, 15.0), (g.X, g.Y));
        Assert.Equal(10, g.Casilla.Contenido);
        Assert.Equal(MapaDeMazmorra.HashDeNombre("tutorial_shovel"), g.Casilla.Curio);
        Assert.True(g.ConCombate && g.CurioPendiente && !g.Visitada);
        Assert.Equal(["rooD", "rooH"], m.Vecinas("rooG"));
        Assert.Equal(["rooA", "rooE", "rooG"], m.Vecinas("rooD"));
        Assert.True(m.Salas["rooH"].Visitada);

        // PASILLO corH rooG-rooH n=6 2:sconce ; corG rooD-rooG 1:combate 3:rubble ; corC rooB-rooC 1:tutorial_food 4:hambre
        var h = m.Pasillos["corH"];
        Assert.Equal(("rooG", "rooH", 6), (h.De, h.A, h.NCasillas));
        Assert.Equal(MapaDeMazmorra.HashDeNombre("sconce"), h.Casillas[2].Curio);
        Assert.Equal(7, h.Casillas[2].Contenido);
        Assert.True(h.Casillas[2].CurioPendiente);
        var cg = m.Pasillos["corG"];
        Assert.Equal(("rooD", "rooG"), (cg.De, cg.A));
        Assert.True(cg.Casillas[1].ConCombate);
        Assert.NotEqual(0u, cg.Casillas[3].Obstaculo);
        Assert.True(m.Pasillos["corC"].Casillas[4].Hambre);
        Assert.Equal(MapaDeMazmorra.HashDeNombre("tutorial_food"), m.Pasillos["corC"].Casillas[1].Curio);
    }

    [Fact]
    public void Ir_de_rooH_a_rooG_es_el_mismo_clic_que_el_medido_en_e2e_h3()
    {
        var m = PartidaEnDisco.Mapa(Perfil("ruinas-entrada"))!;
        // e2e_h3 sube de rooH a rooG con Operaciones.IrASala(0, -1): clic en llama + (0 * 55, 4 + -1 * 55). [MEDIDO]
        Assert.Equal((0 * Operaciones.PasoMapa, 4 - 1 * Operaciones.PasoMapa), m.DesdeLaLlama("rooH", "rooG"));
        Assert.Equal((Operaciones.PasoMapa, 4), m.DesdeLaLlama("rooA", "rooB"));
        Assert.Equal(["rooH", "rooG", "rooD", "rooA"], m.Camino("rooH", "rooA"));
        // La inversa (para interpretar el clic del lider): con la llama en (870, 640), el clic en (870, 589) es rooG.
        Assert.Equal("rooG", m.SalaEnElPunto("rooH", (870, 640), 870, 589));
        Assert.Null(m.SalaEnElPunto("rooH", (870, 640), 980, 589));
    }

    [Fact]
    public void Entrando_por_rooH_el_pasillo_corH_se_numera_al_reves_y_la_curiosidad_cae_en_la_baldosa_de_marcha_3()
    {
        var m = PartidaEnDisco.Mapa(Perfil("ruinas-entrada"))!;
        var marcha = m.CasillasEnMarcha("corH", "rooH");
        Assert.Equal([5, 4, 3, 2, 1, 0], marcha.Select(b => b.Casilla.N));
        var sconce = marcha.Single(b => b.Casilla.CurioPendiente);
        Assert.Equal(3, sconce.Marcha);
        Assert.Equal(3 * 720.0, sconce.Centro);
        Assert.Equal([0, 1, 2, 3, 4, 5], m.CasillasEnMarcha("corH", "rooG").Select(b => b.Casilla.N));
    }

    [Fact]
    public void En_ruinas_3_salas_el_grupo_esta_a_mitad_de_corG_y_rooG_ya_esta_visitada()
    {
        var m = PartidaEnDisco.Mapa(Perfil("ruinas-3-salas"))!;
        Assert.Equal("corG", m.Zona);
        Assert.Equal(4, m.Baldosa);
        Assert.True(m.Salas["rooG"].Visitada && m.Salas["rooH"].Visitada);
        Assert.False(m.Salas["rooD"].Visitada);
    }

    [Fact]
    public void Sin_incursion_no_hay_mapa()
    {
        Assert.Null(PartidaEnDisco.Mapa(Perfil("pueblo-semana1")));
    }

    public static TheoryData<AccionIncursion, string> Ordenes() => new()
    {
        { AccionIncursion.DeIrASala("rooG"), "ir rooG" },
        { AccionIncursion.DeAndarHasta(3), "andar 3" },
        { AccionIncursion.DeCruzarPuerta(), "puerta" },
        { AccionIncursion.DeCuriosidad("sconce", "mano"), "curio mano sconce" },
        { AccionIncursion.DeTrampa("pisar"), "trampa pisar" },
        { AccionIncursion.DeObstaculo("pala"), "obstaculo pala" },
        { AccionIncursion.DeHambre("comer"), "hambre comer" },
        { AccionIncursion.DeBotin("coger"), "botin coger" },
        { AccionIncursion.DeAntorcha(), "antorcha subir" },
        { AccionIncursion.DeAcampar(), "acampar" },
        { AccionIncursion.DeDescanso(), "descanso" },
        { AccionIncursion.DeRetirarDeMision(), "retirar" },
        { AccionIncursion.DeFin(), "fin" },
    };

    [Theory]
    [MemberData(nameof(Ordenes))]
    public void Cada_orden_de_mazmorra_se_traduce_para_el_juego_y_vuelve_igual(AccionIncursion accion, string esperada)
    {
        var orden = JuegoReal.AOrden(accion);
        Assert.NotNull(orden);
        Assert.Equal(esperada, orden.ToString());
        var vuelta = JuegoReal.AAccion(orden);
        Assert.NotNull(vuelta);
        Assert.Equal(accion.Describir(), vuelta.Describir());
    }

    [Fact]
    public void Las_acciones_de_combate_no_son_ordenes_de_mazmorra()
    {
        Assert.Null(JuegoReal.AOrden(AccionIncursion.DePasar(new UidHeroe(1))));
        Assert.Null(JuegoReal.AOrden(AccionIncursion.DeHabilidad(new UidHeroe(1), 1, "smite", RefActor.DeMonstruo(21, 1))));
    }

    [Fact]
    public void Cada_parada_del_juego_tiene_su_clase_de_punto()
    {
        foreach (var parada in Enum.GetValues<ClaseDeParada>())
        {
            var clase = JuegoReal.AClaseDePunto(parada);
            Assert.Equal(parada == ClaseDeParada.Reposo ? "Reposo" : parada.ToString(), clase.ToString());
        }
    }
}

/// <summary>[H4b] JuegoReal con el juego de pega: despacha las ordenes de mazmorra y captura la intencion del lider.</summary>
public class JuegoRealMazmorraPruebas
{
    private static readonly TimeSpan PlazoReal = TimeSpan.FromSeconds(10);

    private static (JuegoReal Juego, JuegoDePega Pega, BucleManual Bucle) Montar()
    {
        var bucle = new BucleManual();
        var registro = new RegistroEnMemoria(bucle.Reloj);
        var pega = new JuegoDePega();
        var juego = new JuegoReal(registro, Tiempos.PorDefecto, _ => pega.Relanzado());
        juego.Enlazar(bucle);
        Assert.True(juego.ArrancarAsync().Wait(PlazoReal));
        return (juego, pega, bucle);
    }

    private static T Esperar<T>(Task<T> tarea)
    {
        Assert.True(tarea.Wait(PlazoReal), "la operacion del juego no termino");
        return tarea.Result;
    }

    private static void Hecho(Task tarea) => Assert.True(tarea.Wait(PlazoReal), "la operacion del juego no termino");

    [Fact]
    public void Al_lanzar_el_juego_se_le_da_el_lector_del_mapa()
    {
        var (juego, pega, _) = Montar();
        using (juego)
        {
            Assert.NotNull(pega.Lector);
        }
    }

    [Fact]
    public void Las_ordenes_de_mazmorra_van_al_juego_y_su_resultado_vuelve()
    {
        var (juego, pega, _) = Montar();
        using (juego)
        {
            Assert.True(Esperar(juego.AplicarAccionAsync(AccionIncursion.DeIrASala("rooG"))).Aplicada);
            pega.ResultadoAlAplicar = new ResultadoDeAplicar(false, false, "no hay ningun pergamino de botin abierto", 3);
            var no = Esperar(juego.AplicarAccionAsync(AccionIncursion.DeBotin("coger")));
            Assert.False(no.Aplicada);
            Assert.Contains("botin", no.Detalle);
            Assert.Equal(["ir rooG", "botin coger"], pega.OrdenesDeMazmorra.Select(o => o.ToString()));

            // Una accion de combate sigue yendo por su camino (no es de mazmorra).
            pega.ResultadoAlAplicar = new ResultadoDeAplicar(true, true, "", 3);
            Esperar(juego.AplicarAccionAsync(AccionIncursion.DePasar(new UidHeroe(7))));
            Assert.Contains("pasar H7", pega.Llamadas);
            Assert.Equal(2, pega.OrdenesDeMazmorra.Count);
        }
    }

    [Fact]
    public void El_turno_del_lider_pone_la_porteria_en_modo_mazmorra_y_su_clic_en_el_mapa_sale_como_IR_A_SALA()
    {
        var (juego, pega, bucle) = Montar();
        using (juego)
        {
            var capturadas = new List<AccionCapturada>();
            juego.AlCapturarAccion += capturadas.Add;
            Hecho(juego.FijarCapturaAsync(new CapturaDeTurno(ModoDeCaptura.Captura, null, 9, "Lider: tu decides (Reposo)")));
            Assert.Contains("porteria mazmorra", pega.Llamadas);
            pega.Confirmar(new ConfirmacionRetenida("c_mapa", 870, 589, 0, 0, "", 0, 0, 0));
            Assert.True(bucle.DrenarHasta(() => capturadas.Count == 1, PlazoReal));
            Assert.Equal(TipoAccion.IrASala, capturadas[0].Accion.Tipo);
            Assert.Equal("rooG", capturadas[0].Accion.Opcion);
            Assert.Null(capturadas[0].Accion.Actor);
            Assert.Equal(9u, capturadas[0].Turno);
        }
    }

    [Fact]
    public void Un_clic_del_lider_que_no_es_ninguna_orden_no_manda_nada_y_vuelve_a_dejar_decidir()
    {
        var (juego, pega, bucle) = Montar();
        using (juego)
        {
            var avisos = new List<string>();
            var capturadas = new List<AccionCapturada>();
            juego.AlNoInterpretar += avisos.Add;
            juego.AlCapturarAccion += capturadas.Add;
            Hecho(juego.FijarCapturaAsync(new CapturaDeTurno(ModoDeCaptura.Captura, null, 4, "Lider")));
            pega.Confirmar(new ConfirmacionRetenida("c_retirada", 53, 93, 0, 0, "", 0, 0, 0));
            Assert.True(bucle.DrenarHasta(() => avisos.Count == 1, PlazoReal));
            Assert.Empty(capturadas);
            Assert.True(bucle.DrenarHasta(() => pega.Llamadas.Count(l => l == "porteria mazmorra") >= 2, PlazoReal));
        }
    }
}
