using System.Diagnostics;
using System.Text;
using Xunit;

namespace DDCoop.Juego.Pruebas;

/// <summary>
/// Inyector y agente contra un proceso de PEGA (ping -n 120 127.0.0.1, lanzado y terminado por la prueba): los
/// mismos casos que `python dentro.py --autoprueba`. Llamadas de 0, 1 y 6 argumentos, resultado de 64 bits, C#
/// dentro del proceso con hostfxr, y el agente atendiendo por su tuberia (sin gancho, porque ping no importa
/// SDL_PollEvent).
/// </summary>
public class InyectorAgentePruebas
{
    [Fact]
    public void SaltadorDe74Bytes() => Assert.Equal(74, Inyector.Saltador.Length);

    [Fact]
    public void LlamadasYAgenteContraProcesoDePega()
    {
        Assert.True(File.Exists(Rutas.AgenteDll), "falta DDCoop.Agente.dll compilado en Release: " + Rutas.AgenteDll);

        var pega = Process.Start(new ProcessStartInfo("ping", "-n 120 127.0.0.1")
        { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true })
            ?? throw new InvalidOperationException("no pude lanzar ping");
        Thread.Sleep(500);
        string prueba = Path.Combine(Path.GetTempPath(), $"ddcoop-dentro-{pega.Id}.txt");
        try
        {
            using var iny = new Inyector((uint)pega.Id);

            // 0 argumentos: GetCurrentProcessId devuelve el pid del proceso de pega.
            ulong pid = iny.Llamar(iny.Exportada("kernel32.dll", "GetCurrentProcessId"));
            Assert.Equal((ulong)pega.Id, pid);

            // Resultado de 64 bits: GetModuleHandleW(NULL) = base del ejecutable (ping.exe).
            ulong baseExe = iny.Llamar(iny.Exportada("kernel32.dll", "GetModuleHandleW"), 0);
            Assert.Equal((ulong)iny.Modulo("ping.exe")!.Value.baseModulo, baseExe);

            // 6 argumentos (4 en registros, 2 en la pila): MultiByteToWideChar(CP_UTF8, 0, origen, -1, destino, 64).
            nint origen = iny.Guardar(Encoding.UTF8.GetBytes("ñandú 4321\0"));
            nint destino = iny.Guardar(new byte[128]);
            ulong n = iny.Llamar(iny.Exportada("kernel32.dll", "MultiByteToWideChar"),
                65001, 0, (long)origen, 0xFFFFFFFFL, (long)destino, 64);
            byte[] bytesWide = LeerDeProceso(iny, destino, 128);
            string texto = Encoding.Unicode.GetString(bytesWide).Split('\0')[0];
            Assert.Equal("ñandú 4321", texto);
            Assert.Equal(11u, (uint)n);

            // C# dentro del proceso con hostfxr: el metodo Hola corre dos veces y escribe con el pid de ping.
            int r1 = iny.CargarNet(Rutas.AgenteDll, Inyector.TipoDeEntrada, "Hola", prueba);
            int r2 = iny.CargarNet(Rutas.AgenteDll, Inyector.TipoDeEntrada, "Hola", prueba);
            Assert.Equal(1234, r1);
            Assert.Equal(1234, r2);
            string escrito = File.Exists(prueba) ? File.ReadAllText(prueba) : "";
            Assert.Equal(2, Contar(escrito, $"pid {pega.Id} "));

            // Agente completo: arranca SIN gancho (ping no importa SDL_PollEvent -> 2), atiende ping/estado,
            // lee la cabecera MZ del ejecutable y rechaza memoria no legible.
            // [E2] Arranca con la configuracion del cooperativo (donde estan los generadores, foco fijo): la de
            // la tabla por compilacion. Aqui no hay juego: solo se ve que el agente la ha entendido.
            string tuberia = "ddcoop-prueba-" + pega.Id;
            int r = iny.CargarAgente(Rutas.AgenteDll, tuberia, prueba + ".log",
                Compilaciones.SinSteam25463639.ConfiguracionDelAgente(focoFijo: true));
            Assert.Equal(2, r);
            using (var agente = new ClienteAgente(tuberia))
            {
                Assert.Equal("pong " + pega.Id, agente.Ping());
                var estado = agente.Estado();
                Assert.Equal("0", estado["gancho"]);
                Assert.Equal("1", agente.Foco()["fijo"]);                // foco_fijo=1 al iniciar
                Assert.Equal("2AA4478", agente.Orden("azar rva anonimo 2AA4478").Split('=')[1]);   // se puede volver a situar
                byte[] mz = agente.Leer(iny.Modulo("ping.exe")!.Value.baseModulo, 2);
                Assert.Equal(new byte[] { 0x4D, 0x5A }, mz);            // "MZ"
                Assert.Throws<FalloNativo>(() => agente.Leer(0x10, 4)); // direccion no legible
            }
        }
        finally
        {
            try { if (!pega.HasExited) pega.Kill(); } catch { /* es nuestro proceso de pega */ }
            try { File.Delete(prueba); } catch { /* limpieza */ }
            try { File.Delete(prueba + ".log"); } catch { /* limpieza */ }
        }
    }

    private static byte[] LeerDeProceso(Inyector iny, nint direccion, int n)
    {
        // Lectura puntual de la memoria del proceso de pega: se usa el agente/API de lectura via una llamada a
        // RtlMoveMemory no hace falta; se lee con ReadProcessMemory a traves del propio inyector exponiendo Leer.
        return iny.LeerBytes(direccion, n);
    }

    private static int Contar(string texto, string sub)
    {
        int n = 0, i = 0;
        while ((i = texto.IndexOf(sub, i, StringComparison.Ordinal)) >= 0) { n++; i += sub.Length; }
        return n;
    }
}
