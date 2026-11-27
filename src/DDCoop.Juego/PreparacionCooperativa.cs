using System.Text;

namespace DDCoop.Juego;

/// <summary>
/// Prepara en el PC de un amigo todo lo que el cooperativo necesita A PARTIR DE SU PROPIA copia del juego: la RAÍZ
/// ESPEJO (enlaces a los datos del juego + copia del ejecutable, como el laboratorio) y el PERFIL cooperativo
/// (un USERPROFILE propio con <c>Documents\Darkest\profile_0</c>), reutilizando <see cref="Instalacion"/>. NO reparte
/// ficheros del juego: usa los del amigo (repartirlos sería ilegal). Deja además un LÉEME honesto y un lanzador.
///
/// LÍMITE DURO (del encargo): el mod se mete en el juego con la MISMA técnica que en el PC del dueño, así que al amigo
/// le puede saltar su antivirus igual. Este preparador NO hace NADA para ocultar, evadir ni desactivar el antivirus,
/// NO añade excepciones y NO ofusca nada: si avisa, lo que dice el LÉEME es honesto y lo decide la persona.
/// </summary>
public static class PreparacionCooperativa
{
    /// <summary>El aviso honesto sobre el antivirus (el único que se da; no se hace nada más al respecto).</summary>
    public const string AvisoAntivirus =
        "Aviso sobre el antivirus: al jugar el cooperativo, Windows Defender u otro antivirus puede avisar o bloquear " +
        "algo. Es por CÓMO se carga el mod dentro del juego, no porque este programa sea dañino. Este preparador NO " +
        "desactiva tu antivirus, NO añade excepciones y NO oculta nada. Si tu antivirus bloquea algo, la decisión es " +
        "tuya: ni este programa ni tus amigos pueden (ni deben) tomarla por ti.";

    /// <summary>Una plantilla mínima de opciones del juego (data.values), para sembrar el perfil cooperativo sin
    /// tener que leer el perfil real del amigo. <see cref="Instalacion.PrepararUsuario"/> le pone encima las opciones
    /// del laboratorio (ventana, 1280x720, sin analítica...). [Paquete] Lleva también la cámara de combate fija
    /// (<c>combat_pivot_camera</c> 0), que la portería por zonas necesita (<see cref="OpcionesDelCooperativo"/>).
    /// [Paquete] <c>"version":1</c>: con otra el juego NO carga el fichero y abre a su tamaño de siempre [MEDIDO 16-oct-2026 en
    /// el registro del juego F: «Loaded version:2, is different then current version:1 for file:persist.options.json,
    /// nothing will be loaded»]. Antes (H5c) ponía 2.</summary>
    public const string PlantillaOpciones =
        "{\"version\":1,\"data\":{\"values\":{\"resolution\":[1280,720],\"fullscreen\":[0],\"mute\":[1],\"language\":\"spanish\",\"combat_pivot_camera\":[0]}}}";

    /// <summary>Ejecutables que el paquete enviado trae (y que el preparador deja listos para ejecutar; NO el juego).</summary>
    public static readonly string[] EjecutablesDelPaquete = { "DDCoop.App.exe", "DDCoop.Demonio.exe" };

    /// <summary>
    /// Prepara el cooperativo en <paramref name="destino"/> (carpeta de datos, se crea) a partir del juego del amigo
    /// en <paramref name="carpetaJuego"/>, con el paquete (App + demonio) en <paramref name="carpetaPaquete"/>. No
    /// pisa lo ya preparado (nunca borra): si la raíz espejo o el perfil ya existen, los deja y lo dice.
    /// </summary>
    public static InformeDePreparacion Preparar(string carpetaJuego, string destino, string carpetaPaquete, bool crearLanzador = true)
    {
        var pasos = new List<string>();
        var inst = Instalacion.Localizar(carpetaJuego); // valida que está el ejecutable sin Steam (si no, FalloNativo)
        pasos.Add($"Juego: {inst.RutaJuego} (build {inst.Build?.ToString() ?? "?"}, exe {inst.ShaEjecutable[..Math.Min(12, inst.ShaEjecutable.Length)]}…).");

        Directory.CreateDirectory(destino);
        var raiz = Path.Combine(destino, "raiz-espejo");
        if (Directory.Exists(raiz)) pasos.Add("Raíz espejo: ya existía, se deja como está (no se pisa nada).");
        else
        {
            var (enlazadas, copiadas) = inst.CrearRaizEspejo(raiz);
            pasos.Add($"Raíz espejo creada: {enlazadas} carpetas enlazadas, {copiadas.Count} copiadas (sin repartir ficheros del juego).");
        }

        var plantillas = Path.Combine(destino, "plantillas");
        Directory.CreateDirectory(plantillas);
        var plantilla = Path.Combine(plantillas, "persist.options.json");
        if (!File.Exists(plantilla)) File.WriteAllText(plantilla, PlantillaOpciones, new UTF8Encoding(false));

        var usuario = Path.Combine(destino, "usuario-coop");
        Instalacion.PrepararUsuario(usuario, plantilla);
        var perfil = Path.Combine(usuario, "Documents", "Darkest", "profile_0");
        Directory.CreateDirectory(perfil);
        pasos.Add($"Perfil cooperativo listo: {perfil} (vacío; aquí se recibe la campaña del anfitrión).");

        var presentes = EjecutablesDelPaquete.Where(e => File.Exists(Path.Combine(carpetaPaquete, e))).ToList();
        var faltan = EjecutablesDelPaquete.Except(presentes).ToList();
        pasos.Add(faltan.Count == 0
            ? "App y demonio presentes en el paquete: listos para ejecutar."
            : "FALTAN en el paquete: " + string.Join(", ", faltan) + " (vuelve a copiar la carpeta entera).");

        var leeme = Path.Combine(destino, "LEEME-COOPERATIVO.txt");
        File.WriteAllText(leeme, Leeme(inst, destino, carpetaPaquete), new UTF8Encoding(false));

        var lanzador = "";
        if (crearLanzador)
        {
            lanzador = Path.Combine(destino, "JugarCooperativo.bat");
            var app = Path.Combine(carpetaPaquete, "DDCoop.App.exe");
            File.WriteAllText(lanzador,
                "@echo off\r\n" +
                "rem Lanza la App del cooperativo con su carpeta de datos propia.\r\n" +
                $"start \"\" \"{app}\" --datos \"{Path.Combine(destino, "app-datos")}\"\r\n",
                new UTF8Encoding(false));
            pasos.Add("Lanzador: " + lanzador);
        }

        return new InformeDePreparacion(inst.RutaJuego, inst.ShaEjecutable, inst.Build, raiz, usuario, plantilla, perfil, lanzador, leeme, faltan.Count == 0, pasos);
    }

    private static string Leeme(Instalacion inst, string destino, string carpetaPaquete)
    {
        var s = new StringBuilder();
        s.AppendLine("COOPERATIVO DE CAMPAÑA — Darkest Dungeon 1");
        s.AppendLine("==========================================");
        s.AppendLine();
        s.AppendLine("Qué se ha preparado en tu PC a partir de TU copia del juego (no se ha copiado el juego):");
        s.AppendLine("  - Juego detectado:   " + inst.RutaJuego);
        s.AppendLine("  - Raíz espejo:       " + Path.Combine(destino, "raiz-espejo"));
        s.AppendLine("  - Perfil cooperativo:" + Path.Combine(destino, "usuario-coop", "Documents", "Darkest", "profile_0"));
        s.AppendLine("  - App y demonio en:  " + carpetaPaquete);
        s.AppendLine();
        s.AppendLine("Cómo jugar: ejecuta JugarCooperativo.bat (o DDCoop.App.exe). Para unirte a un amigo, en la pestaña");
        s.AppendLine("Sala escribe su dirección ip:puerto (o su código corto), o pulsa «Buscar partidas en la red local».");
        s.AppendLine();
        s.AppendLine(AvisoAntivirus);
        return s.ToString();
    }
}

/// <summary>Lo que dejó preparado <see cref="PreparacionCooperativa.Preparar"/>.</summary>
public sealed record InformeDePreparacion(string Juego, string ShaEjecutable, int? Build, string RaizEspejo,
    string UsuarioCooperativo, string Plantillas, string Perfil, string Lanzador, string Leeme, bool PaqueteCompleto,
    IReadOnlyList<string> Pasos);
