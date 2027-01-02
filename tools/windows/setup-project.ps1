# Creates missing project assets and leaves existing ones alone.
# -Regenerate overwrites the three scenes, the Kairo prefab and project settings; vehicle balance assets are always kept.
param([switch]$Regenerate)
. "$PSScriptRoot\common.ps1"
$method = $Regenerate ? 'Regenerate' : 'Run'
exit (Invoke-Unity 'setup' @('-quit', '-executeMethod', "Revkora.Editor.ProjectSetup.$method") 30)
