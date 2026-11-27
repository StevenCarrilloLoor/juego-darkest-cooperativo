using DDCoop.Demonio;

namespace DDCoop.Demonio.Pruebas;

/// <summary>El ejecutable por fuera: sus ordenes, su linea de ordenes y la consola de un demonio en marcha.</summary>
public class ProgramaPruebas
{
    private static (int Codigo, string Salida, string Errores) Correr(params string[] args) => CorrerCon(null, args);

    private static (int Codigo, string Salida, string Errores) CorrerCon(TextReader? entrada, params string[] args)
    {
        var salida = new StringWriter();
        var errores = new StringWriter();
        var codigo = Programa.Ejecutar(args, salida, errores, entrada);
        return (codigo, salida.ToString(), errores.ToString());
    }

    [Fact]
    public void Version_dice_el_protocolo()
    {
        var (codigo, salida, _) = Correr("--version");
        Assert.Equal(0, codigo);
        Assert.Contains($"proto {ConstantesProtocolo.Proto}", salida);
    }

    [Fact]
    public void Catalogo_lista_todos_los_mensajes_una_vez()
    {
        var (codigo, salida, _) = Correr("catalogo");
        Assert.Equal(0, codigo);
        var lineas = salida.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(RegistroDeMensajes.Predeterminado.Descriptores.Count, lineas.Length);
        Assert.StartsWith("0x0001  canal 0  v1  HELLO", lineas[0]);
        Assert.Contains(lineas, l => l.Contains("BLOB_CHUNK") && l.Contains("canal 1"));
    }

    [Fact]
    public void Sin_argumentos_ensena_la_ayuda_y_una_orden_rara_es_un_error_de_uso()
    {
        var (codigoAyuda, ayuda, _) = Correr();
        Assert.Equal(0, codigoAyuda);
        Assert.Contains("anfitrion", ayuda);
        Assert.Contains("--semilla", ayuda);
        var (codigo, _, errores) = Correr("bailar");
        Assert.Equal(1, codigo);
        Assert.Contains("bailar", errores);
    }

    [Fact]
    public void La_composicion_se_construye_y_se_suelta_sin_arrancar_nada()
    {
        using var demonio = new ComposicionDelDemonio(new ConfiguracionDemonio(), new BucleManual());
        Assert.NotNull(demonio.Configuracion);
        Assert.Null(demonio.Manifiesto);
        Assert.Null(demonio.EscuchandoEn);
    }

    public static IEnumerable<object[]> LineasDeOrdenesMalas()
    {
        var datos = Path.Combine(Path.GetTempPath(), "ddcoop-pruebas", "no-se-crea-" + Guid.NewGuid().ToString("N")[..8]);
        var real = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Darkest");
        yield return ["anfitrion", new[] { "--datos", datos }, "--nombre"];
        yield return ["anfitrion", new[] { "--nombre", "Ana" }, "--datos"];
        yield return ["anfitrion", new[] { "--nombre", "Ana", "--datos", datos, "--escucha", "0.0.0.0:34333" }, "todas las interfaces"];
        yield return ["anfitrion", new[] { "--nombre", "Ana", "--datos", datos, "--escucha", "127.0.0.1:99999" }, "--escucha"];
        yield return ["anfitrion", new[] { "--nombre", "Ana", "--datos", datos, "--publicar" }, "--perfil"];
        yield return ["anfitrion", new[] { "--nombre", "Ana", "--datos", datos, "--bailar", "si" }, "--bailar"];
        yield return ["anfitrion", new[] { "--nombre", "Ana", "--datos", datos, "--nombre", "Otra" }, "2 veces"];
        yield return ["anfitrion", new[] { "--nombre", "Ana", "--datos" }, "falta su valor"];
        yield return ["anfitrion", new[] { "--nombre", "Ana", "--datos", datos, "--max-jugadores", "9" }, "--max-jugadores"];
        yield return ["anfitrion", new[] { "--nombre", "Ana", "--datos", Path.Combine(real, "ddcoop") }, "partidas reales"];
        yield return ["anfitrion", new[] { "--nombre", "Ana", "--datos", datos, "--perfil", Path.Combine(real, "profile_0") }, "partidas reales"];
        yield return ["anfitrion", new[] { "--nombre", "Ana", "--datos", datos, "--perfil", @"C:\Program Files (x86)\Steam\userdata\123456789\262060\remote\profile_0" }, "partidas de Steam"];
        yield return ["unirse", new[] { "--nombre", "Beto", "--datos", datos }, "--semilla"];
        yield return ["unirse", new[] { "--nombre", "Beto", "--datos", datos, "--semilla", "sin-puerto" }, "ip:puerto"];
        yield return ["unirse", new[] { "--nombre", "Beto", "--datos", datos, "--semilla", "127.0.0.1:34333", "--escucha", "127.0.0.1:0" }, "quien se une no escucha"];
        yield return ["unirse", new[] { "--nombre", "Beto", "--datos", datos, "--semilla", "127.0.0.1:34333", "--publicar" }, "solo vale para el anfitrion"];
    }

    [Theory]
    [MemberData(nameof(LineasDeOrdenesMalas))]
    public void Una_linea_de_ordenes_mala_se_explica_y_no_arranca_ni_crea_nada(string orden, string[] opciones, string dice)
    {
        var (codigo, salida, errores) = Correr([orden, .. opciones]);
        Assert.Equal(1, codigo);
        Assert.Contains(dice, errores);
        Assert.Empty(salida);
        var datos = Array.IndexOf(opciones, "--datos") is var i and >= 0 && i + 1 < opciones.Length ? opciones[i + 1] : null;
        if (datos is not null && datos.Contains("no-se-crea")) Assert.False(Directory.Exists(datos));
    }

    [Fact]
    public void La_linea_de_ordenes_y_el_json_se_leen_a_la_configuracion_del_nucleo()
    {
        var raiz = DatosDePruebas.CarpetaTemporal("config");
        var (c, o) = LectorDeConfiguracion.Leer(ModoDeArranque.Crear,
        [
            "--nombre", " Ana ", "--datos", Path.Combine(raiz, "datos"), "--escucha", "10.147.17.5:0", "--partida", "Los jueves",
            "--perfil", Path.Combine(raiz, "profile_3"), "--publicar", "--max-jugadores", "3", "--nivel", "traza", "--vida-maxima", "2.5",
            "--juego-exe", @"D:\juegos\DarkestDungeon\_windowsnosteam\win64\Darkest.exe", "--juego-carpeta", @"D:\juegos\DarkestDungeon",
            "--sin-comparar-ejecutable",
        ]);
        Assert.Equal((ModoDeArranque.Crear, "Ana", "Los jueves", new PuntoFinal("10.147.17.5", 0), 3),
            (c.Modo, c.NombreJugador, c.NombreCoven, c.Escucha, c.MaxJugadores));
        Assert.Equal(Path.Combine(raiz, "datos"), c.CarpetaDeDatos);
        Assert.Equal((Path.Combine(raiz, "profile_3"), "_windowsnosteam", @"D:\juegos\DarkestDungeon"),
            (c.Contenido!.CarpetaPerfil, c.Contenido.Variante, c.Contenido.CarpetaJuego));
        Assert.False(c.Paridad.CompararEjecutable);
        Assert.Equal((Path.Combine(raiz, "datos", "demonio.log"), NivelSuceso.Traza, true, (TimeSpan?)TimeSpan.FromSeconds(2.5)),
            (o.RutaDelRegistro, o.Nivel, o.PublicarAlArrancar, o.VidaMaxima));

        // Lo minimo para unirse; sin nada de juego ni de perfil el demonio va «sin contenido».
        var json = Path.Combine(raiz, "ddcoop.json");
        File.WriteAllText(json, """{ "nombre": "Del fichero", "datos": "PENDIENTE", "semilla": ["10.1.2.3:34333", "anfitrion.local:4000"], "nivel": "aviso" }"""
            .Replace("PENDIENTE", Path.Combine(raiz, "datos-b").Replace("\\", "\\\\")));
        (c, o) = LectorDeConfiguracion.Leer(ModoDeArranque.Unirse, ["--config", json, "--nombre", "Beto"]); // la linea de ordenes manda
        Assert.Equal((ModoDeArranque.Unirse, "Beto", "Partida de Beto", 4), (c.Modo, c.NombreJugador, c.NombreCoven, c.MaxJugadores));
        Assert.Equal(new[] { new PuntoFinal("10.1.2.3", 34333), new PuntoFinal("anfitrion.local", 4000) }, c.Semillas);
        Assert.Null(c.Contenido);
        Assert.True(c.Paridad.CompararEjecutable);
        Assert.Equal((NivelSuceso.Aviso, false, (TimeSpan?)null), (o.Nivel, o.PublicarAlArrancar, o.VidaMaxima));

        File.WriteAllText(json, """{ "nombre": "x", "bailar": true }""");
        Assert.Contains("bailar", Assert.Throws<FormatException>(() => LectorDeConfiguracion.Leer(ModoDeArranque.Unirse, ["--config", json])).Message);
        Assert.Throws<FormatException>(() => LectorDeConfiguracion.Leer(ModoDeArranque.Unirse, ["--config", Path.Combine(raiz, "no-existe.json")]));
    }

    [Fact]
    public void Un_anfitrion_en_marcha_cuenta_lo_que_pasa_obedece_la_consola_y_termina_solo_al_acabarse_la_entrada()
    {
        var raiz = DatosDePruebas.CarpetaTemporal("consola");
        var perfil = Path.Combine(raiz, "profile_0");
        Mesa.Sembrar(perfil, "pueblo-semana1");
        // La primera linea llega con la marca de orden de bytes que antepone PowerShell 5.1 al escribir por una tuberia
        // (aqui, como la veria un demonio que leyera su entrada con la pagina de codigos 1252: «ï»¿estado»).
        var (codigo, salida, errores) = CorrerCon(new StringReader("ï»¿estado\n  Bailar \n﻿publicar\n\n"), // sin «salir»: acaba al acabarse la entrada
            "anfitrion", "--nombre", "Ana", "--datos", Path.Combine(raiz, "datos"), "--escucha", "127.0.0.1:0", "--perfil", perfil, "--publicar");
        Assert.Equal(0, codigo);
        Assert.Empty(errores);
        var lineas = salida.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.All(lineas, l => Assert.StartsWith("EVT ", l));
        string[] codigos = ["SESION", "INICIADO", "ESCUCHANDO", "PERFIL_PUBLICADO", "ESTADO", "JUGADOR", "ORDEN_DESCONOCIDA", "PERFIL_SIN_CAMBIOS", "SESION", "FIN"];
        Assert.Equal(codigos, lineas.Select(l => l.Split(' ')[1]));
        Assert.Matches("^EVT ESCUCHANDO en=127\\.0\\.0\\.1:[1-9][0-9]*$", lineas[2]);
        Assert.Matches("^EVT PERFIL_PUBLICADO version=1 blob=[0-9a-f]{64} bytes=[0-9]+ ficheros=13$", lineas[3]);
        Assert.Matches("^EVT ESTADO sesion=Guardian yo=J1 guardian=J1 termino=T1 partida=[0-9a-f]{8} registro=3 perfil=v1:[0-9a-f]{64} instalado=[0-9a-f]{64}$", lineas[4]);
        Assert.Equal("EVT JUGADOR id=J1 conectado=si donde=SinJuego paridad=si rtt=-1 nombre=\"Ana\"", lineas[5]);
        Assert.Equal("EVT FIN codigo=0", lineas[^1]);

        // El registro de diagnostico esta en la carpeta de datos, con sus codigos.
        var registro = File.ReadAllLines(Path.Combine(raiz, "datos", "demonio.log"));
        foreach (var esperado in new[] { "DEMONIO_INICIADO", "MANIFIESTO", "GUARDIAN_ACTIVO", "ESCUCHANDO", "PERFIL_PUBLICADO", "SESION_DETENIDA", "DEMONIO_DETENIDO" })
            Assert.Contains(registro, l => l.Contains(" " + esperado + " "));
        Assert.All(registro, l => Assert.Matches("^\\d{4}-\\d\\d-\\d\\dT\\d\\d:\\d\\d:\\d\\d\\.\\d{3}Z +\\d+ (INFO |AVISO|ERROR|TRAZA) ", l));
        Assert.DoesNotContain(registro, l => l.Contains(" ERROR "));
    }

    /// <summary>Una entrada que nunca dice nada (una consola abierta sin nadie delante).</summary>
    private sealed class EntradaMuda : TextReader
    {
        private readonly ManualResetEventSlim _nunca = new();

        public override string? ReadLine()
        {
            _nunca.Wait();
            return null;
        }
    }

    [Fact]
    public void Con_vida_maxima_el_demonio_se_apaga_solo_aunque_nadie_le_diga_nada_y_si_no_puede_arrancar_lo_dice()
    {
        var raiz = DatosDePruebas.CarpetaTemporal("vida");
        var reloj = System.Diagnostics.Stopwatch.StartNew();
        var (codigo, salida, _) = CorrerCon(new EntradaMuda(),
            "anfitrion", "--nombre", "Ana", "--datos", Path.Combine(raiz, "a"), "--escucha", "127.0.0.1:0", "--vida-maxima", "0.5");
        Assert.Equal(0, codigo);
        Assert.Contains("EVT VIDA_MAXIMA", salida);
        Assert.EndsWith("EVT FIN codigo=0" + Environment.NewLine, salida);
        Assert.InRange(reloj.Elapsed.TotalSeconds, 0.4, 20);

        // Puerto ocupado: lo ocupa esta misma prueba con un socket propio en un puerto efimero.
        using var ocupado = new System.Net.Sockets.Socket(System.Net.Sockets.AddressFamily.InterNetwork, System.Net.Sockets.SocketType.Stream, System.Net.Sockets.ProtocolType.Tcp);
        ocupado.ExclusiveAddressUse = true;
        ocupado.Bind(new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, 0));
        ocupado.Listen(1);
        var puerto = ((System.Net.IPEndPoint)ocupado.LocalEndPoint!).Port;
        var (codigo2, salida2, errores2) = CorrerCon(new StringReader(""),
            "anfitrion", "--nombre", "Ana", "--datos", Path.Combine(raiz, "b"), "--escucha", "127.0.0.1:" + puerto);
        Assert.Equal(2, codigo2);
        Assert.Contains("no se pudo arrancar", errores2);
        Assert.Contains("127.0.0.1:" + puerto, errores2);
        Assert.EndsWith("EVT FIN codigo=2" + Environment.NewLine, salida2);
    }

    [Fact]
    public void El_registro_de_fichero_filtra_por_nivel_y_escribe_una_linea_por_suceso()
    {
        var ruta = Path.Combine(DatosDePruebas.CarpetaTemporal("registro"), "sub", "demonio.log");
        var eco = new StringWriter();
        using (var r = new RegistroDeFichero(ruta, NivelSuceso.Info, new RelojManual(1234), eco))
        {
            Assert.False(r.Activo(NivelSuceso.Traza));
            r.Traza("red", "NO_SALE", "esto no");
            r.Info("sesion", "ADMITIDO", "J2 «Beto»\ncon salto de linea");
            r.Aviso("blobs", "BLOB_FALLIDO", "un aviso");
            using var otroLector = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite); // se puede leer mientras se escribe
            Assert.True(otroLector.Length > 0);
        }

        var lineas = File.ReadAllLines(ruta);
        Assert.Equal(2, lineas.Length);
        Assert.Matches("^\\d{4}-\\d\\d-\\d\\dT[0-9:.]+Z +1234 INFO  sesion   ADMITIDO +J2 «Beto» con salto de linea$", lineas[0]);
        Assert.Contains("AVISO blobs    BLOB_FALLIDO", lineas[1]);
        Assert.Equal("AVISO blobs BLOB_FALLIDO un aviso" + Environment.NewLine, eco.ToString()); // avisos y errores, tambien por el eco

        // Se anade al final de lo que hubiera, nunca se pisa.
        using (var r = new RegistroDeFichero(ruta, NivelSuceso.Traza)) r.Traza("red", "OTRA", "otra sesion");
        Assert.Equal(3, File.ReadAllLines(ruta).Length);
    }
}
