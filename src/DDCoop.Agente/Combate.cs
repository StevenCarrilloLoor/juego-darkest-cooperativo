using System.Globalization;
using System.Text;

namespace DDCoop.Agente;

/// <summary>
/// EL MAPA de la memoria del juego que el agente sabe leer: nombre -> numero (RVA o desplazamiento, en hexadecimal).
/// Como en <see cref="Azar"/>, aqui NO hay ninguna direccion: las da quien arranca el agente (`mapa_NOMBRE=HEX` en
/// Iniciar, o la orden `mapa NOMBRE=HEX ...`), porque cambian con cada compilacion del juego (tabla por compilacion
/// de DDCoop.Juego, que solo lleva lo VERIFICADO EN VIVO por el laboratorio:
/// `..\Darkest Laboratorio\investigacion\re\vivo-verificado.json`).
/// </summary>
internal static class Mapa
{
    private static readonly object Cerrojo = new();
    private static readonly SortedDictionary<string, long> Valores = new(StringComparer.Ordinal);

    public static void Fijar(string nombre, string hex)
    {
        long valor = long.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        if (valor < 0) throw new ArgumentException("valor de mapa no valido: " + hex);
        lock (Cerrojo) Valores[nombre.ToLowerInvariant()] = valor;
    }

    public static bool Dar(string nombre, out long valor)
    {
        lock (Cerrojo) return Valores.TryGetValue(nombre, out valor);
    }

    public static long Exigir(string nombre) =>
        Dar(nombre, out long valor) ? valor : throw new InvalidOperationException($"falta «{nombre}» en el mapa (mapa_{nombre}=HEX al iniciar, u orden `mapa {nombre}=HEX`)");

    public static int Cuantos { get { lock (Cerrojo) return Valores.Count; } }

    public static string Texto { get { lock (Cerrojo) return string.Join(' ', Valores.Select(v => $"{v.Key}={v.Value:X}")); } }
}

/// <summary>
/// LECTURA DEL COMBATE EN MEMORIA (orden `combate`): estado de la maquina de combate, a quien le toca, que habilidad
/// tiene elegida y sobre quien. Todo son lecturas (ni una escritura), guardadas por <see cref="Nativo.Legible"/>, de
/// los sitios que el laboratorio VERIFICO EN VIVO el 2026-10-05 (50 turnos; `vivo-verificado.json`: hechos
/// `estado_de_combate`, `a_quien_le_toca`, `actor_del_turno_directo`, `ronda`, `habilidad_elegida`,
/// `objetivos_elegidos`, `estado_de_aplicacion`, `modo_arena`). Claves del mapa que usa:
///   raid (RVA del puntero a la incursion), estado, indice, turnos, directo, ronda (desplazamientos desde la incursion);
///   vt_heroe, vt_monstruo (RVA de las tablas virtuales: dicen si un actor es heroe o monstruo);
///   id_heroe, guid_monstruo, habilidad, objetivos, mascara (desplazamientos desde el actor);
///   app, arena (RVA; opcionales).
/// Se llama desde el hilo principal del juego (la orden lo encola; la porteria ya corre en el).
/// </summary>
internal static unsafe class Combate
{
    public readonly record struct Actor(char Bando, int Id)
    {
        public static readonly Actor Ninguno = new('-', 0);
        public override string ToString() => Bando == '-' ? "-" : $"{Bando}:{Id.ToString(CultureInfo.InvariantCulture)}";
    }

    public sealed class Lectura
    {
        public bool Raid;
        public int App = -1, Arena = -1;
        public uint Estado;
        public int Ronda, Indice, Turnos;
        public Actor DeTurno = Actor.Ninguno, Directo = Actor.Ninguno;
        public uint Mascara;
        public string Habilidad = "-";
        public List<Actor> Objetivos = new();
        public List<Actor> Orden = new();

        public string Texto()
        {
            var sb = new StringBuilder();
            sb.Append("raid=").Append(Raid ? 1 : 0).Append(" app=").Append(App).Append(" arena=").Append(Arena);
            if (!Raid) return sb.ToString();
            sb.Append(" estado=").Append(Estado).Append(" ronda=").Append(Ronda).Append(" indice=").Append(Indice).Append(" turnos=").Append(Turnos);
            sb.Append(" actor=").Append(DeTurno).Append(" directo=").Append(Directo).Append(" mascara=").Append(Mascara.ToString("X"));
            sb.Append(" habilidad=").Append(Habilidad);
            sb.Append(" objetivos=").Append(Objetivos.Count == 0 ? "-" : string.Join(',', Objetivos));
            sb.Append(" orden=").Append(Orden.Count == 0 ? "-" : string.Join(',', Orden));
            return sb.ToString();
        }
    }

    private static bool U64(nint d, out long v)
    {
        v = 0;
        if (d == 0 || !Nativo.Legible(d, 8)) return false;
        v = *(long*)d;
        return true;
    }

    private static bool U32(nint d, out uint v)
    {
        v = 0;
        if (d == 0 || !Nativo.Legible(d, 4)) return false;
        v = *(uint*)d;
        return true;
    }

    private static bool Puntero(nint d, out nint p)
    {
        p = 0;
        if (!U64(d, out long v)) return false;
        if (v != 0 && (v < 0x10000 || v > 0x7FFFFFFFFFFF)) return false;      // puntero absurdo
        p = (nint)v;
        return true;
    }

    /// <summary>Quien es ese Actor* (por su tabla virtual): heroe con su id de plantel, monstruo con su guid.</summary>
    private static Actor Identidad(nint actor, nint vtHeroe, nint vtMonstruo, long idHeroe, long guidMonstruo)
    {
        if (actor == 0 || !U64(actor, out long vt)) return Actor.Ninguno;
        if (vt == vtHeroe) return U32(actor + (nint)idHeroe, out uint id) ? new Actor('h', (int)id) : Actor.Ninguno;
        if (vt == vtMonstruo) return U32(actor + (nint)guidMonstruo, out uint guid) ? new Actor('m', (int)guid) : Actor.Ninguno;
        return Actor.Ninguno;
    }

    /// <summary>Cadena C corta de identificador ([a-z0-9_]): «-» si no hay, «?» si no se puede leer o no lo parece.</summary>
    private static string Identificador(nint d)
    {
        if (d == 0) return "-";
        if (!Nativo.Legible(d, 0x40)) return "?";
        var sb = new StringBuilder();
        for (int i = 0; i < 0x40; i++)
        {
            byte c = *(byte*)(d + i);
            if (c == 0) break;
            if (!(c is >= (byte)'a' and <= (byte)'z' or >= (byte)'A' and <= (byte)'Z' or >= (byte)'0' and <= (byte)'9' or (byte)'_')) return "?";
            sb.Append((char)c);
        }

        return sb.Length == 0 ? "-" : sb.ToString();
    }

    public static Lectura Leer()
    {
        var l = new Lectura();
        nint b = Nativo.GetModuleHandleW(null);
        if (Mapa.Dar("app", out long rvaApp) && U32(b + (nint)rvaApp, out uint app)) l.App = (int)app;
        if (Mapa.Dar("arena", out long rvaArena) && Nativo.Legible(b + (nint)rvaArena, 1)) l.Arena = *(byte*)(b + (nint)rvaArena);
        if (!Puntero(b + (nint)Mapa.Exigir("raid"), out nint raid) || raid == 0) return l;
        l.Raid = true;
        long oEstado = Mapa.Exigir("estado"), oIndice = Mapa.Exigir("indice"), oTurnos = Mapa.Exigir("turnos"), oDirecto = Mapa.Exigir("directo"), oRonda = Mapa.Exigir("ronda");
        nint vtH = b + (nint)Mapa.Exigir("vt_heroe"), vtM = b + (nint)Mapa.Exigir("vt_monstruo");
        long oId = Mapa.Exigir("id_heroe"), oGuid = Mapa.Exigir("guid_monstruo"), oHab = Mapa.Exigir("habilidad"), oObj = Mapa.Exigir("objetivos"), oMascara = Mapa.Exigir("mascara");
        if (!U32(raid + (nint)oEstado, out l.Estado)) throw new AccessViolationException("no puedo leer el estado de combate");
        if (U32(raid + (nint)oRonda, out uint ronda)) l.Ronda = (int)ronda;
        if (U32(raid + (nint)oIndice, out uint indice)) l.Indice = (int)indice;

        // Vector de turnos de la ronda: elementos de 24 bytes {Actor*, float iniciativa}.
        nint actorDeTurno = 0;
        if (Puntero(raid + (nint)oTurnos, out nint ini) && Puntero(raid + (nint)oTurnos + 8, out nint fin) && ini != 0 && fin >= ini && (fin - ini) % 24 == 0)
        {
            long n = (fin - ini) / 24;
            if (n <= 64)
            {
                l.Turnos = (int)n;
                for (int i = 0; i < n; i++)
                {
                    if (!Puntero(ini + i * 24, out nint a)) break;
                    l.Orden.Add(Identidad(a, vtH, vtM, oId, oGuid));
                    if (i == l.Indice) actorDeTurno = a;
                }
            }
        }

        l.DeTurno = Identidad(actorDeTurno, vtH, vtM, oId, oGuid);
        if (Puntero(raid + (nint)oDirecto, out nint directo)) l.Directo = Identidad(directo, vtH, vtM, oId, oGuid);
        if (actorDeTurno == 0 || l.DeTurno.Bando == '-') return l;
        if (U32(actorDeTurno + (nint)oMascara, out uint mascara)) l.Mascara = mascara;
        if (Puntero(actorDeTurno + (nint)oHab, out nint habilidad)) l.Habilidad = habilidad == 0 ? "-" : Identificador(habilidad + 8);
        if (Puntero(actorDeTurno + (nint)oObj, out nint oIni) && Puntero(actorDeTurno + (nint)oObj + 8, out nint oFin) && oIni != 0 && oFin >= oIni && (oFin - oIni) % 8 == 0)
        {
            long k = (oFin - oIni) / 8;
            for (int i = 0; i < k && i < 16; i++)
                if (Puntero(oIni + i * 8, out nint o)) l.Objetivos.Add(Identidad(o, vtH, vtM, oId, oGuid));
        }

        return l;
    }

    /// <summary>¿El combate espera AHORA la orden de ese heroe? (estado de eleccion y el actor del turno es el).
    /// Sin mapa, o si algo no se puede leer, false: ante la duda no es su turno.</summary>
    public static bool EsperaA(int heroe, out Lectura? lectura)
    {
        lectura = null;
        try
        {
            if (!Mapa.Dar("bs_elige", out long elige) || !Mapa.Dar("bs_objetivo", out long objetivo)) return false;
            lectura = Leer();
            return lectura.Raid && (lectura.Estado == elige || lectura.Estado == objetivo)
                && lectura.DeTurno == new Actor('h', heroe) && lectura.Directo == lectura.DeTurno;
        }
        catch (Exception e) when (e is InvalidOperationException or AccessViolationException)
        {
            return false;
        }
    }
}
