using System.Collections.Concurrent;
using System.Globalization;
using System.Text.RegularExpressions;
using DDCoop.Juego;

namespace DDCoop.Demonio;

/// <summary>
/// [E2] <see cref="IJuego"/> DE VERDAD: el juego real visto desde el demonio, sobre <c>DDCoop.Juego</c>
/// (<see cref="IJuegoControlado"/>; el de verdad es <see cref="JuegoEnMarcha"/>, que sale de
/// <see cref="LanzadorCooperativo.Lanzar"/>). Vive en el demonio y no en un proyecto aparte porque es pegamento: no
/// sabe nada del juego (eso es <c>DDCoop.Juego</c>) ni de la red; solo traduce contratos y pone HILOS y PLAZOS.
///
/// HILOS (docs\DISENO-DEMONIO.md, seccion 15):
///  - HILO DE TRABAJO propio (<c>ddcoop-juego</c>): TODA operacion sobre el juego corre ahi, de una en una. Tardan
///    (entrar en la campana: de 23 a 83 s) y el bucle del demonio no puede pararse: si se parara no saldrian los
///    latidos y el anfitrion daria por caido al que esta cargando.
///  - VIGIA (<c>ddcoop-juego-vigia</c>): cada 250 ms lee lo nuevo del registro del juego y, si cambia la pantalla o
///    el proceso muere, ENCOLA en el bucle el nuevo <see cref="Estado"/> y <see cref="AlCambiarEstado"/>.
///  - Las tareas que devuelve terminan en el hilo de trabajo; quien las espera desde el bucle reanuda en el bucle.
/// PLAZOS: cada operacion larga lleva el suyo (<see cref="Tiempos"/>: <c>PlazoDeReposo</c>,
/// <c>PlazoDeSalidaAlMenu</c>, <c>PlazoDeCarga</c>) y ademas mira la cancelacion entre pasos.
/// SOLTAR EL PERFIL = CERRAR EL JUEGO, NO SALIR AL MENU [MEDIDO con e2e_h2 el 2026-10-05, dos veces]: el juego
/// guarda EN MEMORIA la cabecera de la campana (si esta en una incursion o en el pueblo) y no la relee al volver a
/// entrar desde el menu. Con la carpeta cambiada por debajo (pueblo -> mazmorra), tanto recien arrancado como tras
/// entrar en su pueblo y salir al menu, al entrar cargo el PUEBLO y QUITO del disco los ficheros de la incursion.
/// «Salir al menu, cambiar la carpeta y entrar» solo esta medido bien de mazmorra a mazmorra (prueba E de
/// DDCoop.Juego). Por eso <see cref="SoltarPerfilAsync"/> CIERRA el juego (WM_CLOSE; nunca se mata) y
/// <see cref="CargarPerfilAsync"/> lo vuelve a LANZAR (unos 5 s) con la carpeta nueva ya en disco, y entra: en
/// total 18 s medidos, menos que por el menu. Mientras esta cerrado <see cref="Estado"/> dice «conectado,
/// cargando», no «sin juego».
/// ERRORES: todo sale como <see cref="JuegoException"/> (o cancelacion).
/// EL CIRCUS: con lo que se sabe hoy NO se detecta (<see cref="PantallaJuego.Circo"/> no sale nunca de aqui).
/// </summary>
public sealed partial class JuegoReal : IJuego, IDisposable
{
    private const string Comp = "juego";

    private readonly IRegistro _registro;
    private readonly Tiempos _tiempos;
    private readonly Func<Action<string>, IJuegoControlado> _lanzar;
    private readonly BlockingCollection<Action> _cola = new();
    private readonly ManualResetEventSlim _fin = new(false);
    private readonly ManualResetEventSlim _sondearYa = new(false);
    private readonly Thread _trabajo;
    private Thread? _vigia;
    private IBucle? _bucle;
    private volatile IJuegoControlado? _juego;
    private volatile EstadoJuego _estado = EstadoJuego.SinJuego;
    private (bool Vivo, PantallaDelJuego Pantalla) _ultimoVisto = (false, PantallaDelJuego.Desconocida);
    private int _trabajando;
    private long _ultimaIdentificacionMs;
    private bool _desechado;

    // Solo las toca el hilo de trabajo (salvo _reiniciando, que el vigia lee).
    private volatile bool _reiniciando;          // el juego esta CERRADO a proposito, a mitad de un trasplante
    private bool _retenidaDeseada;               // como quiere el demonio la entrada (se reaplica al juego relanzado)
    private string _carpetaPerfil = "";
    private Action<string> _progreso = static _ => { };

    /// <param name="lanzar">Lanza el juego y lo devuelve ya manejable (recibe por donde contar el progreso). Se
    /// llama UNA vez, en el hilo de trabajo, desde <see cref="ArrancarAsync"/>.</param>
    public JuegoReal(IRegistro registro, Tiempos tiempos, Func<Action<string>, IJuegoControlado> lanzar)
    {
        _registro = registro;
        _tiempos = tiempos;
        _lanzar = lanzar;
        _trabajo = new Thread(Trabajar) { IsBackground = true, Name = "ddcoop-juego" };
        _trabajo.Start();
    }

    /// <summary>El bucle del demonio, donde se disparan los eventos. Antes de <see cref="ArrancarAsync"/>.</summary>
    public void Enlazar(IBucle bucle) => _bucle = bucle;

    public EstadoJuego Estado => _estado;

    public event Action<EstadoJuego>? AlCambiarEstado;

    // -----------------------------------------------------------------------------------------------------
    // [E3b] LA EXPEDICION POR DECISIONES sobre el juego real (docs\DISENO-EXPEDICION.md, secciones 9 y 14)
    // -----------------------------------------------------------------------------------------------------
    // PUNTOS: el vigia sondea el juego (IJuegoControlado.Sondear: memoria + registro + disco quietos) y, cuando se
    // PARA en un punto nuevo, lee los generadores (agente) y la huella de estado (partida en disco, codec DSON) y lo
    // anuncia en el bucle. CAPTURA: FijarCapturaAsync pone la porteria por zonas del agente; el vigia recoge lo que
    // el jugador CONFIRMO (retenido, sin ejecutar), lo interpreta (habilidad por id y ranura, objetivo por guid y
    // rango | pasar) y, solo si no hay duda, lo entrega; si la hay, avisa y vuelve a dejar decidir: nunca adivina.
    // APLICAR: por sintesis de entrada (eventos propios del agente), verificado por el registro y por la memoria.

    public event Action<AccionCapturada>? AlCapturarAccion;
    public event Action<PuntoDeExpedicion>? AlLlegarAPunto;

    /// <summary>[E3b] SIN IMPLEMENTAR: no se detecta todavia que el juego no puede seguir el paso (pantalla de carga
    /// fuera de un trasplante, asercion, agente sin contestar); no se dispara nunca.</summary>
#pragma warning disable CS0067
    public event Action<PausaDeJuego>? AlCambiarPausa;
#pragma warning restore CS0067

    /// <summary>[E3b] El jugador confirmo algo en su turno y NO se pudo interpretar con seguridad: no se manda nada
    /// (el porque, para una persona). La captura vuelve a quedar puesta. En el bucle.</summary>
    public event Action<string>? AlNoInterpretar;

    /// <summary>[E3b] Si no es null, cada punto anunciado deja ahi un fichero con el resumen del tramo y la forma
    /// canonica de la partida (para comparar dos juegos campo a campo cuando una barrera difiere: B-3 «trazas A/B»).</summary>
    public string? CarpetaDeTrazas { get; set; }

    /// <summary>[Modo manual, X-10] Con true, durante una expedicion el vigia recoge del agente lo que el JUGADOR ha
    /// hecho con su raton y su teclado (orden <c>vistos</c>: cada evento con si paso o se anulo) y lo cuenta por
    /// <see cref="AlVerEntrada"/>; y cada clic retenido como confirmacion sale por <see cref="AlRetenerConfirmacion"/>
    /// con lo que se interpreto de el. Es solo para MIRAR: no cambia nada de lo que la expedicion hace.</summary>
    public bool VerEntradaDelJugador { get; set; }

    /// <summary>[Modo manual] (modo de la porteria al recogerlos, heroe en captura, eventos tal cual los describe el
    /// agente: <c>boton_abajo:1:640,400:anulado</c>, <c>tecla_abajo:31:paso</c>...). En el bucle.</summary>
    public event Action<string, int, IReadOnlyList<string>>? AlVerEntrada;

    /// <summary>[Modo manual] Un clic del jugador RETENIDO como confirmacion: lo retenido, la accion que salio de el
    /// (null si no se pudo interpretar) y, si no, el porque. En el bucle, ANTES de entregar la accion.</summary>
    public event Action<ConfirmacionRetenida, AccionIncursion?, string>? AlRetenerConfirmacion;

    private sealed record PuntoAnunciado(string Clave, PuntoDeExpedicion Punto);

    private volatile CapturaDeTurno _capturaDeseada = CapturaDeTurno.Libre;   // la fija el hilo de trabajo; el vigia la lee
    private volatile PuntoAnunciado? _ultimoPunto;                           // lo escribe el vigia
    private ulong _numeroDePunto;                                            // solo el vigia; crece siempre, tambien tras relanzar
    private volatile string? _derivaTrasSellar;                              // SOLO PRUEBAS: fallo provocado para la siguiente accion
    private volatile bool _tragarSiguiente;                                  // SOLO PRUEBAS
    private readonly LoContadoALaApp _contadoALaApp = new();                 // [M1/m1, D10] lo ultimo contado (lo apunta el vigia; se olvida al cargar)

    /// <summary>[Paquete, M1 y m1] En un punto de la expedicion ha cambiado algo de lo que la App necesita para contar en
    /// llano: el orden del grupo (en combate, el del combate), que enemigo es cada numero o donde queda cada sala. Solo lo
    /// que cambia (<see cref="FormacionParaLaApp"/>). En el bucle, ANTES de <see cref="AlLlegarAPunto"/>.</summary>
    public event Action<LineasParaLaApp>? AlContarALaApp;

    private bool EnExpedicion => _capturaDeseada.Modo != ModoDeCaptura.Libre;

    public Task<PuntoDeExpedicion?> ConsultarPuntoAsync(CancellationToken cancelacion = default) =>
        Encolar<PuntoDeExpedicion?>("punto", () =>
        {
            var juego = _juego;
            if (juego is null || _reiniciando || !juego.Situacion().Vivo) return null;
            var vigente = juego.PuntoVigente();
            var ultimo = _ultimoPunto;
            if (vigente is null || ultimo is null || ultimo.Clave != vigente.Clave) return null;   // en transito, o aun sin anunciar
            var azar = AConjunto(juego.LeerAzar());
            return ultimo.Punto with { Azar = azar, Estado = PartidaEnDisco.Huella(juego.CarpetaPerfil, azar[ConjuntoDeAzar.Nombres.Battle] ?? 0) };
        }, exigirJuego: false, cancelacion);

    public Task FijarCapturaAsync(CapturaDeTurno captura, CancellationToken cancelacion = default) =>
        Encolar("captura", () =>
        {
            _capturaDeseada = captura;
            if (!_reiniciando && _juego is { } juego && juego.Situacion().Vivo) PonerPorteria(juego, captura);   // cerrado: al relanzarlo
            _registro.Traza(Comp, "CAPTURA", $"{captura.Modo}{(captura.Actor is { } a ? " " + a : "")}: {captura.Motivo}");
            _sondearYa.Set();
            return true;
        }, exigirJuego: false, cancelacion);

    private static void PonerPorteria(IJuegoControlado juego, CapturaDeTurno captura) =>
        juego.FijarPorteria(captura.Modo switch
        {
            ModoDeCaptura.Libre => "libre",
            ModoDeCaptura.Captura => captura.Actor is null ? "mazmorra" : "captura",   // [H4b] actor null = el LIDER navega
            _ => "retenida",
        }, captura.Actor?.Valor ?? 0);

    /// <summary>SOLO PRUEBAS (orden «fallo» de la consola): la SIGUIENTE accion que se aplique en este juego sale mal
    /// a proposito. <c>derivar &lt;generador&gt;</c> = justo despues de sellar, ese generador recibe basura (una tirada
    /// que en los demas juegos no hubo); <c>tragar</c> = la accion se da por aplicada sin tocar el juego.</summary>
    public void ProvocarFallo(string cual, string generador = "")
    {
        if (cual == "tragar") _tragarSiguiente = true;
        else if (cual == "derivar" && ConjuntoDeAzar.NombreValido(generador)) _derivaTrasSellar = generador;
        else throw new ArgumentException("fallo derivar <generador> | fallo tragar");
    }

    // --- vigia: puntos y capturas ---

    private void SondearPunto(IJuegoControlado juego)
    {
        PuntoVisto? visto;
        try
        {
            visto = juego.Sondear();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return;                                                 // el agente no contesta ahora: en la vuelta siguiente
        }

        if (visto is null) return;
        var azar = ConjuntoDeAzar.Vacio;
        var estado = HuellaDeEstado.Ninguna;
        List<string>? volcado = CarpetaDeTrazas is null ? null : new List<string>();
        List<string>? contadores = CarpetaDeTrazas is null ? null : new List<string>();
        string fallo = "";
        for (var intento = 0; intento < 3; intento++)
        {
            try
            {
                azar = AConjunto(juego.LeerAzar());
                volcado?.Clear();
                contadores?.Clear();
                estado = PartidaEnDisco.Huella(juego.CarpetaPerfil, azar[ConjuntoDeAzar.Nombres.Battle] ?? 0, volcado, contadores);
                fallo = "";
                break;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                fallo = ex.Message;
                Thread.Sleep(100);
            }
        }

        var clase = AClaseDePunto(visto.Clase);
        bool conActor = clase is ClaseDePunto.TurnoDeHeroe or ClaseDePunto.TurnoDeCampamento;
        var punto = new PuntoDeExpedicion(++_numeroDePunto, clase, conActor ? new UidHeroe(visto.Heroe) : null, azar,
            new ResumenDeTramo(SeguimientoDeCombate.EsquemaDelResumen, visto.Resumen), estado) { Descripcion = visto.Descripcion };
        _ultimoPunto = new PuntoAnunciado(visto.Clave, punto);
        Trazar(punto, visto, volcado, contadores);
        var paraLaApp = ContarALaApp(juego, clase);
        var bucle = _bucle;
        if (bucle is null) return;
        bucle.Encolar(() =>
        {
            if (fallo.Length > 0) _registro.Error(Comp, "PUNTO_A_MEDIAS", $"Punto {punto.Numero}: no se pudieron leer los generadores o la partida ({fallo}); la barrera lo cantara.");
            _registro.Info(Comp, "PUNTO", $"{punto.Numero}: {punto.Clase}{(punto.Actor is { } a ? " " + a : "")}, {punto.Descripcion}; tramo {punto.Resumen}; estado {punto.Estado}; azar {punto.Azar}.");
            if (!paraLaApp.Vacia) AlContarALaApp?.Invoke(paraLaApp);
            AlLlegarAPunto?.Invoke(punto);
        });
    }

    /// <summary>[M1/m1] Lo que ha cambiado para la App en este punto (en el vigia). Nunca falla: es solo para contar las cosas
    /// en llano; si algo no se puede leer, no se cuenta.</summary>
    private LineasParaLaApp ContarALaApp(IJuegoControlado juego, ClaseDePunto clase)
    {
        // [D10] La vuelta se toma ANTES de leer el juego: si la cola carga una partida mientras tanto, lo leido no se apunta
        // como contado y el primer punto tras la carga lo vuelve a contar todo (LoContadoALaApp).
        var vuelta = _contadoALaApp.Vuelta;
        try
        {
            var enCombate = clase is ClaseDePunto.TurnoDeHeroe or ClaseDePunto.FinDeCombate;
            var ahora = FormacionParaLaApp.Calcular(clase, enCombate ? juego.Formacion() : null, enCombate ? null : PartidaEnDisco.Mapa(juego.CarpetaPerfil));
            return _contadoALaApp.Anotar(ahora, vuelta);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return LineasParaLaApp.Nada;
        }
    }

    /// <summary>[H4b] De la parada que ve DDCoop.Juego a la clase de punto del contrato (seccion 9 punto 1).</summary>
    internal static ClaseDePunto AClaseDePunto(ClaseDeParada c) => c switch
    {
        ClaseDeParada.TurnoDeHeroe => ClaseDePunto.TurnoDeHeroe,
        ClaseDeParada.FinDeCombate => ClaseDePunto.FinDeCombate,
        ClaseDeParada.CuriosidadPendiente => ClaseDePunto.CuriosidadPendiente,
        ClaseDeParada.TrampaPendiente => ClaseDePunto.TrampaPendiente,
        ClaseDeParada.ObstaculoPendiente => ClaseDePunto.ObstaculoPendiente,
        ClaseDeParada.HambrePendiente => ClaseDePunto.HambrePendiente,
        ClaseDeParada.BotinPendiente => ClaseDePunto.BotinPendiente,
        ClaseDeParada.TurnoDeCampamento => ClaseDePunto.TurnoDeCampamento,
        ClaseDeParada.DescansoDeCampamento => ClaseDePunto.DescansoDeCampamento,
        ClaseDeParada.Pueblo => ClaseDePunto.Pueblo,
        _ => ClaseDePunto.Reposo,
    };

    private void Trazar(PuntoDeExpedicion punto, PuntoVisto visto, List<string>? volcado, List<string>? contadores)
    {
        if (CarpetaDeTrazas is not { } carpeta || volcado is null) return;
        try
        {
            Directory.CreateDirectory(carpeta);
            var lineas = new List<string>
            {
                $"# punto {punto.Numero} clave {visto.Clave}: {punto.Clase} {punto.Actor?.ToString() ?? "-"} | {punto.Descripcion}",
                $"# azar {punto.Azar}",
                $"# resumen e{punto.Resumen.Esquema} {punto.Resumen.Huella.AHex()} ({punto.Resumen.Lineas.Count} lineas)",
                $"# estado {punto.Estado}",
                "## RESUMEN DEL TRAMO",
            };
            lineas.AddRange(punto.Resumen.Lineas);
            // Fuera de la huella de estado (suben con cada carga): solo para poder MEDIR si dos juegos los llevan iguales.
            lineas.Add("## CONTADORES DE GUID (no entran en la huella de estado)");
            if (contadores is not null) lineas.AddRange(contadores);
            lineas.Add("## PARTIDA (forma canonica)");
            lineas.AddRange(volcado.Select(l => l.Length > 400 ? l[..400] + $"...({l.Length})" : l));
            File.WriteAllLines(Path.Combine(carpeta, $"punto-{punto.Numero:0000}.txt"), lineas);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // las trazas son un diagnostico: si no se pueden escribir, la expedicion sigue
        }
    }

    private void SondearCaptura(IJuegoControlado juego)
    {
        var captura = _capturaDeseada;
        if (captura.Modo != ModoDeCaptura.Captura) return;
        if (captura.Actor is not { } actor)
        {
            SondearCapturaDeMazmorra(juego, captura);                 // [H4b] el LIDER confirma una orden de mazmorra
            return;
        }
        IReadOnlyList<ConfirmacionRetenida> retenidas;
        try
        {
            retenidas = juego.SacarConfirmaciones();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return;
        }

        if (retenidas.Count == 0) return;
        var c = retenidas[^1];                                      // una confirmacion, una intencion: vale la ultima
        AccionIncursion? accion = null;
        string porque;
        try
        {
            (accion, porque) = Interpretar(juego, c, actor);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            porque = "no se pudo leer la formacion o la partida: " + ex.Message;
        }

        var bucle = _bucle;
        if (VerEntradaDelJugador)
        {
            // [Modo manual] Lo retenido y lo que se saco de ello, para quien mire (antes que la accion misma). Si
            // hubo mas de una confirmacion en el mismo sondeo, las anteriores se cuentan como descartadas.
            var (vista, interpretada, razon) = (c, accion, porque);
            var descartadas = retenidas.Take(retenidas.Count - 1).ToArray();
            bucle?.Encolar(() =>
            {
                foreach (var d in descartadas) AlRetenerConfirmacion?.Invoke(d, null, "hubo otra confirmacion despues en el mismo instante: vale la ultima.");
                AlRetenerConfirmacion?.Invoke(vista, interpretada, razon);
            });
        }

        if (accion is not null)
        {
            var entregada = new AccionCapturada(accion, ConjuntoDeAzar.Vacio, _estado.Pulso) { Turno = captura.Turno };
            bucle?.Encolar(() =>
            {
                _registro.Info(Comp, "ACCION_CAPTURADA", $"{accion.Describir()} (retenido: clic en {c.Zona} ({c.X},{c.Y}), habilidad «{c.Habilidad}», estado {c.Estado}). No se ha ejecutado.");
                AlCapturarAccion?.Invoke(entregada);
            });
            return;
        }

        // NO se adivina: no se manda nada, se avisa y el jugador puede volver a decidir (la porteria se quedo en
        // «retenida» al retener el clic: se vuelve a poner en captura si ese sigue siendo el turno).
        bucle?.Encolar(() =>
        {
            _registro.Aviso(Comp, "CAPTURA_NO_INTERPRETADA", $"Clic en {c.Zona} ({c.X},{c.Y}) de H{c.Heroe}: {porque} No se manda nada.");
            AlNoInterpretar?.Invoke(porque);
        });
        _ = Encolar("recapturar", () =>
        {
            if (ReferenceEquals(_capturaDeseada, captura) && !_reiniciando && _juego is { } vivo && vivo.Situacion().Vivo) PonerPorteria(vivo, captura);
            return true;
        }, exigirJuego: false, default);
    }

    /// <summary>[H4b] Lo que el LIDER confirmo en su juego (porteria en modo <c>mazmorra</c>): se interpreta con el mapa,
    /// la pantalla y la memoria; si sale una orden con sentido se entrega (con el turno del RAID_LEAD_GRANT); si no, se
    /// avisa y se vuelve a dejar decidir. Nunca adivina.</summary>
    private void SondearCapturaDeMazmorra(IJuegoControlado juego, CapturaDeTurno captura)
    {
        IReadOnlyList<ConfirmacionRetenida> retenidas;
        try
        {
            retenidas = juego.SacarConfirmaciones();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return;
        }

        if (retenidas.Count == 0) return;
        var c = retenidas[^1];
        AccionIncursion? accion = null;
        string porque;
        try
        {
            var (orden, razon) = juego.InterpretarConfirmacionDeMazmorra(c);
            porque = razon;
            accion = orden is null ? null : AAccion(orden);
            if (orden is not null && accion is null) porque = $"la orden «{orden}» no tiene traduccion al protocolo.";
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            porque = "no se pudo leer el mapa, la pantalla o la memoria: " + ex.Message;
        }

        var bucle = _bucle;
        if (VerEntradaDelJugador)
        {
            var (vista, interpretada, razon) = (c, accion, porque);
            bucle?.Encolar(() => AlRetenerConfirmacion?.Invoke(vista, interpretada, razon));
        }

        if (accion is not null)
        {
            var entregada = new AccionCapturada(accion, ConjuntoDeAzar.Vacio, _estado.Pulso) { Turno = captura.Turno };
            bucle?.Encolar(() =>
            {
                _registro.Info(Comp, "ACCION_CAPTURADA", $"{accion.Describir()} (lider: {c.Zona} ({c.X},{c.Y})). No se ha ejecutado.");
                AlCapturarAccion?.Invoke(entregada);
            });
            return;
        }

        bucle?.Encolar(() =>
        {
            _registro.Aviso(Comp, "CAPTURA_NO_INTERPRETADA", $"Lider: {c.Zona} ({c.X},{c.Y}): {porque} No se manda nada.");
            AlNoInterpretar?.Invoke(porque);
        });
        _ = Encolar("recapturar", () =>
        {
            if (ReferenceEquals(_capturaDeseada, captura) && !_reiniciando && _juego is { } vivo && vivo.Situacion().Vivo) PonerPorteria(vivo, captura);
            return true;
        }, exigirJuego: false, default);
    }

    /// <summary>[Modo manual] Recoge del agente lo que el jugador ha hecho desde la ultima vez (pasara o no) y lo
    /// cuenta. Solo con <see cref="VerEntradaDelJugador"/> y con un juego de verdad (el de pega no tiene agente).</summary>
    private void SondearEntrada(IJuegoControlado juego)
    {
        if (!VerEntradaDelJugador || juego is not JuegoEnMarcha enMarcha) return;
        string[] vistos;
        string modo = "?";
        int heroe = 0;
        try
        {
            // Los movimientos del raton solo se apuntan si se anularon (cierre total de la entrada, durante una carga):
            // pueden ser cientos y no dicen nada de lo que el jugador quiso hacer.
            vistos = enMarcha.Agente.Vistos().Where(v => !v.StartsWith("mover:", StringComparison.Ordinal)).ToArray();
            if (vistos.Length == 0) return;
            var porteria = enMarcha.Agente.Porteria();
            modo = porteria.GetValueOrDefault("modo", "?");
            _ = int.TryParse(porteria.GetValueOrDefault("heroe", "0"), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out heroe);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return;                                                 // el agente no contesta ahora: en la vuelta siguiente
        }

        _bucle?.Encolar(() => AlVerEntrada?.Invoke(modo, heroe, vistos));
    }

    /// <summary>De lo RETENIDO a una intencion con sentido, o null y el porque. La habilidad sale de la MEMORIA en el
    /// instante del clic (fuente verificada), su ranura de la partida, y el objetivo de la zona pulsada cruzada con
    /// la formacion del registro.</summary>
    internal static (AccionIncursion? Accion, string Porque) Interpretar(IJuegoControlado juego, ConfirmacionRetenida c, UidHeroe actor)
    {
        if (c.Heroe != actor.Valor) return (null, $"la confirmacion es del turno de H{c.Heroe} y ahora se espera a {actor}.");
        if (c.Zona == "pasar") return (AccionIncursion.DePasar(actor), "");
        if (c.Zona.Length != 2 || c.Zona[0] is not ('h' or 'm') || c.Zona[1] is < '1' or > '4') return (null, $"la zona «{c.Zona}» no es un actor ni la X de pasar.");
        var compilacion = juego.Compilacion;
        if (c.Estado != compilacion.BsObjetivo || c.Habilidad.Length == 0)
            return (null, "no habia ninguna habilidad elegida al pulsar (primero se elige: tecla 1..4 o su icono).");
        if (c.Habilidad == "move") return (null, "lo elegido era MOVER, que este hito no lleva (habilidad o pasar).");
        bool sobreHeroe = c.Zona[0] == 'h';
        int rango = c.Zona[1] - '0';
        var objetivo = juego.Formacion().FirstOrDefault(a => a.EsHeroe == sobreHeroe && a.Rangos.Contains(rango));
        if (objetivo is null) return (null, $"en el puesto {rango} de los {(sobreHeroe ? "heroes" : "monstruos")} no hay nadie segun el registro.");
        var ranuras = PartidaEnDisco.RanurasDe(juego.CarpetaPerfil, actor.Valor);
        int ranura = ranuras.ToList().IndexOf(c.Habilidad) + 1;
        if (ranura < 1 || ranura > 4)
            return (null, $"la habilidad elegida («{c.Habilidad}») no esta entre las equipadas de {actor} segun la partida ({string.Join(", ", ranuras)}).");
        if (c.Ranura != 0 && c.Ranura != ranura)
            return (null, $"el jugador eligio la ranura {c.Ranura}, pero la memoria dice «{c.Habilidad}», que es la ranura {ranura}.");
        var destino = sobreHeroe ? RefActor.DeHeroe(new UidHeroe(objetivo.Guid), (byte)objetivo.Rango) : RefActor.DeMonstruo(objetivo.Guid, (byte)objetivo.Rango);
        return (AccionIncursion.DeHabilidad(actor, ranura, c.Habilidad, destino), "");
    }

    /// <summary>[E3b] Lo que la memoria del juego dice del combate ahora (orden «combate» de la consola).</summary>
    public Task<LecturaDeCombate> CombateAsync() =>
        Encolar("combate", () => _juego!.LeerCombate(), exigirJuego: true, default);

    /// <summary>[E3b] Las habilidades equipadas de cada heroe, por ranura, segun la partida (orden «habilidades»).</summary>
    public Task<IReadOnlyDictionary<int, IReadOnlyList<string>>> HabilidadesAsync() =>
        Encolar("habilidades", () => PartidaEnDisco.Ranuras(_juego!.CarpetaPerfil), exigirJuego: true, default);

    /// <summary>[Modo manual] Nombre y clase de cada heroe del plantel, segun la partida (orden «heroes»).</summary>
    public Task<IReadOnlyDictionary<int, (string Nombre, string Clase)>> HeroesAsync() =>
        Encolar("heroes", () => PartidaEnDisco.Heroes(_juego!.CarpetaPerfil), exigirJuego: true, default);

    /// <summary>[H5b] Quien va en la expedicion, en orden de rango (1..4), segun la partida (<c>raid/party/heroes</c>);
    /// vacio fuera de una incursion. La App lo usa para no repartir el plantel entero del pueblo. [m1] EN COMBATE, el orden
    /// del combate (el del registro: una emboscada baraja el grupo y la partida no lo dice).</summary>
    public Task<IReadOnlyList<int>> GrupoAsync() =>
        Encolar("grupo", () =>
        {
            var juego = _juego!;
            if (juego.Situacion().EstadoCombate.Length > 0 && FormacionParaLaApp.GrupoDelCombate(juego.Formacion()) is { Count: > 0 } delCombate) return delCombate;
            return PartidaEnDisco.Mapa(juego.CarpetaPerfil)?.Incursion.Grupo ?? (IReadOnlyList<int>)[];
        }, exigirJuego: true, default);

    /// <summary>[E3b] Estado de la porteria por zonas del agente (orden «porteria» de la consola).</summary>
    public Task<IReadOnlyDictionary<string, string>> PorteriaAsync() =>
        Encolar<IReadOnlyDictionary<string, string>>("porteria", () => (_juego as JuegoEnMarcha)?.Agente.Porteria() ?? new Dictionary<string, string>(), exigirJuego: true, default);

    /// <summary>El juego lanzado (null hasta <see cref="ArrancarAsync"/> y mientras esta cerrado para un trasplante).</summary>
    public IJuegoControlado? Controlado => _juego;

    /// <summary>El juego se ha vuelto a lanzar (otro proceso, otro pid) a mitad de un trasplante. En el hilo de trabajo.</summary>
    public event Action<IJuegoControlado>? AlRelanzar;

    // -----------------------------------------------------------------------------------------------------
    // Arranque y cierre
    // -----------------------------------------------------------------------------------------------------

    /// <summary>LANZA el juego (proceso, agente dentro, parches) y lo deja en el menu. Desde cualquier hilo. Al
    /// terminar, <see cref="Estado"/> ya dice «conectado». Falla con <see cref="JuegoException"/> (el porque,
    /// para una persona): ejecutable que no esta en la tabla, Documentos redirigidos, el menu no llega...</summary>
    public Task ArrancarAsync(Action<string>? progreso = null) =>
        Encolar("arrancar", () =>
        {
            if (_juego is not null || _reiniciando) throw new JuegoException(CodigoErrorJuego.NoAhora, "El juego ya esta arrancado.");
            _progreso = progreso ?? (static _ => { });
            var juego = _lanzar(_progreso);
            juego.FijarLectorDeMapa(PartidaEnDisco.Mapa);            // [H4b] el mapa de la incursion, por el codec DSON
            _juego = juego;
            _carpetaPerfil = juego.CarpetaPerfil;
            var situacion = juego.Situacion();
            _ultimoVisto = (situacion.Vivo, situacion.Pantalla);
            _estado = Convertir(situacion, juego.CarpetaPerfil, 1);   // nadie escucha aun: se fija sin evento
            _registro.Info(Comp, "JUEGO_LANZADO", $"pid {juego.Pid}, {juego.Compilacion.Nombre}, perfil «{juego.CarpetaPerfil}», pantalla {situacion.Pantalla}.");
            _vigia = new Thread(Vigilar) { IsBackground = true, Name = "ddcoop-juego-vigia" };
            _vigia.Start();
            return true;
        }, exigirJuego: false, default);

    /// <summary>Cierra el juego con WM_CLOSE y espera (NUNCA lo mata). True si termino (o si no habia juego).</summary>
    /// <remarks>
    /// [E3b, defecto 1 de la verificacion de H2: «juego huerfano»] El cierre pasa SIEMPRE por la cola de trabajo (que
    /// es de un solo hilo): asi espera a lo que este en marcha (un trasplante que esta RELANZANDO el juego) y cierra lo
    /// que haya al llegarle el turno. Antes miraba <c>_juego</c> desde fuera: durante los ~5 s del relanzamiento era
    /// null, el demonio terminaba «sin juego» y el proceso recien lanzado se quedaba vivo. Ademas marca que el demonio
    /// SE APAGA: un «cargar» en marcha deja de entrar en la campana nada mas relanzar, y uno posterior ya no relanza.
    /// </remarks>
    public async Task<bool> CerrarAsync(TimeSpan plazo)
    {
        if (_desechado && _juego is null) return true;
        _apagando = true;
        bool cerrado, habia = false;
        try
        {
            cerrado = await Encolar("cerrar", () =>
            {
                var juego = _juego;
                if (juego is null) return true;                     // nunca se lanzo, o quedo cerrado para un trasplante que ya no se hara
                habia = true;
                return juego.Cerrar((int)plazo.TotalMilliseconds);
            }, exigirJuego: false, default).ConfigureAwait(false);
        }
        catch (JuegoException ex)
        {
            if (_juego is null) return true;                        // la cola ya esta soltada y no hay juego: nada que cerrar
            habia = true;
            _registro.Error(Comp, "JUEGO_SIN_CERRAR", ex.Message);
            cerrado = false;
        }

        HuboQueCerrar |= habia;
        if (habia)
            _registro.Anotar(cerrado ? NivelSuceso.Info : NivelSuceso.Error, Comp, cerrado ? "JUEGO_CERRADO" : "JUEGO_SIN_CERRAR",
                cerrado ? "El juego se cerro con normalidad." : "El juego NO se cerro en el plazo. No se fuerza: mirar su ventana.");
        _sondearYa.Set();
        return cerrado;
    }

    /// <summary>True si algun <see cref="CerrarAsync"/> encontro un juego que cerrar (lo cerrase o no).</summary>
    public bool HuboQueCerrar { get; private set; }

    private volatile bool _apagando;             // CerrarAsync ya se pidio: no se relanza ni se entra en ninguna campana

    public void Dispose()
    {
        if (_desechado) return;
        _desechado = true;
        _fin.Set();
        _cola.CompleteAdding();
        _juego?.Dispose();                                          // suelta recursos; NO cierra el juego
    }

    // -----------------------------------------------------------------------------------------------------
    // IJuego
    // -----------------------------------------------------------------------------------------------------

    public Task<EstadoJuego> ConsultarEstadoAsync(CancellationToken cancelacion = default) =>
        _juego is null
            ? Task.FromResult(EstadoJuego.SinJuego)
            : Encolar("estado", () => Convertir(_juego!.Situacion(), _juego.CarpetaPerfil, _estado.Pulso), exigirJuego: true, cancelacion);

    public Task<ConjuntoDeAzar> LeerAzarAsync(CancellationToken cancelacion = default) =>
        Encolar("leer-azar", () => AConjunto(_juego!.LeerAzar()), exigirJuego: true, cancelacion);

    public Task SellarAzarAsync(ConjuntoDeAzar azar, CancellationToken cancelacion = default) =>
        Encolar("sellar-azar", () =>
        {
            if (azar.Esquema != ConjuntoDeAzar.EsquemaActual)
                throw new JuegoException(CodigoErrorJuego.NoAhora, $"Conjunto de azar de esquema {azar.Esquema}: este demonio conoce el {ConjuntoDeAzar.EsquemaActual}.");
            var antes = _juego!.LeerAzar();
            _juego.SellarAzar(azar.Generadores.ToDictionary(g => g.Nombre, g => g.Estado, StringComparer.Ordinal));
            _registro.Info(Comp, "AZAR_SELLADO", $"Sellado {azar}; habia {AConjunto(antes)}.");
            return true;
        }, exigirJuego: true, cancelacion);

    /// <summary>[E3b] Aplica una accion ordenada: HABILIDAD (sobre monstruo, aliado, uno mismo o en area: se pulsa
    /// el primer objetivo) o PASAR. Vuelve al confirmarse el arranque en el registro. Mover, objeto y retirada EN COMBATE
    /// NO estan portados: <c>Aplicada</c> false con el porque. Las ordenes de MAZMORRA (fuera de combate: navegacion,
    /// eventos, acampada, objeto, retirada, fin) van a <c>AplicarOrdenDeMazmorra</c>.</summary>
    public Task<ResultadoAplicacion> AplicarAccionAsync(AccionIncursion accion, CancellationToken cancelacion = default) =>
        Encolar("aplicar", () =>
        {
            var juego = ExigirVivo();
            if (_tragarSiguiente)
            {
                _tragarSiguiente = false;
                _registro.Aviso(Comp, "FALLO_PROVOCADO", $"tragar: la accion «{accion.Describir()}» se da por aplicada SIN tocar el juego (prueba).");
                return new ResultadoAplicacion(true, ConjuntoDeAzar.Vacio, "");
            }

            if (_derivaTrasSellar is { } generador)
            {
                _derivaTrasSellar = null;
                var ahora = juego.LeerAzar();
                if (ahora.TryGetValue(generador, out var valor))
                {
                    uint basura = (uint)((ulong)valor * 48271 % 2147483646) + 1;      // otro estado valido (1..2^31-2)
                    juego.SellarAzar(new Dictionary<string, uint> { [generador] = basura });
                    _registro.Aviso(Comp, "FALLO_PROVOCADO", $"derivar: tras sellar, el generador {generador} pasa de {valor} a {basura} (prueba).");
                }
            }

            // [H4b] Las ORDENES DE MAZMORRA fuera de combate (navegacion, eventos, retirada, fin), por entrada sintetica
            // (DDCoop.Juego, JuegoEnMarchaMazmorra.cs). [H4c] Tambien la acampada (acampar con su racion, la habilidad de
            // cada heroe, el descanso), el objeto fuera de combate y desarmar o pisar una trampa vista.
            if (EsOrdenDeMazmorra(accion))
            {
                var orden = AOrden(accion);
                var rm = orden is null ? new ResultadoDeAplicar(false, false, $"«{accion.Describir()}» no tiene orden de mazmorra", 0)
                    : juego.AplicarOrdenDeMazmorra(orden);
                if (!rm.Aplicada) _registro.Aviso(Comp, "ACCION_SIN_APLICAR", $"{accion.Describir()}: {rm.Detalle} ({rm.Ms} ms).");
                else if (!rm.Verificada) _registro.Aviso(Comp, "ACCION_SIN_VERIFICAR", $"{accion.Describir()}: {rm.Detalle} ({rm.Ms} ms).");
                else _registro.Info(Comp, "ORDEN_DE_MAZMORRA_EN_EL_JUEGO", $"{accion.Describir()}: {rm.Detalle} ({rm.Ms} ms).");
                return new ResultadoAplicacion(rm.Aplicada, ConjuntoDeAzar.Vacio, rm.Detalle);
            }

            if (accion.Actor is not { } actor) return new ResultadoAplicacion(false, ConjuntoDeAzar.Vacio, "La accion no dice que heroe actua.");

            ResultadoDeAplicar r = accion.Tipo switch
            {
                TipoAccion.Habilidad => juego.AplicarHabilidad(actor.Valor, accion.Cantidad, accion.IdContenido,
                    accion.Objetivos.Select(o => new ObjetivoDeAccion(o.Bando == BandoActor.Heroe, o.Valor, o.Rango)).ToArray()),
                TipoAccion.Pasar => juego.AplicarPasar(actor.Valor),
                _ => new ResultadoDeAplicar(false, false, $"aplicar «{accion.Tipo}» no esta portado al juego real (este hito lleva habilidad y pasar)", 0),
            };
            if (!r.Aplicada) _registro.Aviso(Comp, "ACCION_SIN_APLICAR", $"{accion.Describir()}: {r.Detalle} ({r.Ms} ms).");
            else if (!r.Verificada) _registro.Aviso(Comp, "ACCION_SIN_VERIFICAR", $"{accion.Describir()}: {r.Detalle} ({r.Ms} ms).");
            else _registro.Info(Comp, "ACCION_EN_EL_JUEGO", $"{accion.Describir()}: ejecutada y verificada en memoria ({r.Ms} ms).");
            return new ResultadoAplicacion(r.Aplicada, ConjuntoDeAzar.Vacio, r.Detalle);
        }, exigirJuego: true, cancelacion);

    /// <summary>[H4b] De la orden del protocolo a la orden de mazmorra que entiende DDCoop.Juego (null si no lo es).</summary>
    internal static OrdenDeMazmorra? AOrden(AccionIncursion a) => a.Tipo switch
    {
        TipoAccion.IrASala => new OrdenDeMazmorra("ir", a.Opcion),
        TipoAccion.AndarHasta => new OrdenDeMazmorra("andar", Cantidad: a.Cantidad),
        TipoAccion.Puerta => new OrdenDeMazmorra("puerta"),
        TipoAccion.Curio => new OrdenDeMazmorra("curio", a.Opcion, a.IdContenido),
        TipoAccion.Trampa => new OrdenDeMazmorra("trampa", a.Opcion),
        TipoAccion.Obstaculo => new OrdenDeMazmorra("obstaculo", a.Opcion),
        TipoAccion.Hambre => new OrdenDeMazmorra("hambre", a.Opcion),
        TipoAccion.Botin => new OrdenDeMazmorra("botin", a.Opcion),
        TipoAccion.Antorcha => new OrdenDeMazmorra("antorcha", a.Opcion, Cantidad: a.Cantidad),
        TipoAccion.Objeto when a.Actor is null => new OrdenDeMazmorra("objeto", Contenido: a.IdContenido, Heroe: a.Objetivos.Count > 0 ? a.Objetivos[0].Valor : 0),
        TipoAccion.Campamento when a.Actor is null => new OrdenDeMazmorra(a.Opcion == "rest" ? "descanso" : "acampar", Cantidad: a.Cantidad),
        TipoAccion.Campamento => new OrdenDeMazmorra("campamento", Contenido: a.IdContenido, Heroe: a.Actor!.Value.Valor,
            Objetivo: a.Objetivos.Count > 0 ? a.Objetivos[0].Valor : 0),
        TipoAccion.Retirada when a.Actor is null => new OrdenDeMazmorra("retirar"),
        TipoAccion.FinDeMision => new OrdenDeMazmorra("fin"),
        _ => null,
    };

    /// <summary>[H4b] Al reves: lo que el lider confirmo en su juego, como orden del protocolo (identificadores, nunca
    /// coordenadas: la sala por su id, la curiosidad «aqui» = la que hay junto al grupo).</summary>
    internal static AccionIncursion? AAccion(OrdenDeMazmorra o) => o.Tipo switch
    {
        "ir" => AccionIncursion.DeIrASala(o.Opcion),
        "andar" => AccionIncursion.DeAndarHasta(o.Cantidad),
        "puerta" => AccionIncursion.DeCruzarPuerta(),
        "curio" => AccionIncursion.DeCuriosidad(o.Contenido, o.Opcion),
        "trampa" => AccionIncursion.DeTrampa(o.Opcion),
        "obstaculo" => AccionIncursion.DeObstaculo(o.Opcion),
        "hambre" => AccionIncursion.DeHambre(o.Opcion),
        "botin" => AccionIncursion.DeBotin(o.Opcion),
        "antorcha" => AccionIncursion.DeAntorcha(o.Opcion.Length > 0 ? o.Opcion : "subir", o.Cantidad),
        "retirar" => AccionIncursion.DeRetirarDeMision(),
        "fin" => AccionIncursion.DeFin(),
        "acampar" => o.Cantidad == 0 ? AccionIncursion.DeAcampar() : AccionIncursion.DeAcampar(AccionIncursion.RacionDeAcampada(o.Cantidad)),
        "descanso" => AccionIncursion.DeDescanso(),
        _ => null,
    };

    /// <summary>[H4a] Una orden de MAZMORRA fuera de combate (del lider) o de campamento (va por <see cref="AOrden"/>).</summary>
    private static bool EsOrdenDeMazmorra(AccionIncursion a) => a.Tipo switch
    {
        TipoAccion.IrASala or TipoAccion.AndarHasta or TipoAccion.Puerta or TipoAccion.Curio or TipoAccion.Trampa
            or TipoAccion.Obstaculo or TipoAccion.Hambre or TipoAccion.Botin or TipoAccion.Antorcha
            or TipoAccion.FinDeMision or TipoAccion.Campamento => true,
        TipoAccion.Objeto or TipoAccion.Retirada => a.Actor is null,
        _ => false,
    };

    public Task<ResultadoGuardado> ForzarGuardadoAsync(CancellationToken cancelacion = default) =>
        Encolar("guardar", () =>
        {
            var punto = _juego!.EsperarReposo((int)_tiempos.PlazoDeReposo.TotalMilliseconds, cancelacion);
            var ficheros = Directory.Exists(punto.CarpetaPerfil)
                ? Directory.GetFiles(punto.CarpetaPerfil, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(punto.CarpetaPerfil, f)).ToArray()
                : [];
            var azar = AConjunto(punto.Azar);
            _registro.Info(Comp, "PUNTO_DE_REPOSO", $"{punto.Descripcion}: {ficheros.Length} ficheros quietos en «{punto.CarpetaPerfil}», azar {azar}. Entrada retenida.");
            return new ResultadoGuardado(punto.CarpetaPerfil, ficheros, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()) { Azar = azar, Punto = punto.Descripcion };
        }, exigirJuego: true, cancelacion);

    public Task SoltarPerfilAsync(CancellationToken cancelacion = default) =>
        Encolar("soltar-perfil", () =>
        {
            if (_reiniciando) return true;                          // ya esta cerrado para el trasplante
            var juego = ExigirVivo();
            cancelacion.ThrowIfCancellationRequested();
            int plazoMs = (int)_tiempos.PlazoDeSalidaAlMenu.TotalMilliseconds;
            _reiniciando = true;                                    // antes de cerrar: el vigia no lo dara por perdido
            bool cerrado;
            try
            {
                cerrado = juego.Cerrar(plazoMs);                    // WM_CLOSE y esperar; nunca se mata
            }
            catch
            {
                _reiniciando = false;
                throw;
            }

            if (!cerrado)
            {
                _reiniciando = false;
                throw new JuegoException(CodigoErrorJuego.Fallo, $"El juego no se cerro (WM_CLOSE) en {plazoMs / 1000} s para reiniciarlo. No se fuerza: mirar su ventana.");
            }

            juego.Dispose();
            _juego = null;
            _registro.Info(Comp, "JUEGO_CERRADO_PARA_TRASPLANTE", "Cerrado con normalidad: ya no usa su carpeta de partida. Se relanza al cargar.");
            return true;
        }, exigirJuego: false, cancelacion);

    public Task<ResultadoCarga> CargarPerfilAsync(string carpetaPerfil, CancellationToken cancelacion = default) =>
        Encolar("cargar", () =>
        {
            const string apagandose = "El demonio se esta apagando: no se relanza el juego ni se entra en la campana.";
            if (_apagando) throw new JuegoException(CodigoErrorJuego.NoAhora, apagandose);
            _contadoALaApp.Olvidar();                               // [m1, D10] tras cargar se vuelve a contar todo a la App
            if (_reiniciando)
            {
                var nuevo = _lanzar(_progreso);                     // si falla, sigue «reiniciando»: el reintento vuelve aqui
                nuevo.FijarLectorDeMapa(PartidaEnDisco.Mapa);       // [H4b]
                _juego = nuevo;
                _reiniciando = false;
                _registro.Info(Comp, "JUEGO_RELANZADO", $"pid {nuevo.Pid}, {nuevo.Compilacion.Nombre}: arranca ya con la carpeta nueva en disco.");
                // [juego huerfano] Si «salir» llego MIENTRAS se relanzaba, el cierre espera detras de este trabajo en la
                // cola: se deja el juego recien lanzado en el menu (ya en _juego) y lo cierra el, con WM_CLOSE.
                if (_apagando) throw new JuegoException(CodigoErrorJuego.NoAhora, apagandose);
                AlRelanzar?.Invoke(nuevo);
                if (_retenidaDeseada) nuevo.RetenerEntrada(true);
                if (EnExpedicion) PonerPorteria(nuevo, _capturaDeseada);        // [E3b] la porteria por zonas sobrevive al relanzamiento
            }

            var juego = ExigirVivo();
            if (!MismaRuta(carpetaPerfil, juego.CarpetaPerfil))
                throw new JuegoException(CodigoErrorJuego.Fallo,
                    $"Este juego solo carga su ranura cooperativa («{juego.CarpetaPerfil}»), no «{carpetaPerfil}»: --perfil tiene que ser esa carpeta.");
            long antes = Environment.TickCount64;
            string donde = juego.Entrar((int)_tiempos.PlazoDeCarga.TotalMilliseconds, cancelacion);
            double segundos = (Environment.TickCount64 - antes) / 1000.0;
            string tardo = segundos.ToString("0.0", CultureInfo.InvariantCulture);
            _registro.Info(Comp, "JUEGO_DENTRO", $"Cargada la campana en {tardo} s: {donde}.");
            return new ResultadoCarga(true, Convertir(juego.Situacion(), juego.CarpetaPerfil, _estado.Pulso), $"{donde} ({tardo} s)");
        }, exigirJuego: false, cancelacion);

    public Task FijarBloqueoDeEntradaAsync(bool bloqueada, string motivo, CancellationToken cancelacion = default) =>
        Encolar(bloqueada ? "retener-entrada" : "soltar-entrada", () =>
        {
            _retenidaDeseada = bloqueada;
            if (!_reiniciando) ExigirVivo().RetenerEntrada(bloqueada);   // cerrado para un trasplante: se aplica al relanzarlo
            _registro.Info(Comp, bloqueada ? "ENTRADA_RETENIDA" : "ENTRADA_SUELTA", motivo);
            return true;
        }, exigirJuego: false, cancelacion);

    private IJuegoControlado ExigirVivo()
    {
        var juego = _juego ?? throw new JuegoException(CodigoErrorJuego.SinJuego, "No hay juego conectado a este demonio.");
        if (!juego.Situacion().Vivo) throw new JuegoException(CodigoErrorJuego.SinJuego, "El juego de este demonio ya no esta vivo.");
        return juego;
    }

    // -----------------------------------------------------------------------------------------------------
    // Ordenes de laboratorio (consola del demonio): llevar el juego a una situacion sin que nadie pulse nada
    // -----------------------------------------------------------------------------------------------------

    /// <summary>Entra en la campana de la ranura cooperativa (lo que hara el jugador a mano en el producto).</summary>
    public Task<string> EntrarAsync() =>
        Encolar("entrar", () => _juego!.Entrar((int)_tiempos.PlazoDeCarga.TotalMilliseconds, default), exigirJuego: true, default);

    /// <summary>Lleva el juego al menu principal SIN cerrarlo (para llevarlo a una situacion; no vale para cambiarle
    /// la carpeta: ver la cabecera de la clase).</summary>
    public Task SalirAlMenuAsync() =>
        Encolar("menu", () =>
        {
            _juego!.SalirAlMenu((int)_tiempos.PlazoDeSalidaAlMenu.TotalMilliseconds, default);
            return true;
        }, exigirJuego: true, default);

    /// <summary>Los actores del combate en curso, por su guid: <c>guid:clase:bando:rango</c>.</summary>
    public Task<IReadOnlyList<string>> ActoresAsync() =>
        Encolar("actores", () => _juego!.Actores(), exigirJuego: true, default);

    public Task<string> IrASalaAsync(int dx, int dy) =>
        Encolar("sala", () => _juego!.IrASala(dx, dy, 90000), exigirJuego: true, default);

    public Task<(int Habilidad, int Guid)?> AccionAsync() =>
        Encolar("accion", () => _juego!.PrimeraAccionValida(), exigirJuego: true, default);

    public Task<SituacionDelJuego> SituacionAsync() =>
        _juego is null ? Task.FromResult(SituacionDelJuego.Muerto) : Encolar("situacion", () => _juego!.Situacion(), exigirJuego: true, default);

    // -----------------------------------------------------------------------------------------------------
    // Hilo de trabajo
    // -----------------------------------------------------------------------------------------------------

    private Task<T> Encolar<T>(string nombre, Func<T> operacion, bool exigirJuego, CancellationToken cancelacion)
    {
        var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (_desechado)
        {
            tcs.SetException(new JuegoException(CodigoErrorJuego.SinJuego, "El juego de este demonio ya esta soltado."));
            return tcs.Task;
        }

        try
        {
            _cola.Add(() =>
            {
                Interlocked.Exchange(ref _trabajando, 1);
                try
                {
                    cancelacion.ThrowIfCancellationRequested();
                    if (exigirJuego)
                    {
                        var juego = _juego ?? throw new JuegoException(CodigoErrorJuego.SinJuego, "No hay juego conectado a este demonio.");
                        if (nombre != "cerrar" && !juego.Situacion().Vivo)
                            throw new JuegoException(CodigoErrorJuego.SinJuego, "El juego de este demonio ya no esta vivo.");
                    }

                    tcs.TrySetResult(operacion());
                }
                catch (OperationCanceledException ex)
                {
                    tcs.TrySetException(new JuegoException(CodigoErrorJuego.TiempoAgotado, $"{nombre}: cancelado ({ex.Message})."));
                }
                catch (JuegoException ex)
                {
                    tcs.TrySetException(ex);
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    // FalloNativo (lo que dice DDCoop.Juego), CompilacionDesconocida, E/S, tuberia rota...
                    tcs.TrySetException(new JuegoException(Clasificar(ex), $"{nombre}: {ex.Message}"));
                }
                finally
                {
                    Interlocked.Exchange(ref _trabajando, 0);
                    _sondearYa.Set();                               // lo hecho cambia el estado: que el vigia mire ya
                }
            });
        }
        catch (InvalidOperationException)
        {
            tcs.TrySetException(new JuegoException(CodigoErrorJuego.SinJuego, "El juego de este demonio ya esta soltado."));
        }

        return tcs.Task;
    }

    private void Trabajar()
    {
        try
        {
            foreach (var trabajo in _cola.GetConsumingEnumerable()) trabajo();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    [GeneratedRegex(@"\ben \d+ (ms|s)\b")]
    private static partial Regex RePlazo();

    /// <summary>De lo que dice <c>DDCoop.Juego</c> (texto) a un codigo del contrato.</summary>
    internal static CodigoErrorJuego Clasificar(Exception ex) => ex.Message switch
    {
        var m when m.Contains("punto de reposo", StringComparison.Ordinal) => CodigoErrorJuego.NoAhora,
        var m when m.Contains("no existe ahora", StringComparison.Ordinal) => CodigoErrorJuego.NoAhora,
        var m when RePlazo().IsMatch(m) => CodigoErrorJuego.TiempoAgotado,
        _ => ex is TimeoutException ? CodigoErrorJuego.TiempoAgotado : CodigoErrorJuego.Fallo,
    };

    // -----------------------------------------------------------------------------------------------------
    // Vigia: del registro del juego al Estado del contrato
    // -----------------------------------------------------------------------------------------------------

    private void Vigilar()
    {
        while (!_fin.IsSet)
        {
            _sondearYa.Wait(EnExpedicion ? 100 : 250);
            _sondearYa.Reset();
            if (_fin.IsSet) return;
            var juego = _juego;
            // [E3b] Con una expedicion abierta: ¿se ha parado el juego en un punto? ¿ha confirmado algo el jugador?
            if (EnExpedicion && !_reiniciando && juego is not null)
            {
                SondearPunto(juego);
                SondearCaptura(juego);
                SondearEntrada(juego);                              // [modo manual] solo mira; despues de la captura
            }

            SituacionDelJuego situacion;
            if (_reiniciando)
            {
                situacion = EnReinicio;                             // cerrado a proposito: «conectado, cargando», no «sin juego»
            }
            else if (juego is null)
            {
                continue;
            }
            else
            {
                try
                {
                    situacion = juego.Situacion();
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    continue;                                       // se vuelve a mirar en la vuelta siguiente
                }

                // Lo que el registro no dice (que se ha vuelto al menu): se mira la pantalla, de tarde en tarde y solo
                // si el hilo de trabajo esta libre (las capturas van todas por el).
                if (situacion is { Vivo: true, Pantalla: PantallaDelJuego.Desconocida } && Volatile.Read(ref _trabajando) == 0
                    && Environment.TickCount64 - _ultimaIdentificacionMs > 2000)
                {
                    _ultimaIdentificacionMs = Environment.TickCount64;
                    _ = Encolar("identificar", () => { juego.IdentificarPantalla(); return true; }, exigirJuego: true, default);
                }
            }

            var visto = (situacion.Vivo, situacion.Pantalla);
            if (visto == _ultimoVisto) continue;
            _ultimoVisto = visto;
            var carpeta = _carpetaPerfil;
            var bucle = _bucle;
            if (bucle is null)
            {
                _estado = Convertir(situacion, carpeta, _estado.Pulso + 1);
                continue;
            }

            bucle.Encolar(() =>
            {
                _estado = Convertir(situacion, carpeta, _estado.Pulso + 1);
                _registro.Info(Comp, "JUEGO_PANTALLA", situacion.Vivo ? $"{_estado.Pantalla}{(situacion.Zona.Length > 0 ? " " + situacion.Zona : "")}" : "el juego ha terminado");
                AlCambiarEstado?.Invoke(_estado);
            });
        }
    }

    // -----------------------------------------------------------------------------------------------------
    // Traducciones
    // -----------------------------------------------------------------------------------------------------

    private static readonly SituacionDelJuego EnReinicio = new(true, PantallaDelJuego.Cargando, "", 0, "", false, true, 0);

    internal static EstadoJuego Convertir(SituacionDelJuego s, string carpetaPerfil, ulong pulso)
    {
        if (!s.Vivo) return EstadoJuego.SinJuego with { Pulso = pulso };
        var pantalla = s.Pantalla switch
        {
            PantallaDelJuego.Menu => PantallaJuego.Menu,
            PantallaDelJuego.Cargando => PantallaJuego.Cargando,
            PantallaDelJuego.Pueblo => PantallaJuego.Pueblo,
            PantallaDelJuego.Mazmorra => PantallaJuego.Mazmorra,
            PantallaDelJuego.Combate => PantallaJuego.Combate,
            _ => PantallaJuego.Desconocida,                         // Circo: no detectable aun, no sale nunca
        };
        return new EstadoJuego(true, pantalla, carpetaPerfil, s.EnIncursion, pulso);
    }

    internal static ConjuntoDeAzar AConjunto(IReadOnlyDictionary<string, uint> azar) =>
        new(ConjuntoDeAzar.EsquemaActual, azar.Select(g => new EstadoDeGenerador(g.Key, g.Value)));

    private static bool MismaRuta(string a, string b) =>
        string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(a)), Path.TrimEndingDirectorySeparator(Path.GetFullPath(b)), StringComparison.OrdinalIgnoreCase);
}
