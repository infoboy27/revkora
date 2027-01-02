# Regenerates the Kairo C1 FBX and textures (approved design V1.0) and six review renders with Blender.
. "$PSScriptRoot\common.ps1"
New-Item -ItemType Directory -Force $Artifacts | Out-Null
exit (Invoke-BlenderScript 'build_kairo_c1.py' @("$Project\Assets\_REVKORA\Art\Vehicles\KairoC1\rvk_vehicle_kairo_c1.fbx",
    '--textures', "$Project\Assets\_REVKORA\Art\Vehicles\KairoC1", '--preview', "$Artifacts\kairo_c1", '--report', "$Artifacts\kairo_c1.json"))
