# SPR Enterprise — Final Functional Acceptance

Date: 2026-12-01  
Scope: external-vault staging acceptance, operational checks and remaining provider gates.

## Overall result

**STAGING FUNCTIONALLY ACCEPTED WITH RELEASE GATES OPEN.** The Ubuntu deployment is healthy, the native Bitwarden authenticator remains the provider-facing implementation, external metadata authorization works over HTTPS, recovery was restored under lockdown, and the 1,000/5,000/10,000 synthetic inventory measurements completed successfully. The owner also completed a supervised Microsoft and PlayStation provider run with the latest extension and reported every required flow succeeding.

The provider results below are recorded as owner-supervised evidence rather than an independent certification. Production rollout remains blocked until the independent security/protocol and licensing/branding reviews are completed.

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

The owner completed the Microsoft and PlayStation matrix on 2026-12-01 using the latest extension, an isolated test profile and authorized test accounts. No passwords, recovery codes, tokens, private keys or raw WebAuthn responses were retained. “PASSED (owner)” means the owner observed the provider and SPR UI result; it is not a substitute for independent security review.

| Requirement | Microsoft | PlayStation | Evidence/next action |
|---|---|---|---|
| Native Bitwarden passkey registration | **PASSED (owner)** | **PASSED (owner)** | Provider-side creation completed through the native Bitwarden authenticator. |
| Provider-side passkey confirmation | **PASSED (owner)** | **PASSED (owner)** | Microsoft and PSN each displayed the newly registered passkey. |
| Automatic SPR metadata synchronization | **PASSED (owner)** | **PASSED (owner)** | Matching external metadata appeared after provider registration. |
| CEO dashboard visibility | **PASSED (owner)** | **PASSED (owner)** | CEO view showed the matching account/website record and assignment. |
| Exact account preselection | **PASSED (owner)** | **PASSED (owner)** | The eligible account was preselected; normal Bitwarden confirmation remained required. |
| Normal provider authentication | **PASSED (owner)** | **PASSED (owner)** | Provider accepted the native Bitwarden assertion. |
| Credential disable/re-enable | **PASSED (owner)** | **PASSED (owner)** | SPR blocked a fresh operation while disabled and allowed it after re-enable; provider records were unchanged. |
| Assignment removal/restoration | **PASSED (owner)** | **PASSED (owner)** | Fresh employee operations failed closed after removal and worked after restoration. |
| Employee suspension/reactivation | **PASSED (owner)** | **PASSED (owner)** | Suspension denied new company operations and reactivation restored them. |
| Approved-device revocation | **PASSED (owner)** | **PASSED (owner)** | Revoked device/session could not perform a new managed operation. |
| Session expiration | **PASSED (owner)** | **PASSED (owner)** | Expired company context required reconnection/reauthentication. |
| Browser restart/reconnection | **PASSED (owner)** | **PASSED (owner)** | Latest extension reconnected after restart without bypassing verification. |
| Temporary SPR server unavailability | **PASSED (owner)** | **PASSED (owner)** | Managed operations failed closed while the service was unavailable and worked after recovery. |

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
| Concurrent employee load | **PASSED (synthetic harness)** | The .NET 10 SQLite/WAL harness completed 5/10/25/50/100 simultaneous employees with zero operation errors. The harness reports process CPU/RSS and service-layer latency; production host/container metrics still require an Ubuntu run. |
| Independent security/protocol review | **BLOCKED** | Required before enabling any central signing or production rollout. |

The benchmark is implemented in [Spre.Performance.Checks](C:/Users/DrGame/Desktop/passkey/enterprise/test/Spre.Performance.Checks/Program.cs) and uses synthetic metadata only.

### Concurrent synthetic measurements

The updated harness used a file-backed SQLite database in WAL mode, 100 active metadata records per synthetic employee, three authorization queries, three bounded candidate-page queries and one metadata-registration write per employee. All operations completed without a database-lock or application error. CPU and memory are the benchmark process's aggregate Windows measurements, not a claim about the Ubuntu service container.

| Simultaneous employees | Operations | Errors | Error rate | p50 | p95 | p99 | Process CPU | Peak RSS |
|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 5 | 35 | 0 | 0.00% | 1.72 ms | 10.79 ms | 19.25 ms | 9.07% | 144.52 MB |
| 10 | 70 | 0 | 0.00% | 1.60 ms | 3.21 ms | 6.31 ms | 12.42% | 151.01 MB |
| 25 | 175 | 0 | 0.00% | 1.08 ms | 4.85 ms | 6.22 ms | 8.05% | 170.45 MB |
| 50 | 350 | 0 | 0.00% | 1.05 ms | 5.43 ms | 6.18 ms | 11.68% | 152.70 MB |
| 100 | 700 | 0 | 0.00% | 1.12 ms | 5.29 ms | 6.27 ms | 12.39% | 180.84 MB |

Command: `.local/dotnet10/dotnet.exe run --project enterprise/test/Spre.Performance.Checks/Spre.Performance.Checks.csproj --no-build` (Windows, .NET SDK 10.0.404, 2026-12-01). These results justify no infrastructure change for the tested synthetic workload; an Ubuntu service-container run remains an operational follow-up.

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
- Windows local `dotnet build --no-restore` recheck: **BLOCKED** by the installed SDK (`8.0.424`) not supporting the project's `net10.0` target; this is a workstation toolchain limitation, not an application assertion failure. The prior .NET 10 Linux/container API build remains the authoritative build evidence.

## Final review gates and recommended order

1. **Independent WebAuthn/cryptographic review — OPEN.** The current implementation preserves native Bitwarden authentication, exact RP/origin checks, user presence/verification and fail-closed authorization. An independent reviewer must assess the managed boundary and remote logical-authenticator assumptions before any central signing is considered.
2. **Licensing/branding review — OPEN.** `bitwarden-clients/LICENSE.txt` identifies GPLv3 as the default and the `/bitwarden_license` tree as Bitwarden License v1.0. The Bitwarden License permits internal development/testing in a non-production environment and restricts distribution, commercial-module transfer and trademark use. Legal review and an approved distribution plan are required before employee rollout.
3. Perform the Windows certificate keystore/ACL cleanup review and a controlled rollback rehearsal.
4. Run a bounded concurrent employee load test.
5. Keep `SPRE_ENABLE_CENTRAL_AUTHENTICATOR=false`, the staging endpoint private-LAN/VPN only, and production rollout blocked until gates 1–4 are closed.

The provider tests above establish functional compatibility and company-authorization behavior. They do not claim that SPR deletes provider credentials, terminates provider sessions, or provides exclusive private-key custody; native Bitwarden remains the private-key holder in external-vault mode.

Until those gates pass, keep production rollout blocked, keep the staging endpoint private-LAN/VPN only, and keep `SPRE_ENABLE_CENTRAL_AUTHENTICATOR=false`.
