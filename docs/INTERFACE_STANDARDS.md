# Interface standards

**Status · Proposed behavior and textual mockups**

Use the selected Bitwarden extension's established components, accessibility conventions, and localization. Confirm the final surfaces after Phase 02 inspection. Present all vault-specific content inside extension-controlled UI.

## Settings

| Control | Proposed options and behavior |
| --- | --- |
| Enable Smart Passkey Resolver | Control whether SPR proposes or suggests matches. Turning it off restores the stock flow for valid requests. |
| Resolution mode | Preselect an exact match, suggest an exact match, or use standard Bitwarden selection. |
| Supported services | PlayStation Network and Microsoft Outlook, subject to their approved adapter and test status. |
| Redacted development diagnostics | Opt in to local outcome codes. Default off, subject to Phase 06 review. |
| Security information | Explain that vault permissions, origin checks and WebAuthn verification are mandatory. These are informational and have no employee toggles. |

The release default for enablement, scope of preferences, and settings behavior across profiles require Phase 06 review. Effective preferences must honor any applicable approved organization policy.

## Confirmation and fallback

A synthetic PSN confirmation would show **PlayStation Network**, **Matching account found**, the eligible vault label **PSN-0547**, and the vault account identifier `account0547@example.com`. The actions are **Continue with passkey**, **Choose another eligible credential**, and the usual cancel action. Preselection waits for confirmation. Suggest mode highlights the proposal with no selected credential. The existing Bitwarden path handles required confirmation, presence and verification before the RP can accept the sign-in.

| State | Presentation |
| --- | --- |
| Multiple matches | Use an eligible picker with no automatic choice. |
| No exact match | Show “No matching passkey was found” and offer the existing picker when eligible options exist. |
| Hint unavailable, unsupported service or feature disabled | Use the normal picker and prompts. |
| Vault locked | Use the existing unlock flow, then reassess the current request. |
| Invalid or cancelled request | Use the standard request error or cancel path. |
| State changes while confirmation is open | Invalidate the old proposal and display a current safe state or close the ended request. |

Controls need accessible names, logical tab order, clear focus, text equivalents for status, and keyboard operation. Announce state changes to assistive technology where upstream patterns support it. Avoid focus jumps or automatic progression after a new hint or list refresh. Use generic messaging that avoids exposing unavailable credentials or permission details.

## Planning simulator cases

These are review scenarios for the decision table. Use either proposed service, a synthetic account such as `account0001@example.com`, `account0002@example.com` or `account0547@example.com`, and vary valid context, vault lock, authorization and match count.

| Inputs | Expected decision |
| --- | --- |
| Active valid request, unlocked vault, one eligible exact match | Preselect in preselect mode and wait for confirmation. |
| Active valid request, unlocked vault, two eligible exact matches | Require choice. |
| Valid request, email unavailable | Standard picker. |
| Valid request, candidate permission missing | Exclude the candidate and use the resulting outcome. |
| Valid request, vault locked | Require standard unlock. |
| Invalid request | Reject. |

The [architecture](ARCHITECTURE.md#credential-resolution) defines precedence and the [test policy](TESTING_POLICY.md) defines verification.
