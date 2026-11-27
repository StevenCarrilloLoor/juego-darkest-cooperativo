using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using DDCoop.Blobs;

namespace DDCoop.App.Logica;

/// <summary>Una ranura de campana de Steam encontrada (solo se ha mirado el listado de ficheros).</summary>
public sealed record CampanaEncontrada(string Cuenta, string Ranura, string Ruta, int Ficheros, long Bytes, DateTime UltimoCambio, bool TienePartida)
{
    public string Etiqueta => $"{Ranura} (cuenta {Cuenta}) · {Ficheros} ficheros · {Bytes / 1024} KB · {UltimoCambio:yyyy-MM-dd HH:mm}" + (TienePartida ? "" : " · SIN partida");
}

public sealed record ResultadoDeImportacion(bool Ok, string Detalle, int Ficheros, long Bytes, string Respaldo, string Recibo);

/// <summary>
/// IMPORTAR una campana a la partida cooperativa, SIEMPRE COMO COPIA (ARQUITECTURA-v2 3.1 (c)): la campana de Steam
/// (<c>userdata\&lt;cuenta&gt;\262060\remote\profile_N</c>) solo se LEE; se copia a la carpeta de la partida
/// cooperativa (que nunca puede ser una carpeta prohibida); lo que hubiera en el destino se APARTA a los respaldos
/// (nunca se borra); cada fichero copiado se comprueba por SHA-256; y se comprueba que el origen no ha cambiado
/// mientras tanto (si el juego o Steam lo tocan a mitad, la copia se aparta y se dice). Nada vuelve a la campana
/// real: eso seria una EXPORTACION explicita del dueno, con respaldo, que no esta hecha (no es de H5a).
/// </summary>
public static class ImportadorDeCampana
{
    public const string FicheroDePartida = "persist.game.json";
    public const string IdDelJuego = "262060";

    /// <summary>La carpeta <c>userdata</c> de Steam de esta maquina (del registro de Windows), o null. Solo la
    /// localiza: no lee nada de dentro.</summary>
    public static string? CarpetaUserdataDeSteam()
    {
        try
        {
            using var clave = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
            if (clave?.GetValue("SteamPath") is string steam)
            {
                var userdata = Path.Combine(steam.Replace('/', Path.DirectorySeparatorChar), "userdata");
                if (Directory.Exists(userdata)) return Path.GetFullPath(userdata);
            }
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or IOException or UnauthorizedAccessException)
        {
        }

        var porDefecto = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam", "userdata");
        return Directory.Exists(porDefecto) ? porDefecto : null;
    }

    /// <summary>Las ranuras <c>profile_N</c> de Darkest Dungeon bajo una carpeta <c>userdata</c>. Solo mira nombres,
    /// tamanos y fechas (no abre ningun fichero).</summary>
    public static IReadOnlyList<CampanaEncontrada> Buscar(string carpetaUserdata)
    {
        var lista = new List<CampanaEncontrada>();
        if (!Directory.Exists(carpetaUserdata)) return lista;
        foreach (var cuenta in SinFallos(() => Directory.GetDirectories(carpetaUserdata)))
        {
            var remoto = Path.Combine(cuenta, IdDelJuego, "remote");
            if (!Directory.Exists(remoto)) continue;
            foreach (var perfil in SinFallos(() => Directory.GetDirectories(remoto, "profile_*")).OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
            {
                var ficheros = SinFallos(() => new DirectoryInfo(perfil).GetFiles("*", SearchOption.AllDirectories));
                lista.Add(new CampanaEncontrada(Path.GetFileName(cuenta), Path.GetFileName(perfil), perfil, ficheros.Length, ficheros.Sum(f => f.Length),
                    ficheros.Length > 0 ? ficheros.Max(f => f.LastWriteTime) : Directory.GetLastWriteTime(perfil),
                    File.Exists(Path.Combine(perfil, FicheroDePartida))));
            }
        }

        return lista;
    }

    /// <summary>
    /// Copia <paramref name="origen"/> (una carpeta profile_N) en <paramref name="destino"/>. Lo que hubiera en el destino
    /// se mueve a <paramref name="carpetaRespaldos"/>; el recibo (JSON con cada fichero y su SHA-256) va a
    /// <paramref name="carpetaRecibos"/>, nunca dentro de la partida (el anfitrion publica la carpeta entera).
    /// </summary>
    public static ResultadoDeImportacion Importar(string origen, string destino, string carpetaRespaldos, string carpetaRecibos,
        IReadOnlyList<string>? raicesProhibidas = null, Func<DateTimeOffset>? reloj = null)
    {
        var ahora = (reloj ?? (() => DateTimeOffset.Now))();
        var marca = ahora.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        string o, d;
        try
        {
            o = Path.GetFullPath(origen);
            d = Path.GetFullPath(destino);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return Mal("Ruta no válida: " + ex.Message);
        }

        if (!Directory.Exists(o)) return Mal($"No existe la campaña de origen «{o}».");
        if (!File.Exists(Path.Combine(o, FicheroDePartida))) return Mal($"«{o}» no parece una campaña de Darkest Dungeon (falta {FicheroDePartida}).");
        if (CarpetasProhibidas.EstaProhibida(d, out var motivo, raicesProhibidas)) return Mal("Destino no permitido: " + motivo);
        foreach (var c in new[] { carpetaRespaldos, carpetaRecibos })
            if (CarpetasProhibidas.EstaProhibida(c, out motivo, raicesProhibidas)) return Mal("Carpeta no permitida: " + motivo);
        if (CarpetasProhibidas.EsLaMismaODentro(d, o) || CarpetasProhibidas.EsLaMismaODentro(o, d))
            return Mal("El destino y el origen no pueden estar uno dentro del otro.");

        // 1. Huella del origen ANTES (solo lectura).
        List<(string Relativa, long Tam, Huella256 Sha)> antes;
        try
        {
            antes = Huellas(o);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Mal("No se pudo leer la campaña de origen: " + ex.Message);
        }

        // 2. Apartar lo que hubiera en el destino (nunca borrar).
        var respaldo = "";
        if (Directory.Exists(d) && Directory.EnumerateFileSystemEntries(d).Any())
        {
            respaldo = Path.Combine(carpetaRespaldos, $"importacion-{marca}", Path.GetFileName(d));
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(respaldo)!);
                Directory.Move(d, respaldo);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return Mal($"No se pudo apartar lo que había en «{d}» (¿está abierto?): {ex.Message}. No se ha copiado nada.");
            }
        }

        // 3. Copiar y comprobar cada fichero.
        long bytes = 0;
        try
        {
            Directory.CreateDirectory(d);
            foreach (var (relativa, tam, sha) in antes)
            {
                var desde = Path.Combine(o, relativa);
                var hacia = Path.Combine(d, relativa);
                Directory.CreateDirectory(Path.GetDirectoryName(hacia)!);
                using (var lectura = new FileStream(desde, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var escritura = new FileStream(hacia, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    lectura.CopyTo(escritura);
                if (Sha(hacia) != sha) return Deshacer($"La copia de «{relativa}» no coincide con el original (¿lo cambió el juego o Steam a mitad?).");
                bytes += tam;
            }

            // 4. El origen no ha cambiado (si cambio, la copia no es de fiar).
            var despues = Huellas(o);
            if (!despues.SequenceEqual(antes)) return Deshacer("La campaña de origen cambió mientras se copiaba: cierra el juego y Steam y repite.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Deshacer("Falló la copia: " + ex.Message);
        }

        // 5. Recibo, fuera de la partida.
        var recibo = Path.Combine(carpetaRecibos, $"importacion-{marca}.json");
        try
        {
            Directory.CreateDirectory(carpetaRecibos);
            File.WriteAllText(recibo, JsonSerializer.Serialize(new
            {
                fecha = ahora.ToString("O", CultureInfo.InvariantCulture),
                origen = o,
                destino = d,
                respaldo,
                ficheros = antes.Select(f => new { ruta = f.Relativa, bytes = f.Tam, sha256 = f.Sha.AHex() }),
            }, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            recibo = "";
        }

        return new ResultadoDeImportacion(true,
            $"Copiados {antes.Count} ficheros ({bytes / 1024} KB) de «{o}» a «{d}», comprobados uno a uno por SHA-256. La campaña original no se ha tocado."
            + (respaldo.Length > 0 ? $" Lo que había antes está en «{respaldo}»." : ""),
            antes.Count, bytes, respaldo, recibo);

        ResultadoDeImportacion Mal(string detalle) => new(false, detalle, 0, 0, "", "");

        ResultadoDeImportacion Deshacer(string detalle)
        {
            // La copia a medias tampoco se borra: se aparta junto a los respaldos.
            var aparte = Path.Combine(carpetaRespaldos, $"importacion-{marca}-fallida");
            try
            {
                if (Directory.Exists(d))
                {
                    Directory.CreateDirectory(carpetaRespaldos);
                    Directory.Move(d, aparte);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                aparte = d;
            }

            return new ResultadoDeImportacion(false, detalle + $" La copia a medias está en «{aparte}».", 0, 0, respaldo, "");
        }
    }

    /// <summary>Cada fichero de una carpeta (ruta relativa ordenada, tamano, SHA-256), leido en modo compartido.</summary>
    internal static List<(string Relativa, long Tam, Huella256 Sha)> Huellas(string carpeta) =>
        Directory.GetFiles(carpeta, "*", SearchOption.AllDirectories)
            .Select(f => (Relativa: Path.GetRelativePath(carpeta, f), Tam: new FileInfo(f).Length, Sha: Sha(f)))
            .OrderBy(x => x.Relativa, StringComparer.OrdinalIgnoreCase)
            .ToList();

    private static Huella256 Sha(string fichero)
    {
        using var f = new FileStream(fichero, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        return Huella256.Calcular(f);
    }

    private static T[] SinFallos<T>(Func<T[]> leer)
    {
        try
        {
            return leer();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }
}
