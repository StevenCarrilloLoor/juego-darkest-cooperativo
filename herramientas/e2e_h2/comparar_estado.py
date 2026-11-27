# -*- coding: utf-8 -*-
"""comparar_estado.py - compara lo que `estado_partida.py` del laboratorio dice de DOS perfiles (e2e_h2, punto a).

    python comparar_estado.py <carpeta del laboratorio> <perfil A> <perfil B> <carpeta de salida> [nombreA nombreB]

Ejecuta `python estado_partida.py <perfil>` (la herramienta del laboratorio, tal cual; solo LEE) sobre cada perfil,
guarda las dos salidas en la carpeta de salida y compara seccion a seccion. Imprime una linea por seccion
(`SECCION feudo IGUAL`), las diferencias que haya y un resumen (`RESUMEN zona=... casilla=... oro=...`). Sale con 0
si feudo, plantel, incursion y mapa coinciden; 1 si no; 2 si no pudo leer.

NO CUENTAN para el veredicto (pero se IMPRIMEN, linea `NO CUENTA ...`), porque son de cada maquina o de cada carga:
  - la ruta del perfil, la hora de lectura y las fechas y tamanos de los ficheros;
  - los dos relojes de `persist.game.json` (`feudo/segundos_jugados`, `feudo/guardado_en`);
  - `incursion/contadores` (estadisticas `stat_database`: ROOM_VISITED, MONSTER_ENCOUNTERED...): el juego las sube
    CADA VEZ QUE CARGA la partida [MEDIDO con e2e_h2: +1 en quien acaba de cargar];
  - `plantel[i]/rango_combate` cuando en uno de los dos vale null: el que acaba de cargar a mitad de un combate no
    lo ha escrito aun en su partida (lo escribe en su siguiente guardado de turno); los rangos de verdad se
    comparan por los registros de los dos juegos (orden `actores` del demonio).
"""
import json
import os
import subprocess
import sys

VOLATIL_FEUDO = ("segundos_jugados", "guardado_en")
OBLIGATORIAS = ("feudo", "plantel", "incursion", "mapa")


def leer(lab, perfil, destino):
    r = subprocess.run([sys.executable, os.path.join(lab, "estado_partida.py"), perfil], capture_output=True, text=True,
                       encoding="utf-8", cwd=lab, env=dict(os.environ, PYTHONDONTWRITEBYTECODE="1"))
    if r.returncode != 0 or not r.stdout.strip():
        print("ERROR estado_partida.py no pudo leer %s: %s" % (perfil, (r.stderr or r.stdout).strip()[:400]))
        sys.exit(2)
    with open(destino, "w", encoding="utf-8") as f:
        f.write(r.stdout)
    return json.loads(r.stdout)


def diferencias(a, b, ruta, salida, tope=12):
    if len(salida) >= tope:
        return
    if isinstance(a, dict) and isinstance(b, dict):
        for k in sorted(set(a) | set(b)):
            if k not in a or k not in b:
                salida.append("%s/%s: solo en %s" % (ruta, k, "A" if k in a else "B"))
            else:
                diferencias(a[k], b[k], ruta + "/" + k, salida, tope)
    elif isinstance(a, list) and isinstance(b, list):
        if len(a) != len(b):
            salida.append("%s: %d elementos en A y %d en B" % (ruta, len(a), len(b)))
        for i, (x, y) in enumerate(zip(a, b)):
            diferencias(x, y, "%s[%d]" % (ruta, i), salida, tope)
    elif a != b:
        salida.append("%s: A=%r B=%r" % (ruta, a, b))


def limpiar(r):
    r = dict(r)
    for k in ("perfil", "leido_en"):
        r.pop(k, None)
    r["ficheros"] = {n: {k: v for k, v in f.items() if k not in ("modificado", "bytes")} for n, f in r.get("ficheros", {}).items()}
    if isinstance(r.get("feudo"), dict):
        r["feudo"] = {k: v for k, v in r["feudo"].items() if k not in VOLATIL_FEUDO}
    if isinstance(r.get("incursion"), dict):
        r["incursion"] = {k: v for k, v in r["incursion"].items() if k != "contadores"}
    return r


def igualar_rangos(a, b, na, nb):
    """`rango_combate` sin escribir (null) en uno de los dos: no cuenta; devuelve lo que habia para imprimirlo."""
    visto = []
    pa, pb = a.get("plantel") or [], b.get("plantel") or []
    if len(pa) != len(pb):
        return visto
    for x, y in zip(pa, pb):
        ra, rb = x.get("rango_combate"), y.get("rango_combate")
        if ra != rb and (ra is None or rb is None):
            visto.append("%s: %s=%s %s=%s" % (x.get("nombre"), na, ra, nb, rb))
            x["rango_combate"] = y["rango_combate"] = None
    return visto


def main():
    if len(sys.argv) < 5:
        print(__doc__)
        sys.exit(2)
    lab, pa, pb, salida = sys.argv[1:5]
    na, nb = (sys.argv[5:7] + ["A", "B"])[:2] if len(sys.argv) >= 7 else ("A", "B")
    os.makedirs(salida, exist_ok=True)
    a = leer(lab, pa, os.path.join(salida, "estado-%s.json" % na))
    b = leer(lab, pb, os.path.join(salida, "estado-%s.json" % nb))
    relojes = {n: {k: r.get("feudo", {}).get(k) for k in VOLATIL_FEUDO} for n, r in ((na, a), (nb, b))}
    contadores = {n: (r.get("incursion") or {}).get("contadores") for n, r in ((na, a), (nb, b))}
    a, b = limpiar(a), limpiar(b)
    rangos = igualar_rangos(a, b, na, nb)
    mal = 0
    for seccion in sorted(set(a) | set(b)):
        igual = a.get(seccion) == b.get(seccion)
        print("SECCION %s %s" % (seccion, "IGUAL" if igual else "DISTINTA"))
        if not igual:
            lista = []
            diferencias(a.get(seccion), b.get(seccion), seccion, lista)
            for d in lista:
                print("  DIFERENCIA %s" % d)
            if seccion in OBLIGATORIAS:
                mal += 1
    inc = a.get("incursion") or {}
    combate = inc.get("combate") or {}
    print("RESUMEN zona=%s casilla=%s oro=%s heroes=%d inventario=%d salas=%d en_combate=%s ronda=%s monstruos=%s semilla_battle=%s" % (
        inc.get("zona"), inc.get("casilla"), (a.get("feudo") or {}).get("oro"), len(a.get("plantel") or []),
        len(inc.get("inventario") or []), len((a.get("mapa") or {}).get("salas") or []), inc.get("en_combate"),
        combate.get("ronda"), len(combate.get("monstruos") or []) if combate else 0,
        combate.get("semilla") if combate else None))
    print("NO CUENTA relojes de cada maquina: %s" % json.dumps(relojes, ensure_ascii=False))
    print("NO CUENTA contadores de estadisticas (suben con cada carga): %s%s" % (
        json.dumps(contadores, ensure_ascii=False), "" if contadores[na] == contadores[nb] else "  <- DISTINTOS"))
    if rangos:
        print("NO CUENTA rango_combate sin escribir aun en una de las dos partidas: %s" % "; ".join(rangos))
    print("VEREDICTO %s" % ("IGUALES" if mal == 0 else "DISTINTAS"))
    sys.exit(0 if mal == 0 else 1)


if __name__ == "__main__":
    main()
