// Pruebas de lo que la ventana del lanzador saca de lo que dice el trabajo (src\DDCoop.Lanzador\VistaDePasos.cs, 28-nov-2026): la
// tarjeta de pasos, el aspecto de cada estado del lienzo y el papel de cada parrafo de la indicacion. Sin ventanas ni disco. C# 5.
// [29-nov-2026] Y el estado de cada paso segun lo que dice el trabajo («# resultado»), el resumen del Listo y la comprobacion de
// Probador\LoQueSeVe.cs que usan la e2e y el arnes (Resultados). Las corre «probador logica» detras de PruebasDeLogica. Los textos son los de un lanzador.log real de probar-lanzador.ps1 (con el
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
            Resultados(i);
            Colocaciones(i);
            return i.Fallos;
        }

        /// <summary>[29-nov-2026, ronda 4] Leve 7 de la ronda 3 del revisor: al crecer, la ventana subia la mitad de lo que crecia sin mirar
        /// el borde de abajo; arrastrada hacia abajo, el pie (los botones) quedaba bajo el area de trabajo. Colocacion.AlCambiarDeAlto
        /// (rectangulos de pantalla; el area de trabajo es la de Windows, sin la barra de tareas).</summary>
        private static void Colocaciones(Informe i)
        {
            var a = new System.Drawing.Rectangle(0, 0, 1920, 1040);          // 1920 x 1080 con la barra de tareas abajo
            var b = new System.Drawing.Rectangle(-1920, -200, 1920, 1080);   // otro monitor a la izquierda y mas arriba: coordenadas negativas
            Func<int, int, int, int, System.Drawing.Rectangle> r = delegate(int x, int y, int w, int h) { return new System.Drawing.Rectangle(x, y, w, h); };
            Func<System.Drawing.Rectangle, string> t = delegate(System.Drawing.Rectangle q) { return "{" + q.X + "," + q.Y + " " + q.Width + "x" + q.Height + " hasta " + q.Bottom + "}"; };
            var centrada = Colocacion.AlCambiarDeAlto(r(640, 290, 640, 460), 560, a);
            i.Comprobar(centrada == r(640, 240, 640, 560), "centrada, crece 100: sube 50 y baja 50: " + t(centrada));
            var abajo = Colocacion.AlCambiarDeAlto(r(100, 700, 640, 300), 500, a);
            i.Comprobar(abajo == r(100, 540, 640, 500), "arrastrada abajo (hasta 1000 de 1040), crece 200: el pie dentro del area (hasta 1040): " + t(abajo));
            var arriba = Colocacion.AlCambiarDeAlto(r(100, 10, 640, 460), 660, a);
            i.Comprobar(arriba == r(100, 0, 640, 660), "arriba del todo, crece 200: no se sale por arriba: " + t(arriba));
            var alta = Colocacion.AlCambiarDeAlto(r(0, 100, 640, 460), 1200, a);
            i.Comprobar(alta == r(0, -160, 640, 1200), "mas alta que el area (1200 de 1040): el pie a la vista (acaba en 1040): " + t(alta));
            var otroAbajo = Colocacion.AlCambiarDeAlto(r(-1500, 600, 640, 260), 460, b);
            var otroArriba = Colocacion.AlCambiarDeAlto(r(-1500, -190, 640, 300), 500, b);
            i.Comprobar(otroAbajo == r(-1500, 420, 640, 460) && otroArriba == r(-1500, -200, 640, 500),
                "en otro monitor con el area desplazada (de -200 a 880) y coordenadas negativas: " + t(otroAbajo) + " y " + t(otroArriba));
            var encoge = Colocacion.AlCambiarDeAlto(r(100, 540, 640, 500), 400, a);
            var encogeFuera = Colocacion.AlCambiarDeAlto(r(100, 800, 640, 500), 400, a);
            i.Comprobar(encoge == r(100, 590, 640, 400) && encogeFuera == r(100, 640, 640, 400),
                "al encoger, por igual arriba y abajo; si estaba medio fuera por abajo, entra: " + t(encoge) + " y " + t(encogeFuera));

            // Propiedades, con una rejilla fija de casos (sin azar): no se mueve de lado ni cambia de ancho; si cabe, entera dentro del area;
            // si no cabe, el pie en el borde de abajo; y si centrada ya cabia, no se mueve de mas.
            int casos = 0;
            string malo = null;
            foreach (var area in new[] { a, b })
                for (int y = -400; y <= 1400 && malo == null; y += 97)
                    foreach (int h in new[] { 200, 460, 700, 1000 })
                        foreach (int nuevo in new[] { 150, 460, 900, 1040, 1080, 1300 })
                        {
                            var antes = r(area.Left + 50, y, 640, h);
                            var d = Colocacion.AlCambiarDeAlto(antes, nuevo, area);
                            int centradaY = y - (nuevo - h) / 2;
                            bool bien = d.Left == antes.Left && d.Width == antes.Width && d.Height == nuevo &&
                                        (nuevo <= area.Height ? d.Top >= area.Top && d.Bottom <= area.Bottom : d.Bottom == area.Bottom) &&
                                        (centradaY < area.Top || centradaY + nuevo > area.Bottom || d.Top == centradaY);
                            casos++;
                            if (!bien && malo == null) malo = t(antes) + " -> " + nuevo + " en " + t(area) + " = " + t(d);
                        }

            i.Comprobar(malo == null && casos > 400, "propiedades de la colocacion en " + casos + " casos (dos areas, la ventana dentro, medio fuera o fuera; crecer y encoger)" + (malo == null ? "" : ": " + malo));
        }

        private static Dictionary<int, ResultadoDelPaso> Dichos(params object[] pares)
        {
            var d = new Dictionary<int, ResultadoDelPaso>();
            for (int k = 0; k + 1 < pares.Length; k += 2) d[(int)pares[k]] = (ResultadoDelPaso)pares[k + 1];
            return d;
        }

        /// <summary>[29-nov-2026] Leves 5 y 6 de las rondas 1 y 2 del revisor: el estado de cada paso lo dice el TRABAJO («# resultado
        /// paso=N &lt;clave&gt;» en el registro) y la ventana solo lo pinta. Con los textos de un registro real (el paso 3 con «Steam no dice
        /// si está entero» es el de Revisor3.cs; lo de --comprobar, el de (a2)).</summary>
        private static void Resultados(Informe i)
        {
            // La linea del registro: ida y vuelta, y nada que no lo sea.
            bool idaYVuelta = true;
            foreach (ResultadoDelPaso r in Enum.GetValues(typeof(ResultadoDelPaso)))
            {
                int p;
                ResultadoDelPaso leido;
                idaYVuelta &= VistaDePasos.LeerResultado("# " + VistaDePasos.Anotacion(3, r), out p, out leido) && p == 3 && leido == r;
            }

            int pp;
            ResultadoDelPaso rr;
            i.Comprobar(idaYVuelta && VistaDePasos.Anotacion(4, ResultadoDelPaso.NoSeSabe) == "resultado paso=4 no-se-sabe" && VistaDePasos.Anotacion(5, ResultadoDelPaso.Simulado) == "resultado paso=5 simulado",
                "«# resultado paso=N <clave>»: las cinco claves (comprobado, no-se-sabe, simulado, falta, fallo) van y vuelven tal cual");
            i.Comprobar(!VistaDePasos.LeerResultado("# resultado paso=3 bien", out pp, out rr) && !VistaDePasos.LeerResultado("resultado paso=3 comprobado", out pp, out rr) &&
                        !VistaDePasos.LeerResultado("paso: # resultado paso=3 comprobado", out pp, out rr) && !VistaDePasos.LeerResultado(null, out pp, out rr) &&
                        VistaDePasos.LeerResultado("# resultado paso=12 fallo", out pp, out rr) && pp == 12 && rr == ResultadoDelPaso.Fallo,
                "una clave que no es de las cinco, sin «# », dentro de un «paso:» o null no se lee; dos cifras si");
            i.Comprobar(VistaDePasos.EstadoDe(ResultadoDelPaso.Comprobado) == EstadoDelPaso.Hecho && VistaDePasos.EstadoDe(ResultadoDelPaso.NoSeSabe) == EstadoDelPaso.NoSeSabe &&
                        VistaDePasos.EstadoDe(ResultadoDelPaso.Simulado) == EstadoDelPaso.Simulado && VistaDePasos.EstadoDe(ResultadoDelPaso.Falta) == EstadoDelPaso.Aviso &&
                        VistaDePasos.EstadoDe(ResultadoDelPaso.Fallo) == EstadoDelPaso.Fallo, "solo «comprobado» se pinta con ✓; no se sabe, simulado, falta y fallo, cada uno con el suyo");

            // El paso 3 con «Steam no dice si está entero»: el trabajo dice «no-se-sabe» y NO sale con ✓ aunque despues empiece el 4.
            var steam = PrimeraVez().Select(l => l.StartsWith("   Bien: instalado en «D:", StringComparison.Ordinal)
                ? "   Bien: instalado en «D:\\SteamLibrary\\steamapps\\common\\DarkestDungeon» (Steam no dice si está entero: lo comprueba el instalador)." : l).ToList();
            var f3 = VistaDePasos.Filas(steam, Dichos(1, ResultadoDelPaso.Comprobado, 2, ResultadoDelPaso.Comprobado, 3, ResultadoDelPaso.NoSeSabe), false, Tono.Normal);
            i.Comprobar(Estados(f3) == "1:Hecho,2:Hecho,3:NoSeSabe,4:EnCurso", "el paso 3 que «no se sabe» no lleva ✓ aunque ya empezo el 4: " + Estados(f3));
            i.Comprobar(VistaDePasos.LineasVisibles(f3[2].Estado) == int.MaxValue && VistaDePasos.LineasVisibles(f3[0].Estado) == 1 && VistaDePasos.LineasVisibles(f3[3].Estado) == 1 &&
                        VistaDePasos.LineasVisibles(EstadoDelPaso.SinConfirmar) == int.MaxValue, "la linea de un paso que «no se sabe» (y sin confirmar) se ensena entera; las demas, en una linea");

            // Un paso que acabo y del que el trabajo no dijo nada: «no se sabe», nunca ✓ (no se afirma lo que nadie comprobo).
            var sinDecir = VistaDePasos.Filas(PrimeraVez(), Dichos(1, ResultadoDelPaso.Comprobado, 3, ResultadoDelPaso.Comprobado), false, Tono.Normal);
            i.Comprobar(Estados(sinDecir) == "1:Hecho,2:NoSeSabe,3:Hecho,4:EnCurso", "el paso 2 acabado sin resultado del trabajo: «no se sabe», no ✓: " + Estados(sinDecir));
            i.Comprobar(Estados(VistaDePasos.Filas(PrimeraVez(), null, false, Tono.Normal)) == Estados(VistaDePasos.Filas(PrimeraVez(), false, Tono.Normal)), "sin resultados (null), como antes (el orden)");

            // --comprobar (a2): los pasos 4 y 5 son lo que HARIA: «simulado», no ✓, tambien al terminar con tono Bien.
            var comprobar = PrimeraVez().Take(13).ToList();
            comprobar.AddRange(new[] { "   [modo comprobar] Lo copiaría a «C:\\Users\\amigo\\AppData\\Local\\DDCoop\\DDCoop-para-amigos-20261128b», comprobaría su huella, lo descomprimiría y ejecutaría su instalador.", "", "5. Abriría la App del cooperativo." });
            var dichosA2 = Dichos(1, ResultadoDelPaso.Comprobado, 2, ResultadoDelPaso.Comprobado, 3, ResultadoDelPaso.Comprobado, 4, ResultadoDelPaso.Simulado, 5, ResultadoDelPaso.Simulado);
            var fa2 = VistaDePasos.Filas(comprobar, dichosA2, true, Tono.Bien);
            i.Comprobar(Estados(fa2) == "1:Hecho,2:Hecho,3:Hecho,4:Simulado,5:Simulado", "--comprobar: «Lo copiaría…» y «Abriría la App» salen como simulados, no con ✓: " + Estados(fa2));
            i.Comprobar(Estados(VistaDePasos.Filas(PrimeraVez(), Dichos(4, ResultadoDelPaso.Fallo), false, Tono.Normal)).EndsWith("4:Fallo", StringComparison.Ordinal) &&
                        Estados(VistaDePasos.Filas(PrimeraVez(), Dichos(4, ResultadoDelPaso.Falta), true, Tono.Mal)).EndsWith("4:Aviso", StringComparison.Ordinal),
                "el resultado del ultimo paso manda sobre «en curso» y sobre el tono del titular");

            // El Listo: «Los 5 pasos están bien» SOLO con los cinco comprobados; si no, el numero real.
            var cinco = PrimeraVez();
            cinco.AddRange(new[] { "   Instalado. La próxima vez, «Cooperativo Darkest Dungeon» del escritorio va directo a la App.", "", "5. Abriendo la App del cooperativo…", "   Abierta. Esta ventana se cierra sola." });
            var todos = Dichos(1, ResultadoDelPaso.Comprobado, 2, ResultadoDelPaso.Comprobado, 3, ResultadoDelPaso.Comprobado, 4, ResultadoDelPaso.Comprobado, 5, ResultadoDelPaso.Comprobado);
            var bien5 = VistaDePasos.Filas(cinco, todos, true, Tono.Bien);
            i.Comprobar(VistaDePasos.Resumen(bien5, 5) == "Los 5 pasos están bien" && VistaDePasos.MarcaDelResumen(bien5, 5) == EstadoDelPaso.Hecho, "los cinco comprobados: «Los 5 pasos están bien» con ✓");
            var sinSha = new Dictionary<int, ResultadoDelPaso>(todos);
            sinSha[4] = ResultadoDelPaso.NoSeSabe;
            var f4 = VistaDePasos.Filas(cinco, sinSha, true, Tono.Bien);
            i.Comprobar(!VistaDePasos.TodosBien(f4, 5) && VistaDePasos.Resumen(f4, 5) == "4 de 5 pasos comprobados; 1 sin poder comprobarlo" && VistaDePasos.MarcaDelResumen(f4, 5) == EstadoDelPaso.NoSeSabe,
                "el paso 4 sin su .sha256 («no-se-sabe»): no dice «Los 5 pasos están bien» sino «" + VistaDePasos.Resumen(f4, 5) + "»");
            var dos = new Dictionary<int, ResultadoDelPaso>(sinSha);
            dos[3] = ResultadoDelPaso.NoSeSabe;
            i.Comprobar(VistaDePasos.Resumen(VistaDePasos.Filas(cinco, dos, true, Tono.Bien), 5) == "3 de 5 pasos comprobados; 2 sin poder comprobarlos", "dos sin comprobar: «3 de 5 pasos comprobados; 2 sin poder comprobarlos»");
            var lenta = new Dictionary<int, ResultadoDelPaso>(todos);
            lenta[5] = ResultadoDelPaso.NoSeSabe;
            i.Comprobar(VistaDePasos.Resumen(VistaDePasos.Filas(cinco, lenta, true, Tono.Normal), 5) == "4 de 5 pasos comprobados; 1 sin poder comprobarlo",
                "la App que tarda (paso 5 «no-se-sabe»): «4 de 5 pasos comprobados; 1 sin poder comprobarlo»");
            var cuatro = new Dictionary<int, ResultadoDelPaso>(todos);
            cuatro.Remove(5);
            i.Comprobar(VistaDePasos.Resumen(VistaDePasos.Filas(cinco.Take(cinco.Count - 2).ToList(), cuatro, true, Tono.Bien), 5) == "4 de 5 pasos comprobados" && VistaDePasos.Resumen(new List<FilaDePaso>(), 5) == "",
                "con cuatro pasos comprobados de cinco, el numero real; sin pasos, nada");

            // [29-nov-2026, ronda 4] Leve 4 de la ronda 3 del revisor: ningun paso sale con ✓ sin su «# resultado … comprobado», tampoco el
            // ULTIMO (antes, sin resultado, tomaba el ✓ del tono Bien del titular y contaba para «Los 5 pasos están bien»).
            var sin5 = new Dictionary<int, ResultadoDelPaso>(todos);
            sin5.Remove(5);
            var fsin5 = VistaDePasos.Filas(cinco, sin5, true, Tono.Bien);
            i.Comprobar(fsin5[4].Estado != EstadoDelPaso.Hecho && VistaDePasos.NoSeSabe(fsin5[4].Estado) && !VistaDePasos.TodosBien(fsin5, 5) &&
                        VistaDePasos.Resumen(fsin5, 5) == "4 de 5 pasos comprobados; 1 sin poder comprobarlo" && VistaDePasos.MarcaDelResumen(fsin5, 5) == EstadoDelPaso.NoSeSabe,
                "el ultimo paso terminado con tono Bien y SIN su «comprobado» no lleva ✓ ni cuenta para «Los 5 pasos están bien»: " + Estados(fsin5) + "; «" + VistaDePasos.Resumen(fsin5, 5) + "»");
            var a2sin5 = new Dictionary<int, ResultadoDelPaso>(dichosA2);
            a2sin5.Remove(5);
            i.Comprobar(Estados(VistaDePasos.Filas(comprobar, a2sin5, true, Tono.Bien)) == "1:Hecho,2:Hecho,3:Hecho,4:Simulado,5:SinConfirmar",
                "un informe (--comprobar, tono Bien) con el ultimo sin resultado: «sin confirmar», no ✓: " + Estados(VistaDePasos.Filas(comprobar, a2sin5, true, Tono.Bien)));
            i.Comprobar(Estados(VistaDePasos.Filas(cinco, sin5, true, Tono.Mal)).EndsWith("5:Fallo", StringComparison.Ordinal) && Estados(VistaDePasos.Filas(cinco, sin5, true, Tono.Aviso)).EndsWith("5:Aviso", StringComparison.Ordinal) &&
                        Estados(VistaDePasos.Filas(cinco, sin5, true, Tono.Normal)).EndsWith("5:SinConfirmar", StringComparison.Ordinal) && Estados(VistaDePasos.Filas(cinco, sin5, false, Tono.Normal)).EndsWith("5:EnCurso", StringComparison.Ordinal),
                "sin resultado, el ultimo sigue diciendo fallo, falta algo, sin confirmar o en curso (ninguno es ✓)");

            // [29-nov-2026, ronda 4] Leve 2 de la ronda 3 del revisor: debajo del resumen, CUAL no se pudo comprobar y POR QUE: la ultima
            // linea de ese paso tal cual la dijo el trabajo (la de (d2), sin su .sha256); nunca la del ultimo paso (ya es la del Listo).
            const string sinSuSha = "Lo que no he podido comprobar: que el paquete sea el que preparó Steven (junto a él no estaba su «DDCoop-para-amigos-20261130.zip.sha256»).";
            var conLinea = PrimeraVez();
            conLinea.AddRange(new[] { "   Instalado. La próxima vez, «Cooperativo Darkest Dungeon» del escritorio va directo a la App.", "   " + sinSuSha, "", "5. Abriendo la App del cooperativo…", "   Abierta. Esta ventana se cierra sola." });
            var porQueD2 = VistaDePasos.PorQueDelListo(VistaDePasos.Filas(conLinea, sinSha, true, Tono.Bien));
            i.Comprobar(porQueD2.Count == 1 && porQueD2[0] == sinSuSha, "(d2) debajo del resumen, la linea del trabajo que dice cual y por que, entera: «" + string.Join(" | ", porQueD2.ToArray()) + "»");
            var porQueDos = VistaDePasos.PorQueDelListo(VistaDePasos.Filas(steam.Concat(new[] { "   " + sinSuSha, "", "5. Abriendo la App del cooperativo…", "   Abierta." }).ToList(), dos, true, Tono.Bien));
            i.Comprobar(porQueDos.Count == 2 && porQueDos[0].EndsWith("(Steam no dice si está entero: lo comprueba el instalador).", StringComparison.Ordinal) && porQueDos[1] == sinSuSha,
                "dos sin comprobar (el 3 y el 4): las dos lineas, en orden: «" + string.Join(" | ", porQueDos.ToArray()) + "»");
            i.Comprobar(VistaDePasos.PorQueDelListo(bien5).Count == 0 && VistaDePasos.PorQueDelListo(VistaDePasos.Filas(cinco, lenta, true, Tono.Normal)).Count == 0 &&
                        VistaDePasos.PorQueDelListo(new List<FilaDePaso>()).Count == 0 && VistaDePasos.PorQueDelListo(null).Count == 0,
                "con los cinco comprobados, o si el que no se sabe es el ultimo (la App que tarda: su linea ya es la del Listo), o sin pasos: nada mas");
            var sinResultado2 = new Dictionary<int, ResultadoDelPaso>(todos);
            sinResultado2.Remove(2);
            var porQue2 = VistaDePasos.PorQueDelListo(VistaDePasos.Filas(cinco, sinResultado2, true, Tono.Bien));
            i.Comprobar(porQue2.Count == 1 && porQue2[0] == "Bien: instalado (versión 9.0.23).", "un paso acabado sin resultado del trabajo tambien se dice: «" + string.Join(" | ", porQue2.ToArray()) + "»");

            // La comprobacion de las pruebas (LoQueSeVe, la que usan la e2e y el arnes) ve lo que tiene que ver. Registro de pega.
            var reg = new List<string> { "# inicio pid=1", "paso: 1. Uno", "paso:    bien", "# resultado paso=1 comprobado", "paso: 2. Dos", "paso:    no lo sé", "# resultado paso=2 no-se-sabe", "paso: 3. Tres", "paso:    algo" };
            string tarjeta = "1. Uno\r\nbien\r\n2. Dos\r\nno lo sé\r\n3. Tres\r\nalgo";
            Func<string, string, string> accesible = delegate(string e2, string e3) { return "Paso 1, hecho y comprobado: Uno. bien\r\nPaso 2, " + e2 + ": Dos. no lo sé\r\nPaso 3, " + e3 + ": Tres. algo"; };
            Func<string, List<Visto>> tarjetaQueDice = delegate(string acc) { return new List<Visto> { new Visto { Clase = "WindowsForms10.Window", Texto = tarjeta, Accesible = acc } }; };
            i.Comprobar(LoQueSeVe.ProblemaDeLosPasos(tarjetaQueDice(accesible("sin poder comprobarlo", "en curso")), reg, false, 5) == null,
                "LoQueSeVe: acepta la tarjeta que dice de cada paso lo que dice su registro");
            string conCheck = LoQueSeVe.ProblemaDeLosPasos(tarjetaQueDice(accesible("hecho y comprobado", "en curso")), reg, false, 5);
            i.Comprobar(conCheck != null, "LoQueSeVe: ve un ✓ donde el registro dice «no-se-sabe»: " + conCheck);
            i.Comprobar(LoQueSeVe.ProblemaDeLosPasos(tarjetaQueDice(null), reg, false, 5) != null && LoQueSeVe.ProblemaDeLosPasos(tarjetaQueDice(accesible("sin poder comprobarlo", "hecho y comprobado")), reg, false, 5) != null,
                "LoQueSeVe: sin nombre accesible, o con el paso en curso dado por hecho, tampoco vale");
            var regListo = new List<string>(reg) { "# resultado paso=3 comprobado", "paso: 4. Cuatro", "# resultado paso=4 comprobado", "paso: 5. Cinco", "paso:    Abierta.", "# resultado paso=5 comprobado", "# fin codigo=0 motivo=app-abierta cierre=solo" };
            Func<string, List<Visto>> listoQueDice = delegate(string frase) { return new List<Visto> { new Visto { Clase = "x", Texto = "Abierta." }, new Visto { Clase = "x", Texto = frase } }; };
            i.Comprobar(LoQueSeVe.ResumenEsperado(regListo, 5) == "4 de 5 pasos comprobados; 1 sin poder comprobarlo" &&
                        LoQueSeVe.ResumenEsperado(regListo.Select(l => l.Replace("no-se-sabe", "comprobado")).ToList(), 5) == "Los 5 pasos están bien",
                "LoQueSeVe: el resumen que corresponde al registro («" + LoQueSeVe.ResumenEsperado(regListo, 5) + "»; con los cinco comprobados, «Los 5 pasos están bien»)");
            i.Comprobar(LoQueSeVe.ProblemaDeLosPasos(listoQueDice("4 de 5 pasos comprobados; 1 sin poder comprobarlo"), regListo, false, 5) == null &&
                        LoQueSeVe.Problema(listoQueDice("4 de 5 pasos comprobados; 1 sin poder comprobarlo"), regListo, false, 5) == null,
                "LoQueSeVe: en Listo acepta el resumen con el numero real (y lo cuenta como rotulo del registro)");
            i.Comprobar(LoQueSeVe.ProblemaDeLosPasos(listoQueDice("Los 5 pasos están bien"), regListo, false, 5) != null && LoQueSeVe.Problema(listoQueDice("3 de 5 pasos comprobados"), regListo, false, 5) != null &&
                        LoQueSeVe.ProblemaDeLosPasos(new List<Visto> { new Visto { Clase = "x", Texto = "Abierta." } }, regListo, false, 5) != null,
                "LoQueSeVe: «Los 5 pasos están bien» con un paso sin comprobar, otra cifra, o el Listo sin resumen, no valen");

            // [29-nov-2026, ronda 4] Leve 2 de la ronda 3 del revisor: en Listo, ademas del resumen, cual no se pudo comprobar y por que
            // (la ultima linea de ese paso, del registro tal cual). La comprobacion que usan la e2e y el arnes (LoQueSeVe.PorQueEsperado).
            var porQue = LoQueSeVe.PorQueEsperado(regListo);
            var sinResultado1 = LoQueSeVe.PorQueEsperado(regListo.Where(l => l != "# resultado paso=1 comprobado").ToList());
            i.Comprobar(porQue.Count == 1 && porQue[0] == "no lo sé" && sinResultado1.Count == 2 && sinResultado1[0] == "bien" &&
                        LoQueSeVe.PorQueEsperado(regListo.Where(l => !l.StartsWith("# fin ", StringComparison.Ordinal)).ToList()).Count == 0 &&
                        LoQueSeVe.PorQueEsperado(regListo.Select(l => l.Replace("no-se-sabe", "comprobado")).ToList()).Count == 0,
                "LoQueSeVe: en Listo hay que ensenar la ultima linea del paso que no se pudo comprobar («" + string.Join(" | ", porQue.ToArray()) + "»; tambien la de uno acabado sin resultado); sin Listo, o con todos comprobados, nada");
            i.Comprobar(LoQueSeVe.ProblemaDelPorQue(listoQueDice("no lo sé"), regListo) == null && LoQueSeVe.ProblemaDelPorQue(listoQueDice("4 de 5 pasos comprobados; 1 sin poder comprobarlo"), regListo) != null &&
                        LoQueSeVe.ProblemaDelPorQue(listoQueDice("no lo s…"), regListo) != null,
                "LoQueSeVe: el Listo con esa linea entera vale; sin ella, o recortada, no");

            // [29-nov-2026, ronda 4] Leve 4 de la ronda 3 del revisor: la comprobacion de las pruebas (LoQueSeVe) ya no deja pasar el ✓ del
            // ultimo paso sin su «comprobado» (antes, al terminar, valia «cualquiera»), ni «Los 5 pasos están bien» sin los cinco.
            var regSin5 = regListo.Where(l => l != "# resultado paso=5 comprobado").Select(l => l.Replace("no-se-sabe", "comprobado")).ToList();   // Listo; 1 a 4 comprobados, el 5 sin resultado
            i.Comprobar(LoQueSeVe.ProblemaDeLosPasos(listoQueDice("Los 5 pasos están bien"), regSin5, false, 5) != null &&
                        LoQueSeVe.ProblemaDeLosPasos(listoQueDice("4 de 5 pasos comprobados; 1 sin poder comprobarlo"), regSin5, false, 5) == null &&
                        LoQueSeVe.Problema(listoQueDice("4 de 5 pasos comprobados; 1 sin poder comprobarlo"), regSin5, false, 5) == null,
                "LoQueSeVe: en Listo con el ultimo paso SIN su «comprobado», «Los 5 pasos están bien» no vale (antes valia cualquiera); «4 de 5 …; 1 sin poder comprobarlo», si");
            var regInforme = new List<string>(reg) { "# fin codigo=0 motivo=comprobado-preparar cierre=persona" };   // el 3, el ultimo, sin resultado
            i.Comprobar(LoQueSeVe.ProblemaDeLosPasos(tarjetaQueDice(accesible("sin poder comprobarlo", "hecho y comprobado")), regInforme, false, 5) != null &&
                        LoQueSeVe.ProblemaDeLosPasos(tarjetaQueDice(accesible("sin poder comprobarlo", "sin confirmar")), regInforme, false, 5) == null,
                "LoQueSeVe: al terminar, el ultimo paso sin resultado no puede decir «hecho y comprobado» (sin confirmar, si)");

            // Cada estado se dice con sus palabras (Narrador y pruebas), todas distintas.
            var palabras = Enum.GetValues(typeof(EstadoDelPaso)).Cast<EstadoDelPaso>().Select(e => VistaDePasos.Llano(e)).ToList();
            i.Comprobar(palabras.Distinct().Count() == palabras.Count && VistaDePasos.Llano(EstadoDelPaso.Hecho) == "hecho y comprobado" && VistaDePasos.Llano(EstadoDelPaso.NoSeSabe) == "sin poder comprobarlo" &&
                        VistaDePasos.Llano(EstadoDelPaso.Simulado) == "simulado (modo comprobar)", "cada estado con sus palabras, todas distintas: " + string.Join(" | ", palabras.ToArray()));
        }
    }
}
