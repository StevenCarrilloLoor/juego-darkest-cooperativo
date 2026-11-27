using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using DDCoop.Juego;
using DDCoop.Nucleo.Dobles;

namespace DDCoop.Demonio;

/// <summary>
/// Punto de entrada del demonio del cooperativo. Clase con nombre (y no instrucciones sueltas) para poder
/// llamarla desde las pruebas. Ordenes: <c>anfitrion</c>, <c>unirse</c>, <c>version</c>, <c>catalogo</c>, <c>ayuda</c>.
///
/// CONSOLA DE UN DEMONIO EN MARCHA (docs\DISENO-DEMONIO.md, seccion «El ejecutable»):
///  - por la SALIDA, una linea por suceso que le importa a quien lo maneja (una persona, un guion, la App):
///    <c>EVT CODIGO clave=valor ...</c>. Codigos estables; los valores no llevan espacios salvo el ultimo, entre
///    comillas. El detalle fino va al registro de diagnostico (<c>--registro</c>);
///  - por la ENTRADA, ordenes de una linea: <c>estado</c>, <c>publicar</c>, <c>paridad</c>, <c>salir</c>. El fin de
///    la entrada tambien es salir: el demonio SIEMPRE termina solo y de forma ordenada (ADIOS a los demas).
/// Codigos de salida: 0 bien, 1 uso incorrecto, 2 fallo al arrancar.
///
/// [E2] CON JUEGO (opciones <c>--juego-*</c>): el demonio LANZA el juego antes de abrir la sesion
/// (<see cref="JuegoReal"/> sobre <see cref="LanzadorCooperativo"/>), lo maneja mientras vive y lo CIERRA con
/// WM_CLOSE al terminar (nunca lo mata). Ordenes de juego por la entrada, para llevarlo a una situacion sin que
/// nadie pulse nada (laboratorio, pruebas de punta a punta y, mas adelante, la App): <c>entrar</c>, <c>menu</c>,
/// <c>sala dx dy</c>, <c>accion</c>, <c>azar</c>, <c>juego</c>, <c>actores</c>. [E3b] Y para la expedicion sobre el juego real:
/// <c>combate</c> (lo que dice la MEMORIA: estado, a quien le toca, habilidad elegida), <c>habilidades</c> (las equipadas
/// de cada heroe por ranura, de la partida), <c>porteria</c> (estado de la porteria por zonas), <c>punto</c> (donde esta
/// parado el juego) y, SOLO PRUEBAS, <c>fallo derivar &lt;generador&gt; | fallo tragar</c> (la siguiente accion sale mal).
/// Lineas: COMBATE, HABILIDADES, PORTERIA, PUNTO, FALLO_PROVOCADO, CAPTURA_NO_INTERPRETADA. [Paquete] Y SOLAS, en cada
/// punto de la expedicion en que cambian (para que la App cuente en llano): GRUPO (orden del grupo; en combate, el del
/// combate), ENEMIGOS (<c>lista="25:skeleton_defender_A:1;..."</c>) y SALAS (<c>aqui=rooC salas="rooF:7,0;..."</c>).
///
/// [E3a] LA EXPEDICION COOPERATIVA (docs\DISENO-EXPEDICION.md): ordenes <c>reparto J1=1,2 J2=7,8</c> y
/// <c>expedicion [abrir|cerrar|reanudar|estado]</c> (solo el anfitrion) e <c>intento &lt;heroe&gt; pasar | mover &lt;rango&gt; |
/// habilidad &lt;ranura&gt; &lt;id&gt; &lt;guid&gt;[@rango]</c> (cualquiera: propone una accion sin pasar por la captura del juego; la
/// valida el anfitrion). Lineas: EXPEDICION, SINCRONIZANDO, REANUDADA, TURNO, INTENTO, INTENTO_RECHAZADO, COMMIT,
/// ACCION_APLICADA / ACCION_NO_APLICADA, BARRERA_MIA, BARRERAS_IGUALES, DESINCRONIZACION, REPARACION,
/// JUGADOR_EN_PAUSA, COMBATE_TERMINADO, EXPEDICION_DETENIDA. Con <c>--juego-doble</c> (SOLO PRUEBAS) el juego es un
/// <c>JuegoDoble</c> determinista y se maneja con <c>doble mazmorra | combate [n] | jugar | fallo ... | derivar ... |
/// pausa ... | estado</c>.
/// </summary>
internal static class Programa
{
    public static int Main(string[] args)
    {
        // La consola del demonio es un protocolo para programas: UTF-8 en los dos sentidos (y sin marca de orden de
        // bytes), sea cual sea la pagina de codigos de la maquina. Si no hay consola que configurar, se sigue igual.
        try
        {
            Console.InputEncoding = new System.Text.UTF8Encoding(false);
            Console.OutputEncoding = new System.Text.UTF8Encoding(false);
        }
        catch (Exception ex) when (ex is IOException or System.Security.SecurityException)
        {
        }

        return Ejecutar(args, Console.Out, Console.Error, Console.In);
    }

    internal static int Ejecutar(string[] args, TextWriter salida, TextWriter errores, TextReader? entrada = null)
    {
        var orden = args.Length == 0 ? "ayuda" : args[0].TrimStart('-').ToLowerInvariant();
        switch (orden)
        {
            case "version":
                salida.WriteLine($"ddcoop-demonio {Version()} (proto {ConstantesProtocolo.Proto})");
                return 0;

            case "catalogo":
                EscribirCatalogo(salida);
                return 0;

            case "ayuda":
            case "h":
            case "?":
                EscribirAyuda(salida);
                return 0;

            case "anfitrion":
                return Correr(ModoDeArranque.Crear, args[1..], salida, errores, entrada ?? TextReader.Null);

            case "unirse":
                return Correr(ModoDeArranque.Unirse, args[1..], salida, errores, entrada ?? TextReader.Null);

            default:
                errores.WriteLine($"ddcoop-demonio: orden desconocida '{args[0]}'.");
                EscribirAyuda(errores);
                return 1;
        }
    }

    private static string Version() =>
        typeof(Programa).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";

    private static void EscribirAyuda(TextWriter w)
    {
        w.WriteLine("ddcoop-demonio — demonio del cooperativo de campana de Darkest Dungeon 1");
        w.WriteLine("  anfitrion <opciones>  crea la partida: escucha y es el Guardian");
        w.WriteLine("  unirse <opciones>     se une a la partida de un anfitrion (--semilla ip:puerto)");
        w.WriteLine("  version               version del demonio y del protocolo");
        w.WriteLine("  catalogo              lista de mensajes del protocolo (tipo, canal, schemaVer)");
        w.WriteLine("Opciones de anfitrion y unirse:");
        w.WriteLine(LectorDeConfiguracion.Ayuda);
        w.WriteLine("Con el demonio en marcha, por la entrada: estado | publicar | paridad | salir (o cerrar la entrada).");
        w.WriteLine("Con juego (--juego-raiz), ademas: entrar | menu | sala <dx> <dy> | accion | azar | juego | actores |");
        w.WriteLine("  combate | habilidades | heroes | porteria | punto | fallo derivar <generador> | fallo tragar (el ultimo, solo pruebas).");
        w.WriteLine("Expedicion cooperativa: reparto J1=1,2 J2=7,8 | expedicion [abrir|cerrar|reanudar|estado] |");
        w.WriteLine("  intento <heroe> pasar | intento <heroe> mover <rango> | intento <heroe> habilidad <ranura> <id> <guid>[@rango]");
        w.WriteLine("  (objetivo: <guid> o M<guid> = monstruo; H<id> = heroe, para curas y apoyos).");
        w.WriteLine("Con --juego-doble (solo pruebas): doble mazmorra | combate [n] | jugar | fallo perder|noaplicar|mal |");
        w.WriteLine("  derivar <generador> [tras-sellar] | deriva-guid <n> | pausa si|no [carga|asercion|sinresponder] [segundos] | estado.");
    }

    /// <summary>El catalogo completo, una linea por mensaje, ordenado por tipo. Sirve de comprobacion rapida de
    /// que dos binarios hablan lo mismo.</summary>
    internal static void EscribirCatalogo(TextWriter w)
    {
        foreach (var d in RegistroDeMensajes.Predeterminado.Descriptores.OrderBy(d => (ushort)d.Tipo))
            w.WriteLine($"0x{(ushort)d.Tipo:X4}  canal {(byte)d.Canal}  v{d.Version}  {d.Nombre,-20} {d.Tipo}");
    }

    // -----------------------------------------------------------------------------------------------------
    // Un demonio en marcha
    // -----------------------------------------------------------------------------------------------------

    private static int Correr(ModoDeArranque modo, string[] argumentos, TextWriter salida, TextWriter errores, TextReader entrada)
    {
        ConfiguracionDemonio configuracion;
        OpcionesDeEjecucion opciones;
        try
        {
            (configuracion, opciones) = LectorDeConfiguracion.Leer(modo, argumentos);
        }
        catch (FormatException ex)
        {
            errores.WriteLine("ddcoop-demonio: " + ex.Message);
            return 1;
        }

        var candado = new object();
        void Evt(string codigo, string resto = "")
        {
            lock (candado)
            {
                salida.WriteLine(resto.Length > 0 ? $"EVT {codigo} {resto}" : $"EVT {codigo}");
                salida.Flush();
            }
        }

        using var registro = new RegistroDeFichero(opciones.RutaDelRegistro, opciones.Nivel, eco: errores);

        // [E2] LA COSTURA: con las opciones del juego, la implementacion real de IJuego. Construirla no lanza nada.
        using var juego = opciones.Juego is { } lanzamiento
            ? new JuegoReal(registro, configuracion.Tiempos, progreso => LanzadorCooperativo.Lanzar(lanzamiento, progreso))
            : null;
        // [E3a, SOLO PRUEBAS] --juego-doble: un juego de mentira determinista (Dobles.JuegoDoble), ya «conectado».
        var perfilDelDoble = configuracion.Contenido?.CarpetaPerfil ?? "";
        JuegoDoble? doble = null;
        if (opciones.JuegoDoble is not null)
        {
            doble = new JuegoDoble();
            doble.Poner(PantallaJuego.Menu, perfilDelDoble);
        }

        using var demonio = new ComposicionDelDemonio(configuracion, registro: registro, juego: (IJuego?)juego ?? doble);
        juego?.Enlazar(demonio.Bucle);
        NarrarLaExpedicion(demonio, Evt);
        var sesion = demonio.Sesion;
        sesion.Observar(new Narrador(Evt, sesion));
        // [E2] Donde estan LOS DEMAS (lo propio ya sale por JUEGO): asi el anfitrion ve «Cargando» en el que recibe la partida.
        sesion.Presencia.AlCambiar += f =>
        {
            if (f.Jugador != sesion.Yo) Evt("PRESENCIA", $"jugador={f.Jugador} conectado={(f.Conectado ? "si" : "no")} donde={f.Estado}");
        };
        demonio.Partida.AlPublicar += p =>
        {
            Evt("PERFIL_PUBLICADO", $"version={p.Version} blob={p.Blob.Sha256.AHex()} bytes={p.Tam} ficheros={p.NumFicheros}");
            if (!p.Azar.EsVacio) Evt("PERFIL_AZAR", $"version={p.Version} {Azar(p.Azar)}");
        };
        demonio.Partida.AlPublicarPorAdmision += (jugador, r) =>
        {
            if (!r.Ok) Evt("PERFIL_NO_PUBLICADO", $"por=alta jugador={jugador} detalle=\"{EnUnaLinea(r.Detalle)}\"");
            else if (r.SinCambios) Evt("PERFIL_SIN_CAMBIOS", $"version={r.Perfil!.Version} blob={r.Perfil.Blob.Sha256.AHex()}");
        };
        demonio.Partida.AlEmpezarAInstalar += p =>
            Evt("PERFIL_CARGANDO", $"version={p.Version} blob={p.Blob.Sha256.AHex()} plazo={configuracion.Tiempos.PlazoDeCarga.TotalSeconds:0}");
        demonio.Partida.AlInstalar += (p, ok, detalle) =>
            Evt(ok ? "PERFIL_INSTALADO" : "PERFIL_NO_INSTALADO",
                $"version={p.Version} blob={p.Blob.Sha256.AHex()} bytes={p.Tam} ficheros={p.NumFicheros} carpeta=\"{demonio.Partida.CarpetaPerfil}\" detalle=\"{EnUnaLinea(detalle)}\"");
        demonio.Partida.AlConfirmar += (jugador, version, blob, ok, detalle) =>
            Evt(ok ? "PERFIL_CONFIRMADO" : "PERFIL_RECHAZADO", $"jugador={jugador} version={version} blob={blob.Sha256.AHex()} detalle=\"{EnUnaLinea(detalle)}\"");
        demonio.Partida.AlEsperarCargas += (version, quienes, plazo) =>
            Evt("BARRERA", $"version={version} esperando={string.Join(',', quienes)} plazo={plazo.TotalSeconds:0}");
        demonio.Partida.AlSoltarBarrera += (version, motivo) => Evt("BARRERA_FIN", $"version={version} motivo=\"{EnUnaLinea(motivo)}\"");
        demonio.Blobs.AlEntregar += (blob, par) => Evt("BLOB_ENTREGADO", $"a={par} blob={blob.Sha256.AHex()}");
        demonio.Blobs.AlCompletar += (blob, par) => Evt("BLOB_RECIBIDO", $"de={par} blob={blob.Sha256.AHex()}");
        demonio.Blobs.AlFallar += (blob, par, resultado, detalle) =>
            Evt("BLOB_FALLIDO", $"con={par} blob={blob.Sha256.AHex()} resultado={resultado} detalle=\"{EnUnaLinea(detalle)}\"");
        if (juego is not null)
        {
            juego.AlCambiarEstado += e =>
                Evt("JUEGO", $"conectado={(e.Conectado ? "si" : "no")} pantalla={e.Pantalla} incursion={(e.EnIncursion ? "si" : "no")} pulso={e.Pulso}");
            // A mitad de un trasplante el juego puede REINICIARSE (otro proceso): quien lo vigile necesita el pid nuevo.
            juego.AlRelanzar += c => Evt("JUEGO_RELANZADO", $"pid={c.Pid} exe={c.Compilacion.Sha256}");
            // [E3b] El jugador confirmo algo en su turno que no se pudo interpretar con seguridad: no se manda nada.
            juego.AlNoInterpretar += porque => Evt("CAPTURA_NO_INTERPRETADA", $"detalle=\"{EnUnaLinea(porque)}\"");
            // [Paquete, M1 y m1] Lo que la App necesita para contar en llano, solo cuando cambia: el orden del grupo (en
            // combate, el del combate), que enemigo es cada numero de combate y donde queda cada sala desde el grupo.
            juego.AlContarALaApp += l =>
            {
                if (l.Grupo is { } grupo) Evt("GRUPO", grupo);
                if (l.Enemigos is { } enemigos) Evt("ENEMIGOS", enemigos);
                if (l.Salas is { } salas) Evt("SALAS", salas);
            };
            if (opciones.TrazasDeJuego) juego.CarpetaDeTrazas = Path.Combine(configuracion.CarpetaDeDatos, "puntos");
            // [Modo manual, X-10] --juego-entrada: lo que el JUGADOR hace en su juego (solo se mira; no cambia nada).
            if (opciones.EntradaDelJugador)
            {
                juego.VerEntradaDelJugador = true;
                juego.AlVerEntrada += (modoDePorteria, heroe, eventos) =>
                    Evt("ENTRADA_JUGADOR", $"modo={modoDePorteria} heroe={heroe} n={eventos.Count} eventos={EnUnaLinea(string.Join(' ', eventos))}");
                juego.AlRetenerConfirmacion += (c, accion, porque) =>
                    Evt("CONFIRMACION", $"zona={c.Zona} x={c.X} y={c.Y} heroe={c.Heroe} estado={c.Estado} habilidad={(c.Habilidad.Length > 0 ? c.Habilidad : "-")} ranura={c.Ranura} " +
                                        (accion is not null ? $"interpretada=si accion=\"{EnUnaLinea(accion.Describir())}\"" : $"interpretada=no porque=\"{EnUnaLinea(porque)}\""));
            }
        }

        var codigo = 0;
        try
        {
            // [E2] Primero el juego (tarda ~20 s en llegar al menu con el agente dentro); despues, la sesion.
            if (juego is not null && !LanzarElJuego(juego, opciones, Evt, errores, registro))
            {
                codigo = 2;
                return codigo;
            }

            try
            {
                demonio.IniciarAsync().GetAwaiter().GetResult();
            }
            catch (Exception ex) when (ex is TransporteException or InvalidOperationException or IOException or UnauthorizedAccessException)
            {
                errores.WriteLine("ddcoop-demonio: no se pudo arrancar: " + ex.Message);
                registro.Anotar(NivelSuceso.Error, "demonio", "ARRANQUE_FALLIDO", ex.Message);
                codigo = 2;
                return codigo;
            }

            var m = demonio.Manifiesto!;
            Evt("INICIADO", $"modo={(modo == ModoDeArranque.Crear ? "anfitrion" : "unirse")} nombre=\"{configuracion.NombreJugador}\" " +
                            $"paridad={m.HuellaTotal.AHex()} exe={(m.ExeSha256.EsVacia ? "ninguno" : m.ExeSha256.AHex())} registro=\"{opciones.RutaDelRegistro}\"");
            if (demonio.EscuchandoEn is { } escucha) Evt("ESCUCHANDO", $"en={escucha}");
            if (doble is not null)
            {
                if (opciones.JuegoDoble == "mazmorra")
                    demonio.Bucle.EncolarAsync(() => doble.EmpezarMazmorra(perfilDelDoble, [.. opciones.HeroesDelDoble])).GetAwaiter().GetResult();
                Evt("JUEGO_DOBLE", $"modo={opciones.JuegoDoble} perfil=\"{perfilDelDoble}\" heroes={string.Join(',', opciones.HeroesDelDoble)}");
            }

            if (opciones.PublicarAlArrancar) Publicar(demonio, Evt);

            // Las ordenes llegan por la entrada; el fin de la entrada, la orden «salir» o la vida maxima terminan el demonio.
            var limite = opciones.VidaMaxima is { } vida ? Task.Delay(vida) : Task.Delay(Timeout.Infinite);
            while (true)
            {
                var lectura = Task.Run(entrada.ReadLine);
                if (Task.WhenAny(lectura, limite).GetAwaiter().GetResult() == limite)
                {
                    Evt("VIDA_MAXIMA", $"segundos={opciones.VidaMaxima!.Value.TotalSeconds:0}");
                    break;
                }

                // Quien escribe por una tuberia desde .NET Framework (PowerShell 5.1) antepone una marca de orden de bytes
                // a su primera linea [MEDIDO con e2e_d1.ps1: «estado» llego con tres bytes delante y no se reconocia]. Las
                // ordenes son palabras en minusculas sin acentos: de la primera palabra solo cuentan sus letras a-z. Lo
                // demas de la linea son sus argumentos (solo los llevan las ordenes de juego: «sala 0 -1»).
                var cruda = lectura.GetAwaiter().GetResult();
                if (cruda is null) break;
                var trozos = cruda.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                var linea = trozos.Length == 0 ? "" : new string(trozos[0].ToLowerInvariant().Where(c => c is >= 'a' and <= 'z').ToArray());
                if (linea == "salir") break;
                switch (linea)
                {
                    case "":
                        break;
                    case "estado":
                        EscribirEstado(demonio, Evt);
                        break;
                    case "publicar":
                        Publicar(demonio, Evt);
                        break;
                    case "paridad":
                        Revalidar(demonio, Evt);
                        break;
                    case "entrar" or "menu" or "sala" or "accion" or "azar" or "juego" or "actores" or "combate" or "habilidades" or "heroes" or "porteria" or "punto" or "fallo":
                        OrdenDeJuego(juego, linea, trozos[1..], Evt);
                        break;
                    case "reparto" or "expedicion" or "intento" or "lider":
                        OrdenDeExpedicion(demonio, linea, trozos[1..], Evt);
                        break;
                    case "doble":
                        OrdenDeDoble(demonio, doble, perfilDelDoble, opciones.HeroesDelDoble, trozos[1..], Evt);
                        break;
                    default:
                        Evt("ORDEN_DESCONOCIDA", $"orden=\"{EnUnaLinea(cruda.Trim())}\" validas=\"estado publicar paridad salir entrar menu sala accion azar juego actores combate habilidades heroes porteria punto fallo reparto expedicion intento doble\"");
                        break;
                }
            }

            demonio.DetenerAsync().GetAwaiter().GetResult();
            return codigo;
        }
        finally
        {
            // [E2] El juego que lanzo este demonio se cierra con el: WM_CLOSE y esperar. Si no se cierra, se dice y
            // se deja (NUNCA se mata un proceso).
            // [E3b, «juego huerfano» de la verificacion de H2] Se pide SIEMPRE que haya adaptador, no solo si en este
            // instante tiene un juego: a mitad de un trasplante el juego esta cerrado o relanzandose (Controlado null) y
            // el cierre tiene que esperar a ese relanzamiento y cerrar lo que salga de el (JuegoReal.CerrarAsync).
            if (juego is not null)
            {
                var cerrado = juego.CerrarAsync(TimeSpan.FromSeconds(30)).GetAwaiter().GetResult();
                if (juego.HuboQueCerrar || !cerrado) Evt("JUEGO_CERRADO", $"ok={(cerrado ? "si" : "no")}");
            }

            Evt("FIN", $"codigo={codigo}");
        }
    }

    /// <summary>[E2] Lanza el juego y, si se pidio, entra en la campana. False (ya contado por la salida) si no se pudo.</summary>
    private static bool LanzarElJuego(JuegoReal juego, OpcionesDeEjecucion opciones, Action<string, string> evt, TextWriter errores, IRegistro registro)
    {
        var o = opciones.Juego!;
        evt("JUEGO_LANZANDO", $"raiz=\"{o.Raiz}\" usuario=\"{o.Usuario}\" args=\"{string.Join(' ', o.Argumentos())}\"");
        var reloj = Stopwatch.StartNew();
        try
        {
            juego.ArrancarAsync(texto => evt("JUEGO_PROGRESO", $"segundos={Seg(reloj)} texto=\"{EnUnaLinea(texto)}\"")).GetAwaiter().GetResult();
            var c = juego.Controlado!;
            evt("JUEGO_LANZADO", $"pid={c.Pid} segundos={Seg(reloj)} exe={c.Compilacion.Sha256} compilacion=\"{c.Compilacion.Nombre}\" perfil=\"{c.CarpetaPerfil}\"");
            if (opciones.EntrarAlArrancar)
            {
                reloj.Restart();
                var donde = juego.EntrarAsync().GetAwaiter().GetResult();
                evt("JUEGO_DENTRO", $"segundos={Seg(reloj)} donde=\"{EnUnaLinea(donde)}\"");
            }

            return true;
        }
        catch (JuegoException ex)
        {
            errores.WriteLine("ddcoop-demonio: no se pudo poner en marcha el juego: " + ex.Message);
            registro.Anotar(NivelSuceso.Error, "juego", "JUEGO_NO_LANZADO", ex.Message);
            evt("JUEGO_NO_LANZADO", $"codigo={ex.Codigo} detalle=\"{EnUnaLinea(ex.Message)}\"");
            return false;
        }
    }

    /// <summary>[E2] Una orden de juego de la consola: bloquea hasta que el juego la ha hecho y lo cuenta.</summary>
    private static void OrdenDeJuego(JuegoReal? juego, string orden, string[] args, Action<string, string> evt)
    {
        if (juego is null)
        {
            evt("JUEGO_ORDEN_FALLIDA", $"orden={orden} codigo=SinJuego detalle=\"Este demonio va sin juego (faltan las opciones --juego-*).\"");
            return;
        }

        var reloj = Stopwatch.StartNew();
        try
        {
            switch (orden)
            {
                case "entrar":
                    var donde = juego.EntrarAsync().GetAwaiter().GetResult();
                    evt("JUEGO_DENTRO", $"segundos={Seg(reloj)} donde=\"{EnUnaLinea(donde)}\"");
                    break;
                case "menu":
                    juego.SalirAlMenuAsync().GetAwaiter().GetResult();
                    evt("JUEGO_EN_MENU", $"segundos={Seg(reloj)}");
                    break;
                case "sala":
                    if (args.Length != 2 || !int.TryParse(args[0], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var dx)
                        || !int.TryParse(args[1], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var dy))
                    {
                        evt("JUEGO_ORDEN_FALLIDA", "orden=sala codigo=Uso detalle=\"sala <dx> <dy>: casillas del mapa desde la sala actual (0 -1 = la de encima).\"");
                        break;
                    }

                    var llegada = juego.IrASalaAsync(dx, dy).GetAwaiter().GetResult();
                    evt("JUEGO_EN_SALA", $"segundos={Seg(reloj)} linea=\"{EnUnaLinea(llegada)}\"");
                    break;
                case "accion":
                    if (juego.AccionAsync().GetAwaiter().GetResult() is { } accion)
                        evt("JUEGO_ACCION", $"habilidad={accion.Habilidad} guid={accion.Guid} segundos={Seg(reloj)}");
                    else evt("JUEGO_SIN_ACCION", "detalle=\"El juego no esta en un combate esperando orden, o no acepto ninguna habilidad.\"");
                    break;
                case "azar":
                    evt("AZAR", Azar(juego.LeerAzarAsync().GetAwaiter().GetResult()));
                    break;
                case "actores":
                    evt("ACTORES", string.Join(' ', juego.ActoresAsync().GetAwaiter().GetResult()));
                    break;
                case "combate":                       // [E3b] lo que dice la MEMORIA del juego
                    var m = juego.CombateAsync().GetAwaiter().GetResult();
                    evt("COMBATE", !m.EnIncursion
                        ? $"incursion=no app={m.App} arena={m.Arena}"
                        : $"incursion=si app={m.App} arena={m.Arena} estado={m.Estado} ronda={m.Ronda} indice={m.Indice} turnos={m.Turnos} " +
                          $"actor={m.DeTurno?.ToString() ?? "-"} directo={m.Directo?.ToString() ?? "-"} espera_heroe={SiNo(m.EsperaOrdenDeHeroe(juego.Controlado!.Compilacion))} " +
                          $"habilidad={(m.Habilidad.Length > 0 ? m.Habilidad : "-")} objetivos={(m.Objetivos.Count > 0 ? string.Join(',', m.Objetivos) : "-")} " +
                          $"orden={string.Join(',', m.Orden.Select(o => o?.ToString() ?? "-"))}");
                    break;
                case "habilidades":                   // [E3b] las equipadas de cada heroe, por ranura, segun la partida
                    evt("HABILIDADES", string.Join(' ', juego.HabilidadesAsync().GetAwaiter().GetResult().Select(h => $"H{h.Key}={string.Join(',', h.Value)}")));
                    break;
                case "heroes":                        // [modo manual] nombre y clase de cada heroe, segun la partida
                    evt("HEROES", LineaDeHeroes(juego.HeroesAsync().GetAwaiter().GetResult()));
                    // [H5b] Y quien va en la expedicion, en orden de rango (linea aparte: la de HEROES no cambia).
                    if (juego.GrupoAsync().GetAwaiter().GetResult() is { Count: > 0 } grupo) evt("GRUPO", LineaDeGrupo(grupo));
                    break;
                case "porteria":                      // [E3b] la porteria por zonas del agente
                    evt("PORTERIA", string.Join(' ', juego.PorteriaAsync().GetAwaiter().GetResult().Select(p => $"{p.Key}={p.Value}")));
                    break;
                case "punto":                         // [E3b] donde esta parado el juego (lo que diria ConsultarPuntoAsync)
                    var punto = juego.ConsultarPuntoAsync().GetAwaiter().GetResult();
                    evt("PUNTO", punto is null
                        ? "parado=no detalle=\"en transito, fuera de una incursion, o parado en un punto que aun no se ha anunciado (solo se anuncian con una expedicion abierta)\""
                        : $"parado=si numero={punto.Numero} clase={punto.Clase} actor={punto.Actor?.ToString() ?? "-"} resumen={punto.Resumen.Huella.AHex()[..16]}:{punto.Resumen.Lineas.Count} " +
                          $"estado={punto.Estado.Esquema}:{punto.Estado.Battle}:{punto.Estado.Partida.AHex()[..16]} {Azar(punto.Azar)} detalle=\"{EnUnaLinea(punto.Descripcion)}\"");
                    break;
                case "fallo":                         // [E3b, SOLO PRUEBAS] la siguiente accion que se aplique sale mal
                    if (args.Length == 2 && args[0] == "derivar" && ConjuntoDeAzar.NombreValido(args[1])) juego.ProvocarFallo("derivar", args[1]);
                    else if (args.Length == 1 && args[0] == "tragar") juego.ProvocarFallo("tragar");
                    else
                    {
                        evt("JUEGO_ORDEN_FALLIDA", "orden=fallo codigo=Uso detalle=\"fallo derivar <generador> | fallo tragar (solo pruebas).\"");
                        break;
                    }

                    evt("FALLO_PROVOCADO", $"siguiente={args[0]}{(args.Length == 2 ? " generador=" + args[1] : "")}");
                    break;
                case "juego":
                    var s = juego.SituacionAsync().GetAwaiter().GetResult();
                    evt("JUEGO_SITUACION", $"vivo={(s.Vivo ? "si" : "no")} pantalla={s.Pantalla} zona={(s.Zona.Length > 0 ? s.Zona : "-")} baldosa={s.Baldosa} " +
                                           $"combate={(s.EstadoCombate.Length > 0 ? s.EstadoCombate : "-")} entrada_activa={(s.EntradaActiva ? "si" : "no")} " +
                                           $"entrada_retenida={(s.EntradaRetenida ? "si" : "no")} actividad={s.Actividad}");
                    break;
            }
        }
        catch (JuegoException ex)
        {
            evt("JUEGO_ORDEN_FALLIDA", $"orden={orden} codigo={ex.Codigo} detalle=\"{EnUnaLinea(ex.Message)}\"");
        }
    }

    private static string Seg(Stopwatch reloj) => reloj.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture);

    /// <summary>Lo que va tras <c>EVT HEROES</c>: <c>lista="1:crusader:Reynauld;2:highwayman:Dismas"</c> (id:clase:nombre).</summary>
    internal static string LineaDeHeroes(IReadOnlyDictionary<int, (string Nombre, string Clase)> heroes) =>
        "lista=\"" + EnUnaLinea(string.Join(';', heroes.Select(h => $"{h.Key}:{h.Value.Clase}:{h.Value.Nombre.Replace(';', ',')}"))) + "\"";

    /// <summary>[H5b] Lo que va tras <c>EVT GRUPO</c>: <c>heroes=1,2,8,7</c> (ids de plantel por rango, 1 primero).</summary>
    internal static string LineaDeGrupo(IReadOnlyList<int> grupo) =>
        "heroes=" + string.Join(',', grupo.Select(h => h.ToString(CultureInfo.InvariantCulture)));

    // -----------------------------------------------------------------------------------------------------
    // [E3a] La expedicion cooperativa en la consola
    // -----------------------------------------------------------------------------------------------------

    private static string SiNo(bool valor) => valor ? "si" : "no";

    /// <summary>Cuenta por la salida lo que le pasa a la expedicion. Sin expedicion no sale ninguna linea.</summary>
    private static void NarrarLaExpedicion(ComposicionDelDemonio demonio, Action<string, string> evt)
    {
        var e = demonio.Expedicion;
        var sesion = demonio.Sesion;
        e.AlCambiarElLibro += l =>
            evt("EXPEDICION", $"abierta={SiNo(l.Abierta)} mision={l.Mision} modo={l.Modo} reparto=\"{RepartoDeHeroes.Describir(l.Reparto)}\" causa=\"{EnUnaLinea(l.CausaDelModo)}\"");
        e.AlSincronizar += b =>
            evt("SINCRONIZANDO", $"ronda={b.Ronda} motivo={b.Motivo} seq={b.Seq} recargan={string.Join(',', b.Recargan)} detalle=\"{EnUnaLinea(b.Detalle)}\"");
        e.AlReanudar += (ronda, seq) => evt("REANUDADA", $"ronda={ronda} seq={seq}");
        e.AlConcederTurno += t => evt("TURNO", $"turno={t.Turno} actor={t.Actor} dueno={t.Dueno} seq={t.Seq} mio={SiNo(t.Dueno == sesion.Yo)}");
        e.AlConcederLider += c => evt("TURNO_LIDER", $"turno={c.Turno} lider={c.Lider} punto={c.Punto} seq={c.Seq} mio={SiNo(c.Lider == sesion.Yo)}");
        e.AlCambiarLider += l => evt("LIDER", $"lider={l}");
        e.AlAvisarTurno += (d, turno, vencido) => evt(vencido ? "TURNO_VENCIDO" : "TURNO_LENTO", $"dueno={d} turno={turno}");
        e.AlProponer += i => evt("INTENTO", $"turno={i.Turno} accion=\"{EnUnaLinea(i.Accion.Describir())}\"");
        e.AlRechazar += r => evt("INTENTO_RECHAZADO", $"turno={r.Turno} motivo={r.Motivo} detalle=\"{EnUnaLinea(r.Detalle)}\"");
        e.AlOrdenar += c => evt("COMMIT", $"seq={c.Seq} turno={c.Turno} origen={c.Origen} accion=\"{EnUnaLinea(c.Accion.Describir())}\" {Azar(c.Previa)}");
        e.AlAplicar += (c, ok, detalle) =>
            evt(ok ? "ACCION_APLICADA" : "ACCION_NO_APLICADA", ok ? $"seq={c.Seq}" : $"seq={c.Seq} detalle=\"{EnUnaLinea(detalle)}\"");
        e.AlMandarBarrera += b =>
            evt("BARRERA_MIA", $"ronda={b.Ronda} punto={b.Punto} seq={b.Seq} aplicada={SiNo(b.Aplicada)} clase={b.Clase} actor={b.Actor?.ToString() ?? "-"} " +
                               $"resumen={b.HuellaResumen.AHex()[..16]}:{b.LineasResumen} estado={b.Estado.Esquema}:{b.Estado.Battle}:{b.Estado.Partida.AHex()[..16]} {Azar(b.Posterior)}");
        e.AlCoincidir += (b, juegos) =>
            evt("BARRERAS_IGUALES", $"ronda={b.Ronda} punto={b.Punto} seq={b.Seq} juegos={juegos} clase={b.Clase} actor={b.Actor?.ToString() ?? "-"}");
        e.AlDiferir += d =>
        {
            foreach (var x in d.Diferencias)
                evt("DESINCRONIZACION", $"seq={d.Seq} ronda={d.Ronda} punto={d.Punto} jugador={x.Jugador} clase={x.Clase} causa={x.Causa} linea={x.Linea} " +
                                        $"esperado=\"{EnUnaLinea(x.Esperado)}\" obtenido=\"{EnUnaLinea(x.Obtenido)}\" texto=\"{EnUnaLinea(x.Texto)}\"");
            evt("REPARACION", $"numero={d.Reparacion} decision={d.Decision} modo={d.Modo} seq={d.Seq}");
        };
        e.AlPausar += p =>
            evt("JUGADOR_EN_PAUSA", $"jugador={p.Jugador} pausa={SiNo(p.EnPausa)} motivo={p.Motivo} plazo={p.PlazoMs / 1000} detalle=\"{EnUnaLinea(p.Detalle)}\"");
        e.AlAcabarCombate += seq => evt("COMBATE_TERMINADO", $"seq={seq}");
        e.AlDetener += detalle => evt("EXPEDICION_DETENIDA", $"detalle=\"{EnUnaLinea(detalle)}\"");
    }

    /// <summary>Las ordenes <c>reparto</c>, <c>expedicion</c> e <c>intento</c>. Lo que pasa despues lo cuentan las
    /// lineas de <see cref="NarrarLaExpedicion"/>; aqui solo se dice si la orden NO se pudo dar.</summary>
    private static void OrdenDeExpedicion(ComposicionDelDemonio demonio, string orden, string[] args, Action<string, string> evt)
    {
        void Fallida(string detalle) => evt("ORDEN_FALLIDA", $"orden={orden} detalle=\"{EnUnaLinea(detalle)}\"");
        var expedicion = demonio.Expedicion;
        try
        {
            switch (orden)
            {
                case "reparto":
                    var reparto = RepartoDeHeroes.Analizar(args);
                    var fijado = demonio.Bucle.EncolarAsync(() => expedicion.FijarReparto(reparto)).GetAwaiter().GetResult();
                    if (!fijado.Ok) Fallida(fijado.Detalle);
                    break;

                case "expedicion":
                    switch (args.Length == 0 ? "abrir" : args[0].ToLowerInvariant())
                    {
                        case "abrir":
                            // No se espera aqui: la primera ronda de sincronizacion tarda lo que tarden los juegos en cargar.
                            demonio.Bucle.EncolarAsync(() => expedicion.AbrirAsync()).Unwrap().ContinueWith(t =>
                            {
                                var (ok, detalle) = t.IsCompletedSuccessfully ? t.Result : (false, t.Exception?.GetBaseException().Message ?? "cancelada");
                                evt(ok ? "EXPEDICION_EN_MARCHA" : "EXPEDICION_NO_ABIERTA", $"detalle=\"{EnUnaLinea(detalle)}\"");
                            }, TaskScheduler.Default);
                            break;
                        case "cerrar":
                            var cerrada = demonio.Bucle.EncolarAsync(() => expedicion.Cerrar("cerrada desde la consola")).GetAwaiter().GetResult();
                            if (!cerrada.Ok) Fallida(cerrada.Detalle);
                            break;
                        case "reanudar":
                            demonio.Bucle.EncolarAsync(() => expedicion.ReanudarAsync()).Unwrap().ContinueWith(t =>
                            {
                                var (ok, detalle) = t.IsCompletedSuccessfully ? t.Result : (false, t.Exception?.GetBaseException().Message ?? "cancelada");
                                evt(ok ? "EXPEDICION_EN_MARCHA" : "EXPEDICION_NO_REANUDADA", $"detalle=\"{EnUnaLinea(detalle)}\"");
                            }, TaskScheduler.Default);
                            break;
                        case "estado":
                            evt("EXPEDICION_ESTADO", demonio.Bucle.EncolarAsync(() => expedicion.Describir()).GetAwaiter().GetResult());
                            break;
                        default:
                            Fallida("expedicion [abrir|cerrar|reanudar|estado]");
                            break;
                    }

                    break;

                case "lider":
                    if (args.Length != 1) { Fallida("lider <jugador | 0>"); break; }
                    var lider = LeerJugador(args[0]);
                    var fijadoLider = demonio.Bucle.EncolarAsync(() => expedicion.FijarLider(lider)).GetAwaiter().GetResult();
                    if (!fijadoLider.Ok) Fallida(fijadoLider.Detalle);
                    break;

                case "intento":
                    var accion = LeerAccion(args);
                    var propuesta = demonio.Bucle.EncolarAsync(() => expedicion.ProponerIntento(accion)).GetAwaiter().GetResult();
                    if (!propuesta.Ok) Fallida(propuesta.Detalle);
                    break;
            }
        }
        catch (FormatException ex)
        {
            Fallida(ex.Message);
        }
    }

    /// <summary>[H4a] Lee el jugador de una orden: <c>J2</c>, <c>2</c>, o <c>0</c>/<c>ninguno</c> (sin lider).</summary>
    internal static IdJugador LeerJugador(string texto)
    {
        if (texto.Equals("ninguno", StringComparison.OrdinalIgnoreCase)) return IdJugador.Ninguno;
        if (!ushort.TryParse(texto.TrimStart('J', 'j'), NumberStyles.None, CultureInfo.InvariantCulture, out var n)) throw new FormatException($"jugador «{texto}»: usa J<n>, <n> o 0/ninguno.");
        return new IdJugador(n);
    }

    /// <summary>
    /// COMBATE: <c>&lt;heroe&gt; pasar</c> | <c>&lt;heroe&gt; mover &lt;rango&gt;</c> | <c>&lt;heroe&gt; habilidad &lt;ranura&gt; &lt;id&gt; &lt;guid&gt;[@rango]</c>.
    /// [H4a] MAZMORRA (del lider, sin heroe): <c>ir &lt;sala&gt;</c>, <c>andar &lt;baldosa&gt;</c>, <c>puerta</c>,
    /// <c>curio &lt;id&gt; &lt;mano|objeto|pasar&gt; [item]</c>, <c>trampa &lt;desarmar|pisar&gt;</c>,
    /// <c>obstaculo &lt;pala|mano&gt;</c>, <c>hambre &lt;comer|ayunar&gt;</c>, <c>botin &lt;coger|dejar&gt;</c>,
    /// <c>antorcha [nivel]</c>, <c>objeto &lt;item&gt; H&lt;id&gt;</c>, <c>acampar [0|2|4|8]</c>, <c>descanso</c>,
    /// <c>retirar</c>, <c>fin</c>; y la habilidad de CAMPAMENTO de un heroe: <c>campamento &lt;heroe&gt; &lt;id&gt; [H&lt;id&gt;]</c>.
    /// </summary>
    internal static AccionIncursion LeerAccion(string[] args)
    {
        const string uso = "intento <heroe> pasar|mover|habilidad ... | intento ir|andar|puerta|curio|trampa|obstaculo|hambre|botin|antorcha|objeto|acampar|descanso|retirar|fin ... | intento campamento <heroe> <id> [H<id>]";
        if (args.Length >= 1 && LeerOrdenDeMazmorra(args) is { } orden) return orden;
        if (args.Length < 2 || !int.TryParse(args[0].TrimStart('H', 'h'), NumberStyles.None, CultureInfo.InvariantCulture, out var heroe)) throw new FormatException(uso);
        var actor = new UidHeroe(heroe);
        switch (args[1].ToLowerInvariant())
        {
            case "pasar" when args.Length == 2:
                return AccionIncursion.DePasar(actor);
            case "mover" when args.Length == 3 && int.TryParse(args[2], NumberStyles.None, CultureInfo.InvariantCulture, out var rango):
                return AccionIncursion.DeMover(actor, rango);
            case "habilidad" when args.Length == 5 && int.TryParse(args[2], NumberStyles.None, CultureInfo.InvariantCulture, out var ranura):
                // [E3b] El objetivo puede ser un heroe (H<id>: curas, apoyos, uno mismo) o un monstruo (<guid> o M<guid>).
                var sobreHeroe = args[4].Length > 0 && args[4][0] is 'H' or 'h';
                var objetivo = args[4].TrimStart('M', 'm', 'H', 'h').Split('@');
                byte enRango = 0;
                if (!int.TryParse(objetivo[0], NumberStyles.None, CultureInfo.InvariantCulture, out var guid)
                    || (objetivo.Length == 2 && !byte.TryParse(objetivo[1], NumberStyles.None, CultureInfo.InvariantCulture, out enRango)) || objetivo.Length > 2)
                    throw new FormatException(uso);
                return AccionIncursion.DeHabilidad(actor, ranura, args[3], sobreHeroe ? RefActor.DeHeroe(new UidHeroe(guid), enRango) : RefActor.DeMonstruo(guid, enRango));
            default:
                throw new FormatException(uso);
        }
    }

    /// <summary>[H4a] Lee una orden de MAZMORRA (del lider, sin heroe) o de CAMPAMENTO (con heroe); null si
    /// <c>args[0]</c> no es una palabra de mazmorra (es una accion de combate, que lee <see cref="LeerAccion"/>).</summary>
    private static AccionIncursion? LeerOrdenDeMazmorra(string[] args)
    {
        int Entero(int i) => int.Parse(args[i], CultureInfo.InvariantCulture);
        switch (args[0].ToLowerInvariant())
        {
            case "ir" when args.Length == 2: return AccionIncursion.DeIrASala(args[1]);
            case "andar" when args.Length == 2: return AccionIncursion.DeAndarHasta(Entero(1));
            case "puerta" when args.Length == 1: return AccionIncursion.DeCruzarPuerta();
            case "curio" when args.Length is 3 or 4: return AccionIncursion.DeCuriosidad(args[1], args[2], args.Length == 4 ? args[3] : "");
            case "trampa" when args.Length == 2: return AccionIncursion.DeTrampa(args[1]);
            case "obstaculo" when args.Length == 2: return AccionIncursion.DeObstaculo(args[1]);
            case "hambre" when args.Length == 2: return AccionIncursion.DeHambre(args[1]);
            case "botin" when args.Length == 2: return AccionIncursion.DeBotin(args[1]);
            case "antorcha" when args.Length is 1 or 2: return AccionIncursion.DeAntorcha(nivel: args.Length == 2 ? Entero(1) : 0);
            case "objeto" when args.Length == 3: return AccionIncursion.DeObjetoDeMazmorra(args[1], new UidHeroe(int.Parse(args[2].TrimStart('H', 'h'), CultureInfo.InvariantCulture)));
            case "acampar" when args.Length is 1 or 2: return args.Length == 2 ? AccionIncursion.DeAcampar(Entero(1)) : AccionIncursion.DeAcampar();
            case "descanso" when args.Length == 1: return AccionIncursion.DeDescanso();
            case "retirar" when args.Length == 1: return AccionIncursion.DeRetirarDeMision();
            case "fin" when args.Length == 1: return AccionIncursion.DeFin();
            case "campamento" when args.Length is 3 or 4:
                var h = new UidHeroe(int.Parse(args[1].TrimStart('H', 'h'), CultureInfo.InvariantCulture));
                var obj = args.Length == 4 ? new[] { RefActor.DeHeroe(new UidHeroe(int.Parse(args[3].TrimStart('H', 'h'), CultureInfo.InvariantCulture))) } : [];
                return AccionIncursion.DeHabilidadDeCampamento(h, args[2], obj);
            default: return null;
        }
    }

    /// <summary>[SOLO PRUEBAS] Maneja el juego de mentira de <c>--juego-doble</c>: lo que haria el juego o el jugador.</summary>
    private static void OrdenDeDoble(ComposicionDelDemonio demonio, JuegoDoble? doble, string perfil, IReadOnlyList<int> heroes, string[] args, Action<string, string> evt)
    {
        void Fallida(string detalle) => evt("ORDEN_FALLIDA", $"orden=doble detalle=\"{EnUnaLinea(detalle)}\"");
        const string uso = "doble mazmorra | combate [n] | jugar | fallo perder|noaplicar|mal | derivar <generador> [tras-sellar] | deriva-guid <n> | pausa si|no [motivo] [segundos] | estado";
        if (doble is null)
        {
            Fallida("Este demonio no lleva un juego de mentira (falta --juego-doble).");
            return;
        }

        T EnElBucle<T>(Func<T> trabajo) => demonio.Bucle.EncolarAsync(trabajo).GetAwaiter().GetResult();
        try
        {
            switch (args.Length == 0 ? "" : args[0].ToLowerInvariant())
            {
                case "mazmorra":
                    EnElBucle(() =>
                    {
                        doble.EmpezarMazmorra(perfil, [.. heroes]);
                        return true;
                    });
                    break;
                case "combate":
                    var monstruos = args.Length > 1 ? int.Parse(args[1], CultureInfo.InvariantCulture) : 2;
                    EnElBucle(() =>
                    {
                        doble.EmpezarCombate(monstruos);
                        return true;
                    });
                    break;
                case "jugar":
                    var jugada = EnElBucle(doble.JugarTurnoLocal);
                    if (jugada is null) evt("DOBLE_SIN_JUGADA", "detalle=\"El juego de mentira no esta parado en el turno de un heroe con monstruos delante.\"");
                    else evt("DOBLE_JUGADA", $"accion=\"{EnUnaLinea(jugada.Describir())}\" captura={EnElBucle(() => doble.Captura.Modo)} retenidas={EnElBucle(() => doble.Retenidas.Count)}");
                    break;
                case "fallo" when args.Length == 2:
                    var fallo = args[1].ToLowerInvariant() switch
                    {
                        "perder" => FalloDeAplicacion.Perder,
                        "noaplicar" => FalloDeAplicacion.NoAplicar,
                        "mal" => FalloDeAplicacion.AplicarMal,
                        _ => throw new FormatException(uso),
                    };
                    EnElBucle(() => doble.FalloSiguiente = fallo);
                    evt("DOBLE_FALLO", $"siguiente={fallo}");
                    break;
                case "derivar" when args.Length is 2 or 3:
                    if (!ConjuntoDeAzar.NombreValido(args[1])) throw new FormatException(uso);
                    if (args.Length == 3) EnElBucle(() => doble.DerivarTrasSellar = args[1]);
                    else
                        EnElBucle(() =>
                        {
                            doble.Derivar(args[1]);
                            return true;
                        });
                    evt("DOBLE_DERIVA", $"generador={args[1]} cuando={(args.Length == 3 ? "tras-sellar" : "ya")}");
                    break;
                case "deriva-guid" when args.Length == 2:
                    var deriva = int.Parse(args[1], CultureInfo.InvariantCulture);
                    EnElBucle(() => doble.DerivaDeGuidAlCargar = deriva);
                    evt("DOBLE_DERIVA_GUID", $"por_carga={deriva}");
                    break;
                case "pausa" when args.Length >= 2:
                    var enPausa = args[1].ToLowerInvariant() == "si";
                    var motivo = (args.Length > 2 ? args[2].ToLowerInvariant() : "carga") switch
                    {
                        "asercion" => MotivoPausaDeJugador.Asercion,
                        "sinresponder" => MotivoPausaDeJugador.SinResponder,
                        _ => MotivoPausaDeJugador.Carga,
                    };
                    var segundos = args.Length > 3 ? double.Parse(args[3], CultureInfo.InvariantCulture) : 0;
                    EnElBucle(() =>
                    {
                        doble.SimularPausa(enPausa, motivo, TimeSpan.FromSeconds(segundos), "provocada desde la consola");
                        return true;
                    });
                    break;
                case "estado":
                    evt("DOBLE", EnElBucle(() =>
                        $"pantalla={doble.Estado.Pantalla} captura={doble.Captura.Modo} retenidas={doble.Retenidas.Count} aplicadas={doble.Aplicadas.Count} cargas={doble.PerfilesCargados.Count} " +
                        $"punto={(doble.PuntoActual is { } p ? $"{p.Clase}:{p.Actor?.ToString() ?? "-"}" : "-")} siguiente_guid={doble.Mazmorra?.SiguienteGuid ?? 0} " +
                        $"mazmorra=\"{doble.Mazmorra?.Describir() ?? ""}\" {Azar(doble.Azar)}"));
                    break;
                default:
                    Fallida(uso);
                    break;
            }
        }
        catch (Exception ex) when (ex is FormatException or InvalidOperationException or ArgumentException or OverflowException)
        {
            Fallida(ex.Message);
        }
    }

    /// <summary>Un conjunto de azar para la salida: <c>esquema=1 anonimo=N battle=N presentacion=N rules=N</c>.</summary>
    internal static string Azar(ConjuntoDeAzar azar) =>
        $"esquema={azar.Esquema}" + string.Concat(azar.Generadores.Select(g => $" {g.Nombre}={g.Estado.ToString(CultureInfo.InvariantCulture)}"));

    private static void Publicar(ComposicionDelDemonio demonio, Action<string, string> evt)
    {
        var r = demonio.PublicarPerfilAsync().GetAwaiter().GetResult();
        if (!r.Ok) evt("PERFIL_NO_PUBLICADO", $"detalle=\"{EnUnaLinea(r.Detalle)}\"");
        else if (r.Detalle.StartsWith("La carpeta no ha cambiado", StringComparison.Ordinal))
            evt("PERFIL_SIN_CAMBIOS", $"version={r.Perfil!.Version} blob={r.Perfil.Blob.Sha256.AHex()}");
    }

    private static void Revalidar(ComposicionDelDemonio demonio, Action<string, string> evt)
    {
        var hecho = new TaskCompletionSource<MsjVeredictoParidad?>(TaskCreationOptions.RunContinuationsAsynchronously);
        demonio.Bucle.Encolar(() =>
        {
            try
            {
                demonio.Sesion.RevalidarParidad(v => hecho.TrySetResult(v));
            }
            catch (InvalidOperationException)
            {
                hecho.TrySetResult(null);
            }
        });
        var veredicto = hecho.Task.GetAwaiter().GetResult();
        if (veredicto is null) evt("PARIDAD", "ok=desconocido detalle=\"Este demonio no esta admitido en ninguna partida.\"");
        else Narrador.Veredicto(evt, veredicto);
    }

    private static void EscribirEstado(ComposicionDelDemonio demonio, Action<string, string> evt)
    {
        var lineas = demonio.Bucle.EncolarAsync(() =>
        {
            var s = demonio.Sesion;
            var l = new List<(string, string)>
            {
                ("ESTADO", $"sesion={s.Estado} yo={s.Yo} guardian={s.Guardian} termino={s.Termino} partida={s.Coven} registro={demonio.Diario.UltimoIndice} " +
                           $"perfil={(demonio.Partida.Vigente is { } v ? $"v{v.Version}:{v.Blob.Sha256.AHex()}" : "ninguno")} " +
                           $"instalado={(demonio.Partida.Instalado is { } i ? i.Sha256.AHex() : "ninguno")}"),
            };
            foreach (var f in s.Presencia.Tabla)
                l.Add(("JUGADOR", $"id={f.Jugador} conectado={(f.Conectado ? "si" : "no")} donde={f.Estado} paridad={(f.ParidadOk ? "si" : "no")} rtt={f.RttMs} nombre=\"{EnUnaLinea(f.Nombre)}\""));
            return l;
        }).GetAwaiter().GetResult();
        foreach (var (codigo, resto) in lineas) evt(codigo, resto);
    }

    internal static string EnUnaLinea(string texto) => texto.Replace('\r', ' ').Replace('\n', ' ').Replace('"', '\'');

    /// <summary>Cuenta por la salida lo que le pasa a la sesion.</summary>
    private sealed class Narrador(Action<string, string> evt, ISesion sesion) : IObservadorDeSesion
    {
        public void AlCambiarEstado(EstadoSesion anterior, EstadoSesion nuevo, Termino termino, IdJugador guardian) =>
            evt("SESION", $"estado={nuevo} antes={anterior} yo={sesion.Yo} guardian={guardian} termino={termino}");

        public void AlAdmitir(IdJugador jugador)
        {
            var nombre = sesion.Presencia.De(jugador)?.Nombre ?? "";
            if (jugador == sesion.Yo && !sesion.SoyGuardian)
            {
                evt("ADMITIDO", $"yo={jugador} guardian={sesion.Guardian} partida={sesion.Coven} termino={sesion.Termino}");
                if (sesion.UltimoVeredicto is { } v) Veredicto(evt, v);
            }
            else
            {
                evt("JUGADOR_ADMITIDO", $"jugador={jugador} nombre=\"{EnUnaLinea(nombre)}\"");
            }
        }

        public void AlPerder(IdJugador jugador, MotivoCaida motivo) => evt("JUGADOR_PERDIDO", $"jugador={jugador} motivo={motivo}");

        public void AlSerRechazado(MsjRechazo rechazo, MsjVeredictoParidad? veredicto)
        {
            evt("RECHAZADO", $"motivo={rechazo.Motivo} detalle=\"{EnUnaLinea(rechazo.Detalle)}\"");
            if (veredicto is not null) Veredicto(evt, veredicto);
        }

        /// <summary>El veredicto de paridad: una linea de resumen y una por diferencia, con su frase para una persona.</summary>
        public static void Veredicto(Action<string, string> evt, MsjVeredictoParidad v)
        {
            evt("PARIDAD", $"ok={(v.Ok ? "si" : "no")} esperada={v.HuellaEsperada.AHex()} obtenida={v.HuellaObtenida.AHex()} " +
                           $"diferencias={v.Diferencias.Count} omitidas={v.DiferenciasOmitidas}");
            foreach (var d in v.Diferencias)
                evt("DIFERENCIA", $"gravedad={d.Gravedad} clase={d.Clase} remedio={d.Remedio} texto=\"{EnUnaLinea(d.TextoHumano)}\"");
        }
    }
}
