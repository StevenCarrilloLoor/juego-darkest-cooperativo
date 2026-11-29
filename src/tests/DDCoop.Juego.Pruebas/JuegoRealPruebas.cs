using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;
using Xunit.Abstractions;

namespace DDCoop.Juego.Pruebas;

/// <summary>
/// Pruebas CON EL JUEGO REAL (solo con DDCOOP_PRUEBAS_CON_JUEGO=1), sobre las instancias P y Q del laboratorio,
/// lanzadas con <see cref="ProcesoJuego"/> (ejecutable sin Steam de la raiz espejo, USERPROFILE propio, ventana
/// fuera de pantalla y sin activar). Portes de plataforma_en_juego.py + plataforma_porteria.py (A),
/// azar_en_memoria.py (B) y espejo_de_combate.py (C, y con --perturbar). Cada prueba cierra sus instancias con
/// WM_CLOSE (nunca mata) y comprueba que la huella de las partidas REALES del dueno no ha cambiado.
/// Van todas en esta clase para que xunit no las ejecute a la vez (comparten P y Q).
/// </summary>
public class JuegoRealPruebas
{
    private readonly ITestOutputHelper _salida;
    public JuegoRealPruebas(ITestOutputHelper salida) => _salida = salida;

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint hwnd, nint pid);

    private static readonly Regex ReTirada = new(@"Name: (\w*) (Random .*|Reseed seed \d+|Get seed \d+)$");
    private static readonly Regex ReSuceso = new(@"(Battle: state change to \w+|Chance to hit: .*|Roll to hit: .*|Monsters defeated!|" +
        @"Actor with GUID \d+ .*death (?:start|finish)|\[CB\] RERANK-POS guid=\d+ \(\w+\).*pos=\d+)");

    // ---- una instancia real con todo montado ----------------------------------------------------------------
    private sealed class InstanciaReal : IDisposable
    {
        public string Nombre = "", Raiz = "";
        public ProcesoJuego Proc = null!;
        public nint Hwnd;
        public Inyector? Iny;
        public ClienteAgente? Agente;
        public Operaciones Ops = null!;
        public CanalPorHiloRemoto? CanalJugador;       // el "jugador": eventos que NO son del agente
        public EmisorSdl Jugador = null!;
        public int IniciarR;
        public bool Cerrada;
        public double SegundosHastaAgente;
        public Compilacion Compilacion = null!;
        private bool _mapaPuesto;
        private readonly Stopwatch _reloj = Stopwatch.StartNew();

        public static InstanciaReal Lanzar(string n, string huella)
            => new() { Nombre = n, Raiz = Rutas.LabRaiz(n), Proc = LaboratorioReal.Lanzar(n, huella) };

        /// <summary>Ventana -> menu (plantilla) -> agente dentro (hostfxr) -> Operaciones sobre el canal del agente.</summary>
        public void Preparar()
        {
            Hwnd = Proc.EsperarVentana(60000);
            if (Hwnd == 0) throw new InvalidOperationException($"la instancia {Nombre} no saco ventana");
            CanalJugador = new CanalPorHiloRemoto(Proc.Pid);
            Jugador = new EmisorSdl(CanalJugador);
            new Operaciones(Hwnd, Raiz, Rutas.Plantillas, CanalJugador).EsperarMenu(90000);
            Thread.Sleep(1000);                            // recien pintado, el menu aun no atiende
            Jugador.Foco();
            Iny = new Inyector(Proc.Pid);
            string tuberia = $"ddcoop-{Nombre}-{Proc.Pid}";
            IniciarR = Iny.CargarAgente(Rutas.AgenteDll, tuberia, Path.Combine(Raiz, "agente.log"));
            Agente = new ClienteAgente(tuberia);
            Compilacion = Compilaciones.DeEjecutable(Rutas.ExeDe(Nombre));
            Ops = new Operaciones(Hwnd, Raiz, Rutas.Plantillas, new CanalPorAgente(Agente), Agente,
                compilacion: Compilacion);                                   // de ahi sale la RVA de `Rules`
            SegundosHastaAgente = _reloj.Elapsed.TotalSeconds;
        }

        /// <summary>¿La MEMORIA dice que el combate espera la orden de un HEROE? La misma senal que usa el producto
        /// (<see cref="LecturaDeCombate.EsperaOrdenDeHeroe"/>, en <c>JuegoEnMarcha.DondeEsta</c>): el registro no basta,
        /// los monstruos pasan por los mismos <c>bs_turn_select_*</c> (trampa 22 del laboratorio). El agente de estas
        /// pruebas arranca sin mapa de memoria; se le da la primera vez con la orden <c>mapa</c> (solo sirve a la orden
        /// <c>combate</c>: con la porteria abierta o cerrada no se mira). <paramref name="visto"/> = lo leido, para el
        /// mensaje si el plazo vence.</summary>
        public bool EsperaOrdenDeHeroe(out string visto)
        {
            try
            {
                if (!_mapaPuesto)
                {
                    Agente!.Orden("mapa " + string.Join(' ', Compilacion.Mapa.Select(m => $"{m.Key}={m.Value}")));
                    _mapaPuesto = true;
                }
                var m = new FuenteDeCombatePorAgente(Agente!).Leer();
                visto = $"memoria: estado {m.Estado}, turno de {m.DeTurno?.ToString() ?? "nadie"}";
                return m.EsperaOrdenDeHeroe(Compilacion);
            }
            catch (FalloNativo e)
            {
                visto = "memoria sin leer: " + e.Message;
                return false;
            }
        }

        public void Dispose()
        {
            try { Agente?.Bloquear(false); } catch { /* cierre */ }
            try { Agente?.Desinstalar(); } catch { /* cierre */ }
            try { Agente?.Dispose(); } catch { /* cierre */ }
            try { CanalJugador?.Dispose(); } catch { /* cierre */ }
            try { Iny?.Dispose(); } catch { /* cierre */ }
            try { Cerrada = Proc.CierreNormal(30000); } catch { Cerrada = false; }   // WM_CLOSE y esperar; NUNCA matar
            Proc.Dispose();
        }
    }

    private void Apunta(string nombre, object datos)
    {
        string json = JsonSerializer.Serialize(datos, new JsonSerializerOptions { WriteIndented = true });
        _salida.WriteLine(nombre + ": " + json);
        try
        {
            string carpeta = Path.Combine(Rutas.Coop, "src", "tests", "DDCoop.Juego.Pruebas", "evidencia");
            Directory.CreateDirectory(carpeta);
            File.WriteAllText(Path.Combine(carpeta, $"{nombre}-{DateTime.UtcNow:yyyyMMdd-HHmmss}.json"), json);
        }
        catch { /* la evidencia en disco es un extra */ }
    }

    private static void CierreYHuella(params InstanciaReal?[] instancias)
    {
        foreach (var i in instancias) i?.Dispose();
    }

    // ---- A: agente con gancho y porteria (plataforma_en_juego.py + plataforma_porteria.py) -----------------
    [FactConJuego]
    public void A_AgenteConGanchoYPorteria()
    {
        var total = Stopwatch.StartNew();
        LaboratorioReal.CerrarConLab("P");
        string huella = LaboratorioReal.Huella();
        Assert.Equal(Rutas.HuellaReal, huella);
        var i = InstanciaReal.Lanzar("P", huella);
        var hechos = new Dictionary<string, object>();
        try
        {
            i.Preparar();
            hechos["segundos_lanzar_menu_agente"] = Math.Round(i.SegundosHastaAgente, 1);
            Assert.Equal(1, i.IniciarR);                                   // 1 = arrancado CON gancho
            var agente = i.Agente!;
            Assert.Equal("pong " + i.Proc.Pid, agente.Ping());

            var e1 = agente.Estado();
            Thread.Sleep(1000);
            var e2 = agente.Estado();
            long porSegundo = long.Parse(e2["llamadas"]) - long.Parse(e1["llamadas"]);
            hechos["llamadas_al_gancho_por_segundo"] = porSegundo;
            Assert.Equal("1", e2["gancho"]);
            Assert.True(porSegundo > 20, $"el juego no pasa por el gancho: {porSegundo} llamadas en 1 s");

            uint hiloVentana = GetWindowThreadProcessId(i.Hwnd, 0);
            uint hiloTrabajo = uint.Parse(agente.Principal().Split('=')[1]);
            Assert.Equal(hiloVentana, hiloTrabajo);                        // el trabajo corre en el hilo de la ventana

            nint baseExe = (nint)long.Parse(e2["base"], NumberStyles.HexNumber);
            Assert.Equal(new byte[] { 0x4D, 0x5A }, agente.Leer(baseExe, 2));
            Assert.Equal(baseExe, i.Iny!.Modulo("Darkest.exe")!.Value.baseModulo);

            var (mx, my) = Operaciones.MenuCampana;
            // 1. Porteria abierta: la entrada del jugador pasa.
            i.Jugador.Clic(mx, my);
            EnRanuras(i.Ops);
            hechos["esc_jugador_1"] = EscHastaMenu(() => { i.Jugador.Foco(); i.Jugador.Pulsar("esc"); }, i.Ops);
            agente.Vistos();
            // 2. Porteria cerrada: la entrada del jugador se anula y queda anotada.
            Assert.True(agente.Bloquear(true));
            i.Jugador.Clic(mx, my);
            Thread.Sleep(2000);
            string[] vistos = agente.Vistos();
            Assert.True(i.Ops.Coincide("menu"), "con la porteria cerrada el clic del jugador llego al juego");
            Assert.Contains($"boton_abajo:1:{mx},{my}:anulado", vistos);
            // 3. Porteria cerrada: lo propio (una receta entera en UNA orden `secuencia`) si pasa.
            i.Ops.Clic(mx, my);
            EnRanuras(i.Ops);
            i.Jugador.Foco();
            i.Jugador.Pulsar("esc");
            Thread.Sleep(1500);
            Assert.True(i.Ops.Coincide("ranuras"), "con la porteria cerrada la tecla del jugador llego al juego");
            hechos["esc_propio"] = EscHastaMenu(() => i.Ops.Tecla("esc"), i.Ops);
            // 4. Abrir otra vez: el jugador vuelve a pasar.
            Assert.False(agente.Bloquear(false));
            // [Revision del port, MEDIDO 27-nov-2026 18:07-18:10 con la 26437048] Recien vuelto al menu desde las ranuras (esc),
            // el menu NO atiende un clic que SI le llega: con el clic a los 0,6 s de ver la plantilla «menu» fallo 2 de 2 (y 4 de
            // 4 en el port) con los dos eventos del jugador «paso» en la porteria y sus contadores como en octubre (propios 6, del
            // jugador 18, anulados 6); esperando 1 s, 1 de 1 bien, y 2 s, 3 de 3. Con la 25463639 bastaban los 0,6 s (5 de 5 en
            // octubre). Es el menu, no la porteria: se le dan 2 s (lo mismo que hay entre el paso 2 y el 3) y se comprueba
            // aparte que el clic del jugador PASO la porteria.
            Thread.Sleep(2000);
            agente.Vistos();
            i.Jugador.Clic(mx, my);
            EnRanuras(i.Ops);
            Assert.Contains($"boton_abajo:1:{mx},{my}:paso", agente.Vistos());
            hechos["esc_jugador_2"] = EscHastaMenu(() => { i.Jugador.Foco(); i.Jugador.Pulsar("esc"); }, i.Ops);

            var entrada = agente.Entrada();
            hechos["porteria"] = entrada;
            Assert.True(long.Parse(entrada["anulados"]) > 0);
            Assert.True(long.Parse(entrada["propios"]) > 0);
            Assert.Equal("0", agente.Estado()["fallos"]);
            hechos["aserciones_saltadas"] = i.Ops.AsercionesSaltadas;
        }
        finally { CierreYHuella(i); }
        Assert.True(i.Cerrada, "P no se cerro con WM_CLOSE (NO se mata): mirar su ventana");
        string despues = LaboratorioReal.Huella();
        hechos["huella_real_intacta"] = despues == Rutas.HuellaReal;
        hechos["segundos_totales"] = Math.Round(total.Elapsed.TotalSeconds, 1);
        Apunta("A-gancho-y-porteria", hechos);
        Assert.Equal(Rutas.HuellaReal, despues);
    }

    // ---- B: leer y escribir el azar Rules (azar_en_memoria.py) ---------------------------------------------
    [FactConJuego]
    public void B_LeerYSellarElAzarRules()
    {
        var total = Stopwatch.StartNew();
        LaboratorioReal.CerrarConLab("P");
        LaboratorioReal.RestaurarInstantanea("P", "ruinas-entrada");
        string huella = LaboratorioReal.Huella();
        Assert.Equal(Rutas.HuellaReal, huella);
        var i = InstanciaReal.Lanzar("P", huella);
        var hechos = new Dictionary<string, object>();
        try
        {
            i.Preparar();
            Assert.Equal(1, i.IniciarR);
            var t = Stopwatch.StartNew();
            string entro = i.Ops.Entrar(1);
            hechos["segundos_entrar"] = Math.Round(t.Elapsed.TotalSeconds, 1);
            hechos["entro"] = entro.Length > 21 ? entro[21..].Trim() : entro;
            Thread.Sleep(2000);

            // Lectura por el agente = lo que dice el registro que quedo en el generador.
            uint leida = i.Ops.LeerAzarRules();
            uint? segunRegistro = UltimaSemillaRules(i.Ops.Log());
            hechos["semilla_leida"] = leida;
            hechos["semilla_segun_registro"] = segunRegistro ?? 0;
            Assert.Equal(segunRegistro, leida);

            // Escritura (sellado) desde el hilo principal y comprobacion de Park-Miller en las tiradas siguientes.
            const uint elegida = 1234567;
            int marca = i.Ops.Log().Count;
            i.Ops.SellarAzarRules(elegida);
            Assert.Equal(elegida, i.Ops.LeerAzarRules());
            string llegada = i.Ops.IrASala(0, -1);             // el pasillo tira una vez por baldosa
            Thread.Sleep(1000);
            var lineas = i.Ops.Log().Skip(marca).TakeWhile(l => !l.Contains("Battle!", StringComparison.Ordinal)).ToList();
            List<uint> vistas = SemillasDeTiradasRules(lineas);
            hechos["ir_a_sala"] = llegada.Length > 21 ? llegada[21..].Trim() : llegada;
            hechos["esperada_primera"] = Operaciones.SiguienteParkMiller(elegida);
            hechos["tiradas_tras_sellar"] = vistas.Count;
            hechos["vistas_primeras"] = vistas.Take(6).ToArray();
            Assert.NotEmpty(vistas);
            Assert.Equal(Operaciones.SiguienteParkMiller(elegida), vistas[0]);   // 1234567 * 16807 mod (2^31-1) = 1422014746
            uint s = elegida;
            foreach (uint v in vistas)
            {
                s = Operaciones.SiguienteParkMiller(s);
                Assert.Equal(s, v);                             // la cadena entera sigue Park-Miller desde la sellada
            }
            hechos["cadena_park_miller"] = true;
            Assert.Equal("0", i.Agente!.Estado()["fallos"]);
        }
        finally { CierreYHuella(i); }
        Assert.True(i.Cerrada, "P no se cerro con WM_CLOSE (NO se mata): mirar su ventana");
        string despues = LaboratorioReal.Huella();
        hechos["huella_real_intacta"] = despues == Rutas.HuellaReal;
        hechos["segundos_totales"] = Math.Round(total.Elapsed.TotalSeconds, 1);
        Apunta("B-azar-rules", hechos);
        Assert.Equal(Rutas.HuellaReal, despues);
    }

    // ---- C: espejo de combate entre dos juegos (espejo_de_combate.py) ---------------------------------------
    [FactConJuego]
    public void C_EspejoDeCombate() => EspejoDeCombate(perturbar: false);

    [FactConJuego]
    public void D_EspejoDeCombateConPerturbacionYSellado() => EspejoDeCombate(perturbar: true);

    private void EspejoDeCombate(bool perturbar)
    {
        var total = Stopwatch.StartNew();
        foreach (string n in new[] { "P", "Q" })
        {
            LaboratorioReal.CerrarConLab(n);
            LaboratorioReal.Py("opciones", n, "combat_pivot_camera=0");
            LaboratorioReal.RestaurarInstantanea(n, "ruinas-entrada");
        }
        string huella = LaboratorioReal.Huella();
        Assert.Equal(Rutas.HuellaReal, huella);
        var hechos = new Dictionary<string, object> { ["perturbar"] = perturbar };
        var turnos = new List<Dictionary<string, object>>();
        InstanciaReal P = InstanciaReal.Lanzar("P", huella);
        InstanciaReal? Q = null;
        try
        {
            Q = InstanciaReal.Lanzar("Q", huella);
            var q = Q;
            Parallel.Invoke(P.Preparar, q.Preparar);
            Assert.Equal(1, P.IniciarR);
            Assert.Equal(1, q.IniciarR);
            Parallel.Invoke(() => P.Ops.Entrar(1), () => q.Ops.Entrar(1));
            hechos["segundos_hasta_dentro"] = Math.Round(total.Elapsed.TotalSeconds, 1);
            // Hasta el primer combate, con la porteria abierta y las mismas ordenes en las dos.
            Parallel.Invoke(() => P.Ops.IrASala(0, -1), () => q.Ops.IrASala(0, -1));
            Parallel.Invoke(() => PrimerTurno(P.Ops), () => PrimerTurno(q.Ops));
            foreach (var i in new[] { P, q })
            {
                Assert.True(i.Agente!.Bloquear(true));
                i.Agente.Vistos();
            }
            int inicioP = UltimaLinea(P.Ops.Log(), "Battle!"), inicioQ = UltimaLinea(q.Ops.Log(), "Battle!");
            hechos["segundos_hasta_combate"] = Math.Round(total.Elapsed.TotalSeconds, 1);
            int perturbacionesReales = 0;

            for (int turno = 0; turno < 40; turno++)
            {
                string? eP = Estable(P), eQ = Estable(q);
                if (eP == null || eQ == null) break;
                var dato = new Dictionary<string, object> { ["turno"] = turno + 1, ["estado_P"] = eP, ["estado_Q"] = eQ };
                var monstruos = P.Ops.Actores().Values.Where(a => a.Bando == "monstruo").OrderBy(a => a.Rango).ThenBy(a => a.Guid).ToList();
                bool ejecutada = false;
                foreach (int habilidad in new[] { 1, 2, 3, 4 })
                {
                    foreach (var m in monstruos)
                    {
                        var actores = P.Ops.Actores();
                        int x = P.Ops.PosicionEnPantalla(actores[m.Guid].X, actores, actores[m.Guid].Bando);
                        // 1. El jugador actua SOLO en P, por el camino del jugador: la porteria se lo traga y lo anota.
                        int marcaJugador = P.Ops.Log().Count;
                        P.Jugador.Foco();                           // el jugador tiene el foco (ver Operaciones.ConFoco)
                        P.Jugador.Pulsar(habilidad.ToString());
                        Thread.Sleep(100);
                        P.Jugador.Clic(x, Operaciones.ActorY);
                        Thread.Sleep(500);
                        bool tragado = !P.Ops.Log().Skip(marcaJugador).Any(l => l.Contains("bs_turn_do_skill", StringComparison.Ordinal));
                        // 2. El "demonio" interpreta lo anotado: INTENCION (habilidad, actor).
                        var intencion = Interpretar(P.Agente!.Vistos(), P.Ops);
                        dato["tragado_por_la_porteria"] = tragado;
                        dato["pedido"] = $"{habilidad}->{m.Guid}";
                        dato["intencion"] = intencion == null ? "ninguna" : $"{intencion.Value.Habilidad}->{intencion.Value.Guid}";
                        Assert.True(tragado, "la porteria cerrada dejo pasar la entrada del jugador");
                        if (intencion != (habilidad, m.Guid)) continue;
                        // 3. CONFIRMACION: sellar el azar de Q con el de P y aplicar la misma decision en las dos.
                        if (perturbar) q.Ops.SellarAzarRules((uint)(777000 + turno));   // deriva a proposito
                        uint sP = P.Ops.LeerAzarRules(), sQ = q.Ops.LeerAzarRules();
                        if (sP != sQ) perturbacionesReales++;
                        q.Ops.SellarAzarRules(sP);
                        int marcaP = P.Ops.Log().Count, marcaQ = q.Ops.Log().Count;
                        bool okP = false, okQ = false;
                        Parallel.Invoke(() => okP = P.Ops.AplicarDecision(habilidad, m.Guid),
                                        () => okQ = q.Ops.AplicarDecision(habilidad, m.Guid));
                        if (!okP && !okQ) continue;                 // habilidad u objetivo no validos: se prueba otra cosa
                        Assert.True(okP && okQ, $"la decision se ejecuto en una sola instancia (P={okP}, Q={okQ})");
                        // 4. Turno siguiente en las dos y comparacion de lo nuevo.
                        Estable(P);
                        Estable(q);
                        Thread.Sleep(300);
                        var (tp, sp) = Nuevas(P.Ops, marcaP);
                        var (tq, sq) = Nuevas(q.Ops, marcaQ);
                        dato["azar_ya_coincidia"] = sP == sQ;
                        dato["tiradas"] = tp.Count;
                        dato["sucesos"] = sp.Count;
                        dato["tiradas_iguales"] = tp.SequenceEqual(tq);
                        dato["sucesos_iguales"] = sp.SequenceEqual(sq);
                        turnos.Add(dato);
                        Assert.Equal(tp, tq);                       // tiradas iguales turno a turno
                        Assert.Equal(sp, sq);                       // sucesos iguales turno a turno
                        ejecutada = true;
                        break;
                    }
                    if (ejecutada) break;
                }
                if (!ejecutada) { turnos.Add(dato); break; }
            }

            var (todasP, sucesosP) = Nuevas(P.Ops, inicioP);
            var (todasQ, sucesosQ) = Nuevas(q.Ops, inicioQ);
            bool victoriaP = P.Ops.Log().Skip(inicioP).Any(l => l.Contains("Monsters defeated!", StringComparison.Ordinal));
            bool victoriaQ = q.Ops.Log().Skip(inicioQ).Any(l => l.Contains("Monsters defeated!", StringComparison.Ordinal));
            hechos["turnos"] = turnos;
            hechos["acciones"] = turnos.Count(t => t.ContainsKey("tiradas"));
            hechos["tiradas_P"] = todasP.Count;
            hechos["tiradas_Q"] = todasQ.Count;
            hechos["sucesos_P"] = sucesosP.Count;
            hechos["sucesos_Q"] = sucesosQ.Count;
            hechos["tiradas_iguales"] = todasP.SequenceEqual(todasQ);
            hechos["sucesos_iguales"] = sucesosP.SequenceEqual(sucesosQ);
            hechos["victoria_P"] = victoriaP;
            hechos["victoria_Q"] = victoriaQ;
            hechos["porteria_P"] = P.Agente!.Entrada();
            hechos["porteria_Q"] = q.Agente!.Entrada();
            hechos["fallos_gancho_P"] = P.Agente.Estado()["fallos"];
            hechos["fallos_gancho_Q"] = q.Agente.Estado()["fallos"];
            hechos["perturbaciones_reales"] = perturbacionesReales;
            hechos["segundos_combate_terminado"] = Math.Round(total.Elapsed.TotalSeconds, 1);
            Apunta(perturbar ? "D-espejo-perturbado-parcial" : "C-espejo-parcial", hechos);

            Assert.True(victoriaP && victoriaQ, $"no hubo victoria en las dos (P={victoriaP}, Q={victoriaQ})");
            Assert.Equal(todasP, todasQ);
            Assert.Equal(sucesosP, sucesosQ);
            Assert.Equal("0", (string)hechos["fallos_gancho_P"]);
            Assert.Equal("0", (string)hechos["fallos_gancho_Q"]);
            if (perturbar) Assert.True(perturbacionesReales > 0, "la perturbacion no llego a cambiar el azar de Q");
        }
        finally { CierreYHuella(Q, P); }
        Assert.True(P.Cerrada, "P no se cerro con WM_CLOSE (NO se mata): mirar su ventana");
        Assert.True(Q!.Cerrada, "Q no se cerro con WM_CLOSE (NO se mata): mirar su ventana");
        string despues = LaboratorioReal.Huella();
        hechos["huella_real_intacta"] = despues == Rutas.HuellaReal;
        hechos["segundos_totales"] = Math.Round(total.Elapsed.TotalSeconds, 1);
        hechos.Remove("turnos");
        Apunta(perturbar ? "D-espejo-perturbado" : "C-espejo", hechos);
        Assert.Equal(Rutas.HuellaReal, despues);
    }

    // ---- E: reparacion por trasplante a mitad de un combate (resincronizar.py --en-combate) ------------------
    [FactConJuego]
    public void E_ReparacionPorTrasplanteEnCombate()
    {
        var total = Stopwatch.StartNew();
        foreach (string n in new[] { "P", "Q" })
        {
            LaboratorioReal.CerrarConLab(n);
            LaboratorioReal.Py("opciones", n, "combat_pivot_camera=0");
            LaboratorioReal.RestaurarInstantanea(n, "ruinas-entrada");
        }
        string huella = LaboratorioReal.Huella();
        Assert.Equal(Rutas.HuellaReal, huella);
        var hechos = new Dictionary<string, object>();
        InstanciaReal P = InstanciaReal.Lanzar("P", huella);
        InstanciaReal? Q = null;
        try
        {
            Q = InstanciaReal.Lanzar("Q", huella);
            var q = Q;
            Parallel.Invoke(P.Preparar, q.Preparar);
            Assert.Equal(1, P.IniciarR);
            Assert.Equal(1, q.IniciarR);
            Parallel.Invoke(() => P.Ops.Entrar(1), () => q.Ops.Entrar(1));
            // P (anfitrion) avanza SOLO: sala de encima y dos acciones de su combate. Q se queda en la entrada.
            P.Ops.IrASala(0, -1);
            PrimerTurno(P.Ops);
            var hechas = new List<string>();
            while (hechas.Count < 2 && Estable(P) != null)
            {
                var accion = PrimeraAccionValida(P.Ops);
                if (accion == null) break;
                hechas.Add($"{accion.Value.Habilidad}->{accion.Value.Guid}");
            }
            string? estadoP = Estable(P);
            hechos["acciones_de_P_a_solas"] = hechas;
            hechos["estado_P"] = estadoP ?? "sin combate";
            hechos["estado_Q_antes"] = q.Ops.EstadoDeCombate() ?? "sin combate";
            Assert.Equal(2, hechas.Count);
            Assert.NotNull(estadoP);                           // P sigue A MITAD del combate, esperando al jugador
            Assert.Null(q.Ops.EstadoDeCombate());              // Q ni ha visto el combate: desincronizada
            Thread.Sleep(1500);

            // --- la reparacion: P no recarga ni se mueve; Q sale al menu, recibe la partida de P y vuelve a entrar ---
            var t = Stopwatch.StartNew();
            bool quieto = Trasplante.DiscoQuieto(Rutas.LabPerfil("P"));
            string huellaP = Trasplante.Huella(Rutas.LabPerfil("P"));
            string instalada = q.Ops.Reparar(Rutas.LabPerfil("P"), Rutas.LabPerfil("Q"),
                Path.Combine(Rutas.LabUsuario("Q"), "anteriores"), P.Ops.LeerAzarRules);
            hechos["segundos_reparacion"] = Math.Round(t.Elapsed.TotalSeconds, 1);
            hechos["disco_de_P_quieto"] = quieto;
            hechos["copia_identica"] = instalada == huellaP;
            Assert.True(quieto, "el disco de P no se quedo quieto");
            Assert.Equal(huellaP, instalada);

            string? estadoQ = Estable(q);
            var actoresP = P.Ops.Actores().Values.OrderBy(a => a.Guid).Select(a => $"{a.Guid}:{a.Clase}:{a.Bando}:{a.Rango}").ToList();
            var actoresQ = q.Ops.Actores().Values.OrderBy(a => a.Guid).Select(a => $"{a.Guid}:{a.Clase}:{a.Bando}:{a.Rango}").ToList();
            hechos["estado_Q_tras_reparar"] = estadoQ ?? "sin combate";
            hechos["actores_P"] = actoresP;
            hechos["actores_Q"] = actoresQ;
            hechos["azar_P"] = P.Ops.LeerAzarRules();
            hechos["azar_Q"] = q.Ops.LeerAzarRules();
            Apunta("E-trasplante-en-combate-parcial", hechos);
            Assert.Equal(estadoP, estadoQ);                    // Q ha entrado en el MISMO punto del combate
            Assert.Equal(actoresP, actoresQ);

            // --- y ahora las dos terminan el combate con las mismas decisiones: ¿siguen iguales? ---
            int inicioP = P.Ops.Log().Count, inicioQ = q.Ops.Log().Count;
            int acciones = 0;
            for (int turno = 0; turno < 40; turno++)
            {
                if (Estable(P) == null || Estable(q) == null) break;
                var monstruos = P.Ops.Actores().Values.Where(a => a.Bando == "monstruo").OrderBy(a => a.Rango).ThenBy(a => a.Guid).ToList();
                bool ejecutada = false;
                foreach (int habilidad in new[] { 1, 2, 3, 4 })
                {
                    foreach (var m in monstruos)
                    {
                        q.Ops.SellarAzarRules(P.Ops.LeerAzarRules());
                        int marcaP = P.Ops.Log().Count, marcaQ = q.Ops.Log().Count;
                        bool okP = false, okQ = false;
                        Parallel.Invoke(() => okP = P.Ops.AplicarDecision(habilidad, m.Guid),
                                        () => okQ = q.Ops.AplicarDecision(habilidad, m.Guid));
                        if (!okP && !okQ) continue;
                        Assert.True(okP && okQ, $"la decision {habilidad}->{m.Guid} se ejecuto en una sola instancia (P={okP}, Q={okQ})");
                        Estable(P);
                        Estable(q);
                        Thread.Sleep(300);
                        var (tp, sp) = Nuevas(P.Ops, marcaP);
                        var (tq, sq) = Nuevas(q.Ops, marcaQ);
                        Assert.Equal(tp, tq);                   // tiradas iguales turno a turno
                        Assert.Equal(sp, sq);                   // sucesos iguales turno a turno
                        acciones++;
                        ejecutada = true;
                        break;
                    }
                    if (ejecutada) break;
                }
                if (!ejecutada) break;
            }
            var (todasP, sucesosP) = Nuevas(P.Ops, inicioP);
            var (todasQ, sucesosQ) = Nuevas(q.Ops, inicioQ);
            bool victoriaP = P.Ops.Log().Skip(inicioP).Any(l => l.Contains("Monsters defeated!", StringComparison.Ordinal));
            bool victoriaQ = q.Ops.Log().Skip(inicioQ).Any(l => l.Contains("Monsters defeated!", StringComparison.Ordinal));
            hechos["acciones_tras_reparar"] = acciones;
            hechos["tiradas_P"] = todasP.Count;
            hechos["tiradas_Q"] = todasQ.Count;
            hechos["sucesos_P"] = sucesosP.Count;
            hechos["sucesos_Q"] = sucesosQ.Count;
            hechos["tiradas_iguales"] = todasP.SequenceEqual(todasQ);
            hechos["sucesos_iguales"] = sucesosP.SequenceEqual(sucesosQ);
            hechos["victoria_P"] = victoriaP;
            hechos["victoria_Q"] = victoriaQ;
            hechos["aserciones_saltadas_Q"] = q.Ops.AsercionesSaltadas;
            hechos["fallos_gancho_P"] = P.Agente!.Estado()["fallos"];
            hechos["fallos_gancho_Q"] = q.Agente!.Estado()["fallos"];
            Apunta("E-trasplante-en-combate-parcial", hechos);
            Assert.True(acciones > 0, "tras reparar no se ejecuto ninguna accion");
            Assert.True(victoriaP && victoriaQ, $"no hubo victoria en las dos (P={victoriaP}, Q={victoriaQ})");
            Assert.Equal(todasP, todasQ);
            Assert.Equal(sucesosP, sucesosQ);
        }
        finally { CierreYHuella(Q, P); }
        Assert.True(P.Cerrada, "P no se cerro con WM_CLOSE (NO se mata): mirar su ventana");
        Assert.True(Q!.Cerrada, "Q no se cerro con WM_CLOSE (NO se mata): mirar su ventana");
        string despues = LaboratorioReal.Huella();
        hechos["huella_real_intacta"] = despues == Rutas.HuellaReal;
        hechos["segundos_totales"] = Math.Round(total.Elapsed.TotalSeconds, 1);
        Apunta("E-trasplante-en-combate", hechos);
        Assert.Equal(Rutas.HuellaReal, despues);
    }

    /// <summary>La primera (habilidad, monstruo) que el juego acepte, por orden de habilidad y de rango; null si ninguna.</summary>
    private static (int Habilidad, int Guid)? PrimeraAccionValida(Operaciones ops)
    {
        var monstruos = ops.Actores().Values.Where(a => a.Bando == "monstruo").OrderBy(a => a.Rango).ThenBy(a => a.Guid).ToList();
        foreach (int habilidad in new[] { 1, 2, 3, 4 })
            foreach (var m in monstruos)
                if (ops.AplicarDecision(habilidad, m.Guid)) return (habilidad, m.Guid);
        return null;
    }

    // ---- auxiliares -----------------------------------------------------------------------------------------
    /// <summary>Espera a la pantalla de ranuras YA PINTADA (las cartas salen un instante despues que la cabecera).</summary>
    private static void EnRanuras(Operaciones ops)
    {
        ops.EsperarPlantilla(new[] { "ranuras" }, 8000);
        try { ops.EsperarPlantilla(new[] { "ranura1_ocupada", "ranura2_vacia" }, 4000); } catch (FalloNativo) { /* otra carta */ }
        Thread.Sleep(600);
    }

    /// <summary>Pulsa esc (con la accion dada) hasta volver al menu; solo repite si la pantalla SIGUE siendo la de
    /// ranuras (nunca a ciegas). Devuelve cuantas pulsaciones hicieron falta.</summary>
    private static int EscHastaMenu(Action esc, Operaciones ops)
    {
        for (int k = 1; k <= 3; k++)
        {
            esc();
            try { ops.EsperarPlantilla(new[] { "menu" }, 3000); Thread.Sleep(600); return k; }
            catch (FalloNativo)
            {
                if (!ops.Coincide("ranuras")) { ops.EsperarPlantilla(new[] { "menu" }, 8000); Thread.Sleep(600); return k; }
            }
        }
        throw new InvalidOperationException("esc no devolvio al menu desde la pantalla de ranuras");
    }

    private static void PrimerTurno(Operaciones ops)
    {
        var reloj = Stopwatch.StartNew();
        while (ops.EstadoDeCombate() == null && reloj.ElapsedMilliseconds < 8000) Thread.Sleep(100);
        ops.EsperarTurno();
    }

    /// <summary>Espera a que el combate este QUIETO esperando la orden de un HEROE (o terminado: null) y devuelve el estado
    /// del registro. Esperando a un heroe = la MEMORIA lo dice (<see cref="InstanciaReal.EsperaOrdenDeHeroe"/>) y el
    /// registro esta en <c>bs_turn_select_*</c> sin lineas nuevas en 400 ms; si le toca a un monstruo, sigue esperando.
    /// [28-nov-2026] Antes bastaba el registro, y un monstruo se queda 2-3 s en <c>bs_turn_select_targets</c> sin escribir:
    /// la prueba lo tomaba por el turno del jugador y su entrada caia en el <c>bs_turn_do_skill</c> DEL MONSTRUO, que
    /// contaba como «la porteria dejo pasar la entrada» (docs\PORT-26437048.md 9.7 y 10). Solo cambia la espera.</summary>
    private static string? Estable(InstanciaReal i, int plazoMs = 60000)
    {
        var ops = i.Ops;
        var reloj = Stopwatch.StartNew();
        string visto = "memoria sin mirar";
        while (reloj.ElapsedMilliseconds < plazoMs)
        {
            int n = ops.Log().Count;
            string? e = ops.EstadoDeCombate();
            if (e == null || (Operaciones.EsperaJugador.Contains(e) && i.EsperaOrdenDeHeroe(out visto)))
            {
                Thread.Sleep(400);
                if (ops.Log().Count == n && ops.EstadoDeCombate() == e && (e == null || i.EsperaOrdenDeHeroe(out visto))) return e;
            }
            else Thread.Sleep(100);
        }
        throw new InvalidOperationException($"el combate no se quedo esperando la orden de un heroe: registro {ops.EstadoDeCombate()}, {visto}");
    }

    private static int UltimaLinea(List<string> log, string texto)
    {
        for (int k = log.Count - 1; k >= 0; k--)
            if (log[k].Contains(texto, StringComparison.Ordinal)) return k;
        throw new InvalidOperationException("el registro no tiene " + texto);
    }

    private static (List<string> tiradas, List<string> sucesos) Nuevas(Operaciones ops, int desde)
    {
        var tiradas = new List<string>();
        var sucesos = new List<string>();
        foreach (string l in ops.Log().Skip(desde))
        {
            Match t = ReTirada.Match(l);
            if (t.Success) tiradas.Add((t.Groups[1].Value.Length == 0 ? "-" : t.Groups[1].Value) + " " + t.Groups[2].Value);
            Match s = ReSuceso.Match(l);
            if (s.Success) sucesos.Add(Regex.Replace(s.Groups[1].Value, @" \d+$", ""));
        }
        return (tiradas, sucesos);
    }

    /// <summary>De los eventos del jugador anotados por la porteria a una INTENCION (habilidad, actor) o null.</summary>
    private static (int Habilidad, int Guid)? Interpretar(string[] vistos, Operaciones ops)
    {
        int? habilidad = null;
        int? clicX = null;
        foreach (string v in vistos)
        {
            string[] p = v.Split(':');
            if (p[0] == "tecla_abajo" && p[1] is "31" or "32" or "33" or "34") habilidad = Convert.ToInt32(p[1], 16) - 0x30;
            else if (p[0] == "boton_abajo" && p[1] == "1") clicX = int.Parse(p[2].Split(',')[0]);
        }
        if (habilidad == null || clicX == null) return null;
        var actores = ops.Actores();
        if (actores.Count == 0) return null;
        var cerca = actores.Values.OrderBy(a => Math.Abs(ops.PosicionEnPantalla(a.X, actores, a.Bando) - clicX.Value)).First();
        return (habilidad.Value, cerca.Guid);
    }

    private static uint? UltimaSemillaRules(List<string> log)
    {
        for (int k = log.Count - 1; k >= 0; k--)
        {
            string l = log[k];
            if (l.Contains("Name: Rules ", StringComparison.Ordinal) && l.Contains("Seed: ", StringComparison.Ordinal))
                return uint.Parse(l[(l.LastIndexOf("Seed: ", StringComparison.Ordinal) + 6)..].Split(' ')[0]);
            if (l.Contains("Name: Rules Reseed seed ", StringComparison.Ordinal) || l.Contains("Name: Rules Get seed ", StringComparison.Ordinal))
                return uint.Parse(l[(l.LastIndexOf(' ') + 1)..]);
        }
        return null;
    }

    /// <summary>Semillas en que queda `Rules` tras cada tirada (el registro apunta cada tirada en dos lineas con
    /// la misma semilla: se quitan las repeticiones seguidas).</summary>
    private static List<uint> SemillasDeTiradasRules(IEnumerable<string> lineas)
    {
        var salida = new List<uint>();
        foreach (string l in lineas)
        {
            if (!l.Contains("Name: Rules ", StringComparison.Ordinal) || !l.Contains("Seed: ", StringComparison.Ordinal)) continue;
            uint v = uint.Parse(l[(l.LastIndexOf("Seed: ", StringComparison.Ordinal) + 6)..].Split(' ')[0]);
            if (salida.Count == 0 || salida[^1] != v) salida.Add(v);
        }
        return salida;
    }
}
