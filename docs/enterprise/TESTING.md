# Enterprise verification plan

Current (2026-11-27): [current report](../../reports/enterprise-completion-run-2026-11-27.md) records the executed suite counts and limitations. `enterprise/test/verify.ps1` now runs MFA, device, managed credential, lifecycle, migration and full recovery suites as well as the previous checks. `Spre.Http.Checks --container` runs the HTTPS flow against the real Linux image with disposable secrets and a synthetic authenticator/RP. The UI fixture server supports isolated visual review; it connects to no real accounts or production database. Six jsdom tests cover MFA secret clearing, cancellation, session and error behavior.

Live providers, physical authenticator behavior, independent security/protocol review, large-scale concurrency/capacity and chosen-host upgrade/rollback are unverified. Do not promote synthetic signature verification to provider success. Two upstream Jest todo cases remain open. Historical results below remain accurate only for their earlier commits.

## Historical verification notes

Status: partial verification. The v3 master specification defines T01–T29. Local checks cover 12 domain assertions, four relational constraints, 44 application assertions, six backup assertions and a loopback HTTP smoke flow. Browser inspection covered the sign-in and first-password screens. The full dashboard was not visually tested through an authenticated browser session, and provider and production tests remain open.

Test identity creation, unique usernames, first login and password reset (T01–T05); cross-user and cross-organization access (T06); supported registration and no secret exposure (T07–T09); SPR/provider regression (T10–T11); assignment, suspension, device and global revocation (T12–T15); transfer, removal and destructive-action controls (T16–T18); outage/redaction/recovery (T19–T22); measured performance, external session limits, independent review and portable hosting (T23–T29).

Each future phase records exact commands, environment, pass/fail/skipped counts and evidence. A source file or synthetic check alone does not complete a provider, security or deployment gate.

Run `pwsh -NoProfile -File enterprise/test/verify.ps1` for the sequential local verification chain. Dependencies must already be restored and the pinned client's npm test dependencies installed. It builds the API and backup tool, then runs domain, persistence, application, backup, dashboard, HTTP, synthetic assertion and targeted resolver checks. Dashboard tests reuse the pinned client's installed jsdom; no new production dependency is introduced. `-SkipResolver` explicitly records the resolver omission. This runner does not test real provider accounts, remote hosting, production security or a central authenticator.
