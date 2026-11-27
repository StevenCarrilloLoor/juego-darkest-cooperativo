<#
revisar-paquete.ps1 - REVISA un paquete del cooperativo para amigos (el .zip) SIN abrir nada del juego.

Que comprueba (cada linea [ok] o [MAL]; sale con 0 si todo bien, 1 si algo mal):
  (0) [20-oct-2026] Si junto al zip esta su huella de referencia (<zip>.sha256, de crear-paquete.ps1), que cuadra con el zip y
      con su nombre. Sin ella solo se dice (los paquetes de antes no la llevan).
  (1) Solo lleva lo que tiene que llevar: LEEME.txt, Instalar.bat y app\ (App, demonio, instalador y sus .dll/.json),
      app\agente\ (el mod: DDCoop.Agente.dll + su .runtimeconfig.json + .deps.json) y app\plantillas\ (*.bin + *.json).
      Nada de .pdb, ni carpetas de datos, ni registros.
  (2) Ningun fichero del juego: ninguna entrada se llama como un fichero de la raiz del juego o de sus carpetas de
      ejecutables (_windowsnosteam\win64, _windows\win64), y ninguna tiene el mismo contenido (SHA-256) que uno de ellos.
      Solo se LISTAN esas tres carpetas (sin recorrer nada: regla 13 del laboratorio) y se LEEN sus ficheros.
  (3) Ninguna ruta de este PC: ni en texto ni dentro de los binarios (ASCII y UTF-16): las rutas de usuario (':\Users\'), el usuario y el nombre de este PC, las cuentas de Steam de este PC,
      'TRABAJOS GENERATIVOS', 'SteamLibrary', 'Darkest Laboratorio', 'Cooperativo DD1' (lo personal se saca del PC al ejecutar).
  (4) Lo minimo para funcionar: las plantillas que pide la App, el agente con su runtimeconfig, los tres .exe, y la frase del
      antivirus y el enlace oficial del runtime en el LEEME.
  (5) Lo que el LEEME tiene que decir desde los arreglos del 20-oct-2026: tras volver a descomprimir, el Instalar.bat de la
      carpeta nueva (D1); el aviso azul de Windows, que es decision suya, sin desactivar SmartScreen ni el Control inteligente de
      aplicaciones (D2); OneDrive y avisar a Steven en QUE NECESITAS (D3); la red ZeroTier (D8). Y lo que ya no: "abre la App
      desde ahi" (D1) ni cambiar el idioma del juego en Steam (D7).
Uso: powershell -NoProfile -ExecutionPolicy Bypass -File revisar-paquete.ps1 -Zip <paquete.zip> [-Juego <carpeta del juego>]
Este fichero va en ASCII a proposito (PowerShell 5.1 lee mal los acentos sin marca BOM).
#>
param(
    [Parameter(Mandatory = $true)][string]$Zip,
    [string]$Juego = ''
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$mal = 0
function Ok([string]$t) { Write-Host "  [ok] $t" }
function Mal([string]$t) { Write-Host "  [MAL] $t"; $script:mal++ }

if (-not (Test-Path -LiteralPath $Zip)) { Write-Host "RESULTADO: MAL (no existe $Zip)"; exit 1 }
if ($Juego -eq '') {
    try {
        $steam = (Get-ItemProperty -Path 'HKCU:\Software\Valve\Steam' -Name SteamPath -ErrorAction Stop).SteamPath
        $vdf = Join-Path $steam 'steamapps\libraryfolders.vdf'
        $bibliotecas = @($steam) + @(Select-String -LiteralPath $vdf -Pattern '"path"\s+"([^"]+)"' | ForEach-Object { $_.Matches[0].Groups[1].Value.Replace('\\', '\') })
        foreach ($b in $bibliotecas) { $c = Join-Path $b 'steamapps\common\DarkestDungeon'; if (Test-Path -LiteralPath (Join-Path $c '_windowsnosteam\win64\Darkest.exe')) { $Juego = $c; break } }
    } catch { }
}

$sha = [System.Security.Cryptography.SHA256]::Create()
function HashDe([byte[]]$b) { ([BitConverter]::ToString($sha.ComputeHash($b))).Replace('-', '') }

# (0) [20-oct-2026] La huella de referencia junto al zip (<zip>.sha256, la deja crear-paquete.ps1 y la compara el lanzador).
# Un zip SIN ella (los de antes del 20-oct-2026 por la tarde) se dice y no cuenta como fallo; con ella, tiene que cuadrar.
$fichHuella = "$((Resolve-Path -LiteralPath $Zip).Path).sha256"
$huellaZip = (Get-FileHash -LiteralPath $Zip -Algorithm SHA256).Hash
if (Test-Path -LiteralPath $fichHuella) {
    $ref = ([IO.File]::ReadAllText($fichHuella)).Trim()
    $m = [regex]::Match($ref, '^([0-9A-Fa-f]{64})\s+(\S.*)$')
    if ($m.Success -and $m.Groups[1].Value.ToUpperInvariant() -eq $huellaZip -and $m.Groups[2].Value.Trim() -eq [IO.Path]::GetFileName($Zip)) { $huellaOk = "(0) su huella de referencia $([IO.Path]::GetFileName($fichHuella)) cuadra: $huellaZip" }
    else { $huellaMal = "(0) su huella de referencia $([IO.Path]::GetFileName($fichHuella)) NO cuadra con el zip ($huellaZip): '$ref'" }
} else { $huellaNota = "(0) sin huella de referencia junto al zip ($([IO.Path]::GetFileName($fichHuella)) no existe): SHA-256 del zip $huellaZip" }

$z = [System.IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $Zip).Path)
try {
    $entradas = @($z.Entries | Where-Object { $_.Name -ne '' })
    Write-Host "=== revisar-paquete: $Zip ($([math]::Round((Get-Item -LiteralPath $Zip).Length / 1MB, 1)) MB, $($entradas.Count) ficheros) ==="
    if ($huellaOk) { Ok $huellaOk } elseif ($huellaMal) { Mal $huellaMal } else { Write-Host "  [nota] $huellaNota" }
    $raices = @($z.Entries | ForEach-Object { ($_.FullName -split '/')[0] } | Sort-Object -Unique)
    if ($raices.Count -eq 1 -and $raices[0] -like 'DDCoop-para-amigos-*') { Ok "una sola carpeta dentro: $($raices[0])" } else { Mal "dentro del zip tiene que haber UNA carpeta DDCoop-para-amigos-*; hay: $($raices -join ', ')" }
    if (@($z.Entries | Where-Object { $_.FullName.Contains('\') }).Count -eq 0) { Ok "rutas del zip con '/' (se descomprime bien en cualquier Windows)" } else { Mal "hay entradas con '\' en la ruta" }

    # (1) Solo lo que tiene que llevar
    $permitido = '^[^/]+/(LEEME\.txt|Instalar\.bat|app/[^/]+\.(dll|exe|json)|app/agente/DDCoop\.Agente\.(dll|deps\.json|runtimeconfig\.json)|app/plantillas/[a-z0-9_]+\.(bin|json))$'
    $raras = @($entradas | Where-Object { $_.FullName -notmatch $permitido })
    if ($raras.Count -eq 0) { Ok "(1) solo lleva lo del cooperativo: LEEME, Instalar.bat, app\, app\agente\, app\plantillas\" } else { foreach ($r in $raras) { Mal "(1) no deberia ir en el paquete: $($r.FullName)" } }
    $app = @($entradas | Where-Object { $_.FullName -match '^[^/]+/app/[^/]+$' } | ForEach-Object { $_.Name })
    $nuestras = @($app | Where-Object { $_ -notmatch '^(DDCoop\.[A-Za-z.]+|DDModManager\.Core)\.(dll|exe|deps\.json|runtimeconfig\.json)$' })
    if ($nuestras.Count -eq 0) { Ok "(1) todo lo de app\ es del cooperativo (DDCoop.* y DDModManager.Core del Gestor de Mods): $($app.Count) ficheros" } else { Mal "(1) en app\ hay ficheros que no son del cooperativo: $($nuestras -join ', ')" }

    # (2) Ningun fichero del juego
    if ($Juego -ne '' -and (Test-Path -LiteralPath $Juego)) {
        $delJuego = @{}
        foreach ($carpeta in @($Juego, (Join-Path $Juego '_windowsnosteam\win64'), (Join-Path $Juego '_windows\win64'))) {
            if (-not (Test-Path -LiteralPath $carpeta)) { continue }
            foreach ($f in [System.IO.Directory]::GetFiles($carpeta)) {
                $n = [System.IO.Path]::GetFileName($f)
                $h = $null
                if ((Get-Item -LiteralPath $f).Length -lt 64MB) { $h = HashDe ([System.IO.File]::ReadAllBytes($f)) }
                $delJuego[$n.ToLowerInvariant()] = $h
                if ($h) { $delJuego['#' + $h] = $n }
            }
        }
        $choques = @()
        foreach ($e in $entradas) {
            if ($delJuego.ContainsKey($e.Name.ToLowerInvariant())) { $choques += "$($e.FullName) (se llama como un fichero del juego)" }
            $s = $e.Open(); $ms = New-Object System.IO.MemoryStream; $s.CopyTo($ms); $s.Dispose()
            $h = HashDe $ms.ToArray()
            if ($delJuego.ContainsKey('#' + $h)) { $choques += "$($e.FullName) (mismo contenido que $($delJuego['#' + $h]) del juego)" }
        }
        if ($choques.Count -eq 0) { Ok "(2) ningun fichero del juego: $($entradas.Count) entradas comparadas por nombre y SHA-256 con los $(@($delJuego.Keys | Where-Object { -not $_.StartsWith('#') }).Count) ficheros de la raiz del juego y de sus carpetas de ejecutables ($Juego)" }
        else { foreach ($c in $choques) { Mal "(2) $c" } }
    } else { Mal "(2) no encuentro el juego para comparar (pasa -Juego <carpeta>)" }

    # (3) Ninguna ruta de este PC
    # Con forma de ruta: 'Cooperativo DD1' a secas es el nombre del producto (el titulo de la ventana de la App).
    # Lo personal no va escrito aqui (el repo es publico): el usuario, el nombre del PC y las cuentas de Steam se sacan al ejecutar.
    $agujas = @('TRABAJOS GENERATIVOS', 'SteamLibrary', 'Darkest Laboratorio\', 'Cooperativo DD1\', 'Cooperativo DD1/', ':\Users\', ('\Users\' + $env:USERNAME), ('/Users/' + $env:USERNAME))
    if ($env:COMPUTERNAME) { $agujas += $env:COMPUTERNAME; $agujas += ($env:COMPUTERNAME -replace '_', '-') }
    $cuentasSteam = 'C:\Program Files (x86)\Steam\userdata'
    if (Test-Path -LiteralPath $cuentasSteam) { foreach ($c in Get-ChildItem -LiteralPath $cuentasSteam -Directory -ErrorAction SilentlyContinue) { if ($c.Name -match '^\d{5,}$') { $agujas += $c.Name } } }
    $conRuta = @()
    foreach ($e in $entradas) {
        $s = $e.Open(); $ms = New-Object System.IO.MemoryStream; $s.CopyTo($ms); $s.Dispose()
        $b = $ms.ToArray()
        $ascii = [System.Text.Encoding]::GetEncoding(28591).GetString($b)
        $utf16 = [System.Text.Encoding]::Unicode.GetString($b)
        $utf8 = [System.Text.Encoding]::UTF8.GetString($b)
        foreach ($a in $agujas) {
            if ($ascii.IndexOf($a, [StringComparison]::OrdinalIgnoreCase) -ge 0 -or $utf16.IndexOf($a, [StringComparison]::OrdinalIgnoreCase) -ge 0 -or $utf8.IndexOf($a, [StringComparison]::OrdinalIgnoreCase) -ge 0) { $conRuta += "$($e.FullName) lleva '$a'" }
        }
    }
    if ($conRuta.Count -eq 0) { Ok "(3) ninguna ruta de este PC en los $($entradas.Count) ficheros (texto y binarios, ASCII/UTF-8/UTF-16): $($agujas -join ' | ')" } else { foreach ($c in $conRuta) { Mal "(3) $c" } }

    # (4) Lo minimo para funcionar
    $nombres = @($entradas | ForEach-Object { $_.FullName.Substring($_.FullName.IndexOf('/') + 1) })
    $necesarios = @('LEEME.txt', 'Instalar.bat', 'app/DDCoop.App.exe', 'app/DDCoop.Demonio.exe', 'app/DDCoop.Instalador.exe', 'app/DDModManager.Core.dll',
        'app/agente/DDCoop.Agente.dll', 'app/agente/DDCoop.Agente.runtimeconfig.json') + (@('menu', 'ranuras', 'ranura1_ocupada', 'pausa') | ForEach-Object { "app/plantillas/$_.bin"; "app/plantillas/$_.json" })
    $faltan = @($necesarios | Where-Object { $nombres -notcontains $_ })
    if ($faltan.Count -eq 0) { Ok "(4) estan las piezas que necesita: los tres .exe, el agente con su runtimeconfig y las plantillas de la App" } else { Mal "(4) faltan: $($faltan -join ', ')" }
    $leeme = $entradas | Where-Object { $_.Name -eq 'LEEME.txt' } | Select-Object -First 1
    if ($leeme) {
        $s = $leeme.Open(); $r = New-Object System.IO.StreamReader($s, [System.Text.Encoding]::UTF8); $texto = $r.ReadToEnd(); $r.Dispose()
        $frase = 'no lo desactives ni cambies nada: av' + [char]0x00ED + 'sale a Steven'
        if ($texto.Contains('https://dotnet.microsoft.com/') -and $texto.Contains($frase)) { Ok "(4) el LEEME lleva el enlace oficial de Microsoft y la frase del antivirus" } else { Mal "(4) al LEEME le falta el enlace oficial o la frase del antivirus" }
        # (5) [arreglos del paquete, 20-oct-2026] Lo que el LEEME tiene que decir (y lo que ya no). Los acentos van por codigo
        # porque este fichero es ASCII: a=00E1 e=00E9 i=00ED o=00F3 E=00C9 O=00D3 comillas angulares 00AB/00BB, flecha=2192.
        $i0 = $texto.IndexOf('QU' + [char]0x00C9 + ' NECESITAS'); $i1 = $texto.IndexOf('C' + [char]0x00D3 + 'MO SE INSTALA')
        $necesitas = if ($i0 -ge 0 -and $i1 -gt $i0) { $texto.Substring($i0, $i1 - $i0) } else { '' }
        $pide = @(
            @('D1', 'tras volver a descomprimir, doble clic en el Instalar.bat de la carpeta nueva', $texto, ('Instalar.bat' + [char]0x00BB + ' de esa carpeta nueva')),
            @('D2', 'el aviso azul de Windows por su nombre', $texto, ('Windows protegi' + [char]0x00F3 + ' su PC')),
            @('D2', 'que es decision suya: Mas informacion', $texto, ('M' + [char]0x00E1 + 's informaci' + [char]0x00F3 + 'n')),
            @('D2', 'y Ejecutar de todas formas', $texto, 'Ejecutar de todas formas'),
            @('D2', 'que no desactive SmartScreen', $texto, 'no desactives SmartScreen'),
            @('D2', 'ni el Control inteligente de aplicaciones', $texto, 'Control inteligente de aplicaciones'),
            @('D3', 'OneDrive en QUE NECESITAS', $necesitas, 'OneDrive'),
            @('D3', 'que avise a Steven (en QUE NECESITAS)', $necesitas, ('av' + [char]0x00ED + 'sale a Steven')),
            @('D8', 'la red (ZeroTier) en QUE NECESITAS', $necesitas, 'ZeroTier'))
        foreach ($p in $pide) { if ($p[2].Contains($p[3])) { Ok "(5) $($p[0]) el LEEME dice $($p[1])" } else { Mal "(5) $($p[0]) al LEEME le falta: $($p[1])" } }
        $noDebe = @(
            @('D1', 'abrir la App de la carpeta nueva sin Instalar.bat', 'abre la App desde ah'),
            @('D7', 'cambiar el idioma del juego en Steam a espanol (cambia su juego de siempre; lo dice Instalar.bat solo si falta)', ('Idioma ' + [char]0x2192 + ' Espa')))
        foreach ($p in $noDebe) { if (-not $texto.Contains($p[2])) { Ok "(5) $($p[0]) el LEEME ya no pide $($p[1])" } else { Mal "(5) $($p[0]) el LEEME aun pide $($p[1])" } }
    }
} finally { $z.Dispose() }

if ($mal -eq 0) { Write-Host "RESULTADO: BIEN"; exit 0 }
Write-Host "RESULTADO: MAL ($mal)"; exit 1
