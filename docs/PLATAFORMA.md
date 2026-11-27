# Plataforma del cooperativo: C# dentro del juego, sin compilador nativo

Escrito PARA una IA. Estado: 2026-10-05, PROBADO en el juego real (ejecutable sin Steam, build 25463639) con el
laboratorio. Sustituye a la "DLL agente en C++ como proxy de dbghelp" de `ARQUITECTURA.md` v1.0 (Fase 2).

## Que esta probado [MEDIDO]

| Capacidad | Como | Prueba (en `..\Darkest Laboratorio`) |
|---|---|---|
| Llamar a cualquier funcion dentro de otro proceso (hasta 8 argumentos, resultado de 64 bits) | "Saltador": 74 bytes de codigo maquina escritos en el proceso; `CreateRemoteThread(saltador, bloque)` | `python dentro.py --autoprueba` (6 de 6) |
| Cargar .NET 9 dentro de un proceso nativo y ejecutar C# | `LoadLibraryW(hostfxr.dll)`, `hostfxr_initialize_for_runtime_config`, `hostfxr_get_runtime_delegate(5)`, `load_assembly_and_get_function_pointer(..., UNMANAGEDCALLERSONLY_METHOD)`; todo con el saltador, desde fuera | idem; primera llamada 0,2 s, siguientes 3 ms |
| Agente C# dentro de `Darkest.exe` | `DDCoop.Agente.Entrada.Iniciar("tuberia=...;registro=...")` | `python guiones\plataforma_en_juego.py P --segunda` (11 de 11) |
| Codigo C# en el HILO PRINCIPAL del juego en cada fotograma | Se cambia la entrada de la IAT por la que `Darkest.exe` llama a `SDL2.dll!SDL_PollEvent` (un puntero de 8 bytes; ni un byte de codigo del juego). ~1400 llamadas por segundo en el menu. Cola de trabajos que se vacia ahi. Reversible (`desinstalar`). | idem |
| Canal de ordenes | Tuberia con nombre; texto, una orden por linea (`ping`, `estado`, `leer`, `escribir`, `principal`, `sdl`, `bloquear`, `entrada`, `vistos`, `desinstalar`) | idem |
| PORTERIA de entrada (punto H2 de la v1) | Dentro del gancho: cada evento de entrada que el juego saca de la cola se anula (tipo = 0) si la porteria esta cerrada y no es nuestro. Los propios (orden `sdl`) pasan: se reconocen comparando los 56 bytes menos la marca de tiempo. Los del jugador quedan anotados (`vistos`): es la base para CAPTURAR su decision sin dejar que se ejecute. | `python guiones\plataforma_porteria.py P --segunda` (12 de 12) |

| FOCO: saber si el juego cree tenerlo y que no lo pierda | Sin foco el juego ignora teclas Y clics [MEDIDO: tras un `FOCUS_LOST` ajeno, ni `esc` en ranuras ni el clic en «Campana» entran; con `foco dar` vuelven; "raton fuera" no afecta]. Orden `foco` (estado y contadores; los ajenos quedan con hora en el registro del agente), `foco dar`, y `foco fijo 1` (o `foco_fijo=1` al iniciar): la porteria ANULA las perdidas de foco que no meta el agente. Imprescindible para aplicar la accion de OTRO jugador cuando el local esta en otra ventana. | `python guiones\plataforma_foco.py P --segunda` (16 de 16; evidencia `evidencia\20261005\plataforma_foco-P.jsonl`) |
| Secuencias que aguantan una carga | La espera de cada paso de `secuencia` cuenta desde que ENTRO el anterior: tras un paron del hilo principal no entran de golpe (abajo y arriba en el mismo fotograma no cuentan). Medido con la orden de pruebas `dormir 1500`. No comparado con el agente antiguo en la misma prueba. | idem |
| Azar por el agente | `azar` (leer todos los generadores situados), `azar N` (SELLAR `Rules` desde el hilo principal; devuelve la anterior; rechaza 0 y >= 2^31-1), `azar sellar rules=N presentacion=N anonimo=N` (VARIOS en la misma pasada del hilo principal, o ninguno), `azar rva NOMBRE SITIO` o `rules=HEX;azar_NOMBRE=SITIO` al iniciar (dependen del build; sin Steam 25463639: `Rules` `2AA4458`, presentacion `2A35CF0`, anonimo `2AA4478`, `Battle` `1158040+4B90` por puntero). En el menu los tres globales valen la `-randomseed` y nadie los consume; `Battle` no existe fuera de una incursion (dentro, sin medir). | `python guiones\plataforma_azar.py P --segunda` (17 de 17) |
| PARCHES de codigo en memoria | `parche RVA ANTES DESPUES`: desde el hilo principal, solo si lo que hay es ANTES (`ya` si estaba; error si hay otra cosa: otro ejecutable). Es como se neutraliza el ladrido de echar a andar que gastaba `Rules` (`73B254 4533C0 41B001`, medido: `docs\EXPERIMENTOS.md` fila X-1). La carpeta del juego no se toca. | idem; `python guiones\azar_ladridos_gemelas.py` (7 de 7) |

Ordenes del canal a 2026-10-05 (la lista completa y sus respuestas estan en la cabecera de `src\DDCoop.Agente\Canal.cs`):
`ping`, `estado`, `leer`, `escribir`, `principal`, `sdl`, `secuencia`, `bloquear`, `entrada` (ahora con `sin_leer`),
`vistos`, `foco`, `azar`, `parche`, `dormir`, `desinstalar`; y desde E3b (tarde del 2026-10-05) `mapa`, `combate`,
`porteria`, `zonas`, `captura` (apartado siguiente).

## E3b: lo que el agente gana para el combate cooperativo (2026-10-05, MEDIDO con `herramientas\e2e_h3`)

Ficheros: `src\DDCoop.Agente\Combate.cs` (NUEVO: `Mapa` y `Combate`), `Entradas.cs` (porteria por zonas), `Canal.cs`
(ordenes), `Entrada.cs` (`mapa_NOMBRE=HEX` al iniciar). El agente sigue «pequeno y tonto»: NO lleva ninguna direccion
ni ninguna coordenada; se las da el lanzador (`DDCoop.Juego\Compilaciones.cs` y `Combate.cs: GeometriaDeCombate`).

| Orden | Respuesta | Que es |
|---|---|---|
| `mapa [NOMBRE=HEX ...]` (o `mapa_NOMBRE=HEX` en `Iniciar`) | `ok NOMBRE=HEX ...` (el mapa entero) | EL MAPA DE MEMORIA de esta compilacion: RVA y desplazamientos en hexadecimal. Claves que usa `combate`: `raid` (RVA del puntero a la incursion), `estado`, `indice`, `turnos`, `directo`, `ronda` (desde la incursion), `vt_heroe`, `vt_monstruo` (RVA de las tablas virtuales), `id_heroe`, `guid_monstruo`, `habilidad`, `objetivos`, `mascara` (desde el actor), `app`, `arena` (RVA, opcionales), `bs_elige`, `bs_objetivo` (indices de los estados de eleccion). SOLO lo verificado en vivo por el laboratorio (`..\Darkest Laboratorio\investigacion\re\vivo-verificado.json`). |
| `combate` | `ok raid=0 app=N arena=N` o `ok raid=1 app=8 arena=0 estado=30 ronda=1 indice=2 turnos=6 actor=h:7 directo=h:7 mascara=2 habilidad=incision objetivos=m:21 orden=h:7,h:2,m:21,h:1,h:8,m:22` | LECTURA DEL COMBATE EN MEMORIA, en el hilo principal: estado `bs_*`, ronda, A QUIEN LE TOCA (por el indice sobre el vector de turnos y por el puntero directo: en la espera de una orden coinciden), habilidad elegida (id) y objetivos, y el orden de la ronda. `h:N` = heroe por id de plantel; `m:N` = monstruo por guid. Solo lee (cada puntero pasa por `VirtualQuery`). |
| `porteria` / `porteria libre` / `porteria retenida` / `porteria captura HEROE` | `ok modo=libre|retenida|captura|mazmorra heroe=N bloqueada=0|1 zonas=N pasados=N retenidos=N capturas=N pendientes=N` | PORTERIA POR ZONAS con LISTA BLANCA (C-5, F-10). `libre`: todo pasa. `retenida`: pasa el MOVIMIENTO del raton y nada mas. `captura`: turno de ese heroe (se comprueba EN MEMORIA en cada evento: estado de eleccion y actor del turno = ese heroe): pasa el movimiento, las teclas `1`..`4` y el clic izquierdo en un icono de habilidad; se RETIENE (y se apunta) el clic izquierdo sobre un actor o sobre la X de pasar, y el modo pasa SOLO a `retenida`; todo lo demas se anula. `bloquear 1` (cierre total, el del trasplante) manda sobre los tres. Los eventos PROPIOS (`sdl`, `secuencia`) pasan siempre. |
| `porteria mazmorra` | `ok modo=mazmorra heroe=0 ...` | [H4b, 2026-10-06] LISTA BLANCA DEL LIDER FUERA DE COMBATE (la pone `JuegoReal` cuando la captura es de lider: `CapturaDeTurno` con `Actor` null). Pasa el MOVIMIENTO del raton y el clic izquierdo en las zonas `p_*` (pestanas mapa/inventario, centrar el mapa: no comprometen). Se RETIENE y se apunta (orden `captura`, zona `c_*` o `tecla_up` / `tecla_space` / `tecla_t`) lo que CONFIRMA una orden de mazmorra: clic izquierdo en una sala del panel del mapa (`c_mapa`), en un boton de pergamino (`c_curio_investigar`, `c_curio_objeto`, `c_curio_pasar`, `c_boton_izquierdo`, `c_boton_derecho`), en la retirada (`c_retirada`) o en la ventana de mision (`c_mision_volver`, `c_mision_seguir`), y las teclas `up` (puerta / abrir curiosidad), espacio (coger botin) y `t` (antorcha); entonces el modo pasa SOLO a `retenida`. Todo lo demas (otras teclas, clic derecho, rueda, clics fuera de zona) se anula. NO mira la memoria del combate (fuera de combate no hay turno de heroe). Las zonas de combate (sin prefijo) y las de mazmorra (`c_`/`p_`) conviven en la misma tabla; cada modo solo mira las suyas (se solapan: el panel de los pergaminos cae sobre los puestos de los monstruos). Interpretacion: `JuegoEnMarcha.InterpretarConfirmacionDeMazmorra` (sala por el mapa de la partida y la llama; boton por el pergamino abierto en pantalla). Pruebas sin juego: `tests\DDCoop.Demonio.Pruebas\MazmorraRealPruebas.cs`. `[SIN MEDIR en el juego real con un jugador de verdad]`: la aceptacion `e2e_h4` lleva la mision por la CONSOLA del demonio. |
| `zonas NOMBRE=X0,Y0,X1,Y1 ...` | `ok zonas=N` | Sustituye las zonas (pixeles de la ventana): `hab1`..`hab4`, `pasar`, `h1`..`h4`, `m1`..`m4` (combate) y `c_*` / `p_*` (mazmorra, H4b). A 1280x720 las dan `GeometriaDeCombate.Zonas()` + `InterfazDeMazmorra.ZonasDeLaPorteria()` (`JuegoEnMarcha.FijarPorteria` las pone juntas, una vez por proceso del juego). |
| `captura` | `ok n=N [c=zona:m1,x:761,y:400,heroe:7,estado:30,habilidad:incision,ranura:3,ronda:1,indice:0 ...]` | Las confirmaciones del jugador RETENIDAS en modo captura (y las vacia), cada una con lo que la memoria decia EN ESE INSTANTE (habilidad elegida, estado) y la ultima ranura que el jugador pulso. De ahi sale la intencion (`DDCoop.Demonio\JuegoReal.Interpretar`). |

`[MEDIDO]` en las pasadas de `e2e_h3` (dos juegos; el «jugador» mete eventos por hilo remoto a `SDL_PushEvent`, que
para el agente son ajenos): con la porteria en `retenida`, tecla `1` + clic en un monstruo + clic en la X de pasar =
6 eventos retenidos cada vez, ninguna captura, y la memoria del juego (estado y habilidad elegida) sin cambios; en
`captura`, la tecla de habilidad pasa (la memoria cambia a `bs_turn_select_targets` con esa habilidad) y el clic de
confirmacion se retiene y sale como intencion. Numeros de cada pasada: `docs\DISENO-EXPEDICION.md` seccion 14.

OJO `[MEDIDO 19:22, pasada 20261005-192206-derivar]`: que la tecla PASE la porteria (`pasados` +2) no quiere decir
que el juego la ATIENDA: dos veces en una pasada (teclas `2` y `3`, ranuras encendidas) la memoria siguio en
`estado=29 habilidad=-` (orden `combate` de la consola, antes y despues); el clic siguiente se retuvo y
`JuegoReal.Interpretar` contesto, con razon, «no habia ninguna habilidad elegida» (`EVT CAPTURA_NO_INTERPRETADA`; no
se mando nada y la captura se volvio a poner). No es del agente (el laboratorio lo vio sin el). Quien pulse por el jugador en una prueba tiene que
MIRAR `combate` despues de la tecla y repetir (tecla, tecla, icono `hab1`..`hab4`, que tambien pasa). Las ordenes del
agente NO cambian en la reanudacion de E3b (el DLL es el de las 18:42).

LIMITES `[SIN MEDIR]`: todo lo medido es con entrada SINTETICA (C-5 / X-10: falta el raton de verdad del dueno; un
juego que leyera el estado del raton con `SDL_GetMouseState` en vez de por eventos se saltaria la porteria); el clic
DERECHO (hoja de personaje, objetos), `esc`, `tab` y la rueda se anulan siempre en expedicion (lista blanca);
la tecla `5` / el icono de mover y el pergamino de retirada tambien (no estan portados); zonas solo para la camara
SIN giro (`combat_pivot_camera` = 0) a 16:9.

Nada de esto necesita Steam, ni permisos de administrador, ni tocar ficheros del juego. El antivirus (Defender,
activo) no intervino. El juego se cerro siempre con normalidad y las partidas reales no cambiaron.

## Piezas

- `src\DDCoop.Agente\` (C#, net9.0, `EnableDynamicLoading`): `Entrada` (puntos de entrada `[UnmanagedCallersOnly]`:
  `Hola`, `Iniciar`), `HiloPrincipal` (gancho de `SDL_PollEvent` por la IAT, cola, `Ejecutar<T>`), `Entradas`
  (porteria y captura), `Canal` (tuberia), `Nativo` (Windows y lectura de la tabla de importaciones en memoria),
  `Registro`. Regla: ningun metodo llamado desde nativo deja escapar una excepcion.
- `..\Darkest Laboratorio\dentro.py`: el lanzador de pruebas en Python (`Dentro`: saltador, `cargar_net`;
  `Agente`: cliente de la tuberia). El lanzador definitivo va en C#: `src\DDCoop.Juego` (HECHO y probado contra
  el juego real el 2026-10-05: su `LEEME.md`).
- `src\DDCoop.Agente\Azar.cs` (2026-10-05): leer y sellar `Rules`. La RVA NO esta en el agente: la da el lanzador.

## Limites y cosas por saber

- El runtime de .NET no se puede descargar de un proceso: una vez cargado el agente, vive hasta que el juego
  cierra. Para "recargar" codigo hay que relanzar el juego (o cargar un ensamblado con otro nombre).
- El saltador corre en un hilo NUEVO: solo se usa para arrancar. Todo lo que toque estado del juego va por la
  cola del hilo principal.
- El gancho solo corre cuando el juego llama a `SDL_PollEvent`: durante una carga larga puede pasar tiempo sin
  llamadas (`Ejecutar` tiene plazo y lanza `TimeoutException`).
- Sin probar aun: un gancho de fin de fotograma (`SDL_GL_SwapWindow`), dibujar encima del juego (superposicion),
  mando y tactil en la porteria (se anulan por rango de tipo, sin medir), y el ejecutable de Steam.
- Antivirus de otros jugadores: `CreateRemoteThread` + memoria ejecutable es el patron que mas falsos positivos
  da (riesgo R9 de la v1). Solo se usa en el arranque.
