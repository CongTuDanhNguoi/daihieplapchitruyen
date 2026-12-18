"""Đóng gói bản dịch nhúng cho bộ cài: ban_dich.tsv -> installer/vi.bin.gz (UName\\0VI\\0..., gzip).
Đọc bằng csv giống vao.py để hai đường vá cho cùng kết quả."""
import csv, gzip, pathlib
root = pathlib.Path(__file__).parent.parent
csv.field_size_limit(10**9)
rows = {r['UName']: r['VI'].replace('\\n', '\n') for r in csv.DictReader(open(root/'data'/'ban_dich.tsv', encoding='utf-8'), delimiter='\t')}
raw = '\0'.join(f'{k}\0{v}' for k, v in rows.items()).encode('utf-8')
gzip.open(root/'installer'/'vi.bin.gz', 'wb', 9).write(raw)
print(len(rows), 'dòng ->', len(raw), 'byte thô')
