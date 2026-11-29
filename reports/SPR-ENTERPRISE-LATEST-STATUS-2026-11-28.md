# SPR Enterprise — Latest Implementation and Test Report

**Report date:** 2026-11-28  
**Current hosted stage:** Private Ubuntu staging  
**Active Compose project:** `spre-stage4`  
**Origin:** `https://slave-03.tail71f6ba.ts.net:8443`

## Executive summary

The SPR Enterprise codebase and private staging service are working for the implemented identity, employee, dashboard, audit, recovery, and deployment features. CEO and employee sign-in, MFA, employee isolation, suspension, session revocation, HTTPS, backup, and isolated recovery have all been verified.

The central company-passkey feature is still deliberately disabled. No production rollout should occur until live PSN/Microsoft compatibility testing and an independent security/protocol review are complete.

## 2026-11-29 compatibility hardening

The managed WebAuthn transport now preserves the browser's effective registration and assertion
requirements when it calls the staging service. Resident-key and user-verification inputs are
bound into the protected operation payload instead of being silently dropped; assertion flags now
follow the requested user-verification requirement. Protected P-256 keys are stored in the
platform-independent SEC1 ECPrivateKey form, with a compatibility importer for older PKCS#8
records. This fixes the Windows CNG signing failure observed in the local managed checks without
changing the server response boundary or exposing private key material.

Verification after the change: managed credential checks passed 22 assertions, the API and backup
tool built with zero warnings/errors, the browser managed-authenticator Jest suite passed 11 tests,
the root resolver suite passed 14 tests, and the Chrome build completed successfully (existing
upstream TypeScript unused-entry warnings remain). A local Windows recovery-check rerun is not
accepted as evidence: it still failed during certificate-backed asset verification with a platform
`CryptographicException`; the previously verified Linux staging recovery evidence remains the
authoritative result. The updated API/backup sources were rebuilt into the private Ubuntu
`spre-stage4` image and the container was recreated successfully; the post-deploy health probe
reported `healthy`, the restart policy remained `unless-stopped`, and managed mode remained
`false`. Live provider compatibility is unchanged and managed mode remains disabled.

## Implemented

### Existing passkey resolver

- Exact account-aware passkey selection in the pinned Bitwarden browser checkout.
- Microsoft/Outlook account-hint propagation.
- Fail-closed behavior for ambiguous or invalid hints.
- Existing personal-vault resolver behavior preserved.

### CEO and employee system

- Administrator/CEO and employee roles.
- Employee creation and temporary-password onboarding.
- First-password change workflow.
- MFA enrollment and verification.
- Separate employee sessions and employee-scoped activity.
- Employee suspension, reactivation, role changes, password reset, MFA reset, and session revocation.
- Server-side authorization for employee and organization operations.
- Logical vault/assignment model.

### Dashboard and audit

- CEO dashboard with Bitwarden-inspired layout.
- Employee dashboard with restricted navigation.
- Employee activity page with paging.
- CEO employee-management and activity views.
- Audit filtering and bounded CSV export.
- Optional audit retention policy.

### Deployment and recovery

- Ubuntu 26.04.1 LTS staging deployment.
- Docker Engine 29.10.1 and Compose v5.8.1.
- Persistent database and key-ring volumes.
- Private HTTPS on `192.168.8.151:8443`.
- Automatic restart policy (`unless-stopped`).
- Read-only container root, dropped capabilities, and `no-new-privileges`.
- Encrypted backup bundle creation.
- Isolated recovery restore with lockdown metadata.
- Managed authenticator remains disabled by configuration.

## Tests completed and results

### Local automated test suites

| Test area | Result |
| --- | ---: |
| Domain | 12 assertions passed |
| Persistence | 4 assertions passed |
| Migrations | 6 assertions passed |
| Application | 57 assertions passed |
| MFA | 31 assertions passed |
| Devices | 15 assertions passed |
| Managed credential service | 22 assertions passed |
| Lifecycle | 14 assertions passed |
| Recovery | 9 assertions passed |
| Backup | 9 assertions passed |
| HTTP | 15 assertions passed |
| HTTPS | 26 assertions passed |
| Dashboard | 8 tests passed |
| Synthetic WebAuthn proof | 8 checks passed |
| Resolver regression | 5 checks passed |
| Managed browser authenticator Jest suite | 10 tests passed |
| Browser TypeScript check | Passed |
| API build | Passed with zero warnings/errors |
| JavaScript syntax check | Passed |

### Hosted staging tests

- Docker Compose configuration validation: passed.
- Ubuntu image build: passed.
- Container health check: passed.
- Application health-check command: passed.
- Docker automatic restart policy: verified.
- TLS 1.3 certificate verification from Ubuntu: passed.
- TLS certificate verification from Windows OpenSSL: passed with verify code `0`.
- Windows TCP connectivity to port 8443: passed.
- Windows HTTPS dashboard response: `HTTP 200`.
- Chrome HTTPS trust: manually corrected and confirmed secure by the owner.
- Encrypted backup bundle creation: passed.
- Isolated bundle restore: passed.

### Live Microsoft compatibility attempt

- The managed registration flow reached the staging service and completed the protected central operation successfully (`registration/options` 200, operation retrieval 200, operation completion 200).
- The Microsoft account did not retain or list the new passkey afterward.
- Result: central credential generation passed, but Microsoft provider registration acceptance failed or remains unconfirmed. The managed authenticator must remain experimental and is not production-compatible based on this attempt.
- The test window was closed afterward: staging `SPRE_ENABLE_MANAGED_CREDENTIALS=false`, the Chrome policy is `spreManagedMode=0`, and the staging container remains healthy.

### Manual CEO tests

- CEO sign-in: passed.
- CEO MFA enrollment using KeePassXC TOTP: passed.
- CEO recovery-code display: completed.
- CEO password change: completed.
- CEO dashboard access: passed.
- CEO employee creation: passed.
- CEO activity visibility: passed.
- CEO employee suspension: passed.

### Manual employee tests

- Temporary-password first sign-in: passed.
- Employee password change: passed.
- Employee MFA enrollment using a separate KeePassXC TOTP entry: passed.
- Employee dashboard access: passed.
- Employee role displayed correctly: passed.
- Employee-only navigation: passed.
- Employee activity page showed scoped events: passed.
- Employee vault page showed only assigned records: passed.
- Employee received `401` and was signed out after CEO suspension: passed.

## Test quality and known test corrections

The final verified tests pass. During staging preparation, two non-production issues were corrected before final verification:

1. The first generated private CA lacked standard CA key-usage extensions; it was regenerated correctly and TLS verification then passed.
2. The first synthetic smoke harness assumed the wrong numeric employee-role value; the harness was corrected and the complete smoke test passed.

These were test/deployment preparation issues, not unresolved application failures.

## Current project phase

The project is in **P15 — private hosted staging**, partially complete.

Earlier local implementation phases P03–P13 have substantial evidence. P16 production has not started.

## Not implemented or not yet accepted

### Central passkey custody and provider use

- Managed central passkey operations are disabled.
- Live PSN registration/sign-in through the central service has not been proven.
- Live Microsoft/Outlook registration/sign-in through the central service has not been proven.
- Provider revocation, account-alias, retry, cancellation, and existing-session behavior remain unverified.
- Synthetic WebAuthn signatures are not provider certification.

### Security and production acceptance

- Independent security/protocol review of the remote authenticator and central custody boundary.
- Formal RP/origin, user-presence/user-verification, key custody, and revocation review.
- Production firewall/ACL policy and internal certificate-authority ownership.
- Off-host backup copying, monitoring, alerting, RPO/RTO, rotation, rollback, and incident rehearsals.
- External tamper-evident audit storage and retention governance.
- Capacity testing at the intended employee/credential scale.
- Complete dependency advisory triage and licensing/branding/distribution review.
- Employee rollout authorization and support procedures.

### Minor UI follow-up

Employee activity now labels an administrator actor as **“Organization administrator”** when administrator identities are intentionally not included in the employee-scoped response. The change is covered by the dashboard regression suite and does not alter authorization or audit data.

## Next steps

### Immediate

1. Reactivate the test employee if continued testing is needed.
2. Confirm the CEO sees the employee and audit events in the CEO panel.
3. Keep managed credentials disabled until the isolated compatibility gate is approved.
4. Use the guarded `enterprise/deploy/toggle-managed-staging.sh` helper for any staging toggle; it requires an explicit acknowledgement, backs up `staging.env`, validates Compose, and waits for a healthy replacement container. Its refusal path was verified on `spre-stage4` and left managed mode disabled.

### Next technical gate

1. Prepare disposable company-owned PSN and Microsoft accounts.
2. Use a separate Chrome test profile and the private staging origin.
3. Obtain explicit approval for an isolated managed-mode compatibility test.
4. Enable managed mode only for that isolated test window.
5. Register/approve the required native authenticator.
6. Test provider registration, sign-in, account matching, cancellation, revocation, and suspension.
7. Disable managed mode again if any provider or security result is inconclusive.

### Before production

1. Complete independent security/protocol review.
2. Complete operational recovery and rotation rehearsals.
3. Complete licensing and distribution review.
4. Define employee onboarding/offboarding and support policy.
5. Configure monitoring, off-host backups, retention, and firewall rules.
6. Obtain explicit production authorization.

## Bottom line

The implemented management and staging system is functioning successfully, and the tested identity/employee access controls behave as designed. The next meaningful milestone is controlled live-provider compatibility testing followed by independent security review. Central company passkey use and production rollout remain intentionally blocked until those gates pass.

## Evidence

- [Staging deployment report](staging-deployment-2026-11-28.md)
- [Previous current-status report](SPR-ENTERPRISE-CURRENT-STATUS-2026-11-28.md)
- [Project status](../docs/PROJECT_STATUS.md)
- [Deployment runbook](../enterprise/deploy/README.md)
- [Enterprise security boundary](../docs/enterprise/SECURITY.md)
