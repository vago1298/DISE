import struct
class OLE:
    def __init__(s, path):
        d = s.d = open(path,'rb').read()
        s.ss = 1 << struct.unpack('<H', d[30:32])[0]; s.mss = 1 << struct.unpack('<H', d[32:34])[0]
        nfat, s.dir0, _, s.cutoff, mfat0, nmfat, difat0, ndifat = struct.unpack('<IIIIIIII', d[44:76])
        difat = list(struct.unpack('<109I', d[76:76+436]))
        sec = difat0
        while sec < 0xFFFFFFFA and ndifat:
            v = struct.unpack('<%dI' % (s.ss//4), s.sector(sec)); difat += v[:-1]; sec = v[-1]; ndifat -= 1
        s.fat = []
        for f in difat[:nfat]: s.fat += struct.unpack('<%dI' % (s.ss//4), s.sector(f))
        dirs = s.chain(s.dir0)
        s.ents = []
        for i in range(0, len(dirs), 128):
            e = dirs[i:i+128]; nl = struct.unpack('<H', e[64:66])[0]
            name = e[:max(nl-2,0)].decode('utf-16le', 'replace'); typ = e[66]
            start, size = struct.unpack('<IQ', e[116:128])
            s.ents.append((name, typ, start, size))
        root = s.ents[0]
        s.mstream = s.chain(root[2])
        s.mfat = []
        sec = mfat0
        for c in range(nmfat):
            s.mfat += struct.unpack('<%dI' % (s.ss//4), s.sector(sec)); sec = s.fat[sec]
    def sector(s, n): o = (n+1)*s.ss; return s.d[o:o+s.ss]
    def chain(s, st):
        out = []; 
        while st < 0xFFFFFFFA: out.append(s.sector(st)); st = s.fat[st]
        return b''.join(out)
    def stream(s, e):
        name, typ, st, size = e
        if size < s.cutoff:
            out = []
            while st < 0xFFFFFFFA: out.append(s.mstream[st*s.mss:(st+1)*s.mss]); st = s.mfat[st]
            return b''.join(out)[:size]
        return s.chain(st)[:size]
