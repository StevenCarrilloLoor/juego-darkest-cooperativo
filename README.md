# Cooperativo de Darkest Dungeon

Un mod para jugar la **campaña de Darkest Dungeon 1 en cooperativo**, de 2 a 4 jugadores por red local o por una VPN
como ZeroTier. Todos entran en la misma mazmorra y cada jugador lleva sus héroes, con un reparto parecido al de
Baldur's Gate 3. Cada uno juega en su propia copia del juego y el cooperativo mantiene las partidas iguales.

Es un proyecto personal sin relación con Red Hook Studios. No incluye ningún fichero del juego: cada jugador necesita
su propio Darkest Dungeon.

## Estado

**En desarrollo.** Probado en un solo PC con dos juegos reales: combate y misión cooperativos, la App que abre el
juego y el lanzador de un clic. **Aún no se ha probado entre dos PCs distintos.**

**Versión del juego:** el cooperativo reconoce el ejecutable del juego por su huella y solo funciona con la
compilación de Steam **25463639**. Steam publicó la **26437048** el 4 de noviembre de 2026 y **todavía no está
soportada**: con ella el lanzador se niega a abrir el juego.

## Requisitos

- Windows 10 u 11.
- Darkest Dungeon (Steam) con sus DLC. Todos los jugadores deben tener los mismos.
- Para jugar: el «.NET Desktop Runtime 9» de Microsoft (x64), que se descarga de
  <https://dotnet.microsoft.com/es-es/download/dotnet/9.0>.
- Para compilar: el SDK de .NET 9. El lanzador se compila con el `csc.exe` de .NET Framework 4.8, que ya trae Windows.
- Para jugar con otros PCs: estar en la misma red, por ejemplo con ZeroTier.

## Cómo se usa

Descarga de la página de **Releases** la carpeta para jugadores: el lanzador `Cooperativo Darkest Dungeon.exe`, el
paquete `.zip` y su `.sha256`, todo en la misma carpeta. Doble clic en el lanzador. La primera vez comprueba el
juego y el runtime, instala el cooperativo en tu usuario de Windows y abre la App. Las siguientes veces abre la App
directamente. En la App, pestaña «Sala»: crear una partida, o unirse por IP, por código o buscando en la red local.

Si tus Documentos están en OneDrive, el instalador se para para no tocar tus ficheros y explica qué hacer.

## Cómo se compila

```
dotnet build src\DDCoop.sln -nodeReuse:false -p:UseSharedCompilation=false
dotnet test  src\DDCoop.sln -nodeReuse:false -p:UseSharedCompilation=false --no-build
```

- Lanzador (.NET Framework 4.8): `powershell -NoProfile -ExecutionPolicy Bypass -File herramientas\lanzador\compilar-lanzador.ps1`
- Paquete para jugadores: `powershell -NoProfile -ExecutionPolicy Bypass -File herramientas\paquete-amigo\crear-paquete.ps1`
- `src\lib\DDModManager.Core.dll` viene del Gestor de Mods de Darkest Dungeon
  (<https://github.com/StevenCarrilloLoor/juego-darkest-gestor-de-mods>).

Algunas pruebas necesitan datos que no se publican: partidas de la campaña de pruebas (`src\tests\datos\`) y el
laboratorio hermano `..\Darkest Laboratorio`, que maneja el juego real para las pruebas de extremo a extremo. Sin
ellos, esas pruebas fallan o se saltan. Las pruebas con el juego real se activan con `DDCOOP_PRUEBAS_CON_JUEGO=1`.

## Cómo está hecho

- `src\DDCoop.Agente`: código C# que se carga dentro del juego con hostfxr y se engancha a su bucle de eventos.
- `src\DDCoop.Juego`: control del juego desde fuera (lanzar, entrar, combate, mazmorra, trasplante de partidas).
- `src\DDCoop.Demonio`, `DDCoop.Red`, `DDCoop.Sesion`, `DDCoop.Nucleo`: el programa de fondo de cada jugador y el
  protocolo entre ellos.
- `src\DDCoop.App`: la App de escritorio (WinForms). `src\DDCoop.Instalador`: el instalador. `src\DDCoop.Lanzador`:
  el lanzador de un clic.
- `docs\`: el diseño de cada parte. `AGENTS.md`: la guía de trabajo, escrita para las IAs que desarrollan el
  proyecto.

## Lo que no está en el repositorio

Partidas y guardados, evidencias de las pruebas (registros del juego y capturas), la investigación con desensamblados
del ejecutable, copias de seguridad y los ejecutables compilados, que van en Releases.
