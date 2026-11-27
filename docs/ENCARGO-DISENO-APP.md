# Encargo de diseño de la App del cooperativo (para `/design`)
**Qué es:** el encargo para diseñar las pantallas de la App con la que el dueño y sus amigos juegan juntos. **Cuándo leerlo:** al lanzar `/design` o al retocar cualquier pantalla de la App.
**Estado:** VIVO — escrito el 16-oct-2026. **Fuente de verdad:** `docs\DISENO-APP.md` (qué hace cada pestaña) y el código de `src\DDCoop.App\`. **Sirve para:** tener un lienzo aprobado con el que rehacer la ventana.

Se diseña siguiendo `%USERPROFILE%\.claude\prompts\diseno-de-interfaces.md` entero, lista final incluida.

## 0. El encargo

- **Pantallas:** Sala (crear partida; unirse por IP, por código corto o buscando en la red local), Reparto (qué héroes lleva cada jugador), Actividad (qué está haciendo cada uno, en vivo) y el indicador de turno pequeño que va encima del juego.
- **Quién la usa:** el dueño (Steven) y de uno a tres amigos, jugadores de Darkest Dungeon, en su PC con Windows; sesiones de una o dos horas; no saben ni deben saber cómo funciona por dentro.
- **Tarea principal:** juntarse en una partida, repartir los héroes y, durante el juego, saber en un vistazo **a quién le toca y qué acaba de hacer el otro**.
- **Lo más importante de la vista:** en Sala, unirse sin fallar; en Actividad, quién tiene el turno ahora.
- **Datos reales con los que se diseña** (de las pruebas del 16-oct-2026): jugadores «Ana» (J1, anfitriona) y «Beto» (J2); héroes Reynauld, Dismas, Bossard y Norman; acciones reales como «Beto: Norman usa Juicio sobre el esqueleto del rango 1», «Ana lleva al grupo a la sala de la derecha», «Reparando: los dos juegos se separaron, unos 20 s»; partida encontrada en la red local con «2/4 jugadores».
- **Sistema visual del proyecto:** la superposición ya usa colores aptos para daltónicos por jugador (ver `docs\DISENO-APP.md`); no hay más tokens.

## Lo que pidió el dueño, con sus palabras

- «Una UI bien puesta para saber qué acciones hace mi amigo».
- «Qué personajes están siendo controlados por mi amigo, tipo P1 o P2 o sus nombres».
- «Unirse a un amigo, ver las partidas en local o conectarte directamente a la IP».

## Límites

- Es una ventana de escritorio (WinForms). El lienzo de `/design` es la referencia visual con la que se rehace; no se convierte en una web.
- Anchos que importan: la ventana a 1280 px y a 2560 px de pantalla, y una ventana estrecha de unos 768 px. El indicador de turno va pequeño y no tapa la zona de combate del juego.
- No hay nombres de Steam (el cooperativo usa la versión del juego sin Steam): se muestra el nombre que escribe cada jugador y su etiqueta J1..J4.
- Estados que hay que dibujar: buscando partidas (y ninguna encontrada), error al conectar con qué corregir, esperando a que el otro cargue, reparando, y el jugador que se cae.
