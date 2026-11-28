# Enterprise continuation — 2026-11-28

This continuation reconciles the original Smart Passkey Resolver Enterprise master prompt with the local implementation after commit `23c9039` (root) and client commit `fba806d`. Both repositories were clean before this change. No remote push, provider login, employee installation or production deployment occurred.

## Implemented in this continuation

- Added `POST /api/v1/managed/candidates/page` with server-side authorization, RP/origin policy checks, exact account-hint filtering before paging, offsets limited to 10,000 and page sizes limited to 100.
- Updated the managed browser authenticator to fetch all bounded pages, validate page metadata and candidate fields, cap the aggregate inventory at 1,000 entries and fail closed for malformed or oversized inventories. The legacy unpaged endpoint remains available for older clients and still refuses an inventory over 100 records.
- Added administrator audit filters (`action`, `actorId`, `fromUtc`, `toUtc`) to `/api/v1/audit`.
- Added administrator-only `/api/v1/audit/export`, producing a UTF-8 CSV containing only audit identifiers, action/result and timestamps. Exports are capped at 10,000 rows and return 413 when a filter is too broad.
- Added opt-in hourly audit retention through `SPRE_AUDIT_RETENTION_DAYS` (30–3650 days, default disabled). Each pass deletes at most 10,000 expired rows; external tamper-evident storage and the organization’s legal retention decision remain separate requirements.
- Added synthetic coverage for a 102-record managed inventory split across two pages and HTTP coverage for CSV export and invalid filter handling.
- Added Bitwarden-inspired administrator Activity controls: action/actor/date filters, clear/apply actions and CSV download. Employee activity remains limited to the caller's own server-scoped view.

## Verification

- `dotnet build enterprise/src/Spre.Api/Spre.Api.csproj --no-restore` — passed with zero warnings/errors.
- `dotnet run --project enterprise/test/Spre.Managed.Checks/Spre.Managed.Checks.csproj --no-restore` — passed, 21 assertions. This was run under the normal local Windows crypto context because sandbox CNG cannot import the synthetic protected key.
- `dotnet run --project enterprise/test/Spre.Http.Checks/Spre.Http.Checks.csproj --no-restore` — passed, 15 assertions.
- `dotnet run --project enterprise/test/Spre.Application.Checks/Spre.Application.Checks.csproj --no-restore` — passed, 57 assertions, including expired-audit purge behavior.
- `npm test --workspace @bitwarden/browser -- --runInBand apps/browser/src/autofill/fido2/services/managed-fido2-authenticator.service.spec.ts` — passed, 10 tests.
- `node --test enterprise/test/dashboard.test.cjs` — passed, 7 dashboard tests, including the administrator filter request path.
- `node --check enterprise/src/Spre.Api/wwwroot/app.js` — passed.
- Prettier check and ESLint for the modified managed authenticator files — passed.

## Still open from the master prompt

Real PSN/Microsoft registration and sign-in at an owner-selected HTTPS origin, physical authenticator behavior, independent protocol/security review, host/domain/TLS provisioning, production recovery and certificate-rotation rehearsals, full development-tool advisory remediation, licensing/branding review, measured capacity, external tamper-evident audit storage and production rollout authorization still require external evidence or deliberate operational decisions. Synthetic RP verification is not provider certification.
