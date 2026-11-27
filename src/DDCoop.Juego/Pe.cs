using System.Buffers.Binary;

namespace DDCoop.Juego;

/// <summary>
/// Lectura de la tabla de exportaciones de un PE de 64 bits LEIDO DE DISCO. Porte de sdl_remoto.exportaciones:
/// devuelve {nombre: RVA}. Para una funcion exportada por una DLL ya cargada en un proceso, su direccion absoluta
/// es (base del modulo en ese proceso) + RVA.
/// </summary>
internal static class Pe
{
    public static Dictionary<string, uint> Exportaciones(string rutaDll)
    {
        byte[] d = File.ReadAllBytes(rutaDll);
        return Exportaciones(d);
    }

    public static Dictionary<string, uint> Exportaciones(byte[] d)
    {
        int pe = BinaryPrimitives.ReadInt32LittleEndian(d.AsSpan(0x3C));
        int nSec = BinaryPrimitives.ReadUInt16LittleEndian(d.AsSpan(pe + 6));
        int tamOpc = BinaryPrimitives.ReadUInt16LittleEndian(d.AsSpan(pe + 20));
        int opc = pe + 24;
        uint rvaExp = BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(opc + 112));   // directorio 0: Export

        // (rvaInicio, tamano, crudo) de cada seccion, para convertir RVA -> desplazamiento en el fichero.
        var secciones = new List<(uint rva, uint tam, uint crudo)>();
        for (int i = 0; i < nSec; i++)
        {
            int s = opc + tamOpc + 40 * i;
            uint tv = BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(s + 8));
            uint rva = BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(s + 12));
            uint tc = BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(s + 16));
            uint crudo = BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(s + 20));
            secciones.Add((rva, Math.Max(tv, tc), crudo));
        }

        int Fichero(uint rva)
        {
            foreach (var (baseRva, tam, crudo) in secciones)
                if (baseRva <= rva && rva < baseRva + tam)
                    return (int)(rva - baseRva + crudo);
            throw new FalloNativo("RVA fuera de las secciones del PE");
        }

        if (rvaExp == 0) return new Dictionary<string, uint>();
        int e = Fichero(rvaExp);
        int nNombres = BinaryPrimitives.ReadInt32LittleEndian(d.AsSpan(e + 24));
        uint funciones = BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(e + 28));
        uint nombres = BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(e + 32));
        uint ordinales = BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(e + 36));

        var salida = new Dictionary<string, uint>(StringComparer.Ordinal);
        int baseNombres = Fichero(nombres), baseOrdinales = Fichero(ordinales), baseFunciones = Fichero(funciones);
        for (int i = 0; i < nNombres; i++)
        {
            uint rvaNombre = BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(baseNombres + 4 * i));
            int o = Fichero(rvaNombre);
            int fin = Array.IndexOf(d, (byte)0, o);
            string nombre = System.Text.Encoding.Latin1.GetString(d, o, fin - o);
            ushort indice = BinaryPrimitives.ReadUInt16LittleEndian(d.AsSpan(baseOrdinales + 2 * i));
            uint rva = BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(baseFunciones + 4 * indice));
            salida[nombre] = rva;
        }
        return salida;
    }
}
