[CmdletBinding()]
param(
    [string]$BuildDirectory,
    [string]$OutputDirectory,
    [string]$IdentityDirectory
)

$ErrorActionPreference = "Stop"
$packageScript = Join-Path $PSScriptRoot "Package-Extension.ps1"
$arguments = @{
    ReleaseName = "spr-linken-sphere"
}
if (-not [string]::IsNullOrWhiteSpace($BuildDirectory)) { $arguments.BuildDirectory = $BuildDirectory }
if (-not [string]::IsNullOrWhiteSpace($OutputDirectory)) { $arguments.OutputDirectory = $OutputDirectory }
if (-not [string]::IsNullOrWhiteSpace($IdentityDirectory)) { $arguments.IdentityDirectory = $IdentityDirectory }

& $packageScript @arguments
if ($LASTEXITCODE -ne 0) { throw "Linken Sphere package creation failed." }
