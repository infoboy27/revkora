# Development builds into game/unity/Builds. No signing keys are used. iOS only writes the Xcode project, to be built on a Mac.
# -Folder builds Windows next to the default one, so a running game does not block the build.
param([ValidateSet('Windows', 'Android', 'iOS')][string]$Target = 'Windows', [ValidatePattern('^[\w-]+$')][string]$Folder = 'Windows')
. "$PSScriptRoot\common.ps1"
$env:REVKORA_BUILD_DIR = $Folder
$unityTarget = @{ Windows = 'StandaloneWindows64'; Android = 'Android'; iOS = 'iOS' }[$Target]
exit (Invoke-Unity "build-$Target" @('-quit', '-buildTarget', $unityTarget, '-executeMethod', "Revkora.Editor.BuildCommands.$($Target -eq 'iOS' ? 'IOS' : $Target)") 60)
