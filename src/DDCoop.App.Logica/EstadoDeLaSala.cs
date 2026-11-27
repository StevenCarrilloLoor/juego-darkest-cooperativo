using System.Globalization;

namespace DDCoop.App.Logica;

/// <summary>
/// El ESTADO de la sala visto por esta App, reconstruido SOLO con las lineas EVT de su demonio (no hay otra fuente
/// de verdad: la App no habla con la red). Cada linea se aplica con <see cref="Aplicar"/> y devuelve una
/// <see cref="VistaDeLaSala"/> nueva e inmutable. No es seguro entre hilos: lo protege <see cref="SesionDeLaApp"/>.
/// Los codigos que no conoce los ignora (cuentan como linea).
/// </summary>
public sealed class EstadoDeLaSala
{
    private const int MaxAvisos = 200;
    private const int MaxActividad = 300;

    private sealed class Jug
    {
        public string Id = "";
        public string Nombre = "";
        public bool Conectado;
        public string Donde = "";
        public bool? Paridad;
        public int? Rtt;
    }

    private readonly SortedDictionary<string, Jug> _jugadores = new(Comparer<string>.Create(CompararJugadores));
    private readonly List<AvisoDeSala> _avisos = new();
    private readonly List<ActividadDeSala> _actividad = new();
    private readonly List<DiferenciaLegible> _diferencias = new();
    private readonly Dictionary<string, PausaDeJugador> _pausas = new(StringComparer.Ordinal);
    private readonly Func<DateTimeOffset> _reloj;
    private VistaDeLaSala _vista = VistaDeLaSala.Inicial;
    private List<HeroeConocido> _heroes = new();
    private List<int> _grupo = new();
    private Dictionary<int, string> _reparto = new();
    private VeredictoLegible _paridad = new(null, "", "", 0, []);
    private bool _heroesDelJuegoReal;
    private readonly Dictionary<int, string> _enemigos = new();
    private Dictionary<string, (double Dx, double Dy)> _salas = new(StringComparer.Ordinal);

    public EstadoDeLaSala(Func<DateTimeOffset>? reloj = null, NombresDelJuego? nombres = null)
    {
        _reloj = reloj ?? (() => DateTimeOffset.Now);
        Nombres = nombres ?? NombresDelJuego.Ninguno;
    }

    public VistaDeLaSala Vista => _vista;

    /// <summary>[M1] Los nombres de habilidades, enemigos y objetos de los ficheros de idioma del juego real (sin juego real,
    /// ninguno: se dicen en su forma generica).</summary>
    public NombresDelJuego Nombres { get; set; }

    /// <summary>La App ha lanzado el demonio. [H5b] <paramref name="juegoEntraAlAbrir"/>: con el juego real, si el demonio
    /// entra en la campana nada mas abrirlo (el anfitrion) o se queda en el menu esperando la partida (quien se une).</summary>
    public VistaDeLaSala Arrancado(string descripcion, bool juegoEntraAlAbrir = true)
    {
        _vista = _vista with { Fase = FaseDeSala.Arrancando, JuegoEntraAlAbrir = juegoEntraAlAbrir };
        Avisar(AvisoDeSala.Info, $"Demonio en marcha ({descripcion}).");
        return Recalcular();
    }

    /// <summary>Un aviso que no viene de una linea EVT (salida de errores del demonio, la propia App).</summary>
    public VistaDeLaSala Anotar(string nivel, string texto)
    {
        Avisar(nivel, texto);
        return Recalcular();
    }

    /// <summary>El proceso del demonio ha terminado.</summary>
    public VistaDeLaSala Terminado(int? codigo)
    {
        if (_vista.Fase != FaseDeSala.Terminado || _vista.CodigoDeSalida != codigo)
        {
            _vista = _vista with { Fase = FaseDeSala.Terminado, CodigoDeSalida = codigo, Turno = null, Sincronizando = false };
            if (codigo is not 0) Avisar(AvisoDeSala.Error, codigo is null ? "El demonio ha terminado." : $"El demonio ha terminado con el código {codigo} (mira la pestaña Diagnóstico).");
        }

        return Recalcular();
    }

    public VistaDeLaSala Aplicar(LineaEvt l)
    {
        var v = _vista with { Lineas = _vista.Lineas + 1 };
        switch (l.Codigo)
        {
            case "SESION":
                v = v with { EstadoDeSesion = l["estado"], Yo = Id(l["yo"], v.Yo), Guardian = Id(l["guardian"], v.Guardian), Termino = l["termino"] };
                if (l["estado"] is "Guardian" or "Seguidor") v = v with { Fase = FaseDeSala.EnSala };
                else if (l["estado"] is "Buscando" or "Saludando" or "Eligiendo" && v.Fase != FaseDeSala.Rechazado) v = v with { Fase = FaseDeSala.Buscando };
                break;

            case "INICIADO":
                v = v with { Modo = l["modo"], NombrePropio = l["nombre"], HuellaPropia = l["paridad"], RegistroDelDemonio = l["registro"] };
                if (v.Fase is FaseDeSala.SinDemonio or FaseDeSala.Arrancando) v = v with { Fase = l["modo"] == "anfitrion" ? FaseDeSala.EnSala : FaseDeSala.Buscando };
                break;

            case "ESCUCHANDO":
                v = v with { Escuchando = l["en"] };
                break;

            case "JUEGO_DOBLE":
                v = v with { Juego = "juego de mentira (" + l["modo"] + ")" };
                if (!_heroesDelJuegoReal)
                {
                    var ids = l["heroes"].Split(',', StringSplitOptions.RemoveEmptyEntries)
                        .Select(t => int.TryParse(t, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : -1).Where(n => n >= 0).ToList();
                    _heroes = ids.Select((id, i) => new HeroeConocido(id, "", "", i + 1)).ToList();
                }

                break;

            case "HEROES":
                // [modo manual / H5b] «1:crusader:Reynauld;2:...», en orden de rango.
                _heroes = l["lista"].Split(';', StringSplitOptions.RemoveEmptyEntries).Select((t, i) =>
                {
                    var p = t.Split(':', 3);
                    return int.TryParse(p[0], NumberStyles.None, CultureInfo.InvariantCulture, out var id)
                        ? new HeroeConocido(id, p.Length > 2 ? p[2] : "", p.Length > 1 ? p[1] : "", i + 1)
                        : null;
                }).OfType<HeroeConocido>().ToList();
                _heroesDelJuegoReal = true;
                v = v with { HeroesDelJuego = true };
                break;

            case "GRUPO":
                // [H5b] Quien va en la expedicion y en que orden (rango 1..4), segun la partida del juego. [m1] El demonio la
                // vuelve a mandar cuando el juego cambia el orden (en combate, segun el registro del combate: una emboscada
                // baraja el grupo, un heroe se mueve...), asi el rango de cada heroe no se queda viejo.
                _grupo = l["heroes"].Split(',', StringSplitOptions.RemoveEmptyEntries)
                    .Select(t => int.TryParse(t, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : -1).Where(n => n >= 0).ToList();
                break;

            case "ENEMIGOS":
                // [M1] Que enemigo es cada numero de combate («25:skeleton_defender_A:1;...»), para nombrarlo con el nombre
                // que le da el juego. Se acumulan (un enemigo muerto puede seguir saliendo en una accion ya ordenada).
                foreach (var trozo in l["lista"].Split(';', StringSplitOptions.RemoveEmptyEntries))
                {
                    var p = trozo.Split(':');
                    if (p.Length >= 2 && int.TryParse(p[0], NumberStyles.None, CultureInfo.InvariantCulture, out var guid) && p[1].Length > 0) _enemigos[guid] = p[1];
                }

                break;

            case "SALAS":
                // [M1] Donde queda cada sala del mapa desde el grupo («rooF:7,0;rooB:0,-7»), para decir «la sala de la derecha».
                var salas = new Dictionary<string, (double, double)>(StringComparer.Ordinal);
                foreach (var trozo in l["salas"].Split(';', StringSplitOptions.RemoveEmptyEntries))
                {
                    var p = trozo.Split(':');
                    var xy = p.Length == 2 ? p[1].Split(',') : [];
                    if (xy.Length == 2 && double.TryParse(xy[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var dx)
                                       && double.TryParse(xy[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var dy))
                        salas[p[0]] = (dx, dy);
                }

                _salas = salas;
                break;

            case "JUEGO":
            {
                var pantalla = l["pantalla"];
                v = v with { Juego = "tu juego: " + Textos.Pantalla(pantalla) + (l.Si("conectado") ? "" : " (sin conectar)") };
                if (pantalla is nameof(PantallaJuego.Pueblo) or nameof(PantallaJuego.Mazmorra) or nameof(PantallaJuego.Combate) && v.JuegoReal is EstadoDelJuego.EnMenu)
                    v = v with { JuegoReal = EstadoDelJuego.Dentro };
                break;
            }

            // ---------------- [H5b] el juego real ----------------
            case "JUEGO_LANZANDO":
                v = v with { JuegoReal = EstadoDelJuego.Abriendo, ProblemaDelJuego = "", Juego = "tu juego: abriéndose" };
                Actuar(ClaseDeActividad.Carga, v.Yo, "Abriendo tu Darkest Dungeon con el mod dentro (tarda hasta un minuto)…");
                break;

            case "JUEGO_LANZADO":
                v = v with { JuegoReal = EstadoDelJuego.EnMenu, PidDelJuego = l.Entero("pid", -1) is > 0 and var pid ? pid : v.PidDelJuego, Juego = "tu juego: en el menú" };
                Actuar(ClaseDeActividad.Carga, v.Yo, $"Tu juego está abierto, con el mod dentro ({Segundos(l["segundos"])}).");
                break;

            case "JUEGO_DENTRO":
                v = v with { JuegoReal = EstadoDelJuego.Dentro, Juego = "tu juego: dentro de la campaña" };
                Actuar(ClaseDeActividad.Carga, v.Yo, $"Tu juego ha entrado en la campaña ({Segundos(l["segundos"])}).");
                break;

            case "JUEGO_RELANZADO":
                v = v with { PidDelJuego = l.Entero("pid", -1) is > 0 and var nuevo ? nuevo : v.PidDelJuego };
                Actuar(ClaseDeActividad.Carga, v.Yo, "Tu juego se ha reiniciado para cargar la partida.");
                break;

            case "JUEGO_CERRADO":
                v = v with { JuegoReal = EstadoDelJuego.Cerrado, Juego = "tu juego: cerrado" };
                if (l.Si("ok")) Actuar(ClaseDeActividad.Sistema, v.Yo, "Tu juego se ha cerrado.");
                else
                {
                    Avisar(AvisoDeSala.Aviso, "Tu juego no se cerró solo en 30 s. Ciérralo tú cuando quieras: la App nunca cierra un programa a la fuerza.");
                    Actuar(ClaseDeActividad.Problema, v.Yo, "Tu juego no se cerró solo: ciérralo tú (la App nunca lo fuerza).");
                }

                break;

            case "JUEGO_NO_LANZADO":
            {
                var texto = Textos.JuegoNoLanzado(l["codigo"], l["detalle"]);
                v = v with { JuegoReal = EstadoDelJuego.NoSePudo, ProblemaDelJuego = texto, Juego = "tu juego: no se pudo abrir" };
                Avisar(AvisoDeSala.Error, texto);
                Actuar(ClaseDeActividad.Problema, v.Yo, texto);
                break;
            }

            case "PRESENCIA":
            {
                var j = Jugador(l["jugador"]);
                j.Conectado = l.Si("conectado");
                j.Donde = l["donde"];
                break;
            }

            case "JUGADOR_ADMITIDO":
            {
                var j = Jugador(l["jugador"]);
                j.Nombre = l["nombre"];
                j.Conectado = true;
                Avisar(AvisoDeSala.Info, $"{Etiqueta(j)} se ha unido a la partida.");
                Actuar(ClaseDeActividad.Union, j.Id, $"{Etiqueta(j)} se ha unido a la partida.");
                break;
            }

            case "ADMITIDO":
                v = v with { Fase = FaseDeSala.EnSala, Yo = Id(l["yo"], v.Yo), Guardian = Id(l["guardian"], v.Guardian), Partida = l["partida"], Termino = l["termino"], Rechazo = "", RechazoDetalle = "" };
                Jugador(v.Yo).Conectado = true;
                Jugador(v.Guardian).Conectado = true;
                Avisar(AvisoDeSala.Info, $"Has entrado en la partida como {v.Yo}.");
                Actuar(ClaseDeActividad.Union, v.Yo, $"Has entrado en la partida ({v.Yo}).");
                break;

            case "JUGADOR_PERDIDO":
            {
                var j = Jugador(l["jugador"]);
                j.Conectado = false;
                // [M1] El motivo en llano (antes «se ha ido (Adios)»: el nombre del enumerado del cable).
                Avisar(AvisoDeSala.Aviso, $"{Etiqueta(j)} {Textos.Caida(l["motivo"])}.");
                Actuar(ClaseDeActividad.Union, j.Id, $"{Etiqueta(j)} {Textos.Caida(l["motivo"])}.");
                break;
            }

            case "RECHAZADO":
                v = v with { Fase = FaseDeSala.Rechazado, Rechazo = l["motivo"], RechazoDetalle = l["detalle"] };
                Avisar(AvisoDeSala.Error, "El anfitrión no te deja entrar: " + Textos.Rechazo(l["motivo"]) + (l["detalle"].Length > 0 ? $" ({l["detalle"]})" : "."));
                break;

            case "PARIDAD":
                _diferencias.Clear();
                _paridad = new VeredictoLegible(l["ok"] switch { "si" => true, "no" => false, _ => null }, l["esperada"], l["obtenida"], l.Entero("omitidas"), []);
                if (l["ok"] == "desconocido" && l["detalle"].Length > 0) Avisar(AvisoDeSala.Aviso, "Paridad: " + l["detalle"]);
                break;

            case "DIFERENCIA":
                _diferencias.Add(new DiferenciaLegible(l["gravedad"], l["clase"], l["remedio"], l["texto"]));
                break;

            case "ESTADO":
                v = v with
                {
                    EstadoDeSesion = l["sesion"], Yo = Id(l["yo"], v.Yo), Guardian = Id(l["guardian"], v.Guardian), Termino = l["termino"],
                    Partida = l["partida"].Length > 0 ? l["partida"] : v.Partida,
                };
                break;

            case "JUGADOR":
            {
                var j = Jugador(l["id"]);
                j.Conectado = l.Si("conectado");
                j.Donde = l["donde"];
                j.Paridad = l["paridad"] switch { "si" => true, "no" => false, _ => j.Paridad };
                if (l.Tiene("rtt")) j.Rtt = l.Entero("rtt", -1) is >= 0 and var rtt ? rtt : null; // -1 = aun sin medir
                if (l["nombre"].Length > 0) j.Nombre = l["nombre"];
                break;
            }

            case "PERFIL_PUBLICADO":
                v = v with { VersionDePartida = l.Entero("version") };
                break;

            case "PERFIL_NO_PUBLICADO":
                Avisar(AvisoDeSala.Error, "No se pudo publicar la partida: " + l["detalle"]);
                break;

            case "PERFIL_CARGANDO":
                if (!v.CargandoPartida)
                    Actuar(ClaseDeActividad.Carga, v.Yo, v.JuegoReal is EstadoDelJuego.Ninguno
                        ? "Estás recibiendo la partida del anfitrión."
                        : "Estás recibiendo la partida del anfitrión: tu juego sale de la suya y carga la del anfitrión.");
                v = v with { CargandoPartida = true, VersionDePartida = l.Entero("version") };
                if (v.JuegoReal is not EstadoDelJuego.Ninguno) v = v with { JuegoReal = EstadoDelJuego.CargandoPartida, Juego = "tu juego: cargando la partida del anfitrión" };
                break;

            case "PERFIL_INSTALADO":
                v = v with { CargandoPartida = false, VersionDePartida = l.Entero("version"), PartidaInstalada = l["blob"] };
                if (v.JuegoReal is EstadoDelJuego.CargandoPartida)
                {
                    v = v with { JuegoReal = EstadoDelJuego.Dentro, Juego = "tu juego: dentro de la partida del anfitrión" };
                    Actuar(ClaseDeActividad.Carga, v.Yo, "Tu juego ya tiene la partida del anfitrión y ha entrado en ella.");
                }

                break;

            case "PERFIL_NO_INSTALADO":
                v = v with { CargandoPartida = false };
                if (v.JuegoReal is EstadoDelJuego.CargandoPartida) v = v with { JuegoReal = EstadoDelJuego.EnMenu, Juego = "tu juego: sin la partida del anfitrión" };
                Avisar(AvisoDeSala.Error, "No se pudo instalar la partida del anfitrión: " + l["detalle"]);
                break;

            case "PERFIL_CONFIRMADO":
                Actuar(ClaseDeActividad.Carga, l["jugador"], $"{Etiqueta(l["jugador"])} ha cargado la partida.");
                break;

            case "PERFIL_RECHAZADO":
                Avisar(AvisoDeSala.Error, $"{NombreDe(l["jugador"])} no pudo cargar la partida: {l["detalle"]}");
                Actuar(ClaseDeActividad.Problema, l["jugador"], $"{Etiqueta(l["jugador"])} no pudo cargar la partida: {l["detalle"]}");
                break;

            case "BARRERA":
                v = v with { EsperandoCargas = l["esperando"].Split(',', StringSplitOptions.RemoveEmptyEntries) };
                break;

            case "BARRERA_FIN":
                v = v with { EsperandoCargas = [] };
                break;

            case "BLOB_FALLIDO":
                Avisar(AvisoDeSala.Error, $"Falló la transferencia de la partida con {NombreDe(l["con"])}: {l["detalle"]}");
                break;

            // ---------------- la expedicion ----------------
            case "EXPEDICION":
            {
                var abierta = l.Si("abierta");
                var mision = l.Entero("mision");
                _reparto = LeerReparto(l["reparto"]);
                var terminada = !abierta && mision > 0 && (v.ExpedicionAbierta || v.Mision == mision);
                if (abierta && !v.ExpedicionAbierta) Actuar(ClaseDeActividad.Sistema, "", $"Empieza la misión {mision}.");
                if (terminada && v.ExpedicionAbierta)
                {
                    Avisar(AvisoDeSala.Info, $"La misión {mision} ha terminado y la expedición se ha cerrado.");
                    Actuar(ClaseDeActividad.Sistema, "", $"La misión {mision} ha terminado.");
                }

                v = v with { ExpedicionAbierta = abierta, Mision = mision, ModoDeExpedicion = l["modo"], MisionTerminada = terminada };
                if (!abierta)
                {
                    v = v with { Turno = null, Aplicando = "", Sincronizando = false };
                    _pausas.Clear();
                }

                if (l["causa"].Length > 0) Avisar(AvisoDeSala.Aviso, $"Expedición en modo {l["modo"]}: {l["causa"]}");
                break;
            }

            case "LIDER":
                v = v with { Lider = Id(l["lider"], "") };
                Avisar(AvisoDeSala.Info, v.Lider.Length > 0 ? $"El testigo de líder lo tiene {NombreDe(v.Lider)}." : "Nadie lleva el testigo de líder.");
                Actuar(ClaseDeActividad.Sistema, v.Lider, v.Lider.Length > 0 ? $"{Etiqueta(v.Lider)} lleva ahora el testigo de líder." : "Nadie lleva el testigo de líder.");
                break;

            case "SINCRONIZANDO":
                if (l["motivo"] != "Reparacion" && !v.Sincronizando)
                    Actuar(ClaseDeActividad.Carga, "", "Los juegos cargan la misma partida para seguir a la vez (recargan: " +
                        string.Join(", ", l["recargan"].Split(',', StringSplitOptions.RemoveEmptyEntries).Select(x => Etiqueta(x))) + ").");
                v = v with
                {
                    Sincronizando = true, MotivoDeSincronizacion = l["motivo"], Turno = null, Aplicando = "",
                    DetalleDeSincronizacion = $"ronda {l["ronda"]} ({l["motivo"]}): recargan {l["recargan"]}",
                };
                break;

            case "REANUDADA":
                if (v.MotivoDeSincronizacion == "Reparacion") Actuar(ClaseDeActividad.Sistema, "", "Reparado: las partidas vuelven a coincidir y se sigue jugando.");
                v = v with { Sincronizando = false, DetalleDeSincronizacion = "", MotivoDeSincronizacion = "" };
                break;

            case "EXPEDICION_EN_MARCHA":
                v = v with { Sincronizando = false, Detenida = "" };
                Avisar(AvisoDeSala.Info, "Expedición en marcha. " + l["detalle"]);
                break;

            case "EXPEDICION_NO_ABIERTA" or "EXPEDICION_NO_REANUDADA":
                v = v with { Sincronizando = false };
                Avisar(AvisoDeSala.Error, "No se pudo " + (l.Codigo == "EXPEDICION_NO_ABIERTA" ? "abrir" : "reanudar") + " la expedición: " + l["detalle"]);
                break;

            case "TURNO":
                v = v with
                {
                    Turno = new TurnoEnCurso(false, l.Entero("turno"), l["actor"], Id(l["dueno"], ""), nameof(ClaseDePunto.TurnoDeHeroe), l.Largo("seq"), l.Si("mio")),
                    TurnoLento = false, TurnoVencido = false, Aplicando = "", Sincronizando = false,
                };
                break;

            case "TURNO_LIDER":
                v = v with
                {
                    Turno = new TurnoEnCurso(true, l.Entero("turno"), "", Id(l["lider"], ""), l["punto"], l.Largo("seq"), l.Si("mio")),
                    TurnoLento = false, TurnoVencido = false, Aplicando = "", Sincronizando = false,
                };
                break;

            case "TURNO_LENTO":
                v = v with { TurnoLento = true };
                Avisar(AvisoDeSala.Aviso, $"{NombreDe(Id(l["dueno"], ""))} está tardando en decidir (turno {l["turno"]}).");
                break;

            case "TURNO_VENCIDO":
                v = v with { TurnoVencido = true };
                Avisar(AvisoDeSala.Aviso, $"{NombreDe(Id(l["dueno"], ""))} no decidió a tiempo: el turno {l["turno"]} pasa al anfitrión.");
                break;

            case "INTENTO_RECHAZADO":
                Avisar(AvisoDeSala.Aviso, "Acción rechazada: " + Textos.RechazoDeIntento(l["motivo"]) + (l["detalle"].Length > 0 ? $" ({l["detalle"]})" : "."));
                break;

            case "COMMIT":
            {
                // [M1] En llano y con nombres del mundo real (nunca el texto del cable): el indicador, la superposicion, la
                // pestana Actividad y la ultima accion dicen lo mismo. «Beto (J2): Norman usa Mano de luz sobre el enemigo
                // Defensor óseo (rango 1)»; «Ana (J1) lleva al grupo a la sala de la derecha».
                var origen = Id(l["origen"], "");
                var accion = l["accion"];
                var grupo = Textos.EsAccionDeGrupo(accion);
                var llana = Textos.AccionLlana(accion, Contexto());
                var texto = grupo ? $"{Etiqueta(origen)} {llana}" : $"{Etiqueta(origen)}: {llana}";
                v = v with { Commits = v.Commits + 1, UltimoCommit = texto, Aplicando = texto, Turno = null };
                Actuar(grupo ? ClaseDeActividad.Mazmorra : ClaseDeActividad.Accion, origen, texto);
                break;
            }

            case "ACCION_APLICADA":
                v = v with { Aplicando = "" };
                break;

            case "ACCION_NO_APLICADA":
                v = v with { Aplicando = "" };
                Avisar(AvisoDeSala.Aviso, $"Tu juego no pudo aplicar la acción {l["seq"]}: {l["detalle"]}");
                break;

            case "DESINCRONIZACION":
                v = v with { Desincronizaciones = v.Desincronizaciones + 1 };
                Avisar(AvisoDeSala.Aviso, $"Desincronización en la acción {l["seq"]} ({NombreDe(Id(l["jugador"], ""))}, {l["clase"]}): {l["texto"]}");
                break;

            case "REPARACION":
                v = v with { Reparaciones = l.Entero("numero", v.Reparaciones + 1) };
                Avisar(AvisoDeSala.Aviso, $"Reparando las partidas (reparación {l["numero"]}, modo {l["modo"]}).");
                Actuar(ClaseDeActividad.Problema, "", $"Reparando las partidas para que vuelvan a coincidir (reparación {l["numero"]}).");
                break;

            case "JUGADOR_EN_PAUSA":
            {
                var quien = Id(l["jugador"], "");
                if (l.Si("pausa")) _pausas[quien] = new PausaDeJugador(quien, l["motivo"], l.Entero("plazo"), l["detalle"]);
                else _pausas.Remove(quien);
                break;
            }

            case "COMBATE_TERMINADO":
                v = v with { CombatesTerminados = v.CombatesTerminados + 1 };
                break;

            case "EXPEDICION_DETENIDA":
                v = v with { Detenida = l["detalle"], Turno = null };
                Avisar(AvisoDeSala.Error, "Expedición DETENIDA: " + l["detalle"] + " El anfitrión puede reanudarla.");
                Actuar(ClaseDeActividad.Problema, "", "Expedición detenida: " + l["detalle"]);
                break;

            case "ORDEN_FALLIDA" or "JUEGO_ORDEN_FALLIDA":
                // [H5b] «heroes» la pide la App sola (para los nombres); si el juego no puede contestar ahora (p. ej. a
                // mitad de cargar), no es un error de la persona: se queda en el registro y se vuelve a pedir despues.
                if (l["orden"] == "heroes") Avisar(AvisoDeSala.Info, "Los nombres de los héroes se leerán del juego un poco después: " + l["detalle"]);
                else Avisar(AvisoDeSala.Error, $"La orden «{l["orden"]}» no se pudo dar: {l["detalle"]}");
                break;

            case "ORDEN_DESCONOCIDA":
                Avisar(AvisoDeSala.Error, $"El demonio no conoce la orden «{l["orden"]}».");
                break;

            case "CAPTURA_NO_INTERPRETADA":
                Avisar(AvisoDeSala.Aviso, "Lo que hiciste en tu juego no se pudo interpretar con seguridad; repítelo: " + l["detalle"]);
                break;

            case "VIDA_MAXIMA":
                Avisar(AvisoDeSala.Aviso, $"El demonio se apaga solo: llevaba {l["segundos"]} s (vida máxima).");
                break;

            case "FIN":
                v = v with { Fase = FaseDeSala.Terminado, CodigoDeSalida = l.Entero("codigo"), Turno = null, Sincronizando = false };
                break;
        }

        // Uno mismo esta en la tabla en cuanto esta dentro (el anfitrion nunca recibe ADMITIDO ni PRESENCIA propia).
        if (v.Fase == FaseDeSala.EnSala && v.Yo.Length > 0)
        {
            var yo = Jugador(v.Yo);
            yo.Conectado = true;
            if (yo.Nombre.Length == 0) yo.Nombre = v.NombrePropio;
        }

        _vista = v;
        return Recalcular();
    }

    // ------------------------------------------------------------------------------------------------------------

    private VistaDeLaSala Recalcular()
    {
        var v = _vista with
        {
            Jugadores = _jugadores.Values.Select(j => new JugadorEnSala(j.Id, j.Nombre.Length > 0 ? j.Nombre : j.Id == _vista.Yo ? _vista.NombrePropio : "",
                j.Conectado, j.Donde, j.Paridad, j.Rtt, j.Id == _vista.Yo, j.Id == _vista.Guardian)).ToArray(),
            Paridad = _paridad with { Diferencias = _diferencias.ToArray() },
            Avisos = _avisos.ToArray(),
            Actividad = _actividad.ToArray(),
            Heroes = HeroesConReparto(),
            Reparto = new Dictionary<int, string>(_reparto),
            Pausas = _pausas.Values.ToArray(),
        };
        var (texto, clase, jugador) = Indicador(v);
        _vista = v with { Indicador = texto, ClaseIndicador = clase, JugadorDelIndicador = jugador };
        return _vista;
    }

    /// <summary>Los heroes conocidos; si solo se sabe el reparto, los del reparto (sin nombre). [H5b] Si el juego dijo
    /// quien va en la expedicion (linea GRUPO), solo esos, en su orden y con su rango de verdad (el plantel de una
    /// campana de verdad tiene muchos mas heroes que los cuatro que van a la mazmorra).</summary>
    private HeroeConocido[] HeroesConReparto()
    {
        if (_grupo.Count > 0)
            return _grupo.Select((id, i) => _heroes.FirstOrDefault(h => h.Id == id) is { } h ? h with { Rango = i + 1 } : new HeroeConocido(id, "", "", i + 1)).ToArray();
        if (_heroes.Count > 0) return _heroes.ToArray();
        return _reparto.Keys.OrderBy(k => k).Select((id, i) => new HeroeConocido(id, "", "", i + 1)).ToArray();
    }

    /// <summary><c>23.4</c> (segundos de una linea EVT) -> «23 s».</summary>
    private static string Segundos(string texto) =>
        double.TryParse(texto, NumberStyles.Float, CultureInfo.InvariantCulture, out var s) ? $"{s:0} s" : "un momento";

    /// <summary>LA FRASE del indicador de turno (superposicion y pestana Expedicion) y de quien es.</summary>
    internal static (string Texto, ClaseDeIndicador Clase, string Jugador) Indicador(VistaDeLaSala v)
    {
        switch (v.Fase)
        {
            case FaseDeSala.SinDemonio: return ("Sin partida", ClaseDeIndicador.Nada, "");
            case FaseDeSala.Arrancando:
                // [H5b] Con el juego real el demonio lo abre ANTES de abrir la sala (de 20 s a un minuto).
                return v.JuegoReal switch
                {
                    EstadoDelJuego.Abriendo => ("Abriendo tu juego… (tarda hasta un minuto)", ClaseDeIndicador.Esperando, ""),
                    EstadoDelJuego.EnMenu => v.JuegoEntraAlAbrir
                        ? ("Tu juego está abierto: entrando en la campaña…", ClaseDeIndicador.Esperando, "")
                        : ("Tu juego está abierto (en el menú): conectando con el anfitrión…", ClaseDeIndicador.Esperando, ""),
                    EstadoDelJuego.Dentro => ("Tu juego está dentro: abriendo la sala…", ClaseDeIndicador.Esperando, ""),
                    EstadoDelJuego.NoSePudo => ("No se pudo abrir tu juego (mira la pestaña Actividad)", ClaseDeIndicador.Problema, ""),
                    // [D9] Antes «Arrancando el demonio…»: la pieza interna no se nombra (Textos.PreparandoLaPartida).
                    _ => (Textos.PreparandoLaPartida, ClaseDeIndicador.Esperando, ""),
                };
            case FaseDeSala.Buscando: return ("Buscando al anfitrión…", ClaseDeIndicador.Esperando, "");
            case FaseDeSala.Rechazado: return ("No has entrado: " + Textos.Rechazo(v.Rechazo), ClaseDeIndicador.Problema, "");
            case FaseDeSala.Terminado:
                return v.JuegoReal == EstadoDelJuego.NoSePudo
                    ? ("No se pudo abrir tu juego (mira la pestaña Actividad)", ClaseDeIndicador.Problema, "")
                    : ("Partida cerrada", ClaseDeIndicador.Nada, "");
        }

        if (v.Detenida.Length > 0) return ("Expedición detenida: " + v.Detenida, ClaseDeIndicador.Problema, "");
        if (v.Pausas.Count > 0)
        {
            var p = v.Pausas[0];
            return ($"Esperando a {v.EtiquetaDe(p.Jugador)}: {Textos.Pausa(p.Motivo)}", ClaseDeIndicador.Esperando, p.Jugador);
        }

        if (v.Sincronizando)
            return v.MotivoDeSincronizacion == "Reparacion"
                ? ("Reparando: los juegos recargan la partida para volver a coincidir…", ClaseDeIndicador.Esperando, "")
                : ("Sincronizando las partidas…", ClaseDeIndicador.Esperando, "");
        if (v.Turno is { } t)
        {
            var cola = v.TurnoVencido ? " (el turno ha pasado al anfitrión)" : v.TurnoLento ? " (va lento)" : "";
            if (!t.DeLider)
            {
                return t.Mio
                    ? ($"TE TOCA: {v.NombreLlanoDeHeroe(t.Actor)}" + cola, ClaseDeIndicador.TeToca, t.Jugador)
                    : ($"Turno de {v.EtiquetaDe(t.Jugador)}: {v.NombreLlanoDeHeroe(t.Actor)}" + cola, ClaseDeIndicador.LeToca, t.Jugador);
            }

            return t.Mio
                ? ($"LIDERAS: decide {Textos.Punto(t.Punto)}" + cola, ClaseDeIndicador.TeToca, t.Jugador)
                : ($"Decide el líder, {v.EtiquetaDe(t.Jugador)}: {Textos.Punto(t.Punto)}" + cola, ClaseDeIndicador.LeToca, t.Jugador);
        }

        // [M1] Mientras los juegos aplican una accion: la accion en llano (ya traducida al ordenarse), sin «Aplicando:» ni
        // el texto del cable.
        if (v.Aplicando.Length > 0) return (v.Aplicando, ClaseDeIndicador.Informacion, "");
        if (v.CargandoPartida)
            return (v.JuegoReal == EstadoDelJuego.CargandoPartida ? "Recibiendo la partida del anfitrión: tu juego la está cargando…" : "Recibiendo la partida del anfitrión…",
                ClaseDeIndicador.Esperando, "");
        if (v.EsperandoCargas.Count > 0)
            return ("Esperando a que carguen: " + string.Join(", ", v.EsperandoCargas.Select(v.NombreDe)), ClaseDeIndicador.Esperando, v.EsperandoCargas[0]);
        if (v.ExpedicionAbierta) return (v.JuegoReal == EstadoDelJuego.Ninguno ? "Expedición en marcha" : "En la mazmorra", ClaseDeIndicador.Informacion, "");
        if (v.MisionTerminada) return ($"Misión {v.Mision} terminada", ClaseDeIndicador.Informacion, "");
        var conectados = v.Jugadores.Count(j => j.Conectado);
        if (v.SoyAnfitrion && conectados <= 1 && v.JuegoReal != EstadoDelJuego.Ninguno)
            return ("Esperando a que se una alguien (pásale tu dirección)", ClaseDeIndicador.Esperando, "");
        return ($"En la sala: {conectados} jugador(es)", ClaseDeIndicador.Informacion, "");
    }

    private Jug Jugador(string id)
    {
        id = Id(id, "J-");
        if (!_jugadores.TryGetValue(id, out var j)) _jugadores[id] = j = new Jug { Id = id };
        return j;
    }

    private string Etiqueta(Jug j) => j.Nombre.Length > 0 ? $"{j.Nombre} ({j.Id})" : j.Id;

    private string NombreDe(string id) => _jugadores.TryGetValue(id, out var j) && j.Nombre.Length > 0 ? j.Nombre : id.Length == 0 ? "nadie" : id;

    private void Avisar(string nivel, string texto)
    {
        _avisos.Add(new AvisoDeSala(_reloj(), nivel, texto));
        if (_avisos.Count > MaxAvisos) _avisos.RemoveRange(0, _avisos.Count - MaxAvisos);
    }

    /// <summary>Una linea del PANEL DE ACTIVIDAD en lenguaje llano (<paramref name="jugador"/> = su color, o "").</summary>
    private void Actuar(ClaseDeActividad clase, string jugador, string texto)
    {
        _actividad.Add(new ActividadDeSala(_reloj(), Id(jugador, ""), texto, clase));
        if (_actividad.Count > MaxActividad) _actividad.RemoveRange(0, _actividad.Count - MaxActividad);
    }

    private string Etiqueta(string id) => _jugadores.TryGetValue(Id(id, "J-"), out var j) ? Etiqueta(j) : NombreDe(id);

    /// <summary>Como <see cref="VistaDeLaSala.NombreLlanoDeHeroe"/>, pero sobre los heroes que ya conoce el reductor (no
    /// depende de una vista recalculada): <c>H7</c> -> «Dismas» o «Héroe 7».</summary>
    private string NombreDeHeroeLocal(string actor)
    {
        if (actor.Length > 1 && actor[0] is 'H' or 'h' && int.TryParse(actor.AsSpan(1), out var id))
        {
            var h = _heroes.FirstOrDefault(x => x.Id == id);
            return h is { Nombre.Length: > 0 } ? h.Nombre : $"Héroe {id}";
        }

        return "un héroe";
    }

    /// <summary>[M1] Lo que sabe el reductor para contar una accion con nombres del mundo real.</summary>
    private ContextoDeAccion Contexto() => new()
    {
        Heroe = NombreDeHeroeLocal,
        ClaseDeHeroe = id => _heroes.FirstOrDefault(h => h.Id == id) is { Clase.Length: > 0 } h ? h.Clase : null,
        ClaseDeMonstruo = guid => _enemigos.GetValueOrDefault(guid),
        Sala = sala => _salas.TryGetValue(sala, out var d) ? d : null,
        Nombres = Nombres,
    };

    /// <summary><c>J1</c> tal cual; <c>J-</c>, vacio o <c>Ninguno</c> = <paramref name="siNada"/>.</summary>
    private static string Id(string texto, string siNada) => texto is "" or "J-" or "Ninguno" or "J0" ? siNada : texto;

    /// <summary><c>H1=J1 H2=J1 H7=J2</c> -> {1: J1, 2: J1, 7: J2}.</summary>
    internal static Dictionary<int, string> LeerReparto(string texto)
    {
        var r = new Dictionary<int, string>();
        foreach (var trozo in texto.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var p = trozo.Split('=');
            if (p.Length == 2 && p[0].Length > 1 && p[0][0] == 'H' && int.TryParse(p[0].AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out var h)) r[h] = p[1];
        }

        return r;
    }

    private static int CompararJugadores(string a, string b)
    {
        static int Numero(string s) => s.Length > 1 && int.TryParse(s.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : int.MaxValue;
        var c = Numero(a).CompareTo(Numero(b));
        return c != 0 ? c : string.CompareOrdinal(a, b);
    }
}
