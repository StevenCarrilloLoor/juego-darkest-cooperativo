# Probar el combate cooperativo con tu ratón

Vas a jugar tú solo, con tu ratón, un combate corto (cuatro héroes contra dos esqueletos) en **dos ventanas del
juego a la vez**, como si fueras dos jugadores. Es para saber si el cooperativo entiende a una persona y no solo a
los guiones. No toca tu campaña ni tu Steam: son copias de prueba.

## Cómo se lanza

Pon la consola (PowerShell) en la **mitad de abajo** de la pantalla y ejecuta:

```
powershell -NoProfile -ExecutionPolicy Bypass -File "%USERPROFILE%\Desktop\TRABAJOS GENERATIVOS\Juegos\Darkest Dungeon\Cooperativo DD1\herramientas\probar\probar_combate.ps1"
```

## Qué vas a ver

1. **Alrededor de minuto y medio de preparación.** La consola va diciendo los seis pasos. Se abren dos ventanas de
   1280x720 arriba: a la **IZQUIERDA la de Ana** y a la **DERECHA la de Beto**. Se cierran y se vuelven a abrir
   solas un par de veces: es normal. No las toques todavía. Al abrirse se ponen delante un instante y el guion
   devuelve el foco a lo que tenías.
2. La consola dice **«LISTO. A JUGAR»** y, en cada turno, **«Te toca en la ventana IZQUIERDA (Ana): Reynauld
   (cruzado)»** (o DERECHA), con las teclas de ese héroe.
3. Cuando haces algo, la consola lo cuenta: quién hizo qué sobre quién y **«los dos juegos coinciden»**. Los
   enemigos juegan solos, a la vez en las dos ventanas.

Reparto: Ana lleva a **Reynauld (cruzado)** y **Dismas (bandolero)**; Beto, al **médico de la peste** y a la
**vestal**.

## Cómo se juega

- En tu turno, en la ventana que te diga la consola: **tecla 1 a 4** (o clic en el **icono** de la habilidad) y
  después **clic en el objetivo** (enemigo, compañero o tú mismo).
- **Pasar el turno:** la **X** del estandarte.
- **Al cambiar de ventana, el primer clic puede servir solo para activarla** (como en cualquier juego en ventana).
  Si no pasa nada, repítelo. Las teclas van a la ventana en la que hiciste clic por última vez.
- No hagas clic dentro de la consola: se queda en pausa (se quita con Esc).

## Prueba a propósito cosas de persona

- Elegir con el **icono** en vez de con la tecla.
- **Cambiar de habilidad** dos o tres veces antes de confirmar.
- **Clic derecho** sobre un héroe.
- Pulsar teclas y hacer clic **cuando no te toca** (en la otra ventana, o mientras atacan los enemigos).
- **Curar a un compañero** con la vestal (tecla 2 y clic en el compañero).
- Hacer clic en un sitio vacío, mover el ratón mientras se resuelve una acción, ir rápido.

La consola debe decir cada vez qué pasó: «eso no era tu turno: se ignoró», «no pude interpretar ese clic», etc. Si
alguna vez no dice nada, o dice algo que no cuadra con lo que ves, **eso es justo lo que buscamos**: apunta en qué
turno fue.

## Lo que todavía NO funciona

Mover de sitio a un héroe, usar objetos, la retirada, la hoja de personaje (clic derecho), Esc, Tab y la rueda. El
juego las ignora en cooperativo. Tampoco hay botín ni mazmorra después: al ganar, se acaba la prueba.

## Si los dos juegos se desajustan

La consola dice **«se detectó una diferencia: reparando (unos 25 s)»**; las dos ventanas se cierran y se vuelven a
abrir solas y sigues donde estabas. No toques nada mientras tanto. A la tercera en un mismo combate, deja de
reparar.

## Cuánto tarda

Alrededor de minuto y medio de preparación, el combate lo que tú tardes (son unas 8 acciones) y unos 10 segundos
para cerrar. (Tiempos de la prueba automática del mismo montaje; con ratón aún no se ha medido.)

## Si no arranca o un juego se cierra solo

El 5 de octubre a las 20:40 el antivirus (Microsoft Defender) cerró el juego de prueba a mitad de una carga y puso
su ejecutable en cuarentena. Si la consola dice **«falta el ejecutable del juego de prueba»** o **«el juego no
entró en su partida»**, mira en **Seguridad de Windows > Protección antivirus y contra amenazas > Historial de
protección**. El guion no toca el antivirus: eso lo decides tú.

## Cómo cortar

- **Pulsa Intro en la consola** (o Ctrl+C). Cierra los dos juegos con orden y escribe el resumen.
- Mejor no cierres las ventanas del juego con su X; si lo haces, la consola lo nota y cierra lo demás.
- Si cierras la consola entera, los dos juegos se cierran solos igualmente (no hay resumen).

Al acabar sale un **RESUMEN**: acciones jugadas, cuántas se entendieron a la primera, qué se ignoró y por qué, si
los dos juegos hicieron lo mismo y si hubo reparaciones. Todo queda guardado en
`herramientas\probar\sesiones\<fecha>\` para analizarlo después.
