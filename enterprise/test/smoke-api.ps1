Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$localDir = Join-Path $repoRoot '.local'
New-Item -ItemType Directory -Force -Path $localDir | Out-Null
$dbPath = Join-Path $localDir ('spre-smoke-' + [guid]::NewGuid().ToString('N') + '.db')
$apiPath = Join-Path $repoRoot 'enterprise\src\Spre.Api\bin\Debug\net10.0\Spre.Api.dll'
$dotnetPath = Join-Path $repoRoot '.local\dotnet10\dotnet.exe'
if (-not (Test-Path $dotnetPath)) { $dotnetPath = (Get-Command dotnet).Source }
$adminPassword = [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
$employeePassword = [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
$employeeNewPassword = [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
$env:SPRE_DEV_DB_PATH = $dbPath
$env:SPRE_DEV_ADMIN_PASSWORD = $adminPassword
$priorMfaSetting = $env:SPRE_REQUIRE_MFA
$env:SPRE_REQUIRE_MFA = 'false' # Baseline management tests; MFA has a separate mandatory suite.
$stdoutPath = Join-Path $localDir 'spre-smoke-stdout.log'
$stderrPath = Join-Path $localDir 'spre-smoke-stderr.log'
$process = Start-Process -FilePath $dotnetPath -ArgumentList ('"' + $apiPath + '"') -PassThru -WindowStyle Hidden `
    -RedirectStandardOutput $stdoutPath -RedirectStandardError $stderrPath
try {
    $base = 'http://127.0.0.1:5274'
    $ready = $false
    for ($attempt = 0; $attempt -lt 40; $attempt++) {
        if ($process.HasExited) { throw "API exited on startup: $(Get-Content $stderrPath -Raw)" }
        try { $health = Invoke-RestMethod "$base/health" -TimeoutSec 2; if ($health.status -eq 'ok') { $ready = $true; break } }
        catch { Start-Sleep -Milliseconds 200 }
    }
    if (-not $ready) { throw 'API did not start.' }
    $html = Invoke-WebRequest "$base/"
    if ($html.Content -notlike '*Company vault*') { throw 'Dashboard was not served.' }
    try { Invoke-WebRequest "$base/api/v1/login" -Method Post -ContentType 'application/json' -Body '{"username":"!","password":"invalid"}' | Out-Null;
        throw 'Invalid login identifier succeeded.' }
    catch [Microsoft.PowerShell.Commands.HttpResponseException] {
        if ([int]$_.Exception.Response.StatusCode -ne 401) { throw }
    }
    $login = Invoke-RestMethod "$base/api/v1/login" -Method Post -ContentType 'application/json' -Body (
        @{ username = 'ceo'; password = $adminPassword } | ConvertTo-Json)
    $adminHeaders = @{ Authorization = 'Bearer ' + $login.accessToken }
    $me = Invoke-RestMethod "$base/api/v1/me" -Headers $adminHeaders
    if ($me.username -ne 'ceo' -or $me.role -ne 1) { throw 'Admin identity mismatch.' }
    $employee = Invoke-RestMethod "$base/api/v1/employees" -Method Post -Headers $adminHeaders `
        -ContentType 'application/json' -Body (
        @{ username = 'smoke-employee'; temporaryPassword = $employeePassword } | ConvertTo-Json)
    $members = Invoke-RestMethod "$base/api/v1/employees" -Headers $adminHeaders
    if (@($members).Count -ne 2) { throw 'Employee listing mismatch.' }
    Invoke-RestMethod "$base/api/v1/first-password-change" -Method Post -ContentType 'application/json' -Body (
        @{ username = 'smoke-employee'; temporaryPassword = $employeePassword;
           newPassword = $employeeNewPassword } | ConvertTo-Json) | Out-Null
    $employeeLogin = Invoke-RestMethod "$base/api/v1/login" -Method Post -ContentType 'application/json' -Body (
        @{ username = 'smoke-employee'; password = $employeeNewPassword } | ConvertTo-Json)
    $employeeHeaders = @{ Authorization = 'Bearer ' + $employeeLogin.accessToken }
    $ownSessionResponse = Invoke-WebRequest "$base/api/v1/me/sessions" -Headers $employeeHeaders
    $ownSessions = @($ownSessionResponse.Content | ConvertFrom-Json)
    if ($ownSessions.Count -ne 1 -or -not $ownSessions[0].isCurrent -or
        $ownSessionResponse.Content -match 'tokenHash|accessToken') { throw 'Session list mismatch or secret disclosure.' }
    $adminSessions = Invoke-RestMethod "$base/api/v1/me/sessions" -Headers $adminHeaders
    try { Invoke-WebRequest "$base/api/v1/me/sessions/$($adminSessions[0].id)" -Method Delete -Headers $employeeHeaders | Out-Null;
        throw 'Employee revoked another account session.' }
    catch [Microsoft.PowerShell.Commands.HttpResponseException] {
        if ([int]$_.Exception.Response.StatusCode -ne 404) { throw }
    }
    $adminVaults = @(Invoke-RestMethod "$base/api/v1/vaults" -Headers $adminHeaders)
    $employeeVaults = @(Invoke-RestMethod "$base/api/v1/vaults" -Headers $employeeHeaders)
    if ($adminVaults[0].Count -ne 2 -or $employeeVaults[0].Count -ne 1 -or
        $employeeVaults[0].memberId -ne $employee.id) { throw 'Vault isolation mismatch.' }
    try { Invoke-WebRequest "$base/api/v1/employees" -Headers $employeeHeaders | Out-Null;
        throw 'Employee gained admin access.' }
    catch [Microsoft.PowerShell.Commands.HttpResponseException] {
        if ([int]$_.Exception.Response.StatusCode -ne 403) { throw }
    }
    try { Invoke-WebRequest "$base/api/v1/employees/$($employee.id)/state" -Method Patch `
        -Headers $adminHeaders -ContentType 'application/json' -Body '{"state":"Suspended","currentPassword":"wrong"}' | Out-Null;
        throw 'Sensitive action accepted a wrong admin password.' }
    catch [Microsoft.PowerShell.Commands.HttpResponseException] {
        if ([int]$_.Exception.Response.StatusCode -ne 400) { throw }
    }
    Invoke-RestMethod "$base/api/v1/employees/$($employee.id)/state" -Method Patch `
        -Headers $adminHeaders -ContentType 'application/json' -Body (
        @{ state = 'Suspended'; currentPassword = $adminPassword } | ConvertTo-Json) | Out-Null
    try { Invoke-WebRequest "$base/api/v1/me" -Headers $employeeHeaders | Out-Null;
        throw 'Suspended session remained active.' }
    catch [Microsoft.PowerShell.Commands.HttpResponseException] {
        if ([int]$_.Exception.Response.StatusCode -ne 401) { throw }
    }
    Write-Output 'SPRE HTTP smoke passed: dashboard, admin identity, onboarding, vault and session isolation, employee denial, admin reauthentication, suspension.'
}
finally {
    if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force }
    Remove-Item -LiteralPath $dbPath -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath ($dbPath + '-shm') -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath ($dbPath + '-wal') -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath $stdoutPath -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath $stderrPath -ErrorAction SilentlyContinue
    Remove-Item Env:SPRE_DEV_DB_PATH -ErrorAction SilentlyContinue
    Remove-Item Env:SPRE_DEV_ADMIN_PASSWORD -ErrorAction SilentlyContinue
    if ($null -eq $priorMfaSetting) { Remove-Item Env:SPRE_REQUIRE_MFA -ErrorAction SilentlyContinue }
    else { $env:SPRE_REQUIRE_MFA = $priorMfaSetting }
}
