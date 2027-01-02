# Runs Unity tests and prints the totals from the NUnit report.
param([ValidateSet('EditMode', 'PlayMode', 'All')][string]$Mode = 'All')
. "$PSScriptRoot\common.ps1"
$failed = $false
foreach ($m in ($Mode -eq 'All' ? @('EditMode', 'PlayMode') : @($Mode))) {
    $xml = Join-Path $Artifacts "tests-$m.xml"
    if (Test-Path $xml) { Remove-Item $xml }
    $code = Invoke-Unity "tests-$m" @('-runTests', '-testPlatform', $m, '-testResults', "`"$xml`"") 15
    if (-not (Test-Path $xml)) { Write-Host "$m produced no report"; $failed = $true; continue }
    $run = ([xml](Get-Content $xml -Raw)).'test-run'
    Write-Host "$m total=$($run.total) passed=$($run.passed) failed=$($run.failed) skipped=$($run.skipped)"
    foreach ($t in $run.SelectNodes('//test-case[@result="Failed"]')) { Write-Host "  FAIL $($t.fullname): $($t.failure.message.InnerText.Trim())" }
    if ($code -ne 0 -or [int]$run.total -eq 0) { $failed = $true }
}
exit [int]$failed
