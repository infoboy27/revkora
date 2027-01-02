# Shared helpers. Dot-source from the other scripts.
$ErrorActionPreference = 'Stop'
$RepoRoot = (Resolve-Path "$PSScriptRoot\..\..").Path
$Project = Join-Path $RepoRoot 'game\unity'
$Artifacts = Join-Path $RepoRoot 'game\unity\Logs'
$Toolchain = Get-Content "$RepoRoot\tools\toolchain.json" -Raw | ConvertFrom-Json

function Find-Unity {
    $roots = @($env:REVKORA_UNITY_ROOT, 'C:\Unity\Editors', "$env:ProgramFiles\Unity\Hub\Editor") | Where-Object { $_ }
    foreach ($r in $roots) {
        $exe = Join-Path $r "$($Toolchain.unity)\Editor\Unity.exe"
        if (Test-Path $exe) { return $exe }
    }
    throw "Unity $($Toolchain.unity) not found. Install it with Unity Hub or set REVKORA_UNITY_ROOT."
}

function Find-Blender {
    $exe = if ($env:REVKORA_BLENDER) { $env:REVKORA_BLENDER } else { "$env:ProgramFiles\Blender Foundation\Blender $($Toolchain.blender)\blender.exe" }
    if (-not (Test-Path $exe)) { throw "Blender $($Toolchain.blender) not found. Set REVKORA_BLENDER." }
    $exe
}

# Runs Unity in batch mode and returns its exit code; the log is always kept.
function Invoke-Unity([string]$Name, [string[]]$Arguments, [int]$TimeoutMinutes = 30, [string]$ProjectPath = $Project) {
    New-Item -ItemType Directory -Force $Artifacts | Out-Null
    $log = Join-Path $Artifacts "$Name.log"
    if (Test-Path $log) { Remove-Item $log }
    $all = @('-batchmode', '-projectPath', "`"$ProjectPath`"", '-logFile', "`"$log`"") + $Arguments
    $p = Start-Process (Find-Unity) -ArgumentList $all -PassThru -WindowStyle Hidden
    $null = $p.Handle
    if (-not $p.WaitForExit($TimeoutMinutes * 60000)) { $p.Kill($true); throw "Unity '$Name' timed out. Log: $log" }
    if (-not (Test-Path $log)) { throw "Unity exited with $($p.ExitCode) before writing a log. Check 'unity terms status', the license, and that the project is not already open." }
    if ($p.ExitCode -ne 0) {
        Select-String -Path $log -Pattern 'error CS\d+|Exception:|BuildFailedException|Error building' | Select-Object -First 15 | ForEach-Object { Write-Host $_.Line }
    }
    Write-Host "$Name exit=$($p.ExitCode) log=$log"
    $p.ExitCode
}

function Invoke-BlenderScript([string]$Script, [string[]]$Arguments) {
    & (Find-Blender) --background --factory-startup --python-exit-code 1 --python "$RepoRoot\tools\blender\$Script" -- @Arguments | Out-Host
    $LASTEXITCODE
}
