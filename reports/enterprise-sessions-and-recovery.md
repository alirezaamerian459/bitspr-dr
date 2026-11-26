# Enterprise sessions, assignment consistency and recovery

Scope: authorized continuation of the local application. The pinned resolver checkout is unchanged. Central signing, MFA, remote deployment and production readiness remain incomplete.

Implemented:

- Own-session listing and targeted revocation, with current-session identification and no token/hash disclosure. The account dashboard can refresh and end sessions. Server ownership checks prevent another employee's session from being revoked; the change is audited in the same transaction.
- Atomic replacement of a credential's complete assignment set, with an expected-set comparison and validation of every new destination before applying changes. The dashboard now submits one mutation, rather than a sequence that could partially succeed. Inactive existing assignees remain visible so an administrator can remove them.
- Recovery clears all enterprise sessions. The recovery check now uses the real enterprise schema and confirms that a recorded suspension remains in force. Older permissions and identity data still require reconciliation before access is reopened.
- First-password failures preserve the onboarding screen. A pending action disables controls and prevents duplicate mutations. Modal keyboard handling now includes selects and textareas.
- Added three jsdom dashboard regression tests and a sequential local verification script.

Verification: API and backup tool builds passed with zero warnings/errors. Application checks passed 51 reported assertions; recovery checks passed nine assertions; dashboard tests passed three cases; HTTP smoke passed session and vault isolation, onboarding, administrator denial/reauthentication and suspension. Existing domain, persistence, synthetic WebAuthn and targeted resolver verification is included in `enterprise/test/verify.ps1`. No live account, full browser, independent security or remote deployment verification was performed for this change.

Remaining acceptance: production MFA and device identity; migration tooling; complete audit/pagination and dashboard browser QA; central registration/custody/extension integration and provider compatibility; reviewed recovery reconciliation; verified Linux deployment and independent security/license review. No production-ready claim is made.
