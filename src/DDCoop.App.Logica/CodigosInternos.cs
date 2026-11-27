using System.Text.RegularExpressions;

namespace DDCoop.App.Logica;

/// <summary>
/// [M1] ¿Lleva un texto para una persona algun CODIGO INTERNO del cooperativo o del juego? Es la comprobacion de que el
/// indicador, la superposicion y la pestana Actividad hablan en llano (la usan las pruebas y
/// <c>herramientas\e2e_paquete</c>, que lee los textos de cada App). Cuenta como codigo: la gramatica del cable
/// (<c>Habilidad H8 …</c>, <c>IrASala</c>, <c>Obstaculo pala</c>…), los numeros de heroe y de enemigo (<c>H8</c>, <c>M25</c>),
/// rangos y secuencias del cable (<c>@1</c>, <c>#4</c>, <c>-&gt;</c>), los ids de sala y pasillo (<c>rooF</c>, <c>coA2</c>) y los
/// ids del juego con guion bajo (<c>gods_hand</c>, <c>skeleton_militia_A</c>) y [D9] el nombre de la pieza interna que la App
/// maneja por debajo (<c>demonio</c>: «Arrancando el demonio…» salia en el indicador). Excepcion medida: «del demonio» NO cuenta,
/// porque es parte de nombres DEL JUEGO en espanol que la Actividad dice tal cual («Atracción del demonio», habilidad del
/// Ocultista; «Caldero del demonio», un abalorio: <c>combat_skill_name_occultist_daemons_pull</c> y
/// <c>str_inventory_title_trinketdemons_cauldron</c> de la instalacion del dueno, 20-oct-2026). NO cuenta la etiqueta fija de
/// cada jugador (<c>J1</c>..<c>J4</c>): la pidio el dueno en todas partes (docs\DISENO-APP.md 0.c, punto 1).
/// </summary>
public static partial class CodigosInternos
{
    [GeneratedRegex(@"\b(Habilidad|Pasar|Mover|Campamento|Objeto|Retirada) [HM]\d+|\b(IrASala|AndarHasta|CruzarPuerta|ObjetoMazmorra|RetirarDeMision|FinDeMision)\b" +
                    @"|\bCurio \S+ (mano|objeto|pasar)\b|\b(Trampa|Obstaculo|Hambre|Botin|Antorcha) (desarmar|pisar|pala|mano|comer|ayunar|coger|dejar|subir|bajar)\b" +
                    @"|\b[HM]\d+\b|@\d|#\d|->|\broo[A-Z]\w*|\bco[A-Z][A-Za-z0-9]*\b|\b[a-z]+(_[A-Za-z0-9]+)+\b|\bEVT\b" +
                    @"|(?<!\bdel )\b[Dd]emonios?\b", RegexOptions.CultureInvariant)]
    private static partial Regex Patron();

    /// <summary>True si <paramref name="texto"/> lleva un codigo interno; <paramref name="cual"/> = el primero encontrado.</summary>
    public static bool Tiene(string texto, out string cual)
    {
        var m = Patron().Match(texto ?? "");
        cual = m.Success ? m.Value : "";
        return m.Success;
    }
}
