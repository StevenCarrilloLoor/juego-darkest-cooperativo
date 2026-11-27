using System.Buffers.Binary;
using System.Diagnostics;

namespace DDCoop.Juego;

/// <summary>
/// [H4b] Primitivas de la MAZMORRA fuera de combate (porte de lo que este hito usa de `mazmorra.py`): que pergamino hay
/// abierto (pixeles), la llama del grupo en el panel del mapa, clics que DEJAN el raton quieto 150 ms y luego lo
/// aparcan (trampa 20 del laboratorio: un clic no cuenta si el raton se va del boton en el mismo fotograma), teclas
/// MANTENIDAS (andar) y la X del grupo y la luz leidas de la memoria (por la orden `leer` del agente).
/// Todo por el canal: con el agente dentro son eventos PROPIOS (pasan la porteria siempre).
/// </summary>
public sealed partial class Operaciones
{
    private const int ReposoDelClicMs = 150;

    /// <summary>Clic y, 150 ms despues, el raton aparcado donde no tapa nada (todo en UNA secuencia del agente).
    /// [H4c] <paramref name="aparcarEn"/>: otro sitio donde dejarlo (en la acampada, fuera del pergamino).</summary>
    public void ClicYAparcar(int x, int y, int boton = EntradaSdl.BotonIzquierdo, (int X, int Y)? aparcarEn = null)
    {
        var pasos = ConFoco(RecetasSdl.Clic(x, y, boton, _ventana));
        var (ax, ay) = aparcarEn ?? InterfazDeMazmorra.Aparcado;
        pasos.Add(new RecetasSdl.Paso(ReposoDelClicMs, EntradaSdl.Movimiento(0, _ventana, ax, ay, 0, 0)));
        Secuencia(pasos);
        Thread.Sleep(ReposoDelClicMs + 60);
    }

    /// <summary>[H4c] Una «foto» de ese rectangulo (a 1280): un numero que cambia si cambia lo pintado (porte de
    /// <c>Instancia._foto</c> del laboratorio). Para saber si una casilla o una ranura cambio tras un clic.</summary>
    public long Foto((int X0, int Y0, int X1, int Y1) r)
    {
        var (ancho, _, bgra, _) = Captura.Pixeles(_hwnd);
        double f = ancho / 1280.0;
        long foto = 17;
        for (int y = (int)(r.Y0 * f); y < (int)(r.Y1 * f); y += 2)
            for (int x = (int)(r.X0 * f); x < (int)(r.X1 * f); x += 2)
            {
                int o = (y * ancho + x) * 4;
                if (o + 2 < bgra.Length) foto = unchecked(foto * 31 + bgra[o] + (bgra[o + 1] << 8) + (bgra[o + 2] << 16));
            }

        return foto;
    }

    /// <summary>[H4c] Deja el panel derecho ensenando el INVENTARIO (pestana de abajo) y devuelve las casillas ocupadas
    /// que se ven (columna, fila). Dos lecturas iguales: el panel ya no se mueve.</summary>
    public IReadOnlyList<(int Columna, int Fila)> MostrarInventario(int plazoMs = 3000)
    {
        var reloj = Stopwatch.StartNew();
        if (LlamaEnElMapa() is not null)
        {
            ClicYAparcar(InterfazDeMazmorra.PestanaInventario.X, InterfazDeMazmorra.PestanaInventario.Y);
            Thread.Sleep(400);
        }

        IReadOnlyList<(int, int)>? antes = null;
        while (true)
        {
            var (ancho, _, bgra, _) = Captura.Pixeles(_hwnd);
            var vistas = InterfazDeMazmorra.CasillasOcupadas(bgra, ancho);
            if (antes is not null && vistas.SequenceEqual(antes)) return vistas;
            if (reloj.ElapsedMilliseconds > plazoMs) return vistas;
            antes = vistas;
            Thread.Sleep(250);
        }
    }

    /// <summary>Lleva el raton a un punto (sin pulsar).</summary>
    public void Mover(int x, int y) =>
        Secuencia(ConFoco([new RecetasSdl.Paso(0, EntradaSdl.Movimiento(0, _ventana, x, y, 0, 0))]));

    public void Aparcar() => Mover(InterfazDeMazmorra.Aparcado.X, InterfazDeMazmorra.Aparcado.Y);

    /// <summary>Baja o sube una tecla (andar: abajo, mirar la memoria, arriba). Antes, el foco.</summary>
    public void TeclaMantenida(string nombre, bool abajo)
    {
        if (abajo) EmpujarFoco();
        _canal.Empujar(EntradaSdl.Tecla(0, _ventana, nombre, abajo));
    }

    // ---- pantalla ---------------------------------------------------------------------------------------------

    /// <summary>Que pergamino hay abierto ahora (pixeles; la ventana de mision completada, por su plantilla).</summary>
    public VentanaDeMazmorra Ventana()
    {
        var (ancho, _, bgra, _) = Captura.Pixeles(_hwnd);
        bool mision = false;
        try
        {
            if (File.Exists(Path.Combine(_plantillas, "combate_mision_completa.bin")))
                mision = Captura.Diferencia(Plantilla.Cargar(Path.Combine(_plantillas, "combate_mision_completa")), bgra, ancho) <= 6.0;
        }
        catch (FalloNativo) { /* ventana de otro tamano: sin plantilla */ }

        return InterfazDeMazmorra.Clasificar(bgra, ancho, mision);
    }

    /// <summary>Como <see cref="Ventana"/>, pero espera a que el pergamino termine de ENTRAR (el rotulo se pinta ~1 s
    /// antes que los botones): devuelve la clase cuando lleva 400 ms igual; <see cref="VentanaDeMazmorra.Otro"/> solo
    /// si sigue sin botones al vencer el plazo; <see cref="VentanaDeMazmorra.Ninguna"/> si no hay (o se fue) 250 ms.</summary>
    public VentanaDeMazmorra VentanaFirme(int plazoMs = 4000)
    {
        var reloj = Stopwatch.StartNew();
        var anterior = (VentanaDeMazmorra)(-1);
        long desde = 0;
        while (true)
        {
            var v = Ventana();
            long ahora = reloj.ElapsedMilliseconds;
            if (v != anterior) (anterior, desde) = (v, ahora);
            if (v == VentanaDeMazmorra.Ninguna && ahora - desde >= 250) return v;
            if (v is not (VentanaDeMazmorra.Ninguna or VentanaDeMazmorra.Otro) && ahora - desde >= 400) return v;
            if (ahora > plazoMs) return v;
            Thread.Sleep(100);
        }
    }

    /// <summary>Espera a que la ventana sea una de <paramref name="cuales"/> (o el plazo). Devuelve la que haya.</summary>
    public VentanaDeMazmorra EsperarVentana(int plazoMs, params VentanaDeMazmorra[] cuales)
    {
        var reloj = Stopwatch.StartNew();
        while (true)
        {
            var v = Ventana();
            if (cuales.Contains(v) || reloj.ElapsedMilliseconds > plazoMs) return v;
            Thread.Sleep(120);
        }
    }

    /// <summary>Espera a que la ventana deje de ser <paramref name="cual"/>. True si se fue en el plazo.</summary>
    public bool EsperarQueSeVaya(VentanaDeMazmorra cual, int plazoMs)
    {
        var reloj = Stopwatch.StartNew();
        while (reloj.ElapsedMilliseconds <= plazoMs)
        {
            if (Ventana() != cual) return true;
            Thread.Sleep(120);
        }

        return false;
    }

    /// <summary>Espera a que ese rectangulo deje de cambiar (dos fotos iguales): los pergaminos ENTRAN con una
    /// animacion y hasta que se quedan quietos no atienden clics (porte de <c>Mazmorra.quieta</c>).</summary>
    public bool Quieta((int X0, int Y0, int X1, int Y1) r, int plazoMs = 4000)
    {
        var reloj = Stopwatch.StartNew();
        long? anterior = null;
        while (reloj.ElapsedMilliseconds < plazoMs)
        {
            var (ancho, _, bgra, _) = Captura.Pixeles(_hwnd);
            long foto = 17;
            for (int y = r.Y0; y < r.Y1; y += 2)
                for (int x = r.X0; x < r.X1; x += 2)
                {
                    int o = (y * ancho + x) * 4;
                    if (o + 2 < bgra.Length) foto = unchecked(foto * 31 + bgra[o] + (bgra[o + 1] << 8) + (bgra[o + 2] << 16));
                }

            if (foto == anterior) return true;
            anterior = foto;
            Thread.Sleep(250);
        }

        return false;
    }

    /// <summary>(x, y) de la llama del grupo en el panel del mapa, o null si el panel ensena el inventario.</summary>
    public (int X, int Y)? LlamaEnElMapa()
    {
        var (ancho, _, bgra, _) = Captura.Pixeles(_hwnd);
        return InterfazDeMazmorra.Llama(bgra, ancho);
    }

    /// <summary>Deja el panel derecho ensenando el MAPA (tras un botin o un dialogo ensena el inventario) y devuelve
    /// la llama, o null (porte de <c>Mazmorra.mostrar_mapa</c>). Dos lecturas iguales: el mapa ya no se desplaza.
    /// [MEDIDO 2026-10-06 23:52, e2e_h4 pasada 1, los DOS juegos] con el INVENTARIO a la vista el detector tomo el ORO
    /// por la llama (llama «817,700», clic fuera de la sala: el viaje no arranco); es la trampa 24 del laboratorio, que
    /// `darkest.ir_a_sala` resuelve pulsando SIEMPRE la pestana del mapa antes: aqui igual.</summary>
    public (int X, int Y)? MostrarMapa(int plazoMs = 5000)
    {
        var reloj = Stopwatch.StartNew();
        ClicYAparcar(InterfazDeMazmorra.PestanaMapa.X, InterfazDeMazmorra.PestanaMapa.Y);
        Thread.Sleep(400);
        while (true)
        {
            var aqui = LlamaEnElMapa();
            if (aqui is not null)
            {
                Thread.Sleep(250);
                var otra = LlamaEnElMapa();
                if (otra == aqui) return aqui;
            }

            if (reloj.ElapsedMilliseconds > plazoMs) return null;
            ClicYAparcar(InterfazDeMazmorra.PestanaMapa.X, InterfazDeMazmorra.PestanaMapa.Y);
            Thread.Sleep(400);
        }
    }

    // ---- memoria ----------------------------------------------------------------------------------------------

    private long Raid()
    {
        if (_agente == null || _compilacion == null || !_compilacion.Mapa.TryGetValue("raid", out string? rva)) return 0;
        long direccion = BaseJuego() + long.Parse(rva, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture);
        return BinaryPrimitives.ReadInt64LittleEndian(_agente.Leer((nint)direccion, 8));
    }

    private float? FlotanteDeLaIncursion(string nombre)
    {
        if (_compilacion is null) return null;
        long desplazamiento = _compilacion.DesplazamientoDeMazmorra(nombre);
        if (desplazamiento < 0) return null;
        long raid = Raid();
        if (raid == 0) return null;
        return BinaryPrimitives.ReadSingleLittleEndian(_agente!.Leer((nint)(raid + desplazamiento), 4));
    }

    /// <summary>X del grupo dentro de la zona (unidades de mundo; en un pasillo, baldosa de marcha = int((X+360)/720)),
    /// o null fuera de una incursion. [MEDIDO por el laboratorio: [raid]+0x294.]</summary>
    public float? XDelGrupo() => FlotanteDeLaIncursion("x_grupo");

    /// <summary>Luz 0..100 (al instante; la partida solo la reescribe al pisar otra baldosa). [MEDIDO: [raid]+0x5F14.]</summary>
    public float? Luz() => FlotanteDeLaIncursion("luz");
}
