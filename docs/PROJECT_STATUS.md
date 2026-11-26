# Project status

## Enterprise track, 2026-11-26

Latest continuation: own-session controls, atomic assignment-set replacement, restore-time session invalidation, onboarding error retention and duplicate-action prevention are implemented. See the [sessions and recovery report](../reports/enterprise-sessions-and-recovery.md) and `enterprise/test/verify.ps1`. The local application suite reports 51 assertions, backup suite nine assertions, and dashboard suite three tests. Central passkey custody, MFA, provider verification and remote deployment remain incomplete.

Central credential research follow-up: an isolated synthetic WebAuthn assertion program passes eight checks for ES256 signing and RP/origin/challenge/tamper rejection. It is intentionally disconnected from the API and extension. Trusted user presence/verification, registration, device identity, protected key custody, provider compatibility and independent review remain unresolved; no real central passkey can be registered or used.

Latest implementation follow-up: malformed login identifiers now deny cleanly; an encrypted SQLite snapshot/restore development tool and six synthetic checks were added. The application suite now passes 44 assertions. Backup tooling has a temporary plaintext-file limitation and is not a production recovery program. Central credential custody, extension integration, MFA, provider tests and security review remain open.

An [independent security review package](../reports/enterprise-security-review-package-2026-11-26.md) now identifies assets, trust-boundary questions, current evidence and required reviewer outputs. The local Strix executable and Docker daemon are unavailable, so no automated independent scan was performed.

Simplified completion-prompt review: existing domain (12), persistence (4) and application (43) checks and the API build passed. The [credential feasibility reassessment](enterprise/WEBAUTHN_FEASIBILITY.md) compares current client-held passkeys, Bitwarden organization sharing, custom central custody and provider delegation. No option has yet been proven to meet both server-only custody and immediate revocation. An HTTP smoke check now confirms an employee sees only their own logical vault. Fundamental authenticator changes remain gated by owner approval and controlled provider/security evidence.

Latest local follow-up: logical assignment-based vault views and an atomic single-credential assignment transfer are available through the loopback API and dashboard. Administrators see active organization members; employees see only their own view. The .NET build, 43 application assertions, JavaScript syntax check and HTTP smoke passed. These are metadata controls; centralized credential custody and signing remain unimplemented.

The owner supplied v3 requirements for Smart Passkey Resolver Enterprise and directly authorized implementation after the document's planning-only instruction. [Enterprise index](enterprise/README.md) records the separate scope. The [domain, persistence, application, loopback API and dashboard](../enterprise/README.md) now implement local employee onboarding, state and role changes, profile and password changes, session revocation, credential metadata assignments and audit. Local .NET 8 builds succeeded; 12 domain assertions, four SQLite constraint checks and 36 application assertions passed. Employees can now view their own filtered activity, the server checks active credential assignment before reporting use eligibility, administrators can revoke enterprise sessions without suspension, and sensitive administrator mutations require current-password reauthentication; the local HTTP smoke test confirms wrong-password denial. A disposable loopback HTTP smoke test passed dashboard serving, CEO login, employee onboarding, admin denial and suspension. Browser inspection verified sign-in and first-password screens; full authenticated dashboard visual QA remains open. [Source inspection](enterprise/WEBAUTHN_FEASIBILITY.md) confirms the pinned authenticator keeps signing keys in client vault ciphers. The owner offered disposable PSN and Microsoft accounts, but a distinct test Chrome profile was not yet visible; real-account testing remains pending. P00/P01 and later enterprise phases remain open: licensing, remote TLS transport, MFA, migration tooling, central WebAuthn feasibility, provider compatibility, independent security review and deployment are unverified. No credential custody, provider integration or deployment exists. The existing SPR extension at Bitwarden Clients commit `db029043d21a970b150468e8fc6641a56d591239` is preserved.

As of 2026-11-24. Version 0.2.0 implementation prototype.

## Current state

| Item | Status | Evidence |
| --- | --- | --- |
| Workspace inspection | Verified | The workspace contains the SPR planning package and an official Bitwarden Clients checkout under `bitwarden-clients/`. |
| Project specification and policies | Proposed drafts created | docs files in this workspace |
| Architecture | Implemented prototype, review still required | docs/ARCHITECTURE.md |
| Upstream source analysis | Partial, read-only source map verified | reports/phase-02-upstream-analysis.md |
| Upstream acquisition | User-authorized official checkout | `bitwarden-clients/`, `main` at `a8ae40457f227094fe1fd7484edc478a2a3c6f52` |
| Build validation | Modified browser build completed | `npm run build:chrome --workspace @bitwarden/browser` |
| Domain implementation | Authorized prototype present | src/domain/resolver.ts contains the dependency-free matching core and test/resolver.test.ts covers synthetic behavior. |
| Bitwarden/browser implementation | Implemented prototype | Resolver seam, account-hint propagation, safe preselection and confirmation UI are wired in `bitwarden-clients/`. |
| PSN behavior | User-reported historical evidence | Software passkey worked, and a clean-session attempt displayed two passkeys requiring manual choice. Existing-session reuse and request details remain unverified. |
| Outlook behavior | Capture prototype, live verification pending | A top-level `login.microsoft.com` or `login.microsoftonline.com` identifier can now survive a same-tab Microsoft sign-in transition for an exact credential username match. Alias mapping and live account verification remain pending. Consumer Outlook and Microsoft 365/Entra variants remain separate scopes. |
| Employee isolation and revocation | Pending and outside initial resolver | Requires future company-operations design and platform verification. |
| Tests | Passing | Root prototype: 14 tests. Upstream targeted FIDO2 suites: resolver, authenticator, client, background and content-script suites; 61 browser/background/content assertions passed. |

## Active phase

Phase 02/03/04/05/06 prototype integration. The implementation is intentionally limited to exact, advisory preselection inside the existing Bitwarden WebAuthn flow; no key custody, server protocol or unattended signing behavior was added.

## Approval gate

The owner should review the implementation diff and the exact-match safety behavior before treating this as release-ready. Real PSN/Outlook account testing, packaging, signing, publication and deployment remain separate authorization gates.

## Open decisions and risks

| Risk or decision | Severity | Owner and evidence needed |
| --- | --- | --- |
| Upstream architecture drift | High | Pinned revision and Phase 09 sync procedure |
| Safe candidate-selection seam may not exist | Resolved for pinned revision | Existing `Fido2AuthenticatorService` candidate list is used; see upstream report |
| Site may omit a usable email hint | High | Phases 03 and 07 |
| Exact identifier-to-credential binding | Verified for pinned revision; live-site coverage pending | Credential-bound `userName` is compared only within upstream-eligible RP-scoped candidates |
| PSN request behavior and existing-session reuse are unverified | High | Phase 07 authorized clean-session tests |
| Outlook flow and account type are unspecified | High | Owner decision and Phase 07 tests |
| License or distribution boundary | High | Modified paths are under the default GPL-3.0 tree; redistribution/branding review remains required |
| Managed versus personal workstations and employee revocation | High | Future company-operations project |
| Existing website sessions after revocation | High | Separate session-management design |
| Incorrect credential selection | Critical | Exact matching, isolation, security and regression gates |

## Next authorized step

Review the pinned upstream diff and run authorized live-account compatibility tests. Keep the resolver fail-safe: a missing, approximate or ambiguous account match must continue to the normal Bitwarden picker.
