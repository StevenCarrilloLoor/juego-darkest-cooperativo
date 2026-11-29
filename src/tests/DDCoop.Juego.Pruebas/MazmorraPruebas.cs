using DDCoop.Juego;
using Xunit;

namespace DDCoop.Juego.Pruebas;

/// <summary>
/// [H4b] Lo PURO de la mazmorra (Mazmorra.cs), sin el juego: el hash de los nombres (contra los que el lector de
/// partidas del laboratorio resolvio en `ruinas-entrada`), el grafo y la conversion sala -> clic, y el reconocimiento
/// de pergaminos y de la llama sobre imagenes SINTETICAS pintadas con los colores y rectangulos medidos en el
/// laboratorio (`mazmorra.py`). Que esos umbrales aciertan en el juego real lo dice la verificacion con un juego.
/// </summary>
public class MazmorraPruebas
{
    private const int Ancho = 1280, Alto = 720;

    private static byte[] Lienzo() => new byte[Ancho * Alto * 4];

    private static void Pintar(byte[] bgra, (int X0, int Y0, int X1, int Y1) r, byte rr, byte gg, byte bb, double fraccion = 1.0)
    {
        int total = 0, pintados = 0;
        for (int y = r.Y0; y < r.Y1; y++)
            for (int x = r.X0; x < r.X1; x++)
            {
                total++;
                if (pintados >= total * fraccion) continue;
                int o = (y * Ancho + x) * 4;
                bgra[o] = bb;
                bgra[o + 1] = gg;
                bgra[o + 2] = rr;
                bgra[o + 3] = 255;
                pintados++;
            }
    }

    private static void Oro(byte[] b, (int, int, int, int) r) => Pintar(b, r, 0xD0, 0xA0, 0x40, 0.5);
    private static void Claro(byte[] b, (int, int, int, int) r) => Pintar(b, r, 0xE0, 0xE0, 0xE0, 0.5);
    private static void Rojo(byte[] b, (int, int, int, int) r) => Pintar(b, r, 0xA0, 0x10, 0x10, 0.5);

    [Fact]
    public void El_hash_de_un_nombre_es_el_que_guarda_el_juego()
    {
        // Resueltos por dson.py del laboratorio en persist.map.json de ruinas-entrada: Hash(1645838743, 'sconce'),
        // Hash(3516277644, 'tutorial_shovel').
        Assert.Equal(1645838743u, MapaDeMazmorra.HashDeNombre("sconce"));
        Assert.Equal(3516277644u, MapaDeMazmorra.HashDeNombre("tutorial_shovel"));
        Assert.True(MapaDeMazmorra.EsLaCuriosidad("aqui", 1645838743u));
        Assert.True(MapaDeMazmorra.EsLaCuriosidad("sconce", 1645838743u));
        Assert.False(MapaDeMazmorra.EsLaCuriosidad("altar", 1645838743u));
    }

    private static MapaDeMazmorra MapaPequeno()
    {
        static CasillaDeMapa C(int n, double x, double y, int contenido = 0, uint curio = 0, uint obst = 0) => new(n, x, y, contenido, curio, 0, obst, 1);
        var salas = new[]
        {
            new SalaDeMapa("rooA", 1, 1, C(0, 1, 1, 10, 77)), new SalaDeMapa("rooB", 8, 1, C(0, 8, 1)), new SalaDeMapa("rooD", 1, 8, C(0, 1, 8)),
        };
        var pasillos = new[]
        {
            new PasilloDeMapa("corA", "rooA", "rooB", Enumerable.Range(0, 6).Select(i => C(i, 2 + i, 1, i == 3 ? 7 : 0, i == 3 ? 55u : 0)).ToArray(), false),
            new PasilloDeMapa("corB", "rooA", "rooD", Enumerable.Range(0, 6).Select(i => C(i, 1, 2 + i, i == 2 ? 4 : 0, 0, i == 2 ? 9u : 0)).ToArray(), false),
        };
        return new MapaDeMazmorra("rooA", salas, pasillos, "rooA");
    }

    [Fact]
    public void El_grafo_da_vecinas_camino_y_orden_de_marcha()
    {
        var m = MapaPequeno();
        Assert.Equal(new[] { "rooB", "rooD" }, m.Vecinas("rooA"));
        Assert.Equal("corA", m.PasilloEntre("rooB", "rooA"));
        Assert.Null(m.PasilloEntre("rooB", "rooD"));
        Assert.Equal(new[] { "rooB", "rooA", "rooD" }, m.Camino("rooB", "rooD"));
        Assert.Equal(new[] { 5, 4, 3, 2, 1, 0 }, m.CasillasEnMarcha("corA", "rooB").Select(b => b.Casilla.N));
        Assert.Equal("rooB", m.OtroExtremo("corA", "rooA"));
        Assert.True(m.Salas["rooA"].CurioPendiente && m.Salas["rooA"].ConCombate);
    }

    [Fact]
    public void Una_sala_contigua_se_pulsa_a_55_px_de_la_llama_y_4_mas_abajo()
    {
        var m = MapaPequeno();
        Assert.Equal((55, 4), m.DesdeLaLlama("rooA", "rooB"));
        Assert.Equal((0, 59), m.DesdeLaLlama("rooA", "rooD"));
        Assert.Equal((-55, 4), m.DesdeLaLlama("rooB", "rooA"));
        // Desde una baldosa de pasillo: la llama esta en la baldosa (marcha 2 de corA saliendo de rooA = pos 4,1).
        Assert.Equal(((int)Math.Round((8 - 4) * 55.0 / 7.0, MidpointRounding.AwayFromZero), 4), m.DesdeLaLlama("corA", "rooB", 2, "rooA"));
        Assert.Equal("rooB", m.SalaEnElPunto("rooA", (800, 600), 855, 604));
        Assert.Equal("rooD", m.SalaEnElPunto("rooA", (800, 600), 802, 660));
        Assert.Null(m.SalaEnElPunto("rooA", (800, 600), 830, 630));
    }

    [Fact]
    public void Sin_pergamino_la_ventana_es_ninguna()
    {
        Assert.Equal(VentanaDeMazmorra.Ninguna, InterfazDeMazmorra.Clasificar(Lienzo(), Ancho));
    }

    [Fact]
    public void Rotulo_dorado_y_mano_es_una_curiosidad()
    {
        var b = Lienzo();
        Oro(b, InterfazDeMazmorra.RectTitulo);
        Claro(b, InterfazDeMazmorra.RectCurioInvestigar);
        Assert.Equal(VentanaDeMazmorra.Curio, InterfazDeMazmorra.Clasificar(b, Ancho));
    }

    [Fact]
    public void Rotulo_dorado_mano_y_X_roja_es_el_botin()
    {
        var b = Lienzo();
        Oro(b, InterfazDeMazmorra.RectTitulo);
        Claro(b, InterfazDeMazmorra.RectBotinTomarTodo);
        Rojo(b, InterfazDeMazmorra.RectBotinCerrar);
        Assert.Equal(VentanaDeMazmorra.Botin, InterfazDeMazmorra.Clasificar(b, Ancho));
    }

    [Fact]
    public void El_rotulo_solo_es_otro_y_el_pergamino_basico_necesita_su_dibujo()
    {
        var b = Lienzo();
        Oro(b, InterfazDeMazmorra.RectTitulo);
        Assert.Equal(VentanaDeMazmorra.Otro, InterfazDeMazmorra.Clasificar(b, Ancho));

        var hambre = Lienzo();
        var r = InterfazDeMazmorra.RectTituloBasico;
        Oro(hambre, (r.X0, r.Y0, r.X1, InterfazDeMazmorra.RectTitulo.Y0));   // el texto del basico va por encima del lateral
        Assert.Equal(VentanaDeMazmorra.Ninguna, InterfazDeMazmorra.Clasificar(hambre, Ancho));   // la frase dorada del narrador
        Claro(hambre, InterfazDeMazmorra.RectDibujoBasico);
        Assert.Equal(VentanaDeMazmorra.Pergamino, InterfazDeMazmorra.Clasificar(hambre, Ancho));
        Assert.Equal(VentanaDeMazmorra.Mision, InterfazDeMazmorra.Clasificar(Lienzo(), Ancho, misionCompleta: true));
    }

    [Fact]
    public void La_escena_tenida_de_rojo_por_poca_luz_no_es_un_botin()
    {
        var b = Lienzo();
        Rojo(b, (0, 0, Ancho, Alto));
        Assert.Equal(VentanaDeMazmorra.Ninguna, InterfazDeMazmorra.Clasificar(b, Ancho));
    }

    [Fact]
    public void La_llama_del_grupo_se_encuentra_en_el_panel_del_mapa()
    {
        var b = Lienzo();
        Assert.Null(InterfazDeMazmorra.Llama(b, Ancho));
        Pintar(b, (860, 630, 870, 640), 0xE0, 0x60, 0x10);
        Assert.Equal((864, 634), InterfazDeMazmorra.Llama(b, Ancho));
        Pintar(b, (700, 520, 760, 580), 0xE0, 0x60, 0x10);        // demasiado grande: no es la llama
        Assert.Null(InterfazDeMazmorra.Llama(b, Ancho));
    }

    [Fact]
    public void La_cifra_naranja_de_una_casilla_del_inventario_no_pasa_por_la_llama()
    {
        // [MEDIDO 2026-10-07, e2e_h4] la falsa llama (inventario a la vista) y las llamas de verdad vistas en el mapa.
        Assert.True(InterfazDeMazmorra.EnLaCifraDeUnaCasilla(817, 700));
        foreach (var (x, y) in new[] { (802, 682), (802, 631), (802, 626), (855, 586) })
            Assert.False(InterfazDeMazmorra.EnLaCifraDeUnaCasilla(x, y));
        var b = Lienzo();
        Pintar(b, (812, 690, 822, 700), 0xE0, 0x60, 0x10);              // una «llama» en la cifra de inventario_4_2
        Assert.Null(InterfazDeMazmorra.Llama(b, Ancho));
    }

    // ---- [28-nov-2026, seguimiento 7 b del port] ir a una sala con el inventario a la vista ---------------------------

    /// <summary>Capturas de verdad del laboratorio (1280x720, ruinas-entrada, 5-oct-2026): el panel con el INVENTARIO y oro
    /// (1.025 de oro y una gema, tras coger un botin) y el panel con el MAPA en rooH.</summary>
    private static string CapturaDelLab(string nombre) => Path.Combine(Rutas.Lab, "evidencia", "mazmorra", "exploracion", nombre);

    /// <summary>[Refutacion parcial, MEDIDO 28-nov-2026] Con el inventario y ORO a la vista el detector NO ve ninguna llama: el
    /// oro es amarillo, no el naranja de la llama (0 pixeles «llama» en el panel). En el mapa de la misma mazmorra la ve donde
    /// la midieron las e2e (802,682 en rooH). La falsa llama del 6-oct (817,700) era la cifra naranja de una casilla (prueba de
    /// arriba).</summary>
    [Fact]
    public void Con_el_inventario_y_oro_a_la_vista_el_detector_no_ve_llama_y_en_el_mapa_si()
    {
        string inventario = CapturaDelLab("e09-botin-cogido.png"), mapa = CapturaDelLab("e02-mapa.png");
        if (!File.Exists(inventario) || !File.Exists(mapa)) return;                     // sin laboratorio no hay capturas
        var (ancho, _, bgra) = Png.Leer(inventario);
        Assert.Equal(0, InterfazDeMazmorra.Contar(bgra, ancho, InterfazDeMazmorra.RectMapa, InterfazDeMazmorra.EsLlama));
        Assert.Null(InterfazDeMazmorra.Llama(bgra, ancho));
        var (ancho2, _, bgra2) = Png.Leer(mapa);
        Assert.Equal((802, 682), InterfazDeMazmorra.Llama(bgra2, ancho2));
    }

    /// <summary>Lo que hace <see cref="InterfazDeMazmorra.PulsarSala"/> en un panel de pega: cada vez que «ensena el mapa»
    /// devuelve la siguiente llama de la lista (la ultima se repite) y el viaje solo arranca con un clic en el punto bueno.</summary>
    private static (InterfazDeMazmorra.ClicEnElMapa R, List<(int X, int Y)> Clics, int Vistas) Pulsar(
        (int X, int Y)?[] llamas, (int X, int Y) bueno, int dx, int dy)
    {
        var clics = new List<(int X, int Y)>();
        int vistas = 0;
        var r = InterfazDeMazmorra.PulsarSala(() => llamas[Math.Min(vistas++, llamas.Length - 1)], dx, dy,
            (x, y) => clics.Add((x, y)), () => clics.Count > 0 && clics[^1] == bueno, "rooG");
        return (r, clics, vistas);
    }

    /// <summary>[El fallo] La orden «sala» (Operaciones.IrASala) daba por buena la PRIMERA llama estable y hacia UN clic sin mirar si el
    /// viaje arrancaba: con una llama falsa (la del inventario del 6-oct, 817,700) el clic caia fuera de la sala y esperaba 90 s
    /// para nada. Ahora, como el camino de H4: si el viaje no arranca, vuelve a ensenar el mapa y repite, y el clic bueno llega.
    /// La llama buena y el desplazamiento son los de las e2e (llama 802,682; rooH -> rooG = (0,-51)).</summary>
    [Fact]
    public void Si_el_clic_en_el_mapa_no_arranca_el_viaje_se_vuelve_a_ensenar_el_mapa_y_se_repite()
    {
        var (r, clics, vistas) = Pulsar([(817, 700), (802, 682)], (802, 631), 0, -51);
        Assert.True(r.Arranco);
        Assert.Equal([(817, 649), (802, 631)], clics);                       // el primero, en falso; el segundo, el bueno
        Assert.Equal(2, vistas);                                               // se volvio a ensenar el mapa antes del segundo
        Assert.Equal(2, r.Clics);
        Assert.Contains("clic en el mapa (802,631) = llama 802,682 + (0,-51)", r.Relato);
    }

    [Fact]
    public void Si_el_viaje_no_arranca_nunca_o_no_hay_llama_lo_dice_sin_pulsar_de_mas()
    {
        var nunca = Pulsar([(817, 700)], (802, 631), 0, -51);
        Assert.False(nunca.R.Arranco);
        Assert.Equal(6, nunca.Clics.Count);                                    // seis intentos, como el camino de H4
        Assert.Equal(6, nunca.R.Clics);

        var sinLlama = Pulsar([null], (802, 631), 0, -51);
        Assert.False(sinLlama.R.Arranco);
        Assert.Empty(sinLlama.Clics);
        Assert.Equal("no veo la llama del grupo en el panel del mapa", sinLlama.R.Porque);

        // La sala cae fuera del panel del mapa: no se pulsa (centrar o arrastrar el mapa esta SIN PORTAR).
        var fuera = Pulsar([(1060, 682)], (1115, 686), 55, 4);
        Assert.False(fuera.R.Arranco);
        Assert.Empty(fuera.Clics);
        Assert.StartsWith("la sala rooG cae fuera del panel del mapa", fuera.R.Porque);
    }

    [Fact]
    public void Las_zonas_de_la_porteria_de_mazmorra_llevan_prefijo_y_no_pisan_las_de_combate()
    {
        var zonas = InterfazDeMazmorra.ZonasDeLaPorteria();
        Assert.All(zonas, z => Assert.True(z.Nombre.StartsWith("c_", StringComparison.Ordinal) || z.Nombre.StartsWith("p_", StringComparison.Ordinal)));
        Assert.Contains(zonas, z => z.Nombre == "c_mapa");
        Assert.Contains(zonas, z => z.Nombre == "p_pestana_mapa");
        var combate = new GeometriaDeCombate(Ancho).Zonas().Select(z => z.Nombre).ToHashSet();
        Assert.DoesNotContain(zonas, z => combate.Contains(z.Nombre));
    }

    [Fact]
    public void La_orden_de_mazmorra_se_describe_en_una_linea()
    {
        Assert.Equal("ir rooG", new OrdenDeMazmorra("ir", "rooG").ToString());
        Assert.Equal("curio mano sconce", new OrdenDeMazmorra("curio", "mano", "sconce").ToString());
        Assert.Equal("campamento wound_care H7 ->H8", new OrdenDeMazmorra("campamento", Contenido: "wound_care", Heroe: 7, Objetivo: 8).ToString());
    }

    [Fact]
    public void La_compilacion_conocida_trae_la_X_y_la_luz_y_no_cambia_la_configuracion_del_agente()
    {
        var c = Compilaciones.SinSteam25463639;
        Assert.Equal(0x294, c.DesplazamientoDeMazmorra("x_grupo"));
        Assert.Equal(0x5F14, c.DesplazamientoDeMazmorra("luz"));
        Assert.Equal(-1, c.DesplazamientoDeMazmorra("no_existe"));
        Assert.DoesNotContain("x_grupo", c.ConfiguracionDelAgente());
    }
}
