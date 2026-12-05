# Data and API contract

## Current v1 contract — 2026-11-28

The API derives identity from opaque bearer sessions, with password plus native Windows Hello (WebAuthn user verification) in HTTPS staging. No caller-supplied actor or organization ID grants access. There is no cookie/CORS authentication. Request bodies are bounded to 128 KiB; safe JSON errors use 400/401/403/404/409/429 responses. Endpoint source record declarations define the exact DTOs.

| Paths under `/api/v1` | Operations and authority |
| --- | --- |
| `/login`, `/first-password-change` | Password/onboarding. HTTPS staging returns a two-minute `webauthn_required` or `webauthn_enrollment` ticket; the browser completes it at `/login/windows-hello`. Loopback can explicitly select the legacy TOTP compatibility path. |
| `/login/windows-hello` | Completes the short-lived, exact-origin WebAuthn registration/assertion and creates a verified session. The server stores only public-key/device metadata. |
| `/mfa/enrollment`, `/mfa/complete` | Ticket-bound setup/completion; replay and five-attempt account lockout. Completion returns a session and first recovery-code set. |
| `/me`, `/me/profile`, `/logout` | Own identity and profile. Current password required for changes; changes end sessions. |
| `/me/sessions`, `/me/sessions/{id}` | GET up to 100 own active sessions; DELETE one owned session. No tokens/hashes returned. Session view includes bound device ID. |
| `/me/recovery-codes` | Legacy loopback-only TOTP recovery-code maintenance. HTTPS staging does not expose a TOTP login or recovery-code prompt. |
| `/employees`, employee state/role/reset-password/revoke-sessions | Administrator management with current-password protection for sensitive changes. Temporary-password expiry and last-admin protection. |
| `/employees/{id}/reset-mfa` | Administrator reauthentication; target must be suspended and not an administrator. Revokes factors/devices/sessions, preserves assets and suspension. |
| `/credentials` | GET scoped page, default/max100; `offset` 0–1,000,000, optional `search` <=320, `assigneeId` and administrator/employee-safe `publicOnly=true`. Employee cannot query another member's private vault. Stable RP/account/ID ordering. Metadata includes public-vault state, protected-key existence and deletion eligibility time. |
| `/credentials/summary` | GET counts from the caller's full visible scope, independent of page. |
| `/credentials/{id}/access`, state/visibility/assignments/transfer | Eligibility and admin lifecycle, public-vault visibility and assignment controls. Public visibility is an explicit administrator action and applies to active employees; atomic replacement compares `expectedMemberIds`; conflict409. No key export. |
| `/credentials/{id}/deletion` | POST `action` request/cancel/finalize, current password; alternative-access acknowledgement and final exact label. Seven-day retention, local key deletion only. |
| `/vaults` | Logical assignment counts; employees see own view plus the Company public vault, admins see active organization members plus the public-vault count. These are metadata/authorization views, not shared encrypted Bitwarden stores. |
| `/audit`, `/me/activity` | Organization admin or own actor/target events. Database-side ordering/paging: offset0–10,000, limit1–100/default100. Administrator `/audit` accepts exact `action`, `actorId`, `fromUtc` and `toUtc` filters. |
| `/audit/export` | Administrator-only UTF-8 CSV export of filtered audit rows. Export is bounded to 10,000 rows and returns 413 when the filter is too broad; it contains identifiers, action/result and timestamps only. |
| `/devices` | Own devices for employees, organization devices for administrators; availability indicates configured HTTPS origin. |
| `/devices/registration/options`, `/devices/registration/complete` | Password-protected enrollment, expiring session-bound challenge, required native WebAuthn UV, pending approval. |
| `/devices/{id}/state` | Admin plus password approval/revocation. Syncable authenticators cannot be approved; revoked devices cannot be reactivated. |
| `/devices/{id}/binding/options`, `/devices/binding/complete` | Own approved authenticator proof binds current MFA session; replay/expiry/wrong-member denial. |
| `/managed/status` | Authenticated feature status, explicit provider compatibility unverified. |
| `/managed/permissions`, `/managed/permissions/{id}`, `/managed/rules` | Admin policy lists/edits, password for edits; explicit register/use denials, exact RP/HTTPS origin pairs and company-ownership acknowledgement. |
| `/managed/candidates` | POST RP/origin, optional allowed descriptors and advisory exact `accountHint`; requires active device-bound session and effective permissions/assignments. Exact lookup precedes100-result bound; oversize fails rather than truncating uniqueness. |
| `/managed/candidates/page` | POST the same authorization inputs plus `offset` (0–10,000) and `limit` (1–100). Returns a bounded page, `hasMore`, and (only for an empty first page) an allow-listed redacted diagnostic code; the extension aggregates pages up to 1,000 candidates and fails closed above that cap. Exact account hints are strict selectors and are applied before paging. |
| `/managed/registration/options`, `/managed/assertion/options` | POST complete validated client data and constrained fields; prepares protected two-minute operation without signing. |
| `/managed/operations/{id}` | GET own bound details/approval challenge; DELETE cancels pending operation. |
| `/managed/operations/{id}/complete` | POST fresh company authenticator proof. Transactional authorization/one-use recheck, then public credential response. No raw-hash signing/private-key endpoint. |

Managed operations require explicit `SPRE_ENABLE_MANAGED_CREDENTIALS=true` in HTTPS staging; default disabled. Newly created managed credential records are `Pending` until an administrator independently confirms provider-side registration and activates them. See [ADR-014](../decisions/ADR-014-managed-authenticator-boundary.md) for the unresolved logical remote authenticator UP/UV review and provider limits. Locally generated keys do not prove provider registration completion.

`SPRE_AUDIT_RETENTION_DAYS` is an explicit server setting (30–3650 days; default disabled). An hourly bounded cleanup removes expired local events when enabled; it is not an external tamper-evident audit sink or a legal-retention decision.

Eight EF migrations replace EnsureCreated startup; legacy adoption is explicit and exact-schema checked. Protected key, Windows Hello login, pending operation, device and policy tables enforce relational boundaries. Audit timestamps use epoch milliseconds for SQLite ordering. Full recovery locks down access before reconciliation. See [installation/recovery](../../enterprise/deploy/README.md).

## Historical prototype contract (superseded)

Status: local development implementation. The SQLite schema is created with `EnsureCreated`; a reviewed migration path is still needed before persistent or production use.

The loopback API derives the actor from an opaque bearer session. Implemented routes: `POST /api/v1/login`, `POST /api/v1/logout`, `GET /api/v1/me`, `PUT /api/v1/me/profile`, `POST /api/v1/first-password-change`, employee list/create/state/role/reset, credential metadata list/state/assignment, audit list and `/health`. Employee state and role mutations require an administrator. Employee credential lists contain only active, assigned metadata. No route creates a WebAuthn credential, returns key material, signs an assertion or deletes a provider passkey. The dashboard's credential controls operate only on records already present through a future reviewed integration.

Admin employee removal is a state transition, not physical deletion. Suspension and role changes revoke server sessions. Assignment changes are idempotent. The audit endpoint currently loads organization events before sorting and returns the latest 100; it needs database-side pagination before scale testing.

Stable IDs identify organizations, employees and credential metadata. The development schema enforces organization-scoped foreign keys, unique usernames per organization, nonduplicated assignments and restricted deletion of referenced rows. Device records and protected credential keys are not implemented. Assignment and lifecycle changes require transaction and concurrency review before production.

API01–API03: Production work still needs HTTPS, Windows Hello device approval, bounded pagination, secure deployment configuration and a separate reviewed authenticator boundary. No endpoint returns private keys or existing passwords.

Sensitive administrator mutations (employee state, role and password reset; credential state and assignment) require the administrator's current password in the JSON request body in addition to a valid session. Assignment changes use POST /api/v1/credentials/{id}/assignments/{memberId} with assigned and currentPassword; the earlier PUT/DELETE prototype routes were removed. A wrong password leaves state unchanged. This is local reauthentication, not production MFA.
Employees can read GET /api/v1/me/activity, which is filtered to events where their stable member ID is the actor or target. Organization-wide GET /api/v1/audit remains administrator-only.
POST /api/v1/employees/{id}/revoke-sessions requires an administrator session and current-password reauthentication. It revokes enterprise sessions for that member and records an audit event without changing member state. External provider sessions are unaffected.
GET /api/v1/credentials/{id}/access returns allowed only for a current active organization member with an active credential and either public-vault visibility, an effective assignment, or administrator role. Denied and out-of-scope IDs both return 404. This is an authorization check, not an assertion or a signing endpoint.
GET /api/v1/vaults returns logical views over current assignments plus the Company public vault: active administrators see active members in their organization, while employees see only their own view and the public view. Counts include only active credential records. The dashboard lists metadata in each view. These views do not create separate encrypted stores or change key custody.
POST /api/v1/credentials/{id}/transfer moves one assignment from the named source member to an active destination member in the same organization. It requires an administrator session and current password. Missing source or already assigned destination returns a conflict; the database transaction preserves the previous assignment on failure. The action is audited. It changes managed metadata access only.

GET /api/v1/me/sessions lists at most 100 own active sessions with an opaque session ID, expiry and current-session indicator. It returns no tokens or token hashes. DELETE /api/v1/me/sessions/{id} ends only a session owned by the authenticated member and audits that change. Other members' and missing IDs return the same 404. Ending the current session signs out the dashboard.

PUT /api/v1/credentials/{id}/assignments replaces the complete assignment set atomically. It requires administrator reauthentication, `expectedMemberIds` from the displayed record, and desired `memberIds`. Lists must be unique and contain at most 1,000 members each. A changed expected set returns 409; invalid destinations return 400 without applying any changes. Existing inactive assignments may be retained or removed; new grants require active members who completed onboarding. The dashboard uses this endpoint to avoid partial saves.

PATCH /api/v1/credentials/{id}/visibility accepts `isPublic` and the administrator's current password. When enabled, the record is shown in the Company public vault and active employees pass the SPR metadata authorization check without individual assignment rows. It still does not copy a Bitwarden cipher, private key or provider session; the employee's local native Bitwarden vault must contain an eligible credential before authentication can succeed. Removing public visibility restores assignment-only employee access.
