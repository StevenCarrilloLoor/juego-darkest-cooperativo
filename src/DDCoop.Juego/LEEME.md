# DDCoop.Juego

## [27-nov-2026] Port a la compilacion de Steam 26437048 — diario en `docs\PORT-26437048.md`

- `Compilaciones.SinSteam26437048`: segunda fila de la tabla (SHA-256 `21518d0d...`), con los numeros que el laboratorio
  saco por firma y midio en el juego real (`..\..\..\Darkest Laboratorio\investigacion\PORT-26437048.md` 2.1). La de
  25463639 se queda. Lo que cambia: todas las RVA; dentro de Actor, `id_heroe`, `guid_monstruo` y `mascara` (+0x70); los
  tres parches de 12 bytes con sus relativos recalculados. Pruebas: `CompilacionNuevaPruebas` (mismas claves en cada fila,
  parches que dicen lo que prometen, bytes de antes contra el ejecutable instalado y el viejo, leidos en solo lectura).
- `OpcionesDeLanzamiento.Entorno` / `EntornoGrafico`: `SHIM_MCCOMPAT=0x800000001` SOLO en el entorno del proceso del
  juego (trampa 42 del laboratorio: sin ella, en un portatil con la pantalla en la Intel, no pasa del fondo del menu).
- `Instalacion.CopiaVieja` / `RenovarCopia` (con `EjecutableViejo` / `RenovarEjecutable`, `SueltosViejos` y, desde el
  28-nov-2026, `CopiadosViejos`): la raiz espejo copia el ejecutable, las carpetas `_windows` y `_windowsnosteam` (con sus DLL)
  y los ficheros sueltos una vez y enlaza los datos; si Steam actualiza el juego, se ponen al dia el ejecutable, los sueltos
  (`svn_revision.txt` el 4-nov-2026) y cualquier fichero de esas dos carpetas que cambio o falta (sin entrar en enlaces ni
  salir de ellas; los `app.log*` no cuentan), y lo viejo se APARTA como `Darkest.exe.<build>`, `svn_revision.txt.<build>` o
  `SDL2.dll.<build>` (con `.<12 del SHA-256>` si el ejecutable ya estaba al dia; nunca se borra). Con el juego de esa raiz
  abierto (el exe o alguno de los que hay que cambiar sin poder abrirse para escribir) no toca nada (Windows SI deja renombrar
  un exe en marcha: se comprueba abriendolo para escribir). Lo usa `PreparacionDelJuego` (App e Instalar.bat). OJO (MEDIDO
  28-nov-2026 18:38): las raices A, P, Q y F del laboratorio tenian aun de la 25463639 los otros tres `Darkest.exe` (los de
  `_windows\win32`, `_windows\win64` y `_windowsnosteam\win32`, que el cooperativo no lanza). La primera App o `Instalar.bat`
  que prepara una de ellas los pone al dia y aparta los viejos (`Darkest.exe.<12 del SHA-256>`): F el 28-nov a las 19:46
  (`humo_app`) y P a las 19:48 (`e2e_paquete`, cuya comprobacion «la App de Ana ve el juego LISTO antes de abrirlo» FALLA esa
  primera vez porque la copia no lo estaba). A y Q siguen asi: Q se pondra al dia sola la proxima vez que la App de Beto de
  `e2e_h5b` la prepare (esa prueba solo exige «LISTO antes de abrirlo» a la de Ana, P, que ya lo esta).

## [H4c] Las ordenes de mazmorra que faltaban (2026-10-16) — seccion «H4c» al final

- Acampada (lena, racion, una habilidad por heroe decidida por su dueno, descanso, emboscada), objeto fuera de combate,
  trampa VISTA (desarmar / pisar) y oculta (pisada, tambien SIN narracion), andar hasta una baldosa, volver atras,
  puerta pasada del marco; tras cargar en la tregua se retoma la acampada. Diario y medidas: `docs\DISENO-MAZMORRA-COOP.md`
  seccion 0.00. Aceptacion: `herramientas\e2e_h4\e2e_h4b.ps1 -Pasadas 3` = BIEN 3 de 3 con DOS juegos reales
  (2026-10-16; acampada con dos duenos, objeto, trampa, hambre; 826/826 tiradas, 1199/1199 sucesos). `-Solo -Plan fin` y
  `-Solo -Plan trampa` (FIN y trampa VISTA) solo con UN juego.

## [H4b] La mision fuera de combate (2026-10-06 noche) — seccion «H4b» al final

- `Mazmorra.cs` (PURO), `OperacionesMazmorra.cs`, `JuegoEnMarchaMazmorra.cs`; cambios en `JuegoEnMarcha.cs`,
  `JuegoControlado.cs`, `Combate.cs` (ClaseDeParada 4..11) y `Compilaciones.cs` (x_grupo, luz). Contrato y diario:
  `docs\DISENO-MAZMORRA-COOP.md` secciones 0.0 y 9. Numeros medidos: seccion «H4b» al final de este fichero.

## Estado (2026-10-05 tarde, tras el paquete E2)

- **E3b (tarde-noche del 2026-10-05)**: `Combate.cs` (memoria del combate, formacion, resumen del tramo, geometria)
  y lo nuevo de `JuegoEnMarcha` (puntos, porteria por zonas, aplicar habilidad / pasar). Seccion «E3b» mas abajo.
  Sin juego: 59 pruebas OK (6 nuevas en `CombatePruebas.cs`), 5 omitidas.
  **ACEPTADO CON EL JUEGO REAL el 2026-10-05 20:03** `[MEDIDO]`: `herramientas\e2e_h3\e2e_h3.ps1 -Pasadas 3` ->
  `RESULTADO: BIEN (3 de 3 pasadas)`: combate entero en dos juegos (P y Q) con los heroes repartidos, 8 acciones por
  pasada (monstruo, cura sobre un aliado, uno mismo, area y pasar), clic -> aplicada en los dos juegos 295-297 ms de
  mediana, reparacion sola en 22,6-24,0 s. En este proyecto NO se ha tocado codigo en la reanudacion (los cambios
  fueron del demonio y del guion); numeros y lo que falta: `docs\DISENO-EXPEDICION.md` 14.4 y 14.7.

- Parte 1 (sin juego) y parte 2 (contra el juego real, instancias P y Q del laboratorio): HECHAS y probadas.
- **E2 (unido al demonio)**: este proyecto y sus pruebas estan DENTRO de `src\DDCoop.sln`; lo usa
  `DDCoop.Demonio\JuegoReal.cs` (la implementacion de `IJuego`) a traves de `IJuegoControlado`. Nuevo aqui:
  `Compilaciones.cs` (TABLA POR COMPILACION), `SeguimientoDePantalla.cs`, `JuegoControlado.cs` y `JuegoEnMarcha.cs`
  (`LanzadorCooperativo`). Seccion "E2: lanzador del cooperativo" mas abajo, con lo MEDIDO y dos trampas gordas.
- Sin juego: 53 pruebas OK, 5 omitidas (las de juego). Con juego (`DDCOOP_PRUEBAS_CON_JUEGO=1`): 5 de 5 OK el
  2026-10-05 por la manana (A-E); tras E2 NO se han vuelto a pasar (solo cambia de donde sale la RVA de `Rules`: de
  la tabla). Lo que E2 mide con juego esta en `herramientas\e2e_h2\`.
- Numeros y trampas: secciones "Probado contra el juego real" y "Trampas pisadas en el juego real".
- Pendiente: lo de "Lo que NO esta probado". Los cambios pedidos al agente estan HECHOS y medidos (al final).

Biblioteca del cooperativo que MANEJA el juego Darkest Dungeon 1 desde fuera (lanzador) y carga el agente
gestionado DENTRO del proceso del juego. Porte a C# (net9.0-windows, sin NuGet) de lo que en el laboratorio
hermano `..\..\..\Darkest Laboratorio` esta en Python: `lab.py`, `sdl_remoto.py`, `dentro.py`, `darkest.py`.
Los jugadores no tendran Python; esto si.

Sin dependencias de NuGet: solo la biblioteca estandar y Win32 por P/Invoke. El proyecto compila SOLO (no depende
de `src\Directory.Build.props`, que crea otro flujo: hay un `Directory.Build.props` vacio en esta carpeta para no
heredarlo; ver "Aislamiento" abajo).

## Que hace cada clase

| Clase | Responsabilidad | Equivalente en Python |
|---|---|---|
| `Instalacion` | Localiza el juego (ejecutable sin Steam, build de Steam, SHA-256), crea la RAIZ ESPEJO (enlaces `mklink /J` a los datos, copia de `_windows`/`_windowsnosteam`, `mods` vacio, ficheros sueltos copiados) y siembra la carpeta de USUARIO (`Documents\Darkest`, `AppData\Roaming`, `AppData\Local`, `persist.options.json`). Todo parametrizado: ninguna ruta del dueno en el codigo. | `lab.py` `raiz` / `preparar_usuario` |
| `ProcesoJuego` | Lanza el ejecutable con `CreateProcessW` (la primera ventana SIN activarse: `STARTUPINFO.wShowWindow = SW_SHOWNOACTIVATE`, que `Process.Start` no deja), directorio de trabajo = raiz, `USERPROFILE` cambiado solo para ese proceso, argumentos. Sabe si vive, encuentra su ventana principal y la cierra con WM_CLOSE. NUNCA mata. | `lab.py` `cmd_lanzar`, `ventana_de`, `cmd_cerrar` |
| `Inyector` | El "saltador" de 74 bytes: llama a cualquier funcion dentro de otro proceso (`Llamar`, hasta 8 argumentos, resultado de 64 bits); lista modulos y exportaciones; `CargarDll`; `CargarNet`/`CargarAgente` con hostfxr (initialize_for_runtime_config, get_runtime_delegate tipo 5, load_assembly_and_get_function_pointer con UNMANAGEDCALLERSONLY, llamada, close). | `dentro.py` `Dentro` |
| `ClienteAgente` | Cliente de la tuberia del agente (`Canal.cs`): `Ping`, `Estado`, `Leer`, `Escribir`, `Principal`, `Sdl`, `Secuencia`, `Bloquear`, `Entrada`, `Vistos`, `Foco`, `DarFoco`, `FocoFijo`, `RvaDeAzar`, `Azar`, `SellarAzar`, `Desinstalar`, con tiempos de espera y reconexion. | `dentro.py` `Agente` |
| `EntradaSdl` | Construye los `SDL_Event` de 56 bytes EXACTAMENTE como `sdl_remoto.py` (ventana, movimiento, boton, rueda, tecla, texto) y la tabla de teclas (scancode + keycode). Datos puros. | `sdl_remoto.py` (metodos de `Juego` que empaquetan) |
| `ICanalDeEventos`, `CanalPorHiloRemoto`, `CanalDePrueba` | Por donde se MANDAN los eventos. `CanalPorHiloRemoto` = hilo remoto a `SDL2.dll!SDL_PushEvent` (como hoy); la interfaz permite cambiarlo luego por el agente. `CanalDePrueba` solo los apunta. | `sdl_remoto.Juego.empujar` |
| `EmisorSdl` | Recetas sobre un canal: `Foco`, `Mover`, `Boton`, `Rueda`, `Tecla`, `Clic`, `Pulsar`, `Arrastrar`, `Texto` (con las pausas medidas). | `lab.Instancia.clic/arrastrar/tecla/texto` + `sdl_remoto.Juego` |
| `RegistroDelJuego` | Sigue `app.log` de forma incremental (lectura compartida, lineas a medias) y clasifica cada linea en un `Suceso` con `TipoSuceso` y campos (tirada, resiembra/lectura de semilla, cambio de estado de combate, posicion de actor, zona/baldosa, puerta, inicio de combate, derrota, muerte, probabilidad y tirada de acierto, entrada activa, narracion, botin, carga, ENET, opciones). Lo no reconocido: `Otro`. | `darkest.py`, `guiones\comparar_trazas.py`, AGENTS.md 3.4 |
| `Captura` | `PrintWindow(PW_CLIENTONLY | PW_RENDERFULLCONTENT)` a PNG; comparacion con plantilla por diferencia media por canal; carga de las plantillas del laboratorio (`.bin` = zlib de BGRA, `.json` con el rect). | `lab.py` `pixeles`, `guardar_png`, `diferencia`, plantillas |
| `RecetasSdl` | Las recetas como LISTAS de pasos (espera en ms + evento de 56 bytes): `Foco`, `Clic`, `Pulsar`, `Mantener`, `Texto`, `HabilidadSobreObjetivo` (la decision de combate: tecla 1..4 + clic). Para mandarlas enteras en una orden `secuencia`. | `plataforma_porteria.clic_propio`, `espejo_de_combate.aplicar_propio` |
| `CanalPorAgente` | `ICanalDeEventos` sobre `ClienteAgente`: `Empujar` = orden `sdl` (evento PROPIO, pasa la porteria); `Secuencia(pasos)` = UNA orden `secuencia` (los tiempos los pone el hilo principal del juego). | idem |
| `Trasplante` | La parte de ficheros de la reparacion: `DiscoQuieto` (esperar a que el juego deje de guardar), `Huella` (SHA-256 de una carpeta de partida) e `Instalar` (copia verificada a una carpeta provisional, lo que habia se APARTA, nunca se borra). | `guiones\resincronizar.py` |
| `Operaciones` | `Reparar(perfilBueno, perfilPropio, apartados, semillaBuena)` = salir al menu + `Trasplante.Instalar` + entrar + sellar `Rules`. Y el resto del alto nivel para el cooperativo: `EsperarMenu`, `Entrar(ranura)` sin pulsar a ciegas (plantillas `menu`/`ranuras`/`ranura1_ocupada`, reintento de la carta hasta `as_load_campaign`), `PasarCarga`, `SalirAlMenu` (plantilla `pausa`), `Recargar`, `EstadoDeCombate`, `Actores`, `PosicionEnPantalla` (ancla en el heroe de rango 1), `AplicarDecision(habilidad, guid)` verificada por `bs_turn_do_skill`, `EsperarTurno`, `Andar`, `AndarHasta`, `SalaActual`, `IrASala`, `Seguir`, `LeerAzarRules` / `SellarAzarRules` (por el agente, RVA `0x2AA4458`), `SaltarAsercion` (pantalla "Assert Failed": plantilla `assert` + ESC, dentro de `EsperarPlantilla` y `PasarCarga`). | `darkest.Partida`, `azar_en_memoria.py`, `saltar_aserciones.py` |
| `Compilaciones`, `Compilacion`, `ParcheDeCodigo` (E2) | LA TABLA POR COMPILACION: clave = SHA-256 del ejecutable; por fila, donde esta cada generador de azar (`rules`, `presentacion`, `anonimo`, `battle`) y los parches de codigo. `DeEjecutable(ruta)` lanza `CompilacionDesconocida` (con el SHA visto y los conocidos) si no esta: el lanzador SE NIEGA. `Compilacion.ConfiguracionDelAgente()` = lo que se pasa a `Entrada.Iniciar`. `Operaciones.RvaRules` ya NO es una constante: sale de aqui (parametro `compilacion` del constructor de `Operaciones`). | `azar_en_memoria.py`, `plataforma_azar.py`, `azar_ladridos.py` (los numeros) |
| `SeguimientoDePantalla` (E2) | Maquina de estados PURA sobre los `Suceso` del registro: `Pantalla` (Menu, Cargando, Pueblo, Mazmorra, Combate, Desconocida), zona, baldosa, estado de combate, `EntradaActiva`, `Actividad`, `Cargas`. Lo que el registro NO dice: la vuelta al menu (`Forzar`), la zona tras cargar, el dialogo de botin abierto, el Circus. | AGENTS.md del laboratorio 3.4 |
| `IJuegoControlado`, `SituacionDelJuego`, `PuntoDeReposo` (E2) | LA COSTURA con el demonio: un juego en marcha en operaciones sincronas (`Situacion`, `RetenerEntrada`, `EsperarReposo`, `SalirAlMenu`, `Entrar`, `LeerAzar`, `SellarAzar`, `IrASala`, `PrimeraAccionValida`, `Actores`, `Cerrar`). | — |
| `LecturaDeCombate`, `IFuenteDeCombate`, `FuenteDeCombatePorAgente` (E3b, `Combate.cs`) | LO QUE DICE LA MEMORIA del combate (orden `combate` del agente): estado `bs_*`, ronda, A QUIEN LE TOCA (heroe por id de plantel / monstruo por guid), habilidad elegida y objetivos. `EsperaOrdenDeHeroe(compilacion)` es la senal FIRME de «el juego espera al jugador» (estado de eleccion + el actor del turno, por indice y por puntero directo, es un heroe). `IFuenteDeCombate` es la COSTURA para cambiar de fuente sin tocar el resto. | `herramientas\re\vivo.py` (`Sonda`) |
| `SeguimientoDeCombate`, `ActorEnCombate` (E3b) | Maquina PURA sobre los `Suceso` del registro: FORMACION por bloques `RERANK-POS` con mascara de rangos y cadaveres (porte de `combate.Analisis`), contadores (`Turnos`, `Habilidades`, `TurnosSinHabilidad`, `Finales`, `Victorias`) para confirmar que una accion entro, y el RESUMEN DEL TRAMO (esquema 2). | `combate.py` (`Analisis`) |
| `GeometriaDeCombate` (E3b) | Donde se pulsa y que zona es cada punto, a cualquier ancho 16:9: puestos de heroes y monstruos SIN giro de camara (519, 415, 312, 208 / 761, 865, 968, 1072 a 1280; y = 400), iconos de habilidad, X de pasar, y las 13 zonas de la porteria. | `investigacion\interfaz\mapa_ui.py`, `combate.Combate.cx` |
| `ConfirmacionRetenida`, `PuntoVisto`, `ClaseDeParada`, `ObjetivoDeAccion`, `ResultadoDeAplicar` (E3b) | Datos de la costura con el demonio: lo que la porteria retuvo, el punto en que el juego se paro, a quien se senala y como fue una aplicacion. | — |
| `LanzadorCooperativo`, `OpcionesDeLanzamiento`, `JuegoEnMarcha` (E2) | `Lanzar`: comprueba (tabla, plantillas, agente), aparta el `app.log` anterior, lanza (`ProcesoJuego`), espera el menu, carga el agente con la configuracion de SU compilacion (`foco_fijo=1`), aplica los parches, comprueba que lee los tres generadores globales y devuelve un `JuegoEnMarcha` (implementa `IJuegoControlado`). Si falla con el juego abierto, lo cierra con WM_CLOSE. | `lab.py lanzar` + `dentro.py` + `darkest.arrancar` |

## Como se usa (ejemplo de flujo del lanzador)

```csharp
var inst = Instalacion.Localizar(@"D:\...\DarkestDungeon");     // ejecutable, build, SHA-256
inst.CrearRaizEspejo(@"C:\...\raices\A");                        // enlaces + copias
Instalacion.PrepararUsuario(@"C:\...\usuarios\A", plantillaOpciones);   // Documents\Darkest, opciones propias

using var juego = ProcesoJuego.Lanzar(inst.Ejecutable, @"C:\...\raices\A",
    new[] { "-enet_mp", "-randomseed", "12345", "-skipfeflowintro", "-window_pos", "6000", "200" },
    userProfile: @"C:\...\usuarios\A");
nint hwnd = juego.EsperarVentana();

using var canal = new CanalPorHiloRemoto(juego.Pid);            // o, mas adelante, el agente
var emisor = new EmisorSdl(canal, ventana: 1);
emisor.Foco();
emisor.Clic(640, 630);                                          // pulsar «Campana»

using var iny = new Inyector(juego.Pid);
iny.CargarAgente(@"...\DDCoop.Agente.dll", "ddcoop-A", @"...\agente.log");
using var agente = new ClienteAgente("ddcoop-A");
var estado = agente.Estado();                                   // gancho, hilo, base de Darkest.exe...

using var seguidor = new RegistroDelJuego.Seguidor(@"C:\...\raices\A\app.log");
foreach (var s in seguidor.LeerNuevos()) { /* reaccionar a tiradas y sucesos */ }

var (ruta, hecho) = Captura.GuardarVentana(hwnd, "captura.png");
juego.CierreNormal();                                           // WM_CLOSE; nunca mata
```

## Pruebas

`tests\DDCoop.Juego.Pruebas` (xunit). SIN abrir el juego: 53 pruebas, todas en verde (las 5 de juego salen omitidas):

- **EntradaSdl**: vectores de oro generados por `vectores_sdl.py` (que usa el codigo real de `sdl_remoto.py`),
  comparados byte a byte (81 casos: foco, mover, botones, rueda, texto, escribir, clic, arrastrar y cada tecla).
- **RegistroDelJuego**: contra los registros reales `app-A.log` / `app-B.log`: 297 tiradas (Rules 253, Battle 43,
  anonimo 1) y 182 sucesos de juego, los mismos que `comparar_trazas.py`; mas seguimiento incremental con lineas
  a medias.
- **Instalacion**: raiz espejo sobre un juego SINTETICO en una carpeta temporal; siembra de usuario; y
  localizacion + hash del juego REAL (solo lectura; hasta el 27-nov-2026 exigia la build 25463639, ahora que su
  ejecutable este en la tabla y que el build del appmanifest sea el de su fila).
- **ProcesoJuego** y **Captura**: contra procesos de PEGA que abre y cierra la prueba (una ventana WinForms
  alojada por powershell; en Windows 11 notepad cede el proceso al de la Tienda y no sirve).
- **Inyector + agente**: contra `ping -n 120 127.0.0.1`, los mismos casos que `python dentro.py --autoprueba`.
- **Recetas y agente**: `RecetasSdl` (tipos, coordenadas y esperas) y `ClienteAgente`/`CanalPorAgente` contra una
  tuberia de pega (`AgenteFalso`) que habla el protocolo de `Canal.cs`.
- **Compilaciones (E2)**: la fila del sin Steam 25463639 con sus numeros (y, desde el 27-nov-2026, la de 26437048:
  `CompilacionNuevaPruebas`); la configuracion del agente; el ejecutable de `raices\P` del laboratorio esta en la tabla
  y es el del juego instalado; con otro ejecutable `DeEjecutable` y `LanzadorCooperativo.Lanzar`
  se niegan sin abrir nada. Y el agente arrancado con esa configuracion en el proceso de pega dice `fijo=1`.
- **Seguimiento (E2)**: la secuencia de pantallas del registro real de la gemela A, lineas reales de la prueba E
  (salir de la incursion, volver a entrar a mitad de un combate) y la tabla de puntos de reposo.

Compilar y probar (memoria del PC justa: antes, `python "..\..\..\Darkest Laboratorio\lab.py" memoria`):

```
dotnet build src\DDCoop.Juego\DDCoop.Juego.csproj -c Release -nodeReuse:false -p:UseSharedCompilation=false
dotnet test  src\tests\DDCoop.Juego.Pruebas\DDCoop.Juego.Pruebas.csproj -c Release -nodeReuse:false -p:UseSharedCompilation=false
```

## Probado contra el juego real [MEDIDO 2026-10-05, build 25463639, campana del laboratorio SIN mods]

`tests\DDCoop.Juego.Pruebas\JuegoRealPruebas.cs`. Solo corren con `DDCOOP_PRUEBAS_CON_JUEGO=1` (sin ella salen
como omitidas). Lanzan con `ProcesoJuego` el ejecutable sin Steam de `Darkest Laboratorio\raices\P` (y `Q`) con
`USERPROFILE = usuarios\P`, ventana fuera de pantalla y sin activar, `-randomseed 12345 -skipfeflowintro -enet_mp
-window_pos 6000 200`; escriben `instancia.json` como `lab.py lanzar`; ponen ellas la guarda de memoria (`lab.py
memoria`; la tercera instancia viva exige 10 GB y compromiso < 90 %); cierran con WM_CLOSE y comprueban la huella
de las partidas reales (`e3886ab2...`). Evidencia (JSON por pasada): `tests\DDCoop.Juego.Pruebas\evidencia\`.

```
$env:DDCOOP_PRUEBAS_CON_JUEGO = "1"      # una a una (comparten P y Q; la C y la D duran 2-3 min)
dotnet test src\tests\DDCoop.Juego.Pruebas\DDCoop.Juego.Pruebas.csproj -c Release --filter "FullyQualifiedName~JuegoRealPruebas.A_"
```

| Prueba | Que demuestra | Numeros de la pasada buena |
|---|---|---|
| `A_AgenteConGanchoYPorteria` (porte de `plataforma_en_juego.py` + `plataforma_porteria.py`) | `ProcesoJuego` + `Inyector.CargarAgente` dentro de `Darkest.exe` (Iniciar = 1, con gancho); trabajo en el hilo de la ventana; `Leer` da `MZ` en la base; porteria abierta deja pasar al jugador (`CanalPorHiloRemoto`), cerrada lo anula y lo anota (`Vistos`), y lo PROPIO pasa (`CanalPorAgente`, receta entera en una `secuencia`); cierre normal. | 18,9 s en total; lanzar -> menu -> agente 5,2 s; 1697 llamadas al gancho por segundo; 6 propios, 6 anulados; 0 fallos; huella intacta. |
| `B_LeerYSellarElAzarRules` (porte de `azar_en_memoria.py`) | `Entrar` (instantanea `ruinas-entrada`); `LeerAzarRules` por el agente = la semilla que dice el registro; `SellarAzarRules(1234567)`; `IrASala(0,-1)` y las tiradas siguientes cumplen Park-Miller. | 63 s; `Entrar` 30,3 s; leida 163898678 = registro; primera tirada tras sellar 1422014746 = 1234567 x 16807 mod (2^31-1); 33 tiradas seguidas en cadena. |
| `C_EspejoDeCombate` (porte de `espejo_de_combate.py`) | DOS juegos (P y Q), agente dentro y porteria cerrada: el jugador actua solo en P, la porteria se lo traga, se interpreta la intencion de `Vistos`, se sella `Rules` de Q con el de P y `AplicarDecision` aplica lo mismo en los dos. | 154,9 s; 5 acciones; **86 tiradas y 328 sucesos IDENTICOS** (los mismos numeros que el guion en Python), iguales tambien turno a turno; victoria en las dos; 54 eventos del jugador anulados en P; 0 fallos del gancho. |
| `D_EspejoDeCombateConPerturbacionYSellado` (`--perturbar`) | Igual, escribiendo basura (77700x) en el `Rules` de Q antes de cada accion: el sellado lo corrige. | 100,7 s; 9 perturbaciones reales (el azar de Q no coincidia antes de sellar en las 5 acciones); 86 tiradas y 328 sucesos identicos; victoria en las dos. |

| `E_ReparacionPorTrasplanteEnCombate` (porte de `resincronizar.py --en-combate`; anadida por el orquestador) | P avanza SOLA (sala de encima y dos acciones de su combate); Q sigue en la entrada. `Trasplante.DiscoQuieto` + `Operaciones.Reparar`: Q sale al menu (`SalirAlMenu`, primera vez ejecutado contra el juego), recibe la partida de P (la suya queda en `usuarios\Q\anteriores\`), vuelve a entrar y se sella su `Rules` con el de P. P no recarga. Despues las dos terminan el combate con las mismas decisiones. | 118,7 s en total; **reparacion 23,6 s**; copia identica (misma huella); Q entra en `bs_turn_select_skill` con los mismos 6 actores (un cadaver y un esqueleto); 3 acciones despues, **49 tiradas y 184 sucesos IDENTICOS**, victoria en las dos; 0 fallos del gancho; 0 aserciones. Una pasada, a la primera. |

Intentos fallidos antes de las pasadas buenas (cada uno dejo una correccion, ver trampas): A dos veces, C dos veces.
En todos los fallos P y Q se cerraron solas con WM_CLOSE y la huella real no cambio.

## Trampas pisadas en el juego real (2026-10-05)

1. **PPP**: con la pantalla escalada (150 %), un proceso que no se declara consciente de PPP ve la ventana de
   1280x720 como 853x480: ni plantillas ni captura cuadran. `lab.py` hace `SetProcessDpiAwareness(2)`; aqui
   `Nativo.AmbitoPpp` (por HILO, no cambia el proceso anfitrion) envuelve `Captura.Pixeles` y la busqueda de ventana.
2. **Foco**: si Windows le quita el foco real a la ventana (dos instancias que arrancan a la vez, otro flujo que
   lanza la suya), el juego deja de atender la entrada hasta el siguiente FOCUS_GAINED: un espacio en la pantalla
   de carga se perdio 70 s seguidos y un `esc` en la pantalla de ranuras. `Operaciones` antepone los dos eventos
   de `RecetasSdl.Foco` a CADA receta (`ConFoco`), no una vez por conexion.
   [MEDIDO despues, `..\..\..\Darkest Laboratorio\guiones\plataforma_foco.py`, 2026-10-05: tras un
   `SDL_WINDOWEVENT_FOCUS_LOST` el juego ignora las TECLAS **y tambien los CLICS** propios (en el menu y en
   ranuras); con `foco dar` vuelven a entrar; "raton fuera" (`LEAVE`) no afecta a ninguno. Solucion de raiz en el
   agente: `foco fijo 1` (`ClienteAgente.FocoFijo(true)` o `foco_fijo=1` al iniciar) anula las perdidas de foco
   ajenas, y la tecla entra pese a la perdida. `ConFoco` puede quedarse como cinturon ademas de los tirantes.]
3. **Mapa recien entrado**: al aceptar entrada la mazmorra (`m_IsInputActive=1`) el mapa aun no esta pintado;
   pulsar `tab` entonces lo esconde. `IrASala` sondea `SalaActual` (dos lecturas iguales) antes de tocar `tab`.
4. **Pantalla de ranuras**: las cartas se pintan despues que la cabecera; un `esc` inmediato puede perderse. Las
   pruebas esperan a `ranura1_ocupada`/`ranura2_vacia` y solo repiten `esc` si la pantalla SIGUE siendo `ranuras`.
5. Sobrecargas con `params`: `Llamar(f, 0)` no debe poder confundirse con un plazo (por eso `Inyector.Llamar` es
   un solo metodo).

## Lo que NO esta probado (o esta probado a medias)

- Control `--perturbar --sin-sellar` (que la comparacion DETECTA la deriva): no portado; lo midio el guion en Python.
- `SaltarAsercion`: escrito, SIN ejecutar contra el juego (con la campana sin mods no sale ninguna asercion).
  `SalirAlMenu` + `Entrar` ya se ejecutan en la prueba E (son `Recargar` por dentro); `Recargar` como tal, no.
- Reparacion: solo a mitad de un combate y solo desde la mazmorra hacia la mazmorra; la partida buena se copia de
  una carpeta LOCAL (por red vendra como blob del demonio: paquete E2); falta la variante fuera de combate.
- `Entrar` solo con la ranura 1 y solo hacia una mazmorra (instantanea `ruinas-entrada`); no hacia el pueblo.
- Combate: solo habilidades 1..4 sobre monstruos (cadaveres incluidos); sin curas, mover, pasar ni objetos. El
  generador `Battle` no se sella (vive en el objeto del combate; no hizo falta en este combate).
- El "jugador" es simulado (eventos por hilo remoto) y los dos juegos los mueve la misma prueba: sin red.
- Una pasada buena de cada prueba, un combate corto (dos esqueletos). Los tiempos de `Entrar` van de 27 a 83 s
  segun la carga del PC (y de la espera de la guarda de memoria).
- `EmisorSdl.Texto` / `RecetasSdl.Texto` en una casilla real; `Instalacion.CrearRaizEspejo` sobre el juego real
  (las raices P y Q son las del laboratorio); resoluciones distintas de 1280x720; ejecutable de Steam (no se usa).
- El `timestamp` de los eventos va a 0 (SDL_PushEvent lo pisa; la porteria compara sin el).

## Cambios pedidos al agente (`DDCoop.Agente`): HECHOS por el orquestador el 2026-10-05 y medidos en el juego

Evidencia: `..\..\..\Darkest Laboratorio\evidencia\20261005\plataforma_foco-P.jsonl` (todas las pruebas bien) y
`plataforma_porteria-P-agente-nuevo.jsonl` (12 de 12 con el agente nuevo). Originales en
`..\..\respaldos\agente-20261005-0930\`.

1. HECHO. `Nuestros` solo apunta lo que `Examinar` retira (entrada y ventana), y `Examinar` retira tambien los
   de ventana propios. `entrada` dice ahora `sin_leer=N` [MEDIDO: 40 eventos de ventana propios, `sin_leer=0`].
2. HECHO. Orden `foco` (estado y contadores de los eventos de foco AJENOS y propios), `foco dar`, `foco fijo 0|1`
   y lineas `foco:` con hora en el registro del agente por cada evento de foco ajeno. En el cliente:
   `Foco()`, `DarFoco()`, `FocoFijo(bool)`.
3. HECHO. La espera de cada paso de `secuencia` cuenta desde que ENTRO el anterior, no desde la orden [MEDIDO con
   la orden de pruebas `dormir 1500` (para el hilo principal como una carga): el clic y la tecla mandados en
   medio del paron entran al volver. No se comparo contra el agente antiguo en la misma prueba].
4. HECHO (el azar; el tamano de ventana no). `azar`, `azar N` (sella desde el hilo principal y devuelve la
   anterior), `azar rva HEX` y `rules=HEX` al iniciar: la RVA la sigue poniendo el lanzador, pero ya no hace
   falta calcular direcciones fuera. En el cliente: `RvaDeAzar`, `Azar()`, `SellarAzar`. `Operaciones`
   sigue usando `Leer`/`Escribir` (funciona); pasarla a las ordenes nuevas queda para el paquete E3.

## E2: lanzador del cooperativo y lo MEDIDO al unirlo al demonio (2026-10-05)

```csharp
var opciones = new OpcionesDeLanzamiento {
    Raiz = @"...\raices\P", Usuario = @"...\usuarios\P", Plantillas = @"...\plantillas",
    AgenteDll = @"...\DDCoop.Agente\bin\Release\net9.0\DDCoop.Agente.dll",
    Semilla = 12345, PosicionDeVentana = (6000, 200) };
using JuegoEnMarcha juego = LanzadorCooperativo.Lanzar(opciones, Console.WriteLine);   // se niega si el exe no esta en la tabla
juego.Entrar(180000, default);                           // entra en la ranura y espera a que la escena se asiente
PuntoDeReposo p = juego.EsperarReposo(60000, default);   // reposo + entrada retenida + disco quieto + generadores
juego.SellarAzar(p.Azar); juego.RetenerEntrada(false);
juego.Cerrar(30000);                                     // WM_CLOSE; nunca mata
```

Quien lo usa de verdad es el demonio: `DDCoop.Demonio\JuegoReal.cs` (hilos, plazos, `IJuego`); orden de arranque y
todo lo demas en `docs\DISENO-DEMONIO.md` seccion 15.

`[MEDIDO]` con `herramientas\e2e_h2\e2e_h2.ps1` (dos demonios, cada uno con su juego: P y Q):

- Lanzar -> menu -> agente dentro con parche aplicado: **4,2 a 5,0 s** (todas las pasadas). `Entrar` en
  `ruinas-entrada`: 13,7 a 19,0 s; en el pueblo de `pueblo-semana1`: 12,7 y 16,0 s (`Entrar` hacia el PUEBLO, antes
  sin probar). Trasplante entero del invitado (cerrar, instalar, relanzar, entrar, sellar): 18,3 / 20,4 / 19,4 /
  23,2 / 24,9 / 19,7 / 20,5 / 22,1 / 21,2 s.
- **TRAMPA 6 (gorda): el juego guarda EN MEMORIA la cabecera de la campana y no adopta una carpeta cambiada por
  debajo.** Con Q arrancado con una partida de pueblo, en el menu (sin haber entrado nunca) se le cambio la carpeta
  por una partida de mazmorra: al entrar cargo el PUEBLO (`TownController: m_IsInputActive=1`), reescribio
  `persist.game.json` sin incursion y QUITO del disco `persist.raid.json`, `persist.map.json` y
  `persist.loading_screen.json`. Lo mismo con Q que habia entrado en su pueblo y salido al menu (`SalirAlMenu`).
  «Salir al menu, cambiar la carpeta y entrar» solo esta medido bien de mazmorra a mazmorra (prueba E). REMEDIO
  medido: CERRAR el juego (WM_CLOSE), cambiar la carpeta y volver a lanzarlo: entra donde dice la partida nueva
  (nueve de nueve). `JuegoEnMarcha.Entrar` lo vigila: si la carpeta trae `persist.raid.json` y el juego dice
  `TownController`, lanza `FalloNativo` («no ha adoptado la partida instalada»).
- **TRAMPA 7: el generador `battle` cuelga de la INCURSION, no del combate.** En la sala de entrada, sin combate,
  `[1158040]+4B90` ya existe y vale 98209 (todas las pasadas); en el menu y en el pueblo no existe. Asi que el conjunto
  de un anfitrion en mazmorra lleva siempre `battle`, y quien lo reciba tiene que estar en mazmorra para sellarlo.
- Cargar una partida SUBE sus contadores de estadisticas (`raid/stat_database`: `ROOM_VISITED` +1, y
  `MONSTER_ENCOUNTERED` +1 si aparece en un combate): la partida de quien acaba de cargar no es byte a byte la del
  que la publico, aunque el estado de juego coincida. Y quien carga a mitad de un combate no escribe el rango de
  combate de los heroes en `persist.roster.json` hasta su siguiente guardado de turno.
- El combate de la sala de encima de `ruinas-entrada`, lanzado por aqui (con el parche del ladrido y `foco_fijo`),
  salio IGUAL en todas las pasadas (seis): dos `skeleton_common_A` (guid 21 y 22), el grupo barajado (cruzado 1, medico 2,
  vestal 3, bandolero 4); la primera accion valida es la habilidad 3 sobre el 21, que muere SIN dejar cadaver, y
  queda `battle` = 967088002 y `rules` = 331157963. No se ha comparado con el combate de la prueba E (sin parche).
- `PrimeraAccionValida` solo sabe ATACAR (habilidad 1..4 sobre un monstruo): en ese combate, tras la primera accion
  le toca al bandolero en rango 4, que no llega al unico enemigo (rango 1), y devuelve null (tarda ~12 s en
  probarlo todo). Mover y pasar: `combate.py` del laboratorio; su porte es del paquete E3.

## E3b: el combate cooperativo sobre el juego real (2026-10-05, tarde)

Contrato y numeros: `docs\DISENO-EXPEDICION.md` secciones 9 y 14. Lo de aqui dentro:

```csharp
// (JuegoEnMarcha implementa lo nuevo de IJuegoControlado; quien lo llama de verdad es DDCoop.Demonio\JuegoReal.cs)
LecturaDeCombate m = juego.LeerCombate();              // memoria: m.Estado, m.DeTurno, m.Habilidad, m.Objetivos
bool espera = m.EsperaOrdenDeHeroe(juego.Compilacion); // senal firme de «turno de heroe»
PuntoVisto? p = juego.Sondear();                       // (periodico) ¿acaba de PARARSE en un punto nuevo? -> resumen del tramo
juego.FijarPorteria("captura", 7);                     // turno de H7: pasa elegir habilidad; se RETIENE lo que confirma
var retenido = juego.SacarConfirmaciones();            // zona pulsada + habilidad elegida en memoria en ese instante
var r = juego.AplicarHabilidad(7, 3, "incision", [new ObjetivoDeAccion(false, 21, 1)]);   // tecla 3 + clic en M21, verificado
var q = juego.AplicarPasar(2);                         // clic propio en la X del estandarte
```

- **Tabla por compilacion** (`Compilaciones.cs`): `Compilacion.Mapa` = direcciones del combate, SOLO las de
  `..\..\..\Darkest Laboratorio\investigacion\re\vivo-verificado.json` con estado `verificada` (estado `bs_*`
  `[1158040]+4B20`; turno actual `+4938` sobre el vector `+48B8`; actor directo `+4968`; ronda `+4940`; tablas
  virtuales `E5EFA0` / `E7D978`; id de plantel `Actor+130C`; guid `Actor+12B0`; habilidad `Actor+8E0`; objetivos
  `Actor+8F0`; mascara `Actor+1018`; aplicacion `2A35DB8`; arena `2A34C8B`). NO entra `Raid+4FB8` (refutada). Y los
  NUEVE parches «usar presentacion» verificados en vivo (antes solo el de andar). Viajan al agente en `Iniciar`
  (`mapa_NOMBRE=HEX`). Con una compilacion sin `Mapa`, `TieneCombate` es false y no hay expedicion.
- **Aplicar** (`JuegoEnMarcha.AplicarHabilidad` / `AplicarPasar`; porte de lo que este hito usa de
  `combate.Combate.habilidad` / `pasar`, cambiando la lectura de pantalla por la memoria verificada): (1) ANTES de
  tocar nada: la memoria dice que se espera a ESE heroe, y cada objetivo existe en la formacion del registro y esta
  en el rango que trae; (2) elige la ranura con su tecla (dos veces; a la tercera, clic en el icono) salvo que esa
  habilidad ya este elegida, y comprueba EN MEMORIA que lo elegido es el id pedido (si la ranura trae otra cosa, NO
  sigue); (3) clic propio sobre el objetivo (x del puesto, y = 400; un reintento) y espera `bs_turn_do_skill` en el
  registro (1,5 s); (4) lee la memoria: habilidad y objetivo EJECUTADOS = los pedidos (`Verificada`). Pasar: clic
  en la X y espera `bs_after_turn (from bs_turn_select_*)` sin `bs_turn_do_skill`. No espera al final del tramo.
- **Puntos** (`Sondear`): TurnoDeHeroe = memoria `EsperaOrdenDeHeroe` + el registro ya en estado de eleccion;
  FinDeCombate = `bs_none` tras un combate; Reposo = sala con entrada activa. Se entrega cuando dos sondeos seguidos
  ven lo mismo (misma clave, registro sin lineas nuevas, disco sin escrituras) y han pasado 300 ms
  (`CalmaDePuntoMs`) desde la ultima escritura de la partida. Cada punto, una vez; `PuntoVigente` dice si sigue ahi.
- **TRAMPA 8 `[MEDIDO 2026-10-05 19:22, e2e_h3]`: el juego a veces NO atiende la tecla de una ranura ENCENDIDA.**
  En una pasada la tecla `2` (`divine_grace`, vestal en el rango 3) y la `3` (`incision`, medico en el rango 2)
  pasaron la porteria (`pasados` +2) y la memoria siguio en `estado=29 habilidad=-`; en la pasada anterior, con la
  misma formacion, las dos entraron a la primera. No es el foco (el agente no apunto ninguna perdida) ni la porteria.
  El laboratorio ya lo habia visto sin agente (`combate.py` `_elegir`). Regla para TODO el que elija una habilidad,
  sea aplicando un commit (`AplicarHabilidad`: ya lo hacia) o haciendo de jugador en una prueba (el conductor de
  `e2e_h3`: desde la reanudacion): pulsar, LEER la memoria (`LeerCombate`: estado 30 y ESA habilidad), repetir la
  tecla, y a la tercera pulsar el icono; con nada elegido no se pulsa ningun objetivo. Un jugador de verdad hace lo
  mismo sin pensarlo (ve que el marco no se enciende y vuelve a pulsar). Causa `[SIN MEDIR]`.
- **Cierre (`DDCoop.Demonio\JuegoReal.CerrarAsync`, reanudacion de E3b)**: pasa siempre por la cola de trabajo y
  espera al relanzamiento en marcha; ya no puede quedar un `Darkest.exe` huerfano si el demonio sale a mitad de un
  trasplante (defecto 1 de la verificacion de H2). `IJuegoControlado.Cerrar` sigue siendo WM_CLOSE y esperar.
- **Lo que NO esta portado** (y lo dice al pedirlo): mover (tecla 5; ademas el destino no es legible en memoria),
  objetos, retirada, hoja de personaje; validar con las reglas del juego si un objetivo esta al alcance ANTES de
  pulsar (hoy un objetivo fuera de alcance se descubre porque el clic «no ejecuto nada»: `Aplicada` false en todos
  los juegos y el turno se concede otra vez); camara girada; resoluciones que no sean 16:9.

## El build: dentro de la solucion, con sus props propios (decision de E2)

- `DDCoop.Juego` y `tests\DDCoop.Juego.Pruebas` estan en `src\DDCoop.sln` desde E2 (anadidos A MANO al `.sln`:
  `dotnet sln add` del SDK 9 mete ademas las plataformas x64 y x86 en toda la solucion). `dotnet test src\DDCoop.sln`
  los compila y prueba con los demas; las pruebas con juego siguen omitidas sin `DDCOOP_PRUEBAS_CON_JUEGO=1`.
- Los dos `Directory.Build.props` VACIOS (aqui y en `tests\DDCoop.Juego.Pruebas\`) SE CONSERVAN: el de `src\` mete
  `using DDCoop.Nucleo...` globales y `InternalsVisibleTo` para todos, y este proyecto NO depende de `DDCoop.Nucleo`
  (es la biblioteca del juego; quien junta los dos mundos es `DDCoop.Demonio`). Sin ellos no compilaria.
- Se quito `<Platforms>x64</Platforms>` de los dos `.csproj` (se queda `<PlatformTarget>x64</PlatformTarget>`): con
  la lista de plataformas la solucion necesitaba una configuracion aparte y dos carpetas de salida.
- Las ordenes de antes siguen valiendo (`dotnet build/test` del `.csproj` suelto, `-c Release`).

## H4b: la mision cooperativa fuera de combate sobre el juego real (2026-10-06 noche)

Porte a C# de lo que este hito usa de `..\..\..\Darkest Laboratorio\mazmorra.py` (medido alli: `investigacion\mazmorra\INFORME.md`).
Quien lo usa es `DDCoop.Demonio\JuegoReal.cs` (despacho de ordenes, puntos, captura del lider). Contrato: seccion 9 de
`docs\DISENO-MAZMORRA-COOP.md`.

```csharp
juego.FijarLectorDeMapa(PartidaEnDisco.Mapa);               // el demonio pone el lector DSON del mapa (esta biblioteca no lo tiene)
var r = juego.AplicarOrdenDeMazmorra(new OrdenDeMazmorra("ir", "rooG"));   // clic en el mapa + andar hasta la parada siguiente
r = juego.AplicarOrdenDeMazmorra(new OrdenDeMazmorra("curio", "mano", "aqui"));
PuntoVisto? p = juego.Sondear();                            // CuriosidadPendiente, BotinPendiente, ObstaculoPendiente... o Reposo / Pueblo
juego.FijarPorteria("mazmorra", 0);                         // turno del LIDER: lista blanca de mazmorra en el agente
var (orden, porque) = juego.InterpretarConfirmacionDeMazmorra(c);   // lo que el lider confirmo en su juego
```

| Pieza | Que hace | De donde sale |
|---|---|---|
| `MapaDeMazmorra` (`Mazmorra.cs`) | Grafo de salas y pasillos, camino mas corto (anchura, vecinas por id), orden de MARCHA de un pasillo (al reves si se entra por el extremo `A`), `DesdeLaLlama(aqui, sala)` = desplazamiento del clic desde la llama del grupo (Δ`mappos` × 55/7 px, +4 en y) y su inversa `SalaEnElPunto` (interpretar el clic del lider), `HashDeNombre` (base 53, el de `curio_prop`/`trap`). | `mazmorra.Mapa`, `Mazmorra.punto_de_sala` |
| `InterfazDeMazmorra` | Rectangulos y puntos a 1280x720 (centro de los de `mapa_ui.py` pantalla `mazmorra`; `confirmar`, `resultados`), `Clasificar` (que pergamino hay: rotulo dorado + mano clara + X roja; el basico de hambre por su dibujo; mision por la plantilla `combate_mision_completa`), `Llama` (naranja del panel del mapa), `ZonasDeLaPorteria` (`c_*` confirma, `p_*` pasa). | `Mazmorra.ventana`, `llama`; INFORME mazmorra secciones 2 y 3 |
| `Operaciones` (`OperacionesMazmorra.cs`) | `ClicYAparcar` (clic + 150 ms quieto + raton aparcado: trampa 20), `TeclaMantenida`, `Ventana`/`VentanaFirme`/`EsperarVentana`/`EsperarQueSeVaya`, `Quieta`, `MostrarMapa`, `XDelGrupo` y `Luz` (orden `leer` del agente sobre `[raid]+0x294` / `+0x5F14`). | `Mazmorra.*`; `Compilacion.Mazmorra` |
| `JuegoEnMarcha` (`JuegoEnMarchaMazmorra.cs`) | `AplicarOrdenDeMazmorra` (ir, andar, puerta, curio, botin, obstaculo, hambre, trampa pisar, antorcha, fin, retirar; acampada y objeto: NO, con el porque): PRIMERO comprueba que el grupo esta en el punto que la orden resuelve; despues aplica por eventos propios y, si queda en un pasillo, SIGUE ANDANDO hasta la parada siguiente (porte de `recorrer`: combate, pergamino, curiosidad pendiente a centro−260, trampa pisada, puerta, sala). `ParadaDeMazmorra` (para `DondeEsta`). `InterpretarConfirmacionDeMazmorra`. | `recorrer`, `elegir_sala`, `abrir_curio`, `resolver_curio`, `botin`, `resolver_obstaculo`, `resolver_hambre`, `abandonar`, `resultados_hasta_pueblo` |

Reglas de las paradas (`DondeEsta` -> `ParadaDeMazmorra`): mientras se aplica una orden no hay parada; tras un combate
con botin se espera a ver el pergamino del botin (o 6 s) y se anuncia `FinDeCombate` con la MISMA clave que la parada
que queda (asi `PuntoVigente` sigue valiendo y no se anuncia dos veces); pergamino de curiosidad en un pasillo con
obstaculo en la baldosa (o narracion `obstacle`) = `ObstaculoPendiente`; `Otro` (rotulo sin botones) = en transito;
pasillo quieto junto a una curiosidad pendiente = `CuriosidadPendiente`; pasillo quieto sin nada = `Reposo` (tras
recargar a mitad de pasillo: el lider vuelve a mandar `ir <destino>`); pueblo = `Pueblo`. La calma de una parada de
mazmorra es 700 ms (los pergaminos entran con animacion). Una parada de mazmorra anunciada es tambien punto de
REPARACION (`EsperarReposo`): el juego guarda en cada baldosa.

Lo que NO esta portado (H4b; desde H4c YA SI: acampada, objetos fuera de combate, desarmar trampas, volver atras: ver
«H4c» abajo): objetos sobre una curiosidad (salvo la pala propuesta en los escombros), centrar o arrastrar el mapa
(mapas que no caben en el panel), «seguir» tras completar la mision, cerrar los avisos del pueblo.

**Medido en el juego real (H4b)** `[MEDIDO 2026-10-06/07]`: con UN juego (`herramientas\e2e_h4\e2e_h4.ps1 -Solo`) BIEN a
la primera; con DOS (`e2e_h4.ps1 -Pasadas 3`) BIEN 3 de 3: la mision rooH -> corH (sconce) -> rooG (combate +
tutorial_shovel) -> corG (escombros + combate) -> rooD -> retirada, 12 ordenes de lider y 19 acciones de combate por
pasada, 625/625 tiradas y 1370/1370 sucesos identicos entre los dos juegos, reparacion en un pasillo 33-38 s. Tiempos
de aplicar (los dos juegos, mediana de las pasadas buenas): `ir` de sala a parada siguiente 8,8-10,1 s (con relectura
de la llama tras un botin, 17-19 s); `curio` 2,5 s (pasillo) / 7,5-8,0 s (sala, completa); `botin` 4,7-4,9 s (y
12-13 s si sigue andando hasta la sala siguiente); `obstaculo pala` 9,0 s; `retirar` hasta el pueblo 16,8-17,5 s.
Trampas pisadas: (1) con el INVENTARIO a la vista la cifra naranja del monton de una casilla pasa por la llama
(`InterfazDeMazmorra.EnLaCifraDeUnaCasilla` la descarta) y el clic de la pestana del mapa no siempre entra justo tras
un botin (`IrASala` pulsa la pestana y relee la llama en cada intento). El generador `presentacion` diverge entre los
dos juegos por cosas que no son de juego (numero de arranques/paradas al andar, fotogramas pintados): desde el
2026-10-07 01:10 se SELLA pero la barrera NO lo compara (`ConjuntoDeAzar.SeComparaEnLaBarrera`; motivo y medida en
`docs\DISENO-EXPEDICION.md` 8.1). (2) Tras RECARGAR ante unos escombros no sale el pergamino, y ni `up` ni empujar a la
derecha lo sacan `[MEDIDO]`: `ObstaculoDelante` (content 4) los anuncia como `ObstaculoPendiente` «escombros delante
(sin pergamino)» y `AbrirObstaculo` RETROCEDE andando hasta x <= centro-480 (cruza el borde de baldosa: `Moved onto
areatile`) y vuelve a avanzar hasta que sale el pergamino (`Narration: entry type: obstacle`); despues aplica la pala.
Medido 11,3-11,7 s en cada juego, con UN juego y con DOS (`e2e_h4.ps1 -EnOrden 7`, reparacion delante de los
escombros).

## H4c: acampada, objeto, trampas vistas, andar, volver atras (2026-10-16)

Sin cambios de firma en `IJuegoControlado`: todo entra por `AplicarOrdenDeMazmorra` y por las paradas.

```csharp
juego.AplicarOrdenDeMazmorra(new OrdenDeMazmorra("acampar", Cantidad: 0));           // 0 = racion por defecto (4); -1 = no comer
juego.AplicarOrdenDeMazmorra(new OrdenDeMazmorra("campamento", Contenido: "encourage", Heroe: 1, Objetivo: 8));
juego.AplicarOrdenDeMazmorra(new OrdenDeMazmorra("campamento", Contenido: "pasar", Heroe: 2)); // el dueno no usa ninguna
juego.AplicarOrdenDeMazmorra(new OrdenDeMazmorra("descanso"));                       // vuelve tras levantarse (o la emboscada)
juego.AplicarOrdenDeMazmorra(new OrdenDeMazmorra("objeto", Contenido: "provision", Heroe: 8));
juego.AplicarOrdenDeMazmorra(new OrdenDeMazmorra("trampa", "desarmar"));             // o "pisar"
juego.AplicarOrdenDeMazmorra(new OrdenDeMazmorra("andar", Cantidad: 5));             // hasta ENTRAR en la baldosa 5 (la ultima: sin cruzar)
juego.AplicarOrdenDeMazmorra(new OrdenDeMazmorra("ir", "rooK"));                     // desde un pasillo, a su sala de origen = VOLVER ATRAS
```

| Pieza | Que hace | Medido en el juego real (2026-10-16) |
|---|---|---|
| `MapaDeMazmorra.Incursion` (`DatosDeIncursion`) | Grupo (`party/heroes`), inventario en orden y sin huecos (`provision` = comida), fase y puntos de la acampada, `hunger_room_buffer`, habilidades de acampada por heroe (`selected_camping_skills` = ranuras del estandarte). Lo llena `PartidaEnDisco.Mapa` del demonio. | orden de ranuras = el de la partida (Reynauld, Dismas); buffer 2 al embarcar, 1 tras otra sala, 2 tras comer en la acampada; con el a 0 el hambre salta |
| `HabilidadDeAcampada.Leer` | Coste y si se usa sobre OTRO heroe (`selection` individual) de `<raiz>\raid\camping\default.camping_skills.json`. | `individual` marca en verde a los otros (no a uno mismo); `self`/`party_other` se aplican con el clic en la ranura |
| `InterfazDeMazmorra` (H4c) | Raciones (567/617/667/717, y=145), DESCANSO (640,193), raton fuera del pergamino (640,300), barras junto al fuego (866/742/535/413), de pie en sala (519/415/312/208) y pasillo (579/454/327/202), ranuras del estandarte, casillas del inventario, `CasillaOcupada`/`CasarInventario`. | todas pulsadas en P; «No puedes acampar en la primera sala» |
| `Acampar` | Lena (clic derecho en su casilla, casada partida/pantalla) -> `OnPanelChanged()` (la narracion `camp` NO es firme: «Not queueing») -> racion -> fase 6. Abre un sub-turno por heroe por rango. Se niega: primera sala, combate pendiente, sin lena o comida, otro numero de heroes que 4. | 7,6 s; comida 16 -> 12; tregua 12 |
| `TurnosDeAcampada` (`Mazmorra.cs`, PURO) | Los sub-turnos: orden por rango al acampar, quien decide ahora (`DeTurno`), `PorQueNo` (fuera de turno, sin puntos, individual sin objetivo o sobre si mismo), `Usar`/`Pasar`, puntos que quedan. | la tregua no reescribe los puntos en la partida: se cuentan aqui |
| `HabilidadDeCampamento` | Clic en el heroe sentado, en su ranura y (individual) en el objetivo; espera la frase (3,5 s); comprueba que la ranura queda APAGADA (distinta de normal y de elegida). «pasar» no pulsa nada. | 5,3-5,5 s; 12 -> 10 -> 6 -> 4 -> 1 puntos |
| `Descansar` | DESCANSO con el raton fuera; espera el `RERANK-POS` de levantarse y 7 s mas por si hay `Battle!` (emboscada). | 18,5 s; luz 100 -> 0 (`torchlight_out`); una emboscada vista (sorpresa) a los 4 s |
| `RevisarAcampadaTrasCargar` | Si al cargar la partida dice fase 6, la acampada se retoma desde el primer heroe con sus puntos. | recargada en P: el juego vuelve a la tregua con 12 puntos y la habilidad sin gastar |
| `UsarObjeto` | Elige al heroe (clic en su barra por su rango del ultimo `RERANK-POS`), inventario a la vista, clic DERECHO en la casilla; aplicada si la casilla cambia. Comida con la vida llena = no cambia = no. | 1,4 s; vida 18 -> 20 |
| `Trampa` / `MapaDeMazmorra.TrampaVistaDelante` y `BaldosaDeLaTrampa` (PUROS) / el andador | Para a 150 del borde de una trampa VISTA (`knowledge` >= 2): `TrampaPendiente`. `desarmar` = `up` a 60..150 (si no gasta azar ni salta, un poco mas cerca); `pisar` = andar. Una oculta que salta sin narracion se reconoce por el paron sobre su baldosa (content 3 -> 0). | `up` a 90 del borde desarma (3 tiradas); a 270, nada |
| `AndarHasta` / `VolverAtras` / `CruzarPuerta` | Meta en x = 720·N − 200 (la ultima baldosa: el punto de la puerta); `left` hasta la baldosa 0 y `up`; pasado el marco de la puerta, atras hasta 720·(n−1) − 130. Tras el clic en el mapa se espera a que la X del grupo deje de ser la de la sala. | andar 5 en 10-16 s; vuelta atras 6,0-6,1 s |

Trampas pisadas (H4c): (1) recien entrado en un pasillo la X del grupo aun es la de la SALA (600): el andador daba por
alcanzada una curiosidad de la marcha 1 sin andar (en dos juegos seria una desincronizacion). (2) Una trampa oculta
puede saltar SIN `Narration: entry type: trap`. (3) La narracion `camp` tampoco es firme. (4) Andar sobre una trampa VISTA
la hace saltar: el grupo no se para solo. (5) Volviendo por un pasillo sobre una trampa ya saltada (content 0) el grupo
se paro 9 s y el narrador dijo `deaths_door` [PLAUSIBLE: vuelve a saltar; sin medir a fondo].

