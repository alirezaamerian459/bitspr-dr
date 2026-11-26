# Phase 01 — Ordered tasks

Owner for all items: Unassigned. Evidence is required before checking an item.

- [ ] 01.01 Project specification — verify requirements, scope, exclusions and PSN evidence attribution in docs/PROJECT_SPECIFICATION.md.
- [ ] 01.02 Technology stack — record proposed choices, alternatives, licensing caveats and revision-dependent commands in docs/TECHNOLOGY_STACK.md.
- [ ] 01.03 Architecture — review layers, modules, request lifetime, exact matching, fallback and data ownership in docs/ARCHITECTURE.md.
- [ ] 01.04 Development policy — verify DEV-001 through DEV-020 and feature lifecycle in docs/DEVELOPMENT_POLICY.md.
- [ ] 01.05 Security policy — verify SEC-001 through SEC-010, threat model, diagnostics restrictions and incident handling.
- [ ] 01.06 Testing policy — verify required cases, service test rules, proposed benchmarks and quality gates.
- [ ] 01.07 Coding standards — verify language, naming, type safety, test and import conventions.
- [ ] 01.08 AI-agent instructions — verify AGENTS.md links to policies, active phase and authorization boundaries.
- [ ] 01.09 Roadmap and phase documentation — verify roadmap dependencies and every phase has instructions.md and tasks.md.
- [ ] 01.10 ADRs — verify ADR-001 through ADR-010 contain context, decision, alternatives, consequences, owner and status.
- [ ] 01.11 Workspace state — record that no Bitwarden checkout, Git metadata, source map, baseline or test result exists.
- [ ] 01.12 Architecture review checklist — owner reviews each item below and records decisions, date, exceptions and approved next phase.
- [ ] 01.13 Phase report — record actual files, checks, limitations and next authorized step.

## Architecture review checklist

- [ ] Appropriately licensed Bitwarden client foundation.
- [ ] Local deterministic resolver.
- [ ] Unique cryptographic passkey per account.
- [ ] Exact authorized preselection for a unique match.
- [ ] Required WebAuthn verification and confirmation preserved.
- [ ] Windows, Chrome and Edge initial targets.
- [ ] PSN and Outlook targets, with Outlook pending validation.
- [ ] No new database or backend in the initial release.
- [ ] Nine phases with measurable acceptance criteria.
- [ ] Mandatory security, regression, accessibility and quality gates.
- [ ] Explicit authorization required before implementation, source acquisition, baseline execution and live tests.

No item is complete until the owner decision or evidence is recorded. Owner approval of this checklist does not authorize implementation.
