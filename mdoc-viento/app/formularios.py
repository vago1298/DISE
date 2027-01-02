"""Definición de los formularios de entrada de cada caso (la interfaz los genera)."""
from viento import tablas

DIRS = [0, 90, 180, 270]

# tipo: num | int | sel | bool | dirs | chips | lista | cpi | texto
SITIO = [
    {"id": "ciudad", "et": "Ciudad (Apéndice 4C)", "tipo": "ciudad"},
    {"id": "grupo", "et": "Grupo de importancia", "tipo": "sel", "op": [["A", "A – T = 200 años"], ["B", "B – T = 50 años"], ["C", "C – T = 10 años"]], "def": "B", "ref": "Inciso 1.3 / 2.2.1"},
    {"id": "criterio", "et": "Criterio para la velocidad regional", "tipo": "sel", "op": [["fijo", "Periodo de retorno fijo (inciso 2.2.1)"], ["optimo", "Diseño óptimo VRO: Q = 15 grupo A, Q = 5 grupo B (inciso 2.2.2)"]], "def": "fijo", "ref": "Inciso 2.2"},
    {"tipo": "mapa_isotacas"},
    {"id": "VR", "et": "Velocidad regional VR", "tipo": "num", "u": "km/h", "def": 150.0, "ref": "Tablas C.1 / C.2"},
    {"id": "VR_recubrimientos", "et": "VR para recubrimientos (vacío = VR)", "tipo": "num", "u": "km/h", "def": None, "opcional": True, "ref": "Inciso Kra"},
    {"id": "categoria", "et": "Categoría de terreno", "tipo": "sel", "op": [[1, "1 – Terreno abierto, plano, sin obstrucciones"], [2, "2 – Plano u ondulado con pocas obstrucciones"], [3, "3 – Numerosas obstrucciones (suburbano)"], [4, "4 – Numerosas obstrucciones altas (centro urbano)"]], "def": 2, "ref": "Tabla 2.1"},
    {"tipo": "figura", "src": "figuras/tabla2_1_categorias.png", "et": "Categorías del terreno (figura de tu Excel, Tabla 2.1): R1 = categoría 1, terreno abierto o costa; R2 = categoría 2, pocas obstrucciones; R3 = categoría 3, zona suburbana o industrial; R4 = categoría 4, centro de ciudad"},
    {"id": "altitud", "et": "Altitud sobre el nivel del mar", "tipo": "num", "u": "m", "def": 0.0, "ref": "Tabla 3.1"},
    {"id": "temperatura", "et": "Temperatura media anual de las mínimas diarias", "tipo": "num", "u": "°C", "def": 15.0, "ref": "Apéndice 4C"},
    {"id": "topo_tipo", "et": "Topografía local", "tipo": "sel", "op": [["normal", "Normal (T3) – terreno prácticamente plano, pendientes < 5 % (FT = 1.0)"], ["protegido", "Protegido (T2) – valle cerrado (FT = 0.9)"], ["expuesto", "Expuesto (T5) – promontorio o terraplén (ecs. 2.6–2.8, Fig 2.7)"]], "def": "normal", "ref": "Tabla 2.3"},
    {"tipo": "figura", "src": "figuras/tabla2_3_topografia.png", "et": "Topografía local (figura de tu Excel): T2 valle cerrado = protegido; T3 plano = normal; T5 cima = expuesto. En el MDOC 2020 (Tabla 2.3) sólo los valles cerrados son protegidos: T1 y T4, al pie del montículo, se toman como normales salvo que queden en la zona de afectación de la Fig 2.7"},
    {"id": "topo_Ht", "et": "Ht – altura del promontorio", "tipo": "num", "u": "m", "def": 0.0, "si": ["topo_tipo", "expuesto"]},
    {"id": "topo_Lu", "et": "Lu – distancia de Ht/2 a la cresta", "tipo": "num", "u": "m", "def": 1.0, "si": ["topo_tipo", "expuesto"]},
    {"id": "topo_Xt", "et": "Xt – distancia estructura–cresta", "tipo": "num", "u": "m", "def": 0.0, "si": ["topo_tipo", "expuesto"]},
    {"id": "topo_sot", "et": "Terraplén en sotavento (L2 = 10 L1)", "tipo": "bool", "def": False, "si": ["topo_tipo", "expuesto"]},
    {"id": "topo_sep", "et": "Dentro de la zona de separación (ec. 2.8)", "tipo": "bool", "def": False, "si": ["topo_tipo", "expuesto"]},
    {"id": "rugosidad", "et": "Cambio de rugosidad viento arriba: categoría:longitud (m) desde la estructura; el último tramo sin longitud", "tipo": "texto", "def": "", "ph": "p. ej. 3:500, 4:2000, 2  (vacío = terreno homogéneo)", "ref": "Comentarios 2.3.1, ec. 2.15"},
    {"id": "redondear_G", "et": "Redondear G a 2 decimales (como el manual)", "tipo": "bool", "def": True},
]

def crujias_columnas(sep_id, sep_def, sep_nombre, sep_x_def=None, Ly="largo", Lx="ancho"):
    """Grupo «Crujías y columnas»: siempre visible. Con sep_x_def = None no hay testeros (sólo crujías en Y)."""
    sep0 = "0 = 7.5 m" if not sep_def else ""
    campos = [
        {"grupo": "Crujías, columnas y largueros de muro: carga del viento de los muros en kgf/m", "destacado": True},
        {"id": "carga_muros", "et": "Carga del viento en los muros", "tipo": "sel", "def": "presion",
         "op": [["presion", "Presión en los muros (kgf/m²)"],
                ["columnas", "Carga lineal en cada columna (kgf/m) = pz × ancho de crujía"],
                ["largueros", "Carga lineal en cada larguero de muro (kgf/m) = pz × separación de largueros"],
                ["columnas_largueros", "Columnas y largueros de muro (kgf/m), las dos tablas"]],
         "ref": "al capturar crujías o largueros se cambia solo"},
        {"id": "crujias_y", "et": "Número de crujías en Y (a lo largo de los muros largos)", "tipo": "int", "def": 0,
         "ref": "columnas por muro = crujías + 1"},
        {"id": "anchos_crujias_y", "et": "Ancho de cada crujía en Y (cámbialos si no son todas iguales)", "tipo": "crujias_ed",
         "def": [], "n": "crujias_y", "L": Ly, "borra": "ejes_col_largo", "eje": "Y"},
        {"id": sep_id, "et": f"Ancho de cada crujía en Y ({sep_nombre}; sólo si no capturas el número)", "tipo": "num", "u": "m",
         "def": sep_def, "ref": sep0},
        {"id": "ejes_col_largo", "et": "Crujías desiguales en Y: posiciones de TODOS los ejes, separadas por coma (opcional)",
         "tipo": "lista", "def": [], "u": "m", "ph": "p. ej. 0, 8, 16, 24, 32, 40"},
    ]
    if sep_x_def is not None:
        campos += [
            {"id": "crujias_x", "et": "Número de crujías en X (en los testeros)", "tipo": "int", "def": 0,
             "ref": "columnas por testero = crujías + 1"},
            {"id": "anchos_crujias_x", "et": "Ancho de cada crujía en X (cámbialos si no son todas iguales)", "tipo": "crujias_ed",
             "def": [], "n": "crujias_x", "L": Lx, "borra": "ejes_col_testero", "eje": "X"},
            {"id": "sep_col_testero", "et": "Ancho de cada crujía en X (sólo si no capturas el número)", "tipo": "num", "u": "m",
             "def": sep_x_def, "ref": "0 = 6 m" if not sep_x_def else ""},
            {"id": "ejes_col_testero", "et": "Crujías desiguales en X: posiciones de TODOS los ejes del testero (opcional)",
             "tipo": "lista", "def": [], "u": "m", "ph": "p. ej. 0, 6, 14, 20"},
        ]
    campos += [
        {"id": "n_largueros_muro", "et": "Número de largueros en cada muro (entre el piso y el alero)", "tipo": "int", "def": 0,
         "ref": "separación = altura de muro / (largueros + 1); 0 = usar la separación"},
        {"id": "sep_largueros_muro", "et": "Separación vertical entre largueros de muro (sólo si no capturas el número)",
         "tipo": "num", "u": "m", "def": 1.5, "ref": "largueros a z = s, 2s, 3s… hasta el alero (y en el testero hasta la cubierta)"},
        {"tipo": "resumen_columnas"},
        {"id": "col_d", "et": "Peralte de las columnas (0 = automático, para la vista 3D)", "tipo": "num", "u": "m", "def": 0.0, "si": ["carga_muros", "columnas"]},
        {"id": "col_bf", "et": "Ancho de patín de las columnas (0 = automático)", "tipo": "num", "u": "m", "def": 0.0, "si": ["carga_muros", "columnas"]},
    ]
    if sep_x_def is None:
        campos = [c for c in campos if c.get("id") not in ("col_d", "col_bf")]
    return campos


CPI_EDIFICIO = {"id": "cpi", "et": "Presión interior", "tipo": "cpi",
                "casos": [[k, f"{k}) {v[0]}"] for k, v in tablas.TABLA_3_8A.items()], "def": {"modo": "permeables", "caso": "4"}}

CASOS = {
    "edificio": {
        "figuras": [["figuras/fig3_2_edificio.jpg", "Fig 3.2 Definición de parámetros de construcciones con planta cerrada"]],
        "nombre": "Construcción cerrada", "desc": "Planta rectangular con techo plano, a un agua, a dos aguas o a cuatro aguas (inciso 3.5.1)",
        "icono": "casa",
        "campos": [
            {"id": "techo", "et": "Tipo de techo", "tipo": "sel", "op": [["plano", "Plano"], ["un_agua", "Un agua"], ["dos_aguas", "Dos aguas"], ["cuatro_aguas", "Cuatro aguas"]], "def": "dos_aguas"},
            {"id": "ancho", "et": "Claro (perpendicular a la cumbrera, eje x)", "tipo": "num", "u": "m", "def": 20.0},
            {"id": "largo", "et": "Largo (paralelo a la cumbrera, eje y)", "tipo": "num", "u": "m", "def": 40.0},
            {"id": "h_alero", "et": "Altura de muros (alero)", "tipo": "num", "u": "m", "def": 6.0},
            {"id": "h_cumbrera", "et": "Altura de cumbrera", "tipo": "num", "u": "m", "def": 8.0},
            {"id": "lado_alto", "et": "Lado alto (techo a un agua)", "tipo": "sel", "op": [["x1", "x = claro"], ["x0", "x = 0"]], "def": "x1", "si": ["techo", "un_agua"]},
            {"id": "hp", "et": "Altura del parapeto", "tipo": "num", "u": "m", "def": 0.0, "ref": "Tabla 3.7"},
            {"id": "direcciones", "et": "Direcciones de análisis", "tipo": "dirs", "def": [0, 90, 180, 270]},
            {"id": "muros_viento", "et": "Muros que reciben viento (desmarca los que tienen vecino pegado)", "tipo": "chips",
             "def": ["x0", "x1", "y0", "y1"], "op": [["x0", "Muro x = 0"], ["x1", "Muro x = claro"],
                                                    ["y0", "Testero y = 0"], ["y1", "Testero y = largo"]],
             "ref": "muro con vecino: Cpe = 0, sólo actúa Cpi"},
            CPI_EDIFICIO,
            {"grupo": "Áreas tributarias"},
            {"id": "A_ppal_muro", "et": "Estructura principal – muros laterales", "tipo": "num", "u": "m²", "def": 0.0, "ref": "KA, Tabla 3.5"},
            {"id": "A_ppal_techo", "et": "Estructura principal – cubierta", "tipo": "num", "u": "m²", "def": 0.0},
            {"id": "A_sec_muro", "et": "Largueros / montantes de muro", "tipo": "num", "u": "m²", "def": 0.0},
            {"id": "A_sec_techo", "et": "Largueros / viguetas de cubierta", "tipo": "num", "u": "m²", "def": 0.0},
            {"id": "A_recub", "et": "Recubrimientos y anclajes", "tipo": "num", "u": "m²", "def": 1.0},
            {"grupo": "Carga de viento en la cubierta"},
            {"id": "carga_cubierta", "et": "Presentar la carga de la cubierta como", "tipo": "sel", "def": "presion",
             "op": [["presion", "Presión en la cubierta (kgf/m²)"], ["largueros", "Carga lineal directa en los largueros (kgf/m)"]],
             "ref": "w = pz × separación de largueros"},
            {"id": "sep_largueros", "et": "Separación de largueros de cubierta (sobre la pendiente)", "tipo": "num", "u": "m", "def": 1.5,
             "ref": "también se usa al pedir columnas o largueros de muro en kgf/m"},
            {"id": "vigas_perimetrales", "et": "Vigas del perímetro de la cubierta", "tipo": "sel", "def": "marco",
             "op": [["marco", "Sólo vigas de marco; los largueros llegan hasta el alero"],
                    ["principales", "Vigas principales en el perímetro y largueros apoyados encima"]],
             "ref": "la viga perimetral recibe la carga a través de los largueros"},
                    ] + crujias_columnas("sep_marcos", 0.0, "separación de marcos", 0.0) + [
        ]},
    "arco": {
        "figuras": [["figuras/fig3_11_arco.jpg", "Fig 3.11 Construcciones con cubierta de arco circular"]],
        "nombre": "Cubierta de arco circular", "desc": "Nave con cubierta cilíndrica o domo (inciso 3.5.4, Tabla 3.11)", "icono": "arco",
        "campos": [
            {"id": "d", "et": "Claro del arco d", "tipo": "num", "u": "m", "def": 16.0},
            {"id": "b", "et": "Longitud de la nave b", "tipo": "num", "u": "m", "def": 24.0},
            {"id": "h", "et": "Altura de muros hasta el arranque h", "tipo": "num", "u": "m", "def": 0.0},
            {"id": "rc", "et": "Flecha del arco rc", "tipo": "num", "u": "m", "def": 8.0},
            {"id": "linternilla", "et": "Linternilla o extractor en la cumbrera (nota 7)", "tipo": "bool", "def": False},
            {"id": "direcciones", "et": "Direcciones de análisis", "tipo": "dirs", "def": [0, 90, 180, 270]},
            {"id": "muros_viento", "et": "Muros que reciben viento (desmarca los que tienen vecino pegado)", "tipo": "chips",
             "def": ["x0", "x1", "y0", "y1"], "op": [["x0", "Muro x = 0"], ["x1", "Muro x = d"],
                                                    ["y0", "Testero y = 0"], ["y1", "Testero y = b"]],
             "ref": "muro con vecino: Cpe = 0, sólo actúa Cpi"},
            {"id": "cpi", "et": "Presión interior", "tipo": "cpi", "casos": CPI_EDIFICIO["casos"], "sin_abertura": True,
             "def": {"modo": "permeables", "caso": "4"}},
            {"grupo": "Áreas tributarias"},
            {"id": "A_ppal_muro", "et": "Estructura principal – muros laterales", "tipo": "num", "u": "m²", "def": 0.0},
            {"id": "A_ppal_techo", "et": "Estructura principal – cubierta", "tipo": "num", "u": "m²", "def": 0.0},
            {"id": "A_recub", "et": "Recubrimientos y anclajes", "tipo": "num", "u": "m²", "def": 1.0},
            {"grupo": "Carga de viento en la cubierta"},
            {"id": "carga_cubierta", "et": "Presentar la carga de la cubierta como", "tipo": "sel", "def": "presion",
             "op": [["presion", "Presión en la cubierta (kgf/m²)"], ["largueros", "Carga lineal directa en los largueros (kgf/m)"]],
             "ref": "w = pz × separación de largueros"},
            {"id": "sep_largueros", "et": "Separación de largueros de cubierta (sobre el arco)", "tipo": "num", "u": "m", "def": 1.5,
             "ref": "también se usa al pedir columnas o largueros de muro en kgf/m"},
            {"id": "A_larguero", "et": "Área tributaria de un larguero (KA; 0 = separación × separación de arcos)", "tipo": "num", "u": "m²", "def": 0.0},
            {"id": "vigas_perimetrales", "et": "Vigas del perímetro de la cubierta", "tipo": "sel", "def": "marco",
             "op": [["marco", "Sólo vigas de marco; los largueros llegan hasta el alero"],
                    ["principales", "Vigas principales en el perímetro y largueros apoyados encima"]],
             "ref": "la viga perimetral recibe la carga a través de los largueros"},
        ] + crujias_columnas("sep_arcos", 6.0, "separación de arcos", 4.0, "b", "d") + [
        ]},
    "claros_multiples": {
        "figuras": [["figuras/fig3_9_claros.jpg", "Fig 3.9 Techos a dos aguas con claros múltiples"]],
        "nombre": "Claros múltiples a dos aguas", "desc": "Naves de varios claros con techos a dos aguas (Tabla 3.9)", "icono": "multiple",
        "campos": [
            {"id": "n_claros", "et": "Número de claros", "tipo": "int", "def": 3},
            {"id": "claro", "et": "Claro de cada nave d", "tipo": "num", "u": "m", "def": 15.0},
            {"id": "largo", "et": "Longitud b", "tipo": "num", "u": "m", "def": 40.0},
            {"id": "h_alero", "et": "Altura de alero", "tipo": "num", "u": "m", "def": 6.0},
            {"id": "h_cumbrera", "et": "Altura de cumbrera", "tipo": "num", "u": "m", "def": 8.0},
            {"id": "cpi", "et": "Valores de Cpi", "tipo": "lista", "def": [-0.2, 0.0], "ref": "Tabla 3.8"},
            {"id": "A_techo", "et": "Área tributaria de cubierta (KA)", "tipo": "num", "u": "m²", "def": 0.0},
        ] + crujias_columnas("sep_columnas", 0.0, "separación de marcos") + [
        ]},
    "sierra": {
        "figuras": [["figuras/fig3_10_sierra.jpg", "Fig 3.10 Construcciones con techos dentados en forma de sierra"]],
        "nombre": "Techos dentados en sierra", "desc": "Naves con techos tipo diente de sierra (Tabla 3.10)", "icono": "sierra",
        "campos": [
            {"id": "n_claros", "et": "Número de claros", "tipo": "int", "def": 4},
            {"id": "claro", "et": "Claro de cada diente", "tipo": "num", "u": "m", "def": 10.0},
            {"id": "largo", "et": "Longitud", "tipo": "num", "u": "m", "def": 40.0},
            {"id": "h_alero", "et": "Altura baja", "tipo": "num", "u": "m", "def": 6.0},
            {"id": "h_cumbrera", "et": "Altura alta", "tipo": "num", "u": "m", "def": 9.0},
            {"id": "cpi", "et": "Valores de Cpi", "tipo": "lista", "def": [-0.2, 0.0]},
            {"id": "A_techo", "et": "Área tributaria de cubierta (KA)", "tipo": "num", "u": "m²", "def": 0.0},
        ] + crujias_columnas("sep_columnas", 0.0, "separación de marcos") + [
        ]},
    "techo_aislado": {
        "figuras": [["figuras/fig3_12_techos_aislados.jpg", "Fig 3.12 Techos aislados"]],
        "nombre": "Techo aislado", "desc": "Cubiertas sin muros: un agua, dos aguas o invertido (Tablas 3.12 a 3.15)", "icono": "aislado",
        "campos": [
            {"id": "tipo", "et": "Tipo de techo aislado", "tipo": "opciones", "def": "un_agua", "ref": "Fig 3.12, Tablas 3.12 a 3.14",
             "op": [["un_agua", "a) Un agua", "figuras/fig3_12a_un_agua.jpg", "Tabla 3.12"],
                    ["dos_aguas", "b) Dos aguas", "figuras/fig3_12b_dos_aguas.jpg", "Tabla 3.13"],
                    ["invertido", "c) Invertido", "figuras/fig3_12c_invertido.jpg", "Tabla 3.14"]]},
            {"id": "gamma", "et": "Inclinación γ", "tipo": "num", "u": "°", "def": 10.0},
            {"id": "h", "et": "Altura promedio h̄", "tipo": "num", "u": "m", "def": 5.0},
            {"id": "d", "et": "Dimensión en la dirección del viento d", "tipo": "num", "u": "m", "def": 10.0},
            {"id": "b", "et": "Dimensión perpendicular b", "tipo": "num", "u": "m", "def": 20.0},
            {"id": "estado", "et": "Espacio bajo el techo", "tipo": "sel", "op": [["libre", "Libre"], ["obstruido", "Obstruido (≥ 75 %)"]], "def": "libre"},
            {"id": "A_recub", "et": "Área de recubrimientos", "tipo": "num", "u": "m²", "def": 1.0},
            {"grupo": "Carga de viento en la cubierta"},
            {"id": "carga_cubierta", "et": "Presentar la carga de la cubierta como", "tipo": "sel", "def": "presion",
             "op": [["presion", "Presión en la cubierta (kgf/m²)"], ["largueros", "Carga lineal directa en los largueros (kgf/m)"]],
             "ref": "w = pz × separación de largueros"},
            {"id": "sep_largueros", "et": "Separación de largueros de cubierta (sobre la pendiente)", "tipo": "num", "u": "m", "def": 1.5,
             "ref": "también se usa al pedir columnas o largueros de muro en kgf/m"},
        ]},
    "voladizo": {
        "figuras": [["figuras/fig3_15_voladizo.jpg", "Fig 3.15 Techo o toldo en voladizo"]],
        "nombre": "Techo en voladizo", "desc": "Toldos y cubiertas en voladizo, −7° < γ < 7° (Tabla 3.17)", "icono": "voladizo",
        "campos": [
            {"id": "h", "et": "Altura h̄", "tipo": "num", "u": "m", "def": 4.0},
            {"id": "Lv", "et": "Longitud del voladizo Lv", "tipo": "num", "u": "m", "def": 3.0},
            {"id": "b", "et": "Ancho a lo largo del muro", "tipo": "num", "u": "m", "def": 12.0},
        ]},
    "letrero": {
        "figuras": [["figuras/fig3_16_letrero.jpg", "Fig 3.16 Letrero y muro aislado"], ["figuras/fig3_17_muros.jpg", "Fig 3.17(a) Muros: zonas para θ = 0°, 45° y 90°"]],
        "nombre": "Letrero o muro aislado", "desc": "Anuncios, bardas y muros aislados (Tablas 3.18)", "icono": "letrero",
        "campos": [
            {"id": "H", "et": "Altura total H (borde superior)", "tipo": "num", "u": "m", "def": 12.0},
            {"id": "h", "et": "Altura del letrero h", "tipo": "num", "u": "m", "def": 4.0},
            {"id": "b", "et": "Ancho b", "tipo": "num", "u": "m", "def": 10.0},
            {"id": "phi", "et": "Relación de solidez φ", "tipo": "num", "def": 1.0},
            {"grupo": "Divergencia torsional (opcional, Apéndice 4B.1.4)"},
            {"id": "k_theta", "et": "Rigidez a torsión kθ (0 = no revisar)", "tipo": "num", "u": "N·m²", "def": 0.0, "ref": "Ec. B.7"},
            {"id": "hd", "et": "Espesor de la placa hd", "tipo": "num", "u": "m", "def": 0.3, "ref": "Fig B.2"},
        ]},
    "silo": {
        "figuras": [["figuras/fig3_18_silo.jpg", "Fig 3.18(a) Silos y tanques cilíndricos"]],
        "nombre": "Silo o tanque", "desc": "Silos y tanques cilíndricos, 0.25 ≤ he/b ≤ 4 (inciso 3.5.9)", "icono": "silo",
        "campos": [
            {"id": "b", "et": "Diámetro b", "tipo": "num", "u": "m", "def": 10.0},
            {"id": "he", "et": "Altura del muro he", "tipo": "num", "u": "m", "def": 12.0},
            {"id": "h_techo", "et": "Altura del techo", "tipo": "num", "u": "m", "def": 1.0},
            {"id": "gamma", "et": "Inclinación del techo γ", "tipo": "num", "u": "°", "def": 10.0},
            {"id": "con_techo", "et": "Tiene techo", "tipo": "bool", "def": True},
            {"id": "elevacion", "et": "Altura libre bajo el tanque (elevado)", "tipo": "num", "u": "m", "def": 0.0},
        ]},
    "dinamico": {
        "figuras": [["figuras/fig3_2_torre.jpg", "Fig 3.2 Edificio prismático: b perpendicular y d paralela al viento"]],
        "nombre": "Edificio alto (dinámico)", "desc": "Estructuras Tipo 2: factor de respuesta de ráfaga y fuerzas por nivel (inciso 4)", "icono": "torre",
        "campos": [
            {"id": "H", "et": "Altura total H", "tipo": "num", "u": "m", "def": 60.0},
            {"id": "ancho_x", "et": "Dimensión de la planta en x", "tipo": "num", "u": "m", "def": 20.0},
            {"id": "ancho_y", "et": "Dimensión de la planta en y", "tipo": "num", "u": "m", "def": 30.0},
            {"id": "alturas_entrepiso", "et": "Alturas de entrepiso (ej. 4.5, 19x3)", "tipo": "lista", "def": [3.0] * 20, "u": "m"},
            {"id": "n1_x", "et": "Frecuencia fundamental, viento en x", "tipo": "num", "u": "Hz", "def": 0.5},
            {"id": "n1_y", "et": "Frecuencia fundamental, viento en y", "tipo": "num", "u": "Hz", "def": 0.5},
            {"id": "zeta", "et": "Amortiguamiento estructural ζ", "tipo": "zeta", "def": 0.016, "op": [[v, f"{k} ({v})"] for k, v in tablas.TABLA_4_3.items()], "ref": "Tabla 4.3"},
            {"id": "zeta_a", "et": "Amortiguamiento aerodinámico", "tipo": "num", "def": 0.0},
            {"id": "zeta_d", "et": "Amortiguamiento por dispositivos", "tipo": "num", "def": 0.0},
            {"id": "cpi", "et": "Valores de Cpi", "tipo": "lista", "def": [-0.2, 0.0]},
            {"id": "direcciones", "et": "Direcciones de análisis", "tipo": "dirs", "def": [0, 90, 180, 270]},
            {"grupo": "Vórtices, galopeo y aceleraciones (inciso 4.9, Apéndice 4B)"},
            {"id": "seccion", "et": "Sección transversal", "tipo": "sel", "op": [["rectangular", "Rectangular / cuadrada (St = 0.12)"], ["circular", "Circular, diámetro = dimensión en x (St = 0.20)"]], "def": "rectangular", "ref": "Inciso 4.9.1"},
            {"id": "densidad", "et": "Masa del edificio por unidad de volumen", "tipo": "num", "u": "kg/m³", "def": 160.0, "ref": "me, ec. 4.51"},
            {"id": "lambda_m", "et": "Exponente de la forma modal λm (Φ = (z/H)^λm)", "tipo": "zeta", "def": 1.0, "op": [[0.6, "Marcos de acero sin muros de carga"], [1.0, "Tubo, columnas esbeltas o contraventeos"], [1.5, "Muros de cortante centrales"]], "ref": "Ec. B.10b"},
            {"id": "VR_servicio", "et": "VR para servicio, T = 10 años (0 = de la ciudad)", "tipo": "num", "u": "km/h", "def": 0.0, "ref": "Inciso 4B.2.1"},
            {"id": "uso", "et": "Uso del edificio (límite de aceleración)", "tipo": "sel", "op": [["oficinas", "Oficinas"], ["residencial", "Residencial"]], "def": "oficinas", "ref": "Tabla B.4"},
        ]},
}


# El grupo «Crujías, columnas y largueros de muro» va arriba, justo después de la geometría (antes de «Direcciones de análisis»),
# para que se vea sin desplazarse hasta el final del formulario.
def _subir_crujias(campos):
    i0 = next(i for i, c in enumerate(campos) if str(c.get("grupo", "")).startswith("Crujías,"))
    i1 = next((i for i in range(i0 + 1, len(campos)) if campos[i].get("grupo")), len(campos))
    bloque, resto = campos[i0:i1], campos[:i0] + campos[i1:]
    for c in bloque:
        c.pop("si", None)          # siempre visibles
    k = next((i for i, c in enumerate(resto) if c.get("id") in ("direcciones", "cpi")), len(resto))
    return resto[:k] + bloque + [{"grupo": "Direcciones, muros con viento y presión interior"}] + resto[k:]


for _caso in ("edificio", "arco", "claros_multiples", "sierra"):
    CASOS[_caso]["campos"] = _subir_crujias(CASOS[_caso]["campos"])

# Estructura de la nave: sólo para la vista 3D, los detalles y los planos (no cambia las cargas de viento)
ESTRUCTURA_NAVE = [
    {"grupo": "Estructura de la nave (vista 3D, detalles y planos)", "destacado": True},
    {"id": "tipo_marco", "et": "Tipo de marco", "tipo": "opciones", "def": "laminado",
     "ref": "a un agua y techo plano se adaptan solos",
     "op": [["triangular", "Armadura triangular", "figuras/est_triangular.svg", "cuerda inferior horizontal"],
            ["paralelas", "Armadura de cuerdas paralelas", "figuras/est_paralelas.svg", "peralte constante"],
            ["laminado", "Marco rígido de perfil laminado", "figuras/est_laminado.svg", "columnas y vigas W"]]},
    {"id": "peralte_apoyo", "et": "Peralte de la armadura en el apoyo (entre ejes de cuerdas)", "tipo": "num", "u": "m",
     "def": 0.40},
    {"id": "diagonales", "et": "Diagonales de las armaduras", "tipo": "sel", "def": "estandar",
     "op": [["estandar", "Estándar (bajan hacia el apoyo)"], ["invertidas", "Invertidas"]]},
    {"id": "montantes_en_largueros", "et": "Montantes en cada larguero (nudos bajo los largueros)", "tipo": "bool", "def": True},
    {"id": "columna_central", "et": "Columna central", "tipo": "sel", "def": "auto",
     "op": [["auto", "Automática: sólo en naves anchas"], ["si", "Sí, en todos los marcos"], ["no", "No"]],
     "ref": "eGsteel3D: columna de en medio con zapata propia"},
    {"id": "claro_col_central", "et": "Claro a partir del cual se pone la columna central (automática)", "tipo": "num",
     "u": "m", "def": 30.0},
    {"id": "tensores", "et": "Líneas de tensores de largueros por crujía", "tipo": "sel", "def": 1,
     "op": [[0, "0"], [1, "1 (a la mitad)"], [2, "2 (a tercios)"]]},
    {"id": "tornapuntas", "et": "Tornapuntas de los largueros a la cuerda inferior", "tipo": "bool", "def": True},
    {"id": "zapatas", "et": "Dibujar dados y zapatas", "tipo": "bool", "def": True},
    {"id": "piso", "et": "Dibujar piso de concreto", "tipo": "bool", "def": False},
    {"id": "altura_block", "et": "Muro de block en la parte baja (altura; 0 = sólo lámina)", "tipo": "num", "u": "m",
     "def": 0.0},
    {"id": "aberturas", "et": "Aberturas en los muros (portones, ventanas, celosías, vanos, puertas)", "tipo": "tabla",
     "def": [], "ref": "se dibujan en el 3D y en los planos; para la Cpi usa «Abertura dominante» arriba",
     "cols": [{"id": "tipo", "et": "Tipo", "tipo": "sel", "def": "porton",
               "op": [["porton", "Portón de cortina"], ["ventana", "Ventana"], ["celosia", "Celosía"],
                      ["vano", "Vano libre"], ["puerta", "Puerta"]]},
              {"id": "muro", "et": "Muro", "tipo": "sel", "def": "y0",
               "op": [["x0", "x = 0"], ["x1", "x = claro"], ["y0", "Testero y = 0"], ["y1", "Testero y = largo"]]},
              {"id": "x", "et": "Centro (m)", "tipo": "num", "def": 5.0},
              {"id": "ancho", "et": "Ancho (m)", "tipo": "num", "def": 4.0},
              {"id": "alto", "et": "Alto (m)", "tipo": "num", "def": 4.0},
              {"id": "z0", "et": "Desde el piso (m)", "tipo": "num", "def": 0.0},
              {"id": "n", "et": "Cantidad", "tipo": "int", "def": 1},
              {"id": "sep", "et": "Separación (m)", "tipo": "num", "def": 0.0}]},
    {"id": "perfiles", "et": "Perfiles de cada elemento (CF, 2CF, U, W, L, OR, barra redonda)", "tipo": "perfiles",
     "def": {}, "ref": "la forma real se ve en el 3D, en los detalles y en el cuadro de perfiles de los planos"},
]
CASOS["edificio"]["campos"] = CASOS["edificio"]["campos"] + ESTRUCTURA_NAVE

# Cabaña tipo A: los faldones llegan hasta el piso y los testeros son triángulos (se inserta después de «edificio»)
_CABANA = {
    "figuras": [["figuras/fig3_2_edificio.jpg", "Fig 3.2 Definición de parámetros (techo a dos aguas, γ ≥ 45°: Cpe = 0.8 sen γ)"]],
    "nombre": "Cabaña tipo A", "icono": "cabana_a",
    "desc": "Techo a dos aguas hasta el piso, testeros triangulares y piso sobre pilotes (inciso 3.5.1, Tabla 3.4(a))",
    "campos": [
        {"grupo": "Geometría de la «A»", "destacado": True},
        {"id": "ancho", "et": "Base del triángulo (eje x)", "tipo": "num", "u": "m", "def": 6.0},
        {"id": "largo", "et": "Profundidad (paralela a la cumbrera, eje y)", "tipo": "num", "u": "m", "def": 8.0},
        {"id": "altura", "et": "Altura de la punta sobre el piso", "tipo": "num", "u": "m", "def": 8.0},
        {"id": "h_piso", "et": "Altura del piso sobre el terreno (pilotes)", "tipo": "num", "u": "m", "def": 0.6,
         "ref": "las alturas z se miden desde el terreno; 0 = desplantada en el suelo"},
        {"id": "crujias_y", "et": "Número de crujías en Y (entre marcos «A»)", "tipo": "int", "def": 4,
         "ref": "marcos = crujías + 1"},
        {"id": "anchos_crujias_y", "et": "Ancho de cada crujía (cámbialos si no son todas iguales)", "tipo": "crujias_ed",
         "def": [], "n": "crujias_y", "L": "largo", "eje": "Y"},
        {"id": "pilotes_x", "et": "Pilotes en cada eje (a lo ancho de la base)", "tipo": "int", "def": 3,
         "ref": "un eje de pilotes bajo cada marco"},
        {"id": "direcciones", "et": "Direcciones de análisis", "tipo": "dirs", "def": [0, 90, 180, 270]},
        {"id": "testeros_abiertos", "et": "Testeros (los triángulos): ¿cerrados o abiertos?", "tipo": "sel", "def": "ninguno",
         "op": [["ninguno", "Cerrados: cristal fijo que no se rompe (4 caras cerradas)"],
                ["ambos", "Los dos abiertos: sólo los 2 faldones son muros"],
                ["y0", "Abierto el testero y = 0 (frente), el otro cerrado"],
                ["y1", "Abierto el testero y = largo (fondo), el otro cerrado"]],
         "ref": "abierto = sin cristal, puertas abiertas o cristal que se puede romper; fija la Cpi (Tabla 3.8)"},
        CPI_EDIFICIO,
        {"grupo": "Áreas tributarias"},
        {"id": "A_ppal_techo", "et": "Estructura principal – faldones", "tipo": "num", "u": "m²", "def": 0.0, "ref": "KA, Tabla 3.5"},
        {"id": "A_ppal_muro", "et": "Estructura principal – testeros", "tipo": "num", "u": "m²", "def": 0.0},
        {"id": "A_sec_techo", "et": "Largueros de los faldones", "tipo": "num", "u": "m²", "def": 0.0},
        {"id": "A_sec_muro", "et": "Parteluces y montantes de los testeros", "tipo": "num", "u": "m²", "def": 0.0},
        {"id": "A_recub", "et": "Recubrimientos y anclajes (teja, lámina, cristal)", "tipo": "num", "u": "m²", "def": 1.0},
        {"grupo": "Carga de viento en los faldones"},
        {"id": "carga_cubierta", "et": "Presentar la carga de los faldones como", "tipo": "sel", "def": "presion",
         "op": [["presion", "Presión en los faldones (kgf/m²)"], ["largueros", "Carga lineal directa en los largueros (kgf/m)"]],
         "ref": "w = pz × separación de largueros"},
        {"id": "sep_largueros", "et": "Separación de largueros (sobre la pendiente)", "tipo": "num", "u": "m", "def": 1.0},
        {"grupo": "Vista 3D (no cambia las cargas)"},
        {"id": "terraza", "et": "Terraza al frente (testero y = 0), profundidad", "tipo": "num", "u": "m", "def": 2.0},
        {"id": "h_tapanco", "et": "Altura del tapanco (tirantes) sobre el piso", "tipo": "num", "u": "m", "def": 3.0,
         "ref": "0 = sin tirantes"},
        {"id": "largo_tapanco", "et": "Largo del tapanco desde el testero y = largo", "tipo": "num", "u": "m", "def": 4.0,
         "ref": "0 = sin tapanco"},
        {"id": "parteluces", "et": "Parteluces del cristal en cada testero", "tipo": "int", "def": 3},
    ]}
CASOS = dict(list(CASOS.items())[:1] + [("cabana_a", _CABANA)] + list(CASOS.items())[1:])

# Cálculo de canalones y bajantes (módulo extra)
CANALONES = [
    {"grupo": "Cubierta"},
    {"id": "techo", "et": "Tipo de cubierta", "tipo": "sel", "def": "dos_aguas",
     "op": [["dos_aguas", "Dos aguas (canalón en cada alero)"], ["un_agua", "Un agua (canalón en el alero bajo)"],
            ["plano", "Plana (canalón en dos lados)"]]},
    {"id": "n_claros", "et": "Naves a dos aguas contiguas (canalones de valle entre naves)", "tipo": "int", "def": 1},
    {"id": "ancho", "et": "Claro de cada nave", "tipo": "num", "u": "m", "def": 20.0},
    {"id": "largo", "et": "Longitud del canalón", "tipo": "num", "u": "m", "def": 40.0},
    {"id": "h_alero", "et": "Altura del canalón sobre el piso", "tipo": "num", "u": "m", "def": 6.0},
    {"grupo": "Lluvia"},
    {"id": "intensidad", "et": "Intensidad de lluvia de diseño", "tipo": "num", "u": "mm/h", "def": 150.0,
     "ref": "curvas i-d-T de CONAGUA, duración ≈ 5 min, T = 5 a 10 años"},
    {"id": "C", "et": "Coeficiente de escurrimiento", "tipo": "num", "def": 0.95, "ref": "lámina 0.90 – 0.95"},
    {"grupo": "Canalón"},
    {"id": "b", "et": "Ancho del canalón", "tipo": "num", "u": "m", "def": 0.20},
    {"id": "h", "et": "Altura del canalón", "tipo": "num", "u": "m", "def": 0.20},
    {"id": "bordo_libre", "et": "Bordo libre", "tipo": "num", "u": "m", "def": 0.03},
    {"id": "pendiente", "et": "Pendiente longitudinal (0.005 = 0.5 %)", "tipo": "num", "def": 0.005},
    {"id": "n_manning", "et": "Coeficiente n de Manning", "tipo": "num", "def": 0.012, "ref": "lámina galvanizada 0.011 – 0.013"},
    {"grupo": "Bajantes y materiales"},
    {"id": "diametro", "et": "Diámetro del bajante", "tipo": "sel", "def": 100,
     "op": [[75, "75 mm (3\")"], [100, "100 mm (4\")"], [150, "150 mm (6\")"], [200, "200 mm (8\")"]]},
    {"id": "sep_max", "et": "Separación máxima entre bajantes (0 = sólo por capacidad)", "tipo": "num", "u": "m", "def": 0.0,
     "ref": "p. ej. un bajante en cada marco"},
    {"id": "altura_adicional", "et": "Tubo adicional por bajante", "tipo": "num", "u": "m", "def": 0.5},
    {"id": "largo_lamina", "et": "Largo de cada tramo de lámina", "tipo": "num", "u": "m", "def": 3.05},
    {"id": "sep_soportes", "et": "Separación de soportes", "tipo": "num", "u": "m", "def": 1.0},
]
