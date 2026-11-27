namespace DDCoop.App.Logica;

/// <summary>Un amigo simulado (solo con el juego de mentira): su propia sesion con su propio demonio, que se une a
/// la partida de esta App y juega solo los turnos de sus heroes.</summary>
public sealed class AmigoSimulado : IDisposable
{
    internal AmigoSimulado(string nombre, SesionDeLaApp sesion, RegistroDeLaApp registro)
    {
        Nombre = nombre;
        Sesion = sesion;
        Registro = registro;
        Jugador = new AutoJugador(sesion);
    }

    public string Nombre { get; }
    public SesionDeLaApp Sesion { get; }
    public AutoJugador Jugador { get; }
    internal RegistroDeLaApp Registro { get; }

    public void Dispose()
    {
        Jugador.Dispose();
        Sesion.Dispose();
        Registro.Dispose();
    }
}

/// <summary>
/// LA APP DE UNA MAQUINA, sin ventanas: sus carpetas, su configuracion, su registro de diagnostico, su sesion con su
/// demonio y (solo con el juego de mentira) los amigos simulados. La ventana (<c>DDCoop.App</c>) es una capa fina
/// encima de esto; las pruebas de punta a punta usan esto mismo con demonios de verdad.
/// </summary>
public sealed class AppCooperativa : IDisposable
{
    public static readonly string[] NombresDeAmigos = ["Beto", "Carla", "Dario"];

    private readonly List<AmigoSimulado> _amigos = new();
    private readonly object _candado = new();

    public AppCooperativa(CarpetasDeLaApp carpetas, string? rutaDelDemonio = null, string? carpetaDeLaApp = null)
    {
        Carpetas = carpetas;
        Directory.CreateDirectory(carpetas.Base);
        var habiaConfig = File.Exists(carpetas.Configuracion);
        Config = ConfiguracionDeLaApp.Cargar(carpetas.Configuracion);
        Registro = new RegistroDeLaApp(carpetas.Diagnostico);
        Sesion = new SesionDeLaApp(Registro);
        CarpetaDeLaApp = carpetaDeLaApp ?? AppContext.BaseDirectory;
        RutaDelDemonio = ArgumentosDelDemonio.LocalizarDemonio(rutaDelDemonio ?? Config.RutaDemonio, CarpetaDeLaApp);
        SinInstalar = PaqueteSinInstalar(CarpetaDeLaApp, Config);
        Registro.Anotar("info", "app", $"App en marcha. Datos: {carpetas.Base}. Demonio: {RutaDelDemonio ?? "NO ENCONTRADO"}.");
        Registro.Anotar("info", "app", (habiaConfig ? $"Configuración leída de {carpetas.Configuracion}" : $"Sin configuración ({carpetas.Configuracion} no existe): valores por defecto") +
                                       $"; juego {Config.Juego}{(Config.RaizEspejo.Trim().Length > 0 ? ", copia del juego en " + Config.RaizEspejo.Trim() : "")}.");
        if (SinInstalar is { } aviso) Registro.Anotar("aviso", "app", aviso);
    }

    /// <summary>[D1] Si esta App es la de un paquete para amigos (hay un <c>Instalar.bat</c> junto a su carpeta <c>app\</c>) que
    /// aun no se ha instalado en este PC, la frase que lo dice; si no, null. «Instalada» = su configuracion tiene la copia del
    /// juego y el perfil que deja <c>Instalar.bat</c> (no basta con que exista <c>app.json</c>: la App lo escribe al cerrarse,
    /// tambien sin instalar). Pasa al volver a descomprimir el paquete en otra carpeta y abrir la App sin su Instalar.bat.</summary>
    public string? SinInstalar { get; }

    /// <summary>[D1] Ver <see cref="SinInstalar"/>.</summary>
    public static string? PaqueteSinInstalar(string carpetaDeLaApp, ConfiguracionDeLaApp config)
    {
        var paquete = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(Path.GetFullPath(carpetaDeLaApp)));
        if (paquete is null || !File.Exists(Path.Combine(paquete, "Instalar.bat"))) return null;
        return config.RaizEspejo.Trim().Length > 0 && config.UsuarioDelJuego.Trim().Length > 0 ? null : Textos.PaqueteSinInstalar(paquete);
    }

    public CarpetasDeLaApp Carpetas { get; }
    public ConfiguracionDeLaApp Config { get; }
    public RegistroDeLaApp Registro { get; }
    public SesionDeLaApp Sesion { get; }
    public string? RutaDelDemonio { get; }

    /// <summary>Donde esta la App (de ahi salen las plantillas por defecto).</summary>
    public string CarpetaDeLaApp { get; }

    /// <summary>[H5b] Lo que se mira de la maquina al preparar el juego real (las pruebas lo cambian).</summary>
    public EntornoDelJuego Entorno { get; set; } = EntornoDelJuego.DeEstePc;

    /// <summary>[H5b] Donde estan las piezas del juego real: lo configurado o, si no, lo de por defecto (raiz espejo y
    /// perfil en la carpeta de datos, plantillas junto a la App, el agente junto al demonio).</summary>
    public RutasDelJuego RutasDelJuego
    {
        get
        {
            static string O(string configurado, string porDefecto) => configurado.Trim().Length > 0 ? configurado.Trim() : porDefecto;
            var junto = RutaDelDemonio is { } d ? Path.GetDirectoryName(Path.GetFullPath(d))! : CarpetaDeLaApp;
            return new RutasDelJuego(Config.CarpetaJuego.Trim(), O(Config.RaizEspejo, Carpetas.RaizEspejo), O(Config.UsuarioDelJuego, Carpetas.UsuarioCooperativo),
                O(Config.Plantillas, Path.Combine(CarpetaDeLaApp, "plantillas")), O(Config.AgenteDll, Path.Combine(junto, "agente", "DDCoop.Agente.dll")),
                Carpetas.PlantillaDeOpciones);
        }
    }

    /// <summary>La carpeta de la partida cooperativa (la ranura 1 del juego real: <c>&lt;perfil&gt;\Documents\Darkest\profile_0</c>).</summary>
    public string PerfilDeLaPartida => Config.UsuarioDelJuego.Trim().Length > 0 ? RutasDelJuego.Perfil : Carpetas.Perfil;

    /// <summary>[H5b] Comprueba (sin crear nada) si el juego real esta listo.</summary>
    public JuegoPreparado ComprobarJuego() => PreparacionDelJuego.Comprobar(RutasDelJuego, Entorno);

    /// <summary>[H5b] Prepara lo que falte del juego real (raiz espejo, perfil) y dice si se puede abrir.</summary>
    public JuegoPreparado PrepararJuego()
    {
        var r = PreparacionDelJuego.Preparar(RutasDelJuego, Entorno);
        foreach (var h in r.Hecho) Registro.Anotar("info", "juego", h);
        foreach (var p in r.Problemas) Registro.Anotar("aviso", "juego", p);
        if (r.Listo) Registro.Anotar("info", "juego", $"Juego real listo ({r.Compilacion}): raíz {r.Rutas.RaizEspejo}, perfil {r.Rutas.Usuario}.");
        return r;
    }

    /// <summary>[Pruebas] Vida maxima de los demonios que lance esta App (que nada quede vivo si la prueba muere).</summary>
    public double? VidaMaximaDeDemonios { get; set; }

    /// <summary>[Juego de mentira] Si no es null, esta App juega sola sus turnos (y decide como lider si se le dio
    /// politica): la demostracion sin nadie delante y las pruebas.</summary>
    public AutoJugador? AutoJuego { get; private set; }

    public IReadOnlyList<AmigoSimulado> Amigos
    {
        get
        {
            lock (_candado) return _amigos.ToArray();
        }
    }

    /// <summary>¿Hay ya una campana en la carpeta de la partida cooperativa?</summary>
    public bool HayCampanaImportada => File.Exists(Path.Combine(PerfilDeLaPartida, ImportadorDeCampana.FicheroDePartida));

    public PlanDeSesion PlanParaCrear(string ip, int puerto)
    {
        var doble = Config.Juego == JuegoDeLaSala.Doble;
        return ConElJuegoReal(new PlanDeSesion
        {
            Modo = ModoDeSala.Crear,
            Nombre = Config.Nombre,
            CarpetaDeDatos = doble ? Carpetas.DemonioDePruebas : Carpetas.Demonio,
            CarpetaPerfil = doble ? Carpetas.PerfilDePruebas : Carpetas.Perfil,
            IpEscucha = ip,
            Puerto = puerto,
            NombrePartida = Config.NombrePartida,
            MaxJugadores = Config.MaxJugadores,
            CarpetaJuego = Config.CarpetaJuego,
            EjecutableJuego = Config.EjecutableJuego,
            Juego = Config.Juego,
            PublicarAlArrancar = Config.Juego == JuegoDeLaSala.SinJuego && HayCampanaImportada,
            VidaMaxima = VidaMaximaDeDemonios,
        });
    }

    public PlanDeSesion PlanParaUnirse(string anfitrion)
    {
        var doble = Config.Juego == JuegoDeLaSala.Doble;
        return ConElJuegoReal(new PlanDeSesion
        {
            Modo = ModoDeSala.Unirse,
            Nombre = Config.Nombre,
            CarpetaDeDatos = doble ? Carpetas.DemonioDePruebas : Carpetas.Demonio,
            CarpetaPerfil = doble ? Carpetas.PerfilDePruebas : Carpetas.Perfil,
            Anfitrion = anfitrion.Trim(),
            CarpetaJuego = Config.CarpetaJuego,
            EjecutableJuego = Config.EjecutableJuego,
            Juego = Config.Juego,
            VidaMaxima = VidaMaximaDeDemonios,
        });
    }

    /// <summary>[H5b] Con el juego real, el plan lleva sus <c>--juego-*</c>: la raiz espejo, el perfil (su ranura 1 es la
    /// partida; el demonio la pone solo), las plantillas y el agente; el anfitrion ENTRA en su campana nada mas abrir
    /// el juego (quien se une entra cuando le llega la del anfitrion). La paridad usa el ejecutable de la raiz espejo.</summary>
    private PlanDeSesion ConElJuegoReal(PlanDeSesion plan)
    {
        if (plan.Juego != JuegoDeLaSala.Real) return plan;
        var r = RutasDelJuego;
        return plan with
        {
            RaizEspejo = r.RaizEspejo,
            UsuarioCooperativo = r.Usuario,
            Plantillas = r.Plantillas,
            AgenteDll = r.AgenteDll,
            CarpetaPerfil = r.Perfil,
            CarpetaJuego = "",
            EjecutableJuego = "",
            EntrarEnLaCampana = plan.Modo == ModoDeSala.Crear,
            VentanaDelJuego = Config.VentanaDelJuego.Trim(),
            SemillaDelJuego = Config.SemillaDelJuego,
        };
    }

    /// <summary>[H5b] Antes de abrir el juego real: preparar lo que falte y, si algo no se puede, decir que en llano.</summary>
    private ResultadoDeOrden? AntesDelJuegoReal(bool anfitrion)
    {
        Sesion.Nombres = NombresDelJuego.Ninguno;
        if (Config.Juego != JuegoDeLaSala.Real) return null;
        var r = PrepararJuego();
        if (!r.Listo) return ResultadoDeOrden.No("Antes de abrir el juego hay que arreglar esto: " + string.Join(" ", r.Problemas));
        if (anfitrion && !File.Exists(Path.Combine(r.Rutas.Perfil, ImportadorDeCampana.FicheroDePartida)))
            return ResultadoDeOrden.No($"No hay ninguna campaña en tu partida cooperativa («{r.Rutas.Perfil}»). Importa una copia de tu campaña en la pestaña Campaña antes de crear la partida: es la que recibirán tus amigos.");
        // [M1] Los nombres de habilidades, enemigos y objetos, de los ficheros de idioma de SU juego (por la raiz espejo,
        // que los enlaza; solo se leen) y en el idioma de su juego cooperativo. Tarda menos de un segundo, en segundo plano.
        var idioma = NombresDelJuego.IdiomaDelPerfil(r.Rutas.Usuario);
        Sesion.Nombres = NombresDelJuego.EnSegundoPlano(r.Rutas.RaizEspejo, idioma);
        Registro.Anotar("info", "juego", $"Nombres del juego: se leen de «{Path.Combine(r.Rutas.RaizEspejo, "localization")}» (y de cada dlc) en «{idioma ?? NombresDelJuego.Ingles}».");
        return null;
    }

    /// <summary>Crea la partida: comprueba el puerto (regla 3: solo mira), guarda la configuracion y lanza el demonio.</summary>
    public ResultadoDeOrden Crear(string ip, int puerto)
    {
        if (SinInstalar is { } sinInstalar) return ResultadoDeOrden.No(sinInstalar); // [D1] sin instalar no sabe donde esta el juego
        if (RutaDelDemonio is null) return ResultadoDeOrden.No("No encuentro DDCoop.Demonio.exe junto a la App: sin él no hay partida.");
        if (Puertos.ProblemaParaEscuchar(ip, puerto) is { } ocupado) return ResultadoDeOrden.No(ocupado);
        if (AntesDelJuegoReal(anfitrion: true) is { } no) return no;
        var plan = PlanParaCrear(ip, puerto);
        Directory.CreateDirectory(plan.CarpetaPerfil);
        if (puerto > 0) Config.Puerto = puerto; // el 0 (efimero) es de pruebas: no se recuerda
        GuardarConfig();
        Registro.Anotar("info", "app", $"Crear partida en {ip}:{puerto} ({plan.Juego}).");
        return Sesion.Arrancar(plan, RutaDelDemonio);
    }

    /// <summary>Se une a la partida de <paramref name="anfitrion"/> (<c>ip:puerto</c>).</summary>
    public ResultadoDeOrden Unirse(string anfitrion)
    {
        if (SinInstalar is { } sinInstalar) return ResultadoDeOrden.No(sinInstalar); // [D1] sin instalar no sabe donde esta el juego
        if (RutaDelDemonio is null) return ResultadoDeOrden.No("No encuentro DDCoop.Demonio.exe junto a la App: sin él no hay partida.");
        if (AntesDelJuegoReal(anfitrion: false) is { } no) return no;
        var plan = PlanParaUnirse(anfitrion);
        Config.UltimoAnfitrion = plan.Anfitrion;
        GuardarConfig();
        Registro.Anotar("info", "app", $"Unirse a {plan.Anfitrion} ({plan.Juego}).");
        return Sesion.Arrancar(plan, RutaDelDemonio);
    }

    /// <summary>[Juego de mentira] Esta App juega sola sus turnos (y, con <paramref name="comoLider"/>, la mazmorra).</summary>
    public void JugarSola(bool si, bool comoLider = false)
    {
        AutoJuego?.Dispose();
        AutoJuego = si ? new AutoJugador(Sesion, comoLider ? new PoliticaDelDoble() : null) : null;
    }

    /// <summary>[Juego de mentira, anfitrion] Un amigo simulado mas: su demonio se une a esta partida y juega solo.</summary>
    public ResultadoDeOrden AnadirAmigoSimulado(string? nombre = null)
    {
        if (RutaDelDemonio is null) return ResultadoDeOrden.No("No encuentro DDCoop.Demonio.exe.");
        var plan = Sesion.Plan;
        var v = Sesion.Vista;
        if (plan is not { Juego: JuegoDeLaSala.Doble, Modo: ModoDeSala.Crear } || !Sesion.EnMarcha)
            return ResultadoDeOrden.No("Los amigos simulados solo existen con el juego de mentira y siendo anfitrión.");
        if (v.Escuchando.Length == 0) return ResultadoDeOrden.No("La partida aún no está escuchando.");
        lock (_candado)
        {
            if (_amigos.Count + 1 >= plan.MaxJugadores) return ResultadoDeOrden.No("La partida ya está llena.");
            nombre ??= NombresDeAmigos.FirstOrDefault(n => _amigos.All(a => a.Nombre != n)) ?? $"Amigo{_amigos.Count + 1}";
        }

        var carpeta = Path.Combine(Carpetas.AmigosSimulados, nombre);
        var registro = new RegistroDeLaApp(Path.Combine(carpeta, "diagnostico"));
        var sesion = new SesionDeLaApp(registro);
        var r = sesion.Arrancar(new PlanDeSesion
        {
            Modo = ModoDeSala.Unirse,
            Nombre = nombre,
            CarpetaDeDatos = Path.Combine(carpeta, "demonio"),
            CarpetaPerfil = Path.Combine(carpeta, "profile_0"),
            Anfitrion = v.Escuchando,
            Juego = JuegoDeLaSala.Doble,
            HeroesDelDoble = plan.HeroesDelDoble,
            VidaMaxima = VidaMaximaDeDemonios,
        }, RutaDelDemonio);
        if (!r.Hecha)
        {
            sesion.Dispose();
            registro.Dispose();
            return r;
        }

        lock (_candado) _amigos.Add(new AmigoSimulado(nombre, sesion, registro));
        Registro.Anotar("info", "app", $"Amigo simulado {nombre} uniéndose a {v.Escuchando}.");
        return ResultadoDeOrden.Bien($"{nombre} se está uniendo.");
    }

    /// <summary>Importa una campana (copia) a la partida cooperativa. Con una partida en marcha se niega: el demonio
    /// esta usando esa carpeta.</summary>
    public ResultadoDeImportacion ImportarCampana(string origen)
    {
        if (Sesion.EnMarcha) return new ResultadoDeImportacion(false, "Sal de la partida antes de importar: el demonio está usando la carpeta de la partida.", 0, 0, "", "");
        var r = ImportadorDeCampana.Importar(origen, PerfilDeLaPartida, Carpetas.Respaldos, Carpetas.Importaciones);
        Registro.Anotar(r.Ok ? "info" : "error", "campana", r.Detalle);
        return r;
    }

    public string GuardarPaqueteDeDiagnostico()
    {
        var registros = new List<string>();
        if (Sesion.Vista.RegistroDelDemonio.Length > 0) registros.Add(Sesion.Vista.RegistroDelDemonio);
        registros.AddRange(Amigos.Select(a => a.Sesion.Vista.RegistroDelDemonio).Where(r => r.Length > 0));
        var ruta = PaqueteDeDiagnostico.Crear(Carpetas, PaqueteDeDiagnostico.DescribirEntorno(Carpetas, RutaDelDemonio), registros);
        Registro.Anotar("info", "app", "Paquete de diagnóstico: " + ruta);
        return ruta;
    }

    /// <summary>Plazo minimo para salir con el juego real: el demonio cierra su juego con WM_CLOSE y espera hasta 30 s a
    /// que se vaya (y, a mitad de un trasplante, a que acabe de relanzarse) antes de terminar.</summary>
    public static readonly TimeSpan PlazoDeSalidaConJuego = TimeSpan.FromSeconds(150);

    /// <summary>Sale de la partida: primero los amigos simulados, luego el propio demonio. Nunca mata nada.</summary>
    public async Task<bool> SalirAsync(TimeSpan? plazo = null)
    {
        var p = plazo ?? TimeSpan.FromSeconds(30);
        if (Sesion.Plan is { Juego: JuegoDeLaSala.Real } && p < PlazoDeSalidaConJuego) p = PlazoDeSalidaConJuego;
        var amigos = Amigos;
        var resultados = await Task.WhenAll(amigos.Select(a => a.Sesion.TerminarAsync(p))).ConfigureAwait(false);
        foreach (var a in amigos) a.Dispose();
        lock (_candado) _amigos.Clear();
        var propio = await Sesion.TerminarAsync(p).ConfigureAwait(false);
        return propio && resultados.All(x => x);
    }

    public void GuardarConfig()
    {
        try
        {
            Config.Guardar(Carpetas.Configuracion);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Registro.Anotar("aviso", "app", "No se pudo guardar la configuración: " + ex.Message);
        }
    }

    public void Dispose()
    {
        AutoJuego?.Dispose();
        foreach (var a in Amigos) a.Dispose();
        Sesion.Dispose();
        Registro.Dispose();
    }
}
