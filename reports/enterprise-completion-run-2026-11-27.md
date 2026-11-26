# Enterprise implementation and verification — 2026-11-27

Status: substantial local implementation with synthetic verification. The full production application is **not accepted or deployed**. This report supersedes earlier statements that MFA, devices and central custody were entirely absent. Historical reports retain their original results.

## Implemented

| Area | Current behavior and source |
| --- | --- |
| Existing resolver | Exact intended-account matching remains in the pinned Bitwarden client. Ambiguity and missing hints require choice. Company mode uses that same resolver. |
| Identity and employee lifecycle | Separate CEO/employee accounts, preset usernames, temporary password expiry, required first change, self-service profile/password change, roles, suspension/reactivation/removal, last-admin protection and session revocation. |
| MFA | Mandatory by default; protected TOTP secrets, one-use login tickets, replay rejection, global five-attempt lockout, hashed one-use recovery codes, recovery-code replacement, suspended-employee MFA reset. `MfaService.cs`. |
| Approved authenticators | Native WebAuthn registration and verification, pending approval, administrator approval/revocation, session binding and per-operation proof. Syncable authenticators cannot be approved as unique company devices. `DeviceService.cs`. |
| Protected credentials | Server P-256 key generation, Data Protection custody, WebAuthn none-attestation registration and ES256 assertions, fresh approved-authenticator proof per operation, no private-key response. `ManagedCredentialService.cs`. |
| Authorization | Organization/employee/credential/device/session state, RP/origin policy, explicit register/use denials and current assignments are checked server-side, including at completion. Revocation cancels pending operations. |
| Vaults and lifecycle | Logical assignment views, immutable creator and organization ownership, atomic assignment replacement/transfer, disable/quarantine, seven-day deletion request/cancel/finalize, retained tombstone and audit. Removing an employee preserves organizational assets. |
| Extension connection | Administrator-managed HTTPS server policy; opaque session held in trusted-context Chrome session storage; own-origin/top-frame/tab-bound portal messaging; exact preselection and fresh approval; cancellation/timeouts; no offline fallback to personal vault in managed mode. |
| Dashboard | CEO and employee views, permissions/RP policy, onboarding and lifecycle actions, MFA/recovery, devices, browser connection, approval screens, paged credential search and audit, mobile navigation and keyboard modal controls. |
| Schema | Seven EF migrations, explicit exact-schema legacy adoption, preserved audit timestamps and bounded database-side audit/credential paging. |
| Transport/package | .NET 10 LTS, HTTPS staging with exact Host validation, required MFA and certificate-protected persistent keys, bounded requests, rate limits and safe errors; nonroot, read-only Linux Docker package with pinned TLS health probe. |
| Recovery | Encrypted consistent database/key-ring/certificate bundle; checks protected assets before backup; restore locks down identities/devices/sessions and requires administrator re-enrollment. `RecoveryBundleTool.cs`. |

## Verification executed

The full `pwsh -NoProfile -File enterprise/test/verify.ps1` chain passed on Windows with the normal user crypto provider: API/backup builds, domain, persistence, migration, identity, MFA, device, managed, lifecycle, backup, recovery, HTTP, dashboard, HTTPS, smoke, isolated assertion proof and resolver. A second coordinated run passed after paging/candidate changes. Subsequent logging/runtime-host and recovery-file handling changes passed focused HTTP/HTTPS, backup/recovery and Linux checks. No skipped independent/provider check is counted as passed.

| Suite | Latest verified result |
| --- | --- |
| Domain / persistence / migrations | 12 / 4 / 6 checks |
| Application | 56 checks, including bounded credential pages/search and scoped summary |
| MFA | 31 checks |
| Approved authenticator | 15 synthetic checks |
| Managed credential | 20 synthetic checks, including >100 eligible records with duplicate exact matches |
| Lifecycle | 14 checks |
| Database backup / full recovery | 9 / 9 checks |
| HTTP / HTTPS | 13 / 24 assertions, including scoped paging and checking that diagnostics exclude synthetic private input |
| Linux Docker HTTPS | 30 assertions, including in-container readiness, synthetic RP registration/assertion, Linux full custody backup/restore, access lockdown and independent verification of the recovered key on Windows |
| Dashboard | 6 tests: first-password error retention, duplicate prevention, own-session signout, MFA secret clearing, approval cancellation and logout cancellation |
| Targeted client | Five Jest suites: 123 passed, two upstream todo cases; browser type check and new managed-file ESLint/Prettier passed |
| Stock authenticator | 32 passed, two upstream skipped cases and one upstream todo |
| Crypto regression | Three additional existing suites: 96 passed after dependency patches |
| Browser build | Final managed build after runtime/build-tool patches passed: main compiled with 109 upstream Sass/deprecation/cache/unused-file warnings; background compiled successfully |
| Visual review | Isolated agent-browser with fictional fixtures, desktop account and mobile passkey/employee screens. Account and passkey axe scans: zero violations/incomplete checks. Employee mobile table: zero violations, one offscreen contrast check incomplete. Mobile navigation defect fixed. This was not a real authenticated provider test. |

Commands also included `docker build -t spre-local:completion-test -f enterprise/deploy/Dockerfile enterprise`, `dotnet run --project enterprise/test/Spre.Http.Checks/Spre.Http.Checks.csproj --no-restore -- --container`, targeted Jest, browser TypeScript, ESLint on new managed files, and `node --test enterprise/test/dashboard.test.cjs`.

NuGet advisory query for the API including transitive dependencies reported no vulnerable packages. The initial pinned npm runtime audit reported ten packages (six high/four moderate). Targeted Angular 21.2.26, multer 2.5.0, node-forge 1.4.4 and transitive qs updates reduced `npm audit --omit=dev` to zero reported advisories. Angular packages were kept on the same major/minor and their installed runtime peer versions were checked. npm's resolver required `--force` during the transition and reported existing legacy ESLint peer conflicts; this is disclosed, not a claim that the full development dependency graph is clean. No upstream fetch, merge or baseline replacement occurred. The source revision is still based on `db029043d21a970b150468e8fc6641a56d591239`, with additive local commits to be recorded in status.

The broader development audit found101 packages including six critical; targeted build/CLI21.2.31, concurrently9.2.5 and Storybook10.6.9 updates reduced this to93 (zero critical, ten high,81 moderate, two low). Remaining development-tool findings require reviewed modernization and reachability/security testing before release. [Detailed triage](enterprise-dependency-review-2026-11-27.md). Runtime-only zero findings does not clear this blocker.

Windows sandbox DPAPI/CNG and TLS access caused earlier test failures; the normal Windows identity passed. An early test import and an EF record-projection translation failure in the new large-inventory regression were fixed, then that suite passed. Direct subprocess tests initially selected the machine's older dotnet host; they now derive the host from their own runtime, and direct HTTP/backup commands passed. No encryption was weakened to make tests pass.

## Not completed, and why

1. **Real Microsoft and PlayStation registration/sign-in with the new central service.** Only the original local-vault resolver has historical user-reported success. Synthetic RP verification is not evidence of either provider's acceptance. The new flow needs supervised company-owned disposable accounts and actual approved authenticators at the configured HTTPS origin.
2. **Independent security/protocol review.** The custom logical remote authenticator and company-origin UP/UV delegation need review. Source and negative tests do not replace it. Strix was not installed/configured and no independent scan occurred; Docker is now available locally. See ADR-014 for the material trust question.
3. **Actual remote hosting and organization rollout.** No target host, OS, stable domain/TLS provisioning or network topology has been supplied. A focused host/domain question is pending. A tested local Linux image and administrator policy files do not create a remote deployment.
4. **Production operational acceptance.** No physical authenticator rehearsal, off-host backup schedule, incident drill, monitoring/alert delivery, measured RPO/RTO, certificate rotation/re-wrapping program or migration/rollback rehearsal on the chosen host. Single protection-certificate recovery is supported; do not discard or replace the existing wrapping certificate/key ring without a reviewed migration.
5. **Scale and extended UI requirements.** One-million-record and 100-concurrent-user targets remain unmeasured. Credential/audit reads are bounded; employee and policy screens are intended for a small internal deployment. Audit export/filtering, automated retention/cleanup and a paged broad managed picker beyond 100 candidates are not implemented. Exact-hint selection queries the full eligible set safely.
6. **Release/distribution clearance.** Local source is built; no store submission, public packaging, code signing, remote push or employee installation occurred. New MIT dependencies are identified; the complete transitive and per-file Bitwarden licensing/branding review remains open.

The feature flag remains off by default. These open items prevent calling the full requested system production-ready; they are not replaced by a milestone completion claim.

## Handoff

Use [installation](../enterprise/deploy/README.md), [administrator/employee guide](../docs/enterprise/USER_GUIDE.md), [API](../docs/enterprise/DATA_AND_API.md), [ADR-014](../docs/decisions/ADR-014-managed-authenticator-boundary.md) and [current status](../docs/PROJECT_STATUS.md). No account secrets or real credential inventories appear in this report. No production database or real provider account was modified during this run.

Client local Git commits: `9b8f0eb` (reviewed dependency remediation) and `fba806d` (managed authenticator integration), on the preserved `db02904` ancestry. No remote push or public release occurred. Windows users can launch the separate local management console with `pwsh -NoProfile -File enterprise/start-local.ps1`; the launcher was syntax-checked and selects the local .NET 10 SDK. The verified Linux image is tagged `spre-local:completion-test`; it is a test artifact, not an installed company service.
