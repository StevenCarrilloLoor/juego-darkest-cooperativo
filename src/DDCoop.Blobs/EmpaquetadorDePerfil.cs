using System.Globalization;
using System.Text;

namespace DDCoop.Blobs;

/// <summary>
/// Las carpetas que el cooperativo NO toca jamas (regla 1 de AGENTS.md): la partida real del dueno (Steam y
/// <c>Documentos\Darkest</c>) y la carpeta del juego. Comprobacion por RUTA FISICA: si algun tramo es un enlace
/// (junction o simbolico), se mira adonde apunta de verdad.
/// </summary>
public static class CarpetasProhibidas
{
    /// <summary>Raices prohibidas de ESTA maquina: <c>Documentos\Darkest</c> del usuario real (por las dos vias
    /// por las que se puede nombrar). Las de Steam y las del juego se reconocen por su forma, esten donde esten.</summary>
    public static IReadOnlyList<string> RaicesDeEstaMaquina()
    {
        var raices = new List<string>();
        Anadir(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
        var perfil = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!string.IsNullOrEmpty(perfil)) Anadir(Path.Combine(perfil, "Documents"));
        return raices;

        void Anadir(string documentos)
        {
            if (string.IsNullOrWhiteSpace(documentos)) return;
            var ruta = Path.Combine(documentos, "Darkest");
            if (!raices.Contains(ruta, StringComparer.OrdinalIgnoreCase)) raices.Add(ruta);
        }
    }

    /// <summary>True si <paramref name="ruta"/> es una carpeta prohibida o cae dentro de una.
    /// <paramref name="raices"/> null = <see cref="RaicesDeEstaMaquina"/>.</summary>
    public static bool EstaProhibida(string ruta, out string motivo, IReadOnlyList<string>? raices = null)
    {
        motivo = "";
        string completa;
        try
        {
            completa = RutaFisica(Path.GetFullPath(ruta));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException or IOException
                                       or UnauthorizedAccessException or System.Security.SecurityException)
        {
            motivo = $"La ruta «{ruta}» no es valida: {ex.Message}";
            return true;
        }

        var tramos = completa.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);

        // Partidas de Steam: ...\userdata\<cuenta>\262060\... (el 262060 es Darkest Dungeon).
        for (var i = 0; i + 2 < tramos.Length; i++)
        {
            if (Igual(tramos[i], "userdata") && Igual(tramos[i + 2], "262060"))
            {
                motivo = $"«{ruta}» esta dentro de las partidas de Steam de Darkest Dungeon (userdata\\{tramos[i + 1]}\\262060): no se toca.";
                return true;
            }
        }

        // La instalacion del juego: ...\steamapps\common\DarkestDungeon\...
        for (var i = 0; i + 2 < tramos.Length; i++)
        {
            if (Igual(tramos[i], "steamapps") && Igual(tramos[i + 1], "common") && Igual(tramos[i + 2], "DarkestDungeon"))
            {
                motivo = $"«{ruta}» esta dentro de la carpeta del juego: es de solo lectura.";
                return true;
            }
        }

        foreach (var raiz in raices ?? RaicesDeEstaMaquina())
        {
            string raizCompleta;
            try
            {
                raizCompleta = RutaFisica(Path.GetFullPath(raiz));
            }
            catch (Exception)
            {
                continue;
            }

            if (EsLaMismaODentro(completa, raizCompleta))
            {
                motivo = $"«{ruta}» esta dentro de {raizCompleta}, la carpeta de partidas reales del dueno: no se toca.";
                return true;
            }
        }

        return false;

        static bool Igual(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>True si <paramref name="ruta"/> es <paramref name="carpeta"/> o esta dentro de ella (rutas completas).</summary>
    public static bool EsLaMismaODentro(string ruta, string carpeta)
    {
        var a = Path.TrimEndingDirectorySeparator(ruta);
        var b = Path.TrimEndingDirectorySeparator(carpeta);
        if (string.Equals(a, b, StringComparison.OrdinalIgnoreCase)) return true;
        return a.StartsWith(b + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>La misma ruta con los enlaces de directorio resueltos (los tramos que aun no existen se dejan).</summary>
    public static string RutaFisica(string rutaCompleta)
    {
        var raiz = Path.GetPathRoot(rutaCompleta) ?? "";
        var resto = rutaCompleta[raiz.Length..].Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
            StringSplitOptions.RemoveEmptyEntries);
        var actual = raiz;
        for (var i = 0; i < resto.Length; i++)
        {
            actual = Path.Combine(actual, resto[i]);
            for (var saltos = 0; saltos < 16; saltos++)
            {
                DirectoryInfo info;
                try
                {
                    info = new DirectoryInfo(actual);
                    if (!info.Exists || (info.Attributes & FileAttributes.ReparsePoint) == 0) break;
                    var destino = info.ResolveLinkTarget(returnFinalTarget: true);
                    if (destino is null) break;
                    actual = destino.FullName;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    break;
                }
            }
        }

        return actual;
    }
}

/// <summary>
/// Blob de PERFIL COMPLETO: implementa <see cref="IEmpaquetadorDePerfil"/>. Formato del contenedor, version 1
/// (little-endian, con las primitivas de <see cref="EscritorBinario"/>):
/// <code>
/// 4 bytes   "DDPF"
/// u8        version = 1
/// u32       n = numero de ficheros (1..16384)
/// n x       { cadena ruta (u16 len + UTF-8, relativa, con '/') · u64 tam · 32 bytes SHA-256 }
/// n x       bloque (u32 len + bytes), en el mismo orden; len == tam
/// </code>
/// Las entradas van en orden ORDINAL estrictamente creciente de ruta (eso fija la forma canonica: el mismo
/// conjunto de ficheros solo tiene UN blob valido, y un blob valido vuelto a empaquetar desde su carpeta da los
/// mismos bytes). No hay fechas, atributos ni carpetas vacias: solo rutas y contenido.
/// </summary>
public sealed class EmpaquetadorDePerfil : IEmpaquetadorDePerfil
{
    public const byte Version = 1;
    public const int MaxFicheros = 16384;
    public const int MaxBytesRuta = 512;

    /// <summary>Tope del blob entero: el de la transferencia (16 MiB) con holgura para el indice no hace falta
    /// mas; una partida real ronda los 200 KB.</summary>
    public const long MaxBytesTotales = 16L * 1024 * 1024;

    private const string Comp = "blobs";
    private static ReadOnlySpan<byte> Magia => "DDPF"u8;

    private static readonly LimitesProtocolo Limites = new()
    {
        MaxLongitudTrama = int.MaxValue,
        MaxBytesCadena = MaxBytesRuta,
        MaxElementosLista = ushort.MaxValue,
        MaxBytesBloque = int.MaxValue - 64,
    };

    private static readonly HashSet<string> NombresReservados = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM0", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT0", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    private readonly IReadOnlyList<string>? _raicesProhibidas;

    /// <param name="raicesProhibidas">Null = las de esta maquina (<see cref="CarpetasProhibidas.RaicesDeEstaMaquina"/>).
    /// Las pruebas pasan las suyas.</param>
    public EmpaquetadorDePerfil(IReloj reloj, IRegistro registro, IReadOnlyList<string>? raicesProhibidas = null)
    {
        Reloj = reloj;
        Registro = registro;
        _raicesProhibidas = raicesProhibidas;
    }

    internal IReloj Reloj { get; }
    internal IRegistro Registro { get; }

    /// <summary>Solo para pruebas: se llama tras leer cada fichero (para simular que el juego guarda a la vez).</summary>
    internal Action<string>? TrasLeerFichero { get; set; }

    /// <summary>Solo para pruebas: se llama antes de escribir cada fichero al desempaquetar (para simular un fallo
    /// de disco a medias).</summary>
    internal Action<string>? AntesDeEscribirFichero { get; set; }

    // -----------------------------------------------------------------------------------------------------
    // Empaquetar
    // -----------------------------------------------------------------------------------------------------

    public ResultadoEmpaquetadoPerfil Empaquetar(string carpetaPerfil)
    {
        if (CarpetasProhibidas.EstaProhibida(carpetaPerfil, out var motivo, _raicesProhibidas))
            return FalloAlEmpaquetar(CodigoEmpaquetado.PerfilNoPermitido, motivo);

        string raiz;
        List<(string Ruta, string Completa, long Tam, DateTime Fecha, byte[] Bytes)> ficheros = new();
        try
        {
            raiz = Path.TrimEndingDirectorySeparator(Path.GetFullPath(carpetaPerfil));
            if (!Directory.Exists(raiz)) return FalloAlEmpaquetar(CodigoEmpaquetado.FaltaFichero, $"No existe la carpeta «{carpetaPerfil}».");

            var opciones = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0, IgnoreInaccessible = false };
            foreach (var entrada in new DirectoryInfo(raiz).EnumerateFileSystemInfos("*", opciones))
            {
                var relativa = Path.GetRelativePath(raiz, entrada.FullName).Replace(Path.DirectorySeparatorChar, '/');
                if ((entrada.Attributes & FileAttributes.ReparsePoint) != 0)
                    return FalloAlEmpaquetar(CodigoEmpaquetado.PerfilNoPermitido,
                        $"«{relativa}» es un enlace: una carpeta de partida no lleva enlaces y no se sigue ninguno.");
                if ((entrada.Attributes & FileAttributes.Directory) != 0) continue;
                if (RutaInsegura(relativa) is { } pega)
                    return FalloAlEmpaquetar(CodigoEmpaquetado.PerfilNoPermitido, $"«{relativa}»: {pega}");
                ficheros.Add((relativa, entrada.FullName, 0, default, []));
                if (ficheros.Count > MaxFicheros)
                    return FalloAlEmpaquetar(CodigoEmpaquetado.PerfilNoPermitido, $"La carpeta tiene mas de {MaxFicheros} ficheros: no es una partida.");
            }

            if (ficheros.Count == 0) return FalloAlEmpaquetar(CodigoEmpaquetado.FaltaFichero, $"La carpeta «{carpetaPerfil}» no tiene ficheros.");
            ficheros.Sort(static (a, b) => string.CompareOrdinal(a.Ruta, b.Ruta));

            long total = 0;
            for (var i = 0; i < ficheros.Count; i++)
            {
                var f = ficheros[i];
                var info = new FileInfo(f.Completa);
                var tam = info.Length;
                var fecha = info.LastWriteTimeUtc;
                total += tam;
                if (total > MaxBytesTotales)
                    return FalloAlEmpaquetar(CodigoEmpaquetado.PerfilNoPermitido,
                        $"La carpeta pasa de {MaxBytesTotales} bytes: no cabe en un blob de perfil.");

                // Lectura compartida: si el juego tiene el fichero abierto no se le estorba ni se falla por eso.
                byte[] bytes;
                using (var flujo = new FileStream(f.Completa, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    bytes = new byte[flujo.Length];
                    flujo.ReadExactly(bytes);
                }

                ficheros[i] = (f.Ruta, f.Completa, tam, fecha, bytes);
                TrasLeerFichero?.Invoke(f.Completa);
            }

            // Nada puede haber cambiado mientras se leia: ni tamano ni fecha de ningun fichero.
            foreach (var f in ficheros)
            {
                var info = new FileInfo(f.Completa);
                if (!info.Exists || info.Length != f.Tam || info.LastWriteTimeUtc != f.Fecha || f.Bytes.LongLength != f.Tam)
                    return FalloAlEmpaquetar(CodigoEmpaquetado.PerfilCambiando,
                        $"«{f.Ruta}» cambio mientras se leia la carpeta: el juego esta guardando. Reintentar con el disco quieto.");
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return FalloAlEmpaquetar(CodigoEmpaquetado.ErrorDeDisco, ex.Message);
        }

        var indice = ficheros.Select(f => new FicheroDePerfil(f.Ruta, f.Tam, Huella256.Calcular(f.Bytes))).ToArray();
        var e = new EscritorBinario(Limites, (int)Math.Min(int.MaxValue - 64, indice.Sum(f => f.Tam) + 64L * indice.Length + 64));
        foreach (var b in Magia) e.U8(b);
        e.U8(Version);
        e.U32((uint)indice.Length);
        foreach (var f in indice)
        {
            e.Cadena(f.Ruta);
            e.U64((ulong)f.Tam);
            e.Huella(f.Sha256);
        }

        foreach (var f in ficheros) e.Bloque(f.Bytes);
        var blob = e.ABytes();
        return new ResultadoEmpaquetadoPerfil(CodigoEmpaquetado.Ok, $"{indice.Length} ficheros, {blob.Length} bytes.", blob, indice);
    }

    private ResultadoEmpaquetadoPerfil FalloAlEmpaquetar(CodigoEmpaquetado codigo, string detalle)
    {
        Registro.Aviso(Comp, "PERFIL_NO_EMPAQUETADO", $"{codigo}: {detalle}");
        return new ResultadoEmpaquetadoPerfil(codigo, detalle, [], []);
    }

    // -----------------------------------------------------------------------------------------------------
    // Leer
    // -----------------------------------------------------------------------------------------------------

    public ResultadoIndicePerfil LeerIndice(ReadOnlySpan<byte> blob)
    {
        var (codigo, detalle, ficheros, _) = Abrir(blob.ToArray());
        return new ResultadoIndicePerfil(codigo, detalle, ficheros);
    }

    /// <summary>Abre y valida. No lanza: cualquier defecto vuelve como codigo.</summary>
    private static (CodigoEmpaquetado Codigo, string Detalle, IReadOnlyList<FicheroDePerfil> Ficheros, IReadOnlyList<byte[]> Contenidos)
        Abrir(byte[] blob)
    {
        try
        {
            var l = new LectorBinario(blob, Limites);
            for (var i = 0; i < Magia.Length; i++)
                if (l.U8() != Magia[i])
                    return Mal(CodigoEmpaquetado.BlobCorrupto, "No es un blob de perfil (no empieza por DDPF).");
            var version = l.U8();
            if (version != Version)
                return Mal(CodigoEmpaquetado.VersionNoSoportada, $"Blob de perfil de version {version}; este binario conoce la {Version}.");

            var n = l.U32();
            if (n == 0 || n > MaxFicheros || (long)n * (2 + 8 + Huella256.Tam) > l.Restantes)
                return Mal(CodigoEmpaquetado.BlobCorrupto, $"Numero de ficheros imposible: {n}.");

            var ficheros = new FicheroDePerfil[n];
            var vistas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            ulong total = 0;
            for (var i = 0; i < n; i++)
            {
                var ruta = l.Cadena();
                var tam = l.U64();
                var sha = l.Huella();
                if (RutaInsegura(ruta) is { } pega) return Mal(CodigoEmpaquetado.BlobCorrupto, $"Ruta no admitida «{ruta}»: {pega}");
                if (i > 0 && string.CompareOrdinal(ficheros[i - 1].Ruta, ruta) >= 0)
                    return Mal(CodigoEmpaquetado.BlobCorrupto, $"Las rutas no van en orden: «{ruta}» detras de «{ficheros[i - 1].Ruta}».");
                if (!vistas.Add(ruta))
                    return Mal(CodigoEmpaquetado.BlobCorrupto, $"«{ruta}» esta repetida (con otras mayusculas).");
                total += tam;
                if (tam > MaxBytesTotales || total > MaxBytesTotales)
                    return Mal(CodigoEmpaquetado.BlobCorrupto, $"Tamanos imposibles: «{ruta}» declara {tam} bytes.");
                ficheros[i] = new FicheroDePerfil(ruta, (long)tam, sha);
            }

            // Un fichero no puede ser a la vez carpeta de otro («a» y «a/b»).
            foreach (var f in ficheros)
                for (var corte = f.Ruta.IndexOf('/'); corte >= 0; corte = f.Ruta.IndexOf('/', corte + 1))
                    if (vistas.Contains(f.Ruta[..corte]))
                        return Mal(CodigoEmpaquetado.BlobCorrupto, $"«{f.Ruta[..corte]}» es fichero y carpeta a la vez.");

            if (total + 4UL * n != (ulong)l.Restantes)
                return Mal(CodigoEmpaquetado.BlobCorrupto, $"El indice declara {total} bytes de contenido y quedan {l.Restantes - 4L * n}.");

            var contenidos = new byte[n][];
            for (var i = 0; i < n; i++)
            {
                var bytes = l.Bloque();
                if (bytes.LongLength != ficheros[i].Tam)
                    return Mal(CodigoEmpaquetado.BlobCorrupto, $"«{ficheros[i].Ruta}»: el bloque mide {bytes.Length} y el indice dice {ficheros[i].Tam}.");
                if (Huella256.Calcular(bytes) != ficheros[i].Sha256)
                    return Mal(CodigoEmpaquetado.BlobCorrupto, $"«{ficheros[i].Ruta}»: el contenido no casa con su SHA-256.");
                contenidos[i] = bytes;
            }

            l.ExigirFin();
            return (CodigoEmpaquetado.Ok, $"{n} ficheros, {total} bytes.", ficheros, contenidos);
        }
        catch (ProtocoloException ex)
        {
            return Mal(CodigoEmpaquetado.BlobCorrupto, ex.Message);
        }

        static (CodigoEmpaquetado, string, IReadOnlyList<FicheroDePerfil>, IReadOnlyList<byte[]>) Mal(CodigoEmpaquetado codigo, string detalle) =>
            (codigo, detalle, [], []);
    }

    /// <summary>Null si la ruta relativa es segura en Windows; si no, por que no.</summary>
    internal static string? RutaInsegura(string ruta)
    {
        if (string.IsNullOrEmpty(ruta)) return "ruta vacia";
        if (Encoding.UTF8.GetByteCount(ruta) > MaxBytesRuta) return $"mas de {MaxBytesRuta} bytes";
        if (ruta.Contains('\\')) return "lleva barra invertida (el separador es /)";
        foreach (var tramo in ruta.Split('/'))
        {
            if (tramo.Length == 0) return "tramo vacio (barra al principio, al final o doble)";
            if (tramo is "." or "..") return "tramo «.» o «..»";
            if (tramo.Length > 255) return "tramo de mas de 255 caracteres";
            if (tramo[^1] is ' ' or '.') return "tramo acabado en espacio o punto";
            foreach (var c in tramo)
                if (c < 0x20 || c is '<' or '>' or ':' or '"' or '|' or '?' or '*')
                    return $"caracter no admitido (U+{(int)c:X4})";
            var punto = tramo.IndexOf('.');
            if (NombresReservados.Contains(punto < 0 ? tramo : tramo[..punto])) return "nombre reservado de Windows";
        }

        return null;
    }

    // -----------------------------------------------------------------------------------------------------
    // Desempaquetar
    // -----------------------------------------------------------------------------------------------------

    public ResultadoInstalacion Desempaquetar(ReadOnlySpan<byte> blob, string carpetaDestino, string carpetaRespaldos)
    {
        if (CarpetasProhibidas.EstaProhibida(carpetaDestino, out var motivo, _raicesProhibidas))
            return FalloAlInstalar(CodigoEmpaquetado.PerfilNoPermitido, motivo, "");
        if (CarpetasProhibidas.EstaProhibida(carpetaRespaldos, out motivo, _raicesProhibidas))
            return FalloAlInstalar(CodigoEmpaquetado.PerfilNoPermitido, motivo, "");

        var (codigo, detalle, ficheros, contenidos) = Abrir(blob.ToArray());
        if (codigo != CodigoEmpaquetado.Ok) return FalloAlInstalar(codigo, detalle, "");

        string destino, respaldos;
        try
        {
            destino = Path.TrimEndingDirectorySeparator(Path.GetFullPath(carpetaDestino));
            respaldos = Path.TrimEndingDirectorySeparator(Path.GetFullPath(carpetaRespaldos));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return FalloAlInstalar(CodigoEmpaquetado.ErrorDeDisco, ex.Message, "");
        }

        if (CarpetasProhibidas.EsLaMismaODentro(respaldos, destino))
            return FalloAlInstalar(CodigoEmpaquetado.PerfilNoPermitido, "La carpeta de respaldos no puede estar dentro del destino.", "");

        var respaldo = "";
        var apartados = new List<(string Original, string EnRespaldo)>();
        var escritos = new List<string>();
        try
        {
            if (YaEsIdentico(destino, ficheros))
                return new ResultadoInstalacion(CodigoEmpaquetado.Ok, $"El destino ya tenia exactamente esos {ficheros.Count} ficheros: no se toca nada.", "");

            // 1) Lo que hubiera se APARTA entero (se mueve, no se borra).
            if (Directory.Exists(destino))
            {
                var opciones = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0, IgnoreInaccessible = false };
                var previos = Directory.EnumerateFiles(destino, "*", opciones).ToArray();
                if (previos.Length > 0)
                {
                    respaldo = NuevaCarpetaDeRespaldo(respaldos, Path.GetFileName(destino));
                    foreach (var previo in previos)
                    {
                        var enRespaldo = Path.Combine(respaldo, Path.GetRelativePath(destino, previo));
                        Directory.CreateDirectory(Path.GetDirectoryName(enRespaldo)!);
                        File.Move(previo, enRespaldo);
                        apartados.Add((previo, enRespaldo));
                    }
                }

                QuitarSubcarpetasVacias(destino);
            }

            // 2) Se escribe lo nuevo: temporal + renombrado, fichero a fichero.
            Directory.CreateDirectory(destino);
            for (var i = 0; i < ficheros.Count; i++)
            {
                var ruta = Path.GetFullPath(Path.Combine(destino, ficheros[i].Ruta.Replace('/', Path.DirectorySeparatorChar)));
                if (!CarpetasProhibidas.EsLaMismaODentro(ruta, destino) || ruta.Length == destino.Length)
                    throw new IOException($"«{ficheros[i].Ruta}» se sale del destino."); // no deberia pasar: las rutas ya estan validadas
                AntesDeEscribirFichero?.Invoke(ruta);
                Directory.CreateDirectory(Path.GetDirectoryName(ruta)!);
                var temporal = ruta + ".ddcoop-tmp";
                using (var f = new FileStream(temporal, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    f.Write(contenidos[i]);
                    f.Flush(flushToDisk: true);
                }

                File.Move(temporal, ruta);
                escritos.Add(ruta);
            }

            // 3) Se vuelve a leer TODO lo escrito y se compara con el indice.
            if (!YaEsIdentico(destino, ficheros))
                throw new IOException("Tras escribir, el destino no coincide con el blob (verificacion por relectura).");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            var deshecho = Deshacer(destino, respaldos, ref respaldo, apartados, escritos);
            return FalloAlInstalar(CodigoEmpaquetado.ErrorDeDisco, $"{ex.Message} {deshecho}", respaldo);
        }

        Registro.Info(Comp, "PERFIL_DESEMPAQUETADO",
            $"{ficheros.Count} ficheros en {destino}." + (respaldo.Length > 0 ? $" Lo que habia ({apartados.Count} ficheros) esta en {respaldo}." : ""));
        return new ResultadoInstalacion(CodigoEmpaquetado.Ok,
            $"{ficheros.Count} ficheros, {ficheros.Sum(f => f.Tam)} bytes." + (respaldo.Length > 0 ? $" Apartados {apartados.Count} ficheros previos." : ""),
            respaldo);
    }

    private ResultadoInstalacion FalloAlInstalar(CodigoEmpaquetado codigo, string detalle, string respaldo)
    {
        Registro.Aviso(Comp, "PERFIL_NO_DESEMPAQUETADO", $"{codigo}: {detalle}");
        return new ResultadoInstalacion(codigo, detalle, respaldo);
    }

    /// <summary>True si la carpeta tiene exactamente los ficheros del indice, con los mismos bytes.</summary>
    private static bool YaEsIdentico(string carpeta, IReadOnlyList<FicheroDePerfil> ficheros)
    {
        if (!Directory.Exists(carpeta)) return false;
        var opciones = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0, IgnoreInaccessible = false };
        var enDisco = Directory.EnumerateFiles(carpeta, "*", opciones)
            .Select(f => Path.GetRelativePath(carpeta, f).Replace(Path.DirectorySeparatorChar, '/'))
            .OrderBy(r => r, StringComparer.Ordinal)
            .ToArray();
        if (enDisco.Length != ficheros.Count) return false;
        for (var i = 0; i < enDisco.Length; i++)
        {
            if (!string.Equals(enDisco[i], ficheros[i].Ruta, StringComparison.Ordinal)) return false;
            var ruta = Path.Combine(carpeta, enDisco[i].Replace('/', Path.DirectorySeparatorChar));
            if (new FileInfo(ruta).Length != ficheros[i].Tam) return false;
            using var flujo = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (Huella256.Calcular(flujo) != ficheros[i].Sha256) return false;
        }

        return true;
    }

    private string NuevaCarpetaDeRespaldo(string respaldos, string nombre)
    {
        var marca = Reloj.AhoraUtc.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture);
        var baseNombre = (string.IsNullOrEmpty(nombre) ? "perfil" : nombre) + "-" + marca;
        var carpeta = Path.Combine(respaldos, baseNombre);
        for (var n = 2; Directory.Exists(carpeta); n++) carpeta = Path.Combine(respaldos, baseNombre + "-" + n);
        Directory.CreateDirectory(carpeta);
        return carpeta;
    }

    /// <summary>Quita las subcarpetas que hayan quedado VACIAS tras apartar sus ficheros (de las hojas hacia arriba).</summary>
    private static void QuitarSubcarpetasVacias(string carpeta)
    {
        foreach (var sub in Directory.GetDirectories(carpeta))
        {
            QuitarSubcarpetasVacias(sub);
            if (!Directory.EnumerateFileSystemEntries(sub).Any()) Directory.Delete(sub, recursive: false);
        }
    }

    /// <summary>La instalacion fallo a medias: lo ya escrito se APARTA (no se borra) y lo que habia vuelve a su sitio.</summary>
    private string Deshacer(string destino, string respaldos, ref string respaldo, List<(string Original, string EnRespaldo)> apartados,
        List<string> escritos)
    {
        try
        {
            var temporales = Directory.Exists(destino)
                ? Directory.EnumerateFiles(destino, "*.ddcoop-tmp", SearchOption.AllDirectories).ToArray()
                : [];
            if (escritos.Count > 0 || temporales.Length > 0)
            {
                if (respaldo.Length == 0) respaldo = NuevaCarpetaDeRespaldo(respaldos, Path.GetFileName(destino));
                var fallida = Path.Combine(respaldo, "_instalacion-fallida");
                foreach (var ruta in escritos.Concat(temporales).Distinct().ToArray())
                {
                    if (!File.Exists(ruta)) continue;
                    var donde = Path.Combine(fallida, Path.GetRelativePath(destino, ruta));
                    Directory.CreateDirectory(Path.GetDirectoryName(donde)!);
                    File.Move(ruta, donde);
                }

                QuitarSubcarpetasVacias(destino);
            }

            for (var i = apartados.Count - 1; i >= 0; i--)
            {
                var (original, enRespaldo) = apartados[i];
                Directory.CreateDirectory(Path.GetDirectoryName(original)!);
                File.Move(enRespaldo, original);
            }

            return apartados.Count > 0 || escritos.Count > 0 ? "Se ha deshecho: el destino queda como estaba." : "No se habia tocado nada.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            Registro.Error(Comp, "PERFIL_SIN_DESHACER", $"{destino}: {ex.Message}. Lo que habia esta en {respaldo}.");
            return $"NO se pudo deshacer del todo ({ex.Message}): lo que habia antes esta en «{respaldo}».";
        }
    }
}
