"""Exportación de cargas de viento a SAP2000 y ETABS mediante la API de CSI (OAPI).

Funcionamiento
--------------
1. Se conecta a SAP2000 o ETABS abierto (comtypes, solo Windows).
2. Lee la geometría de las áreas (muros/losas/cubiertas) o de los elementos barra.
3. Para cada patrón de carga del resultado calcula, en el centroide de cada área,
   la presión neta pz con la misma regla de zonas del manual y la aplica como carga
   uniforme en ejes globales (componentes X, Y, Z = −pz · n̂), de modo que el
   resultado no depende de la orientación de los ejes locales de las áreas.
4. En modo «marcos» aplica cargas distribuidas a las barras de los marcos
   (pz × ancho tributario, ancho calculado con la separación real de los marcos).
5. En el análisis dinámico reparte la fuerza Feq de cada nivel entre los nudos de
   ese nivel.

Todas las unidades se fijan a N, m, °C (eUnits = 10) antes de asignar cargas.
"""
import math
from dataclasses import dataclass, field
from typing import Dict, List, Optional, Tuple

N_M_C = 10           # eUnits.N_m_C
WIND = 6             # eLoadPatternType.Wind
DIR_GLOBAL = (4, 5, 6)


class ErrorCSI(Exception):
    pass


# --------------------------------------------------------------------------- conexión
def conectar(programa="SAP2000"):
    """Devuelve SapModel del programa abierto. Requiere Windows + comtypes."""
    try:
        import comtypes.client  # noqa
    except ImportError as e:
        raise ErrorCSI("Falta el paquete 'comtypes'. Instálelo con:  pip install comtypes") from e
    import comtypes.client
    if programa.upper().startswith("SAP"):
        helper_id, gen_mod, obj_id = "SAP2000v1.Helper", "SAP2000v1", "CSI.SAP2000.API.SapObject"
    else:
        helper_id, gen_mod, obj_id = "ETABSv1.Helper", "ETABSv1", "CSI.ETABS.API.ETABSObject"
    obj = None
    errores = []
    try:
        helper = comtypes.client.CreateObject(helper_id)
        try:
            import importlib
            mod = importlib.import_module(f"comtypes.gen.{gen_mod}")
            helper = helper.QueryInterface(mod.cHelper)
        except Exception as e:  # pragma: no cover
            errores.append(str(e))
        obj = helper.GetObject(obj_id)
    except Exception as e:  # pragma: no cover
        errores.append(str(e))
    if obj is None:
        try:
            obj = comtypes.client.GetActiveObject(obj_id)
        except Exception as e:  # pragma: no cover
            errores.append(str(e))
    if obj is None:
        raise ErrorCSI(f"No se encontró {programa} abierto con un modelo. Detalle: {'; '.join(errores)}")
    return obj.SapModel


def _salida(res):
    """comtypes devuelve los parámetros de salida en una lista; el último es el código."""
    if isinstance(res, (list, tuple)):
        return list(res)
    return [res]


def _nombres(res):
    for v in _salida(res):
        if isinstance(v, (list, tuple)) and (len(v) == 0 or isinstance(v[0], str)):
            return list(v)
    return []


# --------------------------------------------------------------------------- geometría
@dataclass
class Transformacion:
    """Relaciona ejes globales del modelo con los ejes del caso de cálculo.

    eje_x: dirección global del eje x del caso ('X' o 'Y'); el eje y del caso es el otro
    eje horizontal. Para naves: con la cumbrera paralela a X global use eje_x = 'Y'.
    origen: coordenadas globales del origen del caso (esquina mínima del modelo).
    """
    eje_x: str = "X"
    origen: Tuple[float, float, float] = (0.0, 0.0, 0.0)

    def a_caso(self, p):
        x, y, z = p[0] - self.origen[0], p[1] - self.origen[1], p[2] - self.origen[2]
        return (x, y, z) if self.eje_x == "X" else (y, x, z)

    def vec_a_caso(self, v):
        return (v[0], v[1], v[2]) if self.eje_x == "X" else (v[1], v[0], v[2])

    def vec_a_global(self, v):
        return self.vec_a_caso(v)          # la permutación es su propia inversa

    def nombre_dir(self, w):
        g = self.vec_a_global(w)
        if abs(g[0]) > 0.5:
            return "+X" if g[0] > 0 else "−X"
        return "+Y" if g[1] > 0 else "−Y"


def _resta(a, b):
    return (a[0] - b[0], a[1] - b[1], a[2] - b[2])


def _cruz(a, b):
    return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])


def _unit(v):
    m = math.sqrt(v[0] ** 2 + v[1] ** 2 + v[2] ** 2)
    return (v[0] / m, v[1] / m, v[2] / m) if m > 0 else (0.0, 0.0, 0.0)


def poligono(puntos):
    """Centroide, normal unitaria (regla de la mano derecha) y área de un polígono 3D."""
    n = len(puntos)
    c0 = tuple(sum(p[i] for p in puntos) / n for i in range(3))
    nx = ny = nz = 0.0
    for i in range(n):
        a, b = puntos[i], puntos[(i + 1) % n]
        nx += (a[1] - b[1]) * (a[2] + b[2])
        ny += (a[2] - b[2]) * (a[0] + b[0])
        nz += (a[0] - b[0]) * (a[1] + b[1])
    area = 0.5 * math.sqrt(nx * nx + ny * ny + nz * nz)
    return c0, _unit((nx, ny, nz)), area


def orientar(normal, centro, ref, w, eje=None):
    """Orienta la normal según la convención del patrón (ver PatronCarga.normal_ref)."""
    nx, ny, nz = normal
    if ref == "arriba":
        s = nz
    elif ref == "viento":
        s = -(nx * w[0] + ny * w[1] + nz * w[2])
    elif ref == "radial":
        s = nx * (centro[0] - eje[0]) + ny * (centro[1] - eje[1]) if abs(nz) < 0.5 else nz
    else:   # centroide
        s = nx * (centro[0] - eje[0]) + ny * (centro[1] - eje[1]) + nz * (centro[2] - eje[2])
    return normal if s >= 0 else (-nx, -ny, -nz)


# --------------------------------------------------------------------------- lectura
class ModeloCSI:
    """Lectura de la geometría del modelo abierto (funciona con SAP2000 y ETABS)."""

    def __init__(self, SapModel, seleccion=False, locales=False, uniforme="maxima"):
        self.m = SapModel
        self.fallas = 0                      # asignaciones que el programa rechazó (código ≠ 0)
        self.uniforme = uniforme             # barras: 'maxima' (conservador) o 'promedio' (misma fuerza total)
        self.variables = set()               # barras en las que w cambia a lo largo (se usó un solo valor)
        self._coord = {}
        self._ejes = {}
        self.locales = locales
        self.sel = None                      # None = todos; si no, {"area": set, "barra": set, "nudo": set}
        self.invertidas = set()              # áreas cuyo eje local 3 apunta hacia adentro
        self.invertidas_b = set()            # barras cuyo eje local 2 apunta contra la carga
        self.desalineadas = set()            # barras con la carga a más de 10° de sus ejes locales
        self.en_eje3 = set()                 # barras con alguna carga en el eje 3 (testero en columnas de esquina)
        if seleccion:
            self.sel = self.seleccionados()
            if not any(self.sel.values()):
                raise ErrorCSI("No hay elementos seleccionados en el modelo. Selecciona en SAP2000/ETABS las áreas o "
                               "barras que deben recibir el viento y vuelve a enviar (o desmarca «Sólo a los seleccionados»).")

    def seleccionados(self):
        """Objetos seleccionados en el modelo: eObjType 1 = nudo, 2 = barra, 5 = área."""
        r = [x for x in _salida(self.m.SelectObj.GetSelected(0, [], [])) if isinstance(x, (list, tuple))]
        nombres = next((x for x in r if x and isinstance(x[0], str)), [])
        tipos = next((x for x in r if x and not isinstance(x[0], str)), [])
        out = {"area": set(), "barra": set(), "nudo": set()}
        for t, nm in zip(tipos, nombres):
            k = {1: "nudo", 2: "barra", 5: "area"}.get(int(t))
            if k:
                out[k].add(str(nm))
        return out

    def elegido(self, tipo, nombre):
        return self.sel is None or nombre in self.sel[tipo]

    def ejes_locales(self, tipo, nombre):
        """(eje 1, eje 2, eje 3) del objeto en coordenadas globales, o None si no se pueden leer."""
        k = (tipo, nombre)
        if k not in self._ejes:
            obj = self.m.AreaObj if tipo == "area" else self.m.FrameObj
            try:
                r = _salida(obj.GetTransformationMatrix(nombre, [0.0] * 9, True))
                c = next(x for x in r if isinstance(x, (list, tuple)) and len(x) == 9)
                c = [float(v) for v in c]
                self._ejes[k] = ((c[0], c[3], c[6]), (c[1], c[4], c[7]), (c[2], c[5], c[8]))
            except Exception:
                self._ejes[k] = None
        return self._ejes[k]

    def carga_area(self, area, patron, fv, A):
        """Carga uniforme en el área. Con ejes locales: una sola presión en la dirección local 3, con el signo
        según hacia dónde apunte ese eje; si no: componentes globales X, Y, Z."""
        e = self.ejes_locales("area", area) if self.locales else None
        if e:
            v = sum(fv[i] * e[2][i] for i in range(3))
            if abs(v) > 1e-9:
                if _ret(self.m.AreaObj.SetLoadUniform(area, patron, v, 3, True, "Local", 0)) != 0:
                    self.fallas += 1
            return
        primero = True
        for k, comp in enumerate(fv):
            if abs(comp) > 1e-9:
                self.m.AreaObj.SetLoadUniform(area, patron, comp, DIR_GLOBAL[k], primero, "Global", 0)
                primero = False

    def carga_barra(self, nb, patron, fv, t0, t1, primero):
        """Carga distribuida en el tramo t0–t1 de la barra (ejes locales 2 y 3, o globales). Devuelve el nuevo
        valor de «primero» (reemplazar las cargas anteriores del patrón sólo en la primera asignación)."""
        e = self.ejes_locales("barra", nb) if self.locales else None
        if e:
            # toda la carga en un solo eje local, sin descomponer: el eje 2 (o el 3 sólo si la carga va a lo largo
            # de él, como la del testero en una columna de esquina); el signo según hacia dónde apunta el eje
            mag = math.sqrt(sum(c * c for c in fv))
            if mag > 1e-9:
                c2 = sum(fv[i] * e[1][i] for i in range(3)) / mag
                c3 = sum(fv[i] * e[2][i] for i in range(3)) / mag
                d, cos = (2, c2) if abs(c2) >= abs(c3) else (3, c3)
                if d == 3:
                    self.en_eje3.add(nb)
                if abs(cos) < 0.985:             # la carga no va a lo largo de ningún eje (más de 10°)
                    self.desalineadas.add(nb)
                v = mag if cos >= 0 else -mag
                if cos < 0:
                    self.invertidas_b.add(nb)
                if _ret(self.m.FrameObj.SetLoadDistributed(nb, patron, 1, d, t0, t1, v, v, "Local", True, primero, 0)) != 0:
                    self.fallas += 1
                primero = False
            return primero
        for j, comp in enumerate(fv):
            if abs(comp) > 1e-9:
                self.m.FrameObj.SetLoadDistributed(nb, patron, 1, DIR_GLOBAL[j], t0, t1, comp, comp,
                                                   "Global", True, primero, 0)
                primero = False
        return primero

    def unidades(self):
        self.m.SetPresentUnits(N_M_C)

    def coord(self, punto):
        if punto not in self._coord:
            r = _salida(self.m.PointObj.GetCoordCartesian(punto, 0.0, 0.0, 0.0))
            self._coord[punto] = (float(r[0]), float(r[1]), float(r[2]))
        return self._coord[punto]

    def puntos(self):
        return _nombres(self.m.PointObj.GetNameList(0, []))

    def areas(self):
        out = []
        for nombre in _nombres(self.m.AreaObj.GetNameList(0, [])):
            pts = _nombres(self.m.AreaObj.GetPoints(nombre, 0, []))
            out.append((nombre, [self.coord(p) for p in pts]))
        return out

    def barras(self):
        out = []
        for nombre in _nombres(self.m.FrameObj.GetNameList(0, [])):
            r = _salida(self.m.FrameObj.GetPoints(nombre, "", ""))
            out.append((nombre, self.coord(r[0]), self.coord(r[1])))
        return out

    def limites(self):
        xs, ys, zs = [], [], []
        for p in self.puntos():
            c = self.coord(p)
            xs.append(c[0]); ys.append(c[1]); zs.append(c[2])
        if not xs:
            raise ErrorCSI("El modelo no tiene nudos.")
        return (min(xs), min(ys), min(zs)), (max(xs), max(ys), max(zs))


# --------------------------------------------------------------------------- asignación
@dataclass
class Informe:
    patrones: List[str] = field(default_factory=list)
    asignaciones: int = 0
    omitidos: int = 0
    resumen: List[str] = field(default_factory=list)
    fuerzas: Dict[str, Tuple[float, float, float]] = field(default_factory=dict)
    reusados: List[str] = field(default_factory=list)


def _ret(res):
    """Código de retorno de una llamada de la OAPI (0 = correcto)."""
    try:
        v = _salida(res)[-1]
        return int(v) if not isinstance(v, (list, tuple)) else 0
    except Exception:
        return 0


def _lista_segura(f):
    try:
        return set(_nombres(f()))
    except Exception:
        return None


def asegurar_caso(m, nombre):
    """Que exista el caso de carga (estático lineal) con el patrón del mismo nombre: las combinaciones usan casos,
    no patrones. LoadPatterns.Add lo crea, pero si ya existía el patrón o falló se crea aquí."""
    casos = _lista_segura(lambda: m.LoadCases.GetNameList(0, []))
    if casos is None or nombre in casos:
        return True
    try:
        m.LoadCases.StaticLinear.SetCase(nombre)
        m.LoadCases.StaticLinear.SetLoads(nombre, 1, ["Load"], [nombre], [1.0])
    except Exception:
        return False
    casos = _lista_segura(lambda: m.LoadCases.GetNameList(0, []))
    return casos is None or nombre in casos


def _agregar_patron(m, nombre, informe):
    ret = _ret(m.LoadPatterns.Add(nombre, WIND, 0.0, True))
    pats = _lista_segura(lambda: m.LoadPatterns.GetNameList(0, []))
    if pats is not None and nombre not in pats:
        raise ErrorCSI(f"{'ETABS' if hasattr(m, 'Story') else 'El programa'} no aceptó el patrón de carga «{nombre}» "
                       f"(código {ret}). Revisa que el modelo no esté bloqueado o elige «W0_T1_I1» en «Nombres de los patrones».")
    if not asegurar_caso(m, nombre):
        informe.resumen.append(f"⚠ No se pudo crear el caso de carga «{nombre}»: créalo en Define → Load Cases "
                               "(Linear Static con el patrón del mismo nombre).")
    informe.patrones.append(nombre)
    return ret


def _limpiar_patron(mod, nombre, inf):
    """Quita las cargas de un patrón que ya existe (en los elementos que se van a cargar) antes de reasignarlo."""
    n = 0
    for a in _nombres(mod.m.AreaObj.GetNameList(0, [])):
        if mod.elegido("area", a):
            try:
                mod.m.AreaObj.DeleteLoadUniform(a, nombre, 0)
                n += 1
            except Exception:
                pass
    for b in _nombres(mod.m.FrameObj.GetNameList(0, [])):
        if mod.elegido("barra", b):
            try:
                mod.m.FrameObj.DeleteLoadDistributed(b, nombre, 0)
                n += 1
            except Exception:
                pass
    inf.reusados.append(nombre)


def _borrar_anteriores(m, prefijo, inf):
    """Borra los patrones con el nombre anterior del programa (W0_T1_I1…) y las combinaciones que los usan."""
    import re
    from .combinaciones import INTERNO
    rx = re.compile("^" + re.escape(prefijo) + INTERNO + "$")
    try:
        viejos = [n for n in _nombres(m.LoadPatterns.GetNameList(0, [])) if rx.match(n)]
    except Exception:
        return
    if not viejos:
        return
    combos = leer_combos(m)
    usan = [c for c, (t, fl) in combos.items() if any(x in viejos for _, x, _ in fl)]
    envs = [c for c, (t, fl) in combos.items() if t == 1 and any(x in usan for _, x, _ in fl)]
    for c in envs + usan:
        try:
            m.RespCombo.Delete(c)
        except Exception:
            pass
    for pnom in viejos:
        for f in (lambda: m.LoadCases.Delete(pnom), lambda: m.LoadPatterns.Delete(pnom)):
            try:
                f()
            except Exception:
                pass
    inf.resumen.append(f"Se borraron {len(viejos)} patrones con el nombre anterior (W0_T1_I1, WA0_C1…) y "
                       f"{len(set(envs + usan))} combinaciones que los usaban; se crean de nuevo con el nombre nuevo.")


def exportar(SapModel, resultado, transf: Optional[Transformacion] = None, modo="areas",
             prefijo="", patrones=None, eje_centro=None, desbloquear=True, combinaciones=None,
             seleccion=False, locales=True, nombres="usuario", uniforme="maxima"):
    """Crea los patrones de viento y asigna las cargas al modelo abierto.

    modo: 'areas' (cargas uniformes en áreas), 'marcos' (cargas distribuidas en barras),
          'largueros' (cubierta como carga lineal en largueros; muros como áreas) o 'nudos' (dinámico).
    patrones: lista de nombres de patrones a exportar (None = todos).
    seleccion: True = sólo a las áreas, barras o nudos seleccionados en el modelo.
    locales: True = cargas en los ejes locales de cada elemento (local 3 en áreas; 2 y 3 en barras).
    combinaciones: None (no crear) o dict de opciones para crear las combinaciones que faltan
                   (grupo, muertas, viva_max, viva_inst, solo_faltantes, servicio).
    """
    mod = ModeloCSI(SapModel, seleccion=seleccion, locales=locales, uniforme=uniforme)
    m = SapModel
    if desbloquear:
        try:
            if m.GetModelIsLocked():
                m.SetModelIsLocked(False)
        except Exception:
            pass
    mod.unidades()
    lo, hi = mod.limites()
    if transf is None:
        transf = Transformacion("X", lo)
    elif transf.origen is None:
        transf.origen = lo
    centro_g = ((lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, (lo[2] + hi[2]) / 2)
    centro = transf.a_caso(centro_g)
    eje = transf.a_caso(eje_centro) if eje_centro else centro
    inf = Informe()
    sel = [p for p in resultado.patrones if patrones is None or p.nombre in patrones]
    if not sel:
        raise ErrorCSI("El resultado no tiene patrones de carga exportables.")

    if nombres == "usuario":
        from .combinaciones import nombres_patrones
        nom_de = nombres_patrones([(p.nombre, p.descripcion) for p in sel], prefijo)
        _borrar_anteriores(m, prefijo, inf)
    else:
        nom_de = {p.nombre: prefijo + p.nombre for p in sel}
    try:
        existentes = set(_nombres(m.LoadPatterns.GetNameList(0, [])))
    except Exception:
        existentes = set()
    for pat in sel:
        nombre = nom_de[pat.nombre]
        if nombre in existentes:
            _limpiar_patron(mod, nombre, inf)       # se vuelve a usar: se quitan sus cargas anteriores
        _agregar_patron(m, nombre, inf)
        F = [0.0, 0.0, 0.0]
        muros, cub = modos(modo)
        if pat.fuerzas_nivel:
            _nudos(mod, transf, pat, nombre, inf, F)
        else:
            que = ({"columnas"} if muros == "columnas" else set()) | ({"vigas"} if cub == "vigas" else set())
            if que:
                _marcos(mod, transf, pat, nombre, inf, F, centro, eje, resultado, que=que)
            if cub == "largueros":
                _largueros(mod, transf, pat, nombre, inf, F, eje, resultado)
            for area, pts in (mod.areas() if "areas" in (muros, cub) else []):
                if not mod.elegido("area", area):
                    continue
                pc = [transf.a_caso(p) for p in pts]
                c, n, A = poligono(pc)
                if A <= 0:
                    continue
                n = orientar(n, c, pat.normal_ref, pat.direccion, eje)
                es_cubierta = n[2] > 0.35 or pat.normal_ref == "arriba"
                if (es_cubierta and cub != "areas") or (not es_cubierta and muros != "areas"):
                    continue          # esa superficie se carga en barras (largueros, vigas o columnas)
                pz = pat.presion(_rel(c, eje, pat.normal_ref), n)
                if pz is None or abs(pz) < 1e-9:
                    inf.omitidos += 1
                    continue
                fv = transf.vec_a_global((-pz * n[0], -pz * n[1], -pz * n[2]))
                mod.carga_area(area, nombre, fv, A)
                e3 = mod.ejes_locales("area", area) if mod.locales else None
                if e3:
                    ng = transf.vec_a_global(n)
                    if sum(ng[i] * e3[2][i] for i in range(3)) < 0:
                        mod.invertidas.add(area)
                for k in range(3):
                    F[k] += fv[k] * A
                inf.asignaciones += 1
        inf.fuerzas[nombre] = tuple(F)
        inf.resumen.append(f"{nombre}: {pat.descripcion} (viento hacia {transf.nombre_dir(pat.direccion)} global) – "
                           f"resultante Fx = {F[0] / 1000:.2f} kN, Fy = {F[1] / 1000:.2f} kN, Fz = {F[2] / 1000:.2f} kN")
    if mod.fallas:
        inf.resumen.insert(0, f"⚠ SAP2000/ETABS rechazó {mod.fallas} asignaciones de carga. Revisa que el modelo no esté "
                              "bloqueado (candado) y que los elementos sean áreas o barras normales.")
    if mod.variables:
        inf.resumen.insert(0, f"Barras: una sola carga distribuida uniforme en toda su longitud "
                              f"({'la w de mayor magnitud a lo largo, conservador' if mod.uniforme != 'promedio' else 'promedio, misma fuerza total'}). "
                              f"En {len(mod.variables)} barras la presión cambia a lo largo (zonas o altura).")
    if inf.reusados:
        inf.resumen.insert(0, f"Ya existían {len(inf.reusados)} patrones con el mismo nombre ({', '.join(inf.reusados[:6])}"
                              f"{' …' if len(inf.reusados) > 6 else ''}): se quitaron sus cargas anteriores y se asignaron las nuevas. "
                              "Cada patrón del programa ya trae muros y techo juntos: si tenías combinaciones a mano que suman "
                              "dos vientos (p. ej. V90 + V90-CUB1), bórralas para no contar el viento dos veces.")
    if mod.sel is not None:
        inf.resumen.insert(0, f"Sólo a lo seleccionado: {len(mod.sel['area'])} áreas, {len(mod.sel['barra'])} barras, "
                              f"{len(mod.sel['nudo'])} nudos.")
    if mod.locales:
        inf.resumen.insert(0, "Cargas en los ejes locales de cada elemento (áreas: eje 3; barras: toda la carga en el eje 2)." +
                           (f" En {len(mod.invertidas)} áreas el eje local 3 apunta hacia adentro: el programa cambió el "
                            "signo para que la carga quede con el sentido correcto." if mod.invertidas else "") +
                           (f" En {len(mod.invertidas_b)} barras el eje local apunta contra el viento: se cambió el signo."
                            if mod.invertidas_b else "") +
                           (f" {len(mod.en_eje3)} barras (columnas de esquina) reciben además la carga del otro muro, "
                            "perpendicular a su eje 2: esa va completa en el eje 3." if mod.en_eje3 else ""))
        if mod.desalineadas:
            lst = sorted(mod.desalineadas)
            inf.resumen.insert(1, f"⚠ {len(lst)} barras tienen el eje local 2 a más de 10° de la dirección de la carga "
                                  "(la carga completa se puso en el eje más cercano, sin descomponer). Revisa su ángulo de giro: " +
                               ", ".join(lst[:15]) + (" …" if len(lst) > 15 else ""))
    if combinaciones is not None:
        try:
            inf.resumen += ["", "Combinaciones de carga:"] + crear_combinaciones(
                m, inf.patrones, combinaciones, {nom_de[p.nombre]: p.descripcion for p in sel},
                {nom_de[p.nombre]: p.nombre for p in sel} if nombres == "usuario" else None)
        except Exception as e:      # el viento ya quedó asignado aunque fallen las combinaciones
            inf.resumen += ["", f"No se pudieron crear las combinaciones: {e}"]
    try:
        m.View.RefreshView(0, False)
    except Exception:
        pass
    return inf


# --------------------------------------------------------------------------- combinaciones
def leer_cargas(m):
    """{nombre del patrón: tipo OAPI} de los patrones de carga del modelo."""
    out = {}
    for n in _nombres(m.LoadPatterns.GetNameList(0, [])):
        try:
            out[n] = int(_salida(m.LoadPatterns.GetLoadType(n, 0))[0])
        except Exception:
            out[n] = 0
    return out


def _caselist(res):
    """GetCaseList → [(tipo, nombre, factor)] (comtypes devuelve los arreglos de salida en una lista)."""
    v = [x for x in _salida(res) if isinstance(x, (list, tuple))]
    nombres = next((x for x in v if x and isinstance(x[0], str)), [])
    num = [x for x in v if x and not isinstance(x[0], str)]
    tipos = list(num[0]) if len(num) >= 2 else [0] * len(nombres)
    sf = list(num[-1]) if num else [1.0] * len(nombres)
    return [(int(t), str(n), float(f)) for t, n, f in zip(tipos, nombres, sf)]


def leer_combos(m):
    """{nombre: (tipo 0 lineal / 1 envolvente, [(tipo_renglón, nombre, factor)])}."""
    out = {}
    for n in _nombres(m.RespCombo.GetNameList(0, [])):
        try:
            t = int(_salida(m.RespCombo.GetTypeOAPI(n, 0))[0])
        except Exception:
            t = 0
        try:
            filas = _caselist(m.RespCombo.GetCaseList(n, 0, [], [], []))
        except Exception:
            filas = []
        out[n] = (t, filas)
    return out


def crear_combinaciones(m, vientos, opciones=None, descripciones=None, originales=None):
    """Crea en el modelo las combinaciones que faltan (ver viento/combinaciones.py). Devuelve el texto del informe."""
    from . import combinaciones as CB
    o = dict(opciones or {})
    combos = leer_combos(m)
    borradas = []
    if o.get("estilo", "usuario") == "usuario" and o.get("reemplazar", True):
        # renombrar: se borran las de fórmula que creó antes el programa y se vuelven a crear con los nombres nuevos
        for nombre in sorted(CB.viejas(combos), key=lambda x: not x.startswith("ENV")):
            try:
                m.RespCombo.Delete(nombre)
                borradas.append(nombre)
            except Exception:
                pass
        combos = leer_combos(m)
    plan = CB.planear(vientos, leer_cargas(m), combos, grupo=o.get("grupo", "B"),
                      muertas=o.get("muertas"), viva_max=o.get("viva_max"), viva_inst=o.get("viva_inst"),
                      solo_faltantes=o.get("solo_faltantes", True), servicio=o.get("servicio", True),
                      descripciones=descripciones, estilo=o.get("estilo", "usuario"), originales=originales)
    existentes = set(_nombres(m.RespCombo.GetNameList(0, [])))
    for c in set(vientos):
        asegurar_caso(m, c)
    malos = []
    for nombre, tipo, filas in plan.crear:
        if nombre not in existentes:
            m.RespCombo.Add(nombre, tipo)
            existentes.add(nombre)
        for ct, c, sf in filas:
            if _ret(m.RespCombo.SetCaseList(nombre, ct, c, sf)) != 0 and ct == 0 and asegurar_caso(m, c):
                m.RespCombo.SetCaseList(nombre, ct, c, sf)       # se creó el caso que faltaba: otra vez
    # comprobación: cada combinación debe tener todos sus renglones (sobre todo el viento)
    for nombre, tipo, filas in plan.crear:
        try:
            tiene = {c for _, c, _ in _caselist(m.RespCombo.GetCaseList(nombre, 0, [], [], []))}
        except Exception:
            continue
        faltan = [c for _, c, _ in filas if c not in tiene]
        if faltan:
            malos.append(f"{nombre}: falta {', '.join(faltan)}")
    aviso = []
    if malos:
        aviso = [f"⚠ {len(malos)} combinaciones quedaron incompletas (ETABS no aceptó algún caso):"] + \
                ["   " + x for x in malos[:12]] + (["   …"] if len(malos) > 12 else [])
    return ([f"Se borraron {len(borradas)} combinaciones con nombres de fórmula de una versión anterior "
             "(se vuelven a crear con los nombres nuevos)."] if borradas else []) + aviso + CB.texto(plan)


def modos(modo):
    """('muros', 'cubierta') a partir del modo: 'areas', 'marcos', 'largueros' o 'muros+cubierta'
    con muros ∈ {areas, columnas} y cubierta ∈ {areas, largueros, vigas}."""
    if "+" in (modo or ""):
        m, c = modo.split("+", 1)
        return (m if m in ("areas", "columnas") else "areas"), (c if c in ("areas", "largueros", "vigas") else "areas")
    return {"marcos": ("columnas", "vigas"), "largueros": ("areas", "largueros")}.get(modo, ("areas", "areas"))


def _rel(c, eje, ref):
    if ref == "radial":
        return (c[0] - eje[0], c[1] - eje[1], c[2])
    return c


def _nudos(mod, transf, pat, nombre, inf, F, tol=0.05):
    pts = [(p, mod.coord(p)) for p in mod.puntos()]
    z0 = min(c[2] for _, c in pts)
    for z, fx, fy in pat.fuerzas_nivel:
        nivel = [p for p, c in pts if abs((c[2] - z0) - z) < tol and mod.elegido("nudo", p)]
        if not nivel:
            inf.omitidos += 1
            continue
        g = transf.vec_a_global((fx, fy, 0.0))
        for p in nivel:
            val = [g[0] / len(nivel), g[1] / len(nivel), 0.0, 0.0, 0.0, 0.0]
            mod.m.PointObj.SetLoadForce(p, nombre, val, True, "Global", 0)
        F[0] += g[0]
        F[1] += g[1]
        inf.asignaciones += len(nivel)


def _anchos(valores, tol=0.01):
    """Ancho tributario de planos paralelos ubicados en `valores`."""
    v = sorted(set(round(x / tol) * tol for x in valores))
    out = {}
    for i, x in enumerate(v):
        a = (x - v[i - 1]) / 2 if i > 0 else 0.0
        b = (v[i + 1] - x) / 2 if i < len(v) - 1 else 0.0
        out[x] = a + b
    return out, tol


def _marcos(mod, transf, pat, nombre, inf, F, centro, eje, resultado, n_sub=10, que=("columnas", "vigas")):
    """Cargas distribuidas en columnas de los muros (perímetro) y/o vigas de marcos transversales."""
    dib = resultado.dibujo or {}
    pres_col = pat.presion_columnas or pat.presion
    barras = [(n, transf.a_caso(a), transf.a_caso(b)) for n, a, b in mod.barras()]
    if not barras:
        raise ErrorCSI("El modelo no tiene barras.")
    xs = [p[0] for _, a, b in barras for p in (a, b)]
    ys = [p[1] for _, a, b in barras for p in (a, b)]
    xmin, xmax, ymin, ymax = min(xs), max(xs), min(ys), max(ys)
    tol = 0.02
    planos_y = [a[1] for _, a, b in barras if abs(a[1] - b[1]) < tol]
    anchos_y, ty = _anchos(planos_y)
    col_test = [a[0] for _, a, b in barras if abs(a[0] - b[0]) < tol and abs(a[1] - b[1]) < tol
                and (abs(a[1] - ymin) < tol or abs(a[1] - ymax) < tol)]
    anchos_x, tx = _anchos(col_test)
    for nb, a, b in barras:
        if not mod.elegido("barra", nb):
            continue
        caras = []
        vertical = abs(a[0] - b[0]) < tol and abs(a[1] - b[1]) < tol
        if vertical and "columnas" in que:
            if abs(a[0] - xmin) < tol:
                caras.append(((-1.0, 0.0, 0.0), anchos_y.get(round(a[1] / ty) * ty, 0.0)))
            if abs(a[0] - xmax) < tol:
                caras.append(((1.0, 0.0, 0.0), anchos_y.get(round(a[1] / ty) * ty, 0.0)))
            if abs(a[1] - ymin) < tol:
                caras.append(((0.0, -1.0, 0.0), anchos_x.get(round(a[0] / tx) * tx, 0.0)))
            if abs(a[1] - ymax) < tol:
                caras.append(((0.0, 1.0, 0.0), anchos_x.get(round(a[0] / tx) * tx, 0.0)))
        elif not vertical and "vigas" in que and abs(a[1] - b[1]) < tol and max(a[2], b[2]) > lo_z(barras) + tol and \
                not (abs(a[2] - b[2]) < tol and dib.get("techo") not in (None, "plano")):
            # barra de cubierta en un marco transversal: normal perpendicular a la barra en el plano xz
            dx, dz = b[0] - a[0], b[2] - a[2]
            n = _unit((-dz, 0.0, dx))
            if n[2] < 0:
                n = (-n[0], -n[1], -n[2])
            if n[2] > 0.35:
                caras.append((n, anchos_y.get(round(a[1] / ty) * ty, 0.0)))
        if not caras:
            continue
        L = math.dist(a, b)
        primero = True
        for n, ancho in caras:
            if ancho <= 0:
                continue
            ws = []
            for k in range(n_sub):
                t0, t1 = k / n_sub, (k + 1) / n_sub
                pm = tuple(a[i] + (b[i] - a[i]) * (t0 + t1) / 2 for i in range(3))
                if vertical:
                    pz = _promedio_trib(pres_col, pm, n, ancho, (xmin, xmax, ymin, ymax))
                else:
                    pz = pat.presion(pm, n)
                ws.append(None if pz is None else pz * ancho)
            primero = _uniforme(mod, transf, nb, nombre, n, ws, L, F, primero, inf)


def _normal_cubierta(dib, x, xm_ref):
    """Normal exterior de la cubierta en la abscisa x (coordenadas del caso)."""
    t = dib.get("tipo")
    if t == "edificio":
        a, ha, hc = dib["ancho"], dib["ha"], dib["hc"]
        techo = dib.get("techo")
        if techo == "plano" or hc <= ha:
            return (0.0, 0.0, 1.0)
        if techo == "un_agua":
            g = math.atan((hc - ha) / a)
            sx = -math.sin(g) if dib.get("lado_alto", "x1") == "x1" else math.sin(g)
            return (sx, 0.0, math.cos(g))
        g = math.atan((hc - ha) / (a / 2))
        return (-math.sin(g) if x < a / 2 else math.sin(g), 0.0, math.cos(g))
    if t == "aislado":
        g = math.radians(dib.get("gamma", 0.0))
        d = dib["d"]
        if dib.get("techo") == "un_agua":
            return (math.sin(g), 0.0, math.cos(g))
        s = -1.0 if x < d / 2 else 1.0
        if dib.get("techo") == "invertido":
            s = -s
        return (s * math.sin(g), 0.0, math.cos(g))
    if t == "arco":
        D, rc = dib["d"], dib["rc"]
        R = ((D / 2) ** 2 + rc ** 2) / (2 * rc)
        dx = x - D / 2
        dz = math.sqrt(max(R * R - dx * dx, 1e-9))
        return _unit((dx, 0.0, dz))
    return None


def _largueros(mod, transf, pat, nombre, inf, F, eje, resultado, n_sub=10):
    """Carga lineal w = pz × ancho tributario en los largueros de cubierta (barras paralelas a la
    cumbrera sobre la cubierta). El ancho tributario se mide entre largueros vecinos del mismo faldón."""
    dib = resultado.dibujo or {}
    pres = pat.presion_largueros or pat.presion
    barras = [(n, transf.a_caso(a), transf.a_caso(b)) for n, a, b in mod.barras()]
    if not barras:
        raise ErrorCSI("El modelo no tiene barras para los largueros.")
    tipo = dib.get("tipo")
    if tipo == "edificio":
        ha = dib.get("ha", 0.0)
    elif tipo == "aislado":
        ha = 0.5 * dib.get("h", 0.0)
    elif tipo == "arco":
        ha = dib.get("h", 0.0) + 0.05 * dib.get("rc", 0.0)
    else:
        ha = 0.0
    tol = 0.02
    candidatos = []
    for nb, a, b in barras:
        L = math.dist(a, b)
        if L < tol:
            continue
        d = ((b[0] - a[0]) / L, (b[1] - a[1]) / L, (b[2] - a[2]) / L)
        zc = (a[2] + b[2]) / 2          # coordenadas del caso: origen en la esquina mínima del modelo
        if abs(d[1]) > 0.98 and zc >= ha - tol:       # paralela a la cumbrera y a la altura de la cubierta
            xc = (a[0] + b[0]) / 2
            n = _normal_cubierta(dib, xc, None) or (0.0, 0.0, 1.0)
            candidatos.append((nb, a, b, L, xc, zc, n))
    if dib.get("vigas_perimetrales") == "principales" and candidatos:
        # vigas principales en el perímetro con largueros encima: en cada línea (misma x) se descarta la barra
        # más baja cuando hay otra encima; la viga perimetral recibe la carga a través de los largueros
        por_x = {}
        for c in candidatos:
            por_x.setdefault(round(c[4] / 0.05), []).append(c)
        quitar = set()
        for g in por_x.values():
            zs = sorted({round(c[5], 3) for c in g})
            if len(zs) > 1:
                quitar |= {c[0] for c in g if round(c[5], 3) == zs[0]}
        if quitar:
            inf.resumen.append(f"{nombre}: {len(quitar)} vigas perimetrales principales sin carga directa "
                               "(la reciben de los largueros apoyados encima).")
        candidatos = [c for c in candidatos if c[0] not in quitar]
    if not candidatos:
        inf.resumen.append(f"{nombre}: no se encontraron largueros (barras paralelas a la cumbrera sobre la cubierta).")
        return
    # ancho tributario por faldón: se ordenan por la coordenada sobre la pendiente
    if tipo == "arco":                                    # posición = longitud de arco desde la cumbrera
        D, rc = dib["d"], dib["rc"]
        R = ((D / 2) ** 2 + rc ** 2) / (2 * rc)
        zc0 = dib["h"] + rc - R
        posicion = lambda xc, zc, n: R * math.atan2(xc - D / 2, zc - zc0)
        grupos = {"arco": candidatos}
    else:
        posicion = lambda xc, zc, n: xc * n[2] - zc * n[0]   # coordenada sobre la pendiente del faldón
        grupos = {}
        for c in candidatos:
            grupos.setdefault((round(c[6][0], 3), round(c[6][2], 3)), []).append(c)
    for _, g in grupos.items():
        exactas = {}
        for c in g:                                       # posición sobre la pendiente (agrupada con tolerancia)
            v = posicion(c[4], c[5], c[6])
            exactas.setdefault(round(v / tol), v)
        claves = sorted(exactas, key=exactas.get)
        anchos = {}
        for i, k in enumerate(claves):
            p = exactas[k]
            izq = (p - exactas[claves[i - 1]]) / 2 if i > 0 else 0.0
            der = (exactas[claves[i + 1]] - p) / 2 if i < len(claves) - 1 else 0.0
            if len(claves) == 1:
                izq = der = 0.5
            anchos[k] = izq + der
        for nb, a, b, L, xc, zc, n in g:
            if not mod.elegido("barra", nb):
                continue
            ancho = anchos[round(posicion(xc, zc, n) / tol)]
            ws = []
            for k in range(n_sub):
                t0, t1 = k / n_sub, (k + 1) / n_sub
                pm = tuple(a[i] + (b[i] - a[i]) * (t0 + t1) / 2 for i in range(3))
                pz = pres(_rel(pm, eje, pat.normal_ref), n)
                ws.append(None if pz is None else pz * ancho)
            _uniforme(mod, transf, nb, nombre, n, ws, L, F, True, inf)


def _uniforme(mod, transf, nb, nombre, n, ws, L, F, primero, inf):
    """Una sola carga distribuida uniforme en toda la barra (de 0 a 1), con el valor que pide mod.uniforme:
    'maxima' = la w de mayor magnitud a lo largo de la barra (conservador) o 'promedio' = misma fuerza total."""
    v = [w for w in ws if w is not None]
    if not v:
        return primero
    if mod.uniforme == "promedio":
        wl = sum(v) / len(ws)
    else:
        wl = max(v, key=abs)
    if abs(wl) < 1e-9:
        return primero
    if max(v) - min(v) > 0.02 * max(abs(x) for x in v):
        mod.variables.add(nb)
    fv = transf.vec_a_global((-wl * n[0], -wl * n[1], -wl * n[2]))
    primero = mod.carga_barra(nb, nombre, fv, 0.0, 1.0, primero)
    for j in range(3):
        F[j] += fv[j] * L
    inf.asignaciones += 1
    return primero


def _promedio_trib(f, p, n, ancho, lim, k=8):
    """Presión promedio en el ancho tributario de una columna (la zona del muro puede cambiar a lo ancho)."""
    t = (-n[1], n[0], 0.0)                         # dirección horizontal a lo largo del muro
    vals = []
    for j in range(k):
        s = (-0.5 + (j + 0.5) / k) * ancho
        q = (min(max(p[0] + t[0] * s, lim[0]), lim[1]), min(max(p[1] + t[1] * s, lim[2]), lim[3]), p[2])
        v = f(q, n)
        if v is not None:
            vals.append(v)
    return sum(vals) / len(vals) if vals else None


def lo_z(barras):
    return min(min(a[2], b[2]) for _, a, b in barras)


# --------------------------------------------------------------------------- script
PLANTILLA_SCRIPT = '''"""Script generado por MDOC Viento 2020 – envía las cargas a {programa}.

Uso (Windows, con {programa} abierto y el modelo cargado):
    python {archivo}
Requiere: pip install comtypes
"""
import json, os, sys
sys.path.insert(0, {ruta!r})
from viento.proyecto import cargar_proyecto
from viento import csi

proyecto = json.loads({json!r})
resultado = cargar_proyecto(proyecto).calcular()
modelo = csi.conectar({programa!r})
inf = csi.exportar(modelo, resultado, csi.Transformacion({eje!r}, None), modo={modo!r}, combinaciones={combos!r},
                   seleccion={sel!r}, locales={loc!r}, nombres={nom!r}, uniforme={uni!r})
print("\\n".join(inf.resumen))
input("Listo. Presione Enter para cerrar.")
'''


def escribir_script(ruta_archivo, proyecto_json, programa, eje, modo, ruta_paquete, combinaciones=None,
                    seleccion=False, locales=True, nombres="usuario", uniforme="maxima"):
    with open(ruta_archivo, "w", encoding="utf-8") as f:
        f.write(PLANTILLA_SCRIPT.format(programa=programa, archivo=ruta_archivo.split("/")[-1].split("\\")[-1],
                                        ruta=ruta_paquete, json=proyecto_json, eje=eje, modo=modo,
                                        combos=combinaciones, sel=bool(seleccion), loc=bool(locales),
                                        nom=nombres, uni=uniforme))
