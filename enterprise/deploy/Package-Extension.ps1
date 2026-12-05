[CmdletBinding()]
param(
    [string]$BuildDirectory,
    [string]$OutputDirectory,
    [string]$IdentityDirectory,
    [string]$ReleaseName = "spr-bitwarden-extension"
)

$ErrorActionPreference = "Stop"
$scriptRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
if ([string]::IsNullOrWhiteSpace($BuildDirectory)) {
    $BuildDirectory = Join-Path $scriptRoot "..\..\bitwarden-clients\apps\browser\build"
}
if ([string]::IsNullOrWhiteSpace($OutputDirectory)) {
    $OutputDirectory = Join-Path $scriptRoot "..\..\.local\extension-release"
}
if ([string]::IsNullOrWhiteSpace($IdentityDirectory)) {
    $IdentityDirectory = Join-Path $scriptRoot "..\..\.local\extension-identity"
}

$resolvedBuild = (Resolve-Path -LiteralPath $BuildDirectory -ErrorAction Stop).Path
if (-not (Test-Path -LiteralPath (Join-Path $resolvedBuild "manifest.json") -PathType Leaf)) {
    throw "The build directory does not contain manifest.json: $resolvedBuild"
}

New-Item -ItemType Directory -Force -Path $OutputDirectory, $IdentityDirectory | Out-Null
$zipPath = Join-Path $OutputDirectory "$ReleaseName.zip"
$hashPath = "$zipPath.sha256"
$idPath = "$zipPath.id"
foreach ($path in @($zipPath, $hashPath, $idPath)) {
    if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path -Force }
}

$identityHelper = Join-Path $scriptRoot "Ensure-ExtensionIdentity.mjs"
$identityJson = & node $identityHelper $IdentityDirectory
if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace(($identityJson -join ""))) {
    throw "Could not create or load the stable extension identity. Node.js is required on the administrator PC."
}
$identity = ($identityJson -join "") | ConvertFrom-Json
$publicKey = [string]$identity.publicKey
$extensionId = [string]$identity.extensionId
if ($publicKey -notmatch '^[A-Za-z0-9+/=]+$' -or $extensionId -notmatch '^[a-p]{32}$') {
    throw "The extension identity helper returned an invalid public key or extension ID."
}

$tempDirectory = Join-Path ([IO.Path]::GetTempPath()) ("spr-extension-" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force -Path $tempDirectory | Out-Null
try {
    Copy-Item -Path (Join-Path $resolvedBuild "*") -Destination $tempDirectory -Recurse -Force
    $manifestPath = Join-Path $tempDirectory "manifest.json"
    $manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
    $manifest | Add-Member -NotePropertyName key -NotePropertyValue $publicKey -Force
    $manifestJson = $manifest | ConvertTo-Json -Depth 100
    [IO.File]::WriteAllText($manifestPath, $manifestJson, [Text.UTF8Encoding]::new($false))
    Compress-Archive -Path (Join-Path $tempDirectory "*") -DestinationPath $zipPath -CompressionLevel Optimal
}
finally {
    if (Test-Path -LiteralPath $tempDirectory) { Remove-Item -LiteralPath $tempDirectory -Recurse -Force }
}

$hash = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  $(Split-Path -Leaf $zipPath)" | Set-Content -LiteralPath $hashPath -NoNewline
Set-Content -LiteralPath $idPath -Value $extensionId -NoNewline

Write-Output "Created: $zipPath"
Write-Output "SHA-256: $hash"
Write-Output "Stable extension ID: $extensionId"
