# SPR Enterprise — Linken Sphere Compatibility Assessment

**Date:** 2026-12-05  
**Scope:** Compatibility of the existing Bitwarden-based SPR Chrome extension with Linken Sphere 2  
**Decision:** **Conditionally compatible for installation; WebAuthn/runtime compatibility remains unverified**

## Executive result

The existing extension is a standard Manifest V3 Chromium extension and its packaged format is compatible with Linken Sphere's documented custom-extension import flow. No Linken-specific API or separate source build is required.

However, compatibility cannot be declared for passkey registration/authentication until a controlled Linken Sphere session is tested. Linken Sphere documents that it has its own built-in passkey storage and that passkeys/passwords can synchronize with session data. That creates a possible second authenticator and a separate key-storage boundary. The current SPR/Bitwarden authenticator must remain the only selected WebAuthn provider in a test session; Linken Sphere passkey storage and cloud synchronization must not be used for SPR credentials unless independently reviewed.

No SPR source, authenticator, resolver, server, policy, or security setting was changed for this assessment.

## Official documentation findings

Linken Sphere's extension guide says:

- extensions are available in desktop sessions;
- Chrome Web Store extensions and custom ZIP/CRX files can be imported;
- selected extensions are installed when a session starts;
- extension-data synchronization can be disabled in session settings. [Working with extensions](https://ls.app/docs/sessions/working-with-extensions)

The session guide additionally states that extensions are synchronized after a session stops and that data may be stored locally or in the cloud. [Creating and launching a session](https://ls.app/docs/sessions/creating-and-launching-session)

Linken Sphere's official passkey documentation describes a separate built-in passkey store, optional synchronization of passwords/passkeys, and local-only storage when synchronization is disabled. [Passkeys for secure login](https://ls.app/blog/passkeys-linken-sphere-passwordless-login)

The FAQ states that session metadata is synchronized even when storage synchronization is disabled, while cookies/local storage are not sent in that mode; it also notes that Chrome API requests specific to the boxed Chromium build may not execute. [Linken Sphere FAQ](https://ls.app/faq)

## Existing extension inspection

The current build manifest was inspected without modifying it:

| Property | Observed value | Assessment |
|---|---|---|
| Manifest | V3 | Supported by current Chromium and the Linken custom-extension model |
| Minimum Chrome | 134.0 | Installed Linken Chromium reports 152.0.7977.42; version floor is satisfied |
| Background | MV3 service worker (`background.js`) | Standard Chromium mechanism; runtime behavior still requires Linken testing |
| Content scripts | Two document-start scripts, including all frames for the autofill trigger | Required for existing FIDO2/page integration; must be tested in Linken frames |
| Core permissions | `storage`, `tabs`, `scripting`, `webNavigation`, `webRequest`, `webRequestAuthProvider`, `offscreen`, `sidePanel`, `alarms`, `idle`, `contextMenus`, notifications, clipboard | All are standard Chromium extension surfaces, but Linken does not document support for every surface |
| Optional permissions | `nativeMessaging`, `privacy` | Optional features only; do not grant unless the Linken session explicitly supports and needs them |
| Host permissions | `http://*/*`, `https://*/*` | Required by existing autofill/FIDO2 behavior; retain only in controlled employee deployment |
| Managed policy schema | Present | Policy import remains an operating-system/browser-policy concern, not a Linken API feature |

The extension uses the standard Chrome APIs listed above. The FIDO2 path relies on content-script/page-script injection, `tabs`, `scripting`, `webNavigation`, `storage`, and background messaging. Existing web-request handling also uses `webRequest.onAuthRequired`, `onCompleted`, and `onErrorOccurred`; Linken must be tested for those events before any compatibility claim.

## Packaging result

The existing packaging script was run without changing the extension source:

```text
Package-LinkenSphere.ps1
Result: succeeded
Format: spr-linken-sphere.zip
Size: 38,416,855 bytes
SHA-256: b0631946ae82ad1687b43ecc82f1392242cc0de6a0d81a9c8d2be6fcbd0b77ca
Manifest: MV3, minimum Chrome 134, service worker present, stable key present
```

The package uses the existing stable extension-identity helper and is suitable for Linken Sphere's documented ZIP import. A separate Linken-specific source build is unnecessary. A CRX may be used if Linken's UI or deployment policy requires it, but no source change is needed.

Local installation evidence:

- Linken Sphere client executable version: `2.22.6`.
- Bundled Chromium executable version: `152.0.7977.42`.
- No personal Chrome installation or working SPR release was modified.

## Compatibility findings

### Supported or likely supported

- Importing the packaged ZIP through a desktop Linken session: **supported by Linken documentation**.
- MV3 service-worker extension loading: **expected**, because Linken is Chromium-based and the package uses MV3.
- Standard extension storage and messaging: **likely**, but not documented as a Linken compatibility guarantee.
- Existing automatic resolver logic: **source-compatible**, because it is inside the extension and does not call Linken APIs.

### Unverified or at-risk

- FIDO2 page-script interception and return of `PublicKeyCredential` objects.
- `chrome.scripting` injection into top-level and cross-origin frames.
- `chrome.webNavigation.getAllFrames` and navigation events used for permissions-policy handling.
- `webRequest` and `webRequestAuthProvider` authentication events.
- `offscreen` documents and `sidePanel` behavior.
- Managed policy delivery and extension ID stability inside a Linken session.
- Windows Hello/native-messaging features inside Linken's packaged Chromium.
- Microsoft and PlayStation provider acceptance when Linken's own passkey store is enabled.

Linken's statement that requests to Chrome APIs specific to boxed Chromium builds may not execute is the main compatibility warning. The documentation does not identify which APIs are affected, so this cannot be resolved from static inspection alone.

## Security and storage limitations

1. **Do not use Linken's built-in passkey store for SPR test credentials.** It is a second authenticator/key store and may win the provider's authenticator selection before Bitwarden is invoked.
2. **Disable Linken cloud synchronization for extension data and passwords/passkeys** in the isolated test session. Linken documents that these categories can synchronize; do not place Bitwarden vault secrets or SPR policy secrets into Linken-managed storage.
3. Linken session metadata may still be synchronized even when storage synchronization is disabled. Do not put usernames, provider account inventories, or sensitive operational notes in session names/descriptions.
4. Keep Bitwarden's encrypted vault, user confirmation, WebAuthn RP/origin validation, and SPR authorization as the security boundary. Do not rely on Linken fingerprint settings, proxy settings, or anti-detection features for authentication security.
5. Existing provider sessions and provider-side credentials are outside extension metadata control. Linken session deletion or SPR employee suspension must not be described as provider credential revocation.
6. Linken's own built-in password manager is not a replacement for Bitwarden's encrypted vault and must not be used for employee SPR credentials.

## Controlled validation plan

The repository has no authorized Linken disposable account/session or separate WebAuthn test provider available in this run. Therefore live compatibility is **not tested**. The required supervised test is:

1. Create a disposable Linken desktop session with a fresh local profile.
2. Disable Linken cloud synchronization for extension data and passwords/passkeys; leave the built-in Linken passkey store unused.
3. Import `spr-linken-sphere.zip` through the session's **Manage extensions** UI.
4. Confirm the extension ID and managed policy match the approved SPR policy.
5. Use an organization-controlled WebAuthn test RP over HTTPS. Record only RP ID, origin, operation type, success/failure, and redacted error classification.
6. Test registration and assertion with the original Bitwarden authenticator, including required user confirmation/verification.
7. Repeat after stopping/restarting the Linken session and after a browser restart.
8. Test the server-unavailable and policy-denied cases. Confirm fail-closed behavior.
9. Verify that Linken's own passkey picker never supplies the credential and that no private key, token, challenge, or raw WebAuthn response enters Linken cloud/session data.

Provider tests against Microsoft or PlayStation should occur only after this isolated WebAuthn test passes and only with authorized disposable accounts. No provider compatibility is claimed here.

## Acceptance matrix

| Requirement | Status | Evidence / limitation |
|---|---|---|
| Official Linken extension import format identified | **PASSED** | Official docs support custom ZIP/CRX imports |
| Existing package generated without source changes | **PASSED** | `Package-LinkenSphere.ps1` produced and inspected ZIP |
| MV3 manifest and Chrome version floor | **PASSED** | Manifest inspection; Linken Chromium 152 satisfies minimum 134 |
| Full Chrome API compatibility | **BLOCKED** | No official API matrix; Linken warns boxed-Chromium-specific APIs may not execute |
| FIDO2 registration in Linken | **NOT TESTED** | Requires isolated authorized WebAuthn RP/session |
| FIDO2 assertion and automatic resolver | **NOT TESTED** | Same requirement |
| Microsoft compatibility | **NOT TESTED** | Must follow controlled WebAuthn test first |
| PlayStation compatibility | **NOT TESTED** | Must follow controlled WebAuthn test first |
| Extension data/cloud-sync security | **CONDITIONAL** | Disable Linken extension/password/passkey sync; session metadata may still sync |
| Existing Chrome release preserved | **PASSED** | No Chrome build or source changes made |

## Recommended next action

Treat Linken Sphere as **package-compatible but runtime-unverified**. Do not create a separate extension source or alter SPR to accommodate Linken. Run the controlled isolated WebAuthn test above with Linken's built-in passkey storage and cloud synchronization disabled. If any required API or FIDO2 step fails, mark Linken unsupported for SPR rather than bypassing provider or browser security controls.

