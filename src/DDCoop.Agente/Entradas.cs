using System.Runtime.InteropServices;

namespace DDCoop.Agente;

/// <summary>
/// Porteria de la entrada del juego. Vive dentro del gancho de SDL_PollEvent (hilo principal) y decide, evento a
/// evento, si lo que el juego va a leer pasa o se anula:
///  - los eventos que mete el propio cooperativo (ordenes `sdl` y `secuencia` del canal) pasan siempre;
///  - los del jugador de carne y hueso (raton, teclado, mando, tactil) pasan salvo que la porteria este cerrada
///    (`bloquear 1`): entonces se anulan cambiando su tipo a 0, que el juego ignora, y quedan anotados;
///  - los de ventana pasan, salvo la PERDIDA DE FOCO ajena con el foco fijo (`foco fijo 1`): sin foco el juego no
///    atiende el teclado, y una accion remota tiene que entrar aunque el jugador este en otra ventana;
///  - todo lo demas (salir...) pasa.
/// Ademas guarda los ultimos eventos de entrada del jugador (pasen o no) para que el demonio sepa que ha pedido.
///
/// [E3b] PORTERIA POR ZONAS, con lista BLANCA (ordenes `porteria`, `zonas`, `captura`; ARQUITECTURA-v2 seccion 0,
/// C-5 y F-10). Tres modos, ademas del cierre total de `bloquear 1`, que MANDA sobre ellos:
///  - `libre`: todo pasa (fuera de una expedicion cooperativa);
///  - `retenida` (expedicion, NO es el turno de un heroe del jugador local): pasa el MOVIMIENTO del raton y nada
///    mas; ni clics ni teclas (esc, tab y espacio a destiempo rompen cosas);
///  - `captura &lt;heroe&gt;` (le toca a ESE heroe y el combate espera su orden; se comprueba EN MEMORIA en cada evento,
///    <see cref="Combate.EsperaA"/>): pasa lo que no compromete (movimiento; teclas 1..4; clic izquierdo en un icono
///    de habilidad) y se RETIENE lo que confirma: el clic izquierdo sobre un actor o sobre la X de pasar. Lo
///    retenido queda apuntado con lo que la memoria decia en ese instante (habilidad elegida, estado) para que el
///    lanzador lo interprete (orden `captura`), y el modo pasa SOLO a `retenida`: una confirmacion, una intencion.
///    Todo lo demas (otras teclas, clic derecho, rueda, clics en otro sitio) se anula.
///  - [H4b] `mazmorra` (le toca al LIDER fuera de combate y el lider es este jugador): pasa el movimiento y lo que no
///    compromete (zonas `p_*`: pestanas del panel derecho, centrar el mapa); se RETIENE y apunta lo que CONFIRMA una
///    orden de mazmorra (zonas `c_*`: clic en una sala del mapa, en un boton de pergamino, en la retirada o en la
///    ventana de mision; y las teclas `up` (puerta / abrir curiosidad), espacio (coger botin) y `t` (antorcha)). Una
///    confirmacion, una intencion: el modo pasa SOLO a `retenida`. Lo demas (otras teclas, clic derecho, rueda, clics
///    fuera de las zonas) se anula. No mira la memoria del combate: fuera de combate no hay turno de heroe.
/// Las ZONAS (rectangulos en pixeles de la ventana) las da el lanzador con `zonas`: salen del diseno de la interfaz
/// y de lo medido en el laboratorio, no del agente. Los eventos PROPIOS pasan siempre, en cualquier modo.
/// SDL_PushEvent pisa la marca de tiempo del evento, asi que "es nuestro" se decide comparando los 56 bytes menos
/// los 4 de la marca de tiempo con la lista de los que hemos metido y aun no han salido.
/// </summary>
internal static unsafe class Entradas
{
    public const int TamanoDeEvento = 56;
    private const int MaximoVistos = 256;
    private const uint EventoDeVentana = 0x200;
    private const byte VentanaEntra = 10, VentanaFoco = 12, VentanaSinFoco = 13;   // SDL_WindowEventID (byte 12 del evento)

    private static delegate* unmanaged[Cdecl]<byte*, int> _pushEvent;
    private static readonly object Cerrojo = new();
    private static readonly List<byte[]> Nuestros = new();          // metidos por nosotros y aun no leidos por el juego
    private static readonly Queue<string> Vistos = new();           // entrada del jugador: "tipo x y boton/tecla paso"
    private static volatile bool _bloqueada, _focoFijo;
    private static long _anulados, _propios, _delJugador;
    private static long _focoGanados, _focoPerdidos, _focoPropios, _focoRetenidos;
    private static volatile int _conFoco = -1;                      // -1 aun no ha pasado ningun evento de foco

    // ---- [E3b] porteria por zonas -------------------------------------------------------------------------------
    public const int ModoLibre = 0, ModoRetenida = 1, ModoCaptura = 2, ModoMazmorra = 3;
    private const int TeclaArriba = 82, TeclaEspacio = 44, TeclaT = 23;          // scancodes de SDL
    private const int MaximoCapturas = 8;
    private static volatile int _modo;                              // ModoLibre / ModoRetenida / ModoCaptura
    private static int _heroe;                                      // en ModoCaptura: el heroe del que se espera la orden
    private static int _ranuraElegida;                              // ultima ranura 1..4 que el jugador eligio en esta captura (0 = ninguna)
    private static bool _botonPasado;                               // el «abajo» del boton izquierdo paso: su «arriba» tambien
    private static long _pasadosPorZona, _retenidosPorZona, _capturasHechas;
    private static readonly Dictionary<string, (int X0, int Y0, int X1, int Y1)> Zonas = new(StringComparer.Ordinal);
    private static readonly Queue<string> Capturas = new();         // confirmaciones retenidas, sin recoger

    public static bool Bloqueada { get => _bloqueada; set => _bloqueada = value; }
    public static bool FocoFijo { get => _focoFijo; set => _focoFijo = value; }
    public static long Anulados => Interlocked.Read(ref _anulados);
    public static long Propios => Interlocked.Read(ref _propios);
    public static long DelJugador => Interlocked.Read(ref _delJugador);
    public static int SinLeer { get { lock (Cerrojo) return Nuestros.Count; } }

    /// <summary>Lo que el juego cree de su foco y los eventos de foco vistos. `ganados` y `perdidos` son los AJENOS
    /// (del sistema, o de quien empuje por fuera del agente); `retenidos`, las perdidas ajenas anuladas.</summary>
    public static string Foco =>
        $"foco={_conFoco} ganados={Interlocked.Read(ref _focoGanados)} perdidos={Interlocked.Read(ref _focoPerdidos)} " +
        $"propios={Interlocked.Read(ref _focoPropios)} retenidos={Interlocked.Read(ref _focoRetenidos)} fijo={(_focoFijo ? 1 : 0)}";

    private static bool DeEntrada(uint tipo) => tipo is >= 0x300 and <= 0x303 or >= 0x400 and <= 0x403 or >= 0x600 and < 0x800;

    private static bool Preparar()
    {
        if (_pushEvent != null) return true;
        if (!NativeLibrary.TryLoad("SDL2.dll", out nint sdl)) return false;          // ya esta cargada: devuelve su base
        if (!NativeLibrary.TryGetExport(sdl, "SDL_PushEvent", out nint push)) return false;
        _pushEvent = (delegate* unmanaged[Cdecl]<byte*, int>)push;
        return true;
    }

    /// <summary>Apunta un evento que vamos a meter, para reconocerlo al salir. Solo los que <see cref="Examinar"/>
    /// retira (entrada y ventana): cualquier otro se quedaria en la lista para siempre. Con el cerrojo cogido.</summary>
    private static void ApuntarNuestro(byte[] evento)
    {
        uint tipo = BitConverter.ToUInt32(evento, 0);
        if (!DeEntrada(tipo) && tipo != EventoDeVentana) return;
        if (Nuestros.Count > 512) Nuestros.RemoveRange(0, 256);                      // por si el juego dejara de leer
        Nuestros.Add(evento);
    }

    /// <summary>Mete un evento de SDL (56 bytes) en la cola del juego como evento PROPIO (pasa la porteria).</summary>
    public static int Meter(byte[] evento)
    {
        if (evento.Length != TamanoDeEvento) throw new ArgumentException("un evento de SDL son 56 bytes");
        if (!Preparar()) throw new InvalidOperationException("no encuentro SDL_PushEvent");
        lock (Cerrojo) ApuntarNuestro((byte[])evento.Clone());
        fixed (byte* p = evento) return _pushEvent(p);
    }

    /// <summary>Mete, como eventos propios, "el raton ha entrado" y "la ventana tiene el foco" (ventana 1: la unica
    /// del juego). Lo mismo que sdl_remoto.Juego.foco y RecetasSdl.Foco.</summary>
    public static int DarFoco(uint ventana = 1)
    {
        int metidos = 0;
        foreach (byte cual in new[] { VentanaEntra, VentanaFoco })
        {
            byte[] evento = new byte[TamanoDeEvento];
            BitConverter.TryWriteBytes(evento.AsSpan(0, 4), EventoDeVentana);
            BitConverter.TryWriteBytes(evento.AsSpan(8, 4), ventana);
            evento[12] = cual;
            metidos += Meter(evento);
        }
        return metidos;
    }

    // ---- secuencias con tiempos: una pulsacion entera (tecla abajo, 60 ms, tecla arriba...) en UNA orden -------------
    private static readonly List<(int EsperaMs, byte[] Evento)> Programados = new();
    private static readonly System.Diagnostics.Stopwatch Reloj = System.Diagnostics.Stopwatch.StartNew();
    private static long _secuenciasPendientes;
    private static long _referencia;                                 // desde cuando cuenta la espera del primero de la cola

    public static long Pendientes => Interlocked.Read(ref _secuenciasPendientes);

    /// <summary>Programa eventos propios: cada uno se mete `esperaMs` milisegundos despues de que se haya METIDO el
    /// anterior (el primero, despues de ahora). Los mete el hilo principal desde el gancho, justo antes de que el
    /// juego lea la cola. La espera cuenta desde el momento real en que entro el anterior, no desde la orden: si
    /// el juego pasa un rato sin leer la cola (una carga), al volver NO entran de golpe (tecla abajo y arriba en el
    /// mismo fotograma no cuentan como pulsacion).</summary>
    public static int Programar(IReadOnlyList<(int EsperaMs, byte[] Evento)> pasos)
    {
        if (!Preparar()) throw new InvalidOperationException("no encuentro SDL_PushEvent");
        foreach (var (_, evento) in pasos)
            if (evento.Length != TamanoDeEvento) throw new ArgumentException("un evento de SDL son 56 bytes");
        lock (Cerrojo)
        {
            if (Programados.Count == 0) _referencia = Reloj.ElapsedMilliseconds;
            foreach (var (esperaMs, evento) in pasos)
                Programados.Add((Math.Max(0, esperaMs), (byte[])evento.Clone()));
            Interlocked.Exchange(ref _secuenciasPendientes, Programados.Count);
            return Programados.Count;
        }
    }

    /// <summary>Lo llama el gancho en cada llamada del juego a SDL_PollEvent, ANTES de leer la cola.</summary>
    public static void MeterVencidos()
    {
        if (Interlocked.Read(ref _secuenciasPendientes) == 0) return;
        long ahora = Reloj.ElapsedMilliseconds;
        lock (Cerrojo)
        {
            while (Programados.Count > 0 && ahora - _referencia >= Programados[0].EsperaMs)
            {
                byte[] evento = Programados[0].Evento;
                Programados.RemoveAt(0);
                ApuntarNuestro(evento);
                fixed (byte* p = evento) _pushEvent(p);
                _referencia = ahora;                                                 // el siguiente espera desde AQUI
            }
            Interlocked.Exchange(ref _secuenciasPendientes, Programados.Count);
        }
    }

    /// <summary>Lo llama el gancho con cada evento que el juego acaba de sacar de la cola. Puede anularlo.</summary>
    public static void Examinar(byte* evento)
    {
        uint tipo = *(uint*)evento;
        bool deVentana = tipo == EventoDeVentana;
        if (!deVentana && !DeEntrada(tipo)) return;
        var actual = new ReadOnlySpan<byte>(evento, TamanoDeEvento);
        lock (Cerrojo)
        {
            bool propio = false;
            for (int i = 0; i < Nuestros.Count; i++)
            {
                byte[] n = Nuestros[i];
                if (actual[..4].SequenceEqual(n.AsSpan(0, 4)) && actual[8..].SequenceEqual(n.AsSpan(8)))
                {
                    Nuestros.RemoveAt(i);
                    propio = true;
                    break;
                }
            }
            if (deVentana)
            {
                ExaminarVentana(evento, propio);
                return;
            }
            if (propio)
            {
                Interlocked.Increment(ref _propios);
                return;                                                              // nuestro: pasa
            }
            Interlocked.Increment(ref _delJugador);
            bool anulado = _bloqueada;
            if (!anulado && _modo != ModoLibre)                                      // [E3b] porteria por zonas (lista blanca)
            {
                anulado = !PasaPorZonas(tipo, evento);
                if (anulado) Interlocked.Increment(ref _retenidosPorZona);
                else if (tipo != 0x400) Interlocked.Increment(ref _pasadosPorZona);
            }

            if (tipo != 0x400 || anulado)                                            // los movimientos libres no se anotan (son miles)
            {
                if (Vistos.Count >= MaximoVistos) Vistos.Dequeue();
                Vistos.Enqueue(Describir(tipo, evento, anulado));
            }
            if (anulado)
            {
                *(uint*)evento = 0;                                                  // SDL_FIRSTEVENT: el juego lo ignora
                Interlocked.Increment(ref _anulados);
            }
        }
    }

    // ---- [E3b] porteria por zonas: decision y ordenes ---------------------------------------------------------

    /// <summary>¿Pasa este evento del jugador con la porteria por zonas puesta? Con el cerrojo cogido, en el hilo
    /// principal. LISTA BLANCA: lo que no este aqui, no pasa.</summary>
    private static bool PasaPorZonas(uint tipo, byte* e)
    {
        if (tipo == 0x400) return true;                                              // mover el raton: siempre
        if (_modo == ModoMazmorra) return PasaEnMazmorra(tipo, e);                   // [H4b]
        if (_modo != ModoCaptura) return false;                                      // retenida: nada mas
        switch (tipo)
        {
            case 0x300 or 0x301:                                                     // tecla: solo 1..4 (elegir habilidad)
            {
                int scancode = *(int*)(e + 16);
                if (scancode is < 30 or > 33) return false;
                if (!Combate.EsperaA(_heroe, out _)) return false;                   // no es su turno (ya): nada
                if (tipo == 0x300) _ranuraElegida = scancode - 29;
                return true;
            }

            case 0x401 when e[16] == 1:                                              // boton izquierdo abajo
            {
                int x = *(int*)(e + 20), y = *(int*)(e + 24);
                string zona = ZonaDe(x, y, deMazmorra: false);
                if (zona.Length == 0) return false;
                if (!Combate.EsperaA(_heroe, out var lectura)) return false;
                if (zona.StartsWith("hab", StringComparison.Ordinal))                // icono de habilidad: elegir no compromete
                {
                    _ranuraElegida = zona[3] - '0';
                    _botonPasado = true;
                    return true;
                }

                // Un actor o la X de pasar: CONFIRMA. Se retiene y se apunta con lo que dice la memoria AHORA.
                if (Capturas.Count >= MaximoCapturas) Capturas.Dequeue();
                Capturas.Enqueue($"zona:{zona},x:{x},y:{y},heroe:{_heroe},estado:{lectura!.Estado},habilidad:{lectura.Habilidad}," +
                                 $"ranura:{_ranuraElegida},ronda:{lectura.Ronda},indice:{lectura.Indice}");
                Interlocked.Increment(ref _capturasHechas);
                _modo = ModoRetenida;                                                // una confirmacion, una intencion
                return false;
            }

            case 0x402 when e[16] == 1:                                              // boton izquierdo arriba
                if (!_botonPasado) return false;
                _botonPasado = false;
                return true;

            default:
                return false;
        }
    }

    /// <summary>La zona que contiene (x, y). Las de mazmorra llevan prefijo (`c_` confirma, `p_` pasa) y solo cuentan en
    /// modo mazmorra; las de combate (sin prefijo), solo en modo captura (se solapan: el panel del pergamino cae sobre
    /// los puestos de los monstruos).</summary>
    private static string ZonaDe(int x, int y, bool deMazmorra)
    {
        foreach (var (nombre, z) in Zonas)
        {
            bool esDeMazmorra = nombre.StartsWith("c_", StringComparison.Ordinal) || nombre.StartsWith("p_", StringComparison.Ordinal);
            if (esDeMazmorra == deMazmorra && x >= z.X0 && x < z.X1 && y >= z.Y0 && y < z.Y1) return nombre;
        }

        return "";
    }

    /// <summary>[H4b] Lista blanca del modo mazmorra (ver la cabecera). Con el cerrojo cogido, en el hilo principal.</summary>
    private static bool PasaEnMazmorra(uint tipo, byte* e)
    {
        switch (tipo)
        {
            case 0x300:                                                              // tecla abajo
            {
                int scancode = *(int*)(e + 16);
                string? nombre = scancode switch { TeclaArriba => "tecla_up", TeclaEspacio => "tecla_space", TeclaT => "tecla_t", _ => null };
                if (nombre is null) return false;
                Retener(nombre, 0, 0);
                return false;
            }

            case 0x401 when e[16] == 1:                                              // boton izquierdo abajo
            {
                int x = *(int*)(e + 20), y = *(int*)(e + 24);
                string zona = ZonaDe(x, y, deMazmorra: true);
                if (zona.StartsWith("p_", StringComparison.Ordinal))
                {
                    _botonPasado = true;
                    return true;
                }

                if (zona.StartsWith("c_", StringComparison.Ordinal)) Retener(zona, x, y);
                return false;
            }

            case 0x402 when e[16] == 1:                                              // boton izquierdo arriba
                if (!_botonPasado) return false;
                _botonPasado = false;
                return true;

            default:
                return false;
        }
    }

    private static void Retener(string zona, int x, int y)
    {
        if (Capturas.Count >= MaximoCapturas) Capturas.Dequeue();
        Capturas.Enqueue($"zona:{zona},x:{x},y:{y},heroe:0,estado:0,habilidad:-,ranura:0,ronda:0,indice:0");
        Interlocked.Increment(ref _capturasHechas);
        _modo = ModoRetenida;                                                        // una confirmacion, una intencion
    }

    /// <summary>Fija el modo de la porteria por zonas. Entrar en captura (o en libre) olvida la ranura elegida y lo
    /// retenido sin recoger; en retenida lo capturado sigue ahi hasta que el lanzador lo recoja.</summary>
    public static void FijarModo(int modo, int heroe)
    {
        lock (Cerrojo)
        {
            _modo = modo;
            _heroe = modo == ModoCaptura ? heroe : 0;
            _ranuraElegida = 0;
            _botonPasado = false;
            if (modo != ModoRetenida) Capturas.Clear();
        }
    }

    /// <summary>Sustituye las zonas: nombre -> rectangulo [x0,x1) x [y0,y1) en pixeles de la ventana. Nombres que
    /// entiende la porteria: `hab1`..`hab4` (iconos de habilidad), `pasar`, `h1`..`h4` y `m1`..`m4` (el puesto de
    /// cada rango de heroes y de monstruos).</summary>
    public static int FijarZonas(IEnumerable<(string Nombre, int X0, int Y0, int X1, int Y1)> zonas)
    {
        lock (Cerrojo)
        {
            Zonas.Clear();
            foreach (var z in zonas) Zonas[z.Nombre] = (z.X0, z.Y0, z.X1, z.Y1);
            return Zonas.Count;
        }
    }

    public static string Porteria
    {
        get
        {
            lock (Cerrojo)
                return $"modo={(_modo switch { ModoCaptura => "captura", ModoRetenida => "retenida", ModoMazmorra => "mazmorra", _ => "libre" })} heroe={_heroe} " +
                       $"bloqueada={(_bloqueada ? 1 : 0)} zonas={Zonas.Count} pasados={Interlocked.Read(ref _pasadosPorZona)} " +
                       $"retenidos={Interlocked.Read(ref _retenidosPorZona)} capturas={Interlocked.Read(ref _capturasHechas)} pendientes={Capturas.Count}";
        }
    }

    /// <summary>Devuelve y vacia las confirmaciones retenidas en modo captura (una por elemento, campos `clave:valor`
    /// separados por comas: zona, x, y, heroe, estado, habilidad, ranura, ronda, indice).</summary>
    public static string[] SacarCapturas()
    {
        lock (Cerrojo)
        {
            string[] salida = Capturas.ToArray();
            Capturas.Clear();
            return salida;
        }
    }

    /// <summary>Eventos de ventana: solo importan los de foco. Los ajenos se apuntan en el registro del agente (son
    /// raros y explican teclas que el juego no atiende); con el foco fijo, la perdida ajena se anula.</summary>
    private static void ExaminarVentana(byte* evento, bool propio)
    {
        byte cual = evento[12];
        if (cual != VentanaFoco && cual != VentanaSinFoco) return;
        if (propio)
        {
            Interlocked.Increment(ref _focoPropios);
            _conFoco = cual == VentanaFoco ? 1 : 0;
            return;
        }
        if (cual == VentanaFoco)
        {
            Interlocked.Increment(ref _focoGanados);
            _conFoco = 1;
            Registro.Apunta("foco: el juego GANA el foco (evento ajeno al agente)");
            return;
        }
        Interlocked.Increment(ref _focoPerdidos);
        if (_focoFijo)
        {
            *(uint*)evento = 0;                                                      // el juego no llega a enterarse
            Interlocked.Increment(ref _focoRetenidos);
            Registro.Apunta("foco: perdida de foco ajena RETENIDA (foco fijo)");
            return;
        }
        _conFoco = 0;
        Registro.Apunta("foco: el juego PIERDE el foco (evento ajeno al agente)");
    }

    /// <summary>Devuelve y vacia la lista de eventos de entrada del jugador vistos desde la ultima vez.</summary>
    public static string[] SacarVistos()
    {
        lock (Cerrojo)
        {
            string[] salida = Vistos.ToArray();
            Vistos.Clear();
            return salida;
        }
    }

    private static string Describir(uint tipo, byte* e, bool anulado)
    {
        string paso = anulado ? "anulado" : "paso";
        return tipo switch
        {
            0x300 or 0x301 => $"{(tipo == 0x300 ? "tecla_abajo" : "tecla_arriba")}:{*(int*)(e + 20):X}:{paso}",
            0x303 => $"texto:{Marshal.PtrToStringUTF8((nint)(e + 12))}:{paso}",
            0x400 => $"mover:{*(int*)(e + 20)},{*(int*)(e + 24)}:{paso}",
            0x401 or 0x402 => $"{(tipo == 0x401 ? "boton_abajo" : "boton_arriba")}:{e[16]}:{*(int*)(e + 20)},{*(int*)(e + 24)}:{paso}",
            0x403 => $"rueda:{*(int*)(e + 20)}:{paso}",
            _ => $"otro_{tipo:X}:{paso}",
        };
    }
}
