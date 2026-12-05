# ADR-015: Windows Hello employee sign-in on HTTPS staging

## Status

Accepted for isolated staging; production rollout remains blocked pending independent security and operational review.

## Decision

HTTPS staging uses password plus a native WebAuthn platform authenticator (Windows Hello) for company-vault sign-in. The staging image sets `SPRE_LOGIN_METHOD=windows-hello`; it does not ask employees for a six-digit TOTP code or a recovery code. The existing TOTP implementation remains available only when an operator explicitly selects `SPRE_LOGIN_METHOD=totp` for loopback compatibility tests and is not part of the employee staging workflow.

The login ticket stores a short-lived, server-generated WebAuthn challenge and its exact origin/RP-bound options. Registration requests a platform authenticator and user verification, allowing the browser to use Windows Hello rather than a roaming security key. The server verifies the returned assertion or registration through Fido2NetLib, rejects backup-eligible credentials, and never receives a private key. The first administrator device is auto-approved only when the organization has no approved device; employee enrollments are pending until the CEO approves them. A pending device can complete account login but cannot authorize managed passkey operations until approval.

## Consequences

- Employees need a separate Windows profile/device with Windows Hello configured; sharing one Windows profile does not provide employee separation.
- Losing Windows Hello requires suspension, administrator reset/revocation, and re-enrollment. There is no TOTP fallback in staging.
- Device approval and session binding remain separate from provider passkeys. Suspending an employee or revoking a device blocks future SPR operations but cannot revoke an already-established Microsoft/PlayStation session or provider credential.
- The existing original Bitwarden authenticator and automatic passkey resolver remain unchanged. The server manages only company-vault login/device metadata and authorization.
- The `/mfa/*` endpoints and TOTP tables remain for explicitly configured loopback migration tests; they are not reachable through the normal staging login path.

## Verification requirements

Test registration, repeat login, pending-to-approved transition, device revocation, employee suspension, browser restart, session expiry and server-unavailability fail-closed behavior with authorized disposable accounts. Keep production rollout blocked until those tests and an independent WebAuthn review pass.
