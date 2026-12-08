# SPR Enterprise — Multi-Account Native Passkey Transfer Final Acceptance

**Date:** 2026-12-06  
**Status:** Investigation and source-level validation complete; native cross-account copy remains assisted, not unattended  
**Deployment:** No staging or production deployment changed

## Executive result

Bitwarden's existing multi-account support can keep several independent account records in one client and switch the active account. It does not create a shared cryptographic context and does not provide a cross-account passkey-copy operation.

The current SPR transfer coordinator remains useful for authorization, assignments, pending state, duplicate prevention, audit and reconciliation. It cannot safely complete the actual cryptographic copy without local source/destination vault authorization.

The requested architecture is therefore only partially achievable under the mandatory constraints:

- **Supported:** independent account isolation, account switching, local vault status, native encrypted full-vault export/import, assisted transfer coordination, manual destination authentication.
- **Not supported:** unattended one-item cross-account passkey copying, automatic CEO-vault population while the CEO vault is unavailable, and actual Public Vault distribution without native per-destination operations or an organization backend.

No custom authenticator, cryptographic algorithm, server endpoint, database schema or deployed extension was changed during this investigation.

## Multi-account source findings

### Existing services inspected

- `libs/common/src/auth/services/account.service.ts`
- `libs/common/src/auth/abstractions/account.service.ts`
- `libs/common/src/auth/account-switcher/default-account-switcher.service.ts`
- `libs/common/src/auth/services/auth.service.ts`
- `libs/common/src/auth/abstractions/auth.service.ts`
- `libs/tools/export-vault-core/src/services/individual-vault-export.service.ts`
- `libs/tools/export-vault-core/src/services/org-vault-export.service.ts`
- `libs/importer/src/services/import.service.ts`
- `libs/importer/src/importers/bitwarden/bitwarden-password-protected-importer.ts`
- `libs/importer/src/importers/bitwarden/bitwarden-encrypted-json-importer.ts`
- `libs/vault/src/services/default-vault-items-transfer.service.ts`
- `apps/web/src/app/vault/services/vault-item-actions.service.ts`

### Account isolation

`AccountService` stores account identities and an active account ID. `AuthService` calculates an authentication status separately for each user ID using that account's access token and user key:

- `LoggedOut`: no access token;
- `Locked`: token exists but the user key is unavailable;
- `Unlocked`: token and user key are available.

Vault services consume the active account/user ID. Switching accounts changes the active context; it does not unwrap another account's user key and does not authorize copying data between accounts.

### Account limit

`DefaultAccountSwitcherService` defines `MAX_ACCOUNTS = 5` and exposes only the most recent five non-logged-out accounts as usable accounts. This makes connecting a CEO client to a large employee population unsuitable as a transfer mechanism. Even within the limit, only one account is active at a time and locked accounts still require native unlock.

### Native organization transfer

`DefaultVaultItemsTransferService` can move a user's personal ciphers into an organization after explicit confirmation and server-side organization authorization. It is not a service for copying a selected passkey from one independent employee account into another independent account, and the existing SPR server is not a Bitwarden organization synchronization backend.

### Clone behavior

The web vault clone flow warns that passkeys are not carried over. It cannot be reused as a native passkey-copy implementation.

## Native Credential Copy Module result

No supported cross-account module was found to integrate. The existing Bitwarden export/import services have these properties:

1. Export runs in the local source account context and requires an unlocked account.
2. A portable password-protected export requires a user-supplied export password.
3. Import runs in the local destination account context and requires an unlocked destination vault and confirmation.
4. Imported items receive destination records/IDs and need duplicate reconciliation.
5. The source and destination encryption contexts remain independent.
6. No public one-item passkey export method was found.

Implementing a custom one-item copy would require decrypting a source passkey and re-encrypting it under the destination key. Doing that safely would be a new security-critical subsystem requiring simultaneous source/destination authorization, key-handling design, failure recovery and independent review. It cannot be inferred from account switching alone.

## Acceptance matrix

| Requirement | Result | Evidence or blocker |
|---|---|---|
| Multiple authorized Bitwarden accounts | **PASSED** | Native account service and account switcher support independent accounts. |
| Account isolation | **PASSED** | Per-user key/token status and active-account scoping are preserved. |
| Account switching | **PASSED** | `switchAccount` changes active context only after the account exists. |
| More than five usable accounts on one client | **BLOCKED** | Native account switcher enforces `MAX_ACCOUNTS = 5`. |
| Locked-vault handling | **PASSED** | Auth status distinguishes locked from unlocked; native unlock remains required. |
| Expired authorization handling | **PASSED AT COORDINATOR LEVEL** | Existing SPR transfer state and session authorization handle expiry; native vault unlock remains local. |
| Native full-vault export/import | **PASSED MANUALLY** | Existing Bitwarden services and prior owner POC support encrypted export/import. |
| Selective native passkey export | **NOT SUPPORTED** | No public one-item export operation found. |
| Employee-to-CEO actual copy initiated automatically | **BLOCKED** | CEO/source/destination vault context and native confirmation cannot be supplied by SPR safely. |
| CEO authentication using copied credential | **NOT TESTED IN THIS RUN** | Requires a supervised live provider test; source tests cannot prove provider authentication. |
| CEO Transfer button actual unattended copy | **BLOCKED** | Existing button prepares a native-copy request; it cannot perform local export/import. |
| Full employee-vault copy through SPR | **MANUAL ONLY** | Full encrypted export/import is possible with local user actions; unattended execution is unsupported. |
| Actual Public Vault credential distribution | **BLOCKED UNDER CURRENT INFRASTRUCTURE** | SPR metadata does not contain usable private-key material; native organization sharing requires an organization backend. |
| Employee isolation | **PASSED SYNTHETICALLY** | Existing SPR authorization tests remain passing. |
| Original credential preservation | **SUPPORTED** | Manual import creates a destination copy; source deletion is not part of the assisted flow. |
| Duplicate prevention and retry | **PASSED** | Existing SPR transfer coordinator tests cover duplicate pending/verified pairs and retry state. |
| Original Bitwarden authenticator unchanged | **PASSED** | No FIDO2 authenticator or signing implementation changed. |
| Existing UI and deployment preserved | **PASSED** | No UI, server, database or deployed extension changes were made. |

## Tests executed

All commands were run against the pinned Bitwarden client checkout:

```text
npm.cmd run test --workspace @bitwarden/common -- --runInBand auth/account-switcher/default-account-switcher.service.spec.ts auth/services/account.service.spec.ts auth/services/auth.service.spec.ts
Test Suites: 3 passed, 3 total
Tests:       100 passed, 100 total

npm.cmd run test --workspace @bitwarden/vault -- --runInBand services/default-vault-items-transfer.service.spec.ts
Test Suites: 1 passed, 1 total
Tests:       42 passed, 42 total

npm.cmd run test --workspace @bitwarden/vault-export-core -- --runInBand services/individual-vault-export.service.spec.ts services/org-vault-export.service.spec.ts
Test Suites: 2 passed, 2 total
Tests:       46 passed, 46 total

npm.cmd run test --workspace @bitwarden/importer -- --runInBand services/import.service.spec.ts importers/bitwarden/bitwarden-password-protected-importer.spec.ts importers/bitwarden/bitwarden-encrypted-json-importer.spec.ts
Test Suites: 2 passed, 2 total
Tests:       59 passed, 59 total
```

These are source-level tests. They do not prove Microsoft or PlayStation acceptance, and no live provider test was claimed in this run.

## Maximum safe automation

The supported maximum is an assisted flow:

1. CEO selects a source credential and destination.
2. SPR verifies company authorization and creates a pending transfer.
3. The source user performs native export and enters the export password locally.
4. The destination user unlocks their vault and confirms native import locally.
5. SPR observes non-secret completion evidence, reconciles duplicates and updates audit state.
6. The user completes provider verification; SPR records only non-secret verification status.

SPR must not receive or store master passwords, export passwords, decrypted export files, private keys, vault keys, provider tokens, cookies, challenges or raw WebAuthn responses.

## Public Vault feasibility

The only native design that directly makes one company credential usable by multiple employees without personal-vault copying is organization-owned Bitwarden data in shared collections. That requires a Bitwarden organization backend and applicable licensing. The current SPR backend cannot provide Bitwarden's encrypted organization synchronization protocol.

If no additional Bitwarden backend or subscription is allowed, Public Vault distribution can only coordinate manual native copies. It must not claim actual credential availability until the destination vault has a verified native credential.

## Remaining owner actions

No passwords, private keys, export files or recovery codes should be sent through chat. A live acceptance test would require the owner to perform native unlock/export/import/provider verification locally using disposable authorized accounts and then report the non-secret result.

Before any code expansion, choose one architecture:

1. **Assisted native transfer:** retain current constraints and accept the remaining local authorization steps.
2. **Native Bitwarden organization:** approve an isolated organization/collection proof of concept and its licensing/backend requirements.
3. **New client-side cryptographic transfer subsystem:** approve security architecture, threat modeling and independent review; this is not a minor extension of the current coordinator.

## Deployment readiness

**Not ready for the requested automated transfer release.** The existing SPR release remains preserved and deployable within its tested scope. No new multi-account transfer code should be deployed until the owner chooses an allowed architecture and the remaining live provider tests are completed.

