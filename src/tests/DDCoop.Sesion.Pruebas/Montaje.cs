using DDCoop.Sesion;

namespace DDCoop.Sesion.Pruebas;

/// <summary>Observador de sesion que lo apunta todo.</summary>
internal sealed class Observador : IObservadorDeSesion
{
    public List<(EstadoSesion De, EstadoSesion A)> Estados { get; } = new();
    public List<IdJugador> Admitidos { get; } = new();
    public List<(IdJugador Jugador, MotivoCaida Motivo)> Perdidos { get; } = new();
    public List<(MsjRechazo Rechazo, MsjVeredictoParidad? Veredicto)> Rechazos { get; } = new();

    public void AlCambiarEstado(EstadoSesion anterior, EstadoSesion nuevo, Termino termino, IdJugador guardian) => Estados.Add((anterior, nuevo));
    public void AlAdmitir(IdJugador jugador) => Admitidos.Add(jugador);
    public void AlPerder(IdJugador jugador, MotivoCaida motivo) => Perdidos.Add((jugador, motivo));
    public void AlSerRechazado(MsjRechazo rechazo, MsjVeredictoParidad? veredicto) => Rechazos.Add((rechazo, veredicto));
}

/// <summary>Un componente de pega que atiende PAUSE y READY y apunta de quien le llega cada cosa.</summary>
internal sealed class Buzon : IManejadorDeMensajes
{
    public List<(IdJugador Origen, IMensaje Mensaje)> Recibidos { get; } = new();
    public IReadOnlyCollection<TipoMensaje> TiposAtendidos { get; } = [TipoMensaje.Pausa, TipoMensaje.Listo];
    public void Atender(IdJugador origen, IMensaje mensaje) => Recibidos.Add((origen, mensaje));
    public IEnumerable<string> Textos => Recibidos.Select(r => $"{r.Origen}:{(r.Mensaje as MsjPausa)?.Detalle}");
}

/// <summary>Una maquina de estados de pega para el registro ordenado: guarda, EN ORDEN, lo que se le aplica.</summary>
internal sealed class MaquinaDePega : IMaquinaDeEstados
{
    public const byte Id = 0x7F;
    public static TipoEntradaDiario Tipo { get; } = new(Id, 1);
    public List<string> Aplicadas { get; } = new();
    public byte IdMaquina => Id;

    public void Aplicar(in EntradaDiario entrada) => Aplicadas.Add($"{entrada.Indice}:{System.Text.Encoding.UTF8.GetString(entrada.Datos.Span)}");

    public byte[] TomarInstantanea() => System.Text.Encoding.UTF8.GetBytes(string.Join('\n', Aplicadas));

    public void RestaurarInstantanea(ReadOnlySpan<byte> datos)
    {
        Aplicadas.Clear();
        if (!datos.IsEmpty) Aplicadas.AddRange(System.Text.Encoding.UTF8.GetString(datos).Split('\n'));
    }

    public static byte[] Datos(string texto) => System.Text.Encoding.UTF8.GetBytes(texto);
}

/// <summary>Un demonio de prueba: sesion real sobre la red en memoria, con su registro, su memoria y su paridad de pega.</summary>
internal sealed class Demonio
{
    public required string Host { get; init; }
    public required ConfiguracionDemonio Config { get; init; }
    public required TransporteEnMemoria Transporte { get; init; }
    public required DiarioVolatil Diario { get; init; }
    public required MemoriaDeSesion Memoria { get; init; }
    public required ParidadDoble Paridad { get; init; }
    public required ServicioSesion Sesion { get; init; }
    public Observador Obs { get; } = new();
    public Buzon Buzon { get; } = new();
    public MaquinaDePega Pega { get; } = new();
    public List<FichaPresencia> Cambios { get; } = new();

    /// <summary>La tabla de presencia, resumida: "J1 Ana conectado SinJuego".</summary>
    public string[] Tabla => Sesion.Presencia.Tabla
        .Select(f => $"{f.Jugador} {f.Nombre} {(f.Conectado ? "conectado" : "ausente")} {f.Estado}").ToArray();
}

/// <summary>Varios demonios sobre UNA red en memoria y UN bucle manual: todo determinista.</summary>
internal sealed class Montaje
{
    public static readonly IdJugador J1 = new(1), J2 = new(2), J3 = new(3), J4 = new(4);
    public static readonly PuntoFinal Anfitrion = new("a", ConstantesProtocolo.PuertoPorDefecto);

    public BucleManual Bucle { get; } = new();
    public RegistroEnMemoria Registro { get; }
    public RedEnMemoria Red { get; }
    public string Raiz { get; } = DatosDePruebas.CarpetaTemporal("sesion");

    public Montaje()
    {
        Registro = new RegistroEnMemoria(Bucle.Reloj);
        Red = new RedEnMemoria(Bucle);
    }

    /// <summary>Crea un demonio SIN iniciar su sesion. <paramref name="carpeta"/> null = una propia nueva.</summary>
    public Demonio Crear(string host, string nombre, ModoDeArranque modo, string? carpeta = null, int maxJugadores = 4,
        string versionMod = "0.3.0-fase3", params PuntoFinal[] semillas)
    {
        var config = new ConfiguracionDemonio
        {
            Modo = modo,
            NombreJugador = nombre,
            NombreCoven = "La partida de Ana",
            Escucha = new PuntoFinal(host, ConstantesProtocolo.PuertoPorDefecto),
            Semillas = semillas.Length > 0 ? semillas : [Anfitrion],
            CarpetaDeDatos = carpeta ?? Path.Combine(Raiz, host),
            MaxJugadores = maxJugadores,
            VersionMod = versionMod,
        };
        var transporte = Red.Crear(host);
        var diario = new DiarioVolatil(Bucle.Reloj);
        var memoria = new MemoriaDeSesion(config.CarpetaDeDatos, Registro);
        var paridad = new ParidadDoble();
        var sesion = new ServicioSesion(config, Bucle, transporte, diario, memoria, paridad, () => paridad.Manifiesto, Registro);
        var d = new Demonio
        {
            Host = host, Config = config, Transporte = transporte, Diario = diario, Memoria = memoria, Paridad = paridad, Sesion = sesion,
        };
        diario.Registrar(d.Pega);
        sesion.Observar(d.Obs);
        sesion.Registrar(d.Buzon);
        sesion.Presencia.AlCambiar += d.Cambios.Add;
        diario.Recuperar();
        return d;
    }

    public Demonio Arrancar(string host, string nombre, ModoDeArranque modo, string? carpeta = null, int maxJugadores = 4,
        string versionMod = "0.3.0-fase3", params PuntoFinal[] semillas)
    {
        var d = Crear(host, nombre, modo, carpeta, maxJugadores, versionMod, semillas);
        d.Sesion.Iniciar();
        Bucle.Drenar();
        return d;
    }

    public Demonio Ana(int maxJugadores = 4) => Arrancar("a", "Ana", ModoDeArranque.Crear, maxJugadores: maxJugadores);
    public Demonio Beto() => Arrancar("b", "Beto", ModoDeArranque.Unirse);
    public Demonio Caro() => Arrancar("c", "Caro", ModoDeArranque.Unirse);
}
