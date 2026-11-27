namespace DDCoop.Juego;

/// <summary>En que esta el juego, a grandes rasgos, segun su registro (y, para el menu, segun una plantilla).</summary>
public enum PantallaDelJuego
{
    /// <summary>No se sabe (recien lanzado, o acaba de salir de una incursion y el registro no dice a donde).</summary>
    Desconocida,
    Menu,
    Cargando,
    Pueblo,
    Mazmorra,
    Combate,
}

/// <summary>
/// Sigue `app.log` y lleva la cuenta de EN QUE PANTALLA esta el juego, sin mirar la ventana. Maquina de estados
/// PURA (no lee ficheros: recibe los <see cref="Suceso"/> que saca <see cref="RegistroDelJuego"/>), asi se prueba
/// contra registros reales. Lineas que mandan [MEDIDO, AGENTS.md del laboratorio 3.4 y los registros de las pruebas
/// A-E]:
///  - `Music - `                               -> el menu (ultima linea del arranque);
///  - `as_load_campaign`                       -> cargando la campana;
///  - `TownController: m_IsInputActive=1`      -> pueblo;  `DungeonController: m_IsInputActive=1` -> mazmorra;
///  - `Battle!` y `Battle: state change to X`  -> combate (hasta `bs_none`);
///  - `move to area 'rooX'|'corX', tile N`, `Moved onto areatile N` -> zona y baldosa;
///  - `GameControlMessageProcessor::Deinit.`   -> se ha desmontado la incursion (salida al menu, vuelta al pueblo
///    o cierre): la pantalla queda <see cref="PantallaDelJuego.Desconocida"/> hasta la linea siguiente que lo diga.
/// LO QUE EL REGISTRO NO DICE: que se ha vuelto al menu principal (por eso existe <see cref="Forzar"/>, que usa
/// quien lo ha comprobado con la plantilla `menu`), ni la zona tras CARGAR una partida (no hay `move to area` hasta
/// que el grupo se mueve: <see cref="Zona"/> queda vacia) ni el Butcher's Circus (no detectable aun).
/// No es segura entre hilos: quien la comparte la protege.
/// </summary>
public sealed class SeguimientoDePantalla
{
    public PantallaDelJuego Pantalla { get; private set; } = PantallaDelJuego.Desconocida;

    /// <summary>`rooX` (sala) o `corX` (pasillo); vacia si no se sabe (tras cargar, hasta que el grupo se mueva).</summary>
    public string Zona { get; private set; } = "";

    public int Baldosa { get; private set; }

    /// <summary>`bs_...` del combate en curso; vacio fuera de combate. `bs_?` = ha dicho `Battle!` y aun no hay estado.</summary>
    public string EstadoCombate { get; private set; } = "";

    /// <summary>Lo ultimo que dijo `m_IsInputActive` (false tambien mientras carga o con un dialogo modal).</summary>
    public bool EntradaActiva { get; private set; }

    /// <summary>Lineas procesadas que CUENTAN como actividad del juego (todas menos las de cursor, que salen al
    /// cambiar el foco de la ventana): si no sube, el juego no ha hecho nada que deje rastro.</summary>
    public long Actividad { get; private set; }

    /// <summary>Sube cada vez que cambia <see cref="Pantalla"/>.</summary>
    public long Cambios { get; private set; }

    /// <summary>Cuantas veces ha CARGADO una campana este proceso del juego (`as_load_campaign`). 0 = nunca: lo que
    /// tiene en memoria de la ranura es lo que leyo AL ARRANCAR (ver <see cref="JuegoEnMarcha"/>, trampa del arranque).</summary>
    public int Cargas { get; private set; }

    public bool EnSala => Zona.StartsWith("roo", StringComparison.Ordinal);
    public bool EnPasillo => Zona.StartsWith("co", StringComparison.Ordinal);

    public void Procesar(IEnumerable<Suceso> sucesos)
    {
        foreach (var s in sucesos) Procesar(s);
    }

    public void Procesar(Suceso s)
    {
        if (!s.Linea.Contains("cursor (", StringComparison.Ordinal)) Actividad++;
        switch (s.Tipo)
        {
            case TipoSuceso.EntradaActiva:
                EntradaActiva = s["activa"] == "si";
                if (EntradaActiva)
                    Poner(s["donde"] == "pueblo" ? PantallaDelJuego.Pueblo
                        : EstadoCombate.Length > 0 ? PantallaDelJuego.Combate : PantallaDelJuego.Mazmorra);
                break;

            case TipoSuceso.InicioCombate:
                if (EstadoCombate.Length == 0) EstadoCombate = "bs_?";
                Poner(PantallaDelJuego.Combate);
                break;

            case TipoSuceso.CambioEstadoCombate:
                if (s["a"] == "bs_none")
                {
                    EstadoCombate = "";
                    if (Pantalla == PantallaDelJuego.Combate) Poner(PantallaDelJuego.Mazmorra);
                }
                else
                {
                    EstadoCombate = s["a"];
                    if (Pantalla is PantallaDelJuego.Mazmorra or PantallaDelJuego.Combate) Poner(PantallaDelJuego.Combate);
                }

                break;

            case TipoSuceso.Zona:
                Zona = s["zona"];
                Baldosa = int.TryParse(s["baldosa"], out int b) ? b : 0;
                break;

            case TipoSuceso.Baldosa:
                Baldosa = int.TryParse(s["baldosa"], out int n) ? n : Baldosa;
                break;

            default:
                if (s.Linea.Contains("as_load_campaign", StringComparison.Ordinal))
                {
                    Cargas++;
                    Limpiar();
                    Poner(PantallaDelJuego.Cargando);
                }
                else if (s.Linea.Contains("GameControlMessageProcessor::Deinit", StringComparison.Ordinal))
                {
                    if (Pantalla is PantallaDelJuego.Mazmorra or PantallaDelJuego.Combate)
                    {
                        Limpiar();
                        Poner(PantallaDelJuego.Desconocida);
                    }
                }
                else if (Pantalla == PantallaDelJuego.Desconocida && Cambios == 0 && s.Linea.Contains("Music - ", StringComparison.Ordinal))
                {
                    Poner(PantallaDelJuego.Menu);
                }

                break;
        }
    }

    /// <summary>Lo dice quien lo ha COMPROBADO por otra via (la plantilla del menu tras salir de la campana).</summary>
    public void Forzar(PantallaDelJuego pantalla)
    {
        if (pantalla is PantallaDelJuego.Menu or PantallaDelJuego.Desconocida) Limpiar();
        Poner(pantalla);
    }

    private void Limpiar()
    {
        Zona = "";
        Baldosa = 0;
        EstadoCombate = "";
        EntradaActiva = false;
    }

    private void Poner(PantallaDelJuego pantalla)
    {
        if (Pantalla == pantalla) return;
        Pantalla = pantalla;
        Cambios++;
    }
}
