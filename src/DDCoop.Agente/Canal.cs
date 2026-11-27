using System.Globalization;
using System.IO.Pipes;
using System.Text;

namespace DDCoop.Agente;

/// <summary>
/// Canal de ordenes del agente: una tuberia con nombre en la que ATIENDE (un cliente cada vez; el lanzador o el
/// demonio). Protocolo de texto, una orden por linea y una respuesta por linea ("ok ..." o "error ..."):
///   ping                              -> ok pong &lt;pid&gt;
///   estado                            -> ok gancho=1 hilo=N llamadas=N trabajos=N fallos=N base=HEX
///   leer HEX N                        -> ok &lt;bytes en hex&gt;         (N &lt;= 4096; comprueba que la memoria es legible)
///   escribir HEX &lt;bytes en hex&gt;       -> ok N                      (solo datos; se hace en el hilo principal)
///   principal                         -> ok hilo=N                 (ejecuta un trabajo vacio en el hilo principal)
///   sdl &lt;56 bytes en hex&gt;             -> ok 1                      (mete un evento de SDL PROPIO: pasa la porteria)
///   secuencia MS:HEX MS:HEX ...       -> ok pendientes=N           (eventos propios; cada uno MS ms despues de que ENTRE
///                                                                    el anterior; los mete el hilo principal)
///   bloquear 0|1                      -> ok bloqueada=N            (porteria: anula la entrada del jugador)
///   entrada                           -> ok bloqueada=N propios=N del_jugador=N anulados=N pendientes=N sin_leer=N
///   vistos                            -> ok &lt;eventos del jugador separados por espacio&gt;  (y vacia la lista)
///   foco                              -> ok foco=-1|0|1 ganados=N perdidos=N propios=N retenidos=N fijo=0|1
///   foco dar                          -> (igual)                   (mete "raton dentro" + "ventana con foco" propios)
///   foco fijo 0|1                     -> (igual)                   (1: anula las perdidas de foco que no meta el agente)
///   azar                              -> ok rules=N presentacion=N battle=- ...   (estado de cada generador situado;
///                                                                    "-" = su objeto no existe ahora)
///   azar N                            -> ok anterior=M rules=N     (SELLA Rules con N, desde el hilo principal)
///   azar sellar NOMBRE=N NOMBRE=N ... -> ok NOMBRE=anterior ...    (sella VARIOS en la misma pasada del hilo principal)
///   azar rva [NOMBRE] SITIO           -> ok NOMBRE=SITIO           (donde esta un generador en este build: "HEX", o
///                                                                    "HEX+HEX" = puntero + desplazamiento; sin NOMBRE es
///                                                                    Rules. Tambien `rules=HEX;azar_NOMBRE=SITIO` al iniciar)
///   parche RVA ANTES DESPUES          -> ok aplicado|ya            (cambia bytes de CODIGO del juego en el hilo principal;
///                                                                    solo si lo que hay es ANTES; para deshacer, al reves)
///   mapa [NOMBRE=HEX ...]             -> ok NOMBRE=HEX ...         ([E3b] fija entradas del mapa de memoria y lo devuelve entero;
///                                                                    tambien `mapa_NOMBRE=HEX` al iniciar. Claves: ver Combate.cs)
///   combate                           -> ok raid=0|1 app=N arena=N [estado=N ronda=N indice=N turnos=N actor=h:ID|m:GUID|-
///                                           directo=... mascara=HEX habilidad=ID|- objetivos=h:1,m:21|- orden=...]
///                                                                  ([E3b] lectura del combate EN MEMORIA, en el hilo principal:
///                                                                    estado bs_*, a quien le toca, habilidad elegida y objetivos)
///   porteria [libre|retenida|captura HEROE|mazmorra] -> ok modo=... heroe=N bloqueada=N zonas=N pasados=N retenidos=N capturas=N pendientes=N
///                                                                  ([E3b] PORTERIA POR ZONAS, lista blanca: ver Entradas.cs)
///   zonas NOMBRE=X0,Y0,X1,Y1 ...      -> ok zonas=N                ([E3b] sustituye las zonas de la porteria: hab1..hab4, pasar,
///                                                                    h1..h4, m1..m4; pixeles de la ventana)
///   captura                           -> ok n=N [c=zona:m1,x:761,y:400,heroe:3,estado:30,habilidad:incision,ranura:3,ronda:1,indice:0 ...]
///                                                                  ([E3b] confirmaciones del jugador RETENIDAS en modo captura; las vacia)
///   dormir MS                         -> ok ms=N                   (SOLO PRUEBAS: para el hilo principal MS ms, como una carga)
///   desinstalar                       -> ok                        (devuelve la IAT a su sitio; el agente sigue vivo)
/// Las direcciones son ABSOLUTAS, en hexadecimal sin prefijo. `base` es la de Darkest.exe (direccion = base + RVA).
/// </summary>
internal static unsafe class Canal
{
    public static void Arrancar(string nombre)
    {
        var hilo = new Thread(() => Servir(nombre)) { IsBackground = true, Name = "ddcoop-canal" };
        hilo.Start();
    }

    private static void Servir(string nombre)
    {
        while (true)
        {
            try
            {
                using var tuberia = new NamedPipeServerStream(nombre, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
                    PipeOptions.None, 65536, 65536);
                tuberia.WaitForConnection();
                using var lector = new StreamReader(tuberia, new UTF8Encoding(false), false, 4096, leaveOpen: true);
                using var escritor = new StreamWriter(tuberia, new UTF8Encoding(false), 4096, leaveOpen: true) { NewLine = "\n" };
                string? linea;
                while ((linea = lector.ReadLine()) != null)
                {
                    string respuesta;
                    try { respuesta = "ok " + Atender(linea.Trim()); }
                    catch (Exception e) { respuesta = "error " + e.GetType().Name + ": " + e.Message.Replace('\n', ' ').Replace('\r', ' '); }
                    escritor.WriteLine(respuesta);
                    escritor.Flush();
                }
            }
            catch (Exception e)
            {
                Registro.Apunta("canal: " + e.GetType().Name + ": " + e.Message);
                Thread.Sleep(200);
            }
        }
    }

    private static string Atender(string linea)
    {
        string[] p = linea.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (p.Length == 0) throw new ArgumentException("orden vacia");
        switch (p[0])
        {
            case "ping":
                return "pong " + Environment.ProcessId;
            case "estado":
                return $"gancho={(HiloPrincipal.Instalado ? 1 : 0)} hilo={HiloPrincipal.Hilo} llamadas={HiloPrincipal.Llamadas} " +
                       $"trabajos={HiloPrincipal.Trabajos} fallos={HiloPrincipal.Fallos} base={Nativo.GetModuleHandleW(null):X}";
            case "leer":
            {
                nint direccion = (nint)long.Parse(p[1], NumberStyles.HexNumber);
                int n = int.Parse(p[2], CultureInfo.InvariantCulture);
                if (n < 1 || n > 4096) throw new ArgumentException("n entre 1 y 4096");
                if (!Nativo.Legible(direccion, n)) throw new AccessViolationException("memoria no legible");
                return Convert.ToHexString(new ReadOnlySpan<byte>((void*)direccion, n));
            }
            case "escribir":
            {
                nint direccion = (nint)long.Parse(p[1], NumberStyles.HexNumber);
                byte[] datos = Convert.FromHexString(p[2]);
                if (datos.Length < 1 || datos.Length > 4096) throw new ArgumentException("entre 1 y 4096 bytes");
                return HiloPrincipal.Ejecutar(() =>
                {
                    if (!Nativo.Legible(direccion, datos.Length)) throw new AccessViolationException("memoria no accesible");
                    if (!Nativo.VirtualProtect(direccion, (nuint)datos.Length, Nativo.PaginaLecturaEscritura, out uint anterior))
                        throw new InvalidOperationException("no puedo cambiar la proteccion");
                    datos.CopyTo(new Span<byte>((void*)direccion, datos.Length));
                    Nativo.VirtualProtect(direccion, (nuint)datos.Length, anterior, out _);
                    return datos.Length;
                }).ToString(CultureInfo.InvariantCulture);
            }
            case "principal":
                return "hilo=" + HiloPrincipal.Ejecutar(Nativo.GetCurrentThreadId);
            case "sdl":                                   // sdl <112 digitos hex>: mete un evento PROPIO (pasa la porteria)
                return Entradas.Meter(Convert.FromHexString(p[1])).ToString(CultureInfo.InvariantCulture);
            case "secuencia":                             // secuencia ms:hex ms:hex ...: eventos PROPIOS con sus esperas
            {
                var pasos = new List<(int, byte[])>();
                for (int k = 1; k < p.Length; k++)
                {
                    int corte = p[k].IndexOf(':');
                    pasos.Add((int.Parse(p[k][..corte], CultureInfo.InvariantCulture), Convert.FromHexString(p[k][(corte + 1)..])));
                }
                return "pendientes=" + Entradas.Programar(pasos);
            }
            case "bloquear":                              // bloquear 0|1: cierra o abre la porteria para la entrada del jugador
                Entradas.Bloqueada = p[1] == "1";
                return "bloqueada=" + (Entradas.Bloqueada ? 1 : 0);
            case "entrada":                               // contadores de la porteria
                return $"bloqueada={(Entradas.Bloqueada ? 1 : 0)} propios={Entradas.Propios} del_jugador={Entradas.DelJugador} " +
                       $"anulados={Entradas.Anulados} pendientes={Entradas.Pendientes} sin_leer={Entradas.SinLeer}";
            case "vistos":                                // eventos de entrada del jugador desde la ultima vez (y los vacia)
                return string.Join(' ', Entradas.SacarVistos());
            case "foco":                                  // foco | foco dar | foco fijo 0|1
                if (p.Length == 2 && p[1] == "dar") Entradas.DarFoco();
                else if (p.Length == 3 && p[1] == "fijo") Entradas.FocoFijo = p[2] == "1";
                else if (p.Length != 1) throw new ArgumentException("foco | foco dar | foco fijo 0|1");
                return Entradas.Foco;
            case "azar":                                  // azar | azar N | azar rva [NOMBRE] SITIO | azar sellar n=N ...
                if (p.Length >= 3 && p[1] == "rva")
                {
                    string nombre = p.Length == 4 ? p[2] : "rules";
                    Azar.Situar(nombre, p[^1]);
                    return $"{nombre.ToLowerInvariant()}={Azar.SitioDe(nombre)}";
                }
                if (p.Length >= 3 && p[1] == "sellar")
                {
                    var semillas = new List<(string, uint)>();
                    for (int k = 2; k < p.Length; k++)
                    {
                        int corte = p[k].IndexOf('=');
                        if (corte < 1) throw new ArgumentException("azar sellar nombre=N nombre=N ...");
                        semillas.Add((p[k][..corte], uint.Parse(p[k][(corte + 1)..], CultureInfo.InvariantCulture)));
                    }
                    return string.Join(' ', Azar.Sellar(semillas).Select(a => $"{a.Nombre.ToLowerInvariant()}={a.Anterior}"));
                }
                if (p.Length == 2)                        // forma corta: sellar solo Rules
                {
                    uint semilla = uint.Parse(p[1], CultureInfo.InvariantCulture);
                    return $"anterior={Azar.Sellar(new[] { ("rules", semilla) })[0].Anterior} rules={semilla}";
                }
                if (p.Length != 1) throw new ArgumentException("azar | azar N | azar rva [NOMBRE] SITIO | azar sellar nombre=N ...");
                return string.Join(' ', Azar.Nombres.Select(n => $"{n}={Azar.Leer(n)?.ToString(CultureInfo.InvariantCulture) ?? "-"}"));
            case "parche":                                // parche RVA ANTES DESPUES: cambia bytes de CODIGO del juego
            {
                long rva = long.Parse(p[1], NumberStyles.HexNumber);
                byte[] antes = Convert.FromHexString(p[2]), despues = Convert.FromHexString(p[3]);
                if (antes.Length != despues.Length || antes.Length < 1 || antes.Length > 64)
                    throw new ArgumentException("ANTES y DESPUES, del mismo tamano, de 1 a 64 bytes");
                return HiloPrincipal.Ejecutar(() => Nativo.Parchear(rva, antes, despues));
            }
            case "mapa":                                  // [E3b] mapa [NOMBRE=HEX ...]: donde esta cada cosa en este build
                for (int k = 1; k < p.Length; k++)
                {
                    int corte = p[k].IndexOf('=');
                    if (corte < 1) throw new ArgumentException("mapa NOMBRE=HEX ...");
                    Mapa.Fijar(p[k][..corte], p[k][(corte + 1)..]);
                }

                return Mapa.Texto;
            case "combate":                               // [E3b] lectura del combate en memoria, desde el hilo principal
                return HiloPrincipal.Ejecutar(() => Combate.Leer().Texto());
            case "porteria":                              // [E3b] porteria [libre | retenida | captura HEROE]
                if (p.Length == 2 && p[1] == "libre") Entradas.FijarModo(Entradas.ModoLibre, 0);
                else if (p.Length == 2 && p[1] == "retenida") Entradas.FijarModo(Entradas.ModoRetenida, 0);
                else if (p.Length == 3 && p[1] == "captura") Entradas.FijarModo(Entradas.ModoCaptura, int.Parse(p[2], CultureInfo.InvariantCulture));
                else if (p.Length == 2 && p[1] == "mazmorra") Entradas.FijarModo(Entradas.ModoMazmorra, 0);   // [H4b] el lider fuera de combate
                else if (p.Length != 1) throw new ArgumentException("porteria | porteria libre | porteria retenida | porteria captura HEROE | porteria mazmorra");
                return Entradas.Porteria;
            case "zonas":                                 // [E3b] zonas NOMBRE=X0,Y0,X1,Y1 ...
            {
                var zonas = new List<(string, int, int, int, int)>();
                for (int k = 1; k < p.Length; k++)
                {
                    int corte = p[k].IndexOf('=');
                    string[] n = corte < 1 ? [] : p[k][(corte + 1)..].Split(',');
                    if (n.Length != 4) throw new ArgumentException("zonas NOMBRE=X0,Y0,X1,Y1 ...");
                    zonas.Add((p[k][..corte], int.Parse(n[0], CultureInfo.InvariantCulture), int.Parse(n[1], CultureInfo.InvariantCulture),
                        int.Parse(n[2], CultureInfo.InvariantCulture), int.Parse(n[3], CultureInfo.InvariantCulture)));
                }

                return "zonas=" + Entradas.FijarZonas(zonas);
            }
            case "captura":                               // [E3b] confirmaciones retenidas en modo captura (y las vacia)
            {
                string[] capturas = Entradas.SacarCapturas();
                return "n=" + capturas.Length + string.Concat(capturas.Select(c => " c=" + c));
            }
            case "dormir":                                // SOLO PRUEBAS: el hilo principal se para (como en una carga)
            {
                int ms = int.Parse(p[1], CultureInfo.InvariantCulture);
                if (ms < 1 || ms > 3000) throw new ArgumentException("ms entre 1 y 3000");
                HiloPrincipal.Encolar(() => Thread.Sleep(ms));
                return "ms=" + ms.ToString(CultureInfo.InvariantCulture);
            }
            case "desinstalar":
                return HiloPrincipal.Desinstalar() ? "" : throw new InvalidOperationException("no pude devolver la IAT");
            default:
                throw new ArgumentException("orden desconocida: " + p[0]);
        }
    }
}
