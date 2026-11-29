// Pruebas de la logica pura del lanzador (src\DDCoop.Lanzador\Logica.cs), sin disco, registro ni ventanas. C# 5.
// Las corre «probador logica»; probar-lanzador.ps1 -Mutantes las corre tambien contra copias ROTAS a proposito de Logica.cs.
using System;
using System.Collections.Generic;
using System.Linq;
using DDCoop.Lanzador;

namespace DDCoop.Lanzador.Probador
{
    internal static class PruebasDeLogica
    {
        public static int Correr(Informe i)
        {
            i.Decir("=== Pruebas de la logica del lanzador (Logica.cs) ===");

            // Paso 1: la regla de Documentos (la misma que Instalacion.ValorSigueAlPerfil).
            i.Comprobar(Logica.ValorSigueAlPerfil(@"%USERPROFILE%\Documents"), "Documentos de fabrica (%USERPROFILE%\\Documents) siguen al perfil");
            i.Comprobar(Logica.ValorSigueAlPerfil(@"  %userprofile%\Documentos"), "la regla no distingue mayusculas y tolera espacios delante");
            i.Comprobar(!Logica.ValorSigueAlPerfil(@"C:\Users\amigo\OneDrive\Documentos"), "Documentos en OneDrive (el valor MEDIDO en el PC del amigo) NO siguen al perfil");
            i.Comprobar(!Logica.ValorSigueAlPerfil(@"%OneDrive%\Documents"), "%OneDrive%\\Documents no sigue al perfil");
            i.Comprobar(!Logica.ValorSigueAlPerfil(@"D:\Documentos"), "otra carpeta fija no sigue al perfil");
            i.Comprobar(!Logica.ValorSigueAlPerfil(null) && !Logica.ValorSigueAlPerfil(""), "sin valor (no se sabe) no se da por bueno");

            // Paso 3: bibliotecas de Steam y manifiesto.
            const string vdf = "\"libraryfolders\"\n{\n\t\"0\"\n\t{\n\t\t\"path\"\t\t\"C:\\\\Program Files (x86)\\\\Steam\"\n\t}\n\t\"1\"\n\t{\n\t\t\"path\"\t\t\"D:\\\\SteamLibrary\"\n\t}\n}\n";
            var b = Logica.Bibliotecas("c:/program files (x86)/steam", vdf);
            i.Comprobar(b.Count == 2 && b[0] == @"c:\program files (x86)\steam" && b[1] == @"D:\SteamLibrary",
                "bibliotecas: la carpeta de Steam primero (normalizada) y las del .vdf sin repetir: " + string.Join(" | ", b));
            var vieja = Logica.BibliotecasDeVdf("\"LibraryFolders\"\n{\n\t\"TimeNextStatsReport\"\t\t\"1234\"\n\t\"1\"\t\t\"E:\\\\Juegos\\\\Steam\"\n}\n");
            i.Comprobar(vieja.Count == 1 && vieja[0] == @"E:\Juegos\Steam", "formato viejo del .vdf (\"1\" \"E:\\\\...\"): " + string.Join(" | ", vieja));
            i.Comprobar(Logica.BibliotecasDeVdf(null).Count == 0, "sin .vdf no hay bibliotecas extra");
            const string acf = "\"AppState\"\n{\n\t\"appid\"\t\t\"262060\"\n\t\"name\"\t\t\"Darkest Dungeon\u00ae\"\n\t\"StateFlags\"\t\t\"4\"\n\t\"installdir\"\t\t\"DarkestDungeon\"\n}\n";
            i.Comprobar(Logica.EstadoDelManifiesto(acf) == EstadoDelJuego.Instalado, "StateFlags 4 (el de este PC, MEDIDO) = instalado");
            i.Comprobar(Logica.EstadoDelManifiesto(acf.Replace("\"4\"", "\"1026\"")) == EstadoDelJuego.AMedias, "StateFlags 1026 (descargando) = a medias");
            i.Comprobar(Logica.EstadoDelManifiesto(acf.Replace("\"4\"", "\"6\"")) == EstadoDelJuego.Instalado, "StateFlags 6 (instalado y con actualizacion pendiente) = instalado");
            i.Comprobar(Logica.EstadoDelManifiesto(acf.Replace("\"4\"", "\"2\"")) == EstadoDelJuego.AMedias, "StateFlags 2 (sin el bit 4) = a medias");
            i.Comprobar(Logica.EstadoDelManifiesto("\"AppState\" { }") == EstadoDelJuego.Desconocido, "sin StateFlags = no se sabe");
            i.Comprobar(Logica.ValorDeAcf(acf, "installdir") == "DarkestDungeon", "installdir del manifiesto");

            // Paso 4: que paquete es el mas nuevo.
            var t0 = new DateTime(2026, 10, 20, 12, 0, 0, DateTimeKind.Utc);
            var orden = Logica.OrdenarPaquetes(new[]
            {
                new PaqueteEnDisco("DDCoop-para-amigos-20261016.zip", t0.AddDays(1)),
                new PaqueteEnDisco("DDCoop-para-amigos-20261021.zip", t0.AddDays(-5)),
                new PaqueteEnDisco("DDCoop-para-amigos-20261020.zip", t0),
                new PaqueteEnDisco("DDCoop-para-amigos-prueba.zip", t0.AddDays(9)),
                new PaqueteEnDisco("otra-cosa.zip", t0.AddDays(9)),
                new PaqueteEnDisco("DDCoop-para-amigos-20261020.zip.anterior-120000", t0.AddDays(9)),
            }).Select(p => p.Nombre).ToList();
            i.Comprobar(orden.SequenceEqual(new[] { "DDCoop-para-amigos-20261021.zip", "DDCoop-para-amigos-20261020.zip", "DDCoop-para-amigos-20261016.zip", "DDCoop-para-amigos-prueba.zip" }),
                "el mas nuevo es el de la fecha mas nueva del NOMBRE (no la del fichero); lo que no es un paquete no cuenta: " + string.Join(", ", orden));
            var mismoDia = Logica.OrdenarPaquetes(new[]
            {
                new PaqueteEnDisco("DDCoop-para-amigos-20261020.zip", t0),
                new PaqueteEnDisco("DDCoop-para-amigos-20261020-b.zip", t0.AddHours(2)),
            }).Select(p => p.Nombre).ToList();
            i.Comprobar(mismoDia[0] == "DDCoop-para-amigos-20261020-b.zip", "con la misma fecha en el nombre, gana el fichero modificado despues");
            i.Comprobar(Logica.FechaDelPaquete("DDCoop-para-amigos-20261020.zip") == "20 de octubre de 2026", "fecha en llano: " + Logica.FechaDelPaquete("DDCoop-para-amigos-20261020.zip"));
            i.Comprobar(Logica.FechaDelPaquete("DDCoop-para-amigos-20261399.zip") == null && Logica.FechaDelPaquete("DDCoop-para-amigos-prueba.zip") == null, "sin fecha valida no se inventa una");
            i.Comprobar(Logica.CarpetaDelPaquete("DDCoop-para-amigos-20261020.zip") == "DDCoop-para-amigos-20261020", "la carpeta de un paquete = su nombre sin .zip");
            i.Comprobar(!Logica.EsPaquete("DDCoop-para-amigos-.zip") && Logica.EsPaquete("ddcoop-para-amigos-20261020.ZIP"), "que es un paquete por su nombre");

            // Paso 2: el runtime.
            i.Comprobar(Logica.VersionNueveMasAlta(new[] { "9.0.3", "9.0.21", "9.0.20", "8.0.21", "10.0.0" }) == "9.0.21", "la 9.x mas alta como version, no como texto (9.0.21 > 9.0.3)");
            i.Comprobar(Logica.VersionNueveMasAlta(new[] { "6.0.11", "8.0.21", "10.0.0" }) == null, "con 6, 8 y 10 (lo que tenia el amigo, MEDIDO) no hay runtime 9");
            i.Comprobar(Logica.VersionNueveMasAlta(new[] { "9.0.0-rc.2.24473.5" }) == "9.0.0-rc.2.24473.5", "una 9 de prueba tambien cuenta");
            const string listado = "Microsoft.AspNetCore.App 9.0.10 [C:\\Program Files\\dotnet\\shared\\Microsoft.AspNetCore.App]\r\n" +
                                   "Microsoft.NETCore.App 9.0.21 [C:\\Program Files\\dotnet\\shared\\Microsoft.NETCore.App]\r\n" +
                                   "Microsoft.WindowsDesktop.App 6.0.11 [C:\\Program Files\\dotnet\\shared\\Microsoft.WindowsDesktop.App]\r\n" +
                                   "Microsoft.WindowsDesktop.App 9.0.21 [C:\\Program Files\\dotnet\\shared\\Microsoft.WindowsDesktop.App]\r\n";
            i.Comprobar(Logica.RuntimeDelListado(listado) == "9.0.21", "dotnet --list-runtimes: la de escritorio 9.0.21");
            i.Comprobar(Logica.RuntimeDelListado(listado.Replace("WindowsDesktop.App 9.0.21", "WindowsDesktop.App 8.0.21")) == null, "el NETCore 9 solo no basta: hace falta el de escritorio");

            // Paso 4: lo que dice el instalador y como se le llama.
            var aspas = Logica.LineasConAspa("  · Paquete bien.\r\n\r\nNO SE HA PODIDO TERMINAR. Esto es lo que hay que arreglar:\r\n  \u2717 Falta Darkest Dungeon.\r\n  \u2717 Otra cosa.\r\n");
            i.Comprobar(aspas.Count == 2 && aspas[0] == "\u2717 Falta Darkest Dungeon.", "las lineas con «\u2717» del instalador");
            i.Comprobar(Logica.Comillas(@"C:\sin_espacios") == @"C:\sin_espacios", "sin espacios no lleva comillas");
            i.Comprobar(Logica.Comillas(@"C:\Users\Public\Documents\Cooperativo Darkest") == "\"C:\\Users\\Public\\Documents\\Cooperativo Darkest\"", "con espacios lleva comillas");
            i.Comprobar(Logica.Comillas(@"C:\con espacio\") == "\"C:\\con espacio\\\\\"", "la barra del final se dobla (si no, se comeria la comilla)");
            i.Comprobar(Logica.Comillas("a\"b") == "\"a\\\"b\"" && Logica.Comillas("") == "\"\"", "comilla dentro escapada; vacio = \"\"");
            // [20-oct-2026] El texto esperado cambia porque el contrato anade --desde-el-lanzador (el instalador dice entonces sus
            // frases sin Instalar.bat; uno de antes la ignora). Antes: «… --sin-escritorio --raiz C:\lab\raices\F».
            string args = Logica.ArgumentosDelInstalador(@"C:\L\DDCoop\p q", @"D:\SteamLibrary\steamapps\common\DarkestDungeon", @"C:\lab\raices\F", null);
            i.Comprobar(args == "instalar --paquete \"C:\\L\\DDCoop\\p q\" --juego D:\\SteamLibrary\\steamapps\\common\\DarkestDungeon --sin-escritorio --desde-el-lanzador --raiz C:\\lab\\raices\\F",
                "argumentos del instalador (siempre --sin-escritorio y --desde-el-lanzador; --raiz/--usuario solo si se dan): " + args);
            i.Comprobar(Logica.HuellaCorta("A84CC753463B0F4C4034FDFCAFBE0392614767225F41799F2B69F229704DD437") == "A84CC753\u2026D437", "huella corta");

            // Opciones.
            var o = Opciones.Leer(new[] { "--comprobar", "--fuera-de-pantalla", "--simular-documentos", @"C:\Users\amigo\OneDrive\Documentos", "--destino-raiz", @"C:\r", "--destino-usuario", @"C:\u", "--carpeta", @"C:\c", "--simular-runtime", @"C:\d", "--simular-steam", @"C:\s" });
            i.Comprobar(o.Error == null && o.Comprobar && o.FueraDePantalla && o.SimularDocumentos == @"C:\Users\amigo\OneDrive\Documentos" && o.DestinoRaiz == @"C:\r" &&
                        o.DestinoUsuario == @"C:\u" && o.Carpeta == @"C:\c" && o.SimularRuntime == @"C:\d" && o.SimularSteam == @"C:\s", "todas las opciones se leen");
            var sin = Opciones.Leer(new string[0]);
            i.Comprobar(sin.Error == null && !sin.Comprobar && !sin.FueraDePantalla && sin.SimularDocumentos == null && sin.Carpeta == null && sin.DestinoRaiz == null, "sin opciones = el doble clic del amigo");
            i.Comprobar(Opciones.Leer(new[] { "--borrar-todo" }).Error != null, "una opcion desconocida es un error (no se ignora)");
            i.Comprobar(Opciones.Leer(new[] { "--destino-raiz" }).Error != null && Opciones.Leer(new[] { "--carpeta", "--comprobar" }).Error != null, "una opcion sin su valor es un error");

            // ---- [20-oct-2026] Lo nuevo tras la revision del lanzador ----------------------------------------------------------

            // La letra de version del mismo dia (crear-paquete.ps1 nunca pisa el paquete de una fecha: pone «b», «c»...).
            i.Comprobar(Logica.ClaveDeFecha("DDCoop-para-amigos-20261020b.zip") == "20261020b" && Logica.ClaveDeFecha("DDCoop-para-amigos-20261020.zip") == "20261020" &&
                        Logica.ClaveDeFecha("DDCoop-para-amigos-20261020-b.zip") == "20261020" && Logica.ClaveDeFecha("DDCoop-para-amigos-20261020beta.zip") == "20261020",
                "la clave lleva la letra pegada a la fecha (20261020b), y solo esa");
            var letras = Logica.OrdenarPaquetes(new[]
            {
                new PaqueteEnDisco("DDCoop-para-amigos-20261020.zip", t0.AddHours(5)),
                new PaqueteEnDisco("DDCoop-para-amigos-20261020b.zip", t0),
                new PaqueteEnDisco("DDCoop-para-amigos-20261020c.zip", t0.AddHours(-3)),
                new PaqueteEnDisco("DDCoop-para-amigos-20261021.zip", t0.AddDays(-9)),
            }).Select(p => p.Nombre).ToList();
            i.Comprobar(letras.SequenceEqual(new[] { "DDCoop-para-amigos-20261021.zip", "DDCoop-para-amigos-20261020c.zip", "DDCoop-para-amigos-20261020b.zip", "DDCoop-para-amigos-20261020.zip" }),
                "20261020b gana a 20261020 aunque el fichero sea mas viejo (en el PC del amigo la fecha del fichero es la de la copia), y 20261021 a las dos: " + string.Join(", ", letras));
            i.Comprobar(Logica.FechaDelPaquete("DDCoop-para-amigos-20261020b.zip") == "20 de octubre de 2026", "la fecha en llano no cambia con la letra");

            // La huella de referencia (<zip>.sha256).
            const string h = "A84CC753463B0F4C4034FDFCAFBE0392614767225F41799F2B69F229704DD437";
            i.Comprobar(Logica.HuellaDeReferencia(h + "  DDCoop-para-amigos-20261020.zip\r\n") == h && Logica.HuellaDeReferencia("\uFEFF" + h.ToLowerInvariant() + " *x.zip") == h &&
                        Logica.HuellaDeReferencia(h) == h, "la huella de un .sha256 (como lo deja sha256sum o crear-paquete), en mayusculas");
            i.Comprobar(Logica.HuellaDeReferencia(h.Substring(1)) == null && Logica.HuellaDeReferencia(h + "0") == null && Logica.HuellaDeReferencia("") == null &&
                        Logica.HuellaDeReferencia(null) == null && Logica.HuellaDeReferencia(new string('z', 64)) == null && Logica.HuellaDeReferencia("hola " + h) == null,
                "lo que no empieza por 64 cifras hexadecimales no es una huella (ni 63, ni 65, ni letras de fuera)");

            // [29-nov-2026, ronda 4] Lo que dice «instalado.txt» de la huella de lo instalado (leve 3 de la ronda 3 del revisor: lo que
            // «no se sabe» no se recordaba entre arranques). Comprobada SOLO con «huella de referencia=» igual a «sha256=», las dos enteras.
            const string cabeza = "Instalado por el lanzador del cooperativo el 2026-11-29 03:00:00\r\npaquete=DDCoop-para-amigos-20261130.zip\r\nsha256=" + h + "\r\n";
            bool comprobada;
            string inst = Logica.HuellaInstalada(cabeza + "huella de referencia=" + h + "\r\ncarpeta=x\r\n", out comprobada);
            i.Comprobar(inst == h && comprobada, "«instalado.txt» con «huella de referencia=» igual a la del paquete instalado: comprobada al instalar");
            bool c2, c3, c4, c5, c6, c7;
            string i2 = Logica.HuellaInstalada(cabeza + "huella de referencia=no había\r\ncarpeta=x\r\n", out c2);
            string i3 = Logica.HuellaInstalada(cabeza + "carpeta=x\r\n", out c3);
            Logica.HuellaInstalada(cabeza + "huella de referencia=" + h.Replace('A', 'B') + "\r\n", out c4);
            Logica.HuellaInstalada(cabeza + "huella de referencia=" + h.Substring(0, 20), out c5);
            string i6 = Logica.HuellaInstalada("Instalado…\r\nsha256=" + h.Substring(0, 30), out c6);
            string i7 = Logica.HuellaInstalada(null, out c7);
            i.Comprobar(i2 == h && !c2 && i3 == h && !c3 && !c4 && !c5 && i6 == null && !c6 && i7 == null && !c7,
                "no cuenta como comprobada: «no había», una instalacion de antes (sin la linea), otra huella, una linea cortada a medias; con «sha256=» cortado no consta la huella");
            string i8 = Logica.HuellaInstalada(cabeza.Replace(h, h.ToLowerInvariant()) + "huella de referencia=" + h + "  \r\n", out comprobada);
            i.Comprobar(i8 == h && comprobada, "en minusculas o con espacios detras, la misma huella");

            // Lo que falla segun el instalador: la primera frase de su linea con aspa.
            i.Comprobar(Logica.Diagnostico("  \u2717 A la carpeta \u00ABapp\u00BB del paquete (\u00ABC:\\x\\app\u00BB) le faltan ficheros: DDCoop.App.dll. Viene dentro del paquete: vuelve a descomprimir.") ==
                        "A la carpeta \u00ABapp\u00BB del paquete (\u00ABC:\\x\\app\u00BB) le faltan ficheros: DDCoop.App.dll.", "el diagnostico: hasta el primer punto y aparte, sin la aspa ni los arreglos");
            i.Comprobar(Logica.Diagnostico("\u2717 En \u00ABC:\\Users\\J. Smith\\juego\u00BB no est\u00E1 entero. Arreglo: otra cosa.") == "En \u00ABC:\\Users\\J. Smith\\juego\u00BB no est\u00E1 entero.",
                "un punto y espacio DENTRO de \u00AB\u2026\u00BB (una ruta) no corta la frase");
            i.Comprobar(Logica.Diagnostico("\u2717 Sin punto y aparte") == "Sin punto y aparte" && Logica.Diagnostico(null) == "", "sin punto, la linea entera");

            // El contrato con la App (InstanciaUnica): las MISMAS dos rutas y claves estan en tests\DDCoop.App.Pruebas\LanzadorPruebas.cs.
            const string ruta1 = @"C:\Users\Public\Documents\Cooperativo Darkest\DDCoop-para-amigos-20261020b\app\datos";
            const string ruta2 = "C:\\Users\\Jos\u00E9\\AppData\\Local\\DDCoop\\p\\app\\datos";
            i.Comprobar(Logica.ClaveDeLaApp(ruta1) == "2161A08E8C11B9D4CDDA268E96B0AF0DB0511A0F98FD6E6CC1F6CAE241D85CB0" &&
                        Logica.ClaveDeLaApp(ruta2) == "98B925E4B6E939B8B257DA429F5E33A56FE17C228963E523F3970BA0E89498DE",
                "la clave de la carpeta de datos es la de la App (SHA-256 de la ruta en mayusculas): " + Logica.ClaveDeLaApp(ruta1));
            i.Comprobar(Logica.ClaveDeLaApp(ruta1 + "\\") == Logica.ClaveDeLaApp(ruta1) && Logica.ClaveDeLaApp(ruta1.ToLowerInvariant()) == Logica.ClaveDeLaApp(ruta1) &&
                        Logica.ClaveDeLaApp(ruta1.Replace('\\', '/')) == Logica.ClaveDeLaApp(ruta1) && Logica.ClaveDeLaApp(ruta1 + "2") != Logica.ClaveDeLaApp(ruta1),
                "con barra al final, en minusculas o con '/', la misma carpeta; otra carpeta, otra clave");
            i.Comprobar(Logica.CerrojoDeLaApp(ruta1) == "Local\\DDCoop.App.2161A08E8C11B9D4CDDA268E96B0AF0DB0511A0F98FD6E6CC1F6CAE241D85CB0" &&
                        Logica.FichaDeLaApp(ruta1) == Logica.CerrojoDeLaApp(ruta1) + ".Ficha" && Logica.AvisoDeLaApp(ruta1) == Logica.CerrojoDeLaApp(ruta1) + ".Delante",
                "los nombres del cerrojo, la ficha y el aviso");
            i.Comprobar(Logica.NormalizarCarpeta(@"C:\") == @"C:\" && Logica.NormalizarCarpeta(@"c:\a\b\") == @"C:\A\B", "la raiz de un disco conserva su barra; el resto, sin la del final");

            // Que se salta al heredar app\datos de la version anterior.
            i.Comprobar(!Logica.OmitirAlHeredar("app.json", false) && !Logica.OmitirAlHeredar(@"demonio\sesion.json", false) && !Logica.OmitirAlHeredar("diagnostico", false) &&
                        !Logica.OmitirAlHeredar(@"juego\persist.options.json", false) && !Logica.OmitirAlHeredar("usuario-coop", false),
                "se heredan app.json, el demonio, los registros, la plantilla de opciones y la partida");
            i.Comprobar(Logica.OmitirAlHeredar("enlace", true) && Logica.OmitirAlHeredar("app.json", true), "un enlace nunca se sigue ni se copia (sea cual sea su nombre)");
            i.Comprobar(Logica.OmitirAlHeredar(@"juego\raiz-espejo", false) && Logica.OmitirAlHeredar(@"JUEGO\Raiz-Espejo\_windowsnosteam", false) && Logica.OmitirAlHeredar("juego/raiz-espejo/", false) &&
                        !Logica.OmitirAlHeredar(@"juego\raiz-espejo2", false), "la copia de trabajo del juego de dentro de los datos no se copia (se rehace sola); otra carpeta con nombre parecido si");
            i.Comprobar(Logica.CodigoAppYaAbierta == 3, "el codigo de la App que ya estaba abierta es el 3 (InstanciaUnica.CodigoYaAbierta)");

            return i.Fallos;
        }
    }
}
