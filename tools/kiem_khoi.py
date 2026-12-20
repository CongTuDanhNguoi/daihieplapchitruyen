"""So toàn bộ dữ liệu giải nén của hai UnityFS (có thể bọc gzip), đếm số khối và số byte khác nhau. python kiem_khoi.py da_va goc"""
import sys, gzip, struct, lz4.block
def blocks(path):
    raw = open(path, 'rb').read()
    if raw[:2] == b'\x1f\x8b': raw = gzip.decompress(raw)
    p = 8 + 4; p = raw.index(b'\0', p) + 1; p = raw.index(b'\0', p) + 1
    total, cs, us, fl = struct.unpack('>QIII', raw[p:p+20]); p += 20
    if True: p = (p + 15) & ~15
    tail = fl & 0x80
    ib = raw[len(raw)-cs:] if tail else raw[p:p+cs]
    info = lz4.block.decompress(ib, uncompressed_size=us) if fl & 0x3f in (2, 3) else ib
    nb = struct.unpack('>I', info[16:20])[0]; q = 20; pos = p if tail else p + cs
    for i in range(nb):
        u, c, f = struct.unpack('>IIH', info[q:q+10]); q += 10
        chunk = raw[pos:pos+c]; pos += c
        yield lz4.block.decompress(chunk, uncompressed_size=u) if f & 0x3f in (2, 3) else chunk
nblk = nbyte = tot = 0
for a, b in zip(blocks(sys.argv[1]), blocks(sys.argv[2])):
    tot += 1
    if a != b:
        nblk += 1; nbyte += sum(x != y for x, y in zip(a, b)) if len(a) == len(b) else len(a)
print(f'khối {tot}, khối khác {nblk}, byte khác {nbyte}')
