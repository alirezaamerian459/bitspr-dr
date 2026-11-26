param([switch]$SkipResolver)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$priorPath = $env:PATH
$priorDotnetRoot = $env:DOTNET_ROOT
$localSdk = Join-Path $repoRoot '.local\dotnet10'
if (Test-Path (Join-Path $localSdk 'dotnet.exe')) {
    $env:PATH = $localSdk + [IO.Path]::PathSeparator + $env:PATH
    $env:DOTNET_ROOT = $localSdk
}
function Invoke-Check([string]$Program, [string[]]$Arguments) {
    & $Program @Arguments
    if ($LASTEXITCODE -ne 0) { throw "Verification failed: $Program $($Arguments -join ' ')" }
}
Push-Location $repoRoot
try {
    Invoke-Check 'dotnet' @('build', 'enterprise/src/Spre.Api/Spre.Api.csproj', '--no-restore')
    Invoke-Check 'dotnet' @('build', 'enterprise/tools/Spre.Backup/Spre.Backup.csproj', '--no-restore')
    foreach ($suite in @('Domain', 'Persistence', 'Migrations', 'Application', 'Mfa', 'Device', 'Managed', 'Lifecycle', 'Backup', 'Recovery', 'Http')) {
        Invoke-Check 'dotnet' @('run', '--project', "enterprise/test/Spre.$suite.Checks/Spre.$suite.Checks.csproj", '--no-restore')
    }
    Invoke-Check 'node' @('--check', 'enterprise/src/Spre.Api/wwwroot/app.js')
    Invoke-Check 'node' @('--test', 'enterprise/test/dashboard.test.cjs')
    Invoke-Check 'dotnet' @('run', '--project', 'enterprise/test/Spre.Http.Checks/Spre.Http.Checks.csproj', '--no-restore', '--', '--https')
    Invoke-Check 'pwsh' @('-NoProfile', '-File', 'enterprise/test/smoke-api.ps1')
    Invoke-Check 'dotnet' @('run', '--project', 'enterprise/research/Spre.WebAuthn.Proof/Spre.WebAuthn.Proof.csproj', '--no-restore')
    if ($SkipResolver) { Write-Warning 'Resolver regression explicitly skipped.' }
    else {
        Push-Location (Join-Path $repoRoot 'bitwarden-clients')
        try {
            Invoke-Check 'npm' @('test', '--', '--runInBand', '--runTestsByPath',
                'libs/common/src/platform/services/fido2/smart-passkey-resolver.spec.ts')
        } finally { Pop-Location }
    }
    Write-Output 'Local verification completed. Live providers, physical authenticators, independent review, remote hosting and production gates remain open.'
} finally { Pop-Location; $env:PATH = $priorPath; $env:DOTNET_ROOT = $priorDotnetRoot }
