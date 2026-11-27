<#
probar-vigia-puerto.ps1 - PRUEBA del vigia de puertos (vigia-puerto.ps1) sin juego y sin tocar el 34333.

Abre un TcpListener en 127.0.0.1 con puerto 0 (efimero; regla de red del proyecto), arranca el vigia sobre ESE puerto en un
proceso aparte sin ventana, deja el puerto en escucha ~6 s, lo cierra, espera ~6 s y crea el fichero de parar: el vigia
termina solo. Comprueba: vio la escucha (con el pid de esta prueba), vio el puerto libre despues, termino por "parar", y el
resumen distingue "ajenas" segun -PidsDeAntes. Sale con 0 si todo bien.
Uso: powershell -NoProfile -ExecutionPolicy Bypass -File herramientas\comun\probar-vigia-puerto.ps1 [-Carpeta <donde dejar las muestras>]
Este fichero va en ASCII a proposito (PowerShell 5.1).
#>
param([string]$Carpeta = '')
$ErrorActionPreference = 'Stop'
$aqui = Split-Path -Parent $MyInvocation.MyCommand.Path
$vigia = Join-Path $aqui 'vigia-puerto.ps1'
if ($Carpeta -eq '') { $Carpeta = Join-Path ([IO.Path]::GetTempPath()) ('ddcoop-vigia-' + (Get-Date -Format 'yyyyMMdd-HHmmss')) }
New-Item -ItemType Directory -Force -Path $Carpeta | Out-Null
$muestras = Join-Path $Carpeta 'muestras.txt'
$parar = Join-Path $Carpeta 'parar'
$fallos = 0
function Ok([string]$t) { Write-Host "  [ok] $t" }
function Mal([string]$t) { Write-Host "  [FALLO] $t"; $script:fallos++ }

$oyente = New-Object System.Net.Sockets.TcpListener([System.Net.IPAddress]::Loopback, 0)
$oyente.Start()
$puerto = ([System.Net.IPEndPoint]$oyente.LocalEndpoint).Port
Write-Host "=== probar-vigia-puerto: 127.0.0.1:$puerto (efimero) en escucha por esta prueba (pid $PID); muestras en $muestras ==="
$p = Start-Process -FilePath 'powershell.exe' -WindowStyle Hidden -PassThru -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$vigia`"", '-Puerto', $puerto, '-Salida', "`"$muestras`"", '-Parar', "`"$parar`"", '-CadaSegundos', '1', '-MaxMinutos', '3')
Start-Sleep -Seconds 6
$oyente.Stop()
Write-Host "  (puerto cerrado por la prueba)"
Start-Sleep -Seconds 6
[IO.File]::WriteAllText($parar, 'parar')
$acabo = $p.WaitForExit(30000)
if ($acabo) { Ok "el vigia termino solo al ver el fichero de parar (codigo $($p.ExitCode))" } else { Mal "el vigia (pid $($p.Id)) no termino en 30 s: se deja, acaba solo por su plazo de 3 min" }

$r = (& powershell -NoProfile -ExecutionPolicy Bypass -File $vigia -Resumir $muestras) | ConvertFrom-Json
Write-Host "  resumen: muestras=$($r.muestras) enEscucha=$($r.enEscucha) ajenas=$($r.ajenas) huecoMaximo=$($r.huecoMaximo) s fin=$($r.fin) quienes=$($r.quienes)"
if ($r.huecoMaximo -gt 0 -and $r.huecoMaximo -le 2.5) { Ok "con -CadaSegundos 1, el hueco mayor entre muestras es $($r.huecoMaximo) s" } else { Mal "hueco mayor entre muestras: $($r.huecoMaximo) s" }
$lineas = @(Get-Content -LiteralPath $muestras -Encoding UTF8 | Where-Object { $_ -match '^\d{4}-' })
$primeraEscucha = [array]::FindIndex([string[]]$lineas, [Predicate[string]] { param($l) $l -match ' ESCUCHA ' })
$libreDespues = @($lineas | Select-Object -Skip ([math]::Max($primeraEscucha, 0)) | Where-Object { $_ -match ' libre$' }).Count
if ($r.enEscucha -ge 2 -and $r.quienes -match "pid $PID\)") { Ok "vio la escucha del puerto con el pid de esta prueba ($($r.enEscucha) muestras)" } else { Mal "no vio la escucha con el pid $PID" }
if ($primeraEscucha -ge 0 -and $libreDespues -ge 2) { Ok "despues de cerrarlo lo vio libre ($libreDespues muestras)" } else { Mal "no lo vio libre despues de cerrarlo" }
if ($r.fin -eq 'parar') { Ok "acabo por el fichero de parar" } else { Mal "acabo por '$($r.fin)'" }
if ($r.ajenas -eq $r.enEscucha) { Ok "sin -PidsDeAntes, toda escucha cuenta como ajena ($($r.ajenas))" } else { Mal "ajenas=$($r.ajenas)" }
$r2 = (& powershell -NoProfile -ExecutionPolicy Bypass -File $vigia -Resumir $muestras -PidsDeAntes "$PID") | ConvertFrom-Json
if ($r2.ajenas -eq 0) { Ok "con -PidsDeAntes $PID (ya escuchaba antes), 0 ajenas" } else { Mal "con -PidsDeAntes, ajenas=$($r2.ajenas)" }
if ($fallos -eq 0) { Write-Host "RESULTADO: BIEN"; exit 0 }
Write-Host "RESULTADO: MAL ($fallos)"; exit 1
