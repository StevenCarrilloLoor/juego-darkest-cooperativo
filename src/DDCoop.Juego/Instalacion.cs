using System.Security.Cryptography;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace DDCoop.Juego;

/// <summary>
/// Localiza una instalacion de Darkest Dungeon y prepara una RAIZ ESPEJO (como lab.py raiz) y una carpeta de
/// USUARIO propia (como lab.py preparar_usuario), todo PARAMETRIZADO: ninguna ruta del dueno esta escrita en el
/// codigo. La raiz espejo es el directorio de trabajo del juego; la carpeta de usuario recibe las partidas y las
/// opciones cuando se lanza el juego con USERPROFILE cambiado (ver <see cref="ProcesoJuego"/>).
/// </summary>
public sealed partial class Instalacion
{
    /// <summary>Subcarpeta del ejecutable sin Steam (el que usa el cooperativo: no toca la nube de Steam).</summary>
    public const string SubEjecutable = @"_windowsnosteam\win64\Darkest.exe";

    // Reparto por defecto (igual que lab.py): estas carpetas se COPIAN; estas se crean VACIAS; estos prefijos de
    // nombre NO se llevan a la raiz espejo.
    public static readonly string[] CarpetasACopiar = { "_windows", "_windowsnosteam" };
    public static readonly string[] CarpetasVacias = { "mods" };
    public static readonly string[] NoLlevar = { "app.log" };

    /// <summary>Ajustes por defecto de las opciones propias del laboratorio (OPCIONES_LAB de lab.py), como
    /// fragmentos JSON. El idioma se deja el que traiga la plantilla.</summary>
    public static readonly IReadOnlyDictionary<string, string> OpcionesLaboratorio = new Dictionary<string, string>
    {
        ["fullscreen"] = "[0]", ["resolution"] = "[1280,720]", ["mute"] = "[1]",
        ["allow_analytics_and_multiplayer"] = "[0]", ["allow_bhvr_analytics"] = "[0]", ["tutorial"] = "[0]",
    };

    public string RutaJuego { get; }
    public string Ejecutable { get; }
    public int? Build { get; }
    public string ShaEjecutable { get; }

    private Instalacion(string rutaJuego, string ejecutable, int? build, string sha)
    {
        RutaJuego = rutaJuego;
        Ejecutable = ejecutable;
        Build = build;
        ShaEjecutable = sha;
    }

    /// <summary>Localiza el juego en `rutaJuego`: comprueba su ejecutable sin Steam, lee su build (del
    /// appmanifest de Steam si esta) y calcula el SHA-256 del ejecutable. Solo LEE la carpeta del juego.</summary>
    public static Instalacion Localizar(string rutaJuego)
    {
        if (!Directory.Exists(rutaJuego)) throw new FalloNativo("no existe la carpeta del juego: " + rutaJuego);
        string exe = Path.Combine(rutaJuego, SubEjecutable);
        if (!File.Exists(exe)) throw new FalloNativo("no encuentro el ejecutable sin Steam: " + exe);
        return new Instalacion(rutaJuego, exe, LeerBuild(rutaJuego), Sha256(exe));
    }

    /// <summary>SHA-256 de un fichero, en hexadecimal minuscula.</summary>
    public static string Sha256(string ruta)
    {
        using var f = File.OpenRead(ruta);
        return Convert.ToHexString(SHA256.HashData(f)).ToLowerInvariant();
    }

    /// <summary>build de Steam leido de appmanifest_262060.acf (dos niveles arriba de common\DarkestDungeon), o null.</summary>
    public static int? LeerBuild(string rutaJuego)
    {
        try
        {
            string acf = Path.GetFullPath(Path.Combine(rutaJuego, "..", "..", "appmanifest_262060.acf"));
            if (!File.Exists(acf)) return null;
            Match m = ReBuild().Match(File.ReadAllText(acf));
            return m.Success ? int.Parse(m.Groups[1].Value) : null;
        }
        catch { return null; }
    }

    [GeneratedRegex("\"buildid\"\\s+\"(\\d+)\"")]
    private static partial Regex ReBuild();

    /// <summary>
    /// Crea la raiz espejo en `destino` (debe NO existir): enlaces de directorio (mklink /J) a las carpetas de
    /// datos del juego, copia de las carpetas de <see cref="CarpetasACopiar"/>, carpetas vacias de
    /// <see cref="CarpetasVacias"/> y copia de los ficheros sueltos; no lleva lo de <see cref="NoLlevar"/> ni
    /// `respaldo-*`. Igual que lab.py cmd_raiz. Devuelve (enlazadas, copiadas).
    /// </summary>
    public (int enlazadas, List<string> copiadas) CrearRaizEspejo(string destino)
    {
        if (Directory.Exists(destino) || File.Exists(destino)) throw new FalloNativo("esa raiz ya existe: " + destino);
        Directory.CreateDirectory(destino);
        int enlazadas = 0;
        var copiadas = new List<string>();
        foreach (string? nombre in Directory.GetFileSystemEntries(RutaJuego).Select(Path.GetFileName).OrderBy(n => n, StringComparer.Ordinal))
        {
            if (nombre == null) continue;
            if (NoLlevar.Any(p => nombre.StartsWith(p, StringComparison.OrdinalIgnoreCase)) ||
                nombre.StartsWith("respaldo-", StringComparison.OrdinalIgnoreCase)) continue;
            string origen = Path.Combine(RutaJuego, nombre), dst = Path.Combine(destino, nombre);
            if (Directory.Exists(origen))
            {
                if (CarpetasVacias.Contains(nombre)) Directory.CreateDirectory(dst);
                else if (CarpetasACopiar.Contains(nombre)) { CopiarArbol(origen, dst); copiadas.Add(nombre); }
                else { EnlazarDirectorio(dst, origen); enlazadas++; }
            }
            else { File.Copy(origen, dst, overwrite: false); copiadas.Add(nombre); }
        }
        return (enlazadas, copiadas);
    }

    private static void EnlazarDirectorio(string enlace, string objetivo)
    {
        var psi = new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink /J \"{enlace}\" \"{objetivo}\"")
        {
            UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true
        };
        using var p = System.Diagnostics.Process.Start(psi)!;
        string salida = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
        p.WaitForExit();
        if (p.ExitCode != 0) throw new FalloNativo($"no pude enlazar {enlace}: {salida.Trim()}");
    }

    private static void CopiarArbol(string origen, string destino)
    {
        Directory.CreateDirectory(destino);
        foreach (string dir in Directory.GetDirectories(origen, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(dir.Replace(origen, destino));
        foreach (string f in Directory.GetFiles(origen, "*", SearchOption.AllDirectories))
            File.Copy(f, f.Replace(origen, destino), overwrite: true);
    }

    public const string ClaveCarpetasDeUsuario = @"Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders";

    /// <summary>
    /// ¿Seguiran las partidas del juego a un USERPROFILE cambiado? El juego pide a Windows la carpeta Documentos, y
    /// Windows la saca de `HKCU\...\User Shell Folders\Personal`. Si ese valor empieza por %USERPROFILE% (lo de
    /// fabrica), cambiar la variable solo para el proceso del juego lleva sus partidas al perfil cooperativo [MEDIDO
    /// en la maquina del dueno]. Si es una ruta fija (Documentos movidos a OneDrive o a otro disco), el cambio no
    /// hace nada y el juego escribiria en el `Documents\Darkest` REAL del jugador [PLAUSIBLE: mecanismo documentado
    /// de Windows; sin medir en una maquina asi]. Devuelve tambien el valor tal como esta en el registro.
    /// </summary>
    public static (bool Sigue, string Valor) DocumentosSiguenAlPerfil()
    {
        using var clave = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(ClaveCarpetasDeUsuario);
        string? valor = clave?.GetValue("Personal", null, Microsoft.Win32.RegistryValueOptions.DoNotExpandEnvironmentNames) as string;
        return (ValorSigueAlPerfil(valor), valor ?? "");
    }

    /// <summary>La regla de <see cref="DocumentosSiguenAlPerfil"/> sobre un valor dado (para probarla sin registro).</summary>
    public static bool ValorSigueAlPerfil(string? valor)
        => valor != null && valor.TrimStart().StartsWith("%USERPROFILE%", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Prepara la carpeta de usuario `rutaUsuario` (Documents\Darkest, AppData\Roaming, AppData\Local) y siembra
    /// su persist.options.json: copia de `plantillaOpciones` con los `ajustes` encima (por defecto
    /// <see cref="OpcionesLaboratorio"/>). No la pisa si ya existe. Igual que lab.py preparar_usuario. Devuelve la
    /// ruta del persist.options.json.
    /// </summary>
    public static string PrepararUsuario(string rutaUsuario, string plantillaOpciones,
        IReadOnlyDictionary<string, string>? ajustes = null)
    {
        foreach (var sub in new[] { Path.Combine("Documents", "Darkest"), Path.Combine("AppData", "Roaming"), Path.Combine("AppData", "Local") })
            Directory.CreateDirectory(Path.Combine(rutaUsuario, sub));
        string destino = Path.Combine(rutaUsuario, "Documents", "Darkest", "persist.options.json");
        if (!File.Exists(destino))
        {
            JsonNode raiz = JsonNode.Parse(File.ReadAllText(plantillaOpciones))
                ?? throw new FalloNativo("persist.options.json de plantilla vacio o invalido");
            JsonObject valores = raiz["data"]?["values"]?.AsObject()
                ?? throw new FalloNativo("la plantilla de opciones no tiene data.values");
            foreach (var (clave, fragmento) in ajustes ?? OpcionesLaboratorio)
                valores[clave] = JsonNode.Parse(fragmento);
            File.WriteAllText(destino, raiz.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        }
        return destino;
    }
}
