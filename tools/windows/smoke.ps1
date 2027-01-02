# Runs the Windows development build through garage, race, results and restart; saves screenshots.
param([ValidatePattern('^[\w-]+$')][string]$Folder = 'Windows')
. "$PSScriptRoot\common.ps1"
$exe = Join-Path $Project "Builds\$Folder\REVKORA.exe"
if (-not (Test-Path $exe)) { throw 'Build first: tools/windows/build.ps1 -Target Windows' }
$out = Join-Path $Artifacts 'smoke'
New-Item -ItemType Directory -Force $out | Out-Null
if (Test-Path "$out\result.txt") { Remove-Item "$out\result.txt" }
$p = Start-Process $exe -ArgumentList '-rvkSmoke', "`"$out`"", '-screen-fullscreen', '0', '-screen-width', '1280', '-screen-height', '720', '-logFile', "`"$out\player.log`"" -PassThru
$null = $p.Handle
if (-not $p.WaitForExit(200000)) { $p.Kill(); throw "Smoke run timed out. Log: $out\player.log" }
if (Test-Path "$out\result.txt") { Get-Content "$out\result.txt" }
Write-Host "smoke exit=$($p.ExitCode) output=$out"
exit $p.ExitCode
