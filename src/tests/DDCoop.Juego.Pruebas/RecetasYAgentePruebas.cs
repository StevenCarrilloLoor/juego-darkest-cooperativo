using System.Buffers.Binary;
using Xunit;

namespace DDCoop.Juego.Pruebas;

/// <summary>
/// Pruebas SIN juego de las piezas nuevas: las recetas que van en una orden `secuencia` (tipos, coordenadas y
/// esperas correctas, reusando los eventos byte-exactos de EntradaSdl) y ClienteAgente/CanalPorAgente contra una
/// tuberia de pega que habla el protocolo del agente.
/// </summary>
public class RecetasYAgentePruebas
{
    private static uint Tipo(byte[] e) => BinaryPrimitives.ReadUInt32LittleEndian(e);
    private static int Ix(byte[] e, int off) => BinaryPrimitives.ReadInt32LittleEndian(e.AsSpan(off));

    [Fact]
    public void RecetaClicTieneTiposCoordenadasYEsperas()
    {
        var pasos = RecetasSdl.Clic(640, 630);
        Assert.Equal(4, pasos.Count);
        Assert.Equal(new[] { 0, 0, 60, 60 }, pasos.Select(p => p.EsperaMs).ToArray());
        Assert.Equal(EntradaSdl.SdlMouseMotion, Tipo(pasos[0].Evento));
        Assert.Equal(EntradaSdl.SdlMouseMotion, Tipo(pasos[1].Evento));
        Assert.Equal(EntradaSdl.SdlMouseButtonDown, Tipo(pasos[2].Evento));
        Assert.Equal(EntradaSdl.SdlMouseButtonUp, Tipo(pasos[3].Evento));
        Assert.Equal(640, Ix(pasos[2].Evento, 20));           // x del boton
        Assert.Equal(630, Ix(pasos[2].Evento, 24));           // y del boton
        Assert.Equal(1, pasos[2].Evento[16]);                 // boton izquierdo
    }

    [Fact]
    public void RecetaHabilidadSobreObjetivoEsTeclaMasClic()
    {
        var pasos = RecetasSdl.HabilidadSobreObjetivo(2, 700, 400);
        Assert.Equal(6, pasos.Count);
        Assert.Equal(new[] { 0, 60, 120, 0, 60, 60 }, pasos.Select(p => p.EsperaMs).ToArray());
        Assert.Equal(EntradaSdl.SdlKeyDown, Tipo(pasos[0].Evento));
        Assert.Equal(EntradaSdl.Teclas["2"].Scancode, Ix(pasos[0].Evento, 16));   // scancode de '2'
        Assert.Equal(EntradaSdl.SdlKeyUp, Tipo(pasos[1].Evento));
        Assert.Equal(EntradaSdl.SdlMouseButtonDown, Tipo(pasos[4].Evento));
        Assert.Equal(700, Ix(pasos[4].Evento, 20));
        Assert.Equal(400, Ix(pasos[4].Evento, 24));
    }

    [Fact]
    public void RecetaPulsarYFocoYTexto()
    {
        var pulsar = RecetasSdl.Pulsar("esc");
        Assert.Equal(2, pulsar.Count);
        Assert.Equal(EntradaSdl.SdlKeyDown, Tipo(pulsar[0].Evento));
        Assert.Equal(41, Ix(pulsar[0].Evento, 16));           // scancode de esc

        var foco = RecetasSdl.Foco();
        Assert.All(foco, p => Assert.Equal(EntradaSdl.SdlWindowEvent, Tipo(p.Evento)));
        Assert.Equal(EntradaSdl.VentanaEntra, foco[0].Evento[12]);
        Assert.Equal(EntradaSdl.VentanaFoco, foco[1].Evento[12]);

        var texto = RecetasSdl.Texto("A");
        Assert.Equal(3, texto.Count);                          // texto, tecla abajo, tecla arriba
        Assert.Equal(EntradaSdl.SdlTextInput, Tipo(texto[0].Evento));
        Assert.Equal((byte)'A', texto[0].Evento[12]);
    }

    [Fact]
    public void ClienteAgenteHablaElProtocolo()
    {
        using var falso = new AgenteFalso(new[] { "boton_abajo:1:640,630:anulado" });
        using var cliente = new ClienteAgente(falso.Nombre, 5000);

        Assert.Equal("pong 4321", cliente.Ping());
        Assert.Equal("1", cliente.Estado()["gancho"]);
        Assert.True(cliente.Bloquear(true));
        Assert.True(falso.Bloqueada);
        Assert.Equal("1", cliente.Entrada()["bloqueada"]);
        Assert.Equal(new[] { "boton_abajo:1:640,630:anulado" }, cliente.Vistos());
        Assert.Empty(cliente.Vistos());                        // se vaciaron

        Assert.Equal(new byte[] { 0x4D, 0x5A }, cliente.Leer(unchecked((nint)0x140000000L), 2));
        Assert.Equal(4, cliente.Escribir(unchecked((nint)0x140000000L), new byte[] { 1, 2, 3, 4 }));
    }

    [Fact]
    public void CanalPorAgenteMandaSdlYSecuencia()
    {
        using var falso = new AgenteFalso();
        using var cliente = new ClienteAgente(falso.Nombre, 5000);
        var canal = new CanalPorAgente(cliente);

        byte[] uno = EntradaSdl.Boton(0, 1, true, 100, 200);
        Assert.Equal(1, canal.Empujar(uno));
        Assert.Single(falso.Sdl);
        Assert.Equal(uno, falso.Sdl[0]);

        var receta = RecetasSdl.Clic(640, 630);
        canal.Secuencia(receta);
        Assert.Equal(receta.Count, falso.Pasos.Count);
        for (int i = 0; i < receta.Count; i++)
        {
            Assert.Equal(receta[i].EsperaMs, falso.Pasos[i].EsperaMs);
            Assert.Equal(receta[i].Evento, falso.Pasos[i].Evento);
        }
    }
}
