using System.Buffers.Binary;
using System.Text;

namespace DDCoop.Nucleo.Protocolo;

// FORMATO DE LOS CAMPOS (todo little-endian):
//   u8/u16/u32/u64, i32/i64 ......... enteros de ancho fijo
//   f32 ............................. los 4 bytes IEEE-754 (se conserva el patron de bits, NaN incluido)
//   bool ............................ u8 que vale 0 o 1 (otro valor = error)
//   cadena .......................... u16 len + UTF-8 SIN terminador ni BOM (CJK y espacios finales se conservan)
//   bloque .......................... u32 len + bytes
//   lista ........................... u16 n + n elementos
//   opcional ........................ u8 (0 = ausente, 1 = presente) + valor si esta
//   Huella256 / IdBlob .............. 32 bytes crudos
//   IdCoven (Guid) .................. 16 bytes, orden de red (big-endian, como se escribe en texto)
//   IdJugador u16 · IdSesion u32 · UidHeroe i32 · IdLease u64 · IdDeposito u64 · IdPeticion u32
//   IdIntento u32 · Termino u32 · TripletaAzar 3 x u32
//   ConjuntoDeAzar .................. u8 esquema + u8 n + n x (cadena nombre + u32 estado), nombres en orden ordinal
//   enumerados ...................... u8 o u16 segun su tipo base; un valor desconocido NO es error
//                                     (lo decide la capa que lo usa): asi se pueden anadir valores.

internal static class Utf8
{
    /// <summary>UTF-8 sin BOM que LANZA ante bytes invalidos o sustitutos sueltos en vez de cambiarlos por U+FFFD.</summary>
    public static readonly UTF8Encoding Estricto = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
}

/// <summary>
/// Escritor binario de la carga de un mensaje. Crece solo hasta el limite de carga; pasado el limite lanza
/// <see cref="ProtocoloException"/> (<c>MensajeDemasiadoGrande</c>), nunca otra cosa.
/// </summary>
public sealed class EscritorBinario
{
    private readonly LimitesProtocolo _limites;
    private byte[] _bufer;
    private int _largo;

    public EscritorBinario(LimitesProtocolo? limites = null, int capacidadInicial = 256)
    {
        _limites = limites ?? LimitesProtocolo.PorDefecto;
        _bufer = new byte[Math.Max(16, capacidadInicial)];
    }

    public LimitesProtocolo Limites => _limites;
    public int Largo => _largo;
    public ReadOnlySpan<byte> Escrito => _bufer.AsSpan(0, _largo);
    public byte[] ABytes() => Escrito.ToArray();

    private Span<byte> Reservar(int n)
    {
        if (n < 0 || (long)_largo + n > _limites.MaxCarga)
            throw new ProtocoloException(CodigoErrorProtocolo.MensajeDemasiadoGrande,
                $"El mensaje pasa de {_limites.MaxCarga} bytes de carga.");
        if (_largo + n > _bufer.Length)
        {
            var nuevo = Math.Max(_bufer.Length * 2, _largo + n);
            Array.Resize(ref _bufer, Math.Min(nuevo, Math.Max(_limites.MaxCarga, _largo + n)));
        }

        var s = _bufer.AsSpan(_largo, n);
        _largo += n;
        return s;
    }

    public void U8(byte v) => Reservar(1)[0] = v;
    public void Bool(bool v) => U8(v ? (byte)1 : (byte)0);
    public void U16(ushort v) => BinaryPrimitives.WriteUInt16LittleEndian(Reservar(2), v);
    public void U32(uint v) => BinaryPrimitives.WriteUInt32LittleEndian(Reservar(4), v);
    public void U64(ulong v) => BinaryPrimitives.WriteUInt64LittleEndian(Reservar(8), v);
    public void I32(int v) => BinaryPrimitives.WriteInt32LittleEndian(Reservar(4), v);
    public void I64(long v) => BinaryPrimitives.WriteInt64LittleEndian(Reservar(8), v);
    public void F32(float v) => U32(BitConverter.SingleToUInt32Bits(v));

    /// <summary>u16 len + UTF-8. Una cadena nula o con sustitutos sueltos es un error del que escribe.</summary>
    public void Cadena(string v)
    {
        if (v is null)
            throw new ProtocoloException(CodigoErrorProtocolo.CadenaInvalida, "Cadena nula: un mensaje no lleva nulos.");
        int n;
        try
        {
            n = Utf8.Estricto.GetByteCount(v);
        }
        catch (EncoderFallbackException)
        {
            throw new ProtocoloException(CodigoErrorProtocolo.CadenaInvalida, "La cadena no se puede escribir en UTF-8.");
        }

        if (n > ushort.MaxValue || n > _limites.MaxBytesCadena)
            throw new ProtocoloException(CodigoErrorProtocolo.CadenaDemasiadoLarga,
                $"Cadena de {n} bytes; el limite es {Math.Min(ushort.MaxValue, _limites.MaxBytesCadena)}.");
        U16((ushort)n);
        Utf8.Estricto.GetBytes(v, Reservar(n));
    }

    /// <summary>u32 len + bytes.</summary>
    public void Bloque(ReadOnlySpan<byte> v)
    {
        if (v.Length > _limites.MaxBytesBloque)
            throw new ProtocoloException(CodigoErrorProtocolo.BloqueDemasiadoGrande,
                $"Bloque de {v.Length} bytes; el limite es {_limites.MaxBytesBloque}.");
        U32((uint)v.Length);
        v.CopyTo(Reservar(v.Length));
    }

    public void Huella(Huella256 h) => h.CopiarA(Reservar(Huella256.Tam));

    public void Guid16(Guid g)
    {
        if (!g.TryWriteBytes(Reservar(16), bigEndian: true, out _))
            throw new ProtocoloException(CodigoErrorProtocolo.ValorFueraDeRango, "No se pudo escribir el Guid.");
    }

    /// <summary>Cabecera de lista: u16 con el numero de elementos.</summary>
    public void Cuenta(int n)
    {
        if (n < 0 || n > ushort.MaxValue || n > _limites.MaxElementosLista)
            throw new ProtocoloException(CodigoErrorProtocolo.ListaDemasiadoLarga,
                $"Lista de {n} elementos; el limite es {Math.Min(ushort.MaxValue, _limites.MaxElementosLista)}.");
        U16((ushort)n);
    }

    public void Lista<T>(IReadOnlyList<T> elementos, Action<EscritorBinario, T> escribir)
    {
        if (elementos is null)
            throw new ProtocoloException(CodigoErrorProtocolo.ValorFueraDeRango, "Lista nula: un mensaje no lleva nulos.");
        Cuenta(elementos.Count);
        for (var i = 0; i < elementos.Count; i++) escribir(this, elementos[i]);
    }

    public void ListaCadenas(IReadOnlyList<string> elementos) => Lista(elementos, static (e, s) => e.Cadena(s));

    // --- identificadores con tipo ---
    public void Jugador(IdJugador v) => U16(v.Valor);
    public void Sesion(IdSesion v) => U32(v.Valor);
    public void Heroe(UidHeroe v) => I32(v.Valor);
    public void Lease(IdLease v) => U64(v.Valor);
    public void Deposito(IdDeposito v) => U64(v.Valor);
    public void Peticion(IdPeticion v) => U32(v.Valor);
    public void Intento(IdIntento v) => U32(v.Valor);
    public void Term(Termino v) => U32(v.Valor);
    public void Coven(IdCoven v) => Guid16(v.Valor);
    public void Blob(IdBlob v) => Huella(v.Sha256);

    public void Tripleta(TripletaAzar v)
    {
        U32(v.Reglas);
        U32(v.Anonimo);
        U32(v.Incursion);
    }

    /// <summary>[E2] El conjunto de generadores: <c>u8 esquema · u8 n · n x (cadena nombre · u32 estado)</c>, en su
    /// forma canonica (orden ordinal de nombre), que es como lo guarda <see cref="ConjuntoDeAzar"/>.</summary>
    public void Azar(ConjuntoDeAzar v)
    {
        if (v is null)
            throw new ProtocoloException(CodigoErrorProtocolo.ValorFueraDeRango, "Conjunto de azar nulo: un mensaje no lleva nulos.");
        U8(v.Esquema);
        U8((byte)v.Generadores.Count);
        foreach (var g in v.Generadores)
        {
            Cadena(g.Nombre);
            U32(g.Estado);
        }
    }

    // --- opcionales: u8 de presencia + valor ---
    private bool Presente(bool hay)
    {
        Bool(hay);
        return hay;
    }

    public void SesionOpc(IdSesion? v) { if (Presente(v.HasValue)) Sesion(v!.Value); }
    public void HeroeOpc(UidHeroe? v) { if (Presente(v.HasValue)) Heroe(v!.Value); }
    public void LeaseOpc(IdLease? v) { if (Presente(v.HasValue)) Lease(v!.Value); }
    public void DepositoOpc(IdDeposito? v) { if (Presente(v.HasValue)) Deposito(v!.Value); }
    public void BlobOpc(IdBlob? v) { if (Presente(v.HasValue)) Blob(v!.Value); }
    public void U32Opc(uint? v) { if (Presente(v.HasValue)) U32(v!.Value); }
}

/// <summary>
/// Lector binario de la carga de un mensaje. Cada lectura comprueba ANTES que los bytes existen; una longitud
/// que viene de la red se compara con el limite y con lo que queda de verdad antes de reservar nada. Solo lanza
/// <see cref="ProtocoloException"/>.
/// </summary>
public sealed class LectorBinario
{
    private readonly ReadOnlyMemory<byte> _datos;
    private readonly LimitesProtocolo _limites;
    private int _pos;

    public LectorBinario(ReadOnlyMemory<byte> datos, LimitesProtocolo? limites = null)
    {
        _datos = datos;
        _limites = limites ?? LimitesProtocolo.PorDefecto;
    }

    public LimitesProtocolo Limites => _limites;
    public int Posicion => _pos;
    public int Restantes => _datos.Length - _pos;
    public bool Fin => _pos >= _datos.Length;

    private ReadOnlySpan<byte> Tomar(int n)
    {
        if (n < 0 || n > Restantes)
            throw new ProtocoloException(CodigoErrorProtocolo.DatosInsuficientes,
                $"Se piden {n} bytes en la posicion {_pos} y quedan {Restantes}.");
        var s = _datos.Span.Slice(_pos, n);
        _pos += n;
        return s;
    }

    public byte U8() => Tomar(1)[0];

    public bool Bool()
    {
        var b = U8();
        if (b > 1)
            throw new ProtocoloException(CodigoErrorProtocolo.ValorFueraDeRango, $"Booleano con valor {b}.");
        return b == 1;
    }

    public ushort U16() => BinaryPrimitives.ReadUInt16LittleEndian(Tomar(2));
    public uint U32() => BinaryPrimitives.ReadUInt32LittleEndian(Tomar(4));
    public ulong U64() => BinaryPrimitives.ReadUInt64LittleEndian(Tomar(8));
    public int I32() => BinaryPrimitives.ReadInt32LittleEndian(Tomar(4));
    public long I64() => BinaryPrimitives.ReadInt64LittleEndian(Tomar(8));
    public float F32() => BitConverter.UInt32BitsToSingle(U32());

    public string Cadena()
    {
        int n = U16();
        if (n > _limites.MaxBytesCadena)
            throw new ProtocoloException(CodigoErrorProtocolo.CadenaDemasiadoLarga,
                $"Cadena de {n} bytes; el limite es {_limites.MaxBytesCadena}.");
        var bytes = Tomar(n);
        try
        {
            return Utf8.Estricto.GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            throw new ProtocoloException(CodigoErrorProtocolo.CadenaInvalida, "La cadena no es UTF-8 valido.");
        }
    }

    public byte[] Bloque()
    {
        var n = U32();
        if (n > (uint)_limites.MaxBytesBloque)
            throw new ProtocoloException(CodigoErrorProtocolo.BloqueDemasiadoGrande,
                $"Bloque de {n} bytes; el limite es {_limites.MaxBytesBloque}.");
        return Tomar((int)n).ToArray();
    }

    public Huella256 Huella() => Huella256.DeBytes(Tomar(Huella256.Tam));

    public Guid Guid16() => new(Tomar(16), bigEndian: true);

    /// <summary>Cabecera de lista. <paramref name="tamMinElemento"/> = bytes minimos que ocupa un elemento en el
    /// cable: una lista que promete mas elementos de los que caben en lo que queda se rechaza sin reservar.</summary>
    public int Cuenta(int tamMinElemento = 1)
    {
        int n = U16();
        if (n > _limites.MaxElementosLista)
            throw new ProtocoloException(CodigoErrorProtocolo.ListaDemasiadoLarga,
                $"Lista de {n} elementos; el limite es {_limites.MaxElementosLista}.");
        if ((long)n * Math.Max(1, tamMinElemento) > Restantes)
            throw new ProtocoloException(CodigoErrorProtocolo.DatosInsuficientes,
                $"La lista promete {n} elementos y solo quedan {Restantes} bytes.");
        return n;
    }

    public IReadOnlyList<T> Lista<T>(Func<LectorBinario, T> leer, int tamMinElemento = 1)
    {
        var n = Cuenta(tamMinElemento);
        if (n == 0) return [];
        var r = new T[n];
        for (var i = 0; i < n; i++) r[i] = leer(this);
        return r;
    }

    public IReadOnlyList<string> ListaCadenas() => Lista(static l => l.Cadena(), 2);

    /// <summary>Exige que no sobre nada (mensaje de la misma version que conocemos).</summary>
    public void ExigirFin()
    {
        if (!Fin)
            throw new ProtocoloException(CodigoErrorProtocolo.BasuraAlFinal, $"Sobran {Restantes} bytes tras el mensaje.");
    }

    // --- identificadores con tipo ---
    public IdJugador Jugador() => new(U16());
    public IdSesion Sesion() => new(U32());
    public UidHeroe Heroe() => new(I32());
    public IdLease Lease() => new(U64());
    public IdDeposito Deposito() => new(U64());
    public IdPeticion Peticion() => new(U32());
    public IdIntento Intento() => new(U32());
    public Termino Term() => new(U32());
    public IdCoven Coven() => new(Guid16());
    public IdBlob Blob() => new(Huella());

    public TripletaAzar Tripleta()
    {
        var r = U32();
        var a = U32();
        var i = U32();
        return new TripletaAzar(r, a, i);
    }

    /// <summary>[E2] El conjunto de generadores. Exige la forma canonica (nombres validos, sin repetir y en orden
    /// ordinal): cualquier otra cosa es <c>ValorFueraDeRango</c>. Un esquema que este binario no conoce se lee igual
    /// (lo decide quien lo usa).</summary>
    public ConjuntoDeAzar Azar()
    {
        var esquema = U8();
        var n = U8();
        if (n > ConjuntoDeAzar.MaxGeneradores)
            throw new ProtocoloException(CodigoErrorProtocolo.ValorFueraDeRango, $"Conjunto de azar con {n} generadores (maximo {ConjuntoDeAzar.MaxGeneradores}).");
        var generadores = new EstadoDeGenerador[n];
        for (var i = 0; i < n; i++)
        {
            var nombre = Cadena();
            if (!ConjuntoDeAzar.NombreValido(nombre) || (i > 0 && string.CompareOrdinal(generadores[i - 1].Nombre, nombre) >= 0))
                throw new ProtocoloException(CodigoErrorProtocolo.ValorFueraDeRango, "Conjunto de azar fuera de su forma canonica (nombre no valido, repetido o desordenado).");
            generadores[i] = new EstadoDeGenerador(nombre, U32());
        }

        return new ConjuntoDeAzar(esquema, generadores);
    }

    // --- opcionales ---
    public IdSesion? SesionOpc() => Bool() ? Sesion() : null;
    public UidHeroe? HeroeOpc() => Bool() ? Heroe() : null;
    public IdLease? LeaseOpc() => Bool() ? Lease() : null;
    public IdDeposito? DepositoOpc() => Bool() ? Deposito() : null;
    public IdBlob? BlobOpc() => Bool() ? Blob() : null;
    public uint? U32Opc() => Bool() ? U32() : null;
}
