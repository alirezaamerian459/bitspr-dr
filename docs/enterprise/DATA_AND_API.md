# Data and API contract draft

Status: proposed; no database or API has been implemented.

Stable IDs identify organizations, employees, credentials and devices. A future relational schema must enforce organization-scoped foreign keys, unique active usernames per organization, nonduplicated active assignments and no cascade deletion of credentials when a member leaves. Credential keys belong outside ordinary metadata tables. Assignment and lifecycle changes require transactions, idempotency and audit.

API01–API03: Plan versioned HTTPS endpoints for session/profile, employee lifecycle, permissions, credential metadata/assignments, device approval, audit and health. Every endpoint derives its actor from a validated server session, checks organization and resource scope, validates input and pagination, and returns safe errors. Protected authenticator operations are a separate reviewed boundary. No endpoint returns private keys or existing passwords. Concrete schemas wait for backend and feasibility decisions.
