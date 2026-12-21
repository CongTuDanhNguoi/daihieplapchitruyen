"""Đóng gói bản dịch nhúng cho bộ cài: ban_dich.tsv -> installer/vi.bin.gz (UName\\0VI\\0..., gzip).
Đọc bằng csv giống vao.py để hai đường vá cho cùng kết quả."""
import csv, gzip, pathlib
root = pathlib.Path(__file__).parent.parent
csv.field_size_limit(10**9)
rows = {r['UName']: r['VI'].replace('\\n', '\n') for r in csv.DictReader(open(root/'data'/'ban_dich.tsv', encoding='utf-8'), delimiter='\t')}
# Đáp án đúng của câu đố/câu đối/kỳ thi: đè VI theo UName (không sửa ban_dich.tsv vì có chuỗi dùng chung chữ Hán với lựa chọn sai)
dap = {r['UName']: r['VI'].replace('\\n', '\n') for r in csv.DictReader(open(root/'data'/'dap_an_dung.tsv', encoding='utf-8'), delimiter='\t')}
thieu = [k for k in dap if k not in rows]
assert not thieu, f'dap_an_dung.tsv có UName không có trong ban_dich.tsv: {thieu[:5]}'
assert all(v.endswith(' (đúng)') for v in dap.values()), 'dap_an_dung.tsv: VI phải kết thúc bằng " (đúng)"'
rows.update(dap)
print(len(dap), 'đáp án đúng đã đè')
raw = '\0'.join(f'{k}\0{v}' for k, v in rows.items()).encode('utf-8')
gzip.open(root/'installer'/'vi.bin.gz', 'wb', 9).write(raw)
print(len(rows), 'dòng ->', len(raw), 'byte thô')
