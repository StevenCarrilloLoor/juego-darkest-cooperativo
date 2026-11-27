<#
e2e_h4.ps1 - PRUEBA DE ACEPTACION del paquete H4b: LA MISION COOPERATIVA FUERA DE COMBATE EN DOS JUEGOS REALES.

Que hace (una orden; cada pasada, entera, la lleva el conductor de e2e_h3 con --modo mision: Conductor\Mision.cs):
  Ana  (anfitrion, J1, LIDER) = demonio + juego P del laboratorio con la instantanea ruinas-entrada (sala rooH);
  Beto (unirse,   J2)         = demonio + juego Q con OTRA partida: le llega la de Ana por trasplante.
  Dos demonios como PROCESOS en 127.0.0.1 con puerto efimero. Reparto J1 = H1 y H2, J2 = H7 y H8; token de lider J1.
  La LIDER lleva la mision por la consola de su demonio (orden con sentido -> COMMIT del Guardian -> la aplican los
  DOS juegos por entrada sintetica -> barrera): rooH -> corH (curiosidad de pasillo) -> rooG (combate + curiosidad de
  sala) -> corG (escombros + combate) -> rooD -> RETIRADA al pueblo. Los combates los juega el DUENO de cada heroe en
  SU juego por el camino del jugador. En la orden de lider -EnOrden se estropea el `rules` de Beto tras sellar.
Que comprueba (sobre lo que imprime CADA proceso y sobre los registros de CADA juego; no se cree al Guardian):
  a) mismas ordenes con seq sin huecos, identicas en los dos, aplicadas en los dos; las de mazmorra, de la lider;
  b) tiradas y sucesos del registro identicos desde la primera orden tras la ultima carga;
  c) huella de estado (partida normalizada + battle) igual en cada barrera;
  d) la mision termina en los dos (retirada -> pueblo) y la expedicion se cierra sola;
  e) la desincronizacion provocada se canta en su barrera, atribuida a J2, y se repara sola;
  f) nada queda vivo (demonios y juegos terminan solos: `salir` -> WM_CLOSE) y la huella real no cambia.
Lo que NO hace: no toca las instancias A y B del laboratorio (de otro trabajo), no lanza la version de Steam, no abre el
  34333, no toca el cortafuegos, no mata ningun proceso, no borra nada. Guarda de memoria `lab.py memoria` antes de cada
  juego; si no deja, espera 5 minutos y repite (hasta -EsperaDeMemoriaMinutos); no se salta.
Ruinas es una mision CORTA: no admite acampada (la acampada no esta portada) y completarla pide 7 de 8 salas: se
  termina con la RETIRADA, que tambien lleva al pueblo y cierra la mision.

Uso:  powershell -NoProfile -ExecutionPolicy Bypass -File "<...>\Cooperativo DD1\herramientas\e2e_h4\e2e_h4.ps1" -Pasadas 3
Opciones: -Pasadas <n> (1), -Fallo derivar|ninguno (derivar), -EnOrden <n> (2: la orden de lider en la que se provoca),
  -Solo (UN juego, P, todos los heroes de J1: verifica las ordenes en el juego real sin el segundo; NO acredita nada
  entre dos juegos), -SinCompilar, -Laboratorio <carpeta>, -EsperaDeMemoriaMinutos <m> (90), -PlazoBarrera <s> (120).
Sale con 0 si TODAS las pasadas dan BIEN. Cada pasada deja su carpeta en herramientas\e2e_h4\ejecuciones\.
Este fichero va en ASCII a proposito (PowerShell 5.1 lee mal los acentos sin marca BOM).
#>
param(
    [int]$Pasadas = 1,
    [ValidateSet('derivar', 'ninguno')][string]$Fallo = 'derivar',
    [int]$EnOrden = 2,
    [string]$Laboratorio = '',
    [switch]$SinCompilar,
    [switch]$Solo,
    [int]$EsperaDeMemoriaMinutos = 90,
    [int]$PlazoBarrera = 120
)

$ErrorActionPreference = 'Stop'
$env:PYTHONDONTWRITEBYTECODE = '1'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'; $env:DOTNET_NOLOGO = '1'
$aqui = Split-Path -Parent $MyInvocation.MyCommand.Path
$proyecto = Split-Path -Parent (Split-Path -Parent $aqui)
if ($Laboratorio -eq '') { $Laboratorio = Join-Path (Split-Path -Parent $proyecto) 'Darkest Laboratorio' }
$labPy = Join-Path $Laboratorio 'lab.py'
$conductor = Join-Path $proyecto 'herramientas\e2e_h3\Conductor\bin\Debug\net9.0-windows\e2e_h3_conductor.exe'
$agenteDeLaPrueba = Join-Path $aqui 'agente'
function Decir([string]$texto) { Write-Host $texto }

Decir "=== e2e_h4: $Pasadas pasada(s) de la MISION cooperativa en $(if ($Solo) { 'UN juego real' } else { 'dos juegos reales' }) ($(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')) ==="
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
    $pasada = Join-Path $aqui "ejecuciones\$marca-$(if ($Solo) { 'solo' } else { $Fallo })"
    New-Item -ItemType Directory -Force -Path $pasada | Out-Null
    Decir ""
    Decir "##### PASADA $k de $Pasadas -> $pasada"
    & $conductor --modo mision --proyecto $proyecto --laboratorio $Laboratorio --pasada $pasada --fallo $Fallo --en-orden $EnOrden --espera-memoria $EsperaDeMemoriaMinutos --plazo-barrera $PlazoBarrera --agente (Join-Path $agenteDeLaPrueba 'DDCoop.Agente.dll') --solo $(if ($Solo) { 'si' } else { 'no' })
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
