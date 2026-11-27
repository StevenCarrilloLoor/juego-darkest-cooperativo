# Cooperativo para Darkest Dungeon 1 — hallazgos de ingeniería inversa

> **Léeme primero si se reinicia el contexto.** Aquí está TODO lo averiguado, con la evidencia
> y con la separación entre lo medido y lo supuesto.
> Máquina: juego en `D:\SteamLibrary\steamapps\common\DarkestDungeon`.
> Última actualización: 18 de agosto de 2026.

---

## 0. Qué se quiere construir

Cooperativo LAN (pensado para VPN: Radmin / Hamachi / ZeroTier) para Darkest Dungeon 1,
compatible con **DLC (prioritario)** y con mods.

**Primera versión:**
- Hasta **4 jugadores**.
- Entran **juntos a la misma mazmorra**. Nadie se queda en el pueblo.
- **Cada jugador controla ciertos héroes** del grupo, con una pantalla de reparto estilo
  cooperativo de Baldur's Gate 3.
- Todos gestionan el **pueblo simultáneamente**, no por turnos.

**Futuro que la arquitectura de hoy ya debe permitir (aunque no se implemente aún):**
- Cada jugador puede irse a una mazmorra **en solitario** con los héroes que elija del cuartel.
- Indicador de presencia junto al nombre: **«EN MAZMORRA»**.
- Al ir de expedición, pantalla con dos caminos: **«Unirse a \<jugador\> en la mazmorra»**
  (y luego eliges tus héroes) o **«Ignorar»** (te quedas en el pueblo y luego montas la tuya).
- Es decir: **varias expediciones simultáneas** conviviendo con un pueblo compartido.

**Descartado explícitamente por el usuario:** el modelo de «pasarse la partida por turnos».

---

## 1. Hechos MEDIDOS (no son hipótesis)

### 1.1 La semilla del RNG cambia en cada arranque y NO se guarda en la partida

Tres arranques reales leídos de `app.log`:

```
15 ago 16:55   Setting random seed: 2125104347 (0x7eaa84db)
18 ago 12:51   Setting random seed: 1024264246 (0x3d0d0836)
18 ago 13:29   Setting random seed:  909552868 (0x3636ace4)
```

Hay **exactamente dos generadores con nombre**: uno llamado `Rules` y otro sin nombre, ambos
resembrados con el mismo valor al arrancar:

```
PID: 33004 Name: Rules Reseed seed 909552868
PID: 33004 Name:       Reseed seed 909552868
```

Se buscaron esas semillas como enteros de 32 bits (little y big endian) dentro de los **19
archivos `persist.*` de la partida real**: no aparecen. Tampoco hay ningún campo cuyo nombre
contenga `seed`, `random` o `rng`.

**Conclusión:** la semilla no viaja en el save. Para fijarla hay que pasarla al arrancar
(ver §2) o enganchar el binario.

### 1.2 El juego NO regenera el mundo desde una semilla: guarda el estado ya materializado

Nombres de campo extraídos de los saves reales:

```
persist.map.json  (59.484 bytes)  type, area_to, implied, tile_to, knowledge, area_id,
                                  door_to, mappos, texture_id, front_texture_id, sidepos,
                                  hd_always_accessible, light
persist.raid.json (20.796 bytes)  type, data_type, data, count, value, time_stamp,
                                  parameters, amount, added_buffs, hero_name,
                                  previous_trinket_id, did_transform, entries
```

**Consecuencia enorme:** el mapa y la incursión son explícitos y serializables, así que una
mazmorra en curso se puede **trasplantar** de un jugador a otro. Eso es exactamente lo que hace
falta para «unirse a un jugador que ya está dentro».

### 1.3 El save está partido por responsabilidades, igual que el código

Tamaños reales de `profile_0`:

```
persist.game.json      59 KB      persist.map.json        59 KB
persist.upgrades.json  56 KB      persist.town.json       48 KB
persist.roster.json    29 KB      persist.raid.json       21 KB
persist.progression.json 20 KB    persist.estate.json    1,7 KB
```

**Pueblo** = `town` + `estate` + `upgrades`. **Expedición** = `raid` + `map`.
Son archivos distintos. La frontera del diseño cae sobre una frontera real.

### 1.4 El binario filtra el árbol de código fuente del juego

El ejecutable trae rutas de compilación incrustadas (145 archivos):

```
<ruta de compilacion del estudio>\source_code\engine\plinth\sdl2\plinth_app.cpp
```

El motor se llama **plinth**. Módulos por número de archivos que filtran:

```
25  game/rules.raid          15  game/ui              13  game/state.raid
10  game/ui.raid              9  engine/graphics       7  game/state.campaign
 4  game/ui.campaign          4  engine/utils          3  game/rules.campaign
```

Archivos que importan:

```
game/state.campaign/   campaign.cpp · roster.cpp · quest.cpp · campaign_log/
game/state.raid/       raid.cpp · battle.cpp · party.cpp · map.cpp · inventory.cpp ·
                       area.cpp · mash.cpp · map_procedural.cpp · map_generator_wave.cpp
game/ui.campaign/      panel.town.party_setup_display.cpp · panel.town.roster_list.cpp ·
                       panel.town.hero_activity_display.cpp · panel.town.provision_select.cpp
game/ui.raid/          screen.raid.cpp · panel.hero.cpp · panel.dungeonview.cpp
game/ui/hero_slot_interface/   action_ · activity_ · arena_select_
game/ui/drag_object/   hero_drag_object.cpp
game/app/app.cpp       (contiene Darkest::ParseArguments)
```

**Dos lecturas de oro:**
1. `state.campaign` y `state.raid` son subsistemas separados **en el código del propio juego**,
   igual que en los archivos de guardado. El modelo «pueblo compartido + N expediciones» va a
   favor de la arquitectura del juego, no contra ella.
2. `arena_select_hero_slot_interface.cpp`: **el juego YA tiene una pantalla de selección de
   héroes para multijugador** (la del arena), y existe un patrón de interfaces de hueco de héroe
   (`action_`, `activity_`, `arena_select_`). La pantalla de reparto estilo Baldur's Gate 3 sería
   un hermano de esa, no algo inventado desde cero. Ya existe `hero_drag_object.cpp`.

### 1.5 El juego tiene una tabla enorme de argumentos de depuración

Función: `Darkest::ParseArguments` (en `game/app/app.cpp`). Extraída del binario, la tabla
incluye —entre muchos otros—:

```
DETERMINISMO Y PRUEBAS
  randomseed            ← justo antes de la cadena "Setting random seed: %d (0x%x)"
  alwayshit  alwaysmiss  alwayscrit  nevercrit  alwayshealcrit
  battle_surprise_override   alwaysambush   alwaysdeathblow   alwaysapplyeffect
  monsterbrainoverride  dungeonxpoverride   controlskilloverride

SALTAR DIRECTO A UNA SITUACIÓN (para no jugar 20 min hasta el caso de prueba)
  startmode  skipraid  startmap  startbuilding  startquest  startraidresults
  startgameover  startafflicted  startvirtued  starttrinket  startquirk
  startsupply  starteffects  startestateitem  startcontagion  startnewgameplus
  skipfeflow  skipfeflowintro  skiptutorial

RED  ← lo más importante para este proyecto
  enet_mp
  send_game_data
  accept_remote_game_data
  enablenetwork
  disable_local_anticheat_checks

GRUPO Y ARENA
  allow_smaller_party   arena_generate_roster   arena_enable_debug   enable_autobattle

GUARDADO
  nosave  norestore  forcesave  debugsaverestore  textsave  profile
  enablecorruptsavedebugging  enabledebughashoutput  listtamperedfiles
```

**`enet_mp`** es la pista más valiosa de todas: ENet es una librería de UDP fiable para conexión
**directa entre pares**. Si el juego tiene una ruta ENet, existe camino a LAN/VPN sin pasar por
PlayFab. **Sin verificar todavía.**

`send_game_data` y `accept_remote_game_data` sugieren un mecanismo de **transferencia de estado
de partida** ya presente. **Sin verificar todavía.**

`textsave` podría volcar el save en texto plano — utilísimo para depurar. **Sin probar.**

### 1.6 DLC instalados en esta máquina

```
580100_crimson_court     382 MB
735730_color_of_madness  658 MB
1117860_arena_mp         523 MB   ← Butcher's Circus: la capa de red está presente y con licencia
4964110_fires_edge        62 MB
702540_shieldbreaker      39 MB
445700_musketeer          20 MB
```

### 1.7 Existe un build sin Steam

```
_windowsnosteam/win64/Darkest.exe
_windowsnosteam/win32/Darkest.exe
_windowsnosteam/win32/SaveGameTransfer.exe
```

Útil para pruebas automatizadas sin depender de Steam. **Sin probar.**

---

## 2. Prueba de la semilla — EN CURSO

**Objetivo:** poder fijar la semilla del RNG desde fuera. Es el cimiento de cualquier modelo
determinista (lockstep) y, aunque no se use lockstep, es imprescindible para poder **comparar dos
ejecuciones** durante el desarrollo.

**Método:** lanzar `Darkest.exe` con el argumento y leer `Setting random seed:` en `app.log`.
Respaldo del log previo en `app.log.antes-prueba-semilla`.

| Convención probada | Resultado |
|---|---|
| `randomseed 12345` (desnudo) | **NO** — salió `909552868`, aleatoria |
| **`-randomseed 12345`** | **SÍ — RESUELTO** |

Salida real de la ejecución que funcionó:

```
[2026-08-18 13:29:38] Setting random seed: 12345 (0x3039)
[2026-08-18 13:29:38] PID: 20088 Name: Rules Reseed seed 12345
[2026-08-18 13:29:38] PID: 20088 Name:       Reseed seed 12345
```

**Los dos generadores** (`Rules` y el anónimo) quedan sembrados con el valor pedido, y el juego no
emite ninguna queja sobre el argumento.

**Conclusión: la semilla se puede fijar desde la línea de comandos, sin enganchar el binario.**
La convención de argumentos de `Darkest::ParseArguments` es **`-nombre valor`**.
Esto habilita el experimento de determinismo y, en general, poder comparar dos ejecuciones.

### 2.1 Cómo reproducir la prueba

```powershell
$g = "D:\SteamLibrary\steamapps\common\DarkestDungeon"
Start-Process -FilePath "$g\_windows\win64\Darkest.exe" -ArgumentList '-randomseed','12345' -WorkingDirectory $g
# luego: grep "Setting random seed" en $g\app.log
```

Ojo: el juego **rota el log** en cada arranque (`app.log` → `app.log.bak`), así que hay que leerlo
antes de volver a lanzar.

### 2.2 El juego REPITE por el log cada opción que reconoce — herramienta de diagnóstico

Comprobado: al pasar `-randomseed 777`, el log imprime

```
option: randomseed
 "777"
```

**Esto convierte el log en un comprobador de argumentos.** Para saber si el juego acepta cualquier
opción de la tabla de `Darkest::ParseArguments` basta lanzarlo una vez y mirar si la repite — no
hace falta montar el escenario completo. Es la forma barata de validar `-enet_mp`,
`-connect_to_server`, `-textsave`, etc.

### 2.3 El `app.log` se escribe en el DIRECTORIO DE TRABAJO, no junto al .exe — MEDIDO

Lanzando con `-WorkingDirectory` apuntando a otra carpeta, el `app.log` apareció **allí**, y el del
juego quedó intacto:

```
prueba_cwd\app.log          Setting random seed: 777   ← nuevo
DarkestDungeon\app.log      Setting random seed: 12345 ← sin tocar
```

**Pero el juego no llega a arrancar desde otro directorio:** el log se corta justo después de
sembrar el RNG y el proceso se queda vivo sin avanzar. No encuentra sus datos.

**Consecuencia para la prueba de dos instancias:** hará falta una **raíz espejo** — una carpeta con
*junctions* a todas las carpetas de datos del juego y una copia real de `_windows` (~20 MB) — y
lanzar la segunda instancia con esa carpeta como directorio de trabajo. Así cada instancia escribe
su propio `app.log` sin pisarse. (En este proyecto ya sabemos hacer junctions: es la misma técnica
que unificó los 172 mods de Workshop.)

---

## 2-bis. EL HALLAZGO MAYOR: el juego trae un cliente/servidor ENet completo — VERIFICADO

Cadenas extraídas del binario (`Darkest.exe`, win64). Están **literalmente ahí**:

```
ENET: init result: %d
ENET: server start not nullptr: %d
ENET: Connecting to %s:33333.
ENET: Connection to %s:33333 succeeded.
ENET: Connection to %s:33333 failed.
ENET: A new client connected from %x:%u.
ENET: A packet of length %u containing '%s' was received from %d.
ENET: ENET_EVENT_TYPE_CONNECT Accept
ENET: ENET_EVENT_TYPE_CONNECT Reject
ENET: %s disconnected %d.
ENET: Disconnection forced.
ENET: Disconnection succeeded.
ENET: AddCommandHandler: Registering an object with the same handle or pointer. Handle: %d,
ENET: AddConnectionStateChangedHandler: Registering an object with the same handle or pointer.
ENET: RemoveConnectionStateChangedHandler: Success: %d
ENET: Failed to init peer->data from ip. Seting default.
```

**Qué significa, en concreto:**

1. **Hay conexión DIRECTA por IP y puerto** — el `33333` está cableado en la cadena de formato.
   No es matchmaking por PlayFab. Es exactamente el modelo que sirve para LAN y VPN.
2. **Hay modelo cliente/servidor**: `server start`, `A new client connected from`, y
   aceptación/rechazo de conexión (`ENET_EVENT_TYPE_CONNECT Accept` / `Reject`).
3. **Hay un registro de manejadores de comandos** (`AddCommandHandler`) y de cambios de estado de
   conexión. Esto encaja con lo que el log del juego imprime al arrancar:
   `Network::MultiplayerAPI::AddGameCommandHandler: Registering new object with handle: 7366256`.
   Es decir: **el bus de comandos existe y es registrable**.
4. Se transportan **paquetes con contenido** (`A packet of length %u containing '%s'`).

**Consecuencia para el proyecto:** no hay que construir una capa de transporte desde cero. El
juego ya sabe conectarse a `IP:33333`, aceptar clientes y enrutar comandos registrados. El trabajo
pasa a ser **qué comandos añadir y cómo enganchar los subsistemas de campaña a ese bus**, que es
un problema mucho menor que inventar el netcode entero.

### CORRECCIÓN IMPORTANTE sobre esto

En la conversación afirmé *«no es PlayFab»*. **Era una afirmación de más.** La investigación
posterior encontró que las clases se llaman literalmente:

```
Network::PlayFabAndRUDP::PlayFabAndRUDPManagement
Network::PlayFabAndSteam::PlayFabAndSteamP2PManagement
```

Es decir: **PlayFab está en el lazo del flujo comercial** (login, matchmaking, autoridad
anti-trampas, reporte de resultado), incluso con el transporte ENet. Hay tres transportes, no uno:

| Transporte | Qué es | ¿Sirve para LAN/VPN? |
|---|---|---|
| **Steam P2P** (`PlayFabAndSteamP2PManagement`) | Relay de Steam con lobby y ticket de auth | No: exige Steam e internet |
| **ENet / RUDP** (`PlayFabAndRUDPManagement`) | UDP fiable, IP directa, puerto 33333 | **Sí — es la ruta buena** |
| **PlayFab «standard communication»** | Turnos dentro de `SharedGroupData` vía CloudScript, HTTPS | No: relay por internet |

**Pero sí existe un modo sin autoridad**, y esto está literalmente en el binario:

```
Not validating enemy party, because no party has been received from the authority,
which is typically explained by not using the authority.
```

O sea: el juego contempla funcionar **sin** la autoridad de PlayFab y, en ese caso, simplemente se
salta la validación. Ese es el resquicio por el que pasa el proyecto.

### Cómo se pasa la IP — ENCONTRADO

En la tabla de `Darkest::ParseArguments`:

```
enet_mp
connect_to_server        ← el argumento del destino
127.0.0.1                ← su valor por defecto
connect_lobby            (y `+connect_lobby`, que es el protocolo de Steam, NO es IP directa)
```

Prueba a montar: `-enet_mp` en ambas instancias, y en la que hace de cliente además
`-connect_to_server <ip>`. **Sin verificar todavía.**

Ojo con no confundirse: el «Direct Challenge» que sí aparece en la interfaz del arena **no es IP
directa** — es copiar y pegar un identificador de lobby de Steam (`dueling_grounds_copy_id`).

### PROBADO EN LA VERSIÓN COMERCIAL — 18 ago 2026, 16:41 — **FUNCIONA**

Lanzamiento real:

```
Darkest.exe -enet_mp -enablenetwork -connect_to_server 127.0.0.1 -randomseed 555
```

Lo que el juego escribió en `app.log`:

```
option: connect_to_server   "127.0.0.1"     ← los tres argumentos RECONOCIDOS
option: enablenetwork
option: enet_mp
option: randomseed          "555"

ENET: init result: 0                        ← ENet ARRANCÓ (0 = éxito)
ENET: Connecting to 127.0.0.1:33333.        ← INTENTÓ UNA CONEXIÓN UDP REAL
ENET: Connection to 127.0.0.1:33333 failed. ← falló sólo porque no había servidor

Network::MultiplayerAPI::AddGameCommandHandler: Registering new object with handle: 7366256  (msg 5)
Network::MultiplayerAPI::AddGameCommandHandler: Registering new object with handle: 1667854960 (msg 3)
```

**Conclusión medida, no supuesta: la ruta de conexión directa por IP NO está capada en el build
comercial.** Los argumentos se parsean, ENet se inicializa y el juego abre un socket hacia
`IP:33333`. Ésta era la mayor incógnita del proyecto y está resuelta a favor.

### Y el MODO SERVIDOR también arranca — 16:42, confirmado por el sistema operativo

Lanzamiento **sin** `-connect_to_server`:

```
Darkest.exe -enet_mp -enablenetwork -randomseed 1000
```

```
ENET: init result: 0
ENET: server start not nullptr: 1        ← el servidor se levantó
```

Y comprobado fuera del juego, contra el propio Windows:

```
UDP 33333 ABIERTO por Darkest (PID 43476)
```

**Los dos roles funcionan, y la diferencia es un solo argumento:**

| Rol | Argumentos |
|---|---|
| **Servidor** | `-enet_mp -enablenetwork` |
| **Cliente** | `-enet_mp -enablenetwork -connect_to_server <ip>` |

### ✅ DOS INSTANCIAS CONECTADAS ENTRE SÍ — 16:43, la prueba que valida el proyecto

Servidor y cliente lanzados en la misma máquina. Log íntegro en `prueba-enet-16-43.log`:

```
16:42:16  ENET: init result: 0
16:42:16  ENET: server start not nullptr: 1              ← servidor levantado
16:43:05  ENET: init result: 0
16:43:05  ENET: Connecting to 127.0.0.1:33333.
16:43:05  ENET: Connection to 127.0.0.1:33333 succeeded. ← el CLIENTE conectó
16:43:05  ENET: A new client connected from 100007f:52002.  ← el SERVIDOR lo aceptó
16:43:05  ENET: ENET_EVENT_TYPE_CONNECT Accept
16:43:26  ENET: Disconnection succeeded.
```

`100007f` = `0x0100007F` = **127.0.0.1**; `52002` es el puerto efímero del cliente.

**Las dos partes lo registran.** No es una suposición ni una lectura de cadenas: dos procesos de
Darkest Dungeon **establecieron una sesión ENet/UDP por IP directa**, con aceptación explícita del
servidor. La vía de red que necesita el cooperativo LAN/VPN **existe, está activa en la versión
comercial y funciona**.

**Sin resolver:** a los 21 segundos la sesión se cerró (`Disconnection succeeded`) y sólo quedó
vivo el proceso cliente. No se sabe si el servidor se cerró por su cuenta, si hubo un tiempo de
espera por falta de intercambio a nivel de juego, o si dos instancias del mismo juego bajo Steam
se estorban. **Hay que investigarlo**: es la siguiente pregunta.

### Truco para probar dos instancias sin montar raíz espejo

El juego rota `app.log` → `app.log.bak` al arrancar, **pero la instancia que ya estaba conserva su
descriptor de archivo** y sigue escribiendo en el archivo renombrado. Por tanto, lanzando primero
el servidor y después el cliente:

```
app.log       →  log del CLIENTE  (el último en arrancar)
app.log.bak   →  log del SERVIDOR (sigue escribiendo ahí)
```

Se leen los dos por separado sin necesidad de junctions. La raíz espejo sólo hará falta para tres
o cuatro instancias.

**Lo que aún NO se sabe (no inventar):**
- Si el bus admite comandos nuevos o valida los existentes.
- Qué contiene exactamente `send_game_data` / `accept_remote_game_data`.
- Si `disable_local_anticheat_checks` es necesario y qué implica.

---

## 2-ter. EL JUEGO YA HACE LOCKSTEP — y eso lo cambia todo

Hallazgo de la investigación profunda sobre determinismo, con evidencia en el binario:

> **Butcher's Circus sincroniza una semilla, siembra los mismos generadores en ambos lados, envía
> sólo las acciones de turno, y tiene detección de desincronización con telemetría.**

No hay que *demostrar por analogía* que Darkest Dungeon puede ir en lockstep: **ya lo hace**, en
el modo multijugador que trae de fábrica. El patrón que necesitamos está implementado dentro.

### El generador es un LCG de libro

RTTI del binario:

```
.?AVprng_minstd@@             (offset 0x010cf3e8)
.?AVprng_minstd_wrapped@@     (offset 0x01120910)
```

`minstd` es el Park–Miller / Lehmer clásico. Se puede **reimplementar en veinte líneas** y predecir
o verificar la secuencia desde fuera del juego. Enorme para depurar desincronizaciones.

### ✅ EL GENERADOR ESTÁ RESUELTO — verificado contra partidas reales

**El juego registra CADA tirada del RNG, con el estado del generador, por defecto y sin ninguna
opción de depuración.** Formatos hallados en el binario:

```
PID: %d Name: %s Random int range: %d Value: %d Seed: %d
PID: %d Name: %s Random int range A,B: %d , %d Value: %d Seed: %d
PID: %d Name: %s Random float A,B: %.10f , %.10f Value: %.10f Seed: %d
```

Y aparecen de verdad en el `app.log` de una partida jugada por el usuario:

```
PID: 46764 Name: Rules Random int range: 0 Value: 0 Seed: 580268170
PID: 46764 Name: Rules Random int range: 3 Value: 1 Seed: 1313578753
PID: 46764 Name: Rules Random int range: 3 Value: 1 Seed: 1186210511
```

(Cada tirada se imprime **dos veces**; hay que quitar repeticiones consecutivas antes de analizar.)

**Contrastando esos estados reales contra la recurrencia de Lehmer:**

```
s' = s × 16807  mod (2^31 − 1)          ← Park-Miller clásico, UN avance por tirada

pares que cumplen la relación:  24 de 24   (100 %)
```

Predicción de seis estados seguidos a partir del primero, contra los valores reales del juego:

```
predicho : 843892163, 1313578753, 1186210511, 1549363276, 1909359857, 762979478
real     : 843892163, 1313578753, 1186210511, 1549363276, 1909359857, 762979478
```

Descartados: `A = 48271` (minstd_rand de C++11), `69621`, `62089911` — ninguno enlaza un solo par.

**Lo que esto habilita:**
1. **Predecir y verificar cada dado del juego desde fuera**, en veinte líneas de código.
2. **La prueba del gemelo se reduce a un `diff` de dos `app.log`** — sin hooks, sin depurador, sin
   escribir una línea de código de red.
3. Base para la **detección de desincronización**: comparar la traza de tiradas de cada máquina.

### El único obstáculo medido

**La generación del mapa NO se siembra desde `-randomseed`**, sino desde entropía del sistema
operativo (`rand_s`). Pero no rompe el plan: el mapa **ya está serializado entero** en
`persist.map.json` (§1.2), así que se transfiere en vez de regenerarse.

### El bus de comandos, descifrado

Los «handles» del log del juego son **FourCC en big-endian**, y coinciden con inmediatos hallados
en el binario:

```
6775661     = 0x67636D = "gcm"   → Network::MultiplayerAPI::GameCommandsManager
7366256     = 0x706670 = "pfp"   → mensaje 5   (permanente)
1667854960  = 0x63697270 = "cirp" → mensaje 3  (permanente)
```

Arquitectura de **dos niveles**: el transporte (Steam o ENet) registra un solo objeto, el
`GameCommandsManager`; y éste expone `AddGameCommandHandler` donde se registran los subsistemas de
juego. En el log de esta máquina (menú principal, sin partida) sólo aparecen los dos permanentes;
**los demás se registran al entrar en incursión o combate.**

Existe además una cola `CircularQueue<Network::MultiplayerAPI::ExternalSubsystemTurnData, 1024>`.

---

## 2-quater. Condiciones del binario para engancharlo

De la investigación de *hooking*, verificado sobre el PE real:

```
Secciones: .text .rdata .data .pdata .rsrc .reloc     ← MSVC estándar
SIN sección .bind        → NO hay SteamStub/CEG (el binario no está cifrado)
ASLR ON · NX ON · CFG OFF · FORCE_INTEGRITY OFF
363 nombres de clase RTTI SIN ofuscar  → las vtables son identificables
Importa: SDL2, OPENGL32, fmod, steam_api64, WS2_32, dbghelp, WINHTTP
```

**Es un binario cómodo de enganchar**: sin cifrar, sin Control Flow Guard, y con los nombres de
clase a la vista. `SDL2.dll` y `fmod64.dll` están junto al ejecutable, así que la vía de *proxy
DLL* es viable. Con ASLR hay que trabajar con **RVA y búsqueda por patrones de bytes**, nunca con
direcciones fijas (ImageBase nominal `0x140000000`; `RVA = VA − 0x140000000`).

---

## 2-quinquies. Los mods NO pueden ejecutar código — confirmado por tres vías

- **Binario:** ninguna ruta de carga apunta a `mods/`. `LoadLibrary` aparece **1 vez** y
  `GetProcAddress` **2** en todo el ejecutable (consistente con cargar `dbghelp.dll` para volcados
  de fallo, no con un sistema de complementos). Cero rastro de `lua`, `python`, `mono`,
  `squirrel`, `angelscript`, `v8`.
- **Los 404 mods instalados** en esta máquina: sólo datos.
- **El log de ejecución** del juego.

**Consecuencia:** esto **no será un mod**. Será una herramienta externa que engancha el binario.
Hay que decirlo así, sin adornos.

---

## 2-sexies. No existe ningún precedente — y eso es un dato, no un vacío

> **No existe, ni ha existido nunca, un mod funcional de co-op de campaña para Darkest Dungeon 1.**
> Ni parcial, ni alfa, ni abandonado a medias.

Lo que la gente llama «co-op de Darkest Dungeon» es una de estas tres cosas:

| Lo que existe | Qué es de verdad | ¿Co-op de campaña? |
|---|---|---|
| **The Butcher's Circus** (DLC oficial) | PvP 4v4, con roster y balance separados de la campaña | No |
| **Reinisch/Darkest-Dungeon-Unity** | Reimplementación en Unity con Photon. 1.368 ⭐. Sus *releases* dicen «PvP builds» | No. Muerto desde oct-2021 |
| **«Co-op» de streamers** (John Wolfe 2017, Strippin 2024) | Parsec compartiendo pantalla + Discord. Un solo ratón | No hay código |

Nadie lo empezó públicamente. Ese silencio es informativo: o nadie miró dentro del binario, o
quien miró se echó atrás.

---

## 3. El análisis arquitectónico — TERMINADO

13 agentes, 1,8 millones de tokens. Resultados en este mismo directorio:

```
ARQUITECTURA.md              el documento de referencia (89.540 caracteres)
propuestas/lockstep.md            41.412
propuestas/host-autoritativo.md   52.199
propuestas/hibrido.md             50.785
propuestas/sesiones-multiples.md  51.507
investigacion/*.md           los 7 informes de investigación (~190.000 caracteres)
```

**Veredicto del documento (viabilidad 6/10):**

> Se puede, y este juego es un objetivo excepcionalmente favorable —por turnos, con RNG de 4 bytes,
> sin anti-cheat de kernel, con RTTI intacto y con el mundo materializado en disco en vez de
> generado— pero no existe ningún precedente, el pueblo simultáneo a cuatro es el 60 % del coste y
> no admite atajos. Estimación honesta: **3–6 meses** hasta un cooperativo de mazmorra jugable,
> **12–24 meses** hasta el objetivo completo con pueblo simultáneo.

**Dos límites que el documento marca como cerrados por el motor, no por falta de ingenio:**
- No se puede meter un quinto héroe en el grupo.
- No se puede tocar el pueblo simultáneamente sin enganchar el binario.

**La decisión estructural más importante que propone:** la autoridad **no** puede ser una instancia
del juego. Si mañana hay un pueblo y dos mazmorras a la vez, una instancia autoritativa tendría que
estar en tres pantallas a la vez; y en cuanto el anfitrión embarque, el pueblo se queda sin dueño.
Por eso la autoridad vive en un **proceso aparte** (demonio .NET, uno por máquina, con rol de
Guardián electo) y todas las instancias de `Darkest.exe` son participantes espejo.

Eso además encaja con lo que ya tenemos construido: el códec DSON, el escáner de mods y el
servicio de orden de carga **ya son C# de proceso, no de motor**.

---

## 4. Razonamiento de diseño ya asentado

**El combate es el caso fácil.** Darkest Dungeon es por turnos y el grupo es de 4. Si cada héroe
tiene dueño, **en cada turno sólo un jugador tiene algo que decidir**; los demás miran. Sincronizar
eso es una decisión por turno, no un mundo replicado.

**El pueblo es el caso difícil.** Ahí varios jugadores actúan a la vez sobre los mismos objetos:
el mismo oro, el mismo héroe, el mismo edificio. Necesita un dueño de la verdad y bloqueo por
objeto.

**El roster es un fondo común con reserva.** Un héroe que sale de expedición no puede estar en dos
sitios: hay que reservarlo al salir y liquidarlo al volver. Esto hay que diseñarlo desde el día
uno aunque la primera versión sólo permita una expedición.

---

## 5. Activo ya construido (proyecto «Gestor de Mods DD1»)

Reutilizable directamente:

- **Códec DSON** que lee y reescribe los `persist.*` **byte a byte** (19/19 idénticos verificados).
- **Códec `.loc2`** completo (1.205 archivos reproducidos byte a byte) por si hace falta texto nuevo.
- **Censo de mods con hashes** y control del **orden de carga**.
- **Lectura y escritura de la lista de mods activos dentro de la partida**
  (`applied_ugcs_1_0`), con guardarraíles y respaldo automático.

Esto último es lo que permitirá **exigir paridad de DLC y mods entre jugadores** antes de dejar
conectar: si dos jugadores no tienen exactamente el mismo contenido, el co-op se rompe.

---

## 5-bis. Auditoría de puertos de la máquina — HECHA (18 ago 2026)

Steven es programador y suele tener servicios propios corriendo; pidió comprobar los puertos
**antes** de cualquier prueba de red, para que una colisión suya no se confunda con un fallo del
juego. Resultado:

**El puerto 33333 está LIBRE**, en TCP y en UDP, y **no cae en ningún rango reservado** por
Windows, Docker ni Hyper-V.

```
UDP en escucha:  1900, 3544, 3702, 4500, 5353, 5355, 9993 (ZeroTier), 10010, 27036 (Steam)
Rangos reservados TCP:  2869 · 5357 · 50000-50059 · 50131 · 59710-60856
Rangos reservados UDP:  50000-50059 · 62291-63636
```

(Comprobar los rangos reservados importa: Docker y Hyper-V los bloquean **aunque nadie escuche**,
y eso produce fallos que parecen del programa investigado.)

**Servicios suyos activos al momento de medir:** PetrolRios.Api :5170, StationAgent :5180,
CentralAgent :5185, StationMonitor :5190, node :5173, SQL Server :1433 y :61485, Firebird :3050,
Docker :3051/:5432/:8080, AnyDesk :7070, FortiSSLVPN :8053, cloudflared :20241-20242,
ZeroTier :9993, Steam :27036/:27060.

### Interfaces disponibles para la prueba entre dos máquinas

```
192.168.0.202   Ethernet 3          ← LAN por cable
192.168.0.115   Wi-Fi               ← LAN inalámbrica
10.144.147.210  ZeroTier One        ← VPN, ya operativa
26.227.22.43    Radmin VPN          ← VPN alternativa
172.22.0.1      vEthernet (WSL)
```

### ZeroTier es el escenario de destino — confirmado por el usuario

Steven usa **ZeroTier One para jugar en LAN con sus amigos**. Ése es el caso real al que tiene
que servir el proyecto, no una hipótesis.

```
Adaptador : ZeroTier One [35c192ce9ba4c951]
Estado    : Up
MTU       : 2800          ← muy por encima de los ~1400 por defecto de ENet
IP        : 10.144.147.210
```

**El MTU de 2800 importa:** ENet fragmenta por encima de su MTU, y con 2800 disponibles no habrá
fragmentación ni pérdidas raras achacables a la red. ZeroTier presenta una red virtual de nivel 2,
así que un `-connect_to_server 10.144.147.x` debería comportarse igual que una LAN física.

Otras VPN presentes por si hiciera falta comparar: Radmin VPN (`26.227.22.43`, MTU 1500, Up),
Tailscale (Up), Hamachi (**Not Present** — instalado pero sin adaptador activo).

Nota: `zerotier-cli` pide permisos de administrador para leer `authtoken.secret`, así que el
estado de la red y los pares no se pudo consultar; los datos de arriba salen del adaptador.

---

## 6. Pendientes inmediatos

1. ~~Prueba de la semilla~~ — **RESUELTO**: `-randomseed <n>` funciona (§2).
2. ~~¿Existe ruta de red directa?~~ — **RESUELTO**: sí, ENet cliente/servidor a `IP:33333` (§2-bis).
3. ~~Conectar dos instancias~~ — **RESUELTO**: apretón de manos completo, registrado por ambas
   partes (§2-bis). El puerto 33333 estaba libre y fuera de rangos reservados (§5-bis).
4. ~~¿Se puede predecir el RNG?~~ — **RESUELTO**: `s' = s × 16807 mod (2^31−1)`, verificado 24/24
   contra tiradas reales (§2-ter). Y el juego **registra cada tirada por defecto**, así que la
   prueba del gemelo es un `diff`.
5. **LA PRUEBA DEL GEMELO** — el experimento que decide la arquitectura entera, y ya no necesita
   ni hooks ni código. Ver §4 de `ARQUITECTURA.md`. Resumen:
   - Entrar a una mazmorra, guardar, salir.
   - Copiar el perfil a la segunda máquina (prueba de paso que un perfil viaja).
   - Ambas con `-randomseed 12345`, cargar y **ejecutar la misma secuencia de acciones anotada**.
   - `diff` de las líneas `Random int range` de los dos `app.log`.
   - Si coinciden → **el lockstep de combate es viable**. Si no → hay que rediseñar el combate a
     host-autoritativo *antes* de escribir netcode.
6. **Averiguar por qué la sesión ENet se cae a los ~21 s.** ¿El servidor se cierra solo? ¿Hay un tiempo
   de espera porque no se intercambian mensajes de juego? ¿Dos instancias del mismo juego bajo
   Steam se estorban? Probar con `_windowsnosteam` para una de las dos.
5. **Conectar entre DOS MÁQUINAS por ZeroTier** — el escenario real. Con
   `-connect_to_server 10.144.147.x`. Requiere un segundo equipo con el juego.
6. **Ver QUÉ viaja por esa conexión.** ¿Se puede llegar a una partida de arena por esta vía?
   Combinar con `-arena_enable_debug`, `-arena_generate_roster`, `-send_game_data`,
   `-accept_remote_game_data`, `-disable_local_anticheat_checks`.
4. **Probar `-textsave`**: si vuelca el save en texto legible, acelera todo el desarrollo.
5. **Verificar `send_game_data` / `accept_remote_game_data`**: qué transfieren exactamente.
6. **Experimento de determinismo**: con `-randomseed` fija, dos ejecuciones con las mismas acciones
   ¿dan el mismo resultado? Usar `-skipraid` / `-startmap` para llegar rápido al caso.
7. **Recoger el documento de arquitectura** del workflow y decidir el modelo.
8. **Averiguar cómo se pasa la IP del servidor** (¿otro argumento? ¿interfaz?). Buscar cadenas
   cercanas a `Connecting to %s:33333` en el binario.

---

## 7. Lo que NO se debe prometer

- Que esto es «un mod». **No lo es**: los mods de DD1 son sólo datos y no ejecutan código.
  Será una herramienta externa que engancha el binario.
- Que funcionará con cualquier versión futura del juego sin mantenimiento.
- Plazos. No hay precedente conocido de un co-op de campaña funcional en DD1.
