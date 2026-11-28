# Smart Passkey Resolver Enterprise — Implementation Status

**Date:** 2026-11-28  
**Workspace:** `C:\Users\DrGame\Desktop\passkey`

## Executive summary

The local implementation is substantially built and tested as an **experimental, self-hosted enterprise prototype**. It now contains the CEO/employee management model, server-side authorization, employee lifecycle controls, audit tools, protected managed-credential APIs, an experimental managed browser authenticator, recovery/backup tooling, and a Linux/HTTPS deployment package.

It is **not yet a production Bitwarden replacement**. The remaining work is mainly external validation and operations: proving the central WebAuthn flow with real PSN/Microsoft accounts, reviewing the custom authenticator security model independently, selecting and provisioning the Ubuntu host/network/HTTPS identity, rehearsing production recovery and rotation, and authorizing rollout.

The existing personal-vault SPR resolver remains preserved. Its automatic passkey selection is separate from the enterprise central-custody track.

## What is implemented

### 1. Existing SPR passkey resolver

- Deterministic, exact account-hint matching is integrated into the pinned Bitwarden browser checkout.
- The resolver remains fail-safe: missing, stale, invalid, or ambiguous hints fall back to the normal Bitwarden picker.
- Microsoft/Outlook same-tab identifier capture and account-aware candidate selection are implemented in the experimental client path.
- The PSN and Outlook behavior already tested by the owner is the personal/local-vault path; it does not by itself prove central company custody.

### 2. CEO and employee organization model

- Local employee onboarding and first-password setup.
- Administrator/employee roles and authorization checks.
- Employee suspension, reactivation, session revocation, and lifecycle state changes.
- Employee-scoped views: an employee can see only their authorized view and own activity; administrators can manage the organization.
- Assignment-based logical vault views and atomic credential assignment replacement.
- Credential status/assignment controls, with tampered-client and unauthorized-access checks.

### 3. Authentication, devices, and recovery

- MFA enrollment/verification and negative-path tests.
- Approved-device registration and device authorization checks.
- Session listing/revocation and restore-time session invalidation.
- Encrypted backup/snapshot and restore tooling with synthetic recovery checks.
- Recovery flows and suspension recording after restore.

### 4. Protected managed credential service

- Protected managed credential registration/signing APIs exist in the local service.
- Requests check session validity, employee/device authorization, permission, RP/origin policy, assignment, and credential status.
- Candidate paging endpoint is implemented with bounded offsets/pages and exact account-hint filtering before paging.
- The client validates page metadata and candidate fields, aggregates only within a fixed cap, and fails closed on malformed or oversized inventories.
- The legacy unpaged endpoint remains bounded for compatibility.

### 5. CEO dashboard and audit controls

- Bitwarden-inspired administrator dashboard UI.
- Employee onboarding and organization management screens.
- Administrator Activity filters by action, actor, and date range.
- Administrator-only bounded CSV audit export.
- Opt-in hourly audit retention (`SPRE_AUDIT_RETENTION_DAYS`, validated from 30–3650 days; disabled by default).
- Audit records intentionally expose identifiers, action/result, and timestamps rather than private keys, passwords, raw WebAuthn responses, or tokens.

### 6. Deployment and documentation

- Local launcher and a Linux HTTPS deployment package are present.
- Deployment/environment examples and operational runbook are documented.
- Architecture, security boundary, data/API, testing, status, and phase reports are maintained.
- Root and nested Bitwarden client changes are committed locally. Both code repositories were clean immediately before this report was created; this report is the new uncommitted file.

## Verification completed

The latest local verification included:

| Area | Result |
| --- | ---: |
| Domain checks | 12 assertions passed |
| Persistence checks | 4 assertions passed |
| Migration checks | 6 assertions passed |
| Application checks | 57 assertions passed |
| MFA checks | 31 assertions passed |
| Device checks | 15 assertions passed |
| Managed credential checks | 21 assertions passed |
| Lifecycle checks | 14 assertions passed |
| Recovery checks | 9 assertions passed |
| Backup checks | 9 assertions passed |
| HTTP checks | 15 assertions passed |
| HTTPS checks | 26 assertions passed |
| Dashboard tests | 7 passed |
| Synthetic WebAuthn proof | 8 checks passed |
| Resolver regression | 5 checks passed |
| Managed browser authenticator Jest tests | 10 passed |
| Browser TypeScript check | Passed |
| API build | Passed with zero warnings/errors |
| JavaScript syntax check | Passed |

These are local/synthetic and regression checks. They are not a certification of PSN, Microsoft, WebAuthn-provider compatibility, production security, or operational readiness.

## Current local Git state

Root repository latest commit:

```text
9a6fa09 feat(enterprise): add audit filters to dashboard
```

Nested `bitwarden-clients/` latest commit:

```text
205bc5b feat(fido2): page managed credential candidates
```

No remote push, public publication, employee installation, live provider deployment, or production rollout has occurred.

The only current root working-tree change is this report file.

## What is still not complete

### A. Central WebAuthn/provider acceptance

- The experimental managed authenticator and central registration/signing path have not been proven against live PSN and Microsoft/Outlook registration and sign-in at the final HTTPS origin.
- Provider-specific behavior, account aliases, existing-session behavior, cancellation, retry, revocation, and recovery still need supervised tests.
- Synthetic WebAuthn tests do not prove that an external provider will accept this custom remote-authenticator design.

### B. Security and trust-boundary review

- An independent review is still required for the custom remote authenticator, employee-to-server trust model, company-origin user-presence/user-verification delegation, key custody, and revocation behavior.
- The design must preserve RP/origin validation, challenge binding, user presence/verification, vault locking, and authorization boundaries.
- The CEO dashboard is designed to show credential metadata, assignment, status, and audit activity. It must not export employees’ raw private keys or passwords.

### C. Ubuntu host and internal network provisioning

- The always-on Ubuntu machine has not yet been installed/configured for this project.
- Static/reserved LAN addressing, internal hostname/DNS, firewall rules, SSH administration, Docker/Compose, storage, and monitoring still need to be provisioned.
- Internal HTTPS is required for employee browsers. A public domain is optional; a stable internal hostname plus a trusted internal CA is sufficient for a LAN/VPN deployment. Plain public HTTP is not acceptable.

### D. Production operations

- Production secret creation/rotation and certificate rotation/rewrap rehearsals.
- Off-host encrypted backups, isolated restore drills, RPO/RTO decisions, monitoring, alerting, incident response, upgrade/rollback drills, and capacity evidence.
- External tamper-evident audit storage and the organization’s legal retention decision.
- Full development-tool dependency advisory triage, complete licensing/branding/distribution review, and release packaging/signing.

### E. Rollout and acceptance

- Final employee workflow, support/runbook, onboarding/offboarding procedure, and administrator responsibilities.
- Staging acceptance with disposable company-owned accounts.
- Explicit production authorization after the security and provider gates pass.

## What I need from you for the next step

Please provide or decide the following. Do not send passwords, private keys, recovery codes, tokens, or raw WebAuthn responses in chat.

1. **Ubuntu host:** confirm the machine that will remain powered on, its Ubuntu Server version, available storage, and whether it is on a private LAN/VPN.
2. **Network identity:** provide a reserved private LAN address and choose an internal hostname such as `passkey.company.lan`. Confirm whether internal DNS is available.
3. **HTTPS trust:** choose either an existing internal certificate authority or an organization-controlled certificate workflow. The final origin must be stable and HTTPS.
4. **Authentication policy:** choose the safer model with approved platform-authenticator proof for sensitive operations, or explicitly request a password/TOTP-only redesign knowing it is weaker and requires a new security review.
5. **Supervised provider tests:** prepare disposable, company-owned PSN and Microsoft accounts in the test Chrome profile. Keep credentials private and enter them only in the browser during the supervised test.
6. **Policy decisions:** choose audit retention, backup/RPO/RTO targets, employee suspension/offboarding behavior, and who may approve credential registration/revocation.
7. **Security review authorization:** approve an independent review before any employee rollout or production claim.

## Recommended next implementation sequence

1. Freeze the current local commits and create a deployment configuration for the chosen Ubuntu host and internal HTTPS origin.
2. Run the service in an isolated staging LAN/VPN environment.
3. Execute supervised PSN and Microsoft registration/sign-in tests through the managed flow, including cancellation, wrong-account, revoked-credential, and suspended-employee cases.
4. Record provider results and either fix compatibility issues or document a provider limitation.
5. Run the independent protocol/security review and remediate findings.
6. Rehearse backup/restore, key rewrap, certificate rotation, monitoring, upgrade, and rollback.
7. Complete licensing/distribution review and authorize a limited employee pilot.

## Reference documents

- [Current project status](../docs/PROJECT_STATUS.md)
- [Enterprise continuation report](enterprise-continuation-2026-11-28.md)
- [Enterprise completion report](enterprise-completion-run-2026-11-27.md)
- [Enterprise security boundary](../docs/enterprise/SECURITY.md)
- [Deployment runbook](../enterprise/deploy/README.md)
- [Enterprise API/data contract](../docs/enterprise/DATA_AND_API.md)
- [Enterprise roadmap](../planning/enterprise/ROADMAP.md)

## Bottom line

The codebase is beyond a simple prototype: the local management, authorization, audit, recovery, dashboard, and managed-authenticator implementation exists and has substantial automated coverage. The project is not finished as a deployable company service until the Ubuntu environment, stable internal HTTPS origin, live provider tests, independent security review, production operations, and rollout authorization are completed.
