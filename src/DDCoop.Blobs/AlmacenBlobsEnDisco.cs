using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace DDCoop.Blobs;

/// <summary>
/// Almacen de blobs en una carpeta: implementa <see cref="IAlmacenBlobs"/>. Direccionado por SHA-256, escrituras
/// atomicas (temporal + renombrado), recepciones a medias que sobreviven a un reinicio y cuarentena en vez de
/// borrado. Disposicion en disco (docs\DISENO-DEMONIO.md, seccion «Blobs»):
/// <code>
/// blobs\ab\ab12...ef.blob      el contenido (el nombre ES su SHA-256)
/// blobs\ab\ab12...ef.ficha     texto: tipo, tamano, etiqueta y cuando se guardo
/// parciales\ab12...ef.parte    recepcion a medias (fichero del tamano final, con huecos)
/// parciales\ab12...ef.estado   cabecera + mapa de bits de los trozos que ya estan
/// cuarentena\...               lo que no caso con su SHA-256 (nunca se borra)
/// </code>
/// HILOS: todo sincrono y desde el bucle. Construirlo NO toca el disco: las carpetas se crean al primer guardado.
/// LO UNICO QUE BORRA son sus propios ficheros de paso (<c>.tmp</c>, y el <c>.estado</c> de una recepcion ya
/// publicada); jamas un blob ni una recepcion a medias.
/// </summary>
public sealed class AlmacenBlobsEnDisco : IAlmacenBlobs
{
    private const string Comp = "blobs";
    private readonly Dictionary<IdBlob, RecepcionEnDisco> _abiertas = new();
    private readonly HashSet<IdBlob> _verificados = new();

    /// <param name="carpeta">Carpeta propia del almacen (se crea si no existe, al primer guardado).</param>
    public AlmacenBlobsEnDisco(string carpeta, IReloj reloj, IRegistro registro)
    {
        Carpeta = carpeta;
        Reloj = reloj;
        Registro = registro;
    }

    internal string Carpeta { get; }
    internal IReloj Reloj { get; }
    internal IRegistro Registro { get; }

    internal string CarpetaBlobs => Path.Combine(Carpeta, "blobs");
    internal string CarpetaParciales => Path.Combine(Carpeta, "parciales");
    internal string CarpetaCuarentena => Path.Combine(Carpeta, "cuarentena");

    internal string RutaBlob(IdBlob id)
    {
        var hex = id.Sha256.AHex();
        return Path.Combine(CarpetaBlobs, hex[..2], hex + ".blob");
    }

    private string RutaFicha(IdBlob id) => Path.ChangeExtension(RutaBlob(id), ".ficha");

    public bool Contiene(IdBlob id) => File.Exists(RutaBlob(id));

    public DescriptorBlob? Describir(IdBlob id)
    {
        var ruta = RutaBlob(id);
        FileInfo info;
        try
        {
            info = new FileInfo(ruta);
            if (!info.Exists) return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        var tipo = TipoBlob.Desconocido;
        var etiqueta = "";
        var guardado = new DateTimeOffset(info.LastWriteTimeUtc).ToUnixTimeMilliseconds();
        try
        {
            // La ficha es informativa: si falta o no se entiende, el blob sigue valiendo (su nombre es su huella).
            foreach (var linea in File.ReadAllLines(RutaFicha(id), Encoding.UTF8))
            {
                var igual = linea.IndexOf('=');
                if (igual <= 0) continue;
                var valor = linea[(igual + 1)..];
                switch (linea[..igual])
                {
                    case "tipo" when byte.TryParse(valor, NumberStyles.None, CultureInfo.InvariantCulture, out var t):
                        tipo = (TipoBlob)t;
                        break;
                    case "guardado" when long.TryParse(valor, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var g):
                        guardado = g;
                        break;
                    case "etiqueta":
                        etiqueta = valor;
                        break;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Sin ficha: se describe con lo que dice el propio fichero.
        }

        return new DescriptorBlob(id, info.Length, tipo, etiqueta, guardado);
    }

    public IReadOnlyList<DescriptorBlob> Listar()
    {
        if (!Directory.Exists(CarpetaBlobs)) return [];
        var lista = new List<DescriptorBlob>();
        foreach (var ruta in Directory.EnumerateFiles(CarpetaBlobs, "*.blob", SearchOption.AllDirectories))
        {
            if (!Huella256.IntentarDeHex(Path.GetFileNameWithoutExtension(ruta), out var huella)) continue;
            if (Describir(new IdBlob(huella)) is { } d) lista.Add(d);
        }

        lista.Sort(static (a, b) => a.Id.Sha256.CompareTo(b.Id.Sha256));
        return lista;
    }

    public IdBlob Guardar(ReadOnlySpan<byte> contenido, TipoBlob tipo, string etiqueta)
    {
        var id = IdBlob.De(contenido);
        var ruta = RutaBlob(id);
        if (File.Exists(ruta)) return id; // mismo contenido = mismo id: ya esta
        var temporal = ruta + ".tmp-" + Guid.NewGuid().ToString("N");
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ruta)!);
            using (var f = new FileStream(temporal, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                f.Write(contenido);
                f.Flush(flushToDisk: true);
            }

            Publicar(temporal, ruta);
            EscribirFicha(id, contenido.Length, tipo, etiqueta);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new AlmacenBlobsException($"No se pudo guardar el blob {id}: {ex.Message}", ex);
        }

        _verificados.Add(id);
        Registro.Traza(Comp, "BLOB_GUARDADO", $"{id} ({contenido.Length} bytes, {tipo}) {etiqueta}");
        return id;
    }

    public byte[]? Leer(IdBlob id)
    {
        var ruta = RutaBlob(id);
        byte[] bytes;
        try
        {
            if (!File.Exists(ruta)) return null;
            bytes = File.ReadAllBytes(ruta);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new AlmacenBlobsException($"No se pudo leer el blob {id}: {ex.Message}", ex);
        }

        if (IdBlob.De(bytes) != id)
        {
            _verificados.Remove(id);
            var donde = ACuarentena(ruta, "blob");
            Registro.Error(Comp, "BLOB_CORRUPTO", $"{id} no casa con su SHA-256: apartado a {donde}.");
            throw new AlmacenBlobsException($"El blob {id} esta corrupto en disco (no casa con su SHA-256). Apartado a cuarentena.");
        }

        _verificados.Add(id);
        return bytes;
    }

    public int LeerTrozo(IdBlob id, int indice, int tamTrozo, Span<byte> destino)
    {
        if (indice < 0 || tamTrozo <= 0) return 0;
        var ruta = RutaBlob(id);
        if (!File.Exists(ruta)) return 0;

        // Nunca se sirven bytes sin comprobar: la primera vez que se trocea un blob en este proceso se verifica entero.
        if (!_verificados.Contains(id) && Leer(id) is null) return 0;

        try
        {
            using var f = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.Read);
            var desde = (long)indice * tamTrozo;
            if (desde >= f.Length) return 0;
            var cuantos = (int)Math.Min(tamTrozo, f.Length - desde);
            if (destino.Length < cuantos)
                throw new ArgumentException($"Hacen falta {cuantos} bytes de destino y hay {destino.Length}.", nameof(destino));
            f.Position = desde;
            f.ReadExactly(destino[..cuantos]);
            return cuantos;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new AlmacenBlobsException($"No se pudo leer el trozo {indice} del blob {id}: {ex.Message}", ex);
        }
    }

    public IRecepcionBlob AbrirRecepcion(IdBlob id, long tam, int tamTrozo, TipoBlob tipo, string etiqueta)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(tam);
        ArgumentOutOfRangeException.ThrowIfLessThan(tamTrozo, 1);
        var numTrozos = (tam + tamTrozo - 1) / tamTrozo;
        if (numTrozos > int.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(tamTrozo), "Demasiados trozos: el tamano de trozo es demasiado pequeno para ese blob.");

        if (_abiertas.TryGetValue(id, out var abierta))
        {
            if (abierta.Tam == tam && abierta.TamTrozo == tamTrozo) return abierta;
            throw new AlmacenBlobsException($"Ya hay una recepcion abierta de {id} con otro tamano o tamano de trozo.");
        }

        if (Contiene(id)) return new RecepcionYaCompleta(id, tam, tamTrozo, (int)numTrozos);

        try
        {
            var recepcion = new RecepcionEnDisco(this, id, tam, tamTrozo, (int)numTrozos, tipo, etiqueta ?? "");
            _abiertas[id] = recepcion;
            return recepcion;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new AlmacenBlobsException($"No se pudo abrir la recepcion de {id}: {ex.Message}", ex);
        }
    }

    // --- internos -------------------------------------------------------------------------------------------

    private void EscribirFicha(IdBlob id, long tam, TipoBlob tipo, string etiqueta)
    {
        var ruta = RutaFicha(id);
        var temporal = ruta + ".tmp-" + Guid.NewGuid().ToString("N");
        var texto = string.Join('\n',
            "ddcoop-blob 1",
            "tipo=" + ((byte)tipo).ToString(CultureInfo.InvariantCulture),
            "tam=" + tam.ToString(CultureInfo.InvariantCulture),
            "guardado=" + Reloj.AhoraUtc.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture),
            "etiqueta=" + (etiqueta ?? "").Replace('\r', ' ').Replace('\n', ' '),
            "");
        File.WriteAllText(temporal, texto, new UTF8Encoding(false));
        Publicar(temporal, ruta);
    }

    /// <summary>Renombra el temporal a su sitio. Si mientras tanto ya hay uno (mismo nombre = mismo contenido), se
    /// queda el que estaba y el temporal, que es nuestro, se quita.</summary>
    private static void Publicar(string temporal, string destino)
    {
        try
        {
            File.Move(temporal, destino, overwrite: false);
        }
        catch (IOException) when (File.Exists(destino))
        {
            File.Delete(temporal);
        }
    }

    /// <summary>Mueve un fichero a la cuarentena con un nombre que no pisa nada. Devuelve donde quedo.</summary>
    internal string ACuarentena(string ruta, string que)
    {
        try
        {
            Directory.CreateDirectory(CarpetaCuarentena);
            var marca = Reloj.AhoraUtc.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture);
            var nombre = Path.GetFileNameWithoutExtension(ruta);
            var extension = Path.GetExtension(ruta);
            var destino = Path.Combine(CarpetaCuarentena, $"{nombre}-{marca}-{que}{extension}");
            for (var n = 2; File.Exists(destino); n++)
                destino = Path.Combine(CarpetaCuarentena, $"{nombre}-{marca}-{que}-{n}{extension}");
            File.Move(ruta, destino);
            return destino;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Registro.Error(Comp, "CUARENTENA_FALLO", $"No se pudo apartar {ruta}: {ex.Message}");
            return "(no se pudo apartar)";
        }
    }

    internal void AlCerrarRecepcion(RecepcionEnDisco recepcion)
    {
        if (_abiertas.TryGetValue(recepcion.Id, out var abierta) && ReferenceEquals(abierta, recepcion)) _abiertas.Remove(recepcion.Id);
    }

    /// <summary>Publica en el almacen una recepcion ya verificada (el <c>.parte</c> pasa a ser el blob).</summary>
    internal void PublicarRecepcion(RecepcionEnDisco recepcion, string rutaParte)
    {
        var ruta = RutaBlob(recepcion.Id);
        Directory.CreateDirectory(Path.GetDirectoryName(ruta)!);
        Publicar(rutaParte, ruta);
        EscribirFicha(recepcion.Id, recepcion.Tam, recepcion.Tipo, recepcion.Etiqueta);
        _verificados.Add(recepcion.Id);
        Registro.Traza(Comp, "BLOB_RECIBIDO", $"{recepcion.Id} ({recepcion.Tam} bytes, {recepcion.Tipo}) {recepcion.Etiqueta}");
    }

    /// <summary>El blob ya estaba entero en el almacen: no hay nada que recibir.</summary>
    private sealed class RecepcionYaCompleta(IdBlob id, long tam, int tamTrozo, int numTrozos) : IRecepcionBlob
    {
        public IdBlob Id { get; } = id;
        public long Tam { get; } = tam;
        public int TamTrozo { get; } = tamTrozo;
        public int NumTrozos { get; } = numTrozos;
        public int TrozosRecibidos => NumTrozos;
        public bool Completa => true;
        public bool TieneTrozo(int indice) => indice >= 0 && indice < NumTrozos;
        public IReadOnlyList<RangoTrozos> Faltan() => [];

        public ResultadoBlob EscribirTrozo(int indice, ReadOnlySpan<byte> datos) =>
            TieneTrozo(indice) ? ResultadoBlob.Completo : ResultadoBlob.TamanoIncorrecto;

        public ResultadoBlob Finalizar() => ResultadoBlob.Completo;

        public void Dispose()
        {
        }
    }
}

/// <summary>
/// Una recepcion en curso sobre dos ficheros de <c>parciales\</c>. Formato del <c>.estado</c> (little-endian):
/// <c>"DDRP" · u8 version (=1) · u8 tipo · i64 tam · i32 tamTrozo · u16 len + etiqueta UTF-8 · mapa de bits</c>
/// (un bit por trozo; el bit i esta en el byte i/8, mascara 1 &lt;&lt; (i%8)). Primero se escribe el trozo y
/// DESPUES su bit: si el demonio muere entre medias, ese trozo se vuelve a pedir y ya esta.
/// </summary>
internal sealed class RecepcionEnDisco : IRecepcionBlob
{
    private const byte Version = 1;
    private static ReadOnlySpan<byte> Magia => "DDRP"u8;

    private readonly AlmacenBlobsEnDisco _almacen;
    private readonly string _rutaParte;
    private readonly string _rutaEstado;
    private readonly byte[] _mapa;
    private long _desplazamientoMapa;
    private FileStream? _parte;
    private FileStream? _estado;
    private ResultadoBlob? _final;

    public RecepcionEnDisco(AlmacenBlobsEnDisco almacen, IdBlob id, long tam, int tamTrozo, int numTrozos, TipoBlob tipo, string etiqueta)
    {
        _almacen = almacen;
        Id = id;
        Tam = tam;
        TamTrozo = tamTrozo;
        NumTrozos = numTrozos;
        Tipo = tipo;
        Etiqueta = etiqueta;
        _mapa = new byte[(numTrozos + 7) / 8];
        var hex = id.Sha256.AHex();
        _rutaParte = Path.Combine(almacen.CarpetaParciales, hex + ".parte");
        _rutaEstado = Path.Combine(almacen.CarpetaParciales, hex + ".estado");
        Directory.CreateDirectory(almacen.CarpetaParciales);
        if (!IntentarReanudar()) EmpezarDeCero();
    }

    public IdBlob Id { get; }
    public long Tam { get; }
    public int TamTrozo { get; }
    public int NumTrozos { get; }
    public TipoBlob Tipo { get; }
    public string Etiqueta { get; }
    public int TrozosRecibidos { get; private set; }
    public bool Completa => TrozosRecibidos == NumTrozos;

    /// <summary>True si esta recepcion siguio una que habia quedado a medias en disco.</summary>
    internal bool Reanudada { get; private set; }

    public bool TieneTrozo(int indice) => indice >= 0 && indice < NumTrozos && (_mapa[indice >> 3] & (1 << (indice & 7))) != 0;

    public IReadOnlyList<RangoTrozos> Faltan()
    {
        var rangos = new List<RangoTrozos>();
        var i = 0;
        while (i < NumTrozos)
        {
            if (TieneTrozo(i))
            {
                i++;
                continue;
            }

            var primero = i;
            while (i < NumTrozos && !TieneTrozo(i)) i++;
            rangos.Add(new RangoTrozos((uint)primero, (uint)(i - primero)));
        }

        return rangos;
    }

    private long TamDeTrozo(int indice) => indice == NumTrozos - 1 ? Tam - (long)indice * TamTrozo : TamTrozo;

    public ResultadoBlob EscribirTrozo(int indice, ReadOnlySpan<byte> datos)
    {
        if (indice < 0 || indice >= NumTrozos || datos.Length != TamDeTrozo(indice)) return ResultadoBlob.TamanoIncorrecto;
        if (TieneTrozo(indice)) return ResultadoBlob.Completo; // repetido: ya estaba
        if (_parte is null || _estado is null) return ResultadoBlob.ErrorDeDisco; // cerrada o ya finalizada
        try
        {
            _parte.Position = (long)indice * TamTrozo;
            _parte.Write(datos);
            _parte.Flush();
            _mapa[indice >> 3] |= (byte)(1 << (indice & 7));
            _estado.Position = _desplazamientoMapa + (indice >> 3);
            _estado.WriteByte(_mapa[indice >> 3]);
            _estado.Flush();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _almacen.Registro.Error("blobs", "RECEPCION_DISCO", $"{Id} trozo {indice}: {ex.Message}");
            return ResultadoBlob.ErrorDeDisco;
        }

        TrozosRecibidos++;
        return ResultadoBlob.Completo;
    }

    public ResultadoBlob Finalizar()
    {
        if (_final is { } ya) return ya;
        if (!Completa) return ResultadoBlob.TamanoIncorrecto; // faltan trozos: no se toca nada
        if (_parte is null) return ResultadoBlob.ErrorDeDisco;
        try
        {
            _parte.Flush(flushToDisk: true);
            _parte.Position = 0;
            var huella = Huella256.DeBytes(SHA256.HashData(_parte));
            CerrarFicheros();
            if (huella != Id.Sha256)
            {
                // Lo recibido NO es el blob prometido: se aparta entero (parte y estado) y hay que empezar de cero.
                var donde = _almacen.ACuarentena(_rutaParte, "recepcion");
                _almacen.ACuarentena(_rutaEstado, "recepcion");
                _almacen.Registro.Error("blobs", "RECEPCION_HASH", $"{Id}: lo recibido resume {huella.AHex()[..12]}. Apartado a {donde}.");
                _final = ResultadoBlob.HashIncorrecto;
            }
            else
            {
                _almacen.PublicarRecepcion(this, _rutaParte);
                File.Delete(_rutaEstado); // fichero de paso propio: la recepcion ya esta publicada
                _final = ResultadoBlob.Completo;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _almacen.Registro.Error("blobs", "RECEPCION_DISCO", $"{Id} al finalizar: {ex.Message}");
            CerrarFicheros();
            return ResultadoBlob.ErrorDeDisco;
        }

        _almacen.AlCerrarRecepcion(this);
        return _final.Value;
    }

    public void Dispose()
    {
        CerrarFicheros();
        _almacen.AlCerrarRecepcion(this);
    }

    private void CerrarFicheros()
    {
        _parte?.Dispose();
        _estado?.Dispose();
        _parte = null;
        _estado = null;
    }

    /// <summary>Si hay una recepcion a medias del MISMO blob con el mismo tamano y tamano de trozo, la sigue. Si
    /// la hay pero no cuadra (otros parametros, ficheros danados), la aparta a cuarentena.</summary>
    private bool IntentarReanudar()
    {
        if (!File.Exists(_rutaParte) && !File.Exists(_rutaEstado)) return false;
        var vale = false;
        try
        {
            if (File.Exists(_rutaParte) && File.Exists(_rutaEstado) && new FileInfo(_rutaParte).Length == Tam)
            {
                // Cuadra si es el mismo tamano y el mismo tamano de trozo (el tipo y la etiqueta de entonces dan igual).
                var bytes = File.ReadAllBytes(_rutaEstado);
                const int Fijo = 4 + 1 + 1 + 8 + 4 + 2;
                if (bytes.Length >= Fijo && bytes.AsSpan(0, 4).SequenceEqual(Magia) && bytes[4] == Version
                    && BitConverter.ToInt64(bytes, 6) == Tam && BitConverter.ToInt32(bytes, 14) == TamTrozo)
                {
                    var cabecera = Fijo + BitConverter.ToUInt16(bytes, 18);
                    if (bytes.Length == cabecera + _mapa.Length)
                    {
                        bytes.AsSpan(cabecera).CopyTo(_mapa);
                        // Los bits que sobran en el ultimo byte no cuentan.
                        var recibidos = 0;
                        for (var i = 0; i < NumTrozos; i++)
                            if (TieneTrozo(i))
                                recibidos++;
                        TrozosRecibidos = recibidos;
                        _desplazamientoMapa = cabecera;
                        vale = true;
                    }
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            vale = false;
        }

        if (!vale)
        {
            Array.Clear(_mapa);
            TrozosRecibidos = 0;
            if (File.Exists(_rutaParte)) _almacen.ACuarentena(_rutaParte, "parcial-viejo");
            if (File.Exists(_rutaEstado)) _almacen.ACuarentena(_rutaEstado, "parcial-viejo");
            return false;
        }

        _parte = new FileStream(_rutaParte, FileMode.Open, FileAccess.ReadWrite, FileShare.Read);
        _estado = new FileStream(_rutaEstado, FileMode.Open, FileAccess.ReadWrite, FileShare.Read);
        Reanudada = true;
        return true;
    }

    private void EmpezarDeCero()
    {
        var cabecera = Cabecera();
        _parte = new FileStream(_rutaParte, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.Read);
        _parte.SetLength(Tam);
        _estado = new FileStream(_rutaEstado, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.Read);
        _estado.Write(cabecera);
        _estado.Write(_mapa);
        _estado.Flush();
        _desplazamientoMapa = cabecera.Length;
    }

    private byte[] Cabecera()
    {
        var etiqueta = Encoding.UTF8.GetBytes(Etiqueta.Length > 512 ? Etiqueta[..512] : Etiqueta);
        using var m = new MemoryStream();
        using var w = new BinaryWriter(m);
        w.Write(Magia);
        w.Write(Version);
        w.Write((byte)Tipo);
        w.Write(Tam);
        w.Write(TamTrozo);
        w.Write((ushort)etiqueta.Length);
        w.Write(etiqueta);
        w.Flush();
        return m.ToArray();
    }
}
