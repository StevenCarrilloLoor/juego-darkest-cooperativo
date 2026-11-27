<#
e2e_h3_dobles.ps1 - Prueba de PUNTA A PUNTA del paquete E3a (hito H3', parte SIN juego) del Cooperativo DD1.

Que hace: arranca DOS demonios (DDCoop.Demonio.exe) como PROCESOS distintos en 127.0.0.1 con puerto efimero, cada
  uno con un JUEGO DE MENTIRA determinista (--juego-doble: Dobles.JuegoDoble con una mazmorra simulada; NO es el
  juego real ni lo lanza). Ana (anfitrion, Guardian) esta dentro de la mazmorra; Beto (unirse) en el menu.
  1. Beto se une y recibe la partida (alta en curso, como en E2).
  2. Ana fija el reparto (J1=1,2 J2=7,8) y abre la expedicion: ronda de sincronizacion 1 (recargan los dos).
  3. COMBATE 1, limpio: cada turno lo decide su dueno en SU juego (orden 'doble jugar' = el jugador pulsa); la
     intencion se captura sin ejecutarse, el Guardian la ordena (COMMIT con el conjunto de generadores) y los DOS
     juegos sellan y aplican; cada uno manda su barrera y el Guardian las compara.
  4. COMBATE 2, con fallos provocados en el juego de Beto: una intencion fuera de turno y de heroe ajeno (rechazada),
     un jugador en pausa (aviso, no es desincronizacion), una DERIVA de generador tras sellar (detectada con su
     nombre y reparada) y una ACCION PERDIDA (detectada por el plazo de la barrera y reparada). Sigue hasta el final.
  5. Ana cierra la expedicion y los dos demonios terminan SOLOS.
Que comprueba (MEDIDO aqui, sobre lo que imprime cada proceso, no creyendo el veredicto del Guardian):
  - las lineas EVT BARRERA_MIA de Ana y de Beto (seq, clase, actor, huella del resumen, huella de estado y cada
    generador) son IDENTICAS en todos los puntos menos en los que el Guardian canto como desincronizados, y en esos
    difieren o falta la de Beto (ni falsos positivos ni falsos negativos);
  - los COMMIT que ve Beto son los que ordeno Ana, con seq 1, 2, 3... sin huecos, y cada accion la propuso el dueno
    de ese heroe segun el reparto;
  - cada desincronizacion lleva su ATRIBUCION (jugador y causa) y se repara con una ronda en el MISMO seq;
  - al final los dos juegos de mentira tienen la misma mazmorra y los mismos generadores (orden 'doble estado').
Lo que NO hace: no lanza Darkest Dungeon, no toca el laboratorio, no abre el puerto 34333, no toca el cortafuegos,
  no mata nada. Los tiempos que imprime son de un juego de mentira: NO dicen nada del juego real.

Uso (una sola orden, desde cualquier carpeta):
  powershell -NoProfile -ExecutionPolicy Bypass -File "<...>\Cooperativo DD1\herramientas\e2e_h3_dobles\e2e_h3_dobles.ps1"
Opciones: -SinCompilar (usa el demonio ya compilado), -Reparacion todos|difieren (quien recarga; por defecto todos),
  -PlazoBarrera <s> (por defecto 6: lo que tarda en cantarse la accion perdida).
Sale con 0 si todo cuadra y con 1 si algo falla. Cada pasada deja su carpeta en herramientas\e2e_h3_dobles\ejecuciones\.
#>
param(
    [switch]$SinCompilar,
    [ValidateSet('todos', 'difieren')][string]$Reparacion = 'todos',
    [int]$PlazoBarrera = 6,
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
    # Espera una linea de la salida del demonio, de la numero $desde en adelante, que case con el patron.
    # Devuelve @{ M = coincidencia; I = indice de la linea } o $null.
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

function OrdenarYEsperar($d, [string]$orden, [string]$patron, [string]$que) {
    Bombear $d
    $desde = $d.Lineas.Count
    Ordenar $d $orden
    $r = EsperarDesde $d $desde $patron $que
    if ($null -eq $r) { return $null }
    return $r.M
}

function Despedir($d) {
    if (-not $d.Proceso.HasExited) {
        try { $d.Proceso.StandardInput.WriteLine('salir'); $d.Proceso.StandardInput.Close() } catch { }
    }
    $limite = (Get-Date).AddSeconds(200)   # mas que --vida-maxima: en el peor caso se apaga el solo
    while (-not $d.Proceso.HasExited -and (Get-Date) -lt $limite) { Bombear $d; Start-Sleep -Milliseconds 50 }
    $limite = (Get-Date).AddSeconds(10)
    while (($null -ne $d.Salida -or $null -ne $d.Error) -and (Get-Date) -lt $limite) { Bombear $d; Start-Sleep -Milliseconds 20 }
}

$script:cursorAna = 0
$script:ultimoTurno = 0
function JugarCombate([scriptblock]$antesDeJugar) {
    # Sigue la salida de Ana (el Guardian): a cada TURNO nuevo, el DUENO pulsa en SU juego ('doble jugar').
    # Termina con COMBATE_TERMINADO y devuelve su seq (o -1).
    $limite = (Get-Date).AddSeconds(120)
    while ($true) {
        Bombear $ana; Bombear $beto
        while ($script:cursorAna -lt $ana.Lineas.Count) {
            $l = $ana.Lineas[$script:cursorAna]; $script:cursorAna++
            $m = [regex]::Match($l, '^EVT TURNO turno=(\d+) actor=(H\d+) dueno=(J\d+) seq=(\d+) mio=(si|no)$')
            if ($m.Success) {
                $t = [int]$m.Groups[1].Value
                if ($t -le $script:ultimoTurno) { continue }
                $script:ultimoTurno = $t
                $quien = if ($m.Groups[3].Value -eq 'J1') { $ana } else { $beto }
                # El dueno tiene que haber visto ese TURNO antes de pulsar (a Beto le llega por la red).
                if ($null -eq (Esperar $quien "^EVT TURNO turno=$t actor=$($m.Groups[2].Value) dueno=$($m.Groups[3].Value) .* mio=si$" "TURNO $t en $($quien.Nombre)")) { return -1 }
                if ($null -ne $antesDeJugar) { & $antesDeJugar $t $m.Groups[2].Value $m.Groups[3].Value }
                Ordenar $quien 'doble jugar'
                continue
            }
            $m = [regex]::Match($l, '^EVT COMBATE_TERMINADO seq=(\d+)$')
            if ($m.Success) { return [int]$m.Groups[1].Value }
            if ($l -match '^EVT EXPEDICION_DETENIDA') { Fallo "la expedicion se detuvo: $l"; return -1 }
        }
        if ((Get-Date) -gt $limite) { Fallo 'el combate no termino en 120 s'; return -1 }
        Start-Sleep -Milliseconds 15
    }
}

function Barreras($d) {
    # 'ronda/punto' -> lo que dice la barrera de ese demonio en ese punto (todo lo que se compara).
    $tabla = @{}
    foreach ($l in $d.Lineas) {
        $m = [regex]::Match($l, '^EVT BARRERA_MIA ronda=(\d+) punto=(\d+) (.*)$')
        if ($m.Success) { $tabla["$($m.Groups[1].Value)/$($m.Groups[2].Value)"] = $m.Groups[3].Value }
    }
    return $tabla
}

Decir "=== e2e_h3_dobles: expedicion por decisiones, dos demonios como procesos con juegos de mentira ($(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')) ==="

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
Decir "[1] Puertos TCP en escucha antes: $($antes.Count) distintos. El 34333 (defecto del cooperativo) esta $(if ($antes -contains 34333) { 'EN USO por otro' } else { 'libre' }) y esta prueba NO lo abre: usa 127.0.0.1 con puerto 0 (efimero)."
$demoniosAjenos = @(Get-Process -Name 'DDCoop.Demonio' -ErrorAction SilentlyContinue | ForEach-Object { $_.Id })

# --- 2. Carpetas de esta pasada ---
$pasada = Join-Path $aqui ("ejecuciones\" + (Get-Date -Format 'yyyyMMdd-HHmmss'))
$perfilAna = Join-Path $pasada 'ana\profile_0'
$perfilBeto = Join-Path $pasada 'beto\profile_0'
New-Item -ItemType Directory -Force -Path $perfilAna | Out-Null
Decir "[2] Carpeta de la pasada: $pasada"
Decir "    Sin juego: cada demonio lleva un JuegoDoble (--juego-doble). Reparacion: recargan '$Reparacion'. Plazo de barrera: $PlazoBarrera s."

$puerto = 0; $finDelPrimero = -1; $finDelSegundo = -1
try {
    # --- 3. Los dos demonios ---
    Decir "[3] Arrancando los demonios (cada uno con --vida-maxima 180: si esta prueba muriera, se apagarian solos)"
    $ana = Lanzar 'Ana' @('anfitrion', '--nombre', 'Ana', '--datos', (Join-Path $pasada 'ana\datos'), '--escucha', '127.0.0.1:0', '--perfil', $perfilAna,
        '--juego-doble', 'mazmorra', '--doble-heroes', '1,2,7,8', '--reparacion', $Reparacion, '--plazo-barrera', "$PlazoBarrera", '--vida-maxima', '180')
    $m = Esperar $ana '^EVT ESCUCHANDO en=127\.0\.0\.1:(\d+)$' 'ESCUCHANDO'
    if ($null -eq $m) { throw 'Ana no llego a escuchar.' }
    $puerto = [int]$m.Groups[1].Value
    $m = Esperar $ana '^EVT JUEGO_DOBLE modo=mazmorra ' 'JUEGO_DOBLE'
    Bien "Ana escucha en 127.0.0.1:$puerto; su juego de mentira esta dentro de la mazmorra (heroes 1, 2, 7, 8), en reposo"
    $beto = Lanzar 'Beto' @('unirse', '--nombre', 'Beto', '--datos', (Join-Path $pasada 'beto\datos'), '--semilla', "127.0.0.1:$puerto", '--perfil', $perfilBeto,
        '--juego-doble', 'menu', '--vida-maxima', '180')
    Comprobar ($ana.Proceso.Id -ne $beto.Proceso.Id) "son dos procesos distintos (pid $($ana.Proceso.Id) y pid $($beto.Proceso.Id))"
    $m = Esperar $beto '^EVT ADMITIDO yo=(J\d+) guardian=(J\d+) ' 'ADMITIDO'
    if ($null -ne $m) { Comprobar ($m.Groups[1].Value -eq 'J2' -and $m.Groups[2].Value -eq 'J1') "Beto admitido como $($m.Groups[1].Value) por el Guardian $($m.Groups[2].Value)" }
    $m = Esperar $beto '^EVT PERFIL_INSTALADO version=1 ' 'PERFIL_INSTALADO (alta en curso, sin expedicion todavia)'
    if ($null -ne $m) { Bien 'Beto recibe la partida de Ana al entrar (alta en curso de E2): su juego de mentira entra en la mazmorra' }

    # --- 4. Reparto y apertura ---
    Decir "[4] Reparto y apertura de la expedicion"
    Ordenar $ana 'reparto J1=1,2 J2=7,8'
    foreach ($d in $ana, $beto) {
        $m = Esperar $d '^EVT EXPEDICION abierta=no mision=0 modo=Normal reparto="H1=J1 H2=J1 H7=J2 H8=J2" ' "reparto en $($d.Nombre)"
        if ($null -ne $m) { Bien "$($d.Nombre) ve el reparto (va en el registro ordenado): H1=J1 H2=J1 H7=J2 H8=J2" }
    }
    Ordenar $ana 'expedicion abrir'
    $recarganEsperado = if ($Reparacion -eq 'todos') { 'J1,J2' } else { 'J2' }
    foreach ($d in $ana, $beto) {
        $m = Esperar $d '^EVT SINCRONIZANDO ronda=1 motivo=Apertura seq=0 recargan=(\S+) ' "SINCRONIZANDO ronda 1 en $($d.Nombre)"
        if ($null -ne $m) { Comprobar ($m.Groups[1].Value -eq $recarganEsperado) "$($d.Nombre): ronda de sincronizacion 1 por Apertura; recargan $($m.Groups[1].Value)" }
        $m = Esperar $d '^EVT REANUDADA ronda=1 seq=0$' "REANUDADA ronda 1 en $($d.Nombre)"
        if ($null -ne $m) { Bien "$($d.Nombre) reanuda en la ronda 1, seq 0" }
    }
    $m = Esperar $ana '^EVT BARRERAS_IGUALES ronda=1 punto=0 seq=0 juegos=2 clase=Reposo ' 'BARRERAS_IGUALES de la alineacion'
    if ($null -ne $m) { Bien 'el Guardian compara donde quedo cada juego tras sincronizar: 2 juegos iguales, en reposo' }
    $m = Esperar $ana '^EVT EXPEDICION_EN_MARCHA ' 'EXPEDICION_EN_MARCHA'

    # --- 5. Combate 1, limpio ---
    Decir "[5] COMBATE 1 (limpio): los dos juegos entran en una sala con 2 monstruos; cada turno lo decide su dueno"
    $relojCombate = [System.Diagnostics.Stopwatch]::StartNew()
    Ordenar $ana 'doble combate 2'; Ordenar $beto 'doble combate 2'
    $finDelPrimero = JugarCombate $null
    Comprobar ($finDelPrimero -gt 0) "combate 1 terminado en los dos juegos tras la accion $finDelPrimero ($([int]$relojCombate.Elapsed.TotalMilliseconds) ms con juegos de mentira)"
    Bombear $ana; Bombear $beto
    $desincAntes = @($ana.Lineas | Where-Object { $_ -match '^EVT DESINCRONIZACION ' }).Count
    Comprobar ($desincAntes -eq 0) "combate 1: ninguna desincronizacion ($desincAntes)"
    $turnosDelPrimero = $script:ultimoTurno

    # --- 6. Combate 2, con fallos provocados en el juego de Beto ---
    Decir "[6] COMBATE 2 (4 monstruos) con fallos PROVOCADOS en el juego de Beto"
    $script:hechos = @{}
    $provocar = {
        param($turno, $actor, $dueno)
        $n = $turno - $turnosDelPrimero
        if ($n -eq 1 -and -not $script:hechos.ContainsKey('ajeno')) {
            $script:hechos['ajeno'] = $true
            # (a) INTENCION DE HEROE AJENO / FUERA DE TURNO: el que NO tiene el turno la manda igual.
            $otro = if ($dueno -eq 'J1') { $beto } else { $ana }
            $m = OrdenarYEsperar $otro "intento $actor pasar" '^EVT INTENTO_RECHAZADO turno=(\d+) motivo=(\S+) detalle="(.*)"$' 'INTENTO_RECHAZADO'
            if ($null -ne $m) { Comprobar ($m.Groups[2].Value -eq 'HeroeAjeno') "(a) $($otro.Nombre) propone una accion para $actor, que es de $dueno -> rechazada: $($m.Groups[2].Value) ($($m.Groups[3].Value))" }
            $suyo = if ($dueno -eq 'J1') { 'H7' } else { 'H1' }
            if ($suyo -eq $actor) { $suyo = if ($dueno -eq 'J1') { 'H8' } else { 'H2' } }
            $m = OrdenarYEsperar $otro "intento $suyo pasar" '^EVT INTENTO_RECHAZADO turno=(\d+) motivo=FueraDeTurno detalle="(.*)"$' 'INTENTO_RECHAZADO FueraDeTurno'
            if ($null -ne $m) { Bien "(a) $($otro.Nombre) propone una accion para $suyo, que es suyo pero no le toca -> rechazada: FueraDeTurno ($($m.Groups[2].Value))" }
            # y si PULSA en su juego, su juego lo retiene: no sale ninguna intencion.
            $m = OrdenarYEsperar $otro 'doble jugar' '^EVT DOBLE_JUGADA accion="(.*)" captura=(\S+) retenidas=(\d+)$' 'DOBLE_JUGADA retenida'
            if ($null -ne $m) { Comprobar ($m.Groups[2].Value -eq 'Retenida' -and [int]$m.Groups[3].Value -ge 1) "(a) $($otro.Nombre) pulsa en su juego sin ser su turno: retenido (captura=$($m.Groups[2].Value), retenidas=$($m.Groups[3].Value))" }
            $m = OrdenarYEsperar $ana 'expedicion estado' '^EVT EXPEDICION_ESTADO .* fase=(\S+) .* seq=(\d+) ' 'EXPEDICION_ESTADO'
            if ($null -ne $m) { Comprobar ($m.Groups[1].Value -eq 'Concedido' -and [int]$m.Groups[2].Value -eq $finDelPrimero) "(a) nada ha cambiado: el Guardian sigue en fase $($m.Groups[1].Value), seq $($m.Groups[2].Value)" }
        }
        if ($n -eq 2 -and -not $script:hechos.ContainsKey('pausa')) {
            $script:hechos['pausa'] = $true
            # (b) JUGADOR EN PAUSA: el juego de Beto "esta en una asercion"; se avisa a los demas y no es una desincronizacion.
            Bombear $ana; $desde = $ana.Lineas.Count
            Ordenar $beto 'doble pausa si asercion 30'
            $r = EsperarDesde $ana $desde '^EVT JUGADOR_EN_PAUSA jugador=J2 pausa=si motivo=Asercion plazo=30 ' 'JUGADOR_EN_PAUSA si'
            Ordenar $beto 'doble pausa no asercion'
            $r2 = EsperarDesde $ana $desde '^EVT JUGADOR_EN_PAUSA jugador=J2 pausa=no ' 'JUGADOR_EN_PAUSA no'
            if ($null -ne $r -and $null -ne $r2) { Bien '(b) Beto avisa de que su juego esta en pausa (asercion, 30 s) y de que vuelve: Ana lo ve (JUGADOR_EN_PAUSA si / no)' }
        }
        if ($n -eq 3 -and -not $script:hechos.ContainsKey('deriva')) {
            $script:hechos['deriva'] = $true
            # (c) DERIVA: tras sellar, el generador rules de Beto da un paso de mas.
            $m = OrdenarYEsperar $beto 'doble derivar rules tras-sellar' '^EVT DOBLE_DERIVA generador=rules cuando=tras-sellar$' 'DOBLE_DERIVA'
            $script:turnoDeLaDeriva = $turno
            Decir "    (c) provocada en el turno ${turno}: el generador rules de Beto dara un paso de mas justo despues de sellar"
        }
        if ($n -eq 6 -and -not $script:hechos.ContainsKey('perdida')) {
            $script:hechos['perdida'] = $true
            # (d) ACCION PERDIDA: el juego de Beto se traga la accion.
            $m = OrdenarYEsperar $beto 'doble fallo perder' '^EVT DOBLE_FALLO siguiente=Perder$' 'DOBLE_FALLO'
            $script:turnoDeLaPerdida = $turno
            Decir "    (d) provocada en el turno ${turno}: el juego de Beto se tragara la accion (se cantara al vencer el plazo de barrera, $PlazoBarrera s)"
        }
    }
    $relojCombate.Restart()
    Ordenar $ana 'doble combate 4'; Ordenar $beto 'doble combate 4'
    $finDelSegundo = JugarCombate $provocar
    Comprobar ($finDelSegundo -gt $finDelPrimero) "combate 2 terminado en los dos juegos tras la accion $finDelSegundo ($([int]$relojCombate.Elapsed.TotalMilliseconds) ms, con $PlazoBarrera s de espera de la accion perdida)"
    Comprobar ($script:hechos.Count -eq 4) "se provocaron los cuatro casos: $(( $script:hechos.Keys | Sort-Object ) -join ', ')"

    # Estado final de los dos juegos de mentira.
    $ea = OrdenarYEsperar $ana 'doble estado' '^EVT DOBLE pantalla=(\S+) .* mazmorra="(.*)" (esquema=.*)$' 'DOBLE estado de Ana'
    $eb = OrdenarYEsperar $beto 'doble estado' '^EVT DOBLE pantalla=(\S+) .* mazmorra="(.*)" (esquema=.*)$' 'DOBLE estado de Beto'
    if ($null -ne $ea -and $null -ne $eb) {
        Decir "    Ana : mazmorra=$($ea.Groups[2].Value)  $($ea.Groups[3].Value)"
        Decir "    Beto: mazmorra=$($eb.Groups[2].Value)  $($eb.Groups[3].Value)"
        Comprobar ($ea.Groups[2].Value -eq $eb.Groups[2].Value) 'los dos juegos de mentira acaban con la MISMA mazmorra (heroes: guid, rango y vida)'
        Comprobar ($ea.Groups[3].Value -eq $eb.Groups[3].Value) 'y con los MISMOS generadores de azar'
    }

    # --- 7. Cerrar ---
    Decir "[7] Cierre de la expedicion"
    Bombear $ana; Bombear $beto
    $desdeA = $ana.Lineas.Count; $desdeB = $beto.Lineas.Count
    Ordenar $ana 'expedicion cerrar'
    $r = EsperarDesde $ana $desdeA '^EVT EXPEDICION abierta=no ' 'EXPEDICION cerrada en Ana'
    $r2 = EsperarDesde $beto $desdeB '^EVT EXPEDICION abierta=no ' 'EXPEDICION cerrada en Beto'
    if ($null -ne $r -and $null -ne $r2) { Bien 'expedicion cerrada: lo ven los dos (registro ordenado)' }
}
catch {
    Fallo "excepcion: $($_.Exception.Message)"
}
finally {
    Decir "[8] Despedida"
    foreach ($d in ($demonios | Sort-Object { $_.Nombre } -Descending)) { Despedir $d }   # primero Beto, luego Ana
}

# --- 9. Lo MEDIDO sobre la salida de los dos procesos ---
Decir "[9] Comprobaciones sobre lo que imprimio cada proceso"
$ana = $demonios | Where-Object { $_.Nombre -eq 'Ana' }
$beto = $demonios | Where-Object { $_.Nombre -eq 'Beto' }
if ($null -ne $ana -and $null -ne $beto) {
    # 9.1 Acciones ordenadas.
    $commitsAna = @($ana.Lineas | Where-Object { $_ -match '^EVT COMMIT ' })
    $commitsBeto = @($beto.Lineas | Where-Object { $_ -match '^EVT COMMIT ' })
    $seqs = @($commitsAna | ForEach-Object { [int]([regex]::Match($_, 'seq=(\d+)').Groups[1].Value) })
    $sinHuecos = $true; for ($i = 0; $i -lt $seqs.Count; $i++) { if ($seqs[$i] -ne $i + 1) { $sinHuecos = $false } }
    Comprobar ($commitsAna.Count -gt 0 -and $sinHuecos) "el Guardian ordeno $($commitsAna.Count) acciones con seq 1..$($commitsAna.Count), sin huecos"
    Comprobar ($commitsAna.Count -eq $finDelSegundo) "y son las $finDelSegundo que dice el fin del combate 2"
    $ajenas = 0; $deJ1 = 0; $deJ2 = 0
    foreach ($c in $commitsAna) {
        $m = [regex]::Match($c, 'origen=(J\d+) accion="\w+ (H\d+)')
        $esperado = if ($m.Groups[2].Value -in 'H1', 'H2') { 'J1' } else { 'J2' }
        if ($m.Groups[1].Value -ne $esperado) { $ajenas++ }
        if ($m.Groups[1].Value -eq 'J1') { $deJ1++ } else { $deJ2++ }
    }
    Comprobar ($ajenas -eq 0) "cada accion la propuso el dueno de ese heroe segun el reparto (J1: $deJ1 acciones; J2: $deJ2)"
    Comprobar ($deJ1 -gt 0 -and $deJ2 -gt 0) 'decidieron los dos jugadores'
    # Beto no ve los COMMIT que se ordenaron mientras estaba fuera de paso (ninguno aqui) y ve los demas IGUALES.
    $distintos = @($commitsBeto | Where-Object { $commitsAna -notcontains $_ }).Count
    Comprobar ($distintos -eq 0 -and $commitsBeto.Count -eq $commitsAna.Count) "Beto recibio los mismos $($commitsBeto.Count) COMMIT, identicos (seq, accion y conjunto de generadores a sellar)"

    # 9.2 Barreras: iguales salvo donde el Guardian canto una desincronizacion.
    $ba = Barreras $ana; $bb = Barreras $beto
    $cantados = @{}
    foreach ($l in $ana.Lineas) {
        $m = [regex]::Match($l, '^EVT DESINCRONIZACION seq=(\d+) ronda=(\d+) punto=(\d+) jugador=(J\d+) clase=(\S+) causa=(\S+) ')
        if ($m.Success) { $cantados["$($m.Groups[2].Value)/$($m.Groups[3].Value)"] = "$($m.Groups[4].Value) $($m.Groups[6].Value)" }
    }
    $iguales = 0; $falsosNegativos = 0; $falsosPositivos = 0; $diferentes = 0
    foreach ($k in ($ba.Keys | Sort-Object { [int]($_.Split('/')[0]) }, { [int]($_.Split('/')[1]) })) {
        $deAna = $ba[$k]; $deBeto = if ($bb.ContainsKey($k)) { $bb[$k] } else { $null }
        if ($k.EndsWith('/0')) {
            # Punto 0 = ALINEACION tras sincronizar: el resumen del tramo NO se compara (quien recargo llega con el
            # tramo vacio y quien no, con el que traia). Lo demas (punto, generadores, huella de estado), si.
            $deAna = $deAna -replace ' resumen=\S+', ''
            if ($null -ne $deBeto) { $deBeto = $deBeto -replace ' resumen=\S+', '' }
        }
        $mismo = $null -ne $deBeto -and $deBeto -eq $deAna
        if ($cantados.ContainsKey($k)) {
            if ($mismo) { $falsosPositivos++; Decir "    FALSO POSITIVO en ${k}: el Guardian canto $($cantados[$k]) y las barreras son iguales" } else { $diferentes++ }
        }
        elseif ($mismo) { $iguales++ }
        else {
            # Unica excepcion legitima: el punto en curso cuando empieza una ronda (la barrera de Beto ya no viaja).
            $falsosNegativos++
            Decir "    DIFIEREN SIN CANTAR en ${k}:"; Decir "      Ana : $($ba[$k])"; Decir "      Beto: $(if ($bb.ContainsKey($k)) { $bb[$k] } else { '(no hay)' })"
        }
    }
    Comprobar ($iguales -gt 10) "barreras IDENTICAS en $iguales puntos (seq, clase, actor, huella del resumen, huella de estado y cada generador), comparadas aqui linea a linea"
    Comprobar ($falsosNegativos -eq 0) "ningun punto difiere sin que el Guardian lo cantara ($falsosNegativos)"
    Comprobar ($falsosPositivos -eq 0) "ningun punto cantado tenia las barreras iguales ($falsosPositivos)"
    Comprobar ($diferentes -eq 2 -and $cantados.Count -eq 2) "el Guardian canto exactamente las 2 desincronizaciones provocadas, y en esos puntos las barreras difieren de verdad ($diferentes de $($cantados.Count))"

    # 9.3 Atribucion y reparacion de cada una.
    $desinc = @($ana.Lineas | Where-Object { $_ -match '^EVT DESINCRONIZACION ' })
    $deriva = @($desinc | Where-Object { $_ -match ' jugador=J2 clase=Generador causa=generador:rules ' })
    Comprobar ($deriva.Count -ge 1) '(c) la deriva se canto con su atribucion: jugador=J2 clase=Generador causa=generador:rules'
    if ($deriva.Count -ge 1) { Decir "        $($deriva[0])" }
    $perdida = @($desinc | Where-Object { $_ -match ' jugador=J2 clase=SinBarrera causa=sinbarrera ' })
    Comprobar ($perdida.Count -eq 1) '(d) la accion perdida se canto con su atribucion: jugador=J2 clase=SinBarrera causa=sinbarrera'
    if ($perdida.Count -ge 1) { Decir "        $($perdida[0])" }
    $reparaciones = @($ana.Lineas | Where-Object { $_ -match '^EVT REPARACION ' })
    Comprobar ($reparaciones.Count -eq 2 -and @($reparaciones | Where-Object { $_ -match 'decision=Reparar modo=Normal' }).Count -eq 2) "dos reparaciones, las dos 'decision=Reparar modo=Normal' (causas distintas: no salta el cortacircuitos)"
    foreach ($r in $reparaciones) {
        $m = [regex]::Match($r, 'numero=(\d+) .* seq=(\d+)$')
        $seq = $m.Groups[2].Value
        $rondaLinea = @($ana.Lineas | Where-Object { $_ -match "^EVT SINCRONIZANDO ronda=\d+ motivo=Reparacion seq=$seq " }) | Select-Object -First 1
        $ronda = [regex]::Match("$rondaLinea", 'ronda=(\d+)').Groups[1].Value
        $enAna = @($ana.Lineas | Where-Object { $_ -eq "EVT REANUDADA ronda=$ronda seq=$seq" }).Count
        $enBeto = @($beto.Lineas | Where-Object { $_ -eq "EVT REANUDADA ronda=$ronda seq=$seq" }).Count
        $alineada = @($ana.Lineas | Where-Object { $_ -match "^EVT BARRERAS_IGUALES ronda=$ronda punto=0 seq=$seq juegos=2 " }).Count
        Comprobar ($ronda -ne '' -and $enAna -eq 1 -and $enBeto -eq 1 -and $alineada -eq 1) "reparacion $($m.Groups[1].Value): ronda $ronda, los dos reanudan en el MISMO seq $seq y sus juegos vuelven a coincidir (barrera de alineacion igual)"
    }
    $instalacionesBeto = @($beto.Lineas | Where-Object { $_ -match '^EVT PERFIL_INSTALADO ' }).Count
    Decir "    Beto instalo la partida del Guardian $instalacionesBeto veces (alta, apertura y 2 reparaciones)"

    # 9.4 Los demas avisos.
    Comprobar (@($ana.Lineas | Where-Object { $_ -match '^EVT EXPEDICION_DETENIDA' }).Count -eq 0) 'la expedicion no se detuvo en ningun momento'
    Comprobar (@($ana.Lineas + $beto.Lineas | Where-Object { $_ -match '^EVT (ORDEN_FALLIDA|ORDEN_DESCONOCIDA|ACCION_NO_APLICADA)' }).Count -eq 0) 'ninguna orden fallida ni accion sin aplicar'
}

foreach ($d in $demonios) {
    $codigo = if ($d.Proceso.HasExited) { $d.Proceso.ExitCode } else { 'SIGUE VIVO' }
    Comprobar ($d.Proceso.HasExited -and $d.Proceso.ExitCode -eq 0) "$($d.Nombre) (pid $($d.Proceso.Id)) termino solo, codigo $codigo"
    Comprobar ($d.Lineas -contains 'EVT FIN codigo=0') "$($d.Nombre) dijo EVT FIN codigo=0"
    Comprobar (@($d.Errores | Where-Object { $_ -match '^ERROR ' }).Count -eq 0) "$($d.Nombre): ninguna linea ERROR en su registro de diagnostico"
}
$vivos = @(Get-Process -Name 'DDCoop.Demonio' -ErrorAction SilentlyContinue | Where-Object { $demoniosAjenos -notcontains $_.Id })
Comprobar ($vivos.Count -eq 0) "no queda vivo ningun DDCoop.Demonio de esta prueba ($($vivos.Count); ajenos que ya estaban: $($demoniosAjenos.Count))"
$despues = @(Get-NetTCPConnection -State Listen | Select-Object -ExpandProperty LocalPort -Unique | Sort-Object)
if ($puerto -gt 0) { Comprobar (-not ($despues -contains $puerto)) "el puerto efimero $puerto ya no esta en escucha" }
Comprobar (-not ($despues -contains 34333) -or ($antes -contains 34333)) 'el 34333 no lo ha abierto esta prueba'

# La salida entera de cada demonio queda en la carpeta de la pasada.
foreach ($d in $demonios) {
    [System.IO.File]::WriteAllLines((Join-Path $pasada ("salida-" + $d.Nombre + ".txt")), $d.Lineas)
    if ($d.Errores.Count -gt 0) { [System.IO.File]::WriteAllLines((Join-Path $pasada ("errores-" + $d.Nombre + ".txt")), $d.Errores) }
}
Decir "--- lineas de expedicion de Ana (las de BARRERA_MIA y COMMIT estan enteras en $pasada\salida-Ana.txt) ---"
if ($null -ne $ana) { $ana.Lineas | Where-Object { $_ -match '^EVT (EXPEDICION|SINCRONIZANDO|REANUDADA|DESINCRONIZACION|REPARACION|JUGADOR_EN_PAUSA|COMBATE_TERMINADO|INTENTO_RECHAZADO)' } | ForEach-Object { Decir "    $(if ($_.Length -gt 230) { $_.Substring(0, 230) + ' ...' } else { $_ })" } }
Decir "--- lineas de expedicion de Beto ---"
if ($null -ne $beto) { $beto.Lineas | Where-Object { $_ -match '^EVT (EXPEDICION|SINCRONIZANDO|REANUDADA|INTENTO_RECHAZADO|DOBLE_|PERFIL_INSTALADO)' } | ForEach-Object { Decir "    $(if ($_.Length -gt 230) { $_.Substring(0, 230) + ' ...' } else { $_ })" } }
Decir "Carpeta de esta pasada (salidas y registros de diagnostico en */datos/demonio.log): $pasada"

if ($fallos.Count -eq 0) { Decir "RESULTADO: BIEN - $finDelSegundo acciones en dos combates, 2 desincronizaciones provocadas detectadas con atribucion y reparadas; barreras identicas en el resto."; exit 0 }
Decir "RESULTADO: FALLO ($($fallos.Count))"; $fallos | ForEach-Object { Decir "  - $_" }; exit 1
