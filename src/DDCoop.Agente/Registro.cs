namespace DDCoop.Agente;

/// <summary>Registro en fichero del agente. Nunca lanza: si no puede escribir, calla.</summary>
internal static class Registro
{
    private static readonly object Cerrojo = new();
    private static string? _ruta;

    public static void Abrir(string ruta)
    {
        lock (Cerrojo) _ruta = ruta;
    }

    public static void Apunta(string texto)
    {
        try
        {
            lock (Cerrojo)
            {
                if (_ruta is null) return;
                File.AppendAllText(_ruta, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] {texto}{Environment.NewLine}");
            }
        }
        catch
        {
            // el registro nunca debe tumbar el juego
        }
    }
}
