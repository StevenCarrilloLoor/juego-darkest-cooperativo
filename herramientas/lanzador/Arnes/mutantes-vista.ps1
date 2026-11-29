# Mutantes dirigidos de src/DDCoop.Lanzador/VistaDePasos.cs (copias en -Salida; la fuente no se toca). Cada uno tiene que hacer fallar
# PruebasDeLaVentana.cs (28-nov-2026: 12 de 12 muertos). Uso: mutantes-vista.ps1 -Repo <raiz del repo> -Salida <carpeta nueva>. ASCII.
param([string]$Repo, [string]$Salida)
$ErrorActionPreference = 'Stop'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$p = Join-Path $Repo 'herramientas\lanzador\Probador'
$vista = Join-Path $Repo 'src\DDCoop.Lanzador\VistaDePasos.cs'
$original = [IO.File]::ReadAllText($vista, [Text.Encoding]::UTF8)
New-Item -ItemType Directory -Force -Path $Salida | Out-Null
$lista = @(
    @{ N = 'V1 cualquier N abre paso (no exige que suba)'; A = '(actual == null || n > actual.Numero)'; B = 'true' },
    @{ N = 'V2 el ultimo nunca esta en curso'; A = 'if (!terminado) ultima.Estado = EstadoDelPaso.EnCurso;'; B = 'if (false) ultima.Estado = EstadoDelPaso.EnCurso;' },
    @{ N = 'V3 Mal se pinta como hecho'; A = 'else if (tonoFinal == Tono.Mal) ultima.Estado = EstadoDelPaso.Fallo;'; B = '' },
    @{ N = 'V4 una linea vacia borra la ultima'; A = 'if (t.Length > 0) actual.Ultima = t;'; B = 'actual.Ultima = t;' },
    @{ N = 'V5 la cabecera admite sangria'; A = '"^(\\d{1,2})\\. (\\S.*)$"'; B = '"^\\s*(\\d{1,2})\\. (\\S.*)$"' },
    @{ N = 'V6 sin Listo'; A = 'if (cerrarSola) return Aspecto.Listo;'; B = '' },
    @{ N = 'V7 TodosBien sin mirar el total'; A = 'if (filas == null || filas.Count != total) return false;'; B = 'if (filas == null) return false;' },
    @{ N = 'V8 la nota con 2 parrafos'; A = 'parrafos >= 3 && k == parrafos - 1'; B = 'parrafos >= 2 && k == parrafos - 1' },
    @{ N = 'V9 Fallo sin caja roja'; A = 'r.Add(k == 0 ? PapelDelParrafo.Error : PapelDelParrafo.Cuerpo);'; B = 'r.Add(PapelDelParrafo.Cuerpo);' },
    @{ N = 'V10 Listo siempre con el nombre'; A = 'return f.Ultima.Length > 0 ? f.Ultima : f.Nombre;'; B = 'return f.Nombre;' },
    @{ N = 'V11 parrafos vacios cuentan'; A = 'if (t.Trim().Length > 0) r.Add'; B = 'r.Add' },
    @{ N = 'V12 la ultima linea sin quitar los espacios'; A = 'string t = (l ?? "").Trim();'; B = 'string t = (l ?? "");' }
)
$muertos = 0
$k = 0
foreach ($m in $lista) {
    $k++
    if ($original.IndexOf($m.A, [StringComparison]::Ordinal) -lt 0) { Write-Host "[FALLO] $($m.N): no se pudo aplicar"; continue }
    $cs = Join-Path $Salida "VistaDePasos-V$k.cs"
    [IO.File]::WriteAllText($cs, $original.Replace($m.A, $m.B), (New-Object Text.UTF8Encoding($true)))
    $exe = Join-Path $Salida "probador-V$k.exe"
    $a = @('/nologo', '/target:exe', '/codepage:65001', '/utf8output', ('/out:' + $exe), '/r:System.dll', '/r:System.Core.dll', '/r:System.Drawing.dll', '/r:System.IO.Compression.dll', '/r:System.IO.Compression.FileSystem.dll')
    $o = @(& $csc @a (Join-Path $p 'Probador.cs') (Join-Path $p 'PruebasDeLogica.cs') (Join-Path $p 'PruebasDeLaVentana.cs') (Join-Path $p 'LoQueSeVe.cs') (Join-Path $Repo 'src\DDCoop.Lanzador\Logica.cs') $cs 2>&1)
    if ($LASTEXITCODE -ne 0) { Write-Host "[FALLO] $($m.N): no compila"; $o | Select-Object -First 3 | ForEach-Object { Write-Host "   $_" }; continue }
    $s = @(& $exe logica 2>&1 | ForEach-Object { "$_" })
    $caz = @($s | Where-Object { $_ -match '\[FALLO\]' })
    if ($LASTEXITCODE -ne 0 -and $caz.Count -gt 0) { $muertos++; Write-Host "[ok] $($m.N): MUERTO ($($caz.Count); p. ej. $($caz[0].Trim()))" }
    else { Write-Host "[FALLO] $($m.N): SOBREVIVE" }
}
Write-Host "mutantes de VistaDePasos: $muertos de $($lista.Count) muertos; fuente intacta SHA-256 $((Get-FileHash -LiteralPath $vista -Algorithm SHA256).Hash)"
