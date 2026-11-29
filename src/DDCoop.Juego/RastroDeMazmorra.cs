namespace DDCoop.Juego;

/// <summary>
/// [28-nov-2026] EL RASTRO DE MAZMORRA del andador de <see cref="JuegoEnMarcha"/>: los sucesos del registro que el andador mira
/// (<see cref="JuegoEnMarcha.EntraEnElRastro"/>), en orden, cada uno con su indice ABSOLUTO (las marcas, <see cref="Marca"/>), y
/// recortado por delante para no crecer sin fin (al pasar de <c>tope</c> se quitan los <c>recorte</c> primeros). Sacado de
/// JuegoEnMarcha (antes, `_rastro` y `_rastroBase`) para probar el recorte sin el juego. No se protege solo: JuegoEnMarcha lo
/// usa bajo su cerrojo.
/// [28-nov-2026, A-1 de la revision en limpio] Al recortar se guarda la ULTIMA marca de zona de lo quitado (una carga de campana o
/// un `move to area`: <see cref="EsMarcaDeZona"/>) y <see cref="Copia"/> la pone delante: sin ella, una pisada cuya zona se dijo
/// antes del recorte se quedaria sin zona, y «no hay `move to area` en el rastro» ya no querria decir «desde la carga».
/// </summary>
public sealed class RastroDeMazmorra
{
    private readonly List<Suceso> _sucesos = new();
    private readonly int _tope, _recorte;
    private long _base;                                             // indice absoluto del primero de _sucesos
    private Suceso? _zonaDeAntes;                                   // la ultima marca de zona de lo ya recortado

    public RastroDeMazmorra(int tope = 4000, int recorte = 2000)
    {
        if (recorte < 1 || recorte > tope) throw new ArgumentOutOfRangeException(nameof(recorte), "el recorte va de 1 al tope");
        (_tope, _recorte) = (tope, recorte);
    }

    /// <summary>¿Dice este suceso en que zona esta el grupo desde ahi? Un `move to area` o la carga de una campana (tras cargar,
    /// la zona es la de la partida cargada).</summary>
    public static bool EsMarcaDeZona(Suceso s) => s.Tipo == TipoSuceso.Zona || s.EsCargaDeCampana;

    public void Anadir(Suceso s)
    {
        _sucesos.Add(s);
        if (_sucesos.Count <= _tope) return;
        for (int i = _recorte - 1; i >= 0; i--)
            if (EsMarcaDeZona(_sucesos[i])) { _zonaDeAntes = _sucesos[i]; break; }
        _sucesos.RemoveRange(0, _recorte);
        _base += _recorte;
    }

    /// <summary>La marca de AHORA: el indice absoluto del suceso que llegue despues.</summary>
    public long Marca => _base + _sucesos.Count;

    /// <summary>Los sucesos desde <paramref name="marca"/> (los ya recortados no estan).</summary>
    public List<Suceso> Desde(long marca)
    {
        int desde = (int)Math.Max(0, marca - _base);
        return desde >= _sucesos.Count ? new List<Suceso>() : _sucesos.GetRange(desde, _sucesos.Count - desde);
    }

    /// <summary>Todo el rastro guardado (con lo de ANTES de <paramref name="marca"/>: donde piso el grupo por ultima vez puede ser
    /// de antes de echar a andar), el indice en el del primer suceso desde <paramref name="marca"/> y la marca de hasta donde
    /// llega (para seguir desde ahi). Si ya se recorto alguna marca de zona, la ultima va DELANTE (indice 0).</summary>
    public (List<Suceso> Rastro, int Primero, long Hasta) Copia(long marca)
    {
        var copia = new List<Suceso>(_sucesos.Count + 1);
        if (_zonaDeAntes is not null) copia.Add(_zonaDeAntes);
        int delante = copia.Count;
        copia.AddRange(_sucesos);
        return (copia, delante + (int)Math.Clamp(marca - _base, 0, _sucesos.Count), _base + _sucesos.Count);
    }

    /// <summary>Los <paramref name="n"/> ultimos sucesos.</summary>
    public IEnumerable<Suceso> Ultimos(int n) => _sucesos.Skip(Math.Max(0, _sucesos.Count - n));
}
