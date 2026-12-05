# SPR Enterprise — Native Credential Transfer Acceptance

Date: 2026-12-05  
Status: **SOURCE-VALIDATED; LIVE DESTINATION ACCEPTANCE BLOCKED**

## Executive result

The proposed architecture is technically viable for a **one-off, user-authorized passkey copy** using Bitwarden's existing password-protected JSON export/import. It does not provide an ongoing shared Public Vault, server-side CEO custody, or guaranteed provider revocation.

No SPR runtime code, UI, authenticator, cryptographic implementation, database, or Ubuntu deployment was changed for this assessment. Adding a second transfer engine would duplicate Bitwarden's supported encrypted export/import path and would violate the current functionality freeze.

The required live proof — two disposable company accounts, separate profiles, a controlled relying party, and successful destination authentication — was not available in this run. Therefore individual transfer, destination authentication, full-vault migration, and Public Vault acceptance remain **BLOCKED/NOT TESTED**, not complete.

## Selected architecture

### Supported one-off migration path

1. The source account uses the native Bitwarden client to create a **password-protected encrypted JSON export**.
2. The encrypted file is transferred through an approved private channel; the export password is delivered separately and is never logged or sent to SPR.
3. The destination account imports the file with the native Bitwarden client.
4. Bitwarden decrypts the export locally, creates a new destination cipher, re-encrypts the FIDO2 fields with the destination vault key, and synchronizes normally.
5. SPR records an administrative transfer intent/result only after the owner verifies the destination credential through the normal provider flow.

This keeps the original Bitwarden authenticator and avoids a second server or subscription. It is a migration workflow, not shared-vault synchronization.

### What is not selected

- **Account-restricted encrypted export:** cannot be imported into another account; it is bound to the originating account key.
- **Plain JSON export:** technically carries passkey fields but exposes decrypted key material outside the vault and is rejected by this project.
- **SPR metadata copy:** does not copy a native credential and cannot authenticate.
- **Central SPR signer:** remains disabled and is not a transfer mechanism.
- **Public Vault made from independent imports:** would create multiple copies, not a company-owned synchronized collection.

## Source-code findings

The pinned Bitwarden client already contains the required serialization and encryption path:

| Capability | Source evidence | Finding |
| --- | --- | --- |
| FIDO2 export model | `libs/common/src/models/export/fido2-credential.export.ts` | Serializes `credentialId`, RP ID, user handle/name, counter, discoverability and key material. |
| Login export | `libs/common/src/models/export/login.export.ts` | Includes `fido2Credentials` in JSON exports. |
| Native export | `libs/tools/export-vault-core/src/services/individual-vault-export.service.ts` | Builds decrypted JSON, then wraps it in a password-protected encrypted export. |
| Organization export | `libs/tools/export-vault-core/src/services/org-vault-export.service.ts` | Exports organization ciphers/collections using organization keys; requires an organization backend. |
| Password-protected import | `libs/importer/src/importers/bitwarden/bitwarden-password-protected-importer.ts` | Derives an export key from the supplied password, decrypts locally, then invokes the normal JSON importer. |
| Encrypted import | `libs/importer/src/importers/bitwarden/bitwarden-encrypted-json-importer.ts` | Account-restricted files validate against the active account or organization key. |
| Native authenticator | `libs/common/src/platform/services/fido2/fido2-authenticator.service.ts` | Remains responsible for user verification, signing, counters, vault access and provider-facing WebAuthn. |

The import path resets the item ID and organization/collection linkage before inserting the destination item. This prevents accidental identity collision but means the destination receives a new cipher record. The FIDO2 credential fields are preserved in the imported login and then encrypted by the destination vault.

## Official capability and licensing evidence

- Bitwarden documents that passkeys are included in JSON exports and can be imported: [Passkeys](https://bitwarden.com/help/storing-passkeys/).
- Bitwarden documents that password-protected encrypted exports can be imported into another account, while account-restricted exports cannot: [Export Vault Data](https://bitwarden.com/pdf/help-export-your-data.pdf#page=4).
- Organization-owned items and collections are the supported ongoing sharing model: [Organizations Quick Start](https://bitwarden.com/en-gb/help/getting-started-organizations/).
- The client repository is GPL-3.0 by default. Bitwarden server modules under `/bitwarden_license` have separate source-available terms; the official license FAQ states that production use of those commercial modules requires a paid subscription: [Bitwarden license FAQ](https://github.com/bitwarden/server/blob/main/LICENSE_FAQ.md).

The one-off export/import path does not require a Bitwarden organization subscription. It still requires compliance with the client license, notices and Bitwarden trademark rules. This report is not legal advice.

## Acceptance matrix

| Requirement | Result | Evidence or blocker |
| --- | --- | --- |
| Existing SPR functionality preserved | **PASSED** | No runtime/UI/authenticator/deployment changes made; prior regression evidence remains valid. |
| Existing UI preserved | **PASSED** | No UI files changed. |
| Original Bitwarden authenticator unchanged | **PASSED** | No authenticator files changed. |
| Native passkey export includes FIDO2 data | **PASSED (source)** | `Fido2CredentialExport` and `LoginExport` include the FIDO2 fields. |
| Password-protected encrypted import decrypts locally | **PASSED (source/tests)** | Importer and vault-export tests passed; see verification below. |
| Cross-account individual passkey transfer | **BLOCKED** | Live two-account export/import proof was not available. |
| Destination provider authentication | **NOT TESTED** | Requires an authorized disposable provider account and controlled RP. |
| Credential identity/RP preservation | **NOT TESTED** | Source fields are preserved, but provider acceptance must be demonstrated. |
| Full employee-vault transfer | **NOT TESTED** | Requires a real destination account and duplicate/conflict test set. |
| Destination vault preservation | **NOT TESTED** | Must verify existing destination ciphers remain intact after import. |
| Employee isolation | **NOT TESTED for this path** | Independent accounts provide isolation, but no SPR-mediated transfer run occurred. |
| Ongoing Company Public Vault | **BLOCKED** | Independent imports are copies. Ongoing shared access needs organization collections/synchronization. |
| Source credential may remain | **POSSIBLE, WITH LIMITATIONS** | Copying leaves the source item, but creates a cloned credential with independent local counter state. |
| No additional self-hosted server for one-off migration | **SUPPORTED (architecture)** | Native export/import is client-mediated. |
| No recurring Bitwarden subscription for one-off migration | **SUPPORTED (subject to licensing review)** | No organization service is required for the basic export/import path. |
| Running SPR deployment uninterrupted | **PASSED** | No deployment or server operation was performed. |

## Security and protocol limitations

### Export-file handling

The password-protected file is encrypted, but the source client necessarily decrypts the vault locally before wrapping the export. The export password and file must therefore be handled as sensitive material, kept off SPR logs and removed after verified import. Plain JSON is not an acceptable implementation path.

### Credential cloning and signature counters

The imported credential retains the source credential identity/key material while each local vault has its own counter state. If both source and destination use the credential, the relying party may observe a non-increasing `signCount` and treat it as a possible cloned authenticator. WebAuthn defines this as a signal that a cloned credential may exist; provider behavior must be tested before company rollout. See the [WebAuthn signature-counter guidance](https://www.w3.org/TR/webauthn-3/#sctn-signature-counter-considerations).

### Revocation

SPR can revoke its own authorization, assignment, device and session. It cannot erase a destination's already-imported local copy, terminate an existing Microsoft/PSN session, or revoke the provider credential unless the provider's own account controls are used.

### Ongoing sharing

Independent copies do not receive later source updates and cannot provide reliable centralized offboarding. A real Public Vault requires organization-owned ciphers, collections, encrypted organization-key synchronization and membership enforcement. That requires a Bitwarden organization backend and a separate licensing/deployment review, which this prompt explicitly asks us to avoid unless proven necessary.

## Verification executed

Commands run against the pinned client checkout:

```text
npm.cmd run test --workspace @bitwarden/importer -- --runInBand --runTestsByPath src/importers/bitwarden/bitwarden-encrypted-json-importer.vectors.spec.ts
  20/20 passed

npm.cmd run test --workspace @bitwarden/vault-export-core -- --runInBand --runTestsByPath src/services/org-vault-export.service.spec.ts src/services/individual-vault-export.service.spec.ts
  46/46 passed

npm.cmd run test --workspace @bitwarden/importer -- --runInBand --runTestsByPath src/importers/bitwarden/bitwarden-password-protected-importer.spec.ts src/importers/bitwarden/bitwarden-csv-importer.spec.ts
  32/32 passed
```

These tests verify the client export/import code and encrypted FIDO2 field handling. They do **not** prove that Microsoft, PlayStation or another provider accepts a copied credential.

Previously recorded SPR checks remain unchanged: native Microsoft/PSN owner-supervised flows, the automatic resolver, enterprise authorization/lifecycle suites, dashboard tests, recovery checks and Ubuntu staging health. They were not repeated because this transfer assessment made no runtime change.

## Required live proof before integration

The following must be performed with two disposable company-controlled Bitwarden accounts, two separate browser profiles and a controlled WebAuthn relying party:

1. Register a passkey in source Account 1 with the native authenticator.
2. Authenticate once from Account 1 and record provider acceptance.
3. Create a password-protected encrypted JSON export containing only the test cipher.
4. Import it into Account 2 using the native client.
5. Confirm Account 2 contains the passkey field and can authenticate to the same relying party.
6. Confirm Account 2's existing items remain unchanged.
7. Exercise duplicate handling and retry after a failed import.
8. Use both copies and record provider counter behavior.
9. Remove the SPR assignment and separately test provider/session behavior.
10. Repeat with a complete synthetic company vault, excluding personal items.

Until step 5 succeeds against a real controlled relying party, SPR must not mark a transfer complete or change existing assignment semantics.

## Implementation and deployment decision

No integration was implemented in this turn. That is intentional: the mandatory destination-authentication gate is not satisfied, and SPR cannot obtain a source vault's export without a user-authorized Bitwarden operation. Implementing an endpoint that only changes SPR assignments would falsely claim a completed transfer.

The next implementation, after live proof and owner approval, should be a narrow transfer state/audit adapter around the existing Bitwarden export/import workflow. It may store only non-secret transfer IDs, source/destination account labels, scope, status, timestamps and verification result. It must never accept or persist master passwords, export passwords, private keys, decrypted JSON, WebAuthn responses or provider tokens.

## Final answer to the architecture question

**For one-off individual or full-vault migration:** an additional self-hosted Bitwarden Server is not technically required; Bitwarden's password-protected export/import can carry native passkeys between accounts.

**For a continuously shared Company Public Vault with reliable synchronization and offboarding:** the new architecture is insufficient. Independent imports create cloned copies. A supported organization backend/collection model is still required, or the Public Vault requirement must be reduced to a manually repeated migration workflow.

Production and employee rollout remain blocked pending the live two-account proof, provider acceptance, security review, licensing review and an approved handling process for encrypted export files.
