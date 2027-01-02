"""Análisis dinámico de estructuras prismáticas (inciso 4 y Apéndice 4B).

* Factor de respuesta de ráfaga FRR (inciso 4.4.1) y fuerzas estáticas equivalentes
  Feq(z) = [pe / (1 + 7 Iv(zs)) · FRR − pi] · Aexp      (inciso 4.4)
* Vórtices periódicos: velocidad crítica, desplazamiento transversal máximo y fuerzas
  de inercia perpendiculares al viento (inciso 4.9)
* Inestabilidad aeroelástica por galopeo (inciso 4.10, Apéndice 4B.1.1)
* Desplazamiento y aceleración máximos en la dirección del viento para revisar las
  condiciones de servicio (Apéndice 4B.2.2, procedimiento 1)
"""
import math
from dataclasses import dataclass, field
from typing import List

from . import tablas
from . import coeficientes as C
from .resultado import Resultado, Tabla, PatronCarga
from .util import interp
from .unidades import P, W, F, M, UP, UW, UF
from .velocidad import Sitio


@dataclass
class FactorRafaga:
    zs: float
    Frz_p: float
    VDp: float
    Iv: float
    Lzs: float
    B2: float
    eta_h: float
    eta_b: float
    Rh: float
    Rb: float
    SL: float
    zeta: float
    R2: float
    nu: float
    kp: float
    FRR: float


def factor_respuesta_rafaga(sitio: Sitio, H, b, n1, zeta_est, zeta_a=0.0, zeta_d=0.0):
    cat = sitio.categoria
    bb, alfa_p = tablas.TABLA_4_1[cat]
    dbar, alfa_bar, z0, zmin, zmax = tablas.TABLA_4_2[cat]
    zs = max(0.6 * H, zmin)
    Frz_p = 0.702 * bb * (zs / 10.0) ** alfa_p                        # ec. 4.2
    VDp = sitio.FT(H) * Frz_p * sitio.VR / 3.6                       # m/s
    Iv = dbar * (max(zs, zmin) / 10.0) ** (-alfa_p)                  # Tabla 4.2
    Lzs = 300.0 * (max(zs, zmin) / 200.0) ** alfa_bar
    B2 = 1.0 / (1.0 + 0.90 * ((b + H) / Lzs) ** 0.63)
    eta_h = 4.6 * H * n1 / VDp
    eta_b = 4.6 * b * n1 / VDp

    def R(eta):
        return 1.0 / eta - (1.0 - math.exp(-2.0 * eta)) / (2.0 * eta ** 2) if eta > 0 else 1.0
    Rh, Rb = R(eta_h), R(eta_b)
    x = n1 * Lzs / VDp
    SL = 6.8 * x / (1.0 + 10.2 * x) ** (5.0 / 3.0)
    zeta = zeta_est + zeta_a + zeta_d
    R2 = math.pi / (4.0 * zeta) * SL * Rh * Rb
    nu = max(n1 * math.sqrt(R2 / (B2 + R2)), 0.08)
    t = math.sqrt(2.0 * math.log(600.0 * nu))
    kp = max(t + 0.6 / t, 3.0)
    FRR = 1.0 + 2.0 * kp * Iv * math.sqrt(B2 + R2)
    return FactorRafaga(zs, Frz_p, VDp, Iv, Lzs, B2, eta_h, eta_b, Rh, Rb, SL, zeta, R2, nu, kp, FRR)


def pasos_frr(f: FactorRafaga, sitio, H, b, n1):
    cat = sitio.categoria
    bb, alfa_p = tablas.TABLA_4_1[cat]
    dbar, alfa_bar, *_ = tablas.TABLA_4_2[cat]
    return [
        (f"zs = 0.6H = {f.zs:.2f} m", "Inciso 4.4.1"),
        (f"F'rz = 0.702·b̄·(zs/10)^α' = 0.702({bb})({f.zs:.2f}/10)^{alfa_p} = {f.Frz_p:.3f}", "Tabla 4.1, ec. 4.2"),
        (f"V'D = FT·F'rz·VR/3.6 = {f.VDp:.3f} m/s", "Ec. 4.1"),
        (f"Iv(zs) = d̄(zs/10)^(−α') = {dbar}({f.zs:.2f}/10)^(−{alfa_p}) = {f.Iv:.3f}", "Tabla 4.2"),
        (f"L(zs) = 300(zs/200)^ᾱ = 300({f.zs:.2f}/200)^{alfa_bar} = {f.Lzs:.3f} m", "Tabla 4.2"),
        (f"B² = 1/[1 + 0.90((b+H)/L(zs))^0.63] = {f.B2:.3f}", "Inciso 4.4.1"),
        (f"ηh = 4.6·H·n1/V'D = {f.eta_h:.3f};  ηb = 4.6·b·n1/V'D = {f.eta_b:.3f}", "Inciso 4.4.1"),
        (f"Rh = {f.Rh:.3f};  Rb = {f.Rb:.3f}", "Admitancia aerodinámica"),
        (f"SL(zs, n1) = {f.SL:.3f}", "Espectro de potencia"),
        (f"ζt = {f.zeta:.4f}", "Tabla 4.3"),
        (f"R² = π/(4ζt)·SL·Rh·Rb = {f.R2:.3f}", "Inciso 4.4.1"),
        (f"ν = n1·√(R²/(B²+R²)) = {f.nu:.3f} Hz (≥ 0.08 Hz)", "Inciso 4.4.1"),
        (f"kp = √(2ln(600ν)) + 0.6/√(2ln(600ν)) = {f.kp:.3f} (≥ 3.0)", "Inciso 4.4.1"),
        (f"FRR = 1 + 2kp·Iv(zs)·√(B²+R²) = {f.FRR:.3f}", "Ec. 4.5"),
    ]


@dataclass
class EdificioDinamico:
    sitio: Sitio
    H: float
    ancho_x: float          # dimensión de la planta en x, m
    ancho_y: float          # dimensión de la planta en y, m
    alturas_entrepiso: List[float]
    n1_x: float             # frecuencia fundamental, vibración en x (viento en x), Hz
    n1_y: float             # frecuencia fundamental, vibración en y, Hz
    zeta: float = 0.008
    zeta_a: float = 0.0
    zeta_d: float = 0.0
    cpi: List[float] = field(default_factory=lambda: [-0.2, 0.0])
    direcciones: List[int] = field(default_factory=lambda: [0, 90, 180, 270])
    # vórtices, galopeo y servicio (inciso 4.9 y Apéndice 4B)
    seccion: str = "rectangular"        # 'rectangular' (St = 0.12) | 'circular' (St = 0.20)
    densidad: float = 160.0             # masa del edificio por unidad de volumen, kg/m³ (me = densidad·área de planta)
    lambda_m: float = 1.0               # exponente de la forma modal Φ = (z/H)^λm
    VR_servicio: float = 0.0            # VR para servicio (T = 10 años); 0 = tomarla de la ciudad
    uso: str = "oficinas"               # 'oficinas' | 'residencial' (Tabla B.4)
    titulo: str = "Edificio prismático – análisis dinámico"

    def niveles(self):
        z = [0.0]
        for h in self.alturas_entrepiso:
            z.append(z[-1] + h)
        return z

    # ------------------------------------------------------------ propiedades
    @property
    def area_planta(self):
        if self.seccion == "circular":
            return math.pi * self.ancho_x ** 2 / 4.0
        return self.ancho_x * self.ancho_y

    @property
    def me(self):
        """Masa equivalente por unidad de longitud (ec. 4.51) con masa uniforme."""
        return self.densidad * self.area_planta

    def phi(self, z):
        return (max(z, 0.0) / self.H) ** self.lambda_m if self.H > 0 else 0.0

    def dims(self, th):
        """(b perpendicular al viento, d paralela, n1 en la dirección del viento, n1 perpendicular)."""
        if th in (0, 180):
            return self.ancho_y, self.ancho_x, self.n1_x, self.n1_y
        return self.ancho_x, self.ancho_y, self.n1_y, self.n1_x

    def vr_servicio(self):
        if self.VR_servicio:
            return self.VR_servicio, "dato"
        from . import ciudades
        c = ciudades.buscar(self.sitio.ciudad) if self.sitio.ciudad else None
        if c:
            return c["T10"], f"T = 10 años, {c['ciudad']}"
        return 0.0, ""

    # ------------------------------------------------------------ inciso 4.9
    def vortices(self, th):
        s = self.sitio
        b, d, n_al, n_tr = self.dims(th)
        St = tablas.STROUHAL["circular" if self.seccion == "circular" else "rectangular"]
        VDH = s.VD_media(self.H)
        Vcrit = b * n_tr / St
        out = {"b": b, "n": n_tr, "St": St, "VDH": VDH, "Vcrit": Vcrit, "despreciable": VDH < 0.8 * Vcrit}
        rho = s.densidad_aire()
        if self.seccion == "circular":
            Re = b * Vcrit / tablas.VISCOSIDAD_AIRE
            lr = math.log10(min(max(Re, 1e5), 1e6))
            pts = [(math.log10(r), c, k) for r, c, k in tablas.TABLA_4_5_CILINDRO]
            Car = interp(lr, [(x, c) for x, c, _ in pts])
            Kmax = interp(lr, [(x, k) for x, _, k in pts])
            aL = 0.4
            out["Re"] = Re
        else:
            Car, Kmax, aL = tablas.TABLA_4_5_CUADRADO
        dbar, *_ = tablas.TABLA_4_2[s.categoria]
        alfa_p = tablas.TABLA_4_1[s.categoria][1]
        zmin = tablas.TABLA_4_2[s.categoria][3]
        Iv = dbar * (max(self.H, zmin) / 10.0) ** (-alfa_p)
        fIv = 1.0 - 3.0 * Iv if Iv <= 0.25 else 0.25
        Ka = Kmax * fIv
        zt = self.zeta + self.zeta_a + self.zeta_d
        me = self.me
        r = zt * me / (Ka * rho * b * b)
        c1 = aL ** 2 / 2.0 * (1.0 - r)
        c2 = aL ** 2 / Ka * rho * b * b / me * Car ** 2 / St ** 4 * b / self.H
        sy = b * math.sqrt(max(c1 + math.sqrt(c1 * c1 + c2), 0.0))
        kp = math.sqrt(2.0) * (1.0 + 1.2 * math.atan(0.75 * r ** 4))
        Y = sy * kp
        mitiga = 4 * math.pi * zt * me / (rho * b * b)
        out.update({"rho": rho, "Car": Car, "Kamax": Kmax, "aL": aL, "Iv": Iv, "fIv": fIv, "Ka": Ka, "zt": zt,
                    "me": me, "c1": c1, "c2": c2, "sy": sy, "kp": kp, "Y": Y, "mitiga": mitiga})
        return out

    # ------------------------------------------------------------ Apéndice 4B.1.1
    def galopeo(self, th, Vcrit):
        b, d, n_al, n_tr = self.dims(th)
        if self.seccion == "circular":
            aG, ref = 1.0, "Tabla B.1, sección circular"
        else:
            r = d / b
            lo, hi = tablas.TABLA_B1_RECTANGULO[0][0], tablas.TABLA_B1_RECTANGULO[-1][0]
            if lo - 1e-9 <= r <= hi + 1e-9:
                aG, ref = interp(r, tablas.TABLA_B1_RECTANGULO), f"Tabla B.1, rectángulo d/b = {r:.2f}"
            else:
                aG, ref = tablas.AG_OTRAS, f"d/b = {r:.2f} fuera de la Tabla B.1 → aG = 10"
        rho = tablas.RHO_AIRE
        Sc = 4 * math.pi * self.zeta * self.me / (rho * b * b)
        VCG = n_tr * 2 * b * Sc / aG
        VDH = self.sitio.VD_media(self.H)
        return {"aG": aG, "ref": ref, "Sc": Sc, "VCG": VCG, "VDH": VDH, "cumple": VCG > 1.25 * VDH,
                "relacion": VCG / Vcrit if Vcrit else 0.0}

    # ------------------------------------------------------------ Apéndice 4B.2.2
    def servicio(self, th, cms):
        VRs, origen = self.vr_servicio()
        if not VRs:
            return None
        b, d, n_al, n_tr = self.dims(th)
        s = self.sitio
        VR0 = s.VR
        try:
            s.VR = VRs
            f = factor_respuesta_rafaga(s, self.H, b, n_al, self.zeta, self.zeta_a, self.zeta_d)
        finally:
            s.VR = VR0
        alfa_p = tablas.TABLA_4_1[s.categoria][1]
        lm = self.lambda_m
        Kb = 1.67 ** (2 * alfa_p) / (1 + (2 * alfa_p - lm) / (1 + 2 * lm))
        Ca = 0.8 + abs(cms)
        rho = tablas.RHO_AIRE
        R = math.sqrt(f.R2)
        t = math.sqrt(2 * math.log(600.0 * n_al))
        kp = t + 0.6 / t
        me = self.me
        base_a = rho * b * Ca * f.VDp ** 2 * f.Iv * R * Kb / me
        base_x = rho * b * Ca * f.VDp ** 2 * f.FRR * Kb / (2 * me * (2 * math.pi * n_al) ** 2)
        a1, a0 = tablas.TABLA_B4.get(self.uso, tablas.TABLA_B4["oficinas"])
        n_lim = min(max(n_al, 0.20), 1.00)
        lim = a1 * math.log(n_lim) + a0
        return {"VRs": VRs, "origen": origen, "f": f, "Kb": Kb, "Ca": Ca, "R": R, "kp": kp, "base_a": base_a,
                "base_x": base_x, "lim": lim, "n": n_al, "n_fuera": not 0.20 <= n_al <= 1.00}

    # ------------------------------------------------------------ cálculo
    def calcular(self):
        s = self.sitio
        r = Resultado(caso="dinamico", titulo=self.titulo)
        z = self.niveles()
        if abs(z[-1] - self.H) > 0.01:
            r.advertencias.append(f"La suma de entrepisos ({z[-1]:.2f} m) difiere de H = {self.H:.2f} m.")
        qH = s.qz(self.H)
        r.qz_ref = qH
        lam = self.H / min(self.ancho_x, self.ancho_y)
        r.datos = [("Altura H", f"{self.H:.2f} m", ""),
                   ("Planta", (f"Ø {self.ancho_x:.2f} m" if self.seccion == "circular"
                               else f"{self.ancho_x:.2f} × {self.ancho_y:.2f} m"), ""),
                   ("Número de niveles", f"{len(z) - 1}", ""), ("λ = H/D", f"{lam:.2f}", "Inciso 1.4"),
                   ("ζ estructural", f"{self.zeta}", "Tabla 4.3"),
                   ("Masa equivalente me = densidad × área de planta",
                    f"{self.densidad:.1f} kg/m³ × {self.area_planta:.2f} m² = {self.me:,.0f} kg/m".replace(",", " "),
                    "Ec. 4.51"),
                   ("Forma modal Φ1(z) = (z/H)^λm", f"λm = {self.lambda_m:g}", "Ec. B.10b")]
        r.pasos = s.pasos(self.H)
        tipo = "Tipo 2" if (lam > 5 or min(self.n1_x, self.n1_y) < 1.0) else "Tipo 1"
        r.pasos.append((f"λ = {lam:.2f}, n1 = {min(self.n1_x, self.n1_y):.3f} Hz → estructura {tipo}", "Inciso 1.4"))
        if tipo == "Tipo 1":
            r.advertencias.append("La estructura clasifica como Tipo 1; el análisis estático sería suficiente.")
        dib = {"tipo": "dinamico", "z": z, "dirs": {}, "ancho_x": self.ancho_x, "ancho_y": self.ancho_y,
               "seccion": self.seccion}
        tipo3 = tipo4 = False
        for th in self.direcciones:
            b, d, n1, n_tr = self.dims(th)
            f = factor_respuesta_rafaga(s, self.H, b, n1, self.zeta, self.zeta_a, self.zeta_d)
            r.pasos.append((f"— Dirección θ = {th}° (b = {b:.2f} m, d = {d:.2f} m, n1 = {n1} Hz) —", ""))
            r.pasos += pasos_frr(f, s, self.H, b, n1)
            cms = C.cpe_sotavento(True, d / b, 0.0, "plano")
            fac = f.FRR / (1.0 + 7.0 * f.Iv)
            filas = []
            fuerzas = []
            for i, zi in enumerate(z):
                hb = (z[i] - z[i - 1]) / 2 if i > 0 else 0.0
                ht = (z[i + 1] - z[i]) / 2 if i < len(z) - 1 else 0.0
                A = b * (hb + ht)
                q = s.qz(zi)
                pe_b = 0.8 * q
                pe_s = cms * qH
                fila = [f"{zi:.2f}", P(q), f"{A:.2f}"]
                net = None
                for c in self.cpi:
                    pi = c * qH
                    Fb = (pe_b * fac - pi) * A
                    Fs = (pe_s * fac - pi) * A
                    fila += [F(Fb), F(Fs)]
                    net = Fb - Fs
                fila.append(F(net))
                filas.append(fila)
                fuerzas.append((zi, net))
            cols = ["z (m)", f"qz {UP}", "Aexp m²"]
            for c in self.cpi:
                cols += [f"Feq barlovento Cpi={c:+.2f} ({UF})", f"Feq sotavento Cpi={c:+.2f} ({UF})"]
            cols.append(f"Fuerza neta en la dirección del viento ({UF})")
            V = sum(Fz for _, Fz in fuerzas)
            Mv = sum(Fz * zz for zz, Fz in fuerzas)
            r.tablas.append(Tabla(
                f"Fuerzas estáticas equivalentes – θ = {th}°", cols, filas, grupo="Análisis dinámico",
                nota=(f"FRR = {f.FRR:.3f}; Iv(zs) = {f.Iv:.3f}; pe barlovento = 0.80·qz(z); pe sotavento = "
                      f"{cms:.2f}·qz(H) = {P(cms * qH)}; pi = Cpi·qz(H). Fuerza neta = Feq,barlovento − "
                      f"Feq,sotavento (la presión interior se cancela). Cortante basal = {F(V)}; "
                      f"momento de volteo = {M(Mv)}.")))
            w = {0: (1, 0, 0), 180: (-1, 0, 0), 90: (0, 1, 0), 270: (0, -1, 0)}[th]
            r.patrones.append(PatronCarga(f"WD{th}", f"Viento dinámico θ = {th}° (Feq por nivel)", w,
                                          fuerzas_nivel=[(zz, Fz * w[0], Fz * w[1]) for zz, Fz in fuerzas]))
            dib["dirs"][th] = {"F": fuerzas, "FRR": f.FRR, "b": b, "d": d}

            # ---------------- vórtices periódicos (4.9)
            v = self.vortices(th)
            r.pasos.append((f"V'D(H) = FT·F'rz(H)·VR/3.6 = {s.FT(self.H):.2f}·{s.Frz_media(self.H):.3f}·{s.VR:.2f}/3.6 = "
                            f"{v['VDH']:.2f} m/s", "Inciso 4.2"))
            r.pasos.append((f"Vcrit = b·n1,y/St = {b:.2f}·{n_tr}/{v['St']:.2f} = {v['Vcrit']:.2f} m/s; 0.8Vcrit = "
                            f"{0.8 * v['Vcrit']:.2f} m/s → " +
                            ("V'D(H) < 0.8Vcrit: los vórtices periódicos pueden despreciarse" if v["despreciable"]
                             else "V'D(H) ≥ 0.8Vcrit: deben considerarse las fuerzas por vórtices"),
                            "Ecs. 4.44 y 4.45"))
            if not v["despreciable"]:
                tipo3 = True
                r.pasos.append((f"Ka = Ka,máx·f(Iv) = {v['Kamax']:.2f}·{v['fIv']:.3f} = {v['Ka']:.3f}; c1 = {v['c1']:.4g}; "
                                f"c2 = {v['c2']:.4g}; σy = b(c1 + √(c1²+c2))^½ = {v['sy']:.4f} m; kp = {v['kp']:.3f}; "
                                f"YF,máx = σy·kp = {v['Y']:.4f} m", "Ecs. 4.47 a 4.55"))
                fv = []
                fz = []
                for i, zi in enumerate(z):
                    hb = (z[i] - z[i - 1]) / 2 if i > 0 else 0.0
                    ht = (z[i + 1] - z[i]) / 2 if i < len(z) - 1 else 0.0
                    Fw = (2 * math.pi * n_tr) ** 2 * v["me"] * self.phi(zi) * v["Y"]
                    fv.append([f"{zi:.2f}", round(self.phi(zi), 4), W(Fw), F(Fw * (hb + ht))])
                    fz.append((zi, Fw * (hb + ht)))
                r.tablas.append(Tabla(
                    f"Fuerzas por vórtices periódicos (perpendiculares al viento) – θ = {th}°",
                    ["z (m)", "Φ1,y(z)", f"Fw(z) ({UW})", f"Fuerza en el nivel ({UF})"], fv, grupo="Vórtices y aeroelasticidad",
                    nota=(f"Fw(z) = (2πn1,y)²·m(z)·Φ1,y(z)·YF,máx (ec. 4.46) con m(z) = me = {v['me']:,.0f} kg/m, "
                          f"n1,y = {n_tr} Hz, YF,máx = {v['Y']:.4f} m. Actúan perpendiculares a la dirección del "
                          f"viento y se combinan con las fuerzas en la dirección del viento según el criterio del "
                          f"ingeniero. 4πζme/(ρb²) = {v['mitiga']:.2f} " +
                          ("> 8: las amplitudes pueden reducirse con elementos aerodinámicos (ec. 4.56)."
                           if v["mitiga"] > 8 else "≤ 8: los elementos aerodinámicos no son eficaces (ec. 4.56); "
                           "considere amortiguadores.")).replace(",", " ")))
                wt = (-w[1], w[0], 0)
                r.patrones.append(PatronCarga(f"WV{th}", f"Vórtices periódicos θ = {th}° (fuerzas transversales)", wt,
                                              fuerzas_nivel=[(zz, Fz * wt[0], Fz * wt[1]) for zz, Fz in fz]))
                dib["dirs"][th]["Fv"] = fz

            # ---------------- galopeo (4.10 y 4B.1.1)
            g = self.galopeo(th, v["Vcrit"])
            r.pasos.append((f"Galopeo: aG = {g['aG']:.2f} ({g['ref']}); Sc = 4πζme/(ρb²) = {g['Sc']:.2f}; "
                            f"VCG = n1,y·2b·Sc/aG = {g['VCG']:.1f} m/s " +
                            (f"> 1.25V'D = {1.25 * g['VDH']:.2f} m/s → no se presenta galopeo" if g["cumple"]
                             else f"≤ 1.25V'D = {1.25 * g['VDH']:.2f} m/s → POSIBLE GALOPEO"),
                            "Apéndice 4B, ecs. B.1 a B.3"))
            if not g["cumple"]:
                tipo4 = True
                r.advertencias.append(f"θ = {th}°: VCG = {g['VCG']:.1f} m/s ≤ 1.25V'D; la estructura es susceptible al "
                                      "galopeo (Tipo 4). Se requieren estudios en túnel de viento o aumentar ζ o la rigidez.")
            if 0.7 < g["relacion"] < 1.5:
                r.advertencias.append(f"θ = {th}°: 0.7 < VCG/Vcrit = {g['relacion']:.2f} < 1.5; la ec. B.4 pide estudios "
                                      "en túnel de viento (interacción vórtices–galopeo).")

            # ---------------- servicio: desplazamiento y aceleración (4B.2.2)
            sv = self.servicio(th, cms)
            if sv is None:
                r.advertencias.append("Sin VR de servicio (T = 10 años): capture «VR para servicio» o elija una ciudad "
                                      "para revisar aceleraciones.")
                continue
            fs = sv["f"]
            r.pasos.append((f"Servicio θ = {th}°: VR = {sv['VRs']:.2f} km/h ({sv['origen']}); V'D(zs) = {fs.VDp:.3f} m/s; "
                            f"Iv(zs) = {fs.Iv:.3f}; R = √{fs.R2:.3f} = {sv['R']:.3f}; Kb = {sv['Kb']:.3f}; "
                            f"Ca = 0.80 + {abs(cms):.3f} = {sv['Ca']:.3f}; kp = √(2ln(600n1)) + 0.6/√(2ln(600n1)) = "
                            f"{sv['kp']:.3f}", "Apéndice 4B, ecs. B.10 a B.13"))
            fa = []
            for zi in z:
                ph = self.phi(zi)
                sig = sv["base_a"] * ph
                X = sv["kp"] * sig
                fa.append([f"{zi:.2f}", round(ph, 4), round(sig, 4), round(X, 4), round(X / 9.81 * 1000, 3),
                           f"{sv['base_x'] * ph * 1000:.1f}"])
            Xh = sv["kp"] * sv["base_a"]
            mg = Xh / 9.81 * 1000
            dH = sv["base_x"] * 1000
            cumple_a = mg <= sv["lim"]
            r.tablas.append(Tabla(
                f"Aceleración y desplazamiento máximos en la dirección del viento – θ = {th}°",
                ["z (m)", "Φ1,x(z)", "σẌ (m/s²)", "Ẍmáx (m/s²)", "Ẍmáx (mili-g)", "Xmáx (mm)"], fa,
                grupo="Servicio (aceleraciones)",
                nota=(f"Procedimiento 1 del inciso 4B.2.2.2 con VR = {sv['VRs']:.2f} km/h. Límite para {self.uso} "
                      f"(Tabla B.4): {sv['lim']:.2f} mili-g con n1 = {sv['n']} Hz. En la azotea Ẍmáx = {mg:.2f} mili-g → "
                      f"{'CUMPLE' if cumple_a else 'NO CUMPLE'}. Desplazamiento máximo (ec. B.9) = {dH:.1f} mm; "
                      f"límite H/500 = {self.H / 500 * 1000:.1f} mm → "
                      f"{'CUMPLE' if dH <= self.H / 500 * 1000 else 'NO CUMPLE'}.")))
            r.pasos.append((f"Ẍmáx(H) = {Xh:.4f} m/s² = {mg:.2f} mili-g {'≤' if cumple_a else '>'} {sv['lim']:.2f} mili-g "
                            f"({self.uso}) → {'CUMPLE' if cumple_a else 'NO CUMPLE'}", "Tabla B.4"))
            if not cumple_a:
                r.advertencias.append(f"θ = {th}°: la aceleración en la azotea ({mg:.2f} mili-g) excede el límite para "
                                      f"{self.uso} ({sv['lim']:.2f} mili-g). Se recomienda aumentar el amortiguamiento "
                                      "(inciso 4.4.1).")
            if sv["n_fuera"]:
                r.advertencias.append(f"n1 = {sv['n']} Hz fuera de 0.20–1.00 Hz de la Tabla B.4; se acotó el límite.")
            dib["dirs"][th]["acel"] = mg
        if tipo3 and not tipo4:
            r.advertencias.append("La estructura es sensible a vórtices periódicos (Tipo 3): revise las fuerzas "
                                  "transversales de la tabla «Fuerzas por vórtices periódicos».")
        r.dibujo = dib
        return r
