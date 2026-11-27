using DDCoop.Juego;

namespace DDCoop.Demonio.Pruebas;

/// <summary>
/// [H4c] Las ordenes de mazmorra que faltaban (acampada, objeto fuera de combate, trampas vistas, volver atras), SIN
/// abrir el juego: (1) lo que el lector de la partida saca de la incursion (grupo, inventario, acampada, hambre,
/// habilidades de acampada) de partidas REALES del laboratorio copiadas en tests\datos\perfiles (`ruinas-media-entrada` =
/// la mision MEDIANA de Ruinas recien embarcada, 2026-10-16; `ruinas-media-trampa-vista` = la entrada de coPQ tras acampar
/// y una emboscada, con la trampa de pinchos VISTA); lo esperado es lo que da el lector de Python del laboratorio
/// (`estado_partida.resumen`, volcado el 2026-10-16); (2) la traduccion de las ordenes nuevas para el juego y de vuelta;
/// (3) la consola del demonio.
/// </summary>
public class MazmorraH4cPruebas
{
    private static string Perfil(string nombre) =>
        Path.Combine(DatosDePruebas.Carpeta(typeof(MazmorraH4cPruebas).Assembly), "perfiles", nombre);

    [Fact]
    public void La_mision_mediana_trae_grupo_inventario_con_lena_habilidades_de_acampada_y_el_hambre_aplazada()
    {
        var m = PartidaEnDisco.Mapa(Perfil("ruinas-media-entrada"));
        Assert.NotNull(m);
        Assert.Equal("rooK", m.Entrada);
        Assert.Equal("rooK", m.Zona);
        var i = m.Incursion;
        Assert.Equal([1, 2, 7, 8], i.Grupo);
        Assert.Equal(["firewood", "holy_water", "antivenom", "provision", "provision", "torch", "shovel", "bandage"], i.Inventario.Select(o => o.Id));
        Assert.Equal(1, i.Cuantos("firewood"));
        Assert.Equal(16, i.Cuantos("provision"));                // dos montones: 12 + 4
        Assert.Equal(8, i.Cuantos("torch"));
        Assert.Equal(0, i.Cuantos("skeleton_key"));
        Assert.Equal((0, 0), (i.FaseDeAcampada, i.PuntosDeAcampada));
        Assert.Equal(2, i.BufferDeHambre);
        Assert.Equal(["encourage", "stand_tall", "zealous_speech"], i.HabilidadesDeAcampada[1]);
        Assert.Equal(["first_aid", "clean_guns", "bandits_sense"], i.HabilidadesDeAcampada[2]);
        Assert.Equal(["first_aid", "experimental_vapours", "preventative_medicine"], i.HabilidadesDeAcampada[7]);
        Assert.Equal(["encourage", "chant", "pray"], i.HabilidadesDeAcampada[8]);

        // coKP (rooP-rooK): saco en la fija 4 y hambre en la 1; entrando por rooK, marcha 1 y 4.
        var marcha = m.CasillasEnMarcha("coKP", "rooK");
        Assert.Equal(MapaDeMazmorra.HashDeNombre("sack"), marcha[1].Casilla.Curio);
        Assert.True(marcha[4].Casilla.Hambre);
        // coPQ (rooQ-rooP): pinchos en la fija 3, OCULTOS al embarcar (knowledge 1): no son una trampa vista.
        var pinchos = m.Pasillos["coPQ"].Casillas[3];
        Assert.True(pinchos.TrampaPendiente);
        Assert.False(pinchos.TrampaVista);
    }

    [Fact]
    public void Tras_acampar_y_la_emboscada_la_partida_dice_otro_orden_sin_lena_y_la_trampa_vista()
    {
        var m = PartidaEnDisco.Mapa(Perfil("ruinas-media-trampa-vista"))!;
        Assert.Equal("coPQ", m.Zona);
        var i = m.Incursion;
        Assert.Equal([1, 8, 2, 7], i.Grupo);                         // la sorpresa de la emboscada los desordeno
        Assert.Equal(0, i.Cuantos("firewood"));
        Assert.Equal(11, i.Cuantos("provision"));
        Assert.Equal((0, 1), (i.FaseDeAcampada, i.PuntosDeAcampada));  // acampada cerrada; sobro 1 punto
        Assert.Equal(2, i.BufferDeHambre);                            // comer en la acampada lo vuelve a poner en 2
        var pinchos = m.Pasillos["coPQ"].Casillas[3];
        Assert.True(pinchos.TrampaVista);
        Assert.Equal(MapaDeMazmorra.HashDeNombre("spikes"), pinchos.Trampa);
        // Entrando por rooP (extremo A) el pasillo se numera al reves: los pinchos caen en la baldosa de marcha 2.
        Assert.Equal(2, m.CasillasEnMarcha("coPQ", "rooP").Single(b => b.Casilla.TrampaVista).Marcha);
    }

    public static TheoryData<AccionIncursion, string> Ordenes => new()
    {
        { AccionIncursion.DeAcampar(8), "acampar 8" },
        { AccionIncursion.DeAcampar(0), "acampar -1" },
        { AccionIncursion.DeHabilidadDeCampamento(new UidHeroe(1), "encourage", RefActor.DeHeroe(new UidHeroe(8))), "campamento encourage H1 ->H8" },
        { AccionIncursion.DeHabilidadDeCampamento(new UidHeroe(2), "clean_guns"), "campamento clean_guns H2" },
        { AccionIncursion.DeObjetoDeMazmorra("provision", new UidHeroe(2)), "objeto provision H2" },
        { AccionIncursion.DeTrampa("desarmar"), "trampa desarmar" },
    };

    [Theory]
    [MemberData(nameof(Ordenes))]
    public void Las_ordenes_nuevas_se_traducen_para_el_juego(AccionIncursion accion, string esperada)
    {
        var orden = JuegoReal.AOrden(accion);
        Assert.NotNull(orden);
        Assert.Equal(esperada, orden.ToString());
    }

    [Fact]
    public void La_racion_de_acampar_viaja_en_la_cantidad_y_vuelve_igual()
    {
        Assert.Equal("Acampar", AccionIncursion.DeAcampar().Describir());
        Assert.Equal("Acampar comida=8", AccionIncursion.DeAcampar(8).Describir());
        Assert.Equal("Acampar comida=0", AccionIncursion.DeAcampar(0).Describir());
        Assert.Equal(4, AccionIncursion.RacionDeAcampada(AccionIncursion.DeAcampar().Cantidad));
        Assert.Equal(0, AccionIncursion.RacionDeAcampada(AccionIncursion.DeAcampar(0).Cantidad));
        foreach (var a in new[] { AccionIncursion.DeAcampar(), AccionIncursion.DeAcampar(0), AccionIncursion.DeAcampar(2), AccionIncursion.DeAcampar(8) })
            Assert.Equal(a.Describir(), JuegoReal.AAccion(JuegoReal.AOrden(a)!)!.Describir());
    }

    [Fact]
    public void La_consola_lee_acampar_con_racion_y_la_habilidad_de_campamento_con_o_sin_objetivo()
    {
        Assert.Equal("Acampar", Programa.LeerAccion(["acampar"]).Describir());
        Assert.Equal("Acampar comida=2", Programa.LeerAccion(["acampar", "2"]).Describir());
        Assert.Equal("Acampar comida=0", Programa.LeerAccion(["acampar", "0"]).Describir());
        var conObjetivo = Programa.LeerAccion(["campamento", "H1", "encourage", "H8"]);
        Assert.Equal((TipoAccion.Campamento, 1, "encourage", 8), (conObjetivo.Tipo, conObjetivo.Actor!.Value.Valor, conObjetivo.IdContenido, conObjetivo.Objetivos[0].Valor));
        var pasa = Programa.LeerAccion(["campamento", "7", "pasar"]);
        Assert.Equal(("pasar", 0), (pasa.IdContenido, pasa.Objetivos.Count));
        var objeto = Programa.LeerAccion(["objeto", "provision", "H2"]);
        Assert.Equal((TipoAccion.Objeto, "provision", 2), (objeto.Tipo, objeto.IdContenido, objeto.Objetivos[0].Valor));
        Assert.Null(objeto.Actor);
    }
}
