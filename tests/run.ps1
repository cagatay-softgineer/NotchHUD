<#
Builds the app with its tests and runs every suite, four at a time.

  powershell -ExecutionPolicy Bypass -File tests/run.ps1            everything that needs no internet
  … -Only learn,fix                                                 some suites
  … -Online                                                         also the one that asks the public comparison server
  … -Java C:\jre17\bin\java.exe,C:\jre21\bin\java.exe               more versions of Java to measure (default: the one in PATH)
  … -Real C:\copy                                                   a copy of a real data folder (config.json, history.json) instead of the made-up one
  … -Minutes 12                                                     how long a suite may take, for slow PCs
  … -Tape C:\copy\20270101-200000.json.gz                           a recording made by version 3.0 or 3.1 with Java 17 or newer
#>
param([string[]]$Only, [switch]$Online, [string[]]$Java, [string]$Real, [string]$Tape, [int]$Minutes = 5)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$out = Join-Path $env:TEMP 'NotchHUD-tests\logs'
New-Item -ItemType Directory -Force $out | Out-Null
$split = { param($list) @($list | ForEach-Object { $_ -split ',' } | Where-Object { $_ }) } # "a,b" arrives as one text from other shells
$Only = & $split $Only; $Java = & $split $Java
if (-not $Java) { $found = Get-Command java.exe -ErrorAction SilentlyContinue; if ($found) { $Java = @($found.Source) } }
if (-not $Real) { $Real = Join-Path $PSScriptRoot 'data' }

Write-Host 'building'
dotnet build (Join-Path $PSScriptRoot 'NotchHUD.Tests.csproj') -c Release -v q --nologo | Where-Object { $_ -match 'error' } | Sort-Object -Unique
if ($LASTEXITCODE -ne 0) { exit 1 }
$exe = Join-Path $PSScriptRoot 'bin\Release\net10.0-windows\win-x64\NotchHUD.Tests.exe'

# The long ones first, so that nothing long is left for the end.
$suites = [ordered]@{
    game1 = @($root, '1/3'); game2 = @($root, '2/3'); game3 = @($root, '3/3'); combo = @(); three = @($root); fix = @($root); improve = @((Join-Path $root 'server\notchhud_server.py'), (Join-Path $out 'improve.db'), $out)
    link = @(); lyrics = @(); music = @(); learn = @(); play = @(); first = @(); low = @(); sane = @($root); new = @(); apply = @(); friend = @(); dress = @(); fit = @(); fit2 = @('64'); update = @(); share = @($out); tests = @((Join-Path $root 'hardware.json'), $Real)
}
if ($Online) { $suites.patch = @('https://notchhud.dreamywizards.com'); $suites.lyrics = @('online') }
if ($Java) { $suites.replay = @($Java[-1]); $suites.java = @((Join-Path $PSScriptRoot 'data'), $(if ($Tape) { $Tape } else { '-' })) + $Java }
else { $suites.replay = @(); Write-Host 'no Java found: its pauses are not measured (-Java)' }
$suites.cause = @(); $suites.words = @(); $suites.cost = @("20")
if ($Only) { foreach ($n in @($suites.Keys)) { if ($Only -notcontains $n -and $Only -notcontains $n.TrimEnd('1', '2', '3')) { $suites.Remove($n) } } }

$todo = New-Object System.Collections.Queue; $suites.Keys | ForEach-Object { $todo.Enqueue($_) }
$running = @(); $failed = @(); $alone = 'java', 'replay', 'cause', 'cost' # these measure time
$python = Start-Process python -ArgumentList '-m unittest test_server' -WorkingDirectory (Join-Path $root 'server') -NoNewWindow -PassThru -RedirectStandardError (Join-Path $out 'server.log') -RedirectStandardOutput (Join-Path $out 'server.out')
$null = $python.Handle
function Quote($a) { '"' + $a + '"' }
while ($todo.Count -or $running) {
    while ($todo.Count -and $running.Count -lt 4 -and -not ($running | Where-Object { $alone -contains $_.Name }) -and -not ($alone -contains $todo.Peek() -and $running)) {
        $n = $todo.Dequeue()
        $p = Start-Process $exe -ArgumentList (@($n) + @($suites[$n] | ForEach-Object { Quote $_ })) -NoNewWindow -PassThru -RedirectStandardOutput (Join-Path $out "$n.log") -RedirectStandardError (Join-Path $out "$n.err")
        $null = $p.Handle # keeps the exit code readable
        $running += [pscustomobject]@{ Name = $n; Process = $p; Start = Get-Date }
    }
    Start-Sleep -Milliseconds 200
    foreach ($r in @($running | Where-Object { $_.Process.HasExited -or ((Get-Date) - $_.Start).TotalMinutes -gt $Minutes })) {
        $running = @($running | Where-Object { $_ -ne $r })
        $late = -not $r.Process.HasExited; if ($late) { $r.Process.Kill() }
        $last = Get-Content (Join-Path $out "$($r.Name).log") -Tail 1 -Encoding UTF8
        $ok = -not $late -and $r.Process.ExitCode -eq 0
        if (-not $ok) { $failed += $r.Name }
        $what = if ($ok) { @() } else { @(Get-Content (Join-Path $out "$($r.Name).log") -Encoding UTF8 | Where-Object { $_ -match '^FAIL' } | Select-Object -First 15) + @(Get-Content (Join-Path $out "$($r.Name).log") -Encoding UTF8 -Tail 4) + @(Get-Content (Join-Path $out "$($r.Name).err") -TotalCount 12) }
        Write-Host ('{0,-8} {1,-6} {2,4:0} s   {3}' -f $r.Name, $(if ($ok) { 'ok' } else { 'FAILED' }), ((Get-Date) - $r.Start).TotalSeconds, $last)
        $what | ForEach-Object { Write-Host "         $_" }
    }
}
$python.WaitForExit()
if ($python.ExitCode -ne 0) { $failed += 'server' }
Write-Host ('{0,-8} {1}' -f 'server', $(if ($python.ExitCode -eq 0) { 'ok' } else { 'FAILED' }))
if ($failed) { Write-Host "failed: $($failed -join ', ')   logs: $out"; exit 1 }
Write-Host 'all passed'
