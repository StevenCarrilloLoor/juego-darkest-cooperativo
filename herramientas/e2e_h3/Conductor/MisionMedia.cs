using System.Globalization;
using System.Text.RegularExpressions;

namespace DDCoop.E2eH3;

/// <summary>
/// [H4c] PLAN «media» del modo mision (`--plan media`, lo lanza herramientas\e2e_h4\e2e_h4b.ps1): la MISION MEDIANA de
/// Ruinas (estado `herramientas\e2e_h4\estados\ruinas-media-entrada`, sala de entrada rooK), que admite ACAMPADA. La
/// lider (Ana, J1) ordena por consola; cada habilidad de acampada la decide el DUENO de ese heroe por SU consola (J1 =
/// H1 y H2, J2 = H7 y H8). Ruta y ordenes que ejerce (MEDIDO el mapa el 2026-10-16):
///   rooK -> `ir rooP` -> coKP para en el saco (marcha 1) -> `ir rooK` = VOLVER ATRAS -> rooK -> `ir rooP` -> saco
///   `curio aqui mano` -> botin -> rooP -> `acampar` -> 4 sub-turnos (H1 encourage->H8, H2 clean_guns, H7 first_aid->H2,
///   H8 pray) -> `descanso` (puede saltar una EMBOSCADA: la juegan los duenos) -> `ir rooQ` -> coPQ para en la mochila
///   (marcha 1) -> `andar 5` (pasa los pinchos de la marcha 2: si estan ocultos SALTAN; si se ven, TrampaPendiente ->
///   `trampa desarmar`) -> baldosa 5 -> `puerta` -> rooQ (combate de sala) -> botin -> cofre `curio aqui mano` ->
///   `objeto provision H*` (sobre el primero en que se pueda gastar) -> `antorcha` -> `ir rooP` -> `ir rooK` (coKP:
///   HAMBRE en la marcha 1 si `hunger_room_buffer` ya llego a 0) -> rooK -> `retirar` -> pueblo.
/// </summary>
internal static partial class Programa
{
    /// <summary>Lo que el plan «media» lleva hecho (lo decide la lider segun el punto; el juego dice donde esta).</summary>
    private sealed class PlanMedia
    {
        public bool VueltaHecha, Acampado, EnRooQ, CofreHecho, ObjetoHecho, AntorchaHecha, VueltaAlFinal, AndarHecho, PuertaHecha, TrampaTrasAndar;
        public Queue<int> CandidatosDelObjeto { get; } = new([8, 2, 7, 1]);
        public string Destino { get; set; } = "";
        public string Hambre { get; set; } = "comer";                       // `--hambre ayunar` para medir el otro boton
        public string UltimaOrden { get; set; } = "";
        public List<string> Notas { get; } = new();
    }

    /// <summary>Que ordena la LIDER en ese punto del plan «media». Null = no lo se.</summary>
    private static string? DecidirLiderMedia(string punto, string detalle, PlanMedia p)
    {
        string zona = Regex.Match(detalle, @"\b(roo\w|co[A-Z]{2})\b").Groups[1].Value;
        switch (punto)
        {
            case "CuriosidadPendiente":
                if (zona == "coKP" && !p.VueltaHecha)
                {
                    p.VueltaHecha = true;
                    p.Destino = "rooP";
                    return "ir rooK";                                         // VOLVER ATRAS por el pasillo
                }

                if (zona == "coPQ" && !p.AndarHecho && !p.EnRooQ)
                {
                    p.AndarHecho = true;
                    return "andar 5";                                         // ANDAR_HASTA: pasa la mochila y los pinchos
                }

                return "curio aqui mano";
            case "TrampaPendiente":
                if (p.AndarHecho && !p.PuertaHecha) p.TrampaTrasAndar = true;            // tras desarmar se sigue hasta rooQ
                return "trampa desarmar";
            case "BotinPendiente": return "botin coger";
            case "ObstaculoPendiente": return "obstaculo pala";
            case "HambrePendiente": return "hambre " + p.Hambre;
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
        if (detalle.Contains("hambre", StringComparison.Ordinal)) return "hambre " + p.Hambre;
        if (zona.StartsWith("co", StringComparison.Ordinal))
        {
            if (zona == "coPQ" && !p.PuertaHecha && Regex.IsMatch(detalle, @"baldosa 5\b"))
            {
                p.PuertaHecha = true;
                return "puerta";                                              // CRUZAR_PUERTA desde la ultima baldosa
            }

            return p.Destino.Length > 0 ? "ir " + p.Destino : null;           // tras recargar o un combate de pasillo: seguir
        }

        switch (zona)
        {
            case "rooK":
                if (p.VueltaAlFinal) return "retirar";
                p.Destino = "rooP";
                return "ir rooP";
            case "rooP":
                if (!p.Acampado)
                {
                    p.Acampado = true;
                    return "acampar";
                }

                if (!p.EnRooQ)
                {
                    p.Destino = "rooQ";
                    return "ir rooQ";
                }

                p.VueltaAlFinal = true;
                p.Destino = "rooK";
                return "ir rooK";
            case "rooQ":
                p.EnRooQ = true;
                if (!p.CofreHecho)
                {
                    p.CofreHecho = true;
                    return "curio aqui mano";                                 // el cofre de la sala (locked_strongbox)
                }

                if (!p.ObjetoHecho && p.CandidatosDelObjeto.Count > 0) return "objeto provision H" + p.CandidatosDelObjeto.Dequeue();
                p.ObjetoHecho = true;
                if (!p.AntorchaHecha)
                {
                    p.AntorchaHecha = true;
                    return "antorcha";
                }

                p.Destino = "rooP";
                return "ir rooP";
        }

        return null;
    }

    /// <summary>(g)..(l) Lo que el plan «media» tiene que haber ejercido, sobre lo que imprimio CADA proceso (COMMIT y
    /// ACCION_APLICADA) y sobre el diagnostico del juego de Ana (`demonio.log`: el detalle de cada orden aplicada).</summary>
    private static void ComprobarPlanMedia(List<string> commitsAna, Demonio ana, Demonio? beto, string pasada, PlanMedia p, List<string> acampada, List<string> numeros)
    {
        Decir("    plan media: lo ejercido");
        var acciones = commitsAna.Select(l => (Seq: int.Parse(Regex.Match(l, @"seq=(\d+)").Groups[1].Value, CultureInfo.InvariantCulture),
            Accion: Regex.Match(l, @"accion=""([^""]*)""").Groups[1].Value, Origen: Regex.Match(l, @"origen=(J\d)").Groups[1].Value)).ToList();
        static HashSet<int> Aplicadas(Demonio d) => d.Lineas.Select(l => Regex.Match(l, @"^EVT ACCION_APLICADA seq=(\d+)")).Where(m => m.Success)
            .Select(m => int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)).ToHashSet();
        var enAna = Aplicadas(ana);
        var enBeto = beto is null ? enAna : Aplicadas(beto);
        bool EnLosDos(Func<string, bool> que) => acciones.Any(a => que(a.Accion) && enAna.Contains(a.Seq) && enBeto.Contains(a.Seq));
        string log = Path.Combine(pasada, "ana", "demonio.log");
        string[] diag = File.Exists(log) ? File.ReadAllLines(log) : [];
        bool EnElDiagnostico(string texto) => diag.Any(l => l.Contains(texto, StringComparison.Ordinal));

        Comprobar(EnLosDos(a => a.StartsWith("Acampar", StringComparison.Ordinal)), "(g) ACAMPAR aplicado en los dos juegos (lena + racion, `Narration: camp`/`OnPanelChanged`, fase 6 en la partida)");
        var hab = acciones.Where(a => a.Accion.StartsWith("Campamento H", StringComparison.Ordinal))
            .Select(a => (a.Seq, a.Origen, Heroe: int.Parse(Regex.Match(a.Accion, @"^Campamento H(\d+)").Groups[1].Value, CultureInfo.InvariantCulture), a.Accion)).ToList();
        var hechas = hab.Where(h => enAna.Contains(h.Seq) && enBeto.Contains(h.Seq)).ToList();
        Comprobar(hechas.Select(h => h.Heroe).Distinct().Count() == 4, $"(g) los CUATRO sub-turnos de la acampada, aplicados en los dos: {string.Join(" | ", hechas.Select(h => $"{h.Accion} <- {h.Origen}"))}");
        Comprobar(hab.All(h => h.Origen == (_solo || h.Heroe is 1 or 2 ? "J1" : "J2")) && hab.Any(h => h.Origen == "J1") && (_solo || hab.Any(h => h.Origen == "J2")),
            "(g) cada habilidad de acampada la decidio el DUENO de su heroe: dos duenos en la misma acampada");
        Comprobar(EnLosDos(a => a == "Descanso"), "(g) DESCANSO aplicado en los dos juegos (el grupo se levanta)");
        bool emboscada = EnElDiagnostico("descanso: EMBOSCADA");
        Decir($"    emboscada tras el descanso: {(emboscada ? "SI (combate jugado por los duenos)" : "no")}");
        Comprobar(EnLosDos(a => a.StartsWith("ObjetoMazmorra ", StringComparison.Ordinal)), $"(h) OBJETO fuera de combate gastado en los dos juegos ({string.Join("; ", acciones.Where(a => a.Accion.StartsWith("ObjetoMazmorra", StringComparison.Ordinal)).Select(a => a.Accion + (enAna.Contains(a.Seq) ? " aplicado" : " no aplicable")))})");
        bool trampa = EnElDiagnostico("trampa pisada") || EnElDiagnostico("trampa DESARMADA") || EnElDiagnostico("desarmar FALLO");
        Comprobar(trampa, $"(i) TRAMPA por el camino: {(EnElDiagnostico("trampa DESARMADA") ? "vista y DESARMADA" : EnElDiagnostico("desarmar FALLO") ? "vista; el desarme fallo y salto" : EnElDiagnostico("trampa pisada") ? "oculta: SALTO al pisarla" : "ninguna")}");
        bool hambre = EnLosDos(a => a.StartsWith("Hambre", StringComparison.Ordinal));
        Decir($"    hambre: {(hambre ? $"SALTO y la lider ordeno {p.Hambre} (aplicado en los dos)" : "no salto en esta ruta (hunger_room_buffer)")}");
        Comprobar(EnElDiagnostico("vuelta atras por coKP"), "(j) VOLVER ATRAS por el pasillo coKP hasta rooK");
        Comprobar(EnLosDos(a => a.StartsWith("AndarHasta", StringComparison.Ordinal)), "(k) ANDAR_HASTA la baldosa 5 de coPQ");
        if (p.TrampaTrasAndar && !EnLosDos(a => a == "CruzarPuerta"))
            Decir("    (k) CRUZAR_PUERTA no se ejercio: la trampa VISTA corto el andar y, desarmada, el grupo siguio solo hasta rooQ");
        else
            Comprobar(EnLosDos(a => a == "CruzarPuerta"), "(k) CRUZAR_PUERTA desde la ultima baldosa de coPQ");
        bool antorcha = EnLosDos(a => a.StartsWith("Antorcha", StringComparison.Ordinal));
        Decir($"    antorcha: {(antorcha ? "aplicada en los dos" : "no aplicable (luz al maximo)")}");
        foreach (string n in p.Notas) Decir("    nota: " + n);
        numeros.Add($"acampada={hechas.Count} emboscada={(emboscada ? 1 : 0)} objeto={(EnLosDos(a => a.StartsWith("ObjetoMazmorra ", StringComparison.Ordinal)) ? 1 : 0)} trampa={(trampa ? 1 : 0)} hambre={(hambre ? 1 : 0)} antorcha={(antorcha ? 1 : 0)}");
    }

    /// <summary>La habilidad de acampada que decide el DUENO de cada heroe (por su consola), o «pasar» si ya se intento.</summary>
    private static string DecidirAcampada(int heroe, int intento) => intento > 0 ? $"campamento H{heroe} pasar" : heroe switch
    {
        1 => "campamento H1 encourage H8",                                   // cruzado: alivia el estres de la vestal
        2 => "campamento H2 clean_guns",                                     // bandolero: sobre si mismo
        7 => "campamento H7 first_aid H2",                                   // medico de la peste: cura al bandolero
        8 => "campamento H8 pray",                                           // vestal: a todo el grupo
        _ => $"campamento H{heroe} pasar",
    };

    /// <summary>Un sub-turno de ACAMPADA: lo decide el dueno del heroe POR SU CONSOLA (otra via valida del diseno: «decide en
    /// su juego o por la consola»). Devuelve false si ni el Guardian lo ordeno.</summary>
    private static bool JugarTurnoDeAcampada(Demonio ana, Demonio? beto, Demonio suyo, int numTurno, int heroe, string dueno, int plazoBarrera,
        Dictionary<int, int> intentos, List<string> acampada, ref bool reparado, ref double reparacionS)
    {
        int intento = intentos.GetValueOrDefault(heroe);
        intentos[heroe] = intento + 1;
        string orden = DecidirAcampada(heroe, intento);
        int lineasAna = ana.Cuantas, lineasBeto = beto?.Cuantas ?? 0;
        suyo.Escribir("intento " + orden);
        var commit = ana.Esperar(@"^EVT (COMMIT seq=(\d+) turno=" + numTurno + @" origen=" + dueno + @" accion=""([^""]*)"".*|INTENTO_RECHAZADO turno=" + numTurno + " (.*))$", lineasAna, 30, callado: true);
        if (commit is null || !commit.Value.M.Groups[2].Success)
        {
            Decir($"    acampada: {suyo.Nombre} pidio «{orden}» y el Guardian no la ordeno: {commit?.M.Value ?? "sin respuesta"}");
            return false;
        }

        int seq = int.Parse(commit.Value.M.Groups[2].Value, CultureInfo.InvariantCulture);
        var apA = ana.Esperar($@"^EVT ACCION_(APLICADA|NO_APLICADA) seq={seq}\b(.*)$", lineasAna, plazoBarrera + 60, callado: true);
        var apB = beto is null ? apA : beto.Esperar($@"^EVT ACCION_(APLICADA|NO_APLICADA) seq={seq}\b(.*)$", lineasBeto, plazoBarrera + 60, callado: true);
        bool ninguna = apA?.M.Groups[1].Value == "NO_APLICADA" && apB?.M.Groups[1].Value == "NO_APLICADA";
        var fin = ninguna ? null : ana.Esperar($@"^EVT (BARRERAS_IGUALES ronda=(\d+) punto=(\d+) seq={seq} juegos={(_solo ? 1 : 2)} clase=(\S+) actor=(\S+)|DESINCRONIZACION seq={seq} .*)$", lineasAna, plazoBarrera + 120, callado: true);
        string como = fin is null ? (ninguna ? "NINGUN JUEGO LA APLICO (se vuelve a conceder)" : "SIN VEREDICTO") : fin.Value.M.Groups[2].Success ? $"barreras iguales -> {fin.Value.M.Groups[4].Value} {fin.Value.M.Groups[5].Value}" : "DESINCRONIZACION";
        Decir($"    acampada: accion {seq} (turno {numTurno}, {dueno} por la consola de {suyo.Nombre}): {commit.Value.M.Groups[3].Value}  A={apA?.M.Groups[1].Value ?? "?"} B={apB?.M.Groups[1].Value ?? "?"}{(apA?.M.Groups[1].Value == "NO_APLICADA" ? " (" + apA.Value.M.Groups[2].Value.Trim() + ")" : "")}; {como}");
        acampada.Add($"{commit.Value.M.Groups[3].Value} origen={dueno} {(ninguna ? "no-aplicada" : "aplicada")}");
        if (ninguna) return true;
        if (apA is null || apB is null || apA.Value.M.Groups[1].Value != "APLICADA" || apB.Value.M.Groups[1].Value != "APLICADA")
            Fallo($"acampada {seq} «{commit.Value.M.Groups[3].Value}»: no se aplico en los dos juegos");
        if (fin is null) throw new Abortar($"acampada {seq}: el Guardian no dio veredicto de las barreras.");
        if (!fin.Value.M.Groups[2].Success)
        {
            Fallo($"acampada {seq}: DESINCRONIZACION que no se provoco");
            Reparacion(ana, beto, fin.Value.I, seq, ref reparado, ref reparacionS);
        }

        return true;
    }
}
