using System.Text;

namespace DDCoop.Nucleo.Dobles;

/// <summary>
/// Mensajeria por jugador de mentira: N jugadores ya "admitidos" en estrella alrededor de un Guardian, sin
/// sesion ni transporte debajo. Para probar Reservas y Blobs de punta a punta (cliente y Guardian) sin depender
/// de DDCoop.Sesion. Cada mensaje se codifica y se decodifica (si no se puede codificar, la prueba revienta) y se
/// entrega en la siguiente vuelta del bucle. Aplica las mismas reglas que la sesion real: solo entre vecinos de
/// la estrella, bucle local en el Guardian y <c>Difundir</c> solo para el Guardian.
/// </summary>
public sealed class EstrellaEnMemoria
{
    private readonly IBucle _bucle;
    private readonly RegistroDeMensajes _registro;
    private readonly Dictionary<IdJugador, NodoDeEstrella> _nodos = new();

    public EstrellaEnMemoria(IBucle bucle, IdJugador guardian, RegistroDeMensajes? registro = null)
    {
        _bucle = bucle;
        _registro = registro ?? RegistroDeMensajes.Predeterminado;
        Guardian = guardian;
    }

    public IdJugador Guardian { get; private set; }
    public Termino Termino { get; private set; } = new(1);

    /// <summary>Todo lo encaminado, en orden: (de, a, mensaje ya decodificado).</summary>
    public List<(IdJugador De, IdJugador A, IMensaje Mensaje)> Historial { get; } = new();

    public IReadOnlyCollection<NodoDeEstrella> Nodos => _nodos.Values;

    /// <summary>Anade un jugador (ya admitido y conectado) y devuelve su mensajeria.</summary>
    public NodoDeEstrella Unir(IdJugador jugador)
    {
        var nodo = new NodoDeEstrella(this, jugador);
        if (!_nodos.TryAdd(jugador, nodo)) throw new InvalidOperationException($"{jugador} ya esta en la estrella.");
        return nodo;
    }

    /// <summary>Cambia quien es el Guardian y sube el termino (los nodos lo ven al preguntar).</summary>
    public void CambiarGuardian(IdJugador nuevo)
    {
        Guardian = nuevo;
        Termino = Termino.Siguiente;
    }

    internal IEnumerable<NodoDeEstrella> Otros(IdJugador yo) => _nodos.Values.Where(n => n.Yo != yo);

    internal bool Encaminar(NodoDeEstrella origen, IdJugador a, IMensaje mensaje)
    {
        if (!origen.Conectado) return false;
        if (!_nodos.TryGetValue(a, out var destino) || !destino.Conectado) return false;
        if (origen.Yo != a && origen.Yo != Guardian && a != Guardian) return false; // no son vecinos

        ResultadoDecodificacion r;
        try
        {
            r = _registro.Decodificar(_registro.Entramar(mensaje, 1));
        }
        catch (ProtocoloException ex)
        {
            throw new InvalidOperationException($"{mensaje.Info.Nombre} no se puede codificar: {ex.Message}", ex);
        }

        if (!r.Ok) throw new InvalidOperationException($"{mensaje.Info.Nombre} no sobrevive a la ida y vuelta: {r.Error}");
        var copia = r.Mensaje!;
        var de = origen.Yo;
        Historial.Add((de, a, copia));
        _bucle.Encolar(() => destino.Entregar(de, copia));
        return true;
    }
}

/// <summary>La <see cref="IMensajeria"/> de un jugador de la <see cref="EstrellaEnMemoria"/>.</summary>
public sealed class NodoDeEstrella : IMensajeria
{
    private readonly EstrellaEnMemoria _estrella;
    private readonly Dictionary<TipoMensaje, IManejadorDeMensajes> _manejadores = new();

    internal NodoDeEstrella(EstrellaEnMemoria estrella, IdJugador yo)
    {
        _estrella = estrella;
        Yo = yo;
    }

    public IdJugador Yo { get; }
    public IdJugador Guardian => _estrella.Guardian;
    public bool SoyGuardian => Yo == _estrella.Guardian;
    public Termino Termino => _estrella.Termino;

    /// <summary>False = este jugador esta caido: ni manda ni recibe.</summary>
    public bool Conectado { get; set; } = true;

    /// <summary>Mensajes que llegaron sin que hubiera manejador para su tipo.</summary>
    public List<(IdJugador Origen, IMensaje Mensaje)> SinManejador { get; } = new();

    /// <summary>Todo lo que ha llegado a este nodo, con o sin manejador.</summary>
    public List<(IdJugador Origen, IMensaje Mensaje)> Recibidos { get; } = new();

    public bool EnviarAlGuardian(IMensaje mensaje) => _estrella.Encaminar(this, _estrella.Guardian, mensaje);
    public bool EnviarA(IdJugador destino, IMensaje mensaje) => _estrella.Encaminar(this, destino, mensaje);

    public int Difundir(IMensaje mensaje, IdJugador excepto = default)
    {
        if (!SoyGuardian) throw new InvalidOperationException("Solo el Guardian difunde.");
        var n = 0;
        foreach (var otro in _estrella.Otros(Yo).ToArray())
            if (otro.Yo != excepto && _estrella.Encaminar(this, otro.Yo, mensaje))
                n++;
        return n;
    }

    public void Registrar(IManejadorDeMensajes manejador)
    {
        foreach (var tipo in manejador.TiposAtendidos)
            if (!_manejadores.TryAdd(tipo, manejador))
                throw new InvalidOperationException($"El tipo {tipo} ya tiene manejador.");
    }

    internal void Entregar(IdJugador de, IMensaje mensaje)
    {
        if (!Conectado) return;
        Recibidos.Add((de, mensaje));
        if (_manejadores.TryGetValue(mensaje.Info.Tipo, out var manejador)) manejador.Atender(de, mensaje);
        else SinManejador.Add((de, mensaje));
    }
}

/// <summary>
/// Diario en memoria: el mismo contrato que el durable, sin disco. Sirve para probar una maquina de estados
/// (el libro de reservas) sola: <c>Proponer</c> aplica en el acto; <see cref="Recuperar"/> simula un reinicio
/// (restaura la instantanea y reaplica); <see cref="AlAnotar"/> + <see cref="AplicarReplica"/> montan un seguidor
/// (<c>guardian.AlAnotar += e => seguidor.AplicarReplica(e);</c>).
/// </summary>
public sealed class DiarioEnMemoria(IReloj reloj) : IDiarioReplicado
{
    private readonly List<EntradaDiario> _entradas = new();
    private readonly Dictionary<byte, IMaquinaDeEstados> _maquinas = new();
    private readonly Dictionary<byte, byte[]> _instantanea = new();
    private ulong _indiceInstantanea;
    private Termino _terminoInstantanea = Termino.Cero;

    /// <summary>Termino con el que se anotan las entradas nuevas.</summary>
    public Termino Termino { get; set; } = new(1);

    public bool PuedeProponer { get; set; } = true;
    public ulong UltimoIndice => _indiceInstantanea + (ulong)_entradas.Count;
    public Termino TerminoUltimaEntrada => _entradas.Count > 0 ? _entradas[^1].Termino : _terminoInstantanea;

    /// <summary>Se dispara tras anotar y aplicar cada entrada propuesta (lo que el durable mandaria a los seguidores).</summary>
    public event Action<EntradaDiario>? AlAnotar;

    public void Registrar(IMaquinaDeEstados maquina)
    {
        if (!_maquinas.TryAdd(maquina.IdMaquina, maquina))
            throw new InvalidOperationException($"La maquina 0x{maquina.IdMaquina:X2} ya esta registrada.");
    }

    public ResultadoRecuperacion Recuperar()
    {
        foreach (var (id, maquina) in _maquinas)
        {
            if (_instantanea.TryGetValue(id, out var datos)) maquina.RestaurarInstantanea(datos);
            else maquina.RestaurarInstantanea(ReadOnlySpan<byte>.Empty);
        }

        foreach (var entrada in _entradas) Aplicar(entrada);
        return new ResultadoRecuperacion(_indiceInstantanea, UltimoIndice, TerminoUltimaEntrada, _entradas.Count, false, "en memoria");
    }

    public ulong Proponer(TipoEntradaDiario tipo, ReadOnlySpan<byte> datos)
    {
        if (!PuedeProponer) throw new InvalidOperationException("Solo el Guardian propone entradas al diario.");
        var entrada = new EntradaDiario(UltimoIndice + 1, Termino, tipo, reloj.AhoraUtc.ToUnixTimeMilliseconds(), datos.ToArray());
        _entradas.Add(entrada);
        Aplicar(entrada);
        AlAnotar?.Invoke(entrada);
        return entrada.Indice;
    }

    public void FijarPapel(bool puedeProponer, Termino termino)
    {
        PuedeProponer = puedeProponer;
        Termino = termino;
    }

    /// <summary>Camino del seguidor: anota y aplica una entrada que viene del Guardian. False si no es la siguiente.</summary>
    public bool AplicarReplica(EntradaDiario entrada)
    {
        if (entrada.Indice != UltimoIndice + 1) return false;
        var copia = entrada with { Datos = entrada.Datos.ToArray() };
        _entradas.Add(copia);
        Aplicar(copia);
        return true;
    }

    public Termino? TerminoDe(ulong indice)
    {
        if (indice <= _indiceInstantanea || indice > UltimoIndice) return null;
        return _entradas[(int)(indice - _indiceInstantanea - 1)].Termino;
    }

    public byte[] EmpaquetarInstantanea() =>
        InstantaneaDeMaquinas.Empaquetar(_maquinas.Select(m => new KeyValuePair<byte, byte[]>(m.Key, m.Value.TomarInstantanea())));

    public void AdoptarInstantanea(ulong indice, Termino termino, ReadOnlySpan<byte> datos)
    {
        var secciones = InstantaneaDeMaquinas.Desempaquetar(datos);
        _instantanea.Clear();
        foreach (var (id, seccion) in secciones) _instantanea[id] = seccion;
        _entradas.Clear();
        _indiceInstantanea = indice;
        _terminoInstantanea = termino;
        Recuperar();
    }

    public IReadOnlyList<EntradaDiario> Leer(ulong desdeIndice, int maximo)
    {
        if (desdeIndice <= _indiceInstantanea || desdeIndice > UltimoIndice || maximo <= 0) return [];
        var primero = (int)(desdeIndice - _indiceInstantanea - 1);
        return _entradas.Skip(primero).Take(maximo).ToArray();
    }

    public void Compactar()
    {
        foreach (var (id, maquina) in _maquinas) _instantanea[id] = maquina.TomarInstantanea();
        _terminoInstantanea = TerminoUltimaEntrada;
        _indiceInstantanea = UltimoIndice;
        _entradas.Clear();
    }

    private void Aplicar(EntradaDiario entrada)
    {
        if (!_maquinas.TryGetValue(entrada.Tipo.Maquina, out var maquina))
            throw new InvalidOperationException($"Nadie atiende las entradas de tipo {entrada.Tipo}.");
        maquina.Aplicar(entrada);
    }
}

/// <summary>[E3a] Fallos que la prueba puede provocar en la SIGUIENTE accion que se le mande aplicar al doble.</summary>
public enum FalloDeAplicacion : byte
{
    Ninguno = 0,

    /// <summary>ACCION PERDIDA: dice que la aplico y no hace nada (el juego se queda donde estaba: no hay punto nuevo).</summary>
    Perder = 1,

    /// <summary>Dice que NO la aplico (como cuando el registro del juego no confirma la habilidad).</summary>
    NoAplicar = 2,

    /// <summary>APLICAR MAL: hace OTRA cosa (pasa en vez de usar la habilidad; golpea en vez de pasar o mover).</summary>
    AplicarMal = 3,
}

/// <summary>
/// Doble de <see cref="IJuego"/>: un "juego" que solo es un puñado de variables. La prueba lo conecta, le cambia
/// la pantalla, le hace capturar acciones y mira lo que el demonio le mando aplicar. El conjunto de azar avanza
/// con una regla trivial (<see cref="Avance"/>) que NO es la del juego: solo sirve para que cambie.
/// [E2] Apunta EN ORDEN lo que se le pide (<see cref="Llamadas"/>) para poder comprobar el orden del trasplante,
/// y cada operacion se puede dejar a medias (<see cref="Pausa"/>) para probar plazos.
/// [E3a] Ademas puede llevar dentro una MAZMORRA SIMULADA determinista (<see cref="MazmorraSimulada"/>:
/// <see cref="EmpezarMazmorra"/>, <see cref="EmpezarCombate"/>): entonces se para en PUNTOS y los anuncia, guarda su
/// «partida» en la carpeta de perfil en cada punto (un fichero mas, que viaja con el trasplante) y la carga al
/// cargar el perfil, respeta el modo de captura, y deja provocar fallos: <see cref="FalloSiguiente"/>,
/// <see cref="DerivarTrasSellar"/>, <see cref="Derivar"/>, <see cref="DerivaDeGuidAlCargar"/>,
/// <see cref="SimularPausa"/>. Sin mazmorra se comporta como antes. No es seguro entre hilos: todo desde el bucle.
/// </summary>
public sealed class JuegoDoble : IJuego
{
    public EstadoJuego Estado { get; private set; } = EstadoJuego.SinJuego;

    /// <summary>Los generadores actuales del "juego". Con mazmorra, <c>battle</c> es el de su partida.</summary>
    public ConjuntoDeAzar Azar { get; set; } = ConjuntoDeAzar.De((ConjuntoDeAzar.Nombres.Anonimo, 1), (ConjuntoDeAzar.Nombres.Rules, 1));

    /// <summary>Como cambia el conjunto al aplicar una accion SIN mazmorra. Por defecto suma 1 a <c>rules</c>.</summary>
    public Func<AccionIncursion, ConjuntoDeAzar, ConjuntoDeAzar> Avance { get; set; } =
        static (_, c) => new ConjuntoDeAzar(c.Esquema, c.Generadores.Select(g =>
            g.Nombre == ConjuntoDeAzar.Nombres.Rules ? g with { Estado = unchecked(g.Estado + 1) } : g));

    /// <summary>Si no es null, TODA operacion falla con ese codigo (para probar los caminos de error).</summary>
    public CodigoErrorJuego? FalloForzado { get; set; }

    /// <summary>Si no es null, se le pregunta antes de cada operacion (por su nombre de <see cref="Llamadas"/>,
    /// sin argumentos): si devuelve una tarea, la operacion no sigue hasta que termine. Para probar plazos.</summary>
    public Func<string, Task?>? Pausa { get; set; }

    /// <summary>Lo que se le ha pedido, en orden: <c>guardar</c>, <c>bloquear</c>, <c>desbloquear</c>,
    /// <c>soltar-perfil</c>, <c>cargar</c>, <c>sellar</c>, <c>aplicar</c>, y [E3a] <c>captura-libre</c>,
    /// <c>captura-retenida</c>, <c>captura</c> (las lecturas no se apuntan).</summary>
    public List<string> Llamadas { get; } = new();

    public List<AccionIncursion> Aplicadas { get; } = new();
    public List<ConjuntoDeAzar> Sellados { get; } = new();
    public List<string> PerfilesCargados { get; } = new();
    public int GuardadosForzados { get; private set; }
    public int PerfilesSoltados { get; private set; }
    public bool EntradaBloqueada { get; private set; }
    public string MotivoDeBloqueo { get; private set; } = "";

    public event Action<EstadoJuego>? AlCambiarEstado;
    public event Action<AccionCapturada>? AlCapturarAccion;
    public event Action<PuntoDeExpedicion>? AlLlegarAPunto;
    public event Action<PausaDeJuego>? AlCambiarPausa;

    // --- [E3a] La expedicion simulada ---

    private static int _dobles;

    /// <summary>Distinto en cada doble: de aqui salen los generadores que NO van en la partida al cargarla.</summary>
    private readonly uint _sal = unchecked((uint)Interlocked.Increment(ref _dobles) * 2654435761u);
    private List<string> _tramo = new();
    private PuntoDeExpedicion? _punto;
    private ulong _numeroDePunto;

    /// <summary>La mazmorra que hay «dentro del juego», o null (menu, pueblo, o un doble sin simulacion).</summary>
    public MazmorraSimulada? Mazmorra { get; private set; }

    /// <summary>El punto en que esta parado (null fuera de la mazmorra), con los generadores de AHORA. Acabado un
    /// combate, donde esta parado es en REPOSO (<c>FinDeCombate</c> solo se anuncia: es el final de un tramo).</summary>
    public PuntoDeExpedicion? PuntoActual => _punto is null
        ? null
        : _punto with { Azar = Azar, Clase = _punto.Clase == ClaseDePunto.FinDeCombate ? ClaseDePunto.Reposo : _punto.Clase };

    /// <summary>Como esta la captura (<see cref="FijarCapturaAsync"/>).</summary>
    public CapturaDeTurno Captura { get; private set; } = CapturaDeTurno.Libre;

    /// <summary>Lo que el jugador local confirmo sin que fuera su turno: retenido, no paso nada.</summary>
    public List<AccionIncursion> Retenidas { get; } = new();

    /// <summary>Fallo provocado para la SIGUIENTE accion que se aplique (vuelve solo a <c>Ninguno</c>).</summary>
    public FalloDeAplicacion FalloSiguiente { get; set; }

    /// <summary>Si no es null: en la siguiente accion, DESPUES de sellar y antes de aplicar, ese generador da un
    /// paso de mas (una tirada que en los demas juegos no hubo). Vuelve solo a null.</summary>
    public string? DerivarTrasSellar { get; set; }

    /// <summary>Cuanto sube el contador de guid cada vez que este juego CARGA una partida (en el juego real, 2
    /// [MEDIDO en la verificacion V2 de E2]). 0 = cargar no cambia nada.</summary>
    public int DerivaDeGuidAlCargar { get; set; }

    /// <summary>Pone el juego en una pantalla (conectado) y avisa.</summary>
    public void Poner(PantallaJuego pantalla, string carpetaPerfil = "", bool enIncursion = false)
    {
        var conectado = pantalla != PantallaJuego.SinJuego;
        Estado = new EstadoJuego(conectado, pantalla, carpetaPerfil, enIncursion, Estado.Pulso + 1);
        AlCambiarEstado?.Invoke(Estado);
    }

    /// <summary>
    /// El jugador local "decide" una accion (lo que CONFIRMA). Segun la captura: <c>Libre</c> = se entrega capturada
    /// (como antes de E3a: el doble nunca la ejecuta solo); <c>Retenida</c> = se retiene y no pasa nada;
    /// <c>Captura</c> = se entrega si es del heroe esperado (y la captura vuelve a <c>Retenida</c>), y si no se retiene.
    /// </summary>
    public void SimularAccionLocal(AccionIncursion accion)
    {
        switch (Captura.Modo)
        {
            case ModoDeCaptura.Libre:
                AlCapturarAccion?.Invoke(new AccionCapturada(accion, Azar, Estado.Pulso));
                break;
            case ModoDeCaptura.Captura when accion.Actor == Captura.Actor:
                var turno = Captura.Turno;
                Captura = CapturaDeTurno.Retenida("intencion entregada");
                AlCapturarAccion?.Invoke(new AccionCapturada(accion, Azar, Estado.Pulso) { Turno = turno });
                break;
            default:
                Retenidas.Add(accion);
                break;
        }
    }

    /// <summary>[E3a] Entra en una mazmorra simulada con esos heroes (ids de plantel) y se queda en reposo en la
    /// sala de entrada. Guarda la «partida» en <paramref name="carpetaPerfil"/> y anuncia el punto.</summary>
    public void EmpezarMazmorra(string carpetaPerfil, params int[] heroes)
    {
        Mazmorra = MazmorraSimulada.Nueva(heroes);
        _tramo = new List<string> { $"zona {Mazmorra.Zona}" };
        Estado = new EstadoJuego(true, PantallaJuego.Mazmorra, carpetaPerfil, true, Estado.Pulso + 1);
        AlCambiarEstado?.Invoke(Estado);
        Anunciar(ClaseDePunto.Reposo, 0);
    }

    /// <summary>[E3a] El grupo entra en una sala con <paramref name="monstruos"/> monstruos: el combate corre solo
    /// (ronda, turnos de monstruo) hasta el primer turno de heroe, y se anuncia ese punto.</summary>
    public void EmpezarCombate(int monstruos = 2)
    {
        var mazmorra = Mazmorra ?? throw new InvalidOperationException("El doble no esta en una mazmorra simulada (EmpezarMazmorra).");
        _tramo.Add("zona sala");
        mazmorra.EmpezarCombate(monstruos, Generador(ConjuntoDeAzar.Nombres.Rules), _tramo);
        AvanzarYAnunciar();
    }

    /// <summary>[E3a/H4a] El jugador local decide por el heroe al que le toca: en COMBATE, la habilidad de la ranura
    /// 1 sobre el monstruo vivo de rango mas bajo; en el CAMPAMENTO, una habilidad de campamento sobre si mismo. Pasa
    /// por la captura, como si pulsara. Devuelve la accion, o null si su juego no esta parado en el turno de un heroe
    /// (de combate o de campamento).</summary>
    public AccionIncursion? JugarTurnoLocal()
    {
        if (Mazmorra is not { } m || _punto is not { Actor: { } actor }) return null;
        AccionIncursion accion;
        if (_punto.Clase == ClaseDePunto.TurnoDeHeroe && m.MonstruosVivos.FirstOrDefault() is { } objetivo)
            accion = AccionIncursion.DeHabilidad(actor, 1, "golpe", RefActor.DeMonstruo(objetivo.Guid, (byte)objetivo.Rango));
        else if (_punto.Clase == ClaseDePunto.TurnoDeCampamento)
            accion = AccionIncursion.DeHabilidadDeCampamento(actor, "vendar", RefActor.DeHeroe(actor));
        else
            return null;
        SimularAccionLocal(accion);
        return accion;
    }

    /// <summary>[H4a] El LIDER local «pulsa» una orden de mazmorra (elegir sala, abrir una curiosidad, acampar...):
    /// pasa por la captura de lider (<see cref="CapturaDeTurno.Actor"/> null) igual que una accion de combate pasa por
    /// la suya. Devuelve la orden, o null si su juego no esta esperando una decision del lider.</summary>
    public AccionIncursion? JugarOrdenDeLider(AccionIncursion orden)
    {
        if (Mazmorra is null || Captura is not { Modo: ModoDeCaptura.Captura, Actor: null }) return null;
        SimularAccionLocal(orden);
        return orden;
    }

    /// <summary>[E3a] Ese generador da un paso AHORA (una tirada de mas que nadie pidio). Antes de un commit lo
    /// corrige el sellado; despues, lo canta la barrera.</summary>
    public void Derivar(string nombre)
    {
        if (nombre == ConjuntoDeAzar.Nombres.Battle && Mazmorra is { } m) m.Battle = MazmorraSimulada.Paso(m.Battle);
        else Fijar(nombre, MazmorraSimulada.Paso(Generador(nombre)));
        RefrescarAzar();
    }

    /// <summary>[E3a] El juego deja de poder seguir el paso (o vuelve a poder): dispara <see cref="AlCambiarPausa"/>.</summary>
    public void SimularPausa(bool enPausa, MotivoPausaDeJugador motivo, TimeSpan plazo, string detalle = "") =>
        AlCambiarPausa?.Invoke(new PausaDeJuego(enPausa, motivo, plazo, detalle));

    private uint Generador(string nombre) => Azar[nombre] ?? 1;

    private void Fijar(string nombre, uint valor) =>
        Azar = new ConjuntoDeAzar(Azar.Esquema, Azar.Generadores.Where(g => g.Nombre != nombre).Append(new EstadoDeGenerador(nombre, valor)));

    /// <summary>Con mazmorra, el <c>battle</c> del conjunto es el de su partida.</summary>
    private void RefrescarAzar()
    {
        if (Mazmorra is { } m) Fijar(ConjuntoDeAzar.Nombres.Battle, m.Battle);
    }

    private void AvanzarYAnunciar()
    {
        var mazmorra = Mazmorra!;
        var rules = Generador(ConjuntoDeAzar.Nombres.Rules);
        var clase = mazmorra.Avanzar(ref rules, _tramo, out var actor);
        Fijar(ConjuntoDeAzar.Nombres.Rules, rules);
        Anunciar(clase, actor);
    }

    /// <summary>El juego se para en un punto: guarda la partida, cierra el tramo y lo anuncia.</summary>
    private void Anunciar(ClaseDePunto clase, int actor)
    {
        var mazmorra = Mazmorra!;
        RefrescarAzar();
        GuardarPartida();
        var resumen = new ResumenDeTramo(ResumenDeTramo.EsquemaActual, _tramo);
        _tramo = new List<string>();
        var conActor = clase is ClaseDePunto.TurnoDeHeroe or ClaseDePunto.TurnoDeCampamento;
        _punto = new PuntoDeExpedicion(++_numeroDePunto, clase, conActor ? new UidHeroe(actor) : null, Azar, resumen, mazmorra.Huella())
        {
            Descripcion = clase == ClaseDePunto.TurnoDeHeroe ? $"combate {mazmorra.Combates} ronda {mazmorra.Ronda}, turno de H{actor}"
                : clase == ClaseDePunto.TurnoDeCampamento ? $"campamento, turno de H{actor}"
                : $"{clase} ({mazmorra.Describir()})",
        };
        var pantalla = mazmorra.EnCombate ? PantallaJuego.Combate : PantallaJuego.Mazmorra;
        if (Estado.Pantalla != pantalla || !Estado.EnIncursion)
        {
            Estado = Estado with { Pantalla = pantalla, EnIncursion = true, Pulso = Estado.Pulso + 1 };
            AlCambiarEstado?.Invoke(Estado);
        }

        AlLlegarAPunto?.Invoke(_punto);
    }

    private void GuardarPartida()
    {
        if (Mazmorra is null || Estado.CarpetaPerfil.Length == 0) return;
        Directory.CreateDirectory(Estado.CarpetaPerfil);
        File.WriteAllBytes(Path.Combine(Estado.CarpetaPerfil, MazmorraSimulada.NombreDeFichero), Mazmorra.Guardar());
    }

    private void Exigir()
    {
        if (FalloForzado is { } codigo) throw new JuegoException(codigo, "Fallo forzado por la prueba.");
        if (!Estado.Conectado) throw new JuegoException(CodigoErrorJuego.SinJuego, "No hay juego conectado.");
        if (Estado.EnCirco) throw new JuegoException(CodigoErrorJuego.EnCirco, "El jugador esta en el Circus: el cooperativo esta desactivado.");
    }

    private async Task<T> Hacer<T>(string nombre, Func<T> operacion, CancellationToken cancelacion)
    {
        Exigir();
        if (nombre.Length > 0) Llamadas.Add(nombre);
        if (Pausa?.Invoke(nombre) is { } pausa)
        {
            await pausa.WaitAsync(cancelacion);
            Exigir();
        }

        return operacion();
    }

    public Task<EstadoJuego> ConsultarEstadoAsync(CancellationToken cancelacion = default) => Task.FromResult(Estado);

    public Task<ConjuntoDeAzar> LeerAzarAsync(CancellationToken cancelacion = default) => Hacer("", () => Azar, cancelacion);

    public Task SellarAzarAsync(ConjuntoDeAzar azar, CancellationToken cancelacion = default) =>
        Hacer("sellar", () =>
        {
            if (azar.Esquema != ConjuntoDeAzar.EsquemaActual)
                throw new JuegoException(CodigoErrorJuego.NoAhora, $"Esquema de azar {azar.Esquema} desconocido.");
            Azar = azar;
            if (Mazmorra is { } m && azar[ConjuntoDeAzar.Nombres.Battle] is { } battle) m.Battle = battle;
            RefrescarAzar();
            Sellados.Add(azar);
            return true;
        }, cancelacion);

    public Task<ResultadoAplicacion> AplicarAccionAsync(AccionIncursion accion, CancellationToken cancelacion = default) =>
        Hacer("aplicar", () =>
        {
            Aplicadas.Add(accion);
            if (Mazmorra is not { } mazmorra)
            {
                Azar = Avance(accion, Azar);
                return new ResultadoAplicacion(true, Azar, "");
            }

            var fallo = FalloSiguiente;
            FalloSiguiente = FalloDeAplicacion.Ninguno;
            if (fallo == FalloDeAplicacion.NoAplicar) return new ResultadoAplicacion(false, ConjuntoDeAzar.Vacio, "fallo provocado: el juego no confirmo la accion");
            if (fallo == FalloDeAplicacion.Perder) return new ResultadoAplicacion(true, ConjuntoDeAzar.Vacio, ""); // se la traga
            if (DerivarTrasSellar is { } generador)
            {
                DerivarTrasSellar = null;
                Derivar(generador);
            }

            var real = accion;
            if (fallo == FalloDeAplicacion.AplicarMal && accion.Actor is { } actor)
            {
                real = accion.Tipo == TipoAccion.Habilidad || mazmorra.MonstruosVivos.FirstOrDefault() is not { } otro
                    ? AccionIncursion.DePasar(actor)
                    : AccionIncursion.DeHabilidad(actor, 1, "golpe", RefActor.DeMonstruo(otro.Guid, (byte)otro.Rango));
            }

            var rules = Generador(ConjuntoDeAzar.Nombres.Rules);
            var motivo = mazmorra.Aplicar(real, ref rules, _tramo);
            if (motivo is not null) return new ResultadoAplicacion(false, ConjuntoDeAzar.Vacio, motivo);
            Fijar(ConjuntoDeAzar.Nombres.Rules, rules);
            AvanzarYAnunciar();
            return new ResultadoAplicacion(true, Azar, "");
        }, cancelacion);

    /// <summary>El punto en que esta parado: el mismo numero que anuncio, pero con los generadores LEIDOS AHORA (tras
    /// cargar una partida el demonio los sella despues del anuncio).</summary>
    public Task<PuntoDeExpedicion?> ConsultarPuntoAsync(CancellationToken cancelacion = default) => Hacer("", () => PuntoActual, cancelacion);

    public Task FijarCapturaAsync(CapturaDeTurno captura, CancellationToken cancelacion = default) =>
        Hacer(captura.Modo switch { ModoDeCaptura.Libre => "captura-libre", ModoDeCaptura.Retenida => "captura-retenida", _ => "captura" }, () =>
        {
            Captura = captura;
            return true;
        }, cancelacion);

    /// <summary>Como el contrato: devuelve con la entrada RETENIDA.</summary>
    public Task<ResultadoGuardado> ForzarGuardadoAsync(CancellationToken cancelacion = default) =>
        Hacer("guardar", () =>
        {
            GuardadosForzados++;
            EntradaBloqueada = true;
            MotivoDeBloqueo = "guardando";
            GuardarPartida();
            return new ResultadoGuardado(Estado.CarpetaPerfil, [], 0) { Azar = Azar, Punto = _punto?.Descripcion ?? Estado.Pantalla.ToString() };
        }, cancelacion);

    /// <summary>El "juego" sale al menu (y de la mazmorra simulada, si estaba en una).</summary>
    public Task SoltarPerfilAsync(CancellationToken cancelacion = default) =>
        Hacer("soltar-perfil", () =>
        {
            PerfilesSoltados++;
            Mazmorra = null;
            _punto = null;
            _tramo = new List<string>();
            if (Estado.Pantalla != PantallaJuego.Menu) Poner(PantallaJuego.Menu, Estado.CarpetaPerfil);
            return true;
        }, cancelacion);

    /// <summary>Carga el perfil. [E3a] Si la carpeta trae una partida de mazmorra simulada, entra en ella donde
    /// quedo: sube su contador de cargas y el de guid (<see cref="DerivaDeGuidAlCargar"/>), deja <c>rules</c> y
    /// <c>presentacion</c> con valores PROPIOS de este juego (no van en la partida: hay que sellarlos) y anuncia el
    /// punto en que queda.</summary>
    public Task<ResultadoCarga> CargarPerfilAsync(string carpetaPerfil, CancellationToken cancelacion = default) =>
        Hacer("cargar", () =>
        {
            PerfilesCargados.Add(carpetaPerfil);
            var fichero = Path.Combine(carpetaPerfil, MazmorraSimulada.NombreDeFichero);
            if (!File.Exists(fichero))
            {
                Estado = Estado with { CarpetaPerfil = carpetaPerfil, Pulso = Estado.Pulso + 1 };
                AlCambiarEstado?.Invoke(Estado);
                return new ResultadoCarga(true, Estado, "");
            }

            var mazmorra = MazmorraSimulada.Cargar(File.ReadAllBytes(fichero));
            mazmorra.Cargas++;
            mazmorra.SiguienteGuid += DerivaDeGuidAlCargar;
            Mazmorra = mazmorra;
            _tramo = new List<string>();
            var propio = unchecked(_sal + (uint)(7919 * PerfilesCargados.Count));
            Fijar(ConjuntoDeAzar.Nombres.Rules, MazmorraSimulada.Paso(propio));
            Fijar(ConjuntoDeAzar.Nombres.Presentacion, MazmorraSimulada.Paso(propio + 1));
            Estado = new EstadoJuego(true, mazmorra.EnCombate ? PantallaJuego.Combate : PantallaJuego.Mazmorra, carpetaPerfil, true, Estado.Pulso + 1);
            AlCambiarEstado?.Invoke(Estado);
            // [H4a] Donde quedo el juego: combate, campamento, un evento de pasillo, reposo o pueblo (no solo Reposo).
            Anunciar(mazmorra.ClaseDePuntoActual, mazmorra.ActorActual);
            return new ResultadoCarga(true, Estado, _punto!.Descripcion);
        }, cancelacion);

    public Task FijarBloqueoDeEntradaAsync(bool bloqueada, string motivo, CancellationToken cancelacion = default) =>
        Hacer(bloqueada ? "bloquear" : "desbloquear", () =>
        {
            EntradaBloqueada = bloqueada;
            MotivoDeBloqueo = motivo;
            return true;
        }, cancelacion);
}

/// <summary>
/// Doble de <see cref="IParidad"/> para probar el saludo sin escanear mods. El manifiesto es el que la prueba
/// le ponga; <c>Comparar</c> usa la huella total canonica (<see cref="HuellasDeParidad.Total"/>) y, si difiere,
/// devuelve una unica diferencia: de orden si son los mismos mods en otro orden, generica si no.
/// </summary>
public sealed class ParidadDoble : IParidad
{
    public MsjManifiestoParidad Manifiesto { get; set; } = ManifiestoDePrueba();

    /// <summary>Cuantas veces se ha pedido comparar.</summary>
    public int Comparaciones { get; private set; }

    /// <summary>
    /// Manifiesto coherente con esos mods ACTIVOS en ese orden. Las huellas son inventadas pero deterministas, y
    /// la del conjunto resuelto DEPENDE DEL ORDEN (como si todos los mods chocaran en algun fichero).
    /// </summary>
    public static MsjManifiestoParidad ManifiestoDePrueba(params string[] modsActivosEnOrden)
    {
        var mods = modsActivosEnOrden
            .Select((nombre, i) => new ModDeclarado(nombre, "mod_local_source", i, true, i,
                Huella256.Calcular(Encoding.UTF8.GetBytes("contenido:" + nombre)), 1, 100, nombre))
            .ToArray();
        var lista = HuellasDeParidad.DeLista(mods.Select(x => (x.Origen, x.NombreEnPartida)));
        var manifiesto = new MsjManifiestoParidad(
            Huella256.Calcular(Encoding.UTF8.GetBytes("ejecutable de prueba")), "compilacion-de-prueba", "_windowsnosteam",
            ["crimson_court", "shieldbreaker"], ["580100_crimson_court", "702540_shieldbreaker"], [],
            mods, lista, lista, Huella256.Calcular(lista.ABytes()),
            [new VersionPersist("estate", 34), new VersionPersist("game", 2), new VersionPersist("raid", 40993)],
            [], Huella256.Vacia);
        return HuellasDeParidad.ConTotal(manifiesto);
    }

    public MsjManifiestoParidad CalcularManifiesto(OrigenContenido origen, CancellationToken cancelacion = default) => Manifiesto;

    public MsjVeredictoParidad Comparar(MsjManifiestoParidad esperado, MsjManifiestoParidad obtenido, PoliticaParidad? politica = null)
    {
        Comparaciones++;
        var he = HuellasDeParidad.Total(esperado);
        var ho = HuellasDeParidad.Total(obtenido);
        if (he == ho) return new MsjVeredictoParidad(true, he, ho, [], 0);

        var nombresEsperados = esperado.Mods.Where(m => m.Activo).Select(m => m.NombreEnPartida).ToArray();
        var nombresObtenidos = obtenido.Mods.Where(m => m.Activo).Select(m => m.NombreEnPartida).ToArray();
        var mismosMods = nombresEsperados.OrderBy(x => x, StringComparer.Ordinal)
            .SequenceEqual(nombresObtenidos.OrderBy(x => x, StringComparer.Ordinal), StringComparer.Ordinal);

        DiferenciaParidad diferencia;
        if (mismosMods && !nombresEsperados.SequenceEqual(nombresObtenidos, StringComparer.Ordinal))
        {
            var i = Enumerable.Range(0, nombresEsperados.Length).First(k => nombresEsperados[k] != nombresObtenidos[k]);
            diferencia = new DiferenciaParidad(ClaseDiferencia.ModOrden, GravedadDiferencia.Bloquea, nombresEsperados[i],
                $"posicion {i + 1}: {nombresEsperados[i]}", $"posicion {i + 1}: {nombresObtenidos[i]}",
                $"El orden de los mods no coincide: en la posicion {i + 1} el Guardian tiene «{nombresEsperados[i]}» y tu tienes «{nombresObtenidos[i]}».",
                RemedioParidad.CopiarOrdenDelGuardian);
        }
        else
        {
            diferencia = new DiferenciaParidad(ClaseDiferencia.OverlayEfectivo, GravedadDiferencia.Bloquea, "contenido",
                he.AHex(), ho.AHex(), "El contenido del juego no coincide con el del Guardian.", RemedioParidad.Ninguno);
        }

        return new MsjVeredictoParidad(false, he, ho, [diferencia], 0);
    }
}

/// <summary>
/// Oyente de transporte que lo apunta todo, para las pruebas de un <see cref="ITransporte"/> (el doble en
/// memoria o el TCP de verdad). Seguro entre hilos: se puede leer desde el hilo de la prueba mientras el bucle
/// real escribe. Las propiedades devuelven COPIAS.
/// </summary>
public sealed class OyenteGrabador : IOyenteDeTransporte
{
    public sealed record Apertura(IdConexion Conexion, SentidoConexion Sentido, PuntoFinal Remoto);

    public sealed record Recepcion(IdConexion Conexion, IMensaje Mensaje, MetadatosTrama Meta);

    public sealed record Cierre(IdConexion Conexion, MotivoCierre Motivo, string Detalle);

    public sealed record NoEntendido(IdConexion Conexion, ushort Tipo, ushort Version, int BytesDeCarga);

    private readonly object _candado = new();
    private readonly List<Apertura> _aperturas = new();
    private readonly List<Recepcion> _recibidos = new();
    private readonly List<Cierre> _cierres = new();
    private readonly List<NoEntendido> _noEntendidos = new();
    private readonly List<string> _orden = new();

    public IReadOnlyList<Apertura> Aperturas { get { lock (_candado) return _aperturas.ToArray(); } }
    public IReadOnlyList<Recepcion> Recibidos { get { lock (_candado) return _recibidos.ToArray(); } }
    public IReadOnlyList<Cierre> Cierres { get { lock (_candado) return _cierres.ToArray(); } }
    public IReadOnlyList<NoEntendido> NoEntendidos { get { lock (_candado) return _noEntendidos.ToArray(); } }

    /// <summary>Todo lo ocurrido, en orden, como texto: "abrir C1 Saliente", "recibir C1 HELLO", "cerrar C1 Local".</summary>
    public IReadOnlyList<string> Orden { get { lock (_candado) return _orden.ToArray(); } }

    /// <summary>Si se pone, se llama (en el hilo del bucle) con cada mensaje recibido: para contestar desde la prueba.</summary>
    public Action<IdConexion, IMensaje>? AlRecibirHacer { get; set; }

    public void AlAbrir(IdConexion conexion, SentidoConexion sentido, PuntoFinal remoto)
    {
        lock (_candado)
        {
            _aperturas.Add(new Apertura(conexion, sentido, remoto));
            _orden.Add($"abrir {conexion} {sentido}");
        }
    }

    public void AlRecibir(IdConexion conexion, IMensaje mensaje, MetadatosTrama meta)
    {
        lock (_candado)
        {
            _recibidos.Add(new Recepcion(conexion, mensaje, meta));
            _orden.Add($"recibir {conexion} {mensaje.Info.Nombre}");
        }

        AlRecibirHacer?.Invoke(conexion, mensaje);
    }

    public void AlNoEntender(IdConexion conexion, ushort tipo, ushort version, int bytesDeCarga)
    {
        lock (_candado)
        {
            _noEntendidos.Add(new NoEntendido(conexion, tipo, version, bytesDeCarga));
            _orden.Add($"no-entender {conexion} 0x{tipo:X4}");
        }
    }

    public void AlCerrar(IdConexion conexion, MotivoCierre motivo, string detalle)
    {
        lock (_candado)
        {
            _cierres.Add(new Cierre(conexion, motivo, detalle));
            _orden.Add($"cerrar {conexion} {motivo}");
        }
    }
}
