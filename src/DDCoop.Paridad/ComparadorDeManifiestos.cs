namespace DDCoop.Paridad;

/// <summary>
/// Compara lo que tiene el Guardian (<c>esperado</c>) con lo que trae un aspirante (<c>obtenido</c>) y lo cuenta
/// en frases que se le pueden ensenar a una persona. Pura y barata (sin E/S): se llama desde el bucle.
///
/// QUE MANDA [DECISION, ARQUITECTURA-v2 3.6 y 3.7]: la partida que se juega es la del GUARDIAN (se trasplanta
/// entera a todos), asi que la pregunta es «¿puede la INSTALACION del aspirante jugar la partida del Guardian
/// igual que el?»:
///   1. mismo ejecutable (SHA-256; la variante y la compilacion se explican aparte para que se entienda el porque);
///   2. mismos DLC instalados (carpetas de <c>dlc\</c>), en los dos sentidos;
///   3. cada mod que la partida del Guardian tiene ACTIVO, instalado en el aspirante con el MISMO contenido.
///      Con eso el conjunto resuelto es identico por construccion (mismos ficheros, mismo orden).
/// Lo que el aspirante tenga instalado de mas y no este activo en la partida del Guardian no cuenta.
///
/// Si el aspirante TAMBIEN tiene una partida (viene de otra sesion, o es una revalidacion tras el trasplante),
/// se compara ademas lo que declaran las dos partidas: DLC activos, mods activos de mas, orden, listas, conjunto
/// resuelto y versiones de los ficheros. Con <see cref="ModoDeListas.AvisarSiOverlayIgual"/> las diferencias de
/// LISTAS solo avisan si el conjunto resuelto es identico.
///
/// El veredicto trae primero lo que bloquea. <c>Ok</c> = nada bloquea.
/// </summary>
public static class ComparadorDeManifiestos
{
    public static MsjVeredictoParidad Comparar(MsjManifiestoParidad esperado, MsjManifiestoParidad obtenido, PoliticaParidad? politica = null)
    {
        ArgumentNullException.ThrowIfNull(esperado);
        ArgumentNullException.ThrowIfNull(obtenido);
        politica ??= PoliticaParidad.PorDefecto;

        // Las huellas totales se RECALCULAN: la que viene declarada no se cree.
        var huellaEsperada = HuellasDeParidad.Total(esperado);
        var huellaObtenida = HuellasDeParidad.Total(obtenido);
        if (huellaEsperada == huellaObtenida) return new MsjVeredictoParidad(true, huellaEsperada, huellaObtenida, [], 0);

        var d = new List<DiferenciaParidad>();
        if (politica.CompararEjecutable) CompararEjecutable(esperado, obtenido, d);
        CompararDlcInstalados(esperado, obtenido, d);
        CompararModsDeLaPartida(esperado, obtenido, d);
        if (TienePartida(esperado) && TienePartida(obtenido)) CompararPartidas(esperado, obtenido, politica, d);
        foreach (var carpeta in obtenido.InformeNoAscii.Except(esperado.InformeNoAscii, StringComparer.Ordinal))
            d.Add(new DiferenciaParidad(ClaseDiferencia.NombreNoAscii, GravedadDiferencia.Aviso, carpeta, "", carpeta,
                $"La carpeta de mod «{Tras(carpeta, '|')}» tiene caracteres que no son ASCII en el nombre: el juego la ignora sin avisar.",
                RemedioParidad.RenombrarCarpeta));

        // Lo que bloquea, primero; dentro de cada grupo, en el orden en que se fue encontrando (estable).
        var ordenadas = d.OrderByDescending(x => x.Gravedad).ToList();
        var ok = ordenadas.All(x => x.Gravedad != GravedadDiferencia.Bloquea);
        var tope = Math.Max(1, politica.MaxDiferencias);
        var omitidas = Math.Max(0, ordenadas.Count - tope);
        if (omitidas > 0) ordenadas.RemoveRange(tope, omitidas);
        return new MsjVeredictoParidad(ok, huellaEsperada, huellaObtenida, ordenadas, (uint)omitidas);
    }

    /// <summary>True si el manifiesto trae lo que declara una partida (y no solo lo instalado en la maquina).</summary>
    public static bool TienePartida(MsjManifiestoParidad m) =>
        m.VersionesPersist.Count > 0 || m.DlcEnPartida.Count > 0 || m.Mods.Any(x => x.Activo || x.Orden >= 0);

    // -----------------------------------------------------------------------------------------------------

    private static void CompararEjecutable(MsjManifiestoParidad e, MsjManifiestoParidad o, List<DiferenciaParidad> d)
    {
        var mismoExe = e.ExeSha256 == o.ExeSha256;
        if (!mismoExe)
        {
            if (o.ExeSha256.EsVacia)
                d.Add(new DiferenciaParidad(ClaseDiferencia.Ejecutable, GravedadDiferencia.Bloquea, "Darkest.exe", Corta(e.ExeSha256), "(sin ejecutable)",
                    "No se ha encontrado el ejecutable del juego en tu maquina, asi que no se puede comprobar que sea el mismo que el del Guardian.",
                    RemedioParidad.ActualizarJuego));
            else if (e.ExeSha256.EsVacia)
                d.Add(new DiferenciaParidad(ClaseDiferencia.Ejecutable, GravedadDiferencia.Aviso, "Darkest.exe", "(sin ejecutable)", Corta(o.ExeSha256),
                    "El Guardian no tiene el juego en su maquina (demonio sin juego): no se ha podido comparar el ejecutable.",
                    RemedioParidad.Ninguno));
            else
                d.Add(new DiferenciaParidad(ClaseDiferencia.Ejecutable, GravedadDiferencia.Bloquea, "Darkest.exe", Corta(e.ExeSha256), Corta(o.ExeSha256),
                    $"El ejecutable del juego no es el mismo que el del Guardian (el suyo empieza por {Corta(e.ExeSha256)} y el tuyo por {Corta(o.ExeSha256)}). Los dos teneis que usar exactamente la misma version del juego.",
                    RemedioParidad.ActualizarJuego));
        }

        if (e.Variante.Length > 0 && o.Variante.Length > 0 && !string.Equals(e.Variante, o.Variante, StringComparison.Ordinal))
            d.Add(new DiferenciaParidad(ClaseDiferencia.Variante, GravedadDiferencia.Bloquea, "variante", e.Variante, o.Variante,
                $"El Guardian juega con el ejecutable de la carpeta «{e.Variante}» y tu con el de «{o.Variante}»: son compilaciones distintas del juego.",
                RemedioParidad.ActualizarJuego));

        if (e.BuildId.Length > 0 && o.BuildId.Length > 0 && !string.Equals(e.BuildId, o.BuildId, StringComparison.Ordinal))
            d.Add(new DiferenciaParidad(ClaseDiferencia.Compilacion, mismoExe ? GravedadDiferencia.Aviso : GravedadDiferencia.Bloquea,
                "compilacion", e.BuildId, o.BuildId,
                mismoExe
                    ? $"Steam dice que el Guardian tiene la compilacion {e.BuildId} del juego y tu la {o.BuildId}, pero el ejecutable es identico."
                    : $"El Guardian tiene la compilacion {e.BuildId} del juego y tu la {o.BuildId}: uno de los dos tiene que actualizar.",
                RemedioParidad.ActualizarJuego));
    }

    private static void CompararDlcInstalados(MsjManifiestoParidad e, MsjManifiestoParidad o, List<DiferenciaParidad> d)
    {
        foreach (var dlc in e.CarpetasDlc.Except(o.CarpetasDlc, StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal))
            d.Add(new DiferenciaParidad(ClaseDiferencia.DlcCarpeta, GravedadDiferencia.Bloquea, dlc, "instalado", "no instalado",
                $"Te falta el DLC «{dlc}», que el Guardian tiene instalado.", RemedioParidad.IgualarDlc));
        foreach (var dlc in o.CarpetasDlc.Except(e.CarpetasDlc, StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal))
            d.Add(new DiferenciaParidad(ClaseDiferencia.DlcCarpeta, GravedadDiferencia.Bloquea, dlc, "no instalado", "instalado",
                $"Tienes instalado el DLC «{dlc}» y el Guardian no: con contenidos distintos las dos maquinas no simulan igual.", RemedioParidad.IgualarDlc));
    }

    /// <summary>Cada mod ACTIVO en la partida del Guardian tiene que estar instalado en el aspirante, igual.</summary>
    private static void CompararModsDeLaPartida(MsjManifiestoParidad e, MsjManifiestoParidad o, List<DiferenciaParidad> d)
    {
        var suyos = new Dictionary<(string, string), ModDeclarado>();
        foreach (var m in o.Mods) suyos.TryAdd((m.Origen, m.NombreEnPartida), m);
        foreach (var m in e.Mods.Where(x => x.Activo).OrderBy(x => x.OrdenActivo))
        {
            var nombre = Nombre(m);
            if (m.HuellaContenido.EsVacia)
            {
                d.Add(new DiferenciaParidad(ClaseDiferencia.ModFalta, GravedadDiferencia.Bloquea, nombre, "activo pero no instalado", "",
                    $"La partida del Guardian tiene activo el mod «{nombre}», pero el propio Guardian no lo tiene instalado: tiene que instalarlo o desactivarlo.",
                    RemedioParidad.Ninguno));
                continue;
            }

            if (!suyos.TryGetValue((m.Origen, m.NombreEnPartida), out var suyo) || suyo.HuellaContenido.EsVacia)
            {
                d.Add(new DiferenciaParidad(ClaseDiferencia.ModFalta, GravedadDiferencia.Bloquea, nombre,
                    $"{m.NumFicheros} ficheros, {m.Bytes} bytes", "no instalado",
                    $"Te falta el mod «{nombre}», que la partida tiene activo ({(m.Origen == "Steam" ? "de Workshop" : "de la carpeta mods")}).",
                    RemedioParidad.InstalarMod));
                continue;
            }

            if (suyo.HuellaContenido != m.HuellaContenido)
                d.Add(new DiferenciaParidad(ClaseDiferencia.ModContenido, GravedadDiferencia.Bloquea, nombre,
                    $"{m.NumFicheros} ficheros, {m.Bytes} bytes", $"{suyo.NumFicheros} ficheros, {suyo.Bytes} bytes",
                    $"Tu copia del mod «{nombre}» no es igual que la del Guardian (otra version, o ficheros cambiados): la suya tiene {m.NumFicheros} ficheros y {m.Bytes} bytes, y la tuya {suyo.NumFicheros} ficheros y {suyo.Bytes} bytes.",
                    RemedioParidad.IgualarContenidoDeMod));
        }
    }

    /// <summary>Las dos maquinas traen partida: se compara tambien lo que las partidas declaran.</summary>
    private static void CompararPartidas(MsjManifiestoParidad e, MsjManifiestoParidad o, PoliticaParidad politica, List<DiferenciaParidad> d)
    {
        foreach (var dlc in e.DlcEnPartida.Except(o.DlcEnPartida, StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal))
            d.Add(new DiferenciaParidad(ClaseDiferencia.DlcEnPartida, GravedadDiferencia.Bloquea, dlc, "activo", "inactivo",
                $"La partida del Guardian tiene activo el DLC «{dlc}» y la tuya no.", RemedioParidad.IgualarDlc));
        foreach (var dlc in o.DlcEnPartida.Except(e.DlcEnPartida, StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal))
            d.Add(new DiferenciaParidad(ClaseDiferencia.DlcEnPartida, GravedadDiferencia.Bloquea, dlc, "inactivo", "activo",
                $"Tu partida tiene activo el DLC «{dlc}» y la del Guardian no.", RemedioParidad.IgualarDlc));
        foreach (var dlc in e.DlcPresentados.Except(o.DlcPresentados, StringComparer.Ordinal).Concat(o.DlcPresentados.Except(e.DlcPresentados, StringComparer.Ordinal))
                     .Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal))
            d.Add(new DiferenciaParidad(ClaseDiferencia.DlcPresentado, GravedadDiferencia.Aviso, dlc, "", "",
                $"El DLC «{dlc}» se ha presentado en una de las dos partidas y en la otra no (no cambia el juego).", RemedioParidad.Ninguno));

        // Listas: si el conjunto resuelto es identico y la politica lo permite, las diferencias de lista solo avisan.
        var overlayIgual = e.HuellaOverlayEfectivo == o.HuellaOverlayEfectivo;
        var gravedad = politica.Listas == ModoDeListas.BloquearSiempre || !overlayIgual ? GravedadDiferencia.Bloquea : GravedadDiferencia.Aviso;
        var activosSuyos = e.Mods.Where(x => x.Activo).OrderBy(x => x.OrdenActivo).ToArray();
        var activosMios = o.Mods.Where(x => x.Activo).OrderBy(x => x.OrdenActivo).ToArray();
        var clavesSuyas = activosSuyos.Select(Clave).ToHashSet();
        var huboEspecifica = d.Any(x => x.Clase is ClaseDiferencia.ModFalta or ClaseDiferencia.ModContenido);

        foreach (var sobra in activosMios.Where(x => !clavesSuyas.Contains(Clave(x))))
        {
            huboEspecifica = true;
            d.Add(new DiferenciaParidad(ClaseDiferencia.ModSobra, gravedad, Nombre(sobra), "inactivo", "activo",
                $"Tu partida tiene activo el mod «{Nombre(sobra)}», que la del Guardian no usa.", RemedioParidad.DesactivarSobrante));
        }

        if (e.HuellaListaAplicada != o.HuellaListaAplicada)
        {
            // Mismos mods en otro orden: se dice la primera posicion que difiere. (Un manifiesto incoherente, con la
            // huella de lista distinta y las listas iguales, cae en el caso generico de abajo: aqui nada lanza.)
            var i = clavesSuyas.SetEquals(activosMios.Select(Clave)) && activosSuyos.Length == activosMios.Length
                ? Array.FindIndex(Enumerable.Range(0, activosSuyos.Length).ToArray(), k => Clave(activosSuyos[k]) != Clave(activosMios[k]))
                : -1;
            if (i >= 0)
            {
                huboEspecifica = true;
                d.Add(new DiferenciaParidad(ClaseDiferencia.ModOrden, gravedad, Nombre(activosSuyos[i]),
                    $"posicion {i + 1}: {Nombre(activosSuyos[i])}", $"posicion {i + 1}: {Nombre(activosMios[i])}",
                    $"El orden de los mods no coincide: en la posicion {i + 1} el Guardian tiene «{Nombre(activosSuyos[i])}» y tu «{Nombre(activosMios[i])}»." +
                    (overlayIgual ? " (El resultado es el mismo: ninguno de los dos pisa ficheros del otro.)" : ""),
                    RemedioParidad.CopiarOrdenDelGuardian));
            }
            else if (!huboEspecifica)
            {
                d.Add(new DiferenciaParidad(ClaseDiferencia.ListaAplicada, gravedad, "mods activos", Corta(e.HuellaListaAplicada), Corta(o.HuellaListaAplicada),
                    "La lista de mods activos de tu partida no es la misma que la del Guardian.", RemedioParidad.CopiarOrdenDelGuardian));
            }
        }

        if (e.HuellaListaPersistente != o.HuellaListaPersistente)
            d.Add(new DiferenciaParidad(ClaseDiferencia.ListaPersistente, GravedadDiferencia.Aviso, "lista de mods", Corta(e.HuellaListaPersistente),
                Corta(o.HuellaListaPersistente),
                "La lista completa de mods de tu partida (contando los desactivados) no es la misma, o no esta en el mismo orden, que la del Guardian.",
                RemedioParidad.CopiarOrdenDelGuardian));

        if (!overlayIgual && !huboEspecifica)
            d.Add(new DiferenciaParidad(ClaseDiferencia.OverlayEfectivo, GravedadDiferencia.Bloquea, "ficheros de mods", Corta(e.HuellaOverlayEfectivo),
                Corta(o.HuellaOverlayEfectivo),
                "Los ficheros de mods que acaba cargando tu juego no son los mismos que los del Guardian, aunque las listas se parezcan.",
                RemedioParidad.IgualarContenidoDeMod));

        var versionesSuyas = e.VersionesPersist.GroupBy(v => v.Fichero, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First().Version, StringComparer.Ordinal);
        foreach (var mia in o.VersionesPersist.OrderBy(v => v.Fichero, StringComparer.Ordinal))
            if (versionesSuyas.TryGetValue(mia.Fichero, out var suya) && suya != mia.Version)
                d.Add(new DiferenciaParidad(ClaseDiferencia.VersionPersist, GravedadDiferencia.Aviso, mia.Fichero, suya.ToString(), mia.Version.ToString(),
                    $"El fichero de partida «{mia.Fichero}» es de la version {suya} en el Guardian y de la {mia.Version} en tu maquina: las partidas las escribieron versiones distintas del juego.",
                    RemedioParidad.ActualizarJuego));
    }

    private static (string, string) Clave(ModDeclarado m) => (m.Origen, m.NombreEnPartida);
    private static string Nombre(ModDeclarado m) => string.IsNullOrWhiteSpace(m.Titulo) ? m.NombreEnPartida : m.Titulo.Trim();
    private static string Corta(Huella256 h) => h.EsVacia ? "(vacia)" : h.AHex()[..12];
    private static string Tras(string texto, char separador) => texto[(texto.IndexOf(separador) + 1)..];
}
