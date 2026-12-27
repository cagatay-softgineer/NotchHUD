# The whole life of an installation, on a machine of GitHub: installs the built setup, starts NotchHUD with administrator
# rights, looks at what it says in its log, quits it, runs the setup over it once more as an update does, and uninstalls it.
$ErrorActionPreference = 'Stop'
if (-not $env:GITHUB_ACTIONS) { throw 'only for the machines of GitHub: it installs and removes NotchHUD' }
$root = Split-Path (Split-Path $PSScriptRoot)
$setup = @(Get-ChildItem "$root\dist\NotchHUD-*-setup.exe")[0].FullName
$version = [regex]::Match((Split-Path $setup -Leaf), '\d+\.\d+\.\d+').Value
$app = "$env:ProgramFiles\NotchHUD"; $data = "$env:LOCALAPPDATA\NotchHUD"; $results = "$root\results"
New-Item -ItemType Directory -Force $results | Out-Null
$bad = 0
function Check([bool]$ok, [string]$what) { if ($ok) { "ok    $what" } else { "FAIL  $what"; $script:bad++ } }
function Install { $p = Start-Process $setup -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/TASKS=autostart' -Wait -PassThru; Check ($p.ExitCode -eq 0) "setup ends with $($p.ExitCode)" }
function Log { if (Test-Path "$data\log.txt") { Get-Content "$data\log.txt" -Raw -Encoding UTF8 } else { '' } }

Install
Check ((Get-Item "$app\NotchHUD.exe").VersionInfo.ProductVersion.StartsWith($version)) "version $version is installed"
$task = cmd /c 'schtasks /Query /TN NotchHUD /XML 2>nul' | Out-String
Check ($task -match 'HighestAvailable' -and $task -match 'NotchHUD.exe') 'it starts with Windows, with administrator rights'

Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Set-DisplayResolution -Width 1920 -Height 1080 -Force
function Picture([string]$name) { # what somebody new gets to see
    $b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $i = New-Object System.Drawing.Bitmap $b.Width, $b.Height; $g = [System.Drawing.Graphics]::FromImage($i)
    $g.CopyFromScreen(0, 0, 0, 0, $i.Size); $i.Save("$results\$name.png"); $g.Dispose(); $i.Dispose()
}
(New-Object -ComObject Shell.Application).MinimizeAll(); Start-Sleep 2
$p = Start-Process "$app\NotchHUD.exe" -PassThru
Start-Sleep 2; Picture 'first-02s'; Start-Sleep 3; Picture 'first-05s'; Start-Sleep 9; Picture 'first-14s'; Start-Sleep 4; Picture 'first-18s'; Start-Sleep 12; Picture 'first-30s'; Start-Sleep 15; Picture 'first-45s'
foreach ($w in 'panel', 'settings', 'history', 'problems', 'cockpit') { Set-Content "$data\command.txt" $w -NoNewline; Start-Sleep 5; Picture "new-$w"; Set-Content "$data\command.txt" $w -NoNewline; Start-Sleep 3 }
Check (-not $p.HasExited) 'it runs'
$log = Log
Check ($log -match 'NotchHUD started') 'it writes its log'
Check ($log -notmatch 'ETW start failed|ETW loop failed') 'frame times can be read'
Check ($log -notmatch 'Sensor init failed') 'the sensors open'
Check ($log -notmatch 'Unhandled|Exception') 'no error'
$frames = [regex]::Matches($log, 'events=(\d+)') | ForEach-Object { [int]$_.Groups[1].Value } | Measure-Object -Maximum
"      frames seen from all programs: $($frames.Maximum)"
$p.Refresh(); "      memory $([math]::Round($p.PrivateMemorySize64 / 1MB)) MB, processor $([math]::Round($p.TotalProcessorTime.TotalSeconds, 1)) s in 45 s"
Check (Test-Path "$data\config.json") 'it saves its settings'
Check ((Get-Content "$data\config.json" -Raw | ConvertFrom-Json).Welcomed) 'it has greeted, and knows it'

# An update: the setup asks the running one to quit, replaces it, and the script starts it again.
Install
Check $p.HasExited 'the setup ended the running one'
Check ((Log) -notmatch 'Unhandled') 'and it ended in order'
$p = Start-Process "$app\NotchHUD.exe" -PassThru
Start-Sleep 12
Check (-not $p.HasExited) 'it runs again'
Set-Content "$data\command.txt" 'quit' -NoNewline
Check ($p.WaitForExit(15000)) 'it quits when told to'

# The updater, from the search on GitHub to the start of the new version: this very code, but calling itself 3.0.0.
$latest = (Invoke-RestMethod 'https://api.github.com/repos/cagatay-softgineer/NotchHUD/releases/latest' -Headers @{ Authorization = "Bearer $env:GH_TOKEN" }).tag_name
dotnet publish "$root\NotchHUD.csproj" -c Release -r win-x64 --self-contained true -p:Version=3.0.0 -o "$root\obj\old" -v q --nologo | Out-Null
Copy-Item "$root\obj\old\*" $app -Recurse -Force
Check ((Get-Item "$app\NotchHUD.exe").VersionInfo.ProductVersion.StartsWith('3.0.0')) "a copy that calls itself 3.0.0, to be updated to $latest"
function Version { (Get-Item "$app\NotchHUD.exe").VersionInfo.ProductVersion }
$p = Start-Process "$app\NotchHUD.exe" -PassThru
Start-Sleep 8
Set-Content "$data\command.txt" 'update' -NoNewline # looks for one
for ($i = 0; $i -lt 40 -and (Log) -notmatch "update: $latest available"; $i++) { Start-Sleep 1 }
# The machines of GitHub share their addresses, and GitHub answers only so many questions from one. Then there is nothing to try.
$asked = (Log) -match "update: $latest available" -or (Log) -notmatch 'rate limit exceeded'
if (-not $asked) {
    '::warning::THE UPDATE WAS NOT TRIED: GitHub allows this address no more requests for now'
    Check ((Log) -match 'Could not look for updates: GitHub allows no more requests') 'NotchHUD says why it cannot look for updates'
} else {
Check ((Log) -match "update: $latest available") 'it finds the new version'
Set-Content "$data\command.txt" 'update' -NoNewline # takes it
Check ($p.WaitForExit(120000)) 'it downloads it, checks it and ends'
$safe = $false
for ($i = 0; $i -lt 90; $i++) {
    if (Test-Path "$env:ProgramData\NotchHUD\update\install.ps1") { $safe = $true }
    if ((Version).StartsWith($latest.TrimStart('v')) -and (Get-Process NotchHUD -ErrorAction SilentlyContinue)) { break }
    Start-Sleep 1
}
Check $safe 'the new files waited where only administrators can write'
Check ((Version).StartsWith($latest.TrimStart('v'))) "version $(Version) is in place"
Start-Sleep 15
Check ($null -ne (Get-Process NotchHUD -ErrorAction SilentlyContinue)) 'and it runs'
Copy-Item "$env:ProgramData\NotchHUD\update\install.log" $results -ErrorAction SilentlyContinue
}
Set-Content "$data\command.txt" 'quit' -NoNewline
Start-Sleep 6

Copy-Item "$data\log*.txt" $results -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force "$env:ProgramData\NotchHUD\update" | Out-Null
$u = Start-Process "$app\unins000.exe" -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART' -Wait -PassThru
Start-Sleep 5
Check ($u.ExitCode -eq 0 -and -not (Test-Path "$app\NotchHUD.exe")) 'it can be uninstalled'
cmd /c 'schtasks /Query /TN NotchHUD >nul 2>nul' # through cmd: a message on the error stream would end this script
Check ($LASTEXITCODE -ne 0) 'the start-up task is gone'
Check (-not (Test-Path "$env:ProgramData\NotchHUD")) 'the folder of updates is gone'
Check (Test-Path "$data\config.json") 'the settings stay'
if ($bad) { throw "$bad checks failed" }
'all passed'
exit 0
