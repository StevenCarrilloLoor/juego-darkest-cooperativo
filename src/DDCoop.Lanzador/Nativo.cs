// Lanzador de un clic: lo poco de Win32 que hace falta (C# 5, .NET Framework 4.8).
using System;
using System.Runtime.InteropServices;
using System.Text;

namespace DDCoop.Lanzador
{
    internal static class Nativo
    {
        public const uint Infinito = 0xFFFFFFFF;
        private const int StartfUseShowWindow = 0x00000001;
        private const short SwShowNoActivate = 4;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct STARTUPINFO
        {
            public int cb;
            public string lpReserved, lpDesktop, lpTitle;
            public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
            public short wShowWindow, cbReserved2;
            public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PROCESS_INFORMATION
        {
            public IntPtr hProcess, hThread;
            public int dwProcessId, dwThreadId;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CreateProcessW(string aplicacion, StringBuilder linea, IntPtr atribProceso, IntPtr atribHilo,
            bool heredar, uint banderas, IntPtr entorno, string carpeta, ref STARTUPINFO arranque, out PROCESS_INFORMATION info);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool CloseHandle(IntPtr h);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern uint WaitForSingleObject(IntPtr h, uint ms);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool GetExitCodeProcess(IntPtr h, out uint codigo);

        [DllImport("user32.dll")]
        public static extern bool SetProcessDPIAware();

        private delegate bool EnumProc(IntPtr hwnd, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumProc proc, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hwnd);

        // Para poner delante la App que ya estaba abierta (AppAbierta.PonerDelante).
        [DllImport("user32.dll")]
        public static extern bool AllowSetForegroundWindow(int pid);

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hwnd);

        [DllImport("user32.dll")]
        public static extern bool IsIconic(IntPtr hwnd);

        [DllImport("user32.dll")]
        public static extern bool IsWindow(IntPtr hwnd);

        [DllImport("user32.dll")]
        public static extern bool ShowWindow(IntPtr hwnd, int mostrar);

        /// <summary>Arranca un programa. Con <paramref name="sinActivar"/> su primera ventana sale sin coger el foco
        /// (SW_SHOWNOACTIVATE, como hace DDCoop.Juego.ProcesoJuego en las pruebas). Devuelve el pid y el manejador del proceso
        /// (hay que cerrarlo con CloseHandle); lanza Win32Exception si Windows no lo arranca.</summary>
        public static int Arrancar(string exe, string argumentos, string carpeta, bool sinActivar, out IntPtr proceso)
        {
            var arranque = new STARTUPINFO();
            arranque.cb = Marshal.SizeOf(typeof(STARTUPINFO));
            if (sinActivar)
            {
                arranque.dwFlags = StartfUseShowWindow;
                arranque.wShowWindow = SwShowNoActivate;
            }

            var linea = new StringBuilder(Logica.Comillas(exe));
            if (!string.IsNullOrEmpty(argumentos)) linea.Append(' ').Append(argumentos);
            PROCESS_INFORMATION info;
            if (!CreateProcessW(exe, linea, IntPtr.Zero, IntPtr.Zero, false, 0, IntPtr.Zero, carpeta, ref arranque, out info))
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            CloseHandle(info.hThread);
            proceso = info.hProcess;
            return info.dwProcessId;
        }

        /// <summary>Una ventana visible de primer nivel de ese proceso, o cero si aun no tiene.</summary>
        public static IntPtr VentanaVisibleDe(int pid)
        {
            IntPtr encontrada = IntPtr.Zero;
            EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                uint suyo;
                GetWindowThreadProcessId(h, out suyo);
                if (suyo == (uint)pid && IsWindowVisible(h))
                {
                    encontrada = h;
                    return false;
                }

                return true;
            }, IntPtr.Zero);
            return encontrada;
        }
    }
}
