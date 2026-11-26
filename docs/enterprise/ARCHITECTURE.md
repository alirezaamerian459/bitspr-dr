# Proposed enterprise architecture

Status: local management service and dashboard implemented; central authenticator feasibility and production architecture review pending.

The existing Bitwarden Clients fork at commit `db029043d21a970b150468e8fc6641a56d591239` supplies the current SPR browser client. A separate loopback management service, SQLite development database and dashboard now exist. The protected credential boundary remains proposed. No Bitwarden server checkout or supported central authenticator seam has been verified.

```mermaid
flowchart LR
  E[Employee browser extension] --> API[Management API]
  C[CEO dashboard] --> API
  API --> ID[Identity and sessions]
  API --> AUTH[Server authorization and assignments]
  API --> META[Credential metadata]
  API --> AUDIT[Audit]
  AUTH --> KEY[Protected credential boundary, feasibility pending]
  META --> DB[(Relational database)]
  KEY --> RP[External relying party, only through supported WebAuthn integration]
```

Separate CEO and employee identities use stable IDs. The organization owns company records; creator is immutable history and assignments can change. Virtual vaults are views over authorized metadata. A changed browser UI cannot expand server permissions. An unavailable central service denies managed operations.

The proposed protected service must not become a generic signing oracle. Before implementation, establish supported WebAuthn origin/RP binding, user presence, user verification, employee-initiated registration, and provider behavior for PSN and Microsoft. Central key storage may prove infeasible; the fallback design is provider-native delegation or management of organization-owned metadata without claiming central passkey custody.

Trust boundaries: employee-controlled browser/device; authenticated API; admin dashboard; database; key-management boundary; external provider; backups. A central compromise could affect many accounts. Key recovery, operator access and containment require independent review.

Proposed decisions: preserve SPR; separate identities; modular monolith; organization ownership; logical vaults; conditional central key custody; device key as secondary control; dedicated admin dashboard; license review. [ADRs](../decisions/ADR-011-enterprise-planning-boundary.md) record current decision status.
