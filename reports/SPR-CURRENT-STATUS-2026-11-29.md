# Smart Passkey Resolver Enterprise — Current Status

**Report date:** 2026-11-29  
**Repository:** `C:\Users\DrGame\Desktop\passkey`  
**Root commit:** `84cc2e8`  
**Pinned Bitwarden client commit:** `c16b343`

## Executive summary

The standard Bitwarden-based Smart Passkey Resolver is working in the tested Windows Chrome profile. The resolver emitted `preselect`, presented the matching passkey, and the provider sign-in succeeded after the normal confirmation click.

The SPR Enterprise staging service is also running on the private Ubuntu host. After the power interruption, the container restarted successfully and is healthy. Chrome is applying the enabled SPR policy, and the employee company-extension connection was successfully established.

The remaining blocker is the first complete live managed-provider operation. The current Microsoft test returned the provider's generic “we couldn't sign you in” message. The exact WebAuthn RP ID/origin rule has not yet been captured and added to the SPR CEO policy, so this failure is currently treated as an authorization/configuration blocker, not proof of a cryptographic or provider defect.

Managed mode remains experimental. It must not be used for employee rollout or production until provider compatibility and independent security/protocol review are complete.

## Implemented

### Personal-vault resolver

- Exact account-aware passkey matching in the pinned Bitwarden browser client.
- Microsoft account-hint capture across the supported Microsoft sign-in origins.
- Sony/PlayStation account-hint parsing for the supported sign-in markup.
- Fail-closed behavior for missing, invalid, ambiguous, cross-RP, or non-exact matches.
- Matching is advisory preselection only; the normal Bitwarden confirmation and verification flow remain mandatory.
- Existing Bitwarden personal-vault behavior is preserved.

### SPR Enterprise service

- CEO/administrator and employee accounts.
- Temporary-password onboarding and first-password change.
- MFA enrollment, recovery codes, session verification, and session revocation.
- Approved authenticator enrollment and administrator approval.
- Employee permissions for company passkey registration and use.
- Security-policy rules for exact RP ID and HTTPS origin pairs.
- Logical vault assignments, passkey metadata, employee-scoped views, CEO dashboard, and audit activity.
- Suspension, reactivation, role change, password reset, MFA reset, and employee session revocation.
- Protected managed registration/assertion service behind an explicit staging flag.
- Persistent SQLite/key-ring volumes, HTTPS, automatic container restart, encrypted backup bundle, and isolated recovery tooling.

### Staging/deployment

- Ubuntu server: `192.168.8.151` / private Tailscale HTTPS origin.
- Docker Compose project: `spre-stage4`.
- Post-power-cycle health: `healthy`.
- Current staging managed flag: `SPRE_ENABLE_MANAGED_CREDENTIALS=true`.
- Chrome managed policy currently resolves to:

  ```text
  spreManagedMode = true
  spreServerOrigin = https://slave-03.tail71f6ba.ts.net:8443
  ```

- Employee portal showed:

  ```text
  Company extension connected. Keep this tab open for approvals.
  ```

## Tests completed

### Automated tests

- Root resolver suite: 14 assertions passed.
- Domain, persistence, migration, application, MFA, device, lifecycle, backup, recovery, HTTP, HTTPS, dashboard, and synthetic WebAuthn checks passed as recorded in the project verification reports.
- Managed credential checks: 22 assertions passed.
- Managed browser-authenticator Jest suite: 11 tests passed.
- Chrome extension build completed successfully; existing upstream unused-entry warnings remain.
- API and backup builds completed without build errors.
- Root and nested Git worktrees are clean.

### Manual tests

- CEO sign-in and MFA: passed.
- CEO password change and recovery-code flow: completed.
- Employee creation and temporary-password change: passed.
- Employee MFA enrollment: passed.
- Employee dashboard and restricted navigation: passed.
- Employee activity and assigned-vault views: passed.
- Employee suspension caused sign-out/401 as intended.
- Windows Chrome personal-vault resolver: passed; exact passkey was preselected and sign-in succeeded.
- Resolver log confirmed:

  ```text
  [Fido2Authenticator] Smart passkey resolution outcome: preselect
  ```

- SPR employee authenticator approval, session verification, and extension connection: passed.
- Ubuntu service recovery after power loss: passed; container returned healthy automatically.

## Problems encountered and resolution

| Problem | Result |
|---|---|
| Duplicate FIDO2 content-script registration error | Seen during earlier extension loading; stale/duplicate extension state was the likely cause. The current build and resolver test work, but recurrence should be investigated. |
| Extension message-channel/forward-cache errors | Browser lifecycle noise observed during reloads; not reproduced as a current resolver failure. |
| Docker socket permission denied | Resolved by adding/activating the Docker group with `newgrp docker`. |
| `pwsh` not found | Resolved by using Windows PowerShell 5.1 via `powershell.exe`. |
| Registry import denied | Requires an elevated PowerShell/Administrator window. The effective registry value is now `0x1`. |
| Initial TOTP verification failures | Corrected by using a fresh time-based code and completing MFA enrollment. |
| Power interruption | Ubuntu restarted and Compose restored the staging container automatically. |
| SPR browser connection lost after restart | Expected because the connection token is held in browser session storage; employee must reconnect after a browser restart. |

## Current bugs/blockers

### 1. Microsoft managed sign-in currently fails

The provider displayed a generic sign-in failure. The exact WebAuthn request values have not yet been captured and added as an SPR security-policy rule. The next diagnostic must capture only:

- `rpId`
- `origin`

No account names, challenges, tokens, or credential responses should be recorded.

### 2. Exact RP/origin policy is not yet verified for the live provider

The SPR server intentionally denies managed operations unless the exact RP ID and HTTPS origin pair is authorized. A broad domain rule must not be used.

### 3. Managed provider compatibility is unverified

The earlier Microsoft managed-registration attempt reached the staging service and completed the protected operation, but Microsoft did not retain/list the resulting passkey. This is not provider acceptance evidence. PSN managed registration/sign-in is also unverified.

### 4. Managed connection is session-scoped

After browser restart, the employee must sign in, verify the approved authenticator, reconnect the company extension, and keep the SPR tab open. This is documented behavior, but reconnect UX could be improved later.

### 5. Alias matching is intentionally unsupported

The resolver uses literal exact account identifiers. A Gmail alias and an Outlook alias for the same Microsoft account will not be treated as equivalent; the normal picker is used instead.

### 6. Diagnostic visibility is limited

The resolver outcome is available in the extension service-worker console, but the live managed RP/origin values are not yet shown before a policy rule is accepted. A future diagnostics UI could expose redacted request metadata safely.

## Not completed or not accepted

- Verified Microsoft managed registration and sign-in with the exact live RP/origin rule.
- Verified PSN managed registration and sign-in.
- Wrong-account, ambiguous-account, cancellation, retry, existing-session, revocation, and suspension tests through both live providers.
- Independent security/protocol review of remote authenticator trust, user presence/user verification, central custody, and provider behavior.
- Production firewall/ACL, monitoring, alerting, off-host backup, rotation, rollback, and incident rehearsals.
- Capacity testing at intended employee and credential scale.
- Complete dependency advisory triage.
- Licensing, branding, distribution, signing, and employee rollout review.
- Production authorization.

## Next steps

1. Reopen Chrome after the power interruption.
2. Confirm the extension ID and `spreManagedMode=true` in `chrome://policy`.
3. Sign in as the employee at the SPR HTTPS origin.
4. Verify the approved authenticator and reconnect the company extension.
5. Keep that employee SPR tab open.
6. Capture the Microsoft request's exact `rpId` and `origin` using the reviewed temporary console diagnostic.
7. As CEO, enable the employee's registration/use permissions and add the exact website rule.
8. Retry Microsoft registration/sign-in with a disposable company-owned account.
9. Record whether the SPR approval dialog appeared and whether the provider retained the passkey.
10. Repeat the same controlled matrix for PSN.
11. Disable managed mode and the enabled Chrome policy after the test window if any result is inconclusive.
12. Update this report with redacted evidence and keep production rollout blocked until review gates pass.

## Security boundaries

- No passwords, TOTP codes, recovery codes, private keys, raw WebAuthn responses, challenges, or account inventories are stored in this report.
- The server is private LAN/VPN only; no public exposure is authorized.
- TLS validation must remain enabled.
- Existing personal Bitwarden passkeys are not silently imported into SPR.
- Managed mode is for isolated staging compatibility tests only until independent review and provider acceptance pass.

## Current conclusion

The personal resolver and the SPR identity/management foundation are functioning. The system is not yet a production-ready central passkey service. The immediate technical gate is to authorize the exact live Microsoft RP/origin pair, retry the managed operation, and document the provider result without weakening the fail-closed security rules.
