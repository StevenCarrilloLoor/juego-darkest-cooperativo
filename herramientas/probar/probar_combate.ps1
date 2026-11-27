<#
probar_combate.ps1 - MODO MANUAL: el dueno juega, con su raton, el combate cooperativo en DOS juegos reales.
(Experimento X-10 del plan. Instrucciones para la persona: LEEME.md, en esta carpeta.)

Que hace (una orden, sin argumentos obligatorios; todo lo lleva el conductor de e2e_h3 con --modo manual):
  lo MISMO que la aceptacion herramientas\e2e_h3\e2e_h3.ps1 hasta dejar el combate abierto: guarda de memoria
  (lab.py memoria; si no deja, espera 5 minutos y repite), instantaneas (P = ruinas-entrada, Q = pueblo-semana1), dos
  demonios con sus juegos (Ana = anfitrion con P, Beto = invitado con Q), Ana va a la sala de encima, Beto llega por
  trasplante, reparto (J1 = heroes 1 y 2; J2 = 7 y 8) y `expedicion abrir`. A partir de ahi NO hay jugadores
  simulados ni fallo provocado: juega la persona. Las dos ventanas salen VISIBLES, de 1280x720, Ana a la izquierda
  y Beto a la derecha, sin activarse. La consola es el arbitro (castellano llano).
  Termina al acabar el combate, con Intro o con Ctrl+C: cierra la expedicion, manda `salir` a los dos demonios (cada
  uno cierra SU juego con WM_CLOSE; nunca se mata nada), comprueba que no queda nada vivo y que la huella de las
  partidas reales no cambio, y escribe el resumen. Todo queda en sesiones\<fecha>\ (ver su INDICE.txt).
Lo que NO hace: no toca las instancias A y B del laboratorio, no lanza la version de Steam, no abre el 34333 (solo
  127.0.0.1 con puerto 0), no toca el cortafuegos, no mata ningun proceso, no borra nada.

Uso:  powershell -NoProfile -ExecutionPolicy Bypass -File "<...>\Cooperativo DD1\herramientas\probar\probar_combate.ps1"
Opciones: -Prueba (interruptor de prueba: la <<persona>> es el guion, tres turnos y un Intro simulado; para probar
  ESTE modo sin nadie delante; no acredita el raton de verdad), -SinCompilar, -Laboratorio <carpeta>,
  -EsperaDeMemoriaMinutos <m> (60), -VentanaAna <x,y> (0,60), -VentanaBeto <x,y> (1280,60), -SinDevolverFoco.
IMPORTANTE: el conductor se llama SIN tuberias ni redirecciones: asi Ctrl+C le llega a el (que cierra con orden) y
  PowerShell no lo mata. Este fichero va en ASCII a proposito (PowerShell 5.1 lee mal los acentos sin marca BOM).
#>
param(
    [switch]$Prueba,
    [switch]$SinCompilar,
    [string]$Laboratorio = '',
    [int]$EsperaDeMemoriaMinutos = 60,
    [string]$VentanaAna = '0,60',
    [string]$VentanaBeto = '1280,60',
    [switch]$SinDevolverFoco
)

$ErrorActionPreference = 'Stop'
$env:PYTHONDONTWRITEBYTECODE = '1'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'; $env:DOTNET_NOLOGO = '1'
$aqui = Split-Path -Parent $MyInvocation.MyCommand.Path
$proyecto = Split-Path -Parent (Split-Path -Parent $aqui)
if ($Laboratorio -eq '') { $Laboratorio = Join-Path (Split-Path -Parent $proyecto) 'Darkest Laboratorio' }
$e2e = Join-Path $proyecto 'herramientas\e2e_h3'
$conductor = Join-Path $e2e 'Conductor\bin\Debug\net9.0-windows\e2e_h3_conductor.exe'
$demonio = Join-Path $proyecto 'src\DDCoop.Demonio\bin\Debug\net9.0-windows\DDCoop.Demonio.exe'
$agente = Join-Path $e2e 'agente\DDCoop.Agente.dll'

if (-not (Test-Path -LiteralPath (Join-Path $Laboratorio 'lab.py'))) { Write-Host "No puedo empezar: no encuentro el laboratorio en $Laboratorio"; exit 3 }
$vivos = @(Get-Process -Name 'DDCoop.Demonio', 'e2e_h3_conductor' -ErrorAction SilentlyContinue)
if ($vivos.Count -gt 0) { Write-Host "No puedo empezar: ya hay una prueba del cooperativo en marcha (procesos: $(($vivos | ForEach-Object { $_.ProcessName + ' ' + $_.Id }) -join ', ')). Espera a que termine."; exit 3 }

if (-not $SinCompilar) {
    Write-Host "Preparando el programa (unos 15 s)..."
    $c = & dotnet build (Join-Path $proyecto 'src\DDCoop.Demonio\DDCoop.Demonio.csproj') -nodeReuse:false -p:UseSharedCompilation=false -v:q 2>&1
    if ($LASTEXITCODE -ne 0) { $c | Select-Object -Last 20 | ForEach-Object { Write-Host "    $_" }; Write-Host "No puedo empezar: no compila el demonio."; exit 3 }
    $c = & dotnet build (Join-Path $e2e 'Conductor\Conductor.csproj') -nodeReuse:false -p:UseSharedCompilation=false -v:q 2>&1
    if ($LASTEXITCODE -ne 0) { $c | Select-Object -Last 20 | ForEach-Object { Write-Host "    $_" }; Write-Host "No puedo empezar: no compila el conductor."; exit 3 }
}
# El agente NO se compila aqui: los juegos cargan la copia que dejo la aceptacion (herramientas\e2e_h3\agente).
foreach ($f in $conductor, $demonio, $agente) {
    if (-not (Test-Path -LiteralPath $f)) { Write-Host "No puedo empezar: falta $f (pasa antes una vez herramientas\e2e_h3\e2e_h3.ps1, que lo deja todo compilado)."; exit 3 }
}

$sesion = Join-Path $aqui ("sesiones\" + (Get-Date -Format 'yyyyMMdd-HHmmss') + $(if ($Prueba) { '-prueba' } else { '' }))
New-Item -ItemType Directory -Force -Path $sesion | Out-Null

# SIN tuberias ni redirecciones (ver la cabecera): la consola es del arbitro y Ctrl+C lo atiende el conductor.
& $conductor --modo manual --proyecto $proyecto --laboratorio $Laboratorio --pasada $sesion --espera-memoria $EsperaDeMemoriaMinutos --prueba $(if ($Prueba) { 'si' } else { 'no' }) --ventana-ana $VentanaAna --ventana-beto $VentanaBeto --devolver-foco $(if ($SinDevolverFoco) { 'no' } else { 'si' })
exit $LASTEXITCODE
