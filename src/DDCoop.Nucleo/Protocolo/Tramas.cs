using System.Buffers.Binary;

namespace DDCoop.Nucleo.Protocolo;

/// <summary>
/// Una trama del cable: <c>[u32 len][u8 canal][u16 tipo][u16 schemaVer][u32 seq][carga]</c>, little-endian.
/// <c>len</c> cuenta lo que viene DESPUES de el (9 bytes de cabecera + la carga), asi que una trama ocupa
/// <c>4 + len</c> bytes. <c>seq</c> es el contador de tramas de ESA conexion y ESE sentido: empieza en 1 y sube
/// de uno en uno, sin huecos, sea cual sea el canal (lo pone el transporte al escribir; el receptor corta la
/// conexion si no cuadra). No confundir con los seq de orden total que van DENTRO de algunos mensajes
/// (townSeq, seq de incursion): esos los asigna el Guardian o el anfitrion.
/// </summary>
public readonly record struct Trama(Canal Canal, TipoMensaje Tipo, ushort VersionEsquema, uint Seq, ReadOnlyMemory<byte> Carga);

public enum EstadoLectura
{
    /// <summary>Hay una trama entera y bien formada.</summary>
    Completa,

    /// <summary>Todavia no han llegado todos los bytes. No es un error.</summary>
    FaltanDatos,

    /// <summary>La cabecera es invalida: la conexion ya no se puede resincronizar y hay que cerrarla.</summary>
    Error,
}

/// <summary>Codificacion y lectura de tramas sueltas. No guarda estado.</summary>
public static class CodecDeTramas
{
    /// <summary>Bytes del campo <c>len</c>.</summary>
    public const int TamPrefijo = 4;

    /// <summary>Bytes de cabecera que cuenta <c>len</c>: canal (1) + tipo (2) + schemaVer (2) + seq (4).</summary>
    public const int TamCabecera = 9;

    /// <summary>La trama mas corta posible (carga vacia).</summary>
    public const int TamMinimoTrama = TamPrefijo + TamCabecera;

    /// <summary>Serializa una trama. Lanza <see cref="ProtocoloException"/> si la cabecera no es valida o no cabe.</summary>
    public static byte[] Codificar(in Trama trama, LimitesProtocolo? limites = null)
    {
        limites ??= LimitesProtocolo.PorDefecto;
        var len = (long)TamCabecera + trama.Carga.Length;
        if (len > limites.MaxLongitudTrama)
            throw new ProtocoloException(CodigoErrorProtocolo.TramaDemasiadoGrande,
                $"Trama de {len} bytes; el limite es {limites.MaxLongitudTrama}.");
        var error = ValidarCabecera((byte)trama.Canal, (ushort)trama.Tipo, trama.VersionEsquema);
        if (error.Hay) throw new ProtocoloException(error.Codigo, error.Texto);

        var b = new byte[TamPrefijo + (int)len];
        BinaryPrimitives.WriteUInt32LittleEndian(b, (uint)len);
        b[4] = (byte)trama.Canal;
        BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(5), (ushort)trama.Tipo);
        BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(7), trama.VersionEsquema);
        BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(9), trama.Seq);
        trama.Carga.Span.CopyTo(b.AsSpan(TamMinimoTrama));
        return b;
    }

    /// <summary>
    /// Intenta leer UNA trama del principio de <paramref name="datos"/>. No lanza nunca. La carga devuelta es
    /// una vista de <paramref name="datos"/> (no se copia): vale mientras viva ese bufer.
    /// Una longitud fuera de limites se rechaza con solo 4 bytes; la cabecera, en cuanto hay 13.
    /// </summary>
    public static EstadoLectura IntentarLeer(ReadOnlyMemory<byte> datos, LimitesProtocolo? limites,
        out Trama trama, out int consumidos, out ErrorProtocolo error)
    {
        limites ??= LimitesProtocolo.PorDefecto;
        trama = default;
        consumidos = 0;
        error = ErrorProtocolo.Ninguno;
        var s = datos.Span;
        if (s.Length < TamPrefijo) return EstadoLectura.FaltanDatos;

        var len = BinaryPrimitives.ReadUInt32LittleEndian(s);
        if (len < TamCabecera)
        {
            error = new ErrorProtocolo(CodigoErrorProtocolo.TramaDemasiadoCorta,
                $"La trama declara {len} bytes y la cabecera sola son {TamCabecera}.");
            return EstadoLectura.Error;
        }

        if (len > (uint)limites.MaxLongitudTrama)
        {
            error = new ErrorProtocolo(CodigoErrorProtocolo.TramaDemasiadoGrande,
                $"La trama declara {len} bytes; el limite es {limites.MaxLongitudTrama}.");
            return EstadoLectura.Error;
        }

        if (s.Length < TamMinimoTrama) return EstadoLectura.FaltanDatos;

        var canal = s[4];
        var tipo = BinaryPrimitives.ReadUInt16LittleEndian(s[5..]);
        var version = BinaryPrimitives.ReadUInt16LittleEndian(s[7..]);
        var seq = BinaryPrimitives.ReadUInt32LittleEndian(s[9..]);
        error = ValidarCabecera(canal, tipo, version);
        if (error.Hay) return EstadoLectura.Error;

        var total = TamPrefijo + (int)len;
        if (s.Length < total) return EstadoLectura.FaltanDatos;

        trama = new Trama((Canal)canal, (TipoMensaje)tipo, version, seq, datos.Slice(TamMinimoTrama, (int)len - TamCabecera));
        consumidos = total;
        return EstadoLectura.Completa;
    }

    private static ErrorProtocolo ValidarCabecera(byte canal, ushort tipo, ushort version)
    {
        if (canal > (byte)Canal.Cosmetico)
            return new ErrorProtocolo(CodigoErrorProtocolo.CanalInvalido, $"Canal {canal} fuera de 0..2.");
        if (tipo == 0)
            return new ErrorProtocolo(CodigoErrorProtocolo.TipoInvalido, "El tipo 0 no existe.");
        if (version == 0)
            return new ErrorProtocolo(CodigoErrorProtocolo.VersionInvalida, "schemaVer 0 no existe: empiezan en 1.");
        return ErrorProtocolo.Ninguno;
    }
}

/// <summary>
/// Trocea un flujo de bytes (lo que va saliendo de un socket, en pedazos de cualquier tamano) en tramas.
/// Uso: <c>Agregar(pedazo)</c> y luego <c>Siguiente</c> en bucle hasta que deje de dar <c>Completa</c>.
/// No lanza nunca. Tras un <c>Error</c> queda roto para siempre (la conexion se cierra). No es seguro entre
/// hilos: una instancia por conexion.
/// </summary>
public sealed class Desentramador
{
    private readonly LimitesProtocolo _limites;
    private byte[] _bufer = new byte[4096];
    private int _inicio;
    private int _fin;
    private ErrorProtocolo _roto = ErrorProtocolo.Ninguno;

    public Desentramador(LimitesProtocolo? limites = null) => _limites = limites ?? LimitesProtocolo.PorDefecto;

    /// <summary>Bytes recibidos que aun no forman una trama entera.</summary>
    public int Pendientes => _fin - _inicio;

    public bool Roto => _roto.Hay;

    /// <summary>
    /// Anade bytes recien recibidos. Devuelve false (y queda roto) si el que llama acumula sin consumir mas de
    /// dos tramas maximas: es un error de uso o un par que inunda, y en los dos casos se corta.
    /// </summary>
    public bool Agregar(ReadOnlySpan<byte> datos)
    {
        if (_roto.Hay) return false;
        var tope = 2L * (CodecDeTramas.TamPrefijo + _limites.MaxLongitudTrama);
        if ((long)Pendientes + datos.Length > tope)
        {
            _roto = new ErrorProtocolo(CodigoErrorProtocolo.TramaDemasiadoGrande,
                $"Se acumulan {(long)Pendientes + datos.Length} bytes sin consumir; el tope es {tope}.");
            return false;
        }

        if (_fin + datos.Length > _bufer.Length)
        {
            var pendientes = Pendientes;
            if (pendientes + datos.Length > _bufer.Length)
            {
                var nuevo = new byte[Math.Max(_bufer.Length * 2, pendientes + datos.Length)];
                _bufer.AsSpan(_inicio, pendientes).CopyTo(nuevo);
                _bufer = nuevo;
            }
            else
            {
                _bufer.AsSpan(_inicio, pendientes).CopyTo(_bufer);
            }

            _inicio = 0;
            _fin = pendientes;
        }

        datos.CopyTo(_bufer.AsSpan(_fin));
        _fin += datos.Length;
        return true;
    }

    /// <summary>Saca la siguiente trama entera, si la hay. La carga es una COPIA: sobrevive al bufer interno.</summary>
    public EstadoLectura Siguiente(out Trama trama, out ErrorProtocolo error)
    {
        trama = default;
        if (_roto.Hay)
        {
            error = _roto;
            return EstadoLectura.Error;
        }

        var estado = CodecDeTramas.IntentarLeer(_bufer.AsMemory(_inicio, Pendientes), _limites, out var vista, out var consumidos, out error);
        switch (estado)
        {
            case EstadoLectura.Completa:
                trama = vista with { Carga = vista.Carga.ToArray() };
                _inicio += consumidos;
                if (_inicio == _fin) _inicio = _fin = 0;
                break;
            case EstadoLectura.Error:
                _roto = error;
                break;
        }

        return estado;
    }
}

/// <summary>Lo que hay que saber de un tipo de mensaje sin tener una instancia.</summary>
/// <param name="Tipo">Numero de tipo en el cable.</param>
/// <param name="Version">schemaVer con el que ESTE binario escribe el mensaje (empieza en 1).</param>
/// <param name="Canal">Canal por el que viaja siempre.</param>
/// <param name="Nombre">Nombre del catalogo de ARQUITECTURA 3.6 (o el de la extension), para registros.</param>
public sealed record DescriptorMensaje(TipoMensaje Tipo, ushort Version, Canal Canal, string Nombre)
{
    /// <summary>Grupo del catalogo (0x0 a 0x6): el byte alto del tipo.</summary>
    public byte Grupo => (byte)((ushort)Tipo >> 8);
}

/// <summary>Un mensaje del protocolo. Todos son registros inmutables de <c>DDCoop.Nucleo.Protocolo</c>.</summary>
public interface IMensaje
{
    /// <summary>Descriptor de su tipo (el mismo objeto para todas las instancias).</summary>
    DescriptorMensaje Info { get; }

    /// <summary>Escribe la carga con el schemaVer actual. Solo lanza <see cref="ProtocoloException"/>.</summary>
    void Escribir(EscritorBinario e);
}

/// <summary>
/// Contrato estatico de cada mensaje: su descriptor y su lector. REGLAS DE EVOLUCION (schemaVer por mensaje):
/// 1) una version nueva solo ANADE campos AL FINAL; 2) <c>Leer</c> recibe la version con la que hay que leer
/// (nunca mayor que <c>Descriptor.Version</c>) y pone valores por defecto a los campos que esa version no traia;
/// 3) si llega una version MAYOR que la conocida se leen los campos conocidos y se ignora el resto.
/// <c>Leer</c> solo lanza <see cref="ProtocoloException"/>.
/// </summary>
public interface IMensaje<TSelf> : IMensaje where TSelf : IMensaje<TSelf>
{
    static abstract DescriptorMensaje Descriptor { get; }
    static abstract TSelf Leer(LectorBinario l, ushort version);
    DescriptorMensaje IMensaje.Info => TSelf.Descriptor;
}

/// <summary>Resultado de decodificar la carga de una trama. Nunca es una excepcion.</summary>
/// <param name="Mensaje">El mensaje, o null si hubo error.</param>
/// <param name="Error">Por que no se pudo (o <c>Ninguno</c>).</param>
/// <param name="VersionMayor">True si el emisor usa un schemaVer mayor que el nuestro: se leyo lo conocido y se
/// ignoro el resto.</param>
public readonly record struct ResultadoDecodificacion(IMensaje? Mensaje, ErrorProtocolo Error, bool VersionMayor)
{
    public bool Ok => Mensaje is not null;
}

/// <summary>
/// Tabla tipo -> codec. Es la unica puerta para pasar de bytes a mensajes y al reves. La instancia
/// <see cref="Predeterminado"/> lleva TODO el catalogo; las pruebas pueden montar otra.
/// </summary>
public sealed class RegistroDeMensajes
{
    private delegate IMensaje Lector(LectorBinario l, ushort version);

    private sealed record Entrada(DescriptorMensaje Descriptor, Lector Leer, Type Clase);

    private readonly Dictionary<TipoMensaje, Entrada> _porTipo = new();

    /// <summary>El catalogo completo (grupos 0x0 a 0x6). Inmutable de hecho: no registrar nada mas en el.</summary>
    public static RegistroDeMensajes Predeterminado { get; } = Catalogo.Crear();

    public void Registrar<T>() where T : IMensaje<T>
    {
        var d = T.Descriptor;
        if (d.Tipo == 0 || d.Version == 0)
            throw new InvalidOperationException($"{typeof(T).Name}: descriptor invalido (tipo o version 0).");
        if (!_porTipo.TryAdd(d.Tipo, new Entrada(d, static (l, v) => T.Leer(l, v), typeof(T))))
            throw new InvalidOperationException($"El tipo 0x{(ushort)d.Tipo:X4} ya esta registrado ({_porTipo[d.Tipo].Clase.Name}).");
    }

    public IReadOnlyCollection<DescriptorMensaje> Descriptores => _porTipo.Values.Select(e => e.Descriptor).ToArray();

    /// <summary>Clases CLR registradas (para las pruebas de cobertura del catalogo).</summary>
    public IReadOnlyCollection<Type> Clases => _porTipo.Values.Select(e => e.Clase).ToArray();

    public bool Conoce(TipoMensaje tipo) => _porTipo.ContainsKey(tipo);

    public DescriptorMensaje? Descriptor(TipoMensaje tipo) => _porTipo.TryGetValue(tipo, out var e) ? e.Descriptor : null;

    public Type? Clase(TipoMensaje tipo) => _porTipo.TryGetValue(tipo, out var e) ? e.Clase : null;

    /// <summary>Carga del mensaje con su schemaVer actual. Lanza <see cref="ProtocoloException"/> si no cabe o
    /// lleva algo que no se puede escribir (cadena nula, lista demasiado larga...).</summary>
    public byte[] CodificarCarga(IMensaje mensaje, LimitesProtocolo? limites = null)
    {
        var e = new EscritorBinario(limites);
        mensaje.Escribir(e);
        return e.ABytes();
    }

    /// <summary>Mensaje -> trama lista para <see cref="CodecDeTramas.Codificar"/>. El seq lo pone el transporte.</summary>
    public Trama Entramar(IMensaje mensaje, uint seq, LimitesProtocolo? limites = null)
    {
        var d = mensaje.Info;
        return new Trama(d.Canal, d.Tipo, d.Version, seq, CodificarCarga(mensaje, limites));
    }

    /// <summary>Mensaje -> bytes de la trama entera.</summary>
    public byte[] CodificarTrama(IMensaje mensaje, uint seq, LimitesProtocolo? limites = null) =>
        CodecDeTramas.Codificar(Entramar(mensaje, seq, limites), limites);

    /// <summary>
    /// Trama -> mensaje. NO LANZA NUNCA: cualquier problema vuelve en <c>Error</c>. Casos:
    /// tipo que no esta en la tabla = <c>TipoDesconocido</c> (no fatal: el que llama lo anota y sigue);
    /// canal distinto del registrado = <c>CanalIncorrecto</c>; version mayor = se lee lo conocido y
    /// <c>VersionMayor</c> = true; misma version con bytes de sobra = <c>BasuraAlFinal</c>.
    /// </summary>
    public ResultadoDecodificacion Decodificar(in Trama trama, LimitesProtocolo? limites = null)
    {
        if (!_porTipo.TryGetValue(trama.Tipo, out var entrada))
            return Fallo(CodigoErrorProtocolo.TipoDesconocido, $"Tipo 0x{(ushort)trama.Tipo:X4} desconocido.");
        var d = entrada.Descriptor;
        if (trama.VersionEsquema == 0)
            return Fallo(CodigoErrorProtocolo.VersionInvalida, $"{d.Nombre}: schemaVer 0.");
        if (trama.Canal != d.Canal)
            return Fallo(CodigoErrorProtocolo.CanalIncorrecto, $"{d.Nombre} llego por el canal {(byte)trama.Canal} y va por el {(byte)d.Canal}.");

        var mayor = trama.VersionEsquema > d.Version;
        var lector = new LectorBinario(trama.Carga, limites);
        try
        {
            var mensaje = entrada.Leer(lector, mayor ? d.Version : trama.VersionEsquema);
            if (!mayor && !lector.Fin)
                return Fallo(CodigoErrorProtocolo.BasuraAlFinal, $"{d.Nombre}: sobran {lector.Restantes} bytes.");
            return new ResultadoDecodificacion(mensaje, ErrorProtocolo.Ninguno, mayor);
        }
        catch (ProtocoloException ex)
        {
            return Fallo(ex.Codigo, $"{d.Nombre}: {ex.Message}");
        }
    }

    private static ResultadoDecodificacion Fallo(CodigoErrorProtocolo codigo, string texto) =>
        new(null, new ErrorProtocolo(codigo, texto), false);
}
