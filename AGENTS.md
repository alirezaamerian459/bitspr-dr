# AGENTS.md — Smart Passkey Resolver

The separate enterprise track starts at [docs/enterprise/README.md](docs/enterprise/README.md) and [planning/enterprise/ROADMAP.md](planning/enterprise/ROADMAP.md). Preserve the committed SPR extension while working on company identities, permissions or credential custody. Read [enterprise security](docs/enterprise/SECURITY.md) before changing those boundaries; central WebAuthn feasibility remains unverified.

## Purpose and authorization

Extend the appropriately licensed Bitwarden browser extension with deterministic preselection of an eligible passkey for a user-initiated authentication request. The workspace contains the dependency-free domain prototype and an authorized integration prototype in the pinned `bitwarden-clients/` checkout. Live account tests, licensing/distribution review, packaging, publication and release work still require the approvals and source evidence described in project status.

## Read before changing the project

- [Project specification](docs/PROJECT_SPECIFICATION.md), [architecture](docs/ARCHITECTURE.md) and [technology stack](docs/TECHNOLOGY_STACK.md)
- [Development policy](docs/DEVELOPMENT_POLICY.md) and [coding standards](docs/CODING_STANDARDS.md)
- [Security policy](docs/SECURITY_POLICY.md), [testing policy](docs/TESTING_POLICY.md) and [interface standards](docs/INTERFACE_STANDARDS.md)
- [Upstream policy](docs/UPSTREAM_POLICY.md), [project status](docs/PROJECT_STATUS.md) and [roadmap](planning/roadmap.md)
- The active phase's `instructions.md` and `tasks.md`, linked from project status

## Engineering and security

- Inspect affected source and follow the selected Bitwarden revision's conventions. Reuse existing vault and authentication services, keep the change focused, preserve unrelated work, and keep `bitwarden-clients/` pinned until an upstream update is explicitly reviewed.
- Scope work to authorized tasks. Obtain owner approval for major architectural changes, respect upstream licensing, and record material decisions in ADRs.
- Preserve cryptography, RP and origin validation, vault locking, permissions, required user presence and user verification. Cryptographic algorithm changes are outside scope and require separately approved security review.
- Treat email solely as a selection hint. Select only from currently authorized candidates in the validated request, and require user choice for ambiguity. Discard expired context and use the documented fallback.
- Keep private keys, passwords, tokens, raw authentication responses and account inventories out of source fixtures, logs, reports and agent prompts.

## Verification and handoff

- Write and execute relevant tests for significant behavior. Report actual commands and results and identify checks that were skipped or failed.
- Review the change, verify acceptance criteria, update affected docs and task checkboxes, and record verified results and remaining limitations in the phase report.
- Leave a task or phase open when mandatory verification or approval is outstanding. Update project status when ownership, authorization, phase or blockers change.
- Publishing, pushing, creating remote resources, deploying and destructive changes require appropriate authorization.

These instructions apply within the project and are subject to higher-priority instructions.
