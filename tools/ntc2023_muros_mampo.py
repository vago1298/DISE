#!/usr/bin/env python3
"""
Corrige «Rev. Muros.Mampo.xlsm» contra la NTC-Mampostería 2023 y la NTC-Sismo 2023. Trabaja
sobre el XML del libro, sin Excel. LAS MACROS NO SE TOCAN (xl/vbaProject.bin se copia tal cual)
y no se mueve ninguna celda: solo cambian fórmulas y rótulos en su lugar.

DE DÓNDE SALEN LAS FUERZAS (lo que escriben las macros M2 a M5 en «ELEM. MECA.», que se borra
entera cada vez que corren: ahí no puede ir ninguna fórmula). Por muro y nivel, en los renglones
6-205 (muros X) y 207-406 (muros Y), diez columnas por nivel desde la B:
    Pier | Combo P | Pmax | Combo V2 | V2max | Combo M3 | M3max | Material | Espesor | Posición
Cada máximo es el de mayor valor absoluto de TODAS las combinaciones (1.3CM+1.5CVMAX o
1.5CM+1.7CVMAX, 1.4 CARGA MAX, ENVOL X y ENVOL Y; arriba y abajo), cada uno de la suya: no hay
P, V y M de una misma combinación. Además, en 706-905 / 907-1106 (renglón + 700), la |P| de la
combinación de servicio CM + CVINST (DATOS E53, factores 1.0) en la base del muro. La macro
también calcula el máximo y el mínimo algebraicos de la P de las envolventes sísmicas (dSmax y
dSmin; con la compresión negativa de ETABS, dSmax es la de menor compresión), pero no los escribe.

LO QUE SE CORRIGE (cada cambio con su inciso):

 1. CS-PB … CS-9N, columna G (P de VmR), renglones 10-209 y 212-411.
    NTC-Mampostería 2023, 6.5.2.3: «La carga axial P se deberá tomar positiva en compresión y
    deberá considerar las acciones permanentes, variables con intensidad instantánea, y
    accidentales que conduzcan al menor valor y sin multiplicar por el factor de carga. Si la
    carga vertical P es de tensión, se despreciará la contribución de la mampostería, VmR.»
    Antes era la P de servicio CM + CVINST (sin el sismo). Ahora es la menor con el sismo:
        P = 2·P(CM+CVINST) − |Pu máx|/FCa
    porque las envolventes sísmicas son FCa·(CM + CVinst ± S) (NTC-Criterios 3.4: FCa = 1.1 en
    todas las acciones, DATOS E17): su compresión máxima es FCa(Pserv + |S|) y su mínima
    FCa(Pserv − |S|). Si la |Pu máx| es de una envolvente, la cuenta es exacta; si es de una
    combinación de gravedad, FCa(Pserv + |S|) ≤ |Pu máx| y la cuenta da una cota inferior (del
    lado de la seguridad); nunca se toma mayor que Pserv. Si la |Pu máx| es de tensión,
    P = −Pu/FCa (tensión). Sin la P de servicio (DATOS E53 no existe en ETABS) no se puede separar
    el sismo y se toma P = 0. Es la misma estimación que ya usa la hoja MC (columna CA) para la
    Pu mínima de los muros de concreto. Con P < 0, VmR = 0 (columna O, ya estaba) y η = k1·ηs
    (6.5.3.4.1.h, ya estaba). La captura del usuario en la hoja de entrada (columna M) sigue
    mandando.

 2. FC-PB … FC-9N, columna P (Pu de la flexocompresión), renglones 10-209 y 212-411.
    Antes, |Pu máx| (la mayor compresión de cualquier combinación; una tensión volvía como
    compresión) con el |M3 máx| de otra combinación: con el método optativo (NTC-Mampostería
    2023, 6.4.2.2.1: MR = FR·Mo + 0.3Pu·d si Pu ≤ PR/3) más compresión da más MR, del lado
    inseguro. Ahora, como el motor de CadLink (EnsambleDeMuros: «la de mayor y la de menor
    compresión, cada una con el mayor |V| y |M| de la estación»), se revisan los dos extremos de
    la carga axial con sismo con el Mu de la envolvente: la menor, FCa·P (la P de la columna G de
    CS; de tensión si sale negativa, 6.4.2.2.2), y la mayor, |Pu máx|; queda la que da el MENOR
    MR (las curvas de 6.4.2.2.1 y la del no confinado tienen su mínimo en un extremo del
    intervalo). FR (columna Q) y MR (columna S) siguen saliendo de esa Pu. La captura del usuario
    en la hoja de entrada (columna N) sigue mandando.

 3. ENTREPISO F32:F51 (distorsión), NTC-Sismo 2023, 1.7: «los desplazamientos laterales se
    obtienen con un análisis que considera los efectos combinados de las fuerzas sísmicas de
    diseño y de las fuerzas gravitacionales … así como el factor de carga que corresponda según
    lo establecido en 3.4 de la NTC-Criterios» y «se revisará que las distorsiones … multiplicadas
    por QR', no excedan los valores especificados para la distorsión límite γSV». La macro M10
    escribe la distorsión de SX_DIN / SY_DIN sin factor de carga; la hoja ya multiplicaba por Q y
    R (R' = R para Seguridad de Vida, 3.3.2a) y le faltaba FCa: γli = FCa·γℓr·Q·R.

 4. ENTREPISO E7:F26 (peso W de σi), NTC-Mampostería 2023, 4.1.12.1: «σi es el esfuerzo normal
    promedio en los muros del entrepiso i, calculado como el peso total desde azotea hasta el
    entrepiso, dividido entre la suma de las áreas transversales de todos los muros». Antes,
    Σ|Pu máx|/FCg: cada |Pu máx| trae la compresión sísmica de su muro, que no se cancela en la
    suma (en la planta baja del ejemplo, W salía 46 % mayor que el peso), y σi y VRi, de más.
    Ahora, si la macro escribió la P de servicio (CM + CVINST, sin factor), W = ΣP de servicio de
    los muros del nivel (lo que llevan las columnas queda fuera, como pide 4.1.12.3); si no, lo
    de antes.

 5. CS, columna AL (aporte del muro a VRi), NTC-Mampostería 2023, 4.1.12.1:
    VRi = FR(0.5v'm + 0.3σi + η(ph·fyh)e)ΣAT, con el σi promedio del entrepiso. El libro dejaba
    solo el refuerzo si la P del muro (columna G) era de tensión; antes eso pasaba solo con una P
    capturada negativa, y con el cambio 1 pasaría en cada muro que el sismo descomprime. La norma
    no lo pide en la revisión de entrepiso (la del muro, con su P, es la de la columna O): se
    quita esa rama. AL es compartida en bloques de 32 renglones: se cambia cada maestra.

 6. CS, columnas AG, AX y BM (VsR), NTC-Mampostería 2023, 6.5.3.4.1.a: VsR = FR·η·(ph·fyh)e·AT
    con η de 6.5.3.4.1.d, que puede salir negativa (k1 reduce la parte de la mampostería). El
    libro la acotaba con MAX(0, …), con lo que VR quedaba en VmR cuando la norma da menos. Se
    quita la cota, como en el motor de CadLink (MuroConfinado.ResistenciaACortante: «η no se acota
    en cero: la norma no lo hace»).

 7. CS, columnas AA y BH (revisión del refuerzo en juntas), NTC-Mampostería 2023, 6.5.3.2.1:
    «La separación máxima del refuerzo horizontal, sh, no excederá de seis hiladas ni de 450 mm».
    Se revisaba solo 450 mm; se agrega «≤ 6 hiladas» (CS!$BB$8, la separación en hiladas).

 8. Rótulos que describen lo que se calcula: CS G5, G8 y BH8; FC P4 y P8; ENTREPISO A27, A30 y
    F31; la nota de la entrada (columna N, renglón 8); NOTAS A15; y en DATOS la opción sin uso
    «P para VmR» (I45:I46), que decía «SOLO GRAVEDAD». Cada rótulo cambiado se vuelve texto en
    línea en su celda (los textos compartidos se quedan como estaban).

 9. Sin calcChain (si lo hubiera) y con recálculo al abrir (fullCalcOnLoad).

10. CS-2N N20: el Vu de ese renglón estaba multiplicado a mano por 0.905 (es el único renglón de
    las hojas CS, FC y CV que se sale del patrón de su columna). NTC-Mampostería 2023, 4.1.3.3:
    «Las fuerzas internas de diseño se obtienen multiplicando por el correspondiente factor de
    carga, los valores de dichas fuerzas internas calculados…»: se deja como los demás renglones.
    Con el renglón vacío daba #¡VALOR! ("" × 0.905).

Antes de cambiar cada fórmula o rótulo se comprueba que el que está es el esperado; si no, se
detiene sin escribir nada.

Uso: python3 tools/ntc2023_muros_mampo.py ORIGEN.xlsm DESTINO.xlsm
     (ORIGEN = HEAD toma el libro como está en git: client/src/CadLink.App/Plantillas/Hojas/…)
"""
import html
import io
import os
import re
import subprocess
import sys
import zipfile

if len(sys.argv) != 3:
    sys.exit('Uso: python3 tools/ntc2023_muros_mampo.py ORIGEN.xlsm|HEAD DESTINO.xlsm')
ORIGEN, DESTINO = sys.argv[1], sys.argv[2]
RUTA_EN_GIT = 'client/src/CadLink.App/Plantillas/Hojas/Rev. Muros.Mampo.xlsm'
if ORIGEN == 'HEAD':
    repo = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    zin = zipfile.ZipFile(io.BytesIO(subprocess.run(['git', '-C', repo, 'show', 'HEAD:' + RUTA_EN_GIT],
                                                    check=True, capture_output=True).stdout))
else:
    zin = zipfile.ZipFile(ORIGEN)
orden_zip = zin.namelist()
partes = {n: zin.read(n) for n in orden_zip}
vba_original = partes.get('xl/vbaProject.bin')


def leer(n):
    return partes[n].decode('utf-8')


def poner(n, texto):
    partes[n] = texto.encode('utf-8')


def falla(msg):
    sys.exit('ntc2023_muros_mampo: ' + msg + '\nEl libro no es la versión que espera este script; no se escribió nada.')


def cl(n):
    s = ''
    while n:
        n, r = divmod(n - 1, 26)
        s = chr(65 + r) + s
    return s


def esc(s):
    return html.escape(s, quote=False)


# ---------------------------------------------------------------- hojas y textos compartidos
wb = leer('xl/workbook.xml')
rels = leer('xl/_rels/workbook.xml.rels')
destinos = {m.group(1): m.group(2) for m in re.finditer(r'<Relationship Id="([^"]+)" Type="[^"]+/worksheet" Target="([^"]+)"', rels)}
hojas = {html.unescape(m.group(1)): 'xl/' + destinos[m.group(2)]
         for m in re.finditer(r'<sheet name="([^"]+)" sheetId="\d+"(?: state="\w+")? r:id="([^"]+)"/>', wb)}
sst = leer('xl/sharedStrings.xml')
comunes = [html.unescape(''.join(re.findall(r'<t[^>]*>([^<]*)</t>', si))) for si in re.findall(r'<si>(.*?)</si>', sst, re.S)]

NIVELES = ['PB'] + ['%dN' % k for k in range(1, 10)]
FILAS = list(range(10, 210)) + list(range(212, 412))   # EJE X y EJE Y de las hojas de revisión
MAESTRAS = [10, 42, 74, 106, 138, 170, 202, 212, 244, 276, 308, 340, 372, 404]   # bloques compartidos de 32
EM = "'ELEM. MECA.'!"


def fila_elem(r):
    """El renglón de ELEM. MECA. que lee el renglón r de las hojas de revisión (X: −4, Y: −5)."""
    return r - 4 if r < 210 else r - 5


# ---------------------------------------------------------------- cambios planeados por hoja
class Hoja:
    """Los cambios de una hoja; se aplican en una sola pasada y se comprueba que se hicieron todos."""

    def __init__(self, nombre):
        if nombre not in hojas:
            falla('no está la hoja «%s»' % nombre)
        self.nombre, self.parte = nombre, hojas[nombre]
        self.formulas, self.textos = {}, {}

    def formula(self, ref, vieja, nueva, maestra=False):
        self.formulas[ref] = (vieja, nueva, maestra)

    def texto(self, ref, viejo, nuevo):
        self.textos[ref] = (viejo, nuevo)

    def _formula(self, ref, attrs, interior):
        vieja, nueva, maestra = self.formulas[ref]
        f = re.search(r'<f((?: [a-z]+="[^"]*")*)>(.*?)</f>', interior, re.S)
        if not f:
            falla('%s!%s: no tiene fórmula escrita' % (self.nombre, ref))
        fa = f.group(1)
        if ('t="shared"' in fa) != maestra or ('t="shared"' in fa and 'ref=' not in fa):
            falla('%s!%s: se esperaba %s' % (self.nombre, ref, 'la maestra de una fórmula compartida' if maestra else 'una fórmula propia'))
        actual = html.unescape(f.group(2))
        if actual != vieja:
            falla('%s!%s: la fórmula no es la esperada.\n  está:     %s\n  esperada: %s' % (self.nombre, ref, actual, vieja))
        interior = interior[:f.start()] + '<f%s>%s</f>' % (fa, esc(nueva)) + interior[f.end():]
        return '<c r="%s"%s>%s</c>' % (ref, attrs, interior)

    def _texto(self, ref, attrs, interior):
        viejo, nuevo = self.textos[ref]
        if '<f' in interior:
            falla('%s!%s: se esperaba un texto y tiene fórmula' % (self.nombre, ref))
        if 't="s"' in attrs:
            v = re.search(r'<v>(\d+)</v>', interior)
            actual = comunes[int(v.group(1))] if v else ''
        elif 't="inlineStr"' in attrs:
            actual = html.unescape(''.join(re.findall(r'<t[^>]*>([^<]*)</t>', interior)))
        else:
            v = re.search(r'<v>(.*?)</v>', interior)
            actual = html.unescape(v.group(1)) if v else ''
        if actual != viejo:
            falla('%s!%s: el rótulo no es el esperado.\n  está:     %r\n  esperado: %r' % (self.nombre, ref, actual, viejo))
        attrs = re.sub(r' t="\w+"', '', attrs)
        return '<c r="%s"%s t="inlineStr"><is><t xml:space="preserve">%s</t></is></c>' % (ref, attrs, esc(nuevo))

    def aplicar(self):
        x = leer(self.parte)
        hechos = set()

        def cambiar(m):
            ref, attrs, interior = m.group(1), m.group(2), m.group(3) or ''
            if ref in self.formulas:
                hechos.add(ref)
                return self._formula(ref, attrs, interior)
            if ref in self.textos:
                hechos.add(ref)
                return self._texto(ref, attrs, interior)
            return m.group(0)

        x = re.sub(r'<c r="([A-Z]+[0-9]+)"((?: [a-zA-Z:]+="[^"]*")*)(?:/>|>(.*?)</c>)', cambiar, x, flags=re.S)
        faltan = sorted((set(self.formulas) | set(self.textos)) - hechos)
        if faltan:
            falla('%s: no existen las celdas %s' % (self.nombre, ', '.join(faltan[:10])))
        poner(self.parte, x)
        return len(self.formulas), len(self.textos)


cuenta = []

# ================================================================ CS, FC y la hoja de entrada, nivel por nivel
for k, nv in enumerate(NIVELES):
    base = 2 + 10 * k                       # ELEM. MECA.: el nivel k empieza en la columna B + 10k
    cC, cP = cl(base + 1), cl(base + 2)     # Combo P, Pmax
    ent = 'MPB' if nv == 'PB' else 'M' + nv
    cs, fc, en = Hoja('CS-' + nv), Hoja('FC-' + nv), Hoja(ent)

    for r in FILAS:
        e = fila_elem(r)
        pu = '%s%s%d' % (EM, cP, e)         # Pu de mayor valor absoluto (signo de ETABS: − compresión)
        ps = '%s%s%d' % (EM, cP, e + 700)   # |P| de la combinación de servicio, en la base

        # ---- 1. P de VmR (6.5.2.3): la menor con sismo, sin factor de carga.
        vieja = ('IF($B{r}="","",IF({ent}!M{r}="",IF(ISNUMBER({ps}),ABS({ps}),ABS(N({pu}))/IF(ISNUMBER(SEARCH("ENVOL",{em}{cC}{e})),'
                 'DATOS!$E$17,IF(ISNUMBER(SEARCH("1.4 CARGA",{em}{cC}{e})),1.4,DATOS!$E$16))),{ent}!M{r}))').format(
            r=r, ent=ent, ps=ps, pu=pu, em=EM, cC=cC, e=e)
        # Pu máx de tensión: −Pu/FCa. Con la P de servicio: 2·Pserv − |Pu máx|/FCa, nunca más que
        # Pserv (el sismo solo puede bajarla; cubre combinaciones con factores menores que FCa). Sin
        # la P de servicio: 0.
        nueva = ('IF($B{r}="","",IF({ent}!M{r}="",IF(N({pu})>0,-N({pu})/DATOS!$E$17,IF(ISNUMBER({ps}),'
                 'MIN(ABS({ps}),2*ABS({ps})-ABS(N({pu}))/DATOS!$E$17),0)),{ent}!M{r}))').format(r=r, ent=ent, ps=ps, pu=pu)
        cs.formula('G%d' % r, vieja, nueva)

        # ---- 2. Pu de la flexocompresión (6.4.2.2): la de menor MR entre FCa·P y |Pu máx|.
        vieja = 'IF($B{r}="","",IF($E{r}="CONCRETO","-",IF({ent}!N{r}="",ABS(N({pu})),{ent}!N{r})))'.format(r=r, ent=ent, pu=pu)
        lo = "DATOS!$E$17*'%s'!G%d" % (cs.nombre, r)
        hi = 'ABS(N(%s))' % pu

        def mr_confinado(p, r=r, tension=True):
            # El mismo MR de la columna S (6.4.2.2.1.a/.b; a tensión, 6.4.2.2.2). |Pu máx| no es de tensión.
            compresion = 'IF({p}<=N{r}/3,0.8*M{r}+0.3*{p}*H{r},MAX(0,(1.5*0.6*M{r}+0.15*N{r}*H{r})*(1-{p}/N{r})))'.format(p=p, r=r)
            return 'IF({p}<0,0.8*M{r}*MAX(0,1+{p}/O{r}),{c})'.format(p=p, r=r, c=compresion) if tension else compresion

        def mr_no_confinado(p, r=r):
            # El mismo MR de la columna S para muros no confinados.
            return ('0.3*MAX(0,{p})*B{r}/2*MAX(0,1-MAX(0,{p})/(INDEX(MATERIALES!$O$13:$O$20,'
                    'MATCH($F{r},MATERIALES!$B$13:$B$20,0))*B{r}*D{r}))').format(p=p, r=r)

        elige = 'IF($E{r}="NO CONFINADO",IF({nlo}<={nhi},{lo},{hi}),IF({clo}<={chi},{lo},{hi}))'.format(
            r=r, lo=lo, hi=hi, nlo=mr_no_confinado(lo), nhi=mr_no_confinado(hi), clo=mr_confinado(lo), chi=mr_confinado(hi, tension=False))
        nueva = 'IF($B{r}="","",IF($E{r}="CONCRETO","-",IF({ent}!N{r}="",{elige},{ent}!N{r})))'.format(r=r, ent=ent, elige=elige)
        fc.formula('P%d' % r, vieja, nueva)

        # ---- 6. VsR sin la cota MAX(0, …) (6.5.3.4.1.a: η puede salir negativa).
        tipo2 = ('IF(DATOS!$E$13="TIPO II",IF(OR(E{r}="REF. INTERIOR",INDEX(MATERIALES!$E$13:$E$20,'
                 'MATCH($F{r},MATERIALES!$B$13:$B$20,0))="HUECA"),0.5,1)*0.7*K{r},').format(r=r)
        sin_pasa = 'IF(OR($P{r}="PASA",$P{r}="F/DISEÑO",$E{r}="NO CONFINADO"),"-",'.format(r=r)
        for col, cuantia, eta, abre, cierra in (('AG', 'AB', 'AF', '', ''), ('AX', 'AU', 'AW', sin_pasa, ')'),
                                                ('BM', 'BI', 'BL', sin_pasa, ')')):
            vieja = 'IF($B{r}="","",{a}IF({q}{r}=0,0,{t}MAX(0,0.7*{n}{r}*{q}{r}*K{r}))){c})'.format(
                r=r, a=abre, c=cierra, q=cuantia, n=eta, t=tipo2)
            nueva = 'IF($B{r}="","",{a}IF({q}{r}=0,0,{t}0.7*{n}{r}*{q}{r}*K{r})){c})'.format(
                r=r, a=abre, c=cierra, q=cuantia, n=eta, t=tipo2)
            cs.formula('%s%d' % (col, r), vieja, nueva)

    # ---- 5, 7. Las columnas compartidas en bloques de 32 renglones: se cambia la maestra de cada uno.
    for r in MAESTRAS:
        # 5. Aporte a VRi con el σi del entrepiso, sin la rama de tensión del muro (4.1.12.1).
        cs.formula('AL%d' % r,
                   ('IF($B{r}="","",IF(G{r}<0,IF($E{r}="NO CONFINADO",0.4,0.7)*AF{r}*AB{r}*K{r},'
                    'IF($E{r}="NO CONFINADO",0.4,0.7)*(0.5*J{r}+0.3*AK{r}+AF{r}*AB{r})*K{r}))').format(r=r),
                   'IF($B{r}="","",IF($E{r}="NO CONFINADO",0.4,0.7)*(0.5*J{r}+0.3*AK{r}+AF{r}*AB{r})*K{r})'.format(r=r),
                   maestra=True)
        # 7. sh ≤ 6 hiladas, además de ≤ 450 mm (6.5.3.2.1).
        cs.formula('AA%d' % r,
                   ('IF($B{r}="","",IF($E{r}="CONCRETO","F/DISEÑO",IF(S{r}="NINGUNO",IF($E{r}="NO CONFINADO","NO APLICA",'
                    'IF(OR(J{r}>=10,E{r}="REF. INTERIOR"),"REQUIERE","SIN REF.")),IF(AND(X{r}>=Y{r},X{r}<=Z{r}+0.0001,'
                    'W{r}<=IF(S{r}="MALLA",100,45)),"BIEN","MAL"))))').format(r=r),
                   ('IF($B{r}="","",IF($E{r}="CONCRETO","F/DISEÑO",IF(S{r}="NINGUNO",IF($E{r}="NO CONFINADO","NO APLICA",'
                    'IF(OR(J{r}>=10,E{r}="REF. INTERIOR"),"REQUIERE","SIN REF.")),IF(AND(X{r}>=Y{r},X{r}<=Z{r}+0.0001,'
                    'W{r}<=IF(S{r}="MALLA",100,45),OR(S{r}="MALLA",$BB$8<=6)),"BIEN","MAL"))))').format(r=r),
                   maestra=True)
        cs.formula('BH%d' % r,
                   ('IF($B{r}="","",IF(OR($P{r}="PASA",$P{r}="F/DISEÑO",$E{r}="NO CONFINADO"),"-",IF($E{r}="CONCRETO","F/DISEÑO",'
                    'IF(AND(BE{r}>=BF{r},BE{r}<=BG{r}+0.0001,BC{r}<=45,BD{r}<=6000),"BIEN","MAL"))))').format(r=r),
                   ('IF($B{r}="","",IF(OR($P{r}="PASA",$P{r}="F/DISEÑO",$E{r}="NO CONFINADO"),"-",IF($E{r}="CONCRETO","F/DISEÑO",'
                    'IF(AND(BE{r}>=BF{r},BE{r}<=BG{r}+0.0001,BC{r}<=45,$BB$8<=6,BD{r}<=6000),"BIEN","MAL"))))').format(r=r),
                   maestra=True)

    # ---- 10. CS-2N N20: Vu del renglón multiplicado a mano por 0.905 (el único renglón de las hojas
    # CS, FC y CV que se sale del patrón de su columna). La fuerza de diseño es la del análisis
    # (4.1.3.3): se deja como las demás. Con el renglón vacío daba #¡VALOR! ("" × 0.905).
    if nv == '2N':
        cs.formula('N20', "IF($B20=\"\",\"\",ABS(N('ELEM. MECA.'!Z16)))*0.905", "IF($B20=\"\",\"\",ABS(N('ELEM. MECA.'!Z16)))")

    # ---- 8. Rótulos de CS y FC (salen en cada bloque impreso: renglones 4 a 8 de Print_Titles).
    cs.texto('G5', 'CARGA AXIAL SIN FACTORIZAR', 'CARGA AXIAL MÍNIMA CON SISMO, SIN FACTOR')
    cs.texto('G8', '6.5.2.3 · CM + CVINST', '6.5.2.3 · 2P(CM+CVINST) − |Pu máx|/FCa')
    cs.texto('BH8', '', 'mín ≤ ph·fyh ≤ máx · sh ≤ 6 hiladas, 45 cm')
    fc.texto('P4', 'CARGA AXIAL ÚLTIMA (máx. 4 combinaciones)', 'CARGA AXIAL ÚLTIMA CON SISMO (la de menor MR)')
    fc.texto('P8', '', 'menor MR entre FCa·P (hoja CS) y |Pu máx|')
    en.texto('N8', 'vacío: FCa · P', 'vacío: FCa·P o |Pu máx|, el de menor MR')
    for h in (cs, fc, en):
        nf, nt = h.aplicar()
        cuenta.append((h.nombre, nf, nt))

# ================================================================ ENTREPISO
h = Hoja('ENTREPISO')
# 3. Distorsión: γli = FCa·γℓr·Q·R (NTC-Sismo 1.7). F32 es la maestra de F32:F51.
h.formula('F32', 'IF(OR(C32="",E32=""),"CAPTURAR",C32*D32*E32)', 'IF(OR(C32="",E32=""),"CAPTURAR",DATOS!$E$17*C32*D32*E32)', maestra=True)
# 4. Peso W: la suma de las P de servicio (CM + CVINST) de los muros del nivel, si las hay.
for k in range(10):
    r = 7 + 2 * k
    c = cl(4 + 10 * k)                      # Pmax del nivel k (D, N, X, …)
    sx = '(SUMIF({em}${c}$6:${c}$205,">0")-SUMIF({em}${c}$6:${c}$205,"<0"))'.format(em=EM, c=c)
    sy = '(SUMIF({em}${c}$207:${c}$406,">0")-SUMIF({em}${c}$207:${c}$406,"<0"))'.format(em=EM, c=c)
    servx = '{em}${c}$706:${c}$905'.format(em=EM, c=c)
    servy = '{em}${c}$907:${c}$1106'.format(em=EM, c=c)
    vieja = '(%s+%s)/DATOS!$E$16' % (sx, sy)
    h.formula('E%d' % r, vieja, 'IF(COUNT(%s,%s)>0,SUM(%s,%s),%s)' % (servx, servy, servx, servy, vieja))
    vieja = '%s/DATOS!$E$16' % sx
    h.formula('F%d' % r, vieja, 'IF(COUNT(%s)>0,SUM(%s),%s)' % (servx, servx, vieja))
    vieja = '%s/DATOS!$E$16' % sy
    h.formula('F%d' % (r + 1), vieja, 'IF(COUNT(%s)>0,SUM(%s),%s)' % (servy, servy, vieja))
h.texto('A27', 'W y Vui traen por omisión ΣPu/FCg y ΣVu de los muros; sustitúyalos por el peso y el cortante de entrepiso del análisis sísmico (NTC-Sismo).',
        'W = ΣP de servicio (CM + CVINST) de los muros del nivel (sin ella, ΣPu/FCg). Vui = ΣVu de los muros: sustitúyalo por el cortante del análisis (4.1.11).')
h.texto('A30', 'DISTORSIÓN LATERAL INELÁSTICA (4.1.14):  γli = γℓr · Q · R ≤ γmáx (γmáx = γsv, NTC-Sismo 4.3; ver DATOS)',
        "DISTORSIÓN INELÁSTICA (Mamp. 4.1.14 · NTC-Sismo 1.7):  γli = FCa·γℓr·Q·R ≤ γmáx = γsv (FCa: DATOS E17; R' = R)")
h.texto('F31', 'γli = γℓr·Q·R', 'γli = FCa·γℓr·Q·R')
nf, nt = h.aplicar()
cuenta.append((h.nombre, nf, nt))

# ================================================================ DATOS y NOTAS
h = Hoja('DATOS')
# La opción «P para VmR» no la usa ninguna fórmula ni macro (M2 a M5 la leen y no la usan) y
# decía «SOLO GRAVEDAD», lo contrario de lo que pide 6.5.2.3 y de lo que ahora calcula el libro.
h.texto('I45', 'SOLO GRAVEDAD', 'CON SISMO')
h.texto('I46', '(ya no se usa: P = |P máx. envolventes| / FCa)', '(no se usa: VmR va siempre con la P menor con sismo)')
nf, nt = h.aplicar()
cuenta.append((h.nombre, nf, nt))
h = Hoja('NOTAS')
h.texto('A15', "• VmR = FR(0.5v'm·AT + 0.3P)·f ≤ 1.5FR·v'm·AT·f, con factor de aspecto f (6.5.2.4) y P sin factorizar (6.5.2.3).",
        "• VmR = FR(0.5v'm·AT + 0.3P)·f ≤ 1.5FR·v'm·AT·f, con factor de aspecto f (6.5.2.4) y P sin factorizar, la menor con sismo (6.5.2.3); a tensión, VmR = 0.")
nf, nt = h.aplicar()
cuenta.append((h.nombre, nf, nt))

# ================================================================ 9. calcChain y recálculo al abrir
wb = re.sub(r'<calcPr[^>]*/>', lambda m: re.sub(r' fullCalcOnLoad="\w+"', '', m.group(0)).replace('/>', ' fullCalcOnLoad="1"/>'), wb, count=1)
poner('xl/workbook.xml', wb)
if 'xl/calcChain.xml' in partes:
    del partes['xl/calcChain.xml']
    poner('[Content_Types].xml', re.sub(r'<Override PartName="/xl/calcChain.xml"[^>]*/>', '', leer('[Content_Types].xml')))
    poner('xl/_rels/workbook.xml.rels', re.sub(r'<Relationship [^>]*Target="calcChain.xml"[^>]*/>', '', leer('xl/_rels/workbook.xml.rels')))

if vba_original is not None and partes['xl/vbaProject.bin'] != vba_original:
    falla('las macros cambiaron (no debía pasar)')

with zipfile.ZipFile(DESTINO, 'w', zipfile.ZIP_DEFLATED) as z:
    for nombre in [n for n in orden_zip if n in partes]:
        z.writestr(nombre, partes[nombre])

print('Listo:', DESTINO)
for nombre, nf, nt in cuenta:
    print('  %-12s %5d fórmulas  %2d rótulos' % (nombre, nf, nt))
