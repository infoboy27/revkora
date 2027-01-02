# Development builds into game/unity/Builds. No signing keys are used.
param([ValidateSet('Windows', 'Android')][string]$Target = 'Windows')
. "$PSScriptRoot\common.ps1"
$unityTarget = @{ Windows = 'StandaloneWindows64'; Android = 'Android' }[$Target]
exit (Invoke-Unity "build-$Target" @('-quit', '-buildTarget', $unityTarget, '-executeMethod', "Revkora.Editor.BuildCommands.$Target") 60)
