using Xunit;

namespace DDCoop.Juego.Pruebas;

/// <summary>
/// [E3b] Las piezas PURAS del combate cooperativo (<c>Combate.cs</c>), sin abrir el juego: lo que dice la memoria
/// (respuesta de la orden `combate` del agente), la geometria de la interfaz, la formacion y el RESUMEN DEL TRAMO
/// sacados del registro. Los registros reales son los de las gemelas del laboratorio (`app-A.log` / `app-B.log`:
/// misma partida, misma semilla y mismas ordenes, un combate ganado contra dos esqueletos).
/// </summary>
public class CombatePruebas
{
    private static readonly Compilacion C = Compilaciones.SinSteam25463639;

    private static Suceso L(string texto) => RegistroDelJuego.Clasificar("[2026-10-05 00:59:28] [INFO] [General] " + texto);

    private static bool EsHeroe(string clase) => clase is "crusader" or "highwayman" or "plague_doctor" or "vestal";

    [Fact]
    public void LaLecturaDeMemoriaSeAnalizaYDiceSiEsperaLaOrdenDeUnHeroe()
    {
        var m = LecturaDeCombate.Analizar("raid=1 app=8 arena=0 estado=30 ronda=2 indice=3 turnos=6 actor=h:7 directo=h:7 mascara=4 habilidad=incision objetivos=m:21 orden=h:1,m:21,m:22,h:7,h:2,h:8");
        Assert.True(m.EnIncursion && m.EnCombate);
        Assert.Equal((8, 0, 30, 2, 3, 6, 4), (m.App, m.Arena, m.Estado, m.Ronda, m.Indice, m.Turnos, m.Mascara));
        Assert.Equal(new RefDeActor(true, 7), m.DeTurno);
        Assert.Equal("incision", m.Habilidad);
        Assert.Equal(new[] { new RefDeActor(false, 21) }, m.Objetivos);
        Assert.Equal(6, m.Orden.Count);
        Assert.True(m.EsperaOrdenDeHeroe(C));

        // Turno de MONSTRUO en el mismo estado de eleccion (los monstruos pasan por el): NO espera a un heroe.
        var monstruo = LecturaDeCombate.Analizar("raid=1 app=8 arena=0 estado=30 ronda=1 indice=1 turnos=6 actor=m:21 directo=m:21 mascara=1 habilidad=cudgel objetivos=h:1 orden=-");
        Assert.False(monstruo.EsperaOrdenDeHeroe(C));
        Assert.Empty(monstruo.Orden);

        // Animacion (bs_after_turn = 34): la decision ejecutada sigue legible, pero no se espera orden.
        var animacion = LecturaDeCombate.Analizar("raid=1 app=8 arena=0 estado=34 ronda=1 indice=0 turnos=6 actor=h:1 directo=h:1 mascara=1 habilidad=smite objetivos=m:21 orden=h:1");
        Assert.False(animacion.EsperaOrdenDeHeroe(C));
        Assert.True(animacion.EnCombate);

        // El indice y el puntero directo no casan (cambio de ronda): no es senal firme.
        Assert.False(LecturaDeCombate.Analizar("raid=1 app=8 arena=0 estado=29 ronda=2 indice=0 turnos=6 actor=h:1 directo=h:7 mascara=1 habilidad=- objetivos=- orden=-").EsperaOrdenDeHeroe(C));

        // Sin habilidad elegida («-») y sin objetivos; y fuera de una incursion.
        var sin = LecturaDeCombate.Analizar("raid=1 app=8 arena=0 estado=29 ronda=1 indice=0 turnos=6 actor=h:1 directo=h:1 mascara=1 habilidad=- objetivos=- orden=h:1");
        Assert.Equal(("", 0), (sin.Habilidad, sin.Objetivos.Count));
        Assert.True(sin.EsperaOrdenDeHeroe(C));
        var fuera = LecturaDeCombate.Analizar("raid=0 app=19 arena=0");
        Assert.False(fuera.EnIncursion || fuera.EnCombate || fuera.EsperaOrdenDeHeroe(C));
        Assert.Equal(19, fuera.App);
        var reposo = LecturaDeCombate.Analizar("raid=1 app=8 arena=0 estado=0 ronda=0 indice=0 turnos=0 actor=- directo=- mascara=0 habilidad=- objetivos=- orden=-");
        Assert.True(reposo.EnIncursion && !reposo.EnCombate && reposo.DeTurno is null);
    }

    [Fact]
    public void UnaConfirmacionRetenidaSeAnaliza()
    {
        var c = ConfirmacionRetenida.Analizar("zona:m1,x:761,y:400,heroe:7,estado:30,habilidad:incision,ranura:3,ronda:1,indice:2");
        Assert.NotNull(c);
        Assert.Equal(("m1", 761, 400, 7, 30, "incision", 3, 1, 2), (c.Zona, c.X, c.Y, c.Heroe, c.Estado, c.Habilidad, c.Ranura, c.Ronda, c.Indice));
        Assert.Equal("", ConfirmacionRetenida.Analizar("zona:pasar,x:606,y:527,heroe:2,estado:29,habilidad:-,ranura:0,ronda:1,indice:5")!.Habilidad);
        Assert.Null(ConfirmacionRetenida.Analizar("x:1,y:2"));
    }

    [Fact]
    public void LaGeometriaDaLosPuestosMedidosPorElLaboratorio()
    {
        // [MEDIDO, investigacion\combate\INFORME.md seccion 4, disposicion «sala» a 1280x720]: heroes 519, 415, 312,
        // 208 y monstruos 761, 865, 968, 1072.
        var g = new GeometriaDeCombate(1280);
        Assert.Equal(new[] { 519, 415, 312, 208 }, Enumerable.Range(1, 4).Select(r => (int)Math.Round(g.XDePuesto(true, r))).ToArray());
        Assert.Equal(new[] { 761, 865, 968, 1072 }, Enumerable.Range(1, 4).Select(r => (int)Math.Round(g.XDePuesto(false, r))).ToArray());
        Assert.Equal((761, 400), g.PuntoDeActor(false, [1]));
        Assert.Equal((813, 400), g.PuntoDeActor(false, [1, 2]));       // un monstruo de dos huecos: entre sus dos puestos
        Assert.Equal((519, 400), g.PuntoDeActor(true, [1]));
        Assert.Equal((606, 527), g.PuntoDePasar);                      // rect `pasar` de mapa_ui: 600..613 x 503..551
        Assert.Equal((371, 527), g.PuntoDeHabilidad(1));               // rect `habilidad_1`: 347..395 x 503..551
        Assert.Equal((523, 527), g.PuntoDeHabilidad(4));

        var zonas = g.Zonas();
        Assert.Equal(new[] { "hab1", "hab2", "hab3", "hab4", "pasar", "h1", "h2", "h3", "h4", "m1", "m2", "m3", "m4" }, zonas.Select(z => z.Nombre).ToArray());
        Assert.Equal("m1", g.ZonaDe(761, 400));
        Assert.Equal("m4", g.ZonaDe(1072, 400));
        Assert.Equal("h1", g.ZonaDe(519, 400));
        Assert.Equal("h4", g.ZonaDe(208, 300));
        Assert.Equal("pasar", g.ZonaDe(606, 527));
        Assert.Equal("hab3", g.ZonaDe(472, 510));
        Assert.Equal("", g.ZonaDe(640, 215));                          // donde se aparca el raton: nada
        Assert.Equal("", g.ZonaDe(573, 527));                          // el icono de MOVER no es zona: este hito no lo lleva
        Assert.Equal("", g.ZonaDe(761, 480));                          // debajo del actor
        // Ninguna zona se solapa con otra.
        foreach (var a in zonas)
            foreach (var b in zonas)
                if (a.Nombre != b.Nombre) Assert.False(a.X0 < b.X1 && b.X0 < a.X1 && a.Y0 < b.Y1 && b.Y0 < a.Y1, $"{a.Nombre} y {b.Nombre} se solapan");

        // A otro ancho todo se escala (2560x1440 = el doble).
        var doble = new GeometriaDeCombate(2560);
        Assert.Equal((1522, 800), doble.PuntoDeActor(false, [1]));
        Assert.Equal("m1", doble.ZonaDe(1522, 800));
    }

    [Fact]
    public void LaFormacionSaleDeLosBloquesDelRegistroConCadaveresYSinLosQueDesaparecen()
    {
        var s = new SeguimientoDeCombate(EsHeroe);
        s.Procesar(L("Battle!"));
        s.Procesar(L("[CB] RERANK-POS guid=1 (crusader) spacingIndex=0 rank=0x1 pos=1 curX=100.0 -> targetX=100.0"));
        s.Procesar(L("[CB] RERANK-POS guid=7 (plague_doctor) spacingIndex=1 rank=0x2 pos=2 curX=50.0 -> targetX=50.0"));
        s.Procesar(L("[CB] RERANK-POS guid=21 (skeleton_common_A) spacingIndex=0 rank=0x1 pos=1 curX=300.0 -> targetX=300.0"));
        s.Procesar(L("PID: 1 Name: Rules Random uniform: 0.5 Seed: 123"));            // una tirada en medio NO cierra el bloque
        s.Procesar(L("[CB] RERANK-POS guid=22 (ghoul_A) spacingIndex=1 rank=0x6 pos=2 curX=400.0 -> targetX=400.0"));
        s.Procesar(L("Battle: state change to bs_create, (from bs_none)"));
        Assert.Equal(new[] { "1:crusader:heroe:1", "7:plague_doctor:heroe:2", "21:skeleton_common_A:monstruo:1", "22:ghoul_A:monstruo:2" }, s.Actores.Select(a => a.ToString()).ToArray());
        Assert.Equal(new[] { 2, 3 }, s.Buscar(false, 22)!.Rangos);       // mascara 0x6: ocupa los rangos 2 y 3
        Assert.Equal(22, s.EnRango(false, 3)!.Guid);
        Assert.Null(s.EnRango(false, 4));

        // El 21 muere y deja cadaver (mismo guid, clase corpse_A); luego el cadaver desaparece y el 22 avanza.
        s.Procesar(L("[CB] RERANK-POS guid=21 (corpse_A) spacingIndex=0 rank=0x1 pos=1 curX=300.0 -> targetX=300.0"));
        s.Procesar(L("[CB] RERANK-POS guid=22 (ghoul_A) spacingIndex=1 rank=0x6 pos=2 curX=400.0 -> targetX=400.0"));
        s.Asentar();
        Assert.True(s.Buscar(false, 21)!.Cadaver && !s.Buscar(false, 21)!.EsHeroe);
        Assert.Equal(2, s.Heroes.Count);                                  // el bloque de monstruos no toca a los heroes
        s.Procesar(L("Battle: state change to bs_turn_start, (from bs_before_turn_start_tutorial)"));
        s.Procesar(L("[CB] RERANK-POS guid=22 (ghoul_A) spacingIndex=0 rank=0x3 pos=1 curX=300.0 -> targetX=300.0"));
        s.Asentar();
        Assert.Null(s.Buscar(false, 21));                                 // el bloque sustituye la formacion de su bando
        Assert.Equal(new[] { 1, 2 }, s.Buscar(false, 22)!.Rangos);
    }

    [Fact]
    public void ElResumenFundeLosEstadosDeEleccionTambienATravesDeLaFronteraDeUnTramo()
    {
        var s = new SeguimientoDeCombate(EsHeroe);
        s.Procesar(L("Battle: state change to bs_turn_start, (from bs_before_turn_start_tutorial)"));
        s.Procesar(L("Battle: state change to bs_turn_select_skill, (from bs_turn_start)"));
        Assert.Equal(new[] { "estado bs_turn_start", "estado bs_turn_select" }, s.CerrarTramo());   // PUNTO: turno de heroe

        // El jugador elige, cambia y vuelve (cada juego a su manera): no deja rastro en el tramo siguiente.
        s.Procesar(L("Battle: state change to bs_turn_select_targets, (from bs_turn_select_skill)"));
        s.Procesar(L("Battle: state change to bs_turn_select_skill, (from bs_turn_select_targets)"));
        s.Procesar(L("Battle: state change to bs_turn_select_targets, (from bs_turn_select_skill)"));
        s.Procesar(L("Battle: state change to bs_turn_wait_to_do_skill, (from bs_turn_select_targets)"));
        s.Procesar(L("Battle: state change to bs_turn_do_skill, (from bs_turn_wait_to_do_skill)"));
        s.Procesar(L("Chance to hit: 0.925"));
        s.Procesar(L("Roll to hit: 0.4555"));
        s.Procesar(L("PID: 1 Name: Battle Random int range A,B: 4 , 8 Value: 6 Seed: 77"));       // las tiradas no entran
        s.Procesar(L("Narration: entry type: kill_monster"));                                    // la narracion tampoco (esquema 2)
        s.Procesar(L("Actor with GUID 21 and name Chusma ósea : Chusma ósea death start"));
        s.Procesar(L("Battle: state change to bs_after_turn, (from bs_turn_presentation)"));
        s.Procesar(L("Battle: state change to bs_turn_start, (from bs_before_turn_start_tutorial)"));
        s.Procesar(L("Battle: state change to bs_turn_select_targets, (from bs_turn_start)"));    // recuerda la habilidad: entra en «targets»
        Assert.Equal(new[]
        {
            "estado bs_turn_wait_to_do_skill", "estado bs_turn_do_skill", "acierto p=0.925", "tirada r=0.4555", "muerte guid=21 start",
            "estado bs_after_turn", "estado bs_turn_start", "estado bs_turn_select",
        }, s.CerrarTramo());
        Assert.Equal((2, 1, 0), (s.Turnos, s.Habilidades, s.TurnosSinHabilidad));

        // PASAR: de la eleccion a «despues del turno» sin habilidad.
        s.Procesar(L("Battle: state change to bs_after_turn, (from bs_turn_select_targets)"));
        Assert.Equal((1, 1), (s.Habilidades, s.TurnosSinHabilidad));
        s.Procesar(L("Monsters defeated!"));
        s.Procesar(L("Battle: state change to bs_none, (from bs_prepare_next_turn)"));
        Assert.Equal((1, 1, ""), (s.Victorias, s.Finales, s.Estado));
        Assert.Equal(new[] { "estado bs_after_turn", "monstruos derrotados", "estado bs_none" }, s.CerrarTramo());
    }

    [Fact]
    public void LasGemelasDelLaboratorioDanElMismoResumenLineaALinea()
    {
        // [MEDIDO sobre los registros REALES de las gemelas A y B del laboratorio (2026-10-04): 297 tiradas y 182
        // sucesos identicos]. El resumen del esquema 2 tiene que salir igual en las dos, y la formacion tambien.
        if (!File.Exists(Rutas.LogA) || !File.Exists(Rutas.LogB)) return;
        var (a, formacionA, contadoresA) = Resumir(Rutas.LogA);
        var (b, formacionB, contadoresB) = Resumir(Rutas.LogB);
        Assert.Equal(a, b);
        Assert.Equal(formacionA, formacionB);
        Assert.Equal(contadoresA, contadoresB);
        Assert.Equal((1, 1, 1), (contadoresA.Combates, contadoresA.Victorias, contadoresA.Finales));
        Assert.True(contadoresA.Habilidades >= 3, "tres acciones de heroe al menos (mas las de los monstruos)");
        Assert.Contains("combate", a);
        Assert.Contains("monstruos derrotados", a);
        Assert.Contains(a, l => l.StartsWith("actor guid=", StringComparison.Ordinal));
        Assert.Contains(a, l => l.StartsWith("acierto p=", StringComparison.Ordinal));
        Assert.DoesNotContain(a, l => l.Contains("narracion", StringComparison.Ordinal) || l.Contains("Seed", StringComparison.Ordinal));
        Assert.All(a, l => Assert.True(l.All(c => c is >= ' ' and <= '~'), "linea no ASCII: " + l));
        Assert.DoesNotContain("estado bs_turn_select_skill", a);          // los dos de eleccion van fundidos
        for (int i = 1; i < a.Count; i++) Assert.False(a[i] == "estado bs_turn_select" && a[i - 1] == "estado bs_turn_select");
        Assert.Equal(4, formacionA.Count(f => f.Contains(":heroe:", StringComparison.Ordinal)));
    }

    private static (List<string> Lineas, List<string> Formacion, (int Combates, int Turnos, int Habilidades, int Victorias, int Finales) Contadores) Resumir(string ruta)
    {
        var ops = new Operaciones(0, Rutas.LabRaiz("P"), Rutas.Plantillas, new CanalDePrueba());
        var s = new SeguimientoDeCombate(ops.EsClaseDeHeroe);
        var lineas = new List<string>();
        var formacion = new List<string>();
        foreach (var suceso in RegistroDelJuego.AnalizarFichero(ruta))
        {
            s.Procesar(suceso);
            // Se corta el tramo en cada turno que pide orden, como haria el sondeo: la union tiene que coincidir igual.
            if (suceso.Tipo == TipoSuceso.CambioEstadoCombate && suceso["a"] == "bs_turn_select_skill") lineas.AddRange(s.CerrarTramo());
            if (suceso.Tipo == TipoSuceso.MonstruosDerrotados) formacion = s.Actores.Select(x => x.ToString()).ToList();
        }

        lineas.AddRange(s.CerrarTramo());
        return (lineas, formacion, (s.Combates, s.Turnos, s.Habilidades, s.Victorias, s.Finales));
    }
}
