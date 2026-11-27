namespace DDCoop.Sesion;

/// <summary>
/// El REGISTRO ORDENADO del demonio minimo (paquete D1): cumple <see cref="IDiarioReplicado"/> entero, pero en
/// MEMORIA. Indices 1, 2, 3... sin huecos; en el Guardian <c>Proponer</c> anota, aplica y avisa (la sesion lo
/// replica); en un seguidor <c>AplicarReplica</c> solo acepta la entrada siguiente. No es durable: al apagar el
/// demonio se pierde (el durable, <see cref="DiarioEnDisco"/>, es del hito H7). Mientras tanto, lo que tiene que
/// sobrevivir a un reinicio (quien soy, que partida, que miembros) lo guarda <see cref="MemoriaDeSesion"/>, y un
/// seguidor que vuelve con un registro que ya no casa recibe una instantanea («no reconciliar, imponer»).
/// Todo en el hilo del bucle.
/// </summary>
public sealed class DiarioVolatil(IReloj reloj) : IDiarioReplicado
{
    private readonly List<EntradaDiario> _entradas = new();
    private readonly SortedDictionary<byte, IMaquinaDeEstados> _maquinas = new();
    private readonly Dictionary<byte, byte[]> _instantanea = new();
    private ulong _indiceInstantanea;
    private Termino _terminoInstantanea = Termino.Cero;
    private Termino _termino = Termino.Cero;

    public ulong UltimoIndice => _indiceInstantanea + (ulong)_entradas.Count;
    public Termino TerminoUltimaEntrada => _entradas.Count > 0 ? _entradas[^1].Termino : _terminoInstantanea;
    public bool PuedeProponer { get; private set; }

    /// <summary>Entradas replicadas cuyo tipo no atiende ninguna maquina de ESTE binario (un Guardian mas nuevo):
    /// se guardan y se cuentan, pero no se aplican a nada.</summary>
    public int EntradasSinMaquina { get; private set; }

    public event Action<EntradaDiario>? AlAnotar;

    public void Registrar(IMaquinaDeEstados maquina)
    {
        ArgumentNullException.ThrowIfNull(maquina);
        if (!_maquinas.TryAdd(maquina.IdMaquina, maquina))
            throw new InvalidOperationException($"La maquina 0x{maquina.IdMaquina:X2} ya esta registrada.");
    }

    /// <summary>No hay disco: deja las maquinas en el estado de la ultima instantanea (vacio la primera vez) y
    /// reaplica lo que haya en memoria. Sirve para arrancar y para <see cref="AdoptarInstantanea"/>.</summary>
    public ResultadoRecuperacion Recuperar()
    {
        foreach (var (id, maquina) in _maquinas)
            maquina.RestaurarInstantanea(_instantanea.TryGetValue(id, out var datos) ? datos : ReadOnlySpan<byte>.Empty);
        foreach (var entrada in _entradas) Aplicar(entrada, exigirMaquina: false);
        return new ResultadoRecuperacion(_indiceInstantanea, UltimoIndice, TerminoUltimaEntrada, _entradas.Count, false,
            "registro en memoria (no durable)");
    }

    public void FijarPapel(bool puedeProponer, Termino termino)
    {
        PuedeProponer = puedeProponer;
        _termino = termino;
    }

    public ulong Proponer(TipoEntradaDiario tipo, ReadOnlySpan<byte> datos)
    {
        if (!PuedeProponer) throw new InvalidOperationException("Solo el Guardian propone entradas al registro.");
        if (!_maquinas.ContainsKey(tipo.Maquina))
            throw new InvalidOperationException($"Nadie atiende las entradas de tipo {tipo}: falta registrar su maquina.");
        var entrada = new EntradaDiario(UltimoIndice + 1, _termino, tipo, reloj.AhoraUtc.ToUnixTimeMilliseconds(), datos.ToArray());
        Aplicar(entrada, exigirMaquina: true); // si la maquina la rechaza (lanza), no queda anotada
        _entradas.Add(entrada);
        AlAnotar?.Invoke(entrada);
        return entrada.Indice;
    }

    /// <summary>False (sin tocar nada) si no es exactamente la siguiente. Si la maquina no la entiende, lanza
    /// (<see cref="ProtocoloException"/>) y tampoco queda anotada.</summary>
    public bool AplicarReplica(EntradaDiario entrada)
    {
        if (entrada.Indice != UltimoIndice + 1) return false;
        var copia = entrada with { Datos = entrada.Datos.ToArray() };
        Aplicar(copia, exigirMaquina: false);
        _entradas.Add(copia);
        return true;
    }

    public IReadOnlyList<EntradaDiario> Leer(ulong desdeIndice, int maximo)
    {
        if (desdeIndice <= _indiceInstantanea || desdeIndice > UltimoIndice || maximo <= 0) return [];
        var primero = (int)(desdeIndice - _indiceInstantanea - 1);
        return _entradas.Skip(primero).Take(maximo).ToArray();
    }

    public Termino? TerminoDe(ulong indice)
    {
        if (indice <= _indiceInstantanea || indice > UltimoIndice) return null;
        return _entradas[(int)(indice - _indiceInstantanea - 1)].Termino;
    }

    public void Compactar()
    {
        foreach (var (id, maquina) in _maquinas) _instantanea[id] = maquina.TomarInstantanea();
        _terminoInstantanea = TerminoUltimaEntrada;
        _indiceInstantanea = UltimoIndice;
        _entradas.Clear();
    }

    public byte[] EmpaquetarInstantanea() =>
        InstantaneaDeMaquinas.Empaquetar(_maquinas.Select(m => new KeyValuePair<byte, byte[]>(m.Key, m.Value.TomarInstantanea())));

    /// <summary>Lanza <see cref="ProtocoloException"/> (sin tocar nada) si la instantanea no se entiende.</summary>
    public void AdoptarInstantanea(ulong indice, Termino termino, ReadOnlySpan<byte> datos)
    {
        var secciones = InstantaneaDeMaquinas.Desempaquetar(datos);
        _instantanea.Clear();
        foreach (var (id, seccion) in secciones) _instantanea[id] = seccion;
        _entradas.Clear();
        _indiceInstantanea = indice;
        _terminoInstantanea = termino;
        Recuperar();
    }

    private void Aplicar(in EntradaDiario entrada, bool exigirMaquina)
    {
        if (_maquinas.TryGetValue(entrada.Tipo.Maquina, out var maquina)) maquina.Aplicar(entrada);
        else if (exigirMaquina) throw new InvalidOperationException($"Nadie atiende las entradas de tipo {entrada.Tipo}.");
        else EntradasSinMaquina++;
    }
}
