# ADR-010 — Separate employee management

Status: Proposed. Owner approval pending.

## Context

Collections, identities, onboarding, revocation, device policy, audit and website-session termination require administrative and platform capabilities beyond credential selection.

## Decision

Keep employee access management, self-hosted infrastructure, an administration dashboard and managed security controls outside the initial SPR implementation. Document integration requirements and limitations for later projects.

## Alternatives

- Add organization policy enforcement and account administration to the resolver.
- Treat a client-side setting as proof of employee isolation.

## Consequences

The resolver respects existing enforced access and records only redacted local outcomes. It cannot control unmanaged devices, pre-enrolled site credentials, recovery changes or existing site sessions.

Owner: Unassigned. Review when the future company-operations project is scoped.
