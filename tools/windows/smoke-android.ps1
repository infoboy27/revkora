# Installs the development APK on the connected phone, runs garage, race and results, and pulls the measurements.
# -Quality 0|1|2 forces Low, Medium or High. -SkipInstall reuses the installed build.
param([ValidateRange(-1, 2)][int]$Quality = -1, [switch]$SkipInstall)
. "$PSScriptRoot\common.ps1"
$adb = Join-Path (Split-Path (Find-Unity)) 'Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe'
if ((& $adb get-state 2>$null) -ne 'device') { throw 'No authorized phone. Enable USB debugging and accept the prompt.' }
$id = 'com.revkora.prototype'
$remote = "/sdcard/Android/data/$id/files/smoke"
if (-not $SkipInstall) {
    & $adb install -r (Join-Path $Project 'Builds\Android\REVKORA-dev.apk')
    if ($LASTEXITCODE) { throw 'Install failed' }
}
$out = Join-Path $Artifacts "smoke-android$($Quality -ge 0 ? "-q$Quality" : '')"
New-Item -ItemType Directory -Force $out | Out-Null
Get-ChildItem $out -File | Remove-Item
& $adb shell am force-stop $id
& $adb shell rm -f "$remote/result.txt"
& $adb logcat -c
$activity = (& $adb shell cmd package resolve-activity --brief $id | Select-Object -Last 1).Trim()
$extra = @('--es', 'rvkSmoke', '1')
if ($Quality -ge 0) { $extra += @('--es', 'rvkQuality', "$Quality") }
& $adb shell am start -n $activity @extra | Out-Null
$limit = (Get-Date).AddSeconds(120)
do { Start-Sleep 2; $result = & $adb shell cat "$remote/result.txt" 2>$null } until ($result -match '^ok=' -or (Get-Date) -gt $limit)
& $adb logcat -d -s Unity AndroidRuntime DEBUG > "$out\logcat.txt"
& $adb pull "$remote/." $out 2>&1 | Out-Null
if ($result -notmatch '^ok=') { throw "No result from the phone. Log: $out\logcat.txt" }
Write-Host $result
exit ($result -match '^ok=True' ? 0 : 1)
