namespace DDCoop.Juego;

/// <summary>
/// Recetas de entrada como LISTAS de pasos (espera en ms antes de cada evento + los 56 bytes del evento), para
/// mandarlas ENTERAS en una orden `secuencia` del agente: los tiempos los pone el hilo principal del juego, no el
/// que las manda. Son las mismas recetas que <see cref="EmisorSdl"/> ejecuta en vivo, pero sin bloquear al que
/// llama. El timestamp del evento da igual (SDL_PushEvent lo pisa, y la porteria compara los 56 bytes menos la
/// marca de tiempo), asi que se construyen con timestamp 0.
/// </summary>
public static class RecetasSdl
{
    public readonly record struct Paso(int EsperaMs, byte[] Evento);

    public const int PausaMs = 60;
    public const int PausaTextoMs = 50;

    /// <summary>El raton ha entrado y la ventana tiene el foco (sdl_remoto.Juego.foco).</summary>
    public static List<Paso> Foco(uint ventana = 1) => new()
    {
        new(0, EntradaSdl.Ventana(0, ventana, EntradaSdl.VentanaEntra)),
        new(0, EntradaSdl.Ventana(0, ventana, EntradaSdl.VentanaFoco)),
    };

    /// <summary>Clic entero: acercar el raton, posarlo, bajar y subir el boton (lab.Instancia.clic).</summary>
    public static List<Paso> Clic(int x, int y, int boton = EntradaSdl.BotonIzquierdo, uint ventana = 1, int pausaMs = PausaMs) => new()
    {
        new(0, EntradaSdl.Movimiento(0, ventana, x - 2, y - 2, 0, 0)),
        new(0, EntradaSdl.Movimiento(0, ventana, x, y, 2, 2)),
        new(pausaMs, EntradaSdl.Boton(0, ventana, true, x, y, boton)),
        new(pausaMs, EntradaSdl.Boton(0, ventana, false, x, y, boton)),
    };

    /// <summary>Pulsar y soltar una tecla con una pausa en medio (lab.Instancia.tecla).</summary>
    public static List<Paso> Pulsar(string tecla, uint ventana = 1, int pausaMs = PausaMs) => new()
    {
        new(0, EntradaSdl.Tecla(0, ventana, tecla, true)),
        new(pausaMs, EntradaSdl.Tecla(0, ventana, tecla, false)),
    };

    /// <summary>Mantener una tecla abajo `ms` y soltarla (andar): abajo ahora, arriba `ms` despues.</summary>
    public static List<Paso> Mantener(string tecla, int ms, uint ventana = 1) => new()
    {
        new(0, EntradaSdl.Tecla(0, ventana, tecla, true)),
        new(Math.Max(0, ms), EntradaSdl.Tecla(0, ventana, tecla, false)),
    };

    /// <summary>La decision de combate: tecla de habilidad (1..4) y clic sobre el objetivo. Un solo camino de
    /// codigo (regla 2 del protocolo). Mismos tiempos que espejo_de_combate.aplicar_propio.</summary>
    public static List<Paso> HabilidadSobreObjetivo(int habilidad, int x, int y, uint ventana = 1) => new()
    {
        new(0, EntradaSdl.Tecla(0, ventana, habilidad.ToString(), true)),
        new(PausaMs, EntradaSdl.Tecla(0, ventana, habilidad.ToString(), false)),
        new(2 * PausaMs, EntradaSdl.Movimiento(0, ventana, x - 2, y - 2, 1, 1)),
        new(0, EntradaSdl.Movimiento(0, ventana, x, y, 2, 2)),
        new(PausaMs, EntradaSdl.Boton(0, ventana, true, x, y)),
        new(PausaMs, EntradaSdl.Boton(0, ventana, false, x, y)),
    };

    /// <summary>Escribir texto caracter a caracter (sdl_remoto.Juego.escribir): por cada uno, el evento de texto,
    /// y la tecla abajo y arriba con pausas (la del caracter si es alfanumerico de uno, si no "x").</summary>
    public static List<Paso> Texto(string cadena, uint ventana = 1, int pausaMs = PausaTextoMs)
    {
        var pasos = new List<Paso>();
        foreach (char c in cadena)
        {
            string min = char.ToLowerInvariant(c).ToString();
            string tecla = (min.Length == 1 && char.IsLetterOrDigit(c) && EntradaSdl.Teclas.ContainsKey(min)) ? min : "x";
            pasos.Add(new(0, EntradaSdl.Texto(0, ventana, c)));
            pasos.Add(new(pausaMs, EntradaSdl.Tecla(0, ventana, tecla, true)));
            pasos.Add(new(pausaMs, EntradaSdl.Tecla(0, ventana, tecla, false)));
        }
        return pasos;
    }
}
