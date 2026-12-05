# SPR Enterprise — Staging Employee Deployment Guide

Status: prepared for private staging only. Do not distribute to production employees until the release gates in `reports/RELEASE_READINESS.md` are closed.

## Operating boundary

SPR runs on the private Ubuntu host over the approved HTTPS/VPN endpoint. Bitwarden remains the native passkey authenticator and retains the encrypted vault private key. SPR stores company ownership metadata, assignments, policy, sessions and audit records; it does not provide exclusive private-key custody.

Company mode fails closed when the approved device session, employee permission, website rule or SPR service is unavailable. A disabled SPR record does not delete the provider passkey or terminate an already-established provider session.

## CEO preparation

1. Confirm the Ubuntu service is healthy and `SPRE_ENABLE_CENTRAL_AUTHENTICATOR=false`.
2. Keep the endpoint private-LAN/VPN only and verify the browser-trusted HTTPS certificate.
3. Create the employee in the CEO dashboard with a temporary password.
4. Give the temporary password through an approved private channel. Never place it in source code, tickets or chat.
5. Require the employee to change the temporary password and enroll Windows Hello. Do not issue or display a TOTP secret for HTTPS staging.
6. Have the employee enroll a native company authenticator. Approve it only after verifying user presence/verification and the non-syncable device policy.
7. Have the employee connect the extension from **My account** and keep the company tab open for approvals.
8. Add only the exact provider RP ID and HTTPS origin required by the authorized account.
9. Register provider passkeys through the native Bitwarden flow. Confirm the provider lists the credential before treating the SPR metadata record as active.
10. Assign the external metadata record to the employee and verify the account label and website match exactly.

## Employee onboarding

1. Use the approved staging Chrome profile and no duplicate Bitwarden extension.
2. Download the reviewed ZIP from the private SPR HTTPS `/downloads/` path, verify its SHA-256 sidecar, extract it, and use **chrome://extensions → Developer mode → Load unpacked**. Confirm that the displayed extension ID matches the stable ID in the `.id` sidecar. Until signing and distribution review are complete, this remains a staging-only package.
3. Connect to the company endpoint and sign in with the employee account.
4. Complete password change, Windows Hello enrollment and approved-device binding.
5. Keep the SPR **My account** tab open while using company mode.
6. For a provider sign-in, enter the account email first and choose the provider's passkey option.
7. Confirm the exact eligible passkey is preselected. Complete normal Bitwarden user confirmation and provider user verification.
8. If the account is ambiguous, use the explicit choice flow. Never approve an unexpected RP ID, origin or account label.

## CEO administration

- **Disable/quarantine:** blocks future SPR-authorized operations for the record. It does not remove the provider credential.
- **Assignment removal:** removes the employee's eligibility while preserving the company metadata record for reassignment.
- **Suspend employee:** revokes company sessions and denies new operations. Provider sessions and provider-side passkeys require separate provider workflows.
- **Revoke device:** invalidates sessions bound to that device; the employee must enroll and be approved again.
- **Restore access:** reactivate the employee, approve a device if needed, restore the assignment and verify a fresh sign-in.
- **Delete:** follow the retention and alternative-access confirmation workflow. Deleting SPR metadata does not delete provider records or encrypted Bitwarden vault copies.

Review the CEO activity log after every administrative change. Record only redacted outcome codes and stable internal IDs.

## Offboarding

1. Suspend the employee immediately.
2. Revoke all employee sessions and approved devices.
3. Remove or transfer SPR assignments.
4. Disable/quarantine the relevant metadata records.
5. Remove the employee from the supported Bitwarden organization/collection through the approved organization workflow.
6. Separately remove provider passkeys and terminate provider sessions using Microsoft/PSN-supported account controls where required.
7. Reconcile cached/offline vault copies, recovery material and backup retention under the security policy.
8. Preserve the audit record; do not physically delete evidence as an offboarding shortcut.

## Troubleshooting

| Symptom | Safe action |
|---|---|
| Server unavailable | Check HTTPS/health and network access. Do not bypass certificate validation. Company mode must fail closed. |
| Session expired or device not approved | Reauthenticate, reconnect the company tab and use an approved device. |
| Website policy denied | Verify the exact RP ID and origin from the provider request; do not broaden the rule. |
| Account mismatch | Re-enter the provider email and choose the exact eligible account. Do not rely on a broad domain match. |
| Provider does not list a new passkey | Treat registration as incomplete; do not label the SPR record provider-confirmed. |
| Provider sign-in fails after SPR disable | Re-enable the authorized metadata only after confirming assignment and device state. Remember that provider credentials are separate. |
| Duplicate extension or stale connection | Disable the duplicate extension, reload the reviewed build, refresh the company/provider tabs and reconnect. |
| 401 or permission denied | Check employee state, assignment, Windows Hello device and approved-device state in the CEO panel. Never share passwords, PINs or recovery codes. |

## Updates and rollback

1. Create and verify an encrypted custody backup before an update.
2. Record the current image digest, migration state and Git release checkpoint.
3. Test the new extension/server pair in isolated staging with central signing disabled.
4. Verify health, Windows Hello, employee authorization, metadata synchronization and native provider sign-in.
5. For a failed code-only update, restore the previous compatible image. For schema or key-ring changes, restore the complete custody bundle into an isolated location and reconcile access before switching authority.
6. Never delete the SQLite volume, key ring, protection certificate or backup copies as a rollback shortcut.

## Support information to collect

Provide only: timestamp, redacted provider name, operation type, diagnostic code, whether the provider listed the credential, and whether the CEO dashboard record changed. Never provide passwords, PINs, recovery codes, tokens, private keys, cookies, challenges or raw WebAuthn responses.
