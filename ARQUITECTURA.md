# Cooperativo de campaña para Darkest Dungeon 1 — Documento de referencia de arquitectura

**Versión:** 1.0 · **Fecha:** 18 de agosto de 2026 · **Alcance v1:** hasta 4 jugadores, todos juntos en la misma mazmorra con los héroes repartidos, pueblo simultáneo, LAN sobre VPN, con DLC y mods.

**Convenciones de este documento.** `[MEDIDO]` = verificado directamente sobre el binario, los saves o el `app.log` de esta máquina. `[INCIERTO]` = hipótesis razonada, con el experimento que la falsa pegado al lado. `[DECISIÓN]` = elección de diseño, con su justificación. Todo lo que no lleve etiqueta y afirme una capacidad del juego está mal escrito; si lo encuentras, trátalo como `[INCIERTO]`.

Todas las RVA son relativas a `ImageBase 0x140000000` y sirven **para validar un escáner de firmas, jamás para cablear**: ASLR y `HIGH_ENTROPY_VA` están activos `[MEDIDO]` y el ejecutable se reescribió en agosto de 2026 (`buildid 24784538`).

---

## 1. Veredicto en una frase

**Se puede, y este juego es un objetivo excepcionalmente favorable para ello —por turnos, con RNG de 4 bytes, sin anti-cheat de kernel, con RTTI intacto y con el mundo materializado en disco en vez de generado— pero no existe ningún precedente, el pueblo simultáneo a cuatro es el 60% del coste y no admite atajos, y la estimación honesta para un desarrollador competente en C++ que además tenga que aprender ingeniería inversa es de 3 a 6 meses hasta un cooperativo de mazmorra jugable y de 12 a 24 meses hasta el objetivo completo con pueblo simultáneo.**

Nota global de viabilidad: **6 / 10**. Desglose por subsistema en §7.

Lo que no se debe prometer nunca, y conviene decirlo ya: **no se puede meter un quinto héroe en el grupo**, y **no se puede tocar el pueblo simultáneamente sin enganchar el binario**. Ambas cosas están cerradas por el motor, no por falta de ingenio.

---

## 2. Los hechos duros

### 2.1 Qué capa de red tiene el juego de verdad

Existe una API de red propia y genérica en el namespace `Network`, con tres transportes y un bus de comandos multicast `[MEDIDO: RTTI + logs + verificación contra el `app.log` real del usuario]`.

```
Network::MultiplayerAPI::GameCommandsManager        AddGameCommandHandler  RVA 0x447250
Network::MultiplayerAPI::HandlerObject              ReceiveData            RVA 0x447430
Network::PlayFabAndRUDP::PlayFabAndRUDPManagement   ENet, IP:33333
Network::PlayFabAndSteam::PlayFabAndSteamP2PManagement
```

La firma del handler es `bool(const uint8* data, uint32 len, const MessageMetadata* meta)`: **carga útil opaca, el bus no sabe nada del contenido** `[MEDIDO: RTTI de `std::function`]`. Los handlers se registran por FourCC y el despacho es **multicast** (se invocan todos los registrados para un ID). La trama es `01 <msgId>` y hay siete IDs:

| ID | Handle | Clase registrada |
|---|---|---|
| 0 | `bat2` / `gpap` / `raid` | `Battle::GameControlMessageProcessor`, `Darkest::GameProgressControlMessageProcessor`, `Raid::GameControlMessageProcessor` |
| 1 | `bat2` | `Battle::CosmeticGameControlMessageProcessor` |
| 2 | `bat` | `Darkest::RaidInitProcessor` |
| 3 | `cirp` | `Darkest::CombatInitRequestProcessor` |
| 4 | `bat` | `Battle::CombatActionProcessor` (vft `0xe8f748`, objeto `Battle+0x838`, registro en `0x596d01`) |
| 5 | `pfp` | `ConnectionInitProcessor::PlayFabInitDataProcessor` |
| 6 | `gdp` | `ConnectionInitProcessor::GameDataProcessor` |

Los tres handles del `app.log` del usuario (`6775661`, `7366256`, `1667854960`) son exactamente `"gcm"`, `"pfp"` y `"cirp"` leídos como FourCC big-endian. La cadena de evidencia está cerrada.

**Y aquí están los cinco bloqueos que deciden que NO lo usemos como tubería** `[MEDIDO]`:

1. **El espacio de IDs está fijado en 7** por literales: `cmp rax, 7 / jae` en alta y baja, y `mov esi, 7` en el helper de crecimiento en RVA `0x4476f0`. Un ID ≥ 7 no tiene vector destino sin parchear cuatro sitios.
2. **La puerta anticheat está cableada por ID** en el despacho (`0x4474a1`–`0x4474b0`): si `!flagGlobal && meta == nullptr`, se rechazan exactamente los IDs `{0, 2, 4}` —game-control, raid-init y acción de combate, justo los tres que necesitaríamos— con *"Game state altering message received from non-anticheat protected source. Reporting match as suspicious."*
3. **Cualquier fallo de parseo llama a `ReportSuspiciousMatch`**, que envía telemetría a PlayFab. Un handler nuevo mal alineado no falla en silencio: reporta al servidor de Red Hook.
4. **La topología es 1v1**: una `Connection`, `OwnTeam`/`OtherPlayer`, `PlayerIdx`, `"STEAM: Already connected or connecting to a player, skipping request"`.
5. **Todo está tras el DLC del Circus**: `"TakePlayerTurn skipping because either steam is off or the DLC is not present in the profile."`

Y no aporta nada de lo que hace falta: **no existe una sola cadena de serialización de pueblo, roster, semana o quest sobre la red**. El único serializador de héroes es el loadout reducido de arena (id, variant, skills+nivel, weapon/armour level, trinkets) sobre statblocks separados (`.networkinfo.darkest`).

**El hallazgo que sí es oro, y hay que subrayarlo** `[MEDIDO]`: **la puerta anticheat vive en `GameCommandsManager::ReceiveData`, no en los procesadores.** Es decir, `Battle::CombatActionProcessor::ReceiveData` es un **aplicador de acciones de combate venidas de la red que ya existe**, y llamarlo directamente lo esquiva sin tocar ninguna bandera y sin invocar `ReportSuspiciousMatch`. Del bus del juego tomamos las **costuras de motor**, no el canal.

Existe además `Battle::GetNetworkAISelectSkill(ActorCombatSkill const*&, bool&)` `[MEDIDO: RTTI]`: **el motor ya sabe tomar la decisión de IA de monstruo desde la red.** Eso es un regalo, y lo explotamos en §3.6.

### 2.2 El RNG — los hechos que hacen viable todo el proyecto

`[MEDIDO por emulación instrucción a instrucción de 200.000 pasos]` El generador es **Park–Miller**, `estado = (estado × 16807) mod (2³¹−1)`, clase `prng_minstd`. **No es Mersenne Twister**: las constantes `0x9d2c5680` y `0xefc60000` dan cero ocurrencias.

Consecuencias, en orden de importancia:

- **El estado completo del RNG es un `uint32`.** No 624 palabras. Un checksum cuesta 4 bytes; forzar el estado cuesta un `mov`.
- **La transición es aritmética entera pura.** Cero coma flotante en el avance del estado: el generador es inmune a divergencia de FPU.
- **Hay exactamente dos generadores con nombre**, verificado por dos vías (constructor en RVA `0x4e1b90`, anclado por la cadena `"Rules"` y la constante `98209`; y barrido de los punteros de nombre pasados a los logs):

| Generador | Estado | Nombre |
|---|---|---|
| #1 | RVA `0x2ac4438` | `"Rules"` |
| #2 | RVA `0x2ac4458` | `""` (vacío) |

Layout del objeto (stride `0x20`): `+0x00` vptr, `+0x08` estado `uint32`, `+0x10` `char nombre[16]`. El objeto de incursión guarda además **su propia semilla en `+0x52C8`** ("Initial Raid" en el log de conexión).

- **El generador se pasa POR REFERENCIA a toda la cadena de resolución de combate** `[MEDIDO: 94 apariciones en nombres decorados]`:

```
Behaviors::Combat_StartTurn(prng_minstd&, Actor*)
EffectApplyInternal(prng_minstd&, Actor*, Actor*, Effect const*, ...)
Actor::ApplyHealthDamageInternal(prng_minstd&, float, eDamageType const&, ...)
Actor::ApplyDeathsDoor(prng_minstd&, Timeline*, bool)
Party::CheckForDeath(prng_minstd&)
Monster::PerformPreStartRoundAction(prng_minstd&, ...)
RaidUI::Screen::RaidDisplay::PerformActOutReaction(prng_minstd&, Actor*, Actor*, ...)   ← ojo
```

Nadie escribe esa API por accidente. Es la firma de un diseño pensado para poder aislar y reproducir el flujo aleatorio, y nos permite **leer el generador que el juego está usando de verdad** al enganchar `Combat_StartTurn` (llega en RCX), sin tener que adivinar cuál de los tres carriles es.

- **El juego trae un trazador de RNG de fábrica** `[MEDIDO]`: `PID: %d Name: %s Random int range: %d Value: %d Seed: %d`, con ~49 sitios estáticos de `int range` y 31 de `int range A,B`, más variantes `uniform`, `normal`, `float A,B`, `bool`. Es un diferenciador de desincronizaciones gratis.

- **`-randomseed` existe y siembra ambos generadores** `[MEDIDO]`. Con semilla 12345, el LCG verificado predice esta secuencia: `207482415, 1790989824, 2035175616, 77048696, 24794531, 109854999`. `-randomseed 0` no da 0, da `98209`.

- **El único obstáculo medido: la generación de mapa NO se siembra desde `-randomseed`.** En RVA `0x5e3134`, justo antes de `"Generating map with seed: %d"`, hay una llamada a `rand_s` (entropía del SO) enmascarada a `0x7FFFFFFF`. Ambas ramas convergen ahí. **Dos máquinas con la misma semilla generan mazmorras distintas.** No importa, por lo que viene ahora.

- **Hay cinco llamadas a `rand_s` en total.** Explicadas: arranque (`0x3ca561`, sólo si no hay `-randomseed`), init del `rng_seed` persistido (`0x56035c`), generación de mapa (`0x5e3134`). **Sin explicar: `0x3cfe01` y `0x549aa3`.** Son puntos de entropía no auditados y hay que abrirlos en Ghidra antes de dar por buena la sincronía.

- **`unordered_map` no se usa** `[MEDIDO]`: dos cadenas de error de la STL, cero instancias en RTTI. El orden de iteración de contenedores hash no es una amenaza aquí. Es inusualmente favorable.

- **La simulación es monohilo** `[MEDIDO]`: `_beginthreadex` ×5, `CreateThread` ×2, y los hilos que se nombran son de E/S y recursos (`StorageManager_IOThread`, `ResourceManager_ProcessingThread`, `SpineDataFactory::LOADINGTHREAD_Build`).

### 2.3 El mundo no se genera: se materializa

`[MEDIDO sobre `C:\Program Files (x86)\Steam\userdata\<cuenta de Steam>\262060\remote\profile_0\` — la carpeta `Documents\Darkest\profile_*` está vacía]`

`persist.map.json` (59.484 B) contiene `tiles`, `door0..door7`, `mappos`, `mash_index`, `content`, `trap`, `curio`, `knowledge`, `area_id`, `texture_id`. `persist.raid.json` (20.796 B) contiene `raid_instance`, `party`, `heroes`, `start_heroes_size`, `inventory`, `camp`, `inbattle`, `loot`, `stat_database`, `boss_last_blow_hero_guid`. **Ninguno de los dos contiene semilla alguna.**

La mazmorra se genera al embarcar y **se congela en disco**. Transferirla es copiar un archivo, no reproducir un stream. Esto elimina de golpe la capa de RNG más difícil y convierte cinco problemas distintos en un único primitivo (§3.4).

**Identidad de héroe, medida y nativa.** `persist.roster.json` tiene `nextGuid` en la raíz y un campo `uid` por héroe; las referencias cruzadas usan GUID en todas partes: `last_party_guids`, `controlling_actor_guid`, `source_guid`, `guarded_guid`. **El libro de reservas se indexa por `uid`.** Los nombres se repiten y las ranuras se renumeran; el `uid` no.

**El motor ya tiene el estado "héroe no disponible".** Campos por héroe: `roster.status`, `roster.building_name`, `roster.missing_duration`, `roster.missing_from`, `roster.timestamp`, `roster.before_on_start_town_visit_status`. Es la mecánica de "héroe encerrado en la Abadía". Es **exactamente la forma que necesita "EN MAZMORRA"** en la copia de pueblo de los demás, en vez de borrar al héroe del roster (que es lo que corrompe). `[INCIERTO: si el motor tolera un `building_name` desconocido → experimento E5]`

**La cartera es multi-divisa y los mods añaden divisas** `[MEDIDO]`: `wallet` con `type`/`amount` para `gold, bust, portrait, deed, crest, shard, memory, blueprint` **más** `AW_SQ, AW_SQF, kindness_milk, koban` de mods instalados. El depósito en garantía de moneda (§3.7) tiene que ser genérico sobre tipos, no cablear "oro".

**La paridad de DLC se lee del save** `[MEDIDO]`: `persist.progression.json` contiene `has_dlc_445700`, `has_dlc_580100`, `has_dlc_702540`, `has_dlc_735730`.

**El `TamperingManager` escribe su veredicto DENTRO del save** `[MEDIDO]`: `persist.estate.json` contiene `tampering`, `tampering_manager`, `foundLocalTamperedFile`, `foundGlobalTamperedFile`. `[INCIERTO: si un save reescrito por nuestro códec enciende esas banderas y con qué consecuencia → experimento E0, y es el primero de todos]`

Reparto por responsabilidades y tamaños reales: `game` 59 KB · `map` 59 KB · `upgrades` 56 KB · `town` 48 KB · `roster` 29 KB · `raid` 21 KB · `progression` 20 KB · `estate` 1,7 KB. **Pueblo y expedición caen en archivos distintos.** Versiones: `raid`=40993, `estate`=34, `game`=2.

### 2.4 Qué pueden y qué no pueden los mods

`[MEDIDO en tres planos independientes: binario, censo de 404 mods instalados, y el `app.log` real]`

**Los mods de DD1 no ejecutan código. Cero. Es un sistema 100% declarativo.** No hay motor de scripting (`LUA_`, `python`, `mono`, `squirrel`, `angelscript`, `v8`: cero coincidencias), `LoadLibrary` aparece **una vez** y `GetProcAddress` **dos** en todo el binario, consistente con la carga diferida de `dbghelp.dll` para volcados de crash. El verbo del motor ante un mod es `Parsing`, nunca *cargar* ni *ejecutar*. Los 34 ejecutables encontrados en 9 mods del Workshop son herramientas de autoría subidas por descuido (copias del `localization.exe` de Red Hook, con `SDL2.dll` y `glew32.dll` byte a byte idénticos a los del juego).

Toda la potencia del sistema es **sombreado de archivos por ruta**. El orden de carga vive **dentro de cada partida**, en dos listas: `base_root/persistent_ugcs/applied_ugcs_1_0` (completa, en orden) y `base_root/applied_ugcs_1_0` (el subconjunto aplicado). Regla de prioridad, impresa por el propio juego: gana el de más arriba.

**Esto invierte el pesimismo habitual.** En cualquier otro juego, los mods son el asesino del lockstep porque pueden ejecutar código no determinista. Aquí **los mods no son una amenaza al determinismo: son un problema de gestión de paridad**. Datos idénticos → simulación idéntica, por el mismo argumento que hace determinista al juego base. Y la paridad es exactamente lo que ya sabes calcular.

Trampas a documentar `[MEDIDO]`: `*.load_order.json` es orden de **bancos FMOD**, no de mods; la carpeta `scripts/` no contiene scripts (son `.darkest` de layout); las carpetas de mod con nombre no ASCII **el juego las ignora en silencio** mientras `persist.game` sigue diciendo que están; el techo de definiciones trinket+item es 4096 en el x64 y su desbordamiento es CTD sin informe.

**No existe ningún framework de inyección para DD1** — ni SKSE, ni ASI loader, ni proxy DLL, ni mod loader con código. Lo único con historial real es el parche binario estático de límites de 局外人, que no expone API ni carga nada. (Descartar el falso positivo que sale primero en las búsquedas: el artículo *«Skyrim Script Extender possible»* alojado bajo `/darkestdungeon/news/10469` es una noticia global de Nexus de 2011 sobre Skyrim, replicada en el feed de todos los juegos.)

### 2.5 Precedentes: no hay ninguno

**No existe, ni ha existido nunca, un mod funcional de cooperativo de campaña para DD1.** Ni parcial, ni alfa, ni abandonado a medias. El tema `darkest-dungeon` completo de GitHub no contiene ni un solo repo de multiplayer o networking: sólo editores de saves, backups y parsers. No es que fracasara: **es que nadie lo empezó públicamente.**

Lo que sí existe:
- **The Butcher's Circus** (oficial): PvP 4v4, lockstep con semilla partida (`seedHalf`), SyncLogs `_A.txt`/`_B.txt` para diffear, telemetría `was_desynced`/`desync_data`, y estado deliberadamente separado (`roster.network`, `circus_estate`, `mp_progression`). Es una **implementación de referencia dentro de la caja**, aunque no la llamemos.
- **`Reinisch/Darkest-Dungeon-Unity`**: reimplementación en Unity con Photon. Su multijugador es **PvP**, y el proyecto está muerto desde octubre de 2021. Es GPL-3.0 **y contiene contenido con copyright de Red Hook**: usarlo en privado es una cosa, distribuirlo es exponerse a un DMCA. Riesgo legal, no técnico, y hay que decirlo claro.
- **Teatro social**: Parsec + Discord, un jugador mueve el ratón y los amigos le dictan. Es lo que la gente llama "Darkest Dungeon co-op" en YouTube.

Familias de técnica comparables y su aplicabilidad: inyección sobre capa de scripting (Balatro, Noita, Slay the Spire, Hades) → **aplicabilidad cero**, es el requisito que DD1 no cumple. Secuestro del netcode existente (Elden Ring Seamless Co-op) → **nula en la práctica** (§2.1). Reverse engineering con estado host-autoritativo (Skyrim Together) → **el único camino real**, y su lección más valiosa es negativa: *el proyecto original se abandonó y se reescribió desde cero porque el código base era inmanejable*.

### 2.6 El entorno de enganche

`[MEDIDO]` PE32+ x64, MSVC, `.text` de 12,9 MB, sin PDB distribuido, **sin packer, sin SteamStub/CEG, sin ofuscación**. `DllCharacteristics = 0x8160`: HIGH_ENTROPY_VA on, ASLR on, NX on, **CFG off**, FORCE_INTEGRITY off. El RTTI está intacto y sin ofuscar (los dos barridos dan cifras distintas —363 nombres de clase en el pase de cadenas, 3.077 descriptores de tipo en el parseo estructurado del RTTI— pero la conclusión operativa es la misma: **las clases se identifican por nombre y las vtables son navegables**).

**El juego renderiza con OpenGL a través de SDL2, no con Direct3D.** No importa `d3d11.dll` ni `dxgi.dll`. Todos los tutoriales de hooking de `IDXGISwapChain::Present` son inaplicables. IAT relevante: `SDL_GL_SwapWindow` RVA `0xc60970`, `SDL_PollEvent` `0xc60a00`, `SDL_GL_CreateContext` `0xc60a10`.

**`dbghelp.dll` no está en `KnownDLLs` de este equipo y no existe en la carpeta del juego** (se resuelve desde System32), y `Darkest.exe` importa **una sola** función de ella. Colocar la nuestra es **añadir un archivo, no sustituir uno de Steam**.

**No hay anti-cheat de kernel**: ni EAC ni BattlEye en toda la instalación. La ficha de Steam no declara ningún software anti-cheat. `[INCIERTO: el estado VAC del appid 262060 no está confirmado en fuente autoritativa; SteamDB devolvió 403. La evidencia indirecta es fuerte y coherente en tres frentes, pero verifícalo en un navegador antes de hacer nada público.]`

Argumentos de línea de comandos verificados en `Darkest::ParseArguments` (RVA `0x3c99e0`, singleton `Darkest` en `0x2a54920`): `randomseed`, `textsave`, `profile`, `nosave`, `norestore`, `forcesave`, `skipvalidation`, `listtamperedfiles`, `allow_smaller_party`, `enable_autobattle`, `startquest`, `startmap`, `everythingunlocked`, **`enabledebughashoutput`**, y los de red `enet_mp` (+0x103f), `send_game_data` (+0x1043), `accept_remote_game_data` (+0x1042), `disable_local_anticheat_checks` (+0x1044), `enablenetwork`. El byte de la puerta anticheat vive en `+0x1040`.

---

## 3. Arquitectura recomendada

### 3.0 Principio rector

> **Adopción de estado en las fronteras de carga. Replicación de comandos entre ellas. Y en el pueblo, replicación de EFECTOS, no de intenciones.**

La primera mitad es lo que hace el proyecto posible: el motor ya tiene fronteras donde el mundo se materializa entero en disco y se recarga (embarcar, volver, cargar campaña), y ahí la transferencia de estado completo es gratis en percepción porque **la pantalla de carga ya existe**. La segunda mitad es lo que hace tratable el pueblo: nadie recalcula un dado en el pueblo, con lo que el determinismo del pueblo **deja de existir como problema**.

Y el corolario que gobierna la frontera:

| Dominio | Qué se replica | Por qué |
|---|---|---|
| **Combate / mazmorra** | **Decisiones** (lockstep con RNG sellado) | Un turno produce cientos de micro-efectos (daño, estrés, buffs, quirks, marcas, sangrado). Replicar *resultados* exigiría escribir un serializador de estado de combate completo — el trabajo que mató a Skyrim Together en su primera encarnación. Replicar *la decisión* son 24 bytes. |
| **Pueblo** | **Efectos** (host-autoritativo) | Una semana de pueblo son decenas de acciones gruesas y discretas. Replicar efectos es barato y elimina por construcción toda una clase de desincronización. |

La frontera pueblo↔mazmorra **coincide tres veces** `[MEDIDO]`: en el código (namespaces `TownUI::` / `Raid::` / `Battle::`), en los saves (`town`+`estate`+`upgrades` vs `raid`+`map`), y en el patrón de concurrencia (N actores simultáneos vs un actor por turno). Cuando el motor te regala la misma línea de corte tres veces, esa es la línea.

### 3.1 La corrección estructural: la autoridad NO es una instancia del juego

Es la decisión más importante del documento y viene impuesta por el requisito futuro. Si mañana puede haber a la vez el pueblo compartido y dos mazmorras, una instancia autoritativa tendría que estar simultáneamente en tres pantallas. Un `Darkest.exe` está en *una*. Si atas la autoridad a la instancia del anfitrión, **la primera vez que el anfitrión embarque, el pueblo se queda sin dueño**.

`[DECISIÓN]` **La autoridad vive en un proceso aparte: un demonio .NET, uno por máquina, con rol de Guardián electo.** Las instancias de `Darkest.exe` —incluida la del anfitrión— son todas participantes espejo.

Esto no encarece la v1: es el mismo trabajo colocado en el sitio correcto. Y convierte "varias expediciones a la vez" de rediseño en instanciación.

Cuatro razones adicionales, todas duras:
1. Cada trasplante implica recargar el juego. El estado autoritativo no puede vivir en algo que se reinicia.
2. La presencia "EN MAZMORRA" debe verla alguien que quizá ni tiene el juego abierto.
3. **El códec DSON, el escáner de mods y el servicio de orden de carga ya existen en C#, probados, y son código de proceso, no de motor.** Sacarlos del proceso del juego elimina una clase entera de riesgo de crash.
4. Mantener la DLL inyectada pequeña y tonta reduce lo que se rompe con cada parche de Steam y la superficie de falsos positivos de antivirus.

```
                 ┌──────────────────────────────────────────┐
                 │  ddcoop-daemon  (.NET, uno por máquina)  │
                 │  rol GUARDIÁN en exactamente uno:        │
                 │   · orden total del pueblo (townSeq)     │
                 │   · libro de reservas de roster          │
                 │   · leases y depósitos de moneda         │
                 │   · WAL durable                          │
                 │  en todos:                               │
                 │   · códec DSON + huella de paridad       │
                 │   · almacén de blobs + trasplante        │
                 │   · presencia, sesiones, transporte      │
                 └───────────────┬──────────────────────────┘
                                 │ named pipe local
                 ┌───────────────┴──────────────────────────┐
                 │  Darkest.exe  +  ddcoop-agent.dll        │
                 │  (proxy dbghelp.dll — deliberadamente    │
                 │   tonto: overlay, input, RNG, acciones)  │
                 └──────────────────────────────────────────┘
```

**Tres roles independientes y migrables por separado:**
- **Guardián**: orden total del pueblo, leases, depósitos, libro de reservas. Elegido por término (id más bajo vivo gana; término monótono). **Debe poder correr sin juego** —en una quinta máquina, o en la del que se levantó a por café— y eso es lo que hace posible el futuro.
- **Simulador de Pueblo**: exactamente una instancia de juego, en cada momento, ejecuta de verdad los efectos con dado (avance de semana, refresco de diligencia, evento de pueblo). No tiene estado propio; se reelige trivialmente.
- **Anfitrión de expedición** (uno por sesión): ordena los comandos de la incursión, decide los turnos de monstruo, produce el blob canónico.

### 3.2 Modelo de sesiones y las cinco reglas que hoy no cuestan nada

```
Coven (la partida compartida)
├── EstadoPueblo         autoritativo, único, versionado por townSeq
│     cartera multi-divisa · edificios y ranuras · mejoras · misiones
│     · eventos · semana · inventario de baratijas
├── Roster               FONDO COMÚN, indexado por uid
│     LIBRE | RESERVADO(lease) | EN_EXPEDICION(sesión) | LIQUIDANDO | MUERTO
├── Expedición[0..N]     v1: N ≤ 1 · vN: N arbitrario
│     sessionId · anfitrión · misión · 4 ranuras (heroUid × ownerId)
│     · log de comandos lockstep · blob canónico · frozen_rules_snapshot
└── Jugadores[1..4]      MENU | PUEBLO | REPARTIENDO | EMBARCANDO | EN_MAZMORRA | CAÍDO
```

**Invariantes comprobables en cada instantánea:**
- **I1 — Unicidad.** Cada `uid` aparece exactamente una vez en la unión de pueblo + todas las expediciones. Violarla es la corrupción que **duplica héroes**, la peor de todas. Se comprueba en cada `ROSTER_SNAPSHOT` y su violación es un fallo duro que **nunca se autorresuelve**.
- **I2 — Las baratijas viajan con el héroe.** Un héroe reservado reserva también los `uid` de sus baratijas equipadas, que salen del fondo común de `persist.estate.json`. Sin esto, dos jugadores equipan el mismo Anillo del Mártir.
- **I3 — El grupo es exactamente 4 ranuras.** Cableado en las máscaras de rango de cada habilidad, el targeting, la formación y el arte. `allow_smaller_party` sugiere que se puede ir con menos `[INCIERTO → E9]`; **nada sugiere que se pueda ir con más**.
- **I4 — La liquidación es un comando de pueblo.** Cuando una expedición vuelve, su resultado entra por el mismo log ordenado que cualquier compra. Así el mismo héroe no puede ser tocado a la vez por una liquidación y por la Abadía.
- **I5 — Reglas congeladas.** La expedición congela al embarcar lo que el pueblo le aporta (habilidades de campamento desbloqueadas, coste y disponibilidad de provisiones, bonos de distrito). Si el pueblo compra una mejora con una incursión en vuelo, cambia las reglas de una partida ya empezada. Se aplica en la liquidación, no antes.

**Las cinco reglas que hay que escribir en el primer commit** —baratas ahora, imposibles de retroadaptar:

1. **Nada referencia a un héroe por índice de ranura.** Todo por `uid` `[MEDIDO: existe]`. El mapeo `uid → slot_index` es local a cada máquina.
2. **Todo mensaje de incursión lleva `sessionId`**, y el receptor lo valida. En v1 siempre vale 1. Cuesta 4 bytes hoy; cuesta reescribir el protocolo después.
3. **El pueblo nunca asume ser la única sesión.** La disponibilidad de un héroe se consulta *siempre* al libro de reservas, jamás al roster del juego.
4. **`frozen_rules_snapshot` al embarcar** (I5).
5. **`PRESENCE` y `EXPED_JOIN_OFFER` existen en el protocolo desde el día uno**, con sus pantallas, aunque en v1 la rama esté latente. Se prueban con una segunda sesión sintética en tests. Eso es tu indicador "EN MAZMORRA" y tu pantalla "Unirse / Ignorar", construidos antes de necesitarlos.

**Cómo cierra vN.** La clave que lo hace barato: **cada cliente sólo simula las sesiones en las que participa.** Un jugador en el pueblo simula el pueblo; uno en la expedición 2 simula la expedición 2 más un snapshot congelado del pueblo. **Nadie simula la expedición de otro.** Cuando alguien vuelve al pueblo tras una expedición y el pueblo ha avanzado sin él, no se reproducen comandos hacia atrás: **se adopta el estado del pueblo del Guardián**, y eso coincide exactamente con una frontera de carga del motor. Principio rector, otra vez.

### 3.3 Componentes

**`ddcoop-agent.dll`** — C++17/MSVC x64, proxy de `dbghelp.dll` en `_windows\win64\`. Responsabilidades, y **sólo** estas:

1. Superponer la interfaz (Dear ImGui) y capturar/filtrar la entrada.
2. Leer y escribir la tripleta de estados RNG.
3. Capturar la acción de combate local y aplicar la remota.
4. Provocar guardado forzado y carga de perfil.
5. Observar mutaciones de pueblo (vía `EventManager`) y aplicar mutaciones remotas.
6. Puertas de seguridad (auto-desactivación en el Circus).
7. Hablar por el pipe con el demonio. **Cero red propia. Cero formato de guardado.**

**Regla de hilos, no negociable:** el agente sólo toca estructuras del juego dentro de los hooks de `SDL_GL_SwapWindow` y `SDL_PollEvent`, ambos en el hilo principal. Todo lo que llega de la red se encola y se drena en la frontera de frame. Nunca hay un hilo de red tocando memoria del juego. El binario avisa de esta clase de error por su cuenta (`"Warning: FlushSaveDataAsync called from non-main thread!"`).

**`ddcoop-daemon`** — C#/.NET, reutiliza `DDModManager.Core` directamente:

| Módulo | Reutiliza | Responsabilidad |
|---|---|---|
| Transporte | — | TCP en estrella, framing, latido, reconexión |
| Registro de sesiones | — | Alta/baja de expediciones, presencia |
| Libro de reservas | — | Diario append-only de leases, replicado en los N demonios |
| Almacén de blobs | — | Blobs direccionados por SHA-256, troceados, reanudables |
| Guardia de paridad | escáner + hashes + motor de conflictos | Huella de contenido; bloqueante |
| Orden de carga | `LoadOrderService.cs` | Lee y escribe **ambas** listas; remedia divergencias |
| Cirujano DSON | `DsonFile.cs`, `DsonNode.cs` | Trasplantes de subárbol; regla de round-trip |
| Quiesciencia de disco | — | Espera a que el guardado asíncrono termine antes de leer |
| IPC | — | Named pipe hacia el agente |

**El activo que más vale, y no fue diseñado para esto:** `DsonNode.Value` guarda **bytes crudos sin interpretar** y `OriginalPadding` conserva el relleno que el juego deja entre nombre y valor. **El códec puede trasplantar subárboles enteros entre archivos de partida sin entender la semántica de un solo campo.** Para "mover el héroe uid 7 de la partida canónica a la del cliente 3" eso es suficiente: sólo hacen falta nombres y estructura, no tipos ni valores.

Advertencia conocida: `OriginalPadding` sólo se repone si la longitud coincide; un campo trasplantado recibe ceros donde el juego dejaba basura. Rompe la identidad byte a byte pero **no la validez** —ya probado E2E escribiendo listas nuevas en `profile_1`—. Aun así, **todo trasplante se valida abriendo el juego, no sólo releyendo el archivo.**

Regla heredada del códec y endurecida: *nunca se escribe en un save que no supere el round-trip* → **nunca se PUBLICA un blob que no supere el round-trip.**

### 3.4 El primitivo universal: el trasplante de incursión

`[DECISIÓN]` Construir esto una vez y bien es la mejor inversión del proyecto, porque **el mismo mecanismo resuelve cinco problemas distintos**.

**Blob de incursión** = `persist.map.json` + `persist.raid.json` + el subárbol de los héroes participantes de `persist.roster.json` + las baratijas referenciadas de `persist.estate.json` + las banderas `inraid`/`raiddungeon`/`raid_save` de `persist.game.json`, todo con su entero `version` `[MEDIDO: todos esos campos existen]`.

**Producción:** barrera → todos pausan → el productor fuerza guardado → el demonio espera quiesciencia de disco (mtime y tamaño estables) → lee, valida round-trip, empaqueta, hashea → publica. **Consumo:** los demás escriben el blob en su perfil, el agente dispara la carga, todos confirman `LOAD_READY`, se reanuda.

| Uso | Cuándo |
|---|---|
| **Arranque de expedición** | El anfitrión embarca (el motor materializa el mapa al embarcar) y difunde. Los otros tres cargan. La pantalla de carga ya existe: es gratis. |
| **Alta en curso** | Alguien se une a una expedición ya empezada. Sólo carga él; los demás esperan en barrera. |
| **Resincronización** | El detector de divergencia salta. El anfitrión difunde; todos recargan. 10–30 s de coste, y la partida no muere. |
| **Migración de anfitrión** | El anfitrión se cae. El cliente con mayor `seq` aplicado se promueve, produce blob, los demás recargan. |
| **Avance de semana** | El momento con más dados del pueblo se convierte en un trasplante de checkpoint, en vez de intentar sincronizar el `rng_seed` de `progression` y `town_event`. |

Que el generador de mapas se siembre con `rand_s` deja de importar: **no reproducimos el mapa, lo copiamos.** `[Y si E3 sale bien, hay una optimización opcional: parchear el sitio de `rand_s` en RVA `0x5e3134` para forzar la semilla convierte "transferir 59 KB" en "enviar 4 bytes". Es una mejora, no un requisito.]`

### 3.5 Puntos de enganche

**Vector de carga: proxy `dbghelp.dll`.** `[DECISIÓN, justificada en §2.6]` `DllMain(DLL_PROCESS_ATTACH)` corre antes del entry point con la IAT ya poblada: momento determinista y temprano, sin proceso externo, sin `OpenProcess`, sin carrera. Rechazados: `SDL2.dll`/`fmod.dll` (los gestiona Steam y los restaura al verificar; SDL2 exporta 548 símbolos que reenviar), `CreateRemoteThread` (carrera + indistinguible de un inyector para el antivirus), launcher con `CREATE_SUSPENDED` (rompe el lanzamiento desde Steam y choca con la guardia de instancia única).

| # | Punto | Ancla de localización | Para qué | Robustez |
|---|---|---|---|---|
| **H1** | `SDL_GL_SwapWindow` (IAT `0xc60970`) | nombre de DLL + función | Overlay, drenaje de la cola de red en el hilo del juego, muestreo de estado. Un nivel **por encima** de `wglSwapBuffers`, donde engancha `gameoverlayrenderer64.dll` de Steam → menos colisión | **Inmune a parches** |
| **H2** | `SDL_PollEvent` (IAT `0xc60a00`) | ídem | Entrada de ImGui **y** neutralización (`e->type = SDL_FIRSTEVENT`) cuando no es tu turno o hay pantalla modal. Evita parchear `Darkest::UpdateInputInternal` | **Inmune** |
| **H3** | Estados RNG `0x2ac4438` / `0x2ac4458` | ctor `0x4e1b90`, anclado por `"Rules"` + constante `98209` | No es un hook: son dos punteros. Leer 8 B por acción = detector casi perfecto. Escribir = sellar los 4 clientes | Alta |
| **H4** | Semilla de incursión `raidObj+0x52C8` | rutina de resiembra `0x5fce20` (`"Resetting rng data.%d %d"`), que escribe los tres en secuencia | Tercer valor de la tripleta. **La rutina existe porque el juego ya sincroniza semillas por red** | Alta |
| **H5** | `Battle::CombatActionProcessor::ReceiveData` (vft `0xe8f748`, objeto `Battle+0x838`) | ancla `"Invalid actor index received for comabat action."` | **Aplicador de acciones remotas que YA EXISTE.** Invocarlo directamente esquiva la puerta anticheat, que vive en `GameCommandsManager::ReceiveData` (§2.1) | Media — **E2** |
| **H6** | Captura de la acción local | vtables `Battle::` vía RTTI + `Behaviors::Combat_StartTurn(prng_minstd&, Actor*)` | Interceptar el commit de habilidad, no ejecutarlo, enviarlo, y aplicarlo sólo al llegar el commit ordenado. Sin ancla de cadena: es trabajo de Ghidra | Media |
| **H7** | `Battle::GetNetworkAISelectSkill(ActorCombatSkill const*&, bool&)` | símbolo RTTI literal | **El anfitrión ejecuta `MonsterBrain` de verdad y difunde; los otros tres entran por aquí.** Elimina la clase de desincronización más traicionera | Alta para localizar, media para usar |
| **H8** | `RaidUI::Screen::RaidDisplay::PerformActOutReaction(prng_minstd&, ...)` | nombre decorado | Medir y, si procede, sustituir el generador por un PRNG cosmético privado. **Ver §5, riesgo nº 1** | Alta para localizar — **E4** |
| **H9** | Guardado forzado y carga de perfil | ancla `"Warning: FlushSaveDataAsync called from non-main thread!"`; hilo `StorageManager_IOThread`; arg `forcesave` | **Sin esto no hay trasplante.** El guardado es asíncrono: hay que saber cuándo terminó o se publica un blob a medio escribir | Media |
| **H10** | Mutadores de pueblo (seis dominios) | eventos con nombre: `EstateCurrencyChangeEvent`, `HeroRecruitedEvent`, `HeroDismissedEvent`, `HeroSkillUpgradedEvent`, `HeroUsedItemEvent`, `HeroAfflictionVirtueEvent` | **Observar es barato** (registrar `EventListener<T>`). **Aplicar es el coste real del proyecto** | Baja — **E7** |
| **H11** | Guardia del Circus | `TownUI::Panel::MatchmakingDisplay`, `#Status_InCircus`, `#Status_InMatch` | **Auto-desactivación total.** Veinte líneas que eliminan el único riesgo material del proyecto | Alta |
| **H12** | `CreateMutexW` (IAT KERNEL32) | nombre | Dos instancias en una máquina. **Sólo desarrollo** | Inmune |

**Lo que deliberadamente NO se engancha:** `GameCommandsManager::AddGameCommandHandler`, el byte de la puerta anticheat en `Darkest+0x1040`, los flags `-enet_mp`/`-send_game_data`/`-accept_remote_game_data`, y `Darkest::EnableMultiplayer`. Motivo único y suficiente: **cualquier fallo de parseo en esas rutas llama a `ReportSuspiciousMatch`, que envía telemetría a PlayFab.** Un cooperativo de campaña no tiene ninguna razón para tocar la infraestructura en línea de Red Hook, y sí una razón excelente para no hacerlo.

**Escala de fragilidad, de más a menos robusta:** (1) resolución por nombre de import — inmune; (2) RTTI — sobrevive a recompilaciones; (3) escaneo anclado en cadenas de log — el binario está lleno de ellas y son mucho más estables que patrones de bytes; (4) AOB con comodines en todo desplazamiento; (5) direcciones absolutas — **jamás**.

**Regla de auto-test, no negociable:** cada firma debe devolver **exactamente una** coincidencia. Si devuelve cero o varias, **el mod no instala hooks y dice qué firma concreta falló**. Engancharse a una dirección equivocada produce corrupción de memoria que cuesta días diagnosticar; un fallo ruidoso vale su peso en oro. Los offsets de campo van **todos en un único archivo** con constantes con nombre, nunca esparcidos: cuando llegue un parche quieres editar un archivo, no cazar números por veinte.

Ventaja estructural: **CFG está desactivado**, así que sustituir punteros de vtable y destinos indirectos no dispara mitigaciones.

### 3.6 Protocolo de red

`[DECISIÓN]` **TCP, una conexión por cliente, estrella hacia el Guardián, con `TCP_NODELAY`, puerto propio configurable (por defecto 34333 — deliberadamente NO el 33333 del ENet del juego).**

Justificación: el tráfico son decenas de bytes por acción humana; el **orden total** es exactamente lo que quiere un log de comandos y TCP lo regala; sobre una VPN no hay NAT que atravesar; el único tráfico que se beneficiaría de UDP (cosméticos) es descartable por definición y se coalesce en la capa de aplicación. Menor superficie, menos dependencias, menos que salga mal. **Selector de adaptador obligatorio en la UI de arranque** (Radmin da 26.x, Hamachi 25.x, ZeroTier 10.x/172.x): enlazar al adaptador equivocado es la causa número uno de "no conecta".

**Framing:** `[u32 len][u8 canal][u16 tipo][u16 schemaVer][u32 seq][payload]`, little-endian. `schemaVer` **por mensaje**, no global: permite evolucionar un mensaje sin romper la sesión. Cadenas como `u16 len + UTF-8` — imprescindible: hay mods con nombres CJK y con espacios finales significativos. Identificadores de contenido (`skillId`, `trinketId`, `questId`) van **como cadena, nunca como índice**: los índices dependen del orden de mods.

**Canales:** 0 control y comandos (fiable ordenado) · 1 blobs troceados · 2 cosmético (coalescido, descartable, **jamás afecta a la simulación**).

**Catálogo, agrupado por fase:**

```
--- 0x0 Sesión y paridad (antes de nada más) -------------------------------
HELLO            {proto, modVer, playerId, name, exeSha256, buildId}
PARITY_MANIFEST  {dlcFlags{has_dlc_445700,580100,702540,735730}, dlcFolders[],
                  presentedDlc, mods[{nameInSave, source, orden, contentHash}],
                  appliedListHash, persistentListHash, effectiveOverlayHash,
                  persistVersions{}, nonAsciiReport[]}
PARITY_VERDICT   {ok, diffs[{clase, esperado, obtenido, textoHumano, remedioId}]}
WELCOME          {playerId, coven, wardenId, term} | REJECT {motivo, detalle}
HEARTBEAT        {tMs}          1 Hz
WARDEN_ANNOUNCE  {wardenId, term, lastTownSeq} / WARDEN_ELECT {candidato, term, lastTownSeq}

--- 0x1 Presencia y roster ------------------------------------------------
PRESENCE          {playerId, estado, sessionId?, heroUidsOwned[], desde}   ← "EN MAZMORRA"
ROSTER_SNAPSHOT   {seq, entradas[{uid, slot, classId, nombre, estado, sessionId?,
                                  leaseId?, trinketUids[]}]}
RESERVE_REQ       {reqId, sessionId, heroUids[], trinketUids[]}
RESERVE_GRANT     {reqId, leaseId, expira} | RESERVE_DENY {conflictos[]}
RESERVE_RENEW     {leaseId}       ← latido; sin él, expira
RESERVE_RELEASE   {leaseId, motivo}

--- 0x2 Pueblo (orden total, EFECTOS) -------------------------------------
TOWN_LEASE_REQ    {objeto}   objeto = "hero:<uid>" | "building:<id>"
                             | "slot:<building>:<n>" | "coach:<i>" | "upgrade:<id>"
TOWN_LEASE_GRANT  {objeto, leaseId, expira} | TOWN_LEASE_DENY {retenidoPor}
ESCROW_REQ        {reqId, divisas{tipo:cantidad}}        ← multi-divisa [MEDIDO]
ESCROW_GRANT      {reqId, escrowId} | ESCROW_RELEASE {escrowId, gastadoReal{}}
TOWN_INTENT       {intentId, playerId, cmd, escrowId?, leaseIds[]}
TOWN_COMMIT       {townSeq, intentId, playerId, EFECTO}  ← difusión: efecto, no intención
TOWN_REJECT       {intentId, motivo: SIN_LEASE|FONDOS|OBSOLETO|INVARIANTE}
TOWN_HASH         {townSeq, hash}                        ← cada cliente, cada N commits
TOWN_CHECKPOINT   {townSeq, blobId, sha256, tam}
WEEK_PROPOSE / WEEK_VOTE / WEEK_COMMIT {blobId}          ← barrera

--- 0x3 Expedición y reparto ----------------------------------------------
EXPED_CREATE      {sessionId, hostId, questId, dungeon, dificultad,
                   ranuras[4]{uid|VACIA, ownerId|SIN_DUEÑO}, política}
EXPED_LIST        {sesiones[]}
EXPED_JOIN_OFFER  {sessionId, deJugador, ranurasLibres[]}   ← pantalla "unirse / ignorar"
EXPED_JOIN_REQ / EXPED_JOIN_GRANT {blobId} / EXPED_JOIN_DENY / EXPED_IGNORE
OWNERSHIP_SET     {sessionId, ranura, ownerId}
READY             {sessionId, playerId, listo}
EMBARK_COMMIT     {sessionId, seedRules, seedAnon, seedRaid,
                   frozenRulesDigest, blobId, provisiones[]}

--- 0x4 Incursión y combate (lockstep) ------------------------------------
RAID_TURN_GRANT   {sessionId, turnNo, actorUid, ownerPlayer, deadlineMs?}
RAID_INTENT       {sessionId, clientSeq, ranura, tipo, payload}
RAID_COMMIT       {seq, sessionId, ranura, tipo, payload,
                   preRules, preAnon, preRaid}            ← SELLADO DE RNG
MONSTER_COMMIT    {seq, actorIdx, skillId, objetivos[]}   ← el anfitrión decide y difunde
TOKEN_SET         {sessionId, playerId}                   ← "la antorcha"
RAID_BARRIER      {seq, postRules, postAnon, postRaid, stateHash}
RAID_DESYNC       {seq, hashes[]}
RAID_END          {sessionId, resultado}
SETTLEMENT        {leaseId, deltasHeroe[{uid, hp, stress, quirksAdd[], quirksDel[],
                   enfermedades[], afflictionOrVirtue, resolveXp, trinketsEquip[], muerto}],
                   botin{divisas{}, trinketsGanados[], itemsGanados[]},
                   misión{questId, resultado}}
    tipo ∈ HABILIDAD{skillId, objetivos[]} | OBJETO | PASAR | RETIRADA | MOVER
         | PUERTA | CURIO{curioId, opción, itemUsado?} | PROVISION | BOTIN
         | CAMPAMENTO{skillId, objetivo} | ANTORCHA

--- 0x5 Blobs ------------------------------------------------------------
BLOB_OFFER {blobId, sha256, tam, nChunks, tipo} / BLOB_WANT / BLOB_CHUNK / BLOB_DONE
LOAD_BARRIER {sessionId, blobId} → LOAD_READY {playerId} → RESUME {tick}

--- 0x6 Salud ------------------------------------------------------------
PEER_LOST / HOST_CLAIM {sessionId, ultimoSeqAplicado} / HOST_ASSIGN {nuevoHost, blobResync}
PAUSE {motivo} / RESUME
```

**Las tres reglas de ordenación, y son el corazón:**

1. **El Guardián (pueblo) o el anfitrión de expedición (incursión) asigna un `seq` monótono y sin huecos a toda operación confirmada.** Los clientes aplican estrictamente en orden. Un hueco es fatal —TCP no debería producirlos— y dispara resincronización.

2. **Cero predicción local en combate. Nunca.** Incluido el dueño del héroe: envía `RAID_INTENT`, **no ejecuta**, espera `RAID_COMMIT`, y entonces aplica —igual que los otros tres. Cuesta un RTT (5–50 ms en VPN, invisible en un juego donde piensas diez segundos cada acción) y elimina de raíz la clase de fallo "el actuante aplicó antes y divergió". El hook se comporta como una bifurcación: **un único camino de código para local y remoto.**

3. **Cada `RAID_COMMIT` lleva sellada la tripleta RNG previa.** Antes de ejecutar, las cuatro máquinas escriben esos tres `uint32` en `0x2ac4438`, `0x2ac4458` y `raid+0x52C8`. **La deriva de RNG no se acumula: se resetea en cada acción.**

La regla 3 es la que convierte el determinismo de esperanza en invariante comprobable, y sólo es posible porque el generador es Park–Miller con estado de 32 bits en direcciones conocidas. Con un Mersenne Twister de 624 palabras esto no se podría hacer.

**Turnos de monstruo.** `[DECISIÓN]` **El anfitrión ejecuta `MonsterBrain` de verdad y difunde la decisión; los otros tres la inyectan por `GetNetworkAISelectSkill` (H7).** No se confía en el determinismo de la IA. Razón: la decisión de IA es la parte más dependiente de orden interno y de estado acumulado, y es donde una divergencia es más traicionera porque resuelve daño inmediatamente después. `[INCIERTO: alcanzabilidad de H7 fuera del modo arena → E6. Plan de reserva: confiar en el determinismo con `RAID_BARRIER` por turno, que lo detecta en el turno siguiente.]`

**Control fuera de combate: "la antorcha".** Mover el grupo, abrir puertas, curios, provisiones, botín, campamento y antorcha **no están gated por turno** y no pertenecen a un héroe concreto. Cuatro personas peleándose por abrir la misma puerta es un desastre de UX antes que un problema técnico. Se resuelve con un testigo explícito: por defecto lo tiene el anfitrión, se pasa en un clic, cualquiera puede pedirlo. Excepción razonable: las habilidades de campamento y los objetos con alcance de héroe los emite **el dueño de ese héroe**. Mecánicamente es el mismo log con otro predicado de validez: cero maquinaria nueva.

### 3.7 El pueblo simultáneo — el caso difícil, en cuatro piezas

El requisito es innegociable y no lo toco. Pero hay que ser exacto sobre por qué es caro: **el pueblo no tiene fusión natural.** El oro es un contador (fusionable), pero el número de semana, las ranuras de actividad, el árbol de mejoras y la lista de misiones **no admiten CRDT**. La solución es concurrencia clásica: un solo escritor por objeto, y conflictos resueltos por rechazo, no por mezcla.

**Taxonomía de objetos y política:**

| Clase | Ejemplos `[nombres MEDIDOS en los saves]` | Política |
|---|---|---|
| **Contadores fungibles** | `gold, bust, portrait, deed, crest, shard, memory, blueprint` + divisas de mods (`AW_SQ`, `koban`…) | **Depósito en garantía.** Sin lease |
| **Objetos exclusivos** | un `uid` de héroe · una ranura de `activities` de un edificio · una entrada de `hero_recruit` (diligencia) · una misión · una instancia de baratija | **Lease con TTL ~20 s**, renovado por actividad |
| **Acciones globales** | `ADVANCE_WEEK` · compra de mejora (cambia costes y reglas) · rerol de `town_event` | **Barrera:** sólo con cero leases vivos y cero expediciones en vuelo |

**(a) Leases por objeto.** Antes de tocar un edificio, un héroe o una entrada de la diligencia, el cliente pide el lease al Guardián. **La superposición pinta el objeto con el color del jugador que lo tiene** —"Ana está mirando a Reynauld", "Luis está en el Herrero"—. Es una función de UI, pero **es lo que decide si el pueblo simultáneo es agradable o insufrible.** Los leases tienen TTL y latido: un jugador que se cae no bloquea el Sanatorio para siempre.

**(b) Depósito en garantía multi-divisa.** El oro es un contador compartido, no un objeto: no se puede "leasear". En su lugar, antes de entrar a una pantalla de gasto el cliente reserva un depósito, y la superposición muestra **disponible = fondo − depósitos ajenos**. Así el rechazo por fondos insuficientes es casi imposible, que es lo que importa: rechazar *después* de que el juego ya aplicó la compra localmente obligaría a deshacer una mutación nativa, y eso no se puede hacer limpiamente.

**(c) Ejecución local optimista + replicación de EFECTO.** El jugador pulsa; su juego aplica de forma nativa; el agente **observa** la mutación por el `EventManager`; se envía como intención con el efecto ya resuelto; el Guardián le asigna `townSeq`; los otros tres **aplican el efecto** con los mutadores. **Nadie recalcula un dado.** Corolario: si la acción tenía componente aleatoria (qué quirk se quitó, qué reclutas salieron, qué evento tocó), el resultado que se difunde es el que salió en la máquina del que actuó, y las otras tres lo aceptan como dato.

**(d) Los momentos con más dados se convierten en trasplante.** Avance de semana, refresco de diligencia, evento de pueblo, generación de misiones: barrera → el Simulador de Pueblo los ejecuta → produce checkpoint → los cuatro cargan. Esto es lo que hace **innecesario** sincronizar el `rng_seed` de `persist.progression.json` y `persist.town_event.json`: no se sincronizan, se transportan enteros dentro del checkpoint.

**Resolución de conflictos, caso por caso, todos por lease + orden total:**

| Conflicto | Qué pasa |
|---|---|
| Dos jugadores mandan al mismo héroe a actividades distintas | El primero obtiene el lease; el segundo ve *"Ana está usando a Reynauld"* |
| Dos jugadores llenan la última ranura del Sanatorio | Lease por `(edificio, índice)`: el primero la ocupa |
| Dos compras que juntas exceden el oro | Los depósitos lo previenen; si aun así ocurre, `TOWN_REJECT{FONDOS, saldo}` |
| Dos jugadores compran la misma mejora | Es acción global con barrera: se serializa |
| Uno embarca un héroe, otro lo manda a tratamiento | `RESERVE_GRANT` lo marca `RESERVADO`; el lease del tratamiento se deniega |
| Avance de semana con alguien a medias | Barrera: bloqueado hasta quiesciencia total |

**Sincronización de la UI del pueblo: el recorte de alcance de la v1, y hay que explicitarlo.** Cada `Darkest.exe` tiene su propio estado de pueblo en memoria y sus propios widgets ya construidos. Refrescar un widget vivo desde fuera exige conocer el sistema de UI de Plinth a fondo `[INCIERTO → E8]`. La v1 sincroniza **en las transiciones de pantalla**: al entrar en un edificio se aplica el estado autoritativo; al salir se empujan los deltas. El widget se está construyendo de todos modos.

Coste asumido: **no ves el oro de otro bajar en tiempo real dentro de la misma pantalla.** Compensación: **la superposición propia muestra siempre la verdad autoritativa** —oro, divisas, quién tiene qué lease, presencia de cada jugador— actualizada por evento. La UI del juego puede ir con retraso; nuestra capa nunca. Excepción obligatoria: `gold` y las demás divisas **sí** se escriben en memoria antes de cualquier transacción, porque si no el juego descontaría de un número rancio.

**El coste real está en (c), y hay que decirlo sin adornos.** Los mutadores no son cincuenta funciones; son **seis dominios de datos**: cartera, pertenencia al roster, campos del registro de héroe, inventario de baratijas, estado de edificio, y ranura de actividad. Encontrar una ruta de escritura por dominio es **el elemento crítico del proyecto**. Dos rutas, en orden de preferencia: (1) **llamar a la función del juego** que la UI llama —robusto, mantiene invariantes internos, refresca la UI solo, coste de RE con Ghidra anclado en RTTI y en los eventos con nombre—; (2) **escribir memoria + forzar refresco de panel** `[INCIERTO: si un refresco forzado basta o hay caché intermedia → E7]`.

**Plan de contingencia, escrito por adelantado:** si (c) resulta impracticable, degradar a **"pueblo por particiones"** — cada jugador tiene lease exclusivo de un edificio y trabaja dentro; los efectos ajenos se aplican de forma perezosa cuando su UI entra en ese edificio; entre medias, la superposición muestra el estado compartido real. Se pierde ver la mano del otro en tiempo real; **se conserva la simultaneidad**. Es peor UX, pero es simultáneo y no es pasarse la partida. Con esta degradación, la nota global del proyecto sube de 6 a 7,5 y el calendario baja 4–6 meses.

### 3.8 La Pantalla de Expedición

`[DECISIÓN]` No es "la pantalla de reparto": es **una sola pantalla con tres modos**. La v1 implementa dos; el tercero está en el protocolo desde el día uno. Que sea la misma pantalla es lo que hace que vN sea una función nueva y no una reescritura.

- **FORM** — formar expedición: misión, provisiones, héroes del cuartel.
- **ASSIGN** — repartir los héroes del grupo entre los jugadores presentes. *(el requisito de hoy)*
- **JOIN** — "Unirse a X en la mazmorra" / "Ignorar". *(el requisito futuro)*

```
┌─ EXPEDICIÓN ─ Ruinas · Media · Larga ───────────── paridad OK ─┐
│                                                                 │
│  RANURA 1 (frente)   [Reynauld · Cruzado]        ◆ Ana          │
│  RANURA 2            [Dismas · Salteador]        ◆ Ana          │
│  RANURA 3            [Junia · Vestal]            ◆ Beto         │
│  RANURA 4 (fondo)    [Paracelsus · Doctora]      ◇ SIN DUEÑO    │
│                                                                 │
│  Antorcha: Ana          Baratijas reservadas: 6                 │
│  Provisiones: 1.850 oro (en depósito)                           │
│                                                                 │
│  JUGADORES   Ana ●listo   Beto ●listo   Caro ○   Dani ○EN MAZMORRA│
│                                                                 │
│  [Auto-repartir] [Aleatorio] [Ceder ranura] [LISTO] [EMBARCAR]  │
└─────────────────────────────────────────────────────────────────┘
```

Detalles que importan:
- **Las 4 ranuras se muestran por rango, de frente a fondo**, porque en DD1 la posición **es** mecánica. Repartir sin ver el rango es repartir a ciegas.
- Cada tarjeta muestra retrato, clase, nombre, nivel, `current_hp`, `m_Stress`, quirks visibles y baratijas equipadas `[MEDIDO: todos esos campos existen en `persist.roster.json`]`.
- Arrastrar la ficha de color de un jugador sobre una ranura, o clic para ciclar. **Un jugador puede tener 0..4 ranuras** — 0 está permitido a propósito: en vN sus héroes pueden estar en otra expedición.
- Presets: *Reparto equitativo* (4 jugadores → 1/1/1/1; 3 → 2/1/1; 2 → 2/2), *El anfitrión controla todo*, *Manual*.
- **`EMBARCAR` se habilita sólo con**: todos `LISTO` + todas las ranuras con dueño o `SIN DUEÑO` explícito + **insignia de paridad en verde** + `RESERVE_GRANT` de los 4 héroes y sus baratijas + depósitos concedidos para las provisiones. Es el último punto donde se puede abortar barato.
- **El color de jugador viaja a la incursión.** En combate, la superposición marca de quién es el héroe que actúa; cuando no es tuyo, atenúa y dice *"Esperando a Beto"*, y H2 se traga la entrada. v1: panel de esquina con el mapa ranura→dueño. v2: borde de color sobre el retrato `[INCIERTO: requiere las coordenadas de pantalla de los marcos de héroe — o se leen de los objetos de UI (RE) o se aproximan con layout fijo escalado por resolución]`. Colores seguros para daltonismo.
- La asignación **no es un widget local**: `OWNERSHIP_SET` y `READY` son comandos del log del pueblo. Los cuatro ven exactamente el mismo estado porque pasan por el mismo orden total.

**Implementación:** Dear ImGui sobre H1/H2, con paleta oscura. Es honesto decir que un panel de ImGui sobre la dirección de arte de Chris Bourassa desentona: **es andamiaje**. La migración opcional a la UI nativa es tardía y reutiliza `TownUI::Panel::PartySetupDisplay`, `PartyBuilderDisplay`, `EmbarkParty`, `RosterList`, `RosterElement`, `HeroSlot`, y `HeroDragObject`/`HeroDragData` —**arrastrar y soltar héroes ya implementado**— `[MEDIDO: RTTI]`, con coste de RE alto `[INCIERTO → E8]`.

**ImGui no se tira nunca.** Se queda detrás de una tecla como consola de diagnóstico: estado de conexión, cola de mensajes, tripleta RNG en vivo, checksum del turno, historial de divergencias. Se va a usar durante todo el proyecto.

**Guardado del estado GL:** ImGui cambia programa de shader, blending, VAO y texturas; DD1 usa shaders GLSL propios y su propio blending para niebla y viñeteado. Guardar y restaurar explícitamente, y **verificar el frame siguiente al del menú**, que es donde aparece la corrupción típica.

### 3.9 "Unirse a X trayendo tus héroes" — la colisión que hay que resolver hoy

`[MEDIDO — I3]` **El grupo tiene exactamente 4 ranuras.** Está cableado en las máscaras de rango de cada habilidad de cada `.darkest`, en el targeting, en la formación y en el arte. `allow_smaller_party` sugiere que se puede ir con menos; nada sugiere que se pueda ir con más.

**Por tanto: "me uno a tu mazmorra trayendo mis héroes" no es implementable como suma.** Hay que decirlo ahora en vez de descubrirlo en el mes ocho. Lo que sí funciona, en orden de riesgo:

**(A) Traspaso de propiedad — riesgo cero, es el modo de la v1 y el de vN.**
El anfitrión embarca con 4 héroes y deja algunos marcados `SIN DUEÑO` (los conduce él, o la IA). El que se une **reclama** esas ranuras, y la UX que pediste —*"eliges qué héroes llevas"*— se conserva íntegra: eliges de entre los héroes disponibles del grupo. Mecánicamente es una entrada en una tabla del agente + un `OWNERSHIP_SET`. La diferencia semántica —que los héroes tienen que estar ya en el grupo desde el embarque— es real y hay que exponerla en la pantalla de embarque: *"deja ranuras abiertas para que alguien se una"*.

**(B) Sustitución de héroe en frontera — plano DSON, barato de probar, valor alto.**
En un pasillo, fuera de combate: barrera → guardado → el cirujano DSON sustituye el subárbol del héroe X en `persist.raid.json` (`party`, `heroes`) por el héroe Y del roster, con sus baratijas → todos recargan. **Esto sí permitiría "traigo mi héroe a tu mazmorra"**, a cambio de sacar uno. Es exactamente el trasplante de subárbol que el códec ya sabe hacer. `[INCIERTO: si el motor tolera un héroe nuevo en una incursión en curso — buffs acumulados, `stat_database`, `start_heroes_size`, `combat_start_turn_act_out_counts` → E10]`. **Se verifica sin escribir una línea de netcode.**

**(C) Relleno de ranura vacía en vivo — descartado para v1.** Requiere inyectar un actor en el grupo de una incursión corriendo. Caro e incierto. Se puede revisitar si (B) funciona.

**Flujo de la pantalla "unirse / ignorar"** — 100% demonio + superposición, sin hooks nuevos:

```
Caro pulsa "Ir de expedición" → el demonio consulta EXPED_LIST

   ┌──────────────────────────────────────────────┐
   │  Dani está EN MAZMORRA — Cripta, Media       │
   │  Ranuras libres: 2 (Vestal, Doctora)         │
   │                                              │
   │   [ UNIRSE A DANI ]        [ IGNORAR ]       │
   └──────────────────────────────────────────────┘

UNIRSE  → Pantalla de Expedición en modo JOIN, eliges tus ranuras
        → EXPED_JOIN_REQ → GRANT → BLOB_OFFER → cargas → RESUME
IGNORAR → EXPED_IGNORE (se registra; no se vuelve a preguntar por esa sesión)
        → te quedas en el pueblo, con el roster ya menguado por las reservas de Dani
        → más tarde, "Ir de expedición" monta la tuya propia
```

### 3.10 Paridad de DLC y mods

Aquí el activo existente vale más que todo lo demás junto.

**Huella de contenido**, SHA-256 sobre una serialización canónica de:

1. SHA-256 de `Darkest.exe` + `buildid` de `appmanifest_262060.acf` + variante (`_windows` / `_windowsnosteam`).
2. **Banderas de DLC leídas del propio save** `[MEDIDO]`: `has_dlc_445700`, `has_dlc_580100`, `has_dlc_702540`, `has_dlc_735730`, más `presented_dlc` y las carpetas presentes en `dlc\`. Ambos, porque *instalado* ≠ *presentado*. (Instalados aquí: `1117860_arena_mp`, `445700_musketeer`, `4964110_fires_edge`, `580100_crimson_court`, `702540_shieldbreaker`, `735730_color_of_madness`.)
3. **Las dos listas de orden, ORDENADAS** (`persistent_ugcs/applied_ugcs_1_0` y `applied_ugcs_1_0`), con la regla `NameInSave`: `PublishedFileId` para Workshop, `<Title>` **crudo sin recortar** para locales. El caso `烈阳之眸 ` con espacio final ya está cerrado con pruebas.
4. **Hash de contenido por mod**: Merkle sobre `(ruta relativa, SHA-256)` de todo archivo que el juego sabe leer, ordenado por ruta ordinal.
5. **`effective_overlay_hash`** — la pieza más valiosa, y ninguna otra herramienta del mundo puede calcularla: hash del **conjunto resuelto**, es decir, para cada ruta relativa, el SHA-256 del archivo que **realmente gana** dado el orden de carga. Es el único hash que contesta de verdad a *"¿estas dos máquinas simularán igual?"*. Dos máquinas con listas distintas pero overlay efectivo idéntico **deben** poder conectar.
6. Los enteros `version` de cada persist (`raid`=40993, `estate`=34, `game`=2).
7. Informe de carpetas con nombre no ASCII, que el juego ignora en silencio.

**El orden cuenta tanto como la pertenencia.** Mismos mods en distinto orden ⇒ gana otro archivo el conflicto ⇒ **las habilidades del mismo héroe cambian entre máquinas**. Eso no es injusticia de balance: es corrupción del roster compartido y desincronización garantizada.

**Puerta bloqueante en tres momentos**: al unirse, antes de cada embarque, y antes de instalar cualquier blob. Diff legible con remediación de un clic —todas cosas que el gestor ya sabe hacer: *localizar* un mod de Workshop a `mods\` para congelarlo, *copiar el orden* del anfitrión, *desactivar sobrantes*.

**Requisitos operativos obligatorios:**
- **Congelar los mods de Workshop localizándolos** al crear la partida. Sin esto, una actualización automática de Steam **diverge a los jugadores sin que nadie toque nada** — el fallo más desconcertante posible.
- **Steam Cloud desactivado para 262060 en las cuatro máquinas.** Sincroniza el perfil y peleará con cada trasplante; con cuatro cuentas, cada una intenta restaurar su versión. Es la trampa más tonta y la que más horas cuesta diagnosticar. El demonio la **detecta y se niega a arrancar** si la encuentra activa.
- **Perfil reservado**: los clientes juegan en una ranura de perfil dedicada, nunca en la que usan en solitario, con copia de seguridad antes de cada escritura. **Los clientes no poseen estado de campaña**: su perfil es un artefacto gestionado.
- **El DLC del Circus NO hace falta**, porque no usamos su bus. Buena noticia para la distribución.

**Por qué exacta y no aproximada.** Se podría argumentar que los mods puramente cosméticos (arte, audio) son inocuos. Pero **la herramienta no puede demostrar barato que un mod es sólo cosmético**, y en lockstep un mod que cambia una tabla de loot, un efecto o una biblioteca de quirks cambia **el número y el orden de las tiradas**. En v1 no hay excepciones.

**Aviso de higiene, justificado por la evidencia:** marcar los mods que traen `.exe`/`.dll`/`.bat`/`.lnk` (34 archivos en 9 de los 173 mods de Workshop de esta máquina) como *"trae binarios que el juego no ejecuta; no los abras"*. Y contar definiciones de trinket+item sobre el orden activo, avisando al acercarse a 4096: es la causa nº 1 de CTD sin informe en instalaciones grandes como ésta (231 mods locales).

### 3.11 Detección de desincronización: cuatro niveles

| Nivel | Qué compara | Coste | Cuándo |
|---|---|---|---|
| **L0 — Paridad** | EXE + DLC + mods (conjunto, **orden**, contenido, overlay efectivo) | Una vez + en cada frontera | Bloqueante antes de conectar. Elimina de un plumazo la clase de divergencia más común y difícil de diagnosticar |
| **L1 — Tripleta RNG** | `{rules, anon, raid}` = 12 bytes | Nulo | Cada acción. **Casi un detector perfecto**: con un LCG de 32 bits, una tirada de más o de menos cambia el estado de inmediato |
| **L2 — Hash de estado** | Serialización canónica **por posición de rango**, nunca por orden de contenedor ni por puntero | Bajo | Cada acción / cada N commits de pueblo |
| **L3 — Traza de tiradas** | El log nativo del juego | Alto | Sólo al depurar, tras un L1/L2 |

**L2, contenido:** por actor `uid`, `current_hp`, `m_Stress`, `affliction_type_id`, `virtue_type_id`, buffs ordenados por `(id, duración)`, quirks, `stunned`, `visited_deaths_door`, usos de habilidad; global: número de ronda, orden de iniciativa, antorcha, inventario del grupo. Hash de 64 bits (xxHash64 o FNV-1a). Requiere offsets de `Hero`/`Actor` —el mayor trabajo de RE de esta parte, pero es de **sólo lectura** y se construye incrementalmente. **Arrancar con L1 solo es perfectamente jugable.**

**Pista de altísimo valor y coste casi nulo:** entre los argumentos verificados está **`enabledebughashoutput`**. El nombre sugiere exactamente un hash de estado por turno emitido por el propio motor. Si lo es, **L2 completo sale gratis y con la garantía de cubrir campos que nosotros no sabríamos que existen.** `[INCIERTO → E11, y es una tarde]`

**L3 es gratis y ya está en el juego:** activar la traza en todos los clientes, recolectar, y **diffear hasta la primera línea divergente**, que da el sitio exacto. Es literalmente lo que Red Hook hace con sus `SyncLog_*_A.txt` / `_B.txt`.

**Política de reacción: no reconciliar, imponer.** En un cooperativo contra la IA no hay incentivo de trampa. Escalera:

```
Nivel 1  RNG_ONLY       re-sellar la tripleta. Coste: 12 bytes. Invisible.
Nivel 2  SOFT_SNAPSHOT  el anfitrión empuja estado de combate autoritativo.
                        [Requiere serializador de estado de combate: sólo si E11 lo abarata]
Nivel 3  TRASPLANTE     §3.4. 10–30 s de hachazo, pero REAL y construible hoy.
Nivel 4  ABORT          desconexión con exportación de trazas A/B para diff.
```

---

## 4. Plan por fases con hitos verificables

**La Fase 1 no es infraestructura. Es el experimento que puede matar el proyecto.** Y tiene la propiedad rara de responder tres preguntas de golpe sin escribir una línea de C++.

### Fase 0 — Higiene, medio día

- **E0**: escribir `persist.estate.json` con el códec, arrancar el juego, releer `foundLocalTamperedFile` / `foundGlobalTamperedFile`. Si el `TamperingManager` se enciende, hay que saber qué consecuencia tiene **antes** de construir nada encima. *(Expectativa: probablemente sólo bloquea rankings del Circus, pero está sin medir.)*
- Desactivar Steam Cloud para 262060. Localizar todos los mods de Workshop. Crear el perfil reservado.

**Hito:** el códec escribe un save que el juego carga sin encender banderas de manipulación, o sabemos exactamente qué las enciende.

### Fase 1 — LA PRUEBA DEL GEMELO (la hipótesis más arriesgada)

**Hipótesis a falsar:** *dos instancias del juego, con contenido byte a byte idéntico, la misma semilla forzada y la misma mazmorra ya materializada, ejecutando la misma secuencia de acciones de combate, producen la misma secuencia de tiradas de RNG.*

Si esto es falso, **el lockstep de combate muere** y hay que rediseñar hacia combate host-autoritativo, que exige serializar estado de combate y multiplica el coste. Es la pregunta que decide la arquitectura entera, y **no requiere ningún hook**.

**Montaje, sin escribir código:**
1. Jugador A embarca en una mazmorra, entra, guarda, sale al menú.
2. Copiar el perfil completo a la máquina B (esto ya prueba de paso que un perfil viaja).
3. Ambos lanzan con `-randomseed 12345` y cargan la partida en incursión. **La mazmorra es la misma porque viene materializada en `persist.map.json`** — no se regenera, con lo que el `rand_s` del generador de mapas queda fuera de la ecuación.
4. Ambos ejecutan **la misma secuencia de acciones a mano**, anotada previamente: mismo héroe, misma habilidad, mismo objetivo, en el mismo orden.
5. Diff de las líneas `PID: … Name: … Random int range: … Value: … Seed: …` de los dos `app.log`.

**Sub-comprobación gratuita (E1):** antes de nada, verificar que con `-randomseed 12345` las primeras semillas del generador `Rules` son exactamente `207482415, 1790989824, 2035175616, 77048696, 24794531, 109854999`. Si coinciden, el modelo LCG está confirmado de extremo a extremo sin depurador. Si no, **hay consumo de RNG que no estamos viendo**, y eso hay que resolverlo antes que nada.

**Sub-comprobación crítica (E4):** repetir el gemelo con una máquina en otro idioma, o con audio desactivado, o con las opciones de presentación cambiadas. Si diverge, `RaidUI::Screen::RaidDisplay::PerformActOutReaction(prng_minstd&, …)` está filtrando tiradas desde la capa de presentación y **H8 pasa de deseable a obligatorio**.

**Sub-comprobación de hardware (E12):** el mismo gemelo en dos máquinas con CPU de fabricante distinto. Es la comprobación con más consecuencias si sale mal.

**Hitos verificables:**
- Las semillas predichas coinciden. → modelo de RNG confirmado.
- Las dos trazas son idénticas con opciones idénticas. → **el lockstep de combate en campaña es viable**.
- Las dos trazas divergen al cambiar opciones de presentación. → cuantificado el riesgo nº 1 y decidida la respuesta.
- Un perfil copiado carga y continúa. → **el primitivo universal (§3.4) existe**.

**Si la prueba del gemelo falla:** parar, auditar los dos `rand_s` sin explicar (`0x3cfe01`, `0x549aa3`) y `PerformActOutReaction`, y volver a probar. Si sigue fallando tras eso, **rediseñar el combate a host-autoritativo antes de escribir una línea de netcode.** La arquitectura de este documento no cambia; cambia cuánto de ella se puede implementar.

### Fase 2 — Plataforma (semanas 2–5)

Proxy `dbghelp.dll` que abre una consola e imprime "hola" → valida el vector de carga. Luego H1+H2 → ImGui en pantalla. Y **la primera línea de código del proyecto es H11, la guardia del Circus.**

**Hito:** el mod carga, dibuja, captura input, se desactiva solo al entrar al Circus, y el escáner de firmas se auto-testea al arrancar y **nombra la firma que falla** si el exe cambia.

### Fase 3 — Demonio y paridad (semanas 4–10, en paralelo con la 2)

Transporte TCP, handshake, huella de contenido completa con `effective_overlay_hash`, presencia, elección de Guardián, WAL. **Sin juego de por medio: dos procesos hablando y una huella de mods que se compara.** Es software normal en .NET sobre código ya probado.

**Hito:** cuatro demonios en cuatro máquinas se ven, eligen Guardián, comparan contenido y rechazan con un diff legible cuando un mod difiere en orden.

### Fase 4 — El primitivo universal y las reservas (meses 3–4)

H9 (guardado forzado + carga), producción y consumo automatizados del blob de incursión, libro de reservas por `uid`, invariantes I1–I5, Pantalla de Expedición en modos FORM y ASSIGN, `PRESENCE` renderizado.

**Hito:** los cuatro forman un grupo, reparten los héroes, embarcan, y **las cuatro máquinas entran a la misma mazmorra**. Todavía no hay cooperativo: cada uno juega su copia.

### Fase 5 — Propiedad y portería de input (mes 4)

H3/H4 (tripleta RNG), predicado de propiedad anclado en `Combat_StartTurn`, bloqueo de entrada en H2, overlay de "Turno de Beto — Vestal", L0 y L1 activos.

**Hito:** *un jugador juega, tres miran con la UI bloqueada, y las tripletas RNG de los cuatro coinciden turno a turno.* **Ya se siente cooperativo aunque todavía no lo sea.**

### Fase 6 — Espejo de combate (meses 5–8) — aquí el proyecto vive o muere

H6 (captura), H5 (inyección), H7 (monstruos), sellado de RNG por acción, `RAID_BARRIER`, escalera de reparación con trasplante.

**Hito:** cuatro personas juegan una incursión completa, cada una controlando sus héroes, con desincronización detectada y reparada automáticamente. **Es el punto de no retorno y el primer cooperativo real.**

### Fase 7 — Mazmorra fuera de combate (meses 8–10)

Movimiento, puertas, curios, botín, campamento, provisiones, antorcha; testigo de Líder.

**Hito:** una incursión de principio a fin, cooperativa, sin salir del lockstep.

### Fase 8 — Pueblo simultáneo (meses 10–20) — el elemento crítico

H10 (los seis dominios de mutadores), leases, depósitos, replicación de efectos, checkpoints, barrera de semana. Con el plan de contingencia por particiones escrito de antemano.

**Hito:** cuatro personas gestionan el mismo pueblo a la vez, ven los leases del otro, y el avance de semana se serializa correctamente.

### Fase 9 — Multi-expedición (meses +2–3 sobre lo anterior)

Modo JOIN, `EXPED_LIST`, pantalla unirse/ignorar activa, N expediciones. **Barato, porque la Fase 4 lo dejó todo preparado.**

---

## 5. Qué verificar antes de escribir código de verdad

Ordenado por decisividad ÷ coste. **Los seis primeros no requieren escribir netcode. Los cuatro primeros son de una tarde cada uno.**

| # | Pregunta | Experimento concreto | Qué decide |
|---|---|---|---|
| **E0** | ¿Editar un save enciende el `TamperingManager`? | Escribir con el códec, cargar, releer `foundLocalTamperedFile`/`foundGlobalTamperedFile` en `persist.estate.json` | **Puede invalidar el plano DSON entero.** Primero de todos |
| **E1** | ¿`-randomseed` produce la secuencia predicha del LCG? | Lanzar con `-randomseed 12345`, capturar `Random int range … Seed: N`, comparar con `207482415, 1790989824, …` | **Valida el modelo de RNG de extremo a extremo.** Coste cero, sin código |
| **E2** | **La prueba del gemelo** (§Fase 1) | Perfil copiado en incursión + misma semilla + misma secuencia de acciones + diff de trazas | **La hipótesis más arriesgada del proyecto** |
| **E3** | ¿Se puede trasplantar una incursión en curso a otra máquina? | Sub-producto de E2: ¿carga y continúa? | **Decide si el primitivo universal existe.** Si falla, la arquitectura cambia de raíz |
| **E4** | ¿La capa de presentación consume el RNG de reglas? | Repetir E2 con audio/barks desactivados o idioma distinto | Si divergen, **H8 pasa de deseable a obligatorio**. Es el riesgo técnico nº 1 |
| **E5** | ¿`roster.status` + `building_name` aceptan un valor desconocido? | Escribir `building_name="expedition"` con el códec y cargar | Decide si "EN MAZMORRA" usa el mecanismo nativo o hay que mutilar el roster |
| **E6** | ¿Son alcanzables `CombatActionProcessor::ReceiveData` y `GetNetworkAISelectSkill` fuera del modo arena? ¿Su espacio de índices asume el bando enemigo? | Breakpoint en x64dbg durante una partida de arena; traza inversa desde la vtable de `RaidUI` hasta el confirm de habilidad | **El cuello de botella de la Fase 6.** Afecta al esfuerzo, no a la viabilidad: el camino de reserva (sintetizar entrada de UI) siempre existe |
| **E7** | ¿Se puede escribir el oro en memoria y verlo en el panel? ¿Basta un refresco forzado o hay caché? | ReClass.NET sobre el proceso vivo, cambiar el oro, cambiar de pantalla | Decide si (c) de §3.7 usa llamada a función o escritura directa — **el coste del elemento crítico del proyecto** |
| **E8** | ¿Se puede instanciar `PartySetupDisplay` desde código externo? | Ghidra sobre el constructor + explorar `panels/`, `fe_flow/`, `scripts/layout/` | Sólo afecta al acabado visual. **Bajo** |
| **E9** | `allow_smaller_party`: ¿deja correr una incursión con menos de 4? | Lanzar con el flag y embarcar con 2 | Decide si "dejar ranuras abiertas" puede significar literalmente ir con menos |
| **E10** | ¿Se puede sustituir un héroe dentro de una incursión guardada? | Editar `persist.raid.json` (`party`, `heroes`, `stat_database`, `start_heroes_size`) con el códec y cargar | Abre "traigo mi héroe a tu mazmorra" (§3.9-B) sin tocar el motor |
| **E11** | ¿Qué hace `enabledebughashoutput`? | Lanzar con la bandera y leer `app.log` | **Si emite un hash de estado por turno, L2 sale gratis.** Mejor relación coste/valor de la lista |
| **E12** | ¿Hay dispatch SSE/AVX por CPUID que altere floats entre CPUs distintas? | E2 en dos máquinas con CPU de fabricante distinto | **Bloqueante duro si falla.** Barato de comprobar |
| **E13** | Los dos `rand_s` sin explicar (`0x3cfe01`, `0x549aa3`) | Desensamblado dirigido + breakpoint: quién llama y qué se hace con el valor | Puntos de entropía no controlados = desincronizaciones inexplicables |
| **E14** | ¿Escribe `-textsave` los saves en JSON plano? | Lanzar con la bandera y mirar | Si sí, toda la capa de blobs se vuelve diffable por humanos y el riesgo de exactitud binaria desaparece. **Premio grande, coste nulo** |
| **E15** | Semántica de `-nosave` / `-norestore` / `-forcesave` | Ejecutar y observar qué se escribe y cuándo | Determina la ventana segura para empujar perfiles |
| **E16** | Dos instancias en una máquina | Hook de `CreateMutexW` + `-profile` distintos | **Prerrequisito de todo el desarrollo posterior** |
| **E17** | Estado VAC del appid 262060 | `steamdb.info/app/262060/` desde un navegador (la consulta automatizada dio 403) | Bajo en la práctica —la guardia del Circus lo hace irrelevante— pero verifícalo si el mod se hace público |

**Orden recomendado: E0 → E1 → E2/E3/E4 → E16 → E11 → E6 → E7.** Dos semanas. Al final de ellas sabrás si estás construyendo un proyecto de seis meses o uno de dos años, **antes de haber escrito una línea de netcode**.

---

## 6. Riesgos, y qué NO se debe prometer

### 6.1 Los riesgos técnicos, ordenados

| # | Riesgo | Estado | Mitigación |
|---|---|---|---|
| **R1** | **`PerformActOutReaction` consume el RNG de reglas desde la capa de presentación.** Si una reacción o bark se omite en un cliente por opciones, idioma, audio o timing, ese cliente consume una tirada que el otro no, y las secuencias divergen para siempre | `[MEDIDO que la función recibe `prng_minstd&`; INCIERTO si diverge en la práctica]`. **Es el riesgo técnico nº 1** | (a) H8: sustituir el generador por un PRNG cosmético privado — pero **[INCIERTO]** si los act-outs aplican efectos reales (estrés), en cuyo caso redirigir cambia el juego; (b) perfil de opciones idéntico obligatorio en los cuatro clientes. **Verificar con E4 antes de elegir.** El sellado por acción impide que la deriva se acumule |
| **R2** | **Los seis dominios de mutadores de pueblo no tienen precedente y son el 60% del calendario** | Sin mapear | Plan de contingencia escrito: pueblo por particiones (§3.7). Verificar E7 pronto |
| **R3** | **La inyección de acción de combate (E6) puede no ser alcanzable fuera de la arena** | `[INCIERTO]` | Camino de reserva: sintetizar la entrada de UI. Más caro, no imposible |
| **R4** | **Divergencia de coma flotante entre CPUs distintas** | `[INCIERTO]` — no se hallaron cadenas de dispatch CPUID, pero es evidencia débil (son símbolos de datos) | E12, barato. **Si falla, el proyecto entero cambia** |
| **R5** | **Los dos `rand_s` sin auditar** | `[MEDIDO que existen; sin explicar]` | E13 antes de dar por buena la sincronía |
| **R6** | **El exe sigue recibiendo parches** (reescrito en agosto de 2026) | `[MEDIDO]` | Auto-test de firmas con exactamente-una-coincidencia; el mod se desactiva nombrando la firma que falló. Todos los offsets de campo en un único archivo |
| **R7** | **Deriva de contenido en caliente** (Steam actualiza un mod a mitad de campaña) | Real y silenciosa | Congelar localizando; rehashear en cada frontera |
| **R8** | **Steam Cloud** pelea con las escrituras de perfil | Real | El demonio se niega a arrancar si está activo |
| **R9** | **Falsos positivos de antivirus** | **Alta probabilidad; es el problema práctico más frecuente** | No usar `CreateRemoteThread` reduce mucho la superficie. Firmar la DLL si es posible. **Reservar tiempo real para esto** |
| **R10** | **Un solo mantenedor, sin comunidad, sin hombros de gigante** | Cierto | **Es el factor de mortalidad número uno en proyectos de esta clase.** Skyrim Together sobrevive porque tiene código abierto y contribuyentes |
| **R11** | **Riesgo legal** si el proyecto se hace público | Bajo pero real | Red Hook tiene historial abierto con el Workshop, pero un mod que reimplementa multijugador es otra categoría. **Escribirles antes es más barato que un DMCA después.** Y no basar nada en `Darkest-Dungeon-Unity`, que contiene contenido con copyright |

### 6.2 La regla de seguridad no negociable

**El mod detecta el Butcher's Circus y se auto-desactiva por completo.** `TownUI::Panel::MatchmakingDisplay`, `#Status_InCircus`, `#Status_InMatch`. Es la **primera línea de código del proyecto**, no la última.

Justificación: el `TamperingManager` y `ReportSuspiciousMatch` existen y reportan a PlayFab `[MEDIDO]`, y el único riesgo material de cuenta en todo el proyecto está ahí. Veinte líneas lo eliminan. Es el mismo patrón de aislamiento total que usa Seamless Co-op al exigir EAC desactivado: **no tocar la infraestructura en línea oficial, jamás.**

Riesgo residual por escenario: mod de campaña sin tocar el Circus → **prácticamente nulo** (juego sin VAC confirmado por evidencia indirecta fuerte, sin anti-cheat de kernel, con Workshop oficial). Mod cargado y entrar al Circus → **real y evitable**: sanciones de matchmaking, no baneo de Steam.

### 6.3 Lo que NO se debe prometer

1. **No se puede meter un quinto héroe en el grupo.** El "unirse trayendo tus héroes" es traspaso de propiedad de ranuras existentes (§3.9-A), o sustitución vía DSON en una frontera si E10 sale bien (§3.9-B). No es suma. Decirlo en la primera pantalla del producto.
2. **No se puede tocar el pueblo simultáneamente sin enganchar el binario.** Los archivos sólo hablan en las fronteras de reposo. Cualquier plan basado sólo en saves es un relevo, no un cooperativo simultáneo.
3. **La v1 no ve el oro del otro bajar en tiempo real dentro de la misma pantalla del pueblo.** Lo ve en la superposición, que sí es autoritativa y en vivo. La UI nativa se sincroniza en las transiciones de pantalla.
4. **La v1 no tiene migración de Guardián automática y transparente.** Está diseñada (WAL replicado, elección por término), pero implementarla y probarla es trabajo aparte. Si el Guardián cae, la sesión termina con todos en un estado consistente.
5. **No se puede prometer determinismo perfecto.** Se puede prometer **divergencia barata de detectar y barata de reparar**: 12 bytes por acción para detectar, una pantalla de carga para reparar. Esa es la promesa honesta, y es lo que convierte el proyecto de "tiene que ser perfecto" a "tiene que ser mayormente correcto".
6. **No se puede prometer compatibilidad con listas de mods distintas.** La paridad exacta es un impuesto de UX permanente en una instalación de 404 mods, y hay que presentarlo como funcionalidad ("todos jugamos exactamente el mismo juego"), no esconderlo.
7. **No se puede prometer que sobreviva a un parche de Red Hook sin trabajo.** Cada actualización exige recalibrar firmas. El coste es recurrente e indefinido.

---

## 7. Veredicto de viabilidad, desglosado

Un número solo miente. Por subsistema:

| Subsistema | Nota | Justificación |
|---|---|---|
| Demonio, transporte, libro de reservas, presencia, pantalla unirse/ignorar | **9** | Software de aplicación normal sobre un códec probado byte a byte y una identidad de héroe (`uid`) que existe de verdad. Cero riesgo de motor |
| Paridad de contenido y arranque | **8,5** | El activo ya existe y está probado. `has_dlc_*` y las dos listas están medidos. `effective_overlay_hash` es una capacidad única |
| Vector de carga + overlay + captura de input | **9** | Resolución por nombre de IAT → **inmune a parches**. SDL2+OpenGL confirmado |
| Trasplante de incursión (5 usos) | **8** | Los datos están medidos y son completos. El riesgo es E0 y E3, verificables esta semana |
| Pantalla de Expedición + reparto de héroes | **8** | Trabajo conocido; el acabado nativo es opcional |
| Propiedad de héroes + portería de input | **8** | No toca la máquina de turnos. El juego regala "un actor a la vez" |
| Control de RNG (leer/sellar) | **8,5** | Park–Miller, `uint32`, direcciones conocidas, generador pasado por referencia. **Regalo arquitectónico** |
| **Lockstep de combate a cuatro** | **6,5** | A favor: el motor ya lo hace 1v1, sin presión de latencia, `CombatActionProcessor` es un aplicador que ya existe y cuya puerta anticheat está en el manager, no en él. En contra: E6 sin resolver y R1 es un campo de minas real |
| Mazmorra fuera de combate | **6** | Muchos más tipos de comando, más sitios de RNG, ningún aplicador preexistente que reutilizar |
| **Pueblo simultáneo a cuatro** | **4,5** | **El elemento crítico.** Seis dominios de mutadores sin precedente público, y es el único requisito que no admite degradación a "por turnos" |
| Multi-expedición (vN) | **5,5** | Arquitectónicamente resuelto por la coincidencia con las fronteras de carga y por el libro de reservas. Su coste está dominado por el pueblo en vivo, no por la multi-expedición |
| Traer héroes propios a una mazmorra ajena | **2** como suma / **5** como sustitución | I3 es duro. La sustitución vía DSON (E10) es la única puerta, y está por verificar |

### **Veredicto global: 6 / 10.**

**Lo que sube la nota, y es mucho más de lo habitual en proyectos de esta clase:**

- **Es por turnos.** Desaparece la mitad cara del netcode: sin predicción, sin rollback, sin interpolación, sin compensación de latencia. 200 ms de ping es irrelevante en un juego donde piensas diez segundos cada acción.
- **El RNG es un LCG de 32 bits pasado por referencia** a toda la cadena de resolución. Convierte "esperar que coincida" en "forzar que coincida", con detector casi perfecto por 12 bytes. La mayoría de estos proyectos tuvo que construir esa propiedad desde cero; aquí viene de fábrica.
- **El mundo está materializado, no generado.** Elimina la capa de RNG más difícil y convierte cinco problemas en un único primitivo de copia de archivos.
- **RTTI intacto, CFG desactivado, sin packer, sin DRM, sin anti-cheat de kernel, `unordered_map` ausente, simulación monohilo.** Enganchar este binario es fácil para los estándares de 2026.
- **La frontera pueblo/mazmorra coincide tres veces.** El motor te regala la línea de corte.
- **Los mods son 100% declarativos** → la paridad resuelve el determinismo bajo mods, que en cualquier otro juego sería el asesino del proyecto.
- **Ya posees medio proyecto**: códec DSON verificado 19/19 byte a byte con trasplante de subárboles crudos, censo de mods con hashes, motor de conflictos, control de las dos listas de orden, regla `NameInSave` con casos límite cerrados.
- **El motor contiene una implementación de referencia**: bus multicast, costuras de "héroe controlado por red", aplicador de acciones de combate, decisión de IA por red, lockstep con semilla compartida y detección de desincronización con telemetría.

**Lo que la baja, sin adornos:**

- **Nadie lo ha hecho jamás.** Cero precedentes, cero comunidad, cero hombros de gigante.
- **12,9 MB de `.text`, sin PDB, sin fuente.** Cada mutación de estado que haya que replicar hay que encontrarla a mano.
- **El pueblo simultáneo no tiene atajo**, y es el único requisito declarado innegociable en su forma más cara.
- **El determinismo de la campaña está sin demostrar.** La arena es un sandbox deliberadamente cerrado —héroes prefabricados, sin baratijas de campaña, sin curios, sin campamento, sin quirks— y aun así a Red Hook le costó meses domar los desyncs. R1 es exactamente la clase de detalle que hunde un lockstep.
- **Un solo mantenedor y un ejecutable que sigue moviéndose.**

**Estimación temporal honesta** para un desarrollador competente en C++ que además tenga que aprender ingeniería inversa:

- **2 semanas** hasta responder E0–E4: el punto en el que sabes si estás construyendo un proyecto de seis meses o uno de dos años.
- **3–6 meses** hasta el hito de la Fase 6: cuatro personas jugando una incursión cooperativa real, con el pueblo en manos del Guardián mientras los demás miran.
- **12–24 meses** hasta el objetivo completo con pueblo simultáneo. La mitad baja si E6 sale bien; la alta si el pueblo se resiste. **Con la degradación a pueblo por particiones, réstale 4–6 meses y sube la nota global a 7,5.**

**El consejo que más va a servir:** la arquitectura que elijas en la primera semana decide si el proyecto sobrevive al año dos. El impulso natural será *"encuentro el puntero al héroe con Cheat Engine y sincronizo sus bytes por un socket"*. Eso funciona en la demo y se derrumba en cuanto llegan las aflicciones, los quirks, las enfermedades, los curios y las baratijas. El principio rector de §3.0, la separación de autoridad de §3.1 y las cinco reglas de §3.2 son exactamente lo que impide esa deriva.

Y el recorte de alcance que **no** cuesta nada tirar después: **empieza por "cuatro jugadores se reparten los cuatro héroes de una incursión, el pueblo lo lleva el Guardián"**. Es demostrable en meses, y el pueblo simultáneo (Fase 8) es **aditivo sobre el mismo log de comandos**, no una reescritura. Empieza por ahí y el proyecto sobrevive.

---

## Rutas relevantes (verificadas en esta máquina)

**Objetivo y datos del juego**
- `D:\SteamLibrary\steamapps\common\DarkestDungeon\_windows\win64\Darkest.exe` — binario objetivo, `ImageBase 0x140000000`
- `D:\SteamLibrary\steamapps\common\DarkestDungeon\_windows\win64\dbghelp.dll` — destino del proxy (**archivo nuevo, no sustitución**)
- `D:\SteamLibrary\steamapps\common\DarkestDungeon\app.log` — trazas de RNG y registro de handlers
- `D:\SteamLibrary\steamapps\appmanifest_262060.acf` — `buildid` para la huella de paridad
- `C:\Program Files (x86)\Steam\userdata\<cuenta de Steam>\262060\remote\profile_0\` — **saves vivos** (`Documents\Darkest\profile_*` está vacío)

**Activo reutilizable**
- `%USERPROFILE%\Desktop\TRABAJOS GENERATIVOS\Juegos\Darkest Dungeon\Gestor de Mods DD1\src\DDModManager.Core\Dson\DsonFile.cs`
- `%USERPROFILE%\Desktop\TRABAJOS GENERATIVOS\Juegos\Darkest Dungeon\Gestor de Mods DD1\src\DDModManager.Core\Dson\DsonNode.cs`
- `%USERPROFILE%\Desktop\TRABAJOS GENERATIVOS\Juegos\Darkest Dungeon\Gestor de Mods DD1\src\DDModManager.Core\Dson\DsonHash.cs`
- `%USERPROFILE%\Desktop\TRABAJOS GENERATIVOS\Juegos\Darkest Dungeon\Gestor de Mods DD1\src\DDModManager.Core\LoadOrder\LoadOrderService.cs`
- `%USERPROFILE%\Desktop\TRABAJOS GENERATIVOS\Juegos\Darkest Dungeon\Gestor de Mods DD1\src\DDModManager.Core\Scanning\ProjectXmlParser.cs`
- `%USERPROFILE%\Desktop\TRABAJOS GENERATIVOS\Juegos\Darkest Dungeon\Gestor de Mods DD1\docs\INVESTIGACION.md`

**Proyecto y trabajo de análisis**
- `%USERPROFILE%\Desktop\TRABAJOS GENERATIVOS\Juegos\Darkest Dungeon\Cooperativo DD1\` — raíz del proyecto
- `%USERPROFILE%\Desktop\TRABAJOS GENERATIVOS\Juegos\Darkest Dungeon\Cooperativo DD1\HALLAZGOS.md` — **contiene errores corregidos en §2.2 y §2.3 de este documento**: `rng_seed` sí existe en `persist.progression.json` y `persist.town_event.json`; la búsqueda anterior se hizo en `Documents\Darkest\profile_*`, que está vacío
- `%USERPROFILE%\AppData\Local\Temp\claude\C--Users-<usuario>-Desktop-TRABAJOS-GENERATIVOS\2cd6e3b3-6bc9-4b14-8925-198d7485474a\scratchpad\` — scripts de análisis (`ddbin\q_*.py`, `pe.py`, `extract.py`), cadenas extraídas (`dd_strings.txt`, 74.548 entradas)