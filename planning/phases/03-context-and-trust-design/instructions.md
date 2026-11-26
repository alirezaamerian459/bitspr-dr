# Phase 03 — Context and trust design

Status: Pending Phase 02 source map and approval. Owner: Unassigned.

## Objective

Specify and verify a temporary account hint that cannot authorize a credential and cannot cross tabs, frames, documents, profiles or requests.

## Scope and dependencies

Depends on the revision-pinned browser and WebAuthn source map and approved integration boundary. Covers Login Context Detector, Context Validator, Permission Validator and request-lifetime coordination.

## Requirements and expected files

Cover FR-001, FR-002, FR-007, FR-008, FR-009 and SEC-001, SEC-003, SEC-004, SEC-007, SEC-009. Expected files are approved context interfaces, lifecycle rules, threat analysis, source adapters and unit/security/regression tests in the selected upstream locations.

## Strategy

Use browser-supplied identity and upstream request state. Bind a hint to tab, frame, document/navigation, request and active vault session. Define expiry, redirect, account change, lock, sync, permission, cancellation, timeout, worker restart and stale asynchronous work. Keep the domain contract independent of Angular, DOM and browser APIs.

## Security

Treat page values as untrusted. Never derive authorization, RP ID or origin from an email. Reject mismatches, clear stale state and revalidate before handoff. Keep concurrent requests isolated.

## Test and acceptance

Test context binding, invalidation, tabs, profiles, frames, navigation, redirects, lock, cancellation, worker restart and request replacement with synthetic data. Accept only when a hint cannot independently authorize access and stale or mismatched state cannot select a credential.

## Definition of Done

The context interface and lifecycle are approved, integration adapters are bounded, failure and fallback rules are tested, and security evidence supports isolated request-scoped state.
