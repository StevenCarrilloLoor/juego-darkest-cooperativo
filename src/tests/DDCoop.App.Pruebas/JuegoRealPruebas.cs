using System.Security.Cryptography;
using DDCoop.App.Logica;

namespace DDCoop.App.Pruebas;

/// <summary>
/// [H5b] La App con el JUEGO REAL, sin abrir el juego: preparar la raiz espejo y el perfil cooperativo desde un juego DE
/// PEGA (sin tocarlo), los problemas dichos en llano (Documentos redirigidos, juego que no esta, version desconocida,
/// plantillas o agente que faltan), las opciones <c>--juego-*</c> que la App pasa a su demonio, los estados del juego
/// en la vista (abriendo, en el menu, cargando la partida, dentro, reparando, no se pudo) y los nombres de los heroes que
/// vienen del juego (lineas HEROES y GRUPO). Las lineas EVT son las que imprime el demonio (gramatica de
/// <c>DDCoop.Demonio\Programa.cs</c>: JUEGO_LANZANDO, JUEGO_LANZADO, JUEGO_DENTRO, JUEGO_RELANZADO, JUEGO_NO_LANZADO...).
/// </summary>
public class PreparacionDelJuegoPruebas
{
    /// <summary>Un «Darkest Dungeon» de pega: ejecutable sin Steam, otro con Steam, un DLC, datos y ficheros sueltos.</summary>
    internal static string JuegoDePega(string carpeta)
    {
        Directory.CreateDirectory(Path.Combine(carpeta, "_windowsnosteam", "win64"));
        File.WriteAllBytes(Path.Combine(carpeta, "_windowsnosteam", "win64", "Darkest.exe"), [1, 2, 3, 4]);
        Directory.CreateDirectory(Path.Combine(carpeta, "_windows", "win64"));
        File.WriteAllBytes(Path.Combine(carpeta, "_windows", "win64", "Darkest.exe"), [5, 6]);
        Directory.CreateDirectory(Path.Combine(carpeta, "dlc", "580100_crimson_court"));
        Directory.CreateDirectory(Path.Combine(carpeta, "heroes", "crusader"));
        File.WriteAllText(Path.Combine(carpeta, "heroes", "crusader", "crusader.info.darkest"), "x");
        Directory.CreateDirectory(Path.Combine(carpeta, "mods", "un_mod"));
        File.WriteAllText(Path.Combine(carpeta, "svn_revision.txt"), "28063");
        File.WriteAllText(Path.Combine(carpeta, "app.log"), "registro del dueno");
        return carpeta;
    }

    /// <summary>Plantillas y agente de pega (lo que trae el cooperativo). [Paquete] Cada plantilla son DOS ficheros, como las
    /// de verdad (<c>Plantilla.Cargar</c> lee <c>.bin</c> y <c>.json</c>).</summary>
    internal static (string Plantillas, string Agente) PiezasDelCooperativo(string carpeta)
    {
        var plantillas = Path.Combine(carpeta, "plantillas");
        Directory.CreateDirectory(plantillas);
        foreach (var p in PreparacionDelJuego.PlantillasNecesarias)
        {
            File.WriteAllBytes(Path.Combine(plantillas, p + ".bin"), [7]);
            File.WriteAllText(Path.Combine(plantillas, p + ".json"), "{}");
        }
        var agente = Path.Combine(carpeta, "agente", "DDCoop.Agente.dll");
        Directory.CreateDirectory(Path.GetDirectoryName(agente)!);
        File.WriteAllBytes(agente, [8]);
        File.WriteAllText(agente[..^4] + ".runtimeconfig.json", "{}");
        return (plantillas, agente);
    }

    internal static EntornoDelJuego Entorno(bool documentosBien = true, bool versionConocida = true, string? detectado = null) => new()
    {
        Documentos = () => documentosBien ? (true, "%USERPROFILE%\\Documents") : (false, "C:\\Users\\ana\\OneDrive\\Documentos"),
        CompilacionDe = _ => versionConocida ? "sin Steam, de pega" : null,
        DetectarJuego = () => detectado,
        RaicesProhibidas = [],
    };

    /// <summary>Huella de una carpeta (rutas, tamanos, fechas y contenido): para ver que el juego NO se ha tocado.</summary>
    internal static string Huella(string carpeta)
    {
        var lineas = Directory.GetFiles(carpeta, "*", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal)
            .Select(f => $"{Path.GetRelativePath(carpeta, f)}|{new FileInfo(f).Length}|{File.GetLastWriteTimeUtc(f).Ticks}|{Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(f)))}")
            .Concat(Directory.GetDirectories(carpeta, "*", SearchOption.AllDirectories).OrderBy(d => d, StringComparer.Ordinal).Select(d => "D " + Path.GetRelativePath(carpeta, d)));
        return Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(string.Join("\n", lineas))));
    }

    private static RutasDelJuego Rutas(string baseDir, string juego, string plantillas, string agente) =>
        new(juego, Path.Combine(baseDir, "datos", "juego", "raiz-espejo"), Path.Combine(baseDir, "datos", "usuario-coop"), plantillas, agente,
            Path.Combine(baseDir, "datos", "juego", "persist.options.json"));

    [Fact]
    public void Prepara_la_raiz_espejo_y_el_perfil_desde_el_juego_sin_tocarlo_y_no_pisa_nada_la_segunda_vez()
    {
        var b = Temporal.Nueva("h5b-preparar");
        var juego = JuegoDePega(Path.Combine(b, "DarkestDungeon"));
        var (plantillas, agente) = PiezasDelCooperativo(b);
        var antes = Huella(juego);
        var r = Rutas(b, juego, plantillas, agente);

        var p = PreparacionDelJuego.Preparar(r, Entorno());

        Assert.True(p.Listo, p.Resumen);
        Assert.Equal("sin Steam, de pega", p.Compilacion);
        Assert.Contains(p.Hecho, h => h.Contains("creada", StringComparison.Ordinal) && h.Contains("tu juego no se ha tocado", StringComparison.Ordinal));
        Assert.Equal(antes, Huella(juego));                                              // el juego, intacto
        Assert.True(File.Exists(r.Ejecutable));                                           // ejecutable COPIADO
        Assert.True(new DirectoryInfo(Path.Combine(r.RaizEspejo, "dlc")).Attributes.HasFlag(FileAttributes.ReparsePoint)); // datos ENLAZADOS
        Assert.Empty(Directory.GetFileSystemEntries(Path.Combine(r.RaizEspejo, "mods")));  // sin mods
        Assert.False(File.Exists(Path.Combine(r.RaizEspejo, "app.log")));                // el registro del dueno no se lleva
        var opciones = File.ReadAllText(Path.Combine(r.Usuario, "Documents", "Darkest", "persist.options.json"));
        Assert.Contains("1280", opciones);
        Assert.True(Directory.Exists(r.Perfil));

        // Segunda vez: todo existe; no se crea ni se pisa nada.
        File.WriteAllText(Path.Combine(r.RaizEspejo, "marca.txt"), "de antes");
        var segunda = PreparacionDelJuego.Preparar(r, Entorno());
        Assert.True(segunda.Listo, segunda.Resumen);
        Assert.Empty(segunda.Hecho);
        Assert.Equal("de antes", File.ReadAllText(Path.Combine(r.RaizEspejo, "marca.txt")));
        Assert.Equal(antes, Huella(juego));
    }

    [Fact]
    public void Comprobar_no_crea_nada_y_dice_que_falta_preparar()
    {
        var b = Temporal.Nueva("h5b-comprobar");
        var juego = JuegoDePega(Path.Combine(b, "DarkestDungeon"));
        var (plantillas, agente) = PiezasDelCooperativo(b);
        var r = Rutas(b, juego, plantillas, agente);
        var p = PreparacionDelJuego.Comprobar(r, Entorno());
        Assert.False(p.Listo);
        Assert.Contains(p.Problemas, x => x.Contains("aún no está preparada", StringComparison.Ordinal));
        Assert.Contains(p.Problemas, x => x.Contains("El perfil del cooperativo aún no está preparado", StringComparison.Ordinal));
        Assert.False(Directory.Exists(r.RaizEspejo));
        Assert.False(Directory.Exists(r.Usuario));
    }

    [Fact]
    public void Documentos_redirigidos_a_OneDrive_se_dicen_con_su_arreglo_y_no_se_abre()
    {
        var b = Temporal.Nueva("h5b-onedrive");
        var juego = JuegoDePega(Path.Combine(b, "DarkestDungeon"));
        var (plantillas, agente) = PiezasDelCooperativo(b);
        var p = PreparacionDelJuego.Preparar(Rutas(b, juego, plantillas, agente), Entorno(documentosBien: false));
        Assert.False(p.Listo);
        var texto = Assert.Single(p.Problemas);
        Assert.Contains("OneDrive", texto);
        Assert.Contains("C:\\Users\\ana\\OneDrive\\Documentos", texto);
        Assert.Contains("campaña de verdad", texto);
        Assert.Contains("Arreglo:", texto);
    }

    [Fact]
    public void Una_version_del_juego_que_no_se_conoce_se_dice_en_llano_y_no_se_prepara_nada()
    {
        var b = Temporal.Nueva("h5b-version");
        var juego = JuegoDePega(Path.Combine(b, "DarkestDungeon"));
        var (plantillas, agente) = PiezasDelCooperativo(b);
        var r = Rutas(b, juego, plantillas, agente);
        var p = PreparacionDelJuego.Preparar(r, Entorno(versionConocida: false));
        Assert.False(p.Listo);
        Assert.Contains(p.Problemas, x => x.Contains("versión que el cooperativo no conoce", StringComparison.Ordinal));
        Assert.False(Directory.Exists(r.RaizEspejo));
    }

    [Fact]
    public void Sin_carpeta_del_juego_y_sin_Steam_dice_donde_elegirla()
    {
        var b = Temporal.Nueva("h5b-sinjuego");
        var (plantillas, agente) = PiezasDelCooperativo(b);
        var p = PreparacionDelJuego.Preparar(Rutas(b, "", plantillas, agente), Entorno(detectado: null));
        Assert.Contains(p.Problemas, x => x.StartsWith("No encuentro Darkest Dungeon en este PC", StringComparison.Ordinal) && x.Contains("pestaña Sala", StringComparison.Ordinal));
    }

    [Fact]
    public void Si_Steam_lo_encuentra_se_usa_esa_carpeta()
    {
        var b = Temporal.Nueva("h5b-steam");
        var juego = JuegoDePega(Path.Combine(b, "DarkestDungeon"));
        var (plantillas, agente) = PiezasDelCooperativo(b);
        var p = PreparacionDelJuego.Preparar(Rutas(b, "", plantillas, agente), Entorno(detectado: juego));
        Assert.True(p.Listo, p.Resumen);
        Assert.Contains(p.Hecho, h => h.Contains(juego, StringComparison.Ordinal));
    }

    [Fact]
    public void Una_carpeta_sin_el_ejecutable_dice_no_encuentro_el_juego_en_esa_carpeta()
    {
        var b = Temporal.Nueva("h5b-otra");
        var otra = Path.Combine(b, "Juegos");
        Directory.CreateDirectory(otra);
        var (plantillas, agente) = PiezasDelCooperativo(b);
        var p = PreparacionDelJuego.Preparar(Rutas(b, otra, plantillas, agente), Entorno());
        Assert.Contains(p.Problemas, x => x.StartsWith($"No encuentro el juego en «{otra}»", StringComparison.Ordinal));
    }

    [Fact]
    public void Faltan_plantillas_y_agente_se_dicen_con_su_arreglo()
    {
        // [Paquete, M2] Antes: «Faltan las plantillas… vuelve a copiar su carpeta entera» (no decia QUE carpeta ni de donde
        // sale). Ahora: la carpeta exacta que falta y que hay que volver a descomprimir el paquete.
        var b = Temporal.Nueva("h5b-piezas");
        var juego = JuegoDePega(Path.Combine(b, "DarkestDungeon"));
        var plantillas = Path.Combine(b, "app", "plantillas");
        var agente = Path.Combine(b, "app", "agente", "DDCoop.Agente.dll");
        var p = PreparacionDelJuego.Preparar(Rutas(b, juego, plantillas, agente), Entorno());
        Assert.Contains(p.Problemas, x => x.StartsWith("Falta la carpeta «plantillas»", StringComparison.Ordinal) && x.Contains(plantillas, StringComparison.Ordinal)
                                          && x.Contains("vuelve a descomprimir el .zip entero", StringComparison.Ordinal));
        Assert.Contains(p.Problemas, x => x.StartsWith("Falta la carpeta «agente»", StringComparison.Ordinal) && x.Contains(Path.GetDirectoryName(agente)!, StringComparison.Ordinal)
                                          && x.Contains("vuelve a descomprimir el .zip entero", StringComparison.Ordinal));
    }

    [Fact]
    public void Si_la_carpeta_esta_pero_le_faltan_ficheros_se_dicen_cuales()
    {
        var b = Temporal.Nueva("paquete-piezas-a-medias");
        var juego = JuegoDePega(Path.Combine(b, "DarkestDungeon"));
        var (plantillas, agente) = PiezasDelCooperativo(Path.Combine(b, "app"));
        File.Move(Path.Combine(plantillas, "menu.json"), Path.Combine(plantillas, "menu.json.apartado"));
        File.Move(agente[..^4] + ".runtimeconfig.json", agente[..^4] + ".runtimeconfig.json.apartado");
        var p = PreparacionDelJuego.Preparar(Rutas(b, juego, plantillas, agente), Entorno());
        Assert.Contains(p.Problemas, x => x.Contains("le faltan ficheros: menu.json", StringComparison.Ordinal) && x.Contains("descomprimir", StringComparison.Ordinal));
        Assert.Contains(p.Problemas, x => x.Contains("DDCoop.Agente.runtimeconfig.json", StringComparison.Ordinal) && x.Contains("descomprimir", StringComparison.Ordinal));
    }

    [Fact]
    public void La_raiz_espejo_no_puede_ir_dentro_de_la_carpeta_del_juego()
    {
        var b = Temporal.Nueva("h5b-dentro");
        var juego = JuegoDePega(Path.Combine(b, "DarkestDungeon"));
        var (plantillas, agente) = PiezasDelCooperativo(b);
        var antes = Huella(juego);
        var r = Rutas(b, juego, plantillas, agente) with { RaizEspejo = Path.Combine(juego, "raiz-coop") };
        var p = PreparacionDelJuego.Preparar(r, Entorno());
        Assert.Contains(p.Problemas, x => x.Contains("no puede estar dentro de la de Darkest Dungeon", StringComparison.Ordinal));
        Assert.Equal(antes, Huella(juego));
    }

    [Fact]
    public void Una_raiz_incompleta_no_se_borra_y_se_pide_moverla()
    {
        var b = Temporal.Nueva("h5b-incompleta");
        var juego = JuegoDePega(Path.Combine(b, "DarkestDungeon"));
        var (plantillas, agente) = PiezasDelCooperativo(b);
        var r = Rutas(b, juego, plantillas, agente);
        Directory.CreateDirectory(r.RaizEspejo);
        File.WriteAllText(Path.Combine(r.RaizEspejo, "algo.txt"), "no se borra");
        var p = PreparacionDelJuego.Preparar(r, Entorno());
        Assert.Contains(p.Problemas, x => x.Contains("está incompleta", StringComparison.Ordinal) && x.Contains("no la borres", StringComparison.Ordinal));
        Assert.Equal("no se borra", File.ReadAllText(Path.Combine(r.RaizEspejo, "algo.txt")));
    }

    [Fact]
    public void Las_carpetas_prohibidas_no_valen_ni_para_la_raiz_ni_para_el_perfil()
    {
        var b = Temporal.Nueva("h5b-prohibidas");
        var juego = JuegoDePega(Path.Combine(b, "DarkestDungeon"));
        var (plantillas, agente) = PiezasDelCooperativo(b);
        var r = Rutas(b, juego, plantillas, agente) with
        {
            RaizEspejo = Path.Combine(b, "Steam", "steamapps", "common", "DarkestDungeon", "raiz"),
            Usuario = Path.Combine(b, "Steam", "userdata", "1", "262060", "remote"),
        };
        var p = PreparacionDelJuego.Preparar(r, Entorno());
        Assert.Contains(p.Problemas, x => x.StartsWith("La carpeta del juego del cooperativo no puede estar ahí", StringComparison.Ordinal));
        Assert.Contains(p.Problemas, x => x.StartsWith("El perfil del cooperativo no puede estar ahí", StringComparison.Ordinal));
        Assert.False(Directory.Exists(r.RaizEspejo));
    }
}

public class ArgumentosDelJuegoRealPruebas
{
    private static readonly string Base = Path.Combine(Path.GetTempPath(), "ddcoop-h5b-args");

    private static PlanDeSesion Real(ModoDeSala modo) => new()
    {
        Modo = modo, Nombre = "Ana", CarpetaDeDatos = Path.Combine(Base, "demonio"), Anfitrion = "127.0.0.1:5000", IpEscucha = "127.0.0.1", Puerto = 0,
        Juego = JuegoDeLaSala.Real, RaizEspejo = Path.Combine(Base, "raiz"), UsuarioCooperativo = Path.Combine(Base, "u"), Plantillas = Path.Combine(Base, "pl"),
        AgenteDll = Path.Combine(Base, "agente", "DDCoop.Agente.dll"), CarpetaPerfil = Path.Combine(Base, "u", "Documents", "Darkest", "profile_0"),
    };

    [Fact]
    public void El_anfitrion_entra_en_su_campana_con_ventana_y_semilla_y_sin_perfil_aparte()
    {
        var a = ArgumentosDelDemonio.Construir(Real(ModoDeSala.Crear) with { EntrarEnLaCampana = true, VentanaDelJuego = "6000, 200", SemillaDelJuego = 12345 });
        Assert.Equal("anfitrion", a[0]);
        Assert.Contains("--juego-entrar", a);
        Assert.Equal("6000,200", a[a.ToList().IndexOf("--juego-ventana") + 1]);
        Assert.Equal("12345", a[a.ToList().IndexOf("--juego-semilla") + 1]);
        Assert.Equal(Path.Combine(Base, "agente", "DDCoop.Agente.dll"), a[a.ToList().IndexOf("--juego-agente") + 1]);
        Assert.DoesNotContain("--perfil", a);                 // con juego, la partida es la ranura 1 del perfil (la pone el demonio)
        Assert.DoesNotContain("--juego-carpeta", a);
        Assert.DoesNotContain("--publicar", a);
    }

    [Fact]
    public void Quien_se_une_no_entra_hasta_recibir_la_partida()
    {
        var a = ArgumentosDelDemonio.Construir(Real(ModoDeSala.Unirse));
        Assert.Equal("unirse", a[0]);
        Assert.DoesNotContain("--juego-entrar", a);
        Assert.DoesNotContain("--juego-ventana", a);
        Assert.Contains("--juego-raiz", a);
    }

    [Theory]
    [InlineData("6000")]
    [InlineData("a,b")]
    [InlineData("1,2,3")]
    public void Una_posicion_de_ventana_mal_escrita_se_dice(string ventana) =>
        Assert.Contains(ArgumentosDelDemonio.Validar(Real(ModoDeSala.Crear) with { VentanaDelJuego = ventana }), p => p.StartsWith("Posición de la ventana del juego", StringComparison.Ordinal));

    [Fact]
    public void Una_semilla_fuera_de_rango_se_dice() =>
        Assert.Contains(ArgumentosDelDemonio.Validar(Real(ModoDeSala.Crear) with { SemillaDelJuego = 0 }), p => p.Contains("semilla", StringComparison.Ordinal));
}

public class EstadoDelJuegoRealPruebas
{
    private static readonly string[] AnaAbreSuJuego =
    [
        "EVT JUEGO_LANZANDO raiz=\"C:\\lab\\raices\\P\" usuario=\"C:\\lab\\usuarios\\P\" args=\"-randomseed 12345 -skipfeflowintro -enet_mp -window_pos 6000 200\"",
        "EVT JUEGO_PROGRESO segundos=0.4 texto=\"lanzado pid=4321\"",
        "EVT JUEGO_LANZADO pid=4321 segundos=19.8 exe=90c6d3c14c3f8984276c56e283d555ff61d7e95cc5da37bfdbab06ec86280b05 compilacion=\"sin Steam, build 25463639\" perfil=\"C:\\lab\\usuarios\\P\\Documents\\Darkest\\profile_0\"",
    ];

    private static readonly string[] AnaEntraYAbreLaSala =
    [
        "EVT JUEGO_DENTRO segundos=21.3 donde=\"Reposo en rooC\"",
        "EVT SESION estado=Guardian antes=Detenida yo=J1 guardian=J1 termino=T1",
        "EVT INICIADO modo=anfitrion nombre=\"Ana\" paridad=f7984de3 exe=90c6d3c1 registro=\"C:\\x\\ana\\demonio.log\"",
        "EVT ESCUCHANDO en=127.0.0.1:50123",
    ];

    private static (EstadoDeLaSala E, VistaDeLaSala V) Aplicar(EstadoDeLaSala? e, params string[] lineas)
    {
        e ??= new EstadoDeLaSala();
        var v = e.Vista;
        foreach (var l in lineas) v = e.Aplicar(LineaEvt.Leer(l)!);
        return (e, v);
    }

    [Fact]
    public void El_anfitrion_ve_abriendo_su_juego_luego_entrando_y_luego_esperando_a_que_se_una_alguien()
    {
        var e = new EstadoDeLaSala();
        e.Arrancado("pid 77");
        var (_, v) = Aplicar(e, AnaAbreSuJuego[0]);
        Assert.Equal(EstadoDelJuego.Abriendo, v.JuegoReal);
        Assert.StartsWith("Abriendo tu juego", v.Indicador);
        Assert.Equal(ClaseDeIndicador.Esperando, v.ClaseIndicador);

        (_, v) = Aplicar(e, AnaAbreSuJuego[1..]);
        Assert.Equal(EstadoDelJuego.EnMenu, v.JuegoReal);
        Assert.Equal(4321, v.PidDelJuego);
        Assert.StartsWith("Tu juego está abierto: entrando en la campaña", v.Indicador);

        (_, v) = Aplicar(e, AnaEntraYAbreLaSala);
        Assert.Equal(EstadoDelJuego.Dentro, v.JuegoReal);
        Assert.Equal(FaseDeSala.EnSala, v.Fase);
        Assert.StartsWith("Esperando a que se una alguien", v.Indicador);
        Assert.Contains(v.Actividad, a => a.Texto.StartsWith("Abriendo tu Darkest Dungeon", StringComparison.Ordinal));
        Assert.Contains(v.Actividad, a => a.Texto == "Tu juego está abierto, con el mod dentro (20 s).");
        Assert.Contains(v.Actividad, a => a.Texto == "Tu juego ha entrado en la campaña (21 s).");
    }

    [Fact]
    public void Quien_se_une_ve_que_su_juego_carga_la_partida_del_anfitrion_y_el_pid_nuevo_al_reiniciarse()
    {
        var (e, v) = Aplicar(null, AnaAbreSuJuego.Select(l => l.Replace("4321", "5555")).ToArray());
        (_, v) = Aplicar(e,
            "EVT SESION estado=Seguidor antes=Saludando yo=J2 guardian=J1 termino=T1",
            "EVT ADMITIDO yo=J2 guardian=J1 partida=24e155ce termino=T1",
            "EVT PERFIL_CARGANDO version=1 blob=f1f1 plazo=180");
        Assert.Equal(EstadoDelJuego.CargandoPartida, v.JuegoReal);
        Assert.Equal("Recibiendo la partida del anfitrión: tu juego la está cargando…", v.Indicador);
        Assert.Contains(v.Actividad, a => a.Texto.Contains("tu juego sale de la suya y carga la del anfitrión", StringComparison.Ordinal));

        (_, v) = Aplicar(e, "EVT JUEGO_RELANZADO pid=6666 exe=90c6d3c1");
        Assert.Equal(6666, v.PidDelJuego);
        (_, v) = Aplicar(e, "EVT PERFIL_INSTALADO version=1 blob=f1f1 bytes=10 ficheros=17 carpeta=\"C:\\q\" detalle=\"17 ficheros. El juego ha entrado: Reposo.\"");
        Assert.Equal(EstadoDelJuego.Dentro, v.JuegoReal);
        Assert.False(v.CargandoPartida);
        Assert.Contains(v.Actividad, a => a.Texto == "Tu juego ya tiene la partida del anfitrión y ha entrado en ella.");
    }

    [Fact]
    public void Los_heroes_del_juego_van_por_su_grupo_con_su_rango_de_verdad_y_su_nombre()
    {
        var (_, v) = Aplicar(null, AnaAbreSuJuego.Concat(AnaEntraYAbreLaSala).Concat(
        [
            "EVT HEROES lista=\"1:crusader:Reynauld;2:highwayman:Dismas;5:leper:Baldwin;7:plague_doctor:Paracelsus;8:vestal:Junia\"",
            "EVT GRUPO heroes=2,1,8,7",
        ]).ToArray());
        Assert.True(v.HeroesDelJuego);
        Assert.Equal([2, 1, 8, 7], v.Heroes.Select(h => h.Id));               // Baldwin se queda en el pueblo
        Assert.Equal([1, 2, 3, 4], v.Heroes.Select(h => h.Rango));
        Assert.Equal(["Dismas", "Reynauld", "Junia", "Paracelsus"], v.Heroes.Select(h => h.Nombre));
        Assert.Equal("Junia (H8)", v.NombreDeHeroe("H8"));
        var plan = PlanDeReparto.Desde(v);
        Assert.Equal(4, plan.Heroes.Count);
    }

    [Fact]
    public void Lo_que_hace_el_otro_se_cuenta_con_el_nombre_real_de_su_heroe()
    {
        var (_, v) = Aplicar(null, AnaAbreSuJuego.Concat(AnaEntraYAbreLaSala).Concat(
        [
            "EVT JUGADOR_ADMITIDO jugador=J2 nombre=\"Beto\"",
            "EVT HEROES lista=\"1:crusader:Reynauld;2:highwayman:Dismas;7:plague_doctor:Paracelsus;8:vestal:Junia\"",
            "EVT GRUPO heroes=1,2,7,8",
            "EVT COMMIT seq=4 turno=6 origen=J2 accion=\"Habilidad H8 divine_grace#2 -> H1@1\" esquema=1 anonimo=1 battle=1 rules=1",
        ]).ToArray());
        // [M1] Antes «Beto (J2): Junia (H8) usa una habilidad (divine_grace) sobre Reynauld (H1)»: sin ids de heroe ni de
        // habilidad. Sin los ficheros de idioma del juego, la habilidad se dice «una habilidad».
        Assert.Contains(v.Actividad, a => a.Jugador == "J2" && a.Clase == ClaseDeActividad.Accion && a.Texto == "Beto (J2): Junia usa una habilidad sobre Reynauld");
    }

    [Fact]
    public void Una_reparacion_se_ve_como_reparando_y_al_acabar_se_dice()
    {
        var (e, v) = Aplicar(null, AnaAbreSuJuego.Concat(AnaEntraYAbreLaSala).Concat(
        [
            "EVT EXPEDICION abierta=si mision=1 modo=Normal reparto=\"H1=J1 H2=J1 H7=J2 H8=J2\" causa=\"\"",
            "EVT DESINCRONIZACION seq=3 ronda=2 punto=1 jugador=J2 clase=Azar causa=Generador linea=0 esperado=\"rules=1\" obtenido=\"rules=2\" texto=\"rules distinto\"",
            "EVT REPARACION numero=1 decision=Reparar modo=Normal seq=3",
            "EVT SINCRONIZANDO ronda=3 motivo=Reparacion seq=3 recargan=J1,J2 detalle=\"\"",
        ]).ToArray());
        Assert.Equal("Reparando: los juegos recargan la partida para volver a coincidir…", v.Indicador);
        (_, v) = Aplicar(e, "EVT REANUDADA ronda=3 seq=3");
        Assert.False(v.Sincronizando);
        Assert.Contains(v.Actividad, a => a.Texto == "Reparado: las partidas vuelven a coincidir y se sigue jugando.");
        Assert.Equal("En la mazmorra", v.Indicador);
    }

    [Fact]
    public void Si_el_juego_no_se_puede_abrir_se_dice_por_que_y_que_hacer()
    {
        var e = new EstadoDeLaSala();
        e.Arrancado("pid 77");
        var (_, v) = Aplicar(e, AnaAbreSuJuego[0],
            "EVT JUEGO_NO_LANZADO codigo=Fallo detalle=\"no lanzo el juego: la carpeta Documentos de este usuario esta fijada en «C:\\Users\\ana\\OneDrive\\Documentos» (movida a OneDrive o a otro disco)\"",
            "EVT FIN codigo=2");
        Assert.Equal(EstadoDelJuego.NoSePudo, v.JuegoReal);
        Assert.StartsWith("No se pudo abrir tu juego: tus Documentos de Windows están redirigidos", v.ProblemaDelJuego);
        Assert.Contains(v.Avisos, a => a.Nivel == AvisoDeSala.Error && a.Texto == v.ProblemaDelJuego);
        Assert.Equal("No se pudo abrir tu juego (mira la pestaña Actividad)", v.Indicador);
        Assert.Equal(ClaseDeIndicador.Problema, v.ClaseIndicador);
    }

    [Theory]
    [InlineData("no manejo este ejecutable: «x» tiene SHA-256 abc y no esta en la tabla de compilaciones", "versión que el cooperativo no conoce")]
    [InlineData("falta la plantilla «menu» en C:\\pl", "plantillas de pantalla")]
    [InlineData("no existe el agente: C:\\a\\DDCoop.Agente.dll", "falta el mod que va dentro del juego")]
    [InlineData("el agente no arranco con su gancho del hilo principal", "el mod no pudo entrar en el juego")]
    [InlineData("el juego no saco ventana en 60000 ms", "no llegó a su menú a tiempo")]
    public void Cada_fallo_al_abrir_el_juego_dice_que_corregir(string detalle, string esperado) =>
        Assert.Contains(esperado, Textos.JuegoNoLanzado("Fallo", detalle));

    [Fact]
    public void Si_los_heroes_no_se_pueden_leer_ahora_no_es_un_error_de_la_persona()
    {
        var (_, v) = Aplicar(null, "EVT JUEGO_ORDEN_FALLIDA orden=heroes codigo=NoAhora detalle=\"El juego se esta reiniciando.\"");
        Assert.DoesNotContain(v.Avisos, a => a.Nivel == AvisoDeSala.Error);
        Assert.Contains(v.Avisos, a => a.Nivel == AvisoDeSala.Info && a.Texto.Contains("nombres de los héroes", StringComparison.Ordinal));
    }

    [Fact]
    public void La_pantalla_del_juego_se_dice_en_llano()
    {
        var (_, v) = Aplicar(null, AnaAbreSuJuego.Concat(["EVT JUEGO conectado=si pantalla=Mazmorra incursion=si pulso=3"]).ToArray());
        Assert.Equal("tu juego: en la mazmorra", v.Juego);
        Assert.Equal(EstadoDelJuego.Dentro, v.JuegoReal);
    }
}

public class SesionConJuegoRealPruebas
{
    private static (SesionDeLaApp S, CanalDePrueba C) Conectada(JuegoDeLaSala juego)
    {
        var s = new SesionDeLaApp(refresco: TimeSpan.FromHours(1));
        var c = new CanalDePrueba();
        Assert.True(s.Conectar(c, new PlanDeSesion { Juego = juego }).Hecha);
        return (s, c);
    }

    [Fact]
    public void Al_entrar_el_juego_del_anfitrion_la_App_pide_los_heroes_al_juego()
    {
        var (_, c) = Conectada(JuegoDeLaSala.Real);
        c.Dar("EVT JUEGO_LANZANDO raiz=\"r\" usuario=\"u\" args=\"\"", "EVT JUEGO_LANZADO pid=1 segundos=1 exe=x compilacion=\"c\" perfil=\"p\"");
        Assert.DoesNotContain("heroes", c.Escritas);
        c.Dar("EVT JUEGO_DENTRO segundos=2 donde=\"Reposo\"");
        Assert.Single(c.Escritas, x => x == "heroes");
    }

    [Fact]
    public void Quien_se_une_los_pide_cuando_su_juego_ya_tiene_la_partida_del_anfitrion_y_al_abrirse_la_expedicion()
    {
        var (_, c) = Conectada(JuegoDeLaSala.Real);
        c.Dar("EVT JUEGO_LANZANDO raiz=\"r\" usuario=\"u\" args=\"\"", "EVT JUEGO_LANZADO pid=1 segundos=1 exe=x compilacion=\"c\" perfil=\"p\"",
            "EVT ADMITIDO yo=J2 guardian=J1 partida=p termino=T1", "EVT PERFIL_CARGANDO version=1 blob=b plazo=180");
        Assert.DoesNotContain("heroes", c.Escritas);
        c.Dar("EVT PERFIL_INSTALADO version=1 blob=b bytes=1 ficheros=1 carpeta=\"q\" detalle=\"\"");
        Assert.Single(c.Escritas, x => x == "heroes");
        c.Dar("EVT EXPEDICION abierta=si mision=1 modo=Normal reparto=\"H1=J1\" causa=\"\"", "EVT EXPEDICION abierta=si mision=1 modo=Normal reparto=\"H1=J1\" causa=\"\"");
        Assert.Equal(2, c.Escritas.Count(x => x == "heroes"));                 // una vez por apertura, no por linea
    }

    [Fact]
    public void Mientras_se_abre_el_juego_el_anfitrion_entra_y_quien_se_une_espera_en_el_menu()
    {
        // [MEDIDO 2026-10-16, primera pasada de e2e_h5b] la App de Beto decia «entrando en la campaña», que no es verdad:
        // su juego se queda en el menu hasta que le llega la partida del anfitrion.
        foreach (var (modo, entra, esperado) in new[]
                 {
                     (ModoDeSala.Crear, true, "Tu juego está abierto: entrando en la campaña…"),
                     (ModoDeSala.Unirse, false, "Tu juego está abierto (en el menú): conectando con el anfitrión…"),
                 })
        {
            var s = new SesionDeLaApp(refresco: TimeSpan.FromHours(1));
            var c = new CanalDePrueba();
            Assert.True(s.Conectar(c, new PlanDeSesion { Modo = modo, Juego = JuegoDeLaSala.Real, EntrarEnLaCampana = entra }).Hecha);
            c.Dar("EVT JUEGO_LANZANDO raiz=\"r\" usuario=\"u\" args=\"\"", "EVT JUEGO_LANZADO pid=1 segundos=1 exe=x compilacion=\"c\" perfil=\"p\"");
            Assert.Equal(esperado, s.Vista.Indicador);
        }
    }

    [Fact]
    public void Sin_juego_real_no_se_piden_heroes()
    {
        var (_, c) = Conectada(JuegoDeLaSala.SinJuego);
        c.Dar("EVT ADMITIDO yo=J2 guardian=J1 partida=p termino=T1", "EVT PERFIL_CARGANDO version=1 blob=b plazo=180",
            "EVT PERFIL_INSTALADO version=1 blob=b bytes=1 ficheros=1 carpeta=\"q\" detalle=\"\"",
            "EVT EXPEDICION abierta=si mision=1 modo=Normal reparto=\"H1=J1\" causa=\"\"");
        Assert.DoesNotContain("heroes", c.Escritas);
    }
}

public class AppConJuegoRealPruebas
{
    private static (AppCooperativa App, string Base) Nueva(string nombre)
    {
        var b = Temporal.Nueva(nombre);
        var appDir = Path.Combine(b, "app");
        Directory.CreateDirectory(appDir);
        var demonio = Path.Combine(appDir, ArgumentosDelDemonio.NombreDelEjecutable);
        File.WriteAllBytes(demonio, [0]);                                       // no se ejecuta: la App se niega antes
        var app = new AppCooperativa(new CarpetasDeLaApp(Path.Combine(b, "datos")), demonio, appDir)
        {
            Entorno = PreparacionDelJuegoPruebas.Entorno(),
        };
        app.Config.Nombre = "Ana";
        app.Config.Juego = JuegoDeLaSala.Real;
        return (app, b);
    }

    [Fact]
    public void Sin_configurar_nada_las_piezas_van_a_su_sitio_por_defecto()
    {
        var (app, b) = Nueva("h5b-app-rutas");
        using var _ = app;
        var r = app.RutasDelJuego;
        Assert.Equal(Path.Combine(b, "datos", "juego", "raiz-espejo"), r.RaizEspejo);
        Assert.Equal(Path.Combine(b, "datos", "usuario-coop"), r.Usuario);
        Assert.Equal(Path.Combine(b, "app", "plantillas"), r.Plantillas);
        Assert.Equal(Path.Combine(b, "app", "agente", "DDCoop.Agente.dll"), r.AgenteDll);
        Assert.Equal(app.Carpetas.Perfil, app.PerfilDeLaPartida);
    }

    [Fact]
    public void Los_planes_con_juego_real_llevan_sus_opciones_y_solo_el_anfitrion_entra_al_abrir()
    {
        var (app, b) = Nueva("h5b-app-planes");
        using var _ = app;
        app.Config.UsuarioDelJuego = Path.Combine(b, "lab", "usuarios", "P");
        app.Config.VentanaDelJuego = "6000,200";
        app.Config.SemillaDelJuego = 12345;
        var crear = app.PlanParaCrear("127.0.0.1", 0);
        Assert.Equal(JuegoDeLaSala.Real, crear.Juego);
        Assert.True(crear.EntrarEnLaCampana);
        Assert.Equal(Path.Combine(b, "lab", "usuarios", "P", "Documents", "Darkest", "profile_0"), crear.CarpetaPerfil);
        Assert.Equal(crear.CarpetaPerfil, app.PerfilDeLaPartida);
        Assert.Equal("6000,200", crear.VentanaDelJuego);
        Assert.Equal(12345u, crear.SemillaDelJuego);
        Assert.Empty(ArgumentosDelDemonio.Validar(crear));
        var unirse = app.PlanParaUnirse("127.0.0.1:5000");
        Assert.False(unirse.EntrarEnLaCampana);
        Assert.Contains("--juego-usuario", ArgumentosDelDemonio.Construir(unirse));
    }

    [Fact]
    public void Si_no_encuentra_el_juego_lo_dice_en_llano_y_no_lanza_nada()
    {
        var (app, _) = Nueva("h5b-app-sinjuego");
        using var a = app;
        var r = app.Crear("127.0.0.1", 0);
        Assert.False(r.Hecha);
        Assert.StartsWith("Antes de abrir el juego hay que arreglar esto: No encuentro Darkest Dungeon en este PC", r.Detalle);
        Assert.Null(app.Sesion.Canal);
        using var registro = new StreamReader(new FileStream(app.Registro.Ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
        Assert.Contains("No encuentro Darkest Dungeon", registro.ReadToEnd());
    }

    [Fact]
    public void El_anfitrion_sin_campana_importada_no_crea_la_partida_y_se_le_dice_donde_importarla()
    {
        var (app, b) = Nueva("h5b-app-sincampana");
        using var a = app;
        var juego = PreparacionDelJuegoPruebas.JuegoDePega(Path.Combine(b, "DarkestDungeon"));
        PreparacionDelJuegoPruebas.PiezasDelCooperativo(Path.Combine(b, "app"));
        app.Config.CarpetaJuego = juego;
        var r = app.Crear("127.0.0.1", 0);
        Assert.False(r.Hecha);
        Assert.StartsWith("No hay ninguna campaña en tu partida cooperativa", r.Detalle);
        Assert.Contains("pestaña Campaña", r.Detalle);
        Assert.True(File.Exists(app.RutasDelJuego.Ejecutable));                // el juego ya quedo preparado para la proxima
        Assert.Null(app.Sesion.Canal);
    }
}

public class OrdenesDelLiderH5bPruebas
{
    [Theory]
    [InlineData("FinDeCombate", "Recoger el botín", "intento botin coger")]
    [InlineData("FinDeCombate", "Dar la misión por cumplida", "intento fin")]
    [InlineData("FinDeCombate", "Retirarse de la misión", "intento retirar")]
    [InlineData("Reposo", "Recoger el botín", "intento botin coger")]
    public void Tras_un_combate_del_juego_real_el_lider_puede_coger_el_botin_o_acabar(string punto, string texto, string orden)
    {
        var o = Assert.Single(OrdenesDelLider.Para(punto), x => x.Texto == texto);
        Assert.Equal(orden, OrdenesDelLider.Componer(o, null));
    }

    [Fact]
    public void Las_opciones_de_antes_siguen_en_su_sitio()
    {
        Assert.Equal("Ir a la sala…", OrdenesDelLider.Para("Reposo")[0].Texto);
        Assert.Equal("Acampar", OrdenesDelLider.Para("Reposo")[1].Texto);
        Assert.Equal("Acampar", OrdenesDelLider.Para("FinDeCombate")[0].Texto);
    }
}

public class SuperposicionPegadaAlJuegoPruebas
{
    [Fact]
    public void Va_arriba_a_la_derecha_del_area_de_juego_aunque_este_fuera_de_la_pantalla()
    {
        var p = VentanaDeJuego.PosicionDeLaSuperposicion(new Rectangle(6000, 200, 1280, 720), new Size(460, 62));
        Assert.Equal(new Point(6000 + 1280 - 460 - VentanaDeJuego.Margen, 200 + VentanaDeJuego.Margen), p);
    }

    [Fact]
    public void Con_un_juego_estrecho_va_centrada_y_sin_juego_no_hay_posicion()
    {
        Assert.Equal(new Point(100 + (400 - 460) / 2, 50 + VentanaDeJuego.Margen), VentanaDeJuego.PosicionDeLaSuperposicion(new Rectangle(100, 50, 400, 300), new Size(460, 62)));
        Assert.Null(VentanaDeJuego.PosicionDeLaSuperposicion(null, new Size(460, 62)));
        Assert.Null(VentanaDeJuego.PosicionDeLaSuperposicion(Rectangle.Empty, new Size(460, 62)));
    }

    [Fact]
    public void Un_proceso_que_no_existe_no_tiene_area_de_juego()
    {
        Assert.Null(VentanaDeJuego.AreaDeJuego(0));
        Assert.Null(VentanaDeJuego.AreaDeJuego(-5));
        Assert.Null(VentanaDeJuego.AreaDeJuego(int.MaxValue - 3));
    }

    [Fact]
    public void La_superposicion_de_la_ventana_se_pega_al_juego_y_vuelve_a_su_sitio_sin_el()
    {
        Sta.Correr(() =>
        {
            using var s = new Superposicion();
            Assert.True(s.Seguir(new Rectangle(6000, 200, 1280, 720)));
            Assert.Equal(new Point(6000 + 1280 - s.Width - VentanaDeJuego.Margen, 212), s.Location);
            Assert.False(s.Seguir(new Rectangle(6000, 200, 1280, 720)));            // ya estaba ahi
            s.Seguir(null);
            var zona = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1280, 720);
            Assert.Equal(new Point(zona.Left + (zona.Width - s.Width) / 2, zona.Top + 8), s.Location);
        });
    }
}
