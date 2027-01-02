# Validates FBX/OBJ/GLB files; with no path, validates every vehicle FBX in the project.
# Extra process_asset.py options go last, e.g. -Path car.glb -Options '--export','out.fbx','--lods'
param([string[]]$Path, [ValidateSet('hero', 'rival', 'prop')][string]$Kind = 'hero', [string[]]$Options = @())
. "$PSScriptRoot\common.ps1"
if (-not $Path) { $Path = (Get-ChildItem "$Project\Assets\_REVKORA\Art\Vehicles" -Recurse -Filter *.fbx).FullName }
if (-not $Path) { throw 'No assets to validate.' }
$bad = 0
foreach ($p in $Path) { if ((Invoke-BlenderScript 'process_asset.py' (@((Resolve-Path $p).Path, '--kind', $Kind) + $Options)) -ne 0) { $bad++; Write-Host "FAILED $p" } }
exit [int]($bad -gt 0)
