<#
correr-arnes.ps1 - capturas y comprobaciones de la VENTANA del lanzador sin trabajo de verdad (28-nov-2026; docs\LANZADOR-LIENZO.md).
Compila Arnes.cs con TODAS las fuentes de src\DDCoop.Lanzador (csc.exe de Windows, C# 5; el .exe queda en Arnes\bin, que git ignora)
y lo corre: le dicta a la ventana, fuera de la pantalla y sin coger el foco, las sesiones de un lanzador.log REAL de probar-lanzador.ps1
y deja en -Salida un PNG por estado y zoom, los pares con el lienzo (si -Lienzo tiene <Estado>-lienzo-<ppp>.png, de lienzo-a-png.ps1)
y arnes.txt con cada comprobacion. No copia, no instala, no abre nada, no lanza el juego ni toca la red.
Uso:  powershell -NoProfile -ExecutionPolicy Bypass -File herramientas\lanzador\Arnes\correr-arnes.ps1
          -Log <...\prueba_local_DDCoop_lanzador.log> -LogRoto <...\prueba_local-paquete-roto_DDCoop_lanzador.log>
          -Salida <carpeta> [-Lienzo <carpeta con los PNG del lienzo>]
      (los dos registros los deja probar-lanzador.ps1 en herramientas\lanzador\ejecuciones\<sello>\). Sale con 0 si "RESULTADO: BIEN".
Este fichero va en ASCII a proposito (PowerShell 5.1).
#>
param([string]$Log, [string]$LogRoto, [string]$Salida, [string]$Lienzo = '', [string]$Repo = '')
$ErrorActionPreference = 'Stop'
$aqui = Split-Path -Parent $MyInvocation.MyCommand.Path
if ($Repo -eq '') { $Repo = Split-Path -Parent (Split-Path -Parent (Split-Path -Parent $aqui)) }
if ($Lienzo -eq '') { $Lienzo = Join-Path $Salida 'sin-lienzo' }
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$bin = Join-Path $aqui 'bin'
New-Item -ItemType Directory -Force -Path $bin | Out-Null
$exe = Join-Path $bin 'arnes.exe'
$fuentes = @(Get-ChildItem -LiteralPath (Join-Path $Repo 'src\DDCoop.Lanzador') -Filter '*.cs' | ForEach-Object { $_.FullName }) + @(Join-Path $aqui 'Arnes.cs')
# [29-nov-2026] lo que se ve = lo que dice el registro: la misma comprobacion que usa probar-lanzador con el .exe de verdad
$fuentes += @(Join-Path (Split-Path -Parent $aqui) 'Probador\LoQueSeVe.cs')
$logo = Join-Path $Repo 'recursos\logo.ico'
$a = @('/nologo', '/target:exe', '/platform:anycpu', '/codepage:65001', '/utf8output', '/warn:4', '/main:DDCoop.Lanzador.Arnes.Principal', ('/out:' + $exe),
    '/r:System.dll', '/r:System.Core.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll', '/r:System.IO.Compression.dll', '/r:System.IO.Compression.FileSystem.dll',
    ('/win32icon:' + $logo), ('/resource:' + $logo + ',DDCoop.Lanzador.logo.ico'))
$o = @(& $csc @a @fuentes 2>&1 | ForEach-Object { "$_" })
$o | Where-Object { $_ -match 'error|warning' } | ForEach-Object { Write-Host $_ }
if ($LASTEXITCODE -ne 0) { Write-Host 'RESULTADO: MAL (no compila el arnes)'; exit 1 }
& $exe $Log $LogRoto $Lienzo $Salida
exit $LASTEXITCODE
