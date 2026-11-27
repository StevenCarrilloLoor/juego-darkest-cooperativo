<#
montar-entrega.ps1 - MONTA la carpeta UNICA que se despliega en el PC del amigo: entregas\para-el-amigo-<fecha>\ con
  - "Cooperativo Darkest Dungeon.exe"        el lanzador (de entregas\lanzador-*\, compilado con compilar-lanzador.ps1)
  - DDCoop-para-amigos-<fecha>.zip           el paquete (de crear-paquete.ps1)
  - DDCoop-para-amigos-<fecha>.zip.sha256    su huella de referencia (la compara el lanzador antes de usar el zip)
  - LEEME-despliegue.txt                     herramientas\lanzador\LEEME-despliegue.txt + las huellas de ESTA entrega
Antes de copiar comprueba: que el zip cuadra con su .sha256 y pasa revisar-paquete.ps1; y que el .exe del lanzador y la App y el
instalador de DENTRO del zip llevan el logo (huella del icono = la de recursos\logo.ico, con [IconoDeExe] de
_archivo\orden-20261020\iconos.ps1 si esta; si no esta, lo dice y no lo da por comprobado). Despues de copiar, que las copias
son identicas. Nunca pisa ni aparta nada: sin -Destino usa entregas\para-el-amigo-<fecha> o la primera libre con letra (b, c...).
Uso:  powershell -NoProfile -ExecutionPolicy Bypass -File herramientas\lanzador\montar-entrega.ps1 [-Zip <zip>] [-Lanzador <exe>] [-Destino <carpeta>]
      (sin -Zip: el entregas\DDCoop-para-amigos-*.zip mas nuevo por su nombre que lleve su .sha256; sin -Lanzador: el de la
       entregas\lanzador-* modificada la ultima). Sale con 0 si todo bien: "RESULTADO: BIEN". ASCII a proposito (PowerShell 5.1).
#>
param([string]$Zip = '', [string]$Lanzador = '', [string]$Destino = '')
$ErrorActionPreference = 'Stop'
$aqui = Split-Path -Parent $MyInvocation.MyCommand.Path
$proyecto = Split-Path -Parent (Split-Path -Parent $aqui)
$entregas = Join-Path $proyecto 'entregas'
$logo = Join-Path $proyecto 'recursos\logo.ico'
$iconos = Join-Path (Split-Path -Parent (Split-Path -Parent (Split-Path -Parent $proyecto))) '_archivo\orden-20261020\iconos.ps1'   # ...\TRABAJOS GENERATIVOS\_archivo
$nombreExe = 'Cooperativo Darkest Dungeon.exe'
$mal = 0
function Decir([string]$t) { Write-Host $t }
function Ok([string]$t) { Decir "  [ok] $t" }
function Mal([string]$t) { Decir "  [MAL] $t"; $script:mal++ }
function Huella([string]$f) { (Get-FileHash -LiteralPath $f -Algorithm SHA256).Hash }

Decir "=== montar-entrega.ps1 ($(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')) ==="
if ($Zip -eq '') {
    $c = @(Get-ChildItem -LiteralPath $entregas -File -Filter 'DDCoop-para-amigos-*.zip' | Where-Object { Test-Path -LiteralPath ($_.FullName + '.sha256') } | Sort-Object Name | Select-Object -Last 1 | ForEach-Object { $_.FullName })
    if ($c.Count -eq 0) { Decir 'RESULTADO: MAL (no hay ningun paquete con su .sha256 en entregas: crear-paquete.ps1)'; exit 1 }
    $Zip = $c[0]
}
if ($Lanzador -eq '') {
    $c = @(Get-ChildItem -LiteralPath $entregas -Directory -Filter 'lanzador-*' | Where-Object { Test-Path -LiteralPath (Join-Path $_.FullName $nombreExe) } | Sort-Object LastWriteTime | Select-Object -Last 1 | ForEach-Object { Join-Path $_.FullName $nombreExe })
    if ($c.Count -eq 0) { Decir 'RESULTADO: MAL (no hay ningun entregas\lanzador-*: compilar-lanzador.ps1)'; exit 1 }
    $Lanzador = $c[0]
}
foreach ($f in @($Zip, "$Zip.sha256", $Lanzador, $logo)) { if (-not (Test-Path -LiteralPath $f)) { Decir "RESULTADO: MAL (no existe $f)"; exit 1 } }
if ($Destino -eq '') {
    $base = Join-Path $entregas ('para-el-amigo-' + (Get-Date -Format 'yyyyMMdd'))
    $Destino = $base
    foreach ($letra in [char[]]'bcdefghijklmnopqrstuvwxyz') { if (-not (Test-Path -LiteralPath $Destino)) { break }; $Destino = $base + $letra }
}
$Destino = [IO.Path]::GetFullPath($Destino)
if (Test-Path -LiteralPath $Destino) { Decir "RESULTADO: MAL (ya existe ${Destino}: no se pisa ni se aparta)"; exit 1 }
$nombreZip = [IO.Path]::GetFileName($Zip)
Decir "  paquete:  $Zip"
Decir "  lanzador: $Lanzador"
Decir "  destino:  $Destino"

# (1) El zip y su huella de referencia; la revision del paquete.
$hz = Huella $Zip
$texto = ([IO.File]::ReadAllText("$Zip.sha256")).Trim()
$m = [regex]::Match($texto, '^([0-9A-Fa-f]{64})\s+(\S.*)$')
if ($m.Success -and $m.Groups[1].Value.ToUpperInvariant() -eq $hz -and $m.Groups[2].Value.Trim() -eq $nombreZip) { Ok "(1) el zip cuadra con su .sha256: $hz" } else { Mal "(1) el zip ($hz) NO cuadra con su .sha256 ('$texto')" }
$rev = @(& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $proyecto 'herramientas\paquete-amigo\revisar-paquete.ps1') -Zip $Zip 2>&1 | ForEach-Object { "$_" })
if ($LASTEXITCODE -eq 0 -and ($rev -join "`n") -match 'RESULTADO: BIEN') { Ok "(1) revisar-paquete.ps1: BIEN ($(@($rev | Where-Object { $_ -match '\[ok\]' }).Count) [ok])" } else { $rev | ForEach-Object { Decir "      $_" }; Mal '(1) revisar-paquete.ps1 no da BIEN' }

# (2) El logo en los tres .exe que abre una persona (el lanzador, y la App y el instalador de dentro del zip).
$huellasIcono = @()
if (Test-Path -LiteralPath $iconos) {
    . $iconos
    $hLogo = [IconoDeExe]::HuellaIco($logo)
    $tmp = Join-Path ([IO.Path]::GetTempPath()) ('montar-entrega-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
    New-Item -ItemType Directory -Path $tmp | Out-Null
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $z = [IO.Compression.ZipFile]::OpenRead($Zip)
    try {
        foreach ($n in 'DDCoop.App.exe', 'DDCoop.Instalador.exe') {
            $e = @($z.Entries | Where-Object { $_.FullName -match ('/app/' + [regex]::Escape($n) + '$') })[0]
            [IO.Compression.ZipFileExtensions]::ExtractToFile($e, (Join-Path $tmp $n))
        }
    } finally { $z.Dispose() }
    foreach ($par in @(@($nombreExe, $Lanzador), @('DDCoop.App.exe (del zip)', (Join-Path $tmp 'DDCoop.App.exe')), @('DDCoop.Instalador.exe (del zip)', (Join-Path $tmp 'DDCoop.Instalador.exe')))) {
        $h = [IconoDeExe]::HuellaExe($par[1])
        $huellasIcono += "$($par[0]): $h"
        if ($h -eq $hLogo) { Ok "(2) $($par[0]) lleva el logo (huella del icono $h = la de recursos\logo.ico)" } else { Mal "(2) $($par[0]) NO lleva el logo (huella '$h'; la del logo es $hLogo)" }
    }
    $huellasIcono = @("recursos\logo.ico: $hLogo") + $huellasIcono
    Decir "  (los dos .exe sacados del zip para mirarlos quedan en $tmp; no se usan para nada mas)"
} else { Mal "(2) no encuentro ${iconos}: el logo de los .exe queda SIN comprobar" }

if ($mal -gt 0) { Decir "RESULTADO: MAL ($mal; no se ha copiado nada)"; exit 1 }

# (3) Copiar, comprobar las copias y escribir el LEEME.
New-Item -ItemType Directory -Path $Destino | Out-Null
$lista = @(@($Lanzador, (Join-Path $Destino $nombreExe)), @($Zip, (Join-Path $Destino $nombreZip)), @("$Zip.sha256", (Join-Path $Destino "$nombreZip.sha256")))
$filas = @()
foreach ($par in $lista) {
    Copy-Item -LiteralPath $par[0] -Destination $par[1]
    $h1 = Huella $par[0]; $h2 = Huella $par[1]
    if ($h1 -eq $h2) { Ok "(3) copiado $([IO.Path]::GetFileName($par[1])) ($((Get-Item -LiteralPath $par[1]).Length) bytes, SHA-256 $h2)" } else { Mal "(3) la copia de $($par[0]) no es identica" }
    $filas += ('- ' + [IO.Path]::GetFileName($par[1]) + ': ' + (Get-Item -LiteralPath $par[1]).Length + ' bytes, SHA-256 ' + $h2)
}
$leeme = [IO.File]::ReadAllText((Join-Path $aqui 'LEEME-despliegue.txt'), [Text.Encoding]::UTF8)
$leeme += "`r`n--- Esta entrega ---`r`n"
$leeme += "Montada: $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss') con herramientas\lanzador\montar-entrega.ps1, en $([IO.Path]::GetFileName($Destino)).`r`n"
$leeme += ($filas -join "`r`n") + "`r`n"
$leeme += "Logo (huella del icono, [IconoDeExe] de _archivo\orden-20261020\iconos.ps1): " + ($huellasIcono -join '; ') + "`r`n"
$leeme += "Origen: el lanzador de $([IO.Path]::GetFileName([IO.Path]::GetDirectoryName($Lanzador))), el paquete de entregas\$nombreZip (revisar-paquete BIEN).`r`n"
[IO.File]::WriteAllText((Join-Path $Destino 'LEEME-despliegue.txt'), ($leeme -replace "`r?`n", "`r`n"), (New-Object Text.UTF8Encoding($true)))
Ok "(3) LEEME-despliegue.txt"
if ($mal -gt 0) { Decir "RESULTADO: MAL ($mal)"; exit 1 }
Decir "ENTREGA $Destino"
Decir 'RESULTADO: BIEN'
exit 0
