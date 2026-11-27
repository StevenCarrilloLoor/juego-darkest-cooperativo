# -*- coding: utf-8 -*-
"""
Guarda y restaura copias completas de un perfil de partida de Darkest Dungeon.

Existe para poder repetir EXACTAMENTE la misma situación dos veces, que es lo que exige la prueba
del gemelo: se juega una vez, se restaura el guardado, se vuelve a jugar la misma secuencia, y se
comparan las trazas del generador. Sin esto haría falta una segunda máquina.

Nunca borra nada: restaurar hace antes su propia copia de seguridad de lo que va a sobrescribir.

Uso:
    python partida.py listar
    python partida.py guardar <perfil> <nombre>     ej: guardar profile_1 antes-del-gemelo
    python partida.py restaurar <nombre>
"""
import os
import io
import re
import sys
import shutil
import datetime

sys.stdout.reconfigure(encoding="utf-8")

def _remoto():
    """La carpeta remote de la campana de Steam de este PC (userdata/<cuenta>/262060/remote), sin escribir la cuenta."""
    base = r"C:\Program Files (x86)\Steam\userdata"
    if os.path.isdir(base):
        for cuenta in sorted(os.listdir(base)):
            r = os.path.join(base, cuenta, "262060", "remote")
            if os.path.isdir(r):
                return r
    return os.path.join(base, "<cuenta>", "262060", "remote")


REMOTO = _remoto()
COPIAS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "copias-de-partida")


def perfiles():
    salida = []
    for n in sorted(os.listdir(REMOTO)):
        ruta = os.path.join(REMOTO, n)
        if not os.path.isdir(ruta) or not n.startswith("profile_"):
            continue
        archivos = [f for f in os.listdir(ruta) if f.endswith(".json")]
        if archivos:
            bytes_ = sum(os.path.getsize(os.path.join(ruta, f)) for f in archivos)
            cambio = max(os.path.getmtime(os.path.join(ruta, f)) for f in archivos)
            salida.append((n, len(archivos), bytes_, cambio))
    return salida


def listar():
    print(f"{'perfil':12} {'archivos':>9} {'tamaño':>10}   última modificación")
    for n, c, b, t in perfiles():
        cuando = datetime.datetime.fromtimestamp(t).strftime("%d/%m/%Y %H:%M:%S")
        print(f"{n:12} {c:>9} {b/1024:>9.0f}K   {cuando}")

    if os.path.isdir(COPIAS):
        print()
        print("copias guardadas:")
        for n in sorted(os.listdir(COPIAS)):
            print(f"   {n}")


def guardar(perfil, nombre):
    origen = os.path.join(REMOTO, perfil)
    if not os.path.isdir(origen):
        print(f"no existe {origen}")
        return 1

    destino = os.path.join(COPIAS, nombre)
    if os.path.exists(destino):
        # No se pisa una copia anterior: se aparta con la fecha.
        sello = datetime.datetime.now().strftime("%Y%m%d-%H%M%S")
        shutil.move(destino, destino + ".anterior-" + sello)
        print(f"  la copia «{nombre}» ya existía; se apartó como «{nombre}.anterior-{sello}»")

    shutil.copytree(origen, destino)
    n = len(os.listdir(destino))
    io.open(os.path.join(destino, "_origen.txt"), "w", encoding="utf-8").write(
        f"{perfil}\ncopiado {datetime.datetime.now():%d/%m/%Y %H:%M:%S}\n")

    print(f"guardado: {perfil} -> copias-de-partida\\{nombre}  ({n} archivos)")
    return 0


def restaurar(nombre):
    origen = os.path.join(COPIAS, nombre)
    if not os.path.isdir(origen):
        print(f"no existe la copia «{nombre}»")
        return 1

    marca = os.path.join(origen, "_origen.txt")
    perfil = io.open(marca, encoding="utf-8").read().splitlines()[0].strip() \
        if os.path.isfile(marca) else None

    if not perfil:
        print("la copia no dice de qué perfil salió; no se restaura a ciegas")
        return 1

    destino = os.path.join(REMOTO, perfil)

    # Antes de sobrescribir, copia de lo que hay ahora. Nunca se pierde nada.
    if os.path.isdir(destino):
        sello = datetime.datetime.now().strftime("%Y%m%d-%H%M%S")
        respaldo = os.path.join(COPIAS, f"_reemplazado-{perfil}-{sello}")
        shutil.copytree(destino, respaldo)
        print(f"  lo que había en {perfil} quedó copiado en {os.path.basename(respaldo)}")

        for f in os.listdir(destino):
            if f.endswith(".json"):
                os.remove(os.path.join(destino, f))

    os.makedirs(destino, exist_ok=True)
    n = 0
    for f in os.listdir(origen):
        if f.endswith(".json"):
            shutil.copy2(os.path.join(origen, f), os.path.join(destino, f))
            n += 1

    print(f"restaurado: {nombre} -> {perfil}  ({n} archivos)")
    print("  Ojo: si Steam está abierto puede resincronizar desde la nube. Ciérralo antes si importa.")
    return 0


if __name__ == "__main__":
    os.makedirs(COPIAS, exist_ok=True)
    orden = sys.argv[1] if len(sys.argv) > 1 else "listar"

    if orden == "listar":
        listar()
    elif orden == "guardar" and len(sys.argv) == 4:
        sys.exit(guardar(sys.argv[2], sys.argv[3]))
    elif orden == "restaurar" and len(sys.argv) == 3:
        sys.exit(restaurar(sys.argv[2]))
    else:
        print(__doc__)
        sys.exit(2)
