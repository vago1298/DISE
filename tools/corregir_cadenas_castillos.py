#!/usr/bin/env python3
"""
Corrige «6. Cadenas y Castillos.xlsx» contra la NTC-Mampostería 2023 (cap. 6.2) y lo deja en
client/src/CadLink.App/Plantillas/Hojas. Trabaja sobre el XML del libro (sin Excel ni
librerias) y escribe tambien los resultados de las formulas que cambia, para que el libro se
lea bien sin abrirlo en Excel; ademas pide a Excel recalcular todo al abrirlo.

Uso: python3 tools/corregir_cadenas_castillos.py ORIGEN.xlsx DESTINO.xlsx
"""
import re, sys, zipfile, html

ORIGEN, DESTINO = sys.argv[1], sys.argv[2]
zin = zipfile.ZipFile(ORIGEN)
partes = {n: zin.read(n) for n in zin.namelist()}

def leer(n): return partes[n].decode('utf-8')

ss_xml = leer('xl/sharedStrings.xml')
comunes = [html.unescape(''.join(re.findall(r'<t[^>]*>([^<]*)</t>', si))) for si in re.findall(r'<si>(.*?)</si>', ss_xml, re.S)]
x = leer('xl/worksheets/sheet1.xml')

# ---------- valores para calcular los resultados ----------
def celdas_de(fila):
    m = re.search(r'<row r="%d"[^>]*>.*?</row>' % fila, x, re.S)
    out = {}
    if not m: return out
    for c in re.finditer(r'<c r="([A-Z]+)%d"([^>]*?)(?:/>|>(.*?)</c>)' % fila, m.group(0), re.S):
        col, attr, inner = c.groups(); inner = inner or ''
        v = re.search(r'<v>(.*?)</v>', inner, re.S)
        if not v: continue
        t = re.search(r't="(\w+)"', attr)
        val = v.group(1)
        if t and t.group(1) == 's': val = comunes[int(val)]
        else:
            try: val = float(val)
            except ValueError: pass
        out[col] = val
    return out

fy, fyt = 4200.0, 2530.0
area = {2: .32, 2.5: .49, 3: .71, 4: 1.27, 5: 1.99, 6: 2.87, 8: 5.07, 10: 7.94, 11: 9.57, 12: 11.4}

def num(v):
    try: return float(v)
    except (TypeError, ValueError): return 0.0

def esc(s): return html.escape(str(s), quote=False)

def celda(ref, estilo, formula, valor):
    if valor == '' or isinstance(valor, str):
        return f'<c r="{ref}" s="{estilo}" t="str"><f>{esc(formula)}</f><v>{esc(valor)}</v></c>'
    return f'<c r="{ref}" s="{estilo}"><f>{esc(formula)}</f><v>{repr(float(valor))}</v></c>'

def estilo_de(fila_xml, col):
    m = re.search(r'<c r="%s\d+" s="(\d+)"' % col, fila_xml)
    return m.group(1) if m else '0'

NUEVAS = ['W', 'X', 'Y', 'Z', 'AA']
cabeceras = {
    'W': '¿Cumple? Dimensiones mín. (6.2.1)',
    'X': '¿Cumple? Mín. 4 varillas (6.2.2.2)',
    'Y': "¿Cumple? f'c ≥ 200 (6.2.1.3)",
    'Z': 's extremos (cm) hc/2 (6.2.3.2)',
    'AA': 'Long. extremos (cm) máx(2hc, 40)',
}

def reemplazar_fila(fila, nuevo):
    global x
    x = re.sub(r'<row r="%d"[^>]*>.*?</row>' % fila, lambda m: nuevo(m.group(0)), x, count=1, flags=re.S)

# ---------- cabecera de la revision ----------
def cab11(r):
    sU = estilo_de(r, 'U'); sV = estilo_de(r, 'V')
    extra = ''.join(f'<c r="{c}11" s="{sV if c == "AA" else sU}" t="inlineStr"><is><t>{esc(cabeceras[c])}</t></is></c>' for c in NUEVAS)
    r = r.replace('</row>', extra + '</row>')
    return re.sub(r'spans="\d+:\d+"', 'spans="3:27"', r)
reemplazar_fila(11, cab11)

def cab9(r):
    s = estilo_de(r, 'P')
    extra = f'<c r="W9" s="{s}" t="inlineStr"><is><t>REVISIÓN NTC-MAMPOSTERÍA 2023</t></is></c>' + ''.join(f'<c r="{c}9" s="{s}"/>' for c in NUEVAS[1:])
    r = re.sub(r'<c r="[UV]9"[^>]*/>', '', r)
    return re.sub(r'spans="\d+:\d+"', 'spans="3:27"', r.replace('</row>', extra + '</row>'))
reemplazar_fila(9, cab9)

def cab10(r):
    s = estilo_de(r, 'P')
    return re.sub(r'spans="\d+:\d+"', 'spans="3:27"', r.replace('</row>', ''.join(f'<c r="{c}10" s="{s}"/>' for c in NUEVAS) + '</row>'))
reemplazar_fila(10, cab10)

# ---------- renglones de calculo ----------
for f in range(12, 32):
    v = celdas_de(f)
    hay = str(v.get('C', '')).strip() != ''
    t, h, r_, fc = num(v.get('D')), num(v.get('E')), num(v.get('F')), num(v.get('G'))
    n1, d1, n2, d2, de = num(v.get('I')), num(v.get('J')), num(v.get('L')), num(v.get('M')), num(v.get('P'))
    As_min = 0.2 * fc / fy * t * h
    As_tot = area.get(d1, 0) * n1 + area.get(d2, 0) * n2
    s = min(20.0, 1.5 * t)
    Asc_min = 1000 * s / (fyt * h) if h else 0
    Asc = area.get(de, 0) * 2
    s_ext = min(s, h / 2)
    l_ext = max(2 * h, 40.0)

    def fila_nueva(rx, f=f, hay=hay):
        def poner(col, formula, valor):
            nonlocal rx
            s0 = estilo_de(rx, col if col not in NUEVAS else ('V' if col == 'AA' else 'U'))
            nueva = celda(f'{col}{f}', s0, formula, valor)
            if re.search(r'<c r="%s%d"' % (col, f), rx):
                rx = re.sub(r'<c r="%s%d"[^>]*?(?:/>|>.*?</c>)' % (col, f), lambda _m: nueva, rx, count=1, flags=re.S)
            else:
                rx = rx.replace('</row>', nueva + '</row>')
        vacio = lambda calc: calc if hay else ''
        poner('H', f'IF($C{f}="","",0.2*(G{f}/$C$6)*(D{f}*E{f}))', vacio(As_min))
        poner('Q', f'IF($C{f}="","",E{f}-F{f})', vacio(h - r_))
        poner('R', f'IF($C{f}="","",IFERROR((1000*T{f})/($P$6*E{f}),0))', vacio(Asc_min))
        poner('T', f'IF($C{f}="","",MIN(20,1.5*D{f}))', vacio(s))
        poner('U', f'IF($C{f}="","",IF(O{f}>=H{f},"CUMPLE","NO CUMPLE"))', vacio("CUMPLE" if As_tot >= As_min else "NO CUMPLE"))
        poner('V', f'IF($C{f}="","",IF(S{f}>=R{f},"CUMPLE","NO CUMPLE"))', vacio("CUMPLE" if Asc >= Asc_min else "NO CUMPLE"))
        poner('W', f'IF($C{f}="","",IF(AND(D{f}>=12,E{f}>=15),"CUMPLE","NO CUMPLE"))', vacio("CUMPLE" if t >= 12 and h >= 15 else "NO CUMPLE"))
        poner('X', f'IF($C{f}="","",IF(I{f}+L{f}>=4,"CUMPLE","NO CUMPLE"))', vacio("CUMPLE" if n1 + n2 >= 4 else "NO CUMPLE"))
        poner('Y', f'IF($C{f}="","",IF(G{f}>=200,"CUMPLE","NO CUMPLE"))', vacio("CUMPLE" if fc >= 200 else "NO CUMPLE"))
        poner('Z', f'IF($C{f}="","",MIN(T{f},E{f}/2))', vacio(s_ext))
        poner('AA', f'IF($C{f}="","",MAX(2*E{f},40))', vacio(l_ext))
        rx = re.sub(r'<c r="(?:Y|Z|AE)%d"[^>]*/>' % f, '', rx) if False else rx
        return re.sub(r'spans="\d+:\d+"', 'spans="3:31"', rx)
    # celdas sueltas que estorban (Y18, Z18...) se quitan antes
    x = re.sub(r'<c r="(?:Y|Z)%d"(?: s="\d+")?/>' % f, '', x)
    reemplazar_fila(f, fila_nueva)

# Las celdas de una fila deben ir en orden de columna.
def ordenar(m):
    fila = m.group(0)
    cel = re.findall(r'<c r="[A-Z]+\d+"[^>]*?(?:/>|>.*?</c>)', fila, re.S)
    def clave(c):
        col = re.match(r'<c r="([A-Z]+)', c).group(1); n = 0
        for ch in col: n = n * 26 + ord(ch) - 64
        return n
    ini = fila[:fila.index('>') + 1]
    return ini + ''.join(sorted(cel, key=clave)) + '</row>'
x = re.sub(r'<row r="(?:9|1[0-9]|2[0-9]|3[01])"[^>]*>.*?</row>', ordenar, x, flags=re.S)

# ---------- tabla de varillas: el #2.5 es de 5/16" ----------
x = x.replace('<f>(1/6)*5</f><v>0.83333333333333326</v>', '<f>5/16</f><v>0.3125</v>')

# ---------- especificaciones: referencias rotas ----------
def poner_texto(ref, formula, valor):
    global x
    m = re.search(r'<c r="%s"([^>]*?)(?:/>|>.*?</c>)' % ref, x, re.S)
    s = re.search(r's="(\d+)"', m.group(1)).group(1) if m and re.search(r's="(\d+)"', m.group(1)) else '0'
    nuevo = celda(ref, s, formula, valor) if formula else f'<c r="{ref}" s="{s}"/>'
    x = re.sub(r'<c r="%s"[^>]*?(?:/>|>.*?</c>)' % ref, lambda _m: nuevo, x, count=1, flags=re.S)

v12, v23 = celdas_de(12), celdas_de(23)
s12 = min(20.0, 1.5 * num(v12.get('D')))
poner_texto('D40', 'P12', num(v12.get('P')))                      # Estribos del # (castillo K-1)
poner_texto('E40', 'T12', s12)                                    # @ zona intermedia
poner_texto('E39', 'Z12', min(s12, num(v12.get('E')) / 2))       # @ parte extrema
poner_texto('H40', 'E39', min(s12, num(v12.get('E')) / 2))
poner_texto('J44', None, None)                                    # restaba celdas vacias (-30)
poner_texto('D51', 'I23&" varillas del #"&J23&" corridas y estribos del #"&P23&" @ "&T23&" cm"',
            f'{int(num(v23.get("I")))} varillas del #{int(num(v23.get("J")))} corridas y estribos del #{int(num(v23.get("P")))} @ {int(min(20, 1.5 * num(v23.get("D"))))} cm')
poner_texto('E51', None, None)

# ---------- combinadas, anchos, formato condicional ----------
x = x.replace('<mergeCell ref="C2:V5"/>', '<mergeCell ref="C2:AA5"/>')
x = x.replace('<mergeCells count="6">', '<mergeCells count="7"><mergeCell ref="W9:AA10"/>')
x = x.replace('<conditionalFormatting sqref="V1 U12:V31 V32:V1048576">', '<conditionalFormatting sqref="V1 U12:Y31 V32:V1048576">')
x = x.replace('<col min="23" max="29" width="11.42578125" style="10"/>',
              '<col min="23" max="25" width="13.7109375" style="10" customWidth="1"/><col min="26" max="27" width="12.7109375" style="10" customWidth="1"/><col min="28" max="29" width="11.42578125" style="10"/>')
x = x.replace('<dimension ref="C1:AE98"/>', '<dimension ref="C1:AE98"/>')
# la fila del titulo cubre hasta AA
x = re.sub(r'(<row r="[2-5]"[^>]*>.*?)(<c r="V[2-5]" s="(\d+)"/>)', lambda m: m.group(1) + f'<c r="V{m.group(2)[7]}" s="71"/>' + ''.join(f'<c r="{c}{m.group(2)[7]}" s="71"/>' for c in NUEVAS[:-1]) + f'<c r="AA{m.group(2)[7]}" s="{m.group(3)}"/>', x, flags=re.S)
partes['xl/worksheets/sheet1.xml'] = x.encode('utf-8')

# ---------- vinculos externos (a un archivo del escritorio de otra PC) ----------
wb = leer('xl/workbook.xml')
wb = re.sub(r'<externalReferences>.*?</externalReferences>', '', wb, flags=re.S)
wb = re.sub(r'<definedNames>.*?</definedNames>', '', wb, flags=re.S)
wb = re.sub(r'<calcPr[^>]*/>', '<calcPr calcId="191029" fullCalcOnLoad="1"/>', wb)
partes['xl/workbook.xml'] = wb.encode('utf-8')
rels = leer('xl/_rels/workbook.xml.rels')
rels = re.sub(r'<Relationship [^>]*(?:externalLink|calcChain)[^>]*/>', '', rels)
partes['xl/_rels/workbook.xml.rels'] = rels.encode('utf-8')
ct = leer('[Content_Types].xml')
ct = re.sub(r'<Override PartName="/xl/(?:externalLinks/[^"]+|calcChain\.xml)"[^>]*/>', '', ct)
partes['[Content_Types].xml'] = ct.encode('utf-8')
for n in list(partes):
    if n.startswith('xl/externalLinks/') or n == 'xl/calcChain.xml':
        del partes[n]

with zipfile.ZipFile(DESTINO, 'w', zipfile.ZIP_DEFLATED) as z:
    z.writestr('[Content_Types].xml', partes.pop('[Content_Types].xml'))
    for n, b in partes.items():
        z.writestr(n, b)
print('escrito', DESTINO)
