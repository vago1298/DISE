#!/usr/bin/env python3
"""
LIBROS DE EXCEL CON FORMULAS, SIN EXCEL NI LIBRERIAS, CON EL FORMATO DE LAS HOJAS DE LA EMPRESA

Para escribir las hojas de calculo nuevas de CadLink (las del diseño con las NTC 2023 que se
adaptaron de STRUCTURAL DESIGN) con el mismo aspecto que las de la empresa que ya estan en
client/src/CadLink.App/Plantillas/Hojas (la referencia es ZAPATA_CORRIDA_NTC2023.xlsm, hoja
«ZAPATA CENTRAL»):

  - Arial; columna B con el nombre del renglon, C con el valor, D con la revision y E con la nota;
  - los DATOS en verde oscuro (548235), en negritas, sobre verde claro (E2EFDA): asi los reconoce
    tambien CadLink cuando muestra la hoja como app;
  - los RESULTADOS en negro, y los principales en azul (1F4E79), en negritas;
  - cada REVISION con su relacion demanda/capacidad en C y «CUMPLE / NO CUMPLE» en D, que se
    pintan de verde o de rojo con formato condicional (y la relacion en rojo si pasa de 1);
  - las NOTAS en gris, en cursiva, con el inciso de la norma;
  - la UNIDAD va dentro del formato de numero («0.00 "t·m"»), como en las hojas de la empresa,
    y CadLink la lee de ahi;
  - los apartados («1. DATOS») con relleno gris; titulo en el renglon 1, descripcion en el 2,
    leyenda en el 3 y los tres primeros renglones inmovilizados; sin lineas de cuadricula; hoja
    horizontal tamaño carta, ajustada al ancho.

Las formulas se escriben en ingles y con comas, como las guarda Excel en el XML. No se guarda
ningun resultado: el libro pide a Excel recalcular al abrirse (fullCalcOnLoad) y, despues de
escribirlo, tools/recalcular-libro guarda los resultados que calcula el motor de CadLink.

Solo se usa la biblioteca estandar de Python (zipfile, html, re).

    from libro import Libro, HojaDeCalculo
    lb = Libro()
    h = HojaDeCalculo(lb, "COLUMNA", "DISEÑO DE COLUMNA (NTC-Concreto 2023)", "Descripcion...", prefijo="co_")
    h.apartado("1. DATOS")
    h.dato("Concreto, f'c =", 250, "kg/cm²", formato="#,##0", nombre="fc", nota="Tabla 2.2.1")
    h.resultado("β1 =", "IF(co_fc<=300,0.85,MAX(0.65,1.05-co_fc/1400))", formato="0.000", nombre="b1", nota="Ec. 3.6.1")
    h.revision("Revision: cuantia ρ ≤ ρmáx", "co_rho/co_rhomax", nota="7.4.3.1")
    h.finalizar()
    lb.guardar("SALIDA.xlsx")

Escrito desde cero para CadLink.
"""
import html
import re
import zipfile

# ----------------------------------------------------------------------------- referencias


def letra(col):
    """1 -> A, 27 -> AA."""
    s = ""
    while col:
        col, r = divmod(col - 1, 26)
        s = chr(65 + r) + s
    return s


def columna(letras):
    """A -> 1, AA -> 27."""
    n = 0
    for ch in letras.upper():
        n = n * 26 + ord(ch) - 64
    return n


def ref(fila, col, absoluta=False):
    """(12, 3) -> C12, o $C$12."""
    return f"${letra(col)}${fila}" if absoluta else f"{letra(col)}{fila}"


def nombre_de_hoja(hoja):
    """El nombre de una hoja como va en una formula: entre apostrofos si hace falta."""
    if re.fullmatch(r"[A-Za-z_][A-Za-z0-9_]*", hoja):
        return hoja
    return "'" + hoja.replace("'", "''") + "'"


def rango(hoja, f1, c1, f2=None, c2=None):
    """'HOJA'!$C$12:$D$20 (o una sola celda si no se da el final)."""
    a = ref(f1, c1, True)
    if f2 is None:
        return f"{nombre_de_hoja(hoja)}!{a}"
    return f"{nombre_de_hoja(hoja)}!{a}:{ref(f2, c2, True)}"


def esc(t):
    return html.escape(str(t), quote=True)


def formato_con_unidad(formato, unidad):
    """«0.00» y «t·m» -> 0.00 "t·m"; sin unidad, el formato tal cual."""
    if not unidad:
        return formato
    return f'{formato} "{unidad.replace(chr(34), "")}"'


# ----------------------------------------------------------------------------- estilos

NEGRO, GRIS_NOTA, GRIS_DESC, VERDE_DATO, AZUL, ROJO = "FF000000", "FF7F7F7F", "FF595959", "FF548235", "FF1F4E79", "FFC00000"
RELLENO_DATO, RELLENO_APARTADO, RELLENO_TABLA, RELLENO_SUAVE = "FFE2EFDA", "FFD9D9D9", "FFD9E1F2", "FFF2F2F2"


class Estilos:
    """Las fuentes, rellenos, bordes, formatos de numero y estilos de celda del libro, sin repetir."""

    def __init__(self):
        self.fuentes = ['<font><sz val="10"/><name val="Arial"/><family val="2"/></font>']
        self.rellenos = ['<fill><patternFill patternType="none"/></fill>', '<fill><patternFill patternType="gray125"/></fill>']
        self.bordes = ['<border><left/><right/><top/><bottom/><diagonal/></border>']
        self.formatos = {}  # codigo -> id
        self.xfs = ['<xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0"/>']
        self._xf = {}
        self.dxfs = [
            '<dxf><font><b/><color rgb="FF006100"/></font><fill><patternFill><bgColor rgb="FFC6EFCE"/></patternFill></fill></dxf>',
            '<dxf><font><b/><color rgb="FF9C0006"/></font><fill><patternFill><bgColor rgb="FFFFC7CE"/></patternFill></fill></dxf>',
            '<dxf><font><b/><color rgb="FF9C5700"/></font><fill><patternFill><bgColor rgb="FFFFEB9C"/></patternFill></fill></dxf>',
            '<dxf><font><b/><color rgb="FF7F7F7F"/></font><fill><patternFill><bgColor rgb="FFF2F2F2"/></patternFill></fill></dxf>',
            '<dxf><font><b/><color rgb="FF9C0006"/></font></dxf>',
        ]

    @staticmethod
    def _indice(lista, xml):
        if xml not in lista:
            lista.append(xml)
        return lista.index(xml)

    def fuente(self, tam=10, negrita=False, cursiva=False, color=NEGRO):
        x = "<font>" + ("<b/>" if negrita else "") + ("<i/>" if cursiva else "") + \
            f'<sz val="{tam}"/><color rgb="{color}"/><name val="Arial"/><family val="2"/></font>'
        return self._indice(self.fuentes, x)

    def relleno(self, rgb):
        if not rgb:
            return 0
        return self._indice(self.rellenos, f'<fill><patternFill patternType="solid"><fgColor rgb="{rgb}"/><bgColor indexed="64"/></patternFill></fill>')

    def borde(self, tipo):
        if not tipo:
            return 0
        if tipo == "fino":
            lado = '<{0} style="thin"><color rgb="FFA6A6A6"/></{0}>'
            x = "<border>" + "".join(lado.format(l) for l in ("left", "right", "top", "bottom")) + "<diagonal/></border>"
        elif tipo == "abajo":
            x = '<border><left/><right/><top/><bottom style="thin"><color rgb="FF7F7F7F"/></bottom><diagonal/></border>'
        else:
            raise ValueError(tipo)
        return self._indice(self.bordes, x)

    def formato(self, codigo):
        integrados = {"General": 0, "0": 1, "0.00": 2, "#,##0": 3, "#,##0.00": 4, "0%": 9, "0.00%": 10, "@": 49}
        if codigo in integrados:
            return integrados[codigo]
        if codigo not in self.formatos:
            self.formatos[codigo] = 164 + len(self.formatos)
        return self.formatos[codigo]

    def xf(self, tam=10, negrita=False, cursiva=False, color=NEGRO, relleno=None, borde=None, formato="General",
           horizontal=None, vertical="center", ajustar=False, sangria=0):
        clave = (tam, negrita, cursiva, color, relleno, borde, formato, horizontal, vertical, ajustar, sangria)
        if clave in self._xf:
            return self._xf[clave]
        f, r, b, n = self.fuente(tam, negrita, cursiva, color), self.relleno(relleno), self.borde(borde), self.formato(formato)
        al = []
        if horizontal:
            al.append(f'horizontal="{horizontal}"')
        if vertical:
            al.append(f'vertical="{vertical}"')
        if ajustar:
            al.append('wrapText="1"')
        if sangria:
            al.append(f'indent="{sangria}"')
        x = (f'<xf numFmtId="{n}" fontId="{f}" fillId="{r}" borderId="{b}" xfId="0" applyNumberFormat="1" applyFont="1" '
             f'applyFill="1" applyBorder="1" applyAlignment="1"><alignment {" ".join(al)}/></xf>')
        self.xfs.append(x)
        self._xf[clave] = len(self.xfs) - 1
        return self._xf[clave]

    def xml(self):
        fm = "".join(f'<numFmt numFmtId="{i}" formatCode="{esc(c)}"/>' for c, i in self.formatos.items())
        return ('<?xml version="1.0" encoding="UTF-8" standalone="yes"?>'
                '<styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">'
                + (f'<numFmts count="{len(self.formatos)}">{fm}</numFmts>' if self.formatos else "")
                + f'<fonts count="{len(self.fuentes)}">{"".join(self.fuentes)}</fonts>'
                + f'<fills count="{len(self.rellenos)}">{"".join(self.rellenos)}</fills>'
                + f'<borders count="{len(self.bordes)}">{"".join(self.bordes)}</borders>'
                + '<cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs>'
                + f'<cellXfs count="{len(self.xfs)}">{"".join(self.xfs)}</cellXfs>'
                + '<cellStyles count="1"><cellStyle name="Normal" xfId="0" builtinId="0"/></cellStyles>'
                + f'<dxfs count="{len(self.dxfs)}">{"".join(self.dxfs)}</dxfs>'
                + '<tableStyles count="0" defaultTableStyle="TableStyleMedium2" defaultPivotStyle="PivotStyleLight16"/>'
                + '</styleSheet>')


# ----------------------------------------------------------------------------- graficas

class Grafica:
    """
    Una grafica de dispersion (XY), como las del libro de sismo. Cada serie:
      nombre, ref_x, ref_y (rangos «'HOJA'!$A$1:$A$40»), color «RRGGBB», ancho en pt,
      marcador (None, «circle», «square», «diamond», «triangle»), tamaño del marcador,
      linea (False para solo puntos, como las demandas).
    «ancla»: (fila1, col1, fila2, col2) de las celdas que tapa, base 1.
    """

    def __init__(self, titulo, ancla, eje_x="", eje_y="", leyenda="b", x_min=None, x_max=None, y_min=None, y_max=None,
                 formato_x=None, formato_y=None):
        self.titulo, self.ancla, self.eje_x, self.eje_y, self.leyenda = titulo, ancla, eje_x, eje_y, leyenda
        self.x_min, self.x_max, self.y_min, self.y_max = x_min, x_max, y_min, y_max
        self.formato_x, self.formato_y = formato_x, formato_y
        self.series = []

    def serie(self, nombre, ref_x, ref_y, color="334155", ancho=1.75, marcador=None, tamano=6, linea=True, color_marcador=None):
        self.series.append(dict(nombre=nombre, x=ref_x, y=ref_y, color=color, ancho=ancho, marcador=marcador, tamano=tamano,
                                linea=linea, color_marcador=color_marcador or color))
        return self

    @staticmethod
    def _texto(t, tam=1000, negrita=True, girado=False):
        rot = ' rot="-5400000" vert="horz"' if girado else ""
        return (f'<c:title><c:tx><c:rich><a:bodyPr{rot}/><a:lstStyle/><a:p><a:pPr><a:defRPr sz="{tam}" b="{1 if negrita else 0}"/></a:pPr>'
                f'<a:r><a:rPr lang="es-MX" sz="{tam}" b="{1 if negrita else 0}"/><a:t>{esc(t)}</a:t></a:r></a:p></c:rich></c:tx>'
                '<c:overlay val="0"/></c:title>')

    def xml(self, n):
        ax1, ax2 = 500000000 + 2 * n, 500000001 + 2 * n
        ser = []
        for i, s in enumerate(self.series):
            ln = (f'<a:ln w="{int(s["ancho"] * 12700)}" cap="rnd"><a:solidFill><a:srgbClr val="{s["color"]}"/></a:solidFill><a:round/></a:ln>'
                  if s["linea"] else '<a:ln w="19050"><a:noFill/></a:ln>')
            if s["marcador"]:
                mk = (f'<c:marker><c:symbol val="{s["marcador"]}"/><c:size val="{s["tamano"]}"/><c:spPr><a:solidFill><a:srgbClr val="{s["color_marcador"]}"/>'
                      f'</a:solidFill><a:ln w="6350"><a:solidFill><a:srgbClr val="111111"/></a:solidFill></a:ln></c:spPr></c:marker>')
            else:
                mk = '<c:marker><c:symbol val="none"/></c:marker>'
            ser.append(f'<c:ser><c:idx val="{i}"/><c:order val="{i}"/><c:tx><c:v>{esc(s["nombre"])}</c:v></c:tx>'
                       f'<c:spPr>{ln}</c:spPr>{mk}'
                       f'<c:xVal><c:numRef><c:f>{esc(s["x"])}</c:f></c:numRef></c:xVal>'
                       f'<c:yVal><c:numRef><c:f>{esc(s["y"])}</c:f></c:numRef></c:yVal><c:smooth val="0"/></c:ser>')

        def eje(axid, cruza, pos, titulo, mn, mx, fmt):
            esc_ = '<c:scaling><c:orientation val="minMax"/>' + (f'<c:max val="{mx}"/>' if mx is not None else "") + \
                   (f'<c:min val="{mn}"/>' if mn is not None else "") + "</c:scaling>"
            return (f'<c:valAx><c:axId val="{axid}"/>{esc_}<c:delete val="0"/><c:axPos val="{pos}"/>'
                    '<c:majorGridlines><c:spPr><a:ln w="6350"><a:solidFill><a:srgbClr val="D9D9D9"/></a:solidFill><a:prstDash val="dash"/></a:ln></c:spPr></c:majorGridlines>'
                    + (self._texto(titulo, 900, True, pos == "l") if titulo else "")
                    + f'<c:numFmt formatCode="{esc(fmt or "General")}" sourceLinked="0"/><c:majorTickMark val="out"/><c:minorTickMark val="none"/>'
                    '<c:tickLblPos val="low"/><c:spPr><a:ln w="9525"><a:solidFill><a:srgbClr val="7F7F7F"/></a:solidFill></a:ln></c:spPr>'
                    '<c:txPr><a:bodyPr/><a:lstStyle/><a:p><a:pPr><a:defRPr sz="800"/></a:pPr><a:endParaRPr lang="es-MX"/></a:p></c:txPr>'
                    f'<c:crossAx val="{cruza}"/><c:crosses val="autoZero"/><c:crossBetween val="midCat"/></c:valAx>')

        leyenda = (f'<c:legend><c:legendPos val="{self.leyenda}"/><c:overlay val="0"/>'
                   '<c:txPr><a:bodyPr/><a:lstStyle/><a:p><a:pPr><a:defRPr sz="800"/></a:pPr><a:endParaRPr lang="es-MX"/></a:p></c:txPr></c:legend>'
                   if self.leyenda else "")
        return ('<?xml version="1.0" encoding="UTF-8" standalone="yes"?>'
                '<c:chartSpace xmlns:c="http://schemas.openxmlformats.org/drawingml/2006/chart" '
                'xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main" '
                'xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">'
                '<c:date1904 val="0"/><c:lang val="es-MX"/><c:roundedCorners val="0"/><c:chart>'
                + (self._texto(self.titulo, 1100) if self.titulo else "")
                + f'<c:autoTitleDeleted val="{0 if self.titulo else 1}"/><c:plotArea><c:layout/>'
                '<c:scatterChart><c:scatterStyle val="lineMarker"/><c:varyColors val="0"/>' + "".join(ser)
                + f'<c:axId val="{ax1}"/><c:axId val="{ax2}"/></c:scatterChart>'
                + eje(ax1, ax2, "b", self.eje_x, self.x_min, self.x_max, self.formato_x)
                + eje(ax2, ax1, "l", self.eje_y, self.y_min, self.y_max, self.formato_y)
                + '<c:spPr><a:noFill/><a:ln><a:noFill/></a:ln></c:spPr></c:plotArea>'
                + leyenda + '<c:plotVisOnly val="1"/><c:dispBlanksAs val="gap"/></c:chart>'
                '<c:spPr><a:solidFill><a:srgbClr val="FFFFFF"/></a:solidFill><a:ln w="6350"><a:solidFill><a:srgbClr val="BFBFBF"/></a:solidFill></a:ln></c:spPr>'
                '<c:txPr><a:bodyPr/><a:lstStyle/><a:p><a:pPr><a:defRPr><a:latin typeface="Arial"/></a:defRPr></a:pPr><a:endParaRPr lang="es-MX"/></a:p></c:txPr>'
                '<c:printSettings><c:headerFooter/><c:pageMargins b="0.75" l="0.7" r="0.7" t="0.75" header="0.3" footer="0.3"/><c:pageSetup/></c:printSettings>'
                '</c:chartSpace>')


# ----------------------------------------------------------------------------- hojas y libro

class Hoja:
    """Una hoja: celdas, anchos, altos, combinadas, listas, formatos condicionales y graficas."""

    def __init__(self, libro, nombre, oculta=False):
        if len(nombre) > 31 or re.search(r"[\[\]:*?/\\]", nombre):
            raise ValueError(f"Nombre de hoja no valido para Excel: {nombre!r}")
        self.libro, self.nombre, self.oculta = libro, nombre, oculta
        self.celdas = {}        # (fila, col) -> (valor, formula, estilo)
        self.anchos, self.altos = {}, {}
        self.combinadas, self.listas, self.condicionales, self.graficas = [], [], [], []
        self.area_impresion = None   # lista de (f1, c1, f2, c2)
        self.filas_titulo = None     # (desde, hasta) que se repiten al imprimir
        self.horizontal, self.congelar, self.zoom, self.color_pestana = True, 0, 115, "FF1F4E79"
        self.saltos = []             # renglones despues de los que va un salto de pagina

    def poner(self, fila, col, valor=None, formula=None, estilo=0):
        """Una celda: un valor (numero, texto o bool) o una formula (sin el «=»)."""
        if formula is not None and formula.startswith("="):
            formula = formula[1:]
        self.celdas[(fila, col)] = (valor, formula, estilo)

    def ancho(self, col, w):
        self.anchos[col] = w

    def alto(self, fila, h):
        self.altos[fila] = h

    def combinar(self, f1, c1, f2, c2):
        self.combinadas.append((f1, c1, f2, c2))

    def lista(self, fila, col, opciones):
        """Una lista para elegir (validacion de datos), como «MAMPOSTERIA,CONCRETO»."""
        if any("," in o or '"' in o for o in opciones):
            raise ValueError("Las opciones de una lista no llevan comas ni comillas")
        self.listas.append((ref(fila, col), '"' + ",".join(opciones) + '"', None))

    def lista_de_rango(self, fila, col, formula, aviso=None):
        """
        Una lista para elegir que sale de un rango o de un nombre del libro («MAT_LISTA», «DATOS!$B$5:$B$17»).
        «aviso»: (titulo, texto) para que Excel solo avise (errorStyle="warning") si se escribe algo que no esta.
        """
        if formula.startswith("="):
            formula = formula[1:]
        self.listas.append((ref(fila, col), formula, aviso))

    def condicional_cumple(self, f1, c1, f2, c2):
        """«CUMPLE» en verde, «NO CUMPLE» en rojo, «REVISAR» en amarillo y «N/A» en gris."""
        self.condicionales.append((f"{ref(f1, c1)}:{ref(f2, c2)}", "cumple", None))

    def condicional_mayor_que_1(self, fila, col):
        """La relacion demanda/capacidad en rojo si pasa de 1."""
        self.condicionales.append((ref(fila, col), "mayor1", None))

    def grafica(self, g):
        self.graficas.append(g)
        return g

    # --- XML
    def _celda_xml(self, fila, col, valor, formula, estilo):
        r = ref(fila, col)
        s = f' s="{estilo}"' if estilo else ""
        if formula is not None:
            return f'<c r="{r}"{s}><f>{esc(formula)}</f></c>'
        if valor is None:
            return f'<c r="{r}"{s}/>'
        if isinstance(valor, bool):
            return f'<c r="{r}"{s} t="b"><v>{1 if valor else 0}</v></c>'
        if isinstance(valor, (int, float)):
            return f'<c r="{r}"{s}><v>{repr(float(valor)) if isinstance(valor, float) else valor}</v></c>'
        t = str(valor)
        espacio = ' xml:space="preserve"' if t != t.strip() or "\n" in t else ""
        return f'<c r="{r}"{s} t="inlineStr"><is><t{espacio}>{esc(t)}</t></is></c>'

    def xml(self, con_dibujo):
        filas = {}
        for (f, c), v in self.celdas.items():
            filas.setdefault(f, []).append((c, v))
        max_f = max([f for f, _ in self.celdas] + [1])
        max_c = max([c for _, c in self.celdas] + [1])
        partes = ['<?xml version="1.0" encoding="UTF-8" standalone="yes"?>'
                  '<worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" '
                  'xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">'
                  f'<sheetPr><tabColor rgb="{self.color_pestana}"/><pageSetUpPr fitToPage="1"/></sheetPr>'
                  f'<dimension ref="A1:{ref(max_f, max_c)}"/>'
                  f'<sheetViews><sheetView showGridLines="0" zoomScale="{self.zoom}" zoomScaleNormal="{self.zoom}" workbookViewId="0">']
        if self.congelar:
            partes.append(f'<pane ySplit="{self.congelar}" topLeftCell="A{self.congelar + 1}" activePane="bottomLeft" state="frozen"/>')
        partes.append('</sheetView></sheetViews><sheetFormatPr defaultRowHeight="15"/>')
        if self.anchos:
            partes.append("<cols>" + "".join(f'<col min="{c}" max="{c}" width="{w}" customWidth="1"/>' for c, w in sorted(self.anchos.items())) + "</cols>")
        partes.append("<sheetData>")
        for f in sorted(set(filas) | set(self.altos)):
            alto = f' ht="{self.altos[f]}" customHeight="1"' if f in self.altos else ""
            celdas = "".join(self._celda_xml(f, c, *v) for c, v in sorted(filas.get(f, [])))
            partes.append(f'<row r="{f}"{alto}>{celdas}</row>')
        partes.append("</sheetData>")
        if self.combinadas:
            partes.append(f'<mergeCells count="{len(self.combinadas)}">'
                          + "".join(f'<mergeCell ref="{ref(a, b)}:{ref(c, d)}"/>' for a, b, c, d in self.combinadas) + "</mergeCells>")
        prioridad = 1
        for sq, tipo, _ in self.condicionales:
            if tipo == "cumple":
                reglas = []
                for dxf, texto in ((1, "NO CUMPLE"), (0, "CUMPLE"), (2, "REVISAR"), (3, "N/A")):
                    reglas.append(f'<cfRule type="cellIs" dxfId="{dxf}" priority="{prioridad}" operator="equal"><formula>"{texto}"</formula></cfRule>')
                    prioridad += 1
                partes.append(f'<conditionalFormatting sqref="{sq}">{"".join(reglas)}</conditionalFormatting>')
            else:
                partes.append(f'<conditionalFormatting sqref="{sq}"><cfRule type="expression" dxfId="4" priority="{prioridad}">'
                              f'<formula>AND(ISNUMBER({sq}),{sq}&gt;1)</formula></cfRule></conditionalFormatting>')
                prioridad += 1
        if self.listas:
            partes.append(f'<dataValidations count="{len(self.listas)}">'
                          + "".join((f'<dataValidation type="list" errorStyle="warning" allowBlank="1" showInputMessage="1" showErrorMessage="1" '
                                     f'errorTitle="{esc(a[0])}" error="{esc(a[1])}" sqref="{r}">' if a else
                                     f'<dataValidation type="list" allowBlank="1" showInputMessage="1" showErrorMessage="1" sqref="{r}">')
                                    + f'<formula1>{html.escape(o, quote=False)}</formula1></dataValidation>' for r, o, a in self.listas)
                          + "</dataValidations>")
        partes.append('<pageMargins left="0.5" right="0.5" top="0.6" bottom="0.6" header="0.3" footer="0.3"/>'
                      f'<pageSetup paperSize="1" orientation="{"landscape" if self.horizontal else "portrait"}" fitToWidth="1" fitToHeight="0"/>')
        if self.saltos:
            partes.append(f'<rowBreaks count="{len(self.saltos)}" manualBreakCount="{len(self.saltos)}">'
                          + "".join(f'<brk id="{f}" max="16383" man="1"/>' for f in self.saltos) + "</rowBreaks>")
        if con_dibujo:
            partes.append('<drawing r:id="rId1"/>')
        partes.append("</worksheet>")
        return "".join(partes)

    def dibujo_xml(self, primer_grafica):
        anclas = []
        for i, g in enumerate(self.graficas):
            f1, c1, f2, c2 = g.ancla
            anclas.append(
                f'<xdr:twoCellAnchor editAs="oneCell"><xdr:from><xdr:col>{c1 - 1}</xdr:col><xdr:colOff>0</xdr:colOff><xdr:row>{f1 - 1}</xdr:row><xdr:rowOff>0</xdr:rowOff></xdr:from>'
                f'<xdr:to><xdr:col>{c2}</xdr:col><xdr:colOff>0</xdr:colOff><xdr:row>{f2}</xdr:row><xdr:rowOff>0</xdr:rowOff></xdr:to>'
                f'<xdr:graphicFrame macro=""><xdr:nvGraphicFramePr><xdr:cNvPr id="{i + 2}" name="Gráfico {primer_grafica + i}"/><xdr:cNvGraphicFramePr/></xdr:nvGraphicFramePr>'
                '<xdr:xfrm><a:off x="0" y="0"/><a:ext cx="0" cy="0"/></xdr:xfrm><a:graphic><a:graphicData uri="http://schemas.openxmlformats.org/drawingml/2006/chart">'
                f'<c:chart xmlns:c="http://schemas.openxmlformats.org/drawingml/2006/chart" r:id="rId{i + 1}"/></a:graphicData></a:graphic></xdr:graphicFrame><xdr:clientData/></xdr:twoCellAnchor>')
        return ('<?xml version="1.0" encoding="UTF-8" standalone="yes"?>'
                '<xdr:wsDr xmlns:xdr="http://schemas.openxmlformats.org/drawingml/2006/spreadsheetDrawing" '
                'xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main" '
                'xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">' + "".join(anclas) + "</xdr:wsDr>")


class Libro:
    """Un libro de Excel (.xlsx) nuevo: hojas, nombres definidos y estilos."""

    def __init__(self, titulo=""):
        self.titulo = titulo
        self.hojas = []
        self.nombres = []   # (nombre, referencia)
        self.estilos = Estilos()

    def hoja(self, nombre, oculta=False):
        if any(h.nombre == nombre for h in self.hojas):
            raise ValueError(f"Hoja repetida: {nombre}")
        h = Hoja(self, nombre, oculta)
        self.hojas.append(h)
        return h

    def nombre(self, nombre, referencia):
        """Un nombre definido («co_fc» -> 'COLUMNA'!$C$20). Comprueba que Excel lo acepte."""
        if not re.fullmatch(r"[A-Za-z_\\][A-Za-z0-9_.]*", nombre) or re.fullmatch(r"[A-Za-z]{1,3}\d+", nombre) \
                or re.fullmatch(r"[RrCc]\d*", nombre) or nombre.upper() in ("TRUE", "FALSE"):
            raise ValueError(f"Nombre definido no valido para Excel: {nombre!r}")
        if any(n.lower() == nombre.lower() for n, _ in self.nombres):
            raise ValueError(f"Nombre definido repetido: {nombre}")
        self.nombres.append((nombre, referencia))
        return nombre

    def guardar(self, ruta):
        """Escribe el libro. Al abrirlo, Excel recalcula todo (no lleva resultados guardados)."""
        tipos = ['<Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>',
                 '<Default Extension="xml" ContentType="application/xml"/>',
                 '<Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>',
                 '<Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/>',
                 '<Override PartName="/docProps/core.xml" ContentType="application/vnd.openxmlformats-package.core-properties+xml"/>',
                 '<Override PartName="/docProps/app.xml" ContentType="application/vnd.openxmlformats-officedocument.extended-properties+xml"/>']
        partes = {}
        rels_libro = []
        hojas_xml = []
        n_dibujo = n_grafica = 0

        for i, h in enumerate(self.hojas, start=1):
            con_dibujo = bool(h.graficas)
            partes[f"xl/worksheets/sheet{i}.xml"] = h.xml(con_dibujo)
            tipos.append(f'<Override PartName="/xl/worksheets/sheet{i}.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>')
            rels_libro.append(f'<Relationship Id="rId{i}" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet{i}.xml"/>')
            estado = ' state="hidden"' if h.oculta else ""
            hojas_xml.append(f'<sheet name="{esc(h.nombre)}" sheetId="{i}"{estado} r:id="rId{i}"/>')
            if con_dibujo:
                n_dibujo += 1
                partes[f"xl/worksheets/_rels/sheet{i}.xml.rels"] = (
                    '<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">'
                    f'<Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/drawing" Target="../drawings/drawing{n_dibujo}.xml"/></Relationships>')
                partes[f"xl/drawings/drawing{n_dibujo}.xml"] = h.dibujo_xml(n_grafica + 1)
                tipos.append(f'<Override PartName="/xl/drawings/drawing{n_dibujo}.xml" ContentType="application/vnd.openxmlformats-officedocument.drawing+xml"/>')
                rels = []
                for k, g in enumerate(h.graficas, start=1):
                    n_grafica += 1
                    partes[f"xl/charts/chart{n_grafica}.xml"] = g.xml(n_grafica)
                    tipos.append(f'<Override PartName="/xl/charts/chart{n_grafica}.xml" ContentType="application/vnd.openxmlformats-officedocument.drawingml.chart+xml"/>')
                    rels.append(f'<Relationship Id="rId{k}" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/chart" Target="../charts/chart{n_grafica}.xml"/>')
                partes[f"xl/drawings/_rels/drawing{n_dibujo}.xml.rels"] = (
                    '<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">'
                    + "".join(rels) + "</Relationships>")

        n = len(self.hojas)
        rels_libro.append(f'<Relationship Id="rId{n + 1}" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/>')

        nombres = list(self.nombres)
        for i, h in enumerate(self.hojas):
            if h.area_impresion:
                areas = ",".join(f"{nombre_de_hoja(h.nombre)}!{ref(a, b, True)}:{ref(c, d, True)}" for a, b, c, d in h.area_impresion)
                nombres.append((f"_xlnm.Print_Area|{i}", areas))
            if h.filas_titulo:
                a, b = h.filas_titulo
                nombres.append((f"_xlnm.Print_Titles|{i}", f"{nombre_de_hoja(h.nombre)}!${a}:${b}"))

        def nombre_xml(nm, r):
            if "|" in nm:
                base, hoja = nm.split("|")
                return f'<definedName name="{base}" localSheetId="{hoja}">{esc(r)}</definedName>'
            return f'<definedName name="{nm}">{esc(r)}</definedName>'

        partes["xl/workbook.xml"] = (
            '<?xml version="1.0" encoding="UTF-8" standalone="yes"?>'
            '<workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">'
            '<workbookPr defaultThemeVersion="164011"/><bookViews><workbookView xWindow="0" yWindow="0" windowWidth="28800" windowHeight="12300"/></bookViews>'
            f'<sheets>{"".join(hojas_xml)}</sheets>'
            + (f'<definedNames>{"".join(nombre_xml(a, b) for a, b in sorted(nombres, key=lambda x: x[0].lower()))}</definedNames>' if nombres else "")
            + '<calcPr calcId="191029" fullCalcOnLoad="1"/></workbook>')
        partes["xl/_rels/workbook.xml.rels"] = (
            '<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">'
            + "".join(rels_libro) + "</Relationships>")
        partes["xl/styles.xml"] = self.estilos.xml()
        partes["_rels/.rels"] = (
            '<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">'
            '<Relationship Id="rId3" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/extended-properties" Target="docProps/app.xml"/>'
            '<Relationship Id="rId2" Type="http://schemas.openxmlformats.org/package/2006/relationships/metadata/core-properties" Target="docProps/core.xml"/>'
            '<Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/></Relationships>')
        partes["docProps/core.xml"] = (
            '<?xml version="1.0" encoding="UTF-8" standalone="yes"?><cp:coreProperties xmlns:cp="http://schemas.openxmlformats.org/package/2006/metadata/core-properties" '
            'xmlns:dc="http://purl.org/dc/elements/1.1/" xmlns:dcterms="http://purl.org/dc/terms/" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">'
            f'<dc:title>{esc(self.titulo)}</dc:title><dc:creator>CadLink</dc:creator></cp:coreProperties>')
        partes["docProps/app.xml"] = (
            '<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Properties xmlns="http://schemas.openxmlformats.org/officeDocument/2006/extended-properties">'
            '<Application>Microsoft Excel</Application></Properties>')
        partes["[Content_Types].xml"] = (
            '<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">'
            + "".join(tipos) + "</Types>")

        tmp = ruta + ".tmp"
        with zipfile.ZipFile(tmp, "w", zipfile.ZIP_DEFLATED) as z:
            z.writestr("[Content_Types].xml", partes.pop("[Content_Types].xml"))
            z.writestr("_rels/.rels", partes.pop("_rels/.rels"))
            for nombre in sorted(partes):
                z.writestr(nombre, partes[nombre])
        import os
        os.replace(tmp, ruta)


# ----------------------------------------------------------------------------- la hoja de la empresa

class HojaDeCalculo:
    """
    Una hoja como las de la empresa (ZAPATA CENTRAL): B nombre, C valor, D revision, E nota.

    Cada metodo escribe un renglon y devuelve el nombre definido de su celda C (si se le dio
    «nombre», con el prefijo de la hoja: «fc» -> «co_fc»), para usarlo en las formulas de
    abajo. Al final, finalizar() escribe el resumen de arriba (estado global y cuantas
    revisiones no cumplen), el formato condicional y el area de impresion.
    """

    COL_B, COL_C, COL_D, COL_E = 2, 3, 4, 5

    def __init__(self, libro, nombre, titulo, descripcion, prefijo, unidades="Unidades: t, m, kg, cm", ancho_nota=44):
        self.lb, self.h, self.prefijo = libro, libro.hoja(nombre), prefijo
        es = libro.estilos
        h = self.h
        for c, w in ((1, 2), (2, 54), (3, 21), (4, 13), (5, ancho_nota), (6, 2)):
            h.ancho(c, w)
        h.congelar = 3
        self.s_titulo = es.xf(14, True, horizontal="center")
        self.s_desc = es.xf(8, cursiva=True, color=GRIS_DESC, vertical="top", ajustar=True)
        self.s_leyenda_dato = es.xf(8, True, color=VERDE_DATO, relleno=RELLENO_DATO, horizontal="center")
        self.s_leyenda = es.xf(8, horizontal="center")
        self.s_leyenda_rev = es.xf(8, True, horizontal="center")
        self.s_leyenda_u = es.xf(8, color=GRIS_DESC)
        self.s_apartado = es.xf(10, True, relleno=RELLENO_APARTADO, horizontal="left", sangria=0)
        self.s_nombre = es.xf(10, ajustar=True, sangria=1)
        self.s_nombre_neg = es.xf(10, True, relleno=RELLENO_SUAVE, ajustar=True, sangria=1)
        self.s_nota = es.xf(7, cursiva=True, color=GRIS_NOTA, ajustar=True)
        self.s_texto = es.xf(9, color=GRIS_DESC, ajustar=True, sangria=1, vertical="top")
        self.s_rev = es.xf(8, True, horizontal="center", ajustar=True)
        h.poner(1, 2, titulo, estilo=self.s_titulo)
        h.combinar(1, 2, 1, 5)
        h.alto(1, 24)
        h.poner(2, 2, descripcion, estilo=self.s_desc)
        h.combinar(2, 2, 2, 5)
        h.alto(2, 48)
        h.poner(3, 2, "Dato de entrada", estilo=self.s_leyenda_dato)
        h.poner(3, 3, "Cálculo", estilo=self.s_leyenda)
        h.poner(3, 4, "CUMPLE", estilo=self.s_leyenda_rev)
        h.poner(3, 5, unidades, estilo=self.s_leyenda_u)
        self.fila = 5
        self.revisiones = []    # renglones con revision
        self._resumen = None
        self.ultima = 3

    # --- utilidades
    def _nombre(self, nombre, fila, col=3):
        if not nombre:
            return None
        completo = self.prefijo + nombre
        self.lb.nombre(completo, rango(self.h.nombre, fila, col))
        return completo

    def _avanza(self, alto=16.5):
        f = self.fila
        self.h.alto(f, alto)
        self.fila += 1
        self.ultima = max(self.ultima, f)
        return f

    def estilo_valor(self, formato="0.00", unidad=None, dato=False, destacado=False, horizontal="left"):
        es = self.lb.estilos
        fmt = formato_con_unidad(formato, unidad)
        if dato:
            return es.xf(10, True, color=VERDE_DATO, relleno=RELLENO_DATO, formato=fmt, horizontal=horizontal, sangria=1)
        if destacado:
            return es.xf(10, True, color=AZUL, formato=fmt, horizontal=horizontal, sangria=1)
        return es.xf(10, formato=fmt, horizontal=horizontal, sangria=1)

    # --- renglones
    def resumen(self, lineas=()):
        """
        El bloque RESULTADO de arriba: estado global, revisiones que no cumplen y las lineas que
        se den, (nombre, formula) — por ejemplo («Armado =», 'co_txt_armado'). Se llama antes de
        los apartados.
        """
        self.apartado("RESULTADO")
        estado = self._avanza()
        cuantas = self._avanza()
        self._resumen = (estado, cuantas)
        for etiqueta, formula in lineas:
            f = self._avanza()
            self.h.poner(f, 2, etiqueta, estilo=self.s_nombre)
            self.h.poner(f, 3, formula=formula, estilo=self.estilo_valor("@", destacado=True))
            self.h.combinar(f, 3, f, 5)
        self.fila += 1

    def apartado(self, titulo):
        f = self._avanza(18.95)
        self.h.poner(f, 2, titulo, estilo=self.s_apartado)
        self.h.combinar(f, 2, f, 5)
        self.fila += 1
        return f

    def dato(self, etiqueta, valor, unidad=None, formato="0.00", nombre=None, nota=None, opciones=None):
        """Un dato: lo escribe el usuario (o lo elige de la lista «opciones»)."""
        f = self._avanza()
        self.h.poner(f, 2, etiqueta, estilo=self.s_nombre)
        self.h.poner(f, 3, valor, estilo=self.estilo_valor("@" if isinstance(valor, str) else formato, unidad, dato=True))
        if opciones:
            self.h.lista(f, 3, opciones)
        if nota:
            self.h.poner(f, 5, nota, estilo=self.s_nota)
        return self._nombre(nombre, f)

    def resultado(self, etiqueta, formula, unidad=None, formato="0.00", nombre=None, nota=None, destacado=False, texto=False):
        """Un resultado: una formula. «texto»: la formula da un texto (sin formato de numero)."""
        f = self._avanza()
        self.h.poner(f, 2, etiqueta, estilo=self.s_nombre)
        self.h.poner(f, 3, formula=formula, estilo=self.estilo_valor("@" if texto else formato, None if texto else unidad, destacado=destacado))
        if nota:
            self.h.poner(f, 5, nota, estilo=self.s_nota)
        return self._nombre(nombre, f)

    def revision(self, etiqueta, relacion, nota=None, nombre=None, estado=None, formato='"D/C = "0.00'):
        """
        Una revision: en C la relacion demanda/capacidad (formula) y en D «CUMPLE» si no pasa de
        1. «estado»: otra formula para D (por ejemplo 'IF(co_pu<=0,"N/A",IF(C80<=1,"CUMPLE","NO CUMPLE"))');
        en ella, «{C}» se cambia por la celda de la relacion.
        """
        f = self._avanza()
        c = ref(f, 3)
        self.h.poner(f, 2, etiqueta, estilo=self.s_nombre_neg)
        self.h.poner(f, 3, formula=relacion, estilo=self.estilo_valor(formato, destacado=True))
        self.h.poner(f, 4, formula=(estado.replace("{C}", c) if estado else f'IF({c}<=1,"CUMPLE","NO CUMPLE")'), estilo=self.s_rev)
        self.h.condicional_mayor_que_1(f, 3)
        if nota:
            self.h.poner(f, 5, nota, estilo=self.s_nota)
        self.revisiones.append(f)
        return self._nombre(nombre, f)

    def revision_si(self, etiqueta, valor, condicion, unidad=None, formato="0.00", nota=None, nombre=None, na=None):
        """
        Una revision de si o no: en C el valor (formula) y en D «CUMPLE» si «condicion» es
        verdadera. «na»: una condicion con la que no aplica («N/A»). En «condicion» y «na»,
        «{C}» es la celda del valor.
        """
        f = self._avanza()
        c = ref(f, 3)
        cond = condicion.replace("{C}", c)
        d = f'IF({cond},"CUMPLE","NO CUMPLE")'
        if na:
            d = f'IF({na.replace("{C}", c)},"N/A",{d})'
        self.h.poner(f, 2, etiqueta, estilo=self.s_nombre_neg)
        self.h.poner(f, 3, formula=valor, estilo=self.estilo_valor(formato, unidad, destacado=True))
        self.h.poner(f, 4, formula=d, estilo=self.s_rev)
        if nota:
            self.h.poner(f, 5, nota, estilo=self.s_nota)
        self.revisiones.append(f)
        return self._nombre(nombre, f)

    def nota(self, texto, alto=None):
        """Un parrafo de texto a lo ancho (B a E)."""
        f = self._avanza(alto or max(16.5, 12.5 * (1 + len(texto) // 120)))
        self.h.poner(f, 2, texto, estilo=self.s_texto)
        self.h.combinar(f, 2, f, 5)
        return f

    def espacio(self, n=1):
        self.fila += n

    def finalizar(self):
        """El resumen, el formato condicional de la columna D y el area de impresion."""
        h = self.h
        if self._resumen and self.revisiones:
            estado, cuantas = self._resumen
            d = f"$D${min(self.revisiones)}:$D${max(self.revisiones)}"
            h.poner(estado, 2, "Estado global =", estilo=self.s_nombre)
            h.poner(estado, 3, formula=f'IF(COUNTIF({d},"NO CUMPLE")=0,"CUMPLE","NO CUMPLE")', estilo=self.s_rev)
            h.poner(estado, 5, "Revise abajo las revisiones en rojo", estilo=self.s_nota)
            h.poner(cuantas, 2, "Revisiones que no cumplen =", estilo=self.s_nombre)
            h.poner(cuantas, 3, formula=f'COUNTIF({d},"NO CUMPLE")', estilo=self.estilo_valor("0", destacado=True))
            h.poner(cuantas, 5, f"De {len(self.revisiones)} revisiones", estilo=self.s_nota)
        h.condicional_cumple(1, 2, self.ultima + 1, 5)
        h.area_impresion = [(1, 1, self.ultima + 1, 6)]
        return self


class TablaEnHoja:
    """
    Una tabla en una hoja (las combinaciones, los puntos de un diagrama): un renglon de
    encabezado con relleno azul claro y N renglones. «columnas»: lista de
    (encabezado, ancho, tipo, formato, unidad) con tipo «dato», «resultado» o «texto».
    celda(i, j) da la referencia de la celda del renglon i (desde 0) y la columna j.
    """

    def __init__(self, libro, hoja, fila, col, columnas, renglones, titulo=None):
        self.lb, self.h, self.fila0, self.col0, self.columnas, self.renglones = libro, hoja, fila, col, columnas, renglones
        es = libro.estilos
        f = fila
        if titulo:
            hoja.poner(f, col, titulo, estilo=es.xf(10, True, relleno=RELLENO_APARTADO))
            hoja.combinar(f, col, f, col + len(columnas) - 1)
            hoja.alto(f, 18.95)
            f += 1
        s_enc = es.xf(8, True, relleno=RELLENO_TABLA, borde="fino", horizontal="center", ajustar=True)
        hoja.alto(f, 30)
        for j, (enc, ancho, *_rest) in enumerate(columnas):
            hoja.poner(f, col + j, enc, estilo=s_enc)
            if ancho:
                hoja.ancho(col + j, ancho)
        self.encabezado = f
        self.primera = f + 1
        self.ultima = f + renglones
        self._estilos = []
        for (enc, ancho, tipo, formato, unidad) in (c + (None,) * (5 - len(c)) for c in columnas):
            fmt = formato_con_unidad(formato or "0.00", unidad)
            if tipo == "dato":
                self._estilos.append(es.xf(9, True, color=VERDE_DATO, relleno=RELLENO_DATO, borde="fino", formato=fmt, horizontal="center"))
            elif tipo == "texto":
                self._estilos.append(es.xf(9, borde="fino", formato="@", horizontal="left", sangria=1))
            else:
                self._estilos.append(es.xf(9, borde="fino", formato=fmt, horizontal="center"))

    def celda(self, i, j, absoluta=False):
        return ref(self.primera + i, self.col0 + j, absoluta)

    def rango_columna(self, j, hoja=True):
        """El rango de toda una columna de la tabla («'HOJA'!$C$12:$C$40»)."""
        r = f"{ref(self.primera, self.col0 + j, True)}:{ref(self.ultima, self.col0 + j, True)}"
        return f"{nombre_de_hoja(self.h.nombre)}!{r}" if hoja else r

    def poner(self, i, j, valor=None, formula=None):
        self.h.poner(self.primera + i, self.col0 + j, valor, formula, self._estilos[j])


def bloque_cadlink_3d(libro, hoja_visible, fila_ancla, col_ancla, seccion, barras, demandas, contorno=None,
                      vista=(-45, 26, 1), hoja_aux="_CADLINK3D"):
    """
    El diagrama de interaccion 3D que CadLink dibuja dentro de la hoja (en su vista de app).

    Escribe en una hoja oculta («_CADLINK3D», auxiliar: no va en la memoria) los datos con que
    CadLink arma la superficie, como formulas que salen de la hoja de calculo, y los nombres
    definidos que CadLink busca:
      CadLink_3D            la celda de la hoja visible donde va el dibujo (su apartado);
      CadLink_3D_Seccion    dos columnas: clave y valor. Claves: Forma (RECTANGULAR,
                            CIRCULAR o POLIGONAL), B y H (cm; la rectangular), D (cm; la
                            circular), Fc y Fy (kg/cm²), Zunchos (SI/NO), Titulo (texto),
                            Tipo (DISENO o NOMINAL);
      CadLink_3D_Barras     tres columnas: X, Y y diametro de cada varilla, cm. En la
                            rectangular desde la esquina de abajo a la izquierda (como las da la
                            tabla de secciones de CadLink); en la circular desde el centro; en la
                            poligonal, en las coordenadas del contorno. Los renglones con
                            diametro vacio o cero no cuentan;
      CadLink_3D_Contorno   (poligonal) dos columnas: X y Y de cada vertice, cm;
      CadLink_3D_Demandas   cinco columnas: nombre, Pu (t, positiva en compresion), Mux y Muy
                            (t·m; Mux comprime la cara +y, Muy la cara +x) y la relacion D/C de
                            la hoja (si esta vacia, CadLink calcula la suya). Los renglones sin
                            nombre no cuentan;
      CadLink_3D_Vista      tres celdas: azimut y elevacion de la vista (grados) y la demanda
                            resaltada (1, 2...). Son datos: los botones del dibujo los cambian.
                            Van EN LA HOJA VISIBLE, a la derecha del area de impresion (columnas H
                            a J del renglon de abajo del ancla): la vista de la hoja de CadLink
                            manda lo que se escribe a la hoja que se ve, y fuera del area de
                            impresion no salen en la memoria.

    «seccion»: lista de (clave, formula o valor); «barras»: lista de (fx, fy, fd) formulas;
    «demandas»: lista de (fnombre, fpu, fmux, fmuy, fdc); «contorno»: lista de (fx, fy).
    Excel no dibuja nada con esto (la hoja lleva sus graficas P-M); es para CadLink.
    """
    h = next((x for x in libro.hojas if x.nombre == hoja_aux), None) or libro.hoja(hoja_aux, oculta=True)
    es = libro.estilos
    s_enc = es.xf(9, True, relleno=RELLENO_APARTADO)
    s_val = es.xf(9, formato="General")
    s_dato = es.xf(9, True, color=VERDE_DATO, relleno=RELLENO_DATO, formato="General")
    h.poner(1, 1, "Datos del diagrama de interacción 3D que dibuja CadLink (no se imprime).", estilo=s_enc)
    h.ancho(1, 14)
    for c in range(2, 7):
        h.ancho(c, 12)
    f = 3

    def vf(hc, fila, col, v):
        if isinstance(v, str) and v.startswith("="):
            hc.poner(fila, col, formula=v[1:], estilo=s_val)
        else:
            hc.poner(fila, col, v, estilo=s_val)

    h.poner(f, 1, "SECCIÓN", estilo=s_enc)
    f += 1
    s0 = f
    for clave, valor in seccion:
        h.poner(f, 1, clave, estilo=s_val)
        vf(h, f, 2, valor)
        f += 1
    libro.nombre("CadLink_3D_Seccion", rango(hoja_aux, s0, 1, f - 1, 2))
    f += 1

    # La vista va en la hoja visible, fuera del area de impresion (ver arriba).
    hv = hoja_visible
    s_vista = es.xf(7, cursiva=True, color=GRIS_NOTA)
    hv.poner(fila_ancla, 8, "Vista 3D (CadLink): azimut, elevación, combinación resaltada", estilo=s_vista)
    for j, v in enumerate(vista):
        hv.poner(fila_ancla + 1, 8 + j, v, estilo=s_dato)
        hv.ancho(8 + j, max(hv.anchos.get(8 + j, 0), 10))
    libro.nombre("CadLink_3D_Vista", rango(hv.nombre, fila_ancla + 1, 8, fila_ancla + 1, 10))

    h.poner(f, 1, "BARRAS", estilo=s_enc)
    for j, enc in enumerate(("X (cm)", "Y (cm)", "Diámetro (cm)")):
        h.poner(f + 1, 1 + j, enc, estilo=s_val)
    f += 2
    b0 = f
    for fila in barras:
        for j, v in enumerate(fila):
            vf(h, f, 1 + j, v)
        f += 1
    libro.nombre("CadLink_3D_Barras", rango(hoja_aux, b0, 1, max(b0, f - 1), 3))
    f += 1

    if contorno:
        h.poner(f, 1, "CONTORNO", estilo=s_enc)
        f += 1
        k0 = f
        for fila in contorno:
            for j, v in enumerate(fila):
                vf(h, f, 1 + j, v)
            f += 1
        libro.nombre("CadLink_3D_Contorno", rango(hoja_aux, k0, 1, f - 1, 2))
        f += 1

    h.poner(f, 1, "DEMANDAS", estilo=s_enc)
    for j, enc in enumerate(("Nombre", "Pu (t)", "Mux (t·m)", "Muy (t·m)", "D/C")):
        h.poner(f + 1, 1 + j, enc, estilo=s_val)
    f += 2
    d0 = f
    for fila in demandas:
        for j, v in enumerate(fila):
            vf(h, f, 1 + j, v)
        f += 1
    libro.nombre("CadLink_3D_Demandas", rango(hoja_aux, d0, 1, max(d0, f - 1), 5))
    libro.nombre("CadLink_3D", rango(hoja_visible.nombre, fila_ancla, col_ancla))
    return h


def hoja_colores(libro, colores, hoja="_COLORES"):
    """
    Los colores de las series de las graficas en el tema claro y en el oscuro de la app.

    Las graficas del libro llevan el color del tema claro (Excel y la memoria son papel blanco,
    como la memoria de STRUCTURAL DESIGN, que «toma siempre los colores del tema claro»). Esta hoja
    oculta da el par del tema oscuro de cada uno con el nombre definido CadLink_Colores: dos
    columnas, el color del tema claro y el del oscuro, «RRGGBB». La vista de la hoja de CadLink
    cambia cada serie al de la segunda columna cuando la app esta en oscuro (AppDeHoja).

    «colores»: lista de (serie, claro, oscuro, variable de STRUCTURAL DESIGN, que es).
    """
    h = libro.hoja(hoja, oculta=True)
    es = libro.estilos
    s_t = es.xf(10, True, relleno=RELLENO_APARTADO)
    s_e = es.xf(8, True, relleno=RELLENO_TABLA, borde="fino", horizontal="center", ajustar=True)
    s_v = es.xf(8, color=GRIS_DESC)
    h.poner(1, 1, "Colores de las series de las gráficas en los temas claro y oscuro de la app (paleta de STRUCTURAL DESIGN, "
                  "desktop_app/src/index.css). No se imprime.", estilo=s_t)
    for j, (e, w) in enumerate((("Serie", 24), ("Tema claro", 12), ("Tema oscuro", 12), ("Variable", 30), ("Qué es", 50))):
        h.poner(3, 1 + j, e, estilo=s_e)
        h.ancho(1 + j, w)
    vistos = {}
    for k, fila in enumerate(colores):
        serie, claro, oscuro = fila[0], fila[1].upper(), fila[2].upper()
        if not (re.fullmatch(r"[0-9A-F]{6}", claro) and re.fullmatch(r"[0-9A-F]{6}", oscuro)):
            raise ValueError(f"Color no valido en «{serie}»: {claro} / {oscuro}")
        # CadLink cambia el color de cada serie por su valor: un mismo color claro no puede tener dos oscuros.
        if vistos.setdefault(claro, oscuro) != oscuro:
            raise ValueError(f"El color {claro} tiene dos pares oscuros ({vistos[claro]} y {oscuro})")
        for j, v in enumerate((serie, claro, oscuro) + tuple(fila[3:5])):
            h.poner(4 + k, 1 + j, v, estilo=s_v)
    libro.nombre("CadLink_Colores", rango(hoja, 4, 2, 3 + len(colores), 3))
    h.color_pestana = "FF7F7F7F"
    return h
