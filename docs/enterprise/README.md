# Smart Passkey Resolver Enterprise planning index

Status: planning proposal, owner review pending. The working SPR browser extension remains the baseline. This package translates the supplied v3 specification into a separate company credential management project. No enterprise application code or deployment is authorized by this package.

Read [project status](../PROJECT_STATUS.md), then [requirements](PROJECT_SPEC.md), [architecture](ARCHITECTURE.md), [security](SECURITY.md), [stack](STACK.md), [data and API](DATA_AND_API.md), [operations](OPERATIONS.md), [testing](TESTING.md) and the [enterprise roadmap](../../planning/enterprise/ROADMAP.md). The supplied `Smart_Passkey_Resolver_Master_Specification_v3.txt` is the bootstrap source. IDs below remain authoritative for traceability.

The current checkout is Bitwarden Clients, not a verified Bitwarden server checkout. Central organizational passkey custody and WebAuthn compatibility are unverified. No provider signing or registration design may be implemented until the feasibility gate passes.

## Decisions for owner review

1. Approve this as a separate enterprise planning track while preserving current SPR.
2. Define which PSN and Microsoft accounts are company owned and approved for testing.
3. Approve or revise the candidate central key custody model after a standards and provider feasibility study.
4. Choose the controlled test environment and authorized disposable accounts for the feasibility prototype.
5. Decide hosting only after portability, key recovery and operational evidence.

See [ADR-011](../decisions/ADR-011-enterprise-planning-boundary.md) and [ADR-012](../decisions/ADR-012-central-credential-feasibility.md).
