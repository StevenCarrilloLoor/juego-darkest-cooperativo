using System.Text.Json;

namespace DDCoop.Sesion;

/// <summary>
/// Lo que la sesion guarda de un arranque para otro FUERA del registro (porque hace falta antes de tener
/// Guardian, y porque en D1 el registro no es durable): mi id de jugador, la partida, el mayor termino visto y
/// el directorio de miembros. Un JSON pequeno (<c>sesion.json</c>) en la carpeta de datos del demonio, escrito
/// de forma atomica: temporal + sustitucion, dejando la version anterior en <c>sesion.json.bak</c>.
/// Construirla no toca el disco. Un fichero ilegible NO se pisa en silencio: se aparta con otro nombre y se anota.
/// </summary>
public sealed class MemoriaDeSesion
{
    private const string Comp = "sesion";
    private const string NombreDeFichero = "sesion.json";

    private sealed class Datos
    {
        public int Version { get; set; } = 1;
        public ushort Yo { get; set; }
        public Guid Coven { get; set; }
        public string NombreCoven { get; set; } = "";
        public uint MayorTermino { get; set; }
        public List<Miembro> Directorio { get; set; } = new();
    }

    private sealed class Miembro
    {
        public ushort Jugador { get; set; }
        public string Nombre { get; set; } = "";
        public string Host { get; set; } = "";
        public ushort Puerto { get; set; }
    }

    private static readonly JsonSerializerOptions Opciones = new() { WriteIndented = true };
    private Datos _datos = new();

    public MemoriaDeSesion(string carpetaDeDatos, IRegistro registro)
    {
        CarpetaDeDatos = carpetaDeDatos;
        Registro = registro;
    }

    internal string CarpetaDeDatos { get; }
    internal IRegistro Registro { get; }
    internal string Ruta => Path.Combine(CarpetaDeDatos, NombreDeFichero);

    public IdJugador Yo => new(_datos.Yo);
    public IdCoven Coven => new(_datos.Coven);
    public string NombreCoven => _datos.NombreCoven;
    public Termino MayorTerminoVisto => new(_datos.MayorTermino);

    /// <summary>Los miembros tal como los dejo el ultimo Guardian. <c>Conectado</c> no se guarda: al cargar, nadie lo esta.</summary>
    public IReadOnlyList<EntradaDirectorio> Directorio =>
        _datos.Directorio.Select(m => new EntradaDirectorio(new IdJugador(m.Jugador), m.Nombre, m.Host, m.Puerto, false)).ToArray();

    /// <summary>Lee el fichero; si no existe, queda todo vacio (demonio nuevo). Sin carpeta de datos (cadena
    /// vacia) la memoria vive solo en el proceso: nada se lee ni se escribe.</summary>
    public void Cargar()
    {
        _datos = new Datos();
        if (string.IsNullOrEmpty(CarpetaDeDatos) || !File.Exists(Ruta)) return;
        try
        {
            var leidos = JsonSerializer.Deserialize<Datos>(File.ReadAllText(Ruta), Opciones);
            if (leidos is null || leidos.Version != 1) throw new JsonException($"version {leidos?.Version} desconocida");
            leidos.NombreCoven ??= "";
            leidos.Directorio ??= new List<Miembro>();
            leidos.Directorio.RemoveAll(m => m is null || m.Jugador == 0);
            foreach (var m in leidos.Directorio)
            {
                m.Nombre ??= "";
                m.Host ??= "";
            }

            _datos = leidos;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            // No se entiende: se APARTA (no se borra ni se pisa) y se empieza de cero.
            var apartado = Ruta + ".ilegible-" + Guid.NewGuid().ToString("N")[..8];
            try
            {
                File.Move(Ruta, apartado);
            }
            catch (Exception ex2) when (ex2 is IOException or UnauthorizedAccessException)
            {
                apartado = "(no se pudo apartar: " + ex2.Message + ")";
            }

            Registro.Error(Comp, "MEMORIA_ILEGIBLE", $"{Ruta}: {ex.Message}. Apartado como {apartado}; se empieza sin identidad.");
        }
    }

    public void GuardarIdentidad(IdJugador yo, IdCoven coven, string nombreCoven)
    {
        if (_datos.Yo == yo.Valor && _datos.Coven == coven.Valor && _datos.NombreCoven == nombreCoven) return;
        _datos.Yo = yo.Valor;
        _datos.Coven = coven.Valor;
        _datos.NombreCoven = nombreCoven ?? "";
        Escribir();
    }

    /// <summary>Solo sube. Se guarda ANTES de usar el termino (un Guardian nunca reutiliza uno tras reiniciar).</summary>
    public void GuardarTermino(Termino termino)
    {
        if (termino.Valor <= _datos.MayorTermino) return;
        _datos.MayorTermino = termino.Valor;
        Escribir();
    }

    public void GuardarDirectorio(IReadOnlyList<EntradaDirectorio> directorio)
    {
        var nuevo = directorio.Where(m => !m.Jugador.EsNinguno).OrderBy(m => m.Jugador.Valor)
            .Select(m => new Miembro { Jugador = m.Jugador.Valor, Nombre = m.Nombre, Host = m.Host, Puerto = m.Puerto }).ToList();
        if (nuevo.Count == _datos.Directorio.Count && nuevo.Zip(_datos.Directorio).All(p =>
                p.First.Jugador == p.Second.Jugador && p.First.Nombre == p.Second.Nombre && p.First.Host == p.Second.Host
                && p.First.Puerto == p.Second.Puerto))
            return;
        _datos.Directorio = nuevo;
        Escribir();
    }

    private void Escribir()
    {
        if (string.IsNullOrEmpty(CarpetaDeDatos)) return;
        try
        {
            Directory.CreateDirectory(CarpetaDeDatos);
            var temporal = Ruta + ".tmp";
            File.WriteAllText(temporal, JsonSerializer.Serialize(_datos, Opciones));
            if (File.Exists(Ruta)) File.Replace(temporal, Ruta, Ruta + ".bak");
            else File.Move(temporal, Ruta);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // La sesion sigue con lo que tiene en memoria; lo que se pierde es la identidad tras un reinicio.
            Registro.Error(Comp, "MEMORIA_NO_GUARDADA", $"{Ruta}: {ex.Message}");
        }
    }
}
