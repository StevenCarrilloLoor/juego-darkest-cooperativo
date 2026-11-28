using System.Buffers.Binary;
using Xunit;

namespace DDCoop.Juego.Pruebas;

/// <summary>
/// [27-nov-2026] La SEGUNDA fila de la tabla por compilacion (sin Steam, build 26437048; Steam actualizo el juego el
/// 4-nov-2026) y lo que tiene que cumplir CUALQUIER fila: las mismas claves que las demas, parches cuyos bytes dicen lo
/// que su nombre promete (los de 12 bytes apuntan de `Rules` a `presentacion` con sus relativos recalculados), y los
/// bytes de ANTES de cada parche presentes en el ejecutable de verdad de esa compilacion (el del juego instalado y el
/// viejo apartado en la raiz P del laboratorio), leidos en SOLO LECTURA. Tambien el entorno con que se lanza el juego y
/// la puesta al dia del ejecutable de una raiz espejo cuando Steam actualiza el juego.
/// </summary>
public class CompilacionNuevaPruebas
{
    private const string ShaNuevo = "21518d0d79b0ba1b7d1be9e48c7324019c4029d470785b23d11c5debed200e71";
    private const string ShaViejo = "90c6d3c14c3f8984276c56e283d555ff61d7e95cc5da37bfdbab06ec86280b05";

    private static string Carpeta(string nombre)
    {
        string c = Path.Combine(Path.GetTempPath(), "ddcoop-pruebas", "compilacion-nueva-" + Guid.NewGuid().ToString("N"), nombre);
        Directory.CreateDirectory(c);
        return c;
    }

    private static long Hex(string s) => long.Parse(s, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture);

    [Fact]
    public void LaFilaDelSinSteam26437048TraeLoMedidoEnElLaboratorio()
    {
        var c = Compilaciones.Buscar(ShaNuevo);
        Assert.NotNull(c);
        Assert.Same(Compilaciones.SinSteam26437048, c);
        Assert.Same(c, Compilaciones.Buscar(ShaNuevo.ToUpperInvariant()));
        Assert.Same(Compilaciones.SinSteam25463639, Compilaciones.Buscar(ShaViejo));   // la de antes se conserva
        Assert.Contains(Compilaciones.SinSteam25463639, Compilaciones.Todas);
        Assert.Contains(Compilaciones.SinSteam26437048, Compilaciones.Todas);
        Assert.Equal((26437048, "_windowsnosteam", "sin Steam, build 26437048"), (c.BuildSteam, c.Variante, c.Nombre));

        // Generadores (investigacion\PORT-26437048.md del laboratorio, seccion 2.1).
        Assert.Equal(0x2AB5D18, c.RvaRules);
        Assert.Equal(("2AB5D18", "2A47060", "2AB5D38", "1168658+4B90"),
            (c.Generadores["rules"], c.Generadores["presentacion"], c.Generadores["anonimo"], c.Generadores["battle"]));

        // Los nueve parches, en el mismo orden que en 25463639.
        Assert.Equal(new long[] { 0x746F64, 0x760367, 0x76E36C, 0x76E433, 0x76E500, 0x76E2F5, 0x76E3B9, 0x76E486, 0x59ED11 }, c.Parches.Select(p => p.Rva).ToArray());
        Assert.Equal(new[] { "488D0D147A3402E81FF2B1FF", "488D0D50793402E85BF1B1FF", "488D0D83783402E88EF0B1FF" }, c.Parches.Skip(5).Take(3).Select(p => p.AntesHex).ToArray());
        Assert.Equal(new[] { "488D0D5C8D2D02E83FEFB1FF", "488D0D988C2D02E87BEEB1FF", "488D0DCB8B2D02E8AEEDB1FF" }, c.Parches.Skip(5).Take(3).Select(p => p.DespuesHex).ToArray());

        // Mapa del combate y mazmorra.
        Assert.True(c.TieneCombate);
        Assert.Equal((29, 30, 34), (c.BsElige, c.BsObjetivo, c.BsDespues));
        Assert.Equal(("1168658", "4B20", "4938", "48B8", "4968", "4940"), (c.Mapa["raid"], c.Mapa["estado"], c.Mapa["indice"], c.Mapa["turnos"], c.Mapa["directo"], c.Mapa["ronda"]));
        Assert.Equal(("E6CA08", "E8BFE8", "137C", "1320"), (c.Mapa["vt_heroe"], c.Mapa["vt_monstruo"], c.Mapa["id_heroe"], c.Mapa["guid_monstruo"]));
        Assert.Equal(("8E0", "8F0", "1088", "2A47128", "2A45F7B"), (c.Mapa["habilidad"], c.Mapa["objetivos"], c.Mapa["mascara"], c.Mapa["app"], c.Mapa["arena"]));
        Assert.Equal((0x294L, 0x5F14L), (c.DesplazamientoDeMazmorra("x_grupo"), c.DesplazamientoDeMazmorra("luz")));

        string configuracion = c.ConfiguracionDelAgente();
        Assert.StartsWith("rules=2AB5D18;azar_anonimo=2AB5D38;azar_battle=1168658+4B90;azar_presentacion=2A47060;mapa_app=2A47128;mapa_arena=2A45F7B;", configuracion);
        Assert.Contains(";mapa_raid=1168658;", configuracion);
        Assert.Contains(";mapa_id_heroe=137C;", configuracion);
        Assert.EndsWith(";foco_fijo=1", configuracion);
    }

    [Fact]
    public void TodasLasFilasTienenLasMismasClavesYNingunNumeroRoto()
    {
        var filas = Compilaciones.Todas.ToList();
        Assert.True(filas.Count >= 2);
        var modelo = Compilaciones.SinSteam25463639;
        foreach (var c in filas)
        {
            Assert.Matches("^[0-9a-f]{64}$", c.Sha256);
            Assert.Equal(modelo.Variante, c.Variante);
            Assert.Equal(modelo.Generadores.Keys.Order(StringComparer.Ordinal), c.Generadores.Keys.Order(StringComparer.Ordinal));
            Assert.Equal(modelo.Parches.Select(p => (p.Nombre, p.Antes.Length)), c.Parches.Select(p => (p.Nombre, p.Antes.Length)));
            Assert.All(c.Parches, p => Assert.Equal(p.Antes.Length, p.Despues.Length));
            Assert.All(c.Parches, p => Assert.NotEqual(p.AntesHex, p.DespuesHex));
            Assert.Equal(modelo.Mapa.Keys.Order(StringComparer.Ordinal), c.Mapa.Keys.Order(StringComparer.Ordinal));
            Assert.Equal(modelo.Mazmorra.Keys.Order(StringComparer.Ordinal), c.Mazmorra.Keys.Order(StringComparer.Ordinal));
            Assert.True(c.TieneCombate);
            // Cada numero se deja leer (lo que el agente parsea al arrancar: HEX o HEX+HEX).
            foreach (var sitio in c.Generadores.Values)
                Assert.All(sitio.Split('+'), parte => Assert.True(Hex(parte) > 0, $"{c.Nombre}: sitio de generador roto «{sitio}»"));
            Assert.All(c.Mapa.Values.Concat(c.Mazmorra.Values), v => Assert.True(Hex(v) > 0));
            Assert.Equal(c.Parches.Count, c.Parches.Select(p => p.Rva).Distinct().Count());
        }

        Assert.Equal(filas.Count, filas.Select(c => c.Sha256).Distinct().Count());
        Assert.Equal(filas.Count, filas.Select(c => c.BuildSteam).Distinct().Count());
        Assert.Equal(filas.Count, filas.Select(c => c.Nombre).Distinct().Count());
    }

    /// <summary>Lo que dicen los bytes de cada parche, en TODAS las filas: los de 3 bytes cambian `xor r8d,r8d` (r8b = 0: usar
    /// `Rules`) por `mov r8b,1` (usar presentacion); los de 12 bytes son `lea rcx,[rip+d]; call rel32` y pasan del objeto de
    /// `Rules` (su estado esta en +8) y su `uniform` al objeto de presentacion y el suyo. Si alguien COPIA los bytes de otra
    /// compilacion en vez de recalcular los relativos, el destino del `lea` deja de ser el generador de la fila y esto falla.</summary>
    [Fact]
    public void LosParchesDicenLoQueSuNombrePrometeEnCadaFila()
    {
        foreach (var c in Compilaciones.Todas)
        {
            long rules = c.RvaRules, presentacion = Hex(c.Generadores[Compilaciones.Presentacion]);
            var destinosAntes = new HashSet<long>();
            var destinosDespues = new HashSet<long>();
            foreach (var p in c.Parches)
            {
                if (p.Antes.Length == 3)
                {
                    Assert.Equal(("4533C0", "41B001"), (p.AntesHex, p.DespuesHex));
                    continue;
                }

                Assert.Equal(12, p.Antes.Length);
                var (leaAntes, callAntes) = LeaYCall(p.Rva, p.Antes);
                var (leaDespues, callDespues) = LeaYCall(p.Rva, p.Despues);
                Assert.True(rules - 8 == leaAntes, $"{c.Nombre} {p.Nombre}: el lea de ANTES apunta a {leaAntes:X}, no al objeto de Rules ({rules - 8:X})");
                Assert.True(presentacion - 8 == leaDespues, $"{c.Nombre} {p.Nombre}: el lea de DESPUES apunta a {leaDespues:X}, no al de presentacion ({presentacion - 8:X})");
                destinosAntes.Add(callAntes);
                destinosDespues.Add(callDespues);
            }

            // Los tres umbrales llaman a la MISMA funcion antes y a la misma despues, y no es la misma.
            Assert.Single(destinosAntes);
            Assert.Single(destinosDespues);
            Assert.NotEqual(destinosAntes.Single(), destinosDespues.Single());
        }

        // Los de la fila nueva, con los numeros del desensamblado (PORT-26437048.md 2.1): uniform 28D520 -> 28D240.
        var nueva = Compilaciones.SinSteam26437048.Parches.First(p => p.Nombre == "antorcha-50-probabilidad");
        Assert.Equal((0x2AB5D10L, 0x28D520L), LeaYCall(nueva.Rva, nueva.Antes));
        Assert.Equal((0x2A47058L, 0x28D240L), LeaYCall(nueva.Rva, nueva.Despues));
    }

    private static (long Lea, long Call) LeaYCall(long rva, byte[] b)
    {
        Assert.Equal(new byte[] { 0x48, 0x8D, 0x0D }, b[..3]);     // lea rcx,[rip+d32]
        Assert.Equal(0xE8, b[7]);                                   // call rel32
        long lea = rva + 7 + BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(3, 4));
        long call = rva + 12 + BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(8, 4));
        return (lea, call);
    }

    /// <summary>RVA -> desplazamiento en el fichero, leyendo la tabla de secciones del PE (implementacion propia de la prueba,
    /// independiente de la del cooperativo).</summary>
    private static long Desplazamiento(byte[] d, long rva)
    {
        int pe = BinaryPrimitives.ReadInt32LittleEndian(d.AsSpan(0x3C));
        Assert.Equal(0x00004550u, BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(pe)));
        int secciones = BinaryPrimitives.ReadUInt16LittleEndian(d.AsSpan(pe + 6));
        int opcional = BinaryPrimitives.ReadUInt16LittleEndian(d.AsSpan(pe + 20));
        for (int i = 0; i < secciones; i++)
        {
            int s = pe + 24 + opcional + 40 * i;
            uint virtualTam = BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(s + 8));
            uint virtualRva = BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(s + 12));
            uint crudoTam = BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(s + 16));
            uint crudo = BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(s + 20));
            if (rva >= virtualRva && rva < virtualRva + Math.Min(virtualTam, crudoTam)) return rva - virtualRva + crudo;
        }

        throw new Xunit.Sdk.XunitException($"la RVA {rva:X} no esta en ninguna seccion con datos en el fichero");
    }

    /// <summary>Los bytes de ANTES de cada parche estan en el ejecutable de esa compilacion (leido de disco, solo lectura):
    /// el `lanzador` solo aplica un parche si en memoria esta lo esperado, y esto comprueba que lo esperado es lo que trae el
    /// fichero de verdad. Cada fila se contrasta con el ejecutable que haya de ella: el del juego instalado (hoy 26437048) y
    /// el viejo que el port dejo apartado en la raiz P del laboratorio (`Darkest.exe.25463639`).</summary>
    [Fact]
    public void LosBytesDeAntesDeCadaParcheEstanEnElEjecutableDeSuCompilacion()
    {
        var candidatos = new[]
        {
            Path.Combine(Rutas.JuegoReal, Instalacion.SubEjecutable),
            Rutas.ExeDe("P"),
            Rutas.ExeDe("P") + ".25463639",
        };
        var contrastadas = new HashSet<string>();
        foreach (string exe in candidatos.Where(File.Exists))
        {
            string sha = Instalacion.Sha256(exe);
            var c = Compilaciones.Buscar(sha);
            Assert.True(c != null, $"«{exe}» (SHA-256 {sha}) no esta en la tabla de compilaciones: hay que portar el cooperativo a esa compilacion");
            byte[] d;
            using (var f = new FileStream(exe, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) // solo lectura
            {
                d = new byte[f.Length];
                f.ReadExactly(d);
            }

            foreach (var p in c!.Parches)
            {
                long o = Desplazamiento(d, p.Rva);
                Assert.True(d.AsSpan((int)o, p.Antes.Length).SequenceEqual(p.Antes),
                    $"{c.Nombre} {p.Nombre}: en {p.Rva:X} el fichero tiene {Convert.ToHexString(d, (int)o, p.Antes.Length)} y la tabla espera {p.AntesHex}");
            }

            contrastadas.Add(c.Sha256);
        }

        // Si esta el juego instalado, su compilacion queda contrastada; en este PC, ademas, las dos.
        if (File.Exists(candidatos[0])) Assert.Contains(Instalacion.Sha256(candidatos[0]), contrastadas);
        if (File.Exists(candidatos[0]) && File.Exists(candidatos[2])) Assert.Equal(2, contrastadas.Count);
    }

    [Fact]
    public void UnEjecutableQueNoEstaEnLaTablaNombraLasDosCompilaciones()
    {
        string raiz = Carpeta("raiz");
        string exe = Path.Combine(raiz, Instalacion.SubEjecutable);
        Directory.CreateDirectory(Path.GetDirectoryName(exe)!);
        File.WriteAllBytes(exe, [0x4D, 0x5A, 9, 9]);
        var ex = Assert.Throws<CompilacionDesconocida>(() => Compilaciones.DeEjecutable(exe));
        Assert.Contains(ShaViejo, ex.Message);
        Assert.Contains(ShaNuevo, ex.Message);
        Assert.Contains("sin Steam, build 26437048", ex.Message);
    }

    // ---- entorno con que se lanza el juego -------------------------------------------------------------------------

    [Fact]
    public void ElJuegoSeLanzaConElAtajoDeLaGraficaDeNvidia()
    {
        var o = new OpcionesDeLanzamiento { Raiz = @"C:\coop\raiz", Usuario = @"C:\coop\usuario", Plantillas = @"C:\coop\plantillas", AgenteDll = @"C:\coop\a.dll" };
        Assert.Equal("0x800000001", o.Entorno["SHIM_MCCOMPAT"]);
        Assert.Same(OpcionesDeLanzamiento.EntornoGrafico, o.Entorno);
        Assert.Equal("0x800000001", (o with { Semilla = 7 }).Entorno["SHIM_MCCOMPAT"]);
        Assert.Single(OpcionesDeLanzamiento.EntornoGrafico);                 // nada mas: el resto del entorno se hereda
    }

    [Fact]
    public void ElEntornoExtraLlegaAlProcesoJuntoConSuUserprofile()
    {
        string raiz = Carpeta("cwd"), usuario = Carpeta("usuario");
        string guion = Path.Combine(raiz, "entorno.cmd");
        File.WriteAllText(guion,
            "@echo off\r\n" +
            "> \"%~dp0salida.tmp\" echo [%SHIM_MCCOMPAT%]\r\n" +
            ">> \"%~dp0salida.tmp\" echo %USERPROFILE%\r\n" +
            "move /y \"%~dp0salida.tmp\" \"%~dp0salida.txt\" >nul\r\n");
        string cmd = Environment.GetEnvironmentVariable("ComSpec") ?? @"C:\Windows\System32\cmd.exe";
        using var p = ProcesoJuego.Lanzar(cmd, raiz, ["/c", guion], userProfile: usuario, entornoExtra: OpcionesDeLanzamiento.EntornoGrafico);
        string salida = Path.Combine(raiz, "salida.txt");
        var reloj = System.Diagnostics.Stopwatch.StartNew();
        while (!File.Exists(salida) && reloj.ElapsedMilliseconds < 8000) Thread.Sleep(50);
        Assert.True(File.Exists(salida), "el proceso de pega no escribio su salida");
        // El `move` de cmd deja salida.txt con su nombre nuevo un instante ANTES de cerrar el handle con que lo renombro: leerlo
        // justo entonces da «being used by another process» [MEDIDO 27-nov-2026 16:27:54: 1 de 6 vueltas de la suite]. Se lee
        // cuando el proceso de pega ya termino (no le queda nada abierto).
        Assert.True(p.CierreNormal(8000), "el proceso de pega no termino");
        string[] lineas = File.ReadAllLines(salida);
        Assert.Equal("[0x800000001]", lineas[0].Trim());
        Assert.Equal(usuario, lineas[1].Trim());
        // La variable viene de entornoExtra, no heredada: el proceso de las pruebas no la lleva.
        Assert.NotEqual("0x800000001", Environment.GetEnvironmentVariable("SHIM_MCCOMPAT"));
    }

    // ---- raiz espejo con el ejecutable de antes de una actualizacion -----------------------------------------------

    private static (string Raiz, string Juego) RaizYJuego(byte[] enRaiz, byte[] enJuego)
    {
        string b = Carpeta("raiz-y-juego");
        string raiz = Path.Combine(b, "raiz"), juego = Path.Combine(b, "juego");
        foreach (var (carpeta, bytes) in new[] { (raiz, enRaiz), (juego, enJuego) })
        {
            Directory.CreateDirectory(Path.Combine(carpeta, "_windowsnosteam", "win64"));
            File.WriteAllBytes(Path.Combine(carpeta, Instalacion.SubEjecutable), bytes);
            File.WriteAllText(Path.Combine(carpeta, "svn_revision.txt"), carpeta == raiz ? "vieja" : "nueva");
        }

        return (raiz, juego);
    }

    [Fact]
    public void UnaRaizConElEjecutableDeAntesSeVeYSePoneAlDiaSinBorrarNada()
    {
        var (raiz, juego) = RaizYJuego([1, 2, 3], [1, 2, 4]);
        string exeRaiz = Path.Combine(raiz, Instalacion.SubEjecutable), exeJuego = Path.Combine(juego, Instalacion.SubEjecutable);
        string shaViejo = Instalacion.Sha256(exeRaiz), shaJuego = Instalacion.Sha256(exeJuego);
        var fechaJuego = File.GetLastWriteTimeUtc(exeJuego);
        Assert.True(Instalacion.EjecutableViejo(raiz, juego));

        string apartado = Instalacion.RenovarEjecutable(raiz, juego);

        Assert.Equal("Darkest.exe." + shaViejo[..12], apartado);                      // compilacion desconocida: por su huella
        Assert.Equal(shaJuego, Instalacion.Sha256(exeRaiz));                          // el nuevo, en su sitio
        Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(exeRaiz)!, apartado))); // el viejo, apartado
        Assert.Equal(new byte[] { 1, 2, 4 }, File.ReadAllBytes(exeJuego));            // el juego, intacto
        Assert.Equal(fechaJuego, File.GetLastWriteTimeUtc(exeJuego));
        Assert.Equal("vieja", File.ReadAllText(Path.Combine(raiz, "svn_revision.txt"))); // lo demas de la raiz no se toca
        Assert.False(Instalacion.EjecutableViejo(raiz, juego));
        Assert.Equal(new[] { "Darkest.exe", apartado }.Order(StringComparer.Ordinal),
            Directory.GetFiles(Path.GetDirectoryName(exeRaiz)!).Select(Path.GetFileName).Order(StringComparer.Ordinal)); // ni temporales sueltos

        // Otra actualizacion con un ejecutable cuyo nombre de apartado ya existe: no se pisa, lleva la fecha detras.
        File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(exeRaiz)!, "Darkest.exe." + shaJuego[..12]), [7]);
        File.WriteAllBytes(exeJuego, [1, 2, 5]);
        string otro = Instalacion.RenovarEjecutable(raiz, juego);
        Assert.StartsWith("Darkest.exe." + shaJuego[..12] + "-", otro);
        Assert.Equal(new byte[] { 7 }, File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(exeRaiz)!, "Darkest.exe." + shaJuego[..12])));
        Assert.Equal(new byte[] { 1, 2, 5 }, File.ReadAllBytes(exeRaiz));
    }

    [Fact]
    public void ConElMismoEjecutableOSinUnoDeLosDosNoHayNadaQueRenovar()
    {
        var (raiz, juego) = RaizYJuego([1, 2, 3], [1, 2, 3]);
        Assert.False(Instalacion.EjecutableViejo(raiz, juego));
        Assert.False(Instalacion.EjecutableViejo(raiz, Path.Combine(juego, "no-existe")));
        Assert.False(Instalacion.EjecutableViejo(Path.Combine(raiz, "no-existe"), juego));
        Assert.Throws<FalloNativo>(() => Instalacion.RenovarEjecutable(raiz, Path.Combine(juego, "no-existe")));
        Assert.Throws<FalloNativo>(() => Instalacion.RenovarEjecutable(Path.Combine(raiz, "no-existe"), juego));
    }

    [Fact]
    public void ConElEjecutableDeLaRaizAbiertoNoSeCambiaNada()
    {
        var (raiz, juego) = RaizYJuego([1, 2, 3], [4, 5, 6]);
        string exeRaiz = Path.Combine(raiz, Instalacion.SubEjecutable);
        using (new FileStream(exeRaiz, FileMode.Open, FileAccess.Read, FileShare.Read))   // como el juego en marcha: no se deja mover
            Assert.ThrowsAny<IOException>(() => Instalacion.RenovarEjecutable(raiz, juego));
        Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(exeRaiz));
        Assert.Equal(new[] { "Darkest.exe" }, Directory.GetFiles(Path.GetDirectoryName(exeRaiz)!).Select(Path.GetFileName)); // ni apartado ni temporal
    }

    /// <summary>[Revision del port, MEDIDO por el revisor con una copia viva de PING.EXE] Windows SI deja renombrar el ejecutable
    /// de un proceso en marcha (solo no deja borrarlo): la prueba de arriba, con un FileStream que no comparte nada, no es como
    /// el sistema tiene abierto un juego en marcha. Aqui, con un proceso DE VERDAD corriendo desde el ejecutable de la raiz
    /// (una copia de PING.EXE, ~2 s contra 127.0.0.1): ni se aparta ni se cambia nada, y el error dice que esta en uso.</summary>
    [Fact]
    public void ConUnProcesoEnMarchaDesdeLaRaizNoSeApartaNiSeCambiaNada()
    {
        string ping = Path.Combine(Environment.SystemDirectory, "PING.EXE");
        if (!File.Exists(ping)) return;                                              // sin el programa de pega no hay nada que medir
        var (raiz, juego) = RaizYJuego([1], [2]);
        string exeRaiz = Path.Combine(raiz, Instalacion.SubEjecutable);
        File.Copy(ping, exeRaiz, overwrite: true);
        byte[] original = File.ReadAllBytes(exeRaiz);
        using var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exeRaiz, "-n 3 127.0.0.1")
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true })!;
        try
        {
            Thread.Sleep(200);
            Assert.False(p.HasExited, "el proceso de pega acabo antes de medir");
            var e1 = Assert.ThrowsAny<IOException>(() => Instalacion.RenovarEjecutable(raiz, juego));
            Assert.Contains("en uso", e1.Message);
            Assert.ThrowsAny<IOException>(() => Instalacion.RenovarCopia(raiz, juego));
            Assert.False(p.HasExited, "el proceso de pega acabo a media prueba: la medida no vale");
            Assert.Equal(original, File.ReadAllBytes(exeRaiz));
            Assert.Equal(new[] { "Darkest.exe" }, Directory.GetFiles(Path.GetDirectoryName(exeRaiz)!).Select(Path.GetFileName)); // ni apartado ni temporal
            Assert.Equal("vieja", File.ReadAllText(Path.Combine(raiz, "svn_revision.txt")));
        }
        finally
        {
            p.StandardOutput.ReadToEnd();
            p.WaitForExit(15000);                                                    // acaba solo (-n 3); nunca se mata
        }

        // Ya sin el proceso, la puesta al dia entera si se hace.
        Assert.True(Instalacion.CopiaVieja(raiz, juego));
        Assert.Equal(2, Instalacion.RenovarCopia(raiz, juego).Count);
        Assert.Equal(new byte[] { 2 }, File.ReadAllBytes(exeRaiz));
    }

    /// <summary>[Revision del port] La puesta al dia ENTERA de una raiz: el ejecutable y los ficheros sueltos que copia
    /// (`svn_revision.txt` cambio con la actualizacion del 4-nov-2026), lo viejo apartado con el sufijo del ejecutable (o por
    /// su huella si el ejecutable ya estaba al dia), lo nuevo del juego copiado, y lo que no viene del juego sin tocar.</summary>
    [Fact]
    public void LaPuestaAlDiaEnteraLlevaTambienLosFicherosSueltos()
    {
        var (raiz, juego) = RaizYJuego([1, 2, 3], [1, 2, 4]);
        File.WriteAllText(Path.Combine(juego, "nuevo.txt"), "solo en el juego nuevo");
        File.WriteAllText(Path.Combine(juego, "app.log"), "registro del dueno");          // no se lleva nunca
        File.WriteAllText(Path.Combine(raiz, "instancia.json"), "de la raiz");             // no es del juego: no se toca
        string shaViejo = Instalacion.Sha256(Path.Combine(raiz, Instalacion.SubEjecutable));
        Assert.Equal(new[] { "nuevo.txt", "svn_revision.txt" }, Instalacion.SueltosViejos(raiz, juego));
        Assert.True(Instalacion.CopiaVieja(raiz, juego));

        var apartados = Instalacion.RenovarCopia(raiz, juego);

        string sufijo = shaViejo[..12];
        Assert.Equal(new[] { Path.Combine("_windowsnosteam", "win64", "Darkest.exe." + sufijo), "svn_revision.txt." + sufijo }, apartados);
        Assert.Equal("nueva", File.ReadAllText(Path.Combine(raiz, "svn_revision.txt")));
        Assert.Equal("vieja", File.ReadAllText(Path.Combine(raiz, "svn_revision.txt." + sufijo)));
        Assert.Equal("solo en el juego nuevo", File.ReadAllText(Path.Combine(raiz, "nuevo.txt")));
        Assert.Equal("de la raiz", File.ReadAllText(Path.Combine(raiz, "instancia.json")));
        Assert.False(File.Exists(Path.Combine(raiz, "app.log")));
        Assert.Equal("nueva", File.ReadAllText(Path.Combine(juego, "svn_revision.txt")));    // el juego, intacto
        Assert.False(Instalacion.CopiaVieja(raiz, juego));
        Assert.Empty(Instalacion.RenovarCopia(raiz, juego));
        Assert.DoesNotContain(Directory.GetFiles(raiz).Select(Path.GetFileName), n => n!.Contains(".nuevo-", StringComparison.Ordinal));   // ni temporales

        // Solo la version cambia (el ejecutable ya al dia): se aparta por su propia huella.
        File.WriteAllText(Path.Combine(juego, "svn_revision.txt"), "otra");
        string shaSvn = Instalacion.Sha256(Path.Combine(raiz, "svn_revision.txt"));
        Assert.False(Instalacion.EjecutableViejo(raiz, juego));
        Assert.Equal(new[] { "svn_revision.txt." + shaSvn[..12] }, Instalacion.RenovarCopia(raiz, juego));
        Assert.Equal("otra", File.ReadAllText(Path.Combine(raiz, "svn_revision.txt")));
    }

    /// <summary>Con los dos ejecutables de verdad (copias en una carpeta temporal; el juego y el laboratorio solo se leen): el
    /// viejo se aparta con el numero de su compilacion, como hizo el laboratorio con sus raices (`Darkest.exe.25463639`).</summary>
    [Fact]
    public void ConLosEjecutablesDeVerdadElViejoSeApartaConSuBuild()
    {
        string viejo = Rutas.ExeDe("P") + ".25463639", nuevo = Path.Combine(Rutas.JuegoReal, Instalacion.SubEjecutable);
        if (!File.Exists(viejo) || !File.Exists(nuevo)) return;                     // sin laboratorio no hay nada que medir
        if (Instalacion.Sha256(viejo) != ShaViejo || Compilaciones.Buscar(Instalacion.Sha256(nuevo)) is null) return;
        string b = Carpeta("de-verdad");
        string raiz = Path.Combine(b, "raiz");
        Directory.CreateDirectory(Path.Combine(raiz, "_windowsnosteam", "win64"));
        File.Copy(viejo, Path.Combine(raiz, Instalacion.SubEjecutable));
        try
        {
            Assert.True(Instalacion.EjecutableViejo(raiz, Rutas.JuegoReal));
            Assert.Equal("Darkest.exe.25463639", Instalacion.RenovarEjecutable(raiz, Rutas.JuegoReal));
            Assert.Same(Compilaciones.Buscar(Instalacion.Sha256(nuevo)), Compilaciones.DeEjecutable(Path.Combine(raiz, Instalacion.SubEjecutable)));
        }
        finally { try { Directory.Delete(b, true); } catch { /* limpieza de la copia temporal */ } }
    }

    // ---- [28-nov-2026, seguimiento del port] las carpetas que la raiz COPIA enteras (_windows, _windowsnosteam) ----------

    private static void Escribir(string carpeta, string relativa, byte[] bytes)
    {
        string f = Path.Combine(carpeta, relativa);
        Directory.CreateDirectory(Path.GetDirectoryName(f)!);
        File.WriteAllBytes(f, bytes);
    }

    private static string ShaDe(byte[] bytes) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant();

    /// <summary>Rutas relativas, tamanos y contenido de una carpeta (para ver que no se ha tocado).</summary>
    private static string Contenido(string carpeta) => string.Join("\n",
        Directory.GetFiles(carpeta, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal)
            .Select(f => Path.GetRelativePath(carpeta, f) + "|" + Instalacion.Sha256(f)));

    /// <summary>Enlace de directorio (mklink /J, como la raiz espejo), dentro de la carpeta temporal de la prueba.</summary>
    private static void Enlazar(string enlace, string objetivo)
    {
        var psi = new System.Diagnostics.ProcessStartInfo(Environment.GetEnvironmentVariable("ComSpec") ?? @"C:\Windows\System32\cmd.exe",
            $"/c mklink /J \"{enlace}\" \"{objetivo}\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        using var p = System.Diagnostics.Process.Start(psi)!;
        p.StandardOutput.ReadToEnd();
        p.StandardError.ReadToEnd();
        p.WaitForExit();
        Assert.True(p.ExitCode == 0 && Directory.Exists(enlace), "no pude crear el enlace de pega " + enlace);
    }

    /// <summary>Si Steam cambia una DLL de `_windowsnosteam\win64` (o de `_windows`, que la raiz tambien copia entera) o trae una
    /// carpeta nueva, la copia del dueno puesta al dia tiene que quedar como la de un amigo hecha de nuevo: se ve, se pone al
    /// dia apartando lo viejo con su huella (el ejecutable ya estaba al dia) o con el sufijo del ejecutable (si tambien
    /// cambio), y lo que falta se copia. Lo que la raiz tiene de mas, el registro y el juego no se tocan.</summary>
    [Fact]
    public void LasDllDeLasCarpetasCopiadasSeVenYSePonenAlDia()
    {
        var (raiz, juego) = RaizYJuego([1, 2, 3], [1, 2, 3]);                       // el ejecutable, igual
        File.WriteAllText(Path.Combine(raiz, "svn_revision.txt"), "nueva");           // la version, igual
        string w64 = Path.Combine("_windowsnosteam", "win64");
        Escribir(juego, Path.Combine(w64, "SDL2.dll"), [9, 9]);                       // mismo tamano, otro contenido
        Escribir(raiz, Path.Combine(w64, "SDL2.dll"), [8, 8]);
        Escribir(juego, Path.Combine(w64, "fmod.dll"), [1]);                          // otro tamano
        Escribir(raiz, Path.Combine(w64, "fmod.dll"), [1, 2]);
        Escribir(juego, Path.Combine(w64, "fmodstudio.dll"), [4]);                    // igual: no se toca
        Escribir(raiz, Path.Combine(w64, "fmodstudio.dll"), [4]);
        Escribir(juego, Path.Combine("_windows", "win32", "tools", "x.dat"), [5]);   // carpeta que la raiz no tiene
        Escribir(juego, Path.Combine("_windows", "win64", "app.log"), [6]);           // un registro: no es una actualizacion
        Escribir(raiz, Path.Combine("_windows", "win64", "app.log"), [7]);
        Escribir(raiz, Path.Combine(w64, "Darkest.exe.25463639"), [0]);              // lo apartado otra vez: no cuenta
        string antesJuego = Contenido(juego);
        Assert.False(Instalacion.EjecutableViejo(raiz, juego));
        Assert.Empty(Instalacion.SueltosViejos(raiz, juego));
        Assert.True(Instalacion.CopiaVieja(raiz, juego));

        var apartados = Instalacion.RenovarCopia(raiz, juego);

        Assert.Equal(new[] { Path.Combine(w64, "SDL2.dll." + ShaDe([8, 8])[..12]), Path.Combine(w64, "fmod.dll." + ShaDe([1, 2])[..12]) }, apartados);
        Assert.Equal(new byte[] { 9, 9 }, File.ReadAllBytes(Path.Combine(raiz, w64, "SDL2.dll")));
        Assert.Equal(new byte[] { 8, 8 }, File.ReadAllBytes(Path.Combine(raiz, apartados[0])));
        Assert.Equal(new byte[] { 1 }, File.ReadAllBytes(Path.Combine(raiz, w64, "fmod.dll")));
        Assert.Equal(new byte[] { 1, 2 }, File.ReadAllBytes(Path.Combine(raiz, apartados[1])));
        Assert.Equal(new byte[] { 5 }, File.ReadAllBytes(Path.Combine(raiz, "_windows", "win32", "tools", "x.dat")));
        Assert.Equal(new byte[] { 7 }, File.ReadAllBytes(Path.Combine(raiz, "_windows", "win64", "app.log")));
        Assert.Equal(new byte[] { 0 }, File.ReadAllBytes(Path.Combine(raiz, w64, "Darkest.exe.25463639")));
        Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(Path.Combine(raiz, Instalacion.SubEjecutable)));
        Assert.Equal(antesJuego, Contenido(juego));                                   // el juego, intacto
        Assert.False(Instalacion.CopiaVieja(raiz, juego));
        Assert.Empty(Instalacion.RenovarCopia(raiz, juego));
        Assert.DoesNotContain(Directory.GetFiles(raiz, "*", SearchOption.AllDirectories), f => f.Contains(".nuevo-", StringComparison.Ordinal));

        // Otra actualizacion con el ejecutable Y una DLL: la DLL vieja lleva el sufijo del ejecutable viejo.
        Escribir(juego, Instalacion.SubEjecutable, [1, 2, 4]);
        Escribir(juego, Path.Combine(w64, "SDL2.dll"), [3, 3, 3]);
        string sufijo = ShaDe([1, 2, 3])[..12];
        Assert.Equal(new[] { Path.Combine(w64, "Darkest.exe." + sufijo), Path.Combine(w64, "SDL2.dll." + sufijo) }, Instalacion.RenovarCopia(raiz, juego));
        Assert.Equal(new byte[] { 3, 3, 3 }, File.ReadAllBytes(Path.Combine(raiz, w64, "SDL2.dll")));
        Assert.Equal(new byte[] { 9, 9 }, File.ReadAllBytes(Path.Combine(raiz, w64, "SDL2.dll." + sufijo)));
        Assert.False(Instalacion.CopiaVieja(raiz, juego));
    }

    /// <summary>La raiz espejo esta llena de enlaces al juego REAL: la puesta al dia de las carpetas copiadas no entra en un
    /// enlace (ni del juego ni de la raiz: detras de uno de la raiz podria estar el juego del dueno) y no mira nada fuera de
    /// `_windows` y `_windowsnosteam` (las carpetas de datos van por enlace y no se copian).</summary>
    [Fact]
    public void LaPuestaAlDiaDeLasCarpetasCopiadasNoEntraEnEnlacesNiSaleDeEllas()
    {
        var (raiz, juego) = RaizYJuego([1, 2, 3], [1, 2, 3]);
        File.WriteAllText(Path.Combine(raiz, "svn_revision.txt"), "nueva");
        string b = Path.GetDirectoryName(raiz)!;
        string w64 = Path.Combine("_windowsnosteam", "win64");
        Escribir(juego, Path.Combine(w64, "SDL2.dll"), [2]);                          // lo unico que hay que poner al dia
        Escribir(raiz, Path.Combine(w64, "SDL2.dll"), [1]);
        // (a) Un enlace DENTRO del juego, a una carpeta de fuera: no se sigue ni se lleva.
        Escribir(b, Path.Combine("otra", "fuera.dll"), [3]);
        // (b) En la raiz, `_windowsnosteam\win32` es un enlace a otra carpeta (como si fuera el juego): no se toca nada detras.
        Escribir(juego, Path.Combine("_windowsnosteam", "win32", "fmod.dll"), [6]);
        Escribir(b, Path.Combine("ajena", "fmod.dll"), [5]);
        // (c) Fuera de las carpetas copiadas (una carpeta de datos con otra cosa en la raiz): no se mira.
        Escribir(juego, Path.Combine("heroes", "h.txt"), [7]);
        Escribir(raiz, Path.Combine("heroes", "h.txt"), [8]);
        string enlaceJuego = Path.Combine(juego, "_windows", "enlace"), enlaceRaiz = Path.Combine(raiz, "_windowsnosteam", "win32");
        Directory.CreateDirectory(Path.Combine(juego, "_windows"));
        Enlazar(enlaceJuego, Path.Combine(b, "otra"));
        Enlazar(enlaceRaiz, Path.Combine(b, "ajena"));
        try
        {
            string antesOtra = Contenido(Path.Combine(b, "otra")), antesAjena = Contenido(Path.Combine(b, "ajena"));
            Assert.True(Instalacion.CopiaVieja(raiz, juego));

            var apartados = Instalacion.RenovarCopia(raiz, juego);

            Assert.Equal(new[] { Path.Combine(w64, "SDL2.dll." + ShaDe([1])[..12]) }, apartados);
            Assert.Equal(new byte[] { 2 }, File.ReadAllBytes(Path.Combine(raiz, w64, "SDL2.dll")));
            Assert.False(Directory.Exists(Path.Combine(raiz, "_windows", "enlace")));    // (a)
            Assert.Equal(antesOtra, Contenido(Path.Combine(b, "otra")));
            Assert.Equal(antesAjena, Contenido(Path.Combine(b, "ajena")));                // (b)
            Assert.Equal(new byte[] { 8 }, File.ReadAllBytes(Path.Combine(raiz, "heroes", "h.txt")));   // (c)
            Assert.False(Instalacion.CopiaVieja(raiz, juego));
        }
        finally
        {
            // Se quitan los enlaces (sin recursion: solo el enlace) para que nadie atraviese la carpeta temporal despues.
            foreach (string e in new[] { enlaceJuego, enlaceRaiz }) try { Directory.Delete(e); } catch { /* se queda en %TEMP% */ }
        }
    }

    /// <summary>Con el juego de la raiz abierto sus DLL estan cargadas: si alguna de las que hay que cambiar esta en uso, no se
    /// toca NADA (tampoco el ejecutable, aunque este si se pudiera), para no dejar la copia a medias.</summary>
    [Fact]
    public void ConUnaDllDeLaCopiaEnUsoNoSeCambiaNada()
    {
        var (raiz, juego) = RaizYJuego([1, 2, 3], [1, 2, 4]);                        // el ejecutable tambien cambio
        string dll = Path.Combine(raiz, "_windowsnosteam", "win64", "SDL2.dll");
        Escribir(juego, Path.Combine("_windowsnosteam", "win64", "SDL2.dll"), [2]);
        Escribir(raiz, Path.Combine("_windowsnosteam", "win64", "SDL2.dll"), [1]);
        string antes = Contenido(raiz);
        using (new FileStream(dll, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))   // como una DLL cargada
            Assert.ThrowsAny<IOException>(() => Instalacion.RenovarCopia(raiz, juego));
        Assert.Equal(antes, Contenido(raiz));                                          // ni apartado, ni temporal, ni el exe
        Assert.Equal(3, Instalacion.RenovarCopia(raiz, juego).Count);                  // ya sin usar: exe, svn_revision y la DLL
        Assert.Equal(new byte[] { 2 }, File.ReadAllBytes(dll));
    }
}
