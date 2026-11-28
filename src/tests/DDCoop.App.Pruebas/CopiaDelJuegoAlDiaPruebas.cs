using DDCoop.App.Logica;
using DDCoop.Juego;

namespace DDCoop.App.Pruebas;

/// <summary>
/// [27-nov-2026] Cuando Steam actualiza el juego (el 4-nov-2026, a la 26437048), la copia de trabajo del juego del cooperativo
/// (raiz espejo) se queda con el ejecutable de ANTES: lo copio una vez y los datos van por enlace. La App lo dice al
/// comprobar y lo pone al dia al preparar (al crear o unirse, y en Instalar.bat): el ejecutable viejo se aparta con otro
/// nombre, el juego no se toca y nada se borra. Contra un juego de pega (<see cref="PreparacionDelJuegoPruebas.JuegoDePega"/>).
/// </summary>
public class CopiaDelJuegoAlDiaPruebas
{
    private static RutasDelJuego Rutas(string b, string juego, string plantillas, string agente) =>
        new(juego, Path.Combine(b, "datos", "juego", "raiz-espejo"), Path.Combine(b, "datos", "usuario-coop"), plantillas, agente,
            Path.Combine(b, "datos", "juego", "persist.options.json"));

    /// <summary>Prepara la copia desde el juego de pega y despues «actualiza Steam» el juego (otro ejecutable).</summary>
    private static (RutasDelJuego R, string Juego) PreparadaYActualizada(string nombre, bool porSteam = false)
    {
        var b = Temporal.Nueva(nombre);
        var juego = PreparacionDelJuegoPruebas.JuegoDePega(Path.Combine(b, "DarkestDungeon"));
        var (plantillas, agente) = PreparacionDelJuegoPruebas.PiezasDelCooperativo(b);
        var r = Rutas(b, juego, plantillas, agente);
        Assert.True(PreparacionDelJuego.Preparar(r, PreparacionDelJuegoPruebas.Entorno()).Listo);
        File.WriteAllBytes(Path.Combine(juego, Instalacion.SubEjecutable), [1, 2, 3, 4, 5]);   // la actualizacion
        return (porSteam ? r with { CarpetaJuego = "" } : r, juego);
    }

    /// <summary>Los ejecutables apartados junto al de la copia. (Ojo: el comodin «Darkest.exe.*» de Windows tambien casa con
    /// «Darkest.exe»; por eso se filtra a mano.)</summary>
    private static string[] Apartados(RutasDelJuego r) =>
        Directory.GetFiles(Path.GetDirectoryName(r.Ejecutable)!).Where(f => Path.GetFileName(f).StartsWith("Darkest.exe.", StringComparison.OrdinalIgnoreCase)).ToArray();

    [Fact]
    public void Comprobar_dice_que_la_copia_tiene_el_juego_de_antes_y_no_cambia_nada()
    {
        var (r, juego) = PreparadaYActualizada("copia-vieja-comprobar");
        var antes = PreparacionDelJuegoPruebas.Huella(r.RaizEspejo);
        var p = PreparacionDelJuego.Comprobar(r, PreparacionDelJuegoPruebas.Entorno());
        Assert.False(p.Listo);
        var texto = Assert.Single(p.Problemas);
        Assert.Contains("se ha actualizado", texto);
        Assert.Contains(r.RaizEspejo, texto);
        Assert.Contains("La App la pone al día sola", texto);
        Assert.Equal(antes, PreparacionDelJuegoPruebas.Huella(r.RaizEspejo));
        Assert.Equal(new byte[] { 1, 2, 3, 4 }, File.ReadAllBytes(r.Ejecutable));
        Assert.True(Instalacion.EjecutableViejo(r.RaizEspejo, juego));
    }

    [Fact]
    public void Preparar_la_pone_al_dia_aparta_el_viejo_y_no_toca_el_juego()
    {
        var (r, juego) = PreparadaYActualizada("copia-vieja-preparar");
        var huellaJuego = PreparacionDelJuegoPruebas.Huella(juego);
        var p = PreparacionDelJuego.Preparar(r, PreparacionDelJuegoPruebas.Entorno());
        Assert.True(p.Listo, p.Resumen);
        var hecho = Assert.Single(p.Hecho, h => h.StartsWith(PreparacionDelJuego.EjecutablePuestoAlDia, StringComparison.Ordinal));
        Assert.Contains(juego, hecho);
        Assert.Contains("tu juego no se ha tocado", hecho);
        Assert.Equal(new byte[] { 1, 2, 3, 4, 5 }, File.ReadAllBytes(r.Ejecutable));            // el nuevo
        var apartado = Assert.Single(Apartados(r));
        Assert.Equal(new byte[] { 1, 2, 3, 4 }, File.ReadAllBytes(apartado));                    // el viejo, al lado
        Assert.Contains(Path.GetFileName(apartado), hecho);
        Assert.Equal(huellaJuego, PreparacionDelJuegoPruebas.Huella(juego));                     // el juego, intacto
        Assert.Equal("28063", File.ReadAllText(Path.Combine(r.RaizEspejo, "svn_revision.txt"))); // lo demas, como estaba

        // Una segunda vez ya no hay nada que poner al dia.
        var otra = PreparacionDelJuego.Preparar(r, PreparacionDelJuegoPruebas.Entorno());
        Assert.True(otra.Listo, otra.Resumen);
        Assert.Empty(otra.Hecho);
        Assert.Single(Apartados(r));
    }

    /// <summary>[Revision del port] La actualizacion del 4-nov-2026 cambio tambien `svn_revision.txt` (el numero de version que
    /// el juego escribe en sus partidas). La copia puesta al dia tiene que quedar como una hecha de nuevo: los dos nuevos y los
    /// dos viejos apartados.</summary>
    [Fact]
    public void Preparar_pone_al_dia_tambien_svn_revision_y_aparta_el_viejo()
    {
        var (r, juego) = PreparadaYActualizada("copia-vieja-svn");
        File.WriteAllText(Path.Combine(juego, "svn_revision.txt"), "28064");                    // la actualizacion, entera
        var huellaJuego = PreparacionDelJuegoPruebas.Huella(juego);
        var p = PreparacionDelJuego.Preparar(r, PreparacionDelJuegoPruebas.Entorno());
        Assert.True(p.Listo, p.Resumen);
        var hecho = Assert.Single(p.Hecho, h => h.StartsWith(PreparacionDelJuego.EjecutablePuestoAlDia, StringComparison.Ordinal));
        Assert.Equal(new byte[] { 1, 2, 3, 4, 5 }, File.ReadAllBytes(r.Ejecutable));
        Assert.Equal("28064", File.ReadAllText(Path.Combine(r.RaizEspejo, "svn_revision.txt")));
        var apartado = Assert.Single(Apartados(r));
        string svnApartado = "svn_revision.txt." + Path.GetFileName(apartado)["Darkest.exe.".Length..];   // mismo sufijo que el exe
        Assert.Equal("28063", File.ReadAllText(Path.Combine(r.RaizEspejo, svnApartado)));
        Assert.Contains(svnApartado, hecho);
        Assert.Equal(huellaJuego, PreparacionDelJuegoPruebas.Huella(juego));
        Assert.Empty(Instalacion.SueltosViejos(r.RaizEspejo, juego));
        Assert.False(Instalacion.CopiaVieja(r.RaizEspejo, juego));
    }

    /// <summary>[Revision del port] El caso de las copias que ya puso al dia la version anterior (solo el ejecutable): el
    /// programa ya es el nuevo pero `svn_revision.txt` sigue siendo el viejo. Antes nadie lo veia (la copia se daba por al
    /// dia para siempre); ahora Comprobar lo dice y Preparar lo completa.</summary>
    [Fact]
    public void Una_copia_con_el_programa_nuevo_y_svn_revision_viejo_se_ve_y_se_completa()
    {
        var (r, juego) = PreparadaYActualizada("copia-svn-sola");
        File.WriteAllBytes(Path.Combine(juego, Instalacion.SubEjecutable), [1, 2, 3, 4]);       // el programa, igual
        File.WriteAllText(Path.Combine(juego, "svn_revision.txt"), "28064");                    // solo cambia la version
        Assert.False(Instalacion.EjecutableViejo(r.RaizEspejo, juego));
        Assert.Equal(new[] { "svn_revision.txt" }, Instalacion.SueltosViejos(r.RaizEspejo, juego));

        var c = PreparacionDelJuego.Comprobar(r, PreparacionDelJuegoPruebas.Entorno());
        Assert.Contains(c.Problemas, x => x.Contains("se ha actualizado", StringComparison.Ordinal) && x.Contains("número de versión", StringComparison.Ordinal));
        Assert.Equal("28063", File.ReadAllText(Path.Combine(r.RaizEspejo, "svn_revision.txt")));   // comprobar no cambia nada

        var p = PreparacionDelJuego.Preparar(r, PreparacionDelJuegoPruebas.Entorno());
        Assert.True(p.Listo, p.Resumen);
        Assert.Contains(p.Hecho, h => h.StartsWith(PreparacionDelJuego.EjecutablePuestoAlDia, StringComparison.Ordinal));
        Assert.Equal("28064", File.ReadAllText(Path.Combine(r.RaizEspejo, "svn_revision.txt")));
        var viejos = Directory.GetFiles(r.RaizEspejo).Where(f => Path.GetFileName(f).StartsWith("svn_revision.txt.", StringComparison.Ordinal))
            .Select(f => File.ReadAllText(f)).ToArray();
        Assert.Equal(new[] { "28063" }, viejos);                                                  // el viejo, apartado
        Assert.Empty(Apartados(r));                                                               // el programa no se toco
        Assert.False(Instalacion.CopiaVieja(r.RaizEspejo, juego));
    }

    /// <summary>[28-nov-2026, seguimiento del port] La promesa de arriba tambien con las DLL: la copia COPIA enteras `_windows` y
    /// `_windowsnosteam` (con `SDL2.dll` y `fmod*.dll`). Si Steam cambia una DLL o trae una nueva, Comprobar lo dice sin tocar
    /// nada, y tras Preparar la copia del dueno tiene en esas carpetas lo mismo que una hecha de nuevo desde su juego (lo viejo,
    /// apartado al lado).</summary>
    [Fact]
    public void Preparar_deja_las_dll_como_en_una_copia_hecha_de_nuevo()
    {
        var b = Temporal.Nueva("copia-vieja-dll");
        var juego = PreparacionDelJuegoPruebas.JuegoDePega(Path.Combine(b, "DarkestDungeon"));
        var w64 = Path.Combine(juego, "_windowsnosteam", "win64");
        File.WriteAllBytes(Path.Combine(w64, "SDL2.dll"), [1]);
        var (plantillas, agente) = PreparacionDelJuegoPruebas.PiezasDelCooperativo(b);
        var r = Rutas(b, juego, plantillas, agente);
        Assert.True(PreparacionDelJuego.Preparar(r, PreparacionDelJuegoPruebas.Entorno()).Listo);
        File.WriteAllBytes(Path.Combine(w64, "SDL2.dll"), [2, 2]);                               // la actualizacion: solo DLL
        File.WriteAllBytes(Path.Combine(w64, "fmod.dll"), [3]);
        var antes = PreparacionDelJuegoPruebas.Huella(r.RaizEspejo);

        var c = PreparacionDelJuego.Comprobar(r, PreparacionDelJuegoPruebas.Entorno());
        Assert.Contains(c.Problemas, x => x.Contains("se ha actualizado", StringComparison.Ordinal));
        Assert.Equal(antes, PreparacionDelJuegoPruebas.Huella(r.RaizEspejo));                   // comprobar no cambia nada

        var p = PreparacionDelJuego.Preparar(r, PreparacionDelJuegoPruebas.Entorno());
        Assert.True(p.Listo, p.Resumen);
        Assert.Contains(p.Hecho, h => h.StartsWith(PreparacionDelJuego.EjecutablePuestoAlDia, StringComparison.Ordinal));
        var nueva = r with { RaizEspejo = Path.Combine(b, "datos", "juego", "raiz-espejo-nueva") };
        Assert.True(PreparacionDelJuego.Preparar(nueva, PreparacionDelJuegoPruebas.Entorno()).Listo);
        foreach (var carpeta in Instalacion.CarpetasACopiar)
            foreach (var f in Directory.GetFiles(Path.Combine(nueva.RaizEspejo, carpeta), "*", SearchOption.AllDirectories))
                Assert.Equal(File.ReadAllBytes(f), File.ReadAllBytes(Path.Combine(r.RaizEspejo, Path.GetRelativePath(nueva.RaizEspejo, f))));
        Assert.Equal(new byte[] { 1 }, File.ReadAllBytes(Assert.Single(Directory.GetFiles(Path.GetDirectoryName(r.Ejecutable)!),
            f => Path.GetFileName(f).StartsWith("SDL2.dll.", StringComparison.Ordinal))));                    // el viejo, al lado
        Assert.False(Instalacion.CopiaVieja(r.RaizEspejo, juego));
    }

    [Fact]
    public void Tambien_con_el_juego_que_encuentra_Steam()
    {
        var (r, juego) = PreparadaYActualizada("copia-vieja-steam", porSteam: true);
        Assert.Contains(PreparacionDelJuego.Comprobar(r, PreparacionDelJuegoPruebas.Entorno(detectado: juego)).Problemas, x => x.Contains("se ha actualizado", StringComparison.Ordinal));
        var p = PreparacionDelJuego.Preparar(r, PreparacionDelJuegoPruebas.Entorno(detectado: juego));
        Assert.True(p.Listo, p.Resumen);
        Assert.Equal(new byte[] { 1, 2, 3, 4, 5 }, File.ReadAllBytes(r.Ejecutable));
        // Sin juego que mirar (ni carpeta ni Steam), no se compara: la copia se deja como esta.
        File.WriteAllBytes(Path.Combine(juego, Instalacion.SubEjecutable), [9]);
        Assert.True(PreparacionDelJuego.Comprobar(r, PreparacionDelJuegoPruebas.Entorno(detectado: null)).Problemas.All(x => !x.Contains("se ha actualizado", StringComparison.Ordinal)));
    }

    [Fact]
    public void Con_el_juego_del_cooperativo_abierto_se_dice_que_lo_cierre_y_no_se_cambia_nada()
    {
        var (r, _) = PreparadaYActualizada("copia-vieja-abierta");
        using (new FileStream(r.Ejecutable, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var p = PreparacionDelJuego.Preparar(r, PreparacionDelJuegoPruebas.Entorno());
            Assert.False(p.Listo);
            Assert.Contains(p.Problemas, x => x.Contains("no pude poner al día", StringComparison.Ordinal) && x.Contains("Cierra el juego del cooperativo", StringComparison.Ordinal));
        }

        Assert.Equal(new byte[] { 1, 2, 3, 4 }, File.ReadAllBytes(r.Ejecutable));
        Assert.Equal(new[] { "Darkest.exe" }, Directory.GetFiles(Path.GetDirectoryName(r.Ejecutable)!).Select(f => Path.GetFileName(f)));   // ni apartado ni temporal
    }

    [Fact]
    public void Instalar_bat_pone_al_dia_la_copia_de_una_instalacion_anterior()
    {
        var b = Temporal.Nueva("copia-vieja-instalar");
        var juego = PreparacionDelJuegoPruebas.JuegoDePega(Path.Combine(b, "DarkestDungeon"));
        var paquete = Path.Combine(b, "DDCoop-para-amigos");
        var app = Path.Combine(paquete, "app");
        Directory.CreateDirectory(app);
        foreach (var pieza in InstalacionDelAmigo.PiezasDeLaApp) File.WriteAllBytes(Path.Combine(app, pieza), [1]);
        PreparacionDelJuegoPruebas.PiezasDelCooperativo(app);
        var o = new OpcionesDeInstalacion { Paquete = paquete, Juego = juego, Destino = Path.Combine(b, "DDCoop-Darkest"), AccesoEnEscritorio = false };
        var primera = InstalacionDelAmigo.Instalar(o, PreparacionDelJuegoPruebas.Entorno(), () => "9.0.20", (_, _, _, _) => { });
        Assert.True(primera.Listo, InstalacionDelAmigo.Contar(primera));

        File.WriteAllBytes(Path.Combine(juego, Instalacion.SubEjecutable), [1, 2, 3, 4, 5]);   // Steam actualiza el juego
        var segunda = InstalacionDelAmigo.Instalar(o, PreparacionDelJuegoPruebas.Entorno(), () => "9.0.20", (_, _, _, _) => { });
        Assert.True(segunda.Listo, InstalacionDelAmigo.Contar(segunda));
        Assert.Contains(segunda.Hecho, h => h.StartsWith(PreparacionDelJuego.EjecutablePuestoAlDia, StringComparison.Ordinal));
        Assert.DoesNotContain(segunda.Hecho, h => h.Contains("se deja como está", StringComparison.Ordinal));   // no se contradice
        Assert.Equal(new byte[] { 1, 2, 3, 4, 5 }, File.ReadAllBytes(segunda.Rutas!.Ejecutable));
    }
}
