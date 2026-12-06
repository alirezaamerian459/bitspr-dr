# SPR Enterprise — Complete Native Vault Automation Acceptance

**Date:** 2026-12-06  
**Local Git checkpoint:** `ca16c96` (`feat(enterprise): complete safe native vault automation boundary`)  
**Scope:** isolated repository implementation and synthetic verification only  
**Deployment:** no Ubuntu, production database, or employee extension was changed  
**Release status:** **BLOCKED — owner approval and live acceptance gates remain open**

## 1. Executive summary

The complete prompt was attempted against the existing SPR implementation. The safe automation boundary is now implemented: the CEO can initiate an authorized native-copy request from the existing **Transfer** control, and SPR validates eligibility, preserves the source assignment, prevents duplicate pending/verified copies, tracks each item, reconciles an opaque native Bitwarden observation, records audit events, and supports cancellation and incremental Public Vault retries.

The native Bitwarden authenticator remains the credential engine. SPR does not receive vault exports, export passwords, vault keys, private keys, provider tokens, or raw WebAuthn responses. Bitwarden's local encrypted export/import confirmation therefore remains a required user-authorized step. Fully unattended server-side transfer is not supported safely by the pinned client and is intentionally not implemented.

The owner previously reported a successful one-device PSN copy proof after manual password-protected export/import. That is useful live evidence, but it is not an independently observed provider test and does not close the remaining CEO, full-vault, Public Vault, isolation, recovery, security, licensing, or rollback gates.

## 2. Final architecture

| Component | Responsibility | Actual boundary |
|---|---|---|
| CEO Master Vault | Receives authorized native copies through the same transfer coordinator | A usable credential exists only after the CEO completes native import and the destination binding is observed; metadata alone is not sufficient |
| Employee vault | Independent Bitwarden account and native encrypted storage | Employees see only assigned, public-and-verified, or personally held records allowed by SPR |
| Company Public Vault | Marks company records for distribution to active eligible employees | Each destination requires its own native copy and observation; public metadata does not distribute a credential |
| SPR transfer coordinator | Authorization, request preparation, per-item status, duplicate prevention, reconciliation, audit and cancellation | Never decrypts or transports native vault material |
| Bitwarden native client | Vault unlocking, encrypted export/import, storage, user confirmation, WebAuthn signing and provider interaction | Preserved and not replaced |

## 3. Implemented source changes

### Transfer coordination

- Existing CEO **Transfer** button now prepares an `IndividualCopy` request instead of moving the source assignment.
- `SelectedCopy`, `FullVaultCopy` and `PublicVaultCopy` use the same service and database state model.
- The source credential and assignment remain intact.
- Active administrators, including the CEO, can be an authorized destination.
- Pending/verified duplicate pairs are rejected for individual, selected and full-vault requests.
- Public Vault requests skip already pending/verified credential/destination pairs and create only missing destinations on retry.
- Native observation is the only event that changes a pending item to `Verified` and grants the destination assignment where required.
- Cancellation marks pending items skipped and never deletes a provider credential.
- Transfer and item records expose status, counts, timestamps, destination names and redacted error codes.

### Preserved functionality

- Original Bitwarden authenticator, vault cryptography and WebAuthn confirmation.
- Automatic exact-account resolver and its safe fallback behavior.
- RP ID, origin, challenge, user-presence, user-verification, device, session and permission checks.
- CEO/employee identities, assignments, suspension, audit, backup/recovery, SQLite, Docker, Ubuntu and the existing dashboard style.
- Experimental central signing remains disabled by default.
- No new server, subscription service, raw-key path or production deployment was added.

## 4. Supported native automation

The pinned Bitwarden source confirms local encrypted JSON export/import, including passkey data, and CLI equivalents. The CLI requires an active unlocked account and local handling of the export/import password. SPR cannot safely supply those secrets or hold an employee's unlocked vault session.

### Automatically coordinated by SPR

1. CEO authorization and current-password reauthentication.
2. Source/destination organization and state checks.
3. Company credential eligibility and Public Vault eligibility.
4. Transfer request creation and per-item tracking.
5. Duplicate prevention and incremental Public Vault retries.
6. Cancellation, retry state and audit events.
7. Reconciliation of opaque organization/collection/cipher observations.
8. Assignment grant only after the native observation boundary.

### Must remain explicit native operations

1. Unlocking the source Bitwarden vault.
2. Selecting the authorized credential scope.
3. Choosing and entering the encrypted-export password.
4. Moving the encrypted export through an approved private channel when profiles differ.
5. Unlocking the destination vault and importing/confirming the result.
6. Completing provider user-verification and provider account prompts.

No server-side script was added to bypass those controls. One-click initiation and fully unattended execution are not equivalent; this implementation provides the maximum safe coordination supported without taking custody of vault secrets.

## 5. Acceptance matrix

| Requirement | Status | Evidence / limitation |
|---|---|---|
| CEO Transfer button initiates native copy workflow | **PASSED — AUTOMATED** | Existing dashboard control calls `POST /api/v1/transfers` with an individual scope |
| Individual passkey copy coordination | **PASSED — AUTOMATED** | Service, authorization, source retention and duplicate checks pass; live destination proof remains owner-supervised |
| Actual individual destination credential | **IMPLEMENTED — LIVE TEST REQUIRED** | Owner reported PSN destination authentication after manual encrypted export/import; not independently observed here |
| Selected passkey copy | **IMPLEMENTED — LIVE TEST REQUIRED** | Same transfer engine; no live multi-item provider proof recorded |
| Full employee-vault copy | **IMPLEMENTED — LIVE TEST REQUIRED** | Scope/query and per-item state exist; live full-vault import and authentication are open |
| CEO Master Vault availability | **IMPLEMENTED — LIVE TEST REQUIRED** | CEO is an eligible destination; actual native import and CEO authentication are open |
| CEO authentication with employee-created credential | **IMPLEMENTED — LIVE TEST REQUIRED** | Requires live provider confirmation after a CEO native copy |
| Public Vault distribution | **IMPLEMENTED — LIVE TEST REQUIRED** | Per-employee native copies and incremental retry are coordinated; actual multi-destination use is open |
| Public Vault newly eligible employee | **PASSED — AUTOMATED** | Application suite verifies retry targets only missing destination pairs |
| Destination blocked before native observation | **PASSED — AUTOMATED** | Managed and application checks deny pending items |
| Destination authorization after observation | **PASSED — AUTOMATED** | Synthetic observation verifies item and assignment boundary |
| Source credential preserved | **PASSED — AUTOMATED** | Copy preparation never removes source assignment |
| Unauthorized employee isolation | **PASSED — AUTOMATED; LIVE TEST REQUIRED** | Organization/permission checks pass; live Public Vault isolation remains open |
| Duplicate prevention and safe retry | **PASSED — AUTOMATED** | Individual duplicates reject; Public Vault retries are incremental |
| Cancellation and interrupted-operation state | **PASSED — AUTOMATED; LIVE TEST REQUIRED** | Cancellation and pending-item cleanup pass; live interruption/restart is open |
| Original native authenticator unchanged | **PASSED — AUTOMATED** | No Bitwarden cryptographic/authenticator replacement |
| Automatic resolver preserved | **PASSED — AUTOMATED** | Existing resolver and extension build checks remain passing |
| No additional server or subscription | **PASSED — AUTOMATED** | Architecture remains existing Ubuntu/Docker/SQLite deployment |
| Security review | **BLOCKED** | Independent review is still required |
| Licensing/distribution review | **BLOCKED** | GPL/Bitwarden License boundary, trademarks and employee redistribution require owner review |
| Rollback readiness | **BLOCKED** | Existing rollback artifacts exist, but a new release-candidate rehearsal was not performed in this turn |
| Production deployment | **BLOCKED** | Explicit deployment approval and all live gates are outstanding |

## 6. Verification executed

Executed with the repository-pinned `.local/dotnet10` SDK:

| Check | Result |
|---|---|
| `Spre.Application.Checks` | **PASSED — 76 assertions** |
| `Spre.Managed.Checks` | **PASSED — 35 assertions**; synthetic relying party only |
| `Spre.Migrations.Checks` | **PASSED — 6 assertions** |
| SPR API build | **PASSED — 0 warnings/errors** |
| Dashboard JavaScript syntax | **PASSED** |
| Source retention | **PASSED** |
| Individual duplicate rejection | **PASSED** |
| CEO administrator destination | **PASSED** |
| Public Vault incremental retry | **PASSED** |

The broader local regression/performance run also passed: Domain 12, Persistence 4, Migrations 6, Application 76, MFA 31, Device 26, Managed 35, Lifecycle 14, Backup 9 and Recovery 9 assertions. The performance harness completed 1,000/5,000/10,000 synthetic-record authorization and page checks plus 5/10/25/50/100 concurrent employee scenarios with zero errors. Measured concurrent p99 latency was 25.13 ms (5 employees), 6.26 ms (10), 4.50 ms (25), 5.23 ms (50) and 6.76 ms (100) on this development machine; these are not production capacity guarantees.

Earlier project suites remain recorded in the existing phase reports. They are regression evidence, not a substitute for live provider acceptance.

## 7. Live provider evidence and gaps

The available live evidence is owner-reported: a passkey was exported with Bitwarden's supported password-protected export, imported into a second employee vault, and used successfully at PSN. The following were not independently observed in this implementation turn:

- CEO authentication using an employee-created copy.
- Microsoft destination registration/authentication after copy.
- Selected multi-item transfer.
- Full employee-vault copy with duplicate and partial-success handling.
- Public Vault distribution to more than one destination.
- Unauthorized employee denial after distribution.
- Suspension, assignment removal/restoration and device revocation after a verified copy.
- Source re-authentication and repeated authentication using both copies.
- Provider signature-counter behavior.

SPR assignment or session revocation cannot delete a copied native private key, erase an offline cache, revoke a provider registration, or terminate a provider session. Those are provider/native-vault operations and must be described separately during acceptance.

## 8. Security findings

- No passkey private key, vault key, master password, export password, decrypted JSON, provider token or raw WebAuthn response is accepted by the transfer API.
- The native binding observation is intentionally opaque. It proves that the destination client observed the encrypted organization cipher; it is not proof that a provider accepted a credential.
- Account matching remains strict and uses hints only for selection; ambiguous or unmatched cases fail safely.
- Public access requires active employee status, authorization and a verified destination native binding.
- Existing cached native copies and provider sessions are outside SPR's revocation boundary.
- Central signing remains disabled. The managed central-authenticator code remains experimental and is not part of this transfer release.

## 9. Licensing and cost findings

The pinned Bitwarden Clients `LICENSE.txt` states that the default source is GPL v3.0, while `/bitwarden_license` contains Bitwarden Licensed code. The browser and CLI packages declare `SEE LICENSE IN LICENSE.txt`. Any redistributed extension, CLI-derived component, branding, trademarks, notices and employee distribution must undergo an owner/legal review before release. No commercial Bitwarden code was intentionally introduced by this change, but this report does not constitute legal clearance.

No subscription or additional self-hosted server was introduced. Existing Ubuntu, Docker, SQLite and .NET resources remain the required infrastructure.

## 10. Deployment and rollback procedure

No deployment was performed. Before deployment approval:

1. Freeze and tag the local release candidate and preserve the existing extension build.
2. Back up the isolated/staging database and protected configuration using the existing backup procedure.
3. Build the API and packaged extension from the same checkpoint.
4. Apply the existing migration only to an isolated copy first.
5. Run the complete regression and live acceptance matrix.
6. Obtain independent security, licensing and owner approval.
7. Deploy matching server and extension versions during a planned maintenance window.
8. Run login, dashboard, native resolver and transfer smoke tests.
9. If a serious regression appears, stop the service, restore the approved database/image/configuration backup and reinstall the previous extension package; then verify the old smoke tests.

The current worktree was not deployed, pushed, or applied to the Ubuntu production/staging database.

## 11. Direct answers to the master prompt

- **Can the CEO initiate an actual credential transfer using the existing Transfer button?** Yes. The button initiates the authorized native-copy coordination request. The native export/import confirmation is still explicit.
- **Which parts execute automatically?** Eligibility, authorization, scope, duplicate prevention, transfer records, incremental Public Vault targeting, audit, cancellation and post-observation assignment/status reconciliation.
- **Which parts require native authorization?** Vault unlock, export/import confirmation, export-password handling and provider user verification.
- **Can the CEO use employee-created company credentials?** The destination path is implemented and the CEO is an eligible destination; a live CEO authentication proof is still required before claiming acceptance.
- **Can employees use distributed Public Vault credentials?** Only after their native copy is imported and observed. The implementation does not treat Public Vault metadata as a credential.
- **Can this operate without another Bitwarden Server?** Yes, as an assisted native-copy workflow around the existing SPR server and Bitwarden clients; unattended server-side export/import is intentionally unsupported.
- **Has existing SPR functionality been preserved?** The automated regression checks and extension build remain passing; no production deployment was made. Live compatibility and independent review remain required.
- **Is it ready for owner-approved deployment?** No. The coordination release candidate is ready for isolated review, but live acceptance, security, licensing, rollback and deployment approvals are still open.

## 12. Recommended next action

Use two disposable company-controlled Bitwarden accounts and a controlled relying party to execute one consolidated supervised acceptance session: individual copy, CEO copy, selected copy, full-vault copy, Public Vault distribution, isolation and suspension/recovery. Record only redacted outcomes. After those results, complete independent security/licensing review and a rollback rehearsal. Do not deploy or distribute to employees until every required gate is explicitly approved.
