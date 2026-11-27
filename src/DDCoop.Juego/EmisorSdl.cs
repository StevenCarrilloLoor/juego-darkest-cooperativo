namespace DDCoop.Juego;

/// <summary>
/// Recetas de entrada sobre un <see cref="ICanalDeEventos"/>: foco, mover, boton, rueda, tecla, clic, arrastrar y
/// escribir texto. Porte de las recetas de lab.py (Instancia.clic/arrastrar/tecla/texto) y sdl_remoto.py
/// (Juego.foco/mover/boton/tecla/escribir/rueda). Mantiene la posicion del raton como sdl_remoto (para dx, dy).
///
/// El `reloj` da el timestamp de cada evento (sdl_remoto lo saca de SDL_GetTicks). Para pruebas con vectores de oro
/// se pasa un reloj constante y una pausa de 0, porque ni el timestamp ni las pausas cambian salvo el campo ts.
/// </summary>
public sealed class EmisorSdl
{
    // Pausas de lab.py: PAUSA = 0.06 s (unos 4 fotogramas); el arrastre mueve cada paso con 0.02 s; escribir usa
    // 0.05 s entre texto, bajar y subir la tecla (trampa medida: sin pausas se pierden caracteres).
    public const int PausaMs = 60;
    public const int PausaArrastreMs = 20;
    public const int PausaTextoMs = 50;

    private readonly ICanalDeEventos _canal;
    private readonly uint _ventana;
    private readonly Func<uint> _reloj;
    private readonly int _pausaMs;
    private int _x, _y;

    public EmisorSdl(ICanalDeEventos canal, uint ventana = 1, Func<uint>? reloj = null, int pausaMs = PausaMs)
    {
        _canal = canal;
        _ventana = ventana;
        _reloj = reloj ?? (() => unchecked((uint)Environment.TickCount));
        _pausaMs = pausaMs;
    }

    private void Dormir(int ms) { if (ms > 0) Thread.Sleep(ms); }

    // ---- eventos sueltos ----
    public (int, int) Foco()
    {
        int a = _canal.Empujar(EntradaSdl.Ventana(_reloj(), _ventana, EntradaSdl.VentanaEntra));
        int b = _canal.Empujar(EntradaSdl.Ventana(_reloj(), _ventana, EntradaSdl.VentanaFoco));
        return (a, b);
    }

    public int Mover(int x, int y, uint botones = 0)
    {
        int dx = x - _x, dy = y - _y;
        _x = x; _y = y;
        return _canal.Empujar(EntradaSdl.Movimiento(_reloj(), _ventana, x, y, dx, dy, botones));
    }

    public int Boton(bool abajo, int x, int y, int boton = EntradaSdl.BotonIzquierdo, byte clics = 1)
        => _canal.Empujar(EntradaSdl.Boton(_reloj(), _ventana, abajo, x, y, boton, clics));

    public int Tecla(string nombre, bool abajo)
        => _canal.Empujar(EntradaSdl.Tecla(_reloj(), _ventana, nombre, abajo));

    public int Rueda(int pasos) => _canal.Empujar(EntradaSdl.Rueda(_reloj(), _ventana, pasos));

    public int TextoEvento(char caracter) => _canal.Empujar(EntradaSdl.Texto(_reloj(), _ventana, caracter));

    // ---- recetas (varios eventos) ----
    /// <summary>Clic completo: acerca el raton (x-2,y-2), lo pone en (x,y), baja y sube el boton (lab.Instancia.clic).</summary>
    public List<int> Clic(int x, int y, int boton = EntradaSdl.BotonIzquierdo)
    {
        var hechos = new List<int> { Mover(x - 2, y - 2), Mover(x, y) };
        Dormir(_pausaMs);
        hechos.Add(Boton(true, x, y, boton));
        Dormir(_pausaMs);
        hechos.Add(Boton(false, x, y, boton));
        return hechos;
    }

    /// <summary>Pulsa y suelta una tecla con pausa en medio (lab.Instancia.tecla).</summary>
    public List<int> Pulsar(string nombre)
    {
        var hechos = new List<int> { Tecla(nombre, true) };
        Dormir(_pausaMs);
        hechos.Add(Tecla(nombre, false));
        return hechos;
    }

    /// <summary>Arrastre con el boton izquierdo de (x0,y0) a (x1,y1) en `pasos` tramos (lab.Instancia.arrastrar).</summary>
    public int Arrastrar(int x0, int y0, int x1, int y1, int pasos = 12)
    {
        Mover(x0 - 2, y0 - 2);
        Mover(x0, y0);
        Dormir(_pausaMs);
        Boton(true, x0, y0);
        Dormir(_pausaMs);
        for (int n = 1; n <= pasos; n++)
        {
            Mover(x0 + DivisionPiso((x1 - x0) * n, pasos), y0 + DivisionPiso((y1 - y0) * n, pasos), 1);
            Dormir(PausaArrastreMs);
        }
        Dormir(_pausaMs);
        int hecho = Boton(false, x1, y1);
        Dormir(_pausaMs);
        return hecho;
    }

    /// <summary>Escribe en la casilla activa (sdl_remoto.Juego.escribir): por caracter texto, pausa, tecla abajo,
    /// pausa, tecla arriba, pausa. La tecla es la del caracter si es alfanumerico de uno, si no "x".</summary>
    public List<int> Texto(string cadena)
    {
        var hechos = new List<int>();
        foreach (char c in cadena)
        {
            string minuscula = char.ToLowerInvariant(c).ToString();
            string tecla = (minuscula.Length == 1 && char.IsLetterOrDigit(c) && EntradaSdl.Teclas.ContainsKey(minuscula))
                ? minuscula : "x";
            hechos.Add(TextoEvento(c));
            Dormir(PausaTextoMs);
            Tecla(tecla, true);
            Dormir(PausaTextoMs);
            Tecla(tecla, false);
            Dormir(PausaTextoMs);
        }
        return hechos;
    }

    // Division entera hacia abajo (como // de Python), para que el arrastre coincida byte a byte con el laboratorio.
    private static int DivisionPiso(int a, int b)
    {
        int q = a / b, r = a % b;
        if (r != 0 && (r < 0) != (b < 0)) q--;
        return q;
    }
}
