<#
humo_app.ps1 - PRUEBA DE HUMO del DDCoop.App.exe DEL PAQUETE para amigos (D4, arreglos del paquete 20-oct-2026). SIN JUEGO.

Que hace: compila el arnes (herramientas\humo_app\Humo, fuera de la solucion) y con el:
  (1) descomprime el paquete en una carpeta nueva (ejecuciones\<sello>\amigo\) y ejecuta SU Instalar.bat con la raiz y el
      perfil del amigo simulado F del laboratorio (--raiz/--usuario/--sin-escritorio, como e2e_paquete: no crea enlaces nuevos);
  (2) a su app\datos\app.json solo le pone el nombre "Humo" y le quita la superposicion;
  (3) arranca SU DDCoop.App.exe con --fuera-de-pantalla (ventana en -32000,-32000, sin foco, sin boton en la barra de tareas,
      sin avisos) y mira desde fuera (Win32: controles y su registro) que cargo su app.json y ensena la pestana Sala;
  (4) la cierra con WM_CLOSE: tiene que terminar SOLA con codigo 0 (nunca se fuerza);
  (5) en otra copia SIN Instalar.bat, la App dice que no esta instalada (D1) y tambien se cierra con WM_CLOSE.
Lo que NO hace: no lanza el juego, no abre ventanas en el escritorio, no abre red, no deja nada en el escritorio, no mata ningun
  proceso, no borra nada. Antes y despues: lab.py huella (51 ficheros) y lab.py estado (F no puede estar viva).
Uso:  powershell -NoProfile -ExecutionPolicy Bypass -File herramientas\humo_app\humo_app.ps1 [-Zip <paquete.zip>] [-Laboratorio <carpeta>] [-SinCompilar]
      (sin -Zip: el .zip mas nuevo de entregas\). Sale con 0 si todo bien. Cada pasada deja su carpeta en ejecuciones\.
Este fichero va en ASCII a proposito (PowerShell 5.1).
#>
param(
    [string]$Zip = '',
    [string]$Laboratorio = '',
    [switch]$SinCompilar
)
$ErrorActionPreference = 'Stop'
$env:PYTHONDONTWRITEBYTECODE = '1'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'; $env:DOTNET_NOLOGO = '1'
$aqui = Split-Path -Parent $MyInvocation.MyCommand.Path
$proyecto = Split-Path -Parent (Split-Path -Parent $aqui)
if ($Laboratorio -eq '') { $Laboratorio = Join-Path (Split-Path -Parent $proyecto) 'Darkest Laboratorio' }
$labPy = Join-Path $Laboratorio 'lab.py'
$humo = Join-Path $aqui 'Humo\bin\Debug\net9.0-windows\humo_app.exe'
$huellaBuena = 'e3886ab2bee39fbb420589b184a5e89fe8c19f5901717e7115b2a12618a50b70'
function Decir([string]$t) { Write-Host $t }

if ($Zip -eq '') { $Zip = @(Get-ChildItem -LiteralPath (Join-Path $proyecto 'entregas') -Filter 'DDCoop-para-amigos-*.zip' | Sort-Object LastWriteTime | Select-Object -Last 1)[0].FullName }
Decir "=== humo_app.ps1: $Zip ($(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')) ==="
$huellaAntes = (& python $labPy huella | ConvertFrom-Json)
Decir "[0] Huella de las partidas REALES antes: $($huellaAntes.huella) ($($huellaAntes.ficheros) ficheros)"
if ($huellaAntes.huella -ne $huellaBuena -or $huellaAntes.ficheros -ne 51) { Decir "RESULTADO: MAL (la huella real no es la esperada: no se hace nada)"; exit 1 }
$vivas = @((& python $labPy estado | ConvertFrom-Json) | Where-Object { $_.viva } | ForEach-Object { $_.raiz })
if ($vivas -contains 'F') { Decir "RESULTADO: MAL (la instancia F esta viva: es de otra prueba; esperar a que acabe)"; exit 1 }
Decir "[0] Instancias vivas: $(if ($vivas.Count -eq 0) { 'ninguna' } else { $vivas -join ', ' }) (F no: se puede usar su raiz)"

if (-not $SinCompilar) {
    $c = & dotnet build (Join-Path $aqui 'Humo\Humo.csproj') -nodeReuse:false -p:UseSharedCompilation=false -v:q 2>&1
    if ($LASTEXITCODE -ne 0) { $c | Select-Object -Last 20 | ForEach-Object { Decir "    $_" }; Decir "RESULTADO: MAL (no compila el arnes)"; exit 1 }
    Decir "[0] arnes compilado: $humo"
}

$pasada = Join-Path $aqui ("ejecuciones\" + (Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Force -Path (Split-Path -Parent $pasada) | Out-Null
& $humo --zip $Zip --laboratorio $Laboratorio --salida $pasada
$codigo = $LASTEXITCODE

$quedan = @(Get-Process -Name 'DDCoop.App', 'DDCoop.Demonio', 'DDCoop.Instalador' -ErrorAction SilentlyContinue | Where-Object { $_.Path -and $_.Path.StartsWith($pasada, [StringComparison]::OrdinalIgnoreCase) })
Decir "  procesos de esta prueba vivos: $(if ($quedan.Count -eq 0) { 'ninguno' } else { ($quedan | ForEach-Object { "$($_.ProcessName) (pid $($_.Id))" }) -join ', ' })"
$huella = (& python $labPy huella | ConvertFrom-Json)
Decir "  huella de las partidas REALES despues: $($huella.huella) ($($huella.ficheros) ficheros)"
if ($codigo -eq 0 -and $quedan.Count -eq 0 -and $huella.huella -eq $huellaBuena -and $huella.ficheros -eq 51) { Decir "RESULTADO: BIEN (humo del DDCoop.App.exe del paquete; carpeta $pasada)"; exit 0 }
Decir "RESULTADO: MAL (codigo del arnes $codigo; procesos vivos $($quedan.Count); carpeta $pasada)"; exit 1
