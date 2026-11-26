# ADR-008 — Safe ambiguity and fallback

Status: Proposed. Owner approval pending.

## Context

Missing hints, duplicate matches, stale state, revoked access and resolver errors are expected. Silent selection could authenticate the wrong account.

## Decision

Preselect only one current, authorized, exact credential in a valid request. Otherwise require user choice, use standard Bitwarden selection only for a live independently validated request, or fail safely. Never broaden the candidate set or retry a cancelled request.

## Alternatives

- Pick the first or most recently used candidate.
- Fall back to an arbitrary vault search.
- Retry after cancellation or request expiry.

## Consequences

The user may see the standard picker more often. This preserves account correctness and upstream security.

Owner: Unassigned. Review with the Phase 04 and Phase 05 test results.
