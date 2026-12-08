# SPR Enterprise — Current Native Transfer Blocker

**Date:** 2026-12-06
**Status:** Architecture blocker documented; no code or deployment changes made

## Current problem

SPR can prepare and authorize a credential-transfer request, but it cannot safely complete an unattended copy of an actual passkey from one independent Bitwarden account to another.

The requested behavior is:

1. An employee creates a native passkey.
2. SPR automatically copies that real credential into the CEO vault.
3. The CEO can authenticate with the copied passkey.
4. The CEO can distribute usable copies through the Public Vault.
5. Employees do not need to repeatedly perform native export/import operations.

The first and fourth steps require actual encrypted vault data, not SPR metadata. That is where the current architecture stops.

## Technical cause

Bitwarden's native export/import workflow is local and user-authorized:

- The source account must be unlocked.
- Export requires local confirmation and, for portable encrypted JSON, an export password.
- The destination account must be unlocked.
- Import requires local confirmation and destination vault access.
- Imported items receive new destination records and require duplicate reconciliation.
- Provider registration/authentication still occurs through the native Bitwarden authenticator.

The pinned Bitwarden client does not expose a supported one-item, cross-account passkey-copy service. Its built-in vault-item transfer service moves personal items into an organization after confirmation; it does not copy a selected passkey between two independent employee accounts.

The web clone flow also explicitly warns that passkeys are not carried over.

## What would be required to force full automation

A fully unattended implementation would have to do one or more of the following:

- receive or store employee master passwords;
- receive or store export passwords;
- keep unrestricted source and destination vault sessions alive;
- decrypt passkey private-key material in a custom service;
- re-encrypt and import the credential using custom cross-account logic;
- bypass native confirmation or user-verification steps.

Those actions would create central credential custody, bypass Bitwarden's trust boundary, and expose all employee passkeys if SPR or the server were compromised. They are not acceptable for this project.

## What SPR already supports

The current SPR transfer coordinator safely supports:

- CEO authorization checks;
- employee and destination permission checks;
- pending native-copy requests;
- individual, selected, full-vault and Public Vault coordination records;
- duplicate pending/verified-copy prevention;
- cancellation and retry state;
- native-observation reconciliation;
- audit events;
- explicit distinction between metadata and actual credential availability.

It intentionally does **not** receive vault passwords, export passwords, private keys, decrypted export files, provider tokens, challenges or raw WebAuthn responses.

## Verification evidence

The pinned Bitwarden source was inspected in these areas:

- `apps/cli/src/tools/export.command.ts`
- `apps/cli/src/tools/import.command.ts`
- `apps/cli/src/vault.program.ts`
- `libs/tools/export-vault-core/src/services/individual-vault-export.service.ts`
- `libs/tools/export-vault-core/src/services/org-vault-export.service.ts`
- `libs/importer/src/services/import.service.ts`
- `libs/importer/src/importers/bitwarden/bitwarden-password-protected-importer.ts`
- `libs/importer/src/importers/bitwarden/bitwarden-encrypted-json-importer.ts`
- `libs/vault/src/services/default-vault-items-transfer.service.ts`
- `apps/web/src/app/vault/services/vault-item-actions.service.ts`

Focused native tests passed:

| Suite | Result |
|---|---:|
| Vault item transfer service | 42/42 passed |
| Individual and organization export services | 46/46 passed |
| Import and Bitwarden encrypted/password-protected import services | 59/59 passed |

These tests verify local client behavior. They do not prove live Microsoft or PlayStation authentication.

## Exact constraint preventing completion

The following requirements cannot all be satisfied at once:

- actual cross-account passkey copying;
- fully unattended one-button automation;
- no employee master-password, export-password or vault-key custody;
- no additional Bitwarden organization backend or subscription;
- no change to Bitwarden's authenticator or encryption boundary.

The blocker is not a missing SPR database field. It is the absence of a supported native cross-account operation combined with the requirement not to centralize secrets.

## Safe alternatives

### Option 1 — Assisted native transfer

Keep the current SPR architecture. SPR prepares the operation, opens/guides the native workflow, tracks status and audits completion. Users perform source export, destination import and provider verification locally.

This preserves Bitwarden security and requires no additional server, but it is not fully unattended.

### Option 2 — Native organization-owned credentials

Use Bitwarden organization-owned login items and collections. Authorized employees can use the same company-owned credential through native synchronization without copying it into every personal vault.

This is the correct architecture for a real shared Public Vault, but it requires the applicable Bitwarden organization backend and licensing.

### Option 3 — New security-reviewed transfer architecture

Design a separate client-side cryptographic transfer protocol with explicit source and destination unlock/approval. This would be a new security-critical subsystem and would require independent security review, threat modeling and owner approval.

It cannot safely be added as a minor change to the current SPR coordinator.

## Current recommendation

Under the existing zero-cost/no-new-server constraints, retain assisted native export/import and do not claim that Public Vault metadata is a usable credential.

If actual shared Public Vault credentials and minimal manual work are more important than those constraints, approve an isolated Bitwarden organization proof of concept instead of weakening SPR's vault boundary.

