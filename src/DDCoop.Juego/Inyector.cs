using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;

namespace DDCoop.Juego;

/// <summary>
/// El "saltador" de dentro.py: llama a CUALQUIER funcion dentro de otro proceso (hasta 8 argumentos enteros o
/// punteros) y carga codigo gestionado (C#) dentro de el con hostfxr, sin compilar nada nativo.
///
/// Como: se escribe en el proceso un trozo de codigo maquina de 74 bytes (los MISMOS que dentro.py) que recibe un
/// puntero a un bloque {funcion, -, resultado, arg1..arg8}, coloca los argumentos segun la convencion x64 de
/// Windows, llama a la funcion y guarda el resultado de 64 bits. Con CreateRemoteThread(saltador, bloque) se llama
/// asi a lo que se quiera. Encima, <see cref="CargarAgente"/> mete el runtime de .NET con hostfxr y ejecuta un
/// metodo estatico [UnmanagedCallersOnly] del ensamblado del agente: asi hay C# corriendo DENTRO del juego.
///
/// OJO: lo llamado corre en un hilo NUEVO del proceso, no en su hilo principal. No llamar asi a funciones del
/// juego que toquen su estado (para eso: eventos de SDL con <see cref="EntradaSdl"/>, o el gancho del agente).
/// </summary>
public sealed class Inyector : IDisposable
{
    /// <summary>Los 74 bytes del saltador, identicos a dentro.SALTADOR. rcx = bloque; bloque +0 funcion,
    /// +0x10 resultado, +0x18.. ocho argumentos de 8 bytes.</summary>
    public static readonly byte[] Saltador = Convert.FromHexString(
        "53" +            // push rbx
        "4883EC50" +      // sub rsp, 0x50
        "4889CB" +        // mov rbx, rcx
        "488B4338" +      // mov rax, [rbx+0x38]   arg 5
        "4889442420" +    // mov [rsp+0x20], rax
        "488B4340" +      // mov rax, [rbx+0x40]   arg 6
        "4889442428" +    // mov [rsp+0x28], rax
        "488B4348" +      // mov rax, [rbx+0x48]   arg 7
        "4889442430" +    // mov [rsp+0x30], rax
        "488B4350" +      // mov rax, [rbx+0x50]   arg 8
        "4889442438" +    // mov [rsp+0x38], rax
        "488B4B18" +      // mov rcx, [rbx+0x18]   arg 1
        "488B5320" +      // mov rdx, [rbx+0x20]   arg 2
        "4C8B4328" +      // mov r8,  [rbx+0x28]   arg 3
        "4C8B4B30" +      // mov r9,  [rbx+0x30]   arg 4
        "FF13" +          // call qword ptr [rbx]
        "48894310" +      // mov [rbx+0x10], rax   resultado de 64 bits
        "31C0" +          // xor eax, eax
        "4883C450" +      // add rsp, 0x50
        "5B" +            // pop rbx
        "C3");            // ret

    private const ulong Sentinela = 0xDEADBEEFDEADBEEF;
    private const int HdtCargarYObtenerPuntero = 5;                 // hdt_load_assembly_and_get_function_pointer
    private static readonly long SoloLlamadoresNoGestionados = -1;  // UNMANAGEDCALLERSONLY_METHOD = (const char_t*)-1
    private static readonly string HostFxr = @"C:\Program Files\dotnet\host\fxr";

    /// <summary>Tipo de entrada del agente gestionado (igual que dentro.TIPO_DE_ENTRADA).</summary>
    public const string TipoDeEntrada = "DDCoop.Agente.Entrada, DDCoop.Agente";

    private readonly nint _h;
    private readonly nint _codigo;
    private readonly nint _datos;
    private int _libre = 0x100;          // los primeros 0x100 bytes de datos son el bloque de llamada
    private nint _net;                   // delegado load_assembly_and_get_function_pointer, cacheado
    private bool _cerrado;

    public uint Pid { get; }

    public Inyector(uint pid)
    {
        Pid = pid;
        _h = Nativo.OpenProcess(Nativo.AccesoInyeccion, false, pid);
        if (_h == 0) throw new FalloNativo($"no puedo abrir el proceso {pid} (error {Marshal.GetLastWin32Error()})");
        _codigo = Nativo.VirtualAllocEx(_h, 0, 4096, Nativo.MemReservarConfirmar, Nativo.PaginaLecturaEscritura);
        _datos = Nativo.VirtualAllocEx(_h, 0, 65536, Nativo.MemReservarConfirmar, Nativo.PaginaLecturaEscritura);
        if (_codigo == 0 || _datos == 0) throw new FalloNativo("no puedo reservar memoria en el proceso");
        Escribir(_codigo, Saltador);
        if (!Nativo.VirtualProtectEx(_h, _codigo, (nuint)4096, Nativo.PaginaEjecutarLeer, out _))
            throw new FalloNativo("no puedo hacer ejecutable el saltador");
    }

    // ---- memoria ----
    private void Escribir(nint direccion, byte[] datos)
    {
        if (!Nativo.WriteProcessMemory(_h, direccion, datos, (nuint)datos.Length, out _))
            throw new FalloNativo($"no puedo escribir en {direccion:x} (error {Marshal.GetLastWin32Error()})");
    }

    private byte[] Leer(nint direccion, int n)
    {
        byte[] b = new byte[n];
        if (!Nativo.ReadProcessMemory(_h, direccion, b, (nuint)n, out nuint leidos) || (int)leidos != n)
            throw new FalloNativo($"no puedo leer en {direccion:x} (error {Marshal.GetLastWin32Error()})");
        return b;
    }

    public ulong LeerU64(nint direccion) => BinaryPrimitives.ReadUInt64LittleEndian(Leer(direccion, 8));

    /// <summary>Lee n bytes de la memoria del proceso en esa direccion ABSOLUTA (para comprobar resultados).</summary>
    public byte[] LeerBytes(nint direccion, int n) => Leer(direccion, n);

    /// <summary>Copia unos bytes a la zona de datos del proceso y devuelve su direccion (alineada). Zona circular.</summary>
    public nint Guardar(ReadOnlySpan<byte> datos)
    {
        if (_libre + datos.Length + 8 > 65536) _libre = 0x100;
        nint direccion = _datos + _libre;
        Escribir(direccion, datos.ToArray());
        _libre += (datos.Length + 15) & ~7;
        return direccion;
    }

    /// <summary>Cadena UTF-16 terminada en cero dentro del proceso (lo que esperan Win32 y hostfxr).</summary>
    public nint Texto(string cadena)
    {
        byte[] b = Encoding.Unicode.GetBytes(cadena + "\0");
        return Guardar(b);
    }

    /// <summary>Ocho bytes a cero para recibir un resultado por puntero (parametro de salida).</summary>
    public nint Hueco() => Guardar(new byte[8]);

    // ---- llamadas ----
    /// <summary>Plazo de una llamada dentro del proceso (el mismo que dentro.py: 60 s).</summary>
    public const int PlazoMs = 60000;

    /// <summary>funcion(*args) dentro del proceso; devuelve el resultado de 64 bits. Hasta 8 argumentos enteros o
    /// punteros. Un solo metodo (sin sobrecarga de plazo) para que `Llamar(f, 0)` trate el 0 como ARGUMENTO.</summary>
    public ulong Llamar(nint funcion, params long[] args)
    {
        if (args.Length > 8) throw new ArgumentException("como mucho ocho argumentos");
        Span<byte> bloque = stackalloc byte[88];               // funcion, 0, sentinela, 8 argumentos
        BinaryPrimitives.WriteUInt64LittleEndian(bloque[0..], (ulong)funcion);
        BinaryPrimitives.WriteUInt64LittleEndian(bloque[8..], 0);
        BinaryPrimitives.WriteUInt64LittleEndian(bloque[16..], Sentinela);
        for (int i = 0; i < 8; i++)
            BinaryPrimitives.WriteUInt64LittleEndian(bloque[(24 + 8 * i)..], (ulong)(i < args.Length ? args[i] : 0L));
        Escribir(_datos, bloque.ToArray());
        nint hilo = Nativo.CreateRemoteThread(_h, 0, 0, _codigo, _datos, 0, 0);
        if (hilo == 0) throw new FalloNativo($"no puedo crear el hilo (error {Marshal.GetLastWin32Error()})");
        try
        {
            if (Nativo.WaitForSingleObject(hilo, PlazoMs) != 0)
                throw new TimeoutException($"la llamada no termino en {PlazoMs} ms");
        }
        finally { Nativo.CloseHandle(hilo); }
        ulong resultado = LeerU64(_datos + 0x10);
        if (resultado == Sentinela)
            throw new FalloNativo("la llamada no devolvio (el hilo murio antes de guardar el resultado)");
        return resultado;
    }

    /// <summary>(base, ruta) de un modulo ya cargado en el proceso, o null. Equivale a dentro.modulo.</summary>
    public (nint baseModulo, string ruta)? Modulo(string nombre)
    {
        nint[] tabla = new nint[2048];
        if (!Nativo.EnumProcessModulesEx(_h, tabla, (uint)(tabla.Length * nint.Size), out uint necesario, 3))
            return null;
        int cuantos = (int)(necesario / (uint)nint.Size);
        var texto = new StringBuilder(1024);
        for (int i = 0; i < cuantos && i < tabla.Length; i++)
        {
            texto.Clear();
            Nativo.GetModuleFileNameExW(_h, tabla[i], texto, 1024);
            string ruta = texto.ToString();
            if (ruta.EndsWith("\\" + nombre, StringComparison.OrdinalIgnoreCase)) return (tabla[i], ruta);
        }
        return null;
    }

    /// <summary>Nombres de los modulos ya cargados en el proceso (ruta completa de cada uno).</summary>
    public IReadOnlyList<string> Modulos()
    {
        nint[] tabla = new nint[2048];
        var salida = new List<string>();
        if (!Nativo.EnumProcessModulesEx(_h, tabla, (uint)(tabla.Length * nint.Size), out uint necesario, 3)) return salida;
        int cuantos = (int)(necesario / (uint)nint.Size);
        var texto = new StringBuilder(1024);
        for (int i = 0; i < cuantos && i < tabla.Length; i++)
        {
            texto.Clear();
            Nativo.GetModuleFileNameExW(_h, tabla[i], texto, 1024);
            salida.Add(texto.ToString());
        }
        return salida;
    }

    /// <summary>{nombre: RVA} de las exportaciones de una DLL ya cargada en el proceso (leidas de su fichero).</summary>
    public Dictionary<string, uint> Exportaciones(string nombreDll)
    {
        var m = Modulo(nombreDll) ?? throw new FalloNativo("el proceso no tiene cargado " + nombreDll);
        return Pe.Exportaciones(m.ruta);
    }

    /// <summary>Direccion ABSOLUTA, dentro del proceso, de una funcion exportada por una DLL ya cargada.</summary>
    public nint Exportada(string nombreDll, string funcion)
    {
        var m = Modulo(nombreDll) ?? throw new FalloNativo("el proceso no tiene cargado " + nombreDll);
        var exp = Pe.Exportaciones(m.ruta);
        if (!exp.TryGetValue(funcion, out uint rva)) throw new FalloNativo($"{nombreDll} no exporta {funcion}");
        return m.baseModulo + (nint)rva;
    }

    /// <summary>Carga una DLL en el proceso con LoadLibraryW (si no la tiene ya). Devuelve su base.</summary>
    public nint CargarDll(string ruta)
    {
        var ya = Modulo(Path.GetFileName(ruta));
        if (ya != null) return ya.Value.baseModulo;
        ulong baseDll = Llamar(Exportada("kernel32.dll", "LoadLibraryW"), (long)Texto(ruta));
        if (baseDll == 0) throw new FalloNativo("LoadLibraryW no pudo cargar " + ruta);
        return (nint)baseDll;
    }

    // ---- .NET dentro del proceso ----
    /// <summary>
    /// Arranca (una vez) el runtime de .NET dentro del proceso con hostfxr y llama a `tipo.metodo(IntPtr)` del
    /// ensamblado `dll` (metodo estatico [UnmanagedCallersOnly] que recibe un puntero a una cadena UTF-16 y
    /// devuelve int). `tipo` va con el nombre del ensamblado: "Espacio.Clase, Ensamblado". Misma secuencia que
    /// dentro.cargar_net: initialize_for_runtime_config, get_runtime_delegate (tipo 5),
    /// load_assembly_and_get_function_pointer (UNMANAGEDCALLERSONLY), llamada, close.
    /// </summary>
    public int CargarNet(string dll, string tipo, string metodo, string argumentoTexto = "")
    {
        dll = Path.GetFullPath(dll);
        string config = dll[..^4] + ".runtimeconfig.json";
        if (!File.Exists(config))
            throw new FalloNativo("falta " + config + " (el proyecto necesita <EnableDynamicLoading>true)");
        if (_net == 0)
        {
            string version = Directory.GetDirectories(HostFxr).Select(Path.GetFileName)
                .Where(v => v != null).OrderBy(v => Version.Parse(v!)).Last()!;
            CargarDll(Path.Combine(HostFxr, version, "hostfxr.dll"));
            nint manejador = Hueco();
            uint codigo = (uint)Llamar(Exportada("hostfxr.dll", "hostfxr_initialize_for_runtime_config"),
                (long)Texto(config), 0, (long)manejador);
            if (codigo is not (0 or 1 or 2))     // Success, HostAlreadyInitialized, DifferentRuntimeProperties
                throw new FalloNativo($"hostfxr_initialize_for_runtime_config devolvio 0x{codigo:X8}");
            nint cargador = Hueco();
            codigo = (uint)Llamar(Exportada("hostfxr.dll", "hostfxr_get_runtime_delegate"),
                (long)LeerU64(manejador), HdtCargarYObtenerPuntero, (long)cargador);
            if (codigo != 0) throw new FalloNativo($"hostfxr_get_runtime_delegate devolvio 0x{codigo:X8}");
            _net = (nint)LeerU64(cargador);
            Llamar(Exportada("hostfxr.dll", "hostfxr_close"), (long)LeerU64(manejador));
        }
        nint entrada = Hueco();
        uint codigo2 = (uint)Llamar(_net, (long)Texto(dll), (long)Texto(tipo), (long)Texto(metodo),
            SoloLlamadoresNoGestionados, 0, (long)entrada);
        if (codigo2 != 0) throw new FalloNativo($"no pude obtener {tipo}.{metodo}: 0x{codigo2:X8}");
        ulong resultado = Llamar((nint)LeerU64(entrada), (long)Texto(argumentoTexto)) & 0xFFFFFFFF;
        return (resultado & 0x80000000) != 0 ? (int)(resultado - (1UL << 32)) : (int)resultado;
    }

    /// <summary>
    /// Carga el agente gestionado (DDCoop.Agente) dentro del proceso y lo arranca con su tuberia y su registro.
    /// Devuelve lo que devuelve Entrada.Iniciar: 1 arrancado con gancho, 2 sin gancho, 3 ya estaba, negativo si fallo.
    /// `configuracion` = mas opciones de Entrada.Iniciar, `clave=valor;clave=valor` (donde estan los generadores de
    /// azar y el foco fijo: <see cref="Compilacion.ConfiguracionDelAgente"/>); solo valen en el PRIMER arranque.
    /// </summary>
    public int CargarAgente(string dllAgente, string tuberia, string? registro = null, string? configuracion = null)
    {
        string arg = "tuberia=" + tuberia + (registro != null ? ";registro=" + registro : "") +
            (string.IsNullOrEmpty(configuracion) ? "" : ";" + configuracion);
        return CargarNet(dllAgente, TipoDeEntrada, "Iniciar", arg);
    }

    public void Dispose()
    {
        if (_cerrado) return;
        _cerrado = true;
        // La memoria reservada se libera; si se ha cargado el runtime de .NET en el proceso, este puede guardar
        // punteros a _datos: en ese caso NO se libera (como dentro.cerrar, que solo cierra el handle).
        if (_net == 0)
        {
            if (_codigo != 0) Nativo.VirtualFreeEx(_h, _codigo, 0, Nativo.MemLiberar);
            if (_datos != 0) Nativo.VirtualFreeEx(_h, _datos, 0, Nativo.MemLiberar);
        }
        if (_h != 0) Nativo.CloseHandle(_h);
    }
}
