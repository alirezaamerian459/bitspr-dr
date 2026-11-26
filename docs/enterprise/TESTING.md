# Enterprise verification plan

Status: partial verification. The v3 master specification defines T01–T29. Local checks cover 12 domain assertions, four relational constraints, 44 application assertions, six backup assertions and a loopback HTTP smoke flow. Browser inspection covered the sign-in and first-password screens. The full dashboard was not visually tested through an authenticated browser session, and provider and production tests remain open.

Test identity creation, unique usernames, first login and password reset (T01–T05); cross-user and cross-organization access (T06); supported registration and no secret exposure (T07–T09); SPR/provider regression (T10–T11); assignment, suspension, device and global revocation (T12–T15); transfer, removal and destructive-action controls (T16–T18); outage/redaction/recovery (T19–T22); measured performance, external session limits, independent review and portable hosting (T23–T29).

Each future phase records exact commands, environment, pass/fail/skipped counts and evidence. A source file or synthetic check alone does not complete a provider, security or deployment gate.

Run `pwsh -NoProfile -File enterprise/test/verify.ps1` for the sequential local verification chain. Dependencies must already be restored and the pinned client's npm test dependencies installed. It builds the API and backup tool, then runs domain, persistence, application, backup, dashboard, HTTP, synthetic assertion and targeted resolver checks. Dashboard tests reuse the pinned client's installed jsdom; no new production dependency is introduced. `-SkipResolver` explicitly records the resolver omission. This runner does not test real provider accounts, remote hosting, production security or a central authenticator.
