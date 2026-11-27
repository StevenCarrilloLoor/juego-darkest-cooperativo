using Xunit;

namespace DDCoop.Juego.Pruebas;

/// <summary>
/// [E2] La TABLA POR COMPILACION (clave = SHA-256 del ejecutable) y el lanzador del cooperativo, sin abrir el
/// juego: los numeros medidos estan en la fila del ejecutable sin Steam 25463639, la configuracion del agente sale
/// de ahi, y con un ejecutable que no esta en la tabla el lanzador SE NIEGA diciendo por que.
/// </summary>
public class CompilacionesPruebas
{
    private const string ShaSinSteam = "90c6d3c14c3f8984276c56e283d555ff61d7e95cc5da37bfdbab06ec86280b05";

    private static string Carpeta(string nombre)
    {
        string c = Path.Combine(Path.GetTempPath(), "ddcoop-pruebas", "compilaciones-" + Guid.NewGuid().ToString("N"), nombre);
        Directory.CreateDirectory(c);
        return c;
    }

    [Fact]
    public void LaFilaDelSinSteam25463639TraeLoMedidoEnElLaboratorio()
    {
        var c = Compilaciones.Buscar(ShaSinSteam);
        Assert.NotNull(c);
        Assert.Same(Compilaciones.SinSteam25463639, c);
        Assert.Same(c, Compilaciones.Buscar(ShaSinSteam.ToUpperInvariant()));
        Assert.Equal((25463639, "_windowsnosteam"), (c.BuildSteam, c.Variante));
        Assert.Equal(0x2AA4458, c.RvaRules);
        Assert.Equal("2AA4458", c.Generadores["rules"]);
        Assert.Equal("2A35CF0", c.Generadores["presentacion"]);
        Assert.Equal("2AA4478", c.Generadores["anonimo"]);
        Assert.Equal("1158040+4B90", c.Generadores["battle"]);
        // [E3b] Los NUEVE parches «usar presentacion» verificados en vivo por el laboratorio (B-1): el de andar y ocho mas.
        Assert.Equal(9, c.Parches.Count);
        var parche = c.Parches[0];
        Assert.Equal((0x73B254L, "4533C0", "41B001"), (parche.Rva, parche.AntesHex, parche.DespuesHex));
        Assert.Equal(new byte[] { 0x45, 0x33, 0xC0 }, parche.Antes);
        Assert.Equal(new byte[] { 0x41, 0xB0, 0x01 }, parche.Despues);
        Assert.Equal(new long[] { 0x73B254, 0x7545F7, 0x7625DC, 0x7626A3, 0x762770, 0x762565, 0x762629, 0x7626F6, 0x594E91 }, c.Parches.Select(p => p.Rva).ToArray());
        Assert.All(c.Parches, p => Assert.Equal(p.Antes.Length, p.Despues.Length));
        Assert.Equal(new[] { 3, 3, 3, 3, 3, 12, 12, 12, 3 }, c.Parches.Select(p => p.Antes.Length).ToArray());
        Assert.Equal(9, c.Parches.Select(p => p.Nombre).Distinct().Count());

        // [E3b] El mapa de memoria del combate: solo lo verificado en vivo (vivo-verificado.json).
        Assert.True(c.TieneCombate);
        Assert.Equal((29, 30, 34), (c.BsElige, c.BsObjetivo, c.BsDespues));
        Assert.Equal("1158040", c.Mapa["raid"]);
        Assert.Equal(("4B20", "4938", "48B8", "4968", "4940"), (c.Mapa["estado"], c.Mapa["indice"], c.Mapa["turnos"], c.Mapa["directo"], c.Mapa["ronda"]));
        Assert.Equal(("E5EFA0", "E7D978", "130C", "12B0"), (c.Mapa["vt_heroe"], c.Mapa["vt_monstruo"], c.Mapa["id_heroe"], c.Mapa["guid_monstruo"]));
        Assert.Equal(("8E0", "8F0", "1018"), (c.Mapa["habilidad"], c.Mapa["objetivos"], c.Mapa["mascara"]));
        Assert.DoesNotContain("4FB8", c.Mapa.Values);                // Raid+0x4FB8 esta REFUTADA: no entra

        // Lo que se le pasa a Entrada.Iniciar del agente (ademas de tuberia y registro).
        string configuracion = c.ConfiguracionDelAgente();
        Assert.StartsWith("rules=2AA4458;azar_anonimo=2AA4478;azar_battle=1158040+4B90;azar_presentacion=2A35CF0;mapa_app=2A35DB8;mapa_arena=2A34C8B;", configuracion);
        Assert.Contains(";mapa_raid=1158040;", configuracion);
        Assert.Contains(";mapa_bs_elige=1D;mapa_bs_objetivo=1E;", configuracion);
        Assert.EndsWith(";foco_fijo=1", configuracion);
        Assert.Equal(4 + c.Mapa.Count + 1, configuracion.Split(';').Length);
        Assert.EndsWith(";foco_fijo=0", c.ConfiguracionDelAgente(focoFijo: false));
        Assert.Null(Compilaciones.Buscar(new string('0', 64)));
    }

    [Fact]
    public void ElEjecutableDeLasRaicesDelLaboratorioEstaEnLaTabla()
    {
        string exe = Rutas.ExeDe("P");
        if (!File.Exists(exe)) return;                             // sin laboratorio no hay nada que medir
        // [27-nov-2026] Antes: Assert.Same(SinSteam25463639, ...). El laboratorio renovo P (y A, B, Q, F) con el ejecutable de
        // la 26437048 al actualizar Steam el juego. Lo que importa: que el cooperativo lo conozca y que sea el MISMO que el del
        // juego instalado (una raiz con el ejecutable de antes y los datos nuevos enlazados no es ninguna compilacion).
        var c = Compilaciones.DeEjecutable(exe);
        string delJuego = Path.Combine(Rutas.JuegoReal, Instalacion.SubEjecutable);
        if (File.Exists(delJuego)) Assert.Equal(Instalacion.Sha256(delJuego), c.Sha256);
    }

    [Fact]
    public void ConUnEjecutableQueNoEstaEnLaTablaSeNiegaYDicePorQue()
    {
        string raiz = Carpeta("raiz");
        string exe = Path.Combine(raiz, Instalacion.SubEjecutable);
        Directory.CreateDirectory(Path.GetDirectoryName(exe)!);
        File.WriteAllBytes(exe, new byte[] { 0x4D, 0x5A, 1, 2, 3 });   // "otro" Darkest.exe
        string sha = Instalacion.Sha256(exe);

        var ex = Assert.Throws<CompilacionDesconocida>(() => Compilaciones.DeEjecutable(exe));
        Assert.Contains(sha, ex.Message);
        Assert.Contains(ShaSinSteam, ex.Message);                   // dice cuales conoce
        Assert.Contains("no manejo este ejecutable", ex.Message);
        Assert.Throws<CompilacionDesconocida>(() => Compilaciones.DeEjecutable(Path.Combine(raiz, "no-existe.exe")));

        // El lanzador se niega ANTES de abrir nada (ni proceso ni registro): la raiz queda como estaba.
        var opciones = new OpcionesDeLanzamiento { Raiz = raiz, Usuario = Carpeta("usuario"), Plantillas = Carpeta("plantillas"), AgenteDll = "no-hace-falta.dll" };
        var antes = Directory.GetFileSystemEntries(raiz, "*", SearchOption.AllDirectories);
        Assert.Throws<CompilacionDesconocida>(() => LanzadorCooperativo.Lanzar(opciones));
        Assert.Equal(antes, Directory.GetFileSystemEntries(raiz, "*", SearchOption.AllDirectories));
        Assert.Throws<FalloNativo>(() => LanzadorCooperativo.Comprobar(opciones with { Raiz = Path.Combine(raiz, "no-existe") }));
    }

    [Fact]
    public void LasOpcionesDeLanzamientoDanRutasYArgumentos()
    {
        var o = new OpcionesDeLanzamiento
        {
            Raiz = @"C:\coop\raiz", Usuario = @"C:\coop\usuario", Plantillas = @"C:\coop\plantillas", AgenteDll = @"C:\coop\DDCoop.Agente.dll",
            Semilla = 12345, PosicionDeVentana = (6000, 200), ArgumentosExtra = ["-disable_monster_pre_loading"],
        };
        Assert.Equal(@"C:\coop\raiz\_windowsnosteam\win64\Darkest.exe", o.Ejecutable);
        Assert.Equal(@"C:\coop\usuario\Documents\Darkest\profile_0", o.CarpetaPerfil);
        Assert.Equal(@"C:\coop\raiz\app.log", o.RutaDelRegistro);
        Assert.Equal(new[] { "-randomseed", "12345", "-skipfeflowintro", "-enet_mp", "-window_pos", "6000", "200", "-disable_monster_pre_loading" }, o.Argumentos());
        Assert.Equal(new[] { "-skipfeflowintro", "-enet_mp" }, (o with { Semilla = null, PosicionDeVentana = null, ArgumentosExtra = [] }).Argumentos());
    }
}
