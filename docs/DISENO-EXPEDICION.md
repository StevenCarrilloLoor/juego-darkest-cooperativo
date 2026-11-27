# DISENO-EXPEDICION.md — la expedicion cooperativa por decisiones (paquete E3a, hito H3', parte SIN juego)

Escrito PARA una IA. Denso y operativo. Etiquetas: `[MEDIDO]` (con la orden y la salida real; aqui casi todo lo
medido es CON DOBLES, y se dice), `[MEDIDO-LAB]` (medido antes en el juego real por otro paquete; se cita donde),
`[DECISION]`, `[PENDIENTE]`, `[SIN MEDIR]`. Fecha: 2026-10-05. Manda sobre la seccion 3.3 y 4 de `ARQUITECTURA-v2.md`
en lo que las concreta; la seccion 0 de ese documento sigue mandando sobre este.

## 0. Estado y como retomar

### 0.0 E3b (parte CON juego) — HECHO el 2026-10-05 20:10 (aceptacion 3 de 3). Diario de avance (lo ultimo, abajo)

**Para retomar, en dos lineas:** el combate cooperativo en dos juegos reales FUNCIONA y esta medido (14.4); lo que
falta y los riesgos, en 14.7; los dos defectos medios de V2, en 14.6. Una orden lo repite todo:
`powershell -NoProfile -ExecutionPolicy Bypass -File herramientas\e2e_h3\e2e_h3.ps1 -Pasadas 3` (unos 3 min por pasada).

Plan de E3b (seccion 14, que se va rellenando con lo MEDIDO): (1) agente: orden `combate` (memoria verificada en
vivo) y PORTERIA POR ZONAS con lista blanca (`porteria`, `zonas`, `captura`); (2) `DDCoop.Juego`: tabla por
compilacion con las direcciones de `..\Darkest Laboratorio\investigacion\re\vivo-verificado.json` (solo las
`verificada`), `Combate.cs` (lectura, formacion, resumen del tramo, aplicar y verificar), costura `IFuenteDeTurno`;
(3) `DDCoop.Demonio\JuegoReal.cs`: puntos, captura, aplicar, huella de estado (`PartidaEnDisco.cs`, codec DSON);
(4) `herramientas\e2e_h3\` (dos demonios + dos juegos + dos «jugadores» por `CanalPorHiloRemoto`).
Originales de todo lo que se pisa: `respaldos\e3b-20261005\` (90 ficheros copiados ANTES de tocar nada).

- 18:19 `e2e_h2.ps1 -SinCompilar` lanzado como linea base (lo primero que pedia E3a) con los binarios de las 18:00
  (los de E3a, antes de tocar nada). `[MEDIDO]` variante `sala`: BIEN (tras 15 min esperando la guarda de memoria:
  A viva y compromiso 90,8-92,7 %); variante `combate`: FALLO (4) porque `sala 0 -1` no llego: tras `Door!` el juego
  de P no escribio NADA en 78 s (ni `move to area 'rooG'` ni `Battle!`; hasta `Door!`, tiempos identicos a la pasada
  buena de las 16:42) y aun asi se cerro bien con WM_CLOSE. Causa sin averiguar (tres instancias vivas y compromiso
  al 92 %); no es de E3b (binarios viejos). Salida: `herramientas\e2e_h2\ejecuciones\salida-e2e_h2-20261005-181910-e3b-linea-base.txt`.
- 18:40 CODIGO ESCRITO y compilando (0 avisos): agente (`Combate.cs`, porteria por zonas en `Entradas.cs`, ordenes
  `mapa`, `combate`, `porteria`, `zonas`, `captura`); `DDCoop.Juego` (`Combate.cs`, tabla con `Mapa` y 9 parches,
  `JuegoEnMarcha`: `Sondear`, `PuntoVigente`, `FijarPorteria`, `AplicarHabilidad`, `AplicarPasar`, `Formacion`);
  `DDCoop.Demonio` (`PartidaEnDisco.cs`, `JuegoReal.cs` entero para E3b, consola). `dotnet test`: 687 pasan, 5
  omitidas, 0 fallan (antes 673).
- 18:44 PRUEBA DE HUMO con UN juego (`herramientas\e2e_h3\humo.py`, P sola) `[MEDIDO]`: los 9 parches `aplicado`;
  `combate` lee la memoria (sala: estado 0; combate: `estado=29 ronda=1 indice=0 turnos=6 actor=h:7 directo=h:7
  orden=h:7,h:2,m:21,h:1,h:8,m:22`, que casa con `actores` del registro); `habilidades` = las de `estado_partida.py`;
  expedicion abierta en solitario: ronda 1 (el Guardian recarga su propia partida: 23,5 s), barrera de alineacion,
  `TURNO turno=1 actor=H7 dueno=J1 mio=si`, porteria `modo=captura heroe=7 zonas=13`. Cierre normal, huella real intacta.
- 18:50 conductor de `e2e_h3` escrito (`herramientas\e2e_h3\Conductor\`, C#, usa `CanalPorHiloRemoto` para los
  jugadores) y `e2e_h3.ps1`; primera pasada con dos juegos lanzada.
- 18:51-18:59 PRIMERA PASADA CON DOS JUEGOS (`ejecuciones\20261005-185112-derivar`) `[MEDIDO]`: el sistema FUNCIONA
  de punta a punta a la primera: trasplante de Beto 23,3 s; apertura (ronda 1, recargan los dos) 25,4 s; barrera de
  alineacion IGUAL en los dos juegos; 4 acciones decididas por su dueno EN SU JUEGO por el camino del jugador
  (incision, pasar, bulwark sobre uno mismo, zealous en area), todas «ejecutada y verificada en memoria» en los dos;
  latencia clic -> aplicada en los dos juegos 249-362 ms; la porteria se trago los 4 intentos del que no tenia el
  turno; la desincronizacion PROVOCADA (basura en `battle` de Beto) cantada en esa barrera, atribuida a J2, reparada
  sola en 24,8 s; victoria en los dos; nada vivo; huella real intacta. El guion dio `FALLO (2)` por DOS cosas SUYAS:
  la politica mataba a los monstruos antes de que la vestal curase (corregida: el primer turno de cada heroe no
  mata) y la comparacion de sucesos entre registros no quitaba el PID del final de las lineas de estado (corregida).
  HALLAZGO del juego (seccion 14.5): tras recargar a mitad de ronda, el juego volvio al turno de un heroe que YA
  habia actuado (H1 en vez de H8).
- 19:02-19:20 SEGUNDA PASADA (`ejecuciones\20261005-190156-derivar`; 15 min de ella esperando la guarda de memoria:
  A viva y compromiso al 97 %) `[MEDIDO]`: combate de 9 acciones con los cinco tipos (monstruo, pasar, uno mismo,
  cura sobre un aliado, area); la provocada (accion 3) cantada y reparada en 22,5 s. DESTAPO UN DEFECTO MIO, que el
  propio sistema canto y reparo solo (24,1 s) y por eso el guion dio FALLO: en la accion 7 (`judgement` de H8,
  decidida en el juego de Beto) el juego de ANA se nego a aplicarla («la ranura 1 de H8 tiene divine_grace»): el
  juego recuerda la ultima habilidad de cada heroe y mi comprobacion daba por elegida la VIEJA antes de que la tecla
  entrara. Corregido en `JuegoEnMarcha.AplicarHabilidad` (se espera a que la memoria CAMBIE a la pedida). El Guardian
  lo canto como `NoAplicada` (el suyo no la aplico y el de J2 si), reparo y el combate acabo en victoria con todo
  igual: la red de seguridad funciona tambien con fallos no provocados.
- 19:24 `dotnet test` otra vez 687 / 5 / 0; lanzadas las TRES pasadas de la aceptacion (`-Pasadas 3`).
- 19:26 CORTE por el limite de uso, a mitad de esas tres pasadas. Lo que quedo `[MEDIDO]`
  (`ejecuciones\salida-e2e_h3-20261005-192205-tres-pasadas.txt`): **pasada 1** (`20261005-192206-derivar`, 222 s):
  (a)-(f) BIEN (8 acciones, 72 de 72 tiradas y 336 de 336 sucesos identicos, provocada cantada y reparada en 27,4 s,
  victoria, nada vivo, huella real intacta) y `FALLO (1)` por UNA comprobacion: no hubo CURA. Causa, leida en
  `salida-Beto.txt`: la tecla `2` (`divine_grace`, turno 4) y la `3` (`incision`, turno 6) PASARON la porteria
  (`pasados` +2) y el juego NO eligio la ranura (memoria: sigue `estado=29 habilidad=-`); el clic se retuvo, salio
  `CAPTURA_NO_INTERPRETADA` («no habia ninguna habilidad elegida») y el guion probo la jugada siguiente, que si entro.
  No es de la porteria ni del reparto: es la tecla que el juego a veces no atiende, ya vista por el laboratorio
  (`combate.py` `_elegir`: tecla, tecla, clic en el icono; `AplicarHabilidad` hace lo mismo). El «jugador» del guion
  no reintentaba. **Pasada 2**: cortada al lanzar el juego de Beto (19:26:41). A las 19:44, nada vivo (P, Q, demonios).
- 19:45 RETOMADO por otro agente (un solo agente, sin subagentes). Originales de lo que pisa:
  `respaldos\e3b-20261005-b\`. Plan: (1) el «jugador» del guion elige como una persona (tecla; mira si quedo elegida;
  repite; icono); (2) defecto «juego huerfano» de V2; (3) contadores de guid: medirlos en cada barrera; (4) las TRES
  pasadas; (5) documentar.
- 19:53 CODIGO de la reanudacion escrito y compilando (0 avisos); `dotnet test src\DDCoop.sln`: **688 pasan, 5
  omitidas, 0 fallan** (+1). Que cambia:
  - `herramientas\e2e_h3\Conductor\Programa.cs`: el «jugador» ELIGE COMO UNA PERSONA (tecla; mira en la memoria si la
    habilidad quedo elegida; tecla otra vez; clic en el icono; si no queda elegida NO pulsa ningun objetivo); la cura
    se intenta en cada turno de la vestal mientras no haya salido; cuenta `elecciones` / `elecciones_repetidas`; y MIDE
    los contadores de guid en cada punto (`contadores_guid_iguales=N/M`, informativo).
  - «JUEGO HUERFANO» (defecto 1 de V2) ARREGLADO: `JuegoReal.CerrarAsync` pasa SIEMPRE por la cola de trabajo (espera
    al relanzamiento en marcha y cierra lo que salga) y marca `_apagando` (un `CargarPerfilAsync` en marcha no entra
    en la campana tras relanzar; uno posterior no relanza); `Programa.cs` pide el cierre siempre que haya adaptador
    (`EVT JUEGO_CERRADO` solo si habia juego). Prueba nueva con el juego de pega:
    `Si_el_demonio_se_apaga_mientras_RELANZA_el_juego_el_recien_lanzado_se_cierra_y_no_queda_huerfano`. `[SIN MEDIR]`
    con el juego real (el guion `herramientas\e2e_h2\verificacion-v2-20261005\romper.py huerfano` lo reproduce).
  - CONTADORES DE GUID (defecto 2 de V2): la huella de estado NO cambia (esquema 1: `nextGuid` y
    `buff_group_next_guid` siguen FUERA); `PartidaEnDisco.Huella(..., contadores)` los devuelve aparte y cada traza
    de punto (`puntos\punto-NNNN.txt`) lleva una seccion `## CONTADORES DE GUID`. Razon y lo medido: seccion 14.6.
- 19:54 lanzadas las TRES pasadas (`e2e_h3.ps1 -Pasadas 3 -SinCompilar`; salida en
  `ejecuciones\salida-e2e_h3-20261005-195422-tres-pasadas-b.txt`).
- 20:03 **LAS TRES PASADAS, BIEN (3 de 3)** `[MEDIDO]`: `RESULTADO: BIEN (3 de 3 pasadas)`; 150 comprobaciones `[ok]`,
  0 `[FALLO]`. Cada una: 8 acciones con los CINCO tipos (monstruo, pasar, uno mismo, CURA sobre un aliado, area),
  mismos 8 COMMIT en los dos procesos, 83 de 83 tiradas y 355 de 355 sucesos identicos entre los dos registros,
  barreras iguales en 9 de 10 puntos (la decima, la provocada, cantada en su barrera y atribuida a J2), reparacion
  22,6 / 24,0 / 22,7 s, victoria en los dos, la porteria se trago 8 de 8 intentos del que no tenia el turno, nada
  vivo, huella real intacta. Latencia clic -> aplicada en los DOS juegos: mediana 295 / 296 / 297 ms (max 316 / 315 /
  317). Tabla en 14.4. `elecciones_repetidas=0` en las tres: la tecla desatendida de las 19:22 NO volvio a salir, asi
  que el reintento del «jugador» queda escrito pero `[SIN MEDIR]` en el juego. Contadores de guid: iguales en 9 de 9
  puntos en las tres.
- 20:09 «JUEGO HUERFANO» `[MEDIDO]` con el juego real: `python herramientas\e2e_h2\verificacion-v2-20261005\romper.py
  huerfano` -> `RESULTADO: sin fallos` (`salir` a Beto nada mas relanzar su juego, pid 43880: el demonio espera 4,8 s,
  dice `EVT JUEGO_CERRADO ok=si` y `EVT FIN codigo=0`; 10 s despues no queda ningun `Darkest.exe` de Q; Ana, con la
  entrada suelta). Carpeta: `herramientas\e2e_h2\verificacion-v2-20261005\romper-20261005-200826\`.
- 20:10 ESTADO FINAL `[MEDIDO]`: P y Q cerradas, 0 `DDCoop.Demonio`, `lab.py huella` =
  `e3886ab2bee39fbb420589b184a5e89fe8c19f5901717e7115b2a12618a50b70` (51 ficheros). **E3b queda HECHO** con lo que
  dice 14.7 sin hacer. NO se ha vuelto a pasar `e2e_h2.ps1` con los binarios de esta noche (su linea base de las
  18:19 dio `sala` BIEN y `combate` FALLO con los binarios viejos, causa sin averiguar). Lo siguiente: V3
  (verificacion independiente de H3) y la prueba del dueno con su raton (X-10).
- 20:20-20:50 **MODO MANUAL (X-10) ESCRITO, SIN ACREDITAR EN EL JUEGO; Y EL ANTIVIRUS HA DEJADO EL LABORATORIO SIN
  EJECUTABLES.** Originales de lo pisado: `respaldos\manual-20261005\`.
  - Que hay: `herramientas\probar\probar_combate.ps1` (una orden; `-Prueba` = la «persona» es el guion, tres turnos)
    + `LEEME.md` (para el dueno) + `sesiones\<fecha>\` (con `INDICE.txt`). El trabajo lo hace el conductor de
    `e2e_h3` con `--modo manual` (`herramientas\e2e_h3\Conductor\Manual.cs`; `Programa.cs` pasa a `partial` con
    cuatro ganchos: salida solo a fichero, `CierrePedido`, aviso de la guarda de memoria, `RegistrosComparados`).
    Mismo montaje que la aceptacion hasta `expedicion abrir`; despues solo ARBITRA (consola en castellano llano).
  - Demonio, lo nuevo (todo opcional; sin la opcion la salida es la de antes): opcion `--juego-entrada` -> lineas
    `EVT ENTRADA_JUGADOR modo= heroe= n= eventos=` (lo que el agente apunto en `vistos`, sin los movimientos; el
    `modo` es el de la porteria al RECOGERLO, cada 100 ms) y `EVT CONFIRMACION zona= x= y= heroe= estado= habilidad=
    ranura= interpretada=si|no accion=|porque=` (cada clic retenido y lo que salio de el); orden de consola `heroes`
    -> `EVT HEROES lista="id:clase:nombre;..."` (de `persist.roster.json`: `PartidaEnDisco.Heroes`). `dotnet test
    src\DDCoop.sln`: **690 pasan, 5 omitidas, 0 fallan** (+2).
  - `[MEDIDO]` en la UNICA pasada con juego (20:39, `sesiones\20261005-203955-prueba`), antes de morir: con
    `--juego-ventana 0,60` el AREA DE JUEGO sale en (0,60) y mide 1280x720 en pixeles reales (marco (-11,15)-(1291,791);
    pantalla 2560x1600 al 150 %): `-window_pos` es la esquina del area cliente; el juego recien lanzado por
    `ProcesoJuego` SE PONE DELANTE a los 0,3 s aunque vaya con SW_SHOWNOACTIVATE (lo que ya decia el laboratorio:
    `e2e_h2`/`e2e_h3` le quitan el foco al dueno y no lo devuelven) y el conductor nuevo lo devolvio 1,5 s despues
    (AttachThreadInput + SetForegroundWindow, como `lab.py lanzar`); el corte, el cierre con orden y el resumen.
  - `[MEDIDO]` **MICROSOFT DEFENDER MATO EL JUEGO**: 20:40:05 deteccion «Behavior:Win32/DefenseEvasion.A!ml» (grave,
    firma dinamica de la nube bajada a las 20:40:04) sobre `raices\P\_windowsnosteam\win64\Darkest.exe`, 2,5 s
    despues de inyectar el agente; 20:40:27 «Quarantine»: el proceso muere a mitad de `Loading raid assets` (el
    demonio dice `entrar: Pipe is broken`) y el FICHERO desaparece. La firma actua sobre el fichero: a las 20:40:28-47
    cayo la instancia A (de otro agente) al abrir su ejecutable Lenovo SmartEngine y LGHUB, y a las 20:44 las de B, Q y
    R al abrirlas una orden de diagnostico de PowerShell (`Get-Item ... LinkType` ABRE el fichero; `Test-Path` y un
    listado de carpeta, no). Quedan sin `Darkest.exe`: A, B, P, Q, R. Siguen: C a H y el del juego real en D: (mismo
    tamano: NO abrirlo). Es la primera deteccion del laboratorio en los 14 dias de registro. `[SIN AVERIGUAR]` que la
    disparo esta vez y no en las decenas de pasadas del dia (lo nuevo: binarios recien compilados, el conductor leyendo
    modulos del juego con `Process.MainModule` -ya cambiado a `QueryFullProcessImageName`- y devolviendo el foco, y la
    ventana visible). **Nadie ha tocado el antivirus ni la cuarentena: lo decide el dueno.** Hasta entonces no se
    puede lanzar P ni Q: `probar_combate.ps1` se niega diciendolo y `e2e_h3.ps1` fallaria.
  - `[SIN MEDIR]` por eso: el arbitro en un combate (mensajes de turno, accion, fuera de turno, no interpretado,
    reparacion), la ventana de Beto, la «persona» de `-Prueba`, el resumen con acciones, y `e2e_h3.ps1 -Pasadas 1`
    con estos binarios (el camino de la aceptacion no cambia de logica: `Programa.cs` solo gana los ganchos).
    `[SUPUESTO, por el codigo de SDL 2.30.9]` con el raton de verdad, el primer clic sobre una ventana que no tiene
    el foco solo la activa (SDL no lo entrega): avisado en el arbitro y en el LEEME.

### 0.1 E3a

**E3a HECHO el 2026-10-05 18:05 (sin lanzar el juego ni una vez).** Lo siguiente es E3b: implementar sobre el juego
real lo que aqui es contrato (seccion 9) y pasar `herramientas\e2e_h3\` con P y Q.

- Que hay: la expedicion por decisiones ENTERA en el demonio, probada con un juego de mentira determinista.
  - `src\DDCoop.Nucleo\Componentes\Expedicion.cs` (NUEVO): piezas puras — `PuntoDeExpedicion`, `ResumenDeTramo`,
    `CapturaDeTurno` / `ModoDeCaptura`, `PausaDeJuego`, `PoliticaDeReparacion`, `OpcionesDeExpedicion`,
    `RepartoDeHeroes`, `ComparadorDeBarreras`.
  - `src\DDCoop.Nucleo\Protocolo\`: mensajes del grupo 0x4 ALINEADOS (seccion 4), dos mensajes nuevos (0x040A
    RAID_REJECT, 0x0605 PLAYER_PAUSED), `RefActor` con rango, `HuellaDeEstado`, `DiferenciaDeBarrera` y enumerados.
  - `src\DDCoop.Nucleo\Componentes\JuegoYConfiguracion.cs`: lo NUEVO de `IJuego` (`AlLlegarAPunto`,
    `ConsultarPuntoAsync`, `FijarCapturaAsync`, `AlCambiarPausa`) y tres plazos.
  - `src\DDCoop.Nucleo\Dobles\MazmorraSimulada.cs` (NUEVO) y `JuegoDoble` ampliado (`OtrosDobles.cs`).
  - `src\DDCoop.Demonio\Expedicion.cs` (NUEVO): `LibroDeExpedicion` (maquina 0x03 del registro) y
    `CoordinadorDeExpedicion` (participante + Guardian). `Partida.cs` retocado (seccion 8.4). `JuegoReal.cs`: lo nuevo
    lanza `NotSupportedException` con el porque (E3b). Consola: seccion 10.
  - `herramientas\e2e_h3_dobles\e2e_h3_dobles.ps1`: dos demonios como PROCESOS con juegos de mentira, una orden.
- Medido `[MEDIDO 18:02 y 18:10]`: `dotnet build src\DDCoop.sln` 0 avisos / 0 errores; `dotnet test` **673 pasan, 5
  omitidas, 0 fallan** (linea base 637: +36; repetido tras el ultimo cambio, igual); `e2e_h3_dobles.ps1`
  `RESULTADO: BIEN` cinco pasadas de seis: 17:56, 18:01:21 y 18:01:59 (todos), 18:02:09 (difieren) y 18:10 (todos,
  ya con el ultimo binario); la de las 18:01:30 (difieren) dio FALLO por una comprobacion del PROPIO guion (comparaba
  el resumen en la barrera de alineacion: trampa 10), corregida. `e2e_d1.ps1` sigue en `BIEN`. Salidas reales: seccion 11.
- Al terminar `[MEDIDO 18:10]`: 0 demonios vivos; P y Q sin lanzar en ningun momento; `lab.py huella` =
  `e3886ab2bee39fbb420589b184a5e89fe8c19f5901717e7115b2a12618a50b70`, 51 ficheros; el 34333 sin abrir; la unica
  instancia viva es A (del otro flujo), sin tocar.
- **NO medido: nada con el juego real.** `e2e_h2.ps1` (con juego) NO se ha vuelto a pasar tras tocar `Partida.cs` y
  `Programa.cs`; sus pruebas con dobles (`TrasplanteConJuegoPruebas`, 8) siguen verdes. Pasarlo es lo primero de E3b.
- DESVIACION del encargo `[DECISION]`, con su porque (seccion 2, D-1): por defecto en cada ronda de sincronizacion
  recargan TODOS, tambien el Guardian («los que difieren lo instalan» es la otra politica, `--reparacion difieren`,
  implementada y probada igual).
- Originales de lo pisado: `respaldos\e3a-20261005\` (23 ficheros, misma ruta relativa). Nada borrado.
- Para retomar: (1) seccion 9 = lo que E3b tiene que hacer cumplir a `JuegoReal`; (2) seccion 12 = lo no hecho y los
  riesgos; (3) ordenes de la seccion 11.

## 1. Que es, en un parrafo

Lockstep por DECISIONES con azar sellado, deteccion por barrera y reparacion por trasplante. Cada juego avisa de cada
PUNTO en que se para (turno de heroe, fin de combate, reposo). El Guardian (el anfitrion) concede el turno de cada
heroe a su dueno; el dueno decide en SU juego, que captura la intencion sin ejecutarla; el Guardian la valida, le
pone `seq` y la difunde con el conjunto de generadores de SU juego; TODOS los demonios (tambien el del dueno y el del
Guardian: un solo camino) sellan y aplican; cada juego corre solo (animacion, turnos de monstruo) hasta el punto
siguiente y manda su barrera; el Guardian compara cada una con la suya. Si alguna difiere, lo anota con atribucion y
hace una RONDA DE SINCRONIZACION (trasplante de su partida) en el mismo `seq`. Un cortacircuitos impide los bucles.

```
 JUEGO (IJuego)            DEMONIO participante                 DEMONIO Guardian (ademas de participante)
 AlLlegarAPunto ─────────► RAID_BARRIER ──────────────────────► compara con la SUYA (ronda, punto)
                                                                  iguales + TurnoDeHeroe -> RAID_TURN_GRANT a todos
 FijarCaptura(Captura) ◄── (si el dueno soy yo)  ◄──────────────
 AlCapturarAccion ───────► RAID_INTENT ───────────────────────► valida (heroe suyo, su turno, sin barrera pendiente)
                                                                  no -> RAID_REJECT al que la mando (nada cambia)
                                                                  si -> seq++ y RAID_COMMIT{accion, azar} a todos
 SellarAzar + Aplicar ◄─── (todos, tambien dueno y Guardian) ◄──
 ...tramo: animacion, turnos de monstruo...
 AlLlegarAPunto ─────────► RAID_BARRIER ──────────────────────► compara ... (vuelta a empezar)
                                                                  difieren -> RAID_DESYNC{quien, en que, decision}
                                                                  -> LOAD_BARRIER -> publica partida -> RESUME
```

## 2. Decisiones

- **D-1 `[DECISION]` Quien recarga en una sincronizacion: TODOS por defecto (tambien el Guardian).** El encargo decia
  «los que difieren lo instalan». La verificacion V2 de E2 midio en el juego real `[MEDIDO-LAB]` que CARGAR una
  partida cambia cosas en quien la carga que no cambian en quien sigue jugando: `persist.roster.json:nextGuid` +2 (los
  monstruos del combate siguiente nacen con OTRO guid: 21 y 22 en el anfitrion, 23 y 24 en el invitado),
  `buff_group_next_guid` +2-3, contadores `stat_database` +1, y `rango_combate` / `rangos` sin escribir hasta el
  siguiente guardado. Los guid van en el registro del juego (RERANK-POS, muertes), en la partida de incursion y en
  los objetivos de una accion: con «solo los que difieren» el primer combate tras cualquier trasplante da una
  desincronizacion SEGURA, y otra en el siguiente por la misma causa. Lo unico medido que deja dos juegos iguales es
  que carguen la MISMA partida las mismas veces (las gemelas, `[MEDIDO-LAB]` 297 tiradas y 182 sucesos). Por eso
  `PoliticaDeReparacion.Todos`: el Guardian publica y TAMBIEN suelta, recarga y sella su propia partida
  (`CoordinadorDePartida.PublicarAsync(recargarOrigen: true)`), a la vez que los demas. Coste: el anfitrion tambien
  ve su juego cerrarse y volver (lo mismo que tarda el que mas tarde: recargan en paralelo). `SoloLosQueDifieren`
  esta implementada entera (exencion por `LOAD_BARRIER.Recargan`, seccion 8.4) y se elige con `--reparacion
  difieren`. `[MEDIDO con dobles]` prueba `Con_el_contador_de_guid_desfasado...`: simulando el +2 de V2, con «todos»
  tres combates sin una diferencia; con «difieren» desincronizacion en cada combate nuevo -> degradado (y degradado,
  con trasplante al empezar cada combate, si se sostiene). `[SIN MEDIR]` en el juego real: que el Guardian, al
  recargar su propia partida, quede identico a los demas (es la hipotesis de las gemelas).
- **D-2 `[DECISION]` Un PUNTO es donde un juego se para; el TRAMO es lo que pasa entre dos puntos.** Clases:
  `TurnoDeHeroe` (espera la orden de un heroe, turno ya guardado), `FinDeCombate`, `Reposo`. Los turnos de MONSTRUO
  no son puntos: caen dentro del tramo de la accion anterior (o del arranque del combate) y los cubre la barrera
  siguiente. Cada demonio manda UNA barrera por punto.
- **D-3 `[DECISION]` Clave de una barrera = (`Ronda`, `Punto`).** `Ronda` = ronda de sincronizacion vigente; `Punto`
  = cuantos puntos lleva ese juego desde el RESUME de esa ronda (0 = donde quedo tras sincronizar: la ALINEACION).
  Cada demonio cuenta los suyos; si los juegos van iguales, cuentan igual. El `Seq` viaja dentro y tiene que
  coincidir. Asi el arranque de un combate (sin accion que lo preceda) y el fin se comparan con el mismo mecanismo.
- **D-4 `[DECISION]` En la ALINEACION (punto 0) no se compara el resumen del tramo** (cada juego llega por su camino:
  unos recargan y otros no). Si el punto, los generadores y la huella de estado. Y donde ESTA un juego nunca es
  `FinDeCombate` (eso es el final de un tramo): la consulta dice `Reposo`.
- **D-5 `[DECISION]` Los objetivos van por guid Y rango** (`RefActor.Rango`, 0 = no se sabe). C-4 pide guid; el rango
  es la comprobacion cruzada contra el desfase de guid: quien aplica exige que el actor de ese guid este en ese
  rango y, si no, NO aplica y lo dice. Nunca nombres.
- **D-6 `[DECISION]` El reparto y lo lento van en el REGISTRO ORDENADO** (maquina `0x03 Expediciones`): reparto,
  expedicion abierta / cerrada, modo. Lo ven igual todos, tambien el que llega despues. Lo rapido (turno, intencion,
  commit, barrera) va por mensajes directos. OWNERSHIP_SET queda alineado (por `UidHeroe`) como PETICION de un
  jugador al Guardian, sin manejador todavia (H5).
- **D-7 `[DECISION]` Abrir la expedicion, un alta en curso y una reparacion son LO MISMO: una ronda de
  sincronizacion** (`SincronizarAsync`): LOAD_BARRIER -> punto de reparacion + partida publicada con VERSION NUEVA
  FORZADA -> instalan los que tocan -> RESUME en el mismo seq -> barrera de alineacion.
- **D-8 `[DECISION]` La barrera lleva las primeras lineas del resumen** (hasta 256 de 200 caracteres), ademas de su
  huella: el Guardian dice la primera linea distinta sin otra ida y vuelta. La huella cubre el resumen ENTERO.
- **D-9 `[DECISION]` Las tiradas de azar NO entran en el resumen** (ni las de reglas ni las de presentacion): las
  cubre el conjunto posterior de generadores (cuantas y de cual). Lo que entra son los SUCESOS (seccion 5).
- **D-10 `[DECISION]` Si NINGUN juego pudo aplicar una accion (ni el de referencia), no es una desincronizacion**:
  no ha cambiado nada en ninguno. Se avisa a quien la propuso (RAID_REJECT `NoAplicable`) y el turno se concede otra
  vez. El `seq` gastado no se reutiliza.

## 3. Maquina de estados

### 3.1 Participante (todo demonio con juego; `CoordinadorDeExpedicion`, campos `_sincronizando`, `_ronda`, `_punto`, `_seqAplicado`)

| Estado | Entra con | Que hace | Sale con |
|---|---|---|---|
| FUERA (expedicion cerrada) | registro CERRADA / arranque | captura `Libre`; ignora todo | registro ABIERTA -> SINCRONIZANDO |
| SINCRONIZANDO | ABIERTA; LOAD_BARRIER; me admiten; pierdo al Guardian | captura `Retenida`; NO manda barreras, NO aplica commits; si LOAD_BARRIER no me nombra en `Recargan`, da por instalada la partida siguiente | RESUME (solo se lo manda el Guardian a quien confirmo la partida) -> EN PASO |
| EN PASO | RESUME: `_ronda`, `_seqAplicado` = los del mensaje; `_punto` = -1 | pregunta `ConsultarPuntoAsync` y manda la barrera de ALINEACION (punto 0); despues, una barrera por cada `AlLlegarAPunto` | LOAD_BARRIER, caida del Guardian o cierre |

En EN PASO: RAID_TURN_GRANT con `Dueno` = yo -> `FijarCapturaAsync(Captura, actor, turno)`; si no, `Retenida`.
`AlCapturarAccion` -> RAID_INTENT (el juego vuelve solo a `Retenida`). RAID_REJECT de mi turno vigente -> captura otra
vez. RAID_COMMIT `seq`: si `seq <= _seqAplicado` se ignora; si `seq != _seqAplicado + 1` -> barrera `Aplicada=false`
(«falta la accion N»); si es la siguiente: `_seqAplicado = seq` (ANTES de aplicar), `SellarAzarAsync(Previa)`,
`AplicarAccionAsync(Accion)`; si falla (o `Aplicada=false`, o vence `PlazoDeAplicacion`) -> barrera
`Aplicada=false` con el porque; si va bien, la barrera saldra cuando el juego llegue al punto siguiente.
`AlCambiarPausa` -> PLAYER_PAUSED al Guardian (y mientras dure no se vence el plazo de aplicar).

### 3.2 Guardian (`FaseDeExpedicion`)

| Fase | Entra con | Espera | Sale con |
|---|---|---|---|
| `Inactiva` | — | orden `expedicion abrir` | -> `Sincronizando` (ronda de Apertura) |
| `Sincronizando` | apertura, alta, reparacion, (degradado) inicio / fin de combate, reanudar | su juego en punto de reparacion, la partida publicada, las confirmaciones (LOAD_READY) de los seguidores o su plazo | RESUME -> `EsperandoBarreras` punto 0; si no se puede publicar o el Guardian no recarga -> `Detenida` |
| `EsperandoBarreras` | RESUME; RAID_COMMIT; barreras iguales sin turno (fin de combate, reposo) | las barreras del punto esperado: la PROPIA y la de cada participante. Plazo `PlazoDeBarrera` desde el commit (o desde la primera barrera de un punto sin commit); fuera de combate y sin barreras, sin plazo | todas iguales -> segun la clase: `TurnoDeHeroe` -> `Concedido`; `FinDeCombate` / `Reposo` -> sigue aqui. Difieren, falta alguna al vencer, o no se aplico -> seccion 8 |
| `Concedido` | RAID_TURN_GRANT mandado | la intencion del dueno (sin plazo: pensar no es un fallo) | intencion valida -> `seq++`, RAID_COMMIT, -> `EsperandoBarreras`; el dueno cae -> se concede otra vez (al Guardian); alta pendiente -> `Sincronizando`; una barrera de punto nuevo SIN commit («se ha movido solo») -> seccion 8 |
| `Detenida` | cortacircuitos (seccion 8.3) o sincronizacion imposible | orden `expedicion reanudar` | -> `Sincronizando` (Manual), modo Degradado |

Participantes = seguidores CONECTADOS, CON JUEGO (su presencia no es `SinJuego`) y que confirmaron la partida de la
ronda vigente. El Guardian no se cuenta (su barrera es la referencia). Un demonio sin juego recibe la partida y el
registro pero no participa.

### 3.3 Una accion de principio a fin (camino feliz, tiempos del reloj del bucle)

1. Juego de cada uno: `AlLlegarAPunto(TurnoDeHeroe H7)` -> RAID_BARRIER (ronda, punto P, seq S).
2. Guardian: tiene la suya y las de todos -> `ComparadorDeBarreras` -> iguales -> RAID_TURN_GRANT {turno T, H7, dueno
   J2 (reparto), seq S}. Guarda el conjunto de generadores de SU barrera para el commit.
3. J2: `FijarCapturaAsync(Captura, H7, T)`; los demas `Retenida`. El jugador confirma en su juego -> `AlCapturarAccion`
   -> RAID_INTENT {seqCliente, T, accion}.
4. Guardian: valida en este orden — sesion; no detenida; no sincronizando; la accion trae heroe y tipo; el heroe es
   de quien la manda (`HeroeAjeno`); hay turno concedido y sin barrera pendiente (`BarreraPendiente`); es el heroe de
   turno (`FueraDeTurno`); la manda el dueno del turno; es el turno vigente (`TurnoPasado`). Falla -> RAID_REJECT al
   que la mando, nada cambia. Vale -> `seq = S+1`, RAID_COMMIT {S+1, origen J2, T, accion, azar} a todos y a si mismo.
5. Cada demonio: sella, aplica. Cada juego corre hasta el punto siguiente -> RAID_BARRIER (ronda, P+1, seq S+1).
6. Guardian compara -> vuelta al paso 2 (o fin de combate, o seccion 8).

## 4. Mensajes (los NUMEROS de tipo no cambian; cambia la FORMA de los marcados)

Todos por el canal 0. Formato de campos: cabecera de `Protocolo\EscritorLector.cs`. `azar` = `ConjuntoDeAzar` =
`u8 esquema · u8 n · n x (cadena nombre · u32 estado)`. `accion` = `AccionIncursion` (abajo).

| Mensaje | Tipo | De -> a | Campos, en orden |
|---|---|---|---|
| RAID_TURN_GRANT `MsjTurnoConcede` (FORMA NUEVA) | 0x0401 | Guardian -> todos | `u32 sesion · u32 turno · i32 actor (id de plantel) · u16 dueno · u32 seq (ultimo ordenado) · opc u32 plazoMs` |
| RAID_INTENT `MsjIncursionIntento` (FORMA NUEVA) | 0x0402 | dueno -> Guardian | `u32 sesion · u32 seqCliente · u32 turno · accion` |
| RAID_COMMIT `MsjIncursionConfirma` (FORMA NUEVA) | 0x0403 | Guardian -> todos | `u32 seq · u32 sesion · u16 origen · u32 turno · accion · azar (el que TODOS sellan)` |
| MONSTER_COMMIT (alineado, SIN USAR) | 0x0404 | — | `... · azar` en vez de la tripleta |
| TOKEN_SET (sin cambios, sin usar hasta H4') | 0x0405 | — | `u32 sesion · u16 jugador` |
| RAID_BARRIER `MsjIncursionBarrera` (FORMA NUEVA) | 0x0406 | cada participante -> Guardian | `u32 seq (ultimo aplicado, o el que NO se pudo) · u32 sesion · u32 ronda · u32 punto · bool aplicada · u8 clase de punto · opc i32 actor · azar posterior · u8 esquema del resumen · 32 bytes huella del resumen · u32 lineas del resumen · lista de cadenas (las primeras lineas) · huella de estado (u8 esquema · u32 battle · 32 bytes) · cadena detalle` |
| RAID_DESYNC `MsjIncursionDesinc` (FORMA NUEVA) | 0x0407 | Guardian -> todos | `u32 seq · u32 sesion · u32 ronda · u32 punto · lista de diferencias · u32 reparacion (n.º en la mision) · u8 modo en que queda · u8 decision` ; diferencia = `u16 jugador · u8 clase · cadena clave · cadena esperado · cadena obtenido · i32 linea · cadena texto` |
| RAID_REJECT `MsjIncursionRechaza` (NUEVO) | 0x040A | Guardian -> quien propuso | `u32 sesion · u32 seqCliente · u32 turno · u8 motivo · cadena detalle` |
| OWNERSHIP_SET `MsjPropiedadFija` (FORMA NUEVA, sin manejador) | 0x0308 | jugador -> Guardian | `u32 sesion · i32 heroe · u16 dueno` (antes `u8 ranura`) |
| EMBARK_COMMIT (alineado, sin usar hasta H4') | 0x030A | — | `azar` en vez de la tripleta |
| LOAD_BARRIER `MsjBarreraCarga` (FORMA NUEVA) | 0x0505 | Guardian -> todos | `u32 sesion · u32 ronda · u8 motivo · u32 seq · lista u16 recargan · cadena detalle` (antes `sesion · blob`) |
| LOAD_READY (sin cambios; uso de E2) | 0x0506 | seguidor -> Guardian | `u32 sesion (=0) · u16 jugador · bool ok · cadena "perfil <version> <sha256> <texto>"` |
| RESUME `MsjReanudar` (misma forma, uso nuevo) | 0x0507 | Guardian -> cada participante | `u32 sesion · u64 tick` con `tick = (ronda << 32) | seq` |
| PAUSE (sin cambios) | 0x0604 | Guardian -> todos | al DETENERSE la expedicion: `sesion · motivo=Desincronizacion · detalle` |
| PLAYER_PAUSED `MsjJugadorEnPausa` (NUEVO) | 0x0605 | jugador -> Guardian -> los demas | `u16 jugador · u32 sesion · bool enPausa · u8 motivo (Carga, Asercion, SinResponder, Otro) · u32 plazoMs · cadena detalle` |

`AccionIncursion` (forma sin cambios): `u8 tipo · opc i32 actor · cadena idContenido · lista objetivos · cadena opcion ·
cadena itemUsado · i32 cantidad · bloque opaco`; objetivo = `RefActor` = `u8 bando · i32 valor · u8 rango` (el rango es
NUEVO). En combate: `Habilidad` = `idContenido` id de la habilidad, `cantidad` su RANURA 1..4, `objetivos` a quien se
senala (heroe = id de plantel; monstruo = guid del registro; `rango` el mas bajo que ocupa); `Pasar` = nada mas;
`Mover` = `cantidad` el RANGO de destino. Fabricas: `AccionIncursion.DeHabilidad / DePasar / DeMover`.
`TripletaAzar` ya no la lleva ningun mensaje (el tipo y sus primitivas de lectura se conservan).

Registro ordenado, maquina `0x03` (`LibroDeExpedicion`): `0x0301 REPARTO` (`u16 n · n x (i32 heroe · u16 jugador)`,
sustituye la tabla), `0x0302 ABIERTA` (`u32 sesion · u32 mision`), `0x0303 MODO` (`u8 modo · cadena causa`),
`0x0304 CERRADA` (`u32 sesion · cadena motivo`). Instantanea v1.

## 5. El RESUMEN DEL TRAMO, exactamente

Lo PRODUCE `IJuego` y lo compara el demonio. Contenedor: `ResumenDeTramo` (esquema, lineas, huella).

- Reglas que impone el nucleo (ya en codigo, `ResumenDeTramo.Normalizar` / `Calcular`): cada linea en ASCII
  imprimible 0x20..0x7E (cualquier otro caracter se cambia por `?`), sin espacios en los extremos; las vacias se
  quitan. **Huella = SHA-256 de `u8 esquema · u32 n · n x (u32 largo · bytes ASCII)`**, little-endian
  (`[MEDIDO]` prueba `El_resumen_se_normaliza...`, que la calcula a mano).
- Que tramo: de las lineas de `app.log` posteriores al punto anterior (o a la ultima carga de campana) hasta la linea
  que marca el punto (incluida), en orden.
- **Esquema 1 `[DECISION]`** — que lineas entran y como queda cada una. Se parte de `DDCoop.Juego.RegistroDelJuego
  .Clasificar` (ya existe; `TipoSuceso`). `[SIN MEDIR]` con el juego: que con ESTA normalizacion dos juegos den lo
  mismo (lo medido son «tiradas y sucesos» con la de `comparar_trazas.py`: 86 / 328 iguales en el espejo de combate).

| `TipoSuceso` (linea de `app.log`) | Entra | Linea normalizada |
|---|---|---|
| `CambioEstadoCombate` (`Battle: state change to bs_X, (from bs_Y)`) | si | `estado bs_X`; **pero** `bs_turn_select_skill` y `bs_turn_select_targets` se escriben las dos como `estado bs_turn_select` y las repetidas seguidas se funden en una (en turno de heroe el juego puede estar YA en `select_targets` porque recuerda la ultima habilidad `[MEDIDO-LAB]` trampa 22 del laboratorio: depende de la interfaz de cada juego, no del estado) |
| `InicioCombate` (`Battle!`) | si | `combate` |
| `PosicionActor` (`[CB] RERANK-POS guid=N (clase) ... rank=0xM pos=P ...`) | si | `actor guid=N clase=<clase> rango=0xM pos=P` (SIN `curX` / `targetX`: son de la animacion) |
| `Probabilidad` (`Chance to hit: p`) | si | `acierto p=<p tal cual>` |
| `TiradaAcierto` (`Roll to hit: r`) | si | `tirada r=<r tal cual>` |
| `MuerteActor` (`Actor with GUID N and name X ... death start/finish`) | si | `muerte guid=N start` / `muerte guid=N finish` (SIN el nombre: sale traducido) |
| `MonstruosDerrotados` | si | `monstruos derrotados` |
| `Botin` (`Loot: Rolled ItemEntry:N X in LootTable:Y`) | si | `botin <clase>:N <X> tabla=Y` |
| `Zona` (`move to area 'A', tile T`) | si | `zona A baldosa=T` |
| `Baldosa` (`Moved onto areatile N`) | si | `baldosa N` |
| `Puerta` | si | `puerta` |
| `Narracion` (`Narration: entry type: T`) | si, con RIESGO | `narracion T`. Las `Narration: Not queueing ...` NO. `[MEDIDO-LAB]` la narracion «no es senal firme» (laboratorio 3.4: si el narrador esta ocupado no sale). El encargo y C-3 la incluyen; si en E3b da falsas diferencias, se quita subiendo el esquema a 2 |
| `TiradaAzar`, `Resiembra`, `LecturaSemilla` (toda linea `Name: GEN ...`) | NO | D-9: las cubre el conjunto posterior. Tampoco las de los sitios de presentacion (B-1) |
| `EntradaActiva`, `CargaTerminada`, `Enet`, `OpcionArranque`, `ReclutaGenerado`, `SemillaInicial`, `Otro` | NO | no son del tramo o dependen de la maquina |

  No estan en `TipoSuceso` y quedan FUERA del esquema 1: criticos (`'Dismas' landed a crit`: va por NOMBRE),
  contragolpes (`Riposte: guid A countered guid B`), `check pCurrentBattleActor` (clase traducida). Lo que cambien lo
  canta la huella de estado.
- Comparacion: `ComparadorDeBarreras` compara esquema, huella y numero de lineas; si difieren, la primera linea
  distinta entre las que viajaron (`ResumenDeTramo.PrimeraDiferencia`): indice desde 0 y las dos versiones.
- En el doble las lineas son de la mazmorra simulada (`estado ...`, `acierto p= r=`, `dano guid= valor=`, `estres`,
  `muerte guid=`, `actor guid= clase= rango=`, `iniciativa ...`, `botin oro=`): misma gramatica, otro contenido.

## 6. La HUELLA DE ESTADO, exactamente

`HuellaDeEstado(u8 Esquema, u32 Battle, Huella256 Partida)`. La produce `IJuego` DESPUES de que el juego haya
guardado en el punto (`[MEDIDO-LAB]` X-3: guarda `game / map / raid / roster` cada vez que un turno llega a
`bs_turn_select_skill`, y no durante la animacion) y con el disco quieto (`Trasplante.DiscoQuieto`).

- `Esquema` 0 = no hay (fuera de una incursion). **Esquema 1 `[DECISION]`:**
  - `Battle` = estado del generador `battle`, el de la memoria en ese punto (`[MEDIDO-LAB]` X-5: en cada
    `bs_turn_select_skill` memoria = ultima `Seed:` de `Name: Battle` del registro = `raid:battle/seed` de la partida).
  - `Partida` = SHA-256 de la forma CANONICA (claves en orden ordinal, sin espacios, numeros tal cual) de los ficheros
    que el juego escribe en cada turno y que llevan estado de juego, descodificados con el codec DSON
    (`DDModManager.Core`): `persist.raid.json`, `persist.roster.json` y `persist.map.json`, en ese orden, QUITANDO:
    (a) todo `raid/stat_database` (marcas de tiempo, y contadores que suben al cargar `[MEDIDO-LAB]` E2); (b) todo
    campo de fecha o marca de tiempo; (c) `nextGuid` y `buff_group_next_guid` del plantel (`[MEDIDO-LAB]` V2: +2 por
    carga). `persist.game.json` no entra (solo difiere en relojes). Referencia de que es «estado de juego»:
    `..\Darkest Laboratorio\estado_partida.py` y `herramientas\e2e_h2\comparar_estado.py`.
  - `[MEDIDO-LAB]` V2: en la partida de un juego RECIEN CARGADO, `rango_combate` de los heroes y `rangos` de los
    monstruos salen sin escribir hasta su siguiente guardado. Con «todos recargan» les pasa a todos igual; con «solo
    los que difieren» habra que quitarlos del esquema o comparar un guardado despues. `[SIN MEDIR]` todo el esquema.
  - **Los CONTADORES DE GUID se quedan FUERA del esquema 1 `[DECISION, reanudacion de E3b]`** (`nextGuid` del
    plantel y `buff_group_next_guid` de cada heroe). No son estado de juego: son «el proximo numero que dare», suben
    2-3 con cada CARGA, y un juego sano que ha cargado una vez mas que otro (el invitado recien trasplantado en H2; el
    reparado con `--reparacion difieren`) los lleva distintos teniendo la MISMA partida: meterlos daria una falsa
    desincronizacion en la barrera de alineacion. Lo que SI importa de ellos (que el siguiente actor que NAZCA reciba
    el mismo guid en todos los juegos) lo garantiza D-1: en cada ronda TODOS cargan los mismos bytes a la vez, asi que
    parten del mismo contador. Si aun asi se desfasaran, los guid de lo que nazca despues SI estan en la huella
    (`raid` lleva cada monstruo con su guid) y en el resumen del tramo (lineas de actores): se cantaria en esa
    barrera y la ronda de reparacion los iguala. Para poder MEDIRLO sin tocar el esquema, `PartidaEnDisco.Huella`
    devuelve los contadores aparte y cada traza de punto los escribe (`## CONTADORES DE GUID`); lo medido, en 14.6.
- En el doble: `battle` (0 fuera de combate) y SHA-256 de su partida sin el contador de cargas ni el de guid
  (`MazmorraSimulada.Huella`).
- Comparacion: primero el esquema, luego `battle`, luego la partida; la clave de la diferencia dice cual.

## 7. Plazos (`Tiempos`, todos por el reloj del bucle)

| Plazo | Valor | Quien | Al vencer |
|---|---|---|---|
| `PlazoDeAplicacion` (NUEVO) | 60 s | cada participante, sobre `SellarAzarAsync` y sobre `AplicarAccionAsync` (cada uno) | barrera `Aplicada=false` «no termino de ...». Si su juego aviso de una pausa, NO vence mientras dure (y al acabar tiene otro plazo entero) |
| `PlazoDeBarrera` (NUEVO; `--plazo-barrera`) | 120 s | Guardian, desde el RAID_COMMIT, desde el RESUME, o desde la primera barrera de un punto sin commit | quien falte = `SinBarrera` (seccion 8), salvo que este en pausa: se le espera hasta el plazo de SU pausa |
| `PlazoMaximoDePausa` (NUEVO) | 300 s | Guardian y participante | tope de cualquier pausa, diga lo que diga su aviso |
| `PlazoDeReposo`, `PlazoDeSalidaAlMenu`, `PlazoDeCarga`, `PlazoDeConfirmacion` (E2) | 60 / 45 / 180 / 255 s | la ronda de sincronizacion (publicar, soltar, cargar, esperar confirmaciones) | sin punto de reparacion o el Guardian no recarga -> `Detenida`; un seguidor que no confirma queda FUERA de la ronda (no participa) y entra con otra cuando confirme |

`[SIN MEDIR]` con el juego: cuanto dura de verdad un tramo (un turno de monstruo 2-4 s, una afliccion ~17 s
`[MEDIDO-LAB]`); 120 s es holgura, no medida.

## 8. Deteccion, atribucion, reparacion, cortacircuitos, pausas

### 8.1 Que se compara y como se llama cada diferencia (`ComparadorDeBarreras`, `ClaseDesincronizacion`)

| Clase | Dura | Cuando | Causa (texto para «misma causa») |
|---|---|---|---|
| `SinBarrera` | si | no llego en el plazo (y no esta en pausa) | `sinbarrera` |
| `NoAplicada` | si | dijo `Aplicada=false`; o el Guardian no aplico y el si | `noaplicada` |
| `Punto` | si | otro seq, otra clase de punto, otro actor; o un juego «se movio solo» con el turno concedido | `punto:seq`, `punto:clase`, `punto:actor`, `punto:sin-orden` |
| `Generador` | no | un generador del conjunto posterior vale otra cosa, falta o sobra (uno por NOMBRE); **salvo `presentacion`** (ver abajo) | `generador:<nombre>` |
| `Resumen` | no | huella, esquema o n.º de lineas distintos (salvo en la alineacion) | `resumen` |
| `Estado` | no | huella de estado distinta | `estado:battle`, `estado:partida`, `estado:esquema` |

Las duras cortan (una por jugador); las blandas se dan todas. Causa de un conjunto = la de la mas grave (orden de la
tabla; a igual clase, por clave y por jugador). TODO va al registro de diagnostico (`demonio.log`, componente
`expedic`): una linea `DESINCRONIZACION` por diferencia — `Ronda R, punto P, seq S: J2 difiere en generador:rules.
El generador rules de J2 vale 984943658 y el del Guardian 1622650073.` — y `REPARACION`, `MODO_DEGRADADO`,
`EXPEDICION_PARADA`. Y a todos por RAID_DESYNC.

**[DECISION H4b, 2026-10-07] El generador de PRESENTACION se SELLA pero NO se COMPARA en la barrera**
(`ConjuntoDeAzar.SeComparaEnLaBarrera`, `ComparadorDeBarreras`; tambien los conductores de `e2e_h3` y `e2e_h4` comparan
asi). Motivo y evidencia:
- `[MEDIDO]` En dos juegos reales con las mismas ordenes, `presentacion` DIVERGE sin que diverja nada de juego: e2e_h4 de
  las 00:12 (seq 18) y del coordinador a las 00:58 (seq 18): misma huella de estado, mismo resumen del tramo y mismo
  `rules`, solo `presentacion` distinto; y la barrera lo cantaba como desincronizacion (reparacion de ~35 s, y en la
  pasada del coordinador detras vino un atasco). Su estado depende de CUANTAS veces echa a andar o se para el grupo
  (ladrido del 5 % en 73ad90/73b1d0) y de fotogramas pintados (antorcha en `LightTorchOverlay::Render`): de la entrada
  sintetica y del reloj, no de las ordenes. Con la sintesis de entrada no se puede garantizar el mismo numero de
  arranques en dos maquinas.
- `[EXE, laboratorio]` Con los 9 parches «usar presentacion» que la tabla por compilacion aplica al lanzar (73b254,
  7545f7, 7625dc, 7626a3, 762770, 762565, 762629, 7626f6, 594e91; en `vivo-verificado.json`: `parche_ladrido_andar` verificada por el orquestador y
  `parche_ladrido_retroceder`, `parches_antorcha_heroe`, `parches_antorcha_probabilidad`, `parche_ladrido_ataque_monstruo`
  y `los_nueve_parches_juntos` verificadas; y `[MEDIDO]` aplicados en los DOS juegos de cada pasada de e2e_h4: «ladrido-al-andar=aplicado
  ... ladrido-ataque-de-monstruo=aplicado» en `salida-Ana.txt` / `salida-Beto.txt`) el generador de presentacion deja de decidir si se gasta `Rules` en la mazmorra y en el
  combate (`investigacion\re\azar\INFORME.md` 3.2-3.3 y seccion 6, punto 3: «el generador de PRESENTACION si no se
  aplican los parches, porque decide (5 %, 25 %) si se gasta `Rules`»). PERO la tabla de consumidores muestra que lo
  leen y escriben tambien funciones de regla (`Combat_StartTurn`, `Battle::UpdateControl`, `HandleCurioTileTemptations`,
  `OnApplyDot`...): NO esta demostrado que ninguna DECIDA estado con el.
- Por eso la regla es «no se compara, se sella»: cualquier CONSECUENCIA de juego de una diferencia en `presentacion`
  (otra tirada de `Rules`, otro estres, otro botin, otra linea del registro) la sigue viendo la barrera en `rules`,
  `battle`, `anonimo`, el resumen del tramo o la huella de la partida, en ESE mismo punto; y en cada COMMIT todos
  vuelven a sellar el `presentacion` del Guardian. Lo unico que deja de cantarse es una diferencia SIN consecuencias.
- `[MEDIDO, ver DISENO-MAZMORRA-COOP.md 0.0]` La aceptacion `e2e_h4` mete BASURA en el `presentacion` de Beto en la
  orden que lleva del pasillo a la sala del combate (andar, puerta, entrar, montar el combate, turnos de monstruo hasta
  el primer heroe): la barrera no la canta, la de Beto difiere SOLO en `presentacion`, y las tiradas, los sucesos y la
  huella siguen identicos hasta el final.
- `[MEDIDO]` En el COMBATE la regla no quita deteccion: `e2e_h3.ps1 -Pasadas 1` con los binarios nuevos (2026-10-07
  01:45, `herramientas\e2e_h3\ejecuciones\20261007-014549-derivar`) = BIEN; la basura provocada en `battle` de Beto se
  canto en SU barrera (`generador:battle` y `estado:battle`) y se reparo en 26,1 s; 9/10 barreras identicas, 83/83
  tiradas, 355/355 sucesos. Prueba sin juego:
  `ExpedicionPruebas.El_generador_de_presentacion_no_se_compara_en_la_barrera_pero_los_demas_si`.
- Riesgo que queda (`[PLAUSIBLE]`, no medido): si alguna funcion de regla DECIDIERA estado con `presentacion` sin dejar
  rastro inmediato en `rules`/`battle`/resumen/huella, la diferencia se veria mas tarde (en otra barrera) en vez de en
  la suya; la reparacion seria la misma. Para cerrarlo haria falta demostrar en el ejecutable que esos consumidores
  (tabla de `investigacion\re\azar\INFORME.md`) solo afectan a la presentacion.

### 8.2 Reparacion = ronda de sincronizacion (`SincronizarAsync`)

1. Guardian: `Fase = Sincronizando`; LOAD_BARRIER {ronda+1, motivo, seq, recargan} a todos (y a si mismo): nadie
   captura ni aplica desde aqui.
2. `CoordinadorDePartida.PublicarAsync(forzarVersion: true, recargarOrigen: Guardian en recargan)`:
   `ForzarGuardadoAsync` espera un PUNTO DE REPARACION (B-3; `PlazoDeReposo`) y retiene la entrada; empaqueta;
   anota en el registro una version NUEVA aunque el blob no haya cambiado; barrera de carga; el Guardian, si le toca,
   `SoltarPerfilAsync` + `CargarPerfilAsync` + `SellarAzarAsync` sobre SU juego.
3. Seguidores: los de `Recargan` hacen el trasplante de E2 entero y LOAD_READY; los demas dan la version por buena
   sin tocar nada (`PERFIL_EQUIVALENTE`) y LOAD_READY.
4. Guardian, al bajar la barrera de carga: participantes = conectados con juego que confirmaron ESA version; RESUME
   {ronda, seq} a cada uno y a si mismo. **Se reanuda en el mismo seq.**
5. Cada participante: `ConsultarPuntoAsync` -> barrera de alineacion (punto 0). Iguales -> turno / espera.

### 8.3 CORTACIRCUITOS (B-3)

- Modo **Normal**: cualquier diferencia -> reparar. Cuenta `_reparaciones` por mision (se pone a 0 al abrir).
  Pasa a **Degradado** (y esa se repara igual) si `_reparaciones > MaxReparacionesPorMision` (3; `--reparaciones`) o
  si la causa es la MISMA que la de la reparacion anterior («dos seguidas por la misma causa»). Aviso: entrada MODO
  del registro (lo ven todos), `MODO_DEGRADADO` en el diario, linea `EVT EXPEDICION ... modo=Degradado`.
- Modo **Degradado**: ronda de sincronizacion al EMPEZAR cada combate (primer turno de heroe, ya con los monstruos
  creados) y al ACABARLO. Las diferencias BLANDAS se anotan con su atribucion y NO se reparan (decision
  `SoloAnotar`); las DURAS si (ese juego no puede seguir el paso), y si pasan de `MaxReparacionesPorMision` ->
  **Detenida**.
- **Detenida**: nadie tiene turno; PAUSE a todos; `EXPEDICION_PARADA` (nivel error). Las intenciones se rechazan
  (`ExpedicionDetenida`). Sale con la orden `expedicion reanudar` del anfitrion (ronda Manual, modo Degradado).
- Las altas en curso NO cuentan como reparacion. `[PENDIENTE]` «guardar trazas A/B» (B-3): hoy queda la atribucion
  en el diario de cada demonio; copiar los `app.log` de cada juego es de `IJuego`.

### 8.4 Lo retocado en `CoordinadorDePartida` (`Partida.cs`)

`PublicarAsync(..., forzarVersion, recargarOrigen)`; `ResultadoDePublicacion.Cargas` (tarea que termina al bajar la
barrera de carga) y `.OrigenRecargado`; criterio de «ya instalado» = (blob, azar, VERSION) (una version nueva con el
mismo blob se instala); `DarPorInstaladaLaSiguiente()` / `CancelarExencion()` y evento `AlDarPorInstalada`;
`AdmisionAjena` (con expedicion abierta, admitir no publica solo). El camino de D1 / E2 sin expedicion no cambia.

### 8.5 Propiedad y caidas

Dueno efectivo de un heroe = el del reparto si es el Guardian o un participante; si no (sin dueno, caido, aun sin
sincronizar), el Guardian. Jugador que CAE: sale de participantes; si el turno concedido era suyo, se concede otra vez
(turno nuevo) al Guardian; no es una desincronizacion. Jugador que VUELVE o que LLEGA (con juego): ALTA EN CURSO = una
ronda de sincronizacion (motivo `Alta`) en cuanto no haya una accion aplicandose; lo dispara su PRESENCE (al
admitirlo aun no se sabe si trae juego) o su LOAD_READY. Heroe muerto: no vuelve a tener turno; nada que hacer.
Guardian que cae: los seguidores quedan en SINCRONIZANDO hasta que vuelva (Guardian fijo: no hay relevo, H7).

### 8.6 Jugador en pausa (F-16)

`IJuego.AlCambiarPausa` -> PLAYER_PAUSED {enPausa, motivo, plazo} al Guardian, que comprueba la autoria y lo difunde
a los demas (`EVT JUGADOR_EN_PAUSA`). Mientras un participante que falta este en pausa y dentro de su plazo
(min(el que dice, `PlazoMaximoDePausa`)), el plazo de barrera se alarga hasta el fin de su pausa (`BARRERA_EN_PAUSA`);
al volver (`enPausa=false`) su plazo de barrera empieza de nuevo. Pasado el plazo de la pausa sin volver, es
`SinBarrera`. NO cuenta como desincronizacion mientras dura.

## 9. LO QUE `IJuego` DEBE CUMPLIR (lista para E3b; cada punto se comprueba como se dice)

Contrato: `src\DDCoop.Nucleo\Componentes\JuegoYConfiguracion.cs` (interfaz `IJuego`) y `Componentes\Expedicion.cs`.
Referencia ejecutable: `Dobles.JuegoDoble` (pruebas `El_doble_con_mazmorra...` de `DDCoop.Nucleo.Pruebas`). Todo
evento en el hilo del bucle; toda operacion falla solo con `JuegoException`.

1. **`AlLlegarAPunto` se dispara UNA vez cada vez que el juego se para** en: (a) `TurnoDeHeroe`: combate esperando
   la orden de un HEROE (no basta `bs_turn_select_skill`: los monstruos pasan por el `[MEDIDO-LAB]` trampa 22; senal
   firme = la X de pasar encendida o `Battle.turno_actual` en memoria), con el turno YA guardado y el disco quieto;
   (b) `FinDeCombate`: `bs_none` tras un combate (victoria, derrota o retirada) con el juego quieto; (c) `Reposo`:
   sala o pueblo aceptando entrada sin combate, tambien tras `CargarPerfilAsync`. NUNCA en un turno de monstruo ni a
   mitad de animacion. Comprobar: n.º de puntos de un combate = turnos de heroe + 1.
2. **`PuntoDeExpedicion.Numero` es estrictamente creciente** mientras viva el objeto `IJuego`, tambien a traves de un
   cierre y relanzamiento del juego. Comprobar: dos puntos seguidos, y uno antes y otro despues de un trasplante.
3. **`Actor`** (en `TurnoDeHeroe`) = id de plantel del heroe al que le toca (= su guid del registro). Fuente: memoria
   o `raid/battle/initiative` de la partida tras guardar (X-7 `[PENDIENTE]`), nunca el nombre de clase traducido.
4. **`Azar`** = TODOS los generadores situados, leidos con el juego parado en el punto: `rules`, `presentacion`,
   `anonimo` y `battle` (en incursion). Comprobar: dos lecturas separadas 2 s en un punto dan lo mismo.
5. **`Resumen`** = seccion 5, esquema 1, del tramo que acaba en ese punto. Comprobar: dos juegos gemelos que aplican
   las mismas decisiones selladas dan la misma huella en cada punto (es la aceptacion de `e2e_h3`).
6. **`Estado`** = seccion 6, esquema 1, leida tras el guardado del punto. Comprobar: lo mismo; y que `Battle` es
   `raid:battle/seed` del disco.
7. **`ConsultarPuntoAsync`**: si el juego sigue parado en el ultimo punto anunciado, devuelve ese punto (MISMO
   `Numero`, mismo resumen) pero con `Azar` y `Estado` LEIDOS EN ESE MOMENTO (tras un trasplante el demonio sella
   DESPUES del anuncio y pregunta aqui); `FinDeCombate` se devuelve como `Reposo`; en transito (animacion, turno de
   monstruo, carga, pasillo) o fuera de una incursion, null. No espera. Comprobar: tras `SellarAzarAsync(X)`, la
   consulta trae X.
8. **`FijarCapturaAsync`**: `Libre` = el jugador juega normal; `Retenida` = se retiene lo que CONFIRMA una accion
   (clic sobre objetivo, pasar, mover, retirada, objeto) y pasa lo demas (mover el raton, elegir habilidad para
   leerla, hojas): lista BLANCA (C-5, F-10); `Captura(actor, turno)` = ademas lo retenido se interpreta. No es
   `FijarBloqueoDeEntradaAsync` (total, del trasplante), que manda sobre esto. Sobrevive a un relanzamiento.
   Comprobar: en `Retenida`, pulsar una accion no cambia el registro ni los generadores.
9. **`AlCapturarAccion`**: solo en `Captura` y solo acciones de ESE heroe; la accion va ENTERA (seccion 4:
   habilidad por id y RANURA, objetivos por guid y RANGO; pasar; mover a rango), con `Turno` = el de la captura, y
   NO se ejecuta (el juego no llega a ningun punto nuevo; generadores intactos). Entregada UNA, el juego vuelve solo
   a `Retenida`. Comprobar: `Azar` antes = despues; ningun `bs_turn_do_skill`.
10. **`SellarAzarAsync(conjunto)`**: todos en la misma pasada del hilo principal o ninguno; `NoAhora` si alguno no
    existe o el esquema no es el suyo (ya en E2).
11. **`AplicarAccionAsync(accion)`**: se llama justo despues de sellar, con el juego parado en el turno de
    `accion.Actor`. ANTES de tocar nada comprueba que el heroe de turno es ese y que cada objetivo existe y esta en
    el rango que dice (si `Rango != 0`); si no, `Aplicada=false` con el porque («el monstruo 21 esta en el rango 2,
    no en el 1») y el juego NO cambia. Aplica por eventos propios y vuelve en cuanto el registro CONFIRMA el
    arranque: `bs_turn_do_skill` (habilidad) o `bs_after_turn (from bs_turn_select_*)` (pasar, mover) `[MEDIDO-LAB]`
    3.4 del laboratorio; si no lo confirma en su plazo (<= `PlazoDeAplicacion`), `Aplicada=false`. NO espera al final
    del tramo. Comprobar: con un guid inexistente no cambia nada; con uno bueno llega despues un `AlLlegarAPunto`.
12. **Los turnos de MONSTRUO** los resuelve el juego solo, sin eventos ni llamadas; quedan dentro del tramo.
13. **`ForzarGuardadoAsync`** vuelve SOLO en un PUNTO DE REPARACION (B-3): sala o pueblo en reposo, o combate
    esperando la orden de un HEROE con el turno guardado; con la entrada retenida, el disco quieto y los generadores
    de ese instante (E2). Es el mismo punto que diria `ConsultarPuntoAsync`.
14. **`SoltarPerfilAsync` + `CargarPerfilAsync` valen tambien en el juego del GUARDIAN sobre SU propia carpeta**
    (politica «todos»): cierra, relanza, entra, reaplica la retencion Y la captura; al quedar dentro de una incursion
    anuncia el punto (`AlLlegarAPunto`).
15. **`AlCambiarPausa`**: `EnPausa=true` cuando el juego no puede seguir el paso — pantalla de carga, pantalla de
    asercion (`Assert Failed ... ESC to skip`; hoy solo se detecta por imagen), o el agente no contesta — con un
    plazo estimado; `false` al volver. Comprobar: provocar `dormir 5000` en el agente.
16. **Identificadores**: solo id de plantel y guid del registro; ids de habilidad de los ficheros del juego; nunca
    nombres ni texto traducido; las lineas del resumen en ASCII.
17. **Determinismo que el protocolo supone** `[MEDIDO-LAB]` solo en combates cortos: misma partida CARGADA + mismo
    conjunto sellado + misma accion = mismo resumen, mismo conjunto posterior y misma huella de estado. Lo que lo
    rompa sistematicamente lo para el cortacircuitos, pero hay que medirlo: narracion, estados de seleccion, y lo que
    cargar una partida deja distinto (D-1).
18. `Estado` / `AlCambiarEstado` / presencia siguen como en E2 (durante un trasplante, «conectado, Cargando»).

Hoy `JuegoReal` cumple 10, 13 (sin distinguir turno de heroe de turno de monstruo: defecto leve de V2) y 18; 14 solo
para seguidores (para el Guardian el codigo es el mismo, sin probar); lo demas lanza `NotSupportedException`
(`ConsultarPuntoAsync`, `FijarCapturaAsync`), contesta `NoAhora` (`AplicarAccionAsync`) o no se dispara nunca.

## 10. Consola del demonio: lo nuevo

Opciones: `--reparaciones <n>` (1-100; por defecto 3), `--reparacion todos|difieren`, `--plazo-barrera <s>`,
`--juego-doble menu|mazmorra` (SOLO PRUEBAS; exige `--perfil`; no vale con `--juego-raiz`), `--doble-heroes 1,2,7,8`.

Ordenes: `reparto J1=1,2 J2=7,8` (anfitrion; el heroe que no salga es del anfitrion) · `expedicion [abrir | cerrar |
reanudar | estado]` (anfitrion; `abrir` y `reanudar` no bloquean la consola: contestan con `EXPEDICION_EN_MARCHA` o
`EXPEDICION_NO_ABIERTA` cuando acaba la ronda) · `intento <heroe> pasar | mover <rango> | habilidad <ranura> <id>
<guid>[@rango]` (cualquiera; SIN pasar por la captura del juego; lo valida el Guardian) · con `--juego-doble`:
`doble mazmorra | combate [n] | jugar | fallo perder|noaplicar|mal | derivar <generador> [tras-sellar] | deriva-guid
<n> | pausa si|no [carga|asercion|sinresponder] [segundos] | estado`.

Lineas (solo salen con expedicion; la secuencia de D1 que fijan `ProgramaPruebas` y `e2e_d1.ps1` no cambia):

```
EVT EXPEDICION abierta=si|no mision=N modo=Normal|Degradado|Detenida reparto="H1=J1 H2=J1 H7=J2 H8=J2" causa=""
EVT SINCRONIZANDO ronda=R motivo=Apertura|Alta|Reparacion|InicioDeCombate|FinDeCombate|Manual seq=S recargan=J1,J2 detalle=""
EVT REANUDADA ronda=R seq=S                                   · EVT EXPEDICION_EN_MARCHA detalle="Ronda 1: version 2, participan J1,J2."
EVT TURNO turno=T actor=H7 dueno=J2 seq=S mio=si|no           · EVT INTENTO turno=T accion="Habilidad H7 golpe#1 -> M20@1"
EVT INTENTO_RECHAZADO turno=T motivo=HeroeAjeno|FueraDeTurno|TurnoPasado|BarreraPendiente|Sincronizando|AccionInvalida|NoAplicable|ExpedicionDetenida|SesionInvalida detalle=""
EVT COMMIT seq=S turno=T origen=J2 accion="..." esquema=1 anonimo=N battle=N rules=N
EVT ACCION_APLICADA seq=S                                     · EVT ACCION_NO_APLICADA seq=S detalle=""
EVT BARRERA_MIA ronda=R punto=P seq=S aplicada=si clase=TurnoDeHeroe actor=H8 resumen=<16 hex>:<lineas> estado=<esq>:<battle>:<16 hex> esquema=1 anonimo=N ...
EVT BARRERAS_IGUALES ronda=R punto=P seq=S juegos=2 clase=... actor=...                        (solo el Guardian)
EVT DESINCRONIZACION seq=S ronda=R punto=P jugador=J2 clase=Generador causa=generador:rules linea=-1 esperado="" obtenido="" texto=""
EVT REPARACION numero=N decision=Reparar|SoloAnotar|Detener modo=... seq=S
EVT JUGADOR_EN_PAUSA jugador=J2 pausa=si|no motivo=Carga|Asercion|SinResponder plazo=<s> detalle=""
EVT COMBATE_TERMINADO seq=S          · EVT EXPEDICION_DETENIDA detalle=""          · EVT ORDEN_FALLIDA orden= detalle=""
EVT JUEGO_DOBLE ... · EVT DOBLE ... · EVT DOBLE_JUGADA accion="" captura= retenidas= · EVT DOBLE_SIN_JUGADA · EVT DOBLE_FALLO · EVT DOBLE_DERIVA · EVT DOBLE_DERIVA_GUID
```

Codigos nuevos en `demonio.log` (componente `expedic`): `REPARTO`, `EXPEDICION_ABIERTA`, `EXPEDICION_CERRADA`,
`SINCRONIZANDO`, `REANUDADA`, `TURNO`, `INTENTO`, `INTENTO_NO_ADMITIDO`, `INTENTO_RECHAZADO`, `COMMIT`,
`ACCION_APLICADA`, `ACCION_NO_APLICADA`, `ACCION_NO_APLICABLE`, `BARRERA_MANDADA` y `BARRERAS_IGUALES` (traza),
`BARRERA_DESCARTADA` (traza), `BARRERA_EN_PAUSA`, `DESINCRONIZACION`, `REPARACION`, `MODO_DEGRADADO`,
`EXPEDICION_DETENIDA`, `EXPEDICION_PARADA`, `COMBATE_TERMINADO`, `ALTA_EN_CURSO`, `JUGADOR_FUERA`,
`FUERA_DE_LA_RONDA`, `JUGADOR_EN_PAUSA`, `JUGADOR_SIN_PAUSA`, `CAPTURA_SIN_FIJAR`, `PUNTO_SIN_CONSULTAR`; y en
`demonio`: `PERFIL_EQUIVALENTE`, `ORIGEN_RECARGADO`, `ORIGEN_NO_RECARGADO`.

## 11. Pruebas y salidas reales

```
dotnet build src\DDCoop.sln -nodeReuse:false -p:UseSharedCompilation=false        (2026-10-05 18:02)
  Build succeeded.    0 Warning(s)    0 Error(s)
dotnet test  src\DDCoop.sln -nodeReuse:false -p:UseSharedCompilation=false --no-build
  Passed!  - Failed:     0, Passed:     2, Skipped:     0, Total:     2, Duration: 12 ms - DDCoop.Reservas.Pruebas.dll (net9.0)
  Passed!  - Failed:     0, Passed:    13, Skipped:     0, Total:    13, Duration: 421 ms - DDCoop.Paridad.Pruebas.dll (net9.0)
  Passed!  - Failed:     0, Passed:    46, Skipped:     0, Total:    46, Duration: 819 ms - DDCoop.Blobs.Pruebas.dll (net9.0)
  Passed!  - Failed:     0, Passed:   433, Skipped:     0, Total:   433, Duration: 711 ms - DDCoop.Nucleo.Pruebas.dll (net9.0)
  Passed!  - Failed:     0, Passed:    21, Skipped:     0, Total:    21, Duration: 1 s - DDCoop.Sesion.Pruebas.dll (net9.0)
  Passed!  - Failed:     0, Passed:    53, Skipped:     5, Total:    58, Duration: 2 s - DDCoop.Juego.Pruebas.dll (net9.0)
  Passed!  - Failed:     0, Passed:    77, Skipped:     0, Total:    77, Duration: 7 s - DDCoop.Demonio.Pruebas.dll (net9.0)
  Passed!  - Failed:     0, Passed:    28, Skipped:     0, Total:    28, Duration: 9 s - DDCoop.Red.Pruebas.dll (net9.0)
  (673 pasan, 5 omitidas = las de juego real, 0 fallan. Copia: herramientas\e2e_h3_dobles\ejecuciones\salida-dotnet-test-20261005-1803.txt)
```

- `tests\DDCoop.Demonio.Pruebas\ExpedicionPruebas.cs` (16; el demonio ENTERO sobre red en memoria y bucle manual, un
  `JuegoDoble` con mazmorra por jugador; `MesaDeExpedicion`): combate entero con DOS jugadores (mismas mazmorra, huella
  y generadores; cada turno a su dueno; todos sellan el conjunto de cada commit; seq sin huecos) · dos combates con
  CUATRO jugadores, un heroe cada uno · intencion de heroe ajeno, fuera de turno, de turno pasado, sin heroe y con
  barrera pendiente: rechazadas con su motivo y nada cambia · ACCION PERDIDA: se canta al vencer el plazo
  (`SinBarrera`), se repara y sigue en el mismo seq · un juego no aplica (`NoAplicada`, inmediato) y ninguno aplica
  (`NoAplicable`, turno otra vez; tambien por rango de objetivo) · DERIVA antes del commit la corrige el sellado;
  despues la canta la barrera con el nombre del generador y se repara · APLICAR MAL: resumen con su primera linea
  distinta + huella de estado · DOS REPARACIONES SEGUIDAS POR LA MISMA CAUSA -> degradado (blandas solo anotadas,
  trasplante al acabar y al empezar cada combate) · mas reparaciones que el limite -> degradado -> DETENIDA ->
  reanudar · JUGADOR QUE SE CAE (su turno pasa al Guardian) Y VUELVE (alta en curso = trasplante) · JUGADOR EN PAUSA
  (no es desincronizacion; plazo; aviso a los demas) · desfase de guid al cargar con las dos politicas (D-1) · quien
  no difiere no recarga (`PERFIL_EQUIVALENTE`) · el que llega con la expedicion abierta, y el demonio sin juego · solo
  el Guardian con juego abre; el libro por instantanea · opciones de consola y orden `intento`.
- `tests\DDCoop.Nucleo.Pruebas\ExpedicionPruebas.cs` (10): resumen (normalizacion y huella calculada a mano), primera
  diferencia, comparador (duras, blandas, causa), reparto, forma en el cable de RAID_COMMIT byte a byte, mazmorra
  simulada (determinismo, guardar / cargar, acciones que no valen) y el doble (puntos, captura, fallos, carga).
  Ademas las teorias del catalogo cubren solas los mensajes nuevos y los de forma nueva (ida y vuelta, cortes,
  bytes al azar).
- **`herramientas\e2e_h3_dobles\e2e_h3_dobles.ps1`** (una orden; `-Reparacion todos|difieren`, `-PlazoBarrera`,
  `-SinCompilar`; ~12 s; cada pasada en `ejecuciones\<fecha>\` con `salida-Ana.txt`, `salida-Beto.txt` y los
  `demonio.log`). Comprueba SOBRE LO QUE IMPRIME CADA PROCESO, sin creer al Guardian: `BARRERA_MIA` de Ana y de Beto
  identicas en todos los puntos menos en los cantados (ni falsos positivos ni negativos), mismos COMMIT, dueno de
  cada accion, atribucion y reparacion de cada desincronizacion, estado final de los dos juegos de mentira. Salida
  real de la pasada de las 18:01:59 (EXTRACTO: rutas acortadas con `...`, sin el volcado final de lineas EVT; entera
  en `ejecuciones\salida-e2e_h3_dobles-20261005-180159-todos.txt`; la de `-Reparacion difieren`, tambien `BIEN`, en
  `...-180209-difieren.txt`):

```
powershell -NoProfile -ExecutionPolicy Bypass -File herramientas\e2e_h3_dobles\e2e_h3_dobles.ps1 -SinCompilar
=== e2e_h3_dobles: expedicion por decisiones, dos demonios como procesos con juegos de mentira (2026-10-05 18:01:59) ===
[1] Puertos TCP en escucha antes: 39 distintos. El 34333 (defecto del cooperativo) esta libre y esta prueba NO lo abre: usa 127.0.0.1 con puerto 0 (efimero).
[2] Carpeta de la pasada: ...\herramientas\e2e_h3_dobles\ejecuciones\20261005-180200
    Sin juego: cada demonio lleva un JuegoDoble (--juego-doble). Reparacion: recargan 'todos'. Plazo de barrera: 6 s.
[3] Arrancando los demonios (cada uno con --vida-maxima 180: si esta prueba muriera, se apagarian solos)
  [ok] Ana escucha en 127.0.0.1:53292; su juego de mentira esta dentro de la mazmorra (heroes 1, 2, 7, 8), en reposo
  [ok] son dos procesos distintos (pid 53704 y pid 8228)
  [ok] Beto admitido como J2 por el Guardian J1
  [ok] Beto recibe la partida de Ana al entrar (alta en curso de E2): su juego de mentira entra en la mazmorra
[4] Reparto y apertura de la expedicion
  [ok] Ana ve el reparto (va en el registro ordenado): H1=J1 H2=J1 H7=J2 H8=J2
  [ok] Beto ve el reparto (va en el registro ordenado): H1=J1 H2=J1 H7=J2 H8=J2
  [ok] Ana: ronda de sincronizacion 1 por Apertura; recargan J1,J2
  [ok] Ana reanuda en la ronda 1, seq 0
  [ok] Beto: ronda de sincronizacion 1 por Apertura; recargan J1,J2
  [ok] Beto reanuda en la ronda 1, seq 0
  [ok] el Guardian compara donde quedo cada juego tras sincronizar: 2 juegos iguales, en reposo
[5] COMBATE 1 (limpio): los dos juegos entran en una sala con 2 monstruos; cada turno lo decide su dueno
  [ok] combate 1 terminado en los dos juegos tras la accion 4 (273 ms con juegos de mentira)
  [ok] combate 1: ninguna desincronizacion (0)
[6] COMBATE 2 (4 monstruos) con fallos PROVOCADOS en el juego de Beto
  [ok] (a) Beto propone una accion para H2, que es de J1 -> rechazada: HeroeAjeno (H2 no es de J2: lo maneja J1.)
  [ok] (a) Beto propone una accion para H7, que es suyo pero no le toca -> rechazada: FueraDeTurno (Ahora le toca a H2, no a H7.)
  [ok] (a) Beto pulsa en su juego sin ser su turno: retenido (captura=Retenida, retenidas=1)
  [ok] (a) nada ha cambiado: el Guardian sigue en fase Concedido, seq 4
  [ok] (b) Beto avisa de que su juego esta en pausa (asercion, 30 s) y de que vuelve: Ana lo ve (JUGADOR_EN_PAUSA si / no)
    (c) provocada en el turno 7: el generador rules de Beto dara un paso de mas justo despues de sellar
    (d) provocada en el turno 10: el juego de Beto se tragara la accion (se cantara al vencer el plazo de barrera, 6 s)
  [ok] combate 2 terminado en los dos juegos tras la accion 14 (7012 ms, con 6 s de espera de la accion perdida)
  [ok] se provocaron los cuatro casos: ajeno, deriva, pausa, perdida
    Ana : mazmorra=H1:1:27 H2:2:24 H7:3:28 H8:4:28 |   esquema=1 anonimo=1 battle=510616708 rules=470211272
    Beto: mazmorra=H1:1:27 H2:2:24 H7:3:28 H8:4:28 |   esquema=1 anonimo=1 battle=510616708 rules=470211272
  [ok] los dos juegos de mentira acaban con la MISMA mazmorra (heroes: guid, rango y vida)
  [ok] y con los MISMOS generadores de azar
[7] Cierre de la expedicion
  [ok] expedicion cerrada: lo ven los dos (registro ordenado)
[8] Despedida
[9] Comprobaciones sobre lo que imprimio cada proceso
  [ok] el Guardian ordeno 14 acciones con seq 1..14, sin huecos
  [ok] y son las 14 que dice el fin del combate 2
  [ok] cada accion la propuso el dueno de ese heroe segun el reparto (J1: 7 acciones; J2: 7)
  [ok] decidieron los dos jugadores
  [ok] Beto recibio los mismos 14 COMMIT, identicos (seq, accion y conjunto de generadores a sellar)
  [ok] barreras IDENTICAS en 17 puntos (seq, clase, actor, huella del resumen, huella de estado y cada generador), comparadas aqui linea a linea
  [ok] ningun punto difiere sin que el Guardian lo cantara (0)
  [ok] ningun punto cantado tenia las barreras iguales (0)
  [ok] el Guardian canto exactamente las 2 desincronizaciones provocadas, y en esos puntos las barreras difieren de verdad (2 de 2)
  [ok] (c) la deriva se canto con su atribucion: jugador=J2 clase=Generador causa=generador:rules
        EVT DESINCRONIZACION seq=7 ronda=1 punto=9 jugador=J2 clase=Generador causa=generador:rules linea=-1 esperado="1622650073" obtenido="984943658" texto="El generador rules de J2 vale 984943658 y el del Guardian 1622650073."
  [ok] (d) la accion perdida se canto con su atribucion: jugador=J2 clase=SinBarrera causa=sinbarrera
        EVT DESINCRONIZACION seq=10 ronda=2 punto=3 jugador=J2 clase=SinBarrera causa=sinbarrera linea=-1 esperado="TurnoDeHeroe H2" obtenido="nada" texto="J2 no ha mandado su barrera en el plazo."
  [ok] dos reparaciones, las dos 'decision=Reparar modo=Normal' (causas distintas: no salta el cortacircuitos)
  [ok] reparacion 1: ronda 2, los dos reanudan en el MISMO seq 7 y sus juegos vuelven a coincidir (barrera de alineacion igual)
  [ok] reparacion 2: ronda 3, los dos reanudan en el MISMO seq 10 y sus juegos vuelven a coincidir (barrera de alineacion igual)
    Beto instalo la partida del Guardian 4 veces (alta, apertura y 2 reparaciones)
  [ok] la expedicion no se detuvo en ningun momento
  [ok] ninguna orden fallida ni accion sin aplicar
  [ok] Ana (pid 53704) termino solo, codigo 0          [ok] Ana dijo EVT FIN codigo=0          [ok] Ana: ninguna linea ERROR en su registro de diagnostico
  [ok] Beto (pid 8228) termino solo, codigo 0          [ok] Beto dijo EVT FIN codigo=0         [ok] Beto: ninguna linea ERROR en su registro de diagnostico
  [ok] no queda vivo ningun DDCoop.Demonio de esta prueba (0; ajenos que ya estaban: 0)
  [ok] el puerto efimero 53292 ya no esta en escucha
  [ok] el 34333 no lo ha abierto esta prueba
RESULTADO: BIEN - 14 acciones en dos combates, 2 desincronizaciones provocadas detectadas con atribucion y reparadas; barreras identicas en el resto.
codigo de salida: 0
```

  (En el extracto, las lineas de Ana y Beto «termino solo / FIN / ninguna linea ERROR» van juntadas de tres en tres.)
  Los tiempos son de un juego de mentira que aplica al instante: NO dicen nada del juego real (alli una ronda es
  18-25 s `[MEDIDO-LAB]` E2 y la aceptacion de `e2e_h3` pide reparar en menos de 40 s).
- `herramientas\e2e_d1\e2e_d1.ps1` tras los cambios `[MEDIDO 18:02]`: `RESULTADO: BIEN`, codigo 0, 26 `[ok]`, mismo
  blob `5868f36d...2010`.

## 12. Lo que NO esta hecho, limites y riesgos

- **Nada de esto ha tocado el juego real.** Todo `[MEDIDO]` de este documento es con `JuegoDoble`, que NO imita las
  reglas del juego: imita lo que al demonio le importa (puntos, generadores que se guardan y que no, partida que se
  trasplanta, registro por guid). La seccion 9 es un contrato sin implementar en `JuegoReal`.
- `e2e_h2.ps1` (con juego) sin repetir tras tocar `Partida.cs` y `Programa.cs`. `[PENDIENTE, lo primero de E3b]`
- D-1 es una DECISION apoyada en lo medido por V2 y simulada aqui; que el Guardian recargando su partida quede
  identico a los demas esta `[SIN MEDIR]`. Y su coste: cada ronda cierra y relanza TODOS los juegos (el del
  anfitrion tambien), y un alta en curso hace recargar a todos.
- El esquema 1 del resumen y el de la huella de estado estan `[SIN MEDIR]` contra dos juegos: los riesgos conocidos
  de falsa diferencia son la narracion, los estados de seleccion (ya fundidos), y lo que una carga deja sin escribir.
- Un recien llegado puede instalar DOS veces: la partida vigente (al ver el registro) y la de su ronda de alta.
- En `Detenida` no hay salida automatica: hace falta la orden `expedicion reanudar` del anfitrion.
- Guardian SIN juego, o cuyo juego muere a mitad: no puede llevar la expedicion (su barrera es la referencia); hoy
  acaba en `Detenida` tras agotar reparaciones, cada una esperando `PlazoDeBarrera`. Sin relevo de Guardian (H7).
- OWNERSHIP_SET sin manejador (el reparto solo se fija en la consola del anfitrion); TOKEN_SET, EMBARK_COMMIT,
  RAID_END y SETTLEMENT sin usar (H4'). Fuera de combate no hay ordenes (testigo de lider: H4'): los juegos llegan a
  la sala cada uno por su cuenta (en la prueba, la orden `doble combate` en los dos).
- Solo se capturan y aplican habilidad, pasar y mover; objeto, retirada, y lo de fuera de combate viajan en
  `AccionIncursion` pero ni el doble ni nadie los aplica. Curas y habilidades sobre un companero: el protocolo las
  lleva (`BandoActor.Heroe`), el doble no las simula.
- El turno concedido no tiene plazo (un jugador que no decide para a todos; el anfitrion puede cambiar el reparto).
- «Guardar trazas A/B» al saltar el cortacircuitos: no hecho (solo la atribucion en `demonio.log`).
- Un participante cuyo demonio se quedo fuera de una ronda (no confirmo la partida) no aplica nada hasta la ronda
  siguiente, que se dispara sola cuando confirma; si nunca confirma, se queda mirando.
- Defectos de V2 sobre E2: «juego huerfano» ARREGLADO en la reanudacion de E3b (14.6; probado con el juego de
  pega, `[SIN MEDIR]` con el real); «contadores de guid» TRATADO (seccion 6 y 14.6); «`CandidatoAReposo` no distingue
  turno de monstruo» cerrado por E3b para los puntos de la expedicion (14.3, n.º 13). Sigue ABIERTO: entrada
  retenida sin soltar en una carrera de plazos.
- Sin medir: dos maquinas, latencia real, mas de 4 demonios, sesiones largas, mods.

## 13. Trampas pisadas en E3a

1. `[MEDIDO con dobles]` **El punto que el juego anuncia al cargar trae los generadores de ANTES de sellar.** La
   alineacion tras una ronda tiene que salir de la CONSULTA (`ConsultarPuntoAsync`, despues de `SellarAzarAsync`), no
   del evento; y la consulta tiene que releer los generadores. La primera version del doble devolvia el punto
   guardado: pasaba con «todos» por casualidad (los dos dobles daban el mismo valor «propio») y fallaba con
   «difieren». Ahora cada doble tiene su sal.
2. `[MEDIDO con dobles]` **Quien no recarga esta, tras un combate, en «fin de combate»; quien recarga, en «reposo».**
   Con «difieren» en modo degradado daba una diferencia DURA en cada ronda hasta `Detenida` (cinco rondas). Regla:
   donde ESTA un juego nunca es `FinDeCombate` (D-4).
3. Un demonio SIN juego tambien confirma la partida (la instala en su carpeta): si no se mira la presencia, entra de
   participante y nunca manda barreras. Y al admitir a alguien su presencia aun es `Desconocido`: el alta en curso
   se decide con su PRESENCE.
4. La entrada del registro y un mensaje directo que llegan en el mismo trozo de red se procesan en la misma vuelta:
   la reaccion ENCOLADA al cambio del registro corre DESPUES del mensaje. Por eso abrir la expedicion no toca los
   contadores del participante (los pone el RESUME) y la reaccion es idempotente.
5. `PublicarAsync` no anota version nueva si la carpeta y el azar no han cambiado: una reparacion justo despues de
   otra publicacion no reinstalaba a nadie. De ahi `forzarVersion` y que «instalado» cuente la version.
6. `ProgramaPruebas` fija la secuencia EXACTA de lineas `EVT` de un anfitrion: recuperar el registro vacio dispara el
   cambio del libro de expedicion, que no debe imprimir nada (se compara una firma de lo visible).
7. El fabricante de mensajes al azar de las pruebas del nucleo (`Generador`, por reflexion) no sabia construir un
   `ConjuntoDeAzar` (su constructor pide nombres canonicos): caso especial en `Utiles.cs`.
8. Con el doble, `AplicarAccionAsync` termina y anuncia el punto siguiente EN LA MISMA LLAMADA: `_seqAplicado` se fija
   antes de aplicar, y la barrera propia del Guardian va por la mensajeria (vuelta siguiente), no en directo.
9. Una accion fallida y otra buena dan con el 87 % la misma tirada de acierto: «aplicar mal» en el doble es PASAR en
   vez de golpear (lineas distintas siempre), no golpear a otro.
10. En la punta a punta, el resumen de la barrera de alineacion difiere a proposito con «difieren» (D-4): el guion
    no lo compara en el punto 0.

## 14. E3b: el combate cooperativo SOBRE EL JUEGO REAL (2026-10-05, tarde-noche)

Todo lo de esta seccion marcado `[MEDIDO]` lo esta en el juego real (P y Q del laboratorio, ejecutable sin Steam
25463639, campana sin mods con todos los DLC) con `herramientas\e2e_h3\e2e_h3.ps1`; cada pasada deja su carpeta en
`herramientas\e2e_h3\ejecuciones\<fecha>-<fallo>\` (salida de cada proceso, `demonio.log`, `puntos\punto-NNNN.txt`
con el resumen del tramo y la forma canonica de la partida en cada punto, y los `app.log` de los dos juegos).

### 14.1 Que hay y donde

| Pieza | Fichero | Que hace |
|---|---|---|
| Lectura del combate EN MEMORIA | `src\DDCoop.Agente\Combate.cs` (orden `combate`), `src\DDCoop.Juego\Combate.cs` (`LecturaDeCombate`, `IFuenteDeCombate`) | Estado `bs_*`, a quien le toca (heroe por id de plantel, monstruo por guid), habilidad elegida, objetivos. Direcciones: `Compilacion.Mapa`, SOLO las `verificada` de `vivo-verificado.json`. |
| PORTERIA POR ZONAS | `src\DDCoop.Agente\Entradas.cs` (ordenes `porteria`, `zonas`, `captura`), `GeometriaDeCombate` | Lista blanca: `retenida` = solo pasa el movimiento del raton; `captura H` = ademas pasa elegir habilidad (tecla 1..4 o su icono) y se RETIENE lo que confirma (clic sobre un actor, X de pasar). Detalle: `docs\PLATAFORMA.md`. |
| Seguimiento por el registro | `SeguimientoDeCombate` (`src\DDCoop.Juego\Combate.cs`) | Formacion (bloques `RERANK-POS`, mascara de rangos, cadaveres), contadores y RESUMEN DEL TRAMO (esquema 2). |
| Puntos, aplicar, porteria | `src\DDCoop.Juego\JuegoEnMarcha.cs` (`Sondear`, `PuntoVigente`, `AplicarHabilidad`, `AplicarPasar`, `FijarPorteria`, `Formacion`) | Lo nuevo de `IJuegoControlado`. |
| Partida en disco | `src\DDCoop.Demonio\PartidaEnDisco.cs` | HUELLA DE ESTADO (esquema 1) y RANURAS de cada heroe, con el codec DSON. |
| `IJuego` de verdad | `src\DDCoop.Demonio\JuegoReal.cs` | `AlLlegarAPunto`, `ConsultarPuntoAsync`, `FijarCapturaAsync`, `AlCapturarAccion` (+ `AlNoInterpretar`), `AplicarAccionAsync`, fallos provocados. |
| Consola | `src\DDCoop.Demonio\Programa.cs`, `Configuracion.cs` | Ordenes `combate`, `habilidades`, `porteria`, `punto`, `fallo derivar <generador> | fallo tragar` (solo pruebas); `intento ... habilidad <ranura> <id> H<id>[@rango]` (objetivo heroe); opcion `--juego-trazas`; lineas `COMBATE`, `HABILIDADES`, `PORTERIA`, `PUNTO`, `FALLO_PROVOCADO`, `CAPTURA_NO_INTERPRETADA`. |
| Prueba de aceptacion | `herramientas\e2e_h3\e2e_h3.ps1` + `Conductor\` (C#) + `humo.py` | Una orden. Los «jugadores» van por `CanalPorHiloRemoto`. |

### 14.2 Decisiones de E3b `[DECISION]` (y que dice lo medido)

- **E-1 Fuente de «a quien le toca» y de «que ha elegido» = la MEMORIA** (agente, hilo principal), porque el
  laboratorio la verifico en vivo (50 turnos). La iniciativa de `persist.raid.json` NO se usa: `[MEDIDO]` aqui que
  `raid/battle/currentturn` del disco no vale para saber a quien le toca (14.5). La costura para cambiar de fuente es
  `IFuenteDeCombate` (una clase; nada mas la conoce).
- **E-2 TurnoDeHeroe = (estado de eleccion 29 / 30) Y (el actor del turno, por indice y por puntero directo, es un
  heroe)**, con el registro ya en estado de eleccion. Sustituye a la «X de pasar encendida» del laboratorio (misma
  senal, leida de memoria en vez de pixeles). `[MEDIDO]`: en las pasadas ningun punto cayo en turno de monstruo.
- **E-3 Un punto se anuncia cuando dos sondeos seguidos (100 ms) ven lo mismo** (misma clave, ninguna linea nueva de
  registro, ninguna escritura de la partida) **y han pasado 300 ms desde la ultima escritura del disco**. `[MEDIDO]`
  con esa calma la huella de estado de los dos juegos coincidio en TODOS los puntos no provocados.
- **E-4 Resumen del tramo: ESQUEMA 2** = el esquema 1 de la seccion 5 con dos cambios: (a) SIN la narracion (el
  laboratorio midio que no es senal firme; aqui no se ha llegado a medir que difiera: se quito antes de arriesgar
  falsos positivos); (b) los estados de eleccion se funden TAMBIEN a traves de la frontera de un tramo (la linea
  `estado bs_turn_select` que abriria un tramo se quita si el anterior acabo en eleccion): elegir, cambiar de
  habilidad o entrar ya con una elegida depende de cada jugador y de cada juego, no es estado. `JuegoReal` lo
  produce con `ResumenDeTramo(2, lineas)`; el doble sigue en el 1 (el comparador solo exige que coincidan).
- **E-5 La intencion sale de: zona del clic retenido + habilidad elegida EN MEMORIA en ese instante + ranura segun
  `selected_combat_skills` de la partida + formacion del registro.** Si algo no casa (no habia habilidad elegida, la
  tecla pulsada y la memoria no coinciden, el puesto esta vacio, la habilidad no esta equipada, era «mover») NO se
  manda nada: `EVT CAPTURA_NO_INTERPRETADA` con el porque y la captura se vuelve a poner. Nunca se adivina.
- **E-6 Aplicar = eventos PROPIOS del agente** (`secuencia`): tecla de la ranura (si esa habilidad no estaba ya
  elegida) + clic en el puesto del objetivo, con tres verificaciones: antes (turno y rango de cada objetivo), en
  medio (la memoria dice que lo elegido ES el id del commit) y despues (`bs_turn_do_skill` en el registro y la
  memoria con la habilidad y el objetivo ejecutados). Pasar = clic propio en la X.
- **E-7 Los NUEVE parches «usar presentacion»** (B-1) van ya en la tabla de la compilacion y se aplican al arrancar
  (antes solo el de andar): el laboratorio los verifico uno a uno en vivo. `[MEDIDO]` aqui: los nueve `aplicado` en
  todos los arranques y el combate sale igual en los dos juegos.
- **E-8 D-1 CONFIRMADA y ademas NECESARIA** `[MEDIDO]`: con «todos recargan», tras cada ronda los dos juegos quedan
  en el mismo punto con la misma huella de estado. Y por 14.5 «solo los que difieren» NO puede converger a mitad de
  una ronda: el que recarga puede aparecer en OTRO turno que el que no recarga.

### 14.3 Lo que `JuegoReal` cumple de la seccion 9 (punto por punto)

| N.º | Estado | Como esta probado |
|---|---|---|
| 1 `AlLlegarAPunto` | HECHO | `e2e_h3`: un punto por turno de heroe + fin de combate; ninguno en turno de monstruo. Reposo en sala: en `humo.py`. Reposo en el PUEBLO: NO (fuera de una incursion no se anuncian puntos). |
| 2 `Numero` creciente | HECHO | `El_numero_de_punto_sigue_creciendo...` (pega) y `e2e_h3` (puntos 1..N a traves de dos relanzamientos). |
| 3 `Actor` | HECHO | Id de plantel leido de memoria (`Actor+0x130C`). |
| 4 `Azar` | HECHO | Los cuatro generadores, del agente. |
| 5 `Resumen` | HECHO (esquema 2) | `e2e_h3`: igual en los dos juegos en todos los puntos no provocados; `LasGemelasDelLaboratorio...` sobre registros reales. |
| 6 `Estado` | HECHO | `PartidaEnDisco.Huella`; `e2e_h3`: igual en los dos juegos en todos los puntos no provocados. |
| 7 `ConsultarPuntoAsync` | HECHO | `Un_punto_del_juego_llega...` (pega) y la alineacion de cada ronda de `e2e_h3`. |
| 8 `FijarCapturaAsync` | HECHO | Porteria por zonas; sobrevive al relanzamiento. `e2e_h3`: el que no tiene el turno no consigue nada. |
| 9 `AlCapturarAccion` | HECHO para habilidad y pasar | `e2e_h3`: cada accion sale de un clic retenido. MOVER: no. |
| 10 `SellarAzarAsync` | HECHO (E2) | — |
| 11 `AplicarAccionAsync` | HECHO para habilidad (monstruo, aliado, uno mismo, area) y pasar | `e2e_h3`. MOVER, objeto, retirada: `Aplicada` false con el porque. |
| 12 Turnos de monstruo | HECHO | Caen dentro del tramo. |
| 13 `ForzarGuardadoAsync` en punto de reparacion | HECHO | En combate exige turno de HEROE por memoria (cierra el defecto de V2). |
| 14 Soltar + cargar en el Guardian | HECHO | Cada ronda de `e2e_h3` (el Guardian tambien recarga). |
| 15 `AlCambiarPausa` | NO HECHO | No se dispara nunca. |
| 16 Identificadores | HECHO | Solo id de plantel, guid, ids de habilidad; resumen en ASCII. |
| 17 Determinismo | MEDIDO en un combate corto, varias pasadas | 14.4. |
| 18 Estado / presencia | HECHO (E2) | — |

### 14.4 Numeros de las pasadas de `e2e_h3` `[MEDIDO]`

Todas con `-Fallo derivar -EnAccion 3` (basura en el generador `battle` de Beto justo despues de sellar la accion 3),
dos juegos (P anfitrion, Q invitado) y, en la misma maquina, 0 o 1 instancia mas del laboratorio. Tiempos en ms desde
el clic del jugador (min / mediana / max de las acciones limpias). «Aplicada» = `ACCION_APLICADA` en los DOS procesos
(la accion entro en los dos juegos y se verifico en memoria); «barreras» = el Guardian ya comparo el punto siguiente
(incluye la animacion y los turnos de monstruo que caigan en el tramo).

| Pasada (`ejecuciones\`) | Resultado | Acciones | Trasplante | Apertura (ronda 1) | clic -> commit | clic -> aplicada en los dos | clic -> barreras | Reparacion | Tiradas / sucesos iguales |
|---|---|---|---|---|---|---|---|---|---|
| `20261005-185112` | FALLO (2), del guion (sin cura; PID en la comparacion) | 4 | 23,3 s | 25,4 s | — | 249-362 | — | 24,8 s | — |
| `20261005-190156` | FALLO (5): defecto de `AplicarHabilidad` (corregido), cantado y reparado solo | 9 | — | 23,2 s | 81 / 128 / 189 | mediana 345, max 437 | 2742-12622 | 22,5 s y 24,1 s | 170 de 172 sucesos |
| `20261005-192206` | FALLO (1): sin cura (tecla desatendida, 14.5 n.º 5) | 8 | 21,6 s | 26,5 s | 80 / 128 / 226 | 250 / 561 / 1448 | 4504 / 10047 / 13044 | 27,4 s | 72 de 72 / 336 de 336 |
| **`20261005-195423`** | **BIEN** | 8 | 19,7 s | 25,0 s | 78 / 80 / 90 | 218 / 295 / 316 | 2564 / 4447 / 12376 | **22,6 s** | 83 de 83 / 355 de 355 |
| **`20261005-195727`** | **BIEN** | 8 | 19,3 s | 22,3 s | 78 / 80 / 89 | 279 / 296 / 315 | 2564 / 5708 / 12336 | **24,0 s** | 83 de 83 / 355 de 355 |
| **`20261005-200030`** | **BIEN** | 8 | 19,7 s | 22,5 s | 79 / 81 / 90 | 216 / 297 / 317 | 2589 / 4384 / 12358 | **22,7 s** | 83 de 83 / 355 de 355 |

Las tres ultimas son la ACEPTACION (una sola orden, `-Pasadas 3`; salida entera:
`ejecuciones\salida-e2e_h3-20261005-195422-tres-pasadas-b.txt`; duracion de cada pasada 182 / 181 / 179 s). En cada
una: mismos 8 COMMIT en los dos procesos (seq 1..8; J1 decidio 4 y J2 otros 4, cada uno en SU juego); barreras
identicas en 9 de 10 puntos y la decima es la provocada, cantada EN esa barrera (`clase=Generador
causa=generador:battle`; en la de las 19:22 se ve ademas la segunda linea, `clase=Estado causa=estado:battle`: la
huella de estado lleva `battle`), atribuida a J2 y reparada sola (ronda 2,
recargan los dos, reanudan en el mismo seq 3); ni falsos positivos ni negativos; la porteria se trago 8 de 8
intentos del que no tenia el turno; victoria en los dos; los 3 + 4 procesos de juego de cada pasada terminaron con
WM_CLOSE; huella real intacta. La reparacion (de cantar la desincronizacion a las barreras de alineacion iguales)
tarda lo que una carga de campana: 22,5 a 27,4 s en las siete medidas (seis pasadas; la de las 19:02 tuvo dos). Las latencias de las tres pasadas buenas son
casi identicas porque la maquina estaba descargada (compromiso 70-88 %, ninguna otra instancia viva); la pasada de
las 19:22, con la instancia A viva (tres juegos a la vez), dio medianas de 128 ms al commit y 561 ms a aplicada.
`[SIN MEDIR]` dos maquinas (aqui todo es 127.0.0.1: la red no pone nada).

### 14.5 HALLAZGOS del juego en E3b `[MEDIDO]`

1. **Recargar a mitad de una ronda puede devolver el turno a un heroe que YA habia actuado.** Pasada de las 18:51
   (`ejecuciones\20261005-185112-derivar`, `ana\puntos\punto-0004..0006.txt`): orden de la ronda H7, H2, M21, H1, H8,
   M22; H7 mato a M21 (sin cadaver), H2 paso, H1 uso `bulwark_of_faith` y el juego pidio la orden de **H8** (memoria:
   indice 4). En ese punto el disco decia `raid/battle/currentturn = 1` (el mismo valor que en el punto anterior,
   cuando le tocaba a H1) aunque el juego SI habia guardado despues del turno de H1 (`battle/seed` y los buffs de H1
   nuevos, `performing_turn` de H1 = 1). Los dos juegos recargaron ESA partida (ronda de reparacion) y los dos
   aparecieron en el turno de **H1** (memoria: indice 2 sobre un vector ya sin el monstruo muerto), con su buff
   puesto y su uso gastado. Consecuencias: (a) NO es una desincronizacion: todos recargan lo mismo y aparecen en
   el mismo sitio (barrera de alineacion igual), y el Guardian concede el turno segun esa barrera; (b) el combate
   «rebobina» un turno (H1 actuo dos veces); (c) con `--reparacion difieren` el Guardian seguiria en H8 y el
   reparado en H1: no convergeria nunca (E-8); (d) `currentturn` del disco no sirve como fuente de «a quien le
   toca» (E-1). `[SIN MEDIR]` la regla exacta (una sola muestra: un monstruo muerto antes en la ronda).
2. **El generador de presentacion AVANZA con el reloj** con el juego parado esperando una orden: 2112876142 a los
   pocos segundos de llegar al turno y 573802814 cinco minutos despues (misma partida, mismo turno; el juego de
   Ana estuvo ese rato esperando a la guarda de memoria). No rompio nada: cada commit lo sella en todos los juegos
   y dentro de un tramo (2-6 s) los dos juegos lo dejaron IGUAL en todos los puntos medidos. `[SIN MEDIR]` tramos
   largos (afliccion, 17 s) o maquinas de distinto ritmo: si diera falsas diferencias, sacarlo del conjunto
   POSTERIOR de la barrera (no del que se sella).
3. `bulwark_of_faith` sube la antorcha (70 -> 94) y deja dos buffs: la huella de estado lo recoge (cambian
   `raid:torchlight` y `roster:heroes/1/.../buff_group`).
4. Los eventos `SDL_TEXTEDITING` (0x302) que Windows manda al cambiar el foco cuentan como entrada «del jugador»:
   con la porteria por zonas salen como `retenidos` (4 en la prueba de humo, sin que nadie pulsara nada). Inocuos.
5. **El juego a veces NO atiende la tecla de una ranura encendida.** Pasada de las 19:22
   (`ejecuciones\20261005-192206-derivar\salida-Beto.txt`): en el turno 4 (H8, vestal en el rango 3) la tecla `2`
   (`divine_grace`) y en el turno 6 (H7, medico en el rango 2) la `3` (`incision`) PASARON la porteria (`pasados`
   +2 cada vez) y la memoria siguio en `estado=29 habilidad=-`; la tecla siguiente (`1`, `4`) entro a la primera.
   Con la MISMA formacion (cruzado 1, medico 2, vestal 3, bandolero 4: el combate de la sala de encima empieza con
   el grupo descolocado) esas dos habilidades entraron sin problema a las 19:02 y en las tres pasadas buenas. El
   agente no apunto ninguna perdida de foco en ese proceso. El laboratorio lo habia visto sin agente (`combate.py`
   `_elegir`). Frecuencia medida: 2 teclas en 1 pasada de 6 con dos juegos (unas 40 elecciones). Causa `[SIN MEDIR]`
   (no es la carga de la maquina sin mas: a las 19:02 tambien habia tres juegos vivos y no paso). Consecuencia: el
   sistema NO se rompe (la porteria
   retiene el clic, `Interpretar` dice «no habia ninguna habilidad elegida», no se manda nada y el jugador vuelve a
   decidir); solo falla quien pulse a ciegas. El «jugador» del guion ya mira y repite.
6. **La formacion de ese combate**: `actores` da H1 rango 1, H7 rango 2, H8 rango 3, H2 rango 4 (la instantanea
   `ruinas-entrada` los tiene 1, 2, 7, 8). Por eso Dismas (H2) solo puede `pistol_shot` y la politica del guion lo
   hace pasar una vez. Igual en todas las pasadas (misma semilla, mismos pasos hasta la sala).

### 14.6 Los dos defectos MEDIOS de la verificacion de H2, tratados en la reanudacion de E3b

**1. «Juego huerfano» — ARREGLADO `[MEDIDO]`.** Era: si al demonio de un invitado le llegaba `salir` durante los ~5 s
en que relanza su juego para un trasplante, terminaba con `EVT FIN codigo=0` SIN `EVT JUEGO_CERRADO` y el
`Darkest.exe` nuevo se quedaba vivo (`Programa.cs` miraba `juego.Controlado`, que en ese hueco es null). Ahora:
`JuegoReal.CerrarAsync` pasa SIEMPRE por la cola de trabajo (un solo hilo): espera a lo que este en marcha y cierra
lo que haya al llegarle el turno; marca `_apagando`, con lo que el `CargarPerfilAsync` en marcha deja el juego recien
lanzado en el menu (no entra en la campana) y uno posterior no relanza; `Programa.cs` pide el cierre siempre que haya
adaptador y escribe `EVT JUEGO_CERRADO` solo si habia juego que cerrar (`JuegoReal.HuboQueCerrar`). Sigue siendo
WM_CLOSE y esperar; nunca se mata. Prueba con el juego de pega:
`JuegoRealAdaptadorPruebas.Si_el_demonio_se_apaga_mientras_RELANZA_el_juego_el_recien_lanzado_se_cierra_y_no_queda_huerfano`.
Con el juego REAL (20:08, el guion del verificador): `romper.py huerfano` -> `RESULTADO: sin fallos`; el demonio de
Beto tarda 4,8 s en terminar tras el `salir`, dice `EVT JUEGO_CERRADO ok=si` y a los 10 s no queda ningun
`Darkest.exe` de Q. `[SIN MEDIR]` el mismo hueco en el ANFITRION durante una ronda de sincronizacion (mismo codigo).

**2. «Contadores de guid desfasados tras el trasplante» — ACOTADO, no «arreglado» en el juego.** Que es: cada CARGA
de una partida en incursion sube `persist.roster.json:nextGuid` en 2 y `buff_group_next_guid` de cada heroe en 2-3;
quien ha cargado una vez mas va por delante y daria OTRO guid a lo que nazca despues. Lo que hay:
- La HUELLA DE ESTADO los deja FUERA (esquema 1, sin cambios; razon en la seccion 6): dos juegos sanos con una carga
  de diferencia NO dan una falsa desincronizacion. Es la normalizacion pedida.
- Lo que los IGUALA es D-1: en cada ronda de sincronizacion (la de apertura incluida) TODOS cargan los mismos bytes.
  `[MEDIDO]` en las tres pasadas buenas, leyendo los contadores de cada traza de punto (`## CONTADORES DE GUID`):
  ANTES de la ronda 1 el invitado recien trasplantado va una carga por delante (punto 1 de cada juego en
  `20261005-200030-derivar`: `nextGuid` 20 en Ana y 22 en Beto; `buff_group_next_guid` 54 / 10 / 9 / 9 frente a
  56 / 13 / 12 / 12: el defecto tal cual lo midio V2); DESDE la ronda 1, iguales en 9 de 9 puntos vistos por los dos
  juegos en cada pasada, tambien a traves de la ronda de reparacion (al acabar el combate, 24 y 60 / 24 / 15 / 15 en
  los dos). El conductor lo imprime (`CONTADORES DE GUID ... iguales en N de M puntos`) y lo lleva a `NUMEROS`
  (`contadores_guid_iguales=9/9`); es una MEDIDA, no hace fallar la pasada.
- `[SIN MEDIR]` lo que de verdad cierra el defecto: un actor que NAZCA despues de la ronda (un combate nuevo, un
  refuerzo, un invocado) con el MISMO guid en los dos juegos. En `e2e_h3` los dos esqueletos ya venian en la
  partida. Con los contadores iguales en todos los puntos es lo esperable; se medira en H4' (andar hasta otro
  combate), que es donde aparece.
- Sigue ABIERTO fuera de la expedicion: el trasplante suelto de H2 (sin ronda) deja al invitado una carga por
  delante, y `--reparacion difieren` tambien (otra razon mas contra esa politica: E-8). Si hiciera falta, la salida
  barata es la que ya se usa: que recarguen todos. No se ha intentado escribir el contador en memoria.

### 14.7 Lo que queda SIN HACER de E3b, y lo que funciona (para V3 y para quien siga)

**Tipos de orden de combate, en cooperativo (dos juegos reales):**

| Orden | Capturar al dueno | Aplicar en todos | Medido |
|---|---|---|---|
| Habilidad sobre UN MONSTRUO | si | si | 6 pasadas (`disorienting_blast`, `incision`, `pistol_shot`, `judgement`) |
| Habilidad sobre UN ALIADO (cura) | si | si | 4 pasadas (`divine_grace` de H8 sobre H1) |
| Habilidad sobre UNO MISMO | si | si | 6 pasadas (`bulwark_of_faith`) |
| Habilidad EN AREA (se pulsa uno de los marcados) | si | si | 6 pasadas (`zealous_accusation`) |
| PASAR (X del estandarte) | si | si | 6 pasadas |
| MOVER (tecla `5` / icono + companero) | NO: la porteria anula la tecla y el icono | NO (`Aplicada` false con el porque) | — |
| OBJETO (clic derecho en el inventario) | NO: el clic derecho se anula siempre | NO | — |
| RETIRADA (pergamino) | NO: fuera de la lista blanca | NO | — |
| Hoja de personaje (clic derecho), `esc`, `tab`, rueda | NO: se anulan en expedicion (no son ordenes, pero el jugador las pierde) | — | — |
| Botin tras la victoria, y todo lo de fuera de combate | sin ordenar: el combate acaba en `FinDeCombate` y la expedicion se cierra a mano | — | la prueba acaba en la victoria |

**Sin hacer o a medias:**
- `AlCambiarPausa` (n.º 15 de la seccion 9): no se dispara nunca; un juego colgado, con una asercion o cargando
  fuera de un trasplante se nota solo porque su barrera no llega (plazo de barrera -> reparacion).
- Reposo en el PUEBLO: fuera de una incursion no se anuncian puntos (no hay expedicion fuera de la mazmorra).
- El raton DE VERDAD: todo lo medido es con eventos metidos por hilo remoto a `SDL_PushEvent` (para el juego y para
  el agente son ajenos, como un raton, pero no son el raton del dueno): X-10 sigue pendiente.
- Solo UN combate, corto (dos esqueletos, 8-9 acciones, 2 rondas), siempre el mismo: sin muertes de heroe, sin
  aturdidos, sin refuerzos ni invocados, sin afliccion / virtud (17 s parado: riesgo del generador de presentacion,
  14.5 n.º 2), sin monstruos de dos huecos, sin sorpresa de los monstruos.
- El fallo provocado medido es `derivar` (basura en `battle`). `-Fallo tragar` (una aplicacion tragada en Q) esta
  escrito en el demonio y en el guion y `[SIN MEDIR]`; la clase `NoAplicada` SI se vio una vez sin querer (19:02).
- El reintento de la eleccion del «jugador» del guion (tecla, tecla, icono): escrito, `[SIN MEDIR]` (no hizo falta en
  las tres pasadas buenas).
- `e2e_h2.ps1` sin repetir con los binarios de esta noche. `Programa.cs` y `JuegoReal.CerrarAsync` han cambiado; lo
  que si se ha ejercitado de H2 con ellos: 3 trasplantes en combate (`e2e_h3`) y el escenario `huerfano`.
- El «rebobinado» de 14.5 n.º 1 (recargar a mitad de ronda puede devolver el turno a un heroe que ya actuo): visto
  una vez (18:51); en las cinco pasadas siguientes la reparacion cayo siempre en H8, el que tocaba. Sin regla.
- Dos maquinas, mods, mas de dos jugadores, la App: fuera de E3b.

**Riesgos que V3 deberia apretar:** (1) la calma de 300 ms antes de anunciar un punto (E-3) esta medida en una
maquina descargada y en una con tres juegos; con disco lento podria leerse una partida a medio escribir (se
reintenta 3 veces y, si no, `PUNTO_A_MEDIAS` y la barrera lo canta: falso positivo, no corrupcion); (2) la reparacion
cierra y relanza TODOS los juegos (22-27 s): tres reparaciones por mision y pasa a modo degradado (cortacircuitos);
(3) la porteria por zonas depende de 1280x720, camara sin giro e interfaz sin mods que muevan el estandarte; (4) el
turno concedido no tiene plazo: un jugador que no decide para a todos.
