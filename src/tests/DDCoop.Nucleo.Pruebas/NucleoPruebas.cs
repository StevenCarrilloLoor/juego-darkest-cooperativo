using System.Text;

namespace DDCoop.Nucleo.Pruebas;

public class HuellaPruebas
{
    [Fact]
    public void Sha256_conocido_y_texto_hexadecimal()
    {
        var h = Huella256.Calcular(Encoding.ASCII.GetBytes("abc"));
        Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", h.AHex());
        Assert.Equal(h.AHex(), h.ToString());
        Assert.True(Huella256.IntentarDeHex(h.AHex().ToUpperInvariant(), out var leida));
        Assert.Equal(h, leida);
        Assert.True(h == leida);
        Assert.Equal(h, Huella256.DeBytes(h.ABytes()));
        Assert.Equal(h, Huella256.Calcular(new MemoryStream(Encoding.ASCII.GetBytes("abc"))));
        Assert.Equal(h, IdBlob.De(Encoding.ASCII.GetBytes("abc")).Sha256);
    }

    [Fact]
    public void Vacia_orden_y_entradas_invalidas()
    {
        Assert.True(Huella256.Vacia.EsVacia);
        Assert.True(default(Huella256).EsVacia);
        Assert.False(Huella256.Calcular([]).EsVacia);
        Assert.False(Huella256.IntentarDeHex("zz", out _));
        Assert.False(Huella256.IntentarDeHex(null, out _));
        Assert.False(Huella256.IntentarDeHex(new string('g', 64), out _));
        Assert.Throws<ArgumentException>(() => Huella256.DeBytes(new byte[31]));

        var a = Huella256.DeBytes(Convert.FromHexString("00" + new string('f', 62)));
        var b = Huella256.DeBytes(Convert.FromHexString("01" + new string('0', 62)));
        Assert.True(a.CompareTo(b) < 0);
        Assert.Equal(string.CompareOrdinal(a.AHex(), b.AHex()) < 0, a.CompareTo(b) < 0);
        Assert.NotEqual(a.GetHashCode(), b.GetHashCode());
    }

    [Fact]
    public void Crc32_del_vector_de_referencia_y_por_partes()
    {
        var datos = Encoding.ASCII.GetBytes("123456789");
        Assert.Equal(0xCBF43926u, Crc32.Calcular(datos));
        Assert.Equal(0u, Crc32.Calcular([]));
        Assert.Equal(Crc32.Calcular(datos), Crc32.Continuar(Crc32.Calcular(datos.AsSpan(0, 4)), datos.AsSpan(4)));
    }

    [Fact]
    public void Los_identificadores_se_comparan_por_valor_y_se_componen_sin_chocar()
    {
        Assert.Equal(new IdJugador(3), new IdJugador(3));
        Assert.True(new IdJugador(1).CompareTo(new IdJugador(2)) < 0);
        Assert.True(IdJugador.Ninguno.EsNinguno);
        Assert.Equal(default, IdJugador.Ninguno);
        Assert.True(new Termino(2) > new Termino(1));
        Assert.Equal(new Termino(5), new Termino(4).Siguiente);
        Assert.NotEqual(IdLease.Componer(new Termino(1), 7), IdLease.Componer(new Termino(2), 7));
        Assert.NotEqual(IdDeposito.Componer(new Termino(1), 7).Valor, IdDeposito.Componer(new Termino(1), 8).Valor);
        Assert.True(IdCoven.Ninguno.EsNinguno);
        Assert.Equal(new TipoEntradaDiario(0x0102), new TipoEntradaDiario(MaquinasDelDiario.Reservas, 2));
        Assert.Equal(MaquinasDelDiario.Reservas, new TipoEntradaDiario(0x0102).Maquina);
    }
}

public class HuellasDeParidadPruebas
{
    private static Huella256 H(string texto) => Huella256.Calcular(Encoding.UTF8.GetBytes(texto));

    [Fact]
    public void La_huella_de_ficheros_no_depende_del_orden_de_entrada_y_si_del_contenido()
    {
        var a = new Dictionary<string, Huella256> { ["heroes/crusader/crusader.info.darkest"] = H("1"), ["trinkets/x.json"] = H("2") };
        var b = a.Reverse().ToArray();
        Assert.Equal(HuellasDeParidad.DeFicheros(a), HuellasDeParidad.DeFicheros(b));

        var tocado = new Dictionary<string, Huella256>(a) { ["trinkets/x.json"] = H("3") };
        Assert.NotEqual(HuellasDeParidad.DeFicheros(a), HuellasDeParidad.DeFicheros(tocado));

        var otraRuta = new Dictionary<string, Huella256> { ["heroes/crusader/crusader.info.darkest"] = H("1"), ["trinkets/y.json"] = H("2") };
        Assert.NotEqual(HuellasDeParidad.DeFicheros(a), HuellasDeParidad.DeFicheros(otraRuta));

        Assert.Throws<ArgumentException>(() => HuellasDeParidad.DeFicheros(
            [new KeyValuePair<string, Huella256>("a", H("1")), new KeyValuePair<string, Huella256>("a", H("2"))]));
    }

    [Fact]
    public void La_huella_de_una_lista_depende_del_orden()
    {
        var uno = HuellasDeParidad.DeLista([("Steam", "111"), ("mod_local_source", "烈阳之眸 ")]);
        var dos = HuellasDeParidad.DeLista([("mod_local_source", "烈阳之眸 "), ("Steam", "111")]);
        var sinEspacio = HuellasDeParidad.DeLista([("Steam", "111"), ("mod_local_source", "烈阳之眸")]);
        Assert.NotEqual(uno, dos);
        Assert.NotEqual(uno, sinEspacio);
        Assert.Equal(uno, HuellasDeParidad.DeLista([("Steam", "111"), ("mod_local_source", "烈阳之眸 ")]));
    }

    [Fact]
    public void La_huella_total_ignora_lo_que_es_solo_para_ensenar_y_cambia_con_lo_demas()
    {
        var m = ParidadDoble.ManifiestoDePrueba("A", "B", "C");
        Assert.Equal(HuellasDeParidad.Total(m), m.HuellaTotal);
        Assert.False(m.HuellaTotal.EsVacia);

        // No entran: titulo, numero de ficheros y bytes de cada mod, ni la propia huella total declarada.
        var maquillado = m with
        {
            Mods = m.Mods.Select(x => x with { Titulo = "otro titulo", NumFicheros = 99, Bytes = 12345 }).ToArray(),
            HuellaTotal = Huella256.Vacia,
        };
        Assert.Equal(m.HuellaTotal, HuellasDeParidad.Total(maquillado));

        // Las listas de DLC se comparan como conjuntos (se ordenan); la de mods, en su orden.
        Assert.Equal(m.HuellaTotal, HuellasDeParidad.Total(m with { DlcEnPartida = m.DlcEnPartida.Reverse().ToArray() }));
        Assert.NotEqual(m.HuellaTotal, HuellasDeParidad.Total(m with { Mods = m.Mods.Reverse().ToArray() }));
        Assert.NotEqual(m.HuellaTotal, HuellasDeParidad.Total(m with { BuildId = "otra" }));
        Assert.NotEqual(m.HuellaTotal, HuellasDeParidad.Total(m with { HuellaOverlayEfectivo = H("x") }));
        Assert.NotEqual(m.HuellaTotal, HuellasDeParidad.Total(m with { VersionesPersist = [new VersionPersist("raid", 1)] }));
        Assert.Equal(HuellasDeParidad.Total(maquillado), HuellasDeParidad.ConTotal(maquillado).HuellaTotal);
    }

    [Fact]
    public void El_doble_de_paridad_acepta_lo_igual_y_explica_el_orden_distinto()
    {
        var paridad = new ParidadDoble();
        var guardian = ParidadDoble.ManifiestoDePrueba("A", "B", "C");
        var igual = ParidadDoble.ManifiestoDePrueba("A", "B", "C");
        var otroOrden = ParidadDoble.ManifiestoDePrueba("A", "C", "B");
        var otroMod = ParidadDoble.ManifiestoDePrueba("A", "B", "D");

        Assert.True(paridad.Comparar(guardian, igual).Ok);

        var veredicto = paridad.Comparar(guardian, otroOrden);
        Assert.False(veredicto.Ok);
        var diferencia = Assert.Single(veredicto.Diferencias);
        Assert.Equal(ClaseDiferencia.ModOrden, diferencia.Clase);
        Assert.Equal(GravedadDiferencia.Bloquea, diferencia.Gravedad);
        Assert.Equal(RemedioParidad.CopiarOrdenDelGuardian, diferencia.Remedio);
        Assert.Contains("posicion 2", diferencia.TextoHumano);
        Assert.Equal(guardian.HuellaTotal, veredicto.HuellaEsperada);
        Assert.Equal(otroOrden.HuellaTotal, veredicto.HuellaObtenida);

        Assert.Equal(ClaseDiferencia.OverlayEfectivo, Assert.Single(paridad.Comparar(guardian, otroMod).Diferencias).Clase);
        Assert.Equal(3, paridad.Comparaciones);
    }

    [Fact]
    public void La_instantanea_de_maquinas_va_y_vuelve_y_rechaza_basura()
    {
        var secciones = new Dictionary<byte, byte[]> { [MaquinasDelDiario.Reservas] = [1, 2, 3], [MaquinasDelDiario.Sesion] = [] };
        var bytes = InstantaneaDeMaquinas.Empaquetar(secciones);
        var leidas = InstantaneaDeMaquinas.Desempaquetar(bytes);
        Assert.Equal(2, leidas.Count);
        Assert.Equal(new byte[] { 1, 2, 3 }, leidas[MaquinasDelDiario.Reservas]);
        Assert.Empty(leidas[MaquinasDelDiario.Sesion]);
        Assert.Equal(bytes, InstantaneaDeMaquinas.Empaquetar(secciones.Reverse()));

        Assert.Throws<ProtocoloException>(() => InstantaneaDeMaquinas.Desempaquetar([]));
        Assert.Throws<ProtocoloException>(() => InstantaneaDeMaquinas.Desempaquetar([9, 0, 0]));
        Assert.Throws<ProtocoloException>(() => InstantaneaDeMaquinas.Desempaquetar([.. bytes, 0]));
        Assert.Throws<ProtocoloException>(() => InstantaneaDeMaquinas.Desempaquetar(bytes.AsSpan(0, bytes.Length - 1).ToArray()));
    }
}

public class BucleManualPruebas
{
    [Fact]
    public void Nada_corre_hasta_drenar_y_corre_en_orden()
    {
        var bucle = new BucleManual();
        var orden = new List<int>();
        bucle.Encolar(() => orden.Add(1));
        bucle.Encolar(() =>
        {
            orden.Add(2);
            bucle.Encolar(() => orden.Add(4)); // lo encolado durante el drenaje tambien sale
        });
        bucle.Encolar(() => orden.Add(3));
        Assert.Empty(orden);
        Assert.Equal(3, bucle.Pendientes);
        Assert.Equal(4, bucle.Drenar());
        Assert.Equal(new[] { 1, 2, 3, 4 }, orden);
        Assert.True(bucle.EnElBucle);
    }

    [Fact]
    public void Los_temporizadores_saltan_a_su_hora_exacta_y_en_orden()
    {
        var bucle = new BucleManual();
        var inicio = bucle.Reloj.AhoraMs;
        var disparos = new List<(string Quien, long Cuando)>();
        bucle.Programar(TimeSpan.FromMilliseconds(300), () => disparos.Add(("tarde", bucle.Reloj.AhoraMs - inicio)));
        bucle.Programar(TimeSpan.FromMilliseconds(100), () => disparos.Add(("pronto", bucle.Reloj.AhoraMs - inicio)));
        bucle.Programar(TimeSpan.FromMilliseconds(100), () => disparos.Add(("pronto-2", bucle.Reloj.AhoraMs - inicio)));
        var cancelado = bucle.Programar(TimeSpan.FromMilliseconds(200), () => disparos.Add(("cancelado", 0)));
        cancelado.Cancelar();
        Assert.False(cancelado.Pendiente);

        bucle.Drenar();
        Assert.Empty(disparos);
        bucle.Avanzar(TimeSpan.FromMilliseconds(99));
        Assert.Empty(disparos);
        bucle.Avanzar(TimeSpan.FromMilliseconds(1000));
        Assert.Equal(new[] { ("pronto", 100L), ("pronto-2", 100L), ("tarde", 300L) }, disparos);
        Assert.Equal(inicio + 1099, bucle.Reloj.AhoraMs);
    }

    [Fact]
    public void Un_temporizador_periodico_salta_cada_periodo_hasta_cancelarlo()
    {
        var bucle = new BucleManual();
        var inicio = bucle.Reloj.AhoraMs;
        var cuando = new List<long>();
        ITemporizador? t = null;
        t = bucle.ProgramarPeriodico(TimeSpan.FromSeconds(1), () =>
        {
            cuando.Add(bucle.Reloj.AhoraMs - inicio);
            if (cuando.Count == 3) t!.Cancelar();
        });
        Assert.True(t.Pendiente);
        bucle.Avanzar(TimeSpan.FromSeconds(10));
        Assert.Equal(new long[] { 1000, 2000, 3000 }, cuando);
        Assert.False(t.Pendiente);
        Assert.Throws<ArgumentOutOfRangeException>(() => bucle.ProgramarPeriodico(TimeSpan.Zero, () => { }));
    }

    [Fact]
    public void Un_temporizador_que_programa_otro_dentro_del_mismo_avance_tambien_salta()
    {
        var bucle = new BucleManual();
        var hechos = new List<string>();
        bucle.Programar(TimeSpan.FromMilliseconds(10), () =>
        {
            hechos.Add("primero");
            bucle.Programar(TimeSpan.FromMilliseconds(10), () => hechos.Add("segundo"));
        });
        bucle.Avanzar(TimeSpan.FromMilliseconds(25));
        Assert.Equal(new[] { "primero", "segundo" }, hechos);
    }

    [Fact]
    public void Una_excepcion_en_un_trabajo_sale_por_drenar()
    {
        var bucle = new BucleManual();
        bucle.Encolar(() => throw new InvalidOperationException("pum"));
        Assert.Throws<InvalidOperationException>(() => bucle.Drenar());
    }

    [Fact]
    public void Un_await_hecho_en_el_bucle_reanuda_en_el_bucle()
    {
        var bucle = new BucleManual();
        var hiloTrasAwait = -1;
        var fin = false;
        bucle.Encolar(async () =>
        {
            await Task.Run(() => Thread.Sleep(5)); // trabajo "pesado" fuera del bucle
            hiloTrasAwait = Environment.CurrentManagedThreadId;
            fin = true;
        });
        Assert.True(bucle.DrenarHasta(() => fin, TimeSpan.FromSeconds(10)));
        Assert.Equal(Environment.CurrentManagedThreadId, hiloTrasAwait);
    }

    [Fact]
    public void El_reloj_manual_no_retrocede_y_el_registro_en_memoria_guarda_los_sucesos()
    {
        var reloj = new RelojManual(500);
        Assert.Equal(500, reloj.AhoraMs);
        reloj.FijarMs(700);
        Assert.Throws<ArgumentException>(() => reloj.FijarMs(600));
        Assert.Equal(TimeSpan.FromMilliseconds(700), reloj.AhoraUtc - new RelojManual(0).AhoraUtc);

        var registro = new RegistroEnMemoria(reloj);
        registro.Info("sesion", "GUARDIAN_ELEGIDO", "J1 en T2");
        registro.Traza("red", "TRAMA", "x");
        registro.NivelMinimo = NivelSuceso.Aviso;
        registro.Info("sesion", "NO_SE_GUARDA", "");
        registro.Error("red", "FALLO", "y");
        Assert.True(registro.Hay("GUARDIAN_ELEGIDO"));
        Assert.False(registro.Hay("NO_SE_GUARDA"));
        Assert.Equal(1, registro.Cuenta("FALLO"));
        Assert.Equal(700, registro.Sucesos[0].TMs);
        Assert.Contains("GUARDIAN_ELEGIDO", registro.Volcado());
        RegistroNulo.Instancia.Error("x", "Y", "z"); // no lanza
        Assert.False(RegistroNulo.Instancia.Activo(NivelSuceso.Error));
    }
}

public class BucleDeHiloPruebas
{
    private static readonly TimeSpan Plazo = TimeSpan.FromSeconds(20);

    [Fact]
    public void Ejecuta_en_su_hilo_en_orden_y_sobrevive_a_una_excepcion()
    {
        var fallos = new List<Exception>();
        using var bucle = new BucleDeHilo(nombre: "prueba-bucle", alFallar: fallos.Add);
        Assert.False(bucle.EnElBucle);
        var orden = new List<int>();
        var enElBucle = false;
        using var fin = new ManualResetEventSlim();
        bucle.Encolar(() => orden.Add(1)); // encolado antes de arrancar
        bucle.Iniciar();
        bucle.Iniciar(); // arrancar dos veces no hace nada
        bucle.Encolar(() => throw new InvalidOperationException("pum"));
        bucle.Encolar(() =>
        {
            orden.Add(2);
            enElBucle = bucle.EnElBucle;
        });
        bucle.Encolar(fin.Set);
        Assert.True(fin.Wait(Plazo));
        Assert.Equal(new[] { 1, 2 }, orden);
        Assert.True(enElBucle);
        Assert.IsType<InvalidOperationException>(Assert.Single(fallos));
    }

    [Fact]
    public void Los_temporizadores_saltan_en_el_hilo_del_bucle_y_se_pueden_cancelar()
    {
        using var bucle = new BucleDeHilo();
        bucle.Iniciar();
        using var unaVez = new ManualResetEventSlim();
        using var tresVeces = new CountdownEvent(3);
        var enElBucle = false;
        var inicio = bucle.Reloj.AhoraMs;
        long transcurrido = -1;
        var saltoElCancelado = false;
        var cancelado = bucle.Programar(TimeSpan.FromMilliseconds(20), () => saltoElCancelado = true);
        cancelado.Cancelar();
        bucle.Programar(TimeSpan.FromMilliseconds(60), () =>
        {
            transcurrido = bucle.Reloj.AhoraMs - inicio;
            enElBucle = bucle.EnElBucle;
            unaVez.Set();
        });
        var periodico = bucle.ProgramarPeriodico(TimeSpan.FromMilliseconds(15), () =>
        {
            if (!tresVeces.IsSet) tresVeces.Signal();
        });
        Assert.True(unaVez.Wait(Plazo));
        Assert.True(tresVeces.Wait(Plazo));
        periodico.Cancelar();
        Assert.True(enElBucle);
        Assert.True(transcurrido >= 55, $"Salto a los {transcurrido} ms y se pidio a los 60.");
        Assert.False(cancelado.Pendiente);
        Assert.False(saltoElCancelado);
    }

    [Fact]
    public async Task EncolarAsync_devuelve_el_resultado_o_la_excepcion_y_el_await_vuelve_al_bucle()
    {
        using var bucle = new BucleDeHilo();
        bucle.Iniciar();
        Assert.Equal(42, await bucle.EncolarAsync(() => 42).WaitAsync(Plazo));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            bucle.EncolarAsync(() => throw new InvalidOperationException("pum")).WaitAsync(Plazo));
        Assert.Throws<InvalidOperationException>(() => bucle.ExigirBucle());
        await bucle.EncolarAsync(() => bucle.ExigirBucle()).WaitAsync(Plazo); // dentro si vale

        var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        bucle.Encolar(async () =>
        {
            await Task.Delay(10);
            tcs.SetResult(bucle.EnElBucle);
        });
        Assert.True(await tcs.Task.WaitAsync(Plazo));
    }

    [Fact]
    public void Detener_para_el_hilo_y_lo_encolado_despues_se_ignora()
    {
        var bucle = new BucleDeHilo();
        bucle.Iniciar();
        using var corrio = new ManualResetEventSlim();
        bucle.Encolar(corrio.Set);
        Assert.True(corrio.Wait(Plazo));
        bucle.Detener();
        var despues = false;
        bucle.Encolar(() => despues = true);
        Thread.Sleep(30);
        Assert.False(despues);
        bucle.Dispose(); // dos veces no pasa nada
    }

    [Fact]
    public void El_reloj_del_sistema_es_monotono()
    {
        var reloj = new RelojSistema();
        var a = reloj.AhoraMs;
        Thread.Sleep(15);
        var b = reloj.AhoraMs;
        Assert.True(b >= a + 10, $"{a} -> {b}");
        Assert.True((DateTimeOffset.UtcNow - reloj.AhoraUtc).Duration() < TimeSpan.FromSeconds(5));
    }
}
