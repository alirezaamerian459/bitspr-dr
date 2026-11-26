# ADR-004 — Preserve WebAuthn and authorization boundaries

Status: Proposed. Owner approval pending.

## Context

An email field is page-derived input and cannot authorize credential use. Origin, RP ID, challenge, frame, permission, vault-lock, user-presence and user-verification checks belong to the browser and upstream authentication path.

## Decision

Make SPR advisory. Bind context to the genuine upstream request and browser identity, restrict matching to current eligible candidates, revalidate before handoff, preserve confirmation and delegate signing to the existing authenticator.

## Alternatives

- Let the page choose a credential directly.
- Treat a unique email match as proof of authorization.
- Add a custom signing or verification path.

## Consequences

Some flows fall back to standard selection or fail safely. A resolver match is never itself an authenticated website result.

Owner: Unassigned. Review in Phases 02–05 and the independent security review.
