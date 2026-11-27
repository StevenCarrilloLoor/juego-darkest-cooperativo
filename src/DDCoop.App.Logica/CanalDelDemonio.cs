using System.Diagnostics;
using System.Text;

namespace DDCoop.App.Logica;

/// <summary>
/// Por donde habla la App con SU demonio: le escribe ordenes de una linea y recibe sus lineas <c>EVT</c>
/// (salida) y sus avisos (salida de errores). La implementacion real es <see cref="ProcesoDelDemonio"/>; las pruebas
/// de la ventana usan un canal de pega que no lanza nada.
/// </summary>
public interface ICanalDelDemonio : IDisposable
{
    /// <summary>Una linea de la salida (normalmente <c>EVT ...</c>). Llega en un hilo del sistema, en orden.</summary>
    event Action<string>? AlRecibirLinea;

    /// <summary>Una linea de la salida de errores (avisos y errores del registro del demonio, fallos al arrancar).</summary>
    event Action<string>? AlRecibirError;

    /// <summary>El demonio ha terminado (codigo de salida, o null si no se sabe). Llega DESPUES de su ultima linea.</summary>
    event Action<int?>? AlTerminar;

    bool Vivo { get; }

    int? Pid { get; }

    /// <summary>Lo que se lanzo, para el diagnostico.</summary>
    string Descripcion { get; }

    void Arrancar();

    /// <summary>Escribe una orden; false si el demonio ya no la puede leer.</summary>
    bool Escribir(string orden);

    /// <summary>Pide al demonio que termine (orden <c>salir</c> y cierre de su entrada) y espera hasta
    /// <paramref name="plazo"/>. NUNCA mata el proceso: si no termina, devuelve false y lo deja (regla 4).</summary>
    Task<bool> TerminarAsync(TimeSpan plazo);
}

/// <summary>
/// El demonio como PROCESO HIJO: <c>DDCoop.Demonio.exe anfitrion|unirse ...</c> con la entrada y las salidas
/// redirigidas en UTF-8 sin marca. Si la App muere, la entrada del demonio se cierra y el demonio termina solo y
/// ordenadamente (el fin de la entrada es «salir»): no hace falta matar nada nunca.
/// </summary>
public sealed class ProcesoDelDemonio : ICanalDelDemonio
{
    private readonly object _candado = new();
    private readonly ProcessStartInfo _info;
    private Process? _proceso;
    private bool _entradaCerrada;

    public ProcesoDelDemonio(string ejecutable, IEnumerable<string> argumentos)
    {
        Ejecutable = ejecutable;
        Argumentos = argumentos.ToArray();
        var sinMarca = new UTF8Encoding(false);
        _info = new ProcessStartInfo(ejecutable)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = sinMarca,
            StandardOutputEncoding = sinMarca,
            StandardErrorEncoding = sinMarca,
            WorkingDirectory = Path.GetDirectoryName(Path.GetFullPath(ejecutable)) ?? "",
        };
        foreach (var a in Argumentos) _info.ArgumentList.Add(a);
    }

    public string Ejecutable { get; }
    public IReadOnlyList<string> Argumentos { get; }

    public event Action<string>? AlRecibirLinea;
    public event Action<string>? AlRecibirError;
    public event Action<int?>? AlTerminar;

    public bool Vivo
    {
        get
        {
            lock (_candado)
            {
                try
                {
                    return _proceso is { HasExited: false };
                }
                catch (InvalidOperationException)
                {
                    return false;
                }
            }
        }
    }

    public int? Pid { get; private set; }

    public string Descripcion => $"{Ejecutable} {string.Join(' ', Argumentos.Select(a => a.Contains(' ') ? "\"" + a + "\"" : a))}";

    public void Arrancar()
    {
        lock (_candado)
        {
            if (_proceso is not null) throw new InvalidOperationException("Este canal ya se arranco una vez.");
            if (!File.Exists(Ejecutable)) throw new FileNotFoundException("No esta el ejecutable del demonio: " + Ejecutable, Ejecutable);
            var p = new Process { StartInfo = _info, EnableRaisingEvents = false };
            p.OutputDataReceived += (_, e) =>
            {
                if (e.Data is not null) AlRecibirLinea?.Invoke(e.Data);
            };
            p.ErrorDataReceived += (_, e) =>
            {
                if (e.Data is not null) AlRecibirError?.Invoke(e.Data);
            };
            if (!p.Start()) throw new InvalidOperationException("No se pudo arrancar el demonio.");
            _proceso = p;
            Pid = p.Id;
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            // WaitForExitAsync espera tambien a que se hayan leido las salidas redirigidas: AlTerminar llega despues
            // de la ultima linea.
            _ = Task.Run(async () =>
            {
                int? codigo = null;
                try
                {
                    await p.WaitForExitAsync().ConfigureAwait(false);
                    codigo = p.ExitCode;
                }
                catch (InvalidOperationException)
                {
                }

                AlTerminar?.Invoke(codigo);
            });
        }
    }

    public bool Escribir(string orden)
    {
        lock (_candado)
        {
            if (_proceso is null || _entradaCerrada) return false;
            try
            {
                if (_proceso.HasExited) return false;
                _proceso.StandardInput.WriteLine(orden);
                _proceso.StandardInput.Flush();
                return true;
            }
            catch (Exception ex) when (ex is IOException or InvalidOperationException or ObjectDisposedException)
            {
                return false;
            }
        }
    }

    public async Task<bool> TerminarAsync(TimeSpan plazo)
    {
        Process? p;
        lock (_candado)
        {
            p = _proceso;
            if (p is null) return true;
            if (!_entradaCerrada)
            {
                try
                {
                    if (!p.HasExited)
                    {
                        p.StandardInput.WriteLine("salir");
                        p.StandardInput.Flush();
                    }

                    p.StandardInput.Close();
                }
                catch (Exception ex) when (ex is IOException or InvalidOperationException or ObjectDisposedException)
                {
                }

                _entradaCerrada = true;
            }
        }

        using var limite = new CancellationTokenSource(plazo);
        try
        {
            await p.WaitForExitAsync(limite.Token).ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false; // se deja vivo: nunca se mata un proceso
        }
        catch (InvalidOperationException)
        {
            return true;
        }
    }

    public void Dispose()
    {
        // Cerrar la entrada basta para que el demonio termine solo; no se espera aqui ni se mata nada.
        lock (_candado)
        {
            if (_proceso is null) return;
            if (!_entradaCerrada)
            {
                try
                {
                    _proceso.StandardInput.Close();
                }
                catch (Exception ex) when (ex is IOException or InvalidOperationException or ObjectDisposedException)
                {
                }

                _entradaCerrada = true;
            }
        }
    }
}
