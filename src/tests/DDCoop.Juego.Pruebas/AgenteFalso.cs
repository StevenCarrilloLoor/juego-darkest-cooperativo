using System.IO.Pipes;
using System.Text;

namespace DDCoop.Juego.Pruebas;

/// <summary>
/// Un agente de PEGA: una tuberia con nombre que habla el protocolo de Canal.cs (ping, estado, sdl, secuencia,
/// bloquear, entrada, vistos, leer, escribir) para probar ClienteAgente y CanalPorAgente SIN el juego. Apunta lo
/// que recibe para que la prueba lo compruebe.
/// </summary>
internal sealed class AgenteFalso : IDisposable
{
    public string Nombre { get; } = "ddcoop-falso-" + Guid.NewGuid().ToString("N");
    public List<byte[]> Sdl { get; } = new();
    public List<(int EsperaMs, byte[] Evento)> Pasos { get; } = new();
    public bool Bloqueada { get; private set; }
    private readonly Queue<string> _vistos = new();
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _bucle;

    public AgenteFalso(IEnumerable<string>? vistos = null)
    {
        if (vistos != null) foreach (var v in vistos) _vistos.Enqueue(v);
        _bucle = Task.Run(Servir);
    }

    public void EncolarVisto(string v) { lock (_vistos) _vistos.Enqueue(v); }

    private void Servir()
    {
        try
        {
            using var tuberia = new NamedPipeServerStream(Nombre, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
                PipeOptions.None, 65536, 65536);
            tuberia.WaitForConnection();
            using var lector = new StreamReader(tuberia, new UTF8Encoding(false), false, 4096, leaveOpen: true);
            using var escritor = new StreamWriter(tuberia, new UTF8Encoding(false), 4096, leaveOpen: true) { NewLine = "\n" };
            string? linea;
            while (!_cts.IsCancellationRequested && (linea = lector.ReadLine()) != null)
            {
                string respuesta;
                try { respuesta = "ok " + Atender(linea.Trim()); }
                catch (Exception e) { respuesta = "error " + e.GetType().Name + ": " + e.Message; }
                escritor.WriteLine(respuesta);
                escritor.Flush();
            }
        }
        catch { /* al cerrar la tuberia */ }
    }

    private string Atender(string linea)
    {
        string[] p = linea.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        switch (p[0])
        {
            case "ping": return "pong 4321";
            case "estado": return "gancho=1 hilo=7 llamadas=100 trabajos=0 fallos=0 base=140000000";
            case "sdl":
                Sdl.Add(Convert.FromHexString(p[1]));
                return "1";
            case "secuencia":
                for (int k = 1; k < p.Length; k++)
                {
                    int c = p[k].IndexOf(':');
                    Pasos.Add((int.Parse(p[k][..c]), Convert.FromHexString(p[k][(c + 1)..])));
                }
                return "pendientes=" + (p.Length - 1);
            case "bloquear":
                Bloqueada = p[1] == "1";
                return "bloqueada=" + (Bloqueada ? 1 : 0);
            case "entrada":
                return $"bloqueada={(Bloqueada ? 1 : 0)} propios={Sdl.Count + Pasos.Count} del_jugador=0 anulados=0 pendientes=0";
            case "vistos":
                lock (_vistos)
                {
                    string s = string.Join(' ', _vistos);
                    _vistos.Clear();
                    return s;
                }
            case "leer":
            {
                int n = int.Parse(p[2]);
                byte[] b = new byte[n];
                if (n >= 2) { b[0] = 0x4D; b[1] = 0x5A; }   // "MZ"
                return Convert.ToHexString(b);
            }
            case "escribir":
                return Convert.FromHexString(p[2]).Length.ToString();
            default: throw new ArgumentException("orden desconocida: " + p[0]);
        }
    }

    public void Dispose()
    {
        _cts.Cancel();
        try { _bucle.Wait(1000); } catch { /* fin */ }
        _cts.Dispose();
    }
}
