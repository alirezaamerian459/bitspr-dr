# SPR Enterprise — Automated CEO Master Vault Acceptance

**Date:** 2026-12-06
**Status:** Native-copy automation remains blocked at the Bitwarden trust boundary
**Implementation change:** None; the working SPR application, extension, database and deployment were not modified

## Decision

The requested fully automatic CEO Master Vault, individual-copy and Public Vault workflows cannot be completed safely with the stated constraints.

Bitwarden's supported native transfer surfaces operate in a user-controlled, unlocked local vault context. Password-protected export/import can make an actual copy, but the source export, export password, destination unlock, import confirmation and provider verification remain local user operations. The pinned client contains no supported one-item cross-account passkey-copy service.

The existing SPR transfer coordinator can prepare an authorized native copy, track its state and audit the result. It cannot safely complete the cryptographic copy without handling exactly the secrets and unrestricted sessions that the requirements prohibit.

## Acceptance matrix

| Requirement | Result | Evidence / reason |
|---|---|---|
| Employee-created passkey automatically copied to CEO vault | **BLOCKED** | No supported unattended cross-account copy API; CEO/source vault authorization remains local. |
| CEO Master Vault contains usable credential | **PASSED MANUALLY / BLOCKED AUTOMATION** | Manual password-protected export/import POC was owner-reported successful; automatic population is not supported. |
| CEO authenticates with copied credential | **NOT VERIFIED IN THIS RUN** | Requires a supervised live provider test; source tests cannot prove provider authentication. |
| Existing Transfer button prepares a native copy | **PASSED** | Existing SPR coordinator prepares `IndividualCopy` transfers and tracks native observation. |
| Transfer button completes actual copy unattended | **BLOCKED** | Native export/import requires user-controlled unlock, password and confirmation. |
| Individual native copy | **PASSED MANUALLY / BLOCKED AUTOMATION** | Manual encrypted export/import is supported; no selective cross-account API exists. |
| Full employee-vault copy | **PASSED MANUALLY / BLOCKED AUTOMATION** | Full password-protected export/import is supported locally; SPR cannot run it unattended. |
| Public Vault distributes usable passkeys | **BLOCKED** | Current SPR Public Vault shares metadata/authorization; actual copies still require native operations. |
| Employee isolation and permissions | **PASSED SYNTHETICALLY** | Existing SPR authorization and transfer regression suites remain passing; no live provider test was run here. |
| Original credentials remain intact | **SUPPORTED BY WORKFLOW** | Native import creates destination records; source is not deleted by the assisted copy. |
| Duplicate prevention and retry state | **PASSED** | Existing transfer-coordination tests cover pending/verified duplicate rejection and incremental retry. |
| Original Bitwarden authenticator unchanged | **PASSED** | No client authenticator or cryptographic source was changed in this investigation. |
| Existing SPR deployment uninterrupted | **PASSED** | No staging or production deployment/restart was performed. |

## Native source review

The following pinned Bitwarden services were inspected:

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

Important findings:

1. `bw export`/`bw import` require the active account to be unlocked and use local password handling.
2. Password-protected exports are portable, but the native importer resets item IDs and creates destination records; duplicate reconciliation is required.
3. Individual export services iterate vault data; no public one-item passkey export operation was found.
4. `DefaultVaultItemsTransferService` moves personal ciphers into an organization after explicit confirmation. It does not copy a selected passkey from one independent account to another.
5. The web clone flow explicitly warns that passkeys are not carried over.
6. FIDO2 credential fields remain encrypted vault data and are handled by the native authenticator; SPR must not extract or centrally re-encrypt them without a separate security architecture and review.

## Tests executed

All commands were run against the pinned client checkout with no source changes:

```text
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

These are native client unit tests. They verify source behavior; they do not prove Microsoft or PlayStation provider acceptance.

## Safe maximum automation

The maximum safe implementation under the current constraints is an assisted flow:

1. SPR creates a pending, authorized transfer request.
2. The source user performs native export and enters the export password locally.
3. The destination user unlocks their vault and confirms native import locally.
4. SPR observes non-secret completion evidence, performs duplicate/status reconciliation and records audit state.
5. The user completes provider verification, and SPR records only the resulting non-secret status.

SPR must not receive export passwords, master passwords, decrypted export files, private keys, vault keys, provider tokens, cookies, challenges or raw WebAuthn responses.

## Real Public Vault alternatives

The only supported architecture that directly provides one company-owned passkey to multiple employees without copying it into each personal vault is a Bitwarden organization with organization-owned items and collection permissions. That requires the applicable Bitwarden organization backend and licensing, which conflicts with the current “zero subscription/no additional Bitwarden server” constraint.

If that constraint remains fixed, the Public Vault can only coordinate manual native copies and must not claim that metadata visibility equals credential availability.

## Required owner decision

Before further implementation, select one path:

1. **Keep current constraints:** accept assisted export/import and keep the Public Vault explicitly marked as metadata/authorization coordination until each employee has a verified native copy.
2. **Prioritize actual shared company credentials:** approve an isolated, licensed Bitwarden organization proof of concept using collections and organization-owned items.
3. **Require unattended cross-account copying:** approve a separate security architecture and independent review for local client-side re-encryption and account-context orchestration. This is a new security-critical subsystem, not a safe extension of the current coordinator.

No unfinished transfer automation should be deployed to the running SPR environment.
