"""Estructura común de resultados para reportes, GUI y exportación."""
from dataclasses import dataclass, field
from typing import Callable, List, Optional


@dataclass
class Tabla:
    titulo: str
    columnas: List[str]
    filas: List[list]
    nota: str = ""
    grupo: str = ""          # p. ej. "Estructura principal", "Recubrimientos"


@dataclass
class PatronCarga:
    """Un caso de carga exportable a SAP2000/ETABS.

    presion(punto, normal_ext) -> presión neta en Pa (positiva = empuje hacia la
    superficie), o None si el elemento no recibe carga en este patrón.
    El sistema de coordenadas es el del edificio (x, y, z en m, origen en la
    esquina inferior), con el viento en la dirección `direccion` (vector unitario).
    """
    nombre: str
    descripcion: str
    direccion: tuple
    presion: Callable = None
    fuerzas_nivel: list = None     # análisis dinámico: [(z, Fx, Fy)] en N
    # Cómo orientar la normal de referencia del elemento antes de evaluar `presion`:
    #  'centroide' – normal exterior respecto al centro del edificio (construcciones cerradas)
    #  'arriba'    – normal con componente vertical positiva (techos aislados, voladizos)
    #  'viento'    – normal que mira hacia el viento (letreros y muros aislados)
    #  'radial'    – normal exterior respecto al eje vertical (silos y tanques)
    normal_ref: str = "centroide"
    # presión para largueros de cubierta (elementos secundarios, KA de su área); None = usar `presion`
    presion_largueros: Callable = None
    # presión para columnas de muros (KA del área tributaria típica de columna); None = usar `presion`
    presion_columnas: Callable = None


@dataclass
class Resultado:
    caso: str
    titulo: str
    datos: List[tuple] = field(default_factory=list)      # (concepto, valor, referencia)
    pasos: List[tuple] = field(default_factory=list)      # (texto, referencia)
    tablas: List[Tabla] = field(default_factory=list)
    patrones: List[PatronCarga] = field(default_factory=list)
    advertencias: List[str] = field(default_factory=list)
    dibujo: Optional[dict] = None    # información para el diagrama de la GUI
    qz_ref: float = 0.0

    def tabla(self, titulo):
        for t in self.tablas:
            if t.titulo == titulo:
                return t
        raise KeyError(titulo)
