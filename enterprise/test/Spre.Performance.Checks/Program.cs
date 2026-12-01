using System.Diagnostics;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Spre.Application;
using Spre.Domain;
using Spre.Persistence;

const string rpId = "accounts.example.test";
const string origin = "https://accounts.example.test";
var counts = new[] { 1_000, 5_000, 10_000 };
foreach (var count in counts)
    await Run(count);

async Task Run(int count)
{
    using var connection = new SqliteConnection("Data Source=:memory:");
    await connection.OpenAsync();
    await using var db = new EnterpriseDbContext(new DbContextOptionsBuilder<EnterpriseDbContext>().UseSqlite(connection).Options);
    await db.Database.EnsureCreatedAsync();
    var organizationId = Guid.NewGuid();
    var employeeId = Guid.NewGuid();
    db.Organizations.Add(new OrganizationRow { Id = organizationId, Name = "Synthetic performance company" });
    db.Members.Add(new MemberRow { Id = employeeId, OrganizationId = organizationId, Username = "synthetic-employee",
        PasswordHash = "synthetic", Role = (int)MemberRole.Employee, State = (int)MemberState.Active });
    db.RelyingPartyRules.Add(new RelyingPartyRuleRow { OrganizationId = organizationId, RelyingPartyId = rpId, Origin = origin });
    await db.SaveChangesAsync();

    var clock = TimeProvider.System;
    var sessions = new SessionService(db, clock, new SessionPolicy(RequireMfa: true));
    var token = await sessions.CreateAsync(employeeId, mfaVerified: true);
    var device = new DeviceRow { Id = Guid.NewGuid(), OrganizationId = organizationId, MemberId = employeeId,
        Name = "Synthetic performance device", CredentialId = "synthetic", PublicKey = [], State = 1,
        BackupEligible = false, CreatedAtUnixSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds() };
    db.Devices.Add(device);
    var session = await db.Sessions.SingleAsync(s => s.TokenHash == Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(token))));
    session.DeviceId = device.Id;
    var credentials = new List<CredentialRow>(count);
    var assignments = new List<AssignmentRow>(count);
    for (var index = 0; index < count; index++)
    {
        var credentialId = Guid.NewGuid();
        credentials.Add(new CredentialRow { Id = credentialId, OrganizationId = organizationId, CreatorId = employeeId,
            RelyingPartyId = rpId, AccountLabel = $"synthetic-{index:D5}@example.test", State = (int)CredentialState.Active });
        assignments.Add(new AssignmentRow { OrganizationId = organizationId, CredentialId = credentialId, MemberId = employeeId });
    }
    db.Credentials.AddRange(credentials);
    db.Assignments.AddRange(assignments);
    await db.SaveChangesAsync();

    var management = new OrganizationManagementService(db, new PasswordHasher<MemberRow>(), sessions, clock);
    var deviceService = new DeviceService(db, sessions, new PasswordHasher<MemberRow>(), new DevicePolicy("https://company.example.test"), clock);
    var managed = new ManagedCredentialService(db, sessions, deviceService, management, new EphemeralDataProtectionProvider(), clock);
    var hint = $"synthetic-{count - 1:D5}@example.test";
    // Warm the query plan, then measure only application authorization/page work.
    await managed.AuthorizeExternalUseAsync(employeeId, token, rpId, origin, hint);
    var authorizeTimes = new List<double>(3);
    var pageTimes = new List<double>(3);
    for (var repetition = 0; repetition < 3; repetition++)
    {
        var authorizeWatch = Stopwatch.StartNew();
        var authorization = await managed.AuthorizeExternalUseAsync(employeeId, token, rpId, origin, hint);
        authorizeWatch.Stop();
        if (!authorization.HasManagedMetadata) throw new InvalidOperationException("Synthetic metadata authorization was not found.");
        authorizeTimes.Add(authorizeWatch.Elapsed.TotalMilliseconds);

        var pageWatch = Stopwatch.StartNew();
        var page = await management.ListCredentialsAsync(employeeId, offset: count - 100, limit: 100);
        pageWatch.Stop();
        if (page.Count != 100) throw new InvalidOperationException("Synthetic credential page was not bounded to 100 records.");
        pageTimes.Add(pageWatch.Elapsed.TotalMilliseconds);
    }
    authorizeTimes.Sort();
    pageTimes.Sort();
    Console.WriteLine($"SPRE performance count={count} authorize_p50_ms={authorizeTimes[1]:F2} credentials_page_p50_ms={pageTimes[1]:F2}");
}
