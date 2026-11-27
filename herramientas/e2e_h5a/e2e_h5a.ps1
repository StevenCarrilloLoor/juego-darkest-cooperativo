<#
e2e_h5a.ps1 - Prueba de PUNTA A PUNTA del paquete H5a (la App, SIN el juego) del Cooperativo DD1.

Que hace: ejecuta las pruebas de categoria E2E de src\tests\DDCoop.App.Pruebas (PuntaAPuntaPruebas). En ellas la
  LOGICA DE LA APP (DDCoop.App.Logica, la misma que usa la ventana) lanza DEMONIOS DE VERDAD (DDCoop.Demonio.exe,
  procesos aparte) en 127.0.0.1 con puerto 0 y los maneja por su consola EVT:
  1. CUATRO JUGADORES con el juego de mentira (--juego-doble; NO es Darkest): Ana crea la partida, tres amigos
     simulados (cada uno con su demonio) se unen y reciben la partida; Ana reparte los heroes como en Baldur's Gate 3
     (equitativo: uno por jugador), pasa el testigo de lider a J1 y abre la expedicion; la ventana de la App se
     engancha EN VIVO y se fotografia (fuera de la pantalla, sin coger el foco); Ana lleva la mazmorra y cada heroe lo
     juega SU dueno hasta terminar la mision. Comprueba sobre lo que imprime cada demonio: mismos COMMIT en los 4,
     cada accion de heroe la decidio su dueno, el indicador de turno de cada App dice TE TOCA si y solo si es suyo,
     y ninguna desincronizacion, orden fallida ni accion rechazada.
  2. SIN JUEGO, PARIDAD Y CAMPANA: Ana importa una COPIA de una campana (un Steam DE PEGA con una partida del
     laboratorio copiada) y la publica; Beto, con un DLC menos, es rechazado y su App dice que falta y como
     arreglarlo; Beto "instala" el DLC, vuelve a entrar y recibe la campana identica fichero a fichero (SHA-256);
     el paquete de diagnostico no lleva partidas.
Lo que NO hace: no lanza Darkest Dungeon, no usa lab.py ni el laboratorio, no lee la campana real del dueno ni
  Steam, no abre el puerto 34333, no toca el cortafuegos, no mata nada (todos los demonios terminan solos).

Uso (una sola orden, desde cualquier carpeta):
  powershell -NoProfile -ExecutionPolicy Bypass -File "<...>\Cooperativo DD1\herramientas\e2e_h5a\e2e_h5a.ps1"
Opciones: -SinCompilar (usa lo ya compilado).
Sale con 0 si todo cuadra y con 1 si algo falla. Cada pasada deja su carpeta en herramientas\e2e_h5a\ejecuciones\
  (datos de cada App y demonio, salida de las pruebas y capturas PNG de la ventana en capturas\).
#>
param([switch]$SinCompilar)

$ErrorActionPreference = 'Stop'
$aqui = Split-Path -Parent $MyInvocation.MyCommand.Path
$proyecto = Split-Path -Parent (Split-Path -Parent $aqui)
$pruebas = Join-Path $proyecto 'src\tests\DDCoop.App.Pruebas\DDCoop.App.Pruebas.csproj'
$fallos = New-Object System.Collections.Generic.List[string]

function Decir([string]$texto) { Write-Host $texto }
function Fallo([string]$texto) { $script:fallos.Add($texto); Write-Host "  [FALLO] $texto" }
function Bien([string]$texto) { Write-Host "  [ok] $texto" }
function Comprobar([bool]$condicion, [string]$texto) { if ($condicion) { Bien $texto } else { Fallo $texto } }

Decir "=== e2e_h5a: la App del cooperativo sin el juego, con demonios de verdad ($(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')) ==="
if ($env:DDCOOP_PRUEBAS_CON_JUEGO) { Decir "RESULTADO: FALLO (DDCOOP_PRUEBAS_CON_JUEGO esta puesta: esta prueba es SIN juego; quitala)"; exit 1 }

$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'; $env:DOTNET_NOLOGO = '1'
if (-not $SinCompilar) {
    Decir "[0] Compilando la solucion..."
    $compilacion = & dotnet build (Join-Path $proyecto 'src\DDCoop.sln') -nodeReuse:false -p:UseSharedCompilation=false -v:q 2>&1
    if ($LASTEXITCODE -ne 0) { $compilacion | Select-Object -Last 20 | ForEach-Object { Decir "    $_" }; Decir "RESULTADO: FALLO (no compila)"; exit 1 }
    Bien 'compilado'
}

$antes = @(Get-NetTCPConnection -State Listen | Select-Object -ExpandProperty LocalPort -Unique | Sort-Object)
Decir "[1] Puertos TCP en escucha antes: $($antes.Count) distintos. El 34333 esta $(if ($antes -contains 34333) { 'EN USO por otro' } else { 'libre' }); esta prueba usa 127.0.0.1 con puerto 0 (efimero)."
$demoniosAjenos = @(Get-Process -Name 'DDCoop.Demonio' -ErrorAction SilentlyContinue | ForEach-Object { $_.Id })
$juegos = @(Get-Process -Name 'Darkest' -ErrorAction SilentlyContinue | ForEach-Object { $_.Id })

$pasada = Join-Path $aqui ("ejecuciones\" + (Get-Date -Format 'yyyyMMdd-HHmmss'))
$capturas = Join-Path $pasada 'capturas'
New-Item -ItemType Directory -Force -Path $capturas | Out-Null
Decir "[2] Carpeta de la pasada: $pasada"

Decir "[3] Pruebas de punta a punta (categoria E2E)..."
$env:DDCOOP_E2E_CARPETA = Join-Path $pasada 'datos'
$env:DDCOOP_CAPTURAS = $capturas
New-Item -ItemType Directory -Force -Path $env:DDCOOP_E2E_CARPETA | Out-Null
$reloj = [System.Diagnostics.Stopwatch]::StartNew()
$salida = & dotnet test $pruebas --no-build --filter 'Categoria=E2E' --logger 'console;verbosity=normal' 2>&1 | ForEach-Object { "$_" }
$codigo = $LASTEXITCODE
$reloj.Stop()
Remove-Item Env:\DDCOOP_E2E_CARPETA, Env:\DDCOOP_CAPTURAS -ErrorAction SilentlyContinue
[System.IO.File]::WriteAllLines((Join-Path $pasada 'salida-pruebas.txt'), [string[]]$salida)
$salida | Where-Object { $_ -match '^\s+(Passed|Failed|Skipped) ' -or $_ -match '^(Passed|Failed)!' } | ForEach-Object { Decir "    $($_.Trim())" }
Comprobar ($codigo -eq 0) "dotnet test salio con $codigo en $([int]$reloj.Elapsed.TotalSeconds) s"
# Resumen de dotnet test con verbosidad normal: 'Total tests: N', 'Passed: N' y, si hay, 'Failed: N'.
$total = $salida | Where-Object { $_ -match '^\s*Total tests:\s+(\d+)' } | ForEach-Object { [int]$Matches[1] } | Select-Object -First 1
$pasan = $salida | Where-Object { $_ -match '^\s+Passed:\s+(\d+)\s*$' } | ForEach-Object { [int]$Matches[1] } | Select-Object -First 1
$fallan = $salida | Where-Object { $_ -match '^\s+Failed:\s+(\d+)\s*$' } | ForEach-Object { [int]$Matches[1] } | Select-Object -First 1
if ($null -eq $fallan) { $fallan = 0 }
if ($null -ne $total) {
    Comprobar ($total -eq 2 -and $pasan -eq 2 -and $fallan -eq 0) "las 2 pruebas de punta a punta pasan (total $total, pasan $pasan, fallan $fallan)"
} else { Fallo 'no aparece el resumen de dotnet test' }

Decir "[4] Comprobaciones despues"
$vivos = @(Get-Process -Name 'DDCoop.Demonio' -ErrorAction SilentlyContinue | Where-Object { $demoniosAjenos -notcontains $_.Id })
Comprobar ($vivos.Count -eq 0) "no queda vivo ningun DDCoop.Demonio de esta prueba ($($vivos.Count))"
$juegosDespues = @(Get-Process -Name 'Darkest' -ErrorAction SilentlyContinue | Where-Object { $juegos -notcontains $_.Id })
Comprobar ($juegosDespues.Count -eq 0) 'no se ha lanzado ningun Darkest'
$despues = @(Get-NetTCPConnection -State Listen | Select-Object -ExpandProperty LocalPort -Unique | Sort-Object)
Comprobar (-not ($despues -contains 34333) -or ($antes -contains 34333)) 'el 34333 no lo ha abierto esta prueba'
$logs = @(Get-ChildItem -Path $pasada -Recurse -Filter 'demonio.log' -ErrorAction SilentlyContinue)
Comprobar ($logs.Count -ge 6) "registros de diagnostico de los demonios: $($logs.Count) (4 de la partida de cuatro y al menos 2 de la de paridad)"
$errores = @($logs | ForEach-Object { Get-Content -LiteralPath $_.FullName | Where-Object { $_ -match '^\S+\s+\d+\s+ERROR ' } })
Comprobar ($errores.Count -eq 0) "ninguna linea ERROR en los registros de los demonios ($($errores.Count))"
$pngs = @(Get-ChildItem -Path $capturas -Filter '*.png' -ErrorAction SilentlyContinue)
Comprobar ($pngs.Count -ge 8) "capturas de la ventana en vivo: $($pngs.Count) PNG en $capturas"
$pngs | ForEach-Object { Decir "    $($_.Name)" }

if ($fallos.Count -eq 0) { Decir "RESULTADO: BIEN - la App crea, une, comprueba la paridad, importa la campana, reparte como BG3, pasa el testigo y lleva una mision de 4 jugadores con demonios de verdad, sin el juego."; exit 0 }
Decir "RESULTADO: FALLO ($($fallos.Count))"; $fallos | ForEach-Object { Decir "  - $_" }; Decir "Salida completa: $(Join-Path $pasada 'salida-pruebas.txt')"; exit 1
