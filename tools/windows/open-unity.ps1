. "$PSScriptRoot\common.ps1"
Start-Process (Find-Unity) -ArgumentList '-projectPath', "`"$Project`""
