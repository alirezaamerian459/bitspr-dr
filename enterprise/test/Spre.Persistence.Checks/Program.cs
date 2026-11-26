using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Spre.Persistence;

using var connection = new SqliteConnection("Data Source=:memory:");
connection.Open();
using (var pragma = connection.CreateCommand())
{
    pragma.CommandText = "PRAGMA foreign_keys=ON";
    pragma.ExecuteNonQuery();
}
var options = new DbContextOptionsBuilder<EnterpriseDbContext>()
    .UseSqlite(connection).Options;
using var db = new EnterpriseDbContext(options);
db.Database.EnsureCreated();

var organizationId = Guid.NewGuid();
var memberId = Guid.NewGuid();
db.Organizations.Add(new OrganizationRow { Id = organizationId, Name = "Synthetic Organization" });
db.Members.Add(new MemberRow
{
    Id = memberId, OrganizationId = organizationId, Username = "alice",
    PasswordHash = "synthetic-hash-not-a-real-password", State = 1
});
db.SaveChanges();

db.Members.Add(new MemberRow
{
    Id = Guid.NewGuid(), OrganizationId = organizationId, Username = "alice",
    PasswordHash = "synthetic-hash-not-a-real-password"
});
Expect<DbUpdateException>(() => db.SaveChanges(), "duplicate username");
db.ChangeTracker.Clear();

db.Credentials.Add(new CredentialRow
{
    Id = Guid.NewGuid(), OrganizationId = organizationId, CreatorId = Guid.NewGuid(),
    RelyingPartyId = "example.test", AccountLabel = "synthetic", State = 0
});
Expect<DbUpdateException>(() => db.SaveChanges(), "missing creator");
db.ChangeTracker.Clear();

var credentialId = Guid.NewGuid();
db.Credentials.Add(new CredentialRow
{
    Id = credentialId, OrganizationId = organizationId, CreatorId = memberId,
    RelyingPartyId = "example.test", AccountLabel = "synthetic", State = 1
});
db.SaveChanges();
db.Assignments.Add(new AssignmentRow { OrganizationId = organizationId, CredentialId = credentialId, MemberId = memberId });
db.SaveChanges();
var otherOrganizationId = Guid.NewGuid();
var otherMemberId = Guid.NewGuid();
db.Organizations.Add(new OrganizationRow { Id = otherOrganizationId, Name = "Other Synthetic Organization" });
db.Members.Add(new MemberRow
{
    Id = otherMemberId, OrganizationId = otherOrganizationId, Username = "other",
    PasswordHash = "synthetic-hash-not-a-real-password"
});
db.SaveChanges();
db.Assignments.Add(new AssignmentRow
{
    OrganizationId = organizationId, CredentialId = credentialId, MemberId = otherMemberId
});
Expect<DbUpdateException>(() => db.SaveChanges(), "cross-organization assignment");
db.ChangeTracker.Clear();
Expect<DbUpdateException>(() =>
{
    db.Members.Remove(db.Members.Single(m => m.Id == memberId));
    db.SaveChanges();
}, "creator and assignment restrict deletion");
Console.WriteLine("SPRE persistence checks passed (4 constraints).");

static void Expect<T>(Action action, string name) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new Exception($"Constraint failed: {name}");
}
