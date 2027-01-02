"""Figuras del manual (recortes de las páginas escaneadas) que acompañan a cada caso."""
import os

CARPETA = os.path.join(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))),
                       "app", "web", "figuras")

POR_CASO = {
    "edificio": [("fig3_2_edificio.jpg", "Fig 3.2 Definición de parámetros de construcciones con planta cerrada")],
    "cabana_a": [("fig3_2_edificio.jpg", "Fig 3.2 Definición de parámetros (techo a dos aguas, γ ≥ 45°: Cpe = 0.8 sen γ)")],
    "arco": [("fig3_11_arco.jpg", "Fig 3.11 Construcciones con cubierta de arco circular")],
    "claros_multiples": [("fig3_9_claros.jpg", "Fig 3.9 Techos a dos aguas con claros múltiples")],
    "sierra": [("fig3_10_sierra.jpg", "Fig 3.10 Construcciones con techos dentados en forma de sierra")],
    "techo_aislado": [("fig3_12_techos_aislados.jpg", "Fig 3.12 Techos aislados")],
    "voladizo": [("fig3_15_voladizo.jpg", "Fig 3.15 Techo o toldo en voladizo")],
    "letrero": [("fig3_16_letrero.jpg", "Fig 3.16 Letrero y muro aislado"),
                ("fig3_17_muros.jpg", "Fig 3.17(a) Muros: zonas para θ = 0°, 45° y 90°")],
    "silo": [("fig3_18_silo.jpg", "Fig 3.18(a) Silos y tanques cilíndricos")],
    "dinamico": [("fig3_2_torre.jpg", "Fig 3.2 Edificio prismático")],
}


def de_resultado(r):
    out = [(os.path.join(CARPETA, f), t) for f, t in POR_CASO.get(r.caso, [])]
    return [(f, t) for f, t in out if os.path.isfile(f)]
