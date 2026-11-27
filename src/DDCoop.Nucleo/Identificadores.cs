namespace DDCoop.Nucleo;

// Identificadores CON TIPO. Regla: ningun componente pasa un entero "pelado" para decir jugador, sesion,
// heroe, reserva... El compilador impide asi confundir un uid de heroe con un indice de ranura (regla 1 de
// ARQUITECTURA 3.2: "nada referencia a un heroe por indice de ranura").
// Tamano en el cable de cada uno: ver EscritorBinario / LectorBinario.

/// <summary>Jugador (= demonio) dentro de la partida compartida. u16 en el cable. 0 = ninguno / sin asignar /
/// "SIN DUENO". Lo asigna el Guardian en WELCOME y es PERSISTENTE (se guarda en el diario): el mismo jugador
/// vuelve con el mismo id. El id mas bajo vivo gana la eleccion de Guardian.</summary>
public readonly record struct IdJugador(ushort Valor) : IComparable<IdJugador>
{
    public static readonly IdJugador Ninguno = new(0);
    public bool EsNinguno => Valor == 0;
    public int CompareTo(IdJugador otro) => Valor.CompareTo(otro.Valor);
    public override string ToString() => EsNinguno ? "J-" : "J" + Valor;
}

/// <summary>Sesion de expedicion. u32 en el cable. 0 = ninguna. En la v1 siempre vale 1, pero TODO mensaje de
/// incursion la lleva y el receptor la valida (regla 2 de ARQUITECTURA 3.2).</summary>
public readonly record struct IdSesion(uint Valor)
{
    public static readonly IdSesion Ninguna = new(0);
    public static readonly IdSesion Primera = new(1);
    public bool EsNinguna => Valor == 0;
    public override string ToString() => "S" + Valor;
}

/// <summary>Identificador unico de un heroe en el plantel. i32 en el cable. [FICHERO] es el entero con el que
/// el juego indexa `persist.roster.json` (visto: 1, 2, 7, 8). No se reserva ningun valor centinela: donde un
/// heroe es opcional se usa <c>UidHeroe?</c>.</summary>
public readonly record struct UidHeroe(int Valor)
{
    public override string ToString() => "H" + Valor;
}

/// <summary>Reserva (lease) concedida por el Guardian: de heroes para una expedicion o de un objeto del pueblo.
/// u64 en el cable. Se compone como (termino &lt;&lt; 32) | contador para que dos Guardianes de terminos
/// distintos nunca repitan uno.</summary>
public readonly record struct IdLease(ulong Valor)
{
    public static IdLease Componer(Termino termino, uint contador) => new(((ulong)termino.Valor << 32) | contador);
    public override string ToString() => "L" + Valor.ToString("x");
}

/// <summary>Deposito en garantia de moneda. u64 en el cable, compuesto igual que <see cref="IdLease"/>.</summary>
public readonly record struct IdDeposito(ulong Valor)
{
    public static IdDeposito Componer(Termino termino, uint contador) => new(((ulong)termino.Valor << 32) | contador);
    public override string ToString() => "D" + Valor.ToString("x");
}

/// <summary>Numero de peticion elegido por el CLIENTE para casar la respuesta con la pregunta. u32. Unico por
/// jugador mientras dure su enlace con el Guardian.</summary>
public readonly record struct IdPeticion(uint Valor)
{
    public override string ToString() => "P" + Valor;
}

/// <summary>Numero de intencion de pueblo (TOWN_INTENT), elegido por el cliente. u32.</summary>
public readonly record struct IdIntento(uint Valor)
{
    public override string ToString() => "I" + Valor;
}

/// <summary>Termino del Guardian: contador monotono que sube en cada eleccion. u32. Un mensaje de un termino
/// menor que el conocido viene de un Guardian depuesto y se ignora.</summary>
public readonly record struct Termino(uint Valor) : IComparable<Termino>
{
    public static readonly Termino Cero = new(0);
    public Termino Siguiente => new(checked(Valor + 1));
    public int CompareTo(Termino otro) => Valor.CompareTo(otro.Valor);
    public static bool operator <(Termino a, Termino b) => a.Valor < b.Valor;
    public static bool operator >(Termino a, Termino b) => a.Valor > b.Valor;
    public static bool operator <=(Termino a, Termino b) => a.Valor <= b.Valor;
    public static bool operator >=(Termino a, Termino b) => a.Valor >= b.Valor;
    public override string ToString() => "T" + Valor;
}

/// <summary>Identidad de la partida compartida ("coven"). 16 bytes en el cable. La genera quien crea la partida;
/// <c>Guid.Empty</c> = "cualquiera" (un aspirante que aun no pertenece a ninguna).</summary>
public readonly record struct IdCoven(Guid Valor)
{
    public static readonly IdCoven Ninguno = new(Guid.Empty);
    public bool EsNinguno => Valor == Guid.Empty;
    public override string ToString() => Valor.ToString("N")[..8];
}

/// <summary>Blob direccionado por contenido: el identificador ES el SHA-256 de sus bytes (32 bytes en el cable).
/// [DECISION] `blobId` y `sha256` del catalogo 3.6 se funden en este unico campo.</summary>
public readonly record struct IdBlob(Huella256 Sha256)
{
    public static IdBlob De(ReadOnlySpan<byte> contenido) => new(Huella256.Calcular(contenido));
    public override string ToString() => "B" + Sha256.AHex()[..12];
}

/// <summary>Conexion de transporte. LOCAL a un proceso: jamas viaja por la red.</summary>
public readonly record struct IdConexion(long Valor)
{
    public override string ToString() => "C" + Valor;
}

/// <summary>Direccion de red. `Host` es una IP literal o un nombre; en pruebas SIEMPRE 127.0.0.1. Puerto 0 al
/// escuchar = que el sistema elija uno efimero.</summary>
public readonly record struct PuntoFinal(string Host, int Puerto)
{
    public override string ToString() => Host + ":" + Puerto;
}

/// <summary>Los tres estados del azar del juego que se sellan en cada accion (regla 3 de ARQUITECTURA 3.6):
/// generador `Rules`, generador anonimo y semilla de la incursion. 3 x u32 en el cable. El demonio no sabe que
/// significan: los lee y los escribe a traves de <c>IJuego</c>. [E3a] Ya no la lleva NINGUN mensaje (todos usan
/// <see cref="ConjuntoDeAzar"/>); se conserva el tipo y su lectura / escritura.</summary>
public readonly record struct TripletaAzar(uint Reglas, uint Anonimo, uint Incursion)
{
    public override string ToString() => $"{Reglas:x8}/{Anonimo:x8}/{Incursion:x8}";
}

/// <summary>Un generador de azar del juego por su NOMBRE y su estado (un entero de 32 bits).</summary>
public readonly record struct EstadoDeGenerador(string Nombre, uint Estado)
{
    public override string ToString() => $"{Nombre}={Estado}";
}

/// <summary>
/// [E2] EL CONJUNTO DE GENERADORES de azar del juego que se lee y se sella junto (ARQUITECTURA-v2 seccion 0, C-2):
/// sustituye a la <see cref="TripletaAzar"/> de la v1 en <c>IJuego</c> y viaja con el perfil publicado. Lleva
/// VERSION DE ESQUEMA y cada generador va por su NOMBRE, no por su posicion: cuales hay depende del momento
/// (<c>battle</c> solo existe dentro de una incursion) y de lo que la ingenieria inversa vaya situando. El demonio no
/// sabe que significan: los lee y los escribe a traves de <c>IJuego</c>.
/// FORMA CANONICA: nombres en <c>[a-z0-9_]</c>, de 1 a <see cref="MaxNombre"/> caracteres, sin repetir y en orden
/// ORDINAL; asi dos conjuntos iguales dan los mismos bytes. En el cable:
/// <c>u8 esquema · u8 n · n x (cadena nombre · u32 estado)</c>.
/// [E3a] Tambien lo llevan ya los mensajes de expedicion (RAID_COMMIT el que todos sellan; RAID_BARRIER el posterior).
/// </summary>
public sealed class ConjuntoDeAzar : IEquatable<ConjuntoDeAzar>
{
    /// <summary>Esquema 1: nombres de <see cref="Nombres"/>; estado = el u32 del generador Park-Miller.</summary>
    public const byte EsquemaActual = 1;
    public const int MaxGeneradores = 16;
    public const int MaxNombre = 24;

    /// <summary>Nombres del esquema 1 (los mismos que usa el agente dentro del juego: orden <c>azar</c>).</summary>
    public static class Nombres
    {
        /// <summary>El generador de reglas, global.</summary>
        public const string Rules = "rules";

        /// <summary>El generador de presentacion (ladridos...), global y callado: no sale en el registro del juego.</summary>
        public const string Presentacion = "presentacion";
        public const string Anonimo = "anonimo";

        /// <summary>El del combate: cuelga de la INCURSION (existe en toda ella, tambien fuera de combate [MEDIDO
        /// en E2]); en el menu y en el pueblo no existe.</summary>
        public const string Battle = "battle";
    }

    /// <summary>[H4b, 2026-10-07] ¿Lo compara la BARRERA? Todos SI salvo el de PRESENTACION, que se sigue SELLANDO en
    /// cada COMMIT (viaja en el conjunto previo y en el posterior) pero NO se compara: su estado entre dos commits
    /// depende de CUANTAS veces echa a andar o se para el grupo, de los fotogramas pintados... (ladridos, antorcha
    /// pintada), que no son entrada de juego; [MEDIDO, e2e_h4 2026-10-07] dos juegos con las mismas ordenes y el mismo
    /// `rules`, la misma huella y el mismo resumen acabaron con distinto `presentacion` y la barrera lo cantaba como
    /// desincronizacion. Con los 9 parches «usar presentacion» de la compilacion, `Rules` ya no depende de el en la
    /// mazmorra ni en el combate (`..\Darkest Laboratorio\investigacion\re\azar\INFORME.md` 3.2-3.3). Si una diferencia
    /// suya tuviera alguna consecuencia de JUEGO, la barrera la sigue viendo en `rules`, `battle`, `anonimo`, el
    /// resumen del tramo o la huella de la partida. Ver docs\DISENO-EXPEDICION.md (seccion 0.0, H4b).</summary>
    public static bool SeComparaEnLaBarrera(string nombre) => nombre != Nombres.Presentacion;

    public static ConjuntoDeAzar Vacio { get; } = new(EsquemaActual, []);

    public byte Esquema { get; }

    /// <summary>En orden ordinal de nombre.</summary>
    public IReadOnlyList<EstadoDeGenerador> Generadores { get; }

    /// <summary>Lanza <see cref="ArgumentException"/> si un nombre no es canonico, se repite o hay demasiados.</summary>
    public ConjuntoDeAzar(byte esquema, IEnumerable<EstadoDeGenerador> generadores)
    {
        ArgumentNullException.ThrowIfNull(generadores);
        var lista = generadores.OrderBy(g => g.Nombre, StringComparer.Ordinal).ToArray();
        if (lista.Length > MaxGeneradores) throw new ArgumentException($"Un conjunto de azar lleva como mucho {MaxGeneradores} generadores.");
        for (var i = 0; i < lista.Length; i++)
        {
            if (!NombreValido(lista[i].Nombre)) throw new ArgumentException($"Nombre de generador no valido: «{lista[i].Nombre}».");
            if (i > 0 && lista[i].Nombre == lista[i - 1].Nombre) throw new ArgumentException($"Generador repetido: «{lista[i].Nombre}».");
        }

        Esquema = esquema;
        Generadores = lista;
    }

    /// <summary>Un conjunto del esquema actual.</summary>
    public static ConjuntoDeAzar De(params (string Nombre, uint Estado)[] generadores) =>
        new(EsquemaActual, generadores.Select(g => new EstadoDeGenerador(g.Nombre, g.Estado)));

    public static bool NombreValido(string? nombre) =>
        nombre is { Length: >= 1 and <= MaxNombre } && nombre.All(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '_');

    public bool EsVacio => Generadores.Count == 0;

    /// <summary>El estado de ese generador, o null si el conjunto no lo trae.</summary>
    public uint? this[string nombre]
    {
        get
        {
            foreach (var g in Generadores)
                if (g.Nombre == nombre) return g.Estado;
            return null;
        }
    }

    public bool Equals(ConjuntoDeAzar? otro) =>
        otro is not null && Esquema == otro.Esquema && Generadores.SequenceEqual(otro.Generadores);

    public override bool Equals(object? obj) => Equals(obj as ConjuntoDeAzar);

    public override int GetHashCode()
    {
        var h = new HashCode();
        h.Add(Esquema);
        foreach (var g in Generadores) h.Add(g);
        return h.ToHashCode();
    }

    public static bool operator ==(ConjuntoDeAzar? a, ConjuntoDeAzar? b) => a is null ? b is null : a.Equals(b);
    public static bool operator !=(ConjuntoDeAzar? a, ConjuntoDeAzar? b) => !(a == b);

    /// <summary><c>v1{anonimo=1 rules=2}</c>: tambien es la forma de la consola del demonio.</summary>
    public override string ToString() => $"v{Esquema}{{{string.Join(' ', Generadores)}}}";
}
