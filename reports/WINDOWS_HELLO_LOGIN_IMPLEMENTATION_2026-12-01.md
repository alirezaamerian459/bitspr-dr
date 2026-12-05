# Windows Hello employee login implementation

## Implemented

- HTTPS staging now defaults to `SPRE_LOGIN_METHOD=windows-hello`; employees use their password followed by native Windows Hello WebAuthn verification.
- Login challenges are short-lived, single-use and protocol-separated from TOTP tickets. Exact staging HTTPS origin/RP ID, user verification, credential ownership and signature counters are checked by the existing Fido2NetLib verifier.
- Login enrollment requests a platform authenticator, so the browser selects Windows Hello rather than a roaming/security-key credential.
- The first administrator device is auto-approved only when the organization has no approved device. Employee enrollment is pending until CEO approval; pending enrollment can finish account login but cannot authorize managed passkey operations.
- Windows Hello device revocation invalidates sessions bound to that device. Resetting a suspended employee revokes sessions/devices and requires re-enrollment.
- Added migration `20261201120000_AddWindowsHelloLogin` for WebAuthn login challenge metadata.
- Staging UI no longer presents TOTP/recovery-code instructions or a recovery-code button. Legacy TOTP endpoints remain only for explicit loopback compatibility tests.

## Verification

- `dotnet build enterprise/src/Spre.Api/Spre.Api.csproj --no-restore` — passed, 0 warnings/errors.
- Device checks — passed, 26 assertions, including synthetic Windows Hello enrollment, UV rejection, repeat assertion, verified session creation and five-attempt ticket lockout.
- Migration checks — passed, 6 assertions, including the Windows Hello migration (the current schema now has 9 migrations after the public-vault metadata migration).
- HTTP loopback compatibility checks — passed, 15 assertions using an explicit TOTP test override.
- Dashboard Node tests — passed, 8 tests; JavaScript syntax check passed.
- HTTPS Windows test harness could not complete in this environment because Windows Schannel reported `No credentials are available in the security package` while connecting to the synthetic self-signed endpoint. This is a harness limitation; the Ubuntu HTTPS/container check remains required before staging rollout.

## Remaining gates

- Build and deploy the matching image to Ubuntu staging and apply the migration on a backup-protected copy.
- Supervise Windows Hello registration/repeat login for CEO and employee profiles, approval/revocation and browser restart.
- Run the existing Linux HTTPS/container suite and provider compatibility checks with authorized disposable accounts.
- Complete independent WebAuthn/security and licensing review. Keep production rollout blocked until those gates pass.
