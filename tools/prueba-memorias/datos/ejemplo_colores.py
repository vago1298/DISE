#!/usr/bin/env python3
"""
El segundo libro de prueba de la sección [9] de tools/prueba-memorias (el primero, ejemplo.xlsx, lo
escribe tools/hojas_ntc/ejemplo.py tal cual). Lleva lo que ejemplo.xlsx no trae y que la vista de la
hoja tiene que dibujar bien:

  - una gráfica con una serie de línea y una de solo puntos con #N/A en medio y al final (como las
    demandas que no van en una serie de los libros nuevos: NA());
  - los colores del tema oscuro en el nombre CadLink_Colores (dos columnas, claro y oscuro, RRGGBB,
    como TRABES DUCTILES y ZAPATA COMBINADA);
  - el bloque CadLink_3D de una columna circular con zunchos y una D/C dada por la hoja.

Usa tools/hojas_ntc/libro.py sin cambiarlo.

    python3 tools/prueba-memorias/datos/ejemplo_colores.py tools/prueba-memorias/datos/ejemplo-colores.xlsx

Escrito desde cero para CadLink.
"""
import os
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "hojas_ntc"))

from libro import Grafica, HojaDeCalculo, Libro, TablaEnHoja, bloque_cadlink_3d, rango  # noqa: E402

lb = Libro("Prueba de la vista de la hoja: colores y puntos")
h = HojaDeCalculo(lb, "PRUEBA", "PRUEBA DE LA VISTA DE LA HOJA DE CADLINK",
                  "Una gráfica con puntos que no van (#N/A), los colores del tema oscuro y el diagrama 3D de una columna circular.",
                  prefijo="pr_")
h.apartado("1. DATOS")
h.dato("Diámetro, D =", 50, "cm", formato="0.0", nombre="d")
h.dato("Concreto, f'c =", 300, "kg/cm²", formato="#,##0", nombre="fc")
h.dato("Puntos hasta x =", 3, formato="0.0", nombre="lim")
h.apartado("2. DIAGRAMA DE INTERACCIÓN 3D")
ancla = h.fila
h.espacio(2)
h.resultado("Área, Ag = πD²/4 =", "PI()*pr_d^2/4", "cm²", formato="#,##0.0", nombre="ag")
h.finalizar()

# La tabla de la gráfica: x de 0 a 5; los puntos no van en x = 2 (en medio) ni pasando el límite (al final).
t = TablaEnHoja(lb, h.h, 40, 8, [("x", 8, "dato", "0.0"), ("y = 2x", 8, "resultado", "0.00"), ("puntos", 8, "resultado", "0.00")], 6,
                titulo="TABLA DE LA GRÁFICA")
for i in range(6):
    x = t.celda(i, 0)
    t.poner(i, 0, float(i))
    t.poner(i, 1, formula=f"2*{x}")
    t.poner(i, 2, formula=f"IF(OR({x}=2,{x}>pr_lim),NA(),{x}^2)")

g = h.h.grafica(Grafica("Línea y puntos", (5, 13, 22, 20), "x", "y"))
g.serie("línea", rango("PRUEBA", t.primera, 8, t.ultima, 8), rango("PRUEBA", t.primera, 9, t.ultima, 9), color="334155", ancho=2)
g.serie("puntos", rango("PRUEBA", t.primera, 8, t.ultima, 8), rango("PRUEBA", t.primera, 10, t.ultima, 10), color="DC2626",
        marcador="square", tamano=7, linea=False, color_marcador="6B7280")

# Los colores del tema oscuro, como los libros nuevos (la paleta de STRUCTURAL DESIGN, index.css).
hc = lb.hoja("_COLORES", oculta=True)
for k, (claro, oscuro) in enumerate((("334155", "CBD5E1"), ("6B7280", "98A2AE"), ("DC2626", "DC2626"))):
    hc.poner(4 + k, 2, claro)
    hc.poner(4 + k, 3, oscuro)
lb.nombre("CadLink_Colores", rango("_COLORES", 4, 2, 6, 3))

# El diagrama 3D: columna circular de D cm con 8#6 a D/2 − 6 del centro, con zunchos.
barras = [(f"=(pr_d/2-6)*COS(RADIANS({45 * k}))", f"=(pr_d/2-6)*SIN(RADIANS({45 * k}))", 1.905) for k in range(8)]
bloque_cadlink_3d(lb, h.h, ancla, 2,
                  seccion=[("Forma", "CIRCULAR"), ("D", "=pr_d"), ("Fc", "=pr_fc"), ("Fy", 4200), ("Zunchos", "SI"),
                           ("Titulo", '="Columna circular de "&pr_d&" cm"'), ("Tipo", "DISENO")],
                  barras=barras,
                  demandas=[("C1", 150, 3, 4, ""), ("C2", 80, -6, 2, 0.9), ("", 0, 0, 0, "")],
                  vista=(30, 40, 2))
lb.guardar(sys.argv[1])
print("escrito", sys.argv[1])
