# SPR Enterprise — SCME Current Status

Date: 2026-12-06

## Overall status

**Development status: isolated proof of concept.**

The SPR Credential Management Engine (SCME) copy primitive has been implemented and tested in
the pinned Bitwarden client checkout. It is not connected to the live SPR Transfer button, Public
Vault distribution, Ubuntu deployment, or employee release.

## Implemented

The new `NativeCredentialCopyService`:

- Requires a one-time authorization callback before reading a source vault.
- Requires source and destination Bitwarden accounts to exist and be unlocked.
- Rejects malformed requests and same-account copies.
- Reads only the selected source cipher.
- Selects one exact FIDO2 credential by credential ID/RP ID.
- Prevents duplicate destination credentials.
- Creates a passkey-only login item through Bitwarden’s native `CipherService`.
- Excludes passwords, TOTP, notes, fields, attachments, password history and unrelated URIs.
- Supports optional native organization and collection destinations.
- Verifies that the native destination write returned the selected credential.
- Does not export or persist private keys, vault keys, passwords or decrypted vault files.

Files:

- `bitwarden-clients/apps/browser/src/autofill/fido2/services/native-credential-copy.service.ts`
- `bitwarden-clients/apps/browser/src/autofill/fido2/services/native-credential-copy.service.spec.ts`

## Verification results

| Check | Result |
|---|---|
| SCME focused tests | PASSED — 4/4 |
| Managed FIDO2 regression tests | PASSED — 19/19 |
| Prettier | PASSED |
| ESLint for new files | PASSED |
| Chrome extension build | PASSED |
| Live Microsoft copy test | NOT TESTED |
| Live PlayStation copy test | NOT TESTED |
| CEO Master Vault | NOT IMPLEMENTED |
| Actual Transfer-button copy | NOT IMPLEMENTED |
| Full employee-vault copy | NOT IMPLEMENTED |
| Public Vault credential distribution | NOT IMPLEMENTED |
| Ubuntu deployment | NOT MODIFIED |
| Employee extension package | NOT MODIFIED |

The build retains existing repository warnings about unused TypeScript entry points; no build error
was introduced.

## Confirmed limitations

### 1. Account identity binding

SPR transfer records use SPR member IDs. The Bitwarden client uses separate Bitwarden user IDs.
There is currently no reviewed, explicit binding between these identities for copy authorization.

The system must not guess this mapping from usernames or email addresses.

### 2. Destination unlock

Bitwarden does not provide a safe server-side operation that decrypts one employee’s vault and
re-encrypts it into another employee’s vault. The destination account must be authorized and
unlocked in an appropriate native client context.

Account switching alone does not unlock an account.

### 3. Runtime integration

The SCME service is intentionally isolated and not imported into the active managed authenticator
runtime. Existing SPR behavior therefore remains unchanged.

### 4. Provider counter behavior

Copying a passkey also copies its WebAuthn counter. Independent copies used alternately may produce
provider-specific counter behavior. Microsoft and PlayStation acceptance must be tested before any
claim of universal copied-credential compatibility.

### 5. Revocation

SPR assignment removal can block future SPR-authorized use, but it cannot automatically delete a
copied private key from an employee’s vault or revoke an already-established provider session.

## Security posture

Preserved:

- Bitwarden’s original authenticator.
- Native cryptography and vault encryption.
- Native vault unlocking and account authorization.
- User verification and MFA boundaries.
- Existing SPR permissions and audit controls.
- No central signing.
- No master-password custody.
- No raw private-key export.
- No new server.

The new service remains security-sensitive because a decrypted FIDO2 key briefly exists in browser
memory during native re-encryption. Independent security review is required before runtime enablement.

## Required next gate

Before enabling SCME in the Transfer button or Public Vault:

1. Define a reviewed SPR-member ↔ Bitwarden-user binding process.
2. Add an expiring, single-use, replay-resistant transfer authorization.
3. Bind authorization to source member, destination member, source cipher, credential ID, RP ID and
   destination organization/collection.
4. Define how both authorized vault contexts become unlocked without storing passwords or keys.
5. Add portal/extension messaging that requires explicit CEO confirmation.
6. Test one copied credential on Microsoft and PlayStation, including repeated use from both copies.
7. Test duplicates, locked accounts, cancellation, retry and partial failure.
8. Complete independent security and licensing review.

## Release decision

**Do not deploy.**

The current SPR production/staging functionality remains preserved. The SCME primitive is suitable
for an isolated integration phase, but the CEO Master Vault, full-vault transfer and Public Vault
requirements are not yet functionally complete.

No Ubuntu server, production database, deployed extension or employee account was changed by this
work.
