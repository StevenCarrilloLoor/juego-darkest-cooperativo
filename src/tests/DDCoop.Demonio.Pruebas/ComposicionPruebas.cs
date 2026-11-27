using DDCoop.Demonio;

namespace DDCoop.Demonio.Pruebas;

/// <summary>Un demonio ENTERO de prueba (la composicion de verdad) sobre la red en memoria, con juego y paridad de pega.</summary>
internal sealed class Maquina
{
    public required string Host { get; init; }
    public required ComposicionDelDemonio D { get; init; }
    public required ParidadDoble Paridad { get; init; }
    public required string Datos { get; init; }
    public required string Perfil { get; init; }
    public JuegoDoble? Juego { get; init; }
    public List<(PerfilVigente Perfil, bool Ok, string Detalle)> Instalaciones { get; } = new();
    public List<(IdJugador Jugador, uint Version, IdBlob Blob, bool Ok, string Detalle)> Confirmaciones { get; } = new();

    public string[] Tabla => D.Sesion.Presencia.Tabla.Select(f => $"{f.Jugador} {f.Nombre} {(f.Conectado ? "conectado" : "ausente")} {f.Estado}").ToArray();
}

/// <summary>Varios demonios enteros sobre UNA red en memoria y UN bucle manual.</summary>
internal sealed class Mesa
{
    public static readonly IdJugador J1 = new(1), J2 = new(2), J3 = new(3), J4 = new(4);

    public BucleManual Bucle { get; } = new();
    public RegistroEnMemoria Registro { get; }
    public RedEnMemoria Red { get; }
    public string Raiz { get; } = DatosDePruebas.CarpetaTemporal("demonio");

    public Mesa()
    {
        Registro = new RegistroEnMemoria(Bucle.Reloj);
        Red = new RedEnMemoria(Bucle);
    }

    /// <summary>Crea un demonio sin iniciarlo. Con juego: un <see cref="JuegoDoble"/> ya «conectado», en el menu.
    /// <paramref name="ajustar"/> retoca la configuracion (plazos, publicar al admitir...).</summary>
    public Maquina Crear(string host, string nombre, ModoDeArranque modo, bool conJuego = true, bool conPerfil = true, string? carpeta = null,
        Func<ConfiguracionDemonio, ConfiguracionDemonio>? ajustar = null)
    {
        var raiz = carpeta ?? Path.Combine(Raiz, host);
        var perfil = conPerfil ? Path.Combine(raiz, "usuario", "Documents", "Darkest", "profile_0") : "";
        var config = new ConfiguracionDemonio
        {
            Modo = modo,
            NombreJugador = nombre,
            NombreCoven = "La partida de Ana",
            Escucha = new PuntoFinal(host, ConstantesProtocolo.PuertoPorDefecto),
            Semillas = [new PuntoFinal("a", ConstantesProtocolo.PuertoPorDefecto)],
            CarpetaDeDatos = Path.Combine(raiz, "datos"),
            Contenido = new OrigenContenido { CarpetaPerfil = perfil },
        };
        if (ajustar is not null) config = ajustar(config);
        JuegoDoble? juego = null;
        if (conJuego)
        {
            juego = new JuegoDoble();
            juego.Poner(PantallaJuego.Menu);
        }

        var paridad = new ParidadDoble();
        var d = new ComposicionDelDemonio(config, Bucle, Red.Crear(host), paridad, Registro, juego);
        var m = new Maquina { Host = host, D = d, Paridad = paridad, Datos = config.CarpetaDeDatos, Perfil = perfil, Juego = juego };
        d.Partida.AlInstalar += (p, ok, detalle) => m.Instalaciones.Add((p, ok, detalle));
        d.Partida.AlConfirmar += (j, v, b, ok, detalle) => m.Confirmaciones.Add((j, v, b, ok, detalle));
        return m;
    }

    public Maquina Iniciar(Maquina m)
    {
        Esperar(m.D.IniciarAsync());
        Bucle.Drenar();
        return m;
    }

    public Maquina Arrancar(string host, string nombre, ModoDeArranque modo, bool conJuego = true, bool conPerfil = true, string? carpeta = null,
        Func<ConfiguracionDemonio, ConfiguracionDemonio>? ajustar = null) =>
        Iniciar(Crear(host, nombre, modo, conJuego, conPerfil, carpeta, ajustar));

    /// <summary>El anfitrion, con una partida de laboratorio copiada en su carpeta de perfil.</summary>
    public Maquina Ana(string perfilDePrueba = "ruinas-3-salas", Func<ConfiguracionDemonio, ConfiguracionDemonio>? ajustar = null)
    {
        var a = Crear("a", "Ana", ModoDeArranque.Crear, ajustar: ajustar);
        Sembrar(a.Perfil, perfilDePrueba);
        return Iniciar(a);
    }

    public static void Sembrar(string carpeta, string perfilDePrueba)
    {
        Directory.CreateDirectory(carpeta);
        foreach (var f in Directory.GetFiles(DatosDePruebas.Perfil(typeof(Mesa).Assembly, perfilDePrueba)))
            File.Copy(f, Path.Combine(carpeta, Path.GetFileName(f)));
    }

    /// <summary>Drena el bucle hasta que la tarea termine (hay trabajo en otros hilos: el manifiesto) y la observa.</summary>
    public T Esperar<T>(Task<T> tarea)
    {
        Esperar((Task)tarea);
        return tarea.GetAwaiter().GetResult();
    }

    public void Esperar(Task tarea)
    {
        Assert.True(Bucle.DrenarHasta(() => tarea.IsCompleted, TimeSpan.FromSeconds(15)), "la tarea no termino a tiempo");
        tarea.GetAwaiter().GetResult();
    }

    public ResultadoDePublicacion Publicar(Maquina m)
    {
        var r = Esperar(m.D.PublicarPerfilAsync());
        Bucle.Drenar();
        return r;
    }

    public static SortedDictionary<string, byte[]> Leer(string carpeta)
    {
        var r = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
        if (!Directory.Exists(carpeta)) return r;
        foreach (var f in Directory.GetFiles(carpeta, "*", SearchOption.AllDirectories))
            r[Path.GetRelativePath(carpeta, f).Replace('\\', '/')] = File.ReadAllBytes(f);
        return r;
    }

    public static void ExigirIdenticas(string esperada, string obtenida)
    {
        var a = Leer(esperada);
        var b = Leer(obtenida);
        Assert.NotEmpty(a);
        Assert.Equal(a.Keys, b.Keys);
        foreach (var (ruta, bytes) in a) Assert.True(bytes.AsSpan().SequenceEqual(b[ruta]), $"«{ruta}» difiere");
    }
}

/// <summary>
/// El demonio entero (composicion real: sesion + registro ordenado + blobs + partida) sobre los dobles del nucleo.
/// Aqui se ve la COSTURA con el juego: que le pide el demonio a <see cref="IJuego"/> y cuando.
/// </summary>
public class ComposicionPruebas
{
    private static readonly IdJugador J1 = Mesa.J1, J2 = Mesa.J2, J3 = Mesa.J3, J4 = Mesa.J4;

    [Fact]
    public void El_anfitrion_publica_su_partida_y_cada_invitado_la_recibe_identica_tambien_el_que_llega_tarde()
    {
        var m = new Mesa();
        var a = m.Ana();
        var b = m.Arrancar("b", "Beto", ModoDeArranque.Unirse);
        var c = m.Arrancar("c", "Caro", ModoDeArranque.Unirse, conJuego: false);
        Assert.Null(a.D.Partida.Vigente);
        Assert.False(Directory.Exists(b.Perfil));

        var r = m.Publicar(a);
        Assert.True(r.Ok, r.Detalle);
        var perfil = r.Perfil!;
        Assert.Equal((1u, 17u, J1), (perfil.Version, perfil.NumFicheros, perfil.PublicadoPor));
        Assert.Equal(perfil.Blob, a.D.Partida.Instalado);
        Assert.Equal(TipoBlob.PerfilCompleto, a.D.Almacen.Describir(perfil.Blob)!.Tipo);

        // Los dos invitados lo tienen ya: mismo blob en su almacen, misma carpeta byte a byte, y lo han confirmado.
        foreach (var x in new[] { b, c })
        {
            Assert.Equal(perfil, x.D.Partida.Vigente); // lo dice el registro ordenado, igual en todos
            Assert.Equal(perfil.Blob, x.D.Partida.Instalado);
            Assert.Equal(perfil.Blob, IdBlob.De(x.D.Almacen.Leer(perfil.Blob)!));
            Mesa.ExigirIdenticas(a.Perfil, x.Perfil);
            var (instalado, ok, detalle) = Assert.Single(x.Instalaciones);
            Assert.True(ok, detalle);
            Assert.Equal(perfil, instalado);
        }

        Assert.Equal(new[] { (J2, 1u, perfil.Blob, true), (J3, 1u, perfil.Blob, true) },
            a.Confirmaciones.OrderBy(k => k.Jugador).Select(k => (k.Jugador, k.Version, k.Blob, k.Ok)));
        Assert.Equal(1, m.Registro.Cuenta("PERFIL_PUBLICADO"));
        Assert.Equal(2, m.Registro.Cuenta("PERFIL_INSTALADO"));
        Assert.Equal(2, m.Registro.Cuenta("PERFIL_CONFIRMADO"));
        Assert.Equal(2, m.Registro.Cuenta("BLOB_ENTREGADO"));

        // LA COSTURA: al anfitrion se le pidio guardar antes de leer la carpeta; al invitado con juego, cargar el
        // perfil recien escrito (con la entrada bloqueada mientras tanto y suelta al acabar). Al que va sin juego, nada.
        Assert.Equal(1, a.Juego!.GuardadosForzados);
        Assert.Empty(a.Juego.PerfilesCargados);
        Assert.Equal(new[] { b.Perfil }, b.Juego!.PerfilesCargados);
        Assert.False(b.Juego.EntradaBloqueada);
        Assert.Equal(0, b.Juego.GuardadosForzados);
        // [E2] Y en este orden: retener -> salir al menu -> (cambiar la carpeta) -> entrar -> sellar el azar -> soltar.
        Assert.Equal(new[] { "bloquear", "soltar-perfil", "cargar", "sellar", "desbloquear" }, b.Juego.Llamadas);
        Assert.Equal(new[] { a.Juego.Azar }, b.Juego.Sellados);
        Assert.Equal(a.Juego.Azar, perfil.Azar); // el conjunto de generadores del anfitrion viaja con el perfil, en el registro
        Assert.False(a.Juego.EntradaBloqueada);  // la barrera del anfitrion se ha bajado al confirmar todos

        // El que llega tarde no necesita que nadie le ofrezca nada: lee el registro y pide el blob.
        var d = m.Arrancar("d", "Dani", ModoDeArranque.Unirse);
        Assert.Equal(J4, d.D.Sesion.Yo);
        Assert.Equal(perfil.Blob, d.D.Partida.Instalado);
        Mesa.ExigirIdenticas(a.Perfil, d.Perfil);
        Assert.Equal(new[] { d.Perfil }, d.Juego!.PerfilesCargados);
        Assert.Equal(3, a.Confirmaciones.Count);
        Assert.Equal(1, m.Registro.Cuenta("PERFIL_PUBLICADO"));
    }

    [Fact]
    public void Publicar_otra_vez_sube_la_version_solo_si_la_carpeta_cambio_y_lo_anterior_del_invitado_se_aparta()
    {
        var m = new Mesa();
        var a = m.Ana("pueblo-semana1");
        var b = m.Crear("b", "Beto", ModoDeArranque.Unirse, conJuego: false);
        Mesa.Sembrar(b.Perfil, "ruinas-3-salas"); // Beto tenia OTRA partida en su carpeta
        var loQueTeniaBeto = Mesa.Leer(b.Perfil);
        m.Iniciar(b);

        var v1 = m.Publicar(a).Perfil!;
        Mesa.ExigirIdenticas(a.Perfil, b.Perfil);
        var respaldo = Assert.Single(Directory.GetDirectories(Path.Combine(b.Datos, "respaldos-perfil")));
        Assert.Equal(loQueTeniaBeto.Keys, Mesa.Leer(respaldo).Keys); // nada se ha borrado: esta apartado
        Assert.All(loQueTeniaBeto, f => Assert.Equal(f.Value, Mesa.Leer(respaldo)[f.Key]));

        // Sin cambios en la carpeta: no hay version nueva ni entrada nueva en el registro.
        var indice = a.D.Diario.UltimoIndice;
        var igual = m.Publicar(a);
        Assert.True(igual.Ok);
        Assert.Equal(v1, igual.Perfil);
        Assert.Equal(indice, a.D.Diario.UltimoIndice);
        Assert.Single(b.Instalaciones);

        // El anfitrion juega una semana (cambia un fichero) y vuelve a publicar: version 2 para todos.
        File.WriteAllBytes(Path.Combine(a.Perfil, "persist.game.json"), [.. File.ReadAllBytes(Path.Combine(a.Perfil, "persist.game.json")), 0]);
        var v2 = m.Publicar(a).Perfil!;
        Assert.Equal(2u, v2.Version);
        Assert.NotEqual(v1.Blob, v2.Blob);
        Assert.Equal(v2, b.D.Partida.Vigente);
        Assert.Equal(v2.Blob, b.D.Partida.Instalado);
        Mesa.ExigirIdenticas(a.Perfil, b.Perfil);
        Assert.Equal(2, Directory.GetDirectories(Path.Combine(b.Datos, "respaldos-perfil")).Length);
        Assert.Equal(new[] { 1u, 2u }, a.Confirmaciones.Select(k => k.Version));
        Assert.True(a.D.Almacen.Contiene(v1.Blob) && a.D.Almacen.Contiene(v2.Blob)); // las versiones anteriores siguen en el almacen

        // Solo publica el Guardian.
        var deBeto = m.Publicar(b);
        Assert.False(deBeto.Ok);
        Assert.Contains("Solo el Guardian", deBeto.Detalle);
    }

    [Fact]
    public void Lo_que_falla_al_instalar_se_le_dice_al_Guardian_y_se_reintenta_si_tiene_arreglo()
    {
        var m = new Mesa();
        var a = m.Ana();
        var sinCarpeta = m.Arrancar("b", "Beto", ModoDeArranque.Unirse, conPerfil: false);
        var conJuegoRoto = m.Crear("c", "Caro", ModoDeArranque.Unirse);
        m.Iniciar(conJuegoRoto);
        conJuegoRoto.Juego!.FalloForzado = CodigoErrorJuego.Fallo;
        var perfil = m.Publicar(a).Perfil!;

        // Sin carpeta de perfil: el blob llega y se queda en el almacen; no hay nada que reintentar.
        Assert.True(sinCarpeta.D.Almacen.Contiene(perfil.Blob));
        Assert.Null(sinCarpeta.D.Partida.Instalado);
        var (_, ok, detalle) = Assert.Single(sinCarpeta.Instalaciones);
        Assert.False(ok);
        Assert.Contains("no tiene carpeta de perfil", detalle);

        // El juego no deja: no se ha escrito nada y el Guardian lo sabe.
        Assert.Null(conJuegoRoto.D.Partida.Instalado);
        Assert.False(Directory.Exists(conJuegoRoto.Perfil));
        Assert.Contains("El juego fallo", Assert.Single(conJuegoRoto.Instalaciones).Detalle);
        Assert.Equal(new[] { (J2, false), (J3, false) }, a.Confirmaciones.OrderBy(k => k.Jugador).Select(k => (k.Jugador, k.Ok)));
        Assert.Equal(4, m.Registro.Cuenta("PERFIL_NO_INSTALADO")); // una linea en el seguidor y otra en el Guardian, por cada uno

        // Cuando el juego vuelve a contestar, el reintento (con espera) lo instala solo.
        conJuegoRoto.Juego.FalloForzado = null;
        m.Bucle.Avanzar(TimeSpan.FromSeconds(20));
        Assert.Equal(perfil.Blob, conJuegoRoto.D.Partida.Instalado);
        Mesa.ExigirIdenticas(a.Perfil, conJuegoRoto.Perfil);
        Assert.True(a.D.Partida.Confirmaciones[J3].Ok);
        Assert.False(a.D.Partida.Confirmaciones[J2].Ok);
        Assert.Single(sinCarpeta.Instalaciones); // el que no tiene arreglo no insiste
    }

    [Fact]
    public void Con_la_paridad_en_rojo_no_se_entra_y_no_viaja_ninguna_partida()
    {
        var m = new Mesa();
        var a = m.Ana();
        var b = m.Crear("b", "Beto", ModoDeArranque.Unirse);
        b.Paridad.Manifiesto = ParidadDoble.ManifiestoDePrueba("un-mod-que-Ana-no-tiene");
        m.Iniciar(b);
        m.Publicar(a);

        Assert.Equal(EstadoSesion.Rechazada, b.D.Sesion.Estado);
        Assert.False(b.D.Sesion.UltimoVeredicto!.Ok);
        Assert.Null(b.D.Partida.Vigente);
        Assert.Empty(b.Instalaciones);
        Assert.False(Directory.Exists(b.Perfil));
        Assert.Empty(b.D.Almacen.Listar());
        Assert.Empty(a.Confirmaciones);
        Assert.Equal(new[] { "J1 Ana conectado Menu" }, a.Tabla);
    }

    [Fact]
    public void La_presencia_sale_del_juego_y_al_entrar_en_el_Circus_el_cooperativo_se_retira_solo()
    {
        var m = new Mesa();
        var a = m.Ana();
        var b = m.Arrancar("b", "Beto", ModoDeArranque.Unirse);
        var c = m.Arrancar("c", "Caro", ModoDeArranque.Unirse, conJuego: false);
        string[] tabla = ["J1 Ana conectado Menu", "J2 Beto conectado Menu", "J3 Caro conectado SinJuego"];
        Assert.All(new[] { a, b, c }, x => Assert.Equal(tabla, x.Tabla));

        a.Juego!.Poner(PantallaJuego.Pueblo);
        b.Juego!.Poner(PantallaJuego.Combate, enIncursion: true);
        m.Bucle.Drenar();
        tabla = ["J1 Ana conectado Pueblo", "J2 Beto conectado EnMazmorra", "J3 Caro conectado SinJuego"];
        Assert.All(new[] { a, b, c }, x => Assert.Equal(tabla, x.Tabla));
        b.Juego.Poner(PantallaJuego.Cargando); // una pantalla de carga no cambia donde esta
        m.Bucle.Drenar();
        Assert.Equal(tabla, a.Tabla);

        // Regla 2 de AGENTS.md: en el Butcher's Circus el cooperativo no esta.
        b.Juego.Poner(PantallaJuego.Circo);
        m.Bucle.Drenar();
        Assert.Equal(EstadoSesion.Detenida, b.D.Sesion.Estado);
        Assert.Equal("J2 Beto ausente Caido", a.Tabla[1]);
        Assert.Equal("J2 Beto ausente Caido", c.Tabla[1]);
        Assert.True(m.Registro.Hay("CIRCO"));
        m.Bucle.Avanzar(TimeSpan.FromMinutes(1));
        Assert.Equal(EstadoSesion.Detenida, b.D.Sesion.Estado); // mientras siga alli, no vuelve

        b.Juego.Poner(PantallaJuego.Pueblo);
        m.Bucle.Drenar();
        Assert.Equal((EstadoSesion.Seguidor, J2), (b.D.Sesion.Estado, b.D.Sesion.Yo));
        tabla[1] = "J2 Beto conectado Pueblo";
        Assert.All(new[] { a, b, c }, x => Assert.Equal(tabla, x.Tabla));
    }

    [Fact]
    public void Si_el_invitado_pierde_el_enlace_justo_al_publicar_al_volver_recibe_la_partida_por_el_registro()
    {
        var m = new Mesa();
        var a = m.Ana();
        var b = m.Arrancar("b", "Beto", ModoDeArranque.Unirse, conJuego: false);

        // El cable se corta en silencio justo al publicar: a Beto no le llega ni el registro ni un trozo.
        m.Red.Cortar("a", "b");
        var perfil = m.Publicar(a).Perfil!;
        Assert.Null(b.D.Partida.Vigente);
        m.Bucle.Avanzar(TimeSpan.FromSeconds(8)); // el latido descubre el corte en los dos lados
        Assert.Equal(EstadoSesion.Buscando, b.D.Sesion.Estado);
        Assert.Equal("J2 Beto ausente Caido", a.Tabla[1]);

        m.Red.Reparar("a", "b");
        m.Bucle.Avanzar(TimeSpan.FromSeconds(30));
        Assert.Equal((EstadoSesion.Seguidor, J2), (b.D.Sesion.Estado, b.D.Sesion.Yo));
        Assert.Equal(perfil, b.D.Partida.Vigente);
        Assert.Equal(perfil.Blob, b.D.Partida.Instalado);
        Mesa.ExigirIdenticas(a.Perfil, b.Perfil);
        Assert.True(a.D.Partida.Confirmaciones[J2].Ok);
    }

    [Fact]
    public void Detener_despide_al_demonio_y_los_demas_lo_ven_irse()
    {
        var m = new Mesa();
        var a = m.Ana();
        var b = m.Arrancar("b", "Beto", ModoDeArranque.Unirse);
        m.Esperar(b.D.DetenerAsync(MotivoAdios.Voluntario));
        m.Bucle.Drenar();
        Assert.Equal(EstadoSesion.Detenida, b.D.Sesion.Estado);
        Assert.Equal("J2 Beto ausente Caido", a.Tabla[1]);
        Assert.True(m.Registro.Hay("ADIOS"));
        m.Esperar(b.D.DetenerAsync()); // dos veces no hace nada
        b.D.Dispose();

        m.Esperar(a.D.DetenerAsync());
        Assert.Equal(EstadoSesion.Detenida, a.D.Sesion.Estado);
        Assert.Null(a.D.EscuchandoEn);
        Assert.Equal(2, m.Registro.Cuenta("DEMONIO_DETENIDO"));
    }

    [Fact]
    public void Sin_carpeta_de_datos_o_con_una_prohibida_el_demonio_no_arranca()
    {
        var m = new Mesa();
        using var sinDatos = new ComposicionDelDemonio(new ConfiguracionDemonio(), m.Bucle, m.Red.Crear("x"), new ParidadDoble(), m.Registro);
        Assert.Throws<InvalidOperationException>(() => m.Esperar(sinDatos.IniciarAsync()));
        var prohibida = Path.Combine(m.Raiz, "Steam", "userdata", "1", "262060", "remote");
        using var enSteam = new ComposicionDelDemonio(new ConfiguracionDemonio { CarpetaDeDatos = prohibida }, m.Bucle, m.Red.Crear("y"), new ParidadDoble(), m.Registro);
        var ex = Assert.Throws<InvalidOperationException>(() => m.Esperar(enSteam.IniciarAsync()));
        Assert.Contains("partidas de Steam", ex.Message);
        Assert.False(Directory.Exists(prohibida));
    }

    [Fact]
    public void El_libro_de_partida_va_y_vuelve_por_instantanea_y_no_retrocede_de_version()
    {
        var libro = new LibroDePartida();
        var cambios = 0;
        libro.AlCambiar += () => cambios++;
        Assert.Equal(MaquinasDelDiario.Partida, libro.IdMaquina);
        var v2 = new PerfilVigente(2, new IdBlob(Huella256.Calcular("dos"u8)), 180_000, 17, J1);
        var v1 = v2 with { Version = 1, Blob = new IdBlob(Huella256.Calcular("uno"u8)) };
        EntradaDiario Entrada(PerfilVigente p) => new(1, new Termino(1), LibroDePartida.TipoPerfil, 0, LibroDePartida.DatosDePerfil(p));

        libro.Aplicar(Entrada(v2));
        libro.Aplicar(Entrada(v1)); // mas vieja: se ignora
        libro.Aplicar(new EntradaDiario(2, new Termino(1), new TipoEntradaDiario(MaquinasDelDiario.Partida, 0x70), 0, new byte[] { 1, 2, 3 })); // del futuro
        Assert.Equal((v2, 1), (libro.Perfil, cambios));
        Assert.Throws<ProtocoloException>(() => libro.Aplicar(new EntradaDiario(3, new Termino(1), LibroDePartida.TipoPerfil, 0, new byte[] { 1 })));
        Assert.Equal(v2, libro.Perfil);

        var otro = new LibroDePartida();
        otro.RestaurarInstantanea(libro.TomarInstantanea());
        Assert.Equal(v2, otro.Perfil);
        otro.RestaurarInstantanea([]);
        Assert.Null(otro.Perfil);
        Assert.Equal(new LibroDePartida().TomarInstantanea(), otro.TomarInstantanea());
    }
}
