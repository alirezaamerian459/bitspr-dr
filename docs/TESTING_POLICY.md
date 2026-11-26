# Testing and quality policy

Status: Proposed. No tests have been run in this planning workspace.

SPR handles account selection around authentication. Test evidence must distinguish a resolver decision, a Bitwarden assertion, and an outcome reported by the relying party. Use synthetic vaults, requests and identifiers by default. Use real PSN or Microsoft accounts only after owner authorization, with disposable accounts and approved test profiles. Never export raw requests, challenges, session data, credential IDs or account inventories.

## Test layers

| Layer | Scope | Evidence |
| --- | --- | --- |
| Unit | Normalization approved by policy, matching cardinality, candidate identity, decisions, expiry and invalidation | Deterministic fixtures and branch results |
| Integration | Context validator, index lifecycle, current eligibility, settings, adapter and upstream selection seam | Pinned revision, service boundaries and test results |
| Browser end-to-end | User-initiated flow, extension UI, content/page boundary, messaging, worker restart, tabs, frames and cancellation | Browser and extension versions with redacted outcomes |
| Security | Origin/RP/frame validation, unauthorized and revoked candidates, stale state, concurrent requests, lock changes and diagnostic redaction | Scenario evidence and review findings |
| Regression | Upstream passkey registration, assertion, manual selection, unlock and disabled/unsupported paths | Comparison with the unmodified baseline |
| Compatibility | PSN and consumer Outlook scenarios approved for the release | Authorized account type, clean profile, browser, version and observed result |
| Accessibility | Keyboard order, focus, announcements, labels, errors and settings | Tool and manual results for Chrome and Edge |
| Performance | Warm lookup and index construction/invalidation at synthetic sizes | Machine, runtime, sample count, data set, percentile and boundaries |
| Recovery | Error, cancellation, worker restart, sync, deletion and permission changes | State transition and safe outcome |

## Required cases

| ID | Scenario | Expected result |
| --- | --- | --- |
| SPR-T001 | One exact eligible account | Preselect one credential in the existing confirmation flow |
| SPR-T002 | Unrelated accounts | Keep them out of the exact match |
| SPR-T003 | Duplicate exact identifiers | Require explicit choice |
| SPR-T004 | No exact credential | Safe no-match and deliberate standard picker where valid |
| SPR-T005 | Invalid website or WebAuthn context | Reject under upstream enforcement |
| SPR-T006 | Locked vault | Require normal unlock, then revalidate |
| SPR-T007 | Unauthorized credential | Exclude from resolver and fallback |
| SPR-T008 | Revoked collection permission | Follow current enforced state and document sync/offline limits |
| SPR-T009 | Two login tabs or profiles | Keep context isolated |
| SPR-T010 | Account changes during a request | Invalidate the prior proposal |
| SPR-T011 | Cancellation | Clear and cancel with no retry |
| SPR-T012 | Resolver disabled | Preserve standard Bitwarden behavior |
| SPR-T013 | Resolver failure | Use only a validated upstream fallback or fail safely |
| SPR-T014 | Vault sync or permission update | Refresh or invalidate the index |
| SPR-T015 | Deleted item | Remove it from matching |
| SPR-T016 | Authorized PSN scenario | Reach the intended account in the approved clean-session scenario |
| SPR-T017 | Authorized Outlook scenario | Reach the intended account after compatibility verification. Pending |
| SPR-T018 | Sensitive input | Keep secrets and personal data out of diagnostics |
| SPR-T019 | Absent or restrictive allowCredentials | Preserve each upstream discoverable or restricted-candidate path |
| SPR-T020 | Origin, RP ID, frame, redirect or document mismatch | Reject or use only the valid upstream path |
| SPR-T021 | Metadata inconsistency | Require choice or safe failure |
| SPR-T022 | Worker restart or stale async rebuild | Discard stale state and avoid replacing a newer index |
| SPR-T023 | Change between selection and handoff | Revalidate and invalidate the proposal |
| SPR-T024 | Keyboard and assistive technology | Complete settings, selection, cancellation and errors accessibly |
| SPR-T025 | Match versus authentication result | Report the two outcomes separately |

## Service validation

For each service, use two separately authorized disposable accounts with distinct saved passkeys, a clean browser profile per intended account, sign-out and the relevant site-session reset. Record the displayed selection and final signed-in account. Label whether behavior represents an existing session, a narrowed list, multiple candidates, manual choice or resolver preselection. Record only redacted properties and keep hypotheses pending until verified. Test Windows Chrome and Edge. Keep consumer Outlook separate from Microsoft 365 or Entra work/school scope. Outlook stays unverified until evidence is recorded.

## Performance proposal

These are proposed warm in-memory lookup p95 targets, not measurements. Measure the same deterministic data set at 100 credentials in 25 ms or less, 1,000 in 50 ms or less, 5,000 in 100 ms or less and 10,000 in 150 ms or less. Record machine, OS, runtime, browser, sample count, warm-up, data shape and percentile. Exclude vault unlock, network sync, page work and confirmation. Measure initial indexing and invalidation separately. A missed target is a performance finding, not a reason to invent a pass.

## Quality gates

- 100% of mandatory test cases pass.
- Resolver domain branch coverage is at least 90%, while coverage remains separate from pass rate.
- Every critical security invariant has an explicit test.
- No unresolved critical vulnerability or high-risk security defect remains before production.
- No new formatting, lint or TypeScript errors are introduced.
- The extension build and upstream regression checks succeed for the pinned baseline and candidate.
- Independent security and license reviews, rollback evidence and release authorization are complete before publishing.

If a check cannot run, record the command, environment, reason, expected evidence and status as pending or blocked. Do not mark a phase complete.
