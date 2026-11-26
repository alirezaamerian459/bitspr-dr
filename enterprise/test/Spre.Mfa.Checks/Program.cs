using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using OtpNet;
using Spre.Application;
using Spre.Persistence;

using var connection = new SqliteConnection("Data Source=:memory:");
connection.Open();
using var db = new EnterpriseDbContext(new DbContextOptionsBuilder<EnterpriseDbContext>().UseSqlite(connection).Options);
db.Database.EnsureCreated();
var clock = new TestClock();
var memberId = Guid.NewGuid();
var orgId = Guid.NewGuid();
db.Organizations.Add(new OrganizationRow { Id = orgId, Name = "Synthetic organization" });
var password = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
var passwords = new PasswordHasher<MemberRow>();
var member = new MemberRow { Id = memberId, OrganizationId = orgId, Username = "synthetic-employee", PasswordHash = "", Role = 0, State = 1 };
member.PasswordHash = passwords.HashPassword(member, password); db.Members.Add(member);
db.SaveChanges();
var sessions = new SessionService(db, clock, new SessionPolicy(true));
var service = new MfaService(db, sessions, new EphemeralDataProtectionProvider(), clock, passwords);
var count = 0;
await Denied(async () => { await sessions.CreateAsync(memberId); }, "password-only session denied");
var challenge = await service.BeginAsync(memberId);
Check(challenge.Status == "mfa_enrollment", "enrollment required");
Check(await sessions.ResolveAsync(challenge.Ticket) is null, "ticket grants no management session");
var enrollment = await service.BeginEnrollmentAsync(challenge.Ticket);
Check(!db.Mfa.Single().ProtectedSecret.Contains(enrollment.Secret), "stored secret protected");
var totp = new Totp(Base32Encoding.ToBytes(enrollment.Secret));
var login = await service.CompleteAsync(challenge.Ticket, totp.ComputeTotp(clock.GetUtcNow().UtcDateTime));
Check(login is not null && login.RecoveryCodes.Count == 10 && await sessions.ResolveAsync(login.AccessToken) is not null,
    "verified enrollment creates session and recovery codes");
Check(db.RecoveryCodes.Count() == 10 && !db.RecoveryCodes.Any(c => c.CodeHash == login!.RecoveryCodes[0]),
    "recovery values stored only as hashes");
await Denied(async () => { await service.CompleteAsync(challenge.Ticket, totp.ComputeTotp()); }, "enrollment ticket consumed");
var next = await service.BeginAsync(memberId);
Check(next.Status == "mfa_required", "subsequent login requires code");
Check(await service.CompleteAsync(next.Ticket, totp.ComputeTotp(clock.GetUtcNow().UtcDateTime)) is null,
    "same time-step code cannot be replayed");
clock.Now = clock.Now.AddSeconds(31);
Check(await service.CompleteAsync(next.Ticket, totp.ComputeTotp(clock.GetUtcNow().UtcDateTime)) is not null,
    "fresh code permits next login");
var recovery = await service.BeginAsync(memberId);
Check(await service.CompleteAsync(recovery.Ticket, login!.RecoveryCodes[0]) is not null, "recovery code permits login");
var replay = await service.BeginAsync(memberId);
Check(await service.CompleteAsync(replay.Ticket, login.RecoveryCodes[0]) is null, "recovery code is single use");
var limited = await service.BeginAsync(memberId);
for (var attempt = 0; attempt < 5; attempt++) Check(await service.CompleteAsync(limited.Ticket, "invalid") is null, "invalid code denied");
clock.Now = clock.Now.AddSeconds(31);
await Denied(async () => { await service.CompleteAsync(limited.Ticket, totp.ComputeTotp(clock.GetUtcNow().UtcDateTime)); },
    "challenge attempt limit enforced");
var expired = await service.BeginAsync(memberId);
clock.Now = clock.Now.AddMinutes(6);
await Denied(async () => { await service.CompleteAsync(expired.Ticket, totp.ComputeTotp(clock.GetUtcNow().UtcDateTime)); }, "expired ticket denied");
var newCodes = await service.RegenerateRecoveryCodesAsync(memberId, login.AccessToken, password, login.RecoveryCodes[1]);
Check(newCodes.Count == 10 && db.RecoveryCodes.Count() == 10, "recovery codes regenerated transactionally");
var oldCode = await service.BeginAsync(memberId);
Check(await service.CompleteAsync(oldCode.Ticket, login.RecoveryCodes[2]) is null, "old recovery set invalidated");
await Denied(async () => { await service.RegenerateRecoveryCodesAsync(memberId, login.AccessToken, "wrong", newCodes[0]); }, "regeneration requires current password");
var freshRecovery = await service.BeginAsync(memberId);
Check(await service.CompleteAsync(freshRecovery.Ticket, newCodes[0]) is not null, "fresh recovery works after regeneration");
for (var attempt = 0; attempt < 5; attempt++)
{
    var distributed = await service.BeginAsync(memberId);
    Check(await service.CompleteAsync(distributed.Ticket, "invalid") is null, "invalid code denied across separate challenges");
}
var locked = await service.BeginAsync(memberId);
Check(await service.CompleteAsync(locked.Ticket, newCodes[1]) is null, "account-wide lockout defeats challenge rotation");
clock.Now = clock.Now.AddMinutes(6);
var unlocked = await service.BeginAsync(memberId);
Check(await service.CompleteAsync(unlocked.Ticket, newCodes[1]) is not null, "verification resumes after lockout");
var revoked = await service.BeginAsync(memberId);
await sessions.RevokeMemberAsync(memberId);
await Denied(async () => { await service.CompleteAsync(revoked.Ticket, totp.ComputeTotp(clock.GetUtcNow().UtcDateTime)); }, "member revocation invalidates ticket");
Console.WriteLine($"SPRE MFA checks passed ({count} assertions).");

void Check(bool condition, string name) { count++; if (!condition) throw new Exception($"Failed: {name}"); }
async Task Denied(Func<Task> action, string name)
{
    try { await action(); }
    catch (UnauthorizedAccessException) { count++; return; }
    throw new Exception($"Failed: {name}");
}
sealed class TestClock : TimeProvider
{
    public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;
    public override DateTimeOffset GetUtcNow() => Now;
}
