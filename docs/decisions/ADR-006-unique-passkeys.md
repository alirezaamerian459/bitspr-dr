# ADR-006 — Unique passkeys per account

Status: Proposed. Owner approval pending.

## Context

Multiple accounts on one relying party must remain isolated. The user's PSN report describes multiple stored passkeys, but their binding to account identifiers has not been inspected.

## Decision

Preserve a separately registered cryptographic credential per account and count distinct eligible credential identities. Do not reuse or share private keys.

## Alternatives

- A shared passkey across accounts.
- A single label representing multiple credentials.

## Consequences

Selection needs reliable account-bound metadata supplied by upstream or an approved adapter. Conflicting metadata requires explicit choice or safe failure.

Owner: Unassigned. Review after Phase 04 metadata analysis.
