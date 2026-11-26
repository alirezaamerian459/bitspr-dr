using System.Security.Cryptography;
using Fido2NetLib;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Spre.Application;
using Spre.Persistence;

using var connection = new SqliteConnection("Data Source=:memory:");
connection.Open();
using var db = new EnterpriseDbContext(new DbContextOptionsBuilder<EnterpriseDbContext>().UseSqlite(connection).Options);
db.Database.EnsureCreated();
var org = Guid.NewGuid(); var ceoId = Guid.NewGuid(); var employeeId = Guid.NewGuid(); var otherOrg = Guid.NewGuid(); var outsiderId = Guid.NewGuid();
var password = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
var hasher = new PasswordHasher<MemberRow>();
db.Organizations.AddRange(new OrganizationRow { Id = org, Name = "Synthetic company" }, new OrganizationRow { Id = otherOrg, Name = "Synthetic other company" });
foreach (var tuple in new[] { (ceoId, org, 1), (employeeId, org, 0), (outsiderId, otherOrg, 1) })
{
    var member = new MemberRow { Id = tuple.Item1, OrganizationId = tuple.Item2, Username = "synthetic-" + tuple.Item1.ToString("N"), PasswordHash = "", Role = tuple.Item3, State = 1 };
    member.PasswordHash = hasher.HashPassword(member, password); db.Members.Add(member);
}
db.SaveChanges();
var sessions = new SessionService(db, TimeProvider.System, new SessionPolicy(true));
var token = await sessions.CreateAsync(employeeId, mfaVerified: true);
var plainSessions = new SessionService(db, TimeProvider.System);
var plain = await plainSessions.CreateAsync(employeeId);
const string origin = "https://company.example.test";
var devices = new DeviceService(db, sessions, hasher, new DevicePolicy(origin), TimeProvider.System);
var count = 0;
await Expect<UnauthorizedAccessException>(async () => { await devices.BeginRegistrationAsync(employeeId, plain, "Synthetic device", password); }, "MFA session required");
await Expect<UnauthorizedAccessException>(async () => { await devices.BeginRegistrationAsync(employeeId, token, "Synthetic device", "wrong"); }, "password required");
var options = await devices.BeginRegistrationAsync(employeeId, token, "Synthetic device", password);
using var authenticator = new SyntheticAuthenticator();
await Expect<Fido2VerificationException>(async () => { await devices.CompleteRegistrationAsync(employeeId, token, options.CeremonyId,
    authenticator.Register(options, "https://other.example.test")); }, "wrong origin denied");
await Expect<Fido2VerificationException>(async () => { await devices.CompleteRegistrationAsync(employeeId, token, options.CeremonyId,
    authenticator.Register(options, origin, verified: false)); }, "registration requires UV");
var device = await devices.CompleteRegistrationAsync(employeeId, token, options.CeremonyId, authenticator.Register(options, origin));
Check(device.State == 0, "new authenticator requires approval");
Check((await devices.ListAsync(outsiderId)).Count == 0 && (await devices.ListAsync(employeeId)).Count == 1, "organization and employee isolation");
await Expect<UnauthorizedAccessException>(() => devices.ChangeStateAsync(employeeId, device.Id, 1), "employee cannot approve");
await Expect<KeyNotFoundException>(() => devices.ChangeStateAsync(outsiderId, device.Id, 1), "cross-organization approval denied");
await Expect<KeyNotFoundException>(async () => { await devices.BeginBindingAsync(employeeId, token, device.Id); }, "pending authenticator cannot bind");
await devices.ChangeStateAsync(ceoId, device.Id, 1);
var binding = await devices.BeginBindingAsync(employeeId, token, device.Id);
await Expect<Fido2VerificationException>(() => devices.CompleteBindingAsync(employeeId, token, binding.CeremonyId,
    authenticator.Assert(binding, origin, employeeId, verified: false)), "binding requires UV");
await devices.CompleteBindingAsync(employeeId, token, binding.CeremonyId, authenticator.Assert(binding, origin, employeeId));
Check(await sessions.ResolveAsync(token) is not null && await db.Sessions.AsNoTracking().AnyAsync(s => s.DeviceId == device.Id), "verified session bound");
await Expect<UnauthorizedAccessException>(() => devices.CompleteBindingAsync(employeeId, token, binding.CeremonyId,
    authenticator.Assert(binding, origin, employeeId)), "ceremony single use");
await devices.ChangeStateAsync(ceoId, device.Id, 2);
Check(await sessions.ResolveAsync(token) is null, "revoking authenticator denies linked session");
await Expect<InvalidOperationException>(() => devices.ChangeStateAsync(ceoId, device.Id, 1), "revoked authenticator cannot be reactivated");
var otherToken = await sessions.CreateAsync(employeeId, mfaVerified: true);
var syncOptions = await devices.BeginRegistrationAsync(employeeId, otherToken, "Synthetic syncable authenticator", password);
using var syncAuthenticator = new SyntheticAuthenticator();
var syncDevice = await devices.CompleteRegistrationAsync(employeeId, otherToken, syncOptions.CeremonyId,
    syncAuthenticator.Register(syncOptions, origin, backupEligible: true));
await Expect<InvalidOperationException>(() => devices.ChangeStateAsync(ceoId, syncDevice.Id, 1), "syncable authenticator cannot establish unique device identity");
Console.WriteLine($"SPRE device checks passed ({count} assertions). Synthetic authenticator only.");

void Check(bool condition, string name) { count++; if (!condition) throw new Exception($"Failed: {name}"); }
async Task Expect<T>(Func<Task> action, string name) where T : Exception
{
    try { await action(); }
    catch (T) { count++; return; }
    throw new Exception($"Failed: {name}");
}
