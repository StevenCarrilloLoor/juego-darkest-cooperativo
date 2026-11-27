# DISENO-DEMONIO.md — el demonio minimo (paquete D1, hito H2)

Escrito PARA una IA. Denso y operativo. Etiquetas: `[MEDIDO]` (con la orden y la salida real), `[DECISION]`,
`[PENDIENTE]`, `[SIN MEDIR]`. Fecha: 2026-10-05. La numeracion de secciones es la que citan los comentarios del
codigo de `DDCoop.Nucleo` y de los `.csproj` (2 = mapa de modulos, 3 = hilos, 4 = registro, 5 = sesion, 6 = Guardian,
7.4 = blobs, 7.5 = paridad, 8 = configuracion, 9 = pruebas, 15 = la union con el juego real). Si mueves una seccion,
arregla esas citas.

## 0. Estado y como retomar

**E3a (la expedicion por decisiones, con dobles) HECHO el 2026-10-05 18:05: tiene su propio documento,
`docs\DISENO-EXPEDICION.md`** (maquina de estados, mensajes del grupo 0x4 con su forma nueva, resumen del tramo,
huella de estado, cortacircuitos y la lista «lo que IJuego debe cumplir»). De ESTE documento cambia: `Partida.cs`
gana `forzarVersion`, `recargarOrigen`, la exencion y `AdmisionAjena` (alli, seccion 8.4); el registro ordenado tiene
una maquina mas (`0x03 Expediciones`); la consola, ordenes y lineas nuevas (alli, seccion 10); y la solucion pasa a
673 pruebas. Lo de abajo es E2 y D1 tal como quedaron.

**E2 (unir demonio y juego real) HECHO el 2026-10-05 16:00: seccion 15.** Resumen para retomar:

- Que hay: `DDCoop.Demonio\JuegoReal.cs` (`IJuego` de verdad), `Partida.cs` con el trasplante con juego y la barrera
  del anfitrion, opciones `--juego-*` y ordenes de juego en la consola; en `DDCoop.Juego`: `Compilaciones.cs` (tabla
  por SHA-256), `SeguimientoDePantalla.cs`, `JuegoControlado.cs`, `JuegoEnMarcha.cs` (`LanzadorCooperativo`); en
  `DDCoop.Nucleo`: `ConjuntoDeAzar` y el contrato de `IJuego` retocado (15.9). `DDCoop.Juego` y sus pruebas ya estan
  en `DDCoop.sln`. Originales de TODO lo pisado: `respaldos\e2-20261005\` (misma ruta relativa; 85 ficheros).
- Medido: `dotnet test src\DDCoop.sln` = 637 pasan, 5 omitidas (las de juego), 0 avisos al compilar;
  `herramientas\e2e_h2\e2e_h2.ps1` = `RESULTADO: BIEN` en TRES de las cuatro pasadas completas hechas con el diseno
  final (variantes `sala` y `combate` cada una: 15:41, 15:45 y 16:04; la de las 16:00 dio FALLO solo porque el guion
  miraba la lista de procesos en el mismo instante en que el demonio daba su juego por cerrado: corregido, 15.12
  punto 8), con las partidas reales intactas y P y Q cerradas; `e2e_d1.ps1` sigue en `BIEN`; la prueba B con juego
  de `DDCoop.Juego.Pruebas` pasa con la RVA de `Rules` saliendo de la tabla.
- LO QUE CAMBIA RESPECTO AL ENCARGO, por lo medido: el invitado no «sale al menu»: se le CIERRA el juego y se
  RELANZA (15.6). Y la variante `combate` hace una accion, no dos (15.11).
- No hecho: la regla del Circus (no detectable aun), y la lista de 15.11.
- Para seguir (E3): `IJuego.AlCapturarAccion` / `AplicarAccionAsync` (hoy `NoAhora`), alinear los mensajes de
  expedicion con `ConjuntoDeAzar` (C-3), portar `combate.py` (mover, pasar) y decidir si la reparacion de mazmorra a
  mazmorra vuelve a ir por el menu.

D1 esta CERRADO en lo que pide su aceptacion. Lo que habia AL CERRAR D1 (10:45 del 2026-10-05; las cifras de hoy,
con E2, estan arriba y en 15.10):

| Componente | Estado | Pruebas `[MEDIDO]` |
|---|---|---|
| `DDCoop.Nucleo` (contratos; con los anadidos de la seccion 10) | sigue verde | 412 |
| `DDCoop.Red` — `TransporteTcp` | HECHO | 28 (sockets reales en 127.0.0.1, puerto 0) |
| `DDCoop.Blobs` — almacen, transferencia, blob de perfil completo | HECHO | 46 |
| `DDCoop.Sesion` — saludo, presencia, registro ordenado, Guardian fijo | HECHO | 21 |
| `DDCoop.Paridad` — manifiesto y veredicto legible | HECHO (basica) | 13 |
| `DDCoop.Demonio` — composicion, partida compartida, consola | HECHO | 35 (incluye una de DOS PROCESOS) |
| `DDCoop.Reservas` | ESQUELETO, sin tocar (H7) | 2 (las del esqueleto) |
| Punta a punta con la instantanea del laboratorio | HECHA | `herramientas\e2e_d1\e2e_d1.ps1` -> `RESULTADO: BIEN` |

Ordenes y salida real (desde `Cooperativo DD1\`):

```
dotnet build src\DDCoop.sln -nodeReuse:false -p:UseSharedCompilation=false        -> Build succeeded. 0 Warning(s) 0 Error(s)
dotnet test  src\DDCoop.sln -nodeReuse:false -p:UseSharedCompilation=false --no-build
  Passed! - Failed: 0, Passed:   2, Total:   2 - DDCoop.Reservas.Pruebas.dll
  Passed! - Failed: 0, Passed:  13, Total:  13 - DDCoop.Paridad.Pruebas.dll
  Passed! - Failed: 0, Passed:  46, Total:  46 - DDCoop.Blobs.Pruebas.dll
  Passed! - Failed: 0, Passed: 412, Total: 412 - DDCoop.Nucleo.Pruebas.dll
  Passed! - Failed: 0, Passed:  21, Total:  21 - DDCoop.Sesion.Pruebas.dll
  Passed! - Failed: 0, Passed:  35, Total:  35 - DDCoop.Demonio.Pruebas.dll
  Passed! - Failed: 0, Passed:  28, Total:  28 - DDCoop.Red.Pruebas.dll        (557 en total; tres pasadas seguidas, 0 fallos, ~12 s cada una)
powershell -NoProfile -ExecutionPolicy Bypass -File herramientas\e2e_d1\e2e_d1.ps1   -> codigo 0 (seccion 9.7)
```

Linea base antes de empezar `[MEDIDO]`: 426 pruebas (412 de Nucleo + 14 de esqueletos). Originales de TODO lo
pisado: `respaldos\d1-20261005\` (misma ruta relativa; 47 ficheros). Nada se ha borrado: lo que quedo en esqueleto
sigue en el `Esqueleto.cs` de su proyecto, marcado «SIN IMPLEMENTAR».

Para retomar: (1) lee las secciones 2 y 15; (2) corre las ordenes de 15.10; (3) lo siguiente es E3 (lista de arriba)
y, de D1, lo de la seccion 12 marcado `[PENDIENTE]`.

## 1. Que es y que no

Un proceso .NET 9 por maquina (`DDCoop.Demonio.exe`, consola) que lleva la sesion cooperativa por TCP en estrella.
El anfitrion ES el Guardian (fijo) y escucha; los demas le llaman. Hoy hace: saludo con paridad, tabla de presencia,
registro ordenado replicado (en memoria), y lleva la PARTIDA (carpeta `profile_N` entera, como bytes) del Guardian a
cada seguidor, verificada. NO habla con el juego (eso es E2: 7.1), NO habla con PlayFab ni con nada que no sea otro
demonio, NO elige Guardian, NO tiene reservas/depositos ni diario durable (H7).

## 2. Mapa de modulos y como se enchufan

```
DDCoop.Demonio (exe)   Programa · LectorDeConfiguracion · RegistroDeFichero · ComposicionDelDemonio
   │                   LibroDePartida (maquina 0x04 del registro) · CoordinadorDePartida   <── IJuego (7.1)
   ├─ DDCoop.Sesion    ServicioSesion (ISesion + IMensajeria + IOyenteDeTransporte) · DiarioVolatil (IDiarioReplicado)
   │                   MaquinaDeMiembros (maquina 0x00) · MemoriaDeSesion (sesion.json) · [esqueleto] DiarioEnDisco, EleccionDeGuardian
   ├─ DDCoop.Red       TransporteTcp (ITransporte)
   ├─ DDCoop.Blobs     AlmacenBlobsEnDisco (IAlmacenBlobs) · TransferenciaDeBlobs (ITransferenciaDeBlobs)
   │                   EmpaquetadorDePerfil (IEmpaquetadorDePerfil) · CarpetasProhibidas · [esqueleto] EmpaquetadorIncursion
   ├─ DDCoop.Paridad   CalculadorDeParidad (IParidad) · ComparadorDeManifiestos · ConjuntoResuelto
   ├─ DDCoop.Reservas  [esqueleto entero]
   └─ DDCoop.Nucleo    contratos, protocolo, bucle, dobles (RedEnMemoria, BucleManual, JuegoDoble, ParidadDoble...)
```

Regla: cada proyecto depende SOLO de `Nucleo` (Blobs y Paridad, ademas, del binario `src\lib\DDModManager.Core.dll`);
el unico que los conoce a todos es `Demonio`. `ComposicionDelDemonio` (su constructor) es el UNICO sitio donde se
cablea; construir no toca red ni disco. Cableado exacto:

- `TransporteTcp` -> oyente = `ServicioSesion` (lo fija la sesion en `Iniciar`).
- `ServicioSesion` recibe: `DiarioVolatil` (registra en el su `MaquinaDeMiembros` EN EL CONSTRUCTOR), `MemoriaDeSesion`,
  `IParidad` y un `Func<MsjManifiestoParidad>` (el manifiesto ya calculado).
- `diario.Registrar(LibroDePartida)`; despues, en `IniciarAsync`: `diario.Recuperar()` y `sesion.Iniciar()`.
- `sesion.Registrar(TransferenciaDeBlobs)` (BLOB_OFFER/WANT/CHUNK/DONE) y `sesion.Registrar(CoordinadorDePartida)`
  (LOAD_READY). Cada tipo de mensaje tiene UN manejador; los del grupo 0x0, PRESENCE y PEER_LOST son de la sesion.
- `sesion.Observar(composicion)`: `AlAdmitir` -> `Partida.AlAdmitir`; `AlPerder` -> `Blobs.AlPerderJugador`.
- `CoordinadorDePartida` escucha `LibroDePartida.AlCambiar`, `Blobs.AlCompletar`, `Blobs.AlFallar`.

Para anadir un componente: clase en su proyecto que implemente `IManejadorDeMensajes` (y, si tiene estado
replicado, `IMaquinaDeEstados` con un byte nuevo en `MaquinasDelDiario`), y tres lineas en el constructor de
`ComposicionDelDemonio` (crear, `diario.Registrar`, `sesion.Registrar`).

## 3. Hilos y Red (`DDCoop.Red\TransporteTcp.cs`)

**Hilos.** Un bucle de actor por demonio (`IBucle`: `BucleDeHilo` real, `BucleManual` en pruebas). TODO el estado se
toca solo en ese hilo; los metodos publicos de los componentes empiezan por `Bucle.ExigirBucle()` (fallo ruidoso).
El tiempo sale siempre de `IBucle`/`IReloj`. Los hilos de E/S del transporte solo aceptan, leen bytes y escriben
bytes; el resultado lo ENCOLAN en el bucle. Lo unico pesado fuera del bucle: `CalcularManifiesto` (`Task.Run`).

**Garantias** (las de `IOyenteDeTransporte`, iguales que el doble `TransporteEnMemoria`): por conexion, como mucho un
`AlAbrir`, luego `AlRecibir`/`AlNoEntender`, y EXACTAMENTE un `AlCerrar`; nada tras el `AlCerrar`; ningun aviso dentro
de una llamada a `ITransporte` (siempre encolados); tras `Dispose` ningun aviso mas.

Decisiones `[DECISION]`:

- El **seq de trama se asigna AL ESCRIBIR**, no al encolar: la cola de salida tiene prioridad por canal (0 > 1 > 2) y
  reordena; el receptor exige anterior + 1. Se escriben lotes de hasta 64 KB; entre lote y lote adelanta el canal 0.
- **Lectura con freno**: el hilo de lectura publica un pedazo y espera a que el bucle lo procese antes de leer otro
  (un pedazo pendiente por conexion): si el demonio va lento, frena TCP, no crece la memoria.
- **Cierre ordenado** (`Cerrar`): `AlCerrar(Local)` se encola en el acto; por debajo sale lo encolado, luego FIN
  (`Shutdown(Send)`), y el socket se suelta al llegar el FIN del par o a los 2 s. Los cierres por error
  (`ErrorDeProtocolo`, `SinLatido`, `ColaDesbordada`, `ErrorDeRed`) sueltan el socket en el acto.
- **`Dispose`** tambien es ordenado y no necesita bucle: espera la escritura en curso, escribe lo que quede (tope 2 s),
  FIN, y la lectura pasa a «leer y tirar» hasta que el par cierre o venza el plazo. `CierresPendientes` (Task) termina
  cuando todos los sockets se han soltado: quien va a matar el PROCESO la espera (lo hace `DetenerAsync`, tope 3 s).
- **Escuchar**: solo en una IP literal de UN adaptador; `0.0.0.0`/`::` y nombres lanzan `TransporteException`.
  `ExclusiveAddressUse`. Puerto 0 = efimero; devuelve el punto final real. `NoDelay` siempre.
- **Cola llena** (`MaxTramasEnCola`/`MaxBytesEnCola`): canal 2 -> se tira y `ColaLlena`; canales 0 y 1 -> `ColaLlena`
  y la conexion se corta con `ColaDesbordada` (el par no lee).
- **Latido**: como el doble (HEARTBEAT si no se mando nada en el intervalo; `SinLatido` si no llega NADA en el plazo;
  eco para medir ida y vuelta). No llega al oyente.
- Bytes hostiles: cabecera invalida, seq con hueco, mensaje conocido ilegible o por otro canal -> `ErrorDeProtocolo`.
  Tipo desconocido -> `AlNoEntender` y se sigue.

`[SIN MEDIR]`: IPv6, semillas por nombre (DNS), otra IP que no sea 127.0.0.1, latencia real, el aviso del cortafuegos
de Windows al escuchar en un adaptador que no sea el de bucle.

## 4. Registro ordenado (`DDCoop.Sesion\DiarioVolatil.cs`)

Es el `IDiarioReplicado` del nucleo, EN MEMORIA. Indices 1, 2, 3... sin huecos: ESE es el `seq` monotono. En el
Guardian `Proponer` aplica la entrada a su maquina, la anota y dispara `AlAnotar` (la sesion la difunde como
DIARIO_REPLICA); en un seguidor `AplicarReplica` solo acepta la siguiente. `[DECISION]` se aplica ANTES de anotar: si
la maquina lanza (entrada ilegible), no queda anotada. Una entrada replicada de una maquina que este binario no
tiene se guarda sin aplicar (`EntradasSinMaquina`); proponerla es un error del que llama.

Maquinas hoy: `0x00 Sesion` = `MaquinaDeMiembros` (0x0001 PARTIDA `IdCoven + nombre`; 0x0002 ALTA `IdJugador + nombre`)
y `0x04 Partida` = `LibroDePartida` (0x0401 PERFIL `u32 version · IdBlob · u64 tam · u32 numFicheros · IdJugador`).
Regla de toda maquina: `Aplicar` lee TODO antes de cambiar nada, y su evento `AlCambiar` se dispara dentro de
`Aplicar`: quien escuche NO hace E/S ahi (encola su reaccion en el bucle).

NO es durable (`DiarioEnDisco` = H7). Lo que tiene que sobrevivir a un reinicio lo guarda `MemoriaDeSesion`
(`<datos>\sesion.json`: mi id, la partida, el mayor termino, el directorio). Un Guardian que rearranca vuelve a anotar
la partida y los miembros desde ahi (cada jugador conserva su id) con el termino siguiente, y a un seguidor cuyo
registro ya no es prefijo del suyo le manda DIARIO_INSTANTANEA («no reconciliar, imponer»). Se pierde con el reinicio
del Guardian todo lo demas del registro (p. ej. que perfil era el vigente: hay que volver a publicar).

## 5. Sesion (`DDCoop.Sesion\ServicioSesion.cs`)

**Saludo** (por conexion; cada paso con `Tiempos.PlazoDeSaludo`):

```
aspirante                          Guardian
HELLO (proto, version, id que dice tener, nombre, exe, partida, indice y termino de su registro)  ->
                                   <- HELLO                       | REJECT(ProtoIncompatible | CovenDistinto | IdEnUso | Lleno)
PARITY_MANIFEST ->
                                   <- PARITY_VERDICT, y despues:
                                   <- WELCOME (id, partida, Guardian, termino, indice, ritmo del latido)   | REJECT(Paridad)
                                   <- DIARIO_REPLICA... (lo que le falta) | DIARIO_INSTANTANEA
                                   <- DIRECTORIO (a todos) · PRESENCE de cada conectado
PRESENCE (donde estoy) ->
```

Antes del WELCOME cualquier otro mensaje = REJECT(Protocolo). El Guardian RECALCULA la huella total del manifiesto
(si no cuadra con la declarada: REJECT(Protocolo)). Id del aspirante: el que dice tener si es de ESTA partida y esta
libre; si no, el mayor conocido + 1. Otra `VersionMod` = aviso `VersionCooperativo` en el veredicto (no bloquea).

**Estados** (`EstadoSesion`): anfitrion `Detenida -> Guardian`; invitado `Detenida -> Buscando -> Saludando -> Seguidor`;
`Rechazada` si el REJECT es de los que no se arreglan reintentando (Paridad, ProtoIncompatible, CovenDistinto,
Expulsado) hasta `Reintentar()`; los demas REJECT (Lleno, IdEnUso, TiempoAgotado...) y cualquier caida vuelven a
`Buscando` y reintentan la semilla con espera 1, 2, 4, 8, 15, 15... s. `Eligiendo` no se usa.

**Presencia**: tabla igual en todos. Cada demonio manda su PRESENCE al Guardian (al ser admitido y al cambiar); el
Guardian comprueba la AUTORIA (el campo `Jugador` tiene que ser el de la conexion; si no, se descarta y se anota
`AUTORIA_FALSA`) y la difunde. Altas y bajas: DIRECTORIO (tras cada cambio) y PEER_LOST. El nombre de cada jugador
sale del registro ordenado (ALTA).

**Mensajeria** (`IMensajeria`): solo entre vecinos de la estrella. En el Guardian, `EnviarAlGuardian`/`EnviarA(Yo)`
entregan en local en la vuelta siguiente del bucle (nunca reentrante) y exigen lo mismo que el cable (que el mensaje
se pueda codificar). `Difundir` solo el Guardian.

**Registro**: seguidor con hueco -> UNA peticion DIARIO_PIDE (no una por cada entrada adelantada); acuse
DIARIO_ACUSE una vez por vuelta de bucle; algo ilegible del registro -> se corta el enlace y se reintenta.

**Paridad a peticion**: `RevalidarParidad(alResolver)` (manda el manifiesto por el enlace admitido; el Guardian
contesta y apunta `ParidadOk` en la ficha; no expulsa). Sin respuesta en `PlazoDeSaludo` o si cae el enlace: veredicto
«no».

**Parar/volver**: `Detener(motivo)` manda ADIOS (los demas lo ven como `MotivoCaida.Adios`), cierra y deja
`Detenida`; `Iniciar()` otra vez vuelve (misma partida; el Guardian, con el termino siguiente).

## 6. Guardian

FIJO `[DECISION de D1]`: el demonio con `ModoDeArranque.Crear` es J1 y Guardian mientras viva. Si cae, la sesion se
queda sin Guardian (los seguidores siguen llamando a la semilla); no hay eleccion ni redireccion (WARDEN_ANNOUNCE y
WARDEN_ELECT se ignoran; los seguidores NO escuchan: `HostEscucha` vacio y `PuertoEscucha` 0 en su HELLO).
`EleccionDeGuardian` y el estado `Eligiendo` son H7.

## 7. Componentes

### 7.1 IJuego — LA COSTURA PARA E2

> **HECHO en E2: ver la seccion 15** (15.4 sustituye a la tabla de abajo; el contrato cambio: 15.9). Lo que sigue es
> el planteamiento de D1, que se deja como estaba.

- **Interfaz a implementar**: `DDCoop.Nucleo.Componentes.IJuego` (`JuegoYConfiguracion.cs`), sobre `DDCoop.Juego`.
  D1 usa `Dobles.JuegoDoble` en pruebas y `null` en el ejecutable.
- **Donde se registra**: ultimo parametro de `new ComposicionDelDemonio(configuracion, bucle, transporte, paridad,
  registro, juego)`. Hoy `Programa.Correr` lo deja en null: E2 tiene que construir ahi su implementacion (con las
  opciones de linea de ordenes que necesite: raiz espejo, perfil de usuario, ranura) y pasarla.
- **Hilos**: los eventos de `IJuego` tienen que dispararse EN EL BUCLE del demonio (la implementacion recibe el
  `IBucle` y encola); las tareas que el demonio espera reanudan en el bucle (`await` desde el bucle).
- **Que llama el demonio y cuando** (no hay mas llamadas que estas):

| Llamada | Quien | Cuando |
|---|---|---|
| `Estado` (lectura) + suscripcion a `AlCambiarEstado` | `ComposicionDelDemonio.IniciarAsync` | al arrancar, antes de `sesion.Iniciar()` |
| `AlCambiarEstado` -> `Presencia.PublicarLocal` | `ComposicionDelDemonio.AlCambiarElJuego` | cada cambio: SinJuego/Menu/Pueblo -> igual; Mazmorra y Combate -> EnMazmorra; Cargando -> no se publica |
| `AlCambiarEstado` con `EnCirco` -> `sesion.Detener(Circo)`; al salir -> `sesion.Iniciar()` | idem | regla 2 de AGENTS.md |
| `ForzarGuardadoAsync()` | `CoordinadorDePartida.PublicarAsync` (Guardian) | ANTES de leer la carpeta; si devuelve `CarpetaPerfil` no vacia, se empaqueta ESA; si no, la de la configuracion |
| `FijarBloqueoDeEntradaAsync(true, "Recibiendo la partida del anfitrion")` | `CoordinadorDePartida.InstalarAsync` (seguidor) | antes de tocar su carpeta de perfil |
| `CargarPerfilAsync(carpetaPerfil)` | idem | DESPUES de desempaquetar y de verificar (lo escrito, reempaquetado, da el mismo blob) |
| `FijarBloqueoDeEntradaAsync(false, "")` | idem | al acabar, bien o mal |

  Todas se saltan si `juego == null` o `!juego.Estado.Conectado`. `JuegoException` en cualquiera = instalacion fallida
  (LOAD_READY ok=false al Guardian y reintento con espera) o publicacion fallida (se devuelve el porque).
- **Lo que E2 tiene que decidir/hacer** (no esta hecho): (a) `CargarPerfilAsync` = el trasplante del laboratorio
  (esperar disco quieto, salir al menu, entrar, ~22 s): puede tardar; el coordinador no tiene plazo propio; (b) la
  carpeta de perfil del seguidor es la del perfil cooperativo (`<usuario>\Documents\Darkest\profile_N`): pasarla en
  `--perfil`; `CarpetasProhibidas` solo veta la del usuario REAL de la maquina, la de Steam y la del juego (probado
  con rutas con la forma de las del laboratorio); (c) quien y cuando llama a `PublicarPerfilAsync` (hoy: `--publicar`
  al arrancar o la orden `publicar`); (d) `LeerTripletaAsync`, `SellarTripletaAsync`, `AlCapturarAccion` y
  `AplicarAccionAsync` NO los usa nadie todavia (E3).
- Probado con el doble: `ComposicionPruebas` (guardado forzado 1 vez en el anfitrion; `PerfilesCargados` del invitado
  = su carpeta; entrada suelta al acabar; fallo del juego -> no se escribe nada, el Guardian lo sabe, y se reintenta).

### 7.2 La partida compartida (`DDCoop.Demonio\Partida.cs`)

ARQUITECTURA-v2 3.6: «un perfil guardado por el Guardian como blob versionado mas el registro ordenado; cada inicio
de sesion es un trasplante». Flujo `[DECISION]`:

1. Guardian `PublicarAsync`: (juego) guardar -> `Empaquetar(carpeta)` (si `PerfilCambiando`, 3 reintentos de 0,5 s) ->
   `almacen.Guardar(TipoBlob.PerfilCompleto)` -> `diario.Proponer(PERFIL version+1)`. Si la carpeta no cambio (mismo
   blob), no hay version nueva.
2. La entrada llega a TODOS por el registro (tambien al que entra tarde, al ponerse al dia). Nadie «ofrece» el blob.
3. Cada seguidor, al ver un vigente que no tiene instalado: `Blobs.Pedir(Guardian, blob)`; al completarse:
   (juego) bloquear -> `Desempaquetar(blob, carpeta, <datos>\respaldos-perfil)` -> reempaquetar y comparar el id ->
   (juego) cargar -> (juego) soltar -> LOAD_READY al Guardian.
4. El Guardian anota la confirmacion (`Confirmaciones`, evento `AlConfirmar`).

Fallos: blob que no llega o instalacion fallida -> reintento con espera (1..15 s); sin carpeta de perfil, carpeta
prohibida o blob invalido -> no se reintenta (`_sinArreglo`). `[PROVISIONAL]` la confirmacion reutiliza LOAD_READY con
`Sesion = Ninguna` y `Detalle = "perfil <version> <sha256> <texto>"`.

### 7.3 Reservas, depositos

Fuera (H7). `DDCoop.Reservas` es el esqueleto del arquitecto, sin tocar; la composicion ya no expone `Libro` ni
`Reservas` (volveran con P7).

### 7.4 Blobs (`DDCoop.Blobs`)

**Almacen** (`AlmacenBlobsEnDisco`, en `<datos>\blobs\`): `blobs\ab\<sha256>.blob` + `.ficha` (texto: tipo, tam,
guardado, etiqueta); `parciales\<sha256>.parte` + `.estado` (cabecera `DDRP` + mapa de bits; primero el trozo, luego
su bit); `cuarentena\`. Guardar es idempotente y atomico (temporal + renombrado). Nunca sirve bytes sin verificar:
`Leer` verifica siempre y `LeerTrozo` verifica el blob entero la primera vez en cada proceso; un blob corrupto se
MUEVE a cuarentena y lanza `AlmacenBlobsException`. Una recepcion a medias sobrevive al reinicio y se reanuda si
coinciden tamano y tamano de trozo (si no, lo viejo va a cuarentena). Lo unico que borra: sus propios ficheros de paso.

**Transferencia** (`TransferenciaDeBlobs`): OFFER -> WANT(tramos que faltan) -> CHUNK... (canal 1) -> DONE. Pedir =
WANT sin tramos; `[DECISION, cambia el comentario del contrato]` quien lo tiene contesta SOLO con OFFER y el otro
responde a esa oferta como a cualquiera (asi pedir tambien REANUDA). Regla del emisor: WANT sin oferta viva con ese
vecino = oferta nueva. Trozos de 32 KB, 8 por vuelta de bucle. Plazo `PlazoDeTrozo` (15 s) en los dos lados; al
vencer o caer el par, lo recibido se conserva. `[DECISION]` SIN control de flujo por acuses: por eso el tope es
16 MiB (por debajo de los 32 MiB de la cola de salida del transporte). Se rechaza (DONE Rechazado): mayor que el
tope, trozos incoherentes, tipo desconocido, o lo que diga `FiltroDeOfertas`.

**Blob de perfil** (`EmpaquetadorDePerfil`), contenedor v1 (little-endian, primitivas de `EscritorBinario`):

```
"DDPF" · u8 version=1 · u32 n (1..16384)
n x { cadena ruta (u16 len + UTF-8, relativa, con '/') · u64 tam · 32 bytes SHA-256 }     orden ORDINAL estricto de ruta
n x bloque (u32 len + bytes)                                                             mismo orden; len == tam
```

Determinista: sin fechas ni atributos; el orden fija UNA forma canonica (un blob valido, desempaquetado y vuelto a
empaquetar, da los mismos bytes: es la verificacion que hace el seguidor). Entra TODO fichero de la carpeta
(recursivo); las carpetas vacias no viajan; un enlace (junction) dentro = se rechaza la carpeta. Al leer un blob se
valida todo sin tocar el disco: rutas seguras (sin `..`, `\`, `:`, nombres reservados, repetidos por mayusculas,
fichero-y-carpeta a la vez), tamanos, SHA-256 de cada fichero. `Desempaquetar` NUNCA borra: lo que hubiera se MUEVE
entero a `<respaldos>\<nombre>-<marca>`; escribe con temporal + renombrado; relee y compara; si falla a medias, lo
escrito va a `_instalacion-fallida` y lo de antes vuelve a su sitio; si el destino ya era identico, no toca nada.
`CarpetasProhibidas` (leer Y escribir): `Documentos\Darkest` del usuario real, cualquier `...\userdata\<n>\262060\...`
y cualquier `...\steamapps\common\DarkestDungeon\...`, resolviendo enlaces. Topes: 16 MiB, 512 bytes de ruta.
`[MEDIDO]` `ruinas-entrada\profile_0`: 17 ficheros, 181703 bytes -> blob de 182852 bytes,
SHA-256 `5868f36d1dc8d00af7412aad9638e10597a7264e4e808a970be7223ca36d2010`.

`EmpaquetadorIncursion` (blob PODADO con DSON, el primitivo de la v1) sigue en esqueleto: la v2 trasplanta el perfil
entero.

### 7.5 Paridad (`DDCoop.Paridad`)

**Manifiesto** (`CalculadorDeParidad.CalcularManifiesto`, solo lectura, fuera del bucle): SHA-256 del ejecutable;
`buildid` del `appmanifest`; carpetas de `<juego>\dlc`; mods instalados (escaner del Gestor: `<juego>\mods`,
Workshop, extra) con una huella por mod = `HuellasDeParidad.DeFicheros(clave del escaner -> SHA-256)`; y de la
partida, si hay: `[FICHERO, medido en tests\datos]` DLC = `base_root/dlc/<n>/{name, source}` de `persist.game.json`
(forma canonica: `name`, o `source:name` si source no es `dlc`), listas de mods (`LoadOrderService`), y el entero
`base_root/version` de cada `persist.*.json`. `[DECISION]` `Mods` lleva ademas los instalados que no estan en
ninguna lista (Orden -1): asi una maquina SIN partida declara lo que tiene.

**Veredicto** (`ComparadorDeManifiestos`, puro). `[DECISION]` la partida que se juega es la del GUARDIAN (se
trasplanta), asi que se pregunta si la INSTALACION del aspirante puede jugarla igual:

| Que | Gravedad |
|---|---|
| Ejecutable distinto (SHA-256), o sin ejecutable en el aspirante | Bloquea (sin ejecutable en el Guardian: Aviso) |
| Variante distinta | Bloquea |
| Compilacion distinta | Bloquea si el ejecutable difiere; Aviso si es identico |
| DLC instalados distintos (carpetas), en los dos sentidos | Bloquea |
| Mod ACTIVO en la partida del Guardian que el aspirante no tiene instalado, o con otro contenido | Bloquea |
| Mods instalados de mas en el aspirante, no activos en la partida del Guardian | no cuenta |
| Solo si LOS DOS traen partida: DLC activos distintos | Bloquea |
| ... mod activo de mas, orden distinto, lista aplicada distinta | Bloquea, o Aviso si el conjunto resuelto es identico y `ModoDeListas.AvisarSiOverlayIgual` |
| ... conjunto resuelto distinto sin causa nombrada | Bloquea |
| ... lista persistente, DLC presentados, version de un `persist.*` | Aviso |
| Carpeta de mod con nombre no ASCII; otra version del cooperativo | Aviso |

Frases en espanol para una persona, lo que bloquea primero, tope `MaxDiferencias` (el resto se cuenta). Las huellas
totales se recalculan (la declarada no se cree). `PoliticaParidad.CompararEjecutable = false` (`--sin-comparar-ejecutable`).

`[SIN MEDIR]` y `[PENDIENTE]`: con los 229 mods del dueno (lee y resume TODOS los ficheros, en un hilo; hay cache en
memoria por tamano+fecha, no en disco); mods de Workshop de verdad; las «opciones que cambian reglas»
(`profile_options`) no se comparan: viajan con la partida; el manifiesto se calcula UNA vez, al arrancar: tras
recibir la partida el del seguidor queda viejo (su `RevalidarParidad` manda el mismo).

## 8. Configuracion y ejecutable (`Programa.cs`, `Configuracion.cs`)

```
DDCoop.Demonio.exe anfitrion --nombre Ana --datos <carpeta> [--escucha ip:puerto] [--perfil <profile_N>] [--publicar] ...
DDCoop.Demonio.exe unirse    --nombre Beto --datos <carpeta> --semilla ip:puerto [--perfil <carpeta destino>] ...
DDCoop.Demonio.exe version | catalogo | ayuda          (ayuda lista TODAS las opciones)
```

Se validan antes de arrancar (codigo 1 y nada creado): nombre, datos obligatoria y fuera de carpetas prohibidas,
perfil fuera de carpetas prohibidas, `--escucha` nunca `0.0.0.0`, `unirse` exige semilla y no admite `--escucha`
ni `--publicar`. Por defecto escucha en `127.0.0.1:34333`. `--config fichero.json` = las mismas claves en un JSON
plano (la linea de ordenes manda). Sin `--perfil`, ni exe ni carpetas de juego: demonio «sin contenido».

**Carpeta de datos** (`--datos`, una por demonio): `sesion.json` (+`.bak`), `demonio.log`, `blobs\`,
`respaldos-perfil\`.

**Salida** (protocolo para programas, UTF-8 sin marca): una linea por suceso, `EVT CODIGO clave=valor ...`:
`SESION`, `INICIADO` (trae `paridad=` y `exe=`), `ESCUCHANDO en=ip:puerto`, `ADMITIDO`, `JUGADOR_ADMITIDO`,
`JUGADOR_PERDIDO`, `RECHAZADO`, `PARIDAD ok= esperada= obtenida= diferencias= omitidas=`, `DIFERENCIA` (una por
diferencia, con su frase), `PERFIL_PUBLICADO|PERFIL_SIN_CAMBIOS|PERFIL_NO_PUBLICADO`, `BLOB_RECIBIDO|BLOB_ENTREGADO|BLOB_FALLIDO`,
`PERFIL_INSTALADO|PERFIL_NO_INSTALADO`, `PERFIL_CONFIRMADO|PERFIL_RECHAZADO`, `ESTADO`, `JUGADOR`, `VIDA_MAXIMA`,
`ORDEN_DESCONOCIDA`, `FIN codigo=N`.
**Entrada**: `estado`, `publicar`, `paridad`, `salir`; el FIN DE LA ENTRADA tambien es salir. `--vida-maxima <s>` =
se apaga solo. El demonio SIEMPRE termina de forma ordenada (ADIOS). Codigos: 0 bien, 1 uso, 2 no pudo arrancar.
**Registro de diagnostico** (`RegistroDeFichero`): `<datos>\demonio.log`, una linea por suceso
(`fecha UTC · ms · NIVEL · componente · CODIGO · texto`), abierto compartido (se puede leer mientras corre), se anade
al final; avisos y errores salen ademas por la salida de errores. Los CODIGOS son estables: las pruebas buscan por
codigo. Componentes: `red`, `sesion`, `blobs`, `paridad`, `demonio`.

## 9. Pruebas

Todas con xunit en `src\tests\<Proyecto>.Pruebas`. Carpetas temporales en `%TEMP%\ddcoop-pruebas\` (no se borran).
Red de pruebas: SOLO 127.0.0.1 y puerto 0.

- 9.1 `Red`: `TransporteTcpPruebas` — orden y seq, cierre ordenado, tramas byte a byte y pegadas, nueve clases de
  bytes hostiles (cliente crudo), tipo desconocido, RST frente a FIN, conectar a donde nadie escucha (rechazo y
  plazo), latido y par mudo (reloj manual), prioridad de canal, cola llena, `Dispose`, limite de conexiones, y 1000
  idas y vueltas con dos `BucleDeHilo`.
- 9.2 `Blobs`: `AlmacenPruebas`, `TransferenciaPruebas` (sobre `EstrellaEnMemoria`: reanudar tras corte, hash
  incorrecto, rechazos, plazos), `PerfilPruebas` (ida y vuelta de las dos partidas de `tests\datos`, respaldo sin
  borrar, deshacer a medias, carpetas prohibidas y enlaces, 17 rutas hostiles, blobs mal formados).
- 9.3 `Sesion`: `SesionPruebas` (sobre `RedEnMemoria` + `BucleManual` + `ParidadDoble`: saludo, rechazos con un
  aspirante a mano, lleno, registro con un Guardian de pega, caidas, corte silencioso, reinicio del Guardian,
  mensajeria, revalidar), `PiezasPruebas`.
- 9.4 `Paridad`: `ComparadorPruebas` (manifiestos a mano) y `ManifiestoPruebas` (instalacion de pega + partidas de
  laboratorio + listas escritas con `LoadOrderService.Write` del Gestor).
- 9.5 `Demonio`: `ComposicionPruebas` (el demonio entero sobre los dobles, con `JuegoDoble`), `ProgramaPruebas`
  (linea de ordenes, consola en proceso, vida maxima, puerto ocupado, registro de fichero).
- 9.6 `ProcesosPruebas.Dos_demonios_con_TCP_real_y_paridad_real...`: dos composiciones en un proceso, TCP y
  `CalculadorDeParidad` reales, y 6,5 s en silencio para ver que el latido mantiene el enlace.
- **9.7 Punta a punta, DOS PROCESOS.** (a) `ProcesosPruebas.Punta_a_punta_dos_procesos...` (dentro de `dotnet test`,
  con `tests\datos\perfiles\ruinas-3-salas`). (b) `herramientas\e2e_d1\e2e_d1.ps1`: con la instantanea del
  laboratorio `ruinas-entrada\profile_0` (copiada; solo lectura) y paridad real contra las raices espejo `raices\P`
  y `raices\Q` (solo lectura: ejecutable, `dlc\`, `mods\`). Comprueba CON `Get-FileHash`, no creyendo a los demonios.
  Cada pasada queda en `herramientas\e2e_d1\ejecuciones\<fecha>\`. Salida real de la pasada de las 10:41:03 del
  2026-10-05 (EXTRACTO: rutas acortadas con `...`, dos pares de lineas juntados en una, y omitidas las ordenes de
  arranque, la lista de 17 ficheros «igual» y parte de los `[ok]`; la salida entera se obtiene repitiendo la orden):

```
[1] Puertos TCP en escucha antes: 52 distintos. El 34333 (defecto del cooperativo) esta libre y esta prueba NO lo abre: usa 127.0.0.1 con puerto 0 (efimero).
[2] Instantanea (solo lectura): ...\Darkest Laboratorio\instantaneas\ruinas-entrada\profile_0   17 ficheros, 181703 bytes.
  [ok] Ana escucha en 127.0.0.1:54543 y publica la partida: blob 5868f36d1dc8d00af7412aad9638e10597a7264e4e808a970be7223ca36d2010 (182852 bytes, 17 ficheros)
  [ok] son dos procesos distintos (pid 27288 y pid 52584)
  [ok] Beto admitido como J2 por el Guardian J1 (partida 4cdb8a32, T1)
    manifiesto de Ana : 473c3ddad8ade3bbb8c03f8d00ea2cb55eef238b8d010891e87682bc2b2d3274  ejecutable 90c6d3c14c3f8984276c56e283d555ff61d7e95cc5da37bfdbab06ec86280b05
    manifiesto de Beto: 76ebfbcaecab21fe8ed2c5189485beb831214d94a28a21303da88c2e5dd2b0d8  ejecutable 90c6d3c14c3f8984276c56e283d555ff61d7e95cc5da37bfdbab06ec86280b05
  [ok] veredicto del Guardian: ok=si, 0 diferencias
  [ok] los dos ejecutables (dos copias distintas) tienen el mismo SHA-256
  [ok] Beto instala el blob 5868f36d1dc8d00af7412aad9638e10597a7264e4e808a970be7223ca36d2010 (17 ficheros)
  [ok] almacen de ana: 182852 bytes, Get-FileHash = 5868f36d1dc8d00af7412aad9638e10597a7264e4e808a970be7223ca36d2010
  [ok] almacen de beto: 182852 bytes, Get-FileHash = 5868f36d1dc8d00af7412aad9638e10597a7264e4e808a970be7223ca36d2010
  [ok] los 17 ficheros son identicos byte a byte (SHA-256 uno a uno)
  [ok] Ana (pid 27288) termino solo, codigo 0     [ok] Beto (pid 52584) termino solo, codigo 0
  [ok] no queda ningun DDCoop.Demonio vivo en la maquina (0)
  [ok] el puerto efimero 54543 ya no esta en escucha
  [ok] la instantanea del laboratorio no ha cambiado (17 ficheros, mismas huellas antes y despues)
RESULTADO: BIEN - blob 5868f36d1dc8d00af7412aad9638e10597a7264e4e808a970be7223ca36d2010 identico en los dos demonios y en la carpeta de destino.
```

  Las huellas de los dos manifiestos DIFIEREN a proposito: Ana tiene partida (sus 10 DLC activos, sus versiones) y
  Beto aun no; lo que se compara (ejecutable, DLC instalados, mods activos) coincide.

## 10. Cambios en los contratos de `DDCoop.Nucleo` (todos son ANADIDOS; sus 412 pruebas siguen verdes)

| Cambio | Fichero | Por que |
|---|---|---|
| `TipoBlob.PerfilCompleto = 5` | `Protocolo\TiposComunes.cs` | no habia tipo para el perfil entero, que es el primitivo de la v2 |
| `IEmpaquetadorDePerfil` + `FicheroDePerfil`, `ResultadoEmpaquetadoPerfil`, `ResultadoIndicePerfil` | `Componentes\BlobsYParidad.cs` | el contrato solo preveia el blob PODADO de incursion (`IEmpaquetadorIncursion`) |
| `CodigoEmpaquetado.PerfilCambiando = 9` | idem | distinguir «el juego esta guardando» (reintentable) de un fallo de disco |
| `ITransferenciaDeBlobs.AlEntregar` (evento) | idem | el emisor no tenia forma de saber que su blob llego (solo habia `AlCompletar`, del receptor) |
| Comentario del protocolo de `ITransferenciaDeBlobs`: a un WANT sin tramos se contesta SOLO con OFFER | idem | un solo camino de codigo, y pedir tambien reanuda una recepcion a medias |
| `MaquinasDelDiario.Partida = 0x04` | `Componentes\SesionYDiario.cs` | la maquina «que perfil es el vigente» |
| Comentario de `MsjManifiestoParidad.Mods`: incluye los instalados fuera de toda lista | `Protocolo\Mensajes0Sesion.cs` | una maquina sin partida tiene que poder declarar sus mods |
| Comentario de `MsjCargaLista`: uso provisional con `Sesion = Ninguna` | `Protocolo\Mensajes456.cs` | confirmar el perfil de la sesion sin inventar un mensaje nuevo |
| `Dobles.DatosDePruebas.CarpetaTemporal()` | `Dobles\BucleManual.cs` | carpeta temporal comun a todas las pruebas |

No se ha cambiado ningun mensaje ni ningun numero del cable. Fuera de Nucleo, cambios de firma respecto al esqueleto:
`ServicioSesion` registra su maquina en el constructor (el comentario decia «diario ya recuperado»);
`TransferenciaDeBlobs(maxTamBlob)` por defecto 16 MiB (era 64); `ComposicionDelDemonio` sin `Libro`/`Reservas`;
`LectorDeConfiguracion.Leer(modo, argumentos)`; `DDCoop.Demonio.csproj` referencia `DDModManager.Core.dll` (trampa 1).

## 11. Decisiones tomadas (resumen para discutir)

Guardian fijo y sin escucha en los seguidores · registro en memoria + identidad en `sesion.json` · la partida viaja
por «entrada en el registro + el seguidor PIDE el blob» · confirmacion por LOAD_READY provisional · blob de perfil =
todos los ficheros como bytes, forma canonica, verificacion por reempaquetado · paridad «¿puede jugar la partida del
Guardian?» · sin control de flujo en blobs y tope de 16 MiB · nunca `0.0.0.0` · seq de trama al escribir ·
la consola del demonio como protocolo de lineas `EVT`.

## 12. Que queda fuera, sin hacer o a medias

Fuera por encargo (H7): eleccion de Guardian, reservas y depositos, diario durable. Y ademas, sin adornos:

- `[PENDIENTE]` El manifiesto de paridad se calcula una vez al arrancar: no se recalcula tras instalar la partida ni
  antes de instalar un blob (la «puerta que se pasa tres veces» hoy se pasa una). `RevalidarParidad` existe y esta
  probada con el doble, pero el demonio no la usa sola (solo la orden `paridad`).
- `[PENDIENTE]` Paridad sin medir con mods de verdad ni con los 229 del dueno; sin cache en disco.
- `[PENDIENTE]` Sin autenticacion: cualquiera que llegue al puerto y diga «soy J2 de esta partida» (y J2 no este
  conectado) entra como J2. Sin cifrado. Vale para amigos en una VPN; hay que decidirlo antes de H5.
- `[PENDIENTE]` Si el Guardian rearranca, el registro empieza de cero (misma partida, mismos ids, termino + 1): hay
  que volver a publicar el perfil. Los seguidores lo adoptan por instantanea.
- `[PENDIENTE]` WARDEN_ANNOUNCE / redireccion, y que los seguidores escuchen: no hecho (H7).
- `[PENDIENTE]` Canal cosmetico: solo se descarta con la cola llena; no hay fusion. El catalogo no tiene mensajes de canal 2.
- `[PENDIENTE]` `DiarioVolatil` no compacta solo (en D1 son pocas entradas).
- `[SIN MEDIR]` Dos maquinas de verdad, ZeroTier, latencia, el aviso del cortafuegos al escuchar fuera de 127.0.0.1,
  IPv6, semillas por nombre, blobs de mas de ~200 KB por red real, mas de 4 demonios, sesiones largas.
- La regla del Circus y toda la costura de `IJuego` estan probadas SOLO con `JuegoDoble`.

## 13. Riesgos y dudas de la arquitectura vistos al implementarla

1. **Paridad v1 frente a v2.** `MsjManifiestoParidad` es de la v1 (cada maquina con su partida y sus listas). En la v2
   la partida es la del Guardian: las listas del aspirante sobran y lo que hace falta es «que tiene INSTALADO».
   Se ha resuelto por convenio (mods fuera de lista con Orden -1) sin tocar el cable; convendria un manifiesto v2
   explicito (instalacion por un lado, partida por otro) antes de H5.
2. **Los DLC instalados de mas bloquean** (decision conservadora: `[SIN MEDIR]` si un DLC instalado y no activo en la
   partida cambia algo). Si resulta que no, hay que rebajarlo a aviso.
3. **Hashear todos los mods en cada arranque** puede tardar minutos con 229 mods `[SIN MEDIR]`: el saludo no espera
   (el manifiesto va precalculado), pero el arranque del demonio si.
4. **El trasplante por red no tiene barrera**: en D1 el seguidor instala en cuanto ve la entrada. Con juego, eso es
   salir al menu y recargar (~22 s `[MEDIDO en el laboratorio]`) a mitad de lo que este haciendo: E2/E3 tienen que
   decidir cuando se publica y si hace falta LOAD_BARRIER/RESUME alrededor.
5. **Guardian fijo = punto unico**: si el anfitrion cierra, se acaba la sesion (la v2 lo asume); y con el registro en
   memoria, tambien se pierde que perfil era el vigente.
6. **`ForzarGuardadoAsync` es la unica garantia de disco quieto**; sin juego el empaquetador solo detecta cambios de
   tamano o fecha MIENTRAS lee (`PerfilCambiando`), no un guardado a medias anterior.
7. **`docs\REVISION-ARQUITECTURA-v2.md`** aparecio (otro agente, 09:40) mientras se hacia este paquete y NO se ha
   tenido en cuenta; solo se ha ojeado por palabras clave. Pide para la paridad cosas que este paquete no compara:
   las OPCIONES DE ARRANQUE del juego (`-disable_monster_pre_loading`, `-randomseed`...), y idioma y resolucion
   (porque el control usa plantillas de imagen). No caben en `MsjManifiestoParidad` tal como esta: otro motivo para
   el manifiesto v2 del punto 1. Su punto «blob = `profile_N` entero» coincide con lo hecho.
8. **`DDCoop.Agente` esta en `DDCoop.sln`** y lo edita otro flujo: `dotnet test src\DDCoop.sln` lo compila (en Debug,
   no pisa el `bin\Release` que carga el juego). Si ese proyecto deja de compilar, la solucion entera falla aunque
   D1 este bien.

## 14. Trampas pisadas

(Las de D1. Las de la union con el juego: 15.12.)

1. `[MEDIDO]` **Una referencia a un `.dll` suelto no pasa al `.deps.json` del ejecutable.** `DDModManager.Core.dll`
   estaba copiado junto a `DDCoop.Demonio.exe`, pero el anfitrion de .NET no lo cargaba («Could not load file or
   assembly DDModManager.Core»): hay que referenciarlo TAMBIEN en `DDCoop.Demonio.csproj`. Dentro de `dotnet test`
   no falla (el anfitrion de pruebas lo resuelve): solo se ve lanzando el `.exe`. Lo cazo la prueba de dos procesos.
2. `[MEDIDO]` **PowerShell 5.1 antepone una marca de orden de bytes a su primera linea por una tuberia**, y el demonio
   la leia con la pagina de codigos de la consola: `estado` llegaba con tres caracteres delante y no se reconocia.
   Arreglo: `Main` fija UTF-8 de entrada y salida, y de cada orden solo cuentan sus letras a-z.
3. `[MEDIDO]` En Windows, conectar a un puerto cerrado de 127.0.0.1 tarda ~2 s en fallar: las pruebas de «nadie
   escucha» no pueden ser instantaneas (la del plazo usa el reloj manual).
4. `[MEDIDO]` Con dos transportes en el MISMO hilo de bucle (pruebas con `BucleManual`), `Dispose` de uno no puede
   esperar al otro: si el par no lee, lo que no quepa en los buferes del sistema se pierde al vencer el plazo. Por
   eso la prueba de `Dispose` con mucho volumen usa dos `BucleDeHilo`.
5. `[MEDIDO]` Un fichero de registro que un demonio vivo tiene abierto solo se puede leer abriendolo compartido
   (`FileShare.ReadWrite`); `File.ReadAllText` falla.
6. En PowerShell, lo que una funcion escribe con `Write-Output` pasa a formar parte de lo que devuelve: el guion usa
   `Write-Host`. Y un guion con caracteres no ASCII y sin marca se lee mal en PowerShell 5.1: `e2e_d1.ps1` es ASCII.
7. `File.Move` sobre un fichero que otro tiene abierto en exclusiva lanza: `Desempaquetar` lo trata como fallo y deshace.

## 15. La union con el juego real (paquete E2, hito H2) — 2026-10-05

`[MEDIDO]` = salio asi en el juego real (instancias P y Q del laboratorio, campana sin mods con todos los DLC,
ejecutable sin Steam 25463639) con `herramientas\e2e_h2\e2e_h2.ps1`.

### 15.1 Piezas y donde estan

```
DDCoop.Demonio.exe ──(consola EVT / ordenes)── quien lo maneja (persona, e2e_h2.ps1, la App)
 ├ Programa.Correr            construye JuegoReal si hay --juego-raiz, lo pasa a ComposicionDelDemonio, LANZA el
 │                            juego antes de abrir la sesion y lo CIERRA (WM_CLOSE) al terminar
 ├ CoordinadorDePartida       (Partida.cs) trasplante con juego, barrera del anfitrion, plazos por el reloj del bucle
 └ JuegoReal : IJuego         (JuegoReal.cs) hilos y plazos; traduce contratos; NO sabe nada del juego
      │  IJuegoControlado (DDCoop.Juego\JuegoControlado.cs): la costura, operaciones SINCRONAS
      ▼
DDCoop.Juego: LanzadorCooperativo.Lanzar -> JuegoEnMarcha (JuegoEnMarcha.cs)
      Compilaciones (tabla por SHA-256) · ProcesoJuego · Inyector.CargarAgente · ClienteAgente · Operaciones
      SeguimientoDePantalla (pantalla por app.log) · Trasplante.DiscoQuieto
      ▼ tuberia con nombre `ddcoop-<pid del juego>`
DDCoop.Agente (C# dentro de Darkest.exe)
```

`[DECISION]` `IJuego` se implementa DENTRO de `DDCoop.Demonio` (`JuegoReal.cs`) y no en un proyecto nuevo: es
pegamento (hilos, plazos, traduccion de contratos y de errores) entre dos bibliotecas que no se conocen
(`DDCoop.Nucleo` no sabe del juego; `DDCoop.Juego` no depende de `DDCoop.Nucleo` y asi sigue), y el demonio ya era
«el unico que los conoce a todos». Lo que SI sabe del juego (lanzar, tabla por compilacion, puntos de reposo,
reinicio, azar) esta en `DDCoop.Juego` detras de `IJuegoControlado`, que es lo que deja probar `JuegoReal` sin abrir
el juego (`JuegoDePega` en `tests\DDCoop.Demonio.Pruebas\JuegoRealAdaptadorPruebas.cs`).

### 15.2 Como se arranca un demonio CON juego (orden exacta)

```
REM Una vez, con NINGUN juego que tenga el agente cargado (bloquea el DLL):
dotnet build src\DDCoop.Agente -c Release -nodeReuse:false -p:UseSharedCompilation=false
dotnet build src\DDCoop.Demonio -nodeReuse:false -p:UseSharedCompilation=false

REM Anfitrion (lanza su juego, entra en la campana de la ranura 1 y escucha):
src\DDCoop.Demonio\bin\Debug\net9.0-windows\DDCoop.Demonio.exe anfitrion --nombre Ana --datos <carpeta propia> ^
   --escucha 127.0.0.1:0 --juego-raiz "<lab>\raices\P" --juego-usuario "<lab>\usuarios\P" ^
   --juego-plantillas "<lab>\plantillas" --juego-agente "src\DDCoop.Agente\bin\Release\net9.0\DDCoop.Agente.dll" ^
   --juego-semilla 12345 --juego-ventana 6000,200 --juego-entrar --vida-maxima 1200
REM El que se une (su juego se queda en el menu, o con --juego-entrar dentro de SU campana, hasta que recibe la del anfitrion):
... DDCoop.Demonio.exe unirse --nombre Beto --datos <otra carpeta> --semilla 127.0.0.1:<puerto de EVT ESCUCHANDO> ^
   --juego-raiz "<lab>\raices\Q" --juego-usuario "<lab>\usuarios\Q" --juego-plantillas ... --juego-agente ...
```

- `--juego-raiz` = RAIZ ESPEJO (nunca la carpeta del juego: se rechaza); el ejecutable es
  `<raiz>\_windowsnosteam\win64\Darkest.exe` y tiene que estar en `DDCoop.Juego\Compilaciones.cs` (si no:
  `EVT JUEGO_NO_LANZADO`, codigo 2, y no se abre nada). `--juego-usuario` = USERPROFILE del juego; `--perfil` pasa a
  ser `<usuario>\Documents\Darkest\profile_0` (darle otra es un error). `--juego-exe` y `--juego-carpeta` (paridad)
  salen de la raiz si no se dan. El anfitrion con juego lleva `PublicarAlAdmitir` (alta en curso).
- Antes de lanzar en ESTE PC: la guarda de memoria del laboratorio (`python lab.py memoria`); el demonio no la mira
  (`e2e_h2.ps1` si, y escribe `raices\<n>\instancia.json` con el pid de `EVT JUEGO_LANZADO` / `JUEGO_RELANZADO` para
  que `lab.py estado / memoria / cerrar` vean la instancia).
- El demonio termina con `salir` (o al cerrarse su entrada, o con `--vida-maxima`): se despide (ADIOS), CIERRA su juego
  con WM_CLOSE (`EVT JUEGO_CERRADO ok=si|no`; si no se cierra en 30 s lo dice y lo deja: nunca mata) y `EVT FIN`.
- `[MEDIDO]` lanzar -> menu -> agente dentro y parche aplicado: 4,2 a 4,8 s; entrar en `ruinas-entrada`: 13,7 a
  15,1 s; entrar en el pueblo de `pueblo-semana1`: 12,7 s.

### 15.3 Hilos

| Hilo | Que hace | Que NO hace |
|---|---|---|
| bucle del demonio (`ddcoop-bucle`) | TODO el estado del demonio; llama a `IJuego` y espera sus tareas (reanuda aqui); recibe `AlCambiarEstado`; pone los plazos con SU reloj (`CoordinadorDePartida.ConPlazo`) | nunca espera bloqueado al juego: si se parara no saldrian los latidos y al que carga se le daria por caido |
| trabajo del juego (`ddcoop-juego`, de `JuegoReal`) | TODA operacion sobre el juego, de una en una: lanzar, retener, punto de reposo, cerrar, relanzar, entrar, sellar, ordenes de laboratorio. Unico que habla con el agente y captura la ventana | no toca estado del demonio |
| vigia (`ddcoop-juego-vigia`) | cada 250 ms (o en cuanto acaba una operacion) lee lo nuevo de `app.log` (`JuegoEnMarcha.Situacion`) y, si cambia la pantalla o el proceso muere, ENCOLA en el bucle el `Estado` nuevo y el evento | no habla con el agente; si la pantalla es `Desconocida`, pide al hilo de trabajo que mire la plantilla del menu (cada 2 s como mucho) |
| consola (`Programa.Correr`) | lee ordenes; las de juego (`entrar`, `sala`...) bloquean ESTE hilo hasta que el juego las hace | — |

Antes de `IniciarAsync` el bucle aun no corre: `JuegoReal.ArrancarAsync` fija su primer `Estado` sin evento.

### 15.4 Que llama el demonio a `IJuego`, quien y cuando (sustituye a la tabla de 7.1)

| Llamada | Quien | Cuando | Que hace `JuegoReal` | Plazo |
|---|---|---|---|---|
| `Estado` + `AlCambiarEstado` | `ComposicionDelDemonio` | siempre | pantalla segun `app.log` -> presencia (`Menu`, `Pueblo`, `EnMazmorra`); durante un trasplante NO se publica (manda «Cargando») | — |
| `ForzarGuardadoAsync` | `PublicarAsync` (Guardian) | antes de leer la carpeta | `EsperarReposo`: punto de reposo -> RETIENE la entrada -> disco quieto 1,5 s y registro quieto -> lee los generadores; devuelve carpeta + `Azar` + `Punto`, con la entrada retenida | `PlazoDeReposo` 60 s (+15 en el coordinador) |
| `FijarBloqueoDeEntradaAsync(true)` | `LevantarBarrera` (Guardian) | tras anotar el perfil, si hay seguidores conectados sin confirmar | porteria del agente cerrada (+ suelta las teclas de andar) | — |
| `FijarBloqueoDeEntradaAsync(false)` | Guardian | al confirmar todos, caer, o vencer `PlazoDeConfirmacion`; o al acabar de publicar si no hay a quien esperar | porteria abierta | — |
| `FijarBloqueoDeEntradaAsync(true)` | `InstalarAsync` (seguidor) | lo primero | idem; se recuerda para reaplicarla al juego relanzado | — |
| `SoltarPerfilAsync` | idem | antes de tocar la carpeta | CIERRA el juego (WM_CLOSE) [15.6] | `PlazoDeSalidaAlMenu` 45 s (+15) |
| `CargarPerfilAsync(carpeta)` | idem | tras desempaquetar y verificar | RELANZA el juego, le reaplica la retencion, `Entrar` (ranura 1), espera a que la escena se asiente (si aparece en un combate, a `bs_turn_select_skill`) y comprueba que ha cargado lo que dice la carpeta | `PlazoDeCarga` 180 s (+15); `--plazo-carga` |
| `SellarAzarAsync(perfil.Azar)` | idem | ya dentro | `azar sellar ...` del agente: todos en la misma pasada del hilo principal, o ninguno | — |
| `FijarBloqueoDeEntradaAsync(false)` | idem | al acabar, bien o mal | porteria abierta | — |

Todas se saltan si `juego == null` o `!juego.Estado.Conectado` (el camino de D1). `LeerAzarAsync` lo usa la orden
`azar`. `AlCapturarAccion` y `AplicarAccionAsync` siguen sin usar (E3; `JuegoReal` contesta `NoAhora`).

### 15.5 El trasplante con juego, paso a paso

```
ANFITRION (Guardian J1)                                   INVITADO (J2)
admite a J2 ──────────────────────────────────────────►  ADMITIDO
PublicarAlAdmitir -> PublicarAsync("alta de J2")
  ForzarGuardadoAsync: reposo + entrada RETENIDA
     + disco quieto + generadores
  empaqueta la carpeta -> blob -> almacen
  registro: PERFIL_CON_AZAR (version, blob, azar) ─────►  lee la entrada; pide el blob; BLOB_RECIBIDO
  BARRERA: espera a J2 con la entrada retenida            presencia = Cargando ───────────► (J1 lo ve: no esta caido)
     (plazo PlazoDeConfirmacion = 45+180+30 s)            retiene la entrada
                                                          SoltarPerfil: CIERRA el juego
                                                          desempaqueta (lo que habia -> <datos>\respaldos-perfil)
                                                          verifica por reempaquetado (mismo blob)
                                                          CargarPerfil: RELANZA y ENTRA (plazo de carga)
                                                          SellarAzar(azar del anfitrion)
                                                          suelta la entrada; presencia = la de su juego
  PERFIL_CONFIRMADO  ◄──────────────────────────────────  LOAD_READY ok
  BARRERA_FIN: suelta la entrada
```

- `[MEDIDO]` de `PERFIL_CARGANDO` a `PERFIL_INSTALADO`: 18,3 / 20,4 / 23,2 / 19,7 / 22,1 s (sala) y 19,4 / 24,9 /
  20,5 / 21,2 s (a mitad de combate).
- Si un paso del invitado falla (o vence su plazo): suelta su entrada, LOAD_READY ok=false (el anfitrion baja la
  barrera: no se queda parado por quien no pudo) y reintenta solo con espera 1, 2, 4... 15 s. `JuegoReal` sigue
  «conectado, cargando» mientras su juego esta cerrado a proposito, asi que el reintento NO cae al camino sin juego.
- Si el invitado no contesta: al vencer `PlazoDeConfirmacion` el anfitrion suelta su entrada y avisa
  (`BARRERA_VENCIDA`); NO expulsa a nadie (el enlace lo decide el latido). Si el invitado cae: se le deja de esperar.
- Puntos de reposo (`JuegoEnMarcha.CandidatoAReposo`): menu; pueblo o mazmorra aceptando entrada
  (`m_IsInputActive=1`) y NO en un pasillo; combate en `bs_turn_select_skill` / `bs_turn_select_targets`. Fuera de
  uno, el anfitrion sigue jugando (no se le retiene) hasta que llega o vence `PlazoDeReposo`: entonces
  `PERFIL_NO_PUBLICADO` con el porque («pasillo corH baldosa 3...»).
- `[DECISION]` quien publica y cuando: el Guardian con juego, SOLO, cada vez que admite a alguien (alta en curso), y
  a mano con la orden `publicar`. Si ni la carpeta ni el azar han cambiado no hay version nueva (`PERFIL_SIN_CAMBIOS`)
  y al recien llegado se le espera igual con la vigente.

### 15.6 Por que se CIERRA el juego en vez de salir al menu `[MEDIDO, dos veces]`

El encargo decia «salir al menu -> instalar -> entrar» (prueba E de `DDCoop.Juego`: 23,6 s, de mazmorra a mazmorra).
Con la partida de OTRA clase no vale: **el juego guarda en memoria la cabecera de la campana (en incursion o en el
pueblo) y no la relee al volver a entrar desde el menu.**

| Pasada | Estado del juego de Q al cambiarle la carpeta (pueblo -> mazmorra) | Al entrar |
|---|---|---|
| `20261005-152252-sala` | recien arrancado, en el menu, sin haber cargado nunca | cargo el PUEBLO; reescribio `persist.game.json` sin incursion y QUITO `persist.raid/map/loading_screen.json` del disco |
| `20261005-153603-combate` | habia entrado en su pueblo y salido al menu (`SalirAlMenu`) | lo mismo (lo cazo `JuegoEnMarcha.Entrar`: «no ha adoptado la partida instalada») |
| las dos, tras CERRAR el juego, reinstalar y RELANZAR | — | entra donde dice la partida (sala; `bs_turn_select_skill`) |

Asi que `SoltarPerfilAsync` = cerrar (WM_CLOSE) y `CargarPerfilAsync` = relanzar + entrar. Coste medido: 18 a 20 s en
total (menos que por el menu). Consecuencias: el pid del juego CAMBIA (`EVT JUEGO_RELANZADO pid=`), la ventana se
cierra y se abre, y el agente se inyecta otra vez en cada trasplante (mas exposicion al antivirus). `[SIN MEDIR]` si
de mazmorra a mazmorra (reparacion de H3) sigue compensando salir al menu; hoy se reinicia siempre.

### 15.7 El conjunto de generadores (`ConjuntoDeAzar`, sustituye a la tripleta en `IJuego`)

`u8 esquema · u8 n · n x (cadena nombre · u32 estado)`, nombres en `[a-z0-9_]`, orden ordinal (forma canonica).
Esquema 1: `rules`, `presentacion`, `anonimo`, `battle` (los nombres del agente). Donde esta cada uno:
`DDCoop.Juego\Compilaciones.cs` (por SHA-256 del ejecutable). Viaja en la entrada `0x0402 PERFIL_CON_AZAR` del
registro (la `0x0401` de D1 sigue valiendo para un anfitrion sin juego) y en la instantanea v2 del `LibroDePartida`.

- `[MEDIDO]` `battle` cuelga de la INCURSION, no del combate: en la sala de entrada, sin combate, ya existe (98209);
  en el menu y en el pueblo no. El conjunto de un anfitrion en mazmorra lleva siempre los cuatro.
- `[MEDIDO]` tras cargar a mitad de combate el invitado tenia `rules` 1571045692 y `presentacion` 2035175616 frente
  a 331157963 y 571678549 del anfitrion (`battle` ya coincidia: va en la partida); tras sellar, los cuatro iguales
  en dos lecturas separadas 5 s, con los dos juegos parados. En la sala de entrada ya coincidian antes de sellar
  (misma `-randomseed`, misma carga).
- `[DECISION]` el conjunto es el del instante de PUBLICAR y se sella 18-20 s despues: vale porque el anfitrion esta
  retenido en un punto de reposo y ahi no tira nadie (medido: iguales al final). Los mensajes de expedicion de la v1
  (0x030A, 0x0403, 0x0404, 0x0406, `HashDeJugador`) siguen con `TripletaAzar`: se alinean en E3 (C-3).

### 15.8 Consola: lo nuevo

Opciones: `--juego-raiz`, `--juego-usuario`, `--juego-plantillas`, `--juego-agente`, `--juego-ranura` (solo 1),
`--juego-semilla`, `--juego-ventana x,y`, `--juego-entrar`, `--plazo-carga <s>`. Ordenes de juego (bloquean hasta
hacerse): `entrar`, `menu` (sale al menu SIN cerrar), `sala <dx> <dy>`, `accion` (primer ATAQUE valido), `azar`,
`juego`, `actores`. Lineas nuevas:

```
EVT JUEGO_LANZANDO raiz="..." usuario="..." args="-randomseed 12345 -skipfeflowintro -enet_mp -window_pos 6000 200"
EVT JUEGO_PROGRESO segundos=4.5 texto="agente dentro; ladrido-al-andar=aplicado"
EVT JUEGO_LANZADO pid=N segundos=4.6 exe=<sha256> compilacion="sin Steam, build 25463639" perfil="..."      | EVT JUEGO_NO_LANZADO codigo= detalle=""
EVT JUEGO_RELANZADO pid=N exe=<sha256>                      (trasplante: OTRO proceso)
EVT JUEGO conectado=si pantalla=Combate incursion=si pulso=4
EVT JUEGO_DENTRO segundos=14.9 donde="..." | JUEGO_EN_MENU | JUEGO_EN_SALA linea="" | JUEGO_ACCION habilidad=3 guid=21 segundos= | JUEGO_SIN_ACCION | JUEGO_ORDEN_FALLIDA orden= codigo= detalle=""
EVT JUEGO_SITUACION vivo=si pantalla=Combate zona=rooG baldosa=0 combate=bs_turn_select_skill entrada_activa=si entrada_retenida=no actividad=589
EVT AZAR esquema=1 anonimo=12345 battle=967088002 presentacion=571678549 rules=331157963
EVT ACTORES 1:crusader:heroe:1 2:highwayman:heroe:4 ... 22:skeleton_common_A:monstruo:1
EVT PERFIL_AZAR version=1 esquema=1 anonimo=... (tras PERFIL_PUBLICADO, que no cambia de forma)
EVT BARRERA version=1 esperando=J2 plazo=255   ·   EVT BARRERA_FIN version=1 motivo="J2 ha cargado y no queda nadie por contestar"
EVT PERFIL_CARGANDO version=1 blob=<sha256> plazo=180        (el invitado EMPIEZA el trasplante)
EVT PRESENCIA jugador=J2 conectado=si donde=Cargando         (donde estan LOS DEMAS)
EVT PERFIL_NO_PUBLICADO por=alta jugador=J2 detalle=""       (la publicacion automatica no pudo)
EVT JUEGO_CERRADO ok=si                                      (antes de EVT FIN)
```

Codigos nuevos en `demonio.log` (componente `juego` salvo `BARRERA*`): `JUEGO_LANZADO`, `JUEGO_PANTALLA`,
`PUNTO_DE_REPOSO`, `ENTRADA_RETENIDA`, `ENTRADA_SUELTA`, `JUEGO_CERRADO_PARA_TRASPLANTE`, `JUEGO_RELANZADO`,
`JUEGO_DENTRO`, `AZAR_SELLADO` (dice lo que habia), `JUEGO_EN_MENU`, `JUEGO_CERRADO`, `JUEGO_SIN_CERRAR`, `BARRERA`,
`BARRERA_FIN`, `BARRERA_VENCIDA`, `JUEGO_SIN_RETENER`, `JUEGO_SIN_SOLTAR`.

### 15.9 Cambios de contrato de E2

| Cambio | Fichero | Por que |
|---|---|---|
| `ConjuntoDeAzar` + `EstadoDeGenerador`; `EscritorBinario.Azar` / `LectorBinario.Azar` | `Nucleo\Identificadores.cs`, `Protocolo\EscritorLector.cs` | C-2: conjunto con NOMBRE y version de esquema en vez de tres enteros por posicion |
| `IJuego.LeerTripletaAsync` / `SellarTripletaAsync` -> `LeerAzarAsync` / `SellarAzarAsync` (ROMPE: renombrados y de otro tipo) | `Nucleo\Componentes\JuegoYConfiguracion.cs` | idem. `TripletaAzar` se queda SOLO en los mensajes de expedicion de la v1 (E3) |
| `AccionCapturada.Previa` y `ResultadoAplicacion.Posterior`: `TripletaAzar` -> `ConjuntoDeAzar` (ROMPE) | idem | que todo `IJuego` hable del conjunto |
| `IJuego.SoltarPerfilAsync` (NUEVO, obligatorio) | idem | el paso que faltaba: el juego deja su carpeta ANTES de que se toque |
| `ForzarGuardadoAsync`: ahora «espera un punto de reposo y vuelve con la entrada RETENIDA»; `ResultadoGuardado.Azar` y `.Punto` (anadidos) | idem | guardado y generadores del MISMO instante, y que no caduquen al momento |
| `Tiempos.PlazoDeReposo` (60 s), `PlazoDeSalidaAlMenu` (45 s), `PlazoDeCarga` (180 s), `PlazoDeConfirmacion` (suma + 30) | idem | plazos del trasplante |
| `ConfiguracionDemonio.PublicarAlAdmitir` | idem | alta en curso |
| `EstadoJugador.Cargando = 8` (al final del enumerado: no renumera) | `Protocolo\TiposComunes.cs` | que el anfitrion vea «esta cargando», no «esta caido» |
| `JuegoDoble`: `Azar`, `Sellados`, `Llamadas` (orden), `Pausa`, `PerfilesSoltados` (antes `Tripleta`, `Selladas`) | `Nucleo\Dobles\OtrosDobles.cs` | probar el orden y los plazos |
| Registro: entrada `0x0402 PERFIL_CON_AZAR` e instantanea v2 del `LibroDePartida` (lee la v1); `PerfilVigente.Azar`; `ResultadoDePublicacion.SinCambios` | `Demonio\Partida.cs` | el azar viaja con el perfil |
| `CoordinadorDePartida`: parametro `publicarAlAdmitir`; eventos `AlPublicarPorAdmision`, `AlEmpezarAInstalar`, `AlEsperarCargas`, `AlSoltarBarrera`; `Instalando`, `EsperandoA`; `AlPerder` | idem | barrera y narracion |
| `Operaciones.RvaRules` (constante publica) DESAPARECE; `Operaciones(..., compilacion:)`; `Inyector.CargarAgente(..., configuracion:)` | `DDCoop.Juego` | tabla por compilacion |
| `OpcionesDeEjecucion.Juego`, `.EntrarAlArrancar`; la consola parte la linea en orden + argumentos | `Demonio\Configuracion.cs`, `Programa.cs` | opciones y ordenes de juego |

Ningun numero del cable ya existente cambia. Las 412 pruebas de Nucleo de D1 siguen verdes (2 retocadas por el
cambio de nombre) y hay 1 nueva.

### 15.10 Pruebas

```
dotnet build src\DDCoop.sln -nodeReuse:false -p:UseSharedCompilation=false      -> Build succeeded. 0 Warning(s) 0 Error(s)
dotnet test  src\DDCoop.sln -nodeReuse:false -p:UseSharedCompilation=false --no-build
  Passed!  - Failed:     0, Passed:     2, Skipped:     0, Total:     2, Duration: 17 ms - DDCoop.Reservas.Pruebas.dll (net9.0)
  Passed!  - Failed:     0, Passed:    13, Skipped:     0, Total:    13, Duration: 433 ms - DDCoop.Paridad.Pruebas.dll (net9.0)
  Passed!  - Failed:     0, Passed:   413, Skipped:     0, Total:   413, Duration: 767 ms - DDCoop.Nucleo.Pruebas.dll (net9.0)
  Passed!  - Failed:     0, Passed:    46, Skipped:     0, Total:    46, Duration: 894 ms - DDCoop.Blobs.Pruebas.dll (net9.0)
  Passed!  - Failed:     0, Passed:    21, Skipped:     0, Total:    21, Duration: 1 s - DDCoop.Sesion.Pruebas.dll (net9.0)
  Passed!  - Failed:     0, Passed:    53, Skipped:     5, Total:    58, Duration: 2 s - DDCoop.Juego.Pruebas.dll (net9.0)
  Passed!  - Failed:     0, Passed:    61, Skipped:     0, Total:    61, Duration: 7 s - DDCoop.Demonio.Pruebas.dll (net9.0)
  Passed!  - Failed:     0, Passed:    28, Skipped:     0, Total:    28, Duration: 9 s - DDCoop.Red.Pruebas.dll (net9.0)
  (637 pasan, 5 omitidas = las de juego real de DDCoop.Juego.Pruebas, 0 fallan; ~14 s)
powershell -NoProfile -ExecutionPolicy Bypass -File herramientas\e2e_h2\e2e_h2.ps1     -> codigo 0 (abajo)
```

- `tests\DDCoop.Demonio.Pruebas\TrasplanteConJuegoPruebas.cs` (8, con `JuegoDoble`): el orden del trasplante y la
  carpeta en cada paso; «Cargando» y barrera sin dar por caido a nadie en 83 s; plazo de carga vencido -> se dice,
  se sueltan las entradas y se reintenta; barrera vencida sin expulsar; el invitado se va; publicar al admitir (y
  sin version nueva si nada cambio); anfitrion sin punto de reposo; la entrada 0x0402 y la instantanea v2.
- `JuegoRealAdaptadorPruebas.cs` (6, con `JuegoDePega`): hilos (operaciones fuera del bucle, eventos y
  continuaciones dentro), plazos que se pasan al juego, errores -> `JuegoException`, reinicio para el trasplante
  (y que mientras tanto no se queda «sin juego»), cierre sin matar.
- `OpcionesDeJuegoPruebas.cs` (12): opciones `--juego-*`, las mal dadas, y que con un ejecutable fuera de la tabla el
  demonio sale con 2 sin abrir nada.
- `tests\DDCoop.Juego.Pruebas`: `CompilacionesPruebas` (4), `SeguimientoPruebas` (15).
- **`herramientas\e2e_h2\e2e_h2.ps1`** (`-Variante sala|combate|todas`; ~1 min por variante; cada pasada en
  `ejecuciones\<fecha>-<variante>\` con `demonio.log` de cada uno, `salida-*.txt`, `estado-P/Q.json`, `app-P/Q.log`).
  Salida real de la pasada de las 15:41:52 del 2026-10-05, variante `combate` (EXTRACTO: rutas acortadas con `...`,
  lineas largas cortadas, sin el volcado final de las lineas EVT; la salida entera esta en
  `herramientas\e2e_h2\ejecuciones\salida-e2e_h2-20261005-154155.txt`; la variante `sala` dio igual `BIEN`; la
  ultima pasada, ya con el guion definitivo, es `salida-e2e_h2-20261005-160441.txt`: `RESULTADO: BIEN`, 130 `[ok]`):

```
=== e2e_h2, variante 'combate' (2026-10-05 15:42:54) ===
[1] Puertos TCP en escucha antes: 43 distintos. El 34333 (defecto del cooperativo) esta libre y esta prueba NO lo abre: 127.0.0.1 con puerto 0 (efimero).
[2] Preparando las instancias P (anfitrion) y Q (invitado) del laboratorio
  [ok] P: instantanea ruinas-entrada restaurada (lo que habia, apartado en: ...\Darkest Laboratorio\usuarios\P\anteriores\20261005-204255)
  [ok] Q: instantanea pueblo-semana1 restaurada (OTRA partida; lo que habia, apartado en: ...\Darkest Laboratorio\usuarios\Q\anteriores\20261005-204256)
  [ok] la partida de la mazmorra SOLO esta en P (17 ficheros, con persist.raid.json); Q tiene otra (13 ficheros, sin incursion)
  [ok] huella de las partidas REALES antes: e3886ab2bee39fbb420589b184a5e89fe8c19f5901717e7115b2a12618a50b70 (51 ficheros)
[3] Ana (anfitrion): demonio + juego P; entra en su mazmorra
  [ok] memoria para lanzar el juego de Ana: 20397 MB disponibles, compromiso 87.3 %, vivas: []
  Ana: pid 15068  anfitrion --nombre Ana --datos ...\ejecuciones\20261005- ...
  [ok] Ana lanzo su juego: pid 32952 en 4.2 s, ejecutable 90c6d3c14c3f8984276c56e283d555ff61d7e95cc5da37bfdbab06ec86280b05 (en la tabla de compilaciones)
  [ok] Ana esta dentro de su mazmorra en 14.2 s: mazmorra, donde quedo al cargar
  [ok] Ana escucha en 127.0.0.1:61620 (efimero); aun no ha publicado nada
    Ana va a la sala de encima y hace DOS acciones de su combate
  [ok] Ana llego a la sala en 23.8 s: [2026-10-05 15:43:39] [INFO] [General] move to area 'rooG', tile 0
  [ok] accion 1 de Ana: habilidad 3 sobre el actor 21 (17.0 s)
    accion 2: al heroe de turno no le vale ninguna habilidad de ataque (JUEGO_SIN_ACCION): se publica aqui
  [ok] Ana ha hecho 1 accion(es) de su combate
  [ok] Ana esta A MITAD del combate, esperando orden: pantalla=Combate combate=bs_turn_select_skill
[4] Beto (unirse): demonio + juego Q; entra antes en SU campana (su pueblo)
  [ok] memoria para lanzar el juego de Beto: 20142 MB disponibles, compromiso 90.2 %, vivas: [P]
  Beto: pid 65940  unirse --nombre Beto --datos ...\ejecuciones\20261005-1 ...
  [ok] son dos demonios distintos (pid 15068 y pid 65940)
  [ok] Beto lanzo su juego: pid 29916 en 4.3 s (son dos juegos: pid 32952 y pid 29916)
  [ok] Beto esta dentro de SU campana en 12.4 s: pueblo
[5] Saludo, publicacion y trasplante
  [ok] Beto admitido como J2 por el Guardian J1
  [ok] paridad: ok=si, 0 diferencias (mismo ejecutable, mismos DLC, sin mods)
  [ok] Ana publica SOLA al admitir a Beto: version 1, blob c555ec6c5bd5b92060ee21e51b1d24bbb0af4f0c95245912d98b4f8da69e0bdf (187880 bytes, 17 ficheros)
  [ok] con sus generadores de ese instante: esquema=1 anonimo=12345 battle=967088002 presentacion=571678549 rules=331157963
  [ok] Ana retiene su entrada y espera a J2 (como mucho 255 s)
  [ok] Beto empieza el trasplante (plazo de carga 180 s)
  [ok] Ana ve a Beto CARGANDO (conectado, no caido)
  [ok] Beto REINICIA su juego para el trasplante (salir al menu no basta: el juego guarda en memoria la cabecera de la campana): pid 29916 cerrado con WM_CLOSE, pid 67556 nuevo
  [ok] Beto instalo a la primera (0 intentos fallidos)
  [ok] Beto instalo y entro en 19.4 s: 17 ficheros, 186731 bytes. Apartados 13 ficheros previos. Lo anterior esta en «...\ejecuciones\20261005-154254-combate\beto\datos\respaldos-perfil\profile_0-20261005-204428-124». El juego ha entrado: combate en  ...
  [ok] Ana recibe la confirmacion de J2
  [ok] Ana suelta su entrada: J2 ha cargado y no queda nadie por contestar
  [ok] Ana no dio por caido a Beto en ningun momento
  [ok] orden del trasplante en Beto (lineas de su demonio.log): ENTRADA_RETENIDA@9 < JUEGO_CERRADO_PARA_TRASPLANTE@11 < PERFIL_DESEMPAQUETADO@12 < JUEGO_RELANZADO@13 < JUEGO_DENTRO@17 < AZAR_SELLADO@18 < ENTRADA_SUELTA@19 < PERFIL_INSTALADO@20
    AZAR_SELLADO: Sellado v1{anonimo=12345 battle=967088002 presentacion=571678549 rules=331157963}; habia v1{anonimo=12345 battle=967088002 presentacion=2035175616 rules=1571045692}.
[6] (c) Generadores de azar en los dos juegos (orden 'azar' de cada demonio = agente dentro de cada juego)
    lectura 1: Ana  esquema=1 anonimo=12345 battle=967088002 presentacion=571678549 rules=331157963
    lectura 1: Beto esquema=1 anonimo=12345 battle=967088002 presentacion=571678549 rules=331157963
  [ok] lectura 1: rules coincide en los dos juegos (331157963 = 331157963)
  [ok] lectura 1: rules de Beto es el que publico Ana (331157963)
  [ok] lectura 1: presentacion coincide en los dos juegos (571678549 = 571678549)
  [ok] lectura 1: presentacion de Beto es el que publico Ana (571678549)
  [ok] lectura 1: anonimo coincide en los dos juegos (12345 = 12345)
  [ok] lectura 1: anonimo de Beto es el que publico Ana (12345)
  [ok] lectura 1: battle coincide en los dos juegos (967088002 = 967088002)
  [ok] lectura 1: battle de Beto es el que publico Ana (967088002)
    lectura 2: Ana  esquema=1 anonimo=12345 battle=967088002 presentacion=571678549 rules=331157963
    lectura 2: Beto esquema=1 anonimo=12345 battle=967088002 presentacion=571678549 rules=331157963
    Ana : vivo=si pantalla=Combate zona=rooG baldosa=0 combate=bs_turn_select_skill entrada_activa=si entrada_retenida=no actividad=589
    Beto: vivo=si pantalla=Combate zona=- baldosa=0 combate=bs_turn_select_skill entrada_activa=si entrada_retenida=no actividad=391
  [ok] los dos juegos estan en el mismo punto: pantalla=Combate combate=bs_turn_select_skill
  [ok] las dos entradas estan sueltas
  [ok] Beto aparece A MITAD del combate, en bs_turn_select_skill
    actores de Ana : 1:crusader:heroe:1 2:highwayman:heroe:4 7:plague_doctor:heroe:2 8:vestal:heroe:3 21:skeleton_common_A:monstruo:1 22:skeleton_common_A:monstruo:1
    actores de Beto: 1:crusader:heroe:1 2:highwayman:heroe:4 7:plague_doctor:heroe:2 8:vestal:heroe:3 22:skeleton_common_A:monstruo:1
  [ok] los 4 heroes estan en los mismos rangos en los dos juegos: 1:crusader:heroe:1 2:highwayman:heroe:4 7:plague_doctor:heroe:2 8:vestal:heroe:3
  [ok] los monstruos que ve Beto (22:skeleton_common_A:monstruo:1) estan igual en el juego de Ana
[7] (a) python estado_partida.py sobre los dos perfiles (herramienta del laboratorio)
    SECCION avisos IGUAL
    SECCION azar IGUAL
    SECCION feudo IGUAL
    SECCION ficheros IGUAL
    SECCION incursion IGUAL
    SECCION mapa IGUAL
    SECCION misiones IGUAL
    SECCION plantel IGUAL
    SECCION pueblo IGUAL
    RESUMEN zona=rooG casilla=1 oro=4660 heroes=4 inventario=5 salas=8 en_combate=True ronda=1 monstruos=1 semilla_battle=967088002
    NO CUENTA relojes de cada maquina: {"P": {"segundos_jugados": 904.40234, "guardado_en": "2026-10-05 15:43:56"}, "Q": {"segundos_jugados": 914.1859, "guardado_en": "2026-10-05 15:44:45"}}
    NO CUENTA contadores de estadisticas (suben con cada carga): {"P": {"ROOM_VISITED": 3, "HALLWAY_STEP_COMPLETED": 5, "MONSTER_DEFEATED": 1, "MONSTER_ENCOUNTERED": 2}, "Q": {"ROOM_VISITED": 4, "HALLWAY_STEP_COMPLETED": 5, "MONSTER_DEFEATED": 1, "MO ...
    NO CUENTA rango_combate sin escribir aun en una de las dos partidas: Reynauld: P=1 Q=None; Dismas: P=4 Q=None; Norman: P=3 Q=None; Bossard: P=2 Q=None
    VEREDICTO IGUALES
  [ok] estado_partida.py da lo mismo en P y en Q: feudo (oro), plantel (heroes), incursion (zona, casilla, inventario, combate: ronda, monstruos, iniciativa, semilla) y mapa; lo que no cuenta va en las lineas NO CUENTA
    (ficheros identicos byte a byte ahora, con los dos juegos dentro y guardando cada uno lo suyo: 13 de 17)
[8] (d) Lo que Beto tenia en su ranura
  [ok] hay 1 carpeta(s) de respaldo en beto\datos\respaldos-perfil
  [ok] apartado en profile_0-20261005-204428-124: estan los 13 ficheros que Beto tenia (11 identicos a la instantanea; el resto los reescribio su juego al entrar en su pueblo)
[9] (e) Despedida
  [ok] el demonio de Ana (pid 15068) termino solo, codigo 0
  [ok] Ana dijo EVT FIN codigo=0
  [ok] Ana cerro su juego con WM_CLOSE (EVT JUEGO_CERRADO ok=si)
  [ok] el juego de Ana (pid 32952) ya no esta vivo
  [ok] el demonio de Beto (pid 65940) termino solo, codigo 0
  [ok] Beto dijo EVT FIN codigo=0
  [ok] Beto cerro su juego con WM_CLOSE (EVT JUEGO_CERRADO ok=si)
  [ok] el juego de Beto (pid 67556) ya no esta vivo
  [ok] el juego anterior de Beto (pid 29916, el de antes del reinicio) tampoco
  [ok] Ana vio despedirse a Beto (JUGADOR_PERDIDO motivo=Adios), una sola vez
  [ok] no queda ningun DDCoop.Demonio vivo en la maquina (0)
  [ok] lab.py estado: la instancia P no esta viva
  [ok] lab.py estado: la instancia Q no esta viva
  [ok] el puerto efimero 61620 ya no esta en escucha
  [ok] el 34333 no lo ha abierto esta prueba
[10] (b) Registros de los dos juegos
  [ok] app.log de P (Ana): 1 carga de campana y despues '[2026-10-05 15:43:12] [INFO] [General] DungeonController: m_IsInputActive=1' (Ana no recargo: sigue en la suya)
  [ok] app.log de Q (Beto): 1 carga(s) de campana; tras la ultima, '[2026-10-05 15:44:44] [INFO] [General] DungeonController: m_IsInputActive=1', DESPUES de empezar el trasplante (15:44:27)
  [ok] huella de las partidas REALES despues: e3886ab2bee39fbb420589b184a5e89fe8c19f5901717e7115b2a12618a50b70 (51 ficheros): intacta
VARIANTE 'combate': BIEN
RESULTADO: BIEN - variante(s) sala y combate: los dos juegos quedaron en la misma partida, con los mismos generadores, y todo termino solo.
codigo de salida: 0
```

### 15.11 Lo que NO esta hecho, limites y riesgos

- **Regla del Circus: NO DETECTABLE AUN.** `JuegoReal` nunca da `PantallaJuego.Circo` (el registro no lo distingue;
  el laboratorio esta verificando el byte de modo arena). El codigo del demonio que se retira al verlo sigue probado
  solo con `JuegoDoble`.
- La variante `combate` hace UNA accion, no dos: tras la primera le toca a un heroe que no llega a ningun enemigo y
  `accion` solo sabe atacar (mover y pasar: `combate.py` del laboratorio, porte en E3). El anfitrion SI esta a mitad
  de combate (ronda 1, un monstruo muerto, `bs_turn_select_skill`).
- Lo que tras el trasplante NO es identico en las dos partidas `[MEDIDO]`: los contadores de estadisticas
  (`ROOM_VISITED` +1 y `MONSTER_ENCOUNTERED` +1 en quien carga), los relojes de `persist.game.json` y, a mitad de
  combate, `rango_combate` de los heroes sin escribir en la partida del invitado hasta su siguiente guardado (en el
  juego los rangos coinciden: orden `actores`). `comparar_estado.py` los imprime como `NO CUENTA`. Una huella de
  estado por turno (C-3) tendra que dejarlos fuera.
- Punto de reposo con la zona DESCONOCIDA (recien cargado, el registro no la dice): se acepta aunque fuera un pasillo.
  Y con el dialogo de BOTIN abierto el registro no lo distingue de una sala en reposo. `[SIN MEDIR]` los dos.
- La porteria retiene tambien el «soltar tecla»: al retener se sueltan las teclas de andar con eventos propios
  `[PLAUSIBLE, sin medir con un jugador de verdad]`.
- Un invitado que llega cuando ya hay un perfil vigente y el anfitrion se ha movido instala DOS veces (el vigente y,
  al momento, el que el anfitrion publica por su alta). `[PENDIENTE]`
- El anfitrion NO retiene su entrada mientras el invitado baja el blob y antes de publicar: solo desde el punto de
  reposo. Si el anfitrion esta en un pasillo o a mitad de animacion, la publicacion espera hasta 60 s y, si no llega
  a un punto de reposo, no se publica (lo dice; nadie reintenta solo). `[PENDIENTE]`
- Si el demonio muere sin pasar por su cierre, su juego se queda abierto (no se mata nada): en pruebas,
  `--vida-maxima`. Si el JUGADOR cierra el juego, el demonio queda «sin juego» y no lo relanza.
- Plantillas de 1280x720 en espanol y ranura 1 (C-6). `--juego-plantillas` apunta hoy a las del laboratorio.
- La guarda de memoria la pone quien lanza el demonio, no el demonio.
- Todo medido en UNA maquina, sin mods, con un «jugador» que no toca nada, pocas pasadas (ver 15.10). Sin medir:
  dos maquinas (X-8), con mods (X-4), pueblo -> pueblo, mazmorra -> pueblo, tres o cuatro jugadores con juego.
- El ejecutable sin Steam abre su UDP 33333 en todas las interfaces al lanzarse (es del juego; el segundo no puede y
  no pasa nada): no es del cooperativo, pero conviene saberlo al mirar puertos.

### 15.12 Trampas pisadas en E2

1. `[MEDIDO]` 15.6: salir al menu NO basta para cambiarle la partida al juego.
2. `[MEDIDO]` `battle` existe en toda la incursion (15.7): sellar el conjunto de un anfitrion en mazmorra en un juego
   que ha cargado el pueblo falla entero («el generador battle no existe ahora»): fue la primera pista de la trampa 1.
3. `dotnet sln add` del SDK 9 anade las plataformas x64 y x86 a TODA la solucion (140 lineas): los dos proyectos de
   `DDCoop.Juego` se anadieron al `.sln` a mano.
4. Una prueba de consola de D1 exige la SECUENCIA exacta de lineas `EVT`: una linea nueva que salga siempre la rompe
   (por eso `PRESENCIA` solo cuenta a los demas y `PERFIL_AZAR` es una linea aparte tras `PERFIL_PUBLICADO`, cuya
   forma tambien esta fijada por `e2e_d1.ps1`).
5. xunit avisa (xUnit1031) de `.Wait()` / `.Result` DENTRO de un metodo de prueba: en un metodo auxiliar no. La
   solucion compila con 0 avisos.
6. `IrASala` devuelve la linea de LLEGADA a la sala (`move to area 'rooG'`), no `Battle!`, que sale justo despues.
7. En PowerShell, `[IO.File]::ReadAllText` con ruta relativa usa el directorio del PROCESO, no el de `Set-Location`.
8. `[MEDIDO]` Un proceso con codigo de salida ya puesto (lo que miran `ProcesoJuego.CierreNormal` y `lab.py`) puede
   seguir un instante en la lista de procesos (`Get-Process`) mientras Windows suelta su memoria: la pasada de las
   16:00 lo pillo ahi con el juego del anfitrion, en las dos variantes. `e2e_h2.ps1` ahora ESPERA a que desaparezca
   (0 a 0,2 s medidos) en vez de mirarlo una vez; no se mata nada.
9. Con la instancia A del laboratorio viva, lanzar el segundo juego de la prueba hace TRES: la guarda pide el
   compromiso de memoria por debajo del 90 % y `e2e_h2.ps1` espero 5 minutos dos veces (lo dice y sigue solo).

## Catalogo: mensajes que D1 USA de verdad

Grupo 0x0: HELLO, PARITY_MANIFEST, PARITY_VERDICT, WELCOME, REJECT, HEARTBEAT, DIRECTORY, BYE, JOURNAL_APPEND,
JOURNAL_ACK, JOURNAL_FETCH, JOURNAL_SNAPSHOT. Grupo 0x1: PRESENCE. Grupo 0x5: BLOB_OFFER, BLOB_WANT, BLOB_CHUNK,
BLOB_DONE, LOAD_READY (provisional, 7.2). Grupo 0x6: PEER_LOST. El resto del catalogo esta codificado y probado en
Nucleo, pero ningun componente lo manda todavia. E2 no anade ningun mensaje: usa los mismos, mas el valor
`Cargando` de PRESENCE y la entrada `0x0402` del registro.
