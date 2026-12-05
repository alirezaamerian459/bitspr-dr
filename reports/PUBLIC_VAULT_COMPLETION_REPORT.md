# SPR Enterprise — Public Vault Completion Report

**Date:** 2026-12-05  
**Scope:** Actual company-owned/shared passkey availability, Public Vault authorization, and supported Bitwarden organization reuse  
**Release status:** **Not complete for the original shared-credential requirement**

## Executive result

The current SPR Public Vault implementation is a safe metadata and authorization layer. It is not an encrypted shared-credential vault. A public record can be visible to active employees and can pass SPR policy checks, but the original Bitwarden authenticator can only sign when the employee's local encrypted Bitwarden vault contains the corresponding private key.

The source audit confirms that Bitwarden already has the required organization-owned cipher, collection, organization-key, membership, and encrypted-sync mechanisms. The simplest secure path is therefore to integrate SPR management with a supported Bitwarden organization/collection deployment and keep SPR as the policy, assignment, audit, and exact-selection layer. Implementing that path is a major architecture/server integration and is intentionally **not started** without owner approval.

No private keys were exported, copied into SPR, or used by a central signer. The original Bitwarden authenticator and Smart Passkey Resolver remain unchanged by this work.

## P0 — Baseline and preservation

| Check | Result | Evidence |
|---|---|---|
| Baseline source revision | PASS | `bacd215de851698b967d184539e83c1a06426c06` |
| Existing work preserved | PASS | Dirty worktree inspected; no reset, checkout, or destructive cleanup performed |
| Metadata Public Vault migration retained | PASS | `20261205120000_AddPublicVaultMetadata` and model snapshot present |
| Existing Windows Hello and deployment work retained | PASS | Existing modified/untracked files preserved |
| Git checkpoint | **BLOCKED** | `git add -A`/`git commit` failed: `Unable to create '.git/index.lock': Permission denied`; no index changes were made |
| Production deployment | NOT PERFORMED | Staging-only scope preserved |

The worktree contains broader previously uncommitted SPR changes in addition to the Public Vault changes. They were not discarded or silently rewritten. The intended checkpoint is a local commit of the complete preserved worktree, not a partial commit that would make the repository appear clean while omitting required changes. The verified baseline is the current HEAD (`bacd215de851698b967d184539e83c1a06426c06`) plus the unchanged dirty worktree listed by `git status --short`; the report itself has SHA-256 `FDD414BAE5C26D243A753E2B6A230B1F08EB68F76411BFDD58389557C24B19E8`.

## What is implemented now

### SPR metadata Public Vault

- `CredentialRow.IsPublic` and migration `20261205120000_AddPublicVaultMetadata`.
- Administrator-only visibility transition with current-password confirmation.
- Public records visible to active employees through SPR metadata endpoints and the dashboard.
- Active public records accepted by SPR authorization, while exact RP ID, HTTPS origin, account matching, employee state, device/session state, and permission checks remain enforced.
- Removing public visibility restores assignment-only authorization.
- Audit events and public-vault counts exclude public records from private “unassigned” totals.
- The UI explicitly states that an employee still needs an eligible native Bitwarden credential.

This is intentionally metadata-only. It does not make a CEO-created native passkey usable on a device that does not already possess the corresponding encrypted Bitwarden cipher.

### Existing native authentication preserved

The pinned Bitwarden client still performs the provider-facing operation. In `bitwarden-clients/libs/common/src/platform/services/fido2/fido2-authenticator.service.ts`:

- `makeCredential` asks for Bitwarden user confirmation, generates the key pair, stores the FIDO2 credential in the login cipher, and returns the attestation.
- `getAssertion` resolves an eligible local cipher, decrypts it, requires the existing verification/reprompt behavior, and signs the assertion with the local private key.
- The Smart Passkey Resolver remains a selection step; it is not a key-transfer mechanism.

The FIDO2 credential models (`libs/common/src/vault/models/domain/fido2-credential.ts`, `data/fido2-credential.data.ts`, and `view/fido2-credential.view.ts`) contain the encrypted key material in the cipher view. SPR must never receive or store that material.

## Native Bitwarden organization-sharing audit

The local Bitwarden source and pinned client provide the building blocks needed for a real shared company vault:

| Capability | Source evidence | Finding |
|---|---|---|
| Move a cipher into an organization | `libs/common/src/vault/services/default-cipher-encryption.service.ts` (`moveToOrganization`) | Existing client operation changes the cipher to organization ownership and re-encrypts it through the SDK. |
| FIDO2 key preservation during move | `libs/common/src/vault/services/default-cipher-encryption.service.spec.ts` (`re-encrypt any fido2 credentials`) | The supported path includes FIDO2 credentials in the encrypted cipher; it does not export raw keys. |
| Organization-key encryption | `libs/common/src/vault/services/cipher.service.ts` and `types/key` | Organization ciphers are decrypted with an organization key obtained by the client key service. |
| Collection assignment | `cipher.service.ts`, collection services, and `collectionIds` handling | Ciphers are assigned to collections; collection membership controls which users receive them. |
| Encrypted synchronization | `.local/bitwarden-server/src/Api/Vault/Controllers/SyncController.cs` | Sync returns organization membership, collections, collection-cipher mappings, and authorized ciphers. |
| Employee-visible organization ciphers | `.local/bitwarden-server/src/Core/Vault/Queries/OrganizationCiphersQuery.cs` | Users receive organization ciphers through collection assignment, not through a metadata-only side channel. |
| Collection administration | `.local/bitwarden-server/src/Api/AdminConsole/Public/Controllers/CollectionsController.cs` | Organization-authorized collection APIs already exist. |
| Membership and permissions | Bitwarden Admin Console organization/member/group controllers and client organization services | Existing organization membership/role/access controls must remain the authority. |

### Security consequence

The supported model is encrypted organization-cipher synchronization. Each authorized employee receives an encrypted organization cipher and obtains the organization key through the normal Bitwarden key-management flow. The local Bitwarden authenticator can then decrypt the FIDO2 credential and sign normally. SPR cannot safely reproduce this by copying a key or by returning metadata from its own API.

## Recommended integration architecture (approval required)

1. Run a supported, isolated Bitwarden organization/server endpoint for company vault data using the pinned/licensed components.
2. Create a **Company Public Vault** collection owned by the organization.
3. Add employees as independent organization members with least-privilege collection access.
4. Have the CEO create or move the native Bitwarden login cipher into that collection using the existing Bitwarden client operation.
5. Let Bitwarden perform organization-key encryption and encrypted synchronization to authorized employee clients.
6. Keep SPR as the management/policy plane: employee state, device/session approval, RP/origin rules, exact account hints, audit, public-vault assignment, and resolver preselection.
7. Add only a narrow integration boundary (organization/cipher/collection identifiers and status); never send FIDO2 key values, passwords, tokens, challenges, or raw WebAuthn responses to SPR.

This architecture satisfies the actual shared-credential requirement without replacing the authenticator. It also preserves the important limitation: a user may retain an encrypted cached copy while authorized, and an already-established provider session or provider-side credential is not revoked merely by removing SPR access.

### Alternatives rejected

- **Current metadata-only Public Vault:** safe but cannot provide the private key to another device; does not meet the requirement.
- **SPR central signer/private-key custody:** prohibited for this phase; it would create a new security-critical authenticator, require independent protocol/security review, and has not demonstrated Microsoft/PSN compatibility.
- **Raw private-key export/copy between employees:** prohibited; breaks Bitwarden's cryptographic boundary and creates uncontrolled copies.

## Transfers and offboarding

Supported organization-cipher reassignment can cover employee→employee, employee→Public Vault, Public Vault→employee, selected credentials, and full collection transfers once the organization integration exists. Existing personally owned ciphers require a supported move/re-encryption or provider-supported replacement; changing an SPR row is not a transfer.

After removal or suspension:

- future sync and SPR authorization should deny the employee;
- a device may retain an encrypted/offline cache until Bitwarden lock/key removal behavior takes effect;
- previously copied credentials, exported secrets, or existing Microsoft/PSN sessions cannot be revoked by SPR metadata alone;
- provider-side credential deletion remains a separate provider operation.

These limitations must be shown in the CEO UI and onboarding/offboarding procedures.

## Functional acceptance matrix

| Requirement | Status | Reason/evidence |
|---|---|---|
| CEO places an active metadata record in Public Vault | **PASSED** | Existing application checks and API/dashboard implementation |
| Active employee sees public metadata | **PASSED** | Public visibility tests; 63 application assertions total |
| Removing public visibility restores assignment enforcement | **PASSED** | Focused application test |
| Company-owned encrypted passkey syncs to a second employee | **BLOCKED** | Bitwarden organization server/key integration is not part of SPR staging |
| Second employee authenticates with the shared credential | **NOT TESTED/BLOCKED** | No supported organization cipher was delivered to the second client |
| Unauthorized employee is denied | **PASSED for SPR metadata policy** | Existing active-state/assignment checks; provider credential revocation is separate |
| Employee-to-employee/full vault transfer | **BLOCKED** | Requires organization collections and ownership transfer integration |
| Microsoft provider registration/authentication through Public Vault | **NOT TESTED** | Requires authorized disposable accounts and integrated encrypted organization sync |
| PlayStation provider registration/authentication through Public Vault | **NOT TESTED** | Same limitation |
| Original Bitwarden authenticator unchanged | **PASSED** | No authenticator or cryptographic source changes made here |
| Linken Sphere compatibility | **SEPARATE / NOT TESTED** | Kept outside Public Vault scope |

## Verification run

Previously executed local checks remain green:

- `dotnet10 build enterprise/src/Spre.Api/Spre.Api.csproj --no-restore` — passed, 0 warnings/errors.
- `dotnet10 run ... Spre.Application.Checks --no-build` — passed, 63 assertions.
- `dotnet10 run ... Spre.Migrations.Checks --no-build` — passed, 6 assertions; all 9 migrations discovered/applied.
- `dotnet10 run ... Spre.Managed.Checks --no-build` — passed, 30 assertions.
- `node --check enterprise/src/Spre.Api/wwwroot/app.js` — passed.
- `node --test enterprise/test/dashboard.test.cjs` — passed, 8/8.

No live provider test is claimed by this report. No Ubuntu deployment was changed for this feature.

## Licensing and distribution

The local Bitwarden server checkout's `LICENSE.txt` states that the repository contains AGPL-3.0 code and separately identified Bitwarden License/source-available code. The exact files selected for deployment, any commercial modules, Bitwarden branding, and employee distribution model require a licensing review before release. This report does not grant permission to redistribute or remove attribution.

## Decision and next action

The metadata Public Vault should remain in place as a policy/audit view, but it must not be advertised as a usable shared passkey vault. The next implementation step requires owner approval for the recommended Bitwarden organization/server integration and a separate isolated staging environment. Until that approval and licensing review are complete, the shared-credential requirement remains **not implemented**, central signing remains disabled, and production rollout remains blocked.

