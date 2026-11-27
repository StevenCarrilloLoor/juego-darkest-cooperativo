using System.Runtime.InteropServices;

namespace DDCoop.Agente;

/// <summary>Lo minimo de Windows que el agente necesita, y la lectura de la tabla de importaciones de un modulo
/// YA CARGADO en memoria (PE32+).</summary>
internal static unsafe partial class Nativo
{
    public const uint PaginaLecturaEscritura = 0x04;

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)]
    public static partial nint GetModuleHandleW(string? nombre);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool VirtualProtect(nint direccion, nuint tamano, uint proteccion, out uint anterior);

    [LibraryImport("kernel32.dll")]
    public static partial nuint VirtualQuery(nint direccion, out InformacionDeMemoria informacion, nuint tamano);

    [LibraryImport("kernel32.dll")]
    public static partial uint GetCurrentThreadId();

    [StructLayout(LayoutKind.Sequential)]
    public struct InformacionDeMemoria
    {
        public nint Base;
        public nint BaseDeReserva;
        public uint ProteccionDeReserva;
        public ushort Particion;
        public nuint Tamano;
        public uint Estado;
        public uint Proteccion;
        public uint Tipo;
    }

    /// <summary>¿Se pueden LEER n bytes en esa direccion sin fallo de acceso? (paginas confirmadas y legibles)</summary>
    public static bool Legible(nint direccion, int n)
    {
        long fin = direccion + n;
        nint actual = direccion;
        while (actual < fin)
        {
            if (VirtualQuery(actual, out var info, (nuint)sizeof(InformacionDeMemoria)) == 0) return false;
            const uint confirmada = 0x1000, sinAcceso = 0x01, guarda = 0x100;
            if (info.Estado != confirmada || (info.Proteccion & sinAcceso) != 0 || (info.Proteccion & guarda) != 0) return false;
            actual = info.Base + (nint)info.Tamano;
        }
        return true;
    }

    public const uint PaginaEjecutableEscribible = 0x40;

    [LibraryImport("kernel32.dll")]
    public static partial nint GetCurrentProcess();

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool FlushInstructionCache(nint proceso, nint direccion, nuint tamano);

    /// <summary>Cambia bytes de CODIGO de Darkest.exe en memoria (la pagina es de solo lectura: se abre, se escribe y
    /// se vuelve a cerrar). Solo si lo que hay es `antes`; si ya esta `despues` no hace nada ("ya"); si hay otra
    /// cosa, lanza: el ejecutable no es el que se cree. Llamar desde el hilo principal del juego.</summary>
    public static string Parchear(long rva, byte[] antes, byte[] despues)
    {
        nint direccion = GetModuleHandleW(null) + (nint)rva;
        if (!Legible(direccion, antes.Length)) throw new AccessViolationException("esa RVA no es memoria legible");
        var actual = new ReadOnlySpan<byte>((void*)direccion, antes.Length);
        if (actual.SequenceEqual(despues)) return "ya";
        if (!actual.SequenceEqual(antes))
            throw new InvalidOperationException($"en {rva:X} hay {Convert.ToHexString(actual)} y esperaba {Convert.ToHexString(antes)}: no parcheo");
        if (!VirtualProtect(direccion, (nuint)antes.Length, PaginaEjecutableEscribible, out uint anterior))
            throw new InvalidOperationException("no puedo abrir la pagina de codigo");
        despues.CopyTo(new Span<byte>((void*)direccion, despues.Length));
        VirtualProtect(direccion, (nuint)antes.Length, anterior, out _);
        FlushInstructionCache(GetCurrentProcess(), direccion, (nuint)antes.Length);
        return "aplicado";
    }

    /// <summary>Direccion de la entrada de la IAT por la que el modulo `imagen` llama a `dll`!`funcion`, o 0 si
    /// no la importa por nombre. `imagen` es la base de un modulo cargado (las RVA se suman tal cual).</summary>
    public static nint EntradaDeImportacion(nint imagen, string dll, string funcion)
    {
        byte* b = (byte*)imagen;
        if (*(ushort*)b != 0x5A4D) return 0;                               // "MZ"
        int pe = *(int*)(b + 0x3C);
        if (*(uint*)(b + pe) != 0x00004550) return 0;                      // "PE\0\0"
        byte* opcional = b + pe + 24;
        if (*(ushort*)opcional != 0x20B) return 0;                         // solo PE32+
        uint rvaImportaciones = *(uint*)(opcional + 112 + 8);              // directorio 1
        if (rvaImportaciones == 0) return 0;
        for (byte* d = b + rvaImportaciones; ; d += 20)
        {
            uint tablaDeNombres = *(uint*)d;
            uint rvaNombre = *(uint*)(d + 12);
            uint tablaDeDirecciones = *(uint*)(d + 16);
            if (rvaNombre == 0) return 0;
            string nombre = Marshal.PtrToStringAnsi((nint)(b + rvaNombre)) ?? "";
            if (!nombre.Equals(dll, StringComparison.OrdinalIgnoreCase)) continue;
            if (tablaDeNombres == 0) return 0;                             // sin tabla de nombres no se puede resolver
            ulong* nombres = (ulong*)(b + tablaDeNombres);
            ulong* direcciones = (ulong*)(b + tablaDeDirecciones);
            for (int i = 0; nombres[i] != 0; i++)
            {
                if (nombres[i] >> 63 != 0) continue;                       // importada por ordinal
                string f = Marshal.PtrToStringAnsi((nint)(b + (uint)(nombres[i] & 0x7FFFFFFF) + 2)) ?? "";
                if (f == funcion) return (nint)(&direcciones[i]);
            }
        }
    }
}
