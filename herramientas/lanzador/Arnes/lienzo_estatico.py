# Copia estatica de cada estado del lienzo aprobado (.dc.html): el logo (Marca.dc.html) puesto en cada <dc-import>, los huecos
# resueltos con los textos reales (del registro de una pasada de probar-lanzador) y sin support.js. Deja <salida>\<Estado>.html.
# El lienzo es el que aprobo el dueno el 28-nov-2026 (carpeta «project» exportada de /design: canvas.json y los .dc.html; NO esta en el
# repo). Uso: python -I lienzo_estatico.py <carpeta project del lienzo> <salida> <frase del instalador> <ruta del registro>
import html
import io
import os
import re
import sys

proyecto, salida, frase, ruta = sys.argv[1:5]
os.makedirs(salida, exist_ok=True)

marca = io.open(os.path.join(proyecto, 'Marca.dc.html'), encoding='utf-8').read()
svg = re.search(r'<svg.*?</svg>', marca, re.S).group(0)


def logo(m):
    n = m.group(1)
    return '<div style="width:%spx;height:%spx;display:flex;flex:none">%s</div>' % (n, n, svg)


for estado in ['Main', 'Listo', 'Fallo', 'OneDrive', 'FaltaPrograma', 'FaltaJuego']:
    t = io.open(os.path.join(proyecto, estado + '.dc.html'), encoding='utf-8').read()
    cuerpo = re.search(r'<x-dc>(.*)</x-dc>', t, re.S).group(1)
    cuerpo = re.sub(r'<helmet>.*?</helmet>', '', cuerpo, flags=re.S)
    cuerpo = re.sub(r'<dc-import name="Marca" size="(\d+)"[^>]*></dc-import>', logo, cuerpo)
    # Main: la vista de los pasos (la de por defecto); la de detalles, fuera.
    cuerpo = re.sub(r'<sc-if value="\{\{ detalles \}\}"[^>]*>.*?</sc-if>', '', cuerpo, flags=re.S)
    cuerpo = re.sub(r'<sc-if value="\{\{ pasos \}\}"[^>]*>(.*?)</sc-if>', r'\1', cuerpo, flags=re.S)
    cuerpo = cuerpo.replace(' onClick="{{ alternar }}"', '').replace('{{ textoAlternar }}', 'Ver detalles')
    cuerpo = cuerpo.replace('[La frase que dice el instalador: qué falta y cómo se arregla]', html.escape(frase))
    cuerpo = cuerpo.replace('[ruta de lanzador.log]', html.escape(ruta))
    assert '{{' not in cuerpo and '[' not in cuerpo.replace('[0-9', ''), (estado, re.findall(r'\{\{.*?\}\}|\[[^\]]*\]', cuerpo))
    pagina = ('<!doctype html><html lang="es"><head><meta charset="utf-8"><title>%s</title>'
              '<style>html,body{margin:0;background:#120D0B;overflow:hidden}</style></head><body>%s</body></html>') % (estado, cuerpo)
    io.open(os.path.join(salida, estado + '.html'), 'w', encoding='utf-8').write(pagina)
    print('ok', estado)
