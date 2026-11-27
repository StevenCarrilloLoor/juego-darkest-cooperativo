# Genera recursos\logo.ico (256 y 48 px con la marca completa; 32 y 16 px con la simplificada) a partir de logo.svg y
# logo-simple.svg, sin instalar nada: Edge sin ventana dibuja hoja-iconos.html con fondo transparente, System.Drawing
# recorta cada tamano y el .ico se monta con entradas PNG (Windows Vista y posteriores). Edge usa un perfil propio y
# temporal, nunca el del dueno. Uso: powershell -NoProfile -ExecutionPolicy Bypass -File recursos\hacer-icono.ps1
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$aqui = Split-Path -Parent $MyInvocation.MyCommand.Path
$edge = @('C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe', 'C:\Program Files\Microsoft\Edge\Application\msedge.exe') | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $edge) { throw 'No encuentro Microsoft Edge para dibujar el SVG.' }
$tmp = Join-Path $env:TEMP ('ddcoop-icono-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tmp | Out-Null
$hoja = Join-Path $tmp 'hoja.png'
$url = ([System.Uri](Join-Path $aqui 'hoja-iconos.html')).AbsoluteUri   # codifica los espacios: Start-Process no entrecomilla
$argumentos = @('--headless=new', '--disable-gpu', '--hide-scrollbars', '--no-first-run', '--no-default-browser-check',
    '--force-device-scale-factor=1', '--default-background-color=00000000', '--window-size=420,260',
    ('--user-data-dir=' + (Join-Path $tmp 'perfil-edge')), ('--screenshot=' + $hoja), $url)
$p = Start-Process -FilePath $edge -ArgumentList $argumentos -PassThru -WindowStyle Hidden
if (-not $p.WaitForExit(60000)) { throw 'Edge no termino en 60 s (no se fuerza su cierre: mira el proceso a mano).' }
if (-not (Test-Path $hoja)) { throw 'Edge no dejo la captura.' }

$recortes = @(@{ N = 256; X = 0 }, @{ N = 48; X = 272 }, @{ N = 32; X = 336 }, @{ N = 16; X = 384 })
$imagen = [System.Drawing.Bitmap]::FromFile($hoja)
$pngs = @()
try {
    foreach ($r in $recortes) {
        $b = New-Object System.Drawing.Bitmap($r.N, $r.N, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $g = [System.Drawing.Graphics]::FromImage($b)
        $g.DrawImage($imagen, (New-Object System.Drawing.Rectangle(0, 0, $r.N, $r.N)), (New-Object System.Drawing.Rectangle($r.X, 0, $r.N, $r.N)), [System.Drawing.GraphicsUnit]::Pixel)
        $g.Dispose()
        $esquina = $b.GetPixel(0, 0).A; $centro = $b.GetPixel([int]($r.N / 2), [int]($r.N * 0.7)).A
        if ($esquina -ne 0 -or $centro -ne 255) { throw "El recorte de $($r.N) px no salio bien (alfa esquina $esquina, centro $centro)." }
        $destino = Join-Path $aqui ("logo-$($r.N).png")
        $b.Save($destino, [System.Drawing.Imaging.ImageFormat]::Png)
        $b.Dispose()
        $pngs += , @{ N = $r.N; Datos = [System.IO.File]::ReadAllBytes($destino) }
        "logo-$($r.N).png: alfa esquina $esquina, centro $centro"
    }
} finally { $imagen.Dispose() }

$ico = Join-Path $aqui 'logo.ico'
$ms = New-Object System.IO.MemoryStream
$w = New-Object System.IO.BinaryWriter($ms)
$w.Write([UInt16]0); $w.Write([UInt16]1); $w.Write([UInt16]$pngs.Count)
$desplazamiento = 6 + 16 * $pngs.Count
foreach ($e in $pngs) {
    $lado = if ($e.N -ge 256) { 0 } else { $e.N }
    $w.Write([byte]$lado); $w.Write([byte]$lado); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([UInt16]1); $w.Write([UInt16]32); $w.Write([UInt32]$e.Datos.Length); $w.Write([UInt32]$desplazamiento)
    $desplazamiento += $e.Datos.Length
}
foreach ($e in $pngs) { $w.Write($e.Datos) }
$w.Flush()
[System.IO.File]::WriteAllBytes($ico, $ms.ToArray())
$w.Dispose()
$comprobado = New-Object System.Drawing.Icon($ico, 32, 32)
"logo.ico: " + (Get-Item $ico).Length + " bytes, 4 tamanos; Windows lo abre a 32 px: " + $comprobado.Width + "x" + $comprobado.Height
$comprobado.Dispose()
