# SPR security and licensing review

Date: 2026-12-08  
Status: automated review complete; independent approval outstanding

## Security controls reviewed

- Administrator-only transfer preparation and binding state changes.
- Short-lived hashed one-time native authorizations.
- Consume-time checks for exact transfer, active members and approved bindings.
- Atomic state transitions and exact replay handling.
- Origin/account-context validation in the portal bridge.
- Native vault unlocking, MFA, user presence, user verification and Bitwarden encryption remain in
  the original client implementation.
- Server records contain opaque IDs and control state, not passwords, vault keys, private keys,
  decrypted exports or raw WebAuthn responses.
- Native-copy feature defaults to disabled.

## Findings and limitations

1. Account binding approval is not cryptographic ownership proof.
2. Provider credentials and existing provider sessions are not universally revoked by SPR suspension.
3. Cached/offline Bitwarden copies may remain usable outside SPR.
4. Both source and destination accounts must be available and legitimately unlocked for a native copy.
5. Live provider acceptance is not demonstrated in this session.
6. Independent exploit-validated scanning could not run because `strix` is unavailable.
7. npm audit reports 4 high and 3 moderate advisories, with no automatic fix. The pinned upstream
   dependency tree needs an explicit security disposition before employee distribution.

## Licensing status

The implementation retains the pinned Bitwarden source checkout and does not claim commercial modules
or bypass licensing. Final source-license, branding, notice and employee-distribution review has not
been independently approved.

## Release security decision

**BLOCKED.** Do not enable native-copy mode or distribute the extension until independent security and
licensing reviewers accept the findings and the owner completes live acceptance.
