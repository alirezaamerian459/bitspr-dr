# SPR — Corrective Architecture Investigation

**Date:** 2026-12-06  
**Status:** Investigation complete; no application, extension, database, or deployment changes made  
**Scope:** Native Bitwarden vault operations, authorized client-side coordination, cross-account transfer, and organization sharing

## Executive conclusion

The supported native workflow can copy credentials between accounts, but it cannot safely be turned into a fully unattended SPR server operation under the current constraints.

The limiting boundary is Bitwarden's local vault trust model:

- Export and import run in an unlocked local account context.
- Password-protected exports require a user-supplied export password.
- Import requires an unlocked destination vault and explicit confirmation.
- SPR has no supported public API for copying one decrypted passkey from one account to another.
- A server cannot perform those operations without receiving vault passwords, decrypted data, private keys, or unrestricted vault sessions.
- Native organization sharing provides real shared credentials, but requires a Bitwarden organization backend and its applicable plan/license. The existing SPR service is not a Bitwarden organization backend.

Therefore, all of these requirements cannot be met simultaneously:

1. actual usable cross-account passkey copies;
2. one-button unattended transfer and Public Vault distribution;
3. no employee master-password/vault-key custody;
4. no additional Bitwarden organization backend or subscription;
5. no change to Bitwarden's authenticator or encryption boundary.

The safe result is an **assisted native transfer**: SPR prepares and authorizes the operation, opens or guides the native Bitwarden workflow, prevents duplicate coordination records, tracks completion, and records audit state. The employee still performs the native export/import confirmation and any provider verification.

If the actual Public Vault requirement is more important than the zero-cost/no-new-backend constraint, the supported solution is native Bitwarden organization-owned items in shared collections. If zero cost and the current server are non-negotiable, manual password-protected export/import remains the only supported way to make an actual copy.

## Preserved baseline

No code or deployment files were changed for this investigation. The following remain frozen:

- Original Bitwarden FIDO2 authenticator and cryptographic implementation.
- SPR exact-account passkey resolver.
- CEO and employee management, permissions, device approval and audit paths.
- Existing native/external credential mode.
- Existing transfer-coordination backend and Public Vault metadata model.
- Ubuntu, Docker, SQLite and .NET staging deployment.
- Experimental central signing disabled by the normal staging configuration.

The current transfer coordinator is deliberately not treated as a credential-copy engine. Its verified responsibilities are preparation, authorization, duplicate prevention, status tracking and audit; it does not decrypt vaults, handle export passwords, extract private keys or sign provider assertions.

## Source audit evidence

The pinned `bitwarden-clients/` checkout was inspected at the current project revision. Relevant source files are:

### Export

- `apps/cli/src/tools/export.command.ts`
- `apps/cli/src/vault.program.ts`
- `libs/tools/export-vault-core/src/services/individual-vault-export.service.ts`
- `libs/tools/export-vault-core/src/services/org-vault-export.service.ts`
- `libs/tools/export-vault-core/src/services/vault-export.service.ts`

The CLI supports `json`, `encrypted_json` and `zip` formats. Password-protected JSON is produced locally. Account-restricted exports use the account or organization encryption context and are not portable to an unrelated account. The individual export service iterates the eligible vault ciphers; no public one-item selective-export method was found. Organization export can scope managed collections, but it remains an organization export, not a one-cipher cross-account copy operation.

### Import

- `apps/cli/src/tools/import.command.ts`
- `apps/cli/src/vault.program.ts`
- `libs/importer/src/services/import.service.ts`
- `libs/importer/src/importers/bitwarden/bitwarden-password-protected-importer.ts`
- `libs/importer/src/importers/bitwarden/bitwarden-encrypted-json-importer.ts`
- `libs/importer/src/importers/bitwarden/bitwarden-json-importer.ts`

The CLI checks that the account is unlocked. The importer decrypts the password-protected file locally, then imports through normal vault services and synchronizes. Organization imports additionally check membership and import permissions. Imported cipher IDs are reset, so an import creates destination records and must be reconciled for duplicates.

### Passkey data and native authenticator

- `libs/common/src/vault/models/domain/fido2-credential.ts`
- `libs/common/src/vault/models/domain/login.ts`
- `libs/common/src/vault/models/data/login.data.ts`
- `libs/common/src/vault/models/request/cipher.request.ts`
- `libs/common/src/models/export/cipher-with-ids.export.ts`
- `apps/browser/src/autofill/fido2/services/managed-fido2-authenticator.service.ts`
- `libs/common/src/platform/services/fido2/fido2-authenticator.service.ts`

Passkey fields are represented as encrypted vault values. The native authenticator remains responsible for key generation, user confirmation, user verification, RP/origin checks, counters, attestation and assertions. The browser clone flow explicitly warns that passkeys are not carried over; it is not a cross-account passkey-copy mechanism.

The source audit found no supported service that accepts a source-account cipher, decrypts it, re-encrypts it for a different account, and imports it as one selected passkey while preserving all normal confirmation boundaries.

### Licensing

`bitwarden-clients/LICENSE.txt` states that the repository is generally GPLv3 unless a path/header says otherwise, and that `bitwarden_license` material is governed by the Bitwarden License. Trademarks and branding are not granted by the source license. Any employee distribution, server reuse, or branding change needs a separate legal/licensing review; this report is not legal advice.

## Capability findings

| Operation | Native support | Safe SPR automation boundary | Result under current constraints |
|---|---|---|---|
| Create/authenticate a passkey | Yes, in native Bitwarden FIDO2 services | Keep resolver and authorization checks around native calls | **Supported and preserved** |
| Export a full personal vault | Yes, from an unlocked local account | Prepare instructions/status; never receive the export password or decrypted file | **Assisted only** |
| Import a full vault | Yes, into an unlocked destination account | Prepare destination assignment and verify completion after the user imports | **Assisted only** |
| Export one selected passkey | No public one-item export interface found | No safe native call to invoke | **Not supported** |
| Copy one passkey between accounts | No public cross-account copy service | Would require custom decrypt/re-encrypt/import logic and explicit source/destination unlocks | **Not implemented; security review required** |
| Copy a full vault | Possible through password-protected export/import | Employee must enter export/import password and confirm locally | **Manual native workflow works** |
| Share one organization-owned item | Yes through native organization collections | Manage membership/collection policy; leave vault crypto to Bitwarden | **Supported only with a Bitwarden organization backend** |
| Public Vault metadata | Implemented in SPR | Track assignments and status | **Metadata only; not a usable credential by itself** |
| Provider registration/authentication | Native Bitwarden workflow | Observe non-secret completion and enforce SPR assignment | **Supported; provider confirmation remains local** |
| Provider credential revocation | Not controlled by SPR metadata | Block future SPR use only; do not claim provider deletion | **Limited** |

## What can be coordinated safely from the client

An extension-side coordinator could reduce navigation and repeated clicks without changing the authenticator:

1. CEO selects a source record and destination employee.
2. SPR creates a pending transfer with an opaque correlation ID.
3. The extension opens the native export/import workflow in the correct account context.
4. The user confirms vault unlock, export password, destination import and any provider verification in Bitwarden's UI.
5. SPR receives only non-secret completion evidence or a native binding observation.
6. SPR verifies assignment, deduplicates the coordination record and updates the audit state.

This is a **guided/assisted workflow**, not unattended transfer. It must never read or transmit the export password, master password, vault key, decrypted export contents, private key, challenge, raw WebAuthn response, cookie or provider token.

The existing transfer button and coordinator already cover steps 1, 5 and 6 at the management layer. Steps 2–4 remain native user-authorized operations by design.

## Why a server-side transfer engine is not acceptable

A server-side implementation would need at least one of the following:

- the employee's master password or export password;
- an unlocked vault session or account encryption key;
- decrypted passkey material;
- a custom import endpoint that bypasses the normal local vault and confirmation flow.

Each option would violate the project's stated security boundary, create a high-value credential-custody target, and still would not guarantee provider acceptance or revoke credentials already copied to a device. Encrypting the file at rest does not solve the destination-unlock and user-confirmation requirement.

## Architecture comparison

### A. Existing SPR coordinator plus native Bitwarden authenticator

**Advantages:** zero new infrastructure, preserves current Microsoft/PSN-compatible authenticator, preserves existing resolver and management UI, keeps private keys in Bitwarden vaults, and provides audit/authorization/duplicate tracking.

**Limitations:** individual and full-vault copies require native user actions; Public Vault remains metadata-only unless each employee receives a native copy; SPR cannot delete provider credentials or existing provider sessions.

**Recommendation:** retain as the default architecture under current constraints. Only add a guided client-side wizard after separate owner approval and security review.

### B. Client-side native coordination in the customized extension

**Advantages:** can reduce navigation, launch the right native pages, use already unlocked local account context, and keep decryption local.

**Limitations:** no supported public one-item cross-account API; explicit export/import passwords and confirmations cannot be silently supplied; extension automation must not inspect or transport plaintext vault data; browser/account switching and failure recovery are complex.

**Recommendation:** feasible only as assisted UX. It cannot satisfy the requested unattended one-button transfer without new security-sensitive code and review.

### C. Native Bitwarden organization and collections

**Advantages:** organization-owned encrypted items, employee identities, collection permissions, reassignment, synchronization, and normal authenticator behavior. A shared item remains usable by authorized members without copying the private key into each personal vault.

**Limitations:** requires a Bitwarden organization service and its applicable plan/license. Employees may cache authorized encrypted data locally; removing membership does not erase copies already retained offline or terminate provider sessions. CEO administration is organizational control, not plaintext private-key custody.

**Recommendation:** this is the correct technical solution for a real Company Public Vault if the owner relaxes the “no additional Bitwarden backend/subscription” constraint.

### D. Manual password-protected export/import (current proof)

**Advantages:** uses supported encrypted formats, requires no new server, and has already produced an owner-reported successful destination PSN authentication in the project POC.

**Limitations:** full-vault rather than safe one-item transfer, manual password handling, duplicate reconciliation, no unattended distribution, and no provider-side revocation guarantee.

**Recommendation:** acceptable for controlled migration and testing, not an enterprise one-button distribution mechanism.

## Organization-sharing alternative

The supported organization model is the only inspected path that directly satisfies “one company credential usable by multiple authorized employees” without copying the private key into each personal vault. The CEO should create the credential as an organization-owned login item in a restricted collection, grant employees collection access, and remove membership or collection access during offboarding.

This does **not** satisfy the current zero-cost/no-additional-server constraint for a general employee population. Official Bitwarden documentation describes the Free organization as limited to a small shared-vault scenario, while larger Teams/Enterprise organization features are paid. Official self-hosting requires the Bitwarden server deployment and an applicable organization plan/license. The current SPR API cannot substitute for that organization synchronization service.

Relevant official documentation:

- [Encrypted exports](https://bitwarden.com/help/encrypted-export/)
- [Passkeys in Bitwarden](https://bitwarden.com/help/storing-passkeys/)
- [Organizations and shared vaults](https://bitwarden.com/help/about-organizations/)
- [Collection management](https://bitwarden.com/help/collection-management/)
- [Collection permissions](https://bitwarden.com/help/collection-permissions/)
- [About collections](https://bitwarden.com/help/about-collections/)
- [Self-host an organization](https://bitwarden.com/help/self-host-an-organization/)

## Exact unresolved constraint

The unsatisfied requirement is not a missing SPR database field or transfer-status endpoint. It is the combination of:

> “Actual shared/cross-account passkey use with one-button unattended copying, while no server may hold vault secrets, no native authenticator may be changed, and no Bitwarden organization backend or subscription may be added.”

Bitwarden's supported interfaces deliberately require the user-controlled local cryptographic context. Removing that manual boundary would mean creating a new credential-transfer/security system rather than coordinating Bitwarden's existing one.

## Recommended next action

Choose one of these explicitly before any further implementation:

1. **Keep current constraints:** accept assisted native export/import. Freeze the transfer backend and, only if approved, implement a narrow guided wizard that never handles secrets. Keep Public Vault marked metadata-only until each destination has a verified native copy.
2. **Prioritize a real Public Vault:** approve a separate proof of concept using a licensed Bitwarden organization backend and shared collections. Keep SPR as the resolver, policy/audit and exact-account-selection overlay. Do not migrate the working deployment without a new owner-approved plan.
3. **Prioritize one-button unattended transfer:** approve a dedicated security architecture and independent protocol review. This would be a new product boundary, not a small SPR feature, and would require revisiting the no-secret-custody and no-authenticator-change constraints.

No implementation or deployment is recommended until the owner selects option 1, 2 or 3. Under the current constraints, the safe recommendation is option 1.

## Verification record

Commands used during this investigation were read-only source checks, including file existence checks and `rg` searches over the export, import, passkey model, FIDO2 and clone-service paths. No credentials, export files, private keys, tokens or raw WebAuthn data were read or written. Existing application/managed-transfer test results remain those recorded in the prior reports; no new production or staging deployment was performed for this investigation.

