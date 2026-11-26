# SPR Enterprise security review package

Update 2026-11-27: review scope now includes implemented MFA, device-bound sessions, protected company key custody, full recovery and the extension's managed portal transport. The original source-only descriptions below are superseded by [ADR-014](../docs/decisions/ADR-014-managed-authenticator-boundary.md) and the [current evidence report](enterprise-completion-run-2026-11-27.md).

Prioritize whether the fresh company-origin authenticator proof, protected operation envelope and trusted extension correctly justify external UP/UV for this logical remote authenticator. Test modified clients, origin substitution, proof replay, operation substitution, concurrent revocation, recovery rollback, server/operator compromise, extension messaging/tab confusion and unsupported providers. Source: `enterprise/src/Spre.Application/{MfaService,DeviceService,ManagedCredentialService,ManagedPolicyService,SessionService}.cs`, API endpoint modules, `RecoveryBundleTool.cs`, and the managed FIDO2 service/content bridge in the browser fork. The container runs locally; Strix remains unconfigured and no independent assessment has occurred. Provider/session limits are explicit in the UI/runbooks.

## Historical review package

Status: prepared for an independent reviewer; no independent review completed. This package contains no account credentials, private keys, or live authentication responses.

## Assets and scope

- Browser extension: pinned `bitwarden-clients/` at `db029043d21a970b150468e8fc6641a56d591239`. Existing WebAuthn client validation is in `libs/common/src/platform/services/fido2/fido2-client.service.ts`; authenticator key generation/signing and SPR selection are in `fido2-authenticator.service.ts` and `smart-passkey-resolver.ts`.
- Local management service: `enterprise/src/Spre.Api`, `Spre.Application`, `Spre.Persistence`, and `Spre.Domain`. The API currently binds to loopback; SQLite holds identity, session, audit, assignment, and credential metadata. It holds no passkey private keys.
- Dashboard: `enterprise/src/Spre.Api/wwwroot`. Its session token is kept in memory; API authorization is server-side.
- Backup utility: `enterprise/tools/Spre.Backup`. It encrypts a SQLite snapshot and restores to a new path. Temporary plaintext files exist during processing.

## Required architecture decision

Determine whether a server-held organizational authenticator can be added while preserving browser-validated origin/RP ID, user presence, user verification, cancellation, site policy, employee identity, device authorization, and online revocation. A generic endpoint accepting an arbitrary challenge or client-data hash for signing is unacceptable. The owner has authorized development, but this review must establish whether the proposed design is safe enough to implement and test with disposable company accounts. The current service does not implement that design.

## Threats to evaluate

1. An employee modifies extension requests to access another member's credential or an unrelated organization.
2. A compromised or cloned employee device submits assertions outside a real user-initiated browser ceremony.
3. An attacker changes reported origin, RP ID, user-presence, or user-verification state before a server-held key is used.
4. A replayed or delayed request succeeds after session, assignment, device, employee, or credential revocation.
5. A server, database, backup, operator, or recovery compromise exposes one or many organizational passkeys.
6. A completed PlayStation or Microsoft session remains usable after internal revocation; the product must not claim otherwise.
7. A local offline vault cache or exported organization item survives deprovisioning under a client-held alternative.
8. Two concurrent transfers or state changes produce stale authorization or incomplete audit.
9. A malformed API request bypasses validation, leaks account existence, or causes an unhandled exception.
10. Backup or restore leaves recoverable plaintext or accepts a tampered snapshot.

## Evidence available now

- Domain checks: 12 assertions; persistence checks: four constraints; application checks: 44 assertions; backup checks: six assertions.
- API and backup tool builds: zero warnings/errors in the latest local run.
- HTTP smoke: administrator login, onboarding, own-vault isolation, employee denial, admin reauthentication, and suspension passed.
- Resolver targeted Jest suite: five tests passed for exact selection and safe ambiguity/no-match outcomes.
- Live provider compatibility, authenticated dashboard accessibility, remote deployment, MFA, device enforcement, and central key custody have not been tested.
- Automated Strix run unavailable locally: `strix` is not installed and Docker daemon is unavailable. No cloud source upload or external scan was performed.
- `enterprise/research/Spre.WebAuthn.Proof` passed eight synthetic assertion checks. It has no network endpoint, stored key, registration flow, trusted presence/verification proof, or provider test. Review whether and how a real browser ceremony and device can be bound to a server-held key before reusing any of its mechanics.

## Reviewer deliverables requested

- A written custody and authenticator decision, including rejected alternatives and their specific trust-boundary failures.
- An independently reproducible threat model and code findings with severity, affected paths, proof or counterexample, and remediation criteria.
- Review of key generation, encryption, backup/recovery, device identity, request binding, user-presence/verification claims, authorization freshness, audit, and failure behavior before any real credential is stored centrally.
- A controlled test plan for disposable company-owned PlayStation and Microsoft accounts, separately reporting registration and authentication results for each provider/account type.
- A release recommendation that explicitly distinguishes local prototype, staging, and production readiness.
