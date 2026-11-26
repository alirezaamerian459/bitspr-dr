# ADR-007 — Deterministic exact matching

Status: Proposed. Owner approval pending.

## Context

Wrong-account selection is a critical risk. Fuzzy search, last-used order and alias rules are not sufficient evidence for automatic preselection.

## Decision

Use literal exact comparison of a validated account identifier, with only canonicalization that is explicitly defined and tested. The index narrows current authorized candidates and never grants authorization.

## Alternatives

- Substring or fuzzy matching.
- Local-part case folding, plus-tag or dot equivalence without evidence.
- First-item or last-used preference.

## Consequences

Some legitimate aliases will use manual selection until a reviewed rule and service evidence exist. Ambiguous identity remains interactive.

Owner: Unassigned. Review in Phase 04.
