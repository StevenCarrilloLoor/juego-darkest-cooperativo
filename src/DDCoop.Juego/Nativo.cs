using System.Runtime.InteropServices;

namespace DDCoop.Juego;

/// <summary>
/// Lo minimo de Win32 que necesita la biblioteca, por P/Invoke. Equivale a las declaraciones de ctypes que hacen
/// lab.py, sdl_remoto.py y dentro.py. Nada de esto deja escapar excepciones a codigo nativo; los metodos de alto
/// nivel envuelven los fallos en OSError-equivalentes (<see cref="FalloNativo"/>).
/// </summary>
internal static class Nativo
{
    // ---- derechos de acceso al proceso (los mismos que sdl_remoto.ACCESO) ----
    public const uint CrearHilo = 0x0002, OperarMemoria = 0x0008, LeerMemoria = 0x0010, EscribirMemoria = 0x0020;
    public const uint ConsultarLimitada = 0x1000, Consultar = 0x0400;
    public const uint AccesoInyeccion = CrearHilo | OperarMemoria | LeerMemoria | EscribirMemoria | Consultar;

    public const uint MemReservarConfirmar = 0x3000, MemLiberar = 0x8000;
    public const uint PaginaLecturaEscritura = 0x04, PaginaEjecutarLeer = 0x20;
    public const int StillActive = 259;
    public const uint WmClose = 0x0010;

    // ---- kernel32 ----
    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern nint OpenProcess(uint acceso, [MarshalAs(UnmanagedType.Bool)] bool heredar, uint pid);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool CloseHandle(nint h);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetExitCodeProcess(nint h, out uint codigo);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern nint VirtualAllocEx(nint h, nint direccion, nuint tamano, uint tipo, uint proteccion);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool VirtualFreeEx(nint h, nint direccion, nuint tamano, uint tipo);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool VirtualProtectEx(nint h, nint direccion, nuint tamano, uint proteccion, out uint anterior);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool WriteProcessMemory(nint h, nint direccion, byte[] datos, nuint tamano, out nuint escritos);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool ReadProcessMemory(nint h, nint direccion, byte[] destino, nuint tamano, out nuint leidos);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern nint CreateRemoteThread(nint h, nint seguridad, nuint pila, nint inicio, nint parametro,
        uint banderas, nint idHilo);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern uint WaitForSingleObject(nint h, uint plazoMs);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetExitCodeThread(nint h, out uint codigo);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern bool CreateProcessW(string? aplicacion, string lineaOrden, nint segProceso, nint segHilo,
        [MarshalAs(UnmanagedType.Bool)] bool heredar, uint banderas, nint entorno, string? directorio,
        ref STARTUPINFO arranque, out PROCESS_INFORMATION info);

    // ---- psapi ----
    [DllImport("psapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool EnumProcessModulesEx(nint h, [Out] nint[] modulos, uint tamano, out uint necesario, uint filtro);

    [DllImport("psapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern uint GetModuleFileNameExW(nint h, nint modulo, System.Text.StringBuilder ruta, uint tamano);

    // ---- user32 (ventanas) ----
    public delegate bool ProcEnum(nint hwnd, nint parametro);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool EnumWindows(ProcEnum procesar, nint parametro);

    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(nint hwnd, out uint pid);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool IsWindowVisible(nint hwnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetClientRect(nint hwnd, out RECT r);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool PostMessageW(nint hwnd, uint mensaje, nint wparam, nint lparam);

    [DllImport("user32.dll")]
    public static extern nint GetForegroundWindow();

    // ---- captura (PrintWindow) ----
    [DllImport("user32.dll")]
    public static extern nint GetDC(nint hwnd);

    [DllImport("user32.dll")]
    public static extern int ReleaseDC(nint hwnd, nint dc);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool PrintWindow(nint hwnd, nint dc, uint banderas);

    [DllImport("gdi32.dll")]
    public static extern nint CreateCompatibleDC(nint dc);

    [DllImport("gdi32.dll")]
    public static extern nint CreateCompatibleBitmap(nint dc, int ancho, int alto);

    [DllImport("gdi32.dll")]
    public static extern nint SelectObject(nint dc, nint objeto);

    [DllImport("gdi32.dll")]
    public static extern int GetDIBits(nint dc, nint mapa, uint inicio, uint lineas, byte[] datos, ref BITMAPINFOHEADER cabecera, uint uso);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool DeleteObject(nint objeto);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool DeleteDC(nint dc);

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    public struct STARTUPINFO
    {
        public int cb;
        public nint lpReserved, lpDesktop, lpTitle;
        public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute;
        public int dwFlags;
        public short wShowWindow, cbReserved2;
        public nint lpReserved2, hStdInput, hStdOutput, hStdError;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct PROCESS_INFORMATION { public nint hProcess, hThread; public uint dwProcessId, dwThreadId; }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct BITMAPINFOHEADER
    {
        public uint biSize;
        public int biWidth, biHeight;
        public ushort biPlanes, biBitCount;
        public uint biCompression, biSizeImage;
        public int biXPelsPerMeter, biYPelsPerMeter;
        public uint biClrUsed, biClrImportant;
    }

    [DllImport("user32.dll")]
    private static extern nint SetThreadDpiAwarenessContext(nint contexto);

    /// <summary>
    /// Mientras vive, el hilo actual ve las ventanas en PIXELES REALES (consciente de PPP por monitor), como hace
    /// lab.py con SetProcessDpiAwareness(2). Sin esto, con la pantalla escalada (p. ej. 150 %) una ventana de
    /// 1280x720 mide 853x480 para nosotros y ni las plantillas ni la captura cuadran [MEDIDO 2026-10-05]. Va por
    /// HILO para no cambiarle nada al proceso que use la biblioteca.
    /// </summary>
    public readonly struct AmbitoPpp : IDisposable
    {
        private readonly nint _anterior;

        public AmbitoPpp()
        {
            try { _anterior = SetThreadDpiAwarenessContext(-3); }   // DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE
            catch (EntryPointNotFoundException) { _anterior = 0; }  // Windows anterior a la 1607
        }

        public void Dispose()
        {
            if (_anterior != 0) SetThreadDpiAwarenessContext(_anterior);
        }
    }

    /// <summary>¿El proceso sigue vivo? (equivale a lab.vivo).</summary>
    public static bool Vivo(uint pid)
    {
        nint h = OpenProcess(ConsultarLimitada, false, pid);
        if (h == 0) return false;
        try { return GetExitCodeProcess(h, out uint codigo) && codigo == StillActive; }
        finally { CloseHandle(h); }
    }

    /// <summary>Ventana principal visible del proceso (la de SDL): la mayor con area cliente &gt; 200x200.</summary>
    public static nint VentanaDe(uint pid)
    {
        using var ppp = new AmbitoPpp();
        nint mejor = 0;
        long mayorArea = 0;
        EnumWindows((hwnd, _) =>
        {
            GetWindowThreadProcessId(hwnd, out uint suyo);
            if (suyo == pid && IsWindowVisible(hwnd) && GetClientRect(hwnd, out RECT r) && r.Right > 200 && r.Bottom > 200)
            {
                long area = (long)r.Right * r.Bottom;
                if (area > mayorArea) { mayorArea = area; mejor = hwnd; }
            }
            return true;
        }, 0);
        return mejor;
    }
}

/// <summary>Fallo de una operacion nativa (equivale al OSError de los modulos de Python).</summary>
public sealed class FalloNativo : Exception
{
    public FalloNativo(string mensaje) : base(mensaje) { }
}
