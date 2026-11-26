# Data and API contract

Status: local development implementation. The SQLite schema is created with `EnsureCreated`; a reviewed migration path is still needed before persistent or production use.

The loopback API derives the actor from an opaque bearer session. Implemented routes: `POST /api/v1/login`, `POST /api/v1/logout`, `GET /api/v1/me`, `PUT /api/v1/me/profile`, `POST /api/v1/first-password-change`, employee list/create/state/role/reset, credential metadata list/state/assignment, audit list and `/health`. Employee state and role mutations require an administrator. Employee credential lists contain only active, assigned metadata. No route creates a WebAuthn credential, returns key material, signs an assertion or deletes a provider passkey. The dashboard's credential controls operate only on records already present through a future reviewed integration.

Admin employee removal is a state transition, not physical deletion. Suspension and role changes revoke server sessions. Assignment changes are idempotent. The audit endpoint currently loads organization events before sorting and returns the latest 100; it needs database-side pagination before scale testing.

Stable IDs identify organizations, employees and credential metadata. The development schema enforces organization-scoped foreign keys, unique usernames per organization, nonduplicated assignments and restricted deletion of referenced rows. Device records and protected credential keys are not implemented. Assignment and lifecycle changes require transaction and concurrency review before production.

API01–API03: Production work still needs HTTPS, MFA, device approval, bounded pagination, secure deployment configuration and a separate reviewed authenticator boundary. No endpoint returns private keys or existing passwords.

Sensitive administrator mutations (employee state, role and password reset; credential state and assignment) require the administrator's current password in the JSON request body in addition to a valid session. Assignment changes use POST /api/v1/credentials/{id}/assignments/{memberId} with assigned and currentPassword; the earlier PUT/DELETE prototype routes were removed. A wrong password leaves state unchanged. This is local reauthentication, not production MFA.
Employees can read GET /api/v1/me/activity, which is filtered to events where their stable member ID is the actor or target. Organization-wide GET /api/v1/audit remains administrator-only.
POST /api/v1/employees/{id}/revoke-sessions requires an administrator session and current-password reauthentication. It revokes enterprise sessions for that member and records an audit event without changing member state. External provider sessions are unaffected.
GET /api/v1/credentials/{id}/access returns allowed only for a current active organization member with an active credential and an effective assignment (or administrator role). Denied and out-of-scope IDs both return 404. This is an authorization check, not an assertion or a signing endpoint.
GET /api/v1/vaults returns logical views over current assignments: active administrators see active members in their organization, while employees see only their own view. Counts include only active credential records. The dashboard lists assigned metadata in each view. These views do not create separate encrypted stores or change key custody.
