# Regenerates the workshop mesh and bakes its lighting with Blender. Then run setup-project.ps1 -Regenerate.
# -Device HIP (AMD), OPTIX or CUDA (NVIDIA) bakes on the graphics card in about one minute; the default is the processor.
param([ValidateSet("", "HIP", "CUDA", "OPTIX", "ONEAPI")][string]$Device = "")
. "$PSScriptRoot\common.ps1"
$out = "$Project\Assets\_REVKORA\Art\Garage"
New-Item -ItemType Directory -Force $out, $Artifacts | Out-Null
$gpu = if ($Device) { @("--gpu", $Device) } else { @() }
exit (Invoke-BlenderScript 'build_garage.py' (@("$out\rvk_garage_workshop.fbx", '--textures', $out, '--preview', "$Artifacts\garage.png") + $gpu))
