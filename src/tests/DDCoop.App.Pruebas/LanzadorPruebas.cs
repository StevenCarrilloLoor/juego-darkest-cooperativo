using System.Diagnostics;
using System.Runtime.InteropServices;
using DDCoop.App.Logica;
using DDCoop.Juego;

namespace DDCoop.App.Pruebas;

/// <summary>
/// [Lanzador, 20-oct-2026; defecto M de su revision] Una sola App por carpeta de datos (<see cref="InstanciaUnica"/>): el cerrojo,
/// la ficha y el aviso, el contrato de nombres con el lanzador (src\DDCoop.Lanzador\Logica.cs, C# 5: su probador fija LAS MISMAS
/// claves para las mismas rutas) y la App DE VERDAD (DDCoop.App.exe) abierta dos veces con los mismos datos, fuera de la pantalla.
/// OJO: el cerrojo es de Windows y se puede volver a tomar en el hilo que lo tiene; por eso «la segunda» va siempre en otro hilo.
/// </summary>
public class InstanciaUnicaPruebas
{
    private static T EnOtroHilo<T>(Func<T> f)
    {
        T r = default!;
        Exception? fallo = null;
        var h = new Thread(() =>
        {
            try
            {
                r = f();
            }
            catch (Exception ex)
            {
                fallo = ex;
            }
        });
        h.Start();
        Assert.True(h.Join(TimeSpan.FromSeconds(30)), "el hilo de la prueba no acabo");
        if (fallo is not null) throw new InvalidOperationException("fallo en el otro hilo", fallo);
        return r;
    }

    [Theory]
    [InlineData(@"C:\Users\Public\Documents\Cooperativo Darkest\DDCoop-para-amigos-20261020b\app\datos", "2161A08E8C11B9D4CDDA268E96B0AF0DB0511A0F98FD6E6CC1F6CAE241D85CB0")]
    [InlineData(@"C:\Users\José\AppData\Local\DDCoop\p\app\datos", "98B925E4B6E939B8B257DA429F5E33A56FE17C228963E523F3970BA0E89498DE")]
    public void La_clave_es_la_del_contrato_con_el_lanzador(string carpeta, string clave)
    {
        // Las mismas dos rutas y claves estan en herramientas\lanzador\Probador\PruebasDeLogica.cs (Logica.ClaveDeLaApp).
        Assert.Equal(clave, InstanciaUnica.Clave(carpeta));
        Assert.Equal(clave, InstanciaUnica.Clave(carpeta + "\\"));                     // con la barra del final
        Assert.Equal(clave, InstanciaUnica.Clave(carpeta.ToLowerInvariant()));          // Windows no distingue mayusculas
        Assert.Equal(clave, InstanciaUnica.Clave(carpeta.Replace('\\', '/')));          // ni la barra
        Assert.Equal(@"Local\DDCoop.App." + clave, InstanciaUnica.NombreDelCerrojo(carpeta));
        Assert.Equal(@"Local\DDCoop.App." + clave + ".Ficha", InstanciaUnica.NombreDeLaFicha(carpeta));
        Assert.Equal(@"Local\DDCoop.App." + clave + ".Delante", InstanciaUnica.NombreDelAviso(carpeta));
        Assert.NotEqual(clave, InstanciaUnica.Clave(carpeta + "2"));
    }

    [Fact]
    public void Con_la_primera_abierta_la_segunda_no_entra_y_lee_su_ficha()
    {
        var datos = Path.Combine(Temporal.Nueva("instancia-unica"), "app", "datos");
        var otros = Path.Combine(Temporal.Nueva("instancia-otra"), "app", "datos");
        Assert.False(EnOtroHilo(() => InstanciaUnica.EstaAbierta(datos)));
        Assert.Null(InstanciaUnica.LeerLaFicha(datos));

        var primera = InstanciaUnica.Tomar(datos);
        Assert.NotNull(primera);
        try
        {
            Assert.True(EnOtroHilo(() => InstanciaUnica.EstaAbierta(datos)));
            Assert.True(EnOtroHilo(() => InstanciaUnica.Tomar(datos, TimeSpan.FromMilliseconds(100)) is null));   // la segunda no entra
            var ficha = InstanciaUnica.LeerLaFicha(datos);
            Assert.Equal(Environment.ProcessId, ficha!.Pid);
            Assert.Equal(IntPtr.Zero, ficha.Ventana);                                                          // aun sin ventana
            primera.PonerVentana(new IntPtr(0x1234));
            Assert.Equal(new IntPtr(0x1234), InstanciaUnica.LeerLaFicha(datos)!.Ventana);
            Assert.Equal(new IntPtr(0x1234), InstanciaUnica.EsperarLaOtra(datos, TimeSpan.FromSeconds(1))!.Ventana);

            // Otra carpeta de datos es otra App: entra sin problema.
            Assert.True(EnOtroHilo(() =>
            {
                using var otra = InstanciaUnica.Tomar(otros);
                return otra is not null && InstanciaUnica.LeerLaFicha(otros) is not null;
            }));
            Assert.Null(InstanciaUnica.LeerLaFicha(otros));                                                   // y al soltarla, su ficha se va
        }
        finally
        {
            primera!.Dispose();
        }

        // Cerrada la primera: nadie la tiene, su ficha ya no vale y otra puede entrar.
        Assert.False(EnOtroHilo(() => InstanciaUnica.EstaAbierta(datos)));
        Assert.Null(InstanciaUnica.LeerLaFicha(datos));
        Assert.True(EnOtroHilo(() =>
        {
            using var nueva = InstanciaUnica.Tomar(datos);
            return nueva is not null;
        }));
    }

    [Fact]
    public void Pedir_que_se_vea_le_llega_a_la_primera()
    {
        var datos = Path.Combine(Temporal.Nueva("instancia-aviso"), "datos");
        Assert.False(InstanciaUnica.PedirQueSeVea(datos));                                   // nadie escucha
        using var primera = InstanciaUnica.Tomar(datos)!;
        using var llego = new ManualResetEventSlim();
        var veces = 0;
        primera.AlPedirQueSeVea += () =>
        {
            Interlocked.Increment(ref veces);
            llego.Set();
        };
        Assert.True(EnOtroHilo(() => InstanciaUnica.PedirQueSeVea(datos)));
        Assert.True(llego.Wait(TimeSpan.FromSeconds(10)), "el aviso no llego a la primera");
        llego.Reset();
        Assert.True(InstanciaUnica.PedirQueSeVea(datos));
        Assert.True(llego.Wait(TimeSpan.FromSeconds(10)), "el segundo aviso no llego");
        Assert.Equal(2, Volatile.Read(ref veces));
    }

    [Fact]
    public void Si_la_primera_muere_sin_soltarla_la_siguiente_entra()
    {
        var datos = Path.Combine(Temporal.Nueva("instancia-abandonada"), "datos");
        // Un hilo la toma y se acaba sin soltarla (como una App que se cae): el cerrojo queda abandonado.
        var abandonada = EnOtroHilo(() => InstanciaUnica.Tomar(datos));
        Assert.NotNull(abandonada);
        try
        {
            Assert.False(EnOtroHilo(() => InstanciaUnica.EstaAbierta(datos)));                // abandonado = nadie la tiene
            var siguiente = EnOtroHilo(() =>
            {
                var s = InstanciaUnica.Tomar(datos);
                var ok = s is not null;
                s?.Dispose();
                return ok;
            });
            Assert.True(siguiente);
        }
        finally
        {
            abandonada!.Dispose();   // desde otro hilo: no suelta (no es suyo), solo cierra
        }
    }

    // ---- La App de verdad, dos veces con los mismos datos -----------------------------------------------------------------

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr hwnd, uint msg, IntPtr w, IntPtr l);

    private delegate bool EnumProc(IntPtr hwnd, IntPtr l);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumProc proc, IntPtr l);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hwnd);

    /// <summary>WM_CLOSE a cada ventana visible de primer nivel del proceso (con ShowInTaskbar=false la ventana tiene dueno y
    /// <see cref="Process.MainWindowHandle"/> no la ve) y espera a que salga. Nunca se fuerza: true si salio.</summary>
    private static bool CerrarConWmClose(Process p, int milisegundos = 60_000)
    {
        if (p.HasExited) return true;
        var ventanas = new List<IntPtr>();
        EnumWindows((h, _) =>
        {
            GetWindowThreadProcessId(h, out var pid);
            if (pid == (uint)p.Id && IsWindowVisible(h)) ventanas.Add(h);
            return true;
        }, IntPtr.Zero);
        foreach (var v in ventanas) PostMessage(v, 0x0010 /* WM_CLOSE */, IntPtr.Zero, IntPtr.Zero);
        return p.WaitForExit(milisegundos);
    }

    [Fact]
    public void La_App_de_verdad_dos_veces_con_los_mismos_datos_la_segunda_la_pone_delante_y_sale_con_3()
    {
        var exe = Path.Combine(AppContext.BaseDirectory, "DDCoop.App.exe");
        Assert.True(File.Exists(exe), exe);
        var datos = Path.Combine(Temporal.Nueva("instancia-app-real"), "datos");
        // Por el Shell: la App no hereda la salida de la prueba (si heredara sus tuberias y se quedara viva, «dotnet test» esperaria
        // a que se cerrase: MEDIDO 20-oct-2026 con un mutante).
        ProcessStartInfo Arranque() => new(exe, $"--datos \"{datos}\" --fuera-de-pantalla --nombre Prueba") { UseShellExecute = true };

        using var primera = Process.Start(Arranque())!;
        try
        {
            var ficha = InstanciaUnica.EsperarLaOtra(datos, TimeSpan.FromSeconds(60));
            Assert.True(ficha is not null && ficha.Ventana != IntPtr.Zero, "la primera App no dejo su ficha con su ventana en 60 s");
            Assert.Equal(primera.Id, ficha!.Pid);

            using (var segunda = Process.Start(Arranque())!)
            {
                if (!segunda.WaitForExit(30_000))
                {
                    // La segunda se quedo abierta (el defecto que se arregla): se cierra con WM_CLOSE, nunca a la fuerza, y la prueba falla.
                    var cerrada = CerrarConWmClose(segunda);
                    Assert.Fail("la segunda App con los mismos datos NO se cerro sola: se abrio otra " + (cerrada ? "(cerrada despues con WM_CLOSE)" : "(sigue viva: se deja, nunca se fuerza)"));
                }

                Assert.Equal(InstanciaUnica.CodigoYaAbierta, segunda.ExitCode);
            }

            Assert.False(primera.HasExited);
            var registro = Path.Combine(datos, "diagnostico", "app.log");
            string texto = "";
            var reloj = Stopwatch.StartNew();
            while (reloj.Elapsed < TimeSpan.FromSeconds(15))
            {
                texto = LeerCompartido(registro);
                if (texto.Contains("ha pedido verme", StringComparison.Ordinal)) break;
                Thread.Sleep(200);
            }

            // La primera recibio el aviso y lo apunta; la segunda no arranco nada ni escribio en el registro (cada linea, entera).
            Assert.Contains("ha pedido verme: no me pongo delante (--fuera-de-pantalla)", texto);
            var lineas = texto.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            Assert.Equal(1, lineas.Count(l => l.Contains("App en marcha.", StringComparison.Ordinal)));
            Assert.All(lineas, l => Assert.Matches(@"^\d{4}-\d{2}-\d{2}T", l));
            Assert.Equal(ficha.Ventana, InstanciaUnica.LeerLaFicha(datos)!.Ventana);
        }
        finally
        {
            Assert.True(CerrarConWmClose(primera), "la primera App no se cerro con WM_CLOSE (se deja viva: nunca se fuerza)");
        }

        Assert.Equal(0, primera.ExitCode);
        Assert.False(InstanciaUnica.EstaAbierta(datos));
    }

    private static string LeerCompartido(string ruta)
    {
        if (!File.Exists(ruta)) return "";
        using var f = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var r = new StreamReader(f);
        return r.ReadToEnd();
    }
}

/// <summary>
/// [Lanzador, 20-oct-2026; defectos menores de su revision] Lo que dice el instalador cuando lo llama el lanzador
/// (<c>--desde-el-lanzador</c>): nada de Instalar.bat, volver a descomprimir ni «Abrir el cooperativo.bat»; y los DLC con el nombre
/// que les da el juego, no el de su carpeta.
/// </summary>
public class InstalacionDesdeElLanzadorPruebas
{
    private static string Paquete(string b, string nombre = "DDCoop-para-amigos")
    {
        var paquete = Path.Combine(b, nombre);
        var app = Path.Combine(paquete, "app");
        Directory.CreateDirectory(app);
        foreach (var p in InstalacionDelAmigo.PiezasDeLaApp) File.WriteAllBytes(Path.Combine(app, p), [1]);
        PreparacionDelJuegoPruebas.PiezasDelCooperativo(app);
        return paquete;
    }

    private static string? Runtime() => "9.0.20";

    /// <summary>Lo que no puede decir el instalador cuando lo llama el lanzador.</summary>
    private static void SinOrdenesDeInstalarBat(string texto)
    {
        Assert.DoesNotContain("Instalar.bat", texto);
        Assert.DoesNotContain("descomprim", texto);
        Assert.DoesNotContain(InstalacionDelAmigo.NombreDelLanzador, texto);
    }

    public static TheoryData<string> Fallos => new() { "pieza", "runtime", "sin-exe", "espanol", "raiz-a-medias" };

    [Theory]
    [MemberData(nameof(Fallos))]
    public void Desde_el_lanzador_ningun_fallo_manda_usar_Instalar_bat_ni_descomprimir(string fallo)
    {
        var b = Temporal.Nueva("lanzador-instalar-" + fallo);
        var juego = PreparacionDelJuegoPruebas.JuegoDePega(Path.Combine(b, "DarkestDungeon"));
        var paquete = Paquete(b);
        Func<string?> runtime = Runtime;
        var raiz = Path.Combine(b, "raices", "F");
        switch (fallo)
        {
            case "pieza":
                File.Move(Path.Combine(paquete, "app", "DDCoop.Demonio.exe"), Path.Combine(paquete, "app", "DDCoop.Demonio.exe.apartado"));
                break;
            case "runtime":
                runtime = () => null;
                break;
            case "sin-exe":
                File.Move(Path.Combine(juego, Instalacion.SubEjecutable), Path.Combine(juego, Instalacion.SubEjecutable + ".apartado"));
                break;
            case "espanol":
                Directory.CreateDirectory(Path.Combine(juego, "localization"));     // con idiomas pero sin spanish.loc2
                File.WriteAllBytes(Path.Combine(juego, "localization", "english.loc2"), [1]);
                break;
            case "raiz-a-medias":
                Directory.CreateDirectory(raiz);                                    // la copia de trabajo, sin su ejecutable
                break;
        }

        OpcionesDeInstalacion O(bool lanzador) => new()
        {
            Paquete = paquete, Juego = juego, Raiz = raiz, Usuario = Path.Combine(b, "usuarios", "F"), AccesoEnEscritorio = false, DesdeElLanzador = lanzador,
        };

        var solo = InstalacionDelAmigo.Instalar(O(false), PreparacionDelJuegoPruebas.Entorno(), runtime, (_, _, _, _) => { });
        var i = InstalacionDelAmigo.Instalar(O(true), PreparacionDelJuegoPruebas.Entorno(), runtime, (_, _, _, _) => { });

        Assert.False(i.Listo);
        Assert.True(i.DesdeElLanzador);
        Assert.Equal(solo.Problemas.Count, i.Problemas.Count);
        var texto = InstalacionDelAmigo.Contar(i);
        SinOrdenesDeInstalarBat(texto);
        Assert.Contains("NO SE HA PODIDO TERMINAR", texto);
        Assert.DoesNotContain("Cuando lo arregles", texto);                                   // que hacer lo dice el lanzador
        // Lo que falla se sigue diciendo igual (la primera frase de cada problema no cambia).
        for (var k = 0; k < i.Problemas.Count; k++)
            Assert.StartsWith(solo.Problemas[k][..Math.Min(40, solo.Problemas[k].Length)], i.Problemas[k], StringComparison.Ordinal);
        // Y quien abre Instalar.bat a mano sigue con sus arreglos de siempre.
        Assert.Contains("Instalar.bat", InstalacionDelAmigo.Contar(solo));
        if (fallo == "pieza")
            Assert.Contains(i.Problemas, p => p.Contains("le faltan ficheros: DDCoop.Demonio.exe", StringComparison.Ordinal) &&
                                              p.Contains(InstalacionDelAmigo.FaltaAlgoDelPaqueteParaElLanzador, StringComparison.Ordinal));
        if (fallo is "runtime" or "espanol" or "raiz-a-medias")
            Assert.Contains($"«{InstalacionDelAmigo.NombreDelAcceso}» del escritorio", texto);
    }

    [Fact]
    public void Desde_el_lanzador_al_acabar_no_nombra_el_bat_pero_lo_deja()
    {
        var b = Temporal.Nueva("lanzador-instalar-bien");
        var juego = PreparacionDelJuegoPruebas.JuegoDePega(Path.Combine(b, "DarkestDungeon"));
        var o = new OpcionesDeInstalacion
        {
            Paquete = Paquete(b), Juego = juego, Raiz = Path.Combine(b, "raices", "F"), Usuario = Path.Combine(b, "usuarios", "F"), AccesoEnEscritorio = false,
            DesdeElLanzador = true,
        };
        var i = InstalacionDelAmigo.Instalar(o, PreparacionDelJuegoPruebas.Entorno(), Runtime, (_, _, _, _) => throw new InvalidOperationException("no debia crear acceso"));
        Assert.True(i.Listo, InstalacionDelAmigo.Contar(i));
        var texto = InstalacionDelAmigo.Contar(i);
        SinOrdenesDeInstalarBat(texto);
        Assert.Contains("LISTO. Ahora se abre la App del cooperativo", texto);
        Assert.Contains($"«{InstalacionDelAmigo.NombreDelAcceso}» del escritorio", texto);
        Assert.Contains(InstalacionDelAmigo.AvisoAntivirus, texto);
        Assert.True(File.Exists(i.Lanzador));                                                 // el .bat se sigue dejando, sin decirlo

        // Sin el lanzador, como siempre.
        var aMano = InstalacionDelAmigo.Contar(InstalacionDelAmigo.Instalar(o with { DesdeElLanzador = false }, PreparacionDelJuegoPruebas.Entorno(), Runtime, (_, _, _, _) => { }));
        Assert.Contains(InstalacionDelAmigo.NombreDelLanzador, aMano);
    }

    [Fact]
    public void Cada_arreglo_de_Instalar_bat_tiene_su_cambio_para_el_lanzador()
    {
        Assert.Equal(InstalacionDelAmigo.FaltaAlgoDelPaqueteParaElLanzador, InstalacionDelAmigo.ParaElLanzador(PreparacionDelJuego.VuelveADescomprimir));
        Assert.Equal("No encuentro Darkest Dungeon.", InstalacionDelAmigo.ParaElLanzador("No encuentro Darkest Dungeon. " + Textos.DarLaCarpetaAlInstalador));
        Assert.Equal("Falta «x». Si esa es la carpeta…", InstalacionDelAmigo.ParaElLanzador("Falta «x». " + Textos.DarLaCarpetaAlInstalador + " Si esa es la carpeta…"));
        SinOrdenesDeInstalarBat(InstalacionDelAmigo.ParaElLanzador(InstalacionDelAmigo.FaltaElRuntime));
        SinOrdenesDeInstalarBat(InstalacionDelAmigo.ParaElLanzador(Textos.FaltaElEspanol(desdeElInstalador: true)));
        Assert.Equal("Nada que cambiar.", InstalacionDelAmigo.ParaElLanzador("Nada que cambiar."));
    }

    // ---- Los DLC por su nombre ---------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("580100_crimson_court", "crimson_court")]
    [InlineData("1117860_arena_mp", "arena_mp")]
    [InlineData("4964110_fires_edge", "fires_edge")]
    [InlineData(@"D:\juego\dlc\702540_shieldbreaker\", "shieldbreaker")]
    [InlineData("sin_numero", "sin_numero")]
    [InlineData("_raro", "_raro")]
    public void La_clave_de_un_DLC_sale_de_su_carpeta(string carpeta, string clave) =>
        Assert.Equal(clave, NombresDelJuego.ClaveDeContenido(carpeta));

    [Fact]
    public void Los_DLC_se_nombran_como_en_el_juego_y_el_que_no_tiene_nombre_no_se_inventa()
    {
        var b = Temporal.Nueva("lanzador-dlc");
        var juego = PreparacionDelJuegoPruebas.JuegoDePega(Path.Combine(b, "DarkestDungeon"));   // trae dlc\580100_crimson_court
        Directory.CreateDirectory(Path.Combine(juego, "dlc", "9999999_raro"));
        Directory.CreateDirectory(Path.Combine(juego, "dlc", "702540_shieldbreaker", "localization"));
        Directory.CreateDirectory(Path.Combine(juego, "localization"));
        File.WriteAllText(Path.Combine(juego, "localization", "miscellaneous.string_table.xml"),
            "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<root>\n<language id=\"english\">\n<entry id=\"str_dlc_title_crimson_court\"><![CDATA[Crimson Court]]></entry>\n" +
            "<entry id=\"str_dlc_title_districts\"><![CDATA[Districts]]></entry>\n</language>\n<language id=\"spanish\">\n" +
            "<entry id=\"str_dlc_title_crimson_court\"><![CDATA[Corte Carmesí]]></entry>\n</language>\n</root>\n");
        File.WriteAllText(Path.Combine(juego, "dlc", "702540_shieldbreaker", "localization", "shieldbreaker.string_table.xml"),
            "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<root>\n<language id=\"english\">\n<entry id=\"str_dlc_title_shieldbreaker\"><![CDATA[Shieldbreaker]]></entry>\n</language>\n</root>\n");

        var n = NombresDelJuego.NombresDeContenidos(juego, "spanish");
        Assert.Equal("Corte Carmesí", n["crimson_court"]);                                     // su idioma primero
        Assert.Equal("Shieldbreaker", n["shieldbreaker"]);                                     // si no, el ingles (del fichero del DLC)
        Assert.Equal("Districts", n["districts"]);
        Assert.Equal(new[] { "Corte Carmesí", "Shieldbreaker", "otro contenido («9999999_raro»)" },
            InstalacionDelAmigo.NombresDeContenidos(juego, ["580100_crimson_court", "702540_shieldbreaker", "9999999_raro"]));

        var o = new OpcionesDeInstalacion { Paquete = Paquete(b), Juego = juego, Raiz = Path.Combine(b, "raiz"), Usuario = Path.Combine(b, "usuario"), AccesoEnEscritorio = false };
        var i = InstalacionDelAmigo.Instalar(o, PreparacionDelJuegoPruebas.Entorno(), Runtime, (_, _, _, _) => { });
        var linea = Assert.Single(i.Hecho, h => h.StartsWith("Contenido descargable instalado", StringComparison.Ordinal));
        Assert.Equal("Contenido descargable instalado (3): Corte Carmesí, Shieldbreaker, otro contenido («9999999_raro»). Para jugar juntos tenéis que tener los mismos (la App lo comprueba al unirte).", linea);
        Assert.DoesNotContain("580100", linea);
    }

    /// <summary>MEDIDO contra los ficheros de idioma de VERDAD del juego del dueno (solo se leen): cada DLC instalado tiene nombre.
    /// Sin el juego en este PC no hay nada que comprobar.</summary>
    [Fact]
    public void Los_DLC_de_la_instalacion_real_tienen_su_nombre_del_juego()
    {
        var juego = LocalizadorDeSteam.Detectar().Carpeta;
        if (juego is null || !Directory.Exists(Path.Combine(juego, "dlc"))) return;   // otro PC sin el juego
        var carpetas = Directory.GetDirectories(Path.Combine(juego, "dlc"), "*", SearchOption.TopDirectoryOnly).Select(Path.GetFileName).OfType<string>().ToList();
        var nombres = InstalacionDelAmigo.NombresDeContenidos(juego, carpetas);
        Assert.All(nombres, n => Assert.DoesNotContain("otro contenido", n));
        var n = NombresDelJuego.NombresDeContenidos(juego, "spanish");
        Assert.Equal("Crimson Court", n["crimson_court"]);
        Assert.Equal("Rompescudos", n["shieldbreaker"]);
        Assert.Equal("The Butcher's Circus", n["arena_mp"]);
    }
}
