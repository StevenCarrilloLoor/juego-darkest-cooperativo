using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using DDCoop.Blobs;
using DDCoop.Juego;

namespace DDCoop.App.Logica;

/// <summary>Lo que se le pide a <see cref="InstalacionDelAmigo.Instalar"/> (todo opcional salvo el paquete).</summary>
public sealed record OpcionesDeInstalacion
{
    /// <summary>La carpeta del paquete descomprimido (donde estan <c>Instalar.bat</c>, <c>LEEME.txt</c> y <c>app\</c>).</summary>
    public string Paquete { get; init; } = "";

    /// <summary>La carpeta de Darkest Dungeon; vacia = buscarla en Steam (solo se lee).</summary>
    public string Juego { get; init; } = "";

    /// <summary>Donde se prepara todo lo del cooperativo; vacia = <c>%USERPROFILE%\DDCoop-Darkest</c>.</summary>
    public string Destino { get; init; } = "";

    /// <summary>La raiz espejo (vacia = <c>&lt;destino&gt;\raiz-espejo</c>).</summary>
    public string Raiz { get; init; } = "";

    /// <summary>El perfil cooperativo, USERPROFILE del juego (vacio = <c>&lt;destino&gt;\usuario-coop</c>).</summary>
    public string Usuario { get; init; } = "";

    /// <summary>Los datos de la App (vacio = <c>app\datos</c>, los de por defecto de la App: asi abrirla con doble clic vale).</summary>
    public string Datos { get; init; } = "";

    /// <summary>Dejar un acceso en el escritorio (la prueba de este PC no lo deja: no se toca el escritorio del dueno).</summary>
    public bool AccesoEnEscritorio { get; init; } = true;

    /// <summary>El escritorio (vacio = el del usuario de Windows).</summary>
    public string Escritorio { get; init; } = "";

    /// <summary>[Lanzador, 20-oct-2026] Lo llama «Cooperativo Darkest Dungeon.exe» (opcion <c>--desde-el-lanzador</c>), que ensena
    /// lo que dice en su ventana: sus frases no mandan hacer nada con <c>Instalar.bat</c>, volver a descomprimir ni
    /// «Abrir el cooperativo.bat» (eso ya lo hace el lanzador).</summary>
    public bool DesdeElLanzador { get; init; }
}

/// <summary>Lo que hizo la instalacion: si quedo lista y, si no, QUE corregir (frases para una persona).</summary>
public sealed record InformeDeInstalacion(IReadOnlyList<string> Problemas, IReadOnlyList<string> Hecho, IReadOnlyList<string> Avisos,
    string Juego, RutasDelJuego? Rutas, string Datos, string Lanzador, string Acceso)
{
    public bool Listo => Problemas.Count == 0;

    /// <summary>[Lanzador] Lo pidio el lanzador (<see cref="OpcionesDeInstalacion.DesdeElLanzador"/>): cambia el final de <see cref="InstalacionDelAmigo.Contar"/>.</summary>
    public bool DesdeElLanzador { get; init; }
}

/// <summary>
/// [Paquete, A5p] LA INSTALACION EN EL PC DE UN AMIGO, lo que hace <c>Instalar.bat</c> (por <c>DDCoop.Instalador instalar</c>):
/// comprueba que el paquete esta entero y que hay el runtime de .NET 9 de escritorio; encuentra SU Darkest Dungeon (registro
/// de Steam; solo lo LEE) y comprueba que es una version que el cooperativo conoce, que trae el espanol y que sus Documentos
/// no estan redirigidos (B-2); prepara la RAIZ ESPEJO y el PERFIL COOPERATIVO en una carpeta suya (nunca dentro de la del
/// juego) con las opciones que necesitan las plantillas de hoy (espanol, 1280x720, ventana, camara fija:
/// <see cref="OpcionesDelCooperativo"/>), reutilizando <see cref="PreparacionDelJuego"/> (lo mismo que hace la App); deja la
/// App configurada para el juego real (<c>app.json</c>, con copia del anterior) y un acceso para abrirla. NO reparte ficheros
/// del juego, NO toca el antivirus ni nada de Windows y NUNCA borra: lo que ya existe se deja y se dice.
/// </summary>
public static class InstalacionDelAmigo
{
    /// <summary>Lo que tiene que traer la carpeta <c>app\</c> del paquete (ademas de sus .dll).</summary>
    public static readonly string[] PiezasDeLaApp = ["DDCoop.App.exe", "DDCoop.App.dll", "DDCoop.Demonio.exe", "DDCoop.Demonio.dll", "DDCoop.Instalador.exe", "DDCoop.App.Logica.dll", "DDCoop.Juego.dll"];

    /// <summary>La pagina OFICIAL de Microsoft de donde se descarga el runtime (lo instala el amigo; nada se descarga solo).</summary>
    public const string PaginaDelRuntime = "https://dotnet.microsoft.com/es-es/download/dotnet/9.0";

    public const string NombreDelAcceso = "Cooperativo Darkest Dungeon";
    public const string NombreDelLanzador = "Abrir el cooperativo.bat";

    /// <summary>La frase del antivirus que pidio el dueno (va tambien en el LEEME).</summary>
    public const string AvisoAntivirus =
        "Si Windows Defender u otro antivirus avisa al abrir el juego desde la App, no lo desactives ni cambies nada: avísale a Steven.";

    /// <summary>El runtime de escritorio de .NET 9 (el que necesita la App) en este PC: su version, o null si no esta. Mira la
    /// carpeta <c>shared\Microsoft.WindowsDesktop.App\9.*</c> junto al runtime con el que corre este programa.</summary>
    public static string? RuntimeDeEscritorio()
    {
        try
        {
            var raices = new List<string>();
            var nucleo = RuntimeEnvironment.GetRuntimeDirectory();                       // ...\dotnet\shared\Microsoft.NETCore.App\9.0.x\
            var compartida = Directory.GetParent(Path.TrimEndingDirectorySeparator(nucleo))?.Parent?.FullName;
            if (compartida is not null) raices.Add(compartida);
            var pf = Environment.GetEnvironmentVariable("ProgramFiles");
            if (!string.IsNullOrEmpty(pf)) raices.Add(Path.Combine(pf, "dotnet", "shared"));
            foreach (var r in raices)
            {
                var escritorio = Path.Combine(r, "Microsoft.WindowsDesktop.App");
                if (!Directory.Exists(escritorio)) continue;
                var version = Directory.GetDirectories(escritorio, "9.*", SearchOption.TopDirectoryOnly).Select(Path.GetFileName).OfType<string>()
                    .OrderByDescending(v => Version.TryParse(v.Split('-')[0], out var x) ? x : new Version(0, 0)).FirstOrDefault();
                if (version is not null) return version;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
        }

        return null;
    }

    public static string FaltaElRuntime =>
        "Falta un programa gratuito de Microsoft que la App necesita: el «.NET Desktop Runtime 9» (versión 9, para Windows x64). " +
        $"Descárgalo de la página oficial de Microsoft, {PaginaDelRuntime} (en la columna «.NET Desktop Runtime», «Windows» → «x64», " +
        "el instalador), instálalo y vuelve a hacer doble clic en Instalar.bat.";

    /// <summary>La carpeta de trabajo por defecto: <c>%USERPROFILE%\DDCoop-Darkest</c> (fuera de Documentos, que puede estar
    /// en OneDrive y es donde el juego guarda las partidas de verdad).</summary>
    public static string DestinoPorDefecto() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "DDCoop-Darkest");

    /// <param name="runtime">Que runtime de escritorio hay (pruebas); null = mirar este PC.</param>
    /// <param name="crearAcceso">Crea el acceso directo (ruta del .lnk, programa, argumentos, carpeta); null = el de Windows.</param>
    public static InformeDeInstalacion Instalar(OpcionesDeInstalacion o, EntornoDelJuego? entorno = null, Func<string?>? runtime = null,
        Action<string, string, string, string>? crearAcceso = null)
    {
        var i = InstalarSinRetocar(o, entorno, runtime, crearAcceso);
        if (!o.DesdeElLanzador) return i;
        // [Lanzador] Las frases de arreglo que solo valen para Instalar.bat, cambiadas por las del lanzador; y fuera la linea de
        // «Abrir el cooperativo.bat» (lo abre el lanzador; el .bat se sigue dejando por si acaso, sin decirlo).
        return i with
        {
            Problemas = i.Problemas.Select(ParaElLanzador).ToList(),
            Hecho = i.Hecho.Where(h => !h.Contains(NombreDelLanzador, StringComparison.Ordinal)).Select(ParaElLanzador).ToList(),
            Avisos = i.Avisos.Select(ParaElLanzador).ToList(),
            DesdeElLanzador = true,
        };
    }

    /// <summary>[Lanzador] Lo que se dice cuando falta algo que viene en el paquete y lo instala el lanzador: no se arregla a mano.</summary>
    public const string FaltaAlgoDelPaqueteParaElLanzador = "Viene dentro del paquete del cooperativo, así que no lo arregles a mano: avísale a Steven.";

    /// <summary>[Lanzador] Cambia en una frase los arreglos que solo valen para quien abre <c>Instalar.bat</c> a mano (volver a
    /// descomprimir, darle la carpeta del juego a Instalar.bat, volver a hacer doble clic en Instalar.bat) por lo que vale con el
    /// lanzador. Se cambian por su texto exacto (las mismas constantes que los escriben), asi no se puede quedar uno a medias.</summary>
    internal static string ParaElLanzador(string texto) =>
        texto.Replace(PreparacionDelJuego.VuelveADescomprimir, FaltaAlgoDelPaqueteParaElLanzador, StringComparison.Ordinal)
            .Replace(" " + Textos.DarLaCarpetaAlInstalador, "", StringComparison.Ordinal)
            .Replace(Textos.DarLaCarpetaAlInstalador, "", StringComparison.Ordinal)
            .Replace("vuelve a hacer doble clic en Instalar.bat", $"vuelve a hacer doble clic en «{NombreDelAcceso}» del escritorio", StringComparison.Ordinal)
            .Trim();

    private static InformeDeInstalacion InstalarSinRetocar(OpcionesDeInstalacion o, EntornoDelJuego? entorno, Func<string?>? runtime,
        Action<string, string, string, string>? crearAcceso)
    {
        var e = entorno ?? EntornoDelJuego.DeEstePc;
        var problemas = new List<string>();
        var hecho = new List<string>();
        var avisos = new List<string>();
        var paquete = Path.GetFullPath(o.Paquete.Trim().Length > 0 ? o.Paquete.Trim() : ".");
        var app = Path.Combine(paquete, "app");

        // (1) El paquete entero y el runtime de escritorio.
        var faltan = PiezasDeLaApp.Where(p => !File.Exists(Path.Combine(app, p))).ToList();
        if (!Directory.Exists(app)) problemas.Add($"Falta la carpeta «app» del paquete («{app}»). " + PreparacionDelJuego.VuelveADescomprimir);
        else if (faltan.Count > 0) problemas.Add($"A la carpeta «app» del paquete («{app}») le faltan ficheros: {string.Join(", ", faltan)}. " + PreparacionDelJuego.VuelveADescomprimir);
        var version = (runtime ?? RuntimeDeEscritorio)();
        if (version is null) problemas.Add(FaltaElRuntime);
        else hecho.Add($"Programa de Microsoft que necesita la App: .NET Desktop Runtime {version}, instalado.");

        // (2) Su juego (solo se lee).
        var juego = o.Juego.Trim().Length > 0 ? o.Juego.Trim() : e.DetectarJuego() ?? "";
        if (juego.Length == 0)
            problemas.Add("No encuentro Darkest Dungeon en este PC (ni en las bibliotecas de Steam). " + Textos.DarLaCarpetaAlInstalador);
        else if (!File.Exists(Path.Combine(juego, Instalacion.SubEjecutable)))
            // [D5] Antes decia «Darkest Dungeon encontrado en …» y despues la frase de la App «Elige en la pestaña Sala…»: en la
            // ventana de Instalar.bat no hay pestaña Sala; el arreglo que sirve aqui es Instalar.bat --juego "<carpeta>".
            problemas.Add($"En «{juego}» no está Darkest Dungeon entero: falta «{Instalacion.SubEjecutable}». " + Textos.DarLaCarpetaAlInstalador +
                          " Si esa es la carpeta de tu juego, en Steam: clic derecho en Darkest Dungeon → Propiedades → Archivos instalados → «Verificar integridad de los archivos del juego».");
        else
        {
            hecho.Add($"Darkest Dungeon encontrado en «{juego}» (solo se lee: no se cambia nada del juego).");
            var dlc = Path.Combine(juego, "dlc");
            if (Directory.Exists(dlc))
            {
                var hay = Directory.GetDirectories(dlc, "*", SearchOption.TopDirectoryOnly).Select(Path.GetFileName).OfType<string>().OrderBy(x => x, StringComparer.Ordinal).ToList();
                // [Lanzador, 20-oct-2026] Con el nombre que les da SU juego («Crimson Court», «Rompescudos»…), no el de la carpeta.
                hecho.Add($"Contenido descargable instalado ({hay.Count}): {string.Join(", ", NombresDeContenidos(juego, hay))}. Para jugar juntos tenéis que tener los mismos (la App lo comprueba al unirte).");
            }

            if (Directory.Exists(Path.Combine(juego, "localization")) && !OpcionesDelCooperativo.TieneEspanol(juego))
                problemas.Add(Textos.FaltaElEspanol(desdeElInstalador: true)); // [D7] solo cuando falta; su juego de siempre no cambia
        }

        // (3) Donde va lo del cooperativo: en una carpeta suya, nunca dentro de la del juego.
        var destino = o.Destino.Trim().Length > 0 ? Path.GetFullPath(o.Destino.Trim()) : DestinoPorDefecto();
        var raiz = o.Raiz.Trim().Length > 0 ? Path.GetFullPath(o.Raiz.Trim()) : Path.Combine(destino, "raiz-espejo");
        var usuario = o.Usuario.Trim().Length > 0 ? Path.GetFullPath(o.Usuario.Trim()) : Path.Combine(destino, "usuario-coop");
        var datos = o.Datos.Trim().Length > 0 ? Path.GetFullPath(o.Datos.Trim()) : Path.Combine(app, "datos");
        if (juego.Length > 0)
            foreach (var (que, ruta) in new[] { ("La copia de trabajo del juego", raiz), ("El perfil cooperativo", usuario), ("Los datos de la App", datos) })
                if (CarpetasProhibidas.EsLaMismaODentro(Completa(ruta), Completa(juego)))
                    problemas.Add($"{que} («{ruta}») no puede ir dentro de la carpeta de Darkest Dungeon («{juego}»): esa carpeta no se toca.");

        if (problemas.Count > 0) return new InformeDeInstalacion(problemas, hecho, avisos, juego, null, datos, "", "");

        // (4) Raiz espejo y perfil: lo mismo que hace la App (comprueba version, Documentos, plantillas y agente).
        var rutas = new RutasDelJuego(juego, raiz, usuario, Path.Combine(app, "plantillas"), Path.Combine(app, "agente", "DDCoop.Agente.dll"),
            Path.Combine(datos, "juego", "persist.options.json"));
        var habiaRaiz = Directory.Exists(raiz);
        var p = PreparacionDelJuego.Preparar(rutas, e, desdeElInstalador: true); // [D5] arreglos dichos para Instalar.bat
        problemas.AddRange(p.Problemas);
        hecho.AddRange(p.Hecho);
        // [27-nov-2026] Si se puso al dia su ejecutable (Steam actualizo el juego), eso ya lo dice la frase de PreparacionDelJuego.
        if (habiaRaiz && p.Listo && !p.Hecho.Any(h => h.StartsWith(PreparacionDelJuego.EjecutablePuestoAlDia, StringComparison.Ordinal))) hecho.Add($"La copia de trabajo del juego ya estaba en «{raiz}»: se deja como está (no se pisa nada).");
        if (p.Compilacion.Length > 0) hecho.Add($"Versión del juego: {p.Compilacion} (el cooperativo la conoce).");
        if (problemas.Count > 0) return new InformeDeInstalacion(problemas, hecho, avisos, juego, rutas, datos, "", "");

        // (5) La App, configurada para el juego real (se guarda una copia del app.json de antes si lo habia).
        var carpetas = new CarpetasDeLaApp(datos);
        if (File.Exists(carpetas.Configuracion))
        {
            var copia = carpetas.Configuracion + ".antes-de-instalar-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            File.Copy(carpetas.Configuracion, copia, overwrite: false);
            hecho.Add($"Configuración anterior de la App guardada en «{copia}».");
        }

        var config = ConfiguracionDeLaApp.Cargar(carpetas.Configuracion);
        config.Juego = JuegoDeLaSala.Real;
        config.CarpetaJuego = juego;
        config.RaizEspejo = raiz;
        config.UsuarioDelJuego = usuario;
        config.Guardar(carpetas.Configuracion);
        hecho.Add($"La App queda lista para abrir tu juego (configuración en «{carpetas.Configuracion}»).");

        // (6) Un acceso para abrir la App: un .bat en la carpeta del paquete y, si se pide, uno en el escritorio.
        var exe = Path.Combine(app, "DDCoop.App.exe");
        var argumentos = o.Datos.Trim().Length > 0 ? $"--datos \"{datos}\"" : "";
        var lanzador = Path.Combine(paquete, NombreDelLanzador);
        File.WriteAllText(lanzador,
            "@echo off\r\nrem Abre la App del cooperativo de Darkest Dungeon (la deja preparada Instalar.bat).\r\n" +
            $"start \"\" \"%~dp0app\\DDCoop.App.exe\"{(argumentos.Length > 0 ? " " + argumentos : "")}\r\n", new UTF8Encoding(false));
        hecho.Add($"Para abrir la App: doble clic en «{NombreDelLanzador}» (en «{paquete}»).");
        var acceso = "";
        if (o.AccesoEnEscritorio)
        {
            var escritorio = o.Escritorio.Trim().Length > 0 ? o.Escritorio.Trim() : Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            acceso = Path.Combine(escritorio, NombreDelAcceso + ".lnk");
            try
            {
                (crearAcceso ?? CrearAccesoDeWindows)(acceso, exe, argumentos, app);
                hecho.Add($"Acceso «{NombreDelAcceso}» en tu escritorio.");
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                avisos.Add($"No pude dejar el acceso en el escritorio ({ex.Message}). Usa «{NombreDelLanzador}» de la carpeta del cooperativo.");
                acceso = "";
            }
        }

        avisos.Add(AvisoAntivirus);
        return new InformeDeInstalacion(problemas, hecho, avisos, juego, rutas, datos, lanzador, acceso);
    }

    /// <summary>[Lanzador, 20-oct-2026] El nombre de cada DLC instalado tal como lo ensena el juego (en espanol, el idioma del
    /// cooperativo; si no, en ingles), leido de SUS ficheros de idioma (<see cref="NombresDelJuego.NombresDeContenidos"/>, solo
    /// lectura). Uno que el juego no nombra sale como «otro contenido («carpeta»)», sin inventarle nombre.</summary>
    public static IReadOnlyList<string> NombresDeContenidos(string juego, IReadOnlyList<string> carpetas)
    {
        var nombres = NombresDelJuego.NombresDeContenidos(juego, "spanish");
        return carpetas.Select(c => nombres.TryGetValue(NombresDelJuego.ClaveDeContenido(c), out var n) ? n : $"otro contenido («{c}»)").ToList();
    }

    /// <summary>Un acceso directo de Windows (.lnk) con el objeto WScript.Shell del propio Windows.</summary>
    public static void CrearAccesoDeWindows(string lnk, string programa, string argumentos, string carpeta)
    {
        var tipo = Type.GetTypeFromProgID("WScript.Shell") ?? throw new InvalidOperationException("Windows no tiene WScript.Shell");
        dynamic shell = Activator.CreateInstance(tipo) ?? throw new InvalidOperationException("no se pudo crear WScript.Shell");
        try
        {
            dynamic acceso = shell.CreateShortcut(lnk);
            acceso.TargetPath = programa;
            acceso.Arguments = argumentos;
            acceso.WorkingDirectory = carpeta;
            acceso.Description = "Abre la App del cooperativo de Darkest Dungeon";
            acceso.Save();
            Marshal.FinalReleaseComObject(acceso);
        }
        finally
        {
            Marshal.FinalReleaseComObject(shell);
        }
    }

    /// <summary>El informe para una persona (lo que imprime el instalador).</summary>
    public static string Contar(InformeDeInstalacion i)
    {
        var s = new StringBuilder();
        foreach (var h in i.Hecho) s.AppendLine("  · " + h);
        if (!i.Listo)
        {
            s.AppendLine();
            s.AppendLine("NO SE HA PODIDO TERMINAR. Esto es lo que hay que arreglar:");
            foreach (var p in i.Problemas) s.AppendLine("  ✗ " + p);
            // [Lanzador] Con el lanzador, que hacer despues lo dice su ventana (mandarle a Steven su registro): aqui no se repite.
            if (!i.DesdeElLanzador)
            {
                s.AppendLine();
                s.AppendLine("Cuando lo arregles, vuelve a hacer doble clic en Instalar.bat (lo que ya está hecho no se repite ni se borra).");
            }
        }
        else if (i.DesdeElLanzador)
        {
            s.AppendLine();
            s.AppendLine($"LISTO. Ahora se abre la App del cooperativo; las próximas veces, doble clic en «{NombreDelAcceso}» del escritorio. " +
                         "En la pestaña Sala, únete a la partida de tu amigo con la dirección o el código que te pase.");
        }
        else
        {
            s.AppendLine();
            s.AppendLine("LISTO. " + (i.Acceso.Length > 0 ? $"Para jugar: doble clic en «{NombreDelAcceso}» de tu escritorio" : $"Para jugar: doble clic en «{NombreDelLanzador}»") +
                         " y, en la pestaña Sala, únete a la partida de tu amigo con la dirección o el código que te pase.");
        }

        foreach (var a in i.Avisos)
        {
            s.AppendLine();
            s.AppendLine(a);
        }

        return s.ToString();
    }

    private static string Completa(string ruta) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(ruta));
}
