# ADR-009 — Defer a custom backend

Status: Proposed. Owner approval pending.

## Context

The first release needs local selection and existing vault synchronization. A custom backend would add deployment, data custody and licensing work.

## Decision

Do not add a database, backend API, queue, cache service or remote signing path to the initial resolver. Treat Bitwarden Cloud as the proposed comparison baseline and Vaultwarden as a future compatibility investigation.

## Alternatives

- Build a custom account inventory service now.
- Make self-hosted Vaultwarden a prerequisite.

## Consequences

Employee management, centralized recovery and managed-device enforcement remain separate projects. Local client controls cannot replace those functions.

Owner: Unassigned. Review before any future company-operations scope.
