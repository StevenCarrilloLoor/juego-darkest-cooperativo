# Arquitectura — Cooperativo de campaña DD1: modelo de sesiones

Todo lo marcado **[MEDIDO]** sale del binario o de los saves reales de esta máquina. Todo lo marcado **[INCIERTO]** lleva pegado cómo verificarlo. No hay ninguna capacidad del juego afirmada sin respaldo.

---

## 0. Hallazgos nuevos, medidos hoy, que cambian el diseño

Antes de la arquitectura: extraje los nombres de campo de los persist reales en `C:\Program Files (x86)\Steam\userdata\<cuenta de Steam>\262060\remote\profile_0\`. Cuatro cosas que el dossier no tenía y que resuelven problemas centrales:

**1. Existe identidad estable de héroe, nativa del motor. [MEDIDO]**
`persist.roster.json` tiene en la raíz `nextGuid`, y cada héroe lleva un campo `uid`. Las referencias cruzadas usan GUID en todas partes: `last_party_guids`, `controlling_actor_guid`, `source_guid`, `guarded_guid`, `boss_last_blow_hero_guid` (este último en `persist.raid.json`). **El libro de reservas se indexa por `uid`, no por ranura ni por nombre.** Esto elimina de raíz el problema de identidad que hacía frágil todo el modelo de fondo común (los nombres de héroe se repiten; las ranuras se renumeran).

**2. El motor YA tiene el estado "este héroe no está disponible, está en X, durante N". [MEDIDO]**
Campos por héroe en el roster: `roster.status`, `roster.building_name`, `roster.missing_duration`, `roster.missing_from`, `roster.timestamp`, `roster.before_on_start_town_visit_status`. Es la mecánica de "héroe encerrado en el Abadía/Taberna". **Es exactamente la forma que necesita "EN MAZMORRA".** Un héroe reservado por una expedición puede marcarse con este estado nativo en la copia de pueblo de los demás, en vez de borrarlo del roster (que es lo que corrompe). [INCIERTO] si el motor tolera un `building_name` desconocido; se verifica en una tarde escribiendo `building_name="expedition"` con el códec DSON y cargando.

**3. La cartera es multi-divisa y los mods añaden divisas. [MEDIDO]**
`persist.estate.json` → `wallet` con `type`/`amount`: `gold, bust, portrait, deed, crest, shard, memory, blueprint` **más** `AW_SQ, AW_SQF, kindness_milk, koban` (divisas de mods instalados). El modelo de depósito en garantía de moneda compartida tiene que ser genérico sobre tipos de divisa, no cablear "oro".

**4. El `TamperingManager` escribe su veredicto DENTRO del save. [MEDIDO]**
`persist.estate.json` contiene `tampering`, `tampering_manager`, `foundLocalTamperedFile`, `foundGlobalTamperedFile`, y `was_endless_wave_highscore_tampered`. Cualquier herramienta que reescriba saves opera bajo un detector que persiste su resultado. [INCIERTO] si un save editado por el códec dispara esas banderas y qué consecuencia tiene. **Es el experimento nº 0**, coste: una tarde.

Adicional: `persist.progression.json` guarda `has_dlc_445700`, `has_dlc_580100`, `has_dlc_702540`, `has_dlc_735730` → la paridad de DLC se lee del propio save, sin inspeccionar carpetas. Y `persist.raid.json` tiene en la raíz `raid_instance`, `party`, `heroes`, `start_heroes_size`, `inventory`, `camp`, `inbattle`, `loot`, `stat_database` — la incursión completa, sin ninguna semilla, confirmando el dossier.

---

## 1. Las cinco decisiones que sostienen la arquitectura

**D1 — Hay dos planos, y el trabajo consiste en empujar todo lo posible al plano barato.**
*Plano DSON* (archivos de partida, ya resuelto byte a byte): funciona **sólo en fronteras de reposo** — juego en menú, o transición pueblo↔incursión, o guardado forzado. *Plano enganchado* (DLL inyectada): lo único que puede tocar el juego **en vivo**. Todo lo que se pueda mover al plano DSON es coste que no se paga y fragilidad que no se hereda.

**D2 — El trasplante de incursión es el primitivo universal.**
Como el mapa y la incursión están materializados y sin semilla [MEDIDO], "coger el estado de una mazmorra y ponerlo en otra máquina" es copiar archivos. Ese único mecanismo resuelve **cinco** problemas distintos: arrancar la expedición en las 4 máquinas, unirse a una ya empezada, recuperarse de una desincronización, migrar el anfitrión cuando se cae, y ejecutar el avance de semana. Construirlo una vez y bien es la mejor inversión del proyecto.

**D3 — La incursión es lockstep con red de seguridad; el pueblo NO es lockstep.**
En la incursión, las 4 máquinas simulan; sólo viajan acciones. Justificación: el juego ya lo hace (Butcher's Circus, 4 héroes, dos máquinas, comparación de resultados) [MEDIDO], el estado del RNG es un `uint32` (`prng_minstd`, Park–Miller) [MEDIDO] así que el detector de divergencia cuesta 12 bytes por acción, y si falla, el trasplante lo repara. En el pueblo se hace lo contrario: **un solo ejecutor, y se replica el EFECTO, no la intención.** Nadie recalcula un dado en el pueblo. Esto elimina por construcción toda una clase de desincronización.

**D4 — El servicio de estado compartido es un proceso APARTE, uno por máquina, con rol de Guardián electo.**
No dentro del juego. Razones duras: cada trasplante implica recargar el juego (el estado no puede vivir en algo que se reinicia); la presencia "EN MAZMORRA" debe verla alguien que ni siquiera tiene el juego abierto; el códec DSON, el escáner de mods y el servicio de orden de carga ya existen en C# y son código de proceso, no de motor; y mantener la DLL inyectada pequeña y tonta reduce lo que se rompe con cada parche de Steam y la superficie de falsos positivos de antivirus.

**D5 — Transporte propio. No se reutiliza el bus interno del juego.**
El bus `Network::MultiplayerAPI` es genérico en mecánica, pero: sólo tiene 7 IDs de mensaje (`cmp rax,7` en add/remove, `mov esi,7` en el helper de crecimiento) [MEDIDO]; los IDs 0, 2 y 4 exigen `MessageMetadata` no nulo o te rechaza con *"Game state altering message received from non-anticheat protected source. Reporting match as suspicious."* [MEDIDO]; cualquier fallo de parseo llama a `ReportSuspiciousMatch` **contra PlayFab** [MEDIDO]; y todo está tras el DLC del Circus. Reutilizarlo arrastra PlayFab, el reportador anticheat y las estadísticas de arena (`.networkinfo.darkest`) a un cooperativo de campaña. **El transporte no es el problema difícil de este proyecto — regalar el control del canal para ahorrarlo es un mal trato.** Se usa ENet propio dentro del demonio, sobre la VPN.

> Consecuencia agradable de D5: el techo de 7 IDs de mensaje deja de aplicar. Nuestro protocolo tiene los mensajes que necesite.

---

## 2. Modelo de dominio

```
Coven (la partida compartida)
├── EstadoPueblo            ← autoritativo, único, versionado por townSeq
│   ├── cartera (multi-divisa)
│   ├── edificios + ranuras de actividad
│   ├── mejoras / misiones / eventos / semana
│   └── inventario de baratijas
├── Roster                  ← FONDO COMÚN. Cada héroe: uid → estado
│   EN_PUEBLO | RESERVADO(lease) | EN_EXPEDICION(sesión) | LIQUIDANDO | MUERTO
├── Expedición[0..N]        ← sesiones independientes
│   ├── sessionId, anfitrión, misión, mazmorra
│   ├── 4 ranuras de grupo: (heroUid | VACÍA) × (ownerId | SIN_DUEÑO)
│   ├── registro de comandos lockstep (seq monótono)
│   └── blob de incursión canónico (map + raid + subárbol de roster + game flags)
└── Jugadores[1..4]         ← presencia: MENU | PUEBLO | REPARTIENDO | EMBARCANDO | EN_MAZMORRA | CAÍDO
```

Reglas invariantes, comprobables en cada instantánea:

- **I1 — Unicidad.** Cada `heroUid` aparece exactamente una vez en la unión de pueblo + todas las expediciones. Violarla es la corrupción que duplica héroes; es la peor de todas y hay que comprobarla en cada `ROSTER_SNAPSHOT`.
- **I2 — Las baratijas viajan con el héroe.** Un héroe reservado reserva también los `uid` de sus baratijas equipadas, que salen del fondo común de `persist.estate.json`. Sin esto, dos jugadores equipan el mismo Anillo del Mártir.
- **I3 — El grupo es exactamente 4 ranuras.** No 5, no 8. Cableado en el motor (máscaras de rango de las habilidades, formación, targeting). `allow_smaller_party` permite menos [MEDIDO, flag existe; comportamiento INCIERTO], nada permite más.
- **I4 — La liquidación es un comando de pueblo.** Cuando una expedición vuelve, su resultado entra por el mismo registro ordenado que cualquier compra. Así el mismo héroe no puede ser tocado a la vez por una liquidación y por la Abadía.

---

## 3. Componentes y responsabilidades

### 3.1 `ddcoop-daemon` — un proceso .NET por máquina

Reutiliza directamente `DDModManager.Core` (códec DSON, `LoadOrderService`, `NameInSave`, escáner + motor de conflictos).

| Módulo | Responsabilidad |
|---|---|
| **Transporte** | ENet sobre la VPN, puerto propio (p.ej. 34333 — **no 33333**, que es el del ENet del juego). Canal fiable-ordenado para control, canal a granel para blobs troceados. |
| **Registro de sesiones** | Alta/baja de expediciones, quién está en cuál, presencia. |
| **Libro de reservas** | Diario append-only (SQLite o WAL propio) de leases de héroe/baratija. Replicado en los 4 demonios. |
| **Almacén de blobs** | Blobs de incursión y checkpoints de pueblo, direccionados por SHA-256, troceados y reanudables. |
| **Guardia de paridad** | Huella de contenido; bloquea la conexión y cada embarque. |
| **Quiesciencia de disco** | Vigila el directorio del perfil, espera a que el guardado asíncrono termine, valida round-trip DSON antes de publicar cualquier blob. |
| **Cirujano DSON** | Trasplantes: incursión, subárbol de héroe, baratijas, banderas de `persist.game`. |
| **IPC local** | Named pipe `\\.\pipe\ddcoop` hacia la DLL agente. |

**Rol de Guardián (Warden).** Uno de los demonios lo ostenta, elegido por término (estilo Raft simplificado: id más bajo vivo gana, término monótono). Responsabilidades exclusivas: asignar `townSeq` (orden total del pueblo), conceder leases y depósitos de moneda, arbitrar el registro de reservas. **Debe poder ejecutarse sin juego** (Guardián sin cabeza en una quinta máquina o en la del que se levantó a por café) — eso es lo que hace posible el futuro de varias expediciones conviviendo con un pueblo que sigue vivo.

**Rol de Simulador de Pueblo.** Exactamente una instancia de juego, en cualquier momento, es la que ejecuta de verdad los efectos con dado (avance de semana, refresco de la diligencia, evento de pueblo). Puede coincidir o no con el Guardián.

### 3.2 `ddcoop-agent.dll` — la DLL inyectada, deliberadamente tonta

Se carga como **proxy `dbghelp.dll`** en `_windows\win64\`. Justificación [MEDIDO]: `dbghelp` **no** está en `KnownDLLs` de este equipo, **no** existe en la carpeta del juego (se resuelve desde System32), y `Darkest.exe` importa de ella **una sola función** (`MiniDumpWriteDump`). Es decir: colocar la nuestra es **añadir un archivo nuevo, no sustituir uno de Steam** — "Verificar integridad" no lo revierte y los parches no lo pisan. Proxiar `SDL2.dll` o `fmod.dll` funciona técnicamente pero Steam los restaura, y SDL2 exporta 548 símbolos que habría que reenviar.

Responsabilidades, y **sólo** estas:
1. Superponer la interfaz (ImGui) y capturar/filtrar entrada.
2. Leer y escribir el estado del RNG.
3. Capturar la acción de combate local y aplicar la remota.
4. Provocar guardado forzado y carga de perfil.
5. Observar mutaciones del pueblo (vía `EventManager`) y aplicar mutaciones remotas.
6. Puertas de seguridad (auto-desactivación en el Circus).
7. Hablar por el pipe con el demonio. **Cero red propia.**

### 3.3 Reparto de autoridad

```
Guardián  → orden total del pueblo, leases, depósitos, libro de reservas
Simul.Pueblo → ejecuta los efectos con dado del pueblo, produce checkpoints
Anfitrión de expedición (uno por sesión) → ordena los comandos de la incursión,
              decide los turnos de monstruo, produce el blob canónico
Cliente de expedición → simula, envía las acciones de SUS héroes, publica hash
```

Los tres roles son independientes y migrables por separado. Esa separación es la que hace que "varias expediciones a la vez con un pueblo compartido" sea el caso general y "los cuatro juntos en una mazmorra" un caso particular con N=1.

---

## 4. El primitivo universal: el trasplante de incursión

**Blob de incursión** = `persist.map.json` + `persist.raid.json` + el subárbol de los héroes participantes de `persist.roster.json` + las baratijas referenciadas de `persist.estate.json` + las banderas `inraid`/`raiddungeon`/`raid_save` de `persist.game.json`, todo con su `version` [MEDIDO: todos esos campos existen].

Se produce así: barrera → todos pausan → el productor fuerza guardado → el demonio espera quiesciencia de disco → lee, valida round-trip, empaqueta, hashea → publica. Se consume así: los demás escriben el blob en su perfil, el agente dispara la carga, todos confirman `READY`, se reanuda.

**Los cinco usos del mismo mecanismo:**

| Uso | Cuándo |
|---|---|
| **Arranque** | El anfitrión embarca (el juego materializa el mapa al embarcar [MEDIDO]) y difunde. Los otros 3 cargan. La pantalla de carga ya existe: es gratis. |
| **Alta en curso** | Alguien se une a una expedición empezada. Sólo carga él; los demás esperan en barrera. |
| **Resincronización** | El detector de divergencia salta. El anfitrión difunde; todos recargan. ~10–20 s de coste, y la partida no muere. |
| **Migración de anfitrión** | El anfitrión se cae. El cliente con mayor `seq` aplicado se promueve, produce blob, los demás recargan. |
| **Avance de semana** | El momento con más dados del pueblo se convierte en un trasplante de checkpoint, en vez de intentar sincronizar RNG de pueblo. |

Que **el generador de mapas se siembre con `rand_s` y no con `-randomseed`** [MEDIDO, RVA 0x5e3134] deja de importar: no reproducimos el mapa, lo copiamos.

---

## 5. Qué se logra con saves y qué exige enganchar — explícito

| Capacidad | Plano | Nota |
|---|---|---|
| Clonar la campaña a 4 máquinas | **DSON** | hoy |
| Blob de incursión: producir, transportar, instalar | **DSON** | hoy; falta disparar guardado/carga (hook) |
| Trasplantar un héroe entre partidas (uid + baratijas) | **DSON** | hoy; `uid` medido |
| Marcar un héroe como no disponible en la copia de pueblo ajena | **DSON** | usando `roster.status`/`building_name` [INCIERTO: valor desconocido] |
| Liquidación de expedición (deltas de 4 héroes + botín) | **DSON** | en frontera de reposo |
| Checkpoint de pueblo / avance de semana | **DSON** | |
| Comparar paridad de DLC y mods | **DSON** | `has_dlc_*`, `applied_ugcs_1_0` medidos |
| Presencia, libro de reservas, pantalla "unirse/ignorar" | **Ninguno** | vive en el demonio + superposición |
| **Disparar guardado y carga de perfil** | **HOOK** | mínimo indispensable |
| **Superposición y bloqueo de entrada** | **HOOK** | |
| **Sembrar y leer el RNG** | **HOOK** | direcciones fijas conocidas |
| **Transmitir acciones de combate turno a turno** | **HOOK** | |
| **Pueblo simultáneo (4 personas sobre el mismo oro, a la vez)** | **HOOK** | **el coste real del proyecto** |
| **Cambiar de dueño un héroe en mitad de la incursión** | **HOOK** | trivial: es sólo la tabla del agente |
| **Meter un 5º héroe en un grupo** | **imposible** | I3; el motor cablea 4 ranuras |

Una frase honesta que conviene tener escrita en el README: **no existe forma de que cuatro personas manipulen simultáneamente el mismo pueblo sin enganchar el binario.** Los archivos sólo hablan en las fronteras.

---

## 6. Dónde exactamente se engancha, y por qué ahí

RVAs de referencia del build `24784538` (`ImageBase 0x140000000`). **Son para validar el escáner de firmas, jamás para cablear**: ASLR y `HIGH_ENTROPY_VA` están activos [MEDIDO], y el juego se parcheó el 18-ago-2026.

| # | Punto | Ancla de localización | Por qué ahí |
|---|---|---|---|
| **H1** | `SDL_GL_SwapWindow` (IAT, RVA 0xc60970) | nombre de DLL + nombre de función | Fin de frame. **Inmune a actualizaciones**: se resuelve por nombre, no por bytes. El juego es OpenGL+SDL2, no D3D [MEDIDO: no importa d3d11/dxgi]. Un nivel por encima de donde engancha el overlay de Steam (`gameoverlayrenderer64`), lo que reduce colisiones. |
| **H2** | `SDL_PollEvent` (IAT, RVA 0xc60a00) | ídem | Único punto de entrada de teclado/ratón. Aquí se alimenta ImGui **y** se neutralizan eventos (`e->type = SDL_FIRSTEVENT`) cuando no es tu turno o hay pantalla modal. Filtrar aquí evita parchear `Darkest::UpdateInputInternal`. |
| **H3** | Estado del RNG: `Rules` RVA 0x2ac4438, anónimo 0x2ac4458 | constructor RVA 0x4e1b90, anclado por la cadena `"Rules"` + la constante `98209` (0x17FA1) | No es un hook, son dos punteros. Leer 8 bytes por acción = detector de divergencia casi perfecto (LCG de 32 bits: una tirada de más cambia el estado de inmediato). Escribir = sembrar los 4 clientes igual al entrar en incursión. |
| **H4** | Semilla de incursión en `raidObj+0x52C8` | rutina de resiembra RVA 0x5fce20 (`"Resetting rng data.%d %d"`), que escribe 0x2ac4438, 0x2ac4458 y raid+0x52C8 en secuencia | Tercer valor del detector. La rutina existe **porque el juego ya sincroniza semillas por red** [MEDIDO]. |
| **H5** | `Battle::CombatActionProcessor::ReceiveData` — vftable RVA 0xe8f748, objeto en `Battle+0x838` | registro en RVA 0x596d01 con `msgId=4`, handle `'bat'` | **Es el aplicador de acciones de combate venidas de la red, y ya existe.** Llamarlo directamente con nuestros bytes nos ahorra reimplementar "aplica habilidad X del actor A sobre el objetivo B". Detalle decisivo: **la puerta anticheat vive en `GameCommandsManager::ReceiveData` (RVA 0x447430, comprobación en 0x4474a1–0x4474b0), NO en el procesador.** Invocar el procesador directamente la esquiva sin tocar ninguna bandera ni llamar a `ReportSuspiciousMatch`. |
| **H6** | Captura de la acción local | vtable `Battle::` vía RTTI + `Behaviors::Combat_StartTurn(prng_minstd&, Actor*)` | Hay que interceptar el commit de la habilidad del jugador local, enviarlo, y aplicarlo sólo cuando el anfitrión lo ordena. Sin ancla de cadena directa: es trabajo de Ghidra. |
| **H7** | `Battle::GetNetworkAISelectSkill(ActorCombatSkill const*&, bool&)` | símbolo RTTI literal | El motor **ya sabe** tomar la decisión de IA desde la red. El anfitrión ejecuta `MonsterBrain` de verdad y difunde; los otros tres entran por aquí. Elimina la clase de desincronización más traicionera (la IA depende de orden interno de contenedores). |
| **H8** | Guardado forzado + carga de perfil | cadena `"Warning: FlushSaveDataAsync called from non-main thread!"`; hilo `StorageManager_IOThread`; arg `forcesave` | Sin esto no hay trasplante. El guardado es **asíncrono**: hay que saber cuándo terminó antes de leer, o se publica un blob a medio escribir. |
| **H9** | Mutadores de pueblo (6 dominios) | eventos con nombre del `EventManager` (`EstateCurrencyChangeEvent`, `HeroRecruitedEvent`, `HeroDismissedEvent`, `HeroSkillUpgradedEvent`, `HeroUsedItemEvent`, `HeroAfflictionVirtueEvent`) | **Observar es barato** (registrar `EventListener<T>`, sin parchear código). **Aplicar es el coste real**: hacen falta rutas de escritura para cartera, pertenencia al roster, campos del registro de héroe, inventario de baratijas, estado de edificio y ranura de actividad. |
| **H10** | Puerta de seguridad | `TownUI::Panel::MatchmakingDisplay`, `#Status_InCircus`, `#Status_InMatch` | Si detecta el Circus, **todo el mod se apaga**. Veinte líneas que eliminan el único riesgo material del proyecto (que `ReportSuspiciousMatch` marque partidas del usuario). Se escribe el primer día, no el último. |
| **H11** (opcional) | `CreateMutexW` | IAT KERNEL32 | Sólo para pruebas con dos instancias en una máquina; el juego tiene guardia de instancia única [MEDIDO]. |

**Lo que NO se engancha, y por qué:** `GameCommandsManager::AddGameCommandHandler` (RVA 0x447250). Registrar handlers propios exigiría parchear el literal `7` en cuatro sitios y convivir con el reportador de PlayFab. El bus no aporta nada que ENet no dé más barato (ver D5).

**Regla de fragilidad, en orden:** (1) resolución por nombre de import — inmune; (2) RTTI, 3.077 descriptores intactos [MEDIDO] — sobrevive a recompilaciones; (3) escaneo anclado en cadenas de log — el binario está lleno de ellas y son mucho más estables que patrones de bytes; (4) offsets de campo — **todos en un único archivo**, nunca esparcidos; (5) direcciones absolutas — jamás. Si un escaneo devuelve ≠1 coincidencia, el mod **se desactiva con un mensaje que nombra la firma que falló**. Engancharse a una dirección equivocada produce corrupción que cuesta días diagnosticar.

Ventaja estructural: **CFG está desactivado** [MEDIDO], así que sustituir punteros de vtable y destinos indirectos no dispara mitigaciones.

---

## 7. Protocolo de red

Dos capas. **Demonio↔demonio** por ENet (canal 0 fiable-ordenado para control, canal 1 a granel para blobs). **Agente↔demonio** por named pipe local. La DLL nunca abre un socket.

Cabecera común: `{u16 proto, u32 seq, u8 kind, u8 chan, u32 len}`. Cuerpo en CBOR o protobuf (elegir uno y versionarlo; el handshake compara `proto`).

### Sesión y paridad
```
HELLO            {proto, modVer, playerId, name, exeSha256, buildId, fingerprint}
HELLO_ACK        {coven, wardenId, term, roster, players[]}
REJECT           {reason: PROTO|CONTENT|EXE|FULL|BANNED, detalle}
PARITY_REPORT    {dlcFlags{has_dlc_445700,...}, dlcFolders[], presentedDlc,
                  mods[{nameInSave, source, contentSha}], orden, persistVersions{...}}
PARITY_VERDICT   {ok, diffs[{clase, izquierda, derecha}]}
WARDEN_ANNOUNCE  {wardenId, term, lastTownSeq}
WARDEN_ELECT     {candidateId, term, lastTownSeq}
```

### Presencia (alimenta el indicador "EN MAZMORRA")
```
PRESENCE          {playerId, estado, sessionId?, heroUidsOwned[], desde}
PRESENCE_SNAPSHOT {jugadores[]}
```
`estado ∈ {MENU, PUEBLO, REPARTIENDO, EMBARCANDO, EN_MAZMORRA, CAÍDO}`. Se emite en cada transición y por latido cada 2 s. La presencia es puramente del demonio: **no requiere ningún hook**.

### Libro de reservas
```
ROSTER_SNAPSHOT  {seq, entradas[{heroUid, slot, classId, nombre, estado,
                                 sessionId?, leaseId?, trinketUids[]}]}
RESERVE_REQ      {reqId, sessionId, heroUids[], trinketUids[]}
RESERVE_GRANT    {reqId, leaseId, expira}
RESERVE_DENY     {reqId, conflictos[{heroUid, retenidoPor}]}
RESERVE_RENEW    {leaseId}          # latido; sin él, expira
RESERVE_RELEASE  {leaseId, motivo}
SETTLE_SUBMIT    {leaseId, deltasHeroe[{heroUid, hp, stress, quirksAdd[], quirksDel[],
                                        enfermedades[], afflictionOrVirtue, resolveXp,
                                        trinketsEquip[], muerto}],
                  botin{divisas{tipo:cantidad}, trinketsGanados[], itemsGanados[]},
                  misión{questId, resultado}, mapaConsumido}
SETTLE_ACK       {leaseId, townSeq}
```
La liquidación se convierte internamente en un `TOWN_COMMIT` (invariante I4).

### Pueblo (orden total, efectos)
```
TOWN_LEASE_REQ    {objeto}            # objeto = "hero:<uid>" | "building:<id>"
                                      #          | "slot:<building>:<n>" | "coach:<i>"
TOWN_LEASE_GRANT  {objeto, leaseId, expira}
TOWN_LEASE_DENY   {objeto, retenidoPor}
ESCROW_REQ        {reqId, divisas{tipo:cantidad}}     # depósito antes de gastar
ESCROW_GRANT      {reqId, escrowId}
ESCROW_RELEASE    {escrowId, gastadoReal{tipo:cantidad}}
TOWN_INTENT       {intentId, playerId, cmd, escrowId?, leaseIds[]}
TOWN_COMMIT       {townSeq, intentId, playerId, efecto}   # ← EFECTO, no intención
TOWN_REJECT       {intentId, motivo: SIN_LEASE|FONDOS|OBSOLETO|INVARIANTE}
TOWN_HASH         {townSeq, hash}                          # cada cliente, cada N commits
TOWN_CHECKPOINT   {townSeq, blobId, sha256, tam}
WEEK_PROPOSE      {townSeq}  /  WEEK_VOTE {playerId, ok}  /  WEEK_COMMIT {blobId}
```

### Expedición
```
EXPED_CREATE      {sessionId, hostId, questId, dungeon, dificultad,
                   ranuras[4]{heroUid|VACIA, ownerId|SIN_DUEÑO}, política: ABIERTA|INVITACION|CERRADA}
EXPED_LIST        {sesiones[]}
EXPED_JOIN_OFFER  {sessionId, deJugador, ranurasLibres[]}   # → pantalla "unirse a X / ignorar"
EXPED_JOIN_REQ    {sessionId, playerId, quiereRanuras[]}
EXPED_JOIN_GRANT  {sessionId, ranurasAsignadas[], blobId}
EXPED_JOIN_DENY   {motivo}
EXPED_IGNORE      {sessionId, playerId}                      # decisión explícita, se registra
OWNERSHIP_SET     {sessionId, ranura, ownerId}               # reparto y reasignación por caída
```

### Blobs
```
BLOB_OFFER  {blobId, sha256, tam, nChunks, tipo: RAID|TOWN}
BLOB_WANT   {blobId, faltan[]}
BLOB_CHUNK  {blobId, idx, bytes}
BLOB_DONE   {blobId, sha256Verificado}
LOAD_BARRIER{sessionId, blobId}  →  LOAD_READY {playerId}  →  RESUME {tick}
```

### Lockstep de incursión
```
RAID_START     {sessionId, seedRules, seedAnon, seedRaid, seq0}
RAID_CMD       {sessionId, ranura, tipo, payload}
     tipo ∈ HABILIDAD{skillId, objetivos[]} | OBJETO{itemId, objetivo} | PASAR
          | RETIRADA | MOVER{dir} | PUERTA{doorId} | CURIO{curioId, opción}
          | PROVISION{itemId, objetivo} | BOTIN{acción} | CAMPAMENTO{skillId, objetivo}
          | ANTORCHA{acción}
RAID_COMMIT    {seq, sessionId, ranura, tipo, payload}      # el anfitrión ordena
MONSTER_CMD    {seq, actorIdx, skillId, objetivos[]}        # el anfitrión decide y difunde
TOKEN_SET      {sessionId, playerId}                        # "la antorcha": control fuera de combate
RAID_HASH      {seq, rngRules, rngAnon, rngRaid, battleHash} # 12 B + hash de estado
RAID_DESYNC    {seq, hashes[]}
RAID_END       {sessionId, resultado, blobLiquidación}
```

### Salud y migración
```
HEARTBEAT   {playerId, sessionId?, seq}
PEER_LOST   {playerId}
HOST_CLAIM  {sessionId, playerId, ultimoSeqAplicado}
HOST_ASSIGN {sessionId, nuevoHostId, blobResync}
PAUSE       {motivo}  /  RESUME {tick}
```

**Diseño del orden en la incursión:** el jugador dueño envía `RAID_CMD`; el anfitrión le asigna `seq` y difunde `RAID_COMMIT`; los cuatro aplican en orden de `seq`. El anfitrión **rechaza** cualquier `RAID_CMD` cuya ranura no pertenezca al emisor. Como el juego es por turnos y sólo un héroe actúa por turno, no hay contención real: es una barrera por acción y la latencia de una VPN es irrelevante.

**Control fuera de combate.** Movimiento por el mapa, puertas, curios, provisiones, botín y campamento no pertenecen a un héroe concreto. Se resuelven con un testigo explícito — **"la antorcha"** — que por defecto tiene el anfitrión, se pasa en un clic y cualquiera puede pedir. Es una decisión de diseño, no técnica, pero sin ella cuatro personas se pelean por abrir la misma puerta.

---

## 8. El pueblo simultáneo — el caso difícil, resuelto en cuatro piezas

El requisito es innegociable: los cuatro tocan el pueblo a la vez. El pueblo no tiene fusión natural (el número de semana, el árbol de mejoras y las ranuras de actividad no son CRDT). La solución es concurrencia clásica, no ejecución paralela:

**(a) Leases por objeto.** Antes de tocar un edificio, un héroe o una entrada de la diligencia, el cliente pide el lease al Guardián. La superposición pinta el objeto con el color del jugador que lo tiene. Dos personas nunca operan sobre el mismo héroe. Los leases tienen TTL y latido: un jugador que se cae no bloquea el Sanatorio para siempre.

**(b) Depósito en garantía de moneda.** El oro (y las 11+ divisas medidas) es un contador compartido, no un objeto: no se puede "leasear". En su lugar, antes de entrar a una pantalla de gasto el cliente reserva un depósito, y la superposición muestra **oro disponible = fondo − depósitos ajenos**. Así el rechazo por fondos insuficientes es casi imposible, que es lo que importa: rechazar después de que el juego ya aplicó la compra localmente obligaría a deshacer una mutación nativa, y eso no se puede hacer limpiamente.

**(c) Ejecución local optimista + replicación de EFECTO.** El jugador pulsa; su juego aplica de forma nativa; el agente **observa** la mutación por el `EventManager`; se envía como intención con el efecto ya resuelto; el Guardián le da `townSeq`; los otros tres **aplican el efecto** con los mutadores. Nadie recalcula un dado. Corolario: si la acción tenía componente aleatoria, el resultado que se difunde es el que salió en la máquina del que actuó, y las otras tres lo aceptan como dato.

**(d) Los momentos con más dados se convierten en trasplante.** Avance de semana, refresco de la diligencia, evento de pueblo, generación de misiones: barrera, el Simulador de Pueblo los ejecuta, produce checkpoint, los cuatro cargan. Esto es lo que hace innecesario sincronizar `rng_seed` de `persist.progression.json` y `persist.town_event.json` [MEDIDO: ambos existen] — no se sincronizan, se transportan enteros dentro del checkpoint.

**El coste real está en (c), y hay que decirlo sin adornos.** Los mutadores no son cincuenta funciones; son **seis dominios de datos**: cartera, pertenencia al roster, campos del registro de héroe, inventario de baratijas, estado de edificio, y ranura de actividad. Encontrar una ruta de escritura por dominio es el elemento crítico del proyecto. Dos rutas posibles, en orden de preferencia:

1. **Llamar a la función del juego** que la UI llama. Robusto, mantiene invariantes internos, refresca la UI solo. Coste: RE con Ghidra, anclado en RTTI y en los eventos con nombre.
2. **Escribir la memoria + forzar refresco de panel.** La UI de DD1 es muy dirigida por datos y los paneles releen su modelo al refrescarse. [INCIERTO] si un refresco forzado basta o si hay caché intermedia. Se verifica con ReClass sobre el proceso vivo en una tarde: cambiar el oro a mano y ver si el panel lo muestra al cambiar de pantalla.

**Plan de contingencia si (c) resulta impracticable**, y hay que tenerlo escrito por adelantado: degradar a **"pueblo por particiones"** — cada jugador tiene lease exclusivo de un edificio y trabaja dentro; los efectos ajenos se aplican de forma perezosa cuando su UI entra en ese edificio; entre medias, la superposición muestra el estado compartido real. Se pierde ver la mano del otro en tiempo real; se conserva la simultaneidad. Es peor UX, pero es simultáneo y no es pasarse la partida.

---

## 9. La pantalla de reparto de héroes

**Fase 1: ImGui.** No por elegancia sino porque da la pantalla funcionando en días **y** porque hace falta de todos modos una consola de depuración de red (estado de conexión, comandos enviados/recibidos, divergencia de RNG, hashes) durante todo el proyecto.

Contenido:

```
┌─ EXPEDICIÓN ─ Ruinas · Media · Larga ──────────────── paridad ✔ ─┐
│                                                                   │
│  RANURA 1 (frente)   [Reynauld · Cruzado]      ◆ Ana              │
│  RANURA 2            [Dismas · Salteador]      ◆ Ana              │
│  RANURA 3            [Junia · Vestal]          ◆ Beto             │
│  RANURA 4 (fondo)    [Paracelsus · Doctora]    ◇ SIN DUEÑO        │
│                                                                   │
│  Baratijas reservadas: 6      Oro comprometido: 1.850 (depósito)  │
│                                                                   │
│  JUGADORES        Ana ●listo  Beto ●listo  Caro ○  Dani ○EN MAZMORRA│
│                                                                   │
│  [Auto-repartir]  [Aleatorio]  [Ceder ranura]  [LISTO]  [EMBARCAR]│
└───────────────────────────────────────────────────────────────────┘
```

- Las 4 ranuras son las 4 posiciones reales del grupo, frente a fondo, porque en DD1 la posición **es** mecánica. Repartir sin ver el rango sería repartir a ciegas.
- Arrastrar la ficha de un jugador sobre una ranura, o clic para ciclar. Un jugador puede tener 0..4 ranuras. Con 4 jugadores el auto-reparto da 1 cada uno; con 2, dos cada uno.
- `EMBARCAR` se habilita sólo con: todos listos + todas las ranuras con dueño o `SIN DUEÑO` explícito + paridad verde + `RESERVE_GRANT` concedido para los 4 héroes y sus baratijas + depósitos concedidos para las provisiones.
- Las provisiones y la misión se compran/eligen en la máquina del anfitrión y viajan como vista de sólo lectura a los demás (son gasto de moneda compartida → pasan por `TOWN_INTENT`).
- Modo "unirse": la misma pantalla, mostrando qué ranuras están `SIN DUEÑO` u ofrecidas.
- Colores de jugador seguros para daltonismo, y **el color viaja a la incursión**: en combate, la superposición marca de quién es el héroe que actúa. Versión 1: panel de esquina con el mapa ranura→dueño. Versión 2: borde de color sobre el retrato — requiere las coordenadas de pantalla de los marcos de héroe [INCIERTO: o se leen de los objetos de UI (RE) o se aproximan con un layout fijo escalado por resolución].
- Cuando actúa un héroe que no es tuyo, la superposición atenúa y dice *"Esperando a Beto"*, y H2 se traga la entrada.

**Fase 3 (opcional, tardía): UI nativa.** El juego ya tiene la pantalla: `TownUI::Panel::PartySetupDisplay`, `PartyBuilderDisplay`, `EmbarkParty`, `RosterList`, `RosterElement`, `HeroSlot`, y **arrastrar y soltar héroes ya implementado** (`HeroDragObject`, `HeroDragData`) [MEDIDO, RTTI]. Extenderla a columnas por jugador da un resultado que parece parte del juego. Coste: entender el sistema de paneles de Plinth. Se hace cuando la lógica esté demostrada, no antes.

---

## 10. Unirse a una expedición ya empezada — y la restricción que hay que decir en voz alta

**La restricción [MEDIDO, I3]: el grupo tiene exactamente 4 ranuras.** Está cableado en las máscaras de rango de cada habilidad de cada `.darkest`, en el targeting, en la formación y en el arte. `allow_smaller_party` sugiere que se puede ir con menos; **nada** sugiere que se pueda ir con más. Por tanto: **"me uno a tu mazmorra trayendo mis héroes" no es implementable como suma.** Hay que ser directo con esto en vez de diseñarlo y descubrirlo en el mes ocho.

Lo que sí funciona, en orden de riesgo:

**A) Traspaso de propiedad — riesgo cero, es el modo de la v1.**
El anfitrión embarca con 4 héroes; deja algunos marcados `SIN DUEÑO` (los conduce él, o la IA). El que se une **reclama** esas ranuras. La UX que pidió el usuario ("eliges qué héroes llevas") se conserva íntegra: eliges de entre los héroes disponibles en el grupo. Mecánicamente es una entrada en una tabla del agente + un `OWNERSHIP_SET`. Cero riesgo de motor. La diferencia semántica frente a lo imaginado —que los héroes tienen que estar ya en el grupo desde el embarque— es real y hay que exponerla en la pantalla de embarque: *"deja ranuras abiertas para que se una alguien"*.

**B) Sustitución de héroe en frontera — plano DSON, barato de probar, valor alto.**
En un pasillo, fuera de combate: barrera → guardado → el cirujano DSON sustituye el subárbol del héroe X en `persist.raid.json` + `party` + `heroes` por el héroe Y del roster (con sus baratijas) → todos recargan. **Esto sí permitiría "traigo mi héroe a tu mazmorra"**, a cambio de sacar uno. Es exactamente el trasplante de subárbol que el códec ya sabe hacer (`Value` son bytes crudos sin interpretar, `OriginalPadding` conservado). [INCIERTO] si el motor tolera un héroe nuevo en una incursión en curso (buffs acumulados, `stat_database`, `start_heroes_size`, `combat_start_turn_act_out_counts`). **Se verifica sin escribir una línea de netcode**: editar un save real, cargar, mirar. Coste: una tarde. Si funciona, es una capacidad que ningún otro camino da.

**C) Relleno de ranura vacía en vivo — descartado para v1.**
Requiere inyectar un actor en el grupo de una incursión corriendo. [INCIERTO] y caro. Se puede volver a mirar si (B) funciona, porque entonces (C) es el mismo cambio hecho en memoria.

**Flujo de la pantalla "unirse a X / ignorar"** (100 % demonio + superposición, sin hooks nuevos):

```
Caro pulsa "Ir de expedición"
  → el demonio consulta EXPED_LIST
  → hay sesiones abiertas:

    ┌────────────────────────────────────────────┐
    │  Dani está EN MAZMORRA — Cripta, Media     │
    │  Ranuras libres: 2 (Vestal, Doctora)       │
    │                                            │
    │   [ UNIRSE A DANI ]      [ IGNORAR ]       │
    └────────────────────────────────────────────┘

  UNIRSE  → pantalla de reparto en modo "unirse", eliges tus ranuras
          → EXPED_JOIN_REQ → GRANT → BLOB_OFFER → cargas → RESUME
  IGNORAR → EXPED_IGNORE (se registra, no se vuelve a preguntar por esa sesión)
          → te quedas en el pueblo, con el roster ya menguado por las reservas de Dani
          → más tarde, "Ir de expedición" monta la tuya propia
```

---

## 11. Cuando se cae el que hospeda

**Anfitrión de expedición.** Es el caso fácil, y lo es **precisamente por elegir lockstep** (D3): los otros tres ya tienen el estado completo en memoria. Latido cada 2 s; a los 10 s sin latido, `PEER_LOST`. Los supervivientes envían `HOST_CLAIM {ultimoSeqAplicado}`; gana el mayor (empate → id más bajo). El nuevo anfitrión fuerza guardado, publica blob, `LOAD_BARRIER`, todos recargan. Pérdida máxima: las acciones desde la última barrera, típicamente una. Los héroes que eran del caído pasan a `SIN DUEÑO` y se ofrecen; si nadie los toma, los conduce el nuevo anfitrión. [INCIERTO] si `enable_autobattle` [MEDIDO: el flag existe] puede aplicarse por héroe como alternativa; se verifica lanzando con el flag y observando.

**Guardián.** El libro de reservas está replicado en los cuatro demonios como diario append-only, y el último checkpoint de pueblo está en el almacén de blobs de todos. Elección por término; el nuevo Guardián republica `WARDEN_ANNOUNCE {term+1, lastTownSeq}` y su checkpoint. Cualquier cliente cuyo `TOWN_HASH` no case con el checkpoint recarga en la siguiente frontera de reposo. Un Guardián sin cabeza en una máquina que no juega hace este caso casi imposible; recomendado en cuanto haya varias expediciones.

**Simulador de Pueblo.** Se reelige trivialmente: es sólo "quién ejecuta el próximo efecto con dado". No tiene estado propio.

**Lease huérfano.** Un jugador se cae reteniendo 4 héroes reservados. El lease expira por TTL. **Nunca se liberan los héroes en silencio** — eso los duplicaría si el caído vuelve con su copia local avanzada. Pasan a `EXPEDICION_PERDIDA` y el Guardián ofrece dos resoluciones explícitas al grupo: *restaurar* desde el último checkpoint de roster (los héroes vuelven al pueblo como estaban al embarcar, se pierde el progreso de la incursión) o *esperar*. Es una decisión humana, presentada, no automática.

---

## 12. DLC y mods

**Huella de contenido.** SHA-256 sobre una serialización canónica de:

1. SHA-256 del `Darkest.exe` + `buildid` del `appmanifest_262060.acf`.
2. Banderas de DLC leídas del propio save: `has_dlc_445700`, `has_dlc_580100`, `has_dlc_702540`, `has_dlc_735730` [MEDIDO] + carpetas presentes en `dlc\` + `presented_dlc`.
3. **Las dos** listas de orden (`base_root/persistent_ugcs/applied_ugcs_1_0` y `base_root/applied_ugcs_1_0`), **con orden**, usando la regla `NameInSave`: `PublishedFileId` para Workshop, `<Title>` **crudo** para locales (espacios finales incluidos — el caso `烈阳之眸 ` ya está cerrado con pruebas en el repo).
4. Hash de contenido por mod: Merkle sobre `ruta relativa → SHA-256`, con normalización de mayúsculas de ruta.
5. Los enteros `version` de cada persist (`raid`=40993, `estate`=34, `game`=2 en la partida actual).

**Puerta bloqueante** en tres momentos: al unirse a la partida, antes de cada embarque, y antes de instalar cualquier blob. Sin paridad exacta, no se conecta y no se carga.

**Por qué exacta y no aproximada.** No es purismo: en lockstep, un mod que cambia una tabla de loot, un efecto de habilidad o una biblioteca de quirks cambia **el número y el orden de las tiradas**. Un solo dado de diferencia y las cuatro simulaciones divergen para siempre. Se podría argumentar que los mods puramente cosméticos (arte, audio, localización) son inocuos, pero **la herramienta no puede demostrar barato que un mod es sólo cosmético** — así que en v1 no hay excepciones.

**Congelar el contenido.** Paso obligatorio al crear la partida: **localizar** todos los mods de Workshop a `mods\` (el gestor ya sabe hacerlo). Sin esto, una actualización de Workshop diverge a los jugadores **sin que nadie toque nada**, que es el fallo más desconcertante posible.

**Steam Cloud desactivado para 262060 en las cuatro máquinas.** Obligatorio. Sincroniza `remote\profile_*` y peleará con cada trasplante. Con cuatro cuentas, cada una intenta restaurar su versión. Es la trampa más tonta y la que más tiempo cuesta diagnosticar. El demonio debe detectar escrituras en el perfil que no vengan de él ni del juego y gritar.

**Avisos que la evidencia justifica:** carpetas de mod con nombre no ASCII (el juego las ignora en silencio: el jugador cree que está cargado y no lo está); mods que traen `.exe`/`.dll`/`.bat` (34 archivos en 9 mods de los 173 de Workshop de esta máquina — el juego no los ejecuta, pero un humano puede); techo de 4096 definiciones de baratija+objeto en el x64, causa nº 1 de CTD sin informe en instalaciones grandes.

**Y una regla heredada del códec, extendida:** *nunca se escribe en un save que no supere el round-trip* → **nunca se PUBLICA un blob que no supere el round-trip.**

---

## 13. Modos de fallo y cómo se detectan

| # | Fallo | Detección | Respuesta |
|---|---|---|---|
| F1 | **Desincronización en incursión** | `RAID_HASH`: 12 B de estado de RNG (Rules, anónimo, raid) + hash de estado de combate, cada acción | Pausa inmediata → trasplante desde el anfitrión. Se detecta **en la acción siguiente**, no diez turnos después |
| F2 | **Desincronización en pueblo** | `TOWN_HASH` cada N commits | Pausa → checkpoint en la siguiente frontera de reposo |
| F3 | **RNG consumido por la capa de UI** | `RaidUI::Screen::RaidDisplay::PerformActOutReaction(prng_minstd&, ...)` [MEDIDO]: el *display* recibe el generador. Si una reacción se omite por opciones/idioma/audio/timing en una máquina y no en otra, divergen | F1 lo caza. Mitigación: **perfil de opciones idéntico obligatorio** en los 4 clientes; o enganchar la función para que su consumo de RNG sea incondicional. **Es el riesgo técnico nº 1 del proyecto** |
| F4 | **Divergencia de coma flotante entre CPUs distintas** | F1 | [INCIERTO] Sin dispatch CPUID encontrado, pero es evidencia débil. **Hay que probarlo pronto en dos máquinas con CPU distinta** — si falla, el proyecto entero cambia |
| F5 | **`rand_s` inesperado** | 5 llamadas [MEDIDO]. Explicadas: arranque (0x3ca561), init de `rng_seed` persistido (0x56035c), generación de mapa (0x5e3134). **Sin explicar: 0x3cfe01 y 0x549aa3** | Auditarlas en Ghidra antes de dar por buena la sincronía. Tarea concreta y acotada |
| F6 | **Blob leído a medio escribir** | Guardado asíncrono (`FlushSaveDataAsync`, `StorageManager_IOThread`) | Esperar quiesciencia (mtime estable + tamaño estable) **y** validar round-trip DSON antes de publicar |
| F7 | **Héroe duplicado** | Invariante I1 en cada `ROSTER_SNAPSHOT` | Fallo duro. Nunca autorresolver: es la corrupción que arruina la campaña |
| F8 | **Lease huérfano** | TTL + latido | `EXPEDICION_PERDIDA`, resolución humana explícita (§11) |
| F9 | **Deriva de contenido a mitad de campaña** | Huella recalculada en cada frontera | Bloqueo + diff legible de qué mod cambió |
| F10 | **Steam actualizó el exe** | SHA del exe al arrancar el demonio | Rechazo. El escáner de firmas se recalibra antes de volver a jugar |
| F11 | **Firma no encontrada tras parche** | El escaneo debe devolver **exactamente 1** coincidencia | El mod se desactiva **nombrando la firma que falló**. Nunca continuar con una dirección dudosa |
| F12 | **Steam Cloud sobrescribe** | Vigilancia de mtime del perfil por escritor desconocido | Refuse-to-play hasta que se desactive en las 4 máquinas |
| F13 | **Circus con el mod cargado** | `MatchmakingDisplay`, `#Status_InCircus` | Auto-desactivación total. `ReportSuspiciousMatch` es real y va a PlayFab |
| F14 | **Entrada de un no-dueño** | El anfitrión rechaza `RAID_CMD` cuya ranura no es del emisor | Rechazo silencioso + aviso en superposición |
| F15 | **`TamperingManager` marca la partida** | `foundLocalTamperedFile`/`foundGlobalTamperedFile` en `persist.estate.json` [MEDIDO] | [INCIERTO] Consecuencia desconocida. Verificar antes que nada (§14) |
| F16 | **Versiones de mod distintas entre pares** | `HELLO` compara `modVer` | Rechazo con mensaje claro. Lección directa de Seamless Co-op |

---

## 14. Los experimentos que ordenan el plan

Todos falsables, ninguno de más de una tarde, en orden de valor. **Los cinco primeros no requieren escribir netcode.**

**E0 — ¿Editar un save enciende el `TamperingManager`?**
Escribir con el códec, cargar, releer `persist.estate.json` y mirar `foundLocalTamperedFile`. Si se enciende: averiguar la consecuencia antes de construir nada encima. Es la pregunta que puede invalidar el plano DSON entero.

**E1 — ¿Se puede trasplantar una incursión en curso a otra máquina?**
Copiar `persist.map.json` + `persist.raid.json` + subárbol de roster + banderas de `persist.game` a un segundo perfil e intentar continuar. **Este experimento decide si el primitivo universal (§4) existe.** Si falla, la arquitectura cambia de raíz. Debe hacerse el primer día.

**E2 — ¿`Battle::CombatActionProcessor::ReceiveData` funciona fuera del modo arena?**
Es la pregunta que decide si reutilizamos el aplicador del juego o escribimos uno. Hay una máquina de estados de turno (`MonsterBrain::ReceiveData: Received use skill, while not waiting for opponents turn`), así que puede exigir `Darkest::EnableMultiplayer(bool,bool)` activo, con lo que arrastra. Ghidra + un breakpoint.

**E3 — ¿Se puede sustituir un héroe dentro de una incursión guardada?**
El experimento (B) de §10. Abre la capacidad "traigo mi héroe a tu mazmorra" sin tocar el motor.

**E4 — ¿`roster.status` + `building_name` aceptan un valor desconocido?**
Decide si "EN MAZMORRA" puede representarse con el mecanismo nativo del juego en lugar de mutilar el roster.

**E5 — Verificar el modelo de RNG de extremo a extremo.**
Lanzar con `-randomseed 12345` y comprobar que las líneas `Random int range: ... Seed: N` del log muestran exactamente `207482415, 1790989824, 2035175616, 77048696, 24794531, 109854999`. Si coinciden, el modelo LCG está confirmado sin depurador. Si no, hay consumo de RNG que no estamos viendo, y eso es F3.

**E6 — Determinismo entre CPUs distintas.**
Dos máquinas, mismo save, mismo `-randomseed`, misma incursión, comparar los logs de tirada. Es F4, y es el experimento con más consecuencias si sale mal.

**E7 — ¿Se puede escribir el oro en memoria y verlo en el panel?**
ReClass sobre el proceso vivo. Decide si (c) de §8 usa llamada a función o escritura directa, y con ello el coste del elemento crítico del proyecto.

**E8 — `textsave`.**
Si el juego además de **leer** texto plano sabe **escribirlo** bajo esa bandera, todos los blobs pasan a ser diffables por humanos y el riesgo de exactitud binaria desaparece. Premio grande, coste nulo.

**E9 — `allow_smaller_party`.**
Decide si "dejar ranuras abiertas" puede significar literalmente ir con menos de 4.

---

## 15. Veredicto de viabilidad

Un único número esconde la información útil. Por subsistema:

| Subsistema | Nota | Por qué |
|---|---|---|
| Demonio, transporte, libro de reservas, presencia, pantalla unirse/ignorar | **9** | Software de aplicación normal, sobre un códec ya probado byte a byte y una identidad de héroe (`uid`) que existe de verdad. Cero riesgo de motor |
| Trasplante de incursión (arranque, alta en curso, resync, migración, semana) | **8** | Los datos están medidos y son completos. El riesgo es E1 y E0, ambos verificables esta semana |
| Pantalla de reparto + bloqueo de entrada + superposición | **8** | ImGui sobre `SDL_GL_SwapWindow`/`SDL_PollEvent`, resueltos por nombre. Es la parte más inmune a parches del proyecto |
| Lockstep de combate (4 clientes, una acción por turno) | **6,5** | A favor: el juego ya lo hace, RNG de 32 bits, sin presión de latencia, y `CombatActionProcessor` es un aplicador que ya existe y cuya puerta anticheat está en el manager, no en él. En contra: E2 sin resolver, y F3 (`PerformActOutReaction` consumiendo dados desde la UI) es un campo de minas real |
| Sincronía fuera de combate (mapa, curios, botín, campamento) | **6** | Muchos más tipos de comando, más sitios de RNG, y ningún aplicador preexistente que reutilizar |
| **Pueblo simultáneo** | **4,5** | **El elemento crítico.** Seis dominios de mutadores sin precedente público, y es el único requisito que no admite degradación a "por turnos" porque el usuario lo descartó |
| Traspaso de propiedad de héroes en curso | **9** | Es una tabla en el agente |
| Traer héroes propios a una mazmorra ajena | **2** como suma / **5** como sustitución | El grupo son 4 ranuras cableadas. La sustitución vía DSON (E3) es la única puerta, y está por verificar |

**Veredicto global de la v1 tal como está especificada: 6 / 10.**

Justificación, sin adornos:

**Lo que sube la nota, y es mucho más de lo habitual en proyectos de este tipo.** El juego es **por turnos**: se elimina de un plumazo predicción, reconciliación, interpolación y compensación de latencia — la mitad difícil del netcode desaparece. El binario conserva **RTTI completo** (3.077 descriptores) y **CFG desactivado**: eso son meses de ingeniería inversa a ciegas que no se pagan. El **estado del RNG es un `uint32`**, así que el detector de divergencia cuesta 12 bytes y es casi perfecto. El **mapa y la incursión están materializados sin semilla**, lo que convierte cinco problemas distintos en un solo primitivo de copia de archivos. Existe un **códec DSON ya probado byte a byte sobre 19/19 archivos**, con trasplante de subárboles crudos, más un gestor de mods que ya calcula orden e identidad. Y hay identidad de héroe nativa (`uid`) y un estado nativo de "héroe no disponible" que encajan con el modelo de reservas como si estuvieran hechos para él. Ninguno de los mods de referencia (Skyrim Together, Seamless Co-op, Noita) tenía esta combinación de ventajas al empezar.

**Lo que la baja.** El pueblo simultáneo no tiene atajo: exige encontrar rutas de escritura para seis dominios de datos en 12,9 MB de `.text` sin PDB, y es el único requisito que el usuario ha declarado innegociable en su forma más cara. El determinismo de la **campaña** —a diferencia del de la arena, que es un sandbox cerrado de héroes prefabricados sin curios, sin campamento, sin baratijas de campaña— está **sin demostrar**, y `PerformActOutReaction` recibiendo el generador desde la capa de presentación es exactamente la clase de detalle que hunde un lockstep. Los mods deben ser byte a byte idénticos, lo que es un impuesto de UX permanente en una instalación de 404 mods. El exe se parcheó el 18-ago-2026, así que las firmas se pudren. Y no hay ningún hombro de gigante: **no existe ni un solo mod de cooperativo funcional para DD1, ni siquiera abandonado a medias.**

**Estimación temporal**, para un desarrollador competente en C++ que no venga de ingeniería inversa: **2–3 meses** hasta tener superposición + trasplante + respuesta a E1/E2 (el punto en el que se sabe si el proyecto es viable de verdad); **9–18 meses** hasta un cooperativo de campaña jugable con pueblo simultáneo. Si (c) de §8 se degrada al plan de contingencia por particiones, réstale 4–6 meses y sube la nota global a **7,5**.

**La recomendación de alcance, que es lo más valioso que puedo decir:** el orden correcto no es "primero la red". Es **E0 → E1 → E5/E6 → E2 → E7**. Cinco experimentos, dos semanas, y al final de ellos sabrás si estás construyendo un proyecto de seis meses o uno de dos años — antes de haber escrito una línea de netcode. La arquitectura de este documento no cambia con ninguno de esos resultados; sólo cambia cuánto de ella se puede implementar, y en qué orden.