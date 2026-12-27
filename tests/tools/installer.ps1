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

$p = Start-Process "$app\NotchHUD.exe" -PassThru
Start-Sleep 45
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

# An update: the setup asks the running one to quit, replaces it, and the script starts it again.
Install
Check $p.HasExited 'the setup ended the running one'
Check ((Log) -notmatch 'Unhandled') 'and it ended in order'
$p = Start-Process "$app\NotchHUD.exe" -PassThru
Start-Sleep 12
Check (-not $p.HasExited) 'it runs again'
Set-Content "$data\command.txt" 'quit' -NoNewline
Check ($p.WaitForExit(15000)) 'it quits when told to'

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
