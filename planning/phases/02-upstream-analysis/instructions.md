# Phase 02 — Upstream analysis

Status: Pending source authorization. Owner: Unassigned.

## Objective

Pin and inspect an official Bitwarden Clients revision read-only, review its licenses and establish the smallest safe integration boundary.

## Scope and dependencies

Depends on Phase 01 architecture approval and authorization to acquire or inspect a trusted checkout. Clone only into an unused dedicated bitwarden-clients directory. Preserve the tree and existing user work.

## Requirements and affected modules

Cover FR-005, FR-006, FR-016 and FR-017. Inspect manifest, content/page boundary, service worker, messaging, UI, FIDO2/WebAuthn request lifecycle, credential discovery and selection, cancellation, lock, sync, organization and collection authorization, registration and assertion. Expected evidence files are an upstream analysis report, source map and updated status. Do not modify upstream source.

## Strategy

Record source URL, stable release, tag, full commit and tag verification. Capture runtime and package-manager versions, lockfiles, dependencies, paths, symbols, commands and license boundaries. Map actual origin, RP, frame, allowCredentials, candidate filtering, authorization and revalidation behavior. Compare the proposed adapter with upstream and document alternatives.

## Security

Review only with redacted evidence. Do not record request payloads, credentials, account identifiers or private data. Flag commercial-license, branding and distribution obligations.

## Test and acceptance

No baseline build or tests run without separate authorization. The phase is accepted when the pinned source map, license review, integration decision and reproducible baseline plan are evidenced. Baseline execution remains pending until authorized.

## Definition of Done

An official revision is pinned and preserved, actual trust and data flow are mapped, licensing is reviewed, the smallest safe seam is justified or automation is deferred, and all remaining uncertainties are recorded.
