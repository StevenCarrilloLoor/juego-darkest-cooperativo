<#
e2e_h5b.ps1 - PRUEBA DE ACEPTACION del paquete H5b: LA APP ABRE Y MANEJA EL JUEGO REAL.

Que hace (una orden; cada pasada la lleva el conductor herramientas\e2e_h5b\Conductor, que usa la LOGICA DE LA APP):
  Ana  (anfitriona, J1, LIDER) = AppCooperativa SIN VENTANA + su demonio; el juego P del laboratorio lo abre LA APP
                                 (su demonio con --juego-*), con la partida herramientas\e2e_h4\estados\ruinas-casi-completa;
  Beto (unirse,     J2)        = AppCooperativa SIN VENTANA + su demonio; el juego Q lo abre SU App (otra partida:
                                 le llega la de Ana por trasplante).
  Dos demonios en 127.0.0.1 con puerto efimero. La App de Ana comprueba y prepara el juego real, crea la partida, reparte
  como Baldur's Gate 3 (equitativo), pasa el testigo de lider a J1 y abre la expedicion. La lider decide POR SU APP
  (OrdenesDelLider): rooC -> ir rooF -> escombros -> COMBATE cooperativo (cada heroe lo juega su duenio EN SU JUEGO, por
  el camino del jugador) -> botin -> mision completada -> fin -> pueblo. En la orden de lider -EnOrden se estropea el
  `rules` de Beto (orden de pruebas, por la consola de su App): la barrera lo canta y se repara sola.
Que comprueba: (a) mismos COMMIT en los dos demonios, cada accion de su duenio, heroes de los dos en combate;
  (b) tiradas y sucesos de los registros de los dos juegos identicos; (c) barreras iguales; (d) los dos juegos acaban en
  el pueblo; (e) la desincronizacion provocada, cantada y reparada; (f) nada vivo y la huella real intacta; (g) lo que
  dijo el indicador de cada App (abriendo tu juego, recibiendo la partida, en la mazmorra, reparando); (h) la vista de
  cada App tiene los nombres REALES de los heroes (los mismos que lee estado_partida.py del laboratorio) y cuenta lo que
  hizo el otro con esos nombres; (i) donde iria la superposicion: encima de la ventana real del juego.
Lo que NO hace: no abre ventanas en el escritorio (los juegos van a -window_pos 6000 200; las Apps sin ventana), no toca
  A, B ni R, no lanza la version de Steam, no abre el 34333, no toca el cortafuegos, no mata ningun proceso, no borra
  nada. Antes de cada juego: lab.py memoria y lab.py estado; si hay otra instancia viva, espera y mira cada 2 minutos.

Uso:  powershell -NoProfile -ExecutionPolicy Bypass -File "<...>\Cooperativo DD1\herramientas\e2e_h5b\e2e_h5b.ps1" -Pasadas 2
Opciones: -Pasadas <n> (1), -Fallo derivar|ninguno (derivar), -EnOrden <n> (2), -SinCompilar, -Laboratorio <carpeta>,
  -EsperaMinutos <m> (90).
Sale con 0 si TODAS las pasadas dan BIEN. Cada pasada deja su carpeta en herramientas\e2e_h5b\ejecuciones\.
Este fichero va en ASCII a proposito (PowerShell 5.1 lee mal los acentos sin marca BOM).
#>
param(
    [int]$Pasadas = 1,
    [ValidateSet('derivar', 'ninguno')][string]$Fallo = 'derivar',
    [int]$EnOrden = 2,
    [string]$Laboratorio = '',
    [switch]$SinCompilar,
    [int]$EsperaMinutos = 90
)

$ErrorActionPreference = 'Stop'
$env:PYTHONDONTWRITEBYTECODE = '1'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'; $env:DOTNET_NOLOGO = '1'
$aqui = Split-Path -Parent $MyInvocation.MyCommand.Path
$proyecto = Split-Path -Parent (Split-Path -Parent $aqui)
if ($Laboratorio -eq '') { $Laboratorio = Join-Path (Split-Path -Parent $proyecto) 'Darkest Laboratorio' }
$labPy = Join-Path $Laboratorio 'lab.py'
$conductor = Join-Path $aqui 'Conductor\bin\Debug\net9.0-windows\e2e_h5b_conductor.exe'
$agenteDeLaPrueba = Join-Path $aqui 'agente'
function Decir([string]$texto) { Write-Host $texto }

Decir "=== e2e_h5b: $Pasadas pasada(s) de la App con el JUEGO REAL (dos Apps sin ventana, juegos P y Q) ($(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')) ==="
if (-not (Test-Path -LiteralPath $labPy)) { Decir "RESULTADO: FALLO (no encuentro el laboratorio: $labPy)"; exit 1 }
$antes = @(Get-NetTCPConnection -State Listen | Select-Object -ExpandProperty LocalPort -Unique | Sort-Object)
Decir "[0] Puertos TCP en escucha antes: $($antes.Count) distintos. El 34333 (defecto del cooperativo) esta $(if ($antes -contains 34333) { 'EN USO por otro' } else { 'libre' }) y esta prueba NO lo abre: 127.0.0.1 con puerto 0 (efimero)."
$huellaAntes = (& python $labPy huella | ConvertFrom-Json)
Decir "[0] Huella de las partidas REALES antes: $($huellaAntes.huella) ($($huellaAntes.ficheros) ficheros)"
if ($huellaAntes.huella -ne 'e3886ab2bee39fbb420589b184a5e89fe8c19f5901717e7115b2a12618a50b70' -or $huellaAntes.ficheros -ne 51) { Decir "RESULTADO: FALLO (la huella real no es la esperada: no se lanza nada)"; exit 1 }

if (-not $SinCompilar) {
    Decir "[0] Compilando la solucion (Debug: demonio y logica de la App), el conductor y el agente (Release, a una carpeta aparte)..."
    $vivas = @((& python $labPy memoria | ConvertFrom-Json).instancias_vivas)
    if ($vivas -contains 'P' -or $vivas -contains 'Q') { Decir "RESULTADO: FALLO (P o Q estan vivas: cerrarlas con lab.py cerrar antes de compilar)"; exit 1 }
    $c = & dotnet build (Join-Path $proyecto 'src\DDCoop.sln') -nodeReuse:false -p:UseSharedCompilation=false -v:q 2>&1
    if ($LASTEXITCODE -ne 0) { $c | Select-Object -Last 20 | ForEach-Object { Decir "    $_" }; Decir "RESULTADO: FALLO (no compila la solucion)"; exit 1 }
    $c = & dotnet build (Join-Path $aqui 'Conductor\Conductor.csproj') -nodeReuse:false -p:UseSharedCompilation=false -v:q 2>&1
    if ($LASTEXITCODE -ne 0) { $c | Select-Object -Last 20 | ForEach-Object { Decir "    $_" }; Decir "RESULTADO: FALLO (no compila el conductor)"; exit 1 }
    # El agente en Release a una carpeta APARTE (la de src\DDCoop.Agente\bin\Release la puede tener cargada el laboratorio);
    # los juegos de ESTA prueba cargan SIEMPRE una copia (herramientas\e2e_h5b\agente).
    $origen = Join-Path $aqui 'agente-compilado'
    $c = & dotnet build (Join-Path $proyecto 'src\DDCoop.Agente\DDCoop.Agente.csproj') -c Release -o $origen -nodeReuse:false -p:UseSharedCompilation=false -v:q 2>&1
    if ($LASTEXITCODE -ne 0) { $c | Select-Object -Last 20 | ForEach-Object { Decir "    $_" }; Decir "RESULTADO: FALLO (no compila el agente)"; exit 1 }
    New-Item -ItemType Directory -Force -Path $agenteDeLaPrueba | Out-Null
    Get-ChildItem -LiteralPath $origen -Filter 'DDCoop.Agente.*' | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $agenteDeLaPrueba -Force }
    Decir "  [ok] compilados; el agente que cargan los juegos de la prueba: $agenteDeLaPrueba\DDCoop.Agente.dll ($((Get-Item (Join-Path $agenteDeLaPrueba 'DDCoop.Agente.dll')).LastWriteTime.ToString('HH:mm:ss')))"
}
foreach ($f in $conductor, (Join-Path $agenteDeLaPrueba 'DDCoop.Agente.dll')) { if (-not (Test-Path -LiteralPath $f)) { Decir "RESULTADO: FALLO (no existe $f)"; exit 1 } }

# [D6, 20-oct-2026] El 34333 se VIGILA durante toda la prueba (antes: una sola foto al final, que no veia a quien lo abriera
# y lo cerrara a mitad). Otro proceso sin ventana que acaba solo: herramientas\comun\vigia-34333.ps1.
. (Join-Path $proyecto 'herramientas\comun\vigia-34333.ps1')
$vigia34333 = Iniciar-VigiaDel34333 -Carpeta (Join-Path $aqui 'ejecuciones') -MaxMinutos ($Pasadas * ($EsperaMinutos + 30) + 30)
Decir "[0] Vigilando el 34333 durante la prueba (cada 2 s): $($vigia34333.Muestras)"

$resultados = @()
for ($k = 1; $k -le $Pasadas; $k++) {
    $marca = Get-Date -Format 'yyyyMMdd-HHmmss'
    $pasada = Join-Path $aqui "ejecuciones\$marca-$Fallo"
    New-Item -ItemType Directory -Force -Path $pasada | Out-Null
    Decir ""
    Decir "##### PASADA $k de $Pasadas -> $pasada"
    & $conductor --proyecto $proyecto --laboratorio $Laboratorio --pasada $pasada --agente (Join-Path $agenteDeLaPrueba 'DDCoop.Agente.dll') --fallo $Fallo --en-orden $EnOrden --espera-minutos $EsperaMinutos
    $codigo = $LASTEXITCODE
    $numeros = (Get-Content -LiteralPath (Join-Path $pasada 'salida-conductor.txt') -Encoding UTF8 | Where-Object { $_ -match '^NUMEROS ' } | Select-Object -Last 1)
    $resultados += [pscustomobject]@{ Pasada = $k; Codigo = $codigo; Carpeta = $pasada; Numeros = $numeros }
}

Decir ""
Decir "=== RESUMEN de las $Pasadas pasada(s) ==="
foreach ($r in $resultados) { Decir ("  pasada {0}: {1}  {2}  ({3})" -f $r.Pasada, $(if ($r.Codigo -eq 0) { 'BIEN ' } else { "FALLO (codigo $($r.Codigo))" }), $r.Numeros, $r.Carpeta) }
$despues = @(Get-NetTCPConnection -State Listen | Select-Object -ExpandProperty LocalPort -Unique | Sort-Object)
$demonios = @(Get-Process -Name 'DDCoop.Demonio' -ErrorAction SilentlyContinue).Count
# [m2, paquete 16-oct-2026] El BIEN mira tambien que nadie abriera el 34333 durante la prueba y que no quede ninguna
# instancia del laboratorio viva (antes solo lo decia, sin contarlo para el resultado). [D6] Con el vigia, no una foto.
$puerto34333 = Parar-VigiaDel34333 $vigia34333
$abrio34333 = -not $puerto34333.Bien
Decir "  $($puerto34333.Frase); demonios vivos: $demonios"
$estado = (& python $labPy estado | ConvertFrom-Json)
$vivasDespues = @($estado | Where-Object { $_.viva } | ForEach-Object { $_.raiz })
Decir "  instancias del laboratorio vivas: $(if ($vivasDespues.Count -eq 0) { 'ninguna' } else { $vivasDespues -join ', ' })"
$huella = (& python $labPy huella | ConvertFrom-Json)
Decir "  huella de las partidas REALES: $($huella.huella) ($($huella.ficheros) ficheros)"
$bien = @($resultados | Where-Object { $_.Codigo -eq 0 }).Count
if ($bien -eq $Pasadas -and $demonios -eq 0 -and -not $abrio34333 -and $vivasDespues.Count -eq 0 -and $huella.huella -eq 'e3886ab2bee39fbb420589b184a5e89fe8c19f5901717e7115b2a12618a50b70' -and $huella.ficheros -eq 51) { Decir "RESULTADO: BIEN ($bien de $Pasadas pasadas)"; exit 0 }
Decir "RESULTADO: MAL ($bien de $Pasadas pasadas bien$(if ($abrio34333) { '; ' + $puerto34333.Frase })$(if ($vivasDespues.Count -gt 0) { '; quedan instancias vivas: ' + ($vivasDespues -join ', ') }))"; exit 1
