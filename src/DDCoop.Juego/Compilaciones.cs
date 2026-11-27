using System.Globalization;

namespace DDCoop.Juego;

/// <summary>Un cambio de bytes de CODIGO del juego en memoria (orden `parche` del agente): solo se aplica si lo que
/// hay es <c>Antes</c>. La carpeta del juego no se toca.</summary>
/// <param name="Rva">Donde, relativo a la base de Darkest.exe.</param>
public sealed record ParcheDeCodigo(string Nombre, long Rva, string AntesHex, string DespuesHex, string Porque)
{
    public byte[] Antes => Convert.FromHexString(AntesHex);
    public byte[] Despues => Convert.FromHexString(DespuesHex);
}

/// <summary>
/// Lo que el cooperativo sabe de UNA compilacion concreta del ejecutable del juego: donde estan sus generadores de
/// azar y que parches de codigo lleva. TODO esto son direcciones (RVA) que cambian con cada compilacion: por eso
/// la clave es el SHA-256 del ejecutable y no hay ninguna constante suelta fuera de <see cref="Compilaciones"/>.
/// </summary>
/// <param name="Sha256">SHA-256 del ejecutable, en hexadecimal minuscula.</param>
/// <param name="Generadores">nombre (el del agente: rules, presentacion, anonimo, battle) -> sitio. Sitio =
/// <c>HEX</c> (RVA del estado) o <c>HEX+HEX</c> (RVA de un puntero + desplazamiento: el generador cuelga de un
/// objeto que no siempre existe).</param>
public sealed record Compilacion(string Sha256, string Nombre, int BuildSteam, string Variante,
    IReadOnlyDictionary<string, string> Generadores, IReadOnlyList<ParcheDeCodigo> Parches)
{
    /// <summary>[E3b] EL MAPA DE MEMORIA de esta compilacion para el agente (orden `combate` y porteria por zonas):
    /// nombre -> numero en hexadecimal (RVA o desplazamiento). SOLO entran direcciones VERIFICADAS EN VIVO por el
    /// laboratorio (<c>..\..\..\Darkest Laboratorio\investigacion\re\vivo-verificado.json</c>, estado `verificada`).
    /// Vacio = esta compilacion no tiene fuente de memoria para el combate: sin ella no hay expedicion cooperativa
    /// (<see cref="TieneCombate"/>).</summary>
    public IReadOnlyDictionary<string, string> Mapa { get; init; } = new Dictionary<string, string>();

    /// <summary>[H4b] Lo que la MAZMORRA lee de la memoria (desde fuera, por la orden `leer` del agente): desplazamientos
    /// sobre <c>[raid]</c> de la X del grupo (`x_grupo`) y de la luz (`luz`). [MEDIDO por el laboratorio:
    /// `mazmorra.py` RAID_X / RAID_LUZ; INFORME mazmorra seccion 3]. No van al agente (no entran en
    /// <see cref="ConfiguracionDelAgente"/>). Vacio = sin andador fino en esta compilacion.</summary>
    public IReadOnlyDictionary<string, string> Mazmorra { get; init; } = new Dictionary<string, string>();

    public long DesplazamientoDeMazmorra(string nombre) =>
        Mazmorra.TryGetValue(nombre, out string? hex) ? long.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture) : -1;

    /// <summary>[E3b] Indices de los estados <c>bs_*</c> de la maquina de combate que el cooperativo distingue por
    /// numero (la tabla de nombres es de cada compilacion): eleccion de habilidad, eleccion de objetivo y «despues
    /// del turno» (la animacion de lo ejecutado). -1 si la compilacion no los trae.</summary>
    public int BsElige => Numero("bs_elige");
    public int BsObjetivo => Numero("bs_objetivo");
    public int BsDespues => Numero("bs_despues");

    public bool TieneCombate => Mapa.ContainsKey("raid") && Mapa.ContainsKey("bs_elige");

    private int Numero(string clave) =>
        Mapa.TryGetValue(clave, out string? hex) ? int.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture) : -1;

    /// <summary>RVA del estado del generador `Rules` (el unico que <see cref="Operaciones"/> lee y escribe por
    /// direccion; los demas van por la orden `azar` del agente).</summary>
    public long RvaRules => long.Parse(Generadores[Compilaciones.Rules], NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    /// <summary>La parte de la configuracion de arranque del agente que depende de la compilacion y del cooperativo:
    /// <c>rules=HEX;azar_NOMBRE=SITIO;...;foco_fijo=1</c> (Entrada.Iniciar del agente; docs\PLATAFORMA.md).</summary>
    public string ConfiguracionDelAgente(bool focoFijo = true)
    {
        var partes = new List<string> { "rules=" + Generadores[Compilaciones.Rules] };
        foreach (var (nombre, sitio) in Generadores.OrderBy(g => g.Key, StringComparer.Ordinal))
            if (nombre != Compilaciones.Rules) partes.Add($"azar_{nombre}={sitio}");
        foreach (var (nombre, valor) in Mapa.OrderBy(m => m.Key, StringComparer.Ordinal)) partes.Add($"mapa_{nombre}={valor}");
        partes.Add("foco_fijo=" + (focoFijo ? "1" : "0"));
        return string.Join(';', partes);
    }
}

/// <summary>El ejecutable no esta en la tabla: el lanzador del cooperativo se niega a manejarlo.</summary>
public sealed class CompilacionDesconocida(string mensaje) : Exception(mensaje);

/// <summary>
/// TABLA POR COMPILACION del cooperativo (clave = SHA-256 del ejecutable). Con un ejecutable que no este aqui el
/// lanzador SE NIEGA (<see cref="DeEjecutable"/> lanza <see cref="CompilacionDesconocida"/> diciendo por que):
/// sellar el azar o parchear con las direcciones de otra compilacion escribiria en memoria al azar.
/// PARA ANADIR UNA COMPILACION (tras una actualizacion del juego): volver a situar cada generador y cada parche
/// con el laboratorio (`..\..\..\Darkest Laboratorio\herramientas\re\`, `guiones\azar_en_memoria.py`,
/// `guiones\plataforma_azar.py`, `guiones\azar_ladridos.py`) y anadir su fila; nunca copiar las de otra. Los parches de
/// 12 bytes llevan desplazamientos RELATIVOS (`lea rcx,[rip+d]`, `call rel32`): se recalculan para su RVA, no se copian.
/// Como se hizo la segunda (26437048): `..\..\..\Darkest Laboratorio\investigacion\PORT-26437048.md` y
/// `docs\PORT-26437048.md`. Las pruebas `CompilacionNuevaPruebas` exigen que cada fila tenga las mismas claves que las
/// demas y que sus parches casen con lo que dicen (y con el ejecutable instalado, si esta).
/// </summary>
public static class Compilaciones
{
    // Nombres de generador: los del agente (orden `azar`) y los del esquema 1 del conjunto de azar del protocolo.
    public const string Rules = "rules", Presentacion = "presentacion", Anonimo = "anonimo", Battle = "battle";

    /// <summary>Ejecutable SIN Steam (`_windowsnosteam\win64\Darkest.exe`, 19.199.488 bytes) del build de Steam
    /// 25463639 ("Version: 28063"). [MEDIDO en el laboratorio el 2026-10-05: docs\EXPERIMENTOS.md filas H3, X-1 y
    /// X-5; docs\PLATAFORMA.md].</summary>
    public static readonly Compilacion SinSteam25463639 = new(
        Sha256: "90c6d3c14c3f8984276c56e283d555ff61d7e95cc5da37bfdbab06ec86280b05",
        Nombre: "sin Steam, build 25463639",
        BuildSteam: 25463639,
        Variante: "_windowsnosteam",
        Generadores: new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [Rules] = "2AA4458",            // estado de `Rules`, en .data [MEDIDO: leer = ultima Seed del registro; escribir sella]
            [Presentacion] = "2A35CF0",     // el de presentacion (objeto en 2A35CE8): callado, ni se guarda ni sale en el registro
            [Anonimo] = "2AA4478",
            [Battle] = "1158040+4B90",      // cuelga de la incursion: fuera de un combate el puntero vale 0
        },
        Parches:
        [
            // El ladrido de echar a andar: 5 % en el generador de presentacion y, si sale, elegia al heroe con
            // `Rules` (un `int range: 4` de mas, segun COMO se ande). Con el parche lo elige con el de presentacion.
            new ParcheDeCodigo("ladrido-al-andar", 0x73B254, "4533C0", "41B001",
                "el ladrido de echar a andar deja de gastar Rules (X-1, B-1)"),

            // [E3b] Los otros OCHO sitios «usar presentacion» de B-1, VERIFICADOS EN VIVO uno a uno por el laboratorio
            // el 2026-10-05 (vivo-verificado.json: parche_ladrido_retroceder, parches_antorcha_heroe,
            // parches_antorcha_probabilidad, parche_ladrido_ataque_monstruo, los_nueve_parches_juntos). Se aplican en
            // el menu, antes de entrar (los de 12 bytes no son una escritura atomica).
            new ParcheDeCodigo("ladrido-al-retroceder", 0x7545F7, "4533C0", "41B001", "el ladrido de retroceder deja de gastar Rules (B-1)"),
            new ParcheDeCodigo("antorcha-50-heroe", 0x7625DC, "4533C0", "41B001", "ladrido de antorcha (umbral 50): el heroe se elige con presentacion"),
            new ParcheDeCodigo("antorcha-25-heroe", 0x7626A3, "4533C0", "41B001", "ladrido de antorcha (umbral 25): el heroe se elige con presentacion"),
            new ParcheDeCodigo("antorcha-0-heroe", 0x762770, "4533C0", "41B001", "ladrido de antorcha (umbral 0): el heroe se elige con presentacion"),
            new ParcheDeCodigo("antorcha-50-probabilidad", 0x762565, "488D0DE41E3402E89F93B2FF", "488D0D7C372D02E8BF90B2FF",
                "ladrido de antorcha (umbral 50): la probabilidad se tira con presentacion"),
            new ParcheDeCodigo("antorcha-25-probabilidad", 0x762629, "488D0D201E3402E8DB92B2FF", "488D0DB8362D02E8FB8FB2FF",
                "ladrido de antorcha (umbral 25): la probabilidad se tira con presentacion"),
            new ParcheDeCodigo("antorcha-0-probabilidad", 0x7626F6, "488D0D531D3402E80E92B2FF", "488D0DEB352D02E82E8FB2FF",
                "ladrido de antorcha (umbral 0): la probabilidad se tira con presentacion"),
            new ParcheDeCodigo("ladrido-ataque-de-monstruo", 0x594E91, "4533C0", "41B001",
                "cada ataque de monstruo deja de gastar un `int range: 4` de Rules (en TODAS las maquinas o en ninguna)"),
        ])
    {
        // [E3b] Solo lo que `vivo-verificado.json` da por `verificada` (2026-10-05, 50 turnos en cuatro combates).
        // NO entran: Raid+0x4FB8 (refutada: siempre -1), el destino de un movimiento (no esta en Actor+0x8F0), ni
        // nada marcado `sin_comprobar`.
        Mapa = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["raid"] = "1158040",           // g_pRaid: puntero a la incursion (0 fuera de una)
            ["estado"] = "4B20",            // u32 [raid]+: estado bs_* (0 = bs_none)                      hecho estado_de_combate
            ["indice"] = "4938",            // i32 [raid]+: turno actual (Battle+0xA0) sobre el vector     hecho a_quien_le_toca
            ["turnos"] = "48B8",            // std::vector de turnos (24 bytes: Actor*, float iniciativa)  idem
            ["directo"] = "4968",           // u64 [raid]+: Actor* del turno (Battle+0xD0)                 hecho actor_del_turno_directo
            ["ronda"] = "4940",             // i32 [raid]+: ronda (Battle+0xA8)                            hecho ronda
            ["vt_heroe"] = "E5EFA0",        // RVA de la tabla virtual de Hero                             hecho a_quien_le_toca
            ["vt_monstruo"] = "E7D978",     // RVA de la tabla virtual de Monster                          idem
            ["id_heroe"] = "130C",          // u32 Actor+: id de plantel                                   idem
            ["guid_monstruo"] = "12B0",     // u32 Actor+: battle_guid                                     idem
            ["habilidad"] = "8E0",          // u64 Actor+: ActorCombatSkill* (id = cadena C en +8)         hecho habilidad_elegida
            ["objetivos"] = "8F0",          // std::vector<Actor*> Actor+                                  hecho objetivos_elegidos
            ["mascara"] = "1018",           // u32 Actor+: mascara de rangos                               hecho campana_cartera_plantel_semana
            ["app"] = "2A35DB8",            // u32: estado de aplicacion as_*                              hecho estado_de_aplicacion
            ["arena"] = "2A34C8B",          // u8: modo arena (Butcher's Circus); solo se ha visto el 0    hecho modo_arena
            ["bs_elige"] = "1D",            // 29 bs_turn_select_skill (VERIFICACION-VIVO.md, seccion 3)
            ["bs_objetivo"] = "1E",         // 30 bs_turn_select_targets
            ["bs_despues"] = "22",          // 34 bs_after_turn
        },
        // [H4b] mazmorra.py: RAID_X = 0x294 (float, X del grupo en la zona; baldosa = int((X + 360) / 720)),
        // RAID_LUZ = 0x5F14 (float, luz 0..100). MEDIDOS por el laboratorio el 2026-10-05 (autoprueba de mazmorra 43/43).
        Mazmorra = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["x_grupo"] = "294",
            ["luz"] = "5F14",
        },
    };

    /// <summary>Ejecutable SIN Steam (`_windowsnosteam\win64\Darkest.exe`, 19.267.072 bytes, fecha 4-nov-2026 13:04) del build
    /// de Steam 26437048 (Steam actualizo el juego el 4-nov-2026). Cada numero sale de una firma con EXACTAMENTE una
    /// coincidencia en el fichero (caja de ingenieria inversa del laboratorio) y se MIDIO en el juego real el 27-nov-2026
    /// (autopruebas de combate, mazmorra, pueblo, gemelas largas, memoria y `guiones\azar_parches.py --verificar`): tabla
    /// vieja -> nueva, como salio cada numero y su medida en `..\..\..\Darkest Laboratorio\investigacion\PORT-26437048.md`
    /// seccion 2.1. Lo que cambia respecto de 25463639: todas las RVA; dentro de Actor, los campos desde +0x1018 se
    /// desplazan +0x70 (`id_heroe`, `guid_monstruo`, `mascara`); los de Raid y Battle, los estados bs_* y los de la mazmorra, igual.
    /// Los tres parches de 12 bytes llevan sus relativos RECALCULADOS para esta compilacion (antes: `lea rcx,[g_Rules]`
    /// 2AB5D10 y `call prng_minstd_wrapped::uniform` 28D520; despues: `lea rcx,[g_Presentacion]` 2A47058 y
    /// `call prng_minstd::uniform` 28D240).</summary>
    public static readonly Compilacion SinSteam26437048 = new(
        Sha256: "21518d0d79b0ba1b7d1be9e48c7324019c4029d470785b23d11c5debed200e71",
        Nombre: "sin Steam, build 26437048",
        BuildSteam: 26437048,
        Variante: "_windowsnosteam",
        Generadores: new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [Rules] = "2AB5D18",            // firma azar#g_Rules.estado (objeto g_Rules en 2AB5D10) [MEDIDO 27-nov: combate.py sella y casa con el registro]
            [Presentacion] = "2A47060",     // firma azar#g_Presentacion.estado (objeto en 2A47058)
            [Anonimo] = "2AB5D38",          // firma azar#g_Anon.estado
            [Battle] = "1168658+4B90",      // g_pRaid (objetos#g_pRaid) + Raid.battle 0x4898 + Battle.prng 0x2F0 + 8, como antes
        },
        Parches:
        [
            // Los mismos nueve sitios «usar presentacion» que en 25463639, situados por su firma (azar#parche.*, una
            // coincidencia cada una) y con los bytes de ANTES leidos en el fichero de esta compilacion. Verificados en vivo
            // uno a uno el 27-nov-2026 (`guiones\azar_parches.py --verificar` 14/14 + 3/3; gemelas largas con los nueve).
            new ParcheDeCodigo("ladrido-al-andar", 0x746F64, "4533C0", "41B001",
                "el ladrido de echar a andar deja de gastar Rules (X-1, B-1)"),
            new ParcheDeCodigo("ladrido-al-retroceder", 0x760367, "4533C0", "41B001", "el ladrido de retroceder deja de gastar Rules (B-1)"),
            new ParcheDeCodigo("antorcha-50-heroe", 0x76E36C, "4533C0", "41B001", "ladrido de antorcha (umbral 50): el heroe se elige con presentacion"),
            new ParcheDeCodigo("antorcha-25-heroe", 0x76E433, "4533C0", "41B001", "ladrido de antorcha (umbral 25): el heroe se elige con presentacion"),
            new ParcheDeCodigo("antorcha-0-heroe", 0x76E500, "4533C0", "41B001", "ladrido de antorcha (umbral 0): el heroe se elige con presentacion"),
            new ParcheDeCodigo("antorcha-50-probabilidad", 0x76E2F5, "488D0D147A3402E81FF2B1FF", "488D0D5C8D2D02E83FEFB1FF",
                "ladrido de antorcha (umbral 50): la probabilidad se tira con presentacion"),
            new ParcheDeCodigo("antorcha-25-probabilidad", 0x76E3B9, "488D0D50793402E85BF1B1FF", "488D0D988C2D02E87BEEB1FF",
                "ladrido de antorcha (umbral 25): la probabilidad se tira con presentacion"),
            new ParcheDeCodigo("antorcha-0-probabilidad", 0x76E486, "488D0D83783402E88EF0B1FF", "488D0DCB8B2D02E8AEEDB1FF",
                "ladrido de antorcha (umbral 0): la probabilidad se tira con presentacion"),
            new ParcheDeCodigo("ladrido-ataque-de-monstruo", 0x59ED11, "4533C0", "41B001",
                "cada ataque de monstruo deja de gastar un `int range: 4` de Rules (en TODAS las maquinas o en ninguna)"),
        ])
    {
        // Las mismas claves que 25463639, cada una MEDIDA en el juego real el 27-nov-2026 (PORT-26437048.md seccion 3:
        // vivo.py partes pueblo y combate, combate.py, mazmorra.py). `directo` no tiene firma propia: Raid.battle + 0xD0,
        // como antes, y se midio igual a iniciativa[turno].actor en 176 sucesos sin ninguna diferencia.
        Mapa = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["raid"] = "1168658",           // objetos#g_pRaid
            ["estado"] = "4B20",            // objetos#Raid.battle_estado (Raid.battle 0x4898 + Battle+0x288)
            ["indice"] = "4938",            // Raid.battle + objetos#Battle.turno_actual 0xA0
            ["turnos"] = "48B8",            // Raid.battle + objetos#Battle.iniciativa_ini 0x20
            ["directo"] = "4968",           // Raid.battle + 0xD0 (sin firma; medido)
            ["ronda"] = "4940",             // Raid.battle + objetos#Battle.ronda 0xA8
            ["vt_heroe"] = "E6CA08",        // RTTI objetos#Hero::vftable
            ["vt_monstruo"] = "E8BFE8",     // RTTI objetos#Monster::vftable
            ["id_heroe"] = "137C",          // Hero::vf5_guid (48F370: mov eax,[rcx+0x137c]; ret) = objetos#Hero.roster_guid
            ["guid_monstruo"] = "1320",     // Monster::vf5_guid (5E8790: mov eax,[rcx+0x1320]; ret)
            ["habilidad"] = "8E0",          // objetos#Actor.habilidad_elegida
            ["objetivos"] = "8F0",          // objetos#Actor.objetivos
            ["mascara"] = "1088",           // objetos#Actor.rango_mascara
            ["app"] = "2A47128",            // objetos#g_Darkest.estado_actual (g_Darkest+0x16F8; antes +0x1678)
            ["arena"] = "2A45F7B",          // objetos#g_Darkest.modo_arena (g_Darkest+0x54B); solo se ha visto el 0
            ["bs_elige"] = "1D",            // caja#Battle_nombres_de_estado: los mismos 50 nombres en el mismo orden
            ["bs_objetivo"] = "1E",
            ["bs_despues"] = "22",
        },
        Mazmorra = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["x_grupo"] = "294",            // objetos#Raid.x_grupo [MEDIDO: == ultimo «Moved onto areatile»]
            ["luz"] = "5F14",               // objetos#Raid.antorcha [MEDIDO: azar_parches escribe la luz y dispara los ladridos]
        },
    };

    private static readonly Dictionary<string, Compilacion> PorSha = new(StringComparer.OrdinalIgnoreCase)
    {
        [SinSteam25463639.Sha256] = SinSteam25463639,
        [SinSteam26437048.Sha256] = SinSteam26437048,
    };

    public static IReadOnlyCollection<Compilacion> Todas => PorSha.Values;

    /// <summary>La fila de ese SHA-256 (hexadecimal, da igual mayusculas), o null.</summary>
    public static Compilacion? Buscar(string sha256) => PorSha.GetValueOrDefault(sha256.Trim());

    /// <summary>Calcula el SHA-256 de ese ejecutable y devuelve su fila. Si no esta en la tabla lanza
    /// <see cref="CompilacionDesconocida"/> con un texto para una persona.</summary>
    public static Compilacion DeEjecutable(string rutaEjecutable)
    {
        if (!File.Exists(rutaEjecutable)) throw new CompilacionDesconocida("no existe el ejecutable del juego: " + rutaEjecutable);
        string sha = Instalacion.Sha256(rutaEjecutable);
        return Buscar(sha) ?? throw new CompilacionDesconocida(
            $"no manejo este ejecutable: «{rutaEjecutable}» tiene SHA-256 {sha} y no esta en la tabla de compilaciones del " +
            $"cooperativo (conocidas: {string.Join("; ", Todas.Select(c => $"{c.Nombre} = {c.Sha256}"))}). Las direcciones de los " +
            "generadores de azar y los parches son de cada compilacion: con otras se escribiria en memoria al azar. " +
            "Hace falta el ejecutable sin Steam de esa compilacion o anadir la nueva a DDCoop.Juego\\Compilaciones.cs.");
    }
}
