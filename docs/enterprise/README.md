# Smart Passkey Resolver Enterprise

Current (2026-12-01): implementation is authorized and includes native Windows Hello login for HTTPS staging, approved authenticator checks, recovery and the tested local management service. [Current evidence](../../reports/WINDOWS_HELLO_LOGIN_IMPLEMENTATION_2026-12-01.md), [installation](../../enterprise/deploy/README.md), [user guide](USER_GUIDE.md), [API](DATA_AND_API.md), [ADR-014](../decisions/ADR-014-managed-authenticator-boundary.md) and [ADR-015](../decisions/ADR-015-windows-hello-employee-login.md). Production readiness is open; managed mode is disabled by default. The paragraphs below are superseded historical planning context, including their former implementation-only approval restrictions.

## Historical planning context

Status: local management prototype under implementation. The owner directly authorized implementation after supplying the v3 specification. The working SPR browser extension remains the baseline. The management API and dashboard are separate from the Bitwarden Clients checkout. There is no production deployment or central passkey signing service.

Read [project status](../PROJECT_STATUS.md), then [requirements](PROJECT_SPEC.md), [architecture](ARCHITECTURE.md), [security](SECURITY.md), [stack](STACK.md), [data and API](DATA_AND_API.md), [operations](OPERATIONS.md), [testing](TESTING.md), the [WebAuthn feasibility checkpoint](WEBAUTHN_FEASIBILITY.md) and the [enterprise roadmap](../../planning/enterprise/ROADMAP.md). The supplied `Smart_Passkey_Resolver_Master_Specification_v3.txt` is the bootstrap source. IDs below remain authoritative for traceability.

The current checkout is Bitwarden Clients, not a verified Bitwarden server checkout. Central organizational passkey custody and WebAuthn compatibility are unverified. No provider signing or registration design may be implemented until the feasibility gate passes. The dashboard draws from Bitwarden's compact vault layout and color cues while identifying itself as SPR Enterprise.

## Decisions for owner review

1. Approve this as a separate enterprise planning track while preserving current SPR.
2. Define which PSN and Microsoft accounts are company owned and approved for testing.
3. Approve or revise the candidate central key custody model after a standards and provider feasibility study.
4. Choose the controlled test environment and authorized disposable accounts for the feasibility prototype.
5. Decide hosting only after portability, key recovery and operational evidence.

See [ADR-011](../decisions/ADR-011-enterprise-planning-boundary.md) and [ADR-012](../decisions/ADR-012-central-credential-feasibility.md).
