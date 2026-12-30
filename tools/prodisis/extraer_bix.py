"""Saca las mallas de PRODISIS 4 (file001.bix ... file008.bix) de su instalador, para CadLink (Calculo/Prodisis.cs).

    python3 extraer_bix.py PRODISIS4.zip|ProdisisSETUP.msi CARPETA

El instalador es el de https://github.com/Lance-885/MEMORIAS-DE-CALCULO/releases/tag/PRODISIS (PRODISIS4.zip con
ProdisisSETUP.msi). Como dice METODO_PRODISIS.md (replica_prodisis.zip, del mismo repositorio): el MSI es un archivo
OLE con un cabinet MSZIP adentro; los nombres reales de los archivos salen de la tabla File del MSI. Los .bix se
escriben como los instala PRODISIS, cifrados: CadLink los descifra al abrirlos (DES en CBC con PKCS7, clave e IV =
«Password»; Prodisis.Descifrar). Asi no hace falta ningun modulo de Python fuera de la biblioteca estandar.

Despues: la variable de entorno CADLINK_PRODISIS = CARPETA, o la carpeta «Prodisis» junto a CadLink.exe, o
%LOCALAPPDATA%\\CadLink\\Prodisis (Prodisis.BuscarCarpeta).

Adaptado de herramientas/ole.py, cab.py y msi.py de replica_prodisis (el usuario); ole.py va tal cual.
"""
import io, os, struct, sys, zipfile, zlib
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from ole import OLE

def _cabinet(d):
    """Los archivos de un cabinet MSZIP: {nombre: bytes}."""
    _, _, coff = struct.unpack('<III', d[8:20]); nfold, nfiles, flags = struct.unpack('<HHH', d[26:32])
    off = 36; cbfr = cbdr = 0
    if flags & 4:
        cbh, cbfr, cbdr = struct.unpack('<HBB', d[36:40]); off = 40 + cbh
    folders = []
    for _ in range(nfold):
        st, nd, ct = struct.unpack('<IHH', d[off:off + 8]); off += 8 + cbfr; folders.append((st, nd, ct))
    datos = []
    for st, nd, ct in folders:
        if ct & 0xF != 1:
            raise ValueError('el cabinet no es MSZIP')
        p = st; buf = bytearray(); dic = b''
        for _ in range(nd):
            _, cb, _ = struct.unpack('<IHH', d[p:p + 8]); blk = d[p + 8 + cbdr:p + 8 + cbdr + cb]; p += 8 + cbdr + cb
            z = zlib.decompressobj(-15, zdict=dic) if dic else zlib.decompressobj(-15)
            buf += z.decompress(blk[2:]) + z.flush(); dic = bytes(buf[-32768:])
        datos.append(bytes(buf))
    p = coff; res = {}
    for _ in range(nfiles):
        cb, uoff, ifold, _, _, _ = struct.unpack('<IIHHHH', d[p:p + 16]); e = d.index(b'\0', p + 16)
        res[d[p + 16:e].decode('latin1')] = datos[ifold][uoff:uoff + cb]; p = e + 1
    return res

def _nombre(n):
    def mb(x): return '0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz._'[x]
    out = ''
    for ch in n:
        c = ord(ch)
        if 0x3800 <= c < 0x4800: c -= 0x3800; out += mb(c & 0x3f) + mb(c >> 6)
        elif 0x4800 <= c < 0x4840: out += mb(c - 0x4800)
        else: out += ch
    return out

def _tabla_file(o):
    """{clave del cabinet: nombre real} de la tabla File del MSI."""
    s = {_nombre(e[0]): e for e in o.ents if e[1] == 2}
    pool = o.stream(s[[k for k in s if k.endswith('_StringPool')][0]])
    data = o.stream(s[[k for k in s if k.endswith('_StringData')][0]])
    _, flags = struct.unpack('<HH', pool[:4]); w = 3 if flags & 0x8000 else 2
    strs = ['']; p = 0; i = 4
    while i < len(pool):
        ln, ref = struct.unpack('<HH', pool[i:i + 4]); i += 4
        if ln == 0 and ref: ln = struct.unpack('<I', pool[i:i + 4])[0]; i += 4
        strs.append(data[p:p + ln].decode('cp1252', 'replace')); p += ln
    f = o.stream(s[[k for k in s if k.endswith('File') and len(k) < 8][0]])
    cols = [w, w, w, 4, w, w, 2, 2]; fila = sum(cols)
    if len(f) % fila: cols[-1] = 4; fila = sum(cols)
    n = len(f) // fila; vals = []; o2 = 0
    for c in cols: vals.append([int.from_bytes(f[o2 + k * c:o2 + (k + 1) * c], 'little') for k in range(n)]); o2 += n * c
    return {strs[vals[0][k]]: strs[vals[2][k]].split('|')[-1] for k in range(n)}

def main():
    if len(sys.argv) < 3:
        print(__doc__); sys.exit(1)
    origen, destino = sys.argv[1], sys.argv[2]
    if origen.lower().endswith('.zip'):
        z = zipfile.ZipFile(origen); msi = [n for n in z.namelist() if n.lower().endswith('.msi')][0]
        tmp = os.path.join(destino, '_ProdisisSETUP.msi'); os.makedirs(destino, exist_ok=True)
        open(tmp, 'wb').write(z.read(msi)); origen = tmp
    o = OLE(origen)
    cab = next(o.stream(e) for e in o.ents if e[1] == 2 and e[3] > 1000 and o.stream(e)[:4] == b'MSCF')
    archivos = _cabinet(cab); nombres = _tabla_file(o)
    os.makedirs(destino, exist_ok=True); n = 0
    for clave, datos in archivos.items():
        real = nombres.get(clave, clave)
        if real.lower().startswith('file00') and real.lower().endswith('.bix'):
            open(os.path.join(destino, real), 'wb').write(datos); n += 1
    if origen.endswith('_ProdisisSETUP.msi'): os.remove(origen)
    print(f'{n} archivos .bix en {destino}')

if __name__ == '__main__':
    main()
