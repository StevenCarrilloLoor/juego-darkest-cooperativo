namespace DDCoop.Sesion;

/// <summary>Pasos del saludo vistos por el ASPIRANTE (docs\DISENO-DEMONIO.md, seccion «Sesion»).</summary>
public enum PasoDeAspirante : byte
{
    Conectando = 0,
    EsperaHola = 1,
    EsperaVeredicto = 2,
    EsperaBienvenida = 3,
    Admitido = 4,
    Rechazado = 5,
    Redirigido = 6,
}

/// <summary>Pasos del saludo vistos por el GUARDIAN, por cada conexion entrante.</summary>
public enum PasoDeGuardian : byte
{
    EsperaHola = 0,
    EsperaManifiesto = 1,
    Admitido = 2,
    Rechazado = 3,
}

/// <summary>
/// La sesion del demonio con GUARDIAN FIJO (paquete D1): implementa <see cref="ISesion"/> (y con ella
/// <see cref="IMensajeria"/>) y es el <see cref="IOyenteDeTransporte"/> del transporte. Todo en el hilo del bucle.
///
/// QUIEN ES QUIEN. El demonio con <see cref="ModoDeArranque.Crear"/> escucha y ES el Guardian (J1) mientras viva;
/// los de <see cref="ModoDeArranque.Unirse"/> llaman a la semilla y son seguidores. No hay eleccion (H7): si el
/// Guardian cae, los seguidores reintentan la semilla con espera creciente y, al volver, recuperan su mismo id.
///
/// SALUDO (por cada conexion): aspirante HELLO -> Guardian HELLO -> aspirante PARITY_MANIFEST -> Guardian
/// PARITY_VERDICT y, segun salga, WELCOME (+ registro ordenado, directorio y presencia de todos) o REJECT y
/// cierre. Cada paso tiene plazo. Antes del WELCOME no se acepta ningun otro mensaje.
///
/// REGISTRO ORDENADO: el <see cref="IDiarioReplicado"/> que se le pasa. El Guardian difunde cada entrada que
/// anota (DIARIO_REPLICA, seq = indice, sin huecos); el seguidor solo aplica la siguiente, pide lo que le falte
/// (DIARIO_PIDE) y acusa (DIARIO_ACUSE). Al admitir a alguien se le pone al dia: las entradas que le faltan si
/// su registro es un prefijo del nuestro, o una instantanea si no.
/// </summary>
public sealed class ServicioSesion : ISesion, IOyenteDeTransporte
{
    private const string Comp = "sesion";
    private const int MaxNombre = 64;
    private const int EntradasPorPeticion = 1024;

    /// <summary>Tipos que atiende la propia sesion: nadie mas puede registrar un manejador para ellos.</summary>
    private static readonly HashSet<TipoMensaje> TiposPropios =
    [
        TipoMensaje.Hola, TipoMensaje.ManifiestoParidad, TipoMensaje.VeredictoParidad, TipoMensaje.Bienvenida,
        TipoMensaje.Rechazo, TipoMensaje.Latido, TipoMensaje.AnuncioGuardian, TipoMensaje.VotoGuardian,
        TipoMensaje.Directorio, TipoMensaje.Adios, TipoMensaje.DiarioReplica, TipoMensaje.DiarioAcuse,
        TipoMensaje.DiarioPide, TipoMensaje.DiarioInstantanea, TipoMensaje.Presencia, TipoMensaje.ParCaido,
    ];

    /// <summary>Una conexion ENTRANTE vista por el Guardian.</summary>
    private sealed class Enlace(IdConexion conexion, PuntoFinal remoto)
    {
        public IdConexion Conexion { get; } = conexion;
        public PuntoFinal Remoto { get; } = remoto;
        public PasoDeGuardian Paso = PasoDeGuardian.EsperaHola;
        public MsjHola? Hola;
        public IdJugador Jugador = IdJugador.Ninguno;
        public ITemporizador? Plazo;
        public ulong IndiceAcusado;
    }

    /// <summary>Lo que se sabe de un jugador (la fila de la tabla de presencia).</summary>
    private sealed class Ficha(IdJugador jugador)
    {
        public IdJugador Jugador { get; } = jugador;
        public string Nombre = "";
        public bool Conectado;
        public EstadoJugador Estado = EstadoJugador.Desconocido;
        public IdSesion? Sesion;
        public IReadOnlyList<UidHeroe> Heroes = [];
        public long DesdeUtcMs;
        public bool ParidadOk;
        public string Host = "";
        public ushort Puerto;
    }

    private sealed class Presencias(ServicioSesion sesion) : IPresencia
    {
        public IReadOnlyList<FichaPresencia> Tabla => sesion.Tabla();
        public FichaPresencia? De(IdJugador jugador) => sesion._fichas.TryGetValue(jugador, out var f) ? sesion.Describir(f) : null;

        public void PublicarLocal(EstadoJugador estado, IdSesion? sesionDeExpedicion, IReadOnlyList<UidHeroe> heroesPropios) =>
            sesion.PublicarLocal(estado, sesionDeExpedicion, heroesPropios);

        public event Action<FichaPresencia>? AlCambiar;
        public void Avisar(FichaPresencia ficha) => AlCambiar?.Invoke(ficha);
    }

    private readonly Dictionary<TipoMensaje, IManejadorDeMensajes> _manejadores = new();
    private readonly List<IObservadorDeSesion> _observadores = new();
    private readonly SortedDictionary<IdJugador, Ficha> _fichas = new();
    private readonly Presencias _presencias;
    private readonly MaquinaDeMiembros _miembros = new();

    // --- como Guardian ---
    private readonly Dictionary<IdConexion, Enlace> _enlaces = new();
    private readonly Dictionary<IdJugador, Enlace> _admitidos = new();
    private PuntoFinal? _escucha;

    // --- como aspirante / seguidor ---
    private IdConexion? _conexionGuardian;
    private PasoDeAspirante _paso = PasoDeAspirante.Conectando;
    private ITemporizador? _plazoDeSaludo;
    private ITemporizador? _reintento;
    private TimeSpan _espera;
    private int _indiceSemilla;
    private bool _guardianSeDespidio;
    private ulong _pidiendoDesde;
    private bool _acuseEncolado;
    private readonly Queue<Action<MsjVeredictoParidad>> _revalidaciones = new();
    private ITemporizador? _plazoDeRevalidacion;

    // --- comun ---
    private EstadoSesion _estado = EstadoSesion.Detenida;
    private IdJugador _yo = IdJugador.Ninguno;
    private IdJugador _guardian = IdJugador.Ninguno;
    private Termino _termino = Termino.Cero;
    private IdCoven _coven = IdCoven.Ninguno;
    private string _nombreCoven = "";
    private IReadOnlyList<EntradaDirectorio> _directorio = [];
    private (EstadoJugador Estado, IdSesion? Sesion, UidHeroe[] Heroes, long DesdeUtcMs)? _local;
    private bool _transporteIniciado;
    private bool _diarioSuscrito;
    private bool _registroCerrado;

    /// <param name="transporte">Ya creado y SIN iniciar: la sesion llama a <c>Iniciar(this)</c>.</param>
    /// <param name="diario">El registro ordenado. El constructor REGISTRA en el la maquina de miembros de la
    /// sesion; quien compone registra las demas y llama a <c>Recuperar()</c> ANTES de <see cref="Iniciar"/>.</param>
    /// <param name="manifiestoLocal">Da el manifiesto de paridad actual de esta maquina (ya calculado: no se
    /// calcula nada pesado dentro del saludo).</param>
    public ServicioSesion(ConfiguracionDemonio configuracion, IBucle bucle, ITransporte transporte, IDiarioReplicado diario,
        MemoriaDeSesion memoria, IParidad paridad, Func<MsjManifiestoParidad> manifiestoLocal, IRegistro registro)
    {
        Configuracion = configuracion;
        Bucle = bucle;
        Transporte = transporte;
        Diario = diario;
        Memoria = memoria;
        Paridad = paridad;
        ManifiestoLocal = manifiestoLocal;
        Registro = registro;
        _presencias = new Presencias(this);
        _espera = configuracion.Tiempos.ReintentoMinimo;
        diario.Registrar(_miembros);
        _miembros.AlCambiar += AlCambiarMiembros;
    }

    internal ConfiguracionDemonio Configuracion { get; }
    internal IBucle Bucle { get; }
    internal ITransporte Transporte { get; }
    internal IDiarioReplicado Diario { get; }
    internal MemoriaDeSesion Memoria { get; }
    internal IParidad Paridad { get; }
    internal Func<MsjManifiestoParidad> ManifiestoLocal { get; }
    internal IRegistro Registro { get; }

    /// <summary>La maquina de miembros que esta sesion tiene en el registro ordenado.</summary>
    public MaquinaDeMiembros Miembros => _miembros;

    private Tiempos Tiempos => Configuracion.Tiempos;
    private long AhoraUtcMs => Bucle.Reloj.AhoraUtc.ToUnixTimeMilliseconds();

    // -----------------------------------------------------------------------------------------------------
    // ISesion / IMensajeria: consulta
    // -----------------------------------------------------------------------------------------------------

    public EstadoSesion Estado => _estado;
    public IdCoven Coven => _coven;
    public string NombreCoven => _nombreCoven;
    public IPresencia Presencia => _presencias;
    public IReadOnlyList<EntradaDirectorio> Directorio => _directorio;
    public MsjVeredictoParidad? UltimoVeredicto { get; private set; }
    public IdJugador Yo => _yo;
    public IdJugador Guardian => _guardian;
    public bool SoyGuardian => _estado == EstadoSesion.Guardian;
    public Termino Termino => _termino;

    /// <summary>Como Guardian: donde se esta escuchando de verdad (con el puerto que eligio el sistema si se pidio el 0).</summary>
    public PuntoFinal? EscuchandoEn => _escucha;

    /// <summary>Como seguidor: en que paso del saludo se esta.</summary>
    public PasoDeAspirante Paso => _paso;

    /// <summary>Como Guardian: hasta que entrada del registro ha acusado ese seguidor (0 si no esta o no ha acusado).</summary>
    public ulong IndiceAcusadoPor(IdJugador jugador) => _admitidos.TryGetValue(jugador, out var e) ? e.IndiceAcusado : 0;

    public void Observar(IObservadorDeSesion observador)
    {
        ArgumentNullException.ThrowIfNull(observador);
        _observadores.Add(observador);
    }

    public void Registrar(IManejadorDeMensajes manejador)
    {
        ArgumentNullException.ThrowIfNull(manejador);
        if (_registroCerrado) throw new InvalidOperationException("Los manejadores se registran antes de Iniciar().");
        foreach (var tipo in manejador.TiposAtendidos)
        {
            if (TiposPropios.Contains(tipo)) throw new InvalidOperationException($"El tipo {tipo} lo atiende la propia sesion.");
            if (_manejadores.ContainsKey(tipo)) throw new InvalidOperationException($"El tipo {tipo} ya tiene manejador.");
        }

        foreach (var tipo in manejador.TiposAtendidos) _manejadores[tipo] = manejador;
    }

    // -----------------------------------------------------------------------------------------------------
    // Arranque y parada
    // -----------------------------------------------------------------------------------------------------

    public void Iniciar()
    {
        Bucle.ExigirBucle();
        if (_estado != EstadoSesion.Detenida) return;
        _registroCerrado = true;
        if (!_transporteIniciado)
        {
            Transporte.Iniciar(this);
            _transporteIniciado = true;
            Memoria.Cargar();
        }

        if (Configuracion.Modo == ModoDeArranque.Crear) IniciarComoGuardian();
        else IniciarComoAspirante();
    }

    public void Reintentar()
    {
        Bucle.ExigirBucle();
        if (_estado != EstadoSesion.Rechazada) return;
        _espera = Tiempos.ReintentoMinimo;
        Llamar();
    }

    public void Detener(MotivoAdios motivo)
    {
        Bucle.ExigirBucle();
        if (_estado == EstadoSesion.Detenida) return;
        _reintento?.Cancelar();
        _plazoDeSaludo?.Cancelar();
        if (SoyGuardian)
        {
            Difundir(new MsjAdios(motivo, ""));
            foreach (var enlace in _enlaces.Values.ToArray())
            {
                enlace.Plazo?.Cancelar();
                Transporte.Cerrar(enlace.Conexion, "La sesion se detiene.");
            }

            _enlaces.Clear();
            _admitidos.Clear();
            Transporte.DejarDeEscuchar();
            _escucha = null;
        }
        else if (_conexionGuardian is { } conexion)
        {
            if (_paso == PasoDeAspirante.Admitido) Transporte.Enviar(conexion, new MsjAdios(motivo, ""));
            Transporte.Cerrar(conexion, "La sesion se detiene.");
            _conexionGuardian = null;
        }

        foreach (var ficha in _fichas.Values.Where(f => f.Conectado).ToArray()) Desconectar(ficha, EstadoJugador.Desconocido);
        ResolverRevalidaciones(VeredictoSinRespuesta());
        _paso = PasoDeAspirante.Conectando;
        Registro.Info(Comp, "SESION_DETENIDA", $"Motivo: {motivo}.");
        CambiarEstado(EstadoSesion.Detenida);
    }

    // -----------------------------------------------------------------------------------------------------
    // GUARDIAN
    // -----------------------------------------------------------------------------------------------------

    private void IniciarComoGuardian()
    {
        _yo = Memoria.Yo.EsNinguno ? new IdJugador(1) : Memoria.Yo;
        _coven = Memoria.Coven.EsNinguno ? new IdCoven(Guid.NewGuid()) : Memoria.Coven;
        _nombreCoven = Memoria.NombreCoven.Length > 0 ? Memoria.NombreCoven : Configuracion.NombreCoven;
        var mayor = new[] { Memoria.MayorTerminoVisto, _termino, Diario.TerminoUltimaEntrada }.Max();

        // Lo unico que puede fallar (puerto ocupado...) va lo primero: si lanza, la sesion sigue Detenida.
        _escucha = Transporte.Escuchar(Configuracion.Escucha);

        _termino = mayor.Siguiente;
        Memoria.GuardarTermino(_termino); // ANTES de usarlo: un Guardian nunca reutiliza un termino
        Memoria.GuardarIdentidad(_yo, _coven, _nombreCoven);
        _guardian = _yo;
        Diario.FijarPapel(true, _termino);
        if (!_diarioSuscrito)
        {
            Diario.AlAnotar += AlAnotarEntrada;
            _diarioSuscrito = true;
        }

        // El registro no es durable: lo que tiene que estar en el (la partida y sus miembros) se vuelve a anotar
        // desde la memoria de sesion si falta. Asi cada jugador conserva su id aunque el Guardian se reinicie.
        if (_miembros.Coven != _coven || _miembros.NombreCoven != _nombreCoven)
            Diario.Proponer(MaquinaDeMiembros.TipoPartida, MaquinaDeMiembros.DatosDePartida(_coven, _nombreCoven));
        foreach (var conocido in Memoria.Directorio)
            if (conocido.Jugador != _yo && !_miembros.Miembros.ContainsKey(conocido.Jugador))
                Diario.Proponer(MaquinaDeMiembros.TipoAlta, MaquinaDeMiembros.DatosDeAlta(conocido.Jugador, conocido.Nombre));
        var miNombre = Recortar(Configuracion.NombreJugador);
        if (!_miembros.Miembros.TryGetValue(_yo, out var anotado) || anotado != miNombre)
            Diario.Proponer(MaquinaDeMiembros.TipoAlta, MaquinaDeMiembros.DatosDeAlta(_yo, miNombre));
        foreach (var conocido in Memoria.Directorio)
            if (_fichas.TryGetValue(conocido.Jugador, out var f) && conocido.Jugador != _yo)
                (f.Host, f.Puerto) = (conocido.Host, conocido.Puerto);

        var mia = FichaDe(_yo);
        mia.Conectado = true;
        mia.ParidadOk = true;
        mia.Host = Configuracion.HostAnunciado.Length > 0 ? Configuracion.HostAnunciado : _escucha.Value.Host;
        mia.Puerto = (ushort)_escucha.Value.Puerto;
        AplicarLocal(mia);
        _directorio = ComponerDirectorio();
        Memoria.GuardarDirectorio(_directorio);
        Registro.Info(Comp, "GUARDIAN_ACTIVO",
            $"{_yo} «{miNombre}» es el Guardian de «{_nombreCoven}» ({_coven}) en {_termino}; escucha en {_escucha}.");
        CambiarEstado(EstadoSesion.Guardian);
        Avisar(mia);
    }

    /// <summary>El registro anoto una entrada (solo pasa en el Guardian): va a todos los seguidores admitidos, en orden.</summary>
    private void AlAnotarEntrada(EntradaDiario entrada)
    {
        foreach (var enlace in _admitidos.Values)
            Transporte.Enviar(enlace.Conexion, ComoReplica(entrada));
    }

    private static MsjDiarioReplica ComoReplica(in EntradaDiario e) =>
        new(e.Indice, e.Termino, e.Tipo.Valor, e.MarcaUtcMs, e.Datos.ToArray());

    private void AlRecibirComoGuardian(Enlace enlace, IMensaje mensaje)
    {
        switch (enlace.Paso)
        {
            case PasoDeGuardian.EsperaHola when mensaje is MsjHola hola:
                AlLlegarHola(enlace, hola);
                break;
            case PasoDeGuardian.EsperaManifiesto when mensaje is MsjManifiestoParidad manifiesto:
                AlLlegarManifiesto(enlace, manifiesto);
                break;
            case PasoDeGuardian.EsperaHola or PasoDeGuardian.EsperaManifiesto:
                Rechazar(enlace, MotivoRechazo.Protocolo,
                    $"En el paso {enlace.Paso} del saludo llego {mensaje.Info.Nombre}: antes del WELCOME solo valen HELLO y PARITY_MANIFEST.");
                break;
            case PasoDeGuardian.Admitido:
                AlRecibirDeAdmitido(enlace, mensaje);
                break;
        }
    }

    private void AlLlegarHola(Enlace enlace, MsjHola hola)
    {
        var quien = $"«{Recortar(hola.Nombre)}» ({enlace.Remoto})";
        if (hola.Proto != ConstantesProtocolo.Proto)
        {
            Rechazar(enlace, MotivoRechazo.ProtoIncompatible,
                $"Este demonio habla el protocolo {ConstantesProtocolo.Proto} y {quien} el {hola.Proto}: hay que actualizar el cooperativo en una de las dos maquinas.");
            return;
        }

        if (!hola.Coven.EsNinguno && hola.Coven != _coven)
        {
            Rechazar(enlace, MotivoRechazo.CovenDistinto, $"{quien} pertenece a otra partida ({hola.Coven}); esta es «{_nombreCoven}» ({_coven}).");
            return;
        }

        if (!hola.Jugador.EsNinguno && (hola.Jugador == _yo || _admitidos.ContainsKey(hola.Jugador)))
        {
            Rechazar(enlace, MotivoRechazo.IdEnUso, $"{quien} dice ser {hola.Jugador}, que ya esta conectado.");
            return;
        }

        if (_admitidos.Count + 1 >= Configuracion.MaxJugadores)
        {
            Rechazar(enlace, MotivoRechazo.Lleno, $"La partida ya tiene sus {Configuracion.MaxJugadores} jugadores conectados.");
            return;
        }

        enlace.Hola = hola;
        enlace.Paso = PasoDeGuardian.EsperaManifiesto;
        ArmarPlazo(enlace);
        Transporte.Enviar(enlace.Conexion, MiHola());
        Registro.Traza(Comp, "HOLA_RECIBIDO", $"{quien}, jugador declarado {hola.Jugador}, mod {hola.VersionMod}.");
    }

    private void AlLlegarManifiesto(Enlace enlace, MsjManifiestoParidad manifiesto)
    {
        var hola = enlace.Hola!;
        var quien = $"«{Recortar(hola.Nombre)}»";
        if (HuellasDeParidad.Total(manifiesto) != manifiesto.HuellaTotal)
        {
            Rechazar(enlace, MotivoRechazo.Protocolo,
                $"El manifiesto de paridad de {quien} declara una huella total que no corresponde a su contenido.");
            return;
        }

        var veredicto = ConVersionDelMod(Paridad.Comparar(ManifiestoLocal(), manifiesto, Configuracion.Paridad), hola.VersionMod);
        Transporte.Enviar(enlace.Conexion, veredicto);
        if (!veredicto.Ok)
        {
            var bloquean = veredicto.Diferencias.Where(d => d.Gravedad == GravedadDiferencia.Bloquea).ToArray();
            Registro.Aviso(Comp, "PARIDAD_RECHAZADA",
                $"{quien}: {bloquean.Length} diferencias que bloquean. " + string.Join(" | ", bloquean.Take(5).Select(d => d.TextoHumano)));
            Rechazar(enlace, MotivoRechazo.Paridad,
                bloquean.Length == 1 ? bloquean[0].TextoHumano : $"El contenido del juego no coincide con el del Guardian ({bloquean.Length} diferencias).");
            return;
        }

        Registro.Info(Comp, "PARIDAD_OK", $"{quien}: sin diferencias que bloqueen ({veredicto.Diferencias.Count} avisos).");
        Admitir(enlace, hola);
    }

    /// <summary>Si el aspirante lleva otra version del cooperativo, se le dice (aviso: lo que bloquea es <c>proto</c>).</summary>
    private MsjVeredictoParidad ConVersionDelMod(MsjVeredictoParidad veredicto, string versionDelAspirante)
    {
        if (string.Equals(versionDelAspirante, Configuracion.VersionMod, StringComparison.Ordinal)) return veredicto;
        var aviso = new DiferenciaParidad(ClaseDiferencia.VersionCooperativo, GravedadDiferencia.Aviso, "cooperativo",
            Configuracion.VersionMod, versionDelAspirante,
            $"El Guardian lleva la version {Configuracion.VersionMod} del cooperativo y tu la {versionDelAspirante}. Se puede jugar, pero conviene igualarlas.",
            RemedioParidad.ActualizarCooperativo);
        return veredicto with { Diferencias = [.. veredicto.Diferencias, aviso] };
    }

    private void Admitir(Enlace enlace, MsjHola hola)
    {
        // Su id: el que dice tener si es de ESTA partida y esta libre; si no, uno nuevo (el mayor conocido + 1).
        var id = !hola.Jugador.EsNinguno && hola.Coven == _coven ? hola.Jugador : NuevoId();

        // Entre su HELLO y su manifiesto pudo entrar otro: se vuelve a mirar antes de darle sitio.
        if (id.EsNinguno || _admitidos.Count + 1 >= Configuracion.MaxJugadores)
        {
            Rechazar(enlace, MotivoRechazo.Lleno, $"La partida ya tiene sus {Configuracion.MaxJugadores} jugadores conectados.");
            return;
        }

        if (id == _yo || _admitidos.ContainsKey(id))
        {
            Rechazar(enlace, MotivoRechazo.IdEnUso, $"{id} ya esta conectado.");
            return;
        }

        var nombre = Recortar(hola.Nombre);
        if (!_miembros.Miembros.TryGetValue(id, out var anotado) || anotado != nombre)
            Diario.Proponer(MaquinaDeMiembros.TipoAlta, MaquinaDeMiembros.DatosDeAlta(id, nombre)); // aun no esta en _admitidos: no la recibe dos veces

        enlace.Jugador = id;
        enlace.Paso = PasoDeGuardian.Admitido;
        enlace.Plazo?.Cancelar();
        _admitidos[id] = enlace;

        var ficha = FichaDe(id);
        ficha.Conectado = true;
        ficha.Estado = EstadoJugador.Desconocido;
        ficha.Sesion = null;
        ficha.Heroes = [];
        ficha.DesdeUtcMs = AhoraUtcMs;
        ficha.ParidadOk = true;
        ficha.Host = hola.HostEscucha;
        ficha.Puerto = hola.PuertoEscucha;

        Transporte.Enviar(enlace.Conexion, new MsjBienvenida(id, _coven, _nombreCoven, _yo, _termino, Diario.UltimoIndice,
            (uint)Tiempos.IntervaloLatido.TotalMilliseconds, (uint)Tiempos.TiempoSinLatido.TotalMilliseconds));
        Transporte.VigilarLatido(enlace.Conexion, Tiempos.IntervaloLatido, Tiempos.TiempoSinLatido);
        PonerAlDia(enlace, hola.UltimoIndiceDiario, hola.TerminoUltimaEntrada);
        DifundirDirectorio();
        foreach (var otra in _fichas.Values)
            if (otra.Jugador != id && otra.Conectado)
                Transporte.Enviar(enlace.Conexion, ComoPresencia(otra));

        Registro.Info(Comp, "ADMITIDO", $"{id} «{nombre}» desde {enlace.Remoto}. Conectados: {_admitidos.Count + 1}.");
        Avisar(ficha);
        foreach (var o in _observadores.ToArray()) o.AlAdmitir(id);
    }

    private IdJugador NuevoId()
    {
        var mayor = Math.Max(_yo.Valor, _fichas.Count > 0 ? _fichas.Keys.Max(j => j.Valor) : (ushort)0);
        return mayor == ushort.MaxValue ? IdJugador.Ninguno : new IdJugador((ushort)(mayor + 1));
    }

    /// <summary>Manda al seguidor lo que le falta del registro: las entradas siguientes a la suya si su registro
    /// es un prefijo del nuestro; si no (diverge, o es de otra vida del Guardian), una instantanea que lo sustituye.</summary>
    private void PonerAlDia(Enlace enlace, ulong suIndice, Termino suTermino)
    {
        var esPrefijo = suIndice == 0 || (suIndice <= Diario.UltimoIndice && Diario.TerminoDe(suIndice) == suTermino);
        if (esPrefijo)
        {
            var desde = suIndice + 1;
            while (desde <= Diario.UltimoIndice)
            {
                var tramo = Diario.Leer(desde, 256);
                if (tramo.Count == 0)
                {
                    esPrefijo = false; // compactado: ya no se puede servir entrada a entrada
                    break;
                }

                foreach (var entrada in tramo) Transporte.Enviar(enlace.Conexion, ComoReplica(entrada));
                desde += (ulong)tramo.Count;
            }
        }

        if (!esPrefijo)
        {
            Registro.Info(Comp, "DIARIO_INSTANTANEA", $"A {enlace.Jugador}: su registro ({suIndice}, {suTermino}) no es prefijo del nuestro; se le impone el estado en {Diario.UltimoIndice}.");
            Transporte.Enviar(enlace.Conexion, new MsjDiarioInstantanea(Diario.UltimoIndice, Diario.TerminoUltimaEntrada, Diario.EmpaquetarInstantanea()));
        }
    }

    private void AlRecibirDeAdmitido(Enlace enlace, IMensaje mensaje)
    {
        var jugador = enlace.Jugador;
        switch (mensaje)
        {
            case MsjPresencia presencia:
                if (presencia.Jugador != jugador)
                {
                    // Regla de autoria: el campo Jugador nunca se cree; manda la conexion.
                    Registro.Aviso(Comp, "AUTORIA_FALSA", $"{jugador} mando un PRESENCE en nombre de {presencia.Jugador}: descartado.");
                    return;
                }

                AplicarPresencia(presencia);
                Difundir(presencia, excepto: jugador);
                break;

            case MsjAdios adios:
                Registro.Info(Comp, "ADIOS", $"{jugador} se despide ({adios.Motivo}). {adios.Detalle}");
                PerderEnlace(enlace, MotivoCaida.Adios, $"Se despidio: {adios.Motivo}.");
                Transporte.Cerrar(enlace.Conexion, "El jugador se despidio.");
                break;

            case MsjDiarioAcuse acuse:
                if (acuse.Indice > enlace.IndiceAcusado && acuse.Indice <= Diario.UltimoIndice) enlace.IndiceAcusado = acuse.Indice;
                break;

            case MsjDiarioPide pide:
                var tramo = Diario.Leer(pide.DesdeIndice, (int)Math.Min(pide.MaxEntradas, EntradasPorPeticion));
                if (tramo.Count > 0)
                    foreach (var entrada in tramo)
                        Transporte.Enviar(enlace.Conexion, ComoReplica(entrada));
                else if (pide.DesdeIndice <= Diario.UltimoIndice)
                    Transporte.Enviar(enlace.Conexion, new MsjDiarioInstantanea(Diario.UltimoIndice, Diario.TerminoUltimaEntrada, Diario.EmpaquetarInstantanea()));
                break;

            case MsjManifiestoParidad manifiesto:
                // Revalidacion: la puerta de paridad se vuelve a pasar con el enlace ya admitido.
                var veredicto = HuellasDeParidad.Total(manifiesto) == manifiesto.HuellaTotal
                    ? Paridad.Comparar(ManifiestoLocal(), manifiesto, Configuracion.Paridad)
                    : VeredictoDeFallo("El manifiesto declara una huella total que no corresponde a su contenido.");
                if (_fichas.TryGetValue(jugador, out var ficha) && ficha.ParidadOk != veredicto.Ok)
                {
                    ficha.ParidadOk = veredicto.Ok;
                    Avisar(ficha);
                }

                Registro.Info(Comp, veredicto.Ok ? "PARIDAD_OK" : "PARIDAD_RECHAZADA", $"Revalidacion de {jugador}: {(veredicto.Ok ? "bien" : "ya no coincide")}.");
                Transporte.Enviar(enlace.Conexion, veredicto);
                break;

            default:
                if (TiposPropios.Contains(mensaje.Info.Tipo))
                    Registro.Aviso(Comp, "MENSAJE_FUERA_DE_LUGAR", $"{jugador} mando {mensaje.Info.Nombre}, que solo manda el Guardian: descartado.");
                else
                    Despachar(jugador, mensaje);
                break;
        }
    }

    private void Rechazar(Enlace enlace, MotivoRechazo motivo, string detalle)
    {
        if (enlace.Paso == PasoDeGuardian.Rechazado) return;
        enlace.Paso = PasoDeGuardian.Rechazado;
        enlace.Plazo?.Cancelar();
        Registro.Aviso(Comp, "RECHAZADO", $"{enlace.Remoto}: {motivo}. {detalle}");
        Transporte.Enviar(enlace.Conexion, new MsjRechazo(motivo, detalle));
        Transporte.Cerrar(enlace.Conexion, $"Rechazado: {motivo}."); // cierre ordenado: el REJECT sale antes
    }

    private void ArmarPlazo(Enlace enlace)
    {
        enlace.Plazo?.Cancelar();
        enlace.Plazo = Bucle.Programar(Tiempos.PlazoDeSaludo, () =>
        {
            if (_enlaces.TryGetValue(enlace.Conexion, out var vivo) && ReferenceEquals(vivo, enlace)
                && enlace.Paso is PasoDeGuardian.EsperaHola or PasoDeGuardian.EsperaManifiesto)
                Rechazar(enlace, MotivoRechazo.TiempoAgotado, $"El saludo se quedo en {enlace.Paso} mas de {Tiempos.PlazoDeSaludo.TotalSeconds:0} s.");
        });
    }

    /// <summary>Un seguidor admitido deja de estar: se anota, se avisa a los demas y a los observadores. Una sola vez.</summary>
    private void PerderEnlace(Enlace enlace, MotivoCaida motivo, string detalle)
    {
        var jugador = enlace.Jugador;
        if (!_admitidos.TryGetValue(jugador, out var vivo) || !ReferenceEquals(vivo, enlace)) return;
        _admitidos.Remove(jugador);
        if (_fichas.TryGetValue(jugador, out var ficha)) Desconectar(ficha, EstadoJugador.Caido);
        Registro.Info(Comp, "JUGADOR_PERDIDO", $"{jugador}: {motivo}. {detalle}");
        Difundir(new MsjParCaido(jugador, motivo, _termino));
        DifundirDirectorio();
        foreach (var o in _observadores.ToArray()) o.AlPerder(jugador, motivo);
    }

    private void DifundirDirectorio()
    {
        _directorio = ComponerDirectorio();
        Memoria.GuardarDirectorio(_directorio);
        Difundir(new MsjDirectorio(_termino, _directorio));
    }

    private IReadOnlyList<EntradaDirectorio> ComponerDirectorio() =>
        _fichas.Values.Select(f => new EntradaDirectorio(f.Jugador, f.Nombre, f.Host, f.Puerto, f.Conectado)).ToArray();

    // -----------------------------------------------------------------------------------------------------
    // ASPIRANTE Y SEGUIDOR
    // -----------------------------------------------------------------------------------------------------

    private void IniciarComoAspirante()
    {
        if (Configuracion.Semillas.Count == 0)
            throw new InvalidOperationException("Para unirse a una partida hace falta al menos una semilla (la direccion del anfitrion).");
        _yo = Memoria.Yo;
        _coven = Memoria.Coven;
        _nombreCoven = Memoria.NombreCoven;
        _termino = new[] { Memoria.MayorTerminoVisto, _termino }.Max();
        Diario.FijarPapel(false, _termino);
        _espera = Tiempos.ReintentoMinimo;
        Llamar();
    }

    private void Llamar()
    {
        _reintento?.Cancelar();
        var semilla = Configuracion.Semillas[_indiceSemilla % Configuracion.Semillas.Count];
        _paso = PasoDeAspirante.Conectando;
        _guardianSeDespidio = false;
        CambiarEstado(EstadoSesion.Buscando);
        Registro.Info(Comp, "BUSCANDO", $"Llamando al anfitrion en {semilla}.");
        _conexionGuardian = Transporte.Conectar(semilla, Tiempos.PlazoDeConexion);
    }

    private void ArmarPlazoDeSaludo()
    {
        _plazoDeSaludo?.Cancelar();
        var conexion = _conexionGuardian;
        _plazoDeSaludo = Bucle.Programar(Tiempos.PlazoDeSaludo, () =>
        {
            if (conexion is null || _conexionGuardian != conexion || _paso is PasoDeAspirante.Admitido or PasoDeAspirante.Rechazado) return;
            Registro.Aviso(Comp, "SALUDO_SIN_RESPUESTA", $"El anfitrion no contesta (paso {_paso}): se corta y se reintenta.");
            Transporte.Cerrar(conexion.Value, "El saludo se quedo sin respuesta.");
        });
    }

    private void AlRecibirDelGuardian(IMensaje mensaje)
    {
        switch (_paso)
        {
            case PasoDeAspirante.EsperaHola when mensaje is MsjHola hola:
                if (hola.Proto != ConstantesProtocolo.Proto)
                {
                    AlSerRechazado(new MsjRechazo(MotivoRechazo.ProtoIncompatible,
                        $"El anfitrion habla el protocolo {hola.Proto} y este demonio el {ConstantesProtocolo.Proto}: hay que actualizar el cooperativo en una de las dos maquinas."));
                    return;
                }

                _paso = PasoDeAspirante.EsperaVeredicto;
                ArmarPlazoDeSaludo();
                Transporte.Enviar(_conexionGuardian!.Value, ManifiestoLocal());
                break;

            case PasoDeAspirante.EsperaVeredicto when mensaje is MsjVeredictoParidad veredicto:
                UltimoVeredicto = veredicto;
                _paso = PasoDeAspirante.EsperaBienvenida;
                ArmarPlazoDeSaludo();
                break;

            case PasoDeAspirante.EsperaBienvenida when mensaje is MsjBienvenida bienvenida:
                AlSerAdmitido(bienvenida);
                break;

            case PasoDeAspirante.EsperaHola or PasoDeAspirante.EsperaVeredicto or PasoDeAspirante.EsperaBienvenida:
                if (mensaje is MsjRechazo rechazo) AlSerRechazado(rechazo);
                else if (mensaje is not MsjAnuncioGuardian) // el anuncio es informativo mientras no haya eleccion
                {
                    Registro.Aviso(Comp, "SALUDO_INESPERADO", $"En el paso {_paso} llego {mensaje.Info.Nombre}: se corta y se reintenta.");
                    Transporte.Cerrar(_conexionGuardian!.Value, "Mensaje inesperado en el saludo.");
                }

                break;

            case PasoDeAspirante.Admitido:
                AlRecibirComoSeguidor(mensaje);
                break;
        }
    }

    private void AlSerAdmitido(MsjBienvenida bienvenida)
    {
        _plazoDeSaludo?.Cancelar();
        _paso = PasoDeAspirante.Admitido;
        _yo = bienvenida.Jugador;
        _coven = bienvenida.Coven;
        _nombreCoven = bienvenida.NombreCoven;
        _guardian = bienvenida.Guardian;
        if (bienvenida.Termino > _termino) _termino = bienvenida.Termino;
        Memoria.GuardarTermino(_termino);
        Memoria.GuardarIdentidad(_yo, _coven, _nombreCoven);
        Diario.FijarPapel(false, _termino);
        _espera = Tiempos.ReintentoMinimo;
        _pidiendoDesde = 0;

        // El ritmo del latido lo dicta el Guardian (dentro de lo razonable) para que los dos lados midan igual.
        var intervalo = TimeSpan.FromMilliseconds(Math.Clamp(bienvenida.IntervaloLatidoMs, 50u, 60_000u));
        var silencio = TimeSpan.FromMilliseconds(Math.Clamp(bienvenida.TiempoSinLatidoMs, (uint)(2 * intervalo.TotalMilliseconds), 600_000u));
        Transporte.VigilarLatido(_conexionGuardian!.Value, intervalo, silencio);

        var mia = FichaDe(_yo);
        mia.Nombre = Recortar(Configuracion.NombreJugador);
        mia.Conectado = true;
        mia.ParidadOk = UltimoVeredicto?.Ok ?? true;
        AplicarLocal(mia);
        var suya = FichaDe(_guardian);
        suya.Conectado = true;
        suya.ParidadOk = true;

        Registro.Info(Comp, "BIENVENIDA", $"Admitido como {_yo} en «{_nombreCoven}» ({_coven}); Guardian {_guardian}, {_termino}.");
        CambiarEstado(EstadoSesion.Seguidor);
        Avisar(mia);
        Transporte.Enviar(_conexionGuardian.Value, ComoPresencia(mia)); // donde estoy (SinJuego si nadie ha dicho otra cosa)
        foreach (var o in _observadores.ToArray()) o.AlAdmitir(_yo);
    }

    private void AlSerRechazado(MsjRechazo rechazo)
    {
        _plazoDeSaludo?.Cancelar();
        var conexion = _conexionGuardian;
        // Lo que no se arregla reintentando se queda en Rechazada hasta que alguien llame a Reintentar().
        var definitivo = rechazo.Motivo is MotivoRechazo.Paridad or MotivoRechazo.ProtoIncompatible or MotivoRechazo.CovenDistinto
            or MotivoRechazo.Expulsado;
        Registro.Aviso(Comp, "RECHAZADO_POR_EL_GUARDIAN", $"{rechazo.Motivo}: {rechazo.Detalle}" + (definitivo ? "" : " Se reintentara."));
        var eraSeguidor = _paso == PasoDeAspirante.Admitido;
        _paso = PasoDeAspirante.Rechazado;
        if (definitivo)
        {
            _conexionGuardian = null;
            if (eraSeguidor) MarcarGuardianPerdido(MotivoCaida.Expulsado);
            CambiarEstado(EstadoSesion.Rechazada);
        }

        if (conexion is { } c) Transporte.Cerrar(c, $"Rechazado: {rechazo.Motivo}."); // si no es definitivo, su AlCerrar programa el reintento
        var veredicto = rechazo.Motivo == MotivoRechazo.Paridad ? UltimoVeredicto : null;
        foreach (var o in _observadores.ToArray()) o.AlSerRechazado(rechazo, veredicto);
    }

    private void AlRecibirComoSeguidor(IMensaje mensaje)
    {
        switch (mensaje)
        {
            case MsjDiarioReplica replica:
                AlLlegarReplica(replica);
                break;

            case MsjDiarioInstantanea instantanea:
                try
                {
                    Diario.AdoptarInstantanea(instantanea.Indice, instantanea.Termino, instantanea.Datos);
                }
                catch (ProtocoloException ex)
                {
                    CortarPorRegistroIlegible($"instantanea en {instantanea.Indice}: {ex.Message}");
                    return;
                }

                _pidiendoDesde = 0;
                Registro.Info(Comp, "DIARIO_ADOPTADO", $"El Guardian impone su registro: estado en la entrada {instantanea.Indice} ({instantanea.Termino}).");
                EncolarAcuse();
                break;

            case MsjDirectorio directorio:
                if (directorio.Termino < _termino) return; // de un Guardian anterior
                _directorio = directorio.Miembros.ToArray();
                Memoria.GuardarDirectorio(_directorio);
                foreach (var miembro in _directorio)
                {
                    var f = FichaDe(miembro.Jugador);
                    var cambia = f.Nombre != miembro.Nombre || f.Conectado != miembro.Conectado;
                    f.Nombre = miembro.Nombre;
                    f.Host = miembro.Host;
                    f.Puerto = miembro.Puerto;
                    if (miembro.Conectado && !f.Conectado)
                    {
                        f.Conectado = true;
                        if (f.Estado == EstadoJugador.Caido) f.Estado = EstadoJugador.Desconocido; // ha vuelto; su PRESENCE dira donde esta
                    }
                    else if (!miembro.Conectado && f.Conectado && miembro.Jugador != _yo)
                    {
                        Desconectar(f, EstadoJugador.Caido, avisar: false);
                    }

                    if (cambia) Avisar(f);
                }

                break;

            case MsjPresencia presencia:
                if (presencia.Jugador == _yo) return; // lo mio lo se yo
                AplicarPresencia(presencia);
                break;

            case MsjParCaido caido:
                if (caido.Jugador == _yo || caido.Jugador.EsNinguno) return;
                var era = FichaDe(caido.Jugador);
                if (era.Conectado) Desconectar(era, EstadoJugador.Caido);
                Registro.Info(Comp, "JUGADOR_PERDIDO", $"{caido.Jugador}: {caido.Motivo} (lo dice el Guardian).");
                foreach (var o in _observadores.ToArray()) o.AlPerder(caido.Jugador, caido.Motivo);
                break;

            case MsjVeredictoParidad veredicto:
                UltimoVeredicto = veredicto;
                if (_fichas.TryGetValue(_yo, out var mia) && mia.ParidadOk != veredicto.Ok)
                {
                    mia.ParidadOk = veredicto.Ok;
                    Avisar(mia);
                }

                if (_revalidaciones.TryDequeue(out var alResolver))
                {
                    if (_revalidaciones.Count == 0) _plazoDeRevalidacion?.Cancelar();
                    alResolver(veredicto);
                }

                break;

            case MsjAdios adios:
                Registro.Info(Comp, "ADIOS_DEL_GUARDIAN", $"El Guardian se despide ({adios.Motivo}). {adios.Detalle}");
                _guardianSeDespidio = true;
                Transporte.Cerrar(_conexionGuardian!.Value, "El Guardian se despidio.");
                break;

            case MsjRechazo rechazo:
                AlSerRechazado(rechazo);
                break;

            default:
                if (TiposPropios.Contains(mensaje.Info.Tipo))
                    Registro.Traza(Comp, "MENSAJE_IGNORADO", $"{mensaje.Info.Nombre} del Guardian: este demonio no lo usa todavia.");
                else
                    Despachar(_guardian, mensaje);
                break;
        }
    }

    private void AlLlegarReplica(MsjDiarioReplica replica)
    {
        var entrada = new EntradaDiario(replica.Indice, replica.Termino, new TipoEntradaDiario(replica.Tipo), replica.MarcaUtcMs, replica.Datos);
        bool aplicada;
        try
        {
            aplicada = Diario.AplicarReplica(entrada);
        }
        catch (ProtocoloException ex)
        {
            CortarPorRegistroIlegible($"entrada {replica.Indice} de tipo {entrada.Tipo}: {ex.Message}");
            return;
        }

        if (aplicada)
        {
            _pidiendoDesde = 0;
            EncolarAcuse();
            return;
        }

        if (replica.Indice <= Diario.UltimoIndice) return; // repetida: ya la tenia
        var falta = Diario.UltimoIndice + 1;
        if (_pidiendoDesde == falta) return; // ya pedido: las que sigan llegando adelantadas no repiten la peticion
        _pidiendoDesde = falta;
        Registro.Aviso(Comp, "DIARIO_HUECO", $"Llego la entrada {replica.Indice} y tocaba la {falta}: se pide el tramo que falta.");
        Transporte.Enviar(_conexionGuardian!.Value, new MsjDiarioPide(falta, EntradasPorPeticion));
    }

    /// <summary>Un acuse por vuelta de bucle, con el ultimo indice: una rafaga de entradas se acusa de una vez.</summary>
    private void EncolarAcuse()
    {
        if (_acuseEncolado) return;
        _acuseEncolado = true;
        Bucle.Encolar(() =>
        {
            _acuseEncolado = false;
            if (_paso == PasoDeAspirante.Admitido && _conexionGuardian is { } c)
                Transporte.Enviar(c, new MsjDiarioAcuse(Diario.UltimoIndice));
        });
    }

    private void CortarPorRegistroIlegible(string detalle)
    {
        Registro.Error(Comp, "DIARIO_ILEGIBLE", $"El Guardian mando algo del registro que no se entiende ({detalle}): se corta el enlace.");
        Transporte.Cerrar(_conexionGuardian!.Value, "Registro ilegible.");
    }

    private void AlCaerElEnlaceConElGuardian(MotivoCierre motivo, string detalle)
    {
        var eraSeguidor = _paso == PasoDeAspirante.Admitido;
        _conexionGuardian = null;
        _plazoDeSaludo?.Cancelar();
        if (_estado is EstadoSesion.Rechazada or EstadoSesion.Detenida) return;
        if (eraSeguidor)
        {
            var caida = _guardianSeDespidio ? MotivoCaida.Adios : AMotivoDeCaida(motivo);
            Registro.Aviso(Comp, "GUARDIAN_PERDIDO", $"Se perdio el enlace con el Guardian {_guardian}: {caida}. {detalle}");
            MarcarGuardianPerdido(caida);
        }
        else
        {
            Registro.Traza(Comp, "LLAMADA_FALLIDA", $"{motivo}: {detalle}");
        }

        // Guardian fijo: no se elige a otro. Se vuelve a llamar a la semilla con espera creciente.
        _paso = PasoDeAspirante.Conectando;
        _indiceSemilla++;
        var espera = _espera;
        _espera = TimeSpan.FromMilliseconds(Math.Min(_espera.TotalMilliseconds * 2, Tiempos.ReintentoMaximo.TotalMilliseconds));
        CambiarEstado(EstadoSesion.Buscando);
        Registro.Traza(Comp, "REINTENTO", $"Nueva llamada dentro de {espera.TotalMilliseconds:0} ms.");
        _reintento?.Cancelar();
        _reintento = Bucle.Programar(espera, () =>
        {
            if (_estado == EstadoSesion.Buscando && _conexionGuardian is null) Llamar();
        });
    }

    /// <summary>Sin Guardian no se sabe nada de nadie: todos pasan a desconectados y se avisa de la perdida del Guardian.</summary>
    private void MarcarGuardianPerdido(MotivoCaida motivo)
    {
        ResolverRevalidaciones(VeredictoSinRespuesta());
        foreach (var ficha in _fichas.Values.Where(f => f.Conectado && f.Jugador != _yo).ToArray())
            Desconectar(ficha, ficha.Jugador == _guardian ? EstadoJugador.Caido : EstadoJugador.Desconocido);
        var guardian = _guardian;
        foreach (var o in _observadores.ToArray()) o.AlPerder(guardian, motivo);
    }

    // -----------------------------------------------------------------------------------------------------
    // Paridad a peticion
    // -----------------------------------------------------------------------------------------------------

    public void RevalidarParidad(Action<MsjVeredictoParidad> alResolver)
    {
        Bucle.ExigirBucle();
        ArgumentNullException.ThrowIfNull(alResolver);
        if (SoyGuardian)
        {
            var manifiesto = ManifiestoLocal();
            var veredicto = Paridad.Comparar(manifiesto, manifiesto, Configuracion.Paridad);
            Bucle.Encolar(() => alResolver(veredicto));
            return;
        }

        if (_estado != EstadoSesion.Seguidor || _conexionGuardian is not { } conexion)
            throw new InvalidOperationException("Solo el Guardian o un seguidor admitido pueden revalidar la paridad.");
        _revalidaciones.Enqueue(alResolver);
        if (Transporte.Enviar(conexion, ManifiestoLocal()) != ResultadoEnvio.Encolado)
        {
            ResolverRevalidaciones(VeredictoSinRespuesta());
            return;
        }

        _plazoDeRevalidacion?.Cancelar();
        _plazoDeRevalidacion = Bucle.Programar(Tiempos.PlazoDeSaludo, () => ResolverRevalidaciones(VeredictoSinRespuesta()));
    }

    private void ResolverRevalidaciones(MsjVeredictoParidad veredicto)
    {
        _plazoDeRevalidacion?.Cancelar();
        while (_revalidaciones.TryDequeue(out var alResolver)) alResolver(veredicto);
    }

    private MsjVeredictoParidad VeredictoSinRespuesta() =>
        VeredictoDeFallo("No hubo respuesta del Guardian a la comprobacion de paridad (enlace caido o plazo agotado).");

    private static MsjVeredictoParidad VeredictoDeFallo(string texto) =>
        new(false, Huella256.Vacia, Huella256.Vacia,
            [new DiferenciaParidad(ClaseDiferencia.Desconocida, GravedadDiferencia.Bloquea, "paridad", "", "", texto, RemedioParidad.Ninguno)], 0);

    // -----------------------------------------------------------------------------------------------------
    // IMensajeria
    // -----------------------------------------------------------------------------------------------------

    public bool EnviarAlGuardian(IMensaje mensaje)
    {
        Bucle.ExigirBucle();
        if (SoyGuardian) return EntregarEnLocal(mensaje);
        return _paso == PasoDeAspirante.Admitido && _conexionGuardian is { } conexion
               && Transporte.Enviar(conexion, mensaje) == ResultadoEnvio.Encolado;
    }

    public bool EnviarA(IdJugador destino, IMensaje mensaje)
    {
        Bucle.ExigirBucle();
        if (destino.EsNinguno) return false;
        if (!SoyGuardian) return _estado == EstadoSesion.Seguidor && destino == _guardian && EnviarAlGuardian(mensaje);
        if (destino == _yo) return EntregarEnLocal(mensaje);
        return _admitidos.TryGetValue(destino, out var enlace) && Transporte.Enviar(enlace.Conexion, mensaje) == ResultadoEnvio.Encolado;
    }

    public int Difundir(IMensaje mensaje, IdJugador excepto = default)
    {
        Bucle.ExigirBucle();
        if (!SoyGuardian) throw new InvalidOperationException("Solo el Guardian difunde.");
        var n = 0;
        foreach (var (jugador, enlace) in _admitidos)
            if (jugador != excepto && Transporte.Enviar(enlace.Conexion, mensaje) == ResultadoEnvio.Encolado)
                n++;
        return n;
    }

    /// <summary>Bucle local del Guardian: el mensaje llega a los manejadores de este mismo demonio con origen = Yo,
    /// en la siguiente vuelta del bucle (nunca reentrante). Se le exige lo mismo que al cable: que se pueda codificar.</summary>
    private bool EntregarEnLocal(IMensaje mensaje)
    {
        try
        {
            RegistroDeMensajes.Predeterminado.CodificarCarga(mensaje, Configuracion.Limites);
        }
        catch (ProtocoloException)
        {
            return false;
        }

        var yo = _yo;
        Bucle.Encolar(() =>
        {
            if (SoyGuardian) Despachar(yo, mensaje);
        });
        return true;
    }

    private void Despachar(IdJugador origen, IMensaje mensaje)
    {
        if (_manejadores.TryGetValue(mensaje.Info.Tipo, out var manejador)) manejador.Atender(origen, mensaje);
        else Registro.Traza(Comp, "SIN_MANEJADOR", $"{mensaje.Info.Nombre} de {origen}: ningun componente lo atiende.");
    }

    // -----------------------------------------------------------------------------------------------------
    // IOyenteDeTransporte
    // -----------------------------------------------------------------------------------------------------

    public void AlAbrir(IdConexion conexion, SentidoConexion sentido, PuntoFinal remoto)
    {
        if (sentido == SentidoConexion.Entrante)
        {
            if (!SoyGuardian)
            {
                Transporte.Cerrar(conexion, "Este demonio no es el Guardian.");
                return;
            }

            var enlace = new Enlace(conexion, remoto);
            _enlaces[conexion] = enlace;
            ArmarPlazo(enlace);
            Registro.Traza(Comp, "CONEXION_ENTRANTE", $"{conexion} desde {remoto}.");
            return;
        }

        if (_conexionGuardian != conexion || _estado != EstadoSesion.Buscando)
        {
            Transporte.Cerrar(conexion, "Conexion saliente que ya no se esperaba.");
            return;
        }

        _paso = PasoDeAspirante.EsperaHola;
        CambiarEstado(EstadoSesion.Saludando);
        ArmarPlazoDeSaludo();
        Transporte.Enviar(conexion, MiHola());
    }

    public void AlRecibir(IdConexion conexion, IMensaje mensaje, MetadatosTrama meta)
    {
        if (_enlaces.TryGetValue(conexion, out var enlace)) AlRecibirComoGuardian(enlace, mensaje);
        else if (_conexionGuardian == conexion) AlRecibirDelGuardian(mensaje);
    }

    public void AlNoEntender(IdConexion conexion, ushort tipo, ushort version, int bytesDeCarga) =>
        Registro.Aviso(Comp, "TIPO_DESCONOCIDO",
            $"{conexion}: mensaje de tipo 0x{tipo:X4} v{version} ({bytesDeCarga} bytes) que este binario no conoce. Se ignora.");

    public void AlCerrar(IdConexion conexion, MotivoCierre motivo, string detalle)
    {
        if (_enlaces.Remove(conexion, out var enlace))
        {
            enlace.Plazo?.Cancelar();
            if (enlace.Paso == PasoDeGuardian.Admitido) PerderEnlace(enlace, AMotivoDeCaida(motivo), detalle);
            return;
        }

        if (_conexionGuardian == conexion) AlCaerElEnlaceConElGuardian(motivo, detalle);
    }

    private static MotivoCaida AMotivoDeCaida(MotivoCierre motivo) => motivo switch
    {
        MotivoCierre.SinLatido => MotivoCaida.SinLatido,
        MotivoCierre.ErrorDeProtocolo => MotivoCaida.ErrorDeProtocolo,
        _ => MotivoCaida.Desconexion,
    };

    // -----------------------------------------------------------------------------------------------------
    // Presencia
    // -----------------------------------------------------------------------------------------------------

    private IReadOnlyList<FichaPresencia> Tabla() => _fichas.Values.Select(Describir).ToArray();

    private FichaPresencia Describir(Ficha f)
    {
        var rtt = -1;
        if (SoyGuardian && _admitidos.TryGetValue(f.Jugador, out var enlace)) rtt = Transporte.Info(enlace.Conexion)?.RttMs ?? -1;
        else if (!SoyGuardian && f.Jugador == _guardian && _conexionGuardian is { } c) rtt = Transporte.Info(c)?.RttMs ?? -1;
        return new FichaPresencia(f.Jugador, f.Nombre, f.Conectado, f.Estado, f.Sesion, f.Heroes, f.DesdeUtcMs, f.ParidadOk, rtt);
    }

    private Ficha FichaDe(IdJugador jugador)
    {
        if (!_fichas.TryGetValue(jugador, out var f))
        {
            f = new Ficha(jugador);
            if (_miembros.Miembros.TryGetValue(jugador, out var nombre)) f.Nombre = nombre;
            _fichas[jugador] = f;
        }

        return f;
    }

    /// <summary>El registro ordenado cambio la lista de miembros: cada miembro tiene su ficha, con su nombre.</summary>
    private void AlCambiarMiembros()
    {
        foreach (var (jugador, nombre) in _miembros.Miembros)
        {
            var f = FichaDe(jugador);
            if (f.Nombre == nombre) continue;
            f.Nombre = nombre;
            Avisar(f);
        }
    }

    private void PublicarLocal(EstadoJugador estado, IdSesion? sesion, IReadOnlyList<UidHeroe> heroesPropios)
    {
        Bucle.ExigirBucle();
        ArgumentNullException.ThrowIfNull(heroesPropios);
        if (_local is { } ya && ya.Estado == estado && ya.Sesion == sesion && ya.Heroes.AsSpan().SequenceEqual(heroesPropios.ToArray()))
            return;
        _local = (estado, sesion, heroesPropios.ToArray(), AhoraUtcMs);
        if (_yo.EsNinguno || !_fichas.TryGetValue(_yo, out var mia) || !mia.Conectado) return; // se manda al ser admitido
        AplicarLocal(mia);
        Avisar(mia);
        if (SoyGuardian) Difundir(ComoPresencia(mia));
        else if (_estado == EstadoSesion.Seguidor && _conexionGuardian is { } c) Transporte.Enviar(c, ComoPresencia(mia));
    }

    private void AplicarLocal(Ficha mia)
    {
        if (_local is { } local)
        {
            (mia.Estado, mia.Sesion, mia.Heroes, mia.DesdeUtcMs) = (local.Estado, local.Sesion, local.Heroes, local.DesdeUtcMs);
        }
        else
        {
            mia.Estado = EstadoJugador.SinJuego; // mientras nadie diga otra cosa, este demonio no tiene juego conectado
            mia.Sesion = null;
            mia.Heroes = [];
            mia.DesdeUtcMs = AhoraUtcMs;
        }
    }

    private void AplicarPresencia(MsjPresencia p)
    {
        if (p.Jugador.EsNinguno) return;
        var f = FichaDe(p.Jugador);
        f.Estado = p.Estado;
        f.Sesion = p.Sesion;
        f.Heroes = p.HeroesPropios.ToArray();
        f.DesdeUtcMs = p.DesdeUtcMs;
        if (!f.Conectado && p.Estado != EstadoJugador.Caido) f.Conectado = true;
        Avisar(f);
    }

    private void Desconectar(Ficha ficha, EstadoJugador estado, bool avisar = true)
    {
        ficha.Conectado = false;
        ficha.Estado = estado;
        ficha.Sesion = null;
        ficha.Heroes = [];
        ficha.DesdeUtcMs = AhoraUtcMs;
        if (avisar) Avisar(ficha);
    }

    private static MsjPresencia ComoPresencia(Ficha f) => new(f.Jugador, f.Estado, f.Sesion, f.Heroes, f.DesdeUtcMs);

    private void Avisar(Ficha ficha) => _presencias.Avisar(Describir(ficha));

    // -----------------------------------------------------------------------------------------------------
    // Comun
    // -----------------------------------------------------------------------------------------------------

    private MsjHola MiHola()
    {
        var manifiesto = ManifiestoLocal();
        var host = _escucha?.Host ?? "";
        if (Configuracion.HostAnunciado.Length > 0 && _escucha is not null) host = Configuracion.HostAnunciado;
        return new MsjHola(ConstantesProtocolo.Proto, Configuracion.VersionMod, _yo, Recortar(Configuracion.NombreJugador),
            manifiesto.ExeSha256, manifiesto.BuildId, _coven, host, (ushort)(_escucha?.Puerto ?? 0), _termino, Diario.UltimoIndice,
            Diario.TerminoUltimaEntrada, unchecked((ulong)Random.Shared.NextInt64()));
    }

    private static string Recortar(string? nombre)
    {
        var limpio = (nombre ?? "").Trim();
        return limpio.Length <= MaxNombre ? limpio : limpio[..MaxNombre];
    }

    private void CambiarEstado(EstadoSesion nuevo)
    {
        if (_estado == nuevo) return;
        var anterior = _estado;
        _estado = nuevo;
        Registro.Traza(Comp, "ESTADO", $"{anterior} -> {nuevo} ({_termino}, Guardian {_guardian}).");
        foreach (var o in _observadores.ToArray()) o.AlCambiarEstado(anterior, nuevo, _termino, _guardian);
    }
}
