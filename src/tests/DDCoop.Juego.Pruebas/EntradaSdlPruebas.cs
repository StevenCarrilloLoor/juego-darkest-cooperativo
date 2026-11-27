using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Xunit;

namespace DDCoop.Juego.Pruebas;

/// <summary>
/// Los eventos de SDL que construye C# (EntradaSdl/EmisorSdl) deben ser IGUALES byte a byte a los que construye el
/// codigo real de sdl_remoto.py. Los vectores de oro los genera `vectores_sdl.py` ejecutando Python, y aqui se
/// reproduce cada caso con C# y se compara.
/// </summary>
public class EntradaSdlPruebas
{
    private static EmisorSdl Fresco(out CanalDePrueba canal)
    {
        canal = new CanalDePrueba();
        return new EmisorSdl(canal, ventana: 1, reloj: () => 0u, pausaMs: 0);   // reloj constante, sin pausas
    }

    private static void Reproducir(string nombre, EmisorSdl e)
    {
        switch (nombre)
        {
            case "foco": e.Foco(); break;
            case "mover_dos_veces": e.Mover(100, 50); e.Mover(100, 50); break;
            case "boton_izq": e.Boton(true, 640, 630, 1); e.Boton(false, 640, 630, 1); break;
            case "boton_der": e.Boton(true, 10, 20, 3); e.Boton(false, 10, 20, 3); break;
            case "rueda": e.Rueda(-3); e.Rueda(5); break;
            case "texto_eventos": foreach (char c in "Lñ2") e.TextoEvento(c); break;
            case "escribir_La2": e.Texto("La2"); break;
            case "clic_640_630": e.Clic(640, 630); break;
            case "arrastrar": e.Arrastrar(725, 152, 1140, 290); break;
            default:
                Assert.StartsWith("tecla_", nombre);
                string tecla = nombre["tecla_".Length..];
                e.Tecla(tecla, true);
                e.Tecla(tecla, false);
                break;
        }
    }

    [Fact]
    public void LosEventosCoincidenByteAByteConSdlRemoto()
    {
        Dictionary<string, List<string>> oro = GenerarOro();
        Assert.True(oro.Count >= 80, $"esperaba toda la bateria de vectores, llegaron {oro.Count}");

        foreach (var (nombre, vectores) in oro)
        {
            var e = Fresco(out CanalDePrueba canal);
            Reproducir(nombre, e);
            Assert.True(vectores.Count == canal.Eventos.Count,
                $"{nombre}: Python dio {vectores.Count} eventos y C# {canal.Eventos.Count}");
            for (int i = 0; i < vectores.Count; i++)
            {
                Assert.Equal(56, canal.Eventos[i].Length);
                Assert.Equal(vectores[i], Convert.ToHexString(canal.Eventos[i]).ToLowerInvariant());
            }
        }
    }

    [Fact]
    public void LaTablaDeTeclasEsLaDeSdlRemoto()
    {
        // Comprobaciones puntuales de la tabla (el resto lo cubre la bateria de vectores).
        Assert.Equal((41, 27L), EntradaSdl.Teclas["esc"]);
        Assert.Equal((4, (long)'a'), EntradaSdl.Teclas["a"]);
        Assert.Equal((39, (long)'0'), EntradaSdl.Teclas["0"]);
        Assert.Equal((58, 0x40000039 + 1), EntradaSdl.Teclas["f1"]);
        Assert.Equal((69, 0x40000039 + 12), EntradaSdl.Teclas["f12"]);
        Assert.Equal((82, 0x40000052L), EntradaSdl.Teclas["up"]);
    }

    private static Dictionary<string, List<string>> GenerarOro()
    {
        var psi = new ProcessStartInfo("python", "\"" + Rutas.VectoresScript + "\"")
        {
            RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false,
            StandardOutputEncoding = Encoding.UTF8, WorkingDirectory = Path.GetDirectoryName(Rutas.VectoresScript)!
        };
        psi.Environment["DD_LAB"] = Rutas.Lab;
        using var p = Process.Start(psi) ?? throw new InvalidOperationException("no pude lanzar python");
        string salida = p.StandardOutput.ReadToEnd();
        string error = p.StandardError.ReadToEnd();
        p.WaitForExit(30000);
        Assert.True(p.ExitCode == 0, "vectores_sdl.py fallo: " + error);
        return JsonSerializer.Deserialize<Dictionary<string, List<string>>>(salida)
            ?? throw new InvalidOperationException("JSON de vectores vacio");
    }
}
