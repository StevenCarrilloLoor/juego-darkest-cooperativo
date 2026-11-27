using System.Globalization;
using System.Net;
using DDCoop.Blobs;

namespace DDCoop.App.Logica;

public enum ModoDeSala
{
    /// <summary>Crear la partida: este demonio es el anfitrion (Guardian) y escucha.</summary>
    Crear,

    /// <summary>Unirse a la partida de un anfitrion (ip:puerto).</summary>
    Unirse,
}

/// <summary>Que juego lleva el demonio de esta App.</summary>
public enum JuegoDeLaSala
{
    /// <summary>Sin juego: sala, paridad y partida compartida (lo de D1). El anfitrion publica su carpeta de partida.</summary>
    SinJuego,

    /// <summary>SOLO PRUEBAS: el juego de mentira determinista del demonio (<c>--juego-doble</c>). No es Darkest.</summary>
    Doble,

    /// <summary>[H5b] El juego real (<c>--juego-raiz</c>...): el demonio de la App lo lanza, carga el mod dentro y lo
    /// maneja; la App prepara antes la raiz espejo y el perfil (<see cref="PreparacionDelJuego"/>).</summary>
    Real,
}

/// <summary>Todo lo que hace falta para arrancar el demonio de esta maquina. Lo traduce a su linea de ordenes
/// <see cref="ArgumentosDelDemonio"/>; las opciones son las de <c>DDCoop.Demonio ayuda</c>.</summary>
public sealed record PlanDeSesion
{
    public ModoDeSala Modo { get; init; }

    /// <summary>Como te ven los demas (1 a 64 caracteres).</summary>
    public string Nombre { get; init; } = "";

    /// <summary><c>--datos</c>: carpeta PROPIA del demonio (identidad, registro, blobs, respaldos de la partida).</summary>
    public string CarpetaDeDatos { get; init; } = "";

    /// <summary><c>--perfil</c>: la carpeta profile_N de la partida cooperativa. El anfitrion la publica; los demas
    /// reciben ahi la del anfitrion (lo que hubiera lo aparta el demonio a <c>&lt;datos&gt;\respaldos-perfil</c>).</summary>
    public string CarpetaPerfil { get; init; } = "";

    /// <summary>[Crear] La ip de UN adaptador (la de ZeroTier para jugar con amigos; 127.0.0.1 solo este PC).</summary>
    public string IpEscucha { get; init; } = "127.0.0.1";

    /// <summary>[Crear] Puerto TCP (34333 por defecto; 0 = el sistema elige, solo para pruebas).</summary>
    public int Puerto { get; init; } = 34333;

    /// <summary>[Unirse] <c>ip:puerto</c> del anfitrion.</summary>
    public string Anfitrion { get; init; } = "";

    public string NombrePartida { get; init; } = "";

    public int MaxJugadores { get; init; } = 4;

    /// <summary>Para la paridad (solo lectura): raiz del juego (sus <c>dlc\</c> y <c>mods\</c>).</summary>
    public string CarpetaJuego { get; init; } = "";

    /// <summary>Para la paridad (solo lectura): ejecutable del juego.</summary>
    public string EjecutableJuego { get; init; } = "";

    /// <summary>Para la paridad (solo lectura): carpeta de Workshop.</summary>
    public string CarpetaWorkshop { get; init; } = "";

    /// <summary>[Crear, sin juego] Publicar la carpeta de partida nada mas arrancar.</summary>
    public bool PublicarAlArrancar { get; init; }

    public JuegoDeLaSala Juego { get; init; } = JuegoDeLaSala.SinJuego;

    /// <summary>[Doble] <c>menu</c> o <c>mazmorra</c>; vacio = mazmorra para el anfitrion y menu para quien se une
    /// (recibe la partida al entrar, como en E2).</summary>
    public string ModoDelDoble { get; init; } = "";

    /// <summary>[Doble] ids de plantel de la mazmorra simulada.</summary>
    public IReadOnlyList<int> HeroesDelDoble { get; init; } = [1, 2, 7, 8];

    /// <summary>[Crear] Plazo de turno y aviso (segundos; null = el del demonio, 180 y 60).</summary>
    public int? PlazoDeTurno { get; init; }

    public int? AvisoDeTurno { get; init; }

    /// <summary>El demonio se apaga solo pasado este tiempo (pruebas: que nada quede vivo si la prueba muere).</summary>
    public double? VidaMaxima { get; init; }

    /// <summary>[Crear, pruebas] La paridad no compara el ejecutable.</summary>
    public bool SinCompararEjecutable { get; init; }

    // --- [H5b] juego real (lo lanza el demonio con las opciones --juego-*) ---
    public string RaizEspejo { get; init; } = "";
    public string UsuarioCooperativo { get; init; } = "";
    public string Plantillas { get; init; } = "";
    public string AgenteDll { get; init; } = "";

    /// <summary><c>--juego-entrar</c>: entrar en la campana de la ranura nada mas abrir el juego (el anfitrion; quien se
    /// une entra cuando le llega la partida del anfitrion).</summary>
    public bool EntrarEnLaCampana { get; init; }

    /// <summary><c>--juego-ventana x,y</c> (vacio = donde la ponga Windows).</summary>
    public string VentanaDelJuego { get; init; } = "";

    /// <summary><c>--juego-semilla</c> (null = sin ella).</summary>
    public uint? SemillaDelJuego { get; init; }

    public bool EsAnfitrion => Modo == ModoDeSala.Crear;

    /// <summary>Lo que el anfitrion comparte con sus amigos: <c>ip:puerto</c>.</summary>
    public string DireccionParaCompartir => string.Create(CultureInfo.InvariantCulture, $"{IpEscucha}:{Puerto}");
}

/// <summary>Traduce un <see cref="PlanDeSesion"/> a la linea de ordenes del demonio y lo valida ANTES de lanzar,
/// con frases para una persona (el demonio valida otra vez y sale con codigo 1 si algo esta mal).</summary>
public static class ArgumentosDelDemonio
{
    public const string NombreDelEjecutable = "DDCoop.Demonio.exe";

    /// <summary>Lo que esta mal en el plan (vacio = se puede lanzar).</summary>
    public static IReadOnlyList<string> Validar(PlanDeSesion plan, IReadOnlyList<string>? raicesProhibidas = null)
    {
        var problemas = new List<string>();
        var nombre = plan.Nombre.Trim();
        if (nombre.Length is 0 or > 64) problemas.Add("Pon tu nombre (de 1 a 64 caracteres): es como te verán los demás.");
        else if (nombre.Contains('"')) problemas.Add("El nombre no puede llevar comillas.");

        if (string.IsNullOrWhiteSpace(plan.CarpetaDeDatos)) problemas.Add("Falta la carpeta de datos del demonio.");
        else if (CarpetasProhibidas.EstaProhibida(plan.CarpetaDeDatos, out var motivo, raicesProhibidas)) problemas.Add("Carpeta de datos: " + motivo);

        if (plan.CarpetaPerfil.Length > 0)
        {
            if (CarpetasProhibidas.EstaProhibida(plan.CarpetaPerfil, out var motivo, raicesProhibidas)) problemas.Add("Carpeta de la partida: " + motivo);
            else if (plan.CarpetaDeDatos.Length > 0 && CarpetasProhibidas.EsLaMismaODentro(Path.GetFullPath(plan.CarpetaDeDatos), Path.GetFullPath(plan.CarpetaPerfil)))
                problemas.Add("La carpeta de datos no puede estar dentro de la carpeta de la partida.");
        }

        if (plan.Modo == ModoDeSala.Crear)
        {
            if (!IPAddress.TryParse(plan.IpEscucha, out var ip)) problemas.Add($"«{plan.IpEscucha}» no es una dirección ip: elige un adaptador.");
            else if (ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.IPv6Any))
                problemas.Add("No se escucha en todas las interfaces: elige UN adaptador (el de ZeroTier para jugar con amigos).");
            if (plan.Puerto is < 0 or > 65535) problemas.Add("El puerto tiene que estar entre 1 y 65535.");
            if (plan.MaxJugadores is < 2 or > 4) problemas.Add("Jugadores: 2, 3 o 4.");
            if (plan.PublicarAlArrancar && plan.CarpetaPerfil.Length == 0) problemas.Add("Para publicar la partida hace falta su carpeta.");
        }
        else if (!EsDireccion(plan.Anfitrion))
        {
            problemas.Add("Escribe la dirección del anfitrión como ip:puerto (por ejemplo 10.147.17.5:34333).");
        }

        switch (plan.Juego)
        {
            case JuegoDeLaSala.Doble:
                if (plan.CarpetaPerfil.Length == 0) problemas.Add("El juego de mentira necesita una carpeta de partida.");
                if (plan.HeroesDelDoble.Count is 0 or > 4 || plan.HeroesDelDoble.Distinct().Count() != plan.HeroesDelDoble.Count)
                    problemas.Add("El juego de mentira lleva de 1 a 4 héroes distintos.");
                if (plan.ModoDelDoble is not ("" or "menu" or "mazmorra")) problemas.Add("Modo del juego de mentira: menu o mazmorra.");
                break;
            case JuegoDeLaSala.Real:
                if (plan.RaizEspejo.Length == 0) problemas.Add("Juego real: falta la raíz espejo.");
                else if (CarpetasProhibidas.EstaProhibida(plan.RaizEspejo, out var m1, raicesProhibidas)) problemas.Add("Raíz espejo: " + m1);
                if (plan.UsuarioCooperativo.Length == 0) problemas.Add("Juego real: falta el perfil de usuario cooperativo.");
                else if (CarpetasProhibidas.EstaProhibida(Path.Combine(plan.UsuarioCooperativo, "Documents", "Darkest"), out var m2, raicesProhibidas))
                    problemas.Add("Perfil de usuario cooperativo: " + m2);
                if (plan.Plantillas.Length == 0) problemas.Add("Juego real: faltan las plantillas de pantalla.");
                if (plan.VentanaDelJuego.Length > 0 && !EsPosicion(plan.VentanaDelJuego))
                    problemas.Add($"Posición de la ventana del juego «{plan.VentanaDelJuego}»: escribe x,y en píxeles (por ejemplo 100,50).");
                if (plan.SemillaDelJuego is 0 or >= 2147483647) problemas.Add("La semilla del juego va de 1 a 2147483646.");
                break;
        }

        return problemas;
    }

    /// <summary>La linea de ordenes del demonio. Lanza <see cref="ArgumentException"/> con los problemas si el plan
    /// no vale.</summary>
    public static IReadOnlyList<string> Construir(PlanDeSesion plan, IReadOnlyList<string>? raicesProhibidas = null)
    {
        var problemas = Validar(plan, raicesProhibidas);
        if (problemas.Count > 0) throw new ArgumentException(string.Join(" ", problemas));

        var a = new List<string> { plan.Modo == ModoDeSala.Crear ? "anfitrion" : "unirse", "--nombre", plan.Nombre.Trim(), "--datos", Path.GetFullPath(plan.CarpetaDeDatos) };
        if (plan.Modo == ModoDeSala.Crear)
        {
            a.AddRange(["--escucha", plan.DireccionParaCompartir]);
            if (plan.NombrePartida.Trim().Length > 0) a.AddRange(["--partida", plan.NombrePartida.Trim()]);
            a.AddRange(["--max-jugadores", plan.MaxJugadores.ToString(CultureInfo.InvariantCulture)]);
            if (plan.PlazoDeTurno is { } pt) a.AddRange(["--plazo-turno", pt.ToString(CultureInfo.InvariantCulture)]);
            if (plan.AvisoDeTurno is { } at) a.AddRange(["--aviso-turno", at.ToString(CultureInfo.InvariantCulture)]);
            if (plan.SinCompararEjecutable) a.Add("--sin-comparar-ejecutable");
        }
        else
        {
            a.AddRange(["--semilla", plan.Anfitrion.Trim()]);
        }

        if (plan.Juego == JuegoDeLaSala.Real)
        {
            // Con el juego real la carpeta de la partida la pone el demonio (<usuario>\Documents\Darkest\profile_0).
            a.AddRange(["--juego-raiz", Path.GetFullPath(plan.RaizEspejo), "--juego-usuario", Path.GetFullPath(plan.UsuarioCooperativo),
                "--juego-plantillas", Path.GetFullPath(plan.Plantillas)]);
            if (plan.AgenteDll.Length > 0) a.AddRange(["--juego-agente", Path.GetFullPath(plan.AgenteDll)]);
            if (plan.EntrarEnLaCampana) a.Add("--juego-entrar");
            if (plan.VentanaDelJuego.Length > 0) a.AddRange(["--juego-ventana", plan.VentanaDelJuego.Replace(" ", "", StringComparison.Ordinal)]);
            if (plan.SemillaDelJuego is { } semilla) a.AddRange(["--juego-semilla", semilla.ToString(CultureInfo.InvariantCulture)]);
        }
        else if (plan.CarpetaPerfil.Length > 0)
        {
            a.AddRange(["--perfil", Path.GetFullPath(plan.CarpetaPerfil)]);
        }

        if (plan.CarpetaJuego.Length > 0 && plan.Juego != JuegoDeLaSala.Real) a.AddRange(["--juego-carpeta", Path.GetFullPath(plan.CarpetaJuego)]);
        if (plan.EjecutableJuego.Length > 0) a.AddRange(["--juego-exe", Path.GetFullPath(plan.EjecutableJuego)]);
        if (plan.CarpetaWorkshop.Length > 0) a.AddRange(["--workshop", Path.GetFullPath(plan.CarpetaWorkshop)]);

        if (plan.Juego == JuegoDeLaSala.Doble)
        {
            var modo = plan.ModoDelDoble.Length > 0 ? plan.ModoDelDoble : plan.Modo == ModoDeSala.Crear ? "mazmorra" : "menu";
            a.AddRange(["--juego-doble", modo, "--doble-heroes", string.Join(',', plan.HeroesDelDoble.Select(h => h.ToString(CultureInfo.InvariantCulture)))]);
        }
        else if (plan.Modo == ModoDeSala.Crear && plan.PublicarAlArrancar && plan.Juego == JuegoDeLaSala.SinJuego)
        {
            a.Add("--publicar");
        }

        if (plan.VidaMaxima is { } vida) a.AddRange(["--vida-maxima", vida.ToString("0.###", CultureInfo.InvariantCulture)]);
        return a;
    }

    /// <summary><c>x,y</c> en pixeles (enteros, con signo).</summary>
    public static bool EsPosicion(string texto)
    {
        var p = texto.Replace(" ", "", StringComparison.Ordinal).Split(',');
        return p.Length == 2 && p.All(t => int.TryParse(t, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _));
    }

    /// <summary><c>ip:puerto</c> (o <c>nombre:puerto</c>) con puerto de 1 a 65535.</summary>
    public static bool EsDireccion(string texto)
    {
        var t = texto.Trim();
        var corte = t.LastIndexOf(':');
        return corte > 0 && !t[..corte].Contains(' ')
                         && int.TryParse(t[(corte + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out var puerto) && puerto is > 0 and <= 65535;
    }

    /// <summary>
    /// Donde esta <c>DDCoop.Demonio.exe</c>: el configurado; junto a la App (<c>demonio\</c> o la misma carpeta); o,
    /// en desarrollo, el compilado de <c>src\DDCoop.Demonio\bin\&lt;Debug|Release&gt;\net9.0-windows\</c> subiendo
    /// desde la carpeta de la App. Null si no aparece.
    /// </summary>
    public static string? LocalizarDemonio(string? configurado, string carpetaDeLaApp)
    {
        if (!string.IsNullOrWhiteSpace(configurado) && File.Exists(configurado)) return Path.GetFullPath(configurado);
        foreach (var candidato in new[] { Path.Combine(carpetaDeLaApp, NombreDelEjecutable), Path.Combine(carpetaDeLaApp, "demonio", NombreDelEjecutable) })
            if (File.Exists(candidato)) return candidato;

        var carpeta = new DirectoryInfo(carpetaDeLaApp);
        for (var nivel = 0; carpeta is not null && nivel < 8; nivel++, carpeta = carpeta.Parent)
        {
            foreach (var config in new[] { "Debug", "Release" })
            {
                var dev = Path.Combine(carpeta.FullName, "DDCoop.Demonio", "bin", config, "net9.0-windows", NombreDelEjecutable);
                if (File.Exists(dev)) return dev;
                dev = Path.Combine(carpeta.FullName, "src", "DDCoop.Demonio", "bin", config, "net9.0-windows", NombreDelEjecutable);
                if (File.Exists(dev)) return dev;
            }
        }

        return null;
    }
}
