# SPR Enterprise — Current Problems Under the External-Vault Model

Date: 2026-12-01

Implementation status: external-vault bridge implemented in the local enterprise and
Bitwarden checkouts; provider-side revocation and centralized private-key custody remain
intentionally unsupported.

## Clarified objective

The supported Bitwarden authenticator should create and use Microsoft and PSN passkeys. SPR should provide the company management layer: employee accounts, assignments, permissions, audit history and credential metadata.

SPR does not need to generate or centrally sign provider passkeys.

## Confirmed working components

- Original personal-vault automatic passkey resolver.
- Native Microsoft passkey registration.
- Native Microsoft passkey sign-in.
- Native/non-managed PSN registration and sign-in.
- CEO and employee accounts.
- MFA, approved devices and session controls.
- Employee suspension and permission management.
- Credential assignment and audit records for SPR-owned records.
- Ubuntu/Docker staging package when the server is online.
- Exact account matching and safe manual fallback.

## Confirmed problems

### 1. Managed central registration is provider-incompatible

SPR's experimental managed authenticator creates a server-held software credential. The browser handoff completes, but Microsoft does not retain the passkey. The Microsoft HAR showed the provider registration endpoint returning a sign-in page inside an HTTP 200 response, followed by a redirect to Security.

This is not caused by the SPR Pending state. Pending is an internal state and is correctly excluded from managed sign-in.

Managed PSN registration is also not provider-confirmed.

### 2. SPR did not automatically import normal Bitwarden passkeys (resolved in local code)

The external-vault bridge now sends a redacted metadata event after the original Bitwarden
authenticator returns successfully. Before this bridge, the server did not receive an event.
The remaining limitation is that the event does not contain a private key or provider-side
revocation handle, so SPR still cannot:

- delete the provider credential or employee's local private key;
- prove provider retention beyond the native Bitwarden result;
- distinguish two native provider passkeys with the same RP and account label without a
  provider identifier (the metadata record is deliberately minimal).

### 3. Private-key custody and management are separate

With the original Bitwarden authenticator, the private key remains in the employee's vault. SPR cannot:

- read or copy the private key;
- centrally sign with it;
- guarantee deletion from the employee's local vault;
- remove an already-registered provider passkey from Microsoft or PSN.

SPR can manage metadata and company assignments only after a metadata bridge is implemented.

### 4. Existing credential records are mixed

The staging database contains central managed records created by earlier experiments. These records have protected server keys and remain Pending or Quarantined. They must not be silently converted into external-vault records or activated without provider confirmation.

### 5. Ubuntu staging availability is intermittent

The last read-only SSH health check timed out. Deployment, metadata-bridge testing and recovery verification require the Ubuntu server to be powered on and reachable.

### 6. Provider confirmation is not represented for external records

The existing lifecycle assumes a central credential and a provider-verification activation action. External-vault records need a distinct source/status so the dashboard does not imply that SPR owns or can revoke the private key.

## Implemented bridge and remaining work

### External metadata bridge (implemented)

After the supported Bitwarden authenticator successfully creates a passkey, the extension should send only:

- relying-party ID;
- HTTPS origin;
- account label;
- employee/company session;
- a non-secret local record identifier or credential fingerprint, if needed for deduplication.

It must never send:

- private keys;
- passwords;
- challenges;
- raw WebAuthn responses;
- cookies or session tokens outside the existing authenticated connection.

The server creates an active external-vault credential record, assigns it to the employee,
audits the event and labels it as a native Bitwarden credential with SPR ownership metadata.
Authentication re-checks the employee's approved session, permission, exact RP/origin rule,
and active assignment before delegating to native Bitwarden. The central signer is disabled
unless `SPRE_ENABLE_CENTRAL_AUTHENTICATOR=true` is explicitly set for isolated staging.

### External lifecycle controls

The CEO should be able to:

- view external passkey metadata;
- assign or unassign the employee;
- disable or quarantine the SPR record;
- suspend the employee;
- record provider-removal status;
- remove the SPR metadata record.

Each action must state that it does not delete the provider's passkey or the employee's local private key.

### Supported authentication path

Managed mode should delegate WebAuthn registration and assertion to the original Bitwarden authenticator. The existing automatic resolver remains responsible for selecting the correct eligible passkey.

The experimental central signing endpoints should remain isolated and disabled for Microsoft/PSN until independent compatibility review passes.

## Current limitations after this change

- CEO visibility depends on the metadata bridge and the employee's connected extension.
- Removing an SPR record does not remove a provider passkey.
- Employee suspension prevents new company metadata operations but cannot erase a passkey already stored locally or a provider session already established.
- Provider-specific removal must be completed at Microsoft or PSN.
- Bitwarden organization-vault sharing, offline caching, licensing and employee-copy risks still require separate review.

## Recommended order

1. Restore and verify Ubuntu staging with the new deployment configuration.
2. Build/load the updated extension and reconnect the company session so the external mode is stored.
3. Test native Microsoft and PSN registration with authorized disposable accounts; confirm the CEO receives a metadata record.
4. Test exact-account sign-in, assignment removal, disable/quarantine and employee suspension.
5. Test metadata deletion and separately remove provider credentials in Microsoft/PSN when required.
6. Keep central managed registration disabled for provider compatibility and complete independent review before any central experiment.

## Production status

Not production-ready. The supported Bitwarden authentication path works, but the external metadata bridge, provider-side offboarding workflow and independent security review remain incomplete.

