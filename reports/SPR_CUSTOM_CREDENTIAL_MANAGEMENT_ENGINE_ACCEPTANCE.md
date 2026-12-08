# SPR Credential Management Engine (SCME) — Acceptance Report

Date: 2026-12-06

Status: **isolated proof of concept only — not deployed and not release-ready**

## Executive result

The Bitwarden client contains a usable, native client-side seam for a narrowly scoped passkey
copy: when both source and destination accounts are already present and unlocked in the same
extension process, SPR can ask the native `CipherService` to decrypt one source login in memory,
retain only the selected FIDO2 credential, and create a new destination login. The destination
write is performed by Bitwarden's normal SDK path and is encrypted with the destination account's
key.

That mechanism is now implemented as an isolated `NativeCredentialCopyService` with focused unit
tests. It is **not connected to the live Transfer button, SPR portal, or production extension
runtime**. Wiring it into those flows requires a secure SPR-member-to-Bitwarden-account binding,
one-time transfer authorization endpoint, and a same-process destination unlock. Those boundaries
are not present in the current deployment, so claiming automatic CEO/Public Vault distribution
would be misleading.

## Architecture

### Native Bitwarden components reused

- `CipherService.getAllDecryptedForIds(userId, ids)` for source decryption.
- `CipherService.cipherListViews$(userId)` and native FIDO2 metadata for destination duplicate
  detection.
- `CipherService.createWithServer(cipherView, destinationUserId)` for destination encryption and
  server persistence.
- `AuthService.getAuthStatus(userId)` and `AuthenticationStatus.Unlocked` for independent vault
  unlock checks.
- `AccountService.accounts$` for account-context existence checks.
- Existing `Fido2CredentialView`, `LoginView`, `CipherView`, and SDK serialization paths.

No WebAuthn signing code, cryptographic primitive, vault key, master password, export file, or
server-side private key custody was added.

### Custom SCME component

`bitwarden-clients/apps/browser/src/autofill/fido2/services/native-credential-copy.service.ts`

The service:

1. Requires an opaque, one-time authorization supplied by an injected verifier.
2. Rejects malformed requests and same-account copies.
3. Requires both accounts to exist and be `Unlocked`.
4. Decrypts only the requested source cipher.
5. Requires one unambiguous FIDO2 credential (or an exact credential ID/RP ID selector).
6. Checks the destination for the same provider credential ID/RP ID before writing.
7. Creates a passkey-only login item. Password, TOTP, notes, fields, attachments, password
   history, organization source identifiers and unrelated URIs are not copied.
8. Optionally accepts an organization and collection destination; native Bitwarden permissions and
   organization-key availability still decide whether that write succeeds.
9. Writes through the native destination `CipherService` and verifies the returned cipher contains
   the selected credential.
10. Reports only non-secret result metadata to the injected completion callback.

The service does not persist the decrypted key value. It exists only in transient in-process
objects needed by Bitwarden's normal encryption call. This is still security-critical code and
requires independent review before being enabled for employees.

## Threat model and security boundary

### Preserved controls

- Native account encryption and vault unlocking remain authoritative.
- No silent unlock, password capture, MFA bypass, custom cryptography, central signing or raw key
  export is used.
- The source credential remains unchanged.
- Duplicate copies are not created when the destination already contains the same credential.
- A locked, absent or unauthorized account fails closed.
- The server is not given decrypted ciphers or private keys.

### Risks requiring review

- A compromised extension process could request a copy while both accounts are unlocked. The
  authorization verifier must bind the request to the exact SPR transfer, source/destination
  accounts, credential, administrator session, expiry and a single-use nonce.
- A destination account can retain a copied private key in its own encrypted vault and may use it
  outside SPR. SPR suspension cannot revoke a provider credential or an already-established
  provider session.
- WebAuthn signature counters are copied with the credential. Independent copies used alternately
  can produce provider-specific counter rollback behavior; Microsoft/PSN acceptance must be tested
  for each credential before any release claim.
- A company-owned destination requires a valid Bitwarden organization key and collection permission;
  the SCME service cannot manufacture either.

## Current implementation status

| Requirement | Status | Evidence / limitation |
|---|---|---|
| Native passkey creation/authentication unchanged | PASSED | No authenticator code changed; existing managed FIDO2 tests remain green. |
| In-memory individual passkey copy primitive | PASSED (isolated) | New service and four focused tests pass. |
| Password/TOTP/unrelated-data exclusion | PASSED (isolated) | Unit test asserts destination request contains only FIDO2 data. |
| Both-account unlocked enforcement | PASSED (isolated) | Locked-source test fails before decryption. |
| Duplicate prevention | PASSED (isolated) | Existing destination credential returns `already_present`; no create call. |
| Native organization destination option | IMPLEMENTED, NOT LIVE-TESTED | The native create path receives organization/collection IDs; no live org test was run. |
| CEO Master Vault automatic copy | BLOCKED | No secure SPR-member ↔ Bitwarden user-account binding or destination unlock coordination. |
| Existing Transfer button performs actual copy | NOT IMPLEMENTED | It still prepares the existing native export/import coordination record. |
| Full employee-vault copying | NOT IMPLEMENTED | Requires per-item authorization, account mapping, partial-failure handling and destination unlock. |
| Public Vault actual distribution | NOT IMPLEMENTED | Current Public Vault remains metadata/authorization coordination. |
| Cross-device unattended copy | BLOCKED BY DESIGN | Destination user key must be available to native Bitwarden on an authorized client. |
| Provider authentication after copy | NOT TESTED IN THIS RUN | Owner previously reported a manual PSN export/import proof of concept; it was not independently rerun here. |

## Tests executed

From `bitwarden-clients`:

```text
npm.cmd run test --workspace @bitwarden/browser -- --runInBand \
  src/autofill/fido2/services/native-credential-copy.service.spec.ts \
  src/autofill/fido2/services/managed-fido2-authenticator.service.spec.ts
```

Result: **2 suites passed, 19 tests passed**.

Focused SCME cases cover successful passkey-only copying, locked-account rejection, duplicate
prevention and same-account rejection.

```text
npm.cmd exec -- prettier --check \
  apps/browser/src/autofill/fido2/services/native-credential-copy.service.ts \
  apps/browser/src/autofill/fido2/services/native-credential-copy.service.spec.ts
```

Result: **passed**.

```text
npm.cmd run build:chrome --workspace @bitwarden/browser
```

Result: **webpack completed successfully**. Existing repository warnings about unused TypeScript
entry points remain; no build error occurred. The new service is intentionally not imported into
the active runtime, so this build does not claim the live extension can perform transfers.

Previously established source-audit tests (recorded in the preceding investigation) also passed:
account/auth status and account-switcher tests, native transfer/export/import tests, and managed
FIDO2 service tests. They do not prove live provider compatibility or cross-account copying.

## Why live integration is not complete

The current SPR transfer records contain SPR `MemberId` and SPR credential IDs. They do not contain
or securely resolve Bitwarden `UserId` values for source and destination account contexts. The
extension's existing `NativeCredentialBinding` is intentionally limited to `accountLabel`,
`cipherId`, organization ID and collection IDs; it is not an account-identity authorization
record.

Additionally, Bitwarden account switching changes the active account but does not unlock another
account. A safe cross-account copy therefore needs both accounts unlocked in the same client, or a
separately authorized destination client that performs the destination native write. The current
SPR server has neither a two-party unlock/authorization protocol nor a secure one-time native-copy
endpoint. Adding a server endpoint without that binding would create an authorization confusion
risk, so it was not added.

## Required next implementation gate

Before wiring the service to the existing Transfer button or Public Vault:

1. Define an explicit, reviewed account-enrollment binding that associates an SPR member with a
   Bitwarden user ID without collecting passwords or vault keys.
2. Add a one-time, expiring, replay-resistant server authorization bound to transfer ID, source
   member, destination member, source cipher, selected FIDO2 credential/RP ID and destination
   organization/collection.
3. Add a portal/extension protocol that requires the administrator's existing verified session and
   an explicit user confirmation; never accept a client-only boolean approval.
4. Decide how a destination account is unlocked in the same authorized client. If it is unavailable,
   keep the transfer pending rather than attempting server-side decryption.
5. Run disposable Microsoft and PSN tests for one copy, two alternating copies and duplicate-safe
   retry, recording provider acceptance and counter behavior separately.
6. Obtain an independent security review, licensing review and owner approval before enabling the
   runtime path or deploying any extension/backend update.

## Licensing and release

The pinned client checkout declares GPL-3.0 as its default license; code under
`bitwarden_license/` is separately governed by the Bitwarden License. The SCME files are under the
open-source browser app tree and do not import commercial modules. Any distributed build must still
include the applicable GPL notices and must be reviewed against the complete repository's licensing
and branding obligations.

No production database, Ubuntu deployment, deployed extension, employee account or live vault was
modified by this work. Production rollout remains **blocked** pending the authorization/mapping
design, live provider tests and independent security review.
