# ADR-013 — Identity hardening, migrations and HTTPS staging

Status: implementation authorized by the owner's instruction to finish the application; production acceptance remains open.

The management prototype needs database upgrades, second-factor authentication and secure transport before any employee-facing staging test. Preserve the Bitwarden resolver and passkey algorithms while implementing these prerequisites in the independent service.

Decisions:

- Use versioned EF Core migrations. Refuse silent adoption of a database created with `EnsureCreated`; permit explicit adoption only after its schema exactly matches the initial migration. Preserve rows and refuse unfamiliar schemas.
- Require authenticator-app MFA by default. Use the MIT-licensed Otp.NET 1.4.1 implementation for TOTP. Five-minute, single-use login challenges grant no management access and permit at most five code attempts. Persist the accepted time step to reject code reuse. Ten random recovery codes are shown once and stored as hashes; each is consumed transactionally.
- Protect MFA secrets with ASP.NET Core Data Protection. Persist its key ring; use DPAPI on Windows for local development or an administrator-provisioned certificate. Require certificate protection for Linux MFA and staging. Key ring and its protection certificate are separate recovery assets from the SQLite database.
- Permit remote binding only in explicit staging mode with MFA, valid TLS and protection certificates, fixed HTTPS public origin, and explicit database/key-ring paths. Keep the default loopback. Use the same staging package on a VPS or dedicated host; do not claim deployment verification from source generation.
- Move the independent service to .NET 10 LTS and EF Core 10 because .NET 8 is out of support as of the report date. Install the SDK inside ignored workspace storage and verify Microsoft's archive checksum. The pinned Bitwarden checkout is unchanged.

Consequences: new accounts enroll MFA before receiving a management session. Losing both authenticator and recovery codes requires a separately secured operator recovery process, which remains open. Existing database backups need the key ring and protection certificate to recover MFA secrets. Backup rollback can resurrect older permissions/recovery-code records unless reconciled. TOTP provides an additional factor but does not constitute a trustworthy remote WebAuthn user-verification attestation and is not phishing-resistant administrator MFA.

Update 2026-11-27: full encrypted bundle restore now implements administrator password/MFA re-enrollment and suspended/revoked access lockdown. Chosen-host operator rehearsal and post-backup reconciliation remain required. ADR-014 records the separate company WebAuthn proof boundary.

References: [Microsoft support policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core), [Data Protection configuration](https://learn.microsoft.com/en-us/aspnet/core/security/data-protection/configuration/overview?view=aspnetcore-10.0), [Otp.NET](https://github.com/kspearrin/Otp.NET).
