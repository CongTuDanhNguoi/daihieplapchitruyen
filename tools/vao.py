"""Vá cột VI của LocData trong config_assets_all.bundle.

  python vao.py goc.bundle ban_dich.tsv ra.bundle
ban_dich.tsv: dòng đầu "UName<TAB>VI", chuỗi "\\n" trong file được đổi thành xuống dòng thật.
"""
import sys, csv, pathlib
import UnityPy
sys.path.insert(0, str(pathlib.Path(__file__).parent))
import odin

src, tsv, dst = sys.argv[1:4]
csv.field_size_limit(10**9)
new = {r['UName']: r['VI'].replace('\\n', '\n') for r in csv.DictReader(open(tsv, encoding='utf-8'), delimiter='\t')}

env = UnityPy.load(src)
for o in env.objects:
    if o.type.name == 'MonoBehaviour' and o.peek_name() == 'LocData':
        tt = o.read_typetree()
        b = bytes(tt['serializationData']['SerializedBytes'])
        # patch theo UName: đổi khóa sang Uid-độc-lập bằng cách vá trực tiếp
        out, last, hit = [], 0, set()
        for rec, spans in odin.records(b):
            if rec['UName'] in new and 'VI' in spans:
                s0, s1 = spans['VI']
                out += [b[last:s0], odin.write_str(new[rec['UName']])]; last = s1; hit.add(rec['UName'])
        out.append(b[last:])
        miss = set(new) - hit
        if miss:
            sys.exit(f'Không tìm thấy {len(miss)} khóa, ví dụ: {sorted(miss)[:5]}. Không ghi file.')
        tt['serializationData']['SerializedBytes'] = list(b''.join(out))
        o.save_typetree(tt)
        break
else:
    sys.exit('Không thấy LocData trong bundle')

pathlib.Path(dst).write_bytes(env.file.save(packer='lz4'))
print(f'Đã vá {len(hit)} dòng -> {dst}')
