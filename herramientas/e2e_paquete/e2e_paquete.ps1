<#
e2e_paquete.ps1 - PRUEBA DE ACEPTACION del paquete para amigos (A5p): ENSAYA AL AMIGO EN ESTE PC.

Que hace:
  [0] Mira los puertos y la huella de las partidas REALES; compila la solucion (Debug: la App de src de Ana), el conductor
      (herramientas\e2e_paquete\Conductor) y el 'Beto' (herramientas\e2e_paquete\Beto: carga la App DEL PAQUETE).
  [1] CREA el paquete con herramientas\paquete-amigo\crear-paquete.ps1 (en ejecuciones\<sello>-paquete\, con su revision:
      sin ficheros del juego ni rutas de este PC) y lo vuelve a revisar con revisar-paquete.ps1.
  Cada pasada (ejecuciones\<sello>-<fallo>\): DESCOMPRIME el zip en una carpeta nueva (amigo\), ejecuta SU Instalar.bat
      con --raiz <lab>\raices\F --usuario <lab>\usuarios\F --sin-escritorio (la raiz del amigo simulado, creada desde la
      instalacion real en solo lectura) y juega: Ana anfitriona con la App de src y la raiz P (partida
      herramientas\e2e_h4\estados\ruinas-casi-completa), Beto con la App DEL PAQUETE y la raiz F (le llega la campana por
      trasplante); combate cooperativo con heroes de los dos; tiradas, sucesos y barreras iguales; el indicador y la
      Actividad de cada App sin ningun codigo interno y con los nombres del juego; el rango de cada heroe, el del combate.
Lo que NO hace: no abre ventanas en el escritorio (juegos en -window_pos 6000 200, Apps sin ventana), no deja nada en el
  escritorio (--sin-escritorio), no lanza la version de Steam, no abre el 34333, no toca el cortafuegos, no mata ningun
  proceso, no borra nada. Antes de cada juego: lab.py memoria y lab.py estado (otra instancia viva = esperar).
Uso:  powershell -NoProfile -ExecutionPolicy Bypass -File "<...>\Cooperativo DD1\herramientas\e2e_paquete\e2e_paquete.ps1" -Pasadas 2
Opciones: -Pasadas <n> (1), -Fallo derivar|ninguno (derivar), -EnOrden <n> (2), -SinCompilar, -Laboratorio <carpeta>,
  -EsperaMinutos <m> (90), -Zip <paquete.zip> (probar ese paquete en vez de crear uno).
Sale con 0 solo si TODAS las pasadas dan BIEN, nadie abrio el 34333 (vigilado cada 2 s durante toda la prueba y una vez al
acabar: herramientas\comun\vigia-34333.ps1), no queda ninguna instancia viva y la huella real no cambia. Este fichero va en ASCII a proposito (PowerShell 5.1 lee mal los acentos sin marca BOM).
#>
param(
    [int]$Pasadas = 1,
    [ValidateSet('derivar', 'ninguno')][string]$Fallo = 'derivar',
    [int]$EnOrden = 2,
    [string]$Laboratorio = '',
    [switch]$SinCompilar,
    [int]$EsperaMinutos = 90,
    [string]$Zip = ''
)

$ErrorActionPreference = 'Stop'
$env:PYTHONDONTWRITEBYTECODE = '1'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'; $env:DOTNET_NOLOGO = '1'
$aqui = Split-Path -Parent $MyInvocation.MyCommand.Path
$proyecto = Split-Path -Parent (Split-Path -Parent $aqui)
if ($Laboratorio -eq '') { $Laboratorio = Join-Path (Split-Path -Parent $proyecto) 'Darkest Laboratorio' }
$labPy = Join-Path $Laboratorio 'lab.py'
$conductor = Join-Path $aqui 'Conductor\bin\Debug\net9.0-windows\e2e_paquete_conductor.exe'
$beto = Join-Path $aqui 'Beto\bin\Debug\net9.0-windows\e2e_paquete_beto.exe'
$agenteDeAna = Join-Path $aqui 'agente'
$huellaBuena = 'e3886ab2bee39fbb420589b184a5e89fe8c19f5901717e7115b2a12618a50b70'
function Decir([string]$texto) { Write-Host $texto }

Decir "=== e2e_paquete: $Pasadas pasada(s) del amigo en este PC (paquete descomprimido + su Instalar.bat + App del paquete) ($(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')) ==="
if (-not (Test-Path -LiteralPath $labPy)) { Decir "RESULTADO: MAL (no encuentro el laboratorio: $labPy)"; exit 1 }
$antes = @(Get-NetTCPConnection -State Listen | Select-Object -ExpandProperty LocalPort -Unique | Sort-Object)
$udpAntes = @(Get-NetUDPEndpoint -LocalPort 33333, 34333, 34334 -ErrorAction SilentlyContinue | ForEach-Object { "$($_.LocalAddress):$($_.LocalPort)" })
Decir "[0] Puertos TCP en escucha antes: $($antes.Count) distintos. El 34333 esta $(if ($antes -contains 34333) { 'EN USO por otro' } else { 'libre' }) y esta prueba NO lo abre (127.0.0.1, puerto 0). UDP 33333/34333/34334 antes: $(if ($udpAntes.Count -eq 0) { 'nadie' } else { $udpAntes -join ', ' })"
$huellaAntes = (& python $labPy huella | ConvertFrom-Json)
Decir "[0] Huella de las partidas REALES antes: $($huellaAntes.huella) ($($huellaAntes.ficheros) ficheros)"
if ($huellaAntes.huella -ne $huellaBuena -or $huellaAntes.ficheros -ne 51) { Decir "RESULTADO: MAL (la huella real no es la esperada: no se lanza nada)"; exit 1 }

if (-not $SinCompilar) {
    Decir "[0] Compilando la solucion (Debug: la App de src y su demonio), el conductor y la App del paquete de Beto..."
    $c = & dotnet build (Join-Path $proyecto 'src\DDCoop.sln') -nodeReuse:false -p:UseSharedCompilation=false -v:q 2>&1
    if ($LASTEXITCODE -ne 0) { $c | Select-Object -Last 20 | ForEach-Object { Decir "    $_" }; Decir "RESULTADO: MAL (no compila la solucion)"; exit 1 }
    foreach ($p in 'Conductor\Conductor.csproj', 'Beto\Beto.csproj') {
        $c = & dotnet build (Join-Path $aqui $p) -nodeReuse:false -p:UseSharedCompilation=false -v:q 2>&1
        if ($LASTEXITCODE -ne 0) { $c | Select-Object -Last 20 | ForEach-Object { Decir "    $_" }; Decir "RESULTADO: MAL (no compila $p)"; exit 1 }
    }
    Decir "  [ok] compilados"
}
foreach ($f in $conductor, $beto) { if (-not (Test-Path -LiteralPath $f)) { Decir "RESULTADO: MAL (no existe $f)"; exit 1 } }
$sobrantes = @(Get-ChildItem -LiteralPath (Split-Path -Parent $beto) -Filter 'DDCoop.*.dll')
if ($sobrantes.Count -gt 0) { Decir "RESULTADO: MAL (junto al Beto hay $($sobrantes.Count) dll del cooperativo: no usaria las del paquete)"; exit 1 }

# [1] El paquete
if ($Zip -eq '') {
    $destinoPaquete = Join-Path $aqui ("ejecuciones\" + (Get-Date -Format 'yyyyMMdd-HHmmss') + '-paquete')
    Decir "[1] Creando el paquete en $destinoPaquete (crear-paquete.ps1)"
    $salida = & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $proyecto 'herramientas\paquete-amigo\crear-paquete.ps1') -Destino $destinoPaquete 2>&1
    $codigo = $LASTEXITCODE
    New-Item -ItemType Directory -Force -Path $destinoPaquete | Out-Null
    $salida | Set-Content -LiteralPath (Join-Path $destinoPaquete 'crear-paquete.txt') -Encoding UTF8
    if ($codigo -ne 0) { $salida | Select-Object -Last 25 | ForEach-Object { Decir "    $_" }; Decir "RESULTADO: MAL (crear-paquete.ps1 no dio bien)"; exit 1 }
    $linea = @($salida | Where-Object { "$_" -match '^PAQUETE ' } | Select-Object -Last 1)
    $Zip = ([regex]::Match("$linea", 'zip=(.+?\.zip) bytes=')).Groups[1].Value
    Decir "  [ok] $linea"
}
if (-not (Test-Path -LiteralPath $Zip)) { Decir "RESULTADO: MAL (no existe el zip $Zip)"; exit 1 }
$rev = & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $proyecto 'herramientas\paquete-amigo\revisar-paquete.ps1') -Zip $Zip 2>&1
$rev | ForEach-Object { Decir "    $_" }
$zipBien = ($LASTEXITCODE -eq 0)
if (-not $zipBien) { Decir "RESULTADO: MAL (la revision del zip no da bien)"; exit 1 }
# El agente de Ana: copia del del paquete (los juegos de la prueba cargan SIEMPRE una copia; nunca el de src\...\bin\Release).
Add-Type -AssemblyName System.IO.Compression.FileSystem
New-Item -ItemType Directory -Force -Path $agenteDeAna | Out-Null
$z = [System.IO.Compression.ZipFile]::OpenRead($Zip)
try {
    foreach ($e in $z.Entries | Where-Object { $_.FullName -match '/app/agente/DDCoop\.Agente\.' }) {
        [System.IO.Compression.ZipFileExtensions]::ExtractToFile($e, (Join-Path $agenteDeAna $e.Name), $true)
    }
} finally { $z.Dispose() }
Decir "  [ok] el agente que carga el juego de Ana: copia del del paquete en $agenteDeAna"

# [D6, 20-oct-2026] El 34333 se VIGILA durante toda la prueba (antes: una sola foto al final, que no veia a quien lo abriera
# y lo cerrara a mitad). Otro proceso sin ventana que acaba solo: herramientas\comun\vigia-34333.ps1.
. (Join-Path $proyecto 'herramientas\comun\vigia-34333.ps1')
$vigia34333 = Iniciar-VigiaDel34333 -Carpeta (Join-Path $aqui 'ejecuciones') -MaxMinutos ($Pasadas * ($EsperaMinutos + 30) + 30)
Decir "[1] Vigilando el 34333 durante la prueba (cada 2 s): $($vigia34333.Muestras)"

$resultados = @()
for ($k = 1; $k -le $Pasadas; $k++) {
    $marca = Get-Date -Format 'yyyyMMdd-HHmmss'
    $pasada = Join-Path $aqui "ejecuciones\$marca-$Fallo"
    New-Item -ItemType Directory -Force -Path $pasada | Out-Null
    Decir ""
    Decir "##### PASADA $k de $Pasadas -> $pasada"
    $amigo = Join-Path $pasada 'amigo'
    [System.IO.Compression.ZipFile]::ExtractToDirectory($Zip, $amigo)
    $paquete = @(Get-ChildItem -LiteralPath $amigo -Directory | Where-Object { $_.Name -like 'DDCoop-para-amigos-*' })[0].FullName
    Decir "  [ok] zip descomprimido en una carpeta nueva: $paquete"
    & $conductor --proyecto $proyecto --laboratorio $Laboratorio --pasada $pasada --agente (Join-Path $agenteDeAna 'DDCoop.Agente.dll') --paquete $paquete --beto $beto --fallo $Fallo --en-orden $EnOrden --espera-minutos $EsperaMinutos
    $codigo = $LASTEXITCODE
    $numeros = (Get-Content -LiteralPath (Join-Path $pasada 'salida-conductor.txt') -Encoding UTF8 | Where-Object { $_ -match '^NUMEROS ' } | Select-Object -Last 1)
    $resultados += [pscustomobject]@{ Pasada = $k; Codigo = $codigo; Carpeta = $pasada; Numeros = $numeros }
}

Decir ""
Decir "=== RESUMEN de las $Pasadas pasada(s) ==="
foreach ($r in $resultados) { Decir ("  pasada {0}: {1}  {2}  ({3})" -f $r.Pasada, $(if ($r.Codigo -eq 0) { 'BIEN ' } else { "FALLO (codigo $($r.Codigo))" }), $r.Numeros, $r.Carpeta) }
# [D6] Con el vigia de toda la prueba, no con una foto al final (la frase dice lo que se comprobo: muestras, horas y hueco).
$puerto34333 = Parar-VigiaDel34333 $vigia34333
$abrio34333 = -not $puerto34333.Bien
$demonios = @(Get-Process -Name 'DDCoop.Demonio', 'DDCoop.App', 'e2e_paquete_beto', 'e2e_paquete_conductor' -ErrorAction SilentlyContinue).Count
Decir "  $($puerto34333.Frase); procesos del cooperativo vivos: $demonios"
$estado = (& python $labPy estado | ConvertFrom-Json)
$vivasDespues = @($estado | Where-Object { $_.viva } | ForEach-Object { $_.raiz })
Decir "  instancias del laboratorio vivas: $(if ($vivasDespues.Count -eq 0) { 'ninguna' } else { $vivasDespues -join ', ' })"
$huella = (& python $labPy huella | ConvertFrom-Json)
Decir "  huella de las partidas REALES: $($huella.huella) ($($huella.ficheros) ficheros)"
Decir "  paquete probado: $Zip"
$bien = @($resultados | Where-Object { $_.Codigo -eq 0 }).Count
if ($bien -eq $Pasadas -and $zipBien -and -not $abrio34333 -and $demonios -eq 0 -and $vivasDespues.Count -eq 0 -and $huella.huella -eq $huellaBuena -and $huella.ficheros -eq 51) { Decir "RESULTADO: BIEN ($bien de $Pasadas pasadas)"; exit 0 }
Decir "RESULTADO: MAL ($bien de $Pasadas pasadas bien$(if ($abrio34333) { '; ' + $puerto34333.Frase })$(if ($vivasDespues.Count -gt 0) { '; quedan instancias vivas: ' + ($vivasDespues -join ', ') })$(if ($demonios -gt 0) { "; quedan $demonios procesos del cooperativo" }))"; exit 1
