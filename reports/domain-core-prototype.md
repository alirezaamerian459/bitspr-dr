# Domain core prototype report

Status: Implemented under the user's direct authorization. Bitwarden integration remains pending.

## Scope

Implemented the pure resolver domain boundary without acquiring upstream source or changing authentication behavior. The code validates request and document binding, preserves vault-lock and cancellation outcomes, requires literal exact account matching, excludes ineligible or unauthorized candidates, handles unique, suggested, ambiguous and no-match results, supports safe internal-error fallback, maintains an in-memory metadata index, and emits redacted outcome codes.

## Files

- src/domain/resolver.ts
- test/resolver.test.ts
- package.json
- tsconfig.json

## Verification

Command: npm test

Result: 14 tests passed, 0 failed, 0 skipped. Node 24.21.0 ran the built-in test runner with TypeScript type stripping. Syntax checks passed for the source and test files. A standalone TypeScript compiler was not available in the workspace, so full static type-checking remains pending.

## Security boundary

The prototype does not access a vault, private key, browser tab, WebAuthn request, authenticator or site. Credential identifiers are opaque references in decision results and are not placed in diagnostics. The prototype cannot prove authorization by email and cannot perform authentication.

## Limitations and next step

The code is not connected to Bitwarden's candidate discovery, permissions, UI, service worker or authenticator. Exact metadata semantics, the approved upstream integration seam, browser lifecycle behavior and licensing remain unverified. The next step is Phase 02 source acquisition and read-only analysis after approval and authorization.
