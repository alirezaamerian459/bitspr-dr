# SPR Enterprise — Three-Feature Status Report

Date: 2026-12-05 (validation rerun)
Scope: Company Public Vault, Linken Sphere compatibility, and full employee company-vault transfer  
Release status: **Staging only; production rollout blocked**

## Executive summary

The existing SPR application and native Bitwarden authenticator remain preserved. The SPR-side Public Vault bridge is implemented and checkpointed, but the requested feature is not yet accepted as a real shared vault because an isolated Bitwarden-compatible organization backend and two-client encrypted-sync test have not been completed.

The current implementation deliberately does not copy private keys, create a central signer, or treat client-reported metadata as proof of current organization membership. Those restrictions are necessary for the original Bitwarden cryptographic boundary.

This validation pass fixed two repository defects: the managed credential service was calling a missing active-member guard, and the external-binding migration/snapshot omitted the composite organization/credential index. The local .NET 10 build and all non-TLS enterprise suites now pass. The only failed local check is the Windows synthetic HTTPS harness: Kestrel reaches “Now listening,” but Windows Schannel terminates the self-signed PFX handshake before `/health`. This is a host test-harness limitation; it is not evidence of provider compatibility and does not change the Ubuntu staging path.

## Baseline and checkpoints

| Artifact | Result |
|---|---|
| SPR checkpoint | `ab69d59` — native organization binding bridge |
| Validation checkpoint | `50f76cb` — native vault binding validation stabilization |
| Pinned Bitwarden client checkpoint | `a61be60` — native organization binding reconciliation |
| Existing Ubuntu deployment | Preserved; not migrated or repointed |
| Central signing | Disabled |
| Automatic credential migration | Not performed |

## Existing functionality preservation

The native Bitwarden authenticator still performs vault decryption, user confirmation, WebAuthn validation and local signing. SPR remains the policy and authorization layer. Existing Microsoft/PlayStation workflows, account matching, employee sessions and device approval were not redesigned.

Verification performed:

- Managed FIDO2 regression: **15/15 passed**.
- Smart resolver regression: **5/5 passed**.
- Chrome extension build: **passed**; webpack completed with existing unused-file warnings.
- Dashboard regression tests: **8/8 passed**.
- Dashboard JavaScript syntax: **passed**.
- Enterprise .NET 10 build: **passed**, 0 warnings/errors, using the repository-local SDK 10.0.404.
- Enterprise suites: Domain 12, Persistence 4, Migrations 6, Application 63, MFA 31, Device 26, Managed 30, Lifecycle 14, Backup 9 and Recovery 9 assertions **passed**.
- HTTP loopback MFA suite: **15/15 passed**.
- EF model drift check: **passed** (`No changes have been made to the model since the last migration`).
- Git patch checks: **passed**.
- Windows synthetic HTTPS suite: **blocked** before `/health` by Schannel/PFX handshake failure; no provider credentials or production services were involved.

Windows evidence for that classification: the synthetic API log reports `Now listening on: https://127.0.0.1:<port>`, `Test-NetConnection` succeeds on the selected loopback port, but both the Windows HTTPS client and OpenSSL client terminate during TLS before an HTTP status is returned. The check therefore reports `API ready` failure without exposing any synthetic password, certificate password or WebAuthn material.

## Feature 1 — Company Public Vault

### Implemented

- SPR stores the public WebAuthn credential identifier and opaque native organization, collection and cipher references.
- The browser extension observes those references only after successful native Bitwarden registration/assertion.
- SPR exposes a reconciliation endpoint and displays `unlinked`/`observed` binding state.
- Non-administrator Public Vault use requires an observed native organization binding.
- No private key, vault key, cipher payload, challenge, assertion, password or token is sent to SPR.

### Acceptance status: **BLOCKED / NOT COMPLETE**

The repository does not contain a configured isolated organization backend, organization, collection, two employee identities, or a live encrypted-sync test. Therefore the following have not been proven:

- organization-owned FIDO2 cipher synchronization;
- second-employee native authentication with the same credential;
- authoritative collection-membership reconciliation;
- access removal after collection reassignment;
- backup/restore of the organization vault.

The current SPR Public Vault remains metadata/policy plus a native-vault binding bridge until those tests pass.

## Feature 2 — Linken Sphere compatibility

### Status: **CONDITIONALLY PACKAGE-COMPATIBLE; RUNTIME UNVERIFIED**

The existing MV3 ZIP package is compatible with Linken Sphere's documented custom-extension import flow. No separate source tree is required. Runtime WebAuthn, service-worker, frame-injection, managed-policy and native Windows Hello behavior remain unverified in an isolated Linken session.

The existing assessment is in [LINKEN_SPHERE_COMPATIBILITY.md](C:\Users\DrGame\Desktop\passkey\reports\LINKEN_SPHERE_COMPATIBILITY.md). Linken's built-in passkey store and cloud synchronization must remain disabled for SPR credentials during testing.

## Feature 3 — Full employee company-vault transfer

### Existing capability

SPR already supports individual metadata assignment and transfer operations. Those operations change SPR authorization records only.

### Acceptance status: **BLOCKED / NOT COMPLETE**

Full transfer requires organization-owned native ciphers and collection reassignment through the encrypted vault backend. It is not safe to claim completion from an SPR database assignment change. The receiving employee must receive and decrypt the native organization cipher, and the source employee must lose future synchronized collection access. Cached copies and provider sessions require separate handling.

## Bitwarden server and licensing findings

The checked-out server contains the organization, collection, membership and sync paths needed by the native client. Its license boundary is material:

- code outside `/bitwarden_license` is generally AGPL-3.0;
- `/bitwarden_license` contains Bitwarden-License/source-available modules;
- `src/Api/Api.csproj` conditionally references commercial projects unless built with `DefineConstants=OSS`;
- Bitwarden branding and trademark use require separate compliance review.

No production server was built or deployed from this checkout. A separate host/VM is recommended for the proof of concept because the existing Ubuntu machine has limited memory for a second full stack.

The existing feasibility comparison is in [SELF_HOSTED_VAULT_PRODUCTION_FEASIBILITY.md](C:\Users\DrGame\Desktop\passkey\reports\SELF_HOSTED_VAULT_PRODUCTION_FEASIBILITY.md).

## Diagnostic fixes applied in this validation pass

- Added the missing `RequireActiveAsync` guard in `ManagedCredentialService`; managed endpoints now reject inactive or first-password-change members before credential access.
- Added the `IX_ExternalVaultBindings_OrganizationId_CredentialId` migration index and synchronized the EF model snapshot.
- Made the migration check derive its expected count from the registered migration set instead of a brittle hard-coded number.
- Updated the synthetic application check so Public Vault metadata alone does not grant unassigned use; an observed native organization binding is required.
- Disabled machine-proxy routing for the loopback HTTP harness so synthetic local traffic cannot be sent outside the test host.

## Required next implementation gate

1. Select and approve an isolated backend: an AGPL-only official build after license review, or an explicitly approved Vaultwarden compatibility lab.
2. Provision a separate HTTPS/private-LAN test instance; do not repoint `spre-stage4`.
3. Create one disposable organization, one administrator, two employees and a Company Public Vault collection.
4. Move a native FIDO2 cipher into that collection using the original Bitwarden client.
5. Synchronize both employee clients and prove shared authentication, isolation, removal and reassignment.
6. Apply the SPR migration only to the isolated database and run the Linux HTTPS regression/recovery suite; the repository-local .NET 10 build and all non-TLS suites are already green.
7. Complete independent security and licensing review before any employee rollout.

Until these gates pass, the correct status is **not production-ready**. Making the Public Vault work without the encrypted organization backend would require raw-key copying or central signing, both explicitly prohibited by the project security boundary.

