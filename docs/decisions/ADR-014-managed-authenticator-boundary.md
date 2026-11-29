# ADR-014 — Experimental organization-held authenticator

Status: implemented for isolated development under the owner's repeated implementation authorization. Production protocol acceptance remains open.

## Decision

Keep the existing Bitwarden authenticator unchanged when administrator-managed company mode is absent. In company mode, the validated WebAuthn client passes complete client data to the company transport. The server accepts only an explicitly approved exact HTTPS origin and RP pair, active MFA session, approved authenticator-bound session, effective employee permission and eligible organizational credential. An email hint can narrow eligible candidates by ordinal exact username; it cannot grant access.

The server prepares a two-minute, single-use operation. Its protected envelope binds the external request, employee, session, approved authenticator, operation type and approval challenge. The company page displays the account, RP and origin, then requires a fresh native WebAuthn assertion with user presence and verification at the company origin. The pinned client leaves that origin to the browser's native authenticator to avoid recursion. Completion verifies this proof with Fido2 4.3.3 and rechecks authorization transactionally before creating or using a key. Replay, cancellation, expiry and revoked authorization deny the operation. No arbitrary hash-signing or private-key export endpoint exists.

Server-generated P-256 private keys are protected with ASP.NET Core Data Protection under organization and credential purposes. Only public WebAuthn registration/assertion results return to the client. Registration uses ES256 and none attestation. These software credentials report backup eligibility, no claimed successful backup and no maintained signature counter. The implementation is a logical remote authenticator, with a separate company-origin verification ceremony; it is not a hardware authenticator or an assertion that the external provider supports this arrangement.

## Trust and limits requiring review

- The extension and organization server are trusted to preserve the external request context. A company authenticator proves an approved account authorized an operation; it does not independently attest that a remote site's request came from an untampered browser. A modified employee client can misrepresent context. Exact RP policy and displayed consent constrain this, but independent review must assess whether these controls are sufficient and whether setting external UP/UV is justified for this logical authenticator.
- The server operator can use the protection certificate and key ring to decrypt organizational keys. This is central software custody, not zero knowledge, HSM protection or cryptographic protection against the host administrator.
- Approved company authenticators must have the backup-eligible flag unset. This limits known syncable authenticators, but does not establish hardware provenance or make a device unclonable. Physical-device tests remain open.
- The server does not observe the provider's final registration result. A locally active key is labelled with website registration unverified. Attestation requirements, unsupported algorithms, authenticator policies, browser limits and provider acceptance can prevent use.
- Revocation denies subsequent company operations. An operation completed before revocation and existing provider sessions cannot be withdrawn by this service. Provider recovery methods and legacy passkeys remain separate controls.
- Broad manual selection is capped at 100 eligible candidates and fails explicitly above the cap. Exact-hint lookup runs across the full authorized query before the limit, so truncation cannot turn duplicate exact matches into a unique match. No million-record capacity claim is made.

## Recovery and release

Full recovery bundles contain the database, certificate-protected key ring and protection certificate inside authenticated encryption. Restore forces a designated administrator through a new temporary password and MFA enrollment, suspends other accounts and revokes devices, sessions and pending operations before reconciliation. Seven-day credential deletion removes the live protected key only; backups and provider records require their own retention/offboarding process.

The protected P-256 private-key payload uses the SEC1 `ECPrivateKey` encoding for reliable
cross-platform import (including Windows CNG); the service still accepts legacy PKCS#8 records
when the platform supports them. This is a serialization choice only: the curve, Data Protection
purpose binding and response boundary are unchanged.

Managed endpoints are disabled by default and can be enabled only with explicit HTTPS staging configuration. Compatibility testing, independent protocol/security review, dependency review, release licensing and operator recovery rehearsal remain acceptance gates. This decision supersedes the earlier planning-only restriction in ADR-012 for authorized development; it does not declare feasibility or production approval complete.

Sources: [WebAuthn](https://www.w3.org/TR/webauthn-3/), [Fido2 implementation](https://github.com/passwordless-lib/fido2-net-lib), [Data Protection](https://learn.microsoft.com/en-us/aspnet/core/security/data-protection/configuration/overview?view=aspnetcore-10.0).
