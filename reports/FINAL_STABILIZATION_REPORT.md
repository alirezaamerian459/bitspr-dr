# SPR Enterprise — Final Stabilization Report

Date: 2026-12-01
Scope: P0 stabilization, local verification, and authorized Ubuntu staging deployment.

## Outcome

The native Bitwarden authenticator path is preserved. The P0 recovery failure is fixed and the recovery suite passes repeatedly. The Ubuntu staging service was rebuilt and is healthy as `spre-local:staging-20261201-r3` with external-vault metadata mode enabled and experimental central signing disabled.

Production rollout remains blocked because provider compatibility, independent security review, licensing review, and the full container HTTP suite have not all passed.

## P0 diagnosis and fix

### Confirmed root cause

`Spre.Recovery.Checks` generated a certificate PFX password from 32 random bytes encoded as base64. On Windows, the platform PFX importer can reject long or punctuation-containing passwords while using ephemeral key storage and report the misleading `CryptographicException: The system cannot find the file specified.` The failure occurred before protected database assets could be verified, at `asset_verification`.

This was a recovery-fixture/platform-compatibility defect, not a bypass in Data Protection or WebAuthn verification.

### Changes

- `enterprise/tools/Spre.Backup/RecoveryBundleTool.cs`
  - Validates Windows protection-certificate passwords before import.
  - Rejects values longer than 32 characters or containing non-ASCII-alphanumeric characters with a clear `InvalidDataException`.
  - Uses `MachineKeySet` on Windows and `EphemeralKeySet` on Ubuntu/Linux for the certificate import.
  - Keeps certificate private-key presence, Data Protection unprotect, MFA unprotect, and protected-key/public-key matching checks intact.
- `enterprise/test/Spre.Recovery.Checks/Program.cs`
  - Uses a portable 32-character hexadecimal synthetic certificate password.
  - Uses Windows-compatible key storage when loading the restored certificate.
- `enterprise/deploy/README.md`
  - Documents the portable protection-certificate password requirement and the need for an approved migration if an existing password is incompatible.
- `enterprise/test/smoke-api.ps1`
  - Uses Windows PowerShell-compatible random-secret generation and basic HTTP parsing.
- `enterprise/src/Spre.Api/Program.cs`
  - Uses a machine-backed certificate key on Windows for Data Protection and TLS instead of an ephemeral key that can fail in non-interactive processes; Linux keeps ephemeral certificate loading.
- `enterprise/tools/Spre.Backup/Program.cs`
  - Creates encrypted SQLite backups with owner-only permissions on Unix.
- `enterprise/test/Spre.Backup.Checks/Program.cs`
  - Verifies private backup permissions on Unix while retaining the Windows assertion count.
- `enterprise/test/Spre.Http.Checks/Program.cs`
  - Uses portable synthetic PFX passwords, separate TLS/protection certificates, and bounded readiness timeouts.

No private keys, passwords, raw WebAuthn responses, challenges, tokens, or account inventories were added to source or logs.

## Verification results

### Enterprise suites

All of the following passed with the local .NET 10 SDK and synthetic data:

| Suite | Result |
| --- | ---: |
| Domain | 12 assertions |
| Persistence | 4 constraints |
| Migrations | 6 assertions |
| Application | 57 assertions |
| MFA | 31 assertions |
| Device | 15 assertions |
| Managed credentials | 30 assertions |
| Lifecycle | 14 assertions |
| Backup | 9 assertions |
| Recovery | 9 assertions |

Recovery passed in three consecutive runs after the fix. The wrong-passphrase case still fails closed; its expected authentication-tag failure is handled by the test.

Additional checks:

- SPR API build: passed, 0 warnings and 0 errors.
- Dashboard Node tests: 8/8 passed.
- Dashboard JavaScript syntax check: passed.
- Windows PowerShell API smoke test: passed after the compatibility fixes.
- Loopback HTTP/MFA checks: 15 assertions passed with the local .NET 10 SDK.
- Linux HTTPS/MFA staging checks: 24 assertions passed inside a .NET 10 SDK container on Ubuntu, with central signing disabled and external metadata mode active.
- Synthetic WebAuthn proof: 8/8 passed; this does not establish provider compatibility or trusted physical user presence.
- Smart resolver tests: 5/5 passed.
- Managed FIDO2 service tests: 14/14 passed.
- Chrome MV3 production build: passed. Existing Webpack/TypeScript unused-entry warnings remain; no build error occurred.

### Container HTTP suite

The loopback HTTP/MFA path passed 15 assertions. The same HTTPS/MFA harness passed 24 assertions inside a Linux .NET 10 SDK container on the authorized Ubuntu host, including external-vault status, device binding, RP rule, metadata registration and metadata authorization. The Windows self-signed HTTPS harness still cannot complete its startup path while importing its synthetic TLS certificate; this workstation-only limitation does not invalidate the Linux result. The full `verify.ps1` wrapper still needs a Docker-enabled Windows daemon if it is to be run unchanged.

## Ubuntu staging deployment

The supplied ED25519 host key was verified against the registered key file before SSH use. The staging host reported:

- Ubuntu host `slave-03`, kernel 7.0.0-44-generic.
- Docker Engine 29.10.1 and Compose v5.8.1.
- `spre-stage4-spre-1`: running and healthy with zero restarts.
- Published endpoint: `192.168.8.151:8443`.
- Image: `spre-local:staging-20261201-r3`.
- `SPRE_ENABLE_MANAGED_CREDENTIALS=true`.
- `SPRE_ENABLE_CENTRAL_AUTHENTICATOR=false`.
- Public origin: `https://slave-03.tail71f6ba.ts.net:8443`.

The TLS chain was verified from Windows with OpenSSL against `.local/spre-root-ca.crt`. The container's own certificate-pinned health check returned success. The prior image `spre-local:staging-20261128` was retained as the rollback image. An encrypted Ubuntu recovery bundle was created from the deployed image and verified as owner-only (`mode 600`, owner `1654:1654`).

## Native authenticator and management behavior

The standard Bitwarden authenticator remains responsible for passkey creation, assertion, vault encryption, private-key custody, RP/origin validation, user verification, user presence, and provider-facing signing. SPR records only ownership/assignment metadata in external mode.

CEO controls still apply to SPR authorization: assignment, disable/quarantine/delete, employee suspension, device/session state, RP/origin rules, and audit records. Disabling or deleting SPR metadata does not delete the provider passkey or terminate an existing Microsoft/PSN session. Provider-side revocation remains a separate provider workflow.

Exact-account resolver behavior remains unchanged: one exact eligible account can be preselected, while missing or ambiguous hints require the normal Bitwarden choice. Preselection is not clickless approval.

## Provider test status

The automated suites use synthetic relying parties and do not claim Microsoft or PSN compatibility. Earlier owner-supervised testing demonstrated native provider-facing operation and metadata capture, but the final stabilization run did not independently repeat disposable Microsoft and PSN registration/authentication. Those live tests remain required:

1. Clean profile and disposable Microsoft account: native registration, provider-side appearance, sign-in, metadata, disable/re-enable, assignment removal/restoration.
2. Clean profile and disposable PSN account: the same matrix.
3. Repeat after employee suspension, session expiration, approved-device revocation, browser restart, reconnect, and temporary server unavailability.
4. Record provider-side credential removal separately from SPR authorization blocking.

## Organizational vault feasibility and custody limits

Bitwarden organizations and collections remain the most maintainable way to provide employee identities, assignments, synchronization, and administrator visibility, subject to the selected Bitwarden license and self-hosting terms. They do not give SPR server-side custody of native passkey private keys, and removing an employee cannot be represented as universal provider credential revocation. Existing provider sessions, copied credentials, offline caches, and provider recovery methods require separate controls.

No architectural migration was performed during this stabilization sprint.

## Remaining defects and gates

- Full HTTPS/container verification is pending a Docker-enabled runner.
- Microsoft and PSN provider acceptance is not independently revalidated for this final build.
- Alias reconciliation remains open; the 1,000/5,000/10,000 synthetic inventory benchmark passed with bounded page p50 below 21 ms in the local run.
- Independent WebAuthn/cryptographic security review is outstanding.
- Bitwarden licensing, branding, distribution, and employee rollout review is outstanding.
- Isolated Ubuntu backup restoration completed under lockdown; certificate/password migration procedure still needs owner sign-off. Existing installations whose protection-certificate password exceeds 32 characters or contains non-ASCII-alphanumeric characters need an approved migration before Windows-side recovery.
- Production exposure remains disabled; staging is private-LAN/VPN only.

## Recommended next action

Run the HTTP and smoke checks on the Ubuntu staging host (or another Docker-enabled runner), then execute the authorized disposable Microsoft and PSN matrix with the rebuilt extension. Keep central signing disabled and production rollout blocked until the security, licensing, provider-compatibility, rollback, and recovery gates are independently approved.
