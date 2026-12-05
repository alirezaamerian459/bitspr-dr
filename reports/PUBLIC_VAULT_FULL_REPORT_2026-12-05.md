# SPR Enterprise — Company Public Vault Full Report

**Date:** 2026-12-05  
**Scope:** Company-wide sharing of SPR credential metadata and authorization  
**Status:** Implemented locally; staging deployment pending

## Executive result

SPR now has an explicit **Company public vault**. A CEO can select an active credential record and place it in that vault. Every active employee then receives the same SPR metadata visibility and authorization scope for that record. Removing the record from the public vault restores ordinary assignment-based access.

This implementation deliberately shares metadata and authorization only. It does not copy, export or centrally hold the native Bitwarden private key. Consequently, public-vault visibility alone cannot make a CEO-created native passkey usable on an employee device.

## Intended behavior

For a credential placed in the public vault:

1. The CEO opens **Passkeys** and chooses **Put in public vault**.
2. SPR requires the CEO's current password and records an audit event.
3. The active record appears under **Vaults → Company public vault**.
4. Every active employee can view the record's non-secret metadata.
5. SPR accepts the record as an eligible company credential for that employee, subject to the existing active session, permission, exact RP ID, exact HTTPS origin and account-hint checks.
6. The native Bitwarden resolver can preselect the matching local credential when it exists.
7. The employee's native Bitwarden authenticator performs the provider-facing WebAuthn operation.

Suspended, removed, unauthenticated or permission-denied employees remain blocked. Disabling or removing public visibility blocks future SPR authorization but does not delete a provider credential or terminate an already-established Microsoft/PlayStation session.

## Critical custody limitation

The current native architecture is:

```text
Provider passkey private key
        ↓
Native Bitwarden encrypted vault on the device/account that created it
        ↓
SPR receives only ownership metadata and applies company policy
```

SPR stores no native Bitwarden private key for this flow. If the CEO creates the only passkey and employees do not have the corresponding native Bitwarden credential locally, the employees cannot complete a WebAuthn assertion. They may see the public metadata and pass SPR authorization, but the browser still has no private key with which to sign.

Therefore:

- **Public metadata sharing:** implemented.
- **One CEO-created native passkey usable by every employee:** not implemented by design.
- **Private-key copying/export:** not added; it would weaken the existing security boundary.
- **Provider-side revocation:** not provided by SPR metadata controls.

To make one company credential usable across devices, a separate reviewed architecture is required: a supported Bitwarden organization/collection workflow that distributes encrypted ciphers to employee clients, or a reviewed central authenticator with server-side key custody. The experimental central signer remains disabled and provider compatibility is not established.

## Implementation details

### Persistence

- `CredentialRow.IsPublic` is a non-nullable boolean with a false default.
- Existing records remain private until explicitly promoted.
- Migration: `20261205120000_AddPublicVaultMetadata`.
- The model snapshot and migration discovery metadata were updated.

### Authorization

- Employee visibility includes active public records or active explicit assignments.
- `CanUseCredentialAsync` accepts active public records for active employees with `CanUse=true`.
- Native external authorization accepts public records while preserving exact account matching and website policy checks.
- Central candidate queries also recognize public records if central mode is ever separately enabled; central mode remains disabled in normal operation.
- Public records are excluded from the “unassigned” summary count and from private employee-vault counts to avoid double counting.

### API

- `PATCH /api/v1/credentials/{id}/visibility`
  - Administrator-only.
  - Requires the current administrator password.
  - Body: `{ "isPublic": true|false, "currentPassword": "..." }`.
  - Audits `credential.public` and `credential.private` transitions.
- `GET /api/v1/credentials?...&publicOnly=true`
  - Returns only public metadata records within the caller's permitted scope.
- `GET /api/v1/vaults`
  - Adds a `Company public vault` view with its active-record count.

### Dashboard

- Public records are labelled `Company public vault · visible to all active employees`.
- Administrators get **Put in public vault** / **Remove from public vault** actions.
- Employees see the public vault in the Vaults page and can open its metadata list.
- The interface explicitly explains that each employee still needs an eligible native Bitwarden credential.

## Files changed for this feature

- `enterprise/src/Spre.Persistence/EnterpriseDbContext.cs`
- `enterprise/src/Spre.Persistence/Migrations/20261205120000_AddPublicVaultMetadata.cs`
- `enterprise/src/Spre.Persistence/Migrations/20261205120000_AddPublicVaultMetadata.Designer.cs`
- `enterprise/src/Spre.Persistence/Migrations/EnterpriseDbContextModelSnapshot.cs`
- `enterprise/src/Spre.Application/OrganizationManagementService.cs`
- `enterprise/src/Spre.Application/ManagedCredentialService.cs`
- `enterprise/src/Spre.Api/Program.cs`
- `enterprise/src/Spre.Api/wwwroot/app.js`
- `enterprise/test/Spre.Application.Checks/Program.cs`
- `enterprise/test/Spre.Migrations.Checks/Program.cs`
- `docs/enterprise/DATA_AND_API.md`
- `docs/enterprise/SECURITY.md`
- `docs/enterprise/USER_GUIDE.md`
- `enterprise/README.md`

## Verification performed

| Check | Result | Evidence |
|---|---|---|
| API build with local .NET 10 SDK | PASSED | `Spre.Api` build, 0 warnings, 0 errors |
| Public visibility and access rules | PASSED | Application checks, 63 assertions |
| Public visibility removal | PASSED | Application checks confirm assignment-only access returns |
| Public vault employee view | PASSED | Application checks confirm shared view/count |
| EF migration discovery and application | PASSED | Migration checks, 6 assertions; 9 migrations applied/reapplied |
| Managed credential regression suite | PASSED | 30 assertions; synthetic RP only |
| Dashboard JavaScript syntax | PASSED | `node --check enterprise/src/Spre.Api/wwwroot/app.js` |
| Dashboard regression tests | PASSED | 8/8 tests |
| Live Microsoft public-vault workflow | NOT TESTED | Requires deployed matching build and authorized employee devices |
| Live PlayStation public-vault workflow | NOT TESTED | Requires deployed matching build and authorized employee devices |
| Shared native private-key availability | NOT IMPLEMENTED | Intentionally excluded from metadata-only design |

## Deployment state

- The local source and tests are updated.
- The Ubuntu staging container was not changed during this feature work.
- Applying the new behavior to staging requires deploying the matching API image and applying the ninth EF migration.
- No production rollout is authorized.
- No Git release checkpoint or remote push was created during this change; the worktree still contains the broader previously uncommitted SPR changes.

## Security review

The feature preserves:

- Native Bitwarden cryptographic operations.
- Exact RP ID and HTTPS-origin policy.
- Active employee/session/device checks.
- Explicit employee permission checks.
- Required user confirmation and verification.
- Fail-closed behavior when the server or session is unavailable.
- No private-key, password, token or raw WebAuthn-response export.

The feature does not claim exclusive company private-key custody. Public visibility is an SPR access-control decision, not provider-account ownership or provider-side credential revocation.

## Recommended next step

Deploy this build to isolated staging, run a supervised test with one disposable Microsoft account and one disposable PlayStation account, and verify both:

1. an employee who has the matching native Bitwarden credential can use the public metadata record; and
2. an employee without that local credential is denied by the normal native Bitwarden selection path rather than receiving a false success.

Do not enable central signing or copy native private keys to satisfy the second case without a separate architecture and security review.
