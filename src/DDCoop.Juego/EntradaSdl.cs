using System.Buffers.Binary;
using System.Text;

namespace DDCoop.Juego;

/// <summary>
/// Construye los SDL_Event de 56 bytes EXACTAMENTE como sdl_remoto.py (ventana, movimiento, boton, rueda, tecla,
/// texto). Son datos puros: no tocan ningun proceso. El envio va detras de <see cref="ICanalDeEventos"/>. Cada
/// evento se rellena con ceros hasta 56 bytes (lo que hace sdl_remoto.empujar con .ljust(56)).
///
/// Los formatos replican struct.pack de sdl_remoto; el campo `timestamp` es un parametro para poder generar
/// vectores deterministas y compararlos byte a byte con los de Python.
/// </summary>
public static class EntradaSdl
{
    public const int Tamano = 56;

    // Tipos de evento de SDL2 y sub-eventos de ventana (iguales a sdl_remoto).
    public const uint SdlWindowEvent = 0x200, SdlKeyDown = 0x300, SdlKeyUp = 0x301, SdlTextInput = 0x303;
    public const uint SdlMouseMotion = 0x400, SdlMouseButtonDown = 0x401, SdlMouseButtonUp = 0x402, SdlMouseWheel = 0x403;
    public const byte VentanaEntra = 10, VentanaSale = 11, VentanaFoco = 12, VentanaSinFoco = 13;
    public const int BotonIzquierdo = 1, BotonDerecho = 3;

    /// <summary>Tabla de teclas: nombre -> (scancode de SDL, keycode de SDL). Identica a sdl_remoto.TECLAS.</summary>
    public static readonly IReadOnlyDictionary<string, (int Scancode, long Keycode)> Teclas = ConstruirTeclas();

    private static Dictionary<string, (int, long)> ConstruirTeclas()
    {
        var t = new Dictionary<string, (int, long)>(StringComparer.Ordinal)
        {
            ["esc"] = (41, 27), ["enter"] = (40, 13), ["space"] = (44, 32), ["tab"] = (43, 9), ["back"] = (42, 8),
            ["right"] = (79, 0x4000004F), ["left"] = (80, 0x40000050), ["down"] = (81, 0x40000051), ["up"] = (82, 0x40000052),
        };
        const string letras = "abcdefghijklmnopqrstuvwxyz";
        for (int i = 0; i < letras.Length; i++) t[letras[i].ToString()] = (4 + i, letras[i]);
        const string digitos = "1234567890";
        for (int i = 0; i < digitos.Length; i++) t[digitos[i].ToString()] = (30 + i, digitos[i]);
        for (int i = 1; i <= 12; i++) t["f" + i] = (57 + i, 0x40000039 + i);
        t["lctrl"] = (224, 0x400000E0); t["lshift"] = (225, 0x400000E1); t["lalt"] = (226, 0x400000E2);
        t["rctrl"] = (228, 0x400000E4); t["rshift"] = (229, 0x400000E5);
        t["-"] = (45, 45); t["="] = (46, 61); t["`"] = (53, 96);
        t["pageup"] = (75, 0x4000004B); t["pagedown"] = (78, 0x4000004E); t["delete"] = (76, 127);
        t["home"] = (74, 0x4000004A); t["end"] = (77, 0x4000004D); t["kp-"] = (86, 0x40000056); t["kp+"] = (87, 0x40000057);
        return t;
    }

    private static byte[] Base56()
    {
        return new byte[Tamano];
    }

    /// <summary>Evento de ventana (struct.pack "&lt;IIIBBBBii"): entra/sale el raton, gana/pierde el foco.</summary>
    public static byte[] Ventana(uint timestamp, uint ventana, byte cual)
    {
        byte[] b = Base56();
        var s = b.AsSpan();
        BinaryPrimitives.WriteUInt32LittleEndian(s[0..], SdlWindowEvent);
        BinaryPrimitives.WriteUInt32LittleEndian(s[4..], timestamp);
        BinaryPrimitives.WriteUInt32LittleEndian(s[8..], ventana);
        b[12] = cual;                                  // data1 y data2 (offsets 16,20) quedan a cero
        return b;
    }

    /// <summary>Movimiento del raton (struct.pack "&lt;IIIIIiiii"): which=0, estado de botones, x, y, dx, dy.</summary>
    public static byte[] Movimiento(uint timestamp, uint ventana, int x, int y, int dx, int dy, uint botones = 0)
    {
        byte[] b = Base56();
        var s = b.AsSpan();
        BinaryPrimitives.WriteUInt32LittleEndian(s[0..], SdlMouseMotion);
        BinaryPrimitives.WriteUInt32LittleEndian(s[4..], timestamp);
        BinaryPrimitives.WriteUInt32LittleEndian(s[8..], ventana);
        BinaryPrimitives.WriteUInt32LittleEndian(s[12..], 0);
        BinaryPrimitives.WriteUInt32LittleEndian(s[16..], botones);
        BinaryPrimitives.WriteInt32LittleEndian(s[20..], x);
        BinaryPrimitives.WriteInt32LittleEndian(s[24..], y);
        BinaryPrimitives.WriteInt32LittleEndian(s[28..], dx);
        BinaryPrimitives.WriteInt32LittleEndian(s[32..], dy);
        return b;
    }

    /// <summary>Boton del raton (struct.pack "&lt;IIIIBBBBii"): which=0, boton, estado, clics, pad, x, y.</summary>
    public static byte[] Boton(uint timestamp, uint ventana, bool abajo, int x, int y, int boton = BotonIzquierdo, byte clics = 1)
    {
        byte[] b = Base56();
        var s = b.AsSpan();
        BinaryPrimitives.WriteUInt32LittleEndian(s[0..], abajo ? SdlMouseButtonDown : SdlMouseButtonUp);
        BinaryPrimitives.WriteUInt32LittleEndian(s[4..], timestamp);
        BinaryPrimitives.WriteUInt32LittleEndian(s[8..], ventana);
        BinaryPrimitives.WriteUInt32LittleEndian(s[12..], 0);
        b[16] = (byte)boton;
        b[17] = (byte)(abajo ? 1 : 0);
        b[18] = clics;
        BinaryPrimitives.WriteInt32LittleEndian(s[20..], x);
        BinaryPrimitives.WriteInt32LittleEndian(s[24..], y);
        return b;
    }

    /// <summary>Tecla (struct.pack "&lt;IIIBBBBiiHHI"): estado, repeat=0, pad, pad, scancode, keycode, mod=0, pad, unused=0.</summary>
    public static byte[] Tecla(uint timestamp, uint ventana, string nombre, bool abajo)
    {
        if (!Teclas.TryGetValue(nombre, out var k)) throw new ArgumentException("tecla desconocida: " + nombre);
        byte[] b = Base56();
        var s = b.AsSpan();
        BinaryPrimitives.WriteUInt32LittleEndian(s[0..], abajo ? SdlKeyDown : SdlKeyUp);
        BinaryPrimitives.WriteUInt32LittleEndian(s[4..], timestamp);
        BinaryPrimitives.WriteUInt32LittleEndian(s[8..], ventana);
        b[12] = (byte)(abajo ? 1 : 0);                 // state; repeat y pad (13,14,15) a cero
        BinaryPrimitives.WriteInt32LittleEndian(s[16..], k.Scancode);
        BinaryPrimitives.WriteInt32LittleEndian(s[20..], unchecked((int)k.Keycode));
        return b;                                      // mod (24), pad (26), unused (28) a cero
    }

    /// <summary>Un SDL_TEXTINPUT con UN caracter (struct.pack "&lt;III" + utf-8 del caracter). Solo no escribe:
    /// ver <see cref="EmisorSdl.Texto"/>.</summary>
    public static byte[] Texto(uint timestamp, uint ventana, char caracter)
    {
        byte[] b = Base56();
        var s = b.AsSpan();
        BinaryPrimitives.WriteUInt32LittleEndian(s[0..], SdlTextInput);
        BinaryPrimitives.WriteUInt32LittleEndian(s[4..], timestamp);
        BinaryPrimitives.WriteUInt32LittleEndian(s[8..], ventana);
        byte[] utf8 = Encoding.UTF8.GetBytes(caracter.ToString());
        utf8.CopyTo(b, 12);
        return b;
    }

    /// <summary>Rueda del raton (struct.pack "&lt;IIIIiiI"): which=0, x=0, y=pasos, direction=0.</summary>
    public static byte[] Rueda(uint timestamp, uint ventana, int pasos)
    {
        byte[] b = Base56();
        var s = b.AsSpan();
        BinaryPrimitives.WriteUInt32LittleEndian(s[0..], SdlMouseWheel);
        BinaryPrimitives.WriteUInt32LittleEndian(s[4..], timestamp);
        BinaryPrimitives.WriteUInt32LittleEndian(s[8..], ventana);
        BinaryPrimitives.WriteUInt32LittleEndian(s[12..], 0);
        BinaryPrimitives.WriteInt32LittleEndian(s[16..], 0);
        BinaryPrimitives.WriteInt32LittleEndian(s[20..], pasos);
        return b;
    }
}
