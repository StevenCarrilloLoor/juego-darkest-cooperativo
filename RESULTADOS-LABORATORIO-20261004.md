# Resultados del laboratorio — 2026-10-04 (noche)

Escrito PARA una IA. Complementa `HALLAZGOS.md` y `ARQUITECTURA.md` (que son del build 24784538 y de antes de
existir el laboratorio). Todo lo de aqui esta MEDIDO en el juego real, build de Steam 25463639 ("Version: 28063"),
con `..\Darkest Laboratorio` (leer su `AGENTS.md`: como operar, evidencia y trampas). Las direcciones y RVA de
`HALLAZGOS.md` e `investigacion\` estan CADUCADAS (el ejecutable cambio dos veces); nombres y cadenas siguen.

## Que cambia para el plan

| Experimento del plan | Resultado | Evidencia |
|---|---|---|
| E1 (la semilla manda) | CONFIRMADO en partida: con `-randomseed 12345` las primeras tiradas dan 207482415, 1790989824, 2035175616, 77048696, 24794531, 109854999, las predichas (Park-Miller). | `Darkest Laboratorio\evidencia\20261004\28-*`, registro de la raiz A |
| E2/E3/E4 (gemelas) | PRIMERA PASADA IDENTICA: dos instancias, misma instantanea, misma semilla, mismas ordenes (carga, pasillo, sala, combate entero): 297 tiradas (Rules 253, Battle 43) y 182 sucesos iguales uno a uno. | `Darkest Laboratorio\evidencia\gemelas-20261004\` |
| E3 (tiradas que dependen del tiempo) | EXISTEN. En el pasillo el generador `Rules` tiene un consumidor por baldosa y otro por reloj (~6 s de reloj real, solo mientras se anda). Con el juego acelerado x8 dos tiradas cambiaron de dueno; ese dia el resultado coincidio por suerte. | `guiones\comparar_trazas.py`, AGENTS.md del laboratorio seccion 4 |
| Partidas de dos gemelas | Solo difieren fechas, `totalelapsed`, marcas de tiempo de `stat_database` y **`progression/infestation/rng_seed`** (generador propio de Crimson Court que no sale de `-randomseed`). El estado de `Rules` no se guarda en ningun fichero. | `guiones\comparar_partidas.py` |
| Red propia (ENet) | Dos instancias en el mismo PC conectan por UDP 33333 (`-enet_mp -enablenetwork`, cliente con `-connect_to_server 127.0.0.1`). La sesion aguanta menu, carga y pueblo, y la corta el propio juego AL EMBARCAR hacia una mazmorra. La "caida a los 21 s" del 2026-08-18 no era un plazo. | `guiones\red_dos_instancias.py` |
| Segunda instancia | Se cierra sola ("already running") salvo con `-enet_mp`. | registro de la raiz B |
| DLC sin Steam | El ejecutable `_windowsnosteam` ofrece TODOS los DLC al crear campana (Butcher's Circus, Mosquetera, Duelista, Fire's Edge, Fugitiva, Crimson Court, Distritos, Flagelante...). | evidencia 13, 14 |
| Capa multijugador en campana | Cada combate de campana registra manejadores de `Network::MultiplayerAPI` (`Game Message: 4, 0, 1`) aunque se juegue solo; y cada combate usa un generador `Battle` sembrado desde `Rules`. | registro |
| Servidor abierto por defecto | El ejecutable sin Steam abre UDP `0.0.0.0:33333` siempre (todas las interfaces). | `Get-NetUDPEndpoint` |

## Consecuencias para la arquitectura (propuestas, no decisiones)

1. "Misma semilla + misma entrada" NO basta entre dos maquinas: hay que sacar del generador `Rules` las tiradas de
   presentacion que van por reloj (identificarlas desensamblando; `capstone` esta instalado), o hacer que una
   maquina decida y reparta resultados. El laboratorio ya puede medir cualquiera de las dos vias.
2. El control de desincronizacion por comparacion de partidas es viable ignorando fechas y marcas de tiempo; la
   semilla de la infestacion hay que sincronizarla aparte.
3. La sesion ENet del juego no sirve tal cual para la mazmorra: el juego la cierra al embarcar. O se evita ese
   cierre (gancho) o se usa un canal propio.
4. El desarrollo puede hacerse entero con el ejecutable sin Steam (DLC incluidos) y sin tocar la campana real.

## Herramientas listas en el laboratorio

Lanzar instancias aisladas, entrada sin foco, capturas, plantillas de pantalla, estado por el registro, combate
automatico, instantaneas (`pueblo-semana1`, `ruinas-entrada`, `ruinas-3-salas`), dos instancias a la vez, prueba
de gemelas, comparacion de trazas y de partidas, lector de partidas en Python, mapa de la interfaz por nombre,
catalogo de 147 opciones de arranque y de las teclas de depuracion (velocidad x2 por pulsacion hasta x16, F1
numeros en pantalla, etc.).
