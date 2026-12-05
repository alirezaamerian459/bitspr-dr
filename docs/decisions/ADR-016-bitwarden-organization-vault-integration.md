# ADR-016: Bitwarden organization vault integration boundary

Status: proposed; owner approval required before implementation  
Date: 2026-12-05

## Context

SPR currently owns employee identity, authorization, assignment, policy and audit metadata. The checked-out Bitwarden code is the client repository. It does not provide the Bitwarden Server organization, collection, cipher, organization-key or synchronization services required to make an organization-owned vault.

The current SPR `CredentialRow`/`AssignmentRow` model is intentionally not treated as a replacement for Bitwarden encrypted ciphers. Changing an assignment changes SPR authorization metadata only; it does not move a passkey, re-encrypt a cipher, or change provider registration.

The official Bitwarden Server repository contains organization users, collections, groups, ciphers and synchronization infrastructure. Its licensing is mixed: core server code is AGPL-3.0, while selected `bitwarden_license` modules are source-available and may require a paid subscription for production use. The exact server revision and license inventory must be pinned before integration.

## Decision proposal

Use supported Bitwarden organization vaults and collections as the credential authority. Keep SPR as a separate management/policy/audit layer connected through documented, authenticated interfaces. Model:

- `Company Public Vault` as a real Bitwarden organization collection with active-member access;
- one restricted organization collection per employee where required;
- CEO administration through supported organization roles/permissions;
- SPR records as references and authorization metadata, never as a second cipher store;
- native Bitwarden clients as the only passkey cryptographic and WebAuthn implementation.

Transfers change collection membership/access for an existing organization-owned cipher. SPR reports completion only after the Bitwarden server confirms the change and a subsequent sync/reconciliation observes the expected state.

## Consequences

Positive:

- no private-key extraction or replacement authenticator;
- existing Bitwarden encryption, sync and WebAuthn behavior remains authoritative;
- organization ownership and collection access have established semantics;
- employee offboarding can remove organization access without pretending to erase provider sessions.

Limitations:

- employees may retain cached encrypted organization data or previously copied credentials;
- provider-side passkey deletion and existing provider sessions require separate workflows;
- SPR cannot promise exclusive plaintext custody or universal revocation;
- deployment now requires a compatible Bitwarden Server and its operational dependencies, not only the current SQLite SPR service;
- licensing, branding and commercial-module terms require review before employee distribution.

## Alternatives rejected

- **SPR metadata-only public vault:** rejected because it cannot transfer actual Bitwarden credentials.
- **Central SPR signer/private-key custody:** rejected for normal operation; it bypasses the established client vault boundary and remains disabled.
- **Private-key extraction from employee vaults:** rejected as unsafe and incompatible with the existing security boundary.

## Required approval and evidence

Before implementing the migration:

1. Pin and review the Bitwarden Server revision and all files/modules used.
2. Confirm the AGPL/Bitwarden-license distribution and production terms with the owner/legal reviewer.
3. Deploy an isolated Bitwarden organization test instance with disposable credentials.
4. Specify the supported API/sync bridge and failure/reconciliation semantics.
5. Obtain owner approval for the architecture and a rollback plan.

Until these gates pass, SPR must not label its current virtual vaults or assignment transfers as company-owned credential transfers.
