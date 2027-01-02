#!/usr/bin/env python3
"""
El contraste de los colores de la ventana (Tema.cs) en los dos temas.

Lee los diccionarios Claro y Noche de client/src/CadLink.App/Tema.cs y calcula, con la fórmula
de WCAG 2 (luminancia relativa), el contraste de cada texto sobre los fondos donde va en la
ventana. El texto tiene que quedar a 4.5:1 o más y el texto apagado a 3:1 o más; el texto
desactivado no se exige (WCAG no lo pide) y solo se informa.

    python3 tools/contraste_tema.py                       la tabla de los colores de ahora
    python3 tools/contraste_tema.py --antes OTRO/Tema.cs  antes y ahora, lado a lado
    python3 tools/contraste_tema.py --antes OTRO/Tema.cs --html muestras.html
                                                          y una página con las muestras de color
                                                          y una ventana chica en cada tema

Las variables de STRUCTURAL DESIGN de cada brocha están en los comentarios de Tema.cs; aquí se
leen de ahí para la página de muestras. Devuelve 0 siempre: es un informe, no una prueba (los
pares bajos que ya se conocen están explicados en la tabla).
"""

from __future__ import annotations

import argparse
import html
import os
import re
import sys

RAIZ = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
TEMA = os.path.join(RAIZ, "client", "src", "CadLink.App", "Tema.cs")

# El verde de lo que está en la memoria (RenglonHojasVista.VerdeMemoria, #709CD68F): se mezcla
# con el fondo del panel.
VERDE_MEMORIA = "#709CD68F"

# (texto, fondo, mínimo, dónde). «#FFFFFF» es el blanco escrito en el estilo (el botón principal).
# «Verde» es el verde de la memoria sobre la superficie. None en el mínimo: solo se informa.
PARES = [
    ("TextBrush", "WindowBrush", 4.5, "texto sobre el fondo de la ventana"),
    ("TextBrush", "SurfaceBrush", 4.5, "texto en las hojas, cajas, menús y el panel de hojas de cálculo"),
    ("TextBrush", "CardBrush", 4.5, "texto en las tarjetas"),
    ("TextBrush", "TabStripBrush", 4.5, "menú, barra de arriba y barra de estado"),
    ("TextBrush", "TabInactiveBrush", 4.5, "pestañas sin elegir"),
    ("TextBrush", "TabHoverBrush", 4.5, "bajo el ratón"),
    ("TextBrush", "SelectionBrush", 4.5, "opción resaltada del menú y cálculo elegido en el panel"),
    ("TextBrush", "ToolbarPressedBrush", 4.5, "botón de la barra pulsado"),
    ("TextBrush", "Verde", 4.5, "cálculo que está en la memoria (verde)"),
    ("BrandDarkBrush", "SurfaceBrush", 4.5, "títulos, pestaña elegida, botón secundario"),
    ("BrandDarkBrush", "CardBrush", 4.5, "títulos dentro de las tarjetas"),
    ("BrandDarkBrush", "WindowBrush", 4.5, "títulos sobre el fondo de la ventana"),
    ("BrandDarkBrush", "TabStripBrush", 4.5, "botón Guardar de la barra"),
    ("BrandDarkBrush", "TabInactiveBrush", 4.5, "encabezado de un apartado del panel"),
    ("BrandDarkBrush", "TabHoverBrush", 4.5, "botón secundario bajo el ratón"),
    ("BrandDarkBrush", "HeaderBrush", 4.5, "encabezados de las columnas de la cuadrícula"),
    ("BrandDarkBrush", "TotalesBrush", 4.5, "barra de totales"),
    ("#FFFFFF", "BrandBrush", 4.5, "botón principal (texto blanco)"),
    ("#FFFFFF", "BrandHoverBrush", 4.5, "botón principal bajo el ratón (antes: sobre BrandDarkBrush)"),
    ("GridTextBrush", "GridRowBrush", 4.5, "cuadrículas sin colores de columna (losas, planos, piers, ETABS, formas especiales)"),
    ("GridTextBrush", "GridAltRowBrush", 4.5, "las mismas, renglón alterno"),
    ("GridTextBrush", "SelectionBrush", 4.5, "celda elegida de la cuadrícula"),
    ("NoticeTextoBrush", "NoticeFondoBrush", 4.5, "aviso amarillo de arriba"),
    ("DangerBrush", "WindowBrush", 4.5, "NO CUMPLE y errores (diagrama 3D, licencia)"),
    ("SuccessBrush", "WindowBrush", 4.5, "CUMPLE (diagrama 3D, licencia)"),
    ("WarningBrush", "WindowBrush", 4.5, "avisos (diagrama 3D, licencia)"),
    ("MutedTextBrush", "WindowBrush", 3.0, "texto apagado sobre la ventana"),
    ("MutedTextBrush", "SurfaceBrush", 3.0, "texto apagado en las hojas y el panel"),
    ("MutedTextBrush", "CardBrush", 3.0, "texto apagado en las tarjetas"),
    ("MutedTextBrush", "TabStripBrush", 3.0, "barra de estado y nombre del archivo"),
    ("MutedTextBrush", "TabInactiveBrush", 3.0, "cuenta de un apartado del panel"),
    ("MutedTextBrush", "TabHoverBrush", 3.0, "texto apagado bajo el ratón"),
    ("MutedTextBrush", "SelectionBrush", 3.0, "detalle del cálculo elegido"),
    ("DisabledTextBrush", "SurfaceBrush", None, "texto desactivado (no se exige)"),
    ("DisabledTextBrush", "TabHoverBrush", None, "botón principal desactivado (no se exige)"),
]


def leer_paletas(ruta: str) -> tuple[dict[str, str], dict[str, str], dict[str, str]]:
    """Los diccionarios Claro y Noche de Tema.cs (#RRGGBB) y la variable de cada brocha (su comentario)."""
    with open(ruta, encoding="utf-8") as f:
        texto = f.read()

    paletas = []
    variables: dict[str, str] = {}

    for nombre in ("Claro", "Noche"):
        m = re.search(nombre + r" = new\(\)\s*\{(.*?)\n    \};", texto, re.S)

        if not m:
            sys.exit(f"No se encontró el diccionario {nombre} en {ruta}")

        d = {}

        for k, v, comentario in re.findall(r'\["(\w+)"\] = "#FF([0-9A-Fa-f]{6})",[ \t]*(?://[ \t]*(.*))?', m.group(1)):
            d[k] = "#" + v.upper()

            if nombre == "Claro" and comentario:
                variables[k] = comentario.strip()

        paletas.append(d)

    return paletas[0], paletas[1], variables


def rgb(c: str) -> tuple[float, float, float, float]:
    c = c.lstrip("#")

    if len(c) == 8:
        a = int(c[:2], 16) / 255
        c = c[2:]
    else:
        a = 1.0

    return int(c[0:2], 16), int(c[2:4], 16), int(c[4:6], 16), a


def mezcla(arriba: str, abajo: str) -> str:
    r1, g1, b1, a = rgb(arriba)
    r2, g2, b2, _ = rgb(abajo)
    return "#%02X%02X%02X" % (round(r1 * a + r2 * (1 - a)), round(g1 * a + g2 * (1 - a)), round(b1 * a + b2 * (1 - a)))


def luminancia(c: str) -> float:
    def canal(v: float) -> float:
        v /= 255
        return v / 12.92 if v <= 0.03928 else ((v + 0.055) / 1.055) ** 2.4

    r, g, b, _ = rgb(c)
    return 0.2126 * canal(r) + 0.7152 * canal(g) + 0.0722 * canal(b)


def contraste(a: str, b: str) -> float:
    l1, l2 = luminancia(a), luminancia(b)
    return (max(l1, l2) + 0.05) / (min(l1, l2) + 0.05)


def color(p: dict[str, str], clave: str) -> str:
    if clave.startswith("#"):
        return clave

    if clave == "Verde":
        return mezcla(VERDE_MEMORIA, p["SurfaceBrush"])

    # Antes no había BrandHoverBrush: el botón principal tomaba BrandDarkBrush bajo el ratón.
    if clave == "BrandHoverBrush" and clave not in p:
        return p["BrandDarkBrush"]

    return p[clave]


def tabla(temas: list[tuple[str, dict[str, str]]]) -> tuple[str, int]:
    cab = "| Texto sobre fondo | Dónde | Mínimo | " + " | ".join(n for n, _ in temas) + " |"
    lineas = [cab, "|" + "---|" * (3 + len(temas))]
    bajos = 0

    for texto, fondo, minimo, donde in PARES:
        celdas = []

        for nombre, p in temas:
            c = contraste(color(p, texto), color(p, fondo))
            marca = "" if minimo is None or c >= minimo else " ✘"

            if marca and nombre.startswith("Ahora"):
                bajos += 1

            celdas.append(f"{c:.1f}{marca}")

        par = f"{texto.replace('#FFFFFF', 'blanco')} / {fondo.replace('Verde', 'verde de la memoria')}"
        lineas.append(f"| {par} | {donde} | {'—' if minimo is None else f'{minimo:g}:1'} | " + " | ".join(celdas) + " |")

    return "\n".join(lineas), bajos


def muestra_ventana(p: dict[str, str], titulo: str) -> str:
    """Una ventana chica pintada con una paleta: barra, pestañas, tarjeta, botones, panel y cuadrícula."""
    c = lambda k: color(p, k)  # noqa: E731
    verde = mezcla(VERDE_MEMORIA, c("SurfaceBrush"))
    return f"""
<div class="vent" style="background:{c('WindowBrush')};color:{c('TextBrush')};border-color:{c('BorderBrush')}">
  <div class="cap">{html.escape(titulo)}</div>
  <div class="barra" style="background:{c('TabStripBrush')};border-color:{c('BorderBrush')}">
    <span>Archivo</span><span>Dibujar</span><span style="color:{c('BrandDarkBrush')};font-weight:600">Guardar</span><span>Tema</span>
    <span style="color:{c('MutedTextBrush')}">Casa.clk</span></div>
  <div class="tira" style="background:{c('TabStripBrush')}">
    <span class="tab" style="background:{c('TabInactiveBrush')};border-color:{c('BorderBrush')}">Memorias</span>
    <span class="tab act" style="background:{c('SurfaceBrush')};border-color:{c('BorderBrush')};color:{c('BrandDarkBrush')};box-shadow:inset 0 3px 0 {c('BrandBrush')}">Hojas de cálculo</span>
    <span class="tab" style="background:{c('TabHoverBrush')};border-color:{c('BorderBrush')}">Losas</span></div>
  <div class="cuerpo" style="background:{c('SurfaceBrush')};border-color:{c('BorderBrush')}">
    <div class="tit" style="color:{c('BrandDarkBrush')}">Hojas de cálculo</div>
    <div class="ten" style="color:{c('MutedTextBrush')}">Texto apagado: elige un cálculo de su apartado.</div>
    <div class="tarj" style="background:{c('CardBrush')};border-color:{c('BorderBrush')}">
      <span class="bp" style="background:{c('BrandBrush')}">Calcular aquí</span>
      <span class="bp" style="background:{color(p, 'BrandHoverBrush')}">bajo el ratón</span>
      <span class="bs" style="background:{c('SurfaceBrush')};color:{c('BrandDarkBrush')};border-color:{c('BorderBrush')}">Copia nueva</span></div>
    <div class="pan" style="border-color:{c('BorderBrush')}">
      <div class="r" style="background:{c('TabInactiveBrush')};color:{c('BrandDarkBrush')};font-weight:700">► ACERO <span style="color:{c('MutedTextBrush')};font-weight:400">11 cálculos</span></div>
      <div class="r sel" style="background:{c('SelectionBrush')};border-color:{c('BrandBrush')}"><b>Contraventeos</b> <span style="color:{c('MutedTextBrush')}">elegido</span></div>
      <div class="r" style="background:{verde}"><b>Placa base</b> · en la memoria</div>
    </div>
    <table class="cua" style="border-color:{c('BorderBrush')}">
      <tr><th style="background:{c('HeaderBrush')};color:{c('BrandDarkBrush')};border-color:{c('GridLineBrush')}">Tipo</th>
          <th style="background:{c('HeaderBrush')};color:{c('BrandDarkBrush')};border-color:{c('GridLineBrush')}">h cm</th></tr>
      <tr><td style="background:{c('GridRowBrush')};color:{c('GridTextBrush')};border-color:{c('GridLineBrush')}">Maciza</td>
          <td style="background:{c('GridRowBrush')};color:{c('GridTextBrush')};border-color:{c('GridLineBrush')}">12</td></tr>
      <tr><td style="background:{c('SelectionBrush')};color:{c('GridTextBrush')};border-color:{c('GridLineBrush')}">elegida</td>
          <td style="background:{c('GridAltRowBrush')};color:{c('GridTextBrush')};border-color:{c('GridLineBrush')}">10</td></tr>
    </table>
    <div class="avisos"><span style="color:{c('SuccessBrush')}">CUMPLE</span> · <span style="color:{c('DangerBrush')}">NO CUMPLE</span> ·
      <span style="color:{c('WarningBrush')}">aviso</span></div>
  </div>
  <div class="noti" style="background:{c('NoticeFondoBrush')};color:{c('NoticeTextoBrush')};border-color:{c('NoticeBordeBrush')}">Aviso de la barra de arriba</div>
</div>"""


def pagina(antes: tuple[dict, dict], ahora: tuple[dict, dict], variables: dict[str, str], tabla_md: str) -> str:
    claves = list(ahora[0].keys())
    filas = []

    for k in claves:
        def chip(p: dict[str, str]) -> str:
            v = p.get(k)
            return "<td>—</td>" if v is None else f'<td><span class="chip" style="background:{v}"></span>{v}</td>'

        cambio = any(antes[i].get(k) != ahora[i].get(k) for i in (0, 1))
        clase = "" if cambio else ' class="igual"'
        filas.append(f"<tr{clase}><td><b>{k}</b></td><td>{html.escape(variables.get(k, ''))}</td>"
                     f"{chip(antes[0])}{chip(ahora[0])}{chip(antes[1])}{chip(ahora[1])}</tr>")

    filas_contraste = []

    for linea in tabla_md.splitlines()[2:]:
        celdas = [x.strip() for x in linea.strip("|").split("|")]
        bajo = ' class="bajo"'
        filas_contraste.append("<tr>" + "".join(f"<td{bajo if '✘' in x else ''}>{html.escape(x)}</td>" for x in celdas) + "</tr>")

    return f"""<!DOCTYPE html><html lang="es"><head><meta charset="utf-8"><title>La paleta de STRUCTURAL DESIGN en la ventana de CadLink</title>
<style>
body{{font:13px 'Segoe UI',Arial,sans-serif;margin:16px;background:#fff;color:#1f2328;}}
h1{{font-size:18px;margin:0 0 4px 0;}} h2{{font-size:15px;margin:18px 0 6px 0;}}
.nota{{color:#6b7280;margin:0 0 10px 0;max-width:1180px;}}
.ventanas{{display:flex;flex-wrap:wrap;gap:12px;}}
.vent{{width:280px;border:1px solid;border-radius:6px;overflow:hidden;font-size:11.5px;}}
.vent .cap{{background:#00000010;padding:3px 8px;font-weight:700;}}
.vent .barra{{display:flex;gap:9px;padding:4px 8px;border-bottom:1px solid;}}
.vent .tira{{padding:5px 6px 0 6px;display:flex;gap:3px;}}
.vent .tab{{border:1px solid;border-bottom:0;border-radius:6px 6px 0 0;padding:3px 7px;font-size:10.5px;}}
.vent .tab.act{{font-weight:600;}}
.vent .cuerpo{{border-top:1px solid;padding:6px 8px;}}
.vent .tit{{font-size:13px;font-weight:600;}}
.vent .ten{{font-size:11px;margin-bottom:5px;}}
.vent .tarj{{border:1px solid;border-radius:6px;padding:5px;display:flex;gap:4px;flex-wrap:wrap;margin-bottom:6px;}}
.vent .bp{{color:#fff;border-radius:5px;padding:3px 7px;font-weight:600;}}
.vent .bs{{border:1px solid;border-radius:5px;padding:2px 7px;font-weight:600;}}
.vent .pan{{border:1px solid;border-radius:4px;padding:2px;margin-bottom:6px;}}
.vent .r{{border-radius:4px;padding:3px 6px;margin:1px 0;}}
.vent .r.sel{{border-left:3px solid;}}
.vent table.cua{{border-collapse:collapse;border:1px solid;margin-bottom:5px;}}
.vent .cua th,.vent .cua td{{border:1px solid;padding:2px 8px;font-size:11px;}}
.vent .avisos{{font-weight:600;}}
.vent .noti{{border-top:1px solid;padding:4px 8px;}}
table.t{{border-collapse:collapse;font-size:12px;}}
table.t td,table.t th{{border:1px solid #dcdfe3;padding:3px 7px;text-align:left;vertical-align:middle;}}
table.t th{{background:#f3f3f3;}}
table.t tr.igual td{{color:#6b7280;}}
.chip{{display:inline-block;width:26px;height:14px;border:1px solid #0003;vertical-align:-3px;margin-right:6px;}}
td.bajo{{background:#fde8e8;color:#b91c1c;font-weight:600;}}
</style></head><body>
<h1>La paleta de STRUCTURAL DESIGN en la ventana de CadLink</h1>
<p class="nota">Antes y ahora, en el tema claro y en el oscuro. Los colores salen de Tema.cs (los de antes, del Tema.cs de la versión anterior). La ventana de cada muestra es un dibujo con esos colores, no una captura de CadLink: la ventana real es WPF.</p>
<div class="ventanas">{muestra_ventana(antes[0], 'Antes · claro')}{muestra_ventana(ahora[0], 'Ahora · claro')}{muestra_ventana(antes[1], 'Antes · oscuro')}{muestra_ventana(ahora[1], 'Ahora · oscuro')}</div>
<h2>Cada brocha</h2>
<p class="nota">En gris, las que no cambiaron (colores con significado, el aviso y la cuadrícula en oscuro).</p>
<table class="t"><tr><th>Brocha</th><th>STRUCTURAL DESIGN</th><th>Antes claro</th><th>Ahora claro</th><th>Antes oscuro</th><th>Ahora oscuro</th></tr>{''.join(filas)}</table>
<h2>Contraste (WCAG 2): texto 4.5:1, texto apagado 3:1</h2>
<table class="t"><tr><th>Texto sobre fondo</th><th>Dónde</th><th>Mínimo</th><th>Antes claro</th><th>Ahora claro</th><th>Antes oscuro</th><th>Ahora oscuro</th></tr>{''.join(filas_contraste)}</table>
</body></html>"""


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--tema", default=TEMA, help="el Tema.cs de ahora (por omisión, el del repositorio)")
    ap.add_argument("--antes", help="otro Tema.cs para comparar (por ejemplo, el de la versión anterior)")
    ap.add_argument("--html", help="escribe la página de muestras aquí (pide --antes)")
    a = ap.parse_args()

    claro, noche, variables = leer_paletas(a.tema)
    temas = [("Ahora claro", claro), ("Ahora oscuro", noche)]

    if a.antes:
        claro0, noche0, _ = leer_paletas(a.antes)
        temas = [("Antes claro", claro0), ("Ahora claro", claro), ("Antes oscuro", noche0), ("Ahora oscuro", noche)]

    md, bajos = tabla(temas)
    print(md)
    print()
    print(f"Pares de ahora por debajo de su mínimo: {bajos} (✘).")

    if a.html:
        if not a.antes:
            sys.exit("--html pide --antes")

        with open(a.html, "w", encoding="utf-8") as f:
            f.write(pagina((claro0, noche0), (claro, noche), variables, md))

        print(f"Muestras en {a.html}")

    return 0


if __name__ == "__main__":
    sys.exit(main())
