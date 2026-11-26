# Architecture

**Version 0.1.0 · Proposed · Upstream integration points require Phase 02 verification**

## System boundary

```mermaid
flowchart LR
    Page["Sign-in page<br/>Account hint"] --> Context["Extension context detector and validator"]
    Request["Browser and Bitwarden<br/>Validated WebAuthn request"] --> Context
    Request --> Eligible["Bitwarden<br/>Eligible authorized candidates"]
    Context --> Resolver["SPR<br/>Metadata index and exact-match policy"]
    Eligible --> Resolver
    Vault["Existing encrypted vault"] <--> Eligible
    Resolver --> UI["Extension confirmation or stock picker"]
    UI --> Auth["Existing Bitwarden<br/>Verification and assertion"]
    Auth --> RP["Relying party"]
    Resolver --> Diagnostics["Local redacted outcomes"]
```

SPR proposes a selection after upstream request validation and candidate discovery. Bitwarden's existing path owns verification, access to the private key, signing, and assertion delivery. The site receives the normal WebAuthn response. Matching data, candidate counts, and diagnostic outcomes stay in the extension. Account matching has no new storage or network dependency. Vault unlock and sync use existing services.

| Layer | Responsibility |
| --- | --- |
| Presentation | Settings, selected account, confirmation and fallback |
| Browser integration | Gather a hint and bind it to the verified request |
| Application | Coordinate checks, resolution, cancellation and handoff |
| Domain | Determine the exact-match outcome from available eligible metadata |
| Infrastructure | Adapt existing browser, vault, settings and WebAuthn services |
| Security | Enforce context and authorization boundaries at selection and handoff |
| Diagnostics | Emit redacted operational outcomes behind a development setting |

## Modules

| ID | Module | Contract |
| --- | --- | --- |
| M01 | Login Context Detector | A reviewed service adapter proposes a temporary account hint from a supported sign-in flow. Treat all page-derived values as untrusted. |
| M02 | Context Validator | Bind the hint to the browser-identified tab, frame and document, caller origin, upstream-resolved RP ID, request identity and current vault session. Validate freshness and discard mismatched hints. |
| M03 | Credential Index | Keep an in-memory lookup of minimal account-match metadata scoped to the active unlocked vault. Intersect lookups with current upstream candidates. Invalidate on account switch, lock, logout, relevant item changes, sync or permission changes. |
| M04 | Smart Matching Engine | Compare the normalized hint with eligible account identifiers. Return the cardinality and eligible opaque references. Keep matching independent of Angular, browser APIs and the DOM. |
| M05 | Permission Validator | Consume current Bitwarden eligibility and use rights, including organization and collection access. Use the current upstream state at selection and handoff. |
| M06 | Selection Policy | Apply the effective mode and return the decision and sanitized reason. |
| M07 | Bitwarden Integration Adapter | Use the supported extension seam to present a proposal or invoke the stock path. Pass only a currently eligible selected reference to the existing authentication flow. |
| M08 | Settings and User Interface | Show modes, reviewed services, confirmation and safe fallback in extension-controlled views. |
| M09 | Diagnostics | Record allowlisted local event and outcome codes without secrets or identifying metadata. |

## Login context and request lifetime

1. Use browser-provided sender metadata and the upstream validated WebAuthn request as authority for document identity, origin and RP ID. Never derive the RP ID from the email domain or accept origin identifiers from page payloads. Verify supported service origin and RP combinations in Phase 07.
2. Scope a page hint to its originating tab, frame and document. Bind it once to the current request and vault session. The first-release planning assumption is no transfer of hints across documents, origins or frames. Redirects and cross-origin frames lacking an approved same-request binding use upstream selection if the underlying request independently passes validation. Phase 03 will confirm browser metadata availability, expiry, request identity and redirect handling.

The Microsoft sign-in prototype makes a narrow exception to the single-document assumption: a visible identifier from a top-level `https://login.microsoft.com` or `https://login.microsoftonline.com` page is held in extension worker memory for up to two minutes and may be used by a later top-level WebAuthn request from either recognized Microsoft sign-in origin in the same tab. It is consumed when the request ends and replaced when the identifier field changes. A worker restart or unrecognized origin loses the hint and uses the ordinary picker. This does not map different account aliases or change credential eligibility. Live flow and lifecycle verification remain pending.
3. Discard hints on navigation or document replacement, account-field change, vault session change, request replacement, cancellation, timeout, expiry or extension worker restart. If the browser or upstream lifecycle cannot establish freshness or identity, use the stock flow for a still-valid request. Account changes discard the current proposal and require current eligible data before a new choice.
4. Revalidate the active request and selected credential before advancing from confirmation into upstream authentication. A changed vault or permission state invalidates the proposal and requires a fresh eligible list. An invalid or ended request stops. Cancellation is terminal for that resolver attempt.

Chromium documents browser-supplied message sender metadata and a lifecycle in which service-worker state may be lost. The selected baseline will determine the usable identity and lifecycle APIs. [Chrome MessageSender](https://developer.chrome.com/docs/extensions/reference/api/runtime#type-MessageSender) · [Extension service worker lifecycle](https://developer.chrome.com/docs/extensions/develop/concepts/service-workers/lifecycle)

## Credential resolution

The resolver can only narrow the current Bitwarden candidate set. Upstream retains origin, RP ID, request options, including a nonempty `allowCredentials` list, and verification semantics. Apply vault access and effective settings before comparing identifiers. Keep the index advisory and recheck an intended selection against the current upstream context at handoff. A filtered result that contains only one candidate still requires the normal confirmation and verification flow. [W3C Web Authentication](https://www.w3.org/TR/webauthn-3/#sctn-verifying-assertion)

Proposed comparison rule for Phase 04 review: accept a bounded, single email identifier and compare it by literal exact equality. No case folding, whitespace trimming, plus-tag handling, dot equivalence, alias mapping or other canonicalization is approved yet. Any canonicalization requires a named rule, service evidence and tests before it can affect preselection. Ambiguous parsing, unsupported formats such as internationalized identifiers under this initial rule, and absent metadata use standard selection. Use existing passkey account metadata if the selected revision establishes its relationship to the credential. A vault title, website-supplied user handle and unrelated vault username cannot stand in for confirmed credential-bound metadata. Candidate identity comes from upstream credential references. Repeated representations of the same credential count once only when their identity and metadata agree. Conflicting records require manual selection.

Apply this decision table in order. Invalid request and ended request rows take precedence whenever state changes.

| Situation | Required behavior |
| --- | --- |
| Invalid origin or invalid authentication request | Reject through the upstream validation path. |
| User cancels or the request ends | Stop and clear the attempt. |
| Vault locked | Invoke normal unlock. Revalidate the current request and use a fresh account and vault context after unlock. |
| Resolver disabled, service unsupported, or standard mode selected | Use standard Bitwarden selection for the valid request. |
| Hint missing, expired, uncertain or incompatible with the current request | Discard it and use standard selection if the request remains valid. |
| Unauthorized candidate | Exclude it from the entire selection path. Continue using currently eligible candidates only. |
| One exact match in preselect mode | Show the proposed account and wait for the normal confirmation. |
| One exact match in suggest mode | Highlight it without selecting it. The user explicitly chooses an eligible credential. |
| Multiple exact matches or conflicting records | Require user choice within the eligible list. |
| No exact authorized match | Show a generic extension-only no-match message and offer the stock picker if other eligible candidates exist. Preserve the upstream no-eligible-credential path otherwise. |
| Internal resolver failure | Clear the resolver decision and invoke the stock flow only when the independently validated request is active. Preserve upstream checks. |

## Data and ownership

| Model | Minimum content | Location and lifetime |
| --- | --- | --- |
| LoginContext | Account hint, request binding, expiry | Extension memory until invalidation or request completion |
| CredentialMetadata | Canonical match identifier, RP scope and opaque upstream reference | Current unlocked vault index in memory |
| ResolutionRequest | Validated context, current eligible candidate view and effective settings | Request lifetime in the extension |
| ResolutionResult | Decision, sanitized reason and eligible opaque reference if needed | Extension-controlled request and UI state |
| ResolverSettings | Enablement, mode, approved service preferences and diagnostics setting | Existing settings infrastructure, subject to policy |
| AuthorizationContext | Upstream account and access state or existing reference to that state | Existing vault and organization services |
| DiagnosticEvent | Allowlisted event and outcome codes | Restricted local development diagnostics |

Private keys, credential IDs and stored usernames remain in the existing Bitwarden vault records. Working references stay local to the request and index. Discard invalidated state and any pending index rebuild against older vault state. The index must not let a stale asynchronous rebuild replace newer vault data. Index build strategy, revision signaling, memory use and performance require validation in Phases 02–05 and 08.

## Review questions

- Can the selected revision expose a narrow candidate-selection seam while retaining all upstream checks and supported authentication modes?
- Which passkey metadata can Bitwarden supply per credential, and does it reliably carry the service account identifier?
- Can the supported PSN and Outlook flows provide a fresh hint in the same browser document? Revisit the proposed scope if normal flows require crossing documents.
- What expiry, defaults, metrics retention and browser support floor fit the verified baseline?

See the [security policy](SECURITY_POLICY.md), [interface standards](INTERFACE_STANDARDS.md), [proposed decisions](decisions/), and [test policy](TESTING_POLICY.md).

## Current prototype

The workspace contains a dependency-free implementation of the domain boundary in src/domain/resolver.ts and a verified integration prototype in the pinned Bitwarden checkout. The upstream path carries a bounded account hint from the browser content script, resolves it only against the already eligible RP-scoped vault candidates, and presents a unique exact match as a proposal in the existing picker. Verification, reprompt, vault access, signing and WebAuthn response delivery remain owned by Bitwarden. Missing, approximate, cross-RP or ambiguous matches use the normal picker. The source map and validation evidence are recorded in reports/phase-02-upstream-analysis.md.
