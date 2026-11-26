# Development roadmap

Status: Proposed. Active phase 01.

The phases are ordered by dependency. Documentation, the pinned upstream checkout, baseline validation and the focused integration prototype are authorized and recorded. Live service tests, publishing and deployment require separate approvals. A phase remains open until its checklist, evidence and report meet its Definition of Done.

| Phase | Depends on | Current status |
| --- | --- | --- |
| 01 Project foundation | Project brief and workspace inspection | Complete for prototype |
| 02 Upstream analysis | Source authorization and official checkout | Pending |
| 03 Context and trust design | Phase 02 source map and approved seams | Pending |
| 04 Credential resolution | Approved Phase 03 contracts | Pending |
| 05 Bitwarden integration | Phases 02–04 and implementation authorization | Prototype complete; review pending |
| 06 Settings and interface | Approved selection policy and adapter | Pending |
| 07 Service compatibility | Verified baseline, integrated candidate and UI | Pending |
| 08 Security and performance | Integrated candidate and compatibility evidence | Pending |
| 09 Release and maintenance | Compatibility, security and quality gates | Pending |

## Phase 01 — Project foundation

Create the specification, stack, architecture, policies, agent handoff, ADRs, roadmap and all phase drafts. Confirm assumptions, evidence labels, risks and the approval gate. Done for the current prototype; release authorization remains separate.

## Phase 02 — Upstream analysis

Pin an official revision, inspect actual browser-extension and passkey paths, map trust boundaries, document commands and implement the smallest safe seam. Build and test the affected path. Done for the current prototype when the source map and validation evidence are recorded; full licensing and live-service review remain open.

## Phase 03 — Context and trust design

Specify and verify login-context binding, freshness, invalidation, tabs, frames, navigation, profiles, worker lifecycle and failure handling. Done when hints cannot independently authorize access and isolation tests pass.

## Phase 04 — Credential resolution

Define credential metadata, exact comparison, in-memory indexing, invalidation, decisions and ambiguity behavior. Benchmark warm lookups against proposed targets. Done when unique authorized matches and all safe outcomes are verified.

## Phase 05 — Bitwarden integration

Implement the approved adapter through existing vault, candidate, authorization, selection and authenticator services. Preserve stock behavior with the feature disabled and all fallback paths. Done when integration and upstream regressions pass.

## Phase 06 — Settings and interface

Implement approved settings, modes, confirmation, manual fallback, accessible errors and state changes using established Bitwarden UI patterns. Done when keyboard and accessibility checks pass without changing mandatory security controls.

## Phase 07 — Service compatibility

Run authorized clean-session PSN and Outlook scenarios on Windows Chrome and Edge with disposable accounts. Record redacted observations and unsupported variants. Done when each claimed service passes its matrix. Outlook remains unverified until evidence exists.

## Phase 08 — Security and performance

Complete threat, authorization, isolation, leakage, dependency, scale and regression review. Resolve defects and obtain independent security review. Done when mandatory gates and proposed performance measurements are evidenced with no open critical or high-risk defects.

## Phase 09 — Release and maintenance

Document versioning, packaging, installation, configuration, rollback, upstream updates, licensing and release reporting. Done when reproducible maintenance evidence exists and the owner separately authorizes release or publication.

See each phase's instructions.md and tasks.md for ordered milestones, owners, evidence and acceptance criteria.
