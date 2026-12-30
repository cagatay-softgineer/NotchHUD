# Builds every release download into .\dist:
#   NotchHUD-<ver>-setup.exe     installer (self-contained, no .NET needed)
#   NotchHUD-<ver>-portable.exe  single self-contained exe
#   NotchHUD-<ver>-win-x64.zip   small zip, needs the .NET 10 Desktop Runtime
# The version comes from <Version> in NotchHUD.csproj.
# The built-in updater picks the download that matches how NotchHUD was installed,
# so every release must include all three with these names.

$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$version = ([xml](Get-Content NotchHUD.csproj)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
if (-not $version) { throw 'No <Version> in NotchHUD.csproj' }
$dist = Join-Path $PSScriptRoot 'dist'
$work = Join-Path $PSScriptRoot 'obj\release'
Remove-Item $dist, $work -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory $dist, $work | Out-Null

function Invoke-Publish([string]$out, [string[]]$extra) {
    dotnet publish -c Release -r win-x64 -o $out @extra | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed ($LASTEXITCODE)" }
}

Write-Host "== NotchHUD ${version}: zip (framework-dependent)"
Invoke-Publish "$work\zip" @('--self-contained', 'false')
Copy-Item LICENSE, README.md "$work\zip"
Compress-Archive -Path "$work\zip\*" -DestinationPath "$dist\NotchHUD-$version-win-x64.zip"

Write-Host "== portable (single file, self-contained)"
Invoke-Publish "$work\portable" @('--self-contained', 'true', '-p:PublishSingleFile=true',
    '-p:IncludeNativeLibrariesForSelfExtract=true', '-p:EnableCompressionInSingleFile=true')
Copy-Item "$work\portable\NotchHUD.exe" "$dist\NotchHUD-$version-portable.exe"

Write-Host "== PawnIO sensor driver (bundled in the installer)"
$pawnUrl = 'https://github.com/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe'
$pawnSha = '1F519A22E47187F70A1379A48CA604981C4FCF694F4E65B734AAA74A9FBA3032'   # same as the winget manifest
$pawn = Join-Path $PSScriptRoot 'installer\redist\PawnIO_setup.exe'
if (-not (Test-Path $pawn) -or (Get-FileHash $pawn -Algorithm SHA256).Hash -ne $pawnSha) {
    New-Item -ItemType Directory -Force (Split-Path $pawn) | Out-Null
    Invoke-WebRequest $pawnUrl -OutFile $pawn -UseBasicParsing
}
if ((Get-FileHash $pawn -Algorithm SHA256).Hash -ne $pawnSha) { throw 'PawnIO_setup.exe hash mismatch' }

Write-Host "== installer (self-contained)"
Invoke-Publish "$work\setup" @('--self-contained', 'true')
$iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe") |
    Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 6 not found (winget install JRSoftware.InnoSetup)' }
# The installer's pictures and theme names, drawn by the program it installs.
$env:__COMPAT_LAYER = 'RunAsInvoker'
$p = Start-Process "$work\setup\NotchHUD.exe" -ArgumentList '--setup-art', "`"$work\art`"", "`"$PSScriptRoot\assets\NotchHUD-256.png`"" -PassThru -Wait
$env:__COMPAT_LAYER = $null
if ($p.ExitCode -ne 0 -or -not (Test-Path "$work\art\themes.iss")) { throw "the installer's pictures were not made ($($p.ExitCode))" }
& $iscc /Q "/DMyVersion=$version" "/DSourceDir=$work\setup" "/DArtDir=$work\art" "/DOutputDir=$dist" installer\NotchHUD.iss
if ($LASTEXITCODE -ne 0) { throw "ISCC failed ($LASTEXITCODE)" }

# What people download has to run: each of the three programs draws a picture of every window, without
# administrator rights and without touching anybody's settings. Any error ends the build.
Write-Host "== trying the finished programs"
Expand-Archive "$dist\NotchHUD-$version-win-x64.zip" "$work\try"
$env:__COMPAT_LAYER = 'RunAsInvoker'
$tries = [ordered]@{ zip = "$work\try\NotchHUD.exe"; portable = "$dist\NotchHUD-$version-portable.exe"; setup = "$work\setup\NotchHUD.exe" }
$running = foreach ($name in $tries.Keys) {
    $p = Start-Process $tries[$name] -ArgumentList '--preview', "`"$work\pictures-$name`"" -PassThru -RedirectStandardError "$work\$name.err"
    $null = $p.Handle # keeps the exit code readable
    [pscustomobject]@{ Name = $name; Process = $p; File = $tries[$name] }
}
$env:__COMPAT_LAYER = $null
foreach ($r in $running) {
    if (-not $r.Process.WaitForExit(180000)) { $r.Process.Kill(); throw "the $($r.Name) program did not finish" }
    $pictures = @(Get-ChildItem "$work\pictures-$($r.Name)" -Filter *.png -ErrorAction SilentlyContinue | Where-Object Length -gt 0).Count
    if ($r.Process.ExitCode -ne 0 -or $pictures -lt 90) { throw "the $($r.Name) program failed ($($r.Process.ExitCode), $pictures pictures): $(Get-Content "$work\$($r.Name).err" -Raw)" }
    $is = (Get-Item $r.File).VersionInfo.ProductVersion
    if (-not $is.StartsWith($version)) { throw "the $($r.Name) program says it is version $is" }
    '{0,-10} {1} pictures, version {2}' -f $r.Name, $pictures, $is
}

Get-ChildItem $dist | ForEach-Object { '{0,-36} {1,7:N1} MB' -f $_.Name, ($_.Length / 1MB) }
