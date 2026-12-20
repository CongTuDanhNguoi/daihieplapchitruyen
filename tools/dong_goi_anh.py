"""Đóng gói ảnh Việt hóa cho bộ cài: data/anh/*.png -> installer/anh.bin.gz.
Mỗi ảnh: tên\\0 w(4) h(4) rồi điểm ảnh RGBA32 đã lật dọc (Unity lưu hàng dưới trước), khớp m_Name của Texture2D."""
import gzip, struct, pathlib
from PIL import Image
root = pathlib.Path(__file__).parent.parent
out = bytearray()
for f in sorted((root/'data'/'anh').glob('*.png')):
    im = Image.open(f).convert('RGBA').transpose(Image.FLIP_TOP_BOTTOM)
    out += f.stem.encode() + b'\0' + struct.pack('<ii', *im.size) + im.tobytes()
    print(f.stem, im.size)
gzip.open(root/'installer'/'anh.bin.gz', 'wb', 9).write(bytes(out))
print(len(out), 'byte thô')
