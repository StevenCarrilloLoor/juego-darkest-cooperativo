#!/usr/bin/env bash
# esperar_ventana.sh - [H4c, 2026-10-16] Espera una VENTANA para una prueba de DOS juegos: que `lab.py memoria` no tenga
# vivas ni A ni B (las gemelas de otro agente: con ellas, P y Q serian cuatro instancias y la guarda del conductor no
# deja la segunda) ni P ni Q (otra prueba mia en marcha). Mira cada 30 s, hasta 3 h. Luego lanza, UNA DETRAS DE OTRA,
# las ordenes que se le den separadas por `;;` (cada una: guion .ps1 y sus argumentos), con el cwd en Cooperativo DD1.
# No lanza ni cierra nada del laboratorio por su cuenta.
# Uso: bash esperar_ventana.sh <log> herramientas/e2e_h4/e2e_h4b.ps1 -Pasadas 3 -SinCompilar ";;" herramientas/e2e_h4/e2e_h4.ps1 -Pasadas 1 -SinCompilar
LOG="$1"; shift
AQUI="$(cd "$(dirname "$0")" && pwd)"
PROYECTO="$(cd "$AQUI/../../.." && pwd)"
LAB="$(dirname "$PROYECTO")/Darkest Laboratorio/lab.py"
inicio=$(date +%s)
while true; do
  m=$(python "$LAB" memoria 2>/dev/null)
  # Una TANDA de gemelas del otro agente (`guiones\gemelas_tanda.ps1`) relanza A y B segundos despues de cerrarlas: con
  # ella en marcha no hay ventana aunque en este instante no esten vivas (MEDIDO 2026-10-16 11:23).
  tanda=$(powershell -NoProfile -Command '@(Get-CimInstance Win32_Process | Where-Object { $_.Name -eq "powershell.exe" -and $_.CommandLine -match "-File guiones.gemelas_tanda" -and $_.CommandLine -notmatch "CimInstance" }).Count' 2>/dev/null | tr -d '\r')
  if ! echo "$m" | grep -qE '"(A|B|P|Q)"' && [ "${tanda:-0}" = "0" ]; then
    echo "$(date '+%H:%M:%S') ventana libre: $m" >> "$LOG"
    break
  fi
  if [ $(( $(date +%s) - inicio )) -gt 10800 ]; then echo "$(date '+%H:%M:%S') NO HUBO VENTANA en 3 h: $m" >> "$LOG"; exit 2; fi
  sleep 30
done
cd "$PROYECTO"
orden=()
for a in "$@" ";;"; do
  if [ "$a" = ";;" ]; then
    if [ ${#orden[@]} -gt 0 ]; then
      echo "$(date '+%H:%M:%S') lanzo: ${orden[*]}" >> "$LOG"
      powershell -NoProfile -ExecutionPolicy Bypass -File "${orden[@]}" >> "$LOG" 2>&1
      echo "$(date '+%H:%M:%S') terminado codigo $?: ${orden[0]}" >> "$LOG"
    fi
    orden=()
  else
    orden+=("$a")
  fi
done
