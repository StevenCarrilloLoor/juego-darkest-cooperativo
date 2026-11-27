using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace DDCoop.Nucleo.Componentes;

// ---------------------------------------------------------------------------------------------------------
// [E3a] LA EXPEDICION POR DECISIONES: lo que el demonio y IJuego se dicen (docs\DISENO-EXPEDICION.md).
// Aqui estan las piezas PURAS (sin E/S): el punto en que se para un juego, el resumen de un tramo, la captura de
// turno, la pausa de un juego, el reparto de heroes y la comparacion de barreras. El coordinador que las usa vive
// en DDCoop.Demonio (Expedicion.cs); el doble que las simula, en Dobles (JuegoDoble + CombateSimulado).
// CERO datos del juego: ni nombres de pantalla, ni lineas de su registro. Eso lo sabe la implementacion de IJuego.
// ---------------------------------------------------------------------------------------------------------

/// <summary>
/// EL RESUMEN DE UN TRAMO: la secuencia NORMALIZADA de lo que el registro del juego dijo entre dos puntos, y su
/// huella. Lo PRODUCE <c>IJuego</c> (que lineas entran y como se normaliza cada una es su contrato: seccion 4 de
/// docs\DISENO-EXPEDICION.md); el demonio solo lo compara: dos juegos que han hecho lo mismo dan las MISMAS lineas
/// en el MISMO orden. Reglas que si se imponen aqui, para que la huella sea la misma en todas las maquinas:
/// cada linea va en ASCII imprimible (0x20..0x7E; cualquier otro caracter se cambia por «?»: nada de texto
/// traducido), sin espacios al principio ni al final, y las vacias se quitan.
/// Huella = SHA-256 de <c>u8 esquema · u32 n · n x (u32 largo · bytes ASCII)</c>, little-endian.
/// </summary>
public sealed class ResumenDeTramo : IEquatable<ResumenDeTramo>
{
    /// <summary>Esquema 1: las clases de linea de la seccion 4 de docs\DISENO-EXPEDICION.md.</summary>
    public const byte EsquemaActual = 1;

    /// <summary>Lineas que viajan en RAID_BARRIER (la huella cubre TODAS, viajen o no).</summary>
    public const int MaxLineasEnElCable = 256;

    /// <summary>Caracteres de cada linea que viajan en RAID_BARRIER.</summary>
    public const int MaxCaracteresEnElCable = 200;

    public static ResumenDeTramo Vacio { get; } = new(EsquemaActual, []);

    public byte Esquema { get; }
    public IReadOnlyList<string> Lineas { get; }
    public Huella256 Huella { get; }

    public ResumenDeTramo(byte esquema, IEnumerable<string> lineas)
    {
        ArgumentNullException.ThrowIfNull(lineas);
        Esquema = esquema;
        Lineas = lineas.Select(Normalizar).Where(l => l.Length > 0).ToArray();
        Huella = Calcular(esquema, Lineas);
    }

    /// <summary>Un resumen del esquema actual.</summary>
    public static ResumenDeTramo De(params string[] lineas) => new(EsquemaActual, lineas);

    /// <summary>ASCII imprimible y sin espacios en los extremos.</summary>
    public static string Normalizar(string? linea)
    {
        if (string.IsNullOrEmpty(linea)) return "";
        var limpia = linea.Trim();
        if (limpia.All(c => c is >= ' ' and <= '~')) return limpia;
        return string.Create(limpia.Length, limpia, static (destino, origen) =>
        {
            for (var i = 0; i < origen.Length; i++) destino[i] = origen[i] is >= ' ' and <= '~' ? origen[i] : '?';
        }).Trim();
    }

    /// <summary>La huella de esas lineas YA normalizadas.</summary>
    public static Huella256 Calcular(byte esquema, IReadOnlyList<string> lineas)
    {
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Span<byte> cabecera = stackalloc byte[5];
        cabecera[0] = esquema;
        BinaryPrimitives.WriteUInt32LittleEndian(cabecera[1..], (uint)lineas.Count);
        sha.AppendData(cabecera);
        Span<byte> largo = stackalloc byte[4];
        foreach (var linea in lineas)
        {
            var bytes = Encoding.ASCII.GetBytes(linea);
            BinaryPrimitives.WriteUInt32LittleEndian(largo, (uint)bytes.Length);
            sha.AppendData(largo);
            sha.AppendData(bytes);
        }

        Span<byte> h = stackalloc byte[Huella256.Tam];
        sha.GetHashAndReset(h);
        return Huella256.DeBytes(h);
    }

    /// <summary>Lo que viaja en la barrera: las primeras lineas, recortadas.</summary>
    public IReadOnlyList<string> ParaElCable() =>
        Lineas.Take(MaxLineasEnElCable).Select(l => l.Length > MaxCaracteresEnElCable ? l[..MaxCaracteresEnElCable] : l).ToArray();

    /// <summary>
    /// La primera linea en que difieren dos listas (las que viajaron en dos barreras), o null si una no contradice a
    /// la otra en lo que viajo. Si una se acaba antes, la diferencia esta en ese indice y la que falta sale vacia.
    /// </summary>
    public static (int Indice, string Esperada, string Obtenida)? PrimeraDiferencia(IReadOnlyList<string> esperadas, IReadOnlyList<string> obtenidas)
    {
        var comunes = Math.Min(esperadas.Count, obtenidas.Count);
        for (var i = 0; i < comunes; i++)
            if (!string.Equals(esperadas[i], obtenidas[i], StringComparison.Ordinal))
                return (i, esperadas[i], obtenidas[i]);
        if (esperadas.Count == obtenidas.Count) return null;
        return (comunes, comunes < esperadas.Count ? esperadas[comunes] : "", comunes < obtenidas.Count ? obtenidas[comunes] : "");
    }

    public bool Equals(ResumenDeTramo? otro) => otro is not null && Esquema == otro.Esquema && Huella == otro.Huella;
    public override bool Equals(object? obj) => Equals(obj as ResumenDeTramo);
    public override int GetHashCode() => HashCode.Combine(Esquema, Huella);
    public override string ToString() => $"e{Esquema}/{Lineas.Count} lineas/{Huella.AHex()[..12]}";
}

/// <summary>
/// UN PUNTO: donde se ha PARADO el juego (la frontera de un tramo). Lo dice <c>IJuego</c> con
/// <see cref="IJuego.AlLlegarAPunto"/> (cuando llega) y con <see cref="IJuego.ConsultarPuntoAsync"/> (donde esta).
/// Con el, cada demonio manda su RAID_BARRIER.
/// </summary>
/// <param name="Numero">Contador de puntos de ESTE <c>IJuego</c>: estrictamente creciente mientras viva (tambien a
/// traves de un cierre y relanzamiento del juego). El evento y la consulta dan el MISMO numero para el mismo punto:
/// asi el demonio no lo cuenta dos veces.</param>
/// <param name="Actor">En <see cref="ClaseDePunto.TurnoDeHeroe"/>: el heroe al que le toca, por id de plantel.</param>
/// <param name="Azar">Los generadores EN el punto, leidos con el juego ya parado (todos los que existan).</param>
/// <param name="Resumen">Lo que paso desde el punto anterior (o desde la ultima carga): el tramo que acaba aqui.</param>
/// <param name="Estado">La huella de estado, leida DESPUES de que el juego haya guardado en este punto.</param>
public sealed record PuntoDeExpedicion(ulong Numero, ClaseDePunto Clase, UidHeroe? Actor, ConjuntoDeAzar Azar, ResumenDeTramo Resumen,
    HuellaDeEstado Estado)
{
    /// <summary>Para el registro («combate rooG ronda 2, turno de H7»). Nunca se compara.</summary>
    public string Descripcion { get; init; } = "";
}

/// <summary>Que hace el juego con lo que el jugador local CONFIRMA (un clic sobre un objetivo, pasar, mover...). Lo
/// que no confirma nada (mover el raton, elegir una habilidad para leerla, abrir una hoja) pasa siempre.</summary>
public enum ModoDeCaptura : byte
{
    /// <summary>Fuera de una expedicion cooperativa: el jugador juega con normalidad.</summary>
    Libre = 0,

    /// <summary>En expedicion y NO es su turno: lo que confirma se retiene y no pasa nada.</summary>
    Retenida = 1,

    /// <summary>Es el turno de SU heroe: lo que confirma se retiene, se interpreta como una intencion y se entrega
    /// por <see cref="IJuego.AlCapturarAccion"/> SIN ejecutarla. Tras entregar UNA, el juego vuelve solo a
    /// <see cref="Retenida"/> hasta la siguiente llamada.</summary>
    Captura = 2,
}

/// <param name="Actor">Con <see cref="ModoDeCaptura.Captura"/>: el heroe del que se espera la decision.</param>
/// <param name="Turno">El turno de RAID_TURN_GRANT: vuelve en <see cref="AccionCapturada.Turno"/>.</param>
/// <param name="Motivo">Texto para el jugador («Turno de Reynauld», «Esperando a Beto»).</param>
public sealed record CapturaDeTurno(ModoDeCaptura Modo, UidHeroe? Actor, uint Turno, string Motivo)
{
    public static CapturaDeTurno Libre { get; } = new(ModoDeCaptura.Libre, null, 0, "");
    public static CapturaDeTurno Retenida(string motivo) => new(ModoDeCaptura.Retenida, null, 0, motivo);
}

/// <summary>El juego no puede seguir el paso ahora (o ya puede). NO es una desincronizacion.</summary>
/// <param name="Plazo">Cuanto cree el juego que puede durar como mucho (0 = no lo sabe: el demonio pone el suyo).</param>
public sealed record PausaDeJuego(bool EnPausa, MotivoPausaDeJugador Motivo, TimeSpan Plazo, string Detalle);

/// <summary>Quien instala la partida del Guardian en una ronda de sincronizacion.</summary>
public enum PoliticaDeReparacion : byte
{
    /// <summary>TODOS recargan la MISMA partida, tambien el Guardian. Es lo unico que esta MEDIDO que deja a todos
    /// los juegos iguales (las gemelas): cargar una partida cambia cosas en quien la carga que no cambian en quien
    /// sigue jugando (el contador de guid sube 2, los contadores de estadisticas 1: verificacion V2 de E2).</summary>
    Todos = 0,

    /// <summary>Solo los que difieren (y, al abrir o en un alta, solo los que llegan). El Guardian no recarga. Mas
    /// comodo, pero quien recarga queda con los contadores de guid desfasados para el combate siguiente.</summary>
    SoloLosQueDifieren = 1,
}

/// <summary>Opciones de la expedicion cooperativa (consola: <c>--reparaciones</c>, <c>--reparacion</c>,
/// <c>--aviso-turno</c>, <c>--plazo-turno</c>).</summary>
public sealed record OpcionesDeExpedicion
{
    /// <summary>CORTACIRCUITOS (B-3): mas reparaciones que estas en una mision = modo degradado.</summary>
    public int MaxReparacionesPorMision { get; init; } = 3;

    public PoliticaDeReparacion QuienRecarga { get; init; } = PoliticaDeReparacion.Todos;

    /// <summary>[H4a] Cuanto se espera a que el dueno de un turno (o el LIDER de la mazmorra) decida antes de
    /// AVISAR a todos de que va lento. <see cref="TimeSpan.Zero"/> o mayor o igual que <see cref="PlazoDeTurno"/> =
    /// no hay aviso previo.</summary>
    public TimeSpan AvisoDeTurno { get; init; } = TimeSpan.FromSeconds(60);

    /// <summary>[H4a] Cuanto se espera a que el dueno de un turno (o el LIDER) decida antes de que ese turno (o el
    /// token de lider) PASE AL GUARDIAN, que decide el. NO se decide por el jugador (pasar cuesta estres): solo se
    /// avisa y se cede. <see cref="TimeSpan.Zero"/> = sin plazo (un jugador que no decide para a todos, como antes
    /// de H4a). El Guardian nunca tiene plazo (es la autoridad).</summary>
    public TimeSpan PlazoDeTurno { get; init; } = TimeSpan.FromSeconds(180);

    public static OpcionesDeExpedicion PorDefecto { get; } = new();
}

/// <summary>El reparto de heroes: quien maneja cada uno, por id de plantel. Texto de consola:
/// <c>J1=1,2 J2=7,8</c> (un heroe solo puede ir con un jugador; el que no salga es del Guardian).</summary>
public static class RepartoDeHeroes
{
    /// <summary>Lee <c>J1=1,2 J2=7,8</c>. Lanza <see cref="FormatException"/> diciendo que trozo esta mal.</summary>
    public static IReadOnlyDictionary<UidHeroe, IdJugador> Analizar(IEnumerable<string> trozos)
    {
        var reparto = new SortedDictionary<int, IdJugador>();
        foreach (var trozo in trozos)
        {
            var corte = trozo.IndexOf('=');
            if (corte <= 1 || trozo[0] is not ('J' or 'j') || !ushort.TryParse(trozo.AsSpan(1, corte - 1), NumberStyles.None, CultureInfo.InvariantCulture, out var jugador) || jugador == 0)
                throw new FormatException($"reparto: «{trozo}» no es J<n>=<id>,<id>... (p. ej. J1=1,2 J2=7,8).");
            foreach (var texto in trozo[(corte + 1)..].Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                if (!int.TryParse(texto.TrimStart('H', 'h'), NumberStyles.None, CultureInfo.InvariantCulture, out var heroe))
                    throw new FormatException($"reparto: «{texto}» no es un id de plantel (un entero).");
                if (!reparto.TryAdd(heroe, new IdJugador(jugador)))
                    throw new FormatException($"reparto: el heroe {heroe} sale dos veces.");
            }
        }

        if (reparto.Count == 0) throw new FormatException("reparto: hace falta al menos un J<n>=<id>,<id>...");
        return reparto.ToDictionary(p => new UidHeroe(p.Key), p => p.Value);
    }

    /// <summary><c>H1=J1 H2=J1 H7=J2 H8=J2</c>, por id de heroe.</summary>
    public static string Describir(IReadOnlyDictionary<UidHeroe, IdJugador> reparto) =>
        string.Join(' ', reparto.OrderBy(p => p.Key.Valor).Select(p => $"{p.Key}={p.Value}"));
}

/// <summary>
/// LA COMPARACION DE BARRERAS (pura): en que difiere la barrera de un jugador de la del Guardian. Lo que se compara,
/// en este orden: que haya barrera; que la accion se aplicara; el seq, la clase de punto y el actor; cada generador
/// del conjunto posterior; el resumen del tramo (salvo en la alineacion, punto 0 de una ronda); la huella de estado.
/// Las diferencias DURAS cortan (una sola); las BLANDAS se dan todas.
/// </summary>
public static class ComparadorDeBarreras
{
    /// <param name="suya">La barrera de ese jugador, o null si no llego en el plazo.</param>
    /// <param name="compararResumen">False en la ALINEACION tras sincronizar: cada juego llega por su camino (unos
    /// recargan y otros no) y el tramo no dice nada.</param>
    public static IReadOnlyList<DiferenciaDeBarrera> Comparar(IdJugador jugador, MsjIncursionBarrera? suya, MsjIncursionBarrera guardian, bool compararResumen)
    {
        if (suya is null)
            return [Dura(jugador, ClaseDesincronizacion.SinBarrera, "", Punto(guardian), "nada", $"{jugador} no ha mandado su barrera en el plazo.")];

        if (!guardian.Aplicada)
        {
            // El juego de referencia NO aplico la accion: quien tambien fallo esta igual que el; quien la aplico, no.
            return suya.Aplicada
                ? [Dura(jugador, ClaseDesincronizacion.NoAplicada, "guardian", "no aplicada: " + guardian.Detalle, "aplicada",
                    $"El juego del Guardian no aplico la accion {guardian.Seq} ({guardian.Detalle}) y el de {jugador} si.")]
                : [];
        }

        if (!suya.Aplicada)
            return [Dura(jugador, ClaseDesincronizacion.NoAplicada, "", "aplicada", "no aplicada: " + suya.Detalle,
                $"{jugador} no pudo aplicar la accion {suya.Seq}: {suya.Detalle}")];
        if (suya.Seq != guardian.Seq)
            return [Dura(jugador, ClaseDesincronizacion.Punto, "seq", Texto(guardian.Seq), Texto(suya.Seq),
                $"{jugador} va por la accion {suya.Seq} y el Guardian por la {guardian.Seq}.")];
        if (suya.Clase != guardian.Clase)
            return [Dura(jugador, ClaseDesincronizacion.Punto, "clase", Punto(guardian), Punto(suya),
                $"El juego de {jugador} se ha parado en {Punto(suya)} y el del Guardian en {Punto(guardian)}.")];
        if (suya.Actor != guardian.Actor)
            return [Dura(jugador, ClaseDesincronizacion.Punto, "actor", Punto(guardian), Punto(suya),
                $"En el juego de {jugador} le toca a {suya.Actor?.ToString() ?? "nadie"} y en el del Guardian a {guardian.Actor?.ToString() ?? "nadie"}.")];

        var blandas = new List<DiferenciaDeBarrera>();

        // Generadores: por NOMBRE (los que falten en un lado tambien cuentan).
        if (suya.Posterior.Esquema != guardian.Posterior.Esquema)
            blandas.Add(new DiferenciaDeBarrera(jugador, ClaseDesincronizacion.Generador, "esquema", Texto(guardian.Posterior.Esquema), Texto(suya.Posterior.Esquema), -1,
                $"{jugador} usa el esquema de azar {suya.Posterior.Esquema} y el Guardian el {guardian.Posterior.Esquema}."));
        var nombres = guardian.Posterior.Generadores.Select(g => g.Nombre).Union(suya.Posterior.Generadores.Select(g => g.Nombre)).OrderBy(n => n, StringComparer.Ordinal);
        foreach (var nombre in nombres)
        {
            if (!ConjuntoDeAzar.SeComparaEnLaBarrera(nombre)) continue;           // [H4b] presentacion: se sella, no se compara
            uint? esperado = guardian.Posterior[nombre], obtenido = suya.Posterior[nombre];
            if (esperado == obtenido) continue;
            blandas.Add(new DiferenciaDeBarrera(jugador, ClaseDesincronizacion.Generador, nombre, Texto(esperado), Texto(obtenido), -1,
                $"El generador {nombre} de {jugador} vale {Texto(obtenido)} y el del Guardian {Texto(esperado)}."));
        }

        if (compararResumen && (suya.EsquemaResumen != guardian.EsquemaResumen || suya.HuellaResumen != guardian.HuellaResumen || suya.LineasResumen != guardian.LineasResumen))
        {
            var primera = ResumenDeTramo.PrimeraDiferencia(guardian.Lineas, suya.Lineas);
            var texto = primera is { } p
                ? $"El resumen del tramo de {jugador} difiere en la linea {p.Indice}: «{p.Obtenida}» frente a «{p.Esperada}» del Guardian ({suya.LineasResumen} y {guardian.LineasResumen} lineas)."
                : $"El resumen del tramo de {jugador} difiere del del Guardian mas alla de las {guardian.Lineas.Count} lineas que viajan ({suya.LineasResumen} y {guardian.LineasResumen} lineas).";
            blandas.Add(new DiferenciaDeBarrera(jugador, ClaseDesincronizacion.Resumen, "", primera?.Esperada ?? guardian.HuellaResumen.AHex(),
                primera?.Obtenida ?? suya.HuellaResumen.AHex(), primera?.Indice ?? -1, texto));
        }

        if (suya.Estado != guardian.Estado)
        {
            var (clave, esperado, obtenido) = suya.Estado.Esquema != guardian.Estado.Esquema
                ? ("esquema", Texto(guardian.Estado.Esquema), Texto(suya.Estado.Esquema))
                : suya.Estado.Battle != guardian.Estado.Battle
                    ? ("battle", Texto(guardian.Estado.Battle), Texto(suya.Estado.Battle))
                    : ("partida", guardian.Estado.Partida.AHex(), suya.Estado.Partida.AHex());
            blandas.Add(new DiferenciaDeBarrera(jugador, ClaseDesincronizacion.Estado, clave, esperado, obtenido, -1,
                $"La huella de estado de {jugador} difiere en {clave}: {obtenido} frente a {esperado} del Guardian."));
        }

        return blandas;
    }

    /// <summary>La CAUSA de un conjunto de diferencias (para el cortacircuitos): la de la mas grave; a igual clase,
    /// por clave y por jugador.</summary>
    public static string Causa(IEnumerable<DiferenciaDeBarrera> diferencias) =>
        diferencias.OrderBy(d => d.Clase).ThenBy(d => d.Clave, StringComparer.Ordinal).ThenBy(d => d.Jugador).Select(d => d.Causa).FirstOrDefault() ?? "";

    private static DiferenciaDeBarrera Dura(IdJugador jugador, ClaseDesincronizacion clase, string clave, string esperado, string obtenido, string texto) =>
        new(jugador, clase, clave, esperado, obtenido, -1, texto);

    private static string Punto(MsjIncursionBarrera b) => b.Clase == ClaseDePunto.TurnoDeHeroe ? $"TurnoDeHeroe {b.Actor?.ToString() ?? "-"}" : b.Clase.ToString();
    private static string Texto(uint valor) => valor.ToString(CultureInfo.InvariantCulture);
    private static string Texto(byte valor) => valor.ToString(CultureInfo.InvariantCulture);
    private static string Texto(uint? valor) => valor is { } v ? Texto(v) : "no existe";
}
