using Xunit;

namespace DDCoop.Juego.Pruebas;

/// <summary>
/// Marca una prueba que SOLO corre con el juego real. Se omite (Skip) salvo que la variable de entorno
/// DDCOOP_PRUEBAS_CON_JUEGO valga "1": asi el resto del mundo pasa las pruebas sin abrir Darkest.
/// </summary>
public sealed class FactConJuegoAttribute : FactAttribute
{
    public FactConJuegoAttribute()
    {
        if (Environment.GetEnvironmentVariable("DDCOOP_PRUEBAS_CON_JUEGO") != "1")
            Skip = "requiere DDCOOP_PRUEBAS_CON_JUEGO=1 (prueba con el juego real)";
    }
}
