# ADR-016 — Native credential-transfer authorization boundary

**Status:** Accepted for isolated staging coordination; production deployment blocked  
**Date:** 2026-12-06

## Context

SPR must coordinate company-owned passkey copies without replacing Bitwarden’s authenticator, decrypting vaults, extracting private keys or retaining employee passwords. The pinned Bitwarden client provides encrypted JSON export/import and the CLI provides equivalent local commands, but both operate against an unlocked active vault and require explicit export/import password handling.

## Decision

1. The existing CEO **Transfer** action prepares an `IndividualCopy` native transfer through SPR.
2. Preparing a transfer preserves the source assignment and creates a pending destination item.
3. Duplicate pending or verified copies are rejected.
4. Active administrators, including the CEO, may be native-copy destinations.
5. Employees complete Bitwarden’s native encrypted export/import confirmation locally.
6. SPR completes a transfer only after the destination extension reports an opaque native organization/collection/cipher observation.
7. SPR may automate permission checks, transfer state, duplicate prevention, audit, cancellation and assignment after verification.
8. SPR must not invoke Bitwarden CLI with employee sessions, receive vault files or export passwords, decrypt vault data, extract private keys or perform provider signing.

## Rationale

Calling `bw export` or `bw import` from the Ubuntu service would require custody of an employee’s unlocked vault session or password and would move a security-sensitive confirmation outside the native client. That would weaken the existing Bitwarden trust boundary and violate the project’s no-central-key-custody requirement.

The selected design automates the coordination that SPR can authorize while preserving native vault unlocking, user confirmation, encryption and provider verification.

## Consequences

### Positive

- The CEO can initiate a real native-copy workflow from the existing Transfer control.
- The source credential remains usable.
- Duplicate retries are rejected safely.
- CEO master-vault copies are representable without changing the data model.
- Provider compatibility is tested against the actual native Bitwarden credential.

### Remaining manual actions

- Source vault unlock and export confirmation.
- Export-password entry.
- Secure encrypted-file delivery where profiles are on different devices.
- Destination vault unlock and import confirmation.
- Provider security/user-verification prompts.

### Limitations

- A copied passkey is not exclusive CEO custody.
- SPR assignment removal does not delete provider credentials or terminate existing provider sessions.
- Public Vault distribution still requires a verified native copy for each employee.
- Full-vault and Public Vault acceptance require live tests with disposable accounts.

## Verification

- Application checks: 76 assertions passed.
- Managed transfer checks: 35 assertions passed.
- Migration checks: 6 assertions passed.
- API build: 0 warnings and 0 errors.
- Dashboard JavaScript syntax check passed.
- No Ubuntu deployment or production database was changed.
