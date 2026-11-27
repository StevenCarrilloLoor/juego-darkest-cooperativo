"""con_mazmorra.py - [H4c, 2026-10-16] Ejecuta una orden de `mazmorra.Mazmorra` del laboratorio (sin tocar el modulo) sobre
la instancia P viva e imprime el resultado en JSON, con lo nuevo del registro. Para MEDIR (un juego), no para la prueba.

  python con_mazmorra.py "<expresion>"     p. ej. "m.elegir_sala('rooP')", "m.andar('right', hasta_x=460)",
                                           "m.recorrer()", "m.donde()", "m.ventana_firme()"
  Nombres disponibles: m (Mazmorra de P), i (lab.Instancia P), lab, mazmorra, combate, time.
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
import combate  # noqa: E402

i = lab.Instancia("P")
m = mazmorra.Mazmorra(i)
marca = len(i.log())
r = eval(sys.argv[1])  # noqa: S307 - herramienta de medida local, la orden la escribe quien mide
nuevas = i.log()[marca:]
otras = [re.sub(r"^\[[^\]]*\] \[[^\]]*\] \[[^\]]*\] ", "", l)[:220] for l in nuevas if "Random" not in l and "Seed:" not in l]
print(json.dumps({"resultado": r, "tiradas": sum(1 for l in nuevas if "Seed:" in l), "registro": otras[-80:],
                  "x": m.x(), "luz": m.luz()}, ensure_ascii=False, default=str))
