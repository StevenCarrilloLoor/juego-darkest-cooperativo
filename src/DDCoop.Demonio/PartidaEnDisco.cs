using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using DDCoop.Juego;
using DDModManager.Core.Dson;

namespace DDCoop.Demonio;

/// <summary>
/// [E3b] LO QUE LA EXPEDICION LEE DE LA PARTIDA EN DISCO (codec DSON del Gestor de Mods, <c>DDModManager.Core</c>):
///
/// 1. LA HUELLA DE ESTADO (docs\DISENO-EXPEDICION.md seccion 6, esquema 1): SHA-256 de la forma CANONICA de
///    <c>persist.raid.json</c>, <c>persist.roster.json</c> y <c>persist.map.json</c>, en ese orden, mas el generador
///    <c>battle</c>. Forma canonica = una linea <c>ruta=hexadecimal del valor</c> por campo, con los hijos de cada
///    objeto en orden ORDINAL de nombre (estable: los repetidos conservan su orden) y los ficheros DSON INCRUSTADOS
///    (cada heroe del plantel es uno) abiertos y recorridos igual; asi no entran ni el relleno ni los bits sueltos
///    que el juego deja sin limpiar. Se QUITA lo que es de cada maquina o de cada carga [MEDIDO: gemelas del
///    laboratorio, E2 y su verificacion V2]: todo <c>stat_database</c> (marcas de tiempo y contadores que suben al
///    cargar), todo campo cuyo nombre lleve <c>time_stamp</c>, <c>timestamp</c>, <c>elapsed</c> o <c>date_time</c>, y
///    <c>nextGuid</c> y <c>buff_group_next_guid</c> (suben 2-3 por carga).
/// 2. LAS RANURAS de combate de un heroe: el orden de <c>selected_combat_skills</c> de la partida ES el de las teclas
///    1..4 del estandarte [MEDIDO por el apartado de combate del laboratorio], no el del fichero de la clase.
///
/// Solo LEE (lectura compartida: el juego puede estar escribiendo; si un fichero sale a medias, se reintenta).
/// </summary>
public static class PartidaEnDisco
{
    public static readonly string[] FicherosDeEstado = ["persist.raid.json", "persist.roster.json", "persist.map.json"];

    private static bool Excluido(string nombre) =>
        nombre is "stat_database" or "nextGuid" or "buff_group_next_guid"
        || nombre.Contains("time_stamp", StringComparison.OrdinalIgnoreCase) || nombre.Contains("timestamp", StringComparison.OrdinalIgnoreCase)
        || nombre.Contains("elapsed", StringComparison.OrdinalIgnoreCase) || nombre.Contains("date_time", StringComparison.OrdinalIgnoreCase);

    /// <summary>La huella de estado de esa carpeta de partida. <paramref name="volcado"/>, si se da, recibe las lineas
    /// canonicas (para comparar dos juegos campo a campo cuando difieren). Sin incursion en la carpeta (no hay
    /// <c>persist.raid.json</c>): <see cref="HuellaDeEstado.Ninguna"/>.</summary>
    /// <param name="contadores">Si se da, recibe (en la misma forma <c>ruta=hexadecimal</c>) los CONTADORES DE GUID que
    /// la huella deja FUERA (<c>nextGuid</c>, <c>buff_group_next_guid</c>): no entran en el SHA-256; son para que una
    /// traza o una prueba pueda decir si, ademas, dos juegos los llevan iguales (seccion 6 del diseno).</param>
    public static HuellaDeEstado Huella(string carpetaPerfil, uint battle, List<string>? volcado = null, List<string>? contadores = null)
    {
        if (!File.Exists(Path.Combine(carpetaPerfil, FicherosDeEstado[0]))) return HuellaDeEstado.Ninguna;
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Span<byte> largo = stackalloc byte[4];
        foreach (var fichero in FicherosDeEstado)
        {
            var raiz = Leer(Path.Combine(carpetaPerfil, fichero));
            var lineas = new List<string>();
            if (raiz is not null) Recorrer(raiz, fichero + ":", lineas, contadores);
            else lineas.Add(fichero + ":(no esta)");
            foreach (var linea in lineas)
            {
                var bytes = Encoding.UTF8.GetBytes(linea);
                BinaryPrimitives.WriteUInt32LittleEndian(largo, (uint)bytes.Length);
                sha.AppendData(largo);
                sha.AppendData(bytes);
            }

            volcado?.AddRange(lineas);
        }

        Span<byte> h = stackalloc byte[Huella256.Tam];
        sha.GetHashAndReset(h);
        return new HuellaDeEstado(HuellaDeEstado.EsquemaActual, battle, Huella256.DeBytes(h));
    }

    /// <summary>Los ids de las habilidades de combate EQUIPADAS de ese heroe (id de plantel), en el orden de sus
    /// ranuras 1..4. Vacio si la partida no lo dice.</summary>
    public static IReadOnlyList<string> RanurasDe(string carpetaPerfil, int heroe)
    {
        var raiz = Leer(Path.Combine(carpetaPerfil, "persist.roster.json"));
        var heroes = raiz is null ? null : Buscar(raiz, "heroes");
        var ficha = heroes?.Child(heroe.ToString(System.Globalization.CultureInfo.InvariantCulture));
        var equipadas = ficha is null ? null : Buscar(ficha, "selected_combat_skills");
        return equipadas is null ? [] : equipadas.Children.Select(c => c.Name).ToArray();
    }

    /// <summary>Las ranuras de todos los heroes del plantel: id de plantel -> ids de habilidad en orden.</summary>
    public static IReadOnlyDictionary<int, IReadOnlyList<string>> Ranuras(string carpetaPerfil)
    {
        var salida = new SortedDictionary<int, IReadOnlyList<string>>();
        var raiz = Leer(Path.Combine(carpetaPerfil, "persist.roster.json"));
        var heroes = raiz is null ? null : Buscar(raiz, "heroes");
        if (heroes is null) return salida;
        foreach (var ficha in heroes.Children)
            if (int.TryParse(ficha.Name, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var id)
                && Buscar(ficha, "selected_combat_skills") is { } equipadas)
                salida[id] = equipadas.Children.Select(c => c.Name).ToArray();
        return salida;
    }

    /// <summary>[Modo manual] Como se llama cada heroe del plantel y de que clase es, SEGUN LA PARTIDA (el registro del
    /// juego los trae traducidos y ambiguos): id de plantel -> (nombre que le puso el jugador o el juego, id de clase).
    /// Lo que la partida no diga queda en «».</summary>
    public static IReadOnlyDictionary<int, (string Nombre, string Clase)> Heroes(string carpetaPerfil)
    {
        var salida = new SortedDictionary<int, (string, string)>();
        var raiz = Leer(Path.Combine(carpetaPerfil, "persist.roster.json"));
        var heroes = raiz is null ? null : Buscar(raiz, "heroes");
        if (heroes is null) return salida;
        foreach (var ficha in heroes.Children)
        {
            if (!int.TryParse(ficha.Name, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var id)) continue;
            var actor = Buscar(ficha, "actor");
            var nombre = actor?.Child("name")?.AsString() ?? actor?.Child("name_id")?.AsString() ?? "";
            salida[id] = (nombre, Buscar(ficha, "heroClass")?.AsString() ?? "");
        }

        return salida;
    }

    /// <summary>[H4b] EL MAPA de la incursion en curso (porte de <c>estado_partida._mapa</c> del laboratorio):
    /// <c>persist.map.json</c> = <c>map/entrance_id</c> + <c>map/static_dynamic/static_save/areas</c> (parte FIJA: tipo de
    /// zona, `mappos`, `door_to`, obstaculo; puede venir INCRUSTADA) + <c>map/static_dynamic/areas</c> (parte que CAMBIA:
    /// `content`, `curio_prop`, `trap`, `knowledge`, `reversed`); y de <c>persist.raid.json</c> donde esta el grupo
    /// (`in_area`, `areatile`, `last_room_id`). Null si no hay incursion. Solo LEE.</summary>
    public static MapaDeMazmorra? Mapa(string carpetaPerfil)
    {
        var raizMapa = Leer(Path.Combine(carpetaPerfil, "persist.map.json"));
        if (raizMapa is null || !File.Exists(Path.Combine(carpetaPerfil, FicherosDeEstado[0]))) return null;
        var mapa = Buscar(raizMapa, "map") ?? raizMapa;
        var sd = Hijo(mapa, "static_dynamic");
        var fijas = sd is null ? Hijo(mapa, "areas") : (Hijo(sd, "static_save") is { } ss ? Hijo(ss, "areas") : null);
        var vivas = sd is null ? fijas : Hijo(sd, "areas");
        if (fijas is null) return null;

        var salas = new List<SalaDeMapa>();
        var pasillos = new List<PasilloDeMapa>();
        foreach (var f in Abrir(fijas)?.Children ?? [])
        {
            var v = vivas is null ? null : Hijo(vivas, f.Name);
            var tilesF = Hijo(f, "tiles");
            var tilesV = v is null ? null : Hijo(v, "tiles");
            var casillas = new List<CasillaDeMapa>();
            var extremos = new List<string>();
            int n = 0;
            foreach (var cf in Abrir(tilesF)?.Children ?? [])
            {
                var cv = tilesV is null ? null : Hijo(tilesV, cf.Name);
                var (x, y) = Par(Hijo(cf, "mappos"));
                uint obstaculo = (uint)Entero(Hijo(cf, "obstacle") ?? (cv is null ? null : Hijo(cv, "obstacle")));
                casillas.Add(new CasillaDeMapa(n++, x, y, Entero(cv is null ? null : Hijo(cv, "content")),
                    (uint)Entero(cv is null ? null : Hijo(cv, "curio_prop")), (uint)Entero(cv is null ? null : Hijo(cv, "trap")),
                    obstaculo, Entero(cv is null ? null : Hijo(cv, "knowledge"))));
                var destino = Hijo(cf, "door_to") is { } d ? Zona(Hijo(d, "area_to")) : null;
                extremos.Add(destino ?? "none");
            }

            int kind = Entero(Hijo(f, "kind"));
            if (kind == 1)
            {
                var finales = new[] { extremos.FirstOrDefault() ?? "none", extremos.LastOrDefault() ?? "none" }.Where(e => e != "none").ToArray();
                if (finales.Length == 2)
                    pasillos.Add(new PasilloDeMapa(f.Name, finales[0], finales[1], casillas, v is not null && Bool(Hijo(v, "reversed"))));
            }
            else if (casillas.Count > 0)
            {
                var c0 = casillas[0] with { Conocimiento = v is null ? 0 : Entero(Hijo(v, "knowledge")) };
                salas.Add(new SalaDeMapa(f.Name, c0.X, c0.Y, c0));
            }
        }

        var raid = Leer(Path.Combine(carpetaPerfil, "persist.raid.json"));
        string zona = raid is null ? "" : Zona(Buscar(raid, "in_area")) ?? "";
        int baldosa = raid is null ? 0 : Entero(Buscar(raid, "areatile"));
        string anterior = raid is null ? "" : Zona(Buscar(raid, "last_room_id")) ?? "";
        return new MapaDeMazmorra(Zona(Hijo(mapa, "entrance_id")) ?? "", salas, pasillos, zona, baldosa, anterior)
        {
            Incursion = raid is null ? DatosDeIncursion.Vacios : Incursion(raid, Leer(Path.Combine(carpetaPerfil, "persist.roster.json"))),
        };
    }

    /// <summary>[H4c] Grupo, inventario, acampada y hambre de <c>persist.raid.json</c> (`party/heroes`,
    /// `party/inventory/items` en orden y sin huecos, `party/hunger_room_buffer`, `camp/phase` y
    /// `camp/camping_skill_points`) y las habilidades de acampada de cada heroe de <c>persist.roster.json</c>
    /// (`selected_camping_skills`, en el orden de las ranuras del estandarte [MEDIDO 2026-10-16]).</summary>
    private static DatosDeIncursion Incursion(DsonNode raid, DsonNode? roster)
    {
        var grupo = Buscar(raid, "party");
        int[] heroes = grupo is null ? [] : VectorDeEnteros(Hijo(grupo, "heroes"));
        var objetos = new List<ObjetoDeInventario>();
        var inventario = grupo is null ? null : Hijo(grupo, "inventory");
        foreach (var o in Abrir(inventario is null ? null : Hijo(inventario, "items"))?.Children ?? [])
        {
            string id = Hijo(o, "id")?.AsString() ?? "", tipo = Hijo(o, "type")?.AsString() ?? "";
            objetos.Add(new ObjetoDeInventario(id.Length > 0 ? id : tipo, Entero(Hijo(o, "amount"))));
        }

        var acampada = Buscar(raid, "camp");
        var habilidades = new SortedDictionary<int, IReadOnlyList<string>>();
        if (roster is not null && Buscar(roster, "heroes") is { } fichas)
            foreach (var ficha in Abrir(fichas)?.Children ?? [])
                if (int.TryParse(ficha.Name, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var id)
                    && Buscar(ficha, "selected_camping_skills") is { } elegidas)
                    habilidades[id] = (Abrir(elegidas)?.Children ?? []).Select(c => c.Name).ToArray();
        return new DatosDeIncursion(heroes, objetos, Entero(Hijo(acampada, "phase")), Entero(Hijo(acampada, "camping_skill_points")),
            habilidades, grupo is null ? 0 : Entero(Hijo(grupo, "hunger_room_buffer")));
    }

    /// <summary>Un vector de enteros DSON: <c>int32 n</c> y <c>n</c> enteros de 4 bytes (`dson._enteros` del laboratorio).</summary>
    private static int[] VectorDeEnteros(DsonNode? n)
    {
        if (n is not { IsObject: false } || n.Value.Length < 4) return [];
        int cuantos = BinaryPrimitives.ReadInt32LittleEndian(n.Value);
        if (cuantos < 0 || 4 + 4 * cuantos > n.Value.Length) return [];
        return Enumerable.Range(0, cuantos).Select(i => BinaryPrimitives.ReadInt32LittleEndian(n.Value.AsSpan(4 + 4 * i))).ToArray();
    }

    /// <summary>El hijo con ese nombre, abriendo un fichero DSON incrustado si el nodo lo es.</summary>
    private static DsonNode? Hijo(DsonNode? nodo, string nombre) => Abrir(nodo)?.Child(nombre);

    private static DsonNode? Abrir(DsonNode? nodo) => nodo is null ? null : nodo.IsObject ? nodo : Incrustado(nodo);

    /// <summary>Un id de zona: en binario son 4 bytes con sus 4 letras (`rooH`; `dson.codigo4` del laboratorio); en la
    /// semilla de texto, una cadena. «none» o vacio = ninguna.</summary>
    private static string? Zona(DsonNode? n)
    {
        if (n is null || n.IsObject) return null;
        var texto = n.AsString();
        if (texto is null && n.Value.Length == 4 && n.Value.All(b => b is >= 0x20 and < 0x7F)) texto = System.Text.Encoding.ASCII.GetString(n.Value);
        return texto is null or "" or "none" ? null : texto;
    }

    private static int Entero(DsonNode? n) => n is { IsObject: false, Value.Length: >= 4 } ? BinaryPrimitives.ReadInt32LittleEndian(n.Value) : 0;

    private static bool Bool(DsonNode? n) => n is { IsObject: false, Value.Length: >= 1 } && n.Value[0] != 0;

    private static (double X, double Y) Par(DsonNode? n) =>
        n is { IsObject: false, Value.Length: >= 8 }
            ? (BinaryPrimitives.ReadSingleLittleEndian(n.Value), BinaryPrimitives.ReadSingleLittleEndian(n.Value.AsSpan(4)))
            : (0, 0);

    private static DsonNode? Leer(string ruta)
    {
        for (var intento = 0; ; intento++)
        {
            try
            {
                if (!File.Exists(ruta)) return null;
                byte[] bytes;
                using (var f = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    bytes = new byte[f.Length];
                    f.ReadExactly(bytes);
                }

                return DsonFile.Parse(bytes).Root;
            }
            catch (Exception ex) when (ex is IOException or DsonFormatException or UnauthorizedAccessException or ArgumentException or EndOfStreamException)
            {
                // El juego lo esta escribiendo ahora mismo: se espera un instante y se vuelve a leer.
                if (intento >= 8) throw new JuegoException(CodigoErrorJuego.Fallo, $"No se puede leer la partida «{ruta}»: {ex.Message}");
                Thread.Sleep(60);
            }
        }
    }

    /// <summary>Si ese campo guarda un fichero DSON incrustado (<c>int32 largo</c> + fichero entero), su raiz.</summary>
    private static DsonNode? Incrustado(DsonNode nodo)
    {
        var v = nodo.Value;
        if (nodo.IsObject || v.Length < 72 || BinaryPrimitives.ReadUInt32LittleEndian(v.AsSpan(4)) != DsonFile.Magic) return null;
        try
        {
            return DsonFile.Parse(v[4..]).Root;
        }
        catch (Exception ex) when (ex is DsonFormatException or ArgumentException)
        {
            return null;
        }
    }

    private static void Recorrer(DsonNode nodo, string ruta, List<string> lineas, List<string>? contadores = null)
    {
        if (nodo.IsObject)
        {
            foreach (var hijo in nodo.Children.OrderBy(c => c.Name, StringComparer.Ordinal))   // OrderBy es estable
            {
                if (Excluido(hijo.Name))
                {
                    if (contadores is not null && !hijo.IsObject && hijo.Name is "nextGuid" or "buff_group_next_guid")
                        contadores.Add(ruta + "/" + hijo.Name + "=" + Convert.ToHexString(hijo.Value));
                    continue;
                }

                Recorrer(hijo, ruta + "/" + hijo.Name, lineas, contadores);
            }

            return;
        }

        if (Incrustado(nodo) is { } dentro) Recorrer(dentro, ruta + "@", lineas, contadores);
        else lineas.Add(ruta + "=" + Convert.ToHexString(nodo.Value));
    }

    /// <summary>El primer descendiente con ese nombre (a lo ancho), abriendo los ficheros incrustados.</summary>
    private static DsonNode? Buscar(DsonNode raiz, string nombre)
    {
        var cola = new Queue<DsonNode>();
        cola.Enqueue(raiz);
        while (cola.Count > 0)
        {
            var nodo = cola.Dequeue();
            var dentro = nodo.IsObject ? nodo : Incrustado(nodo);
            if (dentro is null) continue;
            foreach (var hijo in dentro.Children)
            {
                if (hijo.Name == nombre) return hijo;
                cola.Enqueue(hijo);
            }
        }

        return null;
    }
}
