# Cooperativo de campana para Darkest Dungeon 1 — Arquitectura v2

**Version:** 2.0-borrador · **Fecha:** 2026-10-05 · Escrita por el orquestador con lo MEDIDO en el laboratorio
(`..\Darkest Laboratorio`) las noches del 4 y 5 de octubre. Sustituye a `ARQUITECTURA.md` v1.0 (2026-08-18) donde
la contradice; la v1 sigue siendo la referencia para lo que aqui no se toca (modelo de sesiones 3.2, catalogo de
mensajes 3.6, pueblo por efectos 3.7, paridad 3.10). La revision adversarial independiente esta HECHA
(`docs\REVISION-ARQUITECTURA-v2.md`, 2026-10-05): la seccion 0 dice que se acepta de ella y que cambia; donde la
seccion 0 contradiga a las secciones 3 a 9, MANDA LA SECCION 0 (el texto de abajo se reescribira como v2.1 cuando
esten los experimentos X-1, X-3 y X-9). Etiquetas: `[MEDIDO]` (guion y evidencia en `docs\EXPERIMENTOS.md`),
`[EXE]`, `[FICHERO]`, `[DECISION]`, `[PLAUSIBLE]`.

## 0. Tras la revision adversarial (2026-10-05): que se acepta y que cambia

Veredicto de la revision: el nucleo demostrado es real y construible sin C++; estaban mal caracterizados el modelo
del azar, la reparacion y el pueblo P2, y habia tres bloqueos para las maquinas de los amigos que el plan no miraba
hasta H5. Se aceptan TODOS sus hallazgos; ninguno tumba el diseno. Identificadores = los de la revision.

| Id | Que dice | Decision `[DECISION]` | Estado |
|---|---|---|---|
| B-1 | El "cruce por reloj" es el ladrido de empezar/parar de andar: 5 % en el generador de presentacion y, si sale, una tirada de `Rules`. El lider anda a mano (varios arranques) y los demas con una pulsacion: divergencia SISTEMATICA, y ese `Rules` siembra `Battle` al llegar al combate. | Los seis parches "usar presentacion" ya localizados (`herramientas\re\nombres_azar.json`, `parche.*`) y el sellado de `g_Presentacion` (RVA `0x2a35ce8`) son DEPENDENCIA de H3' y H4', no una medida pendiente. Los aplica el agente al arrancar. | X-1 HECHO `[MEDIDO]` para el sitio de andar (`0x73b254`): sin parche el lider con tres arranques gasta `Rules` de mas y cambia a quien le cae el estres de baldosa; con parche, mismas tiradas en las dos hasta la sala. Orden `parche` del agente HECHA y probada. Sin medir en vivo: los otros cinco sitios (retroceder, antorcha x3, ataque de monstruo) y las tres tiradas de probabilidad de la antorcha |
| B-2 | El aislamiento por `USERPROFILE` no funciona si Documentos esta redirigido (OneDrive): el juego escribiria en las partidas reales del amigo. | El lanzador lo comprueba y SE NIEGA a lanzar. Ademas tomara huella del `Documents\Darkest` real antes y despues del primer arranque. | Comprobacion HECHA (`Instalacion.DocumentosSiguenAlPerfil`, `ProcesoJuego.Lanzar`; aqui vale `%USERPROFILE%\Documents`). Sin medir en una maquina redirigida (X-8) |
| B-3 | La partida en disco del anfitrion es la de su ultima entrada en zona o su ultimo guardado de combate, no "ahora". Sin puntos de reparacion, el reparado aterriza en otro sitio; sin limite, una causa sistematica da bucles. | PUNTOS DE REPARACION: entrada en zona, `bs_turn_select_skill` tras guardar, pueblo en reposo. La barrera lleva antes al anfitrion a uno. CORTACIRCUITOS: mas de N reparaciones por mision o dos seguidas por la misma causa = parar, guardar trazas A/B y pasar a modo degradado (trasplante al empezar y acabar cada combate). | X-3 HECHO `[MEDIDO]`: el juego guarda en CADA baldosa, al entrar en sala y en cada `bs_turn_select_skill` (no durante la animacion); una reparacion a mitad de pasillo aterriza en la MISMA baldosa. La partida en disco si es "ahora" a esa escala. Lo que aun ensucia el pasillo es B-1 (el `int range: 4` de echar a andar cambia de sitio en la cadena de `Rules`). Puntos limpios hoy: sala en reposo y `bs_turn_select_skill` |
| C-1 | Dos `[MEDIDO]` no lo estaban como se decian. | Corregidas las filas de la seccion 2. | HECHO. Matiz `[MEDIDO]` (X-9): cargar NO cambia la semilla de infestacion en disco; cambia cada vez que el juego guarda la progresion, con azar del sistema (no reproducible entre maquinas) |
| (nuevo) | La partida de incursion se escribe en cada turno y lleva `raid:battle/seed`. | HUELLA DE ESTADO por turno = partida de incursion normalizada (sin fechas) + `battle/seed`, comparada entre maquinas en la barrera: detecta una deriva de `Battle` sin leer memoria (cubre parte de C-2 y C-3). | Pendiente (E3); `comparar_partidas.py` ya normaliza |
| C-2 | Sellar solo `Rules` cubre 11 de 86 tiradas de un combate; `Battle` nace de `Rules` y no se sella. | En cada commit se sella el CONJUNTO {`Rules`, Presentacion `0x2a35ce8`, Anonimo `0x2aa4478`}; `Battle` y el de la incursion, cuando se verifiquen en vivo (X-5). Hasta entonces, una deriva de `Battle` solo se repara por trasplante: se dice asi. | Agente HECHO y probado en el juego: `azar` lee todos los situados y `azar sellar a=N b=N ...` los sella en la misma pasada del hilo principal (`Rules`, presentacion y anonimo medidos en el menu: los tres valen la `-randomseed` al arrancar). `Battle` se situa por puntero (`1158040+4B90`) y fuera de una incursion no existe. X-5 primera parte HECHA `[MEDIDO]`: dentro de un combate ese numero es el del registro y el de la partida en cada `bs_turn_select_skill`, y escribirlo SELLA (siete tiradas en cadena desde la semilla escrita). El conjunto sellable ya es {`Rules`, presentacion, anonimo, `Battle`}; falta el de la incursion y probarlo entre dos juegos |
| C-3 | El resumen del tramo no esta definido; el registro no dice habilidad ni objetivo; el protocolo escrito y los contratos no coinciden. | Commit = conjunto de generadores con version de esquema. Barrera = conjunto posterior + hash del RESUMEN: estados `bs_*`, `Chance/Roll to hit`, muertes, botin, baldosas, zonas, narracion; SIN los sitios de presentacion. Se alinea `DDCoop.Nucleo` con esto en E3. | Pendiente (E3) |
| C-4 | No hay fuente del actor en curso (el registro da la clase traducida). | Se decide con X-7 entre la partida tras guardar y la memoria. Identificadores: solo `guid` y `uid`, nunca texto del registro. | Pendiente (lo mira el apartado de combate del laboratorio) |
| C-5 | La interpretacion de la intencion solo se ha probado contra entrada sintetica. | Antes de cerrar H3', el dueno juega cinco turnos con raton (X-10) y se mira que anota la porteria. La porteria por zonas va con lista BLANCA (solo movimiento del raton), no negra. | Pendiente; necesita 10 minutos del dueno |
| C-6 | "Sin plantillas" contradice el control actual (plantillas en espanol a 1280x720 en `Entrar`, `SalirAlMenu`, `PasarCarga`). | Hasta H4' la ventana cooperativa es 1280x720 en espanol y la paridad lo exige. Para H5: deteccion por registro y por la partida donde se pueda, y plantillas generadas por maquina donde no. | Pendiente (A5) |
| C-7 | Numeros del plan que no cuadran con lo medido. | H3: "reparacion = una carga de campana" (23-24 s aqui sin mods; `Entrar` 27-83 s con el PC cargado). H5: dos o tres instancias aqui (la regla del laboratorio ya admite tres con 10 GB libres: medido hoy) mas la maquina de un amigo. | HECHO (criterios) |
| C-8 | P1 es relevo de testigo; P2 es simultaneo pero FUERA del juego. | Orden nuevo: P1 (escalon; entrega la biblioteca de operaciones) -> **P2-bis** (cada uno en la interfaz nativa de su juego con arriendo por edificio o heroe y deposito de oro; los efectos de los demas se aplican por sintesis en la pantalla raiz del pueblo) -> P2 solo si P2-bis no basta -> P3. Se decide con X-6. | Pendiente; decirselo al dueno con estas palabras |
| C-9 | Faltan ordenes y estados (retirada, trampa, muerte, jefes que mueven heroes, acampada con varios duenos) y los DLC no estan nombrados. | Se adopta la tabla de DLC de la revision (§5) y su lista (3.4). Instantaneas nuevas del laboratorio antes de H4': Patio de Crimson Court, acampada con Rompescudos, Granja. La Granja de Color of Madness (sin salas, oleadas generadas en la incursion) queda FUERA de la primera version salvo que X-11 diga que es sellable. | Pendiente (laboratorio) |
| C-10 | El objetivo principal del dueno (DLC + mods) no tiene puerta de validacion. | Puerta X-4 antes de H5: coste de carga, de reparacion y aserciones con la copia de su campana. El dueno aplazo las pruebas con mods: se le propone como LA puerta de su objetivo. | Pendiente; necesita su visto bueno |
| C-11 | La primera prueba en dos maquinas reales estaba en H5. | Se adelanta a H2 (X-8): antivirus, Documentos redirigidos, cortafuegos, DLC instalados, ritmos distintos. | Pendiente; necesita a un amigo del dueno y .NET 9 en su maquina |
| F-10, F-11, F-16 | Teclas sueltas de quien no actua; foco; un jugador lento congela a todos sin aviso. | Lista blanca en la porteria; el agente arranca con `foco_fijo=1`; mensaje `JUGADOR_EN_PAUSA` en `Nucleo` y aviso en la App. | Foco HECHO y medido (`docs\PLATAFORMA.md`); lo demas en E3 |
| §7.6 | Cada operacion se escribe dos veces (Python del laboratorio y C#). | `DDCoop.Juego` es LA implementacion del producto. El Python del laboratorio es para explorar y medir; se porta a C# solo lo que un hito usa. | En vigor |

**Orden de hitos nuevo** (sustituye al de la seccion 6 en lo que difiera): H1 hecho (control en C#, espejo de combate
y reparacion por trasplante: pruebas A-E) -> H2 dos demonios por TCP + prueba en DOS MAQUINAS reales (X-8) ->
X-1, X-2, X-3, X-9 sin red -> **H3'** combate con reparto FIJO dos y dos y una "App" de consola (direccion, unirse,
listo), con el actor en curso resuelto, los parches de ladridos y el sellado del conjunto -> **H4'** mision entera
con testigo de lider y el pueblo SOLO en el anfitrion (los demas reciben la partida al embarcar y al volver): es el
primer "jugable por dos personas en dos maquinas" -> puerta X-4 (mods y DLC del dueno) -> H5 App de verdad (reparto
tipo Baldur's Gate 3, paridad legible, importar campana) -> H6 pueblo P1 -> X-6 -> H7 (P2-bis o P2) -> H8.

## 1. Veredicto

La v1 decia "se puede, 6/10, de 3 a 6 meses hasta un cooperativo de mazmorra y 12 a 24 con pueblo simultaneo, y hace
falta una DLL en C++ dentro del juego". Con el laboratorio, el nucleo del cooperativo de mazmorra y combate esta
DEMOSTRADO en pequeno y sin C++:

- Hay codigo propio (C#) corriendo dentro de `Darkest.exe`, en su hilo principal, que retiene o deja pasar la
  entrada del jugador `[MEDIDO]`.
- Dos juegos reales han jugado el MISMO combate: el jugador actua en uno, su decision se captura sin ejecutarse,
  se aplica en los dos con el azar sellado, y las tiradas y sucesos salen identicos `[MEDIDO]`.
- Un juego atrasado o desincronizado se repara con la partida del otro en ~22 s, tambien a mitad de combate, sin
  que el anfitrion recargue `[MEDIDO]`.
- El ejecutable sin Steam ofrece todos los DLC, carga los mods locales y ha cargado una copia de la campana real
  del dueno con sus 229 mods `[MEDIDO]`.

Lo que NO esta demostrado: nada por red (las dos instancias las movio un mismo guion), nada con jugadores humanos,
ninguna mision entera, ningun pueblo, ninguna segunda maquina, y solo combates cortos sin mods. El pueblo
SIMULTANEO nativo sigue siendo lo caro; se entrega por etapas (seccion 3.5) y la primera etapa no es simultanea:
hay que decirselo asi al dueno.

## 2. Hechos duros vigentes (resumen; la tabla completa con guiones esta en `docs\EXPERIMENTOS.md`)

| Hecho | Estado |
|---|---|
| Misma partida + misma semilla + mismas ordenes = mismas tiradas y sucesos (gemelas) | `[MEDIDO]` en carga, pasillo, sala y combates cortos |
| El orden de las tiradas de `Rules` cambia en los pasillos segun COMO se ande. No es un reloj: al empezar y al parar de andar el juego tira un 5 % en el generador de PRESENTACION (global, ni sellado ni guardado) y, si sale, elige al heroe que ladra con `Rules` | Sintoma `[MEDIDO]` (dos tiradas cambiaron de dueno a x8); mecanismo `[EXE]` (`..\Darkest Laboratorio\investigacion\re\azar\INFORME.md` §0.1), sin verificar en vivo (X-1). Corregido el 2026-10-05 por la revision (B-1) |
| El estado de `Rules` esta en una direccion fija (RVA `0x2aa4458` en el ejecutable sin Steam), se lee y se ESCRIBE | `[MEDIDO]` |
| `Rules` no se guarda en la partida; el combate si (turno a turno, con su generador `Battle`) | `[MEDIDO]` |
| La infestacion de Crimson Court y los eventos de pueblo tienen semilla propia en la partida. La de la infestacion se REGENERA al cargar (la misma instantanea dio 1524126222 en A y 1109739059 en B); la de eventos de pueblo salio igual en las copias | `[MEDIDO]` que difiere; `[EXE]` que es `rand_s` al cargar. NO viaja con el trasplante: lo que la consume (avance de semana) lo ejecuta UNA maquina y se trasplanta el resultado. Corregido el 2026-10-05 por la revision (C-1); falta X-9 |
| Una partida editada con el codec DSON se acepta sin marcar manipulacion | `[MEDIDO]` (un valor, mismo tamano) |
| Una partida copiada a otra instancia se adopta al volver a entrar desde el menu, tambien en combate. Coste = una salida al menu + una carga de campana: 22-24 s aqui, sin mods y con el anfitrion PARADO en un punto de reposo | `[MEDIDO]` tres pasadas (dos en Python, una desde C#: prueba E de `DDCoop.Juego`). Sin medir: anfitrion a mitad de pasillo o de animacion (X-3), con mods, en otra maquina |
| El registro `app.log` dice zona, baldosa, estados del combate, actores, tiradas y botin: sirve de verdad observable y de detector | `[MEDIDO]` |
| Entrada: todo pasa por `SDL_PollEvent`; se puede inyectar, retener y anotar desde el agente | `[MEDIDO]` |
| El ejecutable sin Steam: no inicializa PlayFab, admite varias instancias con `-enet_mp`, DLC todos, mods locales si | `[MEDIDO]` |
| El ejecutable sin Steam trae aserciones activadas: con datos de mods descuidados se para en "Assert Failed ... ESC to skip" | `[MEDIDO]` (una, cargando la campana real) |
| El ejecutable sin Steam abre UDP 33333 en todas las interfaces; la sesion ENet propia se corta al embarcar | `[MEDIDO]` |
| Los dos ejecutables (Steam y sin Steam) son compilaciones distintas: las RVA cambian, las anclas no | `[EXE]` (`herramientas\re\LEEME.md`) |
| La interfaz esta en un lienzo virtual 1920x1080 con escala uniforme en 16:9; los puntos salen de los ficheros de diseno | `[FICHERO]` + `[MEDIDO]` a 1280x720 y 2560x1440 |

## 3. Decisiones

### 3.1 Tiempo de ejecucion `[DECISION]`

El cooperativo corre sobre el **ejecutable sin Steam** (`_windowsnosteam\win64\Darkest.exe`, que viene con el juego),
lanzado por el LANZADOR del cooperativo en una **raiz espejo** (enlaces a los datos del juego, copia del ejecutable)
y con un **perfil propio** (`USERPROFILE` cambiado solo para ese proceso). Motivos: nunca toca la nube de Steam ni
la campana real; no inicializa PlayFab (la regla "no tocar la infraestructura oficial" se cumple por construccion);
permite varias instancias en una maquina (todo el desarrollo y las pruebas); DLC y mods locales funcionan.

Costes asumidos: (a) las aserciones: el lanzador debe detectarlas y saltarlas solo, y registrar cada una (no salen
en `app.log`; hoy se detectan por imagen: buscar la forma de leerlas desde el agente); una asercion a mitad de
partida es una pausa en ESE jugador: el protocolo la trata como un jugador lento, no como desincronizacion;
(b) sin logros de Steam; (c) la campana cooperativa es una COPIA: entra desde la campana real por importacion
(copia de `profile_N` de Steam al perfil cooperativo, sin riesgo) y solo vuelve por una exportacion explicita del
dueno, con respaldo previo, nunca automatica; (d) cada jugador necesita el juego instalado (el lanzador construye
su raiz espejo desde su instalacion) y los mismos mods en su carpeta `mods` (paridad, 3.7).

Alternativa a medir cuando el dueno lo autorice: el ejecutable de Steam con `-disablesteam` (sin aserciones). No se
lanza sin permiso: si la opcion no desactivara Steam del todo usaria sus partidas reales.

### 3.2 Componentes `[DECISION]`

```
 DDCoop.App (ventana compañera: sala, paridad, reparto de heroes, estado)        ── por maquina
        │
 DDCoop.Demonio (.NET: autoridad, red TCP, registro ordenado, blobs, paridad)    ── por maquina; uno es Guardian
        │  interfaz IJuego (DDCoop.Nucleo)
 DDCoop.Juego (lanzador y control: raiz espejo, proceso, registro app.log, operaciones verificadas, partidas)
        │  tuberia con nombre
 DDCoop.Agente (C# DENTRO de Darkest.exe: hilo principal, porteria, eventos propios, memoria)
```

- **Agente**: pequeno y tonto. Hoy: gancho del hilo principal (IAT de `SDL_PollEvent`), cola de trabajos, porteria
  y captura de entrada, eventos propios con tiempos, leer y escribir memoria. Por anadir: sellar el azar en el hilo
  principal (ya vale con `escribir`), reglas de porteria por zonas (dejar pasar lo que no confirma una accion:
  mover el raton, mirar fichas), y leer estado en memoria cuando la ingenieria inversa lo de.
- **Juego (control)**: todo lo que el laboratorio hace en Python, en C#: instalar raiz y perfil, lanzar sin robar
  el foco, seguir `app.log` y convertirlo en sucesos, OPERACIONES VERIFICADAS (cada operacion comprueba que el
  juego esta listo, actua por eventos propios y confirma el efecto en el registro o en la partida), trasplante de
  partidas (esperar disco quieto, copiar, salir al menu, entrar, sellar).
- **Demonio**: como en la v1 (3.1 a 3.3): autoridad fuera del juego, Guardian electo, registro ordenado sin huecos,
  blobs por SHA-256, paridad. Contratos ya escritos en `src\DDCoop.Nucleo`.
- **App**: ventana aparte (WinForms) para crear o unirse a una partida, elegir adaptador de red, ver la paridad,
  REPARTIR heroes entre jugadores y ver de quien es el turno. Una superposicion fina siempre encima del juego
  (ventana transparente, no dibujo dentro del juego) para el indicador de turno y el testigo. Dibujar dentro del
  juego queda fuera hasta que haga falta.

### 3.3 Combate `[DECISION]`

Lockstep por DECISIONES con azar sellado, como la v1, pero con estas piezas:

1. **Captura**: en el turno de un heroe, solo su dueno tiene la porteria "en modo captura": lo que confirma una
   accion (clic sobre un objetivo, pasar, mover, retirarse, usar objeto) se RETIENE y se anota; el resto (mover el
   raton, elegir habilidad para leerla) pasa. El control interpreta lo retenido como una decision con sentido
   (habilidad por su id, objetivo por su `guid` de actor del registro) usando las posiciones de los actores. Los
   demas jugadores tienen retenido todo lo que confirma.
2. **Orden**: `RAID_INTENT` al anfitrion de la expedicion, que valida (¿es su heroe y su turno?) y difunde
   `RAID_COMMIT {seq, decision, semilla de Rules}`.
3. **Aplicacion**: TODAS las maquinas, incluida la del dueno, sellan `Rules` con la semilla del commit (escritura
   desde el hilo principal) y aplican la decision con eventos propios (tecla de habilidad + clic en SU posicion del
   objetivo). Un unico camino de codigo.
4. **Verificacion (nivel 1)**: cada maquina resume el tramo de registro de esa accion (tiradas y sucesos de juego,
   hasta el siguiente turno de jugador o el fin) y manda el resumen en `RAID_BARRIER`. El anfitrion compara. Sale
   gratis del registro del juego.
5. **Reparacion**: si un resumen difiere, o una aplicacion no se ejecuta (el registro no dice `bs_turn_do_skill`),
   barrera: todos paran, el anfitrion publica su partida (blob), los que difieren la adoptan (menu, copiar, entrar,
   sellar: ~22 s) y se sigue. La partida no muere.

Turnos de monstruo: se confia en el determinismo sellado (medido igual en todos los ensayos) y lo cubre el nivel 1.
`Battle::GetNetworkAISelectSkill` (H7) y el aplicador de red del juego `CombatActionProcessor::ReceiveData` (H5)
quedan como MEJORAS posibles (menos dependencia de coordenadas y animaciones) cuando la ingenieria inversa de red
los confirme en este build; no estan en el camino critico.

Lo que se sella: `Rules` antes de cada commit. `Battle` no hace falta sellarlo aparte mientras las decisiones
coincidan (lo siembra `Rules` al crear el combate y lo guarda la partida). Falta medir combates largos, aflicciones
y virtudes, invocaciones, y mods con efectos propios.

### 3.4 Mazmorra fuera de combate `[DECISION]`

Un **testigo de lider** (por defecto el anfitrion; se pasa con un clic, cualquiera lo pide). El lider juega con su
entrada normal en modo captura; lo que hace se convierte en ORDENES CON SENTIDO, no en entrada cruda:
`IR_A_SALA(id)`, `ANDAR_HASTA(zona, baldosa)`, `PUERTA`, `CURIOSIDAD(opcion, objeto)`, `BOTIN(coger|dejar)`,
`USAR(objeto, heroe)`, `ANTORCHA`, `ACAMPAR(...)`, `COMER(si|no)`. Cada maquina las ejecuta con su biblioteca de
operaciones verificadas y confirma por el registro (la zona y la baldosa las dice `app.log`). Antes de cada orden
se sella `Rules`. Las habilidades de campamento y los objetos sobre un heroe los decide el dueno de ese heroe.

El cruce de tiradas por reloj en los pasillos es el riesgo abierto: mientras no se neutralice ese consumidor
(parche de unos bytes al arrancar, cuando la ingenieria inversa diga cual es y que no cambia el juego), puede dar
una desincronizacion que el nivel 1 detecta y el trasplante repara. Hay que medir cada cuanto ocurre (gemelas
largas) antes de decidir si el parche es obligatorio.

### 3.5 Pueblo, por etapas `[DECISION]` — con lo que es y lo que no es cada una

- **Etapa P1 — pueblo en espejo con testigo.** Un jugador actua a la vez en el pueblo (el testigo se pasa al
  instante); los demas VEN lo mismo en su juego porque las mismas ordenes con sentido se aplican en todos
  (reclutar, tratar, mejorar, comprar, equipar, formar grupo, provisiones, embarcar). No es simultaneo. Es lo
  primero que se entrega porque usa exactamente lo que ya funciona en la mazmorra. No es "pasarse la partida": todos
  estan en la misma partida viva, viendo y hablando, y el testigo cambia en un clic; pero hay que decir que no es lo
  que el dueno pidio al final.
- **Etapa P2 — pueblo simultaneo por la ventana compañera.** Cada jugador prepara A LA VEZ sus acciones sobre sus
  heroes y sus compras en la App (que pinta plantel, edificios, costes y oro leyendo la partida): reservas de heroe
  y de hueco de edificio y depositos de oro en el libro de reservas del Guardian (v1 3.7), que ordena los comandos y
  los APLICA en serie en los juegos de todos por operaciones verificadas. Los jugadores actuan a la vez; los juegos
  repiten los efectos en orden. Es simultaneo de verdad para los jugadores, aunque la pantalla nativa del pueblo sea
  un espejo de lo confirmado. Coste: la App del pueblo y la biblioteca completa de operaciones de pueblo.
- **Etapa P3 — pueblo simultaneo nativo.** Cada jugador usa la interfaz nativa en un edificio distinto a la vez.
  Exige aplicar efectos sin pasar por la interfaz (mutadores del motor o escrituras de memoria con refresco: los
  "seis dominios" de la v1, experimento E7) y es ingenieria inversa profunda. Solo despues de P2 y solo si P2 no
  basta.

El avance de semana (el momento con mas dados) es en todas las etapas un trasplante de punto de control: lo ejecuta
una maquina y las demas adoptan la partida.

### 3.6 Partida compartida y sesiones `[DECISION]`

La partida cooperativa ("coven") es un perfil guardado por el Guardian como blob versionado mas el registro
ordenado. Se crea importando una copia de una campana existente o empezando una nueva. Cada inicio de sesion es un
trasplante: el Guardian reparte el blob, cada lanzador lo escribe en su perfil cooperativo y entra. Si el Guardian
se va, la sesion termina con todos en estado consistente (ultimo blob); cualquier miembro que lo tenga puede
alojar la proxima vez (migracion en caliente: no en esta version). Alta en curso de un jugador: barrera + blob +
entrar (medido tambien en combate). Reparto de heroes: `OWNERSHIP_SET` por ranura sobre `uid` de heroe; un jugador
caido cede sus heroes al anfitrion hasta que vuelve. Presencia y multi-expedicion: como la v1 (3.2, 3.8, 3.9), sin
cambios, despues de P1.

### 3.7 Paridad y actualizaciones `[DECISION]`

Paridad bloqueante antes de jugar: variante y SHA-256 del ejecutable, DLC presentes, lista y orden de mods
aplicados y su contenido (escaner del Gestor de Mods), y las opciones que cambian reglas. La ventana del juego debe
ser 16:9 en todos (el lanzador la fija; el tamano puede diferir: las operaciones calculan sus puntos desde los
ficheros de diseno). El idioma puede diferir: las operaciones no leen texto; el producto no usa plantillas de
imagen salvo para las aserciones.

Cuando el juego se actualiza: las direcciones cambian (un fichero por variante con RVA y firmas; regla de
exactamente una coincidencia; `herramientas\re\firmas.py --verificar` dice que se rompio) y las autopruebas del
laboratorio son la bateria de regresion. El mod se niega a arrancar con un ejecutable que no conoce.

### 3.8 Seguridad `[DECISION]`

Nada de PlayFab ni del Circus (con el ejecutable sin Steam no hay sesion en linea posible; aun asi el mod no
automatiza nada en la pantalla de la arena). El demonio escucha solo en el adaptador elegido (ZeroTier) y trata
todo lo que llega como no fiable (limites, rutas, hashes; ya en los contratos). El juego sin Steam abre UDP 33333
en todas las interfaces: el lanzador no puede cerrarlo; se documenta y se recomienda no abrirle el cortafuegos.
Antivirus: el arranque usa memoria ejecutable e hilo remoto (riesgo R9 de la v1): Defender no intervino en esta
maquina; en las de los amigos esta sin medir.

## 4. Una accion de combate de principio a fin

1. `app.log` de todos dice `bs_turn_select_skill`; cada control sabe que heroe actua (pendiente: fuente fiable del
   actor en curso; hoy por el registro y la partida) y el demonio difunde `RAID_TURN_GRANT {actorUid, dueno}`.
2. El dueno pulsa habilidad y objetivo; su agente retiene el clic de confirmacion y lo anota; su control lo
   interpreta y manda `RAID_INTENT {habilidad, guid objetivo}`.
3. El anfitrion valida y difunde `RAID_COMMIT {seq, habilidad, guid, semillaRules}`.
4. Cada control: sellar `Rules`; aplicar (tecla + clic en la posicion local del actor); esperar a
   `bs_turn_do_skill` y luego al siguiente `bs_turn_select_skill` o `bs_none`; resumir el tramo; `RAID_BARRIER`.
5. El anfitrion compara resumenes; si todos iguales, siguiente turno; si no, reparacion (3.3.5).

## 5. Cambios al protocolo de la v1 (3.6)

Se mantiene el framing, los canales y casi todo el catalogo (ya esta en `DDCoop.Nucleo`). Cambia el uso:
`RAID_COMMIT` lleva `semillaRules` (la tripleta de la v1 se reduce a lo que se sabe sellar); `RAID_BARRIER` lo
manda CADA jugador tras cada accion con el resumen del tramo de registro (no solo hashes de estado);
`MONSTER_COMMIT` no se usa por ahora; `TOKEN_SET` vale para mazmorra y para el pueblo P1; las ordenes de mazmorra
y de pueblo P1 viajan como `RAID_INTENT`/`RAID_COMMIT` y `TOWN_INTENT`/`TOWN_COMMIT` con carga "orden con sentido"
(nombre + argumentos por id, nunca coordenadas); se anade un aviso `JUGADOR_EN_PAUSA {motivo: asercion|carga}`.

## 6. Plan por hitos, todos verificables en el laboratorio

| Hito | Que demuestra | Prueba automatica | Entrega para el dueno |
|---|---|---|---|
| H0 hecho | Laboratorio base, gemelas, plataforma, espejo, reparacion, mods | guiones de `..\Darkest Laboratorio\guiones\` | nada jugable |
| **H1 — control en C#** | `DDCoop.Juego` hace en C# lo que el laboratorio en Python: lanzar, agente, porteria, entrar, sellar, espejo entre P y Q | pruebas con juego de `DDCoop.Juego.Pruebas` (`DDCOOP_PRUEBAS_CON_JUEGO=1`) | nada jugable |
| **H2 — dos juegos por TCP** | Dos demonios en 127.0.0.1 con sus juegos: saludo, paridad, blob de perfil, los dos entran en la misma mazmorra | `e2e_h2`: instantanea `ruinas-entrada` solo en el anfitrion; el cliente la recibe; `estado_partida` igual en los dos | nada jugable |
| **H3 — combate cooperativo** | Heroes repartidos entre dos jugadores simulados (entrada "de jugador" en cada juego); combate entero por commits; nivel 1; desincronizacion provocada y reparada sola | `e2e_h3`: tiradas y sucesos iguales; reparacion en menos de 40 s | nada jugable (sin App) |
| **H4 — mision cooperativa** | Testigo de lider; mision corta entera y vuelta al pueblo, dos jugadores | `e2e_h4` desde `ruinas-entrada`: mision cumplida en los dos, partidas iguales salvo marcas de tiempo | nada jugable (sin App) |
| **H5 — primera version jugable** | App: crear/unirse, adaptador, paridad, importar campana (copia), repartir heroes, turno y testigo; lanzador que instala la raiz espejo; hasta 4 jugadores (4 instancias en el laboratorio) | `e2e_h5` con 4 instancias manejadas por la App automatizada; y una sesion real del dueno con un amigo | **mazmorra y combate cooperativos; pueblo en manos del anfitrion** |
| **H6 — pueblo P1** | Pueblo en espejo con testigo: todas las operaciones de pueblo como ordenes con sentido | `e2e_h6`: semana completa (reclutar, tratar, mejorar, provisiones, embarcar, volver, semana siguiente) | **partida completa cooperativa, pueblo por testigo** |
| **H7 — pueblo P2** | Pueblo simultaneo por la App (reservas y depositos) | `e2e_h7`: dos jugadores preparan a la vez; orden total; invariantes I1-I5 | **pueblo simultaneo** |
| H8 | Presencia, expediciones separadas, unirse/ignorar | como la v1 Fase 9 | lo que el dueno dejo para el futuro |

El primer hito jugable de verdad es H5. H1 a H4 son de laboratorio y cortos; H5 trae el trabajo de producto
(App, instalador, diagnostico).

## 7. Riesgos, ordenados, y que NO prometer

1. **Operaciones por interfaz en maquinas reales**: tiempos de animacion, resoluciones, mods que cambian paneles
   (p. ej. `3 Trinkets` anade un hueco). Mitigacion: operaciones verificadas por registro/partida, puntos desde los
   ficheros de diseno EFECTIVOS (con mods aplicados), y las mejoras H5/H7 del motor si hacen falta.
2. **Aserciones del ejecutable sin Steam con mods**: pausas imprevistas. Mitigacion: salto automatico y medir
   cuantas salen jugando con los 229 mods; alternativa `-disablesteam` pendiente de permiso.
3. **Cruce de tiradas por reloj** (pasillos, y lo que aparezca en el pueblo): mitigacion nivel 1 + reparacion;
   parche del consumidor cuando se identifique.
4. **Solo una maquina de pruebas**: latencia, relojes y CPU distintos sin medir (E12). Mitigacion: el diseno no
   depende del tiempo (ordenes con sentido, verificacion por estado) y la reparacion cubre lo que falle.
5. **Actualizaciones del juego y de los mods**: coste recurrente; paridad estricta.
6. **Antivirus en casa de los amigos**. 7. **Un solo mantenedor** (ahora, agentes).

No prometer: quinto heroe; pueblo simultaneo nativo antes de P3; determinismo perfecto (se promete deteccion y
reparacion baratas); compatibilidad con listas de mods distintas; que sobreviva a un parche sin trabajo; logros.

## 8. Experimentos que faltan, por decisividad entre coste

1. Gemelas largas (mision entera, ritmos distintos, opciones de presentacion distintas) — decide si el parche del
   consumidor por reloj es obligatorio.
2. (APLAZADO por orden del dueno, 2026-10-05: las pruebas se hacen en partida VANILLA "para que no sea tan
   caotico".) Jugar un rato la copia de la campana real con 229 mods bajo el agente: aserciones, memoria, paneles
   cambiados. Lo unico medido: carga con una asercion saltada y 26 s andando sin ninguna mas.
3. Fuente fiable del actor en curso y de las habilidades validas (para validar intenciones sin adivinar).
4. `-disablesteam` en el ejecutable de Steam (con permiso del dueno).
5. E10 (sustituir un heroe en una incursion guardada), E5, E7 (oro en memoria) — para P2/P3 y "traigo mis heroes".
6. Dos maquinas de verdad por ZeroTier (hace falta un amigo o una segunda maquina).

## 9. Paquetes de trabajo

En `docs\PLAN.json` (id, objetivo, entregables, prueba de aceptacion, dependencias, instancias de juego, tipo de
modelo). Los que necesitan el juego van en serie (una maquina).
