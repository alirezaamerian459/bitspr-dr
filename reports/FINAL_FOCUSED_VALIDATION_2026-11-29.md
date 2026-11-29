# SPR Enterprise — Final Focused Validation Sprint

**Date:** 2026-11-29  
**Scope:** Existing managed-authenticator and revocation paths only  
**Root commit:** `6853765938c2bd68a176ccf6f9149222611eb5a6`  
**Pinned client repair commit:** `fbb1059fe38f9688896d98c0a5e55f938e741e59`

## Result

The existing implementation remains functional in private staging and all focused automated checks passed. No new code defect was confirmed during this sprint. The original managed-flow repairs remain in place: strict account matching, redacted diagnostics, pending provider-registration state, operation-bound authorization, and duplicate content-script reconciliation.

Production rollout remains blocked. Microsoft and PlayStation provider acceptance has not been demonstrated for the central managed authenticator, and the required independent WebAuthn/security review is still outstanding.

## Validation performed

| Area | Actual result |
|---|---|
| Domain resolver regression | 14 passed |
| Managed browser authenticator, policy, and FIDO2 background suites | 69 passed |
| Synthetic managed credential flow | 25 assertions passed |
| HTTPS staging smoke flow | 29 assertions passed |
| Ubuntu staging container | `healthy`, `running`, restart policy `unless-stopped` |
| Managed staging flag | `SPRE_ENABLE_MANAGED_CREDENTIALS=true` only in staging |
| Staging origin | `https://slave-03.tail71f6ba.ts.net:8443` |
| Git worktrees | clean; no uncommitted source changes |

The synthetic flow verified registration pending-state handling, CEO activation, synthetic RP registration and assertion verification, exact account mismatch, allow-list handling, permission revocation, assignment revocation, credential disablement, operation expiry, operation replay rejection, challenge substitution rejection, and approved-device revocation.

## Security/protocol review

The reviewed paths continue to enforce:

- HTTPS-only canonical origins and exact RP ID/origin policy rules.
- Client-data type, origin, challenge-length, and request-hash checks.
- Required user verification and user presence in generated authenticator data.
- A current MFA-verified session bound to an approved, non-syncable device for every managed operation.
- Re-checks of employee permission, assignment, credential state, session, device, and operation expiry at signing completion.
- One-time operation claiming and protected operation payloads.
- Encrypted server-side private-key storage with no private key in API responses or extension transport.
- Fail-closed exact account matching; no alias inference or fallback to another account.
- Redacted, allow-listed diagnostic codes only; no challenges, tokens, private keys, raw WebAuthn responses, or inventories in diagnostics.

The review did not establish that a remote software authenticator provides an equivalent trusted user-presence/user-verification boundary to a provider-supported authenticator. That is an architectural/security gate, not a reason to weaken the checks above.

## Revocation result

Revocation is enforced at the server boundary, not only in the dashboard. The synthetic checks demonstrated that a prepared operation is denied after permission removal, assignment removal, credential disablement, operation expiry, and approved-device revocation. Employee suspension/MFA reset also revokes sessions and devices in the lifecycle checks. Local credential deletion removes protected key material and assignments after the required retention interval while preserving an audited tombstone.

## Provider compatibility status

No provider-success claim is made.

- Microsoft managed registration/sign-in: **unverified**. Earlier evidence showed candidate resolution could return an empty page before assertion preparation; this was repaired with strict account matching and diagnostics. A local registration result is intentionally `Pending` until Microsoft visibly retains the credential.
- PlayStation managed registration/sign-in: **managed registration rejected in supervised testing**. The same disposable PSN account successfully created and then used a normal/native passkey in a separate control profile, while the managed flow reached the company approval/Windows Hello step, created an SPR `Pending` record, and PlayStation displayed its passkey-creation failure. This isolates the current failure to managed authenticator/provider compatibility; the SPR record remains pending and is not activated.
- Personal Bitwarden-vault resolver: preserved and regression-tested; its success does not certify central company custody.

The PSN control evidence is provider evidence for the normal passkey path only; it does not certify the central managed authenticator. Microsoft still requires the equivalent supervised registration and clean-session sign-in test.

## Remaining gates

1. Supervised disposable-account Microsoft registration: confirm the provider lists the credential, then explicitly activate the pending record.
2. Keep the managed PSN record pending and disabled from rollout; do not create additional managed Sony records unless the provider compatibility design changes.
3. Complete an independent review of remote authenticator trust, WebAuthn registration/assertion semantics, key custody/recovery, RP/origin/challenge binding, and compromise impact.
4. Keep managed mode private-LAN/VPN staging-only until the remaining gates pass. Do not expose the service publicly or claim production readiness.

## Recommended next action

Use the rebuilt extension in the isolated Chrome profile, reconnect the approved employee company session, and perform one supervised Microsoft registration with an exact matching account label. If the provider does not list the credential, leave the SPR record pending and record the redacted diagnostic result. Do not enable production managed credentials.

