# SPR Enterprise — Final Functional Acceptance

Date: 2026-12-01  
Scope: external-vault staging acceptance, operational checks and remaining provider gates.

## Overall result

**STAGING ACCEPTED WITH PROVIDER GATES OPEN.** The Ubuntu deployment is healthy, the native Bitwarden authenticator remains the provider-facing implementation, external metadata authorization works over HTTPS, recovery was restored under lockdown, and the 1,000/5,000/10,000 synthetic inventory measurements completed successfully.

Production rollout remains blocked. Microsoft and PlayStation provider acceptance was not independently repeated in this acceptance run, and independent security/licensing reviews are still required.

## P0 — Verification clarification

| Check | Status | Evidence |
|---|---|---|
| Ubuntu service availability | **PASSED** | `spre-stage4-spre-1`, image `spre-local:staging-20261201-r3`, healthy, zero restarts. |
| Ubuntu certificate-pinned health probe | **PASSED** | `dotnet /app/Spre.Api.dll --health-check` exited 0. |
| HTTPS chain from Windows | **PASSED** | OpenSSL verified the staging chain against `.local/spre-root-ca.crt`. |
| Loopback HTTP/MFA checks | **PASSED** | 15 assertions with the local .NET 10 SDK. |
| Linux HTTPS/MFA checks | **PASSED** | 24 assertions inside a .NET 10 SDK container on Ubuntu. This exercised external mode, device binding, RP rule, metadata registration and metadata authorization. |
| Windows `verify.ps1` wrapper | **BLOCKED** | Docker Desktop's Windows named pipe/daemon was unavailable; no application assertion was attributed as failed. |
| Windows self-signed HTTPS harness | **BLOCKED** | The synthetic TLS certificate import fails before the first HTTP assertion on this workstation. The equivalent Linux HTTPS run passed. |
| Windows certificate-key ACL/keystore cleanup | **NOT TESTED** | The API now uses machine-backed certificate keys on Windows, but a separate ACL/keystore cleanup review is still required before Windows production hosting. |
| Central signing verification | **NOT TESTED BY DESIGN** | `SPRE_ENABLE_CENTRAL_AUTHENTICATOR=false`; central signing remains disabled. |

The incomplete Windows checks are harness/environment limitations, not evidence that the Ubuntu deployment is unhealthy. The completed Linux and Ubuntu checks should not be repeated unless the image or configuration changes.

## P1 — Provider functionality matrix

No disposable Microsoft or PlayStation accounts were supplied in an isolated browser profile for this acceptance run. Therefore no provider result is claimed from synthetic tests or historical owner-supervised sessions.

| Requirement | Microsoft | PlayStation | Evidence/next action |
|---|---|---|---|
| Native Bitwarden passkey registration | **NOT TESTED** | **NOT TESTED** | Run with authorized disposable accounts and the latest extension. |
| Provider-side passkey confirmation | **NOT TESTED** | **NOT TESTED** | Confirm the credential appears in the provider security page. |
| Automatic SPR metadata synchronization | **NOT TESTED** | **NOT TESTED** | Observe the CEO record only after native registration succeeds. |
| CEO dashboard visibility | **NOT TESTED** | **NOT TESTED** | Verify RP/origin/account label and externally-held wording. |
| Exact account preselection | **NOT TESTED** | **NOT TESTED** | Use one unambiguous account hint; preserve normal Bitwarden confirmation. |
| Normal provider authentication | **NOT TESTED** | **NOT TESTED** | Confirm provider accepts the native Bitwarden assertion. |
| Credential disable/re-enable | **NOT TESTED** | **NOT TESTED** | Test SPR authorization separately from provider deletion. |
| Assignment removal/restoration | **NOT TESTED** | **NOT TESTED** | Use fresh sessions and verify the exact account fails closed. |
| Employee suspension/reactivation | **NOT TESTED** | **NOT TESTED** | Verify SPR session/access revocation; do not claim provider-session revocation. |
| Approved-device revocation | **NOT TESTED** | **NOT TESTED** | Verify the extension must reconnect with an approved device. |
| Session expiration | **NOT TESTED** | **NOT TESTED** | Verify stale company connection is cleared and reauthentication is required. |
| Browser restart/reconnection | **NOT TESTED** | **NOT TESTED** | Reload the latest extension and reconnect the employee session. |
| Temporary SPR server unavailability | **NOT TESTED** | **NOT TESTED** | Confirm fail-closed behavior without bypassing native Bitwarden confirmation. |

Synthetic control-plane coverage is already **PASSED**: managed authorization, exact account mismatch handling, disable/re-enable, assignment revocation, device revocation, operation expiry and permission enforcement are covered by the 30-assertion managed suite and the 24-assertion Linux HTTPS run.

## P2 — Company ownership and Bitwarden boundaries

| Question | Status | Finding |
|---|---|---|
| Organization-owned vault/collection feasibility | **PASSED (architecture review)** | Bitwarden organizations and collections are the maintainable ownership model, subject to licensing and a separately reviewed server/API integration. |
| Private-key location | **PASSED (confirmed boundary)** | Native Bitwarden vaults retain the private key. SPR stores RP/origin/account/assignment metadata only. |
| Employee cached credentials | **NOT TESTED LIVE** | Bitwarden clients may cache authorized encrypted vault data; suspension does not prove every local cache is erased. |
| Credential use outside SPR | **NOT TESTED LIVE** | A user with an unlocked native vault may use native Bitwarden credentials unless organization/client controls prevent it. |
| Suspension effect | **PASSED SYNTHETICALLY** | SPR sessions and authorization are revoked. Existing provider sessions/passkeys are not automatically deleted. |
| Administrative disable/delete | **PASSED SYNTHETICALLY** | SPR blocks future authorized operations; it does not revoke the provider credential. |
| Employee transfer/offboarding | **PASSED SYNTHETICALLY** | Assignment transfer and replacement are covered by application/lifecycle checks. Provider-side removal remains separate. |
| Licensing/branding | **BLOCKED** | GPLv3/commercial Bitwarden-license paths, notices, branding and employee distribution require legal review. |

No organization-server migration was performed.

## P3 — Operational acceptance

| Requirement | Status | Evidence |
|---|---|---|
| Encrypted Ubuntu backup creation | **PASSED** | Bundle created from r3; mode `600`, owner `1654:1654`. |
| Isolated Ubuntu restoration | **PASSED** | Restore completed under lockdown. SQLite integrity was `ok`; sessions and recovery codes were `0`; CEO recovery state requires password/MFA reconciliation; 26 credential rows and 27 assignments were preserved. Temporary restore artifacts were removed afterward. |
| Rollback procedure | **PARTIALLY PASSED** | Current r3 and rollback image `spre-local:staging-20261128` are both retained and inspectable. A live rollback was not performed because it would intentionally interrupt the healthy staging service. |
| 1,000 synthetic records/employee | **PASSED** | Authorization p50 `1.27 ms`; bounded credentials page p50 `2.75 ms`. |
| 5,000 synthetic records/employee | **PASSED** | Authorization p50 `1.70 ms`; bounded credentials page p50 `9.25 ms`. |
| 10,000 synthetic records/employee | **PASSED** | Authorization p50 `2.58 ms`; bounded credentials page p50 `20.98 ms`. |
| Concurrent employee load | **NOT TESTED** | No load generator or multi-client concurrency run was performed; add one before production capacity approval. |
| Independent security/protocol review | **BLOCKED** | Required before enabling any central signing or production rollout. |

The benchmark is implemented in [Spre.Performance.Checks](C:/Users/DrGame/Desktop/passkey/enterprise/test/Spre.Performance.Checks/Program.cs) and uses synthetic metadata only.

## Regression evidence

- Domain: 12 assertions passed.
- Persistence: 4 constraints passed.
- Migrations: 6 assertions passed.
- Application: 57 assertions passed.
- MFA: 31 assertions passed.
- Device: 15 assertions passed.
- Managed credentials: 30 assertions passed.
- Lifecycle: 14 assertions passed.
- Backup: 9 Windows assertions passed.
- Recovery: 9 assertions passed.
- Dashboard: 8/8 passed.
- Windows PowerShell API smoke: passed.
- Chrome production build: passed; existing non-fatal unused-entry warnings remain.

## Remaining blockers and recommended order

1. Run the Microsoft and PlayStation matrix in a clean, isolated Chrome profile with authorized disposable accounts.
2. Record provider-side registration/authentication separately from SPR metadata and authorization results.
3. Perform the Windows certificate keystore/ACL cleanup review and a controlled rollback rehearsal.
4. Run a bounded concurrent employee load test.
5. Complete independent WebAuthn/cryptographic and Bitwarden licensing/branding reviews.

Until those gates pass, keep production rollout blocked, keep the staging endpoint private-LAN/VPN only, and keep `SPRE_ENABLE_CENTRAL_AUTHENTICATOR=false`.
