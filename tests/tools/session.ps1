# Plays the sample game full screen for some minutes while NotchHUD runs with administrator rights, and compares what
# NotchHUD writes into its history with what the game knows about itself.
param([int]$Seconds = 345, [int]$Fps = 60)
$ErrorActionPreference = 'Stop'
if (-not $env:GITHUB_ACTIONS) { throw 'only for the machines of GitHub: it fills the screen, and the session would go into the history' }
$root = Split-Path (Split-Path $PSScriptRoot); $data = "$env:LOCALAPPDATA\NotchHUD"; $results = "$root\results"
New-Item -ItemType Directory -Force $results | Out-Null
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
dotnet build "$PSScriptRoot\SampleGame" -c Release -o "$root\obj\session\game" -v q --nologo | Out-Null
New-Item -ItemType Directory -Force $data | Out-Null
$notch = Start-Process "$root\obj\session\app\NotchHUD.exe" -PassThru
Start-Sleep 15
$game = Start-Process "$root\obj\session\game\SampleGame.exe" -ArgumentList $Seconds, $Fps, "`"$results\truth.json`"" -PassThru
Start-Sleep 60
Picture 'playing'
$before = $notch.TotalProcessorTime.TotalSeconds; Start-Sleep 60; $notch.Refresh()
"      NotchHUD takes $([math]::Round(($notch.TotalProcessorTime.TotalSeconds - $before) / 60 * 100, 1)) % of one core while playing, $([math]::Round($notch.PrivateMemorySize64 / 1MB)) MB"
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
$s = @($all | Where-Object { $_.Exe -like 'SampleGame*' })
Check ($s.Count -eq 1) "one session in the history, called '$($s[0].Game)'"
$s = $s[0]
"      the game knows:  $($truth.avg) FPS, 1% low $($truth.low1), 0.1% low $($truth.low01), $($truth.stutters) stutters in $($truth.seconds) s, longest $($truth.longest) ms"
"      NotchHUD found:  $([math]::Round($s.Avg, 2)) FPS, 1% low $([math]::Round($s.Low1, 2)), 0.1% low $([math]::Round($s.Low01, 2)), $($s.Stutters) stutters in $($s.Seconds) s"
"      why: $($s.StutterCause) ($([math]::Round($s.StutterLift, 1)) times as often, $($s.StutterShare) %), then $($s.StutterAlso)"
"      $($s.Note)"
Check (Near $s.Avg $truth.avg 2) 'average FPS within 2 %'
Check (Near $s.Low1 $truth.low1 3) '1% low within 3 %'
Check (Near $s.Low01 $truth.low01 5) '0.1% low within 5 %'
Check ([math]::Abs($s.Stutters - $truth.stutters) -le [math]::Max(2, $truth.stutters * 0.1)) 'the same number of stutters'
if ($truth.compiles) { Check ($s.StutterCause -eq 'compiling shaders') 'and their reason: the game compiles shaders' }
Check ($s.Note -notmatch 'laggy') 'blocked pings are no bad connection'
Check ((Get-Content "$results\log.txt" -Raw) -notmatch 'like clockwork') 'irregular stutters are not taken for a timer'
Check (@(Get-ChildItem "$data\replays" -Filter *.json.gz -ErrorAction SilentlyContinue).Count -eq 1) 'a recording for stutter replay'
Check ((Get-Content "$results\log.txt" -Raw) -notmatch 'Exception|Unhandled') 'no error in the log'
if ($bad) { throw "$bad checks failed" }
'all passed'
