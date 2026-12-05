# CEO and employee guide

Use an approved HTTPS staging installation. The new central authenticator remains experimental until provider and security acceptance. It is separate from your personal Bitwarden account. Existing personal-vault SPR behavior remains available when company mode is not configured.

## CEO setup and onboarding

1. Sign in as the bootstrap `ceo` account using the privately provisioned password. On HTTPS staging, complete the Windows Hello enrollment with your Windows PIN, fingerprint or face. The first administrator device is approved during bootstrap; later devices require administrator approval.
2. Change the administrator username/password in My account; changing either ends active sessions. Maintain an independently protected second administrator/recovery arrangement. The final active administrator cannot be removed, suspended or demoted.
3. Employees → Add employee: set a unique username and a temporary password of 15–1024 characters. Deliver it privately. It expires after 24 hours and is never retrievable from the dashboard. Employees must choose a new password, then enroll Windows Hello; the CEO approves the pending device before managed operations are available.
4. Employees → Permissions controls registration/use explicitly. Restrictions override role and assignment grants. Employees → Security policies configures exact HTTPS origin/RP pairs only for accounts the company is entitled to manage. Do not infer permitted RP IDs from a marketing domain; validate the actual provider flow during supervised testing.
5. Each employee enrolls a native authenticator from My account. Review its owner and label, then approve it. Backup-eligible/syncable authenticators are refused for unique-device approval. A platform authenticator may be suitable if it supports verification and reports no backup eligibility; this must be checked on the actual device. Security keys may be required by the chosen platform.

## Employee daily use

1. Open the administrator-provisioned company HTTPS address and sign in with your own username/password and Windows Hello.
2. In My account, enroll Windows Hello if necessary, wait for administrator approval, then choose Verify this session. This uses the native browser authenticator; it is separate from a centrally held provider passkey.
3. Choose Connect company extension. The browser must have the reviewed build and administrator policy for this exact server. Keep the company tab open for approvals. Reconnect after browser restart; refreshing the portal loses its in-memory dashboard session and requires sign-in again.
4. On a permitted company-owned website, initiate passkey creation or sign-in. A unique exact account match is preselected; missing or ambiguous matches require a choice. The company tab shows the account, RP and origin, asks for approval, and requires your approved authenticator's PIN/biometric/verification. Automatic account selection does not remove this security step.
5. Complete the website's flow and verify its outcome. A local key record is not proof that the website saved the registration. Use a disposable account first and preserve another recovery method. Microsoft aliases are not assumed equivalent: use the recorded exact account identity or manually choose an eligible credential.

The extension holds no company private key and fails closed when the server/session/device is unavailable. Company-managed mode does not fall back to a personal-vault key. Existing local Bitwarden passkeys are not silently imported into central custody: register a new central key with the provider through its supported account flow.

## Manage access and credentials

Passkeys supports account/RP search and bounded pages. Vaults opens the selected employee's assigned records and the **Company public vault**. A CEO can put an active metadata record into the public vault; every active employee then receives the same metadata authorization scope. This does not copy a native Bitwarden private key: each employee must still have an eligible native Bitwarden credential for that provider account on the device where they sign in. Metadata-only records have no signing key. Protected central records are labelled with website registration unverified until the provider outcome is separately checked.

Administrators can change assignments, transfer one assignment, disable or quarantine a credential, and review activity. An expected-assignment conflict requires refreshing before retrying. Suspension/removal, device revocation and session revocation stop future company operations; completed provider sessions and other provider login/recovery methods are separate. Removing an employee preserves organization-owned credentials and creator history.

To delete a local credential, first disable/quarantine it, request deletion with alternative-access acknowledgement, wait seven days, then finalize with the account label and administrator password. Cancelling deletion leaves it disabled. Finalization removes the current protected key and assignments but retains a tombstone/audit. It does not remove the website's registered passkey or old encrypted backups.

## Recovery and errors

- HTTPS staging does not use TOTP or recovery-code prompts. Windows Hello challenges expire after two minutes and require user verification; five invalid WebAuthn attempts consume a ticket.
- If an employee loses Windows Hello access, suspend the employee first, then use **Reset Windows Hello** as an administrator. Assets remain; devices and sessions are revoked, and the employee must re-enroll before reactivation/use.
- A pending authenticator needs approval; a revoked one must be newly enrolled. A stolen session alone cannot complete a managed passkey operation without the approved authenticator proof.
- No eligible match: check assignment, permission, state, exact account hint, RP rule and actual provider registration. A broad picker above 100 eligible candidates fails safely; supply a usable account identity rather than accepting a truncated list.
- Server offline/session expired: reconnect only to the administrator-configured trusted server. Do not bypass certificate warnings or change the endpoint to an untrusted address.
- All administrator factors lost: use the privileged [isolated full-bundle restore procedure](../../enterprise/deploy/README.md), with a new temporary password, Windows Hello enrollment and security-state reconciliation. There is no employee secret-export or shared CEO-login workaround.

See [current implementation report](../../reports/enterprise-completion-run-2026-11-27.md) for remaining verification and operational limitations.
