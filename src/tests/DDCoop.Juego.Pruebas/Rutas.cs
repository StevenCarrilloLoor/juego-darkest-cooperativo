namespace DDCoop.Juego.Pruebas;

/// <summary>Rutas del laboratorio y del proyecto, halladas subiendo desde donde corre la prueba hasta la carpeta
/// que contiene a la vez "Darkest Laboratorio" y "Cooperativo DD1". Ninguna ruta del dueno escrita a mano.</summary>
internal static class Rutas
{
    public static readonly string TrabajosGenerativos = Encontrar();

    public static string Lab => Path.Combine(TrabajosGenerativos, "Darkest Laboratorio");
    public static string Coop => Path.Combine(TrabajosGenerativos, "Cooperativo DD1");
    public static string AgenteDll => Path.Combine(Coop, "src", "DDCoop.Agente", "bin", "Release", "net9.0", "DDCoop.Agente.dll");
    public static string LogA => Path.Combine(Lab, "evidencia", "gemelas-20261004", "app-A.log");
    public static string LogB => Path.Combine(Lab, "evidencia", "gemelas-20261004", "app-B.log");
    public static string Plantillas => Path.Combine(Lab, "plantillas");
    public static string VectoresScript => Path.Combine(Coop, "src", "tests", "DDCoop.Juego.Pruebas", "vectores_sdl.py");
    public static string JuegoReal => @"D:\SteamLibrary\steamapps\common\DarkestDungeon";
    public static string LabPy => Path.Combine(Lab, "lab.py");
    public static string LabRaiz(string n) => Path.Combine(Lab, "raices", n);
    public static string LabUsuario(string n) => Path.Combine(Lab, "usuarios", n);
    public static string LabPerfil(string n) => Path.Combine(LabUsuario(n), "Documents", "Darkest", "profile_0");
    public static string ExeDe(string n) => Path.Combine(LabRaiz(n), "_windowsnosteam", "win64", "Darkest.exe");
    public const string HuellaReal = "e3886ab2bee39fbb420589b184a5e89fe8c19f5901717e7115b2a12618a50b70";

    private static string Encontrar()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d != null)
        {
            if (Directory.Exists(Path.Combine(d.FullName, "Darkest Laboratorio")) &&
                Directory.Exists(Path.Combine(d.FullName, "Cooperativo DD1")))
                return d.FullName;
            d = d.Parent;
        }
        throw new DirectoryNotFoundException("no encuentro la carpeta TRABAJOS GENERATIVOS desde " + AppContext.BaseDirectory);
    }
}
