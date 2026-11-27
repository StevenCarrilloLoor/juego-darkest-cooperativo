# Revision adversarial independiente de `ARQUITECTURA-v2.md` (borrador 2.0) y `docs\PLAN.json`

**Fecha:** 2026-10-05 · **Revisor:** agente independiente (Fable 5.1), sin participacion en el diseno ni en los
experimentos · **Modo:** solo lectura (no se lanzo el juego, no se compilo, no se edito nada existente; se leyeron
los documentos, los guiones de `..\Darkest Laboratorio\guiones\`, los `informe.json` y `app-*.log` de
`..\Darkest Laboratorio\evidencia\`, los contratos de `src\DDCoop.Nucleo`, el agente `src\DDCoop.Agente\Entradas.cs`,
los informes de ingenieria inversa `..\Darkest Laboratorio\investigacion\re\azar\` y los ficheros de partida de las
instantaneas). Escrito PARA el orquestador y para la IA que retome el diseno.

Gravedades: **BLOQUEA** (no se construye encima sin resolverlo) · **CAMBIAR** (el diseno sigue, pero esa pieza no
como esta) · **MEJORA** (opcional) · **SOSPECHA** (no puedo senalar evidencia ni mecanismo: verificar antes de
actuar). Cada hallazgo lleva un identificador (`B-n`, `C-n`, `M-n`, `S-n`) para citarlo desde la v2.1.

---

## 0. Veredicto global

El nucleo que la v2 declara demostrado (C# dentro del juego, porteria, sellado de `Rules`, trasplante de partida
con el anfitrion vivo) es REAL y esta medido; el diseno es construible sin C++. Pero tres piezas estan mal
caracterizadas o cortas y hay que cambiarlas ANTES de H3/H4, no despues: (1) el modelo del azar (el "consumidor por
reloj" no es un reloj, es el generador de PRESENTACION sin sellar mas ladridos; `Battle` no se sella y nace de
`Rules`; la semilla de la infestacion se regenera al cargar), (2) la reparacion (sin puntos de reparacion definidos,
sin cortacircuitos, y con un coste real que no son 22 s sino "una carga de campana" por jugador), y (3) el pueblo
P2, que saca el pueblo del juego y lo mete en una ventana aparte: no es lo que el dueno pidio. Ademas hay tres
bloqueos operativos para las maquinas de los amigos que el plan no mira hasta H5 (aislamiento del perfil con
OneDrive, DLC instalados, antivirus) y el objetivo principal del dueno (DLC + mods) no tiene puerta de validacion
antes de entregar.

### Lista de lo que BLOQUEA o exige CAMBIAR (una linea cada uno; detalle en las secciones 2-6)

| Id | Gravedad | Seccion de la v2 | Hallazgo |
|---|---|---|---|
| B-1 | BLOQUEA (H4; afecta H3) | 3.3, 3.4, §2 fila 2, §8.1 | El riesgo "cruce por reloj" esta mal descrito: es el ladrido de empezar/parar de andar (5 % en el generador de PRESENTACION, que no se sella ni se guarda) que gasta `Rules`; como el lider anda a mano (varios arranques/paradas) y los demas con una sola pulsacion sintetica, la DIVERGENCIA ES SISTEMATICA, no ocasional. El parche de los 6 sitios ya localizados + sellar el generador de presentacion pasan a ser camino critico de H4, no "medir cada cuanto ocurre". |
| B-2 | BLOQUEA (H5) | 3.1 (c)(d), 3.8 | El aislamiento por `USERPROFILE` falla en silencio si la carpeta Documentos esta redirigida (OneDrive "Known Folder Move", habitual en Windows 11): el juego escribiria en el `Documents\Darkest` REAL del amigo. El lanzador debe comprobarlo y negarse. Solo esta medido en esta maquina. |
| B-3 | BLOQUEA (H3) | 3.3.5, 3.6, H3 | "Reparacion" no define en que punto se repara: la partida en disco del anfitrion refleja la ultima entrada en zona / el ultimo `bs_save`, no "ahora". Si la desincronizacion salta a mitad de pasillo, el reparado aterriza en la entrada de la zona y el anfitrion sigue a mitad: sigue desincronizado. Hay que definir PUNTOS DE REPARACION y que la barrera lleve al anfitrion a uno. Sin cortacircuitos, una causa sistematica (B-1) da un bucle de reparaciones de 30-80 s. |
| C-1 | CAMBIAR | §2 filas 2 y 5 | Dos hechos etiquetados `[MEDIDO]` no lo estan como se afirman: "orden por reloj" (ver B-1) y "la infestacion viaja con el trasplante" (la misma instantanea cargada en A y B da semillas DISTINTAS: se regenera con `rand_s` al cargar). |
| C-2 | CAMBIAR | 3.3.3, 3.3 ultimo parrafo | Lo que se sella: `Rules` solo cubre 11 de las 86 tiradas de un combate; `Battle` (75) no se sella y se SIEMBRA desde `Rules` al crearse (`Battle::Create` lee `g_Rules.estado`): un `Rules` distinto al pisar la baldosa del combate = combate entero distinto, solo reparable por trasplante. Sellar tambien Presentacion (`0x2a35ce8`), Anonimo (`0x2aa4478`) y, cuando se verifique en vivo, `Battle` (+0x2f8) y el de la incursion (`g_pRaid+0x4b90`). |
| C-3 | CAMBIAR | 3.3.4, §5 | El "resumen del tramo" no esta definido y el registro NO dice que habilidad ni que objetivo se ejecuto (comprobado en `app-P.log`): el nivel 1 verifica consecuencias, no la decision. Si incluye tiradas de presentacion de `Rules` (ladridos de pueblo con temporizador `float 20,30`, parpadeo de luz), dara falsas desincronizaciones entre maquinas con ritmos distintos. Definir el resumen (que lineas, que generadores) y alinear §5 con `DDCoop.Nucleo`: alli `RAID_COMMIT` lleva `TripletaAzar Previa` (rules, anonimo, incursion: la tripleta de la v1) y `RAID_BARRIER` lleva `TripletaAzar Posterior` + `HashEstado` (u64), no "semillaRules" ni un resumen de registro (`Protocolo\Mensajes456.cs` l.44-116). Ni el documento ni los contratos nombran el generador de PRESENTACION ni `Battle`. |
| C-4 | CAMBIAR | 3.3.2, §4.1, §8.3, H3 | "Validar: ¿es su heroe y su turno?" no tiene fuente: el registro solo da el nombre de CLASE localizado (`check pCurrentBattleActor #1: Medico de la peste`), ambiguo con dos heroes de la misma clase y dependiente del idioma. H3 exige resolverlo (partida tras `bs_save` o memoria via `herramientas\re\vivo.py`, sin verificar en vivo). |
| C-5 | CAMBIAR | 3.3.1, H3 | La interpretacion de la intencion esta validada contra la entrada del propio guion (tecla + clic en la x calculada del actor): es circular. Un humano pulsa iconos, usa mover/pasar/objetos, cambia de habilidad tras elegir objetivo, cancela con boton derecho. Probar con una persona antes de dar por buena la tabla de zonas. |
| C-6 | CAMBIAR | 3.7, 3.2 (control) | "El idioma puede diferir; no se usan plantillas salvo para aserciones" contradice el control actual: `Entrar`, `SalirAlMenu` y `PasarCarga` (el camino de TODA reparacion) usan plantillas de imagen a 1280x720 en espanol (`menu`, `ranuras`, `ranura1_ocupada`, `pausa`). O se sustituyen por deteccion por registro/diseno, o la paridad exige idioma y resolucion. |
| C-7 | CAMBIAR | H3, H5, PLAN E3/A5 | Numeros del plan inconsistentes con lo medido: H3 "reparacion en menos de 40 s" frente a `Entrar` 27-83 s segun carga (LEEME) y ~2,5 min con 229 mods; H5 "cuatro instancias en el laboratorio" frente a la regla 7 del laboratorio (una, dos para gemelas, NUNCA tres). |
| C-8 | CAMBIAR | 3.5, H6, H7 | P1 es relevo de testigo (lo que el dueno descarto, con otro envoltorio). P2 es simultaneo para las personas, pero el pueblo se juega en la ventana compañera y la pantalla nativa pasa a ser un espejo manejado por el robot: hay que decirlo asi y evaluar "P2-bis" (particiones nativas con arriendos, seccion 6), que reutiliza la biblioteca de P1 y los contratos de arriendo/deposito ya escritos. |
| C-9 | CAMBIAR | 3.4 | Faltan ordenes y estados: retirada/abandonar mision (con `retreats_can_fail`), trampa (quien decide desarmar), muerte de heroe (cambio de propiedad), jefes con mecanica propia (Sirena encanta a un heroe: ¿de quien es ese turno?; Bruja con la olla cambia objetivos), Farmstead sin salas (CoM), Patio (CC); y la propiedad de las decisiones de acampada se dice pero no se ordena (una sola pantalla, varios duenos). |
| C-10 | CAMBIAR | §8.2, H5, AGENTS regla 9 | El dueno pesa los DLC y los mods por encima de todo, y la unica medida con mods es "carga con una asercion y 26 s andando"; el plan no tiene puerta de validacion con mods antes de H5, y por orden del dueno se aplazo. Hay que presentarselo como LA puerta de su objetivo, no como una prueba mas. |
| C-11 | CAMBIAR | H2, H5, §7.4, §8.6 | La primera prueba en dos maquinas reales esta en H5. Lo que decide (antivirus, OneDrive, cortafuegos TCP 34333, DLC presentes, ritmo distinto) se puede medir en H2 con un amigo y el guion de gemelas. |

Los tres experimentos que haria primero (detalle en la seccion 8): **X-1** gemelas con el generador de presentacion
distinto, con y sin los 6 parches; **X-3** reparacion con el anfitrion a mitad de pasillo (y a mitad de animacion);
**X-9** la misma instantanea cargada dos veces: ¿cambian `infestation/rng_seed` y el avance de semana?

---

## 1. Que demuestra de verdad cada experimento citado (alcance real contra lo extrapolado)

Columna "Alcance real" = lo que el guion y la evidencia permiten afirmar; "Se extrapola" = lo que la v2 dice o
necesita que sea cierto.

| Hecho de la v2 (§2) | Alcance real (guion / evidencia) | Se extrapola a | Veredicto |
|---|---|---|---|
| Gemelas: misma partida + semilla + ordenes = mismas tiradas y sucesos | `guiones\gemelas.py`, `evidencia\gemelas-20261004\`: UNA pasada por tramo (entrar 187 tiradas, pasillo 55, combate 55, 40 s quietas 0), misma maquina, mismo guion en dos hilos, pasillo sin sucesos, combate de dos esqueletos, 3 acciones. Limites escritos en AGENTS.md del laboratorio §4 ("sin trampas, curiosidades, hambre ni acampada, sin esperas largas"). | 3.3: "determinismo sellado (medido igual en todos los ensayos)"; 3.3 ultimo parrafo: "`Battle` no hace falta sellarlo". "Todos los ensayos" son 4-5 pasadas del MISMO combate desde la MISMA instantanea. | Se sostiene como prueba de concepto; NO como garantia para combates largos, aflicciones, jefes, mods. La v2 lo reconoce en §1; §3.3 lo olvida. |
| El orden de tiradas de `Rules` depende del reloj real en los pasillos | `guiones\velocidad.py` + `comparar_trazas.py`: con x8 dos tiradas cambiaron de dueno. PERO `investigacion\re\azar\INFORME.md` §0.1 lo explica: no es un reloj, es `str_bark_startmoving/stopmoving` (5 %, tirado en `g_Presentacion`, callado) que, si sale, elige el heroe con `Rules.int_range(4)`; los "6 s" eran el `plazo=6.0` del guion. | 3.4 y §7.3: "riesgo abierto... medir cada cuanto ocurre antes de decidir si el parche es obligatorio". | NO se sostiene tal como esta escrito (ver B-1). El mecanismo real es peor para el diseno (depende del estado de un generador sin sellar y del numero de arranques/paradas, que difiere entre el lider manual y los robots) y mejor para la solucion (hay 6 sitios de parche ya localizados en `herramientas\re\nombres_azar.json`: `parche.ladrido_andar`, `ladrido_retroceder`, `antorcha_50/25/0`, `ladrido_ataque_monstruo`, y la direccion de `g_Presentacion` para sellarlo). |
| Estado de `Rules` en RVA `0x2aa4458`, se lee y se escribe | `azar_en_memoria.py`, prueba B de `DDCoop.Juego` (1422014746 = 1234567 x 16807 mod 2^31-1; 33 tiradas en cadena); firma `azar#g_Rules.estado` por constructor. | — | Bien fundado. |
| `Rules` no se guarda; el combate si, con `Battle` | `comparar_partidas.py`; `resincronizar.py --en-combate` (continua en `bs_turn_select_skill`, 49 tiradas y 132 sucesos iguales). | 3.3: con la partida basta para `Battle`. | Se sostiene PARA EL TRASPLANTE. No para el sellado: en el combate del espejo, 75 de 86 tiradas son de `Battle` y `semillas_antes` de `Rules` es IGUAL en los turnos 1-2 y 3-5 (`espejo-20261005-054304\informe.json`): el sellado de `Rules` apenas interviene dentro del combate. El experimento `--perturbar` perturbo solo `Rules`: no demuestra que una deriva de `Battle` se detecte ni se corrija (C-2). |
| Infestacion (CC) y eventos de pueblo con semilla propia guardada: "viajan con el trasplante" | `comparar_partidas.py` sobre gemelas desde la MISMA instantanea: `progression/infestation/rng_seed` 1524126222 en A y 1109739059 en B (RESULTADOS, AGENTS §4); `investigacion\partidas\INFORME.md` l.326: "cambia a menudo"; RE `azar\INFORME.md` §0.4: `rand_s` en `Progression::System::Load` [EXE 551a8c] y en eventos de pueblo [EXE 53b273]. | §2 fila 5 `[MEDIDO] (viajan con el trasplante)`. | NO se sostiene: la semilla se REGENERA al cargar, luego el trasplante no la sincroniza. El diseno sobrevive porque el avance de semana lo ejecuta UNA maquina y se trasplanta el resultado (3.5 ultimo parrafo), pero hay que reetiquetar y enumerar que consume esas semillas fuera del avance de semana (X-9). `town_event/rng_seed` si era constante (756673728) en las copias: distinto comportamiento, misma etiqueta. |
| Partida editada con DSON se acepta | E0: un valor, mismo tamano. | 3.5 P2/P3, E10 (sustituir heroe), `[DECISION]` de trasplantes por subarbol en v1 3.3. | Se sostiene para el trasplante por COPIA DE FICHEROS (lo que usa la reparacion). La cirugia por subarbol (E10, "traigo mis heroes") sigue sin probar; la v2 lo dice en §8.5. |
| Trasplante a otra instancia en ~22 s, tambien en combate | `resincronizar.py`: 22,3 s y 23,4 s, UNA pasada cada uno; misma maquina (copia local de 213 KB); P quieto en un estado de reposo (tras botin / en `bs_turn_select_skill` + 1,5 s + disco quieto); sin mods; `Entrar` 30 s en la prueba B de `DDCoop.Juego` y "de 27 a 83 s segun la carga del PC" (LEEME, "Lo que NO esta probado"); con 229 mods la carga de campana tardo ~2,5 min tras saltar una asercion. | §1 "~22 s"; H3 "menos de 40 s"; 3.3.5 "la partida no muere". | Se sostiene el MECANISMO; NO el numero. Coste honesto: "una salida al menu + una carga de campana en la maquina mas lenta, con todos esperando" (30-80 s vanilla; minutos con la campana del dueno). Y solo esta probado con el anfitrion en un punto de reposo (B-3). |
| `app.log` como verdad observable y detector | `RegistroDelJuego` (297 tiradas y 182 sucesos, igual que `comparar_trazas.py`). COMPROBADO en `app-P.log` del espejo: entre `bs_turn_select_targets` y `bs_turn_do_skill` NO hay linea con la habilidad ni el objetivo; el actor en curso sale como `check pCurrentBattleActor #N: <clase localizada>`. | 3.3.4 "resumen del tramo"; 3.3.5 "si una aplicacion no se ejecuta (no dice `bs_turn_do_skill`)"; §4.1 "cada control sabe que heroe actua". | Se sostiene como detector de CONSECUENCIAS; no verifica la decision aplicada (C-3) ni identifica al actor (C-4). |
| Entrada: todo por `SDL_PollEvent`; inyectar, retener, anotar | `plataforma_porteria.py` 12/12; prueba A de `DDCoop.Juego`; `Entradas.cs` anula tipos 0x300-0x303, 0x400-0x403, 0x600-0x7ff cuando esta cerrada y deja pasar los de ventana. | 3.3.1 "porteria por zonas" (pendiente, lo dice). | Bien fundado. Nota: con la porteria cerrada se anula tambien el MOVIMIENTO del raton (0x400); la v2 quiere dejarlo pasar: cambio pendiente en el agente, no medido. |
| Ejecutable sin Steam: PlayFab no, varias instancias, DLC todos, mods locales | Evidencia 13/14 (DLC al crear campana), sonda de 3 mods, copia de la campana real cargada una vez. | 3.1 "DLC y mods locales funcionan"; §1 "ha cargado una copia de la campana real". | Se sostiene con matices: "todos los DLC" = todos los INSTALADOS en `dlc\` (no comprueba propiedad: los amigos tienen que tener los DLC instalados; la paridad debe exigirlo); mods: 3 mods en una sonda; 229 mods: una carga, 26 s andando, 19.396 lineas `[ERROR]` de datos, una asercion; JUGAR con mods: sin medir y aplazado por el dueno. |
| Aserciones activadas en el ejecutable sin Steam | Una, cargando la campana real; se ve solo en pantalla (plantilla `assert`). | 3.1 (a): "el lanzador debe detectarlas y saltarlas solo"; "una asercion a mitad de partida es una pausa en ESE jugador". | Se sostiene como riesgo; la deteccion por imagen depende de resolucion/idioma (C-6) y la frecuencia jugando es desconocida (C-10). |
| Espejo de combate (Fases 5-6) | `espejo_de_combate.py` + prueba C: UN combate (dos esqueletos), 6 turnos, misma maquina, el MISMO guion mueve P y Q, "jugador" = tecla + clic en la x calculada, solo habilidades 1-4 sobre monstruos/cadaveres, sin mover/pasar/objetos/curas/aliados, sin aflicciones ni muertes de heroe, `Battle` sin sellar, `azar_ya_coincidia=true` en los 6 turnos de la pasada base (el sellado no corrigio nada ahi; si en `--perturbar`). | §1 "el nucleo del cooperativo de mazmorra y combate esta DEMOSTRADO en pequeno". | Se sostiene literalmente ("en pequeno"). La frase "un unico camino de codigo" es cierta; "lo que confirma una accion se retiene y se anota... el control interpreta" esta validado contra entrada sintetica (C-5). |
| Entrada cruda para andar | `espejo_crudo_andar.py`: 8/8 tramos de 1,2 s, mismo PC. | 3.4 usa ordenes con sentido (`ANDAR_HASTA(zona, baldosa)`): correcto. | Bien fundado; el diseno ya no depende de ello. |
| Lienzo 1920x1080, escala uniforme 16:9 | `interfaz\INFORME.md` §2: validado a 1280x720 y 2560x1440; "con otra proporcion NO hay medida"; §8: sin captura las pantallas de actividades, herreria, gremio, pergaminos de curiosidad, acampada, ficha, abalorios, distritos. | 3.7 "la ventana debe ser 16:9 (el lanzador la fija)"; 3.4/3.5 operaciones de pueblo y mazmorra por puntos de diseno. | Se sostiene para lo validado; las pantallas que mas usara el pueblo (P1/P2) y la acampada no tienen modelo validado aun. |

---

## 2. Decisiones 3.1 a 3.8, una a una

### 3.1 Tiempo de ejecucion (ejecutable sin Steam, raiz espejo, perfil propio) — SE SOSTIENE CON CAMBIOS

- Bien fundado: no inicializa PlayFab, varias instancias con `-enet_mp`, DLC instalados, mods locales, la campana real
  nunca se toca (regla por construccion). Evidencia: AGENTS lab §3.1 y §4, EXPERIMENTOS E16, "Mods sin Steam".
- **B-2 (BLOQUEA H5)**: el aislamiento vive en que `SHGetFolderPathW(CSIDL_PERSONAL)` expande
  `%USERPROFILE%\Documents` (AGENTS lab §3.1 "Aislamiento de partidas", `herramientas\carpeta_documentos.py`,
  medido en ESTA maquina). En una maquina con Documentos redirigidos a OneDrive (valor absoluto en
  `HKCU\...\User Shell Folders\Personal`), cambiar `USERPROFILE` no cambia nada y el juego escribiria en el
  `Documents\Darkest` real del amigo (donde el ejecutable sin Steam y, sin nube, el de Steam guardan). Cambio: el
  lanzador lee esa clave y, si no contiene `%USERPROFILE%`, se niega y lo explica; y en el primer arranque
  comprueba que `persist.options.json` aparece bajo el perfil cooperativo y NO bajo el real antes de hacer nada mas.
  Es un [PLAUSIBLE] fuerte (mecanismo documentado de Windows); el coste de comprobarlo es diez lineas.
- **CAMBIAR (3.1 d)**: "cada jugador necesita el juego instalado" debe decir "y los MISMOS DLC instalados en
  `dlc\`": el ejecutable sin Steam ofrece lo que hay en la carpeta, no lo que se posee; la paridad (3.7) ya lo cubre
  si "DLC presentes" significa carpetas presentes en cada maquina. Que se diga en la primera pantalla del producto.
- **C-10**: las aserciones "a mitad de partida" con la campana del dueno son el riesgo numero 2 de §7 y no hay
  ninguna medida jugando. Con 19.396 errores de validacion de datos, que salga UNA asercion en la carga y ninguna
  en 26 s no permite extrapolar a una mision. Como el dueno ha aplazado las pruebas con mods, hay que proponerselo
  como "la puerta de tu objetivo principal" (seccion 8, X-4), no como una prueba de laboratorio mas.
- MEJORA: `-disablesteam` en el ejecutable de Steam (sin aserciones) sigue siendo la alternativa barata si las
  aserciones resultan frecuentes; pedir el permiso YA, con el guion y la medida de seguridad escritos (copiar
  `userdata` antes, Steam cerrado, `-profile` a una ranura vacia), para no bloquearse en H5.

### 3.2 Componentes (App / Demonio / Juego / Agente) — SE SOSTIENE

- Separacion correcta y ya cableada (`DDCoop.Nucleo` contratos; `DDCoop.Juego` probado contra el juego; agente
  probado). Nada que objetar al reparto.
- CAMBIAR (pequeno): el agente debe exponer leer/sellar TODOS los generadores conocidos (C-2) y no solo `Rules` via
  `escribir`; y atender las cuatro peticiones del LEEME ("Cambios que se piden en el agente": eventos de ventana en
  `Nuestros`, orden `foco`, esperas en `secuencia` durante cargas, `azar` con RVA dentro). La trampa 2 del LEEME
  (teclas ignoradas sin foco) es relevante en casa de los amigos: alli alguien SI cambiara de ventana a mitad de
  una secuencia sintetica.
- MEJORA: la "superposicion fina siempre encima del juego" se puede retrasar: una ventana compañera al lado del
  juego (WinForms, sin transparencia) da lo mismo para turno y testigo y evita el trabajo de ventana por capas sobre
  OpenGL a pantalla completa.
- SOSPECHA S-1: `CreateRemoteThread` + memoria ejecutable + `hostfxr` en el arranque (PLATAFORMA.md, limites) es el
  patron con mas falsos positivos de antivirus; Defender no intervino aqui. Medirlo en la maquina de un amigo en H2
  (C-11), no en H5.

### 3.3 Combate (lockstep por decisiones con azar sellado) — SE SOSTIENE CON CAMBIOS

El bucle intencion -> commit -> aplicacion por sintesis -> resumen -> reparacion es correcto y esta demostrado en
pequeno. Los cambios:

1. **C-2 Que se sella.** Hoy solo `Rules`. Hechos: (a) `Battle::Create` [EXE 0x588750] lee `g_Rules.estado` y
   resiembra `this+0x2f0` (`nombres_azar.json`): el valor de `Rules` en el instante de pisar la baldosa que lanza el
   combate decide TODO el combate; (b) en el combate del espejo 75/86 tiradas son de `Battle`; (c) hay un generador
   de PRESENTACION global (`g_Presentacion`, RVA `0x2a35ce8` [EXE], sembrado desde `Rules` en `Darkest::Start`, ni
   sellado ni guardado) del que dependen los ladridos, y varios ladridos eligen al heroe con `Rules` (sitios
   MIXTA/PRESENTACION de `TABLA.nosteam-25463639.md`: `Party_heroe_al_azar` 5e7ce0, `LightTorchOverlay::Render`
   762400, 594e91); (d) el generador anonimo (`0x2aa4478` [EXE]) tampoco se sella (1 tirada vista en las gemelas;
   consumidores sin identificar); (e) existe un generador de la INCURSION (`g_pRaid+0x4b88`, `azar_battle.py`) sin
   caracterizar. Cambio: sellar en cada commit el conjunto {`Rules`, `Presentacion`, `Anonimo`} (12 bytes, mismo
   mecanismo ya probado) y, cuando `vivo.py`/firmas lo verifiquen en vivo, {`Battle`, `Incursion`}. Mientras
   `Battle` no se pueda sellar, el plan debe decir que una deriva de `Battle` SOLO se repara por trasplante.
2. **B-1 Los ladridos al andar.** Con el modelo real (RE §0.1), la divergencia no es "ocasional por reloj": el lider
   anda a mano (pulsa y suelta varias veces por pasillo: cada arranque y cada parada tira 5 % en Presentacion y, si
   sale, 1 tirada de `Rules`), los demas ejecutan `ANDAR_HASTA` con UNA pulsacion sintetica. Numero y momento de
   los consumos de `Rules` difieren POR DISENO. Y ese `Rules` es el que siembra `Battle` al llegar al combate (1) y
   el de `hallway_stress` por baldosa (RE §0.2: regla de juego, 30 %/55 %). Cambio: los 6 parches "usar
   presentacion" ya localizados (`nombres_azar.json`, `parche.*`) + sellado de `g_Presentacion` pasan al camino
   critico de H4 (y conviene tenerlos en H3, porque el e2e de H3 llega al combate andando). La v2 dice "cuando la
   ingenieria inversa diga cual es": ya lo dice; falta verificarlo en vivo (X-1).
3. **C-3 El resumen del tramo.** Definirlo: que lineas (estados `bs_*`, `Chance/Roll to hit`, muertes, `Loot:
   Rolled`, `Moved onto areatile`, `move to area`, `Narration`...), que generadores (tras los parches, todos; antes,
   excluir los sitios PRESENTACION de la tabla de RE para no disparar reparaciones falsas con `float 20,30` del
   pueblo o el parpadeo de luz), y que el resumen NO puede comprobar la habilidad ni el objetivo aplicados (el
   registro no los escribe: comprobado): una aplicacion equivocada se ve por sus consecuencias, uno o dos estados
   despues. MEJORA: leer de memoria la habilidad y el objetivo seleccionados en el momento del clic de confirmacion
   (tema `objetos`), que ademas sustituye la interpretacion por coordenadas (5). Contratos: `MsjIncursionConfirma`
   lleva `TripletaAzar Previa` (3 x u32) y `MsjIncursionBarrera` lleva `TripletaAzar Posterior` + `HashEstado`
   (`Mensajes456.cs`); la v2 §5 dice "semillaRules" y "resumen del tramo de registro". Decidir UNA forma: propongo
   que el commit lleve el CONJUNTO de generadores sellables (hoy 3, luego 5) con version de esquema, y que la
   barrera lleve el conjunto posterior + un hash del resumen de registro definido (el `HashEstado` de la v1 exigia
   desplazamientos de `Hero`/`Actor` que no hay; el hash del resumen sale gratis).
4. **C-4 Actor en curso y validacion de propiedad.** `RAID_TURN_GRANT {actorUid, dueno}` necesita el `uid`. El
   registro solo da `check pCurrentBattleActor #N: <nombre de clase localizado>` (ambiguo con dos heroes de la
   misma clase; cambia con el idioma). Candidatos: la partida tras `bs_save` (el juego guarda antes de preparar el
   turno siguiente; `estado_partida` ya lee "iniciativa") o la memoria (`herramientas\re\vivo.py --breve` dice "a
   quien le toca", `[EXE]` sin verificar). H3 no es aceptable sin esto (su criterio es "heroes repartidos").
5. **C-5 Interpretacion de la intencion.** El PoC interpreta `tecla_abajo:31..34` + `boton_abajo:1:x,y` y valida
   contra lo que el propio guion mando: circular. Antes de la tabla de zonas, un humano (el dueno) juega 5 turnos
   en P con raton solo, con mover, pasar, un objeto y una cura, y se mira que anota `vistos` y que sale de
   `interpretar`. Barato (X-10) y decide cuanta "porteria por zonas" hace falta.
6. **B-3 / C-7 Reparacion.** Definir: (a) PUNTOS DE REPARACION (entrada en zona, `bs_turn_select_skill` tras un
   `bs_save`, pueblo en reposo) y que la barrera espere a que el anfitrion este en uno (si la divergencia salta a
   mitad de pasillo, el anfitrion termina el pasillo o vuelve a la sala y entonces publica); (b) cortacircuitos: mas
   de N reparaciones por mision o dos seguidas por la misma causa -> parar, exportar trazas A/B (`comparar_trazas`)
   y pasar a un modo degradado (trasplante en cada inicio y fin de combate, que es caro pero determinista); (c)
   atribucion: quien difiere del anfitrion y en que generador/linea primera; (d) el numero honesto del coste
   (seccion 1, fila del trasplante) y el hecho de que con 4 jugadores manda la maquina mas lenta. Tambien: la
   reparacion a mitad de combate solo esta probada con el anfitrion parado en `bs_turn_select_skill`; en
   `bs_turn_presentation` o `bs_after_turn_*` la partida en disco va por detras de la memoria.
7. **S-2 (SOSPECHA)**: AGENTS lab §6.1: a los 32 s quieto en un pasillo el juego corto la entrada
   (`m_IsInputActive=0`) tras una linea `cursor (event.edit.start)` (que se asocia a cambio de foco). Si fuera un
   corte por inactividad, cada barrera de reparacion (>= 22 s con los demas quietos) lo dispararia en los que
   esperan. Hay que saber que fue antes de que las barreras largas sean rutina.
8. Turnos de monstruo por determinismo de `Battle` y `GetNetworkAISelectSkill` como mejora: razonable. Pero notese
   que el determinismo de `Battle` esta medido con un combate y en una maquina; E12 (otra CPU) sigue sin hacer y
   la v1 lo llamaba "bloqueante duro si falla" (R4). C-11 lo adelanta a H2.

### 3.4 Mazmorra fuera de combate (testigo de lider, ordenes con sentido) — SE SOSTIENE CON CAMBIOS

- La idea (ordenes con sentido verificadas por registro, no entrada cruda) es la correcta y `espejo_crudo_andar`
  la apoya.
- **B-1** (arriba): el "riesgo abierto" es sistematico con el lider andando a mano; parche + sellado de presentacion
  son requisito de H4.
- **C-9 Ordenes y estados que faltan**: `RETIRARSE_DE_MISION` / `ABANDONAR` (con `retreats_can_fail` en
  `persist.game.json`: tirada); `TRAMPA(desarmar con heroe X)` (¿decide el lider o el dueno del heroe que la pisa?);
  muerte de un heroe (no es orden, pero `OWNERSHIP_SET` debe reaccionar y la App avisar); `BOTIN` con arrastres
  dentro del inventario (apilar, tirar: verificar por la partida, no por el registro); pergaminos de curiosidad con
  objeto (listado, pero sin modelo de pantalla validado: `interfaz\INFORME.md` §8.1); acampada: la v2 dice que las
  habilidades de campamento las decide el dueno del heroe, pero es UNA pantalla con un solo cursor: hace falta el
  testigo por accion de campamento o un orden fijo por ranura; emboscada tras acampar y pesadilla de la Rompescudos
  (combate forzado al acabar de acampar: automatico, pero el resumen debe cubrirlo); jefes: Sirena (encanta a un
  heroe: durante ese turno el heroe es monstruo: `RAID_TURN_GRANT` debe tratarlo como turno de monstruo), Bruja
  (un heroe "en la olla" cambia de posicion/objetivo: las coordenadas de `PosicionEnPantalla` cambian), Coleccionista,
  Profeta (bancos como objetivos), Carne (reordena); Patio de CC (mapas enormes, salas con puertas cerradas e
  invitaciones); Granja de CoM (modo sin salas: las ordenes `IR_A_SALA`/`ANDAR_HASTA` no aplican; oleadas).
- Antorcha: `LightTorchOverlay::Render` tira `Rules` al cruzar 50/25/0 (en una funcion de PINTADO, TABLA 762400):
  con el parche pasa a presentacion; sin el, el momento del cruce depende del fotograma. Otro argumento para B-1.
- SOSPECHA S-3: `vista_mazmorra_parpadeo_de_luz` (TABLA 5ad4c0: `normal` + `float(-m,m)` de `Rules`, TEMPORIZADO
  por dt, depende de antorcha y velocidad; "no visto en los registros") seria un consumidor de `Rules` por reloj de
  verdad en la mazmorra, no cubierto por los 6 parches. Las gemelas fueron con antorcha 70-100. Medir con antorcha 0
  (X-2) antes de H4.

### 3.5 Pueblo por etapas — VER SECCION 6 (C-8)

### 3.6 Partida compartida y sesiones — SE SOSTIENE

- Correcto y coherente con la v1 (3.2, 3.4). Cada inicio de sesion = trasplante = una carga para todos: decirlo.
- CAMBIAR (pequeno): "un jugador caido cede sus heroes al anfitrion hasta que vuelve": su juego sigue vivo con la
  porteria cerrada y su registro se queda atras; la vuelta ES una alta en curso (barrera + blob + entrar). Decirlo
  para que la App no prometa "reconexion sin carga".
- Blob = `profile_N` entero (213 KB en `ruinas-entrada`): bien; el transporte por ZeroTier es despreciable frente a
  la carga. `profile_9` (Circus) no se toca: correcto.

### 3.7 Paridad y actualizaciones — SE SOSTIENE CON CAMBIOS

- La huella (exe, DLC, mods y orden, contenido, opciones que cambian reglas) y la regla de "exactamente una
  coincidencia" de firmas son solidas (v1 3.10 + `herramientas\re\firmas.py`).
- **C-6**: contradiccion con el control actual (plantillas de imagen en espanol a 1280x720 en `Entrar`,
  `SalirAlMenu`, `PasarCarga`, `SaltarAsercion`; AGENTS lab §3.4: "rehacerlas si cambia la resolucion o el
  idioma"). Opciones: (a) deteccion sin imagen: menu = `Music - 0.000001` + plazo; ranuras = leer `persist.game.json`
  de la ranura; pausa = `DungeonController: m_IsInputActive=0` tras `esc`; aserciones = buscar la forma desde el
  agente (la v2 ya lo pide); (b) exigir idioma y resolucion en la paridad y generar las plantillas por maquina en
  el primer arranque. Hay que elegir antes de H5.
- CAMBIAR: anadir a la paridad las OPCIONES DE ARRANQUE (el dueno usa `-disable_monster_pre_loading`; `-randomseed`
  comun; nada de `-enabledebuginput` en produccion) y los ficheros de diseno EFECTIVOS (con mods) para `mapa_ui`:
  un mod de interfaz que mueva un boton rompe las operaciones de los demas si no lo tienen (la paridad exacta lo
  evita; que la App lo explique con ese ejemplo).
- MEJORA: el "escaner del Gestor de Mods" ya calcula el `effective_overlay_hash` (v1 3.10.5): usarlo tal cual.

### 3.8 Seguridad — SE SOSTIENE

- Correcto. Anadir: la campana del laboratorio lleva `arena_mp` activado (AGENTS lab regla 10): el edificio del
  Circus existe en el pueblo; en P1/P2 el robot no debe pulsarlo nunca (lista negra de puntos). Y el aviso del
  UDP 33333 abierto en todas las interfaces debe salir en la App (el lanzador no puede cerrarlo).

---

## 3. Hitos H1 a H8

| Hito | Veredicto | Motivo y cambio |
|---|---|---|
| H1 control en C# | Se sostiene | Ya hecho en lo esencial (LEEME: 23 + 4 pruebas). CAMBIAR: incluir el porte de `resincronizar.py` y del control `--perturbar --sin-sellar` (hoy "no portado"), y el sellado del conjunto de generadores (C-2). |
| H2 dos juegos por TCP | Se sostiene con cambio | **C-11**: hacer aqui la primera prueba en DOS MAQUINAS reales (un amigo por ZeroTier) con lo que ya existe: lanzador + gemelas por red. Decide antivirus, OneDrive (B-2), cortafuegos, DLC presentes, ritmos distintos (E12) y "no conecta" por adaptador, que son los fallos que matan la primera sesion real y hoy estan en H5. |
| H3 combate cooperativo | Se sostiene con cambios | C-4 (actor en curso) y C-5 (intencion humana) son prerrequisitos de "heroes repartidos". C-7: "reparacion en menos de 40 s" -> "una carga de campana" o medir `Entrar` en la maquina de referencia. La desincronizacion provocada debe tocar `Battle` (aplicar una accion distinta en Q, o perturbar `Battle` cuando se localice), no solo `Rules`: es el generador que decide el combate. El "combate entero" debe incluir cura/aliado/mover/pasar/objeto, una muerte y una afliccion (instantanea con estres alto), o seguira siendo dos esqueletos. |
| H4 mision cooperativa | Se sostiene con cambios | **B-1** y S-3 como dependencias (parches + sellado de presentacion verificados en vivo). El e2e debe correr P a x1 y Q a x2 (`-enabledebuginput` + flecha arriba: medido) para simular ritmos distintos sin segunda maquina; e incluir curiosidad, trampa, hambre, acampada y una retirada. **B-3**: puntos de reparacion definidos antes. |
| H5 primera version jugable | Se sostiene con cambios | C-7: "4 instancias" choca con la regla 7 del laboratorio (NUNCA tres con Zomboid vivo): 2 instancias + la maquina de un amigo, o 3 solo con Zomboid parado y permiso. B-2 y C-6 antes de que un amigo lo ejecute. C-10: "importar campana (copia)" es el primer contacto del producto con los 229 mods: la puerta X-4 va ANTES. "Pueblo en manos del anfitrion": decir que los demas pasan por una carga en cada embarque y cada vuelta. |
| H6 pueblo P1 | Se sostiene (como etapa) | Es relevo de testigo; vale como escalon porque entrega la biblioteca de operaciones de pueblo, que P2-bis y P2 necesitan igual. Avance de semana por trasplante = una carga para 3 jugadores cada semana: decirlo. `interfaz\INFORME.md` §8: las pantallas de actividades/herreria/gremio/distritos no tienen modelo validado: L-pueblo es mas largo de lo que parece. |
| H7 pueblo P2 | No se sostiene como "pueblo simultaneo" sin matiz | Ver seccion 6. Evaluar P2-bis; si se mantiene P2, redactar la entrega como "gestion simultanea del pueblo desde la ventana compañera; la pantalla del juego es un espejo". |
| H8 presencia, multi-expedicion | Se sostiene | Barato porque los contratos ya existen (`EXPED_*`, `PRESENCE`). Nada que cambiar; no adelantarlo. |

---

## 4. Modos de fallo no tratados que aparecerian en H3-H8

Ordenados por gravedad. Para cada uno: mecanismo, evidencia y que hacer.

| Id | Gravedad | Hito | Modo de fallo | Evidencia / mecanismo | Que hacer |
|---|---|---|---|---|---|
| F-1 | BLOQUEA | H4 (H3) | Ladridos al empezar/parar de andar gastan `Rules` segun el estado del generador de presentacion y el numero de arranques/paradas (lider manual frente a robots). | RE `azar\INFORME.md` §0.1 [EXE 73b0f4..5e7d3b] + [MEDIDO en `raices\A\app-20261005-044447.log`]. | Parches `parche.ladrido_*`/`antorcha_*` + sellar `g_Presentacion`; verificar con X-1. |
| F-2 | CAMBIAR | H3-H6 | Consumidores de `Rules` TEMPORIZADOS: pueblo (`RosterList::RandomBark` float 20,30 [MEDIDO], `efecto_de_panel_actualizar`), mazmorra (`vista_mazmorra_parpadeo_de_luz`, dt, no visto). Con sellado por orden son inocuos en el pueblo, pero el resumen (C-3) los vera como diferencias y, en la mazmorra, pueden caer entre un sellado y una tirada de regla. | TABLA 697ac0, 784870, 5ad4c0. | Excluir del resumen los sitios PRESENTACION hasta parchearlos; medir X-2 (antorcha 0, 60 s). |
| F-3 | CAMBIAR | H3 | `Battle` sin sellar y sembrado desde `Rules`; una deriva de `Battle` no se corrige con el sellado actual y la deteccion solo la ha visto en `Rules`. | `espejo` informe: 75/86 tiradas `Battle`; `Battle::Create` [EXE 0x588750]. | Localizar `Battle+0x2f8` en vivo (X-5); mientras tanto, documentar "solo trasplante". |
| F-4 | SOSPECHA | H4 | Generador de la incursion (`g_pRaid+0x4b88`) y generador anonimo (`0x2aa4478`): consumidores sin identificar. | `azar_battle.py`; gemelas: 1 tirada "anonimo". | Sellar el anonimo (4 bytes, gratis); caracterizar el de incursion en la RE. |
| F-5 | SOSPECHA | H4 | `sub_576210` y `sub_5d72a0` tiran `Rules` desde `Darkest::UpdateLogicInternal` (tic de logica): "sin mirar". Si dependen del tiempo, son otro reloj. | TABLA (SIN CLASIFICAR). | Pedir a la RE que los clasifique antes de H4. |
| F-6 | CAMBIAR | H3-H8 | Reparacion con el anfitrion fuera de un punto de reposo (mitad de pasillo, `bs_turn_presentation`, dialogo abierto): la partida en disco no es "ahora". | `resincronizar.py` solo prueba P parado y con disco quieto. | B-3: puntos de reparacion; X-3. |
| F-7 | CAMBIAR | H3-H8 | Bucle de reparaciones por causa sistematica; sin atribucion ni limite. | Diseno 3.3.5. | Cortacircuitos + modo degradado + trazas A/B. |
| F-8 | CAMBIAR | H3 | Decision aplicada distinta de la intencion en UNA maquina (coordenadas, animacion, foco perdido) y no detectable hasta sus consecuencias. | `app-P.log`: sin linea de habilidad/objetivo. | C-3; MEJORA de lectura de memoria. |
| F-9 | CAMBIAR | H3-H5 | Estados de la interfaz que la sintesis no cubre: dialogo de curiosidad con objeto, botin con arrastres, acampada (una pantalla, varios duenos), pesadilla de Rompescudos, emboscada, retirada fallida, muerte, aflicciones con act-out que cambian el objetivo elegible, jefes que mueven heroes (Bruja, Sirena, Carne), Patio y Granja. | `interfaz\INFORME.md` §8; `partidas\INFORME.md` l.482 (sin cubrir: aflicciones, acampada, botin en cola, jefes, CC). | C-9: enumerarlos en 3.4 con quien decide y como se verifica cada uno; instantaneas de laboratorio en acampada, jefe, Patio y Granja (baratas: la campana es vanilla con DLC). |
| F-10 | CAMBIAR | H3 | Teclas sueltas de los que no actuan (`esc` abre la pausa y corta la entrada; `tab` oculta el mapa; `space` coge botin) ejecutadas en SU juego a destiempo. | `Entradas.cs`: con la porteria cerrada se anulan; con "porteria por zonas" (3.3.1) hay que usar lista BLANCA (solo movimiento del raton), no lista negra. | Decirlo en 3.3.1. |
| F-11 | CAMBIAR | H5 | Foco: el juego ignora teclas sin foco hasta `FOCUS_GAINED` (LEEME trampa 2). Un amigo que cambia de ventana durante una secuencia sintetica la rompe. | [MEDIDO sintoma]. | Las operaciones ya verifican por registro y reintentan: convertirlo en regla general (ninguna receta sin confirmacion). |
| F-12 | CAMBIAR | H5 | Aserciones a mitad de partida con mods: frecuencia desconocida; deteccion solo por imagen. | EXPERIMENTOS "Campana real". | X-4; deteccion desde el agente. |
| F-13 | BLOQUEA | H5 | Perfil real del amigo pisado por OneDrive KFM. | Ver B-2. | Comprobacion en el lanzador. |
| F-14 | SOSPECHA | H3+ | Corte de entrada a los 32 s quieto (S-2). | AGENTS lab §6.1. | Repetir `reloj_del_azar.py` 60 s sin tocar el foco y mirar si vuelve. |
| F-15 | CAMBIAR | H3+ | Usar nombres del registro como identificadores: estan LOCALIZADOS (`Medico de la peste`) y se repiten. | `app-P.log`. | Solo `guid` (RERANK-POS) y `uid` (partida); nunca texto. |
| F-16 | CAMBIAR | H2+ | Latencia y 4 jugadores: cada accion espera al mas lento (animacion + carga de CPU) y la barrera de reparacion espera a todos; una maquina en asercion o en carga larga congela a las otras tres sin aviso. | Diseno 3.3.4-5; `JUGADOR_EN_PAUSA` existe en §5 pero no en los contratos (grep). | Anadir el mensaje a `Nucleo` y un plazo con aviso en la App ("esperando a Luis: cargando"). |
| F-17 | MEJORA | H6+ | Avance de semana por trasplante: carga para N-1 jugadores cada semana; con mods, minutos. | Seccion 1 (trasplante). | Decirlo; medir con X-4. |

---

## 5. DLC: estado y azar propio que el diseno no nombra

El dueno pesa los DLC mas que los mods. La campana del laboratorio los lleva todos (`persist.game.json`: `arena_mp,
musketeer, duelist, fires_edge, runaway, crimson_court, districts, flagellant, shieldbreaker, color_of_madness`), pero
las instantaneas son Ruinas nivel 1 y pueblo semana 1: NINGUN experimento ha pisado una mecanica de DLC. Lo que
cada DLC introduce (campos vistos en los ficheros de `instantaneas\ruinas-entrada\profile_0`, nombres [FICHERO]):

| DLC | Estado o azar propio | ¿Lo nombra la v2? | Riesgo para el diseno |
|---|---|---|---|
| Crimson Court | `progression/infestation/{rng_seed, sequence_element_id, number_of_weeks_*}` (semilla REGENERADA al cargar, C-1); `campaign_mash/additional_mash_disabled_infestation_monster_class_ids`, `roaming_*` (el Fanatico y los chupasangres en mazmorras normales: se materializan en el mapa al embarcar: viajan con el blob); maldicion por heroe (ansia/sed: act-outs al empezar turno = `Behaviors::Combat_StartTurn`, `Rules`, deterministas); Patio (mapas grandes, invitaciones `collect_the_invitation`, salas cerradas); objetos de sangre. | Solo la infestacion (y mal etiquetada). | Medio. Lo cubre "avance de semana por trasplante" + sellado, PERO hace falta una instantanea en el Patio y otra con un heroe maldito para que H4 lo pise. |
| Districts | Compras (`build_a_district_building`): estado sin azar. Bonos de distrito = reglas congeladas al embarcar (v1 I5). | No. | Bajo; solo operaciones de pueblo. |
| Color of Madness | Granja "Cosecha sin fin": `endless_wave`, `endless_wave_highscore`, `shard_consume_percent`, `resolve_xp_per_wave_kill`; las oleadas se generan DURANTE la incursion (no hay mapa que copiar): generador desconocido; moneda `shard` (cartera), eventos `shard_hero_recruit/hungry/trinket_supply`, abalorios `com_*` en el pueblo; el Molinero. | No. | ALTO para H4/H8: la Granja no tiene salas ni pasillos (las ordenes 3.4 no aplican) y sus oleadas nacen de un generador a mitad de incursion. O se excluye en v1 (decirlo) o se mide cual es el generador (X-11). |
| Shieldbreaker | Pesadillas al acampar (combate forzado tras `ACAMPAR`, cuenta por heroe en el plantel), abalorios de serpiente. | No. | Medio: la orden `ACAMPAR` debe esperar un posible `Battle!` inmediato y el resumen cubrirlo; sin instantanea de acampada no se ha visto. |
| Flagellant | Clase con reglas propias (sin aflicion normal, "exaltado", efectos en puerta de la muerte). Sin estado aparte. | No. | Bajo (determinista); conviene en el plantel de la instantanea de H3 para pisar sus act-outs. |
| Musketeer / Fire's Edge / Runaway / Duelist | Clases y objetos; sin estado ni azar propios conocidos. | No. | Bajo. |
| Butcher's Circus (`arena_mp`) | Edificio en el pueblo; `profile_9/persist.mp_progression.json`. | Si (seguridad). | Bajo; lista negra en el robot del pueblo. |

Cambio para la v2.1: una seccion "DLC" con esta tabla, la decision explicita sobre la Granja (dentro o fuera de v1) y
tres instantaneas nuevas del laboratorio (Patio de CC, acampada con Rompescudos, Granja) ANTES de H4. Son baratas:
la campana del laboratorio ya es vanilla + todos los DLC (regla 10 del laboratorio).

---

## 6. Pueblo simultaneo: ¿P1 -> P2 -> P3 llega a "a la vez" o son turnos disfrazados?

**P1 (espejo con testigo)** es, con sus palabras, "un jugador actua a la vez". Es relevo de testigo en una partida
viva: mejor que pasarse ficheros, pero es la categoria que el dueno descarto. Como ESCALON vale, porque entrega la
biblioteca de operaciones de pueblo (reclutar, tratar, mejorar, comprar, equipar, formar, provisiones, embarcar)
verificadas por partida, que cualquier etapa posterior necesita. No venderlo como "pueblo cooperativo".

**P2 (simultaneo por la ventana compañera)** es simultaneo para las PERSONAS (cada uno prepara lo suyo a la vez en
la App; el Guardian ordena) pero cambia lo que es el juego: la gestion del pueblo se hace en una ventana WinForms
que pinta plantel, edificios, costes y oro leyendo la partida; la pantalla nativa del pueblo queda cerrada por la
porteria en TODAS las maquinas mientras el aplicador en serie repite por sintesis cada orden confirmada. Costes
que la v2 no cuantifica: (1) la App del pueblo es, en la practica, reimplementar la interfaz del pueblo (con mods
que anaden edificios, divisas `AW_SQ`/`koban`, distritos); (2) cada orden aplicada por sintesis tarda segundos en
cada maquina; una semana de 4 jugadores con 30-50 ordenes son minutos de robot por maquina, durante los cuales
nadie toca su juego; (3) una orden que falle en una maquina (foco, animacion, panel cambiado por un mod) es una
reparacion = carga de campana. Responde "si" a "gestionar el pueblo a la vez"; responde "no" a "jugar el pueblo del
juego a la vez". Hay que decirselo al dueno con estas palabras antes de H7.

**P3 (nativo)** exige mutadores o escritura de memoria con refresco (v1 E7/H10, "seis dominios"): es investigacion;
correcto dejarlo al final y condicionado.

**Alternativa que propongo evaluar antes de H7: P2-bis, "pueblo por particiones con sintesis".** Es el plan de
contingencia de la v1 (3.7, "pueblo por particiones") pero aplicando los efectos por sintesis de entrada (lo que
ya funciona) en vez de por mutadores:

- Cada jugador usa la interfaz NATIVA de su juego, un edificio o un heroe a la vez, con ARRIENDO (`TOWN_LEASE_*`,
  ya en `Nucleo`) por edificio/heroe/hueco y DEPOSITO de oro (`ESCROW_*`, ya en `Nucleo`). La porteria esta abierta
  dentro de lo arrendado y cerrada fuera.
- Lo que confirma se captura como orden con sentido (misma biblioteca que P1), se ejecuta en SU juego de forma
  nativa inmediata (sin esperar commit: no hay azar en las acciones de edificio; los dados del pueblo estan en el
  avance de semana, que sigue siendo trasplante) y se publica al Guardian, que la ordena.
- En las OTRAS maquinas, la orden se aplica por sintesis cuando ese jugador esta en la pantalla raiz del pueblo (no
  dentro de un edificio): el robot toma su pantalla unos segundos con un aviso ("aplicando: Ana recluta a X") y la
  porteria cerrada; si esta dentro de un edificio, se encola y se aplica al salir (la v1 ya preveia sincronizar en
  las transiciones de pantalla).
- Con arriendos sobre objetos disjuntos y oro solo decreciente, el orden de aplicacion no cambia el estado final;
  el avance de semana (trasplante) vuelve a poner a todos en una sola verdad.
- Lo que se pierde frente a P2: ver al instante en la pantalla nativa el oro que gasta otro (lo da la App, como en
  la v1). Lo que se gana: el pueblo se juega en el juego, a la vez, con la biblioteca de P1 y sin App del pueblo.
- Un experimento lo decide (X-6): en dos instancias, A dentro de la Abadia y B en la raiz del pueblo; el robot
  aplica en B "reclutar" por sintesis; luego A sale de la Abadia; ¿las dos partidas coinciden campo a campo y A ve
  al recluta sin recargar? Si si, P2-bis es viable con lo que hay; si no, se sabe cuanto cuesta.

Veredicto sobre el camino por etapas: P1 no es simultaneo (lo dice la v2); P2 lo es fuera del juego; solo P3 lo es
dentro. P2-bis daria "dentro y a la vez" con coste de P1 + arriendos, y es lo mas cercano a lo que el dueno pidio
sin ingenieria inversa profunda. Si se mantiene P2, el orden correcto es P1 -> P2-bis -> P2 (si P2-bis no basta) ->
P3.

---

## 7. Lo que sobra o se puede retrasar; orden de hitos para algo jugable antes

**Recortar o retrasar sin perder el objetivo:**

1. La superposicion transparente sobre el juego (3.2): ventana compañera al lado, sin capas. Retrasar hasta que
   alguien la eche de menos.
2. Las plantillas de imagen como mecanismo de producto (C-6): sustituir por registro + diseno; dejarlas solo para
   la asercion hasta tener otra deteccion.
3. La App del pueblo de P2 (H7): evaluar P2-bis primero (seccion 6).
4. Del demonio (D1) solo lo que H2-H5 usan: transporte, saludo, paridad, blobs, registro ordenado con Guardian fijo,
   `OWNERSHIP_SET`, `TOKEN_SET`, `RAID_*`, `LOAD_*`, `JUGADOR_EN_PAUSA`. `MONSTER_COMMIT`, `EXPED_JOIN_*`,
   `JOURNAL_*`/`DIARIO_*`, `WARDEN_ELECT`, `WEEK_VOTE/PROPOSE`, `TOWN_HASH`: los contratos ya estan escritos
   (bien), no implementarlos hasta H6-H8 (PLAN ya lo dice; que no se cuele).
5. "Cuatro instancias en el laboratorio" (H5): dos instancias + una maquina de un amigo prueban mas y caben en la
   regla de memoria.
6. Doble implementacion Python/C# de combate, mazmorra y pueblo (`L-combate`, `L-mazmorra`, `L-pueblo` en Python y
   sus "portes" en E3/E4/P6): decidir que `DDCoop.Juego` es LA implementacion y que el laboratorio la invoca
   (por CLI o por un pequeno anfitrion .NET) para sus autopruebas; o al reves, pero no las dos. Hoy cada operacion
   se escribe dos veces y se verifica dos veces.
7. `GetNetworkAISelectSkill` (H7 de la v1) y `CombatActionProcessor::ReceiveData`: fuera del camino, como dice la
   v2. Correcto.

**Orden que entregaria antes "dos personas, dos maquinas, una mision":**

```
H1 (hecho en lo esencial) + sellado del conjunto de generadores + porte de resincronizar
H2 dos demonios por TCP  +  PRUEBA EN DOS MAQUINAS REALES (amigo, ZeroTier): lanzador, OneDrive, antivirus,
   cortafuegos, DLC presentes, gemelas por red con ritmos distintos (E12)            <- adelantado de H5
X-1/X-2/X-3/X-9 (seccion 8) en paralelo, sin red
H3' combate con reparto FIJO 2/2 y "App" minima de consola (IP, unirse, listo); actor en curso resuelto;
    parches de ladridos + sellado de presentacion ya dentro
H4' mision entera con testigo de lider; pueblo SOLO en el anfitrion (los demas: trasplante al embarcar y al volver)
    -> primer "jugable por dos personas en dos maquinas", sin App de reparto ni superposicion
Puerta X-4 (mods + DLC del dueno): coste real de carga y aserciones con los 229 mods
H5 App de verdad (crear/unirse, paridad legible, importar campana, reparto tipo BG3, indicador de turno)
H6 pueblo P1 -> X-6 -> H7 (P2-bis o P2) -> H8
```

La diferencia con el plan de la v2: lo que hoy esta en H5 y decide si la primera sesion real funciona (dos
maquinas, antivirus, OneDrive, DLC, ritmos) se mueve a H2; la App completa se retrasa un hito; y los parches del
azar entran en H3'/H4' como dependencia, no como medida pendiente.

---

## 8. Experimentos baratos que faltan (por decisividad entre coste)

| Id | Duda que decide | Que medir (con lo que ya existe) | Resultado que cambia el diseno | Coste |
|---|---|---|---|---|
| **X-1** | ¿El modelo real de B-1 es correcto y los 6 parches lo arreglan? | Gemelas desde `ruinas-entrada`: en Q escribir un valor distinto en `g_Presentacion` (RVA `0x2a35ce8`+estado) antes de andar; pasillo con 3 arranques/paradas en P y una pulsacion larga en Q; comparar trazas. Repetir con los parches aplicados (bytes de `nombres_azar.json`) y `g_Presentacion` sellado. | Sin parches difieren y con parches coinciden -> parche obligatorio y suficiente para ese consumidor; H4 lo lleva. Si con parches siguen difiriendo -> hay otro consumidor: volver a la RE antes de H4. | 1 guion (variante de `gemelas.py`), 2 instancias, 15 min |
| **X-3** | ¿Donde aterriza una reparacion si el anfitrion no esta en reposo? (B-3) | `resincronizar.py` con P a mitad de pasillo (baldosa 5) y, en otra pasada, en `bs_turn_presentation`; leer zona/baldosa/estado de Q tras entrar y si P y Q siguen iguales al seguir. | Si Q cae en la entrada de la zona o en el turno anterior -> definir puntos de reparacion y que la barrera lleve al anfitrion a uno (o forzar guardado: E15 `-forcesave`, sin medir). | 2 pasadas, 10 min |
| **X-9** | ¿Que semillas se regeneran al cargar y que consumen? (C-1, H6) | Cargar la MISMA instantanea `pueblo-semana1` dos veces en A: leer `infestation/rng_seed` y `town_event/rng_seed` antes/despues. Luego gemelas A/B desde esa instantanea avanzando una semana con las mismas ordenes: ¿mismos reclutas, mismo evento de pueblo, misma infestacion? | Si difieren -> el avance de semana NO puede espejarse en P1 (solo trasplante, como dice 3.5) y hay que decir que ningun jugador puede "ver" el avance en su maquina; si coinciden -> la semilla no se consume ahi y se puede relajar. | 1 guion, 15 min |
| X-2 | ¿Hay consumidores de `Rules` por tiempo real en la mazmorra? (S-3, F-2) | `reloj_del_azar.py` 60 s quieto con antorcha 0 (instantanea nueva: apagarla con `ANTORCHA` o editando `torchlight` con `dson.escribir`) y 60 s en pasillo a x1 contra x4. | Tiradas con el tiempo -> parche adicional o resumen que las excluya; ninguna -> cerrar S-3. | 2 pasadas, 10 min |
| X-5 | ¿Se puede leer/sellar `Battle` y detecta el resumen una deriva de `Battle`? (C-2, F-3) | `vivo.py`/`azar_battle` para hallar `Battle+0x2f8` en vivo y contrastar con `Battle Get seed`; espejo con basura escrita en `Battle` de Q sin sellar. | Si se localiza: sellarlo en cada commit; si el resumen no ve la deriva en una accion: ampliar el resumen. | 1 tarde (RE en vivo) |
| X-4 | Coste real con la campana del dueno (C-10, F-12, F-17) | `campana_real_copia.py` + `jugar_un_rato.py 600`: tiempo de `Entrar`, aserciones por 10 min, memoria, `SalirAlMenu`+`Entrar` (= una reparacion). Pedir permiso al dueno con este encuadre. | Reparacion > 2 min o > 1 asercion/10 min -> el producto con 229 mods necesita `-disablesteam` o un modo con menos reparaciones (trasplante por frontera, no por accion). | 20 min + permiso |
| X-6 | ¿P2-bis es viable con la biblioteca de P1? (C-8) | Dos instancias en `pueblo-semana1`: A entra en la Abadia; el robot aplica en B "reclutar" y "comprar provisiones"; A sale; `comparar_partidas` y captura del plantel de A. | Partidas iguales y A ve el cambio sin recargar -> P2-bis; si A necesita recargar -> aplicar en transiciones (v1) o P2. | 1 guion, 15 min |
| X-7 | Fuente del actor en curso (C-4) | 20 turnos: comparar `check pCurrentBattleActor`, la iniciativa de `persist.raid.json` tras `bs_save` y `vivo.py --breve`. | La que acierte 20/20 es la fuente de `RAID_TURN_GRANT`. | 15 min |
| X-10 | ¿La interpretacion de intencion funciona con un humano? (C-5) | El dueno juega 5 turnos en P con raton (icono de habilidad, mover, pasar, objeto, cura) con la porteria cerrada; mirar `vistos` e `interpretar`. | Lista exacta de zonas/estados que la porteria debe entender; o decidir la lectura de memoria. | 10 min del dueno |
| X-8 | Dos maquinas reales (C-11, E12, S-1, B-2) | Lanzador + `gemelas.py` por red con un amigo: antivirus, `User Shell Folders`, cortafuegos 34333, DLC en `dlc\`, trazas iguales con ritmos distintos. | Cualquier fallo aqui es mas barato ahora que en H5. | 1 hora de un amigo |
| X-11 | Granja de CoM (seccion 5) | Instantanea en la Granja; mirar en el registro que generador siembra las oleadas y si hay mapa. | Dentro de v1 (si es `Rules`/`Battle` y sellable) o fuera (decirlo). | 20 min |
| X-12 | ¿Y el ejecutable de Steam con `-disablesteam`? (3.1) | Con permiso: copia de `userdata`, Steam cerrado, `-profile` vacio; ver si PlayFab/nube se inicializan y si hay aserciones. | Sin aserciones y sin nube -> alternativa para H5 con mods. | 10 min + permiso |

---

## 9. Lo que esta bien fundado (una linea cada uno)

- C# dentro de `Darkest.exe` con `hostfxr`, gancho por la IAT de `SDL_PollEvent`, cola en el hilo principal:
  medido (PLATAFORMA.md, 11/11, 12/12, prueba A).
- Porteria: anular todo evento de entrada que no sea propio y anotarlo: medido y suficiente para el combate.
- `Rules` en una direccion fija, leido y escrito con efecto verificable por Park-Miller: medido dos veces.
- Trasplante de `profile_N` con el anfitrion vivo, fuera y dentro de combate: el primitivo universal existe.
- Ordenes con sentido (no entrada cruda) para la mazmorra: la decision correcta, apoyada por `espejo_crudo_andar`.
- Verdad por `app.log` y por la partida leida (`estado_partida`): base solida para operaciones verificadas.
- Lienzo virtual 1920x1080 y puntos desde los ficheros de diseno: validado a dos resoluciones 16:9.
- Demonio fuera del juego, Guardian, registro ordenado, blobs por SHA-256, paridad bloqueante: software normal,
  contratos ya escritos (`DDCoop.Nucleo`), sin riesgo de motor.
- Regla "exactamente una coincidencia" de firmas y bateria de regresion del laboratorio ante parches del juego.
- Seguridad: ejecutable sin Steam, nada de PlayFab ni Circus; el riesgo material de cuenta queda fuera por construccion.
- No prometer quinto heroe, determinismo perfecto ni compatibilidad entre listas de mods distintas: correcto.

---

## Apendice: punteros a la evidencia usada

- `..\Darkest Laboratorio\evidencia\espejo-20261005-054304\informe.json` (semillas_antes iguales en turnos 1-2 y
  3-5; 86 tiradas, 328 sucesos) y `app-P.log` (75 `Battle` / 11 `Rules`; par `uniform`+`int range: 4` a las
  00:42:59 sin andar; 6 `uniform` de `Rules` al pasar a `bs_none`; ninguna linea de habilidad/objetivo entre
  `bs_turn_select_targets` y `bs_turn_do_skill`; `check pCurrentBattleActor #N: <clase localizada>`).
- `...\evidencia\espejo-20261005-054717\informe.json` (control sin sellar: tiradas distintas en 2, 5, 6; sucesos iguales).
- `...\evidencia\resinc-20261005-055516\informe.json` (22,3 s; continuacion 45 tiradas / 4 sucesos) y
  `...-055949\informe.json` (23,4 s; 49 / 132).
- `...\evidencia\gemelas-20261004\gemelas-20261005-04*.json` (187 / 55 / 55 / 0 tiradas por tramo, una pasada).
- `...\guiones\espejo_de_combate.py` (interpretar: tecla 31-34 + boton 1; validacion contra `pedido`),
  `resincronizar.py` (P parado, disco quieto, `salir_al_menu` + `entrar` + sellar), `gemelas.py`, `velocidad.py`,
  `reloj_del_azar.py`, `jugar_un_rato.py`.
- `...\investigacion\re\azar\INFORME.md` §0 (ladridos, `hallway_stress`, seis generadores, `rand_s` en carga),
  `TABLA.nosteam-25463639.md` (filas 5ad4c0, 697ac0, 784870, 762400, 5e7ce0, 576210, 5d72a0, 5dfeb0),
  `..\herramientas\re\nombres_azar.json` (`g_Presentacion` 0x2a35ce8, `g_Anon.estado` 0x2aa4478, `Battle::Create`
  0x588750, seis `parche.*`), `azar_battle.py` (`Battle+0x2f0`, `g_pRaid+0x4b88`), `vivo.py`.
- `...\investigacion\interfaz\INFORME.md` §2 (solo 16:9) y §8 (pantallas sin modelo).
- `...\investigacion\partidas\INFORME.md` l.326-327 (semillas), l.482 (no cubierto).
- `...\instantaneas\ruinas-entrada\profile_0\*.json` (213 KB; campos de DLC listados en la seccion 5).
- `src\DDCoop.Juego\LEEME.md` ("Probado contra el juego real", "Trampas", "Lo que NO esta probado", "Cambios que se
  piden en el agente"); `src\DDCoop.Agente\Entradas.cs` (tipos anulados; movimiento del raton incluido);
  `src\DDCoop.Nucleo\Protocolo\Mensajes456.cs` l.44-116 (`RAID_COMMIT` con `TripletaAzar Previa`; `RAID_BARRIER`
  con `TripletaAzar Posterior` + `HashEstado`; sin `JUGADOR_EN_PAUSA` en ningun fichero de `Protocolo`) y
  `Mensajes3Expedicion.cs` l.152-170 (`EMBARK_COMMIT` con tripleta y huella de reglas congeladas).
- `..\Darkest Laboratorio\AGENTS.md` §1 regla 7 (memoria: nunca tres instancias), regla 10 (vanilla + DLC), §3.1
  (`USERPROFILE`), §3.4 (plantillas por idioma/resolucion), §4 (limites de las gemelas, riesgo de reloj tal como se
  entendia, semilla de infestacion), §6.1 (`m_IsInputActive=0` a los 32 s).
