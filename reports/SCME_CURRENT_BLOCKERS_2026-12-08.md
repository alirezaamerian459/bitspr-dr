# SCME Current Blockers

Date: 2026-12-08  
Overall status: **Automated checks passed; production release blocked**

## Executive summary

The current blocker is not a failing backend build or failed automated regression suite. The
implementation is passing its isolated tests. The remaining problems are live acceptance evidence,
independent reviews, rollback validation and local repository permissions.

## 1. Live native-copy acceptance is incomplete

The following flows are implemented and synthetically tested, but have not been demonstrated with
authorized disposable Bitwarden accounts and fresh provider sessions in the current acceptance run:

- CEO Transfer button copying an actual passkey.
- Fresh destination authentication after the copy.
- CEO Master Vault receiving and using an employee-created credential.
- Full managed-passkey inventory copying with multiple real credentials.
- Public Vault distribution to multiple employees.
- Source credential preservation after copying.
- Duplicate-copy behavior with real vaults.

Metadata, assignments or an observed encrypted cipher must not be treated as proof of provider
authentication.

## 2. Microsoft and PlayStation integrated tests are outstanding

Earlier manual Microsoft/PlayStation tests and the earlier manual PSN export/import test are not
evidence for the current integrated SCME native-copy path. A fresh test must verify:

1. Original credential registration.
2. SCME native copy.
3. Fresh destination authentication.
4. Source re-authentication.
5. Repeated use of both copies.

No provider credentials, passwords, recovery codes or tokens should be sent through chat.

## 3. Failure and availability scenarios need live confirmation

Automated controls cover authorization, replay and cancellation, but live browser behavior has not
been confirmed for:

- Locked source vault.
- Locked destination vault.
- Offline or disconnected client.
- Revoked account binding.
- Suspended employee.
- Expired authorization.
- Browser restart and session expiration.
- Server unavailability.
- Interrupted copy and lost completion response.

The expected safe result is pending or failed status without unauthorized access, corrupted source
credentials or false success records.

## 4. Independent security review is incomplete

The following areas still require an independent review:

- SPR-to-Bitwarden identity-binding strength and ownership limitations.
- Portal-to-extension message validation and origin isolation.
- Source/destination account-context separation.
- Single-use authorization and replay protection.
- Concurrent transfer behavior and duplicate prevention.
- Sensitive material handling and audit integrity.
- Administrator-device compromise risks.

Administrator approval of an account binding must not be described as cryptographic ownership proof.

## 5. Licensing and distribution review is incomplete

Bitwarden source-code licensing, branding requirements and employee-distribution obligations have
not received final independent sign-off. The implementation must not be distributed to employees as
a production release until this review is complete.

## 6. Rollback rehearsal is incomplete

Synthetic encrypted backup and recovery checks pass. A release-specific rollback rehearsal has not
yet verified:

- Restoring the previous backend image.
- Restoring the previous database state.
- Restoring the previous extension package.
- Reverting configuration while keeping native-copy disabled.
- Verifying employee access after rollback.

## 7. Dependency and independent security gates are incomplete

The production dependency audit reported 4 high and 3 moderate advisories in the pinned browser
dependency tree, including `ws` memory-exhaustion advisories reachable through SignalR and terser/
Vite source-map exposure. `npm audit` reported no automatic fix. A reviewed upgrade or documented
risk acceptance is required; no blind dependency upgrade was made.

The requested Strix exploit-validated scan could not run because the `strix` executable is not
installed in this environment. Source review and automated tests therefore do not replace an
independent security review.

## 8. Git checkpoint is blocked by local permissions

The working changes are preserved in the workspace, but creating a separate development branch is
blocked because `.git/refs/heads` is read-only in the current environment. No reset, checkout or
destructive cleanup was performed.

Until repository write access is corrected or an approved backup/checkpoint procedure is used, the
release cannot have a verified Git checkpoint.

## 9. Production enablement remains intentionally blocked

- `SPRE_ENABLE_NATIVE_COPY` remains `false` by default.
- The Ubuntu deployment was not restarted.
- The production database was not migrated or modified.
- The deployed employee extension was not replaced.
- No production credentials were operated on.

## Evidence already passed

- Repository-local .NET SDK 10.0.404.
- Release API build: 0 warnings and 0 errors.
- 13/13 enterprise test programs passed.
- Native transfer test: 15 assertions passed, including interrupted-copy retry and failure-state tracking.
- Browser tests: 19 tests passed.
- Chrome extension build passed.
- Migration/model-drift checks passed.
- Backup and recovery checks passed.
- Synthetic performance and concurrency checks passed.
- `npm audit --omit=dev`: 4 high and 3 moderate advisories; no automatic fix.

## Required next actions

1. Run one supervised two-account native-copy test in isolated staging.
2. Verify fresh Microsoft and PlayStation destination authentication.
3. Repeat for CEO Master Vault, full inventory and Public Vault.
4. Run live failure/recovery scenarios.
5. Complete independent security and licensing reviews.
6. Correct repository permissions or use an approved checkpoint backup.
7. Perform the isolated rollback rehearsal.
8. Obtain explicit owner approval before enabling or deploying native-copy mode.

## Release decision

**Not ready for production.** The remaining blockers require live owner participation, independent
review or repository/operational access; they cannot be honestly marked complete from automated tests
alone.
