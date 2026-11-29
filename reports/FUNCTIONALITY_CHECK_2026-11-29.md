# SPR Enterprise — Functionality Check and Change Report

**Date:** 2026-11-29  
**Workspace:** `C:\Users\DrGame\Desktop\passkey`  
**Enterprise implementation commits:** `6d9db08`, `f5c966d`  
**Bitwarden client commits:** `5f8ef6f`, `fbb1059`  
**Pinned client base:** `c16b343`  
**Staging deployment:** Ubuntu `192.168.8.151`, Compose project `spre-stage4`

## What changed

### Managed candidate resolution

- Account hints are now strict exact selectors. If the website account does not exactly match an assigned company credential, the resolver stops instead of falling back to another account.
- Empty candidate pages now return a safe diagnostic code such as `account_hint_no_match`, `allow_list_no_match`, or `no_eligible_company_credential`.
- Diagnostic codes contain no passwords, tokens, challenges, private keys, raw WebAuthn responses, or account inventories.

### Managed API diagnostics

- Added safe classifications for expired sessions, unapproved devices, employee permission denial, website-policy denial, unauthorized credentials, expired operations, incomplete operations, and unsupported requests.
- The browser extension logs only the allow-listed diagnostic code through Bitwarden’s existing logging service.
- User-facing messages explain the failure without exposing sensitive request data.

### Registration integrity

- A central credential created by the managed service now starts in `Pending` state.
- The CEO dashboard labels it as provider-registration pending.
- The CEO can activate it only after independently confirming that the provider retained the passkey.
- Existing cryptographic checks, RP/origin validation, user verification, approved-device proof, assignment checks, and server-side key protection remain in place.

### Extension reliability

- Chrome’s stale duplicate content-script registration error now triggers one registry reconciliation attempt.
- Non-duplicate registration failures continue to fail safely.
- The personal-vault resolver and normal confirmation flow remain unchanged.

### Documentation and tests

- Added the managed-authenticator diagnostic report.
- Updated project status and API documentation.
- Added focused tests for exact account mismatch, redacted diagnostics, pending registration, and CEO activation.

## Functionality checks performed

| Check | Result |
|---|---|
| Domain resolver tests | 14 passed |
| Managed browser, policy, and FIDO2 background tests | 69 passed |
| ESLint on changed extension files | Passed |
| Chrome MV3 extension build | Passed; 87 existing unused-entry warnings |
| Synthetic managed credential flow | 25 assertions passed |
| HTTPS staging smoke flow | 29 assertions passed |
| Ubuntu container health | `healthy` |
| Managed staging flag | `SPRE_ENABLE_MANAGED_CREDENTIALS=true` |
| Root Git worktree | Clean |
| Bitwarden client Git worktree | Clean |

## Verified behavior

- The personal-vault resolver still preselects exact eligible passkeys and preserves normal confirmation.
- The managed extension preserves the browser’s RP ID, origin, challenge, resident-key, and user-verification requirements.
- A missing or mismatched company account cannot silently select another employee’s credential.
- Newly created central credentials cannot be used until provider retention is confirmed and the CEO activates the record.
- Employee permission, assignment, credential state, device approval, and session checks are enforced at the server boundary.
- The staging service rebuilt successfully and restarted as a healthy container.

## Still requires live testing

The following provider result is still unverified:

1. Register a new passkey for a disposable Microsoft account through the managed flow.
2. Confirm that Microsoft lists the passkey after registration.
3. Activate the pending record from the CEO dashboard.
4. Clear the Microsoft site session and sign in again.
5. Confirm that the exact company passkey is selected automatically.

PSN managed registration and sign-in require the same supervised test. Synthetic WebAuthn success does not establish Microsoft or PSN compatibility.

## Current operational use

Load the rebuilt extension from:

`C:\Users\DrGame\Desktop\passkey\bitwarden-clients\apps\browser\build`

After a Chrome restart, the employee must sign in to the company vault, verify the approved authenticator, reconnect the extension, and keep the company tab open for approvals.

## Security and rollout state

Managed mode remains restricted to the private HTTPS staging environment. Production rollout remains blocked until live provider acceptance and independent security/protocol review are complete.

