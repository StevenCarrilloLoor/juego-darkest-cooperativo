namespace DDCoop.App.Logica;

/// <summary>Una decision que el LIDER puede dar desde la App en un punto de mazmorra. <see cref="Plantilla"/> es la
/// orden de consola del demonio (<c>intento ...</c>); si lleva <c>{0}</c>, hace falta un dato (<see cref="Pide"/>).</summary>
public sealed record OpcionDeLider(string Texto, string Plantilla, string Pide = "")
{
    public bool NecesitaDato => Plantilla.Contains("{0}", StringComparison.Ordinal);
}

/// <summary>
/// Las ordenes de mazmorra que tiene sentido dar en cada punto (docs\DISENO-MAZMORRA-COOP.md, seccion 3). En el juego
/// real el lider decide EN SU JUEGO y la captura lo convierte en la orden (H4b); la App las ofrece como via de reserva
/// y para manejar el juego de mentira. Los identificadores (sala, curiosidad) son los de los ficheros del juego: la App
/// no se los inventa, los pide.
/// </summary>
public static class OrdenesDelLider
{
    public static IReadOnlyList<OpcionDeLider> Para(string punto) => punto switch
    {
        nameof(ClaseDePunto.Reposo) =>
        [
            new("Ir a la sala…", "intento ir {0}", "id de la sala (p. ej. rooSALA1)"),
            new("Acampar", "intento acampar"),
            new("Avivar la antorcha", "intento antorcha"),
            new("Retirarse de la misión", "intento retirar"),
            new("Dar la misión por cumplida", "intento fin"),
            // [H5b] En el juego real, tras un combate el punto puede quedar en reposo con el botin abierto.
            new("Recoger el botín", "intento botin coger"),
        ],
        nameof(ClaseDePunto.CuriosidadPendiente) =>
        [
            new("Abrirla a mano", "intento curio {0} mano", "id de la curiosidad"),
            new("Pasar de largo", "intento curio {0} pasar", "id de la curiosidad"),
        ],
        nameof(ClaseDePunto.TrampaPendiente) => [new("Desarmarla", "intento trampa desarmar"), new("Pisarla", "intento trampa pisar")],
        nameof(ClaseDePunto.ObstaculoPendiente) => [new("Con la pala", "intento obstaculo pala"), new("A mano", "intento obstaculo mano")],
        nameof(ClaseDePunto.HambrePendiente) => [new("Comer", "intento hambre comer"), new("Ayunar", "intento hambre ayunar")],
        nameof(ClaseDePunto.BotinPendiente) => [new("Cogerlo", "intento botin coger"), new("Dejarlo", "intento botin dejar")],
        nameof(ClaseDePunto.FinDeCombate) =>
        [
            new("Acampar", "intento acampar"), new("Seguir hacia la sala…", "intento ir {0}", "id de la sala"),
            // [H5b] Lo que el juego real deja tras un combate: botin abierto, mision cumplida (o retirarse).
            new("Recoger el botín", "intento botin coger"), new("Dar la misión por cumplida", "intento fin"), new("Retirarse de la misión", "intento retirar"),
        ],
        nameof(ClaseDePunto.DescansoDeCampamento) => [new("Descansar y levantar el campamento", "intento descanso")],
        _ => [],
    };

    /// <summary>La orden final. Lanza <see cref="ArgumentException"/> si falta el dato o lleva espacios.</summary>
    public static string Componer(OpcionDeLider opcion, string? dato)
    {
        if (!opcion.NecesitaDato) return opcion.Plantilla;
        var d = (dato ?? "").Trim();
        if (d.Length == 0) throw new ArgumentException($"«{opcion.Texto}» necesita {opcion.Pide}.");
        if (d.Any(char.IsWhiteSpace)) throw new ArgumentException($"{opcion.Pide}: sin espacios.");
        return string.Format(System.Globalization.CultureInfo.InvariantCulture, opcion.Plantilla, d);
    }
}

/// <summary>
/// SOLO PARA EL JUEGO DE MENTIRA: decide como lider sobre el mapa FIJO de <c>MazmorraSimulada</c> (rooENTRADA ->
/// rooSALA1 -> rooFINAL), igual que herramientas\e2e_h4_dobles. Sirve para el boton «decidir como el guion de
/// pruebas» y para las pruebas de punta a punta. No vale para el juego real.
/// </summary>
public sealed class PoliticaDelDoble
{
    private int _reposos;

    public string? Orden(string punto)
    {
        switch (punto)
        {
            case nameof(ClaseDePunto.Reposo):
                _reposos++;
                return _reposos switch { 1 => "intento ir rooSALA1", 2 => "intento ir rooFINAL", _ => "intento fin" };
            case nameof(ClaseDePunto.CuriosidadPendiente): return "intento curio altar mano";
            case nameof(ClaseDePunto.BotinPendiente): return "intento botin coger";
            case nameof(ClaseDePunto.TrampaPendiente): return "intento trampa desarmar";
            case nameof(ClaseDePunto.ObstaculoPendiente): return "intento obstaculo pala";
            case nameof(ClaseDePunto.HambrePendiente): return "intento hambre comer";
            case nameof(ClaseDePunto.FinDeCombate): return "intento acampar";
            case nameof(ClaseDePunto.DescansoDeCampamento): return "intento descanso";
            default: return null;
        }
    }
}
