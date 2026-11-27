using System.Globalization;
using System.IO.Pipes;
using System.Text;

namespace DDCoop.Juego;

/// <summary>
/// Cliente de la tuberia del agente gestionado (DDCoop.Agente, cargado dentro del juego). Porte de dentro.Agente.
/// Protocolo de texto de Canal.cs: una orden por linea (UTF-8, terminada en '\n'), una respuesta por linea que
/// empieza por "ok " o "error ". Ordenes: ping, estado, leer, escribir, principal, desinstalar.
/// </summary>
public sealed class ClienteAgente : IDisposable
{
    private readonly string _tuberia;
    private NamedPipeClientStream _tubo;
    private StreamReader _lector;
    private StreamWriter _escritor;
    private readonly object _cerrojo = new();

    /// <summary>Conecta a \\.\pipe\&lt;tuberia&gt;, reintentando hasta `plazoMs`.</summary>
    public ClienteAgente(string tuberia, int plazoMs = 10000)
    {
        _tuberia = tuberia;
        (_tubo, _lector, _escritor) = Conectar(plazoMs);
    }

    private (NamedPipeClientStream, StreamReader, StreamWriter) Conectar(int plazoMs)
    {
        var tubo = new NamedPipeClientStream(".", _tuberia, PipeDirection.InOut, PipeOptions.None);
        var reloj = System.Diagnostics.Stopwatch.StartNew();
        while (true)
        {
            try { tubo.Connect(Math.Max(1, (int)(plazoMs - reloj.ElapsedMilliseconds))); break; }
            catch (Exception) when (reloj.ElapsedMilliseconds < plazoMs) { Thread.Sleep(50); }
        }
        var lector = new StreamReader(tubo, new UTF8Encoding(false), false, 65536, leaveOpen: true);
        var escritor = new StreamWriter(tubo, new UTF8Encoding(false), 65536, leaveOpen: true) { NewLine = "\n", AutoFlush = false };
        return (tubo, lector, escritor);
    }

    /// <summary>Manda una orden y devuelve el cuerpo de la respuesta (sin el "ok "). Lanza si el agente contesta "error".</summary>
    public string Orden(string texto)
    {
        lock (_cerrojo)
        {
            _escritor.Write(texto);
            _escritor.Write('\n');
            _escritor.Flush();
            string? respuesta = _lector.ReadLine() ?? throw new FalloNativo("el agente cerro la tuberia");
            respuesta = respuesta.Trim();
            if (respuesta.StartsWith("error", StringComparison.Ordinal))
                throw new FalloNativo(respuesta.Length > 6 ? respuesta[6..] : respuesta);
            return respuesta.StartsWith("ok ", StringComparison.Ordinal) ? respuesta[3..] : respuesta.TrimStart('o', 'k').Trim();
        }
    }

    public string Ping() => Orden("ping");

    /// <summary>estado -> {gancho, hilo, llamadas, trabajos, fallos, base}.</summary>
    public Dictionary<string, string> Estado()
    {
        var salida = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string par in Orden("estado").Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            int corte = par.IndexOf('=');
            if (corte > 0) salida[par[..corte]] = par[(corte + 1)..];
        }
        return salida;
    }

    /// <summary>Lee n bytes (n &lt;= 4096) de la memoria del juego en esa direccion ABSOLUTA.</summary>
    public byte[] Leer(nint direccion, int n) => Convert.FromHexString(Orden($"leer {direccion:X} {n}"));

    /// <summary>Escribe bytes en la memoria del juego (se hace en el hilo principal). Devuelve cuantos.</summary>
    public int Escribir(nint direccion, byte[] datos)
        => int.Parse(Orden($"escribir {direccion:X} {Convert.ToHexString(datos)}"), CultureInfo.InvariantCulture);

    /// <summary>Ejecuta un trabajo vacio en el hilo principal del juego; devuelve el id de ese hilo.</summary>
    public string Principal() => Orden("principal");

    /// <summary>Mete un evento de SDL PROPIO (56 bytes): pasa la porteria. Devuelve lo que diga SDL_PushEvent (1).</summary>
    public int Sdl(ReadOnlySpan<byte> evento)
        => int.Parse(Orden("sdl " + Convert.ToHexString(evento)), CultureInfo.InvariantCulture);

    /// <summary>Programa varios eventos PROPIOS con sus esperas (cada uno EsperaMs ms despues del anterior); los
    /// mete el hilo principal del juego en su momento. Una receta entera va en UNA orden. Devuelve los pendientes.</summary>
    public int Secuencia(IReadOnlyList<(int EsperaMs, byte[] Evento)> pasos)
    {
        if (pasos.Count == 0) return 0;
        var sb = new StringBuilder("secuencia");
        foreach (var (ms, evento) in pasos)
        {
            sb.Append(' ').Append(ms).Append(':').Append(Convert.ToHexString(evento));
        }
        string respuesta = Orden(sb.ToString());   // "pendientes=N"
        int corte = respuesta.IndexOf('=');
        return corte >= 0 ? int.Parse(respuesta[(corte + 1)..], CultureInfo.InvariantCulture) : 0;
    }

    /// <summary>Cierra (1) o abre (0) la porteria: con la porteria cerrada, la entrada del jugador (todo evento que
    /// no sea propio) se anula. Devuelve el estado tras la orden.</summary>
    public bool Bloquear(bool cerrada)
        => Orden("bloquear " + (cerrada ? "1" : "0")).Trim() == "bloqueada=1";

    /// <summary>Contadores de la porteria: {bloqueada, propios, del_jugador, anulados, pendientes, sin_leer}.</summary>
    public Dictionary<string, string> Entrada() => Pares(Orden("entrada"));

    /// <summary>Lo que el juego cree de su foco: {foco (-1 no se sabe, 0, 1), ganados, perdidos (los AJENOS al
    /// agente), propios, retenidos, fijo}. Sin foco el juego ignora teclas Y clics [MEDIDO, plataforma_foco.py].</summary>
    public Dictionary<string, string> Foco() => Pares(Orden("foco"));

    /// <summary>Mete "raton dentro" y "ventana con foco" como eventos propios (lo que hace RecetasSdl.Foco).</summary>
    public Dictionary<string, string> DarFoco() => Pares(Orden("foco dar"));

    /// <summary>Foco fijo: el agente anula las perdidas de foco que no meta el mismo, para que una accion remota
    /// entre aunque el jugador este en otra ventana. No DA el foco: si ya se perdio, llamar antes a DarFoco.</summary>
    public Dictionary<string, string> FocoFijo(bool fijo) => Pares(Orden("foco fijo " + (fijo ? "1" : "0")));

    /// <summary>Dice al agente donde esta el estado de `Rules` en este build (RVA). Tambien vale `rules=HEX` al iniciar.</summary>
    public void RvaDeAzar(long rva) => Orden($"azar rva {rva:X}");

    /// <summary>Estado del generador `Rules` (orden propia del agente; hace falta haberle dado la RVA).</summary>
    public uint Azar() => uint.Parse(Pares(Orden("azar"))["rules"], CultureInfo.InvariantCulture);

    /// <summary>SELLA `Rules` con esa semilla (1..2^31-2) desde el hilo principal. Devuelve la que habia.</summary>
    public uint SellarAzar(uint semilla)
        => uint.Parse(Pares(Orden("azar " + semilla.ToString(CultureInfo.InvariantCulture)))["anterior"], CultureInfo.InvariantCulture);

    /// <summary>Dice al agente donde esta un generador en este build: `sitio` = "HEX" (RVA del estado) o "HEX+HEX"
    /// (RVA de un puntero + desplazamiento; p. ej. `Battle` = "1158040+4B90" en el sin Steam 25463639).</summary>
    public void SituarAzar(string nombre, string sitio) => Orden($"azar rva {nombre} {sitio}");

    /// <summary>Estado de todos los generadores situados; null = su objeto no existe ahora (p. ej. `battle` fuera de
    /// una incursion).</summary>
    public Dictionary<string, uint?> AzarDeTodos()
        => Pares(Orden("azar")).ToDictionary(p => p.Key, p => p.Value == "-" ? (uint?)null : uint.Parse(p.Value, CultureInfo.InvariantCulture));

    /// <summary>SELLA varios generadores en la misma pasada del hilo principal del juego (o ninguno, si alguno no
    /// existe ahora). Devuelve los estados que habia.</summary>
    public Dictionary<string, uint> SellarAzar(IReadOnlyDictionary<string, uint> semillas)
        => Pares(Orden("azar sellar " + string.Join(' ', semillas.Select(s => $"{s.Key}={s.Value.ToString(CultureInfo.InvariantCulture)}"))))
            .ToDictionary(p => p.Key, p => uint.Parse(p.Value, CultureInfo.InvariantCulture));

    /// <summary>Cambia bytes de CODIGO del juego en memoria, desde su hilo principal, solo si lo que hay es `antes`.
    /// Devuelve true si lo aplico y false si ya estaba aplicado; lanza si hay otra cosa (otro ejecutable).</summary>
    public bool Parche(long rva, ReadOnlySpan<byte> antes, ReadOnlySpan<byte> despues)
        => Orden($"parche {rva:X} {Convert.ToHexString(antes)} {Convert.ToHexString(despues)}").Trim() == "aplicado";

    // ---- [E3b] porteria por zonas y combate en memoria ---------------------------------------------------------

    /// <summary>Estado de la porteria por zonas: {modo (libre, retenida, captura), heroe, bloqueada, zonas, pasados,
    /// retenidos, capturas, pendientes}.</summary>
    public Dictionary<string, string> Porteria() => Pares(Orden("porteria"));

    /// <summary>Pone la porteria por zonas en `libre` (todo pasa), `retenida` (solo pasa el movimiento del raton) o
    /// `captura` del heroe dado (pasa elegir habilidad; se retiene y apunta lo que confirma). El cierre total
    /// (<see cref="Bloquear"/>) manda sobre esto.</summary>
    public Dictionary<string, string> Porteria(string modo, int heroe = 0) =>
        Pares(Orden(modo == "captura" ? "porteria captura " + heroe.ToString(CultureInfo.InvariantCulture) : "porteria " + modo));

    /// <summary>Sustituye las zonas de la porteria (rectangulos en pixeles de la ventana). Devuelve cuantas hay.</summary>
    public int Zonas(IEnumerable<(string Nombre, int X0, int Y0, int X1, int Y1)> zonas)
    {
        string respuesta = Orden("zonas " + string.Join(' ', zonas.Select(z => $"{z.Nombre}={z.X0},{z.Y0},{z.X1},{z.Y1}")));
        return int.Parse(Pares(respuesta)["zonas"], CultureInfo.InvariantCulture);
    }

    /// <summary>Las confirmaciones del jugador retenidas en modo captura desde la ultima vez (y las vacia).</summary>
    public List<ConfirmacionRetenida> Capturas()
    {
        var salida = new List<ConfirmacionRetenida>();
        foreach (string trozo in Orden("captura").Split(' ', StringSplitOptions.RemoveEmptyEntries))
            if (trozo.StartsWith("c=", StringComparison.Ordinal) && ConfirmacionRetenida.Analizar(trozo[2..]) is { } c) salida.Add(c);
        return salida;
    }

    private static Dictionary<string, string> Pares(string respuesta)
    {
        var salida = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string par in respuesta.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            int corte = par.IndexOf('=');
            if (corte > 0) salida[par[..corte]] = par[(corte + 1)..];
        }
        return salida;
    }

    /// <summary>Eventos de entrada del jugador anotados desde la ultima vez (y los vacia). Cada uno es un token
    /// como `boton_abajo:1:640,630:anulado` o `tecla_abajo:31:paso` (ver Entradas.Describir del agente).</summary>
    public string[] Vistos() => Orden("vistos").Split(' ', StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Devuelve la IAT a su sitio (el agente sigue vivo).</summary>
    public void Desinstalar() => Orden("desinstalar");

    /// <summary>Cierra y vuelve a abrir la tuberia (p. ej. si el agente reinicio su bucle de servicio).</summary>
    public void Reconectar(int plazoMs = 10000)
    {
        lock (_cerrojo)
        {
            CerrarInterno();
            (_tubo, _lector, _escritor) = Conectar(plazoMs);
        }
    }

    private void CerrarInterno()
    {
        try { _escritor?.Dispose(); } catch { /* al cerrar no importa */ }
        try { _lector?.Dispose(); } catch { /* idem */ }
        try { _tubo?.Dispose(); } catch { /* idem */ }
    }

    public void Dispose()
    {
        lock (_cerrojo) CerrarInterno();
    }
}
