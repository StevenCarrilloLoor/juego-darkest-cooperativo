// «Cooperativo Darkest Dungeon.exe»: el lanzador de UN CLIC para el PC de un amigo (encargo del 20-oct-2026; docs\DISENO-APP.md 0.h).
// Va en una carpeta junto al paquete DDCoop-para-amigos-*.zip (en el PC del amigo, C:\Users\Public\Documents\Cooperativo Darkest)
// con un acceso en el escritorio publico. Al hacer doble clic, en una ventana pequena que dice en cada momento lo que hace:
//   1. si los Documentos de ESTE usuario de Windows estan redirigidos (OneDrive u otra carpeta fija), lo dice, explica como
//      entrar con (o crear) el otro usuario de Windows del cooperativo y no sigue;
//   2. si falta el .NET Desktop Runtime 9, lo dice con un boton a la pagina oficial y no sigue;
//   3. si falta Darkest Dungeon en Steam (o esta a medias), lo dice con un boton a steam://install/262060 y no sigue;
//   4. la primera vez en este usuario (o con un .zip mas nuevo junto a el): copia el .zip a %LOCALAPPDATA%\DDCoop, comprueba
//      su huella SHA-256, lo descomprime y ejecuta su app\DDCoop.Instalador.exe instalar --sin-escritorio ensenando lo que dice;
//   5. abre la App instalada y se cierra (las veces siguientes, despues de las tres comprobaciones, va directo aqui).
// Version 2026-10-20.2 (revision del lanzador): si la App ya esta abierta la pone delante en vez de abrir otra; un .zip lleva al
// lado su «.sha256» y se compara antes de usarlo; una version nueva hereda los datos de la App de la anterior (copiando); mientras
// instala la ventana no se cierra; un fallo del instalador dice que falla y una sola salida (mandarle a Steven el registro).
// Nunca borra nada, no toca el juego ni las partidas, ni ajustes de Windows, y no pide administrador.
// Opciones (para probarlo): Opciones.Uso en Logica.cs. Se compila con herramientas\lanzador\compilar-lanzador.ps1 (csc.exe de
// Windows, C# 5, .NET Framework 4.8) y se prueba con herramientas\lanzador\probar-lanzador.ps1.
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("Cooperativo Darkest Dungeon")]
[assembly: System.Reflection.AssemblyDescription("Lanzador de un clic del cooperativo de Darkest Dungeon")]
[assembly: System.Reflection.AssemblyProduct("Cooperativo Darkest Dungeon")]
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("2026.10.20.2")]

namespace DDCoop.Lanzador
{
    internal static class Programa
    {
        public const string Version = "2026-10-20.2";

        [STAThread]
        private static int Main(string[] args)
        {
            try
            {
                Nativo.SetProcessDPIAware();   // letra nitida con la escala de Windows (125 %, 150 %…)
            }
            catch (Exception)
            {
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            var op = Opciones.Leer(args);
            string junto = Path.GetDirectoryName(Path.GetFullPath(Application.ExecutablePath));
            string carpeta = CarpetaDeTrabajo(op);
            var registro = new Registro(Path.Combine(carpeta, "lanzador.log"));
            registro.Anotar("# inicio pid=" + Process.GetCurrentProcess().Id + " version=" + Version + " usuario=" + Environment.UserName +
                            " junto=" + junto + " args=" + string.Join(" ", args.Select(a => Logica.Comillas(a)).ToArray()));
            bool nuevo;
            using (var unico = new Mutex(true, @"Local\DDCoop.Lanzador.CooperativoDarkestDungeon", out nuevo))
            {
                try
                {
                    using (var ventana = new Ventana(op, registro, junto, carpeta, !nuevo))
                    {
                        Application.Run(ventana);
                        registro.Anotar("# salida codigo=" + ventana.CodigoDeSalida);
                        return ventana.CodigoDeSalida;
                    }
                }
                finally
                {
                    if (nuevo) unico.ReleaseMutex();
                }
            }
        }

        private static string CarpetaDeTrabajo(Opciones op)
        {
            if (op.Carpeta != null) return Path.GetFullPath(op.Carpeta);
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrEmpty(local)) local = Environment.GetEnvironmentVariable("LOCALAPPDATA");
            if (string.IsNullOrEmpty(local)) local = Path.GetTempPath();
            return Path.Combine(local, "DDCoop");
        }
    }

    /// <summary>El registro del lanzador (lanzador.log en su carpeta de trabajo): lo que dijo la ventana, linea a linea, con la hora;
    /// y unas lineas «# …» para las pruebas. Si no se puede escribir, la ventana sigue igual.</summary>
    internal sealed class Registro
    {
        private readonly string _ruta;
        private readonly object _cerrojo = new object();

        public Registro(string ruta)
        {
            _ruta = ruta;
        }

        public void Anotar(string texto)
        {
            lock (_cerrojo)
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(_ruta));
                    string sello = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                    var s = new StringBuilder();
                    foreach (var l in (texto ?? "").Replace("\r\n", "\n").Split('\n')) s.Append(sello).Append(" | ").Append(l).Append("\r\n");
                    File.AppendAllText(_ruta, s.ToString(), new UTF8Encoding(false));
                }
                catch (Exception ex)
                {
                    if (!(ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException)) throw;
                }
            }
        }
    }
}
