. "$PSScriptRoot/kit.ps1"
Add-Type -Path "$PSScriptRoot/desktop.cs" -IgnoreWarnings -WarningAction Ignore
# The app's own painter says how a wallpaper should look with the light on it. The core tests compare it with the Mac's pictures.
Add-Type -Path "$Root/windows/src/Core/Shade.cs", "$Root/windows/src/Core/Sun.cs" -IgnoreWarnings -WarningAction Ignore
Add-Type -AssemblyName PresentationCore, WindowsBase, UIAutomationClient, UIAutomationTypes
$W = [System.Windows.Forms.SystemInformation]::VirtualScreen.Width; $H = [System.Windows.Forms.SystemInformation]::VirtualScreen.Height
$Left = 130; $Bottom = $H - 60   # to the right of the icons, above the taskbar
$Rome = '"place":{"name":"Rome","latitude":41.9,"longitude":12.5}'

function Pixels($picture) {
  $d = $picture.LockBits((New-Object System.Drawing.Rectangle 0, 0, $picture.Width, $picture.Height), 'ReadOnly', 'Format32bppRgb'); $a = [int[]]::new($picture.Width * $picture.Height)
  [Runtime.InteropServices.Marshal]::Copy($d.Scan0, $a, 0, $a.Length); $picture.UnlockBits($d); return , $a
}
# The screen once it has stopped changing: Windows fades from one wallpaper to the next.
function Settled($name) {
  $old = Pixels (Picture $name)
  foreach ($i in 1..15) { Start-Sleep -Milliseconds 700; $new = Pixels (Picture $name); if ([Desk]::Off($old, $new, $W, 0, 0, $W, $Bottom, 0) -eq 0) { return , $new }; $old = $new }
  return , $new
}
function Off($a, $b, $by = 6, $x0 = $Left) { [math]::Round([Desk]::Off($a, $b, $W, $x0, 0, $W, $Bottom, $by), 2) }
function Same($what, $a, $b, $most = 1, $by = 6, $x0 = $Left) { $o = Off $a $b $by $x0; Check $what ($o -le $most) "$o% of the pixels differ"; "        $o%" }
function Differs($what, $a, $b, $least = 20) { $o = Off $a $b; Check $what ($o -ge $least) "only $o% of the pixels differ" }
# What the app should make of a wallpaper at this moment.
function Lit($wall, $time, $strength, $pattern, $cloud = 0, $moon = $true) {
  $v = [Persiana.Core.Light]::From([Persiana.Core.Sun]::At([DateTimeOffset]::Parse($time), 41.9, 12.5), $cloud, $moon).Values(20, $strength, $pattern)
  $in = [uint32[]]::new($wall.Length); $out = [uint32[]]::new($wall.Length); [Buffer]::BlockCopy($wall, 0, $in, 0, 4 * $in.Length)
  [Persiana.Core.Shade]::new($W, $H).Paint($v, $in, $out); $r = [int[]]::new($wall.Length); [Buffer]::BlockCopy($out, 0, $r, 0, 4 * $r.Length); return , $r
}
function UnderIcons($p) { $u = @([Desk]::Under($p.Id)); $u.Count -eq 1 -and $u[0].EndsWith("> 0,0,$W,$H") }
# Blocks of colour with a soft shade over them, so that a wrong place, size or colour shows.
function Blocks($file, $w, $h, $format = 'Png') {
  $p = New-Object System.Drawing.Bitmap $w, $h; $g = [System.Drawing.Graphics]::FromImage($p); $random = New-Object Random 7
  foreach ($i in 0..5) { foreach ($j in 0..5) { $b = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(40 + $random.Next(200), 40 + $random.Next(200), 40 + $random.Next(200))); $g.FillRectangle($b, [int]($i * $w / 6), [int]($j * $h / 6), [int]($w / 6 + 1), [int]($h / 6 + 1)) } }
  $s = New-Object System.Drawing.Drawing2D.LinearGradientBrush (New-Object System.Drawing.Point 0, 0), (New-Object System.Drawing.Point $w, $h), ([System.Drawing.Color]::FromArgb(90, 0, 0, 0)), ([System.Drawing.Color]::FromArgb(0, 0, 0, 0)); $g.FillRectangle($s, 0, 0, $w, $h)
  $g.Dispose(); $p.Save($file, [System.Drawing.Imaging.ImageFormat]::$format); $p.Dispose()
}

Snapshot 'panel-light' "{$Rome}" @{ PERSIANA_LOOK = 'light'; PERSIANA_TIME = '2026-06-21T09:00:00Z'; PERSIANA_CLOUD = '0' }
Snapshot 'panel-dark' "{$Rome,`"pattern`":`"leaves`",`"strength`":0.9,`"weather`":false}" @{ PERSIANA_LOOK = 'dark'; PERSIANA_TIME = '2026-06-21T22:30:00Z'; PERSIANA_CLOUD = '0' }

# ---- The wallpapers as Windows draws them, before the app has ever run on this desktop.
$pics = "$Out/wallpapers"; New-Item -ItemType Directory -Force $pics, "$pics/show" | Out-Null
Blocks "$pics/wide.png" 1900 800; Blocks "$pics/tall.png" 900 1700; Blocks "$pics/small.png" 230 170; Blocks "$pics/show/one.jpg" 1024 768 Jpeg; Blocks "$pics/show/two.jpg" 800 1000 Jpeg
# A photo as phones make them: stored on its side, with a note to turn it.
$note = [System.Windows.Media.Imaging.BitmapMetadata]::new('jpg'); $note.SetQuery('/app1/ifd/{ushort=274}', [uint16]6); $e = [System.Windows.Media.Imaging.JpegBitmapEncoder]::new(); $e.QualityLevel = 95
$e.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create([System.Windows.Media.Imaging.BitmapFrame]::Create([Uri]"$pics\wide.png"), $null, $note, $null)); $f = [IO.File]::Create("$pics/turned.jpg"); $e.Save($f); $f.Close()
Copy-Item "$PSScriptRoot/display-p3.jpg" $pics
$desktop = [Environment]::GetFolderPath('Desktop'); [IO.File]::WriteAllText("$desktop\light test.txt", 'hello'); Start-Sleep 2
(New-Object -ComObject Shell.Application).MinimizeAll(); Start-Sleep 2
$cases = @(@('fill-wide', 'wide.png', 4), @('fill-tall', 'tall.png', 4), @('fit-wide', 'wide.png', 3), @('fit-tall', 'tall.png', 3), @('stretch', 'tall.png', 2), @('center-small', 'small.png', 0), @('center-large', 'wide.png', 0), @('tile', 'small.png', 1), @('span', 'wide.png', 5), @('colour', '', 4), @('turned', 'turned.jpg', 4), @('display-p3', 'display-p3.jpg', 4))
$file = @{}; $real = @{}
function Paper($c) { [Desk]::Set($(if ($c[1]) { (Resolve-Path "$pics/$($c[1])").Path } else { '' }), $c[2], 0x5A7D2E) }
"  before: $([Desk]::State())"; [Desk]::Tree()
foreach ($c in $cases) { Paper $c; Start-Sleep 1; $real[$c[0]] = Settled "windows-$($c[0])"; "  $($c[0]): $([Desk]::State())"; if ($c[0] -in 'turned', 'display-p3') { Copy-Item "$env:APPDATA\Microsoft\Windows\Themes\TranscodedWallpaper" "$Out/transcoded-$($c[0]).jpg" -ErrorAction Ignore } }
foreach ($i in 1..($cases.Count - 1)) { Differs "Windows draws $($cases[$i][0]) unlike $($cases[$i - 1][0])" $real[$cases[$i][0]] $real[$cases[$i - 1][0]] }

# ---- With next to no strength the app shows only the wallpaper, which must look as if Windows had drawn it.
$app = StartApp 'wallpaper' "{$Rome,`"strength`":0.00001}" @{ PERSIANA_TIME = '2026-06-21T09:00:00Z'; PERSIANA_CLOUD = '0'; PERSIANA_SPEED = '0' }
Check 'its window lies on the desktop, as large as the screen' (Until 20 { UnderIcons $app }) "$([Desk]::Under($app.Id))"; [Desk]::Tree()
foreach ($c in $cases) { Paper $c; Start-Sleep 2; Same "redraws $($c[0]) as Windows does" (Settled "app-$($c[0])") $real[$c[0]] }
Check 'the window is still there' (UnderIcons $app); StopApp $app
Get-Content "$($app.Data)/log.txt"
Finish
