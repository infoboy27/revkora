# Reports the development environment. Read-only; exits 1 if something required is missing.
. "$PSScriptRoot\common.ps1"
$failed = $false
function Check($Name, [scriptblock]$Probe, [bool]$Required = $true) {
    try { $v = & $Probe; if (-not $v) { throw 'not found' }; "{0,-16} OK       {1}" -f $Name, ($v | Select-Object -First 1) }
    catch { if ($Required) { $script:failed = $true }; "{0,-16} {1} {2}" -f $Name, ($Required ? 'MISSING ' : 'optional'), $_.Exception.Message }
}
Check 'Unity' { Find-Unity }
# A damaged disk once produced an install that reported OK but crashed on start.
Check 'Unity signature' { $s = (Get-AuthenticodeSignature (Find-Unity)).Status; if ($s -ne 'Valid') { throw "signature is $s; reinstall" }; $s }
Check 'Disk errors' {
    $n = @(Get-WinEvent -FilterHashtable @{ LogName = 'System'; ProviderName = 'disk'; Id = 7; StartTime = (Get-Date).AddDays(-30) } -ErrorAction Ignore)
    if ($n.Count) { throw "$($n.Count) bad-block events in 30 days; latest: $($n[0].Message)" }; 'none in 30 days'
} $false
foreach ($m in 'AndroidPlayer', 'iOSSupport', 'WindowsStandaloneSupport') {
    Check $m { $p = Join-Path (Split-Path (Find-Unity)) "Data\PlaybackEngines\$m"; if (Test-Path $p) { $p } } ($m -ne 'iOSSupport')
}
foreach ($d in 'SDK', 'NDK', 'OpenJDK') {
    Check "Android $d" { $p = Join-Path (Split-Path (Find-Unity)) "Data\PlaybackEngines\AndroidPlayer\$d"; if (Test-Path $p) { $p } }
}
Check 'Project version' {
    $v = Get-Content "$Project\ProjectSettings\ProjectVersion.txt" -TotalCount 1
    if ($v -ne "m_EditorVersion: $($Toolchain.unity)") { throw "project pins '$v'" }; $v
}
Check 'Blender' { & (Find-Blender) --version }
Check 'Git' { git --version }
Check 'Git LFS' { git lfs version }
Check 'Python' { python --version } $false
Check 'GitHub CLI' { gh --version } $false
Check 'Go (backend)' { go version } $false
Check '.NET SDK' { dotnet --list-sdks } $false
Check 'Docker' { docker --version } $false
exit [int]$failed
