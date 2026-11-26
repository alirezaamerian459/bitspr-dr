# Enterprise technology stack

Current (2026-11-27): .NET SDK 10.0.404, ASP.NET Core runtime 10.0.15, EF Core SQLite 10.0.15, Otp.NET 1.4.1, Fido2 4.3.3, ASP.NET Core Identity/Data Protection, static HTML/CSS/JavaScript. The browser retains its pinned source baseline with additive managed integration and reviewed runtime dependency patches (Angular 21.2.26, node-forge 1.4.4, multer 2.5.0). Docker images pin SDK/runtime versions; the API and backup tool commit NuGet lockfiles and Docker restores in locked mode. No additional database, queue, microservice or paid Bitwarden feature is introduced. [Current evidence](../../reports/enterprise-completion-run-2026-11-27.md).

## Historical stack proposal (superseded)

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
