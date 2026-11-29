# Dibuja con Edge sin ventana cada copia estatica del lienzo a 640x460 CSS, a escala 1, 1,25, 1,5 y 2 (96, 120, 144 y 192 ppp).
# Edge con un perfil propio y temporal dentro de -Salida: nunca el del dueno. No se fuerza el cierre de nada. Deja <Estado>-lienzo-<ppp>.png
# (lo que correr-arnes.ps1 -Lienzo pone al lado de cada captura). -Html = la salida de lienzo_estatico.py. Va en ASCII (PowerShell 5.1).
param([string]$Html, [string]$Salida)
$ErrorActionPreference = 'Stop'
$edge = 'C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe'
New-Item -ItemType Directory -Force -Path $Salida | Out-Null
$perfil = Join-Path $Salida ('perfil-edge-' + [guid]::NewGuid().ToString('N'))
foreach ($f in Get-ChildItem -LiteralPath $Html -Filter '*.html') {
    foreach ($e in @(@{ F = '1'; P = 96 }, @{ F = '1.25'; P = 120 }, @{ F = '1.5'; P = 144 }, @{ F = '2'; P = 192 })) {
        $png = Join-Path $Salida ($f.BaseName + '-lienzo-' + $e.P + '.png')
        $url = ([System.Uri]$f.FullName).AbsoluteUri
        $argumentos = @('--headless=new', '--disable-gpu', '--hide-scrollbars', '--no-first-run', '--no-default-browser-check',
            ('--force-device-scale-factor=' + $e.F), '--window-size=640,460', ('--user-data-dir=' + $perfil), ('--screenshot=' + $png), $url)
        $p = Start-Process -FilePath $edge -ArgumentList $argumentos -PassThru -WindowStyle Hidden
        if (-not $p.WaitForExit(60000)) { Write-Host "MAL: Edge no termino en 60 s con $($f.Name) (no se fuerza: miralo a mano)"; exit 1 }
        if (Test-Path -LiteralPath $png) {
            Add-Type -AssemblyName System.Drawing
            $img = [System.Drawing.Image]::FromFile($png); $w = $img.Width; $h = $img.Height; $img.Dispose()
            Write-Host "ok $png ${w}x${h}"
        } else { Write-Host "MAL: no salio $png" }
    }
}
Write-Host "perfil temporal de Edge: $perfil"
