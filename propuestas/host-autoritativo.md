# Arquitectura: HOST AUTORITATIVO CON CLIENTE ESPEJO — Darkest Dungeon 1 cooperativo (4 jugadores, LAN/VPN)

---

## 0. La corrección estructural que hay que hacer al enunciado, antes de nada

El enunciado dice «una instancia manda». **Eso no puede ser literal, y el motivo es el requisito futuro que tú mismo pusiste.** Si mañana puede haber a la vez el pueblo compartido y dos mazmorras, la instancia autoritativa tendría que estar simultáneamente en la pantalla de pueblo y en dos raids. Un `Darkest.exe` está en *una* pantalla. Si atas la autoridad a la instancia del anfitrión, la primera vez que el anfitrión embarca, el pueblo se queda sin dueño.

**Decisión: la autoridad no es una instancia del juego, es un proceso.** Un servicio que vive en la máquina del anfitrión, con su propio almacén de estado, su propio reloj y su propio registro de operaciones, y que **no depende del estado de pantalla de ningún juego**. Las cuatro instancias de `Darkest.exe` —incluida la del anfitrión— son todas *participantes espejo*.

Esto no encarece la v1: es el mismo trabajo, colocado en el sitio correcto. Y convierte el requisito futuro de «varias expediciones a la vez» en una cuestión de instanciar otra sesión, no en un rediseño.

La segunda decisión estructural, y es la que más trabajo ahorra:

**Ese proceso autoridad es .NET y reutiliza el códec DSON y el gestor de mods que ya tienes construido y probado.** `DsonFile.cs`, `DsonNode.cs`, `DsonHash.cs`, `LoadOrderService.cs`, `SaveSyncService.cs` ya existen, ya hacen round-trip 19/19 byte a byte, y ya saben leer y escribir las dos listas `applied_ugcs_1_0`. El DLL inyectado en C++ queda reducido a lo caro y frágil (hooks, overlay, captura e inyección de acciones) y **no toca ni un byte de formato de guardado**. Eso es probablemente la mitad del riesgo del proyecto eliminado por reutilización.

---

## 1. Modelo de sesiones y estado canónico

### 1.1 Topología lógica

```
                    ┌─────────────────────────────────────┐
                    │  BASTIÓN  (autoridad, proceso .NET) │
                    │  · WorldState canónico              │
                    │  · Registro de operaciones (WAL)    │
                    │  · Arrendamientos de roster         │
                    │  · Gestor de sesiones               │
                    │  · Códec DSON + paridad de mods     │
                    └───┬───────────┬───────────┬─────────┘
             TCP        │           │           │
        ┌───────────────┘           │           └──────────────┐
        │                           │                          │
 ┌──────┴──────┐            ┌───────┴─────┐            ┌───────┴─────┐
 │ ENLACE (.NET)│           │ ENLACE      │            │ ENLACE      │
 │  pipe local  │           │             │            │             │
 ├──────────────┤           ├─────────────┤            ├─────────────┤
 │ Darkest.exe  │           │ Darkest.exe │            │ Darkest.exe │
 │ + AGENTE.dll │           │ + AGENTE.dll│            │ + AGENTE.dll│
 └──────────────┘           └─────────────┘            └─────────────┘
   máquina anfitriona          jugador 2                  jugador 3/4
```

El Bastión y el Enlace son el mismo binario en dos modos. En la máquina anfitriona corren los dos (Bastión + Enlace + juego).

**Por qué un sidecar y no todo dentro del DLL:** el Enlace hace tres cosas que en C++ dentro del proceso del juego son caras o peligrosas —escribir ficheros `persist.*` con round-trip validado, calcular la huella de contenido recorriendo 404 mods, y mantener el socket vivo mientras el juego está congelado cargando una mazmorra. Fuera del proceso, ninguna de las tres puede tumbar el juego.

### 1.2 Estado canónico: qué es y quién lo posee

```
WorldState
├── Estate      gold, bust, portrait, deed, crest, shard, memory, blueprint,
│               estate_items, trinkets (bóveda)          [MEDIDO en persist.estate.json]
├── Town        buildings[], activities[], deck_based_stage_coach,
│               nomad_wagon, camping_trainer, disease_treatment,
│               quirk_treatment, hero_recruit[]           [MEDIDO en persist.town.json]
├── Upgrades    árbol completo de mejoras                 [persist.upgrades.json]
├── Quests      quests[], goal_ids, completion_reward     [MEDIDO en persist.quest.json]
├── Roster      heroes[] indexado por GUID, nextGuid      [MEDIDO en persist.roster.json]
├── Progression rng_seed, week, flags de logro, has_dlc_* [MEDIDO en persist.progression.json]
├── TownEvent   rng_seed, last_town_event_week            [MEDIDO en persist.town_event.json]
└── Sessions
    ├── TOWN (singleton, siempre existe)
    └── EXPEDITION[0..n]  (v1: n≤1; arquitectura: n arbitrario)
```

**Hallazgo medido hoy que resuelve la identidad de héroe:** `persist.roster.json` contiene `nextGuid`, `last_party_guids`, `controlling_actor_guid`, `guarded_guid`, `source_guid`. El juego **ya asigna GUIDs a los héroes** con un asignador monótono en el propio roster. No hay que inventar identidad: `heroGuid` es la clave primaria de todo el protocolo. El índice de ranura del roster no sirve (se reordena al despedir/reclutar); el GUID sí.

**Hallazgo medido que resuelve la paridad de DLC:** `persist.progression.json` contiene literalmente `has_dlc_445700`, `has_dlc_580100`, `has_dlc_702540`, `has_dlc_735730` (Crimson Court, Shieldbreaker, Color of Madness, Musketeer). La paridad de DLC no es una inferencia de carpetas: es un conjunto de banderas booleanas en el save, comparables campo a campo.

### 1.3 Arrendamiento de roster (la pieza que hace posible el futuro)

```
HeroLease {
  heroGuid   : u32
  state      : LIBRE | RESERVADO | EN_EXPEDICION | LIQUIDANDO
  ownerPlayer: u8   | null      // quién lo controla, si está en expedición
  sessionId  : u16  | null      // en qué expedición
  epoch      : u64              // versión, para rechazar escrituras rancias
}
```

Reglas invariantes, aplicadas por el Bastión y por nadie más:

1. Un héroe está en **exactamente una** sesión. `RESERVADO` y `EN_EXPEDICION` lo excluyen del pueblo: no se le puede meter en el Abadía, no se le puede despedir, no se le pueden cambiar baratijas.
2. La reserva es **durable**: se escribe en el WAL antes de confirmar el embarque. Si el Bastión se cae con una expedición en vuelo, al reiniciar sabe que esos cuatro héroes no están disponibles.
3. La liquidación (`EXPEDITION_SETTLE`) es la única operación que devuelve héroes a `LIBRE`, y es atómica con la aplicación del botín.

**En la v1 esto parece gratis** —los cuatro jugadores están en la misma mazmorra, no queda nadie en el pueblo, así que nunca hay contención—. Ése es exactamente el motivo para construirlo ahora: cuesta poco cuando no hay conflictos y es imposible de retrofitear después.

El indicador de presencia «EN MAZMORRA» que pediste para el futuro sale del mensaje `PRESENCE` (§6), y se implementa en la v1 aunque sólo tenga un valor posible. Cuesta veinte líneas y es la mitad de la interfaz de la v2.

---

## 2. Componentes y responsabilidades

| Componente | Lenguaje | Responsabilidad | Lo que NO hace |
|---|---|---|---|
| **Cargador** (`dbghelp.dll` proxy) | C++ | Ejecutarse en `DLL_PROCESS_ATTACH`, reenviar `MiniDumpWriteDump`, cargar el Agente | Nada más. Cero lógica |
| **Anclajes** | C++ | Resolver todas las direcciones por firma/RTTI/cadena, cachear por hash del exe, **fallar ruidosamente** | Nunca continuar con resolución parcial |
| **Agente** | C++ | Overlay ImGui, captura y filtrado de input, lectura/escritura de los estados RNG, captura de intenciones, inyección de acciones remotas, escritura de la superficie mínima de memoria | Formato de guardado. Red. Decisiones |
| **Puente IPC** | C++ / .NET | Named pipe Agente↔Enlace, cola de mensajes drenada **una vez por frame** | Bloquear el hilo del juego |
| **Enlace** | C# | Socket, reensamblado de blobs, escritura validada de `persist.*`, cálculo de la huella de contenido, UI de arranque y diagnóstico | Decidir nada; es un espejo |
| **Bastión** | C# | WorldState, WAL, arrendamientos, cerrojos de pueblo, orden total de operaciones, sellado RNG de cada acción de combate, resincronización | Simular combate |

**La regla de hilos, que es una fuente clásica de cuelgues:** el Agente sólo toca estructuras del juego dentro del hook de `SDL_GL_SwapWindow` y de `SDL_PollEvent`, ambos en el hilo principal. Todo lo que llega de la red se encola y se drena en el límite de frame. Nunca hay un hilo de red tocando memoria del juego. El binario ya avisa de esta clase de error por su cuenta (`Warning: FlushSaveDataAsync called from non-main thread!`).

---

## 3. Dónde se engancha el binario, exactamente, y por qué ahí

Direcciones en RVA (ASLR está activo: `DYNAMIC_BASE=True`; resuelve siempre contra `GetModuleHandle(NULL)`, nunca uses VA absolutas).

| # | Punto | RVA / ancla | Por qué ahí |
|---|---|---|---|
| 1 | **Carga: proxy `dbghelp.dll`** | fichero nuevo en `_windows\win64\` | No está en `KnownDLLs` (verificado), **no existe en la carpeta del juego** → es un fichero añadido, no modificado: la verificación de integridad de Steam y los parches no lo tocan. `Darkest.exe` importa **1** función de él. `DllMain` corre antes del entry point |
| 2 | **IAT `SDL_GL_SwapWindow`** | IAT RVA `0xc60970` | Único punto de fin de frame. Tres funciones a la vez: dibujar el overlay, **drenar la cola de red en el hilo del juego**, y muestrear el estado. Resolución por nombre → inmune a recompilaciones. Se engancha aquí y no en `wglSwapBuffers` para no pisar `gameoverlayrenderer64.dll` de Steam |
| 3 | **IAT `SDL_PollEvent`** | IAT RVA `0xc60a00` | Único punto de entrada de input. Aquí se implementa **toda la propiedad de héroes en la v1**: si el turno no es tuyo, el evento se neutraliza (`e->type = SDL_FIRSTEVENT`) y no llega al juego. No hay que parchear la máquina de turnos |
| 4 | **Estados RNG globales** | `0x2ac4438` («Rules»), `0x2ac4458` (anónimo) | **No se engancha el generador.** El paso está inlined ~21 veces (`imul r,r,16807`), así que engancharlo es inviable — pero es innecesario: el estado completo es **un `uint32`** en una dirección conocida. Leer y escribir 4 bytes cubre todo el control de RNG |
| 5 | **Semilla de incursión** | `raidObj + 0x52C8` | El objeto de raid guarda su propia semilla («Initial Raid» en el log). Tercer `uint32` de la tripleta de barrera |
| 6 | **Confirmación de habilidad en combate** | anclar por RTTI `Battle::CombatActionProcessor` (vft `0xe8f748`) + vtables de `RaidUI` | Doble uso: capturar la intención del dueño, e **inyectar** la acción remota en las otras tres máquinas. **INCIERTO**: la función exacta que la UI llama al confirmar. Ver §12 |
| 7 | **Confirmación de embarque** | ctor de `TownUI::Panel::EmbarkParty` / botón Embark | Abre la pantalla de reparto de héroes y bloquea hasta `EMBARK_GO` |
| 8 | **Transiciones de pantalla** | ctor/dtor de `TownUI::Screen::TownDisplay` y de las pantallas de edificio | Frontera de sincronización del pueblo (§5.3). Aquí se empujan y se leen los deltas, aprovechando que el widget se está construyendo de todos modos |
| 9 | **`EventManager` / `EventListener<T>`** | ~200 eventos con nombre: `EstateCurrencyChangeEvent`, `HeroDeathEvent`, `HeroRecruitedEvent`, `HeroDismissedEvent`, `PartyStepEvent`, `BattleAttackEvent` | Es un punto de enganche **mucho** mejor que parchear funciones: te da los deltas ya semantizados y con nombre. **INCIERTO**: si se pueden registrar oyentes desde fuera |
| 10 | **`CreateMutexW`** (IAT KERNEL32) | — | Sólo para dos instancias en una máquina durante desarrollo. El binario tiene guardia de instancia única (`"%s is already running, this instance will be closed"`) |
| 11 | **Guardia del Circo** | ctor de `TownUI::Panel::MatchmakingDisplay` | **Primera línea de código del proyecto.** Al detectarlo, el mod se autodesactiva por completo |
| 12 | **Escritura de saves** | anclar por la cadena `"Warning: FlushSaveDataAsync called from non-main thread!"` | Saber cuándo el juego escribe, para no competir con nuestras escrituras de perfil |

### Lo que deliberadamente NO se engancha

- **`Network::MultiplayerAPI::GameCommandsManager`** (RVA `0x447250` / `0x447430`) — ver el veredicto en §10.
- **El byte de puerta anticheat en `Darkest+0x1040`** (RVA `0x2a55960`) y `disable_local_anticheat_checks` (`+0x1044`).
- **`Darkest::ParseArguments`** (RVA `0x3c99e0`) y los flags `-enet_mp` / `-send_game_data` / `-accept_remote_game_data`.
- **`Darkest::EnableMultiplayer`**.

Motivo único y suficiente: cualquier fallo de parseo en esas rutas llama a `ReportSuspiciousMatch`, que envía telemetría a PlayFab. Un cooperativo de campaña no tiene ninguna razón para tocar la infraestructura en línea de Red Hook, y sí una razón excelente para no hacerlo.

---

## 4. Estado a replicar, por qué canal y con qué frecuencia

El principio de diseño: **nada es periódico. Todo es dirigido por evento.** Es un juego por turnos; una replicación por tick sería puro desperdicio y una fuente de deriva.

| Estado | Canal | Disparador | Tamaño típico |
|---|---|---|---|
| Pueblo en bloque (`estate`, `town`, `upgrades`, `quest`, `progression`, `town_event`, `game`) | Blob DSON comprimido → escrito al perfil del cliente por el Enlace | Unirse a la sesión · fin de semana · vuelta de expedición | ~190 KB → ~30 KB comprimido |
| Roster en bloque | Subárbol DSON | Igual | 29 KB → ~6 KB |
| `map` + `raid` | Blob DSON | Embarque; y unirse a expedición en curso (v2) | 80 KB → ~15 KB |
| Oro / reliquias | Escritura de memoria + `TOWN_COMMIT` | Cada confirmación | 16 B |
| Arrendamientos y cerrojos | `TOWN_LOCK_*` | Al empezar/terminar de interactuar | 24 B |
| Presencia | `PRESENCE` | Cambio de pantalla, y 1 Hz de refresco | 32 B |
| Acción de combate | `RAID_COMMIT` | Por acción | 24–64 B |
| Barrera RNG + checksum | `RAID_BARRIER` | Por turno | 28 B |
| Cursor / hover | `CURSOR`, `HOVER` | ≤10 Hz, coalescido, descartable | 8 B |
| Latido | `HEARTBEAT` | 1 Hz | 12 B |

Caudal en régimen: unos pocos KB por minuto. Los picos son las fronteras de sesión (~50 KB). Sobre Radmin/Hamachi/ZeroTier esto es irrelevante incluso con el peor enlace.

### 4.1 El modelo de dos niveles, que es la idea central

**Nivel de bloque: el fichero de guardado es el canal de estado masivo.** No hay que ingenierizar en reversa el modelo de datos del pueblo para replicarlo: se transfiere el subárbol DSON y el Enlace lo escribe en el perfil del cliente antes de que cargue. El códec ya garantiza round-trip byte a byte y ya se niega a escribir lo que no puede reconstruir. Esa regla se extiende: **tampoco se envía lo que no supera el round-trip.**

**Nivel de delta: la red lleva sólo mutaciones y turnos.** Docenas de bytes.

Esto es lo que hace el proyecto abordable. La alternativa —replicar el pueblo campo a campo— exige decodificar semánticamente `persist.town.json` (48 KB, 321 identificadores distintos medidos) y `persist.upgrades.json` (56 KB). Con el modelo de dos niveles, sólo hay que decodificar la **superficie mínima de escritura** (§8.4), que son ocho o nueve campos.

---

## 5. Serialización

### 5.1 Mensajes de control

POD little-endian a mano, sin reflexión ni dependencias. Trama:

```
u32 length | u16 type | u16 schemaVer | u32 seq | u8[] payload
```

`schemaVer` **por mensaje**, no global: permite evolucionar un mensaje sin romper la sesión. Cadenas: `u16 len + UTF-8` (imprescindible: hay mods con nombres CJK y con espacios finales significativos; el caso `烈阳之眸 ` ya está cerrado con pruebas en `NameInSave`). Identificadores de contenido (`skillId`, `trinketId`, `questId`) van como cadena, nunca como índice: los índices dependen del orden de mods.

Rechazo explícito de protobuf/flatbuffers: añaden dependencia y no resuelven el problema real, que no es el formato de cable sino el modelo del juego.

### 5.2 Blobs de estado

Subárboles DSON crudos, comprimidos (Deflate), troceados en `BLOB_CHUNK` de 32 KB, con SHA-256 del blob completo en la cabecera.

La propiedad del códec que lo hace posible: **`DsonNode.Value` guarda bytes crudos sin interpretar y `OriginalPadding` conserva el relleno**. Se pueden trasplantar subárboles enteros conociendo sólo nombres y estructura, no tipos ni semántica. Para «mover al héroe GUID 7 de la partida canónica a la partida del cliente 3» eso es suficiente.

Advertencia ya conocida: `OriginalPadding` sólo se repone si la longitud coincide; un campo trasplantado recibe ceros donde el juego dejaba basura. Rompe la identidad byte a byte pero no la validez. **Todo trasplante se valida abriendo el juego, no sólo releyendo el fichero.**

### 5.3 Superficie de escritura en memoria

La lista corta y cerrada de lo que el Agente escribe directamente en el proceso del juego:

1. `Estate.gold` (y las cinco reliquias)
2. Los tres estados RNG (§3, puntos 4 y 5)
3. Ocupación de ranura de actividad de edificio
4. Presencia/ausencia de un héroe en el roster en caliente

Todo lo demás va por frontera de pantalla o por fichero. Cada elemento nuevo en esta lista es deuda de mantenimiento con cada parche; que la lista sea corta y esté escrita es una decisión de diseño, no un accidente.

---

## 6. Protocolo de red

Transporte: **TCP, una conexión por cliente, estrella hacia el Bastión, con `TCP_NODELAY`.** No ENet, no UDP fiable, no GameNetworkingSockets. Sobre una VPN no hay NAT que atravesar, y en un juego por turnos la fiabilidad ordenada gratuita de TCP vale más que cualquier ganancia de latencia. El único tráfico que se beneficiaría de UDP son los cosméticos, y son descartables por definición. Puerto configurable; **selector de adaptador obligatorio en la UI de arranque** (Radmin da 26.x, Hamachi 25.x, ZeroTier 10.x/172.x) — la causa número uno de «no conecta» es enlazar al adaptador equivocado.

### 6.1 Catálogo de mensajes

**0x0_ Sesión**

| Tipo | Nombre | Campos |
|---|---|---|
| `0x01` | `HELLO` | protoVer u16, modVer u32, playerUuid u128, playerName str |
| `0x02` | `PARITY_MANIFEST` | exeSha256 b32, buildId u32, dlcFlags{has_dlc_445700,580100,702540,735730,…}, persistVersions[{file,version}], mods[{identity str, orden u16, contentHash b32}] |
| `0x03` | `PARITY_VERDICT` | ok u8, diffs[{clase, nombre, esperado, obtenido}] |
| `0x04` | `WELCOME` | playerId u8, worldEpoch u64, sessions[] |
| `0x05` | `REJECT` | reason enum, detail str |
| `0x06` | `HEARTBEAT` | tMs u64 |
| `0x07` | `BYE` | reason enum |

**0x1_ Mundo y roster**

| `0x10` | `WORLD_SNAPSHOT` | epoch u64, blobId u32, kind{TOWN_BULK,ROSTER,MAP,RAID}, sha256, totalLen |
| `0x11` | `BLOB_CHUNK` | blobId u32, idx u16, total u16, bytes[] |
| `0x12` | `ROSTER_LEASE_STATE` | [{heroGuid u32, state u8, ownerPlayer u8, sessionId u16, epoch u64}] |
| `0x13` | `PRESENCE` | playerId u8, screen{FRONTEND,TOWN,EMBARK,RAID,OFFLINE}, sessionId u16, label str |

`PRESENCE` es literalmente el indicador «EN MAZMORRA» del requisito futuro. Se implementa en la v1.

**0x2_ Pueblo**

| `0x20` | `TOWN_LOCK_REQ` | objKind u8, objId u64 |
| `0x21` | `TOWN_LOCK_GRANT` | objKind, objId, leaseId u32, ttlMs u32 |
| `0x22` | `TOWN_LOCK_DENY` | objKind, objId, holderPlayer u8 |
| `0x23` | `TOWN_LOCK_RELEASE` | leaseId u32 |
| `0x24` | `TOWN_INTENT` | intentId u32, verb u16, args |
| `0x25` | `TOWN_COMMIT` | intentId u32, seqGlobal u64, deltas[] *(difusión)* |
| `0x26` | `TOWN_REJECT` | intentId u32, reason enum, valorAutoritativo |
| `0x27` | `TOWN_BARRIER_REQ` / `0x28` `TOWN_BARRIER_GRANT` | para operaciones que exigen quiescencia |

Verbos: `SPEND_GOLD`, `SPEND_HEIRLOOM`, `PLACE_HERO_ACTIVITY`, `REMOVE_HERO_ACTIVITY`, `RECRUIT_HERO`, `DISMISS_HERO`, `BUY_PROVISION`, `EQUIP_TRINKET`, `UNEQUIP_TRINKET`, `UPGRADE_BUILDING`, `UPGRADE_HERO_SKILL`, `UPGRADE_HERO_GEAR`, `TREAT_QUIRK`, `LOCK_QUIRK`, `SELECT_QUEST`, `ADVANCE_WEEK`.

**0x3_ Expedición**

| `0x30` | `EXPEDITION_OPEN` | expId u16, questId str, openerPlayer u8, mode{FORM,JOIN} |
| `0x31` | `EXPEDITION_INVITE` | expId u16, toPlayer u8, questInfo *(futuro: «Unirse a X / Ignorar»)* |
| `0x32` | `HERO_CLAIM` | expId, heroGuid u32, playerId u8 *(petición)* |
| `0x33` | `ASSIGNMENT_STATE` | expId, [{heroGuid, playerId}], partyOrder[4], readyMask u8 *(difusión, autoritativo)* |
| `0x34` | `READY` | expId, ready u8 |
| `0x35` | `EMBARK_GO` | expId, rulesSeed u32, anonSeed u32, raidSeed u32, mapBlobId, raidBlobId, provisions[] |
| `0x36` | `EXPEDITION_SETTLE` | expId, heroDeltas blob(DSON), lootDelta, questResult |
| `0x37` | `EXPEDITION_ABORT` | expId, reason |

**0x4_ Incursión y combate**

| `0x40` | `RAID_TURN_GRANT` | expId, turnNo u32, actorGuid u32, ownerPlayer u8, deadlineMs u32 |
| `0x41` | `RAID_INTENT` | expId, turnNo, actorGuid, verb u8, skillId str, targetMask u16, itemId str |
| `0x42` | `RAID_COMMIT` | expId, turnNo, actorGuid, verb, args, **preRules u32, preAnon u32, preRaid u32** *(difusión)* |
| `0x43` | `RAID_BARRIER` | expId, turnNo, postRules u32, postAnon u32, postRaid u32, stateHash u64 |
| `0x44` | `RAID_DESYNC` | expId, turnNo, myHash u64, hostHash u64 |
| `0x45` | `RAID_RESYNC_BEGIN` | expId, mapBlobId, raidBlobId, rosterSubtreeBlobId, rngTriplet |
| `0x46` | `RAID_RESYNC_DONE` | expId, turnNo |
| `0x47` | `RAID_MOVE` | expId, verb{ADVANCE,RETREAT,OPEN_DOOR,INTERACT_CURIO,CAMP,SCOUT,USE_ITEM,TORCH}, args *(mismo régimen de commit)* |
| `0x48` | `RAID_END` | expId, result |

**0x5_ Cosmético** (`CURSOR`, `HOVER`, `PING`, `CHAT`) — mejor esfuerzo, coalescido, **jamás afecta a la simulación**.

**0x6_ Control** (`PAUSE`, `HERO_OWNERSHIP_TRANSFER`, `AUTHORITY_WAL_ACK`).

### 6.2 Las tres reglas de ordenación

1. **El Bastión asigna un `seqGlobal` monótono a toda operación confirmada.** Los clientes aplican estrictamente en orden de `seqGlobal`. Hueco detectado → petición de reenvío; hueco irrecuperable → resincronización.
2. **Cero predicción local. Nunca.** Incluido el dueño del héroe: envía `RAID_INTENT`, espera `RAID_COMMIT`, y entonces aplica —igual que los otros tres. Cuesta un RTT (1–30 ms en VPN, invisible en un juego donde piensas diez segundos) y elimina de raíz la clase de fallo «el actuante aplicó antes y divergió».
3. **El Bastión sella cada `RAID_COMMIT` con la tripleta RNG previa.** Antes de ejecutar la acción, las cuatro máquinas escriben esos tres `uint32` en `0x2ac4438`, `0x2ac4458` y `raid+0x52C8`. La deriva de RNG no se acumula: se resetea en cada acción.

Esa tercera regla es la que convierte el determinismo de «esperanza» en «invariante comprobable», y sólo es posible porque el generador es Park–Miller con estado de 32 bits (`x = x·16807 mod 2³¹−1`, verificado por emulación de 200.000 pasos) en direcciones conocidas. Con un Mersenne Twister de 624 palabras esto no se podría hacer.

---

## 7. Propiedad de héroes y control de turno

### 7.1 Asignación

`heroGuid → playerId`, escrita sólo por el Bastión, difundida en `ASSIGNMENT_STATE`. Un jugador puede poseer de 0 a 4 héroes; todos los héroes del grupo deben tener exactamente un dueño para que el embarque se desbloquee.

### 7.2 Aplicación durante la incursión, en tres capas

**Capa 1 — Portería de input (v1, barata y robusta).** El Agente lee el actor activo del combate. Si su `heroGuid` no me pertenece, `SDL_PollEvent` neutraliza los eventos de juego y el overlay muestra «Turno de Ana — Vestal». No se parchea la máquina de turnos, no se toca el motor de combate. Sólo eso ya da la sensación completa de propiedad compartida.

**Capa 2 — Captura de intención.** Cuando sí es mi turno, el hook de confirmación de habilidad (§3, punto 6) **intercepta y no deja pasar** la acción; la empaqueta en `RAID_INTENT` y la envía.

**Capa 3 — Inyección de la acción.** Al llegar `RAID_COMMIT`, las cuatro máquinas escriben la tripleta RNG y ejecutan la acción llamando a la misma función que habría llamado la UI. **Éste es el punto de mayor riesgo técnico del proyecto** (§12).

### 7.3 Turnos de monstruo

El motor **ya tiene** una vía por la que las decisiones de la IA de monstruos llegan por red: `Battle::GetNetworkAISelectSkill(ActorCombatSkill const*&, bool&)` y `MonsterBrain::ReceiveData`. Eso es una salida de emergencia real, no una hipótesis.

Plan: en la v1, **confiar en el determinismo** para los monstruos, con barrera de checksum en cada turno. La tripleta RNG se sella también antes del turno de monstruo. Si la medición muestra divergencia, se añade `MONSTER_COMMIT` con inyección explícita. Se diseña el hueco en el protocolo; no se implementa hasta que haga falta.

### 7.4 Navegación fuera del combate

Avanzar de sala, abrir puertas, curios, campamento, antorcha, uso de objetos: mismo régimen (`RAID_MOVE` → intent → commit). Aquí la propiedad no es por héroe sino por **turno de mando**: por defecto el que abrió la expedición conduce, con un botón de «pasar el mando». Es más simple que negociar cada paso y refleja cómo se juega de verdad.

---

## 8. El pueblo simultáneo: taxonomía de objetos y resolución de conflictos

Es el caso difícil, y la razón es que el dossier ya lo estableció con precisión: **no hay fusión natural**. El número de semana, las ranuras de actividad, el árbol de mejoras y la lista de misiones no admiten CRDT. Por tanto: un solo escritor, y conflictos resueltos por rechazo, no por mezcla.

### 8.1 Taxonomía

| Clase | Ejemplos (nombres medidos en los saves) | Política |
|---|---|---|
| **Contadores fungibles** | `gold`, `bust`, `portrait`, `deed`, `crest`, `shard`, `memory`, `blueprint` | **Sin cerrojo.** Comprobar-y-aplicar en el Bastión. El perdedor recibe `TOWN_REJECT` con el saldo autoritativo |
| **Objetos exclusivos** | un `heroGuid` concreto · una ranura de `activities` de un edificio · una entrada de `hero_recruit` (diligencia) · una quest concreta · una instancia de baratija | **Cerrojo con arrendamiento.** Se pide al empezar a interactuar, TTL ~20 s refrescado por actividad, se libera al confirmar o cancelar |
| **Acciones globales serializadas** | `ADVANCE_WEEK` · `UPGRADE_BUILDING` (cambia costes y reglas) · rerol de `town_event` | **Barrera.** Sólo con cero cerrojos vivos y cero expediciones en vuelo |
| **Inventario compartido** | `estate_items`, `trinkets` de la bóveda | Cerrojo por instancia; el stack es contador |

La categoría «acciones globales» resuelve directamente el riesgo que el dossier identificó: si alguien compra mejoras mientras hay una incursión en vuelo, cambia las reglas de una partida ya empezada. La barrera lo prohíbe por construcción.

### 8.2 Resolución de conflictos: reglas ordenadas y explícitas

1. **Orden total por llegada al Bastión.** Hay una sola autoridad, así que su orden de recepción *es* el orden canónico. No hacen falta relojes vectoriales ni versiones distribuidas.
2. **Cerrojo:** el primero en llegar lo obtiene; el segundo recibe `TOWN_LOCK_DENY` con el nombre del poseedor.
3. **Débito de contador:** comprobación de fondos en el momento de la confirmación. Perdedor → `TOWN_REJECT{reason=INSUFFICIENT_FUNDS, gold=N}`.
4. **Nada se fusiona.** El perdedor deshace. Se dice así en la UI, sin eufemismos.
5. **Los cerrojos son visibles en vivo** en el overlay: «Ana está mirando a Reynauld», «Luis está en el Herrero». Esto es lo que hace que se sienta cooperativo en lugar de una pelea. Es una función de UI, pero es lo que decide si el pueblo simultáneo es agradable o insufrible.

### 8.3 Sin optimismo

Cero UI optimista. Todo pasa por la autoridad y se aplica cuando vuelve. A 1–40 ms de VPN el clic se siente instantáneo, y a cambio desaparecen todos los estados de deshacer visual. Es una simplificación grande y se compra barata.

### 8.4 Cómo ve un cliente lo que hizo otro: sincronización por frontera de pantalla

Éste es el recorte de alcance deliberado de la v1, y conviene explicitarlo.

El problema: cada `Darkest.exe` tiene su propio estado de pueblo en memoria y sus propios widgets ya construidos. Refrescar un widget vivo desde fuera exige conocer el sistema de UI de Plinth a fondo.

La solución de la v1: **sincronizar en las transiciones de pantalla** (hook #8). Al entrar en un edificio se aplica el estado autoritativo; al salir se empujan los deltas. El widget se está construyendo de todos modos, así que no hay que refrescar nada.

Coste asumido: no ves el oro de otro jugador bajar en tiempo real dentro de la misma pantalla. Compensación: **el overlay propio muestra siempre la verdad autoritativa** —oro, reliquias, quién tiene qué cerrojo, presencia de cada jugador— actualizado por evento. La UI del juego puede ir con retraso; nuestra capa nunca.

Excepción obligatoria: `gold` (y las cinco reliquias) **sí** se escriben en memoria antes de cualquier transacción, porque si no el juego descontaría de un número rancio. Son cuatro direcciones; `EstateCurrencyChangeEvent` existe y es el ancla natural para localizarlas.

---

## 9. La pantalla de reparto de héroes

### 9.1 Diseño como pantalla única de tres modos

No es «la pantalla de reparto»: es la **Pantalla de Expedición**, con tres modos. La v1 implementa dos; el tercero está en el protocolo desde el día uno.

- **FORM** — formar una expedición nueva: elegir misión, provisiones, y los héroes del cuartel.
- **ASSIGN** — repartir los héroes del grupo entre los jugadores presentes. *(el requisito de hoy)*
- **JOIN** — «Unirse a Ana en la mazmorra» / «Ignorar»; si te unes, eliges qué héroes llevas. *(el requisito futuro)*

Que sea la misma pantalla con tres modos es lo que hace que la v2 sea una función nueva y no una reescritura.

### 9.2 Contenido y reglas (modo ASSIGN)

- Los 4 héroes en su orden de rango 1–4, con retrato, clase, nombre, nivel, `current_hp`, `m_Stress`, quirks visibles y baratijas equipadas. Todos esos campos existen y están medidos en `persist.roster.json`.
- Una columna por jugador conectado, con avatar, latencia y estado de conexión.
- Arrastrar un héroe a una columna. Botón «repartir automáticamente» (round-robin). Botón «listo» por jugador.
- El embarque se desbloquea cuando los 4 héroes tienen dueño **y** todos están listos **y** la paridad de contenido está en verde.
- En la misma pantalla: estado de paridad de mods y DLC, misión seleccionada, provisiones. Es el último punto donde se puede abortar barato.

### 9.3 Flujo de datos

El anfitrión pulsa Embark → el hook #7 intercepta y no deja pasar → `EXPEDITION_OPEN` → las cuatro máquinas dibujan la misma pantalla desde estado replicado → los jugadores emiten `HERO_CLAIM` → **el Bastión es el único escritor** del mapa de asignación → `ASSIGNMENT_STATE` en cada cambio → `READY` → `EMBARK_GO` con la tripleta de semillas y los blobs de mapa y raid → las tres máquinas cliente escriben el mapa recibido y entran.

**El mapa lo genera sólo el anfitrión.** Está medido que la generación de mazmorra se siembra con `rand_s` (RVA `0x5e3134`), es decir, con entropía del SO: dos máquinas con la misma semilla generan mazmorras distintas. No es un obstáculo porque `persist.map.json` (59.484 B) tiene el mapa ya materializado —`tiles`, `door_to`, `mappos`, `mash_index`, `curio`, `trap`— y es transferible. **Nadie regenera nunca un mapa.**

### 9.4 Implementación

v1: overlay ImGui modal, dibujado en `SDL_GL_SwapWindow`, con el input tragado en `SDL_PollEvent`. Estéticamente desentona con la dirección de arte de DD1, y hay que asumirlo: es andamiaje.

v2 (opcional): migrar a la UI nativa. Las clases existen —`TownUI::Panel::PartySetupDisplay`, `PartyBuilderDisplay`, `EmbarkParty`, `RosterList`, `RosterElement`, `HeroSlot`, y `HeroDragObject`/`HeroDragData` (¡arrastrar y soltar héroes ya implementado!)—. **INCIERTO**: si esos paneles se pueden instanciar desde código externo o asumen un flujo de pantallas concreto. La UI de DD1 es muy dirigida por datos (`panels/`, `fe_flow/`, `scripts/layout/`), así que parte podría definirse en datos.

Regla práctica de todos modos: ImGui no se tira nunca. Se queda detrás de una tecla como consola de depuración de red —estado de conexión, cola de mensajes, tripleta RNG en vivo, checksum del turno, historial de divergencias—. Se va a usar durante todo el proyecto.

---

## 10. Veredicto sobre `Network::MultiplayerAPI`: no usarlo

Se ha evaluado en serio, y la respuesta es **construir transporte propio**, con la salvedad de que el bus queda como optimización posible más adelante.

**A favor de reutilizarlo:** es un bus genuinamente genérico —registro dinámico por handle FourCC, multidifusión (se invocan *todos* los handlers de un ID), carga útil opaca (`bool(const uint8*, uint32, const MessageMetadata*)`), y ya lo usan cuatro subsistemas distintos, incluidos `Raid::GameControlMessageProcessor` y `Darkest::GameProgressControlMessageProcessor`, que están fuera del combate de arena. Y el canal se puede abrir desde el front-end, el pueblo o la pantalla de carga.

**En contra, y es decisivo:**

1. **El espacio de IDs está fijado en 7** por literales en el código (`cmp rax, 7` en alta y baja, `mov esi, 7` en el helper de crecimiento en RVA `0x4476f0`). Un ID nuevo exige parchear cuatro literales.
2. **La puerta anticheat está cableada por ID.** En el despacho (RVA `0x447430`), si `!flagGlobal && meta == nullptr` se rechazan exactamente los IDs `{0, 2, 4}` —game-control, raid-init y acciones de combate— con `"Game state altering message received from non-anticheat protected source. Reporting match as suspicious."`. Es decir: justo los tres que necesitaríamos.
3. **Cualquier fallo de parseo llama a `ReportSuspiciousMatch`.** Un handler mal alineado no falla en silencio: reporta a PlayFab.
4. **En el flujo shipped está detrás del DLC y de Steam** (`TakePlayerTurn skipping because either steam is off or the DLC is not present in the profile`). Nuestro transporte propio no requiere Butcher's Circus.
5. **No aporta nada de lo que hace falta.** No existe serialización de campaña; el único serializador de héroes es el loadout reducido de arena (id, variant, skills, weapon/armour level, trinkets) sobre statblocks separados (`.networkinfo.darkest`). Ni quirks, ni estrés, ni enfermedades, ni inventario, ni mapa.
6. **La topología es 1v1** (una `Connection`, `OwnTeam`/`OtherPlayer`, `"STEAM: Already connected or connecting to a player, skipping request"`).

Lo que ganaríamos es entrada y salida de bytes: unas 200 líneas de TCP. Lo que arriesgaríamos es tocar una ruta instrumentada con telemetría anticheat. **La relación es pésima.** Transporte propio, y `Darkest::EnableMultiplayer` nunca se llama.

---

## 11. DLC y mods

### 11.1 Huella de contenido

Calculada por el Enlace reutilizando el escáner del gestor de mods, y comparada **antes de conectar y en cada frontera de sesión**:

- `Darkest.exe`: tamaño + SHA-256 + `buildid` de `appmanifest_262060.acf`
- **DLC: las banderas del save**, medidas — `has_dlc_445700`, `has_dlc_580100`, `has_dlc_702540`, `has_dlc_735730` — más `presented_dlc` y las carpetas presentes en `dlc\`
- **Mods: lista ORDENADA** de (identidad `NameInSave`, hash de contenido), extraída de las **dos** listas de `persist.game.json` (`persistent_ugcs/applied_ugcs_1_0` y `applied_ugcs_1_0`). **El orden forma parte de la huella, no sólo la pertenencia**: mismos mods en distinto orden significan que el mismo héroe tiene habilidades distintas en las dos máquinas, lo cual no es injusticia sino corrupción del roster compartido.
- Los enteros `version` de cada `persist.*`
- Sólo se cuentan los mods que el juego **realmente cargó** (la trampa de las carpetas con nombre no ASCII, que el juego ignora en silencio mientras `persist.game` sigue diciendo que están)

### 11.2 Política

- **Coincidencia exacta o no se conecta**, con una pantalla de diferencias legible: te falta X, te sobra Y, Z está en distinta posición.
- Acción «sincronizar contenido»: los mods de Workshop se resuelven por `PublishedFileId`; los locales pueden transferirse por el socket (son árboles de ficheros y el escáner ya conoce el conjunto exacto) — **opt-in**, porque pueden ser cientos de MB.
- **Congelar los mods de Workshop localizándolos a `mods\`** (el gestor ya sabe hacerlo). Sin esto, una actualización automática de Steam desincroniza una campaña en curso sin que nadie haya tocado nada. Es la modalidad de fallo más silenciosa que existe aquí.
- **Steam Cloud desactivado en las cuatro máquinas.** Si está activo, peleará contra nuestras escrituras de perfil, y con cuatro cuentas cada una intentará restaurar su versión. El Enlace lo **detecta y se niega a arrancar** si lo encuentra activo. Es la trampa más tonta y la que más horas cuesta diagnosticar.
- **Perfil reservado.** Los clientes juegan en una ranura de perfil dedicada, nunca en la que usan en solitario, y con copia de seguridad antes de cada escritura. Los clientes **no poseen estado de campaña**: su perfil es un artefacto gestionado.
- El DLC de arena **no hace falta**, porque no usamos su bus. Es una buena noticia para la distribución.

### 11.3 Nota sobre `TamperingManager`

Medido hoy: `persist.estate.json` contiene un bloque `tampering_manager` con `foundGlobalTamperedFile` y `foundLocalTamperedFile`, y el binario tiene `"Tampered file found : %s"`. **INCIERTO** si escribir `persist.*` desde fuera dispara esa detección, y qué consecuencia tiene (probablemente sólo bloquear rankings del Circus). **Cómo verificar:** escribir un `persist.estate.json` con el códec, arrancar, y comprobar esos dos booleanos en la relectura. Experimento de veinte minutos, y hay que hacerlo antes de construir nada encima.

---

## 12. Modos de fallo, detección y respuesta

| # | Fallo | Detección | Respuesta |
|---|---|---|---|
| 1 | **Desincronización de simulación en combate** | `RAID_BARRIER` por turno: tripleta RNG (12 B) + hash de estado (8 B) | Pausa global · el anfitrión envía `RAID_RESYNC_BEGIN` con map+raid+subárbol de roster + tripleta · reanudar. Se sabe **el turno exacto** en que ocurrió |
| 2 | **RNG consumido por la capa de presentación** | Es el sospechoso principal: `RaidUI::Screen::RaidDisplay::PerformActOutReaction(prng_minstd&, …)` — el *display* recibe el generador. Si una reacción se omite por opciones, idioma o audio, una máquina consume una tirada que otra no | Fijar las opciones que puedan condicionar barks/reacciones («modo determinista») · el sellado por acción impide que la deriva se acumule, así que la barrera lo detecta **en el mismo turno** en que se produjo, con blob de resincronización mínimo |
| 3 | **Divergencia de contenido en caliente** (Workshop se actualiza a mitad de sesión) | Rehashear la huella en cada frontera de sesión + vigilar mtimes de las carpetas de mods | Bloquear la siguiente expedición, nombrar quién cambió qué |
| 4 | **Bastión caído** | Timeout de latido | El estado es durable: WAL de operaciones confirmadas + instantánea periódica. v1: la sesión termina con todos en un estado consistente y el anfitrión reanuda desde el WAL. v2: migración de autoridad (el WAL está diseñado para replicarse; no se implementa) |
| 5 | **Cliente caído a mitad de incursión** | Latido | El Bastión ofrece «adoptar los héroes de Luis» a los demás → `HERO_OWNERSHIP_TRANSFER`. Al reconectar, reclama |
| 6 | **Doble escritura del pueblo** | Imposible por construcción (autoridad única); además cada objeto lleva `epoch` y el Bastión rechaza escrituras rancias | `TOWN_REJECT` |
| 7 | **Arrendamiento huérfano** (cliente muerto con cerrojo) | TTL + latido | Revocación automática, aviso en el overlay |
| 8 | **Deriva del save del cliente** (su `Darkest` escribió campaña propia) | Hashear los `persist.*` del cliente tras cada sesión y comparar con lo empujado | Sobrescribir. Los clientes no poseen campaña |
| 9 | **Carrera con la escritura del juego** | DD1 escribe saves de forma agresiva | Empujar ficheros de perfil **sólo** con el juego fuera de ese perfil (menú principal). **INCIERTO**: la semántica exacta de `-nosave`, `-norestore`, `-forcesave` como palancas; verificarla |
| 10 | **Round-trip DSON fallido** | Regla ya existente en el códec | No se escribe **y no se envía**. Parada dura |
| 11 | **Anclajes rotos por parche** | Verificar hash del exe al cargar; si es desconocido, reescanear firmas; **exigir exactamente una coincidencia** por firma | Si algún ancla falla, **el mod no se activa** y nombra el ancla concreta. Nunca continuar con resolución parcial. Esto no es hipotético: el `.exe` fue reescrito el 17-08-2026 |
| 12 | **Antivirus / Defender** marca el DLL | Esperado | Documentar; firmar si es posible |
| 13 | **Adaptador VPN equivocado** | — | Selector de adaptador + prueba de eco antes de arrancar |
| 14 | **Entrada al Butcher's Circus** con el mod cargado | Hook #11 | Autodesactivación total. Regla no negociable |
| 15 | **Instancia única** (dos jugadores en una máquina, pruebas) | `"%s is already running"` | Hook de `CreateMutexW` sólo en modo desarrollo |

### 12.1 El detector de desincronización, en cuatro niveles

**Nivel 0 — Barrera de paridad antes de conectar.** §11. Elimina de un plumazo la clase de divergencia más común y más difícil de diagnosticar.

**Nivel 1 — Tripleta RNG por turno.** 12 bytes: `Rules` (`0x2ac4438`), anónimo (`0x2ac4458`), semilla de incursión (`raid+0x52C8`). Con un LCG de 32 bits, cualquier tirada de más o de menos cambia el estado inmediatamente. Es un detector casi perfecto y prácticamente gratis.

**Nivel 2 — Checksum de estado de combate por turno.** Serialización canónica **por posición de rango**, nunca por orden de contenedor ni por puntero: por actor `heroGuid`, `current_hp`, `m_Stress`, `affliction_type_id`, `virtue_type_id`, buffs ordenados por `(id, duration)`, `stunned`, `visited_deaths_door`, usos de habilidad; global: número de ronda, orden de iniciativa, antorcha, inventario. Hash de 64 bits (xxHash o FNV-1a).

**Nivel 3 — Traza de tiradas para diagnóstico.** El juego **ya trae** el instrumento: `PID: %d Name: %s Random int range: %d Value: %d Seed: %d`, en ~49 sitios estáticos de rango y 31 de rango A,B, más `Random uniform`, `Random normal`, `Random bool`. Al dispararse el nivel 1, se activa la traza y se diffean las dos: la primera línea divergente da el sitio exacto.

**Pista de altísimo valor y coste casi nulo:** entre los argumentos verificados de `Darkest::ParseArguments` está **`enabledebughashoutput`**. El nombre sugiere exactamente un hash de estado por turno emitido por el propio motor. Si lo es, el nivel 2 completo sale gratis y con la garantía de cubrir campos que nosotros no sabríamos que existen. **INCIERTO**; verificarlo es una tarde y es el primer experimento que yo haría después de la guardia del Circus.

### 12.2 Política de reacción

**No reconciliar.** En un cooperativo contra la IA no hay incentivo de trampa, así que la respuesta correcta a una divergencia es siempre la misma: pausar y adoptar el estado del anfitrión. Tenemos el códec para leerlo y reescribirlo, y los ficheros involucrados son `persist.map.json` y `persist.raid.json` más un subárbol de roster.

---

## 13. Lo incierto, y cómo se verifica

Ordenado por lo que más cambia la arquitectura si sale mal.

| # | Incertidumbre | Cómo se verifica | Impacto si sale mal |
|---|---|---|---|
| 1 | **Inyección de la acción de combate.** ¿Se puede llamar desde fuera a la función que la UI invoca al confirmar una habilidad, con un actor aliado? ¿Sirve `Battle::CombatActionProcessor::ReceiveData` (vft `0xe8f748`), o su espacio de índices asume el bando enemigo? | Breakpoint en x64dbg sobre `CombatActionProcessor::ReceiveData` durante una partida de arena, inspeccionar el espacio de índices; y traza inversa desde la vtable de `RaidUI` hasta el confirm de habilidad | **Alto.** Es el cuello de botella del proyecto. Sin esto no hay espejo de combate |
| 2 | **¿Qué generador usa el combate?** Las funciones reciben `prng_minstd&` por referencia (`Behaviors::Combat_StartTurn`, `EffectApplyInternal`, `Actor::ApplyHealthDamageInternal`, `Party::CheckForDeath`). ¿Es el global «Rules», el anónimo, o el de la incursión en `raid+0x52C8`? | Breakpoint en `Combat_StartTurn`, comparar `rcx` con `0x2ac4438`, `0x2ac4458` y `raidObj+0x52C8` | **Alto.** Determina qué estado hay que sellar en cada `RAID_COMMIT` |
| 3 | **`enabledebughashoutput`** — ¿emite un hash de estado por turno? | Ejecutar con la bandera y leer `app.log` | **Alto a favor.** Si sí, el detector de nivel 2 sale gratis |
| 4 | **Registro externo de oyentes en `EventManager`** | Ghidra sobre las vtables de `EventListener<T>` y el gestor; probar un registro | **Medio.** Si no, hay que enganchar funciones en vez de escuchar eventos: más frágil, no imposible |
| 5 | **`TamperingManager` y escrituras externas de `persist.*`** | Escribir con el códec, arrancar, releer `foundGlobalTamperedFile` / `foundLocalTamperedFile` en `persist.estate.json` | **Medio.** Probablemente sólo afecta a rankings del Circus, pero hay que saberlo |
| 6 | **Los dos `rand_s` sin explicar**, en RVA `0x3cfe01` y `0x549aa3` | Breakpoint, inspeccionar quién llama y qué se hace con el valor | **Medio.** Son los dos puntos de entropía no auditados; podrían ser fuentes de divergencia |
| 7 | **Instanciación externa de `PartySetupDisplay`** y del sistema de UI de Plinth | Explorar `panels/`, `fe_flow/`, `scripts/layout/` + RE del constructor | **Bajo.** Sólo afecta al acabado visual (§9.4) |
| 8 | **Semántica de `-nosave` / `-norestore` / `-forcesave`** | Ejecutar y observar qué se escribe y cuándo | **Bajo-medio.** Determina la ventana segura para empujar perfiles |
| 9 | **Despacho SSE/AVX por CPUID** que altere resultados en coma flotante entre CPUs distintas | Misma semilla, mismo combate, dos máquinas con CPU de fabricante distinto, comparar la traza de RNG | **Bajo.** No se hallaron cadenas de dispatch, y el estado del RNG es entero puro; el riesgo residual está en el daño (`float`) |
| 10 | **Estado VAC del appid 262060** | `steamdb.info/app/262060/` desde un navegador (la consulta automatizada devolvió 403) | **Bajo**, pero verifícalo si el mod se hace público |

**Lo que deliberadamente NO afirmo:** que el bus del juego pueda transportar comandos de campaña sin parchear literales; que `Darkest::GameProgressControlMessageProcessor` cubra algo más allá de la progresión de arena; que el flag `-enet_mp` funcione en retail; ni ninguna capacidad de sincronización de pueblo, roster o quest en la red del juego — **no existe una sola cadena de eso en el binario**.

---

## 14. Veredicto de viabilidad

### Por subsistema

| Subsistema | Nota | Justificación |
|---|---|---|
| Carga (proxy `dbghelp.dll`) | **9** | Fichero añadido, no modificado; Steam no lo toca; 1 función a reenviar |
| Overlay + captura de input | **9** | IAT por nombre → inmune a parches. SDL2+OpenGL confirmado en el binario |
| Transporte, autoridad, protocolo, WAL | **9** | Es software normal en .NET, sin ingeniería inversa. Caudal trivial |
| Paridad de contenido y arranque | **8** | El activo ya existe y está probado. Las banderas `has_dlc_*` están medidas |
| Pantalla de expedición (ImGui) | **8** | Trabajo conocido; el acabado nativo es opcional |
| Propiedad de héroes por portería de input | **8** | No toca la máquina de turnos. Sólo hay que leer el actor activo |
| Control de RNG | **8** | Park–Miller, estado de 32 bits, direcciones conocidas. Regalo arquitectónico |
| Transferencia de mapa y estado por DSON | **8** | Códec probado 19/19; el mapa está materializado |
| **Inyección de la acción remota en combate** | **5** | **Cuello de botella.** Incierto #1 y #2 |
| Determinismo con 4 espejos | **5** | El motor ya lo hace 1v1, pero `PerformActOutReaction` en la capa de UI es un riesgo real |
| Pueblo simultáneo por frontera de pantalla | **6** | Funciona, pero es un recorte de alcance visible |
| Pueblo simultáneo con widgets en vivo | **3** | Exige entender el sistema de UI de Plinth |
| Multi-expedición concurrente (v2) | **4** | La arquitectura lo permite; la implementación es otro proyecto |

### Veredicto

**v1 tal como está delimitada aquí — 4 jugadores, todos juntos en la misma mazmorra, héroes con dueño, pueblo simultáneo sincronizado por frontera de pantalla, LAN/VPN, con DLC y mods verificados: 6/10.**

Es alto para un proyecto sin ningún precedente público. Las razones concretas de que no sea un 3:

- Es **por turnos**: no hay predicción, ni reconciliación, ni interpolación, ni compensación de latencia. Se elimina la parte más difícil de todo netcode.
- El **RTTI está intacto** (3.077 descriptores) y **CFG está desactivado**: parchear vtables y punteros no dispara mitigaciones, y las clases se identifican por nombre.
- El **estado del RNG es un `uint32` en una dirección conocida**: el control de determinismo, que en otros proyectos es la parte más cara, aquí cuesta cuatro bytes por barrera.
- El **mapa es dato materializado**, no una semilla que reproducir.
- **El motor ya sabe recibir acciones de combate por red** (`CombatActionProcessor`, `GetNetworkAISelectSkill`, `MonsterBrain::ReceiveData`) y ya detecta divergencias.
- **La mitad del proyecto ya está escrita**: códec DSON con round-trip byte a byte, censo de mods con hashes, control de las dos listas de orden de carga, regla de identidad `NameInSave` con casos límite cerrados.
- No hay anticheat de kernel, no hay VAC (evidencia fuerte, pendiente de confirmación), no hay packer ni DRM.

Y las razones de que no sea un 8:

- **No hay capa de scripting.** Todo es ingeniería inversa nativa sobre 12,9 MB de `.text`.
- **La inyección de acciones está sin verificar**, y es indispensable.
- **La capa de presentación consume el RNG de juego** — el riesgo técnico concreto más probable.
- El `.exe` **sigue recibiendo parches** (reescrito el 17-08-2026). Todo ancla necesita recalibración periódica.
- **Un solo mantenedor, sin comunidad de inyección en DD1 sobre la que apoyarse.** Es el factor de mortalidad número uno en proyectos de esta clase.

**Ambición completa —varias expediciones simultáneas conviviendo con un pueblo compartido en vivo: 4/10.** No es imposible y esta arquitectura no lo impide; simplemente es otro proyecto encima de éste, y su coste está dominado por el pueblo en vivo, no por la multi-expedición.

### El orden en que yo lo haría

```
0. Guardia del Circus + verificación de exe. Primer commit, antes que nada.
1. Proxy dbghelp.dll que abre una consola. Valida el vector de carga.
2. Hooks IAT SwapWindow + PollEvent → ImGui en pantalla. Plataforma de depuración.
3. LOS CUATRO EXPERIMENTOS QUE DECIDEN LA ARQUITECTURA (una tarde cada uno):
     · enabledebughashoutput            → ¿detector de desync gratis?
     · ¿qué prng usa el combate?        → qué sellar en cada commit
     · escritura externa vs TamperingManager
     · inyección de acción: breakpoint en CombatActionProcessor::ReceiveData
   Si el cuarto sale mal, se replantea el modelo de combate antes de escribir netcode.
4. Bastión + Enlace + protocolo + paridad de contenido. Sin juego de por medio: dos
   procesos hablando y una huella de mods que se compara. Es software normal.
5. Pantalla de expedición en ImGui, puramente local, sin red.
6. Portería de input y propiedad de héroes. Ya se siente cooperativo aunque no lo sea.
7. Espejo de combate: intent → commit → sellado RNG → barrera. Aquí el proyecto vive o muere.
8. Pueblo por frontera de pantalla, cerrojos y contadores.
9. (v2) Modo JOIN, presencia EN MAZMORRA, multi-expedición.
```

Los puntos 0 a 6 producen algo jugable-de-mentira que ya demuestra el reparto de héroes y la sesión compartida. El punto 7 es el que decide si el proyecto existe.

---

**Ficheros relevantes**

- `%USERPROFILE%\Desktop\TRABAJOS GENERATIVOS\Juegos\Darkest Dungeon\Gestor de Mods DD1\src\DDModManager.Core\Dson\DsonFile.cs`, `DsonNode.cs`, `DsonHash.cs` — códec a reutilizar como núcleo del Bastión
- `%USERPROFILE%\Desktop\TRABAJOS GENERATIVOS\Juegos\Darkest Dungeon\Gestor de Mods DD1\src\DDModManager.Core\LoadOrder\LoadOrderService.cs`, `SaveSyncService.cs` — huella de contenido y orden de carga
- `C:\Program Files (x86)\Steam\userdata\<cuenta de Steam>\262060\remote\profile_0\` — saves vivos (`Documents\Darkest\profile_*` está vacío)
- `D:\SteamLibrary\steamapps\common\DarkestDungeon\_windows\win64\Darkest.exe` — objetivo, ImageBase nominal `0x140000000`
- `%USERPROFILE%\AppData\Local\Temp\claude\C--Users-<usuario>-Desktop-TRABAJOS-GENERATIVOS\2cd6e3b3-6bc9-4b14-8925-198d7485474a\scratchpad\` — scripts de análisis (`ddbin\q_*.py`, `fx.py`, `fy.py`)