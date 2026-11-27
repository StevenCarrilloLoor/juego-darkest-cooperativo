<#
vigia-34333.ps1 - funciones para que una prueba e2e compruebe de VERDAD que nadie abrio el TCP 34333 mientras corria (D6,
arreglos del paquete 20-oct-2026). Se carga con punto:  . (Join-Path $proyecto 'herramientas\comun\vigia-34333.ps1')

  $v = Iniciar-VigiaDel34333 -Carpeta <ejecuciones> -MaxMinutos <m>   # antes de la primera pasada
  ... pasadas ...
  $r = Parar-VigiaDel34333 $v                                          # despues de la ultima
  Decir "  $($r.Frase)";  BIEN solo si $r.Bien

El vigia (vigia-puerto.ps1) es otro proceso SIN VENTANA que mira cada 2 s quien escucha en el 34333 y termina SOLO al ver el
fichero de parar (lo crea Parar-VigiaDel34333) o al pasar -MaxMinutos; nunca se cierra a la fuerza. Ademas se mira una vez
al acabar. Quien ya escuchaba ANTES de empezar (otro programa del dueno) no cuenta. La frase dice cuantas muestras, de que
hora a que hora y el hueco mayor entre una muestra libre y la siguiente: lo que abriera y cerrara el puerto dentro de ese
hueco no se veria (asi la frase no dice mas de lo que se comprobo).
Este fichero va en ASCII a proposito (PowerShell 5.1).
#>

# Al cargarlo con punto, $PSScriptRoot es la carpeta de ESTE fichero (comun\).
$script:VigiaPuertoPs1 = Join-Path $PSScriptRoot 'vigia-puerto.ps1'

function Iniciar-VigiaDel34333([string]$Carpeta, [int]$MaxMinutos = 240) {
    $vigia = $script:VigiaPuertoPs1
    New-Item -ItemType Directory -Force -Path $Carpeta | Out-Null
    $muestras = Join-Path $Carpeta ((Get-Date -Format 'yyyyMMdd-HHmmss') + '-vigia-34333.txt')
    $parar = "$muestras.parar"
    $antes = @(Get-NetTCPConnection -LocalPort 34333 -State Listen -ErrorAction SilentlyContinue | ForEach-Object { [int]$_.OwningProcess } | Sort-Object -Unique)
    $p = Start-Process -FilePath 'powershell.exe' -WindowStyle Hidden -PassThru -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$vigia`"",
        '-Puerto', '34333', '-Salida', "`"$muestras`"", '-Parar', "`"$parar`"", '-CadaSegundos', '2', '-MaxMinutos', "$MaxMinutos")
    # Que la vigilancia empiece ANTES que la primera pasada: se espera a su primera muestra (arrancar PowerShell tarda ~4 s).
    $reloj = [System.Diagnostics.Stopwatch]::StartNew()
    while ($reloj.Elapsed.TotalSeconds -lt 30 -and -not ((Test-Path -LiteralPath $muestras) -and @(Get-Content -LiteralPath $muestras | Where-Object { $_ -match '^\d{4}-' }).Count -gt 0)) { Start-Sleep -Milliseconds 250 }
    return [pscustomobject]@{ Proceso = $p; Muestras = $muestras; Parar = $parar; PidsAntes = $antes; Vigia = $vigia }
}

function Parar-VigiaDel34333($v) {
    [IO.File]::WriteAllText($v.Parar, 'parar')
    $acabo = $v.Proceso.WaitForExit(30000)
    # PowerShell 5.1 se come un argumento vacio al llamar a otro programa: -PidsDeAntes solo si los hay.
    $extra = @(); if ($v.PidsAntes.Count -gt 0) { $extra = @('-PidsDeAntes', ($v.PidsAntes -join ',')) }
    $r = (& powershell -NoProfile -ExecutionPolicy Bypass -File $v.Vigia -Resumir $v.Muestras @extra) | ConvertFrom-Json
    $alFinal = @(Get-NetTCPConnection -LocalPort 34333 -State Listen -ErrorAction SilentlyContinue | Where-Object { $v.PidsAntes -notcontains [int]$_.OwningProcess } | ForEach-Object { [int]$_.OwningProcess })
    $previos = if ($v.PidsAntes.Count -gt 0) { " (ya lo tenia en escucha antes de empezar: pid $($v.PidsAntes -join ', '); ese no cuenta)" } else { '' }
    $desde = if ($r.primera.Length -ge 19) { $r.primera.Substring(11, 8) } else { '?' }
    $hasta = if ($r.ultima.Length -ge 19) { $r.ultima.Substring(11, 8) } else { '?' }
    $abrio = ($r.ajenas -gt 0) -or ($alFinal.Count -gt 0)
    $vigilado = ($r.muestras -gt 0) -and ($r.fin -eq 'parar')
    if (-not $vigilado) {
        $frase = "el 34333 NO SE HA PODIDO VIGILAR durante la prueba ($($r.muestras) muestras, fin '$($r.fin)'$(if (-not $acabo) { "; el vigia pid $($v.Proceso.Id) sigue: acaba solo por su plazo" })): $($v.Muestras)"
    } elseif ($abrio) {
        $frase = "el 34333 LO HA ABIERTO ALGUIEN durante la prueba: $($r.quienes)$(if ($alFinal.Count -gt 0) { "; al acabar sigue en escucha (pid $($alFinal -join ', '))" }) ($($r.ajenas) de $($r.muestras) muestras)$previos"
    } else {
        $frase = "el 34333 no lo ha abierto nadie durante la prueba: $($r.muestras) muestras de $desde a $hasta (como mucho $($r.huecoMaximo) s entre una muestra libre y la siguiente) y una mas al acabar$previos"
    }
    return [pscustomobject]@{ Bien = ($vigilado -and -not $abrio); Abrio = $abrio; Vigilado = $vigilado; Frase = $frase; Resumen = $r }
}
