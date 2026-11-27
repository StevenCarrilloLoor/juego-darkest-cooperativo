using System.Text;
using DDCoop.Blobs;

namespace DDCoop.Blobs.Pruebas;

/// <summary>
/// El blob de PERFIL COMPLETO: empaquetar una carpeta de partida de forma determinista y dejarla identica en otra
/// carpeta, sin borrar nunca nada y sin tocar jamas las carpetas prohibidas. Usa las partidas de laboratorio
/// copiadas en tests\datos (binarios DSON de verdad, tratados como bytes).
/// </summary>
public class PerfilPruebas
{
    private sealed class Montaje
    {
        public BucleManual Bucle { get; } = new();
        public RegistroEnMemoria Registro { get; }
        public EmpaquetadorDePerfil Empaquetador { get; }
        public string Raiz { get; } = DatosDePruebas.CarpetaTemporal("perfil");
        public string Respaldos => Path.Combine(Raiz, "respaldos");

        public Montaje()
        {
            Registro = new RegistroEnMemoria(Bucle.Reloj);
            // Raices prohibidas de pega (dentro de la carpeta temporal): las de verdad no se rozan ni para probar.
            Empaquetador = new EmpaquetadorDePerfil(Bucle.Reloj, Registro, [Path.Combine(Raiz, "partida-real-de-pega")]);
        }

        public string Carpeta(string nombre) => Path.Combine(Raiz, nombre);
    }

    private static string PerfilDePrueba(string nombre) => DatosDePruebas.Perfil(typeof(PerfilPruebas).Assembly, nombre);

    /// <summary>Ruta relativa (con /) -> bytes de cada fichero de una carpeta.</summary>
    private static SortedDictionary<string, byte[]> Leer(string carpeta)
    {
        var r = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var f in Directory.GetFiles(carpeta, "*", SearchOption.AllDirectories))
            r[Path.GetRelativePath(carpeta, f).Replace('\\', '/')] = File.ReadAllBytes(f);
        return r;
    }

    private static void ExigirIdenticas(string esperada, string obtenida)
    {
        var a = Leer(esperada);
        var b = Leer(obtenida);
        Assert.Equal(a.Keys, b.Keys);
        foreach (var (ruta, bytes) in a) Assert.True(bytes.AsSpan().SequenceEqual(b[ruta]), $"«{ruta}» difiere");
    }

    /// <summary>Crea un enlace de directorio de los que no piden privilegios (junction, <c>mklink /J</c>).</summary>
    private static void CrearEnlace(string enlace, string destino)
    {
        using var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink /J \"{enlace}\" \"{destino}\"")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;
        p.WaitForExit(10_000);
        Assert.True(Directory.Exists(enlace) && (File.GetAttributes(enlace) & FileAttributes.ReparsePoint) != 0, "no se pudo crear el enlace de la prueba");
    }

    private static void Sembrar(string carpeta, params (string Ruta, string Texto)[] ficheros)
    {
        foreach (var (ruta, texto) in ficheros)
        {
            var completa = Path.Combine(carpeta, ruta.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(completa)!);
            File.WriteAllText(completa, texto, new UTF8Encoding(false));
        }
    }

    // -----------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("pueblo-semana1", 13)]
    [InlineData("ruinas-3-salas", 17)]
    public void Una_partida_de_verdad_va_y_vuelve_identica_y_su_blob_es_determinista(string perfil, int numFicheros)
    {
        var m = new Montaje();
        var origen = PerfilDePrueba(perfil);
        var r1 = m.Empaquetador.Empaquetar(origen);
        Assert.True(r1.Ok, r1.Detalle);
        Assert.Equal(numFicheros, r1.Ficheros.Count);
        Assert.Equal(r1.Ficheros.Select(f => f.Ruta).OrderBy(x => x, StringComparer.Ordinal), r1.Ficheros.Select(f => f.Ruta));
        Assert.Contains(r1.Ficheros, f => f.Ruta == "persist.game.json");
        var antes = Leer(origen);
        Assert.All(r1.Ficheros, f => Assert.Equal((antes[f.Ruta].LongLength, Huella256.Calcular(antes[f.Ruta])), (f.Tam, f.Sha256)));

        // Determinista: otra pasada, y una COPIA en otra carpeta (otras fechas, otro sitio), dan los mismos bytes.
        var copia = DatosDePruebas.CopiaTemporalDePerfil(typeof(PerfilPruebas).Assembly, perfil);
        foreach (var f in Directory.GetFiles(copia)) File.SetLastWriteTimeUtc(f, new DateTime(2001, 2, 3, 4, 5, 6, DateTimeKind.Utc));
        Assert.Equal(r1.Blob, m.Empaquetador.Empaquetar(origen).Blob);
        Assert.Equal(r1.Blob, m.Empaquetador.Empaquetar(copia).Blob);
        var id = IdBlob.De(r1.Blob);

        // El indice se lee sin tocar el disco y dice lo mismo.
        var indice = m.Empaquetador.LeerIndice(r1.Blob);
        Assert.True(indice.Ok, indice.Detalle);
        Assert.Equal(r1.Ficheros, indice.Ficheros);

        // Desempaquetar en una carpeta que no existe: identica, byte a byte; y vuelta a empaquetar da el MISMO blob.
        var destino = m.Carpeta("destino\\profile_0");
        var instalado = m.Empaquetador.Desempaquetar(r1.Blob, destino, m.Respaldos);
        Assert.True(instalado.Ok, instalado.Detalle);
        Assert.Equal("", instalado.CarpetaRespaldo);
        ExigirIdenticas(origen, destino);
        Assert.Equal(id, IdBlob.De(m.Empaquetador.Empaquetar(destino).Blob));
        Assert.False(Directory.Exists(m.Respaldos));
        Assert.Empty(Directory.GetFiles(destino, "*.ddcoop-tmp", SearchOption.AllDirectories));

        // Otra vez sobre el mismo destino: ya esta identico y no se toca nada.
        var fechas = Directory.GetFiles(destino).ToDictionary(f => f, File.GetLastWriteTimeUtc);
        var repetido = m.Empaquetador.Desempaquetar(r1.Blob, destino, m.Respaldos);
        Assert.True(repetido.Ok);
        Assert.Equal("", repetido.CarpetaRespaldo);
        Assert.All(fechas, f => Assert.Equal(f.Value, File.GetLastWriteTimeUtc(f.Key)));
        Assert.All(antes, f => Assert.Equal(f.Value, File.ReadAllBytes(Path.Combine(origen, f.Key)))); // y el origen sigue igual
    }

    [Fact]
    public void Cambiar_un_byte_un_nombre_o_el_conjunto_de_ficheros_cambia_el_blob()
    {
        var m = new Montaje();
        var a = m.Carpeta("a");
        Sembrar(a, ("persist.game.json", "uno"), ("persist.raid.json", "dos"));
        var id = IdBlob.De(m.Empaquetador.Empaquetar(a).Blob);

        var b = m.Carpeta("b");
        Sembrar(b, ("persist.game.json", "uno"), ("persist.raid.json", "doS"));
        var c = m.Carpeta("c");
        Sembrar(c, ("persist.game.json", "uno"), ("persist.Raid.json", "dos"));
        var d = m.Carpeta("d");
        Sembrar(d, ("persist.game.json", "uno"), ("persist.raid.json", "dos"), ("novelty_tracker.json", ""));
        var e = m.Carpeta("e");
        Sembrar(e, ("persist.raid.json", "dos"), ("persist.game.json", "uno")); // lo mismo, creado en otro orden

        var ids = new[] { b, c, d }.Select(x => IdBlob.De(m.Empaquetador.Empaquetar(x).Blob)).ToArray();
        Assert.DoesNotContain(id, ids);
        Assert.Equal(3, ids.Distinct().Count());
        Assert.Equal(id, IdBlob.De(m.Empaquetador.Empaquetar(e).Blob));
    }

    [Fact]
    public void Lo_que_habia_en_el_destino_se_aparta_entero_y_no_se_borra_nada()
    {
        var m = new Montaje();
        var origen = m.Carpeta("origen");
        Sembrar(origen, ("persist.game.json", "nuevo juego"), ("persist.raid.json", "nueva incursion"),
            ("Sub Carpeta/烈阳 ñ.dat", "unicode y espacios"), ("sub carpeta 2/a/b/c.bin", "hondo"), ("vacio.json", ""));
        var blob = m.Empaquetador.Empaquetar(origen).Blob;

        var destino = m.Carpeta("destino");
        Sembrar(destino, ("persist.game.json", "juego VIEJO"), ("persist.town.json", "pueblo viejo que el blob no trae"),
            ("vacio.json/dentro.txt", "aqui «vacio.json» era una CARPETA"), ("copias/2026/x.bak", "copia vieja"));
        var previo = Leer(destino);

        var r = m.Empaquetador.Desempaquetar(blob, destino, m.Respaldos);
        Assert.True(r.Ok, r.Detalle);
        ExigirIdenticas(origen, destino);
        Assert.StartsWith(m.Respaldos, r.CarpetaRespaldo);
        Assert.Equal(previo.Keys, Leer(r.CarpetaRespaldo).Keys); // TODO lo de antes esta en el respaldo, con su ruta
        Assert.All(previo, f => Assert.Equal(f.Value, Leer(r.CarpetaRespaldo)[f.Key]));
        Assert.False(Directory.Exists(Path.Combine(destino, "copias"))); // las carpetas que quedaron vacias se quitan
        Assert.True(m.Registro.Hay("PERFIL_DESEMPAQUETADO"));

        // Otra instalacion distinta encima: otro respaldo, sin pisar el primero.
        Sembrar(origen, ("persist.game.json", "mas nuevo todavia"));
        var r2 = m.Empaquetador.Desempaquetar(m.Empaquetador.Empaquetar(origen).Blob, destino, m.Respaldos);
        Assert.True(r2.Ok, r2.Detalle);
        Assert.NotEqual(r.CarpetaRespaldo, r2.CarpetaRespaldo);
        Assert.Equal("nuevo juego", File.ReadAllText(Path.Combine(r2.CarpetaRespaldo, "persist.game.json")));
        Assert.Equal(2, Directory.GetDirectories(m.Respaldos).Length);
        ExigirIdenticas(origen, destino);
    }

    [Fact]
    public void Si_el_destino_no_se_puede_apartar_no_se_cambia_nada()
    {
        var m = new Montaje();
        var origen = m.Carpeta("origen");
        Sembrar(origen, ("a.json", "nuevo a"), ("b.json", "nuevo b"), ("c.json", "nuevo c"));
        var blob = m.Empaquetador.Empaquetar(origen).Blob;
        var destino = m.Carpeta("destino");
        Sembrar(destino, ("a.json", "viejo a"), ("b.json", "viejo b"), ("z.json", "viejo z"));
        var previo = Leer(destino);

        // a) Un fichero del destino esta abierto en exclusiva por otro (el juego): no se puede mover.
        using (new FileStream(Path.Combine(destino, "z.json"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var r = m.Empaquetador.Desempaquetar(blob, destino, m.Respaldos);
            Assert.Equal(CodigoEmpaquetado.ErrorDeDisco, r.Codigo);
            Assert.Contains("deshecho", r.Detalle);
        }

        Assert.Equal(previo.Keys, Leer(destino).Keys);
        Assert.All(previo, f => Assert.Equal(f.Value, Leer(destino)[f.Key]));

        // b) El disco falla A MEDIAS de escribir lo nuevo: lo escrito se aparta y lo viejo vuelve a su sitio.
        var escritos = 0;
        m.Empaquetador.AntesDeEscribirFichero = _ =>
        {
            if (++escritos == 3) throw new IOException("disco lleno de pega");
        };
        var r2 = m.Empaquetador.Desempaquetar(blob, destino, m.Respaldos);
        Assert.Equal(CodigoEmpaquetado.ErrorDeDisco, r2.Codigo);
        Assert.Contains("disco lleno de pega", r2.Detalle);
        Assert.Equal(previo.Keys, Leer(destino).Keys);
        Assert.All(previo, f => Assert.Equal(f.Value, Leer(destino)[f.Key]));
        Assert.Equal(new[] { "_instalacion-fallida/a.json", "_instalacion-fallida/b.json" }, Leer(r2.CarpetaRespaldo).Keys);
        Assert.True(m.Registro.Hay("PERFIL_NO_DESEMPAQUETADO"));

        // c) Y cuando el disco vuelve, la misma instalacion sale bien.
        m.Empaquetador.AntesDeEscribirFichero = null;
        Assert.True(m.Empaquetador.Desempaquetar(blob, destino, m.Respaldos).Ok);
        ExigirIdenticas(origen, destino);
    }

    [Fact]
    public void Las_carpetas_prohibidas_no_se_leen_ni_se_escriben()
    {
        var m = new Montaje();
        var origen = m.Carpeta("origen");
        Sembrar(origen, ("persist.game.json", "x"));
        var blob = m.Empaquetador.Empaquetar(origen).Blob;

        string[] prohibidas =
        [
            Path.Combine(m.Raiz, "partida-real-de-pega"),
            Path.Combine(m.Raiz, "partida-real-de-pega", "profile_0"),
            Path.Combine(m.Raiz, "Steam", "userdata", "123456789", "262060", "remote", "profile_0"),
            Path.Combine(m.Raiz, "SteamLibrary", "steamapps", "common", "DarkestDungeon", "mods", "x"),
        ];
        foreach (var prohibida in prohibidas)
        {
            Sembrar(prohibida, ("persist.game.json", "de la partida real"));
            Assert.Equal(CodigoEmpaquetado.PerfilNoPermitido, m.Empaquetador.Empaquetar(prohibida).Codigo);
            Assert.Equal(CodigoEmpaquetado.PerfilNoPermitido, m.Empaquetador.Desempaquetar(blob, prohibida, m.Respaldos).Codigo);
            Assert.Equal(CodigoEmpaquetado.PerfilNoPermitido, m.Empaquetador.Desempaquetar(blob, m.Carpeta("destino"), prohibida).Codigo);
            Assert.Equal("de la partida real", File.ReadAllText(Path.Combine(prohibida, "persist.game.json")));
        }

        Assert.False(Directory.Exists(m.Carpeta("destino")));
        Assert.False(Directory.Exists(m.Respaldos));

        // Un enlace (junction) hacia una carpeta prohibida tampoco cuela: se mira adonde apunta de verdad.
        var enlace = m.Carpeta("parece-inocente");
        CrearEnlace(enlace, prohibidas[0]);
        try
        {
            Assert.Equal(CodigoEmpaquetado.PerfilNoPermitido, m.Empaquetador.Empaquetar(enlace).Codigo);
            Assert.Equal(CodigoEmpaquetado.PerfilNoPermitido, m.Empaquetador.Desempaquetar(blob, Path.Combine(enlace, "profile_1"), m.Respaldos).Codigo);
        }
        finally
        {
            Directory.Delete(enlace); // quita el enlace de la prueba, no su destino
        }

        // Las de verdad de esta maquina (solo se PREGUNTA por ellas: ni se crean ni se leen).
        var documentos = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        Assert.True(CarpetasProhibidas.EstaProhibida(Path.Combine(documentos, "Darkest", "profile_0"), out var motivo));
        Assert.Contains("partidas reales", motivo);
        Assert.True(CarpetasProhibidas.EstaProhibida(@"C:\Program Files (x86)\Steam\userdata\123456789\262060\remote\profile_0", out _));
        Assert.True(CarpetasProhibidas.EstaProhibida(@"D:\SteamLibrary\steamapps\common\DarkestDungeon\dlc", out _));
        Assert.False(CarpetasProhibidas.EstaProhibida(
            @"C:\Users\ejemplo\Juegos\Darkest Laboratorio\usuarios\P\Documents\Darkest\profile_0", out _));
        Assert.False(CarpetasProhibidas.EstaProhibida(
            @"C:\Users\ejemplo\Juegos\Darkest Laboratorio\instantaneas\ruinas-entrada\profile_0", out _));

        // Y la carpeta de respaldos no puede estar dentro del destino.
        Assert.Equal(CodigoEmpaquetado.PerfilNoPermitido,
            m.Empaquetador.Desempaquetar(blob, m.Carpeta("destino"), Path.Combine(m.Carpeta("destino"), "respaldos")).Codigo);
    }

    [Fact]
    public void Una_carpeta_que_no_es_una_partida_quieta_no_se_empaqueta()
    {
        var m = new Montaje();
        Assert.Equal(CodigoEmpaquetado.FaltaFichero, m.Empaquetador.Empaquetar(m.Carpeta("no-existe")).Codigo);
        Directory.CreateDirectory(m.Carpeta("vacia\\sub"));
        Assert.Equal(CodigoEmpaquetado.FaltaFichero, m.Empaquetador.Empaquetar(m.Carpeta("vacia")).Codigo);

        // El juego guarda mientras se lee: no se publica una mezcla de dos momentos.
        var viva = m.Carpeta("viva");
        Sembrar(viva, ("persist.game.json", "antes"), ("persist.raid.json", "antes"), ("persist.town.json", "antes"));
        m.Empaquetador.TrasLeerFichero = ruta =>
        {
            if (ruta.EndsWith("persist.raid.json", StringComparison.Ordinal))
                File.WriteAllText(Path.Combine(viva, "persist.game.json"), "DESPUES, y mas largo");
        };
        var r = m.Empaquetador.Empaquetar(viva);
        Assert.Equal(CodigoEmpaquetado.PerfilCambiando, r.Codigo);
        Assert.Empty(r.Blob);
        Assert.Contains("persist.game.json", r.Detalle);
        m.Empaquetador.TrasLeerFichero = null;
        Assert.True(m.Empaquetador.Empaquetar(viva).Ok); // con el disco quieto, si

        // Un enlace DENTRO de la carpeta no se sigue: se rechaza la carpeta entera.
        var conEnlace = m.Carpeta("con-enlace");
        Sembrar(conEnlace, ("persist.game.json", "x"));
        CrearEnlace(Path.Combine(conEnlace, "atajo"), viva);
        try
        {
            Assert.Equal(CodigoEmpaquetado.PerfilNoPermitido, m.Empaquetador.Empaquetar(conEnlace).Codigo);
        }
        finally
        {
            Directory.Delete(Path.Combine(conEnlace, "atajo"));
        }
    }

    // --- blobs hostiles ---------------------------------------------------------------------------------------

    /// <summary>Fabrica un blob con el formato v1 pero con las entradas que la prueba quiera (validas o no).</summary>
    private static byte[] BlobAMano(byte version, params (string Ruta, byte[] Bytes, bool SinHuella)[] entradas)
    {
        var limites = new LimitesProtocolo { MaxLongitudTrama = int.MaxValue, MaxBytesCadena = ushort.MaxValue, MaxBytesBloque = int.MaxValue - 64 };
        var e = new EscritorBinario(limites);
        foreach (var b in "DDPF"u8) e.U8(b);
        e.U8(version);
        e.U32((uint)entradas.Length);
        foreach (var (ruta, bytes, sinHuella) in entradas)
        {
            e.Cadena(ruta);
            e.U64((ulong)bytes.Length);
            e.Huella(sinHuella ? Huella256.Vacia : Huella256.Calcular(bytes));
        }

        foreach (var (_, bytes, _) in entradas) e.Bloque(bytes);
        return e.ABytes();
    }

    private static (string, byte[], bool) F(string ruta, string texto = "x") => (ruta, Encoding.UTF8.GetBytes(texto), false);

    public static IEnumerable<object[]> RutasHostiles() =>
        new[]
        {
            "../fuera.json", "a/../../fuera.json", "/absoluta.json", "C:/Windows/x.json", "a\\b.json", "a//b.json", "a/",
            "./a.json", "CON", "nul.json", "a/COM1.txt", "a/b.", "a /b", "con\tcontrol", "que?.json", "a:flujo", "",
        }.Select(r => new object[] { r });

    [Theory]
    [MemberData(nameof(RutasHostiles))]
    public void Un_blob_con_una_ruta_peligrosa_se_rechaza_entero_y_no_escribe_nada(string ruta)
    {
        var m = new Montaje();
        var blob = BlobAMano(1, F("a-buena.json"), F(ruta), F("z-buena.json"));
        // (Las rutas van en orden o no segun el caso: da igual, tiene que rechazarse igual.)
        Assert.Equal(CodigoEmpaquetado.BlobCorrupto, m.Empaquetador.LeerIndice(blob).Codigo);
        Assert.Equal(CodigoEmpaquetado.BlobCorrupto, m.Empaquetador.Desempaquetar(blob, m.Carpeta("destino"), m.Respaldos).Codigo);
        Assert.Equal(new[] { m.Raiz }, Directory.GetDirectories(Path.GetDirectoryName(m.Raiz)!, Path.GetFileName(m.Raiz)));
        Assert.Empty(Directory.GetFileSystemEntries(m.Raiz)); // ni destino, ni respaldos, ni nada fuera
    }

    [Fact]
    public void Un_blob_mal_formado_se_rechaza_con_su_motivo()
    {
        var m = new Montaje();
        var bueno = BlobAMano(1, F("a.json", "contenido a"), F("b/c.json", "contenido c"));
        Assert.True(m.Empaquetador.LeerIndice(bueno).Ok);

        void Exigir(CodigoEmpaquetado codigo, byte[] blob, string contiene)
        {
            var r = m.Empaquetador.LeerIndice(blob);
            Assert.Equal(codigo, r.Codigo);
            Assert.Contains(contiene, r.Detalle);
            Assert.Empty(r.Ficheros);
            Assert.Equal(codigo, m.Empaquetador.Desempaquetar(blob, m.Carpeta("destino"), m.Respaldos).Codigo);
        }

        Exigir(CodigoEmpaquetado.BlobCorrupto, [], "bytes");
        Exigir(CodigoEmpaquetado.BlobCorrupto, "esto no es un blob"u8.ToArray(), "DDPF");
        Exigir(CodigoEmpaquetado.VersionNoSoportada, BlobAMano(2, F("a.json")), "version 2");
        Exigir(CodigoEmpaquetado.BlobCorrupto, BlobAMano(1), "imposible");
        Exigir(CodigoEmpaquetado.BlobCorrupto, bueno.AsSpan(0, bueno.Length - 1).ToArray(), "contenido");
        Exigir(CodigoEmpaquetado.BlobCorrupto, [.. bueno, 0], "contenido");
        Exigir(CodigoEmpaquetado.BlobCorrupto, BlobAMano(1, F("b.json"), F("a.json")), "orden");
        Exigir(CodigoEmpaquetado.BlobCorrupto, BlobAMano(1, F("a.json"), F("a.json")), "orden");
        Exigir(CodigoEmpaquetado.BlobCorrupto, BlobAMano(1, F("A.json"), F("a.json")), "repetida");
        Exigir(CodigoEmpaquetado.BlobCorrupto, BlobAMano(1, F("a"), F("a/b.json")), "fichero y carpeta");
        Exigir(CodigoEmpaquetado.BlobCorrupto, BlobAMano(1, ("a.json", "x"u8.ToArray(), true)), "SHA-256");

        // Un byte del CONTENIDO cambiado: el fichero ya no casa con su huella.
        var tocado = (byte[])bueno.Clone();
        tocado[^3] ^= 0x10;
        Exigir(CodigoEmpaquetado.BlobCorrupto, tocado, "SHA-256");

        // Un numero de ficheros disparatado no reserva memoria: se rechaza antes.
        var disparate = (byte[])bueno.Clone();
        disparate[5] = disparate[6] = disparate[7] = disparate[8] = 0xFF;
        Exigir(CodigoEmpaquetado.BlobCorrupto, disparate, "imposible");
        Assert.False(Directory.Exists(m.Carpeta("destino")));
    }

    [Fact]
    public void RutaInsegura_deja_pasar_los_nombres_normales_de_una_partida()
    {
        foreach (var buena in new[] { "persist.game.json", "novelty_tracker.json", "Sub Carpeta/烈阳 ñ.dat", "a/b/c/d.e.f", "console.log", "com10.txt", "._oculto" })
            Assert.Null(EmpaquetadorDePerfil.RutaInsegura(buena));
        Assert.NotNull(EmpaquetadorDePerfil.RutaInsegura(new string('a', 256)));
        Assert.NotNull(EmpaquetadorDePerfil.RutaInsegura(string.Join('/', Enumerable.Repeat("carpeta-larga", 40))));
    }
}
