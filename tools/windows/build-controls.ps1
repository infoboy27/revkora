# Renders the touch pedals, shift paddles and menu shapes. Then run setup-project.ps1 -Regenerate.
. "$PSScriptRoot\common.ps1"
exit (Invoke-BlenderScript 'build_controls.py' @("$Project\Assets\_REVKORA\Art\UI\Resources\UI"))
