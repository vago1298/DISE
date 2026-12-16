"""Revisión de estados límite de servicio (Apéndice 4B, Tabla B.3).

* Distorsión de entrepiso: 1/200 sin elementos no estructurales que puedan dañarse,
  1/500 con elementos no estructurales frágiles.
* Desplazamiento lateral en la azotea: H/500.
Los desplazamientos se obtienen del modelo (SAP2000/ETABS) con las cargas de servicio.
"""
from dataclasses import dataclass, field
from typing import List

from . import tablas
from .resultado import Resultado, Tabla


@dataclass
class Entrepiso:
    nombre: str
    altura: float                 # m
    desplazamiento_rel: float     # desplazamiento relativo del entrepiso, mm
    fragiles: bool = False        # ¿elementos no estructurales que puedan dañarse?


@dataclass
class RevisionServicio:
    direccion: str
    entrepisos: List[Entrepiso] = field(default_factory=list)
    H: float = 0.0
    desplazamiento_azotea: float = 0.0    # mm

    def calcular(self):
        r = Resultado("servicio", f"Estados límite de servicio – dirección {self.direccion}")
        filas = []
        for e in self.entrepisos:
            perm = tablas.DISTORSION_CON_NO_ESTRUCTURALES if e.fragiles else tablas.DISTORSION_SIN_NO_ESTRUCTURALES
            dist = e.desplazamiento_rel / 1000.0 / e.altura if e.altura > 0 else 0.0
            filas.append([e.nombre, f"{e.altura:.2f}", "Sí" if e.fragiles else "No", f"1/{round(1 / perm)}",
                          f"{dist:.6f}", f"{dist / perm:.3f}", "CUMPLE" if dist <= perm else "NO CUMPLE"])
        r.tablas.append(Tabla("Distorsiones de entrepiso (Tabla B.3)",
                              ["Entrepiso", "Altura m", "No estructurales frágiles", "θ permisible", "θ real",
                               "θ real / θ perm", "Resultado"], filas, grupo="Servicio"))
        if self.H > 0:
            perm = self.H * tablas.DESPLAZAMIENTO_LATERAL * 1000
            d = self.desplazamiento_azotea
            r.tablas.append(Tabla("Desplazamiento lateral en la azotea (Tabla B.3)",
                                  ["H m", "Δ permisible = H/500 (mm)", "Δ real (mm)", "Δ real / Δ perm", "Resultado"],
                                  [[f"{self.H:.2f}", f"{perm:.2f}", f"{d:.2f}", f"{d / perm:.3f}",
                                    "CUMPLE" if d <= perm else "NO CUMPLE"]], grupo="Servicio"))
        return r
