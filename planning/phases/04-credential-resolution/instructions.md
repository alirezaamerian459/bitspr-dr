# Phase 04 — Credential resolution

Status: Pending approved Phase 03 contracts. Owner: Unassigned.

## Objective

Implement and verify deterministic exact matching and safe selection outcomes over current authorized candidates.

## Scope and dependencies

Depends on Phases 02–03, the upstream candidate model and implementation authorization. Covers Credential Index, Smart Matching Engine, Selection Policy and Permission Validator.

## Requirements and expected files

Cover FR-003, FR-004, FR-005, FR-007, FR-008, FR-010, FR-014, FR-015 and SEC-001, SEC-004, SEC-005, SEC-006. Expected files are domain contracts, index adapter, policy implementation, synthetic tests and benchmark harness in selected upstream locations.

## Strategy

Intersect the in-memory metadata index with the current upstream eligible set. Use literal exact equality after only approved tested canonicalization. Count distinct credential identities, preserve ambiguity, return typed decisions, and invalidate on relevant vault or permission state changes. Keep the index advisory and recheck before handoff.

## Security

Matching does not grant authorization. Do not use fuzzy, substring, last-used, alias or first-item rules without a separately approved rule and evidence. Keep identifiers out of routine diagnostics and never access or duplicate private keys.

## Test and acceptance

Verify one exact match, unrelated accounts, duplicates, conflicts, no match, missing metadata, unauthorized candidates, lock and invalidation. Measure warm lookup p95 at proposed sizes and record actual environment and results.

## Definition of Done

The resolver returns correct typed outcomes for all policy rows, never silently selects an ambiguous or unauthorized credential, keeps state fresh and records a benchmark without claiming unmeasured capacity.
