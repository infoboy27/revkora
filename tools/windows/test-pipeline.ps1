# Exercises the Blender pipeline: good FBX/OBJ/GLB must pass, broken fixtures must be rejected.
. "$PSScriptRoot\common.ps1"
$dir = Join-Path $Artifacts 'fixtures'
$blender = Find-Blender
& $blender --background --factory-startup --python-exit-code 1 --python "$RepoRoot\tools\blender\make_fixtures.py" -- "$Project\Assets\_REVKORA\Art\Vehicles\KairoC1\rvk_vehicle_kairo_c1.fbx" $dir | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'fixtures failed' }
$cases = @(
    @{ File = 'good.obj'; Exit = 1; Args = @() }, @{ File = 'good.obj'; Exit = 0; Args = @('--center-wheel-pivots') }, @{ File = 'good.glb'; Exit = 0; Args = @('--lods', '--export', "$dir\out.fbx") },
    @{ File = 'bad_normals.glb'; Exit = 1; Args = @() },
    @{ File = 'bad_normals.glb'; Exit = 0; Args = @('--recalc-normals') }, @{ File = 'bad_scale.glb'; Exit = 1; Args = @() },
    @{ File = 'bad_scale.glb'; Exit = 0; Args = @('--scale', '0.01') })
$script = "$RepoRoot\tools\blender\process_asset.py"
$i = 0
$jobs = foreach ($c in $cases) {
    $i++
    $a = @('--background', '--factory-startup', '--python-exit-code', '1', '--python', "`"$script`"", '--', "`"$dir\$($c.File)`"") + $c.Args
    $p = Start-Process $blender -ArgumentList $a -PassThru -WindowStyle Hidden -RedirectStandardOutput "$dir\case$i.log" -RedirectStandardError "$dir\case$i.err"
    $null = $p.Handle
    @{ P = $p; C = $c; Log = "$dir\case$i.log" }
}
$bad = 0
foreach ($j in $jobs) {
    if (-not $j.P.WaitForExit(60000)) { $j.P.Kill(); $bad++; continue }
    $ok = $j.P.ExitCode -eq $j.C.Exit
    if (-not $ok) { $bad++ }
    "{0} {1} {2} exit={3} expected={4}" -f ($ok ? 'PASS' : 'FAIL'), $j.C.File, ($j.C.Args -join ' '), $j.P.ExitCode, $j.C.Exit
    if (-not $ok) { Get-Content $j.Log -Tail 25 }
}
exit [int]($bad -gt 0)
