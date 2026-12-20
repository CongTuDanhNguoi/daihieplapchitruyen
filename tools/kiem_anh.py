"""So texture đã vá với data/anh/*.png và kiểm mọi object khác không đổi. python kiem_anh.py bundle_da_va bundle_goc"""
import sys, gzip, struct, pathlib, tempfile, os
import UnityPy
from PIL import Image
root = pathlib.Path(__file__).parent.parent
def load(p):
    raw = open(p, 'rb').read()
    if raw[:2] == b'\x1f\x8b': raw = gzip.decompress(raw)
    return UnityPy.load(raw)
want = {f.stem: Image.open(f).convert('RGBA') for f in (root/'data'/'anh').glob('*.png')}
a, b = load(sys.argv[1]), load(sys.argv[2])
ob = {o.path_id: o for o in b.objects}
ok = bad = other = 0
for o in a.objects:
    p = ob.get(o.path_id)
    if p is None: other += 1; continue
    nm = o.peek_name() if o.type.name == 'Texture2D' else None
    if nm in want:
        im = o.read().image.convert('RGBA')
        if im.size == want[nm].size and im.tobytes() == want[nm].tobytes(): ok += 1
        else: bad += 1; print('SAI', nm)
    elif o.get_raw_data() != p.get_raw_data(): other += 1
print(f'ảnh đúng {ok}/{len(want)}, ảnh sai {bad}, object khác thay đổi hoặc thiếu {other}, tổng object {len(ob)} -> {len(a.objects) if hasattr(a.objects, "__len__") else "?"}')
sys.exit(1 if bad or other or ok != len(want) else 0)
