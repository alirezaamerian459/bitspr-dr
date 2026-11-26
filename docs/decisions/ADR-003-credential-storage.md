# ADR-003 — Existing encrypted vault and key custody

Status: Proposed. Owner approval pending.

## Context

Each account must retain an independent passkey. Introducing another key store would duplicate sensitive state and custody.

## Decision

Keep private keys, credential records and vault encryption in existing Bitwarden storage and services. The resolver may retain only minimum ephemeral metadata and opaque upstream references.

## Alternatives

- Export or copy private keys into a resolver database.
- Generate shared keys across accounts.
- Add a separate credential service.

## Consequences

Key custody and signing remain upstream responsibilities. Resolver features depend on the selected revision's passkey metadata and selection interfaces.

Owner: Unassigned. Review at the Phase 02 source and license gate.
