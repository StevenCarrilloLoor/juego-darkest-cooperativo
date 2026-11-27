using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using DDCoop.App.Logica;
using DDCoop.Juego;

namespace DDCoop.E2ePaquete;

/// <summary>
/// CONDUCTOR DE e2e_paquete (paquete A5p): UNA PASADA del ensayo del AMIGO en este PC.
///   Antes: el Instalar.bat DEL PAQUETE descomprimido prepara la raiz F y el perfil F del laboratorio desde la instalacion
///   real (solo la lee) y deja la App del paquete configurada (app\datos\app.json).
///   Ana  (anfitriona, J1, LIDER) = la App de SRC sin ventana (este proceso) + su demonio + el juego P, que ABRE SU APP;
///   Beto (unirse,     J2)        = la App DEL PAQUETE sin ventana (otro proceso: herramientas\e2e_paquete\Beto, que carga
///                                  la logica, el demonio, el agente y las plantillas de app\ del paquete, sin configurar
///                                  nada de eso) + el juego F, que abre SU App; le llega la campana de Ana por trasplante.
/// La mision es la de e2e_h5b (P con `herramientas\e2e_h4\estados\ruinas-casi-completa`): reparto BG3, testigo J1, `ir rooF`,
/// escombros (con la desincronizacion provocada en el juego de Beto), combate de sala jugado por cada duenio EN SU JUEGO,
/// botin, fin, pueblo. Comprueba lo de e2e_h5b y ademas: (p) el instalador y la App del paquete; (n) que el indicador y la
/// Actividad de CADA App no llevan ningun codigo interno y nombran habilidades y enemigos con los textos DEL JUEGO
/// (comparados con una lectura aparte de sus ficheros de idioma); (r) que el rango de cada heroe que ve cada App es el del
/// combate de verdad (orden «actores» del juego).
/// Uso: e2e_paquete_conductor --proyecto &lt;Cooperativo DD1&gt; --laboratorio &lt;Darkest Laboratorio&gt; --pasada &lt;carpeta&gt;
///      --agente &lt;DDCoop.Agente.dll para Ana&gt; --paquete &lt;carpeta DDCoop-para-amigos-*&gt; --beto &lt;e2e_paquete_beto.exe&gt;
///      [--fallo derivar|ninguno] [--en-orden N] [--espera-minutos M] [--estado &lt;carpeta&gt;] [--ruta rooC,rooF]
/// Sale con 0 si todo cuadra; 1 si algo falla; 3 si no se pudo ni empezar. No mata nada.
/// </summary>
internal static class Programa
{
    private const string HuellaReal = "e3886ab2bee39fbb420589b184a5e89fe8c19f5901717e7115b2a12618a50b70";
    private const string Semilla = "12345";
    private const string Ventana = "6000,200";
    private static readonly List<string> Fallos = new();
    private static readonly object Candado = new();
    private static StreamWriter? _copia;
    private static string _lab = "";

    private static void Decir(string texto)
    {
        lock (Candado)
        {
            Console.WriteLine(texto);
            _copia?.WriteLine(texto);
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
    // Un LADO: la App de un jugador (sin ventana) con su demonio y el juego que abre su demonio. Ana es local (la App de
    // src en este proceso); Beto es remoto (la App del paquete en otro proceso).
    // =================================================================================================================
    private abstract class Lado : IDisposable
    {
        protected readonly object CandadoDelLado = new();
        private Jugador? _jugador;

        protected Lado(string nombre, string instancia)
        {
            Nombre = nombre;
            Instancia = instancia;
        }

        public string Nombre { get; }
        public string Instancia { get; }
        public List<int> Pids { get; } = new();
        public List<string> Indicadores { get; } = new();
        public List<EstadoDelJuego> EstadosDelJuego { get; } = new();

        public int PidJuego
        {
            get { lock (CandadoDelLado) return Pids.Count > 0 ? Pids[^1] : 0; }
        }

        public abstract VistaDeLaSala Vista { get; }
        public abstract int Cuantas { get; }
        public abstract IReadOnlyList<string> LineasDesde(int desde);
        public List<string> Lineas => LineasDesde(0).ToList();
        public abstract bool EnMarcha { get; }
        public abstract (bool Hecha, string Detalle) Enviar(string orden);
        public abstract bool Salir(TimeSpan plazo);
        public abstract string RegistroDelDemonio { get; }

        protected void AnotarIndicador(string indicador)
        {
            lock (CandadoDelLado)
                if (Indicadores.Count == 0 || Indicadores[^1] != indicador) Indicadores.Add(indicador);
        }

        protected void AnotarEstado(EstadoDelJuego estado)
        {
            lock (CandadoDelLado)
                if (EstadosDelJuego.Count == 0 || EstadosDelJuego[^1] != estado) EstadosDelJuego.Add(estado);
        }

        /// <summary>El demonio de esta App ha abierto (o reabierto) su juego: ficha para `lab.py` (asi `lab.py estado` lo ve)
        /// y un jugador nuevo para ese proceso.</summary>
        protected void NuevoJuego(int pid)
        {
            lock (CandadoDelLado)
            {
                Pids.Add(pid);
                _jugador?.Dispose();
                _jugador = null;
            }

            var xy = Ventana.Split(',');
            var ficha = new Dictionary<string, object>
            {
                ["pid"] = pid, ["exe"] = Path.Combine(_lab, "raices", Instancia, "_windowsnosteam", "win64", "Darkest.exe"),
                ["args"] = new[] { "-randomseed", Semilla, "-skipfeflowintro", "-enet_mp", "-window_pos", xy[0], xy[1] },
                ["lanzada_utc"] = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture), ["usuario"] = Path.Combine(_lab, "usuarios", Instancia),
                ["huella_real_al_lanzar"] = HuellaReal, ["lanzada_por"] = $"e2e_paquete ({Nombre}: {(this is LadoRemoto ? "App DEL PAQUETE" : "App de src")} -> DDCoop.Demonio)",
            };
            try
            {
                File.WriteAllText(Path.Combine(_lab, "raices", Instancia, "instancia.json"), JsonSerializer.Serialize(ficha), new UTF8Encoding(false));
            }
            catch (IOException)
            {
                // La ficha es para lab.py: si no se puede escribir ahora, el juego sigue.
            }
        }

        public Jugador DarJugador()
        {
            lock (CandadoDelLado)
            {
                var pid = Pids.Count > 0 ? Pids[^1] : throw new Abortar($"{Nombre} no tiene juego.");
                if (_jugador is { } j && j.Pid == (uint)pid) return j;
                _jugador?.Dispose();
                return _jugador = new Jugador((uint)pid);
            }
        }

        public (Match M, int I, DateTime Hora)? Esperar(string patron, int desde = 0, int plazoS = 180, string fatal = "", bool callado = false)
        {
            var re = new Regex(patron);
            var reFatal = fatal.Length > 0 ? new Regex(fatal) : null;
            var reloj = Stopwatch.StartNew();
            var i = desde;
            while (true)
            {
                foreach (var linea in LineasDesde(i))
                {
                    var m = re.Match(linea);
                    if (m.Success) return (m, i, DateTime.Now);
                    if (reFatal is not null && reFatal.IsMatch(linea))
                    {
                        if (!callado) Fallo($"{Nombre}: en vez de /{patron}/ salio: {linea}");
                        return null;
                    }

                    i++;
                }

                if (reloj.Elapsed.TotalSeconds > plazoS || (!EnMarcha && LineasDesde(i).Count == 0 && reloj.Elapsed.TotalSeconds > 2))
                {
                    if (!callado) Fallo($"{Nombre}: no salio /{patron}/ en {plazoS} s");
                    return null;
                }

                Thread.Sleep(25);
            }
        }

        public (Match M, int I, DateTime Hora)? Orden(string orden, string patron, int plazoS = 60, bool callado = false)
        {
            var desde = Cuantas;
            var (hecha, detalle) = Enviar(orden);
            if (!hecha)
            {
                if (!callado) Fallo($"{Nombre}: la App no dio la orden «{orden}»: {detalle}");
                return null;
            }

            var palabra = Regex.Escape(orden.Split(' ')[0]);
            return Esperar(patron, desde, plazoS, $"^EVT (JUEGO_ORDEN_FALLIDA|ORDEN_FALLIDA) orden=\"?{palabra}\\b|^EVT ORDEN_DESCONOCIDA ", callado);
        }

        public Dictionary<string, string> Pares(string orden, string codigo)
        {
            var r = Orden(orden, "^EVT " + codigo + " ?(.*)$", 30, callado: true);
            var t = new Dictionary<string, string>(StringComparer.Ordinal);
            if (r is null) return t;
            foreach (var par in r.Value.M.Groups[1].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var corte = par.IndexOf('=');
                if (corte > 0) t[par[..corte]] = par[(corte + 1)..];
            }

            return t;
        }

        public virtual void Dispose()
        {
            lock (CandadoDelLado)
            {
                _jugador?.Dispose();
                _jugador = null;
            }
        }
    }

    /// <summary>ANA: la App de src (DDCoop.App.Logica de la solucion) en este mismo proceso, como en e2e_h5b.</summary>
    private sealed class LadoLocal : Lado
    {
        public LadoLocal(string nombre, string instancia, string carpeta, string demonio) : base(nombre, instancia)
        {
            App = new AppCooperativa(new CarpetasDeLaApp(carpeta), demonio, Path.GetDirectoryName(demonio)) { VidaMaximaDeDemonios = 5400 };
            App.Sesion.AlEvento += (l, _) =>
            {
                if (l.Codigo is "JUEGO_LANZADO" or "JUEGO_RELANZADO" && l.Entero("pid") > 0) NuevoJuego(l.Entero("pid"));
            };
            App.Sesion.AlCambiar += v =>
            {
                AnotarIndicador(v.Indicador);
                AnotarEstado(v.JuegoReal);
            };
        }

        public AppCooperativa App { get; }
        public override VistaDeLaSala Vista => App.Sesion.Vista;
        public override int Cuantas => App.Sesion.NumeroDeLineas;
        public override IReadOnlyList<string> LineasDesde(int desde) => App.Sesion.Lineas(desde);
        public override bool EnMarcha => App.Sesion.EnMarcha;
        public override string RegistroDelDemonio => Path.Combine(App.Carpetas.Demonio, "demonio.log");

        public override (bool Hecha, string Detalle) Enviar(string orden)
        {
            var r = App.Sesion.Enviar(orden);
            return (r.Hecha, r.Detalle);
        }

        public override bool Salir(TimeSpan plazo) => App.SalirAsync(plazo).GetAwaiter().GetResult();

        public override void Dispose()
        {
            base.Dispose();
            App.Dispose();
        }
    }

    /// <summary>BETO: la App DEL PAQUETE en otro proceso (herramientas\e2e_paquete\Beto). Sus lineas EVT, su indicador y su
    /// estado del juego llegan por la salida de ese proceso; las ordenes van por su entrada.</summary>
    private sealed class LadoRemoto : Lado
    {
        private readonly Process _proceso;
        private readonly List<string> _lineas = new();
        private readonly Dictionary<int, TaskCompletionSource<(bool, string)>> _respuestas = new();
        private readonly StreamWriter _evidencia;
        private readonly TaskCompletionSource<string> _lista = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _siguiente;
        private volatile bool _enMarcha;

        public LadoRemoto(string nombre, string instancia, string exe, string appDelPaquete, string evidencia) : base(nombre, instancia)
        {
            _evidencia = new StreamWriter(evidencia, false, new UTF8Encoding(false)) { AutoFlush = true };
            var info = new ProcessStartInfo(exe)
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8, StandardInputEncoding = new UTF8Encoding(false),
            };
            info.ArgumentList.Add("--app");
            info.ArgumentList.Add(appDelPaquete);
            _proceso = Process.Start(info) ?? throw new Abortar("no arranco el proceso de la App del paquete");
            Pid = _proceso.Id;
            new Thread(Leer) { IsBackground = true, Name = "beto-salida" }.Start();
            new Thread(() =>
            {
                string? l;
                while ((l = _proceso.StandardError.ReadLine()) is not null) lock (_evidencia) _evidencia.WriteLine("!! " + l);
            }) { IsBackground = true, Name = "beto-errores" }.Start();
            if (!_lista.Task.Wait(TimeSpan.FromSeconds(60))) throw new Abortar("la App del paquete no contesto en 60 s");
            if (!_lista.Task.Result.StartsWith("lista", StringComparison.Ordinal)) throw new Abortar("la App del paquete se nego: " + _lista.Task.Result);
            var (ok, datos) = Pedir("info");
            if (!ok) throw new Abortar("info: " + datos);
            Info = JsonDocument.Parse(datos).RootElement.Clone();
        }

        public int Pid { get; }
        public JsonElement Info { get; }

        private void Leer()
        {
            string? l;
            while ((l = _proceso.StandardOutput.ReadLine()) is not null)
            {
                lock (_evidencia) _evidencia.WriteLine(l);
                if (l.Length < 2) continue;
                var resto = l[2..];
                switch (l[0])
                {
                    case 'L':
                        lock (CandadoDelLado) _lineas.Add(resto);
                        var e = LineaEvt.Leer(resto);
                        if (e is not null && e.Codigo is "JUEGO_LANZADO" or "JUEGO_RELANZADO" && e.Entero("pid") > 0) NuevoJuego(e.Entero("pid"));
                        break;
                    case 'I':
                        AnotarIndicador(resto);
                        break;
                    case 'J':
                        if (Enum.TryParse<EstadoDelJuego>(resto, out var estado)) AnotarEstado(estado);
                        break;
                    case 'M':
                        _enMarcha = resto == "si";
                        break;
                    case 'X':
                        _lista.TrySetResult(resto);
                        break;
                    case 'R':
                        var p = resto.Split(' ', 3);
                        if (p.Length >= 2 && int.TryParse(p[0], out var id))
                        {
                            TaskCompletionSource<(bool, string)>? t;
                            lock (_respuestas) _respuestas.Remove(id, out t);
                            if (id == 0) _lista.TrySetResult("no " + (p.Length > 2 ? p[2] : ""));
                            t?.TrySetResult((p[1] == "ok", p.Length > 2 ? p[2] : ""));
                        }

                        break;
                }
            }

            _enMarcha = false;
            _lista.TrySetResult("no: el proceso de la App del paquete termino");
            lock (_respuestas)
            {
                foreach (var t in _respuestas.Values) t.TrySetResult((false, "el proceso de la App del paquete termino"));
                _respuestas.Clear();
            }
        }

        public (bool Ok, string Respuesta) Pedir(string orden, string resto = "", int plazoS = 120)
        {
            var t = new TaskCompletionSource<(bool, string)>(TaskCreationOptions.RunContinuationsAsynchronously);
            int id;
            lock (_respuestas)
            {
                id = ++_siguiente;
                _respuestas[id] = t;
            }

            try
            {
                lock (_proceso)
                {
                    _proceso.StandardInput.WriteLine(resto.Length > 0 ? $"{id} {orden} {resto}" : $"{id} {orden}");
                    _proceso.StandardInput.Flush();
                }
            }
            catch (IOException ex)
            {
                return (false, "no se pudo escribir a la App del paquete: " + ex.Message);
            }

            return t.Task.Wait(TimeSpan.FromSeconds(plazoS)) ? t.Task.Result : (false, $"sin respuesta en {plazoS} s a «{orden}»");
        }

        public override VistaDeLaSala Vista
        {
            get
            {
                var (ok, json) = Pedir("vista");
                return ok ? JsonSerializer.Deserialize<VistaDeLaSala>(json) ?? VistaDeLaSala.Inicial : VistaDeLaSala.Inicial;
            }
        }

        public override int Cuantas
        {
            get { lock (CandadoDelLado) return _lineas.Count; }
        }

        public override IReadOnlyList<string> LineasDesde(int desde)
        {
            lock (CandadoDelLado) return desde >= _lineas.Count ? [] : _lineas.GetRange(desde, _lineas.Count - desde).ToArray();
        }

        public override bool EnMarcha => _enMarcha;
        public override string RegistroDelDemonio => Info.GetProperty("DemonioLog").GetString() ?? "";

        public override (bool Hecha, string Detalle) Enviar(string orden) => Pedir("orden", orden, 30);

        public override bool Salir(TimeSpan plazo) =>
            Pedir("salir", plazo.TotalSeconds.ToString("0", CultureInfo.InvariantCulture), (int)plazo.TotalSeconds + 60).Ok;

        public override void Dispose()
        {
            base.Dispose();
            if (!_proceso.HasExited)
            {
                Pedir("fin", "", 30);
                try
                {
                    _proceso.StandardInput.Close();
                }
                catch (IOException)
                {
                }

                if (!_proceso.WaitForExit(30000)) Fallo($"el proceso de la App del paquete (pid {Pid}) no termino en 30 s (se deja: nunca se mata)");
            }

            lock (_evidencia) _evidencia.Dispose();
        }
    }

    // =================================================================================================================
    // El «jugador»: SOLO eventos de fuera (hilo remoto a SDL_PushEvent), como un raton y un teclado de verdad
    // =================================================================================================================
    private sealed class Jugador : IDisposable
    {
        private readonly CanalPorHiloRemoto _canal;
        private readonly EmisorSdl _emisor;

        public Jugador(uint pid)
        {
            Pid = pid;
            _canal = new CanalPorHiloRemoto(pid);
            _emisor = new EmisorSdl(_canal);
        }

        public uint Pid { get; }

        public void Tecla(string nombre)
        {
            _emisor.Pulsar(nombre);
            Thread.Sleep(120);
        }

        public void Clic(int x, int y)
        {
            _emisor.Clic(x, y);
            Thread.Sleep(180);
        }

        public void Dispose() => _canal.Dispose();
    }

    // =================================================================================================================
    // El laboratorio: solo se le pregunta (lab.py)
    // =================================================================================================================
    private static string Lab(params string[] argumentos)
    {
        var info = new ProcessStartInfo("python") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = _lab, StandardOutputEncoding = Encoding.UTF8 };
        info.Environment["PYTHONDONTWRITEBYTECODE"] = "1";
        info.ArgumentList.Add("-B");
        foreach (var a in argumentos) info.ArgumentList.Add(a);
        using var p = Process.Start(info)!;
        var salida = p.StandardOutput.ReadToEnd();
        p.StandardError.ReadToEnd();
        p.WaitForExit();
        return salida.Trim();
    }

    private static JsonElement? LabJson(params string[] argumentos)
    {
        for (var intento = 0; intento < 3; intento++)
        {
            var texto = Lab(new[] { Path.Combine(_lab, "lab.py") }.Concat(argumentos).ToArray());
            try
            {
                return JsonDocument.Parse(texto).RootElement.Clone();
            }
            catch (JsonException)
            {
                Decir($"    lab.py {string.Join(' ', argumentos)} no dio JSON («{(texto.Length > 120 ? texto[..120] : texto)}»): se repite en 20 s");
                Thread.Sleep(20000);
            }
        }

        return null;
    }

    private static string[] Vivas()
    {
        var e = LabJson("estado");
        if (e is null) throw new Abortar("lab.py estado no contesta");
        return e.Value.EnumerateArray().Where(f => f.GetProperty("viva").GetBoolean()).Select(f => f.GetProperty("raiz").GetString() ?? "?").ToArray();
    }

    /// <summary>Antes de lanzar: `lab.py memoria` y `lab.py estado`; si hay otra instancia viva, esperar y mirar cada 2 min.</summary>
    private static bool EsperarSitio(string paraQuien, string[] permitidas, int minutos)
    {
        var limite = DateTime.Now.AddMinutes(minutos);
        while (true)
        {
            var m = LabJson("memoria");
            if (m is null)
            {
                Fallo("lab.py memoria no contesta");
                return false;
            }

            double libre = m.Value.GetProperty("disponible_mb").GetDouble(), compromiso = m.Value.GetProperty("compromiso_pct").GetDouble();
            var vivas = Vivas();
            var ajenas = vivas.Except(permitidas).ToArray();
            var ok = ajenas.Length == 0 && vivas.Length < 2 && m.Value.GetProperty("puedo_lanzar").GetBoolean() && libre >= 3000;
            if (ok)
            {
                Bien($"sitio para el juego de {paraQuien}: {libre:0} MB disponibles, compromiso {compromiso:0.0} %, vivas: [{string.Join(", ", vivas)}]");
                return true;
            }

            if (DateTime.Now > limite)
            {
                Fallo($"sin sitio para el juego de {paraQuien} tras {minutos} min ({libre:0} MB, {compromiso:0.0} %, vivas: {string.Join(", ", vivas)})");
                return false;
            }

            Decir($"    no hay sitio para el juego de {paraQuien} ({libre:0} MB, {compromiso:0.0} %, vivas: [{string.Join(", ", vivas)}]): vuelvo a mirar en 2 minutos");
            Thread.Sleep(TimeSpan.FromMinutes(2));
        }
    }

    // =================================================================================================================
    // Los jugadores: la politica de combate (la de e2e_h3/e2e_h5b)
    // =================================================================================================================
    private sealed record Actor(int Guid, string Clase, bool EsHeroe, int Rango)
    {
        public bool Cadaver => Clase.StartsWith("corpse", StringComparison.Ordinal);
    }

    private sealed record Jugada(string Que, int Ranura, string Zona, string Porque)
    {
        public bool EsPasar => Zona == "pasar";
    }

    private static List<Actor> LeerActores(string texto) =>
        texto.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(t => t.Split(':')).Where(p => p.Length == 4)
            .Select(p => new Actor(int.Parse(p[0], CultureInfo.InvariantCulture), p[1], p[2] == "heroe", int.Parse(p[3], CultureInfo.InvariantCulture))).ToList();

    private static List<Jugada> Opciones(Actor heroe, List<Actor> actores, int veces)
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
                if (veces == 0 && heroe.Rango <= 2) lista.Add(new Jugada("bulwark_of_faith", 4, "h" + heroe.Rango, "sobre UNO MISMO"));
                Atacar(1, "smite", [1, 2], [1, 2]);
                Atacar(3, "stunning_blow", [1, 2], [1, 2]);
                break;
            case "highwayman":
                Atacar(1, "opened_vein", [1, 2, 3], [1, 2]);
                Atacar(2, "pistol_shot", [2, 3, 4], [2, 3, 4]);
                break;
            case "plague_doctor":
                Atacar(3, "incision", [1, 2, 3], [1, 2]);
                Atacar(4, "disorienting_blast", [2, 3, 4], [2, 3, 4]);
                break;
            case "vestal":
                if (veces == 0 && heroe.Rango >= 3 && actores.FirstOrDefault(a => a.EsHeroe && a.Rango == 1) is { } primero)
                    lista.Add(new Jugada("divine_grace", 2, "h" + primero.Rango, $"CURA sobre un aliado ({primero.Clase})"));
                Atacar(1, "judgement", [3, 4], [1, 2, 3, 4]);
                Atacar(4, "gods_hand", [1, 2], [1, 2, 3]);
                break;
        }

        lista.Add(new Jugada("pasar", 0, "pasar", "no llega a nadie: PASAR"));
        return lista;
    }

    // =================================================================================================================
    // La lider: que decide en cada punto (rooC -> rooF, escombros, combate, botin, FIN)
    // =================================================================================================================
    private sealed class Plan
    {
        public string[] Ruta { get; set; } = ["rooC", "rooF"];
        public string Destino { get; set; } = "";
    }

    private static string? DecidirLider(string punto, string detalle, Plan plan)
    {
        switch (punto)
        {
            case "CuriosidadPendiente": return "curio aqui mano";
            case "BotinPendiente": return "botin coger";
            case "ObstaculoPendiente": return "obstaculo pala";
            case "HambrePendiente": return "hambre comer";
            case "TrampaPendiente": return "trampa desarmar";
            case "DescansoDeCampamento": return "descanso";
            case "Reposo" or "FinDeCombate":
                break;
            default:
                return null;
        }

        if (detalle.Contains("botin abierto", StringComparison.Ordinal)) return "botin coger";
        if (detalle.Contains("mision completada", StringComparison.Ordinal)) return "fin";
        if (detalle.Contains("pergamino de curiosidad", StringComparison.Ordinal)) return "curio aqui mano";
        if (detalle.Contains("escombros", StringComparison.Ordinal)) return "obstaculo pala";
        if (detalle.Contains("hambre", StringComparison.Ordinal)) return "hambre comer";
        var zona = Regex.Match(detalle, @"\b(roo\w|co[A-Za-z]\w*)").Groups[1].Value;
        if (zona.StartsWith("co", StringComparison.Ordinal)) return plan.Destino.Length > 0 ? "ir " + plan.Destino : null;
        var i = Array.IndexOf(plan.Ruta, zona);
        if (i < 0) return null;
        if (i == plan.Ruta.Length - 1) return "retirar";
        plan.Destino = plan.Ruta[i + 1];
        return "ir " + plan.Destino;
    }

    private static ResultadoDeOrden DarOrdenPorLaApp(LadoLocal lider, string punto, string orden)
    {
        var palabras = orden.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        foreach (var o in OrdenesDelLider.Para(punto))
        {
            var plantilla = o.Plantilla.StartsWith("intento ", StringComparison.Ordinal) ? o.Plantilla["intento ".Length..] : o.Plantilla;
            if (!o.NecesitaDato)
            {
                if (plantilla == orden) return lider.App.Sesion.DarOrdenDeLider(o, null);
                continue;
            }

            var trozos = plantilla.Split(' ');
            if (trozos.Length != palabras.Length) continue;
            string? dato = null;
            var casa = true;
            for (var k = 0; k < trozos.Length && casa; k++)
            {
                if (trozos[k] == "{0}") dato = palabras[k];
                else casa = trozos[k] == palabras[k];
            }

            if (casa && dato is not null) return lider.App.Sesion.DarOrdenDeLider(o, dato);
        }

        return ResultadoDeOrden.No($"la App no ofrece «{orden}» en el punto {punto} (opciones: {string.Join(" | ", OrdenesDelLider.Para(punto).Select(o => o.Plantilla))})");
    }

    // =================================================================================================================
    // Una lectura APARTE de los ficheros de idioma del juego (otra implementacion que NombresDelJuego): para comprobar que
    // la App nombra con los textos del juego.
    // =================================================================================================================
    private sealed class TextosDelJuego
    {
        private readonly Dictionary<string, string> _idioma = new(StringComparer.Ordinal), _ingles = new(StringComparer.Ordinal);

        public TextosDelJuego(string carpetaDelJuego, string idioma)
        {
            foreach (var f in new[] { "heroes.string_table.xml", "miscellaneous.string_table.xml" })
            {
                var texto = File.ReadAllText(Path.Combine(carpetaDelJuego, "localization", f));
                foreach (var (id, destino) in new[] { (idioma, _idioma), ("english", _ingles) })
                {
                    var i = texto.IndexOf($"<language id=\"{id}\">", StringComparison.Ordinal);
                    if (i < 0) continue;
                    var j = texto.IndexOf("</language>", i, StringComparison.Ordinal);
                    foreach (Match m in Regex.Matches(texto[i..j], "<entry id=\"([^\"]+)\"><!\\[CDATA\\[(.*?)\\]\\]></entry>"))
                        destino.TryAdd(m.Groups[1].Value, m.Groups[2].Value.Trim());
                }
            }
        }

        public string? Buscar(string clave) => _idioma.GetValueOrDefault(clave) is { Length: > 0 } a ? a : _ingles.GetValueOrDefault(clave);

        public int Cuantos => _idioma.Count;
    }

    // =================================================================================================================
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool SetProcessDPIAware();

    private static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        SetProcessDPIAware();
        var o = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 0; i + 1 < args.Length; i += 2) o[args[i].TrimStart('-')] = args[i + 1];
        if (!o.TryGetValue("proyecto", out var proyecto) || !o.TryGetValue("laboratorio", out var lab) || !o.TryGetValue("pasada", out var pasada)
            || !o.TryGetValue("agente", out var agente) || !o.TryGetValue("paquete", out var paquete) || !o.TryGetValue("beto", out var beto))
        {
            Console.Error.WriteLine("uso: e2e_paquete_conductor --proyecto <..> --laboratorio <..> --pasada <carpeta> --agente <dll de Ana> --paquete <DDCoop-para-amigos-*> --beto <e2e_paquete_beto.exe> [--fallo derivar|ninguno] [--en-orden N] [--espera-minutos M]");
            return 3;
        }

        _lab = lab;
        Directory.CreateDirectory(pasada);
        _copia = new StreamWriter(Path.Combine(pasada, "salida-conductor.txt"), false, new UTF8Encoding(false));
        try
        {
            return Pasada(proyecto, lab, pasada, agente, paquete, beto, o.GetValueOrDefault("fallo", "derivar") != "ninguno",
                int.Parse(o.GetValueOrDefault("en-orden", "2"), CultureInfo.InvariantCulture), int.Parse(o.GetValueOrDefault("espera-minutos", "90"), CultureInfo.InvariantCulture),
                o.GetValueOrDefault("estado", Path.Combine(proyecto, "herramientas", "e2e_h4", "estados", "ruinas-casi-completa")),
                o.GetValueOrDefault("ruta", "rooC,rooF").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        }
        finally
        {
            _copia.Dispose();
        }
    }

    /// <summary>Lo de arriba del todo de la carpeta del juego (nombres, tamanos y fechas; sin recorrer nada): para ver que
    /// el instalador no deja nada dentro.</summary>
    private static string Arriba(string juego) => string.Join("\n", Directory.GetFileSystemEntries(juego).OrderBy(x => x, StringComparer.Ordinal)
        .Select(x => File.Exists(x) ? $"{Path.GetFileName(x)}|{new FileInfo(x).Length}|{File.GetLastWriteTimeUtc(x).Ticks}" : "D " + Path.GetFileName(x)));

    private static int Pasada(string proyecto, string lab, string pasada, string agente, string paquete, string betoExe, bool provocar, int enOrden, int esperaMinutos, string estadoP, string[] ruta)
    {
        var demonio = Path.Combine(proyecto, "src", "DDCoop.Demonio", "bin", "Debug", "net9.0-windows", "DDCoop.Demonio.exe");
        var plantillas = Path.Combine(lab, "plantillas");
        var appDelPaquete = Path.Combine(paquete, "app");
        string perfilP = Path.Combine(lab, "usuarios", "P", "Documents", "Darkest", "profile_0");
        string raizF = Path.Combine(lab, "raices", "F"), usuarioF = Path.Combine(lab, "usuarios", "F");
        string perfilF = Path.Combine(usuarioF, "Documents", "Darkest", "profile_0");
        var numeros = new List<string>();
        Decir($"=== e2e_paquete: el amigo en este PC: Ana con la App de src (P), Beto con la App DEL PAQUETE (F, de su Instalar.bat) ({DateTime.Now:yyyy-MM-dd HH:mm:ss}); fallo provocado: {(provocar ? "derivar rules en la orden de lider " + enOrden : "ninguno")} ===");
        foreach (var f in new[] { demonio, agente, agente[..^4] + ".runtimeconfig.json", Path.Combine(plantillas, "menu.bin"), Path.Combine(lab, "lab.py"), Path.Combine(estadoP, "persist.game.json"),
                     Path.Combine(paquete, "Instalar.bat"), Path.Combine(appDelPaquete, "DDCoop.App.Logica.dll"), betoExe })
            if (!File.Exists(f))
            {
                Decir("RESULTADO: FALLO (no existe " + f + ")");
                return 3;
            }

        var esperado = LeerPartida(lab, estadoP);
        if (esperado is null)
        {
            Decir("RESULTADO: FALLO (estado_partida.py no leyo el estado de partida)");
            return 3;
        }

        Decir($"[0] Partida de inicio ({Path.GetFileName(estadoP)}), segun estado_partida.py del laboratorio: grupo {string.Join(", ", esperado.Grupo.Select(g => $"H{g}={esperado.Nombres[g]} ({esperado.Clases[g]})"))}");
        var juegoReal = LocalizadorDeSteam.Detectar().Carpeta;
        if (juegoReal is null)
        {
            Decir("RESULTADO: FALLO (no encuentro la instalacion real del juego por Steam: el instalador del paquete tampoco)");
            return 3;
        }

        var textos = new TextosDelJuego(Path.Combine(lab, "raices", "P"), "spanish");
        Bien($"lectura aparte de los ficheros de idioma del juego (por la raiz P): {textos.Cuantos} textos en español; p. ej. gods_hand = «{textos.Buscar("combat_skill_name_vestal_gods_hand")}»");

        // --- 1. Preparar P y F (si hay CUALQUIER otra instancia viva, se espera) ---
        Decir("[1] Preparando P (Ana) y, con el Instalar.bat DEL PAQUETE, F (Beto)");
        try
        {
            foreach (var n in Vivas().Where(n => n is "P" or "F"))
            {
                Decir($"    {n} estaba viva de una pasada anterior: cierre normal (lab.py cerrar {n}, WM_CLOSE)");
                Decir("    " + Lab(Path.Combine(lab, "lab.py"), "cerrar", n));
            }

            if (!EsperarSitio("Ana", [], esperaMinutos)) return 3;
        }
        catch (Abortar ex)
        {
            Decir("RESULTADO: FALLO (" + ex.Message + ")");
            return 3;
        }

        Lab(Path.Combine(lab, "lab.py"), "opciones", "P", "combat_pivot_camera=0");
        var sello = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        if (Directory.Exists(perfilP)) Directory.Move(perfilP, Path.Combine(lab, "usuarios", "P", "anteriores", sello + "-e2e_paquete"));
        Directory.CreateDirectory(perfilP);
        foreach (var f in Directory.GetFiles(estadoP)) File.Copy(f, Path.Combine(perfilP, Path.GetFileName(f)));
        Bien($"P: partida de {estadoP} instalada (lo que habia, apartado en usuarios\\P\\anteriores)");
        if (Directory.Exists(perfilF))
        {
            Directory.CreateDirectory(Path.Combine(usuarioF, "anteriores"));
            Directory.Move(perfilF, Path.Combine(usuarioF, "anteriores", sello + "-e2e_paquete"));
            Bien("F: la partida de la pasada anterior, apartada en usuarios\\F\\anteriores (el amigo empieza sin campaña)");
        }

        var huella = LabJson("huella");
        if (!Comprobar(huella is not null && huella.Value.GetProperty("huella").GetString() == HuellaReal && huella.Value.GetProperty("ficheros").GetInt32() == 51,
                $"huella de las partidas REALES antes: {huella?.GetProperty("huella").GetString()} ({huella?.GetProperty("ficheros").GetInt32()} ficheros)"))
        {
            Decir("    LA HUELLA REAL NO ES LA ESPERADA: no se lanza nada.");
            return 3;
        }

        // (p) El Instalar.bat del paquete: el amigo hace doble clic (aqui, con la raiz y el perfil del laboratorio y sin
        // tocar el escritorio del dueno).
        var habiaF = Directory.Exists(raizF);
        var juegoAntes = Arriba(juegoReal);
        var instalar = new ProcessStartInfo("cmd.exe") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8 };
        instalar.Environment["DDCOOP_SIN_PAUSA"] = "1";
        // La linea tal cual (cmd no entiende las comillas escapadas que pondria ArgumentList): cmd /c ""<bat>" args".
        instalar.Arguments = $"/d /c \"\"{Path.Combine(paquete, "Instalar.bat")}\" --raiz \"{raizF}\" --usuario \"{usuarioF}\" --sin-escritorio\"";
        var relojInstalar = Stopwatch.StartNew();
        string salidaInstalar;
        int codigoInstalar;
        using (var p = Process.Start(instalar)!)
        {
            var errores = p.StandardError.ReadToEndAsync();
            salidaInstalar = p.StandardOutput.ReadToEnd() + errores.GetAwaiter().GetResult();
            p.WaitForExit();
            codigoInstalar = p.ExitCode;
        }

        File.WriteAllText(Path.Combine(pasada, "instalar.txt"), salidaInstalar, new UTF8Encoding(false));
        Comprobar(codigoInstalar == 0 && salidaInstalar.Contains("LISTO", StringComparison.Ordinal),
            $"(p) el Instalar.bat del paquete termina BIEN en {relojInstalar.Elapsed.TotalSeconds:0.0} s (codigo {codigoInstalar}; su salida en instalar.txt){(habiaF ? "; F ya existia de una pasada anterior: se deja como esta" : "; F creada ahora")}");
        Comprobar(salidaInstalar.Contains(".NET Desktop Runtime 9", StringComparison.Ordinal) && salidaInstalar.Contains(juegoReal, StringComparison.OrdinalIgnoreCase),
            "(p) el instalador dice en llano que encontro el runtime de .NET 9 de escritorio y el juego (por Steam, solo lectura)");
        Comprobar(Arriba(juegoReal) == juegoAntes, $"(p) la carpeta del juego no cambia (lo de arriba del todo, {Directory.GetFileSystemEntries(juegoReal).Length} entradas): el instalador no deja nada dentro");
        var exeF = Path.Combine(raizF, Instalacion.SubEjecutable);
        Comprobar(File.Exists(exeF) && Instalacion.Sha256(exeF) == Instalacion.Sha256(Path.Combine(juegoReal, Instalacion.SubEjecutable))
                  && new DirectoryInfo(Path.Combine(raizF, "localization")).Attributes.HasFlag(FileAttributes.ReparsePoint) && Directory.Exists(Path.Combine(raizF, "mods"))
                  && Directory.GetFileSystemEntries(Path.Combine(raizF, "mods")).Length == 0,
            "(p) raiz F: COPIA del ejecutable sin Steam (mismo SHA-256 que el del juego), datos ENLAZADOS (localization es un enlace) y mods vacio");
        var opcionesF = Path.Combine(usuarioF, "Documents", "Darkest", "persist.options.json");
        Comprobar(File.Exists(opcionesF) && OpcionesDelCooperativo.QueNoCuadra(opcionesF).Count == 0 && Directory.Exists(perfilF),
            "(p) perfil F: español, 1280x720, en ventana y camara fija (lo que necesitan las plantillas), con su ranura cooperativa vacia");
        var configF = ConfiguracionDeLaApp.Cargar(Path.Combine(appDelPaquete, "datos", "app.json"));
        Comprobar(configF.Juego == JuegoDeLaSala.Real && Igual(configF.RaizEspejo, raizF) && Igual(configF.UsuarioDelJuego, usuarioF) && configF.Plantillas == "" && configF.AgenteDll == "",
            $"(p) la App del paquete queda configurada para el juego real con F, SIN rutas de plantillas ni de agente (las busca junto a ella): {Path.Combine(appDelPaquete, "datos", "app.json")}");
        if (codigoInstalar != 0)
        {
            Decir("RESULTADO: FALLO (el instalador del paquete no termino bien: no se lanza nada)");
            return 1;
        }

        LadoLocal? ana = null;
        LadoRemoto? beto = null;
        var empezo = false;
        var cerrada = false;
        var provocado = false;
        var reparado = false;
        var reparacionS = -1.0;
        var relojTotal = Stopwatch.StartNew();
        var plan = new Plan { Ruta = ruta };
        var ordenes = new List<string>();
        var ordenesDeLider = 0;
        var acciones = 0;
        var claseDeMonstruo = new Dictionary<int, Dictionary<int, string>>();   // turno -> (numero del enemigo -> su clase EN ESE turno)
        var rangos = new List<string>();
        (Rectangle? Area, Point? Sitio) superAna = (null, null), superBeto = (null, null);
        try
        {
            // --- 2. Ana: su App (la de src) prepara el juego real y su demonio lo abre ---
            Decir("[2] Ana (anfitriona, J1, LIDER), con la App de SRC: comprueba el juego real y CREA la partida; su demonio abre P y entra en la campana");
            ana = new LadoLocal("Ana", "P", Path.Combine(pasada, "ana"), demonio);
            Configurar(ana, "Ana", lab, plantillas, agente);
            var prep = ana.App.ComprobarJuego();
            Comprobar(prep.Listo, $"la App de Ana ve el juego real LISTO antes de abrirlo: {prep.Resumen}");
            empezo = true;
            var creada = ana.App.Crear("127.0.0.1", 0);
            if (!Comprobar(creada.Hecha, $"Ana crea la partida desde su App ({(creada.Hecha ? "demonio en marcha" : creada.Detalle)})")) throw new Abortar("Ana no pudo crear la partida.");
            var m = ana.Esperar(@"^EVT JUEGO_LANZADO pid=(\d+) segundos=(\S+) ", 0, 180, "^EVT JUEGO_NO_LANZADO ") ?? throw new Abortar("el juego de Ana no se abrio.");
            Bien($"la App de Ana abrio su juego (su demonio): pid {m.M.Groups[1].Value} en {m.M.Groups[2].Value} s");
            m = ana.Esperar(@"^EVT JUEGO_DENTRO segundos=(\S+) donde=""([^""]*)""", 0, 300, "^EVT JUEGO_NO_LANZADO ") ?? throw new Abortar("el juego de Ana no entro en su campana.");
            Bien($"el juego de Ana esta dentro de su mazmorra en {m.M.Groups[1].Value} s: {m.M.Groups[2].Value}");
            m = ana.Esperar(@"^EVT ESCUCHANDO en=127\.0\.0\.1:(\d+)$", 0, 60) ?? throw new Abortar("Ana no llego a escuchar.");
            Comprobar(ana.Vista.Fase == FaseDeSala.EnSala && ana.Vista.Escuchando.Length > 0, $"la vista de Ana: en la sala, escuchando en {ana.Vista.Escuchando}; indicador «{ana.Vista.Indicador}»");
            _ = ana.Esperar(@"^EVT GRUPO heroes=", 0, 60);

            // --- 3. Beto: la App DEL PAQUETE se une; su demonio (el del paquete) abre F y recibe la partida de Ana ---
            Decir("[3] Beto (unirse, J2), con la App DEL PAQUETE: se une a la de Ana; su demonio abre F y recibe la partida por trasplante");
            if (!EsperarSitio("Beto", ["P"], esperaMinutos)) throw new Abortar("sin sitio para el juego de Beto");
            beto = new LadoRemoto("Beto", "F", betoExe, appDelPaquete, Path.Combine(pasada, "salida-proceso-Beto.txt"));
            var info = beto.Info;
            string Dato(string k) => info.GetProperty(k).GetString() ?? "";
            Comprobar(Dentro(Dato("Logica"), appDelPaquete) && Dentro(Dato("Demonio"), appDelPaquete) && Igual(Dato("CarpetaDeLaApp"), appDelPaquete),
                $"(p) la App de Beto es la DEL PAQUETE: su logica es {Dato("Logica")} y su demonio {Dato("Demonio")} (proceso {beto.Pid})");
            Comprobar(Igual(Dato("Plantillas"), Path.Combine(appDelPaquete, "plantillas")) && Igual(Dato("AgenteDll"), Path.Combine(appDelPaquete, "agente", "DDCoop.Agente.dll"))
                      && Dato("ConfigPlantillas") == "" && Dato("ConfigAgente") == "",
                $"(p) M2: sin configurar nada, la App del paquete usa las plantillas y el agente de junto a ella ({Dato("Plantillas")}, {Dato("AgenteDll")})");
            Comprobar(Igual(Dato("RaizEspejo"), raizF) && Igual(Dato("Usuario"), usuarioF) && Dato("Juego") == "Real", "(p) y el juego real con la raiz F y el perfil F que dejo su Instalar.bat");
            var (cfgOk, cfg) = beto.Pedir("config", JsonSerializer.Serialize(new { Nombre = "Beto", VentanaDelJuego = Ventana, SemillaDelJuego = uint.Parse(Semilla, CultureInfo.InvariantCulture), Superposicion = false }));
            if (!cfgOk) throw new Abortar("la App de Beto no acepto la configuracion de la prueba: " + cfg);
            Decir("    App de Beto: solo se le cambia lo de la prueba (nombre, ventana del juego fuera de la pantalla, semilla, sin superposicion)");
            var (listo, resumen) = beto.Pedir("comprobar");
            Comprobar(listo, $"la App DEL PAQUETE ve el juego real LISTO antes de abrirlo: {resumen}");
            var (unido, detalleUnido) = beto.Pedir("unirse", ana.Vista.Escuchando);
            if (!Comprobar(unido, $"Beto se une desde la App del paquete a {ana.Vista.Escuchando} ({(unido ? "demonio en marcha" : detalleUnido)})")) throw new Abortar("Beto no pudo unirse.");
            m = beto.Esperar(@"^EVT JUEGO_LANZADO pid=(\d+) segundos=(\S+) ", 0, 180, "^EVT JUEGO_NO_LANZADO ") ?? throw new Abortar("el juego de Beto no se abrio.");
            Bien($"la App del paquete abrio el juego de Beto con el AGENTE y las PLANTILLAS del paquete: pid {m.M.Groups[1].Value} en {m.M.Groups[2].Value} s (dos juegos: {ana.PidJuego} y {beto.PidJuego})");
            _ = beto.Esperar(@"^EVT ADMITIDO yo=J2 guardian=J1 ", 0, 120) ?? throw new Abortar("Beto no fue admitido.");
            var carga = beto.Esperar(@"^EVT PERFIL_CARGANDO version=(\d+) ", 0, 180);
            var inst = beto.Esperar(@"^EVT PERFIL_INSTALADO version=(\d+) .* detalle=""(.*)""$", 0, 300, "^EVT PERFIL_NO_INSTALADO ") ?? throw new Abortar("Beto no instalo la partida de Ana.");
            Bien($"Beto llega por trasplante en {(carga is null ? -1 : (inst.Hora - carga.Value.Hora).TotalSeconds):0.0} s: {inst.M.Groups[2].Value}");
            _ = ana.Esperar(@"^EVT BARRERA_FIN version=" + inst.M.Groups[1].Value, 0, 60);
            _ = beto.Esperar(@"^EVT GRUPO heroes=", inst.I, 90);

            // (h) Nombres reales de los heroes en la vista de CADA App
            foreach (var lado in new Lado[] { ana, beto })
            {
                var v = lado.Vista;
                var nombres = v.Heroes.Select(h => $"H{h.Id}={h.Nombre}").ToArray();
                Comprobar(v.HeroesDelJuego && v.Heroes.Select(h => h.Id).SequenceEqual(esperado.Grupo)
                          && v.Heroes.All(h => h.Nombre == esperado.Nombres[h.Id] && h.Clase == esperado.Clases[h.Id]) && v.Heroes.Select(h => h.Rango).SequenceEqual(Enumerable.Range(1, esperado.Grupo.Count)),
                    $"(h) la vista de {lado.Nombre} tiene los heroes REALES del juego, en el orden del grupo: {string.Join(" ", nombres)}");
            }

            // --- 4. Reparto, testigo y apertura, por la App de Ana ---
            Decir("[4] Reparto equitativo como Baldur's Gate 3, testigo de LIDER (J1) y apertura, por la App de Ana");
            int antesA = ana.Cuantas, antesB = beto.Cuantas;
            var borrador = PlanDeReparto.Desde(ana.Vista);
            borrador.RepartirEquitativo();
            var fijado = ana.App.Sesion.FijarReparto(borrador);
            if (!Comprobar(fijado.Hecha, $"la App de Ana manda el reparto: {borrador.OrdenDeConsola()}")) throw new Abortar("sin reparto: " + fijado.Detalle);
            _ = ana.Esperar(@"^EVT EXPEDICION abierta=no .* reparto=""([^""]+)""", antesA, 30) ?? throw new Abortar("Ana no fijo el reparto.");
            _ = beto.Esperar(@"^EVT EXPEDICION abierta=no .* reparto=""([^""]+)""", antesB, 30);
            var vb = beto.Vista;
            Comprobar(ana.Vista.Reparto.Count == esperado.Grupo.Count && ana.Vista.Reparto.OrderBy(k => k.Key).SequenceEqual(vb.Reparto.OrderBy(k => k.Key))
                      && ana.Vista.Reparto.Values.Contains("J1") && ana.Vista.Reparto.Values.Contains("J2"),
                $"las dos Apps ven el MISMO reparto confirmado, con heroes de los dos: {string.Join(" ", ana.Vista.Reparto.OrderBy(k => k.Key).Select(k => $"{ana.Vista.NombreLlanoDeHeroe("H" + k.Key)}={k.Value}"))}");
            Comprobar(ana.App.Sesion.FijarLider("J1").Hecha, "la App de Ana pasa el testigo de lider a J1");
            _ = ana.Esperar(@"^EVT LIDER lider=J1$", antesA, 30) ?? throw new Abortar("Ana no fijo el testigo.");
            Comprobar(beto.Esperar(@"^EVT LIDER lider=J1$", antesB, 30, callado: true) is not null, "Beto tambien ve el testigo de lider en J1 (registro ordenado)");
            var relojAbrir = Stopwatch.StartNew();
            var abierta = ana.App.Sesion.AbrirExpedicion();
            if (!abierta.Hecha) throw new Abortar("la App no abre la expedicion: " + abierta.Detalle);
            m = ana.Esperar(@"^EVT EXPEDICION_(EN_MARCHA|NO_ABIERTA) detalle=""(.*)""", antesA, 400) ?? throw new Abortar("la expedicion no se abrio.");
            if (m.M.Groups[1].Value != "EN_MARCHA") throw new Abortar("la expedicion no se abrio: " + m.M.Groups[2].Value);
            Bien($"expedicion en marcha en {relojAbrir.Elapsed.TotalSeconds:0.0} s (ronda 1: recargan los dos juegos): {m.M.Groups[2].Value}");
            numeros.Add($"apertura_s={relojAbrir.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture)}");
            var alineacion = ana.Esperar(@"^EVT (BARRERAS_IGUALES ronda=1 punto=0 .* juegos=2 clase=(\S+)|DESINCRONIZACION )", antesA, 180);
            Comprobar(alineacion is not null && alineacion.Value.M.Value.StartsWith("EVT BARRERAS_IGUALES", StringComparison.Ordinal),
                $"tras sincronizar, los dos juegos estan en el mismo punto ({alineacion?.M.Groups[2].Value}): barrera de alineacion igual");

            // --- 5. La mision ---
            Decir("[5] LA MISION: la LIDER decide por su App; los dos juegos aplican; cada turno de combate lo juega su duenio en SU juego");
            var actuaciones = new Dictionary<int, int>();
            var desdeAna = antesA;
            var relojMision = Stopwatch.StartNew();
            while (!cerrada && relojMision.Elapsed.TotalMinutes < 30 && ordenesDeLider + acciones < 120)
            {
                var ev = ana.Esperar(@"^EVT (TURNO_LIDER turno=(\d+) lider=(J\d) punto=(\S+) seq=(\d+) mio=(si|no)|TURNO turno=(\d+) actor=H(\d+) dueno=(J\d) seq=(\d+)|EXPEDICION abierta=no mision=[1-9]|EXPEDICION_DETENIDA.*)", desdeAna, 420)
                         ?? throw new Abortar("ni turno de lider, ni turno de heroe, ni cierre de la mision.");
                desdeAna = ev.I + 1;
                if (ev.M.Value.StartsWith("EVT EXPEDICION abierta=no", StringComparison.Ordinal))
                {
                    cerrada = true;
                    Bien($"la MISION se cerro: {ev.M.Value}");
                    break;
                }

                if (ev.M.Value.StartsWith("EVT EXPEDICION_DETENIDA", StringComparison.Ordinal)) throw new Abortar("la expedicion se detuvo: " + ev.M.Value);

                if (ev.M.Groups[7].Success)
                {
                    int numTurno = int.Parse(ev.M.Groups[7].Value, CultureInfo.InvariantCulture), heroe = int.Parse(ev.M.Groups[8].Value, CultureInfo.InvariantCulture);
                    var dueno = ev.M.Groups[9].Value;
                    Lado suyo = dueno == "J1" ? ana : beto;
                    _ = suyo.Esperar($@"^EVT TURNO turno={numTurno} actor=H{heroe} dueno={dueno} .* mio=si", 0, 30) ?? throw new Abortar($"{suyo.Nombre} no vio su turno {numTurno}.");
                    Thread.Sleep(250);
                    if (suyo.Pares("punto", "PUNTO").GetValueOrDefault("clase") == "TurnoDeCampamento") throw new Abortar("una acampada: esta ruta no la lleva.");
                    if (!JugarTurno(ana, beto, suyo, numTurno, heroe, dueno, actuaciones, claseDeMonstruo, rangos, ref reparado, ref reparacionS))
                        throw new Abortar($"turno {numTurno} de H{heroe}: ninguna jugada de la politica llego a ordenarse.");
                    acciones++;
                    continue;
                }

                int turno = int.Parse(ev.M.Groups[2].Value, CultureInfo.InvariantCulture);
                var punto = ev.M.Groups[4].Value;
                if (ev.M.Groups[6].Value != "si") throw new Abortar($"el turno de lider {turno} no es de Ana (lider {ev.M.Groups[3].Value}).");
                Comprobar(ana.Vista.Turno is { DeLider: true, Mio: true } && ana.Vista.Indicador.StartsWith("LIDERAS", StringComparison.Ordinal),
                    $"turno de lider {turno} ({punto}): la App de Ana dice «{ana.Vista.Indicador}»");
                _ = ana.Pares("punto", "PUNTO");
                var detalle = Regex.Match(ana.Lineas.LastOrDefault(l => l.StartsWith("EVT PUNTO ", StringComparison.Ordinal)) ?? "", @"detalle=""([^""]*)""").Groups[1].Value;
                var orden = DecidirLider(punto, detalle, plan) ?? throw new Abortar($"no se que ordenar en el punto {punto} («{detalle}»)");
                if (provocar && !provocado && ordenesDeLider + 1 == enOrden)
                {
                    provocado = beto.Orden("fallo derivar rules", "^EVT FALLO_PROVOCADO (.*)$", 30) is not null;
                    Decir($"    PROVOCADO por la consola de la App de Beto (la del paquete) para la orden de lider {enOrden}: basura en su generador rules justo despues de sellar");
                }

                int lineasA = ana.Cuantas, lineasB = beto.Cuantas;
                var reloj = Stopwatch.StartNew();
                var dada = DarOrdenPorLaApp(ana, punto, orden);
                if (!Comprobar(dada.Hecha, $"la lider da «{orden}» en {punto} por su App")) throw new Abortar("la App no dio la orden de lider: " + dada.Detalle);
                var commit = ana.Esperar(@"^EVT (COMMIT seq=(\d+) turno=" + turno + @" origen=J1 accion=""([^""]*)"".*|INTENTO_RECHAZADO turno=" + turno + " (.*)|ORDEN_FALLIDA (.*))$", lineasA, 30, callado: true);
                if (commit is null || !commit.Value.M.Groups[2].Success) throw new Abortar($"la orden de lider «{orden}» en {punto} no se ordeno: {commit?.M.Value ?? "sin respuesta"}");
                var seq = int.Parse(commit.Value.M.Groups[2].Value, CultureInfo.InvariantCulture);
                ordenesDeLider++;
                ordenes.Add(commit.Value.M.Groups[3].Value);
                var apA = ana.Esperar($@"^EVT ACCION_(APLICADA|NO_APLICADA) seq={seq}\b(.*)$", lineasA, 240, callado: true);
                var apB = beto.Esperar($@"^EVT ACCION_(APLICADA|NO_APLICADA) seq={seq}\b(.*)$", lineasB, 240, callado: true);
                var ninguna = apA?.M.Groups[1].Value == "NO_APLICADA" && apB?.M.Groups[1].Value == "NO_APLICADA";
                var fin = ninguna ? null : ana.Esperar($@"^EVT (BARRERAS_IGUALES ronda=(\d+) punto=(\d+) seq={seq} juegos=2 clase=(\S+) actor=(\S+)|DESINCRONIZACION seq={seq} ronda=(\d+) punto=(\d+) jugador=(\S+) clase=(\S+) causa=(\S+) .*)$", lineasA, 300, callado: true);
                var como = fin is null ? (ninguna ? "NINGUN JUEGO LA APLICO" : "SIN VEREDICTO") : fin.Value.M.Groups[2].Success ? $"barreras iguales -> {fin.Value.M.Groups[4].Value}" : $"DESINCRONIZACION de {fin.Value.M.Groups[8].Value}: {fin.Value.M.Groups[9].Value} ({fin.Value.M.Groups[10].Value})";
                Decir($"    orden {ordenesDeLider} (seq {seq}, turno {turno}) en {punto} «{detalle}»: {commit.Value.M.Groups[3].Value}  aplicada A={apA?.M.Groups[1].Value ?? "?"} B={apB?.M.Groups[1].Value ?? "?"}; {como} a los {reloj.Elapsed.TotalSeconds:0.0} s");
                var esLaProvocada = provocado && ordenesDeLider == enOrden && !reparado;
                if (apA is null || apB is null) Fallo($"orden {seq}: no contestaron los dos a la aplicacion");
                else if ((apA.Value.M.Groups[1].Value != "APLICADA" || apB.Value.M.Groups[1].Value != "APLICADA") && !esLaProvocada && !ninguna)
                    Fallo($"orden {seq} «{commit.Value.M.Groups[3].Value}»: no se aplico en los dos juegos (Ana {apA.Value.M.Groups[1].Value}{apA.Value.M.Groups[2].Value}; Beto {apB.Value.M.Groups[1].Value})");
                if (ninguna) continue;
                if (fin is null) throw new Abortar($"orden {seq}: el Guardian no dio veredicto de las barreras.");
                if (fin.Value.M.Groups[2].Success)
                {
                    if (esLaProvocada) Fallo($"orden {seq}: se provoco un fallo en el juego de Beto y el Guardian NO lo canto en esa barrera");
                    continue;
                }

                Comprobar(esLaProvocada, $"(e) el Guardian canta una desincronizacion EN LA BARRERA de la orden provocada (seq {seq}): jugador {fin.Value.M.Groups[8].Value}, clase {fin.Value.M.Groups[9].Value}");
                Comprobar(fin.Value.M.Groups[8].Value == "J2", "(e) atribuida al juego que la tenia: J2 (Beto)");
                if (!Reparacion(ana, beto, fin.Value.I, seq, ref reparado, ref reparacionS)) throw new Abortar("la reparacion no termino.");
                numeros.Add($"reparacion_s={reparacionS.ToString("0.0", CultureInfo.InvariantCulture)}");
            }

            Comprobar(cerrada, $"la mision termino y la expedicion se cerro sola al llegar al PUEBLO ({ordenesDeLider} ordenes de lider, {acciones} acciones de combate, {relojMision.Elapsed.TotalSeconds:0} s)");
            numeros.Add($"mision_s={relojMision.Elapsed.TotalSeconds:0} ordenes_lider={ordenesDeLider} acciones_combate={acciones}");
            if (provocar) Comprobar(provocado && reparado, "(e) la desincronizacion provocada se detecto y se reparo, y la mision siguio hasta el final");

            Decir("[6] La superposicion pegada a la ventana del juego (se mide la ventana real; no se muestra nada)");
            superAna = MedirSuperposicion(ana);
            superBeto = MedirSuperposicion(beto);
        }
        catch (Abortar ex)
        {
            Fallo("la pasada se aborta: " + ex.Message);
        }
        catch (Exception ex) when (ex is FalloNativo or IOException or InvalidOperationException or TimeoutException or JsonException)
        {
            Fallo("excepcion: " + ex.GetType().Name + ": " + ex.Message);
        }
        finally
        {
            Decir("[7] Despedida: cada App sale de la partida (su demonio cierra SU juego con WM_CLOSE; nunca se mata nada)");
            foreach (var lado in new Lado?[] { beto, ana })
            {
                if (lado is null) continue;
                var ok = lado.Salir(TimeSpan.FromSeconds(180));
                if (!ok) Fallo($"el demonio de {lado.Nombre} no termino en 180 s (se deja: nunca se mata)");
            }
        }

        if (!empezo)
        {
            Decir("RESULTADO: FALLO (no se llego a lanzar nada)");
            return 3;
        }

        // --- 8. Comprobaciones ---
        Decir("[8] Comprobaciones sobre lo que imprimio CADA demonio y lo que ve CADA App");
        var lados = new Lado?[] { ana, beto }.Where(x => x is not null).Select(x => x!).ToArray();
        var vistas = lados.ToDictionary(d => d.Nombre, d => d.Vista);
        foreach (var d in lados)
        {
            File.WriteAllLines(Path.Combine(pasada, $"salida-{d.Nombre}.txt"), d.Lineas, new UTF8Encoding(false));
            File.WriteAllLines(Path.Combine(pasada, $"indicadores-{d.Nombre}.txt"), d.Indicadores, new UTF8Encoding(false));
            File.WriteAllLines(Path.Combine(pasada, $"actividad-{d.Nombre}.txt"), vistas[d.Nombre].Actividad.Select(a => $"{a.Hora:HH:mm:ss} [{a.Clase}] {(a.Jugador.Length > 0 ? a.Jugador : "-")} {a.Texto}"), new UTF8Encoding(false));
        }

        Decir("    ordenes de lider ordenadas: " + string.Join(" | ", ordenes));
        if (ana is not null && beto is not null)
        {
            var la = ana.Lineas;
            var lb = beto.Lineas;
            var ca = la.Where(l => l.StartsWith("EVT COMMIT ", StringComparison.Ordinal)).ToList();
            var cb = lb.Where(l => l.StartsWith("EVT COMMIT ", StringComparison.Ordinal)).ToList();
            Comprobar(ca.Count > 0 && ca.SequenceEqual(cb), $"(a) los dos demonios (el de src y el del paquete) tienen los MISMOS {ca.Count} COMMIT, identicos y en el mismo orden");
            var seqs = ca.Select(l => int.Parse(Regex.Match(l, @"seq=(\d+)").Groups[1].Value, CultureInfo.InvariantCulture)).ToList();
            Comprobar(seqs.SequenceEqual(Enumerable.Range(1, seqs.Count)), $"(a) seq sin huecos: 1..{seqs.Count}");
            var deMazmorra = ca.Where(l => !Regex.IsMatch(l, @"accion=""(Habilidad|Pasar|Mover|Campamento) H")).ToList();
            Comprobar(deMazmorra.Count > 0 && deMazmorra.All(l => l.Contains(" origen=J1 ", StringComparison.Ordinal)), $"(a) las {deMazmorra.Count} ordenes de mazmorra las dio la LIDER (J1) por su App");
            var reparto = vistas["Ana"].Reparto;
            var deCombate = ca.Except(deMazmorra).Select(l => (Origen: Regex.Match(l, @"origen=(J\d)").Groups[1].Value, Heroe: int.Parse(Regex.Match(l, @"accion=""\w+ H(\d+)").Groups[1].Value, CultureInfo.InvariantCulture))).ToList();
            Comprobar(deCombate.Count > 0 && deCombate.All(x => reparto.TryGetValue(x.Heroe, out var j) && j == x.Origen),
                $"(a) cada accion de combate la decidio el duenio de ese heroe segun el reparto (J1: {deCombate.Count(x => x.Origen == "J1")}; J2: {deCombate.Count(x => x.Origen == "J2")})");
            Comprobar(deCombate.Any(x => x.Origen == "J1") && deCombate.Any(x => x.Origen == "J2"), "(a) un combate COOPERATIVO: actuaron heroes de los dos jugadores");
            static Dictionary<int, string> Aplicadas(List<string> lineas) => lineas.Select(l => Regex.Match(l, @"^EVT ACCION_(APLICADA|NO_APLICADA) seq=(\d+)")).Where(x => x.Success)
                .GroupBy(x => int.Parse(x.Groups[2].Value, CultureInfo.InvariantCulture)).ToDictionary(g => g.Key, g => g.Last().Groups[1].Value);
            var aa = Aplicadas(la);
            var ab = Aplicadas(lb);
            var ambas = seqs.Count(s => aa.GetValueOrDefault(s) == "APLICADA" && ab.GetValueOrDefault(s) == "APLICADA");
            Comprobar(ambas >= seqs.Count - (provocado ? 1 : 0), $"(a) {ambas} de {seqs.Count} ordenes se aplicaron en los DOS juegos");

            CompararBarreras(la, lb, provocar);
            CompararRegistros(lab, pasada, ana, beto, numeros);

            // (h) lo que hizo el otro, con el nombre REAL de su heroe (sin ids), en la Actividad de cada App
            Decir("    (h) lo que VE cada App (pestana Actividad e indicador)");
            foreach (var (yo, otro, idOtro) in new[] { ("Ana", "Beto", "J2"), ("Beto", "Ana", "J1") })
            {
                var heroesDelOtro = reparto.Where(k => k.Value == idOtro).Select(k => esperado.Nombres[k.Key]).ToArray();
                var lineasDelOtro = vistas[yo].Actividad.Where(a => a.Jugador == idOtro && a.Clase == ClaseDeActividad.Accion).ToList();
                var conNombre = lineasDelOtro.Where(a => heroesDelOtro.Any(h => a.Texto.Contains($": {h} ", StringComparison.Ordinal))).ToList();
                Comprobar(conNombre.Count > 0 && conNombre.Count == lineasDelOtro.Count,
                    $"(h) la App de {yo} cuenta lo que hizo {otro} con el nombre REAL de su heroe ({conNombre.Count} de {lineasDelOtro.Count}); p. ej. «{conNombre.FirstOrDefault()?.Texto}»");
            }

            Comprobar(vistas["Ana"].Actividad.Any(a => a.Clase == ClaseDeActividad.Mazmorra && a.Jugador == "J1" && a.Texto.StartsWith("Ana (J1) ", StringComparison.Ordinal))
                      && vistas["Beto"].Actividad.Any(a => a.Clase == ClaseDeActividad.Mazmorra && a.Jugador == "J1" && a.Texto.StartsWith("Ana (J1) ", StringComparison.Ordinal)),
                "(h) las dos Apps cuentan las ordenes de la lider con su nombre («Ana (J1) …»)");

            // (n) En llano y con los nombres del juego, sin codigos internos
            Decir("    (n) el indicador y la Actividad de cada App, en llano y con los nombres del juego");
            foreach (var d in lados)
            {
                var textosDeLaApp = d.Indicadores.Concat(vistas[d.Nombre].Actividad.Select(a => a.Texto)).ToList();
                var conCodigo = textosDeLaApp.Where(t => CodigosInternos.Tiene(t, out _)).Select(t => { CodigosInternos.Tiene(t, out var c); return $"«{t}» ({c})"; }).ToList();
                Comprobar(textosDeLaApp.Count > 20 && conCodigo.Count == 0,
                    $"(n) {d.Nombre}: ninguno de sus {d.Indicadores.Count} indicadores ni de sus {vistas[d.Nombre].Actividad.Count} lineas de Actividad lleva un codigo interno{(conCodigo.Count > 0 ? ": " + string.Join(" | ", conCodigo.Take(5)) : "")}");
            }

            // Cada habilidad sobre un enemigo, con el nombre de la habilidad y del enemigo que dan los ficheros del juego.
            // La clase de cada enemigo, la de SU turno (un enemigo que muere pasa a «corpse_A»: MEDIDO en la pasada de las 18:07).
            var habilidades = ca.Select(l => Regex.Match(l, @"turno=(\d+) origen=(J\d) accion=""Habilidad H(\d+) (\w+)#\d+ -> M(\d+)@(\d+)""")).Where(x => x.Success).ToList();
            foreach (var d in lados)
            {
                var bien = 0;
                var ejemplo = "";
                var mal = new List<string>();
                foreach (var h in habilidades)
                {
                    var turnoDeLaAccion = int.Parse(h.Groups[1].Value, CultureInfo.InvariantCulture);
                    var id = int.Parse(h.Groups[3].Value, CultureInfo.InvariantCulture);
                    var guid = int.Parse(h.Groups[5].Value, CultureInfo.InvariantCulture);
                    var hab = textos.Buscar($"combat_skill_name_{esperado.Clases[id]}_{h.Groups[4].Value}");
                    var mon = claseDeMonstruo.TryGetValue(turnoDeLaAccion, out var clases) && clases.TryGetValue(guid, out var clase) ? textos.Buscar("str_monstername_" + clase) : null;
                    var etiqueta = h.Groups[2].Value == "J1" ? "Ana (J1)" : "Beto (J2)";
                    var frase = $"{etiqueta}: {esperado.Nombres[id]} usa {hab} sobre el enemigo {mon} (rango {h.Groups[6].Value})";
                    if (hab is not null && mon is not null && vistas[d.Nombre].Actividad.Any(a => a.Texto == frase))
                    {
                        bien++;
                        ejemplo = frase;
                    }
                    else mal.Add(frase);
                }

                Comprobar(habilidades.Count > 0 && bien == habilidades.Count,
                    $"(n) {d.Nombre}: {bien} de {habilidades.Count} habilidades sobre un enemigo salen con los nombres del juego en español (leidos aparte de sus ficheros de idioma); p. ej. «{ejemplo}»{(mal.Count > 0 ? "; NO salen: " + string.Join(" | ", mal.Take(3)) : "")}");
            }

            var irA = vistas["Ana"].Actividad.FirstOrDefault(a => a.Clase == ClaseDeActividad.Mazmorra && a.Texto.StartsWith("Ana (J1) lleva al grupo a ", StringComparison.Ordinal));
            Comprobar(irA is not null && Regex.IsMatch(irA.Texto, @"lleva al grupo a (la sala de|una sala hacia) "),
                $"(n) la orden «ir» de la lider dice hacia donde va el grupo, sin el id de la sala: «{irA?.Texto}»");

            // (r) el rango de cada heroe que ve cada App es el del combate de verdad
            Decir("    (r) rangos de los heroes en la vista de cada App frente a la formacion del juego («actores»): " + string.Join("; ", rangos.Take(6)) + (rangos.Count > 6 ? "…" : ""));
            Comprobar(rangos.Count > 0 && rangos.All(r => r.EndsWith(" igual", StringComparison.Ordinal)),
                $"(r) m1: en los {rangos.Count} turnos de combate medidos, las DOS Apps tenian el rango de cada heroe que tenia el juego (en este combate el orden era otro que el de la partida)");
        }

        // (g) estados del juego en la App
        if (ana is not null)
        {
            Decir("    (g) lo que fue diciendo el indicador de cada App: Ana «" + string.Join(" » « ", ana.Indicadores.Take(14)) + " »…");
            Comprobar(ana.Indicadores.Any(i => i.StartsWith("Abriendo tu juego", StringComparison.Ordinal)) && ana.Indicadores.Any(i => i.StartsWith("Tu juego está abierto: entrando en la campaña", StringComparison.Ordinal))
                      && ana.Indicadores.Any(i => i.StartsWith("Esperando a que se una alguien", StringComparison.Ordinal)) && ana.Indicadores.Any(i => i == "En la mazmorra" || i.StartsWith("LIDERAS", StringComparison.Ordinal)),
                "(g) la App de Ana dijo: abriendo tu juego -> entrando en la campana -> esperando a que se una alguien -> en la mazmorra / LIDERAS");
            Comprobar(EnOrden(ana.EstadosDelJuego, [EstadoDelJuego.Abriendo, EstadoDelJuego.EnMenu, EstadoDelJuego.Dentro, EstadoDelJuego.Cerrado]) && ana.EstadosDelJuego[^1] == EstadoDelJuego.Cerrado
                      && !ana.EstadosDelJuego.Contains(EstadoDelJuego.NoSePudo),
                $"(g) estados del juego de Ana: {string.Join(" -> ", ana.EstadosDelJuego)}");
            if (provocar) Comprobar(ana.Indicadores.Any(i => i.StartsWith("Reparando:", StringComparison.Ordinal)), "(g) la App de Ana dijo «Reparando: …» durante la reparacion");
        }

        if (beto is not null)
        {
            Decir("    (g) Beto «" + string.Join(" » « ", beto.Indicadores.Take(14)) + " »…");
            Comprobar(beto.Indicadores.Any(i => i.StartsWith("Abriendo tu juego", StringComparison.Ordinal)) && beto.Indicadores.Any(i => i.StartsWith("Recibiendo la partida del anfitrión: tu juego la está cargando", StringComparison.Ordinal))
                      && beto.Indicadores.Any(i => i.StartsWith("Turno de Ana (J1)", StringComparison.Ordinal) || i.StartsWith("Decide el líder, Ana (J1)", StringComparison.Ordinal)),
                "(g) la App del paquete dijo: abriendo tu juego -> recibiendo la partida del anfitrion (tu juego la esta cargando) -> turno de / decide el lider, Ana (J1)");
            Comprobar(beto.Indicadores.Any(i => i.StartsWith("Tu juego está abierto (en el menú): conectando con el anfitrión", StringComparison.Ordinal))
                      && !beto.Indicadores.Any(i => i.Contains("entrando en la campaña", StringComparison.Ordinal)),
                "(g) mientras se abria su juego, la App de Beto dijo «en el menú: conectando con el anfitrión»");
            Comprobar(EnOrden(beto.EstadosDelJuego, [EstadoDelJuego.Abriendo, EstadoDelJuego.EnMenu, EstadoDelJuego.CargandoPartida, EstadoDelJuego.Dentro, EstadoDelJuego.Cerrado])
                      && beto.EstadosDelJuego[^1] == EstadoDelJuego.Cerrado && !beto.EstadosDelJuego.Contains(EstadoDelJuego.NoSePudo),
                $"(g) estados del juego de Beto: {string.Join(" -> ", beto.EstadosDelJuego)}");
            if (provocar) Comprobar(beto.Indicadores.Any(i => i.StartsWith("Reparando:", StringComparison.Ordinal)), "(g) la App de Beto dijo «Reparando: …» durante la reparacion");
        }

        foreach (var (nombre, s) in new[] { ("Ana", superAna), ("Beto", superBeto) })
        {
            Comprobar(s.Area is { Width: 1280, Height: 720 } a && a.X is >= 6000 and < 6100 && a.Y is >= 200 and < 300 && s.Sitio is { } p && a.Contains(new Rectangle(p, new Size(460, 62))),
                $"(i) la ventana del juego de {nombre} esta en {s.Area} (lo pedido: -window_pos {Ventana}) y la superposicion iria en {s.Sitio}, dentro de ella arriba a la derecha");
        }

        // (f) nada vivo y la huella real intacta
        Decir("[9] (f) Nada queda vivo y la huella real no cambia");
        foreach (var d in lados)
        {
            var v = vistas[d.Nombre];
            Comprobar(v.Fase == FaseDeSala.Terminado && v.CodigoDeSalida == 0, $"el demonio de {d.Nombre} termino solo, codigo {v.CodigoDeSalida?.ToString(CultureInfo.InvariantCulture) ?? "?"}");
            Comprobar(d.Lineas.Contains("EVT JUEGO_CERRADO ok=si") && d.Lineas.Contains("EVT FIN codigo=0"), $"{d.Nombre}: su demonio cerro su juego con WM_CLOSE (EVT JUEGO_CERRADO ok=si) y dijo EVT FIN codigo=0");
            foreach (var pid in d.Pids)
            {
                var reloj = Stopwatch.StartNew();
                var vivo = true;
                while (vivo && reloj.Elapsed.TotalSeconds < 30)
                {
                    try
                    {
                        using var proc = Process.GetProcessById(pid);
                        vivo = proc.ProcessName == "Darkest" && !proc.HasExited;
                    }
                    catch (ArgumentException)
                    {
                        vivo = false;
                    }

                    if (vivo) Thread.Sleep(200);
                }

                if (vivo) Fallo($"el juego de {d.Nombre} (pid {pid}) SIGUE vivo (no se mata)");
            }

            var registro = d.RegistroDelDemonio;
            if (File.Exists(registro)) Comprobar(!File.ReadLines(registro).Any(l => l.Contains(" ERROR ", StringComparison.Ordinal)), $"{d.Nombre}: ninguna linea ERROR en el registro de su demonio ({registro})");
            else Fallo($"{d.Nombre}: no esta el registro de su demonio ({registro})");
            d.Dispose();
        }

        Comprobar(Process.GetProcessesByName("DDCoop.Demonio").Length == 0, "no queda ningun DDCoop.Demonio vivo en la maquina");
        Comprobar(Process.GetProcessesByName("DDCoop.App").Length == 0 && Process.GetProcessesByName("e2e_paquete_beto").Length == 0, "no queda ninguna App viva (ni la de src ni la del paquete)");
        var vivas = Vivas();
        Comprobar(vivas.Length == 0, $"lab.py estado: ninguna instancia viva ({string.Join(", ", vivas)})");
        var huellaFinal = LabJson("huella");
        Comprobar(huellaFinal is not null && huellaFinal.Value.GetProperty("huella").GetString() == HuellaReal && huellaFinal.Value.GetProperty("ficheros").GetInt32() == 51,
            $"huella de las partidas REALES despues: {huellaFinal?.GetProperty("huella").GetString()} ({huellaFinal?.GetProperty("ficheros").GetInt32()} ficheros): intacta");

        Decir($"Carpeta de esta pasada: {pasada}");
        Decir($"NUMEROS duracion_total_s={relojTotal.Elapsed.TotalSeconds:0} {string.Join(' ', numeros)}");
        if (Fallos.Count == 0)
        {
            Decir("RESULTADO: BIEN - el amigo en este PC: su Instalar.bat prepara su juego, la App del paquete abre su juego con el agente y las plantillas del paquete, recibe la campana, combate cooperativo con heroes de los dos, misma partida en los dos juegos, todo en llano y con los nombres del juego, y todo cerrado.");
            return 0;
        }

        Decir($"RESULTADO: FALLO ({Fallos.Count})");
        foreach (var f in Fallos) Decir("  - " + f);
        return 1;
    }

    private static bool Igual(string a, string b) =>
        a.Trim().Length > 0 && b.Trim().Length > 0
        && string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(a)), Path.TrimEndingDirectorySeparator(Path.GetFullPath(b)), StringComparison.OrdinalIgnoreCase);

    private static bool Dentro(string ruta, string carpeta) =>
        ruta.Length > 0 && Path.GetFullPath(ruta).StartsWith(Path.TrimEndingDirectorySeparator(Path.GetFullPath(carpeta)) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    private static bool EnOrden<T>(IReadOnlyList<T> lista, IReadOnlyList<T> sub)
    {
        var k = 0;
        foreach (var x in lista)
            if (k < sub.Count && EqualityComparer<T>.Default.Equals(x, sub[k])) k++;
        return k == sub.Count;
    }

    /// <summary>La App de Ana (la de src), configurada para el juego real con P (como e2e_h5b).</summary>
    private static void Configurar(LadoLocal lado, string nombre, string lab, string plantillas, string agente)
    {
        var c = lado.App.Config;
        c.Nombre = nombre;
        c.Juego = JuegoDeLaSala.Real;
        c.RaizEspejo = Path.Combine(lab, "raices", lado.Instancia);
        c.UsuarioDelJuego = Path.Combine(lab, "usuarios", lado.Instancia);
        c.Plantillas = plantillas;
        c.AgenteDll = agente;
        c.VentanaDelJuego = Ventana;
        c.SemillaDelJuego = uint.Parse(Semilla, CultureInfo.InvariantCulture);
        c.Superposicion = false;
        lado.App.GuardarConfig();
        Decir($"    App de {nombre}: datos {lado.App.Carpetas.Base}; juego real en {c.RaizEspejo}, perfil {c.UsuarioDelJuego}");
    }

    private static (Rectangle? Area, Point? Sitio) MedirSuperposicion(Lado lado)
    {
        var pid = lado.Vista.PidDelJuego ?? 0;
        var area = VentanaDeJuego.AreaDeJuego(pid);
        var sitio = VentanaDeJuego.PosicionDeLaSuperposicion(area, new Size(460, 62));
        Decir($"    {lado.Nombre}: juego pid {pid} (el ultimo que dijo su demonio: {lado.PidJuego}), area de juego {area?.ToString() ?? "ninguna"}, superposicion en {sitio?.ToString() ?? "-"}");
        if (pid != lado.PidJuego) Fallo($"(i) la vista de {lado.Nombre} tiene el pid {pid} y su demonio dijo {lado.PidJuego}");
        return (area, sitio);
    }

    /// <summary>(r) Los rangos de los heroes que ve la App frente a los del juego (formacion de «actores»), dando hasta 3 s
    /// a que llegue la linea GRUPO del punto.</summary>
    private static string Rangos(Lado lado, List<Actor> actores)
    {
        var delJuego = actores.Where(a => a.EsHeroe && !a.Cadaver && a.Rango > 0).OrderBy(a => a.Rango).Select(a => $"H{a.Guid}@{a.Rango}").ToArray();
        string[] deLaApp = [];
        var reloj = Stopwatch.StartNew();
        do
        {
            deLaApp = lado.Vista.Heroes.Where(h => delJuego.Any(x => x.StartsWith($"H{h.Id}@", StringComparison.Ordinal))).OrderBy(h => h.Rango).Select(h => $"H{h.Id}@{h.Rango}").ToArray();
            if (deLaApp.SequenceEqual(delJuego)) break;
            Thread.Sleep(150);
        } while (reloj.Elapsed.TotalSeconds < 3);

        return $"{lado.Nombre} {string.Join(',', deLaApp)} frente al juego {string.Join(',', delJuego)}: {(deLaApp.SequenceEqual(delJuego) ? "igual" : "DISTINTO")}";
    }

    /// <summary>Un turno de heroe: el DUENIO decide en SU juego (politica y camino del jugador de e2e_h3/e2e_h5b).</summary>
    private static bool JugarTurno(LadoLocal ana, LadoRemoto beto, Lado suyo, int numTurno, int heroe, string dueno, Dictionary<int, int> actuaciones,
        Dictionary<int, Dictionary<int, string>> claseDeMonstruo, List<string> rangos, ref bool reparado, ref double reparacionS)
    {
        var geo = new GeometriaDeCombate(1280);
        var actores = LeerActores(suyo.Orden("actores", "^EVT ACTORES ?(.*)$", 30)?.M.Groups[1].Value ?? "");
        claseDeMonstruo[numTurno] = actores.Where(a => !a.EsHeroe).ToDictionary(a => a.Guid, a => a.Clase);
        var yo = actores.FirstOrDefault(a => a.EsHeroe && a.Guid == heroe) ?? throw new Abortar($"el heroe {heroe} no esta en la formacion de {suyo.Nombre}.");
        if (rangos.Count < 40) foreach (Lado l in new Lado[] { ana, beto }) rangos.Add($"turno {numTurno}: " + Rangos(l, actores));
        var vista = suyo.Vista;
        Comprobar(vista.Turno is { DeLider: false, Mio: true } && vista.Indicador.StartsWith("TE TOCA", StringComparison.Ordinal),
            $"turno {numTurno} de H{heroe}: la App de {suyo.Nombre} dice «{vista.Indicador}»");
        var jugador = suyo.DarJugador();
        foreach (var jugada in Opciones(yo, actores, actuaciones.GetValueOrDefault(heroe)))
        {
            int lineasSuyas = suyo.Cuantas, lineasA = ana.Cuantas, lineasB = beto.Cuantas;
            if (jugada.EsPasar)
            {
                jugador.Clic(geo.PuntoDePasar.X, geo.PuntoDePasar.Y);
            }
            else
            {
                bool Elegida()
                {
                    var mm = suyo.Pares("combate", "COMBATE");
                    return mm.GetValueOrDefault("estado") == "30" && mm.GetValueOrDefault("habilidad") == jugada.Que;
                }

                var elegida = Elegida();
                foreach (var via in new[] { "tecla", "tecla", "icono" })
                {
                    if (elegida) break;
                    if (via == "tecla") jugador.Tecla(jugada.Ranura.ToString(CultureInfo.InvariantCulture));
                    else
                    {
                        var pi = geo.PuntoDeHabilidad(jugada.Ranura);
                        jugador.Clic(pi.X, pi.Y);
                    }

                    var hasta = DateTime.Now.AddMilliseconds(600);
                    do
                    {
                        Thread.Sleep(80);
                        elegida = Elegida();
                    } while (!elegida && DateTime.Now < hasta);
                }

                if (!elegida) continue;
                var pa = geo.PuntoDeActor(jugada.Zona[0] == 'h', [jugada.Zona[1] - '0']);
                jugador.Clic(pa.X, pa.Y);
            }

            var visto = suyo.Esperar(@"^EVT (INTENTO turno=" + numTurno + @" accion=""([^""]*)""|CAPTURA_NO_INTERPRETADA detalle=""([^""]*)"")", lineasSuyas, 15, callado: true);
            if (visto is null || visto.Value.M.Groups[3].Success)
            {
                Thread.Sleep(400);
                continue;
            }

            var commit = ana.Esperar(@"^EVT (COMMIT seq=(\d+) turno=" + numTurno + @" origen=" + dueno + @" accion=""([^""]*)"" (.*)|INTENTO_RECHAZADO turno=" + numTurno + " (.*))$", lineasA, 15, callado: true);
            if (commit is null || !commit.Value.M.Groups[2].Success) continue;
            var seq = int.Parse(commit.Value.M.Groups[2].Value, CultureInfo.InvariantCulture);
            actuaciones[heroe] = actuaciones.GetValueOrDefault(heroe) + 1;
            var apA = ana.Esperar($@"^EVT ACCION_(APLICADA|NO_APLICADA) seq={seq}\b(.*)$", lineasA, 90, callado: true);
            var apB = beto.Esperar($@"^EVT ACCION_(APLICADA|NO_APLICADA) seq={seq}\b(.*)$", lineasB, 90, callado: true);
            var fin = ana.Esperar($@"^EVT (BARRERAS_IGUALES ronda=(\d+) punto=(\d+) seq={seq} juegos=2 clase=(\S+) actor=(\S+)|DESINCRONIZACION seq={seq} ronda=(\d+) punto=(\d+) jugador=(\S+) clase=(\S+) causa=(\S+) .*)$", lineasA, 240, callado: true);
            var como = fin is null ? "SIN VEREDICTO" : fin.Value.M.Groups[2].Success ? $"barreras iguales -> {fin.Value.M.Groups[4].Value} {fin.Value.M.Groups[5].Value}" : $"DESINCRONIZACION de {fin.Value.M.Groups[8].Value}: {fin.Value.M.Groups[9].Value} ({fin.Value.M.Groups[10].Value})";
            Decir($"    combate: accion {seq} (turno {numTurno}, {dueno} en el juego de {suyo.Nombre}): {commit.Value.M.Groups[3].Value}  [{jugada.Porque}]  {como}");
            if (apA is null || apB is null || apA.Value.M.Groups[1].Value != "APLICADA" || apB.Value.M.Groups[1].Value != "APLICADA") Fallo($"accion de combate {seq}: no se aplico en los dos juegos");
            if (fin is null) throw new Abortar($"accion {seq}: el Guardian no dio veredicto de las barreras.");
            if (!fin.Value.M.Groups[2].Success)
            {
                Fallo($"accion de combate {seq}: DESINCRONIZACION que no se provoco ({como})");
                Reparacion(ana, beto, fin.Value.I, seq, ref reparado, ref reparacionS);
            }

            return true;
        }

        return false;
    }

    private static bool Reparacion(Lado ana, Lado beto, int desde, int seq, ref bool reparado, ref double reparacionS)
    {
        var inicio = DateTime.Now;
        var rep = ana.Esperar(@"^EVT REPARACION numero=(\d+) decision=(\S+) modo=(\S+) seq=" + seq, desde, 30);
        Comprobar(rep is not null && rep.Value.M.Groups[2].Value == "Reparar", $"(e) decision: {rep?.M.Groups[2].Value} (reparacion {rep?.M.Groups[1].Value}, modo {rep?.M.Groups[3].Value})");
        var sinc = ana.Esperar(@"^EVT SINCRONIZANDO ronda=(\d+) motivo=Reparacion seq=" + seq + @" recargan=(\S+)", desde, 30);
        var reanA = ana.Esperar(@"^EVT REANUDADA ronda=(\d+) seq=" + seq, desde, 300);
        if (reanA is null) return false;
        var reanB = beto.Esperar(@"^EVT REANUDADA ronda=" + reanA.Value.M.Groups[1].Value + " seq=" + seq, 0, 60);
        var alin = ana.Esperar(@"^EVT (BARRERAS_IGUALES ronda=" + reanA.Value.M.Groups[1].Value + @" punto=0 seq=" + seq + @" juegos=2 clase=(\S+) actor=(\S+)|DESINCRONIZACION .*)$", reanA.Value.I, 120);
        reparacionS = alin is null ? -1 : (alin.Value.Hora - inicio).TotalSeconds;
        reparado = alin is not null && alin.Value.M.Groups[2].Success;
        Comprobar(reanB is not null && reparado, $"(e) REPARADO SOLO: ronda {reanA.Value.M.Groups[1].Value} (recargan {sinc?.M.Groups[2].Value}), los dos reanudan en el MISMO seq {seq} y vuelven a coincidir ({alin?.M.Groups[2].Value})");
        Comprobar(reparacionS is > 0 and < 90, $"(e) duracion de la reparacion (de la desincronizacion a las barreras de alineacion iguales): {reparacionS:0.0} s");
        return true;
    }

    private static void CompararBarreras(List<string> la, List<string> lb, bool provocar)
    {
        static Dictionary<string, string> Barreras(List<string> l) => l.Select(x => Regex.Match(x, @"^EVT BARRERA_MIA ronda=(\d+) punto=(\d+) (.*)$")).Where(x => x.Success)
            .GroupBy(x => x.Groups[1].Value + "/" + x.Groups[2].Value).ToDictionary(g => g.Key, g => g.Last().Groups[3].Value);
        var ba = Barreras(la);
        var bb = Barreras(lb);
        var cantadas = la.Select(l => Regex.Match(l, @"^EVT DESINCRONIZACION seq=\d+ ronda=(\d+) punto=(\d+) ")).Where(x => x.Success).Select(x => x.Groups[1].Value + "/" + x.Groups[2].Value).ToHashSet();
        int iguales = 0, comparadas = 0, estadoIgual = 0;
        var distintas = new List<string>();
        foreach (var (clave, lineaA) in ba)
        {
            if (!bb.TryGetValue(clave, out var lineaB))
            {
                if (!cantadas.Contains(clave)) distintas.Add(clave + " (Beto no la mando)");
                continue;
            }

            comparadas++;
            string Campo(string l, string c) => Regex.Match(l, c + @"=(\S+)").Groups[1].Value;
            var alineacion = clave.EndsWith("/0", StringComparison.Ordinal);
            static string SinResumen(string l) => Regex.Replace(l, @"resumen=\S+", "resumen=-");
            static string SinPresentacion(string l) => Regex.Replace(l, @" presentacion=\d+", "");
            var igual = alineacion ? SinResumen(SinPresentacion(lineaA)) == SinResumen(SinPresentacion(lineaB)) : SinPresentacion(lineaA) == SinPresentacion(lineaB);
            if (igual) iguales++;
            else if (!cantadas.Contains(clave)) distintas.Add($"{clave}: Ana «{lineaA}» / Beto «{lineaB}»");
            if (Campo(lineaA, "estado") == Campo(lineaB, "estado")) estadoIgual++;
        }

        foreach (var dif in distintas) Fallo("barreras distintas SIN que el Guardian lo cantara: " + (dif.Length > 500 ? dif[..500] : dif));
        Comprobar(distintas.Count == 0 && comparadas > 0, $"(c) barreras IGUALES en {iguales} de {comparadas} puntos; las que difieren son las {cantadas.Count} cantadas");
        Comprobar(estadoIgual >= comparadas - cantadas.Count, $"(c) huella de estado (partida en disco normalizada + battle) igual en {estadoIgual} de {comparadas} puntos");
        Comprobar(cantadas.Count == (provocar ? 1 : 0), $"desincronizaciones cantadas: {cantadas.Count} (provocadas: {(provocar ? 1 : 0)}); ni falsos positivos ni negativos");
        Comprobar(!la.Concat(lb).Any(l => l.StartsWith("EVT EXPEDICION_DETENIDA", StringComparison.Ordinal)), "la expedicion no se detuvo en ningun momento");
        Comprobar(lb.Any(l => Regex.IsMatch(l, "^EVT EXPEDICION abierta=no mision=[1-9]")), "(d) Beto tambien vio cerrarse la mision (registro ordenado)");
    }

    /// <summary>(b) y (d) por los REGISTROS de los dos juegos (P de Ana y F de Beto): tiradas y sucesos uno a uno, y los dos
    /// acaban en el PUEBLO.</summary>
    private static void CompararRegistros(string lab, string pasada, Lado ana, Lado beto, List<string> numeros)
    {
        var porJuego = new Dictionary<string, (List<string> Tiradas, List<string> Sucesos, bool Pueblo, bool Final)>();
        foreach (var d in new[] { ana, beto })
        {
            var ruta = Path.Combine(lab, "raices", d.Instancia, "app.log");
            if (!File.Exists(ruta))
            {
                Fallo("no existe " + ruta);
                return;
            }

            var copia = Path.Combine(pasada, $"app-{d.Instancia}.log");
            File.Copy(ruta, copia, true);
            var sucesos = RegistroDelJuego.AnalizarFichero(copia);
            var carga = sucesos.FindLastIndex(s => s.Linea.Contains("as_load_campaign", StringComparison.Ordinal));
            var desde = sucesos.Skip(Math.Max(0, carga)).ToList();
            var primera = desde.FindIndex(s => s.Tipo is TipoSuceso.Zona or TipoSuceso.Baldosa or TipoSuceso.InicioCombate
                                               || (s.Tipo == TipoSuceso.CambioEstadoCombate && s["a"] == "bs_turn_wait_to_do_skill"));
            var tramo = primera < 0 ? new List<Suceso>() : desde.Skip(primera).ToList();
            var pids = d.Pids.Select(x => x.ToString(CultureInfo.InvariantCulture)).ToHashSet();
            string SinPid(string linea)
            {
                linea = Regex.Replace(Regex.Replace(linea, @"^\[[^\]]*\] \[[^\]]*\] \[[^\]]*\] ", ""), @"PID: \d+ ", "");
                var final = Regex.Match(linea, @"[ .]+(\d+)\s*$");
                linea = final.Success && pids.Contains(final.Groups[1].Value) ? linea[..final.Index] : linea;
                return Regex.Replace(linea, @" curX=[\d.]+ -> targetX=[\d.]+", "");
            }

            porJuego[d.Instancia] = (tramo.Where(s => s.EsTiradaDeAzar).Select(s => SinPid(s.Linea)).ToList(),
                tramo.Where(s => s.EsSucesoDeJuego || s.Tipo is TipoSuceso.MuerteActor or TipoSuceso.MonstruosDerrotados or TipoSuceso.Botin).Select(s => SinPid(s.Linea)).ToList(),
                desde.Any(s => s.Linea.Contains("TownController: m_IsInputActive=1", StringComparison.Ordinal)),
                desde.Any(s => s.Linea.Contains("Quest reward", StringComparison.Ordinal) || s.Linea.Contains("Quest fail loss", StringComparison.Ordinal)));
        }

        foreach (var (n, j) in porJuego)
            Comprobar(j.Pueblo && j.Final, $"(d) el juego {n} termino la mision y llego al PUEBLO: {j.Tiradas.Count} tiradas y {j.Sucesos.Count} sucesos desde la primera orden tras la ultima carga");
        var p = porJuego[ana.Instancia];
        var q = porJuego[beto.Instancia];
        var ti = p.Tiradas.Zip(q.Tiradas).TakeWhile(x => x.First == x.Second).Count();
        var si = p.Sucesos.Zip(q.Sucesos).TakeWhile(x => x.First == x.Second).Count();
        string Primera(List<string> a, List<string> b, int k) => k < Math.Min(a.Count, b.Count) ? $"; primera distinta en la {k + 1}: {ana.Instancia} «{a[k]}» / {beto.Instancia} «{b[k]}»" : "";
        Comprobar(p.Tiradas.Count > 0 && ti == p.Tiradas.Count && p.Tiradas.Count == q.Tiradas.Count, $"(b) TIRADAS de azar de los registros: {ti} de {Math.Max(p.Tiradas.Count, q.Tiradas.Count)} identicas una a una ({ana.Instancia} {p.Tiradas.Count}, {beto.Instancia} {q.Tiradas.Count}){Primera(p.Tiradas, q.Tiradas, ti)}");
        Comprobar(p.Sucesos.Count > 0 && si == p.Sucesos.Count && p.Sucesos.Count == q.Sucesos.Count, $"(b) SUCESOS de los registros: {si} de {Math.Max(p.Sucesos.Count, q.Sucesos.Count)} identicos ({ana.Instancia} {p.Sucesos.Count}, {beto.Instancia} {q.Sucesos.Count}){Primera(p.Sucesos, q.Sucesos, si)}");
        numeros.Add($"tiradas_iguales={ti}/{Math.Max(p.Tiradas.Count, q.Tiradas.Count)} sucesos_iguales={si}/{Math.Max(p.Sucesos.Count, q.Sucesos.Count)}");
    }

    private sealed record PartidaEsperada(IReadOnlyList<int> Grupo, IReadOnlyDictionary<int, string> Nombres, IReadOnlyDictionary<int, string> Clases);

    private static PartidaEsperada? LeerPartida(string lab, string carpeta)
    {
        var texto = Lab(Path.Combine(lab, "estado_partida.py"), carpeta);
        try
        {
            using var doc = JsonDocument.Parse(texto);
            var nombres = new Dictionary<int, string>();
            var clases = new Dictionary<int, string>();
            foreach (var h in doc.RootElement.GetProperty("plantel").EnumerateArray())
            {
                var id = h.GetProperty("id").GetInt32();
                nombres[id] = h.GetProperty("nombre").GetString() ?? "";
                clases[id] = h.GetProperty("clase").GetString() ?? "";
            }

            var grupo = doc.RootElement.GetProperty("incursion").GetProperty("orden_grupo").EnumerateArray().OrderBy(g => g.GetProperty("posicion").GetInt32()).Select(g => g.GetProperty("id").GetInt32()).ToList();
            return grupo.Count > 0 ? new PartidaEsperada(grupo, nombres, clases) : null;
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            Decir("    estado_partida.py no dio lo esperado: " + (texto.Length > 200 ? texto[..200] : texto));
            return null;
        }
    }
}
