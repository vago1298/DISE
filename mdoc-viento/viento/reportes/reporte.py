"""Reportes de cálculo en PDF y HTML a partir de un Resultado."""
import datetime
import html

from . import diagramas, figuras
import base64
from .pdf import PDF
from ..unidades import Unidades, formatear_resultado

PIE = "Cálculo conforme al Manual de Diseño de Obras Civiles CFE, C.1.4 Diseño por Viento (2020)."


def _encabezado_proyecto(meta):
    meta = meta or {}
    return [("Proyecto", meta.get("proyecto", "—"), ""), ("Ubicación", meta.get("ubicacion", "—"), ""),
            ("Elaboró", meta.get("autor", "—"), ""),
            ("Fecha", meta.get("fecha", datetime.date.today().strftime("%d/%m/%Y")), "")]


def _preparar(resultado, unidades):
    if getattr(resultado, "unidades", None) is not None and unidades is None:
        return resultado
    u = unidades if isinstance(unidades, Unidades) else Unidades.de_dict(unidades)
    return formatear_resultado(resultado, u)


def pdf(resultado, ruta, meta=None, incluir=None, unidades=None, obj=None, estilo="figuras"):
    """incluir: conjunto de grupos de tablas a incluir (None = todas). obj: el caso calculado (para el perfil de qz).
    estilo: 'figuras' = memoria con tarjetas, ecuaciones, figuras explicadas y trayectoria de cargas; 'simple' = la anterior."""
    if estilo != "simple":
        from .memoria import Memoria
        rf = _preparar(resultado, unidades)
        return Memoria(resultado, rf, meta, obj).generar(ruta, incluir)
    resultado = _preparar(resultado, unidades)
    doc = PDF(titulo=f"MDOC CFE Viento 2020 – {resultado.titulo}", pie=PIE)
    doc.y -= 6
    doc.texto(doc.m, doc.y - 14, "MEMORIA DE CÁLCULO POR VIENTO", 16, True, "#1f4e79")
    doc.y -= 34
    doc.texto(doc.m, doc.y, resultado.titulo, 11.5, True)
    doc.y -= 8
    doc.pares(_encabezado_proyecto(meta))
    doc.pares([("Unidades", f"presiones {resultado.unidades.nombre('P')}, cargas lineales {resultado.unidades.W}, "
                            f"fuerzas {resultado.unidades.F}, momentos {resultado.unidades.M}", "")])
    doc.titulo_seccion("1. Datos de la estructura")
    doc.pares(resultado.datos)
    doc.titulo_seccion("2. Velocidad de diseño y presión dinámica de base")
    doc.pasos(resultado.pasos)
    if resultado.advertencias:
        doc.titulo_seccion("Advertencias")
        for a in resultado.advertencias:
            doc.parrafo("• " + a, 9, color="#9a6700")
    figs = figuras.de_resultado(resultado)
    if figs:
        doc.titulo_seccion("Figuras del manual")
        for f, t in figs:
            doc.imagen(f, t + " (MDOC CFE 2020)")
    dirs = diagramas.direcciones(resultado)
    if resultado.dibujo:
        doc.titulo_seccion("3. Diagramas de presiones")
        for th in (dirs or [None]):
            doc.diagrama(diagramas.generar(resultado, th))
    doc.titulo_seccion("4. Presiones y fuerzas de diseño")
    for t in resultado.tablas:
        if incluir and t.grupo not in incluir:
            continue
        doc.tabla(t.columnas, t.filas, titulo=t.titulo, nota=t.nota)
    if resultado.patrones:
        doc.titulo_seccion("5. Casos de carga para el modelo estructural")
        doc.pares([(p.nombre, p.descripcion, "") for p in resultado.patrones])
    doc.guardar(ruta)
    return ruta


CSS = """
body{font-family:'Segoe UI',Arial,sans-serif;margin:32px auto;max-width:1100px;color:#24292f}
h1{color:#1f4e79;margin-bottom:0} h2{color:#1f4e79;border-bottom:2px solid #1f4e79;padding-bottom:4px;margin-top:32px}
h3{margin-bottom:6px} table{border-collapse:collapse;width:100%;font-size:12px;margin-bottom:6px}
th{background:#1f4e79;color:#fff;padding:5px;text-align:left} td{padding:4px 5px;border-bottom:1px solid #d0d7de}
tr:nth-child(even) td{background:#f6f8fa} .ref{color:#57606a;font-size:11px} .nota{color:#57606a;font-size:11px}
.adv{background:#fff8c5;border:1px solid #d4a72c;padding:8px;border-radius:6px}
@media print{body{margin:0;max-width:none} h2{page-break-after:avoid} table{page-break-inside:auto}}
"""


def html_(resultado, ruta, meta=None, unidades=None):
    resultado = _preparar(resultado, unidades)
    e = html.escape
    out = [f"<!DOCTYPE html><html lang='es'><head><meta charset='utf-8'><title>{e(resultado.titulo)}</title>"
           f"<style>{CSS}</style></head><body>",
           "<h1>Memoria de cálculo por viento</h1>", f"<p><b>{e(resultado.titulo)}</b></p>", "<table>"]
    for c, v, _ in _encabezado_proyecto(meta):
        out.append(f"<tr><td>{e(c)}</td><td><b>{e(str(v))}</b></td></tr>")
    uu = resultado.unidades
    out.append(f"<tr><td>Unidades</td><td><b>{e(uu.nombre('P'))}, {e(uu.W)}, {e(uu.F)}, {e(uu.M)}</b></td></tr>")
    out.append("</table><h2>1. Datos de la estructura</h2><table>")
    for c, v, r in resultado.datos:
        out.append(f"<tr><td>{e(c)}</td><td><b>{e(str(v))}</b></td><td class='ref'>{e(r)}</td></tr>")
    out.append("</table><h2>2. Velocidad de diseño y presión dinámica de base</h2><table>")
    for t, r in resultado.pasos:
        out.append(f"<tr><td>{e(t)}</td><td class='ref'>{e(r)}</td></tr>")
    out.append("</table>")
    if resultado.advertencias:
        out.append("<div class='adv'>" + "<br>".join(e(a) for a in resultado.advertencias) + "</div>")
    for f, t in figuras.de_resultado(resultado):
        b64 = base64.b64encode(open(f, "rb").read()).decode()
        out.append(f"<figure style='text-align:center'><img src='data:image/jpeg;base64,{b64}' style='max-width:100%;"
                   f"max-height:420px'><figcaption class='nota'>{e(t)} (MDOC CFE 2020)</figcaption></figure>")
    if resultado.dibujo:
        out.append("<h2>3. Diagramas de presiones</h2>")
        for th in (diagramas.direcciones(resultado) or [None]):
            out.append(diagramas.a_svg(diagramas.generar(resultado, th)))
    out.append("<h2>4. Presiones y fuerzas de diseño</h2>")
    for t in resultado.tablas:
        out.append(f"<h3>{e(t.titulo)}</h3><table><tr>" + "".join(f"<th>{e(c)}</th>" for c in t.columnas) + "</tr>")
        for f in t.filas:
            out.append("<tr>" + "".join(f"<td>{e(str(v))}</td>" for v in f) + "</tr>")
        out.append("</table>")
        if t.nota:
            out.append(f"<p class='nota'>{e(t.nota)}</p>")
    if resultado.patrones:
        out.append("<h2>5. Casos de carga para el modelo estructural</h2><table>")
        for p in resultado.patrones:
            out.append(f"<tr><td><b>{e(p.nombre)}</b></td><td>{e(p.descripcion)}</td></tr>")
        out.append("</table>")
    out.append(f"<p class='nota'>{e(PIE)}</p></body></html>")
    with open(ruta, "w", encoding="utf-8") as f:
        f.write("\n".join(out))
    return ruta
