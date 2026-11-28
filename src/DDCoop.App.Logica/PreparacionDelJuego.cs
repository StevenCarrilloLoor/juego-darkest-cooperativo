using System.Text;
using DDCoop.Blobs;
using DDCoop.Juego;

namespace DDCoop.App.Logica;

/// <summary>
/// [H5b] Donde estan las piezas del juego REAL para esta App: la instalacion del jugador (solo se LEE), la RAIZ ESPEJO
/// del cooperativo (directorio de trabajo del juego: enlaces a los datos + copia del ejecutable sin Steam), el PERFIL
/// cooperativo (sera el USERPROFILE del juego; su <c>Documents\Darkest\profile_0</c> es la partida), las plantillas de
/// pantalla y el mod que va dentro del juego (el agente).
/// </summary>
/// <param name="CarpetaJuego">La carpeta de Darkest Dungeon del jugador; vacia = buscarla en Steam.</param>
/// <param name="PlantillaDeOpciones">Donde se deja la plantilla de opciones con la que se siembra el perfil.</param>
public sealed record RutasDelJuego(string CarpetaJuego, string RaizEspejo, string Usuario, string Plantillas, string AgenteDll, string PlantillaDeOpciones)
{
    public string Ejecutable => Path.Combine(RaizEspejo, Instalacion.SubEjecutable);

    /// <summary>La partida cooperativa (ranura 1 del juego).</summary>
    public string Perfil => Path.Combine(Usuario, "Documents", "Darkest", "profile_0");
}

/// <summary>Lo que <see cref="PreparacionDelJuego"/> mira de la maquina. Se puede cambiar en las pruebas (sin registro de
/// Windows, sin Steam y con un ejecutable de pega).</summary>
public sealed record EntornoDelJuego
{
    /// <summary>¿Siguen los Documentos al USERPROFILE? (B-2: si no, el juego guardaria en las partidas reales).</summary>
    public Func<(bool Sigue, string Valor)> Documentos { get; init; } = Instalacion.DocumentosSiguenAlPerfil;

    /// <summary>El nombre de la compilacion de ese ejecutable en la tabla del cooperativo, o null si no la conoce.</summary>
    public Func<string, string?> CompilacionDe { get; init; } = exe => Compilaciones.Buscar(Instalacion.Sha256(exe))?.Nombre;

    /// <summary>Busca la carpeta del juego por Steam (solo lectura), o null.</summary>
    public Func<string?> DetectarJuego { get; init; } = () => LocalizadorDeSteam.Detectar().Carpeta;

    /// <summary>Raices prohibidas (null = las de esta maquina: <see cref="CarpetasProhibidas.RaicesDeEstaMaquina"/>).</summary>
    public IReadOnlyList<string>? RaicesProhibidas { get; init; }

    public static EntornoDelJuego DeEstePc { get; } = new();
}

/// <summary>El resultado de comprobar o preparar el juego real: si se puede lanzar y, si no, QUE corregir (frases para una
/// persona, cada una con su arreglo).</summary>
public sealed record JuegoPreparado(IReadOnlyList<string> Problemas, IReadOnlyList<string> Hecho, RutasDelJuego Rutas, string Compilacion)
{
    public bool Listo => Problemas.Count == 0;

    /// <summary>Todo en un parrafo (para un aviso o el registro).</summary>
    public string Resumen
    {
        get
        {
            var s = new StringBuilder();
            if (Listo) s.Append("Tu juego está listo para el cooperativo" + (Compilacion.Length > 0 ? $" ({Compilacion})." : "."));
            else s.Append("Antes de abrir el juego hay que arreglar esto: " + string.Join(" ", Problemas));
            if (Hecho.Count > 0) s.Append(" Hecho ahora: " + string.Join(" ", Hecho));
            return s.ToString();
        }
    }
}

/// <summary>
/// [H5b] PREPARAR EL JUEGO REAL desde la App (lo de <c>docs\DISENO-APP.md</c> seccion 8): antes de que su demonio abra el
/// juego, la App comprueba que estan la raiz espejo, el perfil cooperativo, las plantillas y el agente, que el ejecutable
/// es de una compilacion que el cooperativo conoce, y que los Documentos de Windows no estan redirigidos (B-2). Con
/// <see cref="Preparar"/> crea lo que falta reutilizando <see cref="Instalacion"/> (la raiz espejo SOLO LEE la carpeta del
/// juego: enlaza sus datos y copia el ejecutable). Nunca borra ni pisa nada: lo que ya existe se deja como esta.
/// </summary>
public static class PreparacionDelJuego
{
    /// <summary>Las plantillas de pantalla que pide el lanzador del cooperativo (<c>LanzadorCooperativo.Comprobar</c>).</summary>
    public static readonly string[] PlantillasNecesarias = ["menu", "ranuras", "ranura1_ocupada", "pausa"];

    /// <summary>Solo mira (no crea nada): lo que falte sale como problema.</summary>
    public static JuegoPreparado Comprobar(RutasDelJuego rutas, EntornoDelJuego? entorno = null) => Revisar(rutas, entorno ?? EntornoDelJuego.DeEstePc, preparar: false, instalador: false);

    /// <summary>Crea lo que falte (raiz espejo desde la carpeta del juego, perfil cooperativo) y comprueba lo demas.
    /// [D5] <paramref name="desdeElInstalador"/>: lo prepara <c>Instalar.bat</c> (<see cref="InstalacionDelAmigo"/>), en cuya
    /// ventana no hay pestaña Sala ni App que vuelva a intentarlo: los arreglos se dicen para el instalador.</summary>
    public static JuegoPreparado Preparar(RutasDelJuego rutas, EntornoDelJuego? entorno = null, bool desdeElInstalador = false) =>
        Revisar(rutas, entorno ?? EntornoDelJuego.DeEstePc, preparar: true, instalador: desdeElInstalador);

    private static JuegoPreparado Revisar(RutasDelJuego r, EntornoDelJuego e, bool preparar, bool instalador)
    {
        var problemas = new List<string>();
        var hecho = new List<string>();
        var compilacion = "";

        // (1) B-2: con Documentos redirigidos, cambiar USERPROFILE no aisla y el juego guardaria en la campana REAL.
        var (sigue, valor) = e.Documentos();
        if (!sigue) problemas.Add(Textos.DocumentosRedirigidos(valor));

        // (2) La raiz espejo (y, si falta, la carpeta del juego de la que se saca).
        var raizBien = RutaValida("La carpeta del juego del cooperativo", r.RaizEspejo, e, problemas);
        if (raizBien && Directory.Exists(r.RaizEspejo))
        {
            if (!File.Exists(r.Ejecutable))
                problemas.Add($"La carpeta del juego del cooperativo «{r.RaizEspejo}» está incompleta: le falta «{Instalacion.SubEjecutable}». " +
                              (instalador
                                  ? "Muévela a otra parte (no la borres) y vuelve a hacer doble clic en Instalar.bat: la preparará de nuevo desde tu Darkest Dungeon."
                                  : "Muévela a otra parte (no la borres) y vuelve a intentarlo: la App la preparará de nuevo desde tu Darkest Dungeon."));
            else
            {
                PonerAlDiaElEjecutable(r, e, preparar, instalador, problemas, hecho);
                compilacion = Version(r.Ejecutable, e, problemas);
            }
        }
        else if (raizBien)
        {
            var juego = r.CarpetaJuego.Trim().Length > 0 ? r.CarpetaJuego.Trim() : e.DetectarJuego() ?? "";
            if (juego.Length == 0)
                problemas.Add("No encuentro Darkest Dungeon en este PC (tampoco en las bibliotecas de Steam). " + (instalador
                    ? Textos.DarLaCarpetaAlInstalador
                    : "Elige su carpeta en la pestaña Sala (la que tiene dlc\\ y _windowsnosteam\\; en Steam suele ser …\\steamapps\\common\\DarkestDungeon)."));
            else if (!File.Exists(Path.Combine(juego, Instalacion.SubEjecutable)))
                problemas.Add($"No encuentro el juego en «{juego}»: falta «{Instalacion.SubEjecutable}». " + (instalador
                    ? Textos.DarLaCarpetaAlInstalador
                    : "Elige en la pestaña Sala la carpeta de Darkest Dungeon (la que tiene dlc\\ y _windowsnosteam\\)."));
            else if (CarpetasProhibidas.EsLaMismaODentro(Completa(r.RaizEspejo), Completa(juego)))
                problemas.Add($"La carpeta del juego del cooperativo «{r.RaizEspejo}» no puede estar dentro de la de Darkest Dungeon («{juego}»): esa es de solo lectura.");
            else
            {
                compilacion = Version(Path.Combine(juego, Instalacion.SubEjecutable), e, problemas);
                if (compilacion.Length == 0) { }
                else if (!preparar) problemas.Add($"La carpeta del juego del cooperativo aún no está preparada («{r.RaizEspejo}»). La App la crea al crear o unirse a una partida con el juego real (solo lee tu Darkest Dungeon).");
                else
                {
                    try
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(Completa(r.RaizEspejo))!);
                        var (enlazadas, copiadas) = Instalacion.Localizar(juego).CrearRaizEspejo(r.RaizEspejo);
                        hecho.Add($"Carpeta del juego del cooperativo creada en «{r.RaizEspejo}» desde «{juego}» ({enlazadas} carpetas enlazadas y {copiadas.Count} copiadas; tu juego no se ha tocado).");
                    }
                    catch (Exception ex) when (ex is FalloNativo or IOException or UnauthorizedAccessException)
                    {
                        problemas.Add($"No pude preparar la carpeta del juego del cooperativo en «{r.RaizEspejo}»: {ex.Message}");
                    }
                }
            }
        }

        // (3) El perfil cooperativo (USERPROFILE del juego): carpetas y opciones a 1280x720 en ventana.
        var opciones = Path.Combine(r.Usuario, "Documents", "Darkest", "persist.options.json");
        if (RutaValida("El perfil del cooperativo", r.Usuario, e, problemas, Path.Combine(r.Usuario, "Documents", "Darkest")))
        {
            if (!preparar)
            {
                if (!File.Exists(opciones)) problemas.Add($"El perfil del cooperativo aún no está preparado («{r.Usuario}»). La App lo prepara al crear o unirse a una partida con el juego real.");
            }
            else
            {
                try
                {
                    var habia = File.Exists(opciones);
                    if (!File.Exists(r.PlantillaDeOpciones))
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(Completa(r.PlantillaDeOpciones))!);
                        File.WriteAllText(r.PlantillaDeOpciones, PreparacionCooperativa.PlantillaOpciones, new UTF8Encoding(false));
                    }

                    Instalacion.PrepararUsuario(r.Usuario, r.PlantillaDeOpciones);
                    Directory.CreateDirectory(r.Perfil);
                    if (!habia) hecho.Add($"Perfil del cooperativo preparado en «{r.Usuario}» (ventana de 1280x720, en español; aquí guarda el juego la partida cooperativa).");
                    // [Paquete] Lo que necesitan hoy las plantillas (español, 1280x720, ventana, cámara fija): si el perfil
                    // cooperativo tiene otra cosa, se corrige con copia del original y se dice.
                    hecho.AddRange(OpcionesDelCooperativo.Ajustar(opciones));
                }
                catch (Exception ex) when (ex is FalloNativo or IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
                {
                    problemas.Add($"No pude preparar el perfil del cooperativo en «{r.Usuario}»: {ex.Message}");
                }
            }

            if (!preparar && File.Exists(opciones))
                foreach (var (clave, tiene, _) in OpcionesDelCooperativo.QueNoCuadra(opciones))
                    problemas.Add(OpcionesDelCooperativo.Explicar(clave, tiene, hecho: false) + " La App lo corrige sola al crear o unirse a una partida.");
        }

        // [Paquete] Las plantillas son de la versión en ESPAÑOL: el juego tiene que traer ese idioma.
        var dondeMirar = Directory.Exists(r.RaizEspejo) ? r.RaizEspejo : r.CarpetaJuego.Trim();
        if (dondeMirar.Length > 0 && Directory.Exists(Path.Combine(dondeMirar, "localization")) && !OpcionesDelCooperativo.TieneEspanol(dondeMirar))
            problemas.Add(Textos.FaltaElEspanol(instalador)); // [D7] el arreglo de Steam, solo cuando falta

        // (4) Las plantillas de pantalla y (5) el mod que va dentro del juego: vienen DENTRO DEL PAQUETE del cooperativo,
        // en las carpetas «plantillas» y «agente» junto a la App. [M2] Se dice la carpeta exacta que falta.
        var faltan = PlantillasNecesarias.SelectMany(p => new[] { p + ".bin", p + ".json" }).Where(f => !File.Exists(Path.Combine(r.Plantillas, f))).ToList();
        if (!Directory.Exists(r.Plantillas))
            problemas.Add($"Falta la carpeta «{Path.GetFileName(Path.TrimEndingDirectorySeparator(r.Plantillas))}» de las plantillas de pantalla («{r.Plantillas}»). " + VuelveADescomprimir);
        else if (faltan.Count > 0)
            problemas.Add($"A la carpeta de plantillas de pantalla («{r.Plantillas}») le faltan ficheros: {string.Join(", ", faltan)}. " + VuelveADescomprimir);
        var carpetaDelAgente = Path.GetDirectoryName(Path.GetFullPath(r.AgenteDll)) ?? r.AgenteDll;
        if (!Directory.Exists(carpetaDelAgente))
            problemas.Add($"Falta la carpeta «{Path.GetFileName(carpetaDelAgente)}» con el mod que va dentro del juego («{carpetaDelAgente}»). " + VuelveADescomprimir);
        else if (!File.Exists(r.AgenteDll))
            problemas.Add($"A la carpeta del mod que va dentro del juego («{carpetaDelAgente}») le falta «{Path.GetFileName(r.AgenteDll)}». " + VuelveADescomprimir);
        else if (!File.Exists(r.AgenteDll[..^4] + ".runtimeconfig.json"))
            problemas.Add($"A la carpeta del mod que va dentro del juego («{carpetaDelAgente}») le falta «{Path.GetFileNameWithoutExtension(r.AgenteDll)}.runtimeconfig.json». " + VuelveADescomprimir);

        return new JuegoPreparado(problemas, hecho, r, compilacion);
    }

    /// <summary>[M2, D1] El arreglo cuando falta una pieza que viene en el paquete. [D1] Antes acababa en «y abre la App desde
    /// ahí», pero la carpeta nueva no tiene la configuracion que deja Instalar.bat (<c>app\datos\app.json</c>: sin ella la App
    /// no abre el juego) ni «Abrir el cooperativo.bat», y el acceso del escritorio sigue abriendo la carpeta vieja. El Instalar.bat
    /// de la carpeta nueva arregla las tres cosas y reutiliza la copia del juego y el perfil de antes (no se pierde nada).</summary>
    public const string VuelveADescomprimir =
        "Viene dentro del paquete del cooperativo: vuelve a descomprimir el .zip entero en una carpeta nueva (sin quitar nada) y haz doble clic en " +
        "el «Instalar.bat» de esa carpeta nueva; después abre la App con el acceso «" + InstalacionDelAmigo.NombreDelAcceso + "» del escritorio, " +
        "que pasará a abrir la carpeta nueva.";

    /// <summary>Con lo que empieza la frase de <see cref="JuegoPreparado.Hecho"/> cuando se ha puesto al dia el ejecutable.</summary>
    public const string EjecutablePuestoAlDia = "Tu Darkest Dungeon se había actualizado";

    /// <summary>[27-nov-2026; 28-nov, tambien las DLL de las carpetas copiadas] La copia de trabajo del juego COPIA el ejecutable, sus
    /// carpetas (`_windows`, `_windowsnosteam`) y los ficheros sueltos una sola vez y ENLAZA los
    /// datos: cuando Steam actualiza el juego (el 4-nov-2026, a la 26437048), los datos se ven al dia y el ejecutable y
    /// `svn_revision.txt` (el numero de version que el juego escribe en sus partidas) se quedan en los de antes. Si algo de la
    /// copia no es lo de su juego: <see cref="Comprobar"/> lo dice y <see cref="Preparar"/> lo pone al dia
    /// (<see cref="Instalacion.RenovarCopia"/>: lo viejo se aparta con otro nombre, no se borra). Asi la copia del dueno puesta al
    /// dia y la del amigo hecha de nuevo quedan iguales. Sin juego que mirar (no se dio carpeta y Steam no lo encuentra) no se
    /// compara nada.</summary>
    private static void PonerAlDiaElEjecutable(RutasDelJuego r, EntornoDelJuego e, bool preparar, bool instalador, List<string> problemas, List<string> hecho)
    {
        var juego = r.CarpetaJuego.Trim().Length > 0 ? r.CarpetaJuego.Trim() : e.DetectarJuego() ?? "";
        try
        {
            if (juego.Length == 0 || !Instalacion.CopiaVieja(r.RaizEspejo, juego)) return;
            if (!preparar)
            {
                problemas.Add($"Tu Darkest Dungeon se ha actualizado y la copia de trabajo del juego del cooperativo («{r.RaizEspejo}») tiene todavía " +
                              $"ficheros del juego de antes (el programa, los ficheros que lo acompañan o su número de versión). La App la pone al día sola al crear o unirse a una partida con el juego real (solo lee tu Darkest Dungeon; lo viejo se guarda al lado con otro nombre).");
                return;
            }

            var apartados = Instalacion.RenovarCopia(r.RaizEspejo, juego);
            hecho.Add(EjecutablePuestoAlDia + $": la copia de trabajo del juego del cooperativo («{r.RaizEspejo}») tiene ya los ficheros del juego " +
                      $"nuevo, sacados de «{juego}» (tu juego no se ha tocado)." +
                      (apartados.Count > 0 ? " Lo de antes se queda al lado: " + string.Join(", ", apartados.Select(a => "«" + a + "»")) + "." : ""));
        }
        catch (Exception ex) when (ex is FalloNativo or IOException or UnauthorizedAccessException)
        {
            problemas.Add($"Tu Darkest Dungeon se ha actualizado y no pude poner al día la copia de trabajo del juego del cooperativo («{r.RaizEspejo}»): {ex.Message}. " +
                          (instalador ? "Cierra el juego del cooperativo si está abierto y vuelve a hacer doble clic en Instalar.bat."
                                      : "Cierra el juego del cooperativo si está abierto y vuelve a intentarlo."));
        }
    }

    /// <summary>El nombre de la compilacion, o "" con su problema (version que el cooperativo no conoce).</summary>
    private static string Version(string exe, EntornoDelJuego e, List<string> problemas)
    {
        try
        {
            if (e.CompilacionDe(exe) is { } nombre) return nombre;
            problemas.Add("Tu Darkest Dungeon es de una versión que el cooperativo no conoce (" + Path.GetFileName(exe) + " de " + new FileInfo(exe).Length.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("es-ES")) +
                          " bytes). Las direcciones de memoria cambian con cada versión del juego: hace falta una versión del cooperativo hecha para la tuya, o que todos tengáis la misma versión del juego.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            problemas.Add($"No pude leer el ejecutable del juego «{exe}»: {ex.Message}");
        }

        return "";
    }

    private static bool RutaValida(string que, string ruta, EntornoDelJuego e, List<string> problemas, string? mirar = null)
    {
        if (ruta.Trim().Length == 0)
        {
            problemas.Add($"{que}: falta su carpeta.");
            return false;
        }

        if (CarpetasProhibidas.EstaProhibida(mirar ?? ruta, out var motivo, e.RaicesProhibidas))
        {
            problemas.Add($"{que} no puede estar ahí: {motivo}");
            return false;
        }

        return true;
    }

    private static string Completa(string ruta) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(ruta));
}
