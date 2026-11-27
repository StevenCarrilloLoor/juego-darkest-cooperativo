using System.Globalization;

namespace DDCoop.Agente;

/// <summary>
/// Los generadores de azar del juego (Park-Miller: s' = s * 16807 mod (2^31 - 1)): leer su estado y SELLARLO (regla
/// 3 del protocolo: el azar se sella en cada accion). Cada estado es un entero de 32 bits; DONDE esta depende del
/// build, asi que lo dice quien arranca el agente (`rules=HEX;presentacion=HEX;...` en Iniciar, o la orden `azar
/// rva NOMBRE SITIO`): aqui no hay ninguna direccion fija. SITIO es `HEX` (RVA del estado, para los globales:
/// `Rules`, presentacion, anonimo) o `HEX+HEX` (RVA de un puntero + desplazamiento, para los que cuelgan de un
/// objeto que no siempre existe: `Battle` cuelga de la incursion; fuera de una incursion el puntero vale 0).
/// Lista y origen de cada uno: `..\Darkest Laboratorio\investigacion\re\azar\INFORME.md` seccion 1.
/// </summary>
internal static unsafe class Azar
{
    private const uint Modulo = 2147483647;                         // 2^31 - 1
    private static readonly object Cerrojo = new();
    private static readonly SortedDictionary<string, (long Rva, long Desplazamiento, bool PorPuntero)> Sitios = new(StringComparer.Ordinal);

    /// <summary>Apunta donde esta un generador. `sitio` = "HEX" o "HEX+HEX".</summary>
    public static void Situar(string nombre, string sitio)
    {
        int mas = sitio.IndexOf('+');
        long rva = long.Parse(mas < 0 ? sitio : sitio[..mas], NumberStyles.HexNumber);
        long desplazamiento = mas < 0 ? 0 : long.Parse(sitio[(mas + 1)..], NumberStyles.HexNumber);
        if (rva <= 0) throw new ArgumentException("RVA no valida: " + sitio);
        lock (Cerrojo) Sitios[nombre.ToLowerInvariant()] = (rva, desplazamiento, mas >= 0);
    }

    public static string[] Nombres { get { lock (Cerrojo) return Sitios.Keys.ToArray(); } }

    public static string SitioDe(string nombre)
    {
        lock (Cerrojo)
        {
            if (!Sitios.TryGetValue(nombre.ToLowerInvariant(), out var s)) return "";
            return s.PorPuntero ? $"{s.Rva:X}+{s.Desplazamiento:X}" : $"{s.Rva:X}";
        }
    }

    /// <summary>Direccion del estado, o null si el generador cuelga de un objeto que ahora no existe.</summary>
    private static uint* Direccion(string nombre)
    {
        (long Rva, long Desplazamiento, bool PorPuntero) s;
        lock (Cerrojo)
            if (!Sitios.TryGetValue(nombre.ToLowerInvariant(), out s))
                throw new InvalidOperationException($"no se donde esta el generador «{nombre}» ({nombre}=HEX al iniciar, o `azar rva {nombre} HEX`)");
        nint direccion = Nativo.GetModuleHandleW(null) + (nint)s.Rva;
        if (s.PorPuntero)
        {
            if (!Nativo.Legible(direccion, 8)) throw new AccessViolationException($"el puntero de «{nombre}» no es legible");
            nint objeto = *(nint*)direccion;
            if (objeto == 0) return null;
            direccion = objeto + (nint)s.Desplazamiento;
        }
        if (!Nativo.Legible(direccion, 4)) throw new AccessViolationException($"el estado de «{nombre}» no es legible");
        return (uint*)direccion;
    }

    /// <summary>Estado de un generador; null si ahora no existe (su objeto no esta creado).</summary>
    public static uint? Leer(string nombre)
    {
        uint* p = Direccion(nombre);
        return p == null ? null : *p;
    }

    /// <summary>Escribe las semillas dadas, TODAS en la misma pasada del hilo principal (entre dos lecturas de la
    /// cola de eventos: ninguna tirada del juego cae en medio). Devuelve las que habia. Un generador que ahora no
    /// existe hace fallar la orden entera sin escribir ninguno.</summary>
    public static (string Nombre, uint Anterior)[] Sellar(IReadOnlyList<(string Nombre, uint Semilla)> semillas)
    {
        foreach (var (nombre, semilla) in semillas)
            if (semilla == 0 || semilla >= Modulo) throw new ArgumentException($"la semilla de «{nombre}» va de 1 a 2147483646");
        return HiloPrincipal.Ejecutar(() =>
        {
            var sitios = new uint*[semillas.Count];
            for (int k = 0; k < semillas.Count; k++)
            {
                sitios[k] = Direccion(semillas[k].Nombre);
                if (sitios[k] == null) throw new InvalidOperationException($"el generador «{semillas[k].Nombre}» no existe ahora");
            }
            var anteriores = new (string, uint)[semillas.Count];
            for (int k = 0; k < semillas.Count; k++)
            {
                if (!Nativo.VirtualProtect((nint)sitios[k], 4, Nativo.PaginaLecturaEscritura, out uint proteccion))
                    throw new InvalidOperationException("no puedo cambiar la proteccion");
                anteriores[k] = (semillas[k].Nombre, *sitios[k]);
                *sitios[k] = semillas[k].Semilla;
                Nativo.VirtualProtect((nint)sitios[k], 4, proteccion, out _);
            }
            return anteriores;
        });
    }
}
