# Regenerates the provisional prefab, scenes and settings. Keeps existing balance assets.
. "$PSScriptRoot\common.ps1"
exit (Invoke-Unity 'setup' @('-quit', '-executeMethod', 'Revkora.Editor.ProjectSetup.Run') 30)
