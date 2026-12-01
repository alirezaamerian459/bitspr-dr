# SPR Enterprise — Progress and Current Problems

Date: 2026-12-01

## Current state

SPR Enterprise is running in private Ubuntu staging on `spre-stage4`. The HTTPS dashboard, CEO and employee accounts, MFA, approved-device sessions, employee permissions, audit activity, assignments, protected key storage, and managed extension connection are implemented and operational in synthetic/staging checks.

The original personal-vault automatic passkey resolver remains working. Managed central credentials remain experimental and must stay staging-only.

## Implemented

- Exact account-hint matching and deterministic passkey preselection.
- Safe fallback to manual selection when the match is missing or ambiguous.
- CEO and employee identity lifecycle.
- Employee activation, suspension, permission changes, password reset, MFA enrollment and device approval.
- Organization-scoped credential records, assignments and server-side authorization.
- Protected central private-key custody in the staging service.
- Managed registration and assertion operation endpoints.
- Exact RP ID and HTTPS-origin validation.
- Required user-presence and user-verification checks.
- Pending credential state until provider-side registration is independently confirmed.
- CEO credential activation only after explicit provider verification.
- Redacted diagnostics and audit events.
- Chrome managed-mode policy and company-tab connection flow.
- Reconnection handling after extension or Chrome restart.
- Duplicate content-script recovery for the known Chrome registration error.
- Persistent Ubuntu Docker deployment with protected TLS, `/data` and `/keys` volumes, health checks and automatic restart.

## Verified results

- Ubuntu staging container rebuilt successfully after the latest WebAuthn change.
- `spre-stage4` restarted and reported healthy.
- Managed browser Jest suite: 12/12 passed.
- Earlier managed, HTTP, lifecycle, backup, recovery and authorization synthetic suites passed as recorded in the diagnostic report.
- Targeted ESLint passed.
- Chrome MV3 build completed successfully; it retained 87 existing unused-entry warnings.
- Read-only staging audit showed 13 new Pending credential records and 3 older Quarantined records.
- All three managed registration handoff markers appeared in order:

  1. `portal_reply_received`
  2. `portal_result_validated`
  3. `registration_result_prepared`

These markers contain no credential material, tokens, account inventories or raw WebAuthn data.

## Current Microsoft problem

Microsoft still does not list a passkey after managed registration. The HAR investigation showed:

- `POST /consumers/fido/create` was reached.
- The response was HTTP 200, but its body was a Microsoft **Sign in to your account** page rather than a registration-success response.
- Microsoft redirected back to the Security page with HTTP 302.
- No Microsoft confirmation that the credential was retained was present.

This proves the failure is not caused by SPR's Pending state, employee authorization, device approval, portal messaging, or the extension handoff. The remaining failure is in Microsoft's registration/session acceptance or in a WebAuthn characteristic Microsoft rejects silently.

The managed authenticator was corrected so it no longer advertises backup eligibility for a company-held software key. Registration now uses `UP + AT` and optional `UV`; assertions use `UP` and optional `UV`. This fix is deployed to staging, but Microsoft has not yet accepted a credential after the change.

## Current PSN problem

Native/non-managed PSN registration and sign-in succeeded. Managed PSN registration has not been provider-confirmed. Any SPR PSN record that Microsoft/PSN has not visibly retained must remain Pending.

## Important limitations

- A local `credential.authenticator_create` audit event proves only that SPR created a protected local credential. It does not prove provider registration.
- Pending records are not eligible for managed sign-in. This is intentional.
- Activating a record cannot make Microsoft or PSN accept a registration retroactively.
- Existing provider sessions and provider-side passkeys are not revoked by local SPR deletion or employee suspension.
- Microsoft aliases are matched as exact strings; SPR does not infer Gmail/Outlook alias equivalence.
- Independent security/protocol review of the logical remote authenticator is not complete.
- Microsoft and PSN compatibility are not certified.
- Production rollout and public exposure remain blocked.

## Current commits

- Root repository latest relevant commit: `cedc87a` — stop managed WebAuthn credentials from claiming backup eligibility.
- Bitwarden client latest relevant commit: `013bf33` — add redacted managed registration handoff markers.

## Next work

1. Run native Microsoft registration in the same account and Chrome profile with managed mode disabled. This separates a Microsoft account/session problem from a managed credential-format problem.
2. If native registration succeeds, compare native and managed WebAuthn registration artifacts and provider-requested options, then make the smallest compatibility change.
3. If native registration also returns to a sign-in page, repair the Microsoft session/account flow and do not change SPR credential state.
4. Repeat the same controlled comparison for PSN.
5. Keep all unconfirmed records Pending and production rollout blocked.
6. Complete independent security/protocol review before enabling managed credentials for employees.

## Evidence files

- [Managed authenticator diagnostic](MANAGED_AUTHENTICATOR_DIAGNOSTIC.md)
- [Functionality check](FUNCTIONALITY_CHECK_2026-11-29.md)
- [Current project status](SPR-CURRENT-STATUS-2026-11-29.md)

