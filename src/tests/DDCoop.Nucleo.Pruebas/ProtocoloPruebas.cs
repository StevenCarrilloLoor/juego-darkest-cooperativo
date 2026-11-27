using System.Buffers.Binary;
using System.Reflection;
using System.Text;

namespace DDCoop.Nucleo.Pruebas;

/// <summary>El catalogo esta completo y es coherente.</summary>
public class CatalogoPruebas
{
    private static readonly RegistroDeMensajes Registro = RegistroDeMensajes.Predeterminado;

    [Fact]
    public void Cada_valor_de_TipoMensaje_tiene_su_codec()
    {
        var sinCodec = Enum.GetValues<TipoMensaje>().Where(t => !Registro.Conoce(t)).ToArray();
        Assert.True(sinCodec.Length == 0, "Tipos sin registrar en Catalogo.Crear: " + string.Join(", ", sinCodec));
        Assert.Equal(Enum.GetValues<TipoMensaje>().Length, Registro.Descriptores.Count);
    }

    [Fact]
    public void Cada_clase_de_mensaje_del_nucleo_esta_registrada()
    {
        var clases = typeof(IMensaje).Assembly.GetTypes()
            .Where(t => !t.IsAbstract && !t.IsInterface && typeof(IMensaje).IsAssignableFrom(t))
            .ToArray();
        var registradas = Registro.Clases.ToHashSet();
        var huerfanas = clases.Where(c => !registradas.Contains(c)).Select(c => c.Name).ToArray();
        Assert.True(huerfanas.Length == 0, "Mensajes sin registrar: " + string.Join(", ", huerfanas));
        Assert.Equal(clases.Length, registradas.Count);
    }

    [Fact]
    public void Los_descriptores_son_validos_y_no_se_repiten()
    {
        var descriptores = Registro.Descriptores;
        Assert.Equal(descriptores.Count, descriptores.Select(d => d.Tipo).Distinct().Count());
        Assert.Equal(descriptores.Count, descriptores.Select(d => d.Nombre).Distinct().Count());
        foreach (var d in descriptores)
        {
            Assert.True(d.Version >= 1, d.Nombre);
            Assert.InRange((int)d.Grupo, 0, 6);
            Assert.True(((ushort)d.Tipo & 0xFF) != 0, d.Nombre);
            Assert.True(Enum.IsDefined(d.Canal), d.Nombre);
            Assert.False(string.IsNullOrWhiteSpace(d.Nombre));
        }
    }

    [Fact]
    public void Solo_los_trozos_de_blob_van_por_el_canal_1_y_nada_por_el_2()
    {
        var porCanal = Registro.Descriptores.ToLookup(d => d.Canal);
        Assert.Equal(new[] { TipoMensaje.BlobTrozo }, porCanal[Canal.Blobs].Select(d => d.Tipo).ToArray());
        Assert.Empty(porCanal[Canal.Cosmetico]);
    }

    [Fact]
    public void Estan_todos_los_mensajes_del_catalogo_de_la_arquitectura()
    {
        // Nombres tal cual aparecen en ARQUITECTURA.md 3.6 (RESUME aparece en 0x5 y en 0x6: es un solo mensaje).
        string[] catalogo =
        [
            "HELLO", "PARITY_MANIFEST", "PARITY_VERDICT", "WELCOME", "REJECT", "HEARTBEAT", "WARDEN_ANNOUNCE", "WARDEN_ELECT",
            "PRESENCE", "ROSTER_SNAPSHOT", "RESERVE_REQ", "RESERVE_GRANT", "RESERVE_DENY", "RESERVE_RENEW", "RESERVE_RELEASE",
            "TOWN_LEASE_REQ", "TOWN_LEASE_GRANT", "TOWN_LEASE_DENY", "ESCROW_REQ", "ESCROW_GRANT", "ESCROW_RELEASE", "TOWN_INTENT",
            "TOWN_COMMIT", "TOWN_REJECT", "TOWN_HASH", "TOWN_CHECKPOINT", "WEEK_PROPOSE", "WEEK_VOTE", "WEEK_COMMIT",
            "EXPED_CREATE", "EXPED_LIST", "EXPED_JOIN_OFFER", "EXPED_JOIN_REQ", "EXPED_JOIN_GRANT", "EXPED_JOIN_DENY", "EXPED_IGNORE",
            "OWNERSHIP_SET", "READY", "EMBARK_COMMIT",
            "RAID_TURN_GRANT", "RAID_INTENT", "RAID_COMMIT", "MONSTER_COMMIT", "TOKEN_SET", "RAID_BARRIER", "RAID_DESYNC", "RAID_END",
            "SETTLEMENT",
            "BLOB_OFFER", "BLOB_WANT", "BLOB_CHUNK", "BLOB_DONE", "LOAD_BARRIER", "LOAD_READY", "RESUME",
            "PEER_LOST", "HOST_CLAIM", "HOST_ASSIGN", "PAUSE",
        ];
        var nombres = Registro.Descriptores.Select(d => d.Nombre).ToHashSet();
        var faltan = catalogo.Where(n => !nombres.Contains(n)).ToArray();
        Assert.True(faltan.Length == 0, "Faltan del catalogo 3.6: " + string.Join(", ", faltan));
    }

    [Fact]
    public void Info_de_una_instancia_es_el_descriptor_de_su_clase()
    {
        IMensaje m = new MsjLatido(1, 2);
        Assert.Same(MsjLatido.Descriptor, m.Info);
        Assert.Equal(TipoMensaje.Latido, m.Info.Tipo);
        Assert.Same(MsjLatido.Descriptor, Registro.Descriptor(TipoMensaje.Latido));
        Assert.Equal(typeof(MsjLatido), Registro.Clase(TipoMensaje.Latido));
    }

    [Fact]
    public void Registrar_dos_veces_el_mismo_tipo_falla()
    {
        var r = new RegistroDeMensajes();
        r.Registrar<MsjLatido>();
        Assert.Throws<InvalidOperationException>(() => r.Registrar<MsjLatido>());
    }
}

/// <summary>Ida y vuelta de CADA mensaje del catalogo, con instancias al azar.</summary>
public class IdaYVueltaPruebas
{
    private static readonly RegistroDeMensajes Registro = RegistroDeMensajes.Predeterminado;

    [Theory]
    [MemberData(nameof(TiposDelCatalogo.Todos), MemberType = typeof(TiposDelCatalogo))]
    public void El_mensaje_sobrevive_a_codificar_y_decodificar(Type clase)
    {
        var azar = new Random(Generador.Semilla(clase.Name));
        for (var i = 0; i < 200; i++)
        {
            var original = Generador.Mensaje(clase, azar);
            var seq = (uint)(i + 1);
            var bytes = Registro.CodificarTrama(original, seq);

            var desentramador = new Desentramador();
            Assert.True(desentramador.Agregar(bytes));
            Assert.Equal(EstadoLectura.Completa, desentramador.Siguiente(out var trama, out _));
            Assert.Equal(original.Info.Tipo, trama.Tipo);
            Assert.Equal(original.Info.Canal, trama.Canal);
            Assert.Equal(original.Info.Version, trama.VersionEsquema);
            Assert.Equal(seq, trama.Seq);
            Assert.Equal(EstadoLectura.FaltanDatos, desentramador.Siguiente(out _, out _));
            Assert.Equal(0, desentramador.Pendientes);

            var r = Registro.Decodificar(trama);
            Assert.True(r.Ok, $"{clase.Name} #{i}: {r.Error}");
            Assert.False(r.VersionMayor);
            Assert.IsType(clase, r.Mensaje);
            var diferencia = Igualdad.Diferencia(original, r.Mensaje);
            Assert.True(diferencia is null, $"{clase.Name} #{i}: {diferencia}");
            Assert.Equal(Registro.CodificarCarga(original), Registro.CodificarCarga(r.Mensaje!));
        }
    }

    [Theory]
    [MemberData(nameof(TiposDelCatalogo.Todos), MemberType = typeof(TiposDelCatalogo))]
    public void Cualquier_carga_cortada_da_DatosInsuficientes(Type clase)
    {
        var azar = new Random(Generador.Semilla("corte:" + clase.Name));
        for (var i = 0; i < 12; i++)
        {
            var original = Generador.Mensaje(clase, azar);
            var carga = Registro.CodificarCarga(original);
            var d = original.Info;
            for (var largo = 0; largo < carga.Length; largo++)
            {
                var r = Registro.Decodificar(new Trama(d.Canal, d.Tipo, d.Version, 1, carga.AsMemory(0, largo)));
                Assert.False(r.Ok, $"{clase.Name}: una carga cortada a {largo} de {carga.Length} bytes se dio por buena");
                Assert.Equal(CodigoErrorProtocolo.DatosInsuficientes, r.Error.Codigo);
            }
        }
    }

    [Theory]
    [MemberData(nameof(TiposDelCatalogo.Todos), MemberType = typeof(TiposDelCatalogo))]
    public void Una_version_mayor_se_lee_ignorando_lo_que_sobra_y_la_misma_con_sobras_se_rechaza(Type clase)
    {
        var azar = new Random(Generador.Semilla("version:" + clase.Name));
        var original = Generador.Mensaje(clase, azar);
        var d = original.Info;
        var carga = Registro.CodificarCarga(original);
        var conExtra = carga.Concat(new byte[] { 0xDE, 0xAD, 0xBE, 0xEF, 0x01 }).ToArray();

        var futura = Registro.Decodificar(new Trama(d.Canal, d.Tipo, (ushort)(d.Version + 1), 1, conExtra));
        Assert.True(futura.Ok, futura.Error.ToString());
        Assert.True(futura.VersionMayor);
        Assert.Null(Igualdad.Diferencia(original, futura.Mensaje));

        var futuraSinExtra = Registro.Decodificar(new Trama(d.Canal, d.Tipo, ushort.MaxValue, 1, carga));
        Assert.True(futuraSinExtra.Ok);
        Assert.True(futuraSinExtra.VersionMayor);

        var misma = Registro.Decodificar(new Trama(d.Canal, d.Tipo, d.Version, 1, conExtra));
        Assert.False(misma.Ok);
        Assert.Equal(CodigoErrorProtocolo.BasuraAlFinal, misma.Error.Codigo);

        var cero = Registro.Decodificar(new Trama(d.Canal, d.Tipo, 0, 1, carga));
        Assert.Equal(CodigoErrorProtocolo.VersionInvalida, cero.Error.Codigo);

        var otroCanal = d.Canal == Canal.Control ? Canal.Blobs : Canal.Control;
        var porOtroCanal = Registro.Decodificar(new Trama(otroCanal, d.Tipo, d.Version, 1, carga));
        Assert.Equal(CodigoErrorProtocolo.CanalIncorrecto, porOtroCanal.Error.Codigo);
    }

    [Fact]
    public void Un_valor_de_enumerado_desconocido_no_rompe_la_lectura()
    {
        var e = new EscritorBinario();
        e.U8(200); // MotivoRechazo que no existe
        e.Cadena("del futuro");
        var r = Registro.Decodificar(new Trama(Canal.Control, TipoMensaje.Rechazo, 1, 1, e.ABytes()));
        Assert.True(r.Ok, r.Error.ToString());
        var rechazo = Assert.IsType<MsjRechazo>(r.Mensaje);
        Assert.Equal((MotivoRechazo)200, rechazo.Motivo);
        Assert.False(Enum.IsDefined(rechazo.Motivo));
    }

    [Fact]
    public void Una_expedicion_solo_se_puede_escribir_con_cuatro_ranuras()
    {
        var tres = new[] { RanuraExpedicion.Vacia, RanuraExpedicion.Vacia, RanuraExpedicion.Vacia };
        var m = new MsjExpedCrea(IdSesion.Primera, new IdJugador(1), "mision", "crypts", 1, tres, PoliticaExpedicion.Manual, false);
        var ex = Assert.Throws<ProtocoloException>(() => Registro.CodificarCarga(m));
        Assert.Equal(CodigoErrorProtocolo.ValorFueraDeRango, ex.Codigo);
    }
}

/// <summary>El formato exacto del cable, fijado byte a byte.</summary>
public class FormatoDelCablePruebas
{
    private static readonly RegistroDeMensajes Registro = RegistroDeMensajes.Predeterminado;

    [Fact]
    public void Trama_de_un_latido_byte_a_byte()
    {
        var bytes = Registro.CodificarTrama(new MsjLatido(0x0102030405060708, 0x1112131415161718), seq: 5);
        byte[] esperado =
        [
            0x19, 0x00, 0x00, 0x00, // len = 9 de cabecera + 16 de carga
            0x00, // canal 0
            0x06, 0x00, // tipo 0x0006 HEARTBEAT
            0x01, 0x00, // schemaVer 1
            0x05, 0x00, 0x00, 0x00, // seq 5
            0x08, 0x07, 0x06, 0x05, 0x04, 0x03, 0x02, 0x01, // TMs, little-endian
            0x18, 0x17, 0x16, 0x15, 0x14, 0x13, 0x12, 0x11, // EcoTMs
        ];
        Assert.Equal(esperado, bytes);
        Assert.Equal(CodecDeTramas.TamMinimoTrama + 16, bytes.Length);
    }

    [Fact]
    public void Las_cadenas_son_u16_de_longitud_mas_utf8_y_conservan_cjk_y_espacios_finales()
    {
        const string nombre = "烈阳之眸 "; // el mod real con espacio final significativo
        var carga = Registro.CodificarCarga(new MsjRechazo(MotivoRechazo.Paridad, nombre));
        var utf8 = Encoding.UTF8.GetBytes(nombre);
        Assert.Equal(13, utf8.Length);
        Assert.Equal((byte)MotivoRechazo.Paridad, carga[0]);
        Assert.Equal(13, BinaryPrimitives.ReadUInt16LittleEndian(carga.AsSpan(1)));
        Assert.Equal(utf8, carga[3..]);

        var r = Registro.Decodificar(new Trama(Canal.Control, TipoMensaje.Rechazo, 1, 1, carga));
        Assert.Equal(nombre, Assert.IsType<MsjRechazo>(r.Mensaje).Detalle);
    }

    [Fact]
    public void Enteros_identificadores_y_opcionales_en_el_cable()
    {
        var e = new EscritorBinario();
        e.Jugador(new IdJugador(0x0102));
        e.Sesion(new IdSesion(0x01020304));
        e.Heroe(new UidHeroe(-2));
        e.Lease(IdLease.Componer(new Termino(3), 7));
        e.SesionOpc(null);
        e.HeroeOpc(new UidHeroe(8));
        e.Bool(true);
        e.F32(1.0f);
        e.Tripleta(new TripletaAzar(1, 2, 3));
        e.Bloque([0xAA, 0xBB]);
        e.ListaCadenas(["a", ""]);
        byte[] esperado =
        [
            0x02, 0x01, // IdJugador u16
            0x04, 0x03, 0x02, 0x01, // IdSesion u32
            0xFE, 0xFF, 0xFF, 0xFF, // UidHeroe i32 = -2
            0x07, 0x00, 0x00, 0x00, 0x03, 0x00, 0x00, 0x00, // IdLease u64 = (3 << 32) | 7
            0x00, // opcional ausente
            0x01, 0x08, 0x00, 0x00, 0x00, // opcional presente + i32
            0x01, // bool
            0x00, 0x00, 0x80, 0x3F, // f32 1.0
            0x01, 0x00, 0x00, 0x00, 0x02, 0x00, 0x00, 0x00, 0x03, 0x00, 0x00, 0x00, // tripleta
            0x02, 0x00, 0x00, 0x00, 0xAA, 0xBB, // bloque: u32 len + bytes
            0x02, 0x00, 0x01, 0x00, 0x61, 0x00, 0x00, // lista de 2 cadenas: "a" y ""
        ];
        Assert.Equal(esperado, e.ABytes());

        var l = new LectorBinario(e.ABytes());
        Assert.Equal(new IdJugador(0x0102), l.Jugador());
        Assert.Equal(new IdSesion(0x01020304), l.Sesion());
        Assert.Equal(new UidHeroe(-2), l.Heroe());
        Assert.Equal(new IdLease(0x0000000300000007), l.Lease());
        Assert.Null(l.SesionOpc());
        Assert.Equal(new UidHeroe(8), l.HeroeOpc());
        Assert.True(l.Bool());
        Assert.Equal(1.0f, l.F32());
        Assert.Equal(new TripletaAzar(1, 2, 3), l.Tripleta());
        Assert.Equal(new byte[] { 0xAA, 0xBB }, l.Bloque());
        Assert.Equal(new[] { "a", "" }, l.ListaCadenas());
        l.ExigirFin();
    }

    [Fact]
    public void El_conjunto_de_azar_va_por_nombre_con_esquema_y_en_forma_canonica()
    {
        // [E2] Sustituye a la tripleta en IJuego: nombre -> estado, con version de esquema. Se ordena solo.
        var c = ConjuntoDeAzar.De(("rules", 0x01020304), ("battle", 7), ("anonimo", 2));
        Assert.Equal(ConjuntoDeAzar.EsquemaActual, c.Esquema);
        Assert.Equal(new[] { "anonimo", "battle", "rules" }, c.Generadores.Select(g => g.Nombre));
        Assert.Equal(0x01020304u, c["rules"]);
        Assert.Null(c["presentacion"]);
        Assert.Equal("v1{anonimo=2 battle=7 rules=16909060}", c.ToString());
        Assert.Equal(c, ConjuntoDeAzar.De(("anonimo", 2), ("battle", 7), ("rules", 0x01020304)));
        Assert.Equal(c.GetHashCode(), ConjuntoDeAzar.De(("battle", 7), ("anonimo", 2), ("rules", 0x01020304)).GetHashCode());
        Assert.NotEqual(c, ConjuntoDeAzar.De(("anonimo", 2), ("rules", 0x01020304)));
        Assert.NotEqual(c, new ConjuntoDeAzar(2, c.Generadores));
        Assert.True(ConjuntoDeAzar.Vacio.EsVacio);

        var e = new EscritorBinario();
        e.Azar(c);
        byte[] esperado =
        [
            0x01, 0x03, // esquema, numero de generadores
            0x07, 0x00, 0x61, 0x6E, 0x6F, 0x6E, 0x69, 0x6D, 0x6F, 0x02, 0x00, 0x00, 0x00, // "anonimo" = 2
            0x06, 0x00, 0x62, 0x61, 0x74, 0x74, 0x6C, 0x65, 0x07, 0x00, 0x00, 0x00, // "battle" = 7
            0x05, 0x00, 0x72, 0x75, 0x6C, 0x65, 0x73, 0x04, 0x03, 0x02, 0x01, // "rules"
        ];
        Assert.Equal(esperado, e.ABytes());
        var l = new LectorBinario(e.ABytes());
        Assert.Equal(c, l.Azar());
        l.ExigirFin();

        var vacio = new EscritorBinario();
        vacio.Azar(ConjuntoDeAzar.Vacio);
        Assert.Equal(new byte[] { 0x01, 0x00 }, vacio.ABytes());
        Assert.True(new LectorBinario(vacio.ABytes()).Azar().EsVacio);

        // Un esquema mas nuevo se LEE (quien lo usa decide); lo que no esta en forma canonica, no.
        Assert.Equal(9, new LectorBinario(new byte[] { 0x09, 0x00 }).Azar().Esquema);
        byte[][] hostiles =
        [
            [0x01, 0x02, 0x01, 0x00, 0x62, 0, 0, 0, 0, 0x01, 0x00, 0x61, 0, 0, 0, 0], // "b" antes que "a"
            [0x01, 0x02, 0x01, 0x00, 0x61, 0, 0, 0, 0, 0x01, 0x00, 0x61, 0, 0, 0, 0], // "a" repetido
            [0x01, 0x01, 0x01, 0x00, 0x41, 0, 0, 0, 0], // "A": mayuscula
            [0x01, 0x01, 0x00, 0x00, 0, 0, 0, 0], // nombre vacio
            [0x01, 0x11], // 17 generadores
            [0x01, 0x01, 0x01, 0x00, 0x61, 0, 0], // cortado
        ];
        foreach (var bytes in hostiles) Assert.Throws<ProtocoloException>(() => new LectorBinario(bytes).Azar());
        Assert.Throws<ArgumentException>(() => ConjuntoDeAzar.De(("Rules", 1)));
        Assert.Throws<ArgumentException>(() => ConjuntoDeAzar.De(("rules", 1), ("rules", 2)));
        Assert.Throws<ArgumentException>(() => ConjuntoDeAzar.De(("un nombre con espacios", 1)));
    }

    [Fact]
    public void El_guid_de_la_partida_va_en_orden_de_red_y_la_huella_cruda()
    {
        var guid = Guid.Parse("00112233-4455-6677-8899-aabbccddeeff");
        var huella = Huella256.DeBytes(Enumerable.Range(0, 32).Select(i => (byte)i).ToArray());
        var e = new EscritorBinario();
        e.Coven(new IdCoven(guid));
        e.Blob(new IdBlob(huella));
        var bytes = e.ABytes();
        Assert.Equal(Convert.FromHexString("00112233445566778899aabbccddeeff"), bytes[..16]);
        Assert.Equal(Enumerable.Range(0, 32).Select(i => (byte)i).ToArray(), bytes[16..]);

        var l = new LectorBinario(bytes);
        Assert.Equal(guid, l.Coven().Valor);
        Assert.Equal(huella, l.Blob().Sha256);
    }
}

/// <summary>Limites: nunca se confia en una longitud que viene de la red.</summary>
public class LimitesPruebas
{
    private static readonly RegistroDeMensajes Registro = RegistroDeMensajes.Predeterminado;

    private static byte[] Cabecera(uint len, byte canal = 0, ushort tipo = 0x0006, ushort version = 1, uint seq = 1)
    {
        var b = new byte[13];
        BinaryPrimitives.WriteUInt32LittleEndian(b, len);
        b[4] = canal;
        BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(5), tipo);
        BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(7), version);
        BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(9), seq);
        return b;
    }

    [Fact]
    public void Una_trama_gigante_se_rechaza_con_solo_cuatro_bytes()
    {
        var soloLongitud = new byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(soloLongitud, uint.MaxValue);
        var estado = CodecDeTramas.IntentarLeer(soloLongitud, null, out _, out var consumidos, out var error);
        Assert.Equal(EstadoLectura.Error, estado);
        Assert.Equal(CodigoErrorProtocolo.TramaDemasiadoGrande, error.Codigo);
        Assert.Equal(0, consumidos);

        var justoPasada = new byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(justoPasada, (uint)LimitesProtocolo.PorDefecto.MaxLongitudTrama + 1);
        Assert.Equal(EstadoLectura.Error, CodecDeTramas.IntentarLeer(justoPasada, null, out _, out _, out error));
        Assert.Equal(CodigoErrorProtocolo.TramaDemasiadoGrande, error.Codigo);

        var enElLimite = new byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(enElLimite, (uint)LimitesProtocolo.PorDefecto.MaxLongitudTrama);
        Assert.Equal(EstadoLectura.FaltanDatos, CodecDeTramas.IntentarLeer(enElLimite, null, out _, out _, out _));
    }

    [Fact]
    public void El_desentramador_no_reserva_memoria_por_una_longitud_inventada()
    {
        var d = new Desentramador();
        var antes = GC.GetAllocatedBytesForCurrentThread();
        Assert.True(d.Agregar(Cabecera(0x7FFFFFF0)));
        Assert.Equal(EstadoLectura.Error, d.Siguiente(out _, out var error));
        var reservado = GC.GetAllocatedBytesForCurrentThread() - antes;
        Assert.Equal(CodigoErrorProtocolo.TramaDemasiadoGrande, error.Codigo);
        Assert.True(reservado < 64 * 1024, $"Se reservaron {reservado} bytes para rechazar una trama de 2 GB.");

        // Roto para siempre: la conexion se cierra.
        Assert.True(d.Roto);
        Assert.False(d.Agregar(Cabecera(9)));
        Assert.Equal(EstadoLectura.Error, d.Siguiente(out _, out _));
    }

    [Theory]
    [InlineData(0u)]
    [InlineData(8u)]
    public void Una_trama_mas_corta_que_la_cabecera_es_un_error(uint len)
    {
        var estado = CodecDeTramas.IntentarLeer(Cabecera(len), null, out _, out _, out var error);
        Assert.Equal(EstadoLectura.Error, estado);
        Assert.Equal(CodigoErrorProtocolo.TramaDemasiadoCorta, error.Codigo);
    }

    [Fact]
    public void Canal_tipo_y_version_invalidos_se_detectan_en_la_cabecera()
    {
        Assert.Equal(EstadoLectura.Error, CodecDeTramas.IntentarLeer(Cabecera(9, canal: 3), null, out _, out _, out var error));
        Assert.Equal(CodigoErrorProtocolo.CanalInvalido, error.Codigo);
        Assert.Equal(EstadoLectura.Error, CodecDeTramas.IntentarLeer(Cabecera(9, tipo: 0), null, out _, out _, out error));
        Assert.Equal(CodigoErrorProtocolo.TipoInvalido, error.Codigo);
        Assert.Equal(EstadoLectura.Error, CodecDeTramas.IntentarLeer(Cabecera(9, version: 0), null, out _, out _, out error));
        Assert.Equal(CodigoErrorProtocolo.VersionInvalida, error.Codigo);

        // Y se detectan aunque la carga anunciada (1000 bytes) todavia no haya llegado.
        Assert.Equal(EstadoLectura.Error, CodecDeTramas.IntentarLeer(Cabecera(1009, canal: 9), null, out _, out _, out error));
        Assert.Equal(CodigoErrorProtocolo.CanalInvalido, error.Codigo);
    }

    [Fact]
    public void Un_tipo_desconocido_no_lanza_y_no_es_fatal_para_el_flujo()
    {
        // Trama bien formada de un tipo que nadie conoce (0x7F01), seguida de un latido valido.
        var desconocida = CodecDeTramas.Codificar(new Trama(Canal.Control, (TipoMensaje)0x7F01, 3, 1, new byte[] { 1, 2, 3 }));
        var latido = Registro.CodificarTrama(new MsjLatido(9, 0), 2);
        var d = new Desentramador();
        d.Agregar(desconocida);
        d.Agregar(latido);

        Assert.Equal(EstadoLectura.Completa, d.Siguiente(out var t1, out _));
        var r1 = Registro.Decodificar(t1);
        Assert.False(r1.Ok);
        Assert.Equal(CodigoErrorProtocolo.TipoDesconocido, r1.Error.Codigo);

        Assert.Equal(EstadoLectura.Completa, d.Siguiente(out var t2, out _));
        Assert.IsType<MsjLatido>(Registro.Decodificar(t2).Mensaje);
        Assert.False(d.Roto);
    }

    [Fact]
    public void Una_cadena_cortada_da_DatosInsuficientes()
    {
        // REJECT: motivo + cadena que dice medir 100 bytes y trae 3.
        byte[] carga = [0x02, 100, 0, (byte)'a', (byte)'b', (byte)'c'];
        var r = Registro.Decodificar(new Trama(Canal.Control, TipoMensaje.Rechazo, 1, 1, carga));
        Assert.Equal(CodigoErrorProtocolo.DatosInsuficientes, r.Error.Codigo);

        var l = new LectorBinario(new byte[] { 0xFF });
        Assert.Equal(CodigoErrorProtocolo.DatosInsuficientes, Assert.Throws<ProtocoloException>(() => l.Cadena()).Codigo);
    }

    [Fact]
    public void Cadenas_listas_y_bloques_respetan_sus_limites_al_leer()
    {
        var limites = new LimitesProtocolo { MaxBytesCadena = 4, MaxElementosLista = 2, MaxBytesBloque = 3 };

        var cadena = new EscritorBinario();
        cadena.Cadena("12345");
        var ex = Assert.Throws<ProtocoloException>(() => new LectorBinario(cadena.ABytes(), limites).Cadena());
        Assert.Equal(CodigoErrorProtocolo.CadenaDemasiadoLarga, ex.Codigo);

        var lista = new EscritorBinario();
        lista.ListaCadenas(["a", "b", "c"]);
        ex = Assert.Throws<ProtocoloException>(() => new LectorBinario(lista.ABytes(), limites).ListaCadenas());
        Assert.Equal(CodigoErrorProtocolo.ListaDemasiadoLarga, ex.Codigo);

        var bloque = new EscritorBinario();
        bloque.Bloque([1, 2, 3, 4]);
        ex = Assert.Throws<ProtocoloException>(() => new LectorBinario(bloque.ABytes(), limites).Bloque());
        Assert.Equal(CodigoErrorProtocolo.BloqueDemasiadoGrande, ex.Codigo);

        // Un bloque que dice medir 4 GB: se rechaza por limite, sin intentar reservar.
        var gigante = new LectorBinario(new byte[] { 0xFF, 0xFF, 0xFF, 0xFF, 1, 2 });
        Assert.Equal(CodigoErrorProtocolo.BloqueDemasiadoGrande, Assert.Throws<ProtocoloException>(() => gigante.Bloque()).Codigo);

        // Una lista que promete 8000 elementos con 2 bytes detras: se rechaza antes de reservar el vector.
        var prometedora = new LectorBinario(new byte[] { 0x40, 0x1F, 0, 0 });
        Assert.Equal(CodigoErrorProtocolo.DatosInsuficientes,
            Assert.Throws<ProtocoloException>(() => prometedora.Lista(static x => x.U32(), 4)).Codigo);
    }

    [Fact]
    public void Cadenas_listas_bloques_y_mensajes_respetan_sus_limites_al_escribir()
    {
        var limites = new LimitesProtocolo { MaxLongitudTrama = 64, MaxBytesCadena = 4, MaxElementosLista = 2, MaxBytesBloque = 3 };
        Assert.Equal(CodigoErrorProtocolo.CadenaDemasiadoLarga,
            Assert.Throws<ProtocoloException>(() => new EscritorBinario(limites).Cadena("12345")).Codigo);
        Assert.Equal(CodigoErrorProtocolo.ListaDemasiadoLarga,
            Assert.Throws<ProtocoloException>(() => new EscritorBinario(limites).ListaCadenas(["a", "b", "c"])).Codigo);
        Assert.Equal(CodigoErrorProtocolo.BloqueDemasiadoGrande,
            Assert.Throws<ProtocoloException>(() => new EscritorBinario(limites).Bloque([1, 2, 3, 4])).Codigo);
        Assert.Equal(CodigoErrorProtocolo.MensajeDemasiadoGrande, Assert.Throws<ProtocoloException>(() =>
        {
            var e = new EscritorBinario(limites);
            for (var i = 0; i < 100; i++) e.U64(1);
        }).Codigo);
        Assert.Equal(CodigoErrorProtocolo.CadenaInvalida,
            Assert.Throws<ProtocoloException>(() => new EscritorBinario().Cadena(null!)).Codigo);
        Assert.Equal(CodigoErrorProtocolo.CadenaInvalida,
            Assert.Throws<ProtocoloException>(() => new EscritorBinario().Cadena("sustituto suelto \uD800")).Codigo);

        // Una cadena de 70000 bytes no cabe en el u16 aunque el limite configurado sea enorme.
        var sinLimite = new LimitesProtocolo { MaxBytesCadena = int.MaxValue };
        Assert.Equal(CodigoErrorProtocolo.CadenaDemasiadoLarga,
            Assert.Throws<ProtocoloException>(() => new EscritorBinario(sinLimite).Cadena(new string('x', 70_000))).Codigo);
    }

    [Fact]
    public void Utf8_invalido_y_booleanos_raros_se_rechazan()
    {
        var utf8Malo = new LectorBinario(new byte[] { 2, 0, 0xC3, 0x28 });
        Assert.Equal(CodigoErrorProtocolo.CadenaInvalida, Assert.Throws<ProtocoloException>(() => utf8Malo.Cadena()).Codigo);

        var booleano = new LectorBinario(new byte[] { 2 });
        Assert.Equal(CodigoErrorProtocolo.ValorFueraDeRango, Assert.Throws<ProtocoloException>(() => booleano.Bool()).Codigo);
    }

    [Fact]
    public void Codificar_una_trama_invalida_o_demasiado_grande_lanza_ProtocoloException()
    {
        var limites = new LimitesProtocolo { MaxLongitudTrama = 32 };
        Assert.Equal(CodigoErrorProtocolo.TramaDemasiadoGrande, Assert.Throws<ProtocoloException>(() =>
            CodecDeTramas.Codificar(new Trama(Canal.Control, TipoMensaje.Latido, 1, 1, new byte[24]), limites)).Codigo);
        Assert.Equal(CodigoErrorProtocolo.TipoInvalido, Assert.Throws<ProtocoloException>(() =>
            CodecDeTramas.Codificar(new Trama(Canal.Control, 0, 1, 1, Array.Empty<byte>()))).Codigo);
        Assert.Equal(CodigoErrorProtocolo.VersionInvalida, Assert.Throws<ProtocoloException>(() =>
            CodecDeTramas.Codificar(new Trama(Canal.Control, TipoMensaje.Latido, 0, 1, Array.Empty<byte>()))).Codigo);
        Assert.Equal(CodigoErrorProtocolo.CanalInvalido, Assert.Throws<ProtocoloException>(() =>
            CodecDeTramas.Codificar(new Trama((Canal)7, TipoMensaje.Latido, 1, 1, Array.Empty<byte>()))).Codigo);

        // Un trozo de blob del tamano por defecto cabe de sobra en una trama.
        var trozo = new MsjBlobTrozo(IdBlob.De([1]), 0, new byte[ConstantesProtocolo.TamTrozoBlob]);
        Assert.True(Registro.CodificarTrama(trozo, 1).Length < LimitesProtocolo.PorDefecto.MaxLongitudTrama);
    }

    [Fact]
    public void El_desentramador_corta_a_quien_acumula_sin_consumir()
    {
        var limites = new LimitesProtocolo { MaxLongitudTrama = 100 };
        var d = new Desentramador(limites);
        var pedazo = new byte[50];
        var aceptados = 0;
        while (d.Agregar(pedazo)) aceptados++;
        Assert.InRange(aceptados, 1, 5);
        Assert.True(d.Roto);
    }
}

/// <summary>El troceado del flujo en tramas no depende de como lleguen los pedazos.</summary>
public class DesentramadorPruebas
{
    private static readonly RegistroDeMensajes Registro = RegistroDeMensajes.Predeterminado;

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(7)]
    [InlineData(13)]
    [InlineData(64)]
    [InlineData(4096)]
    public void Varias_tramas_seguidas_salen_igual_se_troceen_como_se_troceen(int tamPedazo)
    {
        var azar = new Random(1234 + tamPedazo);
        var clases = Registro.Clases.OrderBy(c => c.Name, StringComparer.Ordinal).ToArray();
        var originales = Enumerable.Range(0, 60).Select(i => Generador.Mensaje(clases[azar.Next(clases.Length)], azar)).ToArray();
        var flujo = new MemoryStream();
        for (var i = 0; i < originales.Length; i++) flujo.Write(Registro.CodificarTrama(originales[i], (uint)(i + 1)));
        var bytes = flujo.ToArray();

        var d = new Desentramador();
        var recibidos = new List<IMensaje>();
        for (var pos = 0; pos < bytes.Length; pos += tamPedazo)
        {
            Assert.True(d.Agregar(bytes.AsSpan(pos, Math.Min(tamPedazo, bytes.Length - pos))));
            while (true)
            {
                var estado = d.Siguiente(out var trama, out var error);
                Assert.NotEqual(EstadoLectura.Error, estado);
                if (estado != EstadoLectura.Completa) break;
                Assert.Equal((uint)(recibidos.Count + 1), trama.Seq);
                var r = Registro.Decodificar(trama);
                Assert.True(r.Ok, r.Error.ToString() + error);
                recibidos.Add(r.Mensaje!);
            }
        }

        Assert.Equal(originales.Length, recibidos.Count);
        Assert.Equal(0, d.Pendientes);
        for (var i = 0; i < originales.Length; i++) Assert.Null(Igualdad.Diferencia(originales[i], recibidos[i]));
    }

    [Fact]
    public void La_carga_que_devuelve_es_una_copia_que_sobrevive_a_los_siguientes_bytes()
    {
        var d = new Desentramador();
        d.Agregar(Registro.CodificarTrama(new MsjRechazo(MotivoRechazo.Lleno, "primero"), 1));
        Assert.Equal(EstadoLectura.Completa, d.Siguiente(out var trama, out _));
        for (var i = 0; i < 50; i++)
        {
            d.Agregar(Registro.CodificarTrama(new MsjRechazo(MotivoRechazo.Lleno, new string('z', 500)), (uint)(i + 2)));
            Assert.Equal(EstadoLectura.Completa, d.Siguiente(out _, out _));
        }

        Assert.Equal("primero", Assert.IsType<MsjRechazo>(Registro.Decodificar(trama).Mensaje).Detalle);
    }
}

/// <summary>PROPIEDAD: ante bytes al azar o estropeados, nada lanza una excepcion no controlada.</summary>
public class BytesAlAzarPruebas
{
    private static readonly RegistroDeMensajes Registro = RegistroDeMensajes.Predeterminado;

    [Theory]
    [MemberData(nameof(TiposDelCatalogo.Todos), MemberType = typeof(TiposDelCatalogo))]
    public void Decodificar_una_carga_al_azar_nunca_lanza(Type clase)
    {
        var d = (DescriptorMensaje)clase.GetProperty("Descriptor", BindingFlags.Public | BindingFlags.Static)!.GetValue(null)!;
        var azar = new Random(Generador.Semilla("azar:" + clase.Name));
        var buenos = 0;
        for (var i = 0; i < 1500; i++)
        {
            var carga = Generador.Bytes(azar, azar.Next(0, i % 3 == 0 ? 24 : 300));
            if (i % 5 == 0) Array.Clear(carga); // todo ceros: listas vacias, opcionales ausentes
            var version = (ushort)(i % 7 == 0 ? azar.Next(1, 5) : d.Version);

            var r = Registro.Decodificar(new Trama(d.Canal, d.Tipo, version, 1, carga)); // si lanza, la prueba falla
            if (!r.Ok)
            {
                Assert.NotEqual(CodigoErrorProtocolo.Ninguno, r.Error.Codigo);
                continue;
            }

            // Lo que se da por bueno se puede volver a escribir y da lo mismo al releerlo.
            buenos++;
            var otraVez = Registro.Decodificar(new Trama(d.Canal, d.Tipo, d.Version, 1, Registro.CodificarCarga(r.Mensaje!)));
            Assert.True(otraVez.Ok, otraVez.Error.ToString());
            Assert.Null(Igualdad.Diferencia(r.Mensaje, otraVez.Mensaje));
        }

        Assert.InRange(buenos, 0, 1500);
    }

    [Theory]
    [MemberData(nameof(TiposDelCatalogo.Todos), MemberType = typeof(TiposDelCatalogo))]
    public void Una_trama_valida_con_bytes_estropeados_nunca_lanza(Type clase)
    {
        var azar = new Random(Generador.Semilla("estropeo:" + clase.Name));
        for (var i = 0; i < 300; i++)
        {
            var bytes = Registro.CodificarTrama(Generador.Mensaje(clase, azar), 1);
            var cambios = azar.Next(1, 4);
            for (var c = 0; c < cambios; c++)
            {
                var pos = azar.Next(bytes.Length);
                bytes[pos] = i % 2 == 0 ? (byte)azar.Next(256) : (byte)(bytes[pos] ^ (1 << azar.Next(8)));
            }

            Tragar(bytes);
        }
    }

    [Fact]
    public void Un_flujo_de_bytes_al_azar_nunca_lanza()
    {
        var azar = new Random(20261005);
        for (var ronda = 0; ronda < 400; ronda++)
        {
            var bytes = Generador.Bytes(azar, azar.Next(0, 600));
            if (ronda % 4 == 0 && bytes.Length >= 4)
            {
                // Longitud pequena y creible para que pase de la cabecera y llegue a los codecs.
                BinaryPrimitives.WriteUInt32LittleEndian(bytes, (uint)azar.Next(9, 80));
                if (bytes.Length >= 9)
                {
                    bytes[4] = (byte)azar.Next(3);
                    var tipos = Enum.GetValues<TipoMensaje>();
                    BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(5), (ushort)tipos[azar.Next(tipos.Length)]);
                    BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(7), 1);
                }
            }

            Tragar(bytes, azar.Next(1, 40));
        }
    }

    /// <summary>Pasa los bytes por el desentramador y por los codecs como haria un transporte. Si algo lanza, la
    /// prueba que llama falla; los errores controlados se aceptan.</summary>
    private static void Tragar(byte[] bytes, int tamPedazo = int.MaxValue)
    {
        var d = new Desentramador();
        for (var pos = 0; pos < bytes.Length; pos += Math.Min(tamPedazo, bytes.Length))
        {
            if (!d.Agregar(bytes.AsSpan(pos, Math.Min(tamPedazo, bytes.Length - pos)))) return;
            while (true)
            {
                var estado = d.Siguiente(out var trama, out var error);
                if (estado == EstadoLectura.FaltanDatos) break;
                if (estado == EstadoLectura.Error)
                {
                    Assert.NotEqual(CodigoErrorProtocolo.Ninguno, error.Codigo);
                    Assert.True(d.Roto);
                    return;
                }

                var r = Registro.Decodificar(trama);
                Assert.True(r.Ok || r.Error.Hay);
            }
        }
    }
}
