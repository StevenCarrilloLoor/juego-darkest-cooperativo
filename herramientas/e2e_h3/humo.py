# -*- coding: utf-8 -*-
"""humo.py - prueba de HUMO de E3b con UN juego real (instancia P del laboratorio), sin red y sin jugadores.

    python humo.py [--sin-sala]

Arranca un demonio anfitrion con su juego (P, instantanea ruinas-entrada ya restaurada por quien llama), entra, y le
pide por su consola lo NUEVO de E3b para ver que la memoria se lee bien antes de montar la prueba de aceptacion:
`combate`, `habilidades`, `porteria`, `actores`; va a la sala de encima (combate) y repite; abre la porteria en
retenida y en captura. Imprime todas las lineas EVT. Termina con `salir` (el demonio cierra su juego con WM_CLOSE).
No mata nada. La guarda de memoria la consulta antes de lanzar (lab.py memoria) y, si no deja, sale sin lanzar.
"""
import json
import os
import queue
import subprocess
import sys
import threading
import time

AQUI = os.path.dirname(os.path.abspath(__file__))
PROYECTO = os.path.dirname(os.path.dirname(AQUI))
LAB = os.path.join(os.path.dirname(PROYECTO), "Darkest Laboratorio")
EXE = os.path.join(PROYECTO, "src", "DDCoop.Demonio", "bin", "Debug", "net9.0-windows", "DDCoop.Demonio.exe")
AGENTE = os.path.join(AQUI, "agente", "DDCoop.Agente.dll")


def lab(*args):
    r = subprocess.run([sys.executable, "-B", os.path.join(LAB, "lab.py")] + list(args), capture_output=True, text=True,
                       encoding="utf-8", cwd=LAB, env=dict(os.environ, PYTHONDONTWRITEBYTECODE="1"))
    return r.stdout.strip()


def apuntar(pid, n="P"):
    ficha = {"pid": pid, "exe": os.path.join(LAB, "raices", n, "_windowsnosteam", "win64", "Darkest.exe"),
             "args": ["-randomseed", "12345", "-skipfeflowintro", "-enet_mp", "-window_pos", "6000", "200"],
             "lanzada_utc": time.strftime("%Y%m%d-%H%M%S", time.gmtime()), "usuario": os.path.join(LAB, "usuarios", n),
             "lanzada_por": "humo.py (DDCoop.Demonio)"}
    with open(os.path.join(LAB, "raices", n, "instancia.json"), "w", encoding="utf-8") as f:
        json.dump(ficha, f)


class Demonio:
    def __init__(self, nombre, args):
        self.nombre = nombre
        self.p = subprocess.Popen([EXE] + args, stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                                  encoding="utf-8", errors="replace", bufsize=1)
        self.lineas = []
        self.cola = queue.Queue()
        threading.Thread(target=self._leer, daemon=True).start()

    def _leer(self):
        for l in self.p.stdout:
            l = l.rstrip("\r\n")
            self.lineas.append(l)
            self.cola.put(l)
            if l.startswith("EVT JUEGO_LANZADO pid=") or l.startswith("EVT JUEGO_RELANZADO pid="):
                apuntar(int(l.split("pid=")[1].split()[0]))      # para que lab.py vea viva la instancia P
            print("  [%s] %s" % (self.nombre, l[:400]), flush=True)

    def esperar(self, prefijo, plazo=120, desde=0):
        fin = time.monotonic() + plazo
        i = desde
        while time.monotonic() < fin:
            while i < len(self.lineas):
                if self.lineas[i].startswith(prefijo):
                    return self.lineas[i]
                i += 1
            if self.p.poll() is not None and i >= len(self.lineas):
                return None
            time.sleep(0.05)
        return None

    def orden(self, texto, prefijo, plazo=120):
        desde = len(self.lineas)
        self.p.stdin.write(texto + "\n")
        self.p.stdin.flush()
        return self.esperar(prefijo, plazo, desde)

    def salir(self):
        try:
            self.p.stdin.write("salir\n")
            self.p.stdin.flush()
            self.p.stdin.close()
        except Exception:
            pass
        try:
            self.p.wait(180)
        except subprocess.TimeoutExpired:
            print("  [%s] NO TERMINO SOLO (no se mata)" % self.nombre)


def main():
    m = json.loads(lab("memoria"))
    print("memoria:", m)
    if not m.get("puedo_lanzar"):
        print("la guarda de memoria no deja lanzar: no se lanza nada")
        return 2
    marca = time.strftime("%Y%m%d-%H%M%S")
    datos = os.path.join(AQUI, "ejecuciones", "humo-" + marca, "datos")
    os.makedirs(datos, exist_ok=True)
    d = Demonio("Ana", ["anfitrion", "--nombre", "Ana", "--datos", datos, "--escucha", "127.0.0.1:0",
                        "--juego-raiz", os.path.join(LAB, "raices", "P"), "--juego-usuario", os.path.join(LAB, "usuarios", "P"),
                        "--juego-plantillas", os.path.join(LAB, "plantillas"), "--juego-agente", AGENTE, "--juego-semilla", "12345",
                        "--juego-ventana", "6000,200", "--juego-entrar", "--juego-trazas", "--vida-maxima", "600"])
    try:
        l = d.esperar("EVT JUEGO_LANZADO", 180)
        if not l:
            return 1
        if not d.esperar("EVT JUEGO_DENTRO", 240):
            return 1
        d.esperar("EVT ESCUCHANDO", 60)
        for o, p in (("combate", "EVT COMBATE"), ("habilidades", "EVT HABILIDADES"), ("porteria", "EVT PORTERIA"), ("azar", "EVT AZAR"), ("punto", "EVT PUNTO")):
            d.orden(o, p, 30)
        if "--sin-sala" not in sys.argv:
            t0 = time.monotonic()
            l = d.orden("sala 0 -1", "EVT JUEGO_", 200)
            print("sala: %.1f s" % (time.monotonic() - t0))
            if l and l.startswith("EVT JUEGO_EN_SALA"):
                for k in range(6):                                # el combate arranca: se mira la memoria varias veces
                    d.orden("combate", "EVT COMBATE", 30)
                    time.sleep(1.0)
                for o, p in (("actores", "EVT ACTORES"), ("azar", "EVT AZAR"), ("juego", "EVT JUEGO_SITUACION")):
                    d.orden(o, p, 30)
                # La expedicion sola (sin seguidores): reparto y abrir. Recarga el propio anfitrion (politica «todos»).
                d.orden("reparto J1=1,2,7,8", "EVT EXPEDICION", 30)
                t0 = time.monotonic()
                l = d.orden("expedicion abrir", "EVT EXPEDICION_", 300)
                print("abrir: %.1f s -> %s" % (time.monotonic() - t0, l))
                l = d.esperar("EVT JUEGO_RELANZADO", 5)
                d.esperar("EVT TURNO", 60)
                for o, p in (("combate", "EVT COMBATE"), ("porteria", "EVT PORTERIA"), ("punto", "EVT PUNTO"), ("actores", "EVT ACTORES"), ("expedicion estado", "EVT EXPEDICION_ESTADO")):
                    d.orden(o, p, 30)
    finally:
        d.salir()
    print("codigo del demonio:", d.p.returncode)
    print("huella:", lab("huella"))
    print("estado P:", [x for x in json.loads(lab("estado")) if x["raiz"] == "P"][0]["viva"])
    return 0


if __name__ == "__main__":
    sys.exit(main())
