using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace DDCoop.Juego;

/// <summary>
/// Encuentra SOLO (sin preguntar) dónde tiene un amigo instalado Darkest Dungeon: lee la ruta de Steam del registro
/// (<c>HKCU\Software\Valve\Steam\SteamPath</c> y, si no, <c>HKLM\...\Valve\Steam\InstallPath</c>), luego todas las
/// bibliotecas de Steam de <c>steamapps\libraryfolders.vdf</c>, y busca en cada una
/// <c>steamapps\common\DarkestDungeon</c>. Si no lo encuentra, se lo pide a la persona. SOLO LEE el registro y los
/// ficheros de Steam: no escribe nada, no toca la carpeta del juego.
///
/// La lógica de análisis es pura (se prueba con un .vdf y un árbol de ficheros SINTÉTICOS, nunca sobre el juego real);
/// las conveniencias que tocan el registro y el disco están aparte para poder probar sin ellas.
/// </summary>
public static partial class LocalizadorDeSteam
{
    /// <summary>Nombre de la carpeta del juego dentro de <c>steamapps\common</c>.</summary>
    public const string CarpetaJuego = "DarkestDungeon";

    /// <summary>La ruta de Steam según el registro de Windows, o null si no está. HKCU primero (la del usuario que
    /// juega), luego HKLM (la instalación de la máquina).</summary>
    public static string? SteamPathDelRegistro()
    {
        try
        {
            if (Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam")?.GetValue("SteamPath") is string hkcu && hkcu.Length > 0)
                return Normalizar(hkcu);
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or IOException or UnauthorizedAccessException) { }

        foreach (var clave in new[] { @"SOFTWARE\WOW6432Node\Valve\Steam", @"SOFTWARE\Valve\Steam" })
        {
            try
            {
                if (Registry.LocalMachine.OpenSubKey(clave)?.GetValue("InstallPath") is string hklm && hklm.Length > 0)
                    return Normalizar(hklm);
            }
            catch (Exception ex) when (ex is System.Security.SecurityException or IOException or UnauthorizedAccessException) { }
        }

        return null;
    }

    /// <summary>Las rutas de biblioteca de un <c>libraryfolders.vdf</c> (formato nuevo con bloques <c>"path"</c> y
    /// formato viejo con <c>"1" "D:\\SteamLibrary"</c>). Pura: no toca el disco.</summary>
    public static IReadOnlyList<string> BibliotecasDeVdf(string textoVdf)
    {
        var rutas = new List<string>();
        void Anadir(string r)
        {
            var n = Normalizar(r);
            if (n.Length > 0 && !rutas.Any(x => string.Equals(x, n, StringComparison.OrdinalIgnoreCase))) rutas.Add(n);
        }

        foreach (Match m in RePath().Matches(textoVdf)) Anadir(DesdeVdf(m.Groups[1].Value));
        foreach (Match m in ReLineaVieja().Matches(textoVdf)) Anadir(DesdeVdf(m.Groups[1].Value));
        return rutas;
    }

    /// <summary>Carpetas <c>DarkestDungeon</c> CANDIDATAS, en orden: la de la propia carpeta de Steam primero y luego
    /// la de cada biblioteca del .vdf. Pura: dado el texto del .vdf (o null si no hay), no toca el disco.</summary>
    public static IReadOnlyList<string> CarpetasCandidatas(string steamPath, string? textoVdf)
    {
        var bibliotecas = new List<string> { steamPath };
        if (textoVdf is not null) bibliotecas.AddRange(BibliotecasDeVdf(textoVdf));
        var candidatas = new List<string>();
        foreach (var b in bibliotecas)
        {
            if (b.Length == 0) continue;
            var dir = Path.Combine(b, "steamapps", "common", CarpetaJuego);
            if (!candidatas.Any(x => string.Equals(x, dir, StringComparison.OrdinalIgnoreCase))) candidatas.Add(dir);
        }

        return candidatas;
    }

    /// <summary>La primera carpeta candidata que cumple <paramref name="tieneJuego"/>, o null. Pura: toda la E/S la
    /// hace la función que se pasa.</summary>
    public static string? ElegirCandidata(IReadOnlyList<string> candidatas, Func<string, bool> tieneJuego) =>
        candidatas.FirstOrDefault(tieneJuego);

    /// <summary>¿Hay un Darkest Dungeon utilizable en esa carpeta? Existe y tiene el ejecutable SIN Steam (el que usa
    /// el cooperativo). Es lo que valida de verdad <see cref="Instalacion.Localizar"/>.</summary>
    public static bool TieneElJuegoSinSteam(string carpeta)
    {
        try
        {
            return Directory.Exists(carpeta) && File.Exists(Path.Combine(carpeta, Instalacion.SubEjecutable));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// Detección completa SOLO LECTURA: registro -> .vdf -> sistema de ficheros. Devuelve la carpeta del juego si la
    /// encuentra, las candidatas que miró y de dónde salió la ruta de Steam, para poder contarlo con honestidad.
    /// </summary>
    public static ResultadoDeteccion Detectar()
    {
        var steam = SteamPathDelRegistro();
        if (steam is null) return new ResultadoDeteccion(null, null, [], "No encontré Steam en el registro de Windows.");
        string? vdf = null;
        foreach (var ruta in new[] { Path.Combine(steam, "steamapps", "libraryfolders.vdf"), Path.Combine(steam, "config", "libraryfolders.vdf") })
        {
            try
            {
                if (File.Exists(ruta)) { vdf = File.ReadAllText(ruta); break; }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }

        var candidatas = CarpetasCandidatas(steam, vdf);
        var encontrada = ElegirCandidata(candidatas, TieneElJuegoSinSteam)
                         ?? ElegirCandidata(candidatas, c => { try { return Directory.Exists(c); } catch { return false; } });
        return new ResultadoDeteccion(encontrada, steam, candidatas,
            encontrada is not null ? "" : "No encontré la carpeta DarkestDungeon en ninguna biblioteca de Steam.");
    }

    private static string DesdeVdf(string ruta) => ruta.Replace(@"\\", @"\");

    private static string Normalizar(string ruta) => ruta.Replace('/', '\\').TrimEnd('\\');

    [GeneratedRegex("\"path\"\\s*\"([^\"]+)\"", RegexOptions.IgnoreCase)]
    private static partial Regex RePath();

    [GeneratedRegex("^\\s*\"\\d+\"\\s*\"([A-Za-z]:[^\"]+)\"\\s*$", RegexOptions.Multiline)]
    private static partial Regex ReLineaVieja();
}

/// <summary>El resultado de <see cref="LocalizadorDeSteam.Detectar"/>, con lo que miró (para contarlo con honestidad).</summary>
public sealed record ResultadoDeteccion(string? Carpeta, string? SteamPath, IReadOnlyList<string> Candidatas, string Motivo)
{
    public bool Encontrado => Carpeta is not null;
}
