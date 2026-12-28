#!/usr/bin/env python3
"""
Un libro de ejemplo hecho con libro.py: muestra todo lo que trae (datos, resultados, revisiones,
listas, una tabla, una grafica con una serie de solo puntos y el bloque del diagrama 3D de
CadLink) y sirve para probar que CadLink lo lee y lo calcula.

    python3 tools/hojas_ntc/ejemplo.py SALIDA.xlsx

Escrito desde cero para CadLink.
"""
import sys

from libro import Grafica, HojaDeCalculo, Libro, TablaEnHoja, bloque_cadlink_3d, rango, ref

lb = Libro("Ejemplo de hoja de CadLink")
h = HojaDeCalculo(lb, "EJEMPLO", "EJEMPLO DE HOJA DE CÁLCULO DE CADLINK (NTC-Concreto 2023)",
                  "Hoja de prueba de tools/hojas_ntc/libro.py. Algoritmos adaptados de STRUCTURAL DESIGN "
                  "(Luis Maldonado de la Torre, licencia MIT; ver AGRADECIMIENTOS.md); las cuentas son las de las NTC 2023.", prefijo="ej_")
h.resumen([("Sección =", '"Columna "&TEXT(ej_b,"0")&" × "&TEXT(ej_h,"0")&" cm"')])
h.apartado("1. DATOS")
h.dato("Base, b =", 40, "cm", formato="0.0", nombre="b", nota="Dimensión en x")
h.dato("Altura, h =", 60, "cm", formato="0.0", nombre="h")
h.dato("Concreto, f'c =", 250, "kg/cm²", formato="#,##0", nombre="fc", nota="Tabla 2.2.1")
h.dato("Acero, fy =", 4200, "kg/cm²", formato="#,##0", nombre="fy")
h.dato("Ductilidad =", "BAJA", nombre="duc", opciones=["BAJA", "MEDIA", "ALTA"])
h.apartado("2. CÁLCULOS")
h.resultado("Área bruta, Ag = b·h =", "ej_b*ej_h", "cm²", formato="#,##0.0", nombre="ag")
h.resultado("β1 =", "IF(ej_fc<=300,0.85,MAX(0.65,1.05-ej_fc/1400))", formato="0.000", nombre="b1", nota="Ec. 3.6.1")
h.resultado("Ductilidad elegida =", 'ej_duc&" (capítulo "&CHOOSE(MATCH(ej_duc,{"BAJA","MEDIA","ALTA"},0),6,7,8)&")"', texto=True)
h.revision("Revisión: b ≥ 20 cm", "20/ej_b", nota="5.3.1")
h.revision_si("Revisión: h/b ≤ 4", "ej_h/ej_b", "{C}<=4", formato="0.00", nota="7.4.1")

# Una tabla con SUMPRODUCT de expresiones de rangos, INDEX y MATCH.
t = TablaEnHoja(lb, h.h, 40, 8, [("i", 6, "resultado", "0"), ("x", 10, "dato", "0.00"), ("y = x²", 10, "resultado", "0.00"),
                                  ("|x − 2|", 10, "resultado", "0.00")], 6, titulo="TABLA DE PRUEBA")
for i in range(6):
    t.poner(i, 0, formula=f"{i + 1}")
    t.poner(i, 1, 0.5 * i)
    t.poner(i, 2, formula=f"{t.celda(i, 1)}^2")
    t.poner(i, 3, formula=f"ABS({t.celda(i, 1)}-2)")
X = t.rango_columna(1, hoja=False)
Y = t.rango_columna(2, hoja=False)
h.apartado("3. FUNCIONES DE RANGOS")
h.resultado("SUMPRODUCT((x>1)*ABS(x−2)) =", f"SUMPRODUCT(({X}>1)*ABS({X}-2))", formato="0.000", nombre="sp1", nota="esperado 2.5")
h.resultado("SUMPRODUCT(x, y) =", f"SUMPRODUCT({X},{Y})", formato="0.000", nombre="sp2", nota="esperado 39.0625")
h.resultado("mín(x, 1.2) con ABS (en SUMPRODUCT) =", f"SUMPRODUCT((1.2+{X}-ABS(1.2-{X}))/2)", formato="0.000", nombre="sp3", nota="esperado 5.2")
h.resultado("INDEX/MATCH aproximado (y en x = 1.3) =", f"INDEX({Y},MATCH(1.3,{X},1))", formato="0.000", nombre="im1", nota="esperado 1")
h.resultado("MATCH descendente =", "MATCH(3,{5,4,3,2,1},-1)", formato="0", nombre="im2", nota="esperado 3")
h.resultado("IFERROR(1/0, −1) =", "IFERROR(1/0,-1)", formato="0", nombre="ie")
h.resultado("NA() en una celda =", "NA()", formato="0", nombre="na")
h.resultado("MAX de un rango =", f"MAX({Y})", formato="0.00", nombre="mx", nota="esperado 6.25")
h.finalizar()

g = h.h.grafica(Grafica("y = x²", (5, 13, 22, 20), "x", "y"))
g.serie("y", rango("EJEMPLO", t.primera, 9, t.ultima, 9), rango("EJEMPLO", t.primera, 10, t.ultima, 10), color="334155")
g.serie("puntos", rango("EJEMPLO", t.primera, 9, t.ultima, 9), rango("EJEMPLO", t.primera, 11, t.ultima, 11), color="DC2626",
        marcador="circle", linea=False)

bloque_cadlink_3d(lb, h.h, 30, 2,
                  seccion=[("Forma", "RECTANGULAR"), ("B", "=ej_b"), ("H", "=ej_h"), ("Fc", "=ej_fc"), ("Fy", "=ej_fy"),
                           ("Zunchos", "NO"), ("Titulo", '="Columna "&ej_b&" × "&ej_h'), ("Tipo", "DISENO")],
                  barras=[("=6", "=6", 1.905), ("=ej_b-6", "=6", 1.905), ("=ej_b-6", "=ej_h-6", 1.905), ("=6", "=ej_h-6", 1.905)],
                  demandas=[("COMB1", 100, 5, 2, ""), ("COMB2", 50, 15, -3, "")])
lb.guardar(sys.argv[1])
print("escrito", sys.argv[1])
