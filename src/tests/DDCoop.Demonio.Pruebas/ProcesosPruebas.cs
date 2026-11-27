using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Text;
using System.Text.RegularExpressions;
using DDCoop.Blobs;
using DDCoop.Demonio;

namespace DDCoop.Demonio.Pruebas;

/// <summary>
/// El demonio con RED DE VERDAD: primero dos composiciones en este proceso (TransporteTcp, cada una con su bucle de
/// hilo y con el calculador de paridad real), y despues la prueba de punta a punta del paquete D1: DOS PROCESOS
/// <c>DDCoop.Demonio.exe</c> en 127.0.0.1 con puerto efimero que se saludan, comparan paridad y se pasan la
/// partida. Los demonios terminan SOLOS (orden «salir»); nunca se mata nada, y se comprueba que no queda ninguno.
/// La misma prueba, contra la instantanea del laboratorio y con salida para pegar: herramientas\e2e_d1\e2e_d1.ps1.
/// </summary>
public class ProcesosPruebas
{
    private static readonly TimeSpan Tope = TimeSpan.FromSeconds(30);

    /// <summary>Lee algo del demonio desde SU bucle (el estado solo se toca ahi).</summary>
    private static T EnSuBucle<T>(ComposicionDelDemonio demonio, Func<T> lectura) => demonio.Bucle.EncolarAsync(lectura).GetAwaiter().GetResult();

    private static async Task EsperarAsync(Func<bool> condicion, string que)
    {
        var limite = DateTime.UtcNow + Tope;
        while (!condicion())
        {
            Assert.True(DateTime.UtcNow < limite, "No ocurrio a tiempo: " + que);
            await Task.Delay(10);
        }
    }

    [Fact]
    public async Task Dos_demonios_con_TCP_real_y_paridad_real_se_pasan_la_partida()
    {
        var raiz = DatosDePruebas.CarpetaTemporal("demonio-tcp");
        var registro = new RegistroEnMemoria();
        ComposicionDelDemonio Crear(string nombre, ModoDeArranque modo, PuntoFinal? semilla) =>
            new(new ConfiguracionDemonio
            {
                Modo = modo,
                NombreJugador = nombre,
                Escucha = new PuntoFinal("127.0.0.1", 0), // puerto efimero: el sistema elige
                Semillas = semilla is { } s ? [s] : [],
                CarpetaDeDatos = Path.Combine(raiz, nombre, "datos"),
                Contenido = new OrigenContenido { CarpetaPerfil = Path.Combine(raiz, nombre, "profile_0") },
            }, registro: registro);

        using var ana = Crear("Ana", ModoDeArranque.Crear, null);
        Mesa.Sembrar(Path.Combine(raiz, "Ana", "profile_0"), "ruinas-3-salas");
        await ana.IniciarAsync();
        var escucha = ana.EscuchandoEn!.Value;
        Assert.Equal("127.0.0.1", escucha.Host);
        Assert.NotEqual(ConstantesProtocolo.PuertoPorDefecto, escucha.Puerto);

        using var beto = Crear("Beto", ModoDeArranque.Unirse, escucha);
        var instalado = new TaskCompletionSource<(PerfilVigente, bool, string)>(TaskCreationOptions.RunContinuationsAsynchronously);
        beto.Partida.AlInstalar += (p, ok, detalle) => instalado.TrySetResult((p, ok, detalle));
        await beto.IniciarAsync();
        await EsperarAsync(() => EnSuBucle(beto, () => beto.Sesion.Estado) == EstadoSesion.Seguidor, "Beto admitido");

        // Paridad REAL: los dos sin juego; Ana con partida, Beto sin ella todavia. No bloquea nada.
        var veredicto = await beto.Bucle.EncolarAsync(() => beto.Sesion.UltimoVeredicto!);
        Assert.True(veredicto.Ok);
        Assert.Equal(ana.Manifiesto!.HuellaTotal, veredicto.HuellaEsperada);
        Assert.Equal(beto.Manifiesto!.HuellaTotal, veredicto.HuellaObtenida);
        Assert.NotEqual(veredicto.HuellaEsperada, veredicto.HuellaObtenida);
        Assert.Equal(10, ana.Manifiesto.DlcEnPartida.Count);

        var publicado = await ana.PublicarPerfilAsync();
        Assert.True(publicado.Ok, publicado.Detalle);
        Assert.Same(instalado.Task, await Task.WhenAny(instalado.Task, Task.Delay(Tope)));
        var (perfil, ok, detalle) = await instalado.Task;
        Assert.True(ok, detalle);
        Assert.Equal(publicado.Perfil, perfil);
        Mesa.ExigirIdenticas(Path.Combine(raiz, "Ana", "profile_0"), Path.Combine(raiz, "Beto", "profile_0"));
        await EsperarAsync(() => EnSuBucle(ana, () => ana.Partida.Confirmaciones.Count) == 1, "confirmacion de Beto");
        Assert.True(EnSuBucle(ana, () => ana.Partida.Confirmaciones[Mesa.J2].Ok));

        // Sin trafico propio, solo el latido (1 Hz) mantiene el enlace mas alla del plazo de silencio (5 s), y mide el retardo.
        await Task.Delay(TimeSpan.FromSeconds(6.5));
        Assert.Equal(EstadoSesion.Seguidor, EnSuBucle(beto, () => beto.Sesion.Estado));
        Assert.True(EnSuBucle(ana, () => ana.Sesion.Presencia.De(Mesa.J2)!.Conectado));
        Assert.InRange(EnSuBucle(ana, () => ana.Sesion.Presencia.De(Mesa.J2)!.RttMs), 0, 2000);
        Assert.InRange(EnSuBucle(beto, () => beto.Sesion.Presencia.De(Mesa.J1)!.RttMs), 0, 2000);
        Assert.False(registro.Hay("JUGADOR_PERDIDO"));

        await beto.DetenerAsync(MotivoAdios.Voluntario);
        await EsperarAsync(() => !EnSuBucle(ana, () => ana.Sesion.Presencia.De(Mesa.J2)!.Conectado), "Ana ve irse a Beto");
        await ana.DetenerAsync();
        Assert.True(registro.Hay("ADIOS"));
        Assert.DoesNotContain(registro.Sucesos, s => s.Codigo == "TRABAJO_FALLIDO");
        Assert.DoesNotContain(registro.Sucesos, s => s.Nivel == NivelSuceso.Error);
    }

    // -----------------------------------------------------------------------------------------------------
    // Dos PROCESOS
    // -----------------------------------------------------------------------------------------------------

    /// <summary>Un demonio como proceso aparte, con su salida leida linea a linea. Nunca se le mata: se le pide salir.</summary>
    private sealed class ProcesoDemonio : IDisposable
    {
        private readonly Process _proceso;
        private readonly ConcurrentQueue<string> _lineas = new();
        private readonly StringBuilder _errores = new();

        public ProcesoDemonio(params string[] argumentos)
        {
            var exe = Path.Combine(AppContext.BaseDirectory, "DDCoop.Demonio.exe");
            Assert.True(File.Exists(exe), "No esta el ejecutable del demonio junto a las pruebas: " + exe);
            var info = new ProcessStartInfo(exe)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            };
            foreach (var a in argumentos) info.ArgumentList.Add(a);
            _proceso = Process.Start(info)!;
            _proceso.OutputDataReceived += (_, e) =>
            {
                if (e.Data is not null) _lineas.Enqueue(e.Data);
            };
            _proceso.ErrorDataReceived += (_, e) =>
            {
                if (e.Data is not null) lock (_errores) _errores.AppendLine(e.Data);
            };
            _proceso.BeginOutputReadLine();
            _proceso.BeginErrorReadLine();
        }

        public int Pid => _proceso.Id;
        public string[] Lineas => _lineas.ToArray();
        public bool Vivo => !_proceso.HasExited;

        public string Volcado
        {
            get
            {
                lock (_errores) return string.Join(Environment.NewLine, Lineas) + Environment.NewLine + "[errores] " + _errores;
            }
        }

        /// <summary>Espera una linea «EVT CODIGO ...» que case con el patron y devuelve la coincidencia.</summary>
        public async Task<Match> EsperarAsync(string patron)
        {
            var limite = DateTime.UtcNow + Tope;
            while (true)
            {
                foreach (var linea in Lineas)
                {
                    var m = Regex.Match(linea, patron);
                    if (m.Success) return m;
                }

                Assert.True(DateTime.UtcNow < limite && Vivo, $"No salio «{patron}».{Environment.NewLine}{Volcado}");
                await Task.Delay(20);
            }
        }

        public void Ordenar(string orden)
        {
            _proceso.StandardInput.WriteLine(orden);
            _proceso.StandardInput.Flush();
        }

        /// <summary>Le pide salir y espera a que termine SOLO. Devuelve su codigo de salida, o null si no termino.</summary>
        public async Task<int?> SalirAsync()
        {
            if (!_proceso.HasExited)
            {
                try
                {
                    Ordenar("salir");
                    _proceso.StandardInput.Close(); // el fin de la entrada tambien es salir
                }
                catch (Exception ex) when (ex is IOException or InvalidOperationException or ObjectDisposedException)
                {
                    // Ya se estaba yendo.
                }
            }

            using var plazo = new CancellationTokenSource(TimeSpan.FromSeconds(90)); // mas que su --vida-maxima
            try
            {
                await _proceso.WaitForExitAsync(plazo.Token);
            }
            catch (OperationCanceledException)
            {
                return null;
            }

            return _proceso.ExitCode;
        }

        public void Dispose() => _proceso.Dispose();
    }

    /// <summary>El registro de un demonio VIVO: el lo tiene abierto para escribir, asi que se abre compartido.</summary>
    private static string LeerMientrasSeEscribe(string ruta)
    {
        using var f = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var lector = new StreamReader(f, Encoding.UTF8);
        return lector.ReadToEnd();
    }

    private static int[] PuertosEnEscucha() =>
        IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Select(e => e.Port).Distinct().OrderBy(p => p).ToArray();

    [Fact]
    public async Task Punta_a_punta_dos_procesos_se_saludan_comparan_paridad_y_la_partida_llega_identica()
    {
        var raiz = DatosDePruebas.CarpetaTemporal("e2e-d1");
        var perfilAna = Path.Combine(raiz, "ana", "profile_0");
        var perfilBeto = Path.Combine(raiz, "beto", "profile_0");
        Mesa.Sembrar(perfilAna, "ruinas-3-salas");
        var original = Mesa.Leer(perfilAna);
        var puertosAntes = PuertosEnEscucha();

        // --vida-maxima es el seguro: si esta prueba muriera a medias, los demonios se apagarian solos al minuto.
        using var ana = new ProcesoDemonio("anfitrion", "--nombre", "Ana", "--datos", Path.Combine(raiz, "ana", "datos"),
            "--escucha", "127.0.0.1:0", "--perfil", perfilAna, "--publicar", "--vida-maxima", "60");
        int? codigoAna = null, codigoBeto = null;
        ProcesoDemonio? beto2 = null;
        try
        {
            var puerto = int.Parse((await ana.EsperarAsync("^EVT ESCUCHANDO en=127\\.0\\.0\\.1:(\\d+)$")).Groups[1].Value);
            Assert.NotEqual(ConstantesProtocolo.PuertoPorDefecto, puerto);
            Assert.DoesNotContain(puerto, puertosAntes);
            Assert.Contains(puerto, PuertosEnEscucha());
            var publicado = await ana.EsperarAsync("^EVT PERFIL_PUBLICADO version=1 blob=([0-9a-f]{64}) bytes=(\\d+) ficheros=17$");
            var blob = publicado.Groups[1].Value;

            beto2 = new ProcesoDemonio("unirse", "--nombre", "Beto", "--datos", Path.Combine(raiz, "beto", "datos"),
                "--semilla", "127.0.0.1:" + puerto, "--perfil", perfilBeto, "--vida-maxima", "60");
            Assert.NotEqual(ana.Pid, beto2.Pid);

            // 1) Se saludan.
            var admitido = await beto2.EsperarAsync("^EVT ADMITIDO yo=J2 guardian=J1 ");
            await ana.EsperarAsync("^EVT JUGADOR_ADMITIDO jugador=J2 nombre=\"Beto\"$");

            // 2) Comparan paridad: la esperada es la huella del manifiesto de Ana y la obtenida la del de Beto.
            var paridadAna = (await ana.EsperarAsync("^EVT INICIADO .*paridad=([0-9a-f]{64}) ")).Groups[1].Value;
            var paridadBeto = (await beto2.EsperarAsync("^EVT INICIADO .*paridad=([0-9a-f]{64}) ")).Groups[1].Value;
            var veredicto = await beto2.EsperarAsync("^EVT PARIDAD ok=si esperada=([0-9a-f]{64}) obtenida=([0-9a-f]{64}) diferencias=0 ");
            Assert.Equal((paridadAna, paridadBeto), (veredicto.Groups[1].Value, veredicto.Groups[2].Value));

            // 3) La partida llega: mismo SHA-256 en los dos procesos y, calculado aqui, tambien.
            var instalado = await beto2.EsperarAsync("^EVT PERFIL_INSTALADO version=1 blob=([0-9a-f]{64}) ");
            Assert.Equal(blob, instalado.Groups[1].Value);
            await ana.EsperarAsync($"^EVT PERFIL_CONFIRMADO jugador=J2 version=1 blob={blob} ");
            await ana.EsperarAsync($"^EVT BLOB_ENTREGADO a=J2 blob={blob}$");

            var empaquetador = new EmpaquetadorDePerfil(new RelojSistema(), RegistroNulo.Instancia);
            Assert.Equal(blob, IdBlob.De(empaquetador.Empaquetar(perfilAna).Blob).Sha256.AHex());
            Assert.Equal(blob, IdBlob.De(empaquetador.Empaquetar(perfilBeto).Blob).Sha256.AHex());
            Mesa.ExigirIdenticas(perfilAna, perfilBeto);
            Assert.Equal(original.Keys, Mesa.Leer(perfilAna).Keys); // y el origen no se ha tocado
            Assert.All(original, f => Assert.Equal(f.Value, File.ReadAllBytes(Path.Combine(perfilAna, f.Key))));

            // La consola contesta, y el registro de diagnostico esta donde dice.
            ana.Ordenar("estado");
            await ana.EsperarAsync("^EVT JUGADOR id=J2 conectado=si donde=SinJuego paridad=si ");
            Assert.Contains("PERFIL_CONFIRMADO", LeerMientrasSeEscribe(Path.Combine(raiz, "ana", "datos", "demonio.log")));
            Assert.Contains("PERFIL_INSTALADO", LeerMientrasSeEscribe(Path.Combine(raiz, "beto", "datos", "demonio.log")));

            // 4) Se van solos: primero Beto (Ana lo ve despedirse), luego Ana.
            codigoBeto = await beto2.SalirAsync();
            await ana.EsperarAsync("^EVT JUGADOR_PERDIDO jugador=J2 motivo=Adios$");
            codigoAna = await ana.SalirAsync();
            Assert.Contains("EVT FIN codigo=0", ana.Lineas);
            Assert.Contains("EVT FIN codigo=0", beto2.Lineas);
            Assert.DoesNotContain(puerto, PuertosEnEscucha()); // el puerto queda libre
        }
        finally
        {
            // Pase lo que pase: se les pide salir (nunca se les mata) y se comprueba que no queda ninguno vivo.
            if (beto2 is not null) codigoBeto ??= await beto2.SalirAsync();
            codigoAna ??= await ana.SalirAsync();
        }

        Assert.Equal((0, 0), (codigoAna, codigoBeto));
        Assert.False(ana.Vivo);
        Assert.False(beto2!.Vivo);
        beto2.Dispose();
    }
}
