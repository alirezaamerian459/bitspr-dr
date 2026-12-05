# Company public vault metadata implementation

## Implemented

- Added an explicit `IsPublic` flag to organization credential metadata.
- Added the CEO-only `PATCH /api/v1/credentials/{id}/visibility` operation. It requires the current CEO password and is audited as `credential.public` or `credential.private`.
- Added the Company public vault to the Vaults view. Active employees see its active metadata records; administrators see the shared count and all employee views.
- Public records pass the same active-member, session, permission, exact RP/origin and account-hint checks as assigned records. Suspended employees cannot use them.
- Added `publicOnly=true` inventory filtering and public-vault labels in the dashboard.
- Added EF migration `20261205120000_AddPublicVaultMetadata` with a false default so existing records remain private until explicitly promoted.

## Custody boundary

This is a shared metadata/authorization scope, not a shared encrypted Bitwarden vault. The native Bitwarden authenticator still creates and stores its provider-facing private key in the local Bitwarden vault that created the credential. SPR never copies or exports that key. Therefore an employee can successfully sign in to the public-vault account only if the employee's native Bitwarden vault/device already contains an eligible credential for that account. Public metadata alone cannot sign an assertion.

Disabling or removing public visibility changes future SPR authorization only. It does not delete the Microsoft/PlayStation passkey or terminate an existing provider session.

## Verification

- `dotnet10 dotnet build enterprise/src/Spre.Api/Spre.Api.csproj --no-restore` — passed.
- `dotnet10 dotnet build enterprise/test/Spre.Application.Checks/Spre.Application.Checks.csproj --no-restore` — passed.
- `dotnet10 dotnet run --project enterprise/test/Spre.Application.Checks/Spre.Application.Checks.csproj --no-build` — passed, 63 assertions, including public visibility, employee access and removal.
- `dotnet10 dotnet build enterprise/test/Spre.Migrations.Checks/Spre.Migrations.Checks.csproj --no-restore` — passed.
- `dotnet10 dotnet run --project enterprise/test/Spre.Migrations.Checks/Spre.Migrations.Checks.csproj --no-build` — passed, 6 assertions, including all 9 migrations and repeatable initialization.
- `dotnet10 dotnet build enterprise/test/Spre.Managed.Checks/Spre.Managed.Checks.csproj --no-restore` — passed.
- `dotnet10 dotnet run --project enterprise/test/Spre.Managed.Checks/Spre.Managed.Checks.csproj --no-build` — passed, 30 assertions.
- `node --check enterprise/src/Spre.Api/wwwroot/app.js` — passed.

Live Microsoft/PlayStation public-vault use was not claimed by these synthetic checks. It requires authorized provider testing after the matching deployment is applied.
