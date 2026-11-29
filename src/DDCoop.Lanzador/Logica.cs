// Lanzador de un clic del cooperativo de Darkest Dungeon: la LOGICA PURA (sin registro, sin disco, sin ventanas).
// C# 5 a proposito (lo compila el csc.exe que trae Windows, .NET Framework 4.8): nada de $"", ?., =>, nameof ni out var.
// Este fichero lo compila tambien el probador (herramientas\lanzador\Probador) para sus pruebas de logica y sus mutantes.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace DDCoop.Lanzador
{
    /// <summary>Lo que se le pide al lanzador por la linea de ordenes. Sin opciones = lo que hace el doble clic del amigo.</summary>
    public sealed class Opciones
    {
        /// <summary>Decide y lo dice, sin descomprimir, instalar ni abrir nada.</summary>
        public bool Comprobar;

        /// <summary>Su ventana fuera de la pantalla (sin foco ni barra de tareas) y la App con --fuera-de-pantalla (pruebas).</summary>
        public bool FueraDePantalla;

        public bool Ayuda;

        /// <summary>El valor de «Personal» que se usa en vez del del registro (para probar el paso 1); null = el registro.</summary>
        public string SimularDocumentos;

        /// <summary>La carpeta de .NET que se mira en vez de las de este PC (para probar el paso 2); null = las de este PC.</summary>
        public string SimularRuntime;

        /// <summary>La carpeta de Steam que se usa en vez de la del registro (para probar el paso 3); null = el registro.</summary>
        public string SimularSteam;

        /// <summary>Se pasa al instalador como --raiz (la copia de trabajo del juego); null = la de por defecto del instalador.</summary>
        public string DestinoRaiz;

        /// <summary>Se pasa al instalador como --usuario (el perfil cooperativo); null = el de por defecto del instalador.</summary>
        public string DestinoUsuario;

        /// <summary>Donde descomprime y deja su registro; null = %LOCALAPPDATA%\DDCoop.</summary>
        public string Carpeta;

        /// <summary>null si las opciones estan bien; si no, la frase que lo explica.</summary>
        public string Error;

        public const string Uso =
            "Uso: «Cooperativo Darkest Dungeon.exe» [--comprobar] [--fuera-de-pantalla] [--carpeta <carpeta>]\r\n" +
            "     [--destino-raiz <carpeta>] [--destino-usuario <carpeta>]\r\n" +
            "     [--simular-documentos <valor>] [--simular-runtime <carpeta de .NET>] [--simular-steam <carpeta de Steam>]\r\n" +
            "Sin opciones hace lo del doble clic: comprueba Documentos, el programa de Microsoft y el juego; la primera vez\r\n" +
            "descomprime e instala el paquete que hay junto a él; despues abre la App.";

        public static Opciones Leer(string[] args)
        {
            var o = new Opciones();
            for (int i = 0; i < args.Length; i++)
            {
                string a = (args[i] ?? "").Trim();
                string clave = a.ToLowerInvariant();
                if (clave == "--comprobar") { o.Comprobar = true; continue; }
                if (clave == "--fuera-de-pantalla") { o.FueraDePantalla = true; continue; }
                if (clave == "--ayuda" || clave == "-h" || clave == "/?" || clave == "--help") { o.Ayuda = true; continue; }
                bool conValor = clave == "--simular-documentos" || clave == "--simular-runtime" || clave == "--simular-steam" ||
                                clave == "--destino-raiz" || clave == "--destino-usuario" || clave == "--carpeta";
                if (!conValor)
                {
                    o.Error = "Opción desconocida: «" + a + "».";
                    return o;
                }

                if (i + 1 >= args.Length || args[i + 1] == null || args[i + 1].StartsWith("--", StringComparison.Ordinal) || args[i + 1].Trim().Length == 0)
                {
                    o.Error = "A la opción «" + a + "» le falta su valor.";
                    return o;
                }

                string valor = args[++i].Trim();
                switch (clave)
                {
                    case "--simular-documentos": o.SimularDocumentos = valor; break;
                    case "--simular-runtime": o.SimularRuntime = valor; break;
                    case "--simular-steam": o.SimularSteam = valor; break;
                    case "--destino-raiz": o.DestinoRaiz = valor; break;
                    case "--destino-usuario": o.DestinoUsuario = valor; break;
                    case "--carpeta": o.Carpeta = valor; break;
                }
            }

            return o;
        }
    }

    /// <summary>Lo que dice el manifiesto de Steam de un juego (appmanifest_&lt;id&gt;.acf).</summary>
    public enum EstadoDelJuego
    {
        /// <summary>«StateFlags» con el bit 4 (instalado entero).</summary>
        Instalado,

        /// <summary>«StateFlags» sin el bit 4: Steam lo esta descargando o lo dejo a medias.</summary>
        AMedias,

        /// <summary>No se pudo leer «StateFlags»: no se sabe (se trata como instalado y lo decide el instalador del paquete).</summary>
        Desconocido,
    }

    /// <summary>Un paquete DDCoop-para-amigos-*.zip encontrado junto al lanzador.</summary>
    public sealed class PaqueteEnDisco
    {
        public string Nombre;
        public DateTime ModificadoUtc;

        public PaqueteEnDisco(string nombre, DateTime modificadoUtc)
        {
            Nombre = nombre;
            ModificadoUtc = modificadoUtc;
        }
    }

    public static class Logica
    {
        public const string PrefijoDelPaquete = "DDCoop-para-amigos-";
        public const string IdDeDarkest = "262060";
        public const string PaginaDelRuntime = "https://dotnet.microsoft.com/es-es/download/dotnet/9.0";
        public const string InstalarEnSteam = "steam://install/262060";
        public const string OtrosUsuarios = "ms-settings:otherusers";
        public const string CarpetaDelJuego = "DarkestDungeon";
        public const string Aspa = "\u2717";   // «✗»: asi marca el instalador del paquete lo que falta

        /// <summary>La misma regla que Instalacion.ValorSigueAlPerfil (src\DDCoop.Juego\Instalacion.cs): el valor SIN EXPANDIR de
        /// «Personal» en HKCU\...\User Shell Folders tiene que empezar por %USERPROFILE%. Si no (OneDrive u otra carpeta fija), el
        /// juego guardaria en las partidas de siempre de este usuario.</summary>
        public static bool ValorSigueAlPerfil(string valor)
        {
            return valor != null && valor.TrimStart().StartsWith("%USERPROFILE%", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Las bibliotecas de un libraryfolders.vdf (formato nuevo con «"path"» y viejo con «"1" "D:\\Biblioteca"»).</summary>
        public static List<string> BibliotecasDeVdf(string texto)
        {
            var rutas = new List<string>();
            if (texto == null) return rutas;
            foreach (Match m in Regex.Matches(texto, "\"path\"\\s*\"([^\"]+)\"", RegexOptions.IgnoreCase))
                Anadir(rutas, m.Groups[1].Value.Replace("\\\\", "\\"));
            foreach (Match m in Regex.Matches(texto, "^\\s*\"\\d+\"\\s*\"([A-Za-z]:[^\"]+)\"\\s*$", RegexOptions.Multiline))
                Anadir(rutas, m.Groups[1].Value.Replace("\\\\", "\\"));
            return rutas;
        }

        /// <summary>Las bibliotecas donde buscar: la propia carpeta de Steam primero y luego las del .vdf, sin repetir.</summary>
        public static List<string> Bibliotecas(string steam, string textoVdf)
        {
            var rutas = new List<string>();
            Anadir(rutas, steam);
            foreach (var r in BibliotecasDeVdf(textoVdf)) Anadir(rutas, r);
            return rutas;
        }

        public static string Normalizar(string ruta)
        {
            if (ruta == null) return "";
            return ruta.Trim().Replace('/', '\\').TrimEnd('\\');
        }

        private static void Anadir(List<string> rutas, string ruta)
        {
            string n = Normalizar(ruta);
            if (n.Length == 0) return;
            foreach (var r in rutas)
                if (string.Equals(r, n, StringComparison.OrdinalIgnoreCase)) return;
            rutas.Add(n);
        }

        /// <summary>El valor de una clave de primer nivel de un .acf («"clave"		"valor"»), o null.</summary>
        public static string ValorDeAcf(string texto, string clave)
        {
            if (texto == null) return null;
            var m = Regex.Match(texto, "\"" + Regex.Escape(clave) + "\"\\s*\"([^\"]*)\"", RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value : null;
        }

        /// <summary>Instalado si «StateFlags» lleva el bit 4 (StateFullyInstalled de Steam); a medias si no; desconocido si no se lee.</summary>
        public static EstadoDelJuego EstadoDelManifiesto(string textoAcf)
        {
            string v = ValorDeAcf(textoAcf, "StateFlags");
            long banderas;
            if (v == null || !long.TryParse(v.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out banderas)) return EstadoDelJuego.Desconocido;
            return (banderas & 4) != 0 ? EstadoDelJuego.Instalado : EstadoDelJuego.AMedias;
        }

        /// <summary>¿Es un paquete del cooperativo por su nombre? «DDCoop-para-amigos-….zip».</summary>
        public static bool EsPaquete(string nombre)
        {
            return nombre != null && nombre.StartsWith(PrefijoDelPaquete, StringComparison.OrdinalIgnoreCase) &&
                   nombre.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) && nombre.Length > PrefijoDelPaquete.Length + 4;
        }

        /// <summary>La fecha del nombre (los 8 digitos de «DDCoop-para-amigos-20261020….zip») y, si la lleva pegada, su letra de
        /// version del mismo dia («…20261020b.zip» -> «20261020b»: crear-paquete.ps1 la pone cuando ya hay un paquete de esa fecha); o
        /// "" si no lleva fecha. Comparadas como texto, «20261020b» va despues de «20261020» y antes de «20261021».</summary>
        public static string ClaveDeFecha(string nombre)
        {
            if (!EsPaquete(nombre)) return "";
            var m = Regex.Match(nombre.Substring(PrefijoDelPaquete.Length), "^(\\d{8})([a-z](?![A-Za-z]))?");
            if (!m.Success) return "";
            DateTime d;
            return DateTime.TryParseExact(m.Groups[1].Value, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d) ? m.Groups[1].Value + m.Groups[2].Value : "";
        }

        /// <summary>«20 de octubre de 2026» para «DDCoop-para-amigos-20261020.zip» (y para «…20261020b.zip»); null si el nombre no
        /// lleva fecha.</summary>
        public static string FechaDelPaquete(string nombre)
        {
            string clave = ClaveDeFecha(nombre);
            if (clave.Length == 0) return null;
            var d = DateTime.ParseExact(clave.Substring(0, 8), "yyyyMMdd", CultureInfo.InvariantCulture);
            return d.ToString("d 'de' MMMM 'de' yyyy", new CultureInfo("es-ES"));
        }

        /// <summary>Los paquetes de mas nuevo a mas viejo: por la fecha de su nombre, despues por la fecha del fichero y despues por
        /// el nombre. Los que no son paquetes no salen.</summary>
        public static List<PaqueteEnDisco> OrdenarPaquetes(IEnumerable<PaqueteEnDisco> paquetes)
        {
            return paquetes.Where(p => p != null && EsPaquete(p.Nombre))
                .OrderByDescending(p => ClaveDeFecha(p.Nombre), StringComparer.Ordinal)
                .ThenByDescending(p => p.ModificadoUtc)
                .ThenByDescending(p => p.Nombre, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        /// <summary>El nombre de la carpeta de un paquete: el del .zip sin la extension.</summary>
        public static string CarpetaDelPaquete(string nombreZip)
        {
            return nombreZip.Substring(0, nombreZip.Length - 4);
        }

        /// <summary>La version 9.x mas alta de una lista de nombres de carpeta («9.0.21», «8.0.21», «10.0.0»…), o null.</summary>
        public static string VersionNueveMasAlta(IEnumerable<string> nombres)
        {
            string mejor = null;
            Version vMejor = null;
            foreach (var n in nombres)
            {
                if (n == null || !n.StartsWith("9.", StringComparison.Ordinal)) continue;
                Version v;
                if (!Version.TryParse(n.Split('-')[0], out v) || v.Major != 9) continue;
                if (vMejor == null || v > vMejor)
                {
                    vMejor = v;
                    mejor = n;
                }
            }

            return mejor;
        }

        /// <summary>La version 9.x mas alta de «Microsoft.WindowsDesktop.App» en la salida de «dotnet --list-runtimes», o null.</summary>
        public static string RuntimeDelListado(string salida)
        {
            if (salida == null) return null;
            var versiones = new List<string>();
            foreach (Match m in Regex.Matches(salida, "^\\s*Microsoft\\.WindowsDesktop\\.App\\s+(\\S+)", RegexOptions.Multiline))
                versiones.Add(m.Groups[1].Value);
            return VersionNueveMasAlta(versiones);
        }

        /// <summary>Las lineas que llevan «✗» (lo que dice el instalador que falta), sin espacios delante.</summary>
        public static List<string> LineasConAspa(string salida)
        {
            var lineas = new List<string>();
            if (salida == null) return lineas;
            foreach (var l in salida.Replace("\r\n", "\n").Split('\n'))
                if (l.IndexOf(Aspa, StringComparison.Ordinal) >= 0) lineas.Add(l.Trim());
            return lineas;
        }

        /// <summary>Un argumento para la linea de ordenes de Windows (las reglas de CommandLineToArgvW: comillas si hace falta y
        /// las barras delante de una comilla o del final, dobladas).</summary>
        public static string Comillas(string arg)
        {
            if (arg == null) arg = "";
            if (arg.Length > 0 && arg.IndexOfAny(new[] { ' ', '\t', '"' }) < 0) return arg;
            var s = new StringBuilder("\"");
            int barras = 0;
            foreach (char c in arg)
            {
                if (c == '\\')
                {
                    barras++;
                    continue;
                }

                if (c == '"')
                {
                    s.Append('\\', barras * 2 + 1);
                    s.Append('"');
                    barras = 0;
                    continue;
                }

                s.Append('\\', barras);
                barras = 0;
                s.Append(c);
            }

            s.Append('\\', barras * 2);
            s.Append('"');
            return s.ToString();
        }

        /// <summary>Los argumentos del instalador del paquete: «instalar --paquete … --juego … --sin-escritorio --desde-el-lanzador
        /// [--raiz …] [--usuario …]». Sin escritorio porque el acceso «Cooperativo Darkest Dungeon» ya esta en el escritorio publico;
        /// --desde-el-lanzador para que sus frases no manden hacer nada con Instalar.bat (un instalador de antes la ignora).</summary>
        public static string ArgumentosDelInstalador(string paquete, string juego, string raiz, string usuario)
        {
            var s = new StringBuilder("instalar --paquete ").Append(Comillas(paquete));
            if (!string.IsNullOrEmpty(juego)) s.Append(" --juego ").Append(Comillas(juego));
            s.Append(" --sin-escritorio");
            s.Append(" --desde-el-lanzador");
            if (!string.IsNullOrEmpty(raiz)) s.Append(" --raiz ").Append(Comillas(raiz));
            if (!string.IsNullOrEmpty(usuario)) s.Append(" --usuario ").Append(Comillas(usuario));
            return s.ToString();
        }

        /// <summary>Los 8 primeros y los 4 ultimos caracteres de una huella SHA-256 («A84CC753…D437»), para leerla en voz alta.</summary>
        public static string HuellaCorta(string hex)
        {
            if (hex == null || hex.Length < 12) return hex ?? "";
            return hex.Substring(0, 8) + "\u2026" + hex.Substring(hex.Length - 4);
        }

        // ---- [20-oct-2026, entrega con logo] lo nuevo tras la revision del lanzador ------------------------------------------

        /// <summary>La huella de referencia de un \u00ab&lt;paquete&gt;.zip.sha256\u00bb (lo deja crear-paquete.ps1 junto al .zip, como sha256sum:
        /// \u00abHEX  nombre.zip\u00bb): los 64 caracteres hexadecimales del principio, en mayusculas; null si no empieza asi.</summary>
        public static string HuellaDeReferencia(string texto)
        {
            if (texto == null) return null;
            var m = Regex.Match(texto.TrimStart('\ufeff', ' ', '\t', '\r', '\n'), "^([0-9A-Fa-f]{64})(?![0-9A-Za-z])");
            return m.Success ? m.Groups[1].Value.ToUpperInvariant() : null;
        }

        /// <summary>[29-nov-2026, ronda 4] Lo que dice un «instalado.txt» (lo escribe Trabajo.Instalar) de la huella del paquete instalado:
        /// la de su linea «sha256=» (o null) y si al instalarlo se comprobo con su «.sha256» (la linea «huella de referencia=» con ESA misma
        /// huella). «huella de referencia=no había», una instalacion de una entrega anterior (sin esa linea) o una linea cortada a medias
        /// (un corte al escribir) no cuentan como comprobada.</summary>
        public static string HuellaInstalada(string marca, out bool comprobadaAlInstalar)
        {
            comprobadaAlInstalar = false;
            if (marca == null) return null;
            string instalada = null, referencia = null;
            foreach (var l in marca.Replace("\r\n", "\n").Split('\n'))
            {
                if (l.StartsWith("sha256=", StringComparison.Ordinal)) instalada = HuellaEntera(l.Substring(7));
                else if (l.StartsWith("huella de referencia=", StringComparison.Ordinal)) referencia = HuellaEntera(l.Substring(21));
            }

            comprobadaAlInstalar = instalada != null && referencia == instalada;
            return instalada;
        }

        private static string HuellaEntera(string s)
        {
            s = s.Trim();
            return Regex.IsMatch(s, "^[0-9A-Fa-f]{64}$") ? s.ToUpperInvariant() : null;
        }

        /// <summary>Lo que falla segun una linea del instalador con la aspa: su PRIMERA frase (hasta el primer punto seguido de espacio
        /// que no este entre comillas angulares), sin la aspa. El resto de la linea son arreglos para quien usa Instalar.bat a mano; con
        /// el lanzador lo que hay que hacer es mandarle el registro a Steven, y la linea entera sigue en la lista de pasos y en el registro.</summary>
        public static string Diagnostico(string lineaConAspa)
        {
            if (lineaConAspa == null) return "";
            string l = lineaConAspa.Trim();
            if (l.StartsWith(Aspa, StringComparison.Ordinal)) l = l.Substring(Aspa.Length).Trim();
            int dentro = 0;
            for (int k = 0; k < l.Length; k++)
            {
                char c = l[k];
                if (c == '\u00ab') dentro++;
                else if (c == '\u00bb' && dentro > 0) dentro--;
                else if (c == '.' && dentro == 0 && k + 1 < l.Length && l[k + 1] == ' ') return l.Substring(0, k + 1);
            }

            return l;
        }

        /// <summary>Codigo de salida de una App que encuentra otra abierta con sus mismos datos, la pone delante y se cierra
        /// (InstanciaUnica.CodigoYaAbierta de src\DDCoop.App.Logica).</summary>
        public const int CodigoAppYaAbierta = 3;

        /// <summary>La carpeta de datos tal como la normaliza la App para su cerrojo (InstanciaUnica.Normalizar): ruta completa, sin la
        /// barra del final (salvo en la raiz de un disco) y en mayusculas.</summary>
        public static string NormalizarCarpeta(string carpeta)
        {
            string c = System.IO.Path.GetFullPath(carpeta);
            string raiz = System.IO.Path.GetPathRoot(c) ?? "";
            if (c.Length > raiz.Length && (c.EndsWith("\\", StringComparison.Ordinal) || c.EndsWith("/", StringComparison.Ordinal))) c = c.Substring(0, c.Length - 1);
            return c.ToUpperInvariant();
        }

        /// <summary>La clave de una carpeta de datos de la App: SHA-256 (hex en mayusculas) del UTF-8 de <see cref="NormalizarCarpeta"/>.
        /// La misma que InstanciaUnica.Clave: lo fijan una prueba aqui y otra alli con la misma ruta y la misma clave.</summary>
        public static string ClaveDeLaApp(string carpetaDeDatos)
        {
            using (var sha = new System.Security.Cryptography.SHA256Managed())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(NormalizarCarpeta(carpetaDeDatos)))).Replace("-", "");
        }

        /// <summary>El cerrojo que tiene tomado la App abierta con esos datos (InstanciaUnica.NombreDelCerrojo).</summary>
        public static string CerrojoDeLaApp(string carpetaDeDatos)
        {
            return "Local\\DDCoop.App." + ClaveDeLaApp(carpetaDeDatos);
        }

        /// <summary>La ficha (memoria compartida) donde la App abierta apunta su pid y su ventana (InstanciaUnica.NombreDeLaFicha).</summary>
        public static string FichaDeLaApp(string carpetaDeDatos)
        {
            return CerrojoDeLaApp(carpetaDeDatos) + ".Ficha";
        }

        /// <summary>El aviso con el que se le pide a la App abierta que se vea (InstanciaUnica.NombreDelAviso).</summary>
        public static string AvisoDeLaApp(string carpetaDeDatos)
        {
            return CerrojoDeLaApp(carpetaDeDatos) + ".Delante";
        }

        /// <summary>Al heredar \u00abapp\datos\u00bb de la version anterior: \u00bfse salta esta entrada (ruta relativa a \u00abapp\datos\u00bb)? Si los enlaces
        /// (nunca se siguen ni se copian: una copia de trabajo del juego esta hecha de enlaces al juego) y \u00abjuego\raiz-espejo\u00bb, la copia
        /// de trabajo del juego que la App se hace dentro de sus datos si no se le dio otra (se rehace sola desde el juego). Lo demas
        /// (app.json con el nombre y el ultimo anfitrion, la identidad y la partida del demonio, registros) se copia.</summary>
        public static bool OmitirAlHeredar(string rutaRelativa, bool esEnlace)
        {
            if (esEnlace) return true;
            string r = (rutaRelativa ?? "").Replace('/', '\\').Trim('\\');
            return string.Equals(r, "juego\\raiz-espejo", StringComparison.OrdinalIgnoreCase) ||
                   r.StartsWith("juego\\raiz-espejo\\", StringComparison.OrdinalIgnoreCase);
        }
    }
}
