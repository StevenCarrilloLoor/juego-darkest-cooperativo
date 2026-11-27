using System.Security.Cryptography;
using System.Text;

namespace DDCoop.Juego;

/// <summary>
/// TRASPLANTE de partida: el primitivo de reparacion del cooperativo. A un juego desincronizado se le cambia la
/// carpeta de partida por la buena (la del anfitrion) mientras esta en el menu, y vuelve a entrar. Porte de la
/// parte de ficheros de `guiones\resincronizar.py` del laboratorio; la secuencia entera (salir al menu, instalar,
/// entrar, sellar el azar) es <see cref="Operaciones.Reparar"/>. NUNCA borra: lo que habia se APARTA.
/// </summary>
public static class Trasplante
{
    /// <summary>Espera a que ningun fichero de la carpeta cambie (fecha y tamano) durante `calmaMs`. El juego
    /// guarda la partida a trozos: copiarla a medio guardar da una partida que no carga.</summary>
    public static bool DiscoQuieto(string carpeta, int calmaMs = 2000, int plazoMs = 30000)
    {
        var reloj = System.Diagnostics.Stopwatch.StartNew();
        while (reloj.ElapsedMilliseconds < plazoMs)
        {
            var antes = Foto(carpeta);
            Thread.Sleep(calmaMs);
            if (antes.SequenceEqual(Foto(carpeta))) return true;
        }
        return false;
    }

    private static List<(string, DateTime, long)> Foto(string carpeta)
        => Ficheros(carpeta).Select(f => (f.Relativo, File.GetLastWriteTimeUtc(f.Ruta), new FileInfo(f.Ruta).Length)).ToList();

    private static IEnumerable<(string Relativo, string Ruta)> Ficheros(string carpeta)
        => Directory.EnumerateFiles(carpeta, "*", SearchOption.AllDirectories)
            .Select(r => (Path.GetRelativePath(carpeta, r).Replace('\\', '/'), r))
            .OrderBy(f => f.Item1, StringComparer.Ordinal);

    /// <summary>SHA-256 (hex en minusculas) de una carpeta de partida: nombres relativos ordenados, tamanos y
    /// contenido. Dos carpetas con la misma huella son la misma partida byte a byte.</summary>
    public static string Huella(string carpeta)
    {
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var (relativo, ruta) in Ficheros(carpeta))
        {
            byte[] contenido = LeerCompartido(ruta);
            sha.AppendData(Encoding.UTF8.GetBytes(relativo));
            sha.AppendData(new byte[] { 0 });
            sha.AppendData(BitConverter.GetBytes((long)contenido.Length));
            sha.AppendData(contenido);
        }
        return Convert.ToHexString(sha.GetHashAndReset()).ToLowerInvariant();
    }

    private static byte[] LeerCompartido(string ruta)
    {
        using var f = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        byte[] datos = new byte[f.Length];
        f.ReadExactly(datos);
        return datos;
    }

    /// <summary>Deja en `destino` una copia identica de `origen`. Lo que hubiera en `destino` se MUEVE a
    /// `apartados\&lt;marca&gt;\`. Copia primero a una carpeta provisional y solo la pone en su sitio si su huella es la
    /// del origen antes y despues de copiar (si el origen cambia a media copia, repite). Devuelve esa huella.</summary>
    public static string Instalar(string origen, string destino, string apartados, int intentos = 3)
    {
        if (!Directory.Exists(origen)) throw new FalloNativo("no existe la partida de origen: " + origen);
        string provisional = destino.TrimEnd('\\', '/') + ".entrando";
        for (int k = 0; k < intentos; k++)
        {
            string huella = Huella(origen);
            if (Directory.Exists(provisional)) Apartar(provisional, apartados);
            foreach (var (relativo, ruta) in Ficheros(origen))
            {
                string a = Path.Combine(provisional, relativo.Replace('/', '\\'));
                Directory.CreateDirectory(Path.GetDirectoryName(a)!);
                File.WriteAllBytes(a, LeerCompartido(ruta));
            }
            if (Huella(provisional) == huella && Huella(origen) == huella)
            {
                if (Directory.Exists(destino)) Apartar(destino, apartados);
                Directory.Move(provisional, destino);
                return huella;
            }
            Thread.Sleep(500);                                // el origen se estaba guardando: otra vez
        }
        throw new FalloNativo($"la partida de origen no dejo de cambiar en {intentos} copias: {origen}");
    }

    private static string Apartar(string carpeta, string apartados)
    {
        string marca = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff");
        string sitio = Path.Combine(apartados, marca);
        for (int k = 2; Directory.Exists(sitio); k++) sitio = Path.Combine(apartados, marca + "-" + k);
        Directory.CreateDirectory(sitio);
        string a = Path.Combine(sitio, Path.GetFileName(carpeta.TrimEnd('\\', '/')));
        Directory.Move(carpeta, a);
        return a;
    }
}
