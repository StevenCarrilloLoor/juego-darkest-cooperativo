# Prepara el PC de un amigo para el cooperativo de Darkest Dungeon: lo abre EL con "Preparar el cooperativo.bat".
# Solo hace lo que dice en pantalla: mira si estan el juego y el runtime de .NET 9, abre Steam o winget para que el
# los instale (cada uno pregunta antes), copia el paquete a una carpeta publica y abre la pagina de Windows para crear
# otro usuario. No borra nada, no toca sus partidas, ni OneDrive, ni el antivirus, ni ningun ajuste.
# -SoloComprobar: solo mira y lo dice (para probar el guion sin abrir ni copiar nada).
param([switch]$SoloComprobar)

$ErrorActionPreference = 'Continue'
try { [Console]::OutputEncoding = [System.Text.Encoding]::UTF8 } catch { }

$AppIdDarkest = '262060'
$IdRuntime = 'Microsoft.DotNet.DesktopRuntime.9'
$PaginaRuntime = 'https://dotnet.microsoft.com/es-es/download/dotnet/9.0'
$CarpetaPublica = Join-Path $env:PUBLIC 'Documents\Cooperativo Darkest'
$aqui = Split-Path -Parent $MyInvocation.MyCommand.Path

function Titulo([string]$t) { Write-Host ''; Write-Host $t -ForegroundColor Cyan }
function Bien([string]$t) { Write-Host ('  [OK] ' + $t) -ForegroundColor Green }
function Falta([string]$t) { Write-Host ('  [FALTA] ' + $t) -ForegroundColor Yellow }
function Info([string]$t) { Write-Host ('  ' + $t) }

function Buscar-Darkest {
    $steam = $null
    try { $steam = (Get-ItemProperty -Path 'HKCU:\Software\Valve\Steam' -Name SteamPath -ErrorAction Stop).SteamPath } catch { }
    if (-not $steam) { return @{ Steam = $null; Juego = $null } }
    $steam = $steam -replace '/', '\'
    $bibliotecas = @($steam)
    $vdf = Join-Path $steam 'steamapps\libraryfolders.vdf'
    if (Test-Path $vdf) {
        foreach ($m in [regex]::Matches((Get-Content $vdf -Raw), '"path"\s+"([^"]+)"')) {
            $bibliotecas += ($m.Groups[1].Value -replace '\\\\', '\')
        }
    }
    foreach ($b in ($bibliotecas | Select-Object -Unique)) {
        $manifiesto = Join-Path $b ("steamapps\appmanifest_" + $AppIdDarkest + ".acf")
        $carpeta = Join-Path $b 'steamapps\common\DarkestDungeon'
        if ((Test-Path $manifiesto) -and (Test-Path $carpeta)) { return @{ Steam = $steam; Juego = $carpeta } }
    }
    return @{ Steam = $steam; Juego = $null }
}

# La misma regla que el cooperativo (Instalacion.DocumentosSiguenAlPerfil): el valor sin expandir de «Personal» tiene que
# empezar por %USERPROFILE%; si es una ruta fija (OneDrive u otro disco), el instalador del paquete se para.
function Documentos-EnSuSitio {
    $valor = $null
    try {
        $clave = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey('Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders')
        if ($clave) { $valor = $clave.GetValue('Personal', $null, [Microsoft.Win32.RegistryValueOptions]::DoNotExpandEnvironmentNames); $clave.Close() }
    } catch { }
    return @{ EnSuSitio = ([bool]$valor -and $valor.TrimStart().StartsWith('%USERPROFILE%', [StringComparison]::OrdinalIgnoreCase)); Valor = $valor }
}

function Tiene-Runtime9 {
    $dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
    if (-not $dotnet) { return $false }
    $lista = & $dotnet.Source --list-runtimes 2>$null
    return [bool]($lista | Where-Object { $_ -match '^Microsoft\.WindowsDesktop\.App 9\.' })
}

Write-Host '=================================================================' -ForegroundColor Cyan
Write-Host ' Preparar tu PC para el cooperativo de Darkest Dungeon con Steven' -ForegroundColor Cyan
Write-Host '=================================================================' -ForegroundColor Cyan
Info 'Esto va a hacer, en este orden, y te avisa antes de cada cosa:'
Info '  1. Mirar si tienes Darkest Dungeon. Si no, abre Steam para instalarlo (Steam te pregunta).'
Info '  2. Mirar si tienes el «.NET Desktop Runtime 9» de Microsoft. Si no, lo instala con winget,'
Info '     el instalador oficial de Windows (te pide permiso).'
Info ('  3. Copiar el paquete del cooperativo a «' + $CarpetaPublica + '»,')
Info '     para que puedas usarlo también desde otro usuario de Windows.'
Info '  4. Si tu carpeta Documentos está en OneDrive, abrir la página de Windows para crear otro'
Info '     usuario (lo creas tú).'
Info 'No borra nada ni toca tus juegos, tus partidas, OneDrive o el antivirus.'
if ($SoloComprobar) { Write-Host ''; Write-Host '  (modo comprobar: solo mira, no abre ni copia nada)' -ForegroundColor DarkGray }
else { Write-Host ''; Read-Host '  Pulsa Enter para empezar (o cierra esta ventana para no hacer nada)' | Out-Null }

$pendiente = @()

# 1. Darkest Dungeon
Titulo '1. Darkest Dungeon'
$d = Buscar-Darkest
if ($d.Juego) {
    Bien ('Instalado en «' + $d.Juego + '».')
    Info 'Para jugar con Steven necesitas los mismos DLC que él: si tienes los DLC, Steam los instala con el juego.'
} elseif (-not $d.Steam) {
    Falta 'No encuentro Steam en este PC. Instala Steam y Darkest Dungeon, y vuelve a abrir este .bat.'
    $pendiente += 'Instalar Steam y Darkest Dungeon'
} else {
    Falta 'Darkest Dungeon no está instalado.'
    if (-not $SoloComprobar) {
        Info 'Abro Steam para instalarlo. Si no tienes el juego, Steam te abrirá su tienda: comprarlo es decisión tuya.'
        Start-Process ('steam://install/' + $AppIdDarkest)
    }
    Info 'Cuando Steam termine de descargarlo, vuelve a abrir este .bat para comprobarlo.'
    $pendiente += 'Esperar a que Steam termine de instalar Darkest Dungeon'
}

# 2. Runtime de .NET 9
Titulo '2. .NET Desktop Runtime 9 (Microsoft)'
if (Tiene-Runtime9) {
    Bien 'Ya está instalado.'
} else {
    Falta 'No está instalado (es lo que necesita el cooperativo; los .NET 6, 8 o 10 no sirven para esto).'
    $winget = Get-Command winget -ErrorAction SilentlyContinue
    if ($SoloComprobar) {
        Info 'En modo normal lo instalaría con winget o abriría la página oficial de Microsoft.'
    } elseif ($winget) {
        Info ('Lo instalo con winget (' + $IdRuntime + ', de Microsoft). Windows te pedirá permiso: acepta solo si quieres.')
        & $winget.Source install --id $IdRuntime -e --source winget
        if (Tiene-Runtime9) { Bien 'Instalado.' } else { Falta 'No se ha instalado. Prueba desde la página oficial:'; Info $PaginaRuntime; Start-Process $PaginaRuntime; $pendiente += 'Instalar el .NET Desktop Runtime 9' }
    } else {
        Info 'Abro la página oficial de Microsoft: en «.NET Desktop Runtime» elige Windows «x64».'
        Start-Process $PaginaRuntime
        $pendiente += 'Instalar el .NET Desktop Runtime 9'
    }
}

# 3. Paquete en la carpeta publica
Titulo '3. Paquete del cooperativo'
$zip = Get-ChildItem -Path $aqui -Filter 'DDCoop-para-amigos-*.zip' -File -ErrorAction SilentlyContinue | Sort-Object Name -Descending | Select-Object -First 1
if (-not $zip) {
    Falta ('No encuentro el .zip del cooperativo junto a este .bat (en «' + $aqui + '»). Pídeselo a Steven.')
    $pendiente += 'Conseguir el .zip del cooperativo'
} else {
    $destino = Join-Path $CarpetaPublica $zip.Name
    if ((Test-Path $destino) -and ((Get-FileHash $destino).Hash -eq (Get-FileHash $zip.FullName).Hash)) {
        Bien ('Ya estaba copiado en «' + $destino + '».')
    } elseif ($SoloComprobar) {
        Info ('En modo normal copiaría «' + $zip.Name + '» a «' + $CarpetaPublica + '».')
    } else {
        New-Item -ItemType Directory -Path $CarpetaPublica -Force | Out-Null
        if (Test-Path $destino) { $destino = Join-Path $CarpetaPublica ($zip.BaseName + '-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + $zip.Extension) }
        Copy-Item $zip.FullName $destino
        if ((Get-FileHash $destino).Hash -eq (Get-FileHash $zip.FullName).Hash) { Bien ('Copiado a «' + $destino + '».') }
        else { Falta 'La copia no ha salido bien. Vuelve a abrir este .bat.'; $pendiente += 'Copiar el paquete' }
    }
}

# 4. Otro usuario de Windows, solo si Documentos esta en OneDrive
$docs = Documentos-EnSuSitio
if ($docs.EnSuSitio) {
    Titulo '4. Tu carpeta Documentos'
    Bien 'Está en su sitio: no hace falta otro usuario de Windows.'
    Info ('Abre «' + $CarpetaPublica + '», clic derecho en el .zip → «Extraer todo…»,')
    Info 'y dentro haz doble clic en «Instalar.bat». Sigue el LEEME.txt del paquete.'
} else {
    Titulo '4. Otro usuario de Windows (sin OneDrive)'
    Info ('Tu carpeta Documentos está en «' + $docs.Valor + '» (OneDrive u otro sitio fijo).')
    Info 'Para no tocarla, el cooperativo se usa desde otro usuario de Windows. Lo creas tú, una sola vez:'
    Info '  a) En la página que se abre: «Agregar cuenta» → «No tengo los datos de inicio de sesión de esta'
    Info '     persona» → «Agregar un usuario sin cuenta de Microsoft». Ponle un nombre (por ejemplo «Darkest»).'
    Info '  b) Cierra sesión y entra con ese usuario. Si Windows te ofrece OneDrive ahí, dile que no.'
    Info ('  c) Abre «' + $CarpetaPublica + '», clic derecho en el .zip → «Extraer todo…»,')
    Info '     y dentro haz doble clic en «Instalar.bat». Sigue el LEEME.txt del paquete.'
    Info 'Darkest Dungeon y el runtime sirven para todos los usuarios del PC: no hay que instalarlos otra vez.'
    if (-not $SoloComprobar) { Start-Process 'ms-settings:otherusers' }
    $pendiente += 'Crear el otro usuario de Windows y seguir allí con el paso 4'
}

Titulo 'Resumen'
if ($pendiente.Count -eq 0) { Bien 'Todo listo. Sigue con el paso 4.' }
else { foreach ($p in $pendiente) { Falta $p }; Info 'Cuando lo tengas, vuelve a abrir este .bat: lo ya hecho no se repite.' }
if (-not $SoloComprobar) { Write-Host ''; Read-Host '  Pulsa Enter para cerrar' | Out-Null }
