using DDCoop.Nucleo.Dobles;

namespace DDCoop.Nucleo.Pruebas;

/// <summary>
/// [H4a] La MAZMORRA SIMULADA fuera de combate: navegacion determinista (misma partida + mismos generadores + mismas
/// ordenes = mismas lineas y misma huella), guardar / cargar con el estado de navegacion, y ordenes que no valen. El
/// combate ya lo cubren las pruebas de E3a.
/// </summary>
public class MazmorraSimuladaNavegacionPruebas
{
    private static ClaseDePunto Paso(MazmorraSimulada m, AccionIncursion orden, ref uint rules, List<string> tramo)
    {
        Assert.Null(m.Aplicar(orden, ref rules, tramo));
        return m.Avanzar(ref rules, tramo, out _);
    }

    /// <summary>Lleva las dos mazmorras por el mismo camino hasta justo antes del primer combate, comparando en cada
    /// punto la huella de estado, el estado leido y el tramo.</summary>
    private static void NavegarEnParalelo(MazmorraSimulada a, MazmorraSimulada b)
    {
        AccionIncursion[] ordenes =
        [
            AccionIncursion.DeIrASala("rooSALA1"),
            AccionIncursion.DeCuriosidad("altar", "mano"),
            AccionIncursion.DeBotin("coger"),
            AccionIncursion.DeTrampa("desarmar"),
            AccionIncursion.DeHambre("comer"),
        ];
        var (ra, rb) = (7u, 7u);
        foreach (var orden in ordenes)
        {
            var (ta, tb) = (new List<string>(), new List<string>());
            var ca = Paso(a, orden, ref ra, ta);
            var cb = Paso(b, orden, ref rb, tb);
            Assert.Equal(ca, cb);
            Assert.Equal(a.Huella(), b.Huella());
            Assert.Equal(a.Describir(), b.Describir());
            Assert.Equal(ta, tb);           // el mismo tramo, linea a linea
            Assert.Equal(ra, rb);           // el mismo generador rules
        }
    }

    [Fact]
    public void Dos_mazmorras_con_las_mismas_ordenes_quedan_identicas_en_cada_punto()
    {
        var a = MazmorraSimulada.Nueva([1, 2, 7, 8]);
        var b = MazmorraSimulada.Nueva([1, 2, 7, 8]);
        NavegarEnParalelo(a, b);

        // Al final del pasillo (tras el hambre) la clase es TurnoDeHeroe: hay un combate en rooSALA1.
        var tramo = new List<string>();
        var rules = 7u;
        var clase = a.Avanzar(ref rules, tramo, out var actor);
        Assert.True(clase == ClaseDePunto.TurnoDeHeroe || a.EnCombate, "Al entrar en rooSALA1 hay un combate.");
    }

    [Fact]
    public void Guardar_y_cargar_conservan_el_estado_de_navegacion()
    {
        var m = MazmorraSimulada.Nueva([1, 2, 7, 8]);
        var rules = 7u;
        var tramo = new List<string>();
        Paso(m, AccionIncursion.DeIrASala("rooSALA1"), ref rules, tramo); // queda ante la curiosidad, en corA, baldosa 1

        Assert.Equal(ClaseDePunto.CuriosidadPendiente, m.ClaseDePuntoActual);
        Assert.Equal("corA", m.Zona);

        var copia = MazmorraSimulada.Cargar(m.Guardar());
        Assert.Equal(m.Huella(), copia.Huella());
        Assert.Equal(m.Describir(), copia.Describir());
        Assert.Equal(m.ClaseDePuntoActual, copia.ClaseDePuntoActual);
        Assert.Equal((m.Sala, m.Destino, m.Baldosa, m.Evento), (copia.Sala, copia.Destino, copia.Baldosa, copia.Evento));

        // La copia sigue la navegacion EXACTAMENTE igual que el original.
        var (t1, t2) = (new List<string>(), new List<string>());
        var (r1, r2) = (99u, 99u);
        Assert.Equal(Paso(m, AccionIncursion.DeCuriosidad("altar", "mano"), ref r1, t1),
                     Paso(copia, AccionIncursion.DeCuriosidad("altar", "mano"), ref r2, t2));
        Assert.Equal(m.Huella(), copia.Huella());
        Assert.Equal(t1, t2);
    }

    [Fact]
    public void Una_orden_que_no_toca_devuelve_el_porque_y_no_cambia_nada()
    {
        var m = MazmorraSimulada.Nueva([1, 2, 7, 8]);
        var rules = 7u;
        var tramo = new List<string>();

        // En la sala de entrada no hay ninguna curiosidad delante.
        Assert.Equal("no hay ninguna curiosidad delante", m.Aplicar(AccionIncursion.DeCuriosidad("altar", "mano"), ref rules, tramo));
        // No hay pasillo de la entrada a una sala inexistente.
        Assert.Contains("no hay pasillo", m.Aplicar(AccionIncursion.DeIrASala("rooNOEXISTE"), ref rules, tramo)!);
        // No se puede acampar sin comida.
        m.Comida = 0;
        Assert.Equal("no hay lena/comida para acampar", m.Aplicar(AccionIncursion.DeAcampar(), ref rules, tramo));
        Assert.Empty(tramo); // nada de lo anterior toco el tramo
        Assert.Equal(MazmorraSimulada.SalaInicial, m.Sala);
    }

    [Fact]
    public void La_acampada_pasa_por_cada_heroe_y_el_descanso_la_cierra()
    {
        var m = MazmorraSimulada.Nueva([1, 2, 7, 8]);
        var rules = 7u;
        var tramo = new List<string>();

        Assert.Equal(ClaseDePunto.TurnoDeCampamento, Paso(m, AccionIncursion.DeAcampar(), ref rules, tramo));
        var heroes = new List<int>();
        for (var i = 0; i < 4; i++)
        {
            Assert.True(m.ClaseDePuntoActual == ClaseDePunto.TurnoDeCampamento);
            var h = m.ActorActual;
            heroes.Add(h);
            Paso(m, AccionIncursion.DeHabilidadDeCampamento(new UidHeroe(h), "vendar", RefActor.DeHeroe(new UidHeroe(h))), ref rules, tramo);
        }

        Assert.Equal(new[] { 1, 2, 7, 8 }, heroes); // por rango
        Assert.Equal(ClaseDePunto.DescansoDeCampamento, m.ClaseDePuntoActual);
        Assert.Equal(ClaseDePunto.Reposo, Paso(m, AccionIncursion.DeDescanso(), ref rules, tramo));
        Assert.False(m.EnCampamento);
        Assert.Equal(1, m.Acampadas);
    }
}
