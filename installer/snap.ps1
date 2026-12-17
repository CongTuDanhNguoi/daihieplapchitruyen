# Chup man hinh that cua bo cai (man chinh, hover nut chinh, man Ung ho) ra PNG. Chay: powershell -File snap.ps1
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type -Namespace W -Name U -MemberDefinition '[DllImport("user32.dll")] public static extern bool SetProcessDPIAware();'
[W.U]::SetProcessDPIAware() | Out-Null
$a = [Reflection.Assembly]::LoadFile("$PSScriptRoot\VietHoa_HeroAdventure.exe")
$f = [Activator]::CreateInstance($a.GetType('MainForm'), $true)
$f.StartPosition = 'Manual'; $f.Location = New-Object Drawing.Point(40, 40); $f.TopMost = $true; $f.Show()
function Pump($n) { 1..$n | % { [Windows.Forms.Application]::DoEvents(); Start-Sleep -m 15 } }
function Snap($name) {
  $b = New-Object Drawing.Bitmap $f.Width, $f.Height
  $g = [Drawing.Graphics]::FromImage($b); $g.CopyFromScreen($f.Location, [Drawing.Point]::Empty, $f.Size); $b.Save("$PSScriptRoot\$name.png")
}
Pump 30; Snap 'shot_main'
$a.GetType('MainForm').GetMethod('ShowDonate', [Reflection.BindingFlags]'NonPublic,Instance').Invoke($f, @($true))
Pump 40; Snap 'shot_donate'
$a.GetType('MainForm').GetMethod('ShowDonate', [Reflection.BindingFlags]'NonPublic,Instance').Invoke($f, @($false))
$fld = $a.GetType('MainForm').GetField('field', [Reflection.BindingFlags]'NonPublic,Instance').GetValue($f)
if ($args[0]) { $fld.Box.Text = $args[0]; Pump 30; Snap 'shot_installed' }
$fld.Box.Text = 'C:\Windows'; [Windows.Forms.SendKeys]::SendWait('{TAB}')
Pump 30; Snap 'shot_error'
$f.Close()
