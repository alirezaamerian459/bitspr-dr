# Project specification

**Version 0.1.0 · Proposed · Owner review pending**

## Purpose

For a user-initiated sign-in, SPR should use the account email to preselect the one eligible passkey associated with that account. A user with many accounts on one service should be able to reach the normal confirmation without searching unrelated vault items. The requesting site, browser and Bitwarden retain their respective authentication roles.

The owner reported that software passkeys worked for two PlayStation Network accounts without an external security key or biometric scanner. After clearing site cookies, Bitwarden offered both passkeys and required manual selection. This is prior evidence for standard Bitwarden on that setup. Chrome and Edge compatibility for SPR, Outlook behavior, and performance at large vault sizes require project verification. A synthetic review scenario uses `account0547@example.com` and the vault label `PSN-0547` among many unrelated entries.

## Functional requirements

| ID | Priority | Requirement and acceptance signal |
| --- | --- | --- |
| FR-001 | Critical | Detect a usable intended account identifier for the current sign-in. Missing or uncertain context follows the standard picker. |
| FR-002 | Critical | Verify the requesting website through the browser and upstream request context. Invalid context fails closed. |
| FR-003 | Critical | Match the email against passkey account metadata within the eligible request candidates using the exact-match policy. |
| FR-004 | Critical | In preselect mode, exactly one authorized exact match is selected in the confirmation interface. |
| FR-005 | Critical | Preserve separate cryptographic passkeys and existing credential records for each account. |
| FR-006 | Critical | Preserve upstream WebAuthn origin, RP ID, challenge, eligibility, user presence and user verification handling. |
| FR-007 | Critical | Resolve the current account independently of other eligible accounts held for the same service. |
| FR-008 | Critical | Require manual choice when exact matches are ambiguous and discard stale or unrelated context. |
| FR-009 | Critical | Respect current account, vault, organization and collection access in automatic and manual paths. |
| FR-010 | High | Offer standard Bitwarden selection among eligible credentials for supported fallback cases and a manual override for a proposal. |
| FR-011 | High | Verify PSN against the approved Phase 07 compatibility matrix. |
| FR-012 | High | Verify Microsoft Outlook against the approved Phase 07 compatibility matrix. |
| FR-013 | High | Provide an enable switch, resolution modes, supported-service settings and redacted development diagnostics. |
| FR-014 | High | Measure resolution over representative synthetic vaults up to 10,000 items. |
| FR-015 | High | Record sanitized local decision outcomes and keep matching results distinct from authentication results. |
| FR-016 | High | Preserve upstream behavior without SPR and keep integration within documented, minimal seams. |
| FR-017 | High | Preserve existing client storage and sync abstractions so future Vaultwarden compatibility can be investigated independently. |
| FR-018 | Future | Add service adapters through a reviewed compatibility and security process. |

## Nonfunctional requirements

| Area | Target |
| --- | --- |
| Security and privacy | Preserve existing controls, process matching locally, and limit memory to the minimum lifetime and metadata. |
| Reliability | Resolve only a fresh, unambiguous match. Preserve documented upstream fallback on supported error paths. |
| Performance and scale | Meet proposed warm-index p95 targets at 100, 1,000, 5,000 and 10,000 synthetic credentials. |
| Maintainability and testability | Keep the domain logic independent of browser DOM and Angular. Minimize and document upstream changes. |
| Compatibility and accessibility | Target Windows with Chrome and Edge. Settings and confirmation support keyboard and assistive technology. |
| Licensing | Use appropriately licensed components with a no-mandatory-subscription objective. Validate the selected revision and intended use before development. |

See the [test matrix and benchmarks](TESTING_POLICY.md) and [interface standards](INTERFACE_STANDARDS.md).

## Scope

Initial delivery covers selection for a current sign-in on proposed PSN and Outlook adapters, configuration, manual fallback, local diagnostics, and compatibility and security evaluation. Mass account creation, automated game purchasing, CAPTCHA bypassing, shared private keys, fabricated biometric verification, unattended authentication, and cryptographic algorithm changes are outside scope.

Vaultwarden hosting, employee-access administration, account inventory and dashboard features, managed device enforcement, website session revocation, and account recovery governance are follow-on projects. SPR relies on existing vault authorization and cannot independently guarantee exclusive control of consumer accounts or sessions.
