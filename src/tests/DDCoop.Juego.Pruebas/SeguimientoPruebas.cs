using Xunit;

namespace DDCoop.Juego.Pruebas;

/// <summary>
/// [E2] <see cref="SeguimientoDePantalla"/> (en que pantalla esta el juego segun su registro) contra el registro
/// REAL de la gemela A (arranque, carga, pasillo, sala rooG, combate ganado) y contra lineas reales de las pruebas
/// con trasplante; y la regla de los PUNTOS DE REPOSO de <see cref="JuegoEnMarcha.CandidatoAReposo"/>.
/// </summary>
public class SeguimientoPruebas
{
    private static Suceso L(string texto) => RegistroDelJuego.Clasificar("[2026-10-05 00:59:28] [INFO] [General] " + texto);

    [Fact]
    public void ElRegistroDeLaGemelaADaLaSecuenciaDePantallas()
    {
        var s = new SeguimientoDePantalla();
        var vistas = new List<string> { s.Pantalla.ToString() };
        foreach (var suceso in RegistroDelJuego.AnalizarFichero(Rutas.LogA))
        {
            s.Procesar(suceso);
            if (vistas[^1] != s.Pantalla.ToString()) vistas.Add(s.Pantalla.ToString());
        }

        Assert.Equal(new[] { "Desconocida", "Menu", "Cargando", "Mazmorra", "Combate", "Mazmorra" }, vistas);
        Assert.Equal("rooG", s.Zona);                              // el combate fue en la sala rooG
        Assert.True(s.EnSala && !s.EnPasillo);
        Assert.Equal("", s.EstadoCombate);                         // termino: bs_none
        Assert.True(s.EntradaActiva);
        // OJO, LIMITE: esa gemela acabo con el dialogo de BOTIN abierto y el registro no lo dice (no hay
        // `m_IsInputActive=0`): para el seguimiento es una sala en reposo. [SIN MEDIR que ve quien carga esa partida.]
        Assert.Equal((true, "sala rooG"), JuegoEnMarcha.CandidatoAReposo(new SituacionDelJuego(true, s.Pantalla, s.Zona, s.Baldosa,
            s.EstadoCombate, s.EntradaActiva, false, s.Actividad)));
        Assert.Equal(5, s.Cambios);
        Assert.True(s.Actividad > 600);                            // 697 lineas no vacias, ninguna de cursor
    }

    [Fact]
    public void SalirDeLaIncursionYVolverAEntrarAMitadDeUnCombate()
    {
        // Lineas reales de raices\Q en la prueba E (reparacion por trasplante a mitad de combate).
        var s = new SeguimientoDePantalla();
        s.Procesar(L("Music - 0.000001"));
        s.Procesar(L("as_load_campaign - LoadProfile() 0.220398"));
        Assert.Equal(PantallaDelJuego.Cargando, s.Pantalla);
        s.Procesar(L("DungeonController: m_IsInputActive=1"));
        Assert.Equal(PantallaDelJuego.Mazmorra, s.Pantalla);
        Assert.Equal("", s.Zona);                                  // tras cargar el registro NO dice la zona
        s.Procesar(L("move to area 'corH', tile 5"));
        s.Procesar(L("Moved onto areatile 4"));
        Assert.Equal(("corH", 4), (s.Zona, s.Baldosa));
        Assert.True(s.EnPasillo);

        // El jugador sale al menu principal: el registro solo dice que la incursion se desmonta.
        s.Procesar(L("GameControlMessageProcessor::Deinit."));
        Assert.Equal(PantallaDelJuego.Desconocida, s.Pantalla);
        Assert.Equal("", s.Zona);
        s.Forzar(PantallaDelJuego.Menu);                            // quien lo ha visto con la plantilla `menu`
        Assert.Equal(PantallaDelJuego.Menu, s.Pantalla);
        s.Procesar(L("Music - 0.000001"));                         // una linea de musica posterior no es un arranque
        Assert.Equal(PantallaDelJuego.Menu, s.Pantalla);

        // Vuelve a entrar con la partida del anfitrion, que estaba a mitad de un combate.
        s.Procesar(L("as_load_campaign - LoadProfile() 0.085489"));
        s.Procesar(L("DungeonController: m_IsInputActive=1"));
        Assert.Equal(PantallaDelJuego.Mazmorra, s.Pantalla);
        s.Procesar(L("Battle!"));
        Assert.Equal((PantallaDelJuego.Combate, "bs_?"), (s.Pantalla, s.EstadoCombate));
        s.Procesar(L("Battle: state change to bs_turn_select_skill, (from bs_turn_start). 36468"));
        Assert.Equal("bs_turn_select_skill", s.EstadoCombate);
        s.Procesar(L("Battle: state change to bs_none, (from bs_prepare_next_turn). 36468"));
        Assert.Equal((PantallaDelJuego.Mazmorra, ""), (s.Pantalla, s.EstadoCombate));

        // El pueblo, y un dialogo modal que deja de aceptar entrada.
        s.Procesar(L("TownController: m_IsInputActive=1"));
        Assert.Equal(PantallaDelJuego.Pueblo, s.Pantalla);
        s.Procesar(L("TownController: m_IsInputActive=0"));
        Assert.False(s.EntradaActiva);

        // Las lineas de cursor (salen al cambiar el foco de la ventana) no cuentan como actividad del juego.
        long actividad = s.Actividad;
        s.Procesar(L("cursor (event.edit.start) = 0 cursor (selection_len) = 0"));
        Assert.Equal(actividad, s.Actividad);
        s.Procesar(L("PID: 1 Name: Rules Random uniform: 0.5 Seed: 7"));
        Assert.Equal(actividad + 1, s.Actividad);
    }

    [Theory]
    [InlineData(PantallaDelJuego.Menu, "", "", false, true, "menu")]
    [InlineData(PantallaDelJuego.Pueblo, "", "", true, true, "pueblo")]
    [InlineData(PantallaDelJuego.Pueblo, "", "", false, false, "pueblo con un dialogo")]
    [InlineData(PantallaDelJuego.Mazmorra, "rooG", "", true, true, "sala rooG")]
    [InlineData(PantallaDelJuego.Mazmorra, "", "", true, true, "donde quedo al cargar")]
    [InlineData(PantallaDelJuego.Mazmorra, "corH", "", true, false, "pasillo corH")]
    [InlineData(PantallaDelJuego.Mazmorra, "rooG", "", false, false, "dialogo")]
    [InlineData(PantallaDelJuego.Combate, "rooG", "bs_turn_select_skill", true, true, "combate en bs_turn_select_skill")]
    [InlineData(PantallaDelJuego.Combate, "rooG", "bs_turn_select_targets", true, true, "combate en bs_turn_select_targets")]
    [InlineData(PantallaDelJuego.Combate, "rooG", "bs_turn_do_skill", true, false, "aun no espera orden")]
    [InlineData(PantallaDelJuego.Cargando, "", "", false, false, "cargando")]
    [InlineData(PantallaDelJuego.Desconocida, "", "", false, false, "desconocida")]
    public void PuntosDeReposo(PantallaDelJuego pantalla, string zona, string combate, bool entrada, bool esperado, string dice)
    {
        var (candidato, descripcion) = JuegoEnMarcha.CandidatoAReposo(new SituacionDelJuego(true, pantalla, zona, 3, combate, entrada, false, 0));
        Assert.Equal(esperado, candidato);
        Assert.Contains(dice, descripcion);
    }

    [Fact]
    public void UnJuegoMuertoNoEstaEnReposo()
    {
        Assert.False(JuegoEnMarcha.CandidatoAReposo(SituacionDelJuego.Muerto).Candidato);
        Assert.False(SituacionDelJuego.Muerto.EnIncursion);
        Assert.True(new SituacionDelJuego(true, PantallaDelJuego.Combate, "", 0, "bs_x", true, false, 0).EnIncursion);
    }
}
