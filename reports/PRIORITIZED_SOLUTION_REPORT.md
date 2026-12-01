# Smart Passkey Resolver Enterprise — Prioritized Solution Report

Date: 2026-12-01
Status: P0 complete; P1 blocked pending live baseline access and Ubuntu server availability

## 1. Executive summary

SPR Enterprise has a working private staging management system and a working original personal-vault resolver. The managed Microsoft and PSN provider workflows are not certified. Internal SPR registration and extension handoff complete, but Microsoft does not retain the managed passkey. A Microsoft HAR showed the registration endpoint returning a sign-in page inside an HTTP 200 response, followed by a redirect back to Security. This is not evidence that Microsoft accepted the credential.

The current directive requires native and standard Bitwarden baselines before further managed-authenticator changes. Those baselines have not been completed in an isolated controlled run, so no additional speculative authenticator changes were made in this pass.

## 2. Initial project state

- Root rollback point is preserved at commit cedc87a.
- Bitwarden client changes are preserved at commit 013bf33.
- The original automatic resolver remains intact.
- CEO/employee management, MFA, devices, permissions, assignments and audit logging remain implemented.
- Managed credentials remain experimental and must stay restricted to staging.
- The latest managed server image was previously rebuilt and reported healthy, but the current SSH health check timed out on 192.168.8.151:22; current remote health is therefore unverified.

## 3. Priority outcomes

### P0 — Preserve the working baseline

**Outcome: PASSED locally; staging health currently BLOCKED.**

Completed:

- Reviewed the current status and diagnostic reports.
- Confirmed rollback commits and clean source history for the latest implemented fixes.
- Preserved the personal-vault resolver and enterprise management modules.
- Confirmed no pending or quarantined credential records were deleted.
- Confirmed the existing backup/recovery documentation and tests remain present.
- No remote configuration or destructive operation was performed during this pass.

Blocker:

- SSH to the Ubuntu server timed out during the read-only health check. The server must be powered on and reachable before deployment or recovery verification can continue.

### P1 — Isolate the Microsoft account and session problem

**Outcome: BLOCKED pending controlled baseline tests.**

Existing evidence:

- Managed registration reached SPR completion.
- Handoff markers appeared in order: portal_reply_received, portal_result_validated, registration_result_prepared.
- Microsoft did not list a new passkey.
- The HAR contained POST /consumers/fido/create with HTTP 200 whose response body was a Microsoft sign-in page, followed by a 302 redirect back to Security.

Required baseline matrix not yet completed in one equivalent isolated profile:

1. Native Windows/Microsoft passkey registration.
2. Unmodified Bitwarden registration.
3. SPR personal-vault registration.
4. SPR managed registration.

Decision status remains unresolved until the first three baselines are recorded under equivalent account and browser conditions.

### P2 — Reuse the original Bitwarden implementation

**Outcome: NOT REQUIRED until P1 evidence is complete.**

The pinned Bitwarden path already owns browser integration, WebAuthn request validation, credential mapping and normal user verification. The managed path is intentionally isolated behind a small service seam. No broad rewrite is justified before the baseline matrix identifies a confirmed defect.

### P3 — WebAuthn compliance and security review

**Outcome: OPEN.**

The managed implementation preserves RP ID, origin, challenge, user-presence, user-verification, assignment and device-session checks. The recent compatibility correction removed the backup-eligibility flag from company-held software credentials because the implementation does not represent a platform-synced authenticator. Independent protocol/security review is still required.

### P4 — Correct confirmed defects

**Outcome: FIX IMPLEMENTED for one confirmed protocol claim; provider result remains unverified.**

Implemented correction:

- Registration now advertises UP + AT with optional UV.
- Assertions now advertise UP with optional UV.
- Synthetic expectation was updated to require non-backup-eligible registration.

This correction was deployed to staging previously, but provider acceptance has not been demonstrated. No further changes are justified without P1 evidence.

### P5 — Microsoft and PSN compatibility validation

**Outcome: BLOCKED / UNSUPPORTED for managed provider acceptance at present.**

- Microsoft: managed registration not retained; authentication compatibility is unverified.
- PSN: native/non-managed registration and sign-in succeeded; managed registration is not provider-confirmed.
- Exact account selection and authorization tests are covered synthetically, but provider compatibility is not certified.

### P6 — Credential lifecycle integrity

**Outcome: PARTIALLY IMPLEMENTED; follow-up required after compatibility diagnosis.**

- New managed records remain Pending until CEO provider verification.
- Pending records are excluded from managed sign-in.
- Quarantined records remain visible to administration.
- The staging audit previously showed 13 Pending and 3 Quarantined records.

Pending expiration, abandoned-registration cleanup and duplicate prevention require a separate focused review after P1. No cleanup was run because records were not reviewed for ownership or provider status.

### P7 — Alternative architectures

**Outcome: NOT REQUIRED yet.**

The current architecture should not be migrated until native and standard Bitwarden baselines establish whether managed provider compatibility is fundamentally unsupported.

### P8/P9 — Experience, performance and maintenance

**Outcome: DEFERRED.**

These priorities are intentionally frozen while the central managed registration problem remains unresolved.

## 4. Confirmed root causes and evidence

Confirmed:

- Internal SPR creation is not provider registration; Pending correctly separates those states.
- The extension handoff path completes in the observed Microsoft attempt.
- The earlier managed implementation falsely claimed backup eligibility; this was corrected.

Not confirmed:

- Whether Microsoft rejects the generated credential format, rejects the session/flow token, or applies an account/provider policy.
- Whether the Microsoft account can register a native passkey in the same browser profile at the time of testing.

## 5. Files modified for the current work

- enterprise/src/Spre.Application/ManagedCredentialService.cs
- enterprise/test/Spre.Managed.Checks/Program.cs
- bitwarden-clients/apps/browser/src/autofill/fido2/services/managed-fido2-authenticator.service.ts
- bitwarden-clients/apps/browser/src/autofill/fido2/services/managed-fido2-authenticator.service.spec.ts
- reports/MANAGED_AUTHENTICATOR_DIAGNOSTIC.md
- reports/SPR_PROGRESS_AND_CURRENT_PROBLEMS_2026-12-01.md

This report does not claim that any live provider accepted a managed credential.

## 6. Tests executed and actual results

- Managed browser Jest suite: 12/12 passed.
- Targeted ESLint: passed.
- Chrome MV3 build: completed successfully with 87 existing unused-entry warnings.
- Earlier synthetic managed, HTTP, authorization, backup and recovery suites: passed as recorded in MANAGED_AUTHENTICATOR_DIAGNOSTIC.md.
- Latest remote SSH health check: failed by connection timeout; remote state is currently unverified.

## 7. Provider status

| Provider | Native/non-managed evidence | Managed evidence | Status |
|---|---|---|---|
| Microsoft | Not recorded in the required equivalent baseline matrix | SPR handoff completed; provider did not retain passkey | Blocked |
| PSN | Registration and sign-in succeeded | Provider retention not confirmed | Blocked |

## 8. Remaining security limitations

- The managed authenticator is a logical remote software authenticator and requires independent security/protocol review.
- Server operators are trusted with protected organizational key custody.
- Local employee suspension or key deletion cannot revoke provider-side sessions or passkeys already registered externally.
- Production rollout, public exposure and employee rollout remain blocked.

## 9. Required next action

1. Restore the Ubuntu server and verify SSH reachability and spre-stage4 health.
2. Use an isolated Chrome profile and authorized disposable Microsoft account.
3. Record native registration and provider retention first.
4. Repeat with unmodified Bitwarden under equivalent conditions.
5. Repeat with SPR personal-vault mode.
6. Only after those results, run one managed registration attempt.
7. Record provider retention and subsequent authentication separately from SPR audit creation.
8. Keep all unconfirmed records Pending.
9. Do not enable production managed credentials until provider compatibility and independent review pass.

## 10. Production-readiness assessment

**Not production-ready.** The management service and staging controls are functional, but managed Microsoft/PSN provider compatibility and independent security/protocol review remain mandatory open gates.

