using System.Diagnostics;
using System.Globalization;

namespace DDCoop.Juego;

/// <summary>
/// [H4b] LA MAZMORRA FUERA DE COMBATE sobre el juego real (docs\DISENO-MAZMORRA-COOP.md seccion 9). Porte de lo que
/// este hito usa de `mazmorra.py` (`recorrer`, `elegir_sala`, `abrir_curio`, `resolver_curio`, `botin`,
/// `resolver_obstaculo`, `resolver_hambre`, `abandonar`, `mision_completada`, `resultados_hasta_pueblo`):
///  - APLICAR una orden de mazmorra (<see cref="AplicarOrdenDeMazmorra"/>): ANTES de tocar nada comprueba que el grupo
///    esta en el punto que esa orden resuelve (si no, <c>Aplicada</c> false con el porque y nada cambia); despues
///    aplica por entrada sintetica (eventos propios del agente) y, si queda en un pasillo, SIGUE ANDANDO hacia la sala
///    destino hasta la parada siguiente (combate, pergamino, curiosidad pendiente, sala). Vuelve parado.
///  - PARADAS (<see cref="ParadaDeMazmorra"/>, la usa <c>DondeEsta</c>): pergamino abierto (botin, curiosidad,
///    escombros, hambre, mision completada), curiosidad pendiente junto al grupo, sala o pasillo quietos, pueblo.
///    Mientras se aplica una orden no hay parada (el andador manda).
///  - INTERPRETAR lo que el LIDER confirmo en su juego (<see cref="InterpretarConfirmacionDeMazmorra"/>; porteria en
///    modo <c>mazmorra</c>): clic en una sala del mapa, en un boton de pergamino, en la retirada o la mision.
/// El MAPA (grafo, curiosidades, obstaculos) sale de la PARTIDA por el lector que pone el demonio
/// (<see cref="FijarLectorDeMapa"/>: codec DSON, que esta biblioteca no conoce).
/// </summary>
public sealed partial class JuegoEnMarcha
{
    /// <summary>X respecto al centro de la baldosa donde se prueba `up` ante una curiosidad de pasillo [MEDIDO,
    /// laboratorio: desde −260 abre a la primera, 5 de 5].</summary>
    private static readonly double[] PasosDeCurio = { -260.0, -150.0, -40.0, 70.0, 180.0 };

    /// <summary>Calma de una parada de mazmorra (los pergaminos entran con animacion): mas que la de combate.</summary>
    public const int CalmaDeMazmorraMs = 700;

    private Func<string, MapaDeMazmorra?>? _lectorDeMapa;
    private MapaDeMazmorra? _mapa;
    private long _marcaDelMapa = -1;
    private volatile bool _aplicandoMazmorra;
    private int _ordenesDeMazmorra;
    private string _origen = "", _destino = "";
    private readonly HashSet<string> _curiosPasados = new(StringComparer.Ordinal);
    private readonly RastroDeMazmorra _rastro = new();              // sucesos de mazmorra del registro (bajo _cerrojo)
    private string _zonaVista = "";                                 // ultima `move to area` desde la ultima carga
    private int _entradaDeZona = -1;                                // su `tile N` (por que extremo se entro al pasillo)
    private long _finDeCombateMs;
    private bool _botinEnElCombate;

    // [H4c] acampada, trampas vistas, tiradas vistas
    private TurnosDeAcampada? _acampada;
    private int _cargasRevisadas = -1;                              // carga de campana en la que se miro si la partida acampaba
    private readonly HashSet<string> _trampasDecididas = new(StringComparer.Ordinal);   // vista y ya decidida: no se para otra vez
    private readonly HashSet<string> _trampasSaltadas = new(StringComparer.Ordinal);    // ya contada como pisada (no dos veces)
    private long _tiradasVistas;                                    // tiradas de azar del registro (bajo _cerrojo)
    private IReadOnlyDictionary<string, HabilidadDeAcampada>? _habilidadesDeAcampada;

    /// <summary>Lo pone el demonio: lee el mapa de la partida (carpeta de perfil -> mapa, o null sin incursion).</summary>
    public void FijarLectorDeMapa(Func<string, MapaDeMazmorra?> lector)
    {
        _lectorDeMapa = lector;
        _marcaDelMapa = -1;
    }

    /// <summary>Lo que el andador ha ido apuntando (para el detalle de una orden y las trazas).</summary>
    public IReadOnlyList<string> UltimoRelatoDeMazmorra { get; private set; } = [];

    // ---- registro: los sucesos que la mazmorra necesita (los alimenta Situacion, de forma incremental) ----------

    private void AnotarSucesoDeMazmorra(Suceso s)
    {
        if (s.Linea.Contains("as_load_campaign", StringComparison.Ordinal)) { _zonaVista = ""; _entradaDeZona = -1; }
        if (s.EsTiradaDeAzar)
        {
            _tiradasVistas++;
            return;
        }

        switch (s.Tipo)
        {
            case TipoSuceso.Zona:
                _zonaVista = s["zona"];
                _entradaDeZona = int.TryParse(s["baldosa"], NumberStyles.None, CultureInfo.InvariantCulture, out int t) ? t : -1;
                break;
            case TipoSuceso.InicioCombate:
                _botinEnElCombate = false;
                break;
            case TipoSuceso.Botin:
                if (_combate.Estado.Length > 0) _botinEnElCombate = true;
                break;
            case TipoSuceso.CambioEstadoCombate when s["a"] == "bs_none" && s["de"] != "bs_none":
                _finDeCombateMs = Environment.TickCount64;
                break;
        }

        if (EntraEnElRastro(s)) _rastro.Anadir(s);
    }

    /// <summary>¿Guarda el rastro de mazmorra este suceso del registro? (las tiradas de azar solo se cuentan). [H4c] La acampada
    /// empieza con `OnPanelChanged()` (la narracion `camp` no es firme) y el grupo se levanta con un bloque `[CB] RERANK-POS`
    /// [MEDIDO 2026-10-16]. Publica para que las pruebas armen el rastro como el andador. [28-nov-2026] Tambien la CARGA de la
    /// campana (`as_load_campaign`): es un corte para la zona de una pisada (al cargar con el grupo en un pasillo el juego no
    /// escribe `move to area`; <see cref="MapaDeMazmorra.CurioRobada"/>).</summary>
    public static bool EntraEnElRastro(Suceso s) =>
        !s.EsTiradaDeAzar && (s.Tipo == TipoSuceso.PosicionActor || s.EsCargaDeCampana
            || s.Tipo == TipoSuceso.Otro && s.Linea.Contains("DungeonController: OnPanelChanged", StringComparison.Ordinal)
            || s.Tipo is TipoSuceso.Zona or TipoSuceso.Baldosa or TipoSuceso.Puerta or TipoSuceso.InicioCombate or TipoSuceso.Narracion
                or TipoSuceso.Botin or TipoSuceso.EntradaActiva or TipoSuceso.MonstruosDerrotados
            || s.Tipo == TipoSuceso.CambioEstadoCombate && s["a"] == "bs_none");

    /// <summary>[H4c] Cuantas tiradas de azar lleva el registro (para saber si una tecla hizo algo que no deja linea).</summary>
    private long Tiradas()
    {
        Situacion();
        lock (_cerrojo) return _tiradasVistas;
    }

    private long Marca()
    {
        Situacion();
        lock (_cerrojo) return _rastro.Marca;
    }

    /// <summary>[28-nov-2026] <see cref="RastroDeMazmorra.Copia"/> de una vez, bajo el cerrojo.</summary>
    private (List<Suceso> Rastro, int Primero, long Hasta) RastroDesde(long marca)
    {
        Situacion();
        lock (_cerrojo) return _rastro.Copia(marca);
    }

    private List<Suceso> Desde(long marca)
    {
        Situacion();
        lock (_cerrojo) return _rastro.Desde(marca);
    }

    private static bool EsCorte(Suceso s) =>
        s.Tipo is TipoSuceso.InicioCombate or TipoSuceso.Zona or TipoSuceso.Narracion or TipoSuceso.Puerta
        || s.Tipo == TipoSuceso.EntradaActiva && s["activa"] == "no";

    // ---- mapa y donde esta el grupo ---------------------------------------------------------------------------

    /// <summary>El mapa de la partida (se relee solo si la partida ha cambiado en disco). Null sin lector o sin incursion.</summary>
    public MapaDeMazmorra? Mapa()
    {
        if (_lectorDeMapa is null) return null;
        long marca = 0;
        foreach (string f in new[] { "persist.map.json", "persist.raid.json" })
        {
            var info = new FileInfo(Path.Combine(CarpetaPerfil, f));
            if (info.Exists) marca = unchecked(marca * 31 + info.LastWriteTimeUtc.Ticks + info.Length);
        }

        if (marca != _marcaDelMapa || _mapa is null)
        {
            try { _mapa = _lectorDeMapa(CarpetaPerfil); }
            catch (Exception e) when (e is not OutOfMemoryException) { return _mapa; }   // a medio escribir: vale la anterior
            _marcaDelMapa = marca;
        }

        return _mapa;
    }

    /// <summary>La zona del grupo: la del registro (si desde la ultima carga ya dijo alguna) o la de la partida.</summary>
    private string ZonaActual(MapaDeMazmorra? mapa)
    {
        Situacion();
        lock (_cerrojo) if (_zonaVista.Length > 0) return _zonaVista;
        return mapa?.Zona ?? "";
    }

    /// <summary>Por que sala se entro en el pasillo (porte de <c>origen_del_pasillo</c>).</summary>
    private string OrigenDelPasillo(MapaDeMazmorra mapa, string pasillo)
    {
        var p = mapa.Pasillos[pasillo];
        if (_origen == p.De || _origen == p.A) return _origen;
        lock (_cerrojo)
        {
            if (_zonaVista == pasillo && _entradaDeZona == 0) return p.De;
            if (_zonaVista == pasillo && _entradaDeZona == p.NCasillas - 1) return p.A;
        }

        if (mapa.SalaAnterior == p.De || mapa.SalaAnterior == p.A) return mapa.SalaAnterior;
        return p.Invertido ? p.A : p.De;
    }

    /// <summary>En un pasillo, la curiosidad pendiente (y no pasada) junto al grupo: a la altura de su baldosa, entre
    /// centro − 310 y centro + 180 (donde el grupo se para y `up` la abre).</summary>
    private BaldosaEnMarcha? CurioCercana(MapaDeMazmorra mapa, string pasillo, double x)
    {
        var casillas = mapa.CasillasEnMarcha(pasillo, OrigenDelPasillo(mapa, pasillo));
        return casillas.FirstOrDefault(c => c.Casilla.CurioPendiente && !_curiosPasados.Contains(pasillo + ":" + c.Marcha)
                                            && x >= c.Centro - 310 && x <= c.Centro + 180);
    }

    /// <summary>¿El pergamino «curio» abierto en un pasillo es de ESCOMBROS? (la baldosa actual o la de delante lleva
    /// obstaculo, o el registro acaba de decir `entry type: obstacle`).</summary>
    private bool EsObstaculoAqui(MapaDeMazmorra? mapa, string zona)
    {
        lock (_cerrojo)
            if (_rastro.Ultimos(8).Any(s => s.Tipo == TipoSuceso.Narracion && s["tipo"].StartsWith("obstacle", StringComparison.Ordinal)))
                return true;
        if (mapa is null || !zona.StartsWith("co", StringComparison.Ordinal) || !mapa.Pasillos.ContainsKey(zona)) return false;
        double x = Ops.XDelGrupo() ?? 0;
        var casillas = mapa.CasillasEnMarcha(zona, OrigenDelPasillo(mapa, zona));
        int aqui = Math.Clamp((int)((x + 360.0) / MapaDeMazmorra.AnchoDeBaldosa), 0, casillas.Count - 1);
        static bool Pendiente(CasillaDeMapa c) => c.Obstaculo != 0 && c.Contenido == 4;
        return Pendiente(casillas[aqui].Casilla) || (aqui + 1 < casillas.Count && Pendiente(casillas[aqui + 1].Casilla));
    }

    /// <summary>Escombros PENDIENTES (`content` 4; ya quitados quedan a 0 con el `obstacle` fijo [MEDIDO en
    /// `ruinas-3-salas`]) justo delante del grupo: a menos de 260 unidades del borde de entrada de su baldosa.
    /// [MEDIDO 2026-10-07, e2e_h4 pasada 2] tras RECARGAR ante unos escombros el juego deja al grupo en el borde de esa
    /// baldosa (x=1080 en corG) SIN el pergamino: andar no lo abre y el andador se quedaba «parado sin motivo».</summary>
    private BaldosaEnMarcha? ObstaculoDelante(MapaDeMazmorra mapa, string pasillo, double x)
    {
        var casillas = mapa.CasillasEnMarcha(pasillo, OrigenDelPasillo(mapa, pasillo));
        return casillas.FirstOrDefault(c => c.Casilla.Obstaculo != 0 && c.Casilla.Contenido == 4 && Math.Abs(x - (c.Centro - 360.0)) < 260.0);
    }

    /// <summary>Abre el pergamino de unos escombros que estan delante: retroceder hasta cruzar el borde de su baldosa y
    /// volver a avanzar contra ellos. Devuelve la ventana que quede.</summary>
    /// <remarks>[MEDIDO 2026-10-07, instancia P, perfil copiado de la pasada abortada del coordinador:
    /// `herramientas\e2e_h4\estados\escombros-tras-recargar`] recien cargado el grupo esta en x=1080 (el borde de entrada
    /// de la baldosa de los escombros) SIN pergamino; `up` NO hace nada (ni linea en el registro) y empujar a la derecha
    /// tampoco (parado en 1080); RETROCEDER hasta cruzar el borde (x 1080 -> 936, `Moved onto areatile`) y volver a
    /// avanzar (hasta 1130,6: `Moved onto areatile` + `Narration: entry type: obstacle`) SI saca el pergamino. Se anda
    /// HASTA UNA X (no por tiempo): asi los dos juegos cruzan las mismas baldosas y gastan las mismas tiradas de
    /// `hallway_stress` (al retroceder, 55 % de 5 de estres: regla de juego, va sellada).</remarks>
    private VentanaDeMazmorra AbrirObstaculo(List<string> relato)
    {
        var mapa = Mapa();
        string zona = ZonaActual(mapa);
        double x = Ops.XDelGrupo() ?? 0;
        var o = mapa is null || !mapa.Pasillos.ContainsKey(zona) ? null : ObstaculoDelante(mapa, zona, x);
        if (o is null)
        {
            relato.Add($"no hay escombros pendientes delante (x={x:0})");
            return Ops.Ventana();
        }

        double atras = o.Centro - 360.0 - 120.0;
        var (m1, _) = AndarCon("left", atras, Marca(), 5000);
        Thread.Sleep(300);
        var (m2, c2) = AndarCon("right", null, Marca(), 6000);
        var v = Ops.VentanaFirme(3000);
        relato.Add($"escombros delante sin pergamino (x={x:0}): atras hasta x<={atras:0} ({m1}), adelante ({m2}{(c2 is null ? "" : " " + c2.Tipo)}) -> {v}");
        return v;
    }

    /// <summary>[H4c] Una trampa VISTA (y no pasada) justo delante del grupo: su borde de entrada a mas de 0 y como mucho
    /// 400 unidades por delante. [MEDIDO 2026-10-16, coPQ] el grupo NO se para solo ante una trampa vista (andando
    /// salta); `up` la desarma a 90 del borde y no hace nada a 270.</summary>
    private BaldosaEnMarcha? TrampaDelante(MapaDeMazmorra mapa, string pasillo, double x)
    {
        return MapaDeMazmorra.TrampaVistaDelante(mapa.CasillasEnMarcha(pasillo, OrigenDelPasillo(mapa, pasillo)), pasillo, x, _trampasDecididas);
    }

    /// <summary>[H4c] Donde se pulsa `up` para la puerta del final de un pasillo: [MEDIDO 2026-10-16] en un pasillo de 6
    /// baldosas, en x=3470 cruza y en x=3830 (pasado el marco) no.</summary>
    private static double PuntoDePuerta(PasilloDeMapa p) => (p.NCasillas - 1) * MapaDeMazmorra.AnchoDeBaldosa - 130.0;

    /// <summary>[H4c] Los heroes del grupo de rango 1 a 4: el ultimo bloque `[CB] RERANK-POS` del registro desde la ultima
    /// carga (lo escriben cada combate, la sorpresa y el levantarse de la acampada) o, si no hay, el orden de la partida.</summary>
    private IReadOnlyList<int> OrdenDelGrupo(MapaDeMazmorra? mapa)
    {
        Situacion();
        lock (_cerrojo)
        {
            _combate.Asentar();
            var vistos = _combate.Heroes.Where(a => !a.Cadaver && a.Rango > 0).OrderBy(a => a.Rango).Select(a => a.Guid).ToArray();
            if (vistos.Length > 0) return vistos;
        }

        return mapa?.Incursion.Grupo ?? [];
    }

    /// <summary>[H4c] Las habilidades de acampada de los datos del juego (de la raiz espejo; una vez por proceso).</summary>
    private IReadOnlyDictionary<string, HabilidadDeAcampada> HabilidadesDeAcampada()
    {
        if (_habilidadesDeAcampada is { } ya) return ya;
        string ruta = Path.Combine(Opciones.Raiz, "raid", "camping", "default.camping_skills.json");
        _habilidadesDeAcampada = File.Exists(ruta) ? HabilidadDeAcampada.Leer(File.ReadAllText(ruta)) : new Dictionary<string, HabilidadDeAcampada>();
        return _habilidadesDeAcampada;
    }

    /// <summary>[H4c] Tras CARGAR una partida que estaba en la tregua de una acampada (`raid/camp/phase` 6): la acampada se
    /// retoma desde el primer heroe con los puntos de la partida (las habilidades no se guardan hasta el descanso
    /// [MEDIDO]: todos los juegos que cargan lo mismo retoman lo mismo). Una vez por carga.</summary>
    private void RevisarAcampadaTrasCargar(SituacionDelJuego s, MapaDeMazmorra? mapa)
    {
        if (s.Cargas == _cargasRevisadas || mapa is null) return;
        _cargasRevisadas = s.Cargas;
        if (_acampada is null && mapa.Incursion.FaseDeAcampada == 6)
            _acampada = new TurnosDeAcampada(OrdenDelGrupo(mapa), mapa.Incursion.PuntosDeAcampada);
    }

    // ---- paradas (las usa DondeEsta) --------------------------------------------------------------------------

    /// <summary>¿Donde esta parado el grupo FUERA de combate? Null = en transito (o aplicando una orden). Con el
    /// cerrojo SIN coger (lee pantalla y memoria). <c>Heroe</c> = el del sub-turno de acampada (0 en los demas).</summary>
    internal (ClaseDeParada Clase, int Heroe, string Clave, string Descripcion)? ParadaDeMazmorra(SituacionDelJuego s, LecturaDeCombate m)
    {
        if (_aplicandoMazmorra) return null;
        string baseDeClave = $"m:{s.Cargas}:{_combate.Zonas}:{_combate.Finales}:{_ordenesDeMazmorra}";
        if (s.Pantalla == PantallaDelJuego.Pueblo && !m.EnIncursion)
            return (ClaseDeParada.Pueblo, 0, baseDeClave + ":pueblo", "pueblo (mision terminada)");
        if (!m.EnIncursion || m.EnCombate || _combate.Estado.Length > 0 || s.Pantalla != PantallaDelJuego.Mazmorra) return null;
        if (m.App >= 0 && m.App != 8) return null;                                // fin de incursion, resultados

        var mapa = Mapa();
        string zona = ZonaActual(mapa);
        string donde = zona.Length > 0 ? zona : "mazmorra";

        // [H4c] ACAMPADA: un sub-turno por heroe vivo (por rango), que decide SU dueno; agotados, el DESCANSO del lider.
        RevisarAcampadaTrasCargar(s, mapa);
        if (_acampada is { } a)
            return a.DeTurno is { } heroe
                ? (ClaseDeParada.TurnoDeCampamento, heroe, $"{baseDeClave}:acampada:{a.Indice}",
                    $"acampada en {donde}: habilidad de H{heroe} ({a.Indice + 1} de {a.Orden.Length}; quedan {a.Puntos} puntos)")
                : (ClaseDeParada.DescansoDeCampamento, 0, baseDeClave + ":acampada:descanso", $"acampada en {donde}: falta el DESCANSO ({a.Puntos} puntos sin gastar)");

        var v = Ops.Ventana();
        // Tras un combate con botin, el pergamino del botin tarda en salir: no se da el punto hasta verlo (o 6 s). El
        // fin de combate lo marca DondeEsta sobre esta misma parada (misma clave).
        if (_combate.Finales != _finalesAlAnunciar && v != VentanaDeMazmorra.Botin && _botinEnElCombate
            && Environment.TickCount64 - _finDeCombateMs < 6000) return null;

        switch (v)
        {
            case VentanaDeMazmorra.Otro:
                return null;                                                       // entrando, o el robo de un cleptomano
            case VentanaDeMazmorra.Botin:
                return (ClaseDeParada.BotinPendiente, 0, baseDeClave + ":botin", "botin abierto en " + donde);
            case VentanaDeMazmorra.Curio:
                return EsObstaculoAqui(mapa, zona)
                    ? (ClaseDeParada.ObstaculoPendiente, 0, baseDeClave + ":obstaculo", "escombros en " + donde)
                    : (ClaseDeParada.CuriosidadPendiente, 0, baseDeClave + ":curio", "pergamino de curiosidad en " + donde);
            case VentanaDeMazmorra.Pergamino:
                return (ClaseDeParada.HambrePendiente, 0, baseDeClave + ":hambre", "hambre en " + donde);
            case VentanaDeMazmorra.Mision:
                return (ClaseDeParada.Reposo, 0, baseDeClave + ":mision", "mision completada en " + donde + " (FIN = volver al pueblo)");
        }

        if (!s.EntradaActiva) return null;
        if (zona.StartsWith("co", StringComparison.Ordinal) && mapa is not null && mapa.Pasillos.ContainsKey(zona))
        {
            double x = Ops.XDelGrupo() ?? 0;
            int baldosa = (int)((x + 360.0) / MapaDeMazmorra.AnchoDeBaldosa);
            if (ObstaculoDelante(mapa, zona, x) is { } o)
                return (ClaseDeParada.ObstaculoPendiente, 0, $"{baseDeClave}:obstaculo-delante:{zona}:{o.Marcha}", $"escombros delante en {zona} baldosa {o.Marcha} (sin pergamino)");
            if (TrampaDelante(mapa, zona, x) is { } t)
                return (ClaseDeParada.TrampaPendiente, 0, $"{baseDeClave}:trampa:{zona}:{t.Marcha}", $"trampa vista delante en {zona} baldosa {t.Marcha} (desarmar o pisar)");
            if (CurioCercana(mapa, zona, x) is { } c)
                return (ClaseDeParada.CuriosidadPendiente, 0, $"{baseDeClave}:curio-pasillo:{zona}:{c.Marcha}", $"curiosidad pendiente en {zona} baldosa {c.Marcha}");
            return (ClaseDeParada.Reposo, 0, $"{baseDeClave}:pasillo:{zona}:{baldosa}", $"pasillo {zona} baldosa {baldosa}" + (_destino.Length > 0 ? $" (hacia {_destino})" : ""));
        }

        return (ClaseDeParada.Reposo, 0, baseDeClave + ":sala:" + zona, zona.Length > 0 ? "sala " + zona : "mazmorra, donde quedo al cargar");
    }

    // ---- aplicar ----------------------------------------------------------------------------------------------

    public ResultadoDeAplicar AplicarOrdenDeMazmorra(OrdenDeMazmorra orden)
    {
        var reloj = Stopwatch.StartNew();
        var relato = new List<string>();
        ResultadoDeAplicar No(string porque) => new(false, false, porque, (int)reloj.ElapsedMilliseconds);
        ResultadoDeAplicar Si(string detalle, bool verificada = true) => new(true, verificada, detalle, (int)reloj.ElapsedMilliseconds);

        if (Compilacion.DesplazamientoDeMazmorra("x_grupo") < 0) return No("esta compilacion del juego no tiene las direcciones de la mazmorra");
        var s = Situacion();
        var m = LeerCombate();
        if (!s.Vivo) return No("el juego no esta vivo");
        if (orden.Tipo is not ("fin" or "retirar") && (!m.EnIncursion || s.Pantalla != PantallaDelJuego.Mazmorra))
            return No($"el grupo no esta en la mazmorra (pantalla {s.Pantalla})");
        if (m.EnCombate || _combate.Estado.Length > 0) return No("hay un combate en curso: las ordenes de mazmorra son fuera de combate");

        _aplicandoMazmorra = true;
        try
        {
            // [H4c] En la acampada solo valen sus ordenes (habilidad de su heroe, descanso): el resto dice que no.
            if (_acampada is not null && orden.Tipo is not ("campamento" or "descanso" or "retirar"))
                return No($"el grupo esta acampado: primero las habilidades de acampada y el DESCANSO (orden «{orden.Tipo}»)");
            var r = orden.Tipo switch
            {
                "ir" => IrASala(orden.Opcion, relato, No, Si),
                "andar" => AndarHasta(orden.Cantidad, relato, No, Si),
                "trampa" => Trampa(orden.Opcion, relato, No, Si),
                "puerta" => Puerta(relato, No, Si),
                "curio" => Curiosidad(orden.Contenido, orden.Opcion, relato, No, Si),
                "botin" => Botin(orden.Opcion, relato, No, Si),
                "obstaculo" => Obstaculo(orden.Opcion, relato, No, Si),
                "hambre" => Hambre(orden.Opcion, relato, No, Si),
                "antorcha" => Antorcha(No, Si),
                "fin" => Fin(relato, No, Si),
                "retirar" => _acampada is not null ? No("el grupo esta acampado: primero el DESCANSO") : Retirar(relato, No, Si),
                "acampar" => Acampar(orden.Cantidad, relato, No, Si),
                "campamento" => HabilidadDeCampamento(orden.Heroe, orden.Contenido, orden.Objetivo, relato, No, Si),
                "descanso" => Descansar(relato, No, Si),
                "objeto" => UsarObjeto(orden.Contenido, orden.Heroe, relato, No, Si),
                _ => No("orden de mazmorra desconocida: " + orden.Tipo),
            };
            if (r.Aplicada) Interlocked.Increment(ref _ordenesDeMazmorra);
            UltimoRelatoDeMazmorra = relato.ToArray();
            return r with { Detalle = r.Detalle + (relato.Count > 0 ? " [" + string.Join("; ", relato) + "]" : "") };
        }
        finally
        {
            _aplicandoMazmorra = false;
        }
    }

    private bool EnSala(MapaDeMazmorra mapa, out string sala)
    {
        sala = ZonaActual(mapa);
        return sala.StartsWith("roo", StringComparison.Ordinal) && mapa.Salas.ContainsKey(sala);
    }

    private ResultadoDeAplicar IrASala(string destino, List<string> relato, Func<string, ResultadoDeAplicar> no, Func<string, bool, ResultadoDeAplicar> si)
    {
        var mapa = Mapa();
        if (mapa is null) return no("no se pudo leer el mapa de la partida");
        if (!mapa.Salas.ContainsKey(destino)) return no($"la sala «{destino}» no esta en el mapa");
        if (Ops.Ventana() is not VentanaDeMazmorra.Ninguna and var v) return no($"hay un pergamino abierto ({v}): primero se resuelve");
        string zona = ZonaActual(mapa);
        if (zona.StartsWith("co", StringComparison.Ordinal) && mapa.Pasillos.ContainsKey(zona))
        {
            string origen = OrigenDelPasillo(mapa, zona);
            if (destino == origen) return VolverAtras(zona, origen, relato, no, si);       // [H4c]
            if (destino != mapa.OtroExtremo(zona, origen)) return no($"{destino} no es ninguno de los extremos del pasillo {zona}");
            _destino = destino;
            return Andar(relato, no, si, "sigue hacia " + destino);
        }

        if (!EnSala(mapa, out string sala)) return no($"el grupo no esta quieto en una sala (zona «{zona}»)");
        if (sala == destino) return no($"el grupo ya esta en {destino}");
        string? pasillo = mapa.PasilloEntre(sala, destino);
        if (pasillo is null) return no($"{destino} no es contigua a {sala} (vecinas: {string.Join(", ", mapa.Vecinas(sala))})");
        // [MEDIDO 2026-10-07 00:01, e2e_h4, los DOS juegos] justo tras cerrar un botin el clic en la pestana del mapa no
        // siempre entra y lo que se ve como «llama» no lo es (817,700 frente a la de verdad, 855,586): el primer intento
        // pulso 4 veces el MISMO punto equivocado. Como `mazmorra.elegir_sala`, en CADA intento se vuelve a mostrar el
        // mapa (pestana) y a leer la llama.
        // [28-nov-2026] El mismo camino que la orden «sala» (Operaciones.IrASala): InterfazDeMazmorra.PulsarSala.
        var (dx, dy) = mapa.DesdeLaLlama(sala, destino);
        double xSala = Ops.XDelGrupo() ?? 0;
        long marca = Marca();
        var pulsado = InterfazDeMazmorra.PulsarSala(() => Ops.MostrarMapa(), dx, dy, (x, y) => Ops.ClicYAparcar(x, y),
            () => Hasta(() => Desde(marca).Any(e => e.Tipo == TipoSuceso.InicioCombate || e.Tipo == TipoSuceso.Zona && e["zona"] == pasillo) ? "si" : null, 3000) is not null,
            destino);
        relato.AddRange(pulsado.Relato);
        if (!pulsado.Arranco && pulsado.Porque.Length > 0 && pulsado.Clics == 0) return no(pulsado.Porque);
        if (!pulsado.Arranco) return no($"el clic en {destino} no arranco el viaje por {pasillo}");
        _origen = sala;
        _destino = destino;
        // [H4c, MEDIDO 2026-10-16, e2e_h4b -Solo] recien dicho `move to area` la X del grupo aun es la de la SALA (600 en
        // rooK): con una curiosidad en la marcha 1 (parada en x=460) el andador la daba por alcanzada sin andar y el grupo
        // quedaba en la baldosa 0. Se espera a que la X sea ya la del pasillo (al entrar, ~102).
        // Se espera a que la X CAMBIE (la del pasillo al entrar es ~102; la de una sala, 600 o -152 segun por donde se entro).
        if (Hasta(() => Ops.XDelGrupo() is { } xp && Math.Abs(xp - xSala) > 1.0 ? "si" : null, 3000) is null)
            relato.Add($"la X del grupo no cambio de la de la sala ({xSala:0}) en 3 s");
        return Andar(relato, no, si, $"{sala} -> {destino} por {pasillo}");
    }

    /// <summary>[H4c] ANDAR_HASTA(baldosa): seguir por el pasillo hasta ENTRAR en la baldosa de marcha <paramref name="baldosa"/>
    /// (la ultima = junto a la puerta del final, SIN cruzarla) y pararse. Lo que salga por el camino lo para igual que al
    /// andar (combate, pergamino, trampa vista, escombros); las curiosidades de antes de la meta se dejan atras (el lider
    /// pidio andar). Vale desde cualquier punto de lider en un pasillo sin pergamino abierto.</summary>
    private ResultadoDeAplicar AndarHasta(int baldosa, List<string> relato, Func<string, ResultadoDeAplicar> no, Func<string, bool, ResultadoDeAplicar> si)
    {
        var mapa = Mapa();
        string zona = ZonaActual(mapa);
        if (mapa is null || !zona.StartsWith("co", StringComparison.Ordinal) || !mapa.Pasillos.TryGetValue(zona, out var p))
            return no($"«andar» es para un pasillo, y el grupo esta en «{zona}»");
        if (Ops.Ventana() is not VentanaDeMazmorra.Ninguna and var v) return no($"hay un pergamino abierto ({v}): primero se resuelve");
        double x = Ops.XDelGrupo() ?? 0;
        int aqui = (int)((x + 360.0) / MapaDeMazmorra.AnchoDeBaldosa);
        if (baldosa < 0 || baldosa > p.NCasillas - 1) return no($"el pasillo {zona} tiene las baldosas 0..{p.NCasillas - 1}");
        if (baldosa <= aqui) return no($"«andar {baldosa}» es hacia delante y el grupo ya esta en la baldosa {aqui}");
        double meta = baldosa >= p.NCasillas - 1 ? PuntoDePuerta(p) : baldosa * MapaDeMazmorra.AnchoDeBaldosa - 200.0;
        string origen = OrigenDelPasillo(mapa, zona);
        foreach (var c in mapa.CasillasEnMarcha(zona, origen).Where(c => c.Casilla.CurioPendiente && c.Centro + 180 >= x && c.Centro - 310 < meta))
            if (_curiosPasados.Add(zona + ":" + c.Marcha)) relato.Add($"curiosidad de {zona}:{c.Marcha} sin abrir (se anda)");
        if (_destino.Length == 0) _destino = mapa.OtroExtremo(zona, origen);
        string parada = Avanzar(relato, hastaX: meta);
        bool bien = !parada.StartsWith("parado", StringComparison.Ordinal) && !parada.StartsWith("sin ", StringComparison.Ordinal);
        return si($"andar hasta la baldosa {baldosa} de {zona}: {parada}", bien);
    }

    /// <summary>[H4c] VOLVER ATRAS por el pasillo hacia la sala por la que se entro: `left` hasta la primera baldosa y
    /// `up` en su puerta (porte de <c>mazmorra.volver_atras</c>, MEDIDO 2026-10-16 en coKP). Lo que salga (combate,
    /// pergamino) lo para; una trampa que salte se anota y se sigue.</summary>
    private ResultadoDeAplicar VolverAtras(string pasillo, string origen, List<string> relato, Func<string, ResultadoDeAplicar> no, Func<string, bool, ResultadoDeAplicar> si)
    {
        if (Ops.Ventana() is not VentanaDeMazmorra.Ninguna and var v) return no($"hay un pergamino abierto ({v}): primero se resuelve");
        _destino = origen;
        var reloj = Stopwatch.StartNew();
        int parones = 0;
        while (reloj.ElapsedMilliseconds < 120000)
        {
            var mapa = Mapa();
            string zona = ZonaActual(mapa);
            if (zona != pasillo)
            {
                string llegada = zona.StartsWith("roo", StringComparison.Ordinal) ? EsperarSalaAsentada(zona, relato) : "zona " + zona;
                _origen = "";
                _destino = "";
                return si($"vuelta atras por {pasillo}: {llegada}", zona == origen);
            }

            if (LeerCombate().EnCombate || _combate.Estado.Length > 0) return si($"vuelta atras por {pasillo}: combate", true);
            var w = Ops.Ventana();
            if (w != VentanaDeMazmorra.Ninguna)
            {
                w = Ops.VentanaFirme();
                if (w == VentanaDeMazmorra.Otro)
                {
                    Ops.EsperarQueSeVaya(VentanaDeMazmorra.Otro, 8000);
                    continue;
                }

                if (w != VentanaDeMazmorra.Ninguna) return si($"vuelta atras por {pasillo}: pergamino {w}", true);
                continue;
            }

            var (motivo, corte) = AndarCon("left", null, Marca());
            if (motivo == "suceso" && corte is { Tipo: TipoSuceso.Narracion } && corte["tipo"] == "trap")
            {
                relato.Add($"trampa pisada al volver por {pasillo}");
                Thread.Sleep(1500);
                continue;
            }

            if (motivo == "suceso")
            {
                Thread.Sleep(400);
                continue;
            }

            if (motivo == "parado")
            {
                double x = Ops.XDelGrupo() ?? 0;
                if (x <= 420.0)
                {
                    if (CruzarPuerta(relato, alFinal: false) is null) parones++;
                    continue;
                }

                parones++;
                relato.Add($"parado al volver en x={x:0}");
            }
            else if (motivo is "plazo" or "sin_incursion")
            {
                parones++;
            }

            if (parones >= 4) return si($"vuelta atras por {pasillo}: parado sin saber por que (x={Ops.XDelGrupo() ?? 0:0})", false);
        }

        return si($"vuelta atras por {pasillo}: plazo vencido", false);
    }

    /// <summary>Anda hasta la parada siguiente y lo cuenta como aplicado (el grupo ya se ha movido o lo va a hacer).</summary>
    private ResultadoDeAplicar Andar(List<string> relato, Func<string, ResultadoDeAplicar> no, Func<string, bool, ResultadoDeAplicar> si, string que)
    {
        string parada = Avanzar(relato);
        bool bien = !parada.StartsWith("parado", StringComparison.Ordinal) && !parada.StartsWith("sin ", StringComparison.Ordinal);
        return si($"{que}: {parada}", bien);
    }

    private ResultadoDeAplicar Puerta(List<string> relato, Func<string, ResultadoDeAplicar> no, Func<string, bool, ResultadoDeAplicar> si)
    {
        var mapa = Mapa();
        string zona = ZonaActual(mapa);
        if (mapa is null || !mapa.Pasillos.TryGetValue(zona, out var p)) return no("CRUZAR_PUERTA es desde un pasillo");
        double x = Ops.XDelGrupo() ?? 0;
        if (x < (p.NCasillas - 1) * MapaDeMazmorra.AnchoDeBaldosa - 420.0) return no($"el grupo no esta junto a la puerta del final (x={x:0})");
        string? nueva = CruzarPuerta(relato);
        if (nueva is null) return no("`up` junto a la puerta no cruzo");
        EsperarSalaAsentada(nueva, relato);
        return si("puerta -> " + nueva, true);
    }

    private ResultadoDeAplicar Curiosidad(string id, string eleccion, List<string> relato, Func<string, ResultadoDeAplicar> no, Func<string, bool, ResultadoDeAplicar> si)
    {
        if (eleccion is not ("mano" or "pasar" or "objeto")) return no($"eleccion de curiosidad desconocida «{eleccion}» (mano | pasar | objeto)");
        var mapa = Mapa();
        if (mapa is null) return no("no se pudo leer el mapa de la partida");
        string zona = ZonaActual(mapa);
        var v = Ops.Ventana();
        if (v == VentanaDeMazmorra.Curio)
        {
            if (EsObstaculoAqui(mapa, zona)) return no("el pergamino abierto es de ESCOMBROS: orden «obstaculo»");
            return ResolverCurio(eleccion, relato, no, si);
        }

        if (v != VentanaDeMazmorra.Ninguna) return no($"hay otro pergamino abierto ({v})");
        if (zona.StartsWith("roo", StringComparison.Ordinal) && mapa.Salas.TryGetValue(zona, out var sala))
        {
            if (!sala.CurioPendiente) return no($"en {zona} no hay ninguna curiosidad sin usar");
            if (!MapaDeMazmorra.EsLaCuriosidad(id, sala.Casilla.Curio)) return no($"la curiosidad de {zona} no es «{id}»");
            if (eleccion == "pasar")
            {
                _curiosPasados.Add(zona);
                return si($"curiosidad de {zona}: se deja sin abrir", true);
            }

            return AbrirYResolver(eleccion, relato, no, si, null);
        }

        if (zona.StartsWith("co", StringComparison.Ordinal) && mapa.Pasillos.ContainsKey(zona))
        {
            double x = Ops.XDelGrupo() ?? 0;
            if (CurioCercana(mapa, zona, x) is not { } c) return no($"el grupo no esta parado junto a una curiosidad de {zona} (x={x:0})");
            if (!MapaDeMazmorra.EsLaCuriosidad(id, c.Casilla.Curio)) return no($"la curiosidad de {zona}:{c.Marcha} no es «{id}»");
            if (eleccion == "pasar")
            {
                _curiosPasados.Add(zona + ":" + c.Marcha);
                relato.Add($"curiosidad de {zona}:{c.Marcha} sin abrir");
                return Andar(relato, no, si, "se pasa de largo");
            }

            return AbrirYResolver(eleccion, relato, no, si, (zona, c));
        }

        return no($"el grupo no esta en una sala ni en un pasillo conocido («{zona}»)");
    }

    /// <summary>`up` junto a la curiosidad (en un pasillo, probando desde la X donde esta y, si no abre, en las
    /// siguientes de <see cref="PasosDeCurio"/>) y se resuelve lo que salga.</summary>
    private ResultadoDeAplicar AbrirYResolver(string eleccion, List<string> relato, Func<string, ResultadoDeAplicar> no,
        Func<string, bool, ResultadoDeAplicar> si, (string Pasillo, BaldosaEnMarcha Baldosa)? enPasillo)
    {
        if (eleccion == "objeto") return no("usar un objeto sobre una curiosidad: no portado (salvo la pala en los escombros: orden «obstaculo pala»)");
        var pasos = enPasillo is null ? new double?[] { null } : PasosDeCurio.Select(p => (double?)(enPasillo.Value.Baldosa.Centro + p)).ToArray();
        foreach (var hasta in pasos)
        {
            double x = Ops.XDelGrupo() ?? 0;
            if (hasta is { } h)
            {
                if (h < x - 60) continue;                                           // ya pasado este punto
                if (h > x + 5) AndarHastaX(h, relato);
            }

            long marca = Marca();
            Ops.Tecla("up");
            relato.Add($"up en x={Ops.XDelGrupo() ?? 0:0}");
            var visto = Hasta(() => Ops.Ventana() is not VentanaDeMazmorra.Ninguna and var w ? w.ToString()
                : Desde(marca).Any(e => e.Tipo == TipoSuceso.Botin) ? "viene" : null, 1800);
            if (visto is null) continue;
            var v = Ops.VentanaFirme(6000);
            if (enPasillo is { } ep) _curiosPasados.Add(ep.Pasillo + ":" + ep.Baldosa.Marcha);
            else _curiosPasados.Add(ZonaActual(Mapa()));
            if (v == VentanaDeMazmorra.Curio) return ResolverCurio(eleccion, relato, no, si);
            if (v == VentanaDeMazmorra.Botin) return si("curiosidad abierta: botin directo (pergamino de botin abierto)", true);
            if (v == VentanaDeMazmorra.Otro) Ops.EsperarQueSeVaya(VentanaDeMazmorra.Otro, 8000);
            return Despues(relato, no, si, $"curiosidad abierta ({v})");
        }

        return no("`up` no abrio la curiosidad");
    }

    private ResultadoDeAplicar ResolverCurio(string eleccion, List<string> relato, Func<string, ResultadoDeAplicar> no, Func<string, bool, ResultadoDeAplicar> si)
    {
        Ops.Quieta(InterfazDeMazmorra.RectCurioInvestigar);
        long marca = Marca();
        var (x, y) = eleccion == "pasar" ? InterfazDeMazmorra.CurioPasar : InterfazDeMazmorra.CurioInvestigar;
        if (eleccion == "objeto") return no("usar un objeto sobre una curiosidad: no portado");
        Ops.ClicYAparcar(x, y);
        relato.Add(eleccion == "pasar" ? "curiosidad: X (pasar)" : "curiosidad: a mano");
        bool ido = Ops.EsperarQueSeVaya(VentanaDeMazmorra.Curio, 6000);
        // Entre el pergamino de la curiosidad y el del botin hay un hueco sin ventana: si viene botin lo dice ANTES el registro.
        Hasta(() => Desde(marca).Any(e => e.Tipo == TipoSuceso.Botin) ? "si" : null, 1500);
        bool viene = Desde(marca).Any(e => e.Tipo == TipoSuceso.Botin);
        var v = viene ? Ops.EsperarVentana(6000, VentanaDeMazmorra.Botin) : Ops.VentanaFirme(2000);
        if (v == VentanaDeMazmorra.Botin) v = Ops.VentanaFirme(3000);
        if (!ido && v == VentanaDeMazmorra.Curio) return no("el pergamino de la curiosidad no se cerro");
        if (v == VentanaDeMazmorra.Botin) return si("curiosidad resuelta: pergamino de botin abierto", true);
        return Despues(relato, no, si, "curiosidad resuelta" + (viene ? " (con botin)" : ""));
    }

    /// <summary>Tras resolver un pergamino: si el grupo esta en un pasillo camino de una sala, SIGUE andando hasta la
    /// parada siguiente (como el doble); si esta en una sala, se queda.</summary>
    private ResultadoDeAplicar Despues(List<string> relato, Func<string, ResultadoDeAplicar> no, Func<string, bool, ResultadoDeAplicar> si, string hecho)
    {
        Thread.Sleep(400);
        var mapa = Mapa();
        string zona = ZonaActual(mapa);
        if (Ops.Ventana() is not VentanaDeMazmorra.Ninguna and var v) return si($"{hecho}; queda abierto {v}", true);
        if (LeerCombate().EnCombate) return si($"{hecho}; empieza un combate", true);
        if (mapa is not null && zona.StartsWith("co", StringComparison.Ordinal) && mapa.Pasillos.ContainsKey(zona))
        {
            if (_destino.Length == 0 || !(mapa.Pasillos[zona].De == _destino || mapa.Pasillos[zona].A == _destino))
                _destino = mapa.OtroExtremo(zona, OrigenDelPasillo(mapa, zona));
            return Andar(relato, no, si, hecho + "; sigue hacia " + _destino);
        }

        return si(hecho, true);
    }

    private ResultadoDeAplicar Botin(string eleccion, List<string> relato, Func<string, ResultadoDeAplicar> no, Func<string, bool, ResultadoDeAplicar> si)
    {
        if (eleccion is not ("coger" or "dejar")) return no($"eleccion de botin desconocida «{eleccion}» (coger | dejar)");
        if (Ops.Ventana() != VentanaDeMazmorra.Botin) return no("no hay ningun pergamino de botin abierto");
        Ops.Quieta(InterfazDeMazmorra.RectBotinTomarTodo);
        bool cerrado = false;
        for (int k = 0; k < 4 && !cerrado; k++)
        {
            if (eleccion == "coger") Ops.Tecla("space");
            else Ops.ClicYAparcar(InterfazDeMazmorra.BotinCerrar.X, InterfazDeMazmorra.BotinCerrar.Y);
            cerrado = Ops.EsperarQueSeVaya(VentanaDeMazmorra.Botin, 1800);
        }

        if (!cerrado && eleccion == "coger")
        {
            relato.Add("lo que no cabia se queda (inventario lleno): se cierra con la X");    // rama SIN MEDIR en el laboratorio
            for (int k = 0; k < 3 && !cerrado; k++)
            {
                Ops.ClicYAparcar(InterfazDeMazmorra.BotinCerrar.X, InterfazDeMazmorra.BotinCerrar.Y);
                cerrado = Ops.EsperarQueSeVaya(VentanaDeMazmorra.Botin, 1800);
            }
        }

        if (!cerrado) return no("el pergamino de botin no se cerro");
        relato.Add(eleccion == "coger" ? "botin cogido (espacio)" : "botin dejado (X)");
        return Despues(relato, no, si, "botin " + eleccion);
    }

    private ResultadoDeAplicar Obstaculo(string eleccion, List<string> relato, Func<string, ResultadoDeAplicar> no, Func<string, bool, ResultadoDeAplicar> si)
    {
        if (eleccion is not ("pala" or "mano")) return no($"eleccion de obstaculo desconocida «{eleccion}» (pala | mano)");
        var mapa = Mapa();
        string zonaO = ZonaActual(mapa);
        if (Ops.Ventana() == VentanaDeMazmorra.Ninguna && mapa is not null && mapa.Pasillos.ContainsKey(zonaO)
            && ObstaculoDelante(mapa, zonaO, Ops.XDelGrupo() ?? 0) is not null)
            AbrirObstaculo(relato);
        if (Ops.Ventana() != VentanaDeMazmorra.Curio || !EsObstaculoAqui(mapa, zonaO)) return no("no hay ningun pergamino de escombros abierto (ni escombros pendientes delante)");
        Ops.Quieta(InterfazDeMazmorra.RectCurioInvestigar);
        var (x, y) = eleccion == "pala" ? InterfazDeMazmorra.CurioObjeto : InterfazDeMazmorra.CurioInvestigar;
        Ops.ClicYAparcar(x, y);
        if (!Ops.EsperarQueSeVaya(VentanaDeMazmorra.Curio, 6000))
            return no(eleccion == "pala" ? "los escombros no se quitaron con la pala (¿no queda ninguna?)" : "los escombros no se quitaron a mano");
        relato.Add("escombros quitados " + (eleccion == "pala" ? "con la pala" : "a mano"));
        return Despues(relato, no, si, "obstaculo " + eleccion);
    }

    private ResultadoDeAplicar Hambre(string eleccion, List<string> relato, Func<string, ResultadoDeAplicar> no, Func<string, bool, ResultadoDeAplicar> si)
    {
        if (eleccion is not ("comer" or "ayunar")) return no($"eleccion de hambre desconocida «{eleccion}» (comer | ayunar)");
        if (Ops.Ventana() != VentanaDeMazmorra.Pergamino) return no("no hay ningun pergamino de hambre abierto");
        Ops.Quieta(InterfazDeMazmorra.RectPergaminoAceptar);
        var (x, y) = eleccion == "comer" ? InterfazDeMazmorra.PergaminoAceptar : InterfazDeMazmorra.PergaminoCancelar;
        bool cerrado = false;
        for (int k = 0; k < 3 && !cerrado; k++)
        {
            Ops.ClicYAparcar(x, y);
            cerrado = Ops.EsperarQueSeVaya(VentanaDeMazmorra.Pergamino, 2500);
        }

        if (!cerrado) return no("el pergamino de hambre no se cerro");
        relato.Add("hambre: " + eleccion);
        return Despues(relato, no, si, "hambre " + eleccion);
    }

    private ResultadoDeAplicar Antorcha(Func<string, ResultadoDeAplicar> no, Func<string, bool, ResultadoDeAplicar> si)
    {
        float antes = Ops.Luz() ?? -1;
        if (antes < 0) return no("no se lee la luz");
        if (antes >= 100) return no("la luz ya esta al maximo");
        // [MEDIDO, laboratorio seccion 13] una pulsacion de `t` en un fundido no entra: se reintenta hasta 3 veces y
        // solo cuenta la que SUBE la luz (en un cooperativo la antorcha viaja como orden confirmada, no como tecla).
        for (int k = 0; k < 3; k++)
        {
            Ops.Tecla("t");
            if (Hasta(() => (Ops.Luz() ?? antes) > antes + 0.5f ? "si" : null, 1500) is not null)
                return si($"antorcha: luz {antes:0} -> {Ops.Luz() ?? 0:0}", true);
        }

        return no("la tecla de la antorcha no subio la luz (¿no quedan antorchas?)");
    }

    private ResultadoDeAplicar Fin(List<string> relato, Func<string, ResultadoDeAplicar> no, Func<string, bool, ResultadoDeAplicar> si)
    {
        if (Ops.Ventana() != VentanaDeMazmorra.Mision) return no("no hay ventana de mision completada (FIN solo cuando la mision esta cumplida)");
        Ops.Quieta(InterfazDeMazmorra.RectMisionSeguir);
        long marca = Marca();
        Ops.ClicYAparcar(InterfazDeMazmorra.MisionVolver.X, InterfazDeMazmorra.MisionVolver.Y);
        if (!Ops.EsperarQueSeVaya(VentanaDeMazmorra.Mision, 4000)) return no("«volver al pueblo» no cerro la ventana de mision completada");
        relato.Add("mision completada: volver al pueblo");
        return ResultadosHastaPueblo(marca, relato, no, si, "fin de mision");
    }

    private ResultadoDeAplicar Retirar(List<string> relato, Func<string, ResultadoDeAplicar> no, Func<string, bool, ResultadoDeAplicar> si)
    {
        var s = Situacion();
        if (s.Pantalla != PantallaDelJuego.Mazmorra || !LeerCombate().EnIncursion) return no("RETIRARSE es desde la mazmorra");
        if (Ops.Ventana() is not VentanaDeMazmorra.Ninguna and var v) return no($"hay un pergamino abierto ({v}): primero se resuelve");
        long marca = Marca();
        bool dialogo = false;
        for (int k = 0; k < 3 && !dialogo; k++)
        {
            Ops.ClicYAparcar(InterfazDeMazmorra.Retirada.X, InterfazDeMazmorra.Retirada.Y);
            dialogo = Hasta(() => Desde(marca).Any(e => e.Tipo == TipoSuceso.EntradaActiva && e["activa"] == "no") ? "si" : null, 2500) is not null;
        }

        if (!dialogo) return no("el pergamino de la retirada no abrio la confirmacion");
        Thread.Sleep(500);
        long m2 = Marca();
        Ops.ClicYAparcar(InterfazDeMazmorra.ConfirmarSi.X, InterfazDeMazmorra.ConfirmarSi.Y);
        relato.Add("retirada confirmada (Si)");
        if (Hasta(() => LeerCombate() is { } l && (!l.EnIncursion || l.App != 8) ? "si" : null, 10000) is null)
            return si("retirada pulsada, pero la incursion no termino en 10 s", false);
        return ResultadosHastaPueblo(m2, relato, no, si, "retirada de la mision");
    }

    /// <summary>Pasa las pantallas de resultados (boton rojo de abajo) hasta que el PUEBLO acepta entrada (estado de
    /// aplicacion 19 y `TownController: m_IsInputActive=1`). Los avisos del pueblo (evento de la semana, registro de
    /// actividad) se dejan: son iguales en todos los juegos.</summary>
    private ResultadoDeAplicar ResultadosHastaPueblo(long marca, List<string> relato, Func<string, ResultadoDeAplicar> no,
        Func<string, bool, ResultadoDeAplicar> si, string que)
    {
        var reloj = Stopwatch.StartNew();
        long ultima = -2000;
        int pulsaciones = 0;
        while (reloj.ElapsedMilliseconds < 120000)
        {
            var l = LeerCombate();
            var s = Situacion();
            if (s.Pantalla == PantallaDelJuego.Pueblo && s.EntradaActiva && !l.EnIncursion)
            {
                relato.Add($"{pulsaciones} pulsaciones en los resultados; en el pueblo a los {reloj.ElapsedMilliseconds / 1000.0:0.0} s");
                return si(que + ": en el pueblo", true);
            }

            if (l.App == 11 && reloj.ElapsedMilliseconds - ultima > 1500)
            {
                Ops.ClicYAparcar(InterfazDeMazmorra.ResultadosAvanzar.X, InterfazDeMazmorra.ResultadosAvanzar.Y);
                pulsaciones++;
                ultima = reloj.ElapsedMilliseconds;
            }

            Thread.Sleep(150);
        }

        return si(que + ": no se llego al pueblo en 120 s", false);
    }

    // ---- andar por un pasillo (porte de `recorrer`) -----------------------------------------------------------

    /// <summary>Anda hacia delante hasta la PARADA siguiente: combate, pergamino, curiosidad pendiente, [H4c] trampa
    /// VISTA delante, sala, la meta <paramref name="hastaX"/> (orden ANDAR_HASTA) o el grupo parado sin saber por que.
    /// Devuelve que paso (para el detalle).</summary>
    private string Avanzar(List<string> relato, int plazoMs = 180000, double? hastaX = null)
    {
        var reloj = Stopwatch.StartNew();
        int parones = 0, arranques = 0;
        long marcaRobo = Marca();
        var alEmpezar = Mapa();                                          // [28-nov] lo que se sabia al echar a andar
        bool HayBotinNuevo() => Desde(marcaRobo).Any(e => e.Tipo == TipoSuceso.Botin);
        // [28-nov-2026] Lo que el andador mira para decidir sobre un robo: el registro y la partida de al empezar (la X y la
        // partida de ahora solo van para las trazas). La zona de la carga sale de esa misma partida (A-1).
        LoQueVeElAndador LoQueVe(MapaDeMazmorra ahora, string zona, (List<Suceso> Rastro, int Primero, long Hasta) r) =>
            new(r.Rastro, r.Primero, zona,
                alEmpezar is not null && alEmpezar.Pasillos.ContainsKey(zona) ? alEmpezar.CasillasEnMarcha(zona, OrigenDelPasillo(alEmpezar, zona)) : [],
                ahora.CasillasEnMarcha(zona, OrigenDelPasillo(ahora, zona)), Ops.XDelGrupo() ?? 0, _curiosPasados)
            { ZonaDeLaCarga = alEmpezar?.Zona ?? "" };
        while (reloj.ElapsedMilliseconds < plazoMs)
        {
            var s = Situacion();
            if (!s.Vivo) return "sin juego: el juego ya no vive";
            var m = LeerCombate();
            if (m.EnIncursion && m.App >= 0 && m.App != 8) return "la incursion ha terminado";
            if (m.EnCombate || _combate.Estado.Length > 0) return "combate";
            var mapa = Mapa();
            if (mapa is null) return "sin mapa: no se pudo leer la partida";
            string zona = ZonaActual(mapa);
            if (zona.StartsWith("roo", StringComparison.Ordinal)) return EsperarSalaAsentada(zona, relato);
            if (!mapa.Pasillos.TryGetValue(zona, out var pasillo)) return $"sin pasillo: zona «{zona}» desconocida";

            // ROBO DE UN CLEPTOMANO [MEDIDO 27-nov-2026, e2e_h4b, seq 32, juegos P y Q]: al pasar junto a una curiosidad sin
            // abrir, un heroe cleptomano la saquea solo (el registro dice `Loot: ...` sin que nadie la abra; sale un rotulo
            // sin botones) y la partida pasa su `content` de 7 a 0, pero lo ESCRIBE tarde. Decidido por la partida, el juego
            // de Ana la leyo aun pendiente y se paro en ella («curiosidad pendiente en coPQ baldosa 4») mientras el de Beto
            // siguio hasta rooP: desincronizacion. Andando no se abre nada, asi que un botin en el registro (que llega igual a
            // los dos juegos) justo tras pisar una baldosa es ese robo. [28-nov-2026] Cual se gasta sale SOLO del registro (la
            // baldosa pisada) y de la partida de al echar a andar (`alEmpezar`, igualada por la barrera): con la partida y la X
            // del momento, con dos curiosidades contiguas cada juego podia gastar una (MapaDeMazmorra.CurioRobada). Lo demas
            // (esperar el rotulo) sigue igual. [28-nov-2026, A-1] Nada mas cargar la partida en un pasillo (tras relanzar el juego)
            // el registro no dice `move to area`: la zona de la pisada es la de la carga (LoQueVeElAndador.ZonaDeLaCarga).
            if (HayBotinNuevo())
            {
                var mirado = RastroDesde(marcaRobo);
                marcaRobo = mirado.Hasta;
                if (MapaDeMazmorra.CurioRobada(LoQueVe(mapa, zona, mirado)) is { } robada)
                {
                    _curiosPasados.Add(zona + ":" + robada.Marcha);
                    relato.Add($"robo de un cleptomano en {zona} baldosa {robada.Marcha} (botin en el registro sin abrirla): curiosidad gastada");
                }
            }

            var v = Ops.Ventana();
            if (v != VentanaDeMazmorra.Ninguna)
            {
                v = Ops.VentanaFirme();
                if (v == VentanaDeMazmorra.Otro)
                {
                    relato.Add("pergamino sin botones (robo de un cleptomano): se espera a que se cierre");
                    Ops.EsperarQueSeVaya(VentanaDeMazmorra.Otro, 8000);
                    continue;
                }

                if (v != VentanaDeMazmorra.Ninguna) return "pergamino " + v;
                continue;
            }

            string origen = OrigenDelPasillo(mapa, zona);
            var casillas = mapa.CasillasEnMarcha(zona, origen);
            int n = casillas.Count;
            double x = Ops.XDelGrupo() ?? 0;
            if (hastaX is { } meta0 && x >= meta0 - 5) return $"baldosa {(int)((x + 360.0) / MapaDeMazmorra.AnchoDeBaldosa)} de {zona} (meta de andar)";
            if (TrampaDelante(mapa, zona, x) is { } trampaAqui && trampaAqui.Centro - 360.0 - x <= 300.0)
                return $"trampa vista delante en {zona} baldosa {trampaAqui.Marcha}";
            if (CurioCercana(mapa, zona, x) is { } yaAqui && x >= yaAqui.Centro - 270)
                return $"curiosidad pendiente en {zona} baldosa {yaAqui.Marcha}";
            var parada = casillas.FirstOrDefault(c => c.Casilla.CurioPendiente && !_curiosPasados.Contains(zona + ":" + c.Marcha) && c.Centro + 180 >= x);
            double? hastaCurio = parada is null ? null : parada.Centro + PasosDeCurio[0] > x + 5 ? parada.Centro + PasosDeCurio[0] : null;
            // [H4c] Una trampa VISTA no para al grupo: si se anda sobre ella SALTA [MEDIDO]. Se para a 150 de su borde (con
            // la inercia queda a 90..130: ahi `up` la desarma) y la decide el lider (desarmar o pisar).
            var trampa = casillas.FirstOrDefault(c => c.Casilla.TrampaVista && !_trampasDecididas.Contains(zona + ":" + c.Marcha) && c.Centro - 360.0 > x + 20.0);
            double? hastaTrampa = trampa is null ? null : trampa.Centro - 360.0 - 150.0;
            var metas = new[] { (hastaCurio, "curio"), (hastaTrampa, "trampa"), (hastaX, "andar") }.Where(t => t.Item1 is not null).OrderBy(t => t.Item1!.Value).ToArray();
            double? hasta = metas.Length > 0 ? metas[0].Item1 : null;
            string que = metas.Length > 0 ? metas[0].Item2 : "";

            long marca = Marca();
            var (motivo, corte) = AndarCon("right", hasta, marca);
            if (motivo == "x" && que == "curio" && parada is not null)
            {
                if (HayBotinNuevo()) continue;                                  // robada por el camino: se apunta arriba y se sigue
                return $"curiosidad pendiente en {zona} baldosa {parada.Marcha}";
            }
            if (motivo == "x" && que == "trampa" && trampa is not null) return $"trampa vista delante en {zona} baldosa {trampa.Marcha}";
            if (motivo == "x" && que == "andar") return $"baldosa {(int)(((Ops.XDelGrupo() ?? 0) + 360.0) / MapaDeMazmorra.AnchoDeBaldosa)} de {zona} (meta de andar)";
            if (motivo == "suceso" && corte is not null)
            {
                if (corte.Tipo == TipoSuceso.Narracion && corte["tipo"] == "trap")
                {
                    int t = MapaDeMazmorra.BaldosaDeLaTrampa(casillas, Ops.XDelGrupo() ?? 0);
                    _trampasDecididas.Add(zona + ":" + t);
                    _trampasSaltadas.Add(zona + ":" + t);
                    relato.Add($"trampa pisada en {zona} baldosa {t}");
                    Thread.Sleep(1500);
                }
                else if (corte.Tipo == TipoSuceso.Narracion && corte["tipo"] != "obstacle")
                {
                    Thread.Sleep(600);
                }

                continue;
            }

            if (motivo == "parado")
            {
                Thread.Sleep(250);
                if (Ops.Ventana() != VentanaDeMazmorra.Ninguna || LeerCombate().EnCombate || ZonaActual(mapa) != zona) continue;
                double xa = Ops.XDelGrupo() ?? 0;
                // [H4c, MEDIDO 2026-10-16, e2e_h4b -Solo] una trampa OCULTA puede saltar SIN `Narration: entry type: trap`
                // (el narrador estaba ocupado): el grupo se queda parado ~9 s a 50 del borde de su baldosa y la partida
                // pasa su `content` de 3 a 0. Se reconoce por eso: parado sobre una baldosa con trampa pendiente.
                int bajo = Math.Clamp((int)((xa + 360.0) / MapaDeMazmorra.AnchoDeBaldosa), 0, n - 1);
                if (casillas[bajo].Casilla.TrampaPendiente && _trampasSaltadas.Add(zona + ":" + bajo))
                {
                    _trampasDecididas.Add(zona + ":" + bajo);
                    relato.Add($"trampa pisada en {zona} baldosa {bajo} (paron sobre ella; sin narracion)");
                    Thread.Sleep(1200);
                    continue;
                }

                if (xa >= (n - 1) * MapaDeMazmorra.AnchoDeBaldosa - 420.0)
                {
                    if (hastaX is not null) return $"baldosa {n - 1} de {zona} (junto a la puerta; meta de andar)";
                    if (CruzarPuerta(relato) is null) parones++;
                    continue;
                }

                if (ObstaculoDelante(mapa, zona, xa) is not null)
                {
                    if (Ops.VentanaFirme(2500) == VentanaDeMazmorra.Curio) return "pergamino Curio";   // el pergamino entra con animacion
                    if (AbrirObstaculo(relato) == VentanaDeMazmorra.Curio) return "pergamino Curio";
                    parones++;
                    continue;
                }

                if (xa < 300.0 && arranques < 4)
                {
                    arranques++;                                                  // recien elegido el pasillo: aun no atiende la tecla
                    Thread.Sleep(300);
                    continue;
                }

                long m0 = marca;
                // [28-nov-2026, A-2 de la revision en limpio] Parado nada mas pisar la baldosa de una curiosidad pendiente al empezar,
                // aun sin botin: es el robo de un cleptomano, que para al grupo ahi; su botin llega 3-6 s despues de la pisada [MEDIDO]
                // y la espera de siempre (6 s desde ~1 s despues de pisar) dejaba de 0 a 2 s de margen: sin el botin, el andador seguia
                // hasta pararse ante la curiosidad ya robada (y si un juego lo veia a tiempo y el otro no, desincronizacion). Se espera
                // al botin hasta 15 s, sin cortar por una narracion. Lo decide el registro con la partida de al empezar.
                bool robo = MapaDeMazmorra.RoboPorLlegar(LoQueVe(mapa, zona, RastroDesde(marcaRobo))) is not null;
                var visto = Hasta(() => Ops.Ventana() != VentanaDeMazmorra.Ninguna || LeerCombate().EnCombate
                    || Desde(m0).Any(e => e.Tipo is TipoSuceso.Botin or TipoSuceso.Zona || !robo && e.Tipo == TipoSuceso.Narracion) ? "si" : null,
                    robo ? 15000 : 6000);
                if (robo) relato.Add($"parado al pisar una curiosidad pendiente en x={xa:0}: se espera el botin del robo ({(visto is null ? "no llego en 15 s" : "llego")})");
                if (Desde(m0).Any(e => e.Tipo == TipoSuceso.Narracion && e["tipo"] == "trap"))
                {
                    int tp = MapaDeMazmorra.BaldosaDeLaTrampa(casillas, Ops.XDelGrupo() ?? 0);
                    _trampasDecididas.Add(zona + ":" + tp);
                    _trampasSaltadas.Add(zona + ":" + tp);
                    relato.Add($"trampa pisada en {zona} baldosa {tp} (paron)");
                    Thread.Sleep(1200);
                }
                else if (visto is null)
                {
                    parones++;
                    relato.Add($"parado sin motivo en x={xa:0}");
                }
            }
            else if (motivo == "plazo")
            {
                parones++;
            }

            if (parones >= 4) return $"parado sin saber por que en {zona} (x={Ops.XDelGrupo() ?? 0:0})";
        }

        return "parado: plazo del pasillo vencido";
    }

    /// <summary>Mantiene la tecla de andar hasta llegar a <paramref name="hastaX"/>, hasta que el registro diga algo
    /// que corta (combate, zona, narracion, puerta, `m_IsInputActive=0`), o hasta que el grupo lleve 700 ms quieto.</summary>
    private (string Motivo, Suceso? Corte) AndarCon(string tecla, double? hastaX, long marca, int plazoMs = 40000)
    {
        var reloj = Stopwatch.StartNew();
        double ultimo = Ops.XDelGrupo() ?? 0;
        if (hastaX is { } h0 && (tecla == "left" ? ultimo <= h0 : ultimo >= h0)) return ("x", null);
        long movido = 0;
        Ops.TeclaMantenida(tecla, true);
        try
        {
            while (reloj.ElapsedMilliseconds < plazoMs)
            {
                if (Desde(marca).FirstOrDefault(EsCorte) is { } corte) return ("suceso", corte);
                if (Ops.XDelGrupo() is not { } x) return ("sin_incursion", null);
                if (hastaX is { } h && (tecla == "left" ? x <= h : x >= h)) return ("x", null);
                if (Math.Abs(x - ultimo) > 1.0) (ultimo, movido) = (x, reloj.ElapsedMilliseconds);
                else if (reloj.ElapsedMilliseconds - movido > 700) return ("parado", null);
                Thread.Sleep(10);
            }

            return ("plazo", null);
        }
        finally
        {
            Ops.TeclaMantenida(tecla, false);
            Thread.Sleep(50);
        }
    }

    private void AndarHastaX(double x, List<string> relato)
    {
        var (motivo, _) = AndarCon("right", x, Marca(), 8000);
        relato.Add($"andar hasta x={x:0}: {motivo} (x={Ops.XDelGrupo() ?? 0:0})");
    }

    /// <summary>Junto a una puerta: `up` hasta que el registro diga la zona nueva. Devuelve la zona o null.
    /// [H4c, MEDIDO 2026-10-16] Si el grupo se ha pasado del marco de la puerta del FINAL (x=3830 en un pasillo de 6
    /// baldosas) `up` no cruza: se retrocede a <see cref="PuntoDePuerta"/> (3470, sin cambiar de baldosa) y se repite.</summary>
    private string? CruzarPuerta(List<string> relato, bool alFinal = true)
    {
        long marca = Marca();
        var reloj = Stopwatch.StartNew();
        bool reculado = false;
        while (reloj.ElapsedMilliseconds < 8000)
        {
            Ops.Tecla("up");
            var z = Hasta(() => Desde(marca).FirstOrDefault(e => e.Tipo == TipoSuceso.Zona)?["zona"], 1200);
            if (z is not null)
            {
                relato.Add("puerta -> " + z);
                return z;
            }

            if (LeerCombate().EnCombate || Ops.Ventana() != VentanaDeMazmorra.Ninguna) return null;
            if (alFinal && !reculado && Mapa() is { } mapa && mapa.Pasillos.TryGetValue(ZonaActual(mapa), out var p)
                && Ops.XDelGrupo() is { } x && x > PuntoDePuerta(p) + 120.0)
            {
                reculado = true;
                var (motivo, _) = AndarCon("left", PuntoDePuerta(p), Marca(), 4000);
                relato.Add($"pasado el marco de la puerta (x={x:0}): atras hasta x={Ops.XDelGrupo() ?? 0:0} ({motivo})");
            }
        }

        return null;
    }

    /// <summary>Recien entrados en una sala: si el mapa anunciaba combate, espera a que empiece (hasta 8 s); si no, a
    /// que la escena se asiente. Asi no se da por «reposo» una sala cuyo combate aun no ha montado el juego.</summary>
    private string EsperarSalaAsentada(string sala, List<string> relato)
    {
        var mapa = Mapa();
        bool conCombate = mapa?.Salas.TryGetValue(sala, out var s) == true && s!.ConCombate;
        long marca = Marca();
        if (conCombate)
        {
            if (Hasta(() => LeerCombate().EnCombate || Desde(marca).Any(e => e.Tipo == TipoSuceso.InicioCombate) ? "si" : null, 8000) is not null)
                return $"sala {sala}: combate";
            relato.Add($"el mapa anunciaba combate en {sala} y no empezo en 8 s");
        }
        else
        {
            Thread.Sleep(1500);
        }

        return LeerCombate().EnCombate ? $"sala {sala}: combate" : "sala " + sala;
    }

    // ---- [H4c] trampas vistas ---------------------------------------------------------------------------------

    /// <summary>TRAMPA(desarmar | pisar) con una trampa VISTA delante. Desarmar = `up` a 60..150 del borde de su baldosa
    /// [MEDIDO 2026-10-16: a 90, 3 tiradas, la trampa desaparece y luego no salta; a 270 `up` no hace nada]: si ni salta
    /// ni gasta azar, `up` no llego y se prueba un poco mas cerca. Pisar = andar sobre ella (salta: dano y estres). Despues
    /// se sigue hacia la sala destino, como tras cualquier pergamino.</summary>
    private ResultadoDeAplicar Trampa(string eleccion, List<string> relato, Func<string, ResultadoDeAplicar> no, Func<string, bool, ResultadoDeAplicar> si)
    {
        if (eleccion is not ("desarmar" or "pisar")) return no($"eleccion de trampa desconocida «{eleccion}» (desarmar | pisar)");
        var mapa = Mapa();
        string zona = ZonaActual(mapa);
        if (mapa is null || !mapa.Pasillos.ContainsKey(zona)) return no("las trampas son de los pasillos, y el grupo esta en «" + zona + "»");
        if (Ops.Ventana() is not VentanaDeMazmorra.Ninguna and var v) return no($"hay un pergamino abierto ({v}): primero se resuelve");
        double x = Ops.XDelGrupo() ?? 0;
        if (TrampaDelante(mapa, zona, x) is not { } t) return no($"no hay ninguna trampa VISTA delante del grupo en {zona} (x={x:0})");
        string clave = zona + ":" + t.Marcha;
        double borde = t.Centro - 360.0;
        if (eleccion == "pisar")
        {
            _trampasDecididas.Add(clave);
            relato.Add($"se pisa a sabiendas la trampa de {zona} baldosa {t.Marcha}");
            return Despues(relato, no, si, "trampa pisada");
        }

        for (int intento = 0; intento < 3; intento++)
        {
            x = Ops.XDelGrupo() ?? 0;
            if (borde - x > 150.0) AndarHastaX(borde - 120.0, relato);
            long marca = Marca(), tiradas = Tiradas();
            Ops.Tecla("up");
            Hasta(() => Tiradas() > tiradas || Desde(marca).Any(e => e.Tipo == TipoSuceso.Narracion && e["tipo"].StartsWith("trap", StringComparison.Ordinal)) ? "si" : null, 2500);
            Thread.Sleep(900);
            var narracion = Desde(marca).FirstOrDefault(e => e.Tipo == TipoSuceso.Narracion && e["tipo"].StartsWith("trap", StringComparison.Ordinal));
            long gastadas = Tiradas() - tiradas;
            if (narracion is not null || gastadas > 0)
            {
                // [MEDIDO 2026-10-16] `up` a 90-95 del borde INTENTA el desarme (gasta azar, ninguna linea): con 3 tiradas la
                // trampa desaparecio y al pisarla no salto; con 1 tirada se quedo y SALTO al pisarla (fallo). El resultado
                // no se ve en el instante: se sabe al pisar su baldosa (o por la narracion si salta ya).
                _trampasDecididas.Add(clave);
                bool salto = narracion is not null && narracion["tipo"] == "trap";
                if (salto) _trampasSaltadas.Add(clave);
                relato.Add(salto ? $"desarmar FALLO: la trampa salto ({gastadas} tiradas)"
                    : $"desarme intentado en {zona} baldosa {t.Marcha} (`up` a {borde - x:0} del borde; {gastadas} tiradas{(narracion is null ? "" : ", narracion " + narracion["tipo"])})");
                if (salto) Thread.Sleep(1200);
                int desde = relato.Count;
                var r = Despues(relato, no, si, salto ? "trampa: fallo al desarmarla" : "trampa: desarme intentado");
                if (salto) return r;
                bool saltoAlPisar = relato.Skip(desde).Any(l => l.StartsWith($"trampa pisada en {zona} baldosa {t.Marcha}", StringComparison.Ordinal));
                bool pasada = ZonaActual(Mapa()) != zona || (Ops.XDelGrupo() ?? 0) > t.Centro;
                string fin = saltoAlPisar ? "desarmar FALLO: la trampa salto al pisarla" : pasada ? "trampa DESARMADA: al pisar su baldosa no salto" : "desarme intentado (aun sin pisar su baldosa)";
                relato.Add(fin);
                return r with { Detalle = fin + "; " + r.Detalle };
            }

            relato.Add($"`up` a {borde - x:0} del borde no hizo nada");
            if (borde - (Ops.XDelGrupo() ?? 0) <= 70.0) break;
            AndarHastaX(Math.Min(borde - 60.0, (Ops.XDelGrupo() ?? 0) + 40.0), relato);
        }

        return no("`up` ante la trampa no hizo nada (ni la desarmo ni salto)");
    }

    // ---- [H4c] objetos fuera de combate -----------------------------------------------------------------------

    /// <summary>La casilla EN PANTALLA del primer monton de <paramref name="objeto"/> (panel derecho en el inventario):
    /// casa la lista de la partida con las casillas ocupadas que se ven. Null si no cuadran (no se adivina).</summary>
    private (int Columna, int Fila)? CasillaDe(string objeto, MapaDeMazmorra mapa, List<string> relato)
    {
        var vistas = Ops.MostrarInventario();
        var casadas = InterfazDeMazmorra.CasarInventario(mapa.Incursion.Inventario, vistas);
        if (casadas is null)
        {
            relato.Add($"inventario: la partida dice {mapa.Incursion.Inventario.Count} montones y se ven {vistas.Count}");
            return null;
        }

        var o = casadas.FirstOrDefault(c => c.Objeto.Id == objeto);
        return o.Objeto is null ? null : (o.Columna, o.Fila);
    }

    /// <summary>OBJETO_MAZMORRA(objeto, heroe): clic en el heroe (lo deja elegido) y clic DERECHO en la casilla del objeto
    /// [MEDIDO 2026-10-16: comida sobre Dismas, vida 18 -> 20, comida 12 -> 11, ninguna linea en el registro]. Se comprueba
    /// que la casilla cambia; si no (objeto apagado: comida con la vida llena, venda sin sangrado...), no se ha gastado
    /// nada y la orden dice que no.</summary>
    private ResultadoDeAplicar UsarObjeto(string objeto, int heroe, List<string> relato, Func<string, ResultadoDeAplicar> no, Func<string, bool, ResultadoDeAplicar> si)
    {
        if (objeto.Length == 0 || heroe == 0) return no("OBJETO necesita el objeto y el heroe (objeto <id> H<heroe>)");
        var mapa = Mapa();
        if (mapa is null) return no("no se pudo leer la partida");
        string zona = ZonaActual(mapa);
        bool enSala = zona.StartsWith("roo", StringComparison.Ordinal);
        if (!enSala && !mapa.Pasillos.ContainsKey(zona)) return no($"el grupo no esta en una sala ni en un pasillo conocido («{zona}»)");
        if (Ops.Ventana() is not VentanaDeMazmorra.Ninguna and var v) return no($"hay un pergamino abierto ({v}): primero se resuelve");
        if (mapa.Incursion.Cuantos(objeto) < 1) return no($"no queda «{objeto}» en el inventario (segun la partida)");
        var grupo = OrdenDelGrupo(mapa);
        int r = grupo.ToList().IndexOf(heroe);
        if (r < 0) return no($"H{heroe} no va en el grupo ({string.Join(",", grupo)})");
        var barras = enSala ? InterfazDeMazmorra.BarrasEnSala : InterfazDeMazmorra.BarrasEnPasillo;
        Ops.ClicYAparcar(barras[r], InterfazDeMazmorra.YDelSuelo);
        Thread.Sleep(350);
        if (CasillaDe(objeto, mapa, relato) is not { } c) return no($"no se en que casilla esta «{objeto}» (la partida y la pantalla no casan)");
        var rect = InterfazDeMazmorra.RectCasilla(c.Columna, c.Fila);
        long antes = Ops.Foto(rect);
        var (cx, cy) = InterfazDeMazmorra.Casilla(c.Columna, c.Fila);
        Ops.ClicYAparcar(cx, cy, EntradaSdl.BotonDerecho);
        bool cambio = Hasta(() => Ops.Foto(rect) != antes ? "si" : null, 2500) is not null;
        Thread.Sleep(300);
        relato.Add($"H{heroe} (rango {r + 1}) elegido; clic derecho en «{objeto}» (casilla {c.Columna},{c.Fila}): {(cambio ? "la casilla cambio" : "sin cambio")}");
        if (!cambio) return no($"«{objeto}» no se gasto sobre H{heroe}: ahora no se puede usar (p. ej. comida con la vida llena)");
        return si($"H{heroe} usa «{objeto}»", true);
    }

    // ---- [H4c] acampada --------------------------------------------------------------------------------------

    /// <summary>ACAMPAR(racion): clic DERECHO en la lena -> pergamino «Agape» -> la racion (0, 2, 4 u 8 de comida) ->
    /// «Tregua» con sus puntos. Se comprueba en el registro (`OnPanelChanged()` o la narracion `camp`) y en la partida
    /// (fase 6 tras la racion). Abre un sub-turno por heroe vivo, por rango. [MEDIDO 2026-10-16 en rooP de
    /// `ruinas-media-entrada`; «No puedes acampar en la primera sala»].</summary>
    private ResultadoDeAplicar Acampar(int cantidad, List<string> relato, Func<string, ResultadoDeAplicar> no, Func<string, bool, ResultadoDeAplicar> si)
    {
        // La racion viaja en la Cantidad de la orden: 0 = la de por defecto (4), -1 = no comer (racion de 0), si no esa.
        int comida = cantidad switch { 0 => 4, -1 => 0, _ => cantidad };
        if (_acampada is not null) return no("ya hay una acampada abierta");
        var mapa = Mapa();
        if (mapa is null) return no("no se pudo leer la partida");
        if (!EnSala(mapa, out string sala)) return no($"se acampa en una sala, y el grupo esta en «{ZonaActual(mapa)}»");
        if (sala == mapa.Entrada) return no("no se puede acampar en la primera sala (lo dice el juego)");
        if (mapa.Salas[sala].ConCombate) return no($"{sala} tiene un combate pendiente");
        if (Ops.Ventana() is not VentanaDeMazmorra.Ninguna and var v) return no($"hay un pergamino abierto ({v}): primero se resuelve");
        if (!InterfazDeMazmorra.XDeRacion.TryGetValue(comida, out int xRacion)) return no($"racion de {comida}: la acampada da a elegir 0, 2, 4 u 8 de comida");
        var inc = mapa.Incursion;
        if (inc.Cuantos("firewood") < 1) return no("no queda lena");
        int comidaAntes = inc.Cuantos("provision");
        if (comidaAntes < comida) return no($"no hay {comida} de comida (hay {comidaAntes})");
        var grupo = OrdenDelGrupo(mapa).ToArray();
        if (grupo.Length != 4) return no($"acampar con {grupo.Length} heroes: SIN MEDIR (las barras junto al fuego estan medidas con cuatro)");
        if (CasillaDe("firewood", mapa, relato) is not { } c) return no("no se en que casilla esta la lena (la partida y la pantalla no casan)");
        var (cx, cy) = InterfazDeMazmorra.Casilla(c.Columna, c.Fila);
        long marca = Marca();
        bool empezo = false;
        for (int k = 0; k < 2 && !empezo; k++)
        {
            Ops.ClicYAparcar(cx, cy, EntradaSdl.BotonDerecho, InterfazDeMazmorra.FueraDelPergamino);
            empezo = Hasta(() => Desde(marca).Any(e => e.Tipo == TipoSuceso.Otro || e.Tipo == TipoSuceso.Narracion && e["tipo"] == "camp") ? "si" : null, 5000) is not null;
        }

        if (!empezo) return no("el clic derecho en la lena no monto la acampada");
        relato.Add($"lena (casilla {c.Columna},{c.Fila}): acampada en {sala}");
        Thread.Sleep(2500);                                                     // el pergamino de las raciones entra con animacion
        Ops.ClicYAparcar(xRacion, InterfazDeMazmorra.YDeRacion, aparcarEn: InterfazDeMazmorra.FueraDelPergamino);
        var tras = Hasta(() => Mapa() is { Incursion.FaseDeAcampada: 6 } mm ? mm : null, 6000);
        Thread.Sleep(1500);
        var orden = grupo;
        _acampada = new TurnosDeAcampada(orden, tras?.Incursion.PuntosDeAcampada ?? 12);
        if (tras is null) relato.Add("la partida no dijo la fase de tregua en 6 s (se sigue con 12 puntos)");
        else relato.Add($"racion de {comida} (comida {comidaAntes} -> {tras.Incursion.Cuantos("provision")}); tregua de {_acampada.Puntos} puntos");
        return si($"acampada en {sala}: sub-turnos {string.Join(", ", orden.Select(h => "H" + h))}", tras is not null);
    }

    /// <summary>HABILIDAD_CAMPAMENTO(heroe, id, objetivo) del sub-turno de ese heroe (o «pasar»): clic en el heroe sentado,
    /// clic en la ranura de esa habilidad (orden de `selected_camping_skills`) y, si es «individual», clic en el objetivo.
    /// Se comprueba que la ranura queda APAGADA (distinta de como estaba y de «elegida»). Espera la frase del heroe.</summary>
    private ResultadoDeAplicar HabilidadDeCampamento(int heroe, string id, int objetivo, List<string> relato, Func<string, ResultadoDeAplicar> no, Func<string, bool, ResultadoDeAplicar> si)
    {
        if (_acampada is not { } a) return no("no hay ninguna acampada abierta");
        if (a.PorQueNo(heroe) is { } porque) return no(porque);
        if (id is "" or "pasar" or "-")
        {
            a.Pasar(heroe);
            return si($"H{heroe} no usa ninguna habilidad de acampada", true);
        }

        var mapa = Mapa();
        var ranuras = mapa?.Incursion.HabilidadesDeAcampada.GetValueOrDefault(heroe) ?? [];
        int k = ranuras.ToList().IndexOf(id) + 1;
        if (k < 1) return no($"«{id}» no es de las habilidades de acampada de H{heroe} ({string.Join(", ", ranuras)})");
        if (!HabilidadesDeAcampada().TryGetValue(id, out var h)) return no($"«{id}» no esta en los datos del juego (raid\\camping)");
        if (a.PorQueNo(heroe, h, objetivo) is { } porqueNo) return no(porqueNo);
        int rango = a.RangoDe(heroe);
        int rangoObjetivo = h.ConObjetivo ? a.RangoDe(objetivo) : -1;

        var fuera = InterfazDeMazmorra.FueraDelPergamino;
        var barras = InterfazDeMazmorra.BarrasDeAcampada;
        Ops.ClicYAparcar(barras[rango], InterfazDeMazmorra.YDelSuelo, aparcarEn: fuera);
        Thread.Sleep(600);
        var rect = InterfazDeMazmorra.RectRanuraDelEstandarte(k);
        long normal = Ops.Foto(rect);
        var (rx, ry) = InterfazDeMazmorra.RanuraDelEstandarte(k);
        Ops.ClicYAparcar(rx, ry, aparcarEn: fuera);
        Thread.Sleep(700);
        long elegida = Ops.Foto(rect);
        if (h.ConObjetivo) Ops.ClicYAparcar(barras[rangoObjetivo], InterfazDeMazmorra.YDelSuelo, aparcarEn: fuera);
        Thread.Sleep(3500);                                                     // la frase del heroe (~3 s)
        long despues = Ops.Foto(rect);
        bool usada = h.ConObjetivo ? despues != normal && despues != elegida : despues != normal;
        relato.Add($"H{heroe} (junto al fuego, rango {rango + 1}): ranura {k} «{id}» ({h.Coste} puntos){(h.ConObjetivo ? $" sobre H{objetivo}" : "")}: {(usada ? "apagada" : "SIN cambio")}");
        if (!usada) return no($"la habilidad «{id}» de H{heroe} no se aplico (ranura sin apagar)");
        a.Usar(heroe, h, objetivo);
        return si($"H{heroe} usa «{id}»{(h.ConObjetivo ? $" sobre H{objetivo}" : "")}; quedan {a.Puntos} puntos", true);
    }

    /// <summary>DESCANSO: el boton DESCANSO de la tregua (con el raton FUERA del pergamino). A los ~9 s el grupo se levanta
    /// (bloque `[CB] RERANK-POS`), la antorcha se apaga (`torchlight_out`, luz 0) y puede saltar una EMBOSCADA (`Battle!`
    /// a los ~4 s) [MEDIDO 2026-10-16]: se espera a ver cual antes de volver.</summary>
    private ResultadoDeAplicar Descansar(List<string> relato, Func<string, ResultadoDeAplicar> no, Func<string, bool, ResultadoDeAplicar> si)
    {
        if (_acampada is not { } a) return no("no hay ninguna acampada abierta");
        if (a.DeTurno is { } falta) return no($"aun le toca a H{falta} decidir su habilidad de acampada");
        long marca = Marca();
        bool levantados = false;
        for (int k = 0; k < 3 && !levantados; k++)
        {
            Ops.Mover(InterfazDeMazmorra.FueraDelPergamino.X, InterfazDeMazmorra.FueraDelPergamino.Y);
            Thread.Sleep(1000);
            Ops.ClicYAparcar(InterfazDeMazmorra.Descanso.X, InterfazDeMazmorra.Descanso.Y, aparcarEn: InterfazDeMazmorra.FueraDelPergamino);
            levantados = Hasta(() => LeerCombate().EnCombate || Desde(marca).Any(e => e.Tipo == TipoSuceso.PosicionActor) ? "si" : null, 14000) is not null;
        }

        if (!levantados) return no("el boton DESCANSO no cerro la acampada");
        _acampada = null;
        Thread.Sleep(500);
        bool emboscada = Hasta(() => LeerCombate().EnCombate || Desde(marca).Any(e => e.Tipo == TipoSuceso.InicioCombate) ? "si" : null, 7000) is not null;
        relato.Add($"descanso tras {string.Join("; ", a.Hecho)}: {(emboscada ? "EMBOSCADA" : "el grupo se levanta")}; luz {Ops.Luz() ?? -1:0}");
        return si(emboscada ? "descanso: EMBOSCADA (empieza un combate)" : "descanso: el grupo se levanta", true);
    }

    // ---- interpretar lo que el lider confirmo en su juego (porteria en modo mazmorra) --------------------------

    /// <summary>De una confirmacion RETENIDA en modo <c>mazmorra</c> a una orden con sentido, o null y el porque. Nunca
    /// adivina: un clic que no se puede leer con seguridad no se manda.</summary>
    public (OrdenDeMazmorra? Orden, string Porque) InterpretarConfirmacionDeMazmorra(ConfirmacionRetenida c)
    {
        var mapa = Mapa();
        if (mapa is null) return (null, "no se pudo leer el mapa de la partida.");
        string zona = ZonaActual(mapa);
        var v = Ops.Ventana();
        switch (c.Zona)
        {
            case "c_mapa":
            {
                if (!EnSala(mapa, out string sala)) return (null, "el clic en el mapa vale desde una sala.");
                var llama = Ops.LlamaEnElMapa();
                if (llama is null) return (null, "el panel derecho ensena el inventario, no el mapa.");
                string? destino = mapa.SalaEnElPunto(sala, llama.Value, c.X, c.Y);
                if (destino is null) return (null, $"en ({c.X},{c.Y}) del mapa no hay ninguna sala.");
                if (destino == sala) return (null, "esa es la sala en la que ya esta el grupo.");
                if (mapa.PasilloEntre(sala, destino) is null) return (null, $"{destino} no es contigua a {sala}.");
                return (new OrdenDeMazmorra("ir", destino), "");
            }

            case "c_retirada":
                return (new OrdenDeMazmorra("retirar"), "");
            case "c_mision_volver":
                return v == VentanaDeMazmorra.Mision ? (new OrdenDeMazmorra("fin"), "") : (null, "no hay ventana de mision completada.");
            case "c_mision_seguir":
                return (null, "«seguir» tras completar la mision no esta portado (se vuelve al pueblo con FIN).");
            case "c_curio_investigar" or "c_curio_pasar" or "c_curio_objeto" when v == VentanaDeMazmorra.Curio:
                if (EsObstaculoAqui(mapa, zona))
                    return c.Zona == "c_curio_pasar" ? (null, "los escombros no se pueden pasar.") : (new OrdenDeMazmorra("obstaculo", c.Zona == "c_curio_objeto" ? "pala" : "mano"), "");
                return c.Zona == "c_curio_objeto" ? (null, "usar un objeto en una curiosidad no esta portado.")
                    : (new OrdenDeMazmorra("curio", c.Zona == "c_curio_pasar" ? "pasar" : "mano", "aqui"), "");
            case "c_boton_izquierdo" or "c_boton_derecho" when v == VentanaDeMazmorra.Botin:
                return (new OrdenDeMazmorra("botin", c.Zona == "c_boton_izquierdo" ? "coger" : "dejar"), "");
            case "c_boton_izquierdo" or "c_boton_derecho" when v == VentanaDeMazmorra.Pergamino:
                return (new OrdenDeMazmorra("hambre", c.Zona == "c_boton_izquierdo" ? "comer" : "ayunar"), "");
            case "tecla_space" when v == VentanaDeMazmorra.Botin:
                return (new OrdenDeMazmorra("botin", "coger"), "");
            case "tecla_t":
                return (new OrdenDeMazmorra("antorcha", "subir"), "");
            case "tecla_up":
            {
                if (EnSala(mapa, out string sala) && mapa.Salas[sala].CurioPendiente && !_curiosPasados.Contains(sala))
                    return (new OrdenDeMazmorra("curio", "mano", "aqui"), "");
                if (mapa.Pasillos.TryGetValue(zona, out var p))
                {
                    double x = Ops.XDelGrupo() ?? 0;
                    if (CurioCercana(mapa, zona, x) is not null) return (new OrdenDeMazmorra("curio", "mano", "aqui"), "");
                    if (x >= (p.NCasillas - 1) * MapaDeMazmorra.AnchoDeBaldosa - 420.0) return (new OrdenDeMazmorra("puerta"), "");
                }

                return (null, "`up` aqui no abre nada (ni curiosidad ni puerta).");
            }

            default:
                return (null, $"«{c.Zona}» con el pergamino {v} no es ninguna orden de mazmorra.");
        }
    }
}
