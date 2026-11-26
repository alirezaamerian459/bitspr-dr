# Enterprise technology stack

The local prototype uses .NET 8, ASP.NET Core, EF Core SQLite 8.0.10 and a dependency-free dashboard served by the API. The dashboard reuses Bitwarden visual cues without importing its Angular runtime or claiming Bitwarden branding. Production dependencies and license obligations still require review.

| Layer | Candidate | Alternative or gate |
| --- | --- | --- |
| Employee client | Existing TypeScript/Angular browser fork | Preserve pinned revision until reviewed update |
| CEO dashboard | Static HTML, CSS and JavaScript for local prototype | Framework choice for production remains open |
| Backend | C# / ASP.NET Core modular monolith | Local loopback API implemented |
| Database | EF Core SQLite 8.0.10 for development | Migration tooling and production database undecided |
| Protected key service | Reviewed authenticator and key-management component | No choice until provider/WebAuthn feasibility proof |
| Deployment | Linux, Docker Compose, HTTPS reverse proxy | Same package on approved VPS or always-on physical host |
| Verification | Existing Jest/TypeScript tooling; xUnit and browser E2E if stack selected | No invented compatibility or performance results |

The inspected repository is Bitwarden Clients with a browser package at version 2026.11.0. Root license files include `LICENSE.txt`, `LICENSE_GPL.txt` and `LICENSE_BITWARDEN.txt`; file-level license boundaries and redistribution obligations are pending P01 review. The separate management prototype has not been packaged or distributed.
