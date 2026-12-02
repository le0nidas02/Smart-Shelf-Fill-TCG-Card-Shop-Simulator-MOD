"""Minimal ECMA-335 metadata dumper: types, fields (with types), methods (with signatures)."""
import struct, sys

def main(path, out):
    d = open(path, 'rb').read()
    pe = struct.unpack_from('<I', d, 0x3c)[0]
    nsec = struct.unpack_from('<H', d, pe + 6)[0]
    optsz = struct.unpack_from('<H', d, pe + 20)[0]
    opt = pe + 24
    magic = struct.unpack_from('<H', d, opt)[0]
    ddir = opt + (96 if magic == 0x10b else 112)
    cli_rva = struct.unpack_from('<I', d, ddir + 14 * 8)[0]
    secs = []
    so = opt + optsz
    for i in range(nsec):
        vs, va, rs, rp = struct.unpack_from('<IIII', d, so + i * 40 + 8)
        secs.append((va, max(vs, rs), rp))
    def off(rva):
        for va, sz, rp in secs:
            if va <= rva < va + sz:
                return rva - va + rp
        raise ValueError(rva)
    cli = off(cli_rva)
    md_rva = struct.unpack_from('<I', d, cli + 8)[0]
    md = off(md_rva)
    vlen = struct.unpack_from('<I', d, md + 12)[0]
    p = md + 16 + vlen + 2
    nstreams = struct.unpack_from('<H', d, p)[0]; p += 2
    streams = {}
    for _ in range(nstreams):
        o, s = struct.unpack_from('<II', d, p); p += 8
        e = d.index(b'\0', p); name = d[p:e].decode(); p = (e + 4) & ~3
        streams[name] = (md + o, s)
    strs = streams['#Strings'][0]
    blob = streams['#Blob'][0]
    t = streams.get('#~', streams.get('#-'))[0]
    heapsz = d[t + 6]
    valid = struct.unpack_from('<Q', d, t + 8)[0]
    p = t + 24
    rows = [0] * 64
    for i in range(64):
        if valid >> i & 1:
            rows[i] = struct.unpack_from('<I', d, p)[0]; p += 4
    tables_start = p
    S = 4 if heapsz & 1 else 2
    G = 4 if heapsz & 2 else 2
    B = 4 if heapsz & 4 else 2
    def idx(*tabs, bits=0):
        m = max(rows[x] for x in tabs)
        return 2 if m < (1 << (16 - bits)) else 4
    TDOR = idx(2, 1, 0x1b, bits=2)
    RS = idx(0, 0x1a, 0x23, 1, bits=2)
    sizes = {
        0: 2 + S + 3 * G,
        1: RS + 2 * S,
        2: 4 + 2 * S + TDOR + idx(4) + idx(6),
        3: idx(4),
        4: 2 + S + B,
        5: idx(6),
        6: 4 + 2 + 2 + S + B + idx(8),
        7: idx(8),
        8: 2 + 2 + S,
    }
    toff = {}
    q = tables_start
    for i in range(9):
        toff[i] = q
        q += sizes[i] * rows[i]
    def rd(o, n):
        return struct.unpack_from('<H' if n == 2 else '<I', d, o)[0], o + n
    def string(i):
        o = strs + i; e = d.index(b'\0', o); return d[o:e].decode('utf-8', 'replace')
    def blobat(i):
        o = blob + i; b0 = d[o]
        if b0 & 0x80 == 0: return o + 1, b0
        if b0 & 0xC0 == 0x80: return o + 2, ((b0 & 0x3f) << 8) | d[o + 1]
        return o + 4, ((b0 & 0x1f) << 24) | (d[o+1] << 16) | (d[o+2] << 8) | d[o+3]

    typerefs = []
    o = toff[1]
    for r in range(rows[1]):
        _, o = rd(o, RS); n, o = rd(o, S); ns, o = rd(o, S)
        typerefs.append(string(n))
    typedefs = []
    o = toff[2]
    for r in range(rows[2]):
        fl, o = rd(o, 4); n, o = rd(o, S); ns, o = rd(o, S); ext, o = rd(o, TDOR); fi, o = rd(o, idx(4)); mi, o = rd(o, idx(6))
        typedefs.append([string(n), string(ns), ext, fi, mi, fl])
    fields = []
    o = toff[4]
    for r in range(rows[4]):
        fl, o = rd(o, 2); n, o = rd(o, S); sg, o = rd(o, B)
        fields.append((fl, string(n), sg))
    methods = []
    o = toff[6]
    for r in range(rows[6]):
        rva, o = rd(o, 4); _, o = rd(o, 2); fl, o = rd(o, 2); n, o = rd(o, S); sg, o = rd(o, B); pl, o = rd(o, idx(8))
        methods.append((fl, string(n), sg, pl))
    params = []
    o = toff[8]
    for r in range(rows[8]):
        fl, o = rd(o, 2); seq, o = rd(o, 2); n, o = rd(o, S)
        params.append((seq, string(n)))

    def tdor(v):
        tag, i = v & 3, v >> 2
        if i == 0: return '?'
        if tag == 0: return typedefs[i - 1][0]
        if tag == 1: return typerefs[i - 1]
        return 'spec'
    prim = {1:'void',2:'bool',3:'char',4:'sbyte',5:'byte',6:'short',7:'ushort',8:'int',9:'uint',10:'long',11:'ulong',12:'float',13:'double',14:'string',0x18:'IntPtr',0x19:'UIntPtr',0x1c:'object'}
    def comp(o):
        b0 = d[o]
        if b0 & 0x80 == 0: return b0, o + 1
        if b0 & 0xC0 == 0x80: return ((b0 & 0x3f) << 8) | d[o + 1], o + 2
        return ((b0 & 0x1f) << 24) | (d[o+1] << 16) | (d[o+2] << 8) | d[o+3], o + 4
    def typ(o):
        e = d[o]; o += 1
        if e in prim: return prim[e], o
        if e in (0x11, 0x12):
            v, o = comp(o); return tdor(v), o
        if e == 0x1d:
            s, o = typ(o); return s + '[]', o
        if e == 0x0f:
            s, o = typ(o); return s + '*', o
        if e == 0x10:
            s, o = typ(o); return 'ref ' + s, o
        if e == 0x15:
            g, o = typ(o); n, o = comp(o); a = []
            for _ in range(n):
                s, o = typ(o); a.append(s)
            return g.split('`')[0] + '<' + ','.join(a) + '>', o
        if e in (0x13, 0x1e):
            n, o = comp(o); return ('T' if e == 0x13 else 'M') + str(n), o
        if e == 0x14:
            s, o = typ(o); r, o = comp(o); sz, o = comp(o)
            for _ in range(sz): _, o = comp(o)
            lb, o = comp(o)
            for _ in range(lb): _, o = comp(o)
            return s + '[,]', o
        if e in (0x1f, 0x20):
            _, o = comp(o); return typ(o)
        if e == 0x45:
            return typ(o)
        if e == 0x16: return 'TypedRef', o
        return '?%x' % e, o
    def fieldsig(i):
        try:
            o, _ = blobat(i); o += 1
            return typ(o)[0]
        except Exception:
            return '?'
    def methsig(i):
        try:
            o, _ = blobat(i); cc = d[o]; o += 1
            if cc & 0x10: _, o = comp(o)
            n, o = comp(o)
            r, o = typ(o)
            a = []
            for _ in range(n):
                s, o = typ(o); a.append(s)
            return r, a
        except Exception:
            return '?', []

    with open(out, 'w') as f:
        for ti, td in enumerate(typedefs):
            name, ns, ext, fi, mi, fl = td
            fe = typedefs[ti + 1][3] if ti + 1 < len(typedefs) else len(fields) + 1
            me = typedefs[ti + 1][4] if ti + 1 < len(typedefs) else len(methods) + 1
            vis = {0: 'internal ', 1: 'public ', 2: 'nested-public ', 3: 'nested-private '}.get(fl & 7, 'nested ')
            f.write(f'TYPE {ns + "." if ns else ""}{name} : {tdor(ext) if ext else "-"}   [{vis.strip()}]\n')
            for k in range(fi, fe):
                fl2, fn, sg = fields[k - 1]
                f.write(f'  F {"static " if fl2 & 0x10 else ""}{fieldsig(sg)} {fn}\n')
            for k in range(mi, me):
                fl2, mn, sg, pl = methods[k - 1]
                pe_ = methods[k][3] if k < len(methods) else len(params) + 1
                pn = {s: n for s, n in params[pl - 1:pe_ - 1]} if pl else {}
                r, a = methsig(sg)
                args = ', '.join(f'{x} {pn.get(j + 1, "")}'.strip() for j, x in enumerate(a))
                vis = 'public ' if fl2 & 7 == 6 else ''
                f.write(f'  M {vis}{"static " if fl2 & 0x10 else ""}{r} {mn}({args})\n')

if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
