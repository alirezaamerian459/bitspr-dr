# Enterprise management implementation report — 2026-11-26

Scope: authorized local enterprise management prototype, preserving the Bitwarden Clients resolver checkout. Visual direction uses the Bitwarden vault's compact navigation, blue actions and clear lists, informed by a ui-ux-pro-max design-system search. The product is labeled SPR Enterprise.

Implemented: organization-scoped employee listing, suspension, reactivation, removal, role change and password reset; self-service username and password change; server session revocation; credential metadata listing, state and assignments; latest-100 audit view; loopback dashboard with sign-in and first-password screens. These controls do not create or use WebAuthn credentials. Inactive members cannot resolve sessions. Employee requests cannot invoke administrator operations. Last active administrator cannot be suspended, removed or demoted.

Verification:

- `dotnet build enterprise/src/Spre.Api/Spre.Api.csproj --no-restore` — passed, zero warnings/errors.
- `dotnet run --project enterprise/test/Spre.Domain.Checks/Spre.Domain.Checks.csproj --no-restore` — passed, 12 assertions.
- `dotnet run --project enterprise/test/Spre.Persistence.Checks/Spre.Persistence.Checks.csproj --no-restore` — passed, four constraints.
- `dotnet run --project enterprise/test/Spre.Application.Checks/Spre.Application.Checks.csproj --no-restore` — passed, 28 assertions, including cross-organization denial.
- `pwsh -NoProfile -File enterprise/test/smoke-api.ps1` — passed dashboard serving, CEO identity, onboarding, employee admin denial, suspension.
- `node --check enterprise/src/Spre.Api/wwwroot/app.js` — passed.
- In-app browser inspection — local sign-in and first-password screens rendered and had labeled controls. `agent-browser` auto-launch failed before inspection; the in-app browser was used for those two screens. Authenticated dashboard and responsive visual QA were not performed.

Findings fixed during verification: SQLite cannot translate audit `DateTimeOffset` ordering; local sorting now works but requires database-side pagination for scale. The web root was missing in executable output; the project copies static assets and sets the web root at builder creation. `Results.Forbid()` caused an HTTP 500 without an authentication scheme; explicit 403 responses now preserve the API contract. The Windows Event Log provider could not write in the local sandbox; the prototype uses console logging.

Remaining: the central credential service and browser extension adapter require provider/WebAuthn feasibility and an independent security review. MFA, remote TLS, protected key custody, database migrations, secure backup/restore, production authorization, licensing and real-account testing remain open. The local API must stay loopback-only; it is not ready for employee use or production.

Follow-up source inspection found the pinned Bitwarden authenticator creates the key pair in the client, stores the private key in a vault cipher and reads it again for assertions. This confirms a server-held-key model needs a distinct reviewed authenticator design. The owner offered disposable PlayStation and Microsoft test accounts, but the available Chrome window was the personal profile; live testing was deferred until a separate profile is visibly available. Automatic approval review rejected inspecting the personal window because it could expose private tabs and account metadata. No account credentials were requested or entered.

Follow-up implementation: sensitive administrator mutations now require a current-password check in addition to the session. Dashboard confirmation dialogs and the assignment editor collect the password for that action only. The .NET build passed with zero warnings/errors, JavaScript syntax passed, application checks passed 28 assertions, and the HTTP smoke passed a wrong-password denial followed by a valid suspension. This does not replace MFA.
Employee activity follow-up: the API now exposes member-scoped audit events and the dashboard shows Activity to employees. The local build passed with zero warnings/errors, JavaScript syntax passed, application checks passed 30 assertions including unrelated-event denial, and the HTTP smoke passed.
Credential access follow-up: the server now evaluates effective use eligibility from current member state, organization, credential state and assignment. Four negative/positive application checks were added; the .NET build passed with zero warnings/errors, 34 application assertions passed, and the HTTP smoke passed. This endpoint cannot create or sign passkeys.
Session revocation follow-up: administrators can end an employee's enterprise sessions without suspension after current-password reauthentication. The dashboard exposes this action. The .NET build passed with zero warnings/errors, JavaScript syntax passed, application checks passed 36 assertions, and the HTTP smoke passed.
