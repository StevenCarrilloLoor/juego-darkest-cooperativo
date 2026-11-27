using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace DDCoop.App.Logica;

/// <summary>Un adaptador de red con su IPv4, tal como lo ofrece la App para escuchar.</summary>
public sealed record AdaptadorDeRed(string Nombre, string Descripcion, string Ipv4, bool Activo, bool EsZeroTier, bool EsBucle)
{
    public string Etiqueta => EsZeroTier ? $"ZeroTier · {Ipv4} ({Nombre})"
        : EsBucle ? $"Solo este PC · {Ipv4}"
        : $"{Nombre} · {Ipv4}";

    public override string ToString() => Etiqueta;
}

/// <summary>
/// Los adaptadores en los que puede escuchar el anfitrion. La red objetivo es ZeroTier: sus adaptadores van primero y
/// se recomiendan; luego los demas activos; el de bucle (127.0.0.1, solo este PC) al final. Solo LEE la
/// configuracion de red: no toca el cortafuegos ni abre nada.
/// </summary>
public static class Adaptadores
{
    public static IReadOnlyList<AdaptadorDeRed> Listar()
    {
        var lista = new List<AdaptadorDeRed>();
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                IPInterfaceProperties propiedades;
                try
                {
                    propiedades = ni.GetIPProperties();
                }
                catch (NetworkInformationException)
                {
                    continue;
                }

                foreach (var u in propiedades.UnicastAddresses)
                {
                    if (u.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                    var bucle = ni.NetworkInterfaceType == NetworkInterfaceType.Loopback || IPAddress.IsLoopback(u.Address);
                    lista.Add(new AdaptadorDeRed(ni.Name, ni.Description, u.Address.ToString(), ni.OperationalStatus == OperationalStatus.Up,
                        PareceZeroTier(ni.Name, ni.Description), bucle));
                }
            }
        }
        catch (NetworkInformationException)
        {
        }

        if (!lista.Any(a => a.EsBucle)) lista.Add(new AdaptadorDeRed("Bucle", "Solo este PC", "127.0.0.1", true, false, true));
        return Ordenar(lista);
    }

    /// <summary>Activos primero; dentro, ZeroTier, los demas y el bucle al final; inactivos fuera.</summary>
    public static IReadOnlyList<AdaptadorDeRed> Ordenar(IEnumerable<AdaptadorDeRed> adaptadores) =>
        adaptadores.Where(a => a.Activo)
            .OrderBy(a => a.EsZeroTier ? 0 : a.EsBucle ? 2 : 1)
            .ThenBy(a => a.Nombre, StringComparer.OrdinalIgnoreCase)
            .ThenBy(a => a.Ipv4, StringComparer.Ordinal)
            .ToArray();

    /// <summary>El que la App propone: el primero de ZeroTier; si no hay, el bucle (nunca uno cualquiera de la LAN
    /// sin que la persona lo elija).</summary>
    public static AdaptadorDeRed? Recomendado(IReadOnlyList<AdaptadorDeRed> ordenados) =>
        ordenados.FirstOrDefault(a => a.EsZeroTier) ?? ordenados.FirstOrDefault(a => a.EsBucle) ?? ordenados.FirstOrDefault();

    public static bool PareceZeroTier(string nombre, string descripcion) =>
        nombre.Contains("ZeroTier", StringComparison.OrdinalIgnoreCase) || descripcion.Contains("ZeroTier", StringComparison.OrdinalIgnoreCase);

    /// <summary>Lo que conviene saber del adaptador elegido, para una persona.</summary>
    public static string Consejo(AdaptadorDeRed? a) => a switch
    {
        null => "Elige un adaptador.",
        { EsZeroTier: true } => "Bien: tus amigos te verán por ZeroTier (tienen que estar en la misma red de ZeroTier).",
        { EsBucle: true } => "Solo este PC: sirve para probar con otra App en este mismo ordenador, no para amigos.",
        _ => "Este adaptador no es de ZeroTier: solo te verán quienes estén en tu misma red local. Para jugar por internet, usa ZeroTier.",
    };
}

/// <summary>
/// Comprobacion de puertos ANTES de escuchar (regla 3 de AGENTS.md: el dueno tiene proyectos en segundo plano). Solo
/// mira; no cierra ni restringe nada.
/// </summary>
public static class Puertos
{
    /// <summary>Puerto TCP del cooperativo por defecto.</summary>
    public const int PorDefecto = 34333;

    /// <summary>Puerto UDP que abre el propio juego sin Steam en todas las interfaces (la App no puede cerrarlo).</summary>
    public const int UdpDelJuego = 33333;

    public static IReadOnlyList<IPEndPoint> EscuchasTcp()
    {
        try
        {
            return IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners();
        }
        catch (NetworkInformationException)
        {
            return [];
        }
    }

    /// <summary>Por que no se puede escuchar en <c>ip:puerto</c> (otro programa ya lo usa), o null si esta libre.
    /// El puerto 0 (el sistema elige) siempre vale.</summary>
    public static string? ProblemaParaEscuchar(string ip, int puerto, IReadOnlyList<IPEndPoint>? escuchas = null)
    {
        if (puerto == 0) return null;
        if (!IPAddress.TryParse(ip, out var direccion)) return $"«{ip}» no es una dirección ip.";
        foreach (var e in escuchas ?? EscuchasTcp())
        {
            if (e.Port != puerto) continue;
            if (e.Address.Equals(direccion) || e.Address.Equals(IPAddress.Any) || e.Address.Equals(IPAddress.IPv6Any))
                return $"El puerto {puerto} ya lo usa otro programa ({e.Address}:{e.Port}). Elige otro puerto: la App no cierra nada.";
        }

        return null;
    }
}
