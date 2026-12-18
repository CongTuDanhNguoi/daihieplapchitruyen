# Việt hóa Đại Hiệp Lập Chí Truyện (Hero's Adventure: Road to Passion)

Bản tiếng Việt có sẵn trong game là văn dịch máy, đọc khá khó. Dự án này dịch lại cột tiếng Việt từ bản gốc tiếng Trung, giữ từ Hán Việt ở những chỗ cần (tên chiêu, công pháp, môn phái) và cho thoại nghe ra lời người nói.

Đã dịch hết 80.262 chuỗi: tên người, vật phẩm, võ công, thoại và cốt truyện. Vẫn còn lỗi nhỏ ở đây đó, bạn gặp chỗ nào sai thì báo ở mục Issues.

![Bộ cài](installer/shot_main.png)

## Cài

1. Tải `VietHoa_HeroAdventure.exe` ở mục Releases.
2. Tắt game, mở bộ cài. Bộ cài tự tìm thư mục game; nếu không thấy, bấm Chọn và trỏ tới `Wulin.exe`.
3. Bấm Cài Việt hóa.
4. Vào game, mở Cài đặt (Settings), chọn ngôn ngữ Tiếng Việt.

Bộ cài chỉ sửa một file là `Wulin_Data\StreamingAssets\aa\StandaloneWindows64\config_assets_all.bundle` và giữ bản gốc ở `config_assets_all.bundle.ban_goc`. Muốn gỡ thì mở lại bộ cài (hoặc `Go_Viet_Hoa.exe` trong thư mục game) và bấm Gỡ Việt hóa.

Bản vá làm cho game bản `v1.2.0908b75`. Game cập nhật thì bộ cài sẽ báo khác phiên bản và không đụng vào file nào.

## Cấu trúc

- `tools/odin.py`: đọc và ghi dữ liệu Odin Serializer của bảng `LocData`.
- `tools/dich.py`: lấy chuỗi cần dịch, nạp bản dịch, soát lỗi, xuất `data/ban_dich.tsv`.
- `tools/agy_dich.py`: dịch thô từng lô rồi kiểm trước khi nạp.
- `tools/vao.py`: vá cột VI vào bundle.
- `data/vi.tsv`: bản dịch (cột `i` là số dòng trong bảng gốc, cột `vi` là câu dịch).
- `data/luat_dich.md`: luật dịch, cách xưng hô, thuật ngữ.
- `installer/`: bộ cài WinForms (C#, .NET Framework 4), nhúng bản vá vá theo mã chuỗi (UName).

## Build bộ cài

Cần Python 3.12 với `UnityPy` trong `.venv`, cùng `data/loc_goc.tsv` trích từ game (không để trong repo vì là chữ gốc của game). Sửa đường dẫn game trong `installer/build.ps1` rồi chạy:

```powershell
powershell -ExecutionPolicy Bypass -File installer\build.ps1
```
