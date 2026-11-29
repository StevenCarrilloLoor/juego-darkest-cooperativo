<#
e2e_h4b.ps1 - PRUEBA DE ACEPTACION del paquete H4c: LA MISION MEDIANA COOPERATIVA EN DOS JUEGOS REALES (acampada con dos
duenos, objeto fuera de combate, trampa, hambre si salta, volver atras, andar hasta una baldosa, puerta, antorcha).

Que hace (una orden; cada pasada la lleva el conductor de e2e_h3 con --modo mision --plan media: Conductor\MisionMedia.cs):
  Ana  (anfitrion, J1, LIDER) = demonio + juego P con el estado herramientas\e2e_h4\estados\ruinas-media-entrada
       (Ruinas, explorar, MEDIANA, recien embarcada: sala de entrada rooK, una lena);
  Beto (unirse,   J2)         = demonio + juego Q con OTRA partida (pueblo-semana1): le llega la de Ana por trasplante.
  Reparto J1 = H1 y H2, J2 = H7 y H8; token de lider J1. Ruta: rooK -> coKP (saco: VOLVER ATRAS a rooK y otra vez; el
  saco a mano) -> rooP (ACAMPAR: cada habilidad la decide el DUENO de su heroe por SU consola; DESCANSO; emboscada si
  sale) -> coPQ (mochila: ANDAR hasta la baldosa 5 pasando los pinchos: ocultos SALTAN, vistos se DESARMAN) -> PUERTA ->
  rooQ (combate; botin; cofre; OBJETO comida sobre un heroe; ANTORCHA) -> rooP -> coKP (HAMBRE si ya toca) -> rooK ->
  RETIRADA al pueblo. En la orden de lider -EnOrden se estropea el `rules` de Beto tras sellar.
Que comprueba: lo mismo que e2e_h4 (a..f) y ademas (g) acampada con los cuatro sub-turnos aplicados en los dos y cada uno
  decidido por el dueno de su heroe, descanso; (h) objeto gastado en los dos; (i) una trampa por el camino; (j) volver
  atras; (k) andar y puerta. El hambre y la antorcha se cuentan si aplican (dependen de la ruta y de la luz).
Lo que NO hace: no toca A y B del laboratorio, no lanza la version de Steam, no abre el 34333, no toca el cortafuegos, no
  mata ningun proceso, no borra nada. Guarda de memoria `lab.py memoria` antes de cada juego (hasta 4 instancias NO:
  con A y B vivas espera); si no deja, espera 5 minutos y repite (hasta -EsperaDeMemoriaMinutos).

Uso:  powershell -NoProfile -ExecutionPolicy Bypass -File "<...>\Cooperativo DD1\herramientas\e2e_h4\e2e_h4b.ps1" -Pasadas 3
Opciones: como e2e_h4.ps1 (-Pasadas, -Fallo, -EnOrden (3; con -Plan trampa, 2: ver abajo), -Solo, -SinCompilar,
  -Laboratorio, -EsperaDeMemoriaMinutos, -PlazoBarrera) y -Plan media|fin|trampa (fin: -EstadoP <carpeta de partida> -Ruta
  sala,sala: la mision se COMPLETA en la ultima sala y la lider da FIN; trampa: lo mismo desde un estado con una trampa VISTA
  por delante, que la lider desarma, p. ej. -EstadoP <proyecto>\herramientas\e2e_h4\estados\medir-coPQ-trampa-vista
  -Ruta rooQ -Destino rooQ). [28-nov-2026] Con -Plan trampa y SIN -EnOrden la desincronizacion se provoca en la orden 2
  (la de la trampa), no en la 3: desde el arreglo A-1 del robo la lider da 4 ordenes (IrASala, Trampa, Botin, Retirar) y no
  5; provocada en la 3 (Botin coger), la reparacion recargaba justo antes de la retirada y la comprobacion (b) no tenia nada
  que comparar tras la ultima carga ("0 de 0": FALLO de la prueba, no del producto). En la 2, tras reparar quedan el combate
  de rooQ, el botin y la retirada (525/525 tiradas y 1225/1225 sucesos el 29-nov a las 00:02). (b) sigue exigiendo mas de 0. Con
  -EnOrden explicito manda el que se de. Sale con 0 si TODAS las pasadas dan BIEN. Cada pasada deja su carpeta en
  herramientas\e2e_h4\ejecuciones\<fecha>-<plan>-<fallo|solo>. Este fichero va en ASCII a proposito (PowerShell 5.1 lee
  mal los acentos sin marca BOM).
#>
param(
    [int]$Pasadas = 1,
    [ValidateSet('derivar', 'ninguno')][string]$Fallo = 'derivar',
    [int]$EnOrden = 3,
    [ValidateSet('media', 'fin', 'trampa')][string]$Plan = 'media',
    [string]$Destino = '',
    [ValidateSet('desarmar', 'pisar')][string]$Trampa = 'desarmar',
    [ValidateSet('comer', 'ayunar')][string]$Hambre = 'comer',
    [string]$EstadoP = '',
    [string]$Ruta = '',
    [string]$Laboratorio = '',
    [switch]$SinCompilar,
    [switch]$Solo,
    [int]$EsperaDeMemoriaMinutos = 90,
    [int]$PlazoBarrera = 120
)

$ErrorActionPreference = 'Stop'
# [28-nov-2026] El plan trampa provoca en la orden de la trampa (la 2) si no se pide otra: ver la cabecera.
if ($Plan -eq 'trampa' -and -not $PSBoundParameters.ContainsKey('EnOrden')) { $EnOrden = 2 }
$env:PYTHONDONTWRITEBYTECODE = '1'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'; $env:DOTNET_NOLOGO = '1'
$aqui = Split-Path -Parent $MyInvocation.MyCommand.Path
$proyecto = Split-Path -Parent (Split-Path -Parent $aqui)
if ($Laboratorio -eq '') { $Laboratorio = Join-Path (Split-Path -Parent $proyecto) 'Darkest Laboratorio' }
$labPy = Join-Path $Laboratorio 'lab.py'
$conductor = Join-Path $proyecto 'herramientas\e2e_h3\Conductor\bin\Debug\net9.0-windows\e2e_h3_conductor.exe'
$agenteDeLaPrueba = Join-Path $aqui 'agente'
function Decir([string]$texto) { Write-Host $texto }

Decir "=== e2e_h4b: $Pasadas pasada(s) de la MISION MEDIANA cooperativa en $(if ($Solo) { 'UN juego real' } else { 'dos juegos reales' }) ($(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')) ==="
if (-not (Test-Path -LiteralPath $labPy)) { Decir "RESULTADO: FALLO (no encuentro el laboratorio: $labPy)"; exit 1 }
$antes = @(Get-NetTCPConnection -State Listen | Select-Object -ExpandProperty LocalPort -Unique | Sort-Object)
Decir "[0] Puertos TCP en escucha antes: $($antes.Count) distintos. El 34333 (defecto del cooperativo) esta $(if ($antes -contains 34333) { 'EN USO por otro' } else { 'libre' }) y esta prueba NO lo abre: 127.0.0.1 con puerto 0 (efimero)."

if (-not $SinCompilar) {
    Decir "[0] Compilando el demonio (Debug), el conductor y el agente (Release)..."
    $vivas = @((& python $labPy memoria | ConvertFrom-Json).instancias_vivas)
    if ($vivas -contains 'P' -or $vivas -contains 'Q') { Decir "RESULTADO: FALLO (P o Q estan vivas: cerrarlas con lab.py cerrar antes de compilar)"; exit 1 }
    $c = & dotnet build (Join-Path $proyecto 'src\DDCoop.Demonio\DDCoop.Demonio.csproj') -nodeReuse:false -p:UseSharedCompilation=false -v:q 2>&1
    if ($LASTEXITCODE -ne 0) { $c | Select-Object -Last 20 | ForEach-Object { Decir "    $_" }; Decir "RESULTADO: FALLO (no compila el demonio)"; exit 1 }
    $c = & dotnet build (Join-Path $proyecto 'herramientas\e2e_h3\Conductor\Conductor.csproj') -nodeReuse:false -p:UseSharedCompilation=false -v:q 2>&1
    if ($LASTEXITCODE -ne 0) { $c | Select-Object -Last 20 | ForEach-Object { Decir "    $_" }; Decir "RESULTADO: FALLO (no compila el conductor)"; exit 1 }
    # El agente se compila en Release en su sitio; si otra instancia (la A, de otro trabajo) lo tuviera cargado, a una
    # carpeta aparte. Los juegos de ESTA prueba cargan SIEMPRE una COPIA (herramientas\e2e_h4\agente).
    $origen = Join-Path $proyecto 'src\DDCoop.Agente\bin\Release\net9.0'
    $c = & dotnet build (Join-Path $proyecto 'src\DDCoop.Agente\DDCoop.Agente.csproj') -c Release -nodeReuse:false -p:UseSharedCompilation=false -v:q 2>&1
    if ($LASTEXITCODE -ne 0) {
        Decir "    el agente no se pudo compilar en su sitio (lo tiene cargado otra instancia?): se compila a una carpeta aparte"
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
    $pasada = Join-Path $aqui "ejecuciones\$marca-$Plan-$(if ($Solo) { 'solo' } else { $Fallo })"
    New-Item -ItemType Directory -Force -Path $pasada | Out-Null
    Decir ""
    Decir "##### PASADA $k de $Pasadas -> $pasada"
    $extra = @(); if ($EstadoP -ne '') { $extra += @('--estado-p', $EstadoP) }; if ($Ruta -ne '') { $extra += @('--ruta', $Ruta) }; if ($Destino -ne '') { $extra += @('--destino', $Destino) }; $extra += @('--trampa', $Trampa, '--hambre', $Hambre)
    & $conductor --modo mision --plan $Plan @extra --proyecto $proyecto --laboratorio $Laboratorio --pasada $pasada --fallo $Fallo --en-orden $EnOrden --espera-memoria $EsperaDeMemoriaMinutos --plazo-barrera $PlazoBarrera --agente (Join-Path $agenteDeLaPrueba 'DDCoop.Agente.dll') --solo $(if ($Solo) { 'si' } else { 'no' })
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
