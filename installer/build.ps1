# Build bo cai: dich.py xuat -> vao.py (bundle Viet) -> xdelta -> Ver.cs -> csc. Chay: powershell -File installer\build.ps1
# Doi $Tag cho dung ten Release khi phat hanh: bo cai so voi Release moi nhat tren GitHub de bao co ban moi
param([string]$Out = 'VietHoa_HeroAdventure.exe', [string]$Tag = 'v0.2')
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$root = Split-Path $PSScriptRoot
$py = "$root\.venv\Scripts\python.exe"; $env:PYTHONIOENCODING = 'utf-8'
$GAME = 'v1.2.0908b75'
$dw = 'D:\Downloads\Heros Adventure v1.2.0908b75\Wulin_Data\StreamingAssets\aa\StandaloneWindows64\config_assets_all.bundle'
# Neu game dang cai Viet hoa thi ban goc nam o .ban_goc
$goc = if (Test-Path "$dw.ban_goc") { "$dw.ban_goc" } else { $dw }
if ((Get-Item $goc).Length -ne 71592725) { throw "$goc khong phai bundle goc $GAME" }

& $py "$root\tools\dich.py" xuat; if ($LASTEXITCODE) { throw 'dich.py xuat failed' }
$vi = "$env:TEMP\config_vi.bundle"
& $py "$root\tools\vao.py" $goc "$root\data\ban_dich.tsv" $vi; if ($LASTEXITCODE) { throw 'vao.py failed' }
.\xdelta3.exe -e -9 -f -s $goc $vi vi.xdelta; if ($LASTEXITCODE) { throw 'xdelta failed' }
$o = (Get-Item $goc).Length; $v = (Get-Item $vi).Length
if ($o -eq $v) { throw 'Bundle Viet trung kich thuoc ban goc, bo cai khong phan biet duoc' }
Remove-Item $vi
"static class Ver { public const long ORIG = $o, VI = $v; public const string GAME = `"$GAME`", TAG = `"$Tag`"; }" | Set-Content -Encoding ascii Ver.cs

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
& $csc /nologo /target:winexe /optimize+ /codepage:65001 /out:$Out /win32icon:app.ico `
  /r:System.Windows.Forms.dll /r:System.Drawing.dll `
  /resource:bg.png,bg.png /resource:qr.png,qr.png /resource:vi.xdelta,vi.xdelta /resource:xdelta3.exe,xdelta3.exe VietHoa.cs Ui.cs Ver.cs
if ($LASTEXITCODE) { throw 'csc failed' }
Get-Item $Out | Select Name, Length
