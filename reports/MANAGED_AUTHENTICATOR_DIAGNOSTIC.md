# SPR Enterprise — Managed Authenticator Diagnostic

**Report date:** 2026-11-29  
**Repository:** `C:\Users\DrGame\Desktop\passkey`  
**Root baseline:** `84cc2e8`  
**Current root:** `6d9db08`  
**Pinned Bitwarden client base:** `c16b343`  
**Local client repair commit:** `5f8ef6f`  
**Environment:** private Ubuntu staging, Compose project `spre-stage4`

## Executive result

The Microsoft failure was narrowed to the managed candidate-resolution stage. The staging request reached `POST /api/v1/managed/candidates/page` and received HTTP 200, but no eligible company credential was returned. No `/managed/assertion/options` or operation-completion request followed. Therefore the failure was not caused by employee login, the approved-device session, the extension connection, or a provider assertion response in that attempt.

The previous implementation also fell back to the full authorized inventory when the website account hint did not exactly match a credential. That could present the wrong account for manual selection. It is now fail-closed: an account hint is a strict selector and returns no candidates with a redacted diagnostic code when it does not match.

The earlier Microsoft registration operation created a protected local record, but Microsoft did not confirm that it retained the credential. New managed registrations now remain `Pending` until the CEO independently confirms the provider-side registration and explicitly activates the record. A local server result is no longer presented as provider registration success.

Managed mode remains experimental and staging-only. Microsoft and PSN compatibility are not certified.

## Evidence and failure classification

### Observed live staging evidence

- The container was healthy after the Ubuntu power cycle and after the repaired image deployment.
- `SPRE_ENABLE_MANAGED_CREDENTIALS=true` remained enabled only in the HTTPS staging environment.
- The employee session had MFA/device binding and the company extension connection was established.
- The Microsoft attempt reached the candidate-page endpoint with HTTP 200.
- The trace contained no subsequent assertion-options or completion request.

### Classification

| Component | Result | Evidence |
|---|---|---|
| Employee authentication | Passed for the observed attempt | The managed endpoint received an authenticated request. |
| Employee authorization | Passed to candidate lookup | The request reached the authorized candidate endpoint. |
| Approved-device session | Passed | Extension connection checks require a current MFA-verified, approved device; connection was established. |
| Extension connection | Passed | The portal displayed the connected-company-session state. |
| RP/origin policy | Accepted for the observed request | Candidate lookup returned 200 rather than a policy denial. |
| Candidate/account matching | Failed | Candidate page was empty; no assertion operation was started. |
| Registration integrity | Not provider-confirmed | The local operation can complete without Microsoft retaining the credential. |
| Provider acceptance | Not reached for the failing assertion | No assertion operation was prepared. |
| User verification | Preserved, not the failing component in this trace | Existing operation proof requires the approved authenticator and UV checks. |

The exact subreason for the old empty page (no active company record, assignment/state, or account mismatch) was not present in the old response. The repaired endpoint now returns only one of these redacted codes: `no_eligible_company_credential`, `account_hint_no_match`, or `allow_list_no_match`.

## Changes implemented

### Server

- Added a nullable, allow-listed `diagnosticCode` to candidate-page responses. It contains no usernames, credential IDs, challenges, tokens, or counts.
- Made account hints strict. A non-empty hint is always applied as an exact selector; the service never falls back to another account.
- Added safe managed authorization classifications for device approval, employee permission, website policy, credential authorization, and expired operations. API responses contain only the safe error code.
- Changed internally created managed credentials from `Active` to `Pending` until provider-side registration is separately confirmed.
- Allowed an administrator to move a pending record to `Active` through the existing current-password-protected state action. The dashboard now labels the pending record as provider-registration pending and provides an explicit “Mark provider verified” action with a warning.
- Preserved exact RP ID/origin validation, challenge binding, required user verification, approved-device proof, assignment checks, and server-side key custody.

### Extension

- Validated candidate diagnostic codes and surfaced redacted messages for account mismatch, no eligible credential, allow-list mismatch, expired session, device approval, permission, policy, server availability, and incomplete operation cases.
- Sent only an allow-listed diagnostic code to the existing `LogService`; no raw WebAuthn or account data is logged.
- Passed the existing background `LogService` into the managed authenticator.
- Added a one-time reconciliation retry for Chrome’s stale duplicate content-script registration error. Non-duplicate update failures retain the existing fail-safe behavior.
- Preserved the personal-vault resolver, normal confirmation flow, strict matching, session-scoped company connection, and cancellation behavior.

## Files modified

- `enterprise/src/Spre.Application/ManagedCredentialService.cs`
- `enterprise/src/Spre.Application/OrganizationManagementService.cs`
- `enterprise/src/Spre.Api/ManagedEndpoints.cs`
- `enterprise/src/Spre.Api/wwwroot/app.js`
- `enterprise/test/Spre.Managed.Checks/Program.cs`
- `enterprise/test/Spre.Http.Checks/Program.cs`
- `bitwarden-clients/apps/browser/src/autofill/fido2/services/managed-fido2-authenticator.service.ts`
- `bitwarden-clients/apps/browser/src/autofill/fido2/services/managed-fido2-authenticator.service.spec.ts`
- `bitwarden-clients/apps/browser/src/autofill/fido2/background/fido2.background.ts`
- `bitwarden-clients/apps/browser/src/background/main.background.ts`

## Tests and actual results

### Passed in this repair

- Managed browser authenticator, managed policy, and FIDO2 background Jest suites: **69 tests passed**.
- Chrome MV3 extension build: **completed successfully**. The build retained the upstream unused-entry warnings; no new compile error was reported.
- Synthetic managed credential checks on Ubuntu using the .NET 10 SDK container: **25 assertions passed**.
- HTTPS staging HTTP smoke suite on Ubuntu after rebuilding the API: **29 assertions passed**, including pending registration state and administrator activation.
- HTTP test project and API builds with .NET 10 SDK: **0 warnings, 0 errors**.
- Remote staging Docker image build: **completed successfully**.
- Remote `spre-stage4` recreate: **completed successfully**; health status: **healthy**.

### Not run or not conclusive

- The Windows host has only .NET SDK 8.0.424 while this repository targets `net10.0`; a local `dotnet build` therefore stopped with `NETSDK1045`. The same source compiled and ran through the Ubuntu .NET 10 SDK container.
- The full HTTP smoke suite was rerun during follow-up verification. The first attempt used a stale API debug binary and failed its new pending-state assertion; rebuilding the API resolved the test setup issue, and the rerun passed 29 assertions.
- No live Microsoft registration or sign-in success is claimed.
- No live PSN registration or sign-in success is claimed.
- No independent security/protocol review has been completed.

## Remaining limitations and review requirements

1. The managed authenticator is a logical remote software authenticator. Independent review must validate its user-presence/user-verification trust boundary, RP/origin/challenge binding, registration semantics, custody, recovery, and compromise impact.
2. Microsoft and PSN may reject the generated attestation/authenticator characteristics. A locally generated key or successful internal operation is not provider acceptance.
3. Microsoft aliases remain exact-string selections. The service does not infer that Gmail and Outlook aliases are equivalent.
4. The browser connection is intentionally held in session storage. After Chrome restart, the employee must sign in, verify the approved device, reconnect, and keep the company tab open.
5. Managed mode must remain private-LAN/VPN staging only. Do not expose the service publicly, disable TLS validation, or enable production rollout.

## Recommended next action

1. Load the rebuilt extension from `bitwarden-clients/apps/browser/build` in the isolated Chrome test profile.
2. Reconnect the employee company tab after verifying the approved device.
3. Reproduce Microsoft registration with a disposable authorized account and the exact RP ID/origin rule.
4. Confirm the provider-side account actually lists the new passkey. Leave the SPR record `Pending` if it does not.
5. Only after provider retention is independently observed, use the CEO dashboard’s explicit provider-verification action to activate the record.
6. Retry sign-in and record the redacted diagnostic code and provider result. Repeat the same supervised matrix for PSN.
7. Keep production rollout blocked until provider compatibility and independent security/protocol review pass.

## Follow-up: Microsoft registration handoff (2026-11-29)

The CEO activity and a read-only staging database count show 13 new credential records in `Pending` and three older records in `Quarantined`. The new records appeared in the CEO Passkeys view after refresh. Microsoft still had not retained a passkey for the observed attempt. `Pending` is an internal access state; it is not sent in the WebAuthn registration result and cannot itself make Microsoft reject registration.

The staging trace shows successful internal operation completion followed by an extension cancellation request. The cancellation path in the managed authenticator runs when the portal reply fails or its returned data is rejected. This narrows the observed failure to the portal-to-extension handoff, but the exact branch is not yet established. It does not prove provider acceptance or rejection.

The browser client now emits only three fixed, non-identifying handoff markers: `portal_reply_received`, `portal_result_validated`, and `registration_result_prepared`. These contain no credential material or account data. Focused Jest tests passed (12/12), targeted ESLint passed, and the Chrome MV3 build completed with 87 existing unused-entry warnings. The rebuilt extension has not yet been reloaded for a controlled live attempt; no new provider outcome is claimed. Keep the records Pending until provider registration is independently confirmed.

Review also found that the managed server was setting the WebAuthn backup-eligibility (`BE`) flag even though its software key is not a platform-synced authenticator. Registration now advertises `UP + AT` (and `UV` when required), and assertions advertise `UP` (and `UV` when required). The synthetic managed check expectation was updated to require a non-backup-eligible credential. This is a protocol-compatibility correction, not a claim of Microsoft acceptance; the .NET 10 enterprise checks still need to run after the server image is rebuilt.

