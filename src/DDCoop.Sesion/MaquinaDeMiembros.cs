namespace DDCoop.Sesion;

/// <summary>
/// La maquina de estados de la sesion en el registro ordenado (maquina <see cref="MaquinasDelDiario.Sesion"/>):
/// que partida es esta y quienes son sus miembros. Es lo unico de la sesion que se REPLICA por el registro; lo
/// volatil (quien esta conectado, donde esta cada uno) viaja con DIRECTORIO, PRESENCE y PEER_LOST.
/// Entradas (carga con las primitivas de <see cref="EscritorBinario"/>):
/// <code>
/// 0x0001 PARTIDA   IdCoven (16 bytes) · cadena nombre
/// 0x0002 ALTA      IdJugador (u16) · cadena nombre      (alta de un miembro, o cambio de nombre)
/// </code>
/// Instantanea: <c>u8 version (=1) · IdCoven · cadena nombre · u16 n · n x { IdJugador · cadena }</c>, por id.
/// Un numero de entrada que este binario no conoce se ignora (lo anadio un Guardian mas nuevo).
/// </summary>
public sealed class MaquinaDeMiembros : IMaquinaDeEstados
{
    public const byte NumPartida = 0x01;
    public const byte NumAlta = 0x02;
    private const byte VersionInstantanea = 1;

    private readonly SortedDictionary<IdJugador, string> _miembros = new();

    public byte IdMaquina => MaquinasDelDiario.Sesion;
    public IdCoven Coven { get; private set; } = IdCoven.Ninguno;
    public string NombreCoven { get; private set; } = "";
    public IReadOnlyDictionary<IdJugador, string> Miembros => _miembros;

    /// <summary>Cambio algo (tras aplicar una entrada o restaurar). Quien escuche NO debe hacer E/S aqui dentro.</summary>
    public event Action? AlCambiar;

    public static TipoEntradaDiario TipoPartida { get; } = new(MaquinasDelDiario.Sesion, NumPartida);
    public static TipoEntradaDiario TipoAlta { get; } = new(MaquinasDelDiario.Sesion, NumAlta);

    public static byte[] DatosDePartida(IdCoven coven, string nombre)
    {
        var e = new EscritorBinario();
        e.Coven(coven);
        e.Cadena(nombre);
        return e.ABytes();
    }

    public static byte[] DatosDeAlta(IdJugador jugador, string nombre)
    {
        var e = new EscritorBinario();
        e.Jugador(jugador);
        e.Cadena(nombre);
        return e.ABytes();
    }

    public void Aplicar(in EntradaDiario entrada)
    {
        // Primero se lee TODO y despues se cambia el estado: una entrada ilegible lanza sin dejar nada a medias.
        var l = new LectorBinario(entrada.Datos);
        switch (entrada.Tipo.Numero)
        {
            case NumPartida:
                var coven = l.Coven();
                var nombreCoven = l.Cadena();
                l.ExigirFin();
                Coven = coven;
                NombreCoven = nombreCoven;
                break;
            case NumAlta:
                var jugador = l.Jugador();
                var nombre = l.Cadena();
                l.ExigirFin();
                _miembros[jugador] = nombre;
                break;
            default:
                return;
        }

        AlCambiar?.Invoke();
    }

    public byte[] TomarInstantanea()
    {
        var e = new EscritorBinario();
        e.U8(VersionInstantanea);
        e.Coven(Coven);
        e.Cadena(NombreCoven);
        e.Cuenta(_miembros.Count);
        foreach (var (jugador, nombre) in _miembros)
        {
            e.Jugador(jugador);
            e.Cadena(nombre);
        }

        return e.ABytes();
    }

    public void RestaurarInstantanea(ReadOnlySpan<byte> datos)
    {
        var coven = IdCoven.Ninguno;
        var nombreCoven = "";
        var miembros = new List<(IdJugador, string)>();
        if (!datos.IsEmpty)
        {
            var l = new LectorBinario(datos.ToArray());
            var version = l.U8();
            if (version != VersionInstantanea)
                throw new ProtocoloException(CodigoErrorProtocolo.VersionInvalida,
                    $"Instantanea de miembros de version {version}; se conoce la {VersionInstantanea}.");
            coven = l.Coven();
            nombreCoven = l.Cadena();
            var n = l.Cuenta(4);
            for (var i = 0; i < n; i++) miembros.Add((l.Jugador(), l.Cadena()));
            l.ExigirFin();
        }

        Coven = coven;
        NombreCoven = nombreCoven;
        _miembros.Clear();
        foreach (var (jugador, nombre) in miembros) _miembros[jugador] = nombre;
        AlCambiar?.Invoke();
    }
}
