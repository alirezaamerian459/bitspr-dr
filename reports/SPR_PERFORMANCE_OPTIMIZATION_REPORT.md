# SPR performance and optimization report

Date: 2026-12-08  
Environment: isolated SQLite/.NET 10 synthetic environment

## Baseline and post-change result

The existing performance harness was rerun after the SCME corrections. No speculative query or
infrastructure rewrite was made because the measured control-plane workload remained within the
existing capacity envelope and all operations succeeded.

| Workload | Result |
| --- | --- |
| 1,000 synthetic credentials | Passed; authorize/page p50 measured by harness. |
| 5,000 synthetic credentials | Passed; authorize/page p50 measured by harness. |
| 10,000 synthetic credentials | Passed; authorize/page p50 measured by harness. |
| 5 concurrent employees | 35/35 operations, 0 errors. |
| 10 concurrent employees | 70/70 operations, 0 errors. |
| 25 concurrent employees | 175/175 operations, 0 errors. |
| 50 concurrent employees | 350/350 operations, 0 errors. |
| 100 concurrent employees | 700/700 operations, 0 errors; p50 1.26 ms, p95 6.43 ms, p99 8.30 ms, peak RSS 199.48 MB. |

## Measurements and limits

The harness measures synthetic SPR authorization, candidate paging, registration coordination and
SQLite concurrency. It does not measure provider WebAuthn latency, native Bitwarden vault encryption,
browser service-worker memory or Microsoft/PSN behavior.

## Optimizations retained

- Bounded credential pages and candidate pages.
- Explicit transfer limits of 1,000 credential copies.
- Indexed transfer authorization lookups.
- No-tracking reads after bulk authorization updates.
- Atomic state transitions and idempotent completion.
- No authorization-decision cache that could outlive revocation.

## Remaining performance work

Live browser profiling, sustained server monitoring, query-plan capture on the Ubuntu deployment and
provider-side copy timing require an isolated staging run with owner access. No production tuning was
performed.
