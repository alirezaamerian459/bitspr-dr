# SPR Enterprise — Public Vault Completion Report

Date: 2026-12-05
Status: **SPR bridge implemented; provider-backed shared-vault acceptance remains blocked**

## What changed

The SPR side now has a strict, non-secret bridge for native Bitwarden organization ciphers:

- Native Bitwarden registration still creates the passkey, encrypts it and stores it through the original Bitwarden vault flow.
- The browser build sends the public WebAuthn credential identifier after native registration.
- After a successful native assertion, the browser observes the local decrypted cipher's opaque organization, collection and cipher identifiers.
- SPR stores only those opaque references and an `observed` state. It never receives a private key, cipher payload, vault key, WebAuthn challenge, assertion, password or token.
- Employee Public Vault authorization now requires an observed native organization binding. An unlinked public record remains visible as metadata but is not advertised as usable shared access.
- The dashboard distinguishes `unlinked`, `observed`, `stale`, `revoked` and `failed` external-link states and explains the offline-cache/provider-revocation limitations.
- A read-only external-binding endpoint is available for authorized members.

## Files changed

- `enterprise/src/Spre.Domain/OrganizationModel.cs`
- `enterprise/src/Spre.Persistence/EnterpriseDbContext.cs`
- `enterprise/src/Spre.Persistence/Migrations/20261205130000_AddExternalVaultBindings.cs`
- `enterprise/src/Spre.Persistence/Migrations/20261205130000_AddExternalVaultBindings.Designer.cs`
- `enterprise/src/Spre.Persistence/Migrations/EnterpriseDbContextModelSnapshot.cs`
- `enterprise/src/Spre.Application/ManagedCredentialService.cs`
- `enterprise/src/Spre.Application/OrganizationManagementService.cs`
- `enterprise/src/Spre.Api/ManagedEndpoints.cs`
- `enterprise/src/Spre.Api/Program.cs`
- `enterprise/src/Spre.Api/wwwroot/app.js`
- `bitwarden-clients/apps/browser/src/autofill/fido2/services/managed-fido2-authenticator.service.ts`
- `bitwarden-clients/apps/browser/src/autofill/fido2/services/managed-fido2-authenticator.service.spec.ts`
- `bitwarden-clients/apps/browser/src/background/main.background.ts`

## Safety boundary

The bridge is an observation and policy layer, not a new authenticator. Bitwarden remains responsible for WebAuthn validation, confirmation, vault unlock, encryption, private-key custody and signing. SPR's `observed` state means that a native client reported a successfully used organization cipher; it does not prove that every client is synchronized, that an offline cache is erased, or that Microsoft/PlayStation removed a provider credential.

Disabling or removing a Public Vault record blocks future SPR-authorized operations through connected clients. It cannot revoke a provider-side passkey, terminate an already-established provider session or erase a previously cached/exported cipher.

## Verification performed

| Check | Result | Evidence |
|---|---|---|
| Managed authenticator focused regression | **PASSED** | `npm.cmd test -- --runInBand apps/browser/src/autofill/fido2/services/managed-fido2-authenticator.service.spec.ts` — 15/15, including native organization-binding reconciliation |
| Dashboard JavaScript syntax | **PASSED** | `node --check enterprise/src/Spre.Api/wwwroot/app.js` |
| Dashboard regression suite | **PASSED** | `node --test enterprise/test/dashboard.test.cjs` — 8/8 |
| Patch whitespace check | **PASSED** | `git diff --check` |
| Chrome extension build | **PASSED** | `npm.cmd run build:chrome --workspace @bitwarden/browser`; webpack compiled successfully (existing unused-file warnings only) |
| Enterprise .NET build | **PASSED** | Repository-local .NET SDK 10.0.404 built `Spre.Api` with 0 warnings/errors. |
| EF migration/model verification | **PASSED** | Fresh migration checks passed (6 assertions); `dotnet-ef migrations has-pending-model-changes` reported no model drift. |
| Enterprise regression suites | **PASSED** | Domain, persistence, application, MFA, device, managed, lifecycle, backup and recovery suites all passed. |
| Windows synthetic HTTPS harness | **BLOCKED** | Kestrel starts, but Windows Schannel rejects the self-signed PFX handshake before `/health`; Ubuntu/Linux staging remains the authoritative HTTPS target. |
| Live organization cipher synchronization | **NOT TESTED** | No isolated approved Bitwarden organization backend and disposable two-client test setup was available. |
| Employee use of a shared Public Vault passkey | **NOT TESTED** | Must be proven through native encrypted organization synchronization, not SPR metadata. |

## Current operational state

The existing SPR metadata Public Vault and employee management remain intact. The new bridge is additive and central signing remains disabled. The working Ubuntu deployment was not modified.

The feature is **not yet complete under the requested acceptance criterion** because the repository does not contain a configured, isolated Bitwarden organization backend with an organization, collection, two test identities and authorized provider accounts. Without that backend, it is impossible to truthfully demonstrate that an employee receives and uses the same encrypted native passkey.

## Required acceptance run

1. Provision an isolated, legally approved Bitwarden organization backend (official AGPL-only server POC or an explicitly approved Vaultwarden POC). Do not point the current SPR deployment at it.
2. Create a `Company Public Vault` collection and two disposable employee identities.
3. Create a Microsoft and/or PlayStation passkey with the original Bitwarden authenticator and confirm provider-side registration.
4. Move the native cipher into the organization collection using Bitwarden's supported client operation.
5. While connected to SPR, use the credential once as the owner so the opaque organization binding is observed.
6. Sync the second employee's native Bitwarden vault and verify the encrypted cipher is present locally.
7. Authenticate as the second employee through the normal Bitwarden confirmation flow.
8. Remove collection access, sync/lock both clients, and verify future SPR authorization is denied. Record any read-only offline cache or existing provider-session behavior separately.
9. Reassign the cipher/collection to another employee and repeat the sign-in test.

## Remaining blockers

- Pinned .NET 10 SDK is required to compile and apply the new migration.
- An isolated organization backend and license-approved deployment must be selected before live synchronization testing.
- Provider-confirmed Microsoft and PlayStation shared-cipher tests must be run with disposable authorized accounts.
- Independent security and licensing review remains required before employee rollout.

Until those gates pass, the correct status is **staging-only / production blocked**. The bridge prevents SPR from pretending that metadata alone is a usable shared credential.
