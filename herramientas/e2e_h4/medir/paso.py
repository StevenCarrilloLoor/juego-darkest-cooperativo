"""paso.py - [H4c, 2026-10-16] Un paso suelto de MEDIDA en la instancia P (viva) con los modulos del laboratorio, sin
tocarlos: hace la accion, espera, saca una captura y lo nuevo del registro, y lo que la memoria y la partida dicen.

  python paso.py <nombre> "<acciones>"     acciones separadas por ';':
      clic X Y | derecho X Y | mover X Y | tecla T | mantener T MS | espera S | inventario | mapa | sello N
  (las capturas van a herramientas\\e2e_h4\\medir\\capturas\\<HHMMSS>-<nombre>.png)
"""
import json
import os
import re
import sys
import time

AQUI = os.path.dirname(os.path.abspath(__file__))
PROYECTO = os.path.abspath(os.path.join(AQUI, "..", "..", ".."))
LAB = os.path.join(os.path.dirname(PROYECTO), "Darkest Laboratorio")
sys.path.insert(0, LAB)

import lab  # noqa: E402
import mazmorra  # noqa: E402
import estado_partida  # noqa: E402

CAPTURAS = os.path.join(AQUI, "capturas")
PERFIL = os.path.join(LAB, "usuarios", "P", "Documents", "Darkest", "profile_0")


def main(nombre, acciones):
    i = lab.Instancia("P")
    m = mazmorra.Mazmorra(i)
    marca = len(i.log())
    for a in [x.strip() for x in acciones.split(";") if x.strip()]:
        p = a.split()
        if p[0] == "clic":
            i.clic(int(p[1]), int(p[2]))
        elif p[0] == "derecho":
            i.clic(int(p[1]), int(p[2]), boton=3)
        elif p[0] == "mover":
            i.foco()
            i.mover(int(p[1]), int(p[2]))
        elif p[0] == "tecla":
            i.tecla(p[1])
        elif p[0] == "mantener":
            j = i.foco(forzar=True)
            j.tecla(p[1], True)
            time.sleep(int(p[2]) / 1000.0)
            j.tecla(p[1], False)
        elif p[0] == "espera":
            time.sleep(float(p[1]))
        elif p[0] == "inventario":
            m.mostrar_inventario()
        elif p[0] == "mapa":
            m.mostrar_mapa()
        elif p[0] == "aparcar":
            m.aparcar()
        else:
            raise SystemExit("accion desconocida: " + a)
    time.sleep(0.4)
    os.makedirs(CAPTURAS, exist_ok=True)
    png = os.path.join(CAPTURAS, time.strftime("%H%M%S") + "-" + nombre + ".png")
    i.captura(png)
    nuevas = i.log()[marca:]
    tiradas = sum(1 for l in nuevas if "Random" in l or "Seed" in l)
    otras = [re.sub(r"^\[[^\]]*\] \[[^\]]*\] \[[^\]]*\] ", "", l)[:200] for l in nuevas if "Random" not in l and "Seed:" not in l]
    try:
        r = estado_partida.resumen(PERFIL)
        inc = r.get("incursion") or {}
        heroes = [(h["id"], h["nombre"], h.get("vida"), h.get("estres")) for h in r["plantel"] if h.get("en_grupo")]
        partida = {"zona": inc.get("zona"), "casilla": inc.get("casilla"), "acampada": inc.get("acampada"),
                   "antorcha": inc.get("antorcha"), "heroes": heroes,
                   "inventario": [(o.get("id"), o.get("cantidad")) for o in inc.get("inventario") or []]}
    except Exception as e:  # noqa: BLE001
        partida = {"error": str(e)}
    print(json.dumps({"captura": png, "ventana": m.ventana(), "x": m.x(), "luz": m.luz(), "app": m.estado_app(),
                      "tiradas": tiradas, "registro": otras[-60:], "partida": partida}, ensure_ascii=False, default=str))


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2] if len(sys.argv) > 2 else "")
