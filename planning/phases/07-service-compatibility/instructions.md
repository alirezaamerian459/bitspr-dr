# Phase 07 — Service compatibility

Status: Pending verified baseline and integrated candidate. Owner: Unassigned.

## Objective

Verify approved PSN and Outlook sign-in scenarios on Windows Chrome and Edge with authorized disposable accounts and redacted evidence.

## Scope and dependencies

Depends on Phases 02–06, baseline evidence, approved adapters and UI, and owner authorization for live account testing. Consumer Outlook remains distinct from Microsoft 365 or Entra work/school accounts.

## Requirements and expected files

Cover FR-011, FR-012, FR-018 and compatibility, clean-session, multiple-account and browser requirements. Expected files are service test specifications, authorized test records and a compatibility report. Do not store credentials or raw WebAuthn data.

## Strategy

Use two separately authorized accounts per service with distinct passkeys, clean profiles, sign-out and relevant session reset. Record displayed selection and final signed-in account, plus whether the result was session reuse, candidate narrowing, manual selection or resolver preselection.

## Security

Use owner-approved accounts and profiles. Do not infer behavior from an existing session. Keep account and request details redacted. Stop or keep the service on the standard path if hint, origin, RP, account binding or selection behavior cannot be proven safe.

## Test and acceptance

Run the approved matrix on Chrome and Edge, include locked and unlocked controls where appropriate, record unsupported variants and maintain Outlook as pending until it passes.

## Definition of Done

Every claimed supported service has reproducible redacted evidence for the approved matrix, unsupported flows are documented, and the release scope is approved.
