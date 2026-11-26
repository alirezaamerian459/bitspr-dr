# Phase 05 — Bitwarden integration

Status: Pending Phases 02–04 and explicit application authorization. Owner: Unassigned.

## Objective

Connect the approved resolver decision to Bitwarden without weakening upstream eligibility, confirmation, WebAuthn or signing.

## Scope and dependencies

Depends on the revision-pinned seam, approved context and domain contracts, and implementation authorization. Covers Bitwarden Integration Adapter, vault service, credential selection, authorization and standard fallback.

## Requirements and expected files

Cover FR-004 through FR-010, FR-016 and SEC-002 through SEC-010. Expected files are minimal adapter changes in the selected upstream extension and domain test fixtures. Avoid changes to cryptographic algorithms or authenticator internals.

## Strategy

Let upstream create and validate the genuine request and candidate set. Present a resolver proposal in extension UI, revalidate the current candidate and authorization, and hand an opaque selected reference to existing selection and authenticator services. Preserve disabled, unsupported, no-match, error, lock, cancellation and manual paths.

## Security

Do not pass page hints into authentication payloads, bypass confirmation or user verification, export keys, expand candidates or retry cancelled requests. If the seam cannot preserve these controls, defer implementation.

## Test and acceptance

Compare enabled and disabled behavior with the unmodified baseline. Test selection, unlock, cancellation, request changes, permission changes, standard fallback, assertion and failure paths using synthetic controls.

## Definition of Done

The approved integration preserves existing authentication and fallback behavior under regression tests, with no private-key or cryptographic changes and no unresolved critical integration defect.
