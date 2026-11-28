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
            if (!SeLleva(nombre)) continue;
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

    /// <summary>
    /// [27-nov-2026] ¿Tiene la raiz espejo `raiz` un ejecutable sin Steam DISTINTO del del juego `rutaJuego`? La raiz COPIA el
    /// ejecutable una sola vez y ENLAZA los datos: cuando Steam actualiza el juego, los datos se ven al dia pero el ejecutable
    /// de la raiz se queda en la compilacion de antes (paso el 4-nov-2026 con la 26437048). Solo lee. False si falta alguno
    /// de los dos (no hay nada que comparar).
    /// </summary>
    public static bool EjecutableViejo(string raiz, string rutaJuego)
    {
        string enRaiz = Path.Combine(raiz, SubEjecutable), enJuego = Path.Combine(rutaJuego, SubEjecutable);
        if (!File.Exists(enRaiz) || !File.Exists(enJuego)) return false;
        if (new FileInfo(enRaiz).Length != new FileInfo(enJuego).Length) return true;
        return !string.Equals(Sha256(enRaiz), Sha256(enJuego), StringComparison.Ordinal);
    }

    /// <summary>
    /// [27-nov-2026] Pone al dia el ejecutable sin Steam de la raiz espejo `raiz` con el del juego `rutaJuego` (que solo se LEE):
    /// el viejo NO se borra, se APARTA renombrandolo en su misma carpeta (`Darkest.exe.&lt;build&gt;` si el cooperativo conoce su
    /// compilacion, o `Darkest.exe.&lt;12 primeros del SHA-256&gt;`; con `-&lt;fecha&gt;` detras si ese nombre ya existe), como hizo
    /// el laboratorio con sus raices. Lo demas de la raiz (enlaces, mods, `svn_revision.txt`) no se toca: eso lo pone al dia
    /// <see cref="RenovarCopia"/>, que es la que usa la App. Con el juego de la raiz abierto lanza <see cref="IOException"/>. Devuelve el nombre
    /// con que quedo apartado el viejo. Si no hay nada que renovar, lanza <see cref="FalloNativo"/>.
    /// </summary>
    public static string RenovarEjecutable(string raiz, string rutaJuego)
    {
        string enRaiz = Path.Combine(raiz, SubEjecutable), enJuego = Path.Combine(rutaJuego, SubEjecutable);
        if (!File.Exists(enJuego)) throw new FalloNativo("no encuentro el ejecutable sin Steam del juego: " + enJuego);
        if (!File.Exists(enRaiz)) throw new FalloNativo("la raiz espejo no tiene ejecutable que renovar: " + enRaiz);
        string shaViejo = Sha256(enRaiz);
        string sufijo = Compilaciones.Buscar(shaViejo)?.BuildSteam.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? shaViejo[..12];
        string apartado = enRaiz + "." + sufijo;
        if (File.Exists(apartado) || Directory.Exists(apartado))
            apartado = enRaiz + "." + sufijo + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
        if (File.Exists(apartado) || Directory.Exists(apartado)) throw new FalloNativo("ya existe " + apartado + ": no aparto el ejecutable viejo encima");

        // Con el juego de ESTA raiz abierto no se toca nada. Ojo: Windows SI deja renombrar un ejecutable en marcha (solo no
        // deja borrarlo ni escribirlo) [MEDIDO 27-nov-2026 por la revision del port, con una copia de PING.EXE viva]: sin esta
        // comprobacion se cambiaria por debajo del juego abierto. Abrirlo para escribir si falla con el juego en marcha.
        NoEstaEnMarcha(enRaiz);

        // Primero se copia el nuevo a un nombre temporal y solo entonces se aparta el viejo y se pone el nuevo en su sitio:
        // si algo falla a medias, la raiz sigue con su ejecutable de antes (se deshace lo hecho; solo se quita la copia
        // temporal, que es nuestra).
        string temporal = enRaiz + ".nuevo-" + Guid.NewGuid().ToString("N")[..8];
        try
        {
            File.Copy(enJuego, temporal, overwrite: false);
            File.Move(enRaiz, apartado);
        }
        catch
        {
            try { if (File.Exists(temporal)) File.Delete(temporal); } catch { /* la copia temporal se queda con su nombre */ }
            throw;
        }

        try { File.Move(temporal, enRaiz); }
        catch
        {
            try { File.Move(apartado, enRaiz); } catch { /* el viejo se queda apartado con su nombre: lo dice el error */ }
            try { if (File.Exists(temporal)) File.Delete(temporal); } catch { /* idem */ }
            throw;
        }

        return Path.GetFileName(apartado);
    }

    /// <summary>Lanza <see cref="IOException"/> si `ruta` no se puede abrir para escribir: el ejecutable de un juego en
    /// marcha (Windows lo tiene abierto sin compartir la escritura), o cualquier otro que lo tenga abierto asi.</summary>
    private static void NoEstaEnMarcha(string ruta)
    {
        try
        {
            using var f = new FileStream(ruta, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete);
        }
        catch (IOException e)
        {
            throw new IOException($"«{Path.GetFileName(ruta)}» esta en uso (¿el juego del cooperativo esta abierto?): {e.Message}", e);
        }
    }

    /// <summary>¿Se lleva este fichero o carpeta de la raiz del juego a una raiz espejo? (no: `app.log*` ni `respaldo-*`).</summary>
    private static bool SeLleva(string nombre) =>
        !NoLlevar.Any(p => nombre.StartsWith(p, StringComparison.OrdinalIgnoreCase)) && !nombre.StartsWith("respaldo-", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// [27-nov-2026, revision del port] Ficheros SUELTOS de la raiz del juego (los que <see cref="CrearRaizEspejo"/> COPIA) que
    /// en la raiz espejo `raiz` faltan o son distintos. La actualizacion de Steam del 4-nov-2026 cambio, ademas del ejecutable,
    /// `svn_revision.txt` [MEDIDO: 16 bytes distintos], que el juego lee y cuyo numero escribe en la cabecera de sus partidas
    /// [MEDIDO por el laboratorio: «Version: 28063» en el menu y 0x6D9F en `persist.game.json`]. Una raiz renovada solo en el
    /// ejecutable mezcla los dos (el dueno) y una nueva lleva los dos nuevos (el amigo). Solo lee; sin una de las dos, nada.
    /// </summary>
    public static IReadOnlyList<string> SueltosViejos(string raiz, string rutaJuego)
    {
        if (!Directory.Exists(raiz) || !Directory.Exists(rutaJuego)) return [];
        var viejos = new List<string>();
        foreach (string? nombre in Directory.GetFiles(rutaJuego).Select(Path.GetFileName).OrderBy(n => n, StringComparer.Ordinal))
        {
            if (nombre is null || !SeLleva(nombre)) continue;
            string enRaiz = Path.Combine(raiz, nombre), enJuego = Path.Combine(rutaJuego, nombre);
            if (Directory.Exists(enRaiz)) continue;                                         // no es un fichero: no se toca
            if (!File.Exists(enRaiz) || new FileInfo(enRaiz).Length != new FileInfo(enJuego).Length
                || !string.Equals(Sha256(enRaiz), Sha256(enJuego), StringComparison.Ordinal))
                viejos.Add(nombre);
        }

        return viejos;
    }

    /// <summary>
    /// [28-nov-2026, seguimiento del port] Ficheros de las carpetas que <see cref="CrearRaizEspejo"/> COPIA ENTERAS
    /// (<see cref="CarpetasACopiar"/>: `_windows` y `_windowsnosteam`, con las DLL que carga el juego, como `SDL2.dll` y
    /// `fmod*.dll`) que en la raiz espejo `raiz` faltan o son distintos, como rutas relativas a la raiz y en orden. El ejecutable
    /// sin Steam (<see cref="SubEjecutable"/>) no entra: lo lleva <see cref="EjecutableViejo"/>. Si Steam cambiara una DLL, una
    /// copia puesta al dia solo en el ejecutable y una hecha de nuevo no quedarian iguales. Solo lee; recorre SOLO esas carpetas
    /// (nada mas de la raiz ni del juego), no entra en enlaces (ni del juego ni de la raiz: lo que haya detras de un enlace de
    /// la raiz no se mira ni se toca) y deja fuera, como en la raiz, los `app.log*` y `respaldo-*` (un registro que cambia no es
    /// una actualizacion). Lo que la raiz tenga de mas (lo apartado, p. ej. `Darkest.exe.25463639`) no cuenta.
    /// </summary>
    public static IReadOnlyList<string> CopiadosViejos(string raiz, string rutaJuego)
    {
        var viejos = new List<string>();
        if (!Directory.Exists(raiz) || !Directory.Exists(rutaJuego)) return viejos;
        foreach (string carpeta in CarpetasACopiar) CopiadosViejos(raiz, rutaJuego, carpeta, viejos);
        return viejos;
    }

    private static void CopiadosViejos(string raiz, string rutaJuego, string relativa, List<string> viejos)
    {
        var enJuego = new DirectoryInfo(Path.Combine(rutaJuego, relativa));
        if (!enJuego.Exists || EsEnlace(enJuego)) return;
        var enRaiz = new DirectoryInfo(Path.Combine(raiz, relativa));
        if (File.Exists(enRaiz.FullName) || (enRaiz.Exists && EsEnlace(enRaiz))) return;   // un fichero o un enlace: no se sigue
        foreach (FileSystemInfo e in enJuego.EnumerateFileSystemInfos().OrderBy(e => e.Name, StringComparer.Ordinal))
        {
            if (!SeLleva(e.Name) || EsEnlace(e)) continue;
            string r = Path.Combine(relativa, e.Name);
            if (e is DirectoryInfo) { CopiadosViejos(raiz, rutaJuego, r, viejos); continue; }
            if (string.Equals(r, SubEjecutable, StringComparison.OrdinalIgnoreCase)) continue;
            var copia = new FileInfo(Path.Combine(raiz, r));
            if (Directory.Exists(copia.FullName) || (copia.Exists && EsEnlace(copia))) continue;  // no es un fichero nuestro: no se toca
            if (!copia.Exists || Distinto(copia.FullName, e.FullName)) viejos.Add(r);
        }
    }

    private static bool EsEnlace(FileSystemInfo i) => (i.Attributes & FileAttributes.ReparsePoint) != 0;

    private static bool Distinto(string a, string b) =>
        new FileInfo(a).Length != new FileInfo(b).Length || !string.Equals(Sha256(a), Sha256(b), StringComparison.Ordinal);

    /// <summary>¿Hay algo de la raiz espejo que poner al dia? (<see cref="EjecutableViejo"/>, <see cref="SueltosViejos"/> o
    /// <see cref="CopiadosViejos"/>).</summary>
    public static bool CopiaVieja(string raiz, string rutaJuego) =>
        EjecutableViejo(raiz, rutaJuego) || SueltosViejos(raiz, rutaJuego).Count > 0 || CopiadosViejos(raiz, rutaJuego).Count > 0;

    /// <summary>
    /// [27-nov-2026, revision del port] Pone al dia TODO lo que la raiz espejo copia del juego: el ejecutable
    /// (<see cref="RenovarEjecutable"/>) si es distinto, los ficheros sueltos de <see cref="SueltosViejos"/> y [28-nov-2026] los de
    /// las carpetas copiadas de <see cref="CopiadosViejos"/>. Lo de antes no se borra: se APARTA en su misma carpeta con el mismo
    /// sufijo que el ejecutable (p. ej. `svn_revision.txt.25463639`) o, si el ejecutable ya estaba al dia, con los 12 primeros de
    /// su SHA-256; lo que falta se copia. El juego solo se lee. Si el ejecutable o alguno de los ficheros que se van a cambiar
    /// esta en uso (su juego abierto), no se toca nada. Devuelve lo apartado (rutas relativas a la raiz).
    /// </summary>
    public static IReadOnlyList<string> RenovarCopia(string raiz, string rutaJuego)
    {
        var apartados = new List<string>();
        string? sufijo = null;
        var cambiar = SueltosViejos(raiz, rutaJuego).Concat(CopiadosViejos(raiz, rutaJuego)).ToList();

        // Con su juego abierto, nada: ni el ejecutable ni ninguno de los que se van a cambiar (una DLL cargada) se abre para
        // escribir. Se mira TODO antes de tocar nada, para no dejar la copia a medias.
        if (File.Exists(Path.Combine(raiz, SubEjecutable))) NoEstaEnMarcha(Path.Combine(raiz, SubEjecutable));
        foreach (string r in cambiar)
            if (File.Exists(Path.Combine(raiz, r))) NoEstaEnMarcha(Path.Combine(raiz, r));

        if (EjecutableViejo(raiz, rutaJuego))
        {
            string exe = RenovarEjecutable(raiz, rutaJuego);
            apartados.Add(Path.Combine(Path.GetDirectoryName(SubEjecutable)!, exe));
            sufijo = exe["Darkest.exe.".Length..];
        }

        foreach (string nombre in cambiar)
        {
            string enRaiz = Path.Combine(raiz, nombre), enJuego = Path.Combine(rutaJuego, nombre);
            if (!File.Exists(enRaiz))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(enRaiz)!);                  // carpeta nueva del juego: se crea
                File.Copy(enJuego, enRaiz, overwrite: false);                               // nuevo en el juego: se copia
                continue;
            }

            string suyo = sufijo ?? Sha256(enRaiz)[..12];
            string apartado = enRaiz + "." + suyo;
            if (File.Exists(apartado) || Directory.Exists(apartado))
                apartado = enRaiz + "." + suyo + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
            if (File.Exists(apartado) || Directory.Exists(apartado)) throw new FalloNativo("ya existe " + apartado + ": no aparto el fichero viejo encima");
            string temporal = enRaiz + ".nuevo-" + Guid.NewGuid().ToString("N")[..8];
            try
            {
                File.Copy(enJuego, temporal, overwrite: false);
                File.Move(enRaiz, apartado);
            }
            catch
            {
                try { if (File.Exists(temporal)) File.Delete(temporal); } catch { /* la copia temporal se queda con su nombre */ }
                throw;
            }

            try { File.Move(temporal, enRaiz); }
            catch
            {
                try { File.Move(apartado, enRaiz); } catch { /* el viejo se queda apartado con su nombre: lo dice el error */ }
                try { if (File.Exists(temporal)) File.Delete(temporal); } catch { /* idem */ }
                throw;
            }

            apartados.Add(Path.Combine(Path.GetDirectoryName(nombre) ?? "", Path.GetFileName(apartado)));
        }

        return apartados;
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
