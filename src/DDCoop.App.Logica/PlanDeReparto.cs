using System.Globalization;

namespace DDCoop.App.Logica;

public sealed record HeroeDelPlan(int Id, string Nombre, string Clase, int Rango)
{
    public string Actor => "H" + Id.ToString(CultureInfo.InvariantCulture);
    public string Etiqueta => Nombre.Length > 0 ? Nombre : $"Héroe {Id}";
    public string Detalle => (Clase.Length > 0 ? Clase + " · " : "") + $"rango {Rango} · {Actor}";
}

public sealed record JugadorDelPlan(string Id, string Nombre, bool Conectado)
{
    public string Etiqueta => Nombre.Length > 0 ? $"{Nombre} ({Id})" : Id;
}

/// <summary>
/// EL BORRADOR DEL REPARTO de la pantalla tipo Baldur's Gate 3: que jugador lleva cada heroe. Lo edita el anfitrion
/// (arrastrando las fichas de los heroes o con el desplegable de cada uno) y, al aplicarlo, sale la orden de consola
/// <c>reparto J1=1,2 J2=7,8</c>, que el Guardian valida y anota en el registro ordenado (todos ven el mismo reparto:
/// <see cref="VistaDeLaSala.Reparto"/>). El protocolo da al Guardian los heroes que no salgan; el borrador los
/// nombra SIEMPRE todos, para que no haya sorpresas.
/// </summary>
public sealed class PlanDeReparto
{
    private readonly Dictionary<int, string> _duenos = new();

    public PlanDeReparto(IEnumerable<HeroeDelPlan> heroes, IEnumerable<JugadorDelPlan> jugadores, string guardian, IReadOnlyDictionary<int, string>? actual = null)
    {
        Heroes = heroes.OrderBy(h => h.Rango).ThenBy(h => h.Id).ToArray();
        Jugadores = jugadores.OrderBy(j => NumeroDe(j.Id)).ToArray();
        Guardian = guardian;
        foreach (var h in Heroes)
        {
            var dueno = actual is not null && actual.TryGetValue(h.Id, out var j) && Jugadores.Any(x => x.Id == j) ? j : guardian;
            _duenos[h.Id] = dueno;
        }
    }

    public IReadOnlyList<HeroeDelPlan> Heroes { get; }
    public IReadOnlyList<JugadorDelPlan> Jugadores { get; }
    public string Guardian { get; }

    /// <summary>Sube cada vez que el borrador cambia (para que la ventana sepa si repintar).</summary>
    public int Version { get; private set; }

    public string DuenoDe(int heroe) => _duenos.TryGetValue(heroe, out var j) ? j : Guardian;

    public IReadOnlyList<HeroeDelPlan> HeroesDe(string jugador) => Heroes.Where(h => DuenoDe(h.Id) == jugador).ToArray();

    public void Asignar(int heroe, string jugador)
    {
        if (Heroes.All(h => h.Id != heroe)) throw new ArgumentException($"No hay ningún héroe {heroe} en esta expedición.");
        if (Jugadores.All(j => j.Id != jugador)) throw new ArgumentException($"No hay ningún jugador {jugador} en la partida.");
        if (_duenos[heroe] == jugador) return;
        _duenos[heroe] = jugador;
        Version++;
    }

    /// <summary>Todos los heroes para un jugador.</summary>
    public void TodoA(string jugador)
    {
        foreach (var h in Heroes) Asignar(h.Id, jugador);
    }

    /// <summary>
    /// Reparto equitativo entre los jugadores CONECTADOS, en bloques seguidos por rango (con dos jugadores y cuatro
    /// heroes: el anfitrion la primera linea, rangos 1-2, y el otro la segunda, 3-4). Si sobran heroes, los primeros
    /// jugadores llevan uno mas.
    /// </summary>
    public void RepartirEquitativo()
    {
        var conectados = Jugadores.Where(j => j.Conectado).ToList();
        if (conectados.Count == 0) conectados = Jugadores.Where(j => j.Id == Guardian).ToList();
        if (conectados.Count == 0 || Heroes.Count == 0) return;
        var porJugador = Heroes.Count / conectados.Count;
        var sobran = Heroes.Count % conectados.Count;
        var i = 0;
        for (var k = 0; k < conectados.Count; k++)
        {
            var cuantos = porJugador + (k < sobran ? 1 : 0);
            for (var n = 0; n < cuantos && i < Heroes.Count; n++, i++) Asignar(Heroes[i].Id, conectados[k].Id);
        }
    }

    /// <summary>Lo que IMPIDE aplicar el reparto.</summary>
    public IReadOnlyList<string> Problemas()
    {
        var p = new List<string>();
        if (Heroes.Count == 0) p.Add("No hay héroes que repartir: el juego aún no ha dicho quién va en la expedición.");
        foreach (var h in Heroes)
        {
            var j = Jugadores.FirstOrDefault(x => x.Id == DuenoDe(h.Id));
            if (j is null) p.Add($"{h.Etiqueta} no tiene dueño.");
            else if (!j.Conectado) p.Add($"{h.Etiqueta} es de {j.Etiqueta}, que no está conectado.");
        }

        return p;
    }

    /// <summary>Lo que se puede aplicar pero conviene saber.</summary>
    public IReadOnlyList<string> Avisos() =>
        Jugadores.Where(j => j.Conectado && HeroesDe(j.Id).Count == 0).Select(j => $"{j.Etiqueta} no lleva ningún héroe: solo mirará.").ToArray();

    /// <summary><c>reparto J1=1,2 J2=7,8</c>, con todos los heroes y los jugadores por orden.</summary>
    public string OrdenDeConsola() =>
        "reparto " + string.Join(' ', Jugadores
            .Select(j => (j.Id, Ids: Heroes.Where(h => DuenoDe(h.Id) == j.Id).Select(h => h.Id.ToString(CultureInfo.InvariantCulture)).ToArray()))
            .Where(x => x.Ids.Length > 0)
            .Select(x => $"{x.Id}={string.Join(',', x.Ids)}"));

    /// <summary>True si el borrador dice lo mismo que el reparto confirmado.</summary>
    public bool IgualA(IReadOnlyDictionary<int, string> confirmado) =>
        Heroes.All(h => confirmado.TryGetValue(h.Id, out var j) ? j == DuenoDe(h.Id) : DuenoDe(h.Id) == Guardian);

    /// <summary>El borrador de partida a partir de lo que sabe la App: heroes conocidos, jugadores de la sala y el
    /// reparto confirmado.</summary>
    public static PlanDeReparto Desde(VistaDeLaSala v) =>
        new(v.Heroes.Select(h => new HeroeDelPlan(h.Id, h.Nombre, h.Clase, h.Rango)),
            v.Jugadores.Select(j => new JugadorDelPlan(j.Id, j.Nombre, j.Conectado)),
            v.Guardian.Length > 0 ? v.Guardian : v.Yo,
            v.Reparto);

    private static int NumeroDe(string id) =>
        id.Length > 1 && int.TryParse(id.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : int.MaxValue;
}
