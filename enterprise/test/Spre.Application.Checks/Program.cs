using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Spre.Application;
using Spre.Domain;
using Spre.Persistence;

using var connection = new SqliteConnection("Data Source=:memory:");
connection.Open();
var options = new DbContextOptionsBuilder<EnterpriseDbContext>().UseSqlite(connection).Options;
using var db = new EnterpriseDbContext(options);
db.Database.EnsureCreated();
var orgId = Guid.NewGuid();
var ceoId = Guid.NewGuid();
var hasher = new PasswordHasher<MemberRow>();
var ceo = new MemberRow
{
    Id = ceoId, OrganizationId = orgId, Username = "ceo", PasswordHash = "",
    Role = (int)MemberRole.Administrator, State = (int)MemberState.Active
};
ceo.PasswordHash = hasher.HashPassword(ceo, Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
db.Organizations.Add(new OrganizationRow { Id = orgId, Name = "Synthetic Organization" });
db.Members.Add(ceo);
db.SaveChanges();
var service = new EmployeeIdentityService(db, hasher, TimeProvider.System);
var temporary = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
var permanent = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
var member = await service.CreateEmployeeAsync(ceoId, " Alice ", temporary);
Check(member.Username == "alice" && member.State == MemberState.Invited, "employee created");
Check(await service.VerifyInitialCredentialsAsync(orgId, "ALICE", temporary), "temporary credential works");
Check(!await service.VerifyInitialCredentialsAsync(orgId, "alice", permanent), "wrong credential denied");
Check(db.Audit.Count() == 1, "creation audited");
await service.ChangeInitialPasswordAsync(member.Id, temporary, permanent);
Check(db.Members.Single(m => m.Id == member.Id).State == (int)MemberState.Active, "first change activates");
Check(!await service.VerifyInitialCredentialsAsync(orgId, "alice", temporary), "temporary credential expired");
Check(db.Audit.Count() == 2, "first change audited");
var sessions = new SessionService(db, TimeProvider.System);
var token = await sessions.CreateAsync(member.Id);
Check((await sessions.ResolveAsync(token))?.Id == member.Id, "active session resolves");
Check(await sessions.ResolveAsync(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))) is null,
    "unknown token denied");
await sessions.RevokeMemberAsync(member.Id);
Check(await sessions.ResolveAsync(token) is null, "revoked session denied");
var employeeTemp = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
try
{
    await service.CreateEmployeeAsync(member.Id, "other", employeeTemp);
    throw new Exception("employee gained admin rights");
}
catch (UnauthorizedAccessException) { }
Console.WriteLine("SPRE application checks passed (11 assertions).");

static void Check(bool condition, string name)
{
    if (!condition) throw new Exception($"Failed: {name}");
}
