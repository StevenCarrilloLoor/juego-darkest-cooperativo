<#
probar-lanzador.ps1 - PRUEBA DE EXTREMO A EXTREMO del lanzador de un clic "Cooperativo Darkest Dungeon.exe", FUERA de
TRABAJOS GENERATIVOS (alli Defender no mira: regla 11 del CLAUDE.md global). SIN JUEGO.

Que hace:
  [0] lab.py huella (51 ficheros, e3886ab2...) y lab.py estado (F no puede estar viva); puertos 34333/33333/34334; el paquete
      tiene que llevar al lado su huella de referencia (<zip>.sha256, de crear-paquete.ps1) y cuadrar con ella (no se cambia).
  [1] compila el probador (herramientas\lanzador\Probador + src\DDCoop.Lanzador\Logica.cs y VistaDePasos.cs) con el csc.exe de
      Windows y corre sus pruebas de LOGICA (y las de lo que ensena la ventana, 28-nov-2026); con -Mutantes, ademas, 16 copias ROTAS a proposito de Logica.cs: cada una tiene que hacer fallar
      las pruebas (la fuente no se toca: los mutantes son copias en la carpeta de la prueba).
  [2] el e2e (probador e2e): copia el lanzador y el paquete a <carpeta>\prueba\publica (hace de C:\Users\Public\Documents\
      Cooperativo Darkest) y usa <carpeta>\prueba\local\DDCoop como carpeta de trabajo (hace de %LOCALAPPDATA%\DDCoop):
      (a) --comprobar con Documentos simulados en OneDrive: dice que use otro usuario (y no sigue);
      (a2) --comprobar en este PC: diria que lo prepara, sin hacer nada; (e) sin runtime 9 (simulado); (f) sin juego, (f2) con el
      juego a medias y (f3) sin Steam (un Steam de pega); (g) un paquete ROTO: ensena la linea del instalador con la aspa y para;
      (k) un .sha256 que no cuadra y (k2) uno que no se lee: para sin copiar nada; (n) sin zip y con lo preparado sin la App;
      (b) la primera vez: compara la huella con su .sha256, descomprime, instala con --destino-raiz/--destino-usuario = raices\F y
      usuarios\F del laboratorio (y la X de la ventana, pulsada a mitad, NO la cierra) y abre la App fuera de pantalla;
      (c) la segunda vez va directo a la App; (i) con la App abierta: el lanzador no abre otra (la pide ver) y la App abierta otra
      vez a mano sale con 3 sin tocar nada; (d0) con la App vieja abierta y un zip mas nuevo, para y pide cerrarla; (d) con el zip
      mas nuevo de pega (otro nombre, mismo contenido) vuelve a instalar sin borrar la version anterior y la nueva HEREDA sus datos
      (nombre, identidad) sin seguir enlaces ni copiar juego\raiz-espejo; (g) el fallo del instalador: que falla y UNA salida;
      [29-nov-2026] (d2) un paquete sin su .sha256 y (d3)-(d6) y (n2) los arranques siguientes (lo que no se pudo comprobar no
      se da por comprobado).
      En cada caso compara lo que dijo la ventana (leida desde fuera con WM_GETTEXT) con su registro, y mira lo que quedo en disco.
  [3] al acabar: ningun proceso de la prueba vivo, huella intacta, F sin vivir; copia la evidencia a
      herramientas\lanzador\ejecuciones\<sello>\.
Lo que NO hace: no lanza el juego, no abre ventanas en la pantalla (todo con --fuera-de-pantalla), no deja accesos en ningun
  escritorio, no toca el registro de Windows, no mata ningun proceso (WM_CLOSE o su propia salida), no borra nada.
Uso:  powershell -NoProfile -ExecutionPolicy Bypass -File herramientas\lanzador\probar-lanzador.ps1
          [-Exe <lanzador.exe>] [-Zip <paquete.zip>] [-Laboratorio <carpeta>] [-Carpeta <carpeta nueva>] [-Mutantes] [-SoloLogica]
      (sin -Exe: el de la carpeta entregas\lanzador-* mas nueva; sin -Zip: el entregas\DDCoop-para-amigos-*.zip mas nuevo que
       tenga su .sha256; sin -Carpeta: %TEMP%\ddcoop-probar-lanzador\<sello>). Sale con 0 si todo bien: "RESULTADO: BIEN".
Este fichero va en ASCII a proposito (PowerShell 5.1).
#>
param(
    [string]$Exe = '',
    [string]$Zip = '',
    [string]$Laboratorio = '',
    [string]$Carpeta = '',
    [switch]$Mutantes,
    [switch]$SoloLogica
)
$ErrorActionPreference = 'Stop'
$env:PYTHONDONTWRITEBYTECODE = '1'
$aqui = Split-Path -Parent $MyInvocation.MyCommand.Path
$proyecto = Split-Path -Parent (Split-Path -Parent $aqui)
if ($Laboratorio -eq '') { $Laboratorio = Join-Path (Split-Path -Parent $proyecto) 'Darkest Laboratorio' }
$labPy = Join-Path $Laboratorio 'lab.py'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$huellaBuena = 'e3886ab2bee39fbb420589b184a5e89fe8c19f5901717e7115b2a12618a50b70'
$sello = Get-Date -Format 'yyyyMMdd-HHmmss'
$fallos = 0
$transcripcion = New-Object System.Collections.Generic.List[string]
function Decir([string]$t) { Write-Host $t; $transcripcion.Add($t) }
function Mal([string]$t) { Decir "  [FALLO] $t"; $script:fallos++ }
function Ok([string]$t) { Decir "  [ok] $t" }

Decir "=== probar-lanzador.ps1 ($(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')) ==="

# ---- [0] Antes de nada ----------------------------------------------------------------------------------------------------
$huellaAntes = (& python $labPy huella | ConvertFrom-Json)
Decir "[0] Huella de las partidas REALES antes: $($huellaAntes.huella) ($($huellaAntes.ficheros) ficheros)"
if ($huellaAntes.huella -ne $huellaBuena -or $huellaAntes.ficheros -ne 51) { Decir 'RESULTADO: MAL (la huella real no es la esperada: no se hace nada)'; exit 1 }
$vivas = @((& python $labPy estado | ConvertFrom-Json) | Where-Object { $_.viva } | ForEach-Object { $_.raiz })
if ($vivas -contains 'F') { Decir 'RESULTADO: MAL (la instancia F esta viva: es de otra prueba; esperar a que acabe)'; exit 1 }
Decir "[0] Instancias del laboratorio vivas: $(if ($vivas.Count -eq 0) { 'ninguna' } else { $vivas -join ', ' }) (F no: se puede usar su raiz)"
function Puertos {
    $t = @(Get-NetTCPConnection -LocalPort 34333 -State Listen -ErrorAction SilentlyContinue | ForEach-Object { "TCP 34333 (pid $($_.OwningProcess))" })
    $u = @(Get-NetUDPEndpoint -LocalPort 33333, 34333, 34334 -ErrorAction SilentlyContinue | ForEach-Object { "UDP $($_.LocalPort) (pid $($_.OwningProcess))" })
    return @($t + $u)
}
$puertosAntes = @(Puertos)
Decir "[0] Puertos del cooperativo y del juego en uso antes: $(if ($puertosAntes.Count -eq 0) { 'ninguno' } else { $puertosAntes -join ', ' })"

if ($Zip -eq '') {
    # El mas nuevo por su NOMBRE (fecha y letra: 20261020b va despues de 20261020) entre los que llevan su .sha256.
    # ($Zip es [string]: una lista asignada a el se junta en un texto; por eso va primero a otra variable)
    $candidatos = @(Get-ChildItem -LiteralPath (Join-Path $proyecto 'entregas') -File -Filter 'DDCoop-para-amigos-*.zip' | Where-Object { Test-Path -LiteralPath ($_.FullName + '.sha256') } |
             Sort-Object Name | Select-Object -Last 1 | ForEach-Object { $_.FullName })
    if ($candidatos.Count -eq 0) { Decir 'RESULTADO: MAL (no hay ningun entregas\DDCoop-para-amigos-*.zip con su .sha256: crealo con crear-paquete.ps1)'; exit 1 }
    $Zip = $candidatos[0]
}
if (-not (Test-Path -LiteralPath $Zip)) { Decir "RESULTADO: MAL (no esta el paquete $Zip)"; exit 1 }
if (-not (Test-Path -LiteralPath "$Zip.sha256")) { Decir "RESULTADO: MAL (al paquete $Zip le falta su huella de referencia $Zip.sha256)"; exit 1 }
$hz = (Get-FileHash -LiteralPath $Zip -Algorithm SHA256).Hash
$referencia = ([regex]::Match([IO.File]::ReadAllText("$Zip.sha256"), '^\s*([0-9A-Fa-f]{64})')).Groups[1].Value.ToUpperInvariant()
if ($hz -ne $referencia) { Decir "RESULTADO: MAL (el paquete $Zip no cuadra con su .sha256: $hz frente a $referencia)"; exit 1 }
$huellaDelZip = $hz
Decir "[0] Paquete: $Zip (SHA-256 $hz = la de su .sha256; solo se lee y se copia)"
if ($Exe -eq '') {
    $ultima = @(Get-ChildItem -LiteralPath (Join-Path $proyecto 'entregas') -Directory -Filter 'lanzador-*' | Where-Object { $_.Name -notmatch '\.anterior-' -and (Test-Path -LiteralPath (Join-Path $_.FullName 'Cooperativo Darkest Dungeon.exe')) } | Sort-Object LastWriteTime | Select-Object -Last 1)
    if ($ultima.Count -eq 0) { Decir 'RESULTADO: MAL (no hay ningun entregas\lanzador-*: compilalo primero con herramientas\lanzador\compilar-lanzador.ps1)'; exit 1 }
    $Exe = Join-Path $ultima[0].FullName 'Cooperativo Darkest Dungeon.exe'
}
if (-not (Test-Path -LiteralPath $Exe)) { Decir "RESULTADO: MAL (no esta el lanzador $Exe)"; exit 1 }
Decir "[0] Lanzador: $Exe (SHA-256 $((Get-FileHash -LiteralPath $Exe -Algorithm SHA256).Hash), $((Get-Item -LiteralPath $Exe).LastWriteTime.ToString('yyyy-MM-dd HH:mm:ss')))"

if ($Carpeta -eq '') { $Carpeta = Join-Path $env:TEMP ('ddcoop-probar-lanzador\' + $sello) }
$Carpeta = [IO.Path]::GetFullPath($Carpeta)
if ($Carpeta -like '*TRABAJOS GENERATIVOS*') { Decir "RESULTADO: MAL (la prueba tiene que correr FUERA de TRABAJOS GENERATIVOS: $Carpeta)"; exit 1 }
if (Test-Path -LiteralPath $Carpeta) { Decir "RESULTADO: MAL (la carpeta de la prueba ya existe: $Carpeta; dame una nueva)"; exit 1 }
New-Item -ItemType Directory -Path $Carpeta | Out-Null
Decir "[0] Carpeta de la prueba (fuera de TRABAJOS GENERATIVOS): $Carpeta"

# ---- [1] El probador y las pruebas de logica (y los mutantes) ---------------------------------------------------------------
$logica = Join-Path $proyecto 'src\DDCoop.Lanzador\Logica.cs'
$fuentesProbador = @((Join-Path $aqui 'Probador\Probador.cs'), (Join-Path $aqui 'Probador\PruebasDeLogica.cs'),
    # [28-nov-2026] lo que ensena la ventana del lienzo (src\DDCoop.Lanzador\VistaDePasos.cs) y sus pruebas
    (Join-Path $aqui 'Probador\PruebasDeLaVentana.cs'), (Join-Path $proyecto 'src\DDCoop.Lanzador\VistaDePasos.cs'),
    # [29-nov-2026] lo que se VE sin abrir «Ver detalles» = lo que dice el registro (defecto 4 del revisor en contexto limpio)
    (Join-Path $aqui 'Probador\LoQueSeVe.cs'))
function Compilar-Probador([string]$salidaExe, [string]$logicaCs) {
    $a = @('/nologo', '/target:exe', '/platform:anycpu', '/codepage:65001', '/utf8output', '/warn:4', ('/out:' + $salidaExe),
        '/r:System.dll', '/r:System.Core.dll', '/r:System.Drawing.dll', '/r:System.IO.Compression.dll', '/r:System.IO.Compression.FileSystem.dll')
    $o = @(& $csc @a @fuentesProbador $logicaCs 2>&1 | ForEach-Object { "$_" })
    return @{ Codigo = $LASTEXITCODE; Salida = $o }
}
$dirProbador = Join-Path $Carpeta 'probador'
New-Item -ItemType Directory -Path $dirProbador | Out-Null
$probador = Join-Path $dirProbador 'probador.exe'
$c = Compilar-Probador $probador $logica
$avisosProbador = @($c.Salida | Where-Object { $_ -match ': warning CS\d+' }).Count
if ($c.Codigo -ne 0) { $c.Salida | ForEach-Object { Decir "    $_" }; Decir 'RESULTADO: MAL (no compila el probador)'; exit 1 }
Ok "[1] probador compilado ($avisosProbador avisos): $probador"
$sl = @(& $probador logica 2>&1 | ForEach-Object { "$_" })
$codigoLogica = $LASTEXITCODE
$sl | ForEach-Object { Decir "    $_" }
$okLogica = @($sl | Where-Object { $_ -match '^\s*\[ok\]' }).Count
if ($codigoLogica -eq 0 -and $okLogica -gt 0) { Ok "[1] pruebas de logica: $okLogica comprobaciones, 0 fallos" } else { Mal "[1] pruebas de logica: codigo $codigoLogica ($okLogica [ok])" }

if ($Mutantes) {
    # Cada mutante: pares (texto original -> texto roto) sobre una COPIA de Logica.cs. Tiene que hacer fallar las pruebas.
    $lista = @(
        @{ N = 'M1 Documentos: cualquier valor sigue al perfil'; R = @(, @('valor != null && valor.TrimStart().StartsWith("%USERPROFILE%", StringComparison.OrdinalIgnoreCase)', 'valor != null')) },
        @{ N = 'M2 Steam: StateFlags sin mirar el bit 4'; R = @(, @('return (banderas & 4) != 0 ? EstadoDelJuego.Instalado : EstadoDelJuego.AMedias;', 'return EstadoDelJuego.Instalado;')) },
        @{ N = 'M3 Paquetes: el mas VIEJO primero'; R = @(, @('.OrderByDescending(p => ClaveDeFecha(p.Nombre), StringComparer.Ordinal)', '.OrderBy(p => ClaveDeFecha(p.Nombre), StringComparer.Ordinal)')) },
        @{ N = 'M4 Comillas: sin doblar la barra del final'; R = @(, @("s.Append('\\', barras * 2);", "s.Append('\\', barras);")) },
        @{ N = 'M5 Runtime: vale cualquier version'; R = @(@('!n.StartsWith("9.", StringComparison.Ordinal)', 'false'), @(' || v.Major != 9) continue;', ') continue;')) },
        @{ N = 'M6 Instalador: sin --sin-escritorio'; R = @(, @('s.Append(" --sin-escritorio");', '')) },
        @{ N = 'M7 Instalador: todas las lineas como si llevaran la aspa'; R = @(, @('if (l.IndexOf(Aspa, StringComparison.Ordinal) >= 0) lineas.Add(l.Trim());', 'lineas.Add(l.Trim());')) },
        @{ N = 'M8 Opciones: una opcion sin valor se come la siguiente'; R = @(, @(' || args[i + 1].StartsWith("--", StringComparison.Ordinal)', '')) },
        @{ N = 'M9 Paquetes: sin la letra de version del mismo dia'; R = @(, @('? m.Groups[1].Value + m.Groups[2].Value : ""', '? m.Groups[1].Value : ""')) },
        @{ N = 'M10 Huella: vale cualquier texto de 64 letras'; R = @(, @('"^([0-9A-Fa-f]{64})(?![0-9A-Za-z])"', '"^(.{64})"')) },
        @{ N = 'M11 Diagnostico: corta tambien dentro de las comillas angulares'; R = @(, @('else if (c == ''.'' && dentro == 0 &&', 'else if (c == ''.'' &&')) },
        @{ N = 'M12 Contrato con la App: sin mayusculas'; R = @(, @('return c.ToUpperInvariant();', 'return c;')) },
        @{ N = 'M13 Herencia: sigue los enlaces'; R = @(, @('if (esEnlace) return true;', '')) },
        @{ N = 'M14 Instalador: sin --desde-el-lanzador'; R = @(, @('s.Append(" --desde-el-lanzador");', '')) },
        # [29-nov-2026, ronda 4] lo que consta en instalado.txt de la huella (leve 3 de la ronda 3 del revisor)
        @{ N = 'M15 instalado.txt: comprobada sin mirar la huella de referencia'; R = @(, @('comprobadaAlInstalar = instalada != null && referencia == instalada;', 'comprobadaAlInstalar = instalada != null;')) },
        @{ N = 'M16 instalado.txt: una huella cortada a medias vale'; R = @(, @('"^[0-9A-Fa-f]{64}$"', '"^[0-9A-Fa-f]+$"')) }
    )
    $original = [IO.File]::ReadAllText($logica, [Text.Encoding]::UTF8)
    $dirMut = Join-Path $Carpeta 'mutantes'
    New-Item -ItemType Directory -Path $dirMut | Out-Null
    $muertos = 0
    $k = 0
    foreach ($m in $lista) {
        $k++
        $texto = $original
        $aplicado = $true
        foreach ($par in $m.R) {
            if ($texto.IndexOf($par[0], [StringComparison]::Ordinal) -lt 0) { $aplicado = $false; break }
            $texto = $texto.Replace($par[0], $par[1])
        }
        if (-not $aplicado) { Mal "[1] mutante $($m.N): no se pudo aplicar (el texto original ya no esta en Logica.cs)"; continue }
        $cs = Join-Path $dirMut "Logica-M$k.cs"
        [IO.File]::WriteAllText($cs, $texto, (New-Object Text.UTF8Encoding($true)))
        $exeMut = Join-Path $dirMut "probador-M$k.exe"
        $cm = Compilar-Probador $exeMut $cs
        if ($cm.Codigo -ne 0) { Mal "[1] mutante $($m.N): no compila (se cuenta como no probado)"; continue }
        $sm = @(& $exeMut logica 2>&1 | ForEach-Object { "$_" })
        $codigoM = $LASTEXITCODE
        $cazadas = @($sm | Where-Object { $_ -match '\[FALLO\]' })
        if ($codigoM -ne 0 -and $cazadas.Count -gt 0) {
            $muertos++
            Ok "[1] mutante $($m.N): MUERTO ($($cazadas.Count) fallos; p. ej. $($cazadas[0].Trim()))"
        } else {
            Mal "[1] mutante $($m.N): SOBREVIVE (las pruebas no lo ven)"
        }
    }
    Decir "[1] mutantes: $muertos de $($lista.Count) muertos (la fuente Logica.cs no se ha tocado: SHA-256 $((Get-FileHash -LiteralPath $logica -Algorithm SHA256).Hash))"
}

if ($SoloLogica) {
    Decir ''
    if ($fallos -eq 0) { Decir "RESULTADO: BIEN (solo logica$(if ($Mutantes) { ' y mutantes' }); carpeta $Carpeta)"; exit 0 }
    Decir "RESULTADO: MAL ($fallos fallos; carpeta $Carpeta)"; exit 1
}

# ---- [2] El e2e -------------------------------------------------------------------------------------------------------------
$prueba = Join-Path $Carpeta 'prueba'
Decir ''
Decir "[2] e2e: $probador e2e ..."
$se = @(& $probador e2e --exe $Exe --zip $Zip --huella $huellaDelZip --laboratorio $Laboratorio --salida $prueba 2>&1 | ForEach-Object { "$_" })
$codigoE2e = $LASTEXITCODE
$se | ForEach-Object { Decir "    $_" }
$okE2e = @($se | Where-Object { $_ -match '^\s*\[ok\]' }).Count
$malE2e = @($se | Where-Object { $_ -match '^\s*\[FALLO\]' }).Count
if ($codigoE2e -eq 0 -and $okE2e -gt 0 -and $malE2e -eq 0) { Ok "[2] e2e: $okE2e comprobaciones, 0 fallos" } else { Mal "[2] e2e: codigo $codigoE2e, $okE2e [ok] y $malE2e [FALLO]" }

# ---- [3] Al acabar ----------------------------------------------------------------------------------------------------------
Decir ''
$quedan = @(Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.Path -and $_.Path.StartsWith($Carpeta + '\', [StringComparison]::OrdinalIgnoreCase) })
if ($quedan.Count -eq 0) { Ok '[3] ningun proceso de la prueba vivo' } else { Mal "[3] procesos de la prueba vivos (no se fuerzan): $(($quedan | ForEach-Object { "$($_.ProcessName) (pid $($_.Id))" }) -join ', ')" }
$puertosDespues = @(Puertos)
$nuevos = @($puertosDespues | Where-Object { $puertosAntes -notcontains $_ })
if ($nuevos.Count -eq 0) { Ok "[3] puertos: nadie nuevo en TCP 34333 ni UDP 33333/34333/34334 ($(if ($puertosDespues.Count -eq 0) { 'ninguno en uso' } else { $puertosDespues -join ', ' }))" } else { Mal "[3] puertos nuevos en uso: $($nuevos -join ', ')" }
$vivasDespues = @((& python $labPy estado | ConvertFrom-Json) | Where-Object { $_.viva } | ForEach-Object { $_.raiz })
if ($vivasDespues -notcontains 'F') { Ok "[3] instancias del laboratorio vivas: $(if ($vivasDespues.Count -eq 0) { 'ninguna' } else { $vivasDespues -join ', ' }) (F no; el juego no se ha lanzado)" } else { Mal '[3] la instancia F esta viva' }
$huella = (& python $labPy huella | ConvertFrom-Json)
if ($huella.huella -eq $huellaBuena -and $huella.ficheros -eq 51) { Ok "[3] huella de las partidas REALES despues: $($huella.huella) ($($huella.ficheros) ficheros), intacta" } else { Mal "[3] la huella real ha cambiado: $($huella.huella) ($($huella.ficheros))" }

# Evidencia dentro del proyecto (copias; la carpeta de la prueba se queda como esta).
$evidencia = Join-Path $aqui ('ejecuciones\' + $sello)
New-Item -ItemType Directory -Force -Path $evidencia | Out-Null
foreach ($f in @('prueba\salida-probador.txt', 'prueba\local\DDCoop\lanzador.log', 'prueba\local-paquete-roto\DDCoop\lanzador.log')) {
    $origen = Join-Path $Carpeta $f
    if (Test-Path -LiteralPath $origen) { Copy-Item -LiteralPath $origen -Destination (Join-Path $evidencia (($f -replace '\\', '_'))) }
}
$capturas = Join-Path $prueba 'capturas'
if (Test-Path -LiteralPath $capturas) { Copy-Item -LiteralPath $capturas -Destination (Join-Path $evidencia 'capturas') -Recurse }
Decir "[3] evidencia copiada a $evidencia"

Decir ''
if ($fallos -eq 0) { $final = "RESULTADO: BIEN (lanzador $Exe; carpeta $Carpeta)" } else { $final = "RESULTADO: MAL ($fallos fallos; carpeta $Carpeta)" }
Decir $final
$transcripcion | Set-Content -LiteralPath (Join-Path $evidencia 'probar-lanzador.txt') -Encoding UTF8
if ($fallos -eq 0) { exit 0 } else { exit 1 }
