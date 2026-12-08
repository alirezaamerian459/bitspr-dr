# SPR / SCME final production readiness

Date: 2026-12-08  
Decision: **BLOCKED — not ready for production enablement**

## Summary

The SCME implementation and automated verification are complete for the isolated release candidate.
The original Bitwarden authenticator, automatic resolver, vault encryption and user-verification
requirements remain preserved. The native-copy feature remains opt-in and disabled by default.

The mandatory live credential-copy/provider tests, independent security review, licensing review,
release checkpoint and rollback rehearsal are not complete. No production deployment, production
migration or production credential operation was performed.

## Implemented and verified

- Native Credential Copy Service integration through Bitwarden's native `CipherService` path.
- SPR-to-Bitwarden account binding with administrator approval/revocation.
- Hashed, short-lived, single-use transfer authorization.
- Atomic consume/complete/fail transitions, replay handling and duplicate prevention.
- Existing CEO Transfer button integration.
- Automatic pending CEO Master Vault request after an approved employee native binding is observed.
- Idempotent reopening of an exact pending CEO request through the existing Transfer action.
- Full transfer scope limited to SPR-managed FIDO2/passkey records.
- Public Vault per-destination coordination.
- EF migration and snapshot with no model drift.
- Native-copy feature flag forwarded by Compose with default `false`.

## Automated verification results

| Area | Result | Evidence |
| --- | --- | --- |
| .NET backend | PASSED | Repository-local SDK 10.0.404; Release API build: 0 warnings, 0 errors. |
| Enterprise regression suite | PASSED | 13/13 projects exited successfully. |
| Native transfer lifecycle | PASSED | 15 synthetic assertions, including pending CEO request, feature-flag-off behavior, idempotent reopening, interrupted-copy retry and failure-state tracking. |
| Migration and model drift | PASSED | Isolated migration checks passed; model-diff `operations=0`. |
| Backup and recovery | PASSED | Encrypted backup: 9 assertions; recovery: 9 assertions. |
| Synthetic scale | PASSED | 1,000/5,000/10,000 records and 5/10/25/50/100 employees completed without errors. |
| Browser extension tests | PASSED | 2 Jest suites, 19 tests. |
| Chrome extension build | PASSED | Main/background bundles compiled; 88 existing unused-entry warnings. |
| Dependency audit | BLOCKED | `npm audit --omit=dev` reports 4 high and 3 moderate advisories; no automatic fix. |
| Portal syntax/whitespace | PASSED | JavaScript syntax and repository checks passed. |

## Live acceptance matrix

| Requirement | Status | Actual evidence or blocker |
| --- | --- | --- |
| CEO Transfer button | BLOCKED | Code path is implemented; no owner-supervised live native copy was executed in this session. |
| Destination authentication | BLOCKED | Requires a fresh provider session after a real destination-vault write. |
| Automatic CEO copy request | PASSED | Synthetic test confirms an approved observed binding creates one pending CEO request in opt-in mode. |
| CEO Master Vault usable credential | BLOCKED | Native completion and fresh CEO authentication remain untested live. |
| CEO authentication | BLOCKED | No fresh live authentication through this integrated path was recorded. |
| Full managed-passkey inventory transfer | BLOCKED | Synthetic coordination exists; multiple actual native copies were not run. |
| Public Vault usable credentials | BLOCKED | Metadata/eligibility coordination exists; fresh employee authentication was not demonstrated. |
| Microsoft compatibility | NOT TESTED | Requires authorized disposable account and fresh provider session. |
| PlayStation compatibility | NOT TESTED | Earlier manual export/import evidence does not validate this integrated path. |
| Employee isolation | PASSED | Automated authorization tests pass; live multi-account confirmation remains recommended. |
| Failure recovery | PASSED | Automated expiry/replay/cancellation/recovery controls pass; live offline scenarios remain. |
| Existing SPR functionality | PASSED | All enterprise regression programs pass; original authenticator path remains unchanged. |
| Original authenticator | PASSED | Preserved and covered by extension tests/build. |
| Independent security review | BLOCKED | Not performed; the Strix executable is unavailable in this environment. |
| Licensing/branding review | BLOCKED | Not completed for employee distribution. |
| Git checkpoint | BLOCKED | Working tree is preserved, but branch creation is blocked by read-only local `.git/refs/heads`. |
| Rollback rehearsal | BLOCKED | Backup/recovery checks pass; release-specific rollback rehearsal is outstanding. |
| Additional server | PASSED | No additional backend introduced. |
| Subscription fees | PASSED | No paid service or subscription introduced by this implementation. |
| Production deployment | NOT TESTED | Intentionally not performed; owner approval is required. |

## Release artifacts

The latest isolated extension packages were created from the successful Chrome build:

- Chrome package: `.local/extension-release/spr-bitwarden-extension.zip`
- Chrome SHA-256: `a2a6b75fc1fd354797678191d7786b072ff627bfef93ddec44279c9da8d8ab2b`
- Linken Sphere package: `.local/extension-release/spr-linken-sphere.zip`
- Linken Sphere SHA-256: `153ae8577bb95844aa23705f1ad7b62a0a39184ed65b2f72937730b86fd1943d`
- Stable extension ID: `opbbcfbokiadipbagjhabnmhonholapi`

These are isolated artifacts. They have not been distributed or installed over the existing employee
deployment.

## Remaining owner-supervised acceptance

Use disposable, authorized accounts and a fresh browser profile. Do not send passwords, private keys,
export files, recovery codes or provider tokens through chat.

1. Approve source and destination Bitwarden account bindings in isolated staging.
2. Enable native-copy mode only in isolated staging.
3. Create one disposable company passkey with the native Bitwarden authenticator.
4. Use the existing CEO Transfer action and confirm the destination cipher exists.
5. Authenticate from a fresh Microsoft and PlayStation session using the destination credential.
6. Re-authenticate from the source and CEO copies; verify source preservation and duplicate behavior.
7. Repeat with a multi-item inventory and Public Vault destinations, including unauthorized,
   suspended, locked and disconnected employees.
8. Test expiry, cancellation, revoked binding, browser restart, session expiration, server outage,
   interrupted copy and lost completion response.

## Security and licensing gate

Before production enablement, an independent reviewer must inspect account-identity binding,
portal-to-extension messaging, account-context isolation, replay protection, concurrent operations,
sensitive-data handling, audit integrity and administrator-device compromise risks. The reviewer must
also confirm Bitwarden source-code licensing, branding and employee-distribution obligations.

Administrator-approved account bindings must not be described as cryptographic proof of account
ownership. Native vault unlocking, MFA, user presence, user verification and provider-side security
controls must remain mandatory.

## Deployment decision

Keep `SPRE_ENABLE_NATIVE_COPY=false` in production. Do not apply the migration, replace the deployed
extension, restart the Ubuntu service or distribute the packages until the live acceptance checklist,
independent security/licensing review, release checkpoint and rollback rehearsal are complete and the
owner explicitly approves deployment.
