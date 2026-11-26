# Candidate technology stack

All versions and license obligations require verification against source and current vendor support before selection.

| Layer | Candidate | Alternative or gate |
| --- | --- | --- |
| Employee client | Existing TypeScript/Angular browser fork | Preserve pinned revision until reviewed update |
| CEO dashboard | Angular | Reuse existing client components only if license and coupling allow |
| Backend | C# / ASP.NET Core modular monolith | Compare with existing supported server code after discovery |
| Database | PostgreSQL | Existing supported relational engine if available |
| Protected key service | Reviewed authenticator and key-management component | No choice until provider/WebAuthn feasibility proof |
| Deployment | Linux, Docker Compose, HTTPS reverse proxy | Same package on approved VPS or always-on physical host |
| Verification | Existing Jest/TypeScript tooling; xUnit and browser E2E if stack selected | No invented compatibility or performance results |

The inspected repository is Bitwarden Clients with a browser package at version 2026.11.0. Root license files include `LICENSE.txt`, `LICENSE_GPL.txt` and `LICENSE_BITWARDEN.txt`; file-level license boundaries and redistribution obligations are pending P01 review. No new server or dashboard technology is selected by this planning draft.
