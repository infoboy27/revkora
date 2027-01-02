# Regenerates the Kairo C1 graybox FBX with Blender.
. "$PSScriptRoot\common.ps1"
New-Item -ItemType Directory -Force $Artifacts | Out-Null
exit (Invoke-BlenderScript 'build_kairo_c1.py' @("$Project\Assets\_REVKORA\Art\Vehicles\KairoC1\rvk_vehicle_kairo_c1.fbx",
    '--preview', "$Artifacts\kairo_c1.png", '--report', "$Artifacts\kairo_c1.json"))
