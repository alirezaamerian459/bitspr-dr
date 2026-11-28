# Smart Passkey Resolver Enterprise — Current Project Status

**Status date:** 2026-11-28  
**Repository:** `C:\Users\DrGame\Desktop\passkey`  
**Staging host:** `slave-03` (`192.168.8.151`)  
**Staging origin:** `https://slave-03.tail71f6ba.ts.net:8443`

## Executive summary

SPR Enterprise is now deployed as a private Ubuntu staging service. The local codebase, enterprise management API, CEO dashboard, employee lifecycle controls, audit tools, recovery tooling, and experimental managed-authenticator transport are implemented and have substantial automated coverage.

The hosted staging service is healthy and has passed synthetic CEO/employee management, HTTPS, backup, and isolated recovery checks. The experimental central passkey mode is still disabled. This is not production approval: live PSN/Microsoft provider acceptance, independent security review, production operations, and employee rollout remain open.

## What has been implemented

### Existing SPR resolver

- Exact account-aware passkey candidate matching in the pinned Bitwarden browser checkout.
- Microsoft/Outlook same-tab account-hint propagation.
- Fail-closed behavior for missing, stale, malformed, or ambiguous hints.
- Existing personal-vault behavior preserved.

### Enterprise identity and organization management

- CEO/administrator and employee roles.
- Employee onboarding and temporary-password change.
- MFA enrollment and verification.
- Approved-device and session controls.
- Employee suspension, reactivation, role changes, password reset, MFA reset, and session revocation.
- Server-side organization authorization and logical assignment-based vault views.
- Atomic credential assignment replacement and transfer checks.

### Managed credential service

- Protected managed credential registration/signing APIs in the local service.
- Session, MFA/device, permission, assignment, credential-state, RP, and origin checks.
- Bounded managed-candidate paging.
- Exact account-hint filtering before paging.
- Browser client validation, aggregate caps, and fail-closed malformed-page handling.
- Managed authenticator remains disabled by default and experimental.

### CEO dashboard and audit

- Bitwarden-inspired CEO dashboard.
- Employee management and logical vault views.
- Activity filtering by action, actor, and date range.
- Administrator-only bounded CSV audit export.
- Optional hourly audit retention with validated limits.
- Redacted audit content; no private keys, passwords, tokens, or raw WebAuthn responses are exposed.

### Recovery and deployment

- Encrypted SQLite/key-ring/protection-certificate recovery bundle tooling.
- Restore lockdown that invalidates sessions/devices, suspends other members, and requires recovery-admin password/MFA setup.
- Docker Compose deployment package with persistent data/key volumes.
- Read-only container filesystem, dropped capabilities, `no-new-privileges`, health check, rotating logs, and `unless-stopped` restart policy.
- Private HTTPS staging certificate and protected secret files.

## Current hosted staging state

- Ubuntu 26.04.1 LTS.
- Docker Engine 29.10.1.
- Docker Compose v5.8.1.
- Active Compose project: `spre-stage4`.
- Persistent volumes: `spre-stage4_spre_data` and `spre-stage4_spre_keys`.
- Service bound only to `192.168.8.151:8443`.
- Container health: `healthy`.
- Automatic restart: enabled (`unless-stopped`).
- Managed credential flag: `false`.
- No public deployment or production credentials.
- Temporary deployment SSH key removed after setup.

## Tests passed

### Existing local automated verification

| Area | Result |
| --- | ---: |
| Domain | 12 assertions |
| Persistence | 4 assertions |
| Migrations | 6 assertions |
| Application | 57 assertions |
| MFA | 31 assertions |
| Devices | 15 assertions |
| Managed credentials | 21 assertions |
| Lifecycle | 14 assertions |
| Recovery | 9 assertions |
| Backup | 9 assertions |
| HTTP | 15 assertions |
| HTTPS | 26 assertions |
| Dashboard | 8 tests |
| Synthetic WebAuthn proof | 8 checks |
| Resolver regression | 5 checks |
| Managed browser authenticator Jest suite | 10 tests |
| Browser TypeScript check | Passed |
| API build | Passed with zero warnings/errors |
| JavaScript syntax check | Passed |

### Hosted staging verification

- Docker Compose configuration validation passed.
- Production-style image build passed on Ubuntu.
- Container health check passed.
- Application `--health-check` passed.
- TLS 1.3 handshake and certificate verification passed from Ubuntu.
- Windows network connectivity to port 8443 passed.
- Windows OpenSSL certificate verification returned `Verify return code: 0 (ok)`.
- Windows HTTPS request returned the SPR dashboard HTML with `HTTP 200`.
- CEO password login, MFA enrollment, and MFA completion passed.
- CEO administrator role verification passed.
- Synthetic employee creation and first-password change passed.
- Employee MFA enrollment and completion passed.
- Employee role verification passed.
- Employee organization listing was denied with `403`.
- Employee own-activity access returned `200`.
- CEO suspension succeeded with `200`.
- Suspended employee login was denied with `401`.
- Encrypted recovery bundle creation passed.
- Isolated bundle restore passed and produced recovery-lockdown metadata.

## Current roadmap phase

The project is in **P15 — hosted staging**, with P03–P13 local implementation evidence available.

P15 is only partially complete because staging infrastructure is running, but provider compatibility, independent review, operational rehearsals, and rollout acceptance are still outstanding.

P16 production has not started.

## What is still left

### Mandatory technical validation

1. Install the staging CA certificate on the CEO Windows machine and each approved employee test device.
2. Log in to the dashboard as `ceo`, enroll TOTP, and save recovery codes privately.
3. Run supervised live PSN and Microsoft/Outlook registration and sign-in tests through the managed flow.
4. Test wrong-account, ambiguous-account, cancellation, retry, revoked credential, suspended employee, and provider-session behavior.
5. Complete an independent security/protocol review of central custody, remote authenticator behavior, RP/origin binding, user presence/verification, revocation, and recovery.

### Operations and production readiness

1. Define internal CA ownership and certificate renewal/rotation procedures.
2. Define firewall/ACL policy restricting port 8443 to the approved LAN/VPN ranges.
3. Configure off-host encrypted backup copying, retention, RPO, and RTO.
4. Add monitoring and alerting for health, disk/volume growth, certificate expiry, denied requests, and backup failures.
5. Rehearse upgrade, rollback, restore, certificate rotation, and key-rewrap procedures.
6. Decide external tamper-evident audit storage and legal retention period.
7. Complete full dependency-advisory triage and licensing/branding/distribution review.
8. Produce capacity evidence for the intended employee and credential volume.

### Rollout readiness

1. Define employee onboarding/offboarding and support procedures.
2. Define who may approve devices, register/revoke credentials, and suspend employees.
3. Complete staging acceptance with company-owned disposable provider accounts.
4. Obtain explicit production authorization before enabling managed credentials or enrolling employees.

## What the owner should do next

### Immediate dashboard access

1. Install [the staging CA certificate](../.local/spre-root-ca.crt) into Windows **Trusted Root Certification Authorities** for the current user.
2. Restart Chrome and open `https://slave-03.tail71f6ba.ts.net:8443/`.
3. Read the bootstrap password locally on Ubuntu from the protected file. Do not send it in chat:

   ```bash
   cat /home/thunder/spre-enterprise/secrets/bootstrap-password
   ```

4. Sign in as `ceo`, enroll TOTP, save the recovery codes, and change the bootstrap password from My account.

### Then provide/confirm

- Approved disposable PSN and Microsoft test accounts for supervised staging tests.
- Whether all employee devices can trust the internal CA.
- Approved LAN/VPN ranges for the 8443 firewall rule.
- Audit retention, backup/RPO/RTO, and employee offboarding policies.
- Approval for independent security/protocol review.

## Important limitations

- The CEO sees credential metadata, assignments, state, and audit activity; raw employee private keys and passwords are not exported to the CEO dashboard.
- Synthetic WebAuthn evidence does not prove PSN or Microsoft acceptance.
- A healthy container and passing backup restore do not establish production readiness.
- The managed authenticator remains disabled until live compatibility and security review gates pass.
- The private CA is suitable for controlled staging only; it is not a replacement for an approved organization-wide certificate authority.

## Evidence files

- [Detailed staging deployment report](staging-deployment-2026-11-28.md)
- [Enterprise continuation report](enterprise-continuation-2026-11-28.md)
- [Implementation status report](implementation-status-2026-11-28.md)
- [Project status](../docs/PROJECT_STATUS.md)
- [Deployment runbook](../enterprise/deploy/README.md)
- [Enterprise security boundary](../docs/enterprise/SECURITY.md)
- [Enterprise roadmap](../planning/enterprise/ROADMAP.md)

## Bottom line

The application is deployed and working in private staging with strong local and synthetic test evidence. The next step is controlled owner-side dashboard setup followed by supervised live-provider testing and independent security review. Production rollout should remain blocked until those gates and the operational controls above are complete.
