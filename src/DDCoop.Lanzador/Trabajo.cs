// Lanzador de un clic: los cinco pasos, en orden (C# 5, .NET Framework 4.8). Corre en su propio hilo; la ventana solo pinta.
// Solo LEE el registro de Windows, Steam y el juego. Escribe SOLO en su carpeta de trabajo (por defecto %LOCALAPPDATA%\DDCoop).
// Nunca borra: una version vieja se queda; una descompresion a medias se queda con su nombre «….a-medias-<hora>».
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace DDCoop.Lanzador
{
    internal sealed class Trabajo
    {
        private const string Acceso = "«Cooperativo Darkest Dungeon»";
        private const string NombreDeLaMarca = "instalado.txt";

        /// <summary>[28-nov-2026] Cuantos pasos numerados dice <see cref="Todo"/> («1. …» a «5. …»): la ventana ensena «Paso N de 5».
        /// Si se anade o quita un paso, se cambia aqui tambien.</summary>
        internal const int Pasos = 5;

        private readonly Opciones _op;
        private readonly IPantalla _p;
        private readonly string _junto;     // la carpeta del lanzador, donde estan los .zip
        private readonly string _carpeta;   // donde descomprime y deja su registro

        // [29-nov-2026] Como acaba cada paso lo dice el trabajo (IPantalla.Resultado), no la ventana por el orden (leves 5 y 6 del revisor).
        private int _paso;                                     // el paso empezado (si salta una excepcion en medio, ese ha fallado)
        private readonly HashSet<int> _dichos = new HashSet<int>();
        private bool _sinHuellaDeReferencia;                    // el paquete no traia su «.sha256»: no se pudo comprobar que es el de Steven
        private string _huellaComprobada;                       // [ronda 4] la de su «.sha256», si cuadro con el paquete (va a «instalado.txt»)

        public Trabajo(Opciones op, IPantalla pantalla, string junto, string carpeta)
        {
            _op = op;
            _p = pantalla;
            _junto = junto;
            _carpeta = carpeta;
        }

        public void Hacer()
        {
            try
            {
                Todo();
            }
            catch (Exception ex)
            {
                _p.Anotar("# excepcion " + ex.ToString().Replace("\r\n", " | "));
                if (_paso > 0 && !_dichos.Contains(_paso)) Acabar(_paso, ResultadoDelPaso.Fallo);
                _p.Titular("No se ha podido terminar", Tono.Mal);
                _p.Indicar("Ha pasado algo que el lanzador no esperaba: " + ex.Message + "\r\n\r\nNo se ha borrado nada. Haz una foto de esta ventana y mándasela a Steven.");
                _p.Terminar(1, "excepcion " + ex.GetType().Name, false);
            }
        }

        private void Todo()
        {
            _p.Titular("Comprobando que está todo listo…", Tono.Normal);
            _p.Decir("Usuario de Windows: «" + Environment.UserName + "». El paquete del cooperativo se busca junto a este lanzador, en «" + _junto + "».");
            if (_op.Comprobar) _p.Decir("Modo comprobar: solo miro y lo digo; no se descomprime, no se instala ni se abre nada.");
            if (!Documentos()) return;
            if (!Runtime()) return;
            string juego;
            if (!Juego(out juego)) return;
            string app;
            if (!Paquete(juego, out app)) return;
            AbrirLaApp(app);
        }

        /// <summary>[29-nov-2026] El paso <paramref name="paso"/> acabo asi (a la ventana, que pinta su icono, y al registro).</summary>
        private void Acabar(int paso, ResultadoDelPaso resultado)
        {
            _dichos.Add(paso);
            _p.Resultado(paso, resultado);
        }

        // ---- 1. Documentos ---------------------------------------------------------------------------------------------

        private bool Documentos()
        {
            _p.Decir("");
            _p.Decir("1. Tu carpeta Documentos");
            _paso = 1;
            bool simulado = _op.SimularDocumentos != null;
            string valor = simulado ? _op.SimularDocumentos : LeerPersonal();
            string nota = simulado ? " [simulado con --simular-documentos]" : "";
            if (Logica.ValorSigueAlPerfil(valor))
            {
                _p.Decir("   Bien: está en su sitio («" + Environment.ExpandEnvironmentVariables(valor) + "»)" + nota + ".");
                Acabar(1, ResultadoDelPaso.Comprobado);
                return true;
            }

            string porQue;
            if (valor == null)
            {
                _p.Decir("   No lo sé: Windows no dice dónde guarda tu carpeta Documentos" + nota + ".");
                Acabar(1, ResultadoDelPaso.NoSeSabe);
                _p.Titular("No sé dónde guarda Windows tu carpeta Documentos", Tono.Aviso);
                porQue = "Windows no dice dónde guarda tu carpeta Documentos, que es donde Darkest Dungeon guarda tus partidas de siempre. " +
                         "Para no arriesgarlas, el cooperativo se juega desde otro usuario de Windows, el que creaste para el cooperativo: ";
            }
            else
            {
                _p.Decir("   Está en «" + valor + "» (OneDrive u otra carpeta fija)" + nota + ".");
                Acabar(1, ResultadoDelPaso.Falta);
                _p.Titular("Entra con tu otro usuario de Windows para jugar", Tono.Aviso);
                porQue = "Tu carpeta Documentos está en «" + valor + "». Darkest Dungeon guarda ahí tus partidas de siempre y, en este usuario " +
                         "de Windows, el cooperativo no puede separar las suyas. Por eso se juega desde otro usuario de Windows, el que creaste para el cooperativo: ";
            }

            _p.Indicar(porQue + "cierra sesión, entra con ese usuario y haz doble clic en " + Acceso + " del escritorio.\r\n\r\n" +
                       "Si aún no lo tienes, créalo tú (una sola vez): Configuración > Cuentas > Otros usuarios > Agregar cuenta > " +
                       "«No tengo los datos de inicio de sesión de esta persona» > «Agregar un usuario sin cuenta de Microsoft». Ponle un nombre " +
                       "(por ejemplo «Darkest»). Si al entrar Windows te ofrece OneDrive, dile que no.\r\n\r\n" +
                       "Darkest Dungeon y el programa de Microsoft sirven para todos los usuarios del PC: no hay que instalarlos otra vez. " +
                       "No cambies nada de OneDrive ni de tus carpetas.");
            _p.Boton("Abrir «Otros usuarios» de Configuración", Logica.OtrosUsuarios);
            _p.Terminar(1, "documentos", false);
            return false;
        }

        private static string LeerPersonal()
        {
            try
            {
                using (var clave = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders"))
                {
                    if (clave == null) return null;
                    return clave.GetValue("Personal", null, RegistryValueOptions.DoNotExpandEnvironmentNames) as string;
                }
            }
            catch (Exception ex)
            {
                if (ex is System.Security.SecurityException || ex is IOException || ex is UnauthorizedAccessException) return null;
                throw;
            }
        }

        // ---- 2. El runtime de escritorio de .NET 9 -------------------------------------------------------------------

        private bool Runtime()
        {
            _p.Decir("");
            _p.Decir("2. El programa de Microsoft que necesita el cooperativo (.NET Desktop Runtime 9)");
            _paso = 2;
            string version = BuscarRuntime();
            string nota = _op.SimularRuntime != null ? " [simulado con --simular-runtime: solo miro «" + _op.SimularRuntime + "»]" : "";
            if (version != null)
            {
                _p.Decir("   Bien: instalado (versión " + version + ")" + nota + ".");
                Acabar(2, ResultadoDelPaso.Comprobado);
                return true;
            }

            _p.Decir("   No está instalado" + nota + ".");
            Acabar(2, ResultadoDelPaso.Falta);
            _p.Titular("Falta un programa gratuito de Microsoft", Tono.Aviso);
            _p.Indicar("El cooperativo necesita el «.NET Desktop Runtime 9» de Microsoft (es gratuito; los .NET 6, 8 o 10 no sirven para esto). " +
                       "Pulsa «Abrir la página de Microsoft» y, en la columna «.NET Desktop Runtime», elige Windows «x64» (el instalador). " +
                       "Ábrelo y sigue sus pasos. Después vuelve a hacer doble clic en " + Acceso + ".");
            _p.Boton("Abrir la página de Microsoft", Logica.PaginaDelRuntime);
            _p.Terminar(1, "runtime", false);
            return false;
        }

        /// <summary>La version 9.x de Microsoft.WindowsDesktop.App: en las carpetas de .NET de este PC (la registrada y la de
        /// Archivos de programa) y, si no, con «dotnet --list-runtimes». Con --simular-runtime solo se mira esa carpeta.</summary>
        private string BuscarRuntime()
        {
            var raices = new List<string>();
            if (_op.SimularRuntime != null)
            {
                raices.Add(_op.SimularRuntime);
            }
            else
            {
                string registrada = LeerHklm(@"SOFTWARE\dotnet\Setup\InstalledVersions\x64", "InstallLocation");
                if (!string.IsNullOrEmpty(registrada)) raices.Add(registrada);
                foreach (var variable in new[] { "ProgramW6432", "ProgramFiles" })
                {
                    string pf = Environment.GetEnvironmentVariable(variable);
                    if (!string.IsNullOrEmpty(pf)) raices.Add(Path.Combine(pf, "dotnet"));
                }
            }

            foreach (var r in raices)
            {
                try
                {
                    string escritorio = Path.Combine(r, "shared", "Microsoft.WindowsDesktop.App");
                    if (!Directory.Exists(escritorio)) continue;
                    string v = Logica.VersionNueveMasAlta(Directory.GetDirectories(escritorio).Select(d => Path.GetFileName(d)));
                    if (v != null) return v;
                }
                catch (Exception ex)
                {
                    if (!(ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)) throw;
                }
            }

            return _op.SimularRuntime != null ? null : RuntimeSegunDotnet();
        }

        private static string RuntimeSegunDotnet()
        {
            var salida = new StringBuilder();
            try
            {
                var psi = new ProcessStartInfo("dotnet", "--list-runtimes");
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                using (var p = new Process())
                {
                    p.StartInfo = psi;
                    p.OutputDataReceived += delegate(object s, DataReceivedEventArgs e) { if (e.Data != null) lock (salida) salida.AppendLine(e.Data); };
                    p.ErrorDataReceived += delegate { };
                    p.Start();
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();
                    if (!p.WaitForExit(15000)) return null;   // no contesta: no se sabe (nunca se fuerza su cierre)
                    p.WaitForExit();
                }
            }
            catch (System.ComponentModel.Win32Exception)
            {
                return null;   // no hay «dotnet» en el PATH
            }

            lock (salida) return Logica.RuntimeDelListado(salida.ToString());
        }

        private static string LeerHklm(string ruta, string nombre)
        {
            foreach (var vista in new[] { RegistryView.Registry32, RegistryView.Registry64 })
            {
                try
                {
                    using (var raiz = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, vista))
                    using (var clave = raiz.OpenSubKey(ruta))
                    {
                        string v = clave == null ? null : clave.GetValue(nombre) as string;
                        if (!string.IsNullOrEmpty(v)) return v;
                    }
                }
                catch (Exception ex)
                {
                    if (!(ex is System.Security.SecurityException || ex is IOException || ex is UnauthorizedAccessException)) throw;
                }
            }

            return null;
        }

        // ---- 3. Darkest Dungeon en Steam ------------------------------------------------------------------------------

        private bool Juego(out string juego)
        {
            juego = null;
            _p.Decir("");
            _p.Decir("3. Darkest Dungeon en Steam");
            _paso = 3;
            bool simulado = _op.SimularSteam != null;
            string nota = simulado ? " [simulado con --simular-steam]" : "";
            string steam = simulado ? Logica.Normalizar(_op.SimularSteam) : SteamDelRegistro();
            if (string.IsNullOrEmpty(steam) || !Directory.Exists(steam))
            {
                _p.Decir("   No encuentro Steam" + (string.IsNullOrEmpty(steam) ? "" : " en «" + steam + "»") + nota + ".");
                Acabar(3, ResultadoDelPaso.Falta);
                _p.Titular("No encuentro Steam en este PC", Tono.Aviso);
                _p.Indicar("Para jugar hace falta Steam con Darkest Dungeon instalado. Instala Steam, entra con tu cuenta e instala Darkest Dungeon " +
                           "(y sus DLC si los tienes). Después vuelve a hacer doble clic en " + Acceso + ".");
                _p.Terminar(1, "steam", false);
                return false;
            }

            string vdf = LeerTexto(Path.Combine(steam, "steamapps", "libraryfolders.vdf")) ?? LeerTexto(Path.Combine(steam, "config", "libraryfolders.vdf"));
            var bibliotecas = Logica.Bibliotecas(steam, vdf);
            string aMedias = null;
            foreach (var b in bibliotecas)
            {
                string acf = LeerTexto(Path.Combine(b, "steamapps", "appmanifest_" + Logica.IdDeDarkest + ".acf"));
                if (acf == null) continue;
                string dir = Logica.ValorDeAcf(acf, "installdir");
                if (string.IsNullOrEmpty(dir)) dir = Logica.CarpetaDelJuego;
                string carpeta = Path.Combine(b, "steamapps", "common", dir);
                var estado = Logica.EstadoDelManifiesto(acf);
                if (Directory.Exists(carpeta) && estado != EstadoDelJuego.AMedias)
                {
                    juego = carpeta;
                    _p.Decir("   Bien: instalado en «" + carpeta + "»" +
                             (estado == EstadoDelJuego.Desconocido ? " (Steam no dice si está entero: lo comprueba el instalador)" : "") + nota + ".");
                    // [29-nov-2026] Si Steam no dice si esta entero, no se sabe: no lleva ✓ (leve 5 del revisor).
                    Acabar(3, estado == EstadoDelJuego.Desconocido ? ResultadoDelPaso.NoSeSabe : ResultadoDelPaso.Comprobado);
                    return true;
                }

                if (aMedias == null) aMedias = carpeta;
            }

            if (aMedias != null)
            {
                _p.Decir("   Steam lo tiene a medias en «" + aMedias + "» (se está descargando o no terminó)" + nota + ".");
                Acabar(3, ResultadoDelPaso.Falta);
                _p.Titular("Steam aún no ha terminado de instalar Darkest Dungeon", Tono.Aviso);
                _p.Indicar("Espera a que Steam termine de descargarlo y vuelve a hacer doble clic en " + Acceso + ". " +
                           "Si la descarga está parada, pulsa «Instalar Darkest Dungeon en Steam».");
                _p.Boton("Instalar Darkest Dungeon en Steam", Logica.InstalarEnSteam);
                _p.Terminar(1, "juego-a-medias", false);
                return false;
            }

            _p.Decir("   No está en ninguna biblioteca de Steam (miré en «" + string.Join("», «", bibliotecas) + "»)" + nota + ".");
            Acabar(3, ResultadoDelPaso.Falta);
            _p.Titular("Falta Darkest Dungeon", Tono.Aviso);
            _p.Indicar("No encuentro Darkest Dungeon en tus bibliotecas de Steam. Si Steam lo está descargando, espera a que termine. Si no, pulsa " +
                       "«Instalar Darkest Dungeon en Steam»: Steam te pregunta antes de instalar y te dice cuánto ocupa (si no lo tienes, te abre su " +
                       "tienda: comprarlo es decisión tuya). Instala también sus DLC si los tienes. Después vuelve a hacer doble clic en " + Acceso + ".");
            _p.Boton("Instalar Darkest Dungeon en Steam", Logica.InstalarEnSteam);
            _p.Terminar(1, "juego", false);
            return false;
        }

        private static string SteamDelRegistro()
        {
            try
            {
                using (var clave = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
                {
                    string v = clave == null ? null : clave.GetValue("SteamPath") as string;
                    if (!string.IsNullOrEmpty(v)) return Logica.Normalizar(v);
                }
            }
            catch (Exception ex)
            {
                if (!(ex is System.Security.SecurityException || ex is IOException || ex is UnauthorizedAccessException)) throw;
            }

            string hklm = LeerHklm(@"SOFTWARE\Valve\Steam", "InstallPath");
            return hklm == null ? null : Logica.Normalizar(hklm);
        }

        private static string LeerTexto(string ruta)
        {
            try
            {
                return File.Exists(ruta) ? File.ReadAllText(ruta) : null;
            }
            catch (Exception ex)
            {
                if (ex is IOException || ex is UnauthorizedAccessException) return null;
                throw;
            }
        }

        // ---- 4. El paquete: la primera vez (o uno mas nuevo), copiar, comprobar, descomprimir e instalar ----------------

        private bool Paquete(string juego, out string app)
        {
            app = null;
            _p.Decir("");
            _p.Decir("4. El cooperativo en este usuario de Windows");
            _paso = 4;
            var zips = PaquetesJunto();
            List<string> incompletos;
            var preparados = PaquetesPreparados(out incompletos);
            if (zips.Count == 0)
            {
                if (preparados.Count > 0)
                {
                    string carpetaVieja = preparados[0];
                    _p.Decir("   No encuentro el paquete junto al lanzador, pero en este usuario ya hay uno preparado («" + Path.GetFileName(carpetaVieja) + "»): uso ese.");
                    // [ronda 4] Su marca, su instalador y su App estan (PaquetesPreparados); que sea el de Steven, segun lo que conste.
                    Acabar(4, HuellaDeLoPreparado(Path.Combine(carpetaVieja, NombreDeLaMarca), Path.GetFileName(carpetaVieja) + ".zip", false));
                    app = AppDe(BuscarPaquete(carpetaVieja));
                    return true;
                }

                // [20-oct-2026] Uno preparado SIN la App (un antivirus que la aparto, un borrado a mano) no vale: antes se usaba igual
                // y el lanzador acababa en «Ha pasado algo que no esperaba».
                _p.Decir("   No hay ningún «" + Logica.PrefijoDelPaquete + "….zip» en «" + _junto + "»" +
                         (incompletos.Count > 0 ? "; y lo preparado en este usuario («" + string.Join("», «", incompletos) + "») está incompleto: le falta la App del cooperativo" : "") + ".");
                Acabar(4, ResultadoDelPaso.Fallo);
                _p.Titular("Falta el paquete del cooperativo", Tono.Mal);
                _p.Indicar("No encuentro el paquete del cooperativo (un fichero «" + Logica.PrefijoDelPaquete + "….zip») junto a este lanzador, en «" + _junto +
                           "». Tiene que estar en la misma carpeta que el lanzador" +
                           (incompletos.Count > 0 ? ", porque lo que ya estaba preparado en este usuario está incompleto (le falta la App del cooperativo; no lo borro)" : "") +
                           ". " + MandaleElRegistro());
                _p.Boton("Abrir la carpeta del registro", _carpeta);
                _p.Terminar(1, "sin-paquete", false);
                return false;
            }

            var zip = zips[0];
            string fecha = Logica.FechaDelPaquete(zip.Nombre);
            string deQue = "el paquete " + (fecha != null ? "del " + fecha + ", " : "") + "«" + zip.Nombre + "»";
            string final = Path.Combine(_carpeta, Logica.CarpetaDelPaquete(zip.Nombre));
            string marca = Path.Combine(final, NombreDeLaMarca);
            string yaInstalado = File.Exists(marca) ? BuscarPaquete(final) : null;
            if (yaInstalado != null && File.Exists(AppDe(yaInstalado)))
            {
                _p.Decir("   Ya está preparado en este usuario (" + deQue + "): voy directo a la App.");
                // [ronda 4] Su marca y su App estan; que sea el de Steven, segun lo que conste (leve 3 de la ronda 3 del revisor).
                Acabar(4, HuellaDeLoPreparado(marca, zip.Nombre, true));
                app = AppDe(yaInstalado);
                return true;
            }

            var anteriores = preparados.Where(c => !string.Equals(c, final, StringComparison.OrdinalIgnoreCase)).ToList();
            var otros = anteriores.Select(c => Path.GetFileName(c)).ToList();
            if (otros.Count > 0)
                _p.Decir("   Hay un paquete más nuevo junto al lanzador (" + deQue + "): lo preparo. Lo que ya había («" + string.Join("», «", otros) + "») se queda como está.");
            else
                _p.Decir("   Primera vez en este usuario de Windows: lo preparo ahora (" + deQue + ").");

            // [20-oct-2026] Con la App de una version anterior abierta no se prepara la nueva: se copian sus datos (que la App escribe al
            // cerrarse) y las dos usarian la misma copia del juego. Se pone delante y se pide cerrarla.
            foreach (var c in anteriores)
            {
                string datosViejos = DatosDe(BuscarPaquete(c));
                if (datosViejos == null || !AppAbierta.EstaAbierta(datosViejos)) continue;
                var abierta = AppAbierta.Esperar(datosViejos, TimeSpan.FromSeconds(2));
                _p.Anotar("# app anterior abierta datos=" + datosViejos + " pid=" + (abierta == null ? 0 : abierta.Pid));
                _p.Decir("   La App del cooperativo de antes («" + Path.GetFileName(c) + "») está abierta: así no puedo preparar la nueva.");
                if (!_op.Comprobar && !_op.FueraDePantalla) AppAbierta.PonerDelante(abierta);
                if (!_op.Comprobar) AppAbierta.PedirQueSeVea(datosViejos);
                Acabar(4, ResultadoDelPaso.Falta);
                _p.Titular("Cierra la App del cooperativo para poner la versión nueva", Tono.Aviso);
                _p.Indicar("La App del cooperativo está abierta" + (_op.Comprobar || _op.FueraDePantalla ? "" : " (te la he puesto delante)") + ". Ciérrala (si estás en una " +
                           "partida, sal de ella antes) y vuelve a hacer doble clic en " + Acceso + ": prepararé la versión nueva con tu nombre y tus datos. " +
                           "No se ha copiado ni cambiado nada.");
                _p.Terminar(1, "app-anterior-abierta", false);
                return false;
            }

            // [20-oct-2026] La huella de referencia: el paquete lleva al lado su «.sha256» (crear-paquete.ps1) y se compara ANTES de usarlo.
            if (!HuellaDeReferencia(zip.Nombre)) return false;

            if (!Directory.Exists(final))
            {
                string motivo;
                string problema = ProblemaDelZip(Path.Combine(_junto, zip.Nombre), final, out motivo);
                if (problema != null)
                {
                    _p.Decir("   " + problema);
                    Acabar(4, ResultadoDelPaso.Fallo);
                    _p.Titular(motivo == "ruta-larga" ? "La carpeta del cooperativo tiene una ruta demasiado larga" : "El paquete del cooperativo está dañado", Tono.Mal);
                    _p.Indicar(problema + " No se ha copiado ni descomprimido nada. Avísale a Steven (mándale una foto de esta ventana).");
                    _p.Terminar(1, motivo, false);
                    return false;
                }
            }

            if (_op.Comprobar)
            {
                _p.Decir("   [modo comprobar] Lo copiaría a «" + final + "», comprobaría su huella, lo descomprimiría" +
                         (anteriores.Count > 0 ? ", le pasaría los datos de la App de «" + otros[0] + "»" : "") + " y ejecutaría su instalador" + DestinosDichos() + ".");
                Acabar(4, ResultadoDelPaso.Simulado);
                _p.Decir("");
                _p.Decir("5. Abriría la App del cooperativo.");
                _paso = 5;
                Acabar(5, ResultadoDelPaso.Simulado);
                _p.Titular("Comprobación terminada: todo listo para preparar el cooperativo", Tono.Bien);
                _p.Indicar("No se ha descomprimido, instalado ni abierto nada (modo comprobar).");
                _p.Terminar(0, "comprobado-preparar", false);
                return false;
            }

            _p.Titular("Preparando el cooperativo (solo la primera vez)…", Tono.Normal);
            _p.Ocupado(true);   // mientras copia, descomprime, hereda e instala, la X no cierra (Ventana.OnFormClosing)
            try
            {
                string huella = null;
                if (Directory.Exists(final))
                {
                    _p.Decir("   Ya estaba descomprimido en «" + final + "»: lo aprovecho.");
                }
                else
                {
                    huella = CopiarYDescomprimir(zip.Nombre, final);
                    if (huella == null) return false;
                }

                string paquete = BuscarPaquete(final);
                if (paquete == null)
                {
                    _p.Decir("   En «" + final + "» no está el instalador del cooperativo: la carpeta está incompleta.");
                    Acabar(4, ResultadoDelPaso.Fallo);
                    _p.Titular("El paquete preparado está incompleto", Tono.Mal);
                    _p.Indicar("La carpeta «" + final + "» está incompleta. No la borro: cámbiale el nombre (por ejemplo, añade «-vieja» al final) y vuelve a " +
                               "hacer doble clic en " + Acceso + ". Si no sabes hacerlo, avísale a Steven.");
                    _p.Terminar(1, "paquete-incompleto", false);
                    return false;
                }

                HeredarDatos(paquete, anteriores);
                if (!Instalar(paquete, juego, marca, zip.Nombre, huella ?? Sha256(Path.Combine(_junto, zip.Nombre)))) return false;
                if (_sinHuellaDeReferencia)
                {
                    // [29-nov-2026] Instalado, pero sin su «.sha256» no se sabe si el paquete es el de Steven: ese paso no lleva ✓ y lo dice
                    // con palabras en su ultima linea (la que se ve en la tarjeta, entera).
                    _p.Decir("   Lo que no he podido comprobar: que el paquete sea el que preparó Steven (junto a él no estaba su «" + zip.Nombre + ".sha256»).");
                    Acabar(4, ResultadoDelPaso.NoSeSabe);
                }
                else
                {
                    Acabar(4, ResultadoDelPaso.Comprobado);
                }

                app = AppDe(paquete);
                return true;
            }
            finally
            {
                _p.Ocupado(false);
            }
        }

        /// <summary>«Mándale a Steven el registro…» con la ruta EXACTA del registro del lanzador (lo unico que hace falta para saber que
        /// paso; la ventana entera esta dentro, linea a linea).</summary>
        private string MandaleElRegistro()
        {
            return "Mándale a Steven el registro «" + Path.Combine(_carpeta, "lanzador.log") + "» (el botón «Abrir la carpeta del registro» te abre su " +
                   "carpeta); él te dirá qué hacer. No se ha borrado nada.";
        }

        /// <summary>[20-oct-2026] Compara el .zip con su huella de referencia («&lt;zip&gt;.sha256» junto a el). Sin ese fichero sigue (los
        /// paquetes de antes no lo traen) y lo dice; con uno que no se lee o que no cuadra, para sin copiar nada. True = se puede seguir.</summary>
        private bool HuellaDeReferencia(string nombreZip)
        {
            string zip = Path.Combine(_junto, nombreZip);
            string fichero = zip + ".sha256";
            if (!File.Exists(fichero))
            {
                _p.Decir("   Junto al paquete no está su huella de referencia («" + nombreZip + ".sha256»): no puedo compararlo con el que preparó Steven, así que sigo sin esa comprobación.");
                _p.Anotar("# huella de referencia: no hay");
                _sinHuellaDeReferencia = true;
                return true;
            }

            string referencia = Logica.HuellaDeReferencia(LeerTexto(fichero));
            string huella = Sha256(zip);
            _p.Anotar("# huella de referencia=" + (referencia ?? "(ilegible)") + " paquete=" + huella);
            if (referencia != null && string.Equals(referencia, huella, StringComparison.Ordinal))
            {
                _p.Decir("   Huella del paquete comprobada: es la misma que la de su «.sha256» (" + Logica.HuellaCorta(huella) + ").");
                _huellaComprobada = referencia;
                return true;
            }

            string que = referencia == null
                ? "Su fichero de huella («" + nombreZip + ".sha256») no se puede leer: no empieza por una huella SHA-256."
                : "La huella del paquete «" + nombreZip + "» (" + Logica.HuellaCorta(huella) + ") no es la de su «.sha256» (" + Logica.HuellaCorta(referencia) +
                  "): la copia puede haber llegado incompleta o dañada.";
            _p.Decir("   " + que);
            Acabar(4, ResultadoDelPaso.Fallo);
            _p.Titular("El paquete del cooperativo no es el que preparó Steven", Tono.Mal);
            _p.Indicar(que + " No se ha copiado ni descomprimido nada. " + MandaleElRegistro());
            _p.Boton("Abrir la carpeta del registro", _carpeta);
            _p.Terminar(1, referencia == null ? "huella-ilegible" : "huella-distinta", false);
            return false;
        }

        /// <summary>[29-nov-2026, ronda 4] Leve 3 de la ronda 3 del revisor: lo que «no se sabe» no se recordaba entre arranques. Con un
        /// paquete ya preparado («Ya está preparado…» o, sin el zip junto al lanzador, «uso ese»), el paso 4 es «comprobado» solo si consta
        /// que su huella se comprobo: o lo dejo escrito la instalacion en su marca (Logica.HuellaInstalada), o se comprueba AHORA, si junto
        /// al lanzador esta su «.sha256», contra la huella de lo que se instalo (lo dice con la misma linea que al instalar). Si no, «no se
        /// sabe» y lo dice con la misma linea que la primera vez. Una instalacion de una entrega anterior (sin esa constancia) va igual:
        /// comprobada si su «.sha256» cuadra ahora; si no, «no se sabe». Solo lee: no escribe nada.</summary>
        private ResultadoDelPaso HuellaDeLoPreparado(string marca, string nombreZip, bool zipJunto)
        {
            bool alInstalar;
            string instalada = Logica.HuellaInstalada(LeerTexto(marca), out alInstalar);
            if (alInstalar) return ResultadoDelPaso.Comprobado;
            string fichero = Path.Combine(_junto, nombreZip + ".sha256");
            string porQue;
            if (!File.Exists(fichero))
            {
                porQue = zipJunto ? "junto a él no estaba su «" + nombreZip + ".sha256»" : "ni él ni su «" + nombreZip + ".sha256» están junto al lanzador";
            }
            else
            {
                string referencia = Logica.HuellaDeReferencia(LeerTexto(fichero));
                _p.Anotar("# huella de referencia=" + (referencia ?? "(ilegible)") + " instalado=" + (instalada ?? "(no consta)"));
                if (referencia != null && string.Equals(referencia, instalada, StringComparison.Ordinal))
                {
                    _p.Decir("   Huella del paquete comprobada: es la misma que la de su «.sha256» (" + Logica.HuellaCorta(referencia) + ").");
                    return ResultadoDelPaso.Comprobado;
                }

                porQue = referencia == null ? "su «" + nombreZip + ".sha256» no se puede leer"
                    : instalada == null ? "no consta la huella de lo que se instaló"
                    : "su «" + nombreZip + ".sha256» no es la huella de lo que se instaló";
            }

            _p.Decir("   Lo que no he podido comprobar: que el paquete sea el que preparó Steven (" + porQue + ").");
            return ResultadoDelPaso.NoSeSabe;
        }

        /// <summary>[20-oct-2026] Una version nueva hereda «app\datos» de la ultima instalada (su app.json con el nombre y el ultimo
        /// anfitrion, la identidad y la partida del demonio): se COPIA, la anterior se queda como estaba, nada se pisa (si la nueva ya
        /// tiene datos, no se hereda). Nunca se siguen enlaces ni se copia «juego\raiz-espejo» (Logica.OmitirAlHeredar). Va antes del
        /// instalador, que guarda una copia del app.json heredado y solo cambia lo del juego.</summary>
        private void HeredarDatos(string paquete, List<string> anteriores)
        {
            string destino = DatosDe(paquete);
            string origen = null, deCual = null;
            foreach (var c in anteriores)
            {
                string d = DatosDe(BuscarPaquete(c));
                if (d != null && Directory.Exists(d))
                {
                    origen = d;
                    deCual = Path.GetFileName(c);
                    break;
                }
            }

            if (origen == null) return;   // primera vez, o la anterior nunca se abrio: nada que heredar
            if (Directory.Exists(destino) && Directory.EnumerateFileSystemEntries(destino).Any())
            {
                _p.Decir("   Esta versión ya tenía los datos de su App («" + destino + "»): no le paso los de «" + deCual + "».");
                _p.Anotar("# herencia no: el destino ya tiene datos");
                return;
            }

            var omitidos = new List<string>();
            int ficheros = 0;
            long bytes = 0;
            CopiarDatos(origen, destino, "", omitidos, ref ficheros, ref bytes);
            _p.Decir("   Le paso a esta versión los datos de la App de «" + deCual + "» (tu nombre, tu último anfitrión y tu identidad en el cooperativo): " +
                     ficheros + " ficheros copiados. La versión anterior se queda como estaba.");
            _p.Anotar("# herencia origen=" + origen + " destino=" + destino + " ficheros=" + ficheros + " bytes=" + bytes + " omitidos=" + string.Join(" | ", omitidos));
        }

        private static void CopiarDatos(string origen, string destino, string rel, List<string> omitidos, ref int ficheros, ref long bytes)
        {
            Directory.CreateDirectory(destino);
            foreach (var d in Directory.GetDirectories(origen))
            {
                string nombre = Path.GetFileName(d);
                string r = rel.Length == 0 ? nombre : rel + "\\" + nombre;
                bool enlace = (new DirectoryInfo(d).Attributes & FileAttributes.ReparsePoint) != 0;
                if (Logica.OmitirAlHeredar(r, enlace))
                {
                    omitidos.Add(r + (enlace ? " (enlace: no se sigue)" : " (copia del juego: se rehace sola)"));
                    continue;
                }

                CopiarDatos(d, Path.Combine(destino, nombre), r, omitidos, ref ficheros, ref bytes);
            }

            foreach (var f in Directory.GetFiles(origen))
            {
                string nombre = Path.GetFileName(f);
                string r = rel.Length == 0 ? nombre : rel + "\\" + nombre;
                var info = new FileInfo(f);
                if (Logica.OmitirAlHeredar(r, (info.Attributes & FileAttributes.ReparsePoint) != 0))
                {
                    omitidos.Add(r + " (enlace: no se sigue)");
                    continue;
                }

                string a = Path.Combine(destino, nombre);
                if (File.Exists(a))
                {
                    omitidos.Add(r + " (ya estaba: no se pisa)");
                    continue;
                }

                try
                {
                    File.Copy(f, a, false);
                    ficheros++;
                    bytes += info.Length;
                }
                catch (Exception ex)
                {
                    if (!(ex is IOException || ex is UnauthorizedAccessException)) throw;
                    omitidos.Add(r + " (no se pudo leer: " + ex.Message + ")");
                }
            }
        }

        private static string DatosDe(string paquete)
        {
            return paquete == null ? null : Path.Combine(paquete, "app", "datos");
        }

        private string DestinosDichos()
        {
            string s = "";
            if (_op.DestinoRaiz != null) s += " con la copia de trabajo del juego en «" + _op.DestinoRaiz + "»";
            if (_op.DestinoUsuario != null) s += (s.Length > 0 ? " y" : " con") + " el perfil cooperativo en «" + _op.DestinoUsuario + "»";
            return s;
        }

        /// <summary>Los DDCoop-para-amigos-*.zip de la carpeta del lanzador, de mas nuevo a mas viejo.</summary>
        private List<PaqueteEnDisco> PaquetesJunto()
        {
            var lista = new List<PaqueteEnDisco>();
            try
            {
                foreach (var f in new DirectoryInfo(_junto).GetFiles(Logica.PrefijoDelPaquete + "*"))
                    if (Logica.EsPaquete(f.Name)) lista.Add(new PaqueteEnDisco(f.Name, f.LastWriteTimeUtc));
            }
            catch (Exception ex)
            {
                if (!(ex is IOException || ex is UnauthorizedAccessException)) throw;
            }

            return Logica.OrdenarPaquetes(lista);
        }

        /// <summary>Las carpetas de paquete ya instaladas en la carpeta de trabajo (con su marca, su instalador Y su App), de mas nueva a
        /// mas vieja. Las que tienen la marca pero les falta el instalador o la App van a <paramref name="incompletos"/> (por su nombre).</summary>
        private List<string> PaquetesPreparados(out List<string> incompletos)
        {
            incompletos = new List<string>();
            var lista = new List<PaqueteEnDisco>();
            if (!Directory.Exists(_carpeta)) return new List<string>();
            foreach (var d in new DirectoryInfo(_carpeta).GetDirectories(Logica.PrefijoDelPaquete + "*"))
            {
                if (d.Name.IndexOf(".a-medias-", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (!File.Exists(Path.Combine(d.FullName, NombreDeLaMarca))) continue;
                string paquete = BuscarPaquete(d.FullName);
                if (paquete == null || !File.Exists(AppDe(paquete)))
                {
                    incompletos.Add(d.Name);
                    continue;
                }

                lista.Add(new PaqueteEnDisco(d.Name + ".zip", d.LastWriteTimeUtc));
            }

            return Logica.OrdenarPaquetes(lista).Select(p => Path.Combine(_carpeta, Logica.CarpetaDelPaquete(p.Nombre))).ToList();
        }

        /// <summary>La carpeta del paquete (la que tiene app\DDCoop.Instalador.exe): la misma o su unica subcarpeta asi; o null.</summary>
        private static string BuscarPaquete(string carpeta)
        {
            if (carpeta == null || !Directory.Exists(carpeta)) return null;
            if (File.Exists(Path.Combine(carpeta, "app", "DDCoop.Instalador.exe"))) return carpeta;
            var con = Directory.GetDirectories(carpeta).Where(d => File.Exists(Path.Combine(d, "app", "DDCoop.Instalador.exe"))).ToList();
            return con.Count == 1 ? con[0] : null;
        }

        private static string AppDe(string paquete)
        {
            return paquete == null ? null : Path.Combine(paquete, "app", "DDCoop.App.exe");
        }

        /// <summary>ANTES de copiar nada: que el .zip se lee y que, descomprimido en «&lt;final&gt;.a-medias-&lt;hora&gt;», ninguna ruta pase
        /// del limite de Windows para este programa (.NET Framework: ficheros de menos de 260 letras y carpetas de menos de 248).
        /// Devuelve null si esta bien o la frase del problema (y su motivo: «ruta-larga» o «zip-danado»).</summary>
        private static string ProblemaDelZip(string zip, string final, out string motivo)
        {
            motivo = null;
            string temporal = final + ".a-medias-20261020-000000";   // el mismo largo que el de verdad
            try
            {
                using (var z = ZipFile.OpenRead(zip))
                {
                    string peor = temporal + "\\" + Path.GetFileName(zip);
                    foreach (var e in z.Entries)
                    {
                        string r = temporal + "\\" + e.FullName.Replace('/', '\\');
                        if (r.Length > peor.Length) peor = r;
                    }

                    int carpeta = peor.LastIndexOf('\\');
                    if (peor.Length >= 260 || carpeta >= 248)
                    {
                        motivo = "ruta-larga";
                        return "Descomprimir el paquete en «" + final + "» daría rutas de " + peor.Length + " letras, y en Windows este programa no puede " +
                               "pasar de 259 (la más larga sería «" + peor + "»).";
                    }
                }
            }
            catch (InvalidDataException ex)
            {
                motivo = "zip-danado";
                return "El paquete «" + Path.GetFileName(zip) + "» no se puede leer: está dañado o incompleto (" + ex.Message + ").";
            }

            return null;
        }

        /// <summary>Copia el .zip a una carpeta nueva «&lt;final&gt;.a-medias-&lt;hora&gt;», comprueba que la copia tiene la misma huella
        /// SHA-256 que el original, la descomprime ahi y solo entonces la renombra a «&lt;final&gt;». Devuelve la huella, o null si
        /// algo no salio (y lo dice). Lo que quede a medias no se borra.</summary>
        private string CopiarYDescomprimir(string nombreZip, string final)
        {
            string origen = Path.Combine(_junto, nombreZip);
            string temporal = final + ".a-medias-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            Directory.CreateDirectory(temporal);
            string copia = Path.Combine(temporal, nombreZip);
            _p.Decir("   Copiando el paquete a «" + _carpeta + "»…");
            File.Copy(origen, copia, false);
            string h1 = Sha256(origen);
            string h2 = Sha256(copia);
            _p.Anotar("# huella original=" + h1 + " copia=" + h2);
            if (!string.Equals(h1, h2, StringComparison.Ordinal))
            {
                _p.Decir("   La copia no ha salido igual que el original (huellas " + Logica.HuellaCorta(h1) + " y " + Logica.HuellaCorta(h2) + ").");
                Acabar(4, ResultadoDelPaso.Fallo);
                _p.Titular("La copia del paquete ha salido mal", Tono.Mal);
                _p.Indicar("Vuelve a hacer doble clic en " + Acceso + ": lo intenta otra vez en otra carpeta (no se borra nada). Si vuelve a pasar, el disco " +
                           "puede estar lleno o el paquete dañado: avísale a Steven.");
                _p.Terminar(1, "copia-distinta", false);
                return null;
            }

            _p.Decir("   Copiado y comprobado: la copia es idéntica al original (huella SHA-256 " + Logica.HuellaCorta(h1) + ").");
            _p.Decir("   Descomprimiendo…");
            int esperados;
            using (var z = ZipFile.OpenRead(copia))
            {
                esperados = z.Entries.Count(e => e.Name.Length > 0);
                z.ExtractToDirectory(temporal);   // .NET 4.8 se niega a escribir fuera de la carpeta y a pisar un fichero
            }

            int hay = Directory.GetFiles(temporal, "*", SearchOption.AllDirectories).Length - 1;   // menos la copia del .zip
            if (hay != esperados)
            {
                _p.Decir("   Descomprimidos " + hay + " ficheros de " + esperados + ".");
                Acabar(4, ResultadoDelPaso.Fallo);
                _p.Titular("No se ha podido descomprimir el paquete entero", Tono.Mal);
                _p.Indicar("Han salido " + hay + " ficheros de los " + esperados + " del paquete. Vuelve a hacer doble clic en " + Acceso +
                           " (no se borra nada). Si vuelve a pasar, avísale a Steven.");
                _p.Terminar(1, "descompresion-incompleta", false);
                return null;
            }

            Directory.Move(temporal, final);
            _p.Decir("   Descomprimido: " + hay + " ficheros en «" + final + "».");
            return h1;
        }

        private static string Sha256(string ruta)
        {
            using (var sha = new SHA256Cng())
            using (var f = File.OpenRead(ruta))
                return BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "");
        }

        /// <summary>Ejecuta app\DDCoop.Instalador.exe instalar (lo que hace el Instalar.bat del paquete) ensenando su salida; si sale
        /// con 0 deja la marca «instalado.txt»; si no, ensena sus lineas con «✗» y para.</summary>
        private bool Instalar(string paquete, string juego, string marca, string nombreZip, string huella)
        {
            string exe = Path.Combine(paquete, "app", "DDCoop.Instalador.exe");
            string argumentos = Logica.ArgumentosDelInstalador(paquete, juego, _op.DestinoRaiz, _op.DestinoUsuario);
            _p.Decir("   Instalando el cooperativo (prepara su copia de trabajo de tu juego, sin tocar el tuyo, y deja lista la App). Lo que dice el instalador:");
            _p.Anotar("# instalador " + Logica.Comillas(exe) + " " + argumentos);
            var salida = new StringBuilder();
            int codigo;
            var psi = new ProcessStartInfo(exe, argumentos);
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.WorkingDirectory = Path.Combine(paquete, "app");
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.StandardOutputEncoding = new UTF8Encoding(false);   // el instalador escribe en UTF-8
            psi.StandardErrorEncoding = new UTF8Encoding(false);
            using (var p = new Process())
            {
                p.StartInfo = psi;
                DataReceivedEventHandler linea = delegate(object s, DataReceivedEventArgs e)
                {
                    if (e.Data == null) return;
                    lock (salida) salida.AppendLine(e.Data);
                    _p.Decir(e.Data.Trim().Length == 0 ? "" : "      " + e.Data.TrimEnd());
                };
                p.OutputDataReceived += linea;
                p.ErrorDataReceived += linea;
                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                int minutos = 0;
                while (!p.WaitForExit(120000))   // sin plazo: nunca se fuerza su cierre; solo se avisa
                {
                    minutos += 2;
                    _p.Decir("   (El instalador sigue trabajando: " + minutos + " minutos. Si pasa de 10, haz una foto de esta ventana y mándasela a Steven.)");
                }

                p.WaitForExit();   // para que acaben de llegar sus ultimas lineas
                codigo = p.ExitCode;
            }

            _p.Anotar("# instalador codigo=" + codigo);
            if (codigo == 0)
            {
                // [29-nov-2026, ronda 4] Leve 3 de la ronda 3 del revisor: la marca deja constancia de si la huella se comprobo con su
                // «.sha256» («huella de referencia=<huella>» o «=no había»), para que los arranques siguientes («Ya está preparado…») no den
                // por comprobado un paquete que nunca se comprobo (Logica.HuellaInstalada). Se escribe aparte y se renombra: un corte a
                // medias no deja una marca a medias.
                string aMedias = marca + ".a-medias";
                File.WriteAllText(aMedias,
                    "Instalado por el lanzador del cooperativo el " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + "\r\n" +
                    "paquete=" + nombreZip + "\r\n" +
                    "sha256=" + huella + "\r\n" +
                    "huella de referencia=" + (_huellaComprobada != null && string.Equals(_huellaComprobada, huella, StringComparison.Ordinal) ? _huellaComprobada : "no había") + "\r\n" +
                    "carpeta=" + paquete + "\r\n" +
                    "app=" + AppDe(paquete) + "\r\n" +
                    "juego=" + juego + "\r\n" +
                    "raiz=" + (_op.DestinoRaiz ?? "(la del instalador)") + "\r\n" +
                    "usuario=" + (_op.DestinoUsuario ?? "(el del instalador)") + "\r\n" +
                    "usuario de Windows=" + Environment.UserName + "\r\n",
                    new UTF8Encoding(false));
                if (File.Exists(marca)) File.Replace(aMedias, marca, null);   // la de un intento anterior al que le faltaba la App
                else File.Move(aMedias, marca);
                _p.Decir("   Instalado. La próxima vez, " + Acceso + " del escritorio va directo a la App.");
                return true;
            }

            // [20-oct-2026] Antes se mezclaban los arreglos del instalador (Instalar.bat, volver a descomprimir) con «eso ya lo hace el
            // lanzador» y «haz una foto»: ordenes que se contradecian. Ahora: QUE falla (la primera frase de cada linea con aspa; la
            // linea entera sigue en la lista de arriba y en el registro) y UNA salida, mandarle a Steven el registro con su ruta exacta.
            List<string> aspas;
            lock (salida) aspas = Logica.LineasConAspa(salida.ToString());
            Acabar(4, ResultadoDelPaso.Fallo);
            _p.Titular("No se ha podido instalar el cooperativo", Tono.Mal);
            _p.Indicar((aspas.Count > 0
                           ? "Lo que falla, según el instalador:\r\n" + string.Join("\r\n", aspas.Select(a => "✗ " + Logica.Diagnostico(a)).ToArray())
                           : "El instalador ha terminado con un error (código " + codigo + ") sin decir qué falla; lo que dijo está en la lista de abajo.") +
                       "\r\n\r\nNo intentes arreglarlo a mano. " + MandaleElRegistro() + " Cuando te diga, vuelve a hacer doble clic en " + Acceso +
                       ": lo que ya está hecho no se repite.");
            _p.Boton("Abrir la carpeta del registro", _carpeta);
            _p.Terminar(1, "instalador codigo=" + codigo, false);
            return false;
        }

        // ---- 5. Abrir la App --------------------------------------------------------------------------------------------

        private void AbrirLaApp(string app)
        {
            _paso = 5;
            _p.Decir("");
            if (app == null || !File.Exists(app))
            {
                // [20-oct-2026] Antes CreateProcess fallaba y salia «Ha pasado algo que el lanzador no esperaba».
                _p.Decir("5. No encuentro la App del cooperativo («" + (app ?? "?") + "»).");
                Acabar(5, ResultadoDelPaso.Fallo);
                _p.Titular("Falta la App del cooperativo", Tono.Mal);
                _p.Indicar("La carpeta del cooperativo de este usuario está incompleta: le falta la App («" + (app ?? "?") + "»). No la borro. " + MandaleElRegistro());
                _p.Boton("Abrir la carpeta del registro", _carpeta);
                _p.Terminar(1, "sin-app", false);
                return;
            }

            // [20-oct-2026, defecto M] Una sola App por carpeta de datos: si ya esta abierta, se pone delante y no se abre otra.
            string datos = DatosDe(Path.GetDirectoryName(Path.GetDirectoryName(app)));
            if (AppAbierta.EstaAbierta(datos))
            {
                var abierta = AppAbierta.Esperar(datos, TimeSpan.FromSeconds(5));
                _p.Anotar("# app ya-abierta pid=" + (abierta == null ? 0 : abierta.Pid) + " ventana=0x" + (abierta == null ? "0" : abierta.Ventana.ToInt64().ToString("X", CultureInfo.InvariantCulture)) +
                          " datos=" + datos);
                if (_op.Comprobar)
                {
                    _p.Decir("5. La App del cooperativo ya está abierta: la pondría delante.");
                    Acabar(5, ResultadoDelPaso.Simulado);
                    _p.Titular("Comprobación terminada: la App ya está abierta", Tono.Bien);
                    _p.Indicar("La App del cooperativo ya está abierta en este usuario. No se ha tocado nada (modo comprobar).");
                    _p.Terminar(0, "comprobado-abierta", false);
                    return;
                }

                if (!_op.FueraDePantalla) AppAbierta.PonerDelante(abierta);
                AppAbierta.PedirQueSeVea(datos);
                _p.Decir("5. La App del cooperativo ya estaba abierta: " + (_op.FueraDePantalla ? "le he pedido que se vea (sin ponerla delante: --fuera-de-pantalla)." : "te la pongo delante.") +
                         " Esta ventana se cierra sola.");
                Acabar(5, ResultadoDelPaso.Comprobado);   // la vio abierta y se lo pidio
                _p.Titular("Listo: la App del cooperativo ya estaba abierta", Tono.Bien);
                _p.Terminar(0, "app-ya-abierta", true);
                return;
            }

            if (_op.Comprobar)
            {
                _p.Decir("5. Abriría la App del cooperativo («" + app + "»).");
                Acabar(5, ResultadoDelPaso.Simulado);
                _p.Titular("Comprobación terminada: todo listo", Tono.Bien);
                _p.Indicar("Ya está preparado en este usuario: con doble clic se abriría la App. No se ha abierto nada (modo comprobar).");
                _p.Terminar(0, "comprobado-abrir", false);
                return;
            }

            _p.Decir("5. Abriendo la App del cooperativo…");
            _p.Titular("Abriendo la App del cooperativo…", Tono.Normal);
            IntPtr proceso;
            int pid = Nativo.Arrancar(app, _op.FueraDePantalla ? "--fuera-de-pantalla" : "", Path.GetDirectoryName(app), _op.FueraDePantalla, out proceso);
            _p.Anotar("# app pid=" + pid + " exe=" + app + (_op.FueraDePantalla ? " --fuera-de-pantalla" : ""));
            try
            {
                var reloj = Stopwatch.StartNew();
                while (reloj.Elapsed < TimeSpan.FromSeconds(60))
                {
                    if (Nativo.WaitForSingleObject(proceso, 0) == 0)
                    {
                        uint c;
                        Nativo.GetExitCodeProcess(proceso, out c);
                        if (c == Logica.CodigoAppYaAbierta)
                        {
                            // Otra App con estos datos se abrio a la vez (p. ej. con «Abrir el cooperativo.bat»): esta la puso delante y se cerro.
                            _p.Decir("   Ya había otra App del cooperativo abierta con tus datos: se ha puesto delante. Esta ventana se cierra sola.");
                            Acabar(5, ResultadoDelPaso.Comprobado);
                            _p.Titular("Listo: la App del cooperativo ya estaba abierta", Tono.Bien);
                            _p.Terminar(0, "app-ya-abierta", true);
                            return;
                        }

                        _p.Decir("   Se ha cerrado nada más abrirse (código " + c + ").");
                        Acabar(5, ResultadoDelPaso.Fallo);
                        _p.Titular("La App del cooperativo no se ha abierto", Tono.Mal);
                        _p.Indicar("La App se ha cerrado nada más abrirse (código " + c + "). Su registro está en «" +
                                   Path.Combine(Path.GetDirectoryName(app), "datos", "diagnostico", "app.log") +
                                   "». Haz una foto de esta ventana y mándasela a Steven.");
                        _p.Terminar(1, "app-cerrada codigo=" + c, false);
                        return;
                    }

                    if (Nativo.VentanaVisibleDe(pid) != IntPtr.Zero)
                    {
                        _p.Anotar("# app ventana en " + reloj.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " s");
                        _p.Decir("   Abierta. Esta ventana se cierra sola.");
                        Acabar(5, ResultadoDelPaso.Comprobado);   // su ventana se ve
                        _p.Titular("Listo: la App del cooperativo está abierta", Tono.Bien);
                        _p.Terminar(0, "app-abierta", true);
                        return;
                    }

                    Thread.Sleep(200);
                }

                _p.Decir("   Sigue abriéndose (tarda más de lo normal). Esta ventana se cierra sola; si la App no aparece, haz una foto de esta ventana y mándasela a Steven.");
                Acabar(5, ResultadoDelPaso.NoSeSabe);   // no se vio su ventana: no se sabe si se abrio
                _p.Titular("La App del cooperativo se está abriendo…", Tono.Normal);
                _p.Terminar(0, "app-lenta", true);
            }
            finally
            {
                Nativo.CloseHandle(proceso);
            }
        }
    }
}
