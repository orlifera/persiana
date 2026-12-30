. "$PSScriptRoot/kit.ps1"
Add-Type -Path "$PSScriptRoot/desktop.cs" -IgnoreWarnings -WarningAction Ignore
# The app's own painter says how a wallpaper should look with the light on it. The core tests compare it with the Mac's pictures.
Add-Type -Path "$Root/windows/src/Core/Shade.cs", "$Root/windows/src/Core/Sun.cs" -IgnoreWarnings -WarningAction Ignore
Add-Type -AssemblyName PresentationCore, WindowsBase, UIAutomationClient, UIAutomationTypes
$W = [System.Windows.Forms.SystemInformation]::VirtualScreen.Width; $H = [System.Windows.Forms.SystemInformation]::VirtualScreen.Height
$Left = 130; $Bottom = $H - 110   # to the right of the icons, above the taskbar and the version that Windows Server writes in the corner
$Rome = '"place":{"name":"Rome","latitude":41.9,"longitude":12.5}'

function Pixels($picture) {
  $d = $picture.LockBits((New-Object System.Drawing.Rectangle 0, 0, $picture.Width, $picture.Height), 'ReadOnly', 'Format32bppRgb'); $a = [int[]]::new($picture.Width * $picture.Height)
  [Runtime.InteropServices.Marshal]::Copy($d.Scan0, $a, 0, $a.Length); $picture.UnlockBits($d); return , $a
}
# The screen once it has stopped changing: Windows fades from one wallpaper to the next.
function Settled($name) {
  # GitHub's machine sometimes complains about its paging file, at any moment, and closing that opens the next window.
  [Win]::Of(0) | Where-Object { [Win]::Title($_) -in 'System Properties', 'Performance Options', 'Virtual Memory' } | ForEach-Object { [Win]::ShowWindow($_, 0) | Out-Null; Start-Sleep -Milliseconds 500 }
  $old = Pixels (Picture $name)
  foreach ($i in 1..15) { Start-Sleep -Milliseconds 700; $new = Pixels (Picture $name); if ([Desk]::Off($old, $new, $W, 0, 0, $W, $Bottom, 0) -eq 0) { return , $new }; $old = $new }
  return , $new
}
function Off($a, $b, $by = 6, $x1 = $W) { [math]::Round([Desk]::Off($a, $b, $W, $Left, 0, $x1, $Bottom, $by), 2) }
function Same($what, $a, $b, $most = 1.5, $by = 6, $x1 = $W) { $o = Off $a $b $by $x1; Check $what ($o -le $most) "$o% of the pixels differ"; "        $o%" }
function Differs($what, $a, $b, $least = 20, $x1 = $W) { $o = Off $a $b 6 $x1; Check $what ($o -ge $least) "only $o% of the pixels differ" }
# What the app should make of a wallpaper at this moment.
function Lit($wall, $time, $strength, $pattern, $cloud = 0, $moon = $true) {
  $v = [Persiana.Core.Light]::From([Persiana.Core.Sun]::At([DateTimeOffset]::Parse($time), 41.9, 12.5), $cloud, $moon).Values(20, $strength, $pattern)
  $in = [uint32[]]::new($wall.Length); $out = [uint32[]]::new($wall.Length); [Buffer]::BlockCopy($wall, 0, $in, 0, 4 * $in.Length)
  [Persiana.Core.Shade]::new($W, $H).Paint($v, $in, $out); $r = [int[]]::new($wall.Length); [Buffer]::BlockCopy($out, 0, $r, 0, 4 * $r.Length); return , $r
}
function UnderIcons($p) { $u = @([Desk]::Under($p.Id)); $u.Count -eq 1 -and $u[0].EndsWith("> 0,0,$W,$H") }
function Gone($p) { @([Desk]::Under($p.Id)).Count -eq 0 }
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
(New-Object -ComObject Shell.Application).MinimizeAll(); Start-Sleep 2
# A file on the desktop. What has changed at the left edge is its icon.
$a = Settled 'icons-before'; $desktop = [Environment]::GetFolderPath('Desktop'); [IO.File]::WriteAllText("$desktop\light test.txt", 'hello'); Start-Sleep 3; $b = Settled 'icons-after'
$icon = [Desk]::Changed($a, $b, $W, 0, 0, $Left, $Bottom); Check 'a new file has its icon on the desktop' ($icon[2] -gt 20 -and $icon[2] -lt 110 -and $icon[3] -gt 40 -and $icon[3] -lt 110) "$icon"
$cases = @(@('fill-wide', 'wide.png', 4), @('fill-tall', 'tall.png', 4), @('fit-wide', 'wide.png', 3), @('fit-tall', 'tall.png', 3), @('stretch', 'tall.png', 2), @('center-small', 'small.png', 0), @('center-large', 'wide.png', 0), @('tile', 'small.png', 1), @('span', 'wide.png', 5), @('span-tall', 'tall.png', 5), @('colour', '', 4), @('turned', 'turned.jpg', 4), @('display-p3', 'display-p3.jpg', 4))
$file = @{}; $real = @{}
function Paper($c) { [Desk]::Set($(if ($c[1]) { (Resolve-Path "$pics/$($c[1])").Path } else { '' }), $c[2], 0x5A7D2E) }
"  before: $([Desk]::State())"; [Desk]::Tree()
foreach ($c in $cases) { Paper $c; Start-Sleep 1; $real[$c[0]] = Settled "windows-$($c[0])"; "  $($c[0]): $([Desk]::State())"; if ($c[0] -in 'turned', 'display-p3') { Copy-Item "$env:APPDATA\Microsoft\Windows\Themes\TranscodedWallpaper" "$Out/transcoded-$($c[0]).jpg" -ErrorAction Ignore } }
foreach ($i in 1..($cases.Count - 1)) { Differs "Windows draws $($cases[$i][0]) unlike $($cases[$i - 1][0])" $real[$cases[$i][0]] $real[$cases[$i - 1][0]] }

$Morning = '2026-06-21T09:00:00Z'; $now = @{ PERSIANA_TIME = $Morning; PERSIANA_CLOUD = '0'; PERSIANA_SPEED = '0' }
function With($more) { $e = $now.Clone(); foreach ($k in $more.Keys) { $e[$k] = $more[$k] }; return $e }
$one = $cases | Where-Object { $_[0] -eq 'fill-wide' }; $plain = $real['fill-wide']

# ---- The light over every kind of wallpaper: what Windows drew before, with the light worked out on top of it.
$app = StartApp 'wallpapers' "{$Rome,`"strength`":0.8}" $now
Check 'its window lies on the desktop, as large as the screen' (Until 20 { UnderIcons $app }) "$([Desk]::Under($app.Id))"; [Desk]::Tree()
foreach ($c in $cases) { Paper $c; Start-Sleep 2; $p = Settled "light-on-$($c[0])"; Same "light on $($c[0])" $p (Lit $real[$c[0]] $Morning 0.8 0); Differs "  and it can be seen" $p $real[$c[0]] 60 }
Check 'the window is still there' (UnderIcons $app); TrayPicture $app 'tray-on'
# A slideshow, which Windows moves on by itself.
$shown = @{}; Paper $one; StopApp $app; foreach ($n in 'one', 'two') { Paper @('', "show/$n.jpg", 4); Start-Sleep 1; $shown[$n] = Lit (Settled "windows-show-$n") $Morning 0.8 0 }
$app = StartApp 'slideshow' "{$Rome,`"strength`":0.8}" $now; Until 20 { UnderIcons $app } | Out-Null
[Desk]::Slideshow((Resolve-Path "$pics/show").Path); Start-Sleep 8; $p = Settled 'slideshow-1'; "  $([Desk]::State())"
$a = Off $p $shown.one; $b = Off $p $shown.two; Check 'a slideshow shows one of its pictures' (([math]::Min($a, $b) -le 1.5) -and ([math]::Max($a, $b) -ge 30)) "$a% and $b% differ"
[Desk]::Next(); Start-Sleep 8; $q = Settled 'slideshow-2'; "  $([Desk]::State())"; Same 'and the light follows to the next one' $q $(if ($a -lt $b) { $shown.two } else { $shown.one })
StopApp $app; Paper $one; Start-Sleep 2; Same 'the wallpaper is whole after the app was stopped by force' (Settled 'after-kill') $plain

# ---- Next to no strength: every pixel as Windows had it. This is the app's own drawing, since its window is there.
$app = StartApp 'faint' "{$Rome,`"strength`":0.00001}" $now; Check 'a very faint light has its window' (Until 20 { UnderIcons $app }); Start-Sleep 2; Same 'without strength there is only the wallpaper' (Settled 'faint') $plain; StopApp $app

# ---- The other windows and other times of the day.
foreach ($c in @(@('panes-evening', 1, '2026-06-21T17:30:00Z', 0.4), @('leaves', 2, $Morning, 0), @('blind-low-sun', 0, '2026-06-21T05:20:00Z', 0), @('blind-overcast', 0, $Morning, 1), @('panes-moon', 1, '2026-06-21T22:30:00Z', 0))) {
  $app = StartApp $c[0] "{$Rome,`"strength`":0.8,`"pattern`":$($c[1])}" (With @{ PERSIANA_TIME = $c[2]; PERSIANA_CLOUD = "$($c[3])"; PERSIANA_LEAVES = '20' }); Until 20 { UnderIcons $app } | Out-Null; Start-Sleep 1
  $p = Settled $c[0]; Same "light: $($c[0])" $p (Lit $plain $c[2] 0.8 $c[1] $c[3]); Differs '  and it can be seen' $p $plain 5; StopApp $app
}
$app = StartApp 'dark' "{$Rome,`"moon`":false}" (With @{ PERSIANA_TIME = '2026-06-21T22:30:00Z' }); Start-Sleep 5; Check 'no window at night without the moon' ((Gone $app) -and -not $app.HasExited); Same 'and the wallpaper as it is' (Settled 'night') $plain; StopApp $app

# ---- The icons stay on top and work.
Add-Type -AssemblyName System.Windows.Forms
$app = StartApp 'icons' "{$Rome,`"strength`":0.8}" $now; Until 20 { UnderIcons $app } | Out-Null; Start-Sleep 2; $lit = Settled 'icons'; Same 'the light is there' $lit (Lit $plain $Morning 0.8 0)
function Find($root, $name) { $root.FindFirst('Descendants', [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::NameProperty, $name)) }
function Middle($e) { $r = $e.Current.BoundingRectangle; return [int]($r.X + $r.Width / 2), [int]($r.Y + $r.Height / 2) }
$x = [int]($icon[0] + $icon[2] / 2); $y = [int]($icon[1] + $icon[3] / 3); $white = 0; foreach ($i in $icon[0]..($icon[0] + $icon[2])) { foreach ($j in $icon[1]..($icon[1] + $icon[3])) { if (($lit[$j * $W + $i] -band 0xE0E0E0) -eq 0xE0E0E0) { $white++ } } }
Check 'the icon is drawn over the light' ($white -gt 300 -and $white -lt 4000) "$white white pixels"
[Win]::Click($x, $y); Start-Sleep -Milliseconds 100; [Win]::Click($x, $y)
$open = Until 20 { [bool]([Win]::Of(0) | Where-Object { [Win]::Title($_) -like '*light test*' }) }; Check 'two clicks on it open the file' $open; Picture 'icon-opened' | Out-Null
[Win]::Of(0) | Where-Object { [Win]::Title($_) -like '*light test*' } | ForEach-Object { $id = 0; [Win]::GetWindowThreadProcessId($_, [ref]$id) | Out-Null; Stop-Process -Id $id -ErrorAction Ignore }; Start-Sleep 2
[Win]::Click(600, 650); Start-Sleep 1; [Win]::Keys(0x5B, 0x44); Start-Sleep 2; Same 'the light stays when the desktop is shown with Win+D' (Settled 'show-desktop') $lit

# ---- It costs next to nothing while nothing moves.
$app.Refresh(); $before = $app.TotalProcessorTime; Start-Sleep 25; $app.Refresh(); $share = ($app.TotalProcessorTime - $before).TotalSeconds / 25 * 100; Check 'a still light needs under 1% of one processor' ($share -lt 1) "$share%"; "        $([math]::Round($share, 2))%, $([math]::Round($app.PrivateMemorySize64 / 1MB)) MB"
StopApp $app

# ---- Leaves move while the desktop can be seen.
[Desk]::Animations($true); Start-Sleep 1   # this machine has them switched off
$app = StartApp 'moving' "{$Rome,`"strength`":0.8,`"pattern`":`"leaves`"}" $now; Until 20 { UnderIcons $app } | Out-Null; Start-Sleep 3
$a = Pixels (Picture 'leaves-1'); Start-Sleep 2; $b = Pixels (Picture 'leaves-2'); $o = Off $a $b; Check 'the leaves move, and only they' ($o -gt 0.3 -and $o -lt 30) "$o% differ"; "        $o%"
$app.Refresh(); $before = $app.TotalProcessorTime; Start-Sleep 10; $app.Refresh(); $busy = ($app.TotalProcessorTime - $before).TotalSeconds * 10
$np = OpenNotepad 50 50 600 400; [Win]::ShowWindow($np, 3) | Out-Null; Start-Sleep 3; Picture 'covered' | Out-Null; $app.Refresh(); $before = $app.TotalProcessorTime; Start-Sleep 10; $app.Refresh(); $rest = ($app.TotalProcessorTime - $before).TotalSeconds * 10
Check 'they rest behind a window that covers the desktop' ($busy -gt 0.3 -and $busy -lt 15 -and $rest -lt 1 -and $busy -gt $rest) "$busy% and $rest%"; "        $([math]::Round($busy, 2))% moving, $([math]::Round($rest, 2))% covered"
$id = 0; [Win]::GetWindowThreadProcessId($np, [ref]$id) | Out-Null; Stop-Process -Id $id; StopApp $app
[Desk]::Animations($false); $app = StartApp 'calm' "{$Rome,`"strength`":0.8,`"pattern`":`"leaves`"}" $now; Until 20 { UnderIcons $app } | Out-Null; Start-Sleep 3; $a = Pixels (Picture 'calm'); Start-Sleep 2; $b = Pixels (Picture 'calm')
Check 'and they rest when Windows has animations switched off' ((Off $a $b 2) -eq 0 -and (Off $a $plain) -gt 40); StopApp $app

# ---- The light moves with the sun. The clock runs sixty times faster here, and the light is drawn once a minute.
$app = StartApp 'sun' "{$Rome,`"strength`":0.8}" (With @{ PERSIANA_SPEED = '60' }); Until 20 { UnderIcons $app } | Out-Null; Start-Sleep 2; $a = Settled 'sun-1'; Start-Sleep 65; $b = Settled 'sun-2'
Same 'the light before' $a (Lit $plain $Morning 0.8 0); Same 'an hour later it lies where the sun puts it' $b (Lit $plain '2026-06-21T10:00:00Z' 0.8 0) 4; Differs 'which is elsewhere' $a $b 5; StopApp $app

# ---- The panel, used as a person does. Pictures are compared to the left of it.
$app = StartApp 'panel' "{$Rome,`"strength`":0.8}" (With @{ PERSIANA_PANEL = '1'; PERSIANA_KEEP = '1' }); Start-Sleep 4; Picture 'panel-on-desktop' | Out-Null
$window = [Win]::Of($app.Id) | Where-Object { [Win]::Title($_) -eq 'Persiana' -and [Win]::OnScreen($_, 200) } | Select-Object -First 1; Check 'the panel opens' ([bool]$window)
$panel = [System.Windows.Automation.AutomationElement]::FromHandle($window)
function Press($name) { $e = Find $panel $name; if (-not $e) { Check "the panel has $name" $false; return }; $x, $y = Middle $e; [Win]::Click($x, $y); Start-Sleep 1 }
Press 'Panes'; Same 'Panes' (Settled 'panel-panes') (Lit $plain $Morning 0.8 1) 1.5 6 650
Press 'On'; Check 'switched off, the window is gone' (Until 5 { Gone $app }); Same 'and the wallpaper is back' (Settled 'panel-off') $plain 1.5 6 650; TrayPicture $app 'tray-off'
Press 'On'; Check 'and on again' (Until 5 { UnderIcons $app })
$s = Get-Content "$($app.Data)/state.json" | ConvertFrom-Json; Check 'the choice is saved' ($s.pattern -eq 'panes' -and $s.on -eq $true)
Press 'City'; [System.Windows.Forms.SendKeys]::SendWait('^aOslo'); Start-Sleep 1; Picture 'panel-typing' | Out-Null; [System.Windows.Forms.SendKeys]::SendWait('{ENTER}')
$found = Until 40 { (Get-Content "$($app.Data)/state.json" | ConvertFrom-Json).place.name -eq 'Oslo' }; $s = Get-Content "$($app.Data)/state.json" | ConvertFrom-Json; Check 'a city that is typed in is looked up' ($found -and [math]::Abs($s.place.latitude - 59.9) -lt 0.3 -and [math]::Abs($s.place.longitude - 10.75) -lt 0.3) "$($s.place)"
Press 'City'; [System.Windows.Forms.SendKeys]::SendWait('^aQqzzxxq{ENTER}'); Check 'a city that does not exist is said so' (Until 40 { [bool](Find $panel "Could not find $([char]0x201C)Qqzzxxq$([char]0x201D).") }); Start-Sleep 1; Picture 'panel-problem' | Out-Null; $q = [Win+Rect]::new(); [Win]::GetWindowRect($window, [ref]$q) | Out-Null; Check 'and the panel has grown upwards' ($q.Bottom -le $H - 48 -and $q.Bottom -gt $H - 80) $q.Bottom
Press 'Quit'; Check 'Quit ends it' ($app.WaitForExit(10000)); Start-Sleep 1; Same 'the wallpaper is whole after quitting' (Settled 'after-quit') $plain
Check 'and the setting of Windows is untouched' ([Desk]::State().StartsWith("$((Resolve-Path "$pics/wide.png").Path)|4|5A7D2E|")) ([Desk]::State())

# ---- The city of the time zone and its clouds, from the network.
Set-TimeZone -Id 'W. Europe Standard Time'; Set-ItemProperty 'HKCU:\Control Panel\International\Geo' Name 'IT'
$app = StartApp 'clouds' '{}' @{ PERSIANA_PANEL = '1'; PERSIANA_KEEP = '1' }; Check 'it hears of the clouds' (Until 150 { (Test-Path "$($app.Data)/log.txt") -and (Select-String -Path "$($app.Data)/log.txt" -Pattern 'clouds \d+%' -Quiet) }); Start-Sleep 2; Picture 'clouds' | Out-Null
$window = [Win]::Of($app.Id) | Where-Object { [Win]::Title($_) -eq 'Persiana' -and [Win]::OnScreen($_, 200) } | Select-Object -First 1; $panel = [System.Windows.Automation.AutomationElement]::FromHandle($window)
$says = @($panel.FindAll('Descendants', [System.Windows.Automation.Condition]::TrueCondition) | ForEach-Object { $_.Current.Name } | Where-Object { $_ -match ' in Rome$' }); Check 'and works out the city from the time zone and the country' ($says.Count -ge 1) "$says"; "        $says"; Get-Content "$($app.Data)/log.txt"; StopApp $app

# ---- Explorer starts again.
$app = StartApp 'explorer' "{$Rome,`"strength`":0.8}" $now; Until 20 { UnderIcons $app } | Out-Null; Get-Process explorer | Stop-Process -Force; Start-Sleep 5
if (-not (Get-Process explorer -ErrorAction Ignore)) { Start-Process explorer.exe }
Check 'the light comes back with Explorer' (Until 60 { UnderIcons $app }); Start-Sleep 8; Same 'and is the same' (Settled 'explorer-again') (Lit $plain $Morning 0.8 0); Get-Content "$($app.Data)/log.txt"; StopApp $app
# A real picture, with fine detail: the one that Windows comes with. Windows shows a JPEG copy of it with slightly other colours, so small areas are compared.
[Desk]::Set('C:\Windows\Web\Wallpaper\Windows\img0.jpg', 4, 0); Start-Sleep 2; $own = Settled 'windows-own'
$app = StartApp 'bloom' "{$Rome,`"strength`":0.6}" $now; Check 'its window is on the desktop' (Until 20 { UnderIcons $app }); Start-Sleep 2; $p = Settled 'light-on-windows-own'; $o = [Desk]::Areas($p, (Lit $own $Morning 0.6 0), $W, $Left, 0, $W, $Bottom, 10); Check "the light on Windows' own wallpaper" ($o -le 1) "$o% of the areas differ"; "        $o%"; Differs '  and it can be seen' $p $own 40; StopApp $app
LikeAPerson
Finish
