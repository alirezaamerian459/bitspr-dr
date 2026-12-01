# SPR Enterprise — Release Readiness

Date: 2026-12-01  
Release candidate: private staging only  
Status: **FUNCTIONALLY READY FOR SUPERVISED STAGING; NOT APPROVED FOR PRODUCTION EMPLOYEE DISTRIBUTION**

This report records the current release-preparation evidence. It preserves the native Bitwarden authenticator and the working deterministic resolver. Experimental central signing remains disabled.

## Release checkpoint and tested configuration

| Item | Result | Evidence |
|---|---|---|
| Stable Git checkpoint | **PASSED** | Root commits `275a08f` and `8879973`; tags `spr-stage4-acceptance-2026-12-01` and `spr-stage4-acceptance-2026-12-01-r2`. A final release-prep tag will be created after this report and the concurrency harness are committed. |
| Browser extension build | **PASSED** | `bitwarden-clients/apps/browser/build` exists and was owner-tested with Microsoft and PlayStation. Staging package: [`spr-enterprise-browser-extension-staging-20261201.zip`](../artifacts/spr-enterprise-browser-extension-staging-20261201.zip). SHA-256: `F5A686F9DEA09384BFFBEE704D1836433C19279E7DC527B14384BA91E711A7FC`. |
| Ubuntu image | **PASSED** | Compose project `spre-stage4`; image `spre-local:staging-20261201-r3`; prior rollback image `spre-local:staging-20261128` retained. |
| Managed metadata mode | **PASSED** | `SPRE_ENABLE_MANAGED_CREDENTIALS=true` during the isolated test window. |
| Central signing | **PASSED (disabled)** | `SPRE_ENABLE_CENTRAL_AUTHENTICATOR=false`. No production central signing path is enabled. |
| HTTPS/network boundary | **PASSED for staging** | HTTPS certificate verification passed; endpoint remains private-LAN/VPN only. No public exposure is authorized. |
| Native authenticator | **PASSED** | Original Bitwarden registration/assertion, user confirmation and provider verification remain in the flow. |

## Functional acceptance

Owner-supervised Microsoft and PlayStation tests passed with the latest extension and authorized test accounts:

- native provider registration appeared on the provider security pages;
- SPR metadata synchronized only after provider registration;
- CEO visibility, employee assignment and exact account preselection worked;
- normal provider authentication worked;
- disable/re-enable, assignment removal/restoration, employee suspension/reactivation,
  device revocation, session expiry, browser reconnection and service-unavailability
  fail-closed behavior worked.

These results demonstrate functional compatibility and SPR authorization behavior. They do not mean SPR deletes provider passkeys, terminates provider sessions or owns the native Bitwarden private key.

## Company credential ownership recommendation

### Recommended architecture: Approach A

Keep the existing SPR management backend and use Bitwarden's original organization, collection, encrypted-vault, synchronization and WebAuthn paths for provider credentials. SPR remains the management layer for:

- independent employee identities;
- exact RP/origin policy;
- non-secret credential metadata;
- employee-specific assignments;
- CEO disable, suspension, device and audit controls;
- safe resolver preselection.

Do not migrate to a Bitwarden server fork for this release. The workspace contains the client checkout, not a separately pinned Bitwarden server checkout. A server integration would add identity linking, API/version compatibility, migration, backup and licensing risk without providing CEO plaintext access to employee private keys.

### Ownership and custody limits

| Question | Release conclusion |
|---|---|
| Where is the native private key? | In the encrypted native Bitwarden vault. SPR receives metadata only in external-vault mode. |
| Can an employee cache authorized data? | Yes, encrypted local/offline client caching may exist while the vault is unlocked. Suspension is not proof that every cache is erased. |
| Can a copied credential be used outside SPR? | Potentially, if the native vault is unlocked and the provider accepts it. SPR does not claim exclusive custody. |
| Does suspension delete Microsoft/PSN credentials? | No. Provider-side removal and session termination are separate workflows. |
| Can the CEO reassign access? | Yes, through SPR assignment controls and the supported organization/collection workflow. |
| Does deleting SPR metadata delete provider data? | No. It affects future SPR authorization and local SPR records only. |

No organization-server migration or commercial-module distribution was performed.

## Concurrent synthetic performance

The existing performance tool was extended without changing runtime infrastructure. It uses a temporary file-backed SQLite database in WAL mode, 100 metadata records per employee, three authorization queries, three bounded candidate-page queries and one metadata-registration write per employee. It reports process CPU/RSS and operation latency.

Command:

```text
.local/dotnet10/dotnet.exe run --project enterprise/test/Spre.Performance.Checks/Spre.Performance.Checks.csproj --no-build
```

Environment: Windows 10, bundled .NET SDK 10.0.404, 2026-12-01. Results:

| Employees | Operations | Errors | Error rate | p50 | p95 | p99 | CPU | Peak RSS |
|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 5 | 35 | 0 | 0.00% | 1.72 ms | 10.79 ms | 19.25 ms | 9.07% | 144.52 MB |
| 10 | 70 | 0 | 0.00% | 1.60 ms | 3.21 ms | 6.31 ms | 12.42% | 151.01 MB |
| 25 | 175 | 0 | 0.00% | 1.08 ms | 4.85 ms | 6.22 ms | 8.05% | 170.45 MB |
| 50 | 350 | 0 | 0.00% | 1.05 ms | 5.43 ms | 6.18 ms | 11.68% | 152.70 MB |
| 100 | 700 | 0 | 0.00% | 1.12 ms | 5.29 ms | 6.27 ms | 12.39% | 180.84 MB |

No SQLite lock or application errors occurred. These results justify no infrastructure change for the tested synthetic service-layer workload. Ubuntu service-container CPU/RAM and network-level concurrency remain an operational follow-up; the Windows process measurements must not be presented as production capacity certification.

## Operational reliability

| Requirement | Status | Actual result or blocker |
|---|---|---|
| Encrypted backup creation | **PASSED** | r3 bundle was created with restricted ownership/mode and authenticated encryption. |
| Isolated restore | **PASSED** | SQLite integrity was `ok`; sessions/recovery codes were reset; credential and assignment counts were preserved. |
| Off-host backup copy | **BLOCKED** | An independent off-host destination and restore owner have not been verified in this workspace. Configure this before employee rollout. |
| Controlled live rollback | **PARTIALLY PASSED** | Stable tags and the previous image are retained. A live rollback rehearsal was not executed because it would interrupt the healthy staging writer. Run it on an isolated copy before production. |
| Certificate-key permissions | **PARTIALLY PASSED** | Linux staging is healthy; Windows uses machine-backed certificate keys. A separate Windows ACL/keystore cleanup review remains open. |
| Monitoring/alerting | **PARTIALLY PASSED** | Health probe, restart policy and rotating container logs exist. External alert delivery, certificate-expiry alerting and tamper-evident audit storage are not configured. |
| Native Bitwarden vault recovery | **BLOCKED** | SPR custody recovery was tested; recovery of an actual Bitwarden organization vault requires a separately authorized Bitwarden backup/restore procedure. |
| Windows .NET SDK | **MITIGATED** | System SDK 8.0.424 cannot target `net10.0`; the checked local SDK `.local/dotnet10` 10.0.404 built and ran the performance harness successfully. Install/review a supported .NET 10 toolchain before Windows server development. |

## Security and licensing gate

The documented security boundary and ADR-014 were reviewed. Exact RP/origin validation, native user presence/verification, MFA, approved-device checks, transaction rechecks and fail-closed behavior remain intact. No central signer was enabled and no provider security control was bypassed.

The Bitwarden repository states GPLv3 is the default and `/bitwarden_license` is covered by Bitwarden License v1.0. The inspected Bitwarden License allows internal development/testing in a non-production environment but restricts distribution, commercial-module transfer, trademark changes and competing products. Notices, branding, commercial-module scope and employee distribution require legal review.

**Independent WebAuthn/cryptographic review and independent licensing review remain release blockers.** No self-review by the implementing agent is represented as an independent certification. A Strix run was not performed because the CLI/LLM setup is not configured locally.

## Employee deployment materials prepared

- Extension staging package: [`artifacts/spr-enterprise-browser-extension-staging-20261201.zip`](../artifacts/spr-enterprise-browser-extension-staging-20261201.zip).
- [Employee deployment guide](../docs/enterprise/EMPLOYEE_DEPLOYMENT_GUIDE.md).
- [Deployment acceptance checklist](../docs/enterprise/DEPLOYMENT_ACCEPTANCE_CHECKLIST.md).
- CEO dashboard, employee onboarding, offboarding, troubleshooting and rollback procedures are included in the guide.

The package is for private staging review only. It is not signed, published, or approved for production employee distribution.

## Recommended employee deployment process

1. Close independent security/protocol and licensing/branding review gates.
2. Verify a fresh encrypted backup and an off-host restore owner.
3. Rehearse rollback on an isolated copy and record the image/schema compatibility result.
4. Run the same acceptance checklist against the release candidate and record the provider pages as evidence.
5. Configure managed policy centrally for the exact extension ID and private HTTPS origin.
6. Pilot with one employee, then a small supervised group; do not use a shared CEO login.
7. Enroll each employee's MFA and non-syncable approved device, then assign only the required records.
8. Monitor health, denied operations, certificate expiry, backup results and audit activity.
9. Keep provider-side offboarding separate from SPR suspension/revocation.
10. Expand only after the pilot, rollback path and review approvals are recorded.

## Final release decision

**Release to production employees: BLOCKED.** The core application is functionally ready for supervised private staging, but the following gates remain mandatory: independent security/protocol review, licensing/branding approval, off-host backup verification, controlled rollback rehearsal, Ubuntu service-container concurrency measurements and organization-vault recovery procedures.
