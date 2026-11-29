# Mutantes dirigidos de src/DDCoop.Lanzador/VistaDePasos.cs (copias en -Salida; la fuente no se toca). Cada uno tiene que hacer fallar
# PruebasDeLaVentana.cs (28-nov-2026: 12 de 12 muertos). Uso: mutantes-vista.ps1 -Repo <raiz del repo> -Salida <carpeta nueva>. ASCII.
# [29-nov-2026] V13 a V21: lo que dice el trabajo de cada paso (leves 5 y 6 del revisor: el icono sale del "# resultado", no del orden).
# Y una segunda familia, W1 a W9, sobre la VENTANA (Ventana.cs, Controles.cs, Lienzo.cs): cada uno tiene que hacer fallar la seccion 8
# del arnes (lo que se pinta de cada paso), corrida con los registros de probar-lanzador: -Log y -LogRoto (si faltan, no se corre y se dice).
# [29-nov-2026, ronda 4] V22-V23 y W10-W11: lo que encontro el revisor en su ronda 3 (leves 2 y 4). W11 rompe VistaDePasos.cs y lo tiene
# que ver el ARNES (no las pruebas de logica): necesita los registros de una e2e de la ronda 4 (sesiones (b), (a2), (d2) y (d3)).
param([string]$Repo, [string]$Salida, [string]$Log = '', [string]$LogRoto = '')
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
    @{ N = 'V12 la ultima linea sin quitar los espacios'; A = 'string t = (l ?? "").Trim();'; B = 'string t = (l ?? "");' },
    # [29-nov-2026] Lo que dice el trabajo de cada paso.
    @{ N = 'V13 pintar el check sin mirar la anotacion (por el orden)'; A = 'if (resultados == null) return filas;'; B = 'return filas;' },
    @{ N = 'V14 no se sabe se pinta como hecho'; A = 'case ResultadoDelPaso.NoSeSabe: return EstadoDelPaso.NoSeSabe;'; B = 'case ResultadoDelPaso.NoSeSabe: return EstadoDelPaso.Hecho;' },
    @{ N = 'V15 simulado se pinta como hecho'; A = 'case ResultadoDelPaso.Simulado: return EstadoDelPaso.Simulado;'; B = 'case ResultadoDelPaso.Simulado: return EstadoDelPaso.Hecho;' },
    @{ N = 'V16 un paso acabado sin resultado se da por hecho'; A = 'else if (k < filas.Count - 1) filas[k].Estado = EstadoDelPaso.NoSeSabe;'; B = '' },
    @{ N = 'V17 los 5 pasos estan bien sin mirar si estan comprobados'; A = 'if (TodosBien(filas, total)) return'; B = 'if (filas.Count == total) return' },
    @{ N = 'V18 la linea de lo que no se sabe se recorta'; A = 'return NoSeSabe(e) ? int.MaxValue : 1;'; B = 'return 1;' },
    @{ N = 'V19 el resumen cuenta lo que no se sabe como comprobado'; A = 'if (f.Estado == EstadoDelPaso.Hecho) hechos++;'; B = 'if (f.Estado == EstadoDelPaso.Hecho || NoSeSabe(f.Estado)) hechos++;' },
    @{ N = 'V20 cualquier clave se lee como fallo'; A = 'if (Clave(r) == m.Groups[2].Value) resultado = r;'; B = 'if (false) resultado = r;' },
    @{ N = 'V21 el resultado del ultimo paso no manda'; A = 'if (resultados.TryGetValue(filas[k].Numero, out r)) filas[k].Estado = EstadoDe(r);'; B = 'if (k < filas.Count - 1 && resultados.TryGetValue(filas[k].Numero, out r)) filas[k].Estado = EstadoDe(r);' },
    # [29-nov-2026, ronda 4] Lo que encontro el revisor en su ronda 3.
    @{ N = 'V22 el Listo no dice cual no se pudo comprobar (leve 2)'; A = 'if (NoSeSabe(filas[k].Estado) && filas[k].Ultima.Length > 0) r.Add(filas[k].Ultima);'; B = 'if (false) r.Add(filas[k].Ultima);' },
    @{ N = 'V23 el ultimo paso sin resultado toma el check del titular (leve 4)'; A = 'if (f.Estado == EstadoDelPaso.Hecho && !(resultados.TryGetValue(f.Numero, out dicho) && dicho == ResultadoDelPaso.Comprobado)) f.Estado = EstadoDelPaso.SinConfirmar;'; B = 'if (false) f.Estado = EstadoDelPaso.SinConfirmar;' },
    @{ N = 'V24 al crecer no mira el borde de abajo (leve 7)'; A = 'else if (arriba + altoNuevo > area.Bottom) arriba = area.Bottom - altoNuevo;'; B = 'else if (false) arriba = area.Bottom - altoNuevo;' },
    @{ N = 'V25 mas alta que el area: el pie fuera (leve 7)'; A = 'if (altoNuevo > area.Height) arriba = area.Bottom - altoNuevo;'; B = 'if (false) arriba = area.Bottom - altoNuevo;' }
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

# ---- [29-nov-2026] Mutantes de la VENTANA: el arnes (seccion 8, "solo-resultados") tiene que verlos -------------------------------
$fuentes = Join-Path $Repo 'src\DDCoop.Lanzador'
$ventana = @(
    @{ N = 'W1 la ventana no pasa los resultados del trabajo (el check por el orden)'; F = 'Ventana.cs'; A = 'VistaDePasos.Filas(_lineas, _resultados, _terminado, _tono)'; B = 'VistaDePasos.Filas(_lineas, _terminado, _tono)' },
    @{ N = 'W2 la ventana no guarda el resultado que le dice el trabajo'; F = 'Ventana.cs'; A = '_resultados[paso] = resultado;'; B = '' },
    @{ N = 'W3 la tarjeta pinta el icono de hecho sin mirar el estado'; F = 'Controles.cs'; A = 'Dibujo.IconoDePaso(g, new RectangleF(rh, y + _l.Px(1), icono, icono), f.Estado, _p);'; B = 'Dibujo.IconoDePaso(g, new RectangleF(rh, y + _l.Px(1), icono, icono), EstadoDelPaso.Hecho, _p);' },
    @{ N = 'W4 la tarjeta recorta la linea de lo que no se sabe'; F = 'Controles.cs'; A = 'VistaDePasos.LineasVisibles(f.Estado)'; B = '1' },
    @{ N = 'W5 el icono de no se sabe es el de hecho'; F = 'Lienzo.cs'; A = 'float k = r.Width / 20f;'; B = 'float k = r.Width / 20f; if (estado == EstadoDelPaso.NoSeSabe || estado == EstadoDelPaso.SinConfirmar) estado = EstadoDelPaso.Hecho;' },
    @{ N = 'W6 el icono de simulado es el de en curso'; F = 'Lienzo.cs'; A = 'float k = r.Width / 20f;'; B = 'float k = r.Width / 20f; if (estado == EstadoDelPaso.Simulado) estado = EstadoDelPaso.EnCurso;' },
    @{ N = 'W7 el resumen del Listo sale del orden'; F = 'Ventana.cs'; A = '_resumenListo.Text = listo ? VistaDePasos.Resumen(filas, Trabajo.Pasos) : "";'; B = '_resumenListo.Text = listo ? VistaDePasos.Resumen(VistaDePasos.Filas(_lineas, _terminado, _tono), Trabajo.Pasos) : "";' },
    @{ N = 'W8 la marca del resumen siempre es la de hecho'; F = 'Ventana.cs'; A = '_resumenListo.EstadoDeLaMarca = VistaDePasos.MarcaDelResumen(filas, Trabajo.Pasos);'; B = '_resumenListo.EstadoDeLaMarca = EstadoDelPaso.Hecho;' },
    @{ N = 'W9 el nombre accesible no dice el estado del icono'; F = 'Controles.cs'; A = '.Append(VistaDePasos.Llano(f.Estado))'; B = '.Append(VistaDePasos.Llano(EstadoDelPaso.Hecho))' },
    # [29-nov-2026, ronda 4]
    @{ N = 'W10 el Listo no ensena cual no se pudo comprobar (leve 2)'; F = 'Ventana.cs'; A = '_porQueListo[k].Visible = _porQueListo[k].Text.Length > 0;'; B = '_porQueListo[k].Visible = false;' },
    @{ N = 'W11 el ultimo paso sin resultado toma el check del titular (leve 4)'; F = 'VistaDePasos.cs'; A = 'if (f.Estado == EstadoDelPaso.Hecho && !(resultados.TryGetValue(f.Numero, out dicho) && dicho == ResultadoDelPaso.Comprobado)) f.Estado = EstadoDelPaso.SinConfirmar;'; B = 'if (false) f.Estado = EstadoDelPaso.SinConfirmar;' }
)
if ($Log -eq '' -or $LogRoto -eq '' -or -not (Test-Path -LiteralPath $Log) -or -not (Test-Path -LiteralPath $LogRoto)) {
    Write-Host "mutantes de la ventana: NO se corrieron (faltan -Log y -LogRoto, los registros de probar-lanzador)"
    exit 0
}
$arnes = Join-Path $Repo 'herramientas\lanzador\Arnes'
$logo = Join-Path $Repo 'recursos\logo.ico'
$muertosW = 0
$k = 0
foreach ($m in $ventana) {
    $k++
    $fuente = Join-Path $fuentes $m.F
    $texto = [IO.File]::ReadAllText($fuente, [Text.Encoding]::UTF8)
    if ($texto.IndexOf($m.A, [StringComparison]::Ordinal) -lt 0) { Write-Host "[FALLO] $($m.N): no se pudo aplicar"; continue }
    $dir = Join-Path $Salida "W$k"
    New-Item -ItemType Directory -Force -Path $dir | Out-Null
    $cs = Join-Path $dir $m.F
    [IO.File]::WriteAllText($cs, $texto.Replace($m.A, $m.B), (New-Object Text.UTF8Encoding($true)))
    $todas = @(Get-ChildItem -LiteralPath $fuentes -Filter '*.cs' | Where-Object { $_.Name -ne $m.F } | ForEach-Object { $_.FullName }) + @($cs, (Join-Path $arnes 'Arnes.cs'), (Join-Path $p 'LoQueSeVe.cs'))
    $exe = Join-Path $dir 'arnes.exe'
    $a = @('/nologo', '/target:exe', '/platform:anycpu', '/codepage:65001', '/utf8output', '/main:DDCoop.Lanzador.Arnes.Principal', ('/out:' + $exe),
        '/r:System.dll', '/r:System.Core.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll', '/r:System.IO.Compression.dll', '/r:System.IO.Compression.FileSystem.dll',
        ('/win32icon:' + $logo), ('/resource:' + $logo + ',DDCoop.Lanzador.logo.ico'))
    $o = @(& $csc @a @todas 2>&1)
    if ($LASTEXITCODE -ne 0) { Write-Host "[FALLO] $($m.N): no compila"; $o | Select-Object -First 3 | ForEach-Object { Write-Host "   $_" }; continue }
    $s = @(& $exe $Log $LogRoto (Join-Path $dir 'sin-lienzo') (Join-Path $dir 'salida') 'solo-resultados' 2>&1 | ForEach-Object { "$_" })
    $caz = @($s | Where-Object { $_ -match '\[FALLO\]' })
    if ($LASTEXITCODE -ne 0 -and $caz.Count -gt 0) { $muertosW++; Write-Host "[ok] $($m.N): MUERTO ($($caz.Count); p. ej. $($caz[0].Trim()))" }
    else { Write-Host "[FALLO] $($m.N): SOBREVIVE" }
}
Write-Host "mutantes de la ventana: $muertosW de $($ventana.Count) muertos (las fuentes no se tocan: son copias en $Salida)"
