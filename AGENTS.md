# AGENTS.md — Cooperativo DD1

Guia operativa escrita PARA una IA. Si cambias algo que otra IA necesitaria saber, actualiza este fichero en el
mismo turno. Lo vigente arriba. Ultima revision: 2026-10-16 14:35.

**LEER PRIMERO `CONTINUAR.md`**: estado medido (se pauso el 16-oct-2026 a las 14:35 y se retomo a las 15:53) y lo
que falta, en orden.

## 0. Que es

Cooperativo de CAMPANA para Darkest Dungeon 1 (el juego no lo tiene; no hay precedente). Objetivo del dueno
(Steven), con sus palabras: "quiero hacer un mod para multijugador cooperativo para DD1 que funcione con mods e
incluso con los DLC (los dlcs son mas importantes) que funcione con un multijugador lan, para que se pueda jugar
con VPN". Hasta 4 jugadores; todos van a la MISMA mazmorra; cada jugador controla ciertos heroes (pantalla de
reparto como la de Baldur's Gate 3); el pueblo se gestiona a la vez; arquitectura preparada para expediciones
separadas, presencia "EN MAZMORRA" y pantalla unirse/ignorar. Red objetivo: ZeroTier. DESCARTADO por el dueno:
pasarse la partida por turnos.

Estado (2026-10-05): hay documentos (`ARQUITECTURA.md` v1.0 del 2026-08-18, `HALLAZGOS.md`, `investigacion\`,
`propuestas\`), resultados medidos del laboratorio (`RESULTADOS-LABORATORIO-20261004.md`) y codigo en `src\`
(seccion 4): el control del juego en C# ya esta probado contra el juego real; el demonio de red esta en curso. El banco de pruebas es el proyecto hermano `..\Darkest Laboratorio` (leer su
`AGENTS.md`): TODO lo que se afirme del juego se mide ahi.

## 1. Reglas duras

1. La campana real del dueno (`C:\Program Files (x86)\Steam\userdata\<cuenta de Steam>\262060\remote\profile_0`, 229 mods)
   y `%USERPROFILE%\Documents\Darkest` no se tocan jamas. La carpeta del juego
   (`D:\SteamLibrary\steamapps\common\DarkestDungeon`) es de solo lectura. Nunca borrar nada (copiar antes de
   pisar, mover en vez de borrar). Entregables dentro de `TRABAJOS GENERATIVOS\<proyecto>\`.
2. El mod NO toca la infraestructura en linea oficial: nada de PlayFab, nada del Butcher's Circus, nada que pueda
   llamar a `ReportSuspiciousMatch`. Si el jugador entra en el Circus, el mod se desactiva solo.
3. Antes de cualquier prueba de red, mirar los puertos en uso (el dueno es programador y tiene proyectos en segundo
   plano). No cerrar ni restringir puertos ni reglas del cortafuegos sin decirselo. Puerto del mod: TCP 34333 por
   defecto, configurable; el 33333 UDP es del propio juego.
4. Steam: preguntar antes de cerrarlo. Nunca forzar el cierre de un proceso.
5. No descargar ni instalar nada (ni paquetes NuGet nuevos, ni pip, ni compiladores) sin permiso del dueno. Lo que
   hay: .NET SDK 9.0.318 (runtimes 9.0.20 y 6.0.11, con WindowsDesktop), Python 3.13 con capstone, y la cache de
   NuGet del usuario (trae xunit 2.9.2, Microsoft.NET.Test.Sdk 17.12.0, xunit.runner.visualstudio 2.8.2,
   coverlet.collector 6.0.2: las mismas versiones que usa `..\Gestor de Mods DD1`; restaurar con ellas no descarga
   nada). NO hay compilador de C/C++.
6. Memoria del PC justa: dos juegos como mucho a la vez, y de UNA sola tanda (P+Q del cooperativo o A+B del
   laboratorio, nunca las dos juntas); el tercero solo lo lanza el orquestador con `lab.py lanzar ... --tercera` y las
   condiciones de la guarda de memoria de `lab.py` (reglas del laboratorio; unificado el 16-oct-2026). Compilar con
   `dotnet build -nodeReuse:false -p:UseSharedCompilation=false` para no dejar servidores de compilacion vivos.
7. Cero datos inventados: [MEDIDO] (en el juego real, via laboratorio), [FICHERO], [EXE], [DECISION], [PLAUSIBLE].
8. Reparto de modelos al lanzar agentes (regla global): Sonnet lo mecanico, Opus la ingenieria con juicio, Fable
   solo lo dificil de verdad; decirlo en una linea al lanzar.
9. PRUEBAS EN PARTIDA VANILLA CON TODOS LOS DLC (ordenes del dueno, 2026-10-05): todos los ensayos con el juego
   usan la campana del laboratorio sin mods y con los diez contenidos activados (ya es asi: ver la regla 10 del
   AGENTS.md del laboratorio). Nada de probar con la copia de su campana de 229 mods salvo que el lo pida.

## 2. Decisiones vigentes — LEER `ARQUITECTURA-v2.md` (borrador 2.0 del 2026-10-05: veredicto, decisiones, plan por hitos H1-H8) y `docs\PLAN.json` (paquetes de trabajo). Resumen:

Lo que sigue en pie de la v1: la autoridad vive en un DEMONIO .NET por maquina con rol de Guardian electo, no en
una instancia del juego (3.1); modelo de sesiones e invariantes I1-I5 y las cinco reglas del primer commit (3.2);
el trasplante de incursion como primitivo universal (3.4); protocolo TCP en estrella con `seq` monotono, cero
prediccion local en combate y sellado del azar por accion (3.6); pueblo por replicacion de EFECTOS (3.7); paridad
de contenido bloqueante (3.10); deteccion de desincronizacion por niveles (3.11).

Lo que CAMBIA por lo medido en el laboratorio y por el entorno:

- **[DECISION PROVISIONAL] Sin C++.** No hay compilador de C/C++ ni permiso para instalar uno: la "DLL agente en
  C++ como proxy de dbghelp" de la v1 se sustituye por: (a) un LANZADOR en .NET que arranca el juego y lo maneja
  desde fuera con las tecnicas ya probadas en el laboratorio (eventos de SDL metidos con `SDL_PushEvent` por hilo
  remoto, lectura y escritura de memoria, parches de bytes al arrancar, seguimiento del registro `app.log`); y
  (b) si el experimento de plataforma sale bien, un AGENTE GESTIONADO (C#) cargado dentro del proceso del juego
  con `hostfxr` (sin DLL nativa propia), para los enganches que necesitan el hilo principal.
- **[DECISION PROVISIONAL] El cooperativo corre sobre el ejecutable SIN Steam** (`_windowsnosteam\win64`),
  lanzado por el lanzador en un perfil propio (variable `USERPROFILE` cambiada solo para ese proceso): asi nunca
  toca la nube de Steam ni la campana real, no inicializa PlayFab, admite varias instancias con `-enet_mp`, y
  ofrece todos los DLC instalados [MEDIDO]. Queda por medir como carga los mods en ese ejecutable.
- **[MEDIDO] La prueba del gemelo (Fase 1) esta hecha en primera pasada**: misma partida + misma semilla + mismas
  ordenes = mismas tiradas y sucesos. PERO el orden de las tiradas de `Rules` depende del reloj real en los
  pasillos: el sellado del azar por accion (regla 3 de 3.6) es obligatorio, y hay que aislar los consumidores de
  presentacion. Y la infestacion de Crimson Court tiene semilla propia.
- **[MEDIDO] La sesion ENet propia del juego se corta al embarcar**: no sirve de canal (ya era la decision de la v1).
- **[DECISION PROVISIONAL] Aplicar las acciones remotas primero por SINTESIS DE ENTRADA** (la via de reserva R3
  de la v1, que el laboratorio ya domina: tecla de habilidad + clic en el objetivo, verificado por el registro) y
  dejar `CombatActionProcessor::ReceiveData` (H5) y `GetNetworkAISelectSkill` (H7) como mejora cuando la
  ingenieria inversa del build actual los confirme.

## 3. Donde esta cada cosa

| Ruta | Que es |
|---|---|
| `ARQUITECTURA.md` | Diseno v1.0 (92 KB). Sus RVA son del build 24784538: CADUCADAS. Fases 0-9 y experimentos E0-E17 en las secciones 4 y 5. |
| `RESULTADOS-LABORATORIO-20261004.md` | Lo medido en el juego real y que cambia para el plan. |
| `HALLAZGOS.md`, `investigacion\`, `propuestas\` | Investigacion de agosto (build viejo). Nombres RTTI, cadenas y razonamientos siguen valiendo. |
| `..\Darkest Laboratorio\` | Banco de pruebas (su `AGENTS.md`). Ingenieria inversa del build actual en su `investigacion\re\`. |
| `..\Gestor de Mods DD1\src\DDModManager.Core\` | C# ya probado y reutilizable: codec DSON (`Dson\`), escaner de mods (`Scanning\`), orden de carga (`LoadOrder\`), conflictos, simulacion. NO modificarlo desde aqui; se referencia. |
| `src\` | Codigo del cooperativo (seccion 4). |
| `docs\` | Disenos de detalle por componente y diario de decisiones. |
| `docs\PORT-26437048.md` | Port a la compilacion de Steam 26437048 (27-nov-2026): que cambio (fila nueva de `Compilaciones.cs`, `SHIM_MCCOMPAT`, puesta al dia del ejecutable y de `svn_revision.txt` de la raiz espejo, pestana del mapa al entrar, robo del cleptomano decidido por el registro), cada prueba con el juego real con su hora, la entrega `entregas\para-el-amigo-20261127c\` (seccion 6) y lo que falta. Leerlo si Steam vuelve a actualizar el juego. |

## 4. Codigo (`src\DDCoop.sln`, .NET 9, C#)

Normas: un proyecto por componente; nada de dependencias nuevas de NuGet; pruebas con xunit (versiones de la
regla 5) en `tests\`; compilar y probar con:

```
dotnet build src\DDCoop.sln -nodeReuse:false -p:UseSharedCompilation=false
dotnet test  src\DDCoop.sln -nodeReuse:false -p:UseSharedCompilation=false --no-build
```

| Proyecto | Que es | Estado (2026-10-05) | Donde leer |
|---|---|---|---|
| `DDCoop.Agente` | C# DENTRO de `Darkest.exe` (hostfxr): gancho del hilo principal por la IAT de `SDL_PollEvent`, porteria de entrada, foco fijo, secuencias de eventos, leer/sellar el azar `Rules`, tuberia de ordenes. | HECHO y medido en el juego. Se compila en **Release** (`dotnet build src\DDCoop.Agente -c Release ...`): es el DLL que cargan `dentro.py` y `DDCoop.Juego`. No compilarlo con una instancia que lo tenga cargado. | `docs\PLATAFORMA.md`, cabecera de `Canal.cs` |
| `DDCoop.Juego` | Lanzador y control del juego desde fuera (porte a C# de `lab.py`/`sdl_remoto.py`/`dentro.py`/`darkest.py`): raiz espejo, proceso, inyector, cliente del agente, recetas de entrada, registro del juego, captura y plantillas, `Operaciones` (entrar, combate, andar, azar). | HECHO: 27 pruebas sin juego; 5 de 5 contra el juego real con `DDCOOP_PRUEBAS_CON_JUEGO=1` (una a una; usan las instancias P y Q del laboratorio): porteria, azar, espejo de combate (dos variantes) y REPARACION por trasplante a mitad de combate (23,6 s). Ya esta en `DDCoop.sln` (conserva su `Directory.Build.props` vacio). | `src\DDCoop.Juego\LEEME.md` |
| `DDCoop.Nucleo` | Contratos del demonio: protocolo (tramas, mensajes), componentes (interfaces, entre ellas `IJuego`), bucle de actor, dobles para pruebas. Sin E/S. | HECHO, 412 pruebas. | `docs\DISENO-DEMONIO.md` |
| `DDCoop.Red` | `TransporteTcp`: TCP en estrella con el entramado de `Tramas.cs`, latido, cierre ordenado. | HECHO, 28 pruebas. | idem |
| `DDCoop.Sesion` | Saludo, presencia, mensajeria y registro ordenado con Guardian FIJO (el anfitrion). | HECHO, 21; diario durable y eleccion de Guardian = H7. | idem |
| `DDCoop.Blobs` | Almacen por SHA-256, transferencia troceada y BLOB DE PERFIL COMPLETO (la carpeta de partida entera, determinista). | HECHO, 46. | idem |
| `DDCoop.Paridad` | Manifiesto de la maquina (ejecutable, DLC, mods, partida) y veredicto con diferencias legibles. | Basica HECHA, 13; sin medir con mods reales; el manifiesto es aun el de la v1. | idem |
| `DDCoop.Demonio` | Ejecutable de consola (`anfitrion` / `unirse`), composicion y partida compartida. Por aqui entra `IJuego` (ultimo parametro de `ComposicionDelDemonio`; hoy null). | HECHO SIN JUEGO, 35; unirlo al juego real = paquete E2. | idem, apartado de la costura |
| `DDCoop.Reservas` | Libro de reservas del pueblo simultaneo (H7). | Esqueleto. | `ARQUITECTURA-v2.md` |
| `DDCoop.App.Logica` + `DDCoop.App` | La App: ventana WinForms + superposicion, manejando a SU demonio por la consola EVT (crear/unirse, paridad legible, reparto tipo BG3, testigo de lider, indicador de turno Okabe-Ito, importar campana, diagnostico); H5c: nombres J1..J4, pestana Actividad, unirse por IP, codigo corto o red local (UDP 34334). **H5b (16-oct-2026): la App ABRE el juego real** (prepara raiz espejo y perfil, comprueba Documentos redirigidos y la version, pasa `--juego-*` a su demonio; estados del juego en llano; nombres reales de heroe por las lineas HEROES + GRUPO; superposicion pegada a la ventana del juego). | HECHO y VERIFICADO en frio: `herramientas\e2e_h5a\e2e_h5a.ps1`, `herramientas\e2e_descubrimiento\e2e_descubrimiento.ps1` y `herramientas\e2e_h5b\e2e_h5b.ps1` (dos Apps sin ventana con P y Q) = BIEN. Defectos abiertos y lo que falta: `docs\PLAN.json` A5b. | `docs\DISENO-APP.md` 0.c y 0.d |
| `DDCoop.Instalador` | Consola para el PC de un amigo: `detectar` (encuentra el juego por el registro de Steam, solo lectura), `preparar` (raiz espejo + perfil desde SU juego; no reparte ficheros del juego), `red anunciar/buscar`. | HECHO (H5c); `detectar` encontro `D:\SteamLibrary\steamapps\common\DarkestDungeon`. Sin paquete para enviar todavia. | `docs\DISENO-APP.md` 0.c |

Solucion entera: 557 pruebas, ~12 s (verificado por el orquestador el 2026-10-05 10:48). Punta a punta del demonio
(dos demonios como PROCESOS en 127.0.0.1 con puerto efimero; la partida `ruinas-entrada` del laboratorio llega
identica, 17 ficheros, comprobado con `Get-FileHash`; sale con 0 y `RESULTADO: BIEN`; cada pasada queda en
`herramientas\e2e_d1\ejecuciones\`):

```
powershell -NoProfile -ExecutionPolicy Bypass -File herramientas\e2e_d1\e2e_d1.ps1
```

Trampas: (1) un `.dll` suelto (`src\lib\DDModManager.Core.dll`) hay que referenciarlo TAMBIEN en el `.csproj` del
ejecutable o el `.exe` no lo carga aunque `dotnet test` pase; (2) la consola del demonio es un protocolo de lineas
`EVT CODIGO clave=valor` en UTF-8 y termina sola con `salir` o al cerrarse su entrada: nunca se mata (PowerShell 5.1
antepone una marca de orden de bytes a lo que le escribe: ya lo tolera); (3) `dotnet test src\DDCoop.sln` compila
tambien `DDCoop.Agente` (en Debug; no pisa el `bin\Release` que carga el juego); (4) red de pruebas SOLO en
127.0.0.1 con puerto 0; (5) el demonio no tiene autenticacion ni cifrado: es para una red privada (ZeroTier).

**Union con el juego y combate cooperativo (E2, E3a, E3b; 2026-10-05).** Solucion entera: 688 pruebas, 5
omitidas (las de juego real). `DDCoop.Juego` YA esta en la solucion (conserva su `Directory.Build.props` vacio).

| Pieza | Donde | Estado |
|---|---|---|
| `IJuego` real: lanzar el juego, agente con la TABLA POR COMPILACION (clave = SHA-256 del ejecutable; con otro ejecutable se niega), trasplante con juego (el invitado CIERRA el juego, instala y lo RELANZA: salir al menu no vale de pueblo a mazmorra), barrera del anfitrion, plazos, conjunto de generadores con esquema | `src\DDCoop.Demonio\JuegoReal.cs`, `Partida.cs`, `Programa.cs`; `src\DDCoop.Juego\Compilaciones.cs`, `JuegoEnMarcha.cs`, `JuegoControlado.cs`; `docs\DISENO-DEMONIO.md` seccion 15 | HECHO y verificado por un agente independiente (aprobado; defectos en `docs\informes-flujo-h2-h3-20261005.json`). Aceptacion: `herramientas\e2e_h2\e2e_h2.ps1` (sin repetir con los binarios de la noche). Circus: no detectable aun. |
| Expedicion por decisiones: reparto, turno, intencion -> COMMIT -> sellar y aplicar -> barrera -> comparar; reparacion, cortacircuitos, jugador en pausa | `src\DDCoop.Demonio\Expedicion.cs`; contratos en `DDCoop.Nucleo`; `docs\DISENO-EXPEDICION.md` | HECHO con dobles (`herramientas\e2e_h3_dobles\`). |
| Lectura del combate en memoria y PORTERIA POR ZONAS (ordenes `mapa`, `combate`, `porteria`, `zonas`, `captura`) | `src\DDCoop.Agente\Combate.cs`, `Entradas.cs`; `docs\PLATAFORMA.md` | HECHO. Los juegos de `e2e_h3` cargan la COPIA del agente de `herramientas\e2e_h3\agente\`. |
| Puntos, captura, aplicar habilidad o pasar, formacion, resumen del tramo, huella de estado | `src\DDCoop.Juego\Combate.cs`; `src\DDCoop.Demonio\PartidaEnDisco.cs` | HECHO. Mover, objeto y retirada: NO. `AlCambiarPausa` no se dispara. |
| Aceptacion del combate cooperativo en dos juegos reales (unos 3 min por pasada; usa P y Q) | `powershell -NoProfile -ExecutionPolicy Bypass -File herramientas\e2e_h3\e2e_h3.ps1 -Pasadas 3` | BIEN 3 de 3 (autor) y 1 de 1 (orquestador, 20:13). |

Trampas de E2/E3: (6) el juego a veces NO atiende la tecla de una ranura de habilidad encendida (2 de unas 40;
causa sin averiguar): quien elija una habilidad LEE la memoria y repite (tecla, tecla, icono); sin nada elegido
no se pulsa objetivo. (7) El cierre del juego pasa SIEMPRE por la cola de `JuegoReal` (`CerrarAsync`). (8)
`nextGuid` y `buff_group_next_guid` suben con cada CARGA y estan FUERA de la huella de estado; los iguala que en
cada ronda recarguen TODOS. (9) Recargar a mitad de ronda puede devolver el turno a un heroe que ya actuo (visto
una vez; sin regla). (10) La reparacion cierra y relanza los juegos: 22-27 s; a la tercera por mision, modo
degradado. (11) Un turno no tiene plazo: un jugador que no decide para a todos. (12) La porteria por zonas
depende de 1280x720, camara sin giro e interfaz sin mods.

Originales de lo que se pisa: `respaldos\<paquete>-<fecha>\` (nunca se borra).

## 5. Pendiente

**VIGENTE (16-oct-2026; manda sobre todo lo de abajo): el estado y el orden de trabajo estan en `CONTINUAR.md`.**
Pausado a las 14:35 con todo cerrado (ninguna instancia viva, huella real `e3886ab2...0b70` con 51 ficheros, ningun
proceso del cooperativo, puertos libres) y retomado a las 15:53 en el mismo PC con el mismo estado. Hecho despues
del ultimo bloque del diario: el lienzo del diseno de la App (https://claude.ai/artifact/8sThVusg9g3hotAteALh7G, SIN
APROBAR) y la auditoria del laboratorio (`..\Darkest Laboratorio\investigacion\AUDITORIA-20261016.md`).

**DIARIO (historico; lo vigente es el bloque de arriba).** Los bloques van por orden de escritura, no de fecha: el
mas reciente es el del 16-oct-2026 09:35 y lo que ese bloque dice que «manda» queda superado por `CONTINUAR.md`.

Plan vigente entonces: `ARQUITECTURA-v2.md` seccion 6 (hitos H1 a H8, cada uno con su prueba automatica en el laboratorio) y
`docs\PLAN.json` (cada paquete lleva su `estado`). Estado a 2026-10-05 10:50: H0 hecho (pruebas de concepto en
Python: `docs\EXPERIMENTOS.md`, `docs\PLATAFORMA.md`); **H1 HECHO** (`src\DDCoop.Juego`: espejo de combate y
reparacion por trasplante entre dos juegos desde C#); **D1 HECHO** (demonio minimo, dos procesos se pasan la
partida); **revision adversarial HECHA** y aceptada (`ARQUITECTURA-v2.md` seccion 0, que manda sobre el resto);
experimentos X-1, X-3, X-5 y X-9 (mitad) MEDIDOS (`docs\EXPERIMENTOS.md`). **LO SIGUIENTE ES E2** (unir demonio
y juego: sus notas estan en el campo `notas` de E2 en `docs\PLAN.json`); NO LANZADO todavia por el limite de uso
(a las 10:48 la ventana de 5 horas iba al 66 % con el flujo del laboratorio aun en marcha; se renueva a las
13:50 hora local).

**2026-10-06 20:15 (sin juego).** Hechos y verificados por el orquestador sin lanzar el juego: **H4a** (mision
cooperativa fuera de combate en el demonio con dobles: token de lider, ordenes de mazmorra con sentido, acampada
con varios duenos, plazo de turno y re-retencion al detener; `docs\DISENO-MAZMORRA-COOP.md`,
`herramientas\e2e_h4_dobles\e2e_h4_dobles.ps1` = BIEN) y **H5a** (la App: `src\DDCoop.App.Logica\` + ventana
`src\DDCoop.App\` con Sala, Paridad, Reparto tipo Baldur's Gate 3, Expedicion, Campana y Diagnostico;
`docs\DISENO-APP.md`; `herramientas\e2e_h5a\e2e_h5a.ps1` = BIEN con cuatro jugadores y el juego de mentira).
Solucion entera: **773 pruebas pasan, 5 omitidas** (las de juego real), 0 fallan. Textos propuestos para la
seccion 4 y para PLAN.json: `DISENO-MAZMORRA-COOP.md` seccion 13 y `DISENO-APP.md` seccion 10 (sin aplicar).
Lo que queda (H4b mision con juego real, H5b App con juego real, modo manual, pueblo, gemelas, auditoria, X-8 con
un amigo) NECESITA lanzar el juego: espera a que el dueno resuelva lo del antivirus.

**2026-10-06 por la tarde (sin juego: el antivirus sigue en manos del dueno).** (1) **V3 HECHA**: revision
independiente EN FRIO del combate cooperativo (`docs\REVISION-H3-20261006.md`): compila limpio, 690 pruebas
pasan / 5 omitidas; coordinador, cortacircuitos, modelo de hilos y los dos defectos de V2 bien resueltos; NINGUN
defecto grave. Huecos MEDIOS: la via de PAUSA es inerte en el juego real (`JuegoReal.AlCambiarPausa` nunca se
dispara: es de H4b) y el turno no tiene plazo (se paso a H4a junto con re-retener la entrada al detener). Lo
nuclear (determinismo real del resumen y de la huella entre dos juegos, sellado en memoria, aplicacion por
sintesis, reparacion real) NO es verificable en frio: descansa en las pasadas medidas de `e2e_h3`. (2) **H4a EN
CURSO** (un agente Opus): mision cooperativa fuera de combate en el demonio con dobles (token de lider, ordenes de
mazmorra con sentido, acampada con varios duenos, plazo de turno), `docs\DISENO-MAZMORRA-COOP.md`,
`herramientas\e2e_h4_dobles\`. Su parte con el juego real (H4b) espera al antivirus. **H4a HECHO a las 19:25**
y verificado por el orquestador a las 19:28: 707 pruebas pasan / 5 omitidas / 0 fallan;
`herramientas\e2e_h4_dobles\e2e_h4_dobles.ps1` = BIEN (18 ordenes de mazmorra identicas en los dos demonios,
barreras iguales en 19 puntos, acampada decidida por el dueno de cada heroe). Tambien cerrados con dobles los dos
huecos de V3 en el coordinador (plazo de turno y de lider: aviso a los 60 s y cesion al Guardian a los 180 s;
re-retener la entrada al detener). Diseno, lista para H4b y texto para la seccion 4: `docs\DISENO-MAZMORRA-COOP.md`
(secciones 9 y 13). Siguiente sin juego: H5a (la App).

**ESTADO 16-oct-2026 09:35.** Carpetas movidas a `TRABAJOS GENERATIVOS\Juegos\Darkest
Dungeon\` (regla 11 del laboratorio). H4b VERIFICADO DE FORMA INDEPENDIENTE por el orquestador: MEDIDO 16-oct-2026
09:28, `powershell -NoProfile -ExecutionPolicy Bypass -File herramientas\e2e_h4\e2e_h4.ps1 -Pasadas 1` -> `RESULTADO:
BIEN (1 de 1 pasadas)`, 52 comprobaciones y 0 fallos, 625/625 tiradas y 1370/1370 sucesos iguales, reparacion
21,7 s, nada vivo, huella real intacta (`ejecuciones\20261016-092831-derivar`). Solucion: 811 pasan, 0 fallan, 5
omitidas. **H4c (acampada, objeto, trampa, hambre, antorcha, andar, volver, puerta) VERIFICADO DE FORMA
INDEPENDIENTE** por el orquestador: MEDIDO 16-oct-2026 13:20, `powershell -NoProfile -ExecutionPolicy Bypass -File
herramientas\e2e_h4\e2e_h4b.ps1 -Pasadas 1` -> `RESULTADO: BIEN (1 de 1 pasadas)`, codigo 0; 19 ordenes de lider, 12
acciones de combate, acampada con 4 habilidades, 826/826 tiradas y 1199/1199 sucesos iguales, contadores de guid
34/34; desincronizacion provocada (rules de J2, seq 3) detectada en su barrera y reparada en 21,2 s, sin falsos
positivos ni negativos; nada vivo y huella real intacta (`ejecuciones\20261016-131950-media-derivar`). Solucion: 832
pasan, 0 fallan, 5 omitidas. Gemelas largas del laboratorio TERMINADAS (`..\Darkest Laboratorio\investigacion\gemelas\
INFORME.md`): misiones enteras identicas sellando; pueblo a la vez por edificios distintos SI da la misma partida
replicando solo acciones confirmadas; el avance de semana sale igual si el mapa viaja como dato. EN CURSO: la App
(nombres, actividad en vivo, unirse por IP o LAN, instalador que encuentra el juego). El bloque de abajo sigue
valiendo en lo demas.
**App H5c HECHA y VERIFICADA por el orquestador** (MEDIDO 16-oct-2026 13:34): nombres con etiqueta J1..J4 en todas
partes, pestana Actividad en lenguaje llano, unirse por IP, por codigo corto o buscando en la red local (UDP 34334;
`herramientas\e2e_descubrimiento\e2e_descubrimiento.ps1` -> `RESULTADO: BIEN`, el buscador ve la partida en la IP de
ZeroTier de este PC con su nombre y 2/4 jugadores), e instalador `src\DDCoop.Instalador` (`detectar` encontro
`D:\SteamLibrary\steamapps\common\DarkestDungeon` en solo lectura; no reparte el juego). Solucion: 875 pasan, 0
fallan, 5 omitidas. Detalle: `docs\DISENO-APP.md` 0.c. PENDIENTE: que la App arranque el juego real (H5b), el
diseno visual de la App (encargo en `docs\ENCARGO-DISENO-APP.md`, para `/design`), y la prueba entre dos PCs (X-8).

**ESTADO 2026-10-07 02:00 (parado entonces por el LIMITE DE USO de la ventana de 5 horas).**
- **H4b (mision cooperativa en DOS juegos reales)**: `herramientas\e2e_h4\e2e_h4.ps1 -Pasadas 3` = BIEN 3 de 3 segun
  su autor (01:16-01:37; 625/625 tiradas y 1370/1370 sucesos iguales; reparacion 26-30 s), y `e2e_h3` sigue BIEN.
  OJO: la pasada INDEPENDIENTE del orquestador de las 00:58 (antes de los arreglos) FALLO (desincronizacion de
  `presentacion` no provocada y escombros sin pergamino tras recargar); el autor corrigio las dos cosas (la
  barrera SELLA `presentacion` pero ya no la COMPARA; receta de escombros tras recargar) y NADIE independiente ha
  repetido la pasada despues. PRIMERO al retomar: `e2e_h4.ps1 -Pasadas 1` por alguien que no sea el autor, mejor
  con la memoria apretada (compromiso ~90 %). Detalle: `docs\DISENO-MAZMORRA-COOP.md` 0.0 y 13.b (texto para la
  seccion 4 de este fichero, sin aplicar); `docs\DISENO-EXPEDICION.md` 8.1. Prueba intermitente vista una vez en
  `DDCoop.Juego.Pruebas` (sospecha: `ProcesoJuegoPruebas.LanzarAplicaDirectorioYUserProfile`). Solucion: 811 pasan.
  ARREGLADA el 20-oct-2026: era esa prueba. Su guion escribia `salida.txt` en dos veces y la prueba lo leia en cuanto
  existia (`IndexOutOfRange` en `lineas[1]`; reproducido siempre con 1 s de pausa entre las dos escrituras). Ahora
  escribe `salida.tmp` y lo renombra al final; la pausa se queda para que, si alguien vuelve a escribir directamente,
  falle siempre. 20 de 20 vueltas BIEN y `DDCoop.Juego.Pruebas` 96 pasan / 0 fallan / 5 omitidas
  (`src\tests\DDCoop.Juego.Pruebas\ProcesoJuegoPruebas.cs`; original en `respaldos\prueba-intermitente-20261020\`).
- **Modo manual acreditado en el juego** (dos ventanas, 3 turnos): `herramientas\probar\probar_combate.ps1`.
- **Pueblo del laboratorio** entregado (`..\Darkest Laboratorio\pueblo.py`, 23 de 24; falta repetir a 24 de 24).
- **QUEDA**: verificacion independiente de H4b; en el laboratorio las gemelas largas (X-6 pueblo a la vez y X-9) y
  la auditoria final; H5b (la App con el juego real); acampada y objetos fuera de combate en cooperativo; X-4
  (mods del dueno, con su visto bueno); X-8 (prueba con un amigo por ZeroTier); y la carga del agente sin
  inyeccion para las maquinas de los amigos (decision pendiente).

**ANTIVIRUS RESUELTO POR EL DUENO EL 2026-10-06 (~22:30): ya se puede lanzar el juego.** Restauro los cinco
ejecutables (huella real intacta) y anadio la excepcion de Defender sobre la carpeta del laboratorio. El incidente
del 2026-10-05 queda como historial (bloque de `..\Darkest Laboratorio\AGENTS.md`). RIESGO DE PRODUCTO que sigue
en pie para las maquinas de los amigos (era el S-1 de la revision): la forma de cargar el agente en el juego es la
que el antivirus marco; en otra maquina habria que repetir la excepcion o, mejor, cargar el agente de otra forma
(DECISION PENDIENTE, abajo). Pero en la maquina del dueno YA NO bloquea. Estado del trabajo en ese momento:
- **Modo manual** (`herramientas\probar\probar_combate.ps1`, `herramientas\e2e_h3\Conductor\Manual.cs`, opcion
  `--juego-entrada` y orden `heroes` del demonio): ESCRITO, compila, 690 pruebas sin juego; NO acreditado en el
  juego (la unica pasada murio a los 30 s por el antivirus). Hoy se niega a empezar porque falta el ejecutable.
- **Pueblo** del laboratorio: el agente fue PARADO por el orquestador a las 20:48 (su juego habia caido a las
  20:40); puede haber trabajo parcial en `..\Darkest Laboratorio\guiones\pueblo_*.py` e `investigacion\pueblo\`.
- H2 y H3' (hechos y medidos antes de las 20:40) NO se pueden volver a ejecutar hasta que haya ejecutables.
- **RIESGO DE PRODUCTO que esto destapa (era el S-1 de la revision):** la forma de meter el agente en el juego
  (escribir memoria de otro proceso + hilo remoto + .NET dentro + parche de codigo) es justo lo que vigila el
  antivirus; en casa de los amigos pasaria igual. SIGUIENTE PASO DE PLATAFORMA propuesto `[DECISION PENDIENTE]`:
  que el juego cargue el agente EL SOLO al arrancar con una DLL de paso (p. ej. `dbghelp.dll`, de la que el
  juego solo importa `MiniDumpWriteDump`) puesta en la RAIZ ESPEJO (nunca en la carpeta real), sin hilo remoto ni
  escritura entre procesos. Sin compilador de C/C++ hay que construir ese PE a mano (como el saltador de 74
  bytes) o pedir permiso al dueno para instalar un compilador. No esta empezado.
- Uso semanal a las 20:13: 86 % (se renueva el 2026-10-06 hacia las 11:00).

**ESTADO A LAS 19:45 DEL 2026-10-05 (manda sobre el bloque de abajo).** Los dos flujos de la tarde se cortaron a
las 19:25 por el limite de uso de la ventana de 5 horas. ENTREGADO Y VERIFICADO antes del corte: **E2 / H2**
(demonio + juego real; `herramientas\e2e_h2\e2e_h2.ps1`; aprobado por un verificador independiente con 2 defectos
medios y 5 leves), **E3a** (expedicion por decisiones con dobles; 673 pruebas; `herramientas\e2e_h3_dobles\`), y
en el laboratorio la **integracion**, la **verificacion en vivo** (`investigacion\re\vivo-verificado.json`: a
quien le toca y la decision del jugador, leidos de memoria) y **mazmorra** (`mazmorra.py`, 43 de 43). Sus
informes completos: `docs\informes-flujo-h2-h3-20261005.json` y
`..\Darkest Laboratorio\investigacion\informes-flujo-resto-20261005.json`. **E3b / H3' HECHO a las 20:10**
(combate cooperativo en dos juegos reales): `herramientas\e2e_h3\e2e_h3.ps1 -Pasadas 3` = BIEN 3 de 3 segun su
autor, y el orquestador repitio UNA pasada a las 20:13: BIEN, 51 comprobaciones y 0 fallos, 83 de 83 tiradas y
355 de 355 sucesos identicos, desincronizacion provocada detectada y reparada en 24,8 s, victoria en los dos,
nada vivo y huella real intacta. Funcionan en cooperativo: habilidad sobre monstruo, sobre aliado, sobre uno
mismo, en area y pasar; NO: mover, objeto, retirada. Leer `docs\DISENO-EXPEDICION.md` 0.0, 14.4, 14.6 y 14.7.
EN CURSO desde las 20:20 (un agente cada uno): un MODO MANUAL para que el dueno juegue ese combate con el raton
en dos ventanas (`herramientas\probar\`), y el apartado **pueblo** del laboratorio. SIN HACER: la verificacion
independiente de H3 (V3: casos adversos; el camino feliz si esta repetido), y en el laboratorio
**pueblo** (no existe `pueblo.py`), **gemelas largas** (con X-6 y X-9) y la **auditoria**; sus encargos estan
escritos en el guion `laboratorio-dd1-resto-wf_6f699075-c90.js` (NO reanudar ese flujo: lanzar cada etapa como
agente suelto o en un flujo nuevo, pasandole los informes por fichero). **LIMITE QUE MANDA: el uso SEMANAL iba al
84 % a las 19:42 y se renueva el 2026-10-06 hacia las 11:00**; una tarde con dos flujos en paralelo gasto un 29 %
semanal (unos 5 millones de tokens de agentes). Hasta la renovacion: UNA etapa cada vez, mirando `get_usage`
antes de cada lanzamiento, y parar en limpio si pasa del 93 %. El hallazgo de E2 que cambia el diseno: salir al
menu e instalar NO vale si la partida es de otra clase (pueblo -> mazmorra); el invitado CIERRA el juego, instala
y lo RELANZA (18-25 s).

**(Bloque anterior, de las 14:50) EN MARCHA desde el 2026-10-05 14:50 (el dueno dio via libre con la ventana de uso renovada): DOS flujos a la
vez, cada uno con UN agente Opus por etapa.** Carpeta de guiones y diarios:
`%USERPROFILE%\.claude\projects\...` (los guiones en `C--Users-<usuario>-Desktop-TRABAJOS-GENERATIVOS[-Darkest-Laboratorio]\df1878b3-78fb-4d25-a523-de1be44e1675\workflows\scripts\`;
los diarios en `C--Users-<usuario>-Desktop-TRABAJOS-GENERATIVOS\df1878b3-...\subagents\workflows\<run>\journal.jsonl`).
- **Flujo del MOD** `ddcoop-h2-h3` (run `wf_9d5be4d1-8e9`, guion `ddcoop-h2-h3-wf_9d5be4d1-8e9.js`): E2 (unir
  demonio y juego; aceptacion `herramientas\e2e_h2\`) -> V2 (verificador independiente; una vuelta de correccion
  si no aprueba) -> E3a (expedicion por decisiones en el demonio, con dobles; `docs\DISENO-EXPEDICION.md`,
  `herramientas\e2e_h3_dobles\`) -> E3b (porteria por zonas, captura y aplicacion, reparacion; dos juegos reales;
  `herramientas\e2e_h3\`) -> V3. Usa las instancias P y Q.
- **Flujo del LABORATORIO** `laboratorio-dd1-resto` (run `wf_6f699075-c90`, guion
  `laboratorio-dd1-resto-wf_6f699075-c90.js`): integracion de lo entregado -> verificacion en vivo de la
  ingenieria inversa (deja `..\Darkest Laboratorio\investigacion\re\vivo-verificado.json`, que E3b espera) ->
  mazmorra -> pueblo -> gemelas largas y experimentos X-6 y X-9 -> auditoria. Usa las instancias A y B. El
  apartado de MODS queda aplazado por el dueno. Los informes de lo ya entregado (opciones, combate, ingenieria
  inversa) estan en `..\Darkest Laboratorio\investigacion\informes-flujo-20261005.json`.
- Si se cortan: reanudar cada uno con `Workflow({scriptPath: <su guion>, resumeFromRunId: <su run>})` SIN
  cambiar el orden de las llamadas (la reanudacion compara por POSICION: ver la nota de abajo). El flujo viejo
  `laboratorio-dd1-completo` (`wf_630392be-8bf`) esta ABANDONADO: no reanudarlo.
- TRAMPA PISADA (14:40): al reanudar un flujo con ramas en paralelo, una llamada ya hecha se resolvio al
  instante y cambio el ORDEN de emision de las demas; como la reanudacion reutiliza solo el PREFIJO de llamadas
  en el mismo orden, repitio en vivo tres agentes ya entregados (combate y dos de ingenieria inversa) durante
  seis minutos antes de pararlo. Esa repeticion toco `..\Darkest Laboratorio\combate.py` (la etapa de
  integracion lo revisa y debe volver a dar 58 de 58). Regla: para continuar un flujo con ramas en paralelo,
  escribir un flujo NUEVO con solo lo que falta y pasar lo ya hecho por fichero.
- Despues de estos dos flujos: H4' (mision cooperativa con testigo de lider; espera a `mazmorra.py` y a H3),
  la puerta X-4 (mods del dueno; necesita su visto bueno), H5 (App), H6-H7 (pueblo). (El traslado de carpetas
  ya se hizo el 16-oct-2026: ver la regla 11 del laboratorio.) REGLA DE GASTO: el dueno tiene limite de uso y ya se agoto una
vez con tres flujos a la vez: UN flujo grande a la vez y pocas ramas en paralelo; antes de lanzar mas, mirar el
uso (herramienta `get_usage` de la sesion).
