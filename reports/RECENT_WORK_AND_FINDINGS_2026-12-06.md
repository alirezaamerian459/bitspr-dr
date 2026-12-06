# SPR Enterprise — Recent Work and Findings

Date: 2026-12-06  
Scope: Latest employee-onboarding, Windows Hello, Public Vault and credential-transfer work session

## Executive summary

The core SPR deployment and the native Bitwarden authenticator remain unchanged. The recent work isolated a problem to one employee laptop running Windows 10 version 1809. That device is too old for the Windows Hello/WebAuthn flow required by the current SPR login configuration, and Chrome selected Google Password Manager instead of Windows Hello.

This is an employee-device compatibility problem, not evidence that the working SPR resolver or Ubuntu service is broken.

The Public Vault and credential-transfer work also clarified an important boundary: the current SPR Public Vault bridge shares ownership metadata, assignments and policy observations. It does not copy or hold Bitwarden private keys. Actual shared passkey use still requires a supported native Bitwarden encrypted transfer or organization collection synchronization.

## Work completed in the latest session

### Employee onboarding and Windows Hello diagnosis

- Confirmed the employee enrollment flow:
  1. Employee signs in with the company account.
  2. Employee enrolls a native Windows Hello authenticator on the employee laptop.
  3. CEO approves the pending authenticator under **My account → Approved authenticators**.
  4. Employee refreshes/signs in again and selects **Verify this session**.
  5. Employee reconnects the company extension.
- Confirmed that the authenticator label, such as `ali-ts - laptop`, is display metadata only and does not affect cryptographic selection.
- Confirmed that CEO approval allows the device but does not automatically bind the employee’s current browser session; the employee must verify the session afterward.
- Confirmed that an earlier failed enrollment challenge must be abandoned and replaced with a fresh sign-in/enrollment ceremony.

### Chrome/Google Password Manager finding

- The employee’s browser displayed a dialog stating that the passkey would be saved to **Google Password Manager**.
- This was not a Windows Hello prompt and not a Bitwarden vault operation.
- Disabling Google Password Manager passkey-saving options resulted in Chrome reporting that passkeys were turned off; this did not enable Windows Hello.
- The SPR-managed Chrome policy controls the SPR extension connection and server origin. It does not select Chrome’s passkey storage provider.
- The employee should not create the company authenticator in Google Password Manager or use an ordinary USB flash drive as a substitute.

### Windows version and service diagnosis

- The affected laptop was confirmed to run Windows 10 version **1809**.
- Windows Hello/WebAuthn support required by the current SPR flow cannot be relied upon on that version.
- The employee account is an administrator account, and an elevated Command Prompt was confirmed with `net session` returning no entries.
- `sc.exe config wuauserv start= demand` returned **Access is denied**.
- `net start wuauserv` returned **System error 1058: the service cannot be started**.
- This confirms that Windows Update is disabled or protected by policy/service permissions. It is not the normal Windows activation error.
- No registry bypass, service ACL modification or insecure activation workaround was applied.

### Successful comparative testing

- Another employee successfully tested SPR on three PlayStation accounts and authenticated to all three.
- This supports the conclusion that the normal resolver, Bitwarden integration, server authorization and tested PSN workflow are functioning on supported employee environments.
- The failing Windows 10 1809 device remains an isolated compatibility blocker.

## Public Vault and passkey-transfer findings

### What is implemented

- SPR stores company ownership metadata, assignments, Public Vault visibility and opaque native Bitwarden organization/cipher references when the native client reports an observed binding.
- The original Bitwarden authenticator remains responsible for vault encryption, WebAuthn validation, private-key custody, user confirmation and provider-facing signing.
- Central SPR signing remains disabled.
- The dashboard distinguishes metadata-only records from records with an observed native organization binding.
- SPR access removal can block future SPR-authorized operations, but it does not erase an offline Bitwarden cache or revoke an existing Microsoft/PlayStation provider credential.

### What is not yet complete

- A metadata-only Public Vault record is not an actually usable shared passkey.
- Live two-account destination authentication after an encrypted passkey transfer has not been demonstrated.
- Full employee-vault transfer has not been accepted against a real controlled relying party.
- Ongoing shared Public Vault synchronization has not been proven because an isolated, approved Bitwarden organization backend and collection test setup are not available.
- No raw private key, decrypted JSON export or provider secret was copied into SPR.

### Supported transfer direction identified

The pinned Bitwarden client already contains a password-protected encrypted JSON export/import path that includes native FIDO2 fields. The proposed one-off proof of concept is:

1. Source employee exports only the authorized test item using Bitwarden’s password-protected export.
2. The encrypted file and export password are delivered through separate private channels and never sent to SPR.
3. Destination employee imports it with the native Bitwarden client.
4. The destination client re-encrypts the credential into its own vault.
5. Both source and destination authenticate against a controlled relying party.
6. SPR records only the non-secret transfer result and assignment metadata.

This is a credential copy/migration workflow, not a continuously synchronized Public Vault. Independent copies have separate local state and create revocation, counter and offboarding limitations.

## Verification status

| Area | Result | Evidence or limitation |
| --- | --- | --- |
| Existing SPR resolver | **PASSED in prior owner tests** | Multiple Microsoft and PSN workflows succeeded on supported devices. |
| Native Bitwarden authenticator preservation | **PASSED** | No authenticator redesign or private-key endpoint was added. |
| CEO/employee account management | **PASSED in staging** | Employee approval, suspension, permissions and session controls remain available. |
| Employee Windows Hello enrollment on supported devices | **PASSED in prior tests** | Existing staging flow uses native WebAuthn and CEO approval. |
| Third employee Windows 10 1809 enrollment | **BLOCKED** | Chrome/Windows did not expose the required Windows Hello provider. |
| Windows Update service repair on 1809 laptop | **BLOCKED** | Service configuration returned Access denied and start returned error 1058. |
| Public Vault metadata/assignment bridge | **IMPLEMENTED** | Opaque native binding observations and authorization checks exist. |
| Actual shared Public Vault credential use | **NOT TESTED / BLOCKED** | Requires native organization synchronization or verified encrypted transfer. |
| Cross-account passkey transfer | **NOT TESTED** | Live destination proof was not available. |
| Provider-side acceptance of a copied credential | **NOT TESTED** | Must be demonstrated with authorized disposable accounts. |
| Central signing | **DISABLED** | No experimental central signer was enabled. |
| Production rollout | **BLOCKED** | Compatibility, transfer acceptance, security and licensing gates remain open. |

## Remaining problems

1. **Unsupported employee laptop:** Windows 10 1809 cannot reliably provide the required Windows Hello/WebAuthn platform flow.
2. **Windows Update protection:** the laptop’s Windows Update service is disabled or protected by policy; an administrator or supported in-place upgrade process is required.
3. **Public Vault reality gap:** metadata visibility is not the same as usable encrypted credential availability.
4. **Transfer proof gap:** the destination Bitwarden vault and provider authentication have not yet been verified after password-protected export/import.
5. **Ongoing sharing gap:** continuously synchronized company-owned credentials require a legally approved native Bitwarden organization backend and collection model.
6. **Revocation limitations:** SPR cannot revoke provider credentials, erase offline Bitwarden copies or terminate existing provider sessions by itself.

## Recommended next actions

### Employee device

- Do not keep retrying SPR enrollment on Windows 10 1809.
- Upgrade that device in place to a supported Windows 10 release if the owner accepts the support limitation, or use another supported laptop.
- If the device cannot be upgraded, keep the employee unapproved until an approved alternative authenticator is available.

### Credential-transfer proof of concept

- Use two disposable company-controlled Bitwarden accounts and a controlled test relying party.
- Perform the password-protected export/import flow with one test passkey.
- Verify destination authentication, source continued usability, destination vault preservation and provider counter behavior.
- Only after that proof should CEO transfer/Public Vault actions be connected to the workflow.

### Security and release boundary

- Preserve the original Bitwarden authenticator and all existing WebAuthn protections.
- Do not add a custom central signer or raw-key transfer endpoint.
- Keep production employee rollout blocked until actual destination credential use, security review and licensing review pass.

## Repository state

- Latest observed local checkpoint: `77d2468` (`docs: assess native credential transfer acceptance`).
- The latest transfer assessment reports that no runtime, UI, authenticator, database or Ubuntu deployment changes were made for that assessment.
- No passwords, export passwords, private keys, tokens or raw WebAuthn responses are included in this report.

## Implementation checkpoint — 2026-12-06

The repository now contains a narrow native-copy coordination layer. It records administrator intent and per-employee opaque native Bitwarden observations without receiving encrypted export files or private keys. Individual, selected, full-vault and public-distribution transfer records are auditable; source assignments are retained; destination access is granted only after a native observation. The new migration and synthetic checks passed. Live provider/destination acceptance, Windows HTTPS harness readiness and deployment approval remain open.
