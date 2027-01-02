# Installs the development APK on the connected phone, runs garage, race and results, and pulls the measurements.
# -Quality 0|1|2|3 forces Low, Medium, High or Ultra. -RenderScale 0.5 tells a busy GPU from display waits. -SkipInstall reuses the installed build.
# -SoakMinutes N repeats garage and race for N minutes and samples battery temperature and memory every minute.
param([ValidateRange(-1, 3)][int]$Quality = -1, [ValidateRange(0, 2)][double]$RenderScale = 0, [switch]$SkipInstall, [ValidateRange(0, 120)][int]$SoakMinutes = 0)
. "$PSScriptRoot\common.ps1"
$adb = Join-Path (Split-Path (Find-Unity)) 'Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe'
if ((& $adb get-state 2>$null) -ne 'device') { throw 'No authorized phone. Enable USB debugging and accept the prompt.' }
$id = 'com.revkora.prototype'
$remote = "/sdcard/Android/data/$id/files/smoke"
if (-not $SkipInstall) {
    & $adb install -r (Join-Path $Project 'Builds\Android\REVKORA-dev.apk')
    if ($LASTEXITCODE) { throw 'Install failed' }
}
$out = Join-Path $Artifacts "$($SoakMinutes ? 'soak' : 'smoke')-android$($Quality -ge 0 ? "-q$Quality" : '')$($RenderScale ? "-s$RenderScale" : '')"
New-Item -ItemType Directory -Force $out | Out-Null
Get-ChildItem $out -File | Remove-Item
& $adb shell am force-stop $id
& $adb shell rm -f "$remote/result.txt"
& $adb logcat -c
$activity = (& $adb shell cmd package resolve-activity --brief $id | Select-Object -Last 1).Trim()
$extra = @('--es', 'rvkSmoke', '1')
if ($Quality -ge 0) { $extra += @('--es', 'rvkQuality', "$Quality") }
if ($RenderScale) { $extra += @('--es', 'rvkScale', [string]::Format([cultureinfo]::InvariantCulture, '{0}', $RenderScale)) }
if ($SoakMinutes) { $extra += @('--es', 'rvkSoak', "$SoakMinutes") }
& $adb shell am start -n $activity @extra | Out-Null
$limit = (Get-Date).AddSeconds(260 + 60 * $SoakMinutes)
if ($SoakMinutes) {
    'minute,batteryC,level,pssMB' | Set-Content "$out\device.csv"
    $begin = Get-Date
    while (((Get-Date) - $begin).TotalMinutes -lt $SoakMinutes) {
        $battery = (& $adb shell dumpsys battery) -join "`n"
        $pss = ((& $adb shell dumpsys meminfo $id) -join "`n") -match 'TOTAL\s+(\d+)' ? [int]$Matches[1] / 1024 : 0
        $level = $battery -match 'level: (\d+)' ? $Matches[1] : ''
        $heat = $battery -match 'temperature: (\d+)' ? [int]$Matches[1] / 10 : 0
        [string]::Format([cultureinfo]::InvariantCulture, '{0:0.0},{1:0.0},{2},{3:0}', ((Get-Date) - $begin).TotalMinutes, $heat, $level, $pss) | Add-Content "$out\device.csv"
        Start-Sleep 60
        if (-not (& $adb shell pidof $id)) { break }
    }
}
do { Start-Sleep 2; $result = & $adb shell cat "$remote/result.txt" 2>$null } until ($result -match '^ok=' -or (Get-Date) -gt $limit)
& $adb logcat -d -s Unity AndroidRuntime DEBUG > "$out\logcat.txt"
& $adb pull "$remote/." $out 2>&1 | Out-Null
if ($result -notmatch '^ok=') { throw "No result from the phone. Log: $out\logcat.txt" }
Write-Host $result
exit ($result -match '^ok=True' ? 0 : 1)
