# SPR final regression report

Date: 2026-12-08

## Backend regression

All 13 enterprise projects exited with code 0:

- Application: 77 assertions.
- Backup: 9 assertions.
- Device: 26 assertions.
- Domain: 12 assertions.
- HTTP/MFA: 15 assertions.
- Lifecycle: 14 assertions.
- Managed: 35 assertions.
- MFA: 31 assertions.
- Migrations: 6 assertions.
- Native transfer: 15 assertions.
- Performance/concurrency: passed; latest 100-employee run 700/700, 0 errors, p50 1.26 ms,
  p95 6.43 ms, p99 8.30 ms, peak RSS 199.48 MB.
- Persistence: 4 assertions.
- Recovery: 9 assertions.

Additional checks:

- .NET 10.0.404 Release build with analyzers and warnings-as-errors: 0 warnings/errors.
- EF model diff: `operations=0`.
- Portal JavaScript syntax: passed.
- Root and nested extension whitespace checks: passed.

## Browser regression

- Native-copy and managed-authenticator Jest suites: 19/19 tests passed.
- ESLint and Prettier checks for modified extension files: passed.
- Chrome extension build: successful; 88 existing upstream unused-entry warnings.

## Feature-flag regression

The native-transfer test confirms that `SPRE_ENABLE_NATIVE_COPY=false` prevents automatic CEO-copy
request creation. Compose forwards the flag with a default of `false`; production was not restarted.

## Live tests not included

Fresh Microsoft/PSN authentication, real two-account native copy, CEO Master Vault authentication,
Public Vault authentication and browser offline/restart scenarios require owner-supervised disposable
accounts and remain outstanding.

## Conclusion

Automated regression is green. This report does not constitute live provider acceptance or production
approval.
