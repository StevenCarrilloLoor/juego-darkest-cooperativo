<#
crear-paquete.ps1 - CREA el paquete del cooperativo para enviar a un amigo (A5p).

Que hace:
  1. Compila en Release, dependiente del runtime (.NET 9 Desktop; NO autocontenido, no descarga nada), a una carpeta
     PROPIA (herramientas\paquete-amigo\compilado\<sello>\): la App (con su demonio), el instalador y el agente.
     El agente se compila a su carpeta, NUNCA encima de src\DDCoop.Agente\bin\Release (lo puede tener cargado el laboratorio).
     Sin simbolos de depuracion (-p:DebugType=none): asi los binarios no llevan rutas de este PC.
  2. Monta <Destino>\DDCoop-para-amigos-<fecha>\ con:
       LEEME.txt, Instalar.bat                        (de herramientas\paquete-amigo\, en CRLF)
       app\                                           App + demonio + instalador y sus .dll
       app\agente\                                    el mod que va dentro del juego (dll + runtimeconfig + deps)
       app\plantillas\                                las plantillas de pantalla del laboratorio (*.bin + *.json; 1280x720, espanol)
     y su .zip al lado (DDCoop-para-amigos-<fecha>.zip, rutas con '/') y su huella de referencia (<zip>.sha256, como sha256sum:
     "HEX  nombre.zip"), que el lanzador compara antes de usar el zip.
     La copia de DDModManager.Core.dll (del Gestor de Mods, compilada fuera de aqui) lleva dentro la ruta de su .pdb en
     este PC: en la COPIA del paquete esa ruta se cambia por el nombre del .pdb solo (el original de src\lib no se toca).
  3. Revisa el zip con revisar-paquete.ps1 (sin ficheros del juego, sin rutas de este PC, piezas completas).
No lleva NINGUN fichero del juego ni nada de la campana del dueno. Nunca borra NI PISA NI APARTA: si ya hay una carpeta, un zip o
un .sha256 con el nombre de la fecha, usa la primera letra libre (DDCoop-para-amigos-<fecha>b, c...; 20-oct-2026: antes apartaba
el anterior renombrandolo, y el del 20-oct es el que ya tiene el amigo).
Uso:  powershell -NoProfile -ExecutionPolicy Bypass -File herramientas\paquete-amigo\crear-paquete.ps1 [-Destino <carpeta>] [-Fecha yyyyMMdd] [-SinCompilar]
Sale con 0 si el paquete queda hecho y revisado. Este fichero va en ASCII a proposito (PowerShell 5.1).
#>
param(
    [string]$Destino = '',
    [string]$Fecha = '',
    [switch]$SinCompilar
)
$ErrorActionPreference = 'Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'; $env:DOTNET_NOLOGO = '1'
$aqui = Split-Path -Parent $MyInvocation.MyCommand.Path
$proyecto = Split-Path -Parent (Split-Path -Parent $aqui)
$laboratorio = Join-Path (Split-Path -Parent $proyecto) 'Darkest Laboratorio'
if ($Destino -eq '') { $Destino = Join-Path $proyecto 'entregas' }
if ($Fecha -eq '') { $Fecha = Get-Date -Format 'yyyyMMdd' }
$sello = Get-Date -Format 'yyyyMMdd-HHmmss'
$compilado = Join-Path $aqui "compilado\$sello"
$nombre = "DDCoop-para-amigos-$Fecha"
function Ocupado([string]$n) { $c = Join-Path $Destino $n; return (Test-Path -LiteralPath $c) -or (Test-Path -LiteralPath "$c.zip") -or (Test-Path -LiteralPath "$c.zip.sha256") -or @(Get-ChildItem -LiteralPath $Destino -Filter "$n.*anterior-*" -ErrorAction SilentlyContinue).Count -gt 0 }
if (Test-Path -LiteralPath $Destino) {
    foreach ($letra in [char[]]'bcdefghijklmnopqrstuvwxyz') { if (-not (Ocupado $nombre)) { break }; $nombre = "DDCoop-para-amigos-$Fecha$letra" }
    if (Ocupado $nombre) { Write-Host "RESULTADO: MAL (ya hay paquetes de $Fecha con todas las letras en $Destino)"; exit 1 }
}
$carpeta = Join-Path $Destino $nombre
$zip = "$carpeta.zip"
$fichHuella = "$zip.sha256"
function Decir([string]$t) { Write-Host $t }
function Fallar([string]$t) { Decir "RESULTADO: MAL ($t)"; exit 1 }

Decir "=== crear-paquete: $nombre ($(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')) ==="
$comun = @('-c', 'Release', '-nodeReuse:false', '-p:UseSharedCompilation=false', '-p:DebugType=none', '-p:DebugSymbols=false', '-p:GenerateDocumentationFile=false', '-v:q')
if (-not $SinCompilar) {
    Decir "[1] Compilando en Release (dependiente del runtime) a $compilado"
    New-Item -ItemType Directory -Force -Path $compilado | Out-Null
    # --no-incremental: si no, MSBuild reaprovecha un .dll de antes CON simbolos (y con la ruta de este PC dentro) porque
    # cambiar DebugType no cuenta como cambio [MEDIDO 16-oct-2026 con el agente]. Luego se publica sin volver a compilar.
    foreach ($p in @('src\DDCoop.App\DDCoop.App.csproj', 'src\DDCoop.Instalador\DDCoop.Instalador.csproj')) {
        $salida = & dotnet build (Join-Path $proyecto $p) @comun --no-incremental 2>&1
        if ($LASTEXITCODE -ne 0) { $salida | Select-Object -Last 15 | ForEach-Object { Decir "    $_" }; Fallar "no compila $p" }
        $salida = & dotnet publish (Join-Path $proyecto $p) @comun --no-build -o (Join-Path $compilado 'app') --self-contained false 2>&1
        if ($LASTEXITCODE -ne 0) { $salida | Select-Object -Last 15 | ForEach-Object { Decir "    $_" }; Fallar "no se publica $p" }
        Decir "  [ok] $p"
    }
    $salida = & dotnet build (Join-Path $proyecto 'src\DDCoop.Agente\DDCoop.Agente.csproj') @comun --no-incremental -o (Join-Path $compilado 'agente') 2>&1
    if ($LASTEXITCODE -ne 0) { $salida | Select-Object -Last 15 | ForEach-Object { Decir "    $_" }; Fallar "no compila el agente" }
    Decir "  [ok] src\DDCoop.Agente (a su carpeta: $compilado\agente)"
} else {
    $ultimo = Get-ChildItem -LiteralPath (Join-Path $aqui 'compilado') -Directory | Sort-Object Name | Select-Object -Last 1
    if (-not $ultimo) { Fallar "no hay nada compilado (quita -SinCompilar)" }
    $compilado = $ultimo.FullName
    Decir "[1] Sin compilar: se usa $compilado"
}

Decir "[2] Montando $carpeta"
New-Item -ItemType Directory -Force -Path $Destino | Out-Null
foreach ($viejo in @($carpeta, $zip, $fichHuella)) {
    if (Test-Path -LiteralPath $viejo) { Fallar "ya existe $viejo y no se pisa (no deberia pasar: el nombre se eligio libre)" }
}
$app = Join-Path $carpeta 'app'
New-Item -ItemType Directory -Force -Path $app, (Join-Path $app 'agente'), (Join-Path $app 'plantillas') | Out-Null
Get-ChildItem -LiteralPath (Join-Path $compilado 'app') -File | Where-Object { $_.Extension -in '.dll', '.exe', '.json' } | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $app }
foreach ($f in 'DDCoop.Agente.dll', 'DDCoop.Agente.runtimeconfig.json', 'DDCoop.Agente.deps.json') {
    $o = Join-Path $compilado "agente\$f"
    if (-not (Test-Path -LiteralPath $o)) { Fallar "el agente compilado no tiene $f" }
    Copy-Item -LiteralPath $o -Destination (Join-Path $app 'agente')
}
$plantillas = Join-Path $laboratorio 'plantillas'
$copiadas = 0
Get-ChildItem -LiteralPath $plantillas -File | Where-Object { $_.Extension -in '.bin', '.json' } | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $app 'plantillas'); $copiadas++ }
Decir "  [ok] app\: $(@(Get-ChildItem -LiteralPath $app -File).Count) ficheros; app\agente\: 3; app\plantillas\: $copiadas (de $plantillas)"

# Textos en CRLF; el .bat en UTF-8 SIN marca (con marca, cmd no entiende su primera linea) y el LEEME con marca (Bloc de notas).
$crlf = "`r`n"
$bat = ([IO.File]::ReadAllText((Join-Path $aqui 'Instalar.bat'), [Text.Encoding]::UTF8) -replace "`r?`n", $crlf)
[IO.File]::WriteAllText((Join-Path $carpeta 'Instalar.bat'), $bat, (New-Object Text.UTF8Encoding($false)))
$leeme = ([IO.File]::ReadAllText((Join-Path $aqui 'LEEME.txt'), [Text.Encoding]::UTF8) -replace "`r?`n", $crlf)
[IO.File]::WriteAllText((Join-Path $carpeta 'LEEME.txt'), $leeme, (New-Object Text.UTF8Encoding($true)))
Decir "  [ok] LEEME.txt e Instalar.bat"

# La ruta del .pdb que el Gestor de Mods dejo dentro de SU dll (registro CodeView 'RSDS'): en la COPIA, solo el nombre.
$dll = Join-Path $app 'DDModManager.Core.dll'
$b = [IO.File]::ReadAllBytes($dll)
$latin = [Text.Encoding]::GetEncoding(28591)
$texto = $latin.GetString($b)
$i = $texto.IndexOf('RSDS')
$cambiadas = 0
while ($i -ge 0) {
    $inicio = $i + 4 + 16 + 4
    $fin = $texto.IndexOf([char]0, $inicio)
    if ($fin -gt $inicio) {
        $ruta = $texto.Substring($inicio, $fin - $inicio)
        $solo = [IO.Path]::GetFileName($ruta)
        if ($solo -ne $ruta) {
            $nuevo = $latin.GetBytes($solo)
            for ($k = $inicio; $k -lt $fin; $k++) { $b[$k] = 0 }
            [Array]::Copy($nuevo, 0, $b, $inicio, $nuevo.Length)
            $cambiadas++
        }
    }
    $i = $texto.IndexOf('RSDS', $i + 4)
}
[IO.File]::WriteAllBytes($dll, $b)
Decir "  [ok] DDModManager.Core.dll (copia del paquete): $cambiadas ruta(s) de .pdb de este PC cambiadas por el nombre del fichero"

Decir "[3] Comprimiendo $zip"
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archivo = [System.IO.Compression.ZipFile]::Open($zip, 'Create')
try {
    foreach ($f in [IO.Directory]::GetFiles($carpeta, '*', 'AllDirectories')) {
        $rel = $nombre + '/' + $f.Substring($carpeta.Length + 1).Replace('\', '/')
        [void][System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archivo, $f, $rel, 'Optimal')
    }
} finally { $archivo.Dispose() }
$tam = (Get-Item -LiteralPath $zip).Length
Decir "  [ok] $zip ($([math]::Round($tam / 1MB, 2)) MB)"
$huellaZip = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash
[IO.File]::WriteAllText($fichHuella, "$huellaZip  $nombre.zip`r`n", (New-Object Text.ASCIIEncoding))
Decir "  [ok] $fichHuella (SHA-256 $huellaZip)"

Decir "[4] Revision del zip"
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $aqui 'revisar-paquete.ps1') -Zip $zip
if ($LASTEXITCODE -ne 0) { Fallar "la revision del zip no da bien" }

Decir ""
Decir "Contenido de $nombre :"
Get-ChildItem -LiteralPath $carpeta -Recurse -File | ForEach-Object { Decir ("  {0,10:N0}  {1}" -f $_.Length, $_.FullName.Substring($carpeta.Length + 1)) }
Decir "PAQUETE carpeta=$carpeta zip=$zip bytes=$tam ficheros=$(@(Get-ChildItem -LiteralPath $carpeta -Recurse -File).Count) sha256=$huellaZip"
Decir "RESULTADO: BIEN"
exit 0
