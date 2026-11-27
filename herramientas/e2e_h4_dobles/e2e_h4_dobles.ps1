<#
e2e_h4_dobles.ps1 - Prueba de PUNTA A PUNTA del paquete H4a (mision cooperativa FUERA de combate) del Cooperativo DD1.

Que hace: arranca DOS demonios (DDCoop.Demonio.exe) como PROCESOS distintos en 127.0.0.1 con puerto efimero, cada
  uno con un JUEGO DE MENTIRA determinista (--juego-doble: Dobles.JuegoDoble con una MAZMORRA simulada; NO es el juego
  real ni lo lanza). Ana (anfitrion, Guardian) esta dentro de la mazmorra; Beto (unirse) en el menu.
  1. Beto se une y recibe la partida (alta en curso, como en E2).
  2. Ana fija el reparto (J1=1,2 J2=7,8), el TOKEN DE LIDER (J1) y abre la expedicion.
  3. Ana LLEVA LA MAZMORRA como lider: cada decision de navegacion es una ORDEN CON SENTIDO (ir a sala, abrir una
     curiosidad, coger botin, desarmar una trampa, comer, quitar un obstaculo, acampar, descansar, fin), ordenada por
     el Guardian (COMMIT con el conjunto de generadores) y aplicada por los DOS juegos, que mandan su barrera.
  4. En el combate del camino, cada turno de HEROE lo decide su dueno; en la ACAMPADA, cada habilidad de campamento la
     decide el DUENO de ese heroe (dos duenos en una sola pantalla).
  5. Al dar el FIN, la mision termina y el Guardian cierra la expedicion solo. Los dos demonios terminan solos.
Que comprueba (MEDIDO aqui, sobre lo que imprime cada proceso, no creyendo el veredicto del Guardian):
  - las lineas EVT BARRERA_MIA de Ana y de Beto son IDENTICAS en todos los puntos (seq, clase, actor, huella del
    resumen, huella de estado y cada generador): los dos juegos van iguales por toda la mazmorra;
  - los COMMIT que ve Beto son los que ordeno Ana, con seq 1, 2, 3... sin huecos;
  - cada orden de navegacion la dio el LIDER, y cada habilidad de campamento la propuso el DUENO de ese heroe;
  - la mision pasa por curiosidad, botin, trampa, hambre, un combate, acampada y obstaculo, y se cierra al dar el FIN.
Lo que NO hace: no lanza Darkest Dungeon, no toca el laboratorio, no abre el puerto 34333, no toca el cortafuegos,
  no mata nada. Los tiempos que imprime son de un juego de mentira: NO dicen nada del juego real.

Uso (una sola orden, desde cualquier carpeta):
  powershell -NoProfile -ExecutionPolicy Bypass -File "<...>\Cooperativo DD1\herramientas\e2e_h4_dobles\e2e_h4_dobles.ps1"
Opciones: -SinCompilar (usa el demonio ya compilado), -Reparacion todos|difieren (quien recarga; por defecto todos).
Sale con 0 si todo cuadra y con 1 si algo falla. Cada pasada deja su carpeta en herramientas\e2e_h4_dobles\ejecuciones\.
#>
param(
    [switch]$SinCompilar,
    [ValidateSet('todos', 'difieren')][string]$Reparacion = 'todos',
    [int]$PlazoSegundos = 40
)

$ErrorActionPreference = 'Stop'
$aqui = Split-Path -Parent $MyInvocation.MyCommand.Path
$proyecto = Split-Path -Parent (Split-Path -Parent $aqui)
$exe = Join-Path $proyecto 'src\DDCoop.Demonio\bin\Debug\net9.0-windows\DDCoop.Demonio.exe'
$fallos = New-Object System.Collections.Generic.List[string]
$demonios = @()

function Decir([string]$texto) { Write-Host $texto }
function Fallo([string]$texto) { $script:fallos.Add($texto); Write-Host "  [FALLO] $texto" }
function Bien([string]$texto) { Write-Host "  [ok] $texto" }
function Comprobar([bool]$condicion, [string]$texto) { if ($condicion) { Bien $texto } else { Fallo $texto } }

function Lanzar([string]$nombre, [string[]]$argumentos) {
    $info = New-Object System.Diagnostics.ProcessStartInfo
    $info.FileName = $exe
    $info.Arguments = ($argumentos | ForEach-Object { '"' + $_.TrimEnd('\') + '"' }) -join ' '
    $info.UseShellExecute = $false
    $info.CreateNoWindow = $true
    $info.RedirectStandardInput = $true
    $info.RedirectStandardOutput = $true
    $info.RedirectStandardError = $true
    $info.StandardOutputEncoding = [System.Text.Encoding]::UTF8
    $info.StandardErrorEncoding = [System.Text.Encoding]::UTF8
    $p = [System.Diagnostics.Process]::Start($info)
    $d = [pscustomobject]@{
        Nombre = $nombre; Proceso = $p; Lineas = New-Object System.Collections.Generic.List[string]
        Errores = New-Object System.Collections.Generic.List[string]
        Salida = $p.StandardOutput.ReadLineAsync(); Error = $p.StandardError.ReadLineAsync()
    }
    $script:demonios += $d
    Decir ("  {0}: pid {1}  {2}" -f $nombre, $p.Id, ($argumentos -join ' '))
    return $d
}

function Bombear($d) {
    while ($null -ne $d.Salida -and $d.Salida.IsCompleted) {
        $linea = $d.Salida.Result
        if ($null -eq $linea) { $d.Salida = $null } else { $d.Lineas.Add($linea); $d.Salida = $d.Proceso.StandardOutput.ReadLineAsync() }
    }
    while ($null -ne $d.Error -and $d.Error.IsCompleted) {
        $linea = $d.Error.Result
        if ($null -eq $linea) { $d.Error = $null } else { $d.Errores.Add($linea); $d.Error = $d.Proceso.StandardError.ReadLineAsync() }
    }
}

function EsperarDesde($d, [int]$desde, [string]$patron, [string]$que) {
    $limite = (Get-Date).AddSeconds($PlazoSegundos)
    while ($true) {
        Bombear $d
        for ($i = $desde; $i -lt $d.Lineas.Count; $i++) {
            $m = [regex]::Match($d.Lineas[$i], $patron)
            if ($m.Success) { return @{ M = $m; I = $i } }
        }
        if ((Get-Date) -gt $limite -or ($d.Proceso.HasExited -and $null -eq $d.Salida)) {
            Fallo "$($d.Nombre): no salio '$que' ($patron)"
            return $null
        }
        Start-Sleep -Milliseconds 20
    }
}

function Esperar($d, [string]$patron, [string]$que) {
    $r = EsperarDesde $d 0 $patron $que
    if ($null -eq $r) { return $null }
    return $r.M
}

function Ordenar($d, [string]$orden) { $d.Proceso.StandardInput.WriteLine($orden); $d.Proceso.StandardInput.Flush() }

function Despedir($d) {
    if (-not $d.Proceso.HasExited) {
        try { $d.Proceso.StandardInput.WriteLine('salir'); $d.Proceso.StandardInput.Close() } catch { }
    }
    $limite = (Get-Date).AddSeconds(200)
    while (-not $d.Proceso.HasExited -and (Get-Date) -lt $limite) { Bombear $d; Start-Sleep -Milliseconds 50 }
    $limite = (Get-Date).AddSeconds(10)
    while (($null -ne $d.Salida -or $null -ne $d.Error) -and (Get-Date) -lt $limite) { Bombear $d; Start-Sleep -Milliseconds 20 }
}

function Barreras($d) {
    $tabla = @{}
    foreach ($l in $d.Lineas) {
        $m = [regex]::Match($l, '^EVT BARRERA_MIA ronda=(\d+) punto=(\d+) (.*)$')
        if ($m.Success) { $tabla["$($m.Groups[1].Value)/$($m.Groups[2].Value)"] = $m.Groups[3].Value }
    }
    return $tabla
}

Decir "=== e2e_h4_dobles: mision cooperativa FUERA de combate, dos demonios como procesos con juegos de mentira ($(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')) ==="

# --- 0. Compilar ---
if (-not $SinCompilar) {
    Decir "[0] Compilando el demonio..."
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'; $env:DOTNET_NOLOGO = '1'
    $compilacion = & dotnet build (Join-Path $proyecto 'src\DDCoop.Demonio\DDCoop.Demonio.csproj') -nodeReuse:false -p:UseSharedCompilation=false -v:q 2>&1
    if ($LASTEXITCODE -ne 0) { $compilacion | Select-Object -Last 20 | ForEach-Object { Decir "    $_" }; Decir "RESULTADO: FALLO (no compila)"; exit 1 }
    Bien "compilado: $exe"
}
if (-not (Test-Path -LiteralPath $exe)) { Decir "RESULTADO: FALLO (no existe $exe)"; exit 1 }

# --- 1. Puertos en uso ANTES ---
$antes = @(Get-NetTCPConnection -State Listen | Select-Object -ExpandProperty LocalPort -Unique | Sort-Object)
Decir "[1] Puertos TCP en escucha antes: $($antes.Count) distintos. El 34333 esta $(if ($antes -contains 34333) { 'EN USO por otro' } else { 'libre' }); esta prueba usa 127.0.0.1 con puerto 0 (efimero)."
$demoniosAjenos = @(Get-Process -Name 'DDCoop.Demonio' -ErrorAction SilentlyContinue | ForEach-Object { $_.Id })

# --- 2. Carpetas de esta pasada ---
$pasada = Join-Path $aqui ("ejecuciones\" + (Get-Date -Format 'yyyyMMdd-HHmmss'))
$perfilAna = Join-Path $pasada 'ana\profile_0'
$perfilBeto = Join-Path $pasada 'beto\profile_0'
New-Item -ItemType Directory -Force -Path $perfilAna | Out-Null
Decir "[2] Carpeta de la pasada: $pasada"

$puerto = 0
$script:cursorAna = 0
$script:ultimoTurno = 0
$script:reposos = 0
$script:finCombate = -1
$script:duenosCampamento = @{}
$script:misionCerrada = $false

function OrdenDeLider([string]$punto) {
    switch ($punto) {
        'Reposo' {
            $script:reposos++
            if ($script:reposos -eq 1) { return 'intento ir rooSALA1' }
            elseif ($script:reposos -eq 2) { return 'intento ir rooFINAL' }
            else { return 'intento fin' }
        }
        'CuriosidadPendiente' { return 'intento curio altar mano' }
        'BotinPendiente' { return 'intento botin coger' }
        'TrampaPendiente' { return 'intento trampa desarmar' }
        'ObstaculoPendiente' { return 'intento obstaculo pala' }
        'HambrePendiente' { return 'intento hambre comer' }
        'FinDeCombate' { return 'intento acampar' }
        'DescansoDeCampamento' { return 'intento descanso' }
        default { Fallo "punto de lider inesperado: $punto"; return $null }
    }
}

function LlevarLaMision {
    $limite = (Get-Date).AddSeconds(120)
    while (-not $script:misionCerrada) {
        Bombear $ana; Bombear $beto
        while ($script:cursorAna -lt $ana.Lineas.Count) {
            $l = $ana.Lineas[$script:cursorAna]; $script:cursorAna++

            $m = [regex]::Match($l, '^EVT TURNO_LIDER turno=(\d+) lider=(J\d+) punto=(\S+) seq=(\d+) mio=(si|no)$')
            if ($m.Success) {
                $orden = OrdenDeLider $m.Groups[3].Value
                if ($null -eq $orden) { return }
                Ordenar $ana $orden   # el lider es Ana (J1), el anfitrion
                continue
            }

            $m = [regex]::Match($l, '^EVT TURNO turno=(\d+) actor=(H\d+) dueno=(J\d+) seq=(\d+) mio=(si|no)$')
            if ($m.Success) {
                $t = [int]$m.Groups[1].Value
                if ($t -le $script:ultimoTurno) { continue }
                $script:ultimoTurno = $t
                $quien = if ($m.Groups[3].Value -eq 'J1') { $ana } else { $beto }
                if ($null -eq (Esperar $quien "^EVT TURNO turno=$t actor=$($m.Groups[2].Value) dueno=$($m.Groups[3].Value) .* mio=si$" "TURNO $t en $($quien.Nombre)")) { return }
                Ordenar $quien 'doble jugar'
                continue
            }

            $m = [regex]::Match($l, '^EVT COMBATE_TERMINADO seq=(\d+)$')
            if ($m.Success) { $script:finCombate = [int]$m.Groups[1].Value; continue }

            if ($l -match '^EVT EXPEDICION abierta=no mision=[1-9]') { $script:misionCerrada = $true; return } # la mision se cerro (no la linea de reparto previa, mision=0)
            if ($l -match '^EVT EXPEDICION_DETENIDA') { Fallo "la expedicion se detuvo: $l"; return }
        }
        if ((Get-Date) -gt $limite) { Fallo 'la mision no termino en 120 s'; return }
        Start-Sleep -Milliseconds 15
    }
}

try {
    # --- 3. Los dos demonios ---
    Decir "[3] Arrancando los demonios (cada uno con --vida-maxima 180: si esta prueba muriera, se apagarian solos)"
    $ana = Lanzar 'Ana' @('anfitrion', '--nombre', 'Ana', '--datos', (Join-Path $pasada 'ana\datos'), '--escucha', '127.0.0.1:0', '--perfil', $perfilAna,
        '--juego-doble', 'mazmorra', '--doble-heroes', '1,2,7,8', '--reparacion', $Reparacion, '--vida-maxima', '180')
    $m = Esperar $ana '^EVT ESCUCHANDO en=127\.0\.0\.1:(\d+)$' 'ESCUCHANDO'
    if ($null -eq $m) { throw 'Ana no llego a escuchar.' }
    $puerto = [int]$m.Groups[1].Value
    Esperar $ana '^EVT JUEGO_DOBLE modo=mazmorra ' 'JUEGO_DOBLE' | Out-Null
    Bien "Ana escucha en 127.0.0.1:$puerto; su juego de mentira esta dentro de la mazmorra (heroes 1, 2, 7, 8)"
    $beto = Lanzar 'Beto' @('unirse', '--nombre', 'Beto', '--datos', (Join-Path $pasada 'beto\datos'), '--semilla', "127.0.0.1:$puerto", '--perfil', $perfilBeto,
        '--juego-doble', 'menu', '--vida-maxima', '180')
    Comprobar ($ana.Proceso.Id -ne $beto.Proceso.Id) "son dos procesos distintos (pid $($ana.Proceso.Id) y pid $($beto.Proceso.Id))"
    $m = Esperar $beto '^EVT ADMITIDO yo=(J\d+) guardian=(J\d+) ' 'ADMITIDO'
    if ($null -ne $m) { Comprobar ($m.Groups[1].Value -eq 'J2' -and $m.Groups[2].Value -eq 'J1') "Beto admitido como $($m.Groups[1].Value) por el Guardian $($m.Groups[2].Value)" }
    Esperar $beto '^EVT PERFIL_INSTALADO version=1 ' 'PERFIL_INSTALADO (alta en curso)' | Out-Null
    Bien 'Beto recibe la partida de Ana al entrar: su juego de mentira entra en la mazmorra'

    # --- 4. Reparto, token de lider y apertura ---
    Decir "[4] Reparto (J1=1,2 J2=7,8), token de LIDER (J1) y apertura"
    Ordenar $ana 'reparto J1=1,2 J2=7,8'
    foreach ($d in $ana, $beto) { Esperar $d '^EVT EXPEDICION abierta=no .* reparto="H1=J1 H2=J1 H7=J2 H8=J2" ' "reparto en $($d.Nombre)" | Out-Null }
    Bien 'los dos ven el reparto (va en el registro ordenado)'
    Ordenar $ana 'lider J1'
    foreach ($d in $ana, $beto) { Esperar $d '^EVT LIDER lider=J1$' "LIDER en $($d.Nombre)" | Out-Null }
    Bien 'los dos ven el token de lider: J1 lleva la mazmorra (va en el registro ordenado)'
    Ordenar $ana 'expedicion abrir'
    foreach ($d in $ana, $beto) { Esperar $d '^EVT SINCRONIZANDO ronda=1 motivo=Apertura ' "SINCRONIZANDO en $($d.Nombre)" | Out-Null }
    Esperar $ana '^EVT EXPEDICION_EN_MARCHA ' 'EXPEDICION_EN_MARCHA' | Out-Null
    $m = Esperar $ana '^EVT TURNO_LIDER turno=\d+ lider=J1 punto=Reposo ' 'primer TURNO_LIDER (en reposo, en la entrada)'
    if ($null -ne $m) { Bien 'nada mas abrir, en la sala de entrada le toca decidir al LIDER (no a un heroe)' }

    # --- 5. Llevar la mazmorra de principio a fin ---
    Decir "[5] El lider lleva la mazmorra: navegacion, curiosidad, botin, trampa, hambre, combate, acampada, obstaculo, fin"
    $reloj = [System.Diagnostics.Stopwatch]::StartNew()
    LlevarLaMision
    Comprobar ($script:misionCerrada) "la mision termino y la expedicion se cerro sola al llegar al pueblo ($([int]$reloj.Elapsed.TotalMilliseconds) ms con juegos de mentira)"
    Comprobar ($script:finCombate -gt 0) "hubo un combate por el camino (termino tras la accion $($script:finCombate))"
}
catch {
    Fallo "excepcion: $($_.Exception.Message)"
}
finally {
    Decir "[6] Despedida"
    foreach ($d in ($demonios | Sort-Object { $_.Nombre } -Descending)) { Despedir $d }   # primero Beto, luego Ana
}

# --- 7. Lo MEDIDO sobre la salida de los dos procesos ---
Decir "[7] Comprobaciones sobre lo que imprimio cada proceso"
$ana = $demonios | Where-Object { $_.Nombre -eq 'Ana' }
$beto = $demonios | Where-Object { $_.Nombre -eq 'Beto' }
if ($null -ne $ana -and $null -ne $beto) {
    # 7.1 Ordenes ordenadas (COMMIT): sin huecos, e identicas en Beto.
    $commitsAna = @($ana.Lineas | Where-Object { $_ -match '^EVT COMMIT ' })
    $commitsBeto = @($beto.Lineas | Where-Object { $_ -match '^EVT COMMIT ' })
    $seqs = @($commitsAna | ForEach-Object { [int]([regex]::Match($_, 'seq=(\d+)').Groups[1].Value) })
    $sinHuecos = $true; for ($i = 0; $i -lt $seqs.Count; $i++) { if ($seqs[$i] -ne $i + 1) { $sinHuecos = $false } }
    Comprobar ($commitsAna.Count -ge 10 -and $sinHuecos) "el Guardian ordeno $($commitsAna.Count) acciones con seq 1..$($commitsAna.Count), sin huecos"
    $distintos = @($commitsBeto | Where-Object { $commitsAna -notcontains $_ }).Count
    Comprobar ($distintos -eq 0 -and $commitsBeto.Count -eq $commitsAna.Count) "Beto recibio los mismos $($commitsBeto.Count) COMMIT, identicos (seq, accion y conjunto de generadores a sellar)"

    # 7.2 La mision paso por todos los eventos de mazmorra.
    foreach ($par in @(@('IrASala', 'navegacion'), @('Curio', 'curiosidad'), @('Botin', 'botin'), @('Trampa', 'trampa'), @('Hambre', 'hambre'), @('Obstaculo', 'obstaculo'), @('Acampar', 'acampada'), @('Descanso', 'descanso'), @('FinDeMision', 'fin'))) {
        $hay = @($commitsAna | Where-Object { $_ -match ('accion="' + $par[0]) }).Count
        Comprobar ($hay -ge 1) "paso por $($par[1]) (orden $($par[0]) ordenada $hay vez/veces)"
    }

    # 7.3 Las ordenes de navegacion las dio el LIDER (J1); las habilidades de campamento, el DUENO de cada heroe.
    $navAjenas = @($commitsAna | Where-Object { $_ -match 'accion="(IrASala|Curio|Botin|Trampa|Obstaculo|Hambre|Acampar|Descanso|FinDeMision)' -and $_ -notmatch 'origen=J1 ' }).Count
    Comprobar ($navAjenas -eq 0) 'todas las ordenes de navegacion y de evento las dio el lider (J1)'
    $camp = @($commitsAna | Where-Object { $_ -match 'accion="Campamento H' })
    $campMal = @($camp | Where-Object {
            $mm = [regex]::Match($_, 'origen=(J\d+) accion="Campamento (H\d+)')
            $esperado = if ($mm.Groups[2].Value -in 'H1', 'H2') { 'J1' } else { 'J2' }
            $mm.Groups[1].Value -ne $esperado
        }).Count
    Comprobar ($camp.Count -eq 4 -and $campMal -eq 0) "las 4 habilidades de campamento las decidio el DUENO de cada heroe (H1,H2 -> J1; H7,H8 -> J2)"
    Comprobar (@($camp | ForEach-Object { [regex]::Match($_, 'origen=(J\d+)').Groups[1].Value } | Select-Object -Unique).Count -eq 2) 'en la acampada decidieron los DOS duenos (una sola pantalla, varios jugadores)'

    # 7.4 Barreras: iguales en todos los puntos (salvo el resumen en la alineacion, punto 0).
    $ba = Barreras $ana; $bb = Barreras $beto
    $iguales = 0; $diferentes = 0
    foreach ($k in ($ba.Keys | Sort-Object { [int]($_.Split('/')[0]) }, { [int]($_.Split('/')[1]) })) {
        $deAna = $ba[$k]; $deBeto = if ($bb.ContainsKey($k)) { $bb[$k] } else { $null }
        if ($k.EndsWith('/0')) {
            $deAna = $deAna -replace ' resumen=\S+', ''
            if ($null -ne $deBeto) { $deBeto = $deBeto -replace ' resumen=\S+', '' }
        }
        if ($null -ne $deBeto -and $deBeto -eq $deAna) { $iguales++ }
        else { $diferentes++; Decir "    DIFIEREN en ${k}:"; Decir "      Ana : $($ba[$k])"; Decir "      Beto: $(if ($bb.ContainsKey($k)) { $bb[$k] } else { '(no hay)' })" }
    }
    Comprobar ($iguales -ge 10 -and $diferentes -eq 0) "barreras IDENTICAS en $iguales puntos y ninguna distinta ($diferentes): los dos juegos van iguales por toda la mazmorra"

    # 7.5 Ni desincronizaciones ni paradas ni ordenes fallidas.
    Comprobar (@($ana.Lineas | Where-Object { $_ -match '^EVT DESINCRONIZACION ' }).Count -eq 0) 'ninguna desincronizacion en toda la mision'
    Comprobar (@($ana.Lineas | Where-Object { $_ -match '^EVT EXPEDICION_DETENIDA' }).Count -eq 0) 'la expedicion no se detuvo'
    Comprobar (@($ana.Lineas + $beto.Lineas | Where-Object { $_ -match '^EVT (ORDEN_FALLIDA|ORDEN_DESCONOCIDA|ACCION_NO_APLICADA)' }).Count -eq 0) 'ninguna orden fallida ni accion sin aplicar'
    Comprobar (@($beto.Lineas | Where-Object { $_ -match '^EVT EXPEDICION abierta=no mision=1 ' }).Count -ge 1) 'Beto tambien vio cerrarse la expedicion (registro ordenado)'
}

foreach ($d in $demonios) {
    $codigo = if ($d.Proceso.HasExited) { $d.Proceso.ExitCode } else { 'SIGUE VIVO' }
    Comprobar ($d.Proceso.HasExited -and $d.Proceso.ExitCode -eq 0) "$($d.Nombre) (pid $($d.Proceso.Id)) termino solo, codigo $codigo"
    Comprobar ($d.Lineas -contains 'EVT FIN codigo=0') "$($d.Nombre) dijo EVT FIN codigo=0"
    Comprobar (@($d.Errores | Where-Object { $_ -match '^ERROR ' }).Count -eq 0) "$($d.Nombre): ninguna linea ERROR en su registro de diagnostico"
}
$vivos = @(Get-Process -Name 'DDCoop.Demonio' -ErrorAction SilentlyContinue | Where-Object { $demoniosAjenos -notcontains $_.Id })
Comprobar ($vivos.Count -eq 0) "no queda vivo ningun DDCoop.Demonio de esta prueba ($($vivos.Count))"
$despues = @(Get-NetTCPConnection -State Listen | Select-Object -ExpandProperty LocalPort -Unique | Sort-Object)
if ($puerto -gt 0) { Comprobar (-not ($despues -contains $puerto)) "el puerto efimero $puerto ya no esta en escucha" }
Comprobar (-not ($despues -contains 34333) -or ($antes -contains 34333)) 'el 34333 no lo ha abierto esta prueba'

foreach ($d in $demonios) {
    [System.IO.File]::WriteAllLines((Join-Path $pasada ("salida-" + $d.Nombre + ".txt")), $d.Lineas)
    if ($d.Errores.Count -gt 0) { [System.IO.File]::WriteAllLines((Join-Path $pasada ("errores-" + $d.Nombre + ".txt")), $d.Errores) }
}
Decir "--- ordenes de mazmorra que ordeno el Guardian (COMMIT) ---"
if ($null -ne $ana) { $ana.Lineas | Where-Object { $_ -match '^EVT COMMIT ' } | ForEach-Object { Decir "    $(if ($_.Length -gt 200) { $_.Substring(0, 200) + ' ...' } else { $_ })" } }
Decir "Carpeta de esta pasada (salidas y registros de diagnostico en */datos/demonio.log): $pasada"

if ($fallos.Count -eq 0) { Decir "RESULTADO: BIEN - mision cooperativa entera fuera de combate con el lider, acampada con dos duenos y cierre al dar el fin; barreras identicas en todos los puntos."; exit 0 }
Decir "RESULTADO: FALLO ($($fallos.Count))"; $fallos | ForEach-Object { Decir "  - $_" }; exit 1
