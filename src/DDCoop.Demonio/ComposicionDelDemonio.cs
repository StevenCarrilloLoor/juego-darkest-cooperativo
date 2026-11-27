using DDCoop.Blobs;
using DDCoop.Paridad;
using DDCoop.Red;
using DDCoop.Sesion;

namespace DDCoop.Demonio;

/// <summary>
/// Monta un demonio entero a partir de su configuracion y lo cablea (quien observa a quien): bucle, registro,
/// transporte, registro ordenado, sesion, blobs, paridad y la partida compartida. Es lo que usan <c>Programa</c> y
/// las pruebas de integracion (que le pasan los dobles: <c>BucleManual</c>, un transporte de <c>RedEnMemoria</c>,
/// <c>ParidadDoble</c>, <c>JuegoDoble</c>). Mapa completo: docs\DISENO-DEMONIO.md, seccion «Como se enchufan».
///
/// CONSTRUIR no toca ni la red ni el disco. <see cref="IniciarAsync"/> calcula el manifiesto de paridad (fuera
/// del bucle), recupera el registro y arranca la sesion. <see cref="DetenerAsync"/> se despide y lo suelta todo.
///
/// POR DONDE ENTRA EL JUEGO: el parametro <c>juego</c> (<see cref="IJuego"/>). Con null, el demonio va «sin juego»
/// (presencia SinJuego) y la partida se queda en disco. Lo usan: esta clase (presencia y regla del Circus) y
/// <see cref="CoordinadorDePartida"/> (punto de reposo antes de publicar; retener, salir al menu, cargar, sellar y
/// soltar al instalar). La implementacion de verdad es <see cref="JuegoReal"/> (paquete E2), que construye
/// <c>Programa.Correr</c> cuando la consola trae las opciones <c>--juego-*</c>.
/// Fuera de D1 y E2: reservas, depositos, eleccion de Guardian y diario durable (H7).
/// </summary>
public sealed class ComposicionDelDemonio : IDisposable, IObservadorDeSesion
{
    private const string Comp = "demonio";

    private readonly BucleDeHilo? _buclePropio;
    private readonly ITransporte _transporte;
    private readonly TransporteTcp? _transporteTcp;
    private readonly DiarioVolatil _diario;
    private readonly ServicioSesion _sesion;
    private readonly AlmacenBlobsEnDisco _almacen;
    private readonly TransferenciaDeBlobs _blobs;
    private readonly IParidad _paridad;
    private readonly IJuego? _juego;
    private MsjManifiestoParidad? _manifiesto;
    private bool _iniciado;
    private bool _detenido;
    private bool _enCirco;

    /// <param name="bucle">Null = crear y arrancar un <c>BucleDeHilo</c> propio; las pruebas pasan un <c>BucleManual</c>.</param>
    /// <param name="transporte">Null = crear un <c>TransporteTcp</c>; las pruebas pasan uno de <c>RedEnMemoria</c>.</param>
    /// <param name="paridad">Null = <c>CalculadorDeParidad</c>; las pruebas pueden pasar <c>ParidadDoble</c>.</param>
    /// <param name="juego">El juego de ESTE demonio, o null si va sin juego (paquete E2: la implementacion real).</param>
    public ComposicionDelDemonio(ConfiguracionDemonio configuracion, IBucle? bucle = null, ITransporte? transporte = null,
        IParidad? paridad = null, IRegistro? registro = null, IJuego? juego = null)
    {
        Configuracion = configuracion;
        Registro = registro ?? RegistroNulo.Instancia;
        _juego = juego;

        if (bucle is null)
        {
            _buclePropio = new BucleDeHilo(nombre: "ddcoop-bucle",
                alFallar: ex => Registro.Error(Comp, "TRABAJO_FALLIDO", $"{ex.GetType().Name}: {ex.Message}{Environment.NewLine}{ex.StackTrace}"));
            bucle = _buclePropio;
        }

        Bucle = bucle;
        if (transporte is null)
        {
            _transporteTcp = new TransporteTcp(bucle, Registro, opciones: configuracion.Transporte with { Limites = configuracion.Limites });
            transporte = _transporteTcp;
        }

        _transporte = transporte;
        _paridad = paridad ?? new CalculadorDeParidad(Registro);
        var datos = configuracion.CarpetaDeDatos;
        _diario = new DiarioVolatil(bucle.Reloj);
        _sesion = new ServicioSesion(configuracion, bucle, transporte, _diario, new MemoriaDeSesion(datos, Registro), _paridad,
            () => _manifiesto ?? throw new InvalidOperationException("El manifiesto de paridad aun no esta calculado."), Registro);
        _almacen = new AlmacenBlobsEnDisco(Path.Combine(datos, "blobs"), bucle.Reloj, Registro);
        _blobs = new TransferenciaDeBlobs(_almacen, _sesion, bucle, configuracion.Tiempos, Registro);
        Libro = new LibroDePartida();
        _diario.Registrar(Libro);
        Partida = new CoordinadorDePartida(_sesion, _diario, Libro, _almacen, _blobs, new EmpaquetadorDePerfil(bucle.Reloj, Registro), bucle,
            Registro, juego, configuracion.Contenido?.CarpetaPerfil ?? "", Path.Combine(datos, "respaldos-perfil"), configuracion.Tiempos,
            configuracion.PublicarAlAdmitir);

        // [E3a] La expedicion cooperativa: su parte lenta va en el registro ordenado (maquina 0x03) y la rapida por
        // mensajes del grupo 0x4. Sin expedicion abierta no hace nada.
        LibroDeExpedicion = new LibroDeExpedicion();
        _diario.Registrar(LibroDeExpedicion);
        Expedicion = new CoordinadorDeExpedicion(_sesion, _diario, LibroDeExpedicion, Partida, bucle, Registro, juego, configuracion.Tiempos,
            configuracion.Expedicion);

        // [E2] Durante un trasplante la presencia dice «Cargando» (lo pone el coordinador, no la pantalla del juego:
        // por el camino pasa por el menu y por la pantalla de carga); al acabar vuelve a salir del juego.
        Partida.AlEmpezarAInstalar += _ =>
        {
            if (!_enCirco) _sesion.Presencia.PublicarLocal(EstadoJugador.Cargando, null, []);
        };
        Partida.AlInstalar += (_, _, _) =>
        {
            if (_juego is not null && !_enCirco && !_detenido) PublicarPresenciaDelJuego(_juego.Estado);
        };

        _sesion.Registrar(_blobs);
        _sesion.Registrar(Partida);
        _sesion.Registrar(Expedicion);
        _sesion.Observar(this);
    }

    internal ConfiguracionDemonio Configuracion { get; }
    public IRegistro Registro { get; }
    public IBucle Bucle { get; }
    public ISesion Sesion => _sesion;
    public IAlmacenBlobs Almacen => _almacen;
    public ITransferenciaDeBlobs Blobs => _blobs;
    public IDiario Diario => _diario;
    public LibroDePartida Libro { get; }
    public CoordinadorDePartida Partida { get; }

    /// <summary>[E3a] La expedicion cooperativa por decisiones (docs\DISENO-EXPEDICION.md).</summary>
    public CoordinadorDeExpedicion Expedicion { get; }

    public LibroDeExpedicion LibroDeExpedicion { get; }

    /// <summary>El manifiesto de paridad de esta maquina (null hasta <see cref="IniciarAsync"/>).</summary>
    public MsjManifiestoParidad? Manifiesto => _manifiesto;

    /// <summary>Como Guardian: donde se escucha de verdad (con el puerto efimero ya resuelto).</summary>
    public PuntoFinal? EscuchandoEn => _sesion.EscuchandoEn;

    /// <summary>Calcula el manifiesto de paridad (fuera del bucle), recupera el registro y arranca la sesion.
    /// Lanza si la configuracion no vale o si no se puede escuchar (<see cref="TransporteException"/>).</summary>
    public async Task IniciarAsync(CancellationToken cancelacion = default)
    {
        if (_iniciado) throw new InvalidOperationException("El demonio ya esta iniciado.");
        if (string.IsNullOrWhiteSpace(Configuracion.CarpetaDeDatos))
            throw new InvalidOperationException("Falta la carpeta de datos del demonio (CarpetaDeDatos): cada demonio necesita la suya.");
        if (CarpetasProhibidas.EstaProhibida(Configuracion.CarpetaDeDatos, out var motivo)) throw new InvalidOperationException(motivo);
        _iniciado = true;
        _buclePropio?.Iniciar();

        // PESADO (lee y resume el ejecutable y todos los mods): fuera del bucle.
        var origen = Configuracion.Contenido ?? new OrigenContenido();
        var manifiesto = await Task.Run(() => _paridad.CalcularManifiesto(origen, cancelacion), cancelacion).ConfigureAwait(false);

        await Bucle.EncolarAsync(() =>
        {
            _manifiesto = manifiesto;
            var recuperado = _diario.Recuperar();
            Registro.Info(Comp, "DEMONIO_INICIADO",
                $"Modo {Configuracion.Modo}, jugador «{Configuracion.NombreJugador}», datos en «{Configuracion.CarpetaDeDatos}», " +
                $"perfil «{Partida.CarpetaPerfil}», juego {(_juego is null ? "ninguno" : _juego.GetType().Name)}. Registro: {recuperado.Detalle}.");
            if (_juego is not null)
            {
                _juego.AlCambiarEstado += AlCambiarElJuego;
                PublicarPresenciaDelJuego(_juego.Estado);
            }

            _sesion.Iniciar();
            Partida.Iniciar();
            Expedicion.Iniciar();
        }).ConfigureAwait(false);
    }

    /// <summary>Publica la carpeta de perfil como la partida vigente (solo el Guardian). Se puede llamar desde cualquier hilo.</summary>
    public Task<ResultadoDePublicacion> PublicarPerfilAsync(string etiqueta = "") =>
        Bucle.EncolarAsync(() => Partida.PublicarAsync(etiqueta)).Unwrap();

    /// <summary>Despedida ordenada: ADIOS, cierre de conexiones y parada del bucle propio.</summary>
    public async Task DetenerAsync(MotivoAdios motivo = MotivoAdios.Apagado)
    {
        if (!_iniciado || _detenido) return;
        _detenido = true;
        await Bucle.EncolarAsync(() =>
        {
            if (_juego is not null) _juego.AlCambiarEstado -= AlCambiarElJuego;
            Expedicion.Detener();
            Partida.Detener();
            _sesion.Detener(motivo);
            _transporte.Dispose(); // lo encolado (el ADIOS) sale antes del cierre
            Registro.Info(Comp, "DEMONIO_DETENIDO", $"Motivo: {motivo}.");
        }).ConfigureAwait(false);

        // Antes de dejar morir el proceso: que los pares hayan leido la despedida (con tope).
        if (_transporteTcp is not null)
            await Task.WhenAny(_transporteTcp.CierresPendientes, Task.Delay(TimeSpan.FromSeconds(3))).ConfigureAwait(false);
        _buclePropio?.Detener();
    }

    /// <summary>Debe poder llamarse sin haber iniciado nada. Si el demonio sigue vivo, lo detiene (con tope de tiempo).</summary>
    public void Dispose()
    {
        if (_iniciado && !_detenido)
        {
            if (_buclePropio is not null)
            {
                try
                {
                    DetenerAsync().Wait(TimeSpan.FromSeconds(8));
                }
                catch (AggregateException)
                {
                    // Apagando: lo que falle aqui ya no se puede arreglar.
                }
            }
            else
            {
                // Bucle ajeno (pruebas): quien llama ES el hilo del bucle.
                _detenido = true;
                if (_juego is not null) _juego.AlCambiarEstado -= AlCambiarElJuego;
                Expedicion.Detener();
                Partida.Detener();
                _transporte.Dispose();
            }
        }

        _buclePropio?.Dispose();
    }

    // -----------------------------------------------------------------------------------------------------
    // El juego: presencia y regla del Circus
    // -----------------------------------------------------------------------------------------------------

    private void AlCambiarElJuego(EstadoJuego estado)
    {
        if (_detenido) return;

        // Regla 2 de AGENTS.md: si el jugador entra en el Butcher's Circus, el cooperativo se desactiva solo
        // (ADIOS con motivo Circo) y vuelve cuando sale.
        if (estado.EnCirco && !_enCirco)
        {
            _enCirco = true;
            Registro.Aviso(Comp, "CIRCO", "El jugador ha entrado en el Butcher's Circus: el cooperativo se retira de la partida.");
            _sesion.Detener(MotivoAdios.Circo);
            return;
        }

        if (!estado.EnCirco && _enCirco)
        {
            _enCirco = false;
            Registro.Info(Comp, "CIRCO_FIN", "El jugador ha salido del Circus: el cooperativo vuelve a la partida.");
            PublicarPresenciaDelJuego(estado);
            _sesion.Iniciar();
            return;
        }

        if (!_enCirco && !Partida.Instalando) PublicarPresenciaDelJuego(estado);
    }

    private void PublicarPresenciaDelJuego(EstadoJuego estado)
    {
        EstadoJugador? donde = estado.Pantalla switch
        {
            PantallaJuego.SinJuego => EstadoJugador.SinJuego,
            PantallaJuego.Menu => EstadoJugador.Menu,
            PantallaJuego.Pueblo => EstadoJugador.Pueblo,
            PantallaJuego.Mazmorra or PantallaJuego.Combate => EstadoJugador.EnMazmorra,
            PantallaJuego.Desconocida => EstadoJugador.Desconocido,
            _ => null, // cargando o en el Circus: se deja lo ultimo publicado
        };
        if (donde is { } estadoJugador) _sesion.Presencia.PublicarLocal(estadoJugador, null, []);
    }

    // -----------------------------------------------------------------------------------------------------
    // IObservadorDeSesion: lo que la sesion cuenta y a quien le importa
    // -----------------------------------------------------------------------------------------------------

    void IObservadorDeSesion.AlCambiarEstado(EstadoSesion anterior, EstadoSesion nuevo, Termino termino, IdJugador guardian)
    {
    }

    void IObservadorDeSesion.AlAdmitir(IdJugador jugador)
    {
        Expedicion.AlAdmitir(jugador); // antes: con expedicion abierta, el alta la sincroniza ella y la partida no publica sola
        Partida.AlAdmitir(jugador);
    }

    void IObservadorDeSesion.AlPerder(IdJugador jugador, MotivoCaida motivo)
    {
        _blobs.AlPerderJugador(jugador);
        Partida.AlPerder(jugador);
        Expedicion.AlPerder(jugador);
    }

    void IObservadorDeSesion.AlSerRechazado(MsjRechazo rechazo, MsjVeredictoParidad? veredicto)
    {
    }
}
