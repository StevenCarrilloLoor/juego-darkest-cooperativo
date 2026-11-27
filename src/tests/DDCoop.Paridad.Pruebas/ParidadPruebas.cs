using System.Text;
using DDCoop.Paridad;
using DDModManager.Core.LoadOrder;

namespace DDCoop.Paridad.Pruebas;

/// <summary>
/// El veredicto de paridad (<see cref="ComparadorDeManifiestos"/>, puro) con manifiestos hechos a mano: que
/// bloquea, que solo avisa y como se cuenta. Las frases son para una persona: se comprueban.
/// </summary>
public class ComparadorPruebas
{
    private static readonly Huella256 Exe = Huella256.Calcular("ejecutable 25463639"u8);
    private static Huella256 H(string texto) => Huella256.Calcular(Encoding.UTF8.GetBytes(texto));

    private static ModDeclarado Mod(string nombre, int orden = -1, int ordenActivo = -1, string? contenido = null, string origen = "mod_local_source") =>
        new(nombre, origen, orden, ordenActivo >= 0, ordenActivo, contenido == "" ? Huella256.Vacia : H(contenido ?? "contenido de " + nombre), 12, 3456, nombre);

    /// <summary>Una maquina CON partida: sus mods activos, en ese orden (y en el mismo orden en la lista persistente).</summary>
    private static MsjManifiestoParidad ConPartida(params string[] activos) =>
        Manifiesto(activos.Select((n, i) => Mod(n, i, i)).ToArray(), conPartida: true);

    private static MsjManifiestoParidad Manifiesto(ModDeclarado[] mods, bool conPartida, Huella256? overlay = null)
    {
        var activos = mods.Where(m => m.Activo).OrderBy(m => m.OrdenActivo).ToArray();
        var conocidos = mods.Where(m => m.Orden >= 0).OrderBy(m => m.Orden).ToArray();
        return HuellasDeParidad.ConTotal(new MsjManifiestoParidad(Exe, "25463639", "_windowsnosteam",
            conPartida ? ["crimson_court", "shieldbreaker"] : [], ["580100_crimson_court", "702540_shieldbreaker"], [],
            mods, HuellasDeParidad.DeLista(activos.Select(m => (m.Origen, m.NombreEnPartida))),
            HuellasDeParidad.DeLista(conocidos.Select(m => (m.Origen, m.NombreEnPartida))),
            overlay ?? H("resuelto:" + string.Join("|", activos.Select(m => m.NombreEnPartida + m.HuellaContenido))),
            conPartida ? [new VersionPersist("estate", 34), new VersionPersist("raid", 40993)] : [], [], Huella256.Vacia));
    }

    private static MsjVeredictoParidad Comparar(MsjManifiestoParidad esperado, MsjManifiestoParidad obtenido, PoliticaParidad? politica = null)
    {
        var v = ComparadorDeManifiestos.Comparar(esperado, obtenido, politica);
        Assert.Equal(HuellasDeParidad.Total(esperado), v.HuellaEsperada);
        Assert.Equal(HuellasDeParidad.Total(obtenido), v.HuellaObtenida);
        Assert.Equal(v.Ok, v.Diferencias.All(x => x.Gravedad != GravedadDiferencia.Bloquea));
        Assert.Equal(v.Diferencias.OrderByDescending(x => x.Gravedad), v.Diferencias); // lo que bloquea, primero
        foreach (var x in v.Diferencias)
        {
            // Frase completa, para una persona: empieza en mayuscula, acaba en punto y no ensena huellas enteras.
            Assert.True(x.TextoHumano.Length > 20 && char.IsUpper(x.TextoHumano[0]) && x.TextoHumano.TrimEnd(')').EndsWith('.'), x.TextoHumano);
            Assert.DoesNotMatch("[0-9a-f]{20}", x.TextoHumano);
        }

        // Y cabe en una trama, que es como viaja.
        Assert.True(RegistroDeMensajes.Predeterminado.CodificarTrama(v, 1).Length < LimitesProtocolo.PorDefecto.MaxLongitudTrama);
        return v;
    }

    private static DiferenciaParidad Unica(MsjVeredictoParidad v, ClaseDiferencia clase, GravedadDiferencia gravedad)
    {
        var x = Assert.Single(v.Diferencias);
        Assert.Equal((clase, gravedad), (x.Clase, x.Gravedad));
        return x;
    }

    [Fact]
    public void Dos_maquinas_iguales_pasan_sin_una_sola_diferencia_aunque_declaren_mal_su_huella_total()
    {
        var a = ConPartida("mod-a", "mod-b");
        var v = Comparar(a, a with { HuellaTotal = H("mentira"), Mods = a.Mods.Select(m => m with { Titulo = "otro titulo", Bytes = 1 }).ToArray() });
        Assert.True(v.Ok);
        Assert.Empty(v.Diferencias);
        Assert.Equal(v.HuellaEsperada, v.HuellaObtenida); // la total se recalcula y no cuenta lo que es solo para ensenar
    }

    [Fact]
    public void El_ejecutable_la_variante_y_la_compilacion_bloquean_y_se_explican()
    {
        var a = ConPartida();
        var otroExe = Comparar(a, a with { ExeSha256 = H("otro"), BuildId = "25000000" });
        Assert.False(otroExe.Ok);
        Assert.Equal(new[] { ClaseDiferencia.Ejecutable, ClaseDiferencia.Compilacion }, otroExe.Diferencias.Select(x => x.Clase));
        Assert.All(otroExe.Diferencias, x => Assert.Equal((GravedadDiferencia.Bloquea, RemedioParidad.ActualizarJuego), (x.Gravedad, x.Remedio)));
        Assert.Contains("25463639", otroExe.Diferencias[1].TextoHumano);
        Assert.Contains("25000000", otroExe.Diferencias[1].TextoHumano);

        var otraVariante = Comparar(a, a with { ExeSha256 = H("steam"), Variante = "_windows" });
        Assert.Equal(new[] { ClaseDiferencia.Ejecutable, ClaseDiferencia.Variante }, otraVariante.Diferencias.Select(x => x.Clase));
        Assert.Contains("«_windowsnosteam»", otraVariante.Diferencias[1].TextoHumano);

        // Mismo ejecutable y Steam diciendo otra compilacion: raro, pero el ejecutable manda. Aviso.
        Assert.True(Comparar(a, a with { BuildId = "1" }).Ok);
        Unica(Comparar(a, a with { BuildId = "1" }), ClaseDiferencia.Compilacion, GravedadDiferencia.Aviso);

        // Sin ejecutable en el aspirante no se puede comprobar: bloquea. Sin el en el Guardian (demonio sin juego): aviso.
        Unica(Comparar(a, a with { ExeSha256 = Huella256.Vacia }), ClaseDiferencia.Ejecutable, GravedadDiferencia.Bloquea);
        Unica(Comparar(a with { ExeSha256 = Huella256.Vacia }, a), ClaseDiferencia.Ejecutable, GravedadDiferencia.Aviso);

        // Y en pruebas se puede no comparar.
        var sinComparar = Comparar(a, a with { ExeSha256 = H("otro"), Variante = "_windows", BuildId = "9" }, new PoliticaParidad { CompararEjecutable = false });
        Assert.True(sinComparar.Ok);
        Assert.Empty(sinComparar.Diferencias);
        Assert.NotEqual(sinComparar.HuellaEsperada, sinComparar.HuellaObtenida);
    }

    [Fact]
    public void Los_DLC_instalados_tienen_que_ser_los_mismos_en_los_dos_sentidos()
    {
        var a = ConPartida();
        var v = Comparar(a, a with { CarpetasDlc = ["580100_crimson_court", "735730_color_of_madness"] });
        Assert.False(v.Ok);
        Assert.Equal(2, v.Diferencias.Count);
        Assert.All(v.Diferencias, x => Assert.Equal((ClaseDiferencia.DlcCarpeta, RemedioParidad.IgualarDlc), (x.Clase, x.Remedio)));
        Assert.Equal("Te falta el DLC «702540_shieldbreaker», que el Guardian tiene instalado.", v.Diferencias[0].TextoHumano);
        Assert.StartsWith("Tienes instalado el DLC «735730_color_of_madness» y el Guardian no", v.Diferencias[1].TextoHumano);
    }

    [Fact]
    public void Un_aspirante_SIN_partida_entra_si_tiene_instalado_igual_cada_mod_activo_del_Guardian()
    {
        var guardian = ConPartida("mod-a", "mod-b");

        // Lo tiene todo (y ademas uno que la partida no usa): entra, aunque las huellas totales difieran.
        var completo = Manifiesto([Mod("mod-b"), Mod("mod-a"), Mod("uno-que-no-se-usa")], conPartida: false);
        var v = Comparar(guardian, completo);
        Assert.True(v.Ok);
        Assert.Empty(v.Diferencias);
        Assert.NotEqual(v.HuellaEsperada, v.HuellaObtenida);
        Assert.False(ComparadorDeManifiestos.TienePartida(completo));
        Assert.True(ComparadorDeManifiestos.TienePartida(guardian));

        // Le falta uno, y otro lo tiene distinto.
        var cojo = Manifiesto([Mod("mod-b", contenido: "otra version de mod-b")], conPartida: false);
        v = Comparar(guardian, cojo);
        Assert.False(v.Ok);
        Assert.Equal(new[] { ClaseDiferencia.ModFalta, ClaseDiferencia.ModContenido }, v.Diferencias.Select(x => x.Clase));
        Assert.Equal(("mod-a", RemedioParidad.InstalarMod), (v.Diferencias[0].Sujeto, v.Diferencias[0].Remedio));
        Assert.Contains("Te falta el mod «mod-a»", v.Diferencias[0].TextoHumano);
        Assert.Equal(("mod-b", RemedioParidad.IgualarContenidoDeMod), (v.Diferencias[1].Sujeto, v.Diferencias[1].Remedio));
        Assert.Contains("no es igual que la del Guardian", v.Diferencias[1].TextoHumano);

        // Mismo nombre pero de otro origen (Workshop frente a carpeta mods) NO es el mismo mod.
        Unica(Comparar(ConPartida("mod-a"), Manifiesto([Mod("mod-a", origen: "Steam")], conPartida: false)), ClaseDiferencia.ModFalta, GravedadDiferencia.Bloquea);

        // Declarado pero no instalado (huella vacia) es no tenerlo. Y si es el Guardian el que no lo tiene, se le dice a el.
        Unica(Comparar(ConPartida("mod-a"), Manifiesto([Mod("mod-a", contenido: "")], conPartida: false)), ClaseDiferencia.ModFalta, GravedadDiferencia.Bloquea);
        var guardianRoto = Manifiesto([Mod("mod-a", 0, 0, contenido: "")], conPartida: true);
        Assert.Contains("el propio Guardian no lo tiene instalado", Unica(Comparar(guardianRoto, completo), ClaseDiferencia.ModFalta, GravedadDiferencia.Bloquea).TextoHumano);
    }

    [Fact]
    public void Con_partida_en_los_dos_lados_se_comparan_tambien_las_listas_segun_la_politica()
    {
        var guardian = ConPartida("mod-a", "mod-b");
        var estricta = new PoliticaParidad { Listas = ModoDeListas.BloquearSiempre };

        // Otro orden y otro resultado: bloquea, y dice donde.
        var alReves = ConPartida("mod-b", "mod-a");
        var v = Comparar(guardian, alReves);
        Assert.False(v.Ok);
        var orden = v.Diferencias.Single(x => x.Clase == ClaseDiferencia.ModOrden);
        Assert.Equal((GravedadDiferencia.Bloquea, RemedioParidad.CopiarOrdenDelGuardian), (orden.Gravedad, orden.Remedio));
        Assert.Equal("El orden de los mods no coincide: en la posicion 1 el Guardian tiene «mod-a» y tu «mod-b».", orden.TextoHumano);
        Assert.Contains(v.Diferencias, x => x.Clase == ClaseDiferencia.ListaPersistente && x.Gravedad == GravedadDiferencia.Aviso);

        // Otro orden con el MISMO conjunto resuelto (no se pisan): por defecto avisa y deja entrar; estricta, bloquea.
        var mismoResultado = alReves with { HuellaOverlayEfectivo = guardian.HuellaOverlayEfectivo };
        v = Comparar(guardian, mismoResultado);
        Assert.True(v.Ok);
        Assert.Contains("El resultado es el mismo", v.Diferencias.Single(x => x.Clase == ClaseDiferencia.ModOrden).TextoHumano);
        Assert.False(Comparar(guardian, mismoResultado, estricta).Ok);

        // Un mod activo de mas en la partida del aspirante.
        v = Comparar(guardian, ConPartida("mod-a", "mod-b", "mod-c"));
        Assert.False(v.Ok);
        var sobra = v.Diferencias.Single(x => x.Clase == ClaseDiferencia.ModSobra);
        Assert.Equal(("mod-c", RemedioParidad.DesactivarSobrante), (sobra.Sujeto, sobra.Remedio));
        Assert.DoesNotContain(v.Diferencias, x => x.Clase is ClaseDiferencia.ListaAplicada or ClaseDiferencia.OverlayEfectivo); // ya esta dicho con nombre

        // DLC activos distintos en las partidas, y versiones de fichero distintas.
        v = Comparar(guardian, guardian with { DlcEnPartida = ["crimson_court", "musketeer"], VersionesPersist = [new VersionPersist("estate", 34), new VersionPersist("raid", 40990)] });
        Assert.False(v.Ok);
        Assert.Equal(new[] { "shieldbreaker", "musketeer" }, v.Diferencias.Where(x => x.Clase == ClaseDiferencia.DlcEnPartida).Select(x => x.Sujeto));
        var version = v.Diferencias.Single(x => x.Clase == ClaseDiferencia.VersionPersist);
        Assert.Equal((GravedadDiferencia.Aviso, "raid", "40993", "40990"), (version.Gravedad, version.Sujeto, version.Esperado, version.Obtenido));

        // Listas iguales pero el conjunto resuelto no: algo cambia por debajo. Bloquea aunque no se sepa el que.
        Unica(Comparar(guardian, guardian with { HuellaOverlayEfectivo = H("otro") }), ClaseDiferencia.OverlayEfectivo, GravedadDiferencia.Bloquea);

        // Un manifiesto incoherente (huella de lista que no corresponde a sus mods) no hace lanzar al comparador.
        Unica(Comparar(guardian, guardian with { HuellaListaAplicada = H("rara"), HuellaOverlayEfectivo = guardian.HuellaOverlayEfectivo }),
            ClaseDiferencia.ListaAplicada, GravedadDiferencia.Aviso);
    }

    [Fact]
    public void Las_diferencias_se_recortan_al_tope_contando_las_que_no_caben_y_los_avisos_van_al_final()
    {
        var guardian = ConPartida(Enumerable.Range(0, 300).Select(i => $"mod-{i:000}").ToArray());
        var aspirante = Manifiesto([], conPartida: false) with { InformeNoAscii = ["mod_local_source|烈阳之眸"] };
        var v = Comparar(guardian, aspirante);
        Assert.False(v.Ok);
        Assert.Equal((200, 101u), (v.Diferencias.Count, v.DiferenciasOmitidas)); // 300 faltan + 1 aviso; caben 200
        Assert.All(v.Diferencias, x => Assert.Equal(GravedadDiferencia.Bloquea, x.Gravedad));
        Assert.Equal("mod-000", v.Diferencias[0].Sujeto); // en el orden de la lista del Guardian

        v = Comparar(guardian, aspirante, new PoliticaParidad { MaxDiferencias = 1000 });
        Assert.Equal((301, 0u), (v.Diferencias.Count, v.DiferenciasOmitidas));
        var aviso = v.Diferencias[^1];
        Assert.Equal((ClaseDiferencia.NombreNoAscii, GravedadDiferencia.Aviso, RemedioParidad.RenombrarCarpeta), (aviso.Clase, aviso.Gravedad, aviso.Remedio));
        Assert.Contains("«烈阳之眸»", aviso.TextoHumano);
    }

    [Fact]
    public void El_conjunto_resuelto_se_queda_con_el_fichero_del_mod_que_va_antes()
    {
        var arriba = new Dictionary<string, Huella256> { ["heroes/a.txt"] = H("arriba-a"), ["comun.txt"] = H("arriba") };
        var abajo = new Dictionary<string, Huella256> { ["comun.txt"] = H("abajo"), ["heroes/b.txt"] = H("abajo-b") };
        var r = ConjuntoResuelto.Resolver([arriba, abajo]);
        Assert.Equal(3, r.Count);
        Assert.Equal(H("arriba"), r["comun.txt"]);
        Assert.Equal(H("abajo"), ConjuntoResuelto.Resolver([abajo, arriba])["comun.txt"]);
        Assert.NotEqual(HuellasDeParidad.DeFicheros(r), HuellasDeParidad.DeFicheros(ConjuntoResuelto.Resolver([abajo, arriba])));
        Assert.Empty(ConjuntoResuelto.Resolver([]));
    }
}

/// <summary>
/// El manifiesto de una maquina (<see cref="CalculadorDeParidad.CalcularManifiesto"/>) contra una «instalacion»
/// de pega en una carpeta temporal (ejecutable, <c>dlc\</c>, <c>mods\</c>, <c>appmanifest</c>) y las partidas de
/// laboratorio de tests\datos. Nunca se lee el juego real.
/// </summary>
public class ManifiestoPruebas
{
    private sealed class Maquina
    {
        public string Raiz { get; } = DatosDePruebas.CarpetaTemporal("paridad");
        public string Juego => Path.Combine(Raiz, "juego");
        public RegistroEnMemoria Registro { get; } = new();
        public CalculadorDeParidad Paridad { get; }
        public string Perfil { get; set; } = "";

        public Maquina(string exe = "bytes del ejecutable", params string[] dlc)
        {
            Paridad = new CalculadorDeParidad(Registro);
            Directory.CreateDirectory(Path.Combine(Juego, "_windowsnosteam", "win64"));
            File.WriteAllText(Path.Combine(Juego, "_windowsnosteam", "win64", "Darkest.exe"), exe);
            File.WriteAllText(Path.Combine(Raiz, "appmanifest_262060.acf"), "\"AppState\"\n{\n\t\"appid\"\t\t\"262060\"\n\t\"buildid\"\t\t\"25463639\"\n}\n");
            foreach (var d in dlc.Length > 0 ? dlc : ["580100_crimson_court", "702540_shieldbreaker"]) Directory.CreateDirectory(Path.Combine(Juego, "dlc", d));
            Directory.CreateDirectory(Path.Combine(Juego, "mods"));
        }

        public OrigenContenido Origen => new()
        {
            RutaEjecutable = Path.Combine(Juego, "_windowsnosteam", "win64", "Darkest.exe"),
            Variante = "_windowsnosteam",
            CarpetaJuego = Juego,
            RutaManifiestoSteam = Path.Combine(Raiz, "appmanifest_262060.acf"),
            CarpetaPerfil = Perfil,
        };

        /// <summary>Un mod local de pega: <c>project.xml</c> con su titulo y los ficheros que se digan.</summary>
        public void Mod(string carpeta, string titulo, params (string Ruta, string Texto)[] ficheros)
        {
            var raiz = Path.Combine(Juego, "mods", carpeta);
            Directory.CreateDirectory(raiz);
            File.WriteAllText(Path.Combine(raiz, "project.xml"),
                $"<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<project>\n  <Title>{titulo}</Title>\n  <PublishedFileId>0</PublishedFileId>\n</project>\n");
            foreach (var (ruta, texto) in ficheros)
            {
                var completa = Path.Combine(raiz, ruta.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(completa)!);
                File.WriteAllText(completa, texto);
            }
        }

        /// <summary>Copia una partida de laboratorio y le escribe las listas de mods con el codigo del Gestor.</summary>
        public void PartidaCon(string[] conocidos, string[] activos)
        {
            Perfil = DatosDePruebas.CopiaTemporalDePerfil(typeof(ManifiestoPruebas).Assembly, "pueblo-semana1");
            if (conocidos.Length == 0) return;
            var entradas = conocidos.Select((n, i) => new LoadOrderEntry { Index = i, Name = n, Source = LoadOrderService.LocalSource }).ToArray();
            // El Gestor escribe los activos en el orden de la lista completa: aqui `activos` solo dice cuales.
            LoadOrderService.Write(Perfil, entradas, activos.Select(n => LoadOrderService.LocalSource + "|" + n).ToHashSet(StringComparer.Ordinal));
        }

        public MsjManifiestoParidad Manifiesto() => Paridad.CalcularManifiesto(Origen);
    }

    private static Maquina ConDosMods(string contenidoComun = "version del mod uno")
    {
        var m = new Maquina();
        m.Mod("mod_uno", "Mod Uno", ("heroes/crusader/crusader.info.darkest", "info del cruzado"), ("comun/efectos.darkest", contenidoComun));
        m.Mod("mod_dos", "Mod Dos ", ("comun/efectos.darkest", "version del mod dos"), ("trinkets/nuevo.json", "{}"));
        return m;
    }

    [Fact]
    public void El_manifiesto_dice_lo_instalado_y_lo_que_declara_la_partida()
    {
        var m = ConDosMods();
        m.PartidaCon([], []);
        var x = m.Manifiesto();

        Assert.Equal(Huella256.Calcular("bytes del ejecutable"u8), x.ExeSha256);
        Assert.Equal(("25463639", "_windowsnosteam"), (x.BuildId, x.Variante));
        Assert.Equal(new[] { "580100_crimson_court", "702540_shieldbreaker" }, x.CarpetasDlc);

        // [FICHERO] Lo que declara la partida de laboratorio «pueblo-semana1» (los diez contenidos, sin mods).
        Assert.Equal(new[] { "arena_mp", "color_of_madness", "crimson_court", "districts", "duelist", "fires_edge", "flagellant", "musketeer", "runaway", "shieldbreaker" },
            x.DlcEnPartida);
        Assert.Empty(x.DlcPresentados);
        Assert.Equal(13, x.VersionesPersist.Count);
        Assert.Contains(new VersionPersist("estate", 34), x.VersionesPersist);
        Assert.Contains(new VersionPersist("game", 2), x.VersionesPersist);
        Assert.Contains(new VersionPersist("roster", 513), x.VersionesPersist);

        // Los mods instalados que no estan en ninguna lista se declaran igual (sin orden, inactivos), con su huella.
        Assert.Equal(new[] { ("Mod Dos ", -1, false, -1, 2u), ("Mod Uno", -1, false, -1, 2u) },
            x.Mods.Select(mod => (mod.NombreEnPartida, mod.Orden, mod.Activo, mod.OrdenActivo, mod.NumFicheros)));
        Assert.All(x.Mods, mod => Assert.Equal(("mod_local_source", false), (mod.Origen, mod.HuellaContenido.EsVacia)));
        Assert.Equal(HuellasDeParidad.DeLista([]), x.HuellaListaAplicada);
        Assert.Equal(HuellasDeParidad.DeFicheros([]), x.HuellaOverlayEfectivo);
        Assert.Equal(HuellasDeParidad.Total(x), x.HuellaTotal);
        Assert.True(ComparadorDeManifiestos.TienePartida(x));
        Assert.True(m.Registro.Hay("MANIFIESTO"));

        // Determinista, y cabe en una trama.
        Assert.Equal(x.HuellaTotal, m.Manifiesto().HuellaTotal);
        Assert.Equal(x.HuellaTotal, new CalculadorDeParidad(m.Registro).CalcularManifiesto(m.Origen).HuellaTotal);
        Assert.True(RegistroDeMensajes.Predeterminado.CodificarTrama(x, 1).Length < 4096);
    }

    [Fact]
    public void Las_listas_de_la_partida_fijan_el_orden_y_el_conjunto_resuelto()
    {
        var m = ConDosMods();
        m.PartidaCon(["Mod Dos ", "Mod Fantasma", "Mod Uno"], ["Mod Dos ", "Mod Uno", "Mod Fantasma"]);
        var x = m.Manifiesto();

        // Nombre CRUDO (con su espacio final), posicion en la lista completa y posicion entre los activos.
        Assert.Equal(new[] { ("Mod Dos ", 0, true, 0), ("Mod Fantasma", 1, true, 1), ("Mod Uno", 2, true, 2) },
            x.Mods.Select(mod => (mod.NombreEnPartida, mod.Orden, mod.Activo, mod.OrdenActivo)));
        Assert.True(x.Mods[1].HuellaContenido.EsVacia); // esta en la lista pero no instalado
        Assert.Equal(0u, x.Mods[1].NumFicheros);
        Assert.Equal("Mod Dos", x.Mods[0].Titulo);

        // El conjunto resuelto: «comun/efectos.darkest» lo gana el que va antes (Mod Dos).
        var deDos = Huella256.Calcular("version del mod dos"u8);
        var esperado = HuellasDeParidad.DeFicheros(new Dictionary<string, Huella256>
        {
            ["comun/efectos.darkest"] = deDos,
            ["trinkets/nuevo.json"] = Huella256.Calcular("{}"u8),
            ["heroes/crusader/crusader.info.darkest"] = Huella256.Calcular("info del cruzado"u8),
        });
        Assert.Equal(esperado, x.HuellaOverlayEfectivo);
        Assert.NotEqual(x.HuellaListaAplicada, HuellasDeParidad.DeLista([]));
    }

    [Fact]
    public void Dos_maquinas_con_lo_mismo_coinciden_y_un_fichero_cambiado_se_nota_y_se_explica()
    {
        var guardian = ConDosMods();
        guardian.PartidaCon(["Mod Uno", "Mod Dos "], ["Mod Uno", "Mod Dos "]);
        var suyo = guardian.Manifiesto();

        // El aspirante no tiene partida todavia (la recibira): lo que cuenta es lo que tiene instalado.
        var aspirante = ConDosMods();
        var mio = aspirante.Manifiesto();
        Assert.False(ComparadorDeManifiestos.TienePartida(mio));
        Assert.Empty(mio.VersionesPersist);
        var v = guardian.Paridad.Comparar(suyo, mio);
        Assert.True(v.Ok, string.Join(" | ", v.Diferencias.Select(d => d.TextoHumano)));
        Assert.Empty(v.Diferencias);

        // Otra version de un mod: un solo byte de un solo fichero.
        var conOtraVersion = ConDosMods("version del mod unO");
        v = guardian.Paridad.Comparar(suyo, conOtraVersion.Manifiesto());
        Assert.False(v.Ok);
        var d = Assert.Single(v.Diferencias);
        Assert.Equal((ClaseDiferencia.ModContenido, "Mod Uno"), (d.Clase, d.Sujeto));

        // Le falta un mod, le falta un DLC, y su ejecutable es otro.
        var pelada = new Maquina("otro ejecutable", "580100_crimson_court");
        pelada.Mod("mod_uno", "Mod Uno", ("heroes/crusader/crusader.info.darkest", "info del cruzado"), ("comun/efectos.darkest", "version del mod uno"));
        v = guardian.Paridad.Comparar(suyo, pelada.Manifiesto());
        Assert.Equal(new[] { ClaseDiferencia.Ejecutable, ClaseDiferencia.DlcCarpeta, ClaseDiferencia.ModFalta }, v.Diferencias.Select(x => x.Clase));
        Assert.Equal("Te falta el mod «Mod Dos», que la partida tiene activo (de la carpeta mods).", v.Diferencias[2].TextoHumano);

        // Tras el trasplante el aspirante tiene la MISMA partida: la revalidacion sale limpia y con la misma huella total.
        aspirante.Perfil = guardian.Perfil;
        var despues = aspirante.Manifiesto();
        Assert.Equal(suyo.HuellaTotal, despues.HuellaTotal);
        Assert.True(guardian.Paridad.Comparar(suyo, despues).Ok);
    }

    [Fact]
    public void Sin_juego_sin_partida_o_con_rutas_que_no_existen_el_manifiesto_sale_vacio_y_no_lanza()
    {
        var registro = new RegistroEnMemoria();
        var paridad = new CalculadorDeParidad(registro);
        var vacio = paridad.CalcularManifiesto(new OrigenContenido());
        Assert.True(vacio.ExeSha256.EsVacia);
        Assert.Equal(("", ""), (vacio.BuildId, vacio.Variante));
        Assert.Empty(vacio.Mods);
        Assert.Empty(vacio.CarpetasDlc);
        Assert.Equal(HuellasDeParidad.Total(vacio), vacio.HuellaTotal);

        var raiz = DatosDePruebas.CarpetaTemporal("paridad-rara");
        var raro = paridad.CalcularManifiesto(new OrigenContenido
        {
            RutaEjecutable = Path.Combine(raiz, "no-existe.exe"),
            CarpetaJuego = Path.Combine(raiz, "no-existe"),
            RutaManifiestoSteam = Path.Combine(raiz, "no-existe.acf"),
            CarpetaPerfil = Path.Combine(raiz, "no-existe-tampoco"),
            CarpetaWorkshop = Path.Combine(raiz, "ni-esta"),
        });
        Assert.Equal(vacio.HuellaTotal, raro.HuellaTotal);
        Assert.True(registro.Hay("EJECUTABLE_ILEGIBLE"));
        Assert.True(registro.Hay("COMPILACION_DESCONOCIDA"));

        // Una partida recien sembrada (texto plano): se salta sin romper.
        var sembrada = Path.Combine(raiz, "profile_1");
        Directory.CreateDirectory(sembrada);
        File.WriteAllText(Path.Combine(sembrada, "persist.game.json"), "{\"version\": 1, \"data\": {\"totalelapsed\": 0}}");
        var conSemilla = paridad.CalcularManifiesto(new OrigenContenido { CarpetaPerfil = sembrada });
        Assert.Empty(conSemilla.VersionesPersist);
        Assert.Empty(conSemilla.DlcEnPartida);

        // Y admite cancelacion.
        using var cancelada = new CancellationTokenSource();
        cancelada.Cancel();
        Assert.Throws<OperationCanceledException>(() => paridad.CalcularManifiesto(new OrigenContenido(), cancelada.Token));
    }
}
