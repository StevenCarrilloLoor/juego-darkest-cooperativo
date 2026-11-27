"""estado_media.py - [H4c, 2026-10-16] Llevar la instancia P del laboratorio a una MISION MEDIA (que admite acampada)
con la campana del laboratorio y guardar su partida como ESTADO de partida de la aceptacion cooperativa (e2e_h4b).

Solo usa la instancia P (las A y B son de otro agente) y los modulos del laboratorio SIN tocarlos (se importan).
Nunca escribe en las partidas reales ni en la carpeta del juego; lo que habia en P lo aparta `lab.py instantanea
restaurar` (mueve, no borra).

Uso (cada orden es un proceso; la instancia se queda VIVA entre ordenes hasta `cerrar`):
  python estado_media.py lanzar [instantanea]     # P en el pueblo de la instantanea (pueblo-coop-base) y cierra el aviso
  python estado_media.py misiones                 # las misiones del mapa del feudo (por mazmorra y longitud)
  python estado_media.py embarcar <mision> [comida] [antorchas] [palas] [vendas]
  python estado_media.py mapa                     # mapa de la incursion, donde esta el grupo, inventario y objetivo
  python estado_media.py guardar <nombre>         # copia profile_0 (quieto) a herramientas\\e2e_h4\\estados\\<nombre>
  python estado_media.py cerrar                   # lab.py cerrar P (WM_CLOSE; comprueba la huella real)
"""
import json
import os
import shutil
import sys
import time

AQUI = os.path.dirname(os.path.abspath(__file__))
PROYECTO = os.path.abspath(os.path.join(AQUI, "..", "..", ".."))
LAB = os.path.join(os.path.dirname(PROYECTO), "Darkest Laboratorio")
sys.path.insert(0, LAB)

import lab  # noqa: E402
import pueblo  # noqa: E402
import mazmorra  # noqa: E402

NOMBRE = "P"
PERFIL = os.path.join(LAB, "usuarios", NOMBRE, "Documents", "Darkest", "profile_0")
ESTADOS = os.path.join(AQUI, "..", "estados")


def sacar(o):
    print(json.dumps(o, ensure_ascii=False, default=str), flush=True)


def lanzar(instantanea="pueblo-coop-base"):
    p, s = pueblo.campana(instantanea, nombre=NOMBRE)
    sacar({"lanzado": instantanea, "segundos": round(s, 1)})
    sacar({"despejar": p.despejar()})
    sacar({"mirar": p.mirar()})


def misiones():
    p = pueblo.Pueblo(lab.Instancia(NOMBRE))
    v = p.leer()
    sacar({"oro": v["feudo"]["oro"], "semana": v["feudo"]["semana"],
           "plantel": [(h["id"], h["nombre"], h.get("clase")) for h in v["plantel"]]})
    sacar(p.orden_misiones(v))


def embarcar(mision, comida="16", antorchas="8", palas="2", vendas="2"):
    p = pueblo.Pueblo(lab.Instancia(NOMBRE))
    prov = {"comida": int(comida), "antorcha": int(antorchas), "pala": int(palas), "venda": int(vendas)}
    r = p.embarcar(mision=mision, grupo=[1, 2, 7, 8], provisiones=prov)
    sacar(r)


def mapa():
    m = mazmorra.Mazmorra(lab.Instancia(NOMBRE))
    mp = m.mapa()
    sacar({"donde": m.donde(), "x": m.x(), "luz": m.luz(), "objetivo": m.objetivo()})
    print(mp.texto(), flush=True)
    sacar({"inventario": m.inventario()})


def quieta(carpeta, segundos=2.0, plazo=30.0):
    """Espera a que los ficheros de la partida lleven `segundos` sin cambiar."""
    fin = time.monotonic() + plazo
    antes = None
    while time.monotonic() < fin:
        foto = tuple(sorted((f, os.path.getmtime(os.path.join(carpeta, f)), os.path.getsize(os.path.join(carpeta, f)))
                            for f in os.listdir(carpeta)))
        if foto == antes:
            return True
        antes = foto
        time.sleep(segundos)
    return False


def guardar(nombre):
    destino = os.path.abspath(os.path.join(ESTADOS, nombre))
    if os.path.exists(destino):
        raise SystemExit("ya existe %s: no se pisa (elegir otro nombre)" % destino)
    if not quieta(PERFIL):
        raise SystemExit("la partida de P no se queda quieta")
    os.makedirs(destino)
    for f in sorted(os.listdir(PERFIL)):
        o = os.path.join(PERFIL, f)
        if os.path.isfile(o):
            shutil.copy2(o, os.path.join(destino, f))
    sacar({"guardado": destino, "ficheros": sorted(os.listdir(destino))})


def cerrar():
    sacar(json.loads(os.popen('python "%s" cerrar %s' % (os.path.join(LAB, "lab.py"), NOMBRE)).read() or "{}"))


def restaurar(nombre):
    """Con P PARADA: aparta su profile_0 a usuarios\\P\\anteriores\\<UTC>-medir (mover, no borrar) y pone el estado."""
    origen = os.path.abspath(os.path.join(ESTADOS, nombre))
    if not os.path.isdir(origen):
        raise SystemExit("no existe el estado " + origen)
    if lab.vivo((lab.ficha(NOMBRE) or {}).get("pid")):
        raise SystemExit("P esta viva: cerrarla antes")
    if os.path.isdir(PERFIL):
        aparte = os.path.join(LAB, "usuarios", NOMBRE, "anteriores", time.strftime("%Y%m%d-%H%M%S", time.gmtime()) + "-medir")
        shutil.move(PERFIL, aparte)
    os.makedirs(PERFIL)
    for f in os.listdir(origen):
        shutil.copy2(os.path.join(origen, f), os.path.join(PERFIL, f))
    sacar({"restaurado": nombre})


def entrar(*_):
    """Lanza P SIN restaurar ninguna instantanea (con lo que haya en su profile_0) y entra en la campana."""
    import combate
    p, s = combate.campana(None, opciones=("--tercera",) if "--tercera" in sys.argv else (), nombre=NOMBRE)
    sacar({"dentro": True, "segundos": round(s, 1)})


def trampa_vista(origen, destino, pasillo, baldosa):
    """Copia el estado `origen` a `destino` con la trampa de la casilla FIJA `baldosa` de `pasillo` DESCUBIERTA
    (`knowledge` 2 en persist.map.json, con dson.escribir: el juego acepta partidas editadas [MEDIDO, E0]). Sirve para
    llegar a una trampa vista sin depender de la tirada de exploracion al entrar en el pasillo."""
    import dson
    o, d = os.path.abspath(os.path.join(ESTADOS, origen)), os.path.abspath(os.path.join(ESTADOS, destino))
    if os.path.exists(d):
        raise SystemExit("ya existe " + d)
    shutil.copytree(o, d)
    ruta = os.path.join(d, "persist.map.json")
    arbol = dson.leer(ruta)
    casilla = arbol["map"]["static_dynamic"]["areas"][pasillo]["tiles"]["tile%d" % int(baldosa)]
    antes = casilla["knowledge"]
    if not casilla.get("trap"):
        raise SystemExit("en %s tile%s no hay trampa" % (pasillo, baldosa))
    casilla["knowledge"] = 2
    dson.escribir(arbol, ruta)
    sacar({"estado": d, "pasillo": pasillo, "casilla": int(baldosa), "knowledge": [antes, 2], "trampa": str(casilla["trap"])})


if __name__ == "__main__":
    orden, args = sys.argv[1], sys.argv[2:]
    {"lanzar": lanzar, "misiones": misiones, "embarcar": embarcar, "mapa": mapa, "guardar": guardar, "cerrar": cerrar,
     "restaurar": restaurar, "entrar": entrar, "trampa_vista": trampa_vista}[orden](*args)
