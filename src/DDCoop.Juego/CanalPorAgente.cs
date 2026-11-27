namespace DDCoop.Juego;

/// <summary>
/// Canal de eventos que va POR EL AGENTE gestionado (dentro del juego): cada evento se manda con la orden `sdl`
/// (evento propio, pasa la porteria) y las recetas enteras con la orden `secuencia` (el hilo principal del juego
/// pone los tiempos). Implementa <see cref="ICanalDeEventos"/> para poder sustituir al canal por hilo remoto sin
/// tocar quien lo usa. No cierra el <see cref="ClienteAgente"/> (lo gestiona quien lo creo).
/// </summary>
public sealed class CanalPorAgente : ICanalDeEventos
{
    private readonly ClienteAgente _agente;

    public CanalPorAgente(ClienteAgente agente) => _agente = agente;

    /// <summary>Un evento suelto, como evento propio (orden `sdl`).</summary>
    public int Empujar(ReadOnlySpan<byte> evento) => _agente.Sdl(evento);

    /// <summary>Una receta entera en UNA orden `secuencia`: el agente la mete desde el hilo principal con sus
    /// tiempos. Devuelve los pasos pendientes que quedan programados.</summary>
    public int Secuencia(IReadOnlyList<RecetasSdl.Paso> pasos)
    {
        var lista = new List<(int, byte[])>(pasos.Count);
        foreach (var p in pasos) lista.Add((p.EsperaMs, p.Evento));
        return _agente.Secuencia(lista);
    }

    public void Dispose() { /* el ClienteAgente es de quien lo creo */ }
}
