// Pruebas de lo que la ventana del lanzador saca de lo que dice el trabajo (src\DDCoop.Lanzador\VistaDePasos.cs, 28-nov-2026): la
// tarjeta de pasos, el aspecto de cada estado del lienzo y el papel de cada parrafo de la indicacion. Sin ventanas ni disco. C# 5.
// Las corre «probador logica» detras de PruebasDeLogica. Los textos son los de un lanzador.log real de probar-lanzador.ps1 (con el
// usuario cambiado a «amigo»).
using System;
using System.Collections.Generic;
using System.Linq;
using DDCoop.Lanzador;

namespace DDCoop.Lanzador.Probador
{
    internal static class PruebasDeLaVentana
    {
        /// <summary>Las lineas «paso:» de la primera vez de verdad, hasta «Copiando el paquete…» (el estado «Main» del lienzo).</summary>
        private static List<string> PrimeraVez()
        {
            return new List<string>
            {
                "Usuario de Windows: «amigo». El paquete del cooperativo se busca junto a este lanzador, en «C:\\Users\\Public\\Documents\\Cooperativo Darkest».",
                "",
                "1. Tu carpeta Documentos",
                "   Bien: está en su sitio («C:\\Users\\amigo\\Documents»).",
                "",
                "2. El programa de Microsoft que necesita el cooperativo (.NET Desktop Runtime 9)",
                "   Bien: instalado (versión 9.0.23).",
                "",
                "3. Darkest Dungeon en Steam",
                "   Bien: instalado en «D:\\SteamLibrary\\steamapps\\common\\DarkestDungeon».",
                "",
                "4. El cooperativo en este usuario de Windows",
                "   Primera vez en este usuario de Windows: lo preparo ahora (el paquete del 28 de noviembre de 2026, «DDCoop-para-amigos-20261128b.zip»).",
                "   Huella del paquete comprobada: es la misma que la de su «.sha256» (9768FA9B…096A).",
                "   Copiando el paquete a «C:\\Users\\amigo\\AppData\\Local\\DDCoop»…",
            };
        }

        private static string Estados(List<FilaDePaso> f)
        {
            return string.Join(",", f.Select(x => x.Numero + ":" + x.Estado).ToArray());
        }

        public static int Correr(Informe i)
        {
            i.Decir("=== Pruebas de lo que ensena la ventana (VistaDePasos.cs) ===");
            int n;
            string nombre;

            // Que linea abre un paso: «N. Nombre» sin espacios delante; lo sangrado (lineas de un paso, salida del instalador) no.
            i.Comprobar(VistaDePasos.EsCabecera("1. Tu carpeta Documentos", out n, out nombre) && n == 1 && nombre == "Tu carpeta Documentos", "«1. Tu carpeta Documentos» abre el paso 1 con su nombre");
            i.Comprobar(VistaDePasos.EsCabecera("5. Abriendo la App del cooperativo…", out n, out nombre) && n == 5 && nombre == "Abriendo la App del cooperativo…", "«5. Abriendo la App…» abre el paso 5");
            i.Comprobar(VistaDePasos.EsCabecera("12. Otro", out n, out nombre) && n == 12, "dos cifras tambien");
            i.Comprobar(!VistaDePasos.EsCabecera("   Bien: instalado (versión 9.0.23).", out n, out nombre) && !VistaDePasos.EsCabecera("      1. linea del instalador sangrada", out n, out nombre),
                "una linea sangrada (del paso o del instalador) no abre paso aunque empiece por un numero");
            i.Comprobar(!VistaDePasos.EsCabecera("1.sin espacio", out n, out nombre) && !VistaDePasos.EsCabecera("", out n, out nombre) && !VistaDePasos.EsCabecera(null, out n, out nombre) &&
                        !VistaDePasos.EsCabecera("Usuario de Windows: «amigo».", out n, out nombre), "ni «1.sin espacio», ni vacia, ni null, ni la linea del usuario");

            // La tarjeta de la primera vez (el «Main» del lienzo): 4 pasos, 3 hechos y el 4 en curso con su ultima linea.
            var f = VistaDePasos.Filas(PrimeraVez(), false, Tono.Normal);
            i.Comprobar(f.Count == 4 && Estados(f) == "1:Hecho,2:Hecho,3:Hecho,4:EnCurso", "primera vez trabajando: " + Estados(f));
            i.Comprobar(f[1].Nombre == "El programa de Microsoft que necesita el cooperativo (.NET Desktop Runtime 9)" && f[0].Ultima == "Bien: está en su sitio («C:\\Users\\amigo\\Documents»).",
                "cada paso con su nombre y su ultima linea TAL CUAL (sin los espacios de delante)");
            i.Comprobar(f[3].Ultima == "Copiando el paquete a «C:\\Users\\amigo\\AppData\\Local\\DDCoop»…", "el paso en curso ensena su ultima linea: «" + f[3].Ultima + "»");
            i.Comprobar(VistaDePasos.Progreso(f, 5) == "Paso 4 de 5" && VistaDePasos.Progreso(new List<FilaDePaso>(), 5) == "", "«Paso 4 de 5»; sin pasos, nada");

            // El estado del ultimo paso al terminar sale del tono del ultimo titular.
            var bien = VistaDePasos.Filas(PrimeraVez(), true, Tono.Bien);
            var mal = VistaDePasos.Filas(PrimeraVez(), true, Tono.Mal);
            var aviso = VistaDePasos.Filas(PrimeraVez(), true, Tono.Aviso);
            var normal = VistaDePasos.Filas(PrimeraVez(), true, Tono.Normal);
            i.Comprobar(bien[3].Estado == EstadoDelPaso.Hecho && mal[3].Estado == EstadoDelPaso.Fallo && aviso[3].Estado == EstadoDelPaso.Aviso && normal[3].Estado == EstadoDelPaso.SinConfirmar &&
                        mal[2].Estado == EstadoDelPaso.Hecho, "al terminar, el ultimo paso: Bien = hecho, Mal = fallo, Aviso = falta algo, Normal = sin confirmar; los de antes, hechos");

            // El estado sale del ORDEN, no de la redaccion: con otras palabras («Mal:» en vez de «Bien:») la tarjeta es la misma.
            var otras = PrimeraVez().Select(l => l.Replace("Bien:", "Mal:")).ToList();
            i.Comprobar(Estados(VistaDePasos.Filas(otras, false, Tono.Normal)) == Estados(f), "cambiar «Bien:» por «Mal:» no cambia ningun estado (no se lee la redaccion)");

            // Una «N.» que no sube no abre otro paso; las lineas vacias no borran la ultima; lo de antes del paso 1 no cuenta.
            var raras = new List<string> { "Modo comprobar: solo miro.", "1. Uno", "   a", "", "3. Tres", "   b", "2. Dos fuera de orden", "", "   " };
            var fr = VistaDePasos.Filas(raras, false, Tono.Normal);
            i.Comprobar(fr.Count == 2 && fr[0].Nombre == "Uno" && fr[0].Ultima == "a" && fr[1].Numero == 3 && fr[1].Ultima == "2. Dos fuera de orden",
                "un «2.» despues del «3.» es una linea mas del 3; las vacias no borran la ultima: " + string.Join(" | ", fr.Select(x => x.Numero + " " + x.Nombre + " / " + x.Ultima).ToArray()));
            i.Comprobar(VistaDePasos.Filas(new List<string> { "Usuario de Windows: «amigo».", "" }, false, Tono.Normal).Count == 0 && VistaDePasos.Filas(null, true, Tono.Mal).Count == 0,
                "sin ninguna «N.» no hay tarjeta (y con null tampoco)");
            i.Comprobar(VistaDePasos.Filas(new List<string> { "1. Uno" }, false, Tono.Normal)[0].Ultima == "", "un paso sin lineas tiene ultima linea vacia");

            // El estado Listo: los cinco pasos y el texto de debajo del titular.
            var cinco = PrimeraVez();
            cinco.AddRange(new[] { "   Instalado. La próxima vez, «Cooperativo Darkest Dungeon» del escritorio va directo a la App.", "", "5. Abriendo la App del cooperativo…", "   Abierta. Esta ventana se cierra sola." });
            var listo = VistaDePasos.Filas(cinco, true, Tono.Bien);
            i.Comprobar(VistaDePasos.TodosBien(listo, 5) && VistaDePasos.TextoDelListo(listo) == "Abierta. Esta ventana se cierra sola.", "Listo: los 5 pasos bien y «Abierta. Esta ventana se cierra sola.»");
            i.Comprobar(!VistaDePasos.TodosBien(VistaDePasos.Filas(cinco, true, Tono.Normal), 5), "la App que tarda (tono Normal): no se dice que los 5 pasos esten bien");
            i.Comprobar(!VistaDePasos.TodosBien(bien, 5) && !VistaDePasos.TodosBien(listo, 4), "con 4 de 5 pasos, o si el total no cuadra, tampoco");
            var yaAbierta = new List<string> { "1. A", "   Bien", "2. B", "3. C", "4. D", "", "5. La App del cooperativo ya estaba abierta: te la pongo delante. Esta ventana se cierra sola." };
            i.Comprobar(VistaDePasos.TextoDelListo(VistaDePasos.Filas(yaAbierta, true, Tono.Bien)) == "La App del cooperativo ya estaba abierta: te la pongo delante. Esta ventana se cierra sola.",
                "si el ultimo paso no tiene lineas, el Listo ensena su nombre");
            i.Comprobar(VistaDePasos.TextoDelListo(new List<FilaDePaso>()) == "", "sin pasos, el Listo no inventa texto");

            // El aspecto de cada estado del lienzo.
            i.Comprobar(VistaDePasos.AspectoDe(false, false, Tono.Normal) == Aspecto.Trabajando && VistaDePasos.AspectoDe(false, false, Tono.Mal) == Aspecto.Trabajando,
                "sin terminar, siempre trabajando");
            i.Comprobar(VistaDePasos.AspectoDe(true, true, Tono.Bien) == Aspecto.Listo && VistaDePasos.AspectoDe(true, true, Tono.Normal) == Aspecto.Listo, "si se cierra sola, Listo");
            i.Comprobar(VistaDePasos.AspectoDe(true, false, Tono.Mal) == Aspecto.Fallo && VistaDePasos.AspectoDe(true, false, Tono.Aviso) == Aspecto.Aviso &&
                        VistaDePasos.AspectoDe(true, false, Tono.Bien) == Aspecto.Informe && VistaDePasos.AspectoDe(true, false, Tono.Normal) == Aspecto.Informe,
                "terminado sin cerrarse: Mal = Fallo, Aviso = Aviso, Bien y Normal = Informe");

            // Parrafos de la indicacion (los de verdad: el instalador que falla y la de OneDrive).
            const string falloInstalador = "Lo que falla, según el instalador:\r\n✗ A la carpeta «app» del paquete le faltan ficheros: DDCoop.App.dll.\r\n\r\nNo intentes arreglarlo a mano. Mándale a Steven el registro.";
            var p = VistaDePasos.Parrafos(falloInstalador);
            i.Comprobar(p.Count == 2 && p[0] == "Lo que falla, según el instalador:\r\n✗ A la carpeta «app» del paquete le faltan ficheros: DDCoop.App.dll." && p[1].StartsWith("No intentes", StringComparison.Ordinal),
                "la indicacion del instalador que falla: 2 parrafos; el primero conserva su salto de linea");
            i.Comprobar(string.Join("\r\n\r\n", p.ToArray()) == falloInstalador, "los parrafos juntos con una linea en blanco dan la indicacion entera, letra a letra");
            i.Comprobar(VistaDePasos.Parrafos("a\nb\n\n\n\nc\r\n\r\n").Count == 2 && VistaDePasos.Parrafos("").Count == 0 && VistaDePasos.Parrafos(null).Count == 0 && VistaDePasos.Parrafos("uno").Count == 1,
                "varias lineas en blanco seguidas no hacen parrafos vacios; vacia o null, ninguno");

            // Papel de cada parrafo.
            i.Comprobar(string.Join(",", VistaDePasos.Papeles(Aspecto.Fallo, 2).Select(x => x.ToString()).ToArray()) == "Error,Cuerpo" &&
                        string.Join(",", VistaDePasos.Papeles(Aspecto.Fallo, 1).Select(x => x.ToString()).ToArray()) == "Error",
                "Fallo: lo que falla en la caja roja y lo demas, cuerpo");
            i.Comprobar(string.Join(",", VistaDePasos.Papeles(Aspecto.Aviso, 3).Select(x => x.ToString()).ToArray()) == "Cuerpo,Recuadro,Nota", "Aviso de 3 parrafos (OneDrive): cuerpo, recuadro y nota, como el lienzo");
            i.Comprobar(string.Join(",", VistaDePasos.Papeles(Aspecto.Aviso, 1).Select(x => x.ToString()).ToArray()) == "Cuerpo" &&
                        string.Join(",", VistaDePasos.Papeles(Aspecto.Aviso, 2).Select(x => x.ToString()).ToArray()) == "Cuerpo,Recuadro" &&
                        string.Join(",", VistaDePasos.Papeles(Aspecto.Aviso, 4).Select(x => x.ToString()).ToArray()) == "Cuerpo,Recuadro,Recuadro,Nota",
                "Aviso de 1, 2 y 4 parrafos");
            i.Comprobar(VistaDePasos.Papeles(Aspecto.Informe, 3).All(x => x == PapelDelParrafo.Cuerpo) && VistaDePasos.Papeles(Aspecto.Trabajando, 2).All(x => x == PapelDelParrafo.Cuerpo) &&
                        VistaDePasos.Papeles(Aspecto.Listo, 0).Count == 0, "Informe, Trabajando y Listo: todo cuerpo; sin parrafos, nada");
            return i.Fallos;
        }
    }
}
