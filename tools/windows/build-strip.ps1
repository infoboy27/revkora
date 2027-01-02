# Regenerates the night strip modules and bakes their lighting with Blender. Then run setup-project.ps1 -Regenerate.
# -Device HIP (AMD), OPTIX or CUDA (NVIDIA) bakes on the graphics card in about one minute; the default is the processor.
param([ValidateSet("", "HIP", "CUDA", "OPTIX", "ONEAPI")][string]$Device = "")
. "$PSScriptRoot\common.ps1"
$out = "$Project\Assets\_REVKORA\Art\Strip"
New-Item -ItemType Directory -Force $out, $Artifacts | Out-Null
$gpu = if ($Device) { @("--gpu", $Device) } else { @() }
exit (Invoke-BlenderScript 'build_strip.py' (@("$out\rvk_strip_kit.fbx", '--textures', $out, '--preview', "$Artifacts\strip.png") + $gpu))
