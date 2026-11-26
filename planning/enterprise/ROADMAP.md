# SPRE delivery roadmap

Current 2026-11-27: local implementation spans P03–P13 with synthetic evidence; P02/P07 provider/protocol acceptance, P14 independent security, P15 actual hosted staging and P16 production remain open. Use the [active completion checklist](completion/tasks.md) and [current report](../../reports/enterprise-completion-run-2026-11-27.md). Earlier discovery-only status below is historical; completed local work is not permission to claim unverified acceptance gates.

Current phase: P00/P01 discovery and foundational domain implementation by direct owner instruction. Each later phase requires its relevant feasibility and acceptance evidence; no phase is marked complete by source generation alone.

| Phase | Goal | Gate |
| --- | --- | --- |
| P00 | Requirements, architecture, security and traceability | Owner reviews scope |
| P01 | Fork, license and resolver baseline | Verified source map |
| P02 | PSN/Microsoft WebAuthn and custody feasibility | Standards-preserving design proven |
| P03 | Backend, storage and secure configuration | Reproducible local service |
| P04 | Identity, onboarding, MFA and sessions | Authentication negative tests |
| P05 | Organization and employee lifecycle | Isolation and retention tests |
| P06 | Server permissions and logical vaults | Tampered client denied |
| P07 | Protected credential lifecycle | Provider and key review passed |
| P08 | SPR integration | Existing selection regression passes |
| P09 | Devices, sessions and revocation | Authoritative denial after revocation |
| P10 | CEO dashboard | End-to-end authorized management |
| P11 | Employee extension | Safe daily workflow |
| P12 | Audit and monitoring | Redacted, attributable events |
| P13 | Backup and migration | Isolated restore demonstrated |
| P14 | Security and QA | Independent review and required tests |
| P15 | Staging | Portable deployment/rollback evidence |
| P16 | Production | Separate explicit authorization |

The supplied v3 master specification contains the full ordered task IDs P00.01–P16.08 and acceptance cases T01–T29. Their implementation and verification status is pending unless recorded in [project status](../../docs/PROJECT_STATUS.md).

Latest verified subset (phases remain open): P06 assignment replacement now has an expected-set conflict check and atomic save; P09/P11 expose own-session listing and revocation; P13 restoration clears enterprise sessions and preserves a recorded suspension in a synthetic database check. P10/P11 include first-password error retention, duplicate-action prevention and modal select keyboard handling. See [evidence](../../reports/enterprise-sessions-and-recovery.md). Central credentials, MFA/device authorization, production recovery and hosting acceptance are outstanding.
