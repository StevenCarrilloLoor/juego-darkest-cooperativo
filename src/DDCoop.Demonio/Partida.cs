using System.Globalization;

namespace DDCoop.Demonio;

/// <summary>El blob de perfil completo que es AHORA la partida compartida, segun el registro ordenado.</summary>
/// <param name="Version">1, 2, 3...: sube en cada publicacion.</param>
/// <param name="PublicadoPor">El Guardian que lo publico.</param>
public sealed record PerfilVigente(uint Version, IdBlob Blob, long Tam, uint NumFicheros, IdJugador PublicadoPor)
{
    /// <summary>[E2] Los generadores de azar del juego del anfitrion en el punto de reposo en que se tomo la
    /// carpeta (rules, presentacion, anonimo; battle si estaba en un combate). No van en la partida (el juego no los
    /// guarda): quien instala el perfil los SELLA al entrar. Vacio si el anfitrion publica sin juego.</summary>
    public ConjuntoDeAzar Azar { get; init; } = ConjuntoDeAzar.Vacio;
}

/// <summary>
/// La maquina de estados «partida» del registro ordenado (maquina <see cref="MaquinasDelDiario.Partida"/>): que
/// blob de perfil completo es el vigente. Es lo que hace que TODOS (los conectados y los que entren despues, al
/// ponerse al dia con el registro) sepan que partida tienen que tener. Entradas:
/// <code>0x0401 PERFIL            u32 version · IdBlob (32) · u64 tam · u32 numFicheros · IdJugador publicadoPor
/// 0x0402 PERFIL_CON_AZAR   lo mismo · ConjuntoDeAzar (u8 esquema · u8 n · n x (cadena nombre · u32 estado))   [E2]</code>
/// Se escribe la 0x0402 cuando el perfil trae generadores y la 0x0401 cuando no (anfitrion sin juego). Instantanea:
/// <c>u8 version (=2) · bool hay · [los campos de 0x0402]</c>; se lee tambien la version 1 (sin azar). Una entrada
/// con version de perfil menor o igual que la vigente se ignora (no puede pasar con un solo Guardian; es por si acaso).
/// </summary>
public sealed class LibroDePartida : IMaquinaDeEstados
{
    public const byte NumPerfil = 0x01;
    public const byte NumPerfilConAzar = 0x02;
    private const byte VersionInstantanea = 2;

    public byte IdMaquina => MaquinasDelDiario.Partida;
    public static TipoEntradaDiario TipoPerfil { get; } = new(MaquinasDelDiario.Partida, NumPerfil);
    public static TipoEntradaDiario TipoPerfilConAzar { get; } = new(MaquinasDelDiario.Partida, NumPerfilConAzar);

    public PerfilVigente? Perfil { get; private set; }

    /// <summary>Cambio el perfil vigente. Se dispara DENTRO de <c>Aplicar</c>: quien escuche no hace nada aqui
    /// (encola su reaccion en el bucle).</summary>
    public event Action? AlCambiar;

    /// <summary>El tipo de entrada con que se anota ese perfil (con azar o sin el).</summary>
    public static TipoEntradaDiario TipoDe(PerfilVigente p) => p.Azar.EsVacio ? TipoPerfil : TipoPerfilConAzar;

    /// <summary>Los datos de la entrada <see cref="TipoDe"/> de ese perfil.</summary>
    public static byte[] DatosDePerfil(PerfilVigente p)
    {
        var e = new EscritorBinario();
        Escribir(e, p, conAzar: !p.Azar.EsVacio);
        return e.ABytes();
    }

    private static void Escribir(EscritorBinario e, PerfilVigente p, bool conAzar)
    {
        e.U32(p.Version);
        e.Blob(p.Blob);
        e.U64((ulong)p.Tam);
        e.U32(p.NumFicheros);
        e.Jugador(p.PublicadoPor);
        if (conAzar) e.Azar(p.Azar);
    }

    private static PerfilVigente Leer(LectorBinario l, bool conAzar)
    {
        var perfil = new PerfilVigente(l.U32(), l.Blob(), (long)l.U64(), l.U32(), l.Jugador());
        return conAzar ? perfil with { Azar = l.Azar() } : perfil;
    }

    public void Aplicar(in EntradaDiario entrada)
    {
        if (entrada.Tipo.Numero is not (NumPerfil or NumPerfilConAzar)) return; // de un binario mas nuevo
        var l = new LectorBinario(entrada.Datos);
        var perfil = Leer(l, conAzar: entrada.Tipo.Numero == NumPerfilConAzar);
        l.ExigirFin();
        if (Perfil is not null && perfil.Version <= Perfil.Version) return;
        Perfil = perfil;
        AlCambiar?.Invoke();
    }

    public byte[] TomarInstantanea()
    {
        var e = new EscritorBinario();
        e.U8(VersionInstantanea);
        e.Bool(Perfil is not null);
        if (Perfil is not null) Escribir(e, Perfil, conAzar: true);
        return e.ABytes();
    }

    public void RestaurarInstantanea(ReadOnlySpan<byte> datos)
    {
        PerfilVigente? perfil = null;
        if (!datos.IsEmpty)
        {
            var l = new LectorBinario(datos.ToArray());
            var version = l.U8();
            if (version is not (1 or VersionInstantanea))
                throw new ProtocoloException(CodigoErrorProtocolo.VersionInvalida, $"Instantanea de partida de version {version}; se conocen la 1 y la {VersionInstantanea}.");
            if (l.Bool()) perfil = Leer(l, conAzar: version >= 2);
            l.ExigirFin();
        }

        Perfil = perfil;
        AlCambiar?.Invoke();
    }
}

/// <param name="Perfil">Lo publicado, o null si no se pudo.</param>
public sealed record ResultadoDePublicacion(bool Ok, string Detalle, PerfilVigente? Perfil)
{
    /// <summary>[E2] Ok y sin version nueva: ni la carpeta ni el azar han cambiado desde la vigente.</summary>
    public bool SinCambios { get; init; }

    /// <summary>[E3a] Con <c>recargarOrigen</c>: el juego del Guardian tambien ha vuelto a cargar la partida publicada.</summary>
    public bool OrigenRecargado { get; init; }

    /// <summary>[E3a] Termina cuando baja la barrera de ESTA publicacion (todos los seguidores conectados han
    /// contestado, han caido o ha vencido el plazo); ya terminada si no habia a quien esperar.</summary>
    public Task Cargas { get; init; } = Task.CompletedTask;
}

/// <summary>
/// Lleva la PARTIDA COMPARTIDA de este demonio (ARQUITECTURA-v2 3.6): «la partida es un perfil guardado por el
/// Guardian como blob versionado mas el registro ordenado; cada inicio de sesion es un trasplante».
///
/// EN EL GUARDIAN, <see cref="PublicarAsync"/>: (juego) esperar un PUNTO DE REPOSO con el disco quieto, quedandose
/// con los generadores de azar de ese instante y con la entrada del jugador RETENIDA -> empaquetar la carpeta de
/// perfil -> guardar el blob en el almacen -> anotar en el registro «perfil vigente = ese blob, con ese azar» ->
/// (juego) BARRERA: la entrada sigue retenida hasta que cada seguidor conectado confirma (LOAD_READY), cae, o vence
/// <c>Tiempos.PlazoDeConfirmacion</c>. Mientras tanto el seguidor NO esta caido: su enlace late y su presencia dice
/// «Cargando».
///
/// EN UN SEGUIDOR, cada vez que el registro dice que el vigente es otro (o al ser admitido): si no tiene el blob,
/// se lo pide al Guardian; cuando lo tiene, EL TRASPLANTE [E2: el juego guarda en cada baldosa y en cada turno, asi
/// que su carpeta solo se cambia con el juego FUERA de la campana]:
/// (juego) retener la entrada -> (juego) SOLTAR LA CARPETA (<c>SoltarPerfilAsync</c>; se pensaba «salir al menu» y lo
/// medido obliga a CERRAR el juego: ver <see cref="JuegoReal"/>) -> desempaquetar en SU carpeta de perfil (lo que
/// hubiera se APARTA a respaldos, no se borra) -> comprobar que lo escrito, vuelto a empaquetar, da el MISMO blob ->
/// (juego) ENTRAR (<c>CargarPerfilAsync</c>: relanza y entra), con plazo -> (juego) SELLAR los generadores con los
/// del anfitrion -> (juego) soltar la entrada -> LOAD_READY al Guardian.
///
/// AQUI ENTRA <see cref="IJuego"/>: los pasos marcados «(juego)» y nada mas. Con <c>juego == null</c> o sin juego
/// conectado se saltan; el resto del camino es el mismo (el de D1). Cada paso del juego lleva PLAZO (el del
/// contrato en la implementacion y, por si esta no contesta, otro aqui con el reloj del bucle).
///
/// CONFIRMACION [DECISION PROVISIONAL]: se reutiliza LOAD_READY con <c>Sesion = Ninguna</c> («el perfil de la
/// sesion», no una expedicion) y <c>Detalle = "perfil &lt;version&gt; &lt;sha256&gt; &lt;texto&gt;"</c>.
/// Todo en el hilo del bucle.
/// </summary>
public sealed class CoordinadorDePartida : IManejadorDeMensajes
{
    private const string Comp = "demonio";
    private static readonly TipoMensaje[] Tipos = [TipoMensaje.CargaLista];

    /// <summary>Holgura del plazo de aqui sobre el de la implementacion de <see cref="IJuego"/>: que conteste ella.</summary>
    private static readonly TimeSpan Holgura = TimeSpan.FromSeconds(15);

    private readonly ISesion _sesion;
    private readonly IDiario _diario;
    private readonly LibroDePartida _libro;
    private readonly IAlmacenBlobs _almacen;
    private readonly ITransferenciaDeBlobs _blobs;
    private readonly IEmpaquetadorDePerfil _empaquetador;
    private readonly IBucle _bucle;
    private readonly IRegistro _registro;
    private readonly IJuego? _juego;
    private readonly Tiempos _tiempos;
    private readonly bool _publicarAlAdmitir;
    private readonly Dictionary<IdJugador, (uint Version, IdBlob Blob, bool Ok, string Detalle)> _confirmaciones = new();
    private readonly HashSet<IdJugador> _pendientes = new();
    private IdBlob? _pedido;
    private IdBlob? _instalando;

    /// <summary>El blob cuya instalacion fallo por algo que reintentar no arregla (sin carpeta, carpeta prohibida).</summary>
    private IdBlob? _sinArreglo;
    private ConjuntoDeAzar _azarInstalado = ConjuntoDeAzar.Vacio;

    /// <summary>[E3a] La version que se instalo (o se publico) con <see cref="Instalado"/> y <see cref="_azarInstalado"/>:
    /// una version NUEVA con el mismo blob y el mismo azar (publicacion forzada de una reparacion) se instala igual.</summary>
    private uint _versionInstalada;

    /// <summary>[E3a] La version que se dio por buena SIN instalar (<see cref="DarPorInstaladaLaSiguiente"/>).</summary>
    private uint _versionEquivalente;
    private bool _exenta;
    private uint _exentaDesde;
    private TaskCompletionSource? _finDeBarrera;
    private ITemporizador? _reintento;
    private ITemporizador? _plazoDeBarrera;
    private uint _versionDeBarrera;
    private TimeSpan _espera;
    private bool _revisionEncolada;
    private bool _publicando;
    private bool _detenido = true;

    public CoordinadorDePartida(ISesion sesion, IDiario diario, LibroDePartida libro, IAlmacenBlobs almacen, ITransferenciaDeBlobs blobs,
        IEmpaquetadorDePerfil empaquetador, IBucle bucle, IRegistro registro, IJuego? juego, string carpetaPerfil, string carpetaRespaldos,
        Tiempos tiempos, bool publicarAlAdmitir = false)
    {
        _sesion = sesion;
        _diario = diario;
        _libro = libro;
        _almacen = almacen;
        _blobs = blobs;
        _empaquetador = empaquetador;
        _bucle = bucle;
        _registro = registro;
        _juego = juego;
        _tiempos = tiempos;
        _publicarAlAdmitir = publicarAlAdmitir;
        _espera = tiempos.ReintentoMinimo;
        CarpetaPerfil = carpetaPerfil;
        CarpetaRespaldos = carpetaRespaldos;
        _libro.AlCambiar += EncolarRevision; // dentro de Aplicar no se hace nada: se revisa en la vuelta siguiente
        _blobs.AlCompletar += (_, _) => EncolarRevision();
        _blobs.AlFallar += AlFallarBlob;
    }

    /// <summary>La carpeta <c>profile_N</c> de ESTE demonio: en el Guardian, lo que se publica; en un seguidor,
    /// donde se instala lo recibido. Vacia = este demonio no tiene carpeta de perfil.</summary>
    public string CarpetaPerfil { get; }

    /// <summary>Donde se aparta lo que hubiera en la carpeta de perfil antes de instalar.</summary>
    public string CarpetaRespaldos { get; }

    public PerfilVigente? Vigente => _libro.Perfil;

    /// <summary>El blob que este demonio sabe que tiene en su carpeta de perfil (lo publico o lo instalo y lo
    /// verifico). Null = no se sabe.</summary>
    public IdBlob? Instalado { get; private set; }

    /// <summary>[E2] En un seguidor: esta a mitad de un trasplante (su juego fuera de la campana o cargando).</summary>
    public bool Instalando => _instalando is not null;

    /// <summary>[E2] En el Guardian: seguidores a los que aun se espera con la entrada retenida (barrera).</summary>
    public IReadOnlyCollection<IdJugador> EsperandoA => _pendientes;

    /// <summary>En el Guardian: lo ultimo que confirmo cada seguidor.</summary>
    public IReadOnlyDictionary<IdJugador, (uint Version, IdBlob Blob, bool Ok, string Detalle)> Confirmaciones => _confirmaciones;

    /// <summary>En el Guardian: se publico un perfil nuevo.</summary>
    public event Action<PerfilVigente>? AlPublicar;

    /// <summary>[E2] En el Guardian: termino una publicacion que nadie pidio a mano (la de admitir a un jugador).</summary>
    public event Action<IdJugador, ResultadoDePublicacion>? AlPublicarPorAdmision;

    /// <summary>[E2] En un seguidor: EMPIEZA el trasplante del perfil vigente (su juego va a salir de la campana).</summary>
    public event Action<PerfilVigente>? AlEmpezarAInstalar;

    /// <summary>En un seguidor: termino (bien o mal) la instalacion del perfil vigente en su carpeta.</summary>
    public event Action<PerfilVigente, bool, string>? AlInstalar;

    /// <summary>En el Guardian: un seguidor dijo que ya tiene (o que no pudo instalar) un perfil.</summary>
    public event Action<IdJugador, uint, IdBlob, bool, string>? AlConfirmar;

    /// <summary>[E2] En el Guardian: se levanta la barrera (version, a quien se espera, cuanto como mucho).</summary>
    public event Action<uint, IReadOnlyCollection<IdJugador>, TimeSpan>? AlEsperarCargas;

    /// <summary>[E2] En el Guardian: se baja la barrera (version, por que) y se suelta la entrada del jugador.</summary>
    public event Action<uint, string>? AlSoltarBarrera;

    /// <summary>[E3a] En un seguidor: el perfil vigente se ha dado por instalado SIN tocar el juego ni la carpeta,
    /// porque su juego ya estaba igual que el del Guardian (<see cref="DarPorInstaladaLaSiguiente"/>).</summary>
    public event Action<PerfilVigente>? AlDarPorInstalada;

    /// <summary>[E3a] True mientras hay una expedicion cooperativa abierta: admitir a un jugador NO publica solo
    /// (aunque <c>PublicarAlAdmitir</c>); la ronda de sincronizacion de ese alta la lleva
    /// <see cref="CoordinadorDeExpedicion"/>, que es quien decide quien recarga.</summary>
    public bool AdmisionAjena { get; set; }

    public IReadOnlyCollection<TipoMensaje> TiposAtendidos => Tipos;

    private bool HayJuego => _juego is { Estado.Conectado: true };

    /// <summary>
    /// [E3a] En un seguidor: la PROXIMA version que publique el Guardian (posterior a la vigente de ahora) se da por
    /// instalada sin pedir el blob, sin tocar la carpeta y sin recargar el juego, y se le confirma al Guardian. Es
    /// para quien NO difiere en una ronda de sincronizacion (LOAD_BARRIER sin el en <c>Recargan</c>): su juego ya
    /// esta en el mismo estado. <see cref="Instalado"/> no cambia (su carpeta no es byte a byte el blob).
    /// </summary>
    public void DarPorInstaladaLaSiguiente()
    {
        _exenta = true;
        _exentaDesde = _libro.Perfil?.Version ?? 0;
    }

    /// <summary>[E3a] Anula <see cref="DarPorInstaladaLaSiguiente"/> si aun no se habia usado.</summary>
    public void CancelarExencion() => _exenta = false;

    internal void Iniciar()
    {
        _detenido = false;
        EncolarRevision();
    }

    internal void Detener()
    {
        _detenido = true;
        _reintento?.Cancelar();
        _plazoDeBarrera?.Cancelar();
        if (_pendientes.Count > 0)
        {
            _pendientes.Clear();
            _ = SoltarEntradaAsync(); // al apagar no se deja al jugador con la entrada retenida
        }

        _finDeBarrera?.TrySetResult();
        _finDeBarrera = null;
    }

    /// <summary>La sesion avisa de un alta. En un seguidor (me admitieron): lo pedido por el enlace viejo ya no
    /// vale. [E2] En el Guardian con juego: ALTA EN CURSO, se publica la partida de ahora para el que llega.</summary>
    internal void AlAdmitir(IdJugador jugador)
    {
        if (_sesion.SoyGuardian)
        {
            if (jugador == _sesion.Yo || !_publicarAlAdmitir || _detenido || AdmisionAjena) return;
            _bucle.Encolar(() => _ = PublicarPorAdmisionAsync(jugador));
            return;
        }

        if (jugador != _sesion.Yo) return;
        _pedido = null;
        _espera = _tiempos.ReintentoMinimo;
        EncolarRevision();
    }

    /// <summary>[E2] La sesion avisa de una baja: en el Guardian, a ese ya no se le espera.</summary>
    internal void AlPerder(IdJugador jugador)
    {
        if (_pendientes.Remove(jugador)) RevisarBarrera($"{jugador} ha caido");
    }

    // -----------------------------------------------------------------------------------------------------
    // Guardian: publicar
    // -----------------------------------------------------------------------------------------------------

    private async Task PublicarPorAdmisionAsync(IdJugador jugador)
    {
        if (_detenido || !_sesion.SoyGuardian) return;
        if (_publicando) return; // la que esta en curso se anota despues de este alta: tambien le llega a el
        var resultado = await PublicarAsync($"alta de {jugador}");
        AlPublicarPorAdmision?.Invoke(jugador, resultado);
    }

    /// <summary>SOLO EL GUARDIAN, desde el bucle. No lanza: el porque de un fallo vuelve en el resultado.</summary>
    /// <param name="forzarVersion">[E3a] Anota una version NUEVA aunque ni la carpeta ni el azar hayan cambiado: es
    /// lo que hace reinstalar a quien se ha desincronizado (una reparacion justo despues de otra publicacion).</param>
    /// <param name="recargarOrigen">[E3a] Tras anotarla, el juego del Guardian TAMBIEN suelta su carpeta, vuelve a
    /// cargar la partida y sella el azar publicado (politica «todos recargan»): asi todos los juegos han cargado
    /// la misma partida y quedan como gemelas. Si no lo consigue, el resultado sale con <c>Ok</c> false (la version
    /// esta publicada igual: <c>Perfil</c> la trae).</param>
    public async Task<ResultadoDePublicacion> PublicarAsync(string etiqueta = "", CancellationToken cancelacion = default,
        bool forzarVersion = false, bool recargarOrigen = false)
    {
        _bucle.ExigirBucle();
        if (!_sesion.SoyGuardian) return NoPublicado("Solo el Guardian publica la partida.");
        if (_publicando) return NoPublicado("Ya hay una publicacion en curso.");
        _publicando = true;
        var retenida = false;
        try
        {
            var carpeta = CarpetaPerfil;
            var azar = ConjuntoDeAzar.Vacio;
            var punto = "";

            // (juego) Punto de reposo: el juego no esta guardando, el disco esta quieto y el azar no se mueve. Vuelve
            // con la entrada del jugador retenida: lo que se lee ahora sigue siendo verdad hasta que se suelte.
            if (HayJuego)
            {
                var guardado = await ConPlazo(c => _juego!.ForzarGuardadoAsync(c), _tiempos.PlazoDeReposo, "esperar un punto de reposo", cancelacion);
                retenida = true;
                if (guardado.CarpetaPerfil.Length > 0) carpeta = guardado.CarpetaPerfil;
                azar = guardado.Azar;
                punto = guardado.Punto;
            }

            if (carpeta.Length == 0) return NoPublicado("Este demonio no tiene carpeta de perfil (falta --perfil).");

            // Sin juego nadie garantiza el disco quieto: si la carpeta cambia mientras se lee, se reintenta un poco.
            var empaquetado = _empaquetador.Empaquetar(carpeta);
            for (var intento = 1; empaquetado.Codigo == CodigoEmpaquetado.PerfilCambiando && intento < 4; intento++)
            {
                await Esperar(TimeSpan.FromMilliseconds(500));
                empaquetado = _empaquetador.Empaquetar(carpeta);
            }

            if (!empaquetado.Ok) return NoPublicado($"No se pudo empaquetar «{carpeta}»: {empaquetado.Codigo}. {empaquetado.Detalle}");
            if (!_sesion.SoyGuardian) return NoPublicado("Este demonio dejo de ser el Guardian mientras empaquetaba.");

            IdBlob blob;
            try
            {
                blob = _almacen.Guardar(empaquetado.Blob, TipoBlob.PerfilCompleto,
                    etiqueta.Length > 0 ? etiqueta : "perfil " + Path.GetFileName(Path.TrimEndingDirectorySeparator(carpeta)));
            }
            catch (AlmacenBlobsException ex)
            {
                return NoPublicado(ex.Message);
            }

            Instalado = blob; // la carpeta del Guardian ES el origen
            _azarInstalado = azar;
            if (!forzarVersion && _libro.Perfil is { } vigente && vigente.Blob == blob && vigente.Azar == azar)
            {
                _versionInstalada = vigente.Version;
                // Ni la carpeta ni el azar han cambiado: sigue valiendo la version vigente (a quien aun no la haya
                // confirmado, p. ej. el que acaba de llegar, se le espera igual).
                LevantarBarrera(vigente, ref retenida);
                return new ResultadoDePublicacion(true, $"La carpeta no ha cambiado: sigue vigente la version {vigente.Version}.", vigente)
                    { SinCambios = true, Cargas = _finDeBarrera?.Task ?? Task.CompletedTask };
            }

            var perfil = new PerfilVigente((_libro.Perfil?.Version ?? 0) + 1, blob, empaquetado.Blob.LongLength, (uint)empaquetado.Ficheros.Count, _sesion.Yo) { Azar = azar };
            _diario.Proponer(LibroDePartida.TipoDe(perfil), LibroDePartida.DatosDePerfil(perfil)); // de aqui sale a todos, en orden
            _registro.Info(Comp, "PERFIL_PUBLICADO",
                $"Version {perfil.Version}: {perfil.NumFicheros} ficheros, {perfil.Tam} bytes, SHA-256 {blob.Sha256.AHex()} (de «{carpeta}»)" +
                (punto.Length > 0 ? $"; punto de reposo: {punto}; azar {azar}." : "."));
            _versionInstalada = perfil.Version;
            AlPublicar?.Invoke(perfil);
            LevantarBarrera(perfil, ref retenida);
            var cargas = _finDeBarrera?.Task ?? Task.CompletedTask;
            if (recargarOrigen && HayJuego)
            {
                // [E3a] «Todos recargan»: el Guardian carga SU propia partida recien publicada, a la vez que los demas.
                var fallo = await RecargarOrigenAsync(perfil, carpeta);
                if (fallo is not null)
                {
                    _registro.Error(Comp, "ORIGEN_NO_RECARGADO", $"Version {perfil.Version}: el juego del Guardian no volvio a cargar su partida: {fallo}");
                    return new ResultadoDePublicacion(false, "El juego del Guardian no volvio a cargar su partida: " + fallo, perfil) { Cargas = cargas };
                }

                return new ResultadoDePublicacion(true, $"{perfil.NumFicheros} ficheros, {perfil.Tam} bytes. El Guardian tambien la ha recargado.", perfil)
                    { Cargas = cargas, OrigenRecargado = true };
            }

            return new ResultadoDePublicacion(true, $"{perfil.NumFicheros} ficheros, {perfil.Tam} bytes.", perfil) { Cargas = cargas };
        }
        catch (JuegoException ex)
        {
            return NoPublicado($"El juego no pudo guardar ({ex.Codigo}): {ex.Message}");
        }
        catch (OperationCanceledException)
        {
            return NoPublicado("Cancelado.");
        }
        finally
        {
            _publicando = false;
            if (retenida) _ = SoltarEntradaAsync(); // no hay barrera que la sostenga: se suelta
        }
    }

    /// <summary>[E3a] El juego del Guardian suelta su carpeta, vuelve a cargarla y sella el azar publicado. Devuelve
    /// null si lo hizo, o el porque si no. La entrada sigue retenida (la suelta la barrera o quien publica).</summary>
    private async Task<string?> RecargarOrigenAsync(PerfilVigente perfil, string carpeta)
    {
        try
        {
            await ConPlazo(async c =>
            {
                await _juego!.SoltarPerfilAsync(c);
                return true;
            }, _tiempos.PlazoDeSalidaAlMenu, "soltar su carpeta de partida", default);
            var carga = await ConPlazo(c => _juego!.CargarPerfilAsync(carpeta, c), _tiempos.PlazoDeCarga, "cargar la campana", default);
            if (!carga.Cargado) return "el juego no cargo el perfil: " + carga.Detalle;
            if (!perfil.Azar.EsVacio) await _juego!.SellarAzarAsync(perfil.Azar);
            _registro.Info(Comp, "ORIGEN_RECARGADO", $"Version {perfil.Version}: el juego del Guardian ha vuelto a cargar su partida ({carga.Detalle}) y sellado {perfil.Azar}.");
            return null;
        }
        catch (JuegoException ex)
        {
            return $"({ex.Codigo}) {ex.Message}";
        }
    }

    private ResultadoDePublicacion NoPublicado(string detalle)
    {
        _registro.Aviso(Comp, "PERFIL_NO_PUBLICADO", detalle);
        return new ResultadoDePublicacion(false, detalle, null);
    }

    // --- [E2] La barrera del Guardian: su jugador no toca nada hasta que los demas han cargado ---

    /// <summary>Si hay seguidores conectados que aun no han confirmado ese perfil, la entrada sigue retenida hasta
    /// que contesten, caigan o venza el plazo (y <paramref name="retenida"/> pasa a false: ya la sostiene la
    /// barrera). Sin juego no hay entrada que retener: no hace nada.</summary>
    private void LevantarBarrera(PerfilVigente perfil, ref bool retenida)
    {
        if (!HayJuego) return;
        _plazoDeBarrera?.Cancelar();
        _finDeBarrera?.TrySetResult();
        _finDeBarrera = null;
        _pendientes.Clear();
        foreach (var ficha in _sesion.Presencia.Tabla)
        {
            if (!ficha.Conectado || ficha.Jugador == _sesion.Yo) continue;
            if (_confirmaciones.TryGetValue(ficha.Jugador, out var c) && c.Version == perfil.Version && c.Blob == perfil.Blob) continue; // ya contesto
            _pendientes.Add(ficha.Jugador);
        }

        if (_pendientes.Count == 0) return; // nadie a quien esperar: quien llama suelta la entrada
        retenida = false;
        _versionDeBarrera = perfil.Version;
        _finDeBarrera?.TrySetResult(); // la de una publicacion anterior, si quedaba
        _finDeBarrera = new TaskCompletionSource();
        var plazo = _tiempos.PlazoDeConfirmacion;
        var quienes = string.Join(", ", _pendientes.OrderBy(j => j));
        _registro.Info(Comp, "BARRERA", $"Version {perfil.Version}: se espera a {quienes} con la entrada retenida, como mucho {plazo.TotalSeconds:0} s.");
        _ = RetenerEntradaAsync("Esperando a que carguen la partida: " + quienes);
        _plazoDeBarrera = _bucle.Programar(plazo, () =>
        {
            if (_pendientes.Count == 0) return;
            var sinContestar = string.Join(", ", _pendientes.OrderBy(j => j));
            _pendientes.Clear();
            _registro.Aviso(Comp, "BARRERA_VENCIDA", $"Version {_versionDeBarrera}: {sinContestar} no ha(n) confirmado en {plazo.TotalSeconds:0} s. " +
                                                     "Se suelta la entrada; siguen conectados (no se les expulsa) y puede que haga falta volver a publicar.");
            BajarBarrera($"plazo vencido sin {sinContestar}");
        });
        AlEsperarCargas?.Invoke(perfil.Version, _pendientes.OrderBy(j => j).ToArray(), plazo);
    }

    private void RevisarBarrera(string motivo)
    {
        if (_pendientes.Count > 0) return;
        _plazoDeBarrera?.Cancelar();
        BajarBarrera(motivo);
    }

    private void BajarBarrera(string motivo)
    {
        _registro.Info(Comp, "BARRERA_FIN", $"Version {_versionDeBarrera}: {motivo}. Se suelta la entrada.");
        _ = SoltarEntradaAsync();
        AlSoltarBarrera?.Invoke(_versionDeBarrera, motivo);
        _finDeBarrera?.TrySetResult();
        _finDeBarrera = null;
    }

    private async Task RetenerEntradaAsync(string motivo)
    {
        try
        {
            if (HayJuego) await _juego!.FijarBloqueoDeEntradaAsync(true, motivo);
        }
        catch (JuegoException ex)
        {
            _registro.Aviso(Comp, "JUEGO_SIN_RETENER", $"No se pudo retener la entrada del jugador: {ex.Message}");
        }
    }

    private async Task SoltarEntradaAsync()
    {
        try
        {
            if (HayJuego) await _juego!.FijarBloqueoDeEntradaAsync(false, "");
        }
        catch (JuegoException ex)
        {
            _registro.Aviso(Comp, "JUEGO_SIN_SOLTAR", $"No se pudo soltar la entrada del jugador: {ex.Message}");
        }
    }

    public void Atender(IdJugador origen, IMensaje mensaje)
    {
        if (mensaje is not MsjCargaLista lista) return;
        if (lista.Jugador != origen)
        {
            _registro.Aviso(Comp, "AUTORIA_FALSA", $"{origen} mando un LOAD_READY en nombre de {lista.Jugador}: descartado.");
            return;
        }

        if (!lista.Sesion.EsNinguna || !_sesion.SoyGuardian) return; // la barrera de carga de una expedicion no es de aqui

        // Detalle = "perfil <version> <sha256> <texto libre>".
        var partes = lista.Detalle.Split(' ', 4);
        if (partes.Length < 3 || partes[0] != "perfil" || !uint.TryParse(partes[1], NumberStyles.None, CultureInfo.InvariantCulture, out var version)
            || !Huella256.IntentarDeHex(partes[2], out var huella))
        {
            _registro.Aviso(Comp, "CONFIRMACION_ILEGIBLE", $"{origen}: «{lista.Detalle}».");
            return;
        }

        var texto = partes.Length > 3 ? partes[3] : "";
        var blob = new IdBlob(huella);
        _confirmaciones[origen] = (version, blob, lista.Ok, texto);
        _registro.Info(Comp, lista.Ok ? "PERFIL_CONFIRMADO" : "PERFIL_NO_INSTALADO",
            $"{origen}: version {version}, SHA-256 {huella.AHex()}. {texto}");
        AlConfirmar?.Invoke(origen, version, blob, lista.Ok, texto);

        // [E2] Barrera: ese ya ha contestado (si no pudo, reintentara el solo: al anfitrion no se le deja parado).
        if (version == _versionDeBarrera && _pendientes.Remove(origen))
            RevisarBarrera(lista.Ok ? $"{origen} ha cargado y no queda nadie por contestar" : $"{origen} no pudo instalar y no queda nadie por contestar");
    }

    // -----------------------------------------------------------------------------------------------------
    // Seguidor: tener el perfil vigente
    // -----------------------------------------------------------------------------------------------------

    private void EncolarRevision()
    {
        if (_revisionEncolada) return;
        _revisionEncolada = true;
        _bucle.Encolar(() =>
        {
            _revisionEncolada = false;
            Revisar();
        });
    }

    /// <summary>¿Tengo en mi carpeta el perfil que el registro dice? Si no: pedir el blob, o instalarlo si ya esta.</summary>
    private void Revisar()
    {
        if (_detenido || _libro.Perfil is not { } vigente) return;
        if (_sesion.SoyGuardian || _sesion.Estado != EstadoSesion.Seguidor) return; // sin enlace: se revisa al ser admitido
        if (_instalando is not null || _sinArreglo == vigente.Blob) return;
        if (_versionEquivalente == vigente.Version) return;
        if (Instalado == vigente.Blob && _azarInstalado == vigente.Azar && _versionInstalada >= vigente.Version) return;
        if (_exenta && vigente.Version > _exentaDesde)
        {
            // [E3a] Ronda de sincronizacion en la que este juego NO difiere: la version nueva se da por buena tal cual.
            _exenta = false;
            _versionEquivalente = vigente.Version;
            _registro.Info(Comp, "PERFIL_EQUIVALENTE", $"Version {vigente.Version}, SHA-256 {vigente.Blob.Sha256.AHex()}: no se instala; este juego ya estaba igual que el del Guardian.");
            _sesion.EnviarAlGuardian(new MsjCargaLista(IdSesion.Ninguna, _sesion.Yo, true,
                $"perfil {vigente.Version.ToString(CultureInfo.InvariantCulture)} {vigente.Blob.Sha256.AHex()} sin instalar: este juego ya estaba igual que el del Guardian"));
            AlDarPorInstalada?.Invoke(vigente);
            return;
        }

        if (!_almacen.Contiene(vigente.Blob))
        {
            if (_pedido == vigente.Blob) return; // ya pedido: llegara AlCompletar o AlFallar
            _pedido = vigente.Blob;
            _registro.Info(Comp, "PERFIL_PEDIDO", $"Version {vigente.Version} ({vigente.Tam} bytes): se pide el blob {vigente.Blob} al Guardian.");
            if (!_blobs.Pedir(_sesion.Guardian, vigente.Blob))
            {
                _pedido = null;
                ProgramarReintento();
            }

            return;
        }

        _pedido = null;
        _ = InstalarAsync(vigente);
    }

    private void AlFallarBlob(IdBlob blob, IdJugador par, ResultadoBlob resultado, string detalle)
    {
        if (_pedido != blob) return;
        _pedido = null;
        _registro.Aviso(Comp, "PERFIL_SIN_LLEGAR", $"El blob {blob} no llego ({resultado}): {detalle}");
        ProgramarReintento();
    }

    private void ProgramarReintento()
    {
        if (_detenido) return;
        var espera = _espera;
        _espera = TimeSpan.FromMilliseconds(Math.Min(_espera.TotalMilliseconds * 2, _tiempos.ReintentoMaximo.TotalMilliseconds));
        _reintento?.Cancelar();
        _reintento = _bucle.Programar(espera, Revisar);
    }

    private async Task InstalarAsync(PerfilVigente perfil)
    {
        _instalando = perfil.Blob;
        var ok = false;
        string detalle;
        var bloqueada = false;
        var sinArreglo = false;
        var conJuego = false;
        try
        {
            if (CarpetaPerfil.Length == 0)
            {
                detalle = "Este demonio no tiene carpeta de perfil (falta --perfil): el blob queda en el almacen.";
                sinArreglo = true;
            }
            else
            {
                // (juego) Mientras se cambia la partida por debajo, el jugador no toca nada; y el juego SALE de la
                // campana antes de que nadie toque su carpeta (dentro la pisaria en la baldosa o el turno siguiente).
                conJuego = HayJuego;
                if (conJuego)
                {
                    AlEmpezarAInstalar?.Invoke(perfil);
                    await _juego!.FijarBloqueoDeEntradaAsync(true, "Recibiendo la partida del anfitrion");
                    bloqueada = true;
                    await ConPlazo(async c =>
                    {
                        await _juego.SoltarPerfilAsync(c);
                        return true;
                    }, _tiempos.PlazoDeSalidaAlMenu, "soltar su carpeta de partida", default);
                }

                var bytes = _almacen.Leer(perfil.Blob);
                if (bytes is null)
                {
                    detalle = "El blob ya no esta en el almacen.";
                }
                else
                {
                    var instalado = _empaquetador.Desempaquetar(bytes, CarpetaPerfil, CarpetaRespaldos);
                    detalle = instalado.Detalle;
                    if (instalado.Ok)
                    {
                        // La comprobacion fuerte: lo que ha quedado en disco, vuelto a empaquetar, es el MISMO blob.
                        var vuelta = _empaquetador.Empaquetar(CarpetaPerfil);
                        ok = vuelta.Ok && IdBlob.De(vuelta.Blob) == perfil.Blob;
                        if (!ok) detalle = vuelta.Ok ? "Lo escrito no coincide con el blob (verificacion por reempaquetado)." : $"No se pudo verificar: {vuelta.Codigo}. {vuelta.Detalle}";
                        else if (instalado.CarpetaRespaldo.Length > 0) detalle += $" Lo anterior esta en «{instalado.CarpetaRespaldo}».";
                    }
                    else
                    {
                        detalle = $"{instalado.Codigo}: {instalado.Detalle}";
                        sinArreglo = instalado.Codigo is CodigoEmpaquetado.PerfilNoPermitido or CodigoEmpaquetado.BlobCorrupto
                            or CodigoEmpaquetado.VersionNoSoportada;
                    }
                }

                // (juego) Que el juego adopte la partida recien escrita: ENTRAR (tarda: con plazo) y, ya dentro,
                // SELLAR sus generadores de azar con los que tenia el anfitrion al tomarla.
                if (ok && conJuego)
                {
                    var carga = await ConPlazo(c => _juego!.CargarPerfilAsync(CarpetaPerfil, c), _tiempos.PlazoDeCarga, "cargar la campana", default);
                    ok = carga.Cargado;
                    if (!ok)
                    {
                        detalle = "El juego no cargo el perfil: " + carga.Detalle;
                    }
                    else
                    {
                        detalle += " El juego ha entrado: " + carga.Detalle + ".";
                        if (!perfil.Azar.EsVacio)
                        {
                            await _juego!.SellarAzarAsync(perfil.Azar);
                            detalle += $" Azar sellado: {perfil.Azar}.";
                        }
                    }
                }
            }
        }
        catch (AlmacenBlobsException ex)
        {
            ok = false;
            detalle = ex.Message;
        }
        catch (JuegoException ex)
        {
            ok = false;
            detalle = $"El juego fallo ({ex.Codigo}): {ex.Message}";
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Esta tarea no la espera nadie: lo inesperado se anota aqui o no lo veria nadie.
            ok = false;
            detalle = $"Fallo inesperado al instalar ({ex.GetType().Name}): {ex.Message}";
        }

        if (bloqueada)
        {
            try
            {
                await _juego!.FijarBloqueoDeEntradaAsync(false, "");
            }
            catch (JuegoException ex)
            {
                _registro.Aviso(Comp, "JUEGO_SIN_SOLTAR", $"No se pudo soltar la entrada del jugador: {ex.Message}");
            }
        }

        _instalando = null;
        if (ok)
        {
            Instalado = perfil.Blob;
            _azarInstalado = perfil.Azar;
            _versionInstalada = perfil.Version;
        }

        _registro.Anotar(ok ? NivelSuceso.Info : NivelSuceso.Error, Comp, ok ? "PERFIL_INSTALADO" : "PERFIL_NO_INSTALADO",
            $"Version {perfil.Version}, SHA-256 {perfil.Blob.Sha256.AHex()}, en «{CarpetaPerfil}». {detalle}");
        var texto = detalle.Replace('\r', ' ').Replace('\n', ' ');
        _sesion.EnviarAlGuardian(new MsjCargaLista(IdSesion.Ninguna, _sesion.Yo, ok,
            $"perfil {perfil.Version.ToString(CultureInfo.InvariantCulture)} {perfil.Blob.Sha256.AHex()} {(texto.Length > 2000 ? texto[..2000] : texto)}"));
        AlInstalar?.Invoke(perfil, ok, detalle);

        // Si mientras tanto se publico otro, toca ese. Si fallo, se reintenta con calma, salvo que no tenga arreglo.
        if (ok) EncolarRevision();
        else if (sinArreglo) _sinArreglo = perfil.Blob;
        else ProgramarReintento();
    }

    /// <summary>
    /// [E2] Espera una operacion del juego con PLAZO medido por el reloj del bucle (el plazo del contrato lo pone la
    /// implementacion; este, con <see cref="Holgura"/> de mas, es por si no contesta). Al vencer cancela y lanza
    /// <see cref="JuegoException"/> (<c>TiempoAgotado</c>): la operacion, si sigue, ya no la espera nadie.
    /// </summary>
    private async Task<T> ConPlazo<T>(Func<CancellationToken, Task<T>> operacion, TimeSpan plazo, string que, CancellationToken cancelacion)
    {
        var limite = plazo + Holgura;
        var fuente = CancellationTokenSource.CreateLinkedTokenSource(cancelacion); // no se suelta: la operacion puede mirarla despues
        var vencido = new TaskCompletionSource<bool>();
        var temporizador = _bucle.Programar(limite, () =>
        {
            vencido.TrySetResult(true);
            fuente.Cancel();
        });
        try
        {
            var tarea = operacion(fuente.Token);
            if (await Task.WhenAny(tarea, vencido.Task) != tarea)
            {
                _ = tarea.ContinueWith(static t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted); // nadie la espera ya
                throw new JuegoException(CodigoErrorJuego.TiempoAgotado, $"El juego no termino de {que} en {limite.TotalSeconds:0} s.");
            }

            return await tarea;
        }
        catch (OperationCanceledException) when (vencido.Task.IsCompleted)
        {
            throw new JuegoException(CodigoErrorJuego.TiempoAgotado, $"El juego no termino de {que} en {limite.TotalSeconds:0} s.");
        }
        finally
        {
            temporizador.Cancelar();
        }
    }

    /// <summary>Una espera que no bloquea el bucle y usa SU reloj (las pruebas la mueven a mano).</summary>
    private Task Esperar(TimeSpan cuanto)
    {
        var tcs = new TaskCompletionSource();
        _bucle.Programar(cuanto, () => tcs.TrySetResult());
        return tcs.Task;
    }
}
