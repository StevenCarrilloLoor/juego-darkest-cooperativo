# La ventana del lanzador con el aspecto del lienzo aprobado

**Qué es:** cómo está hecha la ventana de «Cooperativo Darkest Dungeon.exe» (el lanzador de un clic) desde el 28-nov-2026, qué
enseña en cada estado y por qué, y cómo se comprueba. **Cuándo leerlo:** antes de tocar `src\DDCoop.Lanzador\Ventana.cs`,
`Controles.cs`, `Lienzo.cs` o `VistaDePasos.cs`, o un texto que el lanzador dice (`Trabajo.cs`).
**Estado:** VIVO — comprobado el 29-nov-2026 con `probar-lanzador.ps1` y el arnés (abajo), y corregido ese mismo día con lo que
encontró el revisor en contexto limpio en sus rondas 1, 2, 3 y 4 (secciones «Corrección del 29-nov-2026», «Ronda 3 del 29-nov-2026»,
«Ronda 4 del 29-nov-2026» y «Tras la ronda 4»).
**Fuente de verdad:** el código de `src\DDCoop.Lanzador\` y lo que deja `herramientas\lanzador\Arnes\correr-arnes.ps1`.
**Sirve para:** cambiar la ventana sin romper el contrato con las pruebas ni inventar datos.

## Lo esencial

- El aspecto lo manda el lienzo que aprobó el dueño el 28-nov-2026 («Dale con todo»): seis estados de 640 x 460 (primera vez,
  listo, fallo, OneDrive, falta el programa de Microsoft, falta el juego). Commits `a5fc424` (ventana) y `9ae0509` (pruebas y arnés);
  corrección tras el revisor en contexto limpio (29-nov-2026): `f6e3866` (ventana) y `44f8ed9` (pruebas); ronda 3 (29-nov-2026):
  `ab7f0fa` (restaurar con otro alto), `741f9f7` (el estado de cada paso lo dice el trabajo) y `d38d8e3`; ronda 4 (29-nov-2026):
  `8f29d0b` (cerrar «Ver detalles» devuelve el cuerpo), `06a6142` (el Listo dice cuál no se pudo comprobar y por qué), `cdf2cb6`
  (los arranques siguientes no dan por comprobado lo que no se comprobó), `dc372b2` (ningún ✓ sin su «comprobado»), `61d08f0` (al
  crecer, entera en el área de trabajo) y el commit de este documento.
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
| `src\DDCoop.Lanzador\VistaDePasos.cs` | Lógica pura (la compila también el probador): pasos de la tarjeta, aspecto de cada estado, papel de cada párrafo. Aquí viven `enum Tono`, `EstadoDelPaso` y (29-nov-2026) `ResultadoDelPaso`, la línea `# resultado` (`Anotacion`, `LeerResultado`), el estado de cada paso con lo que dijo el trabajo (`Filas` con resultados; ronda 4: ningún ✓ sin su `comprobado`), el resumen del Listo (`Resumen`, `MarcaDelResumen`) y, ronda 4, lo que el Listo enseña debajo (`PorQueDelListo`), las palabras de cada estado (`Llano`), cuántas líneas se ven de un paso (`LineasVisibles`) y (ronda 4) `Colocacion.AlCambiarDeAlto` (dónde queda la ventana al crecer o encoger). |
| `src\DDCoop.Lanzador\Trabajo.cs` | Cambios para la ventana: `Tono.Aviso` en los estados en que falta algo de la persona, `internal const int Pasos = 5` y (29-nov-2026) `Acabar(paso, resultado)` al final de cada paso (y `Fallo` del paso en curso si salta una excepción), más una línea NUEVA al acabar el paso 4 sin su `.sha256`. Ronda 4: la marca `instalado.txt` deja constancia de si se comprobó la huella (`huella de referencia=`; se escribe aparte y se renombra) y, con un paquete ya preparado, `HuellaDeLoPreparado` decide el resultado del paso 4 (comprobado solo si consta o si su `.sha256` cuadra ahora). Ninguna línea que ya existía cambia de texto. |
| `src\DDCoop.Lanzador\Logica.cs` | [ronda 4] `HuellaInstalada`: lo que dice un `instalado.txt` de la huella de lo instalado y si se comprobó al instalar (con sus pruebas en `PruebasDeLogica.cs` y los mutantes M15 y M16 de `probar-lanzador.ps1`). |
| `herramientas\lanzador\compilar-lanzador.ps1` | Mete `recursos\logo.ico` también como recurso `DDCoop.Lanzador.logo.ico` (la ventana lo dibuja a 16, 48 y 96 px). |
| `herramientas\lanzador\Probador\PruebasDeLaVentana.cs` | Comprobaciones de `VistaDePasos.cs` y (29-nov-2026) de la propia comprobación de `LoQueSeVe.cs` (corren con `probador logica`). |
| `herramientas\lanzador\Probador\LoQueSeVe.cs` | [29-nov-2026] Lo que se ve sin «Ver detalles» = lo que dice el registro. Reescribe A PROPÓSITO la regla de la tarjeta (sin llamar a `VistaDePasos`). Lo usan el e2e (`CompararLoQueSeVe`, y en (b) a mitad de instalar) y el arnés (`SeVe`). Lo compilan `probar-lanzador.ps1`, `Arnes\mutantes-vista.ps1` y `Arnes\correr-arnes.ps1`. Ronda 3: `Resultados`, `ResumenEsperado` y `ProblemaDeLosPasos` (el estado de cada paso, leído en el nombre accesible de la tarjeta, = su `# resultado`; el resumen del Listo, el que sale del registro), con las palabras escritas otra vez a propósito. Ronda 4: `PorQueEsperado` y `ProblemaDelPorQue` (en Listo se ve, entera, la línea de cada paso que no se pudo comprobar) y `ProblemaDeLosPasos` más estricta (ningún ✓ ni «Los N pasos están bien» sin su `comprobado`). |
| `herramientas\lanzador\Probador\Probador.cs` | El e2e. Ronda 3: `CompararLosPasos` en cada caso que lee la ventana (MSAA desde fuera: `Nativo2.NombreAccesible`), `ComprobarResultados` (los `# resultado` de cada caso) y dos casos nuevos: (f4) Steam que no dice si el juego está entero y (d2) un paquete sin su `.sha256`. Ronda 4: (d3) el segundo arranque con ese paquete, (n2) sin ningún zip junto al lanzador, (d4) con su `.sha256` puesto después, (d5) una instalación de una entrega anterior con el `.sha256` y (d6) sin él (`SegundoArranque`); en (b) la constancia de la huella en `instalado.txt` y en (c) el caso feliz con los cinco comprobados. |
| `herramientas\lanzador\Arnes\` | Capturas y comprobaciones de la ventana (sección «Cómo verificar»). Ronda 3: sección 7 (restaurar con otro alto, Win32 frente a Bounds), 8 (lo que no se sabe y lo simulado, iconos píxel a píxel, contraste) y 9 («Ver detalles» con letra grande); `FueraDeSuSitio` en «nada cortado»; 5.º argumento `solo-resultados` (solo la sección 8, para los mutantes). Ronda 4: sección 10 (cerrar «Ver detalles» devuelve el cuerpo; 5.º argumento `solo-volver`), y en la 8 el Listo con cuál no se pudo comprobar (`PorQueEntero`), el segundo arranque (d3) y el último paso sin su `# resultado` (`SinResultadoDelUltimo`). |

## Qué enseña cada estado

`Aspecto` lo decide `VistaDePasos.AspectoDe(terminado, cerrarSola, tono)` con el tono del ÚLTIMO titular.

| Estado del lienzo | Llamadas de `IPantalla` que lo producen (motivo del `# fin`) | Aspecto | Qué se ve |
|---|---|---|---|
| «Main» (primera vez) | `Titular("Preparando el cooperativo (solo la primera vez)…", Normal)`, `Decir` de cada paso, sin `Terminar` | Trabajando | Logo 48 + titular; tarjeta con los pasos empezados; «Ver detalles» y «Paso N de 5». Si se intenta cerrar mientras instala (`Ocupado(true)`): el aviso «(Espera, no la cierres todavía…)» ENTERO en un recuadro de borde oro, encima de la tarjeta, hasta `Ocupado(false)` |
| «Listo» | `Titular("Listo: la App del cooperativo está abierta", Bien)` + `Terminar(0, …, cerrarSola: true)` (`app-abierta`, `app-ya-abierta`, `app-lenta`) | Listo | Logo 96, titular centrado, la última línea del paso 5, el resumen («Los 5 pasos están bien» con ✓ SOLO si el trabajo dijo `comprobado` de los cinco; si no, p. ej. «4 de 5 pasos comprobados; 1 sin poder comprobarlo» con la marca de «no se sabe») y, desde la ronda 4, debajo y ENTERA, la última línea de cada paso que no se pudo comprobar (menos el último; p. ej. «Lo que no he podido comprobar: que el paquete sea el que preparó Steven (…)»), y «Cerrar» |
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
  titular (Normal = «sin confirmar», con el icono de «no se sabe»), **pero nunca con ✓** (ronda 4: con tono Bien y sin su
  `comprobado`, también «sin confirmar»; ningún paso lleva ✓ sin su `# resultado paso=N comprobado`).
  Con un paquete ya preparado (los arranques siguientes: «Ya está preparado…» o, sin el zip junto al lanzador, «uso ese») el paso 4
  es `comprobado` solo si su `instalado.txt` dice que la huella se comprobó al instalar (`huella de referencia=<la misma huella que
  sha256=>`) o si su `.sha256` está ahora junto al lanzador y cuadra con lo instalado (entonces dice «Huella del paquete comprobada:
  …», la línea de siempre); si no, `no-se-sabe` y la línea «Lo que no he podido comprobar: …» (ronda 4). Nombre y última línea van en UNA línea con «…» (así la tarjeta no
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
| [ronda 4] Al crecer o encoger, la ventana cambia por igual arriba y abajo y se queda ENTERA dentro del área de trabajo de su pantalla; si no cabe entera, el pie (los botones) a la vista (`Colocacion.AlCambiarDeAlto`). Con `--fuera-de-pantalla` no se mueve | Leve 7 de la ronda 3 del revisor: subía la mitad de lo que crecía sin mirar el borde de abajo; arrastrada hacia abajo, el pie quedaba bajo el área de trabajo. Función pura probada sin enseñar la ventana (casos y propiedades en 912 casos). Fuera de la pantalla se queda en -32000: meterla en la pantalla la enseñaría en el escritorio y rompería las pruebas. |
| «Ver detalles»: el marco ocupa lo que queda bajo la cabecera si son al menos 120 px x zoom o tres líneas de la lista; si no, todo el alto que se ve del cuerpo, y al abrirlo se pone a la vista (`Ventana.MaquetarCuerpo` y `CambiarVista`). Al cerrarlo (con el enlace, o porque llega la indicación o se termina), el cuerpo vuelve a donde estaba al abrirlo (ronda 4) | Leve 3 de la ronda 2 del revisor: con letra enorme (zoom 4,5) el mínimo de 120 px x zoom sacaba el marco por abajo y había que desplazar el cuerpo Y la lista. Ahora solo se desplaza la lista (MEDIDO a zoom 1 a 4,5: arnés, sección 9). La rama «todo el alto que se ve» SÍ se recorre: la midió el revisor de la ronda 3 (su caso C: OneDrive, FaltaJuego y juego-a-medias a zoom 4,5, marco entero a la vista). Leve 1 de la ronda 3 del revisor: al cerrar, el cuerpo se quedaba desplazado (461 px en OneDrive a zoom 4,5: el titular fuera de la vista); arnés, sección 10. |
| [ronda 4] En Listo, debajo del resumen, la última línea (entera, del registro) de cada paso que no se pudo comprobar; la frase del resumen no cambia | Leve 2 de la ronda 3 del revisor: «4 de 5 pasos comprobados; 1 sin poder comprobarlo» no decía cuál ni por qué. La frase se deja como estaba porque dos comprobaciones existentes la exigen tal cual (`Probador.cs` (d2) y la sección 8 del arnés) y no se editan; lo nuevo son líneas del trabajo tal cual, sin texto propio de la ventana. El Listo se cierra solo en 1,5 s: plazo del dueño, no se toca. |
| [ronda 4] La marca `instalado.txt` deja constancia de si la huella se comprobó (`huella de referencia=<huella>` o `=no había`), escrita aparte y renombrada; con un paquete ya preparado, el paso 4 es `comprobado` solo si consta o si su `.sha256` cuadra AHORA con lo instalado | Leve 3 de la ronda 3 del revisor: el segundo arranque con un paquete instalado sin su `.sha256` decía «Los 5 pasos están bien». Una instalación de una entrega anterior (sin la constancia) se trata igual: comprobada solo si su `.sha256` cuadra ahora; si no, «no se sabe». El camino «Ya está preparado» solo lee (no reescribe la marca). Los pasos 1, 2, 3 y 5 se miden en cada arranque. |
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
   → `[1] pruebas de logica: 124 comprobaciones, 0 fallos` (82 hasta la ronda 3; 103 tras ella) y `16 de 16 muertos` (14 hasta la
   ronda 4: M15 y M16 son de `instalado.txt`).
3. De extremo a extremo (sin juego; usa la raíz F del laboratorio, que no puede estar viva) — lo mismo sin `-SoloLogica -Mutantes`
   → `[2] e2e: 456 comprobaciones, 0 fallos` (269 hasta el 28-nov; 290 tras la corrección; 345 tras la ronda 3; +111 de la ronda 4:
   (d3), (n2), (d4), (d5), (d6) y lo que se ve en Listo) y `RESULTADO: BIEN`.
   Deja sus registros en `herramientas\lanzador\ejecuciones\<sello>\` y, en `capturas\`, `b-tras-la-X-lanzador.png` (la ventana de
   verdad tras la «✕»), `a2-lanzador.png` (`--comprobar`) y `f4-lanzador.png` (el paso 3 que «no se sabe»). **Los registros de esta
   e2e son los que necesita el arnés** (las sesiones (d2), (f4) y (a2) con sus `# resultado` y, desde la ronda 4, (d3), el segundo
   arranque): con registros de antes de la ronda 3 la sección 8 lo dice y falla; con los de la ronda 3, falla la comprobación que busca (d3).
4. Capturas de la ventana con esos registros — `powershell -NoProfile -ExecutionPolicy Bypass -File herramientas\lanzador\Arnes\correr-arnes.ps1 -Log herramientas\lanzador\ejecuciones\<sello>\prueba_local_DDCoop_lanzador.log -LogRoto herramientas\lanzador\ejecuciones\<sello>\prueba_local-paquete-roto_DDCoop_lanzador.log -Salida <carpeta> [-Lienzo <carpeta>]`
   → `RESULTADO: BIEN (645 comprobaciones, 0 fallos)` (128 hasta el 28-nov; 217 tras la corrección; 456 tras la ronda 3; 614 tras la
   ronda 4; +31 de la sección 10 tras ella: la sesión del Fallo y el caso (d)); un PNG por estado a
   96/120/144/192 ppp, con letra grande (zoom 2,25, 3,375 y 4,5), Contraste alto, foco, detalles, sin animaciones, `restaurada-*.png`,
   `aviso-no-cerrar-*.png`, `detalles-y-*.png` y, desde la ronda 3, `restaurar-<caso>-zoom<z>.png` (sección 7),
   `NoLoSe-trabajando|NoLoSe-listo|NoLoSe-comprobar|Comprobar-<ppp>.png` (sección 8) y `detalles-<Estado>-zoom<z>.png` (sección 9);
   desde la ronda 4, `NoLoSe-segundo-trabajando|NoLoSe-segundo-listo-<ppp>.png` y `SinResultado-listo|SinResultado-informe-<ppp>.png`
   (sección 8) y `volver-de-detalles[-al-terminar|-bajado-al-terminar]-<Estado>-zoom<z>.png` (sección 10).
   Con `-Lienzo`, además `par-<Estado>-<ppp>.png` (lienzo y ventana juntos). Para correr una sola sección, el `arnes.exe` que deja en
   `Arnes\bin` admite un 5.º argumento: `solo-resultados` (sección 8) o `solo-volver` (sección 10).
5. Pares con el lienzo — `python -I herramientas\lanzador\Arnes\lienzo_estatico.py <carpeta project del lienzo> <html> "<frase ✗ del instalador>" "<ruta del registro>"`
   y `powershell -NoProfile -ExecutionPolicy Bypass -File herramientas\lanzador\Arnes\lienzo-a-png.ps1 -Html <html> -Salida <carpeta lienzo>`
   (Edge sin ventana, perfil temporal propio). La carpeta del lienzo (exportada de /design) no está en el repo.
6. Mutantes de `VistaDePasos.cs` y de la ventana — `powershell -NoProfile -ExecutionPolicy Bypass -File herramientas\lanzador\Arnes\mutantes-vista.ps1 -Repo . -Salida <carpeta nueva> -Log <…\prueba_local_DDCoop_lanzador.log> -LogRoto <…\prueba_local-paquete-roto_DDCoop_lanzador.log>`
   → `mutantes de VistaDePasos: 25 de 25 muertos` (12 hasta la ronda 3; 21 tras ella) y `mutantes de la ventana: 11 de 11 muertos`
   (W1 a W11 sobre `Ventana.cs`, `Controles.cs`, `Lienzo.cs` y, W11, `VistaDePasos.cs`, que mata la sección 8 del arnés; sin
   `-Log`/`-LogRoto` no se corren y lo dice). Los registros tienen que ser de una e2e de la ronda 4 (W11 usa la sesión (b)).

## Medido (28 y 29-nov-2026, en el PC del dueño: escala 150 %, texto 100 %)

- MEDIDO (29-nov-2026, 04:03, tras la ronda 4, con el .exe compilado del código que lleva el arreglo de «Tras la ronda 4»; SHA-256
  `7565DF8D8F33654A4BFCEE52FC30FE52CA807322F69A6C7D291BA079D742F7E8`): compilación con 0 avisos y 0 errores; lógica 124 / 0 y 16 de
  16 mutantes de `Logica.cs` muertos; e2e 456 / 0 en `%TEMP%` (ningún proceso vivo, ningún puerto nuevo, F sin vivir, huella real
  `e3886ab2…0b70` con 51 ficheros antes y después; evidencia en `ejecuciones\20261129-040340`); arnés con esos registros y el
  lienzo: 645 / 0; mutantes de la vista 25 de 25 y de la ventana 11 de 11.
- MEDIDO (29-nov-2026, ronda 4, con el .exe compilado del código de `61d08f0`, que es el de este documento): compilación con 0
  avisos y 0 errores; `probar-lanzador.ps1 -SoloLogica -Mutantes`: lógica 124 / 0 y 16 de 16 mutantes de `Logica.cs` muertos;
  `probar-lanzador.ps1` completo: lógica 124 / 0, e2e 456 / 0, ningún proceso vivo, ningún puerto nuevo, F sin vivir, el juego no se
  lanzó, huella real `e3886ab2…0b70` con 51 ficheros antes y después; arnés con esos registros y el lienzo: 614 / 0; mutantes de la
  vista 25 de 25 y de la ventana 11 de 11; `dotnet build src\DDCoop.sln`: 0 avisos y 0 errores. (Las cifras de antes: el 28-nov,
  lógica 82, e2e 269 y arnés 128; tras la ronda 3, 103 / 345 / 456.)
- MEDIDO: `dotnet test` de `DDCoop.App.Pruebas` filtrado a `InstanciaUnicaPruebas` e `InstalacionDesdeElLanzadorPruebas`: 21 pasan,
  0 fallan (no dependen de este cambio: `DDCoop.Lanzador` no está en la solución).
- MEDIDO (arnés del 28-nov, 128 / 0; hoy lo repiten sus secciones 1 a 5): en los seis estados a 96, 120, 144 y 192 ppp y con zoom 2,25 / 3,375 / 4,5, el contrato con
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

## Ronda 4 del 29-nov-2026 (lo que encontró el revisor en su ronda 3)

El revisor dio BIEN (sin graves ni medios) con siete leves. Se arreglaron cinco en el código (uno por commit), éste es el sexto
(el documento) y el quinto (`/design`) es del dueño (abajo). Antes de cada arreglo, la comprobación nueva se corrió contra el código
sin arreglar y FALLÓ (MEDIDO):

- **Cerrar «Ver detalles» (leve 1), `8f29d0b`:** arnés, sección 10, con la ventana de `d38d8e3`: 4 fallos, p. ej. `OneDrive a zoom 4.5:
  … desplazado 0 -> abierto 461 -> cerrado 461; titular a la vista antes=True, despues=False` y `FaltaJuego a zoom 4.5: … cerrado 58`.
  Con el arreglo, 42 / 0.
- **Cuál no se pudo comprobar (leve 2), `06a6142`:** arnés, sección 8, con la ventana de `d38d8e3`: 8 fallos (`NoLoSe-listo` a 96, 144,
  192 ppp y zoom 4,5: «en Listo no se ve, entero, lo que no se pudo comprobar: «Lo que no he podido comprobar: …»»). Con el arreglo,
  130 / 0; la línea, entera en 3 líneas de 440 px a 96 ppp y en 2 de 880 px a 192 ppp.
- **Lo que no se sabe, entre arranques (leve 3), `cdf2cb6`:** e2e con el .exe de `d38d8e3`: 17 fallos, p. ej. `(d3) lo que dice el trabajo
  de cada paso en su registro: … 4=comprobado … (se esperaba … 4=no-se-sabe …)` y `(d3) el Listo tiene que decir «4 de 5 pasos
  comprobados; 1 sin poder comprobarlo» (segun su registro: «Los 5 pasos están bien»)`; lo mismo en (n2) y (d6). Con el arreglo, e2e 456 / 0.
- **Ningún ✓ sin su «comprobado» (leve 4), `dc372b2`:** lógica, 4 fallos (`… 1:Hecho,2:Hecho,3:Hecho,4:Hecho,5:Hecho; «Los 5 pasos
  están bien»` y las dos de `LoQueSeVe`); arnés, sección 8, 4 fallos (`SinResultado-informe … «Hecho,Hecho,Hecho,Simulado,Hecho»`,
  `SinResultado-listo … «Los 5 pasos están bien»`), que las comprobaciones de antes dejaban pasar. Con el arreglo, 0 fallos.
- **Al crecer, entera en el área de trabajo (leve 7), `61d08f0`:** el cálculo de antes, sacado tal cual a `Colocacion.AlCambiarDeAlto`,
  da 5 fallos en la lógica (p. ej. `arrastrada abajo (hasta 1000 de 1040), crece 200: … {100,600 640x500 hasta 1100}`). Con el
  arreglo, 0.

| Defecto (gravedad) | Arreglo | Prueba que lo mata |
|---|---|---|
| Cerrar «Ver detalles» con letra enorme dejaba el cuerpo desplazado (leve 1) | `Ventana.CambiarVista` guarda el desplazamiento al abrirlos; `Actualizar` lo devuelve al cerrarlos con el enlace (si los cierra la indicación o el final, arriba: «Tras la ronda 4») | Arnés, sección 10: OneDrive, FaltaJuego y juego-a-medias a zoom 1, 2,25, 3,375 y 4,5 (antes / abierto / cerrado, titular a la vista; bajado del todo; abiertos mientras trabaja) |
| El Listo no decía cuál ni por qué (leve 2) | Debajo del resumen, la última línea (del registro) de cada paso que no se pudo comprobar (`VistaDePasos.PorQueDelListo`) | Lógica; `LoQueSeVe.PorQueEsperado`/`ProblemaDelPorQue` en la e2e (ventana leída antes de cerrarse sola) y en el arnés (sección 8, entera y sin «…», 96/144/192 ppp y zoom 4,5); V22, W10 |
| El segundo arranque daba por comprobado un paquete sin `.sha256` (leve 3) | Constancia en `instalado.txt`; `Trabajo.HuellaDeLoPreparado` en «Ya está preparado» y «uso ese» | Lógica (`HuellaInstalada`, M15, M16); e2e (b) constancia, (c) feliz, (d3), (n2), (d4), (d5), (d6); arnés (el segundo arranque trabajando y en Listo) |
| El último paso sin resultado tomaba el ✓ del titular, y las comprobaciones lo aceptaban (leve 4, latente) | `VistaDePasos.Filas`: ✓ solo con `comprobado`; `LoQueSeVe` más estricta (abajo) | Lógica; arnés, sección 8 (`SinResultadoDelUltimo`); V23 (lógica) y W11 (arnés) |
| Crecer sacaba el pie del área de trabajo (leve 7) | `Colocacion.AlCambiarDeAlto` al crecer y al encoger | Lógica: seis casos y propiedades en 912; V24 y V25 |
| Cifras de «Medido» viejas y la rama «todo el alto» dada por SUPUESTA (leve 6) | Este documento | — |
| `/design` no pasado (leve 5, proceso) | Decisión del dueño: lo lleva el orquestador | — |

**Comprobaciones existentes tocadas (todas MÁS estrictas; ninguna borrada ni aflojada):** `LoQueSeVe.ProblemaDeLosPasos` — donde
valía «cualquiera» (el último paso, terminado y sin resultado) ya no vale «hecho y comprobado», y «Los N pasos están bien» se rechaza
si el registro no tiene los N `comprobado`; `LoQueSeVe.Esperado` (que usa `ResumenEsperado`) — en Listo, ese último sin resultado
cuenta como «sin poder comprobarlo» (antes daba null y valía cualquier frase). Las frases que ya se exigían tal cual («4 de 5 pasos
comprobados; 1 sin poder comprobarlo» en `Probador.cs` (d2) y en la sección 8 del arnés) no se han cambiado: por eso la frase del
resumen sigue igual y lo nuevo va debajo. Lo demás son comprobaciones nuevas.

## Tras la ronda 4 (lo que encontró el revisor en contexto limpio en su ronda 4; 29-nov-2026)

El revisor dio **BIEN** (sin graves ni medios) con cuatro leves; su informe, con lo que midió y lo que no pudo medir, está en el
scratchpad de la sesión (`verificacion-lanzador-lienzo-ronda5-20261129.md`). Se arregló el único que traía la propia ronda 4; los
otros tres son decisiones del dueño (abajo, en «Lo que falta»).

- **Regresión del arreglo del leve 1 (MEDIDO):** a zoom 4,5, en la sesión real del Fallo, la persona baja el cuerpo mientras instala,
  abre «Ver detalles» y llega el fallo. El final los cierra y `Actualizar` devolvía el cuerpo a donde estaba (542 px): el titular «No se
  ha podido instalar el cooperativo» y su icono, fuera de la vista. Con `d38d8e3` el mismo recorrido acababa en 0. **Arreglo:**
  `Ventana.Indicar` y `Ventana.Terminar`, cuando son ellos los que cierran los detalles, ponen a 0 el desplazamiento guardado (el
  titular a la vista); el enlace sigue devolviendo el cuerpo a donde estaba. **Prueba que lo mata:** arnés, sección 10, caso (d) nuevo
  (`Reproducir(..., bajarAntes: true)`: el cuerpo bajado del todo antes de abrirlos) y la sesión del Fallo añadida a la sección. Con
  la ventana de `7bef23c` (sin el arreglo): 72 comprobaciones y 1 fallo, `Fallo a zoom 4.5: bajado del todo, «Ver detalles» abierto y
  llega el final (que los cierra): desplazado 542, titular a la vista=False`. Con el arreglo: 73 / 0 en la sección y 645 / 0 en el
  arnés entero.
- Sin tocar, como antes de la ronda 4 (el revisor lo midió también con `d38d8e3`): si la persona bajó el cuerpo y llega el final SIN
  haber abierto los detalles, el cuerpo se queda donde lo dejó (542 -> 542 a zoom 4,5): se leen «Lo que falla…», la instrucción y
  los botones, pero el titular queda arriba, fuera de la vista. Subir siempre al terminar sería un cambio de comportamiento que no se
  ha pedido: queda anotado.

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
  que usa el Narrador, pero no se escuchó); restaurar con el botón real de la barra de tareas, Win+D o Win+M (medido con SC_MINIMIZE /
  SC_RESTORE fuera de la pantalla, el mismo WM_SIZE). La rama de «Ver detalles» que ocupa todo el alto que se ve ya no es supuesta: la
  midió el revisor de la ronda 3 (OneDrive, FaltaJuego y juego-a-medias a zoom 4,5) y la recorre la sección 10 del arnés.
- HECHO: la revisión en contexto limpio de la ronda 3 (BIEN, siete leves: sección «Ronda 4») y la de la ronda 4 (BIEN, cuatro leves:
  sección «Tras la ronda 4»). El arreglo de «Tras la ronda 4» (dos líneas y su prueba) no ha pasado por otra revisión en limpio: lo
  respaldan la prueba que fallaba antes y la batería entera de arriba.
- PENDIENTE (decisión del dueño, ronda 4): pasar los iconos nuevos y el Listo por `/design` (leve 5 del revisor; la herramienta lo
  rechaza para el modelo y lo lleva el orquestador). El plazo de 1,5 s con el que el Listo se cierra solo es decisión del dueño: no se
  ha tocado (con un paso sin comprobar, la persona tiene 1,5 s para leer la línea de debajo del resumen; queda en «Ver detalles» si
  abre otra vez el lanzador, y en el registro).
- SUPUESTO (ronda 4): la llamada de la ventana a `Colocacion.AlCambiarDeAlto` con la ventana EN la pantalla (todas las pruebas van con
  `--fuera-de-pantalla`, que no la llama; la función se prueba sola en la lógica). Solo se mueve en vertical: si la persona la sacó de
  lado, crecer no la mete.
- PENDIENTE (ronda 4): en Listo, si el paso que «no se sabe» es el 3 (Steam no dice si el juego está entero), debajo del resumen sale su
  última línea («Bien: instalado en «…» (Steam no dice si está entero: lo comprueba el instalador).»), que lo dice pero empieza por
  «Bien:»; el trabajo no escribe para él una línea «Lo que no he podido comprobar: …» (solo el paso 4). Si el que no se sabe es el 5
  (la App que tarda), su línea ya es la del Listo («Sigue abriéndose…»). Cambiar o añadir esas líneas en `Trabajo.cs` es decisión del
  dueño.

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
| `[FALLO] <Estado> a zoom …: abrir y cerrar «Ver detalles» …: desplazado A -> abierto B -> cerrado C` (C distinto de A) o `… bajado del todo (…), … lo deja ahi (…)` | Al cerrar los detalles el cuerpo no vuelve a donde estaba. | `Ventana.CambiarVista` guarda `_desplazadoAntesDeLosDetalles`; `Actualizar` lo devuelve cuando `_detallesPuestos` pasa a false (después de `Maquetar`). |
| `… en Listo no se ve, entero, lo que no se pudo comprobar: «…»` | El Listo no enseña la última línea de un paso que no se pudo comprobar. | `Ventana.Actualizar` (`_porQueListo` con `VistaDePasos.PorQueDelListo(filas)`) y `MaquetarCuerpo` (rama Listo). |
| `(d3) lo que dice el trabajo de cada paso … 4=comprobado (se esperaba … 4=no-se-sabe …)` (o (n2), (d6)) | «Ya está preparado» / «uso ese» dan el paso 4 por comprobado sin constancia. | `Trabajo.HuellaDeLoPreparado`; `Instalar` escribe `huella de referencia=` en `instalado.txt`. |
| `(d4) lo comprueba ahora: «Huella del paquete comprobada: …»` (o (d5)) | Con el `.sha256` puesto después no se compara con lo instalado. | `Trabajo.HuellaDeLoPreparado` (rama del `.sha256` junto al lanzador) y `Logica.HuellaInstalada`. |
| `… ensena «Los 5 pasos están bien» y su registro no tiene los 5 «comprobado»` o `… (cualquiera menos «hecho y comprobado»)` | Un paso sale con ✓ sin su `# resultado … comprobado` (p. ej. el último, por el tono del titular). | `VistaDePasos.Filas` con resultados (el bucle final: ✓ solo con `comprobado`). |
| `[FALLO] arrastrada abajo …` / `propiedades de la colocacion …` | `Colocacion.AlCambiarDeAlto` deja la ventana fuera del área de trabajo. | Ver la función; la ventana la llama al crecer y al encoger (no con `--fuera-de-pantalla`). |

## Qué NO se toca y por qué

- El contrato `IPantalla` y lo que va al registro: lo comparan las pruebas con la ventana. Si hace falta algo nuevo, se AÑADE (como
  `Resultado` el 29-nov-2026, que solo añade líneas `# resultado …`); nunca se cambia el texto de una línea que ya existe.
- `Ventana.ArrancarTrabajo`, `Ventana.ZoomForzado`, `BotonLienzo.FocoDibujado` y `Paleta.ContrasteAltoForzado` son solo para el
  arnés; no se pueden poner desde la línea de órdenes y solo cambian el pintado (no copian, no instalan, no abren nada).
