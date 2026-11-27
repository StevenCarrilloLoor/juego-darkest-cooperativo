using DDCoop.Demonio;
using DDCoop.Juego;

namespace DDCoop.Demonio.Pruebas;

/// <summary>
/// [E3b] La expedicion por decisiones en <see cref="JuegoReal"/> SIN abrir el juego (con <see cref="JuegoDePega"/>
/// por debajo): puntos que llegan como eventos en el bucle, consulta del punto con los generadores de AHORA, porteria
/// por zonas segun la captura, interpretacion de lo retenido (sin adivinar), aplicar y los fallos provocados. Y
/// <see cref="PartidaEnDisco"/> contra las INSTANTANEAS reales del laboratorio (solo lectura): ranuras y huella de
/// estado. Lo que esto NO prueba es el juego: eso es `herramientas\e2e_h3`.
/// </summary>
public class ExpedicionConJuegoPruebas
{
    private static readonly TimeSpan PlazoReal = TimeSpan.FromSeconds(10);

    /// <summary>La instantanea `ruinas-entrada` del laboratorio (grupo de 4 en Ruinas), o null si no hay laboratorio.</summary>
    private static string? Instantanea(string etiqueta)
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d is not null && !Directory.Exists(Path.Combine(d.FullName, "Darkest Laboratorio"))) d = d.Parent;
        if (d is null) return null;
        var perfil = Path.Combine(d.FullName, "Darkest Laboratorio", "instantaneas", etiqueta, "profile_0");
        return File.Exists(Path.Combine(perfil, "persist.roster.json")) ? perfil : null;
    }

    private static (JuegoReal Juego, JuegoDePega Pega, BucleManual Bucle, RegistroEnMemoria Registro) Montar(string? perfil = null)
    {
        var bucle = new BucleManual();
        var registro = new RegistroEnMemoria(bucle.Reloj);
        var pega = perfil is null ? new JuegoDePega() : new JuegoDePega { CarpetaPerfil = perfil };
        var juego = new JuegoReal(registro, Tiempos.PorDefecto, progreso => pega.Relanzado());
        juego.Enlazar(bucle);
        Hecho(juego.ArrancarAsync());
        return (juego, pega, bucle, registro);
    }

    private static T Esperar<T>(Task<T> tarea)
    {
        Assert.True(tarea.Wait(PlazoReal), "la operacion del juego no termino");
        return tarea.Result;
    }

    private static void Hecho(Task tarea) => Assert.True(tarea.Wait(PlazoReal), "la operacion del juego no termino");

    /// <summary>Espera a que el vigia encole algo y lo corre en el bucle.</summary>
    private static void Correr(BucleManual bucle, Func<bool> hasta)
    {
        Assert.True(SpinWait.SpinUntil(() =>
        {
            bucle.Drenar();
            return hasta();
        }, PlazoReal), "no llego lo esperado al bucle");
    }

    private static readonly LecturaDeCombate TurnoDeH7 = LecturaDeCombate.Analizar(
        "raid=1 app=8 arena=0 estado=30 ronda=1 indice=0 turnos=6 actor=h:7 directo=h:7 mascara=2 habilidad=incision objetivos=- orden=h:7");

    // -----------------------------------------------------------------------------------------------------
    // PartidaEnDisco contra las instantaneas reales del laboratorio
    // -----------------------------------------------------------------------------------------------------

    [Fact]
    public void Las_ranuras_de_cada_heroe_salen_de_la_partida_en_su_orden()
    {
        if (Instantanea("ruinas-entrada") is not { } perfil) return;   // sin laboratorio no hay nada que medir
        var ranuras = PartidaEnDisco.Ranuras(perfil);
        Assert.Equal(new[] { 1, 2, 7, 8 }, ranuras.Keys.ToArray());
        // [MEDIDO por el laboratorio: estado_partida.py + combate.py] Dismas lleva opened_vein (la 7.a de su clase) en la ranura 1.
        Assert.Equal(new[] { "smite", "zealous_accusation", "stunning_blow", "bulwark_of_faith" }, ranuras[1]);
        Assert.Equal(new[] { "opened_vein", "pistol_shot", "grape_shot_blast", "take_aim" }, ranuras[2]);
        Assert.Equal(new[] { "plague_grenade", "blinding_gas", "incision", "disorienting_blast" }, ranuras[7]);
        Assert.Equal(new[] { "judgement", "divine_grace", "gods_comfort", "gods_hand" }, ranuras[8]);
        Assert.Equal(ranuras[7], PartidaEnDisco.RanurasDe(perfil, 7));
        Assert.Empty(PartidaEnDisco.RanurasDe(perfil, 99));
        Assert.Empty(PartidaEnDisco.RanurasDe(Path.Combine(Path.GetTempPath(), "ddcoop-no-existe"), 1));
    }

    [Fact]
    public void El_nombre_y_la_clase_de_cada_heroe_salen_de_la_partida()
    {
        if (Instantanea("ruinas-entrada") is not { } perfil) return;   // sin laboratorio no hay nada que medir
        var heroes = PartidaEnDisco.Heroes(perfil);
        Assert.Equal(new[] { 1, 2, 7, 8 }, heroes.Keys.ToArray());
        // [FICHERO: persist.roster.json de la instantanea; lo mismo que dice estado_partida.py del laboratorio]
        Assert.Equal(new[] { "crusader", "highwayman", "plague_doctor", "vestal" }, heroes.Values.Select(h => h.Clase).ToArray());
        Assert.Equal(("Reynauld", "Dismas"), (heroes[1].Nombre, heroes[2].Nombre));
        Assert.All(heroes.Values, h => Assert.False(string.IsNullOrWhiteSpace(h.Nombre)));
        Assert.Empty(PartidaEnDisco.Heroes(Path.Combine(Path.GetTempPath(), "ddcoop-no-existe")));
    }

    [Fact]
    public void La_huella_de_estado_es_estable_y_no_mira_lo_que_es_de_cada_carga()
    {
        if (Instantanea("ruinas-entrada") is not { } perfil) return;
        var volcado = new List<string>();
        var h1 = PartidaEnDisco.Huella(perfil, 98209, volcado);
        var h2 = PartidaEnDisco.Huella(perfil, 98209);
        Assert.Equal(h1, h2);
        Assert.Equal((HuellaDeEstado.EsquemaActual, 98209u), (h1.Esquema, h1.Battle));
        Assert.NotEqual(h1, PartidaEnDisco.Huella(perfil, 98210));               // battle forma parte de la huella de estado
        Assert.Equal(h1.Partida, PartidaEnDisco.Huella(perfil, 98210).Partida);  // pero no de la de la partida

        // La forma canonica: una linea por campo, de los tres ficheros, con los heroes (ficheros incrustados) abiertos.
        Assert.Contains(volcado, l => l.StartsWith("persist.raid.json:", StringComparison.Ordinal));
        Assert.Contains(volcado, l => l.StartsWith("persist.map.json:", StringComparison.Ordinal));
        Assert.Contains(volcado, l => l.StartsWith("persist.roster.json:", StringComparison.Ordinal) && l.Contains("@", StringComparison.Ordinal) && l.Contains("/selected_combat_skills/smite=", StringComparison.Ordinal));
        // Nada de lo que es de cada maquina o de cada carga [MEDIDO: gemelas, E2 y V2].
        foreach (var prohibido in new[] { "stat_database", "time_stamp", "timestamp", "elapsed", "date_time", "/nextGuid", "buff_group_next_guid" })
            Assert.DoesNotContain(volcado, l => l.Contains(prohibido, StringComparison.OrdinalIgnoreCase));
        Assert.True(volcado.Count > 1500, $"la forma canonica trae {volcado.Count} campos");

        // Otra partida de la misma campana (dos combates despues): otra huella. Y una partida de PUEBLO no tiene.
        if (Instantanea("ruinas-3-salas") is { } otra) Assert.NotEqual(h1.Partida, PartidaEnDisco.Huella(otra, 98209).Partida);
        if (Instantanea("pueblo-semana1") is { } pueblo) Assert.Equal(HuellaDeEstado.Ninguna, PartidaEnDisco.Huella(pueblo, 0));
    }

    // -----------------------------------------------------------------------------------------------------
    // Puntos
    // -----------------------------------------------------------------------------------------------------

    [Fact]
    public void Un_punto_del_juego_llega_como_evento_en_el_bucle_y_la_consulta_trae_los_generadores_de_ahora()
    {
        var (juego, pega, bucle, registro) = Montar(Instantanea("ruinas-entrada"));
        using var _ = juego;
        var puntos = new List<PuntoDeExpedicion>();
        juego.AlLlegarAPunto += p =>
        {
            Assert.True(bucle.EnElBucle);
            puntos.Add(p);
        };

        // Sin expedicion (captura Libre) el vigia no sondea: no se anuncia nada ni se consulta nada.
        pega.PuntoPorEntregar = new PuntoVisto(ClaseDeParada.Reposo, 0, "p:1:0:0", ["zona rooH baldosa=0"], "sala rooH");
        Thread.Sleep(400);
        bucle.Drenar();
        Assert.Empty(puntos);
        Assert.Null(Esperar(juego.ConsultarPuntoAsync()));

        // Con la expedicion abierta (captura Retenida): porteria por zonas puesta y el punto se anuncia UNA vez.
        Hecho(juego.FijarCapturaAsync(CapturaDeTurno.Retenida("Expedicion abierta: sincronizando")));
        Assert.Contains("porteria retenida", pega.Llamadas);
        Correr(bucle, () => puntos.Count == 1);
        var reposo = puntos[0];
        Assert.Equal((1ul, ClaseDePunto.Reposo, (UidHeroe?)null), (reposo.Numero, reposo.Clase, reposo.Actor));
        Assert.Equal((SeguimientoDeCombate.EsquemaDelResumen, 1), (reposo.Resumen.Esquema, reposo.Resumen.Lineas.Count));
        Assert.Equal(163898678u, reposo.Azar[ConjuntoDeAzar.Nombres.Rules]);
        Assert.True(registro.Hay("PUNTO"));

        // Turno de heroe: actor = id de plantel; el numero crece.
        pega.Azar["battle"] = 967088002;
        pega.PuntoPorEntregar = new PuntoVisto(ClaseDeParada.TurnoDeHeroe, 7, "t:1:1:1:1:0:7", ["combate", "estado bs_turn_start", "estado bs_turn_select"], "combate 1 ronda 1, turno de H7");
        Correr(bucle, () => puntos.Count == 2);
        var turno = puntos[1];
        Assert.Equal((2ul, ClaseDePunto.TurnoDeHeroe, (UidHeroe?)new UidHeroe(7)), (turno.Numero, turno.Clase, turno.Actor));
        Assert.Equal(967088002u, turno.Azar[ConjuntoDeAzar.Nombres.Battle]);
        Assert.Equal(967088002u, turno.Estado.Battle);
        if (Instantanea("ruinas-entrada") is not null) Assert.Equal(HuellaDeEstado.EsquemaActual, turno.Estado.Esquema);

        // LA CONSULTA: el mismo punto (mismo numero y resumen) con los generadores LEIDOS AHORA (tras sellar).
        Hecho(juego.SellarAzarAsync(ConjuntoDeAzar.De(("rules", 777), ("battle", 888))));
        var consultado = Esperar(juego.ConsultarPuntoAsync());
        Assert.NotNull(consultado);
        Assert.Equal((turno.Numero, turno.Clase, turno.Actor, turno.Resumen), (consultado.Numero, consultado.Clase, consultado.Actor, consultado.Resumen));
        Assert.Equal((777u, 888u), (consultado.Azar["rules"]!.Value, consultado.Azar["battle"]!.Value));
        Assert.Equal(888u, consultado.Estado.Battle);

        // En transito (el juego ya no esta parado ahi): null. No espera.
        pega.Moverse();
        Assert.Null(Esperar(juego.ConsultarPuntoAsync()));
    }

    [Fact]
    public void El_numero_de_punto_sigue_creciendo_tras_cerrar_y_relanzar_el_juego_y_la_porteria_se_reaplica()
    {
        var (juego, pega, bucle, _) = Montar();
        using var _j = juego;
        var puntos = new List<PuntoDeExpedicion>();
        juego.AlLlegarAPunto += puntos.Add;
        Hecho(juego.FijarCapturaAsync(new CapturaDeTurno(ModoDeCaptura.Captura, new UidHeroe(7), 3, "Turno de H7")));
        Assert.Contains("porteria captura 7", pega.Llamadas);
        pega.PuntoPorEntregar = new PuntoVisto(ClaseDeParada.TurnoDeHeroe, 7, "t:1:1:1:1:0:7", [], "turno de H7");
        Correr(bucle, () => puntos.Count == 1);

        // Trasplante: se cierra, se fija la captura CON EL JUEGO CERRADO (se guarda), se relanza: se reaplica sola.
        Hecho(juego.FijarBloqueoDeEntradaAsync(true, "trasplante"));
        Hecho(juego.SoltarPerfilAsync());
        Hecho(juego.FijarCapturaAsync(CapturaDeTurno.Retenida("Sincronizando (Reparacion)")));
        int antes = pega.Llamadas.Length;
        Hecho(juego.CargarPerfilAsync(pega.CarpetaPerfil));
        var tras = pega.Llamadas.Skip(antes).ToArray();
        Assert.Contains("retener", tras);
        Assert.Contains("porteria retenida", tras);
        pega.PuntoPorEntregar = new PuntoVisto(ClaseDeParada.TurnoDeHeroe, 7, "t:1:1:0:1:0:7", [], "turno de H7 tras cargar");
        Correr(bucle, () => puntos.Count == 2);
        Assert.Equal(new ulong[] { 1, 2 }, puntos.Select(p => p.Numero).ToArray());
    }

    // -----------------------------------------------------------------------------------------------------
    // Captura: de lo retenido a una intencion, sin adivinar
    // -----------------------------------------------------------------------------------------------------

    [Fact]
    public void Lo_que_el_jugador_confirma_en_su_turno_sale_como_intencion_entera_y_no_se_ejecuta()
    {
        if (Instantanea("ruinas-entrada") is not { } perfil) return;
        var (juego, pega, bucle, registro) = Montar(perfil);
        using var _ = juego;
        var capturadas = new List<AccionCapturada>();
        var avisos = new List<string>();
        juego.AlCapturarAccion += capturadas.Add;
        juego.AlNoInterpretar += avisos.Add;
        pega.Combate = TurnoDeH7;

        // Retenida (no es su turno): lo que confirme se queda en la porteria; nadie lo recoge ni lo interpreta.
        Hecho(juego.FijarCapturaAsync(CapturaDeTurno.Retenida("Turno de H1: decide J1")));
        pega.Confirmar(new ConfirmacionRetenida("m1", 761, 400, 7, 30, "incision", 3, 1, 0));
        Thread.Sleep(400);
        bucle.Drenar();
        Assert.Empty(capturadas);

        // Captura del turno 5 de H7: habilidad por id y RANURA (de la partida), objetivo por guid y RANGO.
        pega.SacarConfirmaciones();
        Hecho(juego.FijarCapturaAsync(new CapturaDeTurno(ModoDeCaptura.Captura, new UidHeroe(7), 5, "Turno de H7")));
        pega.Confirmar(new ConfirmacionRetenida("m2", 865, 400, 7, 30, "incision", 3, 1, 0));
        Correr(bucle, () => capturadas.Count == 1);
        var c = capturadas[0];
        Assert.Equal(5u, c.Turno);
        Assert.Equal("Habilidad H7 incision#3 -> M22@2", c.Accion.Describir());
        Assert.DoesNotContain(pega.Llamadas, l => l.StartsWith("habilidad", StringComparison.Ordinal) || l.StartsWith("pasar", StringComparison.Ordinal));
        Assert.True(registro.Hay("ACCION_CAPTURADA"));

        // Un clic sobre un monstruo SIN habilidad elegida: no se manda nada, se avisa y la captura se vuelve a poner.
        int antes = pega.Llamadas.Length;
        pega.Confirmar(new ConfirmacionRetenida("m1", 761, 400, 7, 29, "", 0, 1, 0));
        Correr(bucle, () => avisos.Count == 1);
        Assert.Contains("ninguna habilidad elegida", avisos[0]);
        Assert.Single(capturadas);
        Assert.True(SpinWait.SpinUntil(() => pega.Llamadas.Skip(antes).Contains("porteria captura 7"), PlazoReal));
        Assert.True(registro.Hay("CAPTURA_NO_INTERPRETADA"));
    }

    [Fact]
    public void La_interpretacion_no_adivina()
    {
        if (Instantanea("ruinas-entrada") is not { } perfil) return;
        var pega = new JuegoDePega { CarpetaPerfil = perfil };
        var h7 = new UidHeroe(7);
        (AccionIncursion? Accion, string Porque) I(ConfirmacionRetenida c, UidHeroe? actor = null) => JuegoReal.Interpretar(pega, c, actor ?? h7);

        // Pasar: la X del estandarte, haya o no habilidad elegida.
        Assert.Equal("Pasar H7", I(new("pasar", 606, 527, 7, 29, "", 0, 1, 0)).Accion!.Describir());
        // Sobre un monstruo, sobre un aliado y sobre uno mismo.
        Assert.Equal("Habilidad H7 incision#3 -> M21@1", I(new("m1", 761, 400, 7, 30, "incision", 0, 1, 0)).Accion!.Describir());
        var h8 = new UidHeroe(8);
        pega.ActoresEnCombate.Add(new ActorEnCombate(8, "vestal", true, [3], false));
        Assert.Equal("Habilidad H8 divine_grace#2 -> H1@1", I(new("h1", 519, 400, 8, 30, "divine_grace", 2, 1, 0), h8).Accion!.Describir());
        Assert.Equal("Habilidad H8 gods_comfort#3 -> H8@3", I(new("h3", 312, 400, 8, 30, "gods_comfort", 0, 1, 0), h8).Accion!.Describir());

        // Y lo que NO se interpreta, con su porque.
        Assert.Contains("ninguna habilidad elegida", I(new("m1", 761, 400, 7, 29, "incision", 0, 1, 0)).Porque);   // estado de elegir habilidad: lo que hay es del turno anterior
        Assert.Contains("ninguna habilidad elegida", I(new("m1", 761, 400, 7, 30, "", 0, 1, 0)).Porque);
        Assert.Contains("MOVER", I(new("h1", 519, 400, 7, 30, "move", 0, 1, 0)).Porque);
        Assert.Contains("no hay nadie", I(new("m4", 1072, 400, 7, 30, "incision", 0, 1, 0)).Porque);
        Assert.Contains("no esta entre las equipadas", I(new("m1", 761, 400, 7, 30, "noxious_blast", 0, 1, 0)).Porque);
        Assert.Contains("eligio la ranura 1", I(new("m1", 761, 400, 7, 30, "incision", 1, 1, 0)).Porque);          // tecla y memoria no casan
        Assert.Contains("del turno de H2", I(new("m1", 761, 400, 2, 30, "incision", 0, 1, 0)).Porque);
        Assert.Contains("no es un actor", I(new("hab1", 371, 527, 7, 30, "incision", 0, 1, 0)).Porque);
        Assert.All(new[] { "m1", "h1" }, zona => Assert.Null(I(new(zona, 0, 0, 7, 29, "", 0, 1, 0)).Accion));
    }

    // -----------------------------------------------------------------------------------------------------
    // Aplicar
    // -----------------------------------------------------------------------------------------------------

    [Fact]
    public void Aplicar_traduce_la_accion_al_juego_y_dice_lo_que_no_esta_portado()
    {
        var (juego, pega, _, registro) = Montar();
        using var _j = juego;
        var h1 = new UidHeroe(1);

        var r = Esperar(juego.AplicarAccionAsync(AccionIncursion.DeHabilidad(h1, 3, "stunning_blow", RefActor.DeMonstruo(21, 1))));
        Assert.True(r.Aplicada);
        Assert.Equal("habilidad H1 3 stunning_blow M21@1", pega.Llamadas[^1]);
        Assert.True(registro.Hay("ACCION_EN_EL_JUEGO"));

        // Sobre un aliado y sobre uno mismo: el objetivo viaja como heroe.
        Esperar(juego.AplicarAccionAsync(AccionIncursion.DeHabilidad(new UidHeroe(8), 2, "divine_grace", RefActor.DeHeroe(h1, 1))));
        Assert.Equal("habilidad H8 2 divine_grace H1@1", pega.Llamadas[^1]);
        Esperar(juego.AplicarAccionAsync(AccionIncursion.DePasar(new UidHeroe(2))));
        Assert.Equal("pasar H2", pega.Llamadas[^1]);

        // El juego no la ejecuto: Aplicada false con su porque, y nada mas.
        pega.ResultadoAlAplicar = new ResultadoDeAplicar(false, false, "el monstruo 21 esta en el rango 2, no en el 1", 12);
        r = Esperar(juego.AplicarAccionAsync(AccionIncursion.DeHabilidad(h1, 1, "smite", RefActor.DeMonstruo(21, 1))));
        Assert.False(r.Aplicada);
        Assert.Contains("rango 2", r.Detalle);
        Assert.True(registro.Hay("ACCION_SIN_APLICAR"));

        // Ejecutada pero la memoria dice otra cosa: se da por aplicada (la barrera lo cantara) y se avisa.
        pega.ResultadoAlAplicar = new ResultadoDeAplicar(true, false, "la memoria dice «smite» sobre [m:22]", 300);
        Assert.True(Esperar(juego.AplicarAccionAsync(AccionIncursion.DeHabilidad(h1, 1, "smite", RefActor.DeMonstruo(21, 1)))).Aplicada);
        Assert.True(registro.Hay("ACCION_SIN_VERIFICAR"));

        // MOVER (y lo demas) no esta portado: no toca el juego y lo dice.
        pega.ResultadoAlAplicar = new ResultadoDeAplicar(true, true, "", 5);
        int antes = pega.Llamadas.Length;
        r = Esperar(juego.AplicarAccionAsync(AccionIncursion.DeMover(h1, 2)));
        Assert.False(r.Aplicada);
        Assert.Contains("no esta portado", r.Detalle);
        Assert.Equal(antes, pega.Llamadas.Length);
    }

    [Fact]
    public void Los_fallos_provocados_valen_para_una_sola_accion()
    {
        var (juego, pega, _, registro) = Montar();
        using var _j = juego;
        var accion = AccionIncursion.DeHabilidad(new UidHeroe(1), 1, "smite", RefActor.DeMonstruo(21, 1));
        pega.Azar["battle"] = 967088002;

        // TRAGAR: dice «aplicada» sin tocar el juego (la barrera no llegara: el Guardian lo cantara al vencer el plazo).
        juego.ProvocarFallo("tragar");
        int antes = pega.Llamadas.Length;
        Assert.True(Esperar(juego.AplicarAccionAsync(accion)).Aplicada);
        Assert.Equal(antes, pega.Llamadas.Length);
        Assert.True(Esperar(juego.AplicarAccionAsync(accion)).Aplicada);
        Assert.Equal("habilidad H1 1 smite M21@1", pega.Llamadas[^1]);      // la siguiente ya va de verdad

        // DERIVAR battle: basura en ese generador justo antes de aplicar (despues de sellar), y la accion SI se aplica.
        juego.ProvocarFallo("derivar", "battle");
        antes = pega.Llamadas.Length;
        Assert.True(Esperar(juego.AplicarAccionAsync(accion)).Aplicada);
        var hechas = pega.Llamadas.Skip(antes).ToArray();
        Assert.Contains(hechas, l => l.StartsWith("sellar battle=", StringComparison.Ordinal));
        Assert.NotEqual(967088002u, pega.Azar["battle"]);
        Assert.InRange(pega.Azar["battle"], 1u, 2147483646u);
        Assert.Equal("habilidad H1 1 smite M21@1", hechas[^1]);
        Assert.Equal(2, registro.Cuenta("FALLO_PROVOCADO"));
        Assert.Throws<ArgumentException>(() => juego.ProvocarFallo("otra"));
    }
}
