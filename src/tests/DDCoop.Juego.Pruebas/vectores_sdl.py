# -*- coding: utf-8 -*-
"""Genera los VECTORES DE ORO de los eventos de SDL usando el codigo REAL de sdl_remoto.py (sus metodos de
Juego, con struct.pack), sin abrir ningun proceso. La prueba de C# (EntradaSdlVectoresPruebas) ejecuta este
guion y compara byte a byte lo que construye EntradaSdl/EmisorSdl.

Se enlaza cada metodo de sdl_remoto.Juego a un objeto de pega con ticks()=0, ventana=1 y x=y=0, y un empujar()
que, en vez de mandar el evento al juego, lo APUNTA ya rellenado a 56 bytes (igual que el empujar de verdad).

    python vectores_sdl.py            # imprime JSON {nombre_del_caso: ["hex", ...]}

Las recetas clic y arrastrar viven en lab.py (Instancia), no en sdl_remoto: aqui se replican calcadas, porque
EmisorSdl las replica igual. PAUSA y las pausas no cambian los bytes, asi que se omiten.
"""
import json
import os
import sys
import types

# .../TRABAJOS GENERATIVOS/Juegos/Darkest Dungeon/Cooperativo DD1/src/tests/DDCoop.Juego.Pruebas/vectores_sdl.py -> ...TRABAJOS GENERATIVOS
_aqui = os.path.abspath(__file__)
_trabajos = _aqui
for _ in range(5):
    _trabajos = os.path.dirname(_trabajos)
LAB = os.environ.get("DD_LAB") or os.path.join(_trabajos, "Darkest Laboratorio")
sys.path.insert(0, LAB)
import sdl_remoto as S

METODOS = ("ventana_evento", "foco", "mover", "boton", "tecla", "texto_evento", "rueda", "escribir")


def pega():
    """Un objeto con los metodos de Juego enlazados, que apunta cada evento (ljust a 56) en vez de enviarlo."""
    o = types.SimpleNamespace(ventana=1, x=0, y=0, cap=[])
    o.ticks = lambda: 0
    o.empujar = lambda e: (o.cap.append(e.ljust(56, b"\0")), 1)[1]
    for m in METODOS:
        setattr(o, m, types.MethodType(getattr(S.Juego, m), o))
    return o


def eventos(f):
    o = pega()
    f(o)
    return [e.hex() for e in o.cap]


def clic(o, x, y, boton=1):
    # Receta de lab.Instancia.clic: acercar, posar, bajar, subir (sin las pausas, que no cambian los bytes).
    o.mover(x - 2, y - 2)
    o.mover(x, y)
    o.boton(True, x, y, boton)
    o.boton(False, x, y, boton)


def arrastrar(o, x0, y0, x1, y1, pasos=12):
    # Receta de lab.Instancia.arrastrar.
    o.mover(x0 - 2, y0 - 2)
    o.mover(x0, y0)
    o.boton(True, x0, y0, 1)
    for n in range(1, pasos + 1):
        o.mover(x0 + (x1 - x0) * n // pasos, y0 + (y1 - y0) * n // pasos, botones=1)
    o.boton(False, x1, y1, 1)


CASOS = {
    "foco": lambda o: o.foco(),
    "mover_dos_veces": lambda o: (o.mover(100, 50), o.mover(100, 50)),
    "boton_izq": lambda o: (o.boton(True, 640, 630, 1), o.boton(False, 640, 630, 1)),
    "boton_der": lambda o: (o.boton(True, 10, 20, 3), o.boton(False, 10, 20, 3)),
    "rueda": lambda o: (o.rueda(-3), o.rueda(5)),
    "texto_eventos": lambda o: [o.texto_evento(c) for c in "Lñ2"],
    "escribir_La2": lambda o: o.escribir("La2", pausa=0),
    "clic_640_630": lambda o: clic(o, 640, 630),
    "arrastrar": lambda o: arrastrar(o, 725, 152, 1140, 290),
}
# Teclas: una bajada y subida de cada una (todas las de la tabla).
for _t in S.TECLAS:
    CASOS["tecla_" + _t] = (lambda t: (lambda o: (o.tecla(t, True), o.tecla(t, False))))(_t)

if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    print(json.dumps({nombre: eventos(f) for nombre, f in CASOS.items()}, ensure_ascii=False))
