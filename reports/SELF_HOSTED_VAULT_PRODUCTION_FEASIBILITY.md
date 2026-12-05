# SPR Enterprise — Self-Hosted Vault Production Feasibility

**Date:** 2026-12-05  
**Scope:** Subscription-free encrypted vault backends for the existing SPR application  
**Decision status:** Feasibility assessed; no backend deployed and no migration performed  
**Production status:** Blocked pending licensing, isolated proof-of-concept, security review, and owner approval

## Executive conclusion

The current SPR Public Vault is still a metadata and authorization layer. It cannot make a native Bitwarden passkey usable on another employee device because the provider-facing private key remains inside the encrypted Bitwarden cipher. A real shared Public Vault requires organization-owned encrypted ciphers, organization-key handling, collection assignment, and normal Bitwarden synchronization.

The source audit shows that the pinned Bitwarden client already implements the required cryptographic path, including re-encryption of FIDO2 credentials when a cipher is moved to an organization. The checked-out Bitwarden server contains the corresponding organization, collection, membership, cipher and sync APIs. This is the correct technical boundary; SPR should manage policy and reconciliation, not copy keys or sign centrally.

There is **no verified subscription-free production choice yet** that simultaneously provides the official Bitwarden organization feature set, the pinned-client contract, enterprise support, and a cleared license. The recommended sequence is:

1. Run a disposable, isolated proof of concept against an **AGPL-only official Bitwarden Server build** (or a separately approved Vaultwarden build if the official build cannot be legally/resource-constrained).
2. Keep the existing SPR deployment and extension unchanged while testing.
3. Approve production only after organization-owned FIDO2 sync, employee isolation, reassignment, removal, backup/restore, and licensing are demonstrated.

Bitwarden Lite is attractive for the current 3.4 GiB Ubuntu host, but Bitwarden's own documentation says Lite is for personal use and home labs, **not business contexts**. It is therefore a lab candidate, not a production recommendation for employees.

## Preserved baseline

No working SPR source, extension, or Ubuntu deployment was changed in this assessment.

| Artifact | Revision / state |
|---|---|
| SPR repository HEAD | `7761cc7dec52f411494acb1f6f5c1e99689b4e63` |
| Bitwarden server checkout | `e996b536431a535c0f366bc8afa763801395fd8d` |
| Bitwarden client checkout | `3e837732c7b0b96b90642f5a6ade543cf69c6335` |
| Current SPR deployment | `spre-stage4`, SQLite, Docker, Ubuntu, HTTPS 8443 |
| Central signer | Disabled (`SPRE_ENABLE_CENTRAL_AUTHENTICATOR=false`) |
| Managed credential mode | Disabled by default (`SPRE_ENABLE_MANAGED_CREDENTIALS=false`) |
| Worktree change made here | Report only; no application/deployment modification |

Existing uncommitted reports were preserved. No reset, checkout, deployment, or automatic credential migration was performed.

## Architecture comparison

| Option | Encrypted organization sync | Collection/member controls | Pinned client prospects | Licensing / cost | Resource profile | Assessment |
|---|---|---|---|---|---|---|
| **A. Official Bitwarden Server, AGPL-only build** | Native server contract; source contains organization ciphers, collection mappings and `/sync` | Native organization roles, collections and permissions | **Best**, because it is the server the client targets | AGPL code can be used under AGPL; commercial modules and production terms require separate review. No software subscription only if the deployed feature set is entirely AGPL and legal review approves it | Official standard deployment: minimum 2 GB RAM/12 GB storage, recommended 4 GB/25 GB; default stack includes MSSQL | **Recommended production direction**, subject to an OSS-build feature/license audit and more headroom than the current host provides |
| **B. Bitwarden Lite** | Official single-container implementation; supports SQLite/PostgreSQL/MySQL/MariaDB/MSSQL | Must be verified in the isolated test; the Lite guide exposes organization features in the client docs but explicitly targets personal/home-lab use | Likely good at the API level, but live FIDO2 organization sync is not yet proven here | Official product; pricing/production authorization for employee use is not stated as a free business entitlement. Do not infer “subscription-free” from the small image | At least 200 MB RAM and 1 GB storage; fits the host technically | **Lab-only candidate**. Do not use for company production while the official documentation excludes business use |
| **C. Vaultwarden** | Independent Rust API-compatible server; README lists organizations, collections and FIDO2 WebAuthn | Organizations, collections, roles and groups are implemented; exact behavior must be tested against the pinned client | Compatibility is plausible but not guaranteed by Bitwarden; support and timing depend on Vaultwarden releases | AGPL-3.0; no Bitwarden subscription, but infrastructure/maintenance remains. No Bitwarden support or trademark rights | Designed as a lightweight alternative; exact capacity must be measured for this workload | **Useful isolated PoC fallback**, not the default production recommendation for shared passkeys |

### Source basis

- [Bitwarden self-hosting options](https://bitwarden.com/help/self-host-bitwarden/) identifies Standard, Lite, and other deployment paths.
- [Official Bitwarden standard system specifications](https://bitwarden.com/help/install-on-premise-linux/) list 2 GB RAM/12 GB storage minimum and 4 GB/25 GB recommended.
- [Official Lite deployment guide](https://bitwarden.com/help/install-and-deploy-lite/) lists 200 MB RAM/1 GB storage, SQLite support, and states that Lite is intended for personal use/home labs, not business contexts.
- [Bitwarden's self-host organization guide](https://bitwarden.com/help/self-host-an-organization/) requires organization setup and license/sync configuration for the supported organization deployment.
- [Vaultwarden README](https://github.com/dani-garcia/vaultwarden) describes it as an unofficial Bitwarden-compatible server and lists organizations, collections, roles, groups, and FIDO2 WebAuthn.
- [Bitwarden hosting FAQ](https://bitwarden.com/help/hosting-faqs/) warns that official clients are not guaranteed to work perfectly with non-official servers such as Vaultwarden.

## Option A — official Bitwarden Server

### Reusable capabilities found locally

The checked-out server and client provide the protocol pieces needed for the requested feature:

- `bitwarden-clients/libs/common/src/vault/services/default-cipher-encryption.service.ts` calls the SDK `move_to_organization` operation and re-encrypts the moved cipher.
- `default-cipher-encryption.service.spec.ts` contains the focused test **“should re-encrypt any fido2 credentials when moving to an organization”**. The test passes an FIDO2 credential through the supported move path; it does not export a raw key.
- `.local/bitwarden-server/src/Api/Vault/Controllers/SyncController.cs` gathers organization membership, collections, collection-cipher mappings, and authorized ciphers for normal client sync.
- `.local/bitwarden-server/src/Core/Vault/Queries/OrganizationCiphersQuery.cs` documents and implements organization ciphers visible to a user through collection assignment.
- `.local/bitwarden-server/src/Api/Vault/Controllers/CiphersController.cs` contains FIDO2 cipher compatibility checks and organization cipher operations.
- `fido2-authenticator.service.ts` remains the provider-facing implementation: it asks for confirmation, decrypts a local eligible cipher, and signs locally.

This is strong evidence that organization sharing can preserve the existing authenticator without inventing a central signer. It is **source evidence, not a live provider acceptance result**.

### Licensing boundary

The local and official server license statements say the default server code is AGPL-3.0, while `/bitwarden_license` contains Bitwarden License/source-available modules. The API module may include `Commercial.Core` by default; the official FAQ documents an OSS build path using `DefineConstants=OSS`. Every project and transitive dependency selected for the PoC must be inventoried before use.

Required legal checks:

1. Pin the exact server revision and build flags.
2. Produce a file-level license inventory proving that no Bitwarden-License module is in the production image unless a paid license permits it.
3. Preserve AGPL source/notice obligations for any modified server made available over a network.
4. Remove Bitwarden branding from a redistributed fork unless trademark use is authorized; refer to [Bitwarden trademark guidelines](https://github.com/bitwarden/server/blob/main/TRADEMARK_GUIDELINES.md).

### Hardware and operations

The official standard deployment minimum is 2 GB RAM and 12 GB storage; 4 GB RAM and 25 GB storage are recommended. The Ubuntu host previously reported about 3.4 GiB available RAM while SPR is running. That is near the recommended boundary and does not include a safe margin for a second full server stack, database, backups, build activity, and monitoring. A separate VM/host or additional RAM should be treated as a prerequisite for the PoC rather than co-locating the server beside the working SPR instance.

## Option B — Bitwarden Lite

Lite is technically attractive because it is a single Docker image, supports SQLite, and has very small published minimums. Those facts do not make it an acceptable company deployment: the official guide explicitly says Lite is intended for personal use and home labs, not business contexts, and directs businesses to Standard deployment.

It is suitable only for a disposable compatibility lab if the owner and licensing reviewer approve it. Before even that lab, verify that the selected image exposes the organization, collection, FIDO2, and encrypted-sync behavior required by the pinned client. The existing SPR instance must not be pointed at it.

## Option C — Vaultwarden

Vaultwarden is an independent AGPL-3.0 Rust implementation of the Bitwarden Client API. Its README lists organizations, collections, member roles, groups, event logs, and FIDO2 WebAuthn. It is therefore a credible low-resource proof-of-concept target.

Its limitations are material:

- It is not Bitwarden's official server and Bitwarden does not guarantee official-client compatibility.
- It has its own implementation and release cadence; a pinned client update can require a server update.
- It is not covered by Bitwarden support, and the project disclaims responsibility for data loss.
- Organization permission semantics, collection reassignment, FIDO2 cipher re-encryption, and the exact passkey path must be tested with this pinned client rather than inferred from feature lists.
- Its AGPL license removes a Bitwarden subscription requirement for the server code, but does not remove infrastructure, maintenance, security-review, backup, or trademark obligations.

Vaultwarden should only be selected as the isolated PoC fallback if an official AGPL-only server cannot be built or cannot run within approved resources. It should not be placed in front of employees merely because it is lightweight.

## Subscription and cost analysis

“Subscription-free” has three separate meanings:

1. **No software subscription:** possible for AGPL-only server code or Vaultwarden, subject to license compliance.
2. **No infrastructure cost:** not possible; storage, backups, TLS, power, hardware, monitoring, and maintenance remain.
3. **No commercial entitlement:** not established for Bitwarden organization/enterprise features. The official self-host organization workflow includes license/sync steps, and Bitwarden's license FAQ restricts Bitwarden-License modules to non-production development/testing without a paid subscription.

The project must not describe an AGPL build as “free enterprise Bitwarden” until the selected modules, feature flags, client build, and branding have been reviewed by the owner/legal reviewer.

## Isolated proof-of-concept plan (not run yet)

No isolated Bitwarden or Vaultwarden backend, disposable organization, or second test device was available in this workspace during this assessment. The production SPR host was intentionally not modified. Therefore the live POC result is **BLOCKED / NOT RUN**, not passed.

### Required lab topology

- Separate VM or host; never the `spre-stage4` container or its volumes.
- Private LAN/VPN only, with a separate HTTPS name and test certificate.
- One disposable administrator, two disposable employees, and one disposable provider account for each Microsoft and PlayStation test.
- Clean browser profiles/devices with the pinned extension build.
- Version-pinned backend image/source, client build, database, and backup directory.

### Acceptance sequence

1. Create an organization and a `Company Public Vault` collection.
2. Add employee 1 to that collection with view/use permission and employee 2 without access.
3. Create a provider passkey using the original Bitwarden authenticator; verify the provider confirms registration.
4. Move the native login cipher into the organization collection through the normal client operation.
5. Sync employee 1 and verify the encrypted cipher appears through ordinary vault sync.
6. Start provider sign-in with the exact account hint; confirm the normal Bitwarden confirmation and the SPR resolver select the matching organization cipher.
7. Verify employee 2 cannot discover or use the restricted cipher.
8. Remove employee 1's collection access, sync/lock both clients, and verify future access is denied. Record any read-only offline cache and existing provider-session behavior separately.
9. Reassign the cipher/collection to employee 2 and repeat authentication.
10. Restore a backup into a second isolated instance and repeat synchronization checks.

### Evidence to record

Record only IDs, statuses, timestamps, hashes, and redacted error classes. Never record master passwords, private keys, vault keys, tokens, WebAuthn challenges, raw assertions, recovery codes, or provider session cookies.

## Impact on existing SPR

The backend must be additive and fail closed:

- SPR retains employee identity, device approval, RP/origin rules, account matching hints, audit, and resolver preselection.
- Bitwarden organization/collection state becomes the credential authority.
- SPR stores only opaque organization, collection, cipher, and reconciliation identifiers plus state (`pending`, `confirmed`, `stale`, `failed`, `revoked`).
- The resolver continues to select only from the locally available, currently authorized cipher candidates.
- If the vault server is unavailable or membership is stale, SPR must not fabricate availability or attempt central signing.
- The current metadata Public Vault remains useful as policy/audit UI but must be labeled metadata-only until a backend cipher is confirmed.

No existing personal-vault records should be automatically migrated. Existing credentials require an explicit, reversible, user-visible move/re-encryption operation.

## Public Vault feasibility

**Feasible with native Bitwarden organization storage; not feasible with the current SPR metadata table alone.**

The intended implementation is a real organization collection named `Company Public Vault`. The CEO moves or creates a native login cipher in that collection. The organization owns the encrypted cipher; collection membership controls who receives it in sync; the employee's native authenticator decrypts and uses it locally.

The provider will still see the same registered public key and account credential. Moving the encrypted cipher between vault contexts does not itself revoke the provider credential. Revocation of future employee access, provider-side credential removal, existing provider sessions, and cached offline copies are separate controls.

## Full employee-vault transfer feasibility

Supported organization semantics can cover:

- employee → employee, through an organization-owned cipher and collection reassignment;
- employee → Public Vault, by moving the cipher to the organization and assigning the Public Vault collection;
- Public Vault → employee, by changing collection access or assigning a restricted employee collection;
- selected credentials, by selecting individual ciphers;
- full employee transfer, by an approved batch of ciphers/collections followed by sync reconciliation.

The transfer is complete only after the destination client receives and decrypts the expected organization cipher and the source no longer has collection access. A database row change in SPR is not a transfer. Previously exported/cached data and provider sessions cannot be reliably erased by collection reassignment.

## Security and revocation limitations

- Private keys remain encrypted in Bitwarden ciphers; SPR must never receive them.
- Employees who can use a credential can potentially copy or retain its usable secret material; hidden-password permissions are not equivalent to non-disclosure.
- Offline clients may retain a read-only encrypted organization cache for a period after deprovisioning; credentials should be rotated when malicious retention is a concern. See [Bitwarden onboarding/deprovisioning guidance](https://bitwarden.com/help/onboarding-and-succession/).
- Removing an employee from a collection blocks future synchronized access, but it does not delete a Microsoft/PSN passkey from the provider or terminate an already-established provider session.
- A provider must be managed separately for credential deletion/rotation.
- SPR cannot promise exclusive CEO custody while employees are authorized to use the credential.

## Integration milestones (after approval)

1. **License/build gate:** select an official AGPL-only server revision or approved alternative; complete file-level license and trademark review.
2. **Isolated deployment:** provision a separate VM/host, HTTPS, persistent storage, backups, and rollback image.
3. **Client contract:** configure the pinned extension to the isolated backend; do not change the working production extension.
4. **Organization bridge:** add only opaque organization/collection/cipher identifiers and authenticated reconciliation endpoints to SPR.
5. **Shared FIDO2 proof:** complete Microsoft and PSN registration/use with disposable accounts.
6. **Access-control proof:** test collection isolation, reassignment, suspension, device revocation, session expiry, and server outage.
7. **Recovery proof:** restore the backend into a second isolated instance and verify encrypted sync.
8. **Security/licensing review:** independently review organization-key boundaries, cache behavior, dependencies, AGPL obligations, commercial modules, and branding.
9. **Owner release approval:** create a signed release/rollback checkpoint; only then consider employee rollout.

## Actual results

| Check | Result | Evidence |
|---|---|---|
| Existing SPR build and deployment preserved | **PASSED** | No deployment/source modification; current `spre-stage4` configuration retained |
| Native Bitwarden FIDO2 authenticator preserved | **PASSED** | Pinned client source audit and existing regression results |
| Client re-encrypts FIDO2 credential during organization move | **SOURCE EVIDENCE / TEST NOT EXECUTED HERE** | Focused unit-test case and `moveToOrganization` implementation are present; the Bitwarden client test suite was not run in this assessment |
| Official server has organization cipher/collection sync path | **PASSED (source-level)** | `SyncController.cs` and `OrganizationCiphersQuery.cs` |
| Live official organization server deployed for this PoC | **NOT RUN** | Explicitly not deployed; working SPR environment protected |
| Live Lite organization/FIDO2 sync | **NOT RUN** | No isolated Lite instance or disposable organization supplied |
| Live Vaultwarden organization/FIDO2 sync | **NOT RUN** | No isolated Vaultwarden instance or disposable organization supplied |
| Provider-confirmed shared Microsoft credential | **NOT TESTED** | Requires isolated organization sync and disposable provider account |
| Provider-confirmed shared PlayStation credential | **NOT TESTED** | Requires isolated organization sync and disposable provider account |
| Employee isolation/reassignment/offboarding | **NOT TESTED** | Requires live organization backend and two employee clients |
| Backup and recovery of encrypted organization vault | **NOT TESTED** | Requires isolated backend and restore target |
| Existing SPR regression suite | **PASSED previously** | Build/check suites and dashboard tests recorded in prior reports |
| Linken Sphere compatibility | **SEPARATE** | Tracked in `reports/LINKEN_SPHERE_COMPATIBILITY.md`; no changes made here |

### Checks run in this assessment

- `node --check enterprise/src/Spre.Api/wwwroot/app.js` — **passed**.
- `node --test enterprise/test/dashboard.test.cjs` — **passed, 8/8**.
- `git diff --check` — **passed**.
- The previously documented `dotnet10` build/check commands were **not re-run** because `dotnet10` is not installed or available on this Windows shell (`dotnet10: command not found`). The prior green results remain historical evidence; they are not presented as a fresh run here.

## Required owner approvals

Before any deployment or integration:

1. Approve an isolated backend option and separate host/VM.
2. Approve the exact server/client revisions and AGPL/commercial-module inventory.
3. Approve the license, trademark, redistribution, and employee distribution review.
4. Provide disposable organization/provider accounts outside chat.
5. Approve private-LAN/VPN exposure, HTTPS certificate ownership, backups, and rollback storage.
6. Approve the SPR integration boundary and fail-closed behavior.
7. Approve production migration only after the complete POC and independent security review pass.

## Final recommendation

Do not replace the working SPR backend or extension now. Build the isolated POC first.

For the POC, start with an **AGPL-only official Bitwarden Server build** if a separate host with adequate resources and a clean license inventory is available. If that cannot be produced, test **Vaultwarden** as a compatibility fallback, clearly treating it as unofficial and unsupported. Use **Bitwarden Lite only as a lab experiment**, not as the employee production backend, because the official Lite documentation excludes business use.

If the AGPL-only build cannot provide the required organization features without Bitwarden-License modules or a paid organization license, the subscription-free production requirement is not currently achievable without accepting either a paid supported Bitwarden deployment or the operational/support risks of an unofficial backend. In that case the correct decision is to keep the current metadata-only Public Vault and production rollout blocked rather than introduce a central signer or unreviewed credential-sharing mechanism.
