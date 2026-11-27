namespace DDCoop.App.Logica;

/// <summary>
/// Los nombres del cable (enumeraciones de <c>DDCoop.Nucleo</c> tal como salen en las lineas EVT) dichos para una
/// persona, en espanol (con tildes: esto lo leen el dueno y sus amigos). Lo que no se conoce se devuelve tal cual:
/// una version nueva del demonio no rompe la App.
/// </summary>
public static class Textos
{
    private static readonly Dictionary<string, string> Donde = new(StringComparer.Ordinal)
    {
        [nameof(EstadoJugador.Desconocido)] = "conectando",
        [nameof(EstadoJugador.SinJuego)] = "sin juego",
        [nameof(EstadoJugador.Menu)] = "en el menú",
        [nameof(EstadoJugador.Pueblo)] = "en el pueblo",
        [nameof(EstadoJugador.Repartiendo)] = "repartiendo héroes",
        [nameof(EstadoJugador.Embarcando)] = "embarcando",
        [nameof(EstadoJugador.EnMazmorra)] = "en la mazmorra",
        [nameof(EstadoJugador.Caido)] = "caído",
        [nameof(EstadoJugador.Cargando)] = "cargando la partida",
    };

    private static readonly Dictionary<string, string> Puntos = new(StringComparer.Ordinal)
    {
        [nameof(ClaseDePunto.TurnoDeHeroe)] = "turno de héroe",
        [nameof(ClaseDePunto.FinDeCombate)] = "fin del combate: acampar o seguir",
        [nameof(ClaseDePunto.Reposo)] = "en reposo: adónde ir",
        [nameof(ClaseDePunto.CuriosidadPendiente)] = "una curiosidad",
        [nameof(ClaseDePunto.TrampaPendiente)] = "una trampa",
        [nameof(ClaseDePunto.ObstaculoPendiente)] = "un obstáculo",
        [nameof(ClaseDePunto.HambrePendiente)] = "el hambre del grupo",
        [nameof(ClaseDePunto.BotinPendiente)] = "un botín",
        [nameof(ClaseDePunto.TurnoDeCampamento)] = "una habilidad de campamento",
        [nameof(ClaseDePunto.DescansoDeCampamento)] = "el descanso del campamento",
        [nameof(ClaseDePunto.Pueblo)] = "de vuelta en el pueblo",
    };

    private static readonly Dictionary<string, string> QueDifiere = new(StringComparer.Ordinal)
    {
        [nameof(ClaseDiferencia.Ejecutable)] = "Ejecutable del juego",
        [nameof(ClaseDiferencia.Compilacion)] = "Versión del juego",
        [nameof(ClaseDiferencia.Variante)] = "Variante del ejecutable (con o sin Steam)",
        [nameof(ClaseDiferencia.DlcEnPartida)] = "DLC activos en la partida",
        [nameof(ClaseDiferencia.DlcCarpeta)] = "DLC instalados",
        [nameof(ClaseDiferencia.DlcPresentado)] = "DLC presentados",
        [nameof(ClaseDiferencia.ModFalta)] = "Te falta un mod",
        [nameof(ClaseDiferencia.ModSobra)] = "Te sobra un mod activo",
        [nameof(ClaseDiferencia.ModOrden)] = "Orden de los mods",
        [nameof(ClaseDiferencia.ModContenido)] = "Otra versión de un mod",
        [nameof(ClaseDiferencia.ListaAplicada)] = "Lista de mods aplicada",
        [nameof(ClaseDiferencia.ListaPersistente)] = "Lista de mods guardada",
        [nameof(ClaseDiferencia.OverlayEfectivo)] = "Ficheros que ganan entre mods",
        [nameof(ClaseDiferencia.VersionPersist)] = "Versión de un fichero de la partida",
        [nameof(ClaseDiferencia.NombreNoAscii)] = "Mod con un nombre de carpeta raro",
        [nameof(ClaseDiferencia.VersionCooperativo)] = "Versión del cooperativo",
    };

    private static readonly Dictionary<string, string> Remedios = new(StringComparer.Ordinal)
    {
        [nameof(RemedioParidad.Ninguno)] = "",
        [nameof(RemedioParidad.CopiarOrdenDelGuardian)] = "Copia el orden de mods del anfitrión.",
        [nameof(RemedioParidad.ActivarMod)] = "Activa ese mod.",
        [nameof(RemedioParidad.DesactivarSobrante)] = "Desactiva el mod que sobra.",
        [nameof(RemedioParidad.InstalarMod)] = "Instala ese mod, en la misma versión que el anfitrión.",
        [nameof(RemedioParidad.LocalizarMod)] = "Copia el mod de Workshop a la carpeta mods (así Steam no lo cambia solo).",
        [nameof(RemedioParidad.ActualizarJuego)] = "Pon el juego en la misma versión que el anfitrión.",
        [nameof(RemedioParidad.IgualarDlc)] = "Instala o quita DLC hasta tener los mismos que el anfitrión.",
        [nameof(RemedioParidad.RenombrarCarpeta)] = "Renombra la carpeta del mod sin tildes ni símbolos.",
        [nameof(RemedioParidad.ActualizarCooperativo)] = "Usad la misma versión del cooperativo.",
        [nameof(RemedioParidad.IgualarContenidoDeMod)] = "Pon la misma versión del mod que el anfitrión.",
    };

    private static readonly Dictionary<string, string> Rechazos = new(StringComparer.Ordinal)
    {
        [nameof(MotivoRechazo.ProtoIncompatible)] = "el cooperativo del anfitrión es de otra versión",
        [nameof(MotivoRechazo.Paridad)] = "tu juego no es compatible con el del anfitrión (mira la pestaña Paridad)",
        [nameof(MotivoRechazo.NoSoyGuardian)] = "esa dirección no es la del anfitrión",
        [nameof(MotivoRechazo.CovenDistinto)] = "es otra partida",
        [nameof(MotivoRechazo.Lleno)] = "la partida está llena",
        [nameof(MotivoRechazo.IdEnUso)] = "ya hay alguien conectado con tu identidad",
        [nameof(MotivoRechazo.Protocolo)] = "fallo de protocolo en el saludo",
        [nameof(MotivoRechazo.TiempoAgotado)] = "el anfitrión no contestó a tiempo",
        [nameof(MotivoRechazo.Expulsado)] = "el anfitrión te ha expulsado",
        [nameof(MotivoRechazo.Cerrando)] = "el anfitrión está cerrando la partida",
        [nameof(MotivoRechazo.TerminoAntiguo)] = "el anfitrión ha cambiado",
    };

    private static readonly Dictionary<string, string> Pausas = new(StringComparer.Ordinal)
    {
        [nameof(MotivoPausaDeJugador.Carga)] = "cargando",
        [nameof(MotivoPausaDeJugador.Asercion)] = "una aserción del juego (hay que pulsar ESC en su juego)",
        [nameof(MotivoPausaDeJugador.SinResponder)] = "su juego no responde",
        [nameof(MotivoPausaDeJugador.Otro)] = "otro motivo",
    };

    private static readonly Dictionary<string, string> RechazosDeIntento = new(StringComparer.Ordinal)
    {
        [nameof(MotivoRechazoIncursion.SesionInvalida)] = "no hay expedición abierta",
        [nameof(MotivoRechazoIncursion.BarreraPendiente)] = "aún se está aplicando la acción anterior",
        [nameof(MotivoRechazoIncursion.Sincronizando)] = "se están sincronizando las partidas",
        [nameof(MotivoRechazoIncursion.TurnoPasado)] = "ese turno ya pasó",
        [nameof(MotivoRechazoIncursion.HeroeAjeno)] = "ese héroe no es tuyo",
        [nameof(MotivoRechazoIncursion.FueraDeTurno)] = "no le toca a ese héroe",
        [nameof(MotivoRechazoIncursion.AccionInvalida)] = "esa acción no vale aquí",
        [nameof(MotivoRechazoIncursion.NoAplicable)] = "ningún juego pudo aplicarla",
        [nameof(MotivoRechazoIncursion.ExpedicionDetenida)] = "la expedición está detenida",
        [nameof(MotivoRechazoIncursion.NoEresLider)] = "no eres el líder (o tu turno de líder pasó al anfitrión)",
    };

    private static readonly Dictionary<string, string> Pantallas = new(StringComparer.Ordinal)
    {
        [nameof(PantallaJuego.Desconocida)] = "sin saber dónde está",
        [nameof(PantallaJuego.SinJuego)] = "sin juego",
        [nameof(PantallaJuego.Menu)] = "en el menú",
        [nameof(PantallaJuego.Cargando)] = "cargando",
        [nameof(PantallaJuego.Pueblo)] = "en el pueblo",
        [nameof(PantallaJuego.Mazmorra)] = "en la mazmorra",
        [nameof(PantallaJuego.Combate)] = "en combate",
        [nameof(PantallaJuego.Circo)] = "en el Butcher's Circus (el cooperativo no funciona ahí)",
    };

    private static readonly Dictionary<string, string> Caidas = new(StringComparer.Ordinal)
    {
        [nameof(MotivoCaida.Desconexion)] = "se ha desconectado",
        [nameof(MotivoCaida.SinLatido)] = "ha dejado de responder (se ha cortado su conexión)",
        [nameof(MotivoCaida.Adios)] = "ha salido de la partida",
        [nameof(MotivoCaida.ErrorDeProtocolo)] = "se ha caído por un fallo de comunicación",
        [nameof(MotivoCaida.Expulsado)] = "ha sido expulsado de la partida",
    };

    /// <summary>[M1] Por que se ha ido un jugador (linea JUGADOR_PERDIDO), en llano: «ha salido de la partida».</summary>
    public static string Caida(string motivo) => Caidas.GetValueOrDefault(motivo, "se ha ido de la partida");

    /// <summary>[H5b] La pantalla del juego (linea JUEGO) dicha para una persona.</summary>
    public static string Pantalla(string pantalla) => Pantallas.GetValueOrDefault(pantalla, pantalla);

    /// <summary>[H5b, D3] B-2: los Documentos de Windows estan fijados en otra carpeta (OneDrive u otro disco), asi que el juego
    /// guardaria en la campana REAL del jugador. Dice en llano que pasa y que avise a Steven; [D3] ya NO le manda cambiar
    /// OneDrive ni sus carpetas (eso toca su Windows; la solucion de fondo la busca otro encargo).</summary>
    public static string DocumentosRedirigidos(string valor) =>
        $"Tus Documentos de Windows no están en tu carpeta de usuario: Windows los tiene en «{valor}» (pasa cuando OneDrive hace copia de " +
        "seguridad de la carpeta Documentos, algo muy normal en Windows 11). Con los Documentos ahí, el cooperativo todavía no sabe apartar su " +
        "partida de la tuya: el juego guardaría en tu campaña de verdad, así que no se abre para no tocarla. Arreglo: no cambies nada de OneDrive " +
        "ni de tus carpetas; avísale a Steven (mándale este mensaje o una foto) y él te dirá cómo seguir.";

    /// <summary>[D9] Lo que dicen el indicador y la pestaña Sala mientras la App pone en marcha su partida (antes «Arrancando el
    /// demonio…»: la pieza interna no se nombra).</summary>
    public const string PreparandoLaPartida = "Preparando la partida…";

    /// <summary>[D9] La linea de estado de la pestaña Sala (estaba en <c>PestanaSala.Pintar</c>; aqui se puede probar).</summary>
    public static string FaseDeLaSala(VistaDeLaSala v) => v.Fase switch
    {
        FaseDeSala.SinDemonio => "No estás en ninguna partida.",
        FaseDeSala.Arrancando => PreparandoLaPartida,
        FaseDeSala.Buscando => "Buscando al anfitrión…",
        FaseDeSala.EnSala => (v.SoyAnfitrion ? "Eres el ANFITRIÓN" : $"Estás dentro como {v.Yo}") + $" de la partida {v.Partida}." + (v.Juego.Length > 0 ? $" Juego: {v.Juego}." : ""),
        FaseDeSala.Rechazado => "No has entrado: " + Rechazo(v.Rechazo) + ".",
        FaseDeSala.Terminado => "La partida se ha cerrado" + (v.CodigoDeSalida is { } c and not 0 ? $" (código {c})." : "."),
        _ => "",
    };

    /// <summary>[D1] Una carpeta del paquete para amigos que aun no se ha instalado en este PC (sin <c>app.json</c> de
    /// <c>Instalar.bat</c>): sin el, la App no sabe donde esta el juego. Lo que hay que hacer, en llano.</summary>
    public static string PaqueteSinInstalar(string paquete) =>
        $"Esta copia del cooperativo («{paquete}») aún no está instalada en este PC, así que la App no sabe dónde está tu juego. " +
        $"Cierra la App y haz doble clic en «Instalar.bat» de esa carpeta: deja la App lista para abrir tu juego y el acceso «{InstalacionDelAmigo.NombreDelAcceso}» " +
        "del escritorio abriendo esta carpeta.";

    /// <summary>[D5] Como se le da al INSTALADOR la carpeta del juego (en su ventana no hay pestaña Sala).</summary>
    public const string DarLaCarpetaAlInstalador =
        "Si tu Darkest Dungeon está en otra carpeta, dásela a Instalar.bat: abre la carpeta del cooperativo, escribe «cmd» en la barra de direcciones " +
        "del Explorador y pulsa Intro; en la ventana negra escribe Instalar.bat --juego \"<carpeta del juego>\" y pulsa Intro (la carpeta del juego es " +
        "la que tiene dlc y _windowsnosteam; en Steam suele ser …\\steamapps\\common\\DarkestDungeon).";

    /// <summary>[Paquete, D7] Falta el fichero del espanol en SU juego. Las plantillas son de la version en espanol y el
    /// cooperativo pone en espanol solo SU copia del juego (el perfil cooperativo): el juego de siempre del amigo no cambia. Por eso
    /// el arreglo que cambia el idioma de Steam (y el de su juego de siempre) se dice solo aqui, cuando falta, y como segundo paso.</summary>
    public static string FaltaElEspanol(bool desdeElInstalador) =>
        "Tu Darkest Dungeon no trae el idioma español (falta «localization\\spanish.loc2»). El cooperativo pone en español solo su copia del juego, " +
        "porque sus plantillas de pantalla son de esa versión; tu juego de siempre sigue en tu idioma. Arreglo: en Steam, clic derecho en Darkest " +
        "Dungeon → Propiedades → Archivos instalados → «Verificar integridad de los archivos del juego». Si aun así falta: Propiedades → General → " +
        "Idioma → Español (eso cambia también el idioma de tu juego de siempre), deja que se descargue y " +
        (desdeElInstalador ? "vuelve a hacer doble clic en Instalar.bat." : "vuelve a intentarlo.");

    /// <summary>[H5b] Por que no se pudo abrir el juego (linea JUEGO_NO_LANZADO), en lenguaje llano y con que corregir. El
    /// detalle tecnico del demonio se anade al final, entre parentesis.</summary>
    public static string JuegoNoLanzado(string codigo, string detalle)
    {
        var d = detalle.ToLowerInvariant();
        string que;
        if (d.Contains("documentos", StringComparison.Ordinal) && (d.Contains("onedrive", StringComparison.Ordinal) || d.Contains("fijada", StringComparison.Ordinal)))
            que = "tus Documentos de Windows están redirigidos (OneDrive u otro disco) y el juego guardaría en tu campaña de verdad. No cambies nada de OneDrive ni de tus carpetas: avísale a Steven"; // [D3]
        else if (d.Contains("no manejo este ejecutable", StringComparison.Ordinal) || d.Contains("tabla de compilaciones", StringComparison.Ordinal))
            que = "tu Darkest Dungeon es de una versión que el cooperativo no conoce. Hace falta una versión del cooperativo para la tuya (o la misma versión del juego que tus amigos)";
        else if (d.Contains("no existe la raiz", StringComparison.Ordinal) || d.Contains("no existe el ejecutable", StringComparison.Ordinal))
            que = "falta la carpeta del juego del cooperativo. Vuelve a crear o unirte a la partida: la App la prepara desde tu Darkest Dungeon";
        // [D1] Lo que viene en el paquete: volver a descomprimirlo NO basta (la carpeta nueva no tiene la configuracion de
        // Instalar.bat y el acceso del escritorio sigue en la vieja): hay que hacer doble clic en el Instalar.bat de la nueva.
        else if (d.Contains("plantilla", StringComparison.Ordinal))
            que = "faltan las plantillas de pantalla del cooperativo (la carpeta «plantillas» junto a la App). " + PreparacionDelJuego.VuelveADescomprimir.TrimEnd('.');
        else if (d.Contains("agente", StringComparison.Ordinal) && (d.Contains("no existe", StringComparison.Ordinal) || d.Contains("runtimeconfig", StringComparison.Ordinal)))
            que = "falta el mod que va dentro del juego (la carpeta «agente» junto a la App). " + PreparacionDelJuego.VuelveADescomprimir.TrimEnd('.');
        else if (d.Contains("agente", StringComparison.Ordinal))
            que = "el mod no pudo entrar en el juego. Si tu antivirus ha avisado de algo, esa decisión es tuya (la App no lo toca); si no, cierra el juego y vuelve a intentarlo";
        else if (d.Contains("ventana", StringComparison.Ordinal) || d.Contains("menu", StringComparison.Ordinal) || codigo == nameof(CodigoErrorJuego.TiempoAgotado))
            que = "el juego no llegó a su menú a tiempo. Si el PC va cargado, espera un poco y vuelve a intentarlo";
        else
            que = "algo falló al abrirlo. Mira la pestaña Diagnóstico y, si se repite, guarda el paquete de diagnóstico para el anfitrión";
        return $"No se pudo abrir tu juego: {que}." + (detalle.Length > 0 ? $" (Detalle: {detalle})" : "");
    }

    public static string DondeEsta(string estado) => Donde.GetValueOrDefault(estado, estado);

    public static string Punto(string clase) => Puntos.GetValueOrDefault(clase, clase);

    public static string QueEs(string clase) => QueDifiere.GetValueOrDefault(clase, clase);

    public static string ComoArreglarlo(string remedio) => Remedios.GetValueOrDefault(remedio, remedio);

    public static string Rechazo(string motivo) => Rechazos.GetValueOrDefault(motivo, motivo);

    public static string Pausa(string motivo) => Pausas.GetValueOrDefault(motivo, motivo);

    public static string RechazoDeIntento(string motivo) => RechazosDeIntento.GetValueOrDefault(motivo, motivo);

    /// <summary>Si/no/desconocido para una persona.</summary>
    public static string SiNo(bool? valor) => valor switch { true => "sí", false => "no", null => "?" };

    // ---------------------------------------------------------------------------------------------------------------
    // El panel de actividad: una accion del cable (lo que escribe AccionIncursion.Describir del nucleo) dicha en
    // lenguaje llano, con los HEROES por su nombre (no por su id). La gramatica de Describir es estable y esta
    // documentada ahi mismo; lo que no se reconoce se devuelve tal cual (una version nueva no rompe la App).
    // ---------------------------------------------------------------------------------------------------------------

    private static readonly HashSet<string> PalabrasDeGrupo = new(StringComparer.Ordinal)
    {
        "IrASala", "AndarHasta", "CruzarPuerta", "Curio", "Trampa", "Obstaculo", "Hambre", "Botin", "Antorcha",
        "ObjetoMazmorra", "Acampar", "Descanso", "RetirarDeMision", "FinDeMision",
    };

    /// <summary>¿Es una orden de MAZMORRA que da el líder para todo el grupo (y no la acción de un héroe)?</summary>
    public static bool EsAccionDeGrupo(string descripcion)
    {
        var sp = descripcion.AsSpan().TrimStart();
        var fin = sp.IndexOf(' ');
        var palabra = fin < 0 ? descripcion.Trim() : sp[..fin].ToString();
        return PalabrasDeGrupo.Contains(palabra);
    }

    /// <summary>Como <see cref="AccionLlana(string, ContextoDeAccion)"/> sabiendo solo los nombres de los heroes (sin nombres
    /// del juego: habilidades y enemigos en su forma generica).</summary>
    public static string AccionLlana(string descripcion, Func<string, string> heroe) =>
        AccionLlana(descripcion, new ContextoDeAccion { Heroe = heroe });

    /// <summary>
    /// [M1] Una acción (el texto de <c>AccionIncursion.Describir</c>) en LENGUAJE LLANO y con NOMBRES DEL MUNDO REAL, sin
    /// ningún código interno: <c>Habilidad H8 gods_hand#4 -&gt; M25@1</c> → «Norman usa Mano de luz sobre el enemigo
    /// Defensor óseo (rango 1)»; <c>Pasar H7</c> → «Bossard pasa el turno». Las órdenes de mazmorra del líder salen SIN
    /// sujeto, para ponerle delante quién las dio: <c>IrASala rooF</c> → «lleva al grupo a la sala de la derecha»
    /// (Ana (J1) lleva al grupo…). Lo que no se sabe nombrar sale en su forma genérica («una habilidad», «un enemigo de
    /// rango 2», «otra sala») y una acción que esta versión no conoce, como «hace una acción que esta versión de la App no
    /// sabe contar»: nunca el identificador.
    /// </summary>
    public static string AccionLlana(string descripcion, ContextoDeAccion c)
    {
        var t = descripcion.Trim();
        if (t.Length == 0) return "";
        var hueco = t.IndexOf(' ');
        var palabra = hueco < 0 ? t : t[..hueco];
        var resto = hueco < 0 ? "" : t[(hueco + 1)..];
        var flecha = resto.Split("->", 2, StringSplitOptions.TrimEntries);
        var izq = flecha[0].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var derecha = flecha.Length > 1 ? flecha[1] : "";
        switch (palabra)
        {
            case "Pasar":
                return $"{Heroe(c, resto)} pasa el turno";
            case "Mover":
                // «H2 -> 3»
                return int.TryParse(derecha, out var puesto) ? $"{Heroe(c, izq.FirstOrDefault() ?? "")} se mueve a la posición {puesto}" : $"{Heroe(c, izq.FirstOrDefault() ?? "")} cambia de posición";
            case "Habilidad":
            {
                // «H1 smite#3 -> M21@1,H2»
                var actor = izq.Length > 0 ? izq[0] : "";
                var id = izq.Length > 1 ? izq[1].Split('#')[0] : "";
                var hab = c.Nombres.Habilidad(c.ClaseDeHeroe(NumeroDe(actor, 'H') ?? -1), id) ?? "una habilidad";
                var sobre = Objetivos(c, derecha, actor);
                return $"{Heroe(c, actor)} usa {hab}{sobre}";
            }

            case "Campamento":
            {
                // «H2 first_aid -> H1» (habilidad de campamento de un heroe)
                var actor = izq.Length > 0 ? izq[0] : "";
                var hab = (izq.Length > 1 ? c.Nombres.HabilidadDeCampamento(izq[1]) : null) ?? "una habilidad de campamento";
                return $"{Heroe(c, actor)} usa {hab}{Objetivos(c, derecha, actor)}";
            }

            case "Objeto":
            {
                // Objeto de un heroe en combate: «Objeto H1 bandage» (forma por defecto de Describir).
                var objeto = izq.Length > 1 ? c.Nombres.Objeto(izq[1]) : null;
                return $"{Heroe(c, izq.FirstOrDefault() ?? "")} usa {(objeto is null ? "un objeto" : objeto)}";
            }

            case "Retirada":
                return izq.Length > 0 ? $"{Heroe(c, izq[0])} intenta retirar al grupo del combate" : "retira al grupo";
            case "IrASala":
                return "lleva al grupo a " + SalaLlana(c, resto);
            case "AndarHasta": return "hace avanzar al grupo por el pasillo";
            case "CruzarPuerta": return "hace cruzar la puerta al grupo";
            case "Curio":
            {
                // «altar mano» | «altar objeto con holy_water» | «altar pasar»
                var p = resto.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                var como = p.Length > 1 ? p[1] : "";
                var con = resto.IndexOf(" con ", StringComparison.Ordinal) is var k and >= 0 ? c.Nombres.Objeto(resto[(k + 5)..].Trim()) : null;
                return como switch
                {
                    "mano" => "investiga una curiosidad a mano",
                    "pasar" => "deja pasar una curiosidad sin tocarla",
                    "objeto" => $"usa {(con is null ? "un objeto" : con)} en una curiosidad",
                    _ => "investiga una curiosidad",
                };
            }

            case "Trampa": return resto.StartsWith("desarmar", StringComparison.Ordinal) ? "intenta desarmar una trampa" : "hace pasar al grupo por una trampa";
            case "Obstaculo": return resto.StartsWith("pala", StringComparison.Ordinal) ? "despeja un obstáculo con la pala" : "aparta un obstáculo a mano";
            case "Hambre": return resto.StartsWith("comer", StringComparison.Ordinal) ? "da de comer al grupo para calmar el hambre" : "deja al grupo sin comer";
            case "Botin": return resto.StartsWith("coger", StringComparison.Ordinal) ? "recoge el botín" : "deja el botín";
            case "Antorcha": return "aviva la antorcha";
            case "ObjetoMazmorra":
            {
                var objeto = izq.Length > 0 ? c.Nombres.Objeto(izq[0]) : null;
                return $"usa {(objeto is null ? "un objeto" : objeto)}{Objetivos(c, derecha, "")}";
            }

            case "Acampar":
                return resto.StartsWith("comida=", StringComparison.Ordinal) && int.TryParse(resto["comida=".Length..], out var comida)
                    ? $"hace acampar al grupo ({(comida == 0 ? "sin comer" : $"con {comida} de comida")})"
                    : "hace acampar al grupo";
            case "Descanso": return "levanta el campamento";
            case "RetirarDeMision": return "retira al grupo de la misión";
            case "FinDeMision": return "da la misión por cumplida";
            default: return "hace una acción que esta versión de la App no sabe contar";
        }
    }

    /// <summary>[M1] Una sala del mapa dicha por DONDE ESTA desde el grupo («la sala de la derecha», «una sala hacia
    /// arriba»); sin mapa, «otra sala».</summary>
    private static string SalaLlana(ContextoDeAccion c, string sala)
    {
        if (c.Sala(sala.Trim()) is not { } d) return "otra sala";
        var direccion = Direccion(d.Dx, d.Dy);
        if (direccion is null) return "esta misma sala";
        var pasos = Math.Max(Math.Abs(d.Dx), Math.Abs(d.Dy)) / MapaDeSalas.DistanciaEntreSalas;
        return pasos <= 1.5 ? $"la sala de {direccion}" : $"una sala hacia {direccion}";
    }

    /// <summary>Hacia donde queda algo en el mapa del juego (y crece hacia ABAJO, como en la pantalla): «la derecha»,
    /// «arriba», «arriba a la izquierda»...; null si es el mismo sitio.</summary>
    internal static string? Direccion(double dx, double dy)
    {
        const double casiCero = 1.0;
        string? h = Math.Abs(dx) < casiCero ? null : dx > 0 ? "la derecha" : "la izquierda";
        string? v = Math.Abs(dy) < casiCero ? null : dy < 0 ? "arriba" : "abajo";
        if (h is null && v is null) return null;
        if (h is null) return v;
        if (v is null) return h;
        // En diagonal manda el eje mayor si el otro es poco; si no, los dos.
        if (Math.Abs(dy) * 3 < Math.Abs(dx)) return h;
        if (Math.Abs(dx) * 3 < Math.Abs(dy)) return v;
        return $"{v} a {h}";
    }

    /// <summary>Los objetivos de una acción (<c>M21@1,H2</c>) en llano: « sobre el enemigo Soldado óseo (rango 1)»,
    /// « sobre Reynauld», « sobre sí»; "" si no hay.</summary>
    private static string Objetivos(ContextoDeAccion c, string lista, string actor)
    {
        var trozos = lista.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (trozos.Length == 0) return "";
        var heroes = new List<string>();
        var enemigos = new List<(string? Nombre, int Rango)>();
        foreach (var o in trozos)
        {
            var partes = o.Split('@');
            var rango = partes.Length > 1 && int.TryParse(partes[1], out var r) ? r : 0;
            if (partes[0].Length > 1 && partes[0][0] is 'H' or 'h')
                heroes.Add(string.Equals(partes[0], actor, StringComparison.OrdinalIgnoreCase) ? "sí" : Heroe(c, partes[0]));
            else
                enemigos.Add((NumeroDe(partes[0], 'M') is { } guid ? c.Nombres.Monstruo(c.ClaseDeMonstruo(guid)) : null, rango));
        }

        var salida = new List<string>();
        if (heroes.Count > 0) salida.Add(Lista(heroes));
        if (enemigos.Count == 1)
        {
            var (nombre, rango) = enemigos[0];
            salida.Add(nombre is not null ? $"el enemigo {nombre}{(rango > 0 ? $" (rango {rango})" : "")}" : rango > 0 ? $"un enemigo de rango {rango}" : "un enemigo");
        }
        else if (enemigos.Count > 1)
        {
            salida.Add(enemigos.All(e => e.Nombre is null)
                ? (enemigos.All(e => e.Rango > 0) ? "los enemigos de los rangos " + Lista(enemigos.Select(e => e.Rango.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToList()) : "los enemigos")
                : "los enemigos " + Lista(enemigos.Select(e => e.Nombre is not null ? $"{e.Nombre}{(e.Rango > 0 ? $" (rango {e.Rango})" : "")}" : e.Rango > 0 ? $"otro de rango {e.Rango}" : "otro").ToList()));
        }

        return " sobre " + string.Join(" y ", salida);
    }

    private static string Lista(IReadOnlyList<string> cosas) =>
        cosas.Count <= 1 ? string.Concat(cosas) : string.Join(", ", cosas.Take(cosas.Count - 1)) + " y " + cosas[^1];

    private static string Heroe(ContextoDeAccion c, string actor) => actor.Length == 0 ? "un héroe" : c.Heroe(actor);

    /// <summary><c>H7</c> -> 7, <c>M25</c> -> 25 (con la letra pedida); null si no.</summary>
    private static int? NumeroDe(string actor, char letra) =>
        actor.Length > 1 && char.ToUpperInvariant(actor[0]) == letra && int.TryParse(actor.AsSpan(1), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var n) ? n : null;
}

/// <summary>[M1] Lo que hace falta para contar una acción con NOMBRES DEL MUNDO REAL (<see cref="Textos.AccionLlana(string, ContextoDeAccion)"/>):
/// el nombre de cada héroe, su clase (para el nombre de sus habilidades), la clase de cada enemigo por su número de
/// combate, dónde queda cada sala desde el grupo y los textos del juego. Lo que falte sale en su forma genérica.</summary>
public sealed record ContextoDeAccion
{
    /// <summary><c>H7</c> -> «Dismas» (o «Héroe 7» si el juego aún no dijo su nombre).</summary>
    public Func<string, string> Heroe { get; init; } = actor => "un héroe";

    /// <summary>Id de plantel -> clase del juego (<c>vestal</c>), o null.</summary>
    public Func<int, string?> ClaseDeHeroe { get; init; } = _ => null;

    /// <summary>Número del enemigo en el combate (el de <c>M25</c>) -> su clase del juego (<c>skeleton_defender_A</c>), o null.</summary>
    public Func<int, string?> ClaseDeMonstruo { get; init; } = _ => null;

    /// <summary>Id de sala -> dónde queda desde el grupo (unidades del mapa del juego; y hacia abajo), o null.</summary>
    public Func<string, (double Dx, double Dy)?> Sala { get; init; } = _ => null;

    public NombresDelJuego Nombres { get; init; } = NombresDelJuego.Ninguno;
}

/// <summary>[M1] Constantes del mapa del juego que usa la App para decir hacia dónde va el grupo.</summary>
public static class MapaDeSalas
{
    /// <summary>Dos salas contiguas distan 7 unidades del mapa (MEDIDO por el laboratorio; <c>DDCoop.Juego.MapaDeMazmorra</c>).</summary>
    public const double DistanciaEntreSalas = 7.0;
}
