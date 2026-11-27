using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using DDCoop.Juego;

namespace DDCoop.E2eH3;

/// <summary>
/// [H4b] MODO MISION (`--modo mision`, lo lanza herramientas\e2e_h4\e2e_h4.ps1): la MISION cooperativa fuera de combate en
/// dos juegos reales. Ana (anfitrion, J1, juego P con `ruinas-entrada`) es la LIDER; Beto (J2, juego Q con otra partida)
/// llega por trasplante. Reparto J1 = H1 y H2, J2 = H7 y H8. La lider lleva la mision POR LA CONSOLA del demonio
/// (`intento ir rooG`, `intento curio aqui mano`...): la orden la ordena el Guardian y la APLICAN LOS DOS juegos por
/// entrada sintetica (DDCoop.Juego, JuegoEnMarchaMazmorra.cs). Los turnos de combate los juega el DUENO de cada heroe
/// en SU juego por el camino del jugador (como e2e_h3). Ruta: rooH (entrada) -> corH (curiosidad `sconce`) -> rooG
/// (combate + curiosidad `tutorial_shovel`) -> corG (escombros + combate) -> rooD -> RETIRADA al pueblo (Ruinas es una
/// mision corta: no admite acampada; completarla pide 7 de 8 salas). A mitad, en la orden de lider `--en-orden`, se
/// estropea el generador `rules` de Beto justo despues de sellar: la barrera siguiente lo tiene que cantar y reparar.
/// </summary>
internal static partial class Programa
{
    /// <summary>La ruta de la mision de la prueba y las curiosidades de sala que se abren por el camino.</summary>
    private sealed class PlanDeMision
    {
        public string[] Ruta { get; set; } = ["rooH", "rooG", "rooD"];
        public Dictionary<string, string> CuriosDeSala { get; set; } = new() { ["rooG"] = "tutorial_shovel" };
        public string EleccionDeTrampa { get; set; } = "desarmar";
        public HashSet<string> CuriosHechos { get; } = new();
        public int Paso { get; set; }
        public string Destino { get; set; } = "";
    }

    /// <summary>Que ordena la LIDER en ese punto (por su clase y por lo que el juego dice de donde esta). Null = no lo se.</summary>
    private static string? DecidirLider(string punto, string detalle, PlanDeMision plan)
    {
        switch (punto)
        {
            case "CuriosidadPendiente": return "curio aqui mano";
            case "BotinPendiente": return "botin coger";
            case "ObstaculoPendiente": return "obstaculo pala";
            case "HambrePendiente": return "hambre comer";
            case "TrampaPendiente": return "trampa " + plan.EleccionDeTrampa;   // [H4c] una trampa VISTA: desarmar (o pisar)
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
        string zona = Regex.Match(detalle, @"\b(roo\w|co[A-Za-z]\w*)").Groups[1].Value;
        if (zona.StartsWith("co", StringComparison.Ordinal)) return plan.Destino.Length > 0 ? "ir " + plan.Destino : null;   // tras recargar a mitad de pasillo: seguir
        int i = Array.IndexOf(plan.Ruta, zona);
        if (i < 0) return null;
        plan.Paso = i;
        if (plan.CuriosDeSala.TryGetValue(zona, out string? curio) && plan.CuriosHechos.Add(zona)) return $"curio {curio} mano";
        if (i == plan.Ruta.Length - 1) return "retirar";
        plan.Destino = plan.Ruta[i + 1];
        return "ir " + plan.Destino;
    }

    private static int Mision(string proyecto, string lab, string pasada, bool provocar, int enOrden, int esperaMemoria, int plazoBarrera, string agente,
        string estadoP = "", string destinoInicial = "", string planDeMision = "corta", string ruta = "", string eleccionDeTrampa = "desarmar", string eleccionDeHambre = "comer")
    {
        // [H4c] PLAN «fin»: la ruta corta de salas que se le de (`--ruta rooX,rooY`) desde un estado dado: en la ultima sala
        // la mision queda COMPLETADA y la lider da FIN (volver al pueblo); si no saliera la ventana, se retira.
        bool alFin = planDeMision == "fin";
        // [H4c] PLAN «trampa»: igual, desde un estado con una trampa VISTA por delante: la lider la DESARMA.
        bool deTrampa = planDeMision == "trampa";
        bool media = planDeMision == "media";                               // [H4c] la mision MEDIANA (MisionMedia.cs)
        if (media && estadoP.Length == 0) estadoP = Path.Combine(proyecto, "herramientas", "e2e_h4", "estados", "ruinas-media-entrada");
        string exe = Path.Combine(proyecto, "src", "DDCoop.Demonio", "bin", "Debug", "net9.0-windows", "DDCoop.Demonio.exe");
        string plantillas = Path.Combine(lab, "plantillas");
        string perfilP = Path.Combine(lab, "usuarios", "P", "Documents", "Darkest", "profile_0"), perfilQ = Path.Combine(lab, "usuarios", "Q", "Documents", "Darkest", "profile_0");
        var geo = new GeometriaDeCombate(1280);
        var numeros = new List<string>();
        Decir($"=== e2e_h4{(media ? "b" : "")}: MISION {(media ? "MEDIANA (acampada, objeto, trampa, hambre)" : "corta")} cooperativa fuera de combate en {(_solo ? "UN juego real (P)" : "dos juegos reales (P y Q)")} ({DateTime.Now:yyyy-MM-dd HH:mm:ss}); fallo provocado: {(provocar ? "derivar rules en la orden de lider " + enOrden : "ninguno")} ===");
        foreach (string f in new[] { exe, agente, Path.Combine(plantillas, "menu.bin"), Path.Combine(plantillas, "combate_mision_completa.bin"), Path.Combine(lab, "lab.py") })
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
        System.Text.Json.JsonElement? r;
        if (estadoP.Length > 0)
        {
            // [H4b] Arrancar desde una partida dada (p. ej. `herramientas\e2e_h4\estados\escombros-tras-recargar`): lo que
            // habia en P se APARTA a usuarios/P/anteriores/<UTC>-e2e_h4 (se mueve, no se borra), como hace lab.py.
            if (Directory.Exists(perfilP))
                Directory.Move(perfilP, Path.Combine(lab, "usuarios", "P", "anteriores", DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-e2e_h4"));
            Directory.CreateDirectory(perfilP);
            foreach (string f in Directory.GetFiles(estadoP)) File.Copy(f, Path.Combine(perfilP, Path.GetFileName(f)));
            Bien($"P: partida de {estadoP} instalada (lo que habia, apartado en usuarios/P/anteriores)");
        }
        else
        {
            r = LabJson("instantanea", "restaurar", "P", "ruinas-entrada");
            if (!Comprobar(r is not null && r.Value.GetProperty("identica").GetBoolean(), "P: instantanea ruinas-entrada restaurada (lo que habia, apartado)")) return 3;
        }

        r = LabJson("instantanea", "restaurar", "Q", "pueblo-semana1");
        if (!Comprobar(r is not null && r.Value.GetProperty("identica").GetBoolean(), "Q: instantanea pueblo-semana1 restaurada (OTRA partida, sin incursion)")) return 3;
        Comprobar(File.Exists(Path.Combine(perfilP, "persist.raid.json")) && !File.Exists(Path.Combine(perfilQ, "persist.raid.json")), "la partida de la mazmorra SOLO esta en P");
        var huella = LabJson("huella");
        if (!Comprobar(huella is not null && huella.Value.GetProperty("huella").GetString() == HuellaReal && huella.Value.GetProperty("ficheros").GetInt32() == 51,
                $"huella de las partidas REALES antes: {huella?.GetProperty("huella").GetString()} ({huella?.GetProperty("ficheros").GetInt32()} ficheros)")) { Decir("    LA HUELLA REAL NO ES LA ESPERADA: no se lanza nada."); return 3; }

        var comunes = new[] { "--juego-plantillas", plantillas, "--juego-agente", agente, "--juego-semilla", "12345", "--juego-ventana", "6000,200", "--juego-trazas", "--vida-maxima", "5400" };
        Demonio? ana = null, beto = null;
        bool empezo = false, cerrada = false, provocado = false, reparado = false, provocadoPresentacion = false;
        int seqPresentacion = -1;
        double reparacionS = -1;
        var relojTotal = Stopwatch.StartNew();
        var plan = new PlanDeMision { Destino = destinoInicial };
        if (ruta.Length > 0) plan.Ruta = ruta.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (alFin || deTrampa) plan.CuriosDeSala = new();
        plan.EleccionDeTrampa = eleccionDeTrampa;
        var planMedia = new PlanMedia { Destino = destinoInicial, Hambre = eleccionDeHambre };
        var intentosDeAcampada = new Dictionary<int, int>();
        var acampada = new List<string>();
        var puntosDeLider = new List<string>();
        var ordenes = new List<string>();
        int acciones = 0, ordenesDeLider = 0, noAplicadas = 0;
        try
        {
            // --- 2. Ana: anfitriona y LIDER, con su juego (P) en la sala de entrada ---
            Decir("[2] Ana (anfitrion, J1, LIDER): demonio + juego P; entra en su mazmorra (sala de entrada rooH)");
            if (!EsperarMemoria("Ana", esperaMemoria, holgura: !_solo)) return 3;
            empezo = true;
            ana = new Demonio("Ana", "P", exe, new[] { "anfitrion", "--nombre", "Ana", "--datos", Path.Combine(pasada, "ana"), "--escucha", "127.0.0.1:0",
                "--juego-raiz", Path.Combine(lab, "raices", "P"), "--juego-usuario", Path.Combine(lab, "usuarios", "P"), "--juego-entrar", "--plazo-barrera", plazoBarrera.ToString(CultureInfo.InvariantCulture) }.Concat(comunes), lab);
            var m = ana.Esperar(@"^EVT JUEGO_LANZADO pid=(\d+) segundos=(\S+) ", 0, 180, "^EVT JUEGO_NO_LANZADO ") ?? throw new Abortar("Ana no lanzo su juego.");
            Bien($"Ana lanzo su juego: pid {m.M.Groups[1].Value} en {m.M.Groups[2].Value} s");
            m = ana.Esperar(@"^EVT JUEGO_DENTRO segundos=(\S+) donde=""([^""]*)""", 0, 300, "^EVT JUEGO_NO_LANZADO ") ?? throw new Abortar("Ana no entro en su campana.");
            Bien($"Ana esta dentro de su mazmorra en {m.M.Groups[1].Value} s: {m.M.Groups[2].Value}");
            m = ana.Esperar(@"^EVT ESCUCHANDO en=127\.0\.0\.1:(\d+)$", 0, 60) ?? throw new Abortar("Ana no llego a escuchar.");
            int puerto = int.Parse(m.M.Groups[1].Value);

            if (!_solo)
            {
                // --- 3. Beto se une: le llega la partida de Ana POR TRASPLANTE ---
                Decir("[3] Beto (unirse, J2): demonio + juego Q (otra partida); llega a la mazmorra por trasplante");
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
            }

            // --- 4. Reparto, token de LIDER y apertura ---
            Decir(_solo ? "[4] MODO DE UN SOLO JUEGO: todos los heroes son de J1; lider J1; apertura" : "[4] Reparto (J1 = H1 y H2; J2 = H7 y H8), token de LIDER (J1) y apertura de la expedicion");
            int antesDeAbrir = ana.Cuantas, antesDeAbrirB = beto?.Cuantas ?? 0;
            string repartoTexto = _solo ? "H1=J1 H2=J1 H7=J1 H8=J1" : "H1=J1 H2=J1 H7=J2 H8=J2";
            ana.Escribir(_solo ? "reparto J1=1,2,7,8" : "reparto J1=1,2 J2=7,8");
            _ = ana.Esperar(@"^EVT EXPEDICION abierta=no .* reparto=""" + repartoTexto + @"""", antesDeAbrir, 30) ?? throw new Abortar("Ana no fijo el reparto.");
            ana.Escribir("lider J1");
            _ = ana.Esperar(@"^EVT LIDER lider=J1$", antesDeAbrir, 30) ?? throw new Abortar("Ana no fijo el token de lider.");
            if (beto is not null) Comprobar(beto.Esperar(@"^EVT LIDER lider=J1$", antesDeAbrirB, 30, callado: true) is not null, "Beto tambien ve el token de LIDER en J1 (registro ordenado)");
            var relojAbrir = Stopwatch.StartNew();
            ana.Escribir("expedicion abrir");
            m = ana.Esperar(@"^EVT EXPEDICION_(EN_MARCHA|NO_ABIERTA) detalle=""(.*)""", antesDeAbrir, 400) ?? throw new Abortar("la expedicion no se abrio.");
            if (m.M.Groups[1].Value != "EN_MARCHA") throw new Abortar("la expedicion no se abrio: " + m.M.Groups[2].Value);
            Bien($"expedicion en marcha en {relojAbrir.Elapsed.TotalSeconds:0.0} s (ronda 1 de sincronizacion: recargan los dos juegos): {m.M.Groups[2].Value}");
            numeros.Add($"apertura_s={relojAbrir.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture)}");
            var alineacion = ana.Esperar(@"^EVT (BARRERAS_IGUALES ronda=1 punto=0 .* juegos=" + (_solo ? 1 : 2) + @" clase=(\S+)|DESINCRONIZACION )", antesDeAbrir, 180);
            Comprobar(alineacion is not null && alineacion.Value.M.Value.StartsWith("EVT BARRERAS_IGUALES", StringComparison.Ordinal),
                $"tras sincronizar, los juegos estan en el mismo punto ({alineacion?.M.Groups[2].Value}): mismos generadores y misma huella de estado (barrera de alineacion)");

            // --- 5. La MISION: la lider decide cada punto de mazmorra; cada turno de combate, su dueno ---
            Decir("[5] LA MISION: la LIDER (Ana) ordena por consola; los DOS juegos aplican; cada combate lo juegan los duenos en SU juego");
            var actuaciones = new Dictionary<int, int>();
            var tipos = new HashSet<string>();
            int desdeAna = antesDeAbrir;
            var relojMision = Stopwatch.StartNew();
            while (!cerrada && relojMision.Elapsed.TotalMinutes < 45 && ordenesDeLider + acciones < 200)
            {
                var ev = ana.Esperar(@"^EVT (TURNO_LIDER turno=(\d+) lider=(J\d) punto=(\S+) seq=(\d+) mio=(si|no)|TURNO turno=(\d+) actor=H(\d+) dueno=(J\d) seq=(\d+)|EXPEDICION abierta=no mision=[1-9]|EXPEDICION_DETENIDA.*)", desdeAna, plazoBarrera + 300)
                         ?? throw new Abortar("ni turno de lider, ni turno de heroe, ni cierre de la mision.");
                desdeAna = ev.I + 1;
                if (ev.M.Value.StartsWith("EVT EXPEDICION abierta=no", StringComparison.Ordinal)) { cerrada = true; Bien($"la MISION se cerro: {ev.M.Value}"); break; }
                if (ev.M.Value.StartsWith("EVT EXPEDICION_DETENIDA", StringComparison.Ordinal)) throw new Abortar("la expedicion se detuvo: " + ev.M.Value);

                if (ev.M.Groups[7].Success)
                {
                    // Un turno de HEROE: lo decide su dueno EN SU juego (la misma politica y el mismo camino que e2e_h3).
                    int numTurno = int.Parse(ev.M.Groups[7].Value), heroe = int.Parse(ev.M.Groups[8].Value);
                    string dueno = ev.M.Groups[9].Value;
                    var suyo = dueno == "J1" ? ana : beto ?? ana;
                    _ = suyo.Esperar($@"^EVT TURNO turno={numTurno} actor=H{heroe} dueno={dueno} .* mio=si", 0, 30) ?? throw new Abortar($"{suyo.Nombre} no vio su turno {numTurno}.");
                    Thread.Sleep(250);
                    // [H4c] Un sub-turno de ACAMPADA (el punto lo dice el juego del dueno): lo decide el dueno por su consola.
                    if (suyo.Pares("punto", "PUNTO").GetValueOrDefault("clase") == "TurnoDeCampamento")
                    {
                        if (!JugarTurnoDeAcampada(ana, beto, suyo, numTurno, heroe, dueno, plazoBarrera, intentosDeAcampada, acampada, ref reparado, ref reparacionS))
                            throw new Abortar($"turno de acampada {numTurno} de H{heroe}: el Guardian no ordeno la habilidad de su dueno.");
                        continue;
                    }

                    if (!JugarTurnoDeMision(ana, beto, suyo, geo, numTurno, heroe, dueno, actuaciones, tipos, plazoBarrera, ref reparado, ref reparacionS, provocado))
                        throw new Abortar($"turno {numTurno} de H{heroe}: ninguna jugada de la politica llego a ordenarse.");
                    acciones++;
                    continue;
                }

                // Un turno de LIDER: donde esta el grupo (lo dice el juego de Ana) y que se ordena.
                int turno = int.Parse(ev.M.Groups[2].Value);
                string punto = ev.M.Groups[4].Value;
                if (ev.M.Groups[6].Value != "si") throw new Abortar($"el turno de lider {turno} no es de Ana (lider {ev.M.Groups[3].Value}).");
                var p = ana.Pares("punto", "PUNTO");
                string detalle = Regex.Match(ana.Lineas.LastOrDefault(l => l.StartsWith("EVT PUNTO ", StringComparison.Ordinal)) ?? "", @"detalle=""([^""]*)""").Groups[1].Value;
                string? orden = media ? DecidirLiderMedia(punto, detalle, planMedia) : DecidirLider(punto, detalle, plan);
                puntosDeLider.Add(punto);
                if (orden is null) throw new Abortar($"no se que ordenar en el punto {punto} («{detalle}»)");
                if (provocar && !provocado && beto is not null && ordenesDeLider + 1 == enOrden)
                {
                    provocado = beto.Orden("fallo derivar rules", "^EVT FALLO_PROVOCADO (.*)$", 30) is not null;
                    Decir($"    PROVOCADO en el juego de Beto para la orden de lider {enOrden}: basura en su generador rules justo despues de sellar");
                }

                // [H4b] MEDIDA: basura en el generador de PRESENTACION de Beto en la orden que lleva del pasillo a rooG
                // (andar, puerta, entrar, empezar el combate): la barrera NO debe cantarla y nada mas debe cambiar.
                bool estaEsLaDePresentacion = false;
                if (beto is not null && !provocadoPresentacion && orden == "botin coger" && (reparado || !provocar) && punto == "BotinPendiente")
                {
                    provocadoPresentacion = beto.Orden("fallo derivar presentacion", "^EVT FALLO_PROVOCADO (.*)$", 30) is not null;
                    estaEsLaDePresentacion = provocadoPresentacion;
                    Decir("    PROVOCADO en el juego de Beto para esta orden: basura en su generador PRESENTACION justo despues de sellar (no debe cantarse)");
                }

                int lineasAna = ana.Cuantas, lineasBeto = beto?.Cuantas ?? 0;
                var reloj = Stopwatch.StartNew();
                ana.Escribir("intento " + orden);
                var commit = ana.Esperar(@"^EVT (COMMIT seq=(\d+) turno=" + turno + @" origen=J1 accion=""([^""]*)"".*|INTENTO_RECHAZADO turno=" + turno + " (.*)|ORDEN_FALLIDA (.*))$", lineasAna, 30, callado: true);
                if (commit is null || !commit.Value.M.Groups[2].Success)
                    throw new Abortar($"la orden de lider «{orden}» en {punto} no se ordeno: {commit?.M.Value ?? "sin respuesta"}");
                int seq = int.Parse(commit.Value.M.Groups[2].Value);
                if (estaEsLaDePresentacion) seqPresentacion = seq;
                ordenesDeLider++;
                ordenes.Add(commit.Value.M.Groups[3].Value);
                var apA = ana.Esperar($@"^EVT ACCION_(APLICADA|NO_APLICADA) seq={seq}\b(.*)$", lineasAna, plazoBarrera + 120, callado: true);
                var apB = beto is null ? apA : beto.Esperar($@"^EVT ACCION_(APLICADA|NO_APLICADA) seq={seq}\b(.*)$", lineasBeto, plazoBarrera + 120, callado: true);
                bool ningunaAplicada = apA?.M.Groups[1].Value == "NO_APLICADA" && apB?.M.Groups[1].Value == "NO_APLICADA";
                var fin = ningunaAplicada ? null : ana.Esperar($@"^EVT (BARRERAS_IGUALES ronda=(\d+) punto=(\d+) seq={seq} juegos={(_solo ? 1 : 2)} clase=(\S+) actor=(\S+)|DESINCRONIZACION seq={seq} ronda=(\d+) punto=(\d+) jugador=(\S+) clase=(\S+) causa=(\S+) .*)$", lineasAna, plazoBarrera + 180, callado: true);
                string como = fin is null ? (ningunaAplicada ? "NINGUN JUEGO LA APLICO (se vuelve a conceder el turno)" : "SIN VEREDICTO") : fin.Value.M.Groups[2].Success ? $"barreras iguales -> {fin.Value.M.Groups[4].Value}" : $"DESINCRONIZACION de {fin.Value.M.Groups[8].Value}: {fin.Value.M.Groups[9].Value} ({fin.Value.M.Groups[10].Value})";
                Decir($"    orden {ordenesDeLider} (seq {seq}, turno {turno}) en {punto} «{detalle}»: {commit.Value.M.Groups[3].Value}  aplicada A={apA?.M.Groups[1].Value ?? "?"} B={apB?.M.Groups[1].Value ?? "?"} en {(apA is null ? -1 : (apA.Value.Hora - DateTime.Now.AddMilliseconds(-reloj.ElapsedMilliseconds)).TotalMilliseconds):0} ms; {como} a los {reloj.Elapsed.TotalSeconds:0.0} s");
                if (apA is not null && apA.Value.M.Groups[1].Value != "APLICADA") Decir($"      Ana no la aplico: {apA.Value.M.Groups[2].Value.Trim()}");
                bool esLaProvocada = provocado && ordenesDeLider == enOrden && !reparado;
                if (apA is null || apB is null) Fallo($"orden {seq}: no contestaron los dos a la aplicacion");
                else if ((apA.Value.M.Groups[1].Value != "APLICADA" || apB.Value.M.Groups[1].Value != "APLICADA") && !esLaProvocada
                         && !(media && ningunaAplicada && (orden.StartsWith("objeto ", StringComparison.Ordinal) || orden == "antorcha")))
                    Fallo($"orden {seq} «{commit.Value.M.Groups[3].Value}»: no se aplico en los dos juegos (Ana {apA.Value.M.Groups[1].Value}{apA.Value.M.Groups[2].Value}; Beto {apB.Value.M.Groups[1].Value})");
                // Si NINGUN juego la aplico, el coordinador no compara barreras: vuelve a conceder el turno (se sigue).
                if (fin is null && apA?.M.Groups[1].Value == "NO_APLICADA" && apB?.M.Groups[1].Value == "NO_APLICADA")
                {
                    // [H4c] Un objeto que ahora no se puede gastar en ESE heroe (o la antorcha con la luz al maximo) dice que no
                    // en los dos juegos por igual: el plan prueba con el siguiente; no es un atasco.
                    if (media && (orden.StartsWith("objeto ", StringComparison.Ordinal) || orden == "antorcha"))
                    {
                        planMedia.Notas.Add($"«{orden}» no aplicable en ninguno de los dos juegos: {apA.Value.M.Groups[2].Value.Trim()}");
                        continue;
                    }

                    if (++noAplicadas >= 3) throw new Abortar($"tres ordenes de lider que ningun juego aplico (la ultima, seq {seq}).");
                    continue;
                }

                if (media && orden.StartsWith("objeto ", StringComparison.Ordinal)) planMedia.ObjetoHecho = true;

                if (fin is null) throw new Abortar($"orden {seq}: el Guardian no dio veredicto de las barreras.");
                if (seq == seqPresentacion)
                    Comprobar(fin.Value.M.Groups[2].Success, $"(e') basura en el generador de PRESENTACION de Beto (seq {seq}): la barrera {(fin.Value.M.Groups[2].Success ? "NO la canta" : "la CANTA")} (se sella en cada COMMIT; no se compara)");
                if (fin.Value.M.Groups[2].Success)
                {
                    if (esLaProvocada) Fallo($"orden {seq}: se provoco un fallo en el juego de Beto y el Guardian NO lo canto en esa barrera");
                    continue;
                }

                var d = fin.Value;
                Comprobar(esLaProvocada, $"(e) el Guardian canta una desincronizacion EN LA BARRERA de la orden provocada (seq {seq}): jugador {d.M.Groups[8].Value}, clase {d.M.Groups[9].Value}, causa {d.M.Groups[10].Value}");
                Comprobar(d.M.Groups[8].Value == "J2", "(e) atribuida al juego que la tenia: J2 (Beto)");
                foreach (string l in ana.Lineas.Skip(d.I).TakeWhile(x => x.StartsWith("EVT DESINCRONIZACION", StringComparison.Ordinal))) Decir("        " + (l.Length > 330 ? l[..330] + "..." : l));
                if (!Reparacion(ana, beto, d.I, seq, ref reparado, ref reparacionS)) throw new Abortar("la reparacion no termino.");
                numeros.Add($"reparacion_s={reparacionS.ToString("0.0", CultureInfo.InvariantCulture)}");
            }

            Comprobar(cerrada, $"la mision termino y la expedicion se cerro sola al llegar al PUEBLO ({ordenesDeLider} ordenes de lider, {acciones} acciones de combate, {relojMision.Elapsed.TotalSeconds:0} s)");
            numeros.Add($"mision_s={relojMision.Elapsed.TotalSeconds:0} ordenes_lider={ordenesDeLider} acciones_combate={acciones}");
            if (provocar && !_solo) Comprobar(provocado && reparado, "(e) la desincronizacion provocada se detecto y se reparo, y la mision siguio hasta el final");
            if (!cerrada)
            {
                int antes = ana.Cuantas;
                ana.Escribir("expedicion cerrar");
                _ = ana.Esperar(@"^EVT EXPEDICION abierta=no ", antes, 30, callado: true);
            }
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
        var demonios = new[] { ana, beto }.Where(x => x is not null).Select(x => x!).ToArray();
        foreach (var dd in demonios) File.WriteAllLines(Path.Combine(pasada, $"salida-{dd.Nombre}.txt"), dd.Lineas, new UTF8Encoding(false));
        Decir("    ordenes de lider ordenadas: " + string.Join(" | ", ordenes));
        var tiposDeOrden = ordenes.Select(o => o.Split(' ')[0]).ToHashSet();
        if (alFin)
        {
            Comprobar(tiposDeOrden.Contains("IrASala") && tiposDeOrden.Contains("FinDeMision"), $"(l) la mision quedo COMPLETADA y la lider dio FIN (tipos de orden: {string.Join(", ", tiposDeOrden.OrderBy(x => x))})");
        }
        else if (deTrampa)
        {
            string diagAna = Path.Combine(pasada, "ana", "demonio.log");
            string[] lineasDiag = File.Exists(diagAna) ? File.ReadAllLines(diagAna) : [];
            bool hecho = eleccionDeTrampa == "pisar"
                ? lineasDiag.Any(l => l.Contains("se pisa a sabiendas", StringComparison.Ordinal)) && lineasDiag.Any(l => l.Contains("trampa pisada", StringComparison.Ordinal))
                : lineasDiag.Any(l => l.Contains("trampa DESARMADA", StringComparison.Ordinal) || l.Contains("desarmar FALLO", StringComparison.Ordinal));
            Comprobar(tiposDeOrden.Contains("Trampa") && hecho, $"(i) la lider ordeno {(eleccionDeTrampa == "pisar" ? "PISAR" : "DESARMAR")} la trampa vista y el juego lo hizo (tipos de orden: {string.Join(", ", tiposDeOrden.OrderBy(x => x))})");
        }
        else
        {
            Comprobar(new[] { "IrASala", "Curio", "Botin" }.All(t => tiposDeOrden.Any(o => o.StartsWith(t, StringComparison.Ordinal))),
                $"la mision paso por navegacion, curiosidad y botin (tipos de orden: {string.Join(", ", tiposDeOrden.OrderBy(x => x))})");
            Comprobar(puntosDeLider.Any(x => x == "CuriosidadPendiente") || ordenes.Any(o => o.StartsWith("Curio", StringComparison.Ordinal)), "al menos una curiosidad resuelta por orden del lider");
        }
        if (!(alFin || deTrampa) || acciones > 0) Comprobar(acciones > 0, $"hubo combate por el camino ({acciones} acciones de heroe, cada una de su dueno)");
        if (ana is not null && beto is not null)
        {
            var ca = ana.Lineas.Where(l => l.StartsWith("EVT COMMIT ", StringComparison.Ordinal)).ToList();
            var cb = beto.Lineas.Where(l => l.StartsWith("EVT COMMIT ", StringComparison.Ordinal)).ToList();
            Comprobar(ca.Count > 0 && ca.SequenceEqual(cb), $"(a) los dos procesos tienen los MISMOS {ca.Count} COMMIT, identicos y en el mismo orden (seq, turno, origen, accion y conjunto de generadores a sellar)");
            var seqs = ca.Select(l => int.Parse(Regex.Match(l, @"seq=(\d+)").Groups[1].Value)).ToList();
            Comprobar(seqs.SequenceEqual(Enumerable.Range(1, seqs.Count)), $"(a) seq sin huecos: 1..{seqs.Count}");
            var deMazmorra = ca.Where(l => !Regex.IsMatch(l, @"accion=""(Habilidad|Pasar|Mover|Campamento) H")).ToList();
            Comprobar(deMazmorra.All(l => l.Contains(" origen=J1 ", StringComparison.Ordinal)), $"(a) las {deMazmorra.Count} ordenes de mazmorra las dio la LIDER (J1)");
            var deCombate = ca.Except(deMazmorra).Select(l => (Origen: Regex.Match(l, @"origen=(J\d)").Groups[1].Value, Heroe: int.Parse(Regex.Match(l, @"accion=""\w+ H(\d+)").Groups[1].Value))).ToList();
            Comprobar(deCombate.All(x => x.Origen == (x.Heroe is 1 or 2 ? "J1" : "J2")), $"(a) cada accion de combate o de ACAMPADA la decidio el dueno de ese heroe (J1: {deCombate.Count(x => x.Origen == "J1")}; J2: {deCombate.Count(x => x.Origen == "J2")})");
            if (media) ComprobarPlanMedia(ca, ana, beto, pasada, planMedia, acampada, numeros);
            static Dictionary<int, string> Aplicadas(Demonio dd) => dd.Lineas.Select(l => Regex.Match(l, @"^EVT ACCION_(APLICADA|NO_APLICADA) seq=(\d+)")).Where(x => x.Success).GroupBy(x => int.Parse(x.Groups[2].Value)).ToDictionary(g => g.Key, g => g.Last().Groups[1].Value);
            var aa = Aplicadas(ana);
            var ab = Aplicadas(beto);
            int ambas = seqs.Count(s => aa.GetValueOrDefault(s) == "APLICADA" && ab.GetValueOrDefault(s) == "APLICADA");
            Comprobar(ambas >= seqs.Count - (provocado ? 1 : 0), $"(a) {ambas} de {seqs.Count} ordenes se aplicaron en los DOS juegos (ACCION_APLICADA en cada proceso)");

            static Dictionary<string, string> Barreras(Demonio dd) => dd.Lineas.Select(l => Regex.Match(l, @"^EVT BARRERA_MIA ronda=(\d+) punto=(\d+) (.*)$")).Where(x => x.Success)
                .GroupBy(x => x.Groups[1].Value + "/" + x.Groups[2].Value).ToDictionary(g => g.Key, g => g.Last().Groups[3].Value);
            var ba = Barreras(ana);
            var bb = Barreras(beto);
            var cantadas = ana.Lineas.Select(l => Regex.Match(l, @"^EVT DESINCRONIZACION seq=\d+ ronda=(\d+) punto=(\d+) ")).Where(x => x.Success).Select(x => x.Groups[1].Value + "/" + x.Groups[2].Value).ToHashSet();
            int iguales = 0, comparadas = 0, estadoIgual = 0, resumenIgual = 0;
            var distintas = new List<string>();
            var soloPresentacion = new List<string>();
            var clasesComparadas = new HashSet<string>();
            foreach (var (clave, lineaA) in ba.OrderBy(k => int.Parse(k.Key.Split('/')[0])).ThenBy(k => int.Parse(k.Key.Split('/')[1])))
            {
                if (!bb.TryGetValue(clave, out string? lineaB)) { if (!cantadas.Contains(clave)) distintas.Add(clave + " (Beto no la mando)"); continue; }
                comparadas++;
                string Campo(string l, string c) => Regex.Match(l, c + @"=(\S+)").Groups[1].Value;
                bool alineacionDelPunto = clave.EndsWith("/0", StringComparison.Ordinal);
                string sinResumen(string l) => Regex.Replace(l, @"resumen=\S+", "resumen=-");
                // [H4b] Como el Guardian: el generador de PRESENTACION se sella pero no se compara (ConjuntoDeAzar.SeComparaEnLaBarrera).
                string sinPresentacion(string l) => Regex.Replace(l, @" presentacion=\d+", "");
                bool igual = alineacionDelPunto ? sinResumen(sinPresentacion(lineaA)) == sinResumen(sinPresentacion(lineaB)) : sinPresentacion(lineaA) == sinPresentacion(lineaB);
                if (igual && Campo(lineaA, "presentacion") != Campo(lineaB, "presentacion")) soloPresentacion.Add($"{clave} (seq {Campo(lineaA, "seq")}, {Campo(lineaA, "clase")})");
                if (igual) { iguales++; clasesComparadas.Add(Campo(lineaA, "clase")); }
                else if (!cantadas.Contains(clave)) distintas.Add($"{clave}: Ana «{lineaA}» / Beto «{lineaB}»");
                if (Campo(lineaA, "estado") == Campo(lineaB, "estado")) estadoIgual++;
                if (alineacionDelPunto || Campo(lineaA, "resumen") == Campo(lineaB, "resumen")) resumenIgual++;
            }

            foreach (string dif in distintas) Fallo("barreras distintas SIN que el Guardian lo cantara: " + (dif.Length > 500 ? dif[..500] : dif));
            Comprobar(distintas.Count == 0 && comparadas > 0, $"(b)(c) barreras IDENTICAS en {iguales} de {comparadas} puntos (clases: {string.Join(", ", clasesComparadas.OrderBy(x => x))}); las que difieren son las {cantadas.Count} cantadas");
            Comprobar(resumenIgual >= comparadas - cantadas.Count, $"(b) resumen del tramo (zonas, baldosas, puertas, botin, combate) igual en {resumenIgual} de {comparadas} puntos");
            Comprobar(estadoIgual >= comparadas - cantadas.Count, $"(c) huella de estado (partida en disco normalizada + battle) igual en {estadoIgual} de {comparadas} puntos");
            Decir($"    puntos en que las barreras de los dos juegos difieren SOLO en el generador de presentacion (no se compara): {soloPresentacion.Count}{(soloPresentacion.Count > 0 ? " -> " + string.Join(", ", soloPresentacion) : "")}");
            if (provocadoPresentacion)
                Comprobar(soloPresentacion.Any(s => s.Contains($"(seq {seqPresentacion},", StringComparison.Ordinal)),
                    $"(e') la basura en presentacion de Beto SI llego a su barrera (seq {seqPresentacion}: misma barrera salvo presentacion) y nada mas cambio");
            Comprobar(cantadas.Count == (provocar ? 1 : 0), $"desincronizaciones cantadas: {cantadas.Count} (provocadas: {(provocar ? 1 : 0)}); ni falsos positivos ni negativos");
            Comprobar(!ana.Lineas.Concat(beto.Lineas).Any(l => l.StartsWith("EVT EXPEDICION_DETENIDA", StringComparison.Ordinal)), "la expedicion no se detuvo en ningun momento");
            Comprobar(beto.Lineas.Any(l => Regex.IsMatch(l, "^EVT EXPEDICION abierta=no mision=[1-9]")), "(d) Beto tambien vio cerrarse la mision (registro ordenado)");
            CompararRegistrosDeMision(lab, pasada, ana, beto, numeros);
            numeros.Add(CompararContadores(pasada));
        }
        else if (ana is not null)
        {
            Decir("    MODO DE UN SOLO JUEGO: no hay nada que comparar entre dos procesos (a, b, c). Se comprueba el juego de Ana contra su registro y su partida.");
            CompararRegistrosDeMision(lab, pasada, ana, null, numeros);
            if (media) ComprobarPlanMedia(ana.Lineas.Where(l => l.StartsWith("EVT COMMIT ", StringComparison.Ordinal)).ToList(), ana, null, pasada, planMedia, acampada, numeros);
        }

        // (f) Todo termino solo.
        Decir("[9] (f) Nada queda vivo y la huella real no cambia");
        foreach (var dd in demonios)
        {
            Comprobar(dd.Proceso.HasExited && dd.Proceso.ExitCode == 0, $"el demonio de {dd.Nombre} (pid {dd.Proceso.Id}) termino solo, codigo {(dd.Proceso.HasExited ? dd.Proceso.ExitCode.ToString() : "SIGUE VIVO")}");
            Comprobar(dd.Lineas.Contains("EVT JUEGO_CERRADO ok=si") && dd.Lineas.Contains("EVT FIN codigo=0"), $"{dd.Nombre} cerro su juego con WM_CLOSE (EVT JUEGO_CERRADO ok=si) y dijo EVT FIN codigo=0");
            foreach (uint pid in dd.PidsAnteriores.Append(dd.PidJuego).Where(x => x != 0))
            {
                var reloj = Stopwatch.StartNew();
                bool vivo = true;
                while (vivo && reloj.Elapsed.TotalSeconds < 30) { try { using var proc = Process.GetProcessById((int)pid); vivo = proc.ProcessName == "Darkest" && !proc.HasExited; } catch (ArgumentException) { vivo = false; } if (vivo) Thread.Sleep(200); }
                if (vivo) Fallo($"el juego de {dd.Nombre} (pid {pid}) SIGUE en la lista de procesos (no se mata)");
            }

            string registro = Path.Combine(pasada, dd.Nombre.ToLowerInvariant(), "demonio.log");
            if (File.Exists(registro)) Comprobar(!File.ReadLines(registro).Any(l => l.Contains(" ERROR ", StringComparison.Ordinal)), $"{dd.Nombre}: ninguna linea ERROR en su registro de diagnostico");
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
        if (Fallos.Count == 0 && _solo) { Decir("RESULTADO: BIEN (UN SOLO JUEGO: puntos de mazmorra, ordenes aplicadas en el juego real y barrera propia; NO acredita nada entre dos juegos)."); return 0; }
        if (Fallos.Count == 0) { Decir("RESULTADO: BIEN - mision cooperativa fuera de combate en dos juegos reales: la lider navega, resuelve curiosidades, botin y escombros, los duenos juegan los combates, y se vuelve al pueblo; mismas ordenes, misma huella en cada barrera; la desincronizacion provocada, detectada y reparada."); return 0; }
        Decir($"RESULTADO: FALLO ({Fallos.Count})");
        foreach (string f in Fallos) Decir("  - " + f);
        return 1;
    }

    /// <summary>Tras una desincronizacion cantada: decision, ronda de sincronizacion, reanudacion y barrera de alineacion.</summary>
    private static bool Reparacion(Demonio ana, Demonio? beto, int desde, int seq, ref bool reparado, ref double reparacionS)
    {
        var inicio = ana.En(desde).Hora;
        var rep = ana.Esperar(@"^EVT REPARACION numero=(\d+) decision=(\S+) modo=(\S+) seq=" + seq, desde, 30);
        Comprobar(rep is not null && rep.Value.M.Groups[2].Value == "Reparar", $"(e) decision: {rep?.M.Groups[2].Value} (reparacion {rep?.M.Groups[1].Value}, modo {rep?.M.Groups[3].Value})");
        var sinc = ana.Esperar(@"^EVT SINCRONIZANDO ronda=(\d+) motivo=Reparacion seq=" + seq + @" recargan=(\S+)", desde, 30);
        var reanA = ana.Esperar(@"^EVT REANUDADA ronda=(\d+) seq=" + seq, desde, 300);
        if (reanA is null) return false;
        var reanB = beto?.Esperar(@"^EVT REANUDADA ronda=" + reanA.Value.M.Groups[1].Value + " seq=" + seq, 0, 60);
        var alin = ana.Esperar(@"^EVT (BARRERAS_IGUALES ronda=" + reanA.Value.M.Groups[1].Value + @" punto=0 seq=" + seq + @" juegos=2 clase=(\S+) actor=(\S+)|DESINCRONIZACION .*)$", reanA.Value.I, 120);
        reparacionS = alin is null ? -1 : (alin.Value.Hora - inicio).TotalSeconds;
        reparado = alin is not null && alin.Value.M.Groups[2].Success;
        Comprobar(reanB is not null && reparado, $"(e) REPARADO SOLO: ronda {reanA.Value.M.Groups[1].Value} (recargan {sinc?.M.Groups[2].Value}), los dos reanudan en el MISMO seq {seq} y vuelven a coincidir ({alin?.M.Groups[2].Value})");
        Comprobar(reparacionS is > 0 and < 60, $"(e) duracion de la reparacion (de la desincronizacion a las barreras de alineacion iguales): {reparacionS:0.0} s");
        return true;
    }

    /// <summary>Un turno de heroe en la mision: el DUENO decide en SU juego (la misma politica y el mismo camino del jugador
    /// que la aceptacion del combate, sin el intento del que no tiene el turno).</summary>
    private static bool JugarTurnoDeMision(Demonio ana, Demonio? beto, Demonio suyo, GeometriaDeCombate geo, int numTurno, int heroe, string dueno,
        Dictionary<int, int> actuaciones, HashSet<string> tipos, int plazoBarrera, ref bool reparado, ref double reparacionS, bool provocado)
    {
        var actores = LeerActores(suyo.Orden("actores", "^EVT ACTORES ?(.*)$", 30)?.M.Groups[1].Value ?? "");
        var yo = actores.FirstOrDefault(a => a.EsHeroe && a.Guid == heroe) ?? throw new Abortar($"el heroe {heroe} no esta en la formacion de {suyo.Nombre}.");
        var jugador = suyo.DarJugador();
        foreach (var jugada in Opciones(yo, actores, actuaciones.GetValueOrDefault(heroe), faltaCura: false))
        {
            int lineasSuyas = suyo.Cuantas, lineasAna = ana.Cuantas, lineasBeto = beto?.Cuantas ?? 0;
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

                bool elegida = Elegida();
                foreach (string via in new[] { "tecla", "tecla", "icono" })
                {
                    if (elegida) break;
                    if (via == "tecla") jugador.Tecla(jugada.Ranura.ToString(CultureInfo.InvariantCulture));
                    else { var pi = geo.PuntoDeHabilidad(jugada.Ranura); jugador.Clic(pi.X, pi.Y); }
                    var hasta = DateTime.Now.AddMilliseconds(600);
                    do { Thread.Sleep(80); elegida = Elegida(); } while (!elegida && DateTime.Now < hasta);
                }

                if (!elegida) continue;
                var pa = geo.PuntoDeActor(jugada.Zona[0] == 'h', [jugada.Zona[1] - '0']);
                jugador.Clic(pa.X, pa.Y);
            }

            var visto = suyo.Esperar(@"^EVT (INTENTO turno=" + numTurno + @" accion=""([^""]*)""|CAPTURA_NO_INTERPRETADA detalle=""([^""]*)"")", lineasSuyas, 15, callado: true);
            if (visto is null || visto.Value.M.Groups[3].Success) { Thread.Sleep(400); continue; }
            var commit = ana.Esperar(@"^EVT (COMMIT seq=(\d+) turno=" + numTurno + @" origen=" + dueno + @" accion=""([^""]*)"" (.*)|INTENTO_RECHAZADO turno=" + numTurno + " (.*))$", lineasAna, 15, callado: true);
            if (commit is null || !commit.Value.M.Groups[2].Success) continue;
            int seq = int.Parse(commit.Value.M.Groups[2].Value);
            actuaciones[heroe] = actuaciones.GetValueOrDefault(heroe) + 1;
            var apA = ana.Esperar($@"^EVT ACCION_(APLICADA|NO_APLICADA) seq={seq}\b(.*)$", lineasAna, 90, callado: true);
            var apB = beto is null ? apA : beto.Esperar($@"^EVT ACCION_(APLICADA|NO_APLICADA) seq={seq}\b(.*)$", lineasBeto, 90, callado: true);
            var fin = ana.Esperar($@"^EVT (BARRERAS_IGUALES ronda=(\d+) punto=(\d+) seq={seq} juegos={(_solo ? 1 : 2)} clase=(\S+) actor=(\S+)|DESINCRONIZACION seq={seq} ronda=(\d+) punto=(\d+) jugador=(\S+) clase=(\S+) causa=(\S+) .*)$", lineasAna, plazoBarrera + 60, callado: true);
            string como = fin is null ? "SIN VEREDICTO" : fin.Value.M.Groups[2].Success ? $"barreras iguales -> {fin.Value.M.Groups[4].Value} {fin.Value.M.Groups[5].Value}" : $"DESINCRONIZACION de {fin.Value.M.Groups[8].Value}: {fin.Value.M.Groups[9].Value} ({fin.Value.M.Groups[10].Value})";
            Decir($"    combate: accion {seq} (turno {numTurno}, {dueno} en el juego de {suyo.Nombre}): {commit.Value.M.Groups[3].Value}  [{jugada.Porque}]  {como}");
            if (apA is null || apB is null || apA.Value.M.Groups[1].Value != "APLICADA" || apB.Value.M.Groups[1].Value != "APLICADA") Fallo($"accion de combate {seq}: no se aplico en los dos juegos");
            tipos.Add(jugada.EsPasar ? "pasar" : "habilidad");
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

    /// <summary>(b) y (d) por los REGISTROS de los dos juegos (o del de Ana, con un solo juego): desde la ULTIMA carga de
    /// campana de cada uno, a partir del primer paso de navegacion (la primera orden de la lider ya sellada), las tiradas
    /// de azar y los sucesos de juego (zonas, baldosas, puertas, combates, botin) tienen que ser los mismos uno a uno; y
    /// los dos juegos acaban en el PUEBLO tras la retirada.</summary>
    private static void CompararRegistrosDeMision(string lab, string pasada, Demonio ana, Demonio? beto, List<string> numeros)
    {
        var porJuego = new Dictionary<string, (List<string> Tiradas, List<string> Sucesos, bool Pueblo, bool Retirada)>();
        foreach (var (d, n) in new[] { (ana, "P"), (beto, "Q") })
        {
            if (d is null) continue;
            string ruta = Path.Combine(lab, "raices", n, "app.log");
            if (!File.Exists(ruta)) { Fallo("no existe " + ruta); return; }
            string copia = Path.Combine(pasada, $"app-{n}.log");
            File.Copy(ruta, copia, true);
            var sucesos = RegistroDelJuego.AnalizarFichero(copia);
            int carga = sucesos.FindLastIndex(s => s.Linea.Contains("as_load_campaign", StringComparison.Ordinal));
            var desde = sucesos.Skip(Math.Max(0, carga)).ToList();
            int primera = desde.FindIndex(s => s.Tipo is TipoSuceso.Zona or TipoSuceso.Baldosa or TipoSuceso.InicioCombate
                || s.Tipo == TipoSuceso.CambioEstadoCombate && s["a"] == "bs_turn_wait_to_do_skill");
            var tramo = primera < 0 ? new List<Suceso>() : desde.Skip(primera).ToList();
            var pids = d.PidsAnteriores.Append(d.PidJuego).Select(x => x.ToString(CultureInfo.InvariantCulture)).ToHashSet();
            string SinPid(string linea)
            {
                linea = Regex.Replace(Regex.Replace(linea, @"^\[[^\]]*\] \[[^\]]*\] \[[^\]]*\] ", ""), @"PID: \d+ ", "");
                var final = Regex.Match(linea, @"[ .]+(\d+)\s*$");
                linea = final.Success && pids.Contains(final.Groups[1].Value) ? linea[..final.Index] : linea;
                return Regex.Replace(linea, @" curX=[\d.]+ -> targetX=[\d.]+", "");
            }

            porJuego[n] = (tramo.Where(s => s.EsTiradaDeAzar).Select(s => SinPid(s.Linea)).ToList(),
                tramo.Where(s => s.EsSucesoDeJuego || s.Tipo is TipoSuceso.MuerteActor or TipoSuceso.MonstruosDerrotados or TipoSuceso.Botin).Select(s => SinPid(s.Linea)).ToList(),
                desde.Any(s => s.Linea.Contains("TownController: m_IsInputActive=1", StringComparison.Ordinal)),
                desde.Any(s => s.Linea.Contains("Quest fail loss", StringComparison.Ordinal) || s.Linea.Contains("Quest reward", StringComparison.Ordinal)));
        }

        foreach (var (n, j) in porJuego)
            Comprobar(j.Pueblo && j.Retirada, $"(d) el juego {n} termino la incursion y llego al PUEBLO (`Quest fail loss` de la retirada y `TownController: m_IsInputActive=1` en su registro): {j.Tiradas.Count} tiradas y {j.Sucesos.Count} sucesos desde la primera orden tras la ultima carga");
        if (!porJuego.TryGetValue("Q", out var q)) return;
        var p = porJuego["P"];
        int ti = p.Tiradas.Zip(q.Tiradas).TakeWhile(x => x.First == x.Second).Count();
        int si = p.Sucesos.Zip(q.Sucesos).TakeWhile(x => x.First == x.Second).Count();
        string Primera(List<string> a, List<string> b, int k) => k < Math.Min(a.Count, b.Count) ? $"; primera distinta en la {k + 1}: P «{a[k]}» / Q «{b[k]}»" : "";
        Comprobar(p.Tiradas.Count > 0 && ti == p.Tiradas.Count && p.Tiradas.Count == q.Tiradas.Count, $"(b) TIRADAS de azar del registro desde la primera orden tras la ultima carga: {ti} de {Math.Max(p.Tiradas.Count, q.Tiradas.Count)} identicas una a una (P {p.Tiradas.Count}, Q {q.Tiradas.Count}){Primera(p.Tiradas, q.Tiradas, ti)}");
        Comprobar(p.Sucesos.Count > 0 && si == p.Sucesos.Count && p.Sucesos.Count == q.Sucesos.Count, $"(b) SUCESOS del registro (zonas, baldosas, puertas, combate, botin) desde la primera orden tras la ultima carga: {si} de {Math.Max(p.Sucesos.Count, q.Sucesos.Count)} identicos (P {p.Sucesos.Count}, Q {q.Sucesos.Count}){Primera(p.Sucesos, q.Sucesos, si)}");
        numeros.Add($"tiradas_iguales={ti}/{Math.Max(p.Tiradas.Count, q.Tiradas.Count)} sucesos_iguales={si}/{Math.Max(p.Sucesos.Count, q.Sucesos.Count)}");
    }
}
