# -*- coding: utf-8 -*-
"""
Extrae y compara la traza del generador de números aleatorios de Darkest Dungeon.

Es la herramienta central de la PRUEBA DEL GEMELO: si dos instancias con la misma semilla y las
mismas acciones producen la misma traza, el cooperativo por lockstep es viable. Si divergen, hay
que rediseñar el combate a host-autoritativo antes de escribir una sola línea de red.

Funciona porque el juego registra CADA tirada por defecto, sin ninguna opción de depuración:

    PID: 46764 Name: Rules Random int range: 3 Value: 1 Seed: 1313578753

Y porque su generador está resuelto y verificado contra partidas reales (24/24):

    s' = s * 16807  mod (2^31 - 1)      Park-Miller clásico, un avance por tirada

Uso:
    python traza_rng.py <app.log>                 → extrae, valida la cadena y resume
    python traza_rng.py <app.log> <otro.log>      → compara las dos trazas (la prueba del gemelo)
"""
import io
import re
import sys

sys.stdout.reconfigure(encoding="utf-8")

A = 16807
M = 2147483647  # 2^31 - 1

LINEA = re.compile(
    r"Name:\s*(?P<gen>\S*)\s*Random\s+(?P<tipo>[^:]+):\s*(?P<args>[^V]*)"
    r"Value:\s*(?P<valor>-?[\d.]+)\s*Seed:\s*(?P<semilla>\d+)"
)
SIEMBRA = re.compile(r"Name:\s*(?P<gen>\S*)\s*Reseed seed (?P<semilla>\d+)")


class Tirada:
    __slots__ = ("gen", "tipo", "args", "valor", "semilla", "linea")

    def __init__(self, gen, tipo, args, valor, semilla, linea):
        self.gen = gen
        self.tipo = tipo.strip()
        self.args = args.strip()
        self.valor = valor
        self.semilla = semilla
        self.linea = linea

    def clave(self):
        """Lo que debe coincidir entre dos instancias gemelas."""
        return (self.gen, self.tipo, self.args, self.valor, self.semilla)

    def __str__(self):
        return f"[{self.gen}] {self.tipo} {self.args} -> {self.valor}  (semilla {self.semilla})"


def leer(ruta):
    """Devuelve (siembras, tiradas). Quita las repeticiones consecutivas: el juego imprime
    cada tirada DOS veces, y contarlas dos veces estropea cualquier comparación."""
    texto = io.open(ruta, encoding="utf-8", errors="replace").read()

    siembras = [(m.group("gen"), int(m.group("semilla"))) for m in SIEMBRA.finditer(texto)]

    tiradas = []
    for n, linea in enumerate(texto.splitlines(), 1):
        m = LINEA.search(linea)
        if not m:
            continue
        t = Tirada(m.group("gen"), m.group("tipo"), m.group("args"),
                   m.group("valor"), int(m.group("semilla")), n)
        if tiradas and tiradas[-1].clave() == t.clave():
            continue  # repetición inmediata: es la misma tirada registrada dos veces
        tiradas.append(t)

    return siembras, tiradas


def validar_cadena(tiradas):
    """Comprueba que los estados encajan con s' = s*16807 mod (2^31-1).
    Un hueco no es un error: significa que hubo tiradas de OTRO generador por medio,
    o consumo que el log no imprime. Se informa, no se oculta."""
    enlazados = huecos = rotos = 0

    for a, b in zip(tiradas, tiradas[1:]):
        if a.gen != b.gen:
            continue
        s = a.semilla
        for pasos in range(1, 33):
            s = (s * A) % M
            if s == b.semilla:
                if pasos == 1:
                    enlazados += 1
                else:
                    huecos += 1
                break
        else:
            rotos += 1

    return enlazados, huecos, rotos


def resumir(ruta):
    siembras, tiradas = leer(ruta)

    print(f"### {ruta}")
    for gen, s in siembras[:4]:
        print(f"    siembra inicial  [{gen or 'anónimo'}] = {s}")
    print(f"    tiradas únicas: {len(tiradas)}")

    if tiradas:
        e, h, r = validar_cadena(tiradas)
        print(f"    cadena LCG: {e} enlaces directos · {h} con salto · {r} sin explicar")
        print(f"    primera: {tiradas[0]}")
        print(f"    última : {tiradas[-1]}")

    print()
    return tiradas


def comparar(a, b):
    ta = resumir(a)
    tb = resumir(b)

    print("=" * 72)
    print("PRUEBA DEL GEMELO")
    print("=" * 72)

    if not ta or not tb:
        print("  Falta traza en alguno de los dos logs: no hay nada que comparar.")
        return 1

    iguales = 0
    for x, y in zip(ta, tb):
        if x.clave() != y.clave():
            break
        iguales += 1

    print(f"  tiradas en A: {len(ta)}   ·   tiradas en B: {len(tb)}")
    print(f"  coinciden desde el principio: {iguales}")

    if iguales == len(ta) == len(tb):
        print()
        print("  ✅ TRAZAS IDÉNTICAS — el lockstep de combate es VIABLE.")
        return 0

    print()
    print(f"  ❌ DIVERGEN en la tirada nº {iguales + 1}:")
    if iguales < len(ta):
        print(f"       A (línea {ta[iguales].linea}): {ta[iguales]}")
    if iguales < len(tb):
        print(f"       B (línea {tb[iguales].linea}): {tb[iguales]}")
    print()
    print("  Antes de dar el lockstep por muerto, descartar lo evidente:")
    print("    · ¿se ejecutaron EXACTAMENTE las mismas acciones, en el mismo orden?")
    print("    · ¿mismo idioma, mismas opciones de vídeo y audio?")
    print("    · ¿mismo contenido: mismos DLC, mismos mods, mismo orden de carga?")
    print("    · ¿se pasó la misma -randomseed a las dos instancias?")

    return 1


if __name__ == "__main__":
    if len(sys.argv) == 2:
        resumir(sys.argv[1])
    elif len(sys.argv) == 3:
        sys.exit(comparar(sys.argv[1], sys.argv[2]))
    else:
        print(__doc__)
        sys.exit(2)
