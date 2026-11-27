# DISENO-MAZMORRA-COOP.md — la mision cooperativa FUERA de combate (paquete H4a, parte SIN juego)

Escrito PARA una IA. Densa y operativa. El COMBATE cooperativo ya esta resuelto en `docs\DISENO-EXPEDICION.md`
(E3a/E3b); ESTO es el ANALOGO para la mazmorra fuera de combate: navegacion, eventos de pasillo, acampada y fin de
mision, con un TOKEN DE LIDER. Reutiliza el MISMO coordinador (`CoordinadorDeExpedicion`), el MISMO camino de
commit/barrera/reparacion y el MISMO doble (`JuegoDoble`/`MazmorraSimulada`) que el combate. No hay otro coordinador.

## 0.00 DIARIO H4c (ORDENES DE MAZMORRA QUE FALTABAN, en el juego real) — 2026-10-16 (hora de Ecuador)

**RESUMEN VIGENTE H4c (manda sobre 0.0 y sobre la lista de la seccion 9 en lo que se contradigan).** Estado de cada orden
de mazmorra en el juego real. DOS = acreditada en una pasada cooperativa de dos juegos reales (`e2e_h4`/`e2e_h4b`); UNO =
aplicada por el `IJuego` real en UN juego (`-Solo`); SJ = solo pruebas sin juego; NO = no portada.

| Orden (consola del demonio) | Estado | Evidencia |
|---|---|---|
| `ir <sala>` (sala contigua) | DOS (H4b y H4c) | e2e_h4; e2e_h4b |
| `ir <sala de origen>` desde un pasillo = VOLVER ATRAS | DOS | coKP -> rooK, 6,0-6,1 s |
| `andar <baldosa>` | DOS | `andar 5` en coPQ (pasa la mochila y los pinchos), 10-16 s |
| `puerta` | DOS | desde la baldosa 5 de coPQ, 2,8 s; y la puerta pasada del marco (x=3830) corregida |
| `curio <id\|aqui> mano\|pasar` | DOS (mano, sala y pasillo) | saco, cofre de rooQ |
| `botin coger\|dejar` | DOS (coger) | — |
| `obstaculo pala\|mano` | DOS (pala, H4b); UNO (pala, plan fin) | — |
| `hambre comer\|ayunar` | DOS (comer); UNO (ayunar) | coKP (con `hunger_room_buffer` a 0), 17,4-17,6 s; `ayunar` en la pasada `-Hambre ayunar` |
| `trampa desarmar` (trampa VISTA) | UNO | 3 pasadas del plan «trampa»: las 3 FALLARON el desarme (1 tirada) y saltaron al pisarla; un exito medido a mano (3 tiradas) |
| `trampa pisar` / trampa oculta | DOS (oculta, saltada al pasar); UNO (pisar a sabiendas) | pisar a sabiendas (plan «trampa -Trampa pisar»); oculta: salta al pasar (tambien SIN narracion) |
| `antorcha` | DOS | luz 74 -> 99 |
| `objeto <id> H<heroe>` | DOS | `objeto provision H8` en rooQ, 1,4 s |
| `acampar [0\|2\|4\|8]` | DOS (racion por defecto, 4) | rooP: lena + racion 4 (comida 16 -> 12), tregua 12; «no en la primera sala» |
| `campamento H<h> <id> [H<obj>]` / `pasar` (el DUENO de cada heroe) | DOS: H1 y H2 por la consola de J1, H7 y H8 por la de J2 (`pasar`: SJ) | encourage->H8, clean_guns, first_aid->H2, pray: 12 -> 10 -> 6 -> 4 -> 1 |
| `descanso` (+ emboscada) | DOS (sin emboscada en las 3); emboscada vista a mano (sorpresa, `Battle!` a los 4 s) | 18,5 s |
| `retirar` | DOS | — |
| `fin` (mision completada) | UNO | plan «fin» desde `estados\ruinas-casi-completa`: `ir rooF` -> escombros -> combate -> botin -> FIN -> pueblo |
| recarga en la TREGUA | MEDIDO a mano (UNO) | el juego vuelve a la tregua con los puntos del principio: se retoma desde el primer heroe |

**DOS JUEGOS (H4c): `herramientas\e2e_h4\e2e_h4b.ps1 -Pasadas 3 -SinCompilar` = RESULTADO: BIEN (3 de 3 pasadas)**
[MEDIDO 2026-10-16 12:21-12:41]: 417 / 404 / 406 s (mision 347 / 336 / 339 s); por pasada 19 ordenes de lider, 4 de
acampada (dos de J1, dos de J2) y 12 acciones de combate; 35 COMMIT identicos seq 1..35; barreras identicas 36/37 (la
otra, la desincronizacion PROVOCADA en la orden 3, reparada en 20,9 / 21,2 / 21,0 s); resumen 37/37; 826/826 tiradas y
1199/1199 sucesos identicos; contadores de guid 34/34; nada vivo; huella real `e3886ab2...` (51). Carpetas
`ejecuciones\20261016-122115-media-derivar`, `-122813-`, `-123458-`. Despues, con los mismos binarios: `e2e_h4.ps1
-Pasadas 1` = BIEN (mision corta de H4b: 625/625 tiradas, 1370/1370 sucesos, reparacion 21,1 s,
`ejecuciones\20261016-124147-derivar`) y `e2e_h3.ps1 -Pasadas 1` = BIEN (combate: 83/83 tiradas, 355/355 sucesos,
reparacion 20,7 s, latencia mediana 298 ms, `e2e_h3\ejecuciones\20261016-124705-derivar`). Hasta las 12:20 la ventana
no existio (A y B de una tanda de gemelas de otro agente; ver el diario). Lo que solo esta en UN juego: `fin`, `trampa
desarmar` / `pisar` a sabiendas sobre una trampa VISTA (la tirada de exploracion las dejo ocultas en las 3 pasadas),
`hambre ayunar`, la recarga en la tregua y la emboscada (no salio en las 3).

Encargo: portar acampada (lena, racion, habilidades con su dueno, descanso, emboscada), objeto fuera de combate,
desarmar trampas y volver atras; probar en vivo hambre, trampa pisada, puerta, antorcha y fin; ampliar la aceptacion de
dos juegos (`herramientas\e2e_h4\e2e_h4b.ps1`). Solo P y Q (A y B son de las gemelas largas de otro agente).
Originales de lo pisado: `respaldos\mazmorra-coop-20261016\`. Linea base: 811 pasan / 5 omitidas / 0 fallan.
- [09:36] Leido: AGENTS.md (secciones 4 y 5), este documento (0.0, 9, 11, 13.b), JuegoEnMarchaMazmorra/Mazmorra/
  OperacionesMazmorra, JuegoReal, Mision.cs, `..\Darkest Laboratorio\investigacion\mazmorra\INFORME.md` y `mazmorra.py`
  (acampar, usar, volver_atras). `lab.py memoria`: 40 982 MB disponibles, compromiso 35,9 %, ninguna instancia viva.
  No hay instantanea de acampada en campana (la acampada del laboratorio es de un escenario de pega, en ingles y
  `-nosave`): hay que crear una mision MEDIA desde el pueblo (Ruinas L2 en `pueblo-coop-base`) y MEDIR la acampada.
- [09:40-10:05] MEDIDO con UN juego (P; A y B vivas a ratos -> P como tercera con `--tercera`, 40 GB libres, 40 %),
  herramientas `herramientas\e2e_h4\medir\` (`estado_media.py`, `paso.py`, `con_mazmorra.py`: importan los modulos del
  laboratorio sin tocarlos; capturas en `medir\capturas\`):
  - ESTADO NUEVO `herramientas\e2e_h4\estados\ruinas-media-entrada`: `pueblo-coop-base` -> `pueblo.embarcar("generated_3",
    grupo [1,2,7,8], comida 16, antorchas 8, palas 2, vendas 2)` = Ruinas, EXPLORAR, MEDIANA (12 salas objetivo), sala de
    entrada rooK; el juego da 1 LENA gratis. Mapa: rooK -coKP-> rooP -coPQ-> rooQ (combate 9 + cofre); coKP: saco
    (fija 4 = marcha 1 desde rooK) y hambre (fija 1 = marcha 4); coPQ: pinchos (fija 3 = marcha 2) y mochila (fija 4 =
    marcha 1). `ruinas-media-rooP` = el grupo ya en rooP (para medir la acampada sin andar).
  - NO SE PUEDE ACAMPAR EN LA PRIMERA SALA: clic derecho en la lena no hace nada y su aviso dice «No puedes acampar en
    la primera sala» (`capturas\094404-lena-tooltip.png`). En rooP si (sin aviso; marco naranja).
  - ACAMPADA en campana, en espanol (rooP): clic derecho en la lena (680,547) -> registro `Narration: entry type: camp`
    + `OnPanelChanged()` + `STATE_Null`; partida `raid/camp/phase` 3, puntos 12; la lena sale del inventario. Pergamino
    «Agape»: raciones en x=567/617/667/717, y=145 (0/2/4/8 de comida); clic en 667 -> comida 16 -> 12, 4 tiradas, fase 6.
    Pergamino «Tregua» 12 puntos; el boton DESCANSO (640,193) aparece tras la primera habilidad. Barras de los heroes
    sentados: x=866/742/535/413 (rango 1..4). Habilidad: clic en el heroe (y=400) lo elige; el estandarte ensena SUS
    habilidades de acampada en `habilidad_1..3` (371/421/472, y=527) EN EL ORDEN de `selected_camping_skills` de la
    partida (comprobado en Reynauld y Dismas). `selection` «individual» (encourage, first_aid) marca con corchete VERDE a
    los OTROS heroes (no a uno mismo) y se aplica con clic en el objetivo; «self» y «party/party_other» (clean_guns,
    pray) se aplican con el clic en la ranura. Cada una: la ranura queda apagada, los puntos bajan (12 -> 10 -> 6 -> 4 ->
    1), el heroe dice una frase (~3 s) y NO se escribe la partida (sigue fase 6, 12 puntos, `skill_log` vacio) ni el
    registro. DESCANSO: a los ~9 s bloque `[CB] RERANK-POS` de los cuatro (se levantan) + `Narration: entry type:
    torchlight_out` (luz en memoria 100 -> 0); fase 0; y a los 4 s EMBOSCADA: `Battle!` con sorpresa (grupo
    desordenado: 1,8,2,7). La resolvi con `combate.Combate.resolver`: victoria en 2 rondas.
  - Tras la emboscada «¡No se pueden usar antorchas durante una emboscada!» (la `t` no subio la luz 3 de 3).
  - OBJETO fuera de combate: `mazmorra.usar("provision", heroe=2)` (elegir a Dismas en su barra = rango 3 tras la
    sorpresa, clic derecho en la casilla 4,1): vida 18 -> 20/23, comida 12 -> 11, 1 tirada, sin linea en el registro y
    sin guardar hasta la baldosa siguiente.
  - DESARMAR una trampa VISTA (estado `estados\medir-coPQ-trampa-vista`: el de la entrada de coPQ con `knowledge` 2 en
    la casilla de los pinchos, editado con `dson.escribir`: la tirada de exploracion al entrar la dejo oculta). Con el
    grupo a 270 del borde de la baldosa (x=811) `up` NO hace nada y la trampa no se resalta; a 90 (x=990) la trampa se
    pinta con borde ROJO y `up` la DESARMA: 3 tiradas, ninguna linea, desaparece del suelo; al pisar luego su baldosa no
    salta y la partida pone `content` 0 (la `trap` fija sigue). Sin `up`, ANDAR sobre una trampa vista la hace saltar:
    `Narration: entry type: trap`, Norman 20 -> 14 de vida y 47 -> 65 de estres (el grupo NO se para solo ante ella).
  - VOLVER ATRAS (`mazmorra.volver_atras` desde coKP baldosa 1): `left` hasta la baldosa 0, `up` = `Door!` + `move to
    area 'rooK', tile 0`.
  - HAMBRE: la casilla 8 de coKP (marcha 4 desde rooK) NO salto al pisarla. La partida trae `raid/party/
    hunger_room_buffer`: 2 en la entrada, 1 tras entrar en rooP [PLAUSIBLE: el hambre no salta hasta visitar N salas mas].
  - PUERTA: tras recorrer coKP el grupo quedo en x=3830 (pasada la puerta) y `up` NO cruzo (4 de 4); atras hasta 3470 y
    `up` = `Door!` (el andador del cooperativo solo pulsaba `up` donde se paraba).
- [10:05-10:20] CODIGO (sin juego): `Mazmorra.cs` (`TrampaPendiente/TrampaVista`, `ObjetoDeInventario`, `DatosDeIncursion`
  en `MapaDeMazmorra.Incursion`, `HabilidadDeAcampada.Leer`, raciones/descanso/barras/ranuras de la acampada, casillas del
  inventario y `CasarInventario`), `OperacionesMazmorra.cs` (`ClicYAparcar` con sitio de aparcar, `Foto`,
  `MostrarInventario`), `JuegoEnMarchaMazmorra.cs` (acampada con sub-turnos por rango y su reconstruccion tras cargar en
  la tregua, `Acampar/HabilidadDeCampamento/Descansar`, `UsarObjeto`, `Trampa` desarmar/pisar con parada ante una trampa
  VISTA, `AndarHasta(baldosa)`, `VolverAtras`, puerta pasada del marco), `PartidaEnDisco.Mapa` (lee grupo, inventario,
  acampada, hambre y habilidades de acampada), `AccionIncursion.DeAcampar(comida)` (racion en `Cantidad`: 0 = la de por
  defecto, -1 = no comer), consola `acampar [0|2|4|8]`. `dotnet test`: 830 pasan / 5 omitidas / 0 fallan (+19 nuevas).
- [10:26-10:33] `e2e_h4b.ps1 -Solo -Pasadas 1` (UN juego, P como tercera instancia; A y B vivas) = FALLO (1) por mi
  comprobacion: TODA la ruta se aplico en el juego real por el `IJuego` (21 ordenes de lider + 4 de acampada + 12 de
  combate, 322 s): volver atras por coKP, saco, botin, ACAMPAR (racion 4: comida 16 -> 12; tregua 12), H1 encourage->H8,
  H2 clean_guns, H7 first_aid->H2, H8 pray (12 -> 10 -> 6 -> 4 -> 1), DESCANSO (sin emboscada), ANDAR 5, PUERTA, combate de
  rooQ, botin, cofre a mano, OBJETO comida sobre H8 (la casilla cambio), ANTORCHA (luz 74 -> 99), vuelta rooQ -> rooP,
  HAMBRE en coKP (`hambre comer`: el `hunger_room_buffer` ya habia llegado a 0) y RETIRADA. El fallo: los pinchos OCULTOS
  saltaron SIN `Narration: entry type: trap` (grupo parado 9 s en x=1130; la partida paso su `content` de 3 a 0, trazas
  `puntos\punto-0017/0018`): el andador lo conto como «parado sin motivo». CORREGIDO: parado sobre una baldosa con trampa
  pendiente = trampa pisada. Y un defecto que en dos juegos seria una desincronizacion: recien entrado en un pasillo la X
  del grupo aun es la de la sala (600) y con una curiosidad en la marcha 1 (parada en 460) el andador la daba por
  alcanzada sin andar (punto «pasillo baldosa 0» y otra orden). CORREGIDO: tras el clic en el mapa se espera a que la X
  cambie.
- [10:30-10:37] FIN medido: estado nuevo `estados\ruinas-casi-completa` (la Patrulla corta llevada con
  `medir\estado_casi_completa.py` = `mazmorra.paso_a` del laboratorio a 6 de 7 salas, grupo en rooC junto a rooF).
  `e2e_h4b.ps1 -Solo -Plan fin -EstadoP ...\ruinas-casi-completa -Ruta rooC,rooF` = BIEN (197 s): `ir rooF` -> escombros
  `obstaculo pala` -> combate (20 acciones) -> botin -> punto «mision completada en rooF» -> `FinDeMision` (18,4 s) -> pueblo
  (`Quest reward`).
- [10:37-10:38] RECARGA EN LA TREGUA, medido en P: acampar (racion 4), una habilidad (encourage), cerrar con WM_CLOSE y
  relanzar: el juego entra OTRA VEZ en la tregua con 12 puntos y la habilidad sin gastar (fase 6, `skill_log` vacio): lo
  que `RevisarAcampadaTrasCargar` supone (retoma desde el primer heroe). Y la narracion `camp` NO salio esa vez («Not
  queueing /vo/good/camp_01»): bien que `Acampar` mire tambien `OnPanelChanged()`.
- [10:43-10:49] `e2e_h4b.ps1 -Solo -Pasadas 1` otra vez, con los dos arreglos = BIEN (359 s; 18 ordenes de lider, 4 de
  acampada, 12 de combate; `NUMEROS ... acampada=4 emboscada=0 objeto=1 trampa=1 hambre=1 antorcha=1`): la primera `ir
  rooP` ya llega a la curiosidad (antes, punto espurio en la baldosa 0); los pinchos ocultos «trampa pisada en coPQ
  baldosa 2 (paron sobre ella; sin narracion)».
- [10:53-11:06] DESARMAR por el `IJuego` (plan nuevo «trampa»: `-Plan trampa -EstadoP ...\medir-coPQ-trampa-vista -Ruta
  rooQ -Destino rooQ`), tres pasadas de UN juego, BIEN las tres: `ir rooQ` para ante la trampa VISTA (`TrampaPendiente
  «trampa vista delante en coPQ baldosa 2»`, 11,8 s) -> `trampa desarmar` = `up` a 95-100 del borde, 1 tirada. En las
  tres el desarme FALLO: no hubo narracion en el instante y la trampa SALTO al echar a andar (`Narration: entry type:
  trap` con la X del grupo aun en la baldosa 1). En la medida a mano de las 10:03 el exito gasto 3 tiradas. Por eso el
  resultado no se juzga en el instante: `Trampa` dice «desarme intentado» y, al pisar su baldosa, «trampa DESARMADA» o
  «desarmar FALLO: la trampa salto al pisarla» (la 1.a pasada lo dio por desarmado: la trampa se atribuia a la baldosa de
  la X; CORREGIDO con `BaldosaDeLaTrampa`). Con el mismo sellado del azar el resultado es el mismo en todos los juegos.
- [11:06] `dotnet test src\DDCoop.sln --no-build` = 830 pasan / 5 omitidas / 0 fallan. `e2e_h4_dobles.ps1 -SinCompilar`
  (10:50) = BIEN (no se rompio la mision con dobles). A y B (gemelas largas) siguen vivas: la prueba de DOS juegos espera
  a que se cierren (`herramientas\e2e_h4\medir\esperar_ventana.sh <log> <guion.ps1> [args]`: mira `lab.py memoria` cada 30 s, hasta 3 h).
- [11:23-11:25] PRIMER INTENTO DE DOS JUEGOS, ABORTADO POR MI. A las 11:23:02 A y B se cerraron (fin de una tanda de
  gemelas) y se lanzaron DOS `e2e_h4b` a la vez: un vigilante viejo seguia vivo aunque su tarea en segundo plano se
  habia parado (TRAMPA: parar la tarea de Git Bash mata el envoltorio, NO el `bash guion.sh` hijo). Dos demonios «Ana»
  con dos juegos en la raiz P y el mismo perfil de laboratorio; y a los 13 s el otro agente relanzo A y B (tanda nueva
  de 6 ensayos, `guiones\gemelas_tanda.ps1`, desde las 11:23:15): los dos Beto esperaban memoria (vivas A, B, P). Pare
  MIS procesos de prueba (los vigilantes, los dos `powershell e2e_h4b` y los dos conductores; ningun juego ni demonio):
  los demonios, sin entrada, cerraron cada uno su juego con WM_CLOSE (`JUEGO_CERRADO El juego se cerro con
  normalidad`, 16:24:43Z). Despues: solo A y B vivas, huella real `e3886ab2...` (51). Carpetas de esas pasadas a medias:
  `ejecuciones\20261016-11230[3-5]-media-derivar` (no valen como evidencia). `esperar_ventana.sh` exige ya que tampoco
  esten vivas P ni Q ni este en marcha `guiones\gemelas_tanda.ps1`.
- [11:26-11:38] Mientras, regresiones con UN juego (P de tercera), todas BIEN: `e2e_h4b.ps1 -Solo -Hambre ayunar` (355 s;
  HAMBRE con `ayunar` aplicado: el boton derecho del pergamino, 1.a vez en vivo; acampada=4 objeto=1 trampa=1 antorcha=1,
  `ejecuciones\20261016-112622-media-solo`); `e2e_h4.ps1 -Solo` (mision corta de H4b: 235 s, 10 ordenes, 16 acciones,
  `ejecuciones\20261016-113220-solo`); `e2e_h3.ps1 -Solo` (combate: 116 s, 8 acciones, latencia mediana 248 ms,
  `e2e_h3\ejecuciones\20261016-113618-derivar`).
- [12:20] A las 12:20, al vencer los 90 minutos de espera, A y B estaban CERRADAS y la tanda de gemelas ya no corria
  (`gemelas_tanda.ps1` sin proceso; su `tanda.log` sin la linea del 2.o ensayo): VENTANA. Lanzados en serie
  `e2e_h4b.ps1 -Pasadas 3 -SinCompilar`, `e2e_h4.ps1 -Pasadas 1 -SinCompilar` y `e2e_h3.ps1 -Pasadas 1 -SinCompilar`.
- [12:21-12:28] **e2e_h4b PASADA 1 con DOS juegos = BIEN** (`ejecuciones\20261016-122115-media-derivar`; 417 s, mision 347
  s): 35 COMMIT identicos seq 1..35, las 19 ordenes de mazmorra de la lider, la ACAMPADA con DOS DUENOS (H1 encourage->H8 y
  H2 clean_guns por la consola de Ana = J1; H7 first_aid->H2 y H8 pray por la consola de Beto = J2), descanso (sin
  emboscada), objeto (comida sobre H8), trampa oculta saltada, hambre (comer), volver atras, andar 5, puerta, antorcha,
  retirada; desincronizacion PROVOCADA (`rules` de Beto en la orden 3) cantada y REPARADA en 20,9 s; barreras identicas
  36/37 (la otra, la provocada), resumen 37/37, 826/826 tiradas y 1199/1199 sucesos identicos.
- [12:28-12:41] PASADAS 2 y 3 = BIEN, con los mismos numeros (404 y 406 s; reparacion 21,2 y 21,0 s; 826/826 tiradas,
  1199/1199 sucesos, contadores de guid 34/34): `RESULTADO: BIEN (3 de 3 pasadas)`, demonios vivos 0, 34333 sin abrir.
- [12:41-12:50] Regresiones de DOS juegos tras H4c: `e2e_h4.ps1 -Pasadas 1` = BIEN (315 s, 12 ordenes, 19 acciones,
  625/625 tiradas, 1370/1370 sucesos, reparacion 21,1 s, barreras 32/33); `e2e_h3.ps1 -Pasadas 1` = BIEN (174 s, 8
  acciones, 83/83 tiradas, 355/355 sucesos, reparacion 20,7 s, barreras 9/10, mediana clic->aplicada 298 ms). Al acabar:
  P y Q cerradas, ningun DDCoop.Demonio, huella real `e3886ab2...` (51).

## 0.0 DIARIO H4b (llevar la mision al JUEGO REAL) — 2026-10-06 noche / 07 madrugada

**RESUMEN VIGENTE (2026-10-07 01:55; manda sobre el parrafo siguiente, que es de las 00:43):** la pasada del
coordinador de las 00:58 FALLO (desincronizacion NO provocada en `presentacion` + escombros tras recargar). Dos cambios
(bloque [01:00-01:40] de abajo): la barrera ya NO compara `presentacion` (se sigue sellando) y `AbrirObstaculo`
retrocede hasta cruzar el borde de baldosa y vuelve a avanzar. Despues, TODO `[MEDIDO]` con los binarios finales:
`e2e_h4.ps1 -Pasadas 3` SEGUIDAS (01:16-01:37) = BIEN 3 de 3; pasada extra `-EnOrden 7` (reparacion DELANTE de los
escombros, 01:37) = BIEN; `e2e_h3.ps1 -Pasadas 1` (01:45) = BIEN (195 s, 83/83 tiradas, 355/355 sucesos, `battle`
provocado cantado y reparado en 26,1 s, mediana clic->aplicada 298 ms); `dotnet test` = 811 pasan / 5 omitidas en 5
de 6 vueltas de la solucion entera; en la PRIMERA (01:50, recien compilado tras e2e_h3) 1 fallo en
`DDCoop.Juego.Pruebas` que no se reprodujo en 5 vueltas mas de la solucion ni en 7 del proyecto suelto (no se guardo su
nombre; ninguna prueba nueva de H4b toca procesos ni reloj: `[PLAUSIBLE]` una de las de procesos de pega, p. ej.
`ProcesoJuegoPruebas.LanzarAplicaDirectorioYUserProfile`, que lee `salida.txt` en cuanto existe mientras `cmd` escribe
la segunda linea; CONFIRMADO y ARREGLADO el 2026-10-20: el guion escribe `salida.tmp` y lo renombra al final; ver
`AGENTS.md` seccion 5). Al terminar: P y Q cerradas, ningun DDCoop.Demonio, 34333 sin abrir, huella real `e3886ab2...` (51).

**Resumen de las 00:43 (superado por el de arriba en lo que se contradigan):** H4b HECHO para una mision cooperativa
CORTA en dos juegos reales. `herramientas\e2e_h4\e2e_h4.ps1 -Pasadas 3` (00:24-00:43 del 2026-10-07) = **RESULTADO: BIEN
(3 de 3)** `[MEDIDO]`: dos demonios (127.0.0.1, puerto 0) + P (anfitriona y LIDER) y Q (por trasplante); la lider
lleva por consola rooH -> corH (curiosidad `sconce`) -> rooG (combate + curiosidad `tutorial_shovel`) -> corG
(escombros con pala + combate) -> rooD -> RETIRADA al pueblo; los duenos juegan los combates en SU juego. Por pasada:
12 ordenes de lider, 19 acciones de combate, 31 COMMIT identicos sin huecos, barreras identicas 32/33 (la otra, la
PROVOCADA), resumen y huella 33/33, **625/625 tiradas y 1370/1370 sucesos** identicos, desincronizacion provocada
(`rules` de Beto) cantada en su barrera y reparada sola con el grupo EN UN PASILLO en 33,0 / 34,8 / 38,4 s; mision
264 / 264 / 275 s; total 359 / 352 / 374 s; nada vivo; huella real intacta. Antes, con UN juego (`-Solo`): BIEN.
`dotnet test`: **810 pasan / 5 omitidas / 0 fallan** (773 -> 810). Sin portar: acampada, objetos fuera de combate,
desarmar trampas, volver atras, centrar/arrastrar el mapa; captura del lider con un raton de verdad solo sin juego.
Tres defectos encontrados EN VIVO y corregidos (falsa llama en el inventario x2, escombros tras recargar): abajo.
Regresion del COMBATE tras H4b (`DondeEsta` cambio: el fin de combate espera al pergamino del botin):
`e2e_h3.ps1 -Pasadas 1` (00:43) = BIEN, 235 s, reparacion 39,3 s, clic->aplicada en los dos mediana 315 ms.
MODO MANUAL (calentamiento, segundo intento con memoria): `probar\probar_combate.ps1 -Prueba -SinCompilar` (00:49) =
ACREDITADO: abrio las DOS ventanas (preparacion 2 min 16 s), jugo 3 turnos de la «persona» simulada (2 en la ventana
de Ana, 1 en la de Beto; 2 de 3 a la primera; ignorados con su porque: 2 fuera de turno y 1 clic derecho; 1 clic en
un puesto vacio no interpretado), 20/20 tiradas y 168/168 sucesos iguales, 0 diferencias, cierre ordenado, huella
real intacta (`herramientas\probar\sesiones\20261007-004932-prueba`). Estado final: P y Q cerradas, ningun
DDCoop.Demonio vivo, huella real `e3886ab2...` (51 ficheros).

**[2026-10-07 01:00-01:40] Tras la pasada FALLIDA del coordinador (00:58, `ejecuciones\20261007-005900-derivar`: 12
[FALLO]) — dos cambios, cada uno MEDIDO:**
1. **`presentacion` se SELLA pero NO se COMPARA en la barrera** (`ConjuntoDeAzar.SeComparaEnLaBarrera`,
   `ComparadorDeBarreras`; los conductores de e2e_h3/e2e_h4 comparan igual). Motivo y evidencia: `docs\DISENO-EXPEDICION.md`
   8.1 (decision H4b). En resumen: en la pasada del coordinador y en la de las 00:12, `presentacion` diverge con el MISMO
   `rules`, la misma huella y el mismo resumen (depende del numero de arranques/paradas al andar y de fotogramas
   pintados, no de las ordenes); con los 9 parches aplicados (`…=aplicado` en los dos juegos) ya no decide si se gasta
   `Rules`; y como `rules`, `battle`, `anonimo`, el resumen y la huella SE SIGUEN comparando, cualquier consecuencia de
   juego se detecta igual. MEDIDO con basura PROVOCADA en el `presentacion` de Beto en la orden que lleva de corH a la
   sala del combate (andar, puerta, montar el combate, turnos de monstruo): en las 3 pasadas la barrera no la canta, la
   de Beto difiere SOLO en `presentacion` y todo lo demas sigue identico (625/625 tiradas, 1370/1370 sucesos). En la
   pasada 1 hubo ademas una divergencia NATURAL de `presentacion` en la orden 1 (`ir rooG`, seq 1): antes habria costado
   una reparacion espuria.
2. **Escombros tras recargar: receta MEDIDA en el juego real** (instancia P, perfil copiado de la pasada abortada,
   `herramientas\e2e_h4\estados\escombros-tras-recargar`): recien cargado, grupo en x=1080 (borde de la baldosa de los
   escombros) SIN pergamino; `up` no hace nada (ni linea en el registro) y empujar a la derecha tampoco; RETROCEDER hasta
   cruzar el borde (1080 -> 936, `Moved onto areatile`) y volver a avanzar (-> 1130,6, `Moved onto areatile` +
   `Narration: entry type: obstacle`) SI saca el pergamino. `AbrirObstaculo` hace eso andando HASTA UNA X (no por
   tiempo: los dos juegos cruzan las mismas baldosas). El punto tras recargar es `ObstaculoPendiente` «escombros delante
   (sin pergamino)» y la orden `obstaculo pala` lo resuelve. Verificado por el `IJuego` real con UN juego desde ese
   estado (`ejecuciones\*-solo-escombros`): «atras hasta x<=960, adelante (Narracion) -> Curio; escombros quitados con la
   pala», 11,3 s; despues combate de corG y retirada al pueblo.
- **Criterio del coordinador:** `e2e_h4.ps1 -Pasadas 3` SEGUIDAS (01:16-01:37) = **BIEN 3 de 3**: 343 / 341 / 335 s;
  mision 265 / 259 / 252 s; reparacion 28,6 / 29,8 / 26,6 s; 625/625 tiradas y 1370/1370 sucesos en las tres; 12 ordenes
  de lider y 19 acciones de combate por pasada; nada vivo; huella real intacta. OJO: la memoria NO estaba apretada en
  esa tanda (al lanzar cada juego: compromiso 74,5-85,0 %, ~30 GB disponibles; el coordinador tenia 90,3 % y 11,9 GB):
  no se espero ninguna ventana, estaba asi. `dotnet test`: 811/5/0.
- **Pasada extra con la reparacion DELANTE de los escombros** (`e2e_h4.ps1 -Pasadas 1 -EnOrden 7`, 01:37,
  `ejecuciones\20261007-013745-derivar`) = BIEN: `rules` de Beto provocado en la orden 7 (`ir rooD`), reparacion 25,7 s
  con el grupo en corG ante los escombros; tras recargar, los DOS juegos anuncian `ObstaculoPendiente` (sin pergamino)
  y `obstaculo pala` se aplica en los dos (11 705 ms Ana / 11 484 ms Beto: «atras hasta x<=960 (x), adelante (suceso
  Narracion) -> Curio; escombros quitados con la pala»); 309 s, 10 ordenes de lider, 17 acciones de combate, 423/423
  tiradas, 760/760 sucesos, contadores 28/28.
- **Regresion del combate despues de los cambios** (`e2e_h3.ps1 -Pasadas 1`, 01:45,
  `herramientas\e2e_h3\ejecuciones\20261007-014549-derivar`) = BIEN: `NUMEROS duracion_total_s=195 apertura_s=27.3
  reparacion_s=26.1 elecciones=7 elecciones_repetidas=0 latencia_aplicada_ms_mediana=298 latencia_aplicada_ms_max=301
  acciones=8 contadores_guid_iguales=9/9`; barreras identicas 9/10 (la otra, la del `battle` PROVOCADO, cantada con
  `generador:battle` y `estado:battle`: comparar `battle` sigue funcionando), 83/83 tiradas, 355/355 sucesos, victoria
  en los dos, nada vivo, huella intacta.

### Primera parte de la sesion (superada: se quedo en calentamiento + especificacion)

Un agente Opus, SOLO sobre P y Q (A y B eran de otro agente: pueblo). Antivirus YA resuelto; el juego se lanza con
normalidad. QUE SE HIZO esta sesion: (1) CALENTAMIENTO medido; (2) linea base de pruebas; (3) este diario + la
especificacion anclada de abajo. QUE NO: no se escribio código del juego real (razon al final). El árbol queda
INTACTO en 773/5.

### SEGUNDA PARTE DE LA SESION (por orden del coordinador: «la memoria limita la PRUEBA, no la implementacion»)
- **Implementado y compilando (0 avisos, 0 errores), `dotnet test` = 809 pasan / 5 omitidas / 0 fallan (+36):**
  `src\DDCoop.Juego\Mazmorra.cs` (PURO: grafo del mapa, id de sala -> clic, hash de nombres, clasificador de
  pergaminos por pixeles, llama del mapa, zonas de la porteria de mazmorra, `OrdenDeMazmorra`),
  `OperacionesMazmorra.cs` (pixeles, raton, tecla mantenida, X del grupo y luz por memoria),
  `JuegoEnMarchaMazmorra.cs` (andador de pasillo = porte de `recorrer`; aplicar cada orden con precondicion;
  paradas de mazmorra; interpretar el clic del lider), `JuegoEnMarcha.cs` (DondeEsta/Sondear/PuntoVigente/
  EsperarReposo/FijarPorteria), `JuegoControlado.cs` (miembros nuevos con implementacion por defecto),
  `Compilaciones.cs` (x_grupo 0x294, luz 0x5F14), `Combate.cs` (ClaseDeParada 4..11);
  `src\DDCoop.Demonio\PartidaEnDisco.cs` (`Mapa`: lector DSON del mapa; los ids de zona son 4 BYTES, no cadenas),
  `JuegoReal.cs` (lector del mapa al lanzar/relanzar, `AClaseDePunto`, porteria `mazmorra` del lider, captura del
  lider, despacho `AOrden`/`AAccion`, fallo provocado tambien en ordenes de mazmorra);
  `src\DDCoop.Agente\Entradas.cs`/`Canal.cs` (modo `porteria mazmorra`, lista BLANCA c_*/p_*).
  Pruebas: `tests\DDCoop.Juego.Pruebas\MazmorraPruebas.cs`, `tests\DDCoop.Demonio.Pruebas\MazmorraRealPruebas.cs`
  (mapa de `ruinas-entrada` y `ruinas-3-salas` REALES = lo que da `mazmorra.py`; clic rooH->rooG = el MEDIDO en
  e2e_h3; despacho y captura del lider con el juego de pega). Fixture nuevo: `tests\datos\perfiles\ruinas-entrada`.
- **e2e_h4 escrito:** `herramientas\e2e_h4\e2e_h4.ps1` + `herramientas\e2e_h3\Conductor\Mision.cs` (`--modo mision`).
  Ruta: rooH -> corH (sconce) -> rooG (combate + tutorial_shovel) -> corG (escombros + combate) -> rooD -> retirada.
- **VERIFICACION CON UN JUEGO (P) — `e2e_h4.ps1 -Solo`, 23:35: RESULTADO BIEN a la primera** `[MEDIDO]`
  (`herramientas\e2e_h4\ejecuciones\20261006-233549-solo`): misión entera en el juego real por el `IJuego` real (puntos
  anunciados por `JuegoEnMarcha`, ordenes aplicadas por `AplicarOrdenDeMazmorra`, barrera propia en cada punto):
  `IrASala rooG` (clic = llama (802,682) + (0,-51): el signo de dy y la escala 55/7 confirmados en vivo; anduvo corH y
  paro ante `sconce` en la baldosa de marcha 3, 10,0 s) -> `Curio aqui mano` (up en x=1952: botin directo, 2,5 s) ->
  `Botin coger` (espacio; siguio andando, puerta, rooG, combate, 12,6 s) -> combate de rooG (7 acciones de heroe,
  cura, uno mismo, area, pasar) -> `FinDeCombate` con el botin abierto -> `Botin coger` -> `Curio tutorial_shovel mano`
  (sala: up + investigar, 7,5 s) -> `Botin coger` -> `IrASala rooD` (escombros en corG: `ObstaculoPendiente`, 7,9 s)
  -> `Obstaculo pala` (siguio: combate de pasillo, 9,0 s) -> combate de corG (9 acciones; esqueletos y bruja) ->
  `Botin coger` (siguio hasta rooD, 11,8 s) -> `RetirarDeMision` (confirmacion Si, 7 pulsaciones en los resultados,
  pueblo a los 15,9 s; 16,8 s) -> punto `Pueblo` -> la expedicion se cerro sola. 10 ordenes de lider, 16 acciones de
  combate, mision 202 s, total 268 s. Registro de P: `Quest fail loss` + `TownController: m_IsInputActive=1`; nada
  vivo; huella real intacta.
- **DOS JUEGOS, primera tanda (23:40-23:56): pasada 1 = FALLO por un defecto MIO, ya corregido** `[MEDIDO]`
  (`herramientas\e2e_h4\ejecuciones\20261006-234058-derivar`). Hasta el defecto todo coincidio: 18 COMMIT identicos
  seq 1..18; barreras identicas en 19 de 20 puntos (la otra, la PROVOCADA); resumen 20/20; huella 20/20; 149/149
  tiradas y 609/609 sucesos del registro identicos desde la primera orden tras la ultima carga; contadores de guid
  18/18. La desincronizacion provocada (`rules` de Beto estropeado tras sellar, en la orden 2 `Curio aqui mano` ante
  `sconce`) se canto en SU barrera (J2, Generador, `generador:rules`) y se REPARO SOLA con el grupo parado EN UN
  PASILLO con el pergamino del botin abierto: 36,9 s (recargan J1 y J2); tras recargar, los dos quedaron en `Reposo`
  (pasillo corH baldosa 3), la lider volvio a mandar `ir rooG` y los dos pararon otra vez ante la curiosidad (la
  partida guardada no la daba por usada). Puntos 12 y 14 de la seccion 9: MEDIDOS en este tramo.
  **TRAMPA PISADA (la 24 del laboratorio):** en la orden 18 (`ir rooD` desde rooG tras el botin) los DOS juegos
  dijeron NO_APLICADA: el panel derecho ensenaba el INVENTARIO y el detector tomo el ORO por la llama (llama «817,700»
  frente a la de verdad, ~802,626): el clic cayo fuera de la sala. `darkest.ir_a_sala` pulsa SIEMPRE la pestana del
  mapa antes; `Operaciones.MostrarMapa` ahora tambien. Y el conductor ya no espera un veredicto de barrera cuando
  NINGUN juego aplico la orden (el coordinador vuelve a conceder el turno). Se paro la tanda (todo cerrado limpio) y
  se relanzo a las ~23:58.
- **DOS JUEGOS, segunda tanda (23:58-00:05): pasada 1 = FALLO (1), mision COMPLETA en los dos** `[MEDIDO]`
  (`ejecuciones\20261006-235721-derivar`): 13 ordenes de lider, 19 acciones de combate (J1: 9, J2: 10), mision 279 s,
  total 398 s; 32 COMMIT identicos seq 1..32; barreras identicas 33/34 (la otra, la provocada); resumen 34/34; huella
  34/34; **625/625 tiradas y 1370/1370 sucesos** identicos; contadores de guid 32/32; reparacion en pasillo 37,4 s;
  los dos llegaron al pueblo (`Quest fail loss` + `TownController`) y vieron cerrarse la mision. El fallo: otra vez el
  primer `ir rooD` tras el botin (NO_APLICADA en los dos; el coordinador reconcedio y el segundo intento anduvo): la
  pestana del mapa no siempre entra justo tras cerrar el botin y yo no volvia a leer la llama entre reintentos.
  CORREGIDO como `mazmorra.elegir_sala`: en CADA intento (hasta 6) se pulsa la pestana y se relee la llama. Se paro
  la tanda y se relanzo a las ~00:07.
- **DOS JUEGOS, tercera tanda (00:07-00:21): pasada 1 = BIEN; pasada 2 = parada por mi (dos defectos nuevos)**
  `[MEDIDO]`. Pasada 1 (`ejecuciones\20261007-000551-derivar`): BIEN, 386 s, mision
  271 s, 12 ordenes de lider, 19 acciones de combate, reparacion 39,0 s, 625/625 tiradas, 1370/1370 sucesos,
  contadores 32/32. El relato confirma la causa del defecto anterior: primer intento con la falsa llama (817,700) y,
  al releer, la de verdad (855,586). Pasada 2 (`ejecuciones\20261007-001222-derivar`), dos defectos REALES:
  (1) **desincronizacion NO provocada** en `ir rooD` (seq 18): solo difiere el generador `presentacion` (rules y la
  huella, iguales). Causa medida en los registros: Ana necesito 2 clics «en el mapa» y Beto 3 (la falsa llama dos
  veces): la entrada no fue la misma. La falsa llama es la CIFRA NARANJA del monton de `inventario_4_2` (esquina
  816,701): con el inventario a la vista el clic caia en el inventario. CORREGIDO: `InterfazDeMazmorra.Llama`
  rechaza una «llama» en la franja de la cifra de cualquier casilla (prueba con la falsa medida y las cuatro llamas
  reales vistas). (2) **atasco tras reparar ante unos escombros**: al recargar, el grupo queda en el borde de la
  baldosa (x=1080 en corG) SIN el pergamino; andar no lo abre (4 «parado sin motivo» y bucle de `ir rooD`).
  CORREGIDO: escombros PENDIENTES (`content` 4; quitados = 0 con el `obstacle` fijo, medido en `ruinas-3-salas`)
  delante del grupo = punto `ObstaculoPendiente` aunque no haya pergamino; la orden `obstaculo` y el andador lo abren
  (`up` y, si no, un empujon). `dotnet test`: 810/5. Se relanzo a las ~00:28.

**Estado de los 15 puntos de la seccion 9 tras H4b** (UNO = medido con un juego real, `-Solo`; SJ = probado sin
juego; DOS = medido con dos juegos; NO = sin portar):
1. Puntos de mazmorra: Reposo (sala y pasillo), CuriosidadPendiente (pergamino y curiosidad de pasillo pendiente),
   ObstaculoPendiente, BotinPendiente, Pueblo -> UNO. HambrePendiente: codigo + SJ (la ruta no pasa por corC).
   TrampaPendiente: NO se anuncia (las trampas se PISAN solas al andar; desarmar no esta medido en el laboratorio).
   TurnoDeCampamento / DescansoDeCampamento: NO (acampada sin portar; Ruinas corta no la admite).
2. `Numero` creciente: el de JuegoReal, igual que en combate (no cambia). UNO.
3. `Actor`: null en los de lider, heroe en TurnoDeHeroe. UNO.
4. `Azar` fuera de combate: lleva `battle` dentro de la mazmorra [MEDIDO: E2 trampa 7 y hoy, `battle=98209` en
   corH]; en el pueblo no. La seccion 9 decia «sin battle»: CORREGIDO por la medida (cuelga de la incursion).
5. `Resumen` con lineas de navegacion: ya las llevaba el tramo (zona, baldosa, puerta, botin); la narracion queda
   fuera (no es firme). UNO.
6. `Estado` fuera de combate = huella de la partida normalizada (en el pueblo, sin incursion: `e0`). UNO.
7. `ConsultarPuntoAsync`: via `PuntoVigente`, que ahora entiende las paradas de mazmorra. UNO (orden `punto`).
8. Captura de la intencion del lider: porteria `mazmorra` (lista blanca c_*/p_*) + `InterpretarConfirmacionDeMazmorra`
   -> SJ (despacho y captura con el juego de pega). En el juego real con un raton de verdad: SIN MEDIR (la aceptacion
   va por la consola, que es una via valida del diseno: «decide en su juego o por la consola»).
9. `AlCapturarAccion` con `TipoAccion` de mazmorra e ids (sala por id, curiosidad `aqui` o por nombre/hash): SJ.
10. `AplicarAccionAsync` con precondicion: ir, curio (sala y pasillo), botin, obstaculo, retirada -> UNO; hambre,
    puerta, andar, trampa pisar, antorcha, fin -> codigo (sin ejercer en la ruta); acampada y objeto -> NO (dicen que no
    con el porque). Precondiciones probadas por la logica, no por casos de rechazo en vivo.
11. Sub-turnos de acampada: NO.
12. Soltar/cargar en cualquier punto de mazmorra: una parada de mazmorra anunciada es punto de reparacion
    (`EsperarReposo`); se mide con la desincronizacion provocada de la prueba de dos juegos (pendiente).
13. `AlCambiarPausa`: sigue inerte (igual que en combate).
14. Determinismo entre dos juegos: pendiente de la prueba de dos juegos.
15. Identificadores: ids de sala/zona de la partida (4 bytes), curiosidad por hash de nombre; ninguna coordenada en
    el protocolo (la coordenada del clic se calcula en cada juego desde su propia llama). SJ + UNO.

### Calentamiento (paso 0) — MEDIDO hoy
- **Combate cooperativo (`herramientas\e2e_h3\e2e_h3.ps1 -Pasadas 1`, 22:44): RESULTADO BIEN.** La base del combate
  real SIGUE SANA tras el antivirus. Numeros reales: duracion 238 s; apertura 30,8 s; dos juegos (P y Q) con reparto
  J1=H1,H2 J2=H7,H8; 8 acciones (monstruo, cura a aliado, uno mismo, area, pasar); mismos 8 COMMIT seq 1..8 sin
  huecos e identicos en los dos; 83/83 tiradas y 355/355 sucesos del registro identicos; huella de estado igual en
  9/10 barreras (la que difiere es la desincronizacion PROVOCADA); contadores de guid iguales 9/9; desincronizacion
  provocada (basura en `battle`) cantada en su barrera, atribuida a J2 y REPARADA SOLA en 30,7 s; victoria en los
  dos; latencia clic->aplicada en los dos juegos mediana 300 ms; nada vivo al cerrar; huella de partidas REALES
  intacta (`e3886ab2...`, 51 ficheros). Carpeta: `herramientas\e2e_h3\ejecuciones\20261006-224418-derivar`.
- **Modo manual (`herramientas\probar\probar_combate.ps1 -Prueba -SinCompilar`): NO acreditado — bloqueado por
  MEMORIA EXTERNA, no por un fallo nuestro.** Abrio el juego de Ana (P), entro en la mazmorra (26 s) y subio a la
  sala del combate (30 s); al ir a abrir el 2º juego (Beto, Q) la guarda de memoria se nego: compromiso al 100 %
  (otra sesion del PC —Project Zomboid— ocupa ~32 GB) con solo P abierto. La guarda hizo lo correcto (esperar 5 min
  y reintentar, hasta 60 min). Se PARO limpio (nada forzado; P se cerro al perder su entrada) para no bloquear la
  sesion ni retener memoria. El modo manual QUEDA PENDIENTE de una ventana con memoria holgada; la base del combate
  real que valida ya la acredito e2e_h3. [MEDIDO que el camino de PREPARACION del modo manual funciona hasta el
  punto de abrir el 2º juego.]
- **Linea base `dotnet test src\DDCoop.sln`: 773 pasan / 5 omitidas (las de juego) / 0 fallan.** Intacta.

### Lo medido tambien confirma donde esta la costura de H4b
El DEMONIO esta listo de sobra para la mazmorra: el coordinador `Expedicion.cs` (`ManejarPuntoPropio`, ~l.1200-1250)
YA concede al LIDER en `Reposo/Curiosidad/Trampa/Obstaculo/Hambre/Botin/DescansoDeCampamento`, al DUENO del heroe en
`TurnoDeHeroe/TurnoDeCampamento`, y CIERRA la expedicion en `Pueblo`; y la CONSOLA del demonio (`Programa.cs`) YA
parsea `lider <J>`, `intento ir <sala>`, `intento curio/trampa/obstaculo/hambre/botin/antorcha/objeto/acampar/
descanso/retirar/fin` (fabricas `AccionIncursion.De...` en `TiposComunes.cs` l.763-822). O sea: NO hay que tocar ni
el coordinador ni el protocolo ni la consola; H4b es PURAMENTE el lado del juego real.

### ESPECIFICACION ANCLADA de H4b (lo que falta implementar y verificar; para quien retome)
Camino minimo por CONSOLA (sin pulsar el mapa el jugador): la captura de lider con `Actor=null` (`Partida.
ProcesarMazmorraConcede`) queda INERTE en el real (`JuegoReal.SondearCaptura` sale pronto si `Actor` es null) y las
ordenes se aplican por ENTRADA SINTETICA (eventos propios que pasan la porteria siempre). Por eso **el agente NO hay
que tocarlo para un e2e_h4 dirigido por consola**; su lista blanca de mazmorra (zonas del mapa / pergaminos) solo
hace falta para el camino «el jugador decide en su juego» (H5b / modo manual de mazmorra), no para la aceptacion.

1. **`JuegoEnMarcha.DondeEsta`/`Sondear` (`src\DDCoop.Juego\JuegoEnMarcha.cs` l.457-516)** — hoy devuelve 3 clases
   (`ClaseDeParada`, def. en `Combate.cs` l.105): `TurnoDeHeroe`, `FinDeCombate`, `Reposo` (sala `rooX` con entrada
   activa y disco quieto; YA sirve para navegar). FALTA: (a) `Pueblo` cuando `s.Pantalla==Pueblo` y quieto (fin de
   mision); (b) los puntos de pergamino `CuriosidadPendiente/TrampaPendiente/ObstaculoPendiente/HambrePendiente/
   BotinPendiente` (reconocer la ventana por PIXELES: `mazmorra.py Mazmorra.ventana()`, INFORME mazmorra sec. 2) y
   la acampada (`TurnoDeCampamento`/`DescansoDeCampamento`). Ampliar el `enum ClaseDeParada` con esos valores.
2. **`JuegoReal.SondearPunto` (`src\DDCoop.Demonio\JuegoReal.cs` l.203-210)** — ampliar el `switch`
   `ClaseDeParada→ClaseDePunto` para las clases nuevas (hoy todo lo que no es TurnoDeHeroe/FinDeCombate cae en
   `Reposo`). `ClaseDePunto` 4..11 y `Pueblo` ya existen en `TiposComunes.cs`.
3. **`JuegoReal.AplicarAccionAsync` (l.494-535) + `EsOrdenDeMazmorra` (l.538-545)** — hoy toda orden de mazmorra
   devuelve `Aplicada=false` «no portada (H4b)». Sustituir por un despacho a metodos nuevos de `IJuegoControlado`/
   `JuegoEnMarcha`. ANTES de tocar nada, comprobar que el grupo esta en el punto que esa orden resuelve (seccion 9
   punto 10), si no `Aplicada=false` con el porque.
4. **Navegacion IR_A_SALA por ID** — `Operaciones.IrASala(dx,dy)` (l.429) YA anda a una sala CONTIGUA por DELTA de
   mapa (llama naranja, `Seguir`); es lo que e2e_h3 usa para subir a `rooG`. Para resolver `Opcion`=id de sala →
   (dx,dy) hay que portar el GRAFO del mapa de `mazmorra.Mapa` (lee `persist.map.json`; salas con `pos`, pasillos;
   `casillas_en_marcha`, `camino`), usando el codec DSON de `DDModManager.Core` (como `PartidaEnDisco`). Delta en
   pasos de sala (1 paso = 7 unidades de `pos` = 55 px, `Operaciones.PasoMapa`). Sala actual = `Situacion().Zona`.
   Esto es PORTABLE y VERIFICABLE sin juego con el `persist.map.json` real de `ruinas-entrada` como fixture: seria
   el primer paso del porte (crece el `dotnet test` sin abrir el juego).
5. **FIN_DE_MISION / RETIRADA** — pixeles: ventana «mision completada» (plantilla `combate_mision_completa` del
   laboratorio; NO esta en las plantillas del cooperativo: hay que anadirla) → «volver al pueblo» → resultados →
   pueblo; o abandono (sello + confirmar Si/No). INFORME mazmorra secciones 2 y 7.
6. **Determinismo de navegacion entre DOS juegos: SIN MEDIR** (INFORME mazmorra sec. 12). La barrera fuera de combate
   deberia cuadrar: `PartidaEnDisco.Huella` ya quita `stat_database`, contadores de guid y marcas de tiempo, y
   `battle=0`; con `rules` sellado en el punto + parche de ladridos (ya puesto en cada instancia) dos juegos deberian
   dar la misma huella al llegar a la sala siguiente. HAY QUE MEDIRLO: el riesgo real es un bucle de reparacion si
   una tirada de `rules` por baldosa (hallway_stress) o el `knowledge` de las casillas difiere.
7. **`herramientas\e2e_h4\e2e_h4.ps1`** — a crear, al estilo de `e2e_h4_dobles.ps1` pero lanzando DOS demonios de
   JUEGO REAL (como hace el conductor de `e2e_h3`): P anfitrion desde `ruinas-entrada`, Q seguidor; `lider J1`;
   `expedicion abrir`; el lider navega por consola (`intento ir <sala>`), resuelve el combate del camino (reutiliza
   E3b, que YA funciona), y termina (`intento fin` o `intento retirar`). Comprobar sobre lo que imprime cada proceso
   (no creer al Guardian): COMMIT identicos sin huecos, tiradas/sucesos iguales, huella igual en cada barrera, la
   mision se completa en los dos, desincronizacion provocada reparada, nada vivo y huella real intacta. Guarda de
   memoria `lab.py memoria` antes de cada juego (necesita una VENTANA con memoria holgada: con la otra sesion de
   Zomboid el compromiso ronda el 94-100 % y dos juegos solo caben a ratos).

### Por que esta sesion NO escribio código del juego real
Dos frenos a la vez: (a) la verificacion EN VIVO de H4b necesita DOS juegos reales a la vez, y la memoria del PC
esta copada por otra sesion (compromiso ~94-100 %): se pudo con el combate en una ventana buena, pero es inestable;
(b) el porte que falta (grafo de mapa + pergaminos por pixeles + acampada + FIN) es grande y, sin poder medirlo en
vivo con holgura, dejarlo a medias chocaria con las reglas del dueno (773/5 intacto, MEDIDO sobre supuesto, nada a
medias). Decision: NO arriesgar el arbol con código del juego real sin medir; dejar el calentamiento MEDIDO, la
linea base verde y esta especificacion anclada para que la siguiente sesion (con memoria holgada) ejecute los
puntos 1-7 de arriba y pase `e2e_h4`. El punto 4 (grafo de mapa) se puede adelantar con fixture, sin juego.

## 0. Estado y como retomar

**H4a HECHO el 2026-10-06 (sin lanzar el juego ni una vez; todo con dobles).** Lo siguiente es H4b: implementar sobre
el juego real lo que aqui es contrato (seccion 9) — espera a que el dueno resuelva el antivirus (ver AGENTS.md).

- **Medido** `[MEDIDO con dobles]`:
  - `dotnet build src\DDCoop.sln -nodeReuse:false -p:UseSharedCompilation=false` → 0 avisos, 0 errores.
  - `dotnet test src\DDCoop.sln -nodeReuse:false -p:UseSharedCompilation=false --no-build` → **707 pasan, 5 omitidas
    (las de juego real), 0 fallan** (linea base 690/5: +17 = 8 de mazmorra en el demonio, 4 de navegacion en el
    nucleo, 5 de las teorias del catalogo por el mensaje nuevo). No empeora nada.
  - `herramientas\e2e_h4_dobles\e2e_h4_dobles.ps1 -SinCompilar` → **RESULTADO: BIEN** con `-Reparacion todos` y con
    `-Reparacion difieren`: mision entera (18 ordenes), barreras identicas en 19 puntos, acampada con dos duenos,
    cierre al dar el fin; los dos demonios terminan solos, el 34333 sin abrir.
  - `herramientas\e2e_h3_dobles\e2e_h3_dobles.ps1 -SinCompilar` sigue en **BIEN** (no se rompio el combate).
- **Que hay / donde:**
  - `src\DDCoop.Nucleo\Protocolo\TiposComunes.cs`: `ClaseDePunto` 4..11 (puntos de mazmorra), `TipoAccion` 12..17
    (ordenes de mazmorra), `MotivoRechazoIncursion.NoEresLider`, fabricas y `Describir` de `AccionIncursion`.
  - `src\DDCoop.Nucleo\Protocolo\Basicos.cs`: `TipoMensaje.MazmorraConcede = 0x040B`.
  - `src\DDCoop.Nucleo\Protocolo\Mensajes456.cs`: `MsjMazmorraConcede` (RAID_LEAD_GRANT) + registro en el catalogo.
  - `src\DDCoop.Nucleo\Componentes\Expedicion.cs`: `OpcionesDeExpedicion.AvisoDeTurno` / `PlazoDeTurno`.
  - `src\DDCoop.Nucleo\Componentes\JuegoYConfiguracion.cs`: aclaracion del contrato de `IJuego` para la mazmorra
    (NO cambia ninguna firma; la mazmorra reutiliza la superficie existente).
  - `src\DDCoop.Nucleo\Dobles\MazmorraSimulada.cs`: navegacion determinista (mapa, pasillos, eventos, acampada).
  - `src\DDCoop.Nucleo\Dobles\OtrosDobles.cs`: `JuegoDoble` lleva la navegacion y la acampada; `JugarTurnoLocal`
    (combate y campamento), `JugarOrdenDeLider`.
  - `src\DDCoop.Demonio\Expedicion.cs`: `LibroDeExpedicion` (token de LIDER, entrada 0x05) y
    `CoordinadorDeExpedicion` (concesion al lider, ordenes de mazmorra, plazo de turno, re-retencion al detener).
  - `src\DDCoop.Demonio\JuegoReal.cs`: las ordenes de mazmorra devuelven `Aplicada=false` con «no portada (H4b)»
    (sigue compilando; no lanza nada).
  - `src\DDCoop.Demonio\Programa.cs` / `Configuracion.cs`: orden `lider`, ordenes de mazmorra en `intento`, lineas
    `EVT TURNO_LIDER` / `LIDER` / `TURNO_LENTO` / `TURNO_VENCIDO`, opciones `--plazo-turno` / `--aviso-turno`.
  - Pruebas: `tests\DDCoop.Demonio.Pruebas\MazmorraPruebas.cs` (8), `tests\DDCoop.Nucleo.Pruebas\MazmorraNavegacionPruebas.cs` (4).
  - `herramientas\e2e_h4_dobles\e2e_h4_dobles.ps1` (dos demonios como procesos con dobles, una orden).
- **Para retomar H4b:** (1) seccion 9 = lo que `JuegoReal` tiene que hacer cumplir; (2) seccion 11 = lo no hecho y
  los riesgos; (3) la referencia ejecutable es `JuegoDoble`/`MazmorraSimulada` (pruebas `El_doble...` y
  `MazmorraNavegacionPruebas`). Originales de lo pisado: `respaldos\h4a-20261006\`. Nada borrado.
- **PROPUESTA para los AGENTS.md** (no los toco; va aqui): en la seccion 4, la fila de la expedicion del cooperativo
  pasa a decir «Combate HECHO (E3a/E3b); mision FUERA de combate (token de lider, ordenes de mazmorra, acampada con
  varios duenos, plazo de turno, re-retencion al detener) HECHA con dobles (H4a): `herramientas\e2e_h4_dobles\`,
  `docs\DISENO-MAZMORRA-COOP.md`; su parte con el juego real = H4b». Texto completo en la seccion 13.

## 1. Que es, en un parrafo

Fuera de combate, un jugador es el LIDER de la mazmorra y los demas van con el. Las decisiones de navegacion NO son
entrada cruda: son ORDENES CON SENTIDO (ir a una sala, abrir una curiosidad, desarmar una trampa, comer, acampar,
fin...). El Guardian, cuando su juego se para en un punto de REPOSO o ante un evento de pasillo y las barreras de
todos coinciden, concede el «turno» al LIDER (RAID_LEAD_GRANT, el analogo de RAID_TURN_GRANT). El lider decide en su
juego (que captura la intencion de navegacion sin ejecutarla) o por la consola; el Guardian valida, le pone `seq` y
la difunde como RAID_COMMIT con el conjunto de generadores de SU juego; TODOS sellan y aplican; cada juego corre
solo hasta el punto siguiente y manda su barrera; el Guardian compara. Si difiere, reparacion por trasplante, igual
que el combate. En la ACAMPADA el reparto vuelve a mandar: cada habilidad de campamento la decide el DUENO de ese
heroe. EN COMBATE manda el reparto por turno; FUERA de combate, el lider: conviven sin pisarse.

## 2. El TOKEN DE LIDER (`LibroDeExpedicion`)

- **Donde vive:** en el REGISTRO ORDENADO, maquina `0x03 Expediciones`, entrada nueva `0x0305 LIDER` (`u16 jugador`).
  Lo ven igual todos, tambien el que llega despues (`LibroDeExpedicion.Lider`). Instantanea v2 (ademas del reparto,
  lleva el token; `RestaurarInstantanea` lo lee).
- **Quien lo fija:** SOLO el Guardian (`CoordinadorDeExpedicion.FijarLider`), igual que el reparto. `IdJugador.Ninguno`
  = sin lider designado: NO hay navegacion coordinada (cada juego navega por su cuenta, como en E3a; es el legado y
  el valor por defecto). Se exige que el lider sea el Guardian o un participante.
- **Como se cede:** (a) orden de consola `lider <J2 | 2 | 0>` (del anfitrion); (b) mensaje `TOKEN_SET`
  (`MsjTestigoFija`, 0x0405, ya existia «sin usar hasta H4'»): el lider actual (o el Guardian) lo manda al Guardian,
  que valida que el origen sea el lider efectivo o el propio Guardian y lo anota en el registro (como OWNERSHIP_SET).
- **Conviven token y reparto:** en un punto de combate (`TurnoDeHeroe`) manda el REPARTO (`DuenoEfectivo`); en un
  punto de mazmorra manda el LIDER (`LiderEfectivo`); en una acampada, cada habilidad va por el reparto y el
  abrir/cerrar del campamento por el lider. Nunca se conceden a la vez: el coordinador esta en UN punto.
- **Lider efectivo:** `LiderEfectivo()` = el token si esta conectado y participa; si cayo, el Guardian; si es
  `Ninguno`, no se concede navegacion. Cuando el lider cambia (consola, token, o caida del lider), si ahora mismo
  decide el lider se vuelve a conceder al nuevo; y si el grupo esta en reposo sin conceder (no habia lider y ahora
  si), empieza la navegacion desde ese punto (`FijarLider`).

## 3. Las ORDENES DE MAZMORRA (cada una: COMMIT con `seq` y conjunto de generadores, aplicada por `IJuego`, comparada por barrera)

Todas viajan por el MISMO RAID_INTENT → RAID_COMMIT → barrera del combate (reutilizan el camino). La orden es una
`AccionIncursion` con el `TipoAccion` que toque y, salvo la habilidad de campamento, con `Actor` NULL (es del grupo,
la da el lider). Fabricas en `AccionIncursion.De...`. El Guardian valida en `RecibirIntento` (rama del lider): que la
mande el lider del turno (si no, `NoEresLider`), que sea una orden de lider (`Actor` null y tipo de mazmorra; si no,
`AccionInvalida`) y que sea el turno vigente (`TurnoPasado`). SELLA el conjunto de generadores de SU juego en el
punto de decision; en el RESUMEN del tramo entra lo que el juego escribe al aplicarla (seccion 5 de DISENO-EXPEDICION
para la gramatica; aqui, lo que ponga `IJuego`/H4b).

| Orden | `TipoAccion` | Campos | Quien la da | Punto en que se concede |
|---|---|---|---|---|
| IR_A_SALA(destino) | `IrASala` | `Opcion`=id de sala | lider | `Reposo` |
| ANDAR_HASTA(baldosa) | `AndarHasta` | `Cantidad`=baldosa | lider | `Reposo` (en pasillo) |
| CRUZAR_PUERTA | `Puerta` | — | lider | `Reposo` (en pasillo) |
| CURIOSIDAD(cual, eleccion) | `Curio` | `IdContenido`=curio, `Opcion`=`mano|objeto|pasar`, `ItemUsado` | lider | `CuriosidadPendiente` |
| TRAMPA(eleccion) | `Trampa` | `Opcion`=`desarmar|pisar` | lider | `TrampaPendiente` |
| OBSTACULO(eleccion) | `Obstaculo` | `Opcion`=`pala|mano` | lider | `ObstaculoPendiente` |
| HAMBRE(eleccion) | `Hambre` | `Opcion`=`comer|ayunar` | lider | `HambrePendiente` |
| ANTORCHA(eleccion) | `Antorcha` | `Opcion`=`subir|elegir`, `Cantidad`=nivel | lider | `Reposo` |
| OBJETO_MAZMORRA(item, heroe) | `Objeto` (Actor null) | `IdContenido`=item, `Objetivos`=[heroe] | lider | `Reposo` |
| BOTIN(eleccion) | `Botin` | `Opcion`=`coger|dejar` | lider | `BotinPendiente` |
| ACAMPAR | `Campamento` (Actor null, `Opcion`=`acampar`) | — | lider | `Reposo` |
| HABILIDAD_CAMPAMENTO(heroe, id, obj) | `Campamento` (Actor=heroe) | `IdContenido`=habilidad, `Objetivos` | **DUENO del heroe** | `TurnoDeCampamento` |
| DESCANSO (REST) | `Campamento` (Actor null, `Opcion`=`rest`) | — | lider | `DescansoDeCampamento` |
| RETIRARSE_DE_MISION | `Retirada` (Actor null) | — | lider | `Reposo` / cualquier punto de lider |
| FIN (mision completada) | `FinDeMision` | — | lider | `Reposo` (sala final) |

`ClaseDePunto` nuevos (4..11): `CuriosidadPendiente`, `TrampaPendiente`, `ObstaculoPendiente`, `HambrePendiente`,
`BotinPendiente`, `TurnoDeCampamento` (con `Actor`=heroe), `DescansoDeCampamento`, `Pueblo` (mision terminada → el
Guardian cierra la expedicion solo). La barrera los compara como cualquier punto (clase + actor + generadores +
resumen + huella de estado): dos juegos que han hecho lo mismo se paran en el mismo punto.

## 4. Estados y sucesos de C-9: como encajan y que queda fuera

- **Muerte de un heroe (cambio de propiedad).** Un heroe muerto simplemente deja de recibir turnos; su entrada del
  reparto se vuelve inerte (nunca sera `Actor` de un `TurnoDeHeroe` ni de un `TurnoDeCampamento`). El TOKEN DE LIDER
  NO cambia por una muerte. Si TODOS los heroes de un jugador mueren, ese jugador sigue conectado y puede seguir
  siendo lider (lleva la mazmorra aunque no controle ningun heroe). Encaja YA (el doble mata heroes en combate; la
  acampada usa `HeroesVivos`). SIN HACER: liquidacion del heroe muerto al volver al pueblo (SETTLEMENT, H6).
- **Heroe que un jefe MUEVE o ENCANTA.** Decision `[DECISION H4a]`: el turno de un heroe movido/encantado por un jefe
  lo resuelve el JUEGO solo, como un turno de monstruo — NO es un punto de decision (no se anuncia `TurnoDeHeroe`;
  cae dentro del tramo). Asi sigue siendo determinista y la barrera siguiente compara el resultado (rangos, vida).
  «De quien es su turno entonces»: de NADIE; decide el juego. FUERA de esta primera version: un jefe que obliga al
  JUGADOR a elegir una accion hostil (ahi habria que conceder el turno al dueno con una marca de «encantado»); hoy no
  se modela (el doble no tiene jefes).
- **Acampada con varios duenos (una sola pantalla).** Resuelto con un SUB-TURNO por heroe: al ACAMPAR, el coordinador
  concede un `TurnoDeCampamento` a cada heroe vivo POR RANGO (1..4), y cada uno lo decide SU dueno (el reparto), no el
  lider; agotados los heroes, concede el `DescansoDeCampamento` al LIDER, que da el REST y cierra el campamento. Asi
  varios jugadores comparten la pantalla con un orden fijo y sin un sub-token aparte. `[MEDIDO con dobles]` con el
  reparto J1=1,2 J2=7,8: las 4 habilidades las decidieron sus duenos (H1,H2→J1; H7,H8→J2), dos duenos en una pantalla.
- **Emboscada tras acampar.** Al dar el DESCANSO puede saltar un combate (el doble lo provoca con
  `MazmorraSimulada.EmboscadaTrasDescanso`): el descanso termina en `TurnoDeHeroe` en vez de `Reposo`, y el combate
  sigue el camino normal. Encaja YA. SIN MEDIR en el juego real (H4b).

## 5. Plazo de turno / de lider, y re-retencion al detener (huecos MEDIOS de la revision V3, traidos a H4a)

- **Turno sin plazo (MEDIA).** Antes `Conceder` no armaba ningun temporizador: un jugador (o el LIDER) que no decide
  paraba a todos. Ahora `ConcederHeroe`/`ConcederLider` arman un plazo (`OpcionesDeExpedicion.AvisoDeTurno` /
  `PlazoDeTurno`; consola `--aviso-turno` / `--plazo-turno`; por defecto AVISO a los 60 s, CESION a los 180 s; `0` =
  sin plazo). A los `AvisoDeTurno`: AVISO (`TURNO_LENTO`, evento `AlAvisarTurno(dueno, turno, false)`), sin quitar el
  turno. A los `PlazoDeTurno`: el turno —o el token de lider— **PASA AL GUARDIAN**, que decide el (`ConcederHeroe`/
  `ConcederLider` con `forzarDueno: Yo`); `TURNO_VENCIDO`, `AlAvisarTurno(.., true)`. NO se decide por el jugador
  (pasar cuesta estres): solo se avisa y se cede. El Guardian NUNCA tiene plazo (es la autoridad). Una intencion que
  llega tras el vencimiento se rechaza con motivo claro (`NoEresLider`: el turno ya lo tiene el Guardian; el token
  sigue siendo del jugador, asi que el proximo punto vuelve a el). `[MEDIDO con dobles]`
  `El_turno_del_lider_que_no_decide_avisa_y_pasa_al_Guardian...`.
- **Re-retener la entrada al DETENER (LEVE).** Antes `Parar` solo difundia la pausa. Ahora, al detener por
  cortacircuitos, el Guardian y cada participante RE-RETIENEN la entrada (`FijarBloqueoDeEntradaAsync(true)`), mas
  fuerte que la captura por turno; se libera al reanudar (en el RESUME, y por el trasplante de la ronda de
  reanudacion) o al cerrar. `[MEDIDO con dobles]` `Al_detener_por_cortacircuitos_se_re_retiene_la_entrada...`.

## 6. Reparacion y cortacircuitos: lo mismo que el combate

Se reutiliza ENTERO lo de `Expedicion.cs`: si una barrera difiere, el Guardian anota la atribucion y REPARA con una
ronda de sincronizacion (trasplante de su partida en el mismo `seq`); el cortacircuitos (modo degradado tras
`MaxReparacionesPorMision`, parada si ni degradado se sostiene) y las pausas de jugador son iguales. La navegacion
usa el generador `rules` (una tirada de «estres de pasillo» por baldosa, como el juego): una deriva se detecta y se
repara igual que en combate. `[MEDIDO con dobles]` `Una_desincronizacion_en_navegacion_se_detecta...`.

**Puntos de reposo fuera de combate:** el juego guarda en CADA baldosa [MEDIDO-LAB, `reparacion_fuera_de_reposo.py`],
asi que un punto de mazmorra (sala, pasillo entre baldosas, evento) ES un punto de reparacion valido: no hace falta
nada nuevo. `ForzarGuardadoAsync` ya vuelve «en un punto de reparacion». Una mision larga NO necesita primitivos
nuevos: el trasplante en cualquier baldosa basta (el doble lo hace; el real, H4b).

## 7. El doble: `MazmorraSimulada` + `JuegoDoble`

- `MazmorraSimulada` lleva un MAPA fijo y determinista (no es Darkest; imita puntos, pasillos con baldosas, eventos y
  combate de sala): `rooENTRADA` → pasillo `corA` (curiosidad en baldosa 1, trampa en 2, hambre en 3) → `rooSALA1`
  (combate de 2) → pasillo `corB` (obstaculo en 1) → `rooFINAL` (final). Estado de navegacion (sala, destino,
  baldosa, comida, antorcha, evento pendiente, campamento, mision terminada) entra en el GUARDAR/CARGAR y en la
  HUELLA (version de partida 2): dos juegos sincronizados lo tienen igual y el trasplante lo conserva.
- `Aplicar` despacha las ordenes de mazmorra (y las de campamento) antes del combate; `Avanzar` anda el pasillo
  hasta el siguiente paron (evento o puerta), entra en la sala (combate o reposo), lleva la acampada (turno por heroe
  → descanso → reposo o emboscada) y, terminada la mision, da `Pueblo`. Tras un trasplante, `ClaseDePuntoActual`
  dice donde quedo el juego (combate, campamento, evento, reposo o pueblo), no solo «reposo».
- `JuegoDoble.JugarTurnoLocal` juega el turno de un heroe (combate: golpe; campamento: vendarse); `JugarOrdenDeLider`
  «pulsa» una orden del lider pasando por la captura de lider (`CapturaDeTurno.Actor` null).
- `ANDAR_HASTA` y `CRUZAR_PUERTA`: el doble los acepta y valida (navegando, sin evento pendiente), pero el camino
  principal usa IR_A_SALA (que anda hasta el siguiente evento o la puerta). El andar baldosa a baldosa fino lo hara
  H4b; aqui son ordenes validas que avanzan la navegacion en curso.

## 8. Pruebas y salidas reales

```
dotnet build src\DDCoop.sln -nodeReuse:false -p:UseSharedCompilation=false        → 0 Warning(s) 0 Error(s)
dotnet test  src\DDCoop.sln -nodeReuse:false -p:UseSharedCompilation=false --no-build
  DDCoop.Nucleo.Pruebas   442 pasan   (navegacion determinista, guardar/cargar, ordenes que no valen, catalogo)
  DDCoop.Demonio.Pruebas   96 pasan   (mision entera 2 y 4 jugadores, no-lider rechazado, cesion del token,
                                       desincronizacion en navegacion reparada, acampada con dos duenos,
                                       plazo de turno con cesion al Guardian, re-retencion al detener)
  Total: 707 pasan, 5 omitidas (las de juego real), 0 fallan.
```

`herramientas\e2e_h4_dobles\e2e_h4_dobles.ps1 -SinCompilar` (dos demonios como PROCESOS con dobles, una orden; cada
pasada en `ejecuciones\<fecha>\` con `salida-Ana.txt`, `salida-Beto.txt` y los `demonio.log`):

```
RESULTADO: BIEN - mision cooperativa entera fuera de combate con el lider, acampada con dos duenos y cierre al dar el fin; barreras identicas en todos los puntos.
  el Guardian ordeno 18 acciones con seq 1..18, sin huecos
  Beto recibio los mismos 18 COMMIT, identicos (seq, accion y conjunto de generadores a sellar)
  paso por navegacion/curiosidad/botin/trampa/hambre/obstaculo/acampada/descanso/fin
  las 4 habilidades de campamento las decidio el DUENO de cada heroe (H1,H2 -> J1; H7,H8 -> J2)
  barreras IDENTICAS en 19 puntos y ninguna distinta
```

Comprueba, SOBRE LO QUE IMPRIME CADA PROCESO (sin creer al Guardian): las `BARRERA_MIA` de Ana y Beto identicas en
todos los puntos; los COMMIT sin huecos e identicos en Beto; que cada orden de navegacion la dio el lider y cada
habilidad de campamento su dueno; que la mision pasa por todos los eventos y se cierra al dar el fin. Tambien con
`-Reparacion difieren`: BIEN.

## 9. LO QUE `IJuego` DEBE CUMPLIR PARA H4b (cada punto comprobable; referencia ejecutable: `JuegoDoble`/`MazmorraSimulada`)

NO hacen falta metodos nuevos: la mazmorra reutiliza la superficie de `IJuego` del combate, con estos contratos:

1. **`AlLlegarAPunto` produce tambien los PUNTOS de mazmorra** de `ClaseDePunto` 4..11, UNA vez cada vez que el grupo
   queda a la espera de una decision: `Reposo` (sala/pasillo quieto, aceptando entrada), `CuriosidadPendiente`,
   `TrampaPendiente`, `ObstaculoPendiente`, `HambrePendiente`, `BotinPendiente` (pergamino abierto),
   `TurnoDeCampamento` (con `Actor`=heroe, en una acampada), `DescansoDeCampamento`, `Pueblo` (ya en el pueblo).
   Comprobar: nº de puntos de un pasillo = eventos + 1 (la sala al final); nunca a mitad de animacion.
2. **`PuntoDeExpedicion.Numero`** estrictamente creciente, tambien a traves de un trasplante (igual que en combate).
3. **`Actor`** = el heroe en `TurnoDeHeroe` y en `TurnoDeCampamento` (id de plantel); null en los puntos de lider.
   Fuente: la memoria / la partida tras guardar; nunca un nombre traducido.
4. **`Azar`** = los generadores situados leidos con el juego parado; FUERA de combate NO existe `battle` (solo
   `rules`, `presentacion`, `anonimo`). Comprobar: dos lecturas separadas 2 s en un punto dan lo mismo.
5. **`Resumen`** = seccion 5 de DISENO-EXPEDICION, del tramo que acaba en ese punto (incluidas las lineas de
   navegacion: `move to area`, `Moved onto areatile N`, `Door!`, `Narration: entry type: trap/obstacle/...`, `Loot:`,
   pero NO las tiradas de azar, que las cubre el conjunto posterior). Comprobar: dos juegos gemelos que aplican las
   mismas ordenes de mazmorra dan la misma huella en cada punto (aceptacion de `e2e_h4`, con el real).
6. **`Estado`** = huella de estado leida tras el guardado del punto. FUERA de combate `Battle`=0; `Partida` =
   SHA-256 de la partida de incursion normalizada (zona, baldosa, inventario, luz, mapa). Comprobar: lo mismo.
7. **`ConsultarPuntoAsync`** tras un trasplante devuelve el punto en que quedo el juego (combate, campamento, evento,
   reposo o pueblo), con `Azar` y `Estado` LEIDOS EN ESE MOMENTO; `FinDeCombate` se devuelve como `Reposo`; en
   transito, null. Comprobar: tras `SellarAzarAsync(X)`, la consulta trae X.
8. **`FijarCapturaAsync` con `CapturaDeTurno.Actor` NULL y `Captura`** = capturar la INTENCION DE NAVEGACION del
   lider (elegir sala en el mapa, pulsar un boton del pergamino de curiosidad/hambre/botin, `up` de puerta, clic
   derecho en la lena para acampar...): lista BLANCA de lo que confirma una orden de mazmorra; lo demas (mover el
   raton, abrir el mapa para mirar) pasa. Con un heroe en `Actor` sigue siendo captura de combate o de campamento.
   Comprobar: en `Retenida` ningun clic cambia la partida ni los generadores.
9. **`AlCapturarAccion`** entrega la orden de mazmorra como `AccionIncursion` con el `TipoAccion` que toque (seccion
   3), identificadores que valen en todas las maquinas (id de sala/curiosidad/habilidad/plantel; nunca coordenadas),
   `Actor` null salvo la habilidad de campamento, y `Turno` = el del `RAID_LEAD_GRANT` (o del `RAID_TURN_GRANT` de
   campamento). Entregada UNA, vuelve a `Retenida`.
10. **`AplicarAccionAsync`** aplica una orden de mazmorra (con `Actor` null, salvo campamento). ANTES de tocar nada
    comprueba que el grupo esta en el punto que esa orden resuelve (p. ej. CURIOSIDAD solo si hay un pergamino de
    curiosidad abierto; IR_A_SALA solo si la sala es contigua y el grupo esta quieto); si no, `Aplicada=false` con el
    porque y nada cambia. Aplica por entrada sintetica / eventos propios y vuelve cuando el registro confirma el
    arranque. Comprobar: con una sala no contigua o un evento que no toca, `Aplicada=false` y la partida intacta.
11. **Los sub-turnos de la ACAMPADA** se anuncian como `TurnoDeCampamento` (uno por heroe, por rango) y acaban con
    un `DescansoDeCampamento`; el juego aplica cada habilidad de campamento sobre su objetivo y el REST cierra la
    pantalla. Comprobar: nº de `TurnoDeCampamento` = heroes vivos; el REST deja `bs_none`/sala.
12. **`SoltarPerfilAsync` + `CargarPerfilAsync`** valen en cualquier punto de mazmorra (el juego guarda en cada
    baldosa): tras cargar, `AlLlegarAPunto` anuncia donde quedo (reposo, evento, campamento, combate), tambien en el
    juego del Guardian (politica «todos»).
13. **`AlCambiarPausa`** se dispara tambien en una carga de zona o en una asercion fuera de combate (hoy inerte en
    `JuegoReal`: es de H4b, igual que en combate).
14. **Determinismo que el protocolo supone** `[por MEDIR en el real]`: misma partida CARGADA + mismo conjunto sellado
    + misma orden de mazmorra = mismo resumen, mismo conjunto posterior y misma huella de estado. Riesgos conocidos:
    la narracion (no es senal firme), el cleptomano que abre una curiosidad solo (lineas `Loot:` sin orden previa),
    el orden de las tiradas de `rules` por baldosa frente a los ladridos de presentacion (parche de 3 bytes del
    laboratorio). Lo que lo rompa lo para el cortacircuitos, pero hay que medirlo.
15. **Identificadores**: id de sala/zona y de curiosidad de los ficheros del juego, id de plantel y guid del
    registro; nunca coordenadas de pantalla ni texto traducido; las lineas del resumen en ASCII.

[H4b, 2026-10-06 noche] `JuegoReal` despacha las ordenes de mazmorra a `JuegoEnMarcha.AplicarOrdenDeMazmorra` y los
puntos de mazmorra se anuncian (`JuegoEnMarcha.ParadaDeMazmorra`). Estado punto a punto: seccion 0.0 («Estado de los
15 puntos»). Lo que dice que no, con el porque: acampada (11), objetos fuera de combate, desarmar trampas.

[H4c, 2026-10-16] Ya NO dicen que no: acampada (punto 11: un `TurnoDeCampamento` por heroe vivo por rango, con su
heroe en `Actor`, y un `DescansoDeCampamento`; tras cargar en la tregua se retoma desde el primero), objeto fuera de
combate y trampas VISTAS (`TrampaPendiente` delante: desarmar o pisar). Estado orden a orden: tabla de la seccion 0.00.

## 10. Contratos nuevos y por que

- **`ClaseDePunto` 4..11** (mazmorra): el demonio necesita saber QUE decision pide cada punto para conceder al lider
  o al dueno y para que el cliente sepa que ordenes valen; se comparan como cualquier punto. Se anaden al final (son
  parte del cable); un valor desconocido no rompe la lectura.
- **`TipoAccion` 12..17** (`IrASala`, `AndarHasta`, `Trampa`, `Obstaculo`, `Hambre`, `FinDeMision`; mas `Puerta`,
  `Curio`, `Botin`, `Campamento`, `Antorcha`, `Objeto`, `Retirada` que ya existian): las ordenes con sentido viajan
  en la misma `AccionIncursion` que una accion de combate, asi reutilizan RAID_INTENT/RAID_COMMIT.
- **`MsjMazmorraConcede` (RAID_LEAD_GRANT, 0x040B)**: el analogo de RAID_TURN_GRANT para el lider. Mensaje NUEVO en
  vez de tocar RAID_TURN_GRANT (que no cambia su forma: no se rompe el combate ni sus pruebas de bytes). La orden que
  propone el lider y su commit van por los mensajes del combate SIN cambios.
- **`MotivoRechazoIncursion.NoEresLider`**: una orden de mazmorra de quien no es el lider del turno.
- **`OpcionesDeExpedicion.AvisoDeTurno` / `PlazoDeTurno`**: el plazo de turno (seccion 5). No se tocan los demas
  plazos.
- **`LibroDeExpedicion` entrada `0x0305 LIDER`** e instantanea v2: el token en el registro ordenado (como el reparto).
- **`TOKEN_SET` (`MsjTestigoFija`)** pasa a tener manejador (el Guardian lo valida y anota); antes estaba «sin usar».

Las aclaraciones del contrato de `IJuego` (seccion 9) NO cambian ninguna firma: la mazmorra reutiliza
`AlLlegarAPunto`, `ConsultarPuntoAsync`, `FijarCapturaAsync`, `AlCapturarAccion`, `AplicarAccionAsync`.

## 11. Lo que NO esta hecho, limites y riesgos

> [H4c, 2026-10-16] Tras H4c quedan SIN HACER: objetos sobre una curiosidad (salvo la pala de los escombros),
> centrar/arrastrar el mapa, «seguir» tras completar la mision, cerrar los avisos del pueblo, `AlCambiarPausa`, la captura
> del lider con un raton de verdad (y no hay zona de porteria para la lena ni para el estandarte de la acampada: hoy la
> acampada se decide POR LA CONSOLA), la acampada con menos de cuatro heroes (barras junto al fuego medidas con cuatro),
> una reparacion A MITAD de la acampada en dos juegos (la recarga en la tregua esta medida con
> un juego) y saber en el instante si un desarme salio bien (se sabe al pisar la baldosa). Riesgos: el resultado de
> desarmar depende de una tirada (sellada: igual en todos los juegos); la deteccion de una trampa oculta que salta sin
> narracion es por el paron sobre su baldosa; volviendo sobre una trampa ya saltada el grupo se paro 9 s una vez
> (`deaths_door`) [PLAUSIBLE: vuelve a saltar].
>
> [H4b, 2026-10-06 noche] Lo de abajo es de H4a. Tras H4b: la mision fuera de combate YA corre en el juego real
> (seccion 0.0: verificada con un juego; dos juegos en curso). Siguen SIN HACER: acampada en el real (sub-turnos,
> raciones, REST, emboscada), objetos fuera de combate y sobre curiosidades (salvo la pala propuesta), desarmar
> trampas, volver atras por un pasillo, centrar/arrastrar el mapa (mapas mayores que el panel), «seguir» tras
> completar la mision, cerrar los avisos del pueblo, `AlCambiarPausa`, y la captura del lider con un raton DE VERDAD
> en el juego (solo probada sin juego).

- **Nada ha tocado el juego real.** Todo `[MEDIDO]` es con `JuegoDoble`, que NO imita Darkest: imita puntos,
  generadores, partida que se trasplanta y registro por guid. La seccion 9 es un contrato sin implementar en
  `JuegoReal` (H4b, cuando el antivirus este resuelto).
- **El mapa del doble es un pasillo lineal de 3 salas** con un combate y un evento de cada tipo: exagera lo justo
  para la prueba. El mapa real (grafo, saltos de sala, puertas secretas, varias regiones, DLC) lo maneja H4b leyendo
  la partida (`estado_partida.mapa`, `mazmorra.py Mapa`).
- **ANDAR_HASTA y CRUZAR_PUERTA** son finos en el diseno pero el doble los colapsa en «avanza la navegacion»; el
  andar baldosa a baldosa preciso es de H4b. IR_A_SALA es la orden principal.
- **Un jefe que obliga al JUGADOR a actuar hostil** (encantamiento con decision) NO se modela (seccion 4); el doble
  no tiene jefes. Los movimientos/encantamientos que resuelve el juego solo, si (caen en el tramo).
- **Liquidacion (SETTLEMENT) al volver al pueblo** y el pueblo simultaneo son H6/H7: aqui la mision solo se CIERRA al
  dar el fin o la retirada; lo que vuelve de la mazmorra no se reparte todavia.
- **El plazo de turno** avisa en el Guardian (log + evento `AlAvisarTurno`) y la CESION se difunde (el nuevo
  RAID_LEAD_GRANT con dueno=Guardian lo ven todos); el AVISO a todos los demas por un mensaje propio es cosmetico y
  queda para H5 (la App). El token NO cambia al vencer: solo el turno pasa al Guardian; el proximo punto vuelve al
  lider.
- **Sin medir en el real:** determinismo del resumen de navegacion entre dos juegos, acampada en la campana (el
  laboratorio solo la midio en un escenario de pega), emboscada nocturna, la Rompescudos, inventario lleno al coger
  botin, desarmar una trampa (el laboratorio solo sabe pisarla). Lista del laboratorio:
  `..\Darkest Laboratorio\investigacion\mazmorra\INFORME.md` seccion 12.

## 12. Trampas pisadas en H4a

1. `[MEDIDO con dobles]` **Tras un trasplante a mitad de navegacion, cargar debe anunciar el PUNTO REAL, no `Reposo`.**
   La primera version de `JuegoDoble.CargarPerfilAsync` anunciaba siempre `Reposo` (o `TurnoDeHeroe`): al reparar ante
   una curiosidad, el juego quedaba en `corA` con un evento pendiente pero se anunciaba `Reposo`, el lider mandaba
   IR_A_SALA y el doble lo rechazaba («el grupo ya esta andando un pasillo») en bucle. Se arreglo con
   `MazmorraSimulada.ClaseDePuntoActual` (combate/campamento/evento/reposo/pueblo).
2. **La concesion al lider NO puede romper la linea base de E3a.** Si no hay lider designado (`Ninguno`), el
   coordinador NO concede en `Reposo`/`FinDeCombate`: deja `EsperandoBarreras` (cada juego navega por su cuenta, como
   antes). Las pruebas de combate no fijan lider → siguen igual.
3. **El token de lider NO va en la firma del libro** (`FirmaDelLibro`): fijarlo no debe reemitir la linea
   `EVT EXPEDICION` (lo fija `ProgramaPruebas` byte a byte). Va por su propio evento `AlCambiarLider` → `EVT LIDER`.
4. **La linea de cierre vs. la de reparto.** El guion e2e confundia `EVT EXPEDICION abierta=no mision=0` (reparto,
   antes de abrir) con el cierre; el cierre es `abierta=no mision=[1-9]`.
5. **Al vencer el plazo, el turno pasa al Guardian con `forzarDueno`, no cambiando el token**: `LiderEfectivo` sigue
   devolviendo el token, asi que el siguiente punto se concede al lider de nuevo; una orden tardia del lider original
   se rechaza con `NoEresLider` (no `TurnoPasado`), que tambien es un motivo claro.

## 13. Texto propuesto para la seccion 4 del `AGENTS.md` del cooperativo (reemplaza la fila de la expedicion)

> | Expedicion cooperativa: COMBATE por decisiones (reparto, turno, intencion → COMMIT → sellar/aplicar → barrera;
> reparacion, cortacircuitos, jugador en pausa) y MISION FUERA DE COMBATE (token de LIDER, ordenes de mazmorra con
> sentido — ir a sala, curiosidad, trampa, obstaculo, hambre, botin, antorcha, objeto, acampar con varios duenos,
> retirarse, fin —, plazo de turno con cesion al Guardian, re-retencion de la entrada al detener) |
> `src\DDCoop.Demonio\Expedicion.cs`; contratos en `DDCoop.Nucleo`; `docs\DISENO-EXPEDICION.md` (combate) y
> `docs\DISENO-MAZMORRA-COOP.md` (mazmorra, H4a) | COMBATE: HECHO con dobles (E3a) y en dos juegos reales (E3b,
> `e2e_h3`). MAZMORRA: HECHA con dobles (H4a, `herramientas\e2e_h4_dobles\`: mision entera, acampada con dos duenos,
> barreras identicas en 19 puntos; 707 pruebas). Su parte con el juego real = H4b (espera al antivirus). |
>
> Ademas, en la lista de huecos de V3: el «turno sin plazo» y el «re-retener la entrada al detener» (los dos MEDIOS/
> LEVE que V3 paso a H4a) quedan CERRADOS con dobles (ver `docs\DISENO-MAZMORRA-COOP.md` seccion 5).

### 13.b [H4b, 2026-10-07] Texto propuesto para la seccion 4 del AGENTS.md (sustituye al de arriba; no aplicado)

> | Expedicion cooperativa: COMBATE (reparto, turno, intencion -> COMMIT -> sellar/aplicar -> barrera; reparacion,
> cortacircuitos, pausa) y MISION FUERA DE COMBATE (token de LIDER, ordenes de mazmorra con sentido, plazo de turno,
> re-retencion al detener) | `src\DDCoop.Demonio\Expedicion.cs` y `JuegoReal.cs`; `src\DDCoop.Juego\JuegoEnMarchaMazmorra.cs`,
> `Mazmorra.cs`, `OperacionesMazmorra.cs`; `PartidaEnDisco.Mapa`; agente `porteria mazmorra`; `docs\DISENO-EXPEDICION.md`
> y `docs\DISENO-MAZMORRA-COOP.md` | COMBATE: HECHO (E3a dobles; E3b dos juegos reales, `e2e_h3`; re-acreditado el
> 2026-10-07 tras H4b: BIEN). MISION: HECHA con dobles (H4a) y en DOS JUEGOS REALES (H4b, `herramientas\e2e_h4\e2e_h4.ps1
> -Pasadas 3` = BIEN 3 de 3 SEGUIDAS tras los ultimos cambios, 01:16-01:37 del 2026-10-07, ~6 min por pasada): ir a sala
> por id, curiosidad de pasillo y de sala, botin, escombros (tambien tras recargar delante de ellos), combates del
> camino, retirada al pueblo; 625/625 tiradas y 1370/1370 sucesos iguales; desincronizacion provocada reparada en un
> pasillo en 27-30 s. SIN PORTAR: acampada, objetos fuera de combate, desarmar trampas, volver atras,
> mapas que no caben en el panel; captura del lider con raton de verdad solo probada sin juego. |
>
> Trampas nuevas (H4b): (13) con el INVENTARIO a la vista la cifra naranja del monton de una casilla pasa por la llama
> del mapa: `IrASala` pulsa la pestana del mapa y relee la llama en CADA intento, y la cifra se descarta. (14) el
> generador `presentacion` diverge entre dos juegos SIN que difiera nada de juego (arranques/paradas al andar,
> fotogramas pintados): se SELLA en cada COMMIT pero la barrera NO lo compara (`ConjuntoDeAzar.SeComparaEnLaBarrera`;
> `docs\DISENO-EXPEDICION.md` 8.1); `rules`, `battle`, `anonimo`, resumen y huella SI se comparan. (15) tras RECARGAR
> ante unos escombros no sale el pergamino y ni `up` ni empujar lo sacan: `ObstaculoDelante` (content 4) los anuncia
> como `ObstaculoPendiente` y `AbrirObstaculo` retrocede hasta cruzar el borde de baldosa y vuelve a avanzar (11-12 s).
> (16) la aceptacion de la mision pide DOS juegos y tres pasadas de ~6 min: con otra sesion pesada en el PC la guarda
> de memoria hace esperar.

### 13.c [H4c, 2026-10-16] Texto propuesto para la seccion 4 del AGENTS.md (se anade a 13.b; no aplicado)

> | Ordenes de mazmorra que faltaban (H4c): ACAMPADA (lena + racion; un sub-turno por heroe que decide SU dueno; descanso;
> emboscada; se retoma tras cargar en la tregua), OBJETO fuera de combate, TRAMPA vista (desarmar / pisar) y oculta
> (tambien sin narracion), ANDAR hasta una baldosa, VOLVER ATRAS, PUERTA (tambien pasada del marco), HAMBRE, ANTORCHA, FIN
> | `src\DDCoop.Juego\JuegoEnMarchaMazmorra.cs`, `Mazmorra.cs` (`DatosDeIncursion`, `HabilidadDeAcampada`, acampada e
> inventario en `InterfazDeMazmorra`), `OperacionesMazmorra.cs`; `src\DDCoop.Demonio\PartidaEnDisco.Mapa` (grupo,
> inventario, acampada, hambre); `AccionIncursion.DeAcampar(comida)`; consola `acampar [0|2|4|8]`; estados de partida en
> `herramientas\e2e_h4\estados\` (`ruinas-media-entrada`, `ruinas-casi-completa`, `medir-coPQ-trampa-vista`) y como se
> hicieron en `herramientas\e2e_h4\medir\`; `docs\DISENO-MAZMORRA-COOP.md` 0.00 | Con UN juego (`e2e_h4b.ps1 -Solo`; planes
> `media`, `fin`, `trampa`): BIEN. Con DOS juegos (`e2e_h4b.ps1 -Pasadas 3`, ~7 min por pasada) = BIEN 3 de 3 (2026-10-16
> 12:21-12:41): acampada con dos duenos, objeto, trampa oculta, hambre, volver atras, andar, puerta, antorcha, retirada;
> 826/826 tiradas y 1199/1199 sucesos; reparacion 21 s. Solo con UN juego: fin, desarmar/pisar una trampa vista, ayunar. |
>
> Trampas nuevas (H4c): (17) recien entrado en un pasillo la X del grupo aun es la de la sala: tras el clic en el mapa
> se espera a que cambie. (18) las narraciones `trap` y `camp` NO son firmes: una trampa oculta que salta se reconoce por
> el paron sobre su baldosa y la acampada por `OnPanelChanged()`. (19) no se puede acampar en la primera sala. (20) el
> desarme se sabe al PISAR la baldosa (la trampa sigue si fallo). (21) parar una tarea de Git Bash en segundo plano NO mata
> el `bash guion.sh` hijo: un vigilante viejo lanzo una segunda prueba a la vez (dos juegos en la raiz P); los
> vigilantes se buscan por linea de ordenes y se paran por pid. (22) con una tanda de gemelas del otro agente en marcha
> (A y B) no hay ventana para P y Q: `herramientas\e2e_h4\medir\esperar_ventana.sh` la espera.
