<#
e2e_h2.ps1 - PRUEBA DE ACEPTACION del paquete E2 (hito H2): el demonio UNIDO al juego real.

Que hace: arranca DOS demonios (DDCoop.Demonio.exe) como PROCESOS distintos en 127.0.0.1 con puerto efimero, CADA UNO
  CON SU JUEGO REAL (lo lanza el propio demonio: ejecutable sin Steam, agente dentro, parches):
    Ana  (anfitrion) = instancia P del laboratorio, con la instantanea ruinas-entrada (SOLO esta en P);
    Beto (unirse)    = instancia Q del laboratorio, con OTRA partida en su ranura (pueblo-semana1).
  Ana entra en su mazmorra. Beto se une: Ana publica sola su partida de ese momento (punto de reposo, disco quieto,
  generadores de azar) y espera con la entrada retenida; Beto retiene la suya, CIERRA su juego (salir al menu no
  basta: el juego guarda en memoria la cabecera de la campana [MEDIDO con este guion]), instala la carpeta (lo que
  tenia se APARTA), RELANZA el juego, entra y sella sus generadores con los de Ana.
  Variante 'sala'   : Ana publica parada en la sala de entrada; Beto estaba en el menu.
  Variante 'combate': Ana va a la sala de encima, hace hasta dos acciones de su combate (las que le valgan a la orden
                      'accion', que solo sabe atacar: hoy una) y publica A MITAD del combate; Beto estaba DENTRO de
                      su campana (en su pueblo).
Que comprueba (todo MEDIDO aqui, no creyendo a los demonios):
  a) python estado_partida.py (la herramienta del laboratorio) sobre los dos perfiles da lo mismo: feudo (oro),
     plantel (heroes), incursion (zona, casilla, inventario, combate) y mapa;
  b) los dos app.log dicen "DungeonController: m_IsInputActive=1"; el de Beto, DESPUES de instalar la partida;
  c) rules, presentacion y anonimo (y battle en la variante 'combate') coinciden en los dos juegos, leidos por el
     agente de cada uno (orden 'azar' de cada demonio), y son los que publico Ana;
  d) lo que Beto tenia antes esta APARTADO en <datos>\respaldos-perfil, byte a byte, no borrado;
  e) los dos juegos y los dos demonios terminan SOLOS (orden 'salir': el demonio cierra su juego con WM_CLOSE), no
     queda ninguno vivo, el puerto queda libre y la huella de las partidas REALES del dueno no cambia.
Lo que NO hace: no toca las instancias A y B del laboratorio, no lanza la version de Steam, no abre el 34333, no toca
  el cortafuegos, no mata ningun proceso (si algo no se cierra solo, lo dice y lo deja), no borra nada.
Guarda de memoria: antes de lanzar cada juego consulta 'lab.py memoria'; si no deja, espera 5 minutos y repite (hasta
  -EsperaDeMemoriaMinutos); no se salta.

Uso (una sola orden, desde cualquier carpeta):
  powershell -NoProfile -ExecutionPolicy Bypass -File "<...>\Cooperativo DD1\herramientas\e2e_h2\e2e_h2.ps1"
Opciones: -Variante sala|combate|todas (por defecto todas), -SinCompilar, -PlazoSegundos <s> (por paso; 300),
  -Laboratorio <carpeta>, -EsperaDeMemoriaMinutos <m>.
Sale con 0 si todo coincide y con 1 si algo falla. Cada pasada deja su carpeta en herramientas\e2e_h2\ejecuciones\.
#>
param(
    [ValidateSet('sala', 'combate', 'todas')][string]$Variante = 'todas',
    [string]$Laboratorio = '',
    [string]$ManifiestoSteam = 'D:\SteamLibrary\steamapps\appmanifest_262060.acf',
    [switch]$SinCompilar,
    [int]$PlazoSegundos = 300,
    [int]$EsperaDeMemoriaMinutos = 60
)

$ErrorActionPreference = 'Stop'
$env:PYTHONDONTWRITEBYTECODE = '1'   # las herramientas del laboratorio se usan sin escribir nada en su carpeta
$aqui = Split-Path -Parent $MyInvocation.MyCommand.Path
$proyecto = Split-Path -Parent (Split-Path -Parent $aqui)
if ($Laboratorio -eq '') { $Laboratorio = Join-Path (Split-Path -Parent $proyecto) 'Darkest Laboratorio' }
$exe = Join-Path $proyecto 'src\DDCoop.Demonio\bin\Debug\net9.0-windows\DDCoop.Demonio.exe'
$agente = Join-Path $proyecto 'src\DDCoop.Agente\bin\Release\net9.0\DDCoop.Agente.dll'
$labPy = Join-Path $Laboratorio 'lab.py'
$plantillas = Join-Path $Laboratorio 'plantillas'
$HuellaReal = 'e3886ab2bee39fbb420589b184a5e89fe8c19f5901717e7115b2a12618a50b70'
$fallos = New-Object System.Collections.Generic.List[string]
$script:demonios = @()

# Write-Host y no Write-Output: estas funciones se llaman desde otras que DEVUELVEN un valor (ver e2e_d1.ps1).
function Decir([string]$texto) { Write-Host $texto }
function Fallo([string]$texto) { $script:fallos.Add($texto); Write-Host "  [FALLO] $texto" }
function Bien([string]$texto) { Write-Host "  [ok] $texto" }
function Comprobar([bool]$condicion, [string]$texto) { if ($condicion) { Bien $texto } else { Fallo $texto } }

function Lab([string[]]$argumentos) {
    # Una orden de lab.py (del laboratorio; aqui solo se usa para preparar P y Q y para preguntar). Devuelve su salida.
    $salida = & python $labPy @argumentos 2>&1 | Out-String
    return $salida.Trim()
}

function Huellas([string]$carpeta) {
    $tabla = @{}
    if (-not (Test-Path -LiteralPath $carpeta)) { return $tabla }
    $raiz = (Resolve-Path -LiteralPath $carpeta).Path.TrimEnd('\')
    Get-ChildItem -LiteralPath $raiz -Recurse -File -Force | ForEach-Object {
        $tabla[$_.FullName.Substring($raiz.Length + 1)] = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    }
    return $tabla
}

function MismasHuellas($a, $b) {
    if ($a.Count -ne $b.Count) { return $false }
    foreach ($k in $a.Keys) { if (-not $b.ContainsKey($k) -or $b[$k] -ne $a[$k]) { return $false } }
    return $true
}

function EsperarMemoria([string]$paraQuien) {
    # Regla del laboratorio: si no hay holgura, esperar y repetir; nunca saltarsela. Con dos instancias ya vivas
    # (las de otro trabajo cuentan), la tercera pide 10 GB disponibles y compromiso por debajo del 90 %.
    $limite = (Get-Date).AddMinutes($EsperaDeMemoriaMinutos)
    while ($true) {
        $m = (Lab @('memoria')) | ConvertFrom-Json
        $vivas = @($m.instancias_vivas)
        $ok = if ($vivas.Count -ge 3) { $false } elseif ($vivas.Count -ge 2) { $m.disponible_mb -ge 10000 -and $m.compromiso_pct -lt 90 } else { [bool]$m.puedo_lanzar }
        if ($ok) { Bien "memoria para lanzar el juego de ${paraQuien}: $($m.disponible_mb) MB disponibles, compromiso $($m.compromiso_pct) %, vivas: [$($vivas -join ', ')]"; return $true }
        if ((Get-Date) -gt $limite) { Fallo "sin memoria para lanzar el juego de $paraQuien tras $EsperaDeMemoriaMinutos min ($($m.disponible_mb) MB, $($m.compromiso_pct) %, vivas: $($vivas -join ', '))"; return $false }
        Decir "    la guarda de memoria no deja lanzar ($($m.disponible_mb) MB, $($m.compromiso_pct) %, vivas: $($vivas -join ', ')): espero 5 minutos y repito"
        Start-Sleep -Seconds 300
    }
}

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
        Errores = New-Object System.Collections.Generic.List[string]; Horas = New-Object System.Collections.Generic.List[datetime]
        Salida = $p.StandardOutput.ReadLineAsync(); Error = $p.StandardError.ReadLineAsync(); PidJuego = 0
        PidsAnteriores = New-Object System.Collections.Generic.List[int]
    }
    $script:demonios += $d
    Decir ("  {0}: pid {1}  {2}" -f $nombre, $p.Id, ($argumentos -join ' '))
    return $d
}

function Bombear($d) {
    while ($null -ne $d.Salida -and $d.Salida.IsCompleted) {
        $linea = $d.Salida.Result
        if ($null -eq $linea) { $d.Salida = $null } else { $d.Lineas.Add($linea); $d.Horas.Add((Get-Date)); $d.Salida = $d.Proceso.StandardOutput.ReadLineAsync() }
    }
    while ($null -ne $d.Error -and $d.Error.IsCompleted) {
        $linea = $d.Error.Result
        if ($null -eq $linea) { $d.Error = $null } else { $d.Errores.Add($linea); $d.Error = $d.Proceso.StandardError.ReadLineAsync() }
    }
}

function Esperar($d, [string]$patron, [string]$que, [int]$desde = 0, [int]$plazo = $PlazoSegundos, [string]$fatal = '') {
    # Espera una linea (de la $desde en adelante) que case con el patron. Devuelve @{ M = coincidencia; I = indice; Hora }
    # o $null. Si sale antes una linea que casa con $fatal, no sigue esperando.
    $limite = (Get-Date).AddSeconds($plazo)
    while ($true) {
        Bombear $d
        for ($i = $desde; $i -lt $d.Lineas.Count; $i++) {
            $m = [regex]::Match($d.Lineas[$i], $patron)
            if ($m.Success) { return [pscustomobject]@{ M = $m; I = $i; Hora = $d.Horas[$i] } }
            if ($fatal -ne '' -and $d.Lineas[$i] -match $fatal) { Fallo "$($d.Nombre): en vez de '$que' salio: $($d.Lineas[$i])"; return $null }
        }
        if ((Get-Date) -gt $limite -or ($d.Proceso.HasExited -and $null -eq $d.Salida)) {
            Fallo "$($d.Nombre): no salio '$que' ($patron) en $plazo s"
            return $null
        }
        Start-Sleep -Milliseconds 50
    }
}

function Orden($d, [string]$orden, [string]$patron, [string]$que, [int]$plazo = $PlazoSegundos) {
    # Escribe una orden por la entrada del demonio y espera SU respuesta (una linea nueva).
    Bombear $d
    $desde = $d.Lineas.Count
    $d.Proceso.StandardInput.WriteLine($orden)
    return Esperar $d $patron $que $desde $plazo '^EVT JUEGO_ORDEN_FALLIDA '
}

function Pares([string]$texto) {
    # "a=1 b=2" -> tabla
    $t = @{}
    foreach ($par in ($texto -split ' ')) { $corte = $par.IndexOf('='); if ($corte -gt 0) { $t[$par.Substring(0, $corte)] = $par.Substring($corte + 1) } }
    return $t
}

function Despedir($d) {
    # Le pide salir (nunca se le mata) y espera a que termine solo: el demonio cierra antes SU juego con WM_CLOSE.
    if (-not $d.Proceso.HasExited) {
        try { $d.Proceso.StandardInput.WriteLine('salir'); $d.Proceso.StandardInput.Close() } catch { }
    }
    $limite = (Get-Date).AddSeconds(180)
    while (-not $d.Proceso.HasExited -and (Get-Date) -lt $limite) { Bombear $d; Start-Sleep -Milliseconds 50 }
    $limite = (Get-Date).AddSeconds(10)
    while (($null -ne $d.Salida -or $null -ne $d.Error) -and (Get-Date) -lt $limite) { Bombear $d; Start-Sleep -Milliseconds 20 }
}

function ApuntarInstancia([string]$n, $d, [string[]]$argumentosDelJuego) {
    # La ficha de la instancia como la escribe 'lab.py lanzar', para que 'lab.py estado / memoria / cerrar' la vean.
    $ficha = [ordered]@{
        pid = [int]$d.PidJuego; exe = (Join-Path $Laboratorio "raices\$n\_windowsnosteam\win64\Darkest.exe"); args = $argumentosDelJuego
        lanzada_utc = (Get-Date).ToUniversalTime().ToString('yyyyMMdd-HHmmss'); usuario = (Join-Path $Laboratorio "usuarios\$n")
        huella_real_al_lanzar = $HuellaReal; lanzada_por = 'e2e_h2.ps1 (DDCoop.Demonio)'
    }
    [System.IO.File]::WriteAllText((Join-Path $Laboratorio "raices\$n\instancia.json"), ($ficha | ConvertTo-Json), (New-Object System.Text.UTF8Encoding($false)))
}

function LineasDelRegistro([string]$ruta) {
    # app.log del juego, en lectura compartida (vale con el juego escribiendo), sin lineas vacias.
    $f = [System.IO.File]::Open($ruta, 'Open', 'Read', 'ReadWrite')
    try { $lector = New-Object System.IO.StreamReader($f, [System.Text.Encoding]::UTF8); $texto = $lector.ReadToEnd() } finally { $f.Dispose() }
    return @($texto -split "`n" | ForEach-Object { $_.TrimEnd("`r") } | Where-Object { $_.Trim().Length -gt 0 })
}

function JuegoVivo([int]$pidJuego) {
    if ($pidJuego -le 0) { return $false }
    $p = Get-Process -Id $pidJuego -ErrorAction SilentlyContinue
    return ($null -ne $p -and $p.ProcessName -eq 'Darkest')
}

function EsperarFinDelJuego([int]$pidJuego, [int]$plazo = 30) {
    # El demonio da el juego por cerrado en cuanto el proceso tiene codigo de salida; Windows tarda todavia un instante
    # en quitarlo de la lista de procesos (esta soltando su memoria) [MEDIDO: una pasada lo pillo ahi]. Se ESPERA a
    # que desaparezca (nunca se mata); devuelve los segundos esperados, o -1 si sigue en la lista.
    $reloj = [System.Diagnostics.Stopwatch]::StartNew()
    while ($reloj.Elapsed.TotalSeconds -lt $plazo) {
        if (-not (JuegoVivo $pidJuego)) { return [Math]::Round($reloj.Elapsed.TotalSeconds, 1) }
        Start-Sleep -Milliseconds 200
    }
    return -1
}

# =====================================================================================================================
# UNA PASADA
# =====================================================================================================================
function Pasada([string]$variante) {
    $marca = Get-Date -Format 'yyyyMMdd-HHmmss'
    $pasada = Join-Path $aqui "ejecuciones\$marca-$variante"
    New-Item -ItemType Directory -Force -Path $pasada | Out-Null
    $antesDeEstaPasada = $fallos.Count
    $script:demonios = @()
    $perfilP = Join-Path $Laboratorio 'usuarios\P\Documents\Darkest\profile_0'
    $perfilQ = Join-Path $Laboratorio 'usuarios\Q\Documents\Darkest\profile_0'
    Decir ""
    Decir "=== e2e_h2, variante '$variante' ($(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')) ==="

    # --- 1. Puertos en uso ANTES ---
    $antes = @(Get-NetTCPConnection -State Listen | Select-Object -ExpandProperty LocalPort -Unique | Sort-Object)
    Decir "[1] Puertos TCP en escucha antes: $($antes.Count) distintos. El 34333 (defecto del cooperativo) esta $(if ($antes -contains 34333) { 'EN USO por otro' } else { 'libre' }) y esta prueba NO lo abre: 127.0.0.1 con puerto 0 (efimero)."

    # --- 2. Preparar P y Q (solo P y Q; A y B son de otro trabajo) ---
    Decir "[2] Preparando las instancias P (anfitrion) y Q (invitado) del laboratorio"
    $estado = (Lab @('estado')) | ConvertFrom-Json
    foreach ($n in 'P', 'Q') {
        $ficha = $estado | Where-Object { $_.raiz -eq $n }
        if ($null -ne $ficha -and $ficha.viva) { Decir "    $n estaba viva de una pasada anterior: cierre normal (lab.py cerrar $n)"; Decir ("    " + (Lab @('cerrar', $n))) }
    }
    foreach ($n in 'P', 'Q') { [void](Lab @('opciones', $n, 'combat_pivot_camera=0')) }
    $r = (Lab @('instantanea', 'restaurar', 'P', 'ruinas-entrada')) | ConvertFrom-Json
    Comprobar ([bool]$r.identica) "P: instantanea ruinas-entrada restaurada (lo que habia, apartado en: $($r.lo_que_habia))"
    $r = (Lab @('instantanea', 'restaurar', 'Q', 'pueblo-semana1')) | ConvertFrom-Json
    Comprobar ([bool]$r.identica) "Q: instantanea pueblo-semana1 restaurada (OTRA partida; lo que habia, apartado en: $($r.lo_que_habia))"
    $qAntes = Huellas $perfilQ
    $pAntes = Huellas $perfilP
    Comprobar (-not $qAntes.ContainsKey('persist.raid.json') -and $pAntes.ContainsKey('persist.raid.json') -and -not (MismasHuellas $pAntes $qAntes)) "la partida de la mazmorra SOLO esta en P ($($pAntes.Count) ficheros, con persist.raid.json); Q tiene otra ($($qAntes.Count) ficheros, sin incursion)"
    $huella = (Lab @('huella')) | ConvertFrom-Json
    Comprobar ($huella.huella -eq $HuellaReal -and $huella.ficheros -eq 51) "huella de las partidas REALES antes: $($huella.huella) ($($huella.ficheros) ficheros)"
    if ($huella.huella -ne $HuellaReal) { Decir "    LA HUELLA REAL NO ES LA ESPERADA: no se lanza nada."; return }

    $comunes = @('--juego-plantillas', $plantillas, '--juego-agente', $agente, '--juego-semilla', '12345', '--juego-ventana', '6000,200', '--vida-maxima', '1200')
    if (Test-Path -LiteralPath $ManifiestoSteam) { $comunes += @('--manifiesto-steam', $ManifiestoSteam) }
    $argsDelJuego = @('-randomseed', '12345', '-skipfeflowintro', '-enet_mp', '-window_pos', '6000', '200')
    $puerto = 0; $ana = $null; $beto = $null; $reiniciado = $false; $carga = $null
    try {
        # --- 3. Ana: anfitrion con su juego (P), que entra en su mazmorra ---
        Decir "[3] Ana (anfitrion): demonio + juego P; entra en su mazmorra"
        if (-not (EsperarMemoria 'Ana')) { throw 'sin memoria' }
        $ana = Lanzar 'Ana' (@('anfitrion', '--nombre', 'Ana', '--datos', (Join-Path $pasada 'ana\datos'), '--escucha', '127.0.0.1:0',
                '--juego-raiz', (Join-Path $Laboratorio 'raices\P'), '--juego-usuario', (Join-Path $Laboratorio 'usuarios\P'), '--juego-entrar') + $comunes)
        $m = Esperar $ana '^EVT JUEGO_LANZADO pid=(\d+) segundos=(\S+) exe=([0-9a-f]{64}) ' 'JUEGO_LANZADO' 0 180 '^EVT JUEGO_NO_LANZADO '
        if ($null -eq $m) { throw 'Ana no lanzo su juego.' }
        $ana.PidJuego = [int]$m.M.Groups[1].Value
        ApuntarInstancia 'P' $ana $argsDelJuego
        Bien "Ana lanzo su juego: pid $($ana.PidJuego) en $($m.M.Groups[2].Value) s, ejecutable $($m.M.Groups[3].Value) (en la tabla de compilaciones)"
        $m = Esperar $ana '^EVT JUEGO_DENTRO segundos=(\S+) donde="([^"]*)"' 'JUEGO_DENTRO' 0 $PlazoSegundos '^EVT JUEGO_NO_LANZADO '
        if ($null -eq $m) { throw 'Ana no entro en su campana.' }
        Bien "Ana esta dentro de su mazmorra en $($m.M.Groups[1].Value) s: $($m.M.Groups[2].Value)"
        $m = Esperar $ana '^EVT ESCUCHANDO en=127\.0\.0\.1:(\d+)$' 'ESCUCHANDO' 0 60
        if ($null -eq $m) { throw 'Ana no llego a escuchar.' }
        $puerto = [int]$m.M.Groups[1].Value
        Bien "Ana escucha en 127.0.0.1:$puerto (efimero); aun no ha publicado nada"

        if ($variante -eq 'combate') {
            Decir "    Ana va a la sala de encima y hace hasta dos acciones de su combate"
            $m = Orden $ana 'sala 0 -1' '^EVT JUEGO_EN_SALA segundos=(\S+) linea="([^"]*)"' 'JUEGO_EN_SALA' 180
            if ($null -eq $m) { throw 'Ana no llego a la sala de encima.' }
            Comprobar ($m.M.Groups[2].Value -match "Battle!|move to area 'roo") "Ana llego a la sala en $($m.M.Groups[1].Value) s: $($m.M.Groups[2].Value)"
            # 'accion' = la primera (habilidad 1..4, monstruo por rango) que el juego acepte. Si a un heroe no le vale
            # ninguna (no llega a ningun enemigo), dice JUEGO_SIN_ACCION: la politica completa (mover, pasar) es del
            # laboratorio (combate.py) y del paquete E3. Aqui hace falta estar A MITAD del combate: una accion al menos.
            $hechas = 0
            foreach ($k in 1, 2) {
                $m = Orden $ana 'accion' '^EVT JUEGO_(ACCION habilidad=(\d) guid=(\d+) segundos=(\S+)|SIN_ACCION )' "JUEGO_ACCION $k" 180
                if ($null -eq $m) { throw "Ana no contesto a la accion $k." }
                if ($m.M.Groups[2].Success) { $hechas++; Bien "accion $k de Ana: habilidad $($m.M.Groups[2].Value) sobre el actor $($m.M.Groups[3].Value) ($($m.M.Groups[4].Value) s)" }
                else { Decir "    accion ${k}: al heroe de turno no le vale ninguna habilidad de ataque (JUEGO_SIN_ACCION): se publica aqui"; break }
            }
            Comprobar ($hechas -ge 1) "Ana ha hecho $hechas accion(es) de su combate"
        }
        $m = Orden $ana 'juego' '^EVT JUEGO_SITUACION (.*)$' 'JUEGO_SITUACION' 30
        $sitAnaAntes = if ($null -ne $m) { Pares $m.M.Groups[1].Value } else { @{} }
        if ($variante -eq 'combate') { Comprobar ($sitAnaAntes['combate'] -eq 'bs_turn_select_skill') "Ana esta A MITAD del combate, esperando orden: pantalla=$($sitAnaAntes['pantalla']) combate=$($sitAnaAntes['combate'])" }
        else { Comprobar ($sitAnaAntes['pantalla'] -eq 'Mazmorra') "Ana esta en la mazmorra, parada: pantalla=$($sitAnaAntes['pantalla']) combate=$($sitAnaAntes['combate'])" }

        # --- 4. Beto: se une con su juego (Q), que tiene OTRA partida ---
        Decir "[4] Beto (unirse): demonio + juego Q$(if ($variante -eq 'combate') { '; entra antes en SU campana (su pueblo)' } else { '; se queda en el menu' })"
        if (-not (EsperarMemoria 'Beto')) { throw 'sin memoria' }
        $argsBeto = @('unirse', '--nombre', 'Beto', '--datos', (Join-Path $pasada 'beto\datos'), '--semilla', "127.0.0.1:$puerto",
            '--juego-raiz', (Join-Path $Laboratorio 'raices\Q'), '--juego-usuario', (Join-Path $Laboratorio 'usuarios\Q')) + $comunes
        if ($variante -eq 'combate') { $argsBeto += '--juego-entrar' }
        $beto = Lanzar 'Beto' $argsBeto
        Comprobar ($ana.Proceso.Id -ne $beto.Proceso.Id) "son dos demonios distintos (pid $($ana.Proceso.Id) y pid $($beto.Proceso.Id))"
        $m = Esperar $beto '^EVT JUEGO_LANZADO pid=(\d+) segundos=(\S+) ' 'JUEGO_LANZADO' 0 180 '^EVT JUEGO_NO_LANZADO '
        if ($null -eq $m) { throw 'Beto no lanzo su juego.' }
        $beto.PidJuego = [int]$m.M.Groups[1].Value
        ApuntarInstancia 'Q' $beto $argsDelJuego
        Bien "Beto lanzo su juego: pid $($beto.PidJuego) en $($m.M.Groups[2].Value) s (son dos juegos: pid $($ana.PidJuego) y pid $($beto.PidJuego))"
        if ($variante -eq 'combate') {
            $m = Esperar $beto '^EVT JUEGO_DENTRO segundos=(\S+) donde="([^"]*)"' 'JUEGO_DENTRO (su pueblo)' 0 $PlazoSegundos '^EVT JUEGO_NO_LANZADO '
            if ($null -eq $m) { throw 'Beto no entro en su propia campana.' }
            Bien "Beto esta dentro de SU campana en $($m.M.Groups[1].Value) s: $($m.M.Groups[2].Value)"
        }

        # --- 5. Saludo, paridad, publicacion por alta, trasplante ---
        Decir "[5] Saludo, publicacion y trasplante"
        $m = Esperar $beto '^EVT ADMITIDO yo=(J\d+) guardian=(J\d+) ' 'ADMITIDO' 0 120
        if ($null -eq $m) { throw 'Beto no fue admitido.' }
        Comprobar ($m.M.Groups[1].Value -eq 'J2' -and $m.M.Groups[2].Value -eq 'J1') "Beto admitido como $($m.M.Groups[1].Value) por el Guardian $($m.M.Groups[2].Value)"
        $v = Esperar $beto '^EVT PARIDAD ok=(\S+) .* diferencias=(\d+) ' 'PARIDAD' 0 60
        if ($null -ne $v) { Comprobar ($v.M.Groups[1].Value -eq 'si') "paridad: ok=$($v.M.Groups[1].Value), $($v.M.Groups[2].Value) diferencias (mismo ejecutable, mismos DLC, sin mods)" }

        $pub = Esperar $ana '^EVT PERFIL_PUBLICADO version=(\d+) blob=([0-9a-f]{64}) bytes=(\d+) ficheros=(\d+)$' 'PERFIL_PUBLICADO (por el alta de Beto)' 0 180 '^EVT PERFIL_NO_PUBLICADO '
        if ($null -eq $pub) { throw 'Ana no publico su partida al llegar Beto.' }
        $version = $pub.M.Groups[1].Value; $blob = $pub.M.Groups[2].Value
        Bien "Ana publica SOLA al admitir a Beto: version $version, blob $blob ($($pub.M.Groups[3].Value) bytes, $($pub.M.Groups[4].Value) ficheros)"
        $pa = Esperar $ana "^EVT PERFIL_AZAR version=$version (.*)$" 'PERFIL_AZAR' 0 30
        $azarPublicado = if ($null -ne $pa) { Pares $pa.M.Groups[1].Value } else { @{} }
        if ($null -ne $pa) { Bien "con sus generadores de ese instante: $($pa.M.Groups[1].Value)" }
        $m = Esperar $ana "^EVT BARRERA version=$version esperando=J2 plazo=(\d+)$" 'BARRERA' 0 30
        if ($null -ne $m) { Bien "Ana retiene su entrada y espera a J2 (como mucho $($m.M.Groups[1].Value) s)" }

        $carga = Esperar $beto "^EVT PERFIL_CARGANDO version=$version blob=$blob plazo=(\d+)$" 'PERFIL_CARGANDO' 0 120
        if ($null -ne $carga) { Bien "Beto empieza el trasplante (plazo de carga $($carga.M.Groups[1].Value) s)" }
        $m = Esperar $ana '^EVT PRESENCIA jugador=J2 conectado=si donde=Cargando$' 'PRESENCIA de J2 = Cargando' 0 120
        if ($null -ne $m) { Bien 'Ana ve a Beto CARGANDO (conectado, no caido)' }
        # Un juego que aun no habia cargado ninguna campana se REINICIA para el trasplante (otro proceso, otro pid).
        $desdeCarga = if ($null -ne $carga) { $carga.I } else { 0 }
        $re = Esperar $beto "^EVT (JUEGO_RELANZADO pid=(\d+)|PERFIL_INSTALADO version=$version |PERFIL_NO_INSTALADO )" 'JUEGO_RELANZADO o PERFIL_INSTALADO' $desdeCarga $PlazoSegundos
        $reiniciado = ($null -ne $re) -and $re.M.Groups[2].Success
        if ($reiniciado) {
            $beto.PidsAnteriores.Add($beto.PidJuego)
            $beto.PidJuego = [int]$re.M.Groups[2].Value
            ApuntarInstancia 'Q' $beto $argsDelJuego
            Bien "Beto REINICIA su juego para el trasplante (salir al menu no basta: el juego guarda en memoria la cabecera de la campana): pid $($beto.PidsAnteriores[0]) cerrado con WM_CLOSE, pid $($beto.PidJuego) nuevo"
        } else { Fallo 'Beto no reinicio su juego para el trasplante (deberia: salir al menu no basta)' }
        # Si un intento falla, el demonio de Beto lo reintenta solo: se espera al bueno, pero un intento fallido es un FALLO.
        $inst = Esperar $beto "^EVT PERFIL_INSTALADO version=$version blob=$blob bytes=(\d+) ficheros=(\d+) carpeta=""([^""]*)"" detalle=""(.*)""$" 'PERFIL_INSTALADO' 0 $PlazoSegundos
        $fallidos = @($beto.Lineas | Where-Object { $_ -match '^EVT PERFIL_NO_INSTALADO ' })
        Comprobar ($fallidos.Count -eq 0) "Beto instalo a la primera ($($fallidos.Count) intentos fallidos)"
        $fallidos | ForEach-Object { Decir "    intento fallido: $_" }
        if ($null -eq $inst) { throw 'Beto no instalo la partida.' }
        $segundos = if ($null -ne $carga) { [Math]::Round(($inst.Hora - $carga.Hora).TotalSeconds, 1) } else { -1 }
        Bien "Beto instalo y entro en $segundos s: $($inst.M.Groups[4].Value)"
        $m = Esperar $ana "^EVT PERFIL_CONFIRMADO jugador=J2 version=$version blob=$blob " 'PERFIL_CONFIRMADO' 0 60
        if ($null -ne $m) { Bien 'Ana recibe la confirmacion de J2' }
        $m = Esperar $ana "^EVT BARRERA_FIN version=$version motivo=""([^""]*)""$" 'BARRERA_FIN' 0 60
        if ($null -ne $m) { Bien "Ana suelta su entrada: $($m.M.Groups[1].Value)" }
        Comprobar (@($ana.Lineas | Where-Object { $_ -match '^EVT JUGADOR_PERDIDO ' }).Count -eq 0) 'Ana no dio por caido a Beto en ningun momento'

        # El ORDEN del trasplante, por el registro de diagnostico del demonio de Beto.
        $registroBeto = @(Get-Content -LiteralPath (Join-Path $pasada 'beto\datos\demonio.log') -Encoding UTF8)
        $orden = if ($reiniciado) { @('ENTRADA_RETENIDA', 'JUEGO_CERRADO_PARA_TRASPLANTE', 'PERFIL_DESEMPAQUETADO', 'JUEGO_RELANZADO', 'JUEGO_DENTRO', 'AZAR_SELLADO', 'ENTRADA_SUELTA', 'PERFIL_INSTALADO') }
        else { @('ENTRADA_RETENIDA', 'JUEGO_EN_MENU', 'PERFIL_DESEMPAQUETADO', 'JUEGO_DENTRO', 'AZAR_SELLADO', 'ENTRADA_SUELTA', 'PERFIL_INSTALADO') }
        $desdeLinea = 0
        for ($i = 0; $i -lt $registroBeto.Count; $i++) { if ($registroBeto[$i] -match ' PERFIL_PEDIDO ') { $desdeLinea = $i } }
        $posiciones = @(); $enOrden = $true; $previa = $desdeLinea
        foreach ($codigo in $orden) {
            $pos = -1
            for ($i = $previa; $i -lt $registroBeto.Count; $i++) { if ($registroBeto[$i] -match " $codigo ") { $pos = $i; break } }
            if ($pos -lt 0) { $enOrden = $false } else { $previa = $pos + 1 }
            $posiciones += "$codigo@$pos"
        }
        Comprobar $enOrden "orden del trasplante en Beto (lineas de su demonio.log): $($posiciones -join ' < ')"
        $sellado = @($registroBeto | Where-Object { $_ -match ' AZAR_SELLADO ' }) | Select-Object -Last 1
        if ($null -ne $sellado) { Decir ("    " + ($sellado -replace '^.*AZAR_SELLADO\s+', 'AZAR_SELLADO: ')) }

        # --- 6. (c) Los generadores, leidos por el agente de cada juego ---
        Decir "[6] (c) Generadores de azar en los dos juegos (orden 'azar' de cada demonio = agente dentro de cada juego)"
        # battle cuelga de la INCURSION, no del combate [MEDIDO aqui]: dentro de una mazmorra existe siempre.
        $nombres = @('rules', 'presentacion', 'anonimo', 'battle')
        foreach ($lectura in 1, 2) {
            $a = Orden $ana 'azar' '^EVT AZAR (.*)$' 'AZAR' 30
            $b = Orden $beto 'azar' '^EVT AZAR (.*)$' 'AZAR' 30
            if ($null -eq $a -or $null -eq $b) { break }
            $ta = Pares $a.M.Groups[1].Value; $tb = Pares $b.M.Groups[1].Value
            Decir "    lectura ${lectura}: Ana  $($a.M.Groups[1].Value)"
            Decir "    lectura ${lectura}: Beto $($b.M.Groups[1].Value)"
            foreach ($n in $nombres) {
                Comprobar ($ta.ContainsKey($n) -and $ta[$n] -eq $tb[$n]) "lectura ${lectura}: $n coincide en los dos juegos ($($ta[$n]) = $($tb[$n]))"
                if ($lectura -eq 1) { Comprobar ($azarPublicado[$n] -eq $tb[$n]) "lectura 1: $n de Beto es el que publico Ana ($($azarPublicado[$n]))" }
            }
            if ($lectura -eq 1) { Start-Sleep -Seconds 5 }
        }
        $sa = Orden $ana 'juego' '^EVT JUEGO_SITUACION (.*)$' 'JUEGO_SITUACION' 30
        $sb = Orden $beto 'juego' '^EVT JUEGO_SITUACION (.*)$' 'JUEGO_SITUACION' 30
        if ($null -ne $sa -and $null -ne $sb) {
            $ta = Pares $sa.M.Groups[1].Value; $tb = Pares $sb.M.Groups[1].Value
            Decir "    Ana : $($sa.M.Groups[1].Value)"
            Decir "    Beto: $($sb.M.Groups[1].Value)"
            Comprobar ($ta['pantalla'] -eq $tb['pantalla'] -and $ta['combate'] -eq $tb['combate']) "los dos juegos estan en el mismo punto: pantalla=$($tb['pantalla']) combate=$($tb['combate'])"
            Comprobar ($ta['entrada_retenida'] -eq 'no' -and $tb['entrada_retenida'] -eq 'no') 'las dos entradas estan sueltas'
            if ($variante -eq 'combate') { Comprobar ($tb['combate'] -eq 'bs_turn_select_skill') 'Beto aparece A MITAD del combate, en bs_turn_select_skill' }
        }
        if ($variante -eq 'combate') {
            # Mismos actores: guid:clase:bando:rango segun el registro de CADA juego. El de Ana conserva a los que
            # murieron sin dejar cadaver (el registro no los retira): los heroes tienen que coincidir uno a uno y
            # todo monstruo que ve Beto tiene que estar igual en Ana.
            $aa = Orden $ana 'actores' '^EVT ACTORES ?(.*)$' 'ACTORES' 30
            $ab = Orden $beto 'actores' '^EVT ACTORES ?(.*)$' 'ACTORES' 30
            if ($null -ne $aa -and $null -ne $ab) {
                $la = @($aa.M.Groups[1].Value -split ' ' | Where-Object { $_ }); $lb = @($ab.M.Groups[1].Value -split ' ' | Where-Object { $_ })
                Decir "    actores de Ana : $($la -join ' ')"
                Decir "    actores de Beto: $($lb -join ' ')"
                $ha = @($la | Where-Object { $_ -match ':heroe:' }); $hb = @($lb | Where-Object { $_ -match ':heroe:' })
                Comprobar ($ha.Count -eq 4 -and (($ha -join ' ') -eq ($hb -join ' '))) "los 4 heroes estan en los mismos rangos en los dos juegos: $($hb -join ' ')"
                $mb = @($lb | Where-Object { $_ -match ':monstruo:' })
                Comprobar ($mb.Count -ge 1 -and @($mb | Where-Object { $la -notcontains $_ }).Count -eq 0) "los monstruos que ve Beto ($($mb -join ' ')) estan igual en el juego de Ana"
            }
        }

        # --- 7. (a) estado_partida.py sobre los dos perfiles ---
        Decir "[7] (a) python estado_partida.py sobre los dos perfiles (herramienta del laboratorio)"
        $comparacion = & python (Join-Path $aqui 'comparar_estado.py') $Laboratorio $perfilP $perfilQ $pasada 'P' 'Q' 2>&1
        $codigoComparacion = $LASTEXITCODE
        $comparacion | ForEach-Object { Decir "    $_" }
        Comprobar ($codigoComparacion -eq 0) "estado_partida.py da lo mismo en P y en Q: feudo (oro), plantel (heroes), incursion (zona, casilla, inventario$(if ($variante -eq 'combate') { ', combate: ronda, monstruos, iniciativa, semilla' })) y mapa; lo que no cuenta va en las lineas NO CUENTA"
        $hp = Huellas $perfilP; $hq = Huellas $perfilQ
        $iguales = @($hp.Keys | Where-Object { $hq.ContainsKey($_) -and $hq[$_] -eq $hp[$_] }).Count
        Decir "    (ficheros identicos byte a byte ahora, con los dos juegos dentro y guardando cada uno lo suyo: $iguales de $($hp.Count))"

        # --- 8. (d) Lo que Beto tenia esta apartado, no borrado ---
        Decir "[8] (d) Lo que Beto tenia en su ranura"
        $respaldos = @(Get-ChildItem -LiteralPath (Join-Path $pasada 'beto\datos\respaldos-perfil') -Directory -ErrorAction SilentlyContinue)
        Comprobar ($respaldos.Count -ge 1) "hay $($respaldos.Count) carpeta(s) de respaldo en beto\datos\respaldos-perfil"
        if ($respaldos.Count -ge 1) {
            $primero = $respaldos | Sort-Object Name | Select-Object -First 1
            if ($variante -eq 'combate') {
                # Beto entro en su campana antes de unirse: su juego pudo reescribir ficheros. Se compara el contenido LEIDO.
                $apartado = Huellas $primero.FullName
                $faltan = @($qAntes.Keys | Where-Object { -not $apartado.ContainsKey($_) })
                $identicos = @($qAntes.Keys | Where-Object { $apartado.ContainsKey($_) -and $apartado[$_] -eq $qAntes[$_] }).Count
                Comprobar ($faltan.Count -eq 0) "apartado en $($primero.Name): estan los $($qAntes.Count) ficheros que Beto tenia ($identicos identicos a la instantanea; el resto los reescribio su juego al entrar en su pueblo)"
            } else {
                Comprobar (MismasHuellas $qAntes (Huellas $primero.FullName)) "apartado en $($primero.Name): los $($qAntes.Count) ficheros que Beto tenia, identicos byte a byte (SHA-256 uno a uno)"
            }
        }
    }
    catch {
        Fallo "excepcion: $($_.Exception.Message)"
    }
    finally {
        # --- 9. (e) Todo termina SOLO: se pide salir; cada demonio cierra su juego con WM_CLOSE; nunca se mata nada ---
        Decir "[9] (e) Despedida"
        foreach ($d in ($script:demonios | Sort-Object { $_.Nombre } -Descending)) { Despedir $d }   # primero Beto, luego Ana
    }

    foreach ($d in $script:demonios) {
        $codigo = if ($d.Proceso.HasExited) { $d.Proceso.ExitCode } else { 'SIGUE VIVO' }
        Comprobar ($d.Proceso.HasExited -and $d.Proceso.ExitCode -eq 0) "el demonio de $($d.Nombre) (pid $($d.Proceso.Id)) termino solo, codigo $codigo"
        Comprobar ($d.Lineas -contains 'EVT FIN codigo=0') "$($d.Nombre) dijo EVT FIN codigo=0"
        if ($d.PidJuego -gt 0) {
            Comprobar ($d.Lineas -contains 'EVT JUEGO_CERRADO ok=si') "$($d.Nombre) cerro su juego con WM_CLOSE (EVT JUEGO_CERRADO ok=si)"
            $espera = EsperarFinDelJuego $d.PidJuego
            Comprobar ($espera -ge 0) "el juego de $($d.Nombre) (pid $($d.PidJuego)) ya no esta en la lista de procesos (desaparecio solo a los $espera s de terminar su demonio)"
            foreach ($viejo in $d.PidsAnteriores) { Comprobar (-not (JuegoVivo $viejo)) "el juego anterior de $($d.Nombre) (pid $viejo, el de antes del reinicio) tampoco" }
        }
    }
    if ($null -ne $ana) { Comprobar (@($ana.Lineas | Where-Object { $_ -eq 'EVT JUGADOR_PERDIDO jugador=J2 motivo=Adios' }).Count -eq 1) 'Ana vio despedirse a Beto (JUGADOR_PERDIDO motivo=Adios), una sola vez' }
    $vivos = @(Get-Process -Name 'DDCoop.Demonio' -ErrorAction SilentlyContinue)
    Comprobar ($vivos.Count -eq 0) "no queda ningun DDCoop.Demonio vivo en la maquina ($($vivos.Count))"
    $estado = (Lab @('estado')) | ConvertFrom-Json
    foreach ($n in 'P', 'Q') { $ficha = $estado | Where-Object { $_.raiz -eq $n }; Comprobar (-not $ficha.viva) "lab.py estado: la instancia $n no esta viva" }
    $despues = @(Get-NetTCPConnection -State Listen | Select-Object -ExpandProperty LocalPort -Unique | Sort-Object)
    if ($puerto -gt 0) { Comprobar (-not ($despues -contains $puerto)) "el puerto efimero $puerto ya no esta en escucha" }
    Comprobar (-not ($despues -contains 34333) -or ($antes -contains 34333)) 'el 34333 no lo ha abierto esta prueba'

    # --- (b) Los dos registros del juego ---
    Decir "[10] (b) Registros de los dos juegos"
    foreach ($n in 'P', 'Q') {
        $ruta = Join-Path $Laboratorio "raices\$n\app.log"
        if (-not (Test-Path -LiteralPath $ruta)) { Fallo "no existe $ruta"; continue }
        $lineas = LineasDelRegistro $ruta
        $cargas = @(); $activas = @()
        for ($i = 0; $i -lt $lineas.Count; $i++) {
            if ($lineas[$i] -match 'as_load_campaign') { $cargas += $i }
            if ($lineas[$i] -match 'DungeonController: m_IsInputActive=1') { $activas += $i }
        }
        Copy-Item -LiteralPath $ruta -Destination (Join-Path $pasada "app-$n.log")
        if ($activas.Count -eq 0) { Fallo "el app.log de $n no dice DungeonController: m_IsInputActive=1"; continue }
        $ultima = $lineas[$activas[-1]]
        if ($n -eq 'P') {
            Comprobar ($cargas.Count -eq 1 -and $activas[-1] -gt $cargas[-1]) "app.log de P (Ana): $($cargas.Count) carga de campana y despues '$($ultima.Trim())' (Ana no recargo: sigue en la suya)"
        } else {
            # Tras un reinicio el app.log es nuevo (el anterior queda apartado como app-<fecha>-ddcoop.log): una sola carga.
            $esperadas = if ($reiniciado) { 1 } elseif ($variante -eq 'combate') { 2 } else { 1 }
            $hora = [datetime]::MinValue
            if ($ultima -match '^\[(\d{4}-\d\d-\d\d \d\d:\d\d:\d\d)\]') { $hora = [datetime]::ParseExact($Matches[1], 'yyyy-MM-dd HH:mm:ss', $null) }
            $trasInstalar = ($null -ne $carga) -and ($hora -ge $carga.Hora.AddSeconds(-1))
            Comprobar ($cargas.Count -eq $esperadas -and $activas[-1] -gt $cargas[-1] -and $trasInstalar) "app.log de Q (Beto): $($cargas.Count) carga(s) de campana; tras la ultima, '$($ultima.Trim())', DESPUES de empezar el trasplante ($(if ($null -ne $carga) { $carga.Hora.ToString('HH:mm:ss') }))"
        }
    }

    # --- La huella de las partidas reales ---
    $huella = (Lab @('huella')) | ConvertFrom-Json
    Comprobar ($huella.huella -eq $HuellaReal -and $huella.ficheros -eq 51) "huella de las partidas REALES despues: $($huella.huella) ($($huella.ficheros) ficheros): intacta"

    foreach ($d in $script:demonios) {
        [System.IO.File]::WriteAllLines((Join-Path $pasada "salida-$($d.Nombre).txt"), $d.Lineas, (New-Object System.Text.UTF8Encoding($false)))
        Decir "--- salida de $($d.Nombre) ---"; $d.Lineas | ForEach-Object { Decir "    $_" }
        if ($d.Errores.Count -gt 0) { Decir "--- errores de $($d.Nombre) ---"; $d.Errores | ForEach-Object { Decir "    $_" } }
    }
    Decir "Carpeta de esta pasada (demonio.log de cada uno, estado-P/Q.json, app-P/Q.log): $pasada"
    $deEsta = $fallos.Count - $antesDeEstaPasada
    Decir "VARIANTE '$variante': $(if ($deEsta -eq 0) { 'BIEN' } else { "FALLO ($deEsta)" })"
}

# =====================================================================================================================
Decir "=== e2e_h2: dos demonios como procesos en 127.0.0.1, cada uno con su juego real ($(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')) ==="
if (-not (Test-Path -LiteralPath $labPy)) { Decir "RESULTADO: FALLO (no encuentro el laboratorio: $labPy)"; exit 1 }

# --- 0. Compilar (sin servidores de compilacion vivos). El agente, en Release y con NINGUN juego que lo tenga cargado. ---
if (-not $SinCompilar) {
    Decir "[0] Compilando el demonio (Debug) y el agente (Release)..."
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'; $env:DOTNET_NOLOGO = '1'
    $vivas = @(((Lab @('memoria')) | ConvertFrom-Json).instancias_vivas)
    if ($vivas -contains 'P' -or $vivas -contains 'Q') { Decir "RESULTADO: FALLO (P o Q estan vivas: tienen el agente cargado y no se puede compilar; cerrarlas con lab.py cerrar)"; exit 1 }
    $compilacion = & dotnet build (Join-Path $proyecto 'src\DDCoop.Demonio\DDCoop.Demonio.csproj') -nodeReuse:false -p:UseSharedCompilation=false -v:q 2>&1
    if ($LASTEXITCODE -ne 0) { $compilacion | Select-Object -Last 20 | ForEach-Object { Decir "    $_" }; Decir "RESULTADO: FALLO (no compila el demonio)"; exit 1 }
    if ($vivas.Count -eq 0) {
        $compilacion = & dotnet build (Join-Path $proyecto 'src\DDCoop.Agente\DDCoop.Agente.csproj') -c Release -nodeReuse:false -p:UseSharedCompilation=false -v:q 2>&1
        if ($LASTEXITCODE -ne 0) { $compilacion | Select-Object -Last 20 | ForEach-Object { Decir "    $_" }; Decir "RESULTADO: FALLO (no compila el agente)"; exit 1 }
        Bien "compilados: $exe y $agente"
    } else {
        Bien "compilado: $exe. El agente NO se recompila: hay instancias del laboratorio vivas ($($vivas -join ', ')) que pueden tenerlo cargado; se usa el que hay."
    }
}
foreach ($f in $exe, $agente, (Join-Path $plantillas 'menu.bin')) { if (-not (Test-Path -LiteralPath $f)) { Decir "RESULTADO: FALLO (no existe $f)"; exit 1 } }

$variantes = if ($Variante -eq 'todas') { @('sala', 'combate') } else { @($Variante) }
foreach ($v in $variantes) { Pasada $v }

Decir ""
if ($fallos.Count -eq 0) { Decir "RESULTADO: BIEN - variante(s) $($variantes -join ' y '): los dos juegos quedaron en la misma partida, con los mismos generadores, y todo termino solo."; exit 0 }
Decir "RESULTADO: FALLO ($($fallos.Count))"; $fallos | ForEach-Object { Decir "  - $_" }; exit 1
