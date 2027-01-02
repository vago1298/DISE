#!/usr/bin/env python3
"""
Arma «6. Cadenas y Castillos.xlsm» con FORMATO VERTICAL (carta, retrato) para la memoria.

El libro de la empresa tenia la tabla en un solo renglon por elemento con 25 columnas (C:AA):
pegada en la memoria se reducia a la mitad y no se leia. Aqui se vuelve a armar la misma hoja
en dos tablas, una debajo de la otra, que caben a lo ancho de la pagina de la memoria
(17.8 cm utiles = 504 pt) a tamano real, sin reducir:

  1. GEOMETRIA Y ACERO LONGITUDINAL: ID, t, h, r, f'c, As min, varillas (dos diametros),
     As real y sus revisiones (As min y 4 varillas, NTC-M 6.2.2.2).
  2. REFUERZO TRANSVERSAL Y REVISION: el ID (se repite solo), estribo, d, As min y real del
     estribo, separacion s, s en extremos, longitud de extremos y las revisiones de estribos
     (6.2.2.3), dimensiones minimas (6.2.1.1 b) y f'c (6.2.1.3.1).

Sin notas al pie (la empresa no las quiere). Cada tabla es un area de impresion propia: en la memoria sale cada una como imagen al 100 %
(la mas alta mide unos 510 pt, cabe en los 615 pt de la hoja) y en Excel cada una en su hoja.
Los datos se capturan en la tabla 1 (y el estribo en la 2); lo demas son formulas, las mismas
del libro. Los renglones sin ID van en blanco y sus formulas no muestran nada, asi la memoria no
lleva renglones a medias.

Se toman del libro de la empresa los datos de cada renglon (ID, t, h, r, f'c, varillas,
estribo), los fy y los dibujos (las dos formulas y el croquis de la seccion), que se acomodan
en el encabezado nuevo. Se escriben tambien los resultados de las formulas, para que el libro
se lea bien sin abrirlo en Excel, y se pide a Excel recalcular todo al abrirlo.

Trabaja sobre el XML del libro (sin Excel ni librerias).

Lleva macros (es .xlsm) y sus botones, a la derecha de las tablas (fuera de lo que se
imprime): «Agregar K», «Agregar CC», «Agregar CD», «Agregar CI» y «Quitar renglones en
blanco». El codigo esta en tools/vba/Castillos.bas; CadLink dibuja los mismos botones en su
vista de la hoja y corre las mismas macros.

Uso: python3 tools/formato_cadenas_castillos.py ORIGEN.xlsx DESTINO.xlsm
"""
import html
import os
import re
import sys
import zipfile

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import vba_proyecto  # noqa: E402

ORIGEN, DESTINO = sys.argv[1], sys.argv[2]
HOJA = 'Cadenas y Castillos'

zin = zipfile.ZipFile(ORIGEN)
partes = {n: zin.read(n) for n in zin.namelist()}


def leer(n):
    return partes[n].decode('utf-8')


# ---------------------------------------------------------------- lo que trae el libro
ss_xml = leer('xl/sharedStrings.xml')
comunes = [html.unescape(''.join(re.findall(r'<t[^>]*>([^<]*)</t>', si)))
           for si in re.findall(r'<si>(.*?)</si>', ss_xml, re.S)]
hoja_xml = leer('xl/worksheets/sheet1.xml')

valores = {}
for c in re.finditer(r'<c r="([A-Z]+)(\d+)"([^>]*?)(?:/>|>(.*?)</c>)', hoja_xml, re.S):
    col, fila, attr, inner = c.group(1), int(c.group(2)), c.group(3), c.group(4) or ''
    v = re.search(r'<v>(.*?)</v>', inner, re.S)
    if not v:
        continue
    t = re.search(r't="(\w+)"', attr)
    val = v.group(1)
    if t and t.group(1) == 's':
        val = comunes[int(val)]
    elif t and t.group(1) in ('str', 'inlineStr'):
        val = html.unescape(val)
    else:
        try:
            val = float(val)
        except ValueError:
            pass
    valores[(col, fila)] = val


def buscar(texto):
    """La celda (col, fila) cuyo texto normalizado empieza con «texto»."""
    for (col, fila), v in sorted(valores.items(), key=lambda kv: (kv[0][1], len(kv[0][0]), kv[0][0])):
        if isinstance(v, str) and v.strip().lower().replace(' ', '').startswith(texto):
            return col, fila
    return None


# Los encabezados se buscan por su texto (el libro de la empresa puede moverse).
id_col, fila_enc = buscar('id')
enc = {}
for (col, fila), v in valores.items():
    if fila == fila_enc and isinstance(v, str):
        enc.setdefault(v.strip().lower().replace(' ', ''), []).append(col)


def col_num(col):
    n = 0
    for ch in col:
        n = n * 26 + ord(ch) - 64
    return n


def col_letra(n):
    s = ''
    while n:
        n, r = divmod(n - 1, 26)
        s = chr(65 + r) + s
    return s


def columna(*nombres):
    for n in nombres:
        for k, cols in enc.items():
            if k.startswith(n):
                return sorted(cols, key=col_num)
    raise SystemExit('No encontre la columna «%s» en el libro de origen' % nombres[0])


c_t, c_h, c_r = columna('t(cm)')[0], columna('h(cm)')[0], columna('r(cm)')[0]
c_fc = columna("f'c")[0]
c_cant = columna('cantidaddevarillas')
c_var = columna('varn')
c_est = columna('#varest')[0]

# Los fy: el numero que esta encima de «ACERO LONGITUDINAL» y de «ESTRIBOS».
fy, fyt = 4200.0, 2530.0
for (col, fila), v in valores.items():
    if fila < fila_enc and isinstance(v, float):
        if col_num(col) < col_num(c_est):
            fy = v
        else:
            fyt = v


def num(v):
    try:
        return float(v)
    except (TypeError, ValueError):
        return None


filas_origen = []
f = fila_enc + 1
while f < fila_enc + 60:
    idv = valores.get((id_col, f))
    if idv is None and all((c, f) not in valores for c in (c_t, c_h, c_cant[0])):
        break
    filas_origen.append(dict(
        id=str(idv).strip() if idv is not None else '',
        t=num(valores.get((c_t, f))), h=num(valores.get((c_h, f))), r=num(valores.get((c_r, f))),
        fc=num(valores.get((c_fc, f))),
        n1=num(valores.get((c_cant[0], f))), v1=num(valores.get((c_var[0], f))),
        n2=num(valores.get((c_cant[1], f))) if len(c_cant) > 1 else 0.0,
        v2=num(valores.get((c_var[1], f))) if len(c_var) > 1 else 2.0,
        est=num(valores.get((c_est, f)))))
    f += 1

N = max(20, len(filas_origen))
VACIO = dict(id='', t=None, h=None, r=None, fc=None, n1=None, v1=None, n2=None, v2=None, est=None)
# Los renglones sin ID quedan en blanco (sin los datos por omision del libro): en la memoria
# no salen renglones a medias, ni con Excel ni en la vista sin Excel.
filas_origen = [d if d['id'] else dict(VACIO) for d in filas_origen]
while len(filas_origen) < N:
    filas_origen.append(dict(VACIO))

# Tabla de varillas (No., diametro cm, diametro plg, area cm2, peso kg/m, perimetro cm).
VARILLAS = [
    (2, 0.64, 0.25, 0.32, 0.251, 2.01),
    (2.5, 0.79, 5 / 16, 0.49, 0.384, 2.48),
    (3, 0.95, 3 / 8, 0.71, 0.557, 2.98),
    (4, 1.27, 0.5, 1.27, 0.996, 3.99),
    (5, 1.59, 5 / 8, 1.99, 1.56, 5.0),
    (6, 1.9, 0.75, 2.87, 2.25, 6.0),
    (8, 2.54, 1.0, 5.07, 3.975, 7.98),
    (10, 3.18, 1.25, 7.94, 6.225, 9.99),
    (11, 3.49, 1.375, 9.57, 7.503, 10.96),
    (12, 3.81, 1.5, 11.4, 8.938, 11.97),
]
AREA = {v[0]: v[3] for v in VARILLAS}

# ---------------------------------------------------------------- estilos
fuentes, rellenos, bordes, xfs = [], ['<fill><patternFill patternType="none"/></fill>',
                                      '<fill><patternFill patternType="gray125"/></fill>'], [], []
FORMATOS = {'0.00': 164, '"#"General': 165, '0': 1, 'General': 0, '0.0##': 166, '0.000': 167}
AZUL_TITULO = '1F3864'
AZUL_DATO = '0070C0'
CLARO = 'D9E1F2'
GRIS_LINEA = '8EA9C1'


def indice(lista, xml):
    if xml not in lista:
        lista.append(xml)
    return lista.index(xml)


def fuente(sz=8, b=False, i=False, color='000000'):
    return indice(fuentes, '<font>%s%s<sz val="%s"/><color rgb="FF%s"/><name val="Arial"/><family val="2"/></font>'
                  % ('<b/>' if b else '', '<i/>' if i else '', sz, color))


def relleno(color=None):
    if not color:
        return 0
    return indice(rellenos, '<fill><patternFill patternType="solid"><fgColor rgb="FF%s"/><bgColor indexed="64"/></patternFill></fill>' % color)


def borde(l=None, r=None, t=None, b=None):
    def lado(nombre, est):
        if not est:
            return '<%s/>' % nombre
        estilo, color = est
        return '<%s style="%s"><color rgb="FF%s"/></%s>' % (nombre, estilo, color, nombre)
    return indice(bordes, '<border>%s%s%s%s<diagonal/></border>' % (lado('left', l), lado('right', r), lado('top', t), lado('bottom', b)))


bordes.append('<border><left/><right/><top/><bottom/><diagonal/></border>')
fuentes.append('<font><sz val="10"/><name val="Arial"/><family val="2"/></font>')
xfs.append('<xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0"/>')


def estilo(sz=8, b=False, i=False, color='000000', fondo=None, borde_=None, fmt='General',
           h='center', v='center', wrap=False, indent=0):
    f = fuente(sz, b, i, color)
    fi = relleno(fondo)
    bo = borde(*borde_) if borde_ else 0
    nf = FORMATOS[fmt]
    al = '<alignment horizontal="%s" vertical="%s"%s%s/>' % (h, v, ' wrapText="1"' if wrap else '',
                                                             ' indent="%d"' % indent if indent else '')
    x = ('<xf numFmtId="%d" fontId="%d" fillId="%d" borderId="%d" xfId="0" applyNumberFormat="1" applyFont="1" '
         'applyFill="1" applyBorder="1" applyAlignment="1">%s</xf>' % (nf, f, fi, bo, al))
    return indice(xfs, x)


FINO = ('thin', GRIS_LINEA)
MEDIO = ('medium', AZUL_TITULO)
CELDA = (FINO, FINO, FINO, FINO)

S_TITULO = estilo(13, True, color='FFFFFF', fondo=AZUL_TITULO)
S_SUBTITULO = estilo(7.5, i=True, color='404040')
S_BARRA = estilo(8.5, True, color='FFFFFF', fondo=AZUL_TITULO, h='left', indent=1)
S_BARRA_DATOS = estilo(8, True, color=AZUL_TITULO, fondo=CLARO, h='left', indent=1, borde_=(None, None, None, MEDIO))
S_ETIQ = estilo(8, True, color='262626', h='right')
S_DATO_FY = estilo(9, True, color=AZUL_DATO, fmt='0', borde_=(None, None, None, FINO))
S_UNIDAD = estilo(8, color='404040', h='left')
S_PIE_FORMULA = estilo(7, i=True, color='404040')
S_ENC = estilo(7, True, color=AZUL_TITULO, fondo=CLARO, borde_=CELDA, wrap=True)
S_ID = estilo(8, True, borde_=CELDA)
S_ID_F = estilo(8, True, borde_=CELDA)
S_DATO = estilo(8, color=AZUL_DATO, borde_=CELDA)
S_DATO_VAR = estilo(8, color=AZUL_DATO, borde_=CELDA, fmt='"#"General')
S_CALC = estilo(8, borde_=CELDA)
S_CALC2 = estilo(8, borde_=CELDA, fmt='0.00')
S_CALC_VAR = estilo(8, borde_=CELDA, fmt='"#"General')
S_CUMPLE = estilo(7, True, borde_=CELDA)
S_NOTA_T = estilo(7.5, True, color=AZUL_TITULO, h='left')
S_NOTA = estilo(7, color='404040', h='left', v='top', wrap=True)
S_VAR_T = estilo(8, True, color='FFFFFF', fondo=AZUL_TITULO)
S_VAR_ENC = estilo(7, True, color=AZUL_TITULO, fondo=CLARO, borde_=CELDA, wrap=True)
S_VAR = estilo(8, borde_=CELDA, fmt='0.0##')
S_VAR_N = estilo(8, True, borde_=CELDA, fmt='"#"General')

# ---------------------------------------------------------------- la hoja
comun_idx = {}
lista_comun = []


def s_idx(texto):
    if texto not in comun_idx:
        comun_idx[texto] = len(lista_comun)
        lista_comun.append(texto)
    return comun_idx[texto]


celdas = {}          # (fila, col) -> xml
alto = {}            # fila -> pt
combinadas = []


def esc(s):
    return html.escape(str(s), quote=False)


def poner(ref_col, fila, estilo_, valor=None, formula=None):
    col = col_num(ref_col) if isinstance(ref_col, str) else ref_col
    r = '%s%d' % (col_letra(col), fila)
    if formula is not None:
        if isinstance(valor, str):
            x = '<c r="%s" s="%d" t="str"><f>%s</f><v>%s</v></c>' % (r, estilo_, esc(formula), esc(valor))
        elif valor is None:
            x = '<c r="%s" s="%d" t="str"><f>%s</f><v></v></c>' % (r, estilo_, esc(formula))
        else:
            x = '<c r="%s" s="%d"><f>%s</f><v>%s</v></c>' % (r, estilo_, esc(formula), repr(float(valor)))
    elif valor is None or valor == '':
        x = '<c r="%s" s="%d"/>' % (r, estilo_)
    elif isinstance(valor, str):
        x = '<c r="%s" s="%d" t="s"><v>%d</v></c>' % (r, estilo_, s_idx(valor))
    else:
        x = '<c r="%s" s="%d"><v>%s</v></c>' % (r, estilo_, repr(float(valor)) if float(valor) != int(valor) else int(valor))
    celdas[(fila, col)] = x


def combinar(c1, f1, c2, f2, estilo_):
    """Combina y pone el estilo en todas las celdas (asi el borde sale completo)."""
    for f in range(f1, f2 + 1):
        for c in range(col_num(c1), col_num(c2) + 1):
            if (f, c) not in celdas:
                poner(c, f, estilo_)
    combinadas.append('%s%d:%s%d' % (c1, f1, c2, f2))


# Anchos en pixeles (ancho Excel = px / 7). Suman 656 px = 492 pt, menos que los 504 pt
# utiles de la memoria: la imagen entra al 100 %.
ANCHOS_PX = {'A': 14, 'B': 56, 'C': 44, 'D': 44, 'E': 44, 'F': 48, 'G': 54, 'H': 48, 'I': 44,
             'J': 48, 'K': 44, 'L': 54, 'M': 64, 'N': 64, 'O': 21,
             'P': 49, 'Q': 56, 'R': 56, 'S': 56, 'T': 56, 'U': 63}

# --- encabezado
alto[1] = 6
poner('B', 2, S_TITULO, 'DISEÑO DE CADENAS Y CASTILLOS')
combinar('B', 2, 'N', 2, S_TITULO)
alto[2] = 24
poner('B', 3, S_SUBTITULO, 'Normas Técnicas Complementarias para Diseño y Construcción de Estructuras de '
                           'Mampostería 2023, capítulo 6.2 (castillos y dalas)')
combinar('B', 3, 'N', 3, S_SUBTITULO)
alto[3] = 14
alto[4] = 5
poner('B', 5, S_BARRA_DATOS, 'DATOS Y EXPRESIONES DE DISEÑO')
combinar('B', 5, 'N', 5, S_BARRA_DATOS)
alto[5] = 15
alto[6] = 17
poner('B', 6, S_ETIQ, 'fy varillas =')
combinar('B', 6, 'D', 6, S_ETIQ)
poner('E', 6, S_DATO_FY, fy)
poner('F', 6, S_UNIDAD, 'kg/cm²')
poner('J', 6, S_ETIQ, 'fy alambrón =')
combinar('J', 6, 'K', 6, S_ETIQ)
poner('L', 6, S_DATO_FY, fyt)
poner('M', 6, S_UNIDAD, 'kg/cm²')
for f in range(7, 11):
    alto[f] = 14.25
poner('B', 11, S_PIE_FORMULA, 'Acero longitudinal mínimo, ec. 6.2.3.2')
combinar('B', 11, 'F', 11, S_PIE_FORMULA)
poner('J', 11, S_PIE_FORMULA, 'Acero transversal mínimo, ec. 6.2.3.3')
combinar('J', 11, 'N', 11, S_PIE_FORMULA)
alto[11] = 12
alto[12] = 6

FY, FYT = '$E$6', '$L$6'
VAR = '$P$15:$U$24'
LISTA_VAR = '$P$15:$P$24'

# --- tabla 1
T1_BARRA, T1_ENC = 13, 14
T1 = T1_ENC + 1
poner('B', T1_BARRA, S_BARRA, '1. GEOMETRÍA Y ACERO LONGITUDINAL')
combinar('B', T1_BARRA, 'N', T1_BARRA, S_BARRA)
alto[T1_BARRA] = 16
enc1 = ['ID', 't (cm)', 'h (cm)', 'r (cm)', "f'c (kg/cm²)", 'As mín (cm²)', 'Cantidad de Varillas (1)', 'Var N°',
        'Cantidad de Varillas (2)', 'Var N°', 'As real (cm²)', '¿Cumple? As mín. (6.2.2.2)',
        '¿Cumple? Mín. 4 varillas (6.2.2.2)']
for i, t in enumerate(enc1):
    poner(2 + i, T1_ENC, S_ENC, t)
alto[T1_ENC] = 38

# --- tabla 2
T2_BARRA = T1 + N + 1
T2_ENC = T2_BARRA + 1
T2 = T2_ENC + 1
poner('B', T2_BARRA, S_BARRA, '2. REFUERZO TRANSVERSAL Y REVISIÓN NTC-MAMPOSTERÍA 2023')
combinar('B', T2_BARRA, 'N', T2_BARRA, S_BARRA)
alto[T2_BARRA] = 16
alto[T2_BARRA - 1] = 8
enc2 = [('B', 'ID'), ('C', '# Var Est'), ('D', 'd (cm)'), ('E', 'As mín (cm²)'), ('F', 'As real (cm²)'),
        ('G', 's (cm)'), ('H', 's extremos (cm) hc/2'), ('I', 'Long. extremos (cm)'),
        ('J', '¿Cumple? Estribos (6.2.2.3)'), ('L', '¿Cumple? Dimensiones mín. (6.2.1.1)'),
        ('N', "¿Cumple? f'c ≥ 200 (6.2.1.3)")]
for col, t in enc2:
    poner(col, T2_ENC, S_ENC, t)
combinar('J', T2_ENC, 'K', T2_ENC, S_ENC)
combinar('L', T2_ENC, 'M', T2_ENC, S_ENC)
alto[T2_ENC] = 38


def r2(x):
    return round(x + 1e-12, 10)


for k, d in enumerate(filas_origen[:N]):
    a, b = T1 + k, T2 + k
    alto[a] = alto[b] = 14.25
    hay = d['id'] != ''
    medidas = hay and d['t'] and d['h']

    poner('B', a, S_ID, d['id'] or None)
    for col, clave, est in (('C', 't', S_DATO), ('D', 'h', S_DATO), ('E', 'r', S_DATO), ('F', 'fc', S_DATO),
                            ('H', 'n1', S_DATO), ('I', 'v1', S_DATO_VAR), ('J', 'n2', S_DATO), ('K', 'v2', S_DATO_VAR)):
        poner(col, a, est, d[clave])

    asmin = 0.2 * (d['fc'] or 0) / fy * d['t'] * d['h'] if medidas else ''
    poner('G', a, S_CALC2, asmin,
          'IF(OR($B{0}="",C{0}="",D{0}=""),"",0.2*(F{0}/{1})*C{0}*D{0})'.format(a, FY))
    asreal = ((d['n1'] or 0) * AREA.get(d['v1'], 0) + (d['n2'] or 0) * AREA.get(d['v2'], 0)) if hay else ''
    poner('L', a, S_CALC2, asreal,
          'IF($B{0}="","",H{0}*IFERROR(VLOOKUP(I{0},{1},4,FALSE),0)+J{0}*IFERROR(VLOOKUP(K{0},{1},4,FALSE),0))'
          .format(a, VAR))
    poner('M', a, S_CUMPLE, ('CUMPLE' if asreal >= asmin - 1e-9 else 'NO CUMPLE') if medidas else '',
          'IF(G{0}="","",IF(L{0}>=G{0},"CUMPLE","NO CUMPLE"))'.format(a))
    poner('N', a, S_CUMPLE, ('CUMPLE' if (d['n1'] or 0) + (d['n2'] or 0) >= 4 else 'NO CUMPLE') if medidas else '',
          'IF(G{0}="","",IF(H{0}+J{0}>=4,"CUMPLE","NO CUMPLE"))'.format(a))

    # Tabla 2: el ID y las medidas vienen de la tabla 1, renglon por renglon.
    poner('B', b, S_ID_F, d['id'], 'IF($B{0}="","",$B{0})'.format(a))
    poner('C', b, S_DATO_VAR, d['est'])
    poner('D', b, S_CALC, r2(d['h'] - (d['r'] or 0)) if medidas else '',
          'IF(OR($B{1}="",D{0}=""),"",D{0}-E{0})'.format(a, b))
    s = min(20.0, 1.5 * d['t']) if medidas else ''
    poner('G', b, S_CALC, r2(s) if medidas else '', 'IF(OR($B{1}="",C{0}=""),"",MIN(20,1.5*C{0}))'.format(a, b))
    asc = 1000 * s / (fyt * d['h']) if medidas else ''
    poner('E', b, S_CALC2, asc, 'IF(OR($B{1}="",D{0}="",G{1}=""),"",1000*G{1}/({2}*D{0}))'.format(a, b, FYT))
    ascr = 2 * AREA.get(d['est'], 0) if hay else ''
    poner('F', b, S_CALC2, ascr, 'IF($B{0}="","",2*IFERROR(VLOOKUP(C{0},{1},4,FALSE),0))'.format(b, VAR))
    poner('H', b, S_CALC, r2(min(s, d['h'] / 2)) if medidas else '', 'IF(G{1}="","",MIN(G{1},D{0}/2))'.format(a, b))
    poner('I', b, S_CALC, r2(max(2 * d['h'], 40)) if medidas else '', 'IF(G{1}="","",MAX(2*D{0},40))'.format(a, b))
    poner('J', b, S_CUMPLE, ('CUMPLE' if ascr >= asc - 1e-9 else 'NO CUMPLE') if medidas else '',
          'IF(E{0}="","",IF(F{0}>=E{0},"CUMPLE","NO CUMPLE"))'.format(b))
    combinar('J', b, 'K', b, S_CUMPLE)
    poner('L', b, S_CUMPLE, ('CUMPLE' if d['t'] >= 12 and d['h'] >= 15 else 'NO CUMPLE') if medidas else '',
          'IF(OR($B{1}="",C{0}="",D{0}=""),"",IF(AND(C{0}>=12,D{0}>=15),"CUMPLE","NO CUMPLE"))'.format(a, b))
    combinar('L', b, 'M', b, S_CUMPLE)
    poner('N', b, S_CUMPLE, ('CUMPLE' if (d['fc'] or 0) >= 200 else 'NO CUMPLE') if medidas else '',
          'IF(OR($B{1}="",C{0}="",D{0}=""),"",IF(F{0}>=200,"CUMPLE","NO CUMPLE"))'.format(a, b))

FIN1 = T1 + N - 1
FIN2 = T2 + N - 1

# Sin notas al pie: la empresa no las quiere en la memoria.
FIN_NOTAS = FIN2

# --- tabla de varillas (fuera del area de impresion)
poner('P', T1_BARRA, S_VAR_T, 'TABLA DE VARILLAS')
combinar('P', T1_BARRA, 'U', T1_BARRA, S_VAR_T)
for i, t in enumerate(['No. de varilla', 'Diámetro (cm)', 'Diámetro (plg)', 'Área (cm²)', 'Peso (kg/m)', 'Perímetro (cm)']):
    poner(16 + i, T1_ENC, S_VAR_ENC, t)
for k, v in enumerate(VARILLAS):
    f = T1_ENC + 1 + k
    poner('P', f, S_VAR_N, v[0])
    for i, x in enumerate(v[1:]):
        poner(17 + i, f, S_VAR, x)

# ---------------------------------------------------------------- dibujos del encabezado
dib = leer('xl/drawings/drawing1.xml')
anclas = re.findall(r'<xdr:(?:oneCellAnchor|twoCellAnchor|absoluteAnchor)[^>]*>.*?</xdr:(?:oneCellAnchor|twoCellAnchor|absoluteAnchor)>', dib, re.S)
cabeza = dib[:dib.index(anclas[0])]
cola = '</xdr:wsDr>'

EMU_PX = 9525
EMU_PT = 12700


def x_col(col):
    """Distancia en EMU desde el borde de la columna A hasta el inicio de «col»."""
    return sum(ANCHOS_PX[col_letra(c)] for c in range(1, col_num(col))) * EMU_PX


def ancla(col, x_rel, fila, y_rel, cx, cy, cuerpo):
    """oneCellAnchor en col/fila (0-based por Excel) con su desplazamiento, del tamano cx x cy."""
    c = col_num(col)
    off = x_rel
    while off >= ANCHOS_PX[col_letra(c)] * EMU_PX:
        off -= ANCHOS_PX[col_letra(c)] * EMU_PX
        c += 1
    return ('<xdr:oneCellAnchor><xdr:from><xdr:col>%d</xdr:col><xdr:colOff>%d</xdr:colOff><xdr:row>%d</xdr:row>'
            '<xdr:rowOff>%d</xdr:rowOff></xdr:from><xdr:ext cx="%d" cy="%d"/>%s<xdr:clientData/></xdr:oneCellAnchor>'
            % (c - 1, off, fila - 1, y_rel, cx, cy, cuerpo))


def cuerpo_de(a):
    m = re.search(r'(?:</xdr:to>|<xdr:ext [^>]*/>)(.*)<xdr:clientData', a, re.S)
    return m.group(1)


def textos(a):
    return ''.join(re.findall(r'<a:t>([^<]*)</a:t>', a))


formula_long = next(a for a in anclas if '0.2' in textos(a))
formula_est = next(a for a in anclas if '1000' in textos(a))
croquis = next(a for a in anclas if '<xdr:grpSp>' in a)

ESCALA = 11 / 14.0
nuevas = []
for a, col, x_rel in ((formula_long, 'B', 6 * EMU_PX), (formula_est, 'J', 6 * EMU_PX)):
    cuerpo = cuerpo_de(a).replace('sz="1400"', 'sz="1100"')
    cx = int(1771650 * ESCALA)
    cy = int(457200 * ESCALA)
    cuerpo = re.sub(r'<a:ext cx="\d+" cy="\d+"/>', '<a:ext cx="%d" cy="%d"/>' % (cx, cy), cuerpo)
    nuevas.append(ancla(col, x_rel, 8, 2 * EMU_PT, cx, cy, cuerpo))

# El croquis: con su proporcion (chExt) y centrado entre las dos formulas (columnas G:I).
cuerpo = cuerpo_de(croquis)
che = re.search(r'<a:chExt cx="(\d+)" cy="(\d+)"/>', cuerpo)
cy = int(62 * EMU_PT)
cx = int(cy * int(che.group(1)) / int(che.group(2)))
x0 = x_col('G') + ((ANCHOS_PX['G'] + ANCHOS_PX['H'] + ANCHOS_PX['I']) * EMU_PX - cx) // 2
cuerpo = re.sub(r'(<xdr:grpSpPr[^>]*><a:xfrm><a:off x="\d+" y="\d+"/>)<a:ext cx="\d+" cy="\d+"/>',
                lambda m: m.group(1) + '<a:ext cx="%d" cy="%d"/>' % (cx, cy), cuerpo, count=1)
nuevas.append(ancla('A', x0, 6, 3 * EMU_PT, cx, cy, cuerpo))

# Los botones de las macros: a la derecha de las tablas, fuera del area de impresion (y no se
# imprimen). En dos columnas: P:R y S:U, renglones 5-6, 7-8 y 9-10 (el ultimo a lo ancho).
BOTONES = [
    ('AgregarK', 'Agregar K', 'P', 5, 'R', 6, AZUL_TITULO),
    ('AgregarCC', 'Agregar CC', 'S', 5, 'U', 6, AZUL_TITULO),
    ('AgregarCD', 'Agregar CD', 'P', 7, 'R', 8, AZUL_TITULO),
    ('AgregarCI', 'Agregar CI', 'S', 7, 'U', 8, AZUL_TITULO),
    ('QuitarRenglonesEnBlanco', 'Quitar renglones en blanco', 'P', 9, 'U', 10, 'C00000'),
]
MARGEN = 3 * EMU_PT
for k, (macro, texto, c1, f1, c2, f2, color) in enumerate(BOTONES):
    ancho = (x_col(col_letra(col_num(c2) + 1)) - x_col(c1)) - 2 * MARGEN
    nuevas.append(
        '<xdr:twoCellAnchor editAs="absolute">'
        '<xdr:from><xdr:col>%d</xdr:col><xdr:colOff>%d</xdr:colOff><xdr:row>%d</xdr:row><xdr:rowOff>%d</xdr:rowOff></xdr:from>'
        '<xdr:to><xdr:col>%d</xdr:col><xdr:colOff>%d</xdr:colOff><xdr:row>%d</xdr:row><xdr:rowOff>%d</xdr:rowOff></xdr:to>'
        '<xdr:sp macro="[0]!%s" textlink=""><xdr:nvSpPr><xdr:cNvPr id="%d" name="Boton %s"/><xdr:cNvSpPr/></xdr:nvSpPr>'
        '<xdr:spPr><a:xfrm><a:off x="%d" y="0"/><a:ext cx="%d" cy="%d"/></a:xfrm><a:prstGeom prst="roundRect"><a:avLst/></a:prstGeom>'
        '<a:solidFill><a:srgbClr val="%s"/></a:solidFill><a:ln w="9525"><a:solidFill><a:srgbClr val="%s"/></a:solidFill></a:ln></xdr:spPr>'
        '<xdr:txBody><a:bodyPr vertOverflow="clip" horzOverflow="clip" wrap="square" lIns="36000" tIns="0" rIns="36000" bIns="0" rtlCol="0" anchor="ctr"/>'
        '<a:lstStyle/><a:p><a:pPr algn="ctr"/><a:r><a:rPr lang="es-MX" sz="900" b="1"><a:solidFill><a:srgbClr val="FFFFFF"/></a:solidFill>'
        '<a:latin typeface="Arial"/></a:rPr><a:t>%s</a:t></a:r></a:p></xdr:txBody></xdr:sp><xdr:clientData fPrintsWithSheet="0"/></xdr:twoCellAnchor>'
        % (col_num(c1) - 1, MARGEN, f1 - 1, MARGEN, col_num(c2) - 1, ANCHOS_PX[c2] * EMU_PX - MARGEN, f2 - 1,
           int(alto[f2] * EMU_PT) - MARGEN, macro, 200 + k, texto, x_col(c1) + MARGEN, ancho,
           int((alto[f1] + alto[f2]) * EMU_PT) - 2 * MARGEN, color, color, esc(texto)))

partes['xl/drawings/drawing1.xml'] = (cabeza + ''.join(nuevas) + cola).encode('utf-8')

# ---------------------------------------------------------------- XML de la hoja
cols_xml = ''.join('<col min="%d" max="%d" width="%s" customWidth="1"/>' % (col_num(c), col_num(c), repr(px / 7.0))
                   for c, px in ANCHOS_PX.items())

filas_xml = []
for f in sorted(set([k[0] for k in celdas]) | set(alto)):
    cs = ''.join(celdas[(f, c)] for c in sorted(c for (ff, c) in celdas if ff == f))
    ht = ' ht="%s" customHeight="1"' % alto[f] if f in alto else ''
    filas_xml.append('<row r="%d"%s>%s</row>' % (f, ht, cs))

rango_t1 = 'B%d:N%d' % (T1, FIN1)
rango_t2 = 'B%d:N%d' % (T2, FIN2)
cf = []
prioridad = [1]


def regla(sqref, tipo_xml):
    cf.append('<conditionalFormatting sqref="%s">%s</conditionalFormatting>' % (sqref, tipo_xml))


def p():
    prioridad[0] += 1
    return prioridad[0] - 1


# NO CUMPLE antes que CUMPLE (que esta dentro de «NO CUMPLE»).
for rango, primera in (('M%d:N%d' % (T1, FIN1), 'M%d' % T1), ('J%d:N%d' % (T2, FIN2), 'J%d' % T2)):
    regla(rango,
          '<cfRule type="containsText" dxfId="1" priority="%d" stopIfTrue="1" operator="containsText" text="NO CUMPLE">'
          '<formula>NOT(ISERROR(SEARCH("NO CUMPLE",%s)))</formula></cfRule>'
          '<cfRule type="containsText" dxfId="0" priority="%d" operator="containsText" text="CUMPLE">'
          '<formula>NOT(ISERROR(SEARCH("CUMPLE",%s)))</formula></cfRule>' % (p(), primera, p(), primera))
# Los datos por omision de los renglones sin ID no se ven (ni en la memoria).
regla('C%d:K%d' % (T1, FIN1), '<cfRule type="expression" dxfId="2" priority="%d"><formula>$B%d=""</formula></cfRule>' % (p(), T1))
regla('C%d' % T2 + ':C%d' % FIN2, '<cfRule type="expression" dxfId="2" priority="%d"><formula>$B%d=""</formula></cfRule>' % (p(), T2))

validacion = ('<dataValidations count="1"><dataValidation type="list" allowBlank="1" showInputMessage="1" showErrorMessage="1" '
              'sqref="I{0}:I{1} K{0}:K{1} C{2}:C{3}"><formula1>{4}</formula1></dataValidation></dataValidations>'
              .format(T1, FIN1, T2, FIN2, LISTA_VAR))

hoja = ('<?xml version="1.0" encoding="UTF-8" standalone="yes"?>\n'
        '<worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" '
        'xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">'
        '<sheetPr codeName="Hoja1"><tabColor rgb="FF%s"/><pageSetUpPr fitToPage="1"/></sheetPr>' % AZUL_TITULO +
        '<dimension ref="B2:U%d"/>' % FIN_NOTAS +
        '<sheetViews><sheetView showGridLines="0" tabSelected="1" zoomScale="130" zoomScaleNormal="130" workbookViewId="0">'
        '<selection activeCell="B%d" sqref="B%d"/></sheetView></sheetViews>' % (T1, T1) +
        '<sheetFormatPr defaultRowHeight="12.75"/>'
        '<cols>%s</cols>' % cols_xml +
        '<sheetData>%s</sheetData>' % ''.join(filas_xml) +
        '<mergeCells count="%d">%s</mergeCells>' % (len(combinadas), ''.join('<mergeCell ref="%s"/>' % m for m in combinadas)) +
        ''.join(cf) + validacion +
        '<printOptions horizontalCentered="1"/>'
        '<pageMargins left="0.6" right="0.6" top="0.75" bottom="0.75" header="0.3" footer="0.3"/>'
        '<pageSetup paperSize="1" scale="100" fitToWidth="1" fitToHeight="0" orientation="portrait"/>'
        '<drawing r:id="rId2"/></worksheet>')
partes['xl/worksheets/sheet1.xml'] = hoja.encode('utf-8')

# Sin printerSettings: era de otra impresora y de la hoja vieja.
partes['xl/worksheets/_rels/sheet1.xml.rels'] = (
    '<?xml version="1.0" encoding="UTF-8" standalone="yes"?>\n'
    '<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">'
    '<Relationship Id="rId2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/drawing" '
    'Target="../drawings/drawing1.xml"/></Relationships>').encode('utf-8')
for n in [n for n in partes if n.startswith('xl/printerSettings/') or n == 'xl/calcChain.xml']:
    del partes[n]
ct = leer('[Content_Types].xml')
ct = re.sub(r'<Override PartName="/xl/calcChain.xml"[^>]*/>', '', ct)
ct = re.sub(r'<Override PartName="/xl/printerSettings/[^"]*"[^>]*/>', '', ct)
ct = re.sub(r'<Default Extension="bin"[^>]*/>', '', ct)
if 'Extension="emf"' in ct and not any(n.endswith('.emf') for n in partes):
    ct = re.sub(r'<Default Extension="emf"[^>]*/>', '', ct)
# Libro con macros: su tipo y el proyecto VBA.
ct = ct.replace('application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml',
                'application/vnd.ms-excel.sheet.macroEnabled.main+xml')
ct = ct.replace('<Default Extension="xml"', '<Default Extension="bin" ContentType="application/vnd.ms-office.vbaProject"/><Default Extension="xml"', 1)
partes['[Content_Types].xml'] = ct.encode('utf-8')
rels = leer('xl/_rels/workbook.xml.rels')
rels = re.sub(r'<Relationship [^>]*Target="calcChain.xml"[^>]*/>', '', rels)
rels = re.sub(r'<Relationship [^>]*Target="vbaProject.bin"[^>]*/>', '', rels)
rels = rels.replace('</Relationships>', '<Relationship Id="rIdVBA" Type="http://schemas.microsoft.com/office/2006/relationships/vbaProject" '
                                        'Target="vbaProject.bin"/></Relationships>')

def documento(nombre, base):
    return ('Attribute VB_Name = "%s"\n' % nombre + 'Attribute VB_Base = "0{%s}"\n' % base +
            'Attribute VB_GlobalNameSpace = False\nAttribute VB_Creatable = False\nAttribute VB_PredeclaredId = True\n'
            'Attribute VB_Exposed = True\nAttribute VB_TemplateDerived = False\nAttribute VB_Customizable = True\n')

codigo = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'vba', 'Castillos.bas'), encoding='utf-8').read()
modulos = [('ThisWorkbook', True, documento('ThisWorkbook', '00020819-0000-0000-C000-000000000046')),
           ('Hoja1', True, documento('Hoja1', '00020820-0000-0000-C000-000000000046')),
           ('Castillos', False, codigo)]
vba = vba_proyecto.armar(modulos)
# Se comprueba: se vuelve a leer y cada modulo da su mismo codigo.
leido = vba_proyecto.leer(vba)
for n, _, c in modulos:
    assert vba_proyecto.descomprimir(leido['VBA/' + n]) == c.replace('\r\n', '\n').replace('\n', '\r\n').encode('cp1252'), n
partes['xl/vbaProject.bin'] = vba
partes['xl/_rels/workbook.xml.rels'] = rels.encode('utf-8')

partes['xl/sharedStrings.xml'] = (
    '<?xml version="1.0" encoding="UTF-8" standalone="yes"?>\n'
    '<sst xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" count="%d" uniqueCount="%d">%s</sst>'
    % (len(lista_comun), len(lista_comun),
       ''.join('<si><t xml:space="preserve">%s</t></si>' % esc(t) for t in lista_comun))).encode('utf-8')

estilos = (
    '<?xml version="1.0" encoding="UTF-8" standalone="yes"?>\n'
    '<styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">'
    '<numFmts count="4"><numFmt numFmtId="164" formatCode="0.00"/><numFmt numFmtId="165" formatCode="&quot;#&quot;General"/>'
    '<numFmt numFmtId="166" formatCode="0.0##"/><numFmt numFmtId="167" formatCode="0.000"/></numFmts>'
    '<fonts count="%d">%s</fonts>' % (len(fuentes), ''.join(fuentes)) +
    '<fills count="%d">%s</fills>' % (len(rellenos), ''.join(rellenos)) +
    '<borders count="%d">%s</borders>' % (len(bordes), ''.join(bordes)) +
    '<cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs>'
    '<cellXfs count="%d">%s</cellXfs>' % (len(xfs), ''.join(xfs)) +
    '<cellStyles count="1"><cellStyle name="Normal" xfId="0" builtinId="0"/></cellStyles>'
    '<dxfs count="3">'
    '<dxf><font><b/><color rgb="FF006100"/></font><fill><patternFill><bgColor rgb="FFC6EFCE"/></patternFill></fill></dxf>'
    '<dxf><font><b/><color rgb="FF9C0006"/></font><fill><patternFill><bgColor rgb="FFFFC7CE"/></patternFill></fill></dxf>'
    '<dxf><font><color rgb="FFFFFFFF"/></font></dxf>'
    '</dxfs><tableStyles count="0" defaultTableStyle="TableStyleMedium2" defaultPivotStyle="PivotStyleLight16"/></styleSheet>')
partes['xl/styles.xml'] = estilos.encode('utf-8')

# Area de impresion: las dos tablas, cada una en su pagina (y en su imagen en la memoria).
wb = leer('xl/workbook.xml')
wb = re.sub(r'<definedNames>.*?</definedNames>', '', wb, flags=re.S)
area = ("<definedNames><definedName name=\"_xlnm.Print_Area\" localSheetId=\"0\">"
        "'{0}'!$B$2:$N${1},'{0}'!$B${2}:$N${3}</definedName></definedNames>"
        .format(HOJA, FIN1, T2_BARRA, FIN_NOTAS))
wb = wb.replace('<calcPr', area + '<calcPr', 1)
wb = re.sub(r'<calcPr[^>]*/>', '<calcPr calcId="191029" fullCalcOnLoad="1"/>', wb)
wb = re.sub(r'<x15ac:absPath[^>]*/>', '', wb)
wb = re.sub(r'<workbookPr[^>]*/>', '<workbookPr codeName="ThisWorkbook" defaultThemeVersion="166925"/>', wb)
partes['xl/workbook.xml'] = wb.encode('utf-8')

with zipfile.ZipFile(DESTINO, 'w', zipfile.ZIP_DEFLATED) as z:
    orden = ['[Content_Types].xml'] + [n for n in partes if n != '[Content_Types].xml']
    for n in orden:
        z.writestr(n, partes[n])

print('Tabla 1: %s   Tabla 2: %s   Area de impresion: B2:N%d y B%d:N%d   %d renglones'
      % (rango_t1, rango_t2, FIN1, T2_BARRA, FIN_NOTAS, N))
print('Ancho: %d px = %.1f pt (la memoria tiene 504 pt utiles)'
      % (sum(ANCHOS_PX[c] for c in 'BCDEFGHIJKLMN'), sum(ANCHOS_PX[c] for c in 'BCDEFGHIJKLMN') * 0.75))
