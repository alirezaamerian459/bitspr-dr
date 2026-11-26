# Phase 02 — Upstream source analysis and integration

Status: Implemented prototype. Date: 2026-11-24.

## Source boundary

The official Bitwarden Clients repository was cloned into `bitwarden-clients/` after the user authorized full implementation. The checkout is on `main` at commit `a8ae40457f227094fe1fd7484edc478a2a3c6f52` (2026-11-24). The source checkout remains a separate upstream worktree; SPR changes are limited to the FIDO2 files listed below.

The checkout's root license notice states that default source is GPL-3.0 and that `/bitwarden_license` is governed by the Bitwarden License v1.0. The modified paths are in the default open-source tree. Redistribution, branding and any future commercial-boundary changes still require a separate license review.

## Verified request path

1. `apps/browser/src/autofill/fido2/content/fido2-page-script.ts` intercepts page WebAuthn calls.
2. `apps/browser/src/autofill/fido2/content/fido2-content-script.ts` validates the page message context and forwards it to the extension.
3. `apps/browser/src/autofill/fido2/background/fido2.background.ts` validates the sender/tab and invokes `Fido2ClientService`.
4. `libs/common/src/platform/services/fido2/fido2-client.service.ts` validates origin/RP ID and constructs the authenticator request.
5. `libs/common/src/platform/services/fido2/fido2-authenticator.service.ts` finds the already eligible vault candidates, then invokes the SPR resolver.
6. `apps/browser/src/autofill/fido2/services/browser-fido2-user-interface.service.ts` carries a preferred cipher into the existing picker.
7. `apps/browser/src/autofill/popup/fido2/fido2.component.ts/html` proposes the matching credential while retaining the complete picker and existing verification/reprompt path.

## Implemented behavior

- The content script reads a bounded account hint from visible, unambiguous email inputs only for get-assertion requests. On Sony's passkey screen it reads the displayed Sign-In ID inside the sign-in panel.
- The hint is advisory and never changes WebAuthn options, RP validation, candidate lookup, or key custody.
- The resolver compares the hint by exact literal equality with the credential-bound `userName` among the current RP-eligible candidates. It does not fall back to an unrelated login username.
- A unique exact match is preselected. Missing, approximate, cross-RP and duplicate matches remain on the normal manual picker path.
- The popup shows the proposed passkey's vault item name and credential-bound account beside the **Log in with passkey** button. Other eligible credentials, user verification and master-password reprompt remain in the existing flow.
- Chrome MV3 registration refreshes run in sequence. The background updates existing WebAuthn registrations in place and registers missing scripts.
- The authenticator records only a redacted resolver outcome code (`preselect`, `ambiguous`, `no-match` or `missing-hint`) through the existing log service; account identifiers and credential IDs are not logged by the resolver.
- Conditional mediation receives the context but does not bypass the existing active-request manager.

## Validation

- Root dependency-free prototype: 14 tests passed with `npm test`.
- Upstream targeted suites passed: `smart-passkey-resolver.spec.ts`, `fido2-authenticator.service.spec.ts`, `fido2-client.service.spec.ts`, `fido2.background.spec.ts`, and `fido2-content-script.spec.ts`.
- Browser/background/content targeted suites: 61 assertions passed.
- `tsc --project libs/common/tsconfig.json --noEmit` passed.
- `tsc --project apps/browser/tsconfig.json --noEmit` passed.
- ESLint and Prettier passed for all changed upstream files.
- `npm run build:chrome --workspace @bitwarden/browser` completed and produced `apps/browser/build/`.

### Regression checks for the PSN picker

- The six targeted FIDO2 suites passed 157 tests, with two skipped and three marked todo. Coverage includes adjacent Sony markup, hidden or conflicting account fields, overlapping Chrome registration refreshes, and retry after registration failure.
- Browser TypeScript checks passed. Sony parser coverage uses synthetic DOM fixtures. Preselection with a live PSN account still needs verification.
- The staged Chrome production build completed. The manifest, WebAuthn scripts, background worker and confirmation popup were verified before the bundle replaced the existing local `apps/browser/build/` directory.

## Remaining gates

This is not a release claim. Live PSN and Outlook/Microsoft 365 compatibility, browser matrix coverage, license/distribution review, packaging/signing and deployment remain separate authorized work.

## Microsoft sign-in context prototype

The owner supplied a screenshot of the Microsoft passkey prompt at `login.microsoft.com` with no visible sign-in identifier, plus a description of entering the identifier on an earlier page at `login.microsoftonline.com`. The content script now observes a single visible email-valued text/email field on either recognized Microsoft sign-in origin and sends only that bounded identifier to the background. The background keeps it in memory under the browser-attested tab ID for two minutes, accepts it only from the top frame of a recognized Microsoft sign-in origin, and consumes it at the end of the next passkey request. The existing resolver still compares literal credential-bound usernames only among upstream-eligible RP candidates; no alias mapping was added. The normal picker remains for missing, stale, ambiguous and nonmatching hints.

The isolated browser could not open Microsoft's public sign-in page (`agent-browser open https://login.microsoft.com/` returned `CDP response channel closed`), so the current DOM and real account behavior are not verified. The supplied screenshot shows the later passkey page only. Authorized live Outlook tests remain pending. The captured address must literally equal the passkey credential's `userName`; a Gmail/Outlook alias pair is not mapped automatically. The email shown in Bitwarden's normal picker may be the login item's username rather than the passkey credential's username.

Verification on 2026-11-26: 78 tests passed across four browser FIDO2 suites (content hint, content script and background), browser TypeScript `tsc --noEmit` passed, ESLint on the affected source/test files passed, `git diff --check` passed, and the production Chrome MV3 webpack build completed with no errors. The staged manifest, background worker and FIDO2 content/page scripts existed, and compiled Microsoft capture markers were present. The staged build replaced the local unpacked Chrome build folder; the prior build is backed up under `.local/prev-chrome-build-20261126-microsoft-online`. A first Jest invocation with an incorrect nonexistent suite path reported that missing file; the corrected four-suite invocation passed. No real Microsoft account or alias sign-in was executed, and Chrome has not been reloaded or observed after this build.
