using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using DDCoop.App.Logica;

namespace DDCoop.App.Pruebas;

/// <summary>
/// PUNTA A PUNTA DE LA APP SIN EL JUEGO (aceptacion de H5a; guion: herramientas\e2e_h5a\e2e_h5a.ps1). La logica de
/// la App lanza DEMONIOS DE VERDAD (DDCoop.Demonio.exe, procesos aparte) en 127.0.0.1 con puerto 0 y los maneja por su
/// consola, como lo hara con el juego real. El juego es el de mentira (--juego-doble) o ninguno: nunca Darkest. Todo
/// demonio lleva --vida-maxima por si la prueba muere; al acabar, todos terminan SOLOS (orden «salir»), nunca se mata
/// nada. Se comprueba SOBRE LO QUE IMPRIME CADA DEMONIO, no creyendo a la App.
/// </summary>
[Trait("Categoria", "E2E")]
public class PuntaAPuntaPruebas
{
    private static readonly TimeSpan Plazo = TimeSpan.FromSeconds(60);
    private static readonly Regex AccionDeHeroe = new(@"origen=(J\d+) accion=""(?:Habilidad|Mover|Campamento|Pasar|Objeto|Retirada) (H\d+)", RegexOptions.Compiled);

    private static AppCooperativa NuevaApp(string carpeta, string nombre, JuegoDeLaSala juego, string carpetaJuego = "")
    {
        var app = new AppCooperativa(new CarpetasDeLaApp(carpeta), carpetaDeLaApp: AppContext.BaseDirectory) { VidaMaximaDeDemonios = 300 };
        app.Config.Nombre = nombre;
        app.Config.Juego = juego;
        app.Config.CarpetaJuego = carpetaJuego;
        Assert.NotNull(app.RutaDelDemonio);
        return app;
    }

    private static string[] Commits(SesionDeLaApp s) => s.Lineas().Where(l => l.StartsWith("EVT COMMIT ", StringComparison.Ordinal)).ToArray();

    [Fact]
    public async Task Cuatro_jugadores_reparto_tipo_BG3_testigo_de_lider_y_mision_entera_con_el_juego_de_mentira()
    {
        var carpeta = Temporal.Nueva("e2e-cuatro");
        using var ana = NuevaApp(Path.Combine(carpeta, "ana"), "Ana", JuegoDeLaSala.Doble);
        AmigoSimulado[] amigos = [];
        var capturas = Temporal.Capturas();
        var indicadorMal = new ConcurrentBag<string>();
        var vistos = new ConcurrentDictionary<string, int>();
        try
        {
            // 1. Ana crea la partida (puerto efimero) y su juego de mentira esta en la mazmorra con 4 heroes.
            var r = ana.Crear("127.0.0.1", 0);
            Assert.True(r.Hecha, r.Detalle);
            var v = await ana.Sesion.EsperarAsync(x => x.Escuchando.Length > 0 && x.Heroes.Count == 4, Plazo, "Ana escuchando con 4 heroes");
            Assert.True(v.SoyAnfitrion);
            Assert.Matches(@"^127\.0\.0\.1:\d+$", v.Escuchando);

            // 2. Tres amigos simulados (cada uno su demonio) se unen y reciben la partida.
            foreach (var _ in AppCooperativa.NombresDeAmigos)
            {
                var a = ana.AnadirAmigoSimulado();
                Assert.True(a.Hecha, a.Detalle);
            }

            Assert.False(ana.AnadirAmigoSimulado().Hecha); // la partida ya esta llena (4)
            amigos = ana.Amigos.ToArray();
            var todas = new[] { ana.Sesion }.Concat(amigos.Select(a => a.Sesion)).ToArray();
            v = await ana.Sesion.EsperarAsync(x => x.Jugadores.Count(j => j.Conectado && j.Nombre.Length > 0) == 4, Plazo, "4 jugadores conectados con nombre");
            // Los tres llegan a la vez: el orden de J2..J4 lo decide quien saluda antes.
            Assert.Equal(["Ana", "Beto", "Carla", "Dario"], v.Jugadores.Select(j => j.Nombre).Order(StringComparer.Ordinal));
            Assert.Equal("Ana", v.Jugadores[0].Nombre);
            foreach (var a in amigos)
                await a.Sesion.EsperarAsync(x => x.Fase == FaseDeSala.EnSala && x.PartidaInstalada.Length > 0 && x.Paridad.Ok == true, Plazo, a.Nombre + " dentro con la partida");

            // 3. Reparto tipo Baldur's Gate 3: el anfitrion reparte equitativo (uno por jugador) y lo aplica.
            var plan = PlanDeReparto.Desde(ana.Sesion.Vista);
            plan.RepartirEquitativo();
            Assert.Equal("reparto J1=1 J2=2 J3=7 J4=8", plan.OrdenDeConsola());
            Assert.True(ana.Sesion.FijarReparto(plan).Hecha);
            foreach (var s in todas) await s.EsperarAsync(x => x.Reparto.Count == 4 && x.Reparto.Values.Distinct().Count() == 4, Plazo, "reparto confirmado");
            Assert.False(amigos[0].Sesion.FijarReparto(plan).Hecha); // solo el anfitrion reparte

            // 4. Testigo de lider para Ana; lo ven todos.
            Assert.True(ana.Sesion.FijarLider("J1").Hecha);
            foreach (var s in todas) await s.EsperarAsync(x => x.Lider == "J1", Plazo, "testigo de lider");

            // El indicador de turno de CADA App dice «TE TOCA» si y solo si el turno es suyo.
            foreach (var s in todas)
            {
                s.AlEvento += (l, vista) =>
                {
                    if (l.Codigo is not ("TURNO" or "TURNO_LIDER")) return;
                    vistos.AddOrUpdate(l.Codigo, 1, (_, n) => n + 1);
                    var mio = l.Si("mio");
                    var dice = vista.Indicador.StartsWith("TE TOCA", StringComparison.Ordinal) || vista.Indicador.StartsWith("LIDERAS", StringComparison.Ordinal);
                    if (mio != dice)
                        indicadorMal.Add($"{vista.NombrePropio}: {l.Cruda} -> «{vista.Indicador}»");
                    if (!mio && vista.JugadorDelIndicador != (l.Codigo == "TURNO" ? l["dueno"] : l["lider"]))
                        indicadorMal.Add($"{vista.NombrePropio}: color de {vista.JugadorDelIndicador} y no del dueno: {l.Cruda}");
                };
            }

            // 5. Abrir: el primer turno es del LIDER (Ana) en la entrada. Se captura la ventana en vivo con 4 jugadores.
            Assert.True(ana.Sesion.AbrirExpedicion().Hecha);
            v = await ana.Sesion.EsperarAsync(x => x.Turno is { DeLider: true, Mio: true, Punto: "Reposo" }, Plazo, "primer turno de lider");
            Assert.StartsWith("LIDERAS", v.Indicador);
            using (var ventana = new VentanaEnVivo(ana))
            {
                Assert.Equal(4, ventana.En(w => w.Reparto.Columnas));
                Assert.StartsWith("LIDERAS", ventana.En(w => w.Expedicion.TextoDelIndicador));
                ventana.En(w => Capturador.Pestanas(w, capturas, "en-vivo-4-jugadores", "Sala", "Reparto", "Expedición"));
                ventana.En(w => Capturador.Superposicion(w, capturas, "en-vivo-4-jugadores"));
            }

            // 6. Ana lleva la mazmorra (politica del mapa fijo del doble) y juega sus turnos; los amigos, los suyos.
            var politica = new PoliticaDelDoble();
            using var auto = new AutoJugador(ana.Sesion, politica);
            var primera = politica.Orden("Reposo")!;
            Assert.True(ana.Sesion.DarOrdenDeLider(OrdenesDelLider.Para("Reposo")[0], primera.Split(' ')[^1]).Hecha);
            v = await ana.Sesion.EsperarAsync(x => x.MisionTerminada, TimeSpan.FromSeconds(120), "mision terminada");
            foreach (var a in amigos) await a.Sesion.EsperarAsync(x => x.MisionTerminada, Plazo, a.Nombre + " ve la mision terminada");
            Assert.True(v.CombatesTerminados >= 1, "hubo al menos un combate");

            // 7. Lo MEDIDO sobre lo que imprimio cada demonio.
            var deAna = Commits(ana.Sesion);
            Assert.True(deAna.Length >= 10, $"el Guardian ordeno {deAna.Length} acciones");
            foreach (var a in amigos) Assert.Equal(deAna, Commits(a.Sesion)); // mismos COMMIT, mismo orden, en los 4
            var reparto = ana.Sesion.Vista.Reparto;
            var deHeroe = deAna.Select(c => AccionDeHeroe.Match(c)).Where(m => m.Success).ToArray();
            Assert.NotEmpty(deHeroe);
            Assert.All(deHeroe, m => Assert.Equal(reparto[int.Parse(m.Groups[2].Value[1..])], m.Groups[1].Value)); // cada heroe lo decidio SU dueno
            foreach (var a in amigos)
            {
                var suyo = ana.Sesion.Vista.Jugadores.Single(j => j.Nombre == a.Nombre).Id;
                Assert.NotEmpty(a.Jugador.Heroes);
                Assert.All(a.Jugador.Heroes, h => Assert.Equal(suyo, reparto[int.Parse(h[1..])]));
            }

            Assert.True(auto.OrdenesDeLider >= 5, "Ana decidio como lider");
            Assert.Empty(indicadorMal);
            Assert.True(vistos.GetValueOrDefault("TURNO") > 0 && vistos.GetValueOrDefault("TURNO_LIDER") > 0);
            foreach (var s in todas)
            {
                Assert.DoesNotContain(s.Lineas(), l => Regex.IsMatch(l, "^EVT (ORDEN_FALLIDA|ORDEN_DESCONOCIDA|DESINCRONIZACION|EXPEDICION_DETENIDA|ACCION_NO_APLICADA|INTENTO_RECHAZADO) "));
                Assert.DoesNotContain(s.Errores(), e => e.StartsWith("ERROR", StringComparison.Ordinal));
            }

            using (var ventana = new VentanaEnVivo(ana))
            {
                Assert.Equal("Misión 1 terminada", ventana.En(w => w.Expedicion.TextoDelIndicador));
                ventana.En(w => Capturador.Pestanas(w, capturas, "en-vivo-fin", "Expedición", "Diagnóstico"));
            }
        }
        finally
        {
            Assert.True(await ana.SalirAsync(TimeSpan.FromSeconds(60)), "todos los demonios terminaron solos");
        }

        // 8. Todos terminaron solos y bien.
        foreach (var s in new[] { ana.Sesion }.Concat(amigos.Select(a => a.Sesion)))
        {
            Assert.Contains("EVT FIN codigo=0", s.Lineas());
            Assert.False(s.EnMarcha);
            Assert.Equal(FaseDeSala.Terminado, s.Vista.Fase);
        }
    }

    [Fact]
    public async Task Sin_juego_la_paridad_dice_por_que_no_y_con_la_misma_instalacion_llega_la_campana_importada()
    {
        var carpeta = Temporal.Nueva("e2e-paridad");
        var juegoAna = Temporal.JuegoDePega(Path.Combine(carpeta, "juego-ana"), "arena_mp", "crimson_court");
        var juegoBeto = Temporal.JuegoDePega(Path.Combine(carpeta, "juego-beto"), "arena_mp");
        using var ana = NuevaApp(Path.Combine(carpeta, "ana"), "Ana", JuegoDeLaSala.SinJuego, juegoAna);
        using var beto = NuevaApp(Path.Combine(carpeta, "beto"), "Beto", JuegoDeLaSala.SinJuego, juegoBeto);
        var capturas = Temporal.Capturas();
        try
        {
            // 1. Ana importa una COPIA de una campana (un Steam de pega con una partida de laboratorio) y crea la partida.
            var (_, ranura) = ImportadorPruebas.SteamDePega(carpeta);
            var importada = ana.ImportarCampana(ranura);
            Assert.True(importada.Ok, importada.Detalle);
            Assert.True(ana.HayCampanaImportada);
            Assert.True(ana.PlanParaCrear("127.0.0.1", 0).PublicarAlArrancar);
            Assert.True(ana.Crear("127.0.0.1", 0).Hecha);
            var va = await ana.Sesion.EsperarAsync(x => x.Escuchando.Length > 0 && x.VersionDePartida >= 1, Plazo, "Ana publica la campana");

            // 2. Beto tiene un DLC menos: el anfitrion no le deja entrar y su App dice por que y como arreglarlo.
            Assert.True(beto.Unirse(va.Escuchando).Hecha);
            var vb = await beto.Sesion.EsperarAsync(x => x.Fase == FaseDeSala.Rechazado && x.Paridad.Diferencias.Count > 0, Plazo, "rechazo por paridad");
            Assert.Equal("Paridad", vb.Rechazo);
            Assert.False(vb.Paridad.Ok);
            var dlc = Assert.Single(vb.Paridad.Diferencias, d => d.Clase == "DlcCarpeta");
            Assert.True(dlc.Bloquea);
            Assert.Equal("DLC instalados", dlc.QueEs);
            Assert.Contains("crimson_court", dlc.Texto);
            Assert.Equal("Instala o quita DLC hasta tener los mismos que el anfitrión.", dlc.ComoArreglarlo);
            using (var ventana = new VentanaEnVivo(beto))
            {
                Assert.StartsWith("NO COMPATIBLE", ventana.En(w => w.Paridad.Resumen));
                ventana.En(w => Capturador.Pestanas(w, capturas, "en-vivo-rechazo", "Sala", "Paridad"));
            }

            Assert.True(await beto.SalirAsync(TimeSpan.FromSeconds(60)));

            // 3. Beto «instala» el DLC que le faltaba y vuelve: entra y recibe la campana de Ana, identica fichero a fichero.
            Directory.CreateDirectory(Path.Combine(juegoBeto, "dlc", "crimson_court"));
            Assert.True(beto.Unirse(va.Escuchando).Hecha);
            vb = await beto.Sesion.EsperarAsync(x => x.Fase == FaseDeSala.EnSala && x.PartidaInstalada.Length > 0, Plazo, "Beto dentro con la campana");
            Assert.True(vb.Paridad.Ok);
            Assert.Equal(ImportadorDeCampana.Huellas(ana.Carpetas.Perfil), ImportadorDeCampana.Huellas(beto.Carpetas.Perfil));
            Assert.Equal(ImportadorDeCampana.Huellas(ranura), ImportadorDeCampana.Huellas(beto.Carpetas.Perfil));
            await ana.Sesion.EsperarAsync(x => x.Jugador("J2") is { Conectado: true, ParidadOk: true, Nombre: "Beto" }, Plazo, "Ana ve a Beto compatible");
            await beto.Sesion.EsperarAsync(x => x.Jugador("J1") is { Nombre: "Ana" }, Plazo, "Beto sabe como se llama Ana");
            Assert.False(beto.ImportarCampana(ranura).Ok); // con la partida en marcha no se importa

            // 4. Paquete de diagnostico: lleva registros y lineas, nada de partidas.
            var paquete = ana.GuardarPaqueteDeDiagnostico();
            using var zip = System.IO.Compression.ZipFile.OpenRead(paquete);
            var nombres = zip.Entries.Select(e => e.FullName).ToArray();
            Assert.Contains("entorno.txt", nombres);
            Assert.Contains(nombres, n => n.StartsWith("app/eventos-", StringComparison.Ordinal));
            Assert.Contains(nombres, n => n.StartsWith("demonio/", StringComparison.Ordinal) && n.EndsWith("demonio.log", StringComparison.Ordinal));
            Assert.DoesNotContain(nombres, n => n.Contains("persist.", StringComparison.Ordinal) || n.Contains("sesion.json", StringComparison.Ordinal));
        }
        finally
        {
            Assert.True(await beto.SalirAsync(TimeSpan.FromSeconds(60)));
            Assert.True(await ana.SalirAsync(TimeSpan.FromSeconds(60)));
        }

        Assert.Contains("EVT FIN codigo=0", ana.Sesion.Lineas());
        Assert.Contains("EVT FIN codigo=0", beto.Sesion.Lineas());
    }
}
