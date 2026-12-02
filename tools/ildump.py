"""Minimal .NET IL disassembler (no dependencies).

Usage:
  python ildump.py <dll> <Type::Method> [...]       disassemble methods (all overloads)
  python ildump.py <dll> --callers <Type::Method>    list methods that call it
Names are matched case-sensitively; Type may be a short name (without namespace).
"""
import struct
import sys

# ---------------------------------------------------------------- metadata ---

CODED = {
    'TypeDefOrRef': (2, [0x02, 0x01, 0x1B]),
    'HasConstant': (2, [0x04, 0x08, 0x17]),
    'HasCustomAttribute': (5, [0x06, 0x04, 0x01, 0x02, 0x08, 0x09, 0x0A, 0x00, 0x0E, 0x17, 0x14, 0x11,
                               0x1A, 0x1B, 0x20, 0x23, 0x26, 0x27, 0x28, 0x2A, 0x2C, 0x2B]),
    'HasFieldMarshal': (1, [0x04, 0x08]),
    'HasDeclSecurity': (2, [0x02, 0x06, 0x20]),
    'MemberRefParent': (3, [0x02, 0x01, 0x1A, 0x06, 0x1B]),
    'HasSemantics': (1, [0x14, 0x17]),
    'MethodDefOrRef': (1, [0x06, 0x0A]),
    'MemberForwarded': (1, [0x04, 0x06]),
    'Implementation': (2, [0x26, 0x23, 0x27]),
    'CustomAttributeType': (3, [0x06, 0x0A]),
    'ResolutionScope': (2, [0x00, 0x1A, 0x23, 0x01]),
    'TypeOrMethodDef': (1, [0x02, 0x06]),
}

# column kinds: 'u8','u16','u32','str','guid','blob', int=table index, str name=coded index
SCHEMA = {
    0x00: ['u16', 'str', 'guid', 'guid', 'guid'],
    0x01: ['ResolutionScope', 'str', 'str'],
    0x02: ['u32', 'str', 'str', 'TypeDefOrRef', 0x04, 0x06],
    0x03: [0x04],
    0x04: ['u16', 'str', 'blob'],
    0x05: [0x06],
    0x06: ['u32', 'u16', 'u16', 'str', 'blob', 0x08],
    0x07: [0x08],
    0x08: ['u16', 'u16', 'str'],
    0x09: [0x02, 'TypeDefOrRef'],
    0x0A: ['MemberRefParent', 'str', 'blob'],
    0x0B: ['u16', 'HasConstant', 'blob'],
    0x0C: ['HasCustomAttribute', 'CustomAttributeType', 'blob'],
    0x0D: ['HasFieldMarshal', 'blob'],
    0x0E: ['u16', 'HasDeclSecurity', 'blob'],
    0x0F: ['u16', 'u32', 0x02],
    0x10: ['u32', 0x04],
    0x11: ['blob'],
    0x12: [0x02, 0x14],
    0x13: [0x14],
    0x14: ['u16', 'str', 'TypeDefOrRef'],
    0x15: [0x02, 0x17],
    0x16: [0x17],
    0x17: ['u16', 'str', 'blob'],
    0x18: ['u16', 0x06, 'HasSemantics'],
    0x19: [0x02, 'MethodDefOrRef', 'MethodDefOrRef'],
    0x1A: ['str'],
    0x1B: ['blob'],
    0x1C: ['u16', 'MemberForwarded', 'str', 0x1A],
    0x1D: ['u32', 0x04],
    0x1E: ['u32', 'u32'],
    0x1F: ['u32'],
    0x20: ['u32', 'u16', 'u16', 'u16', 'u16', 'u32', 'blob', 'str', 'str'],
    0x21: ['u32'],
    0x22: ['u32', 'u32', 'u32'],
    0x23: ['u16', 'u16', 'u16', 'u16', 'u32', 'blob', 'str', 'str', 'blob'],
    0x24: ['u32', 0x23],
    0x25: ['u32', 'u32', 'u32', 0x23],
    0x26: ['u32', 'str', 'blob'],
    0x27: ['u32', 'u32', 'str', 'str', 'Implementation'],
    0x28: ['u32', 'u32', 'str', 'Implementation'],
    0x29: [0x02, 0x02],
    0x2A: ['u16', 'u16', 'TypeOrMethodDef', 'str'],
    0x2B: ['MethodDefOrRef', 'blob'],
    0x2C: [0x2A, 'TypeDefOrRef'],
}


class Meta:
    def __init__(self, path):
        d = self.d = open(path, 'rb').read()
        pe = struct.unpack_from('<I', d, 0x3C)[0]
        nsec = struct.unpack_from('<H', d, pe + 6)[0]
        optsz = struct.unpack_from('<H', d, pe + 20)[0]
        opt = pe + 24
        magic = struct.unpack_from('<H', d, opt)[0]
        ddir = opt + (96 if magic == 0x10B else 112)
        cli_rva = struct.unpack_from('<I', d, ddir + 14 * 8)[0]
        self.secs = []
        so = opt + optsz
        for i in range(nsec):
            vs, va, rs, rp = struct.unpack_from('<IIII', d, so + i * 40 + 8)
            self.secs.append((va, max(vs, rs), rp))
        cli = self.off(cli_rva)
        md = self.off(struct.unpack_from('<I', d, cli + 8)[0])
        vlen = struct.unpack_from('<I', d, md + 12)[0]
        p = md + 16 + vlen + 2
        n = struct.unpack_from('<H', d, p)[0]
        p += 2
        self.streams = {}
        for _ in range(n):
            o, s = struct.unpack_from('<II', d, p)
            p += 8
            e = d.index(b'\0', p)
            self.streams[d[p:e].decode()] = (md + o, s)
            p = (e + 4) & ~3
        t = (self.streams.get('#~') or self.streams.get('#-'))[0]
        heap = d[t + 6]
        valid = struct.unpack_from('<Q', d, t + 8)[0]
        p = t + 24
        self.rows = [0] * 64
        for i in range(64):
            if valid >> i & 1:
                self.rows[i] = struct.unpack_from('<I', d, p)[0]
                p += 4
        if heap & 0x40:
            p += 4
        self.sz = {'u8': 1, 'u16': 2, 'u32': 4,
                   'str': 4 if heap & 1 else 2, 'guid': 4 if heap & 2 else 2, 'blob': 4 if heap & 4 else 2}
        self.tables = {}
        for tid in range(0x2D):
            cols = SCHEMA[tid]
            widths = [self.width(c) for c in cols]
            rs = sum(widths)
            self.tables[tid] = (p, rs, widths, cols)
            p += rs * self.rows[tid]
        self._cache = {}
        self._build_owner_maps()

    def off(self, rva):
        for va, sz, rp in self.secs:
            if va <= rva < va + sz:
                return rva - va + rp
        raise ValueError(hex(rva))

    def width(self, c):
        if isinstance(c, int):
            return 2 if self.rows[c] < 0x10000 else 4
        if c in self.sz:
            return self.sz[c]
        bits, tabs = CODED[c]
        return 2 if max(self.rows[x] for x in tabs) < (1 << (16 - bits)) else 4

    def row(self, tid, idx):  # idx 1-based
        key = (tid, idx)
        if key in self._cache:
            return self._cache[key]
        base, rs, widths, cols = self.tables[tid]
        o = base + (idx - 1) * rs
        out = []
        for w in widths:
            out.append(struct.unpack_from('<H' if w == 2 else '<I', self.d, o)[0] if w != 1 else self.d[o])
            o += w
        self._cache[key] = out
        return out

    def string(self, i):
        o = self.streams['#Strings'][0] + i
        return self.d[o:self.d.index(b'\0', o)].decode('utf-8', 'replace')

    def blob(self, i):
        o = self.streams['#Blob'][0] + i
        n, o = self.comp(o)
        return o, n

    def us(self, i):
        o = self.streams['#US'][0] + i
        n, o = self.comp(o)
        return self.d[o:o + max(n - 1, 0)].decode('utf-16-le', 'replace')

    def comp(self, o):
        b = self.d[o]
        if b & 0x80 == 0:
            return b, o + 1
        if b & 0xC0 == 0x80:
            return ((b & 0x3F) << 8) | self.d[o + 1], o + 2
        return ((b & 0x1F) << 24) | (self.d[o + 1] << 16) | (self.d[o + 2] << 8) | self.d[o + 3], o + 4

    def decode_coded(self, kind, v):
        bits, tabs = CODED[kind]
        return tabs[v & ((1 << bits) - 1)], v >> bits

    # --- names ---
    def _build_owner_maps(self):
        n = self.rows[0x02]
        self.type_names = {}
        self.method_owner = {}
        self.field_owner = {}
        nested = {}
        for i in range(1, self.rows[0x29] + 1):
            inner, outer = self.row(0x29, i)
            nested[inner] = outer
        for i in range(1, n + 1):
            r = self.row(0x02, i)
            name, ns = self.string(r[1]), self.string(r[2])
            self.type_names[i] = (ns + '.' if ns else '') + name
        for i in range(1, n + 1):
            if i in nested:
                self.type_names[i] = self.type_names[nested[i]] + '/' + self.type_names[i]
        for i in range(1, n + 1):
            r = self.row(0x02, i)
            fe = self.row(0x02, i + 1)[4] if i < n else self.rows[0x04] + 1
            me = self.row(0x02, i + 1)[5] if i < n else self.rows[0x06] + 1
            for f in range(r[4], fe):
                self.field_owner[f] = i
            for m in range(r[5], me):
                self.method_owner[m] = i

    def typeref_name(self, i):
        r = self.row(0x01, i)
        ns = self.string(r[2])
        return (ns + '.' if ns and not ns.startswith('System') and not ns.startswith('Unity') else '') + self.string(r[1])

    def tdor_name(self, tid, idx):
        if tid == 0x02:
            return self.type_names.get(idx, '?')
        if tid == 0x01:
            return self.typeref_name(idx)
        if tid == 0x1B:
            o, _ = self.blob(self.row(0x1B, idx)[0])
            return self.sig_type(o)[0]
        return '?'

    PRIM = {1: 'void', 2: 'bool', 3: 'char', 4: 'sbyte', 5: 'byte', 6: 'short', 7: 'ushort', 8: 'int', 9: 'uint',
            10: 'long', 11: 'ulong', 12: 'float', 13: 'double', 14: 'string', 0x16: 'TypedRef', 0x18: 'IntPtr',
            0x19: 'UIntPtr', 0x1C: 'object'}

    def sig_type(self, o):
        e = self.d[o]
        o += 1
        if e in self.PRIM:
            return self.PRIM[e], o
        if e in (0x11, 0x12):
            v, o = self.comp(o)
            tid, idx = self.decode_coded('TypeDefOrRef', v)
            return self.tdor_name(tid, idx), o
        if e in (0x0F, 0x10, 0x1D, 0x45):
            s, o = self.sig_type(o)
            return s + {0x0F: '*', 0x10: '&', 0x1D: '[]', 0x45: ''}[e], o
        if e == 0x15:
            g, o = self.sig_type(o)
            n, o = self.comp(o)
            a = []
            for _ in range(n):
                s, o = self.sig_type(o)
                a.append(s)
            return g.split('`')[0] + '<' + ','.join(a) + '>', o
        if e in (0x13, 0x1E):
            n, o = self.comp(o)
            return ('!' if e == 0x13 else '!!') + str(n), o
        if e == 0x14:
            s, o = self.sig_type(o)
            _, o = self.comp(o)
            nz, o = self.comp(o)
            for _ in range(nz):
                _, o = self.comp(o)
            nl, o = self.comp(o)
            for _ in range(nl):
                _, o = self.comp(o)
            return s + '[,]', o
        if e in (0x1F, 0x20):
            _, o = self.comp(o)
            return self.sig_type(o)
        if e == 0x1B:
            return 'fnptr', o
        return '?%x' % e, o

    def method_sig(self, blob_idx):
        try:
            o, _ = self.blob(blob_idx)
            cc = self.d[o]
            o += 1
            if cc & 0x10:
                _, o = self.comp(o)
            n, o = self.comp(o)
            r, o = self.sig_type(o)
            a = []
            for _ in range(n):
                if self.d[o] == 0x41:  # sentinel
                    o += 1
                s, o = self.sig_type(o)
                a.append(s)
            return r, a, bool(cc & 0x20)
        except Exception:
            return '?', [], False

    def method_name(self, idx):
        r = self.row(0x06, idx)
        return self.type_names.get(self.method_owner.get(idx), '?') + '::' + self.string(r[3])

    def token(self, tok):
        tid, idx = tok >> 24, tok & 0xFFFFFF
        try:
            if tid == 0x06:
                r = self.row(0x06, idx)
                _, a, _ = self.method_sig(r[4])
                return f'{self.method_name(idx)}({", ".join(a)})'
            if tid == 0x0A:
                r = self.row(0x0A, idx)
                ptid, pidx = self.decode_coded('MemberRefParent', r[0])
                if ptid == 0x06:
                    parent = self.method_name(pidx)
                elif ptid == 0x1A:
                    parent = self.string(self.row(0x1A, pidx)[0])
                else:
                    parent = self.tdor_name(ptid, pidx)
                name = self.string(r[1])
                o, _ = self.blob(r[2])
                if self.d[o] == 0x06:  # field sig
                    return f'{parent}::{name}'
                _, a, _ = self.method_sig(r[2])
                return f'{parent}::{name}({", ".join(a)})'
            if tid == 0x04:
                return f'{self.type_names.get(self.field_owner.get(idx), "?")}::{self.string(self.row(0x04, idx)[1])}'
            if tid in (0x01, 0x02, 0x1B):
                return self.tdor_name(tid, idx)
            if tid == 0x2B:
                r = self.row(0x2B, idx)
                mtid, midx = self.decode_coded('MethodDefOrRef', r[0])
                o, _ = self.blob(r[1])
                o += 1
                n, o = self.comp(o)
                a = []
                for _ in range(n):
                    s, o = self.sig_type(o)
                    a.append(s)
                return self.token((mtid << 24) | midx) + ' <' + ','.join(a) + '>'
            if tid == 0x70:
                return '"' + self.us(idx).replace('\n', '\\n') + '"'
            if tid == 0x11:
                return 'sig'
        except Exception as ex:
            return f'<tok {tok:08x} err {ex}>'
        return f'<tok {tok:08x}>'

    def method_body(self, idx):
        rva = self.row(0x06, idx)[0]
        if rva == 0:
            return None
        o = self.off(rva)
        b = self.d[o]
        if b & 3 == 2:
            return self.d[o + 1:o + 1 + (b >> 2)]
        flags_size = struct.unpack_from('<H', self.d, o)[0]
        hsize = (flags_size >> 12) * 4
        code_size = struct.unpack_from('<I', self.d, o + 4)[0]
        return self.d[o + hsize:o + hsize + code_size]

    def find_methods(self, spec):
        tname, mname = spec.split('::')
        out = []
        for i in range(1, self.rows[0x06] + 1):
            if self.string(self.row(0x06, i)[3]) != mname:
                continue
            owner = self.type_names.get(self.method_owner.get(i), '')
            if owner == tname or owner.endswith('.' + tname) or owner.split('/')[-1] == tname:
                out.append(i)
        return out

    def params(self, idx):
        n = self.rows[0x06]
        start = self.row(0x06, idx)[5]
        end = self.row(0x06, idx + 1)[5] if idx < n else self.rows[0x08] + 1
        names = {}
        for p in range(start, end):
            r = self.row(0x08, p)
            names[r[1]] = self.string(r[2])
        return names


# ---------------------------------------------------------------- opcodes ---

OPS1 = {}
OPS2 = {}


def _def(table, code, name, arg=None):
    table[code] = (name, arg)


for c, n in [(0x00, 'nop'), (0x01, 'break'), (0x14, 'ldnull'), (0x25, 'dup'), (0x26, 'pop'), (0x2A, 'ret'),
             (0x7A, 'throw'), (0x8E, 'ldlen'), (0xC3, 'ckfinite'), (0xDC, 'endfinally'), (0x76, 'conv.r.un')]:
    _def(OPS1, c, n)
for i in range(4):
    _def(OPS1, 0x02 + i, f'ldarg.{i}')
    _def(OPS1, 0x06 + i, f'ldloc.{i}')
    _def(OPS1, 0x0A + i, f'stloc.{i}')
for c, n in [(0x0E, 'ldarg.s'), (0x0F, 'ldarga.s'), (0x10, 'starg.s'), (0x11, 'ldloc.s'), (0x12, 'ldloca.s'),
             (0x13, 'stloc.s')]:
    _def(OPS1, c, n, 'u8')
_def(OPS1, 0x15, 'ldc.i4.m1')
for i in range(9):
    _def(OPS1, 0x16 + i, f'ldc.i4.{i}')
_def(OPS1, 0x1F, 'ldc.i4.s', 'i8')
_def(OPS1, 0x20, 'ldc.i4', 'i32')
_def(OPS1, 0x21, 'ldc.i8', 'i64')
_def(OPS1, 0x22, 'ldc.r4', 'f32')
_def(OPS1, 0x23, 'ldc.r8', 'f64')
for c, n in [(0x27, 'jmp'), (0x28, 'call'), (0x6F, 'callvirt'), (0x73, 'newobj')]:
    _def(OPS1, c, n, 'tok')
_def(OPS1, 0x29, 'calli', 'tok')
for i, n in enumerate(['br', 'brfalse', 'brtrue', 'beq', 'bge', 'bgt', 'ble', 'blt', 'bne.un', 'bge.un', 'bgt.un',
                       'ble.un', 'blt.un']):
    _def(OPS1, 0x2B + i, n + '.s', 'br8')
    _def(OPS1, 0x38 + i, n, 'br32')
_def(OPS1, 0x45, 'switch', 'switch')
for i, n in enumerate(['ldind.i1', 'ldind.u1', 'ldind.i2', 'ldind.u2', 'ldind.i4', 'ldind.u4', 'ldind.i8', 'ldind.i',
                       'ldind.r4', 'ldind.r8', 'ldind.ref', 'stind.ref', 'stind.i1', 'stind.i2', 'stind.i4',
                       'stind.i8', 'stind.r4', 'stind.r8', 'add', 'sub', 'mul', 'div', 'div.un', 'rem', 'rem.un',
                       'and', 'or', 'xor', 'shl', 'shr', 'shr.un', 'neg', 'not', 'conv.i1', 'conv.i2', 'conv.i4',
                       'conv.i8', 'conv.r4', 'conv.r8', 'conv.u4', 'conv.u8']):
    _def(OPS1, 0x46 + i, n)
for c, n in [(0x70, 'cpobj'), (0x71, 'ldobj'), (0x74, 'castclass'), (0x75, 'isinst'), (0x79, 'unbox'),
             (0x81, 'stobj'), (0x8C, 'box'), (0x8D, 'newarr'), (0x8F, 'ldelema'), (0xA3, 'ldelem'), (0xA4, 'stelem'),
             (0xA5, 'unbox.any'), (0xC2, 'refanyval'), (0xC6, 'mkrefany'), (0xD0, 'ldtoken'), (0x72, 'ldstr')]:
    _def(OPS1, c, n, 'tok')
for c, n in [(0x7B, 'ldfld'), (0x7C, 'ldflda'), (0x7D, 'stfld'), (0x7E, 'ldsfld'), (0x7F, 'ldsflda'),
             (0x80, 'stsfld')]:
    _def(OPS1, c, n, 'tok')
for i, n in enumerate(['conv.ovf.i1.un', 'conv.ovf.i2.un', 'conv.ovf.i4.un', 'conv.ovf.i8.un', 'conv.ovf.u1.un',
                       'conv.ovf.u2.un', 'conv.ovf.u4.un', 'conv.ovf.u8.un', 'conv.ovf.i.un', 'conv.ovf.u.un']):
    _def(OPS1, 0x82 + i, n)
for i, n in enumerate(['ldelem.i1', 'ldelem.u1', 'ldelem.i2', 'ldelem.u2', 'ldelem.i4', 'ldelem.u4', 'ldelem.i8',
                       'ldelem.i', 'ldelem.r4', 'ldelem.r8', 'ldelem.ref', 'stelem.i', 'stelem.i1', 'stelem.i2',
                       'stelem.i4', 'stelem.i8', 'stelem.r4', 'stelem.r8', 'stelem.ref']):
    _def(OPS1, 0x90 + i, n)
for i, n in enumerate(['conv.ovf.i1', 'conv.ovf.u1', 'conv.ovf.i2', 'conv.ovf.u2', 'conv.ovf.i4', 'conv.ovf.u4',
                       'conv.ovf.i8', 'conv.ovf.u8']):
    _def(OPS1, 0xB3 + i, n)
for i, n in enumerate(['conv.u2', 'conv.u1', 'conv.i', 'conv.ovf.i', 'conv.ovf.u', 'add.ovf', 'add.ovf.un',
                       'mul.ovf', 'mul.ovf.un', 'sub.ovf', 'sub.ovf.un']):
    _def(OPS1, 0xD1 + i, n)
_def(OPS1, 0xDD, 'leave', 'br32')
_def(OPS1, 0xDE, 'leave.s', 'br8')
_def(OPS1, 0xDF, 'stind.i')
_def(OPS1, 0xE0, 'conv.u')
for c, n in [(0x00, 'arglist'), (0x01, 'ceq'), (0x02, 'cgt'), (0x03, 'cgt.un'), (0x04, 'clt'), (0x05, 'clt.un'),
             (0x0F, 'localloc'), (0x11, 'endfilter'), (0x13, 'volatile.'), (0x14, 'tail.'), (0x17, 'cpblk'),
             (0x18, 'initblk'), (0x1A, 'rethrow'), (0x1D, 'refanytype'), (0x1E, 'readonly.')]:
    _def(OPS2, c, n)
for c, n in [(0x06, 'ldftn'), (0x07, 'ldvirtftn'), (0x15, 'initobj'), (0x16, 'constrained.'), (0x1C, 'sizeof')]:
    _def(OPS2, c, n, 'tok')
for c, n in [(0x09, 'ldarg'), (0x0A, 'ldarga'), (0x0B, 'starg'), (0x0C, 'ldloc'), (0x0D, 'ldloca'), (0x0E, 'stloc')]:
    _def(OPS2, c, n, 'u16')
_def(OPS2, 0x12, 'unaligned.', 'u8')
_def(OPS2, 0x19, 'no.', 'u8')


def disasm(m, code):
    out = []
    i = 0
    while i < len(code):
        start = i
        op = code[i]
        i += 1
        if op == 0xFE:
            op2 = code[i]
            i += 1
            name, arg = OPS2.get(op2, (f'?FE{op2:02x}', None))
        else:
            name, arg = OPS1.get(op, (f'?{op:02x}', None))
        txt = ''
        if arg == 'u8':
            txt = str(code[i]); i += 1
        elif arg == 'i8':
            txt = str(struct.unpack_from('<b', code, i)[0]); i += 1
        elif arg == 'u16':
            txt = str(struct.unpack_from('<H', code, i)[0]); i += 2
        elif arg == 'i32':
            txt = str(struct.unpack_from('<i', code, i)[0]); i += 4
        elif arg == 'i64':
            txt = str(struct.unpack_from('<q', code, i)[0]); i += 8
        elif arg == 'f32':
            txt = repr(struct.unpack_from('<f', code, i)[0]); i += 4
        elif arg == 'f64':
            txt = repr(struct.unpack_from('<d', code, i)[0]); i += 8
        elif arg == 'tok':
            txt = m.token(struct.unpack_from('<I', code, i)[0]); i += 4
        elif arg == 'br8':
            d = struct.unpack_from('<b', code, i)[0]; i += 1
            txt = f'IL_{i + d:04x}'
        elif arg == 'br32':
            d = struct.unpack_from('<i', code, i)[0]; i += 4
            txt = f'IL_{i + d:04x}'
        elif arg == 'switch':
            n = struct.unpack_from('<I', code, i)[0]; i += 4
            targets = [struct.unpack_from('<i', code, i + 4 * k)[0] for k in range(n)]
            i += 4 * n
            txt = '(' + ', '.join(f'IL_{i + t:04x}' for t in targets) + ')'
        out.append(f'  IL_{start:04x}: {name} {txt}'.rstrip())
    return out


def calls_in(m, code):
    """Return set of call target tokens in a method body."""
    found = set()
    i = 0
    while i < len(code):
        op = code[i]
        i += 1
        if op == 0xFE:
            op2 = code[i]
            i += 1
            name, arg = OPS2.get(op2, ('?', None))
        else:
            name, arg = OPS1.get(op, ('?', None))
        size = {'u8': 1, 'i8': 1, 'u16': 2, 'i32': 4, 'i64': 8, 'f32': 4, 'f64': 8, 'tok': 4, 'br8': 1,
                'br32': 4}.get(arg, 0)
        if arg == 'switch':
            n = struct.unpack_from('<I', code, i)[0]
            size = 4 + 4 * n
        if arg == 'tok' and name in ('call', 'callvirt', 'newobj', 'ldftn', 'ldvirtftn'):
            found.add(struct.unpack_from('<I', code, i)[0])
        i += size
    return found


def main():
    path = sys.argv[1]
    m = Meta(path)
    args = sys.argv[2:]
    if args and args[0] == '--callers':
        target = args[1]
        tname, mname = target.split('::')
        for i in range(1, m.rows[0x06] + 1):
            body = m.method_body(i)
            if not body:
                continue
            for tok in calls_in(m, body):
                s = m.token(tok)
                head = s.split('(')[0]
                if head.endswith('::' + mname) and (tname in head.split('::')[0]):
                    print(f'{m.method_name(i)}  ->  {s}')
                    break
        return
    for spec in args:
        for idx in m.find_methods(spec):
            r = m.row(0x06, idx)
            ret, a, has_this = m.method_sig(r[4])
            pn = m.params(idx)
            argdesc = ', '.join(f'{t} {pn.get(k + 1, "")}'.strip() for k, t in enumerate(a))
            print(f'=== {ret} {m.method_name(idx)}({argdesc})   [arg0 = this]' if has_this else
                  f'=== static {ret} {m.method_name(idx)}({argdesc})')
            body = m.method_body(idx)
            if body is None:
                print('  (no body)')
                continue
            print('\n'.join(disasm(m, body)))
            print()


if __name__ == '__main__':
    main()
