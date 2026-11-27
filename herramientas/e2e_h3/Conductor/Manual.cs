using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using DDCoop.Juego;

namespace DDCoop.E2eH3;

/// <summary>
/// MODO MANUAL del conductor (experimento X-10: ¿entiende el mod a una PERSONA y no solo a los guiones?). Lo lanza
/// `herramientas\probar\probar_combate.ps1` con `--modo manual`. Hace el MISMO montaje que la aceptacion `e2e_h3`
/// (guarda de memoria, instantaneas en P y Q, dos demonios con sus juegos, Ana va a la sala de encima, Beto llega
/// por trasplante, reparto J1 = H1 y H2 / J2 = H7 y H8, `expedicion abrir`) y AHI SE PARA: no hay jugadores simulados
/// ni fallo provocado. Juega el dueno, con su raton, en dos ventanas VISIBLES (Ana a la izquierda, Beto a la derecha).
/// La consola es el ARBITRO, en castellano llano: a quien le toca, que se hizo, que se ignoro y por que, y cuando
/// hay una diferencia y se repara. Lo tecnico va a `salida-conductor.txt`.
/// Termina cuando acaba el combate, con Intro, con Ctrl+C o si se cierra una ventana a mano: cierra la expedicion,
/// manda `salir` a los dos demonios (cada uno cierra SU juego con WM_CLOSE; aqui NUNCA se mata nada), comprueba que no
/// queda nada vivo y que la huella real no cambio, y escribe el RESUMEN.
/// Lo que deja en la carpeta de la sesion: INDICE.txt lo dice fichero a fichero.
/// `--prueba si`: un interruptor para probar ESTE modo sin persona: hace de «persona» por el camino del jugador
/// (CanalPorHiloRemoto) solo en tres turnos y simula el Intro. No acredita el raton de verdad.
/// </summary>
internal static partial class Programa
{
    private static readonly UTF8Encoding Utf8 = new(false);
    private static readonly JsonSerializerOptions JsonLlano = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    private static StreamWriter? _arbitro, _eventos, _foco;
    private static string _motivoDeCierre = "";

    /// <summary>Lo que ve la persona. Va tambien, con hora, a `arbitro.txt` y a la salida tecnica.</summary>
    private static void Arbitro(string texto = "")
    {
        lock (Candado)
        {
            Console.WriteLine(texto);
            _arbitro?.WriteLine(texto.Length == 0 ? "" : $"{DateTime.Now:HH:mm:ss} {texto}");
            _arbitro?.Flush();
            if (texto.Length > 0) _copia?.WriteLine($"{DateTime.Now:HH:mm:ss.fff} ARBITRO {texto}");
            _copia?.Flush();
        }
    }

    private const string AvisoDeAntivirus =
        "Si el juego se ha cerrado solo o su ejecutable ha desaparecido, lo más probable es que lo haya bloqueado el antivirus: " +
        "mira «Seguridad de Windows > Protección antivirus y contra amenazas > Historial de protección». Yo no toco el antivirus.";

    private static void PedirCierre(string motivo)
    {
        lock (Candado)
            if (_motivoDeCierre.Length == 0) _motivoDeCierre = motivo;
        CierrePedido.Set();
    }

    // =================================================================================================================
    // Windows: donde estan las ventanas y quien tiene el foco (solo se mira; lo unico que se mueve es la ventana de
    // NUESTROS juegos si no salio en su sitio, sin activarla, y el foco se DEVUELVE a quien lo tenia)
    // =================================================================================================================
    private static class Win
    {
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] public struct MONITORINFO { public int cbSize; public RECT rcMonitor, rcWork; public uint dwFlags; }
        public delegate bool EnumWindowsProc(nint hwnd, nint lParam);
        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc f, nint l);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(nint hwnd, out uint pid);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(nint hwnd);
        [DllImport("user32.dll")] public static extern bool IsWindow(nint hwnd);
        [DllImport("user32.dll")] public static extern bool IsIconic(nint hwnd);
        [DllImport("user32.dll")] public static extern bool GetClientRect(nint hwnd, out RECT r);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(nint hwnd, out RECT r);
        [DllImport("user32.dll")] public static extern bool ClientToScreen(nint hwnd, ref POINT p);
        [DllImport("user32.dll")] public static extern nint MonitorFromWindow(nint hwnd, uint flags);
        [DllImport("user32.dll")] public static extern bool GetMonitorInfoW(nint monitor, ref MONITORINFO info);
        [DllImport("user32.dll")] public static extern nint GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(nint hwnd);
        [DllImport("user32.dll")] public static extern bool AttachThreadInput(uint a, uint b, bool attach);
        [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] public static extern bool SetWindowPos(nint hwnd, nint despues, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(nint contexto);
        [DllImport("user32.dll")] public static extern nint SetThreadDpiAwarenessContext(nint contexto);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern nint OpenProcess(uint acceso, bool heredar, uint pid);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool CloseHandle(nint h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern bool QueryFullProcessImageNameW(nint h, uint formato, StringBuilder ruta, ref uint largo);

        /// <summary>La ruta del ejecutable de ese proceso, pidiendo lo MINIMO (PROCESS_QUERY_LIMITED_INFORMATION: ni
        /// lee su memoria ni enumera sus modulos, que es lo que hace `Process.MainModule`). «» si no se puede.</summary>
        public static string RutaDe(uint pid)
        {
            nint h = OpenProcess(0x1000, false, pid);
            if (h == 0) return "";
            try
            {
                var ruta = new StringBuilder(1024);
                uint largo = (uint)ruta.Capacity;
                return QueryFullProcessImageNameW(h, 0, ruta, ref largo) ? ruta.ToString(0, (int)largo) : "";
            }
            finally { CloseHandle(h); }
        }
    }

    /// <summary>Como el laboratorio (`SetProcessDpiAwareness(2)`): este hilo ve las ventanas en PIXELES REALES. Con la
    /// pantalla del dueno al 150 % [MEDIDO: AppliedDPI 144], sin esto una ventana de 1280x720 «mide» 853x480.</summary>
    private static void PixelesReales()
    {
        try { Win.SetThreadDpiAwarenessContext(-3); } catch (EntryPointNotFoundException) { /* Windows antiguo */ }
    }

    private sealed record Medida(nint Hwnd, int X, int Y, int Ancho, int Alto, Win.RECT Marco, Win.RECT Pantalla, bool Minimizada)
    {
        public bool Es1280x720 => Ancho == 1280 && Alto == 720;
        public bool Cabe => X >= Pantalla.Left && Y >= Pantalla.Top && X + Ancho <= Pantalla.Right && Y + Alto <= Pantalla.Bottom;
        public override string ToString() => Minimizada ? "minimizada" :
            $"area de juego en ({X},{Y}) de {Ancho}x{Alto}; marco ({Marco.Left},{Marco.Top})-({Marco.Right},{Marco.Bottom}); pantalla ({Pantalla.Left},{Pantalla.Top})-({Pantalla.Right},{Pantalla.Bottom})";
    }

    private static nint VentanaDe(uint pid)
    {
        nint mejor = 0;
        long mayor = -1;
        Win.EnumWindows((h, _) =>
        {
            Win.GetWindowThreadProcessId(h, out uint suyo);
            if (suyo != pid || !Win.IsWindowVisible(h)) return true;
            if (Win.IsIconic(h)) { if (mayor < 0) { mayor = 0; mejor = h; } return true; }
            if (Win.GetClientRect(h, out var r) && r.Right > 200 && r.Bottom > 200 && (long)r.Right * r.Bottom > mayor) { mayor = (long)r.Right * r.Bottom; mejor = h; }
            return true;
        }, 0);
        return mejor;
    }

    private static Medida? Medir(nint hwnd)
    {
        if (hwnd == 0 || !Win.IsWindow(hwnd)) return null;
        var info = new Win.MONITORINFO { cbSize = Marshal.SizeOf<Win.MONITORINFO>() };
        Win.GetMonitorInfoW(Win.MonitorFromWindow(hwnd, 2), ref info);            // 2 = el monitor mas cercano
        Win.GetWindowRect(hwnd, out var marco);
        if (Win.IsIconic(hwnd)) return new Medida(hwnd, 0, 0, 0, 0, marco, info.rcMonitor, true);
        Win.GetClientRect(hwnd, out var c);
        var origen = new Win.POINT();
        Win.ClientToScreen(hwnd, ref origen);
        return new Medida(hwnd, origen.X, origen.Y, c.Right, c.Bottom, marco, info.rcMonitor, false);
    }

    /// <summary>
    /// Hilo que MIRA las ventanas mientras dura la sesion: (1) cada juego recien lanzado o relanzado: ¿salio donde
    /// debe y a 1280x720? Si no salio en su sitio se recoloca SIN activarla y sin cambiarle el tamano; si no cabe o no
    /// mide lo que debe, se dice UNA vez y se sigue. (2) El foco: [MEDIDO por el laboratorio, AGENTS.md] una instancia
    /// recien lanzada se pone delante un instante aunque se lance sin activar; como hace `lab.py lanzar`, si un juego
    /// NUESTRO recien nacido se queda con el primer plano, se devuelve a la ventana que lo tenia. Todo queda apuntado
    /// en `foco.txt` (sin titulos de ventana: solo proceso y pid).
    /// </summary>
    private sealed class VigiaDeVentanas
    {
        private const double RecienNacidoS = 15;
        private readonly string _raicesP, _raicesQ;
        private readonly bool _devolver;
        private readonly Func<IReadOnlyList<(Demonio D, (int X, int Y) Sitio)>> _demonios;
        private readonly Dictionary<Demonio, uint> _revisado = new();
        private readonly Dictionary<Demonio, Medida> _medidas = new();
        private readonly HashSet<string> _avisado = new();
        private readonly ManualResetEventSlim _fin = new(false);
        private readonly Thread _hilo;
        private nint _anterior, _ultimaAjena;
        public int FocosDevueltos { get; private set; }
        public int FocosQuitados { get; private set; }
        public int Recolocadas { get; private set; }

        public VigiaDeVentanas(string lab, bool devolver, Func<IReadOnlyList<(Demonio D, (int X, int Y) Sitio)>> demonios)
        {
            _raicesP = Path.Combine(lab, "raices", "P") + Path.DirectorySeparatorChar;
            _raicesQ = Path.Combine(lab, "raices", "Q") + Path.DirectorySeparatorChar;
            _devolver = devolver;
            _demonios = demonios;
            _hilo = new Thread(Vigilar) { IsBackground = true, Name = "vigia-ventanas" };
            _hilo.Start();
        }

        public Medida? De(Demonio d) { lock (_medidas) return _medidas.GetValueOrDefault(d); }

        public void Parar()
        {
            _fin.Set();
            _hilo.Join(2000);
        }

        private void Apuntar(string texto)
        {
            lock (Candado)
            {
                _foco?.WriteLine($"{DateTime.Now:HH:mm:ss.fff} {texto}");
                _foco?.Flush();
            }
        }

        private (bool Nuestro, double EdadS, string Nombre) Quien(uint pid)
        {
            try
            {
                using var p = Process.GetProcessById((int)pid);
                string nombre = p.ProcessName;
                if (nombre != "Darkest") return (false, 0, nombre);
                string ruta = Win.RutaDe(pid);
                bool nuestro = ruta.StartsWith(_raicesP, StringComparison.OrdinalIgnoreCase) || ruta.StartsWith(_raicesQ, StringComparison.OrdinalIgnoreCase);
                return (nuestro, (DateTime.Now - p.StartTime).TotalSeconds, nombre + (nuestro ? (ruta.StartsWith(_raicesP, StringComparison.OrdinalIgnoreCase) ? " (P, Ana)" : " (Q, Beto)") : " (otro)"));
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
            {
                return (false, 0, "?");
            }
        }

        private void Vigilar()
        {
            PixelesReales();
            var reloj = Stopwatch.StartNew();
            long ultimaRevision = -1000;
            while (!_fin.IsSet)
            {
                try
                {
                    MirarFoco();
                    if (reloj.ElapsedMilliseconds - ultimaRevision >= 500)
                    {
                        ultimaRevision = reloj.ElapsedMilliseconds;
                        foreach (var (d, sitio) in _demonios()) Revisar(d, sitio);
                    }
                }
                catch (Exception e) when (e is not OutOfMemoryException)
                {
                    Apuntar("excepcion del vigia: " + e.Message);
                }

                _fin.Wait(50);
            }
        }

        private void MirarFoco()
        {
            nint delante = Win.GetForegroundWindow();
            if (delante == _anterior) return;
            _anterior = delante;
            if (delante == 0) { Apuntar("primer plano: ninguna ventana"); return; }
            uint hilo = Win.GetWindowThreadProcessId(delante, out uint pid);
            var (nuestro, edad, nombre) = Quien(pid);
            Apuntar($"primer plano: ventana {delante:X} de {nombre} pid {pid}{(nuestro ? $", juego nuestro de {edad:0.0} s" : "")}");
            if (!nuestro) { _ultimaAjena = delante; return; }
            if (edad > RecienNacidoS) return;                       // un juego ya asentado: lo ha puesto delante la persona
            FocosQuitados++;
            if (!_devolver || _ultimaAjena == 0 || !Win.IsWindow(_ultimaAjena)) { Apuntar("  un juego recien lanzado se ha puesto delante; no se devuelve el foco"); return; }
            uint yo = Win.GetCurrentThreadId();
            Win.AttachThreadInput(yo, hilo, true);
            bool hecho = Win.SetForegroundWindow(_ultimaAjena);
            Win.AttachThreadInput(yo, hilo, false);
            bool devuelto = hecho && Win.GetForegroundWindow() == _ultimaAjena;
            if (devuelto) FocosDevueltos++;
            Apuntar($"  un juego recien lanzado se ha puesto delante: foco {(devuelto ? "DEVUELTO" : "NO devuelto")} a la ventana {_ultimaAjena:X} que lo tenia");
        }

        private void Revisar(Demonio d, (int X, int Y) sitio)
        {
            uint pid = d.PidJuego;
            if (pid == 0 || _revisado.GetValueOrDefault(d) == pid) return;
            var m = Medir(VentanaDe(pid));
            if (m is null) return;                                  // aun sin ventana: en la vuelta siguiente
            _revisado[d] = pid;
            string quien = d.Instancia == "P" ? "IZQUIERDA (Ana)" : "DERECHA (Beto)";
            if (m.Minimizada)
            {
                Decir($"VENTANA {d.Nombre} pid {pid}: minimizada (no se toca)");
                if (_avisado.Add("min" + d.Nombre)) Arbitro($"  Aviso: la ventana {quien} esta minimizada; yo no la toco: restaurala tu desde la barra de tareas.");
                return;
            }

            if (Math.Abs(m.X - sitio.X) > 2 || Math.Abs(m.Y - sitio.Y) > 2)
            {
                // No salio en su sitio: se mueve SOLO esa ventana (la del juego que lanzo este guion), sin activarla,
                // sin cambiar su tamano ni su orden. 0x1 SWP_NOSIZE | 0x4 SWP_NOZORDER | 0x10 SWP_NOACTIVATE.
                Win.SetWindowPos(m.Hwnd, 0, m.Marco.Left + (sitio.X - m.X), m.Marco.Top + (sitio.Y - m.Y), 0, 0, 0x1 | 0x4 | 0x10);
                Recolocadas++;
                var antes = m;
                m = Medir(m.Hwnd) ?? m;
                Decir($"VENTANA {d.Nombre} pid {pid}: salio en ({antes.X},{antes.Y}) y se ha recolocado sin activarla -> {m}");
            }
            else Decir($"VENTANA {d.Nombre} pid {pid}: {m}");

            lock (_medidas) _medidas[d] = m;
            if (!m.Es1280x720 && _avisado.Add("tam" + d.Nombre))
                Arbitro($"  Aviso: la ventana {quien} mide {m.Ancho}x{m.Alto} y no 1280x720: los clics pueden no caer donde deben. Sigo.");
            if (!m.Cabe && _avisado.Add("cabe" + d.Nombre))
                Arbitro($"  Aviso: la ventana {quien} no cabe entera en la pantalla (esta en {m.X},{m.Y} y mide {m.Ancho}x{m.Alto}; la pantalla es de {m.Pantalla.Right - m.Pantalla.Left}x{m.Pantalla.Bottom - m.Pantalla.Top}). Sigo.");
        }
    }

    // =================================================================================================================
    // Nombres para una persona
    // =================================================================================================================
    /// <summary>Lo que el arbitro sabe de la partida y lo que va contando para el resumen.</summary>
    private sealed class Mesa
    {
        public Dictionary<int, (string Nombre, string Clase)> Heroes = new();
        public Dictionary<int, string[]> Habilidades = new();
        public List<Actor> Actores = new();
        public int Turno, HeroeDeTurno, SeqEnMarcha;
        public string DuenoDeTurno = "";
        public bool TurnoAbierto, OrdenEnMarcha, Reparando, Terminado;
        public DateTime InicioDeReparacion, HoraDelCommit, HoraDeLaConfirmacion;
        public string Final = "";
        // para el resumen
        public int Acciones, ALaPrimera, AccionesDeAna, AccionesDeBeto, Coincidencias, NoAplicadas, Rechazadas, Desincronizaciones;
        public int ConfirmacionesDelTurno, TropiezosDelTurno, Elecciones;
        public List<double> Reparaciones = new();
        public List<double> LatenciasMs = new();
        public SortedDictionary<string, int> Ignorados = new(StringComparer.Ordinal);
        public SortedDictionary<string, int> NoInterpretados = new(StringComparer.Ordinal);
        public HashSet<string> PuntosCantados = new();
    }

    // Solo las cuatro clases de la campana de pruebas, con las palabras que ya usa el proyecto; las demas, su id.
    private static readonly Dictionary<string, string> ClaseLlana = new(StringComparer.Ordinal)
    {
        ["crusader"] = "cruzado", ["highwayman"] = "bandolero", ["plague_doctor"] = "médico de la peste", ["vestal"] = "vestal",
    };

    private static string Lado(string jugador) => jugador == "J1" ? "IZQUIERDA (Ana)" : "DERECHA (Beto)";

    private static string Lado(Demonio d) => d.Instancia == "P" ? "IZQUIERDA (Ana)" : "DERECHA (Beto)";

    private static string NombreDe(int heroe, Mesa mesa)
    {
        if (!mesa.Heroes.TryGetValue(heroe, out var h)) return "el héroe " + heroe.ToString(CultureInfo.InvariantCulture);
        string clase = ClaseLlana.GetValueOrDefault(h.Clase, h.Clase.Replace('_', ' '));
        return h.Nombre.Length > 0 ? $"{h.Nombre} ({clase})" : $"el {clase}";
    }

    /// <summary>De «Habilidad H7 disorienting_blast#4 -> M22@2» / «Pasar H2» a quien hizo que sobre quien.</summary>
    private static string DescribirAccion(string accion, Mesa mesa)
    {
        var m = Regex.Match(accion, @"^Habilidad H(\d+) (\S+)#(\d+) -> ([HM])(\d+)(?:@(\d+))?");
        if (m.Success)
        {
            int heroe = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), id = int.Parse(m.Groups[5].Value, CultureInfo.InvariantCulture);
            string sobre;
            if (m.Groups[4].Value == "H") sobre = id == heroe ? "sobre sí mismo" : "sobre su compañero " + NombreDe(id, mesa);
            else
            {
                var enemigo = mesa.Actores.FirstOrDefault(a => !a.EsHeroe && a.Guid == id);
                sobre = $"sobre el enemigo del puesto {(m.Groups[6].Success ? m.Groups[6].Value : "?")}" + (enemigo is null ? "" : enemigo.Cadaver ? " (un cadáver)" : $" ({enemigo.Clase})");
            }

            return $"{NombreDe(heroe, mesa)} usa su habilidad {m.Groups[3].Value} ({m.Groups[2].Value}) {sobre}.";
        }

        m = Regex.Match(accion, @"^Pasar H(\d+)");
        return m.Success ? $"{NombreDe(int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), mesa)} pasa su turno." : accion;
    }

    private static string NombreDeTecla(string hex)
    {
        if (!int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int codigo)) return "una tecla";
        return codigo switch
        {
            >= 0x31 and <= 0x34 => "la tecla " + (char)codigo,
            0x35 => "la tecla 5 (mover)",
            0x1B => "Esc",
            0x09 => "Tab",
            0x20 => "la barra espaciadora",
            0x0D => "Intro",
            >= 0x61 and <= 0x7A => "la tecla " + char.ToUpperInvariant((char)codigo),
            _ => "una tecla (código " + hex + ")",
        };
    }

    private static string Duracion(double segundos) => segundos >= 60 ? $"{(int)(segundos / 60)} min {(int)(segundos % 60)} s" : $"{segundos:0} s";

    // =================================================================================================================
    // EL MODO MANUAL
    // =================================================================================================================
    private static int Manual(string proyecto, string lab, string pasada, int esperaMemoria, int plazoBarrera, Dictionary<string, string> o)
    {
        _soloFichero = true;
        bool prueba = o.GetValueOrDefault("prueba", "no") == "si";
        bool devolverFoco = o.GetValueOrDefault("devolver-foco", "si") == "si";
        static (int X, int Y) Sitio(string texto, (int, int) defecto)
        {
            var xy = texto.Split(',');
            return xy.Length == 2 && int.TryParse(xy[0], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int x) && int.TryParse(xy[1], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int y) ? (x, y) : defecto;
        }

        var sitioAna = Sitio(o.GetValueOrDefault("ventana-ana", ""), (0, 60));
        var sitioBeto = Sitio(o.GetValueOrDefault("ventana-beto", ""), (1280, 60));
        try { Win.SetProcessDpiAwarenessContext(-4); } catch (EntryPointNotFoundException) { /* Windows antiguo: se pide por hilo */ }
        PixelesReales();
        _arbitro = new StreamWriter(Path.Combine(pasada, "arbitro.txt"), false, Utf8);
        _eventos = new StreamWriter(Path.Combine(pasada, "eventos-del-jugador.jsonl"), false, Utf8);
        _foco = new StreamWriter(Path.Combine(pasada, "foco.txt"), false, Utf8);
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; PedirCierre("Ctrl+C"); };
        if (!prueba)
            new Thread(() =>
            {
                try { if (Console.ReadLine() is not null) PedirCierre("Intro en la consola"); }
                catch (Exception e) when (e is IOException or InvalidOperationException) { /* sin consola: solo vale Ctrl+C */ }
            }) { IsBackground = true, Name = "intro" }.Start();
        _alEsperarMemoria = detalle => Arbitro($"      Ahora mismo el PC no tiene memoria libre de sobra para abrir el juego ({detalle}). Espero 5 minutos y lo vuelvo a mirar; para dejarlo, Ctrl+C.");

        string exe = Path.Combine(proyecto, "src", "DDCoop.Demonio", "bin", "Debug", "net9.0-windows", "DDCoop.Demonio.exe");
        string agente = Path.Combine(proyecto, "herramientas", "e2e_h3", "agente", "DDCoop.Agente.dll");
        string plantillas = Path.Combine(lab, "plantillas");
        string perfilP = Path.Combine(lab, "usuarios", "P", "Documents", "Darkest", "profile_0"), perfilQ = Path.Combine(lab, "usuarios", "Q", "Documents", "Darkest", "profile_0");
        var geo = new GeometriaDeCombate(1280);
        var mesa = new Mesa();
        var tiempos = new List<(string Paso, double Segundos)>();
        var problemas = new List<string>();
        Decir($"=== MODO MANUAL ({DateTime.Now:yyyy-MM-dd HH:mm:ss}){(prueba ? " CON EL INTERRUPTOR DE PRUEBA (la «persona» es el guion, tres turnos)" : "")}; ventanas: Ana {sitioAna}, Beto {sitioBeto}; devolver foco: {devolverFoco} ===");
        Arbitro("=== COMBATE COOPERATIVO DE PRUEBA: juegas tú, con tu ratón, en dos ventanas ===");
        Arbitro("Voy a abrir DOS ventanas del juego: a la IZQUIERDA la de Ana y a la DERECHA la de Beto.");
        Arbitro("Prepararlo tarda alrededor de minuto y medio. No toques las ventanas hasta que te diga «Te toca».");
        Arbitro("Para terminar cuando quieras: pulsa Intro en ESTA consola (o Ctrl+C). Yo cierro los dos juegos con orden.");
        if (prueba) Arbitro("(INTERRUPTOR DE PRUEBA: hoy la «persona» es el propio guion, en tres turnos, y luego simula el Intro.)");
        Arbitro();
        foreach (string f in new[] { exe, agente, Path.Combine(plantillas, "menu.bin"), Path.Combine(lab, "lab.py") })
            if (!File.Exists(f)) { Arbitro("No puedo empezar: falta " + f); return 3; }
        // [MEDIDO 2026-10-05 20:40] Microsoft Defender puede poner en CUARENTENA el ejecutable de una instancia del
        // laboratorio (deteccion «Behavior:Win32/DefenseEvasion.A!ml»): el juego muere a mitad de una carga y el
        // fichero desaparece. Aqui solo se MIRA si esta (sin abrirlo) y se dice; arreglarlo es cosa del dueno.
        foreach (string n in new[] { "P", "Q" })
        {
            string juego = Path.Combine(lab, "raices", n, "_windowsnosteam", "win64", "Darkest.exe");
            if (File.Exists(juego)) continue;
            Arbitro($"No puedo empezar: falta el ejecutable del juego de prueba «{n}»: {juego}");
            Arbitro(AvisoDeAntivirus);
            return 3;
        }

        // Las trazas del agente de cada juego son un fichero que crece: se apunta por donde va para copiar solo lo de hoy.
        var agenteLog = new Dictionary<string, long>();
        foreach (string n in new[] { "P", "Q" })
        {
            string ruta = Path.Combine(lab, "raices", n, "agente.log");
            agenteLog[n] = File.Exists(ruta) ? new FileInfo(ruta).Length : 0;
        }

        Demonio? ana = null, beto = null;
        VigiaDeVentanas? vigia = null;
        bool empezo = false, abierta = false;
        var relojTotal = Stopwatch.StartNew();
        var relojPaso = new Stopwatch();
        string pasoActual = "";
        void Paso(int n, string texto, int aprox)
        {
            if (pasoActual.Length > 0) { tiempos.Add((pasoActual, relojPaso.Elapsed.TotalSeconds)); Arbitro($"      hecho en {relojPaso.Elapsed.TotalSeconds:0} s."); }
            if (CierrePedido.IsSet) throw new Abortar("se pidió terminar");
            pasoActual = texto;
            relojPaso.Restart();
            Arbitro($"[{n}/6] {texto} (unos {aprox} s)");
        }

        (Match M, int I, DateTime Hora) Espera(Demonio d, string patron, int desde, int plazoS, string fatal, string siNo)
        {
            var r = d.Esperar(patron, desde, plazoS, fatal, callado: true);
            if (r is not null) return r.Value;
            throw new Abortar(CierrePedido.IsSet ? "se pidió terminar" : siNo);
        }

        double juegoS = 0;
        try
        {
            // --- 1. Preparar P y Q (solo P y Q: A y B son de otro trabajo) ---
            Paso(1, "Comprobando la memoria y dejando listas las dos partidas de prueba", 10);
            var estado = LabJson("estado") ?? throw new Abortar("el laboratorio no contesta (lab.py estado).");
            foreach (var ficha in estado.EnumerateArray())
            {
                string n = ficha.GetProperty("raiz").GetString() ?? "";
                if (n is "P" or "Q" && ficha.GetProperty("viva").GetBoolean())
                {
                    Arbitro($"      Había un juego de prueba abierto de antes ({n}): lo cierro con orden.");
                    Decir("    " + Lab("cerrar", n));
                }
            }

            foreach (string n in new[] { "P", "Q" }) Lab("opciones", n, "combat_pivot_camera=0");
            var r = LabJson("instantanea", "restaurar", "P", "ruinas-entrada");
            if (r is null || !r.Value.GetProperty("identica").GetBoolean()) throw new Abortar("no pude restaurar la partida de la mazmorra en P (instantánea ruinas-entrada).");
            r = LabJson("instantanea", "restaurar", "Q", "pueblo-semana1");
            if (r is null || !r.Value.GetProperty("identica").GetBoolean()) throw new Abortar("no pude restaurar la partida del pueblo en Q (instantánea pueblo-semana1).");
            Decir($"  instantaneas restauradas: P = ruinas-entrada, Q = pueblo-semana1; raid en P: {File.Exists(Path.Combine(perfilP, "persist.raid.json"))}, en Q: {File.Exists(Path.Combine(perfilQ, "persist.raid.json"))}");
            var huella = LabJson("huella");
            Decir($"  huella de las partidas REALES antes: {huella?.GetProperty("huella").GetString()} ({huella?.GetProperty("ficheros").GetInt32()} ficheros)");
            if (huella is null || huella.Value.GetProperty("huella").GetString() != HuellaReal || huella.Value.GetProperty("ficheros").GetInt32() != 51)
                throw new Abortar("la huella de tus partidas REALES no es la esperada: no lanzo nada. (Tus partidas no se han tocado; avisa a quien mantiene esto.)");

            string[] Comunes((int X, int Y) sitio) => ["--juego-plantillas", plantillas, "--juego-agente", agente, "--juego-semilla", "12345",
                "--juego-ventana", $"{sitio.X},{sitio.Y}", "--juego-trazas", "--juego-entrada", "--vida-maxima", "5400"];

            // --- 2. Ana: anfitrion con su juego (P) ---
            Paso(2, "Abriendo el juego de Ana (ventana IZQUIERDA) y entrando en la mazmorra", 25);
            if (!EsperarMemoria("Ana", esperaMemoria, holgura: true)) throw new Abortar(CierrePedido.IsSet ? "se pidió terminar" : "no hay memoria libre para abrir el juego.");
            empezo = true;
            vigia = new VigiaDeVentanas(lab, devolverFoco, () => new[] { (ana, sitioAna), (beto, sitioBeto) }.Where(x => x.Item1 is not null).Select(x => (x.Item1!, x.Item2)).ToList());
            ana = new Demonio("Ana", "P", exe, new[] { "anfitrion", "--nombre", "Ana", "--datos", Path.Combine(pasada, "ana"), "--escucha", "127.0.0.1:0",
                "--juego-raiz", Path.Combine(lab, "raices", "P"), "--juego-usuario", Path.Combine(lab, "usuarios", "P"), "--juego-entrar", "--plazo-barrera", plazoBarrera.ToString(CultureInfo.InvariantCulture) }.Concat(Comunes(sitioAna)), lab)
                { Ventana = $"{sitioAna.X},{sitioAna.Y}" };
            Espera(ana, @"^EVT JUEGO_LANZADO pid=(\d+) segundos=(\S+) ", 0, 180, "^EVT JUEGO_NO_LANZADO ", "el juego de Ana no arrancó.");
            Espera(ana, @"^EVT JUEGO_DENTRO segundos=(\S+) ", 0, 300, "^EVT JUEGO_NO_LANZADO ", "el juego de Ana no entró en su partida.");
            int puerto = int.Parse(Espera(ana, @"^EVT ESCUCHANDO en=127\.0\.0\.1:(\d+)$", 0, 60, "", "el programa de Ana no llegó a escuchar.").M.Groups[1].Value, CultureInfo.InvariantCulture);

            // --- 3. Ana va a la sala de encima: empieza el combate ---
            Paso(3, "Ana camina hasta la sala de al lado, donde empieza el combate", 25);
            _ = ana.Orden("sala 0 -1", @"^EVT JUEGO_EN_SALA segundos=(\S+) linea=""([^""]*)""", 240, callado: true) ?? throw new Abortar(CierrePedido.IsSet ? "se pidió terminar" : "Ana no llegó a la sala del combate.");
            var relojTurno = Stopwatch.StartNew();
            Dictionary<string, string> combate;
            do { Thread.Sleep(500); combate = ana.Pares("combate", "COMBATE"); } while (combate.GetValueOrDefault("espera_heroe") != "si" && relojTurno.Elapsed.TotalSeconds < 60 && !CierrePedido.IsSet);
            if (combate.GetValueOrDefault("espera_heroe") != "si") throw new Abortar(CierrePedido.IsSet ? "se pidió terminar" : "el combate de Ana no llegó al turno de un héroe.");

            // --- 4. Beto: su juego (Q), con OTRA partida ---
            Paso(4, "Abriendo el juego de Beto (ventana DERECHA)", 10);
            if (!EsperarMemoria("Beto", esperaMemoria, holgura: false)) throw new Abortar(CierrePedido.IsSet ? "se pidió terminar" : "no hay memoria libre para abrir el segundo juego.");
            beto = new Demonio("Beto", "Q", exe, new[] { "unirse", "--nombre", "Beto", "--datos", Path.Combine(pasada, "beto"), "--semilla", "127.0.0.1:" + puerto,
                "--juego-raiz", Path.Combine(lab, "raices", "Q"), "--juego-usuario", Path.Combine(lab, "usuarios", "Q") }.Concat(Comunes(sitioBeto)), lab)
                { Ventana = $"{sitioBeto.X},{sitioBeto.Y}" };
            Espera(beto, @"^EVT JUEGO_LANZADO pid=(\d+) segundos=(\S+) ", 0, 180, "^EVT JUEGO_NO_LANZADO ", "el juego de Beto no arrancó.");
            Espera(beto, @"^EVT ADMITIDO yo=J2 guardian=J1 ", 0, 120, "", "Beto no pudo unirse a la partida de Ana.");

            // --- 5. Beto llega al combate POR TRASPLANTE ---
            Paso(5, "Beto recibe la partida de Ana y aparece en el mismo combate (su ventana se cierra y se vuelve a abrir sola)", 20);
            var inst = Espera(beto, @"^EVT PERFIL_INSTALADO version=(\d+) ", 0, 300, "^EVT PERFIL_NO_INSTALADO ", "Beto no pudo cargar la partida de Ana.");
            _ = ana.Esperar(@"^EVT BARRERA_FIN version=" + inst.M.Groups[1].Value, 0, 60, callado: true);
            var sitB = beto.Pares("combate", "COMBATE");
            Decir($"  Beto tras el trasplante: espera_heroe={sitB.GetValueOrDefault("espera_heroe")} actor={sitB.GetValueOrDefault("actor")} (Ana: {combate.GetValueOrDefault("actor")})");

            // --- 6. Reparto y apertura ---
            Paso(6, "Repartiendo los héroes e igualando los dos juegos (las DOS ventanas se cierran y se vuelven a abrir solas)", 25);
            foreach (var h in ana.Pares("habilidades", "HABILIDADES"))
                if (h.Key.Length > 1 && int.TryParse(h.Key[1..], NumberStyles.None, CultureInfo.InvariantCulture, out int id)) mesa.Habilidades[id] = h.Value.Split(',');
            var lista = ana.Orden("heroes", @"^EVT HEROES lista=""(.*)""$", 30, callado: true)?.M.Groups[1].Value ?? "";
            foreach (string ficha in lista.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                var p = ficha.Split(':', 3);
                if (p.Length == 3 && int.TryParse(p[0], NumberStyles.None, CultureInfo.InvariantCulture, out int id)) mesa.Heroes[id] = (p[2], p[1]);
            }

            Decir("  heroes segun la partida de Ana: " + string.Join("; ", mesa.Heroes.Select(h => $"H{h.Key} = {h.Value.Nombre} ({h.Value.Clase})")));
            int antesDeAbrir = ana.Cuantas, antesDeAbrirB = beto.Cuantas;
            ana.Escribir("reparto J1=1,2 J2=7,8");
            Espera(ana, @"^EVT EXPEDICION abierta=no .* reparto=""H1=J1 H2=J1 H7=J2 H8=J2""", antesDeAbrir, 30, "", "no se pudo fijar el reparto de héroes.");
            ana.Escribir("expedicion abrir");
            var marcha = Espera(ana, @"^EVT EXPEDICION_(EN_MARCHA|NO_ABIERTA) detalle=""(.*)""", antesDeAbrir, 400, "", "la partida cooperativa no llegó a abrirse.");
            if (marcha.M.Groups[1].Value != "EN_MARCHA") throw new Abortar("la partida cooperativa no se abrió: " + marcha.M.Groups[2].Value);
            abierta = true;
            var alineacion = Espera(ana, @"^EVT (BARRERAS_IGUALES ronda=1 punto=0 .* juegos=2 clase=TurnoDeHeroe|DESINCRONIZACION )", antesDeAbrir, 120, "", "los dos juegos no llegaron a igualarse.");
            tiempos.Add((pasoActual, relojPaso.Elapsed.TotalSeconds));
            Arbitro($"      hecho en {relojPaso.Elapsed.TotalSeconds:0} s.");
            pasoActual = "";
            if (!alineacion.M.Value.StartsWith("EVT BARRERAS_IGUALES", StringComparison.Ordinal)) Arbitro("  Aviso: al abrir, los dos juegos NO coincidían; el cooperativo lo va a reparar solo.");

            // Las ventanas: donde estan y una foto de cada una (PrintWindow: no las activa ni las mueve).
            Thread.Sleep(700);
            FotoYMedida(vigia, ana, beto, pasada, "al-empezar", problemas);
            Arbitro();
            Arbitro($"LISTO en {Duracion(relojTotal.Elapsed.TotalSeconds)}. A JUGAR.");
            Arbitro($"  Ventana IZQUIERDA (Ana):  {NombreDe(1, mesa)} y {NombreDe(2, mesa)}.");
            Arbitro($"  Ventana DERECHA (Beto):   {NombreDe(7, mesa)} y {NombreDe(8, mesa)}.");
            Arbitro("  En tu turno: tecla 1 a 4 (o clic en el icono de la habilidad) y clic en el objetivo. La X del estandarte = pasar.");
            Arbitro("  Si cambias de ventana, el primer clic puede servir solo para activarla: si no pasa nada, repítelo.");
            tiempos.Add(("TOTAL de la preparación", relojTotal.Elapsed.TotalSeconds));

            Thread? persona = null;
            if (prueba)
            {
                var (a, b, desde) = (ana, beto, antesDeAbrir);
                persona = new Thread(() => PersonaDePrueba(a, b, desde, geo, vigia, pasada, problemas)) { IsBackground = true, Name = "persona-de-prueba" };
                persona.Start();
            }

            var relojJuego = Stopwatch.StartNew();
            Jugar(ana, beto, mesa, antesDeAbrir, antesDeAbrirB, geo);
            juegoS = relojJuego.Elapsed.TotalSeconds;
            if (mesa.Terminado)
            {
                Arbitro();
                Arbitro(mesa.Final.Length > 0 ? mesa.Final : "El combate ha terminado.");
            }
        }
        catch (Abortar ex)
        {
            if (pasoActual.Length > 0) tiempos.Add((pasoActual + " (cortado)", relojPaso.Elapsed.TotalSeconds));
            if (!CierrePedido.IsSet)
            {
                Arbitro();
                Arbitro("No puedo seguir: " + ex.Message);
                problemas.Add("se cortó: " + ex.Message);
                // El juego que se muere solo a mitad de una carga (la tuberia del agente se rompe): casi seguro, el antivirus.
                if (new[] { ana, beto }.Any(d => d is not null && d.Lineas.Any(l => l.Contains("Pipe is broken", StringComparison.Ordinal) || l.StartsWith("EVT JUEGO conectado=no", StringComparison.Ordinal))))
                    Arbitro(AvisoDeAntivirus);
            }

            Decir("ABORTAR: " + ex.Message);
        }
        catch (Exception ex) when (ex is FalloNativo or IOException or InvalidOperationException or JsonException or KeyNotFoundException)
        {
            Arbitro();
            Arbitro("Ha fallado el guion (no el juego): " + ex.Message);
            problemas.Add("excepción del guion: " + ex.GetType().Name + ": " + ex.Message);
            Decir("EXCEPCION: " + ex);
        }
        finally
        {
            // CIERRE CON ORDEN, pase lo que pase: expedicion cerrar -> salir -> cada demonio cierra SU juego (WM_CLOSE).
            string motivo = _motivoDeCierre;
            CierrePedido.Reset();                                   // las esperas del cierre vuelven a valer
            if (empezo)
            {
                Arbitro();
                Arbitro($"Cerrando con orden{(motivo.Length > 0 ? " (" + motivo + ")" : "")}: tarda unos 10 s; no cierres nada a mano.");
                if (vigia is not null && ana is not null && beto is not null && abierta) FotoYMedida(vigia, ana, beto, pasada, "al-cerrar", null);
                if (abierta && ana is { Proceso.HasExited: false })
                {
                    int k = ana.Cuantas;
                    try { ana.Escribir("expedicion cerrar"); } catch (Exception e) when (e is IOException or InvalidOperationException or ObjectDisposedException) { /* ya se fue */ }
                    _ = ana.Esperar(@"^EVT (EXPEDICION abierta=no |ORDEN_FALLIDA )", k, 15, callado: true);
                    Thread.Sleep(300);
                }

                beto?.Despedir();
                ana?.Despedir();
            }

            vigia?.Parar();
        }

        // --- Lo que queda escrito, las comprobaciones del cierre y el RESUMEN ---
        var demonios = new[] { ana, beto }.Where(d => d is not null).Select(d => d!).ToArray();
        foreach (var d in demonios) File.WriteAllLines(Path.Combine(pasada, $"salida-{d.Nombre}.txt"), d.Lineas, Utf8);
        if (ana is not null && beto is not null)
        {
            try { CompararRegistros(lab, pasada, ana, beto); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException) { Decir("no se pudieron comparar los registros: " + ex.Message); }
        }

        foreach (var (n, desde) in agenteLog)
        {
            try
            {
                string ruta = Path.Combine(lab, "raices", n, "agente.log");
                if (!File.Exists(ruta)) continue;
                using var f = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                f.Seek(Math.Min(desde, f.Length), SeekOrigin.Begin);
                using var destino = File.Create(Path.Combine(pasada, $"agente-{n}.log"));
                f.CopyTo(destino);
            }
            catch (IOException ex) { Decir($"no se pudo copiar el agente.log de {n}: {ex.Message}"); }
        }

        bool nadaVivo = true;
        foreach (var d in demonios)
        {
            if (!d.Proceso.HasExited) { nadaVivo = false; problemas.Add($"el programa del cooperativo de {d.Nombre} (pid {d.Proceso.Id}) SIGUE VIVO (no lo mato)"); }
            else if (d.Proceso.ExitCode != 0) problemas.Add($"el programa del cooperativo de {d.Nombre} terminó con código {d.Proceso.ExitCode}");
            if (!d.Lineas.Contains("EVT FIN codigo=0")) problemas.Add($"el programa de {d.Nombre} no dijo «FIN codigo=0»");
            if (d.PidJuego != 0 && !d.Lineas.Contains("EVT JUEGO_CERRADO ok=si")) problemas.Add($"el programa de {d.Nombre} no confirmó que cerró su juego");
            foreach (uint pid in d.PidsAnteriores.Append(d.PidJuego).Where(p => p != 0))
            {
                var reloj = Stopwatch.StartNew();
                bool vivo = true;
                while (vivo && reloj.Elapsed.TotalSeconds < 30) { try { using var p = Process.GetProcessById((int)pid); vivo = p.ProcessName == "Darkest" && !p.HasExited; } catch (ArgumentException) { vivo = false; } catch (InvalidOperationException) { vivo = false; } if (vivo) Thread.Sleep(200); }
                if (vivo) { nadaVivo = false; problemas.Add($"el juego de {d.Nombre} (pid {pid}) SIGUE ABIERTO (no lo mato: ciérralo tú con su X)"); }
            }

            Decir($"  {d.Nombre}: demonio pid {d.Proceso.Id} {(d.Proceso.HasExited ? "terminado, codigo " + d.Proceso.ExitCode : "VIVO")}; juegos que tuvo: {string.Join(", ", d.PidsAnteriores.Append(d.PidJuego))}");
        }

        var estadoFinal = empezo ? LabJson("estado") : null;
        if (estadoFinal is not null)
            foreach (var ficha in estadoFinal.Value.EnumerateArray())
                if (ficha.GetProperty("raiz").GetString() is "P" or "Q" && ficha.GetProperty("viva").GetBoolean()) { nadaVivo = false; problemas.Add($"el laboratorio dice que la instancia {ficha.GetProperty("raiz").GetString()} sigue viva"); }
        var huellaFinal = LabJson("huella");
        bool huellaIntacta = huellaFinal is not null && huellaFinal.Value.GetProperty("huella").GetString() == HuellaReal && huellaFinal.Value.GetProperty("ficheros").GetInt32() == 51;
        Decir($"  huella de las partidas REALES despues: {huellaFinal?.GetProperty("huella").GetString()} ({huellaFinal?.GetProperty("ficheros").GetInt32()} ficheros)");
        if (!huellaIntacta) problemas.Add("LA HUELLA DE TUS PARTIDAS REALES NO ES LA ESPERADA: " + huellaFinal?.GetProperty("huella").GetString());

        var res = new List<string> { "", "===== RESUMEN =====" };
        res.Add($"Cómo acabó: {(mesa.Terminado ? (mesa.Final.Length > 0 ? mesa.Final : "el combate terminó") : _motivoDeCierre.Length > 0 ? "se cortó por: " + _motivoDeCierre : "no llegó a empezar el juego")}.");
        if (tiempos.Count > 0) res.Add($"Tiempos: preparación {Duracion(tiempos.FirstOrDefault(t => t.Paso.StartsWith("TOTAL", StringComparison.Ordinal)).Segundos)}; jugando {Duracion(juegoS)}.");
        res.Add($"Acciones jugadas: {mesa.Acciones} (decididas en la ventana de Ana: {mesa.AccionesDeAna}; en la de Beto: {mesa.AccionesDeBeto}). En {mesa.Coincidencias} de ellas los dos juegos coincidieron después.");
        res.Add($"Interpretadas a la primera (un solo clic de confirmar, sin tropiezos): {mesa.ALaPrimera} de {mesa.Acciones}.");
        res.Add($"Clics o teclas ignorados: {mesa.Ignorados.Values.Sum()}" + (mesa.Ignorados.Count == 0 ? "." : ":"));
        foreach (var (porque, n) in mesa.Ignorados) res.Add($"   - {porque}: {n}");
        res.Add($"Clics de confirmar que no pude interpretar: {mesa.NoInterpretados.Values.Sum()}" + (mesa.NoInterpretados.Count == 0 ? "." : ":"));
        foreach (var (porque, n) in mesa.NoInterpretados) res.Add($"   - {porque}: {n}");
        if (mesa.Rechazadas > 0) res.Add($"Órdenes que el cooperativo rechazó: {mesa.Rechazadas}.");
        if (mesa.NoAplicadas > 0) res.Add($"Acciones que NO entraron en alguno de los dos juegos: {mesa.NoAplicadas}.");
        var rc = _registrosComparados;
        if (rc is null) res.Add("Registros de los dos juegos: no se pudieron comparar.");
        else if (rc.TiradasComparadas == 0 && rc.SucesosComparados == 0) res.Add("Registros de los dos juegos: no hay nada que comparar (ninguna acción aplicada desde la última carga).");
        else
            res.Add($"Registros de los dos juegos (desde la última carga): tiradas de dados iguales {rc.TiradasIguales} de {rc.TiradasComparadas} (Ana {rc.TiradasP}, Beto {rc.TiradasQ}); sucesos iguales {rc.SucesosIguales} de {rc.SucesosComparados} (Ana {rc.SucesosP}, Beto {rc.SucesosQ})"
                    + (rc.TiradasIguales == rc.TiradasComparadas && rc.SucesosIguales == rc.SucesosComparados && rc.TiradasP == rc.TiradasQ && rc.SucesosP == rc.SucesosQ ? ": COINCIDEN." : ": NO coinciden del todo" + (mesa.Terminado ? "." : " (normal si se cortó a mitad de una acción).")));
        if (rc is not null && mesa.Terminado) res.Add($"Final del combate según los registros: {(rc.VictoriaP && rc.VictoriaQ ? "VICTORIA en los dos juegos" : rc.VictoriaP || rc.VictoriaQ ? "victoria SOLO en uno de los dos (mal)" : "sin victoria en ninguno (¿derrota?)")}.");
        res.Add($"Diferencias detectadas entre los juegos: {mesa.Desincronizaciones}; reparadas: {mesa.Reparaciones.Count}" + (mesa.Reparaciones.Count > 0 ? $" (tardaron {string.Join(", ", mesa.Reparaciones.Select(s => s.ToString("0", CultureInfo.InvariantCulture) + " s"))})." : "."));
        if (vigia is not null) res.Add($"Ventanas: {vigia.FocosQuitados} vez/veces un juego recién abierto se puso delante; devuelto el foco a lo que tenías delante: {vigia.FocosDevueltos}; ventanas recolocadas: {vigia.Recolocadas}.");
        res.Add($"Cierre: {(nadaVivo ? "no queda nada abierto" : "QUEDA ALGO ABIERTO (mira abajo)")}; tus partidas reales: {(huellaIntacta ? "intactas (huella igual, 51 ficheros)" : "REVISAR (la huella no coincide)")}.");
        foreach (string p in problemas) res.Add("   ! " + p);
        res.Add("Todo lo de esta sesión está en: " + pasada);
        foreach (string l in res) Arbitro(l);
        File.WriteAllLines(Path.Combine(pasada, "RESUMEN.txt"), res.Skip(1), Utf8);
        Decir("TIEMPOS " + string.Join("; ", tiempos.Select(t => $"{t.Paso}: {t.Segundos.ToString("0.0", CultureInfo.InvariantCulture)} s")));
        if (mesa.LatenciasMs.Count > 0) Decir("LATENCIAS del clic de confirmar a la orden del Guardian (ms): " + string.Join(", ", mesa.LatenciasMs.Select(x => x.ToString("0", CultureInfo.InvariantCulture))));
        EscribirIndice(pasada);
        _eventos?.Dispose();
        _foco?.Dispose();
        _arbitro?.Dispose();
        if (!empezo) return 3;
        return nadaVivo && huellaIntacta && problemas.Count == 0 ? 0 : 1;
    }

    private static void EscribirIndice(string pasada)
    {
        File.WriteAllLines(Path.Combine(pasada, "INDICE.txt"),
        [
            "SESION DEL MODO MANUAL (herramientas\\probar\\probar_combate.ps1). Que hay aqui, para quien lo analice:",
            "RESUMEN.txt                 el resumen que vio el dueno al acabar.",
            "arbitro.txt                 todo lo que el arbitro dijo por la consola, con hora.",
            "salida-conductor.txt        lo tecnico del guion, con hora (pasos, ventanas, tiempos, latencias).",
            "eventos-del-jugador.jsonl   LISTA CRUDA: un objeto por evento de raton o teclado del JUGADOR que vio la porteria del agente",
            "                            (pasara o se anulase), con la ventana, el turno vigente, el modo de la porteria al recogerlo,",
            "                            como se clasifico (clase) y que se interpreto de el (detalle). Los movimientos del raton no salen.",
            "                            OJO: el «modo» es el de la porteria al RECOGER el evento (cada 100 ms), no al ocurrir: un clic de",
            "                            confirmar aparece con modo «retenida» porque el agente pasa a retenida al retenerlo.",
            "salida-Ana.txt, salida-Beto.txt   la consola de cada demonio (lineas EVT): TURNO, INTENTO, COMMIT, ACCION_APLICADA,",
            "                            BARRERAS_IGUALES, DESINCRONIZACION, y (con --juego-entrada) ENTRADA_JUGADOR y CONFIRMACION.",
            "ana\\, beto\\                 carpeta de datos de cada demonio: demonio.log y puntos\\punto-NNNN.txt (traza de cada punto).",
            "app-P.log, app-Q.log        registro de cada juego (el ultimo proceso); app-*-anterior-*.log, los de procesos anteriores",
            "                            (pueden incluir alguno de pasadas de la ultima hora).",
            "agente-P.log, agente-Q.log  lo que el agente de cada juego apunto durante esta sesion (foco ganado o retenido, etc.).",
            "foco.txt                    cada cambio de ventana en primer plano (proceso y pid, sin titulos) y si se devolvio el foco.",
            "ventana-*.png, ventanas-*.txt   foto (PrintWindow) y medidas de cada ventana al empezar y al cerrar.",
        ], Utf8);
    }

    /// <summary>Una foto de cada ventana (PrintWindow: vale tapada y no la activa) y sus medidas.</summary>
    private static void FotoYMedida(VigiaDeVentanas vigia, Demonio ana, Demonio beto, string pasada, string cuando, List<string>? problemas)
    {
        var lineas = new List<string>();
        Medida? ma = null, mb = null;
        foreach (var d in new[] { ana, beto })
        {
            try
            {
                var m = Medir(VentanaDe(d.PidJuego));
                if (d == ana) ma = m; else mb = m;
                lineas.Add($"{d.Nombre} (pid {d.PidJuego}): {m?.ToString() ?? "sin ventana"}");
                if (m is null || m.Minimizada) continue;
                var (ruta, hecho) = Captura.GuardarVentana(m.Hwnd, Path.Combine(pasada, $"ventana-{d.Nombre}-{cuando}.png"));
                lineas.Add($"   foto: {Path.GetFileName(ruta)} (PrintWindow {(hecho ? "bien" : "dijo que no pudo")})");
            }
            catch (Exception e) when (e is FalloNativo or IOException or ArgumentException)
            {
                lineas.Add($"{d.Nombre}: no se pudo medir o fotografiar ({e.Message})");
            }
        }

        if (ma is { Minimizada: false } && mb is { Minimizada: false })
        {
            bool solapan = ma.X < mb.X + mb.Ancho && mb.X < ma.X + ma.Ancho && ma.Y < mb.Y + mb.Alto && mb.Y < ma.Y + ma.Alto;
            lineas.Add($"lado a lado: Ana a la izquierda de Beto = {ma.X + ma.Ancho <= mb.X}; se solapan las areas de juego = {solapan}");
            if (solapan && problemas is not null) Arbitro("  Aviso: las dos ventanas se pisan en parte. Sigo.");
        }

        foreach (string l in lineas) Decir("  VENTANAS " + cuando + ": " + l);
        File.WriteAllLines(Path.Combine(pasada, $"ventanas-{cuando}.txt"), lineas, Utf8);
    }

    // =================================================================================================================
    // EL ARBITRO: lee lo que dicen los dos demonios y lo cuenta en castellano llano
    // =================================================================================================================
    private sealed class Visto
    {
        public int N;
        public DateTime Hora;
        public required Demonio De;
        public string Crudo = "", Modo = "", Clase = "", Detalle = "";
        public int Turno, HeroeDeTurno, X = -1, Y = -1;
        public string DuenoDeTurno = "";
        public bool TurnoAbierto;
        public DateTime Limite;
    }

    private sealed class Confirmada
    {
        public required Demonio De;
        public int X, Y;
        public DateTime Hora;
        public bool Interpretada, Usada;
        public string Texto = "";
    }

    private static readonly Regex ReTurno = new(@"^EVT TURNO turno=(\d+) actor=H(\d+) dueno=(J\d) seq=(\d+)", RegexOptions.Compiled);
    private static readonly Regex ReCommit = new(@"^EVT COMMIT seq=(\d+) turno=(\d+) origen=(J\d) accion=""([^""]*)""", RegexOptions.Compiled);
    private static readonly Regex ReIguales = new(@"^EVT BARRERAS_IGUALES ronda=(\d+) punto=(\d+) seq=(\d+) ", RegexOptions.Compiled);
    private static readonly Regex ReDesinc = new(@"^EVT DESINCRONIZACION seq=(\d+) ronda=(\d+) punto=(\d+) jugador=(\S+) clase=(\S+) causa=(\S+)", RegexOptions.Compiled);
    private static readonly Regex ReReparacion = new(@"^EVT REPARACION numero=(\d+) decision=(\S+) ", RegexOptions.Compiled);
    private static readonly Regex ReNoAplicada = new(@"^EVT ACCION_NO_APLICADA seq=(\d+) detalle=""(.*)""", RegexOptions.Compiled);
    private static readonly Regex ReRechazo = new(@"^EVT INTENTO_RECHAZADO turno=(\d+) motivo=(\S+) detalle=""(.*)""", RegexOptions.Compiled);
    private static readonly Regex ReNoInterpretada = new(@"^EVT CAPTURA_NO_INTERPRETADA detalle=""(.*)""", RegexOptions.Compiled);
    private static readonly Regex ReConfirmacion = new(@"^EVT CONFIRMACION zona=(\S+) x=(-?\d+) y=(-?\d+) heroe=(\d+) estado=\S+ habilidad=(\S+) ranura=(\d+) interpretada=(si|no) (?:accion|porque)=""(.*)""", RegexOptions.Compiled);
    private static readonly Regex ReEntrada = new(@"^EVT ENTRADA_JUGADOR modo=(\S+) heroe=(\d+) n=(\d+) eventos=(.*)$", RegexOptions.Compiled);
    private static readonly Regex ReDetenida = new(@"^EVT EXPEDICION_DETENIDA detalle=""(.*)""", RegexOptions.Compiled);

    private static void Jugar(Demonio ana, Demonio beto, Mesa mesa, int desdeAna, int desdeBeto, GeometriaDeCombate geo)
    {
        int ia = desdeAna, ib = desdeBeto, numerados = 0;
        var pendientes = new List<Visto>();
        var confirmadas = new List<Confirmada>();
        var ultimoAviso = new Dictionary<string, DateTime>();
        Demonio DemonioDe(string jugador) => jugador == "J1" ? ana : beto;

        void Avisar(string clave, string texto)
        {
            // Una persona que aporrea no necesita veinte lineas iguales: la misma clase de aviso, como mucho cada 1,5 s.
            if (ultimoAviso.TryGetValue(clave, out var cuando) && (DateTime.Now - cuando).TotalSeconds < 1.5) return;
            ultimoAviso[clave] = DateTime.Now;
            Arbitro(texto);
        }

        void Escribir(Visto v)
        {
            lock (Candado)
            {
                _eventos?.WriteLine(JsonSerializer.Serialize(new Dictionary<string, object?>
                {
                    ["n"] = v.N, ["hora"] = v.Hora.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture), ["ventana"] = v.De.Instancia == "P" ? "IZQUIERDA" : "DERECHA", ["jugador"] = v.De.Nombre,
                    ["evento"] = v.Crudo, ["porteria_al_recogerlo"] = v.Modo, ["turno"] = v.Turno, ["heroe_de_turno"] = v.HeroeDeTurno, ["turno_de"] = v.DuenoDeTurno, ["turno_abierto"] = v.TurnoAbierto,
                    ["zona"] = v.X >= 0 ? geo.ZonaDe(v.X, v.Y) : null, ["clase"] = v.Clase, ["detalle"] = v.Detalle,
                }, JsonLlano));
                _eventos?.Flush();
            }
        }

        void Ignorado(Visto v, string porque, string aviso)
        {
            v.Clase = "ignorado";
            v.Detalle = porque;
            mesa.Ignorados[porque] = mesa.Ignorados.GetValueOrDefault(porque) + 1;
            if (v.TurnoAbierto && v.De == DemonioDe(v.DuenoDeTurno)) mesa.TropiezosDelTurno++;
            Avisar(v.De.Nombre + porque, $"   · {aviso} (ventana {Lado(v.De)}).");
            Escribir(v);
        }

        // Lo que se anulo y NO era una confirmacion: por que se ignoro. (`boton`: el del raton; en una tecla, 1 si era
        // una de las de elegir habilidad, 1 a 4, y 0 si era otra.)
        void Clasificar(Visto v, string que, int boton)
        {
            bool suTurno = v.TurnoAbierto && v.De == DemonioDe(v.DuenoDeTurno);
            if (mesa.Reparando) Ignorado(v, "se estaban reparando los juegos", "Se están reparando los juegos: eso se ignoró");
            else if (!suTurno && v.TurnoAbierto) Ignorado(v, "fuera de turno", "Eso no era tu turno: se ignoró");
            else if (!suTurno) Ignorado(v, "no había turno abierto (se estaba resolviendo la acción anterior)", "Todavía se está resolviendo la acción anterior: eso se ignoró");
            else if (que == "boton" && boton == 3) Ignorado(v, "clic derecho (aún no funciona en cooperativo)", "El clic derecho aún no funciona en cooperativo: se ignoró");
            else if (que == "boton" && boton != 1) Ignorado(v, "otro botón del ratón", "Ese botón del ratón no hace nada aquí: se ignoró");
            else if (que == "boton") Ignorado(v, "clic donde no hay ni habilidad, ni personaje, ni la X de pasar", "Ese clic no cayó en una habilidad, en un personaje ni en la X de pasar: se ignoró");
            else if (que == "rueda") Ignorado(v, "rueda del ratón", "La rueda del ratón aún no funciona en cooperativo: se ignoró");
            else if (boton == 1) Ignorado(v, "tecla 1 a 4 cuando el juego ya no esperaba su orden", "Esa tecla llegó cuando el juego ya no esperaba tu orden: se ignoró");
            else Ignorado(v, "tecla que aún no funciona en cooperativo (solo valen 1 a 4)", $"{char.ToUpperInvariant(v.Detalle[0])}{v.Detalle[1..]} aún no funciona en cooperativo (solo valen 1 a 4): se ignoró");
        }

        void Linea(Demonio d, string l, DateTime hora)
        {
            Match m;
            if (d == ana)
            {
                if ((m = ReTurno.Match(l)).Success)
                {
                    mesa.Turno = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                    mesa.HeroeDeTurno = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                    mesa.DuenoDeTurno = m.Groups[3].Value;
                    mesa.TurnoAbierto = true;
                    mesa.OrdenEnMarcha = false;
                    mesa.ConfirmacionesDelTurno = mesa.TropiezosDelTurno = 0;
                    var actores = ana.Orden("actores", "^EVT ACTORES ?(.*)$", 10, callado: true);
                    if (actores is not null) mesa.Actores = LeerActores(actores.Value.M.Groups[1].Value);
                    Arbitro();
                    Arbitro($"--- Turno {mesa.Turno} --- Te toca en la ventana {Lado(mesa.DuenoDeTurno)}: {NombreDe(mesa.HeroeDeTurno, mesa)}.");
                    if (mesa.Habilidades.TryGetValue(mesa.HeroeDeTurno, out var hab))
                        Arbitro("      Sus teclas: " + string.Join(", ", hab.Select((h, i) => $"{i + 1} = {h}")) + ". Pasar = la X del estandarte.");
                    return;
                }

                if ((m = ReCommit.Match(l)).Success)
                {
                    mesa.SeqEnMarcha = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                    mesa.Acciones++;
                    if (m.Groups[3].Value == "J1") mesa.AccionesDeAna++; else mesa.AccionesDeBeto++;
                    if (mesa.ConfirmacionesDelTurno <= 1 && mesa.TropiezosDelTurno == 0) mesa.ALaPrimera++;
                    if (mesa.HoraDeLaConfirmacion != default && (hora - mesa.HoraDeLaConfirmacion).TotalSeconds is >= 0 and < 5) mesa.LatenciasMs.Add((hora - mesa.HoraDeLaConfirmacion).TotalMilliseconds);
                    mesa.TurnoAbierto = false;
                    mesa.OrdenEnMarcha = true;
                    mesa.HoraDelCommit = hora;
                    Arbitro($"   > {DescribirAccion(m.Groups[4].Value, mesa)}  [decidido en la ventana {Lado(m.Groups[3].Value)}]");
                    return;
                }

                if ((m = ReIguales.Match(l)).Success)
                {
                    if (m.Groups[2].Value == "0")
                    {
                        if (!mesa.Reparando) return;                // la alineacion de la apertura
                        double s = (hora - mesa.InicioDeReparacion).TotalSeconds;
                        mesa.Reparaciones.Add(s);
                        mesa.Reparando = false;
                        Arbitro($"   Reparado en {s:0} s: los dos juegos vuelven a coincidir. Seguimos.");
                    }
                    else if (mesa.OrdenEnMarcha && int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture) == mesa.SeqEnMarcha)
                    {
                        mesa.OrdenEnMarcha = false;
                        mesa.Coincidencias++;
                        Arbitro("   = Hecho en los dos juegos: los dos juegos coinciden.");
                    }

                    return;
                }

                if ((m = ReDesinc.Match(l)).Success)
                {
                    if (!mesa.PuntosCantados.Add(m.Groups[2].Value + "/" + m.Groups[3].Value)) return;   // una linea por diferencia: se cuenta el punto
                    mesa.Desincronizaciones++;
                    mesa.Reparando = true;
                    mesa.TurnoAbierto = mesa.OrdenEnMarcha = false;
                    mesa.InicioDeReparacion = hora;
                    Arbitro($"   ! Se detectó una diferencia entre los dos juegos (en el de {(m.Groups[4].Value == "J1" ? "Ana" : "Beto")}; dato técnico: {m.Groups[6].Value}).");
                    Arbitro("     Reparando (unos 25 s): las dos ventanas se cierran y se vuelven a abrir solas. No toques nada.");
                    return;
                }

                if ((m = ReReparacion.Match(l)).Success)
                {
                    if (m.Groups[2].Value != "Reparar") Arbitro($"   ! Van {m.Groups[1].Value} reparaciones en este combate: el cooperativo ya no repara más ({m.Groups[2].Value}).");
                    return;
                }

                if (l.StartsWith("EVT COMBATE_TERMINADO", StringComparison.Ordinal)) { mesa.Terminado = true; mesa.Final = "El combate ha terminado."; return; }
                if ((m = ReDetenida.Match(l)).Success) { mesa.Terminado = true; mesa.Final = "La partida cooperativa se ha detenido sola: " + m.Groups[1].Value; return; }
                if (l.StartsWith("EVT JUGADOR_PERDIDO", StringComparison.Ordinal)) { Arbitro("   ! El programa de Beto se ha desconectado del de Ana."); PedirCierre("Beto se desconectó"); return; }
            }

            if ((m = ReNoAplicada.Match(l)).Success)
            {
                mesa.NoAplicadas++;
                Arbitro($"   ! Esa acción NO entró en el juego de {d.Nombre}: {m.Groups[2].Value}");
            }
            else if ((m = ReRechazo.Match(l)).Success)
            {
                mesa.Rechazadas++;
                mesa.TropiezosDelTurno++;
                Arbitro($"   ! El cooperativo no aceptó esa orden ({m.Groups[2].Value}: {m.Groups[3].Value}). Decide otra vez.");
            }
            else if ((m = ReNoInterpretada.Match(l)).Success)
            {
                string porque = m.Groups[1].Value;
                string clave = Regex.Replace(porque, @"\d+", "N");
                clave = clave.Length > 90 ? clave[..90] : clave;
                mesa.NoInterpretados[clave] = mesa.NoInterpretados.GetValueOrDefault(clave) + 1;
                mesa.TropiezosDelTurno++;
                Arbitro($"   ? No pude interpretar ese clic (ventana {Lado(d)}): {porque} No se ha hecho nada: decide otra vez.");
            }
            else if ((m = ReConfirmacion.Match(l)).Success)
            {
                var c = new Confirmada
                {
                    De = d, X = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture), Y = int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture), Hora = hora,
                    Interpretada = m.Groups[7].Value == "si", Texto = (m.Groups[7].Value == "si" ? "interpretado como: " : "NO interpretado: ") + m.Groups[8].Value + $" (zona {m.Groups[1].Value}, habilidad elegida {m.Groups[5].Value})",
                };
                confirmadas.Add(c);
                if (d == DemonioDe(mesa.DuenoDeTurno)) { mesa.ConfirmacionesDelTurno++; mesa.HoraDeLaConfirmacion = hora; }
                var espera = pendientes.FirstOrDefault(v => v.De == d && v.X == c.X && v.Y == c.Y);
                if (espera is not null)
                {
                    c.Usada = true;
                    pendientes.Remove(espera);
                    espera.Clase = "confirmar";
                    espera.Detalle = c.Texto;
                    Escribir(espera);
                }
            }
            else if ((m = ReEntrada.Match(l)).Success)
            {
                foreach (string crudo in m.Groups[4].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                {
                    var v = new Visto
                    {
                        N = ++numerados, Hora = hora, De = d, Crudo = crudo, Modo = m.Groups[1].Value, Turno = mesa.Turno, HeroeDeTurno = mesa.HeroeDeTurno,
                        DuenoDeTurno = mesa.DuenoDeTurno, TurnoAbierto = mesa.TurnoAbierto,
                    };
                    var p = crudo.Split(':');
                    bool paso = p[^1] == "paso";
                    if (p[0] == "boton_abajo" && p.Length == 4)
                    {
                        _ = int.TryParse(p[1], NumberStyles.None, CultureInfo.InvariantCulture, out int boton);
                        var xy = p[2].Split(',');
                        if (xy.Length == 2 && int.TryParse(xy[0], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int x) && int.TryParse(xy[1], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int y)) { v.X = x; v.Y = y; }
                        string zona = v.X >= 0 ? geo.ZonaDe(v.X, v.Y) : "";
                        if (paso)
                        {
                            v.Clase = "elegir";
                            v.Detalle = zona.StartsWith("hab", StringComparison.Ordinal) ? $"clic en el icono de la habilidad {zona[3]}" : "clic que pasó al juego";
                            if (zona.StartsWith("hab", StringComparison.Ordinal)) mesa.Elecciones++;
                            Escribir(v);
                            continue;
                        }

                        var ya = confirmadas.FirstOrDefault(c => !c.Usada && c.De == d && c.X == v.X && c.Y == v.Y && (hora - c.Hora).TotalSeconds < 3);
                        if (ya is not null)
                        {
                            ya.Usada = true;
                            v.Clase = "confirmar";
                            v.Detalle = ya.Texto;
                            Escribir(v);
                        }
                        else if (boton == 1 && zona.Length > 0 && !zona.StartsWith("hab", StringComparison.Ordinal) && v.TurnoAbierto && d == DemonioDe(v.DuenoDeTurno))
                        {
                            v.Limite = DateTime.Now.AddMilliseconds(900);   // puede ser una confirmacion cuya linea aun no ha llegado
                            pendientes.Add(v);
                        }
                        else Clasificar(v, "boton", boton);
                    }
                    else if (p[0] == "tecla_abajo" && p.Length == 3)
                    {
                        v.Detalle = NombreDeTecla(p[1]);
                        if (paso) { v.Clase = "elegir"; mesa.Elecciones++; Escribir(v); }
                        else Clasificar(v, "tecla", p[1] is "31" or "32" or "33" or "34" ? 1 : 0);
                    }
                    else if (p[0] == "rueda" && !paso) Clasificar(v, "rueda", 0);
                    else
                    {
                        // soltar el boton o la tecla, el texto que acompana a una tecla, lo que Windows manda al cambiar de ventana...
                        v.Clase = "acompañante";
                        v.Detalle = p[0] switch { "boton_arriba" => "soltar el botón", "tecla_arriba" => "soltar la tecla", "texto" => "texto que acompaña a una tecla", _ => "otro evento de entrada (p. ej. al cambiar de ventana)" };
                        Escribir(v);
                    }
                }
            }
            else if (l.StartsWith("EVT JUEGO conectado=no", StringComparison.Ordinal))
            {
                Arbitro($"   ! La ventana {Lado(d)} se ha cerrado (¿la cerraste a mano?). Cierro lo demás con orden.");
                Arbitro("     " + AvisoDeAntivirus);
                PedirCierre($"se cerró la ventana de {d.Nombre}");
            }
            else if (l.StartsWith("EVT VIDA_MAXIMA", StringComparison.Ordinal))
            {
                Arbitro("   ! Se acabó el tiempo máximo de una sesión (hora y media).");
                PedirCierre("tiempo máximo de la sesión");
            }
            else if (l.StartsWith("EVT FIN ", StringComparison.Ordinal)) PedirCierre($"el programa de {d.Nombre} terminó");
        }

        while (!mesa.Terminado && !CierrePedido.IsSet)
        {
            var nuevas = new List<(Demonio D, string L, DateTime H)>();
            for (int n = ana.Cuantas; ia < n; ia++) { var (l, h) = ana.En(ia); nuevas.Add((ana, l, h)); }
            for (int n = beto.Cuantas; ib < n; ib++) { var (l, h) = beto.En(ib); nuevas.Add((beto, l, h)); }
            foreach (var (d, l, h) in nuevas.OrderBy(x => x.H))
            {
                Linea(d, l, h);
                if (mesa.Terminado) break;
            }

            foreach (var v in pendientes.Where(v => DateTime.Now > v.Limite).ToList())
            {
                pendientes.Remove(v);
                v.Clase = "retenido";
                v.Detalle = "clic en zona de confirmar que el agente retuvo sin apuntarlo como confirmación (¿ya no era su turno en ese instante?)";
                mesa.Ignorados["clic retenido sin llegar a ser una orden"] = mesa.Ignorados.GetValueOrDefault("clic retenido sin llegar a ser una orden") + 1;
                Avisar(v.De.Nombre + "retenido", $"   · Ese clic llegó cuando el juego ya no esperaba tu orden: se ignoró (ventana {Lado(v.De)}).");
                Escribir(v);
            }

            if (ana.Proceso.HasExited || beto.Proceso.HasExited) PedirCierre("uno de los programas del cooperativo terminó solo");
            Thread.Sleep(30);
        }

        foreach (var v in pendientes) { v.Clase = "sin clasificar"; v.Detalle = "la sesión acabó antes de saber qué fue"; Escribir(v); }
    }

    // =================================================================================================================
    // INTERRUPTOR DE PRUEBA: hace de «persona» por el camino del jugador en tres turnos y simula el Intro
    // =================================================================================================================
    /// <summary>
    /// SOLO para probar el modo manual sin persona. Todo va por <see cref="CanalPorHiloRemoto"/> (eventos de SDL metidos
    /// desde fuera: para el juego y para el agente, ajenos, como un raton), NO por el raton de verdad. Turno 1: el que
    /// NO tiene el turno pulsa una tecla y un monstruo; el dueno hace clic derecho, elige una habilidad con la tecla,
    /// CAMBIA a otra con el ICONO, pulsa un puesto de monstruo VACIO (no se puede interpretar) y por fin el objetivo.
    /// Turnos 2 y 3: juega la politica de la aceptacion (pasar con la X; habilidad sobre uno mismo). Despues, «Intro».
    /// </summary>
    private static void PersonaDePrueba(Demonio ana, Demonio beto, int desdeAna, GeometriaDeCombate geo, VigiaDeVentanas vigia, string pasada, List<string> problemas)
    {
        try
        {
            int desde = desdeAna;
            var actuaciones = new Dictionary<int, int>();
            for (int k = 1; k <= 3 && !CierrePedido.IsSet; k++)
            {
                var turno = ana.Esperar(@"^EVT (TURNO turno=(\d+) actor=H(\d+) dueno=(J\d) seq=(\d+)|COMBATE_TERMINADO|EXPEDICION_DETENIDA )", desde, 240, callado: true);
                if (turno is null || !turno.Value.M.Groups[2].Success) { Decir("PRUEBA: no llego el turno " + k); break; }
                desde = turno.Value.I + 1;
                int numTurno = int.Parse(turno.Value.M.Groups[2].Value, CultureInfo.InvariantCulture), heroe = int.Parse(turno.Value.M.Groups[3].Value, CultureInfo.InvariantCulture);
                var (suyo, otro) = turno.Value.M.Groups[4].Value == "J1" ? (ana, beto) : (beto, ana);
                Thread.Sleep(1500);                                  // una persona tarda en mirar; y la porteria de cada juego queda puesta
                var jugador = suyo.DarJugador();
                var actores = LeerActores(suyo.Orden("actores", "^EVT ACTORES ?(.*)$", 30, callado: true)?.M.Groups[1].Value ?? "");
                var yo = actores.FirstOrDefault(a => a.EsHeroe && a.Guid == heroe);
                if (yo is null) { Decir($"PRUEBA: el heroe {heroe} no esta en la formacion"); break; }
                var jugada = Opciones(yo, actores, actuaciones.GetValueOrDefault(heroe)).First();
                Decir($"PRUEBA turno {numTurno} (H{heroe}, {yo.Clase}, rango {yo.Rango}) en el juego de {suyo.Nombre}: {jugada.Que} en {jugada.Zona} [{jugada.Porque}]");
                bool Elegida()
                {
                    var m = suyo.Pares("combate", "COMBATE");
                    return m.GetValueOrDefault("estado") == "30" && m.GetValueOrDefault("habilidad") == jugada.Que;
                }

                if (k == 1)
                {
                    Decir("PRUEBA  (a) el que NO tiene el turno pulsa la tecla 2 y un monstruo en SU ventana");
                    var intruso = otro.DarJugador();
                    intruso.Tecla("2");
                    var pm = geo.PuntoDeActor(false, [1]);
                    intruso.Clic(pm.X, pm.Y);
                    Thread.Sleep(1800);
                    Decir("PRUEBA  (b) el dueno hace clic DERECHO sobre un heroe");
                    var ph = geo.PuntoDeActor(true, [1]);
                    jugador.Clic(ph.X, ph.Y, EntradaSdl.BotonDerecho);
                    Thread.Sleep(1800);
                    if (!jugada.EsPasar)
                    {
                        Decir("PRUEBA  (c) elige OTRA habilidad con la tecla, cambia a la buena con el ICONO y pulsa un puesto de monstruo VACIO");
                        jugador.Tecla(jugada.Ranura == 3 ? "4" : "3");
                        Thread.Sleep(700);
                        var pi = geo.PuntoDeHabilidad(jugada.Ranura);
                        jugador.Clic(pi.X, pi.Y);
                        Thread.Sleep(700);
                        Decir($"PRUEBA      tras el icono, ¿quedo elegida {jugada.Que}? {Elegida()}");
                        var pv = geo.PuntoDeActor(false, [4]);
                        jugador.Clic(pv.X, pv.Y);
                        Thread.Sleep(2200);                          // el arbitro dice que no lo interpreta; la captura se vuelve a poner
                    }
                }

                if (jugada.EsPasar) jugador.Clic(geo.PuntoDePasar.X, geo.PuntoDePasar.Y);
                else
                {
                    bool elegida = Elegida();
                    foreach (string via in new[] { "tecla", "tecla", "icono" })
                    {
                        if (elegida) break;
                        if (via == "tecla") jugador.Tecla(jugada.Ranura.ToString(CultureInfo.InvariantCulture));
                        else { var pi = geo.PuntoDeHabilidad(jugada.Ranura); jugador.Clic(pi.X, pi.Y); }
                        var hasta = DateTime.Now.AddMilliseconds(600);
                        do { Thread.Sleep(80); elegida = Elegida(); } while (!elegida && DateTime.Now < hasta);
                    }

                    if (!elegida) { Decir($"PRUEBA: «{jugada.Que}» no se dejo elegir"); problemas.Add($"prueba: en el turno {numTurno} la habilidad {jugada.Que} no se dejó elegir"); break; }
                    var p = geo.PuntoDeActor(jugada.Zona[0] == 'h', [jugada.Zona[1] - '0']);
                    jugador.Clic(p.X, p.Y);
                }

                actuaciones[heroe] = actuaciones.GetValueOrDefault(heroe) + 1;
                var fin = ana.Esperar(@"^EVT (BARRERAS_IGUALES ronda=\d+ punto=[1-9]\d* seq=\d+ |DESINCRONIZACION |COMBATE_TERMINADO|EXPEDICION_DETENIDA )", desde, 120, callado: true);
                Decir($"PRUEBA turno {numTurno}: tras la jugada, {(fin is null ? "NO llego el veredicto" : fin.Value.M.Value)}");
                if (fin is null) { problemas.Add($"prueba: en el turno {numTurno} no llegó el veredicto de la acción"); break; }
            }

            Thread.Sleep(3000);                                      // que el arbitro cuente el turno siguiente antes del «Intro»
            if (!CierrePedido.IsSet) PedirCierre("Intro (simulado por el interruptor de prueba)");
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Decir("PRUEBA: excepcion " + ex);
            lock (problemas) problemas.Add("la «persona» de prueba falló: " + ex.Message);
            PedirCierre("la «persona» de prueba falló");
        }
    }
}
