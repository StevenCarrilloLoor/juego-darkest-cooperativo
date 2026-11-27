<#
vigia-puerto.ps1 - VIGIA de un puerto TCP durante una prueba (D6, arreglos del paquete 20-oct-2026).

Por que: e2e_paquete y e2e_h5b decian "nadie abrio el 34333 durante la prueba" mirando UNA sola foto al final; un demonio
que lo abriera y lo cerrara a mitad de prueba no se veia. Este vigia toma una MUESTRA cada -CadaSegundos (por defecto 2 s)
de quien escucha en ese puerto, desde que arranca hasta que aparece el fichero -Parar (lo crea el guion al acabar) o pasan
-MaxMinutos. Termina SOLO (bucle con fin): nadie tiene que cerrarlo a la fuerza. Solo MIRA (Get-NetTCPConnection): no abre,
no cierra ni toca nada de la red ni del cortafuegos. Lo que abra y cierre el puerto entre dos muestras puede no verse: el resumen da ese hueco (huecoMaximo).

Dos modos:
  Vigilar:  powershell -NoProfile -ExecutionPolicy Bypass -File vigia-puerto.ps1 -Puerto 34333 -Salida <muestras.txt> -Parar <fichero> [-CadaSegundos 2] [-MaxMinutos 240]
            Cada linea de -Salida: "<hora ISO> libre" o "<hora ISO> ESCUCHA pid=<n> proceso=<nombre> en=<ip>". Al empezar,
            "# inicio puerto=<n> cada=<s> max=<m>"; al acabar, "# fin motivo=parar|plazo muestras=<n>".
  Resumir:  ... vigia-puerto.ps1 -Resumir <muestras.txt> [-PidsDeAntes 123,456]
            Una linea JSON: {"muestras":N,"enEscucha":M,"ajenas":K,"primera":"...","ultima":"...","huecoMaximo":S,"fin":"parar|plazo|","quienes":"..."}.
            "ajenas" = muestras en escucha por un proceso que NO estaba ya escuchando antes de la prueba (-PidsDeAntes).
Este fichero va en ASCII a proposito (PowerShell 5.1 lee mal los acentos sin marca BOM).
#>
param(
    [int]$Puerto = 34333,
    [string]$Salida = '',
    [string]$Parar = '',
    [int]$CadaSegundos = 2,
    [int]$MaxMinutos = 240,
    [string]$Resumir = '',
    [string]$PidsDeAntes = ''
)
$ErrorActionPreference = 'Stop'

if ($Resumir -ne '') {
    $antes = @($PidsDeAntes -split ',' | Where-Object { $_.Trim() -ne '' } | ForEach-Object { [int]$_.Trim() })
    $lineas = @()
    if (Test-Path -LiteralPath $Resumir) { $lineas = @(Get-Content -LiteralPath $Resumir -Encoding UTF8) }
    $muestras = @($lineas | Where-Object { $_ -match '^\d{4}-\d\d-\d\dT\S+ (libre|ESCUCHA)' })
    $escucha = @($muestras | Where-Object { $_ -match ' ESCUCHA ' })
    $ajenas = @($escucha | Where-Object { $_ -match 'pid=(\d+)' -and ($antes -notcontains [int]$Matches[1]) })
    $quienes = @($escucha | ForEach-Object { if ($_ -match 'pid=(\d+) proceso=(\S+)') { "$($Matches[2]) (pid $($Matches[1]))" } } | Sort-Object -Unique)
    $fin = ''
    $lineaFin = @($lineas | Where-Object { $_ -match '^# fin motivo=(\S+)' } | Select-Object -Last 1)
    if ($lineaFin.Count -gt 0 -and $lineaFin[0] -match 'motivo=(\S+)') { $fin = $Matches[1] }
    $primera = ''; $ultima = ''; $hueco = 0.0
    if ($muestras.Count -gt 0) { $primera = ($muestras[0] -split ' ')[0]; $ultima = ($muestras[-1] -split ' ')[0] }
    # El hueco mayor (s) entre una muestra LIBRE y la siguiente: lo que abra y cierre el puerto en menos que eso entre dos
    # muestras puede no verse. (Tras una muestra en escucha el hueco no importa: ya se ha visto.)
    $hora = { param($l) [datetime]::ParseExact(($l -split ' ')[0], 'yyyy-MM-ddTHH:mm:ss.fff', [Globalization.CultureInfo]::InvariantCulture) }
    for ($i = 1; $i -lt $muestras.Count; $i++) {
        if ($muestras[$i - 1] -notmatch ' libre$') { continue }
        $h = ((& $hora $muestras[$i]) - (& $hora $muestras[$i - 1])).TotalSeconds
        if ($h -gt $hueco) { $hueco = $h }
    }
    $r = [ordered]@{ muestras = $muestras.Count; enEscucha = $escucha.Count; ajenas = $ajenas.Count; primera = $primera; ultima = $ultima; huecoMaximo = [math]::Round($hueco, 1); fin = $fin; quienes = ($quienes -join ', ') }
    Write-Output ($r | ConvertTo-Json -Compress)
    exit 0
}

if ($Salida -eq '' -or $Parar -eq '') { Write-Output 'uso: -Puerto <n> -Salida <fichero> -Parar <fichero>  |  -Resumir <fichero>'; exit 2 }
$enc = New-Object System.Text.UTF8Encoding($false)
function Anotar([string]$t) { [System.IO.File]::AppendAllText($Salida, $t + "`r`n", $enc) }
Anotar "# inicio puerto=$Puerto cada=$CadaSegundos max=$MaxMinutos"
$reloj = [System.Diagnostics.Stopwatch]::StartNew()
$motivo = 'plazo'
$n = 0
while ($reloj.Elapsed.TotalMinutes -lt $MaxMinutos) {
    $n++
    $hora = (Get-Date).ToString('yyyy-MM-ddTHH:mm:ss.fff')
    # GetActiveTcpListeners tarda milisegundos (Get-NetTCPConnection, 1,5-2,5 s: MEDIDO 20-oct-2026); el pid, solo si hay alguien.
    $hay = @([System.Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveTcpListeners() | Where-Object { $_.Port -eq $Puerto })
    $quien = @()
    if ($hay.Count -gt 0) { $quien = @(Get-NetTCPConnection -LocalPort $Puerto -State Listen -ErrorAction SilentlyContinue) }
    if ($hay.Count -gt 0 -and $quien.Count -eq 0) { Anotar "$hora ESCUCHA pid=0 proceso=? en=$($hay[0].Address)" }
    elseif ($quien.Count -eq 0) { Anotar "$hora libre" }
    else {
        foreach ($c in $quien) {
            $nombre = '?'
            try { $nombre = (Get-Process -Id $c.OwningProcess -ErrorAction Stop).ProcessName } catch { }
            Anotar "$hora ESCUCHA pid=$($c.OwningProcess) proceso=$nombre en=$($c.LocalAddress)"
        }
    }
    if (Test-Path -LiteralPath $Parar) { $motivo = 'parar'; break }
    Start-Sleep -Seconds $CadaSegundos
}
Anotar "# fin motivo=$motivo muestras=$n"
exit 0
