# Build bo cai: dich.py xuat -> dong_goi.py (vi.bin.gz) -> Ver.cs -> csc. Chay: powershell -File installer\build.ps1
# Doi $Tag cho dung ten Release khi phat hanh: bo cai so voi Release moi nhat tren GitHub de bao co ban moi
param([string]$Out = 'VietHoa_HeroAdventure.exe', [string]$Tag = 'v0.2')
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$root = Split-Path $PSScriptRoot
$py = "$root\.venv\Scripts\python.exe"; $env:PYTHONIOENCODING = 'utf-8'
$GAME = 'v1.2.0908b75'
& $py "$root\tools\dich.py" xuat; if ($LASTEXITCODE) { throw 'dich.py xuat failed' }
& $py "$root\tools\dong_goi.py"; if ($LASTEXITCODE) { throw 'dong_goi.py failed' }
& $py "$root\tools\dong_goi_anh.py"; if ($LASTEXITCODE) { throw 'dong_goi_anh.py failed' }
"static class Ver { public const string GAME = `"$GAME`", TAG = `"$Tag`"; }" | Set-Content -Encoding ascii Ver.cs

Add-Type -AssemblyName System.Drawing
# Icon: mat nhan vat trong bg.png, PNG 256 boc trong ICO
$src = [Drawing.Image]::FromFile("$PSScriptRoot\bg.png")
$bmp = New-Object Drawing.Bitmap 256, 256
$g = [Drawing.Graphics]::FromImage($bmp); $g.InterpolationMode = 'HighQualityBicubic'
$g.DrawImage($src, (New-Object Drawing.Rectangle 0, 0, 256, 256), (New-Object Drawing.Rectangle 325, 30, 160, 160), 'Pixel')
$g.Dispose(); $src.Dispose()
$ms = New-Object IO.MemoryStream; $bmp.Save($ms, [Drawing.Imaging.ImageFormat]::Png); $png = $ms.ToArray()
$bw = New-Object IO.BinaryWriter([IO.File]::Create("$PSScriptRoot\app.ico"))
$bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]1)
$bw.Write([byte]0); $bw.Write([byte]0); $bw.Write([byte]0); $bw.Write([byte]0)
$bw.Write([uint16]1); $bw.Write([uint16]32); $bw.Write([uint32]$png.Length); $bw.Write([uint32]22); $bw.Write($png); $bw.Close()

$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
# Nut Mo khoa thanh tuu: chi co khi co installer\mokhoa\*.save (file save mau, khong dua len git); thieu thi nut an
$mk = @(Get-ChildItem "$PSScriptRoot\mokhoa\*.save" -ErrorAction SilentlyContinue | ForEach-Object { "/resource:$($_.FullName),$($_.Name)" })
& $csc /nologo /target:winexe /optimize+ /codepage:65001 /out:$Out /win32icon:app.ico `
  /r:System.Windows.Forms.dll /r:System.Drawing.dll `
  /resource:bg.png,bg.png /resource:qr.png,qr.png /resource:vi.bin.gz,vi.bin.gz /resource:anh.bin.gz,anh.bin.gz @mk VietHoa.cs Patcher.cs Ui.cs Ver.cs
if ($LASTEXITCODE) { throw 'csc failed' }
Get-Item $Out | Select Name, Length
