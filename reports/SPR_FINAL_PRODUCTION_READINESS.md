# SPR final production readiness

Date: 2026-12-08  
Decision: **BLOCKED — not ready for production enablement**

## Consolidated result

The isolated SCME implementation builds and its automated regression evidence is green. The
original Bitwarden authenticator, automatic resolver, vault encryption, user confirmation and
verification remain intact. Native copy is opt-in and remains disabled by default. No production
deployment, live database migration or production credential operation was performed.

## Verified automated evidence

- Repository-local .NET SDK 10.0.404; Release API build passed with 0 warnings and 0 errors.
- All 13 enterprise regression programs exited 0.
- Native transfer checks passed 15 assertions, including atomic one-time authorization, exact
  replay handling, destination assignment, CEO pending-request creation, reopening through the
  existing Transfer action, feature-flag-off behavior, interrupted-copy retry and failure-state tracking.
- EF model diff reported `operations=0`; isolated migration checks passed (6 assertions).
- Encrypted backup checks passed (9 assertions); recovery checks passed (9 assertions).
- Browser native-copy/authenticator tests passed 19/19; portal syntax and diff checks passed.
- Chrome extension build passed; 88 pre-existing upstream unused-entry warnings remain.
- Synthetic 1k/5k/10k inventories and 5/10/25/50/100-employee concurrency workloads passed with
  zero errors. Latest 100-employee run: p50 1.26 ms, p95 6.43 ms, p99 8.30 ms, peak RSS 199.48 MB.
- Extension artifacts were hashed after the successful build:
  - Chrome: `a2a6b75fc1fd354797678191d7786b072ff627bfef93ddec44279c9da8d8ab2b`
  - Linken Sphere: `153ae8577bb95844aa23705f1ad7b62a0a39184ed65b2f72937730b86fd1943d`

## Implementation status

- Native account binding and short-lived, hashed, single-use transfer authorization: implemented
  and automated-tested.
- Existing CEO Transfer action and automatic CEO Master Vault pending request: implemented and
  automated-tested.
- Full managed-passkey and Public Vault coordination: implemented as a control plane; real native
  encrypted copies still require legitimate unlocked source/destination Bitwarden accounts.
- Original Bitwarden authenticator and resolver: preserved; not replaced by server-side signing.
- Experimental central signing: disabled.

## Release blockers

1. Live provider acceptance is outstanding for Microsoft and PlayStation, including real CEO,
   destination and Public Vault authentication after a native copy.
2. Full-vault, Public Vault, isolation, suspension, revocation, restart, outage and retry flows
   still require owner-supervised disposable-account testing.
3. Independent security review is outstanding. The requested Strix executable is unavailable in
   this environment.
4. `npm audit --omit=dev` reports 4 high and 3 moderate advisories, with no automatic fix;
   reviewed disposition or a tested dependency update is required.
5. Bitwarden licensing, branding and employee-distribution review is not signed off.
6. Release-specific rollback rehearsal has not been performed; only synthetic backup/recovery
   checks have passed.
7. A stable Git checkpoint could not be created because local `.git/refs/heads` is read-only.

## Required owner approval checklist

- Approve source/destination account bindings and enable native copy only in isolated staging.
- Perform one real individual copy, then authenticate from a fresh Microsoft and PSN session.
- Repeat for CEO Master Vault, full inventory and Public Vault, including unauthorized and
  suspended employees and locked/disconnected clients.
- Verify source preservation, duplicate prevention, expiry, cancellation, browser restart,
  server-unavailable retry and lost-response reconciliation.
- Obtain independent security and licensing sign-off, create a writable release checkpoint, and
  rehearse rollback before any production migration or employee distribution.

## Deployment decision

Keep `SPRE_ENABLE_NATIVE_COPY=false` in the running deployment. Do not restart Ubuntu, apply the
migration, replace the employee extension or distribute the artifacts until all live, security,
licensing, rollback and owner-approval gates pass.
