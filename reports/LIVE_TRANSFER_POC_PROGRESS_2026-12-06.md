# SPR Enterprise — Live Credential Transfer Proof Progress

**Date:** 2026-12-06  
**Git checkpoint:** `cd13afd`  
**Deployment status:** Not deployed; existing SPR deployment unchanged

## Automation checkpoint — 2026-12-06

The CEO’s existing **Transfer** action now prepares an `IndividualCopy` native transfer instead of moving the source assignment. The source remains assigned, and the destination must complete Bitwarden’s normal encrypted export/import confirmation. The older assignment-transfer API remains available for compatibility, but it is no longer used by this dashboard action.

Additional safeguards now reject a duplicate pending or verified copy and allow an active CEO administrator to be an authorized native-copy destination. These changes coordinate the native operation; they do not decrypt vault data or automate user confirmation.

The pinned Bitwarden CLI source was reviewed. `bw export --format encrypted_json --password` and `bw import bitwardenjson` use the active unlocked account and require local export/import password handling. SPR therefore cannot safely execute these commands unattended on behalf of an employee. The supported automation boundary is CEO transfer preparation, status tracking, duplicate prevention, native observation and audit; vault unlock, export-password entry, import confirmation and provider verification remain local user actions.

## Executive result

The first one-device live proof indicates that an individual passkey copy can be used by a second authorized employee:

- A PSN passkey was created in the source employee vault.
- The passkey was exported and imported into the destination employee vault using Bitwarden’s supported encrypted workflow.
- SPR authorization was assigned to both source and destination employees.
- The destination employee successfully signed in to PSN.

This result is recorded as **owner-reported live success**. It still requires source re-authentication and revocation checks before the individual-copy requirement is fully accepted.

## Live proof status

| Requirement | Status | Evidence or limitation |
|---|---|---|
| Source PSN passkey created | PASSED | Owner reported successful creation in the source vault. |
| Password-protected native export | PASSED | Owner completed the Bitwarden export workflow. |
| Destination vault contains passkey | PASSED | Owner confirmed the passkey appeared after import. |
| Destination SPR assignment | PASSED | Owner assigned the credential to both employees. |
| Destination PSN authentication | PASSED — owner reported | Destination employee signed in successfully. |
| Source PSN re-authentication after copy | NOT TESTED | Must confirm the original remains usable. |
| Destination assignment disable | NOT TESTED | Must verify future SPR-managed use is blocked. |
| Destination assignment restoration | NOT TESTED | Must verify access works after restoration. |
| Unauthorized employee denial | NOT TESTED | Requires a third disposable employee. |
| Public Vault distribution | NOT TESTED | Requires a separate Public Vault transfer proof. |
| Full employee-vault copying | NOT TESTED | Requires a vault containing multiple disposable items. |
| CEO authentication with employee-created credential | NOT TESTED | Separate acceptance case. |
| Provider-side credential deletion/revocation | NOT CLAIMED | SPR cannot delete provider credentials or terminate existing provider sessions. |

## Automation verification

| Check | Result |
|---|---|
| Existing CEO Transfer action prepares a native copy | PASSED — isolated API/dashboard build |
| Source assignment remains after preparation | PASSED — 75 application assertions |
| Duplicate pending/verified copy rejected | PASSED — 75 application assertions |
| CEO administrator can be a native-copy destination | PASSED — 75 application assertions |
| Native Bitwarden export/import executed unattended by SPR | NOT SUPPORTED | Bitwarden requires an unlocked local account and explicit password/import handling. |

## Immediate completion checks

1. Clear PSN site data in the destination profile or start a fresh sign-in session.
2. Sign in again with the imported destination passkey.
3. Sign out and confirm the source profile still signs in with the original passkey.
4. Disable only the destination SPR assignment from the CEO panel.
5. Start a fresh destination sign-in and confirm SPR blocks managed use.
6. Re-enable the destination assignment and confirm sign-in works again.

Do not interpret an already-open PSN session as a successful revocation test.

## Public Vault and full-vault follow-up

After the individual-copy checks pass:

1. Place a disposable company credential in the Public Vault.
2. Give the destination employee access through the supported native Bitwarden import/synchronization path.
3. Verify the destination provider authentication.
4. Verify an unauthorized employee cannot use it.
5. Suspend and reactivate the authorized employee.
6. Prepare a full-vault copy using a disposable source vault with multiple items.
7. Verify that source items remain usable and that duplicate-safe retry behavior is preserved.

## Security boundary

SPR coordinates permissions, transfer states, opaque native bindings and audit events. It does not receive export passwords, decrypt vault files, extract private keys, perform provider signing or bypass Bitwarden confirmation.

The existing Bitwarden authenticator, cryptography, resolver, UI and Ubuntu deployment were not changed for this proof.

## Current acceptance decision

**Individual copy:** Provisionally passed based on the owner-reported destination PSN authentication.  
**Full feature set:** Not yet accepted. Public Vault distribution, full-vault copying and revocation/authorization checks remain open.  
**Production rollout:** Blocked until all remaining tests and security/licensing reviews pass.
