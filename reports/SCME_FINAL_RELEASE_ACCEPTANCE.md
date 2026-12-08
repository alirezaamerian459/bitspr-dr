# SCME final development and release acceptance

Date: 2026-12-08  
Status: isolated release candidate; production rollout blocked

## Executive result

The SCME control-plane integration builds successfully with the repository-local .NET 10 SDK and
all 13 enterprise test programs pass. The native-copy authorization path is now covered by an
executed synthetic acceptance program (15 assertions), including one-time consumption,
completion replay handling, destination assignment and the pending CEO Master Vault request.

The original Bitwarden authenticator remains the provider-facing implementation. The server stores
only authorization state and opaque identifiers; it does not receive vault keys, passwords,
encrypted cipher payloads, private WebAuthn keys or raw WebAuthn responses.

This is not final production acceptance. Actual native copies and fresh Microsoft/PlayStation
authentication were not run in this session. `SPRE_ENABLE_NATIVE_COPY` remains disabled by default,
the running deployment was not restarted, and no live database migration or production deployment
was performed.

## Baseline and isolation

- Root revision inspected: `2b98d3457ae6efe25685cf08c5bdf6da406c966f`.
- Pinned `bitwarden-clients` revision inspected: `a61be600d968345dd30dd8e7d9e7cbc0fc985ec7`.
- Repository remained on `master` with user work preserved. Creating a separate `codex/...`
  branch was attempted but the local `.git/refs/heads` directory is read-only in this
  environment; no reset or destructive cleanup was used.
- The current Ubuntu/SPR service was not contacted, restarted or migrated.
- Native-copy mode remains opt-in: `SPRE_ENABLE_NATIVE_COPY` defaults to `false` in Compose.
- Experimental central signing remains disabled.

## Implementation completed in this acceptance pass

1. Fixed a real EF Core tracking defect in native completion/failure handling. Atomic
   `ExecuteUpdateAsync` transitions now use no-tracking reads, so a scoped context cannot reuse a
   stale `Issued` row after consumption.
2. Added the missing CEO Master Vault control-plane trigger. After a confirmed native organization
   binding is observed for an approved employee account, native-copy mode creates one pending,
   auditable CEO-copy request. It does not unlock either vault or copy any material.
3. Added automated coverage proving the pending CEO request is created only in opt-in native-copy
   mode and remains pending until the native destination operation is authorized.
4. Preserved the existing account-binding, single-use authorization, transfer, full managed-passkey
   scope and Public Vault coordination implementation. Full scope remains FIDO2/passkey records;
   passwords, TOTP seeds, notes, attachments and unrelated vault items are excluded.
5. Preserved the original Bitwarden authenticator, resolver, cryptography and user confirmation
   flow.

## Verification evidence

### Backend and migration checks

| Check | Result | Evidence |
| --- | --- | --- |
| Repository-local SDK | PASSED | `.local/dotnet10/dotnet.exe --version` → `10.0.404`. |
| Enterprise API build | PASSED — AUTOMATED | `dotnet build enterprise/src/Spre.Api/Spre.Api.csproj --no-restore -c Release -p:NuGetAudit=false`; 0 warnings, 0 errors. |
| Enterprise regression programs | PASSED — AUTOMATED | 13/13 projects exited 0: Application 77 assertions; Backup 9; Device 26; Domain 12; HTTP 15; Lifecycle 14; Managed 35; MFA 31; Migrations 6; NativeTransfer 15; Performance; Persistence 4; Recovery 9. |
| EF model/migration drift | PASSED — AUTOMATED | Isolated model-diff program reported `operations=0`. |
| Migration/data preservation | PASSED — AUTOMATED | SQLite isolated migration checks passed (6 assertions), including legacy-row preservation and timestamp preservation. No live database was modified. |
| Backup/recovery | PASSED — AUTOMATED | Synthetic encrypted backup checks passed (9 assertions); recovery checks passed (9 assertions), including protected-key recovery and invalidation of sessions/recovery codes. |
| Native transfer lifecycle | PASSED — AUTOMATED | `Spre.NativeTransfer.Checks` passed 15 assertions: authorization binding, atomic one-time consume, completion, exact replay, duplicate rejection, destination assignment, CEO pending request, feature-flag-off behavior, idempotent reopening, interrupted-copy retry and failure-state tracking. |

### Extension and portal checks

| Check | Result | Evidence |
| --- | --- | --- |
| Native copy/authenticator unit tests | PASSED — AUTOMATED | Jest: 2 suites, 19 tests passed. |
| Chrome extension build | PASSED — AUTOMATED | `npm.cmd run build:chrome --workspace @bitwarden/browser`; main/background compiled successfully. 88 existing unused-entry warnings remain. |
| Portal JavaScript syntax | PASSED — AUTOMATED | `node --check enterprise/src/Spre.Api/wwwroot/app.js`. |
| Whitespace checks | PASSED — AUTOMATED | `git diff --check` and nested extension `git diff --check` produced no whitespace errors; only normal line-ending warnings. |

### Synthetic performance evidence

The performance program completed without errors for 1,000, 5,000 and 10,000 synthetic records,
and for 5/10/25/50/100 concurrent synthetic employees. Latest 100-employee run: 700/700
operations succeeded, 0% errors, p50 1.26 ms, p95 6.43 ms, p99 8.30 ms, peak RSS 199.48 MB.
These are control-plane/synthetic measurements, not native provider-copy or provider-authentication
measurements.

## Acceptance matrix

| Requirement | Status | Evidence or blocker |
| --- | --- | --- |
| .NET 10 backend build | PASSED — AUTOMATED | Release build succeeded with SDK 10.0.404. |
| Native-transfer acceptance program | PASSED — AUTOMATED | 15 synthetic assertions passed. |
| Database migration | PASSED — AUTOMATED | Isolated SQLite migration and model-diff checks passed; live DB untouched. |
| Account binding authorization/isolation | IMPLEMENTED — LIVE TEST REQUIRED | States and administrator approval/revocation are implemented; owner-supervised two-account binding is still required. |
| CEO Transfer button | IMPLEMENTED — LIVE TEST REQUIRED | Existing button is wired to native authorization; no live native copy was executed here. |
| Destination credential authentication | IMPLEMENTED — LIVE TEST REQUIRED | Requires a fresh provider session after an actual native destination write. |
| CEO copy initiation after employee registration | PASSED — AUTOMATED | Observed approved employee binding creates a pending CEO request in opt-in mode; live native completion remains required. |
| CEO Master Vault usable credential | IMPLEMENTED — LIVE TEST REQUIRED | Pending request and destination assignment path exist; fresh CEO authentication has not been demonstrated through this integration. |
| Full managed-passkey inventory transfer | IMPLEMENTED — LIVE TEST REQUIRED | Scope and per-item tracking exist; multiple real native copies have not been run. |
| Public Vault usable distribution | IMPLEMENTED — LIVE TEST REQUIRED | Eligibility and per-destination coordination exist; fresh destination provider authentication has not been run. |
| Duplicate and exact-retry behavior | PASSED — AUTOMATED | Native test covers replay, idempotent exact completion and duplicate authorization rejection. |
| Locked/unavailable vault handling | IMPLEMENTED — LIVE TEST REQUIRED | Server-side checks reject unapproved/suspended bindings; actual locked/offline browser behavior remains to be observed. |
| Employee isolation and suspension checks | PASSED — AUTOMATED | Existing authorization suites pass; live multi-account verification remains recommended. |
| Original Bitwarden authenticator | PASSED — AUTOMATED | Existing client path preserved; extension unit tests/build pass. |
| Existing SPR functionality | PASSED — AUTOMATED | All 13 enterprise regression programs pass; live provider compatibility is separate. |
| Zero subscription fees / no additional backend | PASSED — AUTOMATED | No new server or paid service was introduced; licensing review is still required before distribution. |
| Security and licensing review | BLOCKED | Independent review and Bitwarden licensing/distribution sign-off are not complete. |
| Rollback rehearsal | BLOCKED | Backup/recovery checks pass, but a release-specific rollback rehearsal and preserved release artifact have not been approved. |
| Production deployment | NOT IMPLEMENTED | Intentionally not performed; owner approval and all live/security gates are outstanding. |

## What still requires owner-supervised testing

Use disposable, authorized Bitwarden accounts and a fresh browser profile. Keep both vaults
legitimately unlocked and connected; do not provide passwords, export files, recovery codes or
tokens in chat.

1. Approve source and destination account bindings in SPR.
2. Create one disposable company passkey with the native Bitwarden authenticator and confirm the
   provider accepted the original credential.
3. Use the existing CEO Transfer button with native mode enabled in isolated staging. Confirm the
   destination cipher appears, then authenticate in a fresh provider session as the destination.
4. Re-authenticate from the source account and then from the CEO destination. Record provider-side
   acceptance separately from SPR metadata/assignment state.
5. Repeat with a small multi-item managed-passkey inventory and with Public Vault destinations,
   including an ineligible, suspended, locked and disconnected employee.
6. Test expiry, cancellation, revoked binding, browser restart, server-unavailable retry and exact
   duplicate distribution.
7. Test Microsoft and PlayStation independently; do not treat an existing authenticated session as
   a passkey test.

## Security, ownership and operational limitations

- Native vault encryption, unlock, user verification and signing remain entirely in Bitwarden.
- SPR account bindings are administrator-approved identity associations, not cryptographic proof of
  ownership; a separate security review is required.
- The server never holds employee master passwords, vault keys, private keys or raw provider
  responses.
- A copied credential and any provider session may remain usable outside SPR or in a local/offline
  cache. Suspending an SPR member does not revoke a provider credential or an already-issued
  provider session.
- Both Bitwarden accounts must be available and unlocked in the authorized client context. The
  pinned client/account-switcher limits and browser connectivity remain practical constraints.
- A destination cipher observation proves encrypted-vault availability only; provider acceptance
  is confirmed only by a fresh provider authentication.

## Release decision

**Not ready for owner-approved deployment.** The isolated build and automated checks are green, but
live native-copy/provider tests, independent security review, licensing review and rollback rehearsal
remain mandatory. Keep `SPRE_ENABLE_NATIVE_COPY=false` in the running deployment until those gates
are explicitly approved.
