# La ventana del lanzador con el aspecto del lienzo aprobado

**Qué es:** cómo está hecha la ventana de «Cooperativo Darkest Dungeon.exe» (el lanzador de un clic) desde el 28-nov-2026, qué
enseña en cada estado y por qué, y cómo se comprueba. **Cuándo leerlo:** antes de tocar `src\DDCoop.Lanzador\Ventana.cs`,
`Controles.cs`, `Lienzo.cs` o `VistaDePasos.cs`, o un texto que el lanzador dice (`Trabajo.cs`).
**Estado:** VIVO — comprobado el 29-nov-2026 con `probar-lanzador.ps1` y el arnés (abajo), y corregido ese mismo día con lo que
encontró el revisor en contexto limpio en sus rondas 1 y 2 (secciones «Corrección del 29-nov-2026» y «Ronda 3 del 29-nov-2026»).
**Fuente de verdad:** el código de `src\DDCoop.Lanzador\` y lo que deja `herramientas\lanzador\Arnes\correr-arnes.ps1`.
**Sirve para:** cambiar la ventana sin romper el contrato con las pruebas ni inventar datos.

## Lo esencial

- El aspecto lo manda el lienzo que aprobó el dueño el 28-nov-2026 («Dale con todo»): seis estados de 640 x 460 (primera vez,
  listo, fallo, OneDrive, falta el programa de Microsoft, falta el juego). Commits `a5fc424` (ventana) y `9ae0509` (pruebas y arnés);
  corrección tras el revisor en contexto limpio (29-nov-2026): `f6e3866` (ventana) y `44f8ed9` (pruebas); ronda 3 (29-nov-2026):
  `ab7f0fa` (restaurar con otro alto), `741f9f7` (el estado de cada paso lo dice el trabajo) y el commit de este documento.
- **La ventana solo enseña textos que ya van al registro** (`lanzador.log`), tal cual; lo único suyo son los rótulos de los
  controles («Ver detalles», «Cerrar», «Paso N de 5», el resumen del Listo) y los iconos de estado de la tarjeta. Desde el
  29-nov-2026 (ronda 3) **el estado de cada paso lo dice el TRABAJO** (`IPantalla.Resultado`, al registro como
  `# resultado paso=N <clave>`) y la ventana solo lo pinta; antes salía del orden de los pasos y afirmaba más que el registro. Lo
  que el lienzo enseña y la lógica no da, no sale.
- **Contrato con `probar-lanzador.ps1`** (no se rompe): el titular y la indicación son `Label` (clase STATIC) con su texto ENTERO
  en `Text`; los botones son `Button` con su texto; la lista de pasos es el único `TextBox` (EDIT) y lleva cada línea `paso:` + CRLF.
  Desde el 29-nov-2026, además, **lo que se VE sin abrir «Ver detalles»** (la tarjeta, «Paso N de 5», la línea del Listo, el aviso
  de «no la cierres») lleva su texto ENTERO en `Text` (WM_GETTEXT; la tarjeta, cada paso «N. Nombre» y su última línea separados
  por CRLF) y `herramientas\lanzador\Probador\LoQueSeVe.cs` comprueba con el .exe de verdad que todo texto visible sale del registro
  (o es un rótulo) y que se ve lo que tiene que verse. Desde la ronda 3, además, el **nombre accesible de la tarjeta** (lo que lee el
  Narrador; MSAA `accName`) dice de cada paso, uno por línea, `Paso N, <estado>: Nombre. Última` con el mismo estado con que se pinta
  su icono, y `LoQueSeVe.ProblemaDeLosPasos` lo compara desde fuera con los `# resultado` del registro.
- Siempre oscura, como el juego (no sigue el tema claro/oscuro de Windows: decisión del 28-nov-2026). Con Contraste alto de
  Windows, los colores del sistema.

## Piezas

| Fichero | Qué hace |
|---|---|
| `src\DDCoop.Lanzador\Ventana.cs` | `IPantalla` (un método nuevo el 29-nov-2026, `Resultado`, que solo AÑADE una línea `# resultado …` al registro) y la ventana: estado, maquetación, barra de título, teclado, crecer/encoger/desplazar, minimizar y restaurar. |
| `src\DDCoop.Lanzador\Controles.cs` | Las piezas dibujadas: `Titular` y `Indicacion` (Label), `TarjetaDePasos`, `TextoSuelto`, `Emblema`, `BotonLienzo` (Button), `BarraDeTitulo`, `MarcoDelDetalle` (el TextBox), `CuerpoDesplazable`. |
| `src\DDCoop.Lanzador\Lienzo.cs` | `Paleta` (colores con nombre), `Letras` (tamaños del lienzo x zoom), `Texto` (parte las líneas: en espacios y tras `\`, `/`, `-`), `Dibujo` (iconos del lienzo), `Marca` (el logo). |
| `src\DDCoop.Lanzador\VistaDePasos.cs` | Lógica pura (la compila también el probador): pasos de la tarjeta, aspecto de cada estado, papel de cada párrafo. Aquí viven `enum Tono`, `EstadoDelPaso` y (29-nov-2026) `ResultadoDelPaso`, la línea `# resultado` (`Anotacion`, `LeerResultado`), el estado de cada paso con lo que dijo el trabajo (`Filas` con resultados), el resumen del Listo (`Resumen`, `MarcaDelResumen`), las palabras de cada estado (`Llano`) y cuántas líneas se ven de un paso (`LineasVisibles`). |
| `src\DDCoop.Lanzador\Trabajo.cs` | Cambios para la ventana: `Tono.Aviso` en los estados en que falta algo de la persona, `internal const int Pasos = 5` y (29-nov-2026) `Acabar(paso, resultado)` al final de cada paso (y `Fallo` del paso en curso si salta una excepción), más una línea NUEVA al acabar el paso 4 sin su `.sha256`. Ninguna línea que ya existía cambia de texto. |
| `herramientas\lanzador\compilar-lanzador.ps1` | Mete `recursos\logo.ico` también como recurso `DDCoop.Lanzador.logo.ico` (la ventana lo dibuja a 16, 48 y 96 px). |
| `herramientas\lanzador\Probador\PruebasDeLaVentana.cs` | Comprobaciones de `VistaDePasos.cs` y (29-nov-2026) de la propia comprobación de `LoQueSeVe.cs` (corren con `probador logica`). |
| `herramientas\lanzador\Probador\LoQueSeVe.cs` | [29-nov-2026] Lo que se ve sin «Ver detalles» = lo que dice el registro. Reescribe A PROPÓSITO la regla de la tarjeta (sin llamar a `VistaDePasos`). Lo usan el e2e (`CompararLoQueSeVe`, y en (b) a mitad de instalar) y el arnés (`SeVe`). Lo compilan `probar-lanzador.ps1`, `Arnes\mutantes-vista.ps1` y `Arnes\correr-arnes.ps1`. Ronda 3: `Resultados`, `ResumenEsperado` y `ProblemaDeLosPasos` (el estado de cada paso, leído en el nombre accesible de la tarjeta, = su `# resultado`; el resumen del Listo, el que sale del registro), con las palabras escritas otra vez a propósito. |
| `herramientas\lanzador\Probador\Probador.cs` | El e2e. Ronda 3: `CompararLosPasos` en cada caso que lee la ventana (MSAA desde fuera: `Nativo2.NombreAccesible`), `ComprobarResultados` (los `# resultado` de cada caso) y dos casos nuevos: (f4) Steam que no dice si el juego está entero y (d2) un paquete sin su `.sha256`. |
| `herramientas\lanzador\Arnes\` | Capturas y comprobaciones de la ventana (sección «Cómo verificar»). Ronda 3: sección 7 (restaurar con otro alto, Win32 frente a Bounds), 8 (lo que no se sabe y lo simulado, iconos píxel a píxel, contraste) y 9 («Ver detalles» con letra grande); `FueraDeSuSitio` en «nada cortado»; 5.º argumento `solo-resultados` (solo la sección 8, para los mutantes). |

## Qué enseña cada estado

`Aspecto` lo decide `VistaDePasos.AspectoDe(terminado, cerrarSola, tono)` con el tono del ÚLTIMO titular.

| Estado del lienzo | Llamadas de `IPantalla` que lo producen (motivo del `# fin`) | Aspecto | Qué se ve |
|---|---|---|---|
| «Main» (primera vez) | `Titular("Preparando el cooperativo (solo la primera vez)…", Normal)`, `Decir` de cada paso, sin `Terminar` | Trabajando | Logo 48 + titular; tarjeta con los pasos empezados; «Ver detalles» y «Paso N de 5». Si se intenta cerrar mientras instala (`Ocupado(true)`): el aviso «(Espera, no la cierres todavía…)» ENTERO en un recuadro de borde oro, encima de la tarjeta, hasta `Ocupado(false)` |
| «Listo» | `Titular("Listo: la App del cooperativo está abierta", Bien)` + `Terminar(0, …, cerrarSola: true)` (`app-abierta`, `app-ya-abierta`, `app-lenta`) | Listo | Logo 96, titular centrado, la última línea del paso 5, el resumen («Los 5 pasos están bien» con ✓ SOLO si el trabajo dijo `comprobado` de los cinco; si no, p. ej. «4 de 5 pasos comprobados; 1 sin poder comprobarlo» con la marca de «no se sabe») y «Cerrar» |
| «Fallo» | `Titular(…, Mal)` + `Indicar` + (casi siempre) `Boton("Abrir la carpeta del registro", …)` + `Terminar(1, …)` (`instalador codigo=N`, `sin-paquete`, `huella-*`, `ruta-larga`, `zip-danado`, `copia-distinta`, `descompresion-incompleta`, `paquete-incompleto`, `sin-app`, `app-cerrada`, `excepcion`, `uso`) | Fallo | Icono de error + titular rojo; el 1.er párrafo de la indicación en la caja roja, el resto como cuerpo; «Ver detalles», «Cerrar» y la acción |
| «OneDrive» | `Titular("Entra con tu otro usuario de Windows para jugar", Aviso)` + `Indicar` (3 párrafos) + `Boton` (`documentos`) | Aviso | Logo + titular oro; párrafo 1 cuerpo, 2 en recuadro, 3 nota tenue |
| «FaltaPrograma» | `Titular("Falta un programa gratuito de Microsoft", Aviso)` + `Indicar` (1 párrafo) + `Boton` (`runtime`) | Aviso | Logo + titular; el párrafo como cuerpo |
| «FaltaJuego» | `Titular("Falta Darkest Dungeon", Aviso)` + `Indicar` + `Boton` (`juego`; también `juego-a-medias`, `steam` sin botón, `app-anterior-abierta`, `ya-abierto`) | Aviso | Igual que FaltaPrograma |
| (no está en el lienzo) | `Terminar(0, …, false)` con tono Bien o Normal (`comprobado-*`, `ayuda`) | Informe | Como «Main» con la indicación y «Cerrar» |

### De dónde sale cada cosa (y lo que NO sale)

- **Tarjeta de pasos:** cada línea `N. …` sin espacios delante abre un paso si N sube; su última línea con texto es lo que se ve
  debajo. **Estado de cada paso (desde la ronda 3, 29-nov-2026): lo dice el trabajo** con `IPantalla.Resultado(paso, resultado)`,
  que va al registro como `# resultado paso=N <clave>`:

  | Clave (registro) | Cuándo la dice `Trabajo.cs` | Icono (20 x 20 del lienzo) | Palabras (nombre accesible) |
  |---|---|---|---|
  | `comprobado` | El paso se hizo y se comprobó (Documentos en su sitio, runtime 9, juego con StateFlags entero, paquete con su huella e instalado, App con su ventana o ya abierta) | ✓: aro oro apagado y marca oro | «hecho y comprobado» |
  | `no-se-sabe` | Se hizo o se miró pero no se pudo comprobar: Windows no dice dónde está Documentos; Steam no dice si el juego está entero; el paquete sin su `.sha256`; la App que no saca su ventana en 60 s | Aro DISCONTINUO y «?», en el oro #E8A531 | «sin poder comprobarlo» |
  | `simulado` | `--comprobar`: «Lo copiaría…», «Abriría la App», «la pondría delante» | Aro y tres puntos, en el tenue #BFB29C (neutro) | «simulado (modo comprobar)» |
  | `falta` | Falta algo que hace la persona (otro usuario, el programa de Microsoft, Steam o el juego, cerrar la App anterior) | Aro oro y «!» | «falta algo» |
  | `fallo` | Ha fallado (y, si salta una excepción en medio, el paso en curso) | ✕ rojo | «ha fallado» |

  Un paso que ya acabó (empezó otro) y del que el trabajo no dijo nada se pinta como «no se sabe», nunca con ✓
  (`VistaDePasos.Filas` con resultados). El último sin resultado: en curso mientras trabaja; al terminar, por el tono del último
  titular (Normal = «sin confirmar», con el icono de «no se sabe»). Nombre y última línea van en UNA línea con «…» (así la tarjeta no
  cambia de alto mientras se trabaja), **salvo la última línea de un paso que «no se sabe»: entera, partida en las líneas que haga
  falta, nunca con «…»** (`VistaDePasos.LineasVisibles`). Enteros, en «Ver detalles», en el registro y en el `Text` de la tarjeta (lo
  que leen las pruebas). Sin su `.sha256`, al acabar el paso 4 el trabajo dice una línea NUEVA, «Lo que no he podido comprobar: que el
  paquete sea el que preparó Steven (junto a él no estaba su «….sha256»).», que es la que se ve, entera, bajo ese paso.
- **El aviso de «no la cierres»** (29-nov-2026): lo dice la ventana, no el trabajo. Va UNA vez a la lista y al registro (`paso:`,
  como antes; las pruebas lo buscan tal cual) y se ve entero en su recuadro mientras siga instalando; NO va a la tarjeta (que sigue
  con la última línea del trabajo). Cada intento de cerrar vuelve a la vista principal y lo desplaza a la vista.
- **«Paso N de 5»:** N es el número del último paso empezado; 5 es `Trabajo.Pasos` (el lienzo decía «de 4»: la lógica tiene 5 pasos
  numerados, el 5 es abrir la App). Si se añade o quita un paso en `Trabajo.Todo`, se cambia `Pasos`.
- **Barra de avance SIN porcentaje:** el trabajo no sabe cuánto le falta (copiar, descomprimir e instalar no dan avance). Es un
  trozo que cruza la pista (no dice cuánto); con «Mostrar animaciones en Windows» apagado, rayas quietas. Con `--fuera-de-pantalla`
  no se anima. El lienzo dibujaba un 60 %: NO se inventa.
- **NO salen (no los da la lógica y no se inventan):** la etiqueta «PRIMERA VEZ EN ESTE USUARIO» (el titular ya dice «solo la
  primera vez»; además es el «MAYÚSCULAS sobre un bloque» prohibido), el párrafo «Lo dejo listo… Tarda menos de un minuto: no
  cierres esta ventana», la introducción del Fallo («No se ha borrado ni cambiado nada…»), las listas numeradas de FaltaPrograma
  y FaltaJuego, la ruta en negrita y los rótulos cortos de botón («Instalar en Steam»). Sale el texto real de `Trabajo.cs`.
  Para tenerlos habría que cambiar esos textos en `Trabajo.cs`, que van al registro y los miran las pruebas: decisión del dueño.

## Decisiones (con su porqué)

| Decisión | Por qué |
|---|---|
| Sin el marco de Windows, con `WS_SYSMENU` y `WS_MINIMIZEBOX` añadidos | Como el lienzo, y sin perder nada: se arrastra por la barra (WM_NCHITTEST = HTCAPTION), Alt+Espacio abre el menú de la ventana, se minimiza y se restaura (SC_MINIMIZE / SC_RESTORE, MEDIDO en el arnés desde el 29-nov-2026) y sigue en la barra de tareas (sin dueño ni WS_EX_TOOLWINDOW). Aero Snap (acoplarla arrastrándola al borde) NO se ha probado y sin `WS_THICKFRAME` no es de esperar. |
| Minimizada no se maqueta (`Ventana.Maquetar`) y la restauración tampoco (`Ventana.OnResize`) | TRAMPA medida por el revisor el 29-nov-2026: minimizada, WinForms da 0 de ancho; maquetar con eso «crecía» la ventana a 0 x algo y Windows lo guardaba como tamaño al restaurar (volvía de 2 px de ancho, sin forma de verla). Y TRAMPA de su ronda 2: si mientras estaba minimizada cambió lo que necesita de alto, maquetar DENTRO de la restauración (el WM_SIZE de SC_RESTORE) cambiaba ahí el tamaño de la ventana y las ventanas hijas de verdad (Win32) se quedaban donde estaban aunque WinForms guardara los Bounds nuevos (se cortaba la tarjeta o la explicación, o los botones quedaban fuera; MEDIDO con GetWindowRect). Ahora `OnResize` recuerda que estuvo minimizada y, al volver, aplaza la maquetación a un mensaje propio (`BeginInvoke`) que corre cuando la restauración ya acabó. |
| Al terminar, y al llegar una indicación, vuelve a la vista principal aunque «Ver detalles» estuviera abierto | Lo que tiene que hacer la persona (la caja roja, la indicación, el botón) a la vista; antes, con los detalles abiertos, el fallo acababa sin explicación visible. Los detalles se pueden volver a abrir. |
| Contraste alto: pista de la barra = fondo con borde; trozo = resaltado del sistema (`Primario` = Highlight) | Antes los dos eran WindowText: una barra llena y quieta, como «terminado». Sin Contraste alto no cambia nada. |
| Alt+F4 explícito en `ProcessCmdKey` | TRAMPA medida el 29-nov-2026: sin marco, Windows no convertía Alt+F4 en cierre (un `Form` con marco sí, con la misma simulación). Pasa por `OnFormClosing`: mientras instala, no cierra y lo dice. |
| «Cerrar» no se ve mientras trabaja; sí en todos los finales (también en Listo) | Como el lienzo mientras trabaja (antes estaba apagado: Esc tampoco cerraba). En Listo no estaba en el lienzo, pero la ventana se cierra sola en 1,5 s y `probar-lanzador` exige «Cerrar» visible al leerla; además deja cerrarla ya. |
| «Ver detalles» también en los finales con pasos | La ventana de antes enseñaba siempre la lista entera; el lienzo solo lo tenía en «Main». En Aviso/Fallo el enlace pasa a «Ver la explicación»; en Trabajando/Informe, a «Ver los pasos». |
| Título de la barra = `Text` del formulario («Cooperativo de Darkest Dungeon») | El lienzo ponía «Cooperativo Darkest Dungeon»; las pruebas buscan la ventana por ese título y la barra de tareas enseña ese mismo. Una sola verdad. |
| `Tono.Aviso` nuevo | Distingue «falta algo de la persona» (oro, logo) de «ha fallado» (rojo, aspa), como el lienzo. El tono no va al registro. |
| Titular a 26 px; si no cabe en una línea, a 24 | Como el titular largo de «OneDrive» del lienzo (24 px, dos líneas). |
| Zoom = escala de Windows x «Hacer el texto más grande» (`HKCU\Software\Microsoft\Accessibility\TextScaleFactor`, o la letra de los mensajes de Windows si es mayor; 1 a 2,25) | Todo escala igual (letras, márgenes, iconos), así la maquetación es la del lienzo a cualquier tamaño. El proceso declara que entiende la escala (`Programa.cs`). |
| Tamaño: 640 x 460 x zoom (máx. 92 % de la pantalla); crece si no cabe; al terminar encoge hasta lo que necesita (nunca menos de la base); si aun así no cabe, el cuerpo se desplaza (rueda, y Tab + flechas / Av Pág / Re Pág / Inicio / Fin) | Que no se corte nada. Mientras trabaja no encoge para que no dé saltos. Hasta la ronda 3 esto fallaba al restaurar la ventana con otro alto (fila de arriba); desde `ab7f0fa`, el arnés lo comprueba con la posición REAL de cada hija (`FueraDeSuSitio`), no solo con Bounds. |
| «Ver detalles»: el marco ocupa lo que queda bajo la cabecera si son al menos 120 px x zoom o tres líneas de la lista; si no, todo el alto que se ve del cuerpo, y al abrirlo se pone a la vista (`Ventana.MaquetarCuerpo` y `CambiarVista`) | Leve 3 de la ronda 2 del revisor: con letra enorme (zoom 4,5) el mínimo de 120 px x zoom sacaba el marco por abajo y había que desplazar el cuerpo Y la lista. Ahora solo se desplaza la lista (MEDIDO a zoom 1 a 4,5: arnés, sección 9). La rama «todo el alto que se ve» no la recorre ningún caso medido (haría falta menos de tres líneas bajo la cabecera): SUPUESTO. |
| El estado de cada paso lo dice el trabajo (`IPantalla.Resultado` → `# resultado paso=N <clave>`), no el orden | Leves 5 y 6 de las rondas 1 y 2 del revisor (decisión del dueño sin respuesta: se implementó la recomendada; el dueño corrige después). El ✓ del orden afirmaba más que el registro: el paso 3 con «Steam no dice si está entero», «Lo copiaría…» y «Abriría la App» de `--comprobar`, y «Los 5 pasos están bien» con el paso 4 sin su `.sha256`. Va al registro como línea de anotación para no romper el contrato (todo lo que se ve sale del registro). |
| Iconos nuevos: «no se sabe» = aro discontinuo y «?» en oro; «simulado» = aro y tres puntos en tenue | Con la paleta, el trazo y el tamaño (20 x 20) del lienzo. Distintos del aviso (aro entero y «!») y del hecho (✓) también por la FORMA, para que con Contraste alto (todo WindowText) se sigan distinguiendo. «Sin confirmar» (la App que tarda, sin resultado) usa el de «no se sabe». |
| Logo: el `recursos\logo.ico` del .exe (marcos PNG de 256, 48, 32 y 16); para cada tamaño, el menor marco que llega, reducido con bicúbica | El mismo logo que el icono del .exe. A 16 y 32 px el .ico lleva la marca simplificada (`recursos\hacer-icono.ps1`): por eso la barra no es igual que el SVG del lienzo. |
| Líneas partidas por `Texto.Lineas` (no por DrawText) | DrawText parte las rutas largas por la mitad de una palabra; no respeta el espacio de ancho cero (MEDIDO 29-nov-2026). Medir y pintar usan las mismas líneas. |
| Interlineado del lienzo: 14 px x 1,45 (cuerpo y caja de error), x 1,4 (recuadro), 13 px x 1,4 (nota), 15 px x 1,45 (Listo) | GDI da ~1,33. |
| Foco visible: anillo de oro de 2 px por fuera del botón cuando Windows enseña las marcas de foco (tras usar el teclado) | Como `:focus-visible`. Orden de Tab: Ver detalles, Cerrar, la acción, la «✕» (y el cuerpo, solo si se desplaza). |

## Contraste (WCAG, medido con la fórmula de luminancia relativa)

| Par | Colores | Contraste | Mínimo |
|---|---|---|---|
| Texto principal | #E8DDC8 sobre #120D0B | 14,34:1 | 4,5:1 |
| Cuerpo | #D9CDB6 sobre #120D0B | 12,28:1 | 4,5:1 |
| Tenue (notas, «Paso N de 5») | #BFB29C sobre #120D0B | 9,25:1 | 4,5:1 |
| Título de la barra y «✕» | #BFB29C sobre #0B0807 | 9,57:1 | 4,5:1 |
| Titular y enlace (oro) | #E8A531 sobre #120D0B | 9,06:1 | 4,5:1 |
| Titular de fallo | #E0574A sobre #120D0B | 5,18:1 | 4,5:1 |
| Caja roja | #F0C9C2 sobre #1E0F0D | 12,25:1 | 4,5:1 |
| Recuadro (y el aviso de «no la cierres») | #E8DDC8 sobre #17110E | 13,90:1 | 4,5:1 |
| Borde del aviso de «no la cierres» | #B08A3E sobre #120D0B (fuera) / #17110E (dentro) | 6,02:1 / 5,83:1 | 3:1 |
| Tarjeta: última línea | #BFB29C sobre #17110E | 8,96:1 | 4,5:1 |
| Detalles (monoespaciada) | #CFC3AE sobre #0B0807 | 11,47:1 | 4,5:1 |
| Botón principal (y al pasar) | #120D0B sobre #B08A3E (#C49A4A) | 6,02:1 (7,41:1) | 4,5:1 |
| Botón secundario (y al pasar) | #E8DDC8 sobre #120D0B (#221912) | 14,34:1 (12,84:1) | 4,5:1 |
| «✕» al pasar | #E8DDC8 sobre #2B201A | 11,79:1 | 4,5:1 |
| Borde del botón secundario | #B08A3E sobre #120D0B | 6,02:1 | 3:1 |
| Anillo de foco | #E8A531 sobre #120D0B | 9,06:1 | 3:1 |
| Icono hecho (aro / marca) | #B08A3E / #E8A531 sobre #17110E | 5,83:1 / 8,78:1 | 3:1 |
| Icono de fallo (aro / aspa) | #C8352A / #E0574A sobre #120D0B | 3,67:1 / 5,18:1 | 3:1 |
| Barra de avance | #B08A3E sobre #2B201A | 4,95:1 | 3:1 |
| [ronda 3] Icono «no se sabe» (aro discontinuo y «?») | #E8A531 sobre #17110E | 8,78:1 | 3:1 |
| [ronda 3] Icono «simulado» (aro y puntos) | #BFB29C sobre #17110E | 8,96:1 | 3:1 |
| [ronda 3] Marca «no se sabe» del resumen del Listo | #E8A531 sobre #120D0B | 9,06:1 | 3:1 |
| [ronda 3] Texto del resumen del Listo | #BFB29C sobre #120D0B | 9,25:1 | 4,5:1 |
| [ronda 3] Línea entera de lo que «no se sabe» | #BFB29C sobre #17110E | 8,96:1 | 4,5:1 |

Los cinco de la ronda 3 los calcula el arnés (sección 8) con la fórmula de WCAG sobre `Paleta.DelLienzo()` (MEDIDO).

Los bordes de tarjeta (#4A3826) y la pista de la barra (#2B201A) son decorativos (agrupan; no llevan información). Con Contraste
alto, los colores son los del tema de Windows (Window, WindowText, Highlight, HighlightText, HotTrack).

## Cómo verificar

1. Compilar — `powershell -NoProfile -ExecutionPolicy Bypass -File herramientas\lanzador\compilar-lanzador.ps1 -Destino <carpeta nueva>`
   → debe salir `RESULTADO: BIEN (0 avisos, 0 errores)`.
2. Lógica y mutantes — `powershell -NoProfile -ExecutionPolicy Bypass -File herramientas\lanzador\probar-lanzador.ps1 -SoloLogica -Mutantes -Exe <lanzador.exe> -Zip <paquete.zip con su .sha256> -Laboratorio <Darkest Laboratorio>`
   → `[1] pruebas de logica: 103 comprobaciones, 0 fallos` (82 hasta la ronda 3) y `14 de 14 muertos`.
3. De extremo a extremo (sin juego; usa la raíz F del laboratorio, que no puede estar viva) — lo mismo sin `-SoloLogica -Mutantes`
   → `[2] e2e: 345 comprobaciones, 0 fallos` (269 hasta el 28-nov; 290 tras la corrección; +55 de la ronda 3) y `RESULTADO: BIEN`.
   Deja sus registros en `herramientas\lanzador\ejecuciones\<sello>\` y, en `capturas\`, `b-tras-la-X-lanzador.png` (la ventana de
   verdad tras la «✕»), `a2-lanzador.png` (`--comprobar`) y `f4-lanzador.png` (el paso 3 que «no se sabe»). **Los registros de esta
   e2e son los que necesita el arnés** (las sesiones (d2), (f4) y (a2) con sus `# resultado`): con registros de antes de la ronda 3
   la sección 8 lo dice y falla.
4. Capturas de la ventana con esos registros — `powershell -NoProfile -ExecutionPolicy Bypass -File herramientas\lanzador\Arnes\correr-arnes.ps1 -Log herramientas\lanzador\ejecuciones\<sello>\prueba_local_DDCoop_lanzador.log -LogRoto herramientas\lanzador\ejecuciones\<sello>\prueba_local-paquete-roto_DDCoop_lanzador.log -Salida <carpeta> [-Lienzo <carpeta>]`
   → `RESULTADO: BIEN (456 comprobaciones, 0 fallos)` (128 hasta el 28-nov; 217 tras la corrección); un PNG por estado a
   96/120/144/192 ppp, con letra grande (zoom 2,25, 3,375 y 4,5), Contraste alto, foco, detalles, sin animaciones, `restaurada-*.png`,
   `aviso-no-cerrar-*.png`, `detalles-y-*.png` y, desde la ronda 3, `restaurar-<caso>-zoom<z>.png` (sección 7),
   `NoLoSe-trabajando|NoLoSe-listo|NoLoSe-comprobar|Comprobar-<ppp>.png` (sección 8) y `detalles-<Estado>-zoom<z>.png` (sección 9).
   Con `-Lienzo`, además `par-<Estado>-<ppp>.png` (lienzo y ventana juntos).
5. Pares con el lienzo — `python -I herramientas\lanzador\Arnes\lienzo_estatico.py <carpeta project del lienzo> <html> "<frase ✗ del instalador>" "<ruta del registro>"`
   y `powershell -NoProfile -ExecutionPolicy Bypass -File herramientas\lanzador\Arnes\lienzo-a-png.ps1 -Html <html> -Salida <carpeta lienzo>`
   (Edge sin ventana, perfil temporal propio). La carpeta del lienzo (exportada de /design) no está en el repo.
6. Mutantes de `VistaDePasos.cs` y de la ventana — `powershell -NoProfile -ExecutionPolicy Bypass -File herramientas\lanzador\Arnes\mutantes-vista.ps1 -Repo . -Salida <carpeta nueva> -Log <…\prueba_local_DDCoop_lanzador.log> -LogRoto <…\prueba_local-paquete-roto_DDCoop_lanzador.log>`
   → `mutantes de VistaDePasos: 21 de 21 muertos` (12 hasta la ronda 3) y `mutantes de la ventana: 9 de 9 muertos` (W1 a W9 sobre
   `Ventana.cs`, `Controles.cs` y `Lienzo.cs`, que mata la sección 8 del arnés; sin `-Log`/`-LogRoto` no se corren y lo dice).

## Medido (28 y 29-nov-2026, en el PC del dueño: escala 150 %, texto 100 %)

- MEDIDO: compilación con 0 avisos; `probar-lanzador.ps1` completo con el .exe final: lógica 82 / 0 fallos (antes 53), e2e 269 /
  0 (antes 269), ningún proceso vivo, ningún puerto nuevo, el juego no se lanzó, huella real `e3886ab2…0b70` con 51 ficheros antes
  y después. Mutantes: 14 de 14 (los de siempre) y 12 de 12 (los nuevos de `VistaDePasos.cs`).
- MEDIDO: `dotnet test` de `DDCoop.App.Pruebas` filtrado a `LanzadorPruebas.cs`: 21 pasan, 0 fallan (no dependen de este cambio:
  `DDCoop.Lanzador` no está en la solución).
- MEDIDO (arnés, 128 / 0): en los seis estados a 96, 120, 144 y 192 ppp y con zoom 2,25 / 3,375 / 4,5, el contrato con
  `probar-lanzador` y que nada se corta; Tab = Ver detalles → Cerrar → la acción → «✕»; la «✕» sin texto, nombre accesible
  «Cerrar», papel PushButton; WM_NCHITTEST: la barra HTTRANSPARENT y la ventana HTCAPTION (cuerpo HTCLIENT); estilo con menú de la
  ventana y minimizar; barra de tareas (sin dueño, sin WS_EX_TOOLWINDOW, icono del logo); SC_CLOSE y la «✕» mientras instala no
  cierran y lo dicen; SC_CLOSE, Alt+F4 (a la ventana y al botón), Esc e Intro cierran; Av Pág desplaza el cuerpo.
- MEDIDO: a 96/120/144/192 ppp la primera vez cabe en 640 x 460 x zoom sin crecer **mientras está en el paso 4** (el estado «Main»
  del lienzo); con el paso 5 real, a 144 ppp (150 %, la escala de este PC) la ventana pide 960 x 711 y crece 21 px (corrección de la
  ronda 2 del revisor; MEDIDO en el arnés, sección 7, caso (b)). OneDrive crece 28 a 59 px (96 a 192 ppp) (su texto real es más largo
  que el del lienzo); a 3,375 y 4,5 el cuerpo se desplaza.

## Corrección del 29-nov-2026 (lo que encontró el revisor en contexto limpio)

El revisor dio MAL: un defecto grave, tres medios y cuatro leves. Antes de arreglar nada, las comprobaciones nuevas del arnés se
corrieron contra la ventana sin arreglar: `RESULTADO: MAL (182 comprobaciones, 35 fallos)`, y reprodujeron cada defecto (p. ej.
`minimizar y restaurar (trabajando, zoom 1.5): 960x690 -> minimizada=True (0x896) -> Normal 2x1174`). Con el arreglo, 217 / 0.

| Defecto (gravedad) | Arreglo | Prueba que lo mata |
|---|---|---|
| Minimizar y restaurar la dejaba de 2 px de ancho (grave) | `Ventana.Maquetar` no maqueta minimizada (ni con ancho o alto 0) | Arnés, sección 6: trabajando, con líneas llegadas mientras estaba minimizada y terminada en fallo, a zoom 1 y 1,5: vuelve con su tamaño y nada cortado |
| El aviso de «no la cierres» salía recortado en la tarjeta y la línea siguiente lo borraba; el segundo intento no decía nada (medio) | Recuadro propio con el aviso entero mientras instala; no va a la tarjeta; cada intento vuelve a la vista principal y lo desplaza a la vista; se quita con `Ocupado(false)` | Arnés (zoom 1 y 3,375, cuerpo desplazado) y e2e (b): con el .exe de verdad, tras la «✕» y mientras sigue instalando, un control visible con el aviso entero |
| Con «Ver detalles» abierto, el fallo acababa sin explicación visible (medio) | `Indicar` (con texto) y `Terminar` vuelven a la vista principal | Arnés: Fallo y OneDrive con los detalles abiertos antes del último titular: la indicación se ve, el contrato de `probar-lanzador` se cumple y los detalles se pueden volver a abrir |
| La e2e no comparaba lo que se ve (medio) | Cada control de lo que se ve lleva su texto entero en `Text`; `Probador\LoQueSeVe.cs` | e2e: `(x) lo que se ve sin «Ver detalles» … sale de su registro` en cada caso (y en (b) a mitad de instalar); (b) comprueba que la primera vez tiene los pasos 1 a 5. Arnés: lo mismo en cada estado, zoom y sesión |
| Contraste alto: barra llena y quieta (leve) | Pista = fondo con borde; trozo = Highlight | Arnés: píxeles de la barra en la captura (trozo y pista, al menos un 15 % de cada uno), con y sin Contraste alto |
| «Aero Snap» y «minimiza» sin respaldo (leve) | Quitado «Aero Snap» (no probado); minimizar, ya medido | — |
| «Steam no dice si está entero» recortado en la tarjeta y su paso con ✓ (leve) | Arreglado en la ronda 3 (abajo) | Ronda 3 |
| El ✓ sale del orden y afirma más que el registro (`--comprobar`, paso 4 sin `.sha256`) (leve) | Arreglado en la ronda 3 (abajo) | Ronda 3 |

Nota: la fila del grave («nada cortado» tras minimizar y restaurar) solo valía si el alto no cambiaba mientras estaba minimizada; la
ronda 2 del revisor encontró el caso contrario (abajo).

## Ronda 3 del 29-nov-2026 (lo que encontró el revisor en su ronda 2)

El revisor dio MAL con un defecto medio y cuatro leves. Antes de cada arreglo, la comprobación nueva se corrió contra el código sin
arreglar y FALLÓ (MEDIDO):

- **Restaurar con otro alto (medio), `ab7f0fa`:** arnés, sección 7, con `d788bf1`: `RESULTADO: MAL (233 comprobaciones, 20 fallos)`,
  todos en esa sección y con las cifras del revisor (p. ej. `(a) … 640x460 -> minimizada=True -> Normal 640x524; … CuerpoDesplazable
  Win32 {X=1,Y=33,Width=638,Height=346} y WinForms {X=1,Y=33,Width=638,Height=410}`); los testigos, bien. Con el arreglo, 253 / 0.
- **«Ver detalles» con letra enorme (leve 3), commit de este documento:** arnés, sección 9, antes del arreglo: `Main con «Ver detalles»
  a zoom 4.5: el marco (540 px, de 461 a 1001) cabe entero en lo que se ve del cuerpo (893 px …)` = FALLO (y Fallo igual); después,
  `el marco (432 px, de 461 a 893)` y 456 / 0.
- **El estado de cada paso (leves 5 y 6 de las rondas 1 y 2), `741f9f7`:** con la ventana rota a propósito (sin los resultados del
  trabajo: el ✓ por el orden), la e2e da 3 fallos ((a2), (f4) y (d2): «la tarjeta dice … 3: hecho y comprobado …» y «enseña «Los 5
  pasos están bien» y su registro dice «4 de 5 pasos comprobados; 1 sin poder comprobarlo»»); los 9 mutantes de la ventana y los 9
  nuevos de `VistaDePasos.cs`, muertos.

| Defecto (gravedad) | Arreglo | Prueba que lo mata |
|---|---|---|
| Restaurar con otro alto: las hijas Win32 quedaban donde estaban (medio) | `Ventana.OnResize` no maqueta dentro de la restauración: lo aplaza a un mensaje propio | Arnés, sección 7: los cuatro casos del revisor ((a) intento de cerrar estando minimizada; (b) la sesión real hasta el paso 5; (c) fallo largo; (d) aviso, minimizar y fallo que encoge) a zoom 1 y 1,5, con testigos, y otra vez tras una línea más y acabar: GetWindowRect de cada hija = su Bounds |
| «Nada cortado» solo miraba Bounds (leve 5 de la ronda 2) | `FueraDeSuSitio` dentro de `NadaCortado` | Todas las secciones del arnés que miran «nada cortado» |
| Dato desconocido con ✓ y recortado; `--comprobar` con ✓; «Los 5 pasos están bien» sin la huella (leves 5 y 6) | El trabajo dice el resultado de cada paso; iconos nuevos; resumen con el número real; la línea de «no se sabe» entera | Lógica (`PruebasDeLaVentana.Resultados`), e2e (`CompararLosPasos` por MSAA en cada caso; (f4) y (d2) nuevos), arnés (sección 8: estado, iconos píxel a píxel, línea entera, resumen, contraste) y mutantes V13 a V21 y W1 a W9 |
| «Ver detalles» con dos desplazamientos anidados a zoom 4,5 (leve 3) | El marco nunca se sale de lo que se ve del cuerpo | Arnés, sección 9 (zoom 1 a 4,5, Main y Fallo) |
| Lo que afirmaba este documento y no se cumplía (leve 4): «Al restaurar, `OnResize` maqueta con el tamaño de verdad», «Nada se corta nunca» y «la primera vez cabe … sin crecer» | Corregidas las tres (decisiones y «Medido») | — |

## Lo que falta o no se comprobó

- SUPUESTO: Contraste alto de verdad (el arnés fuerza los colores del sistema sin cambiar el ajuste de Windows: se vieron en claro).
- SUPUESTO: el foco de teclado real y el lector de pantalla (Narrador). El orden de Tab se midió con `GetNextControl` y el anillo se
  pintó a la fuerza (`BotonLienzo.FocoDibujado`), sin quitarle el foco a la persona; Alt+F4, Esc e Intro con el estado del teclado
  del propio hilo (`SetKeyboardState`).
- SUPUESTO: la animación de la barra (el arnés y las pruebas van con `--fuera-de-pantalla`, que no anima).
- SUPUESTO: minimizar con el botón de la barra de tareas, Win+D o Win+M con la ventana EN pantalla (medido con SC_MINIMIZE /
  SC_RESTORE y la ventana fuera de la pantalla: el mismo WM_SIZE). Aero Snap: no probado.
- PENDIENTE: el cambio de escala con la ventana abierta y otro monitor con otra escala (el proceso entiende la escala del sistema,
  no la de cada monitor: Windows la estira, como antes).
- PENDIENTE: que el dueño vea el resultado y una segunda revisión en contexto limpio de esta corrección; la entrega (`entregas\`,
  acceso directo) la monta el orquestador.
- PENDIENTE (decisión del dueño): si quiere los textos del lienzo (listas numeradas, introducción del Fallo, botones cortos), hay que
  cambiarlos en `Trabajo.cs` y en las comprobaciones de texto del probador.
- PENDIENTE (decisión del dueño, ronda 3): el estado de cada paso se implementó con la opción recomendada (el trabajo lo dice; dos
  iconos nuevos; el resumen con el número real; una línea nueva al acabar el paso 4 sin su `.sha256`). El dueño puede cambiar los
  iconos, las palabras o la frase del resumen: están en `Lienzo.cs` (`Dibujo.IconoDePaso`), `VistaDePasos.cs` (`Llano`, `Resumen`) y,
  escritas otra vez a propósito, en `LoQueSeVe.cs` (`Palabras`, `ResumenEsperado`). Se hicieron sin `/design` (la herramienta lo
  rechaza para el modelo); se respetaron la paleta, el trazo y el tamaño del lienzo.
- SUPUESTO (ronda 3): el Narrador de verdad leyendo el nombre accesible de la tarjeta (se leyó por MSAA desde otro proceso, que es lo
  que usa el Narrador, pero no se escuchó); la rama de «Ver detalles» que ocupa todo el alto que se ve (menos de tres líneas bajo la
  cabecera: ningún caso medido la recorre); restaurar con el botón real de la barra de tareas, Win+D o Win+M (medido con SC_MINIMIZE /
  SC_RESTORE fuera de la pantalla, el mismo WM_SIZE).
- PENDIENTE: una revisión en contexto limpio de la ronda 3.

## Si algo falla

| Síntoma (literal) | Causa | Qué hacer |
|---|---|---|
| `[FALLO] (x) la ventana ensena lo que hay que hacer igual que su registro` | La indicación no está ENTERA en un solo control visible, o un STATIC visible enseña otro texto cuando no hay indicación. | Dejar `Indicacion` como `Label` con el texto entero; lo que se saque de los pasos, en controles que no sean STATIC (`TextoSuelto`, `TarjetaDePasos`). |
| `[FALLO] (x) la lista de pasos de la ventana = las N lineas «paso:»…` | El EDIT no existe (handle sin crear porque está oculto) o no lleva cada línea + CRLF. | `Ventana.OnLoad` fuerza el handle de `_detalle.Lista`; `Decir` hace `AppendText(linea + "\r\n")`. |
| `[FALLO] (x) y el boton «Cerrar»` | «Cerrar» oculto en un estado final. | `Actualizar`: `_cerrar.Visible = _terminado`. |
| `RESULTADO: MAL (compila, pero con N avisos)` con CS1690 o CS0649 | Un campo de un `Control` (MarshalByRefObject) leído desde fuera, o un estático que solo asigna el arnés. | Propiedades (`Barra`, `ZoomForzado`, `FocoDibujado`, `ContrasteAltoForzado`). |
| La ventana no se cierra con Alt+F4 | Sin marco, Windows no lo convierte en cierre. | `Ventana.ProcessCmdKey` (Alt+F4 → `Close()`). |
| `[FALLO] (x) lo que se ve sin «Ver detalles» … sale de su registro: ensena «…», que no esta en su registro` | Un control visible enseña un texto que no es del registro ni un rótulo de `LoQueSeVe.cs`. | O el texto sale del registro, o es un rótulo fijo nuevo: entonces se añade a `rotulos` en `LoQueSeVe.cs` con su porqué. |
| `… no se ve la tarjeta de pasos (esperada: …)` | La tarjeta no está visible, o su `Text` no es «N. Nombre» + CRLF + última línea de cada paso. | `TarjetaDePasos.Poner` pone el `Text`; la regla de pasos está escrita dos veces a propósito (`VistaDePasos.Filas` y `LoQueSeVe.Pasos`): si se cambia una, la otra. |
| `[FALLO] minimizar y restaurar (…): … -> Normal 2x…` | Se maquetó con la ventana minimizada (ancho 0). | `Ventana.Maquetar` sale si `WindowState == Minimized` o el tamaño es 0. |
| `[FALLO] (b) tras la X, mientras sigue instalando, el aviso … se ve ENTERO` | El aviso no está en un control visible con su texto entero. | `Ventana.OnFormClosing` pone `_avisoDeCierre.Text` y `_avisoALaVista`; `Actualizar` lo enseña mientras no termine ni se vean los detalles. |
| `[FALLO] restaurar con otro alto, … cada hija donde dice WinForms: NO, … Win32 {…} y WinForms {…}` (o `nada cortado: … Win32 …`) | Se cambió el tamaño de la ventana dentro de la restauración (el WM_SIZE de SC_RESTORE): las hijas Win32 se quedan donde estaban. | Nada que cambie el tamaño en `OnResize` mientras `_maquetarAlVolver`; la maquetación de después de minimizar va por `BeginInvoke`. |
| `[FALLO] (x) el icono de cada paso de la tarjeta (su nombre accesible) … la tarjeta dice de sus pasos «…» y su registro dice «…»` | La ventana pinta un estado que no es el que dijo el trabajo (`# resultado`), o el nombre accesible no es «Paso N, <estado>: …» por línea. | `Ventana.Actualizar` usa `VistaDePasos.Filas(_lineas, _resultados, …)`; `TarjetaDePasos.Poner` usa `VistaDePasos.Llano(f.Estado)`. Palabras nuevas: también en `LoQueSeVe.Palabras`. |
| `… ensena «Los 5 pasos están bien» y su registro dice «4 de 5 pasos comprobados; …»` | El resumen del Listo no sale de los resultados. | `_resumenListo.Text = VistaDePasos.Resumen(filas, …)` con las filas CON resultados. |
| `(x) lo que dice el trabajo de cada paso en su registro: … (se esperaba …)` | `Trabajo.cs` no llamó a `Acabar(paso, …)` en esa salida, o con otro resultado. | Cada salida de cada paso llama a `Acabar` antes del titular final. |
| `[FALLO] el registro trae las sesiones (d2) … (f4) … (a2) … con sus «# resultado»` (arnés) | El arnés se corrió con registros de una e2e de antes de la ronda 3. | Correr antes `probar-lanzador.ps1` completo y pasarle sus registros. |
| `[FALLO] … «Ver detalles» a zoom …: el marco (…) cabe entero en lo que se ve del cuerpo` | El marco de detalles es más alto que lo que queda bajo la cabecera. | `Ventana.MaquetarCuerpo` (rama `_detalle.Visible`) y `CambiarVista`. |

## Qué NO se toca y por qué

- El contrato `IPantalla` y lo que va al registro: lo comparan las pruebas con la ventana. Si hace falta algo nuevo, se AÑADE (como
  `Resultado` el 29-nov-2026, que solo añade líneas `# resultado …`); nunca se cambia el texto de una línea que ya existe.
- `Ventana.ArrancarTrabajo`, `Ventana.ZoomForzado`, `BotonLienzo.FocoDibujado` y `Paleta.ContrasteAltoForzado` son solo para el
  arnés; no se pueden poner desde la línea de órdenes y solo cambian el pintado (no copian, no instalan, no abren nada).
