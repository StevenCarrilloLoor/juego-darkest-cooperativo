using System.Text.RegularExpressions;
using DDModManager.Core.Dson;
using DDModManager.Core.LoadOrder;
using DDModManager.Core.Model;
using DDModManager.Core.Scanning;

namespace DDCoop.Paridad;

/// <summary>
/// Paridad de contenido BASICA (paquete D1): implementa <see cref="IParidad"/>. Dos mitades:
///
/// <see cref="CalcularManifiesto"/> lee de ESTA maquina (todo en solo lectura) el ejecutable (SHA-256), la
/// compilacion (<c>appmanifest</c>), las carpetas de <c>dlc\</c>, los mods instalados (escaner del Gestor de Mods,
/// una huella por mod sobre el contenido de sus ficheros) y, si hay partida, lo que la partida declara: DLC
/// activos, listas de mods y version de cada <c>persist.*.json</c> (codec DSON del Gestor).
///
/// <see cref="Comparar"/> es pura: delega en <see cref="ComparadorDeManifiestos"/>.
///
/// Las huellas se calculan con <see cref="HuellasDeParidad"/> (definicion canonica del nucleo). Que se compara,
/// que bloquea y por que: docs\DISENO-DEMONIO.md, seccion «Paridad».
/// </summary>
public sealed partial class CalculadorDeParidad : IParidad
{
    private const string Comp = "paridad";
    public const string OrigenLocal = LoadOrderService.LocalSource;
    public const string OrigenWorkshop = LoadOrderService.WorkshopSource;

    private readonly Dictionary<string, (long Tam, long Fecha, Huella256 Huella)> _cache = new(StringComparer.OrdinalIgnoreCase);

    public CalculadorDeParidad(IRegistro registro)
    {
        Registro = registro;
    }

    internal IRegistro Registro { get; }

    public MsjVeredictoParidad Comparar(MsjManifiestoParidad esperado, MsjManifiestoParidad obtenido, PoliticaParidad? politica = null) =>
        ComparadorDeManifiestos.Comparar(esperado, obtenido, politica);

    public MsjManifiestoParidad CalcularManifiesto(OrigenContenido origen, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(origen);
        cancelacion.ThrowIfCancellationRequested();

        // --- el juego instalado ---
        var exe = Huella256.Vacia;
        if (origen.RutaEjecutable.Length > 0)
        {
            if (HuellaDeFichero(origen.RutaEjecutable) is { } h) exe = h;
            else Registro.Aviso(Comp, "EJECUTABLE_ILEGIBLE", $"No se pudo leer el ejecutable «{origen.RutaEjecutable}»: su huella va vacia.");
        }

        var compilacion = LeerCompilacion(origen.RutaManifiestoSteam);
        var carpetasDlc = Subcarpetas(origen.CarpetaJuego.Length > 0 ? Path.Combine(origen.CarpetaJuego, "dlc") : "");

        // --- los mods instalados ---
        var fuentes = new List<ModSourceDirectory>();
        if (origen.CarpetaJuego.Length > 0) fuentes.Add(new ModSourceDirectory(Path.Combine(origen.CarpetaJuego, "mods"), ModSource.Local));
        if (origen.CarpetaWorkshop.Length > 0) fuentes.Add(new ModSourceDirectory(origen.CarpetaWorkshop, ModSource.Workshop));
        fuentes.AddRange(origen.CarpetasDeModsExtra.Select(c => new ModSourceDirectory(c, ModSource.Local)));
        var escaneo = ModScanner.Scan(fuentes, null, cancelacion);
        foreach (var problema in escaneo.Problems) Registro.Aviso(Comp, "ESCANER", problema);

        var instalados = new Dictionary<(string Origen, string Nombre), ModInstalado>();
        var noAscii = new List<string>();
        foreach (var mod in escaneo.Mods)
        {
            cancelacion.ThrowIfCancellationRequested();
            var clave = (mod.Source == ModSource.Workshop ? OrigenWorkshop : OrigenLocal, LoadOrderService.NameInSave(mod));
            if (mod.FolderName.Any(c => c > 0x7F)) noAscii.Add(clave.Item1 + "|" + mod.FolderName);
            if (instalados.ContainsKey(clave))
            {
                Registro.Aviso(Comp, "MOD_REPETIDO", $"Hay dos mods instalados con la identidad «{clave.Item2}» ({clave.Item1}): cuenta el primero; se ignora {mod.RootDirectory}.");
                continue;
            }

            instalados[clave] = Resumir(mod, cancelacion);
        }

        // --- lo que dice la partida (si la hay) ---
        var dlcEnPartida = new List<string>();
        var dlcPresentados = new List<string>();
        var versiones = new List<VersionPersist>();
        IReadOnlyList<LoadOrderEntry> conocidos = [];
        IReadOnlyList<LoadOrderEntry> activos = [];
        if (origen.CarpetaPerfil.Length > 0 && Directory.Exists(origen.CarpetaPerfil))
        {
            LeerPartida(origen.CarpetaPerfil, dlcEnPartida, dlcPresentados, versiones);
            try
            {
                if (File.Exists(Path.Combine(origen.CarpetaPerfil, LoadOrderService.SaveFileName)) && !LoadOrderService.IsUnwrittenSeed(origen.CarpetaPerfil))
                {
                    var listas = LoadOrderService.Read(origen.CarpetaPerfil);
                    conocidos = listas.KnownOrder;
                    activos = listas.ActiveOrder;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or DsonFormatException)
            {
                Registro.Aviso(Comp, "LISTAS_ILEGIBLES", $"No se pudieron leer las listas de mods de «{origen.CarpetaPerfil}»: {ex.Message}");
            }
        }

        // --- los mods declarados: la lista persistente EN ORDEN, los activos que no esten en ella, y [D1] los
        //     instalados que no estan en ninguna lista (para que una maquina SIN partida diga lo que tiene) ---
        var posicionActiva = new Dictionary<(string, string), int>();
        for (var i = 0; i < activos.Count; i++) posicionActiva.TryAdd((activos[i].Source, activos[i].Name), i);
        var declarados = new List<ModDeclarado>();
        var yaDeclarados = new HashSet<(string, string)>();

        void Declarar(string origenDelMod, string nombre, int orden)
        {
            var clave = (origenDelMod, nombre);
            if (!yaDeclarados.Add(clave)) return;
            var ordenActivo = posicionActiva.GetValueOrDefault(clave, -1);
            instalados.TryGetValue(clave, out var instalado);
            declarados.Add(new ModDeclarado(nombre, origenDelMod, orden, ordenActivo >= 0, ordenActivo,
                instalado?.Huella ?? Huella256.Vacia, (uint)(instalado?.Ficheros.Count ?? 0), (ulong)(instalado?.Bytes ?? 0),
                instalado?.Titulo ?? nombre));
        }

        for (var i = 0; i < conocidos.Count; i++) Declarar(conocidos[i].Source, conocidos[i].Name, i);
        foreach (var activo in activos) Declarar(activo.Source, activo.Name, -1);
        foreach (var clave in instalados.Keys.OrderBy(k => k.Origen, StringComparer.Ordinal).ThenBy(k => k.Nombre, StringComparer.Ordinal))
            Declarar(clave.Origen, clave.Nombre, -1);

        // El conjunto resuelto: por cada ruta, el fichero del mod ACTIVO que gana con ese orden (el primero).
        var resuelto = ConjuntoResuelto.Resolver(activos
            .Select(a => instalados.TryGetValue((a.Source, a.Name), out var m) ? m.Ficheros : null)
            .Where(f => f is not null).Select(f => f!).ToArray());

        var manifiesto = new MsjManifiestoParidad(exe, compilacion, origen.Variante,
            dlcEnPartida.OrderBy(x => x, StringComparer.Ordinal).ToArray(), carpetasDlc,
            dlcPresentados.OrderBy(x => x, StringComparer.Ordinal).ToArray(), declarados,
            HuellasDeParidad.DeLista(activos.Select(a => (a.Source, a.Name))),
            HuellasDeParidad.DeLista(conocidos.Select(a => (a.Source, a.Name))),
            HuellasDeParidad.DeFicheros(resuelto),
            versiones.OrderBy(v => v.Fichero, StringComparer.Ordinal).ToArray(),
            noAscii.OrderBy(x => x, StringComparer.Ordinal).ToArray(), Huella256.Vacia);
        manifiesto = HuellasDeParidad.ConTotal(manifiesto);
        Registro.Info(Comp, "MANIFIESTO",
            $"Huella {manifiesto.HuellaTotal.AHex()[..12]}: ejecutable {(exe.EsVacia ? "(sin)" : exe.AHex()[..12])} {origen.Variante} " +
            $"compilacion «{compilacion}», {carpetasDlc.Count} DLC instalados, {instalados.Count} mods instalados, " +
            $"{activos.Count} activos en la partida, {versiones.Count} ficheros de partida.");
        return manifiesto;
    }

    private sealed record ModInstalado(string Titulo, Huella256 Huella, IReadOnlyDictionary<string, Huella256> Ficheros, long Bytes);

    /// <summary>La huella de contenido de un mod: sus ficheros (clave normalizada del escaner) con su SHA-256. Un
    /// fichero que no se puede leer entra con una huella marcada, para que el mod NUNCA parezca igual a uno sano.</summary>
    private ModInstalado Resumir(DdMod mod, CancellationToken cancelacion)
    {
        var ficheros = new Dictionary<string, Huella256>(StringComparer.Ordinal);
        long bytes = 0;
        foreach (var fichero in mod.Files)
        {
            cancelacion.ThrowIfCancellationRequested();
            var huella = HuellaDeFichero(fichero.FullPath);
            if (huella is null)
            {
                Registro.Aviso(Comp, "FICHERO_ILEGIBLE", $"{fichero.FullPath}: no se pudo leer; el mod «{mod.DisplayName}» queda marcado.");
                huella = Huella256.Calcular(System.Text.Encoding.UTF8.GetBytes("ilegible:" + fichero.Key));
            }

            ficheros.TryAdd(fichero.Key, huella.Value);
            bytes += fichero.Size;
        }

        return new ModInstalado(mod.DisplayName, HuellasDeParidad.DeFicheros(ficheros), ficheros, bytes);
    }

    /// <summary>SHA-256 de un fichero, o null si no se puede leer. Recuerda el resultado mientras el fichero no
    /// cambie de tamano ni de fecha (revalidar la paridad no vuelve a leer gigas de mods).</summary>
    private Huella256? HuellaDeFichero(string ruta)
    {
        try
        {
            var info = new FileInfo(ruta);
            if (!info.Exists) return null;
            var (tam, fecha) = (info.Length, info.LastWriteTimeUtc.Ticks);
            lock (_cache)
                if (_cache.TryGetValue(ruta, out var c) && c.Tam == tam && c.Fecha == fecha)
                    return c.Huella;
            using var flujo = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 128 * 1024,
                FileOptions.SequentialScan);
            var huella = Huella256.Calcular(flujo);
            lock (_cache) _cache[ruta] = (tam, fecha, huella);
            return huella;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or NotSupportedException)
        {
            return null;
        }
    }

    [GeneratedRegex("\"buildid\"\\s+\"(\\d+)\"", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PatronDeCompilacion();

    /// <summary>El <c>buildid</c> del <c>appmanifest_262060.acf</c>, o cadena vacia si no se sabe.</summary>
    private string LeerCompilacion(string rutaManifiestoSteam)
    {
        if (rutaManifiestoSteam.Length == 0) return "";
        try
        {
            var m = PatronDeCompilacion().Match(File.ReadAllText(rutaManifiestoSteam));
            if (m.Success) return m.Groups[1].Value;
            Registro.Aviso(Comp, "COMPILACION_DESCONOCIDA", $"«{rutaManifiestoSteam}» no trae buildid.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Registro.Aviso(Comp, "COMPILACION_DESCONOCIDA", $"No se pudo leer «{rutaManifiestoSteam}»: {ex.Message}");
        }

        return "";
    }

    private IReadOnlyList<string> Subcarpetas(string carpeta)
    {
        if (carpeta.Length == 0) return [];
        try
        {
            if (!Directory.Exists(carpeta)) return [];
            return Directory.GetDirectories(carpeta).Select(d => Path.GetFileName(d)!).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Registro.Aviso(Comp, "CARPETA_ILEGIBLE", $"{carpeta}: {ex.Message}");
            return [];
        }
    }

    /// <summary>
    /// Lo que la partida declara, leido con el codec DSON del Gestor [FICHERO, medido en las partidas de
    /// laboratorio de tests\datos]: <c>base_root/dlc/&lt;n&gt;/{name, source}</c> y <c>base_root/presented_dlc</c>
    /// en <c>persist.game.json</c>, y el entero <c>base_root/version</c> de cada <c>persist.*.json</c>.
    /// FORMA CANONICA de un DLC: su <c>name</c>; si su <c>source</c> no es <c>dlc</c>, <c>source:name</c>.
    /// Un fichero que aun es texto plano (partida recien sembrada) o que no se entiende se salta y se anota.
    /// </summary>
    private void LeerPartida(string carpetaPerfil, List<string> dlcEnPartida, List<string> dlcPresentados, List<VersionPersist> versiones)
    {
        string[] ficheros;
        try
        {
            ficheros = Directory.GetFiles(carpetaPerfil, "persist.*.json");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Registro.Aviso(Comp, "PARTIDA_ILEGIBLE", $"{carpetaPerfil}: {ex.Message}");
            return;
        }

        foreach (var ruta in ficheros.OrderBy(x => x, StringComparer.Ordinal))
        {
            var nombre = Path.GetFileName(ruta);
            try
            {
                byte[] bytes;
                using (var flujo = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    bytes = new byte[flujo.Length];
                    flujo.ReadExactly(bytes);
                }

                if (!DsonFile.LooksLikeDson(bytes)) continue; // texto plano de una partida recien sembrada: sin version que leer
                var raiz = DsonFile.Parse(bytes).Root;
                var corto = nombre["persist.".Length..^".json".Length];
                if (raiz.Child("version") is { IsObject: false, Value.Length: 4 } version)
                    versiones.Add(new VersionPersist(corto, BitConverter.ToInt32(version.Value, 0)));
                if (!string.Equals(nombre, LoadOrderService.SaveFileName, StringComparison.OrdinalIgnoreCase)) continue;

                foreach (var dlc in raiz.Child("dlc")?.Children ?? [])
                {
                    var name = dlc.Child("name")?.AsString();
                    if (string.IsNullOrEmpty(name)) continue;
                    var source = dlc.Child("source")?.AsString() ?? "";
                    dlcEnPartida.Add(source is "dlc" or "" ? name : source + ":" + name);
                }

                foreach (var presentado in raiz.Child("presented_dlc")?.Children ?? [])
                {
                    var name = presentado.IsObject ? presentado.Child("name")?.AsString() : presentado.AsString();
                    if (!string.IsNullOrEmpty(name)) dlcPresentados.Add(name);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or DsonFormatException or ArgumentException
                                           or IndexOutOfRangeException or InvalidOperationException)
            {
                Registro.Aviso(Comp, "PARTIDA_ILEGIBLE", $"{nombre}: {ex.Message}");
            }
        }
    }
}

/// <summary>
/// El conjunto resuelto de mods («overlay efectivo»): para cada ruta relativa, que mod ACTIVO gana con ese orden
/// y el SHA-256 de su fichero. Pieza pura y probable sin disco (recibe los mods ya escaneados y resumidos).
/// </summary>
public static class ConjuntoResuelto
{
    /// <param name="modsActivosEnOrden">Los mods activos en el orden de la lista aplicada (el primero GANA:
    /// regla verificada en el juego, <c>LoadOrderRule.TopOfListWins</c>), cada uno con sus ficheros
    /// (clave normalizada -> SHA-256).</param>
    /// <returns>Por cada ruta, el SHA-256 del fichero ganador.</returns>
    public static IReadOnlyDictionary<string, Huella256> Resolver(
        IReadOnlyList<IReadOnlyDictionary<string, Huella256>> modsActivosEnOrden)
    {
        var resuelto = new Dictionary<string, Huella256>(StringComparer.Ordinal);
        foreach (var mod in modsActivosEnOrden)
            foreach (var (ruta, huella) in mod)
                resuelto.TryAdd(ruta, huella); // el que llego antes (mas arriba en la lista) se queda la ruta
        return resuelto;
    }
}
