# Security policy

**Status · Proposed for owner review**

## Trust model

The browser and upstream WebAuthn code validate the request, RP and origin. The current Bitwarden account and access state determine vault eligibility. Extension-controlled UI owns confirmation. Page-supplied account data is an untrusted hint. Only the existing credential provider operates on private keys. Any unsupported context can fall back for an independently validated request.

| Threat | Required protection |
| --- | --- |
| Phishing or origin confusion | Retain upstream origin, RP and request-option validation. Use reviewed service adapter boundaries. |
| Page script or misleading field | Bound and validate the hint, keep it advisory and confirm in extension-controlled UI. Keep matching results private to the extension. |
| Wrong account or ambiguous metadata | Compare exact eligible fields and require user choice where identity is uncertain. |
| Cross-tab, frame or document confusion | Bind each hint and selection to the browser-identified context and the active request. |
| Stale state, rapid changes or cancellation | Clear outdated proposals, discard stale async work and check current state at handoff. |
| Session, vault or collection changes | Rely on current upstream eligibility and invalidate request grants and index views when relevant state changes. |
| Vault lock and lifecycle loss | Clear resolver state on lock, logout, switch or worker restart. Preserve normal unlock and verification. |
| Leakage through logs, messages or fixtures | Allowlisted codes, development-only local diagnostics, and synthetic fixtures. |
| Dependency compromise or extension tampering | Review dependencies and provenance, protect release artifacts and verify distribution integrity. |
| Unmanaged or compromised device | Treat client controls as limited to the client trust model. Managed-device enforcement is a follow-on project. |
| Revoked employee access or existing site sessions | Respect effective synchronized access. Existing website sessions and site recovery require separate governance. |

## Security invariants

| ID | Invariant |
| --- | --- |
| SEC-001 | Email serves as a selection hint and never authorizes credential access. |
| SEC-002 | Private keys stay in existing protected credential services. |
| SEC-003 | Preserve all required confirmations, user presence and user verification. |
| SEC-004 | Selection stays within the current valid request and current eligible candidate set. |
| SEC-005 | Ambiguous results always require manual choice. |
| SEC-006 | Diagnostics contain only approved non-identifying operational data. |
| SEC-007 | Vault lock and active account state apply throughout the request. |
| SEC-008 | Employee settings cannot disable mandatory permission or security checks. |
| SEC-009 | Reject invalid requests and limit fallback to independently valid requests. |
| SEC-010 | Report resolver matching and site authentication as distinct outcomes. |

## Diagnostics and evidence

Use a development opt-in and a bounded local mechanism with approved retention and clearing rules. Candidate values, counts, raw origin or page URLs, emails, vault item and credential identifiers, raw messages, exception payloads, account inventories, raw WebAuthn responses, passwords, private keys, vault keys, cookies and tokens are excluded. Record only fixed event names and outcome codes. Proposed examples are `resolution_finished` with `unique_match`, `fallback_standard` or `invalid_context`. Diagnostic failures must leave authentication and cleanup behavior intact.

Keep test accounts and private data out of source, reports, screenshots and prompts. Use synthetic fixtures for automated security tests and owner-authorized accounts for compatibility tests. Report and triage security findings privately and refer upstream-sensitive findings through its official reporting channel.

## Secure configuration, recovery and incident response

Use the upstream settings and secret-management mechanisms. Do not add credentials to configuration, source control, fixtures or build arguments. Request only the browser permissions required by the approved adapter. Keep diagnostics disabled or redacted by default and document clearing and retention. The resolver has no separate credential backup. Protect and recover vault data through existing Bitwarden procedures, and keep any test exports disposable and outside source control. If a secret, private key, raw request or personal inventory is exposed, stop distribution of the affected artifact, preserve minimal evidence without copying the secret, notify the owner through the approved private channel, rotate or revoke the affected material through the responsible upstream or platform process, and record the incident without sensitive content. Revalidate the pinned source, dependencies and build artifacts after containment.

See the [context lifecycle and selection policy](ARCHITECTURE.md), [verification matrix](TESTING_POLICY.md) and [Bitwarden security reporting](https://github.com/bitwarden/clients/security).
