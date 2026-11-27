using DDCoop.Blobs;

namespace DDCoop.Blobs.Pruebas;

/// <summary>
/// La transferencia de blobs entre vecinos de la estrella (Guardian J1 y seguidores) sobre los dobles del nucleo:
/// <see cref="EstrellaEnMemoria"/> + <see cref="BucleManual"/>. Cada jugador tiene su almacen en disco, en una
/// carpeta temporal propia.
/// </summary>
public class TransferenciaPruebas
{
    private static readonly IdJugador J1 = new(1);
    private static readonly IdJugador J2 = new(2);
    private static readonly IdJugador J3 = new(3);

    /// <summary>Deja pasar los mensajes al manejador de verdad hasta que la prueba «corta el cable».</summary>
    private sealed class Cable(IManejadorDeMensajes destino) : IManejadorDeMensajes
    {
        public IManejadorDeMensajes Destino { get; set; } = destino;
        public Func<IMensaje, bool>? Cortar { get; set; }
        public int Tragados { get; private set; }
        public IReadOnlyCollection<TipoMensaje> TiposAtendidos => Destino.TiposAtendidos;

        public void Atender(IdJugador origen, IMensaje mensaje)
        {
            if (Cortar?.Invoke(mensaje) == true) Tragados++;
            else Destino.Atender(origen, mensaje);
        }
    }

    /// <summary>Un almacen que, cuando se le dice, sirve un trozo con un byte cambiado.</summary>
    private sealed class AlmacenQueMiente(IAlmacenBlobs real) : IAlmacenBlobs
    {
        public int? TrozoFalso { get; set; }
        public bool Contiene(IdBlob id) => real.Contiene(id);
        public DescriptorBlob? Describir(IdBlob id) => real.Describir(id);
        public IReadOnlyList<DescriptorBlob> Listar() => real.Listar();
        public IdBlob Guardar(ReadOnlySpan<byte> contenido, TipoBlob tipo, string etiqueta) => real.Guardar(contenido, tipo, etiqueta);
        public byte[]? Leer(IdBlob id) => real.Leer(id);

        public int LeerTrozo(IdBlob id, int indice, int tamTrozo, Span<byte> destino)
        {
            var n = real.LeerTrozo(id, indice, tamTrozo, destino);
            if (n > 0 && indice == TrozoFalso) destino[0] ^= 0xFF;
            return n;
        }

        public IRecepcionBlob AbrirRecepcion(IdBlob id, long tam, int tamTrozo, TipoBlob tipo, string etiqueta) =>
            real.AbrirRecepcion(id, tam, tamTrozo, tipo, etiqueta);
    }

    private sealed class Jugador
    {
        public IdJugador Id { get; }
        public NodoDeEstrella Nodo { get; }
        public string Carpeta { get; }
        public AlmacenBlobsEnDisco Disco { get; private set; }
        public AlmacenQueMiente Almacen { get; private set; }
        public TransferenciaDeBlobs Blobs { get; private set; }
        public Cable Cable { get; }
        public List<(IdBlob Blob, IdJugador Par)> Completados { get; } = new();
        public List<(IdBlob Blob, IdJugador Par)> Entregados { get; } = new();
        public List<(IdBlob Blob, IdJugador Par, ResultadoBlob Resultado, string Detalle)> Fallidos { get; } = new();

        private readonly Montaje _m;
        private readonly long _maxTamBlob;

        public Jugador(Montaje m, IdJugador id, long maxTamBlob)
        {
            _m = m;
            _maxTamBlob = maxTamBlob;
            Id = id;
            Nodo = m.Estrella.Unir(id);
            Carpeta = DatosDePruebas.CarpetaTemporal("blobs-" + id);
            (Disco, Almacen, Blobs) = Montar();
            Cable = new Cable(Blobs);
            Nodo.Registrar(Cable);
        }

        /// <summary>El demonio de este jugador «se reinicia»: almacen y transferencia nuevos sobre la misma carpeta.</summary>
        public void Reiniciar()
        {
            (Disco, Almacen, Blobs) = Montar();
            Cable.Destino = Blobs;
            Cable.Cortar = null;
        }

        private (AlmacenBlobsEnDisco, AlmacenQueMiente, TransferenciaDeBlobs) Montar()
        {
            var disco = new AlmacenBlobsEnDisco(Carpeta, _m.Bucle.Reloj, _m.Registro);
            var almacen = new AlmacenQueMiente(disco);
            var blobs = new TransferenciaDeBlobs(almacen, Nodo, _m.Bucle, Tiempos.PorDefecto, _m.Registro, tamTrozo: 1024, maxTamBlob: _maxTamBlob);
            blobs.AlCompletar += (b, p) => Completados.Add((b, p));
            blobs.AlEntregar += (b, p) => Entregados.Add((b, p));
            blobs.AlFallar += (b, p, r, d) => Fallidos.Add((b, p, r, d));
            return (disco, almacen, blobs);
        }
    }

    private sealed class Montaje
    {
        public BucleManual Bucle { get; } = new();
        public RegistroEnMemoria Registro { get; }
        public EstrellaEnMemoria Estrella { get; }
        public Jugador G { get; }
        public Jugador S { get; }

        public Montaje(long maxDelSeguidor = 16 * 1024 * 1024)
        {
            Registro = new RegistroEnMemoria(Bucle.Reloj);
            Estrella = new EstrellaEnMemoria(Bucle, J1);
            G = new Jugador(this, J1, 16 * 1024 * 1024);
            S = new Jugador(this, J2, maxDelSeguidor);
        }

        /// <summary>Los mensajes encaminados, como texto corto: "J1>J2 BLOB_OFFER".</summary>
        public List<string> Trafico(int desde = 0) =>
            Estrella.Historial.Skip(desde).Select(h => $"{h.De}>{h.A} {h.Mensaje.Info.Nombre}").ToList();

        public int Trozos(int desde = 0) => Estrella.Historial.Skip(desde).Count(h => h.Mensaje is MsjBlobTrozo);
    }

    private static byte[] Azar(int n, int semilla = 11)
    {
        var b = new byte[n];
        new Random(semilla).NextBytes(b);
        return b;
    }

    // -----------------------------------------------------------------------------------------------------

    [Fact]
    public void Ofrecer_lleva_el_blob_entero_al_vecino_que_lo_verifica_y_lo_confirma()
    {
        var m = new Montaje();
        var contenido = Azar(10_000);
        var id = m.G.Disco.Guardar(contenido, TipoBlob.PerfilCompleto, "perfil de prueba");
        Assert.True(m.G.Blobs.Ofrecer(J2, id));
        Assert.Single(m.G.Blobs.Transferencias, t => !t.Terminada && !t.Entrante);
        m.Bucle.Drenar();

        Assert.Equal(contenido, m.S.Disco.Leer(id));
        var d = m.S.Disco.Describir(id)!;
        Assert.Equal((10_000L, TipoBlob.PerfilCompleto, "perfil de prueba"), (d.Tam, d.Tipo, d.Etiqueta));
        Assert.Equal(new[] { (id, J1) }, m.S.Completados);
        Assert.Equal(new[] { (id, J2) }, m.G.Entregados);
        Assert.Empty(m.G.Fallidos);
        Assert.Empty(m.S.Fallidos);
        Assert.Empty(m.S.Entregados);

        var trafico = m.Trafico();
        Assert.Equal("J1>J2 BLOB_OFFER", trafico[0]);
        Assert.Equal("J2>J1 BLOB_WANT", trafico[1]);
        Assert.Equal(Enumerable.Repeat("J1>J2 BLOB_CHUNK", 10), trafico.Skip(2).Take(10));
        Assert.Equal("J2>J1 BLOB_DONE", trafico[12]);
        Assert.Equal(13, trafico.Count);
        Assert.Equal(Enumerable.Range(0, 10).Select(i => (uint)i),
            m.Estrella.Historial.Select(h => h.Mensaje).OfType<MsjBlobTrozo>().Select(t => t.Indice));

        var hechaG = Assert.Single(m.G.Blobs.Transferencias);
        var hechaS = Assert.Single(m.S.Blobs.Transferencias);
        Assert.Equal((true, false, ResultadoBlob.Completo, 10), (hechaG.Terminada, hechaG.Entrante, hechaG.Resultado, hechaG.TrozosHechos));
        Assert.Equal((true, true, ResultadoBlob.Completo, 10), (hechaS.Terminada, hechaS.Entrante, hechaS.Resultado, hechaS.TrozosHechos));
        m.Bucle.Avanzar(TimeSpan.FromMinutes(5)); // ningun plazo queda armado
        Assert.Empty(m.G.Fallidos);
        Assert.Empty(m.S.Fallidos);
    }

    [Fact]
    public void Pedir_un_blob_del_que_solo_se_sabe_el_id_funciona_en_los_dos_sentidos()
    {
        var m = new Montaje();
        var delGuardian = Azar(5000, 1);
        var delSeguidor = Azar(3333, 2);
        var a = m.G.Disco.Guardar(delGuardian, TipoBlob.PerfilCompleto, "a");
        var b = m.S.Disco.Guardar(delSeguidor, TipoBlob.Trazas, "b");

        Assert.True(m.S.Blobs.Pedir(J1, a));
        Assert.True(m.S.Blobs.Pedir(J1, a)); // pedirlo otra vez mientras llega no hace nada
        Assert.True(m.G.Blobs.Pedir(J2, b));
        m.Bucle.Drenar();

        Assert.Equal(delGuardian, m.S.Disco.Leer(a));
        Assert.Equal(delSeguidor, m.G.Disco.Leer(b));
        Assert.Equal(new[] { (a, J1) }, m.S.Completados);
        Assert.Equal(new[] { (b, J2) }, m.G.Completados);
        Assert.Equal(new[] { (a, J2) }, m.G.Entregados);
        Assert.Equal(new[] { (b, J1) }, m.S.Entregados);

        // La peticion es un BLOB_WANT sin tramos; el otro contesta SOLO con la oferta y se sigue como siempre.
        var deA = m.Estrella.Historial.Where(h => h.Mensaje is MsjBlobQuiero q && q.Blob == a).Select(h => ((MsjBlobQuiero)h.Mensaje).Rangos).ToList();
        Assert.Equal(2, deA.Count);
        Assert.Empty(deA[0]);
        Assert.Equal(new[] { new RangoTrozos(0, 5) }, deA[1]);
        Assert.Equal(5 + 4, m.Trozos());
    }

    [Fact]
    public void Lo_que_no_hay_que_mandar_no_se_manda()
    {
        var m = new Montaje();
        var contenido = Azar(4000);
        var id = m.G.Disco.Guardar(contenido, TipoBlob.PerfilCompleto, "");
        var nadie = new IdBlob(Huella256.Calcular("no existe"u8));

        // Ofrecer lo que no se tiene, o a quien no es vecino, es false sin trafico.
        Assert.False(m.G.Blobs.Ofrecer(J2, nadie));
        Assert.False(m.G.Blobs.Ofrecer(J3, id));
        Assert.False(m.S.Blobs.Pedir(J3, id));
        Assert.Empty(m.Trafico());

        // Pedir lo que nadie tiene: BLOB_DONE(NoDisponible).
        Assert.True(m.S.Blobs.Pedir(J1, nadie));
        m.Bucle.Drenar();
        var fallo = Assert.Single(m.S.Fallidos);
        Assert.Equal((nadie, J1, ResultadoBlob.NoDisponible), (fallo.Blob, fallo.Par, fallo.Resultado));
        Assert.Empty(m.G.Fallidos);

        // Ofrecer lo que el otro ya tiene: contesta Completo y no viaja ni un trozo.
        m.S.Disco.Guardar(contenido, TipoBlob.PerfilCompleto, "");
        var antes = m.Estrella.Historial.Count;
        Assert.True(m.G.Blobs.Ofrecer(J2, id));
        m.Bucle.Drenar();
        Assert.Equal(new[] { "J1>J2 BLOB_OFFER", "J2>J1 BLOB_DONE" }, m.Trafico(antes));
        Assert.Equal(new[] { (id, J2) }, m.G.Entregados);
        Assert.Empty(m.S.Completados); // no ha llegado nada nuevo

        // Pedir lo que ya se tiene: aviso en la siguiente vuelta, sin trafico.
        antes = m.Estrella.Historial.Count;
        Assert.True(m.S.Blobs.Pedir(J1, id));
        Assert.Empty(m.S.Completados);
        m.Bucle.Drenar();
        Assert.Equal(new[] { (id, J1) }, m.S.Completados);
        Assert.Empty(m.Trafico(antes));
    }

    [Fact]
    public void Una_transferencia_cortada_se_reanuda_pidiendo_solo_lo_que_falta()
    {
        var m = new Montaje();
        var contenido = Azar(40 * 1024);
        var id = m.G.Disco.Guardar(contenido, TipoBlob.PerfilCompleto, "grande");

        // El cable del seguidor se corta tras 15 trozos: los demas se pierden.
        var vistos = 0;
        m.S.Cable.Cortar = mensaje => mensaje is MsjBlobTrozo && ++vistos > 15;
        Assert.True(m.G.Blobs.Ofrecer(J2, id));
        m.Bucle.Drenar();
        Assert.Equal(25, m.S.Cable.Tragados);
        Assert.False(m.S.Disco.Contiene(id));
        Assert.Empty(m.S.Completados);

        // Los dos lados se enteran de que el otro ha caido: paran y avisan; lo recibido se conserva.
        m.G.Blobs.AlPerderJugador(J2);
        m.S.Blobs.AlPerderJugador(J1);
        Assert.Equal(ResultadoBlob.Cancelado, Assert.Single(m.G.Fallidos).Resultado);
        Assert.Equal(ResultadoBlob.Cancelado, Assert.Single(m.S.Fallidos).Resultado);
        Assert.DoesNotContain(m.G.Blobs.Transferencias, t => !t.Terminada);
        Assert.Equal(2, Directory.GetFiles(m.S.Disco.CarpetaParciales).Length);

        // El seguidor se reinicia y lo vuelve a pedir: solo viajan los 25 trozos que faltaban.
        m.S.Reiniciar();
        var antes = m.Estrella.Historial.Count;
        Assert.True(m.S.Blobs.Pedir(J1, id));
        m.Bucle.Drenar();
        Assert.Equal(contenido, m.S.Disco.Leer(id));
        Assert.Equal(25, m.Trozos(antes));
        var peticion = m.Estrella.Historial.Skip(antes).Select(h => h.Mensaje).OfType<MsjBlobQuiero>().Last();
        Assert.Equal(new[] { new RangoTrozos(15, 25) }, peticion.Rangos);
        Assert.Equal(new[] { (id, J1) }, m.S.Completados);
        Assert.Equal(new[] { (id, J2) }, m.G.Entregados);
    }

    [Fact]
    public void Si_lo_recibido_no_casa_con_el_SHA256_fallan_los_dos_lados_y_se_puede_repetir()
    {
        var m = new Montaje();
        var contenido = Azar(8 * 1024);
        var id = m.G.Disco.Guardar(contenido, TipoBlob.PerfilCompleto, "");
        m.G.Almacen.TrozoFalso = 3;
        Assert.True(m.G.Blobs.Ofrecer(J2, id));
        m.Bucle.Drenar();

        Assert.False(m.S.Disco.Contiene(id));
        Assert.Equal((id, J1, ResultadoBlob.HashIncorrecto), (m.S.Fallidos[0].Blob, m.S.Fallidos[0].Par, m.S.Fallidos[0].Resultado));
        Assert.Equal((id, J2, ResultadoBlob.HashIncorrecto), (m.G.Fallidos[0].Blob, m.G.Fallidos[0].Par, m.G.Fallidos[0].Resultado));
        Assert.Empty(m.S.Completados);
        Assert.Empty(m.G.Entregados);
        Assert.Equal(2, Directory.GetFiles(m.S.Disco.CarpetaCuarentena).Length); // apartado, no borrado

        m.G.Almacen.TrozoFalso = null;
        Assert.True(m.G.Blobs.Ofrecer(J2, id));
        m.Bucle.Drenar();
        Assert.Equal(contenido, m.S.Disco.Leer(id));
        Assert.Single(m.S.Completados);
        Assert.Single(m.G.Entregados);
    }

    [Fact]
    public void Una_oferta_demasiado_grande_incoherente_o_no_querida_se_rechaza()
    {
        var m = new Montaje(maxDelSeguidor: 5000);
        var id = m.G.Disco.Guardar(Azar(10_000), TipoBlob.PerfilCompleto, "");
        Assert.True(m.G.Blobs.Ofrecer(J2, id));
        m.Bucle.Drenar();
        var fallo = Assert.Single(m.G.Fallidos);
        Assert.Equal((id, J2, ResultadoBlob.Rechazado), (fallo.Blob, fallo.Par, fallo.Resultado));
        Assert.Contains("5000", fallo.Detalle);
        Assert.Equal(0, m.Trozos());

        // Ofertas a mano que no cuadran: siempre BLOB_DONE(Rechazado), nunca una recepcion abierta.
        var otro = new IdBlob(Huella256.Calcular("otro"u8));
        MsjBlobOferta[] malas =
        [
            new(otro, 100, 10, 3, TipoBlob.PerfilCompleto, "trozos que no cuadran"),
            new(otro, 100, 0, 0, TipoBlob.PerfilCompleto, "tamano de trozo cero"),
            new(otro, 100, 10, 10, TipoBlob.Desconocido, "tipo desconocido"),
            new(otro, 100, 10, 10, (TipoBlob)200, "tipo del futuro"),
        ];
        foreach (var mala in malas)
        {
            Assert.True(m.G.Nodo.EnviarA(J2, mala));
            m.Bucle.Drenar();
            var respuesta = Assert.IsType<MsjBlobFin>(m.Estrella.Historial[^1].Mensaje);
            Assert.Equal((otro, ResultadoBlob.Rechazado), (respuesta.Blob, respuesta.Resultado));
        }

        Assert.False(Directory.Exists(m.S.Disco.CarpetaParciales));

        // Con filtro propio: el receptor decide.
        m.S.Blobs.FiltroDeOfertas = (oferta, origen) => oferta.Tipo == TipoBlob.Trazas && origen == J1;
        var pequeno = m.G.Disco.Guardar(Azar(100), TipoBlob.PerfilCompleto, "");
        var trazas = m.G.Disco.Guardar(Azar(101), TipoBlob.Trazas, "");
        Assert.True(m.G.Blobs.Ofrecer(J2, pequeno));
        Assert.True(m.G.Blobs.Ofrecer(J2, trazas));
        m.Bucle.Drenar();
        Assert.False(m.S.Disco.Contiene(pequeno));
        Assert.True(m.S.Disco.Contiene(trazas));
    }

    [Fact]
    public void Si_nadie_contesta_el_plazo_vence_y_se_avisa()
    {
        var m = new Montaje();
        var id = m.G.Disco.Guardar(Azar(3000), TipoBlob.PerfilCompleto, "");
        var plazo = Tiempos.PorDefecto.PlazoDeTrozo;

        // a) El seguidor pide y el Guardian no oye (cable cortado).
        m.G.Cable.Cortar = _ => true;
        Assert.True(m.S.Blobs.Pedir(J1, id));
        m.Bucle.Avanzar(plazo - TimeSpan.FromMilliseconds(1));
        Assert.Empty(m.S.Fallidos);
        m.Bucle.Avanzar(TimeSpan.FromMilliseconds(1));
        var fallo = Assert.Single(m.S.Fallidos);
        Assert.Equal((id, J1, ResultadoBlob.Cancelado), (fallo.Blob, fallo.Par, fallo.Resultado));
        Assert.Contains("Plazo agotado", fallo.Detalle);

        // b) El Guardian ofrece y el seguidor no oye.
        m.G.Cable.Cortar = null;
        m.S.Cable.Cortar = _ => true;
        Assert.True(m.G.Blobs.Ofrecer(J2, id));
        m.Bucle.Avanzar(plazo);
        Assert.Equal((id, J2, ResultadoBlob.Cancelado), (m.G.Fallidos[0].Blob, m.G.Fallidos[0].Par, m.G.Fallidos[0].Resultado));

        // c) A mitad: llegan 2 trozos y el resto se pierde; al vencer, el receptor avisa al emisor y los dos paran.
        m.S.Cable.Cortar = null;
        m.S.Fallidos.Clear();
        m.G.Fallidos.Clear();
        var vistos = 0;
        m.S.Cable.Cortar = mensaje => mensaje is MsjBlobTrozo && ++vistos > 2;
        Assert.True(m.G.Blobs.Ofrecer(J2, id));
        m.Bucle.Avanzar(plazo);
        Assert.Equal(ResultadoBlob.Cancelado, Assert.Single(m.S.Fallidos).Resultado);
        Assert.Equal(ResultadoBlob.Cancelado, Assert.Single(m.G.Fallidos).Resultado);
        Assert.DoesNotContain(m.S.Blobs.Transferencias, t => !t.Terminada);
        Assert.DoesNotContain(m.G.Blobs.Transferencias, t => !t.Terminada);

        // Y al volver el cable, se reanuda: solo viaja el trozo que faltaba.
        m.S.Cable.Cortar = null;
        var antes = m.Estrella.Historial.Count;
        Assert.True(m.S.Blobs.Pedir(J1, id));
        m.Bucle.Drenar();
        Assert.True(m.S.Disco.Contiene(id));
        Assert.Equal(1, m.Trozos(antes));
    }

    [Fact]
    public void Trozos_y_peticiones_que_no_tocan_no_rompen_nada()
    {
        var m = new Montaje();
        var contenido = Azar(5000);
        var id = m.G.Disco.Guardar(contenido, TipoBlob.PerfilCompleto, "");

        // Un trozo de algo que nadie esta recibiendo: se ignora en silencio.
        Assert.True(m.G.Nodo.EnviarA(J2, new MsjBlobTrozo(id, 0, new byte[1024])));
        Assert.True(m.G.Nodo.EnviarA(J2, new MsjBlobFin(id, ResultadoBlob.Cancelado, "de nada en curso")));
        m.Bucle.Drenar();
        Assert.Empty(m.S.Fallidos);
        Assert.Equal(2, m.Estrella.Historial.Count); // sin respuesta

        // Una peticion con tramos fuera de rango corta ESA transferencia con aviso.
        m.S.Cable.Cortar = mensaje => mensaje is MsjBlobOferta; // el seguidor de verdad no contesta: lo hace la prueba
        var antes = m.Estrella.Historial.Count;
        Assert.True(m.G.Blobs.Ofrecer(J2, id));
        m.Bucle.Drenar();
        Assert.True(m.S.Nodo.EnviarA(J1, new MsjBlobQuiero(id, [new RangoTrozos(3, 100)])));
        m.Bucle.Drenar();
        var fallo = Assert.Single(m.G.Fallidos);
        Assert.Equal((ResultadoBlob.Cancelado, true), (fallo.Resultado, fallo.Detalle.Contains("fuera de rango")));
        Assert.Equal(0, m.Trozos(antes)); // el emisor no manda ni un trozo de una peticion imposible

        // Un trozo de tamano imposible en una recepcion viva: el receptor corta y avisa al emisor.
        m.S.Cable.Cortar = mensaje => mensaje is MsjBlobTrozo { Indice: > 0 };
        m.G.Fallidos.Clear();
        m.G.Almacen.TrozoFalso = null;
        Assert.True(m.G.Nodo.EnviarA(J2, new MsjBlobOferta(id, 5000, 1024, 5, TipoBlob.PerfilCompleto, "a mano")));
        m.Bucle.Drenar();
        Assert.True(m.G.Nodo.EnviarA(J2, new MsjBlobTrozo(id, 0, new byte[77])));
        m.Bucle.Drenar();
        Assert.Equal(ResultadoBlob.TamanoIncorrecto, Assert.Single(m.S.Fallidos).Resultado);
        var aviso = m.Estrella.Historial.Select(h => h.Mensaje).OfType<MsjBlobFin>().Last();
        Assert.Equal((id, ResultadoBlob.TamanoIncorrecto), (aviso.Blob, aviso.Resultado));
    }

    [Fact]
    public void Un_blob_vacio_viaja_sin_trozos()
    {
        var m = new Montaje();
        var id = m.G.Disco.Guardar([], TipoBlob.Trazas, "vacio");
        Assert.True(m.G.Blobs.Ofrecer(J2, id));
        m.Bucle.Drenar();
        Assert.Empty(m.S.Disco.Leer(id)!);
        Assert.Equal(new[] { "J1>J2 BLOB_OFFER", "J2>J1 BLOB_DONE" }, m.Trafico());
        Assert.Equal(new[] { (id, J1) }, m.S.Completados);
        Assert.Equal(new[] { (id, J2) }, m.G.Entregados);
    }
}
