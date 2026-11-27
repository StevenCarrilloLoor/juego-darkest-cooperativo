using DDCoop.Demonio;
using DDCoop.Juego;

namespace DDCoop.Demonio.Pruebas;

/// <summary>
/// [E2] Las opciones <c>--juego-*</c> de la consola (el demonio CON juego) sin abrir el juego: lo que fijan, lo que
/// rechazan, y que con un ejecutable que no esta en la tabla de compilaciones el demonio no arranca y lo dice.
/// </summary>
public class OpcionesDeJuegoPruebas
{
    private static string[] Base(string raiz, params string[] mas) =>
    [
        "--nombre", "Ana", "--datos", Path.Combine(raiz, "datos"),
        "--juego-raiz", Path.Combine(raiz, "raiz"), "--juego-usuario", Path.Combine(raiz, "usuario"), "--juego-plantillas", Path.Combine(raiz, "plantillas"),
        .. mas,
    ];

    [Fact]
    public void Las_opciones_del_juego_fijan_la_carpeta_de_la_partida_la_paridad_y_el_alta_en_curso()
    {
        var raiz = DatosDePruebas.CarpetaTemporal("opciones-juego");
        var (c, o) = LectorDeConfiguracion.Leer(ModoDeArranque.Crear, Base(raiz, "--juego-agente", Path.Combine(raiz, "DDCoop.Agente.dll"),
            "--juego-semilla", "12345", "--juego-ventana", "6000,200", "--juego-entrar", "--plazo-carga", "240"));

        var juego = o.Juego!;
        Assert.Equal((Path.Combine(raiz, "raiz"), Path.Combine(raiz, "usuario"), Path.Combine(raiz, "plantillas"), Path.Combine(raiz, "DDCoop.Agente.dll")),
            (juego.Raiz, juego.Usuario, juego.Plantillas, juego.AgenteDll));
        Assert.Equal((1, (uint?)12345u, ((int, int)?)(6000, 200)), (juego.Ranura, juego.Semilla, juego.PosicionDeVentana));
        Assert.True(o.EntrarAlArrancar);
        Assert.False(o.EntradaDelJugador);          // [modo manual] contar lo que hace el jugador: solo si se pide
        Assert.True(LectorDeConfiguracion.Leer(ModoDeArranque.Crear, Base(raiz, "--juego-entrada")).Opciones.EntradaDelJugador);

        // La carpeta de la partida ES la de la ranura del perfil cooperativo; el ejecutable y la carpeta del juego
        // para la paridad salen de la raiz espejo.
        var perfil = Path.Combine(raiz, "usuario", "Documents", "Darkest", "profile_0");
        Assert.Equal((perfil, Path.Combine(raiz, "raiz", "_windowsnosteam", "win64", "Darkest.exe"), "_windowsnosteam", Path.Combine(raiz, "raiz")),
            (c.Contenido!.CarpetaPerfil, c.Contenido.RutaEjecutable, c.Contenido.Variante, c.Contenido.CarpetaJuego));
        Assert.True(c.PublicarAlAdmitir); // el anfitrion con juego trasplanta al que llega
        Assert.Equal(TimeSpan.FromSeconds(240), c.Tiempos.PlazoDeCarga);
        Assert.Equal(TimeSpan.FromSeconds(45 + 240 + 30), c.Tiempos.PlazoDeConfirmacion);

        // Dar la misma carpeta de perfil a mano vale; el que se une no publica al admitir; sin agente, el de al lado.
        (c, o) = LectorDeConfiguracion.Leer(ModoDeArranque.Unirse, Base(raiz, "--semilla", "127.0.0.1:4000", "--perfil", perfil));
        Assert.Equal(perfil, c.Contenido!.CarpetaPerfil);
        Assert.False(c.PublicarAlAdmitir);
        Assert.False(o.EntrarAlArrancar);
        Assert.Equal(Path.Combine(AppContext.BaseDirectory, "agente", "DDCoop.Agente.dll"), o.Juego!.AgenteDll);
        Assert.Equal(((uint?)null, ((int, int)?)null), (o.Juego.Semilla, o.Juego.PosicionDeVentana));
        Assert.Equal(TimeSpan.FromSeconds(180), c.Tiempos.PlazoDeCarga);

        // Sin opciones de juego, nada de esto.
        (c, o) = LectorDeConfiguracion.Leer(ModoDeArranque.Crear, ["--nombre", "Ana", "--datos", Path.Combine(raiz, "datos")]);
        Assert.Null(o.Juego);
        Assert.False(c.PublicarAlAdmitir);
    }

    public static IEnumerable<object[]> OpcionesMalas()
    {
        var raiz = Path.Combine(Path.GetTempPath(), "ddcoop-pruebas", "no-se-crea-" + Guid.NewGuid().ToString("N")[..8]);
        string[] buena = Base(raiz);
        yield return [new[] { "--nombre", "Ana", "--datos", Path.Combine(raiz, "datos"), "--juego-usuario", Path.Combine(raiz, "usuario") }, "solo vale con --juego-raiz"];
        yield return [new[] { "--nombre", "Ana", "--datos", Path.Combine(raiz, "datos"), "--juego-entrar" }, "solo vale con --juego-raiz"];
        yield return [new[] { "--nombre", "Ana", "--datos", Path.Combine(raiz, "datos"), "--juego-entrada" }, "solo vale con --juego-raiz"];
        yield return [new[] { "--nombre", "Ana", "--datos", Path.Combine(raiz, "datos"), "--juego-raiz", Path.Combine(raiz, "raiz") }, "--juego-usuario"];
        yield return [new[] { "--nombre", "Ana", "--datos", Path.Combine(raiz, "datos"), "--juego-raiz", Path.Combine(raiz, "raiz"), "--juego-usuario", Path.Combine(raiz, "usuario") }, "--juego-plantillas"];
        yield return [buena.Append("--juego-ranura").Append("2").ToArray(), "ranura 1"];
        yield return [buena.Append("--juego-ventana").Append("fuera").ToArray(), "--juego-ventana"];
        yield return [buena.Append("--juego-semilla").Append("0").ToArray(), "--juego-semilla"];
        yield return [buena.Append("--plazo-carga").Append("3").ToArray(), "--plazo-carga"];
        yield return [buena.Append("--perfil").Append(Path.Combine(raiz, "otra", "profile_0")).ToArray(), "la de la ranura del juego"];
        // Ni la carpeta REAL del juego como raiz (el juego escribiria su registro en ella) ni las partidas de Steam como perfil.
        yield return [new[] { "--nombre", "Ana", "--datos", Path.Combine(raiz, "datos"), "--juego-raiz", @"D:\SteamLibrary\steamapps\common\DarkestDungeon",
            "--juego-usuario", Path.Combine(raiz, "usuario"), "--juego-plantillas", Path.Combine(raiz, "plantillas") }, "RAIZ ESPEJO"];
    }

    [Theory]
    [MemberData(nameof(OpcionesMalas))]
    public void Las_opciones_de_juego_mal_dadas_se_rechazan_diciendo_cual(string[] argumentos, string dice)
    {
        var ex = Assert.Throws<FormatException>(() => LectorDeConfiguracion.Leer(ModoDeArranque.Crear, argumentos));
        Assert.Contains(dice, ex.Message);
        Assert.False(Directory.Exists(Path.GetDirectoryName(argumentos[3])!)); // rechazar no crea nada
    }

    [Fact]
    public void Con_un_ejecutable_que_no_esta_en_la_tabla_de_compilaciones_el_demonio_no_arranca_y_lo_dice()
    {
        var raiz = DatosDePruebas.CarpetaTemporal("otro-ejecutable");
        var exe = Path.Combine(raiz, "raiz", Instalacion.SubEjecutable);
        Directory.CreateDirectory(Path.GetDirectoryName(exe)!);
        File.WriteAllBytes(exe, [0x4D, 0x5A, 9, 9, 9]); // «otro» Darkest.exe
        Directory.CreateDirectory(Path.Combine(raiz, "usuario"));
        Directory.CreateDirectory(Path.Combine(raiz, "plantillas"));

        var salida = new StringWriter();
        var errores = new StringWriter();
        var codigo = Programa.Ejecutar(["anfitrion", .. Base(raiz, "--escucha", "127.0.0.1:0")], salida, errores, new StringReader("salir\n"));

        Assert.Equal(2, codigo);
        var lineas = salida.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(new[] { "JUEGO_LANZANDO", "JUEGO_NO_LANZADO", "FIN" }, lineas.Select(l => l.Split(' ')[1]));
        Assert.Contains("no manejo este ejecutable", lineas[1]);
        Assert.Contains(Instalacion.Sha256(exe), lineas[1]); // dice que ejecutable ha visto...
        Assert.Contains(Compilaciones.SinSteam25463639.Sha256, lineas[1]); // ... y cuales conoce
        Assert.Equal("EVT FIN codigo=2", lineas[^1]);
        Assert.Contains("no se pudo poner en marcha el juego", errores.ToString());
        Assert.False(File.Exists(Path.Combine(raiz, "raiz", "app.log"))); // no se ha lanzado nada
        Assert.False(Directory.Exists(Path.Combine(raiz, "datos", "blobs"))); // ni se ha abierto la sesion
    }
}
