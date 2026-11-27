using DDCoop.App.Logica;

namespace DDCoop.App.Pruebas;

/// <summary>Un canal de pega: no lanza nada; la prueba le da las lineas que "diria" el demonio y mira las ordenes que
/// la App le escribe.</summary>
internal sealed class CanalDePrueba : ICanalDelDemonio
{
    private readonly List<string> _escritas = new();

    public event Action<string>? AlRecibirLinea;
    public event Action<string>? AlRecibirError;
    public event Action<int?>? AlTerminar;

    public bool Arrancado { get; private set; }
    public bool Terminado { get; private set; }
    public bool Vivo => Arrancado && !Terminado;
    public int? Pid => Arrancado ? 4242 : null;
    public string Descripcion => "canal de prueba";

    public IReadOnlyList<string> Escritas
    {
        get
        {
            lock (_escritas) return _escritas.ToArray();
        }
    }

    public void Arrancar() => Arrancado = true;

    public bool Escribir(string orden)
    {
        if (!Vivo) return false;
        lock (_escritas) _escritas.Add(orden);
        return true;
    }

    public Task<bool> TerminarAsync(TimeSpan plazo)
    {
        Escribir("salir");
        Terminado = true;
        AlTerminar?.Invoke(0);
        return Task.FromResult(true);
    }

    public void Dar(params string[] lineas)
    {
        foreach (var l in lineas) AlRecibirLinea?.Invoke(l);
    }

    public void DarError(string linea) => AlRecibirError?.Invoke(linea);

    public void Dispose()
    {
    }
}

internal static class Temporal
{
    /// <summary>Carpeta nueva para una prueba: dentro de la pasada del guion e2e (<c>DDCOOP_E2E_CARPETA</c>) si la
    /// hay, o en <c>%TEMP%\ddcoop-pruebas</c>. No se borra: queda de evidencia.</summary>
    public static string Nueva(string nombre)
    {
        var raiz = Environment.GetEnvironmentVariable("DDCOOP_E2E_CARPETA");
        if (string.IsNullOrWhiteSpace(raiz)) return DatosDePruebas.CarpetaTemporal("app-" + nombre);
        var ruta = Path.Combine(raiz, nombre + "-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(ruta);
        return ruta;
    }

    /// <summary>Donde dejar las capturas de la ventana (<c>DDCOOP_CAPTURAS</c>, o una carpeta temporal).</summary>
    public static string Capturas()
    {
        var c = Environment.GetEnvironmentVariable("DDCOOP_CAPTURAS");
        if (string.IsNullOrWhiteSpace(c)) return Nueva("capturas");
        Directory.CreateDirectory(c);
        return c;
    }

    /// <summary>Un "juego" de pega para la paridad: carpetas <c>dlc\&lt;n&gt;</c> y <c>mods\</c> vacias (solo lectura).</summary>
    public static string JuegoDePega(string carpeta, params string[] dlc)
    {
        Directory.CreateDirectory(Path.Combine(carpeta, "mods"));
        foreach (var d in dlc) Directory.CreateDirectory(Path.Combine(carpeta, "dlc", d));
        return carpeta;
    }
}

/// <summary>Lineas EVT de verdad (copiadas de herramientas\e2e_h4_dobles\ejecuciones\20261006-192851, recortadas) y
/// otras con la misma gramatica para los casos que esa pasada no tuvo.</summary>
internal static class Grabado
{
    public static readonly string[] AnaAnfitrion =
    [
        "EVT SESION estado=Guardian antes=Detenida yo=J1 guardian=J1 termino=T1",
        "EVT INICIADO modo=anfitrion nombre=\"Ana\" paridad=f7984de3130dbceac8d53e2b52244e6e959c2c07b129d96160bbc85fe8e15a89 exe=ninguno registro=\"C:\\x\\ana\\datos\\demonio.log\"",
        "EVT ESCUCHANDO en=127.0.0.1:58613",
        "EVT JUEGO_DOBLE modo=mazmorra perfil=\"C:\\x\\ana\\profile_0\" heroes=1,2,7,8",
        "EVT PRESENCIA jugador=J2 conectado=si donde=Desconocido",
        "EVT JUGADOR_ADMITIDO jugador=J2 nombre=\"Beto\"",
        "EVT PERFIL_PUBLICADO version=1 blob=f1f176827e213f451df423cea3a111519e86603d19cebf71331d23be2f0dde84 bytes=234 ficheros=1",
        "EVT PERFIL_AZAR version=1 esquema=1 anonimo=1 battle=1 rules=1",
        "EVT BARRERA version=1 esperando=J2 plazo=255",
        "EVT PRESENCIA jugador=J2 conectado=si donde=Cargando",
        "EVT PERFIL_CONFIRMADO jugador=J2 version=1 blob=f1f176827e213f451df423cea3a111519e86603d19cebf71331d23be2f0dde84 detalle=\"1 ficheros, 155 bytes. El juego ha entrado: Reposo\"",
        "EVT BARRERA_FIN version=1 motivo=\"J2 ha cargado y no queda nadie por contestar\"",
        "EVT PRESENCIA jugador=J2 conectado=si donde=EnMazmorra",
        "EVT ESTADO sesion=Guardian yo=J1 guardian=J1 termino=T1 partida=24e155ce registro=7 perfil=v1:f1f1 instalado=ninguno",
        "EVT JUGADOR id=J1 conectado=si donde=EnMazmorra paridad=si rtt=0 nombre=\"Ana\"",
        "EVT JUGADOR id=J2 conectado=si donde=EnMazmorra paridad=si rtt=3 nombre=\"Beto\"",
        "EVT EXPEDICION abierta=no mision=0 modo=Normal reparto=\"H1=J1 H2=J1 H7=J2 H8=J2\" causa=\"\"",
        "EVT LIDER lider=J1",
        "EVT SINCRONIZANDO ronda=1 motivo=Apertura seq=0 recargan=J1,J2 detalle=\"apertura de la expedicion\"",
        "EVT EXPEDICION abierta=si mision=1 modo=Normal reparto=\"H1=J1 H2=J1 H7=J2 H8=J2\" causa=\"\"",
        "EVT REANUDADA ronda=1 seq=0",
        "EVT BARRERA_MIA ronda=1 punto=0 seq=0 aplicada=si clase=Reposo actor=- resumen=957b88b12730e646:0 estado=1:0:8d46532d0674e41a esquema=1 anonimo=1 battle=1 rules=1",
        "EVT EXPEDICION_EN_MARCHA detalle=\"Ronda 1: version 2, participan J1,J2.\"",
        "EVT BARRERAS_IGUALES ronda=1 punto=0 seq=0 juegos=2 clase=Reposo actor=-",
        "EVT TURNO_LIDER turno=1 lider=J1 punto=Reposo seq=0 mio=si",
    ];

    public static readonly string[] AnaSigue =
    [
        "EVT INTENTO turno=1 accion=\"IrASala rooSALA1\"",
        "EVT COMMIT seq=1 turno=1 origen=J1 accion=\"IrASala rooSALA1\" esquema=1 anonimo=1 battle=1 rules=1",
    ];

    public static readonly string[] AnaTurnoDeBeto =
    [
        "EVT ACCION_APLICADA seq=1",
        "EVT TURNO turno=5 actor=H7 dueno=J2 seq=4 mio=no",
    ];

    public static readonly string[] BetoUnirse =
    [
        "EVT SESION estado=Buscando antes=Detenida yo=J- guardian=J- termino=T0",
        "EVT INICIADO modo=unirse nombre=\"Beto\" paridad=f7984de3130dbceac8d53e2b52244e6e959c2c07b129d96160bbc85fe8e15a89 exe=ninguno registro=\"C:\\x\\beto\\datos\\demonio.log\"",
        "EVT JUEGO_DOBLE modo=menu perfil=\"C:\\x\\beto\\profile_0\" heroes=1,2,7,8",
        "EVT SESION estado=Saludando antes=Buscando yo=J- guardian=J- termino=T0",
        "EVT SESION estado=Seguidor antes=Saludando yo=J2 guardian=J1 termino=T1",
        "EVT ADMITIDO yo=J2 guardian=J1 partida=24e155ce termino=T1",
        "EVT PARIDAD ok=si esperada=f7984de3130dbceac8d53e2b52244e6e959c2c07b129d96160bbc85fe8e15a89 obtenida=f7984de3130dbceac8d53e2b52244e6e959c2c07b129d96160bbc85fe8e15a89 diferencias=0 omitidas=0",
        "EVT PRESENCIA jugador=J1 conectado=si donde=EnMazmorra",
        "EVT PERFIL_CARGANDO version=1 blob=f1f176827e213f451df423cea3a111519e86603d19cebf71331d23be2f0dde84 plazo=180",
        "EVT PERFIL_INSTALADO version=1 blob=f1f176827e213f451df423cea3a111519e86603d19cebf71331d23be2f0dde84 bytes=234 ficheros=1 carpeta=\"C:\\x\\beto\\profile_0\" detalle=\"1 ficheros, 155 bytes.\"",
        "EVT EXPEDICION abierta=si mision=1 modo=Normal reparto=\"H1=J1 H2=J1 H7=J2 H8=J2\" causa=\"\"",
        "EVT LIDER lider=J1",
        "EVT TURNO turno=5 actor=H7 dueno=J2 seq=4 mio=si",
    ];

    public static readonly string[] BetoRechazado =
    [
        "EVT SESION estado=Buscando antes=Detenida yo=J- guardian=J- termino=T0",
        "EVT INICIADO modo=unirse nombre=\"Beto\" paridad=bbbb exe=ninguno registro=\"C:\\x\\beto\\datos\\demonio.log\"",
        "EVT SESION estado=Saludando antes=Buscando yo=J- guardian=J- termino=T0",
        "EVT RECHAZADO motivo=Paridad detalle=\"La instalacion no puede jugar la partida del Guardian.\"",
        "EVT PARIDAD ok=no esperada=aaaa obtenida=bbbb diferencias=2 omitidas=0",
        "EVT DIFERENCIA gravedad=Bloquea clase=DlcCarpeta remedio=IgualarDlc texto=\"El anfitrion tiene instalado el DLC 'crimson_court' y tu no.\"",
        "EVT DIFERENCIA gravedad=Aviso clase=VersionPersist remedio=Ninguno texto=\"persist.game.json: version 2 frente a 1\"",
    ];
}
