#!/usr/bin/env python3
"""
Arma un vbaProject.bin (el proyecto de macros de un .xlsm) desde el codigo fuente, sin Excel.

Sigue [MS-OVBA] (proyecto VBA) y [MS-CFB] (archivo compuesto), como lo hacen otras librerias
que crean macros sin Office (EPPlus, por ejemplo):
  - cada modulo va con su codigo COMPRIMIDO (MS-OVBA 2.4.1) y sin el codigo ya compilado
    (MODULEOFFSET = 0);
  - el _VBA_PROJECT lleva la version 0xFFFF: Excel no tiene compilado que usar y vuelve a
    compilar el proyecto desde el codigo al abrirlo;
  - el PROJECT lleva sin contrasena y visible (CMG/DPB/GC cifrados como pide 2.4.3).

Se comprueba solo: se vuelve a leer el archivo compuesto, se descomprime cada modulo y debe
dar el mismo codigo (leer()).
"""
import math
import struct

ENDOFCHAIN = 0xFFFFFFFE
FREESECT = 0xFFFFFFFF
FATSECT = 0xFFFFFFFD
NOSTREAM = 0xFFFFFFFF


# ---------------------------------------------------------------- compresion MS-OVBA 2.4.1

def _bits(diferencia):
    b = max(math.ceil(math.log2(diferencia)) if diferencia > 1 else 0, 4)
    return b


def comprimir(datos: bytes) -> bytes:
    sal = bytearray(b'\x01')
    for ini in range(0, len(datos), 4096):
        trozo = datos[ini:ini + 4096]
        cuerpo = bytearray()
        i = 0
        while i < len(trozo):
            bandera_pos = len(cuerpo)
            cuerpo.append(0)
            bandera = 0
            for bit in range(8):
                if i >= len(trozo):
                    break
                dif = i  # posicion dentro del trozo
                mejor_len, mejor_off = 0, 0
                if dif > 0:
                    bc = _bits(dif)
                    maximo = (0xFFFF >> bc) + 3
                    lim = min(maximo, len(trozo) - i)
                    for j in range(i - 1, max(-1, i - (1 << bc) - 1), -1):
                        if i - j > (1 << bc):
                            break
                        n = 0
                        while n < lim and trozo[j + n] == trozo[i + n]:
                            n += 1
                        if n > mejor_len:
                            mejor_len, mejor_off = n, i - j
                            if n == lim:
                                break
                if mejor_len >= 3:
                    bc = _bits(dif)
                    token = ((mejor_off - 1) << (16 - bc)) | (mejor_len - 3)
                    cuerpo += struct.pack('<H', token)
                    bandera |= 1 << bit
                    i += mejor_len
                else:
                    cuerpo.append(trozo[i])
                    i += 1
            cuerpo[bandera_pos] = bandera
        if len(cuerpo) > 4096:
            # Sin comprimir: el trozo crudo de 4096 (solo puede pasar en trozos completos).
            crudo = trozo.ljust(4096, b'\x00')
            sal += struct.pack('<H', (4096 - 1) | (0b011 << 12))
            sal += crudo
        else:
            sal += struct.pack('<H', (len(cuerpo) + 2 - 3) | (0b011 << 12) | (1 << 15))
            sal += cuerpo
    return bytes(sal)


def descomprimir(datos: bytes) -> bytes:
    assert datos[0] == 1, 'firma del contenedor'
    sal = bytearray()
    p = 1
    while p < len(datos):
        cab = struct.unpack_from('<H', datos, p)[0]
        tam = (cab & 0x0FFF) + 3
        assert (cab >> 12) & 0b111 == 0b011, 'firma del trozo'
        comprimido = cab >> 15
        fin = p + tam
        p += 2
        ini_trozo = len(sal)
        if not comprimido:
            sal += datos[p:p + 4096]
            p += 4096
            continue
        while p < fin:
            bandera = datos[p]
            p += 1
            for bit in range(8):
                if p >= fin:
                    break
                if bandera & (1 << bit):
                    token = struct.unpack_from('<H', datos, p)[0]
                    p += 2
                    dif = len(sal) - ini_trozo
                    bc = _bits(dif)
                    largo = (token & (0xFFFF >> bc)) + 3
                    off = (token >> (16 - bc)) + 1
                    for _ in range(largo):
                        sal.append(sal[-off])
                else:
                    sal.append(datos[p])
                    p += 1
    return bytes(sal)


# ---------------------------------------------------------------- cifrado del PROJECT (2.4.3)

def cifrar(id_proyecto: str, datos: bytes, semilla=0x47) -> str:
    version = 2
    proj_key = sum(id_proyecto.encode('cp1252')) & 0xFF
    sal = [semilla, semilla ^ version, semilla ^ proj_key]
    no_cifrado1 = proj_key
    cifrado1 = semilla ^ proj_key
    cifrado2 = semilla ^ version
    ignorados = (semilla & 6) // 2
    for b in [0] * ignorados + list(struct.pack('<I', len(datos))) + list(datos):
        e = b ^ ((cifrado2 + no_cifrado1) & 0xFF)
        sal.append(e)
        cifrado2, cifrado1, no_cifrado1 = cifrado1, e, b
    return ''.join('%02X' % b for b in sal)


# ---------------------------------------------------------------- el proyecto

def _rec(ident, datos: bytes):
    return struct.pack('<HI', ident, len(datos)) + datos


def _dir(modulos, codigo_pagina=1252):
    def mb(s):
        return s.encode('cp1252')

    def uni(s):
        return s.encode('utf-16-le')

    d = bytearray()
    d += _rec(0x0001, struct.pack('<I', 1))            # SYSKIND: Win32 (vale tambien en Office de 64 bits)
    d += _rec(0x0002, struct.pack('<I', 0x0409))       # LCID
    d += _rec(0x0014, struct.pack('<I', 0x0409))       # LCIDINVOKE
    d += _rec(0x0003, struct.pack('<H', codigo_pagina))
    d += _rec(0x0004, mb('VBAProject'))
    d += _rec(0x0005, b'') + _rec(0x0040, b'')          # DOCSTRING
    d += _rec(0x0006, b'') + _rec(0x003D, b'')          # HELPFILEPATH
    d += _rec(0x0007, struct.pack('<I', 0))            # HELPCONTEXT
    d += _rec(0x0008, struct.pack('<I', 0))            # LIBFLAGS
    d += struct.pack('<HIIH', 0x0009, 4, 1, 0)         # VERSION (Reserved=4, Major, Minor)
    d += _rec(0x000C, b'') + _rec(0x003C, b'')          # CONSTANTS
    # Referencia: stdole (OLE Automation), como la trae todo proyecto de Excel.
    libid = mb('*\\G{00020430-0000-0000-C000-000000000046}#2.0#0#C:\\Windows\\System32\\stdole2.tlb#OLE Automation')
    d += _rec(0x0016, mb('stdole')) + _rec(0x003E, uni('stdole'))
    d += struct.pack('<HI', 0x000D, 4 + len(libid) + 4 + 2) + struct.pack('<I', len(libid)) + libid + struct.pack('<IH', 0, 0)
    d += _rec(0x000F, struct.pack('<H', len(modulos)))
    d += _rec(0x0013, struct.pack('<H', 0xFFFF))       # PROJECTCOOKIE
    for nombre, documento, _ in modulos:
        d += _rec(0x0019, mb(nombre)) + _rec(0x0047, uni(nombre))
        d += _rec(0x001A, mb(nombre)) + _rec(0x0032, uni(nombre))
        d += _rec(0x001C, b'') + _rec(0x0048, b'')
        d += _rec(0x0031, struct.pack('<I', 0))        # MODULEOFFSET: el codigo empieza al inicio
        d += _rec(0x001E, struct.pack('<I', 0))
        d += _rec(0x002C, struct.pack('<H', 0xFFFF))
        d += struct.pack('<HI', 0x0022 if documento else 0x0021, 0)
        d += struct.pack('<HI', 0x002B, 0)
    d += struct.pack('<HI', 0x0010, 0)
    return bytes(d)


ID_PROYECTO = '{5C1D6A3E-2B7F-4E0A-9C84-7A3F1E2D6B90}'


def _project(modulos):
    lineas = ['ID="%s"' % ID_PROYECTO]
    for nombre, documento, _ in modulos:
        lineas.append(('Document=%s/&H00000000' % nombre) if documento else ('Module=%s' % nombre))
    lineas += ['Name="VBAProject"', 'HelpContextID="0"', 'VersionCompatible32="393222000"',
               'CMG="%s"' % cifrar(ID_PROYECTO, struct.pack('<I', 0), 0x35),
               'DPB="%s"' % cifrar(ID_PROYECTO, b'\x00', 0x91),
               'GC="%s"' % cifrar(ID_PROYECTO, b'\xFF', 0xC7),
               '', '[Host Extender Info]',
               '&H00000001={3832D640-CF90-11CF-8E43-00A0C911005A};VBE;&H00000000', '', '[Workspace]']
    for nombre, _, _ in modulos:
        lineas.append('%s=0, 0, 0, 0, C' % nombre)
    return ('\r\n'.join(lineas) + '\r\n').encode('cp1252')


def _projectwm(modulos):
    d = bytearray()
    for nombre, _, _ in modulos:
        d += nombre.encode('cp1252') + b'\x00' + nombre.encode('utf-16-le') + b'\x00\x00'
    return bytes(d + b'\x00\x00')


def armar(modulos):
    """
    modulos: lista de (nombre, es_documento, codigo). El codigo con sus «Attribute VB_...»;
    renglones con CRLF. Devuelve los bytes del vbaProject.bin.
    """
    arbol = {
        'PROJECT': _project(modulos),
        'PROJECTwm': _projectwm(modulos),
        'VBA': {
            'dir': comprimir(_dir(modulos)),
            '_VBA_PROJECT': bytes([0xCC, 0x61, 0xFF, 0xFF, 0x00, 0x00, 0x00]),
            **{n: comprimir(c.replace('\r\n', '\n').replace('\n', '\r\n').encode('cp1252')) for n, _, c in modulos},
        },
    }
    return _cfb(arbol)


# ---------------------------------------------------------------- archivo compuesto (MS-CFB v3)

def _clave(nombre):
    return (len(nombre), nombre.upper())


def _cfb(arbol):
    entradas = []  # dicts: nombre, tipo(1 storage, 2 stream, 5 root), datos, hijos(list idx)

    def agregar(nombre, cosa, tipo=None):
        idx = len(entradas)
        e = {'nombre': nombre, 'tipo': tipo or (1 if isinstance(cosa, dict) else 2), 'datos': b'',
             'hijos': [], 'izq': NOSTREAM, 'der': NOSTREAM, 'hijo': NOSTREAM, 'color': 1, 'inicio': ENDOFCHAIN, 'tam': 0}
        entradas.append(e)
        if isinstance(cosa, dict):
            for n in sorted(cosa, key=_clave):
                e['hijos'].append(agregar(n, cosa[n]))
        else:
            e['datos'] = cosa
        return idx

    agregar('Root Entry', arbol, 5)

    # Hermanos como arbol rojo-negro valido: balanceado por la mediana; negro hasta la altura
    # completa y rojo el ultimo nivel (que queda incompleto).
    for e in entradas:
        hijos = e['hijos']
        if not hijos:
            continue
        altura_negra = int(math.floor(math.log2(len(hijos) + 1)))

        def construir(lo, hi, prof):
            if lo > hi:
                return NOSTREAM
            m = (lo + hi) // 2
            i = hijos[m]
            entradas[i]['color'] = 1 if prof <= altura_negra else 0
            entradas[i]['izq'] = construir(lo, m - 1, prof + 1)
            entradas[i]['der'] = construir(m + 1, hi, prof + 1)
            return i

        e['hijo'] = construir(0, len(hijos) - 1, 1)

    # Todo lo de menos de 4096 bytes va en el mini flujo (sectores de 64).
    mini = bytearray()
    minifat = []
    grandes = []
    for i, e in enumerate(entradas):
        if e['tipo'] != 2:
            continue
        e['tam'] = len(e['datos'])
        if e['tam'] == 0:
            e['inicio'] = ENDOFCHAIN
        elif e['tam'] < 4096:
            n = (e['tam'] + 63) // 64
            ini = len(minifat)
            e['inicio'] = ini
            minifat += [ini + k + 1 for k in range(n - 1)] + [ENDOFCHAIN]
            mini += e['datos'].ljust(n * 64, b'\x00')
        else:
            grandes.append(i)

    def sectores(n_bytes):
        return (n_bytes + 511) // 512

    n_dir = sectores(len(entradas) * 128) or 1
    n_minifat = sectores(len(minifat) * 4)
    n_mini = sectores(len(mini))
    n_grandes = sum(sectores(entradas[i]['tam']) for i in grandes)
    n_fat = 1
    while True:
        total = n_fat + n_dir + n_minifat + n_mini + n_grandes
        if n_fat * 128 >= total:
            break
        n_fat += 1
    assert n_fat <= 109

    fat = [FREESECT] * (n_fat * 128)
    s = 0
    for k in range(n_fat):
        fat[s] = FATSECT
        s += 1

    def cadena(n):
        nonlocal s
        ini = s
        for k in range(n):
            fat[s] = s + 1 if k < n - 1 else ENDOFCHAIN
            s += 1
        return ini if n else ENDOFCHAIN

    ini_dir = cadena(n_dir)
    ini_minifat = cadena(n_minifat)
    ini_mini = cadena(n_mini)
    for i in grandes:
        entradas[i]['inicio'] = cadena(sectores(entradas[i]['tam']))

    raiz = entradas[0]
    raiz['inicio'] = ini_mini if n_mini else ENDOFCHAIN
    raiz['tam'] = len(mini)

    def entrada_bytes(e):
        nombre = e['nombre'].encode('utf-16-le') + b'\x00\x00'
        b = nombre.ljust(64, b'\x00')
        b += struct.pack('<HBB', len(nombre), e['tipo'], e['color'])
        b += struct.pack('<III', e['izq'], e['der'], e['hijo'])
        b += b'\x00' * 16 + struct.pack('<I', 0) + b'\x00' * 16
        b += struct.pack('<IQ', e['inicio'], e['tam'])
        assert len(b) == 128
        return b

    dir_bytes = b''.join(entrada_bytes(e) for e in entradas)
    vacia = (b'\x00' * 64 + struct.pack('<HBB', 0, 0, 0) + struct.pack('<III', NOSTREAM, NOSTREAM, NOSTREAM)
             + b'\x00' * 36 + struct.pack('<IQ', 0, 0))
    while len(dir_bytes) < n_dir * 512:
        dir_bytes += vacia

    cab = bytearray()
    cab += bytes.fromhex('D0CF11E0A1B11AE1') + b'\x00' * 16
    cab += struct.pack('<HHHHH', 0x003E, 0x0003, 0xFFFE, 0x0009, 0x0006) + b'\x00' * 6
    cab += struct.pack('<IIIIIIIII', 0, n_fat, ini_dir, 0, 4096,
                       ini_minifat if n_minifat else ENDOFCHAIN, n_minifat, ENDOFCHAIN, 0)
    difat = list(range(n_fat)) + [FREESECT] * (109 - n_fat)
    cab += struct.pack('<109I', *difat)
    assert len(cab) == 512

    cuerpo = bytearray()
    cuerpo += struct.pack('<%dI' % len(fat), *fat)
    cuerpo += dir_bytes
    cuerpo += struct.pack('<%dI' % len(minifat), *minifat).ljust(n_minifat * 512, b'\xff') if n_minifat else b''
    cuerpo += bytes(mini).ljust(n_mini * 512, b'\x00')
    for i in grandes:
        cuerpo += entradas[i]['datos'].ljust(sectores(entradas[i]['tam']) * 512, b'\x00')
    return bytes(cab + cuerpo)


# ---------------------------------------------------------------- lectura (para comprobar)

def leer(datos: bytes):
    """Lee el archivo compuesto y devuelve {ruta: bytes} de sus flujos (ruta «VBA/dir»)."""
    assert datos[:8] == bytes.fromhex('D0CF11E0A1B11AE1')
    n_fat, ini_dir = struct.unpack_from('<II', datos, 0x2C)
    ini_minifat, n_minifat = struct.unpack_from('<II', datos, 0x3C)
    difat = struct.unpack_from('<109I', datos, 0x4C)[:n_fat]

    def sector(n):
        return datos[512 + n * 512: 512 + (n + 1) * 512]

    fat = []
    for s in difat:
        fat += struct.unpack('<128I', sector(s))

    def cadena(ini):
        out = bytearray()
        s = ini
        vistos = 0
        while s != ENDOFCHAIN:
            out += sector(s)
            s = fat[s]
            vistos += 1
            assert vistos < 10000
        return bytes(out)

    dir_b = cadena(ini_dir)
    ent = []
    for k in range(len(dir_b) // 128):
        b = dir_b[k * 128:(k + 1) * 128]
        ln, tipo, color = struct.unpack_from('<HBB', b, 64)
        izq, der, hijo = struct.unpack_from('<III', b, 68)
        ini, tam = struct.unpack_from('<IQ', b, 116)
        ent.append(dict(nombre=b[:max(ln - 2, 0)].decode('utf-16-le'), tipo=tipo, color=color, izq=izq, der=der, hijo=hijo, ini=ini, tam=tam))
    minifat = list(struct.unpack('<%dI' % (n_minifat * 128), cadena(ini_minifat))) if n_minifat else []
    mini = cadena(ent[0]['ini']) if ent[0]['ini'] != ENDOFCHAIN else b''

    def flujo(e):
        if e['tam'] < 4096:
            out = bytearray()
            s = e['ini']
            while s != ENDOFCHAIN and e['tam'] > 0:
                out += mini[s * 64:(s + 1) * 64]
                s = minifat[s]
            return bytes(out[:e['tam']])
        return cadena(e['ini'])[:e['tam']]

    res = {}

    def recorrer(i, ruta, padre_clave=None):
        if i == NOSTREAM:
            return
        e = ent[i]
        recorrer(e['izq'], ruta)
        if padre_clave is None:
            pass
        r = ruta + e['nombre']
        if e['tipo'] == 2:
            res[r] = flujo(e)
        else:
            recorrer(e['hijo'], r + '/')
        recorrer(e['der'], ruta)

    recorrer(ent[0]['hijo'], '')
    return res


# ---------------------------------------------------------------- proyecto existente

def _registros(d: bytes):
    """Los registros del flujo «dir» (id, bytes completos del registro)."""
    p = 0
    while p < len(d):
        ident, tam = struct.unpack_from('<HI', d, p)
        if ident == 0x0009:          # PROJECTVERSION: Reserved(4) + Major(4) + Minor(2)
            tam = 6
        yield ident, d[p:p + 6 + tam]
        p += 6 + tam


def modulos_de(datos: bytes):
    """[(nombre, es_documento, codigo)] de un vbaProject.bin, en el orden del proyecto."""
    flujos = leer(datos)
    d = descomprimir(flujos['VBA/dir'])
    res, nombre, offset, doc = [], None, 0, False
    for ident, reg in _registros(d):
        cuerpo = reg[6:]
        if ident == 0x0019:
            nombre, offset, doc = cuerpo.decode('cp1252'), 0, False
        elif ident == 0x001A:
            corriente = cuerpo.decode('cp1252')
        elif ident == 0x0031:
            offset = struct.unpack('<I', cuerpo)[0]
        elif ident == 0x0022:
            doc = True
        elif ident == 0x002B and nombre is not None:
            res.append((nombre, doc, descomprimir(flujos['VBA/' + corriente][offset:]).decode('cp1252')))
            nombre = None
    return res


def rehacer(datos: bytes, codigo_nuevo: dict, agregar=()):
    """
    Vuelve a armar un vbaProject.bin existente SIN su codigo compilado (Excel lo compila al
    abrir), con el codigo de cada modulo cambiado por «codigo_nuevo[nombre]» si viene ahi, y con
    los modulos estandar de «agregar» [(nombre, codigo)] al final. Se conservan tal cual las
    referencias (stdole, Office, ETABS...), el PROJECT (con su contrasena, si la tiene) y los
    nombres. Asi lo hacen las librerias que agregan macros sin Office.
    """
    flujos = leer(datos)
    d = descomprimir(flujos['VBA/dir'])
    actuales = modulos_de(datos)
    nombres = [m[0] for m in actuales]
    for n in codigo_nuevo:
        assert n in nombres, n

    def uni(s):
        return s.encode('utf-16-le')

    nuevo_dir = bytearray()
    for ident, reg in _registros(d):
        if ident == 0x000F:
            reg = _rec(0x000F, struct.pack('<H', len(actuales) + len(agregar)))
        elif ident == 0x0031:
            reg = _rec(0x0031, struct.pack('<I', 0))
        elif ident == 0x0010:
            for n, _ in agregar:
                b = n.encode('cp1252')
                nuevo_dir += _rec(0x0019, b) + _rec(0x0047, uni(n)) + _rec(0x001A, b) + _rec(0x0032, uni(n))
                nuevo_dir += _rec(0x001C, b'') + _rec(0x0048, b'') + _rec(0x0031, struct.pack('<I', 0))
                nuevo_dir += _rec(0x001E, struct.pack('<I', 0)) + _rec(0x002C, struct.pack('<H', 0xFFFF))
                nuevo_dir += struct.pack('<HI', 0x0021, 0) + struct.pack('<HI', 0x002B, 0)
        nuevo_dir += reg

    def crlf(c):
        return c.replace('\r\n', '\n').replace('\n', '\r\n').encode('cp1252')

    vba = {'dir': comprimir(bytes(nuevo_dir)), '_VBA_PROJECT': bytes([0xCC, 0x61, 0xFF, 0xFF, 0x00, 0x00, 0x00])}
    # El nombre de la corriente de cada modulo sale del dir (casi siempre = el modulo).
    corriente, nombre = {}, None
    for ident, reg in _registros(d):
        if ident == 0x0019:
            nombre = reg[6:].decode('cp1252')
        elif ident == 0x001A:
            corriente[nombre] = reg[6:].decode('cp1252')
    for n, _, c in actuales:
        vba[corriente[n]] = comprimir(crlf(codigo_nuevo.get(n, c)))
    for n, c in agregar:
        vba[n] = comprimir(crlf(c))

    project = flujos['PROJECT'].decode('cp1252')
    if agregar:
        lineas = project.split('\r\n')
        ultimo = max(i for i, l in enumerate(lineas) if l.startswith(('Module=', 'Document=', 'Class=', 'BaseClass=')))
        for k, (n, _) in enumerate(agregar):
            lineas.insert(ultimo + 1 + k, 'Module=' + n)
        if '[Workspace]' in lineas:
            for n, _ in agregar:
                lineas.insert(lineas.index('[Workspace]') + 1, '%s=0, 0, 0, 0, C' % n)
        project = '\r\n'.join(lineas)
    wm = flujos.get('PROJECTwm', b'\x00\x00')[:-2]
    for n, _ in agregar:
        wm += n.encode('cp1252') + b'\x00' + n.encode('utf-16-le') + b'\x00\x00'

    arbol = {'PROJECT': project.encode('cp1252'), 'PROJECTwm': wm + b'\x00\x00', 'VBA': vba}
    # Lo demas de la raiz (p. ej. PROJECTlk) se queda; lo compilado de VBA (__SRP_*) no.
    for k, v in flujos.items():
        if '/' not in k and k not in arbol:
            arbol[k] = v
    return _cfb(arbol)
