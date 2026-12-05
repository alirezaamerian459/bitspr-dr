# SPR Enterprise — Public Vault Integration Prerequisites

**Date:** 2026-12-05  
**Purpose:** Requirements for completing the actual encrypted company Public Vault

## Current position

SPR currently provides:

- CEO and employee identities.
- Employee permissions, device approval, sessions and audit.
- Public Vault metadata visibility and authorization.
- Native Bitwarden passkey selection and authentication.
- Exact RP ID, HTTPS-origin and account matching.

The missing capability is encrypted organization-vault synchronization. The current SPR server does not contain a Bitwarden Organization Server, organization keys, collections or encrypted cipher synchronization. Therefore a metadata record cannot make a CEO-created passkey usable on an employee's device.

## Decision required

Choose one supported deployment path:

### Option A — Connect to an existing Bitwarden server

Provide the following non-secret information:

- Bitwarden server base HTTPS origin.
- Bitwarden server version or pinned source revision.
- Company organization ID.
- Company Public Vault collection ID.
- Any employee-specific collection IDs.
- The supported integration/API method approved for SPR.

Do not send passwords, API keys, access tokens, private keys, recovery codes or organization encryption keys in chat.

### Option B — Deploy an isolated Bitwarden server

Authorize deployment of a supported Bitwarden Organization Server beside SPR on Ubuntu. Before deployment we must verify:

- Available RAM and storage are sufficient for the selected supported stack.
- Required database and service dependencies.
- Private-LAN/VPN-only binding.
- Trusted HTTPS and certificate ownership.
- Persistent encrypted storage and off-host backups.
- Version pinning and rollback image.
- AGPL/Bitwarden-license and branding obligations.
- A separate staging organization with disposable accounts.

The current Ubuntu host is known to run SPR, but a Bitwarden server stack has not been deployed there.

## Accounts and test data required

Prepare outside chat:

1. One disposable CEO/organization administrator account.
2. Two disposable employee accounts.
3. One authorized Microsoft test account.
4. One authorized PlayStation test account.
5. Separate browser profiles or devices for CEO, employee 1 and employee 2.
6. Windows Hello enabled on each employee test device.
7. A clean test vault with no personal credentials.

Enter passwords and one-time codes directly into the test devices. Do not paste them into chat, source files or reports.

## Required Bitwarden organization setup

After the server path is selected:

1. Create the company organization.
2. Create a `Company Public Vault` collection.
3. Add employee members with least-privilege collection access.
4. Create or move the native Bitwarden login cipher into the organization using the original Bitwarden client.
5. Assign the cipher to the Public Vault collection.
6. Confirm that the employee client receives the encrypted cipher through normal Bitwarden sync.
7. Confirm that the employee's native authenticator can decrypt and use the FIDO2 credential.

SPR will store only organization/cipher/collection identifiers and reconciliation status. It must not receive FIDO2 key values, passwords, challenges, tokens or raw WebAuthn responses.

## SPR implementation work after approval

Once a supported Bitwarden server and test organization are available, implement:

- External organization and collection references in SPR.
- Reconciliation between SPR records and Bitwarden organization ciphers.
- Public Vault → Bitwarden collection assignment workflow.
- Employee-specific collection assignment workflow.
- Employee-to-employee and full-vault reassignment.
- Reconciliation states: pending, confirmed, stale, failed and revoked.
- Safe retry and duplicate-record prevention.
- Dashboard evidence showing whether a credential is metadata-only or provider-available through organization sync.
- Audit events for every organization/collection access change.
- Fail-closed behavior when Bitwarden is unavailable or membership is stale.

## Acceptance tests required

The feature is not complete until all are demonstrated with disposable accounts:

1. CEO creates a native passkey through Bitwarden.
2. Bitwarden accepts and stores the credential.
3. CEO moves the cipher into the company organization collection.
4. Employee 1 receives the encrypted cipher through sync.
5. Employee 1 authenticates through the normal Bitwarden confirmation flow.
6. Employee 2 without collection access cannot use the credential.
7. Removing collection access blocks future synchronized use.
8. Employee-to-employee reassignment works.
9. Full employee-vault reassignment works.
10. Existing SPR resolver and Microsoft/PlayStation workflows remain unchanged.

Access removal must be reported separately from provider-side credential deletion, cached offline copies and existing provider sessions. SPR cannot promise universal provider revocation.

## Security and licensing gates

Before employee rollout:

- Independent review of organization-key handling and integration boundaries.
- Confirmation that no raw private key enters SPR.
- Review of offline cache and employee-copy limitations.
- Backup and isolated restoration rehearsal.
- Certificate and secret-permission review.
- Bitwarden source-license, commercial-module and branding review.
- Rollback procedure and release checkpoint.

Central SPR signing remains disabled. The original Bitwarden authenticator remains the only provider-facing WebAuthn implementation.

## What is not needed

- No new custom WebAuthn authenticator.
- No private-key export.
- No MAC-address identity scheme.
- No shared CEO login.
- No provider-security bypass.
- No changes to the working automatic resolver.
- No production deployment before the gates above pass.

## Immediate next response

Reply with one choice only:

- **Existing Bitwarden server** — provide its non-secret origin, version and organization/collection IDs; or
- **Deploy isolated Bitwarden server** — authorize the supported server deployment and resource/licensing review.

