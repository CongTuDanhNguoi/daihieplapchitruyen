"""Đọc LocData của bundle bằng UnityPy và so từng dòng với data/ban_dich.tsv. python kiem_vi.py bundle"""
import sys, csv, pathlib
import UnityPy
sys.path.insert(0, str(pathlib.Path(__file__).parent))
import odin
csv.field_size_limit(10**9)
root = pathlib.Path(__file__).parent.parent
want = {r['UName']: r['VI'].replace('\\n', '\n') for r in csv.DictReader(open(root/'data'/'ban_dich.tsv', encoding='utf-8'), delimiter='\t')}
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
sys.exit(1 if bad or not got else 0)
