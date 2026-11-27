using System.Text;
using System.Text.Json;
using DDCoop.App.Logica;
using DDCoop.Juego;

namespace DDCoop.App.Pruebas;

/// <summary>
/// [Paquete, M1] Los NOMBRES DEL JUEGO salen de sus ficheros de idioma (<c>*.string_table.xml</c>, todos los idiomas en
/// cada fichero, MEDIDO en la instalacion del dueno el 16-oct-2026): en el idioma del juego, si falta en ingles, y lo que
/// no esta, null (la frase dice entonces la forma generica). Sin el juego: tablas de pega con la forma de las de verdad.
/// </summary>
public class NombresDelJuegoPruebas
{
    /// <summary>Una tabla con la forma de las del juego: varios idiomas, entradas que interesan y que no, seguidas.</summary>
    private const string Tabla = """
        <?xml version="1.0" encoding="UTF-8"?>
        <root>
          <language id="english">
            <entry id="hero_class_name_vestal"><![CDATA[Vestal]]></entry>
            <entry id="combat_skill_name_vestal_judgement"><![CDATA[Judgement]]></entry>
            <entry id="combat_skill_name_vestal_gods_hand"><![CDATA[Hand of Light]]></entry>
            <entry id="upgrade_tree_name_vestal.gods_hand"><![CDATA[Hand of Light]]></entry>
            <entry id="combat_skill_name_vestal_dazzling_light"><![CDATA[Dazzling Light]]></entry>
            <entry id="camping_skill_name_first_aid"><![CDATA[WOUND CARE]]></entry>
            <entry id="str_monstername_skeleton_militia_A"><![CDATA[Bone Soldier]]></entry>
          </language>
          <language id="french">
            <entry id="combat_skill_name_vestal_judgement"><![CDATA[Jugement]]></entry>
            <entry id="combat_skill_name_vestal_gods_hand"><![CDATA[Main lumineuse]]></entry>
          </language>
          <language id="spanish">
            <entry id="combat_skill_name_vestal_judgement"><![CDATA[Juicio]]></entry>
            <entry id="combat_skill_name_vestal_gods_hand"><![CDATA[Mano de luz]]></entry>
            <entry id="combat_skill_name_vestal_dazzling_light"><![CDATA[Luz deslumbrante]]></entry>
            <entry id="str_monstername_skeleton_militia_A"><![CDATA[Soldado óseo]]></entry>
            <entry id="camping_skill_name_first_aid"><![CDATA[CUIDAR HERIDAS]]></entry>
          </language>
        </root>
        """;

    private static NombresDelJuego DeTabla(string idioma, string tabla = Tabla)
    {
        var a = new Dictionary<string, string>(StringComparer.Ordinal);
        var b = new Dictionary<string, string>(StringComparer.Ordinal);
        NombresDelJuego.LeerTabla(new MemoryStream(Encoding.UTF8.GetBytes(tabla)), idioma, a, b);
        return NombresDelJuego.Desde(idioma, a.Select(x => (idioma, x.Key, x.Value)).Concat(b.Select(x => ("english", x.Key, x.Value))));
    }

    [Fact]
    public void Lee_cada_entrada_seguida_en_el_idioma_del_juego_y_si_falta_en_ingles()
    {
        // Tres entradas seguidas de las que interesan: no se salta ninguna (la trampa de XmlReader tras leer un elemento).
        var n = DeTabla("spanish");
        Assert.Equal("Juicio", n.Habilidad("vestal", "judgement"));
        Assert.Equal("Mano de luz", n.Habilidad("vestal", "gods_hand"));
        Assert.Equal("Luz deslumbrante", n.Habilidad("vestal", "dazzling_light"));
        Assert.Equal("Soldado óseo", n.Monstruo("skeleton_militia_A"));
        Assert.Equal("Cuidar heridas", n.HabilidadDeCampamento("first_aid"));           // el juego las guarda en mayusculas
        Assert.Equal("Vestal", n.ClaseDeHeroe("vestal"));                               // sin texto en espanol: el ingles
        Assert.Null(n.Habilidad("vestal", "no_existe"));
        Assert.Null(n.Habilidad(null, "gods_hand"));
        Assert.Null(n.Monstruo("dragon_A"));

        var fr = DeTabla("french");
        Assert.Equal("Main lumineuse", fr.Habilidad("vestal", "gods_hand"));
        Assert.Equal("Dazzling Light", fr.Habilidad("vestal", "dazzling_light"));          // falta en frances: el ingles

        var en = DeTabla("english");
        Assert.Equal("Hand of Light", en.Habilidad("vestal", "gods_hand"));
        Assert.Equal("Wound care", en.HabilidadDeCampamento("first_aid"));
    }

    [Fact]
    public void Solo_guarda_las_claves_que_hacen_falta()
    {
        var a = new Dictionary<string, string>(StringComparer.Ordinal);
        var b = new Dictionary<string, string>(StringComparer.Ordinal);
        NombresDelJuego.LeerTabla(new MemoryStream(Encoding.UTF8.GetBytes(Tabla)), "spanish", a, b);
        Assert.DoesNotContain(b.Keys, k => k.StartsWith("upgrade_tree_name_", StringComparison.Ordinal));
        Assert.Equal(6, b.Count);
        Assert.Equal(5, a.Count);
    }

    [Fact]
    public void Una_variante_sin_nombre_propio_toma_el_de_la_A_de_su_familia()
    {
        var n = DeTabla("spanish");
        Assert.Equal("Soldado óseo", n.Monstruo("skeleton_militia_B"));
        Assert.Equal("Soldado óseo", n.Monstruo("skeleton_militia"));
    }

    [Fact]
    public void Busca_en_localization_y_en_cada_dlc_el_juego_base_primero_y_el_circo_el_ultimo()
    {
        var juego = Temporal.Nueva("nombres-ficheros");
        void Tabla(string carpeta, string fichero, string texto)
        {
            Directory.CreateDirectory(carpeta);
            File.WriteAllText(Path.Combine(carpeta, fichero),
                $"<root><language id=\"english\"><entry id=\"combat_skill_name_x_y\"><![CDATA[{texto}]]></entry><entry id=\"str_monstername_{texto}_A\"><![CDATA[{texto}]]></entry></language></root>");
        }

        Tabla(Path.Combine(juego, "localization"), "heroes.string_table.xml", "base");
        Tabla(Path.Combine(juego, "dlc", "1117860_arena_mp", "localization"), "arena.string_table.xml", "circo");
        Tabla(Path.Combine(juego, "dlc", "580100_crimson_court", "localization"), "CC.string_table.xml", "corte");
        File.WriteAllText(Path.Combine(juego, "localization", "english.loc2"), "binario: no se lee");
        var f = NombresDelJuego.FicherosDeIdioma(juego);
        Assert.Equal(["heroes.string_table.xml", "CC.string_table.xml", "arena.string_table.xml"], f.Select(Path.GetFileName));
        var n = NombresDelJuego.Leer(juego, "spanish");
        Assert.Equal(3, n.Ficheros);
        Assert.Equal("base", n.Habilidad("x", "y"));                                    // gana el juego base
        Assert.Equal("corte", n.Monstruo("corte_A"));
        Assert.Equal("circo", n.Monstruo("circo_A"));
    }

    [Fact]
    public void Sin_ficheros_de_idioma_no_falla_y_no_hay_nombres()
    {
        var n = NombresDelJuego.Leer(Temporal.Nueva("nombres-vacio"), "spanish");
        Assert.Equal(0, n.Ficheros);
        Assert.Null(n.Habilidad("vestal", "gods_hand"));
        var roto = Temporal.Nueva("nombres-roto");
        Directory.CreateDirectory(Path.Combine(roto, "localization"));
        File.WriteAllText(Path.Combine(roto, "localization", "roto.string_table.xml"), "<root><language id=\"english\"><entry");
        Assert.Null(NombresDelJuego.Leer(roto, null).Habilidad("vestal", "gods_hand"));
    }

    [Fact]
    public void En_segundo_plano_esta_en_cuanto_acaba_y_mientras_tanto_es_generico()
    {
        var juego = Temporal.Nueva("nombres-fondo");
        Directory.CreateDirectory(Path.Combine(juego, "localization"));
        File.WriteAllText(Path.Combine(juego, "localization", "heroes.string_table.xml"), Tabla, new UTF8Encoding(false));
        var n = NombresDelJuego.EnSegundoPlano(juego, "spanish");
        Assert.True(n.Esperar(TimeSpan.FromSeconds(20)));
        Assert.True(n.Listos);
        Assert.Equal("Mano de luz", n.Habilidad("vestal", "gods_hand"));
        Assert.Equal(1, n.Ficheros);
    }

    [Fact]
    public void El_idioma_sale_del_perfil_cooperativo()
    {
        var u = Temporal.Nueva("nombres-idioma");
        Assert.Null(NombresDelJuego.IdiomaDelPerfil(u));
        Directory.CreateDirectory(Path.Combine(u, "Documents", "Darkest"));
        File.WriteAllText(Path.Combine(u, "Documents", "Darkest", "persist.options.json"), "{\"version\":1,\"data\":{\"values\":{\"language\":\"spanish\",\"fullscreen\":[0]}}}");
        Assert.Equal("spanish", NombresDelJuego.IdiomaDelPerfil(u));
        File.WriteAllText(Path.Combine(u, "Documents", "Darkest", "persist.options.json"), "esto no es json");
        Assert.Null(NombresDelJuego.IdiomaDelPerfil(u));
    }

    /// <summary>MEDIDO contra los ficheros de idioma de VERDAD del juego del dueno (solo se leen). Si este PC no tiene el
    /// juego, la prueba no tiene que comprobar nada y lo dice en su salida.</summary>
    [Fact]
    public void Con_los_ficheros_de_idioma_del_juego_real()
    {
        var juego = LocalizadorDeSteam.Detectar().Carpeta;
        if (juego is null || !Directory.Exists(Path.Combine(juego, "localization"))) return;   // otro PC sin el juego
        var n = NombresDelJuego.Leer(juego, "spanish");
        Assert.True(n.Ficheros >= 10, $"ficheros de idioma leidos: {n.Ficheros}");
        Assert.Equal("Mano de luz", n.Habilidad("vestal", "gods_hand"));
        Assert.Equal("Soldado óseo", n.Monstruo("skeleton_militia_A"));
        Assert.NotNull(n.Monstruo("skeleton_defender_A"));
        Assert.NotNull(n.Habilidad("plague_doctor", "incision"));
        Assert.NotNull(n.Habilidad("highwayman", "pistol_shot"));
        Assert.NotNull(n.Habilidad("crusader", "smite"));
        Assert.NotNull(n.Habilidad("shieldbreaker", "pierce"));                         // un DLC
        Assert.Equal("Hand of Light", NombresDelJuego.Leer(juego, "english").Habilidad("vestal", "gods_hand"));
    }
}

/// <summary>[M1] La comprobacion de que un texto para una persona no lleva codigos internos.</summary>
public class CodigosInternosPruebas
{
    [Theory]
    [InlineData("Aplicando: Habilidad H8 gods_hand#4 -> M25@1", true)]
    [InlineData("Aplicando: IrASala rooF", true)]
    [InlineData("Beto (J2): Norman (H8) usa una habilidad (gods_hand) sobre un enemigo", true)]
    [InlineData("Ana (J1) (líder): Obstaculo pala", true)]
    [InlineData("el enemigo skeleton_militia_A", true)]
    [InlineData("Turno de Beto (J2): Norman (H8)", true)]                 // el id del heroe, solo (lo que decia el indicador de H5b)
    [InlineData("Norman usa Mano de luz sobre M25", true)]
    [InlineData("Beto (J2): Norman usa Mano de luz sobre el enemigo Soldado óseo (rango 1)", false)]
    [InlineData("Ana (J1) lleva al grupo a la sala de la derecha", false)]
    [InlineData("TE TOCA: Reynauld", false)]
    [InlineData("Turno de Beto (J2): Norman", false)]
    [InlineData("Reparando las partidas para que vuelvan a coincidir (reparación 1).", false)]
    [InlineData("Tu juego está abierto, con el mod dentro (5 s).", false)]
    [InlineData("Beto (J2) ha salido de la partida.", false)]
    [InlineData("Arrancando el demonio…", true)]                         // [D9] la pieza interna por su nombre (lo que decia el indicador al arrancar)
    [InlineData("El demonio ha terminado.", true)]
    [InlineData("Demonio en marcha (pid 77).", true)]
    [InlineData("Algún demonio no terminó en 30 s.", true)]
    [InlineData("Preparando la partida…", false)]
    // [D9] Nombres DEL JUEGO en espanol con «del demonio» (instalacion del dueno, 20-oct-2026): la Actividad los dice tal cual.
    [InlineData("Beto (J2): Paul usa Atracción del demonio sobre el enemigo Soldado óseo (rango 1)", false)]
    [InlineData("Ana (J1) usa Caldero del demonio", false)]
    public void Distingue_lo_llano_de_lo_que_lleva_codigos(string texto, bool codigo) =>
        Assert.Equal(codigo, CodigosInternos.Tiene(texto, out _));

    /// <summary>[D9] Mientras la App pone en marcha su partida, con cualquier estado del juego (o sin juego), ni el indicador
    /// (superposicion y Expedicion) ni la linea de la pestaña Sala nombran piezas internas. Antes: «Arrancando el demonio…».</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Al_arrancar_la_partida_ni_el_indicador_ni_la_Sala_nombran_piezas_internas(bool anfitrion)
    {
        var v = new EstadoDeLaSala().Arrancado("pid 77", juegoEntraAlAbrir: anfitrion);           // el camino de verdad
        Assert.Equal(FaseDeSala.Arrancando, v.Fase);
        Assert.Equal("Preparando la partida…", v.Indicador);
        Assert.Equal("Preparando la partida…", Textos.FaseDeLaSala(v));
        foreach (var juego in Enum.GetValues<EstadoDelJuego>())
        {
            var conJuego = v with { JuegoReal = juego };
            var (texto, _, _) = EstadoDeLaSala.Indicador(conJuego);
            Assert.False(CodigosInternos.Tiene(texto, out var cual), $"{juego}: «{texto}» lleva «{cual}»");
        }

        foreach (var fase in new[] { FaseDeSala.SinDemonio, FaseDeSala.Arrancando, FaseDeSala.Buscando, FaseDeSala.Rechazado, FaseDeSala.Terminado })
        {
            var texto = Textos.FaseDeLaSala(v with { Fase = fase });
            Assert.False(CodigosInternos.Tiene(texto, out var cual), $"{fase}: «{texto}» lleva «{cual}»");
        }
    }

    [Fact]
    public void El_motivo_de_irse_se_dice_en_llano() => Assert.Equal("ha salido de la partida", Textos.Caida("Adios"));
}

/// <summary>[Paquete] Las opciones que necesitan hoy las plantillas (espanol, 1280x720, ventana, camara fija) en el perfil
/// cooperativo, puestas por la App y por el instalador con copia del original.</summary>
public class OpcionesEnLaPreparacionPruebas
{
    [Fact]
    public void Un_perfil_cooperativo_en_otro_idioma_se_corrige_con_copia_y_se_dice()
    {
        var b = Temporal.Nueva("paquete-opciones");
        var juego = PreparacionDelJuegoPruebas.JuegoDePega(Path.Combine(b, "DarkestDungeon"));
        var (plantillas, agente) = PreparacionDelJuegoPruebas.PiezasDelCooperativo(b);
        var r = new RutasDelJuego(juego, Path.Combine(b, "raiz"), Path.Combine(b, "usuario"), plantillas, agente, Path.Combine(b, "datos", "persist.options.json"));
        var opciones = Path.Combine(r.Usuario, "Documents", "Darkest", "persist.options.json");
        Directory.CreateDirectory(Path.GetDirectoryName(opciones)!);
        File.WriteAllText(opciones, "{\"version\":1,\"data\":{\"values\":{\"language\":\"english\",\"resolution\":[1920,1080],\"fullscreen\":[1],\"combat_pivot_camera\":[1],\"gamma\":[1]}}}");

        var c = PreparacionDelJuego.Comprobar(r, PreparacionDelJuegoPruebas.Entorno());
        Assert.Contains(c.Problemas, p => p.Contains("está en «english» y hay que ponerlo en español", StringComparison.Ordinal));
        Assert.Contains(c.Problemas, p => p.Contains("La App lo corrige sola", StringComparison.Ordinal));

        var p = PreparacionDelJuego.Preparar(r, PreparacionDelJuegoPruebas.Entorno());
        Assert.True(p.Listo, p.Resumen);
        Assert.Contains(p.Hecho, h => h.StartsWith("El juego del cooperativo estaba en «english» y se ha puesto en español", StringComparison.Ordinal));
        Assert.Contains(p.Hecho, h => h.Contains("1280x720", StringComparison.Ordinal));
        Assert.Empty(OpcionesDelCooperativo.QueNoCuadra(opciones));
        using var doc = JsonDocument.Parse(File.ReadAllText(opciones));
        Assert.Equal(1, doc.RootElement.GetProperty("data").GetProperty("values").GetProperty("gamma")[0].GetInt32());   // lo demas, igual
        var copia = Assert.Single(Directory.GetFiles(Path.GetDirectoryName(opciones)!, "persist.options.json.antes-del-cooperativo-*"));
        Assert.Contains("english", File.ReadAllText(copia));                                                               // el original, guardado

        var otra = PreparacionDelJuego.Preparar(r, PreparacionDelJuegoPruebas.Entorno());
        Assert.Empty(otra.Hecho);                                                                                           // ya cuadra: nada que hacer
    }

    [Fact]
    public void Un_juego_sin_espanol_se_dice_con_su_arreglo()
    {
        var b = Temporal.Nueva("paquete-sin-espanol");
        var juego = PreparacionDelJuegoPruebas.JuegoDePega(Path.Combine(b, "DarkestDungeon"));
        Directory.CreateDirectory(Path.Combine(juego, "localization"));
        File.WriteAllText(Path.Combine(juego, "localization", "english.loc2"), "x");
        var (plantillas, agente) = PreparacionDelJuegoPruebas.PiezasDelCooperativo(b);
        var r = new RutasDelJuego(juego, Path.Combine(b, "raiz"), Path.Combine(b, "usuario"), plantillas, agente, Path.Combine(b, "datos", "persist.options.json"));
        var p = PreparacionDelJuego.Preparar(r, PreparacionDelJuegoPruebas.Entorno());
        Assert.Contains(p.Problemas, x => x.StartsWith("Tu Darkest Dungeon no trae el idioma español", StringComparison.Ordinal) && x.Contains("Steam", StringComparison.Ordinal));
        File.WriteAllText(Path.Combine(juego, "localization", "spanish.loc2"), "x");
        Assert.True(PreparacionDelJuego.Preparar(r, PreparacionDelJuegoPruebas.Entorno()).Listo);
    }
}

/// <summary>[Paquete, A5p] Lo que hace Instalar.bat en el PC de un amigo, contra un juego DE PEGA (que no se toca) y un
/// paquete de pega con las piezas de verdad en su sitio.</summary>
public class InstalacionDelAmigoPruebas
{
    private static string Paquete(string b)
    {
        var paquete = Path.Combine(b, "DDCoop-para-amigos");
        var app = Path.Combine(paquete, "app");
        Directory.CreateDirectory(app);
        foreach (var p in InstalacionDelAmigo.PiezasDeLaApp) File.WriteAllBytes(Path.Combine(app, p), [1]);
        PreparacionDelJuegoPruebas.PiezasDelCooperativo(app);
        return paquete;
    }

    private static string? Runtime() => "9.0.20";

    [Fact]
    public void Prepara_todo_en_una_carpeta_suya_configura_la_App_y_deja_un_acceso_sin_tocar_el_juego()
    {
        var b = Temporal.Nueva("instalar-amigo");
        var juego = PreparacionDelJuegoPruebas.JuegoDePega(Path.Combine(b, "Steam", "steamapps", "common", "DarkestDungeon"));
        var antes = PreparacionDelJuegoPruebas.Huella(juego);
        var paquete = Paquete(b);
        var accesos = new List<(string Lnk, string Exe, string Args, string Carpeta)>();
        var o = new OpcionesDeInstalacion { Paquete = paquete, Destino = Path.Combine(b, "usuario-del-amigo", "DDCoop-Darkest"), Escritorio = Path.Combine(b, "escritorio") };

        var i = InstalacionDelAmigo.Instalar(o, PreparacionDelJuegoPruebas.Entorno(detectado: juego), Runtime, (l, e, a, c) => accesos.Add((l, e, a, c)));

        Assert.True(i.Listo, InstalacionDelAmigo.Contar(i));
        Assert.Equal(antes, PreparacionDelJuegoPruebas.Huella(juego));                                       // el juego, intacto
        Assert.Equal(Path.Combine(o.Destino, "raiz-espejo"), i.Rutas!.RaizEspejo);
        Assert.True(File.Exists(i.Rutas.Ejecutable));
        Assert.Equal(Path.Combine(o.Destino, "usuario-coop"), i.Rutas.Usuario);
        Assert.Empty(OpcionesDelCooperativo.QueNoCuadra(Path.Combine(i.Rutas.Usuario, "Documents", "Darkest", "persist.options.json")));
        // La App, configurada sola: los datos son los de por defecto (app\datos), y agente y plantillas, los de junto a ella.
        Assert.Equal(Path.Combine(paquete, "app", "datos"), i.Datos);
        var config = ConfiguracionDeLaApp.Cargar(Path.Combine(i.Datos, "app.json"));
        Assert.Equal(JuegoDeLaSala.Real, config.Juego);
        Assert.Equal(i.Rutas.RaizEspejo, config.RaizEspejo);
        Assert.Equal(i.Rutas.Usuario, config.UsuarioDelJuego);
        Assert.Equal(juego, config.CarpetaJuego);
        Assert.Equal("", config.Plantillas);
        Assert.Equal("", config.AgenteDll);
        using (var app = new AppCooperativa(new CarpetasDeLaApp(i.Datos), Path.Combine(paquete, "app", "DDCoop.Demonio.exe"), Path.Combine(paquete, "app")) { Entorno = PreparacionDelJuegoPruebas.Entorno() })
        {
            Assert.Equal(Path.Combine(paquete, "app", "plantillas"), app.RutasDelJuego.Plantillas);
            Assert.Equal(Path.Combine(paquete, "app", "agente", "DDCoop.Agente.dll"), app.RutasDelJuego.AgenteDll);
            Assert.True(app.ComprobarJuego().Listo, app.ComprobarJuego().Resumen);                               // M2: la App lo encuentra todo sin configurar
        }

        // El acceso: un .bat en el paquete que abre la App por su ruta relativa, y el del escritorio.
        Assert.Equal(Path.Combine(paquete, InstalacionDelAmigo.NombreDelLanzador), i.Lanzador);
        Assert.Contains("\"%~dp0app\\DDCoop.App.exe\"", File.ReadAllText(i.Lanzador));
        var (lnk, exe, args, carpeta) = Assert.Single(accesos);
        Assert.Equal(Path.Combine(o.Escritorio, InstalacionDelAmigo.NombreDelAcceso + ".lnk"), lnk);
        Assert.Equal(Path.Combine(paquete, "app", "DDCoop.App.exe"), exe);
        Assert.Equal("", args);
        Assert.Equal(Path.Combine(paquete, "app"), carpeta);
        var texto = InstalacionDelAmigo.Contar(i);
        Assert.Contains("LISTO", texto);
        Assert.Contains(InstalacionDelAmigo.AvisoAntivirus, texto);
        Assert.Contains("avísale a Steven", texto);

        // Otra vez: no pisa nada, guarda copia del app.json y sigue lista.
        File.WriteAllText(Path.Combine(i.Rutas.RaizEspejo, "marca.txt"), "de antes");
        var otra = InstalacionDelAmigo.Instalar(o, PreparacionDelJuegoPruebas.Entorno(detectado: juego), Runtime, (_, _, _, _) => { });
        Assert.True(otra.Listo, InstalacionDelAmigo.Contar(otra));
        Assert.Equal("de antes", File.ReadAllText(Path.Combine(i.Rutas.RaizEspejo, "marca.txt")));
        Assert.Contains(otra.Hecho, h => h.Contains("ya estaba", StringComparison.Ordinal));
        Assert.Single(Directory.GetFiles(i.Datos, "app.json.antes-de-instalar-*"));
        Assert.Equal(antes, PreparacionDelJuegoPruebas.Huella(juego));
    }

    [Fact]
    public void Con_raiz_y_perfil_dados_y_sin_escritorio_no_deja_acceso_alli()
    {
        var b = Temporal.Nueva("instalar-rutas");
        var juego = PreparacionDelJuegoPruebas.JuegoDePega(Path.Combine(b, "DarkestDungeon"));
        var paquete = Paquete(b);
        var o = new OpcionesDeInstalacion { Paquete = paquete, Juego = juego, Raiz = Path.Combine(b, "raices", "F"), Usuario = Path.Combine(b, "usuarios", "F"), AccesoEnEscritorio = false };
        var i = InstalacionDelAmigo.Instalar(o, PreparacionDelJuegoPruebas.Entorno(), Runtime, (_, _, _, _) => throw new InvalidOperationException("no debia crear acceso"));
        Assert.True(i.Listo, InstalacionDelAmigo.Contar(i));
        Assert.Equal(Path.Combine(b, "raices", "F"), i.Rutas!.RaizEspejo);
        Assert.Equal(Path.Combine(b, "usuarios", "F"), i.Rutas.Usuario);
        Assert.Equal("", i.Acceso);
        Assert.True(File.Exists(i.Lanzador));
    }

    [Fact]
    public void Sin_el_runtime_lo_dice_en_llano_con_la_pagina_oficial_y_no_prepara_nada()
    {
        var b = Temporal.Nueva("instalar-sin-runtime");
        var juego = PreparacionDelJuegoPruebas.JuegoDePega(Path.Combine(b, "DarkestDungeon"));
        var o = new OpcionesDeInstalacion { Paquete = Paquete(b), Juego = juego, Destino = Path.Combine(b, "destino") };
        var i = InstalacionDelAmigo.Instalar(o, PreparacionDelJuegoPruebas.Entorno(), () => null, (_, _, _, _) => { });
        Assert.False(i.Listo);
        var p = Assert.Single(i.Problemas);
        Assert.Contains(".NET Desktop Runtime 9", p);
        Assert.Contains("https://dotnet.microsoft.com/", p);
        Assert.Contains("Instalar.bat", p);
        Assert.False(Directory.Exists(o.Destino));
    }

    [Fact]
    public void Si_falta_algo_del_paquete_o_no_encuentra_el_juego_lo_dice()
    {
        var b = Temporal.Nueva("instalar-faltan");
        var paquete = Paquete(b);
        File.Move(Path.Combine(paquete, "app", "DDCoop.Demonio.exe"), Path.Combine(paquete, "app", "DDCoop.Demonio.exe.apartado"));
        var i = InstalacionDelAmigo.Instalar(new OpcionesDeInstalacion { Paquete = paquete }, PreparacionDelJuegoPruebas.Entorno(detectado: null), Runtime, (_, _, _, _) => { });
        Assert.Contains(i.Problemas, x => x.Contains("le faltan ficheros: DDCoop.Demonio.exe", StringComparison.Ordinal) && x.Contains("descomprimir", StringComparison.Ordinal));
        Assert.Contains(i.Problemas, x => x.StartsWith("No encuentro Darkest Dungeon en este PC", StringComparison.Ordinal) && x.Contains("--juego", StringComparison.Ordinal));
        Assert.Contains("NO SE HA PODIDO TERMINAR", InstalacionDelAmigo.Contar(i));
    }

    [Fact]
    public void Nada_del_cooperativo_puede_ir_dentro_de_la_carpeta_del_juego()
    {
        var b = Temporal.Nueva("instalar-dentro");
        var juego = PreparacionDelJuegoPruebas.JuegoDePega(Path.Combine(b, "DarkestDungeon"));
        var antes = PreparacionDelJuegoPruebas.Huella(juego);
        var i = InstalacionDelAmigo.Instalar(new OpcionesDeInstalacion { Paquete = Paquete(b), Juego = juego, Destino = Path.Combine(juego, "coop") },
            PreparacionDelJuegoPruebas.Entorno(), Runtime, (_, _, _, _) => { });
        Assert.Contains(i.Problemas, x => x.Contains("no puede ir dentro de la carpeta de Darkest Dungeon", StringComparison.Ordinal));
        Assert.Equal(antes, PreparacionDelJuegoPruebas.Huella(juego));
    }

    [Fact]
    public void Con_los_Documentos_en_OneDrive_no_prepara_y_dice_por_que()
    {
        var b = Temporal.Nueva("instalar-onedrive");
        var juego = PreparacionDelJuegoPruebas.JuegoDePega(Path.Combine(b, "DarkestDungeon"));
        var o = new OpcionesDeInstalacion { Paquete = Paquete(b), Juego = juego, Destino = Path.Combine(b, "destino") };
        var i = InstalacionDelAmigo.Instalar(o, PreparacionDelJuegoPruebas.Entorno(documentosBien: false), Runtime, (_, _, _, _) => { });
        Assert.False(i.Listo);
        Assert.Contains(i.Problemas, x => x.Contains("OneDrive", StringComparison.Ordinal));
        Assert.Equal("", i.Lanzador);                                                                       // ni App configurada ni acceso
        Assert.False(File.Exists(Path.Combine(i.Datos, "app.json")));
    }

    [Fact]
    public void El_runtime_de_escritorio_de_este_PC_se_ve()
    {
        // Este PC tiene WindowsDesktop 9.0.20 (AGENTS.md regla 5): el instalador lo encuentra sin preguntar a nadie.
        var v = InstalacionDelAmigo.RuntimeDeEscritorio();
        Assert.NotNull(v);
        Assert.StartsWith("9.", v);
    }

    [Fact]
    public void Un_acceso_directo_de_Windows_de_verdad()
    {
        var b = Temporal.Nueva("instalar-lnk");
        var lnk = Path.Combine(b, "Cooperativo.lnk");
        InstalacionDelAmigo.CrearAccesoDeWindows(lnk, Path.Combine(b, "DDCoop.App.exe"), "", b);
        Assert.True(File.Exists(lnk));
        Assert.True(new FileInfo(lnk).Length > 100);
    }
}

/// <summary>
/// [Arreglos del paquete, 20-oct-2026] Los defectos D1, D3, D5 y D7 de la revision del paquete para amigos: que hacer cuando
/// falta algo del paquete (D1), Documentos en OneDrive (D3), frases del instalador (D5) y el idioma del juego (D7). Contra un
/// juego DE PEGA (que no se toca) y paquetes de pega con su Instalar.bat.
/// </summary>
public class ArreglosDelPaquetePruebas
{
    private static string? Runtime() => "9.0.20";

    /// <summary>Un paquete descomprimido de pega: Instalar.bat, app\ con las piezas, plantillas y agente (como el de verdad).</summary>
    private static string Paquete(string b, string nombre)
    {
        var paquete = Path.Combine(b, nombre, "DDCoop-para-amigos-20261020");
        var app = Path.Combine(paquete, "app");
        Directory.CreateDirectory(app);
        foreach (var p in InstalacionDelAmigo.PiezasDeLaApp) File.WriteAllBytes(Path.Combine(app, p), [1]);
        PreparacionDelJuegoPruebas.PiezasDelCooperativo(app);
        File.WriteAllText(Path.Combine(paquete, "Instalar.bat"), "@echo off\r\n");
        return paquete;
    }

    /// <summary>A donde apunta un acceso directo de Windows (lo lee el propio Windows, WScript.Shell).</summary>
    private static string DestinoDelAcceso(string lnk)
    {
        var tipo = Type.GetTypeFromProgID("WScript.Shell")!;
        dynamic shell = Activator.CreateInstance(tipo)!;
        try
        {
            dynamic acceso = shell.CreateShortcut(lnk);
            string destino = acceso.TargetPath;
            System.Runtime.InteropServices.Marshal.FinalReleaseComObject(acceso);
            return destino;
        }
        finally
        {
            System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell);
        }
    }

    private static AppCooperativa AppDe(string paquete) =>
        new(new CarpetasDeLaApp(Path.Combine(paquete, "app", "datos")), Path.Combine(paquete, "app", "DDCoop.Demonio.exe"), Path.Combine(paquete, "app"))
        {
            Entorno = PreparacionDelJuegoPruebas.Entorno(),
        };

    /// <summary>[D1] El caso de verdad: el amigo ya instalo, algo del paquete falta, vuelve a descomprimir en OTRA carpeta y hace
    /// doble clic en el Instalar.bat de la nueva. La App nueva queda configurada (sin app.json no abriria el juego), con su
    /// «Abrir el cooperativo.bat», el acceso del escritorio pasa a la carpeta nueva (Windows lo lee asi) y la copia del juego y el
    /// perfil de antes se aprovechan sin pisar nada.</summary>
    [Fact]
    public void Volver_a_descomprimir_en_otra_carpeta_e_instalar_deja_la_App_nueva_lista_y_el_acceso_en_ella()
    {
        var b = Temporal.Nueva("d1-otra-carpeta");
        var juego = PreparacionDelJuegoPruebas.JuegoDePega(Path.Combine(b, "Steam", "steamapps", "common", "DarkestDungeon"));
        var antes = PreparacionDelJuegoPruebas.Huella(juego);
        var escritorio = Path.Combine(b, "escritorio");
        Directory.CreateDirectory(escritorio);
        var destino = Path.Combine(b, "usuario-del-amigo", "DDCoop-Darkest");
        InformeDeInstalacion Instalar(string paquete) => InstalacionDelAmigo.Instalar(
            new OpcionesDeInstalacion { Paquete = paquete, Destino = destino, Escritorio = escritorio }, PreparacionDelJuegoPruebas.Entorno(detectado: juego), Runtime);

        var viejo = Paquete(b, "Descargas");
        var primera = Instalar(viejo);
        Assert.True(primera.Listo, InstalacionDelAmigo.Contar(primera));
        Assert.Equal(Path.Combine(viejo, "app", "DDCoop.App.exe"), DestinoDelAcceso(primera.Acceso));

        // Lo que pasaba antes del arreglo: la carpeta nueva, sin su Instalar.bat, no tiene app.json (la App no abriria el juego).
        var nuevo = Paquete(b, "Descargas2");
        Assert.False(File.Exists(Path.Combine(nuevo, "app", "datos", "app.json")));
        using (var sinInstalar = AppDe(nuevo))
        {
            Assert.Equal(JuegoDeLaSala.SinJuego, sinInstalar.Config.Juego);
            Assert.NotNull(sinInstalar.SinInstalar);
        }

        var segunda = Instalar(nuevo);
        Assert.True(segunda.Listo, InstalacionDelAmigo.Contar(segunda));
        Assert.Equal(primera.Acceso, segunda.Acceso);                                                         // el mismo acceso...
        Assert.Equal(Path.Combine(nuevo, "app", "DDCoop.App.exe"), DestinoDelAcceso(segunda.Acceso));         // ...que ya abre la nueva
        Assert.True(File.Exists(Path.Combine(nuevo, InstalacionDelAmigo.NombreDelLanzador)));
        Assert.Contains(segunda.Hecho, h => h.Contains("ya estaba", StringComparison.Ordinal));               // la copia del juego, aprovechada
        Assert.Equal(primera.Rutas!.RaizEspejo, segunda.Rutas!.RaizEspejo);
        Assert.Equal(primera.Rutas.Usuario, segunda.Rutas.Usuario);
        using (var app = AppDe(nuevo))
        {
            Assert.Null(app.SinInstalar);
            Assert.Equal(JuegoDeLaSala.Real, app.Config.Juego);
            Assert.Equal(Path.Combine(nuevo, "app", "plantillas"), app.RutasDelJuego.Plantillas);
            Assert.True(app.ComprobarJuego().Listo, app.ComprobarJuego().Resumen);
        }

        Assert.Equal(antes, PreparacionDelJuegoPruebas.Huella(juego));
    }

    /// <summary>[D1] Si aun asi alguien abre la App de una carpeta del paquete sin instalar, lo dice (con la carpeta y el
    /// Instalar.bat) y NO arranca una partida sin juego. Que la App escriba su app.json al cerrarse no la da por instalada.</summary>
    [Fact]
    public void Una_carpeta_del_paquete_sin_instalar_lo_dice_y_no_arranca_ninguna_partida()
    {
        var b = Temporal.Nueva("d1-sin-instalar");
        var juego = PreparacionDelJuegoPruebas.JuegoDePega(Path.Combine(b, "DarkestDungeon"));
        var paquete = Paquete(b, "Descargas");
        using (var app = AppDe(paquete))
        {
            var aviso = Assert.IsType<string>(app.SinInstalar);
            Assert.Contains("Instalar.bat", aviso);
            Assert.Contains(paquete, aviso);
            Assert.False(CodigosInternos.Tiene(aviso, out var cual), cual);
            var u = app.Unirse("127.0.0.1:1");
            Assert.False(u.Hecha);
            Assert.Equal(aviso, u.Detalle);
            Assert.False(app.Crear("127.0.0.1", 0).Hecha);
            Assert.False(app.Sesion.EnMarcha);
            app.GuardarConfig();                                                                                  // lo que hace la ventana al cerrarse
            using var log = new StreamReader(new FileStream(app.Registro.Ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)); // trampa 2 de H5b
            var registro = log.ReadToEnd();
            Assert.Contains("Sin configuración", registro);
            Assert.Contains("Instalar.bat", registro);
        }

        using (var otraVez = AppDe(paquete)) Assert.NotNull(otraVez.SinInstalar);                               // con su app.json, sigue sin instalar

        var i = InstalacionDelAmigo.Instalar(new OpcionesDeInstalacion { Paquete = paquete, Juego = juego, Destino = Path.Combine(b, "destino"), AccesoEnEscritorio = false },
            PreparacionDelJuegoPruebas.Entorno(), Runtime);
        Assert.True(i.Listo, InstalacionDelAmigo.Contar(i));
        using (var instalada = AppDe(paquete)) Assert.Null(instalada.SinInstalar);
    }

    [Fact]
    public void Fuera_de_un_paquete_la_App_no_pide_instalar()
    {
        // La App de src (o la de cualquier carpeta sin Instalar.bat al lado) sin app.json: nada que instalar.
        using var app = new AppCooperativa(new CarpetasDeLaApp(Temporal.Nueva("d1-fuera")));
        Assert.Null(app.SinInstalar);
    }

    /// <summary>[D1] Todos los textos del «vuelve a descomprimir» dicen que hay que hacer doble clic en el Instalar.bat de la
    /// carpeta nueva (y ninguno «abre la App desde ahí»).</summary>
    [Fact]
    public void Lo_que_falta_del_paquete_se_arregla_con_el_Instalar_bat_de_la_carpeta_nueva()
    {
        Assert.Contains("«Instalar.bat» de esa carpeta nueva", PreparacionDelJuego.VuelveADescomprimir);
        Assert.DoesNotContain("abre la App desde ahí", PreparacionDelJuego.VuelveADescomprimir);
        foreach (var detalle in new[] { "falta la plantilla «menu» en C:\\pl", "no existe el agente: C:\\a\\DDCoop.Agente.dll", "falta el runtimeconfig del agente" })
        {
            var texto = Textos.JuegoNoLanzado("Fallo", detalle);
            Assert.Contains("«Instalar.bat» de esa carpeta nueva", texto);
            Assert.DoesNotContain("..", texto.Split(" (Detalle:")[0]);
        }

        var b = Temporal.Nueva("d1-textos");
        var juego = PreparacionDelJuegoPruebas.JuegoDePega(Path.Combine(b, "DarkestDungeon"));
        var r = new RutasDelJuego(juego, Path.Combine(b, "raiz"), Path.Combine(b, "usuario"), Path.Combine(b, "no-hay-plantillas"),
            Path.Combine(b, "no-hay-agente", "DDCoop.Agente.dll"), Path.Combine(b, "datos", "persist.options.json"));
        var p = PreparacionDelJuego.Preparar(r, PreparacionDelJuegoPruebas.Entorno());
        Assert.Equal(2, p.Problemas.Count(x => x.Contains("«Instalar.bat» de esa carpeta nueva", StringComparison.Ordinal)));
    }

    /// <summary>[D3] Documentos en OneDrive: se dice en llano que pasa y que avise a Steven; nada de mandarle cambiar OneDrive,
    /// sus carpetas o de usuario de Windows (en la App, en el instalador y al no poder abrir el juego).</summary>
    [Fact]
    public void Con_los_Documentos_en_OneDrive_se_dice_que_pasa_y_que_avise_a_Steven_sin_tocar_OneDrive()
    {
        var texto = Textos.DocumentosRedirigidos("C:\\Users\\amigo\\OneDrive\\Documentos");
        Assert.Contains("C:\\Users\\amigo\\OneDrive\\Documentos", texto);
        Assert.Contains("avísale a Steven", texto);
        Assert.Contains("no cambies nada de OneDrive", texto);
        foreach (var prohibido in new[] { "deja de hacer copia", "otro usuario de Windows", "vuelva a estar", "Haz que Documentos" })
            Assert.DoesNotContain(prohibido, texto);
        Assert.False(CodigosInternos.Tiene(texto, out var cual), cual);

        var b = Temporal.Nueva("d3-instalar");
        var juego = PreparacionDelJuegoPruebas.JuegoDePega(Path.Combine(b, "DarkestDungeon"));
        var i = InstalacionDelAmigo.Instalar(new OpcionesDeInstalacion { Paquete = Paquete(b, "Descargas"), Juego = juego, Destino = Path.Combine(b, "destino") },
            PreparacionDelJuegoPruebas.Entorno(documentosBien: false), Runtime, (_, _, _, _) => { });
        Assert.False(i.Listo);
        Assert.Contains(i.Problemas, x => x.Contains("avísale a Steven", StringComparison.Ordinal) && !x.Contains("otro usuario de Windows", StringComparison.Ordinal));

        var alAbrir = Textos.JuegoNoLanzado("Fallo", "no lanzo el juego: la carpeta Documentos de este usuario esta fijada en «C:\\Users\\amigo\\OneDrive\\Documentos» (movida a OneDrive o a otro disco)");
        Assert.Contains("avísale a Steven", alAbrir.Split(" (Detalle:")[0]);
        Assert.DoesNotContain("Haz que Documentos", alAbrir);
    }

    /// <summary>[D5] En la ventana de Instalar.bat no hay pestaña Sala: si la carpeta que encuentra no tiene el juego entero, no
    /// dice «encontrado» y da su propio arreglo (Instalar.bat --juego); igual con una copia de trabajo a medias.</summary>
    [Fact]
    public void El_instalador_da_sus_propios_arreglos_y_no_los_de_la_App()
    {
        var b = Temporal.Nueva("d5-instalador");
        var aMedias = Path.Combine(b, "Steam", "steamapps", "common", "DarkestDungeon");
        Directory.CreateDirectory(Path.Combine(aMedias, "dlc"));                                               // Steam la tiene, pero sin el ejecutable
        var i = InstalacionDelAmigo.Instalar(new OpcionesDeInstalacion { Paquete = Paquete(b, "Descargas"), Destino = Path.Combine(b, "destino") },
            PreparacionDelJuegoPruebas.Entorno(detectado: aMedias), Runtime, (_, _, _, _) => { });
        Assert.False(i.Listo);
        Assert.DoesNotContain(i.Hecho, h => h.Contains("encontrado", StringComparison.Ordinal));
        Assert.Contains(i.Problemas, x => x.Contains("Instalar.bat --juego", StringComparison.Ordinal) && x.Contains(aMedias, StringComparison.Ordinal));
        Assert.DoesNotContain("pestaña", InstalacionDelAmigo.Contar(i));

        // Una copia de trabajo del juego a medias (sin el ejecutable): el arreglo es volver a hacer doble clic en Instalar.bat.
        var juego = PreparacionDelJuegoPruebas.JuegoDePega(Path.Combine(b, "DarkestDungeon"));
        var raiz = Path.Combine(b, "raiz-a-medias");
        Directory.CreateDirectory(raiz);
        var otra = InstalacionDelAmigo.Instalar(new OpcionesDeInstalacion { Paquete = Paquete(b, "Otra"), Juego = juego, Raiz = raiz, Destino = Path.Combine(b, "destino2") },
            PreparacionDelJuegoPruebas.Entorno(), Runtime, (_, _, _, _) => { });
        Assert.Contains(otra.Problemas, x => x.Contains("está incompleta", StringComparison.Ordinal) && x.Contains("Instalar.bat", StringComparison.Ordinal));
        var texto = InstalacionDelAmigo.Contar(otra);
        Assert.DoesNotContain("pestaña", texto);
        Assert.DoesNotContain("la App la preparará", texto);

        // Y la App sigue dando los suyos (pestaña Sala).
        var r = new RutasDelJuego(aMedias, Path.Combine(b, "raiz-app"), Path.Combine(b, "usuario-app"), Path.Combine(b, "p"), Path.Combine(b, "a", "x.dll"), Path.Combine(b, "o.json"));
        Assert.Contains(PreparacionDelJuego.Preparar(r, PreparacionDelJuegoPruebas.Entorno()).Problemas, x => x.Contains("pestaña Sala", StringComparison.Ordinal));
    }

    /// <summary>[D7] Con el español en su juego no se le pide nada del idioma (el cooperativo pone en español solo su copia).
    /// Si falta, el arreglo de Steam va entonces, con «Verificar integridad» primero y el cambio de idioma de Steam como último
    /// paso avisando de que cambia su juego de siempre.</summary>
    [Fact]
    public void El_idioma_del_juego_solo_se_menciona_si_falta_el_espanol()
    {
        var b = Temporal.Nueva("d7-idioma");
        var juego = PreparacionDelJuegoPruebas.JuegoDePega(Path.Combine(b, "DarkestDungeon"));
        Directory.CreateDirectory(Path.Combine(juego, "localization"));
        File.WriteAllText(Path.Combine(juego, "localization", "english.loc2"), "x");
        File.WriteAllText(Path.Combine(juego, "localization", "spanish.loc2"), "x");
        var i = InstalacionDelAmigo.Instalar(new OpcionesDeInstalacion { Paquete = Paquete(b, "Descargas"), Juego = juego, Destino = Path.Combine(b, "destino"), AccesoEnEscritorio = false },
            PreparacionDelJuegoPruebas.Entorno(), Runtime);
        Assert.True(i.Listo, InstalacionDelAmigo.Contar(i));
        Assert.DoesNotContain("Idioma", InstalacionDelAmigo.Contar(i));
        Assert.DoesNotContain("spanish.loc2", InstalacionDelAmigo.Contar(i));

        var falta = Textos.FaltaElEspanol(desdeElInstalador: true);
        Assert.StartsWith("Tu Darkest Dungeon no trae el idioma español", falta);
        Assert.Contains("tu juego de siempre sigue en tu idioma", falta);
        Assert.True(falta.IndexOf("Verificar integridad", StringComparison.Ordinal) < falta.IndexOf("Idioma → Español", StringComparison.Ordinal));
        Assert.Contains("cambia también el idioma de tu juego de siempre", falta);
        Assert.EndsWith("vuelve a hacer doble clic en Instalar.bat.", falta);
        Assert.EndsWith("vuelve a intentarlo.", Textos.FaltaElEspanol(desdeElInstalador: false));
    }
}
