<#
e2e_descubrimiento.ps1 - Prueba de PUNTA A PUNTA del descubrimiento de partidas en la red local (paquete H5c),
  SIN el juego y SIN tocar el cortafuegos: dos PROCESOS en el bucle 127.0.0.1.

Que hace: compila DDCoop.Instalador (la herramienta de consola del cooperativo) y lanza DOS procesos:
  1. un BUSCADOR que escucha anuncios UDP en 127.0.0.1 (puerto del descubrimiento, por defecto 34334);
  2. un ANUNCIADOR que difunde a 127.0.0.1 el anuncio de una partida de pega.
  Comprueba que el buscador ve la partida del anunciador, con su direccion, nombre y jugadores.

Lo que NO hace: no lanza Darkest Dungeon, no usa lab.py, no escucha en 0.0.0.0, no abre el 34333 ni el 33333,
  no toca el cortafuegos. Todo en loopback.

Uso: powershell -NoProfile -ExecutionPolicy Bypass -File "<...>\Cooperativo DD1\herramientas\e2e_descubrimiento\e2e_descubrimiento.ps1" [-SinCompilar] [-Puerto 34334]
Sale con 0 si el buscador ve la partida, 1 si no.
#>
param([switch]$SinCompilar, [int]$Puerto = 34334)

$ErrorActionPreference = 'Stop'
$aqui = Split-Path -Parent $MyInvocation.MyCommand.Path
$proyecto = Split-Path -Parent (Split-Path -Parent $aqui)
$csproj = Join-Path $proyecto 'src\DDCoop.Instalador\DDCoop.Instalador.csproj'
$exe = Join-Path $proyecto 'src\DDCoop.Instalador\bin\Debug\net9.0-windows\DDCoop.Instalador.exe'
$fallos = 0

Write-Host "=== e2e_descubrimiento: dos procesos en 127.0.0.1 (puerto UDP $Puerto) ==="

# Antes de la prueba de red, mirar el puerto (regla 3 de AGENTS.md): solo informa, no cierra nada.
$usado = Get-NetUDPEndpoint -LocalPort $Puerto -ErrorAction SilentlyContinue
if ($usado) { Write-Host "  AVISO: el UDP $Puerto ya lo usa algo; con ReuseAddress la prueba sigue, pero apuntalo." }

if (-not $SinCompilar) {
    Write-Host "Compilando DDCoop.Instalador..."
    & dotnet build $csproj -nodeReuse:false -p:UseSharedCompilation=false | Out-Null
    if ($LASTEXITCODE -ne 0) { Write-Host "  [FALLO] no compila"; exit 1 }
}
if (-not (Test-Path $exe)) { Write-Host "  [FALLO] no esta el ejecutable: $exe"; exit 1 }

$salida = New-Item -ItemType Directory -Force -Path (Join-Path $aqui ("ejecuciones\" + (Get-Date -Format 'yyyyMMdd-HHmmss')))
$logBuscar = Join-Path $salida 'buscar.txt'
$dir = '10.147.17.5:34333'

# 1) Buscador en segundo plano (bucle, nunca 0.0.0.0).
$buscar = Start-Process -FilePath $exe -ArgumentList @('red','buscar','--bind','127.0.0.1','--puerto',"$Puerto",'--segundos','6') `
    -NoNewWindow -PassThru -RedirectStandardOutput $logBuscar
Start-Sleep -Milliseconds 800

# 2) Anunciador (manda a 127.0.0.1:$Puerto durante 4 s).
& $exe red anunciar --dir $dir --destino "127.0.0.1:$Puerto" --nombre 'Ana' --partida 'La de Ana' --jug 2 --max 4 --segundos 4 | Out-Null

$buscar.WaitForExit(15000) | Out-Null
$texto = Get-Content $logBuscar -Raw

if ($texto -match [regex]::Escape("dir=$dir")) { Write-Host "  [ok] el buscador vio la partida en $dir" } else { Write-Host "  [FALLO] el buscador no vio la partida"; $fallos++ }
if ($texto -match 'partida="La de Ana"') { Write-Host "  [ok] con su nombre de partida" } else { Write-Host "  [FALLO] sin el nombre de la partida"; $fallos++ }
if ($texto -match 'jug=2/4') { Write-Host "  [ok] con 2/4 jugadores" } else { Write-Host "  [FALLO] sin el recuento de jugadores"; $fallos++ }
if ($texto -match 'ENCONTRADAS=([1-9])') { Write-Host "  [ok] ENCONTRADAS>=1" } else { Write-Host "  [FALLO] ENCONTRADAS=0"; $fallos++ }

Write-Host "Log del buscador: $logBuscar"
if ($fallos -eq 0) { Write-Host "RESULTADO: BIEN"; exit 0 } else { Write-Host "RESULTADO: MAL ($fallos fallos)"; exit 1 }
