namespace DDCoop.Nucleo.Componentes;

// ---------------------------------------------------------------------------------------------------------
// ALMACEN DE BLOBS (lo implementa DDCoop.Blobs)
// ---------------------------------------------------------------------------------------------------------

public sealed record DescriptorBlob(IdBlob Id, long Tam, TipoBlob Tipo, string Etiqueta, long GuardadoUtcMs);

/// <summary>Fallo del almacen que no es "no lo tengo": disco lleno, blob corrupto en disco...</summary>
public sealed class AlmacenBlobsException(string mensaje, Exception? causa = null) : Exception(mensaje, causa);

/// <summary>
/// Almacen de blobs direccionado por contenido: el id ES el SHA-256. Guardar dos veces lo mismo es gratis y da
/// el mismo id. Nunca devuelve bytes que no casen con su id (al leer se vuelve a comprobar; un blob corrupto se
/// aparta a cuarentena, no se borra). Las escrituras son atomicas (fichero temporal + renombrado).
/// HILOS: metodos sincronos y rapidos para blobs de decenas de KB (el de incursion ronda los 80 KB); se
/// llaman desde el bucle. Una recepcion a medias sobrevive a reiniciar el demonio.
/// </summary>
public interface IAlmacenBlobs
{
    bool Contiene(IdBlob id);
    DescriptorBlob? Describir(IdBlob id);
    IReadOnlyList<DescriptorBlob> Listar();

    /// <summary>Guarda el contenido y devuelve su id. Idempotente.</summary>
    IdBlob Guardar(ReadOnlySpan<byte> contenido, TipoBlob tipo, string etiqueta);

    /// <summary>El contenido entero, ya verificado; null si no esta.</summary>
    byte[]? Leer(IdBlob id);

    /// <summary>Copia el trozo <paramref name="indice"/> (de <paramref name="tamTrozo"/> bytes; el ultimo puede
    /// ser menor) en <paramref name="destino"/>. Devuelve los bytes copiados; 0 si el blob no esta o el indice
    /// se sale.</summary>
    int LeerTrozo(IdBlob id, int indice, int tamTrozo, Span<byte> destino);

    /// <summary>
    /// Abre (o REANUDA, si habia una a medias con el mismo id, tamano y tamano de trozo) la recepcion de un
    /// blob. Si el blob ya esta completo en el almacen, la recepcion devuelta ya esta <c>Completa</c>.
    /// </summary>
    IRecepcionBlob AbrirRecepcion(IdBlob id, long tam, int tamTrozo, TipoBlob tipo, string etiqueta);
}

/// <summary>Una recepcion de blob en curso. <c>Dispose</c> cierra los ficheros SIN perder lo recibido.</summary>
public interface IRecepcionBlob : IDisposable
{
    IdBlob Id { get; }
    long Tam { get; }
    int TamTrozo { get; }
    int NumTrozos { get; }
    int TrozosRecibidos { get; }

    /// <summary>Estan todos los trozos (falta <c>Finalizar</c> para verificar el SHA-256 y publicar).</summary>
    bool Completa { get; }

    bool TieneTrozo(int indice);

    /// <summary>Tramos que faltan, en orden y fundidos: lo que va en el siguiente BLOB_WANT.</summary>
    IReadOnlyList<RangoTrozos> Faltan();

    /// <summary><c>Completo</c> = trozo aceptado (repetir un trozo ya recibido tambien); <c>TamanoIncorrecto</c>
    /// si el indice o el tamano no cuadran; <c>ErrorDeDisco</c>.</summary>
    ResultadoBlob EscribirTrozo(int indice, ReadOnlySpan<byte> datos);

    /// <summary>Verifica el SHA-256 del conjunto. <c>Completo</c> = publicado en el almacen;
    /// <c>HashIncorrecto</c> = lo recibido se aparta a cuarentena y hay que empezar de cero.</summary>
    ResultadoBlob Finalizar();
}

public sealed record EstadoTransferencia(IdBlob Blob, IdJugador Par, bool Entrante, long Tam, int NumTrozos,
    int TrozosHechos, bool Terminada, ResultadoBlob Resultado);

/// <summary>
/// Transferencia de blobs entre VECINOS de la estrella, con reanudacion. Protocolo (grupo 0x5):
///   emisor: BLOB_OFFER -> receptor: BLOB_WANT (los tramos que le faltan; todos si es nueva) o BLOB_DONE
///   (Completo si ya lo tenia, Rechazado si no lo quiere) -> emisor: BLOB_CHUNK... por el canal 1 ->
///   receptor: BLOB_DONE (Completo | HashIncorrecto).
///   Tambien al reves: quien quiere un blob del que solo sabe el id manda BLOB_WANT sin tramos; el que lo tiene
///   contesta BLOB_OFFER (y NADA mas: [D1] el receptor responde a esa oferta con su BLOB_WANT de tramos, como a
///   cualquier otra, y asi una peticion tambien REANUDA una recepcion a medias) o BLOB_DONE(NoDisponible).
///   REGLA DEL EMISOR: un BLOB_WANT de un blob para el que no tiene una oferta viva con ese vecino se contesta con
///   una oferta nueva, lleve o no tramos (los tramos solo valen contra el tamano de trozo de una oferta viva).
/// Si el par cae a medias, lo recibido queda en disco y la siguiente oferta o peticion sigue donde iba.
/// </summary>
public interface ITransferenciaDeBlobs : IManejadorDeMensajes
{
    /// <summary>Ofrece a un vecino un blob que esta en el almacen. False si no esta o el vecino no esta.</summary>
    bool Ofrecer(IdJugador destino, IdBlob blob);

    /// <summary>Pide a un vecino un blob del que solo se sabe el id. No hace nada si ya esta en el almacen
    /// (avisa <c>AlCompletar</c> en la siguiente vuelta del bucle).</summary>
    bool Pedir(IdJugador origen, IdBlob blob);

    IReadOnlyList<EstadoTransferencia> Transferencias { get; }

    /// <summary>Un blob ENTRANTE llego entero y verificado (ya esta en el almacen).</summary>
    event Action<IdBlob, IdJugador>? AlCompletar;

    /// <summary>[D1] Un blob SALIENTE llego entero al vecino: contesto BLOB_DONE(Completo) a nuestra oferta (lo
    /// recibio ahora o ya lo tenia).</summary>
    event Action<IdBlob, IdJugador>? AlEntregar;

    /// <summary>Una transferencia termino mal (en cualquier sentido).</summary>
    event Action<IdBlob, IdJugador, ResultadoBlob, string>? AlFallar;

    /// <summary>Un vecino cayo: sus transferencias se paran (lo recibido se conserva).</summary>
    void AlPerderJugador(IdJugador jugador);
}

// ---------------------------------------------------------------------------------------------------------
// BLOB DE INCURSION (lo implementa DDCoop.Blobs con el codec DSON de DDModManager.Core)
// ---------------------------------------------------------------------------------------------------------

public enum CodigoEmpaquetado : byte
{
    Ok = 0,
    FaltaFichero = 1,

    /// <summary>Un fichero de la partida no es DSON binario (partida recien creada, todavia en texto plano).</summary>
    NoEsDson = 2,

    /// <summary>Un fichero no supera la ida y vuelta byte a byte con el codec: NO se publica (regla heredada del
    /// codec: nunca se escribe ni se publica lo que no supera la ida y vuelta).</summary>
    NoSuperaIdaYVuelta = 3,
    HeroeNoEncontrado = 4,
    BlobCorrupto = 5,
    VersionNoSoportada = 6,
    ErrorDeDisco = 7,
    PerfilNoPermitido = 8,

    /// <summary>[D1] Un fichero de la carpeta cambio de tamano o de fecha MIENTRAS se leia (el juego estaba
    /// guardando): no se publica una mezcla de dos momentos. Se reintenta con el disco quieto.</summary>
    PerfilCambiando = 9,
}

/// <summary>Una pieza del blob de incursion: un fichero entero o un fichero DSON podado a un subarbol.</summary>
/// <param name="Nombre">Nombre del fichero de partida del que sale (<c>persist.raid.json</c>...).</param>
/// <param name="Podada">False = el fichero entero; true = solo las ramas de los heroes o banderas que viajan.</param>
/// <param name="VersionPersist">El entero <c>version</c> de ese fichero.</param>
public sealed record PiezaDeBlob(string Nombre, bool Podada, int VersionPersist, byte[] Datos);

/// <summary>El blob de incursion ya abierto y validado (ARQUITECTURA 3.4). No lleva fecha ni nada que dependa
/// del momento o de la maquina: su contenido sale solo de la partida y de la lista de heroes.</summary>
public sealed record ContenidoBlobIncursion(IdSesion Sesion, IReadOnlyList<UidHeroe> Heroes,
    IReadOnlyList<PiezaDeBlob> Piezas);

public sealed record ResultadoEmpaquetado(CodigoEmpaquetado Codigo, string Detalle, byte[] Blob)
{
    public bool Ok => Codigo == CodigoEmpaquetado.Ok;
}

public sealed record ResultadoDesempaquetado(CodigoEmpaquetado Codigo, string Detalle, ContenidoBlobIncursion? Contenido)
{
    public bool Ok => Codigo == CodigoEmpaquetado.Ok;
}

/// <param name="CarpetaRespaldo">Donde quedo la copia de lo que habia antes de escribir.</param>
public sealed record ResultadoInstalacion(CodigoEmpaquetado Codigo, string Detalle, string CarpetaRespaldo)
{
    public bool Ok => Codigo == CodigoEmpaquetado.Ok;
}

/// <summary>
/// Produce y consume el blob de incursion: <c>persist.map.json</c> + <c>persist.raid.json</c> enteros, las ramas
/// de los heroes participantes de <c>persist.roster.json</c>, las baratijas referenciadas de
/// <c>persist.estate.json</c> y las banderas de incursion de <c>persist.game.json</c>, cada pieza con su
/// <c>version</c>. Trabaja SOLO con carpetas de perfil que se le pasan: nunca busca la partida real, y se niega
/// (PerfilNoPermitido) si la ruta cae bajo las carpetas prohibidas de la regla 1 de AGENTS.md.
/// DETERMINISTA: mismas entradas = mismos bytes = mismo id de blob.
/// </summary>
public interface IEmpaquetadorIncursion
{
    /// <summary>Lee la partida, valida la ida y vuelta de cada fichero DSON que toca y empaqueta.</summary>
    ResultadoEmpaquetado Empaquetar(string carpetaPerfil, IdSesion sesion, IReadOnlyList<UidHeroe> heroes);

    /// <summary>Abre y valida un blob (formato, versiones, que cada pieza DSON se parsea). No toca el disco.</summary>
    ResultadoDesempaquetado Desempaquetar(ReadOnlySpan<byte> blob);

    /// <summary>Escribe el blob en un perfil GESTIONADO: copia de seguridad completa antes, ficheros enteros
    /// sustituidos, ramas trasplantadas, y cada fichero resultante vuelto a parsear. Si algo falla, restaura.</summary>
    ResultadoInstalacion Instalar(ContenidoBlobIncursion contenido, string carpetaPerfilDestino);
}

// ---------------------------------------------------------------------------------------------------------
// [D1] BLOB DE PERFIL COMPLETO (lo implementa DDCoop.Blobs). Es el primitivo de ARQUITECTURA-v2 3.6: la carpeta
// de partida entera viaja del Guardian a los demas. Los ficheros son BYTES: aqui nadie interpreta DSON.
// ---------------------------------------------------------------------------------------------------------

/// <summary>Un fichero del perfil dentro del blob.</summary>
/// <param name="Ruta">Ruta RELATIVA a la carpeta del perfil, con <c>/</c> y con las mayusculas tal cual estan en
/// disco (<c>persist.raid.json</c>).</param>
public sealed record FicheroDePerfil(string Ruta, long Tam, Huella256 Sha256);

/// <param name="Ficheros">El indice, en el orden del blob (ordinal por ruta). Vacio si no hubo exito.</param>
public sealed record ResultadoEmpaquetadoPerfil(CodigoEmpaquetado Codigo, string Detalle, byte[] Blob,
    IReadOnlyList<FicheroDePerfil> Ficheros)
{
    public bool Ok => Codigo == CodigoEmpaquetado.Ok;
}

public sealed record ResultadoIndicePerfil(CodigoEmpaquetado Codigo, string Detalle, IReadOnlyList<FicheroDePerfil> Ficheros)
{
    public bool Ok => Codigo == CodigoEmpaquetado.Ok;
}

/// <summary>
/// Produce y consume el blob de PERFIL COMPLETO: todos los ficheros de una carpeta de partida (<c>profile_N</c>),
/// tal cual. DETERMINISTA: mismos ficheros con los mismos bytes = mismo blob = mismo <see cref="IdBlob"/>, en
/// cualquier maquina y en cualquier momento (no lleva fechas, atributos ni nada de la maquina; el orden es el
/// ordinal de las rutas). Trabaja SOLO con las carpetas que se le pasan y se niega (<c>PerfilNoPermitido</c>), al
/// leer y al escribir, si caen bajo las carpetas prohibidas de la regla 1 de AGENTS.md (la partida real del
/// dueno y la carpeta del juego). Formato del contenedor: docs\DISENO-DEMONIO.md, seccion «Blob de perfil».
/// </summary>
public interface IEmpaquetadorDePerfil
{
    /// <summary>Lee la carpeta (recursivo) y empaqueta. No escribe nada. <c>FaltaFichero</c> si la carpeta no
    /// existe o esta vacia; <c>PerfilCambiando</c> si algo cambio mientras se leia.</summary>
    ResultadoEmpaquetadoPerfil Empaquetar(string carpetaPerfil);

    /// <summary>Abre y valida un blob SIN tocar el disco: formato, rutas seguras (relativas, sin <c>..</c>, sin
    /// nombres reservados, sin repetidos), tamanos y el SHA-256 de cada fichero.</summary>
    ResultadoIndicePerfil LeerIndice(ReadOnlySpan<byte> blob);

    /// <summary>
    /// Deja <paramref name="carpetaDestino"/> con EXACTAMENTE los ficheros del blob. Nunca borra: lo que hubiera
    /// antes en el destino se MUEVE entero a una carpeta nueva dentro de <paramref name="carpetaRespaldos"/>
    /// (que vuelve en <c>CarpetaRespaldo</c>; vacia si no habia nada o si el destino ya era identico). Cada
    /// fichero escrito se vuelve a leer y a resumir. Si algo falla a medias, se deshace: lo escrito se aparta al
    /// respaldo y lo que habia vuelve a su sitio.
    /// </summary>
    ResultadoInstalacion Desempaquetar(ReadOnlySpan<byte> blob, string carpetaDestino, string carpetaRespaldos);
}

// ---------------------------------------------------------------------------------------------------------
// PARIDAD DE CONTENIDO (lo implementa DDCoop.Paridad con el escaner y el orden de carga de DDModManager.Core)
// ---------------------------------------------------------------------------------------------------------

/// <summary>De donde sale la huella de contenido de ESTA maquina. Todas las rutas son de solo lectura.</summary>
public sealed record OrigenContenido
{
    /// <summary>Ruta de <c>Darkest.exe</c>; vacia = demonio sin juego (huella de ejecutable vacia).</summary>
    public string RutaEjecutable { get; init; } = "";

    /// <summary><c>_windows</c> o <c>_windowsnosteam</c>.</summary>
    public string Variante { get; init; } = "";

    /// <summary>Raiz del juego (con <c>dlc\</c> y <c>mods\</c>); vacia = sin juego.</summary>
    public string CarpetaJuego { get; init; } = "";

    /// <summary>Carpeta de Workshop (<c>steamapps\workshop\content\262060</c>), si existe.</summary>
    public string CarpetaWorkshop { get; init; } = "";

    /// <summary><c>appmanifest_262060.acf</c>, de donde sale la compilacion; vacia = no se sabe.</summary>
    public string RutaManifiestoSteam { get; init; } = "";

    /// <summary>Carpeta del perfil de la campana compartida (<c>profile_N</c>), con sus <c>persist.*.json</c>.</summary>
    public string CarpetaPerfil { get; init; } = "";

    /// <summary>Otras carpetas con mods que cuenten como locales.</summary>
    public IReadOnlyList<string> CarpetasDeModsExtra { get; init; } = [];
}

public enum ModoDeListas : byte
{
    /// <summary>Listas distintas con conjunto resuelto IDENTICO: se avisa y se deja entrar (ARQUITECTURA 3.10-5).</summary>
    AvisarSiOverlayIgual = 0,

    /// <summary>Cualquier diferencia de listas bloquea.</summary>
    BloquearSiempre = 1,
}

public sealed record PoliticaParidad
{
    public ModoDeListas Listas { get; init; } = ModoDeListas.AvisarSiOverlayIgual;

    /// <summary>Diferencias que se mandan como mucho en un veredicto (el resto se cuenta en <c>DiferenciasOmitidas</c>).</summary>
    public int MaxDiferencias { get; init; } = 200;

    /// <summary>False solo en pruebas: no comparar el ejecutable ni la compilacion.</summary>
    public bool CompararEjecutable { get; init; } = true;

    public static PoliticaParidad PorDefecto { get; } = new();
}

/// <summary>
/// Paridad de contenido (ARQUITECTURA 3.10). Dos operaciones puras de cara al resto: calcular el manifiesto de
/// esta maquina y comparar dos manifiestos. No sabe nada de red.
/// </summary>
public interface IParidad
{
    /// <summary>
    /// Escanea y calcula el manifiesto completo, con su <c>HuellaTotal</c>. PESADO (lee y resume todos los
    /// ficheros de todos los mods): se llama FUERA del bucle (<c>Task.Run</c>) y admite cancelacion. No lanza
    /// por un mod ilegible: lo refleja en el manifiesto.
    /// </summary>
    MsjManifiestoParidad CalcularManifiesto(OrigenContenido origen, CancellationToken cancelacion = default);

    /// <summary>
    /// Compara lo que tiene el Guardian (<paramref name="esperado"/>) con lo que trae el aspirante
    /// (<paramref name="obtenido"/>). Barato y sin E/S: se llama desde el bucle. Recalcula la huella total de
    /// los dos (no se fia de la declarada). El veredicto trae las diferencias redactadas para una persona, las
    /// que bloquean primero.
    /// </summary>
    MsjVeredictoParidad Comparar(MsjManifiestoParidad esperado, MsjManifiestoParidad obtenido, PoliticaParidad? politica = null);
}

/// <summary>
/// Las definiciones CANONICAS de las huellas de paridad: son parte del contrato (dos maquinas tienen que
/// calcular lo mismo), por eso viven en el nucleo y no en DDCoop.Paridad. Puras, sin E/S.
/// </summary>
public static class HuellasDeParidad
{
    /// <summary>
    /// Huella de un conjunto de ficheros (el contenido de un mod, o el conjunto resuelto de todos): SHA-256
    /// sobre, por cada fichero y en orden ORDINAL de ruta, <c>cadena(ruta) + 32 bytes de su SHA-256</c>. La
    /// ruta va normalizada (minusculas invariantes y barras <c>/</c>): es la <c>ModFile.Key</c> del escaner.
    /// Una ruta repetida es un error del que llama.
    /// </summary>
    public static Huella256 DeFicheros(IEnumerable<KeyValuePair<string, Huella256>> ficheros)
    {
        var ordenados = ficheros.OrderBy(f => f.Key, StringComparer.Ordinal).ToList();
        for (var i = 1; i < ordenados.Count; i++)
            if (string.Equals(ordenados[i - 1].Key, ordenados[i].Key, StringComparison.Ordinal))
                throw new ArgumentException($"Ruta repetida en el conjunto: {ordenados[i].Key}", nameof(ficheros));

        var e = new EscritorBinario(SinLimites, 64 * 1024);
        foreach (var f in ordenados)
        {
            e.Cadena(f.Key);
            e.Huella(f.Value);
        }

        return Huella256.Calcular(e.Escrito);
    }

    /// <summary>Huella de una lista de mods EN SU ORDEN: por cada entrada, <c>cadena(origen) + cadena(nombre)</c>.</summary>
    public static Huella256 DeLista(IEnumerable<(string Origen, string Nombre)> entradas)
    {
        var e = new EscritorBinario(SinLimites);
        foreach (var (origen, nombre) in entradas)
        {
            e.Cadena(origen);
            e.Cadena(nombre);
        }

        return Huella256.Calcular(e.Escrito);
    }

    /// <summary>
    /// La huella total de un manifiesto: SHA-256 de sus campos en el orden del cable, SIN <c>HuellaTotal</c> y sin
    /// lo que es solo para ensenar (de cada mod NO entran <c>Titulo</c>, <c>NumFicheros</c> ni <c>Bytes</c>). Las
    /// listas de DLC, de versiones y de nombres no ASCII se ordenan (ordinal) antes; la de mods va en su orden.
    /// </summary>
    public static Huella256 Total(MsjManifiestoParidad m)
    {
        var e = new EscritorBinario(SinLimites);
        e.Huella(m.ExeSha256);
        e.Cadena(m.BuildId);
        e.Cadena(m.Variante);
        e.ListaCadenas(m.DlcEnPartida.OrderBy(x => x, StringComparer.Ordinal).ToArray());
        e.ListaCadenas(m.CarpetasDlc.OrderBy(x => x, StringComparer.Ordinal).ToArray());
        e.ListaCadenas(m.DlcPresentados.OrderBy(x => x, StringComparer.Ordinal).ToArray());
        e.Cuenta(m.Mods.Count);
        foreach (var mod in m.Mods)
        {
            e.Cadena(mod.NombreEnPartida);
            e.Cadena(mod.Origen);
            e.I32(mod.Orden);
            e.Bool(mod.Activo);
            e.I32(mod.OrdenActivo);
            e.Huella(mod.HuellaContenido);
        }

        e.Huella(m.HuellaListaAplicada);
        e.Huella(m.HuellaListaPersistente);
        e.Huella(m.HuellaOverlayEfectivo);
        var versiones = m.VersionesPersist.OrderBy(v => v.Fichero, StringComparer.Ordinal).ToArray();
        e.Cuenta(versiones.Length);
        foreach (var v in versiones)
        {
            e.Cadena(v.Fichero);
            e.I32(v.Version);
        }

        e.ListaCadenas(m.InformeNoAscii.OrderBy(x => x, StringComparer.Ordinal).ToArray());
        return Huella256.Calcular(e.Escrito);
    }

    /// <summary>El mismo manifiesto con su <c>HuellaTotal</c> recalculada.</summary>
    public static MsjManifiestoParidad ConTotal(MsjManifiestoParidad m) => m with { HuellaTotal = Total(m) };

    // Para calcular huellas no aplican los limites de una trama (un conjunto resuelto son decenas de miles de rutas).
    private static readonly LimitesProtocolo SinLimites = new()
    {
        MaxLongitudTrama = int.MaxValue,
        MaxBytesCadena = ushort.MaxValue,
        MaxElementosLista = ushort.MaxValue,
        MaxBytesBloque = int.MaxValue - 64,
    };
}
