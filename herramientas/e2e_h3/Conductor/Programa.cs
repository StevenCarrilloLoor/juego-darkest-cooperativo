using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using DDCoop.Juego;

namespace DDCoop.E2eH3;

/// <summary>
/// CONDUCTOR DE e2e_h3 (paquete E3b, hito H3'): UNA PASADA del combate cooperativo en DOS JUEGOS REALES.
///   Ana  (anfitrion, J1) = demonio + juego P del laboratorio, instantanea ruinas-entrada;
///   Beto (unirse,   J2) = demonio + juego Q, con OTRA partida en su ranura (pueblo-semana1).
/// Ana entra, va a la sala de encima (empieza el combate) y Beto llega alli POR TRASPLANTE. Reparto J1 = H1 y H2,
/// J2 = H7 y H8. Se abre la expedicion y se juega el combate ENTERO: cada «jugador» es este guion actuando SOLO por
/// el camino del jugador (<see cref="CanalPorHiloRemoto"/>: eventos de SDL metidos desde fuera, que para el juego y
/// para el agente son un raton y un teclado de verdad) y SOLO en su juego; el que NO tiene el turno tambien lo
/// intenta, para ver que la porteria se lo traga. A mitad se PROVOCA una desincronizacion en el juego de Beto.
/// Todo lo que se comprueba sale de lo que imprime CADA proceso y de los registros de CADA juego (no se cree al
/// Guardian). No mata nada: los demonios terminan con `salir` y cierran su juego con WM_CLOSE.
/// Uso: e2e_h3_conductor --proyecto &lt;Cooperativo DD1&gt; --laboratorio &lt;Darkest Laboratorio&gt; --pasada &lt;carpeta de salida&gt;
///      [--fallo derivar|tragar|ninguno] [--en-accion N] [--espera-memoria MIN] [--plazo-barrera S]
/// Sale con 0 si todo coincide; 1 si algo falla; 3 si no se pudo ni empezar (memoria, instantaneas).
/// </summary>
internal static partial class Programa
{
    private const string HuellaReal = "e3886ab2bee39fbb420589b184a5e89fe8c19f5901717e7115b2a12618a50b70";
    private static readonly List<string> Fallos = new();
    private static readonly object Candado = new();
    private static StreamWriter? _copia;

    // [MODO MANUAL, Manual.cs] Lo tecnico va SOLO al fichero (con hora): la consola es del arbitro, en castellano llano.
    private static bool _soloFichero;

    /// <summary>[Modo manual] Se pone cuando hay que cerrar (Intro, Ctrl+C, una ventana cerrada a mano): las esperas
    /// largas lo miran y se cortan. En la prueba de aceptacion no lo pone nadie.</summary>
    private static readonly ManualResetEventSlim CierrePedido = new(false);

    /// <summary>[Modo manual] Lo que se le dice a la persona mientras la guarda de memoria hace esperar.</summary>
    private static Action<string>? _alEsperarMemoria;

    private static void Decir(string texto)
    {
        lock (Candado)
        {
            if (!_soloFichero) Console.WriteLine(texto);
            _copia?.WriteLine(_soloFichero ? $"{DateTime.Now:HH:mm:ss.fff} {texto}" : texto);
            _copia?.Flush();
        }
    }

    private static void Bien(string texto) => Decir("  [ok] " + texto);

    private static void Fallo(string texto)
    {
        lock (Candado) Fallos.Add(texto);
        Decir("  [FALLO] " + texto);
    }

    private static bool Comprobar(bool condicion, string texto)
    {
        if (condicion) Bien(texto);
        else Fallo(texto);
        return condicion;
    }

    private sealed class Abortar(string motivo) : Exception(motivo);

    // =================================================================================================================
    // Un demonio como proceso: sus lineas, con hora
    // =================================================================================================================
    private sealed class Demonio
    {
        private readonly List<(string Linea, DateTime Hora)> _lineas = new();
        public string Nombre { get; }
        public string Instancia { get; }
        public Process Proceso { get; }
        public uint PidJuego { get; private set; }
        public List<uint> PidsAnteriores { get; } = new();
        public Jugador? Jugador { get; private set; }

        /// <summary>Donde lanza este demonio la ventana de su juego (para la ficha de `lab.py`): «x,y».</summary>
        public string Ventana { get; init; } = "6000,200";

        private readonly string _lab;

        public Demonio(string nombre, string instancia, string exe, IEnumerable<string> argumentos, string lab)
        {
            Nombre = nombre;
            Instancia = instancia;
            _lab = lab;
            var info = new ProcessStartInfo(exe)
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = new UTF8Encoding(false), StandardErrorEncoding = new UTF8Encoding(false), StandardInputEncoding = new UTF8Encoding(false),
            };
            foreach (string a in argumentos) info.ArgumentList.Add(a);
            Proceso = Process.Start(info) ?? throw new Abortar("no pude arrancar el demonio de " + nombre);
            new Thread(() => Leer(Proceso.StandardOutput, false)) { IsBackground = true }.Start();
            new Thread(() => Leer(Proceso.StandardError, true)) { IsBackground = true }.Start();
            Decir($"  {nombre}: pid {Proceso.Id}  {string.Join(' ', argumentos)}");
        }

        private void Leer(StreamReader lector, bool errores)
        {
            string? linea;
            while ((linea = lector.ReadLine()) != null)
            {
                if (errores) linea = "ERR " + linea;
                lock (_lineas) _lineas.Add((linea, DateTime.Now));
                var m = Regex.Match(linea, @"^EVT JUEGO_(?:RE)?LANZADO pid=(\d+)");
                if (m.Success) NuevoJuego(uint.Parse(m.Groups[1].Value));
            }
        }

        /// <summary>El demonio ha lanzado (o relanzado) su juego: ficha para `lab.py` y un jugador nuevo para ese proceso.</summary>
        private void NuevoJuego(uint pid)
        {
            if (PidJuego != 0) PidsAnteriores.Add(PidJuego);
            PidJuego = pid;
            var ficha = new Dictionary<string, object>
            {
                ["pid"] = pid, ["exe"] = Path.Combine(_lab, "raices", Instancia, "_windowsnosteam", "win64", "Darkest.exe"),
                ["args"] = new[] { "-randomseed", "12345", "-skipfeflowintro", "-enet_mp", "-window_pos", Ventana.Split(',')[0], Ventana.Split(',')[1] },
                ["lanzada_utc"] = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss"), ["usuario"] = Path.Combine(_lab, "usuarios", Instancia),
                ["huella_real_al_lanzar"] = HuellaReal, ["lanzada_por"] = "e2e_h3 (DDCoop.Demonio)",
            };
            try { File.WriteAllText(Path.Combine(_lab, "raices", Instancia, "instancia.json"), JsonSerializer.Serialize(ficha), new UTF8Encoding(false)); }
            catch (IOException) { /* la ficha es para lab.py: si no se puede escribir ahora, el juego sigue */ }
            var anterior = Jugador;
            Jugador = null;                                          // el canal al proceso viejo ya no vale
            anterior?.Dispose();
        }

        /// <summary>El «jugador» de este juego: se conecta (por hilo remoto) al proceso del juego que haya ahora.</summary>
        public Jugador DarJugador()
        {
            if (Jugador is { } j && j.Pid == PidJuego) return j;
            Jugador?.Dispose();
            return Jugador = new Jugador(PidJuego);
        }

        public int Cuantas { get { lock (_lineas) return _lineas.Count; } }

        public List<string> Lineas { get { lock (_lineas) return _lineas.Select(l => l.Linea).ToList(); } }

        public (string Linea, DateTime Hora) En(int i) { lock (_lineas) return _lineas[i]; }

        /// <summary>Espera una linea (de la `desde` en adelante) que case. Devuelve (coincidencia, indice, hora) o null.</summary>
        public (Match M, int I, DateTime Hora)? Esperar(string patron, int desde = 0, int plazoS = 180, string fatal = "", bool callado = false)
        {
            var re = new Regex(patron);
            Regex? reFatal = fatal.Length > 0 ? new Regex(fatal) : null;
            var reloj = Stopwatch.StartNew();
            int i = desde;
            while (true)
            {
                int n = Cuantas;
                for (; i < n; i++)
                {
                    var (linea, hora) = En(i);
                    var m = re.Match(linea);
                    if (m.Success) return (m, i, hora);
                    if (reFatal is not null && reFatal.IsMatch(linea))
                    {
                        if (!callado) Fallo($"{Nombre}: en vez de /{patron}/ salio: {linea}");
                        return null;
                    }
                }

                if (reloj.Elapsed.TotalSeconds > plazoS || (Proceso.HasExited && i >= Cuantas) || CierrePedido.IsSet)
                {
                    if (!callado) Fallo($"{Nombre}: no salio /{patron}/ en {plazoS} s");
                    return null;
                }

                Thread.Sleep(20);
            }
        }

        public void Escribir(string orden)
        {
            Proceso.StandardInput.WriteLine(orden);
            Proceso.StandardInput.Flush();
        }

        /// <summary>Escribe una orden y espera SU respuesta (una linea nueva).</summary>
        public (Match M, int I, DateTime Hora)? Orden(string orden, string patron, int plazoS = 60, bool callado = false)
        {
            int desde = Cuantas;
            Escribir(orden);
            return Esperar(patron, desde, plazoS, "^EVT (JUEGO_ORDEN_FALLIDA|ORDEN_FALLIDA|ORDEN_DESCONOCIDA) ", callado);
        }

        public Dictionary<string, string> Pares(string orden, string codigo)
        {
            var r = Orden(orden, "^EVT " + codigo + " ?(.*)$", 30, callado: true);
            var t = new Dictionary<string, string>(StringComparer.Ordinal);
            if (r is null) return t;
            foreach (string par in r.Value.M.Groups[1].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                int corte = par.IndexOf('=');
                if (corte > 0) t[par[..corte]] = par[(corte + 1)..];
            }

            return t;
        }

        public void Despedir()
        {
            if (!Proceso.HasExited)
            {
                try
                {
                    Proceso.StandardInput.WriteLine("salir");
                    Proceso.StandardInput.Close();
                }
                catch (Exception e) when (e is IOException or InvalidOperationException or ObjectDisposedException) { /* ya se fue */ }
            }

            Proceso.WaitForExit(180000);
            Jugador?.Dispose();
            Jugador = null;
        }
    }

    // =================================================================================================================
    // El «jugador»: SOLO eventos de fuera (hilo remoto a SDL_PushEvent), como un raton y un teclado de verdad
    // =================================================================================================================
    private sealed class Jugador : IDisposable
    {
        private readonly CanalPorHiloRemoto _canal;
        private readonly EmisorSdl _emisor;
        public uint Pid { get; }
        public int Eventos { get; private set; }

        public Jugador(uint pid)
        {
            Pid = pid;
            _canal = new CanalPorHiloRemoto(pid);
            _emisor = new EmisorSdl(_canal);
        }

        public void Tecla(string nombre)
        {
            _emisor.Pulsar(nombre);                                  // abajo, 60 ms, arriba
            Eventos += 2;
            Thread.Sleep(120);
        }

        public void Clic(int x, int y, int boton = EntradaSdl.BotonIzquierdo)
        {
            _emisor.Clic(x, y, boton);                               // acercar, posar, abajo, 60 ms, arriba
            Eventos += 2;                                            // (los dos movimientos no cuentan: pasan siempre)
            Thread.Sleep(180);                                       // el raton no se va del sitio en el mismo fotograma
        }

        public void Mover(int x, int y) => _emisor.Mover(x, y);

        public void Dispose() => _canal.Dispose();
    }

    // =================================================================================================================
    // El laboratorio (solo se le pregunta y se le pide preparar P y Q)
    // =================================================================================================================
    private static string _lab = "";

    /// <summary>MODO DE UN SOLO JUEGO (`--solo si`): sin Beto. Sirve para probar captura, aplicacion, puntos y barrera
    /// en el juego real cuando la guarda de memoria no deja lanzar el segundo; NO acredita nada entre dos juegos.</summary>
    private static bool _solo;

    private static string Lab(params string[] argumentos)
    {
        var info = new ProcessStartInfo("python") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = _lab, StandardOutputEncoding = Encoding.UTF8 };
        info.Environment["PYTHONDONTWRITEBYTECODE"] = "1";
        info.ArgumentList.Add("-B");
        info.ArgumentList.Add(Path.Combine(_lab, "lab.py"));
        foreach (string a in argumentos) info.ArgumentList.Add(a);
        using var p = Process.Start(info)!;
        string salida = p.StandardOutput.ReadToEnd();
        p.StandardError.ReadToEnd();
        p.WaitForExit();
        return salida.Trim();
    }

    private static JsonElement? LabJson(params string[] argumentos)
    {
        for (int intento = 0; intento < 3; intento++)                // otro agente edita lab.py: si falla raro, se repite al rato
        {
            string texto = Lab(argumentos);
            try { return JsonDocument.Parse(texto).RootElement.Clone(); }
            catch (JsonException) { Decir($"    lab.py {string.Join(' ', argumentos)} no dio JSON («{(texto.Length > 120 ? texto[..120] : texto)}»): se repite en 20 s"); Thread.Sleep(20000); }
        }

        return null;
    }

    /// <summary>La guarda de memoria del laboratorio: si no deja, esperar 5 minutos y repetir; nunca saltarsela.
    /// `holgura`: se exige ademas sitio para OTRA instancia despues (no arrancar a Ana si luego Beto no cabria).</summary>
    private static bool EsperarMemoria(string paraQuien, int minutos, bool holgura)
    {
        var limite = DateTime.Now.AddMinutes(minutos);
        while (true)
        {
            var m = LabJson("memoria");
            if (m is null) { Fallo("lab.py memoria no contesta"); return false; }
            double libre = m.Value.GetProperty("disponible_mb").GetDouble(), compromiso = m.Value.GetProperty("compromiso_pct").GetDouble();
            var vivas = m.Value.GetProperty("instancias_vivas").EnumerateArray().Select(v => v.GetString() ?? "").ToArray();
            bool ok = vivas.Length >= 3 ? false : vivas.Length >= 2 ? libre >= 10000 && compromiso < 90 : m.Value.GetProperty("puedo_lanzar").GetBoolean();
            // Con holgura: tras esta habra una mas; si con esa serian tres, hace falta ya el margen de la tercera
            // (10 GB y compromiso por debajo del 90 %, contando ~2 puntos que sube el juego que se va a lanzar).
            if (ok && holgura && vivas.Length + 2 >= 3) ok = libre >= 12000 && compromiso < 88;
            if (ok) { Bien($"memoria para lanzar el juego de {paraQuien}: {libre:0} MB disponibles, compromiso {compromiso:0.0} %, vivas: [{string.Join(", ", vivas)}]"); return true; }
            if (DateTime.Now > limite) { Fallo($"sin memoria para lanzar el juego de {paraQuien} tras {minutos} min ({libre:0} MB, {compromiso:0.0} %, vivas: {string.Join(", ", vivas)})"); return false; }
            Decir($"    la guarda de memoria no deja lanzar el juego de {paraQuien} ({libre:0} MB, {compromiso:0.0} %, vivas: {string.Join(", ", vivas)}): espero 5 minutos y repito");
            _alEsperarMemoria?.Invoke($"{libre:0} MB libres, memoria comprometida al {compromiso:0} %" + (vivas.Length > 0 ? $", juegos de prueba ya abiertos: {string.Join(", ", vivas)}" : ""));
            if (CierrePedido.Wait(TimeSpan.FromMinutes(5))) { Fallo($"se pidio cerrar mientras se esperaba memoria para el juego de {paraQuien}"); return false; }
        }
    }

    // =================================================================================================================
    // La politica de los jugadores (fija para la campana del laboratorio: Reynauld, Dismas, Bossard y Norman)
    // =================================================================================================================
    private sealed record Actor(int Guid, string Clase, bool EsHeroe, int Rango)
    {
        public bool Cadaver => Clase.StartsWith("corpse", StringComparison.Ordinal);
    }

    /// <param name="Zona">`pasar`, o el puesto que se pulsa: `m1`..`m4` / `h1`..`h4`.</param>
    private sealed record Jugada(string Que, int Ranura, string Zona, string Porque)
    {
        public bool EsPasar => Zona == "pasar";
    }

    private static List<Actor> LeerActores(string texto) =>
        texto.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(t => t.Split(':')).Where(p => p.Length == 4)
            .Select(p => new Actor(int.Parse(p[0]), p[1], p[2] == "heroe", int.Parse(p[3]))).ToList();

    /// <summary>
    /// Que haria un jugador con ese heroe, por orden de preferencia (si una no vale, la siguiente). Usa las reglas de
    /// las habilidades EQUIPADAS de la campana del laboratorio [FICHERO: `python combate.py reglas &lt;clase&gt;` +
    /// `estado_partida.py`]: desde que rangos se lanza y a que rangos llega. La prueba pide, al menos, una habilidad
    /// sobre un ALIADO (cura), una sobre UNO MISMO, una en AREA y un PASAR: van forzadas en el primer turno de cada uno.
    /// </summary>
    private static List<Jugada> Opciones(Actor heroe, List<Actor> actores, int vecesQueHaActuado, bool faltaCura = false)
    {
        var monstruos = actores.Where(a => !a.EsHeroe).OrderBy(a => a.Cadaver).ThenBy(a => a.Rango).ToList();
        Actor? Enemigo(params int[] rangos) => monstruos.FirstOrDefault(m => rangos.Contains(m.Rango));
        var lista = new List<Jugada>();
        void Atacar(int ranura, string id, int[] desde, int[] hasta, string nota = "")
        {
            if (desde.Contains(heroe.Rango) && Enemigo(hasta) is { } m) lista.Add(new Jugada(id, ranura, "m" + m.Rango, nota.Length > 0 ? nota : $"ataque a {m.Clase} en rango {m.Rango}"));
        }

        switch (heroe.Clase)
        {
            case "crusader":
                if (vecesQueHaActuado == 0 && heroe.Rango <= 2) lista.Add(new Jugada("bulwark_of_faith", 4, "h" + heroe.Rango, "sobre UNO MISMO"));
                if (vecesQueHaActuado == 1) Atacar(2, "zealous_accusation", [1, 2], [1, 2], "en AREA (rangos 1 y 2)");
                Atacar(1, "smite", [1, 2], [1, 2]);
                Atacar(3, "stunning_blow", [1, 2], [1, 2]);
                break;
            case "highwayman":
                if (vecesQueHaActuado == 0) lista.Add(new Jugada("pasar", 0, "pasar", "PASAR (forzado: la prueba pide uno)"));
                Atacar(1, "opened_vein", [1, 2, 3], [1, 2]);
                Atacar(2, "pistol_shot", [2, 3, 4], [2, 3, 4]);
                break;
            case "plague_doctor":
                // Su primer turno, algo que no mate (el combate tiene que durar para que actuen los cuatro heroes).
                if (vecesQueHaActuado == 0) Atacar(4, "disorienting_blast", [2, 3, 4], [2, 3, 4], "sobre un monstruo (desorientar: no mata)");
                Atacar(3, "incision", [1, 2, 3], [1, 2]);
                Atacar(4, "disorienting_blast", [2, 3, 4], [2, 3, 4]);
                break;
            case "vestal":
                // La cura que pide la prueba: en su primer turno y, si aun no ha salido ninguna, en los siguientes.
                if ((vecesQueHaActuado == 0 || faltaCura) && heroe.Rango >= 3 && actores.FirstOrDefault(a => a.EsHeroe && a.Rango == 1) is { } primero)
                    lista.Add(new Jugada("divine_grace", 2, "h" + primero.Rango, $"CURA sobre un aliado ({primero.Clase})"));
                Atacar(1, "judgement", [3, 4], [1, 2, 3, 4]);
                Atacar(4, "gods_hand", [1, 2], [1, 2, 3]);
                break;
        }

        lista.Add(new Jugada("pasar", 0, "pasar", "no llega a nadie: PASAR"));
        return lista;
    }

    // =================================================================================================================
    private static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        var o = new Dictionary<string, string>(StringComparer.Ordinal);
        for (int i = 0; i + 1 < args.Length; i += 2) o[args[i].TrimStart('-')] = args[i + 1];
        if (!o.TryGetValue("proyecto", out string? proyecto) || !o.TryGetValue("laboratorio", out string? lab) || !o.TryGetValue("pasada", out string? pasada))
        {
            Console.Error.WriteLine("uso: e2e_h3_conductor --proyecto <Cooperativo DD1> --laboratorio <Darkest Laboratorio> --pasada <carpeta> [--fallo derivar|tragar|ninguno] [--en-accion N] [--espera-memoria MIN] [--plazo-barrera S]");
            return 3;
        }

        _lab = lab;
        string fallo = o.GetValueOrDefault("fallo", "derivar");
        int enAccion = int.Parse(o.GetValueOrDefault("en-accion", "3"), CultureInfo.InvariantCulture);
        int esperaMemoria = int.Parse(o.GetValueOrDefault("espera-memoria", "60"), CultureInfo.InvariantCulture);
        int plazoBarrera = int.Parse(o.GetValueOrDefault("plazo-barrera", "60"), CultureInfo.InvariantCulture);
        _solo = o.GetValueOrDefault("solo", "no") == "si";           // UN solo juego (P): todos los heroes son de J1
        if (_solo) fallo = "ninguno";
        Directory.CreateDirectory(pasada);
        _copia = new StreamWriter(Path.Combine(pasada, "salida-conductor.txt"), false, new UTF8Encoding(false));
        try
        {
            // MODO MANUAL (herramientas\probar\probar_combate.ps1): mismo montaje, pero juega una PERSONA. Ver Manual.cs.
            if (o.GetValueOrDefault("modo", "aceptacion") == "manual")
                return Manual(proyecto, lab, pasada, esperaMemoria, plazoBarrera, o);
            // [H4b] MODO MISION (herramientas\e2e_h4\e2e_h4.ps1): la mision fuera de combate. Ver Mision.cs.
            if (o.GetValueOrDefault("modo", "aceptacion") == "mision")
                return Mision(proyecto, lab, pasada, fallo != "ninguno", int.Parse(o.GetValueOrDefault("en-orden", "2"), CultureInfo.InvariantCulture),
                    esperaMemoria, plazoBarrera, o.GetValueOrDefault("agente", Path.Combine(proyecto, "herramientas", "e2e_h4", "agente", "DDCoop.Agente.dll")),
                    o.GetValueOrDefault("estado-p", ""), o.GetValueOrDefault("destino", ""), o.GetValueOrDefault("plan", "corta"), o.GetValueOrDefault("ruta", ""), o.GetValueOrDefault("trampa", "desarmar"), o.GetValueOrDefault("hambre", "comer"));
            return Pasada(proyecto, lab, pasada, fallo, enAccion, esperaMemoria, plazoBarrera);
        }
        finally
        {
            _copia.Dispose();
        }
    }

    private static int Pasada(string proyecto, string lab, string pasada, string fallo, int enAccion, int esperaMemoria, int plazoBarrera)
    {
        string exe = Path.Combine(proyecto, "src", "DDCoop.Demonio", "bin", "Debug", "net9.0-windows", "DDCoop.Demonio.exe");
        string agente = Path.Combine(proyecto, "herramientas", "e2e_h3", "agente", "DDCoop.Agente.dll");
        string plantillas = Path.Combine(lab, "plantillas");
        string perfilP = Path.Combine(lab, "usuarios", "P", "Documents", "Darkest", "profile_0"), perfilQ = Path.Combine(lab, "usuarios", "Q", "Documents", "Darkest", "profile_0");
        var geo = new GeometriaDeCombate(1280);
        var numeros = new List<string>();
        Decir($"=== e2e_h3: combate cooperativo en dos juegos reales con heroes repartidos ({DateTime.Now:yyyy-MM-dd HH:mm:ss}); fallo provocado: {fallo}{(fallo == "ninguno" ? "" : " en la accion " + enAccion)} ===");
        foreach (string f in new[] { exe, agente, Path.Combine(plantillas, "menu.bin"), Path.Combine(lab, "lab.py") })
            if (!File.Exists(f)) { Decir("RESULTADO: FALLO (no existe " + f + ")"); return 3; }

        // --- 1. Preparar P y Q (solo P y Q: A y B son de otro trabajo) ---
        Decir("[1] Preparando las instancias P (anfitrion) y Q (invitado) del laboratorio");
        var estado = LabJson("estado");
        if (estado is null) { Decir("RESULTADO: FALLO (lab.py estado no contesta)"); return 3; }
        foreach (var ficha in estado.Value.EnumerateArray())
        {
            string n = ficha.GetProperty("raiz").GetString() ?? "";
            if (n is "P" or "Q" && ficha.GetProperty("viva").GetBoolean()) { Decir($"    {n} estaba viva de una pasada anterior: cierre normal (lab.py cerrar {n})"); Decir("    " + Lab("cerrar", n)); }
        }

        foreach (string n in new[] { "P", "Q" }) Lab("opciones", n, "combat_pivot_camera=0");
        var r = LabJson("instantanea", "restaurar", "P", "ruinas-entrada");
        if (!Comprobar(r is not null && r.Value.GetProperty("identica").GetBoolean(), "P: instantanea ruinas-entrada restaurada (lo que habia, apartado)")) return 3;
        r = LabJson("instantanea", "restaurar", "Q", "pueblo-semana1");
        if (!Comprobar(r is not null && r.Value.GetProperty("identica").GetBoolean(), "Q: instantanea pueblo-semana1 restaurada (OTRA partida, sin incursion)")) return 3;
        Comprobar(File.Exists(Path.Combine(perfilP, "persist.raid.json")) && !File.Exists(Path.Combine(perfilQ, "persist.raid.json")), "la partida de la mazmorra SOLO esta en P");
        var huella = LabJson("huella");
        if (!Comprobar(huella is not null && huella.Value.GetProperty("huella").GetString() == HuellaReal && huella.Value.GetProperty("ficheros").GetInt32() == 51,
                $"huella de las partidas REALES antes: {huella?.GetProperty("huella").GetString()} ({huella?.GetProperty("ficheros").GetInt32()} ficheros)")) { Decir("    LA HUELLA REAL NO ES LA ESPERADA: no se lanza nada."); return 3; }

        var comunes = new[] { "--juego-plantillas", plantillas, "--juego-agente", agente, "--juego-semilla", "12345", "--juego-ventana", "6000,200", "--juego-trazas", "--vida-maxima", "5400" };
        Demonio? ana = null, beto = null;
        int puerto = 0;
        bool empezo = false;
        var relojTotal = Stopwatch.StartNew();
        try
        {
            // --- 2. Ana: anfitrion con su juego (P); entra y va a la sala de encima ---
            Decir("[2] Ana (anfitrion, J1): demonio + juego P; entra en su mazmorra y va a la sala de encima");
            if (!EsperarMemoria("Ana", esperaMemoria, holgura: true)) return 3;
            empezo = true;
            ana = new Demonio("Ana", "P", exe, new[] { "anfitrion", "--nombre", "Ana", "--datos", Path.Combine(pasada, "ana"), "--escucha", "127.0.0.1:0",
                "--juego-raiz", Path.Combine(lab, "raices", "P"), "--juego-usuario", Path.Combine(lab, "usuarios", "P"), "--juego-entrar", "--plazo-barrera", plazoBarrera.ToString(CultureInfo.InvariantCulture) }.Concat(comunes), lab);
            var m = ana.Esperar(@"^EVT JUEGO_LANZADO pid=(\d+) segundos=(\S+) ", 0, 180, "^EVT JUEGO_NO_LANZADO ") ?? throw new Abortar("Ana no lanzo su juego.");
            Bien($"Ana lanzo su juego: pid {m.M.Groups[1].Value} en {m.M.Groups[2].Value} s");
            m = ana.Esperar(@"^EVT JUEGO_DENTRO segundos=(\S+) donde=""([^""]*)""", 0, 300, "^EVT JUEGO_NO_LANZADO ") ?? throw new Abortar("Ana no entro en su campana.");
            Bien($"Ana esta dentro de su mazmorra en {m.M.Groups[1].Value} s: {m.M.Groups[2].Value}");
            m = ana.Esperar(@"^EVT ESCUCHANDO en=127\.0\.0\.1:(\d+)$", 0, 60) ?? throw new Abortar("Ana no llego a escuchar.");
            puerto = int.Parse(m.M.Groups[1].Value);
            m = ana.Orden("sala 0 -1", @"^EVT JUEGO_EN_SALA segundos=(\S+) linea=""([^""]*)""", 240) ?? throw new Abortar("Ana no llego a la sala de encima.");
            Comprobar(Regex.IsMatch(m.M.Groups[2].Value, "Battle!|move to area 'roo"), $"Ana llego a la sala de encima en {m.M.Groups[1].Value} s: {m.M.Groups[2].Value}");
            // El combate arranca solo hasta el primer turno de un HEROE (lo dice la memoria del juego).
            var relojTurno = Stopwatch.StartNew();
            Dictionary<string, string> combate;
            do { Thread.Sleep(500); combate = ana.Pares("combate", "COMBATE"); } while (combate.GetValueOrDefault("espera_heroe") != "si" && relojTurno.Elapsed.TotalSeconds < 60);
            Comprobar(combate.GetValueOrDefault("espera_heroe") == "si", $"el combate de Ana espera la orden de un heroe (memoria: estado {combate.GetValueOrDefault("estado")}, turno de {combate.GetValueOrDefault("actor")}, orden de la ronda {combate.GetValueOrDefault("orden")})");

            if (_solo) goto reparto;
            // --- 3. Beto se une: llega a la sala POR TRASPLANTE (alta en curso de E2) ---
            Decir("[3] Beto (unirse, J2): demonio + juego Q (otra partida); llega al combate por trasplante");
            if (!EsperarMemoria("Beto", esperaMemoria, holgura: false)) throw new Abortar("sin memoria para el juego de Beto");
            beto = new Demonio("Beto", "Q", exe, new[] { "unirse", "--nombre", "Beto", "--datos", Path.Combine(pasada, "beto"), "--semilla", "127.0.0.1:" + puerto,
                "--juego-raiz", Path.Combine(lab, "raices", "Q"), "--juego-usuario", Path.Combine(lab, "usuarios", "Q") }.Concat(comunes), lab);
            m = beto.Esperar(@"^EVT JUEGO_LANZADO pid=(\d+) segundos=(\S+) ", 0, 180, "^EVT JUEGO_NO_LANZADO ") ?? throw new Abortar("Beto no lanzo su juego.");
            Bien($"Beto lanzo su juego: pid {m.M.Groups[1].Value} en {m.M.Groups[2].Value} s (son dos juegos: {ana.PidJuego} y {beto.PidJuego})");
            _ = beto.Esperar(@"^EVT ADMITIDO yo=J2 guardian=J1 ", 0, 120) ?? throw new Abortar("Beto no fue admitido.");
            var carga = beto.Esperar(@"^EVT PERFIL_CARGANDO version=(\d+) ", 0, 180);
            var inst = beto.Esperar(@"^EVT PERFIL_INSTALADO version=(\d+) .* detalle=""(.*)""$", 0, 300, "^EVT PERFIL_NO_INSTALADO ") ?? throw new Abortar("Beto no instalo la partida de Ana.");
            Bien($"Beto llega por trasplante en {(carga is null ? -1 : (inst.Hora - carga.Value.Hora).TotalSeconds):0.0} s: {inst.M.Groups[2].Value}");
            _ = ana.Esperar(@"^EVT BARRERA_FIN version=" + inst.M.Groups[1].Value, 0, 60);
            var sitB = beto.Pares("combate", "COMBATE");
            Comprobar(sitB.GetValueOrDefault("espera_heroe") == "si" && sitB.GetValueOrDefault("actor") == combate.GetValueOrDefault("actor"),
                $"Beto aparece en el MISMO turno del combate (memoria de su juego: turno de {sitB.GetValueOrDefault("actor")}; la de Ana: {combate.GetValueOrDefault("actor")})");

            // --- 4. Reparto y apertura ---
            reparto:
            Decir(_solo ? "[4] MODO DE UN SOLO JUEGO: todos los heroes son de J1; apertura de la expedicion" : "[4] Reparto (J1 = H1 y H2; J2 = H7 y H8) y apertura de la expedicion");
            var habilidades = ana.Pares("habilidades", "HABILIDADES");
            Decir("    habilidades equipadas segun la partida de Ana: " + string.Join(" ", habilidades.Select(h => h.Key + "=" + h.Value)));
            int antesDeAbrir = ana.Cuantas, antesDeAbrirB = beto?.Cuantas ?? 0;
            string repartoTexto = _solo ? "H1=J1 H2=J1 H7=J1 H8=J1" : "H1=J1 H2=J1 H7=J2 H8=J2";
            ana.Escribir(_solo ? "reparto J1=1,2,7,8" : "reparto J1=1,2 J2=7,8");
            _ = ana.Esperar(@"^EVT EXPEDICION abierta=no .* reparto=""" + repartoTexto + @"""", antesDeAbrir, 30) ?? throw new Abortar("Ana no fijo el reparto.");
            if (beto is not null) _ = beto.Esperar(@"^EVT EXPEDICION abierta=no .* reparto=""" + repartoTexto + @"""", antesDeAbrirB, 30);
            var relojAbrir = Stopwatch.StartNew();
            ana.Escribir("expedicion abrir");
            m = ana.Esperar(@"^EVT EXPEDICION_(EN_MARCHA|NO_ABIERTA) detalle=""(.*)""", antesDeAbrir, 400) ?? throw new Abortar("la expedicion no se abrio.");
            if (m.M.Groups[1].Value != "EN_MARCHA") throw new Abortar("la expedicion no se abrio: " + m.M.Groups[2].Value);
            Bien($"expedicion en marcha en {relojAbrir.Elapsed.TotalSeconds:0.0} s (ronda 1 de sincronizacion: recargan los dos juegos): {m.M.Groups[2].Value}");
            numeros.Add($"apertura_s={relojAbrir.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture)}");
            if (!_solo) Comprobar(m.M.Groups[2].Value.Contains("J1,J2", StringComparison.Ordinal), "participan J1 y J2");
            var alineacion = ana.Esperar(@"^EVT (BARRERAS_IGUALES ronda=1 punto=0 .* juegos=" + (_solo ? 1 : 2) + " clase=TurnoDeHeroe|DESINCRONIZACION )", antesDeAbrir, 120);
            Comprobar(alineacion is not null && alineacion.Value.M.Value.StartsWith("EVT BARRERAS_IGUALES", StringComparison.Ordinal),
                "tras sincronizar, los dos juegos estan en el mismo punto: mismo turno, mismos generadores y misma huella de estado (barrera de alineacion)");

            // --- 5. El combate entero ---
            Decir("[5] EL COMBATE: cada turno lo decide su dueno EN SU JUEGO, por el camino del jugador; el otro tambien lo intenta");
            var actuaciones = new Dictionary<int, int>();          // heroe -> veces que ha actuado
            var latencias = new List<(double Commit, double Aplicada, double Barrera)>();
            var tipos = new HashSet<string>();
            int desdeAna = antesDeAbrir, acciones = 0, intentosIntrusos = 0, intrusosTragados = 0;
            int elecciones = 0, eleccionesRepetidas = 0;           // habilidades que el jugador dejo elegidas / intentos de mas (tecla que el juego no atendio)
            bool provocado = false, terminado = false, reparado = false;
            double reparacionS = -1;
            while (!terminado && acciones < 60)
            {
                var turno = ana.Esperar(@"^EVT (TURNO turno=(\d+) actor=H(\d+) dueno=(J\d) seq=(\d+)|COMBATE_TERMINADO seq=(\d+)|EXPEDICION_DETENIDA )", desdeAna, 240) ?? throw new Abortar("ni turno ni fin de combate.");
                desdeAna = turno.I + 1;
                if (turno.M.Groups[6].Success) { terminado = true; Bien($"COMBATE TERMINADO tras la accion {turno.M.Groups[6].Value}"); break; }
                if (!turno.M.Groups[2].Success) throw new Abortar("la expedicion se detuvo: " + turno.M.Value);
                int numTurno = int.Parse(turno.M.Groups[2].Value), heroe = int.Parse(turno.M.Groups[3].Value), seqAntes = int.Parse(turno.M.Groups[5].Value);
                string dueno = turno.M.Groups[4].Value;
                var (suyo, otro) = dueno == "J1" ? (ana, beto) : (beto!, ana);
                _ = suyo.Esperar($@"^EVT TURNO turno={numTurno} actor=H{heroe} dueno={dueno} seq={seqAntes} mio=si", 0, 30) ?? throw new Abortar($"{suyo.Nombre} no vio su turno {numTurno}.");
                if (otro is not null) _ = otro.Esperar($@"^EVT TURNO turno={numTurno} actor=H{heroe} dueno={dueno} seq={seqAntes} mio=no", 0, 30);
                Thread.Sleep(250);                                   // que la porteria de cada juego quede puesta (captura / retenida)
                if (otro is null) goto decide;

                // (i) EL QUE NO TIENE EL TURNO LO INTENTA en su juego: tecla de habilidad, clic en un monstruo y X de pasar.
                var antesOtro = otro.Pares("porteria", "PORTERIA");
                var memoriaOtroAntes = otro.Pares("combate", "COMBATE");
                int lineasOtro = otro.Cuantas;
                var intruso = otro.DarJugador();
                intruso.Tecla("1");
                var pm = geo.PuntoDeActor(false, [1]);
                intruso.Clic(pm.X, pm.Y);
                intruso.Clic(geo.PuntoDePasar.X, geo.PuntoDePasar.Y);
                Thread.Sleep(300);
                var despuesOtro = otro.Pares("porteria", "PORTERIA");
                var memoriaOtroDespues = otro.Pares("combate", "COMBATE");
                intentosIntrusos++;
                int retenidos = int.Parse(despuesOtro.GetValueOrDefault("retenidos", "0")) - int.Parse(antesOtro.GetValueOrDefault("retenidos", "0"));
                bool tragado = antesOtro.GetValueOrDefault("modo") == "retenida" && retenidos >= 6 && despuesOtro.GetValueOrDefault("capturas") == antesOtro.GetValueOrDefault("capturas")
                    && !otro.Lineas.Skip(lineasOtro).Any(l => l.StartsWith("EVT INTENTO", StringComparison.Ordinal))
                    && memoriaOtroAntes.GetValueOrDefault("estado") == memoriaOtroDespues.GetValueOrDefault("estado") && memoriaOtroAntes.GetValueOrDefault("habilidad") == memoriaOtroDespues.GetValueOrDefault("habilidad");
                if (tragado) intrusosTragados++;
                else Fallo($"turno {numTurno}: lo que {otro.Nombre} pulso sin ser su turno NO se lo trago la porteria (modo {antesOtro.GetValueOrDefault("modo")}, retenidos +{retenidos}, estado {memoriaOtroAntes.GetValueOrDefault("estado")}->{memoriaOtroDespues.GetValueOrDefault("estado")}, habilidad {memoriaOtroAntes.GetValueOrDefault("habilidad")}->{memoriaOtroDespues.GetValueOrDefault("habilidad")})");

                // (ii) EL FALLO PROVOCADO, en el juego de Beto, para la accion `enAccion`.
                if (!provocado && fallo != "ninguno" && seqAntes + 1 == enAccion)
                {
                    var f = beto!.Orden(fallo == "tragar" ? "fallo tragar" : "fallo derivar battle", "^EVT FALLO_PROVOCADO (.*)$", 30);
                    provocado = f is not null;
                    Decir($"    PROVOCADO en el juego de Beto para la accion {enAccion}: {(fallo == "tragar" ? "se la tragara (no la aplicara)" : "basura en su generador battle justo despues de sellar")}");
                }

                // (iii) EL DUENO DECIDE en su juego.
                decide:
                var actores = LeerActores(suyo.Orden("actores", "^EVT ACTORES ?(.*)$", 30)?.M.Groups[1].Value ?? "");
                var yo = actores.FirstOrDefault(a => a.EsHeroe && a.Guid == heroe) ?? throw new Abortar($"el heroe {heroe} no esta en la formacion de {suyo.Nombre}.");
                var opciones = Opciones(yo, actores, actuaciones.GetValueOrDefault(heroe), faltaCura: !tipos.Contains("cura sobre un aliado"));
                var jugador = suyo.DarJugador();
                bool ordenada = false;
                foreach (var jugada in opciones)
                {
                    int lineasSuyas = suyo.Cuantas, lineasAna = ana.Cuantas, lineasBeto = beto?.Cuantas ?? 0;
                    var porteriaAntes = suyo.Pares("porteria", "PORTERIA");
                    if (porteriaAntes.GetValueOrDefault("modo") != "captura" || porteriaAntes.GetValueOrDefault("heroe") != heroe.ToString(CultureInfo.InvariantCulture))
                        Fallo($"turno {numTurno}: la porteria de {suyo.Nombre} no esta en captura de H{heroe} (modo {porteriaAntes.GetValueOrDefault("modo")}, heroe {porteriaAntes.GetValueOrDefault("heroe")})");
                    DateTime clic;
                    if (jugada.EsPasar)
                    {
                        clic = DateTime.Now;
                        jugador.Clic(geo.PuntoDePasar.X, geo.PuntoDePasar.Y);
                    }
                    else
                    {
                        // Lo que el jugador VE: si esa habilidad ya esta elegida (el juego recuerda la del turno anterior)
                        // no la vuelve a pulsar; si no, la elige con su tecla (pasa la porteria: no compromete).
                        // ELIGE COMO UNA PERSONA: pulsa la tecla, MIRA si la habilidad quedo elegida (aqui, la memoria del
                        // juego; en la pantalla, el marco del icono) y, si no, repite; a la tercera pulsa el icono. Todo
                        // eso pasa la porteria (elegir no compromete). [MEDIDO 19:22, pasada 20261005-192206-derivar] el
                        // juego a veces NO atiende la tecla de una ranura encendida (paso con la `2` y con la `3`; el
                        // laboratorio ya lo habia visto: combate.py `_elegir`); sin mirar, el clic siguiente caia con
                        // nada elegido y la porteria, con razon, no lo interpretaba.
                        bool Elegida()
                        {
                            var m = suyo.Pares("combate", "COMBATE");
                            return m.GetValueOrDefault("estado") == "30" && m.GetValueOrDefault("habilidad") == jugada.Que;
                        }

                        bool elegida = Elegida();
                        int intentosDeElegir = 0;
                        foreach (string via in new[] { "tecla", "tecla", "icono" })
                        {
                            if (elegida) break;
                            intentosDeElegir++;
                            if (via == "tecla") jugador.Tecla(jugada.Ranura.ToString(CultureInfo.InvariantCulture));
                            else { var pi = geo.PuntoDeHabilidad(jugada.Ranura); jugador.Clic(pi.X, pi.Y); }
                            var hasta = DateTime.Now.AddMilliseconds(600);
                            do { Thread.Sleep(80); elegida = Elegida(); } while (!elegida && DateTime.Now < hasta);
                        }

                        if (intentosDeElegir > 1)
                        {
                            eleccionesRepetidas += intentosDeElegir - 1;
                            Decir($"    turno {numTurno} H{heroe}: «{jugada.Que}» (ranura {jugada.Ranura}) {(elegida ? "quedo elegida al intento " + intentosDeElegir + (intentosDeElegir == 3 ? " (clic en el icono)" : " (la tecla otra vez)") : "NO se dejo elegir en 3 intentos (tecla, tecla, icono)")}: el juego no atendio la primera tecla");
                        }

                        if (!elegida) { Decir($"    turno {numTurno} H{heroe} ({yo.Clase}, rango {yo.Rango}): «{jugada.Que}» no queda elegida; no se pulsa ningun objetivo y se prueba la siguiente"); continue; }
                        elecciones++;
                        bool sobreHeroe = jugada.Zona[0] == 'h';
                        var p = geo.PuntoDeActor(sobreHeroe, [jugada.Zona[1] - '0']);
                        clic = DateTime.Now;
                        jugador.Clic(p.X, p.Y);                                                       // confirmar: se RETIENE
                    }

                    // Lo retenido sale como intencion (o se dice que no se interpreta); el Guardian la ordena o la rechaza.
                    var visto = suyo.Esperar(@"^EVT (INTENTO turno=" + numTurno + @" accion=""([^""]*)""|CAPTURA_NO_INTERPRETADA detalle=""([^""]*)"")", lineasSuyas, 15, callado: true);
                    if (visto is null) { Decir($"    turno {numTurno} H{heroe} ({yo.Clase}, rango {yo.Rango}): «{jugada.Que}» en {jugada.Zona}: el juego de {suyo.Nombre} no dio ni intencion ni aviso; se prueba la siguiente"); continue; }
                    if (visto.Value.M.Groups[3].Success) { Decir($"    turno {numTurno} H{heroe}: «{jugada.Que}» en {jugada.Zona} NO se interpreto ({visto.Value.M.Groups[3].Value}); se prueba la siguiente"); Thread.Sleep(400); continue; }
                    var commit = ana.Esperar(@"^EVT (COMMIT seq=(\d+) turno=" + numTurno + @" origen=" + dueno + @" accion=""([^""]*)"" (.*)|INTENTO_RECHAZADO turno=" + numTurno + " (.*))$", lineasAna, 15, callado: true);
                    var rechazo = suyo.Esperar(@"^EVT INTENTO_RECHAZADO turno=" + numTurno + " motivo=(\\S+) ", lineasSuyas, 1, callado: true);
                    if (commit is null || !commit.Value.M.Groups[2].Success || rechazo is not null) { Decir($"    turno {numTurno} H{heroe}: «{jugada.Que}» rechazada ({rechazo?.M.Groups[1].Value ?? "sin commit"}); se prueba la siguiente"); continue; }
                    int seq = int.Parse(commit.Value.M.Groups[2].Value);
                    string accion = commit.Value.M.Groups[3].Value;
                    acciones++;
                    actuaciones[heroe] = actuaciones.GetValueOrDefault(heroe) + 1;
                    ordenada = true;
                    // Las dos aplican (o dicen que no).
                    var apA = ana.Esperar($@"^EVT ACCION_(APLICADA|NO_APLICADA) seq={seq}\b(.*)$", lineasAna, 90, callado: true);
                    var apB = beto is null ? apA : beto.Esperar($@"^EVT ACCION_(APLICADA|NO_APLICADA) seq={seq}\b(.*)$", lineasBeto, 90, callado: true);
                    // Y el Guardian compara las barreras del punto siguiente.
                    var fin = ana.Esperar($@"^EVT (BARRERAS_IGUALES ronda=(\d+) punto=(\d+) seq={seq} juegos={(_solo ? 1 : 2)} clase=(\S+) actor=(\S+)|DESINCRONIZACION seq={seq} ronda=(\d+) punto=(\d+) jugador=(\S+) clase=(\S+) causa=(\S+) .*)$", lineasAna, plazoBarrera + 60, callado: true);
                    double msCommit = (commit.Value.Hora - clic).TotalMilliseconds;
                    double msAplicada = apA is null || apB is null ? -1 : (new[] { apA.Value.Hora, apB.Value.Hora }.Max() - clic).TotalMilliseconds;
                    double msBarrera = fin is null ? -1 : (fin.Value.Hora - clic).TotalMilliseconds;
                    string como = fin is null ? "SIN VEREDICTO" : fin.Value.M.Groups[2].Success ? $"barreras iguales -> {fin.Value.M.Groups[4].Value} {fin.Value.M.Groups[5].Value}" : $"DESINCRONIZACION de {fin.Value.M.Groups[8].Value}: {fin.Value.M.Groups[9].Value} ({fin.Value.M.Groups[10].Value})";
                    Decir($"    accion {seq} (turno {numTurno}, {dueno} en el juego de {suyo.Nombre}): {accion}  [{jugada.Porque}]  clic->commit {msCommit:0} ms, clic->aplicada en los dos {msAplicada:0} ms, clic->barreras {msBarrera:0} ms: {como}");
                    if (apA is null || apB is null) Fallo($"accion {seq}: no contestaron los dos a la aplicacion");
                    bool esLaProvocada = provocado && seq == enAccion && !reparado;
                    if (apA is not null && apB is not null && (apA.Value.M.Groups[1].Value != "APLICADA" || apB.Value.M.Groups[1].Value != "APLICADA") && !esLaProvocada)
                        Fallo($"accion {seq}: no se aplico en los dos juegos (Ana {apA.Value.M.Groups[1].Value}{apA.Value.M.Groups[2].Value}; Beto {apB.Value.M.Groups[1].Value}{apB.Value.M.Groups[2].Value})");
                    tipos.Add(jugada.EsPasar ? "pasar" : jugada.Porque.Contains("UNO MISMO") ? "sobre uno mismo" : jugada.Porque.Contains("CURA") ? "cura sobre un aliado" : jugada.Porque.Contains("AREA") ? "en area" : "sobre un monstruo");
                    if (fin is null) throw new Abortar($"accion {seq}: el Guardian no dio veredicto de las barreras.");

                    if (fin.Value.M.Groups[2].Success)
                    {
                        if (esLaProvocada) Fallo($"accion {seq}: se provoco un fallo en el juego de Beto y el Guardian NO lo canto en esa barrera");
                        else latencias.Add((msCommit, msAplicada, msBarrera));
                    }
                    else
                    {
                        // DESINCRONIZACION: tiene que ser la provocada, atribuida a J2, y repararse sola en el mismo seq.
                        var d = fin.Value;
                        Comprobar(esLaProvocada, $"(e) el Guardian canta una desincronizacion EN LA BARRERA de la accion provocada ({seq}): jugador {d.M.Groups[8].Value}, clase {d.M.Groups[9].Value}, causa {d.M.Groups[10].Value}");
                        Comprobar(d.M.Groups[8].Value == "J2", "(e) atribuida al juego que la tenia: J2 (Beto)");
                        foreach (string l in ana.Lineas.Skip(d.I).TakeWhile(x => x.StartsWith("EVT DESINCRONIZACION", StringComparison.Ordinal))) Decir("        " + (l.Length > 330 ? l[..330] + "..." : l));
                        var rep = ana.Esperar(@"^EVT REPARACION numero=(\d+) decision=(\S+) modo=(\S+) seq=" + seq, d.I, 30);
                        Comprobar(rep is not null && rep.Value.M.Groups[2].Value == "Reparar", $"(e) decision: {rep?.M.Groups[2].Value} (reparacion {rep?.M.Groups[1].Value}, modo {rep?.M.Groups[3].Value})");
                        var sinc = ana.Esperar(@"^EVT SINCRONIZANDO ronda=(\d+) motivo=Reparacion seq=" + seq + @" recargan=(\S+)", d.I, 30);
                        var reanA = ana.Esperar(@"^EVT REANUDADA ronda=(\d+) seq=" + seq, d.I, 300) ?? throw new Abortar("Ana no reanudo tras la reparacion.");
                        var reanB = beto!.Esperar(@"^EVT REANUDADA ronda=" + reanA.M.Groups[1].Value + " seq=" + seq, 0, 60);
                        var alin = ana.Esperar(@"^EVT (BARRERAS_IGUALES ronda=" + reanA.M.Groups[1].Value + @" punto=0 seq=" + seq + @" juegos=2 clase=(\S+) actor=(\S+)|DESINCRONIZACION .*)$", reanA.I, 120);
                        reparacionS = alin is null ? -1 : (alin.Value.Hora - d.Hora).TotalSeconds;
                        reparado = alin is not null && alin.Value.M.Groups[2].Success;
                        Comprobar(reanB is not null && reparado, $"(e) REPARADO SOLO: ronda {reanA.M.Groups[1].Value} (recargan {sinc?.M.Groups[2].Value}), los dos reanudan en el MISMO seq {seq} y vuelven a coincidir ({alin?.M.Groups[2].Value} {alin?.M.Groups[3].Value})");
                        Comprobar(reparacionS is > 0 and < 40, $"(e) duracion de la reparacion (de la desincronizacion a las barreras de alineacion iguales): {reparacionS:0.0} s (limite 40 s: una carga de campana)");
                        numeros.Add($"reparacion_s={reparacionS.ToString("0.0", CultureInfo.InvariantCulture)}");
                    }

                    break;
                }

                if (!ordenada) throw new Abortar($"turno {numTurno} de H{heroe}: ninguna jugada de la politica llego a ordenarse.");
            }

            Comprobar(terminado, $"el combate termino ({acciones} acciones ordenadas)");
            if (!_solo) Comprobar(intrusosTragados == intentosIntrusos && intentosIntrusos > 0, $"la porteria se trago lo que pulso quien NO tenia el turno: {intrusosTragados} de {intentosIntrusos} turnos (tecla 1, clic en un monstruo y clic en la X de pasar: 6 eventos retenidos cada vez, ninguna intencion, la memoria del juego sin cambios)");
            Comprobar(new[] { "sobre un monstruo", "cura sobre un aliado", "pasar" }.All(tipos.Contains), "tipos de orden jugados: " + string.Join(", ", tipos.OrderBy(t => t)));
            if (fallo != "ninguno") Comprobar(provocado && reparado, "(e) la desincronizacion provocada se detecto y se reparo, y el combate siguio hasta el final");
            Decir($"    ELEGIR HABILIDAD (camino del jugador): {elecciones} elecciones; {eleccionesRepetidas} intento(s) de mas porque el juego no atendio la tecla a la primera");
            numeros.Add($"elecciones={elecciones} elecciones_repetidas={eleccionesRepetidas}");
            if (latencias.Count > 0)
            {
                string Est(Func<(double Commit, double Aplicada, double Barrera), double> f) { var v = latencias.Select(f).Where(x => x >= 0).OrderBy(x => x).ToList(); return v.Count == 0 ? "-" : $"min {v[0]:0} / mediana {v[v.Count / 2]:0} / max {v[^1]:0}"; }
                Decir($"    LATENCIA de una accion ({latencias.Count} acciones limpias), en ms desde el clic del jugador: hasta el COMMIT del Guardian {Est(l => l.Commit)}; hasta APLICADA en los DOS juegos {Est(l => l.Aplicada)}; hasta las barreras iguales (animacion y turnos de monstruo incluidos) {Est(l => l.Barrera)}");
                var ap = latencias.Select(l => l.Aplicada).Where(x => x >= 0).OrderBy(x => x).ToList();
                if (ap.Count > 0) numeros.Add($"latencia_aplicada_ms_mediana={ap[ap.Count / 2]:0} latencia_aplicada_ms_max={ap[^1]:0} acciones={acciones}");
            }

            // --- 6. Cierre de la expedicion ---
            Decir("[6] Cierre de la expedicion");
            int antesCerrar = ana.Cuantas;
            ana.Escribir("expedicion cerrar");
            _ = ana.Esperar(@"^EVT EXPEDICION abierta=no ", antesCerrar, 30);
            Thread.Sleep(500);
        }
        catch (Abortar ex)
        {
            Fallo("la pasada se aborta: " + ex.Message);
        }
        catch (Exception ex) when (ex is FalloNativo or IOException or InvalidOperationException)
        {
            Fallo("excepcion: " + ex.GetType().Name + ": " + ex.Message);
        }
        finally
        {
            Decir("[7] Despedida (cada demonio cierra SU juego con WM_CLOSE; nunca se mata nada)");
            beto?.Despedir();
            ana?.Despedir();
        }

        if (!empezo) { Decir("RESULTADO: FALLO (no se llego a lanzar nada)"); return 3; }

        // --- 8. Comprobaciones sobre lo que imprimio cada proceso y sobre los registros de cada juego ---
        Decir("[8] Comprobaciones sobre lo que imprimio CADA proceso");
        var demonios = new[] { ana, beto }.Where(d => d is not null).Select(d => d!).ToArray();
        foreach (var d in demonios) File.WriteAllLines(Path.Combine(pasada, $"salida-{d.Nombre}.txt"), d.Lineas, new UTF8Encoding(false));
        if (_solo) Decir("    MODO DE UN SOLO JUEGO: no hay nada que comparar entre dos procesos (a, b, c) ni entre dos registros.");
        if (ana is not null && beto is not null)
        {
            // (a) mismas acciones en el mismo orden: los COMMIT de los dos procesos.
            static List<string> Commits(Demonio d) => d.Lineas.Where(l => l.StartsWith("EVT COMMIT ", StringComparison.Ordinal)).ToList();
            var ca = Commits(ana);
            var cb = Commits(beto);
            Comprobar(ca.Count > 0 && ca.SequenceEqual(cb), $"(a) los dos procesos tienen los MISMOS {ca.Count} COMMIT, identicos y en el mismo orden (seq, turno, origen, accion y conjunto de generadores a sellar)");
            var seqs = ca.Select(l => int.Parse(Regex.Match(l, @"seq=(\d+)").Groups[1].Value)).ToList();
            Comprobar(seqs.SequenceEqual(Enumerable.Range(1, seqs.Count)), $"(a) seq sin huecos: 1..{seqs.Count}");
            var origenes = ca.Select(l => (Origen: Regex.Match(l, @"origen=(J\d)").Groups[1].Value, Heroe: int.Parse(Regex.Match(l, @"accion=""\w+ H(\d+)").Groups[1].Value))).ToList();
            Comprobar(origenes.All(x => x.Origen == (x.Heroe is 1 or 2 ? "J1" : "J2")) && origenes.Select(x => x.Origen).Distinct().Count() == 2,
                $"(a) cada accion la decidio el dueno de ese heroe segun el reparto (J1: {origenes.Count(x => x.Origen == "J1")}; J2: {origenes.Count(x => x.Origen == "J2")})");
            static Dictionary<int, string> Aplicadas(Demonio d) => d.Lineas.Select(l => Regex.Match(l, @"^EVT ACCION_(APLICADA|NO_APLICADA) seq=(\d+)")).Where(x => x.Success).GroupBy(x => int.Parse(x.Groups[2].Value)).ToDictionary(g => g.Key, g => g.Last().Groups[1].Value);
            var aa = Aplicadas(ana);
            var ab = Aplicadas(beto);
            Comprobar(seqs.All(s => aa.GetValueOrDefault(s) == "APLICADA" && ab.GetValueOrDefault(s) == "APLICADA"), $"(a) las {seqs.Count} acciones se aplicaron en los DOS juegos (ACCION_APLICADA en cada proceso)");

            // (b) y (c): las barreras de cada proceso, punto a punto.
            static Dictionary<string, string> Barreras(Demonio d) => d.Lineas.Select(l => Regex.Match(l, @"^EVT BARRERA_MIA ronda=(\d+) punto=(\d+) (.*)$")).Where(x => x.Success)
                .GroupBy(x => x.Groups[1].Value + "/" + x.Groups[2].Value).ToDictionary(g => g.Key, g => g.Last().Groups[3].Value);
            var ba = Barreras(ana);
            var bb = Barreras(beto);
            var cantadas = ana.Lineas.Select(l => Regex.Match(l, @"^EVT DESINCRONIZACION seq=\d+ ronda=(\d+) punto=(\d+) ")).Where(x => x.Success).Select(x => x.Groups[1].Value + "/" + x.Groups[2].Value).ToHashSet();
            int iguales = 0, resumenIgual = 0, estadoIgual = 0, comparadas = 0;
            var distintas = new List<string>();
            foreach (var (clave, lineaA) in ba.OrderBy(k => int.Parse(k.Key.Split('/')[0])).ThenBy(k => int.Parse(k.Key.Split('/')[1])))
            {
                if (!bb.TryGetValue(clave, out string? lineaB)) { if (!cantadas.Contains(clave)) distintas.Add(clave + " (Beto no la mando)"); continue; }
                comparadas++;
                string Campo(string l, string c) => Regex.Match(l, c + @"=(\S+)").Groups[1].Value;
                bool alineacionDelPunto = clave.EndsWith("/0", StringComparison.Ordinal);
                bool mismoResumen = Campo(lineaA, "resumen") == Campo(lineaB, "resumen"), mismoEstado = Campo(lineaA, "estado") == Campo(lineaB, "estado");
                string sinResumen(string l) => Regex.Replace(l, @"resumen=\S+", "resumen=-");
                // [H4b] Como el Guardian: el generador de PRESENTACION se sella pero no se compara (ConjuntoDeAzar.SeComparaEnLaBarrera).
                string sinPresentacion(string l) => Regex.Replace(l, @" presentacion=\d+", "");
                bool igual = alineacionDelPunto ? sinResumen(sinPresentacion(lineaA)) == sinResumen(sinPresentacion(lineaB)) : sinPresentacion(lineaA) == sinPresentacion(lineaB);    // en la alineacion el tramo no se compara (D-4)
                if (igual) iguales++; else if (!cantadas.Contains(clave)) distintas.Add($"{clave}: Ana «{lineaA}» / Beto «{lineaB}»");
                if (mismoResumen || alineacionDelPunto) resumenIgual++;
                if (mismoEstado) estadoIgual++;
                if (cantadas.Contains(clave) && igual) Fallo($"el punto {clave} se canto como desincronizado y las barreras de los dos procesos son iguales");
            }

            foreach (string dif in distintas) Fallo("barreras distintas SIN que el Guardian lo cantara: " + (dif.Length > 500 ? dif[..500] : dif));
            Comprobar(distintas.Count == 0 && comparadas > 0, $"(b)(c) barreras IDENTICAS en {iguales} de {comparadas} puntos (seq, clase, actor, huella del resumen del tramo, huella de estado y cada generador), comparadas aqui linea a linea entre los dos procesos; las que difieren son las {cantadas.Count} cantadas");
            Comprobar(resumenIgual >= comparadas - cantadas.Count, $"(b) resumen del tramo (sucesos del registro: estados, actores, aciertos y tiradas de acierto, muertes, botin) igual accion a accion: {resumenIgual} de {comparadas} puntos");
            Comprobar(estadoIgual >= comparadas - cantadas.Count, $"(c) huella de estado (partida en disco normalizada + battle) igual en cada barrera: {estadoIgual} de {comparadas} puntos");
            int desincronizaciones = cantadas.Count;
            Comprobar(desincronizaciones == (fallo == "ninguno" ? 0 : 1), $"desincronizaciones cantadas: {desincronizaciones} (provocadas: {(fallo == "ninguno" ? 0 : 1)}); ni falsos positivos ni negativos");
            Comprobar(!ana.Lineas.Concat(beto.Lineas).Any(l => l.StartsWith("EVT EXPEDICION_DETENIDA", StringComparison.Ordinal)), "la expedicion no se detuvo en ningun momento");

            // (b) otra vez, por los REGISTROS de los dos juegos: tiradas de azar y sucesos, uno a uno, desde la ultima carga.
            CompararRegistros(lab, pasada, ana, beto);

            // Los CONTADORES DE GUID (defecto 2 de la verificacion de H2): estan FUERA de la huella de estado; aqui se
            // MIDE si, aun asi, los dos juegos los llevan iguales en cada punto (informativo: no hace fallar la pasada).
            numeros.Add(CompararContadores(pasada));
        }

        // (f) Todo termino solo.
        Decir("[9] (f) Nada queda vivo y la huella real no cambia");
        foreach (var d in demonios)
        {
            Comprobar(d.Proceso.HasExited && d.Proceso.ExitCode == 0, $"el demonio de {d.Nombre} (pid {d.Proceso.Id}) termino solo, codigo {(d.Proceso.HasExited ? d.Proceso.ExitCode.ToString() : "SIGUE VIVO")}");
            Comprobar(d.Lineas.Contains("EVT JUEGO_CERRADO ok=si") && d.Lineas.Contains("EVT FIN codigo=0"), $"{d.Nombre} cerro su juego con WM_CLOSE (EVT JUEGO_CERRADO ok=si) y dijo EVT FIN codigo=0");
            foreach (uint pid in d.PidsAnteriores.Append(d.PidJuego).Where(p => p != 0))
            {
                var reloj = Stopwatch.StartNew();
                bool vivo = true;
                while (vivo && reloj.Elapsed.TotalSeconds < 30) { try { using var p = Process.GetProcessById((int)pid); vivo = p.ProcessName == "Darkest" && !p.HasExited; } catch (ArgumentException) { vivo = false; } if (vivo) Thread.Sleep(200); }
                if (vivo) Fallo($"el juego de {d.Nombre} (pid {pid}) SIGUE en la lista de procesos (no se mata)");
            }

            Bien($"los {d.PidsAnteriores.Count + 1} procesos del juego que tuvo {d.Nombre} ({string.Join(", ", d.PidsAnteriores.Append(d.PidJuego))}) ya no existen");
            string registro = Path.Combine(pasada, d.Nombre.ToLowerInvariant(), "demonio.log");
            if (File.Exists(registro)) Comprobar(!File.ReadLines(registro).Any(l => l.Contains(" ERROR ", StringComparison.Ordinal)), $"{d.Nombre}: ninguna linea ERROR en su registro de diagnostico");
        }

        Comprobar(Process.GetProcessesByName("DDCoop.Demonio").Length == 0, "no queda ningun DDCoop.Demonio vivo en la maquina");
        var estadoFinal = LabJson("estado");
        if (estadoFinal is not null)
            foreach (var ficha in estadoFinal.Value.EnumerateArray())
                if (ficha.GetProperty("raiz").GetString() is "P" or "Q") Comprobar(!ficha.GetProperty("viva").GetBoolean(), $"lab.py estado: la instancia {ficha.GetProperty("raiz").GetString()} no esta viva");
        var huellaFinal = LabJson("huella");
        Comprobar(huellaFinal is not null && huellaFinal.Value.GetProperty("huella").GetString() == HuellaReal && huellaFinal.Value.GetProperty("ficheros").GetInt32() == 51,
            $"huella de las partidas REALES despues: {huellaFinal?.GetProperty("huella").GetString()} ({huellaFinal?.GetProperty("ficheros").GetInt32()} ficheros): intacta");

        Decir($"Carpeta de esta pasada (salida y demonio.log de cada uno, puntos\\ con la traza de cada punto, registros de los juegos): {pasada}");
        Decir($"NUMEROS duracion_total_s={relojTotal.Elapsed.TotalSeconds:0} {string.Join(' ', numeros)}");
        if (Fallos.Count == 0 && _solo) { Decir("RESULTADO: BIEN (UN SOLO JUEGO: captura, aplicacion, puntos y barrera propia; NO acredita nada entre dos juegos)."); return 0; }
        if (Fallos.Count == 0) { Decir("RESULTADO: BIEN - combate cooperativo entero en dos juegos reales: mismas acciones, mismos sucesos y misma huella de estado en cada barrera; la desincronizacion provocada, detectada y reparada sola."); return 0; }
        Decir($"RESULTADO: FALLO ({Fallos.Count})");
        foreach (string f in Fallos) Decir("  - " + f);
        return 1;
    }

    /// <summary>MEDIDA (no comprobacion) de los contadores de guid que la huella de estado deja FUERA
    /// (<c>nextGuid</c> del plantel y <c>buff_group_next_guid</c> de cada heroe: suben con cada carga). Empareja las
    /// trazas de punto de los dos demonios (<c>ana\puntos</c>, <c>beto\puntos</c>) que tienen la MISMA huella de estado
    /// y los MISMOS generadores (= el mismo punto, visto por los dos juegos) y dice en cuantos coinciden ademas los
    /// contadores. Devuelve el texto para la linea NUMEROS.</summary>
    private static string CompararContadores(string pasada)
    {
        static Dictionary<string, (string Punto, List<string> Contadores)> Leer(string carpeta)
        {
            var salida = new Dictionary<string, (string, List<string>)>();
            if (!Directory.Exists(carpeta)) return salida;
            foreach (string f in Directory.GetFiles(carpeta, "punto-*.txt").OrderBy(x => x))
            {
                var lineas = File.ReadAllLines(f);
                string estado = lineas.FirstOrDefault(l => l.StartsWith("# estado ", StringComparison.Ordinal)) ?? "";
                string azar = lineas.FirstOrDefault(l => l.StartsWith("# azar ", StringComparison.Ordinal)) ?? "";
                int desde = Array.FindIndex(lineas, l => l.StartsWith("## CONTADORES", StringComparison.Ordinal));
                if (estado.Length == 0 || desde < 0) continue;
                var contadores = lineas.Skip(desde + 1).TakeWhile(l => !l.StartsWith("## ", StringComparison.Ordinal)).ToList();
                salida[estado + " | " + azar] = (Path.GetFileNameWithoutExtension(f), contadores);      // si se repite, vale el ultimo
            }

            return salida;
        }

        var a = Leer(Path.Combine(pasada, "ana", "puntos"));
        var b = Leer(Path.Combine(pasada, "beto", "puntos"));
        int emparejados = 0, iguales = 0;
        string primera = "", muestra = "";
        foreach (var (clave, pa) in a)
        {
            if (!b.TryGetValue(clave, out var pb)) continue;
            emparejados++;
            if (muestra.Length == 0) muestra = string.Join(' ', pa.Contadores.Select(l => l[(l.LastIndexOf('/') + 1)..]).Take(5));
            if (pa.Contadores.SequenceEqual(pb.Contadores)) { iguales++; continue; }
            if (primera.Length > 0) continue;
            var distinto = pa.Contadores.Zip(pb.Contadores).FirstOrDefault(x => x.First != x.Second);
            primera = $"{pa.Punto} de Ana / {pb.Punto} de Beto: «{distinto.First}» frente a «{distinto.Second}»{(pa.Contadores.Count != pb.Contadores.Count ? $" ({pa.Contadores.Count} y {pb.Contadores.Count} contadores)" : "")}";
        }

        Decir($"    CONTADORES DE GUID (nextGuid y buff_group_next_guid; FUERA de la huella de estado): iguales en {iguales} de {emparejados} puntos vistos por los dos juegos" +
              (primera.Length > 0 ? "; primera diferencia en " + primera : "") + (muestra.Length > 0 ? $" (p. ej. {muestra})" : ""));
        return $"contadores_guid_iguales={iguales}/{emparejados}";
    }

    /// <summary>Lo que salio de la ultima <see cref="CompararRegistros"/> (para el resumen del modo manual).</summary>
    private sealed record RegistrosComparados(bool VictoriaP, bool VictoriaQ, int TiradasIguales, int TiradasComparadas, int TiradasP, int TiradasQ,
        int SucesosIguales, int SucesosComparados, int SucesosP, int SucesosQ);

    private static RegistrosComparados? _registrosComparados;

    /// <summary>(b) y (d) por los registros de los dos juegos: desde la ULTIMA carga de campana de cada uno (el proceso
    /// que quedo tras la ultima ronda), las tiradas de azar y los sucesos de juego tienen que ser los mismos, uno a uno;
    /// y los dos dicen «Monsters defeated!».</summary>
    private static void CompararRegistros(string lab, string pasada, Demonio ana, Demonio beto)
    {
        var porJuego = new Dictionary<string, (List<string> Tiradas, List<string> Sucesos, bool Victoria)>();
        foreach (var (d, n) in new[] { (ana, "P"), (beto, "Q") })
        {
            string ruta = Path.Combine(lab, "raices", n, "app.log");
            if (!File.Exists(ruta)) { Fallo("no existe " + ruta); return; }
            string copia = Path.Combine(pasada, $"app-{n}.log");
            File.Copy(ruta, copia, true);
            // Los registros de los procesos anteriores de esta pasada (el lanzador los aparta como app-<fecha>-ddcoop.log).
            foreach (string viejo in Directory.GetFiles(Path.Combine(lab, "raices", n), "app-*-ddcoop.log").Where(f => File.GetLastWriteTime(f) > DateTime.Now.AddHours(-1)).OrderBy(f => f).TakeLast(4))
                File.Copy(viejo, Path.Combine(pasada, $"app-{n}-anterior-{Path.GetFileName(viejo)}"), true);
            var sucesos = RegistroDelJuego.AnalizarFichero(copia);
            int carga = sucesos.FindLastIndex(s => s.Linea.Contains("as_load_campaign", StringComparison.Ordinal));
            var desde = sucesos.Skip(Math.Max(0, carga)).ToList();
            // El juego pone su PID en las tiradas («PID: 1234 Name: ...») y al final de los cambios de estado («). 1234»).
            // y de las muertes («death start 1234»): se quita tambien el numero final si es un PID de ESE juego.
            var pids = d.PidsAnteriores.Append(d.PidJuego).Select(x => x.ToString(CultureInfo.InvariantCulture)).ToHashSet();
            string SinPid(string linea)
            {
                linea = Regex.Replace(Regex.Replace(linea, @"^\[[^\]]*\] \[[^\]]*\] \[[^\]]*\] ", ""), @"PID: \d+ ", "");
                var final = Regex.Match(linea, @"[ .]+(\d+)\s*$");
                return final.Success && pids.Contains(final.Groups[1].Value) ? linea[..final.Index] : linea;
            }
            // Tras cargar, cada juego monta el combate guardado con SU `Rules` (aun sin sellar: se sella al aplicar la
            // primera accion): se compara desde la primera accion aplicada en ESTE proceso (primer paso de la eleccion
            // a la ejecucion o al fin del turno).
            int primera = desde.FindIndex(s => s.Tipo == TipoSuceso.CambioEstadoCombate && (s["a"] == "bs_turn_wait_to_do_skill"
                || (s["a"] == "bs_after_turn" && s["de"].StartsWith("bs_turn_select", StringComparison.Ordinal))));
            var delCombate = primera < 0 ? new List<Suceso>() : desde.Skip(primera).ToList();
            porJuego[n] = (delCombate.Where(s => s.EsTiradaDeAzar).Select(s => SinPid(s.Linea)).ToList(),
                delCombate.Where(s => s.EsSucesoDeJuego || s.Tipo is TipoSuceso.MuerteActor or TipoSuceso.MonstruosDerrotados or TipoSuceso.Botin).Select(s => SinPid(s.Linea)).Where(l => !l.Contains("RERANK-POS") || true).ToList(),
                desde.Any(s => s.Tipo == TipoSuceso.MonstruosDerrotados));
        }

        var p = porJuego["P"];
        var q = porJuego["Q"];
        Comprobar(p.Victoria && q.Victoria, "(d) VICTORIA en los dos juegos: los dos registros dicen «Monsters defeated!»");
        // Tras la carga, cada juego REPITE el arranque del combate guardado con su propio `Rules` (aun sin sellar): lo
        // que tiene que coincidir es lo de DESPUES del sellado, es decir, desde la primera accion ordenada. Se compara
        // la cola comun: las ultimas N tiradas y sucesos, con N = las del que menos tenga.
        static (int Iguales, int Total, string Primera) Cola(List<string> a, List<string> b)
        {
            int n = Math.Min(a.Count, b.Count), iguales = 0;
            string primera = "";
            for (int i = 1; i <= n; i++)
            {
                if (a[^i] == b[^i]) iguales++;
                else if (primera.Length == 0) primera = $"a {i} del final: P «{a[^i]}» / Q «{b[^i]}»";
            }

            return (iguales, n, primera);
        }

        // El curX de RERANK-POS es de la animacion (depende del reloj): se compara sin el.
        static List<string> SinAnimacion(List<string> l) => l.Select(x => Regex.Replace(x, @" curX=[\d.]+ -> targetX=[\d.]+", "")).ToList();
        var t = Cola(p.Tiradas, q.Tiradas);
        var s = Cola(SinAnimacion(p.Sucesos), SinAnimacion(q.Sucesos));
        _registrosComparados = new RegistrosComparados(p.Victoria, q.Victoria, t.Iguales, t.Total, p.Tiradas.Count, q.Tiradas.Count, s.Iguales, s.Total, p.Sucesos.Count, q.Sucesos.Count);
        Comprobar(t.Total > 0 && t.Iguales == t.Total && p.Tiradas.Count == q.Tiradas.Count, $"(b) TIRADAS de azar del registro (desde la primera accion aplicada tras la ultima carga hasta el final): {t.Iguales} de {t.Total} identicas una a una (P {p.Tiradas.Count}, Q {q.Tiradas.Count}){(t.Primera.Length > 0 ? "; primera distinta " + t.Primera : "")}");
        Comprobar(s.Total > 0 && s.Iguales == s.Total && p.Sucesos.Count == q.Sucesos.Count, $"(b) SUCESOS de juego del registro (estados, actores, aciertos, muertes, botin): {s.Iguales} de {s.Total} identicos uno a uno (P {p.Sucesos.Count}, Q {q.Sucesos.Count}){(s.Primera.Length > 0 ? "; primero distinto " + s.Primera : "")}");
    }
}
