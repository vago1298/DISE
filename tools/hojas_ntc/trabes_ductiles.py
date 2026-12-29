#!/usr/bin/env python3
"""
TRABES DÚCTILES - NTC 2023: el libro de las trabes de marcos de ductilidad media (Q = 3,
capítulo 7) y alta (Q = 4, capítulo 8) de la NTC-Concreto 2023.

El libro de la empresa «TRABES DE CONCRETO - NTC 2023 - CORREGIDO.xlsm» revisa la ductilidad baja
(capítulo 6). Este revisa lo que le falta para Q = 3 y 4 con el armado que ya se eligió: los
requisitos geométricos de 7.3.2 y 8.3.2, el refuerzo longitudinal de 7.3.4 y 8.3.3 (mínimos en los
dos lechos, máximos, corridas, MR⁺ ≥ MR⁻/2 en el paño y ≥ ¼ en toda sección), los momentos
probables Mpr (8.2.4), el cortante por capacidad Ve (8.3.5.1, al que remite 7.3.2.2.1) en los dos
sentidos del sismo con Vc = 0 cuando toca (7.3.3.2, 8.3.5.2), los estribos de la zona confinada de
2h y del centro (7.3.5.2, 8.3.4), la torsión (5.8) y el anclaje en los apoyos (7.3.4.1.3, 8.5).

Las cuentas son las del motor de CadLink (client/src/CadLink.Diseno/Concreto/Vigas: ReglasDeVigas,
SeccionesDeVigas, TramosDeVigas, CortanteDeVigas, TorsionDeVigas y la capa común Flexion), que se
adaptó de motor/core/flexion.py, cortante.py, torsion.py, tramo_continuo.py y detallador_continuo.py
de STRUCTURAL DESIGN (© 2026 Luis Maldonado de la Torre, licencia MIT; ver AGRADECIMIENTOS.md). La
hoja da lo mismo que el motor para los mismos datos: lo prueba tools/prueba-hojas-ntc/TrabesDuctiles.cs.
El libro se escribió desde cero para CadLink con tools/hojas_ntc/libro.py.

Hojas:
  «TRABE DÚCTIL»  la principal (como «ZAPATA CENTRAL»): RESULTADO, datos y revisiones con su inciso;
  «TABLAS»        las capas de acero de cada sección, el equilibrio de cada análisis por
                  compatibilidad de deformaciones, las revisiones de cada sección y lecho, los
                  estribos por zona y el cortante a lo largo del claro (la gráfica);
  «_EQUILIBRIO»   (oculta) la bisección del eje neutro de los doce análisis de sección;
  «_COLORES»      (oculta) los colores de las series de la gráfica en el tema claro y en el oscuro
                  de la app, los de STRUCTURAL DESIGN (desktop_app/src/index.css), con el nombre
                  definido CadLink_Colores (dos columnas: claro y oscuro, RRGGBB).

    python3 tools/hojas_ntc/trabes_ductiles.py [SALIDA.xlsx]

Unidades de la hoja: t, t·m, cm (m en el claro), kg/cm². Por dentro: kg y cm, como el motor.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

from libro import (AZUL, RELLENO_APARTADO, Grafica, HojaDeCalculo, Libro, TablaEnHoja, rango)  # noqa: E402

RAIZ = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
SALIDA = os.path.join(RAIZ, "client", "src", "CadLink.App", "Plantillas", "Hojas", "TRABES DUCTILES - NTC 2023.xlsx")

HOJA = "TRABE DÚCTIL"
TABLAS = "TABLAS"
EQUILIBRIO = "_EQUILIBRIO"
COLORES_HOJA = "_COLORES"

# Las secciones de revisión: los dos paños (las uniones viga–columna), el centro del claro y la
# sección que solo tiene las corridas (la de menor resistencia del tramo, TramosDeVigas).
SECCIONES = [("izq", "Paño izquierdo"), ("cen", "Centro del claro"), ("der", "Paño derecho"), ("cor", "Solo las corridas")]
LECHOS = [("sup", "Superior"), ("inf", "Inferior")]
NOMBRE_SECCION = dict(SECCIONES)
NOMBRE_LECHO = dict(LECHOS)

# De dónde salen las varillas de cada lecho: las corridas de toda la trabe y el bastón de esa
# sección (cantidad, número de varilla).
CORRIDAS = {"sup": ("td_ncs", "td_vcs"), "inf": ("td_nci", "td_vci")}
BASTONES = {("izq", "sup"): ("td_nbsi", "td_vbsi"), ("izq", "inf"): ("td_nbii", "td_vbii"),
            ("cen", "inf"): ("td_nbic", "td_vbic"),
            ("der", "sup"): ("td_nbsd", "td_vbsd"), ("der", "inf"): ("td_nbid", "td_vbid")}

# El momento de diseño que pone en tensión a cada lecho de cada sección (magnitudes, t·m).
MOMENTO = {("izq", "sup"): "td_mni", ("izq", "inf"): "td_mpi", ("cen", "sup"): "td_mnc", ("cen", "inf"): "td_mpc",
           ("der", "sup"): "td_mnd", ("der", "inf"): "td_mpd"}

# Los doce análisis por compatibilidad de deformaciones (3.6): (clave, sección, lecho en tensión,
# ¿probable?). Los probables, con 1.25fy y FR = 1 (8.2.4), solo en los paños.
ANALISIS = [(1, "izq", "sup", False), (2, "izq", "inf", False), (3, "cen", "inf", False), (4, "cen", "sup", False),
            (5, "der", "sup", False), (6, "der", "inf", False), (7, "cor", "inf", False), (8, "cor", "sup", False),
            (9, "izq", "sup", True), (10, "izq", "inf", True), (11, "der", "sup", True), (12, "der", "inf", True)]
ANALISIS_DE = {(s, l, p): k for k, s, l, p in ANALISIS}

ITERACIONES = 60   # de la bisección: el intervalo inicial (0, 2h] queda en 2h/2⁶⁰, a la precisión del doble

# Las varillas que se pueden elegir para el acero longitudinal (corridas, bastones y piel): las corrugadas
# de la tabla C2.4.2, sin el #2. «Quita la varilla del #2 de las trabes en acero longitudinal, déjala en
# estribos porque luego hay que revisar trabes existentes» (el usuario, ronda 7): el estribo no lleva lista y
# acepta el #2 (14.7.3.3 lo revisa), y si un #2 llega a una varilla longitudinal (pegado, o de una macro), la
# revisión «td_rv_n2» lo marca.
VARILLAS_LONGITUDINALES = ["2.5", "3", "4", "5", "6", "8", "10", "12"]

# Los grupos de varillas longitudinales: (su cantidad, su varilla, cómo se dicen).
GRUPOS_LONGITUDINALES = [("ncs", "vcs", "corridas superiores"), ("nci", "vci", "corridas inferiores"),
                         ("nbsi", "vbsi", "bastones superiores izquierdos"), ("nbsd", "vbsd", "bastones superiores derechos"),
                         ("nbii", "vbii", "bastones inferiores izquierdos"), ("nbid", "vbid", "bastones inferiores derechos"),
                         ("nbic", "vbic", "bastones inferiores del centro"), ("npiel", "vpiel", "varillas de piel")]

ALTA = 'td_duc="ALTA"'
MEDIA = 'td_duc="MEDIA"'

# Los colores de STRUCTURAL DESIGN (desktop_app/src/index.css), tema claro y oscuro. La gráfica de
# Excel y de la memoria lleva los del claro: «la hoja de una memoria de cálculo es papel blanco»,
# dice ese archivo. Los del oscuro van en la hoja «_COLORES» para la vista de la app.
COLORES = [
    ("Ve, sismo →", "8E3A8E", "C56AC5", "--sb-vcap1", "cortante por capacidad, sismo hacia la derecha"),
    ("Ve, sismo ←", "2B8FA3", "48B5CA", "--sb-vcap2", "cortante por capacidad, sismo hacia la izquierda"),
    ("Vu del análisis", "4D63C4", "7D93EC", "--sb-mpos-stroke", "envolvente de cortante del análisis"),
    ("VR = FR(Vc + Vs)", "334155", "CBD5E1", "--sb-phi", "resistencia de diseño"),
]


def NUM(x):
    """Un número de varilla o una separación como texto: «6», «2.5» (TEXT con «0.##» deja «6.»)."""
    return f"IF({x}=INT({x}),FIXED({x},0,TRUE),FIXED({x},1,TRUE))"


def TECHO(x):
    """El entero de arriba, como Math.Ceiling: -INT(-x) (ROUNDUP redondea los negativos hacia abajo)."""
    return f"(-INT(-({x})))"


def VARILLA(n, v):
    """«2#6»."""
    return f'{n}&"#"&{NUM(v)}'


# ============================================================================ la hoja principal


class HojaDuctil(HojaDeCalculo):
    """
    HojaDeCalculo con lo que este libro necesita además (sin tocar libro.py, que comparten otros
    libros): revisiones que pueden no aplicar («N/A»), revisiones que resumen una tabla, renglones
    de texto, renglones reservados para la gráfica, el alto de los renglones según su texto y la
    relación D/C de cada revisión copiada fuera del área de impresión (columna H) para decir cuál
    gobierna en el RESULTADO.
    """

    def __init__(self, *a, **k):
        super().__init__(*a, **k)
        self.filas_dc = []

    def _ajustar(self, etiqueta, nota):
        f = self.fila - 1
        lineas_b = math.ceil(len(etiqueta) / 50) if etiqueta else 1
        lineas_e = math.ceil(len(nota) / 60) if nota else 1
        self.h.alto(f, max(16.5, 12.75 * lineas_b + 3, 9.0 * lineas_e + 4))

    def dato(self, etiqueta, valor, unidad=None, formato="0.00", nombre=None, nota=None, opciones=None):
        r = super().dato(etiqueta, valor, unidad, formato, nombre, nota, opciones)
        self._ajustar(etiqueta, nota)
        return r

    def resultado(self, etiqueta, formula, unidad=None, formato="0.00", nombre=None, nota=None, destacado=False, texto=False):
        r = super().resultado(etiqueta, formula, unidad, formato, nombre, nota, destacado, texto)
        self._ajustar(etiqueta, nota)
        return r

    def texto(self, etiqueta, formula, nombre=None, nota=None):
        return self.resultado(etiqueta, formula, nombre=nombre, nota=nota, texto=True)

    def rev(self, etiqueta, relacion, nota=None, nombre=None, na=None, gobierna=False):
        """
        Una revisión D/C; con «na» (condición) dice N/A y su D/C es 0. «gobierna»: es de resistencia
        (demanda contra capacidad) y cuenta para la D/C que gobierna del RESULTADO.
        """
        if na:
            rel = f"IF({na},0,{relacion})"
            est = f'IF({na},"N/A",IF({{C}}<=1,"CUMPLE","NO CUMPLE"))'
        else:
            rel, est = relacion, None
        r = self.revision(etiqueta, rel, nota=nota, nombre=nombre, estado=est)
        if gobierna:
            self.filas_dc.append(self.fila - 1)
        self._ajustar(etiqueta, nota)
        return r

    def rev_tabla(self, etiqueta, rango_dc, rango_estado, nota=None, nombre=None):
        """Una revisión que resume renglones de TABLAS: la mayor D/C y NO CUMPLE si alguno no cumple."""
        est = (f'IF(COUNTIF({rango_estado},"NO CUMPLE")>0,"NO CUMPLE",'
               f'IF(COUNTIF({rango_estado},"CUMPLE")>0,"CUMPLE","N/A"))')
        r = self.revision(etiqueta, f"MAX({rango_dc})", nota=nota, nombre=nombre, estado=est)
        self._ajustar(etiqueta, nota)
        return r

    def rev_si(self, etiqueta, valor, condicion, nota=None, nombre=None, formato="General", unidad=None):
        r = self.revision_si(etiqueta, valor, condicion, unidad=unidad, formato=formato, nota=nota, nombre=nombre)
        self._ajustar(etiqueta, nota)
        return r

    def reservar(self, n):
        """Renglones vacíos (para una gráfica); cuentan para el área de impresión."""
        f = self.fila
        for _ in range(n):
            self._avanza(15)
        return f

    def finalizar(self):
        s = self.lb.estilos.xf(7, cursiva=True, color="FF7F7F7F", formato="0.000")
        self.h.poner(4, 8, "D/C de las revisiones de resistencia (para «Gobierna» del RESULTADO; fuera del área de impresión)",
                     estilo=self.lb.estilos.xf(7, cursiva=True, color="FF7F7F7F"))
        for f in self.filas_dc:
            self.h.poner(f, 8, formula=f'IF(D{f}="N/A",0,IF(ISNUMBER(C{f}),C{f},0))', estilo=s)
        self.h.ancho(8, 9)
        return super().finalizar()


def hoja_principal(lb):
    h = HojaDuctil(
        lb, HOJA, "DISEÑO DE TRABE DE DUCTILIDAD MEDIA Y ALTA, Q = 3 Y 4 (NTC-Concreto 2023)",
        "Revisa una trabe de marco de ductilidad media (Q = 3, capítulo 7) o alta (Q = 4, capítulo 8) con su armado: "
        "requisitos geométricos, refuerzo longitudinal con los momentos resistentes por compatibilidad de deformaciones "
        "en los paños, al centro y con solo las corridas, MR⁺ ≥ MR⁻/2 y ≥ ¼ del mayor de los paños, momentos probables "
        "Mpr (1.25fy, FR = 1), cortante por capacidad Ve en los dos sentidos del sismo, estribos de la zona confinada "
        "(2h) y del centro, torsión y anclaje en los apoyos. Complementa al libro TRABES DE CONCRETO - NTC 2023 "
        "(ductilidad baja), con los mismos datos de ETABS. Algoritmos adaptados de STRUCTURAL DESIGN (Luis Maldonado "
        "de la Torre, licencia MIT; ver AGRADECIMIENTOS.md). Cálculos con la NTC-Concreto 2023.",
        prefijo="td_", unidades="Unidades: t, t·m, cm (claro en m), kg/cm²")
    h.h.alto(2, 60)

    h.resumen([("Trabe =", "td_tx_trabe"), ("Armado =", "td_tx_armado"), ("Estribos =", "td_tx_estribos"),
               ("Cortante por capacidad =", "td_tx_ve"), ("D/C que gobierna =", "td_tx_gob")])

    # ------------------------------------------------------------------ 1. datos y materiales
    h.apartado("1. DATOS GENERALES Y MATERIALES")
    h.dato("Ductilidad de la estructura =", "ALTA", nombre="duc", opciones=["MEDIA", "ALTA"],
           nota="MEDIA: Q = 3, capítulo 7 · ALTA: Q = 4, capítulo 8 (NTC-Sismo, tabla 4.3.1). La baja, con la hoja TRABE")
    h.resultado("Factor de comportamiento sísmico, Q =", 'IF(td_duc="ALTA",4,3)', formato="0", nombre="q",
                nota="NTC-Sismo 4.2.c: el detallado corresponde al mayor Q de las dos direcciones")
    h.dato("Concreto, f'c =", 250, "kg/cm²", formato="#,##0", nombre="fc",
           nota="Tabla 2.2.6.3: al menos 250 kg/cm² en estructuras de ductilidad media y alta")
    h.dato("Tipo de concreto =", "PESO NORMAL", nombre="tipoc", opciones=["PESO NORMAL", "LIGERO"],
           nota="7.2.2.2 y 8.2.3.1: no se permite concreto ligero en elementos que resisten sismo")
    h.dato("Acero longitudinal, fy =", 4200, "kg/cm²", formato="#,##0", nombre="fy",
           nota="Tabla 2.4.2.2.4.a: Grado 42, 56 o 70 (7.2.2.1 y 8.2.3)")
    h.dato("Acero de los estribos, fyt =", 4200, "kg/cm²", formato="#,##0", nombre="fyt")
    h.dato("Tamaño máximo del agregado =", 19, "mm", formato="0", nombre="tma",
           nota="Separaciones libres de 14.2.1 y 14.7.3.2.a")
    h.resultado("Factor del concreto ligero, λ =", 'IF(td_tipoc="PESO NORMAL",1,0.75)', formato="0.00", nombre="lam",
                nota="2.3.3.2: 1 en concreto de peso normal (lo multiplican Vc, Tcr y las longitudes de desarrollo)")
    h.resultado("f''c = 0.85·f'c =", "0.85*td_fc", "kg/cm²", formato="0.0", nombre="fcpp", nota="3.6.1.e")
    h.resultado("β1 =", "IF(td_fc<=300,0.85,MAX(0.65,1.05-td_fc/1400))", formato="0.000", nombre="b1", nota="Ec. 3.6.1")
    h.resultado("Módulo de elasticidad del acero, Es =", "2000000", "kg/cm²", formato="#,##0", nombre="es", nota="2.4.2.2.2")
    h.resultado("Deformación de fluencia, εty =", "IF(ABS(td_fy-4200)<1,0.002,td_fy/td_es)", formato="0.00000", nombre="ety",
                nota="3.8.2.4: 0.002 en barras Grado 42; fy/Es en las demás")
    h.resultado("Grado del acero longitudinal =", "ROUND(td_fy/100,0)", formato="0", nombre="grado")
    h.resultado("√f'c para cortante y torsión =", "SQRT(MIN(td_fc,1000))", "√(kg/cm²)", formato="0.000", nombre="rv",
                nota="5.5.2.4.1: f'c no pasa de 1 000 kg/cm²")
    h.resultado("√f'c para longitudes de desarrollo =", "SQRT(MIN(td_fc,700))", "√(kg/cm²)", formato="0.000", nombre="rd",
                nota="14.4.1.4: el de un concreto de 700 kg/cm² como máximo (26.5)")
    h.resultado("fyt para cortante y torsión =", "MIN(td_fyt,4200)", "kg/cm²", formato="#,##0", nombre="fytv",
                nota="Tabla 2.4.2.2.4.a: a lo más 4 200 kg/cm²")
    h.resultado("fy para el acero longitudinal de torsión =", "MIN(td_fy,4200)", "kg/cm²", formato="#,##0", nombre="fyv")

    # ------------------------------------------------------------------ 2. geometría
    h.apartado("2. GEOMETRÍA DE LA TRABE Y DE SUS APOYOS")
    h.dato("Ancho de la trabe, b =", 30, "cm", formato="0.0", nombre="b")
    h.dato("Peralte total, h =", 60, "cm", formato="0.0", nombre="h")
    h.dato("Recubrimiento libre al estribo, r =", 4, "cm", formato="0.0", nombre="rec",
           nota="4.13: al menos 20 mm y el de la tabla 4.13.3.1 según la exposición")
    h.dato("Claro libre de paño a paño, Ln =", 5.5, "m", formato="0.00", nombre="ln")
    h.dato("Apoyo izquierdo =", "EXTREMO", nombre="apizq", opciones=["CONTINUO", "EXTREMO"],
           nota="EXTREMO: columna de orilla, las varillas terminan en ella con doblez · CONTINUO: la trabe sigue")
    h.dato("Apoyo derecho =", "CONTINUO", nombre="apder", opciones=["CONTINUO", "EXTREMO"])
    h.dato("Columnas de apoyo: lado paralelo a la trabe, c1 =", 50, "cm", formato="0.0", nombre="c1",
           nota="El peralte del nudo (8.5.2.5) y el lugar del doblez en un apoyo extremo")
    h.dato("Columnas de apoyo: lado normal a la trabe, c2 =", 50, "cm", formato="0.0", nombre="c2",
           nota="bw no excede el ancho de la columna (7.3.2.1.c, 8.3.2.3); 0 si no se revisa")
    h.dato("Recubrimiento de las columnas hasta su núcleo =", 4, "cm", formato="0.0", nombre="recn",
           nota="7.3.4.1.3 y 8.5.6.1: el anclaje se mide desde el paño del núcleo confinado")
    h.dato("Excentricidad entre el eje de la trabe y el de la columna, e =", 0, "cm", formato="0.0", nombre="exc")
    h.dato("Separación entre apoyos laterales de la trabe, Ls =", 0, "m", formato="0.00", nombre="ls",
           nota="0: el claro libre (las columnas o las trabes que llegan)")
    h.dato("¿Trabe del perímetro de la estructura? =", "NO", nombre="perim", opciones=["SI", "NO"],
           nota="6.3.7.7.1: refuerzo de integridad estructural")
    h.resultado("Claro libre, Ln =", "td_ln*100", "cm", formato="0.0", nombre="lncm")
    h.resultado("Área bruta, Ag = b·h =", "td_b*td_h", "cm²", formato="#,##0.0", nombre="ag")
    h.resultado("Separación entre apoyos laterales que se revisa, Ls =", "IF(td_ls>0,td_ls,td_ln)", "m", formato="0.00",
                nombre="lsu")

    # ------------------------------------------------------------------ 3. armado longitudinal
    h.apartado("3. ARMADO LONGITUDINAL (varilla: número de octavos de pulgada; cantidad 0 = no lleva)")
    var = '"#"General'
    h.dato("Corridas superiores: número de varillas =", 2, formato="0", nombre="ncs",
           nota="De paño a paño, en la capa pegada al estribo (como en la hoja TRABE)")
    h.dato("Corridas superiores: varilla =", 6, formato=var, nombre="vcs", opciones=VARILLAS_LONGITUDINALES,
           nota="Corridas, bastones y piel: del #2.5 en adelante; el #2 es solo para estribos (revisión en 8)")
    h.dato("Corridas inferiores: número de varillas =", 3, formato="0", nombre="nci")
    h.dato("Corridas inferiores: varilla =", 6, formato=var, nombre="vci", opciones=VARILLAS_LONGITUDINALES)
    h.dato("Bastones superiores del extremo izquierdo: número =", 2, formato="0", nombre="nbsi")
    h.dato("Bastones superiores del extremo izquierdo: varilla =", 6, formato=var, nombre="vbsi", opciones=VARILLAS_LONGITUDINALES)
    h.dato("Bastones superiores del extremo derecho: número =", 2, formato="0", nombre="nbsd")
    h.dato("Bastones superiores del extremo derecho: varilla =", 6, formato=var, nombre="vbsd", opciones=VARILLAS_LONGITUDINALES)
    h.dato("Bastones inferiores del extremo izquierdo: número =", 0, formato="0", nombre="nbii",
           nota="Los que pide MR⁺ en el paño por la inversión del sismo")
    h.dato("Bastones inferiores del extremo izquierdo: varilla =", 5, formato=var, nombre="vbii", opciones=VARILLAS_LONGITUDINALES)
    h.dato("Bastones inferiores del extremo derecho: número =", 0, formato="0", nombre="nbid")
    h.dato("Bastones inferiores del extremo derecho: varilla =", 5, formato=var, nombre="vbid", opciones=VARILLAS_LONGITUDINALES)
    h.dato("Bastones inferiores del centro del claro: número =", 0, formato="0", nombre="nbic")
    h.dato("Bastones inferiores del centro del claro: varilla =", 5, formato=var, nombre="vbic", opciones=VARILLAS_LONGITUDINALES)
    h.dato("Los bastones van en la =", "PRIMERA CAPA", nombre="capa", opciones=["PRIMERA CAPA", "SEGUNDA CAPA"],
           nota="PRIMERA: entre las corridas · SEGUNDA: en cama a max(db; 2.5 cm) libres (14.2.2), como los dibuja CadLink")
    h.dato("Varillas de piel en cada cara lateral (si h > 90 cm) =", 0, formato="0", nombre="npiel",
           nota="6.3.7.2.3; no se cuentan a flexión")
    h.dato("Varillas de piel: varilla =", 4, formato=var, nombre="vpiel", opciones=VARILLAS_LONGITUDINALES)
    for s, nombre in SECCIONES:
        h.texto(f"{nombre} =", f'"Arriba "&td_txl_{s}_sup&" = "&FIXED(td_as_{s}_sup,2,TRUE)&" cm², d = "&FIXED(td_d_{s}_sup,2,TRUE)'
                               f'&" cm · Abajo "&td_txl_{s}_inf&" = "&FIXED(td_as_{s}_inf,2,TRUE)&" cm², d = "&FIXED(td_d_{s}_inf,2,TRUE)&" cm"',
                nombre=f"tx_sec_{s}",
                nota="d al centroide del lecho en tensión; capas en TABLAS" if s == "izq" else None)

    # ------------------------------------------------------------------ 4. estribos
    h.apartado("4. ESTRIBOS CERRADOS")
    h.dato("Estribo: varilla =", 3, formato=var, nombre="vest",
           nota="Sin lista: acepta también el #2, para revisar trabes existentes (14.7.3.3 pide el #3)")
    h.dato("Número de ramas en la sección =", 3, formato="0", nombre="ramas")
    h.dato("Separación en la zona confinada, so =", 10, "cm", formato="0.0", nombre="so",
           nota="El primer estribo a no más de 5 cm del paño (7.3.5.2.1.c, 8.3.4.3)")
    h.dato("Separación en el centro del claro, s =", 25, "cm", formato="0.0", nombre="sc")
    h.dato("Longitud de cada zona confinada, desde el paño, Lc =", 120, "cm", formato="0.0", nombre="lc",
           nota="Al menos 2h (7.3.5.2.1.b, 8.3.4.1.a). El alzado de CadLink reparte Ln/4 – Ln/2 – Ln/4")
    h.resultado("Diámetro del estribo, de =", "td_vest*2.54/8", "cm", formato="0.000", nombre="de",
                nota="db = número/8 de pulgada, como CadLink")
    h.resultado("Área de una rama, Ab =", "PI()*td_de^2/4", "cm²", formato="0.000", nombre="ab")
    h.resultado("Área de las ramas, Av = n·Ab =", "td_ramas*td_ab", "cm²", formato="0.000", nombre="av")
    h.resultado("De la cara a las varillas de la capa 1, r + de =", "td_rec+td_de", "cm", formato="0.000", nombre="alp",
                nota="Las varillas de la capa 1 se apoyan en el estribo")
    h.resultado("Ancho libre para las varillas, b − 2(r + de) =", "td_b-2*td_alp", "cm", formato="0.00", nombre="disp")

    # ------------------------------------------------------------------ 5. elementos mecánicos
    h.apartado("5. ELEMENTOS MECÁNICOS DE DISEÑO (envolvente factorizada del análisis, en magnitud)")
    h.dato("Momento negativo en el paño izquierdo, Mu⁻ =", 20, "t·m", nombre="mni", nota="De ETABS, como en la hoja TRABE")
    h.dato("Momento positivo en el paño izquierdo, Mu⁺ =", 8, "t·m", nombre="mpi",
           nota="Por la inversión del sismo; 0 si no lo hay")
    h.dato("Momento positivo al centro del claro, Mu⁺ =", 10, "t·m", nombre="mpc")
    h.dato("Momento negativo al centro del claro, Mu⁻ =", 0, "t·m", nombre="mnc")
    h.dato("Momento negativo en el paño derecho, Mu⁻ =", 18.5, "t·m", nombre="mnd")
    h.dato("Momento positivo en el paño derecho, Mu⁺ =", 7, "t·m", nombre="mpd")
    h.dato("Cortante del análisis en el paño izquierdo, Vu =", 16, "t", nombre="vui",
           nota="El diseño toma el mayor de Ve y este (6.2.3.1.1.b), lineal entre los tres puntos")
    h.dato("Cortante del análisis al centro del claro, Vu =", 6, "t", nombre="vuc")
    h.dato("Cortante del análisis en el paño derecho, Vu =", 15, "t", nombre="vud")
    h.dato("Carga gravitacional para el cortante por capacidad =", "CARGA UNIFORME", nombre="modovg",
           opciones=["CARGA UNIFORME", "CORTANTES"],
           nota="CARGA UNIFORME: Vg = wu·Ln/2 · CORTANTES: el isostático en cada paño, de ETABS")
    h.dato("Carga gravitacional factorizada de la combinación con sismo, wu =", 3.0, "t/m", nombre="wu",
           nota="8.3.5.1: la carga gravitacional con su factor de carga (NTC-Criterios)")
    h.dato("Cortante gravitacional isostático en el paño izquierdo, Vg =", 8.25, "t", nombre="vgid",
           nota="Solo con «CORTANTES»")
    h.dato("Cortante gravitacional isostático en el paño derecho, Vg =", 8.25, "t", nombre="vgdd")
    h.dato("Carga axial de diseño con sismo, Pu =", 0, "t", nombre="pu",
           nota="Compresión positiva; la menor del claro (5.5.3.1.2.b, 8.3.5.2.a)")
    h.dato("Momento torsionante en los extremos, Tu =", 0.5, "t·m", nombre="tue",
           nota="En la sección crítica, a d del paño (6.3.2.5.3)")
    h.dato("Momento torsionante al centro del claro, Tu =", 0.3, "t·m", nombre="tuc")
    h.dato("Tipo de torsión =", "COMPATIBILIDAD", nombre="tipot", opciones=["COMPATIBILIDAD", "EQUILIBRIO"],
           nota="5.8.2.1: la de compatibilidad puede reducirse a Tcr (5.8.2.3)")
    h.resultado("Vg en el paño izquierdo =", 'IF(td_modovg="CARGA UNIFORME",td_wu*td_ln/2,ABS(td_vgid))', "t",
                nombre="vgi", nota="Con carga uniforme, wu·Ln/2")
    h.resultado("Vg en el paño derecho =", 'IF(td_modovg="CARGA UNIFORME",td_wu*td_ln/2,ABS(td_vgdd))', "t", nombre="vgd")

    # ------------------------------------------------------------------ 6. requisitos geométricos
    h.apartado("6. REQUISITOS GENERALES Y GEOMÉTRICOS (7.2, 7.3.2, 8.2, 8.3.1, 8.3.2)")
    h.rev("Revisión: concreto f'c ≥ 250 kg/cm²", "250/td_fc", nombre="rv_fc", nota="Tabla 2.2.6.3 y 6.2.1.1")
    h.rev_si("Revisión: concreto de peso normal (λ = 1)", "td_lam", "{C}>=1",
             nota="7.2.2.2 (media) y 8.2.3.1 (alta)", nombre="rv_lam")
    h.rev("Revisión: carga axial de un miembro a flexión, Pu < f'c·Ag/10", "MAX(0,td_pu)*1000/(td_fc*td_ag/10)",
          nombre="rv_pu", nota="6.3.1.1 y ec. 8.3.1.1: con más carga axial es columna")
    h.rev("Revisión: peralte h ≥ 25 cm", "25/td_h", nombre="rv_h25", nota="6.3.3.1.1: en ningún caso menos de 250 mm")
    h.resultado("Relación h/bw máxima =", 'IF(td_duc="ALTA",6,4)', formato="0", nombre="hbmax",
                nota="Media: 4 (7.3.2.1.b) · Alta: 6 (6.3.2.2; 8.3.2 no la cambia)")
    h.rev("Revisión: relación peralte/ancho, h/bw ≤ máximo", "td_h/td_b/td_hbmax", nombre="rv_hb",
          nota="7.3.2.1.b (media) · 6.3.2.2 (alta)")
    h.resultado("Ancho mínimo de la trabe =", 'IF(td_duc="ALTA",MAX(0.3*td_h,25),25)', "cm", formato="0.0", nombre="bmin",
                nota="Media: 250 mm (7.3.2.1.c) · Alta: el mayor de 0.3h y 250 mm (8.3.2.3)")
    h.rev("Revisión: ancho de la trabe, bw ≥ mínimo", "td_bmin/td_b", nombre="rv_bmin", nota="7.3.2.1.c · 8.3.2.3")
    h.rev("Revisión: ancho de la trabe no mayor que el de la columna, bw ≤ c2", "td_b/td_c2", nombre="rv_bc",
          na="td_c2<=0", nota="7.3.2.1.c · 8.3.2.3")
    h.resultado("Excentricidad máxima =", 'IF(td_duc="ALTA",td_c2/10,td_c2/8)', "cm", formato="0.0", nombre="emax",
                nota="Media: bc/8 (7.3.2.1.d) · Alta: la dimensión de la columna normal a la trabe entre 10 (8.3.2.4)")
    h.rev("Revisión: excentricidad entre ejes, e ≤ máxima", "IF(td_emax>0,ABS(td_exc)/td_emax,IF(td_exc=0,0,99))",
          nombre="rv_exc", na="td_c2<=0", nota="7.3.2.1.d · 8.3.2.4")
    h.rev("Revisión: claro libre, Ln ≥ 4h", "4*td_h/td_lncm", nombre="rv_ln", nota="7.3.2.1.a · 8.3.2.1")
    h.rev("Revisión: separación de apoyos laterales (alta: Ls/bw ≤ 30; media: Ls ≤ 35bw)",
          'IF(td_duc="ALTA",td_lsu*100/td_b/30,td_lsu*100/(35*td_b))', nombre="rv_ls", nota="8.3.2.2 · 6.3.2.7.1.a")
    h.resultado("Peralte mínimo para no calcular deflexiones =",
                'MAX(td_lncm/IF(AND(td_apizq="CONTINUO",td_apder="CONTINUO"),21,IF(OR(td_apizq="CONTINUO",td_apder="CONTINUO"),18.5,16))'
                '*IF(td_fy>4201,0.4+td_fy/7000,1),25)', "cm", formato="0.0", nombre="hmin",
                nota="Tabla 6.3.3.1.1 con el claro libre; ×(0.4 + fy/7 000) con grado mayor que 42 (6.3.3.1.1.1)")
    h.texto("¿Hay que calcular las deflexiones? =",
            'IF(td_h<td_hmin,"SI: h < hmín; con 13.4 (hoja TRABE)","NO: h ≥ hmín (6.3.3.2.1)")', nombre="defl")

    # ------------------------------------------------------------------ 7. flexión
    h.apartado("7. RESISTENCIA A FLEXIÓN DE LAS SECCIONES DE REVISIÓN (3.6 y 5.2)")
    h.nota("MR = FR·Mn con el acero de los dos lechos (el de compresión con su esfuerzo real) y FR de la tabla 3.8.2.2 "
           "según εt. El equilibrio de cada sección está en TABLAS.")
    filas_mu = [("izq", "sup", "mrin", "Paño izquierdo: momento resistente negativo, MR⁻ ="),
                ("izq", "inf", "mrip", "Paño izquierdo: momento resistente positivo, MR⁺ ="),
                ("cen", "inf", "mrcp", "Centro del claro: momento resistente positivo, MR⁺ ="),
                ("cen", "sup", "mrcn", "Centro del claro: momento resistente negativo, MR⁻ ="),
                ("der", "sup", "mrdn", "Paño derecho: momento resistente negativo, MR⁻ ="),
                ("der", "inf", "mrdp", "Paño derecho: momento resistente positivo, MR⁺ =")]
    for s, l, nom, etiqueta in filas_mu:
        k = ANALISIS_DE[(s, l, False)]
        h.resultado(etiqueta, f"td_x{k}_m", "t·m", nombre=nom, destacado=True)
        mu = MOMENTO[(s, l)]
        signo = "⁻" if l == "sup" else "⁺"
        h.rev(f"Revisión: Mu{signo} ≤ MR{signo}, {NOMBRE_SECCION[s].lower()}",
              f"IF(td_{nom}<=0.000000001,99,{mu}/td_{nom})", nombre=f"rv_mu_{s}_{l}", na=f"{mu}<=0",
              nota="5.2.2 y 6.2.3.1.1.a", gobierna=True)
    h.resultado("Solo las corridas: momento resistente positivo, MR⁺ =", f"td_x{ANALISIS_DE[('cor', 'inf', False)]}_m", "t·m",
                nombre="mrkp")
    h.resultado("Solo las corridas: momento resistente negativo, MR⁻ =", f"td_x{ANALISIS_DE[('cor', 'sup', False)]}_m", "t·m",
                nombre="mrkn", nota="La sección de menor resistencia del tramo")

    # Los renglones de la tabla de revisiones por sección (TABLAS) que resume cada revisión: se
    # llenan al armar TABLAS (ver revisiones_por_seccion); aquí, sus rangos.
    r5 = RANGOS_T5
    h.rev_tabla("Revisión: secciones controladas por tensión, εt ≥ εty + 0.003", r5["et"][0], r5["et"][1], nombre="rv_et",
                nota="6.3.3.3.1 (tabla 3.8.2.2); cada sección y sentido en TABLAS")

    # ------------------------------------------------------------------ 8. límites del refuerzo
    h.apartado("8. REFUERZO LONGITUDINAL: MÍNIMOS, MÁXIMOS Y CORRIDAS (6.3.5, 7.3.4, 8.3.3, 14.2)")
    h.resultado("Cuantía máxima de tensión en ductilidad alta =", "IF(td_fy<=4201,0.025,IF(td_fy<=5601,0.02,0.015))",
                formato="0.000", nombre="rhomax", nota="8.3.3.1: 0.025 en Grado 42, 0.020 en 56 y 0.015 en 70")
    h.rev_tabla("Revisión: acero mínimo en cada lecho, As ≥ máx(0.8√f'c; 14)·b·d/fy", r5["min"][0], r5["min"][1],
                nombre="rv_asmin",
                nota="6.3.5.1.2; en alta en los dos lechos de toda sección (8.3.3.1); en media donde hay momento")
    h.rev_tabla("Revisión: acero máximo (media: 75 % del balanceado; alta: cuantía)", r5["max"][0], r5["max"][1],
                nombre="rv_asmax", nota="7.3.4.2.1 con 5.2.1.2 (media) · 8.3.3.1 (alta)")
    h.rev("Revisión: al menos dos barras corridas superiores", "IF(td_ncs>0,2/td_ncs,99)", nombre="rv_ncs",
          nota="7.3.4.1.1 (media) · 8.3.3.1 (alta)")
    h.rev("Revisión: barras corridas superiores del #4 o mayores", "IF(td_ncs>0,1.27/td_db_cor_sup_c,99)", nombre="rv_dcs",
          nota="7.3.4.1.1 · 8.3.3.1")
    h.rev("Revisión: al menos dos barras corridas inferiores", "IF(td_nci>0,2/td_nci,99)", nombre="rv_nci",
          nota="7.3.4.1.1 · 8.3.3.1")
    h.rev("Revisión: barras corridas inferiores del #4 o mayores", "IF(td_nci>0,1.27/td_db_cor_inf_c,99)", nombre="rv_dci",
          nota="7.3.4.1.1 · 8.3.3.1")
    # El #2 en una varilla longitudinal que sí va (cantidad mayor que 0): la lista ya no lo ofrece, pero
    # puede llegar pegado o escrito por una macro. Dice dónde está.
    con2 = [(f"AND(td_{n}>0,td_{v}=2)", txt) for n, v, txt in GRUPOS_LONGITUDINALES]
    donde = "&".join(f'IF({c},", {txt}","")' for c, txt in con2)
    cuantos = "+".join(f"IF({c},1,0)" for c, _ in con2)
    h.rev_si("Revisión: varillas longitudinales del #2.5 o mayores",
             f'IF({cuantos}=0,"Ninguna del #2","El #2 es solo para estribos: "&MID({donde},3,300))', '{C}="Ninguna del #2"',
             nombre="rv_n2", nota="Tabla 2.4.2.2.4.a: a flexión, barras corrugadas (de la #2.5 en adelante, tabla C2.4.2); "
                                  "el #2 es solo para estribos")
    h.resultado("Área máxima de las barras inferiores en las tres secciones =", "MAX(td_as_izq_inf,td_as_cen_inf,td_as_der_inf)",
                "cm²", nombre="asinfmax")
    h.rev("Revisión: corridas inferiores ≥ ¼ del área máxima inferior", "IF(td_as_cor_inf>0,td_asinfmax/4/td_as_cor_inf,99)",
          nombre="rv_acim", na='td_duc<>"MEDIA"', nota="7.3.4.1.1 (solo en media)")
    h.rev("Revisión: refuerzo positivo que entra a los apoyos ≥ ¼ del máximo", "IF(td_as_cor_inf>0,td_asinfmax/4/td_as_cor_inf,99)",
          nombre="rv_610", nota="6.3.7.3.10.2: lo dan las corridas inferiores")
    h.rev("Revisión: integridad, refuerzo positivo continuo ≥ ¼ del máximo", "IF(td_as_cor_inf>0,td_asinfmax/4/td_as_cor_inf,99)",
          nombre="rv_inta", na='td_perim<>"SI"', nota="6.3.7.7.1.a (trabes perimetrales)")
    h.rev("Revisión: integridad, refuerzo negativo continuo ≥ ⅙ del de los apoyos",
          "IF(td_as_cor_sup>0,MAX(td_as_izq_sup,td_as_der_sup)/6/td_as_cor_sup,99)", nombre="rv_intb", na='td_perim<>"SI"',
          nota="6.3.7.7.1.b (trabes perimetrales)")
    h.resultado("Separación máxima de las varillas a tensión, smáx =",
                "MIN(38*2800/(2/3*td_fy)-2.5*td_alp,30*2800/(2/3*td_fy))", "cm", nombre="sagr",
                nota="Tabla 13.6.2 con fs = (2/3)fy (13.6.2.1) y cc = r + de")
    h.rev_tabla("Revisión: separación de las varillas a tensión, s ≤ smáx", r5["agr"][0], r5["agr"][1], nombre="rv_agr",
                nota="6.3.7.2.2 y 13.6.2 (13.6.3 con una sola varilla), donde hay momento")
    h.rev_tabla("Revisión: al menos dos varillas en cada lecho", r5["nv"][0], r5["nv"][1], nombre="rv_nv",
                nota="14.7.1.2: una en cada esquina del estribo")
    h.rev_tabla("Revisión: ancho que ocupan las varillas de cada capa ≤ ancho libre", r5["an"][0], r5["an"][1],
                nombre="rv_ancho", nota="14.2.1: separación libre ≥ máx(2.5 cm; db; 1.5·agregado)")
    piel = ",".join(f"(td_h-2*td_alp-(td_dbmx_{s}_sup+td_dbmx_{s}_inf)/2)/(td_npiel+1)" for s in ("izq", "cen", "der"))
    h.resultado("Separación del refuerzo de piel entre los lechos =", f"MAX({piel})", "cm", nombre="spiel",
                nota="6.3.7.2.3: repartido en toda la altura entre los lechos; la mayor de las tres secciones")
    h.rev("Revisión: refuerzo de piel, separación ≤ smáx", "td_spiel/td_sagr", nombre="rv_piel", na="td_h<=90",
          nota="6.3.7.2.3 y 13.6.2 (solo con h > 90 cm)")

    # ------------------------------------------------------------------ 9. marco dúctil
    h.apartado("9. MOMENTOS RESISTENTES DE MARCO DÚCTIL (7.3.4.1.2 y 8.3.3.2)")
    h.resultado("Mayor MR en los paños de las uniones viga–columna =", "MAX(td_mrin,td_mrip,td_mrdn,td_mrdp)", "t·m",
                nombre="mrmax")
    inc_md = "8.3.3.2 (alta) · 7.3.4.1.2, que contiene a 7.3.3.1 (media)"
    h.rev("Revisión: paño izquierdo, MR⁺ ≥ MR⁻/2", "IF(td_mrip>0,0.5*td_mrin/td_mrip,99)", nombre="rv_mit_izq", nota=inc_md)
    h.rev("Revisión: paño derecho, MR⁺ ≥ MR⁻/2", "IF(td_mrdp>0,0.5*td_mrdn/td_mrdp,99)", nombre="rv_mit_der", nota=inc_md)
    h.resultado("Menor MR⁺ a lo largo de la trabe =", "MIN(td_mrip,td_mrcp,td_mrdp,td_mrkp)", "t·m", nombre="mrpmin",
                nota="Paños, centro y la sección con solo las corridas")
    h.rev("Revisión: MR⁺ ≥ ¼ del mayor de los paños, en toda sección", "IF(td_mrpmin>0,0.25*td_mrmax/td_mrpmin,99)",
          nombre="rv_cua_p", na="td_mrmax<=0", nota=inc_md)
    h.resultado("Menor MR⁻ a lo largo de la trabe =", "MIN(td_mrin,td_mrcn,td_mrdn,td_mrkn)", "t·m", nombre="mrnmin")
    h.rev("Revisión: MR⁻ ≥ ¼ del mayor de los paños, en toda sección", "IF(td_mrnmin>0,0.25*td_mrmax/td_mrnmin,99)",
          nombre="rv_cua_n", na="td_mrmax<=0", nota=inc_md)

    # ------------------------------------------------------------------ 10. Mpr y Ve
    h.apartado("10. MOMENTOS PROBABLES Y CORTANTE POR CAPACIDAD (8.2.4, 8.3.5, 7.3.2.2.1, 7.3.3.2)")
    h.resultado("Paño izquierdo: Mpr⁻ =", f"td_x{ANALISIS_DE[('izq', 'sup', True)]}_m", "t·m", nombre="mprin",
                nota="8.2.4: hipótesis de 3.6 con 1.25fy, FR = 1 y todo el acero de la sección")
    h.resultado("Paño izquierdo: Mpr⁺ =", f"td_x{ANALISIS_DE[('izq', 'inf', True)]}_m", "t·m", nombre="mprip")
    h.resultado("Paño derecho: Mpr⁻ =", f"td_x{ANALISIS_DE[('der', 'sup', True)]}_m", "t·m", nombre="mprdn")
    h.resultado("Paño derecho: Mpr⁺ =", f"td_x{ANALISIS_DE[('der', 'inf', True)]}_m", "t·m", nombre="mprdp")
    h.resultado("Cortante del sismo hacia la izquierda, (Mpr⁻izq + Mpr⁺der)/Ln =", "IF(td_ln>0,(td_mprin+td_mprdp)/td_ln,0)",
                "t", nombre="vs1", nota="Momentos del mismo sentido en los dos extremos (8.3.5.1); cuelga el extremo izquierdo")
    h.resultado("Cortante del sismo hacia la derecha, (Mpr⁺izq + Mpr⁻der)/Ln =", "IF(td_ln>0,(td_mprip+td_mprdn)/td_ln,0)",
                "t", nombre="vs2")
    h.resultado("Ve en el paño izquierdo = máx(|Vg,izq + V←|; |Vg,izq − V→|) =", "MAX(ABS(td_vgi+td_vs1),ABS(td_vgi-td_vs2))",
                "t", nombre="vei", destacado=True, nota="8.3.5.1; Vg lineal entre los paños (exacto con carga uniforme)")
    h.resultado("Ve en el paño derecho = máx(|−Vg,der + V←|; |−Vg,der − V→|) =", "MAX(ABS(-td_vgd+td_vs1),ABS(-td_vgd-td_vs2))",
                "t", nombre="ved", destacado=True)
    h.resultado("Cortante del sismo del sentido que gobierna en el paño izquierdo =",
                "IF(ABS(td_vgi+td_vs1)>=ABS(td_vgi-td_vs2),td_vs1,td_vs2)", "t", nombre="vsi")
    h.resultado("Cortante del sismo del sentido que gobierna en el paño derecho =",
                "IF(ABS(-td_vgd-td_vs2)>=ABS(-td_vgd+td_vs1),td_vs2,td_vs1)", "t", nombre="vsd")
    h.resultado("Carga axial límite para despreciar Vc en alta, Ag·f'c/20 =", "td_ag*td_fc/20/1000", "t", nombre="pu20",
                nota="8.3.5.2.a")
    cond_axial = 'OR(td_duc<>"ALTA",td_pu<td_pu20)'
    h.texto("¿Se desprecia Vc en la zona confinada izquierda? =",
            f'IF(AND({cond_axial},td_vsi>=td_vei/2,td_vei>0),"SI","NO")', nombre="vc0i",
            nota="Si el cortante del sismo es al menos Ve/2 (7.3.3.2; 8.3.5.2 pide además Pu < Ag·f'c/20)")
    h.texto("¿Se desprecia Vc en la zona confinada derecha? =",
            f'IF(AND({cond_axial},td_vsd>=td_ved/2,td_ved>0),"SI","NO")', nombre="vc0d")
    h.nota("La gráfica: la fuerza cortante en magnitud a lo largo del claro, de cada sentido del sismo y del análisis, "
           "contra la resistencia de los estribos de cada zona (puntos en TABLAS). Colores de STRUCTURAL DESIGN.")
    fila_grafica = h.reservar(18)

    # ------------------------------------------------------------------ 11. cortante por zonas
    h.apartado("11. FUERZA CORTANTE Y ESTRIBOS POR ZONAS (5.5, 6.3.7.6, 7.3.5.2, 8.3.4, 14.7.3)")
    h.resultado("Inicio de la zona central, x = Lc =", "td_lc/100", "m", nombre="x0")
    h.resultado("Fin de la zona central, x = Ln − Lc =", "td_ln-td_lc/100", "m", nombre="x1")
    h.texto("¿Hay zona central? =", 'IF(2*td_lc>=td_lncm,"NO: las zonas confinadas cubren el claro","SI")', nombre="hayc")
    h.resultado("Término de la carga axial, Pu/6Ag ≤ 0.05f'c =", "MIN(td_pu*1000/(6*td_ag),0.05*td_fc)", "kg/cm²", formato="0.000",
                nombre="ax", nota="5.5.3.1.2.b")
    zonas = [("i", "izq", "Zona confinada izquierda", "td_so"), ("c", "cen", "Zona central", "td_sc"),
             ("d", "der", "Zona confinada derecha", "td_so")]
    for z, s, titulo, sep in zonas:
        na_c = 'td_hayc<>"SI"' if z == "c" else None
        h.nota(f"{titulo}{' (de Lc a Ln − Lc)' if z == 'c' else ''}:")
        h.resultado(f"{titulo}: peralte efectivo, d =", f"MIN(td_d_{s}_sup,td_d_{s}_inf)", "cm", nombre=f"dz_{z}",
                    nota="El menor de los dos lechos")
        h.resultado(f"{titulo}: cuantía, ρ = mín(As⁺; As⁻)/(bw·d) =", f"MIN(td_as_{s}_sup,td_as_{s}_inf)/(td_b*td_dz_{z})",
                    formato="0.00000", nombre=f"rhoz_{z}")
        vcec = (f"MAX((0.5*td_lam*td_rv+td_ax)*td_b*td_dz_{z},(2*td_lam*td_rhoz_{z}^(1/3)*td_rv+td_ax)*td_b*td_dz_{z})")
        h.resultado(f"{titulo}: Vc de la ecuación =",
                    f"MAX(0,IF({vcec}>1.25*td_rv*td_b*td_dz_{z},1.25*td_rv*td_b*td_dz_{z},"
                    f"IF(AND(td_pu>=0,{vcec}<0.25*td_rv*td_b*td_dz_{z}),0.25*td_rv*td_b*td_dz_{z},{vcec})))/1000",
                    "t", nombre=f"vcr_{z}",
                    nota="El mayor de las ecs. 5.5.3.1.1.a y b, entre 0.25 y 1.25√f'c·bw·d (5.5.3.1.2.a)")
        if z == "i":
            vz = "MAX(ABS(td_vui),td_vei)"
        elif z == "d":
            vz = "MAX(ABS(td_vud),td_ved)"
        else:
            vz = (f'IF(td_hayc<>"SI",0,MAX({diseno("td_x0")},{diseno("td_x1")},'
                  f'IF(AND(td_x0<td_ln/2,td_ln/2<td_x1),{diseno("td_ln/2")},0)))')
        h.resultado(f"{titulo}: fuerza cortante de diseño, V =", vz, "t", nombre=f"vz_{z}", destacado=True,
                    nota=("El mayor de Ve y del Vu del análisis en el paño" if z != "c" else
                          "El mayor en x = Lc, Ln/2 y Ln − Lc"))
        if z == "c":
            vcz = "td_vcr_c"
        else:
            vcz = f'IF(td_vc0{z}="SI",0,td_vcr_{z})'
        h.resultado(f"{titulo}: contribución del concreto, Vc =", vcz, "t", nombre=f"vcz_{z}",
                    nota=None if z == "c" else "0 si se desprecia (7.3.3.2, 8.3.5.2)")
        h.resultado(f"{titulo}: Vs que pide la fuerza cortante, V/FR − Vc =", f"MAX(0,td_vz_{z}/0.75-td_vcz_{z})", "t",
                    nombre=f"vsr_{z}", nota="Si pasa de 1.1√f'c·bw·d, la separación y las ramas se cierran (tabla 6.3.7.6.2.2)")
        h.resultado(f"{titulo}: Vs que dan los estribos, Av·fyt·d/s =", f"IF({sep}>0,td_av*td_fytv*td_dz_{z}/{sep},0)/1000", "t",
                    nombre=f"vse_{z}", nota="Ec. 5.5.3.6.1.b con fyt ≤ 4 200 kg/cm²")
        h.resultado(f"{titulo}: Vs máximo que se cuenta, 2.2√f'c·bw·d =", f"2.2*td_rv*td_b*td_dz_{z}/1000", "t",
                    nombre=f"vsm_{z}", nota="El límite de la sección de 5.5.2.2")
        h.resultado(f"{titulo}: Vs con que se revisa, el menor de los dos =", f"MIN(td_vse_{z},td_vsm_{z})", "t", nombre=f"vsz_{z}")
        h.resultado(f"{titulo}: resistencia, VR = FR(Vc + Vs) =", f"0.75*(td_vcz_{z}+td_vsz_{z})", "t", nombre=f"vrz_{z}",
                    destacado=True, nota="Ec. 5.5.1.1 con FR = 0.75 (tabla 3.8.2.1)")
        h.rev(f"Revisión: {titulo.lower()}, V ≤ VR", f"IF(td_vrz_{z}>0,td_vz_{z}/td_vrz_{z},99)", nombre=f"rv_vr_{z}", na=na_c,
              nota="5.5.1.1 y 6.2.3.1.1.b", gobierna=True)
        if z != "c":
            h.rev(f"Revisión: {titulo.lower()}, dimensiones de la sección, V ≤ FR(Vc + 2.2√f'c·bw·d)",
                  f"td_vz_{z}/(0.75*(td_vcr_{z}+2.2*td_rv*td_b*td_dz_{z}/1000))", nombre=f"rv_dim_{z}", gobierna=True,
                  nota="5.5.2.2 con el Vc de la ecuación: anular Vc no achica la sección (comentario a 8.3.5.2)")
        if z != "c":
            duct = ('IF(td_duc="ALTA","d/4, 15 cm y "&IF(td_grado<=42,6,IF(td_grado<=56,5,4))&"db (8.3.4.3)",'
                    '"d/4, "&IF(td_grado<=42,8,IF(td_grado<=56,6,5))&"db, 24de y 30 cm (7.3.5.2.1.d)")')
        else:
            duct = 'IF(td_duc="ALTA","d/2 (8.3.4.5)","d/2 (7.3.5.2.3)")'
        h.texto(f"{titulo}: límites de la separación =",
                f'"tabla 6.3.7.6.2.2: "&FIXED(td_sl1_{z},1,TRUE)&" · 14.7.3.2.b: "&FIXED(td_sl2_{z},1,TRUE)&" · "&{duct}&": "'
                f'&FIXED(td_sl3_{z},1,TRUE)&IF(td_sl4_{z}<9999," · torsión: "&FIXED(td_sl4_{z},1,TRUE),"")&" cm"',
                nombre=f"txsm_{z}")
        h.resultado(f"{titulo}: separación máxima, smáx =", f"td_smax_{z}", "cm", nombre=f"smz_{z}",
                    nota=("El menor de los límites (detalle en TABLAS)" if z == "i" else None))
        h.rev(f"Revisión: {titulo.lower()}, separación s ≤ smáx", f"{sep}/td_smax_{z}", nombre=f"rv_s_{z}", na=na_c,
              nota=("8.3.4.3 / 7.3.5.2.1.d, 14.7.3.2.b y tabla 6.3.7.6.2.2" if z != "c" else
                    "8.3.4.5 / 7.3.5.2.3, 14.7.3.2.b y tabla 6.3.7.6.2.2"))
        h.rev(f"Revisión: {titulo.lower()}, refuerzo mínimo Av/s ≥ máx(0.2√f'c; 3.5)·bw/fyt",
              f"IF({sep}>0,MAX(0.2*td_rv,3.5)*td_b/td_fytv/(td_av/{sep}),99)", nombre=f"rv_avs_{z}", na=na_c,
              nota="Tabla 6.3.5.4.4")
        h.rev(f"Revisión: {titulo.lower()}, separación libre s − de ≥ 1.5·agregado",
              f"IF({sep}-td_de>0,1.5*td_tma/10/({sep}-td_de),99)", nombre=f"rv_sl_{z}", na=na_c, nota="14.7.3.2.a")
    h.nota("Para toda la trabe:")
    h.resultado("Varilla longitudinal más gruesa de las secciones =",
                "MAX(td_dbmx_izq_sup,td_dbmx_izq_inf,td_dbmx_cen_sup,td_dbmx_cen_inf,td_dbmx_der_sup,td_dbmx_der_inf)", "cm",
                formato="0.000", nombre="dbmaxall")
    h.resultado("Estribo mínimo =", "IF(td_dbmaxall>3.175+0.000000001,4,3)", formato='"#"General', nombre="demin",
                nota="14.7.3.3: #3 con varillas hasta el #10; #4 con mayores")
    h.rev("Revisión: diámetro del estribo", "td_demin*2.54/8/td_de", nombre="rv_dest", nota="14.7.3.3")
    h.resultado("Ramas que pide la norma =", "td_ramreq", formato="0", nombre="ramreq_m")
    h.texto("Por qué esas ramas =", "td_ramtx", nombre="ramtx_m")
    h.rev("Revisión: ramas del estribo", "td_ramreq/td_ramas", nombre="rv_ramas",
          nota="Tabla 6.3.7.6.2.2, 7.3.5.2.1.e, 8.3.4.2 y 14.7.3.4")
    h.rev("Revisión: longitud de cada zona confinada, Lc ≥ 2h", "IF(td_lc>0,2*td_h/td_lc,99)", nombre="rv_lc",
          nota="7.3.5.2.1.b y c · 8.3.4.1.a y 8.3.4.3")
    h.resultado("Estribos en cada zona confinada, el primero a 5 cm del paño =", f"1+{TECHO('MAX(0,td_lc-5)/td_so-1E-9')}",
                "pzas", formato="0", nombre="nest")
    # Sin zona central, CadLink guarda la de las zonas confinadas también al centro (CortanteDeVigas).
    sc_cadlink = 'IF(td_hayc="SI",td_sc,td_so)'
    h.texto("Separación como la guarda CadLink, «So-S-So» =", f'{NUM("td_so")}&"-"&{NUM(sc_cadlink)}&"-"&{NUM("td_so")}',
            nombre="cadlink")
    h.texto("¿El alzado de CadLink (zonas de Ln/4) cubre las zonas confinadas? =",
            'IF(td_lc<=td_lncm/4+0.000000001,"SI","NO: dibuje la zona confinada con su longitud real")', nombre="cubre")
    h.texto("Ganchos de los estribos =",
            '"Estribos cerrados de una pieza con dobleces a 135° y extensión de "&FIXED(MAX(6*td_de,8),1,TRUE)'
            '&" cm (el mayor de 6de y 8 cm), alojando una varilla longitudinal"',
            nombre="tx_gancho", nota="14.3.4, tabla 14.3.2, 14.7.3.1 y 14.7.3.5")
    h.texto("Traslapes del refuerzo longitudinal =",
            'IF(td_duc="ALTA","No dentro de los nudos ni a menos de 2h = "&FIXED(2*td_h,0,TRUE)&" cm de cada paño; fuera de ahí, '
            'con estribos cerrados a no más de "&FIXED(MIN(MIN(td_dz_i,td_dz_d)/4,10),1,TRUE)&" cm (d/4 y 10 cm) en el traslape",'
            '"No dentro de los nudos ni a menos de 2h = "&FIXED(2*td_h,0,TRUE)&" cm de cada paño")',
            nombre="tx_trasl", nota="8.3.3.4 (alta) · 7.3.5.1.2 (media)")
    h.texto("Zonas protegidas en los planos =",
            '"2h = "&FIXED(2*td_h,0,TRUE)&" cm desde cada paño: «Zona protegida – no perforar ni alterar. Q="&td_q&"»"',
            nombre="tx_zp", nota="8.3.1.2 y 8.3.3.3 (alta) · 7.3.2.3 (media)")

    # ------------------------------------------------------------------ 12. torsión
    h.apartado("12. TORSIÓN (5.8, 6.2.3.4, 6.3.5.5, 6.3.7.6.3)")
    h.resultado("Área y perímetro exteriores, Acp = b·h =", "td_b*td_h", "cm²", formato="#,##0.0", nombre="acp")
    h.resultado("pcp = 2(b + h) =", "2*(td_b+td_h)", "cm", formato="0.0", nombre="pcp")
    h.resultado("Núcleo al eje del estribo, x0 = b − 2(r + de/2) =", "MAX(0,td_b-2*(td_rec+td_de/2))", "cm", nombre="x0t")
    h.resultado("y0 = h − 2(r + de/2) =", "MAX(0,td_h-2*(td_rec+td_de/2))", "cm", nombre="y0t")
    h.resultado("Aoh = x0·y0 =", "td_x0t*td_y0t", "cm²", formato="#,##0.0", nombre="aoh")
    h.resultado("ph = 2(x0 + y0) =", "2*(td_x0t+td_y0t)", "cm", nombre="ph")
    h.resultado("Factor de la carga axial =", "IF(td_pu=0,1,SQRT(MAX(0,1+td_pu*1000/(1.1*td_ag*td_rv))))", formato="0.000",
                nombre="fat", nota="Tablas 5.8.2.3.1 y 5.8.2.5.1.a")
    h.resultado("Momento de agrietamiento, Tcr = λ√f'c·Acp²/pcp =", "td_lam*td_rv*td_acp^2/td_pcp*td_fat/100000", "t·m", formato="0.000",
                nombre="tcr", nota="Tabla 5.8.2.3.1")
    h.resultado("Umbral, FR·Tch = 0.75·0.27·Tcr =", "0.75*0.27*td_tcr", "t·m", formato="0.000", nombre="tlim",
                nota="Tabla 5.8.2.5.1.a: con menos Tu la torsión se desprecia (5.8.2.5.1)")
    for z, tu, titulo in (("e", "td_tue", "En los extremos"), ("c", "td_tuc", "Al centro")):
        h.texto(f"{titulo}: ¿se desprecia la torsión? =", f'IF(ABS({tu})<td_tlim,"SI","NO")', nombre=f"tdes_{z}")
        h.resultado(f"{titulo}: Tu de diseño =",
                    f'IF(td_tdes_{z}="SI",0,IF(td_tipot="COMPATIBILIDAD",MIN(ABS({tu}),td_tcr),ABS({tu})))', "t·m",
                    formato="0.000", nombre=f"tud_{z}", nota="De compatibilidad, no más de Tcr (5.8.2.3.1)")
        h.resultado(f"{titulo}: At/s = Tu/(FR·2·Ao·fyt), Ao = 0.85Aoh =",
                    f"IF(td_aoh>0,td_tud_{z}*100000/(0.75*2*0.85*td_aoh*td_fytv),0)", "cm²/cm", formato="0.00000",
                    nombre=f"ats_{z}", nota="5.8.3.2.2 con θ = 45°, de una rama")
        h.resultado(f"{titulo}: acero longitudinal, Al = (At/s)·ph·fyt/fy =", f"td_ats_{z}*td_ph*td_fytv/td_fyv", "cm²",
                    nombre=f"alc_{z}", nota="5.8.3.2.3")
        base = "1.33*td_rv*td_acp/td_fyv"
        h.resultado(f"{titulo}: Al,mín =",
                    f'IF(td_tdes_{z}="SI",0,MAX(0,MIN({base}-td_ats_{z}*td_ph*td_fytv/td_fyv,{base}-1.75*td_b/td_fytv*td_ph*td_fytv/td_fyv)))',
                    "cm²", nombre=f"alm_{z}", nota="6.3.5.5.3")
        h.resultado(f"{titulo}: Al que se suma al de flexión =", f"MAX(td_alc_{z},td_alm_{z})", "cm²", nombre=f"al_{z}",
                    nota="6.2.3.4.3: repartido en el perímetro (6.3.7.5); la hoja no lo descuenta de los lechos")
    # Dimensiones (ec. 5.8.3.1.2.a): en los extremos con el mayor V, el menor d y el menor Vc de las
    # dos zonas confinadas (CortanteDeVigas con TorsionDeVigas.Revisar).
    dim_e = ("SQRT((MAX(td_vz_i,td_vz_d)*1000/(td_b*MIN(td_dz_i,td_dz_d)))^2+(td_tud_e*100000*td_ph/(1.7*td_aoh^2))^2)"
             "/(0.75*(MIN(td_vcz_i,td_vcz_d)*1000/(td_b*MIN(td_dz_i,td_dz_d))+2*td_rv))")
    dim_c = ("SQRT((td_vz_c*1000/(td_b*td_dz_c))^2+(td_tud_c*100000*td_ph/(1.7*td_aoh^2))^2)"
             "/(0.75*(td_vcz_c*1000/(td_b*td_dz_c)+2*td_rv))")
    h.rev("Revisión: extremos, dimensiones por cortante y torsión", dim_e, nombre="rv_tdim_e", na='td_tdes_e="SI"', gobierna=True,
          nota="Ec. 5.8.3.1.2.a: √[(Vu/bw·d)² + (Tu·ph/1.7Aoh²)²] ≤ FR(Vc/bw·d + 2√f'c)")
    h.rev("Revisión: centro, dimensiones por cortante y torsión", dim_c, nombre="rv_tdim_c", na='td_tdes_c="SI"', gobierna=True,
          nota="Ec. 5.8.3.1.2.a")
    for z, s, titulo, sep in zonas:
        tz = "c" if z == "c" else "e"
        # La zona central no se revisa si las confinadas cubren el claro (CortanteDeVigas, sinCentro).
        na = 'OR(td_tdes_c="SI",td_hayc<>"SI")' if z == "c" else 'td_tdes_e="SI"'
        avs = f"MAX(0,td_vz_{z}-0.75*td_vcz_{z})*1000/(0.75*td_fytv*td_dz_{z})"
        h.rev(f"Revisión: {titulo.lower()}, estribo cerrado 2Ab/s ≥ (2/n)Av/s + 2At/s",
              f"IF({sep}>0,((2/td_ramas)*{avs}+2*td_ats_{tz})/(2*td_ab/{sep}),99)", nombre=f"rv_tst_{z}", na=na, gobierna=True,
              nota="5.8.3.2.2 y 6.2.3.4.3: las ramas exteriores llevan la torsión y su parte del cortante")
        h.rev(f"Revisión: {titulo.lower()}, separación de los estribos de torsión ≤ el menor de ph/8 y 30 cm",
              f"{sep}/MIN(td_ph/8,30)", nombre=f"rv_tsp_{z}", na=na, nota="6.3.7.6.3.3")
        h.rev(f"Revisión: {titulo.lower()}, (Av + 2At)/s ≥ máx(0.2√f'c; 3.5)·bw/fyt",
              f"IF({sep}>0,MAX(0.2*SQRT(td_fc),3.5)*td_b/td_fytv/(td_ramas*td_ab/{sep}),99)", nombre=f"rv_tmin_{z}", na=na,
              nota="6.3.5.5.2, con el área de todas las ramas")

    # ------------------------------------------------------------------ 13. anclaje y nudos
    h.apartado("13. ANCLAJE EN LOS APOYOS Y NUDOS (7.3.4.1.3, 8.5.2.5, 8.5.6.1, 14.4)")
    for lado, ap, s, txt in (("i", "td_apizq", "izq", "izquierdo"), ("d", "td_apder", "der", "derecho")):
        h.resultado(f"Apoyo {txt}: varilla más gruesa que llega al apoyo =",
                    f"MAX(td_db_{s}_sup_c,td_db_{s}_sup_b,td_db_{s}_inf_c,td_db_{s}_inf_b)", "cm", formato="0.000",
                    nombre=f"dba_{lado}", nota="Corridas y bastones de ese extremo")
        h.resultado(f"Apoyo {txt}: longitud con doblez a 90°, Ldh =",
                    f'IF(td_duc="ALTA",MAX(td_fy*td_dba_{lado}/(17*td_rd),8*td_dba_{lado},15),'
                    f"1.25*MAX(0.075*td_fy*td_dba_{lado}/(td_lam*td_rd),8*td_dba_{lado},15))", "cm", nombre=f"ldh_{lado}",
                    nota="Alta: fy·db/(17√f'c) ≥ 8db y 15 cm (ec. 8.5.6.1) · Media: 1.25 veces la de 14.4.3.1 (7.3.4.1.3)")
        h.resultado(f"Apoyo {txt}: disponible, c1 − recubrimiento del núcleo − 5 cm =", "td_c1-td_recn-5", "cm",
                    nombre=f"dispa_{lado}", nota="Desde el paño del núcleo hasta 5 cm de la cara opuesta")
        h.rev(f"Revisión: apoyo {txt}, anclaje con doblez de las varillas que terminan en él",
              f"IF(td_dispa_{lado}>0,td_ldh_{lado}/td_dispa_{lado},99)", nombre=f"rv_anc_{lado}", na=f'{ap}<>"EXTREMO"',
              nota="8.5.6.1 (alta) · 14.4.3.1 y 7.3.4.1.3 (media); solo en un apoyo EXTREMO")
        h.rev(f"Revisión: apoyo {txt}, peralte del nudo paralelo a las varillas ≥ máx(20db; h/2)",
              f"IF(td_c1>0,MAX(IF(td_grado<=42,20,IF(td_grado<=56,26,32))*td_dba_{lado},td_h/2)/td_c1,99)", nombre=f"rv_nudo_{lado}",
              na=f'OR(td_duc<>"ALTA",{ap}<>"CONTINUO")',
              nota="8.5.2.5: 20db en Grado 42 (26db en 56, 32db en 70) y h/2; en alta, en un nudo interior")
    # Ld de las varillas (tabla 14.4.2.4, primer renglón; ψp = 1.3 en las superiores con más de 30 cm
    # de concreto abajo; ×1.25 en media, 7.3.4.1.3): para cortar los bastones con el diagrama de momentos.
    for lecho, dbs, txt, sup in (("s", "MAX(td_db_izq_sup_c,td_db_izq_sup_b,td_db_der_sup_b)", "superior", True),
                                 ("i", "MAX(td_db_izq_inf_c,td_db_izq_inf_b,td_db_der_inf_b,td_db_cen_inf_b)", "inferior", False)):
        h.resultado(f"Varilla {txt} más gruesa =", dbs, "cm", formato="0.000", nombre=f"dbl_{lecho}")
        psi = f"IF(td_h-td_alp-td_dbl_{lecho}>30,1.3,1)" if sup else "1"
        h.resultado(f"Longitud de desarrollo de la varilla {txt} más gruesa, Ld =",
                    f"MAX(td_fy*MIN({psi},1.7)*IF(td_fy<=5200,1,IF(td_fy<=5600,1.15,1.3))/(IF(td_dbl_{lecho}<=1.905+0.000000001,6.6,5.3)"
                    f"*td_lam*td_rd)*td_dbl_{lecho},30)*IF(td_duc=\"MEDIA\",1.25,1)", "cm", nombre=f"ld_{lecho}",
                    nota=("Tabla 14.4.2.4 (ψp = 1.3 con más de 30 cm de concreto abajo); ×1.25 en media (7.3.4.1.3)" if sup else
                          "Tabla 14.4.2.4; ×1.25 en media (7.3.4.1.3). Para los cortes de los bastones (hoja TRABE)"))

    # ------------------------------------------------------------------ 14. textos
    h.apartado("14. TEXTOS DEL RESULTADO")
    h.texto("Texto de la trabe =",
            '"Trabe "&FIXED(td_b,0,TRUE)&" × "&FIXED(td_h,0,TRUE)&" cm · ductilidad "&LOWER(td_duc)&" (Q = "&td_q'
            '&", capítulo "&IF(td_duc="ALTA",8,7)&") · f\'c = "&FIXED(td_fc,0,TRUE)&" · fy = "&FIXED(td_fy,0,TRUE)'
            '&" kg/cm² · Ln = "&FIXED(td_ln,2,TRUE)&" m"', nombre="tx_trabe")
    bs = (f'IF(AND(td_nbsi>0,td_nbsd>0,td_nbsi=td_nbsd,td_vbsi=td_vbsd)," + "&{VARILLA("td_nbsi", "td_vbsi")}&" bastones en los dos extremos",'
          f'IF(td_nbsi>0," + "&{VARILLA("td_nbsi", "td_vbsi")}&" bastones izq.","")&IF(td_nbsd>0," + "&{VARILLA("td_nbsd", "td_vbsd")}&" bastones der.",""))')
    bi = (f'IF(AND(td_nbii>0,td_nbid>0,td_nbii=td_nbid,td_vbii=td_vbid)," + "&{VARILLA("td_nbii", "td_vbii")}&" bastones en los dos extremos",'
          f'IF(td_nbii>0," + "&{VARILLA("td_nbii", "td_vbii")}&" bastones izq.","")&IF(td_nbid>0," + "&{VARILLA("td_nbid", "td_vbid")}&" bastones der.",""))'
          f'&IF(td_nbic>0," + "&{VARILLA("td_nbic", "td_vbic")}&" bastones al centro","")')
    h.texto("Texto del armado =",
            f'"Arriba: "&{VARILLA("td_ncs", "td_vcs")}&" corridas"&{bs}&" · Abajo: "&{VARILLA("td_nci", "td_vci")}&" corridas"&{bi}'
            f'&IF(AND(td_capa="SEGUNDA CAPA",td_nbsi+td_nbsd+td_nbii+td_nbid+td_nbic>0)," (bastones en 2a capa)","")',
            nombre="tx_armado")
    h.texto("Texto de los estribos =",
            f'"E#"&{NUM("td_vest")}&" de "&td_ramas&" ramas @ "&{NUM("td_so")}&" cm en "&FIXED(td_lc,0,TRUE)&" cm desde cada paño ("'
            f'&td_nest&" pzas, el 1º a 5 cm)"&IF(td_hayc="SI"," y @ "&{NUM("td_sc")}&" cm al centro",", que cubren el claro")'
            f'&" · CadLink «"&td_cadlink&"»"',
            nombre="tx_estribos")
    h.texto("Texto del cortante por capacidad =",
            '"Ve = "&FIXED(td_vei,2,TRUE)&" t (izq.) · "&FIXED(td_ved,2,TRUE)&" t (der.) · Vc "'
            '&IF(AND(td_vc0i="SI",td_vc0d="SI"),"= 0 en las dos zonas confinadas",IF(td_vc0i="SI","= 0 en la zona confinada izquierda",'
            'IF(td_vc0d="SI","= 0 en la zona confinada derecha","se cuenta en las zonas confinadas")))'
            '&" ("&IF(td_duc="ALTA","8.3.5.2","7.3.3.2")&")"', nombre="tx_ve")
    f1, f2 = min(h.filas_dc), max(h.filas_dc)
    h.resultado("D/C de resistencia que gobierna =", f"MAX($H${f1}:$H${f2})", formato="0.00", nombre="dcmax")
    h.texto("Revisión que gobierna =",
            f'SUBSTITUTE(INDEX($B${f1}:$B${f2},MATCH(td_dcmax,$H${f1}:$H${f2},0)),"Revisión: ","")', nombre="dccual")
    r1, r2 = min(h.revisiones), max(h.revisiones)
    h.texto("Primera revisión que no cumple =",
            f'IFERROR(SUBSTITUTE(INDEX($B${r1}:$B${r2},MATCH("NO CUMPLE",$D${r1}:$D${r2},0)),"Revisión: ",""),"ninguna")',
            nombre="nocumple")
    h.texto("Texto de lo que gobierna =",
            '"D/C = "&FIXED(td_dcmax,2,TRUE)&" · "&td_dccual&IF(td_nocumple="ninguna",""," · no cumple: "&td_nocumple)',
            nombre="tx_gob")
    h.finalizar()
    return h, fila_grafica


def diseno(x):
    """
    La fuerza cortante de diseño en x (m desde el paño izquierdo), t: el mayor de |Vu| del análisis
    (lineal entre los tres puntos) y de Ve(x) = máx(|Vg(x) + V←|; |Vg(x) − V→|), con Vg lineal entre
    los paños (CortanteDeVigas: Diseno(x) = máx(Vu(x), Ve(x))).
    """
    vg = f"(td_vgi-(td_vgi+td_vgd)*({x})/td_ln)"
    vu = (f"IF(({x})<=td_ln/2,ABS(td_vui)+(ABS(td_vuc)-ABS(td_vui))*({x})/(td_ln/2),"
          f"ABS(td_vuc)+(ABS(td_vud)-ABS(td_vuc))*(({x})-td_ln/2)/(td_ln/2))")
    return f"MAX({vu},ABS({vg}+td_vs1),ABS({vg}-td_vs2))"


# ============================================================================ TABLAS

RANGOS_T5 = {}   # tipo de revisión -> (rango de las D/C, rango de los estados) en TABLAS


class Tablas:
    """La hoja TABLAS: tablas una debajo de otra, con nombres para las celdas que se usan fuera."""

    def __init__(self, lb):
        self.lb = lb
        self.h = lb.hoja(TABLAS)
        es = lb.estilos
        self.h.horizontal = True
        self.h.ancho(1, 2)
        self.h.ancho(2, 40)
        for c in range(3, 16):
            self.h.ancho(c, 11)
        self.h.poner(1, 2, "TABLAS DE LA TRABE DE DUCTILIDAD MEDIA Y ALTA (NTC-Concreto 2023)", estilo=es.xf(14, True))
        self.h.combinar(1, 2, 1, 13)
        self.h.alto(1, 24)
        self.h.poner(2, 2, "Las cuentas que la hoja «TRABE DÚCTIL» resume: las capas de acero de cada sección, el equilibrio de "
                           "cada análisis por compatibilidad de deformaciones (3.6; la bisección está en la hoja oculta "
                           "«_EQUILIBRIO»), las revisiones de cada sección y lecho, los estribos por zona y la fuerza cortante "
                           "a lo largo del claro. Unidades: t, t·m, cm, kg/cm².",
                     estilo=es.xf(8, cursiva=True, color="FF595959", vertical="top", ajustar=True))
        self.h.combinar(2, 2, 2, 13)
        self.h.alto(2, 30)
        self.fila = 4
        self.ultima_col = 13

    def tabla(self, titulo, columnas, n):
        t = TablaEnHoja(self.lb, self.h, self.fila, 2, [(c[0], None) + tuple(c[1:]) for c in columnas], n, titulo=titulo)
        self.fila = t.ultima + 2
        return t

    def nombre(self, t, i, j, nombre):
        self.lb.nombre(nombre, rango(TABLAS, t.primera + i, t.col0 + j))
        return nombre

    def col(self, t, j):
        return rango(TABLAS, t.primera, t.col0 + j, t.ultima, t.col0 + j)


def tablas(lb):
    T = Tablas(lb)
    h = T.h

    # ---------------------------------------------------------------- capas de cada sección
    # Cada lecho de cada sección tiene dos grupos: las corridas (capa 1, pegadas al estribo) y el
    # bastón de esa sección (capa 1, o capa 2 a max(db1; db2; 2.5 cm) libres de la 1: 14.2.2 y la
    # cama de bastones de CadLink, LechoDeBarras.CapasDesdeLaCara). y: del centro del grupo a la cara
    # de su lecho.
    filas = [(s, l, g) for s, _ in SECCIONES for l, _ in LECHOS for g in ("c", "b")]
    t2 = T.tabla("CAPAS DE ACERO DE CADA SECCIÓN (y: del centro de las varillas a la cara de su lecho)",
                 [("Sección · lecho · grupo", "texto"), ("Varillas", "resultado", "0"), ("Varilla", "resultado", '"#"General'),
                  ("db (cm)", "resultado", "0.000"), ("As (cm²)", "resultado", "0.000"), ("Capa", "resultado", "0"),
                  ("y (cm)", "resultado", "0.000")], len(filas))
    for i, (s, l, g) in enumerate(filas):
        fuente = CORRIDAS[l] if g == "c" else BASTONES.get((s, l))
        grupo = "corridas" if g == "c" else ("bastones" if fuente else "sin bastones")
        t2.poner(i, 0, f"{NOMBRE_SECCION[s]} · {NOMBRE_LECHO[l].lower()} · {grupo}")
        base = f"{s}_{l}_{g}"
        n = T.nombre(t2, i, 1, f"td_n_{base}")
        v = T.nombre(t2, i, 2, f"td_v_{base}")
        db = T.nombre(t2, i, 3, f"td_db_{base}")
        a = T.nombre(t2, i, 4, f"td_as_{base}")
        cp = T.nombre(t2, i, 5, f"td_cp_{base}")
        T.nombre(t2, i, 6, f"td_y_{base}")
        t2.poner(i, 1, formula=fuente[0] if fuente else "0")
        t2.poner(i, 2, formula=fuente[1] if fuente else "0")
        t2.poner(i, 3, formula=f"IF({n}>0,{v}*2.54/8,0)")
        t2.poner(i, 4, formula=f"{n}*PI()*{db}^2/4")
        if g == "c":
            t2.poner(i, 5, formula=f"IF({n}>0,1,0)")
            t2.poner(i, 6, formula=f"IF({n}>0,td_alp+{db}/2,0)")
        else:
            dbc = f"td_db_{s}_{l}_c"
            t2.poner(i, 5, formula=f'IF({n}>0,IF(td_capa="PRIMERA CAPA",1,2),0)')
            t2.poner(i, 6, formula=f"IF({n}=0,0,IF({cp}=1,td_alp+{db}/2,td_alp+{dbc}+MAX({dbc},{db},2.5)+{db}/2))")

    # ---------------------------------------------------------------- lechos de cada sección
    lechos = [(s, l) for s, _ in SECCIONES for l, _ in LECHOS]
    t3 = T.tabla("LECHOS DE CADA SECCIÓN (d: de la fibra comprimida al centroide del lecho en tensión)",
                 [("Sección · lecho", "texto"), ("Varillas", "resultado", "0"), ("As (cm²)", "resultado", "0.000"),
                  ("ȳ (cm)", "resultado", "0.000"), ("d (cm)", "resultado", "0.000"), ("En capa 1", "resultado", "0"),
                  ("db mayor capa 1 (cm)", "resultado", "0.000"), ("db menor (cm)", "resultado", "0.000"),
                  ("db mayor (cm)", "resultado", "0.000"), ("Ancho capa 1 (cm)", "resultado", "0.00"),
                  ("Ancho capa 2 (cm)", "resultado", "0.00"), ("s entre centros capa 1 (cm)", "resultado", "0.00"),
                  ("Armado", "texto")], len(lechos))
    for i, (s, l) in enumerate(lechos):
        t3.poner(i, 0, f"{NOMBRE_SECCION[s]} · {NOMBRE_LECHO[l].lower()}")
        c, b = f"{s}_{l}_c", f"{s}_{l}_b"
        nv = T.nombre(t3, i, 1, f"td_nv_{s}_{l}")
        As = T.nombre(t3, i, 2, f"td_as_{s}_{l}")
        yb = T.nombre(t3, i, 3, f"td_yb_{s}_{l}")
        T.nombre(t3, i, 4, f"td_d_{s}_{l}")
        n1 = T.nombre(t3, i, 5, f"td_n1_{s}_{l}")
        dbm1 = T.nombre(t3, i, 6, f"td_dbm1_{s}_{l}")
        T.nombre(t3, i, 7, f"td_dbmn_{s}_{l}")
        T.nombre(t3, i, 8, f"td_dbmx_{s}_{l}")
        T.nombre(t3, i, 9, f"td_an1_{s}_{l}")
        T.nombre(t3, i, 10, f"td_an2_{s}_{l}")
        T.nombre(t3, i, 11, f"td_s1_{s}_{l}")
        T.nombre(t3, i, 12, f"td_txl_{s}_{l}")
        lib = "MAX(2.5,{0},1.5*td_tma/10)"
        t3.poner(i, 1, formula=f"td_n_{c}+td_n_{b}")
        t3.poner(i, 2, formula=f"td_as_{c}+td_as_{b}")
        t3.poner(i, 3, formula=f"IF({As}>0,(td_as_{c}*td_y_{c}+td_as_{b}*td_y_{b})/{As},td_alp)")
        # Sin varillas se supone una #4 en una capa (VigaDeConcreto.PeralteEfectivo).
        t3.poner(i, 4, formula=f"IF({nv}>0,td_h-{yb},td_h-td_alp-1.27/2)")
        t3.poner(i, 5, formula=f"td_n_{c}+IF(td_cp_{b}=1,td_n_{b},0)")
        t3.poner(i, 6, formula=f"MAX(td_db_{c},IF(td_cp_{b}=1,td_db_{b},0))")
        t3.poner(i, 7, formula=f"IF({nv}=0,0,MIN(IF(td_n_{c}>0,td_db_{c},99),IF(td_n_{b}>0,td_db_{b},99)))")
        t3.poner(i, 8, formula=f"MAX(td_db_{c},td_db_{b})")
        t3.poner(i, 9, formula=f"IF({n1}=0,0,td_n_{c}*td_db_{c}+IF(td_cp_{b}=1,td_n_{b}*td_db_{b},0)+({n1}-1)*{lib.format(dbm1)})")
        t3.poner(i, 10, formula=f"IF(td_cp_{b}=2,td_n_{b}*td_db_{b}+(td_n_{b}-1)*{lib.format('td_db_' + b)},0)")
        t3.poner(i, 11, formula=f"IF({n1}<=1,td_b,(td_disp-{dbm1})/({n1}-1))")
        gc = f'IF(td_n_{c}>0,{VARILLA("td_n_" + c, "td_v_" + c)},"")'
        gb = f'IF(td_n_{b}>0,{VARILLA("td_n_" + b, "td_v_" + b)},"")'
        c1 = f'IF(td_cp_{b}=1,{gc}&IF(AND(td_n_{c}>0,td_n_{b}>0)," + ","")&{gb},{gc})'
        t3.poner(i, 12, formula=f'IF(td_cp_{b}=2,{c1}&" + "&{gb}&" (2a capa)",IF(td_nv_{s}_{l}=0,"—",{c1}))')

    # ---------------------------------------------------------------- límites de cada lecho
    t3b = T.tabla("LÍMITES DE CADA LECHO EN TENSIÓN (6.3.5.1.2, 5.2.1.2, 7.3.4.2.1, 8.3.3.1, 14.7.3.4)",
                  [("Sección · lecho", "texto"), ("As,mín (cm²)", "resultado", "0.000"), ("cb (cm)", "resultado", "0.000"),
                   ("As balanceada (cm²)", "resultado", "0.000"), ("75 % del balanceado (cm²)", "resultado", "0.000"),
                   ("ρ = As/(b·d)", "resultado", "0.00000"), ("Ramas por soporte lateral", "resultado", "0")], len(lechos))
    for i, (s, l) in enumerate(lechos):
        o = "inf" if l == "sup" else "sup"
        t3b.poner(i, 0, f"{NOMBRE_SECCION[s]} · {NOMBRE_LECHO[l].lower()}")
        d = f"td_d_{s}_{l}"
        T.nombre(t3b, i, 1, f"td_asmin_{s}_{l}")
        cb = T.nombre(t3b, i, 2, f"td_cb_{s}_{l}")
        asb = T.nombre(t3b, i, 3, f"td_asb_{s}_{l}")
        T.nombre(t3b, i, 4, f"td_asmax_{s}_{l}")
        T.nombre(t3b, i, 5, f"td_rho_{s}_{l}")
        T.nombre(t3b, i, 6, f"td_rsop_{s}_{l}")
        t3b.poner(i, 1, formula=f"MAX(0.8*SQRT(td_fc)/MIN(td_fy,5600),14/MIN(td_fy,5600))*td_b*{d}")
        t3b.poner(i, 2, formula=f"0.003/(0.003+td_fy/td_es)*{d}")
        # 5.2.1.2 con el acero del otro lecho trabajando con su esfuerzo real (ReglasDeVigas.AreaBalanceada).
        ab = f"MIN(td_b1*{cb},td_h)"
        fuerzas = "".join(
            f"+td_as_{s}_{o}_{g}*(MAX(-td_fy,MIN(td_fy,0.003*({cb}-td_y_{s}_{o}_{g})/{cb}*td_es))-IF(td_y_{s}_{o}_{g}<{ab},td_fcpp,0))"
            for g in ("c", "b"))
        t3b.poner(i, 3, formula=f"IF({cb}>0,MAX(0,(td_fcpp*td_b*{ab}{fuerzas})/td_fy),0)")
        t3b.poner(i, 4, formula=f"0.75*{asb}")
        t3b.poner(i, 5, formula=f"IF({d}>0,td_as_{s}_{l}/(td_b*{d}),0)")
        # 14.7.3.4 (y 8.3.4.2 en alta): la varilla de esquina y una sí y otra no, ninguna a más de
        # 15 cm libres de una soportada y, en alta, las soportadas a no más de 35 cm
        # (CortanteDeVigas.RamasPorSoporteLateral, que solo cuenta la capa 1).
        n1, s1, dbm1 = f"td_n1_{s}_{l}", f"td_s1_{s}_{l}", f"td_dbm1_{s}_{l}"
        t3b.poner(i, 6, formula=f'IF({n1}<=2,2,IF(AND({s1}-{dbm1}<=15+1E-9,OR(td_duc<>"ALTA",2*{s1}<=35+1E-9)),'
                                f"1+{TECHO(f'({n1}-1)/2')},{n1}))")

    # ---------------------------------------------------------------- análisis de sección
    # Doce análisis por compatibilidad de deformaciones (Flexion.Resistencia): capas 1 y 2 del lecho
    # en tensión (d desde la fibra comprimida) y capas 3 y 4 del otro lecho (a compresión).
    t4 = T.tabla("ANÁLISIS DE SECCIÓN: CAPAS (d desde la fibra comprimida; 1 y 2 en tensión)",
                 [("Análisis", "texto"), ("fy (kg/cm²)", "resultado", "#,##0"), ("As1 (cm²)", "resultado", "0.000"),
                  ("d1 (cm)", "resultado", "0.000"), ("As2 (cm²)", "resultado", "0.000"), ("d2 (cm)", "resultado", "0.000"),
                  ("As3 (cm²)", "resultado", "0.000"), ("d3 (cm)", "resultado", "0.000"), ("As4 (cm²)", "resultado", "0.000"),
                  ("d4 (cm)", "resultado", "0.000")], len(ANALISIS))
    for i, (k, s, l, prob) in enumerate(ANALISIS):
        o = "inf" if l == "sup" else "sup"
        signo = "negativo" if l == "sup" else "positivo"
        t4.poner(i, 0, f"{k}. {NOMBRE_SECCION[s]}: {'Mpr' if prob else 'MR'} {signo}")
        for j, nom in enumerate(("fy", "as1", "d1", "as2", "d2", "as3", "d3", "as4", "d4"), start=1):
            T.nombre(t4, i, j, f"td_x{k}_{nom}")
        t4.poner(i, 1, formula="1.25*td_fy" if prob else "td_fy")
        t4.poner(i, 2, formula=f"td_as_{s}_{l}_c")
        t4.poner(i, 3, formula=f"td_h-td_y_{s}_{l}_c")
        t4.poner(i, 4, formula=f"td_as_{s}_{l}_b")
        t4.poner(i, 5, formula=f"td_h-td_y_{s}_{l}_b")
        t4.poner(i, 6, formula=f"td_as_{s}_{o}_c")
        t4.poner(i, 7, formula=f"td_y_{s}_{o}_c")
        t4.poner(i, 8, formula=f"td_as_{s}_{o}_b")
        t4.poner(i, 9, formula=f"td_y_{s}_{o}_b")

    t4b = T.tabla("ANÁLISIS DE SECCIÓN: RESULTADOS (3.6, tabla 3.8.2.2; Mpr con 1.25fy y FR = 1, 8.2.4)",
                  [("Análisis", "texto"), ("c (cm)", "resultado", "0.0000"), ("a = β1·c (cm)", "resultado", "0.0000"),
                   ("dt (cm)", "resultado", "0.000"), ("εt", "resultado", "0.00000"), ("FR", "resultado", "0.000"),
                   ("Mn (t·m)", "resultado", "0.000"), ("MR o Mpr (t·m)", "resultado", "0.000")], len(ANALISIS))
    for i, (k, s, l, prob) in enumerate(ANALISIS):
        signo = "negativo" if l == "sup" else "positivo"
        t4b.poner(i, 0, f"{k}. {NOMBRE_SECCION[s]}: {'Mpr' if prob else 'MR'} {signo}")
        c = T.nombre(t4b, i, 1, f"td_x{k}_c")
        a = T.nombre(t4b, i, 2, f"td_x{k}_a")
        dt = T.nombre(t4b, i, 3, f"td_x{k}_dt")
        et = T.nombre(t4b, i, 4, f"td_x{k}_et")
        fr = T.nombre(t4b, i, 5, f"td_x{k}_fr")
        mn = T.nombre(t4b, i, 6, f"td_x{k}_mn")
        T.nombre(t4b, i, 7, f"td_x{k}_m")
        x = f"td_x{k}_"
        t4b.poner(i, 1, formula=f"td_eq{k}")
        t4b.poner(i, 2, formula=f"MIN(td_b1*{c},td_h)")
        t4b.poner(i, 3, formula="MAX(" + ",".join(f"IF({x}as{j}>0,{x}d{j},0)" for j in range(1, 5)) + ")")
        t4b.poner(i, 4, formula=f"IF({dt}>0,0.003*({dt}-{c})/{c},99)")
        t4b.poner(i, 5, formula="1" if prob else
                  f"IF({et}<=td_ety,0.65,IF({et}>=td_ety+0.003,0.9,0.65+0.25*({et}-td_ety)/0.003))")
        # Momento respecto a la fibra comprimida (Flexion.Resistencia): el concreto en a/2 y cada capa
        # en su profundidad; el acero dentro del bloque descuenta el concreto que desplaza.
        capas = "".join(
            f"-{x}as{j}*(MAX(-{x}fy,MIN({x}fy,0.003*({c}-{x}d{j})/{c}*td_es))-IF({x}d{j}<{a},td_fcpp,0))*{x}d{j}"
            for j in range(1, 5))
        t4b.poner(i, 6, formula=f"ABS(-td_fcpp*td_b*{a}*{a}/2{capas})/100000")
        t4b.poner(i, 7, formula=f"{fr}*{mn}")

    # ---------------------------------------------------------------- revisiones por sección
    # Lo que SeccionesDeVigas.Revisar revisa en cada lecho de cada sección. En alta se revisa todo
    # lecho («en toda sección», 8.3.3.1); en media solo el que tiene momento (6.3.5.1.1).
    criticas = [(s, l) for s in ("izq", "cen", "der") for l in ("sup", "inf")]
    renglones = []
    for s, l in criticas:
        renglones.append(("min", s, l))
    renglones += [("min", "cor", "sup"), ("min", "cor", "inf")]
    for chk in ("max", "et", "agr", "nv", "an1", "an2"):
        renglones += [(chk, s, l) for s, l in criticas]
    t5 = T.tabla("REVISIONES DE CADA SECCIÓN Y LECHO (D/C = lo que pide la norma / lo que hay)",
                 [("Revisión · sección · lecho", "texto"), ("¿Aplica?", "texto"), ("Valor", "resultado", "0.0000"),
                  ("Límite", "resultado", "0.0000"), ("D/C", "resultado", "0.000"), ("Estado", "texto"), ("Inciso", "texto")],
                 len(renglones))
    titulos = {"min": "Acero mínimo", "max": "Acero máximo", "et": "εt ≥ εty + 0.003", "agr": "Separación a tensión",
               "nv": "Varillas en el lecho ≥ 2", "an1": "Ancho de la capa 1", "an2": "Ancho de la capa 2"}
    inicio = {}
    for i, (chk, s, l) in enumerate(renglones):
        inicio.setdefault(chk, i)
        mu = MOMENTO.get((s, l), "0")
        en_t = f'OR(td_duc="ALTA",{mu}>0)' if s != "cor" else 'td_duc="ALTA"'
        k = ANALISIS_DE.get((s, l, False))
        n1 = f"td_n1_{s}_{l}"
        if chk == "min":
            aplica, valor, limite = en_t, f"td_as_{s}_{l}", f"td_asmin_{s}_{l}"
            dc = f"IF({valor}>0,({limite})/({valor}),99)"
            inciso = 'IF(td_duc="ALTA","8.3.3.1 y 6.3.5.1.2","6.3.5.1.2")'
        elif chk == "max":
            aplica = en_t
            valor = f'IF(td_duc="ALTA",td_rho_{s}_{l},td_as_{s}_{l})'
            limite = f'IF(td_duc="ALTA",td_rhomax,td_asmax_{s}_{l})'
            dc = f"IF(({limite})>0,({valor})/({limite}),IF(({valor})>0,99,0))"
            inciso = 'IF(td_duc="ALTA","8.3.3.1","7.3.4.2.1")'
        elif chk == "et":
            aplica = f"AND({en_t},td_as_{s}_sup+td_as_{s}_inf>0)"
            valor, limite = f"td_x{k}_et", "td_ety+0.003"
            dc = f"IF({valor}>0,({limite})/{valor},99)"
            inciso = '"6.3.3.3.1"'
        elif chk == "agr":
            aplica = f"AND({mu}>0,{n1}>0)"
            valor, limite = f"IF({n1}>=2,td_s1_{s}_{l},td_b)", "td_sagr"
            dc = f"({valor})/{limite}"
            inciso = f'IF({n1}>=2,"6.3.7.2.2 y 13.6.2","13.6.3")'
        elif chk == "nv":
            aplica, valor, limite = "TRUE", f"td_nv_{s}_{l}", "2"
            dc = f"IF({valor}>0,2/{valor},99)"
            inciso = '"14.7.1.2"'
        elif chk == "an1":
            aplica, valor, limite = f"{n1}>0", f"td_an1_{s}_{l}", "td_disp"
            dc = f"IF({limite}>0,{valor}/{limite},99)"
            inciso = '"14.2.1"'
        else:
            aplica, valor, limite = f"AND(td_cp_{s}_{l}_b=2,td_n_{s}_{l}_b>0)", f"td_an2_{s}_{l}", "td_disp"
            dc = f"IF({limite}>0,{valor}/{limite},99)"
            inciso = '"14.2.1"'
        t5.poner(i, 0, f"{titulos[chk]} · {NOMBRE_SECCION[s].lower()} · {NOMBRE_LECHO[l].lower()}")
        ca = t5.celda(i, 1)
        cdc = t5.celda(i, 4)
        t5.poner(i, 1, formula=f'IF({aplica},"SI","NO")')
        t5.poner(i, 2, formula=valor)
        t5.poner(i, 3, formula=limite)
        t5.poner(i, 4, formula=f'IF({ca}="SI",{dc},"—")')
        t5.poner(i, 5, formula=f'IF({ca}="NO","N/A",IF({cdc}<=1,"CUMPLE","NO CUMPLE"))')
        t5.poner(i, 6, formula=inciso)
        T.nombre(t5, i, 4, f"td_k_{chk}_{s}_{l}")
        T.nombre(t5, i, 5, f"td_e_{chk}_{s}_{l}")
        h.condicional_mayor_que_1(t5.primera + i, t5.col0 + 4)
    h.condicional_cumple(t5.primera, t5.col0 + 5, t5.ultima, t5.col0 + 5)

    def rango_de(chks):
        i0 = min(inicio[c] for c in chks)
        i1 = max(i for i, (c, _, _) in enumerate(renglones) if c in chks)
        return (rango(TABLAS, t5.primera + i0, t5.col0 + 4, t5.primera + i1, t5.col0 + 4),
                rango(TABLAS, t5.primera + i0, t5.col0 + 5, t5.primera + i1, t5.col0 + 5))

    for clave, chks in (("min", ["min"]), ("max", ["max"]), ("et", ["et"]), ("agr", ["agr"]), ("nv", ["nv"]),
                        ("an", ["an1", "an2"])):
        RANGOS_T5[clave] = rango_de(chks)

    # ---------------------------------------------------------------- estribos por zona
    # CortanteDeVigas.Evaluar con los estribos dados: los límites de la separación de cada zona y
    # las ramas que pide cada una.
    zonas = [("i", "izq", "Zona confinada izquierda"), ("c", "cen", "Zona central"), ("d", "der", "Zona confinada derecha")]
    t8 = T.tabla("ESTRIBOS POR ZONA: LÍMITES DE LA SEPARACIÓN Y RAMAS",
                 [("Zona", "texto"), ("db menor (cm)", "resultado", "0.000"), ("Vs que se pide (t)", "resultado", "0.00"),
                  ("¿Vs > 1.1√f'c·bw·d?", "texto"), ("Tabla 6.3.7.6.2.2 (cm)", "resultado", "0.00"),
                  ("14.7.3.2.b (cm)", "resultado", "0.00"), ("Por ductilidad (cm)", "resultado", "0.00"),
                  ("Torsión (cm)", "resultado", "0.00"), ("smáx (cm)", "resultado", "0.00"),
                  ("Ramas a lo ancho", "resultado", "0"), ("Ramas por soporte lateral", "resultado", "0")], len(zonas))
    for i, (z, s, titulo) in enumerate(zonas):
        t8.poner(i, 0, titulo)
        dbz = T.nombre(t8, i, 1, f"td_dbz_{z}")
        vsr = f"td_vsr_{z}"   # el de la hoja principal
        gr = T.nombre(t8, i, 3, f"td_gr_{z}")
        s1 = T.nombre(t8, i, 4, f"td_sl1_{z}")
        s2 = T.nombre(t8, i, 5, f"td_sl2_{z}")
        s3 = T.nombre(t8, i, 6, f"td_sl3_{z}")
        s4 = T.nombre(t8, i, 7, f"td_sl4_{z}")
        T.nombre(t8, i, 8, f"td_smax_{z}")
        T.nombre(t8, i, 9, f"td_ra_{z}")
        T.nombre(t8, i, 10, f"td_rs_{z}")
        d = f"td_dz_{z}"
        # La varilla más delgada de la zona (8db, 6db, 16db): la de los lechos con varillas.
        menor = f"MIN(IF(td_nv_{s}_sup>0,td_dbmn_{s}_sup,99),IF(td_nv_{s}_inf>0,td_dbmn_{s}_inf,99))"
        t8.poner(i, 1, formula=f"IF({menor}=99,1.27,{menor})")
        t8.poner(i, 2, formula=f"td_vsr_{z}")
        t8.poner(i, 3, formula=f'IF({vsr}*1000>1.1*td_rv*td_b*{d},"SI","NO")')
        t8.poner(i, 4, formula=f'IF({gr}="SI",MIN({d}/4,30),MIN({d}/2,60))')
        t8.poner(i, 5, formula=f"MIN(16*{dbz},48*td_de)")
        if z == "c":
            t8.poner(i, 6, formula=f"{d}/2")
        else:
            k_alta = "IF(td_grado<=42,6,IF(td_grado<=56,5,4))"
            k_media = "IF(td_grado<=42,8,IF(td_grado<=56,6,5))"
            t8.poner(i, 6, formula=f'IF(td_duc="ALTA",MIN({d}/4,15,{k_alta}*{dbz}),MIN({d}/4,{k_media}*{dbz},24*td_de,30))')
        tz = "c" if z == "c" else "e"
        t8.poner(i, 7, formula=f'IF(td_tdes_{tz}="NO",MIN(td_ph/8,30),9999)')
        t8.poner(i, 8, formula=f"MIN({s1},{s2},{s3},{s4})")
        # Ramas a lo ancho (tabla 6.3.7.6.2.2): entre ramas no más de d y 60 cm, o d/2 y 30 cm si
        # Vs > 1.1√f'c·bw·d, con el ancho entre las ramas extremas al eje del estribo.
        a_traves = f'IF({gr}="SI",MIN({d}/2,30),MIN({d},60))'
        t8.poner(i, 9, formula="1+" + TECHO(f"(td_b-2*(td_rec+td_de/2))/{a_traves}-1E-9"))
        if z == "c":
            t8.poner(i, 10, formula="0")
        else:
            t8.poner(i, 10, formula=f"MAX(IF(td_nv_{s}_sup>0,td_rsop_{s}_sup,0),IF(td_nv_{s}_inf>0,td_rsop_{s}_inf,0))")
    # Las ramas de toda la trabe: el mayor de lo que pide cada zona, y cuatro en media con bw > 40 cm
    # en las zonas confinadas (7.3.5.2.1.e).
    fr_ = t8.ultima + 1
    h.poner(fr_, 2, "Ramas que pide la norma (el mayor de las zonas; 4 en media con bw > 40 cm, 7.3.5.2.1.e)",
            estilo=lb.estilos.xf(9, True))
    lb.nombre("td_ramreq", rango(TABLAS, fr_, 3))
    h.poner(fr_, 3, formula='MAX(2,td_ra_i,td_ra_c,td_ra_d,td_rs_i,td_rs_d,IF(AND(td_duc="MEDIA",td_b>40),4,0))',
            estilo=lb.estilos.xf(9, True, color=AZUL, formato="0", horizontal="center"))
    lb.nombre("td_ramtx", rango(TABLAS, fr_, 4))
    h.poner(fr_, 4, formula=('IF(td_ramreq=2,"dos ramas como mínimo",IF(td_ramreq=MAX(td_rs_i,td_rs_d),'
                             'IF(td_duc="ALTA","soporte lateral de las varillas a no más de 35 cm (8.3.4.2 y 14.7.3.4)",'
                             '"soporte lateral de la varilla de esquina y de una sí y otra no (7.3.5.2.1.a y 14.7.3.4)"),'
                             'IF(td_ramreq=MAX(td_ra_i,td_ra_c,td_ra_d),"separación de las ramas a lo ancho (tabla 6.3.7.6.2.2)",'
                             '"cuatro ramas con bw > 40 cm (7.3.5.2.1.e)")))'),
            estilo=lb.estilos.xf(8, color="FF595959"))
    T.fila = fr_ + 2

    # ---------------------------------------------------------------- cortante a lo largo del claro
    # Puntos para la gráfica: 5 en cada zona confinada y 11 en la central, con los bordes repetidos
    # para que VR dé el escalón de una zona a otra.
    puntos = [("izq", 0, 4)] * 5 + [("cen", 0, 10)] * 11 + [("der", 0, 4)] * 5
    t6 = T.tabla("FUERZA CORTANTE A LO LARGO DEL CLARO (en magnitud; para la gráfica)",
                 [("Zona", "texto"), ("x (m)", "resultado", "0.000"), ("Vg (t)", "resultado", "0.00"),
                  ("Ve, sismo ← (t)", "resultado", "0.00"), ("Ve, sismo → (t)", "resultado", "0.00"),
                  ("Vu del análisis (t)", "resultado", "0.00"), ("V de diseño (t)", "resultado", "0.00"),
                  ("VR (t)", "resultado", "0.00")], len(puntos))
    lcp = "MIN(td_lc/100,td_ln/2)"
    for i in range(len(puntos)):
        if i < 5:
            zona, x = "Zona confinada izquierda", f"{lcp}*{i}/4"
            vr = "td_vrz_i"
        elif i < 16:
            j = i - 5
            zona, x = "Zona central", f"{lcp}+(td_ln-2*{lcp})*{j}/10"
            vr = "td_vrz_c"
        else:
            j = i - 16
            zona, x = "Zona confinada derecha", f"td_ln-{lcp}+{lcp}*{j}/4"
            vr = "td_vrz_d"
        t6.poner(i, 0, zona)
        cx = t6.celda(i, 1)
        t6.poner(i, 1, formula=x)
        vg = f"IF(td_ln>0,td_vgi-(td_vgi+td_vgd)*{cx}/td_ln,0)"
        t6.poner(i, 2, formula=vg)
        cvg = t6.celda(i, 2)
        t6.poner(i, 3, formula=f"ABS({cvg}+td_vs1)")
        t6.poner(i, 4, formula=f"ABS({cvg}-td_vs2)")
        t6.poner(i, 5, formula=(f"IF(td_ln<=0,0,IF({cx}<=td_ln/2,ABS(td_vui)+(ABS(td_vuc)-ABS(td_vui))*{cx}/(td_ln/2),"
                                f"ABS(td_vuc)+(ABS(td_vud)-ABS(td_vuc))*({cx}-td_ln/2)/(td_ln/2)))"))
        t6.poner(i, 6, formula=f"MAX({t6.celda(i, 3)},{t6.celda(i, 4)},{t6.celda(i, 5)})")
        t6.poner(i, 7, formula=vr)

    h.area_impresion = [(1, 1, T.fila, 15)]
    h.filas_titulo = (1, 2)
    return T, t6


def equilibrio(lb):
    """
    La bisección del eje neutro de cada análisis (Flexion.Resistencia): la fuerza neta crece con c,
    así que se parte el intervalo (0, 2h] a la mitad 60 veces. En cada renglón, c al medio y la
    fuerza neta (compresión positiva, kg): el concreto f''c·b·a con a = β1·c ≤ h y cada capa con
    su esfuerzo elastoplástico, descontando el concreto que desplaza si cae dentro del bloque.
    """
    h = lb.hoja(EQUILIBRIO, oculta=True)
    es = lb.estilos
    s_enc = es.xf(9, True, relleno=RELLENO_APARTADO)
    s_num = es.xf(9, formato="0.000000000")
    s_txt = es.xf(9)
    h.ancho(1, 12)
    for c in range(2, 6):
        h.ancho(c, 16)
    h.poner(1, 1, "Bisección del eje neutro de los análisis de sección (no se imprime). c en cm; fuerza neta en kg.", estilo=s_enc)
    fila = 3
    for k, s, l, prob in ANALISIS:
        x = f"td_x{k}_"
        signo = "negativo" if l == "sup" else "positivo"
        h.poner(fila, 1, f"Análisis {k}: {NOMBRE_SECCION[s]}, {'Mpr' if prob else 'MR'} {signo}", estilo=s_enc)
        for j, t in enumerate(("Iteración", "c inferior", "c superior", "c al medio", "Fuerza neta"), start=1):
            h.poner(fila + 1, j, t, estilo=s_txt)
        r0 = fila + 2
        for it in range(ITERACIONES + 1):
            r = r0 + it
            h.poner(r, 1, it + 1 if it < ITERACIONES else "Final", estilo=s_txt)
            if it == 0:
                h.poner(r, 2, formula="0.000001", estilo=s_num)
                h.poner(r, 3, formula="2*td_h", estilo=s_num)
            else:
                h.poner(r, 2, formula=f"IF(E{r - 1}>0,B{r - 1},D{r - 1})", estilo=s_num)
                h.poner(r, 3, formula=f"IF(E{r - 1}>0,D{r - 1},C{r - 1})", estilo=s_num)
            h.poner(r, 4, formula=f"(B{r}+C{r})/2", estilo=s_num)
            if it < ITERACIONES:
                m = f"D{r}"
                a = f"MIN(td_b1*{m},td_h)"
                capas = "".join(
                    f"+{x}as{j}*(MAX(-{x}fy,MIN({x}fy,0.003*({m}-{x}d{j})/{m}*td_es))-IF({x}d{j}<{a},td_fcpp,0))"
                    for j in range(1, 5))
                h.poner(r, 5, formula=f"td_fcpp*td_b*{a}{capas}", estilo=s_num)
        lb.nombre(f"td_eq{k}", rango(EQUILIBRIO, r0 + ITERACIONES, 4))
        fila = r0 + ITERACIONES + 2
    return h


def colores(lb):
    """
    Los colores de las series de la gráfica en los dos temas de la app, los de STRUCTURAL DESIGN
    (desktop_app/src/index.css, :root y .dark). Excel y la memoria (papel blanco) usan los del
    claro, que son los que lleva la gráfica. Nombre definido CadLink_Colores: dos columnas, el color
    del tema claro (el de la serie en la gráfica) y el del oscuro, RRGGBB, para que la vista de la
    hoja cambie el color de cada serie cuando pinta en oscuro (el mismo nombre y la misma forma que
    usa el libro de la zapata combinada).
    """
    h = lb.hoja(COLORES_HOJA, oculta=True)
    es = lb.estilos
    s_enc = es.xf(9, True, relleno=RELLENO_APARTADO)
    s_txt = es.xf(9)
    h.ancho(1, 22)
    for c in (2, 3):
        h.ancho(c, 14)
    h.ancho(4, 20)
    h.ancho(5, 48)
    h.poner(1, 1, "Colores de las series de la gráfica en los temas claro y oscuro de la app (paleta de STRUCTURAL DESIGN, "
                  "desktop_app/src/index.css). No se imprime.", estilo=s_enc)
    for j, t in enumerate(("Serie", "Tema claro", "Tema oscuro", "Variable", "Qué es"), start=1):
        h.poner(3, j, t, estilo=s_enc)
    for i, (serie, claro, oscuro, var, que) in enumerate(COLORES):
        f = 4 + i
        for j, v in enumerate((serie, claro, oscuro, var, que), start=1):
            h.poner(f, j, v, estilo=s_txt)
    lb.nombre("CadLink_Colores", rango(COLORES_HOJA, 4, 2, 3 + len(COLORES), 3))
    return h


def grafica(principal, fila, t6):
    g = Grafica("Fuerza cortante a lo largo del claro", (fila, 2, fila + 17, 5),
                "Distancia desde el paño izquierdo (m)", "Fuerza cortante (t)", x_min=0, formato_x="0.0", formato_y="0")
    x = t6.rango_columna(1)
    columnas = {"Ve, sismo →": 4, "Ve, sismo ←": 3, "Vu del análisis": 5, "VR = FR(Vc + Vs)": 7}
    for serie, claro, _oscuro, _var, _que in COLORES:
        g.serie(serie, x, t6.rango_columna(columnas[serie]), color=claro, ancho=2.25 if serie.startswith("VR") else 1.5)
    principal.h.grafica(g)
    return g


def main():
    salida = sys.argv[1] if len(sys.argv) > 1 else SALIDA
    lb = Libro("Trabes de ductilidad media y alta - NTC-Concreto 2023")
    # TABLAS se arma antes que la hoja principal porque la principal resume los rangos de sus
    # revisiones; al final la principal se pone como la primera hoja del libro.
    _, t6 = tablas(lb)
    equilibrio(lb)
    colores(lb)
    principal, fila_grafica = hoja_principal(lb)
    lb.hojas.remove(principal.h)
    lb.hojas.insert(0, principal.h)
    grafica(principal, fila_grafica, t6)
    lb.guardar(salida)
    print("escrito", salida)


if __name__ == "__main__":
    main()
