# SPR complete code review

Date: 2026-12-08  
Scope: SPR Enterprise backend, SCME integration, migrations, dashboard portal and SPR-specific
Bitwarden browser integration.

## Reviewed areas

- `Spre.Domain`, `Spre.Persistence`, EF migrations and snapshot.
- `Spre.Application` credential, transfer, account-binding, device, session and recovery services.
- `Spre.Api` endpoints, configuration, dashboard and Compose deployment files.
- Native credential-copy service, managed authenticator and portal bridge.
- Automated enterprise and browser tests.

## Findings

### Medium — live provider acceptance is unverified

The source correctly distinguishes an SPR assignment, native destination cipher observation and
provider authentication. No code change can substitute for a fresh live provider test. Release is
blocked until the owner completes Microsoft/PSN and CEO/Public Vault acceptance.

### Medium — account binding is administrative, not cryptographic proof

Bindings store an opaque Bitwarden account ID and display email with administrator approval. This is
appropriate for a control plane but cannot prove account ownership cryptographically. Keep approval,
revocation and exact identity matching mandatory.

### High — dependency advisories require disposition

`npm audit --omit=dev` reported 4 high and 3 moderate advisories, including `ws` memory-exhaustion
advisories reached through SignalR and moderate terser/vite source-map exposure. npm reported no
automatic fix. No blind upstream upgrade was made; security/licensing review must decide whether the
pinned tree is acceptable or requires a reviewed dependency update.

### Low — repository checkpoint unavailable

`.git/refs/heads` is read-only in this environment. Working changes were preserved; no reset or
destructive cleanup was used. A writable authorized checkpoint or approved backup is still needed.

### Informational — existing extension warnings

The Chrome build reports 88 unused-entry TypeScript warnings from the upstream compilation graph.
They are not compile failures and were not changed because unrelated upstream refactoring is out of
scope.

## Confirmed defect fixed

Native consume uses EF `ExecuteUpdateAsync`, which bypasses the change tracker. Completion and
failure previously read a stale tracked `Issued` row and rejected a valid consumed authorization.
Completion/failure now use no-tracking reads. Regression coverage passes.

## Review limitations

The Strix exploit-validated scanner is not installed, so no independent exploit report was produced.
This review is source-level plus automated authorization/regression evidence, not independent security
approval.

## Conclusion

No new critical/high application logic defect was demonstrated in the reviewed SPR-owned code. The
dependency advisories, live acceptance, independent security review and repository checkpoint remain
release blockers.
