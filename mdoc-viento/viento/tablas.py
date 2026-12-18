"""Tablas del Manual de Diseño de Obras Civiles CFE - C.1.4 Diseño por Viento (2020).

Cada tabla indica la página de la sección de Recomendaciones de donde se transcribió.
Unidades: m, km/h, Pa, kg/m² según se indique.
"""

# --------------------------------------------------------------------------
# Tabla 2.2  Valores de c, alfa y delta (p. 24)
# --------------------------------------------------------------------------
TABLA_2_2 = {  # categoria: (c, alfa, delta)
    1: (1.142, 0.061, 280.0),
    2: (1.000, 0.095, 350.0),
    3: (0.832, 0.140, 410.0),
    4: (0.668, 0.192, 470.0),
}

# --------------------------------------------------------------------------
# Tabla 2.3  Factor de topografía local FT (p. 25)  sitios protegidos / normales
# Los sitios expuestos (promontorios y terraplenes) se calculan con ec. 2.6-2.8
# --------------------------------------------------------------------------
FT_PROTEGIDO = 0.9
FT_NORMAL = 1.0

# --------------------------------------------------------------------------
# Tabla 3.1  Altitud (msnm) - presión barométrica (mm Hg) (p. 30)
# --------------------------------------------------------------------------
TABLA_3_1 = [(0, 760), (500, 720), (1000, 675), (1500, 635),
             (2000, 600), (2500, 565), (3000, 530), (3500, 495)]

# --------------------------------------------------------------------------
# Tabla 3.2  Cpe muros barlovento (MB) y sotavento (MS), planta rectangular (p. 35)
# --------------------------------------------------------------------------
CPE_MB = 0.80
# Sotavento, normal a cumbrera, 1-2 aguas, 0<=gamma<10 ; y paralela (90°) 1-2 aguas, cualquier gamma
CPE_MS_DB = [(1.0, -0.50), (2.0, -0.30), (4.0, -0.20)]      # (d/b, Cpe) interpolar
# Sotavento techos a cuatro aguas (0° o 90°):
#   10<=gamma<=15: -0.30 ; gamma=20: -0.40 ; gamma>=25: d/b<=0.1 -> -0.75, d/b>=0.3 -> -0.50
CPE_MS_4AGUAS_15 = -0.30
CPE_MS_4AGUAS_20 = -0.40
CPE_MS_4AGUAS_25_DB = [(0.1, -0.75), (0.3, -0.50)]

# --------------------------------------------------------------------------
# Tabla 3.3  Cpe muros laterales (ML) (p. 35): distancia desde arista de barlovento
# --------------------------------------------------------------------------
CPE_ML = [(1.0, -0.65), (2.0, -0.50), (3.0, -0.30), (None, -0.20)]  # (hasta x/h, Cpe)

# --------------------------------------------------------------------------
# Tabla 3.4(a)  Cpe cubierta de barlovento (CB) para gamma >= 10° (p. 36)
#   h/d: {gamma: (caso1, caso2)} ; gamma>=45: caso1 0.0, caso2 0.8*sen(gamma)
# --------------------------------------------------------------------------
TABLA_3_4A = {
    0.25: {10: (-0.70, -0.30), 15: (-0.50, 0.00), 20: (-0.30, 0.20), 25: (-0.20, 0.30),
           30: (-0.20, 0.40), 35: (0.00, 0.50), 45: (0.00, 'sen')},
    0.50: {10: (-0.90, -0.40), 15: (-0.70, -0.30), 20: (-0.40, 0.00), 25: (-0.30, 0.20),
           30: (-0.20, 0.30), 35: (-0.20, 0.40), 45: (0.00, 'sen')},
    1.00: {10: (-1.30, -0.60), 15: (-1.00, -0.50), 20: (-0.70, -0.30), 25: (-0.50, 0.00),
           30: (-0.30, 0.20), 35: (-0.20, 0.30), 45: (0.00, 'sen')},
}

# --------------------------------------------------------------------------
# Tabla 3.4(b)  CB y CS para gamma < 10°, y CT de techos a 1 o 2 aguas (p. 37)
#   zonas por distancia desde la arista superior del muro de barlovento (en h)
#   (hasta x/h, caso1, caso2) ; valores entre paréntesis del manual para h/d>=1
# --------------------------------------------------------------------------
TABLA_3_4B = {
    0.5: [(0.5, -0.90, -0.40), (1.0, -0.90, -0.40), (2.0, -0.50, 0.00),
          (3.0, -0.30, 0.10), (None, -0.20, 0.20)],
    1.0: [(0.5, -1.30, -0.60), (1.0, -0.70, -0.30), (2.0, -0.70, -0.30),
          (3.0, -0.70, -0.30), (None, -0.70, -0.30)],
}

# --------------------------------------------------------------------------
# Tabla 3.4(c)  Cubierta de sotavento (CS) gamma >= 10° y CT de techos a 4 aguas (p. 38)
#   h/d: {gamma: Cpe} ; gamma >= 25 -> 'bd' (depende de b/d)
#   para gamma>=25: b/d<=3: -0.60 ; 3<b/d<8: -0.06(7+b/d) ; b/d>=8: -0.90
# --------------------------------------------------------------------------
TABLA_3_4C = {
    0.25: {10: -0.30, 15: -0.50, 20: -0.60, 25: 'bd'},
    0.50: {10: -0.50, 15: -0.50, 20: -0.60, 25: 'bd'},
    1.00: {10: -0.70, 15: -0.60, 20: -0.60, 25: 'bd'},
}

# --------------------------------------------------------------------------
# Tabla 3.5  Factor KA (p. 40): A<=10 -> 1.0 ; 25 -> 0.9 ; >=100 -> 0.8 (interpolar)
# --------------------------------------------------------------------------
TABLA_3_5 = [(10.0, 1.0), (25.0, 0.9), (100.0, 0.8)]

# --------------------------------------------------------------------------
# Tabla 3.6  Factor de presión local KL (p. 43)
# --------------------------------------------------------------------------
TABLA_3_6 = [
    # (caso, referencia, presion, hD, Af_coef (multiplica a0^2), proximidad, KL)
    (1, 'MBA1', '+', None, 0.25, None, 1.50),
    (2, 'CBC1', '-', None, 0.25, ('<', 1.0, 'esquina'), 3.00),
    (3, 'CBA1', '-', None, 1.00, ('<', 1.0), 1.50),
    (4, 'CBA2', '-', None, 0.25, ('<', 0.5), 2.00),
    (5, 'CSA3', '-', None, 1.00, ('<', 1.0), 1.50),
    (6, 'CSA4', '-', None, 0.25, ('<', 0.5), 2.00),
    (7, 'MLA1', '-', '<=1', 1.00, ('<', 1.0), 1.50),
    (8, 'MLA2', '-', '<=1', 0.25, ('<', 0.5), 2.00),
    (9, 'MLA3', '-', '>1', 0.25, ('>', 1.0), 1.50),
    (10, 'MLA4', '-', '>1', 1.00, ('<', 1.0), 2.00),
    (11, 'MLA5', '-', '>1', 0.25, ('<', 0.5), 3.00),
]
KL_CPE_MIN = -3.0   # límite negativo de KL*Cpe (p. 42)
KRA_RECUBRIMIENTOS = 1.50

# --------------------------------------------------------------------------
# Tabla 3.7  Factor Kr por parapetos (p. 46)
# --------------------------------------------------------------------------
TABLA_3_7_BAJOS = [(0.07, 1.00), (0.10, 0.80), (0.20, 0.50)]   # hp/h, h<=25 m
TABLA_3_7_ALTOS = [(0.02, 1.00), (0.03, 0.80), (0.05, 0.50)]   # hp/D, h>25 m

# --------------------------------------------------------------------------
# Tabla 3.8(a)  Cpi muros permeables (p. 49)  -> lista de valores (casos separados)
# --------------------------------------------------------------------------
TABLA_3_8A = {
    '1a': ('Un muro permeable (barlovento), los otros impermeables', ['Cpe_MB']),
    '1b': ('Un muro permeable (no barlovento), los otros impermeables', [-0.30]),
    '2a': ('Dos o tres muros igualmente permeables, barlovento permeable', [-0.10, 0.20]),
    '2b': ('Dos o tres muros igualmente permeables, barlovento impermeable', [-0.30]),
    '3': ('Todos los muros permeables', [-0.30, 0.00]),
    '4': ('Construcción sellada eficientemente, ventanas que no abren', [-0.20, 0.00]),
}

# --------------------------------------------------------------------------
# Tabla 3.8(b)  Cpi con aberturas dominantes (p. 50)
#   relación r = área aberturas dominantes / suma de otras aberturas y permeabilidad
#   r<=0.5: (c1, c2) ; r=1: (c1, c2) ; r=2: factor*Cpe ; r=3 ; r>=6
# --------------------------------------------------------------------------
TABLA_3_8B = {
    'MB': {0.5: (-0.30, 0.00), 1.0: (-0.10, 0.20), 2.0: 0.70, 3.0: 0.85, 6.0: 1.00},
    'MS': {0.5: (-0.30, 0.00), 1.0: (-0.30, 0.00), 2.0: 1.00, 3.0: 1.00, 6.0: 1.00},
    'ML': {0.5: (-0.30, 0.00), 1.0: (-0.30, 0.00), 2.0: 1.00, 3.0: 1.00, 6.0: 1.00},
    'TECHO': {0.5: (-0.30, 0.00), 1.0: (-0.30, 0.00), 2.0: 1.00, 3.0: 1.00, 6.0: 1.00},
}

# --------------------------------------------------------------------------
# Tabla 3.9  Techos a dos aguas en claros múltiples (p. 53)
#   a = 0.70 ; c,g = Tabla 3.4 ; m = (-0.30, 0.20) gamma<10, (-0.50, 0.30) gamma>=10 ; s = -0.20
# Tabla 3.10  Techos dentados en sierra (p. 53)
# --------------------------------------------------------------------------
TABLA_3_9 = {'a': 0.70, 'm_lt10': (-0.30, 0.20), 'm_ge10': (-0.50, 0.30), 's': -0.20}
TABLA_3_10 = {
    0: {'a': (0.70, 0.70), 'c': (-0.90, -0.90), 'g': (-0.90, -0.90), 'j': (-0.50, 0.20),
        'm': (-0.50, 0.50), 'n': (-0.50, 0.30), 'x': (-0.30, 0.50), 'y': (-0.40, -0.40),
        's': (-0.20, -0.20)},
    180: {'a': (-0.20, -0.20), 'c': (-0.20, 0.20), 'g': (-0.30, -0.30), 'j': (-0.20, 0.20),
          'm': (-0.40, -0.40), 'n': (-0.40, -0.40), 'x': (-0.70, -0.70), 'y': (-0.30, -0.30),
          's': (0.70, 0.70)},
}

# --------------------------------------------------------------------------
# Tabla 3.11  Cubierta de arco circular o domo, viento normal a la cumbrera (p. 56)
#   rc/d: {'B': [(a,b) caso1 ; caso2 0.0], 'C': ..., 'S': ...}
#   Cpe = a + b*(h/rc)  (h/rc <= 2)
# --------------------------------------------------------------------------
TABLA_3_11 = {
    0.09: {'B': (-0.20, -0.40), 'C': (-0.55, -0.20), 'S': (-0.40, -0.20)},
    0.20: {'B': (0.30, -0.40), 'C': (-0.55, -0.20), 'S': (-0.25, -0.20)},
    0.50: {'B': (0.50, -0.40), 'C': (-0.55, -0.20), 'S': (-0.10, -0.20)},
}

# --------------------------------------------------------------------------
# Tabla 4.1  b̄ y alfa' (p. 104) ; Tabla 4.2  d̄, alfa_barra, z0, zmin, zmax (p. 107)
# --------------------------------------------------------------------------
TABLA_4_1 = {1: (1.17, 0.10), 2: (1.00, 0.14), 3: (0.82, 0.19), 4: (0.61, 0.26)}
TABLA_4_2 = {1: (0.12, 0.44, 0.001, 1.0, 200.0), 2: (0.17, 0.52, 0.020, 2.0, 200.0),
             3: (0.25, 0.61, 0.200, 5.0, 200.0), 4: (0.39, 0.67, 1.000, 10.0, 200.0)}

# --------------------------------------------------------------------------
# Tabla 4.3  Amortiguamiento estructural (p. 111)
# --------------------------------------------------------------------------
TABLA_4_3 = {
    'Edificios de concreto reforzado y presforzado': 0.016,
    'Edificios de acero': 0.008,
    'Estructuras mixtas de concreto y acero': 0.013,
    'Chimeneas y torres de concreto reforzado': 0.010,
    'Chimeneas de acero soldadas sin recubrimiento, sin aislamiento': 0.002,
    'Chimeneas de acero soldadas sin recubrimiento, con aislamiento': 0.003,
    'Chimeneas de acero con una capa de recubrimiento y aislamiento (0.002-0.006)': 0.004,
    'Chimeneas de acero con dos o más capas de recubrimiento (0.003-0.006)': 0.0045,
    'Chimeneas de acero con recubrimiento interior de tabiques': 0.011,
    'Chimeneas de acero con recubrimiento interior de concreto lanzado': 0.005,
    'Torres de celosía soldadas': 0.003,
    'Torres de celosía atornilladas, tornillos de alta resistencia': 0.005,
    'Torres de celosía atornilladas, tornillos de baja resistencia': 0.008,
    'Soporte de aerogeneradores de concreto': 0.006,
    'Soporte de aerogeneradores de acero': 0.002,
}

# --------------------------------------------------------------------------
# Tabla B.3  Estados límite de servicio (Apéndice 4B, p. 461)
# --------------------------------------------------------------------------
DISTORSION_SIN_NO_ESTRUCTURALES = 1 / 200
DISTORSION_CON_NO_ESTRUCTURALES = 1 / 500
DESPLAZAMIENTO_LATERAL = 1 / 500   # H/500

# --------------------------------------------------------------------------
# Techos aislados (3.5.5, p. 57-62).  pn = Cpn KA KL qz, KA = 1.0
# Tabla 3.12(a) un agua, 0.25 <= h/d <= 1
#   {theta: {gamma: {'libre': [(Cpb, Cps) caso1, caso2...], 'obstruido': [...]}}}
# --------------------------------------------------------------------------
TABLA_3_12A = {
    0: {
        0: {'libre': [(-0.30, -0.40), (0.40, 0.00)], 'obstruido': [(-1.00, -0.80), (0.40, 0.40)]},
        15: {'libre': [(-1.00, -0.60), (-1.00, 0.00)], 'obstruido': [(-1.50, -1.00), (-1.50, 0.20)]},
        30: {'libre': [(-2.20, -1.10), (-2.20, -0.20)], 'obstruido': [(-2.70, -1.30), (-2.70, 0.00)]},
    },
    180: {
        0: {'libre': [(-0.30, -0.40), (0.40, 0.00)], 'obstruido': [(-1.00, -0.80), (0.40, 0.40)]},
        15: {'libre': [(0.80, 0.40)], 'obstruido': [(0.80, -0.20)]},
        30: {'libre': [(1.60, 0.80)], 'obstruido': [(1.60, 0.00)]},
    },
}
# Tabla 3.12(b) un agua 0.05 <= h/d < 0.25, gamma <= 5 y theta 0/180, o todo gamma con theta=90
#   0-1h: Cpb de 3.12(a) gamma=0 ; 1h-2h: Cps de 3.12(a) gamma=0 ; >2h: valores
TABLA_3_12B_MAS_2H = {'libre': (-0.20, 0.20), 'obstruido': (-0.40, 0.20)}

# Tabla 3.13 dos aguas, 0.25 <= h/d <= 1  (theta 0 y 180)
TABLA_3_13 = {
    15.0: {'libre': [(-0.30, -0.40), (0.40, 0.00)], 'obstruido': [(-1.20, -0.90)]},
    22.5: {'libre': [(-0.30, -0.60), (0.60, 0.00)], 'obstruido': [(-0.90, -1.10)]},
    30.0: {'libre': [(-0.30, -0.70), (0.80, 0.00)], 'obstruido': [(-0.50, -1.30)]},
}
# Tabla 3.14 invertidos, 0.25 <= h/d <= 1
TABLA_3_14 = {
    7.5: {'libre': [(-0.60, 0.30), (0.40, 0.30)], 'obstruido': [(-0.70, -0.30)]},
    15.0: {'libre': [(-0.60, 0.50), (0.40, 0.50)], 'obstruido': [(-0.80, -0.20)]},
    22.5: {'libre': [(-0.70, 0.70), (0.30, 0.70)], 'obstruido': [(-1.00, -0.20)]},
    30.0: {'libre': [(-0.70, 0.90), (0.30, 0.90)], 'obstruido': [(-1.20, -0.20)]},
}
# Tabla 3.15 KL techos aislados y toldos (a1 = 0.2 * menor dimensión en planta)
#   caso1 1.5: A <= a1^2 a < a1 del borde (gamma>=10 también desde cumbrera)
#   caso2 2.0: A <= 0.25 a1^2 a < 0.5 a1 del borde
#   caso3 3.0: A <= 0.25 a1^2 a < 0.5 a1 de la esquina de barlovento, gamma < 10
#   casos 1 y 2 excluyen techos invertidos

# --------------------------------------------------------------------------
# Techos en voladizo, Tabla 3.17 (p. 68), -7 < gamma < 7, theta = 0
#   zona: {'<=1.4': [(Cpv1, Cpv2) caso1, caso2], '>1.4': [...]}   (h/Lv)
# --------------------------------------------------------------------------
TABLA_3_17 = {
    'interior': {'<=1.4': [(-1.80, -1.10), (0.25, 0.15)], '>1.4': [(-1.40, -1.40), (0.20, -0.15)]},
    'extrema': {'<=1.4': [(-1.30, -1.00), (0.55, 0.65)], '>1.4': [(-1.90, -1.10), (0.20, 0.00)]},
}

# --------------------------------------------------------------------------
# Letreros y muros aislados (3.5.8, p. 68-71):  pn = Cpn KP qz(H) ; KP = 1-(1-phi)^2
# Tabla 3.18(a) theta=0 (e=0):
#   0.5<=b/h<=5, 0.2<=h/H<=1 : 1.30 + 0.50[0.30 + log10(b/h)](0.80 - h/H)
#   b/h>5, 0.2<=h/H<=1      : 1.70 - 0.50 h/H
#   cualquier b/h, h/H<0.2  : 1.40 + 0.30 log10(b/h)
# Tabla 3.18(b) theta=45, 0.5<=b/h<=5: mismas expresiones con e = 0.20 b
# Tabla 3.18(c) theta=45, b/h>5: por zonas desde el borde libre de barlovento
# Tabla 3.18(d) theta=90: por zonas, caso 1 (-) y caso 2 (+)
# Nota: h/H > 0.7 -> el letrero se trata como muro aislado (zonas en H)
# --------------------------------------------------------------------------
TABLA_3_18C = {'letrero': [(2.0, 3.00), (4.0, 1.50), (None, 0.75)],   # zonas en h
               'muro': [(2.0, 2.40), (4.0, 1.20), (None, 0.60)]}      # zonas en H
TABLA_3_18C_ESQUINA = {'letrero': 2.2, 'muro': 1.8}   # esquina que se extiende más de 1h
TABLA_3_18D = {'letrero': [(2.0, 1.20), (4.0, 0.60), (None, 0.30)],   # +/- ; zonas en h
               'muro': [(2.0, 1.00), (4.0, 0.25), (None, 0.25)]}      # zonas en H

# --------------------------------------------------------------------------
# Silos y tanques cilíndricos (3.5.9, p. 71-74), 0.25 <= he/b <= 4
#   pe = Cpe KA KL qz ; muros: KA = KL = 1 ; Cpe = Ks Cpc
#   Cpc = -0.5 + 0.4cosB + 0.8cos2B + 0.3cos3B - 0.1cos4B - 0.05cos5B
#   Ks = 1 si Cpc >= -0.15 ; Ks = 1 - 0.55 (Cpc + 0.15) log10(he/b) si Cpc < -0.15
#   Techo (0 <= gamma <= 30): Tabla 3.19 Zona A = -0.80, Zona B = -0.50
#   Superficie inferior de tanques elevados: +0.8 o -0.6 (interpolar a 0 si elevación < he/3)
#   Fuerza de arrastre Fa = 0.63 b he qz(h)
#   Sin techo: Cpi = -0.9 - 0.35 log10(he/b)
# --------------------------------------------------------------------------
TABLA_3_19 = {'A': -0.80, 'B': -0.50}
SILO_INFERIOR = (0.80, -0.60)

# --------------------------------------------------------------------------
# Vórtices periódicos (inciso 4.9, pp. 125 a 129)
#   Vcrit = b·n1,y/St (ec. 4.45); se desprecian si V'D(H) < 0.8 Vcrit (ec. 4.44)
#   St = 0.12 sección cuadrada, 0.20 circular
# Tabla 4.5: (Car, Ka,máx, aL); en cilindros Car y Ka,máx varían con log10(Re)
# --------------------------------------------------------------------------
STROUHAL = {"rectangular": 0.12, "circular": 0.20}
TABLA_4_5_CUADRADO = (0.04, 6.0, 0.4)
TABLA_4_5_CILINDRO = [(1e5, 0.02, 2.0), (5e5, 0.005, 0.5), (1e6, 0.01, 1.0)]   # (Re, Car, Ka,máx); aL = 0.4
VISCOSIDAD_AIRE = 15e-6     # m²/s (ec. 4.52)
RHO_AIRE = 1.225            # kg/m³ (Apéndice 4B)

# --------------------------------------------------------------------------
# Galopeo (Apéndice 4B.1.1, Tabla B.1): aG para secciones rectangulares en función de d/b
#   VCG = n1,y·2b·Sc/aG (B.1); Sc = 4π ζest me/(ρ b²) (B.2); se evita si VCG > 1.25 V'D (B.3)
#   túnel de viento si 0.7 < VCG/Vcrit < 1.5 (B.4); aG = 10 para secciones no incluidas
# --------------------------------------------------------------------------
TABLA_B1_RECTANGULO = [(1 / 3, 0.4), (0.5, 0.7), (2 / 3, 1.0), (1.0, 1.2), (1.5, 1.7), (2.0, 2.0)]
AG_OTRAS = 10.0

# --------------------------------------------------------------------------
# Aceleraciones (Apéndice 4B.2.2.2, Tabla B.4): límites en mili-g, 0.20 ≤ n1 ≤ 1.00 Hz
# --------------------------------------------------------------------------
TABLA_B4 = {"oficinas": (-4.35, 5.5), "residencial": (-2.36, 3.0)}
