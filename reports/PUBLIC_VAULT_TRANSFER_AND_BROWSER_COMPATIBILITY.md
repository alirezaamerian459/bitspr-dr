# SPR Enterprise — Public Vault, Transfer and Browser Compatibility

Date: 2026-12-02  
Status: Phase 0/1 assessment complete; organization-owned vault implementation is blocked pending architecture, source and licensing approval.

## Executive result

The existing SPR service can manage employee identities, assignments, policy, sessions, audit records and non-secret credential metadata. Its current `CredentialRow` and `AssignmentRow` model is not a Bitwarden organization vault, collection, cipher or encrypted vault-key system. Changing an assignment in SPR is therefore not an actual transfer of a Bitwarden credential.

The current checkout contains the Bitwarden Clients repository, but not the Bitwarden server checkout or a verified organization-server deployment. Implementing the requested Company Public Vault and real credential transfer now would either be metadata-only (contrary to the requirement) or require a major, unapproved architecture and licensing change. No such migration was performed.

## Phase 0 — preservation and rollback

| Check | Result | Evidence/limitation |
| --- | --- | --- |
| Existing Windows Hello/native Bitwarden authenticator preserved | PASSED | Current enterprise changes leave provider WebAuthn and vault cryptography in the pinned client checkout. |
| Automatic resolver preserved | PASSED | Existing personal-vault resolver path remains in the browser client. |
| Ubuntu/Docker/SQLite/.NET deployment preserved | PASSED | Existing `spre-stage4` deployment remains the supported staging shape. |
| Central signer disabled by default | PASSED | `SPRE_ENABLE_CENTRAL_AUTHENTICATOR` remains false by default; no provider-facing central signing was enabled. |
| Stable extension package | PASSED | The packaging helper injects one stable public manifest key and reports the resulting ID. The private identity stays under ignored `.local\extension-identity`. |
| Git release checkpoint | BLOCKED | Current branch is `master` at `bacd215de851698b967d184539e83c1a06426c06`; the working tree contains uncommitted changes and Git cannot create `.git/index.lock` because of the current ACL. No commit or push is claimed. |
| Backup availability | NOT VERIFIED | No local `.sprebundle` was found in the workspace; the Ubuntu backup location was not inspected in this Phase 0 pass. |

The stable extension package is generated at `.local/extension-release/spr-bitwarden-extension.zip` with sidecars for SHA-256 and the stable ID. The package must be regenerated only on the release PC while retaining the private identity; it must not be rebuilt independently by employees.

## Module A — organization-owned vault feasibility

### What exists today

SPR currently has:

- organization and member rows;
- logical credentials with RP ID/account-label metadata;
- employee assignment rows;
- active/disabled/quarantined lifecycle state;
- employee-scoped dashboard views and audit events;
- native Bitwarden external-vault integration for metadata and authorization;
- an experimental protected credential/signer path that remains disabled for normal provider testing.

### What is missing for a real Company Public Vault

The current SPR database does not contain or synchronize:

- Bitwarden encrypted cipher records;
- organization encryption keys;
- collection records and collection membership;
- organization membership keys and encrypted user-key copies;
- Bitwarden server synchronization endpoints;
- provider-backed organization ownership and access revocation semantics.

`OrganizationManagementService.TransferAssignmentAsync` changes only SPR assignment rows. It must not be exposed as a real credential transfer. A Public Vault needs a supported Bitwarden organization/collection implementation, or an explicitly reviewed equivalent that preserves Bitwarden encryption and client-side private-key custody.

### Required decision before implementation

The owner must approve one of these approaches after source, license and server review:

1. **Supported Bitwarden organization architecture (recommended):** reuse the Bitwarden server, organization, collection, cipher and sync protocols, subject to the selected license and distribution terms. SPR remains the management/audit/policy layer.
2. **Separate reviewed company vault:** implement a new encrypted organization-vault protocol only after a dedicated cryptographic and WebAuthn review. This is a major architecture change and is not authorized by this assessment.
3. **Metadata-only SPR vault:** not acceptable for the requested ownership/transfer requirements and is explicitly rejected.

The proposed supported architecture is recorded in [ADR-016](../docs/decisions/ADR-016-bitwarden-organization-vault-integration.md).

Until that decision and source/license evidence exist, these Module A items remain **BLOCKED**: Public Vault storage, actual individual/bulk/full-vault transfers, offboarding transfer, organization-owned collections and employee credential reassignment.

### Genuine limitations that remain

Even with supported Bitwarden organization collections:

- employees decrypt authorized organization data on their own clients;
- cached/offline copies may remain until client/device policy removes them;
- removing an employee does not universally erase previously copied private keys;
- provider passkey deletion and provider-session termination remain provider workflows;
- UI export restrictions cannot guarantee that a user cannot copy a credential.

SPR must continue to describe these as authorization and assignment controls, not exclusive server-side private-key custody.

## Module B — Linken Sphere compatibility

The official Linken Sphere documentation states that desktop sessions can import custom extensions in ZIP and CRX formats through **Manage extensions**, and that extension-data cloud synchronization can be disabled in session settings: <https://ls.app/docs/sessions/working-with-extensions>.

### Implemented preparation

- The standard Chrome MV3 source remains the single extension codebase.
- The packaging script creates a ZIP without development secrets, employee data, vault contents, tokens or private keys.
- `Package-LinkenSphere.ps1` creates a separately named ZIP from the same source and stable identity; it does not duplicate authentication code.
- A stable public manifest key is injected into the package so every installation uses the same extension ID.
- The private package identity is kept outside the repository and must not be distributed.
- No browser-fingerprint changes, provider-control bypasses or alternate authenticator were introduced.

### Compatibility status

| Check | Result | Evidence/limitation |
| --- | --- | --- |
| ZIP package generation | PASSED | PowerShell packaging completed and repeated runs produced the same stable ID. |
| Manifest V3 package structure | PASSED | Existing Chrome build remains MV3; package contains the built manifest and assets. |
| Linken Sphere ZIP packaging | PASSED | `Package-LinkenSphere.ps1` created `spr-linken-sphere.zip` with the same stable ID `opbbcfbokiadipbagjhabnmhonholapi`. |
| Linken Sphere ZIP import | NOT TESTED | Linken Sphere is not installed in the workspace and no authorized test session was available. |
| Linken Sphere service-worker/content-script behavior | NOT TESTED | Requires an isolated Linken Sphere desktop session. |
| SPR HTTPS, Windows Hello and native Bitwarden flow in Linken Sphere | NOT TESTED | Must be tested only after the browser environment and security properties are reviewed. |
| Extension-data synchronization | NOT TESTED | Keep it disabled until session isolation and storage behavior are independently reviewed. |

No separate Linken Sphere build target is justified yet. The same ZIP should be tested first; browser-specific code is warranted only if a documented API incompatibility is demonstrated.

## Security and release gates

- Native Bitwarden cryptography, user confirmation, RP/origin validation and WebAuthn verification remain authoritative.
- Experimental central signing remains disabled.
- The staging server remains private and HTTPS-protected.
- No employee rollout should use a package whose stable identity or policy has not been verified.
- No Module A transfer should be labelled complete based only on an SPR metadata change.
- Production remains blocked pending independent security review, licensing review, server/source review, backup verification and provider compatibility evidence.

## Recommended next actions

1. Fix the Git ACL and create a real release checkpoint, or obtain an approved managed-worktree snapshot before changing the architecture.
2. Obtain the exact Bitwarden Server revision and applicable license/distribution terms; audit organization, collection, cipher and sync APIs.
3. Approve the supported organization-vault architecture in an ADR before adding Public Vault tables or transfer endpoints.
4. Run a Linken Sphere ZIP import test in an isolated desktop session with extension-data sync disabled; record actual API, storage and WebAuthn results.
5. Verify an Ubuntu encrypted backup and isolated restore before any migration.

The official Bitwarden Server repository is now available as a sparse, read-only checkout under `.local\bitwarden-server` at commit `e996b536431a535c0f366bc8afa763801395fd8d`. It confirms organization users, collections, groups, ciphers, collection-cipher relationships and organization-cipher synchronization are server-side concerns. The checked-out license files state that core server code is AGPL-3.0 while `/bitwarden_license` is under the Bitwarden License; production use and distribution terms therefore still require review. The initial Schannel clone failed, but a certificate-valid OpenSSL-backed Git transport succeeded; no certificate validation was bypassed.

No destructive migration, provider credential replacement, private-key extraction or production deployment was performed for this feature expansion.
