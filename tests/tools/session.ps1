# Plays the sample game full screen for some minutes while NotchHUD runs with administrator rights, and compares what
# NotchHUD writes into its history with what the game knows about itself.
#   shaders   60 FPS, stutters while the game compiles shaders
#   fast      240 FPS, stutters while it reads from the disk (without a graphics card the machine manages little more than 200)
#   swift     800 FPS in a small window, stutters while it compiles shaders; known as a game by its folder alone
#   busy      60 FPS, stutters while another program works in the background
#   story     144 FPS, stutters without a reason to be seen, two loading screens, a cutscene and a freeze
param([ValidateSet('shaders', 'fast', 'swift', 'busy', 'story')][string]$Scenario = 'shaders')
$ErrorActionPreference = 'Stop'
if (-not $env:GITHUB_ACTIONS) { throw 'only for the machines of GitHub: it fills the screen, and the session would go into the history' }
$root = Split-Path (Split-Path $PSScriptRoot); $data = "$env:LOCALAPPDATA\NotchHUD"; $results = "$root\results"
New-Item -ItemType Directory -Force $results | Out-Null
$Seconds, $Fps, $how = switch ($Scenario) { 'shaders' { 345, 60, '' } 'fast' { 345, 240, '--disk' } 'swift' { 345, 800, '--window' } 'busy' { 540, 60, '--busy' } 'story' { 440, 144, '--story' } }
$bad = 0
function Check([bool]$ok, [string]$what) { if ($ok) { "ok    $what" } else { "FAIL  $what"; $script:bad++ } }
function Near([double]$is, [double]$should, [double]$percent) { [math]::Abs($is - $should) -le $should * $percent / 100 }
Set-DisplayResolution -Width 1920 -Height 1080 -Force
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
function Picture([string]$name) {
    $b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $p = New-Object System.Drawing.Bitmap $b.Width, $b.Height; $g = [System.Drawing.Graphics]::FromImage($p)
    $g.CopyFromScreen(0, 0, 0, 0, $p.Size); $p.Save("$results\$name.png"); $g.Dispose(); $p.Dispose()
}

dotnet publish "$root\NotchHUD.csproj" -c Release -r win-x64 --self-contained true -o "$root\obj\session\app" -v q --nologo | Out-Null
$folder = "$root\obj\session\" + $(if ($Scenario -eq 'swift') { 'steamapps\common\Sample Game' } else { 'game' })
dotnet build "$PSScriptRoot\SampleGame" -c Release -o $folder -v q --nologo | Out-Null
New-Item -ItemType Directory -Force $data | Out-Null
$notch = Start-Process "$root\obj\session\app\NotchHUD.exe" -PassThru
Start-Sleep 15
$game = Start-Process "$folder\SampleGame.exe" -ArgumentList "$Seconds $Fps `"$results\truth.json`" $how" -PassThru
Start-Sleep 60
Picture 'playing'
$before = $notch.TotalProcessorTime.TotalSeconds; Start-Sleep 60; $notch.Refresh()
"      NotchHUD takes $([math]::Round(($notch.TotalProcessorTime.TotalSeconds - $before) / 60 * 100, 1)) % of one core while playing, $([math]::Round($notch.PrivateMemorySize64 / 1MB)) MB"
if ($Scenario -ne 'story') { # a benchmark of a minute and a half
    Set-Content "$data\command.txt" 'bench' -NoNewline; Start-Sleep 90
    Set-Content "$data\command.txt" 'bench' -NoNewline
}
Check ($game.WaitForExit(($Seconds + 60) * 1000)) 'the game ends'
Start-Sleep 4
Picture 'after'
Start-Sleep 4
Check (-not $notch.HasExited) 'NotchHUD still runs'
Set-Content "$data\command.txt" 'quit' -NoNewline
[void]$notch.WaitForExit(15000)
Copy-Item "$data\log*.txt", "$data\history.json" $results -ErrorAction SilentlyContinue

$truth = Get-Content "$results\truth.json" -Raw | ConvertFrom-Json
$all = @(Get-Content "$data\history.json" -Raw -Encoding UTF8 | ConvertFrom-Json)
if ($all.Count -eq 1 -and $all[0] -is [array]) { $all = $all[0] }
$s = @($all | Where-Object { $_.Exe -like 'SampleGame*' -and $_.Kind -eq 'session' })
Check ($s.Count -eq 1) "one session in the history, called '$($s[0].Game)'"
$s = $s[0]
"      the game knows:  $($truth.avg) FPS, 1% low $($truth.low1), 0.1% low $($truth.low01), $($truth.stutters) stutters in $($truth.seconds) s, longest $($truth.longest) ms"
"      NotchHUD found:  $([math]::Round($s.Avg, 2)) FPS, 1% low $([math]::Round($s.Low1, 2)), 0.1% low $([math]::Round($s.Low01, 2)), $($s.Stutters) stutters in $($s.Seconds) s"
Check ($truth.avg -ge $Fps * 0.6) "the game is fast enough for this test, $Fps FPS at best"
"      why: $($s.StutterCause) ($([math]::Round($s.StutterLift, 1)) times as often, $($s.StutterShare) %), then $($s.StutterAlso)"
"      $($s.Note)"
Check (Near $s.Avg $truth.avg 2) 'average FPS within 2 %'
Check (Near $s.Low1 $truth.low1 3) '1% low within 3 %'
Check (Near $s.Low01 $truth.low01 5) '0.1% low within 5 %'
Check ([math]::Abs($s.Stutters - $truth.stutters) -le [math]::Max(2, $truth.stutters * 0.1)) 'the same number of stutters'
Check ($s.StutterCause -eq $truth.cause) "and their reason: '$($truth.cause)'"
"      scenes: $($s.Loads) loading ($($s.LoadingSeconds) s), $($s.Cutscenes) cutscenes ($($s.CutsceneSeconds) s), $($s.Freezes) freezes, $($s.MenuSeconds) s of menus"
if ($Scenario -ne 'story') {
    $b = @($all | Where-Object { $_.Kind -eq 'benchmark' })
    Check ($b.Count -eq 1 -and $b[0].Seconds -ge 84 -and $b[0].Seconds -le 93) "one benchmark of a minute and a half, $($b[0].Seconds) s"
    $b = $b[0]; $from = ([DateTimeOffset][datetime]::Parse($b.Start)).ToUnixTimeMilliseconds(); $to = $from + $b.Seconds * 1000
    $t = @(foreach ($line in [IO.File]::ReadLines("$results\truth.csv")) { $v = $line.Split(','); $when = [double]::Parse($v[0], [cultureinfo]::InvariantCulture); if ($when -gt $from -and $when -le $to) { [double]::Parse($v[1], [cultureinfo]::InvariantCulture) } })
    $avg = 1000 / ($t | Measure-Object -Average).Average
    $low = 1000 / ($t | Sort-Object -Descending | Select-Object -First ([math]::Ceiling($t.Count / 100)) | Measure-Object -Average).Average
    "      the benchmark:   $([math]::Round($b.Avg, 2)) FPS, 1% low $([math]::Round($b.Low1, 2)); the game knows $([math]::Round($avg, 2)) and $([math]::Round($low, 2)) for that time"
    Check (Near $b.Avg $avg 2) 'its average within 2 %'
    Check (Near $b.Low1 $low 6) 'its 1% low within 6 %, as one stutter more or less at the edge counts'
}
Check ($s.Loads -eq $truth.loads -and $s.Cutscenes -eq $truth.cutscenes -and $s.Freezes -eq $truth.freezes) "loading screens, cutscenes and freezes: $($truth.loads), $($truth.cutscenes), $($truth.freezes)"
Check ([math]::Abs($s.LoadingSeconds - $truth.loading) -le 3 -and [math]::Abs($s.CutsceneSeconds - $truth.cutscene) -le 3 -and $s.MenuSeconds -eq 0) "and how long: $($truth.loading) and $($truth.cutscene) s"
Check ($s.Note -notmatch 'laggy') 'blocked pings are no bad connection'
Check ((Get-Content "$results\log.txt" -Raw) -notmatch 'like clockwork') 'irregular stutters are not taken for a timer'
if ($truth.cutscene) { $line = @($s.Events | Where-Object { $_ -match 'Cutscene ended' })[0]; Check ($line -match 'at (29|30|31) FPS') "the cutscene ran at 30 FPS: $line" }
Check (@(Get-ChildItem "$data\replays" -Filter *.json.gz -ErrorAction SilentlyContinue).Count -eq 1) 'a recording for stutter replay'
Check ((Get-Content "$results\log.txt" -Raw) -notmatch 'Exception|Unhandled') 'no error in the log'
Check (-not @($s.Events | Where-Object { $_ -match 'spare capacity' }).Count) 'no drive is called worn out that only reports nothing'
$health = @([IO.File]::ReadAllLines("$results\log.txt") | Where-Object { $_ -match ' health: ' })[-1]
if ($health) { $names = @(($health -replace '^.* health: ', '') -split ' \| ' | ForEach-Object { ($_ -split '=')[0] } | Where-Object { $_ -match 'life left' }); Check ($names.Count -eq @($names | Select-Object -Unique).Count) "the life of a drive is listed once ($($names.Count))" }
if ($bad) { throw "$bad checks failed" }
'all passed'
