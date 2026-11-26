# Local management console only. Managed signing requires the HTTPS installation.
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$repoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$sdkRoot = Join-Path $repoRoot '.local/dotnet10'
$dotnet = Join-Path $sdkRoot 'dotnet.exe'
if (!(Test-Path -LiteralPath $dotnet)) { $dotnet = (Get-Command dotnet -ErrorAction Stop).Source; $sdkRoot = Split-Path $dotnet }
$version = & $dotnet --version
if ($LASTEXITCODE -ne 0 -or $version -notmatch '^10\.') { throw 'Install the .NET 10 SDK before starting the local console.' }
if (!$IsWindows) { throw 'This local launcher uses Windows DPAPI. Use the certificate-protected HTTPS package on Linux.' }
$settings = @{
    DOTNET_ROOT = $sdkRoot
    SPRE_ACCESS_MODE = 'loopback'
    SPRE_REQUIRE_MFA = 'true'
    SPRE_ENABLE_MANAGED_CREDENTIALS = 'false'
    SPRE_PORT = '5274'
    SPRE_DATABASE_PATH = (Join-Path $repoRoot '.local/enterprise/spre.db')
    SPRE_KEY_RING_PATH = (Join-Path $repoRoot '.local/enterprise/keys')
    SPRE_PROTECTION_CERT_PATH = $null
    SPRE_PROTECTION_CERT_PASSWORD_FILE = $null
    SPRE_BOOTSTRAP_PASSWORD_FILE = $null
    SPRE_DEV_ADMIN_PASSWORD = $null
    SPRE_ADOPT_LEGACY_SCHEMA = $null
}
$previous = @{}
try {
    foreach ($name in $settings.Keys) {
        $previous[$name] = [Environment]::GetEnvironmentVariable($name)
        [Environment]::SetEnvironmentVariable($name, $settings[$name])
    }
    if (!(Test-Path -LiteralPath $settings.SPRE_DATABASE_PATH)) {
        $password = Read-Host -MaskInput 'Choose a new local administrator password (15–1024 characters)'
        if ($password.Length -lt 15 -or $password.Length -gt 1024) { throw 'Password length must be 15–1024 characters.' }
        [Environment]::SetEnvironmentVariable('SPRE_DEV_ADMIN_PASSWORD', $password)
        $password = $null
    }
    Write-Output 'Local console: http://127.0.0.1:5274 — initial username ceo. MFA enrollment is required.'
    Write-Output 'This console does not enable central passkey operations. Stop it with Ctrl+C.'
    & $dotnet run --project (Join-Path $PSScriptRoot 'src/Spre.Api/Spre.Api.csproj') --no-launch-profile
    if ($LASTEXITCODE -ne 0) { throw 'Local console stopped with an error.' }
} finally {
    foreach ($name in $previous.Keys) { [Environment]::SetEnvironmentVariable($name, $previous[$name]) }
}
