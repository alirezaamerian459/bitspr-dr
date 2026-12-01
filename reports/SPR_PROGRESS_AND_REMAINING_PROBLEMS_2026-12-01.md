# SPR Enterprise — Progress and Remaining Problems

Date: 2026-12-01

Status: External-vault reuse implementation complete in local code; staging and live-provider rollout still require final validation.

## Executive summary

SPR now uses Bitwarden's original WebAuthn authenticator for real Microsoft and PlayStation passkey creation and authentication. SPR is the company-management layer: employee identities, assignments, permissions, session/device controls, audit records and non-secret passkey metadata.

The experimental server-side signer remains disabled by default. It can only be enabled explicitly with `SPRE_ENABLE_CENTRAL_AUTHENTICATOR=true` for isolated staging review.

## Implemented progress

### Native Bitwarden provider path

- Registration delegates to Bitwarden's native `Fido2AuthenticatorService.makeCredential`.
- Authentication delegates to Bitwarden's native `Fido2AuthenticatorService.getAssertion`.
- Existing exact-account resolver behavior is preserved.
- Native vault encryption, private-key storage, WebAuthn validation, user verification and provider-facing signing are not replaced.
- The managed extension no longer needs the experimental SPR portal ceremony for normal provider operations.

### External metadata bridge

After native registration succeeds, the extension sends SPR only:

- relying-party ID;
- HTTPS origin;
- account label;
- the already authenticated company session.

SPR stores an active ownership/assignment record without a private key or raw WebAuthn response. The CEO dashboard labels it:

`Native Bitwarden credential · SPR stores ownership metadata only`

Before native assertions, SPR checks the current employee session, approved device, permission, exact RP/origin rule and active assignment. Disabled or unassigned metadata cannot silently fall back to an ungoverned company credential.

### CEO and employee management

- CEO can list employees and company credential metadata.
- CEO can assign, unassign, disable, quarantine and delete SPR records.
- Employee suspension and session revocation remain available.
- Employee activity and organization audit history remain available.
- Employee views remain scoped to their own permitted assignments.
- The dashboard now explains that external-record deletion does not delete a provider passkey.

### Reliability change

If the company session expires, the extension now clears its cached company connection. The next operation requires a fresh verified connection instead of repeatedly replaying stale session state.

## Git state

Root repository commits include:

- `60d5913` — native Bitwarden external metadata implementation.
- `7336394` — deployment configuration and central-authenticator gate.
- `6a4ea8b` — external metadata revocation enforcement.
- `9e18c83` — dashboard ownership wording.
- `d63966a` — reactivation regression test.
- `2de835c` — final stabilization: Windows certificate-key handling, portable HTTP checks, private backup artifacts and updated reports.

Bitwarden checkout commits include:

- `fc3ac27` — delegate managed mode to native Bitwarden.
- `3e83773` — clear stale company connection after expiry.

Both local repositories are clean after the latest commits.

## Verification completed

- Managed extension tests: 14/14 passed.
- Smart resolver tests: 5/5 passed.
- SPR API build with local .NET 10 SDK: passed with 0 warnings and 0 errors.
- Managed synthetic checks: 30 assertions passed.
- Application checks: 57 assertions passed.
- Dashboard tests: 8/8 passed.
- Windows PowerShell API smoke test: passed after compatibility fixes to random-secret generation and basic HTTP parsing.
- Chrome production extension build: completed successfully; existing unused-entry TypeScript warnings remain.
- Native Microsoft/PSN baseline testing previously demonstrated provider-facing native operation.
- Live metadata capture was observed in the CEO dashboard.
- Disabling a recorded credential blocked the subsequent Microsoft login attempt.
- Recovery checks now pass repeatedly after making the synthetic certificate password portable and using Windows-compatible certificate key storage.
- Ubuntu staging was rebuilt as `spre-local:staging-20261201-r3`; the replacement container is healthy with zero restarts, external mode enabled and central signing disabled. An encrypted recovery bundle was created with owner-only permissions (`0600`).
- Loopback HTTP/MFA checks pass (15 assertions) with the local .NET 10 SDK. The Windows self-signed HTTPS harness still fails before its first assertion while importing its synthetic TLS certificate; staging TLS remains verified independently on Ubuntu.
- Linux HTTPS/MFA staging checks pass (24 assertions) inside a .NET 10 SDK container on Ubuntu, including external metadata registration and authorization with central signing disabled.
- Isolated Ubuntu bundle restoration passed under lockdown: SQLite integrity was `ok`, sessions/recovery codes were cleared, the recovery administrator requires reconciliation, and organization credential/assignment counts were preserved.
- Synthetic inventory performance passed at 1,000, 5,000 and 10,000 records per employee; bounded credential page p50 remained below 21 ms in the final run.

## Remaining problems and limitations

### 1. No centralized private-key custody

The employee's Bitwarden vault retains the private key. The CEO cannot inspect, export or copy it through SPR. This is an intentional security boundary of the native Bitwarden architecture.

### 2. Provider-side revocation is not available

Disabling or deleting an SPR record blocks future SPR-authorized operations, but does not remove the passkey from Microsoft or PlayStation. Existing provider sessions can remain active until the provider session is ended.

### 3. Older passkeys may not be recorded

Passkeys created before the metadata bridge are not automatically imported into SPR. They must be recreated through the updated extension or otherwise recorded through an approved metadata workflow.

### 4. Automatic selection is preselection, not clickless approval

When Bitwarden logs `Smart passkey resolution outcome: preselect`, SPR has selected the exact eligible account. Bitwarden still requires the user to click the selected credential or complete its normal confirmation. Removing that click would bypass Bitwarden's security confirmation and is intentionally unsupported.

If there is no account hint or multiple exact matches, manual choice is expected.

### 5. Microsoft may require replacement of stale credentials

Microsoft previously rejected an older managed/provider record until it was overwritten with a fresh native Bitwarden passkey. This must be retested with disposable authorized accounts after the latest extension reload.

### 6. Duplicate and alias handling

SPR matches the exact account label supplied by the provider. Microsoft aliases or multiple passkeys with the same RP and account can require manual choice or metadata cleanup. SPR must not guess between accounts.

### 7. Latest extension build still needs live reload

The stale-session cleanup fix is built and tested locally, but each Chrome profile must reload the latest build and reconnect the employee company session before live validation.

### 8. Recovery portability requirement

The recovery failure was isolated to Windows PFX import: the synthetic test used a long/punctuation-containing base64 certificate password with ephemeral key storage, which can surface as `CryptographicException: The system cannot find the file specified`. The recovery tool now rejects incompatible Windows certificate-password formats early and uses Windows-compatible machine key storage; the synthetic fixture uses a 32-character hexadecimal password. Recovery passes repeatedly. Existing installations whose protection-certificate password violates this portability policy require an approved certificate/password migration before Windows-side recovery rehearsal.

### 9. Backup artifact permissions

Encrypted SQLite backups and recovery bundles now receive owner-only permissions on Unix (`0600`). The server-side rehearsal produced a private bundle successfully. Windows does not expose Unix mode bits, so storage ACL review remains part of deployment review.

### 10. Remote deployment and provider matrix remain open

The Ubuntu container was previously healthy, but the latest extension build and final server image must still be validated together on staging. Microsoft and PSN need repeated tests with authorized disposable accounts, including registration, sign-in, assignment removal, disable/re-enable and employee suspension.

### 11. Licensing and production readiness

The Bitwarden client checkout is GPLv3 unless a path states otherwise; commercial Bitwarden-license modules and branding require separate legal review. No production distribution, public exposure or employee rollout is approved yet.

## Recommended next steps

1. Reload the latest extension build and reconnect the employee company session.
2. Confirm the server reports external mode and central signing remains disabled.
3. Run a clean Microsoft registration/sign-in test with one disposable account.
4. Run the same clean PSN test.
5. Test CEO disable, re-enable, unassignment and employee suspension from fresh provider sessions.
6. Run the HTTP/container suite from a Docker-enabled environment; the Windows verifier remains blocked when Docker Desktop's daemon is unavailable.
7. Complete security, licensing and provider-compatibility review before production use.

## Security conclusion

The implemented architecture is safer and more provider-compatible than the experimental central signer because the established Bitwarden authenticator remains responsible for cryptography and WebAuthn. SPR provides useful company authorization and visibility, but it is not a replacement for provider account administration or centralized private-key custody.

