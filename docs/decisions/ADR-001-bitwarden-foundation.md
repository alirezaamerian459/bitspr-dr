# ADR-001 — Bitwarden client foundation

Status: Proposed. Owner approval pending.

## Context

SPR must preserve Bitwarden's vault, passkey and browser authentication behavior. The workspace has no upstream checkout, so source seams and revision-specific licensing are unverified.

## Decision

Use an appropriately licensed Bitwarden Clients browser-extension revision as the proposed foundation. Pin a stable revision in Phase 02 and integrate only through a verified, minimal seam.

## Alternatives

- Build an independent password or passkey manager, which duplicates protected functionality.
- Create a separate companion extension, which would complicate vault ownership and authentication boundaries.
- Defer automation until a safe upstream seam is proven.

## Consequences

The resolver can reuse upstream services and must follow their architecture, licenses, release process and limitations. If no safe seam exists, the automation scope remains deferred.

Owner: Unassigned. Review after Phase 02 source analysis.
