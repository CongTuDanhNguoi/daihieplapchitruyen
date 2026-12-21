"""Đọc LocData của bundle bằng UnityPy và so từng dòng với data/ban_dich.tsv. python kiem_vi.py bundle"""
import sys, csv, pathlib
import UnityPy
sys.path.insert(0, str(pathlib.Path(__file__).parent))
import odin
csv.field_size_limit(10**9)
root = pathlib.Path(__file__).parent.parent
want = {r['UName']: r['VI'].replace('\\n', '\n') for r in csv.DictReader(open(root/'data'/'ban_dich.tsv', encoding='utf-8'), delimiter='\t')}
dap = {r['UName']: r['VI'].replace('\\n', '\n') for r in csv.DictReader(open(root/'data'/'dap_an_dung.tsv', encoding='utf-8'), delimiter='\t')}
want.update(dap)  # đáp án đúng đè theo UName, giống dong_goi.py
env = UnityPy.load(sys.argv[1])
got = {}
for o in env.objects:
    if o.type.name == 'MonoBehaviour' and o.peek_name() == 'LocData':
        b = bytes(o.read_typetree()['serializationData']['SerializedBytes'])
        for rec, _ in odin.records(b):
            got[rec['UName']] = rec.get('VI')
bad = [k for k, v in want.items() if k in got and got[k] != v]
miss = [k for k in want if k not in got]
print(f'bản ghi {len(got)}, có trong bản dịch {len(want)}, sai {len(bad)}, game không có {len(miss)}')
n_dung = sum(1 for k in dap if got.get(k) == want[k] and got[k].endswith(' (đúng)'))
n_thua = sum(1 for k, v in got.items() if k not in dap and isinstance(v, str) and v.endswith(' (đúng)'))
print(f'đáp án đúng có " (đúng)": {n_dung}/{len(dap)}, UName khác bị thêm "(đúng)": {n_thua}')
sys.exit(1 if bad or n_dung != len(dap) or n_thua or not got else 0)
