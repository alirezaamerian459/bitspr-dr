using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Spre.Application;
using Spre.Domain;
using Spre.Persistence;

using var connection = new SqliteConnection("Data Source=:memory:"); connection.Open();
using var db = new EnterpriseDbContext(new DbContextOptionsBuilder<EnterpriseDbContext>().UseSqlite(connection).Options);
db.Database.EnsureCreated();
var clock = new TestClock(); var org = Guid.NewGuid(); var adminId = Guid.NewGuid(); var employeeId = Guid.NewGuid(); var id = Guid.NewGuid();
db.Organizations.Add(new OrganizationRow { Id = org, Name = "Synthetic organization" });
db.Members.AddRange(new MemberRow { Id = adminId, OrganizationId = org, Username = "synthetic-admin", PasswordHash = "synthetic-unused-hash", Role = 1, State = 1 },
    new MemberRow { Id = employeeId, OrganizationId = org, Username = "synthetic-employee", PasswordHash = "synthetic-unused-hash", Role = 0, State = 1 });
db.Credentials.Add(new CredentialRow { Id = id, OrganizationId = org, CreatorId = employeeId, RelyingPartyId = "example.test", AccountLabel = "Synthetic account", State = 1 });
db.ProtectedPasskeys.Add(new ProtectedPasskeyRow { Id = id, OrganizationId = org, WebAuthnCredentialId = "synthetic-id", PublicKey = [1], ProtectedPrivateKey = "synthetic-unused-ciphertext", UserHandle = [1], UserName = "synthetic@example.test" });
db.Assignments.Add(new AssignmentRow { OrganizationId = org, CredentialId = id, MemberId = employeeId }); await db.SaveChangesAsync();
var sessions = new SessionService(db, clock);
var management = new OrganizationManagementService(db, new PasswordHasher<MemberRow>(), sessions, clock);
var count = 0;
await Denied<UnauthorizedAccessException>(() => management.RequestCredentialDeletionAsync(employeeId, id, true), "employee cannot request deletion");
await Denied<InvalidOperationException>(() => management.RequestCredentialDeletionAsync(adminId, id, true), "active key must be disabled first");
await management.SetCredentialStateAsync(adminId, id, CredentialState.Disabled);
await Denied<ArgumentException>(() => management.RequestCredentialDeletionAsync(adminId, id, false), "alternative access acknowledgement required");
await management.RequestCredentialDeletionAsync(adminId, id, true);
Check(!await management.CanUseCredentialAsync(employeeId, id) && await db.ProtectedPasskeys.AnyAsync(k => k.Id == id), "pending deletion blocks use but retains key during interval");
await Denied<InvalidOperationException>(() => management.FinalizeCredentialDeletionAsync(adminId, id, "Synthetic account", true), "early deletion denied");
await management.CancelCredentialDeletionAsync(adminId, id);
Check((await db.Credentials.SingleAsync(c => c.Id == id)).State == (int)CredentialState.Disabled, "cancellation leaves key disabled");
await management.RequestCredentialDeletionAsync(adminId, id, true); clock.Now = clock.Now.AddDays(7);
await Denied<ArgumentException>(() => management.FinalizeCredentialDeletionAsync(adminId, id, "Wrong account", true), "wrong label denied");
await management.FinalizeCredentialDeletionAsync(adminId, id, "Synthetic account", true);
Check(!await db.ProtectedPasskeys.AnyAsync(k => k.Id == id) && !await db.Assignments.AnyAsync(a => a.CredentialId == id), "final deletion removes local key and assignments");
var tombstone = await db.Credentials.SingleAsync(c => c.Id == id);
Check(tombstone.State == (int)CredentialState.Deleted && tombstone.CreatorId == employeeId, "metadata retains organization ownership and creator");
Check(await db.Audit.AnyAsync(a => a.Action == "credential.local_key_delete"), "deletion audited");
var retainedId = Guid.NewGuid();
db.Credentials.Add(new CredentialRow { Id = retainedId, OrganizationId = org, CreatorId = employeeId, RelyingPartyId = "example.test", AccountLabel = "Retained synthetic account", State = 1 });
db.Mfa.Add(new MfaRow { MemberId = employeeId, OrganizationId = org, ProtectedSecret = "synthetic-unused-ciphertext", Enabled = true });
db.RecoveryCodes.Add(new RecoveryCodeRow { MemberId = employeeId, CodeHash = "synthetic-unused-hash" });
var deviceId = Guid.NewGuid();
db.Devices.Add(new DeviceRow { Id = deviceId, OrganizationId = org, MemberId = employeeId, Name = "Synthetic authenticator", CredentialId = "synthetic-authenticator", PublicKey = [1], State = 1 });
await db.SaveChangesAsync(); var token = await sessions.CreateAsync(employeeId, mfaVerified: true);
await Denied<InvalidOperationException>(() => management.ResetEmployeeMfaAsync(adminId, employeeId), "employee must be suspended before MFA reset");
await management.ChangeEmployeeStateAsync(adminId, employeeId, MemberState.Suspended);
await management.ResetEmployeeMfaAsync(adminId, employeeId);
Check(!await db.Mfa.AnyAsync(m => m.MemberId == employeeId) && !await db.RecoveryCodes.AnyAsync(c => c.MemberId == employeeId), "employee MFA and recovery reset");
Check((await db.Devices.AsNoTracking().SingleAsync(d => d.Id == deviceId)).State == 2 && await sessions.ResolveAsync(token) is null, "MFA reset revokes devices and sessions");
Check((await db.Members.SingleAsync(m => m.Id == employeeId)).State == 2 && await db.Credentials.AnyAsync(c => c.Id == retainedId), "MFA reset retains suspension and company records");
Console.WriteLine($"SPRE lifecycle checks passed ({count} assertions). Synthetic records only.");
void Check(bool condition, string name) { count++; if (!condition) throw new Exception($"Failed: {name}"); }
async Task Denied<T>(Func<Task> action, string name) where T : Exception
{
    try { await action(); }
    catch (T) { count++; return; }
    throw new Exception($"Failed: {name}");
}
sealed class TestClock : TimeProvider { public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow; public override DateTimeOffset GetUtcNow() => Now; }
