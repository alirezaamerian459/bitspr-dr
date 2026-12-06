# SPR Enterprise — CEO Master Vault and Native Passkey Transfer Acceptance

Date: 2026-12-06  
Status: **PROOF-OF-CONCEPT BLOCKED; NOT READY FOR DEPLOYMENT**

## Executive result

The working SPR application, customized Bitwarden extension, native Bitwarden authenticator and Ubuntu deployment remain preserved. The current implementation provides CEO/employee identity management, assignments, Public Vault metadata and a non-secret bridge to native Bitwarden organization-cipher observations.

The requested acceptance target is higher: the CEO and authorized employees must receive **usable native credentials**, and copied credentials must authenticate through the original Bitwarden authenticator. That target has not yet been proven with a destination account. Therefore no operation is marked as a completed credential transfer, and no deployment is authorized.

The safest supported direction is a user-authorized, password-protected Bitwarden export/import proof of concept. A continuously synchronized organization vault is a separate architecture and is not introduced here.

## 1. Final architecture under evaluation

### CEO Master Vault

SPR remains the administrative control plane for:

- CEO and employee identities.
- Permissions, assignments and Public Vault visibility.
- Transfer intent, status and audit records.
- Device approval, session management and revocation of SPR access.

Bitwarden remains the credential plane. Its native client owns vault unlocking, encryption, FIDO2 credential storage, user confirmation, WebAuthn validation and provider-facing signing.

SPR must never receive or persist:

- Employee master passwords.
- Export passwords.
- Decrypted export files.
- Private keys, vault keys or raw WebAuthn responses.
- Provider tokens or recovery codes.

The CEO can only use a credential after an authorized Bitwarden operation has made a native encrypted item available in the CEO’s own vault. Being an SPR administrator does not automatically decrypt an employee’s private vault.

### Employee vaults

Employees remain independent Bitwarden users. Their access is limited by native vault availability plus SPR assignment and permission checks. Employees do not receive unrestricted access to another employee’s private vault or the CEO’s vault.

If a credential is copied, the source employee may retain the original. The destination receives a separate native vault item. This is not exclusive private-key custody.

### Public Vault

The current Public Vault interface and authorization rules remain in place. For this architecture, Public Vault access means that the CEO authorizes distribution of a native encrypted credential copy to eligible employee vaults. It must not be described as one synchronized organization cipher unless a supported organization backend is actually used.

## 2. Bitwarden functionality reused

Source inspection of the pinned client confirms reusable native paths for:

| Capability | Result |
| --- | --- |
| FIDO2 credential export model | Includes credential ID, RP ID, user data, counters and key material inside the encrypted export path. |
| Password-protected export | Supported by the native vault-export services. |
| Password-protected import | Decrypts locally and invokes the normal Bitwarden importer. |
| Destination vault encryption | Imported data is re-encrypted by the destination vault. |
| Native authenticator | Remains responsible for user verification, vault access, counters and WebAuthn signing. |
| Organization export/collections | Available only with a legally approved organization backend and synchronized organization keys. |

The project rejects plain JSON export, custom cryptography, raw-key endpoints, central signing and covert vault access.

## 3. Acceptance matrix

| Requirement | Status | Evidence / blocker |
| --- | --- | --- |
| Existing SPR workflow preserved | **PASSED** | No working authenticator, resolver, UI or Ubuntu deployment was redesigned for this assessment. |
| Original Bitwarden authenticator unchanged | **PASSED** | Native Bitwarden remains the only provider-facing credential implementation. |
| CEO can view company metadata | **PASSED** | Existing CEO dashboard and assignment inventory. |
| CEO can use every employee credential automatically | **BLOCKED** | Requires an authorized native vault copy or organization cipher in the CEO vault; metadata alone is insufficient. |
| Employee vault isolation | **PASSED for SPR controls** | Server-side permissions and assignments remain enforced; native cached copies remain a separate limitation. |
| Individual passkey copy | **BLOCKED** | Native password-protected export/import is source-validated but live destination authentication was not completed. |
| Full employee-vault copy | **NOT TESTED** | Requires scoped company-only export, destination preservation and duplicate testing. |
| Public Vault metadata and authorization | **IMPLEMENTED** | Existing interface and non-secret native-binding bridge. |
| Public Vault actual usable credential access | **BLOCKED** | Must be demonstrated by native encrypted copy/import and destination authentication. |
| Original credential retention | **POSSIBLE** | Copy workflow leaves the source item, subject to provider counter/clone behavior. |
| Duplicate prevention and safe retry | **PARTIAL** | SPR metadata deduplication exists; destination Bitwarden import behavior still requires live proof. |
| Provider-confirmed destination authentication | **NOT TESTED** | Needs two authorized accounts and a controlled relying party or approved disposable Microsoft/PSN test. |
| No additional server | **SUPPORTED for one-off copies** | Native export/import is client-mediated. Ongoing organization sharing would require a separate backend. |
| No subscription fee | **SUPPORTED for one-off copies, subject to licensing** | Organization features may have separate licensing/service requirements. |
| Production deployment | **BLOCKED** | Live proof, security review, licensing review and rollback acceptance remain open. |

## 4. Required proof of concept

Use two disposable, company-controlled Bitwarden accounts and separate browser profiles. Use a controlled relying party or an explicitly authorized provider test account.

1. Register a source passkey with the original Bitwarden authenticator.
2. Confirm source authentication and provider registration.
3. Export only the authorized test item using a password-protected encrypted export.
4. Deliver the encrypted file and export password through separate private channels. Do not send either to SPR or chat.
5. Import into the destination account using the native Bitwarden importer.
6. Confirm the destination vault contains the native FIDO2 item and that existing destination items remain intact.
7. Authenticate from the destination through the original Bitwarden authenticator.
8. Authenticate again from the source account.
9. Repeat the destination authentication to observe provider signature-counter behavior.
10. Record only non-secret transfer IDs, status, timestamps, scope and verification results in SPR.
11. Repeat with selected items and then with a synthetic company-only inventory for full-vault transfer.
12. Place a verified destination copy in the Public Vault assignment set and test authorized and unauthorized employee access.

The feature must remain blocked if step 7 fails. Import success alone is not acceptance.

## 5. Security and ownership limitations

- A copied passkey may be recognized by a provider as a cloned credential because independent vault copies can maintain separate signature counters.
- SPR can revoke its own assignment, device approval and session, but cannot erase an already imported local Bitwarden copy.
- SPR cannot terminate an existing Microsoft/PlayStation session or revoke a provider credential through metadata alone.
- Employees may retain usable copies after an authorized transfer. The CEO therefore does not have exclusive cryptographic custody.
- Existing provider account controls remain the authority for provider-side credential deletion or revocation.
- Encrypted export files and export passwords are sensitive and must be deleted after verified import according to an approved handling procedure.

## 6. Existing functionality regression status

The following previously validated behavior remains preserved:

- Automatic exact passkey resolver behavior on supported Microsoft and PlayStation flows.
- Native Bitwarden passkey creation and authentication.
- CEO and employee account management.
- Employee permission and assignment checks.
- Device approval and Windows Hello verification on supported employee devices.
- Ubuntu/Docker/SQLite/.NET staging architecture.
- No central SPR signer and no raw private-key storage in SPR.

A separate employee laptop running Windows 10 version 1809 was blocked during Windows Hello enrollment because Chrome selected Google Password Manager and Windows Update was disabled with error 1058. That is a device compatibility issue and is not evidence of regression in the working SPR deployment.

## 7. Development and deployment decision

No new transfer engine or vault-decryption endpoint should be added. The next implementation should be a narrow administrative transfer workflow around the already-supported native export/import operation, recording only non-secret intent and verification metadata.

Do not modify the running deployment until the two-account proof of concept succeeds, security and licensing reviews pass, and the owner explicitly approves release. A release must include a full backup, a tested rollback and post-deployment verification.

## 8. Current remaining milestones

1. Complete the live two-account encrypted export/import proof.
2. Verify destination provider authentication and source continued usability.
3. Test selected and full company-only vault copies without overwriting destination items.
4. Test Public Vault distribution and unauthorized-access denial.
5. Implement only the approved transfer-status/audit adapter.
6. Run the full regression, backup/recovery and security suites.
7. Complete licensing and distribution review.
8. Obtain explicit owner approval before deployment.

## Final status

**PROTECT:** working SPR preserved.  
**PROVE:** native transfer source path validated; live destination proof outstanding.  
**DEVELOP:** transfer integration not yet authorized for runtime deployment.  
**TEST:** existing SPR tests remain valid; new transfer acceptance is blocked.  
**VERIFY:** security, provider and licensing gates remain open.  
**APPROVE:** not yet requested for release.  
**DEPLOY:** blocked.

## 9. Implementation update — 2026-12-06

The safe coordination portion of the requested feature is now implemented on the working branch. It does not replace the Bitwarden authenticator and it does not attempt to automate or decrypt an export.

### Implemented

- Added `CredentialTransferService` for administrator-authorized native copy preparation, listing, inspection and cancellation.
- Added transfer kinds for individual copy, selected copy, full employee-vault copy and Public Vault distribution.
- Copy preparation creates non-secret transfer/item records and leaves the source assignment in place.
- Public Vault distribution requires the credential to already be marked public through the existing CEO control; preparing a transfer never silently changes visibility.
- Added per-employee opaque native-cipher observations (`ExternalVaultCopyBindings`). No export file, vault key, private key or provider response is accepted.
- A destination item is marked verified only after the existing native Bitwarden observation path reports the destination organization cipher. The destination assignment is added only at that point for non-public copies.
- Public credentials with an active transfer now require a verified per-employee native observation before non-assigned employees can use them. Existing public records without a transfer remain backward-compatible.
- Added the EF Core migration `20261206072509_AddNativeCredentialTransfers` and updated the model snapshot.
- Added synthetic application assertions for source retention, pending destination access, Public Vault per-employee pending items and cancellation.

### Verification executed

Using the repository-pinned `.local/dotnet10` SDK:

- `dotnet build enterprise/src/Spre.Api/Spre.Api.csproj --no-restore` — passed, 0 warnings/errors.
- `dotnet run --project enterprise/test/Spre.Application.Checks/Spre.Application.Checks.csproj --no-restore` — passed, 73 assertions.
- `dotnet run --project enterprise/test/Spre.Managed.Checks/Spre.Managed.Checks.csproj --no-restore` — passed, 30 assertions.
- `dotnet run --project enterprise/test/Spre.Migrations.Checks/Spre.Migrations.Checks.csproj --no-restore` — passed, 6 assertions, including the new migration chain.
- Existing domain, persistence, MFA, device, lifecycle and backup/recovery checks passed during the verification run.
- Dashboard Node tests passed: 8/8.
- The Windows HTTPS integration harness did not reach API readiness in this run; the plain HTTP harness passed (15 assertions). The staging/Ubuntu deployment was not modified by this change, so this remains an environment verification blocker rather than a claimed product result.

### Still required before calling the feature complete

- Owner-supervised two-account password-protected Bitwarden export/import using disposable company-controlled credentials.
- Destination native observation and provider authentication, followed by source re-authentication.
- Full-vault and Public Vault tests on separate employee devices, including unauthorized and revoked-access cases.
- Independent security and licensing review of the Bitwarden distribution/export path.
- Staging deployment of the matching server migration and a rollback rehearsal after explicit owner approval.

The implementation therefore provides the management and verification boundary, but the live destination credential proof remains open. No production rollout is implied by this checkpoint.

## 10. Controlled synthetic verification

The managed test suite now includes a complete pending-transfer authorization proof using a synthetic relying party and synthetic authenticator. It verified that:

- pending destination access is denied;
- an approved native observation completes the transfer;
- destination authorization succeeds afterward;
- source authorization remains intact; and
- an unassigned employee remains denied.

The suite passed 35 managed assertions. This is an SPR authorization result only. It is not evidence that Microsoft, PlayStation or another provider accepts a copied credential.

## 11. Live proof blocker

The live two-account Bitwarden export/import proof was not run because no disposable source and destination browser profiles were available. The available computer showed only one generic Chrome New Tab window. The personal profile was not accessed, and no personal vault was used for testing.

