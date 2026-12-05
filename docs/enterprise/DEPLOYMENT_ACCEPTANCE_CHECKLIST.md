# SPR Enterprise — Employee Deployment Acceptance Checklist

Use this checklist for private staging and each future release candidate. Mark an item only with observed evidence; do not infer provider registration from an SPR pending record.

## Server and custody

- [ ] Ubuntu service reports healthy with zero unexpected restarts.
- [ ] HTTPS hostname and certificate chain are trusted without bypassing validation.
- [ ] `SPRE_ENABLE_MANAGED_CREDENTIALS` is intentionally enabled only for the approved staging window.
- [ ] `SPRE_ENABLE_CENTRAL_AUTHENTICATOR=false` is verified.
- [ ] `/data` and `/keys` persist across ordinary container replacement.
- [ ] Encrypted backup is present in the restricted backup directory.
- [ ] Isolated restore has passed SQLite integrity and key-ring/public-key checks.
- [ ] Off-host encrypted backup copy and restore owner are documented.

## Extension and policy

- [ ] Latest reviewed Chrome build hash is recorded.
- [ ] Only the approved extension is enabled in the test profile.
- [ ] `spreManagedMode=true` and the exact `spreServerOrigin` appear in `chrome://policy`.
- [ ] Company extension connection is approved and the **My account** tab remains open.
- [ ] Native Bitwarden user confirmation and provider user verification remain enabled.

## Provider workflow

- [ ] Microsoft registration appears on Microsoft's security page.
- [ ] PlayStation registration appears on Sony's security page.
- [ ] SPR metadata appears only after provider confirmation.
- [ ] Exact account preselection is correct for both providers.
- [ ] Normal provider authentication succeeds for both providers.
- [ ] Ambiguous account selection falls back safely to an explicit user choice.

## Employee controls

- [ ] Employee temporary password is changed and Windows Hello is enrolled.
- [ ] Employee device is enrolled and approved by the CEO.
- [ ] Assignment removal blocks a fresh operation.
- [ ] Assignment restoration permits a fresh operation.
- [ ] Employee suspension blocks new operations.
- [ ] Employee reactivation restores access after required reconnection.
- [ ] Device revocation invalidates the bound session.
- [ ] Browser restart requires safe reconnection without bypassing expiry.
- [ ] SPR service unavailability fails closed.

## Release gates

- [ ] Synthetic concurrency results are recorded for 5, 10, 25, 50 and 100 employees.
- [ ] Ubuntu service-container metrics are collected for the release candidate.
- [ ] Controlled rollback rehearsal is complete.
- [ ] Windows certificate-key ACL/keystore review is complete or Windows hosting is excluded.
- [ ] Independent WebAuthn/cryptographic review is complete.
- [ ] Bitwarden licensing, branding and employee-distribution review is complete.
- [ ] Production approval is recorded by the owner.
