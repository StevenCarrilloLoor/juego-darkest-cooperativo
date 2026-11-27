namespace DDCoop.App.Logica;

/// <summary>En que punto esta la App con su demonio.</summary>
public enum FaseDeSala
{
    /// <summary>No hay demonio en marcha.</summary>
    SinDemonio,

    /// <summary>Demonio lanzado; aun no ha dicho nada de la sesion.</summary>
    Arrancando,

    /// <summary>Buscando al anfitrion o saludandolo.</summary>
    Buscando,

    /// <summary>Dentro de la partida (como anfitrion o admitido).</summary>
    EnSala,

    /// <summary>El anfitrion no nos admite (el motivo esta en <see cref="VistaDeLaSala.Rechazo"/>).</summary>
    Rechazado,

    /// <summary>El demonio ha terminado.</summary>
    Terminado,
}

/// <summary>[H5b] En que punto esta EL JUEGO REAL de esta App (lo cuentan las lineas JUEGO_* de su demonio).</summary>
public enum EstadoDelJuego
{
    /// <summary>Esta sala no lleva juego real (o aun no ha dicho nada).</summary>
    Ninguno,

    /// <summary>El demonio esta abriendo el juego y metiendo el mod dentro (de JUEGO_LANZANDO a JUEGO_LANZADO).</summary>
    Abriendo,

    /// <summary>El juego esta abierto, en su menu.</summary>
    EnMenu,

    /// <summary>El juego esta cambiando de partida: sale, se instala la del anfitrion y vuelve a entrar.</summary>
    CargandoPartida,

    /// <summary>El juego esta dentro de la campana (pueblo o mazmorra).</summary>
    Dentro,

    /// <summary>El juego se ha cerrado (al salir de la partida).</summary>
    Cerrado,

    /// <summary>No se pudo abrir el juego (el porque, en <see cref="VistaDeLaSala.ProblemaDelJuego"/>).</summary>
    NoSePudo,
}

/// <summary>Que dice el indicador de turno (la superposicion y la pestana Expedicion lo pintan con su color).</summary>
public enum ClaseDeIndicador
{
    Nada,
    TeToca,
    LeToca,
    Esperando,
    Problema,
    Informacion,
}

/// <summary>Que clase de cosa es una entrada del PANEL DE ACTIVIDAD (para su icono y su color).</summary>
public enum ClaseDeActividad
{
    /// <summary>Alguien entra o sale de la partida.</summary>
    Union,

    /// <summary>Un jugador confirmo una accion de un heroe suyo (combate o campamento).</summary>
    Accion,

    /// <summary>El lider dio una orden de mazmorra para todo el grupo.</summary>
    Mazmorra,

    /// <summary>Recibir o repartir la partida: quien esta cargando.</summary>
    Carga,

    /// <summary>Cambios de la expedicion: empezar, terminar, testigo de lider.</summary>
    Sistema,

    /// <summary>Algo que fue mal: desincronizacion, reparacion, expedicion detenida.</summary>
    Problema,
}

/// <summary>
/// UNA LINEA DEL PANEL DE ACTIVIDAD EN VIVO, en lenguaje llano. Sale de las lineas EVT del demonio
/// (<see cref="EstadoDeLaSala"/>). <see cref="Jugador"/> es a quien pertenece (su color), o "" si es del grupo o
/// del sistema. No lleva identificadores crudos: los heroes salen con su nombre y los jugadores con su nombre y su
/// etiqueta fija (J1..J4).
/// </summary>
public sealed record ActividadDeSala(DateTimeOffset Hora, string Jugador, string Texto, ClaseDeActividad Clase);

public sealed record JugadorEnSala(string Id, string Nombre, bool Conectado, string Donde, bool? ParidadOk, int? RttMs, bool EsYo, bool EsGuardian)
{
    /// <summary><c>Ana (J1)</c>, o el id si no se sabe el nombre.</summary>
    public string Etiqueta => Nombre.Length > 0 ? $"{Nombre} ({Id})" : Id;
}

/// <summary>Una diferencia de paridad dicha para una persona: que es, el detalle del demonio y como arreglarla.</summary>
public sealed record DiferenciaLegible(string Gravedad, string Clase, string Remedio, string Texto)
{
    public bool Bloquea => Gravedad == nameof(GravedadDiferencia.Bloquea);
    public string QueEs => Textos.QueEs(Clase);
    public string ComoArreglarlo => Textos.ComoArreglarlo(Remedio);
}

public sealed record VeredictoLegible(bool? Ok, string HuellaEsperada, string HuellaObtenida, int Omitidas, IReadOnlyList<DiferenciaLegible> Diferencias)
{
    public int Bloqueantes => Diferencias.Count(d => d.Bloquea);

    /// <summary>La frase grande de la pestana Paridad.</summary>
    public string Resumen => Ok switch
    {
        true when Diferencias.Count == 0 => "COMPATIBLE: los juegos coinciden en lo que importa.",
        true => $"COMPATIBLE, con {Diferencias.Count} aviso(s) que no impiden jugar.",
        false => $"NO COMPATIBLE: {Bloqueantes} diferencia(s) impiden entrar" + (Omitidas > 0 ? $" (y {Omitidas} más sin listar)." : "."),
        null => "Sin comprobar todavía.",
    };
}

/// <summary>El turno que hay concedido ahora mismo: de un HEROE (lo decide su dueno) o del LIDER (una orden de
/// mazmorra).</summary>
public sealed record TurnoEnCurso(bool DeLider, int Numero, string Actor, string Jugador, string Punto, long Seq, bool Mio);

public sealed record PausaDeJugador(string Jugador, string Motivo, int PlazoSegundos, string Detalle);

public sealed record AvisoDeSala(DateTimeOffset Hora, string Nivel, string Texto)
{
    public const string Info = "info";
    public const string Aviso = "aviso";
    public const string Error = "error";
}

/// <summary>Un heroe que la App conoce (de la linea HEROES del juego real o de JUEGO_DOBLE del de mentira).</summary>
public sealed record HeroeConocido(int Id, string Nombre, string Clase, int Rango)
{
    public string Etiqueta => Nombre.Length > 0 ? Nombre : $"Héroe {Id}";
}

/// <summary>
/// FOTO INMUTABLE de lo que la App sabe de la sala, la paridad, la partida y la expedicion, construida por
/// <see cref="EstadoDeLaSala"/> a partir de las lineas EVT. La ventana solo pinta esto; las pruebas lo comprueban.
/// </summary>
public sealed record VistaDeLaSala
{
    public FaseDeSala Fase { get; init; }

    /// <summary><c>anfitrion</c> o <c>unirse</c> (de la linea INICIADO).</summary>
    public string Modo { get; init; } = "";

    public string NombrePropio { get; init; } = "";
    public string Yo { get; init; } = "";
    public string Guardian { get; init; } = "";
    public string Partida { get; init; } = "";
    public string Termino { get; init; } = "";
    public string EstadoDeSesion { get; init; } = "";

    /// <summary>Donde escucha el anfitrion (<c>ip:puerto</c>), si este es el anfitrion.</summary>
    public string Escuchando { get; init; } = "";

    /// <summary>Huella del manifiesto de paridad propio.</summary>
    public string HuellaPropia { get; init; } = "";

    public string RegistroDelDemonio { get; init; } = "";
    public IReadOnlyList<JugadorEnSala> Jugadores { get; init; } = [];
    public VeredictoLegible Paridad { get; init; } = new(null, "", "", 0, []);

    /// <summary>Motivo y detalle del rechazo del anfitrion (vacio si no hubo).</summary>
    public string Rechazo { get; init; } = "";

    public string RechazoDetalle { get; init; } = "";

    // --- la partida compartida ---
    public int VersionDePartida { get; init; }
    public string PartidaInstalada { get; init; } = "";
    public bool CargandoPartida { get; init; }
    public IReadOnlyList<string> EsperandoCargas { get; init; } = [];

    // --- el juego ---
    public string Juego { get; init; } = "";
    public IReadOnlyList<HeroeConocido> Heroes { get; init; } = [];

    /// <summary>[H5b] Los heroes tienen el nombre y la clase que dice LA PARTIDA DEL JUEGO (linea HEROES), no ids.</summary>
    public bool HeroesDelJuego { get; init; }

    /// <summary>[H5b] Donde esta el juego real de esta App.</summary>
    public EstadoDelJuego JuegoReal { get; init; }

    /// <summary>[H5b] El proceso del juego real (para pegar la superposicion a su ventana); cambia si se reinicia.</summary>
    public int? PidDelJuego { get; init; }

    /// <summary>[H5b] Si no se pudo abrir el juego: que paso y que corregir, en lenguaje llano.</summary>
    public string ProblemaDelJuego { get; init; } = "";

    /// <summary>[H5b] El juego entra en la campana nada mas abrirse (anfitrion) o espera en el menu la partida del
    /// anfitrion (quien se une). Solo cambia lo que dice el indicador mientras se abre.</summary>
    public bool JuegoEntraAlAbrir { get; init; } = true;

    // --- la expedicion ---
    public bool ExpedicionAbierta { get; init; }
    public int Mision { get; init; }
    public string ModoDeExpedicion { get; init; } = "";
    public bool MisionTerminada { get; init; }

    /// <summary>El reparto CONFIRMADO en el registro ordenado: id de plantel -> jugador (<c>J1</c>).</summary>
    public IReadOnlyDictionary<int, string> Reparto { get; init; } = new Dictionary<int, string>();

    /// <summary>El token de lider (<c>J1</c>), o "" si no hay.</summary>
    public string Lider { get; init; } = "";

    public TurnoEnCurso? Turno { get; init; }
    public bool TurnoVencido { get; init; }
    public bool TurnoLento { get; init; }

    /// <summary>[M1] La accion que los juegos estan aplicando AHORA, ya en llano («Beto (J2): Norman usa Mano de luz…»);
    /// "" si ninguna. Es lo que dice el indicador mientras tanto.</summary>
    public string Aplicando { get; init; } = "";
    public bool Sincronizando { get; init; }
    public string DetalleDeSincronizacion { get; init; } = "";

    /// <summary>Por que se sincroniza (<c>Apertura</c>, <c>Reparacion</c>...; de la linea SINCRONIZANDO).</summary>
    public string MotivoDeSincronizacion { get; init; } = "";
    public IReadOnlyList<PausaDeJugador> Pausas { get; init; } = [];
    public int Commits { get; init; }

    /// <summary>[M1] La ultima accion ordenada, EN LLANO y con nombres del mundo real (la misma frase que la Actividad).</summary>
    public string UltimoCommit { get; init; } = "";
    public int Desincronizaciones { get; init; }
    public int Reparaciones { get; init; }
    public int CombatesTerminados { get; init; }
    public string Detenida { get; init; } = "";

    // --- avisos, actividad e indicador ---
    public IReadOnlyList<AvisoDeSala> Avisos { get; init; } = [];

    /// <summary>El PANEL DE ACTIVIDAD: lo que ha ido pasando, en lenguaje llano, lo ultimo al final. Lo pinta la
    /// pestana Actividad (y es lo que mira una persona que no sabe como funciona por dentro).</summary>
    public IReadOnlyList<ActividadDeSala> Actividad { get; init; } = [];

    public string Indicador { get; init; } = "Sin partida";
    public ClaseDeIndicador ClaseIndicador { get; init; }

    /// <summary>El jugador al que pertenece lo que dice el indicador (su color), o "".</summary>
    public string JugadorDelIndicador { get; init; } = "";

    public int Lineas { get; init; }
    public int? CodigoDeSalida { get; init; }

    public bool SoyAnfitrion => Modo == "anfitrion" || (Yo.Length > 0 && Yo == Guardian);

    public JugadorEnSala? Jugador(string id) => Jugadores.FirstOrDefault(j => j.Id == id);

    /// <summary>El nombre de un jugador (<c>Ana</c>), o su id si no se sabe.</summary>
    public string NombreDe(string id)
    {
        if (id.Length == 0 || id is "J-" or "J0" or "Ninguno") return "nadie";
        var j = Jugador(id);
        return j is { Nombre.Length: > 0 } ? j.Nombre : id;
    }

    /// <summary>El nombre de un jugador CON su etiqueta fija J1..J4 (<c>Ana (J1)</c>), que el dueno pidio ver en todas
    /// partes. Si no se sabe el nombre, solo la etiqueta; <c>nadie</c> si no hay jugador.</summary>
    public string EtiquetaDe(string id)
    {
        if (id.Length == 0 || id is "J-" or "J0" or "Ninguno") return "nadie";
        return Jugador(id)?.Etiqueta ?? id;
    }

    /// <summary>El nombre de un heroe por su actor (<c>H7</c>): su nombre del juego con la etiqueta (<c>Dismas (H7)</c>)
    /// o, si aun no se sabe (p. ej. el juego de mentira), <c>Héroe 7</c> en vez del identificador crudo.</summary>
    public string NombreDeHeroe(string actor)
    {
        if (actor.Length > 1 && actor[0] is 'H' or 'h' && int.TryParse(actor.AsSpan(1), out var id))
        {
            var h = Heroes.FirstOrDefault(x => x.Id == id);
            return h is { Nombre.Length: > 0 } ? $"{h.Nombre} (H{id})" : $"Héroe {id}";
        }

        return actor;
    }

    /// <summary>[M1] El nombre de un heroe para una FRASE (indicador, superposicion, actividad): solo su nombre del juego
    /// (<c>Dismas</c>), sin el id; <c>Héroe 7</c> si aun no se sabe (el juego de mentira no tiene nombres).</summary>
    public string NombreLlanoDeHeroe(string actor)
    {
        if (actor.Length > 1 && actor[0] is 'H' or 'h' && int.TryParse(actor.AsSpan(1), out var id))
        {
            var h = Heroes.FirstOrDefault(x => x.Id == id);
            return h is { Nombre.Length: > 0 } ? h.Nombre : $"Héroe {id}";
        }

        return "un héroe";
    }

    /// <summary>Lo que hace AHORA MISMO un jugador, en lenguaje llano, para el panel de actividad (su turno, si esta
    /// cargando, donde esta). No inventa nada: solo mira la vista.</summary>
    public string QueHace(JugadorEnSala j)
    {
        if (!j.Conectado) return "desconectado";
        if (Pausas.FirstOrDefault(p => p.Jugador == j.Id) is { } pausa) return Textos.Pausa(pausa.Motivo);
        if (CargandoPartida && j.EsYo) return "recibiendo la partida";
        if (EsperandoCargas.Contains(j.Id)) return "cargando la partida";
        if (Turno is { } t && t.Jugador == j.Id)
            return t.DeLider ? $"decidiendo como líder: {Textos.Punto(t.Punto)}" : $"decidiendo el turno de {NombreLlanoDeHeroe(t.Actor)}";
        if (j.Donde.Length > 0) return Textos.DondeEsta(j.Donde);
        return "en la partida";
    }

    public static VistaDeLaSala Inicial { get; } = new();
}
