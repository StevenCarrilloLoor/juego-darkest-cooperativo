# Arquitectura: cooperativo de campaña para Darkest Dungeon 1

**Nombre de trabajo:** `dd_coop` · **Versión del diseño:** 1.0 · **Alcance v1:** 4 jugadores, una expedición compartida, pueblo simultáneo, LAN/VPN, con DLC y mods.

---

## 0. Principio rector

Todo lo demás en este documento se deriva de una sola frase:

> **Adopción de estado en las fronteras de carga; replicación de comandos entre ellas.**

El motor de DD1 ya tiene fronteras naturales donde el estado del mundo se materializa por completo en disco y se vuelve a cargar: *entrar a la mazmorra*, *volver al pueblo*, *cargar campaña*. En esos puntos —y **sólo** en esos puntos— transferimos estado completo (que sabemos serializar byte a byte con el códec DSON ya construido). Entre frontera y frontera, no se transfiere estado: se transfieren **comandos** o **resultados**, y las máquinas convergen por construcción.

Esto no es una preferencia estética. Es lo que hace que el proyecto sea posible: nos ahorra tener que escribir un serializador de estado de combate y de pueblo en memoria, que es exactamente el trabajo que mató a Skyrim Together en su primera encarnación.

Y de ahí sale el híbrido que pediste, pero con una justificación más fuerte que "concurrente vs. secuencial":

| Dominio | Qué se replica | Por qué |
|---|---|---|
| **Combate / mazmorra** | **Decisiones** (lockstep determinista) | Un turno produce cientos de micro-efectos (daño, estrés, buffs, quirks, marcas, sangrado). Replicar *resultados* sería un serializador de estado de combate completo. Replicar *la decisión* son 24 bytes y el motor ya es determinista. |
| **Pueblo** | **Resultados** (host-autoritativo) | Una semana de pueblo son decenas de acciones gruesas y discretas. Replicar *resultados* es barato **y elimina el determinismo del pueblo como problema por completo**: nadie tira dados salvo el host. |

Ese cruce es el núcleo. En combate el determinismo es la herramienta; en el pueblo el determinismo se esquiva.

---

## 1. Modelo de sesiones

### 1.1 Entidades

```
CoopWorld  (una por campaña, identificada por campaign_uuid)
├── TownSession        (exactamente 1, siempre existe, propiedad del Host)
│     estate wallet · edificios y ranuras · árbol de mejoras · tablón de misiones
│     · semana · eventos de pueblo · progression · campaign_mash · curio_tracker
├── ExpeditionSession[0..N]   (v1: N ≤ 1 · vN: N sin límite)
│     party[≤4] {hero_id, owner_player_id} · map · raid state
│     · triplete RNG propio · secuenciador de turnos propio
│     · frozen_rules_snapshot (tomado al embarcar)
├── RosterRegistry     (autoritativo en el Host)
│     hero_id → { owner: TOWN | expedition_id, state, lease }
└── PlayerPresence[]   player_id → { IN_TOWN | EMBARKING | IN_EXPEDITION(id) | LOADING | OFFLINE }
```

### 1.2 Ciclo de vida de un héroe (el fondo común)

```
        reserva en la pantalla de reparto        EMBARK_COMMIT
IDLE ─────────────────────────────────────> RESERVED ──────────────> DEPLOYED
 ^                                              │                        │
 │        cancela / expira el lease             │                        │ fin de incursión
 │<─────────────────────────────────────────────┘                        v
 │                                                                   RETURNING
 └──────────────── SETTLEMENT aplicado en TownSession ────────────────────┘
```

Un héroe `RESERVED` o `DEPLOYED` **no aparece como disponible** en ninguna otra pantalla de ninguna otra máquina: ni para curar en la abadía, ni para meter en otro grupo, ni para despedir. La reserva se toma al soltar el héroe en una ranura de la pantalla de reparto (no al embarcar) porque es ahí donde ocurre la carrera real entre dos jugadores.

**La liquidación (`SETTLEMENT`) es un delta, nunca un volcado.** La expedición devuelve `{hp, estrés, aflicciones, quirks +/-, enfermedades, baratijas equipadas ahora, xp, muerto} × 4` más `{oro, herencias, baratijas ganadas, resultado de misión, conocimiento de curios, páginas de diario}`. El pueblo lo aplica como un comando atómico. Es seguro bajo concurrencia porque la expedición tuvo **propiedad exclusiva** de esos cuatro héroes durante todo su ciclo de vida, y porque el oro y las herencias son contadores conmutativos.

### 1.3 Las cinco reglas que hoy no cuestan nada y sin las cuales vN es imposible

Esto es lo que el brief pedía explícitamente. Son baratas ahora y no se pueden retroadaptar.

1. **Identidad estable.** Ningún mensaje, ninguna estructura y ninguna UI de `dd_coop` referencia a un héroe por índice de ranura del roster. Todo va por `hero_id` (u64 estable, asignado la primera vez que se ve el héroe, persistido en un fichero lateral `coop.session.json`). El mapeo `hero_id → slot_index` es **local a cada máquina**. Si esto no se hace en v1, mover héroes entre sesiones simultáneas es imposible, porque los índices de ranura colisionan.
2. **Todo mensaje de incursión lleva `expedition_id`**, y el receptor lo valida. En v1 siempre vale 1. Añadir el campo hoy cuesta 4 bytes; añadirlo después cuesta reescribir el protocolo.
3. **El `TownSession` nunca asume ser la única sesión.** La disponibilidad de un héroe se consulta *siempre* al `RosterRegistry`, nunca al roster del juego. En v1 el registro siempre dice lo mismo; en vN dice cosas distintas.
4. **`frozen_rules_snapshot` al embarcar.** La expedición congela lo que el pueblo le aporta (habilidades de campamento desbloqueadas, coste y disponibilidad de provisiones, bonos de distrito, definiciones de baratijas). Si el host compra una mejora con una incursión en vuelo, cambia las reglas de una partida ya empezada. Se aplica en la liquidación, no antes. En v1 es una salvaguarda; en vN es obligatorio.
5. **`PLAYER_PRESENCE` y `EXPEDITION_INVITE` existen en el protocolo desde el día uno**, con las pantallas asociadas, aunque en v1 la rama "hay otra expedición" esté latente. Se prueba con una segunda sesión sintética en tests. Es tu indicador "EN MAZMORRA" y tu pantalla "Unirse / Ignorar", construidos antes de necesitarlos.

### 1.4 Cómo se cierra vN (varias expediciones a la vez)

La clave que hace vN barato en lugar de imposible:

> **Cada cliente sólo simula las sesiones en las que participa.**

Un jugador en el pueblo simula el pueblo. Un jugador en la expedición 2 simula la expedición 2 más un *snapshot congelado* del pueblo. **Nadie simula la expedición de otro.** El host mantiene el pueblo y el registro de roster, pero tampoco simula las expediciones ajenas: son grupos de lockstep autocontenidos que sólo reportan un delta al terminar.

¿Y qué pasa cuando un jugador vuelve del pueblo tras una expedición, con el pueblo habiendo avanzado sin él? No se replican comandos hacia atrás: **se adopta el estado del pueblo del host**. Y eso coincide exactamente con una frontera de carga del motor (salir de la incursión). Principio rector, otra vez.

---

## 2. Componentes y responsabilidades

### 2.1 `dd_coop.dll` — capa en proceso (C++17, MSVC x64)

Se distribuye como **proxy de `dbghelp.dll`** en `_windows\win64\`.

| Subcomponente | Responsabilidad |
|---|---|
| `Bootstrap` | Exportación reenviada `MiniDumpWriteDump`, `DllMain`, orden de arranque, **guardia del Butcher's Circus** |
| `SigResolver` | Resolución de símbolos por escalones (ver §3.2), validación de unicidad, caché por SHA-256 del exe, fallo ruidoso |
| `EngineBridge` | Accesores tipados: triplete RNG, roster, party, estado de batalla, paneles de pueblo; registro de `EventListener<T>` |
| `Overlay` | ImGui sobre SDL2/OpenGL: lobby, pantalla de reparto, HUD de presencia, netgraph, consola de desync |
| `InputGate` | Filtrado en `SDL_PollEvent`: modal de las pantallas de co-op, y bloqueo de entrada cuando el turno activo no es tuyo |
| `CommandPlane` | Intención local → comando; comando remoto → aplicación local. Predicción y rollback |
| `SessionRuntime` | `TownSession`, `ExpeditionSession[]`, `RosterRegistry`, `LockTable`. Espejado en todos los clientes, **autoritativo sólo en el host** |
| `Sync` | Barreras, hashes de estado, fijación de RNG, detección y reparación de desincronización |
| `Net` | ENet propio, canales, tramado, transferencia por trozos, reconexión |
| `Forensics` | Traza de tiradas, captura de volcado con estado de co-op adjunto, exportación de logs A/B para diff |

### 2.2 `DDCoop.Companion` — capa fuera de proceso (C#/.NET, reutiliza `DDModManager.Core`)

Vive fuera del juego a propósito: el códec, el censo y el motor de conflictos ya existen ahí, están probados, y sacarlos del proceso del juego elimina una clase entera de riesgo de crash. Comunicación por *named pipe* local.

| Subcomponente | Reutiliza | Responsabilidad |
|---|---|---|
| `ParityManifestBuilder` | escáner + hashes + motor de conflictos | Construye el manifiesto de paridad (§7) |
| `LoadOrderSync` | `LoadOrderService.cs` (incluido `CopiarElOrdenAOtraPartida…`) | Lee/escribe **ambas** listas; remedia divergencias de orden |
| `SaveTransplant` | `DsonFile.cs`, `DsonNode.cs` (`Value` como bytes crudos + `OriginalPadding`) | Trasplante de subárboles sin entender semántica; regla de round-trip |
| `SnapshotVault` | — | Instantáneas antes de cada barrera; rollback de una mano completa |
| `Lobby` | — | Host/unirse, dirección de la VPN, puerto, lanza el juego con los argumentos correctos |

**Regla heredada y endurecida:** *nunca se escribe un save que no supere el round-trip byte a byte* → se extiende a *nunca se **transmite** un save que no supere el round-trip*.

### 2.3 `dd_coop_probe` — banco de experimentos

Arnés independiente para la batería de verificación de §9. No forma parte del producto.

---

## 3. Dónde se engancha el binario, y por qué exactamente ahí

### 3.1 Vector de carga: proxy `dbghelp.dll`

| Opción | Veredicto |
|---|---|
| **Proxy `dbghelp.dll`** | **Elegida.** No es KnownDLL (verificado en el registro), **no existe en la carpeta del juego** → es un *fichero nuevo*, no una modificación: "Verificar integridad" de Steam no lo revierte y un parche no lo sobrescribe. `Darkest.exe` importa **una sola** función de ella. `DllMain(PROCESS_ATTACH)` corre **antes del entry point**, con la IAT ya poblada: momento determinista y temprano. |
| Proxy `SDL2.dll` / `fmod.dll` | Rechazada: son ficheros gestionados por Steam (revertidos al verificar/parchear) y SDL2 exporta 548 funciones que reenviar. |
| `CreateRemoteThread` + `LoadLibrary` | Rechazada: carrera con la inicialización temprana, y comportamiento indistinguible de un inyector malicioso ante heurísticas de AV. |
| Launcher con `CREATE_SUSPENDED` | Rechazada: rompe el lanzamiento desde Steam y choca con la guardia de instancia única (`"%s is already running…"`, `CreateMutexA/W` importados). |

### 3.2 Política de resolución de direcciones (escala de fragilidad)

| Nivel | Técnica | Uso |
|---|---|---|
| 1 | **Por nombre**: entradas de IAT (`SDL2.dll!SDL_GL_SwapWindow`) | Inmune a parches del juego. **Todo el overlay vive aquí.** |
| 2 | **Por RTTI**: descriptor de tipo (`.?AVHero@@`) → COL → vftable | Los 3.077 descriptores están intactos. Sobrevive a recompilaciones. |
| 3 | **Anclaje en cadena de log**: localizar la cadena única en `.rdata`, buscar el `lea rXX,[rip+disp32]` que la referencia, subir al prólogo vía `.pdata` | Técnica principal para funciones internas. DD1 está lleno de cadenas de log únicas. |
| 4 | AOB con comodines en todo desplazamiento/dirección | Último recurso |
| 5 | Direcciones absolutas | **Nunca.** ASLR + HIGH_ENTROPY_VA activos |

Cada símbolo resuelto se valida: **exactamente una coincidencia o aborto con error nombrado**. Nunca continuar con basura. Caché de resultados con clave = SHA-256 de `Darkest.exe`; hash desconocido → reescaneo completo; escaneo fallido → el mod se desactiva limpiamente diciendo *qué firma concreta falló*.

### 3.3 Tabla de enganches

Los RVA son de la build medida (`buildid 24784538`, 18 ago 2026) y sirven para **validar** la resolución, nunca para sustituirla.

| ID | Objetivo | Localización | Para qué | Confianza |
|---|---|---|---|---|
| **H1** | `SDL_GL_SwapWindow` (IAT RVA `0xc60970`) | IAT por nombre | Dibujo del overlay + tick del netcode. Un nivel **por encima** de `wglSwapBuffers`, donde engancha el overlay de Steam → menos colisión | Alta (import verificado) |
| **H2** | `SDL_PollEvent` (IAT RVA `0xc60a00`) | IAT por nombre | Entrada del overlay; **neutralizar eventos** cuando una pantalla de co-op es modal o cuando el turno activo no es del jugador local | Alta |
| **H3** | `CreateMutexW` (IAT) | IAT por nombre | **Sólo desarrollo**: dos instancias en la misma máquina | Alta |
| **R1/R2** | Estados RNG globales: `Rules` en RVA `0x2ac4438`, anónimo en `0x2ac4458` | Ancla de cadena `"Resetting rng data.%d %d"` → la función en `0x5fce20` escribe ambos | **Leer y fijar** el RNG en cada barrera | Alta (medido) |
| **R3** | Semilla de incursión `raid+0x52C8` | Misma función (`mov [r12+0x52C8], edi`) | RNG por expedición | Alta |
| **H4** | Puntos de tirada de `prng_minstd` | RTTI `.?AVprng_minstd@@` | Traza de tiradas para diff forense (modo depuración) | Media |
| **H5** | `RaidUI::Screen::RaidDisplay::PerformActOutReaction(prng_minstd&, …)` | Nombre decorado / RTTI | **Sustituir el generador pasado por referencia por un PRNG cosmético privado por cliente.** Elimina en origen la fuente de desincronización número uno | **Media — a verificar (E2)** |
| **H6/H7** | `Battle::CombatActionProcessor::ReceiveData` (vft `0xe8f748`), `Battle::GetNetworkAISelectSkill` | RTTI / nombre | **Incierto**: si son alcanzables sin `EnableMultiplayer`+DLC, se alimentan las decisiones remotas por la costura que el motor ya tiene, en vez de sintetizar entrada de UI | **Baja-Media — a verificar (E6)** |
| **H8** | `Darkest::EnableMultiplayer(bool,bool)` | Nombre | **Incierto**: qué activa exactamente y si arrastra PlayFab/DLC. Sólo se usa si E6 sale bien | **Baja-Media** |
| **H9** | Registro de `EventListener<T>` sobre los ~200 eventos con nombre | RTTI | **Plano de observación**: `HeroDeathEvent`, `EstateCurrencyChangeEvent`, `BattleAttackEvent`, `PartyStepEvent`, `HeroRecruitedEvent`, `HeroAfflictionVirtueEvent`… Vía barata y de bajo riesgo para detectar mutaciones de estado y alimentar checksums | Media-Alta |
| **H10** | `TownUI::Panel::{PartySetupDisplay, EmbarkParty, RosterList, HeroSlot}`, `HeroDragObject` | RTTI vftables | Intercepción de comandos de pueblo (arrastre, asignación a ranura) y, más tarde, pantalla de reparto nativa | Media |
| **H11** | Sitio de `rand_s` en `map_generator_wave.cpp` (RVA `0x5e3134`) | Ancla `"Generating map with seed: %d"` | **Forzar la semilla del mapa desde el host.** Convierte "transferir 59 KB" en "enviar 4 bytes" | Alta en localización / **Media en efecto — E3** |
| **H12** | Nuestra propia exportación `MiniDumpWriteDump` | n/a | Volcado de crash con estado de co-op adjunto | Alta |

**H11 merece énfasis.** El dossier midió que la generación de mazmorra se siembra desde entropía del SO (`rand_s`), no desde `-randomseed`. Es *una sola* llamada cuyo resultado se enmascara y se `cmov`-ea a la semilla. Parchear ese sitio hace la generación de mazmorra reproducible entre clientes. El trasplante de `persist.map.json` queda como **camino de reparación** y como el mecanismo del futuro "unirse a un jugador que ya está dentro" (donde el mapa ya existe y hay que copiarlo, no generarlo).

### 3.4 Lo que **NO** se engancha, y por qué

**No registramos handlers en `Network::MultiplayerAPI::GameCommandsManager`.** Es la decisión más contraintuitiva del diseño, y está fundada en cinco bloqueos medidos:

1. **Techo de 7 IDs de mensaje**, cableado (`cmp rax,7`/`jae` en alta y baja, `mov esi,7` en el helper de crecimiento en RVA `0x4476f0`). Un ID ≥ 7 no tiene vector destino sin parchear inmediatos en cuatro sitios.
2. **Puerta anticheat por ID**: los IDs `{0, 2, 4}` —justo game-control, raid-init y acciones de combate— exigen `MessageMetadata` no nula (ruta testigo de PlayFab) salvo que esté puesto un byte global en `Darkest+0x1040`. Los IDs libres por P2P crudo son cosméticos e init.
3. **Cualquier fallo de parseo llama a `ReportSuspiciousMatch`**. Un handler nuestro mal alineado no falla en silencio: **reporta a los servidores de Red Hook**.
4. **Acoplamiento a PlayFab**: las clases se llaman literalmente `PlayFabAndRUDPManagement` y `PlayFabAndSteamP2PManagement`; el handshake intercambia `PlayFabId` (msg 5, `pfp`).
5. **Puerta de DLC**: `TakePlayerTurn skipping because either steam is off or the DLC is not present`. Tu requisito de DLC es *soportarlos*, no *depender de arena_mp*.

Nuestro transporte es propio. Del bus del juego tomamos el **plano** (bus de comandos multicast, payload opaco, cabecera de 2 bytes, cola circular de turnos) y las **costuras de motor** (H5–H8), no la tubería.

### 3.5 Guardia del Butcher's Circus — obligatoria, primera línea de código

Si se detecta `TownUI::Panel::MatchmakingDisplay` instanciado, o la presencia rica es `#Status_InCircus` / `#Status_InMatch` / `#Status_InChallenge`: **`dd_coop` desinstala todos sus hooks y se niega a funcionar**. Justificación: el `TamperingManager` y `ReportSuspiciousMatch` existen y reportan a PlayFab; el único riesgo material de cuenta en todo el proyecto está en el Circus, y se elimina con veinte líneas. Es el mismo patrón de aislamiento total que usa Seamless Co-op con EAC.

---

## 4. La frontera pueblo ↔ mazmorra

### 4.1 Por qué esta frontera y no otra

Coincide **tres veces**:

- **Frontera de código**: los namespaces son `Darkest::` (app) / `TownUI::` / `Raid::` / `Battle::`. `Raid::GameControlMessageProcessor` y `Battle::*` son subsistemas separados.
- **Frontera de save**: `town` + `estate` + `upgrades` + `quest` + `town_event` + `progression` por un lado; `raid` + `map` por otro. Archivos distintos, medidos.
- **Frontera de concurrencia**: en el pueblo N jugadores actúan sobre los mismos objetos; en la mazmorra hay un solo actor por turno.

Cuando el motor te regala la misma línea de corte tres veces, esa es la línea.

### 4.2 Transición pueblo → mazmorra (embarque)

```
1. EXPEDITION_PROPOSE       host abre la sesión de expedición, bloquea la misión
2. [pantalla de reparto]    PARTY_SLOT_SET × 4  → RosterRegistry: IDLE → RESERVED
                            OWNERSHIP_SET × 4   → cada héroe tiene exactamente un dueño
                            PROVISION_SET       → gasto arbitrado por el host
                            EMBARK_READY × todos
3. BARRERA DE QUIESCENCIA   host exige: 0 locks de pueblo abiertos, 0 comandos en vuelo
4. frozen_rules_snapshot    digest de lo que el pueblo aporta a esta incursión
5. EMBARK_COMMIT            { map_seed, rules_seed, anon_seed, raid_seed,
                              party[4]{hero_id, owner}, provisiones, frozen_rules_digest }
                            RosterRegistry: RESERVED → DEPLOYED
6. Cada cliente:            fija las semillas (R1/R2/R3 + H11) ANTES de generar el mapa
                            y entra a la incursión por el flujo normal del juego
7. MAP_DIGEST_ACK           cada cliente reporta el hash de su mapa generado
   ├─ todos iguales  → RAID_BEGIN
   └─ alguno difiere → fallback: el host trasplanta persist.map.json + persist.raid.json
                       (chunked por ch1) y todos recargan. Ruidoso pero recuperable.
```

### 4.3 Transición mazmorra → pueblo (regreso)

```
1. RAID_END { outcome }
2. SETTLEMENT { hero_deltas[], loot, quest_result, curio_knowledge, journal }
3. Host aplica la liquidación al TownSession  → RosterRegistry: DEPLOYED → IDLE
4. TOWN_STATE_ADOPT: cada cliente adopta el estado de pueblo del host.
   En v1 (todos volvieron a la vez) esto es una confirmación barata.
   En vN es una adopción real, y cae exactamente sobre la frontera de carga del motor.
5. WALLET_STATE + PRESENCE broadcast
```

### 4.4 Quién puede actuar, en cada modo

| Modo | Emisor legítimo | Barrera |
|---|---|---|
| Pueblo | Cualquiera, sujeto a lock/reserva | Fin de semana (`WEEK_ADVANCE_BARRIER`) |
| Mazmorra fuera de combate | **Testigo de Líder** (rotatorio, cedible) para navegación; **el dueño del héroe** para acciones con alcance de héroe (habilidad de campamento, objeto sobre un héroe, interacción de un héroe con un curio) | Cada transición de sala |
| Combate | **Sólo el dueño del actor activo**. La UI lo bloquea localmente *y* el host lo rechaza | Cada turno |
| Retirada | Cualquiera la propone; el Líder confirma | — |

**Reloj de turno** (nuestro, no del motor): configurable, por defecto desactivado; opcional 90 s con `TURN_TIMEOUT` → el host emite `PASS` o cede el control. Necesario porque un jugador AFK bloquea a los otros tres.

---

## 5. Protocolo de red

### 5.1 Transporte y topología

- **ENet propio**, compilado dentro de `dd_coop.dll`, **puerto propio** (por defecto `27500/udp`, configurable) — deliberadamente **no** el `33333` del juego, para no colisionar jamás con su propia pila.
- **Topología en estrella**: los pares hablan sólo con el host. Con 4 jugadores sobre VPN el orden total es trivial y el host es el secuenciador natural.
- **Roles**: un **Host** (posee `TownSession`, secuencia todo, mantiene el `RosterRegistry`, arbitra locks y dinero) y N **Peers**. El host **no** es privilegiado en simulación —todo el mundo simula— sino en **ordenación y arbitraje**.
- Funciona sobre Radmin / Hamachi / ZeroTier sin nada especial: es UDP sobre el adaptador virtual. Cero dependencia de Steam, cero dependencia de PlayFab, cero NAT traversal.

**Canales:**

| Canal | Modo | Contenido |
|---|---|---|
| ch0 | fiable, ordenado | Control y comandos (el flujo totalmente ordenado) |
| ch1 | fiable, ordenado | Bulto por trozos: manifiesto de paridad, snapshots, trasplantes de save |
| ch2 | no fiable, secuenciado | Presencia, hover de héroe, marcadores, cursores |

**Tramado:** `[u16 len][u8 chan_class][u8 msg_type][u16 proto_ver][payload]`, todo *little-endian*. Todo comando secuenciado lleva `{u64 seq, u32 session_id, u32 issuer_player_id}`.

**Coste:** una acción de combate son ~24 B; una barrera de turno ~40 B. El único mensaje pesado es el snapshot de campaña (~350 KB de persists, ~80 KB comprimido). Irrelevante en LAN.

### 5.2 Catálogo de mensajes

**Fase 0 — Handshake y paridad** *(antes de nada más)*
```
HELLO            { proto_ver, mod_semver, mod_build_hash, player_name }
PARITY_CHALLENGE { nonce, host_parity_root }
PARITY_MANIFEST  { exe_sha256, steam_buildid, exe_variant, dlc_folders[], presented_dlc,
                   mod_entries[{ name_in_save, source, order_index, content_hash }],
                   applied_list_hash, persistent_list_hash,
                   effective_overlay_hash, persist_versions[], nonascii_report[] }
PARITY_RESULT    { ok, mismatches[{ kind, expected, got, human_text, remedy_id }] }
WELCOME          { player_id, world_snapshot } | REJECT { code, detail }
```

**Fase 1 — Vínculo de campaña**
```
CAMPAIGN_BIND      { campaign_uuid, week, roster_digest, estate_digest, town_digest }
CAMPAIGN_SYNC_REQ  { have_campaign_uuid? }
CAMPAIGN_SNAPSHOT  { chunked: bundle de persist.* }          ← primera unión
HERO_ID_MAP        { entries[{ slot_index, hero_id }] }      ← capa de identidad estable
```

**Fase 2 — Pueblo (concurrente)**
```
LOCK_REQUEST  { object_ref, lease_ms }      object_ref = { kind, id }
LOCK_GRANT    { object_ref, holder, lease_expiry }
LOCK_DENY     { object_ref, current_holder }
LOCK_RELEASE  { object_ref }
    kind ∈ HERO | BUILDING_SLOT | UPGRADE_NODE | QUEST | ACTIVITY_SLOT

RESERVE_REQ   { pool, amount, purpose }     pool ∈ GOLD | HEIRLOOM_* | TRINKET_STACK | ROSTER_SLOT
RESERVE_ACK   { reservation_id, granted }  |  RESERVE_DENY { reason }

TOWN_CMD        { cmd_type, args, client_seq }
TOWN_CMD_RESULT { seq, cmd_type, args, outcome }     ← broadcast del HOST: resultado, no orden
TOWN_CMD_REJECT { client_seq, reason }
    cmd_type ∈ ASSIGN_HERO_TO_SLOT · REMOVE_HERO_FROM_SLOT · TREAT_QUIRK · LOCK_QUIRK
             · PURCHASE_UPGRADE · EQUIP_TRINKET · UNEQUIP_TRINKET · SELL_TRINKET
             · RECRUIT_FROM_COACH · DISMISS_HERO · LEVEL_SKILL · SET_QUEST_SELECTION
             · BUY_PROVISION · RESOLVE_TOWN_EVENT_CHOICE

WALLET_STATE  { gold, busts, portraits, deeds, crests, shards, seq }   ← nunca predicho
WEEK_ADVANCE_BARRIER { week } / WEEK_ADVANCE_ACK { player_id } / WEEK_ADVANCED { week, events }
```

> Fíjate en `TOWN_CMD_RESULT`: el host difunde el **resultado** (¿se quitó el quirk? ¿qué reclutas salieron en la diligencia? ¿qué evento de pueblo tocó?), no el comando. Los clientes aplican, no tiran. **El determinismo del pueblo deja de existir como problema.**

**Fase 3 — Formación de expedición (pantalla de reparto)**
```
EXPEDITION_PROPOSE { expedition_id, quest_ref, dungeon, difficulty, length }
PARTY_SLOT_SET     { expedition_id, party_slot(0..3), hero_id }   ← toma la reserva
PARTY_SLOT_CLEAR   { expedition_id, party_slot }
OWNERSHIP_SET      { expedition_id, hero_id, owner_player_id }
OWNERSHIP_PRESET   { expedition_id, preset ∈ EVEN_SPLIT|HOST_ALL|BY_RANK|MANUAL }
PROVISION_SET      { expedition_id, item_id, count }
EMBARK_READY       { expedition_id, player_id, ready }
EMBARK_COMMIT      { expedition_id, map_seed, rules_seed, anon_seed, raid_seed,
                     frozen_rules_digest, party[4]{hero_id, owner_player_id, loadout_digest},
                     provisions[] }
EMBARK_ABORT       { expedition_id, reason }
MAP_DIGEST_ACK     { expedition_id, player_id, map_hash }
```

**Fase 4 — Mazmorra fuera de combate**
```
LEADER_REQUEST / LEADER_GRANT / LEADER_YIELD   { expedition_id, player_id }
RAID_INTENT        { expedition_id, client_seq, intent }
        intent ∈ MOVE(dir|tile) · SCOUT · OPEN_CHEST · DISARM_TRAP · SET_TORCH
               · CHANGE_FORMATION(order[4]) · CAMP_START · RETREAT_ATTEMPT      [Líder]
HERO_SCOPED_INTENT { expedition_id, client_seq, hero_id, intent }
        intent ∈ USE_CURIO(curio, item?) · CAMP_SKILL(skill, target_hero) · USE_ITEM(item, target)
                                                                    [sólo el dueño del héroe]
RAID_INTENT_COMMIT { seq, intent }
RAID_BARRIER       { seq, room_id, rng{rules,anon,raid}, state_hash }
```

**Fase 5 — Combate (lockstep)**
```
BATTLE_BEGIN   { expedition_id, battle_id, rng{rules,anon,raid},
                 encounter_digest, surprise_state, initiative_order[] }
TURN_BEGIN     { battle_id, turn_seq, active_actor_ref, active_owner_player_id,
                 rng{rules,anon,raid}, state_hash }        ← LA BARRERA
COMBAT_ACTION  { battle_id, turn_seq, actor_ref, action }  ← sólo de active_owner_player_id
        action ∈ SKILL(skill_id, target_ref) · MOVE(delta) · ITEM(item, target) · PASS · RETREAT
COMBAT_ACTION_COMMIT { battle_id, turn_seq, action }
MONSTER_TURN   { battle_id, turn_seq, decision_digest }    ← digest, no push (ver nota)
TURN_END       { battle_id, turn_seq, post_rng{...}, post_state_hash }
BATTLE_END     { battle_id, result, post_state_hash }
HOVER          { battle_id, player_id, actor_ref }         ← ch2, cosmético
```

> `MONSTER_TURN` va como **digest** porque el cerebro de monstruo se simula localmente desde el RNG fijado. El digest permite detectar divergencia de IA *antes* de que resuelva el daño, en lugar de después. Si E6 demuestra que `MonsterBrain::ReceiveData` es alcanzable, esto puede convertirse en un push autoritativo (el motor ya transmite decisiones de monstruo en la arena).

**Fase 6 — Liquidación**
```
RAID_END   { expedition_id, outcome ∈ SUCCESS|FAIL|RETREAT|WIPE }
SETTLEMENT { expedition_id,
             hero_deltas[{ hero_id, hp, stress, afflictions[], quirks_added[], quirks_removed[],
                           diseases[], trinkets_now[], xp, dead }],
             loot{ gold, heirlooms{}, trinkets_gained[] },
             quest_result, curio_knowledge_delta, journal_pages[] }
SETTLEMENT_APPLIED { expedition_id, seq }
TOWN_STATE_ADOPT   { chunked }            ← sólo en vN, al regresar
```

**Fase 7 — Presencia y futuro** *(existen en v1, latentes)*
```
PRESENCE  { player_id, state ∈ IN_TOWN|EMBARKING|IN_EXPEDITION(id)|LOADING|OFFLINE, screen_hint }
EXPEDITION_INVITE          { expedition_id, from_player_id }
EXPEDITION_INVITE_RESPONSE { expedition_id, accept | ignore }
EXPEDITION_JOIN_REQUEST    { expedition_id, hero_ids[] }
EXPEDITION_JOIN_GRANT      { expedition_id, chunked: map + raid state + party }
```

**Fase 8 — Salud y recuperación**
```
HEARTBEAT      { tick, rng{rules,anon,raid}, light_hash }        ← cada 500 ms, tripwire continuo
DESYNC_REPORT  { scope, seq, my_hash, host_hash, last_agreed_seq }
RESYNC_BEGIN   { resync_id, mode ∈ RNG_ONLY | SOFT_SNAPSHOT | HARD_SAVE_TRANSPLANT }
SNAPSHOT_CHUNK { resync_id, index, total, bytes }
RESYNC_COMPLETE{ resync_id, ok }
PAUSE { reason } / RESUME
PLAYER_DROPPED { player_id } / OWNERSHIP_REASSIGN { hero_id, new_owner_player_id }
```

### 5.3 Locks vs. reservas — la dicotomía

| Tipo de recurso | Mecanismo | Ejemplos |
|---|---|---|
| **Objeto con identidad** | **Lock exclusivo con lease** (TTL 10 s, renovado por actividad, liberado al caer) | héroe, ranura de actividad `(edificio, índice)`, nodo del árbol de mejoras, misión del tablón |
| **Recurso agregado / fungible** | **Reserva (CAS) arbitrada por el host** | oro, herencias, pila de baratijas, entrada de la diligencia, ranuras libres del roster |

**Regla de predicción:** todo se predice localmente (respuesta instantánea) **excepto el gasto de recursos**, que espera el ACK del host y se muestra "pendiente". En LAN/VPN son 5–50 ms; nadie lo nota, y elimina de raíz la carrera del oro. La predicción rechazada se revierte con la instantánea del objeto tomada antes de predecir, y se avisa: *"acción rechazada: <jugador> ya está usando <objeto>"*.

Compuestos (p. ej. equipar una baratija del baúl a un héroe): se toma el lock del héroe y una reserva sobre la pila de baratijas; nunca dos locks a la vez → no hay interbloqueo posible.

---

## 6. La pantalla de reparto de héroes

Modal, en dos etapas, abierta al iniciar una expedición.

### Etapa 1 — Formación del grupo (compartida, concurrente)
Vista espejada del panel de embarque. Cualquiera arrastra cualquier héroe `IDLE` a una de las 4 ranuras; el arrastre toma el lock de ese héroe (se ve en tiempo real en las otras pantallas, con el color del jugador). Estanterías por bando: *Cuartel* (filtrada por `RosterRegistry`, no por el roster del juego) y *Grupo (4)*.

### Etapa 2 — Reparto de propiedad (la parte BG3)
Las 4 ranuras se muestran como tarjetas; cada una lleva una **ficha de dueño**. Un jugador reclama arrastrando su ficha de color sobre una tarjeta, o pulsando la tarjeta con su ficha seleccionada.

- **Presets**: *Reparto equitativo* (round-robin por índice de jugador: 4 jugadores → 1/1/1/1; 3 → 2/1/1; 2 → 2/2), *El host controla todo*, *Manual*.
- **Invariante**: cada héroe tiene **exactamente un** dueño. Un jugador **puede** tener 0 héroes (permitido a propósito: en vN sus héroes pueden estar en otra expedición, y él va de consejero).
- **Ready-check**: el embarque exige `EMBARK_READY` de todos los jugadores conectados.

También en esta pantalla: provisiones (presupuesto compartido, gasto arbitrado por el host), aviso de *reglas congeladas*, y la **insignia de paridad** (verde = contenido idéntico en las 4 máquinas, verificado hace <N s).

### Implementación
**ImGui primero** (H1+H2), con paleta oscura/pergamino para chirriar menos. Migración posterior y **opcional** a la UI nativa reutilizando `TownUI::Panel::PartySetupDisplay` / `EmbarkParty` / `RosterList` / `HeroSlot` / `HeroDragObject`, que el binario confirma que existen y que **ya implementan arrastrar y soltar héroes**. Honestidad: el coste de instanciar un panel de Plinth desde código externo es **desconocido**; se trata como mejora, no como requisito.

Mientras la pantalla es modal, `SDL_PollEvent` se traga los eventos destinados al juego.

### La pantalla del futuro (se diseña ahora, se activa después)
**Puerta de Expedición**: al pulsar "Embarcar", si algún jugador está `IN_EXPEDITION`:
```
   ┌──────────────────────────────────────────────┐
   │  Steven está en la Cala.  [EN MAZMORRA]       │
   │                                              │
   │   [ Unirse a Steven ]      [ Ignorar ]        │
   │     → elige tus héroes       → te quedas      │
   │                                 en el pueblo  │
   └──────────────────────────────────────────────┘
```
En v1 la rama nunca se dispara (N ≤ 1), pero la pantalla, los mensajes y el flujo existen y se prueban con una segunda sesión sintética en tests. El indicador "EN MAZMORRA" junto al nombre es simplemente `PRESENCE` renderizado, y funciona en v1 desde el primer día.

---

## 7. DLC y mods: el manifiesto de paridad

Aquí es donde el activo existente vale más que todo lo demás junto.

### 7.1 La conclusión que invierte el pesimismo habitual

**Los mods de DD1 no ejecutan código: son datos declarativos** (verificado: cero motores de scripting, `LoadLibrary` ×1 para `dbghelp`, el verbo del motor ante un mod es *parsear*). Por tanto **los mods no son una amenaza al determinismo**: datos idénticos → simulación idéntica, por el mismo argumento que hace determinista al juego base. Los mods son un problema de **gestión de paridad**, no de netcode. En cualquier otro juego esto sería el asesino del proyecto; aquí es un problema resuelto por una herramienta que ya existe.

### 7.2 Contenido del manifiesto

Producido por `DDModManager.Core`, consumido por `dd_coop`:

1. **`exe_identity`** — SHA-256 de `Darkest.exe` + `buildid` de `appmanifest_262060.acf` + variante (`_windows` / `_windowsnosteam`).
2. **`dlc_set`** — carpetas presentes en `dlc\` (verificadas en tu máquina: `1117860_arena_mp`, `445700_musketeer`, `4964110_fires_edge`, `580100_crimson_court`, `702540_shieldbreaker`, `735730_color_of_madness`) **y** el campo `presented_dlc` del save. Ambos, porque *instalado* ≠ *presentado*.
3. **`mod_list` ORDENADA** — de **las dos** listas del save (`base_root/persistent_ugcs/applied_ugcs_1_0` y `base_root/applied_ugcs_1_0`), con la regla de identidad `NameInSave` (`PublishedFileId` para Workshop; `<Title>` **crudo, sin recortar** para locales — el caso `烈阳之眸 ` con espacio final ya está cerrado con pruebas). **Ordenada, no de pertenencia**: mismos mods en distinto orden ⇒ gana otro archivo ⇒ **las habilidades del mismo héroe cambian entre máquinas** ⇒ corrupción del roster compartido.
4. **`content_hash` por mod** — Merkle sobre `(ruta relativa, SHA-256)` de todo archivo que el juego sabe leer (`.darkest .json .xml .loc2 .csv .dm .png .atlas .skel .bank`), ordenado por ruta ordinal. Excluye `.exe/.dll/.bat/.lnk` (que el juego nunca toca), pero los **marca en la UI** como higiene de seguridad.
5. **`effective_overlay_hash`** — **la joya de la corona**. Hash del *conjunto de archivos resuelto*: para cada ruta relativa, el SHA-256 del archivo que **realmente gana** dado el orden de carga. Es el único hash que contesta de verdad a *"¿estas dos máquinas simularán igual?"*. El motor de conflictos ya calcula el ganador por ruta. Dos máquinas con listas de mods distintas pero *overlay efectivo* idéntico **deben** poder conectar — y ninguna otra herramienta del mundo puede decir eso.
6. **`persist_versions`** — el entero `version` de cada persist (`raid`=40993, `estate`=34, `game`=2). Caza derivas de versión del juego. Con Fire's Edge en circulación esto no es hipotético.
7. **`nonascii_report`** — carpetas de mod con nombre no ASCII, que el juego **ignora en silencio**. El manifiesto debe hashear *lo que el juego cargó de verdad*, no lo suscrito.

### 7.3 Política de la puerta

`PARITY_RESULT` es **binaria y bloqueante**. Divergencia → conexión rechazada, con diff legible:

> *«Jugador 2 tiene "Marvin Seo's Falconer" con hash `a1b2…`; tú tienes `c3d4…». [Localizar el mod del host] [Ver diferencias]»*

**Remediaciones de un clic, que el gestor ya sabe hacer:**
- *Localizar*: copiar un mod de Workshop a `mods\` para **congelarlo** contra la actualización automática.
- *Copiar el orden*: aplicar el orden del host a la partida del par (`CopiarElOrdenAOtraPartidaReproduceAmbasListas`).
- *Desactivar sobrantes*.
- **Exigir Steam Cloud desactivado para DD1 en todas las máquinas.** Es la trampa más tonta y la que más tiempo cuesta diagnosticar.

**Deriva a mitad de sesión** (Steam actualiza un mod del Workshop mientras juegas): re-verificación en cada barrera de semana y en cada embarque (barata: sólo mtime+tamaño; hash completo si cambió). Recomendación por defecto para campaña cooperativa: **localizar todos los mods**.

**DLC**: `dd_coop` **no requiere** `1117860_arena_mp` — no tocamos el bus del juego. Los DLC de contenido son datos más algunos sistemas cableados, y necesitan paridad como cualquier otra cosa. La puerta de hash del exe es doblemente importante porque el binario está **activamente mantenido** (build medida del 18 ago 2026).

---

## 8. Modos de fallo, detección y respuesta

| # | Fallo | Detección | Respuesta |
|---|---|---|---|
| 1 | Contenido divergente al conectar | Comparación de manifiesto | Rechazo + diff + remediación. Detección 100 % |
| 2 | Deriva de contenido en sesión | Re-verificación en barreras | Pausa, aviso, resync o cierre limpio de semana |
| 3 | **Divergencia de RNG** | `TURN_BEGIN`/`RAID_BARRIER`: comparar triplete RNG | **Reparación nivel 1**: el host re-fija el RNG. Detectada en **un turno** |
| 4 | **Divergencia de estado** (RNG igual, hash distinto) | `state_hash` en la barrera | La divergencia está en la evaluación de reglas ⇒ contenido o código. Pausa + reparación nivel 2/3 + volcado de trazas para diff |
| 5 | **Fuga de RNG cosmético** (un bark suena en una máquina y no en otra) | Se manifiesta como #3 | **Mitigado estructuralmente por H5** (PRNG cosmético privado). Si H5 resulta imposible, se detecta y repara cada turno. **Es el riesgo técnico principal del diseño** |
| 6 | Mapa divergente | `MAP_DIGEST_ACK` justo tras generar | Con H11 no puede ocurrir; si no, trasplante de `persist.map.json` antes de entrar |
| 7 | Conflicto de pueblo | Arbitraje de lock en el host | Rollback de la predicción del perdedor + mensaje nombrando al ocupante |
| 8 | Descubierto de oro | Dinero nunca predicho | Rechazo: *"fondos insuficientes (otro jugador gastó primero)"* |
| 9 | Avance de semana con alguien a medias | `WEEK_ADVANCE_BARRIER` + ack | Bloqueado hasta quiescencia total |
| 10 | Caída de un par en combate | Heartbeat, timeout 3 s | Pausa hasta 60 s para reconectar; luego `OWNERSHIP_REASSIGN` de sus héroes al host; la incursión continúa |
| 11 | **Caída del host** | Sin host | **v1: parada dura.** Cada uno conserva su save local; el del host es el canónico. **Migración de host explícitamente fuera de alcance en v1** — es un coste real y hay que decirlo |
| 12 | Reconexión | Token de sesión + `last_agreed_seq` | Replay del log de comandos si el hueco es corto; snapshot completo si no |
| 13 | **Parche de Steam sobre `Darkest.exe`** | Hash del exe ≠ conjunto de firmas cacheado | El mod **no instala hooks** y dice **qué firma concreta** falló. Nunca ejecutar sobre una build no reconocida |
| 14 | Se entra al Butcher's Circus | Detección de clase de UI / presencia rica | **Descarga total de hooks y negativa a funcionar.** No negociable |
| 15 | Falso positivo de antivirus | Reportes de usuario | Esperado. Firmar la DLL si es posible; **no** usar `CreateRemoteThread` reduce mucho la superficie |
| 16 | Corrupción de save | Regla de round-trip extendida | *Nunca escribir ni transmitir un save que no haga round-trip byte a byte.* Instantánea antes de cada barrera + rollback de una mano |
| 17 | Guardia de instancia única (misma máquina) | — | Hook de `CreateMutexW`, **sólo desarrollo** |
| 18 | Steam Cloud peleando con la sincronización | Detección en el gestor | Requisito bloqueante: desactivado en todas las máquinas |

### Escalera de reparación

```
Nivel 1  RNG_ONLY              re-fijar el triplete RNG. Coste: 12 bytes. Invisible.
Nivel 2  SOFT_SNAPSHOT         pausar, el host empuja el estado de combate autoritativo.
                               ⚠ Requiere serializador de estado de combate: sólo si E6 lo abarata.
Nivel 3  HARD_SAVE_TRANSPLANT  el host fuerza guardado; se envían persist.raid/map/roster/game;
                               todos recargan la campaña. 10-30 s de hachazo, pero REAL y
                               construible hoy con el códec DSON.
                               ⚠ INCIERTO: si el juego admite recargar campaña sin pasar por el
                                 menú principal. El motor tiene `as_load_campaign` en su propio
                                 procesador de progreso, pero no está verificado desde fuera.
Nivel 4  ABORT                 desconexión con exportación de logs A/B para diff.
```

### Forense de desincronización — gratis, ya está en el juego

El motor trae un trazador de RNG de fábrica: `PID: %d Name: %s Random int range: %d Value: %d Seed: %d` (y variantes para `uniform`, `normal`, `float A,B`, `bool`), en ~80 sitios estáticos. Modo depuración: activar la traza en todos los clientes, recolectar y **diffear hasta la primera línea divergente**. Es el camino más rápido posible a la causa raíz, y no cuesta nada implementarlo. Es exactamente lo que Red Hook hace con sus `SyncLog_*_A.txt` / `_B.txt`.

---

## 9. Lo incierto, y cómo se verifica

Ordenado por **decisividad ÷ coste**. Los primeros cuatro son de una tarde cada uno y ninguno requiere escribir netcode.

| # | Pregunta | Método | Qué decide |
|---|---|---|---|
| **E1** | ¿`-randomseed` produce de verdad la secuencia predicha del LCG? | Lanzar con `-randomseed 12345`, capturar las líneas `Random int range … Seed: N`, comparar con la secuencia calculada (`207482415, 1790989824, 2035175616, 77048696, …`) | **Valida el modelo de RNG de extremo a extremo.** Máximo valor, coste cero, sin código |
| **E2** | ¿La capa de presentación consume el RNG de reglas? | Dos ejecuciones con la misma semilla, una con audio/barks desactivados o idioma distinto; diff de trazas | Si divergen, **H5 pasa de deseable a obligatorio**. Es el riesgo #5 de la tabla anterior |
| **E3** | ¿Se puede forzar la semilla del mapa? | Parchear el sitio de `rand_s` en RVA `0x5e3134` a una constante; dos ejecuciones; comparar `persist.map.json` byte a byte | *Enviar 4 bytes* vs. *transferir 59 KB en cada embarque* |
| **E4** | Dos instancias en una máquina | Hook de `CreateMutexW` + `-profile` distintos | **Prerrequisito de todo el desarrollo posterior** |
| **E5** | ¿Qué hace *exactamente* el juego con contenido divergente? | Copiar un perfil a una máquina con contenido idéntico (¿carga?); luego quitarle UN mod y observar: ¿revienta, desaparece el héroe, silencio? | Toda la severidad de §8 está **deducida, no medida** |
| **E6** | ¿Son alcanzables `Darkest::EnableMultiplayer`, `GetNetworkAISelectSkill`, `CombatActionProcessor::ReceiveData` sin PlayFab ni DLC? | Ghidra/IDA sobre las tres funciones; instrumentación en runtime | Decide si alimentamos decisiones por la **costura del motor** (barato) o sintetizando entrada de UI (caro). **Afecta al esfuerzo, no a la viabilidad** — el camino de reserva siempre existe |
| **E7** | Los dos `rand_s` sin explicar (RVA `0x3cfe01`, `0x549aa3`) | Desensamblado dirigido | Puntos de entropía no controlados = desincronizaciones inexplicables |
| **E8** | ¿`-textsave` escribe saves en JSON plano? | Ejecutar con la bandera y mirar | Si sí, toda la capa de trasplante se vuelve **radicalmente** más barata y auditable |
| **E9** | ¿Hay dispatch SSE/AVX por CPUID que altere floats? | Misma semilla en dos máquinas con CPU distinta | **Bloqueante duro** si falla. Barato de comprobar |

### Otras incertidumbres declaradas (no verificadas, no asumidas)

- **La ubicación en memoria de los RNG de subsistema del pueblo** (`persist.progression.json:rng_seed` = 1467736229, `persist.town_event.json:rng_seed` = 1282763661). Sabemos que existen como campos persistidos y que hay 4 xrefs a la cadena `"rng_seed"`; **no** sabemos si su estado vivo es fácilmente direccionable. *Mitigación ya integrada en el diseño*: el pueblo replica **resultados**, no comandos, así que esta incertidumbre **no bloquea nada**.
- **La disposición en memoria de `Hero`, `Roster::Entry`, `Actor`.** Sólo se obtiene con ReClass.NET sobre el proceso vivo, apoyándose en el RTTI intacto.
- **Si el sistema de UI de Plinth permite instanciar `PartySetupDisplay` desde código externo.** Por eso la pantalla de reparto es ImGui en v1.
- **Si el juego tolera campos desconocidos dentro de un persist.** Por eso el estado de co-op vive en `coop.session.json` **al lado** del perfil, nunca dentro del save.
- **El estado VAC de la app 262060** no está confirmado en fuente autoritativa (SteamDB devolvió 403). La evidencia indirecta es fuerte y coherente (sin EAC/BattlEye en disco, sin declaración anti-cheat en la ficha, validación propia vía PlayFab), pero verifícalo antes de hacer nada público. La guardia del Circus (§3.5) hace que esto sea irrelevante en la práctica.

---

## 10. Veredicto de viabilidad

### **6 / 10** para la primera versión tal y como está especificada.

Desglosado, porque un número solo miente:

| Componente | Nota | Esfuerzo estimado (1 persona competente) |
|---|---|---|
| Transporte + paridad + lobby + pantalla de reparto + presencia | **9/10** | 4–8 semanas |
| Lockstep de combate, una expedición compartida, 4 jugadores | **7/10** | 3–6 meses *(condicionado a E1/E2)* |
| **Pueblo simultáneo, host-autoritativo, 4 jugadores** | **4/10** | 6–12 meses. **Aquí vive o muere el proyecto** |
| vN: varias expediciones simultáneas | **5/10** *dado lo anterior* | 2–3 meses adicionales |

**Por qué 6 y no 3** (ventajas estructurales que casi ningún proyecto de este tipo tiene):

- **Es por turnos.** No hay predicción de cliente, ni reconciliación, ni interpolación, ni compensación de latencia. 200 ms de ping es irrelevante. Eso elimina la parte más difícil del netcode, entera.
- **El RNG es un LCG de 32 bits con estado de 4 bytes**, pasado **por referencia** a toda la cadena de resolución de combate (`Behaviors::Combat_StartTurn(prng_minstd&, …)`, `Actor::ApplyHealthDamageInternal(prng_minstd&, …)`). Nadie escribe esa API por accidente: es la firma de un diseño pensado para poder controlar el flujo aleatorio. Un checksum de RNG cuesta 12 bytes.
- **RTTI intacto (3.077 descriptores), CFG desactivado, sin packer, sin DRM, sin anti-cheat de kernel.** Enganchar este binario es fácil para los estándares de 2026.
- **El render es SDL2 + OpenGL**, con puntos de enganche resolubles por nombre en la IAT → **inmunes a parches**.
- **La frontera pueblo/mazmorra coincide tres veces** (namespaces, archivos de save, patrón de concurrencia). El motor te regala la línea de corte.
- **Los mods son 100 % declarativos** → la paridad resuelve el determinismo bajo mods, que en cualquier otro juego es el asesino.
- **Ya posees medio proyecto**: códec DSON verificado byte a byte, censo de mods con hashes, motor de conflictos, control del orden de carga con las dos listas. Eso es, literalmente, la mitad del trabajo no-netcode más difícil, ya hecho y probado.
- **El motor ya contiene** un bus multijugador multicast, costuras de "héroe controlado por red", lockstep con semilla compartida y detección de desincronización. Aunque no lo llamemos, es una implementación de referencia dentro de la caja.

**Por qué 6 y no 8** (los costes reales, sin adornos):

- **Nadie lo ha hecho jamás.** Cero precedentes, cero comunidad, cero hombros de gigante. No es que fracasara: es que nadie lo empezó.
- **12,9 MB de `.text`, sin PDB, sin fuente.** Cada mutación de estado que haya que replicar hay que encontrarla a mano.
- **El pueblo es genuinamente difícil.** ~15 subsistemas acoplados, y replicar resultados exige localizar e invocar con seguridad los mutadores del motor (o conducir la UI). Es donde se van los meses.
- **La fuga de RNG cosmético (E2/H5) es un riesgo medido con mitigación no probada.** Si H5 resulta imposible y la fuga es real, el coste sube porque hace falta el nivel 2 de reparación, que sí exige serializar estado de combate.
- **4 jugadores multiplican la complejidad de propiedad y bloqueo** frente a 2.
- **Sin migración de host en v1**: si cae el anfitrión, se acabó la sesión.

### Recomendación de secuenciación (orden de construcción, no recorte de alcance)

Tu requisito de pueblo simultáneo no es negociable, así que no lo toco. Pero se construye **el último**, porque es el más caro y porque todo lo demás es su banco de pruebas:

```
M0  Experimentos E1-E4          ← 1-2 semanas. Decide la arquitectura definitiva.
                                  Si E1 falla, TODO el plan cambia. Hazlos primero.
M1  Proxy dbghelp + ImGui + guardia del Circus + SigResolver
M2  Manifiesto de paridad + lobby + transporte ENet + handshake bloqueante
M3  Pantalla de reparto + embarque + RosterRegistry completo (con las 5 reglas de §1.3)
M4  Lockstep de combate, una expedición, 4 jugadores.
    ← Aquí ya tienes un cooperativo jugable de verdad, con el pueblo en manos del host
      mientras los demás miran. Es demostrable y es el punto de no retorno.
M5  Pueblo simultáneo con locks y replicación de resultados.
M6  Varias expediciones simultáneas.  ← barato, porque M3 lo dejó todo preparado.
```

Estimación honesta de extremo a extremo: **12–24 meses** para una persona competente en C++ que además tenga que aprender ingeniería inversa. La mitad baja del rango si E6 sale bien; la alta si el pueblo se resiste.

**El consejo que más te va a servir**: la arquitectura que elijas en la primera semana decide si el proyecto sobrevive al año dos. El impulso natural será *"encuentro el puntero al héroe con Cheat Engine y sincronizo sus bytes por un socket"*. Eso funciona en la demo y se derrumba en cuanto llegan las aflicciones, los quirks, las enfermedades, los curios y las baratijas. Las cinco reglas de §1.3 y el principio rector de §0 son exactamente lo que impide esa deriva.

---

### Rutas relevantes (verificadas en esta máquina)

- Códec DSON reutilizable: `%USERPROFILE%\Desktop\TRABAJOS GENERATIVOS\Juegos\Darkest Dungeon\Gestor de Mods DD1\src\DDModManager.Core\Dson\`
- Orden de carga: `%USERPROFILE%\Desktop\TRABAJOS GENERATIVOS\Juegos\Darkest Dungeon\Gestor de Mods DD1\src\DDModManager.Core\LoadOrder\LoadOrderService.cs`
- Proyecto cooperativo: `%USERPROFILE%\Desktop\TRABAJOS GENERATIVOS\Juegos\Darkest Dungeon\Cooperativo DD1\`
- Binario objetivo: `D:\SteamLibrary\steamapps\common\DarkestDungeon\_windows\win64\Darkest.exe`
- Destino del proxy: `D:\SteamLibrary\steamapps\common\DarkestDungeon\_windows\win64\dbghelp.dll`
- DLC instalados (6, confirmados): `1117860_arena_mp`, `445700_musketeer`, `4964110_fires_edge`, `580100_crimson_court`, `702540_shieldbreaker`, `735730_color_of_madness`