using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace DDCoop.App.Logica;

/// <summary>
/// DESCUBRIMIENTO DE PARTIDAS EN LA RED LOCAL (LAN y ZeroTier) por difusión UDP. El anfitrión ANUNCIA su partida
/// cada 1-2 s mientras la sala está abierta; los invitados que aún no están dentro ESCUCHAN y ven la lista para
/// unirse con un clic. Es un canal APARTE del juego (puerto <see cref="PuertoDescubrimiento"/>, distinto del TCP
/// 34333 del cooperativo y del UDP 33333 del propio juego): nunca toca esos puertos ni el cortafuegos (si Windows
/// pregunta por la red al difundir, lo decide la persona; en pruebas se usa solo el bucle 127.0.0.1).
///
/// El anuncio es UNA línea UTF-8 con una cabecera mágica y una versión, así un paquete cualquiera de la red se
/// descarta. No lleva datos personales: nombre que la persona puso, nombre de la partida, jugadores, versión y la
/// dirección ip:puerto para conectar (la que ya reparte el anfitrión).
/// </summary>
public static class Descubrimiento
{
    /// <summary>Puerto UDP del descubrimiento. NO es el 34333 (TCP del cooperativo) ni el 33333 (UDP del juego).
    /// [MEDIDO 2026-10-16: 34334 libre en TCP y UDP en esta máquina].</summary>
    public const int PuertoDescubrimiento = 34334;

    /// <summary>Cabecera que distingue un anuncio del cooperativo de cualquier otro tráfico.</summary>
    public const string Magia = "DDCOOP-DESCUBRIR";

    /// <summary>Versión del formato del anuncio (sube si cambia; un anuncio de otra versión se ignora).</summary>
    public const int Version = 1;

    private const char Sep = '\u001f'; // separador de unidad: no aparece en nombres escritos por una persona

    /// <summary>Serializa un anuncio a los bytes de un datagrama (UTF-8, una línea).</summary>
    public static byte[] Serializar(AnuncioDePartida a)
    {
        string L(string s) => s.Replace(Sep, ' ').Replace('\r', ' ').Replace('\n', ' ');
        var sb = new StringBuilder();
        sb.Append(Magia).Append(Sep).Append("v=").Append(Version)
          .Append(Sep).Append("id=").Append(L(a.IdAnfitrion))
          .Append(Sep).Append("anf=").Append(L(a.NombreAnfitrion))
          .Append(Sep).Append("partida=").Append(L(a.NombrePartida))
          .Append(Sep).Append("jug=").Append(a.Jugadores.ToString(CultureInfo.InvariantCulture))
          .Append(Sep).Append("max=").Append(a.MaxJugadores.ToString(CultureInfo.InvariantCulture))
          .Append(Sep).Append("dir=").Append(L(a.Direccion))
          .Append(Sep).Append("ver=").Append(L(a.VersionMod))
          .Append(Sep).Append("juego=").Append(L(a.Juego));
        return new UTF8Encoding(false).GetBytes(sb.ToString());
    }

    /// <summary>Lee un anuncio de un datagrama; null si no es un anuncio del cooperativo de esta versión o está mal
    /// formado (así un paquete ajeno de la red no rompe nada). <paramref name="ip"/> es de dónde llegó: si el anuncio
    /// no trae una dirección para conectar, se usa esa ip con el puerto por defecto del cooperativo.</summary>
    public static AnuncioDePartida? Analizar(ReadOnlySpan<byte> datos, IPAddress? ip = null, DateTimeOffset? cuando = null)
    {
        string texto;
        try
        {
            texto = new UTF8Encoding(false).GetString(datos).Trim().TrimStart('﻿');
        }
        catch (ArgumentException)
        {
            return null;
        }

        var trozos = texto.Split(Sep);
        if (trozos.Length < 2 || trozos[0] != Magia) return null;
        var campos = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var t in trozos.AsSpan(1))
        {
            var i = t.IndexOf('=');
            if (i > 0) campos[t[..i]] = t[(i + 1)..];
        }

        if (!campos.TryGetValue("v", out var v) || v != Version.ToString(CultureInfo.InvariantCulture)) return null;
        int Entero(string clave) => campos.TryGetValue(clave, out var s) && int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 0;
        var dir = campos.GetValueOrDefault("dir", "");
        if (dir.Length == 0 && ip is not null) dir = $"{ip}:{Puertos.PorDefecto}";
        if (!ArgumentosDelDemonio.EsDireccion(dir)) return null;
        return new AnuncioDePartida(
            campos.GetValueOrDefault("id", dir), campos.GetValueOrDefault("anf", ""), campos.GetValueOrDefault("partida", ""),
            Entero("jug"), Entero("max"), dir, campos.GetValueOrDefault("ver", ""), campos.GetValueOrDefault("juego", ""))
        {
            Visto = cuando ?? DateTimeOffset.Now,
        };
    }
}

/// <summary>Lo que un anfitrión ANUNCIA de su partida por la red (y lo que un invitado ve en la lista). Sin datos
/// personales: solo lo que hace falta para decidir si unirse.</summary>
public sealed record AnuncioDePartida(string IdAnfitrion, string NombreAnfitrion, string NombrePartida,
    int Jugadores, int MaxJugadores, string Direccion, string VersionMod, string Juego)
{
    /// <summary>Cuándo se vio por última vez (para caducar los que dejan de anunciarse).</summary>
    public DateTimeOffset Visto { get; init; } = DateTimeOffset.Now;

    public bool Llena => MaxJugadores > 0 && Jugadores >= MaxJugadores;

    /// <summary>Para la lista: «La de Ana — 2/4 — 10.147.17.5:34333».</summary>
    public string Etiqueta =>
        $"{(NombrePartida.Length > 0 ? NombrePartida : "Partida de " + (NombreAnfitrion.Length > 0 ? NombreAnfitrion : "?"))}"
        + (MaxJugadores > 0 ? $" — {Jugadores}/{MaxJugadores}" : "") + $" — {Direccion}";
}

/// <summary>
/// EL ANUNCIADOR: manda el anuncio de la partida por UDP cada <see cref="Intervalo"/> mientras está en marcha. El
/// anfitrión lo arranca al abrir la sala y lo PARA al cerrarla o al embarcar. En producción difunde a la red
/// (255.255.255.255 y, si se da, la difusión dirigida del adaptador); en pruebas se le da un destino concreto en
/// 127.0.0.1. Nunca escucha: solo envía.
/// </summary>
public sealed class AnunciadorDePartida : IDisposable
{
    private readonly object _candado = new();
    private readonly Socket _socket;
    private readonly IReadOnlyList<IPEndPoint> _destinos;
    private readonly Timer _timer;
    private AnuncioDePartida? _anuncio;
    private bool _dispuesto;

    /// <param name="destinos">A dónde difundir (uno o varios: broadcast global y/o dirigido, o 127.0.0.1 en pruebas).</param>
    /// <param name="difusion">Permitir difusión (broadcast). En pruebas con 127.0.0.1 va a false.</param>
    /// <param name="bindLocal">Interfaz local desde la que enviar (la del adaptador elegido, o <see cref="IPAddress.Any"/>).</param>
    public AnunciadorDePartida(IReadOnlyList<IPEndPoint> destinos, bool difusion = true, IPAddress? bindLocal = null, TimeSpan? intervalo = null)
    {
        if (destinos.Count == 0) throw new ArgumentException("Hace falta al menos un destino para anunciar.", nameof(destinos));
        _destinos = destinos;
        Intervalo = intervalo ?? TimeSpan.FromSeconds(1.5);
        _socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        if (difusion) _socket.EnableBroadcast = true;
        _socket.Bind(new IPEndPoint(bindLocal ?? IPAddress.Any, 0)); // puerto de origen efímero: el anunciador no recibe
        _timer = new Timer(_ => Latir(), null, Timeout.Infinite, Timeout.Infinite);
    }

    public TimeSpan Intervalo { get; }

    /// <summary>El puerto UDP local desde el que se envía (efímero; solo informativo).</summary>
    public int PuertoLocal => ((IPEndPoint)_socket.LocalEndPoint!).Port;

    /// <summary>Pone o cambia lo que se anuncia (jugadores, etc.) y, la primera vez, empieza a latir.</summary>
    public void Anunciar(AnuncioDePartida anuncio)
    {
        lock (_candado)
        {
            if (_dispuesto) return;
            var primero = _anuncio is null;
            _anuncio = anuncio;
            if (primero) _timer.Change(TimeSpan.Zero, Intervalo);
        }
    }

    /// <summary>Deja de anunciar (al cerrar la sala o al embarcar). Se puede volver a llamar a <see cref="Anunciar"/>.</summary>
    public void Parar()
    {
        lock (_candado)
        {
            _anuncio = null;
            _timer.Change(Timeout.Infinite, Timeout.Infinite);
        }
    }

    /// <summary>Manda un latido ahora mismo (lo usa el temporizador; expuesto para las pruebas).</summary>
    public void Latir()
    {
        AnuncioDePartida? a;
        lock (_candado)
        {
            if (_dispuesto) return;
            a = _anuncio;
        }

        if (a is null) return;
        var datos = Descubrimiento.Serializar(a);
        foreach (var destino in _destinos)
        {
            try
            {
                _socket.SendTo(datos, destino);
            }
            catch (SocketException)
            {
                // Una red caída o sin ruta no debe tumbar el anuncio: se reintenta en el siguiente latido.
            }
            catch (ObjectDisposedException)
            {
                return;
            }
        }
    }

    public void Dispose()
    {
        lock (_candado)
        {
            if (_dispuesto) return;
            _dispuesto = true;
        }

        _timer.Dispose();
        _socket.Dispose();
    }
}

/// <summary>
/// EL BUSCADOR: escucha anuncios por UDP y mantiene la lista de partidas vistas, caducando las que dejan de
/// anunciarse (<see cref="Caducidad"/>). Lo usa un invitado que aún no está dentro. En pruebas se ata a 127.0.0.1;
/// en producción a <see cref="IPAddress.Any"/> (si Windows pregunta por el cortafuegos, lo decide la persona).
/// </summary>
public sealed class BuscadorDePartidas : IDisposable
{
    private readonly object _candado = new();
    private readonly Dictionary<string, AnuncioDePartida> _vistas = new(StringComparer.Ordinal);
    private readonly Socket _socket;
    private readonly Func<DateTimeOffset> _reloj;
    private readonly Thread _hilo;
    private volatile bool _dispuesto;

    public BuscadorDePartidas(IPAddress? bind = null, int puerto = Descubrimiento.PuertoDescubrimiento, TimeSpan? caducidad = null, Func<DateTimeOffset>? reloj = null)
    {
        Caducidad = caducidad ?? TimeSpan.FromSeconds(6);
        _reloj = reloj ?? (() => DateTimeOffset.Now);
        _socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        // Que dos Apps en un mismo PC puedan escuchar el mismo puerto (p. ej. dos invitados de prueba).
        _socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
        _socket.Bind(new IPEndPoint(bind ?? IPAddress.Any, puerto));
        _hilo = new Thread(Escuchar) { IsBackground = true, Name = "ddcoop-buscador" };
        _hilo.Start();
    }

    public TimeSpan Caducidad { get; }

    /// <summary>El puerto UDP en el que escucha (útil cuando se pidió 0 = efímero, en pruebas).</summary>
    public int PuertoLocal => ((IPEndPoint)_socket.LocalEndPoint!).Port;

    /// <summary>Avisa cuando la lista cambia (llega un anuncio nuevo o cambian los datos de uno).</summary>
    public event Action<IReadOnlyList<AnuncioDePartida>>? AlCambiar;

    /// <summary>Las partidas vistas y aún vivas, la más reciente primero.</summary>
    public IReadOnlyList<AnuncioDePartida> Partidas()
    {
        var ahora = _reloj();
        lock (_candado)
        {
            Caducar(ahora);
            return _vistas.Values.OrderByDescending(a => a.Visto).ToArray();
        }
    }

    private void Escuchar()
    {
        var buffer = new byte[2048];
        EndPoint remoto = new IPEndPoint(IPAddress.Any, 0);
        while (!_dispuesto)
        {
            int n;
            try
            {
                n = _socket.ReceiveFrom(buffer, ref remoto);
            }
            catch (SocketException)
            {
                if (_dispuesto) return;
                continue;
            }
            catch (ObjectDisposedException)
            {
                return;
            }

            var ip = (remoto as IPEndPoint)?.Address;
            var anuncio = Descubrimiento.Analizar(buffer.AsSpan(0, n), ip, _reloj());
            if (anuncio is null) continue;
            bool cambia;
            lock (_candado)
            {
                var habia = _vistas.TryGetValue(anuncio.IdAnfitrion, out var antes);
                cambia = !habia || antes!.Jugadores != anuncio.Jugadores || antes.NombrePartida != anuncio.NombrePartida
                         || antes.NombreAnfitrion != anuncio.NombreAnfitrion || antes.Direccion != anuncio.Direccion;
                _vistas[anuncio.IdAnfitrion] = anuncio;
            }

            if (cambia) AlCambiar?.Invoke(Partidas());
        }
    }

    private void Caducar(DateTimeOffset ahora)
    {
        var muertas = _vistas.Where(p => ahora - p.Value.Visto > Caducidad).Select(p => p.Key).ToList();
        foreach (var k in muertas) _vistas.Remove(k);
    }

    public void Dispose()
    {
        _dispuesto = true;
        try
        {
            _socket.Dispose(); // desbloquea ReceiveFrom
        }
        catch (ObjectDisposedException)
        {
        }
    }
}

/// <summary>
/// GLUE entre la sala y el descubrimiento: decide CUÁNDO anuncia el anfitrión (mientras la sala está abierta y no se
/// ha embarcado) y lleva el buscador del invitado. Las decisiones son funciones puras (se prueban sin sockets); los
/// sockets solo se abren si <see cref="Activo"/> (falso en las pruebas de ventana, como la superposición).
/// </summary>
public sealed class GestorDeDescubrimiento : IDisposable
{
    private readonly string _id = Guid.NewGuid().ToString("N");
    private readonly object _candado = new();
    private AnunciadorDePartida? _anunciador;
    private BuscadorDePartidas? _buscador;
    private string _ultimo = "";
    private bool _dispuesto;

    /// <summary>Falso en pruebas: no abre ningún socket (ni envía ni escucha).</summary>
    public bool Activo { get; set; } = true;

    /// <summary>La versión del cooperativo que se anuncia (solo para enseñarla).</summary>
    public string VersionMod { get; set; } = "";

    public event Action<IReadOnlyList<AnuncioDePartida>>? AlCambiarPartidas;

    /// <summary>¿Debe el anfitrión anunciar su partida AHORA? Sí mientras es anfitrión, escucha y la sala sigue
    /// abierta (no embarcada): al embarcar o cerrar, se deja de anunciar.</summary>
    public static bool DebeAnunciar(VistaDeLaSala v) =>
        v.SoyAnfitrion && v.Fase == FaseDeSala.EnSala && v.Escuchando.Length > 0 && !v.ExpedicionAbierta && !v.MisionTerminada;

    /// <summary>El anuncio que corresponde a una vista (jugadores conectados, dirección para conectar, etc.).</summary>
    public static AnuncioDePartida Desde(VistaDeLaSala v, string id, string nombre, string nombrePartida, int maxJugadores, string versionMod) =>
        new(id, nombre.Length > 0 ? nombre : v.NombreDe(v.Yo), nombrePartida, v.Jugadores.Count(j => j.Conectado),
            maxJugadores, v.Escuchando, versionMod, v.Juego);

    /// <summary>La ventana llama a esto en cada repintado: arranca, actualiza o para el anuncio según la vista.</summary>
    public void AlCambiarVista(VistaDeLaSala v, string nombre, string nombrePartida, int maxJugadores)
    {
        lock (_candado)
        {
            if (_dispuesto || !Activo) return;
            if (!DebeAnunciar(v))
            {
                _anunciador?.Parar();
                _ultimo = "";
                return;
            }

            var anuncio = Desde(v, _id, nombre, nombrePartida, maxJugadores, VersionMod);
            var firma = $"{anuncio.NombreAnfitrion}|{anuncio.NombrePartida}|{anuncio.Jugadores}/{anuncio.MaxJugadores}|{anuncio.Direccion}|{anuncio.Juego}";
            if (firma == _ultimo && _anunciador is not null) return;
            _ultimo = firma;
            _anunciador ??= new AnunciadorDePartida(DestinosDeDifusion());
            _anunciador.Anunciar(anuncio);
        }
    }

    /// <summary>Empieza (o para) a buscar partidas en la red local. Devuelve el buscador vivo, o null si se paró o no
    /// está activo.</summary>
    public BuscadorDePartidas? Buscar(bool si)
    {
        lock (_candado)
        {
            if (_dispuesto) return null;
            if (!si || !Activo)
            {
                _buscador?.Dispose();
                _buscador = null;
                return null;
            }

            if (_buscador is null)
            {
                _buscador = new BuscadorDePartidas();
                _buscador.AlCambiar += p => AlCambiarPartidas?.Invoke(p);
            }

            return _buscador;
        }
    }

    public IReadOnlyList<AnuncioDePartida> Partidas()
    {
        lock (_candado) return _buscador?.Partidas() ?? [];
    }

    /// <summary>A dónde difundir el anuncio: la difusión global de la red y, además, el bucle (así una segunda App en
    /// el mismo PC también lo ve, y las pruebas en 127.0.0.1 funcionan).</summary>
    private static IReadOnlyList<IPEndPoint> DestinosDeDifusion() =>
    [
        new(IPAddress.Broadcast, Descubrimiento.PuertoDescubrimiento),
        new(IPAddress.Loopback, Descubrimiento.PuertoDescubrimiento),
    ];

    public void Dispose()
    {
        lock (_candado)
        {
            if (_dispuesto) return;
            _dispuesto = true;
            _anunciador?.Dispose();
            _buscador?.Dispose();
        }
    }
}

/// <summary>
/// CÓDIGO CORTO para compartir una dirección ipv4:puerto a mano (lo que el anfitrión le pasa a un amigo por chat):
/// empaqueta 4 bytes de ip + 2 de puerto en 10 caracteres Base32 de Crockford (sin 0/O ni 1/I/L confusas). Solo
/// sirve para ipv4; un nombre de equipo se comparte tal cual (<c>mipc:34333</c>).
/// </summary>
public static class CodigoCorto
{
    private const string Alfabeto = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

    /// <summary>ipv4:puerto -> código de 10 letras, o null si no es una ipv4:puerto.</summary>
    public static string? Empaquetar(string ipPuerto)
    {
        var t = ipPuerto.Trim();
        var corte = t.LastIndexOf(':');
        if (corte <= 0) return null;
        if (!IPAddress.TryParse(t[..corte], out var ip) || ip.AddressFamily != AddressFamily.InterNetwork) return null;
        if (!int.TryParse(t[(corte + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out var puerto) || puerto is < 1 or > 65535) return null;
        Span<byte> bytes = stackalloc byte[6];
        ip.GetAddressBytes().CopyTo(bytes);
        bytes[4] = (byte)(puerto >> 8);
        bytes[5] = (byte)(puerto & 0xFF);
        return Base32(bytes);
    }

    /// <summary>Código -> ipv4:puerto, o null si no es un código válido.</summary>
    public static string? Desempaquetar(string codigo)
    {
        var bytes = DeBase32(codigo);
        if (bytes is null || bytes.Length < 6) return null;
        var ip = new IPAddress(bytes.AsSpan(0, 4).ToArray());
        var puerto = (bytes[4] << 8) | bytes[5];
        if (puerto is < 1 or > 65535) return null;
        return $"{ip}:{puerto}";
    }

    /// <summary>Convierte lo que escribe la persona (ip:puerto o un código) en ip:puerto, o null si no vale.</summary>
    public static string? ADireccion(string texto)
    {
        var t = texto.Trim();
        if (ArgumentosDelDemonio.EsDireccion(t)) return t;
        return Desempaquetar(t);
    }

    private static string Base32(ReadOnlySpan<byte> datos)
    {
        var sb = new StringBuilder();
        int buffer = 0, bits = 0;
        foreach (var b in datos)
        {
            buffer = (buffer << 8) | b;
            bits += 8;
            while (bits >= 5)
            {
                bits -= 5;
                sb.Append(Alfabeto[(buffer >> bits) & 0x1F]);
            }
        }

        if (bits > 0) sb.Append(Alfabeto[(buffer << (5 - bits)) & 0x1F]);
        return sb.ToString();
    }

    private static byte[]? DeBase32(string codigo)
    {
        var limpio = codigo.Trim().ToUpperInvariant().Replace("-", "").Replace(" ", "");
        if (limpio.Length == 0) return null;
        int buffer = 0, bits = 0;
        var salida = new List<byte>();
        foreach (var c in limpio)
        {
            var valor = c switch { 'O' => 0, 'I' or 'L' => 1, _ => Alfabeto.IndexOf(c) };
            if (valor < 0) return null;
            buffer = (buffer << 5) | valor;
            bits += 5;
            if (bits >= 8)
            {
                bits -= 8;
                salida.Add((byte)((buffer >> bits) & 0xFF));
            }
        }

        return salida.ToArray();
    }
}
