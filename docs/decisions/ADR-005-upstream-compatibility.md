# ADR-005 — Minimal upstream change

Status: Proposed. Owner approval pending.

## Context

Bitwarden changes over time and the actual selection seam is unknown until a revision is inspected.

## Decision

Pin a clean upstream baseline, prefer existing interfaces, isolate SPR in narrow adapters and keep modifications reviewable. Every upstream update must preserve baseline behavior and rerun affected quality gates.

## Alternatives

- Fork broad extension or authenticator code.
- Maintain a long-lived patch set without revision gates.

## Consequences

The implementation may be smaller or later than expected. Compatibility work, source mapping and controlled synchronization are mandatory.

Owner: Unassigned. Review after Phase 02.
