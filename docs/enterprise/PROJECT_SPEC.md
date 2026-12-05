# Enterprise project specification

Status: proposed. Requirement IDs refer to the owner's v3 master specification. No implementation or provider compatibility is implied.

## Mission and scope

R01–R04: Retain SPR's working selection path. Build separate employee identities, company-owned credentials, logical vault views, permission management, CEO dashboard and a self-hosted service. Avoid paid enterprise dependencies only through independently licensed functionality. No shared CEO login, MAC authentication, copied employee keys, subscription bypass or unsupported remote signing. Targets are company-authorized PSN and Microsoft accounts only.

R05–R09: Organization owns each company credential; creator, owner and assignee are distinct. CEO uses a separate admin identity. Employees can register and use assigned credentials under enforced permissions. Provider account ownership and existing site sessions remain external facts, not conferred by an internal role.

ID01–ID06: Admin-only onboarding with preset unique username, short-lived temporary password, required first change, native Windows Hello/WebAuthn verification and device approval; stable opaque employee IDs; self-service username/password change; account states INVITED, ACTIVE, SUSPENDED, REMOVED; secure sessions, reset and audit without plaintext password recovery.

AUTH01–AUTH06: Deny by default at server. Virtual vaults are logical assignment views. Explicit restrictions override grants. Assignment, transfer, disable and revocation are authoritative, transactional and audited. External sessions and legacy passkeys need separate provider offboarding.

CRED01–CRED07: Employee-initiated registration and organization custody are a *feasibility question*. Separate credential lifecycle from assignments. Preserve exact SPR matching and normal verification. Unknown outcomes remain unresolved; offline managed signing fails closed. No raw private key to employee clients in an approved central design.

DEV01–DEV02: Registered cryptographic device identity is a secondary control. New devices require authenticated enrollment and policy approval; MAC/IP/fingerprint are not identity.

API01–API03, SEC01–SEC06, OPS01–OPS09 and G01–G05 are elaborated in the linked domain documents. The long-term size goals of 100+ employees, 10,000+ credentials per employee and one million total are unmeasured targets.

## Traceability

| IDs | Authority | Initial acceptance |
| --- | --- | --- |
| R01–R09, ID01–ID06 | This specification, [architecture](ARCHITECTURE.md) | Separate identities; company ownership; safe onboarding |
| AUTH01–AUTH06, DEV01–DEV02 | [Security](SECURITY.md), [data/API](DATA_AND_API.md) | Server rejects cross-user, stale and revoked requests |
| CRED01–CRED07 | [Architecture](ARCHITECTURE.md), [testing](TESTING.md) | Provider feasibility, lifecycle and SPR regression |
| API01–API03 | [Data/API](DATA_AND_API.md) | Authorized, validated, versioned contracts |
| SEC01–SEC06 | [Security](SECURITY.md) | Threat review and negative tests |
| OPS01–OPS09 | [Operations](OPERATIONS.md) | Measured capacity, restore and portable hosting |
| G01–G05 | [Roadmap](../../planning/enterprise/ROADMAP.md) and existing project policies | Evidence-backed phase gates |
| T01–T29 | [Testing](TESTING.md) | Run only after the relevant phase is authorized |

The v3 bootstrap text remains the complete requirements source until each requirement has a reviewed owner-approved section and test reference.
