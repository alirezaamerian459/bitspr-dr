param(
    [Parameter(Mandatory)][ValidatePattern('^[a-p]{32}$')][string]$ExtensionId,
    [Parameter(Mandatory)][string]$ServerOrigin,
    [Parameter(Mandatory)][string]$OutputDirectory,
    [switch]$Disable
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$origin = [Uri]$ServerOrigin
if (!$origin.IsAbsoluteUri -or $origin.Scheme -ne 'https' -or $origin.AbsolutePath -ne '/' -or
    $origin.UserInfo -or $origin.Query -or $origin.Fragment) { throw 'Use an exact HTTPS server origin.' }
$normalized = $origin.GetLeftPart([UriPartial]::Authority)
$target = [IO.Path]::GetFullPath($OutputDirectory)
[IO.Directory]::CreateDirectory($target) | Out-Null
$windows = Join-Path $target 'spre-chrome-policy.reg'
$linux = Join-Path $target 'spre-chrome-policy.json'
if ((Test-Path -LiteralPath $windows) -or (Test-Path -LiteralPath $linux)) { throw 'Policy output already exists; choose a new directory.' }
$enabled = !$Disable.IsPresent
$number = if ($enabled) { '00000001' } else { '00000000' }
$registry = @"
Windows Registry Editor Version 5.00

[HKEY_LOCAL_MACHINE\Software\Policies\Google\Chrome\3rdparty\extensions\$ExtensionId\policy]
"spreManagedMode"=dword:$number
"spreServerOrigin"="$normalized"
"@
[IO.File]::WriteAllText($windows, $registry, [Text.UnicodeEncoding]::new($false, $true))
$policies = @{ '3rdparty' = @{ extensions = @{ $ExtensionId = @{ spreManagedMode = $enabled; spreServerOrigin = $normalized } } } }
[IO.File]::WriteAllText($linux, ($policies | ConvertTo-Json -Depth 6), [Text.UTF8Encoding]::new($false))
Write-Output 'Created reviewable policy files. No browser or operating-system policy was changed.'
