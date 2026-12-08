# SCME integration and final-acceptance status — 2026-12-06

## Executive result

The previously isolated native-copy proof of concept is now integrated behind an explicit
`SPRE_ENABLE_NATIVE_COPY=true` feature flag. The existing Bitwarden authenticator remains the
provider-facing implementation, and the default (flag absent/false) behavior is unchanged. The
repository-local .NET 10 SDK is available and the backend/test matrix now compiles and passes.

This is an isolated release-candidate implementation, not an approved deployment. A live
two-account provider test and an independent security review are still required before enabling
the flag or deploying.

## Implemented

- Added explicit SPR member ↔ Bitwarden account bindings. A binding stores only the Bitwarden user
  identifier and account email; it has pending/approved/revoked states and administrator approval.
- The connected external-vault extension now submits that opaque account identity automatically at
  connection time (when the optional native-copy flag is enabled), creating a pending binding for
  the CEO to review. The connection remains usable if the binding request is unavailable.
- Added a small account-binding section to the existing Security policies page so the CEO can
  approve or revoke pending native account identities without a separate administrative tool.
- Added short-lived, hashed, single-use native-transfer authorizations. They are bound to one
  transfer item, source/destination member pair, source cipher, provider credential and RP ID.
- Consume-time authorization rechecks the transfer/item state, member activity and both approved
  Bitwarden account bindings, so suspension, cancellation or binding revocation invalidates an
  outstanding token before the native write begins.
- Added atomic consume/complete/fail transitions and duplicate-authorization prevention.
- Added completion evidence for the opaque destination cipher ID and native copy outcome.
- A completed native copy now grants the destination's SPR assignment so the destination can enter
  the normal provider-authentication path; provider binding observation still controls transfer
  verification and no provider-side revocation is implied.
- Added the matching EF migration and model snapshot entries for the two new control-plane tables.
- Added managed endpoints for account binding, administrator approval, transfer authorization,
  consume, completion and failure. They are unreachable unless both managed mode and native-copy
  mode are enabled.
- Integrated the existing CEO Transfer button with the native copy path. When native-copy mode is
  enabled, it prepares the existing transfer, obtains one-time authorizations, and asks the
  connected extension to perform each copy. When disabled, the prior manual-transfer behavior is
  preserved.
- Extended that existing transfer flow to offer the CEO master vault as a destination and to
  prepare the employee's complete SPR-managed passkey inventory in one operation. This scope is
  intentionally limited to SPR-managed FIDO2 credentials; it does not copy passwords, TOTP,
  notes, attachments or unrelated Bitwarden items. Public-vault promotion now prepares
  native copies for eligible employees when native-copy mode is explicitly enabled; each item is
  independently authorized and tracked so partial completion is visible rather than reported as
  an all-or-nothing success.
- Made completion reconciliation idempotent for an exact replay of the same opaque destination
  evidence. This handles a lost response without creating a second copy; different evidence is
  still rejected.
- Fixed scoped EF Core tracking after an atomic consume update by using no-tracking reads for
  completion and failure. A completion can no longer observe a stale `Issued` row after consume.
- Added the CEO Master Vault pending-request trigger. In opt-in native-copy mode, observing an
  approved employee's company-bound native credential creates one auditable pending CEO copy
  request; actual copying still requires the native client and both unlocked accounts.
- Integrated the extension portal bridge and background service. The extension performs the copy
  only while both Bitwarden accounts are present and unlocked, and delegates encryption to the
  native `CipherService.createWithServer` path.
- The extension copies one selected FIDO2 credential only; it does not copy passwords, TOTP,
  notes, attachments, unrelated credentials or raw vault exports. No private key or vault key is
  sent to SPR.
- `enterprise/deploy/compose.yaml` now forwards `SPRE_ENABLE_NATIVE_COPY` into the container,
  while defaulting it to `false` so existing deployments remain unchanged.

## Verification evidence

| Check | Result | Evidence |
| --- | --- | --- |
| Native copy service tests | PASSED | `npm.cmd run test --workspace @bitwarden/browser -- --runInBand src/autofill/fido2/services/native-credential-copy.service.spec.ts src/autofill/fido2/services/managed-fido2-authenticator.service.spec.ts` — 2 suites, 19 tests passed. |
| Extension formatting | PASSED | Prettier check for all modified extension files. |
| Extension lint | PASSED | ESLint for the modified background, portal bridge and copy/authenticator files. |
| Chrome extension build | PASSED | `npm.cmd run build:chrome --workspace @bitwarden/browser` — main and background compiled successfully; 88 existing unused-entry warnings remain. |
| Portal JavaScript syntax | PASSED | `node --check enterprise/src/Spre.Api/wwwroot/app.js`. |
| Docker deployment manifest | PASSED | `docker compose -f enterprise/deploy/compose.yaml config --no-interpolate` parsed successfully and shows the opt-in `SPRE_ENABLE_NATIVE_COPY` container variable. |
| Repository whitespace check | PASSED | `git diff --check` reports no whitespace errors; only normal Git line-ending warnings remain. |
| Synthetic native-transfer acceptance program | PASSED | `enterprise/test/Spre.NativeTransfer.Checks` — 11 assertions passed, including the pending CEO Master Vault request and idempotent reopening through the existing Transfer action. |
| Enterprise API build | PASSED | Repository-local `.local/dotnet10/dotnet.exe` SDK 10.0.404; Release build completed with 0 warnings and 0 errors. |
| Enterprise regression/migration/recovery suite | PASSED | All 13 enterprise test programs exited 0; migration 6 assertions, backup 9, recovery 9, and performance/concurrency checks completed. |
| EF model drift | PASSED | Isolated model-diff program reported `operations=0`. |
| Live provider authentication using the copied credential | NOT TESTED | Requires owner-supervised disposable Bitwarden accounts and a controlled WebAuthn provider test. |
| Independent security review | NOT COMPLETE | Required before enabling native-copy mode or release. |

## Security boundary

The server is a control plane only. It stores hashed authorization tokens and opaque identity/cipher
references. It never receives employee master passwords, vault keys, encrypted export files, private
WebAuthn keys or raw WebAuthn responses. The extension requires the source and destination accounts
to be present and unlocked; Bitwarden’s native encryption and vault authorization decide whether the
destination write succeeds.

The completion record proves that native `CipherService` returned a destination cipher containing the
selected provider credential. It does not prove that Microsoft, PlayStation or another provider
accepted the credential or that an existing provider session was revoked.

## Remaining acceptance gates

1. Apply the migration in an isolated staging database; do not modify the live SPR database yet.
3. Verify account bindings for the two disposable Bitwarden accounts, approve both bindings, and
   confirm both vaults are unlocked in one controlled browser profile.
4. Run the CEO Transfer button once for one disposable PSN or WebAuthn test credential. Confirm the
   destination cipher appears and authenticates through the provider; then verify the original
   remains usable.
5. Test the CEO master-vault destination, complete managed-passkey-inventory scope and Public
   Vault distribution with a small disposable organization before any larger batch.
6. Test duplicate prevention, expired authorization, destination lock, source lock, employee
   suspension and server-unavailable behavior.
7. Obtain independent security and licensing review, establish a rollback checkpoint, and obtain
   explicit owner approval before setting `SPRE_ENABLE_NATIVE_COPY=true` or deploying.

## Explicit non-goals

- No central signing or server-side WebAuthn authenticator.
- No unattended vault unlock, employee password custody or unrestricted session reuse.
- No automatic provider-side revocation; copied credentials and existing provider sessions require
  provider-supported offboarding.
- No public-vault distribution is claimed until the same native-copy path is proven for every
  destination and the provider-side authentication check passes.

