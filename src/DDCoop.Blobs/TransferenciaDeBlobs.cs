namespace DDCoop.Blobs;

/// <summary>
/// Transferencia de blobs entre vecinos con reanudacion: implementa <see cref="ITransferenciaDeBlobs"/>.
/// Atiende BLOB_OFFER, BLOB_WANT, BLOB_CHUNK y BLOB_DONE (los otros tres del grupo 0x5 son de la barrera de
/// carga y NO son de esta clase). Protocolo y reglas: <see cref="ITransferenciaDeBlobs"/> y
/// docs\DISENO-DEMONIO.md, seccion «Blobs». Todo en el hilo del bucle.
///
/// SIN CONTROL DE FLUJO POR ACUSES: el emisor encola los trozos de ocho en ocho por vuelta de bucle y confia en la
/// cola de salida del transporte. Por eso <c>maxTamBlob</c> (16 MiB) queda por debajo del tope de bytes de esa
/// cola (32 MiB): un blob entero cabe encolado aunque el par lea despacio.
/// </summary>
public sealed class TransferenciaDeBlobs : ITransferenciaDeBlobs
{
    private const string Comp = "blobs";
    private const int TrozosPorVuelta = 8;
    private const int MaxRangosPorPeticion = 2048;
    private const int MaxHistorial = 32;

    private static readonly TipoMensaje[] Tipos =
        [TipoMensaje.BlobOferta, TipoMensaje.BlobQuiero, TipoMensaje.BlobTrozo, TipoMensaje.BlobFin];

    private sealed class Saliente(IdBlob blob, IdJugador par, long tam, int tamTrozo, int numTrozos)
    {
        public IdBlob Blob { get; } = blob;
        public IdJugador Par { get; } = par;
        public long Tam { get; } = tam;
        public int TamTrozo { get; } = tamTrozo;
        public int NumTrozos { get; } = numTrozos;
        public readonly Queue<int> PorEnviar = new();
        public int Enviados;
        public bool VueltaPendiente;
        public ITemporizador? Plazo;
    }

    private sealed class Entrante(IdBlob blob, IdJugador par)
    {
        public IdBlob Blob { get; } = blob;
        public IdJugador Par { get; } = par;

        /// <summary>Null mientras solo se ha pedido (BLOB_WANT sin tramos) y aun no ha llegado la oferta.</summary>
        public IRecepcionBlob? Recepcion;

        /// <summary>Trozos de la ultima peticion que aun no han llegado.</summary>
        public int Pedidos;
        public ITemporizador? Plazo;
    }

    private readonly Dictionary<(IdJugador Par, IdBlob Blob), Saliente> _salientes = new();
    private readonly Dictionary<IdBlob, Entrante> _entrantes = new();
    private readonly List<EstadoTransferencia> _historial = new();

    /// <param name="tamTrozo">Tamano de trozo al OFRECER (al recibir manda el del que ofrece, dentro de limites).</param>
    /// <param name="maxTamBlob">Blobs mayores ni se ofrecen ni se aceptan (BLOB_DONE Rechazado).</param>
    public TransferenciaDeBlobs(IAlmacenBlobs almacen, IMensajeria mensajeria, IBucle bucle, Tiempos tiempos, IRegistro registro,
        int tamTrozo = ConstantesProtocolo.TamTrozoBlob, long maxTamBlob = 16L * 1024 * 1024)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(tamTrozo, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(tamTrozo, LimitesProtocolo.PorDefecto.MaxBytesBloque);
        Almacen = almacen;
        Mensajeria = mensajeria;
        Bucle = bucle;
        Tiempos = tiempos;
        Registro = registro;
        TamTrozo = tamTrozo;
        MaxTamBlob = maxTamBlob;
    }

    internal IAlmacenBlobs Almacen { get; }
    internal IMensajeria Mensajeria { get; }
    internal IBucle Bucle { get; }
    internal Tiempos Tiempos { get; }
    internal IRegistro Registro { get; }
    internal int TamTrozo { get; }
    internal long MaxTamBlob { get; }

    /// <summary>Si se pone, decide que ofertas se aceptan (ademas de las comprobaciones de tamano y coherencia).
    /// Por defecto se aceptan los tipos de blob que este binario conoce.</summary>
    public Func<MsjBlobOferta, IdJugador, bool>? FiltroDeOfertas { get; set; }

    public IReadOnlyCollection<TipoMensaje> TiposAtendidos => Tipos;

    public event Action<IdBlob, IdJugador>? AlCompletar;
    public event Action<IdBlob, IdJugador>? AlEntregar;
    public event Action<IdBlob, IdJugador, ResultadoBlob, string>? AlFallar;

    public IReadOnlyList<EstadoTransferencia> Transferencias
    {
        get
        {
            var lista = new List<EstadoTransferencia>(_historial);
            foreach (var s in _salientes.Values)
                lista.Add(new EstadoTransferencia(s.Blob, s.Par, false, s.Tam, s.NumTrozos, s.Enviados, false, ResultadoBlob.Completo));
            foreach (var e in _entrantes.Values)
                lista.Add(new EstadoTransferencia(e.Blob, e.Par, true, e.Recepcion?.Tam ?? 0, e.Recepcion?.NumTrozos ?? 0,
                    e.Recepcion?.TrozosRecibidos ?? 0, false, ResultadoBlob.Completo));
            return lista;
        }
    }

    // -----------------------------------------------------------------------------------------------------
    // API
    // -----------------------------------------------------------------------------------------------------

    public bool Ofrecer(IdJugador destino, IdBlob blob)
    {
        Bucle.ExigirBucle();
        var d = Almacen.Describir(blob);
        if (d is null) return false;
        if (d.Tam > MaxTamBlob)
        {
            Registro.Aviso(Comp, "BLOB_DEMASIADO_GRANDE", $"{blob} mide {d.Tam} bytes y el tope de transferencia es {MaxTamBlob}.");
            return false;
        }

        var s = NuevoSaliente(destino, d);
        if (!Mensajeria.EnviarA(destino, Oferta(d, s)))
        {
            QuitarSaliente(s);
            return false;
        }

        Registro.Traza(Comp, "BLOB_OFRECIDO", $"{blob} a {destino} ({d.Tam} bytes, {s.NumTrozos} trozos).");
        return true;
    }

    public bool Pedir(IdJugador origen, IdBlob blob)
    {
        Bucle.ExigirBucle();
        if (Almacen.Contiene(blob))
        {
            Bucle.Encolar(() => AlCompletar?.Invoke(blob, origen));
            return true;
        }

        if (_entrantes.TryGetValue(blob, out var enCurso)) return enCurso.Par == origen;
        if (!Mensajeria.EnviarA(origen, new MsjBlobQuiero(blob, []))) return false;
        var e = new Entrante(blob, origen);
        _entrantes[blob] = e;
        Rearmar(e, "no hubo respuesta a la peticion");
        Registro.Traza(Comp, "BLOB_PEDIDO", $"{blob} a {origen}.");
        return true;
    }

    public void AlPerderJugador(IdJugador jugador)
    {
        Bucle.ExigirBucle();
        foreach (var s in _salientes.Values.Where(s => s.Par == jugador).ToArray())
            FallarSaliente(s, ResultadoBlob.Cancelado, "El vecino ha caido.", avisarAlPar: false);
        foreach (var e in _entrantes.Values.Where(e => e.Par == jugador).ToArray())
            FallarEntrante(e, ResultadoBlob.Cancelado, "El vecino ha caido (lo recibido se conserva).", avisarAlPar: false);
    }

    public void Atender(IdJugador origen, IMensaje mensaje)
    {
        Bucle.ExigirBucle();
        switch (mensaje)
        {
            case MsjBlobOferta oferta:
                AlLlegarOferta(origen, oferta);
                break;
            case MsjBlobQuiero quiero:
                AlLlegarQuiero(origen, quiero);
                break;
            case MsjBlobTrozo trozo:
                AlLlegarTrozo(origen, trozo);
                break;
            case MsjBlobFin fin:
                AlLlegarFin(origen, fin);
                break;
        }
    }

    // -----------------------------------------------------------------------------------------------------
    // Lado emisor
    // -----------------------------------------------------------------------------------------------------

    private Saliente NuevoSaliente(IdJugador par, DescriptorBlob d)
    {
        if (_salientes.Remove((par, d.Id), out var viejo)) viejo.Plazo?.Cancelar(); // una oferta nueva sustituye a la anterior
        var numTrozos = (int)((d.Tam + TamTrozo - 1) / TamTrozo);
        var s = new Saliente(d.Id, par, d.Tam, TamTrozo, numTrozos);
        _salientes[(par, d.Id)] = s;
        Rearmar(s, "no hubo respuesta a la oferta");
        return s;
    }

    private static MsjBlobOferta Oferta(DescriptorBlob d, Saliente s) =>
        new(d.Id, (ulong)d.Tam, (uint)s.TamTrozo, (uint)s.NumTrozos, d.Tipo, d.Etiqueta);

    private void AlLlegarQuiero(IdJugador origen, MsjBlobQuiero quiero)
    {
        if (!_salientes.TryGetValue((origen, quiero.Blob), out var s))
        {
            // Sin oferta viva con ese vecino: se contesta con una oferta (los tramos que traiga no valen: van
            // contra un tamano de trozo que ya no se sabe cual era). El responde a la oferta con lo que le falte.
            var d = Almacen.Describir(quiero.Blob);
            if (d is null || d.Tam > MaxTamBlob)
            {
                Mensajeria.EnviarA(origen, new MsjBlobFin(quiero.Blob, ResultadoBlob.NoDisponible,
                    d is null ? "No tengo ese blob." : "Ese blob es demasiado grande para transferirlo."));
                return;
            }

            s = NuevoSaliente(origen, d);
            if (!Mensajeria.EnviarA(origen, Oferta(d, s))) QuitarSaliente(s);
            return;
        }

        if (quiero.Rangos.Count == 0)
        {
            for (var i = 0; i < s.NumTrozos; i++) s.PorEnviar.Enqueue(i);
        }
        else
        {
            foreach (var rango in quiero.Rangos)
            {
                if ((ulong)rango.Primero + rango.Cuantos > (ulong)s.NumTrozos)
                {
                    FallarSaliente(s, ResultadoBlob.Cancelado,
                        $"Tramo fuera de rango ({rango.Primero}+{rango.Cuantos} de {s.NumTrozos} trozos).", avisarAlPar: true);
                    return;
                }

                for (var i = 0u; i < rango.Cuantos; i++) s.PorEnviar.Enqueue((int)(rango.Primero + i));
            }
        }

        if (s.PorEnviar.Count > 4 * Math.Max(1, s.NumTrozos))
        {
            FallarSaliente(s, ResultadoBlob.Cancelado, "El vecino pide los mismos trozos una y otra vez.", avisarAlPar: true);
            return;
        }

        ProgramarVuelta(s);
    }

    private void ProgramarVuelta(Saliente s)
    {
        if (s.VueltaPendiente) return;
        s.VueltaPendiente = true;
        Bucle.Encolar(() => Vuelta(s));
    }

    /// <summary>Manda unos cuantos trozos y cede el bucle: entre vuelta y vuelta entran los demas mensajes.</summary>
    private void Vuelta(Saliente s)
    {
        s.VueltaPendiente = false;
        if (!_salientes.TryGetValue((s.Par, s.Blob), out var vivo) || !ReferenceEquals(vivo, s)) return; // cancelada entre tanto
        var bufer = new byte[s.TamTrozo];
        for (var n = 0; n < TrozosPorVuelta && s.PorEnviar.Count > 0; n++)
        {
            var indice = s.PorEnviar.Dequeue();
            int leidos;
            try
            {
                leidos = Almacen.LeerTrozo(s.Blob, indice, s.TamTrozo, bufer);
            }
            catch (AlmacenBlobsException ex)
            {
                FallarSaliente(s, ResultadoBlob.NoDisponible, ex.Message, avisarAlPar: true);
                return;
            }

            if (leidos <= 0)
            {
                FallarSaliente(s, ResultadoBlob.NoDisponible, $"El trozo {indice} ya no esta en el almacen.", avisarAlPar: true);
                return;
            }

            if (!Mensajeria.EnviarA(s.Par, new MsjBlobTrozo(s.Blob, (uint)indice, bufer.AsSpan(0, leidos).ToArray())))
            {
                FallarSaliente(s, ResultadoBlob.Cancelado, "El vecino ya no esta.", avisarAlPar: false);
                return;
            }

            s.Enviados++;
        }

        Rearmar(s, s.PorEnviar.Count > 0 ? "la transferencia se paro" : "no llego el BLOB_DONE del vecino");
        if (s.PorEnviar.Count > 0) ProgramarVuelta(s);
    }

    // -----------------------------------------------------------------------------------------------------
    // Lado receptor
    // -----------------------------------------------------------------------------------------------------

    private void AlLlegarOferta(IdJugador origen, MsjBlobOferta oferta)
    {
        _entrantes.TryGetValue(oferta.Blob, out var e);
        if (e is not null && e.Par != origen)
        {
            Mensajeria.EnviarA(origen, new MsjBlobFin(oferta.Blob, ResultadoBlob.Cancelado, $"Ya lo estoy recibiendo de {e.Par}."));
            return;
        }

        var motivo = MotivoDeRechazo(origen, oferta);
        if (motivo is not null)
        {
            Mensajeria.EnviarA(origen, new MsjBlobFin(oferta.Blob, ResultadoBlob.Rechazado, motivo));
            Registro.Aviso(Comp, "BLOB_RECHAZADO", $"{oferta.Blob} de {origen}: {motivo}");
            if (e is not null) FallarEntrante(e, ResultadoBlob.Rechazado, motivo, avisarAlPar: false);
            return;
        }

        if (Almacen.Contiene(oferta.Blob))
        {
            Mensajeria.EnviarA(origen, new MsjBlobFin(oferta.Blob, ResultadoBlob.Completo, "Ya lo tenia."));
            if (e is not null)
            {
                QuitarEntrante(e);
                AlCompletar?.Invoke(oferta.Blob, origen);
            }

            return;
        }

        if (e is null)
        {
            e = new Entrante(oferta.Blob, origen);
            _entrantes[oferta.Blob] = e;
        }

        e.Recepcion?.Dispose(); // una oferta nueva del mismo vecino sustituye a la anterior (lo recibido sigue en disco)
        try
        {
            e.Recepcion = Almacen.AbrirRecepcion(oferta.Blob, (long)oferta.Tam, (int)oferta.TamTrozo, oferta.Tipo, oferta.Etiqueta);
        }
        catch (AlmacenBlobsException ex)
        {
            e.Recepcion = null;
            FallarEntrante(e, ResultadoBlob.ErrorDeDisco, ex.Message, avisarAlPar: true);
            return;
        }

        if (e.Recepcion.Completa)
        {
            Finalizar(e); // blob vacio, o una recepcion a la que solo le faltaba verificar
            return;
        }

        PedirLoQueFalta(e);
    }

    private string? MotivoDeRechazo(IdJugador origen, MsjBlobOferta oferta)
    {
        if (oferta.Tam > (ulong)MaxTamBlob) return $"Mide {oferta.Tam} bytes y el tope es {MaxTamBlob}.";
        if (oferta.TamTrozo == 0 || oferta.TamTrozo > (uint)LimitesProtocolo.PorDefecto.MaxBytesBloque)
            return $"Tamano de trozo {oferta.TamTrozo} fuera de limites.";
        var numTrozos = (oferta.Tam + oferta.TamTrozo - 1) / oferta.TamTrozo;
        if (numTrozos != oferta.NumTrozos) return $"Declara {oferta.NumTrozos} trozos y por su tamano son {numTrozos}.";
        if (FiltroDeOfertas is { } filtro)
            return filtro(oferta, origen) ? null : "No lo quiero.";
        return oferta.Tipo != TipoBlob.Desconocido && Enum.IsDefined(oferta.Tipo) ? null : $"Tipo de blob {(byte)oferta.Tipo} desconocido.";
    }

    private void PedirLoQueFalta(Entrante e)
    {
        var faltan = e.Recepcion!.Faltan();
        if (faltan.Count > MaxRangosPorPeticion) faltan = faltan.Take(MaxRangosPorPeticion).ToArray(); // el resto, en la siguiente
        e.Pedidos = (int)Math.Min(int.MaxValue, faltan.Sum(r => (long)r.Cuantos));
        if (!Mensajeria.EnviarA(e.Par, new MsjBlobQuiero(e.Blob, faltan)))
        {
            FallarEntrante(e, ResultadoBlob.Cancelado, "El vecino ya no esta.", avisarAlPar: false);
            return;
        }

        Rearmar(e, "dejaron de llegar trozos");
    }

    private void AlLlegarTrozo(IdJugador origen, MsjBlobTrozo trozo)
    {
        if (!_entrantes.TryGetValue(trozo.Blob, out var e) || e.Par != origen || e.Recepcion is null)
        {
            Registro.Traza(Comp, "TROZO_SIN_DUENO", $"Trozo {trozo.Indice} de {trozo.Blob} de {origen}: no hay recepcion en curso.");
            return;
        }

        var indice = trozo.Indice > int.MaxValue ? -1 : (int)trozo.Indice;
        var yaEstaba = e.Recepcion.TieneTrozo(indice);
        var resultado = e.Recepcion.EscribirTrozo(indice, trozo.Datos);
        if (resultado != ResultadoBlob.Completo)
        {
            FallarEntrante(e, resultado, $"Trozo {trozo.Indice} de {trozo.Datos.Length} bytes: {resultado}.", avisarAlPar: true);
            return;
        }

        if (!yaEstaba && e.Pedidos > 0) e.Pedidos--;
        if (e.Recepcion.Completa)
        {
            Finalizar(e);
            return;
        }

        if (e.Pedidos == 0) PedirLoQueFalta(e);
        else Rearmar(e, "dejaron de llegar trozos");
    }

    private void Finalizar(Entrante e)
    {
        ResultadoBlob resultado;
        try
        {
            resultado = e.Recepcion!.Finalizar();
        }
        catch (AlmacenBlobsException)
        {
            resultado = ResultadoBlob.ErrorDeDisco;
        }

        var tam = e.Recepcion!.Tam;
        var trozos = e.Recepcion.NumTrozos;
        QuitarEntrante(e);
        Anotar(new EstadoTransferencia(e.Blob, e.Par, true, tam, trozos, trozos, true, resultado));
        if (resultado == ResultadoBlob.Completo)
        {
            Mensajeria.EnviarA(e.Par, new MsjBlobFin(e.Blob, ResultadoBlob.Completo, ""));
            Registro.Info(Comp, "BLOB_COMPLETO", $"{e.Blob} recibido de {e.Par} ({tam} bytes) y verificado.");
            AlCompletar?.Invoke(e.Blob, e.Par);
            return;
        }

        var detalle = resultado == ResultadoBlob.HashIncorrecto
            ? "Lo recibido no casa con el SHA-256 prometido: apartado a cuarentena."
            : $"No se pudo cerrar la recepcion: {resultado}.";
        Mensajeria.EnviarA(e.Par, new MsjBlobFin(e.Blob, resultado, detalle));
        Registro.Error(Comp, "BLOB_FALLIDO", $"{e.Blob} de {e.Par}: {detalle}");
        AlFallar?.Invoke(e.Blob, e.Par, resultado, detalle);
    }

    // -----------------------------------------------------------------------------------------------------
    // BLOB_DONE (en cualquier sentido)
    // -----------------------------------------------------------------------------------------------------

    private void AlLlegarFin(IdJugador origen, MsjBlobFin fin)
    {
        if (_salientes.TryGetValue((origen, fin.Blob), out var s))
        {
            QuitarSaliente(s);
            Anotar(new EstadoTransferencia(s.Blob, s.Par, false, s.Tam, s.NumTrozos, s.Enviados, true, fin.Resultado));
            if (fin.Resultado == ResultadoBlob.Completo)
            {
                Registro.Info(Comp, "BLOB_ENTREGADO", $"{fin.Blob} entregado a {origen} ({s.Tam} bytes, {s.Enviados} trozos enviados).");
                AlEntregar?.Invoke(fin.Blob, origen);
            }
            else
            {
                Registro.Aviso(Comp, "BLOB_FALLIDO", $"{fin.Blob} a {origen}: {fin.Resultado}. {fin.Detalle}");
                AlFallar?.Invoke(fin.Blob, origen, fin.Resultado, fin.Detalle);
            }

            return;
        }

        if (_entrantes.TryGetValue(fin.Blob, out var e) && e.Par == origen)
        {
            // El que lo tenia dice que no puede seguir (NoDisponible, Cancelado...). Un «Completo» aqui no tiene sentido.
            var resultado = fin.Resultado == ResultadoBlob.Completo ? ResultadoBlob.Cancelado : fin.Resultado;
            FallarEntrante(e, resultado, fin.Detalle, avisarAlPar: false);
        }
    }

    // -----------------------------------------------------------------------------------------------------
    // Comun
    // -----------------------------------------------------------------------------------------------------

    private void Rearmar(Saliente s, string siVence)
    {
        s.Plazo?.Cancelar();
        s.Plazo = Bucle.Programar(Tiempos.PlazoDeTrozo, () =>
        {
            if (_salientes.TryGetValue((s.Par, s.Blob), out var vivo) && ReferenceEquals(vivo, s))
                FallarSaliente(s, ResultadoBlob.Cancelado, $"Plazo agotado: {siVence}.", avisarAlPar: true);
        });
    }

    private void Rearmar(Entrante e, string siVence)
    {
        e.Plazo?.Cancelar();
        e.Plazo = Bucle.Programar(Tiempos.PlazoDeTrozo, () =>
        {
            if (_entrantes.TryGetValue(e.Blob, out var vivo) && ReferenceEquals(vivo, e))
                FallarEntrante(e, ResultadoBlob.Cancelado, $"Plazo agotado: {siVence} (lo recibido se conserva).", avisarAlPar: true);
        });
    }

    private void QuitarSaliente(Saliente s)
    {
        s.Plazo?.Cancelar();
        if (_salientes.TryGetValue((s.Par, s.Blob), out var vivo) && ReferenceEquals(vivo, s)) _salientes.Remove((s.Par, s.Blob));
    }

    private void QuitarEntrante(Entrante e)
    {
        e.Plazo?.Cancelar();
        e.Recepcion?.Dispose(); // cierra los ficheros SIN perder lo recibido
        if (_entrantes.TryGetValue(e.Blob, out var vivo) && ReferenceEquals(vivo, e)) _entrantes.Remove(e.Blob);
    }

    private void FallarSaliente(Saliente s, ResultadoBlob resultado, string detalle, bool avisarAlPar)
    {
        QuitarSaliente(s);
        Anotar(new EstadoTransferencia(s.Blob, s.Par, false, s.Tam, s.NumTrozos, s.Enviados, true, resultado));
        if (avisarAlPar) Mensajeria.EnviarA(s.Par, new MsjBlobFin(s.Blob, resultado, detalle));
        Registro.Aviso(Comp, "BLOB_FALLIDO", $"{s.Blob} a {s.Par}: {resultado}. {detalle}");
        AlFallar?.Invoke(s.Blob, s.Par, resultado, detalle);
    }

    private void FallarEntrante(Entrante e, ResultadoBlob resultado, string detalle, bool avisarAlPar)
    {
        var tam = e.Recepcion?.Tam ?? 0;
        var trozos = e.Recepcion?.NumTrozos ?? 0;
        var hechos = e.Recepcion?.TrozosRecibidos ?? 0;
        QuitarEntrante(e);
        Anotar(new EstadoTransferencia(e.Blob, e.Par, true, tam, trozos, hechos, true, resultado));
        if (avisarAlPar) Mensajeria.EnviarA(e.Par, new MsjBlobFin(e.Blob, resultado, detalle));
        Registro.Aviso(Comp, "BLOB_FALLIDO", $"{e.Blob} de {e.Par}: {resultado}. {detalle}");
        AlFallar?.Invoke(e.Blob, e.Par, resultado, detalle);
    }

    private void Anotar(EstadoTransferencia terminada)
    {
        _historial.Add(terminada);
        if (_historial.Count > MaxHistorial) _historial.RemoveAt(0);
    }
}
