using DDCoop.Demonio;

namespace DDCoop.Demonio.Pruebas;

/// <summary>
/// [E2] EL TRASPLANTE CON JUEGO, sobre los dobles (el demonio entero con <see cref="JuegoDoble"/>): el orden de los
/// pasos en quien recibe (el juego sale de la campana ANTES de que nadie toque su carpeta), el conjunto de
/// generadores que viaja con el perfil, los plazos, y la BARRERA del anfitrion (su entrada retenida mientras los
/// demas cargan, sin darlos por caidos). Lo mismo con el juego real: <c>herramientas\e2e_h2\e2e_h2.ps1</c>.
/// </summary>
public class TrasplanteConJuegoPruebas
{
    private static readonly IdJugador J1 = Mesa.J1, J2 = Mesa.J2, J3 = Mesa.J3;
    private static readonly TimeSpan PlazoReal = TimeSpan.FromSeconds(10);

    private static readonly ConjuntoDeAzar AzarDeAna = ConjuntoDeAzar.De(
        (ConjuntoDeAzar.Nombres.Rules, 163898678), (ConjuntoDeAzar.Nombres.Presentacion, 1422014746),
        (ConjuntoDeAzar.Nombres.Anonimo, 12345), (ConjuntoDeAzar.Nombres.Battle, 734785019));

    [Fact]
    public void El_invitado_sale_al_menu_antes_de_que_se_toque_su_carpeta_entra_despues_y_sella_el_azar_del_anfitrion()
    {
        var m = new Mesa();
        var a = m.Ana();
        a.Juego!.Poner(PantallaJuego.Combate, a.Perfil, enIncursion: true); // Ana publica a mitad de un combate
        a.Juego.Azar = AzarDeAna;
        var b = m.Crear("b", "Beto", ModoDeArranque.Unirse);
        Mesa.Sembrar(b.Perfil, "pueblo-semana1"); // Beto tenia OTRA partida en su ranura...
        var loQueTeniaBeto = Mesa.Leer(b.Perfil);
        m.Iniciar(b);
        b.Juego!.Poner(PantallaJuego.Pueblo, b.Perfil); // ... y estaba dentro de ella
        m.Bucle.Drenar();

        // Que hay en la carpeta de Beto en el momento de cada paso de SU juego.
        SortedDictionary<string, byte[]>? alSalirAlMenu = null, alEntrar = null;
        b.Juego.Pausa = paso =>
        {
            if (paso == "soltar-perfil") alSalirAlMenu = Mesa.Leer(b.Perfil);
            if (paso == "cargar") alEntrar = Mesa.Leer(b.Perfil);
            return null;
        };

        var perfil = m.Publicar(a).Perfil!;
        Assert.Equal((1u, J1, AzarDeAna), (perfil.Version, perfil.PublicadoPor, perfil.Azar));
        Assert.Equal(perfil, b.D.Partida.Vigente); // con su azar: va en la entrada del registro

        // EL ORDEN: retener la entrada -> salir al menu -> [instalar] -> entrar -> sellar -> soltar.
        Assert.Equal(new[] { "bloquear", "soltar-perfil", "cargar", "sellar", "desbloquear" }, b.Juego.Llamadas);
        Assert.Equal(loQueTeniaBeto.Keys, alSalirAlMenu!.Keys); // al salir al menu su carpeta seguia SIN tocar
        Assert.All(loQueTeniaBeto, f => Assert.Equal(f.Value, alSalirAlMenu[f.Key]));
        Assert.Equal(Mesa.Leer(a.Perfil).Keys, alEntrar!.Keys); // y al entrar ya era la de Ana
        Mesa.ExigirIdenticas(a.Perfil, b.Perfil);
        Assert.Equal(new[] { AzarDeAna }, b.Juego.Sellados); // los cuatro generadores, battle incluido
        Assert.Equal(AzarDeAna, b.Juego.Azar);
        Assert.False(b.Juego.EntradaBloqueada);

        // Lo que Beto tenia esta APARTADO, no borrado.
        var respaldo = Assert.Single(Directory.GetDirectories(Path.Combine(b.Datos, "respaldos-perfil")));
        Assert.Equal(loQueTeniaBeto.Keys, Mesa.Leer(respaldo).Keys);
        Assert.All(loQueTeniaBeto, f => Assert.Equal(f.Value, Mesa.Leer(respaldo)[f.Key]));

        // El anfitrion: punto de reposo (vuelve con la entrada retenida), barrera mientras Beto carga, y la suelta.
        Assert.Equal(new[] { "guardar", "bloquear", "desbloquear" }, a.Juego.Llamadas);
        Assert.False(a.Juego.EntradaBloqueada);
        Assert.Empty(a.D.Partida.EsperandoA);
        Assert.True(Assert.Single(a.Confirmaciones).Ok);
        Assert.Contains("Azar sellado", Assert.Single(b.Instalaciones).Detalle);
        Assert.Equal(1, m.Registro.Cuenta("BARRERA"));
        Assert.Equal(1, m.Registro.Cuenta("BARRERA_FIN"));

        // El que llega despues SIN juego recibe el mismo perfil con su azar (por el registro) y no sella nada.
        var c = m.Arrancar("c", "Caro", ModoDeArranque.Unirse, conJuego: false);
        Assert.Equal(perfil, c.D.Partida.Vigente);
        Mesa.ExigirIdenticas(a.Perfil, c.Perfil);
    }

    [Fact]
    public void Mientras_el_invitado_carga_el_anfitrion_lo_ve_cargando_le_espera_con_la_entrada_retenida_y_no_lo_da_por_caido()
    {
        var m = new Mesa();
        var a = m.Ana();
        var b = m.Arrancar("b", "Beto", ModoDeArranque.Unirse);
        var carga = new TaskCompletionSource();
        b.Juego!.Pausa = paso => paso == "cargar" ? carga.Task : null; // el juego de Beto tarda en cargar

        var perfil = m.Publicar(a).Perfil!;

        // A mitad de la carga: Beto «Cargando» en la tabla de todos, y los dos con la entrada retenida.
        Assert.True(b.D.Partida.Instalando);
        Assert.Equal(new[] { "bloquear", "soltar-perfil", "cargar" }, b.Juego.Llamadas);
        Assert.True(b.Juego.EntradaBloqueada);
        Assert.Equal("J2 Beto conectado Cargando", a.Tabla[1]);
        Assert.True(a.Juego!.EntradaBloqueada);
        Assert.Contains("J2", a.Juego.MotivoDeBloqueo);
        Assert.Equal(new[] { J2 }, a.D.Partida.EsperandoA);
        Assert.Empty(a.Confirmaciones);
        Mesa.ExigirIdenticas(a.Perfil, b.Perfil); // la carpeta ya esta cambiada: solo falta el juego

        // Pasan 83 s (lo mas que se ha medido): nadie da a nadie por caido, el enlace late.
        m.Bucle.Avanzar(TimeSpan.FromSeconds(83));
        Assert.Equal("J2 Beto conectado Cargando", a.Tabla[1]);
        Assert.Equal(EstadoSesion.Seguidor, b.D.Sesion.Estado);
        Assert.True(a.Juego.EntradaBloqueada);
        Assert.False(m.Registro.Hay("BARRERA_VENCIDA"));

        // El juego de Beto termina de cargar: sella, suelta, confirma; y Ana suelta la suya.
        carga.SetResult();
        Assert.True(m.Bucle.DrenarHasta(() => a.Confirmaciones.Count == 1, PlazoReal), m.Registro.Volcado());
        m.Bucle.Drenar();
        Assert.True(a.Confirmaciones[0].Ok);
        Assert.Equal(perfil.Blob, b.D.Partida.Instalado);
        Assert.False(b.D.Partida.Instalando);
        Assert.False(b.Juego.EntradaBloqueada);
        Assert.False(a.Juego.EntradaBloqueada);
        Assert.Empty(a.D.Partida.EsperandoA);
        Assert.Equal("J2 Beto conectado Menu", a.Tabla[1]); // la presencia vuelve a salir de su juego
        Assert.Equal(new[] { "bloquear", "soltar-perfil", "cargar", "sellar", "desbloquear" }, b.Juego.Llamadas);
    }

    [Fact]
    public void Si_la_carga_no_termina_en_su_plazo_se_le_dice_al_anfitrion_se_sueltan_las_entradas_y_se_reintenta()
    {
        var m = new Mesa();
        var a = m.Ana();
        var b = m.Arrancar("b", "Beto", ModoDeArranque.Unirse,
            ajustar: c => c with { Tiempos = c.Tiempos with { PlazoDeCarga = TimeSpan.FromSeconds(60) } });
        var cargas = 0;
        var nunca = new TaskCompletionSource();
        b.Juego!.Pausa = paso => paso == "cargar" && cargas++ == 0 ? nunca.Task : null; // la primera carga se cuelga

        var perfil = m.Publicar(a).Perfil!;
        m.Bucle.Avanzar(TimeSpan.FromSeconds(74)); // plazo de carga (60) + holgura (15): aun no
        Assert.True(b.D.Partida.Instalando);
        Assert.Empty(b.Instalaciones);

        m.Bucle.Avanzar(TimeSpan.FromSeconds(1.5));
        Assert.True(m.Bucle.DrenarHasta(() => b.Instalaciones.Count >= 1, PlazoReal), m.Registro.Volcado());
        var (_, ok, detalle) = b.Instalaciones[0];
        Assert.False(ok);
        Assert.Contains("TiempoAgotado", detalle);
        Assert.Contains("no termino de cargar la campana en 75 s", detalle);
        m.Bucle.Drenar();
        Assert.False(a.Confirmaciones[0].Ok); // el anfitrion lo sabe...
        Assert.False(a.Juego!.EntradaBloqueada); // ... y no se queda parado esperando a quien no pudo
        Assert.Equal("J2 Beto conectado Menu", a.Tabla[1]); // Beto sigue en la partida

        // El reintento (con espera) vuelve a hacer el trasplante entero y esta vez entra.
        m.Bucle.Avanzar(TimeSpan.FromSeconds(3));
        Assert.True(m.Bucle.DrenarHasta(() => b.Instalaciones.Count >= 2, PlazoReal), m.Registro.Volcado());
        m.Bucle.Drenar();
        Assert.True(b.Instalaciones[1].Ok, b.Instalaciones[1].Detalle);
        Assert.Equal(perfil.Blob, b.D.Partida.Instalado);
        Assert.False(b.Juego.EntradaBloqueada);
        Assert.True(a.D.Partida.Confirmaciones[J2].Ok);
        Assert.Equal(2, b.Juego.Llamadas.Count(l => l == "soltar-perfil"));
    }

    [Fact]
    public void Si_el_invitado_no_contesta_el_anfitrion_suelta_su_entrada_al_vencer_el_plazo_y_no_lo_expulsa()
    {
        var m = new Mesa();
        var a = m.Ana();
        var b = m.Arrancar("b", "Beto", ModoDeArranque.Unirse,
            ajustar: c => c with { Tiempos = c.Tiempos with { PlazoDeCarga = TimeSpan.FromMinutes(30) } }); // Beto no se rinde
        var nunca = new TaskCompletionSource();
        b.Juego!.Pausa = paso => paso == "cargar" ? nunca.Task : null;
        m.Publicar(a);
        var plazo = a.D.Configuracion.Tiempos.PlazoDeConfirmacion;
        Assert.Equal(TimeSpan.FromSeconds(45 + 180 + 30), plazo);

        m.Bucle.Avanzar(plazo - TimeSpan.FromSeconds(1));
        Assert.True(a.Juego!.EntradaBloqueada);
        m.Bucle.Avanzar(TimeSpan.FromSeconds(2));
        Assert.False(a.Juego.EntradaBloqueada);
        Assert.Empty(a.D.Partida.EsperandoA);
        Assert.True(m.Registro.Hay("BARRERA_VENCIDA"));
        Assert.Equal("J2 Beto conectado Cargando", a.Tabla[1]); // sigue conectado: no se expulsa a nadie por lento
        Assert.Equal(EstadoSesion.Seguidor, b.D.Sesion.Estado);
    }

    [Fact]
    public void Si_el_invitado_se_va_mientras_se_le_espera_la_barrera_se_baja()
    {
        var m = new Mesa();
        var a = m.Ana();
        var b = m.Arrancar("b", "Beto", ModoDeArranque.Unirse);
        var nunca = new TaskCompletionSource();
        b.Juego!.Pausa = paso => paso == "cargar" ? nunca.Task : null;
        m.Publicar(a);
        Assert.True(a.Juego!.EntradaBloqueada);

        m.Esperar(b.D.DetenerAsync(MotivoAdios.Voluntario));
        m.Bucle.Drenar();
        Assert.Equal("J2 Beto ausente Caido", a.Tabla[1]);
        Assert.False(a.Juego.EntradaBloqueada);
        Assert.Empty(a.D.Partida.EsperandoA);
        Assert.False(m.Registro.Hay("BARRERA_VENCIDA"));
    }

    [Fact]
    public void Con_publicar_al_admitir_el_anfitrion_publica_su_partida_de_ahora_a_cada_uno_que_llega()
    {
        var m = new Mesa();
        var a = m.Ana(ajustar: c => c with { PublicarAlAdmitir = true });
        a.Juego!.Poner(PantallaJuego.Mazmorra, a.Perfil, enIncursion: true);
        m.Bucle.Drenar();
        Assert.Null(a.D.Partida.Vigente); // nadie ha publicado nada

        // Llega Beto: ALTA EN CURSO, el anfitrion publica solo (punto de reposo incluido) y Beto se trasplanta.
        var b = m.Arrancar("b", "Beto", ModoDeArranque.Unirse);
        var v1 = a.D.Partida.Vigente;
        Assert.NotNull(v1);
        Assert.Equal((1u, a.Juego.Azar), (v1.Version, v1.Azar));
        Assert.Equal(1, a.Juego.GuardadosForzados);
        Assert.Equal(v1.Blob, b.D.Partida.Instalado);
        Assert.Equal(new[] { "bloquear", "soltar-perfil", "cargar", "sellar", "desbloquear" }, b.Juego!.Llamadas);
        Assert.False(a.Juego.EntradaBloqueada);

        // Llega Caro sin que Ana se haya movido: mismo perfil y mismo azar = no hay version nueva, y a Beto no se
        // le hace recargar; Caro recibe la vigente por el registro.
        var c = m.Arrancar("c", "Caro", ModoDeArranque.Unirse);
        Assert.Equal(2, a.Juego.GuardadosForzados);
        Assert.Equal(v1, a.D.Partida.Vigente);
        Assert.Equal(v1.Blob, c.D.Partida.Instalado);
        Assert.Single(b.Instalaciones);
        Assert.Equal(1, m.Registro.Cuenta("PERFIL_PUBLICADO"));
        Assert.False(a.Juego.EntradaBloqueada);
        Assert.Empty(a.D.Partida.EsperandoA);

        // Ana juega (cambia su azar, no su carpeta) y llega Dani: version 2 para todos, con el azar nuevo.
        a.Juego.Azar = AzarDeAna;
        var d = m.Arrancar("d", "Dani", ModoDeArranque.Unirse);
        var v2 = a.D.Partida.Vigente!;
        Assert.Equal((2u, v1.Blob, AzarDeAna), (v2.Version, v2.Blob, v2.Azar));
        Assert.All(new[] { b, c, d }, x => Assert.Equal(AzarDeAna, x.Juego!.Azar));
        Assert.Equal(2, b.Instalaciones.Count);
        Assert.False(a.Juego.EntradaBloqueada);
    }

    [Fact]
    public void Si_el_juego_del_anfitrion_no_llega_a_un_punto_de_reposo_no_se_publica_y_se_dice_por_que()
    {
        var m = new Mesa();
        var a = m.Ana();
        var b = m.Arrancar("b", "Beto", ModoDeArranque.Unirse);
        a.Juego!.FalloForzado = CodigoErrorJuego.NoAhora;
        var r = m.Publicar(a);
        Assert.False(r.Ok);
        Assert.Contains("El juego no pudo guardar (NoAhora)", r.Detalle);
        Assert.Null(a.D.Partida.Vigente);
        Assert.Empty(b.Instalaciones);

        // Y si lo que pasa es que no contesta, vence el plazo (el del reloj del bucle) en vez de quedarse esperando.
        a.Juego.FalloForzado = null;
        a.Juego.Pausa = paso => paso == "guardar" ? new TaskCompletionSource().Task : null;
        var publicacion = a.D.PublicarPerfilAsync();
        m.Bucle.Avanzar(TimeSpan.FromSeconds(60 + 15 - 1));
        Assert.False(publicacion.IsCompleted);
        m.Bucle.Avanzar(TimeSpan.FromSeconds(2));
        var lento = m.Esperar(publicacion);
        Assert.False(lento.Ok);
        Assert.Contains("no termino de esperar un punto de reposo en 75 s", lento.Detalle);
    }

    [Fact]
    public void El_libro_de_partida_lleva_el_azar_en_una_entrada_propia_y_sigue_leyendo_las_de_antes()
    {
        var blob = new IdBlob(Huella256.Calcular("uno"u8));
        var sinAzar = new PerfilVigente(1, blob, 180_000, 17, J1);
        var conAzar = sinAzar with { Version = 2, Azar = AzarDeAna };
        Assert.NotEqual(sinAzar with { Version = 2 }, conAzar); // el azar cuenta para la igualdad
        Assert.Equal(LibroDePartida.TipoPerfil, LibroDePartida.TipoDe(sinAzar)); // sin juego: la entrada de D1, byte a byte
        Assert.Equal(LibroDePartida.TipoPerfilConAzar, LibroDePartida.TipoDe(conAzar));
        Assert.Equal(new TipoEntradaDiario(MaquinasDelDiario.Partida, 0x02), LibroDePartida.TipoPerfilConAzar);
        Assert.Equal(4 + 32 + 8 + 4 + 2, LibroDePartida.DatosDePerfil(sinAzar).Length);

        var libro = new LibroDePartida();
        libro.Aplicar(new EntradaDiario(1, new Termino(1), LibroDePartida.TipoDe(sinAzar), 0, LibroDePartida.DatosDePerfil(sinAzar)));
        Assert.Equal(sinAzar, libro.Perfil);
        Assert.True(libro.Perfil!.Azar.EsVacio);
        libro.Aplicar(new EntradaDiario(2, new Termino(1), LibroDePartida.TipoDe(conAzar), 0, LibroDePartida.DatosDePerfil(conAzar)));
        Assert.Equal(conAzar, libro.Perfil);
        Assert.Equal(734785019u, libro.Perfil!.Azar[ConjuntoDeAzar.Nombres.Battle]);

        // La entrada con azar, con datos de la de sin azar (le falta el conjunto), es ilegible: no se aplica a medias.
        Assert.Throws<ProtocoloException>(() => libro.Aplicar(new EntradaDiario(3, new Termino(1), LibroDePartida.TipoPerfilConAzar, 0,
            LibroDePartida.DatosDePerfil(sinAzar with { Version = 3 }))));
        Assert.Equal(conAzar, libro.Perfil);

        // Instantanea: version 2, con el azar; y se sigue leyendo la version 1 (la de D1, sin azar).
        var otro = new LibroDePartida();
        otro.RestaurarInstantanea(libro.TomarInstantanea());
        Assert.Equal(conAzar, otro.Perfil);
        Assert.Equal((byte)2, libro.TomarInstantanea()[0]);
        var e = new EscritorBinario();
        e.U8(1);
        e.Bool(true);
        e.U32(7);
        e.Blob(blob);
        e.U64(180_000);
        e.U32(17);
        e.Jugador(J3);
        otro.RestaurarInstantanea(e.ABytes());
        Assert.Equal(new PerfilVigente(7, blob, 180_000, 17, J3), otro.Perfil);
        Assert.Throws<ProtocoloException>(() => otro.RestaurarInstantanea(new byte[] { 3, 0 }));
    }
}
