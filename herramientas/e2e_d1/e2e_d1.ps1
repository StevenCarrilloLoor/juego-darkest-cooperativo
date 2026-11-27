<#
e2e_d1.ps1 - Prueba de PUNTA A PUNTA del paquete D1 (hito H2) del Cooperativo DD1.

Que hace: arranca DOS demonios (DDCoop.Demonio.exe) como PROCESOS distintos en 127.0.0.1 con puerto efimero:
  Ana (anfitrion) publica una COPIA de la instantanea del laboratorio (ruinas-entrada\profile_0) y Beto (unirse)
  se saluda, pasa la paridad y recibe la partida en una carpeta propia.
Que comprueba (todo MEDIDO aqui, con Get-FileHash, no creyendo a los demonios):
  1. saludo: Beto admitido como J2 por el Guardian J1;
  2. paridad: veredicto ok, con la huella esperada = la del manifiesto de Ana y la obtenida = la de Beto;
  3. blob: el SHA-256 que publica Ana = el que instala Beto = el del fichero .blob en el almacen de CADA demonio;
  4. ficheros: la carpeta de destino tiene los mismos ficheros que la instantanea, byte a byte (SHA-256 uno a uno);
  5. la instantanea original no ha cambiado; los dos demonios terminan SOLOS (orden 'salir') con codigo 0 y no
     queda ninguno vivo; el puerto queda libre.
Lo que NO hace: no lanza el juego, no toca el laboratorio (solo LEE la instantanea y, para la paridad, el
  ejecutable y la carpeta dlc de dos raices espejo), no abre el puerto 34333, no toca el cortafuegos, no mata nada.

Uso (una sola orden, desde cualquier carpeta):
  powershell -NoProfile -ExecutionPolicy Bypass -File "<...>\Cooperativo DD1\herramientas\e2e_d1\e2e_d1.ps1"
Opciones: -SinCompilar (usa el demonio ya compilado), -SinJuego (paridad sin ejecutable ni DLC),
  -Instantanea <carpeta profile_N>, -RaizAna / -RaizBeto <raiz espejo del juego>.
Sale con 0 si todo coincide y con 1 si algo falla. Cada pasada deja su carpeta en herramientas\e2e_d1\ejecuciones\.
#>
param(
    [string]$Instantanea = (Join-Path $PSScriptRoot '..\..\..\Darkest Laboratorio\instantaneas\ruinas-entrada\profile_0'),
    [string]$RaizAna = (Join-Path $PSScriptRoot '..\..\..\Darkest Laboratorio\raices\P'),
    [string]$RaizBeto = (Join-Path $PSScriptRoot '..\..\..\Darkest Laboratorio\raices\Q'),
    [string]$ManifiestoSteam = 'D:\SteamLibrary\steamapps\appmanifest_262060.acf',
    [switch]$SinCompilar,
    [switch]$SinJuego,
    [int]$PlazoSegundos = 60
)

$ErrorActionPreference = 'Stop'
$aqui = Split-Path -Parent $MyInvocation.MyCommand.Path
$proyecto = Split-Path -Parent (Split-Path -Parent $aqui)
$exe = Join-Path $proyecto 'src\DDCoop.Demonio\bin\Debug\net9.0-windows\DDCoop.Demonio.exe'
$fallos = New-Object System.Collections.Generic.List[string]
$demonios = @()

# Write-Host y no Write-Output: estas funciones se llaman desde otras que DEVUELVEN un valor, y en PowerShell todo
# lo que una funcion escribe con Write-Output pasa a formar parte de lo que devuelve.
function Decir([string]$texto) { Write-Host $texto }
function Fallo([string]$texto) { $script:fallos.Add($texto); Write-Host "  [FALLO] $texto" }
function Bien([string]$texto) { Write-Host "  [ok] $texto" }
function Comprobar([bool]$condicion, [string]$texto) { if ($condicion) { Bien $texto } else { Fallo $texto } }

function Huellas([string]$carpeta) {
    # ruta relativa -> SHA-256, de todos los ficheros de una carpeta
    $tabla = @{}
    $raiz = (Resolve-Path -LiteralPath $carpeta).Path.TrimEnd('\')
    Get-ChildItem -LiteralPath $raiz -Recurse -File -Force | ForEach-Object {
        $tabla[$_.FullName.Substring($raiz.Length + 1)] = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    }
    return $tabla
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
        Errores = New-Object System.Collections.Generic.List[string]
        Salida = $p.StandardOutput.ReadLineAsync(); Error = $p.StandardError.ReadLineAsync()
    }
    $script:demonios += $d
    Decir ("  {0}: pid {1}  {2}" -f $nombre, $p.Id, ($argumentos -join ' '))
    return $d
}

function Bombear($d) {
    # Lee, sin bloquear, lo que el demonio haya escrito desde la ultima vez.
    while ($null -ne $d.Salida -and $d.Salida.IsCompleted) {
        $linea = $d.Salida.Result
        if ($null -eq $linea) { $d.Salida = $null } else { $d.Lineas.Add($linea); $d.Salida = $d.Proceso.StandardOutput.ReadLineAsync() }
    }
    while ($null -ne $d.Error -and $d.Error.IsCompleted) {
        $linea = $d.Error.Result
        if ($null -eq $linea) { $d.Error = $null } else { $d.Errores.Add($linea); $d.Error = $d.Proceso.StandardError.ReadLineAsync() }
    }
}

function Esperar($d, [string]$patron, [string]$que) {
    # Espera una linea de la salida del demonio que case con el patron; devuelve la coincidencia (o $null).
    $limite = (Get-Date).AddSeconds($PlazoSegundos)
    while ($true) {
        Bombear $d
        foreach ($linea in $d.Lineas) { $m = [regex]::Match($linea, $patron); if ($m.Success) { return $m } }
        if ((Get-Date) -gt $limite -or ($d.Proceso.HasExited -and $null -eq $d.Salida)) {
            Fallo "$($d.Nombre): no salio '$que' ($patron)"
            return $null
        }
        Start-Sleep -Milliseconds 50
    }
}

function Despedir($d) {
    # Le pide salir (nunca se le mata) y espera a que termine solo.
    if (-not $d.Proceso.HasExited) {
        try { $d.Proceso.StandardInput.WriteLine('salir'); $d.Proceso.StandardInput.Close() } catch { }
    }
    $limite = (Get-Date).AddSeconds(150)   # mas que --vida-maxima: en el peor caso se apaga el solo
    while (-not $d.Proceso.HasExited -and (Get-Date) -lt $limite) { Bombear $d; Start-Sleep -Milliseconds 50 }
    # Ya ha terminado: se lee lo que quede en sus tuberias hasta el final (su ultima linea es EVT FIN).
    $limite = (Get-Date).AddSeconds(10)
    while (($null -ne $d.Salida -or $null -ne $d.Error) -and (Get-Date) -lt $limite) { Bombear $d; Start-Sleep -Milliseconds 20 }
}

Decir "=== e2e_d1: dos demonios como procesos en 127.0.0.1 ($(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')) ==="

# --- 0. Compilar (sin servidores de compilacion vivos) ---
if (-not $SinCompilar) {
    Decir "[0] Compilando el demonio..."
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'; $env:DOTNET_NOLOGO = '1'
    $compilacion = & dotnet build (Join-Path $proyecto 'src\DDCoop.Demonio\DDCoop.Demonio.csproj') -nodeReuse:false -p:UseSharedCompilation=false -v:q 2>&1
    if ($LASTEXITCODE -ne 0) { $compilacion | Select-Object -Last 20 | ForEach-Object { Decir "    $_" }; Decir "RESULTADO: FALLO (no compila)"; exit 1 }
    Bien "compilado: $exe"
}
if (-not (Test-Path -LiteralPath $exe)) { Decir "RESULTADO: FALLO (no existe $exe)"; exit 1 }
if (-not (Test-Path -LiteralPath $Instantanea)) { Decir "RESULTADO: FALLO (no existe la instantanea $Instantanea)"; exit 1 }

# --- 1. Puertos en uso ANTES (el dueno tiene proyectos en segundo plano) ---
$antes = @(Get-NetTCPConnection -State Listen | Select-Object -ExpandProperty LocalPort -Unique | Sort-Object)
Decir "[1] Puertos TCP en escucha antes: $($antes.Count) distintos. El 34333 (defecto del cooperativo) esta $(if ($antes -contains 34333) { 'EN USO por otro' } else { 'libre' }) y esta prueba NO lo abre: usa 127.0.0.1 con puerto 0 (efimero)."

# --- 2. Carpetas de esta pasada y copia de la instantanea ---
$pasada = Join-Path $aqui ("ejecuciones\" + (Get-Date -Format 'yyyyMMdd-HHmmss'))
$perfilAna = Join-Path $pasada 'ana\profile_0'
$destinoBeto = Join-Path $pasada 'beto\destino\profile_0'
New-Item -ItemType Directory -Force -Path $perfilAna | Out-Null
$instantaneaAntes = Huellas $Instantanea
Copy-Item -Path (Join-Path $Instantanea '*') -Destination $perfilAna -Recurse -Force
Decir "[2] Instantanea (solo lectura): $Instantanea"
Decir "    $($instantaneaAntes.Count) ficheros, $((Get-ChildItem -LiteralPath $Instantanea -Recurse -File | Measure-Object Length -Sum).Sum) bytes. Copiada a $perfilAna"
Decir "    Destino de Beto (aun no existe): $destinoBeto"

# --- 3. Paridad: cada demonio describe SU juego (dos raices espejo distintas, solo lectura) ---
$paridadAna = @(); $paridadBeto = @()
if (-not $SinJuego) {
    $exeAna = Join-Path $RaizAna '_windowsnosteam\win64\Darkest.exe'
    $exeBeto = Join-Path $RaizBeto '_windowsnosteam\win64\Darkest.exe'
    if ((Test-Path -LiteralPath $exeAna) -and (Test-Path -LiteralPath $exeBeto)) {
        $paridadAna = @('--juego-exe', $exeAna, '--juego-carpeta', $RaizAna)
        $paridadBeto = @('--juego-exe', $exeBeto, '--juego-carpeta', $RaizBeto)
        if (Test-Path -LiteralPath $ManifiestoSteam) { $paridadAna += @('--manifiesto-steam', $ManifiestoSteam); $paridadBeto += @('--manifiesto-steam', $ManifiestoSteam) }
        Decir "[3] Paridad con juego: Ana describe $RaizAna y Beto $RaizBeto (ejecutable sin Steam, carpeta dlc, carpeta mods)."
    } else {
        Decir "[3] No estan las raices espejo del laboratorio: la paridad va SIN juego (solo lo que declara la partida)."
    }
} else { Decir "[3] Paridad SIN juego (-SinJuego)." }

$codigoAna = $null; $codigoBeto = $null; $puerto = 0; $blob = ''
try {
    # --- 4. Ana: anfitrion ---
    Decir "[4] Arrancando los demonios (cada uno con --vida-maxima 120: si esta prueba muriera, se apagarian solos)"
    $ana = Lanzar 'Ana' (@('anfitrion', '--nombre', 'Ana', '--datos', (Join-Path $pasada 'ana\datos'), '--escucha', '127.0.0.1:0',
            '--perfil', $perfilAna, '--publicar', '--vida-maxima', '120') + $paridadAna)
    $m = Esperar $ana '^EVT ESCUCHANDO en=127\.0\.0\.1:(\d+)$' 'ESCUCHANDO'
    if ($null -eq $m) { throw 'Ana no llego a escuchar.' }
    $puerto = [int]$m.Groups[1].Value
    $m = Esperar $ana '^EVT PERFIL_PUBLICADO version=1 blob=([0-9a-f]{64}) bytes=(\d+) ficheros=(\d+)$' 'PERFIL_PUBLICADO'
    if ($null -eq $m) { throw 'Ana no publico la partida.' }
    $blob = $m.Groups[1].Value
    Bien "Ana escucha en 127.0.0.1:$puerto y publica la partida: blob $blob ($($m.Groups[2].Value) bytes, $($m.Groups[3].Value) ficheros)"

    # --- 5. Beto: se une ---
    $beto = Lanzar 'Beto' (@('unirse', '--nombre', 'Beto', '--datos', (Join-Path $pasada 'beto\datos'), '--semilla', "127.0.0.1:$puerto",
            '--perfil', $destinoBeto, '--vida-maxima', '120') + $paridadBeto)
    Comprobar ($ana.Proceso.Id -ne $beto.Proceso.Id) "son dos procesos distintos (pid $($ana.Proceso.Id) y pid $($beto.Proceso.Id))"

    Decir "[5] Saludo"
    $m = Esperar $beto '^EVT ADMITIDO yo=(J\d+) guardian=(J\d+) partida=(\S+) termino=(\S+)$' 'ADMITIDO'
    if ($null -ne $m) { Comprobar ($m.Groups[1].Value -eq 'J2' -and $m.Groups[2].Value -eq 'J1') "Beto admitido como $($m.Groups[1].Value) por el Guardian $($m.Groups[2].Value) (partida $($m.Groups[3].Value), $($m.Groups[4].Value))" }
    $m = Esperar $ana '^EVT JUGADOR_ADMITIDO jugador=J2 nombre="Beto"$' 'JUGADOR_ADMITIDO'
    if ($null -ne $m) { Bien 'Ana lo ve: JUGADOR_ADMITIDO jugador=J2 nombre="Beto"' }

    Decir "[6] Paridad"
    $ia = Esperar $ana '^EVT INICIADO .*paridad=([0-9a-f]{64}) exe=(\S+) ' 'INICIADO'
    $ib = Esperar $beto '^EVT INICIADO .*paridad=([0-9a-f]{64}) exe=(\S+) ' 'INICIADO'
    $v = Esperar $beto '^EVT PARIDAD ok=(\S+) esperada=([0-9a-f]{64}) obtenida=([0-9a-f]{64}) diferencias=(\d+) omitidas=(\d+)$' 'PARIDAD'
    if ($null -ne $ia -and $null -ne $ib -and $null -ne $v) {
        Decir "    manifiesto de Ana : $($ia.Groups[1].Value)  ejecutable $($ia.Groups[2].Value)"
        Decir "    manifiesto de Beto: $($ib.Groups[1].Value)  ejecutable $($ib.Groups[2].Value)"
        Comprobar ($v.Groups[1].Value -eq 'si') "veredicto del Guardian: ok=$($v.Groups[1].Value), $($v.Groups[4].Value) diferencias"
        Comprobar ($v.Groups[2].Value -eq $ia.Groups[1].Value) 'la huella ESPERADA del veredicto es la del manifiesto de Ana'
        Comprobar ($v.Groups[3].Value -eq $ib.Groups[1].Value) 'la huella OBTENIDA del veredicto es la del manifiesto de Beto'
        if (-not $SinJuego -and $paridadAna.Count -gt 0) {
            Comprobar ($ia.Groups[2].Value -eq $ib.Groups[2].Value -and $ia.Groups[2].Value -ne 'ninguno') 'los dos ejecutables (dos copias distintas) tienen el mismo SHA-256'
            $real = (Get-FileHash -LiteralPath (Join-Path $RaizAna '_windowsnosteam\win64\Darkest.exe') -Algorithm SHA256).Hash.ToLowerInvariant()
            Comprobar ($real -eq $ia.Groups[2].Value) "y es el que da Get-FileHash sobre el ejecutable de Ana ($real)"
        }
    }

    Decir "[7] Blob de perfil"
    $m = Esperar $beto '^EVT PERFIL_INSTALADO version=1 blob=([0-9a-f]{64}) bytes=(\d+) ficheros=(\d+) ' 'PERFIL_INSTALADO'
    if ($null -ne $m) { Comprobar ($m.Groups[1].Value -eq $blob) "Beto instala el blob $($m.Groups[1].Value) ($($m.Groups[3].Value) ficheros)" }
    $m = Esperar $ana "^EVT PERFIL_CONFIRMADO jugador=J2 version=1 blob=$blob " 'PERFIL_CONFIRMADO'
    if ($null -ne $m) { Bien 'Ana recibe la confirmacion: PERFIL_CONFIRMADO jugador=J2 version=1' }
    $m = Esperar $ana "^EVT BLOB_ENTREGADO a=J2 blob=$blob$" 'BLOB_ENTREGADO'

    # El SHA-256 del blob, medido AQUI sobre el fichero del almacen de cada demonio (su nombre es su huella).
    foreach ($quien in 'ana', 'beto') {
        $ruta = Join-Path $pasada ("$quien\datos\blobs\blobs\" + $blob.Substring(0, 2) + "\$blob.blob")
        if (Test-Path -LiteralPath $ruta) {
            $h = (Get-FileHash -LiteralPath $ruta -Algorithm SHA256).Hash.ToLowerInvariant()
            Comprobar ($h -eq $blob) "almacen de ${quien}: $((Get-Item -LiteralPath $ruta).Length) bytes, Get-FileHash = $h"
        } else { Fallo "no esta el blob en el almacen de ${quien}: $ruta" }
    }

    Decir "[8] Ficheros de la partida: instantanea del laboratorio frente a la carpeta de destino de Beto"
    $esperado = $instantaneaAntes
    $obtenido = if (Test-Path -LiteralPath $destinoBeto) { Huellas $destinoBeto } else { @{} }
    Comprobar ($obtenido.Count -eq $esperado.Count) "mismo numero de ficheros: $($obtenido.Count) de $($esperado.Count)"
    $distintos = 0
    foreach ($ruta in ($esperado.Keys | Sort-Object)) {
        $igual = $obtenido.ContainsKey($ruta) -and $obtenido[$ruta] -eq $esperado[$ruta]
        if (-not $igual) { $distintos++ }
        Decir ("    {0}  {1,-34} {2}" -f $(if ($igual) { 'igual   ' } else { 'DISTINTO' }), $ruta, $esperado[$ruta])
    }
    Comprobar ($distintos -eq 0) "los $($esperado.Count) ficheros son identicos byte a byte (SHA-256 uno a uno)"
    Comprobar (@($obtenido.Keys | Where-Object { -not $esperado.ContainsKey($_) }).Count -eq 0) 'en el destino no sobra ningun fichero'

    # La consola contesta.
    $ana.Proceso.StandardInput.WriteLine('estado')
    $m = Esperar $ana '^EVT JUGADOR id=J2 conectado=si ' 'estado: J2 conectado'
}
catch {
    Fallo "excepcion: $($_.Exception.Message)"
}
finally {
    # --- 9. Los demonios terminan SOLOS: se les pide salir, nunca se les mata ---
    Decir "[9] Despedida"
    foreach ($d in ($demonios | Sort-Object { $_.Nombre } -Descending)) { Despedir $d }   # primero Beto, luego Ana
}

foreach ($d in $demonios) {
    $codigo = if ($d.Proceso.HasExited) { $d.Proceso.ExitCode } else { 'SIGUE VIVO' }
    Comprobar ($d.Proceso.HasExited -and $d.Proceso.ExitCode -eq 0) "$($d.Nombre) (pid $($d.Proceso.Id)) termino solo, codigo $codigo"
    Comprobar ($d.Lineas -contains 'EVT FIN codigo=0') "$($d.Nombre) dijo EVT FIN codigo=0"
}
$ana = $demonios | Where-Object { $_.Nombre -eq 'Ana' }
if ($null -ne $ana) { Comprobar (@($ana.Lineas | Where-Object { $_ -eq 'EVT JUGADOR_PERDIDO jugador=J2 motivo=Adios' }).Count -eq 1) 'Ana vio despedirse a Beto (JUGADOR_PERDIDO motivo=Adios)' }
$vivos = @(Get-Process -Name 'DDCoop.Demonio' -ErrorAction SilentlyContinue)
Comprobar ($vivos.Count -eq 0) "no queda ningun DDCoop.Demonio vivo en la maquina ($($vivos.Count))"
$despues = @(Get-NetTCPConnection -State Listen | Select-Object -ExpandProperty LocalPort -Unique | Sort-Object)
if ($puerto -gt 0) { Comprobar (-not ($despues -contains $puerto)) "el puerto efimero $puerto ya no esta en escucha" }
Comprobar (-not ($despues -contains 34333) -or ($antes -contains 34333)) 'el 34333 no lo ha abierto esta prueba'

# --- 10. La instantanea del laboratorio sigue intacta ---
$instantaneaDespues = Huellas $Instantanea
$tocados = @($instantaneaAntes.Keys | Where-Object { $instantaneaDespues[$_] -ne $instantaneaAntes[$_] }).Count + [Math]::Abs($instantaneaDespues.Count - $instantaneaAntes.Count)
Comprobar ($tocados -eq 0) "la instantanea del laboratorio no ha cambiado ($($instantaneaDespues.Count) ficheros, mismas huellas antes y despues)"

Decir "--- salida de Ana ---"; $ana.Lineas | ForEach-Object { Decir "    $_" }
$beto = $demonios | Where-Object { $_.Nombre -eq 'Beto' }
Decir "--- salida de Beto ---"; if ($null -ne $beto) { $beto.Lineas | ForEach-Object { Decir "    $_" } }
foreach ($d in $demonios) { if ($d.Errores.Count -gt 0) { Decir "--- errores de $($d.Nombre) ---"; $d.Errores | ForEach-Object { Decir "    $_" } } }
Decir "Carpeta de esta pasada (registros de diagnostico en */datos/demonio.log): $pasada"

if ($fallos.Count -eq 0) { Decir "RESULTADO: BIEN - blob $blob identico en los dos demonios y en la carpeta de destino."; exit 0 }
Decir "RESULTADO: FALLO ($($fallos.Count))"; $fallos | ForEach-Object { Decir "  - $_" }; exit 1
