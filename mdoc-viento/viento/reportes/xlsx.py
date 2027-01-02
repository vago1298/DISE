"""Escritor mínimo de archivos .xlsx (Office Open XML) con la biblioteca estándar."""
import re
import zipfile
from xml.sax.saxutils import escape

_NUM = re.compile(r"^-?\d+(\.\d+)?$")


def _col(n):
    s = ""
    n += 1
    while n:
        n, r = divmod(n - 1, 26)
        s = chr(65 + r) + s
    return s


def _nombre_hoja(t, usados):
    base = re.sub(r"[\[\]\*\?/\\:]", "", t)[:28] or "Hoja"
    nombre, k = base, 2
    while nombre in usados:
        nombre = f"{base[:25]}_{k}"
        k += 1
    usados.add(nombre)
    return nombre


def escribir(ruta, hojas):
    """hojas: lista de (nombre, filas) con filas = lista de listas; la fila marcada
    con el prefijo '##' en la primera celda se escribe en negritas (encabezado)."""
    usados = set()
    nombres = [_nombre_hoja(n, usados) for n, _ in hojas]
    with zipfile.ZipFile(ruta, "w", zipfile.ZIP_DEFLATED) as z:
        z.writestr("[Content_Types].xml",
                   '<?xml version="1.0" encoding="UTF-8" standalone="yes"?>'
                   '<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">'
                   '<Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>'
                   '<Default Extension="xml" ContentType="application/xml"/>'
                   '<Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>'
                   '<Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/>'
                   + "".join(f'<Override PartName="/xl/worksheets/sheet{i + 1}.xml" '
                             'ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>'
                             for i in range(len(hojas))) + "</Types>")
        z.writestr("_rels/.rels",
                   '<?xml version="1.0" encoding="UTF-8" standalone="yes"?>'
                   '<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">'
                   '<Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/>'
                   '</Relationships>')
        z.writestr("xl/workbook.xml",
                   '<?xml version="1.0" encoding="UTF-8" standalone="yes"?>'
                   '<workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" '
                   'xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><sheets>'
                   + "".join(f'<sheet name="{escape(n)}" sheetId="{i + 1}" r:id="rId{i + 1}"/>' for i, n in enumerate(nombres))
                   + "</sheets></workbook>")
        z.writestr("xl/_rels/workbook.xml.rels",
                   '<?xml version="1.0" encoding="UTF-8" standalone="yes"?>'
                   '<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">'
                   + "".join(f'<Relationship Id="rId{i + 1}" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet{i + 1}.xml"/>'
                             for i in range(len(hojas)))
                   + f'<Relationship Id="rId{len(hojas) + 1}" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/>'
                   "</Relationships>")
        z.writestr("xl/styles.xml",
                   '<?xml version="1.0" encoding="UTF-8" standalone="yes"?>'
                   '<styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">'
                   '<fonts count="2"><font><sz val="10"/><name val="Calibri"/></font>'
                   '<font><b/><sz val="10"/><color rgb="FFFFFFFF"/><name val="Calibri"/></font></fonts>'
                   '<fills count="3"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="gray125"/></fill>'
                   '<fill><patternFill patternType="solid"><fgColor rgb="FF1F4E79"/></patternFill></fill></fills>'
                   '<borders count="1"><border/></borders><cellStyleXfs count="1"><xf/></cellStyleXfs>'
                   '<cellXfs count="2"><xf fontId="0" fillId="0" borderId="0"/>'
                   '<xf fontId="1" fillId="2" borderId="0" applyFont="1" applyFill="1"/></cellXfs></styleSheet>')
        for i, (_, filas) in enumerate(hojas):
            filas_xml = []
            anchos = {}
            for r, fila in enumerate(filas):
                negrita = bool(fila) and isinstance(fila[0], str) and fila[0].startswith("##")
                celdas = []
                for c, v in enumerate(fila):
                    if v is None or v == "":
                        continue
                    ref = f"{_col(c)}{r + 1}"
                    st = ' s="1"' if negrita else ""
                    if isinstance(v, str) and negrita and c == 0:
                        v = v[2:]
                    txt = str(v)
                    anchos[c] = max(anchos.get(c, 8), min(len(txt) + 2, 60))
                    if isinstance(v, (int, float)) and not isinstance(v, bool):
                        celdas.append(f'<c r="{ref}"{st}><v>{v}</v></c>')
                    else:
                        celdas.append(f'<c r="{ref}" t="inlineStr"{st}><is><t xml:space="preserve">{escape(txt)}</t></is></c>')
                filas_xml.append(f'<row r="{r + 1}">{"".join(celdas)}</row>')
            cols = "".join(f'<col min="{c + 1}" max="{c + 1}" width="{w}" customWidth="1"/>' for c, w in sorted(anchos.items()))
            z.writestr(f"xl/worksheets/sheet{i + 1}.xml",
                       '<?xml version="1.0" encoding="UTF-8" standalone="yes"?>'
                       '<worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">'
                       + (f"<cols>{cols}</cols>" if cols else "")
                       + f'<sheetData>{"".join(filas_xml)}</sheetData></worksheet>')


def exportar_resultado(ruta, resultado, unidades=None):
    from ..unidades import Unidades, formatear_resultado
    if getattr(resultado, "unidades", None) is None or unidades is not None:
        u = unidades if isinstance(unidades, Unidades) else Unidades.de_dict(unidades)
        resultado = formatear_resultado(resultado, u)
    hojas = []
    res = [["##" + resultado.titulo], []]
    res += [["##Dato", "Valor", "Referencia"]] + [list(d) for d in resultado.datos] + [[]]
    res += [["##Memoria de cálculo", "Referencia"]] + [list(p) for p in resultado.pasos]
    if resultado.advertencias:
        res += [[], ["##Advertencias"]] + [[a] for a in resultado.advertencias]
    hojas.append(("Resumen", res))
    for t in resultado.tablas:
        filas = [["##" + t.titulo], ["##" + t.columnas[0]] + t.columnas[1:]]
        filas += [[_numero(v) for v in f] for f in (getattr(t, "filas_num", None) or t.filas)]
        if t.nota:
            filas += [[], ["Nota: " + t.nota]]
        hojas.append((t.titulo.split(" – ")[0][:14] + " " + t.titulo.split("θ = ")[-1][:6] if "θ" in t.titulo else t.titulo,
                      filas))
    escribir(ruta, hojas)


def _numero(v):
    if isinstance(v, str):
        s = v.replace(" ", "")
        if _NUM.match(s):
            return float(s)
    return v
