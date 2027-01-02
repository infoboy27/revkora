# Regenerates the shared wheel styles, the car FBX files, textures and six review renders per car with Blender. Cars live in tools/blender/cars.
param([ValidateSet('kairo_c1', 'kairo_r6', 'vektor_aster')][string[]]$Car = @('kairo_c1', 'kairo_r6', 'vektor_aster'))
. "$PSScriptRoot\common.ps1"
New-Item -ItemType Directory -Force $Artifacts | Out-Null
$folders = @{ kairo_c1 = 'KairoC1'; kairo_r6 = 'KairoR6'; vektor_aster = 'VektorAster' }
$failed = 0
foreach ($c in $Car) {
    $art = "$Project\Assets\_REVKORA\Art\Vehicles\$($folders[$c])"
    New-Item -ItemType Directory -Force $art | Out-Null
    if ((Invoke-BlenderScript 'build_car.py' @("$art\rvk_vehicle_$c.fbx", '--car', $c, '--textures', $art,
        '--preview', "$Artifacts\$c", '--report', "$Artifacts\$c.json")) -ne 0) { $failed = 1 }
}
$wheels = "$Project\Assets\_REVKORA\Art\Vehicles\Wheels"
New-Item -ItemType Directory -Force $wheels | Out-Null
if ((Invoke-BlenderScript 'build_car.py' @("$wheels\rvk_wheels.fbx", '--wheels')) -ne 0) { $failed = 1 }
exit $failed
