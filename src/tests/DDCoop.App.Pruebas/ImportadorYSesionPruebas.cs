using DDCoop.App.Logica;

namespace DDCoop.App.Pruebas;

public class ImportadorPruebas
{
    /// <summary>Un «userdata» de Steam DE PEGA con una partida de laboratorio copiada (tests\datos, ruinas-3-salas).</summary>
    internal static (string Userdata, string Ranura) SteamDePega(string carpeta)
    {
        var userdata = Path.Combine(carpeta, "Steam", "userdata");
        var ranura = Path.Combine(userdata, "999", ImportadorDeCampana.IdDelJuego, "remote", "profile_3");
        Directory.CreateDirectory(ranura);
        foreach (var f in Directory.GetFiles(DatosDePruebas.Perfil(typeof(ImportadorPruebas).Assembly, "ruinas-3-salas")))
            File.Copy(f, Path.Combine(ranura, Path.GetFileName(f)));
        Directory.CreateDirectory(Path.Combine(userdata, "999", ImportadorDeCampana.IdDelJuego, "remote", "profile_5")); // vacia: sin partida
        Directory.CreateDirectory(Path.Combine(userdata, "123", "570", "remote", "profile_0"));                          // otro juego
        return (userdata, ranura);
    }

    [Fact]
    public void Busca_las_ranuras_de_Darkest_y_nada_mas()
    {
        var (userdata, ranura) = SteamDePega(Temporal.Nueva("buscar"));
        var encontradas = ImportadorDeCampana.Buscar(userdata);
        Assert.Equal(["profile_3", "profile_5"], encontradas.Select(c => c.Ranura));
        Assert.True(encontradas[0].TienePartida);
        Assert.False(encontradas[1].TienePartida);
        Assert.Equal(ranura, encontradas[0].Ruta);
        Assert.Equal("999", encontradas[0].Cuenta);
        Assert.Empty(ImportadorDeCampana.Buscar(Path.Combine(userdata, "no-existe")));
    }

    [Fact]
    public void Importa_una_copia_exacta_aparta_lo_que_habia_y_no_toca_el_origen()
    {
        var carpeta = Temporal.Nueva("importar");
        var (_, ranura) = SteamDePega(carpeta);
        var antes = ImportadorDeCampana.Huellas(ranura);
        var fechas = Directory.GetFiles(ranura).ToDictionary(f => f, File.GetLastWriteTimeUtc);
        var carpetas = new CarpetasDeLaApp(Path.Combine(carpeta, "app"));
        Directory.CreateDirectory(carpetas.Perfil);
        File.WriteAllText(Path.Combine(carpetas.Perfil, "persist.game.json"), "lo de antes");

        var r = ImportadorDeCampana.Importar(ranura, carpetas.Perfil, carpetas.Respaldos, carpetas.Importaciones);

        Assert.True(r.Ok, r.Detalle);
        Assert.Equal(antes.Count, r.Ficheros);
        Assert.Equal(antes, ImportadorDeCampana.Huellas(carpetas.Perfil));      // copia exacta, fichero a fichero
        Assert.Equal(antes, ImportadorDeCampana.Huellas(ranura));               // el origen no ha cambiado
        Assert.All(fechas, p => Assert.Equal(p.Value, File.GetLastWriteTimeUtc(p.Key)));
        Assert.Equal("lo de antes", File.ReadAllText(Path.Combine(r.Respaldo, "persist.game.json"))); // apartado, no borrado
        Assert.True(File.Exists(r.Recibo));
        Assert.False(CarpetasDeAdentro(carpetas.Perfil, r.Recibo));               // el recibo no va dentro de la partida
        Assert.Contains("no se ha tocado", r.Detalle);
    }

    private static bool CarpetasDeAdentro(string carpeta, string fichero) =>
        Path.GetFullPath(fichero).StartsWith(Path.GetFullPath(carpeta) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    [Fact]
    public void Nunca_importa_hacia_una_carpeta_prohibida_ni_desde_algo_que_no_es_campana()
    {
        var carpeta = Temporal.Nueva("importar-no");
        var (userdata, ranura) = SteamDePega(carpeta);
        var app = new CarpetasDeLaApp(Path.Combine(carpeta, "app"));
        var haciaSteam = ImportadorDeCampana.Importar(ranura, Path.Combine(userdata, "999", "262060", "remote", "profile_9"), app.Respaldos, app.Importaciones);
        Assert.False(haciaSteam.Ok);
        Assert.Contains("partidas de Steam", haciaSteam.Detalle);
        Assert.False(Directory.Exists(Path.Combine(userdata, "999", "262060", "remote", "profile_9")));

        var haciaElJuego = ImportadorDeCampana.Importar(ranura, Path.Combine(carpeta, "steamapps", "common", "DarkestDungeon", "x"), app.Respaldos, app.Importaciones);
        Assert.False(haciaElJuego.Ok);

        var sinPartida = ImportadorDeCampana.Importar(Path.Combine(userdata, "999", "262060", "remote", "profile_5"), app.Perfil, app.Respaldos, app.Importaciones);
        Assert.False(sinPartida.Ok);
        Assert.Contains("no parece una campaña", sinPartida.Detalle);

        var dentro = ImportadorDeCampana.Importar(ranura, Path.Combine(ranura, "sub"), app.Respaldos, app.Importaciones);
        Assert.False(dentro.Ok);
    }

    [Fact]
    public void La_App_no_importa_con_una_partida_en_marcha()
    {
        var carpeta = Temporal.Nueva("importar-en-marcha");
        var (_, ranura) = SteamDePega(carpeta);
        using var app = new AppCooperativa(new CarpetasDeLaApp(Path.Combine(carpeta, "app")), carpetaDeLaApp: AppContext.BaseDirectory);
        var canal = new CanalDePrueba();
        app.Sesion.Conectar(canal);
        var r = app.ImportarCampana(ranura);
        Assert.False(r.Ok);
        Assert.Contains("Sal de la partida", r.Detalle);
        Assert.False(app.HayCampanaImportada);
    }
}

public class SesionDeLaAppPruebas
{
    private static (SesionDeLaApp Sesion, CanalDePrueba Canal) Conectada(params string[][] lineas)
    {
        var s = new SesionDeLaApp(refresco: TimeSpan.FromHours(1));
        var c = new CanalDePrueba();
        Assert.True(s.Conectar(c, new PlanDeSesion { Juego = JuegoDeLaSala.Doble }).Hecha);
        foreach (var bloque in lineas) c.Dar(bloque);
        return (s, c);
    }

    [Fact]
    public void Las_ordenes_del_anfitrion_salen_tal_cual_por_la_consola()
    {
        var (s, c) = Conectada(Grabado.AnaAnfitrion);
        var plan = PlanDeReparto.Desde(s.Vista);
        plan.RepartirEquitativo();
        Assert.True(s.FijarReparto(plan).Hecha);
        Assert.True(s.FijarLider("J2").Hecha);
        Assert.True(s.FijarLider("").Hecha);
        Assert.False(s.AbrirExpedicion().Hecha); // ya esta abierta
        Assert.True(s.CerrarExpedicion().Hecha);
        Assert.True(s.DarOrdenDeLider(OrdenesDelLider.Para("Reposo")[0], "rooSALA1").Hecha);
        Assert.Contains("reparto J1=1,2 J2=7,8", c.Escritas);
        Assert.Contains("lider J2", c.Escritas);
        Assert.Contains("lider 0", c.Escritas);
        Assert.Contains("expedicion cerrar", c.Escritas);
        Assert.Contains("intento ir rooSALA1", c.Escritas);
        Assert.Contains("estado", c.Escritas); // pedido al saber donde escucha
    }

    [Fact]
    public void Lo_que_no_le_toca_a_quien_se_une_lo_dice_y_no_lo_manda()
    {
        var (s, c) = Conectada(Grabado.BetoUnirse);
        var antes = c.Escritas.Count(x => x != "estado");
        Assert.Contains("Solo el anfitrión", s.FijarReparto(PlanDeReparto.Desde(s.Vista)).Detalle);
        Assert.Contains("Solo el anfitrión", s.FijarLider("J2").Detalle);
        Assert.Contains("Solo el anfitrión", s.AbrirExpedicion().Detalle);
        Assert.Contains("no te toca decidir como líder", s.DarOrdenDeLider(OrdenesDelLider.Para("Reposo")[1]).Detalle);
        Assert.True(s.JugarTurnoDelDoble().Hecha); // le toca su H7
        Assert.Equal(antes + 1, c.Escritas.Count(x => x != "estado"));
        Assert.Equal("doble jugar", c.Escritas.Last(x => x != "estado"));
    }

    [Fact]
    public void Sin_reparto_no_se_abre_la_expedicion()
    {
        var (s, _) = Conectada(Grabado.AnaAnfitrion.Take(16).ToArray());
        Assert.Contains("Reparte los héroes", s.AbrirExpedicion().Detalle);
    }

    // [H5b] Antes (H5a) esta prueba fijaba la NEGATIVA a lanzar el juego real («H5b» en el detalle). El encargo de H5b
    // quita esa negativa: ahora lo que impide lanzarlo es un plan incompleto, dicho en llano. Original en
    // respaldos\h5b-20261016\src\tests\DDCoop.App.Pruebas\ImportadorYSesionPruebas.cs.
    [Fact]
    public void El_juego_real_sin_raiz_ni_perfil_no_se_lanza_y_dice_que_falta()
    {
        var s = new SesionDeLaApp();
        var r = s.Arrancar(new PlanDeSesion { Juego = JuegoDeLaSala.Real, Nombre = "Ana", CarpetaDeDatos = Path.GetTempPath() }, "no-se-lanza.exe");
        Assert.False(r.Hecha);
        Assert.Contains("falta la raíz espejo", r.Detalle);
        Assert.Contains("falta el perfil de usuario cooperativo", r.Detalle);
        Assert.Null(s.Canal);
    }

    [Fact]
    public void Un_plan_malo_no_lanza_nada()
    {
        var s = new SesionDeLaApp();
        var r = s.Arrancar(new PlanDeSesion { Modo = ModoDeSala.Unirse, Nombre = "", CarpetaDeDatos = Path.GetTempPath(), Anfitrion = "x" }, "no-se-lanza.exe");
        Assert.False(r.Hecha);
        Assert.Contains("Pon tu nombre", r.Detalle);
        Assert.Null(s.Canal);
    }

    [Fact]
    public async Task Errores_del_demonio_fin_y_espera()
    {
        var (s, c) = Conectada(Grabado.BetoUnirse);
        c.DarError("AVISO paridad ESCANER algo raro");
        Assert.Contains(s.Vista.Avisos, a => a.Nivel == AvisoDeSala.Aviso && a.Texto.Contains("ESCANER"));
        var espera = s.EsperarAsync(v => v.Fase == FaseDeSala.Terminado, TimeSpan.FromSeconds(5), "fin");
        c.Dar("EVT FIN codigo=0");
        Assert.Equal(0, (await espera).CodigoDeSalida);
        Assert.Equal(Grabado.BetoUnirse.Length + 1, s.NumeroDeLineas);
        Assert.Single(s.Errores());
        var l = await s.EsperarLineaAsync(x => x.Codigo == "ADMITIDO", TimeSpan.FromSeconds(1), "ADMITIDO");
        Assert.Equal("J2", l["yo"]);
        await Assert.ThrowsAsync<TimeoutException>(() => s.EsperarAsync(v => v.Fase == FaseDeSala.Rechazado, TimeSpan.FromMilliseconds(50)));
    }

    [Fact]
    public void El_jugador_automatico_juega_cada_turno_suyo_una_vez_y_lidera_si_se_le_pide()
    {
        var (s, c) = Conectada();
        using var auto = new AutoJugador(s, new PoliticaDelDoble());
        c.Dar(Grabado.AnaAnfitrion);                                   // TURNO_LIDER turno=1 Reposo mio=si
        c.Dar("EVT TURNO_LIDER turno=1 lider=J1 punto=Reposo seq=0 mio=si"); // repetido: no se decide dos veces
        c.Dar("EVT TURNO turno=2 actor=H1 dueno=J1 seq=1 mio=si", "EVT TURNO turno=3 actor=H7 dueno=J2 seq=2 mio=no");
        Assert.Equal(["intento ir rooSALA1", "doble jugar"], c.Escritas.Where(x => x != "estado"));
        Assert.Equal(1, auto.TurnosJugados);
        Assert.Equal(["H1"], auto.Heroes);
    }
}
