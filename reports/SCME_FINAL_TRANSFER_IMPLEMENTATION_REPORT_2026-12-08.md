# SPR / SCME — Final Native Transfer Implementation Report

Date: 2026-12-08  
Scope: native passkey transfer, CEO Master Vault coordination, full-vault retry handling and Public Vault distribution

## Executive status

The isolated SCME transfer implementation is complete and test-ready. The original Bitwarden
authenticator, cryptographic implementation, user verification and automatic passkey resolver were
preserved. Production deployment was not changed, and native-copy mode remains disabled by default.

The implementation has passed all available automated checks. Live provider acceptance still
requires an owner-supervised test with authorized disposable Bitwarden accounts and fresh Microsoft
and PlayStation sessions. Automated tests cannot prove that a real provider accepts a copied
credential.

## Implemented functionality

### Individual native transfer

- The existing CEO Transfer action creates a narrowly scoped transfer item.
- The browser uses `NativeCredentialCopyService` and native `CipherService.createWithServer`.
- Only the selected FIDO2 credential is copied.
- The source credential remains unchanged.
- The destination vault must be available and unlocked through normal Bitwarden services.
- SPR receives only opaque identifiers and transfer evidence; it never receives vault keys,
  passwords, exports or private WebAuthn keys.

### Authorization and safety

- Account bindings are explicit, administrator-approved and revocable.
- Native authorizations are short-lived, hashed and single-use.
- Source and destination identities are checked independently.
- Replay, mismatched-account, expired and duplicate authorizations fail closed.
- Central server-side signing remains disabled.

### CEO Master Vault

- An approved employee native binding can create a pending CEO-copy request when native-copy mode
  is explicitly enabled in staging.
- The request remains pending until the native client performs the destination write.
- No employee vault is unlocked by the server and no credential material is copied server-side.

### Full-vault and Public Vault workflows

- Full-vault requests cover managed FIDO2 records only; unrelated passwords, TOTP seeds, notes and
  attachments are excluded.
- Interrupted exact transfers reopen safely instead of creating duplicate transfer rows.
- Full-vault retries skip credential/destination pairs already pending or verified.
- Public Vault distribution excludes the source employee and employees who already own the
  credential, preventing same-account copy failures.
- Failed item state is recorded and can be retried safely.
- The portal refreshes after both successful and partial work so failed items are immediately
  visible.

## Defects fixed

1. EF tracking could read a stale `Issued` authorization after an atomic database update. Completion
   and failure paths now use no-tracking reads.
2. Interrupted individual transfers were rejected as duplicates. Exact active transfers now reopen.
3. Full-vault retries could overlap earlier individual transfers. Existing pending/verified pairs
   are now excluded.
4. Public Vault preparation included the credential creator as a destination. Source/already-owned
   employees are now excluded.
5. Failed native copies did not update transfer/item status consistently. Failure handling now marks
   the item and recomputes the parent transfer state.
6. Partial failures were not reflected immediately in the portal. The portal now refreshes after
   native work even when some items fail.

## Automated verification

| Check | Result |
| --- | --- |
| API Release build | PASSED — 0 warnings, 0 errors |
| Enterprise regression programs | PASSED — 13/13 |
| Application checks | PASSED — 77 assertions |
| Native transfer checks | PASSED — 15 assertions |
| Browser native-copy/authenticator tests | PASSED — 19/19 tests |
| Portal JavaScript syntax | PASSED |
| Repository whitespace checks | PASSED; only normal line-ending warnings |
| Synthetic persistence/recovery checks | PASSED |
| Synthetic concurrency | PASSED — 700/700 operations, 0% errors |

Latest 100-employee synthetic run: p50 1.26 ms, p95 6.43 ms, p99 8.30 ms, peak RSS 199.48 MB.
These are control-plane measurements, not provider authentication measurements.

## Test-ready extension

Package: [`spr-bitwarden-extension-test-ready.zip`](../.local/extension-release/spr-bitwarden-extension-test-ready.zip)  
SHA-256: `82f7d61daa0196ab6ffd4ae53d443b098390ea9c26031f9d85f7c6250eb8cbde`  
Extension ID: `opbbcfbokiadipbagjhabnmhonholapi`

The managed Chrome policy must target this exact extension ID. The package is built from the
current pinned Bitwarden client checkout.

## Not yet proven

The following require live, authorized testing and are not claimed as passed:

- A real native destination cipher created between two live unlocked accounts.
- CEO authentication using the copied credential.
- Fresh Microsoft authentication using the destination copy.
- Fresh PlayStation authentication using the destination copy.
- Full managed-passkey inventory authentication.
- Public Vault distribution and unauthorized-employee denial.
- Locked-vault, browser-restart, server-outage and interrupted-browser behavior.
- Provider-side credential revocation or session termination.

An SPR assignment or metadata observation is not proof that Microsoft or PlayStation accepted a
credential.

## Required live acceptance checklist

1. Enable native-copy mode only in isolated staging.
2. Bind and approve one disposable source and one disposable destination Bitwarden account.
3. Ensure both accounts are legitimately unlocked in the same extension session.
4. Create and provider-confirm one disposable Microsoft or PlayStation passkey.
5. Use the CEO Transfer control and verify the destination cipher appears.
6. Start a fresh provider sign-in and verify destination authentication.
7. Repeat for CEO Master Vault, full-vault copy and Public Vault distribution.
8. Test duplicate retry, interruption, locked vault, suspended employee and revoked binding.
9. Confirm the source credential still authenticates.
10. Keep production disabled until security, licensing, rollback and owner approvals are complete.

## Release decision

**Status: test-ready, not production-ready.**

The code and automated validation are complete for this development pass. No production database,
Ubuntu deployment or employee extension distribution was modified. Remaining work is external live
acceptance and the required independent security, licensing and rollback reviews.
