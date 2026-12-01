# SPR Enterprise — Bitwarden Source Reuse Strategy

Date: 2026-12-01
Status: Source audit complete; external-vault reuse path implemented in staging code

## Executive recommendation

Use Bitwarden's original authenticator, vault, organization, collection and synchronization paths for all real passkey creation and authentication. Keep SPR as the company management and exact-account-selection layer.

The simplest secure architecture is:

1. Bitwarden remains the WebAuthn authenticator and owns the encrypted vault workflow.
2. SPR preserves the automatic exact passkey resolver.
3. SPR manages employee identities, assignments, policy, audit records and non-secret credential metadata.
4. SPR does not generate a replacement WebAuthn credential for Microsoft or PSN.
5. Central server-side signing remains disabled until independent protocol review and provider compatibility evidence exist.

This preserves the working Microsoft and PSN native path and removes the unnecessary custom security-critical authenticator from the normal user flow.

## 1. Source audit

### Passkey creation and authentication

The original implementation is in:

- bitwarden-clients/libs/common/src/platform/services/fido2/fido2-authenticator.service.ts
- bitwarden-clients/libs/common/src/platform/services/fido2/fido2-client.service.ts
- bitwarden-clients/apps/browser/src/autofill/fido2/content/fido2-page-script.ts
- bitwarden-clients/apps/browser/src/autofill/fido2/background/fido2.background.ts

Fido2AuthenticatorService.makeCredential validates algorithms and WebAuthn options, ensures the vault is unlocked, uses existing user-interface confirmation, creates and stores the credential in an encrypted login cipher, generates attestation data, preserves user presence and verification, and synchronizes the vault where needed.

Fido2AuthenticatorService.getAssertion ensures the vault is unlocked, finds and synchronizes eligible credentials, invokes resolveSmartPasskey, requires normal Bitwarden confirmation and verification, signs with the stored credential key, and returns the normal WebAuthn assertion.

The SPR resolver is already located at the correct seam: it narrows eligible Bitwarden candidates before the existing authenticator signs. It does not need to replace key generation, encryption or signing.

### Cryptography and WebAuthn integration

Relevant established components include:

- fido2-authenticator.service.ts for key generation, attestation, assertions and counters;
- ecdsa-utils.ts for signature conversion;
- fido2-client.service.ts for request validation, client-data construction and algorithm filtering;
- domain-utils.ts for RP ID and origin validation;
- fido2-page-script.ts for the browser WebAuthn boundary;
- existing FIDO2 unit tests under libs/common/src/platform/services/fido2.

The original authenticator has a Bitwarden AAGUID, uses established FIDO2 data structures, stores credential records through cipher services and uses the upstream vault lifecycle. The SPR managed authenticator duplicated these security-critical responsibilities by generating server-side P-256 keys, constructing attestation objects and signing assertions in enterprise/src/Spre.Application/ManagedCredentialService.cs.

### Vault encryption, storage and synchronization

The original client wiring in apps/browser/src/background/main.background.ts provides CipherService, SyncService, account and vault state, organization services, and organization vault export/recovery services.

The FIDO2 authenticator stores credentials in login ciphers and reuses the encrypted vault and synchronization lifecycle. This is reviewed behavior that SPR should not duplicate.

### Organizations, collections and membership

The client already contains organization and collection services under:

- bitwarden-clients/libs/admin-console/src/common/organization-user
- bitwarden-clients/libs/admin-console/src/common/collections
- bitwarden-clients/libs/common/src/admin-console
- bitwarden-clients/libs/common/src/vault

These services model organization membership, encrypted organization keys, collections, cipher assignment and synchronization. Employees decrypt permitted organization data on their own clients. This supports organization-owned vault items and employee-specific collections, but it does not give the CEO a plaintext copy of every employee's private key.

## 2. What SPR changed or duplicated

The pinned client changes after c16b343 are limited to the managed experimental path:

- apps/browser/src/autofill/fido2/background/fido2.background.ts
- apps/browser/src/autofill/fido2/services/managed-fido2-authenticator.service.ts
- apps/browser/src/autofill/fido2/services/managed-fido2-authenticator.service.spec.ts
- apps/browser/src/background/main.background.ts

The managed service added a company-origin connection, server candidate lookup, exact account selection, server-generated key creation, server-generated attestation, server-side assertion signing, approved-device proof, managed operation endpoints, diagnostics and cleanup.

These changes were introduced to pursue central company custody and server-side revocation. They are the source of the current provider-compatibility risk. The normal Bitwarden path remains available when managed mode is disabled.

The enterprise backend independently duplicates credential lifecycle records, assignments, employee permissions, device/session authorization, protected private-key custody, managed registration and managed assertion. The management features are useful, but the central authenticator portion duplicates functionality that Bitwarden already implements and has not achieved Microsoft/PSN provider acceptance.

## 3. Bitwarden server integration assessment

The workspace contains the Bitwarden client checkout but no Bitwarden server checkout. This audit therefore cannot make source-level claims about the current server implementation or server licensing beyond the client repository's documented relationship to bitwarden/server.

The client README identifies the server as the API, database and Docker backend. A proper server audit requires a separately pinned, authorized bitwarden/server checkout and its license/branding files.

Reusing a supported Bitwarden organization architecture would provide organization membership, encrypted organization keys, collections, cipher assignment, synchronization, client caching and offline behavior, and existing administration flows.

It would not provide guaranteed CEO plaintext access to employee private keys, guaranteed deletion from every client, provider-side revocation of existing sessions, or immediate invalidation of a passkey copied before employee removal.

The existing SPR backend should remain independent until a server checkout, API contract, deployment model and licensing review justify integration.

## 4. Requirements and original architecture

| Requirement | Reuse result | Limitation |
|---|---|---|
| Independent employee accounts | Organization membership plus SPR identities | Two identity planes need a reviewed link |
| Employee passkey assignments | Organization collections and cipher access | Employees cache authorized encrypted data locally |
| Company ownership | Organization-owned ciphers and collections | Ownership is not CEO plaintext key custody |
| CEO administration | Organization admin plus SPR management | Capabilities require licensing verification |
| Employee suspension | Revoke organization access and SPR sessions | Existing local cache/provider sessions may persist |
| Automatic exact selection | Existing SPR resolver over eligible candidates | Must remain inside current vault eligibility |
| Microsoft compatibility | Original Bitwarden authenticator | Provider acceptance depends on supported flow |
| PSN compatibility | Original Bitwarden authenticator | Provider acceptance still needs a controlled test |
| Central server signing | Not provided by original architecture | Requires experimental authenticator and review |

## 5. Architecture comparison

### A. Existing SPR backend with original Bitwarden authenticator

Reuse all original Bitwarden FIDO2, vault, organization and collection services, the current resolver, and the current SPR employee, permission and audit backend.

Required changes are limited to keeping central signing disabled, adding an authenticated non-secret metadata bridge after successful Bitwarden registration, labeling records as externally held, and making assignment/status limitations explicit.

This is the smallest change and has the best provider prospects because Microsoft and PSN see the original supported Bitwarden authenticator. Its limitation is that SPR sees metadata rather than the private key and cannot delete the provider credential.

### B. SPR management integrated with self-hosted Bitwarden

Reuse Bitwarden organization membership, collections, vault synchronization and client services. This requires a pinned server checkout, a supported organization/API integration, identity linking, migration review, deployment review, backup review and licensing/branding review.

This reduces custom vault logic and has strong provider prospects, but it is a substantial integration and operational project. Organization ownership still does not mean CEO plaintext custody.

### C. New company-controlled credential architecture

Reuse selected FIDO2 and cryptographic utilities while maintaining central key custody. This requires a reviewed authenticator identity, provider compatibility, recovery, signing, revocation and independent security review.

It has the highest maintenance and security burden. It currently fails to obtain Microsoft managed provider acceptance and must not impersonate Bitwarden or claim Bitwarden's authenticator identity.

## 6. Licensing and branding

The client repository states that code is GPLv3 unless a header or path says otherwise. Commercial modules under bitwarden_license are covered by the Bitwarden License. The inspected Bitwarden License grants internal development and internal testing in a non-production environment and restricts distribution, transfer, alteration of marks and competing products.

The repository also states that no Bitwarden trademark, service-mark or logo rights are granted and that trademark use must follow Bitwarden guidelines.

Before employee distribution, classify every reused file, satisfy GPL obligations, review corresponding-source and notice requirements, obtain permission for any commercial module, and handle Bitwarden branding separately. This report is not legal advice and does not grant distribution permission.

## 7. Minimal proof of concept

The minimal supported POC should keep Fido2AuthenticatorService unchanged for registration and assertion, keep resolveSmartPasskey unchanged except for existing resolver behavior, and add only a non-secret external credential metadata event after the original authenticator returns successfully.

The event may contain RP ID, HTTPS origin, account label, company session context and a deduplication-safe identifier. It must never contain private keys, passwords, challenges, raw WebAuthn responses, cookies or recovery codes.

The server should store an externally held record and the CEO dashboard should show assignment, state and provider-removal limitations. Central signing endpoints remain disabled.

## 8. Validation status

- Original personal-vault automatic resolver: working in prior tests.
- Native Microsoft registration and sign-in: passed in the authorized baseline.
- Native/non-managed PSN registration and sign-in: passed in prior tests.
- Managed Microsoft provider retention: failed/unverified.
- Managed PSN provider retention: unverified.
- Bitwarden source reuse audit: complete.
- Bitwarden server source audit: blocked because no server checkout is present.
- External metadata bridge: implemented in the enterprise API and managed extension path; targeted extension tests pass.
- Independent security/protocol review: outstanding.

### 8.1 Implemented reuse path

The managed connection now advertises `credentialMode: external`. In that mode:

- registration delegates entirely to Bitwarden's native `Fido2AuthenticatorService.makeCredential`;
- after native registration succeeds, the extension sends only RP ID, HTTPS origin and account label to SPR;
- SPR stores an active metadata/assignment record with no `ProtectedPasskeyRow` and no signing key;
- authentication first re-checks the approved company session, employee permission, exact website rule and (when metadata exists) the assigned account, then delegates to native `Fido2AuthenticatorService.getAssertion`;
- old connections without a mode are upgraded from the authenticated `/managed/status` response;
- central signing endpoints remain available only as isolated experimental code and are not used by the external mode.

The API also gates every central operation behind the explicit staging-only
`SPRE_ENABLE_CENTRAL_AUTHENTICATOR=true` switch. With the normal staging configuration
the status is `credentialMode: external`, central registration/assertion operations return
`managed_disabled`, and only the native Bitwarden bridge is active.

The CEO UI labels these records as native Bitwarden credentials with SPR ownership metadata and explains that disable/delete actions do not remove provider credentials or existing provider sessions.

Targeted extension tests cover native assertion authorization and metadata recording. The browser production build completed successfully with existing unused-entry warnings. The enterprise C# build could not run on the development machine because it has only the .NET 8 SDK while the project targets .NET 10; this requires the staging/build host's .NET 10 SDK for final server verification.

## 9. Final recommendation

Adopt approach A first: retain the existing SPR backend and use the original Bitwarden authenticator for all real provider operations. Add only the metadata bridge and external-record UI needed for CEO management.

Do not migrate to a Bitwarden server fork until a separately authorized server checkout and licensing review demonstrate a clear operational benefit. Do not continue modifying the central managed authenticator to chase Microsoft or PSN acceptance without independent protocol evidence.

Central custody is a separate product and security requirement. It cannot be obtained merely by putting metadata in an SPR database or by using Bitwarden organization collections.

