<#
mutantes-app.ps1 - MUTACION DIRIGIDA de lo nuevo de la App del 20-oct-2026 (una sola App por carpeta de datos, el instalador
llamado desde el lanzador y los nombres de los DLC). SIN JUEGO.

Que hace: para cada mutante, guarda los bytes del fichero, le aplica UN cambio de texto (tiene que estar exactamente una vez),
compila las pruebas de la App (dotnet build de tests\DDCoop.App.Pruebas, que recompila App.Logica y la App), corre las pruebas
nuevas (InstanciaUnicaPruebas e InstalacionDesdeElLanzadorPruebas) y apunta si alguna FALLA (mutante muerto) o todas pasan
(sobrevive: falta una prueba). Despues RESTAURA el fichero byte a byte y comprueba su SHA-256. Al acabar recompila la solucion
entera con --no-incremental (restaurar con la fecha nueva no basta para fiarse: trampa 13 de AGENTS.md).
Uso:  powershell -NoProfile -ExecutionPolicy Bypass -File herramientas\lanzador\mutantes-app.ps1
Sale con 0 si todos los mutantes mueren y todo queda como estaba. Este fichero va en ASCII a proposito (PowerShell 5.1).
#>
# 'Continue' y no 'Stop': PowerShell 5.1 convierte en error lo que un programa escribe en su salida de errores con 2>&1 (dotnet test
# escribe ahi el [FAIL] de cada prueba) y con 'Stop' cortaba el guion a la mitad (MEDIDO 20-oct-2026 18:39; el fichero si se restauro).
$ErrorActionPreference = 'Continue'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'; $env:DOTNET_NOLOGO = '1'
$aqui = Split-Path -Parent $MyInvocation.MyCommand.Path
$proyecto = Split-Path -Parent (Split-Path -Parent $aqui)
$src = Join-Path $proyecto 'src'
$pruebas = Join-Path $src 'tests\DDCoop.App.Pruebas\DDCoop.App.Pruebas.csproj'
$filtro = 'FullyQualifiedName~InstanciaUnicaPruebas|FullyQualifiedName~InstalacionDesdeElLanzadorPruebas'
function Decir([string]$t) { Write-Host $t }

$lista = @(
    @{ N = 'A1 una sola App: la segunda tambien entra'; F = 'DDCoop.App.Logica\InstanciaUnica.cs'; De = 'if (!mio)'; A = 'if (false)' },
    @{ N = 'A2 contrato con el lanzador: sin mayusculas'; F = 'DDCoop.App.Logica\InstanciaUnica.cs'; De = 'Path.TrimEndingDirectorySeparator(Path.GetFullPath(carpetaDeDatos)).ToUpperInvariant();'; A = 'Path.TrimEndingDirectorySeparator(Path.GetFullPath(carpetaDeDatos));' },
    @{ N = 'A3 la App de verdad toma un cerrojo suyo (no ve a la otra)'; F = 'DDCoop.App\Program.cs'; De = 'using var unica = InstanciaUnica.Tomar(carpetas.Base);'; A = 'using var unica = InstanciaUnica.Tomar(carpetas.Base + "-" + Environment.ProcessId);' },
    @{ N = 'A4 la primera no atiende el aviso'; F = 'DDCoop.App.Logica\InstanciaUnica.cs'; De = 'if (Volatile.Read(ref _cerrada) == 0) AlPedirQueSeVea?.Invoke();'; A = '{ }' },
    @{ N = 'A5 desde el lanzador no se cambia nada'; F = 'DDCoop.App.Logica\InstalacionDelAmigo.cs'; De = 'if (!o.DesdeElLanzador) return i;'; A = 'return i;' },
    @{ N = 'A6 sin cambiar el volver a descomprimir'; F = 'DDCoop.App.Logica\InstalacionDelAmigo.cs'; De = 'texto.Replace(PreparacionDelJuego.VuelveADescomprimir, FaltaAlgoDelPaqueteParaElLanzador, StringComparison.Ordinal)'; A = 'texto' },
    @{ N = 'A7 desde el lanzador repite el Cuando lo arregles'; F = 'DDCoop.App.Logica\InstalacionDelAmigo.cs'; De = 'if (!i.DesdeElLanzador)'; A = 'if (true)' },
    @{ N = 'A8 DLC: la clave con su prefijo (nunca se encuentra)'; F = 'DDCoop.App.Logica\NombresDelJuego.cs'; De = 'nombres.TryAdd(clave[PrefijoDeContenido.Length..], texto.Trim());'; A = 'nombres.TryAdd(clave, texto.Trim());' },
    @{ N = 'A9 DLC: el ingles antes que su idioma'; F = 'DDCoop.App.Logica\NombresDelJuego.cs'; De = 'foreach (var (clave, texto) in a.Concat(b))'; A = 'foreach (var (clave, texto) in b.Concat(a))' }
)

Decir "=== mutantes-app.ps1 ($(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')): $($lista.Count) mutantes ==="
$muertos = 0; $malos = 0
foreach ($m in $lista) {
    $ruta = Join-Path $src $m.F
    $original = [IO.File]::ReadAllBytes($ruta)
    $hashAntes = (Get-FileHash -LiteralPath $ruta -Algorithm SHA256).Hash
    $texto = [Text.Encoding]::UTF8.GetString($original)
    $veces = ([regex]::Matches($texto, [regex]::Escape($m.De))).Count
    if ($veces -ne 1) { Decir "  [MAL] $($m.N): el texto a cambiar esta $veces veces en $($m.F) (tiene que estar 1)"; $malos++; continue }
    try {
        $roto = $texto.Replace($m.De, $m.A)
        [IO.File]::WriteAllBytes($ruta, (New-Object Text.UTF8Encoding($false)).GetBytes($roto))
        $c = & dotnet build $pruebas -nodeReuse:false -p:UseSharedCompilation=false -v:q 2>&1
        if ($LASTEXITCODE -ne 0) { Decir "  [MAL] $($m.N): no compila (no cuenta)"; $malos++; continue }
        $t = @(& dotnet test $pruebas -nodeReuse:false -p:UseSharedCompilation=false --no-build --filter $filtro 2>&1 | ForEach-Object { "$_" })
        $resumen = @($t | Where-Object { $_ -match '(Passed|Failed)!' }) -join ' '
        $caidas = @($t | Where-Object { $_ -match '^\s+Failed ' } | ForEach-Object { $_.Trim() })
        if ($LASTEXITCODE -ne 0 -and $caidas.Count -gt 0) { $muertos++; Decir "  [ok] $($m.N): MUERTO ($resumen; p. ej. $($caidas[0]))" }
        else { Decir "  [MAL] $($m.N): SOBREVIVE ($resumen)"; $malos++ }
    } finally {
        [IO.File]::WriteAllBytes($ruta, $original)
        $hashDespues = (Get-FileHash -LiteralPath $ruta -Algorithm SHA256).Hash
        if ($hashDespues -ne $hashAntes) { Decir "  [MAL] $($m.F) NO quedo como estaba ($hashDespues frente a $hashAntes)"; $malos++ }
    }
}

Decir "  restaurado todo; recompilo la solucion entera con --no-incremental..."
$c = & dotnet build (Join-Path $src 'DDCoop.sln') -nodeReuse:false -p:UseSharedCompilation=false --no-incremental -v:q 2>&1
$avisos = @($c | Where-Object { $_ -match '\d+ Warning\(s\)' }) -join ' '
if ($LASTEXITCODE -ne 0) { Decir "  [MAL] la solucion no compila tras restaurar"; $malos++ } else { Decir "  [ok] la solucion compila tras restaurar ($avisos)" }
Decir "mutantes: $muertos de $($lista.Count) muertos"
if ($malos -eq 0 -and $muertos -eq $lista.Count) { Decir 'RESULTADO: BIEN'; exit 0 }
Decir "RESULTADO: MAL ($malos)"; exit 1
