# Runs the Windows development build through garage, race, results and restart; saves screenshots.
# -Quality 0|1|2|3 forces a graphics level, to compare them; runs at different levels can go side by side.
param([ValidatePattern('^[\w-]+$')][string]$Folder = 'Windows', [ValidateRange(-1, 3)][int]$Quality = -1, [int]$Width = 1280, [int]$Height = 720)
. "$PSScriptRoot\common.ps1"
$exe = Join-Path $Project "Builds\$Folder\REVKORA.exe"
if (-not (Test-Path $exe)) { throw 'Build first: tools/windows/build.ps1 -Target Windows' }
$out = Join-Path $Artifacts ($Quality -ge 0 ? "smoke-q$Quality" : 'smoke')
New-Item -ItemType Directory -Force $out | Out-Null
if (Test-Path "$out\result.txt") { Remove-Item "$out\result.txt" }
$level = $Quality -ge 0 ? @('-rvkQuality', "$Quality") : @()
$p = Start-Process $exe -ArgumentList (@('-rvkSmoke', "`"$out`"", '-screen-fullscreen', '0', '-screen-width', "$Width", '-screen-height', "$Height", '-logFile', "`"$out\player.log`"") + $level) -PassThru
$null = $p.Handle
if (-not $p.WaitForExit(200000)) { $p.Kill(); throw "Smoke run timed out. Log: $out\player.log" }
if (Test-Path "$out\result.txt") { Get-Content "$out\result.txt" }
Write-Host "smoke exit=$($p.ExitCode) output=$out"
exit $p.ExitCode
