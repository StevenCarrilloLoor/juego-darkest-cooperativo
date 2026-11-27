# DISENO-APP.md — la App del cooperativo (H5a sin juego, H5c, H5b con el juego REAL y el paquete para amigos)

Escrito PARA una IA. Denso y operativo. La App es la ventana compañera de ARQUITECTURA-v2 3.2 (WinForms) mas la
superposicion fina. **Lo vigente: 0.i (entrega con el logo y los arreglos de la revision del lanzador, 20-oct-2026), 0.h (lanzador de un clic para el PC del amigo, 20-oct-2026), 0.g (arreglos D1-D10 del paquete, 20-oct-2026), 0.f (investigacion de OneDrive), 0.e
(paquete para amigos A5p y los defectos de H5b, 16-oct-2026) y 0.d (H5b)**; 0.c es H5c y 0-10 son H5a (sin juego): donde una
seccion mas nueva contradice a otra, manda la nueva.

## 0.i Entrega para el amigo con el LOGO y los arreglos de la revision del lanzador (2026-10-20, 17:51-19:05)

**Estado: HECHO y probado SIN juego (todo BIEN). CON juego (`e2e_paquete`): SIN ACREDITAR, porque desde las 18:50 el juego del
laboratorio SOLO (sin nada del cooperativo) se queda parado en la carga, con y sin el Project Zomboid de otra sesion (MEDIDO, abajo; causa
sin averiguar): repetirlo cuando el juego vuelva a cargar. SIN DESPLEGAR** (lo hace el orquestador con
`entregas\para-el-amigo-20261020\LEEME-despliegue.txt`). Lo entregado antes NO se ha tocado: `entregas\DDCoop-para-amigos-20261020\` y su
zip (SHA-256 `A84CC753…D437`, 12:21:21, 40 ficheros: comprobado a las 18:23) y `entregas\lanzador-20261020\` (17:32-17:36). Originales de
lo pisado: `respaldos\entrega-logo-20261020\` (19 ficheros con su ruta relativa + `SHA256-de-los-originales.txt`). Nada borrado.

### Que hay (para retomar)

| Pieza | Donde | Que es |
|---|---|---|
| Entrega UNICA | `entregas\para-el-amigo-20261020\` | `Cooperativo Darkest Dungeon.exe` (87.552 bytes, SHA-256 `90F1FFCA…BA43`), `DDCoop-para-amigos-20261020b.zip` (1.163.350 bytes, `3E9A8D8C…CC6E`, 40 ficheros), su `.sha256` (100 bytes, `C8957B2A…4725`) y `LEEME-despliegue.txt` (destino `C:\Users\Public\Documents\Cooperativo Darkest\` + acceso en `C:\Users\Public\Desktop` con `IconLocation` = el .exe). La monta `herramientas\lanzador\montar-entrega.ps1` (abajo). |
| Logo | `recursos\logo.ico` (SIN tocar: SHA-256 `f98f2e6d…6a11`, 14.987 bytes) | `<ApplicationIcon>` en `src\DDCoop.App\DDCoop.App.csproj` y `src\DDCoop.Instalador\DDCoop.Instalador.csproj`; el lanzador ya lo cogia (`/win32icon`). La ventana de la App coge el icono de su .exe (`Program.cs`: `Icon.ExtractAssociatedIcon`; WinForms pone si no el suyo de serie, tambien en la barra de tareas). El demonio NO lleva logo (no lo abre una persona). |
| Una sola App por carpeta de datos (defecto M) | `src\DDCoop.App.Logica\InstanciaUnica.cs`, `src\DDCoop.App\Program.cs` | Cerrojo con nombre `Local\DDCoop.App.<SHA-256 de la ruta de app\datos en mayusculas>`; FICHA en memoria compartida (`….Ficha`: marca «DDCP», version, pid, ventana; sin fichero en disco: se va sola al cerrarse o morir la App); aviso `….Delante` (evento). La segunda App: pone delante a la primera (`AllowSetForegroundWindow` + restaurar + `SetForegroundWindow`, nunca con `--fuera-de-pantalla`), le pide que se vea (la primera lo apunta: «… ha pedido verme …») y sale con **3** SIN tocar nada de los datos (ni el registro). Codigos de la App: 0, 1 (opcion), 3 (ya abierta). |
| El lanzador ve la App abierta | `src\DDCoop.Lanzador\AppAbierta.cs` (nuevo), `Logica.cs` (`ClaveDeLaApp`, `CerrojoDeLaApp`, `FichaDeLaApp`, `AvisoDeLaApp`, `NormalizarCarpeta`), `Trabajo.cs` `AbrirLaApp` | Los MISMOS nombres (contrato fijado con dos rutas y dos claves iguales en `tests\DDCoop.App.Pruebas\LanzadorPruebas.cs` y en `herramientas\lanzador\Probador\PruebasDeLogica.cs`, una con «José»). Si esta abierta: la pone delante, `# fin … motivo=app-ya-abierta cierre=solo`, codigo 0. Si la App que arranca sale con 3, lo mismo. Con la App de una version ANTERIOR abierta y un zip mas nuevo: para (`app-anterior-abierta`), la pone delante y pide cerrarla (no copia datos de una App en marcha). |
| Huella de referencia | `herramientas\paquete-amigo\crear-paquete.ps1` (deja `<zip>.sha256`, «HEX  nombre.zip»), `revisar-paquete.ps1` (0), `Trabajo.cs` `HuellaDeReferencia` | El lanzador la compara ANTES de copiar (tambien con `--comprobar`). Sin `.sha256` sigue y lo dice (los paquetes de antes no lo traen); que no cuadra = `huella-distinta`, que no se lee = `huella-ilegible`: para sin copiar nada. |
| Herencia de `app\datos` | `Trabajo.cs` `HeredarDatos`/`CopiarDatos`, `Logica.OmitirAlHeredar` | Con un zip mas nuevo, tras descomprimir y ANTES del instalador, copia el `app\datos` de la ultima version preparada (app.json con nombre y ultimo anfitrion, identidad y partida del demonio, registros) si la nueva no tiene datos. Nunca sigue un enlace (atributo ReparsePoint) ni copia `juego\raiz-espejo`; nunca pisa un fichero; lo que no se lee se apunta y se sigue. El instalador guarda `app.json.antes-de-instalar-<fecha>` y solo cambia lo del juego (ya lo hacia: `InstalacionDelAmigo.cs` paso 5). |
| No se cierra a mitad | `Ventana.cs` `Ocupado`/`OnFormClosing` | Entre copiar y acabar el instalador, la X / Alt+F4 (`CloseReason.UserClosing`) se cancelan y se dice UNA vez en la lista: «(Espera, no la cierres todavía…)». El Administrador de tareas, un apagado o un WM_CLOSE de fuera (`TaskManagerClosing`) si cierran (no se le puede negar a Windows; lo que quede a medias se repite sin borrar nada). |
| Fallo del instalador | `Trabajo.cs` `Instalar`, `Logica.Diagnostico` | Indicacion: «Lo que falla, según el instalador:» + la PRIMERA frase de cada linea con aspa (sin cortar dentro de «…») + UNA salida: «Mándale a Steven el registro «<%LOCALAPPDATA%\DDCoop\lanzador.log>» …» con el boton «Abrir la carpeta del registro». Tambien en `sin-paquete`, `sin-app` y la huella. |
| El instalador llamado por el lanzador | `src\DDCoop.App.Logica\InstalacionDelAmigo.cs` (`DesdeElLanzador`, `ParaElLanzador`), `src\DDCoop.Instalador\Programa.cs` (`--desde-el-lanzador`; un instalador viejo ignora una opcion desconocida: `Opciones()` solo las guarda) | Cambia por su texto exacto `VuelveADescomprimir`, `DarLaCarpetaAlInstalador` y «vuelve a hacer doble clic en Instalar.bat» por lo que vale con el lanzador; quita la linea de «Abrir el cooperativo.bat» (el .bat se sigue dejando) y el «Cuando lo arregles…»; LISTO dice «Ahora se abre la App…». Con Instalar.bat a mano, todo igual que antes. |
| DLC por su nombre | `NombresDelJuego.NombresDeContenidos`/`ClaveDeContenido`, `InstalacionDelAmigo.NombresDeContenidos` | `str_dlc_title_<carpeta sin el numero>` de los ficheros de idioma de SU juego, en espanol y si no en ingles [MEDIDO 20-oct 17:5x en la instalacion del dueno, solo lectura]: «The Butcher's Circus, Mosquetera, The Fire's Edge, Crimson Court, Rompescudos, Color of Madness» (Rompescudos sale de `dlc\702540_shieldbreaker\localization\shieldbreaker.string_table.xml`). Sin nombre: «otro contenido («carpeta»)». Para todos (Instalar.bat tambien). |
| Lo preparado sin la App | `Trabajo.cs` `PaquetesPreparados(out incompletos)` | Un preparado con su marca pero sin `app\DDCoop.App.exe` ya no se usa (antes acababa en «Ha pasado algo que el lanzador no esperaba»): `sin-paquete` diciendo que esta incompleto; y `AbrirLaApp` comprueba el .exe (`sin-app`). |
| Paquetes del mismo dia | `crear-paquete.ps1`, `Logica.ClaveDeFecha` | `crear-paquete` NUNCA pisa ni aparta: con carpeta, zip o `.sha256` de la fecha ya existentes usa `…<fecha>b`, `c`… El lanzador ordena por fecha + letra («20261020b» > «20261020», aunque el fichero sea mas viejo: en el PC del amigo la fecha es la de la copia). |
| Compilar sin pisar | `herramientas\lanzador\compilar-lanzador.ps1` | Sin `-Destino`: `entregas\lanzador-<fecha>` o la primera libre con letra (hoy `lanzador-20261020b`); un `-Destino` que existe = MAL (antes apartaba la existente renombrandola). |
| Montar la entrega | `herramientas\lanzador\montar-entrega.ps1 [-Zip] [-Lanzador] [-Destino]` | Comprueba zip = `.sha256`, `revisar-paquete` BIEN y el logo de los TRES .exe (lanzador, y App e instalador sacados del zip) con `[IconoDeExe]` de `_archivo\orden-20261020\iconos.ps1`; copia sin pisar, compara las copias y escribe el LEEME con las huellas. |
| Mutacion de la App | `herramientas\lanzador\mutantes-app.ps1` | 9 mutantes de lo nuevo (una sola App, contrato, aviso, desde el lanzador, DLC), cada fichero restaurado byte a byte y la solucion recompilada con `--no-incremental` al acabar. |

### Lo medido [MEDIDO, 20-oct-2026, hora de Ecuador, este PC]

- 17:51:02 `python lab.py huella` -> 51 / `e3886ab2…0b70`; `lab.py estado` A B F P Q R `viva: false`; `lab.py memoria` 18.188 MB, 67,4 %.
- 17:58:58 `[IconoDeExe]::HuellaIco(recursos\logo.ico)` = `0E3724A2B746C526`; los .exe de antes sin icono (`HuellaExe` = "").
- 18:04:05 (Debug) `DDCoop.App.exe` y `DDCoop.Instalador.exe` = `0E3724A2B746C526`.
- 18:13:30 primera pasada de las pruebas nuevas: 1 fallo DE PRODUCTO, la linea que la segunda App escribia en el `app.log` de la primera
  salio cortada por una linea de la primera (dos procesos anadiendo al mismo fichero se pisan). Arreglo: la segunda no escribe nada; la
  evidencia es la linea de la PRIMERA («… ha pedido verme …») y el codigo 3. 18:14:40: 21 de 21.
- 18:22:26-18:22:52 `powershell -NoProfile -ExecutionPolicy Bypass -File herramientas\paquete-amigo\crear-paquete.ps1` -> eligio
  `DDCoop-para-amigos-20261020b` solo (ya habia 20261020), 40 ficheros, 1.163.350 bytes, `3E9A8D8CF759ABCCDBBE1C061E185379651484AC72B2208A97D6B4C3E706CC6E`,
  su `.sha256`, revision BIEN (20 [ok], la (0) nueva incluida). 18:23:01: App e instalador DEL PAQUETE `0E3724A2B746C526`; demonio sin icono.
- 18:23:06 `herramientas\lanzador\compilar-lanzador.ps1` -> `entregas\lanzador-20261020b\` (eligio la letra solo), 0 avisos, 0 errores,
  87.552 bytes, `90F1FFCAF6648C5CDD63F1143618F60477028AEAA4A447B975FDFA44280CBA43`, logo dentro (`0E3724A2B746C526`).
- `herramientas\lanzador\probar-lanzador.ps1 -Mutantes` (fuera de TRABAJOS GENERATIVOS, `%TEMP%\ddcoop-probar-lanzador\<sello>`):
  18:23:31 MAL por la PRUEBA (buscaba la linea de los DLC con 6 espacios y lleva 9: «paso: » + 6 del lanzador + «  · » del
  instalador; el producto ya decia los nombres bien); **18:24:46-18:25:49 BIEN** con el .exe de `lanzador-20261020b`; y **18:46:40-18:47:35
  BIEN con los ficheros de `entregas\para-el-amigo-20261020\`** (evidencia `herramientas\lanzador\ejecuciones\20261020-184641\`): logica
  **53 de 53** (37 + 16 nuevas), **mutantes 14 de 14 muertos** (los 8 de antes + letra del mismo dia, huella de 64 letras cualesquiera,
  cortar dentro de «…», contrato sin mayusculas, seguir enlaces al heredar, sin `--desde-el-lanzador`), **e2e 268 comprobaciones, 0 fallos**
  (antes 173). Casos nuevos y lo que midieron: (k) `.sha256` de ceros -> `huella-distinta`, las dos huellas dichas, solo `lanzador.log` en
  disco; (k2) `.sha256` ilegible -> `huella-ilegible`; (n) sin zip y un preparado sin App -> `sin-paquete` «… está incompleto: le falta la
  App …», ninguna excepcion, nada cambiado; (g)/(g2) instalador roto -> «Lo que falla, según el instalador: ✗ A la carpeta «app» … le faltan
  ficheros: DDCoop.App.dll.» + «Mándale a Steven el registro «…\lanzador.log»», sin Instalar.bat/descomprimir/foto, boton del registro, las
  5 lineas del instalador sin ordenes de Instalar.bat, y sin `.sha256` lo dice y sigue; (b) la X (WM_SYSCOMMAND SC_CLOSE) pulsada en cuanto
  el registro dice `# ocupado=si`: `# cierre impedido: ocupado` 1 vez, la linea «(Espera…)» en la ventana (35 lineas iguales letra a letra
  al registro), instalo y abrio la App en 5,6 s; los DLC «The Butcher's Circus, Mosquetera, The Fire's Edge, Crimson Court, Rompescudos,
  Color of Madness»; `--desde-el-lanzador` en la orden; (c) directo a la App en 4,1 s y se QUEDA abierta; (i1) el lanzador otra vez:
  `app-ya-abierta` en 1,9 s, `# app ya-abierta pid=<el de c>`, ninguna App nueva (una sola con esa ruta), la App apunto el aviso; (i2) la
  misma App abierta a mano con `--fuera-de-pantalla`: salio con **3**, la primera apunto el aviso, su registro entero y una sola «App en
  marcha.»; (d0) la App anterior abierta + `20261021.zip` (y su `.sha256`): `app-anterior-abierta`, nada copiado ni a medias; (d) con un
  nombre «Beto de prueba», una identidad de pega en `demonio\`, `juego\raiz-espejo\no-copiar.txt` y un enlace `mklink /J` a otra carpeta
  en los datos viejos: la nueva conserva el nombre con `Juego Real` y la raiz F, `app.json.antes-de-instalar-*` con el nombre, la identidad
  copiada, ni `juego\raiz-espejo` ni el enlace copiados (`omitidos=` los dos), la version anterior entera e igual (59 entradas). Al final:
  ningun proceso de la prueba vivo, ningun puerto (TCP 34333, UDP 33333/34333/34334), F sin vivir, huella 51 / `e3886ab2…0b70`.
- 18:26:59 `herramientas\lanzador\mutantes-app.ps1`, primer intento CORTADO a las 18:39:30 por el guion (PowerShell 5.1 con
  `$ErrorActionPreference='Stop'` convierte el `[FAIL]` que `dotnet test` escribe en su salida de errores en un error que para el guion; el
  fichero mutado SI se restauro, comprobado) y por la PRUEBA: con el mutante A1 la segunda App no se cerraba, la prueba cerraba la primera
  por la ficha (que habia pisado la segunda) y la dejo viva (pid 35228, fuera de la pantalla, datos de prueba en `%TEMP%`), y `dotnet test`
  se quedo esperando porque la App heredaba sus tuberias. Cerrada con WM_CLOSE (18:39:30, salio sola). Arreglos de la prueba: las Apps se
  abren por el Shell (no heredan nada) y se cierran por SUS ventanas (EnumWindows: con `ShowInTaskbar=false` la ventana tiene dueno y
  `Process.MainWindowHandle` no la ve). **18:40:29-18:44:25 BIEN: 9 de 9 mutantes muertos** (A1 la segunda tambien entra, A2 sin mayusculas,
  A3 cada App con su cerrojo, A4 la primera no atiende el aviso, A5 desde el lanzador no cambia nada, A6 sin cambiar el volver a
  descomprimir, A7 repite el «Cuando lo arregles», A8 la clave del DLC con su prefijo, A9 el ingles antes que su idioma), ficheros
  restaurados (SHA-256 iguales) y solucion recompilada `--no-incremental` con 0 avisos.
- 18:44:46-18:45:09 `dotnet build src\DDCoop.sln -nodeReuse:false -p:UseSharedCompilation=false --no-incremental` -> **0 avisos, 0 errores**;
  18:45:09-18:45:30 `dotnet test src\DDCoop.sln -nodeReuse:false -p:UseSharedCompilation=false --no-build` -> **1053 pasan, 0 fallan, 5
  omitidas** (2+13+443+46+21+96+144+28+260; App.Pruebas 239 -> 260: `InstanciaUnicaPruebas` 6 y `InstalacionDesdeElLanzadorPruebas` 15, en
  `tests\DDCoop.App.Pruebas\LanzadorPruebas.cs`; una de ellas abre DOS veces el `DDCoop.App.exe` de verdad fuera de la pantalla y otra lee
  los nombres de los DLC de la instalacion real en solo lectura).
- 18:45:37-18:45:48 `powershell -NoProfile -ExecutionPolicy Bypass -File herramientas\humo_app\humo_app.ps1 -Zip entregas\DDCoop-para-amigos-20261020b.zip`
  -> **BIEN** (`herramientas\humo_app\ejecuciones\20261020-184541\`): su Instalar.bat con F codigo 0, su App fuera de la pantalla en 2,1 s,
  Sala, «Humo», su app.json con el juego real, WM_CLOSE -> 0; la copia sin Instalar.bat dice que no esta instalada.
- 18:46:24-18:46:26 `herramientas\lanzador\montar-entrega.ps1` -> `entregas\para-el-amigo-20261020\`, BIEN: zip = `.sha256`, revisar BIEN,
  logo en los tres .exe (`0E3724A2B746C526`), copias identicas.
- **e2e_paquete con juego: NO SE PUDO acreditar (el entorno, no el paquete).** Convivencia antes: a las 18:44:34 otra sesion del dueno abrio
  Project Zomboid (`ProjectZomboid64` pid 68920 + `java` pid 75504); vigia de solo lectura cada 60 s (18:46-18:50): delante siempre
  Claude, PZ en una ventana FUERA de la pantalla ({-2600,60,1295x757}, sin minimizar), PZ 4,3 -> 9,5 GB y java 7,1 -> 9,7 GB, compromiso
  71-80 % (< 85 %: se podia lanzar). `powershell -NoProfile -ExecutionPolicy Bypass -File herramientas\e2e_paquete\e2e_paquete.ps1 -Pasadas 1
  -Zip entregas\DDCoop-para-amigos-20261020b.zip` a las 18:50:25 y otra vez a las 18:52:30 -> **MAL las dos, en 33-34 s, en el mismo sitio**:
  el juego de Ana (P, la App de SRC: ni el paquete ni lo de este encargo) «arrancar: la pantalla no llego a menu en 30000 ms (min 159,8)»
  (`ejecuciones\20261020-185039-derivar`, `…-185242-derivar`); el `app.log` de P se para tras «Music - 0.000001» (18:50:45) hasta el cierre
  de su demonio (18:51:15). La revision del zip y el `Instalar.bat` del paquete dieron BIEN en las dos. **Contraprueba** (18:53:49):
  `python lab.py lanzar A -- -randomseed 12345 -skipfeflowintro` (el juego del laboratorio SOLO, sin cooperativo ni agente) -> igual, el
  registro se para tras «Music» y `lab.py esperar A "Narration::System" 60` no llega (normal: 1-7 s despues, MEDIDO en los `app.log` de
  A del 16-oct y de F de las 12:58 de hoy); `lab.py cerrar A` 18:55:01 -> `partidas_reales_intactas: true`. **Con PZ ya CERRADO** (vigia de
  solo lectura: cerrado a las 19:00:35, compromiso 46,7 %, delante Claude): tercera pasada 19:00:43-19:01:34 -> MAL igual (P parado tras
  «Music» de 19:00:59 a 19:01:29, `ejecuciones\20261020-190054-derivar`), y otra contraprueba con A solo (19:01:57) -> igual, y su captura
  (`lab.py captura A`, solo para verla) es una ventana ENTERA EN BLANCO: el juego no pinta, su hilo principal esta parado. Asi que **la
  hipotesis de PZ queda descartada** (MEDIDO). Ultima carga buena de hoy: Q de 13:03:55 a 13:06 (su `app.log` tiene «Narration::System»);
  la primera mala, P a las 18:50:42. **Causa: SIN AVERIGUAR** (lo siguiente de la carga tras «Music» es «Narration::System», el audio de
  la narracion: [SUPUESTO] algo del sonido o de la grafica de este PC cambio entre las 13:06 y las 18:50; este encargo no ha tocado el
  laboratorio, el juego, los ajustes de Windows ni `DDCoop.Juego`/el demonio/el agente). Ningun juego quedo vivo; huella 51 / `e3886ab2…0b70`
  antes y despues de cada tanda; 34333 sin nadie; Defender 0 detecciones desde las 17:45 (`Get-MpThreatDetection`, solo lectura).

### Trampas pisadas

1. **Dos procesos anadiendo al mismo fichero se pisan las lineas** (`FileMode.Append` de .NET coloca la posicion al abrir, no en cada
   escritura): una segunda App no escribe en el registro de la primera.
2. **Una App de prueba que hereda las tuberias de `dotnet test` lo deja colgado** hasta que se cierra: abrirla por el Shell. Y con
   `ShowInTaskbar=false` la ventana de WinForms tiene dueno: `Process.MainWindowHandle` da 0 (buscar sus ventanas con EnumWindows).
3. **PowerShell 5.1 + `$ErrorActionPreference='Stop'` + `& programa 2>&1`**: lo que el programa escribe en su salida de errores es un error
   que corta el guion. En los guiones que corren `dotnet test`, 'Continue'.
4. **Heredoc de Git Bash + Python**: se come una barra, y `\r`, `\7…` acaban como retorno de carro u octal (paso dos veces: «juego\raiz» y
   «dlc\702540»; encontrados al mirar los bytes y arreglados). Ya conocida; los parches con barras, con Edit o con un .py en un fichero.
5. **Para probar «la persona pulsa la X» se manda WM_SYSCOMMAND SC_CLOSE** (es lo que hace la X y Alt+F4; WinForms lo cuenta como
   `CloseReason.UserClosing`): MEDIDO que asi queda impedido mientras instala. Que un WM_CLOSE suelto de otro proceso llegue como
   `TaskManagerClosing` (y por eso no lo impida) es [SUPUESTO, de como trata WinForms el WM_CLOSE]: ninguna prueba manda WM_CLOSE a mitad
   de instalar (las que cierran con WM_CLOSE lo hacen con la ventana ya parada).
6. PowerShell: `"$Destino: …"` dentro de comillas es una variable con unidad (error de sintaxis): `${Destino}`. Y una lista asignada a
   un parametro `[string]` se junta en un texto (`$Zip[0]` era «C»).

### Lo que NO esta hecho (y por que)

- **`e2e_paquete -Pasadas 1` con el zip nuevo = BIEN**: no se pudo: el juego no carga en este PC desde las 18:50 (evidencia arriba). Antes
  de repetirlo, comprobar que el juego solo carga: `python lab.py lanzar A -- -randomseed 12345 -skipfeflowintro` y `python lab.py esperar A
  "Narration::System" 60` (y `python lab.py cerrar A`). Despues (ventana de delante sin juegos ajenos y `lab.py memoria` < 85 %): `powershell -NoProfile -ExecutionPolicy Bypass -File
  herramientas\e2e_paquete\e2e_paquete.ps1 -Pasadas 1 -Zip entregas\DDCoop-para-amigos-20261020b.zip`. Lo nuevo de este encargo que toca
  esa prueba es poco: la App y el instalador del paquete (logo, una sola instancia, nombres de DLC; la App de Beto la carga el arnes por
  `DDCoop.App.Logica.dll`, sin pasar por `Program.cs`); el demonio, el agente y `DDCoop.Juego` no se han tocado.
- **Desplegar en el PC del amigo y el acceso de `C:\Users\Public\Desktop`**: del orquestador (fuera de este encargo), pasos en
  `entregas\para-el-amigo-20261020\LEEME-despliegue.txt`. Sin medir alli: el logo en su Explorador y su barra de tareas (aqui medido por la
  huella del recurso, no en pantalla), SmartScreen, su escala.
- **`entregas\lanzador-20261020b\LEEME-despliegue.txt` es de la plantilla ANTERIOR** (se compilo a las 18:23 y la plantilla se reescribio
  despues): el que vale es el de `para-el-amigo-20261020`. El .exe es el mismo (SHA-256 `90F1FFCA…BA43` en los dos sitios).
- **Acceso «Cooperativo Darkest Dungeon.lnk» en la raiz del proyecto** (seccion 11 del CLAUDE.md global): no creado, por lo mismo que en
  0.h (abrirlo en este PC instalaria en `%LOCALAPPDATA%\DDCoop` y crearia una copia del juego fuera del laboratorio). Decision del dueno
  (p. ej. que apunte al lanzador con `--comprobar`). Y avisar a la sesion «ADMINISTRADOR DE GITHUB Y CARPETAS» (`LOGOS-PENDIENTES.md`): del
  orquestador.
- **Poner delante de verdad** (sin `--fuera-de-pantalla`) no se ha probado: quitaria el foco a quien usa el PC. Esta probado que se pide y
  que la otra lo recibe; que Windows deje cambiar la ventana de delante es [SUPUESTO] (la regla de `AllowSetForegroundWindow` para quien
  acaba de abrir la persona).
- **Paquetes de antes con el lanzador nuevo**: un instalador de antes ignora `--desde-el-lanzador` (MEDIDO en el codigo: `Opciones()` guarda
  cualquier `--clave`; no ejecutado con el zip del 20-oct) y su salida trae aun los nombres de carpeta de los DLC y sus consejos de
  Instalar.bat en la LISTA de pasos; la indicacion ya solo dice la primera frase y el registro.
- **Herencia**: copia TODO `app\datos` salvo enlaces y `juego\raiz-espejo`; si alguien hubiera puesto a mano en `app.json` rutas de la
  version vieja (`RutaDemonio`, `Plantillas`, `AgenteDll`, que la App no escribe), seguirian apuntando a la vieja [SUPUESTO: no pasa con lo
  que escriben la App y el instalador].
- **Diseno visual** de la ventana del lanzador y de la App: fuera de alcance (`/design`, lo lanza el dueno). Lo unico visual que cambia: el
  icono de la ventana de la App (el del .exe) y el boton «Abrir la carpeta del registro» del lanzador (el mismo mecanismo de boton de 0.h).

### Texto propuesto (NO aplicado) para `AGENTS.md` seccion 4 y `docs\PLAN.json`

> | `DDCoop.Lanzador` | … (lo de 0.h) … **20-oct-2026 tarde (0.i)**: logo; si la App ya esta abierta la pone delante; compara el zip con su
> `.sha256` antes de usarlo; con un zip mas nuevo la version nueva hereda `app\datos` (copiando, sin seguir enlaces); no se cierra a mitad
> de instalar; el fallo del instalador dice que falla y una salida (el registro a Steven). | HECHO: `probar-lanzador.ps1 -Mutantes` = BIEN
> (53 logica, 14 de 14 mutantes, 268 e2e, fuera de TRABAJOS GENERATIVOS). Entrega: `herramientas\lanzador\montar-entrega.ps1` ->
> `entregas\para-el-amigo-<fecha>\`. | `docs\DISENO-APP.md` 0.i |
> | `DDCoop.App.Logica` + `DDCoop.App` | … **Una sola App por carpeta de datos** (`InstanciaUnica`: la segunda pone delante a la primera y
> sale con 3); logo; el instalador con `--desde-el-lanzador` y los DLC por su nombre del juego. | HECHO: 1053 pruebas; `mutantes-app.ps1`
> 9 de 9; humo BIEN. | `docs\DISENO-APP.md` 0.i |
>
> Trampas nuevas para la lista de la seccion 4: «(14) dos procesos anadiendo al mismo registro se pisan las lineas: una App que no es la
> duena de sus datos no escribe en ellos»; «(15) una App lanzada por una prueba se abre por el Shell (si hereda las tuberias, `dotnet test`
> espera a que se cierre) y se cierra por sus ventanas (EnumWindows), no por `MainWindowHandle`»; «(16) `crear-paquete.ps1` y
> `compilar-lanzador.ps1` nunca pisan ni apartan: el mismo dia salen con letra (`20261020b`)». Y en la linea de la solucion: 1053 pruebas.
>
> Para el `docs\PENDIENTES.md` del LABORATORIO (lo aplica el orquestador): «el juego se para en la carga tras `Music - 0.000001` (ventana en
> blanco, no llega al menu; el demonio dice «la pantalla no llego a menu … (min 159,8)») desde el 20-oct-2026 18:50, tambien `lab.py lanzar A`
> solo y con PZ cerrado (MEDIDO 18:53 y 19:01); la ultima carga buena fue Q a las 13:03. Causa sin averiguar; antes de una prueba con juego,
> `lab.py lanzar A` + `lab.py esperar A "Narration::System" 60`».

`docs\PLAN.json`, paquete **A5l** (o al final del `estado` de A5p): «ENTREGA CON LOGO 2026-10-20 (docs\DISENO-APP.md 0.i):
entregas\para-el-amigo-20261020\ = lanzador (SHA-256 90F1FFCA…BA43) + DDCoop-para-amigos-20261020b.zip (3E9A8D8C…CC6E) + .sha256 + LEEME;
logo en los tres .exe (huella 0E3724A2B746C526); defectos de la revision del lanzador arreglados (M una sola App; huella de referencia;
herencia de datos; cierre a mitad; fallo del instalador; DLC; preparado sin App); probar-lanzador -Mutantes BIEN; humo y revisar BIEN;
1053/0/5. SIN HACER: e2e_paquete con juego (desde las 18:50 el juego solo no pasa de la carga en este PC, causa sin averiguar: repetir
cuando cargue); desplegar en el PC del amigo (orquestador); X-8.»

## 0.h Lanzador de UN CLIC «Cooperativo Darkest Dungeon.exe» para el PC del amigo (2026-10-20)

**Estado: HECHO y probado en este PC FUERA de TRABAJOS GENERATIVOS, sin juego. SIN LOGO (pendiente de `/design`). SIN DESPLEGAR**
(lo despliega el orquestador en `C:\Users\Public\Documents\Cooperativo Darkest\` + acceso en `C:\Users\Public\Desktop`). Encargo del
flujo `lanzador-un-clic-dd1` (pedido de Steven: «instalale todo lo que necesita y un bat o exe … para que solo tenga que hacer un click»).
El paquete `entregas\DDCoop-para-amigos-20261020.zip` (SHA-256 `A84CC753…D437`) NO se ha cambiado: solo se lee y se copia.
Originales pisados: solo este fichero, en `respaldos\lanzador-20261020\docs\DISENO-APP.md` (SHA-256 `cebe31a6…97be`); la compilacion
intermedia de las 17:29 (mia) apartada en `respaldos\lanzador-20261020\lanzador-20261020.anterior-173212\`. Nada borrado.

### Que hay (para retomar)

| Pieza | Donde | Que es |
|---|---|---|
| Fuente | `src\DDCoop.Lanzador\` (5 ficheros; FUERA de `DDCoop.sln`, sin .csproj) | C# 5 para .NET Framework 4.8 (lo trae Windows 10/11), WinForms + `System.IO.Compression`. `Logica.cs` pura (opciones, regla de Documentos, .vdf/.acf de Steam, que paquete es el mas nuevo, version 9.x, comillas, lineas con «✗»); `Trabajo.cs` los 5 pasos en un hilo; `Ventana.cs` la ventana y su registro; `Nativo.cs` CreateProcessW/EnumWindows; `Programa.cs` entrada, mutex `Local\DDCoop.Lanzador.CooperativoDarkestDungeon`, `Registro` (`lanzador.log`). |
| Compilar | `powershell -NoProfile -ExecutionPolicy Bypass -File herramientas\lanzador\compilar-lanzador.ps1 [-Destino <carpeta>]` | `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe` (el compilador VIEJO, C# 5) `/target:winexe /platform:anycpu /optimize+ /debug- /codepage:65001`; `/win32icon` si existe `recursos\logo.ico` (si no, «SIN LOGO …» en grande). Deja `entregas\lanzador-<fecha>\` = el .exe + `LEEME-despliegue.txt` (plantilla `herramientas\lanzador\LEEME-despliegue.txt` + huella) + `compilacion.txt`. Una carpeta que ya exista se aparta renombrandola (`.anterior-<hora>`). Sale con 0 solo con 0 avisos. |
| Entrega | `entregas\lanzador-20261020\Cooperativo Darkest Dungeon.exe` | 59.904 bytes, SHA-256 `0E5ED3C61276E0FF4A506E6DCD1B3BFD3E5A02B244DEE51D6BFEF78941B47898` (17:32:12). Sin rutas de este PC dentro (buscado «steve», «TRABAJOS», «.pdb» en ASCII y UTF-16: ninguna). |
| Prueba | `powershell -NoProfile -ExecutionPolicy Bypass -File herramientas\lanzador\probar-lanzador.ps1 [-Exe …] [-Zip …] [-Carpeta …] [-Mutantes] [-SoloLogica]` | Por defecto el .exe de la `entregas\lanzador-*` mas nueva y la carpeta `%TEMP%\ddcoop-probar-lanzador\<sello>\` (se niega dentro de TRABAJOS GENERATIVOS). Compila el probador (`herramientas\lanzador\Probador\Probador.cs` + `PruebasDeLogica.cs` + `Logica.cs`, mismo csc) y corre: logica (37), mutantes de `Logica.cs` en COPIAS (8), e2e (casos abajo). Evidencia copiada a `herramientas\lanzador\ejecuciones\<sello>\` (salida, los dos `lanzador.log`, capturas). |

Lo que hace al hacer doble clic (cada paso sale en la ventana Y en `%LOCALAPPDATA%\DDCoop\lanzador.log`, con su clase delante:
`titular:`, `indicación:`, `paso:`, `botón:`, y `# …` solo para las pruebas):
1. Documentos (`Trabajo.cs:67`, regla `Logica.ValorSigueAlPerfil` `Logica.cs:131` = la de `Instalacion.cs:146-147`): valor sin expandir de
   `Personal` (o `--simular-documentos`). Si no empieza por %USERPROFILE%: «Entra con tu otro usuario de Windows para jugar» + por que +
   «Configuración > Cuentas > Otros usuarios > Agregar cuenta > «No tengo los datos de inicio de sesión de esta persona» > «Agregar un usuario
   sin cuenta de Microsoft»» + que el juego y el runtime valen para todos los usuarios; boton que abre `ms-settings:otherusers` (solo si se
   pulsa). Sin valor: «No sé dónde guarda Windows tu carpeta Documentos» (lo desconocido no se pinta como OneDrive), mismo consejo. Para.
2. Runtime (`Trabajo.cs:126`): `shared\Microsoft.WindowsDesktop.App\9.*` en la carpeta registrada (`HKLM\SOFTWARE\dotnet\Setup\
   InstalledVersions\x64\InstallLocation`, vacia en este PC), `%ProgramW6432%\dotnet` y `%ProgramFiles%\dotnet`; si no, `dotnet
   --list-runtimes` (15 s; nunca se fuerza). 6, 8 y 10 no valen. Falta: boton a la pagina oficial. Para.
3. Juego (`Trabajo.cs:240`): `SteamPath` (HKCU, si no `InstallPath` de HKLM) -> `steamapps\libraryfolders.vdf` (o `config\`) ->
   `appmanifest_262060.acf` + `steamapps\common\<installdir>`; «StateFlags» sin el bit 4 = «Steam aún no ha terminado de instalar…» (el
   amigo lo estaba descargando hoy). Falta o a medias: boton `steam://install/262060`. Sin Steam: lo dice, sin boton. Para.
4. Paquete (`Trabajo.cs:335`): el `DDCoop-para-amigos-*.zip` mas nuevo junto al .exe (`Logica.OrdenarPaquetes` `Logica.cs:217`: por la
   fecha del NOMBRE, luego la del fichero). Si `%LOCALAPPDATA%\DDCoop\<zip sin .zip>\instalado.txt` existe y esta la App: directo al 5.
   Si no: comprueba ANTES que el zip se lee y que ninguna ruta pasara de 259 letras (`ProblemaDelZip` `Trabajo.cs:489`); copia el zip a
   `<carpeta>\<zip>.a-medias-<hora>\`, compara SHA-256 de original y copia, descomprime ahi, cuenta ficheros y solo entonces renombra a
   `<carpeta>\<zip sin .zip>\` (una carpeta a medias se queda y la siguiente vez usa otro nombre: nunca borra); ejecuta su
   `app\DDCoop.Instalador.exe instalar --paquete … --juego <el del paso 3> --sin-escritorio [--raiz …] [--usuario …]`
   (`Logica.ArgumentosDelInstalador` `Logica.cs:308`), ensena cada linea que dice; con 0 deja `instalado.txt` (paquete, sha256, carpeta,
   app, juego, raiz, usuario, usuario de Windows); si no, ensena sus lineas con «✗» y para. Un zip mas nuevo = se prepara ese y lo
   anterior se queda (se dice cual).
5. App (`Trabajo.cs:654`): arranca `app\DDCoop.App.exe` (con `--fuera-de-pantalla` si se le dio: CreateProcessW con SW_SHOWNOACTIVATE),
   espera hasta 60 s a ver una ventana suya; «Listo: la App del cooperativo está abierta» y se cierra sola a los 1,5 s (codigo 0). Si la
   App se cierra sola: lo dice con su codigo y donde esta su `app.log`. Las veces siguientes: los pasos 1-3 (menos de 1 s) y directo aqui.
Codigos de salida: 0 App abierta (o `--comprobar` todo listo), 1 falta algo, 2 opciones mal. Opciones de prueba: `--comprobar`,
`--fuera-de-pantalla` (ventana propia en -32000,-32000 sin foco ni barra de tareas; pasa `--fuera-de-pantalla` a la App), `--carpeta`,
`--destino-raiz`/`--destino-usuario` (-> `--raiz`/`--usuario` del instalador), `--simular-documentos|runtime|steam`. Opcion desconocida =
error dicho en la ventana (no se ignora). No pide administrador (manifiesto por defecto de csc, asInvoker).

### La aceptacion: `probar-lanzador.ps1` (casos del probador)

(a) `--comprobar --simular-documentos C:\Users\amigo\OneDrive\Documentos` (el valor MEDIDO del amigo): dice que use el otro usuario, los
pasos para crearlo, boton de Configuracion, no hay pasos 2-4, en disco solo `lanzador.log`, codigo 1. (a2) `--comprobar` en este PC: tres
«Bien», «Primera vez … (el paquete del 20 de octubre de 2026, …)», «[modo comprobar] Lo copiaría…», nada en disco, codigo 0. (e) runtime de
pega con 8.0.21, 10.0.0 y el NETCore 9: «Falta un programa gratuito de Microsoft» + boton a la pagina oficial. (f) Steam de pega sin el
juego (las dos bibliotecas del .vdf dichas), (f2) con `StateFlags 1026`, (f3) sin Steam. (h) carpeta de trabajo de 205 letras: «La carpeta
del cooperativo tiene una ruta demasiado larga», nada copiado. (g) paquete ROTO (el de verdad menos `app/DDCoop.App.dll`, en otra carpeta):
«No se ha podido instalar el cooperativo» con la linea «✗ … le faltan ficheros: DDCoop.App.dll»; sin `instalado.txt`; (g2) la segunda vez
aprovecha lo descomprimido. (b) PRIMERA vez con `--destino-raiz …\raices\F --destino-usuario …\usuarios\F`: copia con la huella del paquete,
40 ficheros, instalador con `--sin-escritorio`, `--raiz F`, `--usuario F` y `--juego D:\SteamLibrary\…`, su salida hasta «LISTO.» y «ya
estaba en «…\raices\F»: se deja como está», `instalado.txt`, `app.json` (Real, F), ninguna `.a-medias-`; la App ES la de esa carpeta,
fuera de la pantalla y sin foco, su registro «Configuración leída de …\app\datos\app.json; juego Real», WM_CLOSE -> 0. (c) SEGUNDA vez:
«Ya está preparado … voy directo a la App», ni copia ni instalador, la carpeta de trabajo igual fichero a fichero (tamano, SHA-256 y fecha,
sin contar su registro ni `app\datos`), App -> WM_CLOSE -> 0. (d) `DDCoop-para-amigos-20261021.zip` (copia del mismo): «Hay un paquete más
nuevo … Lo que ya había («DDCoop-para-amigos-20261020») se queda como está», instala el nuevo, la version anterior ENTERA e igual (53
ficheros), la App es la nueva, WM_CLOSE -> 0. En los casos que se quedan abiertos: titular, indicacion, botones y la lista de pasos de la
ventana (WM_GETTEXT desde fuera) = su registro LETRA A LETRA; ventana fuera de la pantalla y sin foco; WM_CLOSE -> codigo esperado. Al final:
ningun acceso nuevo en el escritorio del dueno ni en el publico, ningun proceso de la prueba vivo, puertos, F sin vivir, huella.

### Lo medido [MEDIDO, 20-oct-2026, hora de Ecuador, este PC]

- 16:52:56 `python lab.py huella` -> 51 / `e3886ab2…0b70`; `lab.py estado` A B F P Q R `viva: false`.
- 16:55:30 (solo lectura): `SteamPath` = `c:/program files (x86)/steam`; `libraryfolders.vdf` con `C:\Program Files (x86)\Steam` y
  `D:\SteamLibrary`; `D:\SteamLibrary\steamapps\appmanifest_262060.acf` `StateFlags "4"`, `installdir "DarkestDungeon"`, `buildid
  25463639`; `Personal` = `%USERPROFILE%\Documents`; `C:\Program Files\dotnet\shared\Microsoft.WindowsDesktop.App` = 6.0.11 y 9.0.21;
  `InstallLocation` registrada: vacia.
- 17:32:12 `compilar-lanzador.ps1` -> 0 avisos, 0 errores, SIN LOGO, el .exe de arriba. (El detector de avisos se comprobo con un aviso de
  verdad, CS0219: lo cuenta.)
- 17:32:12-17:32:43 `probar-lanzador.ps1 -Mutantes` -> **RESULTADO: BIEN**, codigo 0 (`herramientas\lanzador\ejecuciones\20261020-173212\`,
  carpeta `%USERPROFILE%\AppData\Local\Temp\ddcoop-probar-lanzador\20261020-173212\`): logica 37 de 37; **mutantes 8 de 8 muertos**
  (Documentos siempre bien, StateFlags sin el bit 4, el paquete mas viejo primero, barra final sin doblar, cualquier version de runtime,
  sin `--sin-escritorio`, todas las lineas con aspa, opcion sin valor que se come la siguiente; `Logica.cs` sin tocar, SHA-256 `735720D9…14A8`);
  **e2e 173 comprobaciones, 0 fallos**; el lanzador abrio la App y se cerro solo en 3,1 s (b), 3,2 s (c) y 3,1 s (d); la ventana de la App
  salio en 1,0 / 1,4 / 1,0 s, en {-32000,-32000,1120x760}; la del lanzador en {-32000,-32000,1012x761} (escala 150 %, 2560x1600); al
  acabar: ningun proceso de la prueba vivo, ningun puerto (TCP 34333, UDP 33333/34333/34334) en uso, ninguna instancia viva, huella
  51 / `e3886ab2…0b70`; ningun `Cooperativo Darkest Dungeon.lnk` en `%USERPROFILE%\Desktop` ni en `C:\Users\Public\Desktop`.
- 17:32:56-17:33:15 `dotnet build src\DDCoop.sln -nodeReuse:false -p:UseSharedCompilation=false --no-incremental` -> 0 avisos, 0 errores;
  17:33:22-17:33:39 `dotnet test src\DDCoop.sln -nodeReuse:false -p:UseSharedCompilation=false --no-build` -> **1032 pasan, 0 fallan,
  5 omitidas** (2+13+443+21+46+96+144+28+239; el lanzador no esta en la solucion y no cambia ninguna cifra).
- 17:35:58 al acabar: `Get-MpThreatDetection` (solo lectura) 0 detecciones desde las 16:50, con el .exe, la App y el instalador habiendo
  corrido desde `%TEMP%` (fuera de la exclusion de Defender); `lab.py huella` 51 / `e3886ab2…0b70`; A B F P Q R `viva: false`; ningun
  proceso `DDCoop.*`, del lanzador ni de `ddcoop-probar-lanzador`; TCP 34333 y UDP 33333/34333/34334 sin nadie.
- Visto y NO mio: a las 17:29:24 `lab.py estado` dio Q `viva` (otra sesion); a las 17:32 ya ninguna. Este encargo no lanzo ningun juego.

### Trampas pisadas

1. **.NET Framework 4.8 no pasa de 260 letras de ruta** (`PathTooLongException` en `ZipFileExtensions.ExtractToDirectory`, MEDIDO 17:20 con
   la carpeta del scratchpad, ~150 letras + `.a-medias-…` + el paquete). Ahora se mira antes de copiar y se dice en llano (caso h). En el
   PC del amigo la ruta mas larga ronda las 160 [SUPUESTO por la cuenta: `C:\Users\<usuario>\AppData\Local\DDCoop\…`]. La App y el instalador
   (.NET 9) no tienen ese limite.
2. **`PrintWindow` con `PW_RENDERFULLCONTENT` de una ventana FUERA de la pantalla sale con trozos en blanco una vez si y otra no** (la misma
   captura, 59 KB a las 17:28 y 18 KB a las 17:29). Con la bandera 0 (la ventana se pinta ella misma) sale entera. Los datos nunca salen de
   la captura: de los controles (WM_GETTEXT) y del registro.
3. Un `TextBox` sin foco no se desplaza solo con `AppendText`, y al crecer la indicacion encoge y deja el final fuera: `Select` +
   `ScrollToCaret` tras cada linea y tras la indicacion (por `BeginInvoke`).
4. Al comparar la lista de la ventana con el registro, la ULTIMA linea puede ser vacia (el instalador acaba en linea en blanco): se compara
   el texto entero (cada paso + «\r\n»), no las lineas recortadas.
5. Si el lanzador PARA (`cierre=persona`) su ventana espera a la persona: el probador lo ve en el `# fin` y la cierra con WM_CLOSE en vez de
   esperar su plazo (la primera pasada espero 5 min por caso).
6. El `csc.exe` de Windows es el compilador viejo (C# 5): nada de `$""`, `?.`, `=>` en miembros, `out var`, `nameof`; `/codepage:65001` para
   leer las fuentes UTF-8 sin BOM (con tildes y «»). `Select(Path.GetFileName)` se escribio con lambda por si la inferencia vieja fallaba
   [SUPUESTO: no se probo sin ella].

### Lo que NO esta hecho (y por que)

- **Logo**: no hay `recursos\logo.ico`; el .exe lleva el icono generico (la ventana coge el del .exe: con el logo saldra solo). Lo hace el
  dueno con `/design`; despues, `compilar-lanzador.ps1` otra vez y `probar-lanzador.ps1`. Sin logo tampoco se le ha puesto icono a la carpeta.
- **Diseno visual de la ventana**: version funcional con colores del sistema (titular rojo 6,4:1 / verde 6,0:1 sobre el gris de Windows,
  calculado, no medido en pantalla), Segoe UI 10/14, DPI del sistema. `/design` lo rechaza la herramienta (`disable-model-invocation`,
  probado hoy): lo lanza Steven si quiere rehacerla. Sin probar: tema oscuro (WinForms de .NET Framework no tiene), alto contraste (el codigo
  deja los colores del sistema), letra grande, otros DPI que 150 %, y recorrerla con el teclado (Esc = Cerrar, Intro = el boton de la accion).
- **Acceso directo en la raiz del proyecto** (seccion 11 del CLAUDE.md global): NO creado a proposito. Abrirlo en ESTE PC instalaria el
  cooperativo en `%LOCALAPPDATA%\DDCoop` y crearia una raiz espejo en `%USERPROFILE%\DDCoop-Darkest\raiz-espejo` (enlaces al juego real fuera
  del laboratorio, lo que la regla del laboratorio prohibe). Decision del dueno si lo quiere (p. ej. apuntando con `--comprobar`).
- **Despliegue y PC del amigo**: sin tocar (lo hace el orquestador; pasos en `entregas\lanzador-20261020\LEEME-despliegue.txt`). Sin medir alli:
  Windows en espanol con un usuario ESTANDAR nuevo, 1080p con su escala, OneDrive de verdad (solo simulado), descarga de Steam de verdad (el
  1026 es el valor tipico de Steam [SUPUESTO]; este PC solo tiene «4»), SmartScreen con un .exe copiado por scp (sin marca de internet
  [SUPUESTO] no deberia salir), y que el canal pueda escribir en `C:\Users\Public\Desktop` [SUPUESTO: pide administrador].
- **Los botones** (pagina de Microsoft, `steam://install/262060`, `ms-settings:otherusers`) no se han pulsado en la prueba (abririan cosas en
  la pantalla del dueno): se comprueba que estan y a que apuntan.
- Lo que el lanzador ensena del instalador trae dos cosas del instalador que no se han tocado (fuera del encargo): los nombres internos de las
  carpetas de DLC (`InstalacionDelAmigo.cs:143`, defecto menor ya apuntado) y sus consejos de «Instalar.bat»/«vuelve a descomprimir»; el
  lanzador anade debajo que eso ya lo hace el y que si faltan ficheros avise a Steven (si un antivirus apartara un fichero de la carpeta
  preparada, el lanzador la reutilizaria y volveria a parar igual: no la borra).
- La App nueva de un paquete mas nuevo no hereda `app\datos` (nombre, identidad) de la anterior: igual que al volver a descomprimir (0.g).

### Texto propuesto (NO aplicado) para `AGENTS.md` seccion 4 y `docs\PLAN.json`

> | `DDCoop.Lanzador` | «Cooperativo Darkest Dungeon.exe», el lanzador de UN CLIC para el PC de un amigo (.NET Framework 4.8, C# 5,
> FUERA de la solucion): comprueba Documentos (B-2), el runtime 9 y el juego en Steam, la primera vez copia/comprueba/descomprime el zip
> del paquete en `%LOCALAPPDATA%\DDCoop` y ejecuta su instalador con `--sin-escritorio`, y abre la App. | HECHO 20-oct-2026 sin juego:
> `herramientas\lanzador\probar-lanzador.ps1 -Mutantes` = BIEN (37 de logica, 8 de 8 mutantes, 173 e2e, fuera de TRABAJOS GENERATIVOS);
> compilar con `herramientas\lanzador\compilar-lanzador.ps1`; SIN LOGO; sin desplegar. | `docs\DISENO-APP.md` 0.h |
>
> Trampa nueva: «(13b) el lanzador es .NET Framework 4.8: rutas de menos de 260 letras (lo comprueba antes de copiar) y se compila con el
> csc.exe VIEJO de Windows (C# 5); no se anade a `DDCoop.sln`, asi `dotnet test` sigue en 1032».

`docs\PLAN.json`, paquete nuevo **A5l** (o al final del `estado` de A5p): «LANZADOR DE UN CLIC HECHO 2026-10-20 (docs\DISENO-APP.md 0.h):
entregas\lanzador-20261020\Cooperativo Darkest Dungeon.exe (SHA-256 0E5ED3C6…7898); probar-lanzador.ps1 -Mutantes = BIEN fuera de TRABAJOS
GENERATIVOS (casos a, a2, e, f, f2, f3, h, g, g2, b, c, d); 1032/0/5. SIN HACER: logo (/design) y recompilar; desplegarlo en el PC del amigo
(orquestador, LEEME-despliegue.txt); medirlo alli con su usuario sin OneDrive (X-8).»

## 0.g Arreglos del paquete para amigos: defectos D1-D10 de su revision (2026-10-20)

**Estado: HECHO sin juego** (lo que falta, en «Lo que NO esta hecho»). Encargo A1 del flujo `paquete-amigo-arreglos-dd1-b`:
los 3 defectos medios y 7 menores que dejo el revisor independiente del paquete del 16-oct. Se partio de lo guardado del
intento cortado (`respaldos\a-medias-20261016-1948\`), revisado como si fuera de otro: se aprovecho D10 entero y la idea de D9
(con su detector CORREGIDO, ver trampa 2). Originales de lo pisado: `respaldos\arreglos-paquete-20261020\` (21 ficheros con su
ruta relativa + `SHA256-de-los-originales.txt`). Nada borrado. Esta seccion es 0.g y no 0.f porque 0.f la escribio a las 11:53
el agente de la investigacion de OneDrive.

### Las «4 pruebas de mas» del 16-oct: no habia ningun fichero nuevo [MEDIDO 20-oct 11:40-11:43]

Tras restaurar los 23 ficheros, `dotnet test` dio 1016 porque los BINARIOS eran los del intento cortado: la restauracion
conservo las fechas viejas y MSBuild no recompilo (fuentes mas viejas que los .dll de las 19:47-19:49). Prueba: el
`DDCoop.Demonio.dll` y el `DDCoop.Demonio.Pruebas.dll` de entonces llevaban `LoContadoALaApp` (que no esta en ninguna fuente
restaurada) y el `DDCoop.App.Logica.dll`, «Preparando la partida». Las 4 de mas eran `LoContadoALaAppPruebas` (del
`FormacionParaLaAppPruebas.cs` a medias). Con `dotnet build ... --no-incremental` la linea base real fue: 0 avisos, 0 errores;
**1012 pruebas** (1011 pasan + 1 fallo intermitente, 5 omitidas), las mismas cifras que el final de 0.e.

### Que se hizo, defecto a defecto

| | Arreglo | Donde | Prueba |
|---|---|---|---|
| D1 | **Elegido: todos los textos dicen «vuelve a descomprimir el .zip entero en una carpeta nueva y haz doble clic en el «Instalar.bat» de esa carpeta nueva; despues abre la App con el acceso del escritorio», MAS una red de seguridad en la App.** Por que no «que la App se configure sola»: la App nueva no arregla el acceso «Cooperativo Darkest Dungeon» del escritorio, que sigue abriendo la carpeta VIEJA (la rota): por costumbre el amigo volveria a ella y veria el mismo error (bucle); ademas la App tendria que crear sola la copia del juego (enlaces al juego) al abrirse. El Instalar.bat de la carpeta nueva arregla las tres cosas a la vez (`app\datos\app.json`, «Abrir el cooperativo.bat» y el acceso, que Windows reescribe con el destino nuevo: MEDIDO leyendolo con WScript.Shell) y reutiliza la copia del juego y el perfil de `DDCoop-Darkest` («ya estaba… no se pisa nada»); es lo que el amigo ya hizo una vez y su ventana dice lo que hace. Red de seguridad: si se abre la App de una carpeta del paquete sin instalar (hay `Instalar.bat` junto a `app\` y su configuracion no tiene `RaizEspejo`+`UsuarioDelJuego`; no basta con que exista `app.json`, porque la App lo escribe al cerrarse), lo dice al abrir (ventana de aviso, salvo `--fuera-de-pantalla`), lo apunta en su registro y Crear/Unirse se niegan con esa frase. | `PreparacionDelJuego.VuelveADescomprimir`, `Textos.JuegoNoLanzado` (plantillas/agente), `AppCooperativa.SinInstalar`/`PaqueteSinInstalar` (+ linea de registro «Configuración leída de … / Sin configuración …; juego …»), `Textos.PaqueteSinInstalar`, `DDCoop.App\Program.cs`, `LEEME.txt` | `ArreglosDelPaquetePruebas`: `Volver_a_descomprimir_en_otra_carpeta_e_instalar…` (acceso real `.lnk` reapuntado), `Una_carpeta_del_paquete_sin_instalar_lo_dice…`, `Fuera_de_un_paquete…`, `Lo_que_falta_del_paquete_se_arregla_con_el_Instalar_bat…`; humo (5) con el `.exe` real |
| D2 | LEEME, apartado nuevo «EL AVISO AZUL DE WINDOWS («Windows protegió su PC»)»: por que sale (sin firma digital de empresa y bajado de internet; no quiere decir que tenga nada malo), que abrirlo es decision suya con «Más información» y «Ejecutar de todas formas» si se fia de Steven, que no desactive SmartScreen, ni el «Control inteligente de aplicaciones», ni el antivirus, y que si Windows lo bloquea sin opcion de ejecutar avise a Steven. | `herramientas\paquete-amigo\LEEME.txt` | `revisar-paquete.ps1` (5) |
| D3 | «QUÉ NECESITAS» punto 4 (Documentos en su sitio; con OneDrive Instalar.bat se para y lo explica: no cambies nada de OneDrive, avísale a Steven). Mensaje nuevo en llano: que pasa, por que no se abre (guardaria en su campaña de verdad) y «Arreglo: no cambies nada de OneDrive ni de tus carpetas; avísale a Steven (mándale este mensaje o una foto)»; ya no le manda dejar de copiar Documentos ni cambiar de usuario. Lo mismo en `JuegoNoLanzado`. La solucion de fondo es 0.f. | `Textos.DocumentosRedirigidos`, `Textos.JuegoNoLanzado`, `LEEME.txt` | `Con_los_Documentos_en_OneDrive_se_dice_que_pasa_y_que_avise_a_Steven…`, `revisar-paquete` (5) |
| D4 | Prueba de humo del `DDCoop.App.exe` DEL PAQUETE: `herramientas\humo_app\humo_app.ps1` + arnes `Humo\` (fuera de la solucion). Opcion nueva de la App `--fuera-de-pantalla` (ventana en -32000,-32000, sin foco, sin barra de tareas, sin superposicion ni anuncio por la red, sin ventanas de aviso; se registra). | `DDCoop.App\Program.cs`; `herramientas\humo_app\` | humo = BIEN (abajo) |
| D5 | El instalador comprueba el ejecutable ANTES de decir «encontrado» y da su propio arreglo (`Instalar.bat --juego "<carpeta>"`, con como abrir la consola desde el Explorador, y «Verificar integridad» en Steam); `PreparacionDelJuego.Preparar(…, desdeElInstalador: true)` cambia las frases que hablaban de la pestaña Sala o de la App («No encuentro…», carpeta a medias, español). La App sigue con las suyas. | `InstalacionDelAmigo.cs`, `PreparacionDelJuego.cs`, `Textos.DarLaCarpetaAlInstalador` | `El_instalador_da_sus_propios_arreglos_y_no_los_de_la_App` |
| D6 | El 34333 se VIGILA toda la prueba: `herramientas\comun\vigia-puerto.ps1` (otro proceso sin ventana; una muestra cada 2 s con `GetActiveTcpListeners`, que tarda milisegundos, y el pid con `Get-NetTCPConnection` solo si alguien escucha; acaba solo con un fichero de parar o su plazo) y `vigia-34333.ps1` (funciones `Iniciar-/Parar-VigiaDel34333` que cargan e2e_paquete y e2e_h5b). La frase dice lo comprobado: «no lo ha abierto nadie durante la prueba: N muestras de hh:mm:ss a hh:mm:ss (como mucho X s entre una muestra libre y la siguiente) y una mas al acabar»; quien ya escuchaba antes no cuenta; sin muestras = MAL. | `herramientas\comun\`, `e2e_paquete.ps1`, `e2e_h5b.ps1` | `herramientas\comun\probar-vigia-puerto.ps1` = BIEN; ensayo de las funciones sobre el 34333 = BIEN |
| D7 | El LEEME ya no pide cambiar el idioma de Steam («No hace falta cambiar el idioma de tu juego»); el arreglo solo sale cuando falta `spanish.loc2`, primero «Verificar integridad» y como ultimo paso el idioma de Steam avisando de que cambia su juego de siempre. Un solo texto para App e instalador. | `Textos.FaltaElEspanol`, `PreparacionDelJuego.cs`, `InstalacionDelAmigo.cs`, `LEEME.txt` | `El_idioma_del_juego_solo_se_menciona_si_falta_el_espanol`, `revisar-paquete` (5) |
| D8 | «QUÉ NECESITAS» punto 3: la misma red que Steven (ZeroTier o la VPN que diga) y su direccion o codigo. | `LEEME.txt` | `revisar-paquete` (5) |
| D9 | Indicador y linea de la Sala al arrancar: «Preparando la partida…» (`Textos.PreparandoLaPartida`; la linea de la Sala pasa a `Textos.FaseDeLaSala`, antes en `PestanaSala.Pintar`, que tambien decia «Arrancando el demonio…»). `CodigosInternos` caza «demonio(s)» salvo tras «del » (trampa 2). | `EstadoDeLaSala.cs:560`, `Textos.cs`, `PestanaSala.cs`, `CodigosInternos.cs` | `CodigosInternosPruebas` (7 casos nuevos), `Al_arrancar_la_partida_ni_el_indicador_ni_la_Sala_nombran_piezas_internas` (todos los estados del juego) |
| D10 | Del intento cortado, revisado: `LoContadoALaApp` (en `FormacionParaLaApp.cs`) junta leer y apuntar lo contado bajo un cerrojo; cada olvido sube una «vuelta» y lo leido del juego ANTES de una carga se cuenta pero no se apunta, asi el primer punto tras cargar lo cuenta todo. `JuegoReal` lo usa en el vigia (`ContarALaApp`) y en `CargarPerfilAsync` (`Olvidar`). Unico cambio mio: la cuarta prueba pasa a `async` (`vigia.Wait` daba el aviso xUnit1031; ahora 0 avisos). | `src\DDCoop.Demonio\FormacionParaLaApp.cs`, `JuegoReal.cs` | `LoContadoALaAppPruebas` (4) |

LEEME nuevo: «QUÉ NECESITAS» (1 DLC sin cambiar idioma, 2 runtime, 3 red, 4 Documentos), «CÓMO SE INSTALA», «EL AVISO AZUL DE
WINDOWS», «CÓMO SE JUEGA», «SI ALGO FALLA» (frase del antivirus intacta; volver a descomprimir + Instalar.bat de la carpeta
nueva, «aún no está instalada», idioma). `revisar-paquete.ps1` tiene un apartado (5) que lo exige en cada paquete.

### Lo medido [MEDIDO, 20-oct-2026, hora de Ecuador]

- Al empezar (11:39): `lab.py huella` 51 / `e3886ab2…0b70`; `lab.py estado` A B F P Q R `viva: false`; ningun proceso del
  cooperativo (un `testhost` de PetrolRios, ajeno); TCP 34333 y UDP 33333/34333/34334 sin nadie.
- Final: `dotnet build src\DDCoop.sln -nodeReuse:false -p:UseSharedCompilation=false --no-incremental` (12:18:44-12:19:10) ->
  0 avisos, 0 errores; `dotnet test src\DDCoop.sln -nodeReuse:false -p:UseSharedCompilation=false --no-build` (12:19:40-12:20:14)
  -> **1032 pasan, 0 fallan, 5 omitidas** (App.Pruebas 223 -> 239, Demonio.Pruebas 140 -> 144; el resto igual).
- Prueba intermitente que NO es de este encargo: `ProcesoJuegoPruebas.LanzarAplicaDirectorioYUserProfile` fallo en 3 de 4
  pasadas de la solucion entera (11:42, 12:13, 12:19:10) y en 1 de 13 ejecutada sola; siempre en `ProcesoJuegoPruebas.cs:35`
  (`File.ReadAllLines` de un `salida.txt` que el `cmd` de pega aun escribe: la linea 32 solo espera a que exista). No se ha
  tocado (una prueba que parece mal no se edita para que pase); queda como tarea aparte.
- `powershell -NoProfile -ExecutionPolicy Bypass -File herramientas\comun\probar-vigia-puerto.ps1` (12:04:59-12:05:16) ->
  BIEN: 127.0.0.1 con puerto efimero, 9 muestras, 3 en escucha con el pid de la prueba, 6 libres despues, hueco mayor 1,1 s,
  fin por el fichero de parar. Ensayo de `Iniciar-/Parar-VigiaDel34333` sin juego (12:06:58): «no lo ha abierto nadie…: 5
  muestras de 12:07:02 a 12:07:10 (como mucho 2.1 s…)».
- `powershell -NoProfile -ExecutionPolicy Bypass -File herramientas\paquete-amigo\crear-paquete.ps1` (12:20:29-12:21:23) ->
  `entregas\DDCoop-para-amigos-20261020\` (40 ficheros) y `entregas\DDCoop-para-amigos-20261020.zip` (1.098.526 bytes, SHA-256
  `A84CC753463B0F4C4034FDFCAFBE0392614767225F41799F2B69F229704DD437`), revision BIEN con los 11 puntos nuevos (5). Contraprueba:
  la revision nueva sobre `entregas\DDCoop-para-amigos-20261016.zip` da MAL (10).
- `powershell -NoProfile -ExecutionPolicy Bypass -File herramientas\humo_app\humo_app.ps1 -Zip entregas\DDCoop-para-amigos-20261020.zip`
  (12:23:00-12:23:16) -> **RESULTADO: BIEN** (`herramientas\humo_app\ejecuciones\20261020-122308\`): su Instalar.bat con F
  (codigo 0, LISTO, «ya estaba… no se pisa nada»; `usuarios\F` sin tocar, fechas del 16-oct); su App sale en 2,6 s en
  {-32000,-32000,1120x760} (pantallas {0,0,2560x1600}) sin ponerse delante; pestaña Sala visible y ninguna otra, el control de
  pestañas con 7 y la 0 elegida; «Humo», la carpeta del juego de su app.json y «No estás en ninguna partida.»; su registro:
  datos en su `app\datos`, el demonio de junto a ella, «Configuración leída de …\app.json; juego Real»; WM_CLOSE -> codigo 0;
  guardo su configuracion. Copia SIN Instalar.bat: «…aún no está instalada…» en su registro, WM_CLOSE -> codigo 0. Captura
  `humo-sala.png`. La pasada anterior (12:21:45, `ejecuciones\20261020-122154\`) dio MAL por el ARNES (trampa 4).
- **Mutacion dirigida** (12:14-12:18, sin juego; cada fichero restaurado BYTE A BYTE, SHA-256 iguales; despues
  `--no-incremental`): 15 mutantes, 15 muertos. D1: no ver el Instalar.bat, «basta con que exista app.json», Unirse sin mirarlo,
  texto viejo; D3: volver a mandar cambiar OneDrive; D5: «encontrado» sin mirar el ejecutable, frases de la App en el
  instalador; D7: idioma de Steam primero; D9: el detector sin «demonio», el detector con «del demonio», indicador y Sala con
  «Arrancando el demonio…»; D10: apuntar lo leido antes de una carga, olvidar sin subir la vuelta; D6: el vigia que no ve la
  escucha (`probar-vigia-puerto.ps1` lo caza). Un primer mutante de D1 no compilo y se rehizo.
- Al acabar (12:24:55): `lab.py huella` 51 / `e3886ab2…0b70`; A B F P Q R `viva: false`; ningun proceso del cooperativo ni
  vigia vivo; TCP 34333 sin escuchar; UDP 33333/34333/34334 sin nadie; `Get-MpThreatDetection` (solo lectura): 0 desde las 11:30.
  Ningun juego lanzado en todo el encargo. Los conductores de e2e_h3, e2e_h5b y e2e_paquete y el «Beto» compilan con los
  cambios (0 avisos) y ninguno fija los textos cambiados.

### Trampas pisadas

1. **Restaurar ficheros con su fecha vieja (`cp -p`, `Copy-Item`) deja los binarios viejos**: MSBuild ve las fuentes mas viejas
   que los .dll y no recompila; las pruebas corren el codigo de antes (las «4 de mas»). Tras restaurar: `--no-incremental`.
2. **«del demonio» es texto DEL JUEGO**: «Atracción del demonio» (habilidad del Ocultista) y «Caldero del demonio» (abalorio)
   [MEDIDO, `localization\*.string_table.xml` de la instalacion del dueno, solo lectura]. El detector del intento cortado
   (`\b[Dd]emonios?\b`) habria marcado como codigo interno la Actividad «… usa Atracción del demonio sobre …» y hecho fallar el
   (n) de e2e_paquete con un Ocultista. Ahora `(?<!\bdel )\b[Dd]emonios?\b`. Lo que NO caza: «… del demonio» dicho por la App
   (p. ej. «la carpeta de datos del demonio» de `PlanDeSesion`, que no sale ni en el indicador ni en la Actividad).
3. PowerShell 5.1 se come un argumento VACIO al llamar a otro programa (`-PidsDeAntes ""` -> «Missing an argument»): se pasa
   solo si hay valor. `Get-NetTCPConnection` tarda 1,5-2,5 s por llamada [MEDIDO]: para muestrear cada 2 s, `GetActiveTcpListeners`.
4. **WinForms solo crea la ventana de la pestaña SELECCIONADA** [MEDIDO con EnumChildWindows]: para mirar pestañas desde fuera,
   la pagina visible + `TCM_GETITEMCOUNT`/`TCM_GETCURSEL` (sin punteros, validos entre procesos); `GetWindowText` no lee
   controles de otro proceso: `WM_GETTEXT` con `SendMessageTimeout`.
5. Un comentario XML no puede llevar «--» (`.csproj` que no carga). Heredoc de Git Bash: un `\v` acabo como tabulador vertical
   en un `.ps1` (se arreglo; los parches con barras, con Edit o por fichero).

### Lo que NO esta hecho (y por que)

- **e2e_paquete y e2e_h5b con juego** (D6 dentro): no se lanzo ningun juego en este encargo. El cambio de D6 esta comprobado por
  el analizador de PowerShell (0 errores, ASCII), `probar-vigia-puerto.ps1` y el ensayo de las funciones sobre el 34333; la
  pasada con juego la hace el verificador (`e2e_paquete.ps1 -Pasadas 1` y `e2e_h5b.ps1 -Pasadas 1`).
- **Los textos de Windows del LEEME** («Windows protegió su PC», «Más información», «Ejecutar de todas formas», «Control
  inteligente de aplicaciones») son [SUPUESTO]: no se han visto en pantalla (nada de aqui viene de internet). Tampoco esta medido
  si el aviso sale con `Instalar.bat`, con `DDCoop.App.exe` o con los dos, ni que hace el Control inteligente con el agente.
- **D7**: que Steam instale los 12 `.loc2` sea cual sea su idioma es [SUPUESTO/PLAUSIBLE]: en la instalacion del dueno hay los
  12 (todos del 18-sep) pero su Steam esta en español (`appmanifest_262060.acf`, `language "spanish"`).
- **D3, solucion de fondo**: es 0.f (otro encargo). Aqui solo el aviso y el mensaje.
- **Otros textos con «demonio»** fuera del indicador, la Sala y la Actividad, sin tocar (seguimiento): las ventanas de
  aviso «Sal de la partida antes de importar: el demonio está usando…» (`AppCooperativa.ImportarCampana`), «Algún demonio no
  terminó en 30 s…» (`PestanaSala.SalirAsync`), «No se pudo arrancar el demonio: …» (`SesionDeLaApp.cs:132,135`), «No encuentro
  DDCoop.Demonio.exe junto a la App» (`AppCooperativa` Crear/Unirse) y los avisos de la pestaña Diagnostico (tecnica a proposito).
  Y `src\DDCoop.Juego\ProcesoJuego.cs:40-42` («Hay que devolver Documentos a su sitio de fabrica o usar otro usuario de
  Windows»), que solo saldria como «(Detalle: …)» si la comprobacion B-2 de la App no lo hubiera parado antes.
- **D10 en `JuegoReal`** (la vuelta antes de leer el juego, `Olvidar` al cargar): sin prueba sin juego; la clase si la tiene.
- Tras volver a descomprimir, la App nueva no recuerda el nombre ni la identidad del demonio de la vieja (`app\datos` nuevo):
  el LEEME dice que se vuelva a escribir el nombre.
- Con `--fuera-de-pantalla`, si la App fallara al arrancar, el dialogo de error de WinForms saldria en la pantalla (no visto).

### Texto propuesto (NO aplicado) para `AGENTS.md` seccion 4, `docs\PLAN.json` y el AGENTS.md del laboratorio

> | `DDCoop.App.Logica` + `DDCoop.App` | … (lo de H5b y el paquete) … **Arreglos del paquete (20-oct-2026, D1-D10)**: tras volver a
> descomprimir, el Instalar.bat de la carpeta nueva (y la App de una carpeta sin instalar lo dice y no arranca partida);
> OneDrive, SmartScreen/Control inteligente, red e idioma en el LEEME; frases propias del instalador; «Preparando la partida…»;
> lo contado a la App sin carrera (`LoContadoALaApp`); opcion `--fuera-de-pantalla` para pruebas. | HECHO sin juego: 1032
> pruebas; `herramientas\humo_app\humo_app.ps1` (el `.exe` del paquete) = BIEN; e2e con juego sin repetir. | `docs\DISENO-APP.md` 0.g |
>
> Y en la linea de la solucion entera: 1032 pruebas, 5 omitidas (las de juego real). Trampa nueva para la lista de la seccion 4:
> «(13) restaurar ficheros con su fecha vieja deja binarios viejos: MSBuild no recompila; tras restaurar, `--no-incremental`.»
> Y la del 34333: «e2e_h5b y e2e_paquete vigilan el 34333 toda la prueba con `herramientas\comun\vigia-34333.ps1`».

`docs\PLAN.json`, paquete **A5p**, al final del `estado`: «ARREGLOS D1-D10 HECHOS SIN JUEGO 2026-10-20 (docs\DISENO-APP.md
0.g): paquete nuevo entregas\DDCoop-para-amigos-20261020.zip (revisar-paquete BIEN con el apartado (5) del LEEME); prueba de
humo del DDCoop.App.exe del paquete herramientas\humo_app\humo_app.ps1 = BIEN; 1032 pruebas, 0 fallan. SIN HACER: repetir
e2e_paquete y e2e_h5b con juego (el verificador), ver en pantalla los avisos de Windows (SUPUESTO), X-8.»

Para el `AGENTS.md` del LABORATORIO, fila Instancias de «Identificadores» (lo aplica el orquestador, regla 14): ademas de lo
de 0.e, «F tambien la usa (sin lanzar el juego) `..\Cooperativo DD1\herramientas\humo_app\humo_app.ps1`, cuyo Instalar.bat
la deja como esta».

## 0.f Documentos en OneDrive: investigacion del defecto B-2/D3 (2026-10-20, SOLO LECTURA)

**Estado: INVESTIGACION TERMINADA, nada implementado.** Informe completo con evidencia `archivo:linea`/RVA:
`investigacion\ONEDRIVE-DOCUMENTOS.md`. Resumen para retomar:

- **Hallazgo clave (timing):** el juego fija su carpeta de partidas con `SHELL32.dll!SHGetFolderPathW(CSIDL_PERSONAL)`
  (IAT rva `c4aa98`) en `sub_36ba60`, que es la PRIMERA llamada de `main` (`sub_36ae20`), antes de abrir `app.log` [EXE].
  El agente, en cambio, se carga en el MENU (`JuegoEnMarcha.cs:82-117`): decenas de segundos tarde. Por eso hoy el agente
  no puede aislar la carpeta en una maquina con Documentos redirigido.
- **Medido en este PC:** `User Shell Folders\Personal = %USERPROFILE%\Documents` (REG_EXPAND_SZ); con `USERPROFILE`
  cambiado para el proceso, `SHGetFolderPathW` lleva al perfil cooperativo (`carpeta_documentos.py`, 2026-10-20 11:47).
  En OneDrive KFM ese valor es ABSOLUTO y `USERPROFILE` no aisla [SUPUESTO; no medido aqui]. No se toco el registro.
- **Hallazgo secundario:** existe `DD_USERDATA_DIR` (env), pero solo se lee si `SHGetFolderPathW` FALLA (rva 36baf6): no
  sirve de palanca por si sola.
- **Recomendacion:** gancho madrugador de la IAT de `SHGetFolderPathW` para `CSIDL_PERSONAL`, instalado por el lanzador
  (arrancar suspendido `CREATE_SUSPENDED` + desvio del punto de entrada `b7b0b0` + intercambio del hueco de IAT, como el
  que ya hace el agente con `SDL_PollEvent`; solo escrituras de memoria, sin C++, sin registro, sin DLL extra). Reserva:
  la negativa B-2 de hoy y «otro usuario de Windows». ANTES de fiarlo para amigos hay que medir en una maquina redirigida
  de verdad (X-8). Riesgo: el antivirus puede marcar el gancho igual o mas que la inyeccion de hoy (decision del dueno,
  CONTINUAR §5); la IA no toca el antivirus.
- **Prueba propuesta sin tocar el registro (la lanza el orquestador, no esta investigacion):** juego fuera de pantalla
  con `USERPROFILE = usuarios\PRUEBAUP` y el gancho forzando `CSIDL_PERSONAL` a `usuarios\PRUEBAHOOK\Documents`; se prueba
  que `profile_0` cae en PRUEBAHOOK y NO en PRUEBAUP (lo que daria Windows), con `lab.py huella` real intacto antes y
  despues; pasada de control sin gancho que guarde en PRUEBAUP. Detalle en el informe, seccion 5.

**Texto propuesto (NO aplicado) para `AGENTS.md` seccion 4 (fila de la App) y `docs\PLAN.json`:**

> En la fila `DDCoop.App.Logica` + `DDCoop.App`, al final del estado: «**OneDrive (B-2/D3), investigado 2026-10-20
> (`investigacion\ONEDRIVE-DOCUMENTOS.md`):** el juego fija Documentos con `SHGetFolderPathW(CSIDL_PERSONAL)` al empezar
> `main`, antes de que entre el agente; con Documentos redirigido, `USERPROFILE` no aisla. Arreglo recomendado SIN HACER:
> gancho madrugador de la IAT de `SHGetFolderPathW` (lanzar suspendido + desvio del punto de entrada), reservas: negativa
> B-2 y otro usuario de Windows. Falta medir en una maquina redirigida (X-8).»

> `docs\PLAN.json`, en B-2 (o un paquete nuevo «B-2-onedrive»), `estado` propuesto: «INVESTIGADO 2026-10-20
> (investigacion\ONEDRIVE-DOCUMENTOS.md): MEDIDO que SHGetFolderPathW(CSIDL_PERSONAL) fija la carpeta de partidas en
> sub_36ba60 al inicio de main (IAT c4aa98), antes del agente; en este PC Personal=%USERPROFILE%\Documents y USERPROFILE
> aisla; en OneDrive el valor es absoluto y no aisla (SUPUESTO). Recomendado gancho madrugador de la IAT de
> SHGetFolderPathW; reservas negativa B-2 y otro usuario de Windows. SIN HACER: implementarlo y medirlo en una maquina
> redirigida (X-8); prueba sin registro descrita en el informe §5.»

## 0.e Paquete para amigos (A5p) y defectos de H5b (2026-10-16)

**Estado: HECHO** salvo lo de «Lo que NO esta hecho». Encargo: el paquete que el dueno le manda a un amigo (App,
demonio, agente, plantillas, instalador, LEEME) con su `Instalar.bat`, y los defectos de la revision de H5b: M1 (codigos
internos en el indicador, la superposicion y la Actividad), M2 (sin configurar, la App no encontraba agente ni plantillas),
m1 (el rango de los heroes no se refrescaba en combate), m2 (el BIEN de e2e_h5b no miraba el 34333 ni las instancias
vivas). Originales de lo pisado: `respaldos\paquete-20261016\` (con su ruta relativa). Nada borrado.

### Que hay ahora (para retomar)

| Pieza | Donde | Que hace |
|---|---|---|
| Nombres del juego | `src\DDCoop.App.Logica\NombresDelJuego.cs` | Lee (solo lee) `localization\*.string_table.xml` y `dlc\*\localization\*.string_table.xml` de la raiz espejo (enlaza los del juego del jugador; el juego base primero, el Circus el ultimo; el primero que da una clave gana). Cada fichero trae TODOS los idiomas: se queda con el del juego (`data.values.language` del `persist.options.json` del perfil cooperativo) y el ingles de reserva, solo las claves `combat_skill_name_<clase>_<id>`, `camping_skill_name_<id>` (en MAYUSCULAS en el juego: se pasan a «Cuidar heridas»), `str_monstername_<clase>` (si una variante no tiene nombre, la `_A`), `str_inventory_title_[supply]<id>`, `hero_class_name_<clase>` [MEDIDO en la instalacion del dueno: «Mano de luz», «Soldado óseo»]. Se carga en segundo plano al crear o unirse con el juego real (`AppCooperativa.AntesDelJuegoReal`; menos de 1 s). Los `.loc2` (binarios con claves por hash) no hacen falta. |
| Acciones en llano | `Textos.AccionLlana(desc, ContextoDeAccion)`, `ContextoDeAccion`, `Textos.Direccion`, `Textos.Caida` | Nunca el texto del cable: «Beto (J2): Norman usa Mano de luz sobre el enemigo Defensor óseo (rango 1)», «Ana (J1) lleva al grupo a la sala de abajo», «Reynauld usa Baluarte de fe sobre sí», «Ana (J1) da la misión por cumplida». Sin nombre: «una habilidad», «un enemigo de rango 2», «otra sala»; verbo desconocido: «hace una acción que esta versión de la App no sabe contar». La etiqueta J1..J4 SE QUEDA (la pidio el dueno en todas partes, 0.c punto 1); el «(H8)» del heroe se quita de las frases (`VistaDeLaSala.NombreLlanoDeHeroe`; `NombreDeHeroe` con el id sigue para el Reparto). «Se ha ido (Adios)» -> «ha salido de la partida». |
| Reductor | `EstadoDeLaSala.cs` (COMMIT, ENEMIGOS, SALAS, JUGADOR_PERDIDO, `Indicador`) | El indicador mientras se aplica una accion ES la frase llana (antes «Aplicando: Habilidad H8 gods_hand#4 -> M25@1»); `Vista.Aplicando` y `Vista.UltimoCommit` llevan la misma frase. `EstadoDeLaSala(nombres:)` / `SesionDeLaApp.Nombres`. |
| Lineas nuevas del demonio | `src\DDCoop.Demonio\FormacionParaLaApp.cs` (puro), `JuegoReal.ContarALaApp` (vigia, en cada punto de la expedicion), `Programa` (`AlContarALaApp`) | Solas y SOLO cuando cambian: `EVT GRUPO heroes=7,8,1,2` (m1: en combate el orden del COMBATE, del registro; fuera, el de la partida), `EVT ENEMIGOS lista="25:skeleton_defender_A:1;..."` (clase de cada enemigo por su numero de combate), `EVT SALAS aqui=rooC salas="rooF:0,7;..."` (donde queda cada sala desde el grupo, unidades del mapa; y hacia abajo). Se vuelve a contar todo tras cada carga (`CargarPerfilAsync`). La orden `heroes` tambien da el orden del combate si el juego esta en combate (`GrupoAsync`). COMMIT y demas lineas: sin cambios. |
| Opciones del cooperativo | `src\DDCoop.Juego\OpcionesDelCooperativo.cs`; `PreparacionCooperativa.PlantillaOpciones` | Lo que necesitan HOY las plantillas (C-6 sin hacer): `"version":1`, `language "spanish"`, `resolution [1280,720]`, `fullscreen [0]`, `combat_pivot_camera [0]`. Si el perfil COOPERATIVO no cuadra se corrige con copia `persist.options.json.antes-del-cooperativo-<fecha>` y se dice en llano; `Comprobar` lo dice como problema. Y el juego tiene que traer `localization\spanish.loc2`. |
| M2 | `PreparacionDelJuego.cs` | Plantillas: comprueba `.bin` Y `.json` (el juego carga los dos). Los avisos dicen la CARPETA exacta que falta y «vuelve a descomprimir el .zip entero en una carpeta nueva». En el paquete, `app\plantillas\` y `app\agente\` estan junto a la App: sin configurar nada las encuentra (MEDIDO en e2e_paquete). En `src\DDCoop.App\bin` sigue sin haberlas (se configura, como hacen las pruebas). |
| Instalacion del amigo | `src\DDCoop.App.Logica\InstalacionDelAmigo.cs`; orden `DDCoop.Instalador instalar [--juego] [--destino] [--raiz] [--usuario] [--datos] [--paquete] [--sin-escritorio]` | Paquete entero; runtime `Microsoft.WindowsDesktop.App 9.*`; su juego por Steam (solo lectura), DLC instalados, espanol; B-2; raiz y perfil por defecto en `%USERPROFILE%\DDCoop-Darkest\{raiz-espejo,usuario-coop}` (nunca dentro del juego) con `PreparacionDelJuego.Preparar` (lo mismo que la App); `app\datos\app.json` (los datos por defecto de la App) con `Juego=Real`, `CarpetaJuego`, `RaizEspejo`, `UsuarioDelJuego` y SIN `Plantillas`/`AgenteDll` (copia del anterior `app.json.antes-de-instalar-<fecha>`); `Abrir el cooperativo.bat` en la carpeta del paquete y acceso «Cooperativo Darkest Dungeon» en el escritorio (WScript.Shell). Nunca borra; una segunda vez no pisa nada. |
| El paquete | `herramientas\paquete-amigo\crear-paquete.ps1` (+ `Instalar.bat`, `LEEME.txt`, `revisar-paquete.ps1`) | `powershell -NoProfile -ExecutionPolicy Bypass -File herramientas\paquete-amigo\crear-paquete.ps1 [-Destino <carpeta>]` (por defecto `entregas\`): `dotnet build --no-incremental` + `publish --no-build` en Release, dependiente del runtime, `-p:DebugType=none`, a `herramientas\paquete-amigo\compilado\<sello>\`; el agente a su carpeta (nunca `src\DDCoop.Agente\bin\Release`); monta `DDCoop-para-amigos-<fecha>\` = `LEEME.txt`, `Instalar.bat`, `app\` (21 ficheros: App, demonio, instalador, sus dll), `app\agente\` (3), `app\plantillas\` (14: los `.bin`+`.json` del laboratorio); su `.zip` con rutas `/`; y lo revisa. Si ya hay uno con ese nombre lo aparta RENOMBRANDOLO. 40 ficheros, 1,04 MB. |
| Revision del zip | `herramientas\paquete-amigo\revisar-paquete.ps1 -Zip <zip>` | Solo lo permitido; ningun fichero que se llame o tenga el SHA-256 de uno de la raiz del juego o de `_windows(nosteam)\win64` (solo se LISTAN esas tres carpetas); ninguna ruta de este PC en texto ni en binarios (ASCII/UTF-8/UTF-16); piezas minimas; enlace oficial del runtime y frase del antivirus en el LEEME. |
| Aceptacion | `herramientas\e2e_paquete\e2e_paquete.ps1` + `Conductor\` + `Beto\` (fuera de la solucion) | Abajo. |
| m2 | `herramientas\e2e_h5b\e2e_h5b.ps1` | El BIEN exige ademas que nadie abriera el 34333 durante la prueba y que no quede ninguna instancia viva. |

### La aceptacion: `herramientas\e2e_paquete\e2e_paquete.ps1`

```
powershell -NoProfile -ExecutionPolicy Bypass -File herramientas\e2e_paquete\e2e_paquete.ps1 -Pasadas 2
  opciones: -Fallo derivar|ninguno (derivar), -EnOrden <n> (2), -SinCompilar, -Laboratorio <carpeta>, -EsperaMinutos <m> (90),
            -Zip <paquete.zip> (probar ese en vez de crear uno)
```

Compila (Debug) la solucion, el conductor y el «Beto»; CREA el paquete con `crear-paquete.ps1` en
`ejecuciones\<sello>-paquete\` y lo revisa; el juego de Ana carga una COPIA del agente del paquete
(`herramientas\e2e_paquete\agente`). Cada pasada (`ejecuciones\<sello>-<fallo>\`): descomprime el zip en `amigo\` (carpeta
nueva), aparta la ranura cooperativa de F de la pasada anterior (`usuarios\F\anteriores\`), ejecuta el `Instalar.bat` DEL
PAQUETE con `--raiz <lab>\raices\F --usuario <lab>\usuarios\F --sin-escritorio` (y `DDCOOP_SIN_PAUSA=1`) y juega la mision de
e2e_h5b: Ana = la App de SRC en el conductor + juego P (`e2e_h4\estados\ruinas-casi-completa`); Beto = OTRO PROCESO
(`Beto\`, `e2e_paquete_beto.exe`) que carga `DDCoop.App.Logica.dll` y todo lo demas de `app\` del paquete
(`AssemblyLoadContext.Resolving`; compilado sin copiar la logica ni `.deps.json`; si la logica no sale del paquete, se niega)
con la configuracion que dejo su instalador (solo se le cambia nombre, ventana del juego fuera de la pantalla, semilla y
superposicion) + juego F, que recibe la campana por trasplante. El conductor habla con el por su entrada/salida (lineas
`L <EVT>`, `I <indicador>`, `J <estado>`, `R <id> ...`; la vista va en JSON). Comprueba lo de e2e_h5b (a-i) y ademas: (p) el
instalador y la App del paquete (lógica, demonio, agente y plantillas del paquete, M2 sin configurar); (n) ningun codigo
interno en TODOS los indicadores y TODA la Actividad de cada App (`CodigosInternos`), cada habilidad sobre un enemigo con su
nombre del juego en espanol comparado con una lectura APARTE de los ficheros de idioma (expresiones regulares sobre
`heroes`/`miscellaneous.string_table.xml`; la clase del enemigo, la de SU turno por `actores`), y la orden «ir» con su
direccion; (r) m1: el rango de cada heroe en la vista de las DOS Apps = el de `actores` en cada turno de combate.
El conductor escribe `raices\F\instancia.json` al ver el pid del juego de Beto (asi `lab.py estado` lo ve).

### Lo medido [MEDIDO, 16-oct-2026, hora de Ecuador]

- Linea base (17:20): `dotnet build src\DDCoop.sln -nodeReuse:false -p:UseSharedCompilation=false` 0/0;
  `dotnet test ... --no-build` 924 pasan, 5 omitidas.
- Despues, final (18:43:39): 0 avisos, 0 errores; **1012 pasan, 5 omitidas, 0 fallan** (App.Pruebas 149 -> 223,
  Demonio.Pruebas 132 -> 140, Juego.Pruebas 90 -> 96). La de los ficheros de idioma REALES lee de verdad (474 ms; no sale por
  el «si no hay juego»). Pruebas nuevas: `tests\DDCoop.App.Pruebas\PaquetePruebas.cs` (nombres del juego: cada
  entrada seguida, idioma y reserva inglesa, solo las claves que hacen falta, variante `_A`, orden base/DLC/Circus, sin
  ficheros, segundo plano, idioma del perfil, contra los ficheros REALES del dueno en solo lectura; detector de codigos;
  opciones en la preparacion; espanol que falta; instalacion del amigo: todo en su carpeta + App configurada + acceso + juego
  intacto + segunda vez sin pisar, raiz y perfil dados, sin runtime con la pagina oficial, piezas que faltan, nada dentro del
  juego, OneDrive, runtime de este PC, un .lnk de verdad), `ActividadPruebas.cs` (frases con nombres del juego, ninguna con
  codigos, ingles, direcciones, indicador y actividad con las lineas ENEMIGOS/GRUPO/SALAS, rango que se refresca),
  `JuegoRealPruebas.cs` (carpeta de plantillas a medias), `tests\DDCoop.Demonio.Pruebas\FormacionParaLaAppPruebas.cs`
  (orden del combate frente al de la partida con la formacion de verdad de e2e_h5b, cadaver y heroe sin rango, salas desde
  una sala y desde un pasillo, solo lo nuevo), `tests\DDCoop.Juego.Pruebas\OpcionesDelCooperativoPruebas.cs` (incluye la
  version 2 que el juego ignora).
- Pruebas EXISTENTES cambiadas porque fijaban el texto que el encargo declara defecto (M1/M2), con el texto viejo en un
  comentario al lado: `ActividadPruebas` (la teoria de AccionLlana: sin «(smite)» y con las ordenes sin sujeto; «Lo que no se
  reconoce» pasa a no ensenar el codigo; el relato del lider; la accion de Dismas), `LogicaPruebas` («Aplicando: IrASala
  rooSALA1» y «#1 Ana: IrASala rooSALA1»), `JuegoRealPruebas` (la frase de Junia sin «(H8)» ni «(divine_grace)»; los avisos de
  plantillas/agente; el ayudante `PiezasDelCooperativo` crea tambien los `.json`, como las plantillas de verdad). Y en
  `herramientas\e2e_h5b\Conductor\Programa.cs` la comprobacion (h): «Norman» en vez de «Norman (H8)» y «Ana (J1) …» en vez de
  «Ana (J1) (líder):» (comprueba lo mismo con las frases nuevas).
- `crear-paquete.ps1` (17:45, a `scratchpad`): 40 ficheros, 1.095.589 bytes, `revisar-paquete` BIEN: 40 entradas sin
  ningun fichero del juego (comparadas con los 15 ficheros de la raiz y de las carpetas de ejecutables), ninguna ruta de este
  PC. `Instalar.bat` desde el zip descomprimido con un juego DE PEGA (17:46): encuentra el runtime 9.0.21, dice en llano «Tu
  Darkest Dungeon es de una versión que el cooperativo no conoce…» y sale con 1.
- Primera pasada de verdad (18:07-18:12, `ejecuciones\20261016-180719-derivar`): todo BIEN (20 COMMIT identicos; 530/530
  tiradas y 1182/1182 sucesos; barreras 21 de 22 y la otra la provocada; reparacion 25,5 s; la App del paquete abrio F con SU
  agente y SUS plantillas sin configurarlas; trasplante 22,0 s; ningun codigo en 74 y 75 indicadores ni en 37 y 39 lineas de
  Actividad; rangos iguales al combate en los 32 turnos medidos, H7@1 H8@2 H1@3 H2@4 cuando la partida decia 1,2,7,8; «Beto
  (J2): Norman usa Mano de luz sobre el enemigo Defensor óseo (rango 1)», «Ana (J1) lleva al grupo a la sala de abajo») salvo
  2 FALLOS DEL CONDUCTOR, no del producto: comparaba con la ultima clase de cada enemigo (el 25 muere y pasa a `corpse_A`,
  «Cadáver»); arreglado (la clase de SU turno).
- ACEPTACION: ver el bloque «Aceptacion final» al final de 0.e.

- **Mutacion dirigida** (18:30-18:42, sin juego; cada fichero restaurado BYTE A BYTE y la solucion recompilada con
  `--no-incremental`: 0/0; las 12 copias = los ficheros de ahora por SHA-256): 12 mutantes, 12 muertos — leer una entrada de
  cada dos del XML (6 pruebas), sin reserva inglesa (7), grupo de la partida en combate (4), repetir lo ya dicho (1),
  arriba/abajo al reves (5), no leer ENEMIGOS (1), el indicador con el texto del cable (2), opciones sin mirar la version (2) y
  sin la camara (1), plantillas sin `.json` (1), instalador dentro de la carpeta del juego (1), y el detector de codigos sin los
  ids sueltos `H8`/`M25`, que SOBREVIVIA y lo mato una prueba nueva («Turno de Beto (J2): Norman (H8)»).
- **El paquete entregado** (18:44:26): `powershell -NoProfile -ExecutionPolicy Bypass -File
  herramientas\paquete-amigo\crear-paquete.ps1` -> `entregas\DDCoop-para-amigos-20261016\` (40 ficheros) y
  `entregas\DDCoop-para-amigos-20261016.zip` (1.095.833 bytes, SHA-256 `7B219142C16BD06FF9D2C7D405553A8BFBAD97ADF9089541AE235C9517402596`),
  revision BIEN; sus 40 ficheros son IDENTICOS (SHA-256) a los del paquete que paso la aceptacion
  (`herramientas\e2e_paquete\ejecuciones\20261016-181321-paquete\`).
- Al acabar (18:44:46): `lab.py huella` 51 / `e3886ab2…0b70`; `lab.py estado` A B F P Q R con `viva: false`; ningun proceso
  `Darkest`, `DDCoop.*`, `testhost` ni `e2e_*`; TCP 34333 sin escuchar; UDP 33333/34333/34334 sin nadie;
  `Get-MpThreatDetection` (solo lectura): 0 detecciones desde las 17:00.

### Incidencias de esta sesion (para el dueno)

- A las 17:57 aparte la F vieja RENOMBRANDOLA con guiones y eso rompio `lab.py estado` (para todos) hasta las 17:58:56, cuando la
  renombre a `Fsinestrenar20261005` (trampa 4).
- A las 18:04:23 el juego F se abrio con el fichero de opciones de `version` 2 (trampa 1): el juego no cargo las opciones y abrio
  a 2560 de ancho, quiza a pantalla completa en el escritorio del dueno unos 20 s hasta que su demonio lo cerro con WM_CLOSE
  [PLAUSIBLE: el registro no dice si fue a pantalla completa; nadie lo vio].
- Cuatro ayudantes de vigilancia de esta sesion (`tail -F | grep` y un bucle de PowerShell) se pararon con TaskStop o al caducar
  el monitor, que es forzar su cierre (la regla lo prohibe tambien para los propios); despues los vigias se escribieron para
  terminar solos. Ningun juego, demonio ni App se cerro a la fuerza.
- Dos intentos de la prueba (17:59 y 18:01) lanzaron juegos con Project Zomboid a pantalla completa delante (regla 7 del
  laboratorio); fallaron en el menu y se cerraron solos.

### Trampas pisadas

1. **`persist.options.json` con `"version":2` = el juego no carga NINGUNA opcion** [MEDIDO, registro del juego F 18:04:23:
   «Save: Loaded version:2, is different then current version:1 … nothing will be loaded»] y abre a su tamano (2560 de ancho
   en este PC): las plantillas no casan. La plantilla de opciones de H5c ponia 2 (latente: H5b solo probo P y Q, preparadas por
   `lab.py`; en el PC de un amigo habria fallado siempre). Ahora 1, y `OpcionesDelCooperativo` lo mira y lo corrige.
2. **MSBuild reaprovecha un `.dll` CON simbolos** aunque se pida `-p:DebugType=none`, si las fuentes no cambiaron (el del agente
   llevaba dentro `%USERPROFILE%\...\DDCoop.Agente.pdb`): `crear-paquete` compila con `--no-incremental`.
3. **`src\lib\DDModManager.Core.dll` (del Gestor de Mods) lleva la ruta de su `.pdb` en este PC** (registro CodeView «RSDS»):
   en la COPIA del paquete se cambia por el nombre del fichero solo (el original no se toca). La revision lo comprueba.
4. **`lab.py estado`/`memoria` paran con «el nombre de la raiz es una palabra de letras y digitos»** si en `raices\` hay una
   carpeta con guiones: lo rompi a las 17:57 al apartar la F vieja como `F-sin-estrenar-20261005` y lo arregle a las 17:58:56
   renombrandola `Fsinestrenar20261005` (y su perfil igual).
5. `XmlReader`: tras `Skip()` o `ReadElementContentAsString()` el lector YA esta en el nodo siguiente; con otro `Read()` se
   salta una entrada de cada dos (la prueba `Lee_cada_entrada_seguida…` lo caza).
6. **Con Project Zomboid a pantalla completa DELANTE, los juegos de la prueba no pasaron del menu** (17:59: el menu no atendio
   el clic de «Campaña»; 18:01: la captura no se parecia al menu, diferencia 159,8) [MEDIDO que coincide: Zomboid (17,6 GB)
   arranco a las 17:26 y estaba delante a 0,0-1707x1067; con el mismo agente y Zomboid DETRAS, desde las 18:04 todo entro;
   SUPUESTO el mecanismo]. Regla 7 del laboratorio: con esa sesion delante no se lanzan juegos.
7. `cmd /c` con `ProcessStartInfo.ArgumentList` escapa las comillas a la manera de C y `cmd` no lo entiende: la linea va tal
   cual en `Arguments` (`/d /c ""<bat>" args"`).
8. El `.bat` en UTF-8 SIN marca BOM (con marca, `cmd` no entiende `@echo off`) y con `chcp 65001`; CRLF. El LEEME con marca
   (Bloc de notas). Los `.ps1`, en ASCII (PowerShell 5.1).

### Lo que NO esta hecho (y por que)

- **Probado entre dos PCs** (X-8): no; el amigo se ensayo en este PC. Sin medir: un Windows con otra escala de pantalla
  (este va a 150 %, 2560x1600; el portatil del amigo, 1080p), otro idioma de Windows, un antivirus distinto, y un
  `Documents` en OneDrive (se dice y se para, sin probar en una maquina asi).
- **El acceso del escritorio** solo se probo creando un `.lnk` en una carpeta temporal (prueba) y por la opcion `--sin-escritorio`
  en e2e: el escritorio del dueno no se toco.
- **Plantillas para otro idioma o tamano (C-6)**: siguen siendo de 1280x720 y en espanol; el perfil COOPERATIVO se pone asi
  (el juego del amigo puede estar en otro idioma: el cooperativo usa su propio perfil). Si su instalacion no trae el espanol,
  se dice como arreglarlo. Pendiente: plantillas por maquina o deteccion por registro.
- **La forma de cargar el agente** en el PC de un amigo (decision del dueno): el paquete usa la de hoy (inyeccion); el LEEME
  y el instalador dicen la frase del antivirus y no tocan nada.
- **Expedicion y Sala de la ventana**: la pestana Expedicion aun ensena «sincronizando ronda 1 (Apertura): recargan J1,J2»
  (diagnostico) y «modo Normal»: fuera de lo pedido (indicador, superposicion, Actividad); seguimiento para el rediseno.
- **La direccion de la sala** («la sala de abajo») sale de las coordenadas del mapa de la partida con el mismo signo que el
  clic del mapa que el laboratorio MIDIO que acierta (`MapaDeMazmorra.DesdeLaLlama`); no se ha mirado con una captura.
- **En las dos pasadas aceptadas F ya existia**: la creo el MISMO `Instalar.bat` del paquete a las 17:59:02 (MEDIDO: «Carpeta del
  juego del cooperativo creada en «…\raices\F» desde «D:\SteamLibrary\…\DarkestDungeon» (37 carpetas enlazadas y 7 copiadas;
  tu juego no se ha tocado)», 1,6 s), entonces con la plantilla de opciones vieja (`version` 2); a las 18:07 el instalador la
  corrigio con copia («era de la versión 2 y se ha puesto en la 1…»). La creacion desde cero con la plantilla nueva solo esta
  probada sin juego (`InstalacionDelAmigoPruebas`, `La_plantilla_con_la_que_se_siembra_el_perfil_ya_cuadra`).

### Aceptacion final [MEDIDO]

`powershell -NoProfile -ExecutionPolicy Bypass -File herramientas\e2e_paquete\e2e_paquete.ps1 -Pasadas 2`, carpeta de
ejecucion `Cooperativo DD1`, de 18:13:14 a 18:22:37 -> **RESULTADO: BIEN (2 de 2 pasadas)**, codigo 0, 227 `[ok]` y 0
`[FALLO]`. Paquete probado: `herramientas\e2e_paquete\ejecuciones\20261016-181321-paquete\DDCoop-para-amigos-20261016.zip`
(40 ficheros, 1.095.833 bytes, revision BIEN).

| | pasada 1 `ejecuciones\20261016-181348-derivar` | pasada 2 `ejecuciones\20261016-181812-derivar` |
|---|---|---|
| Instalar.bat del paquete (F ya existia) | codigo 0, 0,3 s | codigo 0, 0,2 s |
| App del paquete abre F (agente y plantillas del paquete) | 4,6 s | 4,6 s |
| Trasplante a Beto | 21,9 s | 22,6 s |
| Apertura / reparacion / mision / total | 25,0 / 25,2 / 183 / 261 s | 26,2 / 25,7 / 183 / 262 s |
| Ordenes de lider / acciones de combate (J1 8, J2 8) | 4 / 16 | 4 / 16 |
| Tiradas / sucesos identicos (P frente a F) | 530/530, 1182/1182 | 530/530, 1182/1182 |
| Sin codigos (indicadores / Actividad) | Ana 74 / 37, Beto 75 / 39 | Ana 74 / 37, Beto 75 / 39 |
| Habilidades sobre enemigo con nombres del juego | 12 de 12 en cada App | 12 de 12 en cada App |
| Rangos = combate (m1) | 32 de 32 turnos-App | 32 de 32 turnos-App |

Ejemplos de lo que dijeron las Apps: «Beto (J2): Norman usa Mano de luz sobre el enemigo Defensor óseo (rango 1)», «Beto (J2):
Norman usa Mano de luz sobre el enemigo Arbalesta ósea (rango 3)», «Ana (J1): Reynauld pasa el turno», «Ana (J1) lleva al
grupo a la sala de abajo»; rangos de las dos Apps H7@1 H8@2 H1@3 H2@4 = el combate (la partida decia 1,2,7,8). Al final: el
34333 no lo abrio nadie, 0 procesos del cooperativo, ninguna instancia viva, huella real `e3886ab2…0b70` (51).

Y e2e_h5b sigue en BIEN con el BIEN endurecido (m2): `powershell -NoProfile -ExecutionPolicy Bypass -File
herramientas\e2e_h5b\e2e_h5b.ps1 -Pasadas 1`, de 18:23:14 a 18:27:47 -> **RESULTADO: BIEN (1 de 1 pasadas)**, codigo 0
(`herramientas\e2e_h5b\ejecuciones\20261016-182328-derivar`: 530/530 tiradas, 1182/1182 sucesos, reparacion 24,7 s; «el 34333 no
lo ha abierto esta prueba», «instancias del laboratorio vivas: ninguna», huella intacta). Observado en esa pasada (no visto en
las otras 4 de hoy): al acabar el combate el punto dijo «sala rooF» y no «botin abierto en rooF», asi que la lider (politica de
la prueba) se RETIRO en vez de coger el botin; la mision acabo igual en el pueblo en los dos juegos. Sin causa averiguada.

### Texto propuesto (NO aplicado) para `AGENTS.md` seccion 4, `docs\PLAN.json` y el AGENTS.md del laboratorio

> | `DDCoop.App.Logica` + `DDCoop.App` | … (lo de H5b) … **Paquete (16-oct-2026)**: acciones en llano con los nombres del
> juego (`NombresDelJuego`, lineas nuevas del demonio GRUPO/ENEMIGOS/SALAS), rango de heroe que se refresca en combate,
> plantillas y agente junto a la App sin configurar, opciones del perfil cooperativo que necesitan las plantillas
> (`OpcionesDelCooperativo`, `"version":1`). | HECHO: `herramientas\e2e_paquete\e2e_paquete.ps1 -Pasadas 2` = BIEN (Ana App
> de src + P, Beto App DEL PAQUETE + F). | `docs\DISENO-APP.md` 0.e |
> | `DDCoop.Instalador` | … `instalar` (lo que hace `Instalar.bat`: paquete, runtime, su juego, raiz y perfil en
> `%USERPROFILE%\DDCoop-Darkest`, App configurada, acceso) … | HECHO; el paquete: `herramientas\paquete-amigo\crear-paquete.ps1`
> -> `entregas\DDCoop-para-amigos-<fecha>\` y su `.zip`. | `docs\DISENO-APP.md` 0.e |
>
> Y en la linea de la solucion entera: 1012 pruebas, 5 omitidas (las de juego real).

`docs\PLAN.json`, paquete **A5p**, campo `estado` propuesto: «HECHO 2026-10-16 (docs\DISENO-APP.md 0.e): crear-paquete.ps1 deja
entregas\DDCoop-para-amigos-<fecha>\ y su .zip (App, demonio, agente, plantillas, instalador, LEEME, Instalar.bat; sin
ficheros del juego ni rutas de este PC: revisar-paquete.ps1); Instalar.bat -> DDCoop.Instalador instalar; aceptacion
herramientas\e2e_paquete\e2e_paquete.ps1 -Pasadas 2 = BIEN 2 de 2 (18:13-18:22). Arreglados los defectos de A5b: M1
(codigos internos), M2 (agente y plantillas junto a la App), m1 (rango en combate), m2 (BIEN de e2e_h5b). SIN HACER: X-8
(dos PCs), C-6 (plantillas por maquina), forma de cargar el agente (decision del dueno).» Y en **A5b**, al final del
`estado`: «Defectos M1, M2, m1 y m2 ARREGLADOS el 16-oct-2026 (A5p, docs\DISENO-APP.md 0.e).»

Para el `AGENTS.md` del LABORATORIO (lo aplica el orquestador, regla 14): en «Identificadores», fila Instancias, anadir «F
(amigo simulado de `..\Cooperativo DD1\herramientas\e2e_paquete`: su raiz y su perfil los crea el `Instalar.bat` del paquete
para amigos desde la instalacion real, en solo lectura; la abre la App DEL PAQUETE; el conductor escribe
`raices\F\instancia.json` al lanzarla). La F vieja del 05-oct (sin estrenar, de la tanda C-H de `lab.py raiz`) esta
apartada, RENOMBRADA, en `raices\Fsinestrenar20261005` y `usuarios\Fsinestrenar20261005`.»; y en «Trampas» una nueva: «`lab.py
estado` y `lab.py memoria` recorren `raices\` y paran con «el nombre de la raiz es una palabra de letras y digitos» si hay una
carpeta con guiones: nada apartado ahi dentro con un nombre asi (MEDIDO 16-oct-2026 17:58).» Y en la regla 7: «con Project
Zomboid a pantalla completa delante, los juegos del cooperativo no pasaron del menu (16-oct-2026 17:59 y 18:01): no lanzar con
esa ventana delante».


**Estado: HECHO y acreditado en el juego real** (lo que falta, en «Lo que NO esta hecho»). Encargo: quitar la negativa
de la App a lanzar el juego real, que lo lance por el camino del producto (preparar raiz espejo y perfil, pasar las
`--juego-*` a su demonio, estados reales en lenguaje llano), nombres y clases reales de los heroes desde el juego,
superposicion pegada a la ventana del juego, y una aceptacion nueva de extremo a extremo con DOS Apps y los juegos P y Q.
Originales de lo pisado: `respaldos\h5b-20261016\` (con su ruta relativa). Nada borrado.

### Que hace ahora la App con el juego real (para retomar)

| Pieza | Donde | Que hace |
|---|---|---|
| Preparar el juego | `src\DDCoop.App.Logica\PreparacionDelJuego.cs` (`RutasDelJuego`, `EntornoDelJuego`, `JuegoPreparado`, `PreparacionDelJuego.Comprobar/Preparar`) | Antes de abrir: B-2 (Documentos redirigidos), raiz espejo (si falta la CREA desde la carpeta del juego con `Instalacion.CrearRaizEspejo`: solo lee el juego), version conocida (`Compilaciones`), perfil cooperativo (`Instalacion.PrepararUsuario`, 1280x720), plantillas y agente. Nunca borra ni pisa: lo que existe se deja. Cada problema es una frase con su arreglo («No encuentro el juego en «…»: falta «_windowsnosteam\win64\Darkest.exe»…», «Tus Documentos de Windows no están en tu carpeta de usuario (… OneDrive …). Arreglo: …»). |
| Rutas por defecto | `AppCooperativa.RutasDelJuego` (`AppCooperativa.cs`) | Raiz `<datos>\juego\raiz-espejo`, perfil `<datos>\usuario-coop`, plantillas `plantillas\` junto a la App, agente `agente\DDCoop.Agente.dll` junto al demonio; todo configurable en `app.json` (`RaizEspejo`, `UsuarioDelJuego`, `Plantillas`, `AgenteDll`, `VentanaDelJuego` «x,y», `SemillaDelJuego`; `Carpetas.cs`). |
| Crear / unirse | `AppCooperativa.Crear/Unirse` -> `AntesDelJuegoReal` -> `PrepararJuego` | Si algo falta, NO lanza nada y devuelve las frases. El anfitrion necesita una campana en su perfil («No hay ninguna campaña en tu partida cooperativa (…). Importa una copia … en la pestaña Campaña»). |
| Plan del demonio | `PlanDeSesion` (`EntrarEnLaCampana`, `VentanaDelJuego`, `SemillaDelJuego`), `ArgumentosDelDemonio.Construir` | `--juego-raiz --juego-usuario --juego-plantillas --juego-agente`; el anfitrion `--juego-entrar`; `--juego-ventana x,y` y `--juego-semilla n` si se configuran. Sin `--perfil` (el demonio usa la ranura 1 del perfil). |
| Sin negativa | `SesionDeLaApp.Arrancar` | Quitada `PermitirJuegoReal` y su negativa; lo que impide lanzar es un plan incompleto, dicho en llano. |
| Estados del juego en la vista | `EstadoDeLaSala.cs` (lineas JUEGO_LANZANDO/LANZADO/DENTRO/RELANZADO/CERRADO/NO_LANZADO, JUEGO), `VistaDeLaSala` (`EstadoDelJuego JuegoReal`, `PidDelJuego`, `ProblemaDelJuego`, `JuegoEntraAlAbrir`, `MotivoDeSincronizacion`) | Indicador: «Abriendo tu juego… (tarda hasta un minuto)», «Tu juego está abierto: entrando en la campaña…» (anfitrion) / «… (en el menú): conectando con el anfitrión…» (quien se une), «Esperando a que se una alguien (pásale tu dirección)», «Recibiendo la partida del anfitrión: tu juego la está cargando…», «Esperando a que carguen: Beto», «En la mazmorra», «Reparando: los juegos recargan la partida para volver a coincidir…», «No se pudo abrir tu juego (mira la pestaña Actividad)». Actividad: «Abriendo tu Darkest Dungeon…», «Tu juego está abierto, con el mod dentro (5 s).», «Tu juego ha entrado en la campaña (17 s).», «Tu juego ya tiene la partida del anfitrión…», «Reparado: …». Fallos al abrir: `Textos.JuegoNoLanzado` (Documentos, version, raiz, plantillas, agente/antivirus, menu a tiempo). |
| Nombres reales | Demonio: orden `heroes` -> `EVT HEROES lista=…` (SIN cambios de forma) + linea NUEVA `EVT GRUPO heroes=1,2,7,8` (`Programa.LineaDeGrupo`, `JuegoReal.GrupoAsync`: `raid/party/heroes` de la partida). App: los pide sola (`SesionDeLaApp.DebePedirHeroes`: tras JUEGO_DENTRO, tras PERFIL_INSTALADO con juego real y al abrirse la expedicion); `Vista.Heroes` = solo el GRUPO, en su orden y con su rango (el plantel de una campana de verdad tiene muchos mas). Reparto y Actividad usan esos nombres. |
| Ordenes del lider | `OrdenesDelLider.Para` | Anadidas al FINAL (los indices de antes no cambian): en `FinDeCombate` «Recoger el botín», «Dar la misión por cumplida», «Retirarse de la misión»; en `Reposo` «Recoger el botín». Medido: el juego real deja el botin abierto en `FinDeCombate`. |
| Superposicion pegada al juego | `src\DDCoop.App.Logica\VentanaDeJuego.cs` (`AreaDeJuego(pid)` por `EnumWindows`/`GetClientRect`, solo mira; `PosicionDeLaSuperposicion`), `Superposicion.Seguir`, `VentanaPrincipal.SeguirAlJuego` (temporizador de 500 ms) | Arriba a la DERECHA del area de juego, margen 12 px (arriba en el centro esta la barra de la antorcha y arriba a la izquierda el objetivo: capturas de `herramientas\e2e_h4\medir\capturas\`); la sigue si se mueve; se esconde si el juego esta minimizado o reiniciandose; sin juego, arriba en el centro de la pantalla como antes. |
| Ventana | `PestanaSala.cs` | Opcion «Juego real» ACTIVADA, la carpeta de Darkest Dungeon (vacia = Steam) y boton «Comprobar el juego real» (solo mira). Cambio funcional minimo: el diseno visual nuevo sigue fuera de alcance (lienzo sin aprobar). |

### Aceptacion: `herramientas\e2e_h5b\e2e_h5b.ps1` (SUSTITUYE a la de cuatro instancias de A5)

```
powershell -NoProfile -ExecutionPolicy Bypass -File herramientas\e2e_h5b\e2e_h5b.ps1 -Pasadas 2
  opciones: -Fallo derivar|ninguno (derivar), -EnOrden <n> (2), -SinCompilar, -Laboratorio <carpeta>, -EsperaMinutos <m> (90)
```

Compila la solucion (Debug), el conductor (`herramientas\e2e_h5b\Conductor\`, fuera de la solucion) y el agente en
Release a `herramientas\e2e_h5b\agente-compilado` (NUNCA al `bin\Release` de `src`, que puede tener cargado el
laboratorio) y copia este a `herramientas\e2e_h5b\agente`. Cada pasada, en `herramientas\e2e_h5b\ejecuciones\<sello>-<fallo>\`:
DOS `AppCooperativa` SIN VENTANA (Ana anfitriona y LIDER en P, Beto en Q) con sus demonios; los juegos los abre LA APP
(su demonio con `--juego-*`, ventana en `-window_pos 6000 200`, semilla 12345); P arranca con
`herramientas\e2e_h4\estados\ruinas-casi-completa` (Patrulla corta de Ruinas, grupo en rooC) y Q con `pueblo-semana1`
(le llega la de Ana por trasplante). La App de Ana reparte (equitativo BG3), pasa el testigo a J1 y abre; la lider decide
POR SU APP (`DarOrdenDeLider` con `OrdenesDelLider`): `ir rooF` -> escombros `obstaculo pala` (orden 2: basura en el
`rules` de Beto por la consola de SU App -> desincronizacion cantada y reparada) -> COMBATE (cada heroe lo juega su
duenio EN SU JUEGO por eventos de SDL, politica de e2e_h3) -> `botin coger` -> `fin` -> pueblo. Comprueba: (a) mismos
COMMIT, cada accion de su duenio, heroes de los dos en combate; (b) tiradas y sucesos de los registros de los dos juegos;
(c) barreras iguales; (d) los dos acaban en el pueblo; (e) desincronizacion provocada cantada y reparada; (f) nada vivo y
huella real; (g) lo que dijo el indicador de cada App y los estados del juego; (h) nombres REALES en la vista de cada
App (contra `estado_partida.py` del laboratorio, otra implementacion) y lo que hizo el otro contado con esos nombres;
(i) la ventana real del juego y donde iria la superposicion. Antes de cada juego: `lab.py memoria` + `lab.py estado`
(otra instancia viva = esperar y mirar cada 2 min). El conductor escribe la ficha `raices\<P|Q>\instancia.json` al
saber el pid (como e2e_h3/e2e_h4): sin ella `lab.py estado` no ve los juegos que abre la App.

### Lo medido [MEDIDO, 16-oct-2026, hora de Ecuador]

- Linea base: `dotnet test src\DDCoop.sln ... --no-build` -> 875 pasan, 5 omitidas (15:59).
- Despues: `dotnet build src\DDCoop.sln -nodeReuse:false -p:UseSharedCompilation=false` -> 0 avisos, 0 errores;
  `dotnet test src\DDCoop.sln -nodeReuse:false -p:UseSharedCompilation=false --no-build` -> **924 pasan, 5 omitidas, 0
  fallan** (16:37; App.Pruebas 102 -> 149, Demonio.Pruebas 130 -> 132). Pruebas nuevas: `tests\DDCoop.App.Pruebas\JuegoRealPruebas.cs`
  (preparar contra un juego DE PEGA sin tocarlo y sin pisar nada la segunda vez; comprobar sin crear; OneDrive; version
  desconocida; sin juego ni Steam; Steam lo encuentra; carpeta sin ejecutable; faltan plantillas y agente; raiz dentro
  del juego; raiz incompleta sin borrar; carpetas prohibidas; argumentos `--juego-*`; estados e indicador del anfitrion y
  de quien se une; heroes por GRUPO; actividad con el nombre real; reparando/reparado; fallo al abrir y su arreglo;
  `heroes` fallida sin alarma; pantalla en llano; cuando se piden los heroes; rutas por defecto; planes; sin juego no
  lanza; anfitrion sin campana; opciones del lider; posicion y seguimiento de la superposicion) y
  `tests\DDCoop.Demonio.Pruebas\HeroesYGrupoPruebas.cs` (forma de HEROES intacta; GRUPO de una partida real).
- **Primera pasada de `e2e_h5b.ps1 -Pasadas 1` (16:30:50, `ejecuciones\20261016-163050-derivar`) = RESULTADO: BIEN (1 de
  1)**, 354 s: el juego de Ana abierto por su App en 5,5 s y dentro en 16,9 s; Beto por trasplante en 24,4 s; apertura
  27,9 s; 4 ordenes de lider por la App (`IrASala rooF | Obstaculo pala | Botin coger | FinDeMision`) y 16 acciones de
  combate (J1 8, J2 8); 20 COMMIT identicos; barreras iguales 21 de 22 (la otra, la provocada); reparacion 30,2 s;
  530/530 tiradas y 1182/1182 sucesos identicos; los dos en el pueblo (`Quest reward`); vista de las dos Apps con
  H1=Reynauld H2=Dismas H7=Bossard H8=Norman (= `estado_partida.py`); Ana ve «Beto (J2): Norman (H8) usa una habilidad
  (gods_hand) sobre un enemigo» y Beto ve «Ana (J1): Reynauld (H1) pasa el turno»; las dos ventanas de juego en
  {6000,200,1280x720} y la superposicion iria en (6808,212); demonios con codigo 0, `JUEGO_CERRADO ok=si`, sin ERROR;
  ninguna instancia viva; huella real `e3886ab2...0b70` (51). Defecto visto en esa pasada y CORREGIDO: la App de Beto
  decia «entrando en la campaña» mientras abria su juego (no entra: espera la partida) -> `JuegoEntraAlAbrir` y prueba
  `Mientras_se_abre_el_juego_el_anfitrion_entra_y_quien_se_une_espera_en_el_menu`.
- **ACEPTACION FINAL** (con el arreglo anterior ya compilado): `powershell -NoProfile -ExecutionPolicy Bypass -File
  herramientas\e2e_h5b\e2e_h5b.ps1 -Pasadas 2`, carpeta de ejecucion `Cooperativo DD1`, de 16:38:13 a 16:49:26 ->
  **RESULTADO: BIEN (2 de 2 pasadas)**, codigo de salida 0, 0 lineas FALLO y 183 `[ok]`:
  - pasada 1 `ejecuciones\20261016-163830-derivar`: 374 s, apertura 27,1 s, reparacion 27,4 s, mision 283 s, 4 ordenes
    de lider, 16 acciones de combate, tiradas 530/530 y sucesos 1182/1182 identicos; trasplante de Beto 26,6 s;
  - pasada 2 `ejecuciones\20261016-164447-derivar`: 275 s, apertura 26,1 s, reparacion 26,9 s, mision 194 s, 4 ordenes
    de lider, 16 acciones de combate, tiradas 530/530 y sucesos 1182/1182; trasplante 22,7 s;
  - en las dos: nombres reales H1=Reynauld H2=Dismas H7=Bossard H8=Norman en las dos Apps (= `estado_partida.py`); «Beto
    (J2): Norman (H8) usa una habilidad (gods_hand) sobre un enemigo» en la App de Ana y «Ana (J1): Reynauld (H1) pasa el
    turno» en la de Beto (8 de 8 acciones del otro con nombre real en cada una); la App de Beto dijo «Tu juego está
    abierto (en el menú): conectando con el anfitrión…»; las dos dijeron «Reparando: …»; ventanas de juego
    {6000,200,1280x720}, superposicion en (6808,212); demonios con codigo 0 y `JUEGO_CERRADO ok=si`.
  - Despues (16:49:48): `lab.py memoria` -> `instancias_vivas: []`; `lab.py huella` -> 51 ficheros,
    `e3886ab2bee39fbb420589b184a5e89fe8c19f5901717e7115b2a12618a50b70`; ningun proceso `Darkest`, `DDCoop.*` ni
    `e2e_h5b*`; TCP 34333 sin escuchar; UDP 33333/34333/34334 sin nadie; `Get-MpThreatDetection` (solo lectura): 0
    detecciones desde las 15:00 (la ultima, la del 05-oct).
- **Mutacion dirigida** (16:50, sin juego; restaurado y recompilado despues, `cmp` igual): 5 mutantes, 5 muertos —
  no pedir `heroes` tras PERFIL_INSTALADO (`Quien_se_une_los_pide…`), ignorar GRUPO (`Los_heroes_del_juego_van_por_su_grupo…`),
  quitar la comprobacion B-2 (`Documentos_redirigidos…`), superposicion a la izquierda (2 pruebas), preparar con una
  version desconocida (`Una_version_del_juego_que_no_se_conoce…`).
- Despues de restaurar (16:51): `dotnet build` 0 avisos / 0 errores; `dotnet test` 924 pasan, 5 omitidas, 0 fallan.
- NO hecho: revision independiente en contexto limpio del diff (este agente no puede lanzar otro); la pide el orquestador.

### Trampas pisadas en H5b

1. `CarpetasProhibidas.EsLaMismaODentro(ruta, carpeta)` = «ruta esta dentro de carpeta»: el orden importa (lo tenia al
   reves; lo cazo la lectura antes de probar).
2. El `app.log` de la App esta abierto para escribir: leerlo con `File.ReadAllText` falla; abrirlo con
   `FileShare.ReadWrite | FileShare.Delete`.
3. La linea `EVT HEROES lista="…"` NO se toca: el modo manual la lee con `^EVT HEROES lista="(.*)"$`
   (`herramientas\e2e_h3\Conductor\Manual.cs:537`). El grupo va en una linea APARTE (`EVT GRUPO`).
4. La orden `heroes` bloquea la consola del demonio mientras la cola del juego esta ocupada (p. ej. recargando): por eso
   la App solo la pide en tres momentos y una `JUEGO_ORDEN_FALLIDA orden=heroes` es un aviso informativo, no un error.
5. Con el juego real, quien se une pasa VARIAS veces por «cargando la partida» (al llegar, en la apertura y en cada
   reparacion: medido `Ninguno -> Abriendo -> EnMenu -> CargandoPartida -> Dentro -> CargandoPartida -> Dentro ->
   CargandoPartida -> Dentro -> Cerrado`): no comparar la secuencia exacta.
6. `lab.py estado` solo ve un juego si tiene su ficha `raices\<n>\instancia.json`: los que abre la App no la escriben
   (no es cosa del producto); la escribe el conductor de la prueba al ver `JUEGO_LANZADO`/`JUEGO_RELANZADO`.
7. [SUPUESTO, precaucion] El conductor se declara consciente de los PPP (`SetProcessDPIAware`, como la App WinForms
   `SystemAware`) para medir ventanas en pixeles de verdad; no se ha visto fallar sin ello.
8. Al salir con el juego real, la App espera hasta 150 s (`AppCooperativa.PlazoDeSalidaConJuego`): el demonio cierra el
   juego con WM_CLOSE y espera hasta 30 s, y a mitad de un trasplante antes espera al relanzamiento.

### Lo que NO esta hecho (y por que)

- **Saltar aserciones**: en vanilla no salen (la unica medida es con los 229 mods del dueno, X-4, que necesita su visto
  bueno) y hoy solo se detectan por imagen. Sin una asercion que reproducir no hay prueba: queda para X-4.
- **Plantillas generadas por maquina / deteccion por registro (C-6)**: el juego real sigue necesitando las plantillas
  del laboratorio (1280x720, espanol). En el PC de un amigo tendran que ir en el paquete (fuera de alcance).
- **Crear una raiz espejo desde la instalacion REAL del dueno** no se ha ejecutado (la prueba usa las raices P y Q del
  laboratorio; las pruebas sin juego usan un juego de pega). Es el mismo `Instalacion.CrearRaizEspejo` que usa
  `lab.py raiz`; no se ha hecho aqui porque dejaria otra carpeta con enlaces a `D:\SteamLibrary\...\DarkestDungeon` fuera
  del laboratorio (un borrado recursivo futuro podria atravesarlos).
- **La superposicion mostrada de verdad encima de un juego visible**: no se ha abierto ninguna ventana en el escritorio
  del dueno. Medido: que `VentanaDeJuego.AreaDeJuego` encuentra la ventana real del juego (1280x720 en 6000,200) y la
  posicion calculada cae dentro; la ventana `Superposicion` se mueve ahi en una prueba STA sin mostrarse.
- **La ventana de la App abierta a mano con el juego real** (`Program.Main` -> Sala -> «Juego real»): no probada a mano;
  la logica que usa es la misma que acredita `e2e_h5b`.
- **Diseno visual** (`/design`, lienzo sin aprobar), **paquete para un amigo**, **boton en el menu del juego**, **forma de
  cargar el agente en otro PC** y **pueblo cooperativo**: fuera de alcance de este encargo.
- **Plazos y caida de un jugador del lienzo** (CONTINUAR 3.2): sin tocar.

### Texto propuesto (NO aplicado) para `AGENTS.md` seccion 4 y `docs\PLAN.json`

> | `DDCoop.App.Logica` + `DDCoop.App` | … (lo de H5c) … **H5b (16-oct-2026): la App ABRE el juego real** (prepara raiz
> espejo y perfil, comprueba Documentos redirigidos y la version, pasa `--juego-*` a su demonio; estados del juego en
> llano; nombres reales de los heroes por las lineas HEROES + GRUPO; superposicion pegada a la ventana del juego). |
> HECHO: `herramientas\e2e_h5b\e2e_h5b.ps1 -Pasadas 2` = BIEN (dos Apps sin ventana con P y Q). Sin hacer: aserciones
> (X-4), plantillas por maquina (C-6), paquete para amigos. | `docs\DISENO-APP.md` 0.d |
>
> Y en la linea de la solucion entera: 924 pruebas, 5 omitidas (las de juego real).

`docs\PLAN.json`, paquete A5 (o uno nuevo «H5b»), campo `estado` propuesto: «H5b HECHA 2026-10-16 (docs\DISENO-APP.md
0.d): la App prepara y abre el juego real por su demonio, estados en llano, nombres reales (HEROES+GRUPO), superposicion
pegada al juego; aceptacion herramientas\e2e_h5b\e2e_h5b.ps1 -Pasadas 2 = BIEN (sustituye a la de cuatro instancias por
la regla de memoria). SIN HACER: aserciones (X-4), plantillas por maquina (C-6), X-8 con un amigo, paquete.»

## 0.c H5c (2026-10-16): nombres de jugador, actividad en vivo, unirse a un amigo e instalador

**HECHO SIN JUEGO el 2026-10-16** (ni lab.py, ni `Darkest.exe`, ni Steam escrito, ni red fuera de 127.0.0.1). Cuatro
cosas que pidio el dueno. Para otra IA que retome: lee esta seccion y las 1-7; lo tocado esta abajo con `archivo:linea`.

### Que se hizo (las 4 cosas)

1. **Nombres de jugador.** El protocolo YA llevaba el nombre en el saludo: `MsjHola.Nombre`
   (`src\DDCoop.Nucleo\Protocolo\Mensajes0Sesion.cs:23`), que el Guardian replica a todos por el diario
   (`MaquinaDeMiembros` de alta; `ServicioSesion` lo pone en la presencia, `:1130,:1143`). **NO hizo falta tocar el
   contrato de Nucleo** (sus 443 pruebas siguen verdes). Lo que faltaba era ENSENARLO en todas partes con la etiqueta
   fija J1..J4 que el dueno pidio: `JugadorEnSala.Etiqueta` = «Ana (J1)» (`VistaDeLaSala.cs`) ya estaba en el
   Reparto; ahora el INDICADOR de turno usa `VistaDeLaSala.EtiquetaDe(id)` («Turno de Beto (J2): …», «Esperando a
   Beto (J2): …») y los heroes se dicen con nombre o «Héroe 7» en vez del id crudo (`VistaDeLaSala.NombreDeHeroe`,
   antes devolvia «H7»). El panel de actividad (abajo) tambien lleva la etiqueta.
2. **Panel de actividad en vivo (pestana nueva «Actividad»).** `src\DDCoop.App\PestanaActividad.cs`: el indicador
   grande; UNA FILA POR JUGADOR con su color, su etiqueta y lo que hace AHORA (`VistaDeLaSala.QueHace`); y el RELATO
   en lenguaje llano de lo que ha pasado (lo ultimo arriba). El relato lo arma el reductor
   (`EstadoDeLaSala.cs`, lista `_actividad` -> `VistaDeLaSala.Actividad`) desde las lineas EVT que el demonio YA emite
   (COMMIT, JUGADOR_ADMITIDO/PERDIDO, EXPEDICION, LIDER, REPARACION, DESINCRONIZACION, EXPEDICION_DETENIDA,
   PERFIL_CARGANDO/CONFIRMADO). La accion de cada COMMIT se traduce con `Textos.AccionLlana` (p. ej. `Habilidad H7
   duelist_advance#2 -> M3@1` -> «Dismas (H7) usa una habilidad (duelist_advance) sobre un enemigo»; `IrASala rooB` ->
   «el grupo avanza a otra sala»), con los heroes por su nombre, nunca por id. **No hizo falta anadir ningun evento al
   demonio:** todo salia de las lineas EVT existentes (gramatica de `AccionIncursion.Describir`,
   `DDCoop.Nucleo\Protocolo\TiposComunes.cs:838`).
3. **Conexion «unirse a un amigo» (pestana Sala).** Tres formas: (a) **conectar por IP o CODIGO CORTO**
   (`CodigoCorto`, en `DescubrimientoLan.cs`: empaqueta ipv4:puerto en 10 letras Base32 de Crockford; `ADireccion`
   acepta ip:puerto o codigo); (b) **buscar en la red local** por difusion UDP: el anfitrion ANUNCIA cada ~1,5 s
   mientras la sala esta abierta y PARA al embarcar o cerrar (`GestorDeDescubrimiento.DebeAnunciar`), los invitados
   escuchan y ven la lista; (c) la de siempre (Unirse por ip:puerto). **Puerto del descubrimiento: UDP 34334**
   (`Descubrimiento.PuertoDescubrimiento`), distinto del TCP 34333 del cooperativo y del UDP 33333 del juego
   [MEDIDO 2026-10-16: 34333 y 34334 libres en TCP y UDP; 33333 UDP lo tenia otro servicio del PC, no se toca].
   El anuncio es una linea UTF-8 con cabecera magica `DDCOOP-DESCUBRIR` y version (un paquete ajeno se descarta).
   Piezas: `AnunciadorDePartida`, `BuscadorDePartidas`, `Descubrimiento`, `AnuncioDePartida` (todo en
   `src\DDCoop.App.Logica\DescubrimientoLan.cs`); UI en `PestanaSala.cs`. La ventana solo abre sockets cuando NO esta
   en modo prueba (`GestorDeDescubrimiento.Activo = !SinActivar`, como la superposicion): las pruebas de ventana no
   abren red.
4. **Instalador / paquete para un amigo.** Consola `src\DDCoop.Instalador\` (nuevo proyecto en la solucion). Ordenes:
   - `detectar`: encuentra SOLO el juego — `LocalizadorDeSteam` (`src\DDCoop.Juego\LocalizadorDeSteam.cs`) lee
     `HKCU\Software\Valve\Steam\SteamPath` (si no, `HKLM\...\Valve\Steam\InstallPath`), luego todas las bibliotecas de
     `steamapps\libraryfolders.vdf` (formato nuevo y viejo), y busca `steamapps\common\DarkestDungeon`. SOLO LEE.
   - `preparar [--juego <ruta>] [--datos <carpeta>] [--paquete <carpeta>]`: `PreparacionCooperativa.Preparar`
     (`src\DDCoop.Juego\PreparacionCooperativa.cs`) crea la RAIZ ESPEJO y el PERFIL cooperativo desde SU copia del
     juego (reutiliza `Instalacion.CrearRaizEspejo`/`PrepararUsuario`), deja un LEEME honesto y un lanzador, y
     comprueba que App+demonio estan en el paquete. **NO reparte ficheros del juego** (usa los del amigo). Nunca
     borra: si la raiz o el perfil ya existen, los deja.
   - `red anunciar|buscar`: arnes del descubrimiento para la prueba de dos procesos en loopback.
   - **LIMITE DURO cumplido:** el instalador NO oculta, evade ni desactiva el antivirus, NO anade excepciones y NO
     ofusca nada. El unico aviso es honesto (`PreparacionCooperativa.AvisoAntivirus`): «…puede avisar… es por CÓMO se
     carga el mod… este preparador NO desactiva tu antivirus, NO añade excepciones y NO oculta nada…».

### Como se probo [MEDIDO]

- `dotnet test src\DDCoop.sln -nodeReuse:false -p:UseSharedCompilation=false` -> **875 pasan, 5 omitidas, 0 fallan**
  (linea base 832/5: +43; App.Pruebas 66->102, Juego.Pruebas 83->90). Pruebas nuevas:
  `tests\DDCoop.App.Pruebas\DescubrimientoPruebas.cs` (serializacion, codigo corto, vuelta anunciar->buscar en
  127.0.0.1 con puerto efimero, caducidad con reloj de pega, `DebeAnunciar`/`Desde`), `ActividadPruebas.cs`
  (AccionLlana, relato, etiqueta J1..J4, QueHace), `tests\DDCoop.Juego.Pruebas\LocalizadorYPreparacionPruebas.cs`
  (vdf nuevo/viejo, candidatas, deteccion real SOLO LECTURA, preparar contra juego sintetico).
- `powershell -NoProfile -ExecutionPolicy Bypass -File herramientas\e2e_descubrimiento\e2e_descubrimiento.ps1` ->
  **RESULTADO: BIEN** (dos PROCESOS en 127.0.0.1:34334: el buscador ve la partida del anunciador con su direccion,
  nombre y 2/4 jugadores). No abre el 34333 ni 0.0.0.0; no toca el cortafuegos.
- Deteccion del juego en ESTE PC en SOLO LECTURA: `DDCoop.Instalador.exe detectar` -> leyo el registro
  (`c:\program files (x86)\steam`), el `.vdf`, y encontro `D:\SteamLibrary\steamapps\common\DarkestDungeon` (la ruta
  de la regla 1 del AGENTS.md), sin crear nada.
- Tras las pruebas: nada escuchando en 34333/34334 (TCP ni UDP) [MEDIDO con Get-NetTCPConnection/Get-NetUDPEndpoint].

### Contrato (que se anadio y por que)

- **Al cable del demonio / Nucleo: NADA.** El nombre ya viajaba en `MsjHola`; la actividad sale de las lineas EVT
  existentes. Decision deliberada para no tocar las 443 pruebas de Nucleo ni el demonio (otro agente trabaja en el).
- **Puerto nuevo de PLATAFORMA (no del cable del cooperativo): UDP 34334** para el descubrimiento. Documentado aqui y
  en `Descubrimiento.PuertoDescubrimiento`. No reemplaza ni abre el 34333.
- Vista (`DDCoop.App.Logica`, aditivo): `VistaDeLaSala.Actividad`, `EtiquetaDe`, `QueHace`; `ActividadDeSala`,
  `ClaseDeActividad`. `NombreDeHeroe` ahora dice «Héroe N» en vez del id (cambio de texto; se actualizaron 4
  aserciones de pruebas que fijaban «H7»/«H9»).

### Defectos y riesgos conocidos

- **Difusion real sin medir.** El anuncio se mando/recibio SOLO en 127.0.0.1 (dos procesos). En una LAN o ZeroTier de
  verdad, el `BuscadorDePartidas` escucha en `IPAddress.Any:34334`: **Windows puede preguntar por el cortafuegos la
  primera vez** (es decision de la persona; la App no lo toca). La difusion global `255.255.255.255` puede no cruzar
  ZeroTier segun su configuracion; queda por medir con dos PCs reales (parte de X-8). Mitigacion ya puesta: ademas de
  la difusion se manda al bucle, y siempre existe «conectar por IP o codigo».
- **Nombres de habilidad sin traducir.** `AccionLlana` dice «una habilidad (duelist_advance)»: el id interno entre
  parentesis. Nombres del mundo real de las habilidades llegarian del juego real (como los de heroe via `EVT HEROES`);
  sin juego no hay tabla. No es un error: es lo que hay sin el juego.
- **Instalador (c) «dejar listo para ejecutar».** Prepara la raiz espejo y el perfil cooperativo y deja App+demonio y
  un `.bat`, pero NO conecta aun esa raiz con la App para lanzar el juego real (eso es H5b, la App se niega a lanzarlo).
  Hoy el amigo juega «sin juego» o con el «juego de mentira»; cuando H5b aterrice, la raiz y el perfil ya estaran.
- **Dos Apps/buscadores en un PC:** el buscador usa `ReuseAddress`; probado con un buscador. Varios a la vez en el
  mismo PC no medido.

### Como retomar

- Lo de red real (difusion LAN/ZeroTier, cortafuegos, dos PCs) va con X-8 (un amigo por ZeroTier) y necesita medir
  fuera del bucle. Para la prueba rapida en una maquina: `herramientas\e2e_descubrimiento\e2e_descubrimiento.ps1`.
- La App NO se ha abierto a mano (para no sacar ventanas en el escritorio del dueno): la ventana se ejecuta entera
  fuera de pantalla en `VentanaPruebas` (7 pestanas, incluida Actividad). `Program.Main` de la App sin probar a mano.
- Lo que falta de las 4 cosas: ver «Defectos y riesgos» (difusion real, nombres de habilidad del juego, enganche
  raiz->App de H5b).

## 0. Estado y como retomar

**H5a HECHO el 2026-10-06 hacia las 20:10, sin lanzar el juego ni una vez** (ni lab.py, ni `DDCOOP_PRUEBAS_CON_JUEGO`,
ni ningun `Darkest.exe`; nada de Steam ni de la campana real). El encargo llego CORTADO (terminaba en «NO toques `»):
el alcance se tomo de A5 en `docs\PLAN.json` y de ARQUITECTURA-v2 (3.2, seccion 6 y C-6/C-7/B-2). Como en H4a, NO se
han tocado `AGENTS.md` ni `docs\PLAN.json`: el texto propuesto va en la seccion 10.

- **Medido** `[MEDIDO sin juego]`:
  - `dotnet build src\DDCoop.sln -nodeReuse:false -p:UseSharedCompilation=false` → 0 avisos, 0 errores.
  - `dotnet test src\DDCoop.sln -nodeReuse:false -p:UseSharedCompilation=false --no-build` → **773 pasan, 5 omitidas
    (las de juego real), 0 fallan** (linea base 707/5: +66, todas de `DDCoop.App.Pruebas`). No empeora nada.
  - `powershell -NoProfile -ExecutionPolicy Bypass -File herramientas\e2e_h5a\e2e_h5a.ps1` → **RESULTADO: BIEN**
    (pasadas 20:07 y 20:08; ~10 s de pruebas): 4 jugadores con el juego de mentira, mision entera, y paridad +
    campana importada sin juego; ningun demonio vivo despues, el 34333 sin abrir, ningun `Darkest` lanzado.
  - Capturas de la ventana EN VIVO (enganchada a demonios de verdad, dibujada fuera de la pantalla y sin coger el
    foco): `herramientas\e2e_h5a\ejecuciones\<fecha>\capturas\*.png` (sala con 4 jugadores, reparto BG3 en 4
    columnas, indicador «LIDERAS…», superposicion, fin de mision, rechazo por paridad).
- [Historico: H5b ya esta hecho, ver 0.d.] Entonces la App construia y validaba las `--juego-*` pero se negaba a
  lanzarlas (`SesionDeLaApp.PermitirJuegoReal`, quitado en H5b).
- Originales de lo pisado: `respaldos\h5a-20261006\src\DDCoop.sln` (lo unico existente que se ha cambiado: se le
  anadieron 3 proyectos). Nada borrado.

## 1. Que es, en un parrafo

Cada maquina corre UNA App; la App lanza SU demonio (`DDCoop.Demonio.exe anfitrion|unirse ...`) como proceso hijo y
habla con el SOLO por su consola (lineas `EVT CODIGO clave=valor` de salida, ordenes de una linea de entrada: el
protocolo de DISENO-DEMONIO seccion 8 y 15.8). No habla con la red ni con el juego: todo lo que sabe sale de las
lineas EVT, que reconstruyen una `VistaDeLaSala` inmutable; la ventana solo pinta esa vista y da ordenes con sentido
(crear, unirse, reparto, testigo, expedicion, decisiones del lider, paridad). Cerrar la App = salir de la partida de
forma ordenada (orden `salir`, ADIOS a los demas); NUNCA se mata un proceso: si la App muere, la entrada del demonio
se cierra y el demonio termina solo.

## 2. Mapa (todo nuevo salvo la solucion)

| Ruta | Que es |
|---|---|
| `src\DDCoop.App.Logica\` | La logica SIN ventanas (referencia Nucleo y Blobs; nada de NuGet). |
| `  LineaEvt.cs` | Lector de `EVT CODIGO k=v k="v con espacios"` (comilla + espacio o fin cierra; trozos sin `=` a `Sueltos`; tolera la marca de orden de bytes). |
| `  CanalDelDemonio.cs` | `ICanalDelDemonio` y `ProcesoDelDemonio` (proceso hijo, UTF-8 sin marca, `ArgumentList`, `TerminarAsync` = `salir` + cerrar entrada + esperar; nunca `Kill`). |
| `  PlanDeSesion.cs` | `PlanDeSesion` (todo lo que se le pasa al demonio) y `ArgumentosDelDemonio` (`Validar` con frases para una persona, `Construir` la linea de ordenes, `LocalizarDemonio`). |
| `  EstadoDeLaSala.cs`, `VistaDeLaSala.cs` | El reductor EVT -> vista (jugadores, paridad, partida, expedicion, turno, testigo, pausas, avisos) y el INDICADOR DE TURNO (`Indicador`, `ClaseIndicador`, `JugadorDelIndicador`). |
| `  Textos.cs` | Los nombres del cable (enumeraciones de Nucleo) dichos en espanol: donde esta, punto, que difiere, como arreglarlo, rechazos, pausas. Lo desconocido sale tal cual. |
| `  PlanDeReparto.cs` | El borrador del reparto tipo Baldur's Gate 3 -> `reparto J1=1,2 J2=7,8`. |
| `  OrdenesDelLider.cs` | Que ordenes de mazmorra valen en cada punto (via de reserva) y `PoliticaDelDoble` (solo el mapa fijo del doble). |
| `  Red.cs` | `Adaptadores` (ZeroTier primero, bucle al final, consejo) y `Puertos` (¿esta ocupado? solo mira). |
| `  DescubrimientoLan.cs` | [H5c] Descubrimiento por UDP 34334: `Descubrimiento` (formato del anuncio), `AnuncioDePartida`, `AnunciadorDePartida`, `BuscadorDePartidas`, `GestorDeDescubrimiento` (decide cuando anuncia el anfitrion) y `CodigoCorto` (ipv4:puerto <-> 10 letras). |
| `  PreparacionDelJuego.cs` | [H5b] Comprobar/preparar el juego real (raiz espejo, perfil, B-2, version, plantillas, agente) con frases para una persona. Referencia `DDCoop.Juego` (proyecto, no NuGet). |
| `  VentanaDeJuego.cs` | [H5b] Donde esta la ventana del juego (por pid, solo mira) y donde va la superposicion. |
| `herramientas\e2e_h5b\` | [H5b] Aceptacion con el juego real: `e2e_h5b.ps1` + `Conductor\` (fuera de la solucion). |
| `  ImportadorDeCampana.cs` | Buscar ranuras `profile_N` de Steam (solo listado) e IMPORTAR COMO COPIA (seccion 5). |
| `  Carpetas.cs` | `CarpetasDeLaApp`, `ConfiguracionDeLaApp` (`app.json`), `RegistroDeLaApp` (`app.log` + `eventos-*.txt`), `PaqueteDeDiagnostico` (.zip). |
| `  SesionDeLaApp.cs` | La sesion con el demonio (seguro entre hilos) + `AutoJugador` (juega solo en el juego de mentira). |
| `  AppCooperativa.cs` | La App de una maquina sin ventanas: carpetas, config, registro, sesion, amigos simulados, importar, paquete. |
| `src\DDCoop.App\` | WinForms (`WinExe`): `VentanaPrincipal` + 6 pestanas (`Pestana*.cs`), `Superposicion`, `Ui` (colores y fabricas), `Program` (`--datos`, `--demonio`, `--nombre`). Referencia el proyecto del demonio para que `DDCoop.Demonio.exe` quede EN LA MISMA CARPETA (la carpeta de salida es la carpeta lista para copiar, sin agente). |
| `src\DDCoop.Instalador\` | [H5c] Herramienta de consola para el PC de un amigo: `preparar` (raiz espejo + perfil desde SU juego), `detectar` (solo lectura), `red anunciar|buscar` (arnes del descubrimiento). Capa fina sobre `DDCoop.Juego` (`LocalizadorDeSteam`, `PreparacionCooperativa`) y `DDCoop.App.Logica` (`Descubrimiento`). |
| `src\DDCoop.Juego\LocalizadorDeSteam.cs`, `PreparacionCooperativa.cs` | [H5c] Encontrar el juego (registro + `libraryfolders.vdf`) y preparar raiz espejo + perfil cooperativo (reutiliza `Instalacion`). Aviso honesto del antivirus; nunca lo desactiva ni anade excepciones. |
| `src\tests\DDCoop.App.Pruebas\` | 102 pruebas: logica (con lineas EVT de una pasada real de e2e_h4), ventana (STA, dibujada fuera de la pantalla), 2 de punta a punta con demonios de verdad (`[Trait("Categoria","E2E")]`), descubrimiento en loopback y panel de actividad. |
| `herramientas\e2e_h5a\e2e_h5a.ps1` | Aceptacion de H5a (ASCII; seccion 7). |
| `herramientas\e2e_descubrimiento\e2e_descubrimiento.ps1` | [H5c] Aceptacion del descubrimiento: dos procesos en 127.0.0.1 (anfitrion anuncia, invitado descubre). |

## 3. Como habla con el demonio

- **Arrancar**: `AppCooperativa.Crear(ip, puerto)` / `Unirse("ip:puerto")` -> `PlanDeSesion` desde la config ->
  `ArgumentosDelDemonio.Validar` (nombre 1-64 sin comillas; datos y partida fuera de `CarpetasProhibidas`; nunca
  `0.0.0.0`; `ip:puerto`; 2-4 jugadores; doble con partida) -> `SesionDeLaApp.Arrancar` -> `ProcesoDelDemonio`.
  Antes de crear, `Puertos.ProblemaParaEscuchar` (regla 3: solo mira; el 0 siempre vale).
- **Juego de la sala** (`JuegoDeLaSala`): `SinJuego` (D1: sala, paridad, el anfitrion PUBLICA su carpeta de partida
  con `--publicar` si hay campana importada y los demas la reciben), `Doble` (SOLO PRUEBAS: `--juego-doble mazmorra`
  el anfitrion y `menu` quien se une; datos y partida aparte, en `<datos>\pruebas\`, porque el doble ESCRIBE su
  partida), `Real` (H5b: `--juego-raiz/--juego-usuario/--juego-plantillas/--juego-agente`, `--juego-entrar` el
  anfitrion, `--juego-ventana`/`--juego-semilla` si se configuran, sin `--perfil`; antes `AppCooperativa` prepara la
  raiz espejo y el perfil y, si algo falta, no lanza nada: seccion 0.d).
- **Lineas** (hilo del sistema, en orden) -> `EstadoDeLaSala.Aplicar` bajo candado -> `Vista` (volatil) ->
  `AlEvento(linea, vista)` y `AlCambiar(vista)`. La ventana junta los cambios en UN repintado pendiente
  (`BeginInvoke`). La salida de errores del demonio va a avisos (`ERROR`/`ddcoop-demonio:` = error) y a `app.log`.
- **`estado` periodico**: cada 5 s en la sala, y en seguida tras ADMITIDO, JUGADOR_ADMITIDO, JUGADOR_PERDIDO y
  ESCUCHANDO: es la UNICA fuente de nombres de los demas y de latencias (lineas JUGADOR; `rtt=-1` = sin medir).
- **Ordenes con guardia** (`ResultadoDeOrden` con el porque si no se da): reparto, testigo, abrir/cerrar/reanudar y
  publicar SOLO el anfitrion; abrir exige reparto confirmado; las decisiones de lider solo con `TURNO_LIDER ... mio=si`;
  `doble jugar` solo con el doble y un turno de heroe propio. El demonio vuelve a validar todo (Guardian).
- **Codigos que la vista usa**: SESION, INICIADO, ESCUCHANDO, JUEGO_DOBLE, HEROES, JUEGO, PRESENCIA, JUGADOR_ADMITIDO,
  ADMITIDO, JUGADOR_PERDIDO, RECHAZADO, PARIDAD, DIFERENCIA, ESTADO, JUGADOR, PERFIL_*, BARRERA(_FIN), BLOB_FALLIDO,
  EXPEDICION, LIDER, SINCRONIZANDO, REANUDADA, EXPEDICION_EN_MARCHA/NO_ABIERTA/NO_REANUDADA, TURNO, TURNO_LIDER,
  TURNO_LENTO, TURNO_VENCIDO, INTENTO_RECHAZADO, COMMIT, ACCION_(NO_)APLICADA, DESINCRONIZACION, REPARACION,
  JUGADOR_EN_PAUSA, COMBATE_TERMINADO, EXPEDICION_DETENIDA, ORDEN_FALLIDA, JUEGO_ORDEN_FALLIDA, ORDEN_DESCONOCIDA,
  CAPTURA_NO_INTERPRETADA, VIDA_MAXIMA, FIN. Lo demas cuenta como linea y se ignora (una version nueva no rompe).
- **Indicador de turno** (orden de prioridad, `EstadoDeLaSala.Indicador`): fase (sin demonio, arrancando, buscando,
  rechazado, cerrada) > expedicion detenida > jugador en pausa («Esperando a Beto: cargando») > sincronizando >
  turno («TE TOCA: H7» / «Turno de Beto: H7» / «LIDERAS: decide una curiosidad» / «Decide el lider, Ana: …», con
  «(va lento)» o «(el turno ha pasado al anfitrion)») > aplicando > recibiendo partida > esperando cargas >
  expedicion en marcha > mision terminada > «En la sala: N jugador(es)». Color = el del jugador del indicador.

## 4. Pantallas (DDCoop.App)

- **Sala**: nombre; juego (sin juego / de mentira / real [H5b: activado, con «Comprobar el juego real»]); carpeta de
  Darkest Dungeon (solo se lee: paridad y, con el juego real, de donde se prepara la raiz espejo; vacia = Steam); CREAR (adaptador: ZeroTier recomendado y consejo; puerto; jugadores; nombre; avisa si no hay campana
  importada y si el adaptador no es ZeroTier ni el bucle, recordando que el cortafuegos lo pregunta Windows y la App
  no lo toca) con «Pasales a tus amigos: ip:puerto» + Copiar; UNIRSE (ip:puerto); tabla de jugadores con su color;
  salir; con el doble, «Anadir amigo simulado» (hasta llenar) y «Jugar sola mis turnos».
- **Paridad**: «COMPATIBLE…» / «NO COMPATIBLE: N diferencia(s) impiden entrar» y una fila por diferencia: gravedad,
  QUE es (Textos.QueEs), el detalle del demonio y COMO ARREGLARLO (Textos.ComoArreglarlo); al anfitrion, como esta
  cada jugador. «Volver a comprobar» = orden `paridad`.
- **Reparto (tipo Baldur's Gate 3)**: una columna por jugador con su color y una ficha por heroe (nombre, clase,
  rango, `Hn`); el anfitrion ARRASTRA la ficha (datos de arrastre de texto `ddcoop-heroe:N`) o elige en su
  desplegable «Lo lleva»; «Repartir equitativo» (bloques seguidos por rango entre los CONECTADOS: 2 jugadores =
  1-2 / 3-4), «Todos para mi», «Aplicar reparto» (manda `reparto ...` con TODOS los heroes). Muestra el reparto
  CONFIRMADO (registro ordenado) y avisa de cambios sin aplicar. Testigo de lider (desplegable + «Pasar el testigo»
  = `lider Jn|0`), abrir / cerrar / reanudar la expedicion. Los demas lo ven sin poder tocar.
- **Expedicion**: indicador grande con el color; testigo, mision, acciones, combates, desincronizaciones,
  reparaciones, ultima accion; DECISIONES DEL LIDER segun el punto (OrdenesDelLider; las que piden dato —sala,
  curiosidad— lo piden: la App no inventa identificadores); «Jugar mi turno (juego de mentira)»; mostrar la
  superposicion; lista de lo que ha pasado.
- **Campana**: carpeta userdata de Steam (Detectar = registro de Windows `HKCU\Software\Valve\Steam\SteamPath`; no
  lee nada hasta «Buscar campanas»), lista de ranuras, «Importar una COPIA…» con confirmacion (seccion 5); con una
  partida en marcha no deja.
- **Diagnostico**: las lineas EVT y la salida de errores (`!! `), consola de ordenes a mano, abrir la carpeta de
  registros, «Guardar paquete de diagnostico», rutas (registro de la App, lineas de la sesion, registro del demonio,
  demonio y pid).
- **Actividad** [H5c]: indicador grande; una fila por jugador con su color, su etiqueta (nombre + J1..J4) y lo que
  hace ahora (`QueHace`); y el relato en lenguaje llano de lo que ha pasado (acciones con nombre de heroe, ordenes del
  lider, reparaciones, quien carga), lo ultimo arriba. Para una persona que no sabe como funciona por dentro.
- **Sala (unirse a un amigo)** [H5c]: tres formas — conectar por ip:puerto o CODIGO CORTO; «Buscar partidas en la red
  local» (lista por difusion UDP 34334) + «Unirse a la elegida»; y al crear, el anfitrion ve su ip:puerto y su codigo
  corto con botones de copiar.
- **Superposicion**: ventana aparte sin bordes, translucida, siempre encima, que NO coge el foco ni los clics
  (`WS_EX_NOACTIVATE | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_LAYERED`, `ShowWithoutActivation`): indicador +
  «Lider: … · Mision N · Tu: …» con una franja del color. Sale sola al abrirse la expedicion (si esta marcada) y se
  esconde al cerrarse la partida. Sin juego real va arriba en el centro de la pantalla principal; [H5b] con el juego
  real se pega arriba a la derecha de la ventana del juego y la sigue (seccion 0.d). Colores de jugador: Okabe-Ito (J1 azul, J2 naranja, J3 verde azulado, J4 rosa), seguros para
  daltonismo.

## 5. Carpetas, importacion y diagnostico

`DDCoop.App.exe [--datos <carpeta>] [--demonio <exe>] [--nombre <texto>]`; por defecto `datos\` junto a la App (dos
Apps en un PC = dos `--datos`). Dentro: `app.json`; `demonio\` (`--datos` del demonio de verdad);
`usuario-coop\Documents\Darkest\profile_0\` (LA PARTIDA COOPERATIVA: aqui se importa y aqui se recibe; con el juego
real sera el USERPROFILE del juego); `pruebas\{demonio,profile_0,amigos\<nombre>\}` (todo lo del juego de mentira);
`diagnostico\{app.log, eventos-<fecha>-<rol>.txt, paquetes\}`; `respaldos\`; `importaciones\` (recibos).

**Importar** (`ImportadorDeCampana.Importar(origen, destino, respaldos, recibos)`): el origen tiene que tener
`persist.game.json`; el destino, los respaldos y los recibos NO pueden ser carpetas prohibidas (Steam, juego,
Documentos\Darkest reales) ni estar uno dentro del otro; huella (ruta, tamano, SHA-256) del origen ANTES; lo que
hubiera en el destino se MUEVE a `respaldos\importacion-<fecha>\`; copia fichero a fichero leyendo en modo compartido
y comprueba cada copia por SHA-256; huella del origen DESPUES = ANTES (si cambio, la copia se aparta a
`importacion-<fecha>-fallida` y se dice); recibo JSON en `importaciones\` (fuera de la partida, porque el anfitrion
publica la carpeta entera). Nada vuelve a Steam (exportar = H5b o mas tarde, explicito y con respaldo).

**Paquete de diagnostico**: zip con `entorno.txt` (version de la App, Windows, .NET, carpeta de datos, demonio,
adaptadores SIN MAC, si el 34333 lo usa otro), `app/*.log`, `app/eventos-*.txt` y `demonio/N-demonio.log` (abiertos
compartidos). NO lleva partidas, blobs ni `sesion.json`.

## 6. Reglas que la App hace cumplir

[H5b] El juego real lo abre SU demonio, y solo si la preparacion (seccion 0.d) no encuentra problemas: nunca con
Documentos redirigidos, con una version desconocida ni con rutas prohibidas. Nunca escucha en `0.0.0.0`. Comprueba el puerto antes de escuchar y no cierra nada.
No toca el cortafuegos (lo avisa). Carpetas prohibidas por `CarpetasProhibidas` (la misma definicion que el demonio).
La campana real solo se LEE y solo cuando la persona lo pide. Nunca mata un proceso: `salir` + cerrar la entrada
(30 s; si no termina, se dice y se deja). Sin datos inventados: lo que la App muestra sale de las lineas EVT.

## 7. Pruebas y aceptacion

```
dotnet build src\DDCoop.sln -nodeReuse:false -p:UseSharedCompilation=false            -> 0 avisos, 0 errores
dotnet test  src\DDCoop.sln -nodeReuse:false -p:UseSharedCompilation=false --no-build
  DDCoop.App.Pruebas  66 pasan (64 de logica y ventana + 2 de punta a punta)          -> total 773 / 5 omitidas / 0 fallan
powershell -NoProfile -ExecutionPolicy Bypass -File herramientas\e2e_h5a\e2e_h5a.ps1 [-SinCompilar]
```

- Logica: `LineaEvtPruebas`, `EstadoDeLaSalaPruebas` (lineas reales de `e2e_h4_dobles\ejecuciones\20261006-192851`:
  sala, reparto, testigo, «LIDERAS», aplicando, «Turno de Beto», lento, vencido, pausa, desincronizacion, fin;
  rechazo por paridad con frases), `PlanDeRepartoPruebas` (equitativo 1-4 jugadores y lo que sale lo entiende
  `RepartoDeHeroes.Analizar` del nucleo), `ArgumentosPruebas`, `RedPruebas`, `OrdenesDelLiderPruebas`,
  `ImportadorPruebas` (Steam DE PEGA con la partida de laboratorio `tests\datos\perfiles\ruinas-3-salas`: copia
  exacta, origen intacto (huellas y fechas), apartado sin borrar, prohibidas), `SesionDeLaAppPruebas` (guardias,
  juego real rechazado, esperas, `AutoJugador`).
- Ventana (`VentanaPruebas`, hilo STA, ventana en (-32000,-32000) sin foco ni barra de tareas): pinta sala, reparto
  (2 columnas), indicador con el color de J1 y luego de J2, decisiones de lider, superposicion igual al indicador y
  con los estilos que no cogen foco ni clics, rechazo con sus filas; guarda PNG de cada pestana.
- **Punta a punta** (`PuntaAPuntaPruebas`, el guion las ejecuta con `--filter Categoria=E2E` y deja datos y
  capturas en su pasada via `DDCOOP_E2E_CARPETA` y `DDCOOP_CAPTURAS`):
  1. **Cuatro jugadores, juego de mentira**: Ana crea (127.0.0.1:0), 3 amigos simulados se unen y reciben la partida
     (la App no deja anadir un 5º: llena), reparto equitativo `J1=1 J2=2 J3=7 J4=8` confirmado en los 4, solo el anfitrion
     reparte, testigo J1 visto por los 4, abrir -> primer turno de lider; la VENTANA se engancha en vivo (4 columnas,
     «LIDERAS…») y se fotografia; Ana lleva la mazmorra y cada uno juega lo suyo -> mision terminada en los 4 (18
     acciones, 1 combate). Comprobado SOBRE LA SALIDA DE CADA DEMONIO: COMMIT identicos en los 4; cada accion de heroe
     (`Habilidad|Mover|Campamento|Pasar|Objeto|Retirada Hn`) con `origen` = el dueno segun el reparto; cada amigo solo
     jugo heroes suyos; el indicador de CADA App dice TE TOCA/LIDERAS si y solo si `mio=si` y, si no, lleva el color
     del dueno; ninguna ORDEN_FALLIDA/DESCONOCIDA, DESINCRONIZACION, EXPEDICION_DETENIDA, ACCION_NO_APLICADA,
     INTENTO_RECHAZADO ni ERROR; los 4 terminan solos con `EVT FIN codigo=0`.
  2. **Sin juego, paridad y campana**: Ana importa una copia de la campana de pega y la publica; Beto con un DLC
     menos es RECHAZADO (`Paridad`) y su App dice «DLC instalados / Te falta el DLC «crimson_court»… / Instala o quita
     DLC hasta tener los mismos que el anfitrion.» (capturado en vivo); Beto crea la carpeta del DLC, vuelve, entra
     con paridad buena y recibe la campana IDENTICA (huellas = las de Ana = las del origen); Ana ve a Beto compatible;
     con la partida en marcha no se importa; el paquete de diagnostico no lleva `persist.*` ni `sesion.json`.
- El guion comprueba ademas: ningun `DDCoop.Demonio` vivo de la prueba, ningun `Darkest` lanzado, el 34333 sin
  abrir, 6 `demonio.log` y ninguna linea ERROR en ellos, 8 PNG.

## 8. Lo que NO esta hecho (H5b y despues)

- [H5b HECHO, seccion 0.d: preparar raiz espejo y perfil desde la App, B-2, tabla de compilaciones, lanzar con
  `--juego-*`, nombres y clases desde el juego, superposicion pegada al juego.] Sigue SIN hacer: saltar aserciones,
  plantillas generadas por maquina o deteccion por registro (C-6) y la captura de las decisiones del lider EN el juego
  (hoy el lider decide en la App).
- **Aceptacion A5**: la de cuatro instancias choca con la regla de memoria (C-7); la SUSTITUYE `herramientas\e2e_h5b\`
  (dos Apps, P y Q; seccion 0.d). Queda la sesion real del dueno con un amigo por ZeroTier (X-8).
- **La puerta X-4** antes de importar la campana de 229 mods (lo decide el dueno). La App importa cualquier
  `profile_N`, pero no la ha probado con mods.
- Exportar la campana cooperativa de vuelta a Steam; autenticacion entre demonios (DISENO-DEMONIO 12); instalador
  (hoy la carpeta de salida de `DDCoop.App` lleva App + demonio, sin el agente ni plantillas); guia de uso final; el
  aviso de turno lento a TODOS por mensaje propio (hoy solo lo dice el Guardian y lo ve su App); avisar del UDP 33333
  del juego en la ventana.
- La App no se ha abierto A MANO en esta sesion (para no sacar ventanas en el escritorio del dueno): la ventana
  se ha ejecutado entera con su bucle de mensajes, pero fuera de la pantalla. `Program.Main` (opciones) sin probar.

## 9. Trampas pisadas en H5a

1. **WFO1000** (analizador de WinForms en .NET 9): una propiedad con `set` en un control da ERROR de compilacion si no
   dice como se serializa. Para banderas de prueba se usan CAMPOS (`SinActivar`, `CerrarSinSalir`).
2. **`FlowLayoutPanel` con `AutoSize` y `WrapContents`** calcula su alto con un ancho estrecho (todo en columna) y deja
   huecos enormes en los grupos [visto en las capturas]: `Ui.Fila` va SIN saltos de linea.
3. **Cerrar la ventana = salir de la partida** (`OnFormClosing` -> `SalirAsync`). La primera prueba en vivo cerraba la
   ventana de captura y con ello la partida, y la orden siguiente fallaba: las capturas cierran con `CerrarSinSalir`.
4. **El orden de J2..J4 no es fijo** cuando varios se unen a la vez: las pruebas comparan nombres sin orden.
5. **`rtt=-1`** en la linea JUGADOR = aun sin medir: la vista lo guarda como «sin dato», no como -1 ms.
6. El puerto 0 de las pruebas no se guarda en `app.json` (si no, la ventana proponia el puerto 1).
7. Datos de arrastre: TEXTO (`ddcoop-heroe:N`), no un `int` en caja (el portapapeles OLE de .NET 9 y los tipos).
8. La herramienta de PowerShell de la sesion bloquea ordenes con `//` dentro de una cadena («Remove-Item on system
   path '//'»): para editar C# con comentarios `//` usar la herramienta de edicion, no PowerShell.

## 10. Texto propuesto (no aplicado) para `AGENTS.md` seccion 4 y `docs\PLAN.json`

> | `DDCoop.App.Logica` + `DDCoop.App` | La App (H5a): ventana WinForms + superposicion, manejando a SU demonio por la
> consola EVT: crear/unirse con adaptador (ZeroTier primero) y comprobacion de puerto, paridad con diferencias
> legibles, reparto tipo BG3 (arrastrar fichas), testigo de lider, abrir/cerrar/reanudar, indicador de turno con
> colores Okabe-Ito, decisiones del lider de reserva, importar campana (COPIA verificada por SHA-256), registro y
> paquete de diagnostico; amigos simulados con el juego de mentira. | HECHO SIN JUEGO (2026-10-06): 66 pruebas;
> `herramientas\e2e_h5a\e2e_h5a.ps1` = BIEN (4 jugadores, mision entera; paridad + campana). El juego real NO se
> lanza desde la App (H5b). | `docs\DISENO-APP.md` |
>
> Y en la linea de la solucion entera: 773 pruebas, 5 omitidas (las de juego real).

`docs\PLAN.json`, paquete A5, campo `estado` propuesto: «H5a (parte sin juego) HECHA 2026-10-06 (docs\DISENO-APP.md):
src\DDCoop.App.Logica + src\DDCoop.App + tests\DDCoop.App.Pruebas (66); herramientas\e2e_h5a\e2e_h5a.ps1 = BIEN (cuatro
jugadores con el juego de mentira y mision entera manejados por la logica de la App; paridad legible; campana
importada por copia y recibida identica). SIN HACER (H5b): raiz espejo y perfil desde la instalacion en la App, lanzar
el juego real, aserciones, plantillas por maquina (C-6), superposicion pegada al juego, e2e_h5 con instancias del
laboratorio, X-8 con un amigo, X-4 antes de importar con mods, exportar, autenticacion, instalador.»
