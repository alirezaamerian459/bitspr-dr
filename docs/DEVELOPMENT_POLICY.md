# Development policy

**Status · Proposed for owner approval**

| ID | Rule |
| --- | --- |
| DEV-001 | Inspect affected source before changing it. |
| DEV-002 | Preserve existing cryptographic implementations. |
| DEV-003 | Follow the selected upstream revision's conventions. |
| DEV-004 | Keep changes focused and minimize upstream edits. |
| DEV-005 | Reuse upstream vault services and storage. |
| DEV-006 | Obtain owner approval for major architectural changes. |
| DEV-007 | Preserve unrelated user changes. |
| DEV-008 | Test significant behavior and regressions. |
| DEV-009 | Report only tests actually executed and their actual results. |
| DEV-010 | Update affected specifications, task records and documentation. |
| DEV-011 | Introduce dependencies only when justified and reviewed. |
| DEV-012 | Keep credentials, private keys and secrets out of source history. |
| DEV-013 | Respect upstream, dependency and distribution license obligations. |
| DEV-014 | Record important decisions as ADRs. |
| DEV-015 | Work within the currently authorized phase and scope. |
| DEV-016 | Verify task acceptance criteria before recording completion. |
| DEV-017 | Preserve safe upstream behavior on documented fallback paths. |
| DEV-018 | Preserve authentication, verification and authorization requirements. |
| DEV-019 | Obtain approval before deployment, public release or other external publication. |
| DEV-020 | Record blockers, unresolved defects and incomplete verification. |

## Feature lifecycle

1. **Requirements** — Define expected behavior, traceable requirements and acceptance criteria.
2. **Architecture** — Identify reuse, proposed seams, data flow, trust boundaries and required approvals.
3. **Implementation** — Make focused changes in the authorized phase against the reviewed baseline.
4. **Testing** — Run the applicable automated and manual checks and record the environment.
5. **Review** — Assess correctness, maintainability, licensing and security impact.
6. **Documentation** — Update affected docs, ADRs, tasks and evidence.
7. **Completion** — Verify the phase Definition of Done and record any open items before handoff.

The owner must approve the architecture and development plan. Application implementation separately requires explicit owner authorization for its scope. Approval records should capture the owner decision, date, version, exceptions and authorized phase. [Current project status](PROJECT_STATUS.md)

Each phase report records its phase and name, verified work, actual modified files, ADRs, executed commands, results, problems, limitations, remaining tasks and continuation point. Keep the report and task checklist in agreement. [Phase roadmap](../planning/roadmap.md) · [Phase 01 report](../reports/phase-01-project-foundation.md)
