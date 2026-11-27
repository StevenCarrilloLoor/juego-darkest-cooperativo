using System.Globalization;
using DDCoop.Juego;

namespace DDCoop.Demonio;

/// <summary>Lo que el demonio le cuenta a la App en un punto de la expedicion para que diga las cosas en llano (null = no
/// ha cambiado desde la ultima vez, no se repite).</summary>
/// <param name="Grupo">Lo de tras <c>EVT GRUPO</c>: <c>heroes=7,8,1,2</c> (ids de plantel por rango, el 1 primero).</param>
/// <param name="Enemigos">Lo de tras <c>EVT ENEMIGOS</c>: <c>lista="25:skeleton_defender_A:1;26:skeleton_militia_A:2"</c>.</param>
/// <param name="Salas">Lo de tras <c>EVT SALAS</c>: <c>aqui=rooC salas="rooA:-7,0;rooF:7,0"</c>.</param>
public sealed record LineasParaLaApp(string? Grupo, string? Enemigos, string? Salas)
{
    public static readonly LineasParaLaApp Nada = new(null, null, null);

    public bool Vacia => Grupo is null && Enemigos is null && Salas is null;
}

/// <summary>
/// [Paquete, M1 y m1] PURO (se prueba sin el juego): de lo que el juego dice en un punto a las lineas para la App.
///  - GRUPO (m1): EN COMBATE el orden de verdad es el del registro del combate (una emboscada baraja el grupo, un heroe se
///    mueve: MEDIDO en e2e_h5b del 16-oct-2026, la partida decia 1,2,7,8 y el combate 7,8,1,2); FUERA de combate, el de la
///    partida (<c>raid/party/heroes</c>).
///  - ENEMIGOS (M1): la clase del juego de cada enemigo del combate por su numero (el de <c>M25</c> en las acciones), para
///    que la App lo nombre con el nombre que le da el juego.
///  - SALAS (M1): donde queda cada sala del mapa desde el grupo, en unidades del mapa (dos salas contiguas distan 7; la y
///    crece hacia ABAJO, como el clic del mapa de <see cref="MapaDeMazmorra.DesdeLaLlama"/>), para decir «la sala de la
///    derecha» sin ensenar su id.
/// </summary>
public static class FormacionParaLaApp
{
    private static bool EsDeCombate(ClaseDePunto clase) => clase is ClaseDePunto.TurnoDeHeroe or ClaseDePunto.FinDeCombate;

    /// <summary>Los heroes del combate, por rango (vivos, con rango conocido).</summary>
    public static IReadOnlyList<int> GrupoDelCombate(IEnumerable<ActorEnCombate> formacion) =>
        formacion.Where(a => a.EsHeroe && !a.Cadaver && a.Rango > 0).OrderBy(a => a.Rango).ThenBy(a => a.Guid).Select(a => a.Guid).ToArray();

    public static string LineaDeEnemigos(IEnumerable<ActorEnCombate> formacion) =>
        "lista=\"" + string.Join(';', formacion.Where(a => !a.EsHeroe).OrderBy(a => a.Rango).ThenBy(a => a.Guid)
            .Select(a => string.Create(CultureInfo.InvariantCulture, $"{a.Guid}:{Limpio(a.Clase)}:{a.Rango}"))) + "\"";

    /// <summary>Donde queda cada sala desde el grupo (su sala, o su baldosa del pasillo); null sin mapa o sin zona.</summary>
    public static string? LineaDeSalas(MapaDeMazmorra? mapa)
    {
        if (mapa is null || mapa.Zona.Length == 0 || mapa.Salas.Count == 0) return null;
        (double X, double Y) aqui;
        try
        {
            aqui = mapa.Posicion(mapa.Zona, mapa.Baldosa, mapa.SalaAnterior.Length > 0 ? mapa.SalaAnterior : null);
        }
        catch (Exception ex) when (ex is KeyNotFoundException or ArgumentException or IndexOutOfRangeException or InvalidOperationException)
        {
            return null;
        }

        var salas = mapa.Salas.Values.OrderBy(s => s.Id, StringComparer.Ordinal)
            .Select(s => string.Create(CultureInfo.InvariantCulture, $"{Limpio(s.Id)}:{Math.Round(s.X - aqui.X, 1)},{Math.Round(s.Y - aqui.Y, 1)}"));
        return $"aqui={Limpio(mapa.Zona)} salas=\"{string.Join(';', salas)}\"";
    }

    /// <summary>Las lineas de este punto. <paramref name="formacion"/> la del combate (null fuera de combate o si no se pudo
    /// leer); <paramref name="mapa"/> el de la partida (solo hace falta fuera de combate).</summary>
    public static LineasParaLaApp Calcular(ClaseDePunto clase, IReadOnlyList<ActorEnCombate>? formacion, MapaDeMazmorra? mapa)
    {
        if (EsDeCombate(clase))
        {
            IReadOnlyList<int> grupo = formacion is null ? [] : GrupoDelCombate(formacion);
            var enemigos = clase == ClaseDePunto.TurnoDeHeroe && formacion is not null && formacion.Any(a => !a.EsHeroe) ? LineaDeEnemigos(formacion) : null;
            return new LineasParaLaApp(grupo.Count > 0 ? Programa.LineaDeGrupo(grupo) : null, enemigos, null);
        }

        IReadOnlyList<int> delMapa = mapa?.Incursion.Grupo ?? (IReadOnlyList<int>)[];
        return new LineasParaLaApp(delMapa.Count > 0 ? Programa.LineaDeGrupo(delMapa) : null, null, LineaDeSalas(mapa));
    }

    /// <summary>Solo lo que ha cambiado desde <paramref name="dicho"/> (lo ya dicho no se repite).</summary>
    public static LineasParaLaApp SoloLoNuevo(LineasParaLaApp ahora, LineasParaLaApp dicho) =>
        new(ahora.Grupo is not null && ahora.Grupo != dicho.Grupo ? ahora.Grupo : null,
            ahora.Enemigos is not null && ahora.Enemigos != dicho.Enemigos ? ahora.Enemigos : null,
            ahora.Salas is not null && ahora.Salas != dicho.Salas ? ahora.Salas : null);

    /// <summary>Lo dicho tras decir <paramref name="nuevo"/>.</summary>
    public static LineasParaLaApp Recordar(LineasParaLaApp dicho, LineasParaLaApp nuevo) =>
        new(nuevo.Grupo ?? dicho.Grupo, nuevo.Enemigos ?? dicho.Enemigos, nuevo.Salas ?? dicho.Salas);

    /// <summary>Un identificador del juego tal cual, sin lo que romperia la linea (espacios, comillas, separadores).</summary>
    private static string Limpio(string texto) =>
        new(texto.Where(c => !char.IsWhiteSpace(c) && c is not ('"' or ';' or ':' or ',' or '=')).ToArray());
}

/// <summary>
/// [D10, arreglos del paquete 16-oct-2026] LO YA CONTADO A LA APP, compartido entre el VIGIA (que en cada punto apunta lo que
/// ha dicho) y la cola del juego (que lo OLVIDA al cargar una partida, para que tras la carga se vuelva a contar todo). Antes
/// era un campo que el vigia leia y reescribia sin cerrojo: si la carga lo olvidaba entre la lectura y la escritura, el vigia
/// volvia a poner lo de antes y tras la carga no se contaba nada (JuegoReal.cs:240-242 frente a :768). Ahora leer y apuntar
/// van juntos bajo un cerrojo, y cada olvido sube la <see cref="Vuelta"/>: lo que el vigia calculo con el juego ANTES de una
/// carga (tomo la vuelta antes de leer el juego) se devuelve pero NO se apunta, asi el primer punto despues de la carga lo
/// cuenta todo.
/// </summary>
public sealed class LoContadoALaApp
{
    private readonly object _candado = new();
    private LineasParaLaApp _dicho = LineasParaLaApp.Nada;
    private long _vuelta;

    /// <summary>Sube con cada <see cref="Olvidar"/>. El vigia la toma ANTES de leer el juego y se la pasa a <see cref="Anotar"/>.</summary>
    public long Vuelta
    {
        get
        {
            lock (_candado) return _vuelta;
        }
    }

    /// <summary>Lo ultimo contado (para las pruebas y el diagnostico).</summary>
    public LineasParaLaApp Dicho
    {
        get
        {
            lock (_candado) return _dicho;
        }
    }

    /// <summary>Tras cargar una partida: se vuelve a contar todo.</summary>
    public void Olvidar()
    {
        lock (_candado)
        {
            _dicho = LineasParaLaApp.Nada;
            _vuelta++;
        }
    }

    /// <summary>Lo nuevo de <paramref name="ahora"/> frente a lo ya contado. Se apunta como contado solo si nadie lo ha olvidado
    /// desde <paramref name="vuelta"/>; si se olvido entretanto, se deja olvidado (el siguiente punto lo cuenta todo).</summary>
    public LineasParaLaApp Anotar(LineasParaLaApp ahora, long vuelta)
    {
        lock (_candado)
        {
            var nuevo = FormacionParaLaApp.SoloLoNuevo(ahora, _dicho);
            if (vuelta == _vuelta) _dicho = FormacionParaLaApp.Recordar(_dicho, nuevo);
            return nuevo;
        }
    }
}
