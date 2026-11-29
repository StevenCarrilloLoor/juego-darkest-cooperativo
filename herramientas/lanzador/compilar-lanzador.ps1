<#
compilar-lanzador.ps1 - compila el lanzador de UN CLIC "Cooperativo Darkest Dungeon.exe" (fuente en src\DDCoop.Lanzador, C# 5)
con el csc.exe que trae Windows (.NET Framework 4.8; sin descargas ni NuGet) y deja la entrega en entregas\lanzador-<fecha>\:
  - "Cooperativo Darkest Dungeon.exe"   el lanzador (winexe, AnyCPU: en Windows de 64 bits corre en 64 bits)
  - LEEME-despliegue.txt               como desplegarlo (para el orquestador), con la huella SHA-256 del .exe al final
  - compilacion.txt                    la orden y lo que dijo el compilador
Logo: si existe recursos\logo.ico va dentro del .exe (/win32icon) y, el mismo fichero, como recurso DDCoop.Lanzador.logo.ico
(/resource; 28-nov-2026: la ventana lo dibuja a 16, 48 y 96 px); si no, compila SIN logo y lo dice en grande.
Uso:  powershell -NoProfile -ExecutionPolicy Bypass -File herramientas\lanzador\compilar-lanzador.ps1 [-Destino <carpeta>]
Sale con 0 si compila con 0 avisos y 0 errores. Sin -Destino: entregas\lanzador-<fecha> o, si ya existe, la primera libre de
lanzador-<fecha>b, c... (20-oct-2026: antes apartaba la existente renombrandola). Un -Destino que ya existe = MAL: nunca pisa,
aparta ni borra nada. No ejecuta el lanzador. Este fichero va en ASCII a proposito (PowerShell 5.1).
#>
param([string]$Destino = '')
$ErrorActionPreference = 'Stop'
$aqui = Split-Path -Parent $MyInvocation.MyCommand.Path
$proyecto = Split-Path -Parent (Split-Path -Parent $aqui)
$fuente = Join-Path $proyecto 'src\DDCoop.Lanzador'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$logo = Join-Path $proyecto 'recursos\logo.ico'
$nombreExe = 'Cooperativo Darkest Dungeon.exe'
function Decir([string]$t) { Write-Host $t }

if ($Destino -eq '') {
    # [20-oct-2026] Nunca se toca una entrega que ya existe (la de ayer la puede tener ya el amigo): si entregas\lanzador-<fecha>
    # existe, se usa la primera libre de lanzador-<fecha>b, c, d...
    $base = Join-Path $proyecto ('entregas\lanzador-' + (Get-Date -Format 'yyyyMMdd'))
    $Destino = $base
    foreach ($letra in [char[]]'bcdefghijklmnopqrstuvwxyz') {
        if (-not (Test-Path -LiteralPath $Destino) -and -not (Test-Path -LiteralPath ($Destino + '.anterior-*'))) { break }
        $Destino = $base + $letra
    }
}
$Destino = [IO.Path]::GetFullPath($Destino)
Decir "=== compilar-lanzador.ps1 ($(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')) ==="
if (-not (Test-Path -LiteralPath $csc)) { Decir "RESULTADO: MAL (no encuentro el compilador de Windows: $csc)"; exit 1 }
$fuentes = @(Get-ChildItem -LiteralPath $fuente -Filter '*.cs' -File | Sort-Object Name | ForEach-Object { $_.FullName })
if ($fuentes.Count -eq 0) { Decir "RESULTADO: MAL (no hay fuentes en $fuente)"; exit 1 }
Decir "  fuentes: $($fuentes.Count) en $fuente"

if (Test-Path -LiteralPath $Destino) { Decir "RESULTADO: MAL (ya existe $Destino y no se pisa ni se aparta: dame otro -Destino)"; exit 1 }
New-Item -ItemType Directory -Path $Destino | Out-Null
$exe = Join-Path $Destino $nombreExe

$argumentos = @('/nologo', '/target:winexe', '/platform:anycpu', '/optimize+', '/debug-', '/codepage:65001', '/utf8output', '/warn:4',
    ('/out:' + $exe), '/r:System.dll', '/r:System.Core.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll',
    '/r:System.IO.Compression.dll', '/r:System.IO.Compression.FileSystem.dll')
$conLogo = Test-Path -LiteralPath $logo
if ($conLogo) {
    $argumentos += ('/win32icon:' + $logo)
    $argumentos += ('/resource:' + $logo + ',DDCoop.Lanzador.logo.ico')   # el logo que dibuja la ventana (Lienzo.cs, Marca)
    Decir "  logo: $logo (va dentro del .exe)"
} else {
    Decir ''
    Decir '  ##################################################################'
    Decir '  ##                                                              ##'
    Decir '  ##   SIN LOGO: falta recursos\logo.ico, pendiente de /design    ##'
    Decir '  ##   (el .exe sale con el icono generico de Windows)            ##'
    Decir '  ##                                                              ##'
    Decir '  ##################################################################'
    Decir ''
}

$salida = @(& $csc @argumentos @fuentes 2>&1 | ForEach-Object { "$_" })
$codigo = $LASTEXITCODE
$avisos = @($salida | Where-Object { $_ -match ': warning CS\d+' }).Count
$errores = @($salida | Where-Object { $_ -match ': error CS\d+' }).Count
$salida | ForEach-Object { Decir "    $_" }

$registro = @()
$registro += "Compilado el $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss') en $env:COMPUTERNAME"
$registro += "Compilador: $csc"
$registro += "Orden: csc " + (($argumentos + $fuentes) -join ' ')
$registro += "Codigo de salida: $codigo; avisos: $avisos; errores: $errores"
$registro += "Logo: $(if ($conLogo) { $logo } else { 'SIN LOGO (falta recursos\logo.ico, pendiente de /design)' })"
$registro += 'Lo que dijo el compilador:'
$registro += $salida
if ($codigo -eq 0 -and (Test-Path -LiteralPath $exe)) {
    $huella = (Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash
    $tam = (Get-Item -LiteralPath $exe).Length
    $registro += "Huella SHA-256 de `"$nombreExe`": $huella ($tam bytes)"
}
$registro | Set-Content -LiteralPath (Join-Path $Destino 'compilacion.txt') -Encoding UTF8

if ($codigo -ne 0 -or $errores -gt 0 -or -not (Test-Path -LiteralPath $exe)) { Decir "RESULTADO: MAL (codigo $codigo, $errores errores, $avisos avisos)"; exit 1 }

# El LEEME de despliegue: la plantilla (UTF-8, con tildes) + lo de esta compilacion.
$plantilla = Join-Path $aqui 'LEEME-despliegue.txt'
$leeme = Join-Path $Destino 'LEEME-despliegue.txt'
$texto = [IO.File]::ReadAllText($plantilla, [Text.Encoding]::UTF8)
$texto += "`r`n--- Esta compilacion ---`r`n"
$texto += "Compilado: $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss') con herramientas\lanzador\compilar-lanzador.ps1 ($avisos avisos, $errores errores).`r`n"
$texto += "SHA-256 de `"$nombreExe`": $huella ($tam bytes).`r`n"
$texto += "Logo: $(if ($conLogo) { 'recursos\logo.ico dentro del .exe.' } else { 'SIN LOGO (falta recursos\logo.ico, pendiente de /design): el .exe lleva el icono generico de Windows.' })`r`n"
[IO.File]::WriteAllText($leeme, $texto, (New-Object Text.UTF8Encoding($true)))

Decir "  [ok] $exe ($tam bytes)"
Decir "  [ok] SHA-256 $huella"
Decir "  [ok] $leeme"
if ($avisos -gt 0) { Decir "RESULTADO: MAL (compila, pero con $avisos avisos)"; exit 1 }
Decir "RESULTADO: BIEN (0 avisos, 0 errores$(if (-not $conLogo) { '; SIN LOGO' }))"
exit 0
