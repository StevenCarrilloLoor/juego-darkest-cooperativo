using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace DDCoop.Juego;

/// <summary>
/// [Paquete] LAS OPCIONES DEL JUEGO QUE NECESITA EL COOPERATIVO HOY en el perfil cooperativo
/// (<c>&lt;usuario&gt;\Documents\Darkest\persist.options.json</c>, texto JSON; MEDIDO en las instancias del laboratorio):
/// las plantillas de pantalla y los puntos de clic son de 1280x720 y de la version en ESPANOL, en VENTANA, y la porteria
/// por zonas necesita la camara de combate SIN giro (trampa 12 de AGENTS.md; C-6 sin hacer). Asi se ponen las
/// instancias del laboratorio (<c>lab.py opciones</c>). Este fichero es solo del perfil COOPERATIVO (nunca el del juego
/// real de nadie): si no cuadra se corrige dejando al lado una copia del original y se dice que se cambio.
/// </summary>
public static class OpcionesDelCooperativo
{
    /// <summary>Clave -> valor JSON que hace falta.</summary>
    public static readonly IReadOnlyDictionary<string, string> Necesarias = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["language"] = "\"spanish\"",
        ["resolution"] = "[1280,720]",
        ["fullscreen"] = "[0]",
        ["combat_pivot_camera"] = "[0]",
    };

    /// <summary>La version de fichero que carga el juego: con otra, lo ignora ENTERO [MEDIDO 16-oct-2026, registro del juego:
    /// «Loaded version:2, is different then current version:1 for file:persist.options.json, nothing will be loaded»].</summary>
    public const int VersionDelFichero = 1;

    /// <summary>Lo que no cuadra: (clave, valor que tiene —«(no está)» si falta—, valor que hace falta). Vacio si todo
    /// cuadra. Si el fichero no existe o no se entiende, sale todo como «no está». La version del fichero va como
    /// <c>version</c>.</summary>
    public static IReadOnlyList<(string Clave, string Tiene, string HaceFalta)> QueNoCuadra(string rutaOpciones)
    {
        var valores = Valores(rutaOpciones);
        var salida = new List<(string, string, string)>();
        var version = Version(rutaOpciones);
        if (version != VersionDelFichero.ToString(CultureInfo.InvariantCulture)) salida.Add(("version", version, VersionDelFichero.ToString(CultureInfo.InvariantCulture)));
        foreach (var (clave, falta) in Necesarias)
        {
            var tiene = valores?[clave]?.ToJsonString() ?? "(no está)";
            if (!JsonNode.DeepEquals(valores?[clave], JsonNode.Parse(falta))) salida.Add((clave, tiene, falta));
        }

        return salida;
    }

    /// <summary>Pone las opciones que hacen falta (solo esas claves; lo demas se deja) y devuelve la frase de cada cambio.
    /// Antes copia el original a <c>persist.options.json.antes-del-cooperativo-&lt;fecha&gt;</c> (nunca se borra nada).
    /// Si el fichero no existe no hace nada (lo crea <see cref="Instalacion.PrepararUsuario"/>).</summary>
    public static IReadOnlyList<string> Ajustar(string rutaOpciones)
    {
        var falta = QueNoCuadra(rutaOpciones);
        if (falta.Count == 0 || !File.Exists(rutaOpciones)) return [];
        var raiz = JsonNode.Parse(File.ReadAllText(rutaOpciones)) ?? throw new FalloNativo("persist.options.json vacío: " + rutaOpciones);
        var valores = raiz["data"]?["values"]?.AsObject() ?? throw new FalloNativo("persist.options.json sin data.values: " + rutaOpciones);
        var copia = rutaOpciones + ".antes-del-cooperativo-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        File.Copy(rutaOpciones, copia, overwrite: false);
        foreach (var (clave, _, haceFalta) in falta)
        {
            if (clave == "version") raiz["version"] = VersionDelFichero;
            else valores[clave] = JsonNode.Parse(haceFalta);
        }
        File.WriteAllText(rutaOpciones, raiz.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        return falta.Select(f => Explicar(f.Clave, f.Tiene) + $" (copia del fichero anterior: «{Path.GetFileName(copia)}»)").ToList();
    }

    /// <summary>Que se cambio (o, con <paramref name="hecho"/> false, que hay que cambiar) y por que, en lenguaje llano.</summary>
    public static string Explicar(string clave, string tiene, bool hecho = true)
    {
        var (estaba, ahora) = (hecho ? "estaba" : "está", hecho ? "se ha puesto" : "hay que ponerlo");
        return clave switch
        {
            "version" => $"El fichero de opciones del juego del cooperativo {(hecho ? "era" : "es")} de la versión {tiene} y {(hecho ? "se ha puesto" : "hay que ponerlo")} en la {VersionDelFichero}, la única que carga el juego (con otra no lee ninguna opción y abre a pantalla completa y a su tamaño).",
            "language" => $"El juego del cooperativo {estaba} en «{tiene.Trim('"')}» y {ahora} en español: las plantillas de pantalla del cooperativo son de la versión en español.",
            "resolution" => $"La ventana del juego del cooperativo {estaba} a {tiene} y {ahora} a 1280x720: las plantillas de pantalla son de ese tamaño.",
            "fullscreen" => $"El juego del cooperativo {estaba} a pantalla completa y {ahora} en ventana (el cooperativo lo abre en ventana).",
            "combat_pivot_camera" => $"La cámara de combate {(hecho ? "giraba y se ha dejado fija" : "gira y hay que dejarla fija")}: el cooperativo necesita saber dónde está cada héroe y cada enemigo en la pantalla.",
            _ => $"Opción «{clave}» {(hecho ? "ajustada" : "por ajustar")}.",
        };
    }

    /// <summary>La <c>version</c> de arriba del fichero, como texto («(no está)» si no hay).</summary>
    private static string Version(string ruta)
    {
        try
        {
            return File.Exists(ruta) && JsonNode.Parse(File.ReadAllText(ruta))?["version"] is { } v ? v.ToJsonString() : "(no está)";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            return "(no está)";
        }
    }

    private static JsonObject? Valores(string ruta)
    {
        try
        {
            return File.Exists(ruta) ? JsonNode.Parse(File.ReadAllText(ruta))?["data"]?["values"]?.AsObject() : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>¿Trae el juego el idioma español? (<c>localization\spanish.loc2</c> es el fichero de textos que carga el
    /// juego en español; MEDIDO en la instalacion del dueno).</summary>
    public static bool TieneEspanol(string carpetaDelJuego) =>
        File.Exists(Path.Combine(carpetaDelJuego, "localization", "spanish.loc2"));
}
