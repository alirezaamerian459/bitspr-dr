# ADR-002 — Local deterministic resolution

Status: Proposed. Owner approval pending.

## Context

Account matching needs only short-lived local metadata and should not send email hints or credential inventories to a service.

## Decision

Perform matching in a deterministic domain component in the extension. Keep the hint and index in memory for the request or active unlocked-vault context, and use existing settings and lifecycle services.

## Alternatives

- A backend matching API, which adds network, storage, availability and privacy dependencies.
- A general AI or fuzzy matcher, which is harder to test and could select the wrong account.

## Consequences

Matching is private and testable, but local state must be invalidated on lock, account, permission, sync, item and worker changes. This does not provide managed-device enforcement.

Owner: Unassigned. Review after Phase 03 trust analysis.
