<#
e2e_h3.ps1 - PRUEBA DE ACEPTACION del paquete E3b (hito H3'): EL COMBATE COOPERATIVO EN DOS JUEGOS REALES.

Que hace (una orden; cada pasada, entera, la lleva Conductor\e2e_h3_conductor.exe):
  Ana  (anfitrion, J1) = demonio + juego P del laboratorio con la instantanea ruinas-entrada;
  Beto (unirse,   J2) = demonio + juego Q con OTRA partida. Dos demonios como PROCESOS en 127.0.0.1, puerto efimero.
  Ana entra, va a la sala de encima (empieza el combate) y Beto llega alli POR TRASPLANTE. Reparto J1 = H1 y H2,
  J2 = H7 y H8. Se abre la expedicion (ronda de sincronizacion: recargan los dos) y se juega el combate ENTERO:
  cada «jugador» actua SOLO por el camino del jugador (CanalPorHiloRemoto: eventos de SDL metidos desde fuera; para
  el juego y para el agente, un raton y un teclado de verdad) y SOLO en su juego; el que no tiene el turno tambien lo
  intenta (la porteria por zonas se lo traga). Hay, al menos, una cura sobre un aliado, una habilidad sobre uno
  mismo, una en area y un pasar. A mitad se PROVOCA una desincronizacion en el juego de Beto (-Fallo derivar:
  basura en su generador battle sin sellar; -Fallo tragar: se traga una accion).
Que comprueba (sobre lo que imprime CADA proceso y sobre los registros de CADA juego; no se cree al Guardian):
  a) los dos juegos ejecutan las mismas acciones en el mismo orden (mismos COMMIT, aplicados en los dos);
  b) tiradas y sucesos del registro identicos accion a accion (huella del resumen de cada tramo + los app.log);
  c) huella de estado (partida en disco normalizada + battle) igual en cada barrera;
  d) victoria en los dos;
  e) la desincronizacion provocada se canta EN ESA barrera, atribuida a J2, se repara sola (ronda de sincronizacion)
     en lo que tarda una carga de campana (< 40 s) y el combate sigue hasta la victoria con todo igual;
  f) nada queda vivo (demonios y juegos terminan solos: `salir` -> WM_CLOSE) y la huella real no cambia.
Lo que NO hace: no toca las instancias A y B del laboratorio, no lanza la version de Steam, no abre el 34333, no toca
  el cortafuegos, no mata ningun proceso, no borra nada. Guarda de memoria: `lab.py memoria` antes de lanzar cada
  juego; si no deja, espera 5 minutos y repite (hasta -EsperaDeMemoriaMinutos); no se salta.

Uso:  powershell -NoProfile -ExecutionPolicy Bypass -File "<...>\Cooperativo DD1\herramientas\e2e_h3\e2e_h3.ps1"
Opciones: -Pasadas <n> (por defecto 1; la aceptacion pide 3), -Fallo derivar|tragar|ninguno, -EnAccion <n> (3),
  -SinCompilar, -Laboratorio <carpeta>, -EsperaDeMemoriaMinutos <m> (60), -PlazoBarrera <s> (60).
  -Solo = UN solo juego (P, todos los heroes de J1): para depurar captura y aplicacion cuando la guarda de memoria no
  deja lanzar el segundo; NO acredita nada entre dos juegos.
Sale con 0 si TODAS las pasadas dan BIEN. Cada pasada deja su carpeta en herramientas\e2e_h3\ejecuciones\.
#>
param(
    [int]$Pasadas = 1,
    [ValidateSet('derivar', 'tragar', 'ninguno')][string]$Fallo = 'derivar',
    [int]$EnAccion = 3,
    [string]$Laboratorio = '',
    [switch]$SinCompilar,
    [switch]$Solo,
    [int]$EsperaDeMemoriaMinutos = 60,
    [int]$PlazoBarrera = 60
)

$ErrorActionPreference = 'Stop'
$env:PYTHONDONTWRITEBYTECODE = '1'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'; $env:DOTNET_NOLOGO = '1'
$aqui = Split-Path -Parent $MyInvocation.MyCommand.Path
$proyecto = Split-Path -Parent (Split-Path -Parent $aqui)
if ($Laboratorio -eq '') { $Laboratorio = Join-Path (Split-Path -Parent $proyecto) 'Darkest Laboratorio' }
$labPy = Join-Path $Laboratorio 'lab.py'
$conductor = Join-Path $aqui 'Conductor\bin\Debug\net9.0-windows\e2e_h3_conductor.exe'
$agenteDeLaPrueba = Join-Path $aqui 'agente'
function Decir([string]$texto) { Write-Host $texto }

Decir "=== e2e_h3: $Pasadas pasada(s) del combate cooperativo en dos juegos reales ($(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')) ==="
if (-not (Test-Path -LiteralPath $labPy)) { Decir "RESULTADO: FALLO (no encuentro el laboratorio: $labPy)"; exit 1 }
$antes = @(Get-NetTCPConnection -State Listen | Select-Object -ExpandProperty LocalPort -Unique | Sort-Object)
Decir "[0] Puertos TCP en escucha antes: $($antes.Count) distintos. El 34333 (defecto del cooperativo) esta $(if ($antes -contains 34333) { 'EN USO por otro' } else { 'libre' }) y esta prueba NO lo abre: 127.0.0.1 con puerto 0 (efimero)."

if (-not $SinCompilar) {
    Decir "[0] Compilando el demonio (Debug), el agente (Release) y el conductor..."
    $vivas = @((& python $labPy memoria | ConvertFrom-Json).instancias_vivas)
    if ($vivas -contains 'P' -or $vivas -contains 'Q') { Decir "RESULTADO: FALLO (P o Q estan vivas: cerrarlas con lab.py cerrar antes de compilar)"; exit 1 }
    $c = & dotnet build (Join-Path $proyecto 'src\DDCoop.Demonio\DDCoop.Demonio.csproj') -nodeReuse:false -p:UseSharedCompilation=false -v:q 2>&1
    if ($LASTEXITCODE -ne 0) { $c | Select-Object -Last 20 | ForEach-Object { Decir "    $_" }; Decir "RESULTADO: FALLO (no compila el demonio)"; exit 1 }
    $c = & dotnet build (Join-Path $aqui 'Conductor\Conductor.csproj') -nodeReuse:false -p:UseSharedCompilation=false -v:q 2>&1
    if ($LASTEXITCODE -ne 0) { $c | Select-Object -Last 20 | ForEach-Object { Decir "    $_" }; Decir "RESULTADO: FALLO (no compila el conductor)"; exit 1 }
    # El agente se compila en Release en su sitio de siempre. Si otra instancia del laboratorio (la A, de otro trabajo)
    # lo tiene cargado, el fichero esta bloqueado: se compila entonces a una carpeta aparte. Los juegos de ESTA prueba
    # cargan SIEMPRE una COPIA (herramientas\e2e_h3\agente), para no bloquear nunca el de src\.
    $origen = Join-Path $proyecto 'src\DDCoop.Agente\bin\Release\net9.0'
    $c = & dotnet build (Join-Path $proyecto 'src\DDCoop.Agente\DDCoop.Agente.csproj') -c Release -nodeReuse:false -p:UseSharedCompilation=false -v:q 2>&1
    if ($LASTEXITCODE -ne 0) {
        Decir "    el agente no se pudo compilar en su sitio (¿lo tiene cargado otra instancia?): se compila a una carpeta aparte"
        $origen = Join-Path $aqui 'agente-compilado'
        $c = & dotnet build (Join-Path $proyecto 'src\DDCoop.Agente\DDCoop.Agente.csproj') -c Release -o $origen -nodeReuse:false -p:UseSharedCompilation=false -v:q 2>&1
        if ($LASTEXITCODE -ne 0) { $c | Select-Object -Last 20 | ForEach-Object { Decir "    $_" }; Decir "RESULTADO: FALLO (no compila el agente)"; exit 1 }
    }
    New-Item -ItemType Directory -Force -Path $agenteDeLaPrueba | Out-Null
    Get-ChildItem -LiteralPath $origen -Filter 'DDCoop.Agente.*' | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $agenteDeLaPrueba -Force }
    Decir "  [ok] compilados; el agente que cargan los juegos de la prueba: $agenteDeLaPrueba\DDCoop.Agente.dll ($((Get-Item (Join-Path $agenteDeLaPrueba 'DDCoop.Agente.dll')).LastWriteTime.ToString('HH:mm:ss')))"
}
foreach ($f in $conductor, (Join-Path $agenteDeLaPrueba 'DDCoop.Agente.dll')) { if (-not (Test-Path -LiteralPath $f)) { Decir "RESULTADO: FALLO (no existe $f)"; exit 1 } }

$resultados = @()
for ($k = 1; $k -le $Pasadas; $k++) {
    $marca = Get-Date -Format 'yyyyMMdd-HHmmss'
    $pasada = Join-Path $aqui "ejecuciones\$marca-$Fallo"
    New-Item -ItemType Directory -Force -Path $pasada | Out-Null
    Decir ""
    Decir "##### PASADA $k de $Pasadas -> $pasada"
    & $conductor --proyecto $proyecto --laboratorio $Laboratorio --pasada $pasada --fallo $Fallo --en-accion $EnAccion --espera-memoria $EsperaDeMemoriaMinutos --plazo-barrera $PlazoBarrera --solo $(if ($Solo) { 'si' } else { 'no' })
    $codigo = $LASTEXITCODE
    $numeros = (Get-Content -LiteralPath (Join-Path $pasada 'salida-conductor.txt') -Encoding UTF8 | Where-Object { $_ -match '^NUMEROS ' } | Select-Object -Last 1)
    $resultados += [pscustomobject]@{ Pasada = $k; Codigo = $codigo; Carpeta = $pasada; Numeros = $numeros }
}

Decir ""
Decir "=== RESUMEN de las $Pasadas pasada(s) ==="
foreach ($r in $resultados) { Decir ("  pasada {0}: {1}  {2}  ({3})" -f $r.Pasada, $(if ($r.Codigo -eq 0) { 'BIEN ' } else { "FALLO (codigo $($r.Codigo))" }), $r.Numeros, $r.Carpeta) }
$despues = @(Get-NetTCPConnection -State Listen | Select-Object -ExpandProperty LocalPort -Unique | Sort-Object)
Decir "  el 34333 $(if (($despues -contains 34333) -and -not ($antes -contains 34333)) { 'LO HA ABIERTO ALGUIEN durante la prueba' } else { 'no lo ha abierto esta prueba' }); demonios vivos: $(@(Get-Process -Name 'DDCoop.Demonio' -ErrorAction SilentlyContinue).Count)"
$huella = (& python $labPy huella | ConvertFrom-Json)
Decir "  huella de las partidas REALES: $($huella.huella) ($($huella.ficheros) ficheros)"
$bien = @($resultados | Where-Object { $_.Codigo -eq 0 }).Count
if ($bien -eq $Pasadas -and $huella.huella -eq 'e3886ab2bee39fbb420589b184a5e89fe8c19f5901717e7115b2a12618a50b70') { Decir "RESULTADO: BIEN ($bien de $Pasadas pasadas)"; exit 0 }
Decir "RESULTADO: FALLO ($bien de $Pasadas pasadas bien)"; exit 1
