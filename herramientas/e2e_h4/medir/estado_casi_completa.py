"""estado_casi_completa.py - [H4c, 2026-10-16] Llevar la instancia P a la mision CORTA de Ruinas (instantanea
`ruinas-entrada`) a falta de UNA sala para completarla, con los modulos del laboratorio SIN tocarlos (`mazmorra.paso_a`,
politica sensata, velocidad 4 escrita en memoria), y dejar el grupo en una sala VISITADA contigua a una SIN visitar.
Luego `estado_media.py guardar ruinas-casi-completa` guarda la partida para el plan «fin» de e2e_h4b (la lider entra en
la ultima sala, sale la ventana de mision completada y da FIN).

  python estado_casi_completa.py [--tercera]      (--tercera: si A y B estan vivas; la guarda de lab.py lo exige)
Deja P VIVA en esa sala (cerrarla con `estado_media.py cerrar`).
"""
import json
import os
import sys

AQUI = os.path.dirname(os.path.abspath(__file__))
PROYECTO = os.path.abspath(os.path.join(AQUI, "..", "..", ".."))
LAB = os.path.join(os.path.dirname(PROYECTO), "Darkest Laboratorio")
sys.path.insert(0, LAB)

import combate  # noqa: E402
import mazmorra  # noqa: E402


def sacar(o):
    print(json.dumps(o, ensure_ascii=False, default=str), flush=True)


def main(opciones):
    p, s = combate.campana("ruinas-entrada", opciones=tuple(opciones), nombre="P")
    m = mazmorra.Mazmorra(p.i, politica=dict(mazmorra.POLITICA_SENSATA, velocidad=4.0))
    m.velocidad(4.0)
    m.orden_deseado = m.orden_actual()
    sacar({"dentro_s": round(s, 1), "objetivo": m.objetivo()})
    for _ in range(20):
        o = m.objetivo()
        if (o["salas_exploradas"] or 0) >= (o["salas_objetivo"] or 99) - 1:
            break
        mapa, aqui = m.mapa(), m.donde()["zona"]
        destino = m.siguiente_sala(mapa, aqui)
        if destino is None:
            break
        siguiente = mapa.camino(aqui, destino)[1]
        r = m.paso_a(siguiente)
        sacar({"paso": siguiente, "ok": r["ok"], "motivo": r.get("motivo"), "objetivo": m.objetivo()})
        if not r["ok"] or r.get("fin_de_incursion"):
            raise SystemExit("no pude seguir")
    m.velocidad(1.0)
    mapa, aqui = m.mapa(), m.donde()["zona"]
    pendientes = mapa.pendientes()
    if not any(v in pendientes for v in mapa.vecinas(aqui)):
        cerca = sorted((len(mapa.camino(aqui, s)), s) for s in mapa.visitadas()
                       if any(v in pendientes for v in mapa.vecinas(s)) and mapa.camino(aqui, s))
        r = m.ir_a(cerca[0][1])
        sacar({"ir_a": cerca[0][1], "ok": r["ok"]})
        aqui = m.donde()["zona"]
    sacar({"aqui": aqui, "pendientes": pendientes, "vecinas_pendientes": [v for v in mapa.vecinas(aqui) if v in pendientes],
           "objetivo": m.objetivo(), "luz": m.luz(), "ventana": m.ventana()})


if __name__ == "__main__":
    main(sys.argv[1:])
