# Arquitectura de cooperativo por lockstep determinista para Darkest Dungeon 1

## 0. La decisión que gobierna todo lo demás

Antes de los componentes, hay una decisión de fondo que hay que tomar explícitamente porque cambia el coste del proyecto en un orden de magnitud:

> **No apostamos a que el juego sea determinista. Apostamos a que la divergencia es barata de detectar y barata de reparar.**

El dossier deja tres hechos que apuntan en la misma dirección:

1. El estado completo del RNG es **un `uint32`** (Park–Miller `state = state*16807 mod 2^31−1`, medido por emulación). Reafirmarlo cuesta 4 bytes.
2. El generador se **pasa por referencia** a toda la cadena de resolución de combate (`Behaviors::Combat_StartTurn(prng_minstd&, Actor*)`, `EffectApplyInternal(prng_minstd&, …)`, `Party::CheckForDeath(prng_minstd&)`). Podemos leerlo y escribirlo sin adivinar qué instancia es.
3. El mundo **no se regenera desde semilla: se persiste materializado** (`persist.map.json` 59 KB con tiles/doors/curios, `persist.raid.json` 21 KB), y el códec DSON que ya tienes lo reescribe byte a byte.

Con eso, el RNG deja de ser *algo que esperamos que coincida* y pasa a ser **una entrada más del lockstep**: el secuenciador sella el estado del RNG en cada comando y todos los clientes lo fuerzan antes de ejecutar. Y cuando algo diverge igualmente, la reparación no es "reconstruir el estado por la red", es "transferir un puñado de ficheros persist y recargar", que es exactamente lo que ya sabes hacer.

Segunda decisión estructural, y es la que hace viable el futuro multi-expedición:

> **Las fronteras de sesión coinciden con las pantallas de carga que el juego ya tiene** (pueblo → embarque → mazmorra → regreso). Ahí es donde se transfieren instantáneas, se incorporan jugadores y se reparan desincronizaciones, sin coste percibido.

---

## 1. Modelo de sesiones (día uno, aunque v1 use el caso degenerado)

Un proceso de juego = un estado de campaña. De ahí sale la restricción dura: **un cliente sólo puede estar simulando un dominio a la vez**. Por tanto:

| Dominio | Instancias | Posee | Miembros |
|---|---|---|---|
| `TownSession` | exactamente 1 | estate (oro, baratijas), town (edificios y ranuras), upgrades, quest board, town_event, semana, y el **roster como fondo común** | los jugadores presentes en el pueblo |
| `ExpeditionSession` | 0..N | map + raid + el subconjunto de héroes reservado, su propio carril de RNG | los jugadores dentro de esa mazmorra |

**Libro mayor de reservas del roster.** Cada héroe tiene estado `LIBRE / RESERVADO(expId) / ACTIVO(expId)`. `ROSTER_RESERVE` y `ROSTER_RELEASE` son comandos del log del pueblo, ordenados totalmente, así que la reserva es atómica frente a cualquier otra acción de pueblo. Mientras un héroe está reservado o activo, todo comando de pueblo que lo toque (tratamiento, despido, actividad, equipar baratija) **falla la validación de forma idéntica en los cuatro clientes**.

**Suspensión y reincorporación.** Cuando un jugador embarca, su cliente **deja de aplicar** el log del pueblo. Al volver, no reproduce los comandos perdidos (aplicarlos exigiría que los sistemas de pueblo estuvieran vivos durante la incursión, cosa no verificada): recibe una **instantánea autoritativa del pueblo** y recarga. Eso ocurre en la pantalla de carga de regreso, que ya existe. Es el mismo mecanismo que la recuperación de desincronización y que la incorporación tardía a una expedición: **una primitiva, cinco usos**.

**v1** es el caso degenerado: `TownSession{P1..P4}` + una `ExpeditionSession{P1..P4}`. La generalidad no cuesta código extra si el log de comandos y el ID de dominio están ahí desde el primer commit.

---

## 2. Componentes y responsabilidades

| # | Componente | Responsabilidad | Depende de RE |
|---|---|---|---|
| 1 | **Loader** (`dbghelp.dll` proxy) | Cargarse antes del entry point del EXE; reenviar `MiniDumpWriteDump` | No |
| 2 | **Anchor** | Resolver todas las direcciones por ancla de cadena / RTTI, con auto-test al arrancar y caché por SHA-256 del EXE | Sí |
| 3 | **Bridge** | El conjunto de hooks y los *stubs* de tipo (`prng_minstd`, `Actor`, `Hero`). Todos los offsets de campo viven en **un solo fichero** | Sí |
| 4 | **Determinism Guard** | Leer/escribir estado del RNG, sellar RNG como entrada, generador cosmético aislado, activar la traza de tiradas | Sí |
| 5 | **Command Plane** | Captura de intención (hooks *fork*), códec de comandos, aplicación ordenada, predicados de validez | Sí |
| 6 | **Session Manager** | Dominios, membresía, libro mayor de reservas, presencia ("EN MAZMORRA") | No |
| 7 | **Sequencer** (rol anfitrión) | Orden total, numeración, sellado de RNG, recogida de ACK/checksum, arbitraje de desincronización | No |
| 8 | **Transport** | TCP en estrella hacia el anfitrión, framing, heartbeat, reconexión | No |
| 9 | **Snapshot Service** | Exportar/importar conjuntos de `persist.*` + manifiesto. **Reutiliza tu códec DSON** | No |
| 10 | **Parity Service** | Huella de EXE + DLC + mods (conjunto **y orden** y contenido). **Reutiliza tu gestor de mods** | No |
| 11 | **Overlay/UI** | ImGui sobre SDL/OpenGL: lobby, pantalla de reparto, presencia, consola de diagnóstico | No |
| 12 | **Input Gate** | Filtro en `SDL_PollEvent` según predicado de propiedad | No |
| 13 | **Safety** | Detector del Butcher's Circus y auto-desactivación total; el mod **nunca** toca la pila de red del juego | Parcial |

Reparto de esfuerzo honesto: **los componentes 6–11 son software puro y ya tienes la mitad construida**. Los componentes 3–5 son el proyecto real.

---

## 3. Dónde se engancha el binario, exactamente, y por qué ahí

### 3.1 Vector de carga

**Proxy `dbghelp.dll` en `_windows\win64\`.** Verificado en el dossier: no está en `KnownDLLs`, **no existe en la carpeta del juego** (se carga desde System32), y `Darkest.exe` importa **una sola** función de ella. Por tanto es un **fichero nuevo, no una sustitución**: Steam no lo revierte al verificar integridad ni al parchear. `DllMain(DLL_PROCESS_ATTACH)` corre antes del entry point, con la IAT ya resuelta y sin *delay imports*.

Descartados: `SDL2.dll` / `fmod.dll` (Steam los gestiona y los restaura, y SDL2 exporta 548 funciones), `CreateRemoteThread` (carrera con la inicialización, y comportamiento indistinguible de un inyector para el antivirus), launcher propio (rompe la integración con la biblioteca de Steam sin ganar nada aquí).

### 3.2 Tabla de enganches

Las RVA son de la build actual y sirven **para validar tu escáner, no para hardcodear**. ASLR está activo: todo relativo a `GetModuleHandleW(NULL)`.

| # | Punto | Cómo se localiza | Para qué | Robustez |
|---|---|---|---|---|
| 1 | `SDL_GL_SwapWindow` | IAT por nombre (hoy `base+0xc60970`) | Dibujar overlay; **bombear la red**; aplicar comandos en frontera de frame | Inmune a parches |
| 2 | `SDL_PollEvent` | IAT por nombre (`0xc60a00`) | Capturar/filtrar input; *gating* de propiedad | Inmune |
| 3 | `SDL_GL_CreateContext` | IAT (`0xc60a10`) | Inicializar ImGui con el contexto vivo | Inmune |
| 4 | `CreateMutexW` | IAT KERNEL32 | Renombrar el mutex para permitir 2 instancias en una máquina (**solo desarrollo**; la cadena `"%s is already running…"` confirma la guardia) | Inmune |
| 5 | Constructor y globales de `prng_minstd` | Ancla: cadena `"Rules"` + `strncpy_s` + inmediato `98209`. Hoy fn `0x1404e1b90`, estados RVA `0x2ac4438` ("Rules") y `0x2ac4458` (anónimo); layout `+0x00` vptr, `+0x08` estado, `+0x10` nombre[16] | Leer/escribir semilla | Alta (ancla de cadena) |
| 6 | **`Behaviors::Combat_StartTurn(prng_minstd&, Actor*)`** | Nombre decorado en RTTI | **La frontera de turno.** RCX = el generador vivo, RDX = el actor. Aquí: saber quién actúa, sellar/verificar RNG, emitir checksum, abrir o cerrar el input | Alta |
| 7 | Emisor de acción de combate | Ancla: `"Sending activation: "`, `"Sending turn"`, `"Target index: "`, `"Pass "` (hoy `0x5a4122`, `0x75c7f0`; escriben cabecera `01 04`) | **Capturar la codificación nativa** de "actor, habilidad, objetivo" sin inventarla | Media. **[INCIERTO]** alcanzabilidad en campaña |
| 8 | `Battle::CombatActionProcessor::ReceiveData` (objeto en `Battle+0x838`, registro en `0x596d01`) | Ancla: `"Invalid actor index received for comabat action."` | **Inyectar la acción remota por el camino nativo del juego** | Media. **[INCIERTO]** |
| 9 | `RaidUI::Screen::RaidDisplay::PerformActOutReaction(prng_minstd&, …)` | RTTI | Medir y, si procede, aislar el consumo de RNG por la capa de presentación | Alta para localizar; **[INCIERTO]** si es seguro redirigir |
| 10 | `Darkest::ParseArguments` / singleton `Darkest` (RVA `0x2a54920`) | Ancla: cadena `"enet_mp"` | Leer flags; localizar el byte `+0x1040` | Alta |
| 11 | `GameCommandsManager::AddGameCommandHandler` (`0x447250`) / `ReceiveData` (`0x447430`) | Ancla: `"AddGameCommandHandler: Registering new object with handle: %d"` | **Sólo observación y diagnóstico.** No usarlos como transporte | Alta |
| 12 | `EventManager` / `EventListener<T>` | RTTI (~200 eventos: `HeroDeathEvent`, `EstateCurrencyChangeEvent`, `PartyStepEvent`…) | Alimentar checksums y refrescos de UI **sin parchear código** | Media |
| 13 | `StorageManager` / `FlushSaveDataAsync` | Ancla: `"Warning: FlushSaveDataAsync called from non-main thread!"` | Forzar guardado para instantánea; suprimir escrituras durante un resync | Media |
| 14 | **Chokepoints de pueblo y de raid no-combate** | Sin identificar | Fork de intención | **[INCIERTO] — el mayor bloque de trabajo sin cuantificar del proyecto** |

### 3.3 Por qué **no** enganchamos el input crudo

Hay dos niveles posibles de captura y sólo uno es correcto.

**Nivel crudo (rechazado).** Capturar eventos SDL de ratón/teclado, enviarlos y reproducirlos. Rompe por resolución distinta, tamaño de ventana, animaciones dependientes de tiempo (`SDL_GetTicks` aparece 23 veces), estados de hover y tooltips. La UI **no forma parte de la simulación** y no debe entrar nunca en la red.

**Nivel semántico (elegido).** Capturar la *decisión* en el punto exacto donde la UI se convierte en acción de simulación. Es el nivel que el propio juego usa: `CombatActionProcessor` recibe **índice de actor, habilidad, índice de objetivo**, no coordenadas.

Y la regla que evita la mayoría de las desincronizaciones:

> **Nunca se ejecuta localmente primero.** El hook del chokepoint se comporta como una bifurcación: en el cliente emisor intercepta, **no ejecuta**, y manda `CMD_SUBMIT`. Cuando llega `CMD_COMMIT`, **todos los clientes, incluido el emisor**, llaman a la función original con los mismos parámetros. Un único camino de código para local y remoto.

Esto también explica por qué la UI puede ser libre: **la interfaz es local y gratuita; sólo el modelo está compartido.** Un jugador puede estar en la Abadía mientras otro está en el Gremio; sólo viajan los comandos.

### 3.4 El detalle que hace fácil el checksum de RNG

Al enganchar `Combat_StartTurn(prng_minstd&, Actor*)` recibimos **el puntero al generador que el juego está usando de verdad** en RCX. No hace falta saber si es el global `"Rules"`, el anónimo, o el generador propio de la incursión (`raid+0x52C8`). Leemos `+0x08` (estado) y `+0x10` (nombre) y ya tenemos el carril correcto. Es una propiedad rarísima y muy afortunada de este binario.

---

## 4. Protocolo de red

### 4.1 Transporte

**TCP en estrella hacia el anfitrión, puerto propio (por defecto 33334, configurable).**

Justificación: el tráfico es de decenas de bytes por acción humana en un juego por turnos; el orden total es exactamente lo que un log de comandos quiere, y TCP lo regala; Radmin/Hamachi/ZeroTier presentan una interfaz IP normal. UDP fiable (ENet) no aporta nada aquí y añade superficie.

**Explícitamente NO reutilizamos `Network::MultiplayerAPI` como transporte**, y esto no es pereza:

- El array de IDs está **fijado a 7** (`cmp rax, 7 / jae`, helper con `mov esi, 7`): no hay IDs libres sin parchear cuatro sitios.
- El *gate* anticheat rechaza los IDs `{0, 2, 4}` cuando `MessageMetadata == nullptr` y el byte global de `Darkest+0x1040` es 0. Justo los IDs de control de juego, init de raid y acción de combate.
- **Cualquier fallo de parseo llama a `ReportSuspiciousMatch`.** Un handler nuevo mal alineado no falla en silencio: reporta a PlayFab.
- La topología es 1v1 (una `Connection`, `OwnTeam`/`OtherPlayer`, `PlayerIdx`).
- Todo está tras el DLC del Circus.
- **[INCIERTO]** ni siquiera está verificado que `-enet_mp` funcione en retail.

Usar transporte propio nos deja **completamente fuera** del camino de anticheat y reporte del juego, que es la única exposición material del proyecto. Sí observamos ese bus (hook #11) porque nos enseña la codificación nativa; no lo usamos como tubería.

Puerto 33334 y no 33333 precisamente para no colisionar si alguien lanza el juego con `-enet_mp`.

**Descubrimiento:** entrada manual de IP como camino principal, más un sondeo por broadcast UDP como comodidad. El broadcast se comporta de forma distinta en Radmin, Hamachi y ZeroTier; no se puede depender de él.

### 4.2 Framing y canales

```
[u32 len][u8 canal][payload]
canal 0 = control     1 = log de comandos
canal 2 = cosmético   3 = bulk (instantáneas)
```

El canal 2 tiene una propiedad de diseño explícita: **nunca afecta a la simulación, y perder un mensaje de ese canal no puede desincronizar nada.** Es la misma separación que el propio juego hace con `Battle::CosmeticGameControlMessageProcessor` (msg ID 1, el único de juego que el gate anticheat no protege).

### 4.3 Mensajes

**Control**

```
HELLO          C→H  {protoVer, modVer, playerName, playerId, parityFingerprint}
HELLO_ACK      H→C  {ok, assignedPlayerId, sessionDirectory}
PARITY_REJECT  H→C  {faltan[], sobran[], ordenDistinto[], exeHashMio, exeHashTuyo}
HEARTBEAT      ↔    {monotonicMs}                      1 Hz
PRESENCE       H→*  {playerId, estado, expeditionId}   ← el indicador "EN MAZMORRA"
BYE            ↔    {motivo}
```

`estado ∈ {LOBBY, TOWN, EMBARKING, IN_RAID(expId), DISCONNECTED}`.

**Sesión**

```
SESSION_LIST           H→*  {town, expediciones:[{expId, miembros[], heroes[], quest, semana}]}
EXPEDITION_CREATE      C→H  {expId}
EXPEDITION_JOIN_OFFER  H→C  {expId, de}      ← dispara la pantalla "Unirse a X / Ignorar"
EXPEDITION_JOIN_REQ    C→H  {expId}
EXPEDITION_JOIN_GRANT  H→C  {expId, snapshotId}
EXPEDITION_CLOSE       H→*  {expId, resultado}
```

**Log de comandos** (el corazón)

```
CMD_SUBMIT  C→H  {domainId, clientSeq, playerId, kind, payload}
CMD_COMMIT  H→*  {domainId, seq, playerId, kind, payload,
                  rngStamp{rules:u32, anon:u32, raid:u32}}
CMD_REJECT  H→C  {domainId, clientSeq, motivo}     ← sólo rechazos estructurales
CMD_ACK     C→H  {domainId, seq, csumL1:12B, csumL2:8B}
DESYNC      H→*  {domainId, seq, quienDiverge[], esperado, recibido}
```

`seq` es por dominio, monótono y sin huecos. Un hueco es fatal (TCP no debería producirlos) y dispara resync.

**Tipos de comando** — deliberadamente semánticos, nunca coordenadas:

*Pueblo:* `TOWN_ACTIVITY_ASSIGN{heroId, buildingId, slotId, treatmentId}` · `TOWN_ACTIVITY_CANCEL` · `TOWN_UPGRADE_BUY{buildingId, upgradeId, moneda}` · `TOWN_HERO_RECRUIT{slotDiligencia}` · `TOWN_HERO_DISMISS{heroId}` · `TOWN_TRINKET_EQUIP{heroId, slot, trinketInstanceId}` · `TOWN_TRINKET_SELL` · `TOWN_SKILL_UPGRADE{heroId, skillId, nivel}` · `TOWN_QUEST_SELECT{questId}` · `TOWN_PARTY_SET{expId, rango1..4}` · `TOWN_PROVISION_SET{itemId, cant}` · `TOWN_EVENT_RESOLVE{opcion}` · `TOWN_WEEK_ADVANCE{}` (privilegiado)

*Sesión/roster:* `ROSTER_RESERVE{expId, heroIds[]}` · `ROSTER_RELEASE{expId, heroIds[], deltaRef}` · `ASSIGN_HEROES{expId, mapa[heroId→playerId], marshal}` · `SET_READY{playerId, bool}` · `EMBARK{expId, snapshotId}`

*Mazmorra:* `RAID_ACT{actorIdx, skillId, targetIdx|mask, itemId?}` · `RAID_PASS{actorIdx}` · `RAID_MOVE{dir}` · `RAID_DOOR{doorIdx}` · `RAID_CURIO{curioIdx, interactionId, itemUsedId}` · `RAID_ITEM_USE{itemId, targetHeroId}` · `RAID_LOOT_TAKE{lootIdx, slot}` · `RAID_CAMP{skillId, caster, target}` · `RAID_TORCH{delta}` · `RAID_RETREAT{}` · `RAID_MARSHAL_HANDOFF{toPlayerId}`

*Cosmético (canal 2):* `UI_FOCUS{playerId, screenId, entityId}` · `UI_HOVER{playerId, heroId}` · `CHAT` · `PING`

**Instantáneas (canal 3)**

```
SNAPSHOT_OFFER  {snapshotId, domainId, ficheros[{nombre, tam, sha256}],
                 manifiesto{exeHash, dlcSet, modOrderHash, versionesPersist{}}}
SNAPSHOT_CHUNK  {snapshotId, ficheroIdx, offset, bytes}
SNAPSHOT_APPLY  {snapshotId, accion: LOAD_CAMPAIGN | ENTER_RAID | RESUME}
SNAPSHOT_DONE   {snapshotId, ok, sha256Escrito}
```

Conjuntos por dominio: expedición = `persist.map.json` + `persist.raid.json` + el subárbol de roster de los héroes participantes + el flag `inraid` de `persist.game.json`. Pueblo = `estate` + `town` + `upgrades` + `quest` + `town_event` + `progression` + `game` + `roster`.

### 4.4 El bucle

1. El jugador hace clic. El hook del chokepoint **intercepta y no ejecuta**. Manda `CMD_SUBMIT`.
2. El secuenciador asigna `seq`, **lee su propio estado de RNG** y lo sella en `rngStamp`. Difunde `CMD_COMMIT`.
3. Cada cliente, en la frontera de frame (`SDL_GL_SwapWindow`) y en punto de reposo de la simulación, **fuerza el estado del RNG al sellado**, evalúa el predicado de validez y llama a la función original.
4. Cada cliente calcula L1 y L2 y manda `CMD_ACK`.
5. El anfitrión compara. Si divergen → `DESYNC` → congelar → instantánea.

**Latencia:** 1 RTT para el propio jugador. En LAN/VPN son 5–50 ms, invisible en un juego donde piensas diez segundos cada acción. **No hace falta predicción, ni rollback, ni compensación de latencia.** Ésa es la parte cara del netcode y aquí sobra entera.

**Avance de turno:** no hace falta barrera de tick fija. El turno-barrera lo da la naturaleza del juego: el siguiente comando no puede existir hasta que un humano actúe. La verificación va **un comando por detrás**, que es exactamente donde la queremos.

**[INCIERTO]** — el "punto de reposo de la simulación" (que no estemos a mitad de una animación de habilidad) necesita un predicado que aún no está identificado. Candidato de verificación: encontrar la función que habilita la barra de habilidades y usar ese estado.

---

## 5. Propiedad de héroes, bloqueo de interfaz y pueblo simultáneo

### 5.1 En combate: el caso fácil, y lo es de verdad

DD1 es por turnos y actúa **un actor a la vez**. En el hook `Combat_StartTurn` sabemos qué actor arranca turno. El predicado:

```
inputDesbloqueado = actorEsHeroe(a) && propietario(a) == miPlayerId
```

Consecuencia: **exactamente un cliente tiene el input abierto en cada instante del combate, y cero cuando actúa un monstruo.** No hay conflictos de entrada que resolver, porque no pueden existir. Ésta es la mejor propiedad del proyecto y viene gratis del diseño del juego.

El bloqueo se implementa en `SDL_PollEvent`: cuando `inputDesbloqueado == false`, los eventos de ratón y teclado destinados al juego se neutralizan (`e->type = SDL_FIRSTEVENT`) antes de que el juego los vea, y el overlay dibuja "Turno de <jugador> — <Héroe>". ImGui sigue recibiéndolos.

### 5.2 Fuera de combate, dentro de la mazmorra: el Mariscal

Mover el grupo, abrir puertas, tocar curios, repartir botín, usar antorcha y acampar **no están gated por turno**. Cuatro personas peleándose por la antorcha es un desastre de UX antes que un problema técnico.

Solución: un rol **Mariscal** por expedición, asignado en la pantalla de reparto, transferible con `RAID_MARSHAL_HANDOFF`. El Mariscal emite las acciones no-de-turno. Mecánicamente **es el mismo log de comandos** con otro predicado de validez, así que no añade maquinaria nueva. Excepción razonable: las habilidades de campamento las emite el propietario del héroe que las lanza.

### 5.3 El pueblo simultáneo: sí encaja en lockstep, y así

La objeción habitual ("cuatro jugadores actuando a la vez no es lockstep") confunde **ejecución en paralelo** con **concurrencia de intenciones**. Lockstep sólo exige: mismo estado inicial + misma secuencia ordenada de entradas + simulación determinista.

En el pueblo eso se cumple si y sólo si:

1. Todos aplican los comandos **en el mismo orden total** → lo garantiza el secuenciador.
2. Los comandos son **intenciones**, y la validación ocurre **después** de ordenar → todos aceptan o rechazan idénticamente.
3. **Ningún cliente ejecuta localmente antes** de que el comando vuelva ordenado.

Y como la UI no está simulada, los cuatro pueden navegar pantallas distintas a la vez. **Eso es lo que se ve como "simultáneo" para el jugador**, y es real: cuatro personas trabajando a la vez sobre el mismo pueblo, con un orden global que ninguna percibe porque el retardo es de milisegundos.

**Resolución de conflictos, caso por caso** (todos resueltos por orden total + validación determinista, sin código especial):

| Conflicto | Qué pasa |
|---|---|
| Dos jugadores mandan al mismo héroe a actividades distintas | El primero en `seq` gana; el segundo falla "el héroe ya está en la Taberna" en los cuatro clientes |
| Dos jugadores llenan la última ranura del Sanatorio | El primero la ocupa; el segundo falla "sin ranuras" |
| Dos compras que juntas exceden el oro | Se aplican en orden; la segunda falla por fondos al evaluarse, idénticamente en todos |
| Dos jugadores compran la misma mejora | La segunda es no-op ("ya adquirida"); el reembolso es automático porque **nunca llegó a debitar** |
| Uno embarca un héroe, otro lo manda a tratamiento | `ROSTER_RESERVE` marca `RESERVADO`; el tratamiento falla |
| Avance de semana | Comando privilegiado del anfitrión, sólo con cero expediciones en vuelo y el log drenado |

**Rechazo silencioso en el protocolo, ruidoso en la UI.** Todos los clientes calculan el mismo rechazo; sólo el emisor muestra el aviso. No hace falta ningún mensaje de red para el rechazo semántico.

**Bloqueos blandos para la UX (canal cosmético).** Cuando un jugador abre el panel del Sanatorio, difunde `UI_FOCUS`. Los demás lo ven atenuado con "Ana está aquí". Es **no autoritativo**: si el mensaje se pierde, lo peor que ocurre es que dos personas intenten lo mismo y una reciba un rechazo limpio. Nunca puede desincronizar.

**Congelación de reglas con expedición en vuelo.** Riesgo real señalado en el dossier: si el pueblo compra mejoras mientras hay una incursión activa, cambian las reglas de una partida ya empezada (habilidades de campamento, costes de provisiones, distritos). Mitigación: una **lista negra enumerable** de comandos de pueblo rechazados mientras `expediciones_en_vuelo > 0`. Es corta y explícita, no un candado global.

**[INCIERTO]** — si los paneles de UI del pueblo se refrescan reactivamente ante cambios del modelo o sólo al abrirse. Si es lo segundo, un comando remoto puede dejar la UI local obsoleta. Mitigación: tras aplicar un comando, si afecta al panel abierto localmente, forzar cierre/reapertura. Verificación: instrumentar `EventManager` (`EstateCurrencyChangeEvent`, `HeroRecruitedEvent`) y observar si los paneles abiertos reaccionan.

---

## 6. Pantalla de reparto de héroes

**Cuándo.** Entre "grupo formado" y "embarcar". Se engancha el chokepoint del botón de embarque (`TownUI::Panel::EmbarkParty` / la transición a provisiones) y se bloquea el embarque nativo hasta que los cuatro confirmen.

**Qué muestra.**
- Cuatro ranuras de grupo (rangos 1–4) con retrato, nombre, clase, nivel, aflicción y baratijas.
- Cuatro columnas de jugador, con color asignado y estado de "listo".
- Arrastrar o clic para asignar. Restricción: **cada héroe tiene exactamente un propietario**; un jugador puede tener 0..4.
- Selector de **Mariscal**.
- Botón "Listo" por jugador; el anfitrión sólo puede embarcar con los cuatro listos.

**Cómo se sincroniza.** No es un widget local: `ASSIGN_HEROES{expId, mapa, marshal}` y `SET_READY{playerId, bool}` son **comandos del log del pueblo**. Los cuatro ven exactamente el mismo estado porque pasan por el mismo orden total. Luego `EMBARK{expId, snapshotId}`.

**Implementación.** v1 con Dear ImGui sobre el hook de `SDL_GL_SwapWindow`, con paleta oscura. Es honesto decir que un panel de ImGui sobre la estética de Chris Bourassa desentona; la migración a la UI nativa (`PartySetupDisplay`, `RosterList`, `HeroSlot`, `HeroDragObject` — todos presentes en RTTI, con drag&drop ya implementado y ya conectados a matchmaking) es una fase posterior, opcional, y de coste de RE alto. ImGui primero porque además te da gratis la consola de diagnóstico de red y RNG, que vas a necesitar todo el proyecto.

**Guardado de estado GL:** ImGui cambia programa de shader, blending, VAO y texturas; DD1 usa shaders GLSL propios y su propio blending para niebla y viñeteado. Guardar y restaurar explícitamente, y verificar el frame *siguiente* al del menú, que es donde aparece la corrupción típica.

### La colisión que hay que resolver ahora, no después

El requisito futuro *"unirse a X en la mazmorra y entonces eliges qué héroes llevas"* choca con un hecho duro: **el grupo de DD1 es de 4 héroes**. `allow_smaller_party` permite *menos*, no más. No hay mecánica vanilla de añadir un héroe a un grupo a mitad de incursión, y no hay nada en el dossier que sugiera que el motor lo soporte.

Por tanto la semántica realista del "unirse" es una de estas tres, y conviene elegirla hoy porque cambia la pantalla:

- **(a) Repartición.** El que se une recibe la propiedad de algunos de los 4 héroes ya presentes. Funciona hoy con la maquinaria descrita. Es lo que recomiendo.
- **(b) Ranuras reservadas.** La expedición embarca deliberadamente con 2 héroes y 2 ranuras libres, y el que se une las rellena. **[INCIERTO]** — depende de que el motor tolere añadir un actor al grupo en mitad de la incursión. Verificación: buscar el chokepoint de construcción del `Party` y probar a insertar; expectativa baja.
- **(c) Espectador con voz.** El que se une observa y sugiere. Coste cero, valor bajo.

---

## 7. DLC y mods

Los mods de DD1 son **100 % declarativos**: sombreado de ficheros por ruta, sin código. Consecuencia para el lockstep: un mod cambia tablas de datos, y las tablas cambian **cuántas tiradas se hacen y con qué resultado**. No existe ningún *shim* de compatibilidad posible. La única defensa es la paridad exacta, y la buena noticia es que **ya la tienes construida**.

**Huella de paridad (barrera L0, bloqueante antes de conectar).** SHA-256 sobre la concatenación canónica de:

1. SHA-256 de `Darkest.exe` + buildid del `appmanifest`.
2. Conjunto ordenado de subcarpetas de `dlc/` presentes, más `presented_dlc` del save. (Instalados aquí: crimson_court, color_of_madness, arena_mp, fires_edge, shieldbreaker, musketeer.)
3. La lista **ordenada** de `base_root/persistent_ugcs/applied_ugcs_1_0` **y** de `base_root/applied_ugcs_1_0`, usando la regla `NameInSave`: `PublishedFileId` para Workshop, `<Title>` **crudo sin recortar** para locales — el caso `烈阳之眸 ` con espacio final ya está cerrado con pruebas en tu repo.
4. Hash Merkle de contenido por mod: `sha256(ruta_relativa || sha256(fichero))` ordenado por ruta.
5. Versión del propio mod de cooperativo y versión del protocolo.

**El orden cuenta tanto como la pertenencia.** Mismos mods en distinto orden = gana otro mod el conflicto de fichero = **las habilidades del mismo héroe cambian entre clientes**. Eso no es una injusticia de balance: es corrupción del roster compartido y desincronización garantizada.

**Trampas que la huella debe cubrir, todas documentadas en el dossier:**

- **Carpeta con nombre no ASCII:** el juego la ignora en silencio y el jugador cree que está cargada. Hay que hashear **lo que el juego cargó de verdad** (evidencia: las líneas `Parsing … Json:mods/…` de `app.log`), no lo suscrito.
- **Actualización de Workshop a mitad de campaña:** dos máquinas divergen sin que nadie toque nada. Recomendación operativa: **localizar los mods a `mods\`** para congelarlos (tu gestor ya sabe hacerlo).
- **Steam Cloud:** sincroniza `Documents\Darkest` y pelea contra el intercambio de ficheros. Desactivar para DD1 en **las cuatro** máquinas. Es la trampa más tonta y la que más tiempo cuesta diagnosticar.
- **Versión de persist distinta:** comparar los enteros `version` de cada fichero (`raid`=40993, `estate`=34, `game`=2) además del build del EXE. Con Fire's Edge en circulación esto no es hipotético.
- **`*.load_order.json` no es orden de mods**, es orden de bancos FMOD. No entra en la huella.

**El mod de cooperativo no es un mod de Workshop.** Es un proxy DLL; no participa en el orden de carga ni aparece en `applied_ugcs`. Eso lo mantiene fuera de la superficie de conflicto por rutas.

---

## 8. Modos de fallo, detección y respuesta

### 8.1 Los cuatro niveles de detección

| Nivel | Qué compara | Coste | Cuándo |
|---|---|---|---|
| **L0** Paridad | EXE + DLC + mods (conjunto, orden, contenido) | Una vez | Antes de conectar. **Bloqueante** |
| **L1** RNG | `{rules, anon, raid}` = 12 bytes | Nulo | Cada frontera de comando |
| **L2** Estado | Hash canónico del estado de simulación | Bajo | Cada frontera de comando |
| **L3** Traza | Log nativo de tiradas del juego | Alto | Sólo al depurar, tras un L1/L2 |

**L1 es casi un detector perfecto.** Con un LCG de 32 bits, una tirada de más o de menos en un cliente cambia el estado inmediatamente. Y como sellamos el RNG como entrada, un L1 divergente significa literalmente "alguien consumió tiradas distintas en el último comando", que es un diagnóstico, no un misterio.

**L2, orden canónico obligatorio.** Iterar **por posición de rango y luego por índice de roster; nunca por orden de contenedor, nunca por puntero**. Hashear por actor: HP, estrés, rango, lista de buffs con duración, quirks, banderas de aflicción/virtud, estado de puerta de la muerte, usos de habilidad. Global: número de ronda, orden de iniciativa, inventario del grupo, antorcha. FNV-1a 64 o xxHash64.

Riesgo bajo confirmado: `unordered_map` **no se usa** en este binario (2 cadenas de error de la STL, cero instancias RTTI). El orden de iteración no es una amenaza aquí, lo cual es inusualmente favorable.

**L2 requiere offsets de struct de `Hero`/`Actor`** — el mayor trabajo de RE de esta parte, pero es de sólo lectura y se puede construir incrementalmente. Arrancar con L1 solo es perfectamente jugable.

**[INCIERTO] de alto valor:** el argumento `enabledebughashoutput` aparece en la tabla de `ParseArguments`. Si el juego ya calcula hashes de estado para depuración, **L2 podría ser casi gratis**. Verificación: lanzar con el flag y leer `app.log`. Es el experimento con mejor relación coste/valor de toda la lista.

**L3 es gratis y ya está en el juego:** `PID: %d Name: %s Random int range: %d Value: %d Seed: %d`, con ~49 sitios de `int range` y 31 de `int range A,B` ya instrumentados. Se diffean las dos trazas y la primera línea divergente da el sitio exacto.

### 8.2 Recuperación

En cooperativo contra la IA **no hay incentivo de trampa**, así que no se reconcilia: se impone.

1. `DESYNC` congela el dominio afectado en todos los clientes con overlay "Resincronizando".
2. El anfitrión fuerza guardado (existe `forcesave`; hook #13 para el control fino).
3. Se transfiere el conjunto `persist.*` del dominio por el canal 3, con manifiesto.
4. Los clientes escriben y recargan mediante `SNAPSHOT_APPLY`.
5. Coste: **una pantalla de carga**. En un juego que ya te mete pantallas de carga entre pueblo y mazmorra, es aceptable para un evento raro.

Esto es lo que convierte el proyecto de "tiene que ser perfecto" a "tiene que ser mayormente correcto". Es la diferencia entre 3/10 y 6/10.

**[INCIERTO] crítico:** que un save escrito en mitad de una incursión recargue limpiamente en otra máquina con contenido idéntico. Verificación barata (una tarde): copiar `profile_N` completo a la segunda máquina en mitad de una incursión y continuar.

**[INCIERTO] de alto valor:** el `Darkest::GameProgressControlMessageProcessor` maneja nombres de estado de aplicación (`as_town_visit_start`, `as_load_campaign`, `as_raid_start`). Si esos son transiciones de una máquina de estados de aplicación **dirigibles por red**, tenemos gratis la primitiva "todos cargad la campaña ahora" / "todos entrad en la incursión ahora". Verificación: breakpoint en su `ReceiveData` y traza de lo que hace con esas cadenas.

### 8.3 Tabla de fallos

| Modo | Detección | Respuesta |
|---|---|---|
| Mods/DLC/EXE distintos | L0 al conectar | Rechazo con el mod concreto nombrado |
| Steam actualizó el juego | Hash del EXE al arrancar | El mod se desactiva y pide recalibrar firmas |
| **Una firma no resuelve tras un parche** | Auto-test de arranque: **cada firma debe dar exactamente 1 coincidencia** | El mod se **desactiva limpiamente** diciendo qué firma falló. Nunca continuar con una dirección dudosa: eso produce corrupción de memoria y días de diagnóstico |
| Deriva de RNG | L1 | Congelar + instantánea |
| Divergencia de estado con RNG idéntico | L2 | Congelar + instantánea + volcado L3 |
| Hueco en `seq` | Contador por dominio | Fatal → instantánea |
| Desconexión de un jugador en mazmorra | Timeout de heartbeat (3 s) | El anfitrión emite `ASSIGN_HEROES` reasignando sus héroes a los presentes; la partida sigue |
| **Desconexión del anfitrión** | Timeout | La sesión termina. Todos los clientes tienen estado idéntico, así que cualquiera puede continuar en solitario desde su propio save. Promoción de anfitrión: posible, fase posterior |
| Dos acciones sobre el mismo objeto | Orden total | El segundo recibe rechazo determinista idéntico en todos |
| Tiradas de RNG desde la capa de presentación (`PerformActOutReaction`) | L1 | Ver §8.4 |
| `rand_s` sin auditar en `0x1403cfe01` y `0x140549aa3` | — | **Auditar antes de dar por buena la sincronía.** Si alimentan simulación, hay que engancharlos y hacerlos deterministas |
| Generación de mapa desde `rand_s` (`0x1405e3134`) | Conocido y medido | **Nunca regenerar en dos máquinas.** Generar en el anfitrión y transplantar `persist.map.json` |
| Entrada al Butcher's Circus con el mod cargado | Detector (`MatchmakingDisplay`, `#Status_InCircus`, modo de campaña del DLC) | **Auto-desactivación total.** Regla no negociable, en el README el primer día |
| Corrupción visual tras el overlay | Visual | Guardar/restaurar estado GL |
| Colisión con el overlay de Steam | Visual | Enganchamos en SDL, **por encima** de `gameoverlayrenderer64.dll`, que engancha en `wglSwapBuffers` |
| Guardia de instancia única (dos clientes en una máquina) | `"%s is already running…"` | Hook de `CreateMutexW` con nombre alterado (solo desarrollo) |
| Falsos positivos de antivirus | Empírico | **Alta probabilidad y es el problema práctico más frecuente.** Reservar tiempo real para ello |

### 8.4 El riesgo técnico número uno, nombrado

`RaidUI::Screen::RaidDisplay::PerformActOutReaction(prng_minstd&, Actor*, Actor*, Reaction::Types::eType, bool)` — **la capa de presentación recibe el generador de juego**. Si una reacción o *bark* se omite en un cliente por opciones, idioma, audio desactivado o *timing*, ese cliente consume una tirada que el otro no, y las dos secuencias divergen para siempre. En un lockstep esto es la causa de desincronización número uno.

Dos respuestas posibles, y **no hay que elegir a ciegas**:

- **(a) Redirigir.** Detour que sustituye RCX por un `prng_minstd` cosmético propio. Trivial de implementar. **[INCIERTO]:** los *act-outs* de DD1 pueden aplicar efectos reales (estrés). Si es así, redirigir cambia el juego.
- **(b) Igualar condiciones.** Forzar las mismas opciones de presentación en los cuatro clientes y confiar en L1 para detectar.

**Verificación primero:** el experimento P2 (abajo) mide si diverge y si el resultado se realimenta a la simulación. Sólo entonces se elige.

---

## 9. Plan por fases y experimentos decisivos

| Fase | Contenido | Bloquea a |
|---|---|---|
| **P0** | Paridad L0 + transporte + modelo de sesiones + log de comandos. **Sin ningún hook.** Testeable en aislamiento | — |
| **P1** | Proxy `dbghelp` + overlay ImGui + framework de firmas con auto-test + **kill-switch del Circus** | Todo lo demás |
| **P2** | **Experimento de determinismo (go/no-go).** Dos máquinas, contenido idéntico, semillas forzadas, entradas manuales idénticas, diff de trazas L3. Auditar los dos `rand_s` sin explicar. Medir `PerformActOutReaction`. Probar `enabledebughashoutput` y `textsave` | **Decide la arquitectura entera** |
| **P3** | Hook de `Combat_StartTurn` + propiedad + bloqueo de input. Hito jugable: "un jugador juega, tres miran con la UI bloqueada y checksums verdes" | P4 |
| **P4** | Captura e inyección de acción de combate. **Primer cooperativo real.** Verificar la alcanzabilidad en campaña del par emisor/decodificador (hooks 7 y 8) | P5 |
| **P5** | Acciones de mazmorra no-combate (Mariscal) | P6 |
| **P6** | Pueblo simultáneo. La mayor superficie de chokepoints | P7 |
| **P7** | Multi-expedición, presencia, pantalla "Unirse / Ignorar" | — |

**El experimento P2 es la decisión del proyecto.** Antes de escribir netcode de gameplay: con `-randomseed 12345`, el LCG verificado predice que las líneas `Random int range: … Seed: N` deben mostrar `207482415, 1790989824, 2035175616, 77048696, 24794531, 109854999` en orden. Si coinciden, has confirmado el modelo de RNG de extremo a extremo sin depurador. Si no, hay consumo de RNG que no estás viendo, y eso hay que resolverlo antes que nada.

---

## 10. Veredicto de viabilidad

### Desglose, que es más útil que un número solo

| Bloque | Nota | Por qué |
|---|---|---|
| Transporte + sesiones + log + paridad | **9** | Software puro, cero RE, y tienes construida la mitad (códec DSON, censo de mods, orden de carga) |
| Overlay + pantalla de reparto | **8** | Puntos de enganche verificados por nombre, inmunes a parches |
| Propiedad y bloqueo de input en combate | **7** | Anclado en `Combat_StartTurn(prng_minstd&, Actor*)`, símbolo RTTI real; el juego regala "un actor a la vez" |
| Captura/inyección de acción de combate | **6** | El emisor y el decodificador existen y están localizados, pero su alcanzabilidad en campaña está **sin verificar** |
| Acciones de mazmorra no-combate | **4** | Ningún chokepoint identificado. Superficie amplia: mover, puertas, curios, botín, campamento, objetos |
| Pueblo simultáneo a cuatro | **4** | La mayor superficie de chokepoints y de casos de conflicto. Conceptualmente resuelto; mecánicamente, meses |
| Determinismo sostenido en campaña completa con mods | **5** | Salvado por el RNG-como-entrada y la reparación por instantánea, no por confianza en el motor |
| Multi-expedición futuro | **6** | Arquitectónicamente resuelto por la coincidencia con las pantallas de carga; bloqueado por la semántica del tope de 4 héroes |

### **Veredicto global: 6 / 10**

**Duro pero genuinamente tratable, y más tratable que cualquier proyecto comparable** (Skyrim Together, Seamless Co-op) por tres propiedades concretas y medidas de este binario:

1. **Es por turnos.** Desaparece la mitad cara del netcode: sin predicción, sin rollback, sin interpolación, sin compensación de latencia. 200 ms son irrelevantes.
2. **El RNG es un LCG de 4 bytes pasado por referencia.** Eso convierte "esperar que coincida" en "forzar que coincida", con checksum casi perfecto por 12 bytes por comando. La mayoría de estos proyectos tuvo que construir esa propiedad desde cero; aquí viene de fábrica.
3. **El mundo está materializado, no generado.** `persist.map.json` elimina de golpe la capa de RNG más difícil, y convierte "reproducir la mazmorra" en "copiar un fichero" — que además ya sabes hacer byte a byte.

A eso se suman condiciones de entorno inusualmente buenas: RTTI intacto (3.077 descriptores), CFG desactivado, sin packer ni DRM, sin anti-cheat de kernel, simulación monohilo, `unordered_map` ausente, y un vector de carga (`dbghelp.dll`) que Steam no revierte.

**Lo que baja la nota de 8 a 6, sin adornos:**

- **El inventario de chokepoints está sin mapear.** Combate en campaña, movimiento, curios, botín, campamento, y todo el pueblo. El dossier da nombres RTTI, no direcciones verificadas de funciones. Es el mayor bloque de trabajo sin cuantificar del proyecto, y es donde se va la mayor parte del calendario.
- **Cuatro jugadores en el pueblo a la vez multiplica la superficie de UI**, no la de red. La red ya está resuelta; el trabajo es encontrar y forkear cada chokepoint y mantener coherente cada panel.
- **El tope de 4 héroes por grupo colisiona con la semántica del "unirse trayendo tus héroes".** Hay que decidir hoy entre repartición, ranuras reservadas (dudoso) o espectador.
- **Un proceso, un estado de campaña.** El futuro multi-expedición sólo funciona porque las fronteras coinciden con pantallas de carga. Si esa suposición falla en la verificación, el modelo futuro hay que rediseñarlo.
- **Sin precedentes, sin comunidad, un mantenedor**, y el juego **sigue recibiendo parches** (build del 18 ago 2026 verificada en esta máquina).

**Recomendación de alcance.** "Cooperativo completo de campaña a cuatro con pueblo compartido" es un proyecto de años. **"Cuatro jugadores se reparten los cuatro héroes de una incursión, el pueblo se gestiona por turnos entre semanas"** es un proyecto de meses, es demostrable, y es exactamente el cimiento del que crece todo lo anterior sin tirar nada: el pueblo simultáneo (fase P6) es aditivo sobre el mismo log de comandos, no una reescritura. Empieza por ahí y el proyecto sobrevive.