using DDCoop.Blobs;

namespace DDCoop.Blobs.Pruebas;

/// <summary>El almacen en disco cumple <see cref="IAlmacenBlobs"/>: direccionado por SHA-256, idempotente, con
/// recepciones reanudables y cuarentena en vez de borrado.</summary>
public class AlmacenPruebas
{
    private sealed class Montaje
    {
        public BucleManual Bucle { get; } = new();
        public RegistroEnMemoria Registro { get; }
        public string Carpeta { get; } = Path.Combine(DatosDePruebas.CarpetaTemporal("almacen"), "blobs-del-demonio");
        public AlmacenBlobsEnDisco Almacen { get; private set; }

        public Montaje()
        {
            Registro = new RegistroEnMemoria(Bucle.Reloj);
            Almacen = Nuevo();
        }

        /// <summary>Otro almacen sobre la MISMA carpeta: lo que veria el demonio al reiniciarse.</summary>
        public AlmacenBlobsEnDisco Reiniciar() => Almacen = Nuevo();

        private AlmacenBlobsEnDisco Nuevo() => new(Carpeta, Bucle.Reloj, Registro);

        public string[] Cuarentena() =>
            Directory.Exists(Almacen.CarpetaCuarentena) ? Directory.GetFiles(Almacen.CarpetaCuarentena) : [];
    }

    private static byte[] Azar(int n, int semilla = 7)
    {
        var b = new byte[n];
        new Random(semilla).NextBytes(b);
        return b;
    }

    private static void EscribirTodos(IRecepcionBlob r, byte[] contenido, IEnumerable<int> indices)
    {
        foreach (var i in indices)
        {
            var desde = i * r.TamTrozo;
            var cuantos = Math.Min(r.TamTrozo, contenido.Length - desde);
            Assert.Equal(ResultadoBlob.Completo, r.EscribirTrozo(i, contenido.AsSpan(desde, cuantos)));
        }
    }

    [Fact]
    public void Guardar_es_idempotente_el_id_es_el_SHA256_y_lo_leido_es_lo_guardado()
    {
        var m = new Montaje();
        Assert.False(Directory.Exists(m.Carpeta)); // construir no toca el disco
        Assert.Empty(m.Almacen.Listar());
        var contenido = Azar(70_001);
        var id = new IdBlob(Huella256.Calcular(contenido));
        Assert.False(m.Almacen.Contiene(id));
        Assert.Null(m.Almacen.Leer(id));
        Assert.Null(m.Almacen.Describir(id));
        Assert.Equal(0, m.Almacen.LeerTrozo(id, 0, 1024, new byte[1024]));

        Assert.Equal(id, m.Almacen.Guardar(contenido, TipoBlob.PerfilCompleto, "perfil de\nprueba"));
        Assert.Equal(id, m.Almacen.Guardar(contenido, TipoBlob.Trazas, "otra etiqueta")); // ya estaba: no cambia nada
        Assert.True(m.Almacen.Contiene(id));
        Assert.Equal(contenido, m.Almacen.Leer(id));
        var d = m.Almacen.Describir(id)!;
        Assert.Equal((id, 70_001L, TipoBlob.PerfilCompleto, "perfil de prueba"), (d.Id, d.Tam, d.Tipo, d.Etiqueta));
        Assert.Equal(m.Bucle.Reloj.AhoraUtc.ToUnixTimeMilliseconds(), d.GuardadoUtcMs);

        var vacio = m.Almacen.Guardar([], TipoBlob.Trazas, "vacio");
        Assert.Equal(Huella256.Calcular([]), vacio.Sha256);
        Assert.Empty(m.Almacen.Leer(vacio)!);
        Assert.Equal(new[] { id, vacio }.OrderBy(x => x.Sha256), m.Almacen.Listar().Select(x => x.Id));
        Assert.Empty(Directory.GetFiles(m.Carpeta, "*.tmp-*", SearchOption.AllDirectories)); // no quedan temporales

        // Otro proceso sobre la misma carpeta ve lo mismo.
        var otro = m.Reiniciar();
        Assert.Equal(contenido, otro.Leer(id));
        Assert.Equal(2, otro.Listar().Count);
    }

    [Fact]
    public void LeerTrozo_trocea_el_blob_y_el_ultimo_trozo_puede_ser_menor()
    {
        var m = new Montaje();
        var contenido = Azar(10_000);
        var id = m.Almacen.Guardar(contenido, TipoBlob.PerfilCompleto, "");
        var almacen = m.Reiniciar(); // la primera vez que se trocea en un proceso se verifica entero
        var juntos = new MemoryStream();
        var bufer = new byte[1024];
        for (var i = 0; i < 10; i++)
        {
            var n = almacen.LeerTrozo(id, i, 1024, bufer);
            Assert.Equal(i < 9 ? 1024 : 10_000 - 9 * 1024, n);
            juntos.Write(bufer, 0, n);
        }

        Assert.Equal(contenido, juntos.ToArray());
        Assert.Equal(0, almacen.LeerTrozo(id, 10, 1024, bufer));
        Assert.Equal(0, almacen.LeerTrozo(id, -1, 1024, bufer));
        Assert.Equal(0, almacen.LeerTrozo(id, 0, 0, bufer));
        Assert.Throws<ArgumentException>(() => almacen.LeerTrozo(id, 0, 1024, new byte[10]));
    }

    [Fact]
    public void Un_blob_corrupto_en_disco_no_se_sirve_se_aparta_a_cuarentena_y_no_se_borra()
    {
        var m = new Montaje();
        var contenido = Azar(5000);
        var id = m.Almacen.Guardar(contenido, TipoBlob.PerfilCompleto, "");
        var ruta = m.Almacen.RutaBlob(id);
        var estropeado = (byte[])contenido.Clone();
        estropeado[1234] ^= 0x40;
        File.WriteAllBytes(ruta, estropeado);

        var almacen = m.Reiniciar();
        Assert.Throws<AlmacenBlobsException>(() => almacen.Leer(id));
        Assert.False(almacen.Contiene(id));
        Assert.Null(almacen.Leer(id));
        var apartado = Assert.Single(m.Cuarentena());
        Assert.Equal(estropeado, File.ReadAllBytes(apartado));
        Assert.True(m.Registro.Hay("BLOB_CORRUPTO"));

        // Tampoco se sirve a trozos, aunque sea lo primero que se le pide a un almacen recien abierto.
        File.WriteAllBytes(ruta, estropeado);
        Assert.Throws<AlmacenBlobsException>(() => m.Reiniciar().LeerTrozo(id, 0, 1024, new byte[1024]));
        Assert.Equal(2, m.Cuarentena().Length);

        // Y se puede volver a guardar el bueno.
        Assert.Equal(id, m.Almacen.Guardar(contenido, TipoBlob.PerfilCompleto, ""));
        Assert.Equal(contenido, m.Almacen.Leer(id));
    }

    [Fact]
    public void Una_recepcion_acepta_los_trozos_en_cualquier_orden_y_publica_al_verificar()
    {
        var m = new Montaje();
        var contenido = Azar(10_000);
        var id = new IdBlob(Huella256.Calcular(contenido));
        using var r = m.Almacen.AbrirRecepcion(id, contenido.Length, 1024, TipoBlob.PerfilCompleto, "recibido");
        Assert.Equal((10, 0, false), (r.NumTrozos, r.TrozosRecibidos, r.Completa));
        Assert.Equal(new[] { new RangoTrozos(0, 10) }, r.Faltan());
        Assert.Same(r, m.Almacen.AbrirRecepcion(id, contenido.Length, 1024, TipoBlob.PerfilCompleto, "recibido"));
        Assert.Throws<AlmacenBlobsException>(() => m.Almacen.AbrirRecepcion(id, contenido.Length, 512, TipoBlob.PerfilCompleto, ""));

        EscribirTodos(r, contenido, [9, 0, 4, 5]);
        Assert.Equal(new[] { new RangoTrozos(1, 3), new RangoTrozos(6, 3) }, r.Faltan());
        Assert.True(r.TieneTrozo(9));
        Assert.False(r.TieneTrozo(1));
        Assert.False(r.TieneTrozo(10));

        // Lo que no cuadra se rechaza sin estropear nada; un trozo repetido se acepta sin mas.
        Assert.Equal(ResultadoBlob.TamanoIncorrecto, r.EscribirTrozo(10, new byte[1024]));
        Assert.Equal(ResultadoBlob.TamanoIncorrecto, r.EscribirTrozo(-1, new byte[1024]));
        Assert.Equal(ResultadoBlob.TamanoIncorrecto, r.EscribirTrozo(1, new byte[1023]));
        Assert.Equal(ResultadoBlob.TamanoIncorrecto, r.EscribirTrozo(9, new byte[1024])); // el ultimo es mas corto
        Assert.Equal(ResultadoBlob.Completo, r.EscribirTrozo(0, new byte[1024])); // repetido: se ignora, no se pisa
        Assert.Equal(4, r.TrozosRecibidos);
        Assert.Equal(ResultadoBlob.TamanoIncorrecto, r.Finalizar()); // faltan trozos
        Assert.False(m.Almacen.Contiene(id));

        EscribirTodos(r, contenido, [1, 2, 3, 6, 7, 8]);
        Assert.True(r.Completa);
        Assert.Empty(r.Faltan());
        Assert.Equal(ResultadoBlob.Completo, r.Finalizar());
        Assert.Equal(ResultadoBlob.Completo, r.Finalizar()); // dos veces: lo mismo
        Assert.Equal(contenido, m.Almacen.Leer(id));
        Assert.Equal((TipoBlob.PerfilCompleto, "recibido"), (m.Almacen.Describir(id)!.Tipo, m.Almacen.Describir(id)!.Etiqueta));
        Assert.Empty(Directory.GetFiles(m.Almacen.CarpetaParciales));
        Assert.Empty(m.Cuarentena());

        // Abrir la recepcion de algo que ya esta: nace completa.
        using var otra = m.Almacen.AbrirRecepcion(id, contenido.Length, 2048, TipoBlob.PerfilCompleto, "");
        Assert.True(otra.Completa);
        Assert.Equal(ResultadoBlob.Completo, otra.Finalizar());
    }

    [Fact]
    public void Una_recepcion_a_medias_sobrevive_a_reiniciar_el_demonio()
    {
        var m = new Montaje();
        var contenido = Azar(50_000);
        var id = new IdBlob(Huella256.Calcular(contenido));
        var r1 = m.Almacen.AbrirRecepcion(id, contenido.Length, 4096, TipoBlob.PerfilCompleto, "a medias");
        EscribirTodos(r1, contenido, [0, 1, 2, 7, 12]);
        r1.Dispose(); // el demonio se apaga: los ficheros se cierran SIN perder lo recibido
        Assert.Equal(2, Directory.GetFiles(m.Almacen.CarpetaParciales).Length);

        var almacen = m.Reiniciar();
        Assert.False(almacen.Contiene(id));
        using var r2 = almacen.AbrirRecepcion(id, contenido.Length, 4096, TipoBlob.PerfilCompleto, "otra etiqueta da igual");
        Assert.Equal(5, r2.TrozosRecibidos);
        Assert.Equal(new[] { new RangoTrozos(3, 4), new RangoTrozos(8, 4) }, r2.Faltan());
        EscribirTodos(r2, contenido, [3, 4, 5, 6, 8, 9, 10, 11]);
        Assert.Equal(ResultadoBlob.Completo, r2.Finalizar());
        Assert.Equal(contenido, almacen.Leer(id));
    }

    [Fact]
    public void Una_recepcion_a_medias_con_otros_parametros_se_aparta_y_se_empieza_de_cero()
    {
        var m = new Montaje();
        var contenido = Azar(20_000);
        var id = new IdBlob(Huella256.Calcular(contenido));
        var r1 = m.Almacen.AbrirRecepcion(id, contenido.Length, 4096, TipoBlob.PerfilCompleto, "");
        EscribirTodos(r1, contenido, [0, 1]);
        r1.Dispose();

        using var r2 = m.Reiniciar().AbrirRecepcion(id, contenido.Length, 1000, TipoBlob.PerfilCompleto, ""); // otro tamano de trozo
        Assert.Equal(0, r2.TrozosRecibidos);
        Assert.Equal(20, r2.NumTrozos);
        Assert.Equal(2, m.Cuarentena().Length); // el .parte y el .estado viejos, apartados
        EscribirTodos(r2, contenido, Enumerable.Range(0, 20));
        Assert.Equal(ResultadoBlob.Completo, r2.Finalizar());
    }

    [Fact]
    public void Si_lo_recibido_no_casa_con_el_id_se_aparta_y_el_blob_no_se_publica()
    {
        var m = new Montaje();
        var contenido = Azar(8000);
        var id = new IdBlob(Huella256.Calcular(contenido));
        var falso = (byte[])contenido.Clone();
        falso[4000] ^= 1;
        var r = m.Almacen.AbrirRecepcion(id, falso.Length, 1024, TipoBlob.PerfilCompleto, "");
        EscribirTodos(r, falso, Enumerable.Range(0, 8));
        Assert.Equal(ResultadoBlob.HashIncorrecto, r.Finalizar());
        Assert.Equal(ResultadoBlob.HashIncorrecto, r.Finalizar());
        Assert.False(m.Almacen.Contiene(id));
        Assert.Empty(Directory.GetFiles(m.Almacen.CarpetaParciales));
        Assert.Equal(2, m.Cuarentena().Length);
        Assert.True(m.Registro.Hay("RECEPCION_HASH"));

        // Y ahora con los bytes buenos, desde cero.
        using var r2 = m.Almacen.AbrirRecepcion(id, contenido.Length, 1024, TipoBlob.PerfilCompleto, "");
        Assert.Equal(0, r2.TrozosRecibidos);
        EscribirTodos(r2, contenido, Enumerable.Range(0, 8));
        Assert.Equal(ResultadoBlob.Completo, r2.Finalizar());
    }

    [Fact]
    public void Un_blob_vacio_se_recibe_sin_trozos()
    {
        var m = new Montaje();
        var id = new IdBlob(Huella256.Calcular([]));
        using var r = m.Almacen.AbrirRecepcion(id, 0, 1024, TipoBlob.Trazas, "vacio");
        Assert.Equal((0, true), (r.NumTrozos, r.Completa));
        Assert.Equal(ResultadoBlob.Completo, r.Finalizar());
        Assert.Empty(m.Almacen.Leer(id)!);
        Assert.Throws<ArgumentOutOfRangeException>(() => m.Almacen.AbrirRecepcion(id, -1, 1024, TipoBlob.Trazas, ""));
        Assert.Throws<ArgumentOutOfRangeException>(() => m.Almacen.AbrirRecepcion(id, 10, 0, TipoBlob.Trazas, ""));
    }
}
