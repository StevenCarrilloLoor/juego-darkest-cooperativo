using DDCoop.App.Logica;

namespace DDCoop.App.Pruebas;

/// <summary>
/// El panel de ACTIVIDAD EN VIVO: que el relato en lenguaje llano salga de las líneas EVT (con nombres de héroe, no
/// ids), que cada jugador lleve su etiqueta fija J1..J4, y que «qué hace cada uno ahora» sea legible.
/// </summary>
public class ActividadPruebas
{
    private static string Heroe(string actor) =>
        actor.Length > 1 && actor[0] is 'H' or 'h' && int.TryParse(actor.AsSpan(1), out var n) ? $"Héroe {n}" : actor;

    // [M1] Estas expectativas decian antes el id de la habilidad entre parentesis («usa una habilidad (smite)») y las
    // ordenes del lider sin sujeto («el grupo avanza a otra sala»). El encargo del paquete pide lenguaje llano SIN ningun
    // codigo interno y las ordenes contadas por quien las da («Ana (J1) lleva al grupo…»): sin los ficheros de idioma del
    // juego, la forma generica. Con nombres: las pruebas de abajo.
    [Theory]
    [InlineData("Pasar H7", "Héroe 7 pasa el turno")]
    [InlineData("Mover H2 -> 3", "Héroe 2 se mueve a la posición 3")]
    [InlineData("Habilidad H1 smite#3 -> M21@1", "Héroe 1 usa una habilidad sobre un enemigo de rango 1")]
    [InlineData("Habilidad H1 heal#2 -> H2", "Héroe 1 usa una habilidad sobre Héroe 2")]
    [InlineData("Habilidad H1 aoe#4 -> M1@1,M2@2", "Héroe 1 usa una habilidad sobre los enemigos de los rangos 1 y 2")]
    [InlineData("Campamento H2 wound_care -> H1", "Héroe 2 usa una habilidad de campamento sobre Héroe 1")]
    [InlineData("IrASala rooB", "lleva al grupo a otra sala")]
    [InlineData("AndarHasta 3", "hace avanzar al grupo por el pasillo")]
    [InlineData("CruzarPuerta", "hace cruzar la puerta al grupo")]
    [InlineData("Curio altar mano", "investiga una curiosidad a mano")]
    [InlineData("Trampa desarmar", "intenta desarmar una trampa")]
    [InlineData("Acampar", "hace acampar al grupo")]
    [InlineData("Descanso", "levanta el campamento")]
    [InlineData("FinDeMision", "da la misión por cumplida")]
    public void La_accion_del_cable_se_dice_en_llano_con_nombres_de_heroe(string descripcion, string esperado) =>
        Assert.Equal(esperado, Textos.AccionLlana(descripcion, Heroe));

    [Fact]
    public void Lo_que_no_se_reconoce_no_ensena_el_codigo()
    {
        // [M1] Antes una accion desconocida salia tal cual («Loquesea X»): ahora nunca se ensena el codigo.
        Assert.Equal("hace una acción que esta versión de la App no sabe contar", Textos.AccionLlana("Loquesea X", Heroe));
        Assert.Equal("", Textos.AccionLlana("", Heroe));
    }

    /// <summary>Los nombres que traen los ficheros de idioma del juego (los de verdad, MEDIDOS en
    /// localization\heroes.string_table.xml y miscellaneous.string_table.xml el 16-oct-2026).</summary>
    internal static NombresDelJuego NombresDePrueba(string idioma = "spanish") => NombresDelJuego.Desde(idioma,
    [
        ("english", "combat_skill_name_vestal_gods_hand", "Hand of Light"),
        ("spanish", "combat_skill_name_vestal_gods_hand", "Mano de luz"),
        ("english", "combat_skill_name_plague_doctor_incision", "Incision"),
        ("english", "combat_skill_name_crusader_bulwark_of_faith", "Bulwark of Faith"),
        ("spanish", "combat_skill_name_crusader_bulwark_of_faith", "Baluarte de fe"),
        ("english", "str_monstername_skeleton_militia_A", "Bone Soldier"),
        ("spanish", "str_monstername_skeleton_militia_A", "Soldado óseo"),
        ("english", "str_monstername_skeleton_arbalist_A", "Bone Arbalist"),
        ("english", "camping_skill_name_first_aid", "WOUND CARE"),
        ("english", "str_inventory_title_supplybandage", "Bandage"),
    ]);

    private static ContextoDeAccion Contexto(string idioma = "spanish") => new()
    {
        Heroe = a => a switch { "H1" => "Reynauld", "H7" => "Bossard", "H8" => "Norman", _ => "un héroe" },
        ClaseDeHeroe = id => id switch { 1 => "crusader", 7 => "plague_doctor", 8 => "vestal", _ => null },
        ClaseDeMonstruo = guid => guid switch { 25 => "skeleton_militia_A", 26 => "skeleton_militia_B", 28 => "skeleton_arbalist_A", 30 => "un_monstruo_raro_A", _ => null },
        Sala = s => s switch { "rooF" => (7, 0), "rooB" => (0, -7), "rooZ" => (-14, 0), "rooD" => (7, 7), _ => null },
        Nombres = NombresDePrueba(idioma),
    };

    [Theory]
    [InlineData("Habilidad H8 gods_hand#4 -> M25@1", "Norman usa Mano de luz sobre el enemigo Soldado óseo (rango 1)")]
    [InlineData("Habilidad H7 incision#3 -> M25@1", "Bossard usa Incision sobre el enemigo Soldado óseo (rango 1)")]          // sin texto en español: el inglés
    [InlineData("Habilidad H8 gods_hand#4 -> M26@2", "Norman usa Mano de luz sobre el enemigo Soldado óseo (rango 2)")]       // otra variante: la _A de su familia
    [InlineData("Habilidad H8 gods_hand#4 -> M30@3", "Norman usa Mano de luz sobre un enemigo de rango 3")]                   // un monstruo sin nombre en el juego
    [InlineData("Habilidad H8 gods_hand#4 -> M99@4", "Norman usa Mano de luz sobre un enemigo de rango 4")]                   // un numero que el demonio no conto
    [InlineData("Habilidad H8 una_que_no_hay#1 -> M25@1", "Norman usa una habilidad sobre el enemigo Soldado óseo (rango 1)")]
    [InlineData("Habilidad H1 bulwark_of_faith#4 -> H1@1", "Reynauld usa Baluarte de fe sobre sí")]
    [InlineData("Habilidad H8 gods_hand#4 -> M25@1,M28@4", "Norman usa Mano de luz sobre los enemigos Soldado óseo (rango 1) y Bone Arbalist (rango 4)")]
    [InlineData("Campamento H7 first_aid -> H1", "Bossard usa Wound care sobre Reynauld")]
    [InlineData("ObjetoMazmorra bandage -> H8", "usa Bandage sobre Norman")]
    [InlineData("IrASala rooF", "lleva al grupo a la sala de la derecha")]
    [InlineData("IrASala rooB", "lleva al grupo a la sala de arriba")]
    [InlineData("IrASala rooZ", "lleva al grupo a una sala hacia la izquierda")]
    [InlineData("IrASala rooD", "lleva al grupo a la sala de abajo a la derecha")]
    [InlineData("IrASala rooQ", "lleva al grupo a otra sala")]
    [InlineData("Acampar comida=0", "hace acampar al grupo (sin comer)")]
    [InlineData("Acampar comida=8", "hace acampar al grupo (con 8 de comida)")]
    public void Con_los_nombres_del_juego_la_accion_sale_con_nombres_del_mundo_real(string descripcion, string esperado) =>
        Assert.Equal(esperado, Textos.AccionLlana(descripcion, Contexto()));

    [Theory]
    [InlineData("Habilidad H8 gods_hand#4 -> M25@1")]
    [InlineData("Habilidad H8 x#4 -> M99@1,M98@2")]
    [InlineData("IrASala rooQ")]
    [InlineData("Campamento H7 nada -> H1")]
    [InlineData("Curio altar objeto con holy_water")]
    [InlineData("Obstaculo pala")]
    [InlineData("Botin coger")]
    [InlineData("Antorcha subir 3")]
    [InlineData("RetirarDeMision")]
    [InlineData("Objeto H1 bandage")]
    [InlineData("Retirada H1")]
    [InlineData("Mover H2 -> 3")]
    [InlineData("AlgoNuevo H3 cosa#1 -> M5@2")]
    public void Ninguna_frase_lleva_un_codigo_interno(string descripcion)
    {
        foreach (var c in new[] { Contexto(), Contexto("english"), new ContextoDeAccion() })
            Assert.False(CodigosInternos.Tiene(Textos.AccionLlana(descripcion, c), out var cual), $"«{Textos.AccionLlana(descripcion, c)}» lleva «{cual}»");
    }

    [Fact]
    public void En_ingles_si_el_juego_esta_en_ingles()
    {
        Assert.Equal("Norman usa Hand of Light sobre el enemigo Bone Soldier (rango 1)", Textos.AccionLlana("Habilidad H8 gods_hand#4 -> M25@1", Contexto("english")));
        Assert.Equal("Norman usa Hand of Light sobre el enemigo Bone Soldier (rango 1)", Textos.AccionLlana("Habilidad H8 gods_hand#4 -> M25@1", Contexto("koreana")));
    }

    [Theory]
    [InlineData(7, 0, "la derecha")]
    [InlineData(-7, 0, "la izquierda")]
    [InlineData(0, -7, "arriba")]
    [InlineData(0, 7, "abajo")]
    [InlineData(7, -7, "arriba a la derecha")]
    [InlineData(14, 1, "la derecha")]                       // casi recto: manda el eje mayor
    [InlineData(0.4, -0.2, null)]                           // el mismo sitio
    public void Hacia_donde_queda_una_sala(double dx, double dy, string? esperado) => Assert.Equal(esperado, Textos.Direccion(dx, dy));

    [Theory]
    [InlineData("IrASala rooB", true)]
    [InlineData("Acampar", true)]
    [InlineData("FinDeMision", true)]
    [InlineData("Pasar H7", false)]
    [InlineData("Habilidad H1 smite#3 -> M21@1", false)]
    public void Distingue_las_ordenes_de_grupo_del_lider_de_las_de_un_heroe(string descripcion, bool grupo) =>
        Assert.Equal(grupo, Textos.EsAccionDeGrupo(descripcion));

    [Fact]
    public void El_relato_cuenta_quien_entra_la_mision_el_lider_y_las_acciones_con_nombres()
    {
        var e = new EstadoDeLaSala();
        var v = e.Vista;
        foreach (var l in Grabado.AnaAnfitrion) v = e.Aplicar(LineaEvt.Leer(l)!);
        var textos = v.Actividad.Select(a => a.Texto).ToList();
        Assert.Contains("Beto (J2) se ha unido a la partida.", textos);
        Assert.Contains("Empieza la misión 1.", textos);
        Assert.Contains("Ana (J1) lleva ahora el testigo de líder.", textos);

        foreach (var l in Grabado.AnaSigue) v = e.Aplicar(LineaEvt.Leer(l)!);
        var ultima = v.Actividad[^1];
        // [M1] Antes «Ana (J1) (líder): el grupo avanza a otra sala»: ahora la orden la cuenta quien la da.
        Assert.Equal("Ana (J1) lleva al grupo a otra sala", ultima.Texto);
        Assert.Equal("J1", ultima.Jugador);
        Assert.Equal(ClaseDeActividad.Mazmorra, ultima.Clase);
    }

    [Fact]
    public void Una_accion_de_heroe_lleva_el_color_de_su_dueno_y_el_nombre_del_heroe()
    {
        var e = new EstadoDeLaSala();
        e.Aplicar(LineaEvt.Leer("EVT HEROES lista=\"7:highwayman:Dismas;1:crusader:Reynauld\"")!);
        var v = e.Aplicar(LineaEvt.Leer("EVT COMMIT seq=9 turno=3 origen=J2 accion=\"Habilidad H7 duelist_advance#2 -> M3@1\" esquema=1")!);
        var a = v.Actividad[^1];
        Assert.Equal("J2", a.Jugador);
        Assert.Equal(ClaseDeActividad.Accion, a.Clase);
        // [M1] Antes «J2: Dismas (H7) usa una habilidad (duelist_advance) sobre un enemigo».
        Assert.Equal("J2: Dismas usa una habilidad sobre un enemigo de rango 1", a.Texto);
    }

    /// <summary>[M1] Lo que dijo de verdad el demonio en e2e_h5b (16-oct-2026, 16:59) con las lineas nuevas ENEMIGOS, GRUPO y
    /// SALAS: el indicador, la actividad y la ultima accion, en llano y con los nombres del juego.</summary>
    [Fact]
    public void El_indicador_y_la_actividad_dicen_la_accion_con_los_nombres_del_juego()
    {
        var e = new EstadoDeLaSala(nombres: NombresDePrueba());
        foreach (var l in Grabado.AnaAnfitrion) e.Aplicar(LineaEvt.Leer(l)!);
        e.Aplicar(LineaEvt.Leer("EVT HEROES lista=\"1:crusader:Reynauld;2:highwayman:Dismas;7:plague_doctor:Bossard;8:vestal:Norman\"")!);
        e.Aplicar(LineaEvt.Leer("EVT SALAS aqui=rooC salas=\"rooB:0,-7;rooC:0,0;rooF:7,0\"")!);
        var v = e.Aplicar(LineaEvt.Leer("EVT COMMIT seq=1 turno=1 origen=J1 accion=\"IrASala rooF\" esquema=1 anonimo=12345 battle=98209 rules=163898678")!);
        Assert.Equal("Ana (J1) lleva al grupo a la sala de la derecha", v.Indicador);
        Assert.Equal("Ana (J1) lleva al grupo a la sala de la derecha", v.Actividad[^1].Texto);
        Assert.Equal(ClaseDeActividad.Mazmorra, v.Actividad[^1].Clase);

        e.Aplicar(LineaEvt.Leer("EVT ACCION_APLICADA seq=1")!);
        e.Aplicar(LineaEvt.Leer("EVT ENEMIGOS lista=\"25:skeleton_militia_A:1;28:skeleton_arbalist_A:4\"")!);
        e.Aplicar(LineaEvt.Leer("EVT GRUPO heroes=7,8,1,2")!);
        v = e.Aplicar(LineaEvt.Leer("EVT TURNO turno=3 actor=H8 dueno=J2 seq=2 mio=no")!);
        Assert.Equal("Turno de Beto (J2): Norman", v.Indicador);
        v = e.Aplicar(LineaEvt.Leer("EVT COMMIT seq=3 turno=3 origen=J2 accion=\"Habilidad H8 gods_hand#4 -> M25@1\" esquema=1 anonimo=12345 battle=592074119 rules=1682100171")!);
        Assert.Equal("Beto (J2): Norman usa Mano de luz sobre el enemigo Soldado óseo (rango 1)", v.Indicador);
        Assert.Equal(v.Indicador, v.Actividad[^1].Texto);
        Assert.Equal(v.Indicador, v.UltimoCommit);
        foreach (var texto in new[] { v.Indicador, v.UltimoCommit }.Concat(v.Actividad.Select(a => a.Texto)))
            Assert.False(CodigosInternos.Tiene(texto, out var cual), $"«{texto}» lleva «{cual}»");
    }

    [Fact]
    public void El_rango_de_cada_heroe_se_refresca_cuando_el_juego_lo_cambia()
    {
        // [m1] MEDIDO en e2e_h5b (16-oct-2026): la partida decia 1,2,7,8 y en el combate (emboscada) el orden era 7,8,1,2.
        var e = new EstadoDeLaSala();
        e.Aplicar(LineaEvt.Leer("EVT HEROES lista=\"1:crusader:Reynauld;2:highwayman:Dismas;7:plague_doctor:Bossard;8:vestal:Norman\"")!);
        var v = e.Aplicar(LineaEvt.Leer("EVT GRUPO heroes=1,2,7,8")!);
        Assert.Equal(1, v.Heroes.Single(h => h.Nombre == "Reynauld").Rango);
        v = e.Aplicar(LineaEvt.Leer("EVT GRUPO heroes=7,8,1,2")!);
        Assert.Equal([("Bossard", 1), ("Norman", 2), ("Reynauld", 3), ("Dismas", 4)], v.Heroes.Select(h => (h.Nombre, h.Rango)));
    }

    [Fact]
    public void Etiqueta_fija_del_jugador_y_que_hace_cada_uno_ahora()
    {
        var e = new EstadoDeLaSala();
        var v = e.Vista;
        foreach (var l in Grabado.AnaAnfitrion) v = e.Aplicar(LineaEvt.Leer(l)!);
        Assert.Equal("Beto (J2)", v.EtiquetaDe("J2"));
        Assert.Equal("Ana (J1)", v.EtiquetaDe("J1"));
        Assert.Equal("nadie", v.EtiquetaDe(""));
        Assert.Equal("J9", v.EtiquetaDe("J9"));

        var ana = v.Jugador("J1")!;
        var beto = v.Jugador("J2")!;
        Assert.Equal("decidiendo como líder: en reposo: adónde ir", v.QueHace(ana));
        Assert.Equal("en la mazmorra", v.QueHace(beto));
    }
}
