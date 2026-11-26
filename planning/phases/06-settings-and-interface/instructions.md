# Phase 06 — Settings and interface

Status: Pending approved selection policy and adapter. Owner: Unassigned.

## Objective

Provide understandable, accessible resolver settings, confirmation, fallback and errors using Bitwarden's established interface patterns.

## Scope and dependencies

Depends on Phases 02–05 and implementation authorization. Covers Settings and User Interface, Selection Policy presentation and redacted Diagnostics controls.

## Requirements and expected files

Cover FR-010, FR-013, FR-015 and accessibility requirements. Expected files are settings components, localized strings, confirmation and picker integration, accessible errors and UI tests in the selected upstream application.

## Strategy

Offer enablement, preselect, suggest and standard modes plus approved service toggles and optional development diagnostics. Keep security and permission requirements mandatory. Show the site and proposed synthetic account, require confirmation, and offer only current upstream-eligible alternatives.

## Security

Settings cannot disable origin, authorization, lock, confirmation or verification. Avoid exposing inaccessible credentials or raw page information. Do not auto-progress after an account or list refresh.

## Test and acceptance

Verify keyboard operation, focus order, accessible names, state announcements, errors, cancellation, multiple matches, no match, lock and changed state. Test both Chrome and Edge using the selected revision.

## Definition of Done

Users can understand and deliberately change a proposal or use the stock picker, all required controls remain enforced, and UI/accessibility evidence is recorded.
