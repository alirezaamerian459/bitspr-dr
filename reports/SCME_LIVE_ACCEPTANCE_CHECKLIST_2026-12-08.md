# SCME isolated live-acceptance checklist

Date prepared: 2026-12-08  
Scope: one supervised staging session for native credential transfer

## Safety boundary

- Use only disposable, company-controlled Bitwarden and Microsoft/PlayStation accounts.
- Use a separate Chrome profile (or a separate test Windows account), never the personal profile.
- Do not paste passwords, recovery codes, vault keys, export files or provider tokens into chat,
  logs or test reports.
- Do not restart, migrate or reconfigure the running Ubuntu/SPR deployment.
- Enable `SPRE_ENABLE_NATIVE_COPY=true` only in an isolated staging instance after a backup.
- Keep production native-copy mode disabled.

## Test materials already prepared

- Extension package: `../.local/extension-release/spr-bitwarden-extension-test-ready.zip`
- SHA-256: `82f7d61daa0196ab6ffd4ae53d443b098390ea9c26031f9d85f7c6250eb8cbde`
- Extension ID: `opbbcfbokiadipbagjhabnmhonholapi`
- Matching Chrome policy: `../.local/managed-policy-stable/spre-chrome-policy.reg`
- Linux/Chrome policy JSON: `../.local/managed-policy-stable/spre-chrome-policy.json`
- Staging trust certificate: `../.local/spre-root-ca.crt`

The policy must target the exact extension ID above. Extract the ZIP to a test-only directory and
use Chrome's **Load unpacked** on the extracted directory. Do not build anything on the employee
or test machine.

## One consolidated live session

### A. Prepare the isolated clients

1. Create one separate Chrome profile for the test session.
2. Install the staging root certificate using the approved operating-system trust procedure.
3. Import the matching managed Chrome policy as administrator, then restart Chrome.
4. Load the extracted test-ready extension and confirm its ID is
   `opbbcfbokiadipbagjhabnmhonholapi`.
5. Sign in to the CEO SPR account and complete its normal Windows Hello/MFA/device approval.
6. Create or select two disposable Bitwarden accounts: `source` and `destination`.
7. Sign in to both accounts in the same test extension profile and unlock both vaults normally.
8. Enroll both Bitwarden account identities in SPR; approve them from the CEO dashboard.

Record only non-secret IDs, labels and pass/fail results.

### B. Individual transfer and destination authentication

1. Create one disposable Microsoft passkey and one disposable PlayStation passkey using the
   original Bitwarden authenticator.
2. Confirm each provider lists the passkey before transfer.
3. Confirm the corresponding source cipher and provider credential are visible in the source vault.
4. In SPR, use the existing **Transfer** button for one credential at a time.
5. Confirm the destination cipher is created through native Bitwarden services.
6. Start a fresh provider sign-in and confirm the destination account authenticates.
7. Re-authenticate with the source account and confirm the original still works.
8. Repeat the same test for the other provider.

### C. CEO Master Vault

1. Observe the employee-created company binding in the CEO dashboard.
2. Confirm a pending CEO-copy request is created; a pending row alone is not success.
3. Use the Transfer action with the CEO as destination while both vaults are unlocked.
4. Confirm the CEO destination cipher exists.
5. Authenticate to the provider from a fresh CEO session.

### D. Full inventory transfer

1. Add two more disposable managed passkeys to the source vault.
2. Start **All managed passkeys** transfer to the destination.
3. Confirm only managed FIDO2 items are copied; passwords, TOTP seeds, notes and attachments are
   excluded.
4. Confirm every copied credential authenticates from the destination.
5. Repeat the transfer and confirm no duplicate destination ciphers are created.

### E. Public Vault distribution

1. Mark one verified company credential public in SPR.
2. Confirm the source employee is not prepared as a same-account destination.
3. Distribute to one authorized employee and confirm native destination availability.
4. Authenticate from that employee's fresh provider session.
5. Confirm an unauthorized or suspended employee is denied.
6. Remove public access and confirm future SPR authorization is denied. Record that this does not
   revoke an already-issued Microsoft/PlayStation credential or terminate an existing provider
   session.

### F. Failure and recovery checks

Run each check on a disposable credential:

- lock the source vault before authorization;
- lock the destination vault before the native write;
- interrupt the browser after authorization but before completion;
- expire or revoke the account binding;
- repeat an already completed transfer;
- restart Chrome and reconnect the extension;
- temporarily make the staging server unavailable.

Expected result: no unauthorized copy, no source change, no false verified status, an auditable
pending/failed state, and a safe exact retry after the normal vault/session requirements are restored.

## Evidence to capture

For every test, record only:

| Field | Value |
| --- | --- |
| Test ID | e.g. `IND-MS-01` |
| Provider | Microsoft or PlayStation |
| Source/destination labels | Non-secret labels only |
| Result | PASSED / FAILED / BLOCKED |
| SPR transfer state | AwaitingImport / PartiallyVerified / Verified / Failed |
| Provider confirmation | Yes / No |
| Source still works | Yes / No |
| Notes | No secrets or raw WebAuthn data |

## Release gate

Do not deploy after this checklist alone. Production remains blocked until:

1. All applicable live tests pass.
2. Independent security review is complete.
3. Bitwarden licensing and distribution review is complete.
4. Encrypted backup and rollback rehearsal pass.
5. The owner explicitly approves deployment.
