// probador: las pruebas del lanzador de un clic. C# 5 (lo compila probar-lanzador.ps1 con el csc.exe de Windows junto con
// src\DDCoop.Lanzador\Logica.cs y VistaDePasos.cs). Dos modos:
//   probador logica                         pruebas de la logica pura (PruebasDeLogica.cs) y de lo que ensena la ventana (PruebasDeLaVentana.cs)
//   probador e2e --exe <lanzador.exe> --zip <paquete.zip> --huella <sha256 del zip> --laboratorio <Darkest Laboratorio>
//                --salida <carpeta NUEVA fuera de TRABAJOS GENERATIVOS>
// El e2e copia el lanzador y el paquete a <salida>\publica (hace de C:\Users\Public\Documents\Cooperativo Darkest), usa
// <salida>\local\DDCoop como carpeta de trabajo (hace de %LOCALAPPDATA%\DDCoop) y corre los casos (a) a (d) del encargo y
// algunos mas, mirando en cada uno lo que dijo la ventana (por Win32 desde fuera y por su registro) y lo que quedo en disco.
// Nunca fuerza el cierre de un proceso: las ventanas se cierran con WM_CLOSE; lo que no se cierra, se dice y se deja vivo.
// No abre nada en la pantalla: el lanzador y la App van con --fuera-de-pantalla. No lanza el juego.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace DDCoop.Lanzador.Probador
{
    internal sealed class Informe
    {
        private readonly StreamWriter _w;
        public int Fallos;

        public Informe(string ruta)
        {
            if (ruta != null) _w = new StreamWriter(ruta, false, new UTF8Encoding(false));
        }

        public void Decir(string t)
        {
            Console.WriteLine(t);
            if (_w != null)
            {
                _w.WriteLine(t);
                _w.Flush();
            }
        }

        public void Ok(string t)
        {
            Decir("  [ok] " + t);
        }

        public void Mal(string t)
        {
            Decir("  [FALLO] " + t);
            Fallos++;
        }

        public bool Comprobar(bool si, string t)
        {
            if (si) Ok(t);
            else Mal(t);
            return si;
        }
    }

    internal static class Programa
    {
        private static int Main(string[] args)
        {
            Console.OutputEncoding = new UTF8Encoding(false);
            if (args.Length > 0 && args[0] == "logica")
            {
                var i = new Informe(null);
                PruebasDeLogica.Correr(i);
                PruebasDeLaVentana.Correr(i);   // [28-nov-2026] VistaDePasos.cs: lo que ensena la ventana del lienzo
                i.Decir(i.Fallos == 0 ? "RESULTADO: BIEN" : "RESULTADO: MAL (" + i.Fallos + " fallos)");
                return i.Fallos == 0 ? 0 : 1;
            }

            if (args.Length > 0 && args[0] == "e2e") return new Extremo(args).Correr();
            Console.WriteLine("uso: probador logica | probador e2e --exe <lanzador.exe> --zip <paquete.zip> --huella <sha256> --laboratorio <carpeta> --salida <carpeta NUEVA>");
            return 2;
        }
    }

    internal sealed class Hija
    {
        public IntPtr Hwnd;
        public string Clase;
        public string Texto;
        public bool Visible;
    }

    internal sealed class Extremo
    {
        private const string NombreDelExe = "Cooperativo Darkest Dungeon.exe";
        private readonly Dictionary<string, string> _a = new Dictionary<string, string>(StringComparer.Ordinal);
        private Informe _i;
        private string _salida, _publica, _local, _exe, _zipNombre, _huella, _raizF, _usuarioF, _capturas;
        // [27-nov-2026] Antes eran fijos («20 de octubre de 2026» y «DDCoop-para-amigos-20261021.zip»): con el paquete del 27-nov
        // el zip «mas nuevo» de pega (21-oct) era MAS VIEJO que el probado y (a2), (c), (d0) y (d) fallaban por el dato, no por el
        // lanzador. Ahora salen del zip que se prueba: su fecha en llano y un zip de pega con la fecha del dia siguiente.
        private string _fechaDelZip, _zipMasNuevo, _fechaDelZipMasNuevo;
        private int _ficherosDelZip;

        public Extremo(string[] args)
        {
            for (int k = 1; k + 1 < args.Length; k += 2) _a[args[k]] = args[k + 1];
        }

        private string Arg(string clave)
        {
            string v;
            return _a.TryGetValue(clave, out v) ? v : "";
        }

        public int Correr()
        {
            string exeOrigen = Arg("--exe"), zipOrigen = Arg("--zip"), lab = Arg("--laboratorio");
            _huella = Arg("--huella").ToUpperInvariant();
            _salida = Arg("--salida").Length > 0 ? Path.GetFullPath(Arg("--salida")) : "";
            if (!File.Exists(exeOrigen) || !File.Exists(zipOrigen) || !Directory.Exists(lab) || _salida.Length == 0 || Directory.Exists(_salida) || _huella.Length != 64)
            {
                Console.WriteLine("uso: probador e2e --exe <lanzador.exe> --zip <paquete.zip> --huella <sha256> --laboratorio <carpeta> --salida <carpeta NUEVA>");
                return 2;
            }

            Directory.CreateDirectory(_salida);
            _i = new Informe(Path.Combine(_salida, "salida-probador.txt"));
            Nativo.SetProcessDPIAware();
            _capturas = Path.Combine(_salida, "capturas");
            Directory.CreateDirectory(_capturas);
            _i.Decir("=== probador e2e del lanzador de un clic (" + Ahora() + ") ===");
            _i.Decir("carpeta de la prueba: " + _salida);
            if (_salida.IndexOf("TRABAJOS GENERATIVOS", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                _i.Mal("la prueba tiene que correr FUERA de TRABAJOS GENERATIVOS (alli Defender no mira)");
                return Fin();
            }

            _raizF = Path.Combine(Path.GetFullPath(lab), "raices", "F");
            _usuarioF = Path.Combine(Path.GetFullPath(lab), "usuarios", "F");

            // (0) El lanzador y el paquete, copiados a una carpeta nueva fuera de TRABAJOS GENERATIVOS.
            _publica = Path.Combine(_salida, "publica");
            _local = Path.Combine(_salida, "local", "DDCoop");
            Directory.CreateDirectory(_publica);
            _exe = Path.Combine(_publica, NombreDelExe);
            File.Copy(exeOrigen, _exe);
            _zipNombre = Path.GetFileName(zipOrigen);
            _fechaDelZip = Logica.FechaDelPaquete(_zipNombre);
            string claveDelZip = Logica.ClaveDeFecha(_zipNombre);
            _zipMasNuevo = claveDelZip.Length >= 8
                ? Logica.PrefijoDelPaquete + DateTime.ParseExact(claveDelZip.Substring(0, 8), "yyyyMMdd", CultureInfo.InvariantCulture).AddDays(1).ToString("yyyyMMdd", CultureInfo.InvariantCulture) + ".zip"
                : Logica.PrefijoDelPaquete + "sin-fecha.zip";
            _fechaDelZipMasNuevo = Logica.FechaDelPaquete(_zipMasNuevo);
            _i.Comprobar(_fechaDelZip != null && _fechaDelZipMasNuevo != null,
                "(0) el paquete lleva su fecha en el nombre («" + _zipNombre + "»: " + (_fechaDelZip ?? "SIN FECHA") + "); el de pega mas nuevo sera «" + _zipMasNuevo + "»");
            File.Copy(zipOrigen, Path.Combine(_publica, _zipNombre));
            // [20-oct-2026] El paquete va con su huella de referencia al lado (<zip>.sha256), como se despliega.
            bool conHuella = File.Exists(zipOrigen + ".sha256");
            if (conHuella) File.Copy(zipOrigen + ".sha256", Path.Combine(_publica, _zipNombre + ".sha256"));
            using (var z = ZipFile.OpenRead(zipOrigen)) _ficherosDelZip = z.Entries.Count(e => e.Name.Length > 0);
            _i.Comprobar(Sha256(_exe) == Sha256(exeOrigen) && Sha256(Path.Combine(_publica, _zipNombre)) == _huella && conHuella &&
                         Logica.HuellaDeReferencia(LeerTodo(Path.Combine(_publica, _zipNombre + ".sha256"))) == _huella,
                "(0) lanzador, paquete y su .sha256 copiados a «" + _publica + "» (hace de la carpeta publica del amigo); paquete con su huella " + Logica.HuellaCorta(_huella) +
                " = la de su .sha256; " + _ficherosDelZip + " ficheros dentro");

            var accesos = new[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Cooperativo Darkest Dungeon.lnk"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), "Cooperativo Darkest Dungeon.lnk"),
            };
            var accesosAntes = accesos.Select(a => EstadoDeFichero(a)).ToList();

            CasoA();
            CasoA2();
            CasoE();
            CasoF();
            CasoH();
            CasoG();
            CasoK();
            CasoN();
            CasoB();
            var appDeC = CasoC();
            CasoI(appDeC);
            CasoD0();
            CasoD();
            CasoD2();
            CasoD3();   // [29-nov-2026, ronda 4] los arranques siguientes no olvidan lo que no se pudo comprobar

            var accesosDespues = accesos.Select(a => EstadoDeFichero(a)).ToList();
            _i.Comprobar(accesosAntes.SequenceEqual(accesosDespues), "(fin) ningun acceso «Cooperativo Darkest Dungeon» nuevo ni cambiado en el escritorio del dueno ni en el publico (" +
                                                                     string.Join("; ", accesos.Select((a, k) => a + ": " + accesosDespues[k])) + ")");
            var vivos = ProcesosDeLaPrueba();
            _i.Comprobar(vivos.Count == 0, "(fin) ningun proceso de esta prueba vivo" + (vivos.Count > 0 ? ": " + string.Join(", ", vivos) : ""));
            return Fin();
        }

        private int Fin()
        {
            _i.Decir(_i.Fallos == 0 ? "RESULTADO: BIEN" : "RESULTADO: MAL (" + _i.Fallos + " fallos)");
            return _i.Fallos == 0 ? 0 : 1;
        }

        // ---- Los casos ------------------------------------------------------------------------------------------------

        /// <summary>(a) --comprobar con Documentos en OneDrive (el valor MEDIDO en el PC del amigo): dice que use otro usuario.</summary>
        private void CasoA()
        {
            _i.Decir("");
            _i.Decir("(a) --comprobar con los Documentos simulados en OneDrive (C:\\Users\\amigo\\OneDrive\\Documentos)");
            var r = CorrerQueSeQueda("(a)", _exe, _local, "documentos", 1, "--comprobar", "--fuera-de-pantalla", "--carpeta", _local, "--simular-documentos", @"C:\Users\amigo\OneDrive\Documentos");
            if (r == null) return;
            string ind = Bloque(r, "indicación: ");
            _i.Comprobar(Ultimo(r, "titular: ") == "Entra con tu otro usuario de Windows para jugar", "(a) titular: «" + Ultimo(r, "titular: ") + "»");
            _i.Comprobar(ind.Contains("C:\\Users\\amigo\\OneDrive\\Documentos") && ind.Contains("otro usuario de Windows") &&
                         ind.Contains("Configuración > Cuentas > Otros usuarios > Agregar cuenta > «No tengo los datos de inicio de sesión de esta persona» > «Agregar un usuario sin cuenta de Microsoft»"),
                "(a) explica que entre con el otro usuario de Windows y los pasos para crearlo (Configuración > Cuentas > Otros usuarios > …)");
            _i.Comprobar(r.Any(l => l == "botón: «Abrir «Otros usuarios» de Configuración» (abre ms-settings:otherusers si se pulsa)"), "(a) boton para abrir «Otros usuarios» de Configuración (solo si se pulsa)");
            _i.Comprobar(!r.Any(l => l.StartsWith("paso: 2.", StringComparison.Ordinal) || l.StartsWith("paso: 3.", StringComparison.Ordinal) || l.StartsWith("paso: 4.", StringComparison.Ordinal)),
                "(a) no sigue: no hay pasos 2, 3 ni 4 en su registro");
            ComprobarQueSoloHayRegistro("(a)", _local);
        }

        /// <summary>(a2) --comprobar en este PC (Documentos en su sitio, runtime 9 y juego): diria que lo prepara, sin hacer nada.</summary>
        private void CasoA2()
        {
            _i.Decir("");
            _i.Decir("(a2) --comprobar en este PC (Documentos en su sitio, runtime 9 y juego presentes)");
            var r = CorrerQueSeQueda("(a2)", _exe, _local, "comprobado-preparar", 0, "--comprobar", "--fuera-de-pantalla", "--carpeta", _local,
                "--destino-raiz", _raizF, "--destino-usuario", _usuarioF);
            if (r == null) return;
            _i.Comprobar(r.Any(l => l.StartsWith("paso:    Bien: está en su sitio («", StringComparison.Ordinal)), "(a2) Documentos: «Bien: está en su sitio»");
            _i.Comprobar(r.Any(l => l.StartsWith("paso:    Bien: instalado (versión 9.", StringComparison.Ordinal)), "(a2) runtime: «" + Primero(r, "paso:    Bien: instalado (versión") + "»");
            _i.Comprobar(r.Any(l => l == @"paso:    Bien: instalado en «D:\SteamLibrary\steamapps\common\DarkestDungeon»."), "(a2) juego: «" + Primero(r, "paso:    Bien: instalado en") + "»");
            _i.Comprobar(r.Any(l => l.StartsWith("paso:    Primera vez en este usuario de Windows: lo preparo ahora (el paquete del " + _fechaDelZip + ", «" + _zipNombre + "»)", StringComparison.Ordinal)),
                "(a2) «Primera vez en este usuario de Windows: lo preparo ahora (el paquete del " + _fechaDelZip + ", …)»");
            _i.Comprobar(r.Any(l => l.StartsWith("paso:    [modo comprobar] Lo copiaría a", StringComparison.Ordinal)), "(a2) dice lo que haria, en modo comprobar");
            _i.Comprobar(r.Any(l => l == "paso:    Huella del paquete comprobada: es la misma que la de su «.sha256» (" + Logica.HuellaCorta(_huella) + ")."),
                "(a2) compara el paquete con su huella de referencia ya en modo comprobar (solo lee)");
            _i.Comprobar(Ultimo(r, "titular: ") == "Comprobación terminada: todo listo para preparar el cooperativo", "(a2) titular: «" + Ultimo(r, "titular: ") + "»");
            // [29-nov-2026] Lo que dice el trabajo de cada paso: 1 a 3 comprobados; 4 («Lo copiaría…») y 5 («Abriría la App») simulados, no ✓.
            ComprobarResultados("(a2)", r, "1=comprobado, 2=comprobado, 3=comprobado, 4=simulado, 5=simulado");
            ComprobarQueSoloHayRegistro("(a2)", _local);
        }

        /// <summary>(e) Sin el runtime 9 (una carpeta de .NET con los 8 y 10 de escritorio y el NETCore 9, como el amigo antes).</summary>
        private void CasoE()
        {
            _i.Decir("");
            _i.Decir("(e) --comprobar sin el runtime 9 de escritorio (simulado: solo 8.0.21 y 10.0.0, y el NETCore 9)");
            string dotnet = Path.Combine(_salida, "dotnet-de-pega");
            foreach (var d in new[] { @"shared\Microsoft.WindowsDesktop.App\8.0.21", @"shared\Microsoft.WindowsDesktop.App\10.0.0", @"shared\Microsoft.NETCore.App\9.0.21" })
                Directory.CreateDirectory(Path.Combine(dotnet, d));
            var r = CorrerQueSeQueda("(e)", _exe, _local, "runtime", 1, "--comprobar", "--fuera-de-pantalla", "--carpeta", _local, "--simular-runtime", dotnet);
            if (r == null) return;
            _i.Comprobar(Ultimo(r, "titular: ") == "Falta un programa gratuito de Microsoft", "(e) titular: «" + Ultimo(r, "titular: ") + "»");
            _i.Comprobar(Bloque(r, "indicación: ").Contains("«.NET Desktop Runtime 9»") && Bloque(r, "indicación: ").Contains("«x64»"), "(e) dice cual instalar (.NET Desktop Runtime 9, x64)");
            _i.Comprobar(r.Any(l => l == "botón: «Abrir la página de Microsoft» (abre https://dotnet.microsoft.com/es-es/download/dotnet/9.0 si se pulsa)"),
                "(e) boton «Abrir la página de Microsoft» con la pagina oficial");
            _i.Comprobar(!r.Any(l => l.StartsWith("paso: 3.", StringComparison.Ordinal)), "(e) no sigue al paso 3");
            ComprobarResultados("(e)", r, "1=comprobado, 2=falta");
            ComprobarQueSoloHayRegistro("(e)", _local);
        }

        /// <summary>(f) Sin Darkest Dungeon: un Steam de pega sin el juego, con el juego a medias y sin Steam.</summary>
        private void CasoF()
        {
            string steam = Path.Combine(_salida, "steam-de-pega");
            string biblio = Path.Combine(_salida, "biblioteca-de-pega");
            Directory.CreateDirectory(Path.Combine(steam, "steamapps"));
            Directory.CreateDirectory(Path.Combine(biblio, "steamapps"));
            File.WriteAllText(Path.Combine(steam, "steamapps", "libraryfolders.vdf"),
                "\"libraryfolders\"\n{\n\t\"0\"\n\t{\n\t\t\"path\"\t\t\"" + steam.Replace("\\", "\\\\") + "\"\n\t}\n\t\"1\"\n\t{\n\t\t\"path\"\t\t\"" + biblio.Replace("\\", "\\\\") + "\"\n\t}\n}\n");

            _i.Decir("");
            _i.Decir("(f) --comprobar con un Steam de pega SIN Darkest Dungeon");
            var r = CorrerQueSeQueda("(f)", _exe, _local, "juego", 1, "--comprobar", "--fuera-de-pantalla", "--carpeta", _local, "--simular-steam", steam);
            if (r != null)
            {
                _i.Comprobar(Ultimo(r, "titular: ") == "Falta Darkest Dungeon", "(f) titular: «" + Ultimo(r, "titular: ") + "»");
                _i.Comprobar(r.Any(l => l.StartsWith("paso:    No está en ninguna biblioteca de Steam (miré en «" + steam + "», «" + biblio + "»)", StringComparison.Ordinal)),
                    "(f) dice en que bibliotecas miro (las dos del .vdf de pega)");
                _i.Comprobar(r.Any(l => l == "botón: «Instalar Darkest Dungeon en Steam» (abre steam://install/262060 si se pulsa)"), "(f) boton «Instalar Darkest Dungeon en Steam» (steam://install/262060)");
            }

            _i.Decir("");
            _i.Decir("(f2) --comprobar con el juego A MEDIAS en el Steam de pega (StateFlags 1026, como mientras se descarga)");
            Directory.CreateDirectory(Path.Combine(biblio, "steamapps", "common", "DarkestDungeon"));
            File.WriteAllText(Path.Combine(biblio, "steamapps", "appmanifest_262060.acf"),
                "\"AppState\"\n{\n\t\"appid\"\t\t\"262060\"\n\t\"name\"\t\t\"Darkest Dungeon\"\n\t\"StateFlags\"\t\t\"1026\"\n\t\"installdir\"\t\t\"DarkestDungeon\"\n}\n");
            r = CorrerQueSeQueda("(f2)", _exe, _local, "juego-a-medias", 1, "--comprobar", "--fuera-de-pantalla", "--carpeta", _local, "--simular-steam", steam);
            if (r != null)
            {
                _i.Comprobar(Ultimo(r, "titular: ") == "Steam aún no ha terminado de instalar Darkest Dungeon", "(f2) titular: «" + Ultimo(r, "titular: ") + "»");
                _i.Comprobar(r.Any(l => l == "botón: «Instalar Darkest Dungeon en Steam» (abre steam://install/262060 si se pulsa)"), "(f2) con el boton de Steam");
            }

            _i.Decir("");
            _i.Decir("(f3) --comprobar sin Steam (una carpeta de Steam que no existe)");
            r = CorrerQueSeQueda("(f3)", _exe, _local, "steam", 1, "--comprobar", "--fuera-de-pantalla", "--carpeta", _local, "--simular-steam", Path.Combine(_salida, "no-hay-steam"));
            if (r != null) _i.Comprobar(Ultimo(r, "titular: ") == "No encuentro Steam en este PC", "(f3) titular: «" + Ultimo(r, "titular: ") + "»");
            if (r != null) ComprobarResultados("(f3)", r, "1=comprobado, 2=comprobado, 3=falta");

            // [29-nov-2026] (f4) Leve 5 de las rondas 1 y 2 del revisor: Steam con el juego, pero sin decir si esta entero (su .acf sin
            // StateFlags). El paso 3 sigue («lo comprueba el instalador») y el trabajo dice «no-se-sabe»: en la tarjeta, sin ✓ y con su linea
            // entera; los pasos 4 y 5 de --comprobar, simulados.
            _i.Decir("");
            _i.Decir("(f4) --comprobar con un Steam de pega que tiene el juego pero NO dice si esta entero (sin StateFlags)");
            string steam4 = Path.Combine(_salida, "steam-de-pega-sin-estado");
            Directory.CreateDirectory(Path.Combine(steam4, "steamapps", "common", "DarkestDungeon"));
            File.WriteAllText(Path.Combine(steam4, "steamapps", "libraryfolders.vdf"), "\"libraryfolders\"\n{\n\t\"0\"\n\t{\n\t\t\"path\"\t\t\"" + steam4.Replace("\\", "\\\\") + "\"\n\t}\n}\n");
            File.WriteAllText(Path.Combine(steam4, "steamapps", "appmanifest_262060.acf"), "\"AppState\"\n{\n\t\"appid\"\t\t\"262060\"\n\t\"name\"\t\t\"Darkest Dungeon\"\n\t\"installdir\"\t\t\"DarkestDungeon\"\n}\n");
            r = CorrerQueSeQueda("(f4)", _exe, _local, "comprobado-preparar", 0, "--comprobar", "--fuera-de-pantalla", "--carpeta", _local, "--simular-steam", steam4,
                "--destino-raiz", _raizF, "--destino-usuario", _usuarioF);
            if (r != null)
            {
                string juego4 = Path.Combine(steam4, "steamapps", "common", "DarkestDungeon");
                _i.Comprobar(r.Any(l => l == "paso:    Bien: instalado en «" + juego4 + "» (Steam no dice si está entero: lo comprueba el instalador) [simulado con --simular-steam]."),
                    "(f4) el paso 3 dice que Steam no dice si esta entero: «" + Primero(r, "paso:    Bien: instalado en") + "»");
                ComprobarResultados("(f4)", r, "1=comprobado, 2=comprobado, 3=no-se-sabe, 4=simulado, 5=simulado");
            }

            ComprobarQueSoloHayRegistro("(f)", _local);
        }

        /// <summary>(h) Una carpeta de trabajo con la ruta tan larga que descomprimir pasaria del limite de Windows (260): lo dice en
        /// llano y no copia ni descomprime nada (sin --comprobar).</summary>
        private void CasoH()
        {
            _i.Decir("");
            _i.Decir("(h) una carpeta de trabajo con la ruta demasiado larga para descomprimir (sin --comprobar)");
            int n = 205 - (_salida.Length + "\\ruta-larga-".Length);
            if (n < 1)
            {
                _i.Decir("  [nota] (h) no se prueba: la carpeta de la prueba ya es demasiado larga (" + _salida.Length + " letras)");
                return;
            }

            string carpeta = Path.Combine(_salida, "ruta-larga-" + new string('x', n));
            var r = CorrerQueSeQueda("(h)", _exe, carpeta, "ruta-larga", 1, "--fuera-de-pantalla", "--carpeta", carpeta, "--destino-raiz", _raizF, "--destino-usuario", _usuarioF);
            if (r == null) return;
            _i.Comprobar(Ultimo(r, "titular: ") == "La carpeta del cooperativo tiene una ruta demasiado larga", "(h) titular: «" + Ultimo(r, "titular: ") + "» (" + carpeta.Length + " letras de carpeta)");
            _i.Comprobar(Bloque(r, "indicación: ").Contains("No se ha copiado ni descomprimido nada"), "(h) dice que no ha copiado ni descomprimido nada");
            ComprobarQueSoloHayRegistro("(h)", carpeta);
        }

        /// <summary>(g) Un paquete ROTO (sin DDCoop.App.dll) en otra carpeta: el instalador lo dice con «✗» y el lanzador para, sin
        /// marca de instalado; la segunda vez aprovecha lo descomprimido y vuelve a parar igual.</summary>
        private void CasoG()
        {
            _i.Decir("");
            _i.Decir("(g) un paquete ROTO (le falta app\\DDCoop.App.dll): el instalador lo dice con «\u2717» y no sigue");
            string publica = Path.Combine(_salida, "publica-paquete-roto");
            string local = Path.Combine(_salida, "local-paquete-roto", "DDCoop");
            Directory.CreateDirectory(publica);
            string exe = Path.Combine(publica, NombreDelExe);
            File.Copy(_exe, exe);
            string roto = Path.Combine(publica, "DDCoop-para-amigos-20261022.zip");
            int quitadas = 0;
            using (var origen = ZipFile.OpenRead(Path.Combine(_publica, _zipNombre)))
            using (var destino = ZipFile.Open(roto, ZipArchiveMode.Create))
            {
                foreach (var e in origen.Entries)
                {
                    if (e.FullName.EndsWith("/app/DDCoop.App.dll", StringComparison.Ordinal))
                    {
                        quitadas++;
                        continue;
                    }

                    var nueva = destino.CreateEntry(e.FullName);
                    using (var de = e.Open())
                    using (var a = nueva.Open())
                        de.CopyTo(a);
                }
            }

            _i.Comprobar(quitadas == 1, "(g) paquete de pega hecho con el de verdad menos app/DDCoop.App.dll (" + roto + ")");
            for (int vuelta = 1; vuelta <= 2; vuelta++)
            {
                string et = vuelta == 1 ? "(g)" : "(g2)";
                var r = CorrerQueSeQueda(et, exe, local, "instalador codigo=1", 1, "--fuera-de-pantalla", "--carpeta", local, "--destino-raiz", _raizF, "--destino-usuario", _usuarioF);
                if (r == null) continue;
                string ind = Bloque(r, "indicación: ");
                string registroRoto = Path.Combine(local, "lanzador.log");
                _i.Comprobar(Ultimo(r, "titular: ") == "No se ha podido instalar el cooperativo", et + " titular: «" + Ultimo(r, "titular: ") + "»");
                // [20-oct-2026] Antes: «El instalador dice: …» + «lo de Instalar.bat ya lo hace el lanzador» + «haz una foto»: ordenes
                // que se contradecian. Ahora: que falla (la primera frase de cada linea con aspa) y UNA salida, el registro a Steven.
                string diag = ind.Split('\n').Length > 1 ? ind.Split('\n')[1].Trim() : "";
                _i.Comprobar(ind.StartsWith("Lo que falla, según el instalador:\r\n" + Logica.Aspa + " ", StringComparison.Ordinal) && diag.Contains("le faltan ficheros: DDCoop.App.dll") &&
                             diag.EndsWith("DDCoop.App.dll.", StringComparison.Ordinal), et + " dice QUE falla (la primera frase de la linea con la aspa): «" + diag + "»");
                _i.Comprobar(ind.Contains("Mándale a Steven el registro «" + registroRoto + "»"), et + " y UNA salida: mandarle a Steven el registro, con su ruta exacta («" + registroRoto + "»)");
                _i.Comprobar(!ind.Contains("Instalar.bat") && !ind.Contains("descomprim") && !ind.Contains("foto"), et + " sin ordenes que se contradicen (ni Instalar.bat, ni volver a descomprimir, ni foto)");
                _i.Comprobar(r.Any(l => l == "botón: «Abrir la carpeta del registro» (abre " + local + " si se pulsa)"), et + " boton para abrir la carpeta del registro (solo si se pulsa)");
                ComprobarResultados(et, r, "1=comprobado, 2=comprobado, 3=comprobado, 4=fallo");
                var pasosDelInstalador = r.Where(l => l.StartsWith("paso:       ", StringComparison.Ordinal)).ToList();
                _i.Comprobar(pasosDelInstalador.Count > 0 && !pasosDelInstalador.Any(l => l.Contains("Instalar.bat") || l.Contains("descomprim") || l.Contains("Abrir el cooperativo.bat") || l.Contains("Cuando lo arregles")),
                    et + " lo que dice el instalador en la ventana (" + pasosDelInstalador.Count + " lineas) no manda nada de Instalar.bat ni de volver a descomprimir (--desde-el-lanzador)");
                if (vuelta == 1)
                    _i.Comprobar(r.Any(l => l.StartsWith("paso:    Junto al paquete no está su huella de referencia («DDCoop-para-amigos-20261022.zip.sha256»)", StringComparison.Ordinal)) &&
                                 r.Any(l => l == "# huella de referencia: no hay"), "(g) un paquete sin .sha256 se usa igual y lo dice (los de antes no lo traen)");
                if (vuelta == 2)
                    _i.Comprobar(r.Any(l => l.StartsWith("paso:    Ya estaba descomprimido en «", StringComparison.Ordinal)) && !r.Any(l => l.StartsWith("paso:    Copiando", StringComparison.Ordinal)),
                        "(g2) la segunda vez aprovecha lo ya descomprimido (no copia ni descomprime otra vez)");
            }

            string final = Path.Combine(local, "DDCoop-para-amigos-20261022");
            _i.Comprobar(Directory.Exists(final) && !File.Exists(Path.Combine(final, "instalado.txt")), "(g) queda descomprimido SIN «instalado.txt» (no se da por instalado)");
            _i.Comprobar(Directory.GetDirectories(local).Count(d => Path.GetFileName(d).Contains(".a-medias-")) == 0, "(g) ninguna carpeta «.a-medias-» (la descompresion se completo y se renombro)");
        }

        /// <summary>(k) [20-oct-2026] Un paquete cuya huella no es la de su «.sha256» (y k2: uno que no se lee): para ANTES de copiar
        /// nada, con UNA salida (el registro a Steven).</summary>
        private void CasoK()
        {
            _i.Decir("");
            _i.Decir("(k) un paquete cuya huella NO es la de su .sha256: para sin copiar ni descomprimir nada");
            string publica = Path.Combine(_salida, "publica-huella-mala");
            string local = Path.Combine(_salida, "local-huella-mala", "DDCoop");
            Directory.CreateDirectory(publica);
            string exe = Path.Combine(publica, NombreDelExe);
            File.Copy(_exe, exe);
            string zip = "DDCoop-para-amigos-20261023.zip";
            File.Copy(Path.Combine(_publica, _zipNombre), Path.Combine(publica, zip));
            string mala = new string('0', 64);
            File.WriteAllText(Path.Combine(publica, zip + ".sha256"), mala + "  " + zip + "\r\n", new UTF8Encoding(false));
            string registro = Path.Combine(local, "lanzador.log");
            var r = CorrerQueSeQueda("(k)", exe, local, "huella-distinta", 1, "--fuera-de-pantalla", "--carpeta", local, "--destino-raiz", _raizF, "--destino-usuario", _usuarioF);
            if (r != null)
            {
                string ind = Bloque(r, "indicación: ");
                _i.Comprobar(Ultimo(r, "titular: ") == "El paquete del cooperativo no es el que preparó Steven", "(k) titular: «" + Ultimo(r, "titular: ") + "»");
                _i.Comprobar(ind.Contains("(" + Logica.HuellaCorta(_huella) + ") no es la de su «.sha256» (" + Logica.HuellaCorta(mala) + ")") && ind.Contains("No se ha copiado ni descomprimido nada") &&
                             ind.Contains("Mándale a Steven el registro «" + registro + "»"), "(k) dice las dos huellas, que no ha copiado nada y que le mande el registro a Steven");
                _i.Comprobar(r.Any(l => l == "# huella de referencia=" + mala + " paquete=" + _huella), "(k) su registro: la huella de referencia y la del paquete");
                _i.Comprobar(r.Any(l => l == "botón: «Abrir la carpeta del registro» (abre " + local + " si se pulsa)"), "(k) boton para abrir la carpeta del registro");
            }

            ComprobarQueSoloHayRegistro("(k)", local);

            _i.Decir("");
            _i.Decir("(k2) un .sha256 que no se lee (no empieza por una huella): para igual");
            File.WriteAllText(Path.Combine(publica, zip + ".sha256"), "esto no es una huella\r\n", new UTF8Encoding(false));
            r = CorrerQueSeQueda("(k2)", exe, local, "huella-ilegible", 1, "--fuera-de-pantalla", "--carpeta", local, "--destino-raiz", _raizF, "--destino-usuario", _usuarioF);
            if (r != null)
            {
                _i.Comprobar(Ultimo(r, "titular: ") == "El paquete del cooperativo no es el que preparó Steven" && Bloque(r, "indicación: ").Contains("no se puede leer"),
                    "(k2) titular «" + Ultimo(r, "titular: ") + "» y dice que su .sha256 no se puede leer");
            }

            ComprobarQueSoloHayRegistro("(k2)", local);
        }

        /// <summary>(n) [20-oct-2026] Sin el zip junto al lanzador y con lo preparado en este usuario SIN la App: antes lo usaba igual y
        /// acababa en «Ha pasado algo que el lanzador no esperaba»; ahora lo dice y para, sin tocar nada.</summary>
        private void CasoN()
        {
            _i.Decir("");
            _i.Decir("(n) sin zip junto al lanzador y con lo preparado SIN la App: lo dice y para");
            string publica = Path.Combine(_salida, "publica-sin-zip");
            string local = Path.Combine(_salida, "local-sin-app", "DDCoop");
            Directory.CreateDirectory(publica);
            string exe = Path.Combine(publica, NombreDelExe);
            File.Copy(_exe, exe);
            string preparado = Path.Combine(local, "DDCoop-para-amigos-20261019");
            string app = Path.Combine(preparado, "DDCoop-para-amigos-20261019", "app");
            Directory.CreateDirectory(app);
            File.WriteAllText(Path.Combine(preparado, "instalado.txt"), "de pega: preparado, pero sin la App\r\n");
            File.WriteAllText(Path.Combine(app, "DDCoop.Instalador.exe"), "de pega");
            var antes = Instantanea(local, true);
            var r = CorrerQueSeQueda("(n)", exe, local, "sin-paquete", 1, "--fuera-de-pantalla", "--carpeta", local);
            if (r != null)
            {
                _i.Comprobar(Ultimo(r, "titular: ") == "Falta el paquete del cooperativo", "(n) titular: «" + Ultimo(r, "titular: ") + "»");
                _i.Comprobar(r.Any(l => l.StartsWith("paso: ", StringComparison.Ordinal) && l.Contains("(«DDCoop-para-amigos-20261019») está incompleto: le falta la App del cooperativo")),
                    "(n) dice que lo preparado esta incompleto (le falta la App)");
                _i.Comprobar(Bloque(r, "indicación: ").Contains("Mándale a Steven el registro «" + Path.Combine(local, "lanzador.log") + "»") && !r.Any(l => l.StartsWith("# excepcion", StringComparison.Ordinal)),
                    "(n) una salida (el registro a Steven) y ninguna excepcion");
            }

            _i.Comprobar(Iguales(antes, Instantanea(local, true)), "(n) en disco nada cambiado ni nuevo (" + antes.Count + " entradas, sin contar su registro)");
        }

        /// <summary>(b) La primera vez en este PC: compara la huella, copia, comprueba, descomprime, instala con la raiz F (y la X de la
        /// ventana, pulsada a mitad de instalar, NO la cierra) y abre la App fuera de pantalla.</summary>
        private void CasoB()
        {
            _i.Decir("");
            _i.Decir("(b) la PRIMERA vez: descomprime, instala con --destino-raiz F --destino-usuario F (con la X pulsada a mitad) y abre la App fuera de pantalla");
            string final = Path.Combine(_local, Logica.CarpetaDelPaquete(_zipNombre));
            string paquete = Path.Combine(final, Logica.CarpetaDelPaquete(_zipNombre));   // el .zip trae su carpeta de arriba
            string appEsperada = Path.Combine(paquete, "app", "DDCoop.App.exe");
            bool pulsada = false;
            Action<List<string>, Process> pulsarLaX = delegate(List<string> s, Process p)
            {
                if (pulsada || !s.Any(l => l == "# ocupado=si")) return;
                IntPtr v = Nativo2.VentanaDe(p.Id, "Cooperativo de Darkest Dungeon");
                if (v == IntPtr.Zero) return;
                // La X de la ventana (y Alt+F4) es WM_SYSCOMMAND SC_CLOSE: WinForms lo cuenta como CloseReason.UserClosing.
                Nativo2.PostMessage(v, 0x0112 /* WM_SYSCOMMAND */, new IntPtr(0xF060) /* SC_CLOSE */, IntPtr.Zero);
                pulsada = true;
                _i.Decir("    (b) pulso la X de la ventana del lanzador (WM_SYSCOMMAND SC_CLOSE) mientras instala");
            };
            // [29-nov-2026] Defecto 2 del revisor en contexto limpio: tras la X, mientras sigue instalando, el aviso se tiene que VER entero
            // en la ventana (no solo en la lista, oculta tras «Ver detalles»), y lo demas que se ve tiene que salir de su registro (leido
            // DESPUES que la ventana: vale la tarjeta de cualquier trozo del principio).
            bool mirada = false, aunInstalando = false, avisoALaVista = false;
            string problemaAMitad = null, pasosAMitad = null;
            string aviso = LoQueSeVe.AvisoDeNoCerrar.Trim();
            Action<List<string>, Process> pulsarLaXYMirar = delegate(List<string> s, Process p)
            {
                pulsarLaX(s, p);
                if (!pulsada || mirada || !s.Any(l => l == "paso: " + LoQueSeVe.AvisoDeNoCerrar)) return;
                IntPtr v = Nativo2.VentanaDe(p.Id, "Cooperativo de Darkest Dungeon");
                if (v == IntPtr.Zero) return;
                List<Hija> hijas = null;
                for (int k = 0; k < 10; k++)   // la ventana lo pone a la vista justo despues de apuntarlo (unos ms)
                {
                    hijas = Hijas(v);
                    if (hijas.Any(h => h.Visible && h.Texto == aviso)) break;
                    Thread.Sleep(100);
                }

                var despues = Sesion(Path.Combine(_local, "lanzador.log"), p.Id);
                mirada = true;
                aunInstalando = !despues.Any(l => l == "# ocupado=no");
                avisoALaVista = hijas.Any(h => h.Visible && h.Texto == aviso);
                problemaAMitad = LoQueSeVe.Problema(hijas.Where(h => h.Visible).Select(h => new Visto { Clase = h.Clase, Texto = h.Texto }).ToList(), despues, true, PasosDelTrabajo);
                // [29-nov-2026] Y el estado (el icono) de cada paso, por su nombre accesible, sale de los «# resultado» del registro.
                pasosAMitad = LoQueSeVe.ProblemaDeLosPasos(hijas.Where(h => h.Visible).Select(h => new Visto { Clase = h.Clase, Texto = h.Texto, Accesible = h.Texto.Length > 0 ? Nativo2.NombreAccesible(h.Hwnd) : null }).ToList(),
                    despues, true, PasosDelTrabajo);
                _i.Decir("    (b) miro la ventana tras la X: aviso a la vista=" + avisoALaVista + ", sigue instalando=" + aunInstalando);
                Capturar(v, Path.Combine(_capturas, "b-tras-la-X-lanzador.png"));
            };
            var r = CorrerQueSeCierraCon("(b)", _exe, _local, TimeSpan.FromMinutes(5), "app-abierta", pulsarLaXYMirar, "--fuera-de-pantalla", "--carpeta", _local, "--destino-raiz", _raizF, "--destino-usuario", _usuarioF);
            if (r == null) return;
            _i.Comprobar(mirada, "(b) se pudo mirar la ventana tras la X (con el aviso ya en su registro)");
            if (mirada && aunInstalando)
            {
                _i.Comprobar(avisoALaVista, "(b) tras la X, mientras sigue instalando, el aviso «" + aviso.Substring(0, 40) + "…» se ve ENTERO en la ventana (un control visible con ese texto)");
                _i.Comprobar(problemaAMitad == null, "(b) a mitad de instalar, lo que se ve (tarjeta, «Paso N de " + PasosDelTrabajo + "», aviso) sale de su registro" + (problemaAMitad == null ? "" : ": " + problemaAMitad));
                _i.Comprobar(pasosAMitad == null, "(b) a mitad de instalar, el icono de cada paso de la tarjeta sale de los «# resultado» de su registro" + (pasosAMitad == null ? "" : ": " + pasosAMitad));
            }
            else if (mirada) _i.Decir("  [nota] (b) acabo de instalar antes de poder mirar la ventana: el aviso a la vista no se pudo comprobar aqui (lo comprueba el arnes)");
            var pasosDelRegistro = LoQueSeVe.Pasos(r.Where(l => l.StartsWith("paso: ", StringComparison.Ordinal)).Select(l => l.Substring(6)));
            _i.Comprobar(string.Join(",", pasosDelRegistro.Select(f => f[3]).ToArray()) == "1,2,3,4,5" && pasosDelRegistro.Count == PasosDelTrabajo,
                "(b) la primera vez tiene los pasos 1 a " + PasosDelTrabajo + " (lo que dicen «Paso N de " + PasosDelTrabajo + "» y «Los " + PasosDelTrabajo + " pasos están bien»): " +
                string.Join(",", pasosDelRegistro.Select(f => f[3]).ToArray()));
            _i.Comprobar(r.Any(l => l.StartsWith("paso:    Primera vez en este usuario de Windows: lo preparo ahora", StringComparison.Ordinal)), "(b) «Primera vez en este usuario de Windows: lo preparo ahora…»");
            _i.Comprobar(r.Any(l => l == "paso:    Huella del paquete comprobada: es la misma que la de su «.sha256» (" + Logica.HuellaCorta(_huella) + ").") &&
                         r.Any(l => l == "# huella de referencia=" + _huella + " paquete=" + _huella), "(b) compara el paquete con su .sha256 ANTES de copiarlo: es la misma");
            _i.Comprobar(r.Any(l => l == "paso:    Copiado y comprobado: la copia es idéntica al original (huella SHA-256 " + Logica.HuellaCorta(_huella) + ")."),
                "(b) «Copiado y comprobado … (huella SHA-256 " + Logica.HuellaCorta(_huella) + ")»");
            _i.Comprobar(r.Any(l => l == "# huella original=" + _huella + " copia=" + _huella), "(b) su registro: huella del original = huella de la copia = la del paquete verificado");
            _i.Comprobar(r.Any(l => l == "paso:    Descomprimido: " + _ficherosDelZip + " ficheros en «" + final + "»."), "(b) «Descomprimido: " + _ficherosDelZip + " ficheros en «" + final + "»»");
            _i.Comprobar(r.Any(l => l.StartsWith("# instalador ", StringComparison.Ordinal) && l.Contains(" --sin-escritorio") && l.Contains(" --desde-el-lanzador") && l.Contains(" --raiz " + Logica.Comillas(_raizF)) &&
                                    l.Contains(" --usuario " + Logica.Comillas(_usuarioF)) && l.Contains(" --juego D:\\SteamLibrary\\steamapps\\common\\DarkestDungeon")),
                "(b) ejecuto su instalador con --sin-escritorio, --desde-el-lanzador, --raiz F, --usuario F y --juego: " + Primero(r, "# instalador "));
            _i.Comprobar(r.Any(l => l.StartsWith("paso:       LISTO. Ahora se abre la App del cooperativo", StringComparison.Ordinal)) && r.Any(l => l == "# instalador codigo=0"),
                "(b) ensena la salida del instalador en la ventana, que acaba en «LISTO. Ahora se abre la App del cooperativo…» (codigo 0)");
            _i.Comprobar(r.Any(l => l.Contains("ya estaba en «" + _raizF + "»: se deja como está")), "(b) el instalador reutiliza la copia del juego F del laboratorio («ya estaba … se deja como está»)");
            // [20-oct-2026] Lo que ensena del instalador: nada de Instalar.bat ni «Abrir el cooperativo.bat», y los DLC por su nombre.
            var pasos = r.Where(l => l.StartsWith("paso: ", StringComparison.Ordinal)).ToList();
            _i.Comprobar(!pasos.Any(l => l.Contains("Instalar.bat") || l.Contains("Abrir el cooperativo.bat") || l.Contains("descomprim")),
                "(b) ninguna linea de la ventana nombra Instalar.bat, «Abrir el cooperativo.bat» ni volver a descomprimir (" + pasos.Count + " lineas)");
            string dlc = pasos.FirstOrDefault(l => l.Contains("· Contenido descargable instalado (")) ?? "";   // «paso: » + 6 del lanzador + «  · » del instalador
            _i.Comprobar(dlc.Length > 0 && dlc.Contains("Crimson Court") && dlc.Contains("Rompescudos") && dlc.Contains("The Butcher's Circus") && !dlc.Contains("580100") && !dlc.Contains("crimson_court") &&
                         !dlc.Contains("otro contenido"), "(b) los DLC con el nombre que les da el juego: «" + dlc.Replace("paso:", "").Trim() + "»");
            _i.Comprobar(pulsada && r.Any(l => l == "# cierre impedido: ocupado") &&
                         r.Any(l => l == "paso:    (Espera, no la cierres todavía: estoy instalando el cooperativo y quedaría a medias. Esta ventana se podrá cerrar en cuanto acabe.)"),
                "(b) la X pulsada a mitad de instalar NO cerro la ventana: lo dice en la lista y sigue (" + r.Count(l => l == "# cierre impedido: ocupado") + " intento(s) impedidos)");
            _i.Comprobar(r.Any(l => l == "paso:    Abierta. Esta ventana se cierra sola.") && Ultimo(r, "titular: ") == "Listo: la App del cooperativo está abierta", "(b) «Abierta. Esta ventana se cierra sola.»");
            ComprobarResultados("(b)", r, "1=comprobado, 2=comprobado, 3=comprobado, 4=comprobado, 5=comprobado");
            _i.Comprobar(LoQueSeVe.ResumenEsperado(r, PasosDelTrabajo) == "Los " + PasosDelTrabajo + " pasos están bien", "(b) con los cinco comprobados, el Listo puede decir «Los 5 pasos están bien»");

            // Lo que quedo en disco.
            _i.Comprobar(File.Exists(Path.Combine(final, _zipNombre)) && Sha256(Path.Combine(final, _zipNombre)) == _huella, "(b) en disco: la copia del .zip en «" + final + "» con la huella del paquete");
            int ficheros = Directory.Exists(paquete) ? Directory.GetFiles(paquete, "*", SearchOption.AllDirectories).Count(f => !f.Substring(paquete.Length).StartsWith(@"\app\datos\", StringComparison.OrdinalIgnoreCase)) : 0;
            _i.Comprobar(ficheros == _ficherosDelZip + 1 && File.Exists(Path.Combine(paquete, "Abrir el cooperativo.bat")),
                "(b) en disco: el paquete descomprimido (" + _ficherosDelZip + " ficheros) + «Abrir el cooperativo.bat» del instalador = " + ficheros + " (sin contar app\\datos)");
            string marca = LeerTodo(Path.Combine(final, "instalado.txt"));
            _i.Comprobar(marca.Contains("sha256=" + _huella) && marca.Contains("raiz=" + _raizF) && marca.Contains("usuario=" + _usuarioF) && marca.Contains("app=" + appEsperada),
                "(b) en disco: «instalado.txt» con la huella, la raiz F, el perfil F y la App");
            // [29-nov-2026, ronda 4] Leve 3 de la ronda 3 del revisor: la instalacion deja constancia de que comprobo la huella con su .sha256.
            _i.Comprobar(marca.Replace("\r\n", "\n").Split('\n').Contains("huella de referencia=" + _huella),
                "(b) en disco: «instalado.txt» deja constancia de que la huella se comprobo con su .sha256 («huella de referencia=" + Logica.HuellaCorta(_huella) + "»)");
            string json = LeerTodo(Path.Combine(paquete, "app", "datos", "app.json"));
            _i.Comprobar(json.Contains("\"Juego\": \"Real\"") && json.Contains(Json(_raizF)) && json.Contains(Json(_usuarioF)),
                "(b) en disco: el app.json que dejo el instalador (juego real, raiz F, perfil F)");
            _i.Comprobar(Directory.GetDirectories(_local).Count(d => Path.GetFileName(d).Contains(".a-medias-")) == 0, "(b) ninguna carpeta «.a-medias-» (se renombro al acabar)");

            CerrarLaApp("(b)", r, appEsperada);
        }

        /// <summary>(c) La segunda vez: va directo a la App (ni copia, ni descomprime, ni instala). La App se QUEDA abierta para (i).</summary>
        private List<string> CasoC()
        {
            _i.Decir("");
            _i.Decir("(c) la SEGUNDA vez: directo a la App (que se queda abierta para el caso (i))");
            string final = Path.Combine(_local, Logica.CarpetaDelPaquete(_zipNombre));
            var antes = Instantanea(_local, true);
            var r = CorrerQueSeCierra("(c)", _exe, _local, TimeSpan.FromMinutes(2), "--fuera-de-pantalla", "--carpeta", _local, "--destino-raiz", _raizF, "--destino-usuario", _usuarioF);
            if (r == null) return null;
            _i.Comprobar(r.Any(l => l.StartsWith("paso:    Ya está preparado en este usuario (el paquete del " + _fechaDelZip + ", «" + _zipNombre + "»): voy directo a la App.", StringComparison.Ordinal)),
                "(c) «Ya está preparado en este usuario (…): voy directo a la App.»");
            _i.Comprobar(!r.Any(l => l.StartsWith("paso:    Copiando", StringComparison.Ordinal) || l.StartsWith("paso:    Descomprimiendo", StringComparison.Ordinal) ||
                                     l.StartsWith("# instalador", StringComparison.Ordinal) || l.StartsWith("paso:    Instalando", StringComparison.Ordinal)),
                "(c) ni copia, ni descomprime, ni ejecuta el instalador");
            var despues = Instantanea(_local, true);
            _i.Comprobar(Iguales(antes, despues), "(c) en disco nada cambiado ni nuevo en la carpeta de trabajo (" + antes.Count + " ficheros; sin contar su registro ni los datos de la App)");
            // [29-nov-2026, ronda 4] El caso feliz sigue con ✓ en el segundo arranque: la instalacion de (b) comprobo la huella.
            ComprobarResultados("(c)", r, "1=comprobado, 2=comprobado, 3=comprobado, 4=comprobado, 5=comprobado");
            _i.Comprobar(LoQueSeVe.ResumenEsperado(r, PasosDelTrabajo) == "Los " + PasosDelTrabajo + " pasos están bien", "(c) el segundo arranque del caso feliz: el Listo puede decir «Los " + PasosDelTrabajo + " pasos están bien»");
            return r;
        }

        /// <summary>(i) [20-oct-2026, defecto M] Con la App de (c) ABIERTA: el lanzador no abre otra (le pide que se vea) y la App abierta
        /// otra vez a mano (como con «Abrir el cooperativo.bat») sale con 3 sin tocar nada. Al final se cierra la de (c).</summary>
        private void CasoI(List<string> deC)
        {
            _i.Decir("");
            _i.Decir("(i) con la App ABIERTA: ni el lanzador ni otra App con los mismos datos abren una segunda");
            string appEsperada = Path.Combine(_local, Logica.CarpetaDelPaquete(_zipNombre), Logica.CarpetaDelPaquete(_zipNombre), "app", "DDCoop.App.exe");
            if (deC == null)
            {
                _i.Mal("(i) no se puede probar: (c) no dejo la App abierta");
                return;
            }

            int pid = PidDeLaApp(deC);
            string registroApp = Path.Combine(Path.GetDirectoryName(appEsperada), "datos", "diagnostico", "app.log");
            if (!_i.Comprobar(pid > 0 && EsperarVentana(pid, "Cooperativo DD1", TimeSpan.FromSeconds(30)) != IntPtr.Zero, "(i) la App de (c) esta abierta (pid " + pid + ") con su ventana")) return;
            int avisos0 = Veces(LeerTodo(registroApp), "ha pedido verme: no me pongo delante (--fuera-de-pantalla)");
            int arranques0 = Veces(LeerTodo(registroApp), "App en marcha.");

            // (i1) El lanzador otra vez: no abre otra; se lo pide a la abierta y se cierra solo.
            var r = CorrerQueSeCierraCon("(i1)", _exe, _local, TimeSpan.FromMinutes(2), "app-ya-abierta", null, "--fuera-de-pantalla", "--carpeta", _local, "--destino-raiz", _raizF, "--destino-usuario", _usuarioF);
            if (r != null)
            {
                _i.Comprobar(r.Any(l => l.StartsWith("# app ya-abierta pid=" + pid + " ", StringComparison.Ordinal)) && !r.Any(l => l.StartsWith("# app pid=", StringComparison.Ordinal)),
                    "(i1) vio la App abierta (" + Primero(r, "# app ya-abierta") + ") y no arranco otra");
                _i.Comprobar(r.Any(l => l == "paso: 5. La App del cooperativo ya estaba abierta: le he pedido que se vea (sin ponerla delante: --fuera-de-pantalla). Esta ventana se cierra sola.") &&
                             Ultimo(r, "titular: ") == "Listo: la App del cooperativo ya estaba abierta", "(i1) «La App del cooperativo ya estaba abierta…»");
            }

            _i.Comprobar(EsperarVeces(registroApp, "ha pedido verme: no me pongo delante (--fuera-de-pantalla)", avisos0 + 1),
                "(i1) la App abierta recibio el aviso del lanzador (su registro: «… ha pedido verme …»)");
            _i.Comprobar(ProcesosDe(appEsperada).SequenceEqual(new[] { pid }), "(i1) sigue habiendo UNA App de esa carpeta (pid " + pid + "): " + string.Join(", ", ProcesosDe(appEsperada)));

            // (i2) La misma App abierta otra vez a mano: pone delante a la primera y sale con 3, sin tocar sus datos.
            var psi = new ProcessStartInfo(appEsperada, "--fuera-de-pantalla");
            psi.UseShellExecute = false;
            psi.WorkingDirectory = Path.GetDirectoryName(appEsperada);
            _i.Decir("    abro otra vez la App a mano: «" + appEsperada + "» --fuera-de-pantalla");
            using (var segunda = Process.Start(psi))
            {
                bool acabo = segunda.WaitForExit(60000);
                _i.Comprobar(acabo && segunda.ExitCode == Logica.CodigoAppYaAbierta,
                    "(i2) la segunda App se cerro sola con codigo " + (acabo ? segunda.ExitCode.ToString(CultureInfo.InvariantCulture) : "(sigue viva: se deja, nunca se fuerza)") + " (3 = ya estaba abierta)");
            }

            _i.Comprobar(EsperarVeces(registroApp, "ha pedido verme: no me pongo delante (--fuera-de-pantalla)", avisos0 + 2), "(i2) la primera recibio su aviso tambien");
            string reg = LeerTodo(registroApp);
            _i.Comprobar(Veces(reg, "App en marcha.") == arranques0 && ProcesosDe(appEsperada).SequenceEqual(new[] { pid }) &&
                         reg.Replace("\r\n", "\n").Split('\n').Where(l => l.Length > 0).All(l => Regex.IsMatch(l, "^\\d{4}-\\d{2}-\\d{2}T")),
                "(i2) sigue UNA App (pid " + pid + ") y su registro esta entero (la segunda no escribio en el)");
            CerrarLaApp("(c)", deC, appEsperada);
        }

        /// <summary>(d0) [20-oct-2026] Con la App de la version anterior ABIERTA y un zip mas nuevo: no prepara el nuevo (copiaria los
        /// datos de una App en marcha y las dos usarian la misma copia del juego): pide cerrarla, sin tocar nada.</summary>
        private void CasoD0()
        {
            _i.Decir("");
            _i.Decir("(d0) con la App anterior ABIERTA y un zip MAS NUEVO de pega (" + _zipMasNuevo + "): no prepara el nuevo y pide cerrarla");
            string viejo = Path.Combine(_local, Logica.CarpetaDelPaquete(_zipNombre));
            string appVieja = Path.Combine(viejo, Logica.CarpetaDelPaquete(_zipNombre), "app", "DDCoop.App.exe");
            string nuevoZip = _zipMasNuevo;
            File.Copy(Path.Combine(_publica, _zipNombre), Path.Combine(_publica, nuevoZip));
            File.WriteAllText(Path.Combine(_publica, nuevoZip + ".sha256"), _huella + "  " + nuevoZip + "\r\n", new UTF8Encoding(false));
            _i.Comprobar(Sha256(Path.Combine(_publica, nuevoZip)) == _huella, "(d0) «" + nuevoZip + "» y su .sha256 junto al lanzador, con el mismo contenido (misma huella)");
            string registroApp = Path.Combine(Path.GetDirectoryName(appVieja), "datos", "diagnostico", "app.log");
            int avisos0 = Veces(LeerTodo(registroApp), "ha pedido verme");
            var psi = new ProcessStartInfo(appVieja, "--fuera-de-pantalla");
            psi.UseShellExecute = false;
            psi.WorkingDirectory = Path.GetDirectoryName(appVieja);
            _i.Decir("    abro la App anterior a mano: «" + appVieja + "» --fuera-de-pantalla");
            using (var app = Process.Start(psi))
            {
                if (!_i.Comprobar(EsperarVentana(app.Id, "Cooperativo DD1", TimeSpan.FromSeconds(30)) != IntPtr.Zero, "(d0) la App anterior esta abierta (pid " + app.Id + ")")) return;
                var r = CorrerQueSeQueda("(d0)", _exe, _local, "app-anterior-abierta", 1, "--fuera-de-pantalla", "--carpeta", _local, "--destino-raiz", _raizF, "--destino-usuario", _usuarioF);
                if (r != null)
                {
                    _i.Comprobar(Ultimo(r, "titular: ") == "Cierra la App del cooperativo para poner la versión nueva", "(d0) titular: «" + Ultimo(r, "titular: ") + "»");
                    _i.Comprobar(r.Any(l => l.StartsWith("# app anterior abierta datos=", StringComparison.Ordinal) && l.EndsWith(" pid=" + app.Id, StringComparison.Ordinal)) &&
                                 !r.Any(l => l.StartsWith("paso:    Copiando", StringComparison.Ordinal)), "(d0) vio la App anterior abierta (pid " + app.Id + ") y no copio nada");
                }

                _i.Comprobar(!Directory.Exists(Path.Combine(_local, Logica.CarpetaDelPaquete(_zipMasNuevo))) && Directory.GetDirectories(_local).Count(d => Path.GetFileName(d).Contains(".a-medias-")) == 0,
                    "(d0) en disco: ni la version nueva ni nada a medias");
                _i.Comprobar(EsperarVeces(registroApp, "ha pedido verme", avisos0 + 1), "(d0) la App anterior recibio el aviso (que se vea)");
                CerrarAppPorPid("(d0)", app.Id, appVieja);
            }
        }

        /// <summary>(d) El zip mas nuevo de pega (de (d0); otro nombre, mismo contenido): vuelve a instalar sin borrar la version anterior
        /// y [20-oct-2026] la nueva HEREDA los datos de la App de la anterior (el nombre, la identidad), copiando; sin seguir enlaces ni
        /// copiar la copia del juego de dentro de los datos.</summary>
        private void CasoD()
        {
            _i.Decir("");
            _i.Decir("(d) el zip MAS NUEVO (" + _zipMasNuevo + "): instala ese sin borrar el anterior y le pasa los datos de la App");
            string viejo = Path.Combine(_local, Logica.CarpetaDelPaquete(_zipNombre));
            string datosViejos = Path.Combine(viejo, Logica.CarpetaDelPaquete(_zipNombre), "app", "datos");
            string nuevoZip = _zipMasNuevo;
            // Los datos de la version anterior, como los tendria el amigo: su nombre, la identidad de su demonio (de pega), la copia del
            // juego que la App se hace dentro de sus datos (no se copia) y un enlace a otra carpeta (no se sigue).
            string jsonViejo = LeerTodo(Path.Combine(datosViejos, "app.json"));
            File.WriteAllText(Path.Combine(datosViejos, "app.json"), Regex.Replace(jsonViejo, "\"Nombre\": \"[^\"]*\"", "\"Nombre\": \"Beto de prueba\""), new UTF8Encoding(false));
            Directory.CreateDirectory(Path.Combine(datosViejos, "demonio"));
            File.WriteAllText(Path.Combine(datosViejos, "demonio", "identidad-de-prueba.txt"), "la identidad de Beto", new UTF8Encoding(false));
            Directory.CreateDirectory(Path.Combine(datosViejos, "juego", "raiz-espejo"));
            File.WriteAllText(Path.Combine(datosViejos, "juego", "raiz-espejo", "no-copiar.txt"), "esto es la copia del juego", new UTF8Encoding(false));
            string fuera = Path.Combine(_salida, "fuera-de-los-datos");
            Directory.CreateDirectory(fuera);
            File.WriteAllText(Path.Combine(fuera, "canario.txt"), "no me copies", new UTF8Encoding(false));
            bool enlace = CrearEnlace(Path.Combine(datosViejos, "enlace-de-prueba"), fuera);
            _i.Comprobar(LeerTodo(Path.Combine(datosViejos, "app.json")).Contains("\"Nombre\": \"Beto de prueba\"") && enlace,
                "(d) los datos de la version anterior: nombre «Beto de prueba», identidad de pega, juego\\raiz-espejo y un enlace (junction) a «" + fuera + "»");
            var antesViejo = Instantanea(viejo, false);
            string final = Path.Combine(_local, Logica.CarpetaDelPaquete(_zipMasNuevo));
            string paqueteNuevo = Path.Combine(final, Logica.CarpetaDelPaquete(_zipNombre));
            string appEsperada = Path.Combine(paqueteNuevo, "app", "DDCoop.App.exe");
            string datosNuevos = Path.Combine(paqueteNuevo, "app", "datos");
            var r = CorrerQueSeCierra("(d)", _exe, _local, TimeSpan.FromMinutes(5), "--fuera-de-pantalla", "--carpeta", _local, "--destino-raiz", _raizF, "--destino-usuario", _usuarioF);
            if (r == null) return;
            _i.Comprobar(r.Any(l => l == "paso:    Hay un paquete más nuevo junto al lanzador (el paquete del " + _fechaDelZipMasNuevo + ", «" + nuevoZip + "»): lo preparo. Lo que ya había («" +
                                    Path.GetFileName(viejo) + "») se queda como está."),
                "(d) «Hay un paquete más nuevo junto al lanzador (…" + _fechaDelZipMasNuevo + "…): lo preparo. Lo que ya había (…) se queda como está.»");
            _i.Comprobar(r.Any(l => l.StartsWith("paso:    Copiado y comprobado", StringComparison.Ordinal)) && r.Any(l => l == "paso:    Descomprimido: " + _ficherosDelZip + " ficheros en «" + final + "».") &&
                         r.Any(l => l == "# instalador codigo=0"), "(d) copia, comprueba, descomprime (" + _ficherosDelZip + ") e instala el nuevo (codigo 0)");
            _i.Comprobar(File.Exists(Path.Combine(final, "instalado.txt")) && LeerTodo(Path.Combine(final, "instalado.txt")).Contains("paquete=" + nuevoZip), "(d) en disco: «instalado.txt» del nuevo");

            // La herencia.
            string herencia = Primero(r, "# herencia origen=");
            _i.Comprobar(r.Any(l => l.StartsWith("paso:    Le paso a esta versión los datos de la App de «" + Path.GetFileName(viejo) + "» (tu nombre, tu último anfitrión y tu identidad en el cooperativo): ", StringComparison.Ordinal)) &&
                         herencia.Contains(" origen=" + datosViejos + " destino=" + datosNuevos + " "), "(d) dice que le pasa los datos de la App de la version anterior (" + herencia + ")");
            string jsonNuevo = LeerTodo(Path.Combine(datosNuevos, "app.json"));
            _i.Comprobar(jsonNuevo.Contains("\"Nombre\": \"Beto de prueba\"") && jsonNuevo.Contains("\"Juego\": \"Real\"") && jsonNuevo.Contains(Json(_raizF)),
                "(d) en disco: el app.json de la version nueva conserva el nombre («Beto de prueba») y el instalador solo cambio lo del juego");
            _i.Comprobar(Directory.GetFiles(datosNuevos, "app.json.antes-de-instalar-*").Any(f => LeerTodo(f).Contains("\"Nombre\": \"Beto de prueba\"")),
                "(d) el instalador guardo copia del app.json heredado antes de tocarlo");
            _i.Comprobar(LeerTodo(Path.Combine(datosNuevos, "demonio", "identidad-de-prueba.txt")) == "la identidad de Beto", "(d) la identidad del demonio, copiada");
            _i.Comprobar(!Directory.Exists(Path.Combine(datosNuevos, "juego", "raiz-espejo")) && herencia.Contains("juego\\raiz-espejo (copia del juego: se rehace sola)"),
                "(d) juego\\raiz-espejo NO se copio (se rehace sola)");
            _i.Comprobar(!Directory.Exists(Path.Combine(datosNuevos, "enlace-de-prueba")) && !File.Exists(Path.Combine(datosNuevos, "enlace-de-prueba", "canario.txt")) &&
                         herencia.Contains("enlace-de-prueba (enlace: no se sigue)"), "(d) el enlace NO se siguio ni se copio");
            var despuesViejo = Instantanea(viejo, false);
            _i.Comprobar(antesViejo.Count > _ficherosDelZip && Iguales(antesViejo, despuesViejo), "(d) en disco: la version anterior sigue ENTERA e igual, sus datos incluidos (" + despuesViejo.Count + " entradas, mismas huellas)");
            CerrarLaApp("(d)", r, appEsperada);
        }

        /// <summary>(d2) [29-nov-2026] Leve 6 de las rondas 1 y 2 del revisor: un paquete aun mas nuevo SIN su «.sha256» (como los de antes
        /// del 20-oct): lo prepara e instala igual, pero el paso 4 no se pudo comprobar del todo (no se sabe si es el que preparo Steven):
        /// el trabajo dice «no-se-sabe», lo dice con palabras en su ultima linea y el Listo NO dice «Los 5 pasos están bien».</summary>
        private void CasoD2()
        {
            _i.Decir("");
            string claveDelZip = Logica.ClaveDeFecha(_zipNombre);
            if (claveDelZip.Length < 8)
            {
                _i.Mal("(d2) no se puede probar: el paquete no lleva fecha en el nombre («" + _zipNombre + "»)");
                return;
            }

            string nuevoZip = Logica.PrefijoDelPaquete + DateTime.ParseExact(claveDelZip.Substring(0, 8), "yyyyMMdd", CultureInfo.InvariantCulture).AddDays(2).ToString("yyyyMMdd", CultureInfo.InvariantCulture) + ".zip";
            _i.Decir("(d2) un zip AUN MAS NUEVO (" + nuevoZip + ") SIN su .sha256: lo prepara, pero el paso 4 queda «sin poder comprobarlo» y el Listo no dice que los 5 esten bien");
            File.Copy(Path.Combine(_publica, _zipNombre), Path.Combine(_publica, nuevoZip));
            _i.Comprobar(Sha256(Path.Combine(_publica, nuevoZip)) == _huella && !File.Exists(Path.Combine(_publica, nuevoZip + ".sha256")), "(d2) «" + nuevoZip + "» junto al lanzador, mismo contenido y SIN .sha256");
            string final = Path.Combine(_local, Logica.CarpetaDelPaquete(nuevoZip));
            string appEsperada = Path.Combine(final, Logica.CarpetaDelPaquete(_zipNombre), "app", "DDCoop.App.exe");
            var r = CorrerQueSeCierra("(d2)", _exe, _local, TimeSpan.FromMinutes(5), "--fuera-de-pantalla", "--carpeta", _local, "--destino-raiz", _raizF, "--destino-usuario", _usuarioF);
            if (r == null) return;
            _i.Comprobar(r.Any(l => l.StartsWith("paso:    Junto al paquete no está su huella de referencia («" + nuevoZip + ".sha256»)", StringComparison.Ordinal)) && r.Any(l => l == "# huella de referencia: no hay") &&
                         r.Any(l => l == "# instalador codigo=0"), "(d2) dice que no tiene su huella de referencia, sigue e instala (codigo 0)");
            var pasos4 = LoQueSeVe.Pasos(r.Where(l => l.StartsWith("paso: ", StringComparison.Ordinal)).Select(l => l.Substring(6)));
            string ultima4 = pasos4.Count >= 4 ? pasos4[3][1] : "";
            _i.Comprobar(ultima4 == "Lo que no he podido comprobar: que el paquete sea el que preparó Steven (junto a él no estaba su «" + nuevoZip + ".sha256»).",
                "(d2) la ultima linea del paso 4 (la que se ve en la tarjeta) dice con palabras lo que no se pudo comprobar: «" + ultima4 + "»");
            ComprobarResultados("(d2)", r, "1=comprobado, 2=comprobado, 3=comprobado, 4=no-se-sabe, 5=comprobado");
            string resumen = LoQueSeVe.ResumenEsperado(r, PasosDelTrabajo);
            _i.Comprobar(resumen == "4 de " + PasosDelTrabajo + " pasos comprobados; 1 sin poder comprobarlo", "(d2) el Listo tiene que decir «" + resumen + "» y no «Los " + PasosDelTrabajo + " pasos están bien»");
            // [29-nov-2026, ronda 4] Leve 2 de la ronda 3 del revisor: y, debajo, cual y por que (la linea del trabajo, entera).
            var porQue = LoQueSeVe.PorQueEsperado(r);
            _i.Comprobar(porQue.Count == 1 && porQue[0] == ultima4, "(d2) el Listo tiene que ensenar ademas, entera, la linea de lo que no se pudo comprobar: «" + string.Join(" | ", porQue.ToArray()) + "»");
            CerrarLaApp("(d2)", r, appEsperada);
        }

        /// <summary>(d3) [29-nov-2026, ronda 4] Leve 3 de la ronda 3 del revisor: lo que «no se sabe» no se recordaba entre arranques. El
        /// SEGUNDO arranque con el paquete de (d2) (sin su .sha256) decia «Ya está preparado…» con el paso 4 «comprobado» y el Listo «Los 5
        /// pasos están bien» de un paquete que nunca se comprobo. Ahora: (d3) otra vez sin el .sha256: «no-se-sabe» y la misma linea;
        /// (n2) sin ningun zip junto al lanzador (usa lo preparado, el de (d2)): igual; (d4) con su .sha256 puesto despues: se compara
        /// ahora con lo instalado y es «comprobado»; (d5) una instalacion de una entrega anterior (su «instalado.txt» sin la constancia)
        /// con el .sha256: «comprobado»; (d6) y sin el: «no-se-sabe». En ninguno se copia, descomprime ni instala, ni cambia el disco.</summary>
        private void CasoD3()
        {
            _i.Decir("");
            string claveDelZip = Logica.ClaveDeFecha(_zipNombre);
            if (claveDelZip.Length < 8)
            {
                _i.Mal("(d3) no se puede probar: el paquete no lleva fecha en el nombre («" + _zipNombre + "»)");
                return;
            }

            string zip = Logica.PrefijoDelPaquete + DateTime.ParseExact(claveDelZip.Substring(0, 8), "yyyyMMdd", CultureInfo.InvariantCulture).AddDays(2).ToString("yyyyMMdd", CultureInfo.InvariantCulture) + ".zip";   // el de (d2)
            string final = Path.Combine(_local, Logica.CarpetaDelPaquete(zip));
            string marca = Path.Combine(final, "instalado.txt");
            string appEsperada = Path.Combine(final, Logica.CarpetaDelPaquete(_zipNombre), "app", "DDCoop.App.exe");
            string sha = Path.Combine(_publica, zip + ".sha256");
            string sinSha = "Lo que no he podido comprobar: que el paquete sea el que preparó Steven (junto a él no estaba su «" + zip + ".sha256»).";
            _i.Decir("(d3) el SEGUNDO arranque con el paquete de (d2) (" + zip + "), aun sin su .sha256: el paso 4 sigue «sin poder comprobarlo»");
            if (!_i.Comprobar(File.Exists(marca) && !File.Exists(sha), "(d3) el paquete de (d2) esta preparado («instalado.txt») y sigue sin su .sha256 junto al lanzador")) return;
            _i.Comprobar(LeerTodo(marca).Replace("\r\n", "\n").Split('\n').Contains("huella de referencia=no había"),
                "(d3) la instalacion de (d2) dejo constancia en «instalado.txt» de que no pudo comprobar la huella («huella de referencia=no había»)");
            SegundoArranque("(d3)", _exe, zip, "no-se-sabe", sinSha, appEsperada);

            _i.Decir("");
            _i.Decir("(n2) sin ningun zip junto al lanzador: usa lo preparado (el de (d2), nunca comprobado): el paso 4, «sin poder comprobarlo»");
            string publica = Path.Combine(_salida, "publica-sin-zip-2");
            Directory.CreateDirectory(publica);
            string exe2 = Path.Combine(publica, NombreDelExe);
            File.Copy(_exe, exe2);
            SegundoArranque("(n2)", exe2, zip, "no-se-sabe", "Lo que no he podido comprobar: que el paquete sea el que preparó Steven (ni él ni su «" + zip + ".sha256» están junto al lanzador).", appEsperada);

            _i.Decir("");
            _i.Decir("(d4) con su .sha256 puesto DESPUES junto al lanzador: se compara ahora con lo que se instalo y el paso 4 queda comprobado");
            File.WriteAllText(sha, _huella + "  " + zip + "\r\n", new UTF8Encoding(false));
            SegundoArranque("(d4)", _exe, zip, "comprobado", null, appEsperada);

            _i.Decir("");
            _i.Decir("(d5) una instalacion de una entrega anterior (su «instalado.txt» sin la constancia de la huella), con el .sha256: comprobado");
            var lineas = LeerTodo(marca).Replace("\r\n", "\n").Split('\n').Where(l => !l.StartsWith("huella de referencia=", StringComparison.Ordinal)).ToArray();
            File.WriteAllText(marca, string.Join("\r\n", lineas), new UTF8Encoding(false));
            _i.Comprobar(!LeerTodo(marca).Contains("huella de referencia="), "(d5) «instalado.txt» como lo dejaba la entrega anterior (sin «huella de referencia=»)");
            SegundoArranque("(d5)", _exe, zip, "comprobado", null, appEsperada);

            _i.Decir("");
            _i.Decir("(d6) esa instalacion de antes y SIN el .sha256 (apartado, no borrado): «sin poder comprobarlo»");
            File.Move(sha, sha + ".apartado");
            SegundoArranque("(d6)", _exe, zip, "no-se-sabe", sinSha, appEsperada);
        }

        /// <summary>[29-nov-2026, ronda 4] Un arranque con el paquete <paramref name="zip"/> ya preparado: va directo a la App (sin copiar,
        /// descomprimir ni instalar, sin cambiar el disco), el trabajo dice del paso 4 <paramref name="paso4"/> y, si no se pudo comprobar,
        /// su ultima linea es <paramref name="linea"/> (la que el Listo ensena debajo del resumen); el Listo no dice «Los 5 pasos están
        /// bien» salvo con los cinco comprobados.</summary>
        private void SegundoArranque(string et, string exe, string zip, string paso4, string linea, string appEsperada)
        {
            var antes = Instantanea(_local, true);
            var r = CorrerQueSeCierra(et, exe, _local, TimeSpan.FromMinutes(2), "--fuera-de-pantalla", "--carpeta", _local, "--destino-raiz", _raizF, "--destino-usuario", _usuarioF);
            if (r == null) return;
            string directo = Primero(r, "paso:    Ya está preparado en este usuario (");
            if (directo.Length == 0) directo = Primero(r, "paso:    No encuentro el paquete junto al lanzador, pero en este usuario ya hay uno preparado");
            _i.Comprobar(directo.Contains("«" + zip + "»") || directo.Contains("«" + Logica.CarpetaDelPaquete(zip) + "»"), et + " va directo a lo preparado: «" + directo.Replace("paso:", "").Trim() + "»");
            _i.Comprobar(!r.Any(l => l.StartsWith("paso:    Copiando", StringComparison.Ordinal) || l.StartsWith("paso:    Descomprimiendo", StringComparison.Ordinal) ||
                                     l.StartsWith("# instalador", StringComparison.Ordinal) || l.StartsWith("paso:    Instalando", StringComparison.Ordinal)),
                et + " ni copia, ni descomprime, ni ejecuta el instalador");
            ComprobarResultados(et, r, "1=comprobado, 2=comprobado, 3=comprobado, 4=" + paso4 + ", 5=comprobado");
            var pasos = LoQueSeVe.Pasos(r.Where(l => l.StartsWith("paso: ", StringComparison.Ordinal)).Select(l => l.Substring(6)));
            string ultima4 = pasos.Count >= 4 ? pasos[3][1] : "";
            if (linea != null) _i.Comprobar(ultima4 == linea, et + " la ultima linea del paso 4 dice lo que no se pudo comprobar: «" + ultima4 + "»");
            else _i.Comprobar(r.Any(l => l == "paso:    Huella del paquete comprobada: es la misma que la de su «.sha256» (" + Logica.HuellaCorta(_huella) + ").") && !r.Any(l => l.Contains("Lo que no he podido comprobar")),
                et + " lo comprueba ahora: «Huella del paquete comprobada: es la misma que la de su «.sha256» (" + Logica.HuellaCorta(_huella) + ").»");
            string resumen = LoQueSeVe.ResumenEsperado(r, PasosDelTrabajo);
            string esperado = paso4 == "comprobado" ? "Los " + PasosDelTrabajo + " pasos están bien" : "4 de " + PasosDelTrabajo + " pasos comprobados; 1 sin poder comprobarlo";
            _i.Comprobar(resumen == esperado, et + " el Listo tiene que decir «" + esperado + "» (segun su registro: «" + resumen + "»)");
            var porQue = LoQueSeVe.PorQueEsperado(r);
            _i.Comprobar(linea == null ? porQue.Count == 0 : porQue.Count == 1 && porQue[0] == linea, et + " y debajo del resumen: «" + string.Join(" | ", porQue.ToArray()) + "»");
            _i.Comprobar(Iguales(antes, Instantanea(_local, true)), et + " en disco nada cambiado ni nuevo en la carpeta de trabajo (" + antes.Count + " ficheros; sin contar su registro ni los datos de la App)");
            CerrarLaApp(et, r, appEsperada);
        }

        /// <summary>[29-nov-2026] Lo que dijo el trabajo de cada paso en su registro («# resultado paso=N <clave>»), en orden: «1=…, 2=…».</summary>
        private void ComprobarResultados(string et, List<string> r, string esperado)
        {
            string dicho = string.Join(", ", LoQueSeVe.Resultados(r).OrderBy(x => x.Key).Select(x => x.Key + "=" + x.Value).ToArray());
            _i.Comprobar(dicho == esperado, et + " lo que dice el trabajo de cada paso en su registro: " + dicho + (dicho == esperado ? "" : " (se esperaba " + esperado + ")"));
        }

        // ---- Ayudas de los casos nuevos (20-oct-2026) ------------------------------------------------------------------

        private static int PidDeLaApp(List<string> r)
        {
            string linea = Primero(r, "# app pid=");
            int pid;
            return linea.Length > 0 && int.TryParse(linea.Substring("# app pid=".Length).Split(' ')[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out pid) ? pid : 0;
        }

        /// <summary>Los pid de los procesos que corren ESE .exe (comparado por su ruta).</summary>
        private static List<int> ProcesosDe(string exe)
        {
            var r = new List<int>();
            foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe)))
            {
                using (p)
                {
                    try
                    {
                        if (string.Equals(p.MainModule.FileName, exe, StringComparison.OrdinalIgnoreCase)) r.Add(p.Id);
                    }
                    catch (Exception)
                    {
                    }
                }
            }

            r.Sort();
            return r;
        }

        private static int Veces(string texto, string trozo)
        {
            int n = 0, k = 0;
            while ((k = texto.IndexOf(trozo, k, StringComparison.Ordinal)) >= 0)
            {
                n++;
                k += trozo.Length;
            }

            return n;
        }

        private static bool EsperarVeces(string fichero, string trozo, int veces)
        {
            var reloj = Stopwatch.StartNew();
            while (reloj.Elapsed < TimeSpan.FromSeconds(15))
            {
                if (Veces(LeerTodo(fichero), trozo) >= veces) return true;
                Thread.Sleep(200);
            }

            return false;
        }

        /// <summary>Un enlace de carpeta (junction) de la prueba, con el mklink del propio Windows (no pide administrador).</summary>
        private bool CrearEnlace(string enlace, string destino)
        {
            var psi = new ProcessStartInfo("cmd.exe", "/d /c mklink /J \"" + enlace + "\" \"" + destino + "\"");
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            using (var p = Process.Start(psi))
            {
                string salida = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
                p.WaitForExit();
                _i.Decir("    mklink /J: " + salida.Trim());
                return p.ExitCode == 0 && (new DirectoryInfo(enlace).Attributes & FileAttributes.ReparsePoint) != 0;
            }
        }

        // ---- Correr el lanzador ---------------------------------------------------------------------------------------

        /// <summary>Un caso en que la ventana se queda abierta (comprobar o algo que falta): espera su «# fin», compara la ventana con
        /// su registro, hace una captura, la cierra con WM_CLOSE y mira su codigo de salida. Devuelve las lineas de su sesion.</summary>
        private List<string> CorrerQueSeQueda(string et, string exe, string carpeta, string motivo, int codigoEsperado, params string[] args)
        {
            string log = Path.Combine(carpeta, "lanzador.log");
            using (var p = Lanzar(exe, args))
            {
                var r = EsperarFin(log, p, TimeSpan.FromSeconds(60));
                string fin = Primero(r, "# fin ");
                if (!_i.Comprobar(fin == "# fin codigo=" + codigoEsperado + " motivo=" + motivo + " cierre=persona", et + " su registro acaba en «" + fin + "»"))
                {
                    if (p.HasExited) _i.Decir("    (el lanzador ya termino con codigo " + p.ExitCode + ")");
                    else CerrarConWmClose(et + " lanzador", p, Nativo2.VentanaDe(p.Id, "Cooperativo de Darkest Dungeon"), -1);
                    return null;
                }

                IntPtr v = EsperarVentana(p.Id, "Cooperativo de Darkest Dungeon", TimeSpan.FromSeconds(10));
                if (v == IntPtr.Zero)
                {
                    _i.Mal(et + " no encuentro la ventana del lanzador (pid " + p.Id + ")");
                    return r;
                }

                ComprobarFueraDePantalla(et + " la ventana del lanzador", v);
                CompararVentana(et, v, r);
                CompararLoQueSeVe(et, Hijas(v), r, false);
                Capturar(v, Path.Combine(_capturas, et.Trim('(', ')') + "-lanzador.png"));
                CerrarConWmClose(et + " lanzador", p, v, codigoEsperado);
                return r;
            }
        }

        /// <summary>Un caso en que el lanzador acaba solo (abre la App y se cierra): espera a que termine y mira su codigo (0).</summary>
        private List<string> CorrerQueSeCierra(string et, string exe, string carpeta, TimeSpan plazo, params string[] args)
        {
            return CorrerQueSeCierraCon(et, exe, carpeta, plazo, "app-abierta", null, args);
        }

        /// <summary>Como <see cref="CorrerQueSeCierra"/>, con el motivo de su «# fin» y algo que hacer cada vez que se lee su registro
        /// mientras trabaja (p. ej. pulsar la X a mitad de instalar).</summary>
        private List<string> CorrerQueSeCierraCon(string et, string exe, string carpeta, TimeSpan plazo, string motivo, Action<List<string>, Process> alLeer, params string[] args)
        {
            string log = Path.Combine(carpeta, "lanzador.log");
            var reloj = Stopwatch.StartNew();
            using (var p = Lanzar(exe, args))
            {
                var r = EsperarFin(log, p, plazo, alLeer);
                string fin = Primero(r, "# fin ");
                if (fin.EndsWith(" cierre=persona", StringComparison.Ordinal))
                {
                    // Algo fallo y la ventana espera a la persona: se dice, se cierra con WM_CLOSE y no se espera mas.
                    _i.Mal(et + " el lanzador paro en vez de abrir la App («" + fin + "»)");
                    foreach (var l in r) _i.Decir("      | " + l);
                    CerrarConWmClose(et + " lanzador", p, Nativo2.VentanaDe(p.Id, "Cooperativo de Darkest Dungeon"), -1);
                    return null;
                }

                // Si aun no se ha cerrado (espera 1,5 s), se mira su ventana: tiene que decir lo mismo que su registro.
                IntPtr v = p.HasExited ? IntPtr.Zero : Nativo2.VentanaDe(p.Id, "Cooperativo de Darkest Dungeon");
                if (v != IntPtr.Zero)
                {
                    var hijas = Hijas(v);
                    if (!p.HasExited && hijas.Count > 0)
                    {
                        CompararVentana(et, v, r);
                        CompararLoQueSeVe(et, hijas, r, false);   // [29-nov-2026] con lo leido ANTES de que se cierre sola
                    }
                    else _i.Decir("  [nota] " + et + " se cerro antes de poder leer su ventana: consta su registro");
                }
                else
                {
                    _i.Decir("  [nota] " + et + " se cerro antes de poder leer su ventana: consta su registro");
                }

                bool acabo = p.WaitForExit((int)Math.Max(1000, (plazo - reloj.Elapsed).TotalMilliseconds));
                if (!_i.Comprobar(acabo && p.ExitCode == 0 && fin == "# fin codigo=0 motivo=" + motivo + " cierre=solo",
                        et + " el lanzador " + (motivo == "app-abierta" ? "abrio la App" : "acabo («" + motivo + "»)") + " y se cerro SOLO con codigo " + (acabo ? p.ExitCode.ToString(CultureInfo.InvariantCulture) : "(sigue vivo)") +
                        " en " + reloj.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " s («" + fin + "»)"))
                {
                    if (!acabo) CerrarConWmClose(et + " lanzador", p, Nativo2.VentanaDe(p.Id, "Cooperativo de Darkest Dungeon"), -1);
                    foreach (var l in r) _i.Decir("      | " + l);
                    var app = Primero(r, "# app pid=");
                    if (app.Length > 0) CerrarLaApp(et, r, null);   // que no quede viva
                    return null;
                }

                return r;
            }
        }

        private Process Lanzar(string exe, string[] args)
        {
            var psi = new ProcessStartInfo(exe, string.Join(" ", args.Select(a => Logica.Comillas(a)).ToArray()));
            psi.UseShellExecute = false;
            psi.WorkingDirectory = Path.GetDirectoryName(exe);
            _i.Decir("    lanzo: «" + Path.GetFileName(exe) + "» " + psi.Arguments);
            var p = Process.Start(psi);
            var h = p.Handle;   // para poder leer su codigo de salida al acabar
            GC.KeepAlive(h);
            return p;
        }

        private List<string> EsperarFin(string log, Process p, TimeSpan plazo, Action<List<string>, Process> alLeer = null)
        {
            var reloj = Stopwatch.StartNew();
            List<string> s = new List<string>();
            while (reloj.Elapsed < plazo)
            {
                s = Sesion(log, p.Id);
                if (s.Any(l => l.StartsWith("# fin ", StringComparison.Ordinal))) return s;
                if (alLeer != null && !p.HasExited) alLeer(s, p);
                if (p.HasExited)
                {
                    Thread.Sleep(300);
                    return Sesion(log, p.Id);
                }

                Thread.Sleep(200);
            }

            return s;
        }

        /// <summary>Las lineas del registro de ESA ejecucion (desde su «# inicio pid=…»), sin la hora delante.</summary>
        private static List<string> Sesion(string log, int pid)
        {
            var todas = LeerTodo(log).Replace("\r\n", "\n").Split('\n')
                .Select(l => l.Length >= 22 && l.Substring(19, 3) == " | " ? l.Substring(22) : l).ToList();
            int desde = todas.FindLastIndex(l => l.StartsWith("# inicio pid=" + pid + " ", StringComparison.Ordinal));
            if (desde < 0) return new List<string>();
            int hasta = todas.FindIndex(desde + 1, l => l.StartsWith("# inicio pid=", StringComparison.Ordinal));
            var r = todas.GetRange(desde, (hasta < 0 ? todas.Count : hasta) - desde);
            while (r.Count > 0 && r[r.Count - 1].Length == 0) r.RemoveAt(r.Count - 1);
            return r;
        }

        private void CompararVentana(string et, IntPtr v, List<string> r)
        {
            var hijas = Hijas(v);
            string titular = Ultimo(r, "titular: ");
            string ind = Bloque(r, "indicación: ");
            var pasos = r.Where(l => l.StartsWith("paso: ", StringComparison.Ordinal)).Select(l => l.Substring(6)).ToList();
            var edit = hijas.FirstOrDefault(h => h.Clase.IndexOf("EDIT", StringComparison.OrdinalIgnoreCase) >= 0);
            // La lista de la ventana es cada paso seguido de «\r\n» (tambien los vacios): se compara el texto entero, tal cual.
            string esperado = string.Concat(pasos.Select(p => p + "\r\n").ToArray());
            string visto = edit == null ? "" : edit.Texto;
            var lineas = visto == esperado ? pasos : visto.Replace("\r\n", "\n").Split('\n').ToList();
            _i.Comprobar(Texto(v) == "Cooperativo de Darkest Dungeon", et + " la ventana se llama «" + Texto(v) + "»");
            _i.Comprobar(hijas.Any(h => h.Visible && h.Texto == titular), et + " la ventana ensena de titular lo mismo que su registro: «" + titular + "»");
            _i.Comprobar(ind.Length == 0 ? !hijas.Any(h => h.Visible && h.Clase.IndexOf("STATIC", StringComparison.OrdinalIgnoreCase) >= 0 && h.Texto.Length > 0 && h.Texto != titular)
                                         : hijas.Any(h => h.Visible && h.Texto == ind),
                et + " la ventana ensena lo que hay que hacer igual que su registro (" + ind.Length + " letras)");
            _i.Comprobar(visto == esperado, et + " la lista de pasos de la ventana = las " + pasos.Count + " lineas «paso:» de su registro, letra a letra" +
                                           (visto == esperado ? "" : " (ventana: " + lineas.Count + " trozos, " + visto.Length + " letras; registro: " + esperado.Length + ")"));
            var boton = Primero(r, "botón: «");
            if (boton.Length > 0)
            {
                string texto = boton.Substring("botón: «".Length, boton.IndexOf("» (abre ", StringComparison.Ordinal) - "botón: «".Length);
                _i.Comprobar(hijas.Any(h => h.Visible && h.Clase.IndexOf("BUTTON", StringComparison.OrdinalIgnoreCase) >= 0 && h.Texto == texto), et + " la ventana tiene el boton «" + texto + "»");
            }

            _i.Comprobar(hijas.Any(h => h.Visible && h.Clase.IndexOf("BUTTON", StringComparison.OrdinalIgnoreCase) >= 0 && h.Texto == "Cerrar"), et + " y el boton «Cerrar»");
        }

        /// <summary>Trabajo.Pasos (el probador no compila Trabajo.cs): (b) comprueba que la primera vez de verdad tiene los pasos 1 a 5.</summary>
        private const int PasosDelTrabajo = 5;

        /// <summary>[29-nov-2026] Lo que se VE sin abrir «Ver detalles» (la tarjeta, «Paso N de 5», la linea del Listo, el aviso de «no la
        /// cierres») sale de su registro, y se ve lo que tiene que verse (Probador\LoQueSeVe.cs). Defecto 4 del revisor en contexto limpio:
        /// CompararVentana compara la lista entera, que desde el lienzo va oculta tras «Ver detalles»; esto mira lo que se ve.</summary>
        private void CompararLoQueSeVe(string et, List<Hija> hijas, List<string> r, bool aMitad)
        {
            var vistos = hijas.Where(h => h.Visible).Select(h => new Visto { Clase = h.Clase, Texto = h.Texto }).ToList();
            string problema = LoQueSeVe.Problema(vistos, r, aMitad, PasosDelTrabajo);
            _i.Comprobar(problema == null, et + " lo que se ve sin «Ver detalles» (" + vistos.Count(x => x.Texto.Length > 0) + " textos visibles) sale de su registro" +
                                           (problema == null ? "" : ": " + problema));
            CompararLosPasos(et, hijas, r, aMitad);
            // [29-nov-2026, ronda 4] En Listo, ademas del resumen, cual no se pudo comprobar y por que (leve 2 de la ronda 3 del revisor).
            var porQue = LoQueSeVe.PorQueEsperado(r);
            if (!aMitad && porQue.Count > 0)
            {
                string falta = LoQueSeVe.ProblemaDelPorQue(vistos, r);
                _i.Comprobar(falta == null, et + " en Listo se ve, entera, la linea de lo que no se pudo comprobar («" + porQue[0] + "»)" + (falta == null ? "" : ": " + falta));
            }
        }

        /// <summary>[29-nov-2026] Leves 5 y 6 de las rondas 1 y 2 del revisor: el estado (el icono) de cada paso de la tarjeta sale de lo que
        /// dijo el trabajo en su registro («# resultado paso=N …»), leido desde fuera en el nombre accesible de la tarjeta (MSAA), y el Listo
        /// dice «Los 5 pasos están bien» solo si los cinco estan comprobados (si no, el numero real). Probador\LoQueSeVe.cs.</summary>
        private void CompararLosPasos(string et, List<Hija> hijas, List<string> r, bool aMitad)
        {
            var vistos = hijas.Where(h => h.Visible).Select(h => new Visto { Clase = h.Clase, Texto = h.Texto, Accesible = h.Texto.Length > 0 ? Nativo2.NombreAccesible(h.Hwnd) : null }).ToList();
            string problema = LoQueSeVe.ProblemaDeLosPasos(vistos, r, aMitad, PasosDelTrabajo);
            var res = LoQueSeVe.Resultados(r);
            _i.Comprobar(problema == null, et + " el icono de cada paso de la tarjeta (su nombre accesible) y el resumen salen de lo que dijo el trabajo en su registro (" +
                                           (res.Count == 0 ? "sin «# resultado»" : string.Join(", ", res.OrderBy(x => x.Key).Select(x => x.Key + "=" + x.Value).ToArray())) + ")" +
                                           (problema == null ? "" : ": " + problema));
        }

        private void CerrarConWmClose(string et, Process p, IntPtr v, int codigoEsperado)
        {
            if (p.HasExited)
            {
                _i.Comprobar(codigoEsperado < 0 || p.ExitCode == codigoEsperado, et + " ya habia terminado (codigo " + p.ExitCode + ")");
                return;
            }

            if (v == IntPtr.Zero) v = Nativo2.VentanaDe(p.Id, null);
            Nativo2.PostMessage(v, 0x0010 /* WM_CLOSE */, IntPtr.Zero, IntPtr.Zero);
            bool acabo = p.WaitForExit(30000);
            if (!acabo) _i.Mal(et + " (pid " + p.Id + ") no se cerro en 30 s con WM_CLOSE: se deja vivo (nunca se fuerza)");
            else if (codigoEsperado >= 0) _i.Comprobar(p.ExitCode == codigoEsperado, et + " se cerro con WM_CLOSE y salio con codigo " + p.ExitCode + " (se esperaba " + codigoEsperado + ")");
        }

        /// <summary>La App que abrio el lanzador (por el pid de su registro): que es la esperada, que esta fuera de la pantalla y sin
        /// foco, que su registro dice que leyo su configuracion del juego real, y que se cierra con WM_CLOSE con codigo 0.</summary>
        private void CerrarLaApp(string et, List<string> r, string appEsperada)
        {
            string linea = Primero(r, "# app pid=");
            int pid;
            if (linea.Length == 0 || !int.TryParse(linea.Substring("# app pid=".Length).Split(' ')[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out pid))
            {
                _i.Mal(et + " su registro no dice que App abrio");
                return;
            }

            CerrarAppPorPid(et, pid, appEsperada);
        }

        /// <summary>Lo de <see cref="CerrarLaApp"/> con la App por su pid (tambien la que abre la prueba sin el lanzador).</summary>
        private void CerrarAppPorPid(string et, int pid, string appEsperada)
        {
            Process app;
            try
            {
                app = Process.GetProcessById(pid);
            }
            catch (ArgumentException)
            {
                _i.Mal(et + " la App (pid " + pid + ") ya no esta viva");
                return;
            }

            using (app)
            {
                var h = app.Handle;
                GC.KeepAlive(h);
                string ruta = "";
                try
                {
                    ruta = app.MainModule.FileName;
                }
                catch (Exception ex)
                {
                    ruta = "(no se pudo leer: " + ex.Message + ")";
                }

                if (appEsperada == null)
                {
                    CerrarConWmClose(et + " App", app, Nativo2.VentanaDe(pid, "Cooperativo DD1"), -1);
                    return;
                }

                _i.Comprobar(string.Equals(ruta, appEsperada, StringComparison.OrdinalIgnoreCase), et + " la App abierta (pid " + pid + ") es «" + ruta + "»");
                IntPtr v = EsperarVentana(pid, "Cooperativo DD1", TimeSpan.FromSeconds(30));
                if (v == IntPtr.Zero)
                {
                    _i.Mal(et + " la App no saco su ventana en 30 s");
                    CerrarConWmClose(et + " App", app, IntPtr.Zero, -1);
                    return;
                }

                ComprobarFueraDePantalla(et + " la ventana de la App", v);
                string datos = Path.Combine(Path.GetDirectoryName(appEsperada), "datos");
                string reg = "";
                var reloj = Stopwatch.StartNew();
                while (reloj.Elapsed < TimeSpan.FromSeconds(15))
                {
                    reg = LeerTodo(Path.Combine(datos, "diagnostico", "app.log"));
                    if (reg.Contains("Ventana fuera de la pantalla") && reg.Contains("Configuración leída de")) break;
                    Thread.Sleep(250);
                }

                _i.Comprobar(reg.Contains("Ventana fuera de la pantalla (--fuera-de-pantalla).") && reg.Contains("Configuración leída de " + Path.Combine(datos, "app.json") + "; juego Real"),
                    et + " el registro de la App: fuera de la pantalla y «Configuración leída de …\\app\\datos\\app.json; juego Real»");
                _i.Comprobar(!reg.Contains("aún no está instalada"), et + " la App no dice que falte instalar");
                Capturar(v, Path.Combine(_capturas, et.Trim('(', ')') + "-app.png"));
                CerrarConWmClose(et + " App", app, v, 0);
            }
        }

        // ---- Ayudas -----------------------------------------------------------------------------------------------------

        private void ComprobarQueSoloHayRegistro(string et, string carpeta)
        {
            var hay = Directory.Exists(carpeta) ? Directory.GetFileSystemEntries(carpeta).Select(e => Path.GetFileName(e)).ToList() : new List<string>();
            _i.Comprobar(hay.Count == 1 && hay[0] == "lanzador.log", et + " en disco: en la carpeta de trabajo solo su registro (no ha descomprimido, instalado ni abierto nada): " + string.Join(", ", hay));
            var vivos = ProcesosDeLaPrueba();
            _i.Comprobar(vivos.Count == 0, et + " ningun proceso de la prueba vivo (no ha abierto el instalador ni la App)" + (vivos.Count > 0 ? ": " + string.Join(", ", vivos) : ""));
        }

        private void ComprobarFueraDePantalla(string que, IntPtr v)
        {
            Nativo2.RECT r;
            Nativo2.GetWindowRect(v, out r);
            int x = Nativo2.GetSystemMetrics(76), y = Nativo2.GetSystemMetrics(77), w = Nativo2.GetSystemMetrics(78), hh = Nativo2.GetSystemMetrics(79);
            bool fuera = r.Right <= x || r.Left >= x + w || r.Bottom <= y || r.Top >= y + hh;
            _i.Comprobar(fuera && Nativo2.GetForegroundWindow() != v, que + " esta fuera de la pantalla {" + r.Left + "," + r.Top + "," + (r.Right - r.Left) + "x" + (r.Bottom - r.Top) +
                                                                     "} (pantallas {" + x + "," + y + "," + w + "x" + hh + "}) y no se ha puesto delante");
        }

        private List<string> ProcesosDeLaPrueba()
        {
            var r = new List<string>();
            foreach (var p in Process.GetProcesses())
            {
                using (p)
                {
                    string ruta;
                    try
                    {
                        ruta = p.MainModule.FileName;
                    }
                    catch (Exception)
                    {
                        continue;
                    }

                    if (ruta.StartsWith(_salida + "\\", StringComparison.OrdinalIgnoreCase)) r.Add(p.ProcessName + " (pid " + p.Id + ")");
                }
            }

            return r;
        }

        private static IntPtr EsperarVentana(int pid, string titulo, TimeSpan plazo)
        {
            var reloj = Stopwatch.StartNew();
            while (reloj.Elapsed < plazo)
            {
                var v = Nativo2.VentanaDe(pid, titulo);
                if (v != IntPtr.Zero) return v;
                Thread.Sleep(200);
            }

            return IntPtr.Zero;
        }

        private static List<Hija> Hijas(IntPtr padre)
        {
            var lista = new List<Hija>();
            Nativo2.EnumChildWindows(padre, delegate(IntPtr h, IntPtr l)
            {
                var clase = new StringBuilder(256);
                Nativo2.GetClassNameW(h, clase, clase.Capacity);
                lista.Add(new Hija { Hwnd = h, Clase = clase.ToString(), Texto = Texto(h), Visible = Nativo2.IsWindowVisible(h) });
                return true;
            }, IntPtr.Zero);
            return lista;
        }

        /// <summary>El texto de una ventana de OTRO proceso con WM_GETTEXT (GetWindowText no lo pide a los controles ajenos).</summary>
        public static string Texto(IntPtr h)
        {
            IntPtr largo;
            if (Nativo2.SendMessageTimeoutW(h, 0x000E /* WM_GETTEXTLENGTH */, IntPtr.Zero, IntPtr.Zero, 0x0002, 2000, out largo) == IntPtr.Zero) return "";
            var b = new StringBuilder(Math.Max(16, largo.ToInt32() + 2));
            IntPtr r;
            Nativo2.SendMessageTimeoutW(h, 0x000D /* WM_GETTEXT */, new IntPtr(b.Capacity), b, 0x0002, 2000, out r);
            return b.ToString();
        }

        private void Capturar(IntPtr v, string ruta)
        {
            try
            {
                // Que acabe de repintarse tras el ultimo cambio (si no, la captura sale con huecos en blanco).
                Nativo2.RedrawWindow(v, IntPtr.Zero, IntPtr.Zero, 0x0001 | 0x0080 | 0x0100 /* RDW_INVALIDATE | RDW_ALLCHILDREN | RDW_UPDATENOW */);
                Thread.Sleep(700);
                Nativo2.RECT r;
                Nativo2.GetWindowRect(v, out r);
                using (var bmp = new Bitmap(Math.Max(1, r.Right - r.Left), Math.Max(1, r.Bottom - r.Top)))
                {
                    using (var g = Graphics.FromImage(bmp))
                    {
                        // Sin PW_RENDERFULLCONTENT: la ventana se pinta ella misma en la imagen (WM_PRINT). Con esa bandera DWM da
                        // la copia que tenga, y de una ventana fuera de la pantalla salian trozos en blanco una vez si y otra no
                        // (MEDIDO 20-oct 17:28 y 17:29: la misma captura de 59 KB y de 18 KB).
                        var hdc = g.GetHdc();
                        Nativo2.PrintWindow(v, hdc, 0);
                        g.ReleaseHdc(hdc);
                    }

                    bmp.Save(ruta, ImageFormat.Png);
                }

                _i.Decir("    captura (solo para verla; los datos salen de los controles y del registro): " + ruta);
            }
            catch (Exception ex)
            {
                _i.Decir("    (captura: no se pudo: " + ex.Message + ")");
            }
        }

        /// <summary>Ruta relativa -> «tamano sha256» de cada fichero (sin el registro del lanzador ni, si se pide, los datos de la App).</summary>
        private static SortedDictionary<string, string> Instantanea(string carpeta, bool sinDatosDeLaApp)
        {
            var d = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (!Directory.Exists(carpeta)) return d;
            foreach (var f in Directory.GetFiles(carpeta, "*", SearchOption.AllDirectories))
            {
                string rel = f.Substring(carpeta.Length + 1);
                if (sinDatosDeLaApp && (rel.Equals("lanzador.log", StringComparison.OrdinalIgnoreCase) || rel.IndexOf(@"\app\datos\", StringComparison.OrdinalIgnoreCase) >= 0)) continue;
                d[rel] = new FileInfo(f).Length + " " + Sha256(f) + " " + File.GetLastWriteTimeUtc(f).Ticks;
            }

            foreach (var dir in Directory.GetDirectories(carpeta, "*", SearchOption.AllDirectories))
            {
                string rel = dir.Substring(carpeta.Length + 1) + "\\";
                if (sinDatosDeLaApp && (rel.IndexOf(@"\app\datos\", StringComparison.OrdinalIgnoreCase) >= 0)) continue;
                d[rel] = "carpeta";
            }

            return d;
        }

        private static bool Iguales(SortedDictionary<string, string> a, SortedDictionary<string, string> b)
        {
            return a.Count == b.Count && a.All(kv => b.ContainsKey(kv.Key) && b[kv.Key] == kv.Value);
        }

        private static string EstadoDeFichero(string ruta)
        {
            return File.Exists(ruta) ? "existe (" + new FileInfo(ruta).Length + " bytes, " + File.GetLastWriteTimeUtc(ruta).ToString("o", CultureInfo.InvariantCulture) + ")" : "no existe";
        }

        private static string Ultimo(List<string> r, string prefijo)
        {
            var l = r.LastOrDefault(x => x.StartsWith(prefijo, StringComparison.Ordinal));
            return l == null ? "" : l.Substring(prefijo.Length);
        }

        private static string Primero(List<string> r, string prefijo)
        {
            var l = r.FirstOrDefault(x => x.StartsWith(prefijo, StringComparison.Ordinal));
            return l ?? "";
        }

        /// <summary>El ultimo bloque seguido de lineas con ese prefijo, juntas con «\r\n» (como lo pinta la ventana).</summary>
        private static string Bloque(List<string> r, string prefijo)
        {
            int fin = r.FindLastIndex(x => x.StartsWith(prefijo, StringComparison.Ordinal));
            if (fin < 0) return "";
            int ini = fin;
            while (ini > 0 && r[ini - 1].StartsWith(prefijo, StringComparison.Ordinal)) ini--;
            return string.Join("\r\n", r.GetRange(ini, fin - ini + 1).Select(x => x.Substring(prefijo.Length)).ToArray());
        }

        private static string LeerTodo(string ruta)
        {
            if (!File.Exists(ruta)) return "";
            using (var f = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var r = new StreamReader(f, Encoding.UTF8))
                return r.ReadToEnd();
        }

        private static string Json(string ruta)
        {
            return "\"" + ruta.Replace("\\", "\\\\") + "\"";
        }

        private static string Sha256(string ruta)
        {
            using (var sha = new SHA256Cng())
            using (var f = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                return BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "");
        }

        private static string Ahora()
        {
            return DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        }
    }

    internal static class Nativo
    {
        [DllImport("user32.dll")]
        public static extern bool SetProcessDPIAware();
    }

    internal static class Nativo2
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left, Top, Right, Bottom;
        }

        public delegate bool EnumProc(IntPtr hwnd, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern bool EnumWindows(EnumProc proc, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern bool EnumChildWindows(IntPtr padre, EnumProc proc, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);

        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(IntPtr hwnd);

        [DllImport("user32.dll")]
        public static extern bool GetWindowRect(IntPtr hwnd, out RECT r);

        [DllImport("user32.dll")]
        public static extern int GetSystemMetrics(int indice);

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        public static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);

        [DllImport("user32.dll")]
        public static extern bool PostMessage(IntPtr hwnd, uint msg, IntPtr w, IntPtr l);

        [DllImport("user32.dll")]
        public static extern bool RedrawWindow(IntPtr hwnd, IntPtr rect, IntPtr region, uint flags);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetClassNameW(IntPtr hwnd, StringBuilder clase, int max);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr SendMessageTimeoutW(IntPtr hwnd, uint msg, IntPtr w, StringBuilder l, uint flags, uint ms, out IntPtr resultado);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr SendMessageTimeoutW(IntPtr hwnd, uint msg, IntPtr w, IntPtr l, uint flags, uint ms, out IntPtr resultado);

        [DllImport("oleacc.dll")]
        private static extern int AccessibleObjectFromWindow(IntPtr hwnd, uint idObject, ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object acc);

        /// <summary>[29-nov-2026] El nombre accesible (MSAA accName, lo que lee el Narrador) de una ventana de OTRO proceso, o null si no se
        /// pudo leer. La tarjeta de pasos dice en el el estado con que pinta el icono de cada paso.</summary>
        public static string NombreAccesible(IntPtr h)
        {
            try
            {
                var iid = new Guid("618736E0-3C3D-11CF-810C-00AA00389B71");   // IID_IAccessible
                object acc;
                if (AccessibleObjectFromWindow(h, 0xFFFFFFFC /* OBJID_CLIENT */, ref iid, out acc) != 0 || acc == null) return null;
                try
                {
                    return acc.GetType().InvokeMember("accName", BindingFlags.GetProperty, null, acc, new object[] { 0 /* CHILDID_SELF */ }, CultureInfo.InvariantCulture) as string;
                }
                finally
                {
                    Marshal.ReleaseComObject(acc);
                }
            }
            catch (Exception ex)
            {
                if (ex is COMException || ex is TargetInvocationException || ex is MissingMethodException || ex is InvalidCastException || ex is ArgumentException) return null;
                throw;
            }
        }

        /// <summary>Una ventana visible de primer nivel del proceso cuyo titulo empieza por <paramref name="titulo"/> (null = cualquiera).</summary>
        public static IntPtr VentanaDe(int pid, string titulo)
        {
            IntPtr encontrada = IntPtr.Zero;
            EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                uint suyo;
                GetWindowThreadProcessId(h, out suyo);
                if (suyo == (uint)pid && IsWindowVisible(h) && (titulo == null || Extremo.Texto(h).StartsWith(titulo, StringComparison.Ordinal)))
                {
                    encontrada = h;
                    return false;
                }

                return true;
            }, IntPtr.Zero);
            return encontrada;
        }
    }
}
