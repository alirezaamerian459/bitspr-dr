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
Check(await service.VerifyActiveCredentialsAsync(orgId, "!", permanent) is null,
    "invalid login identifier is denied without an exception");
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
var firstSession = await sessions.CreateAsync(member.Id);
var secondSession = await sessions.CreateAsync(member.Id);
var adminSession = await sessions.CreateAsync(ceoId);
var ownSessions = await sessions.ListOwnAsync(member.Id, firstSession);
Check(ownSessions.Count == 2 && ownSessions.Count(s => s.IsCurrent) == 1,
    "only own active sessions listed and current session identified");
var adminSessionId = (await sessions.ListOwnAsync(ceoId, adminSession)).Single().Id;
Check(!await sessions.RevokeOwnAsync(firstSession, adminSessionId) &&
    await sessions.ResolveAsync(adminSession) is not null, "cannot revoke another member session");
Check(await sessions.RevokeOwnAsync(firstSession, ownSessions.Single(s => !s.IsCurrent).Id) &&
    await sessions.ResolveAsync(secondSession) is null && await sessions.ResolveAsync(firstSession) is not null,
    "targeted revocation keeps current session active");
Check(await sessions.RevokeOwnAsync(firstSession, ownSessions.Single(s => s.IsCurrent).Id) &&
    await sessions.ResolveAsync(firstSession) is null, "can revoke current session");
var management = new OrganizationManagementService(db, hasher, sessions, TimeProvider.System);
Check(!await management.VerifyAdministratorPasswordAsync(ceoId, "wrong"), "wrong admin password denied");
Check(!await management.VerifyAdministratorPasswordAsync(member.Id, permanent), "employee cannot reauthenticate as admin");
Check((await management.ListEmployeesAsync(ceoId)).Count == 2, "admin lists organization members");
try
{
    await management.ListEmployeesAsync(member.Id);
    throw new Exception("employee listed organization members");
}
catch (UnauthorizedAccessException) { }
var newSession = await sessions.CreateAsync(member.Id);
await management.ChangeEmployeeStateAsync(ceoId, member.Id, MemberState.Suspended);
Check(await sessions.ResolveAsync(newSession) is null, "suspension revokes session");
await management.ChangeEmployeeStateAsync(ceoId, member.Id, MemberState.Active);
Check((await management.ListEmployeesAsync(ceoId)).Single(e => e.Id == member.Id).State == MemberState.Active,
    "reactivation restores identity");
var revocableSession = await sessions.CreateAsync(member.Id);
await management.RevokeEmployeeSessionsAsync(ceoId, member.Id);
Check(await sessions.ResolveAsync(revocableSession) is null, "admin ends employee sessions");
Check(db.Members.Single(m => m.Id == member.Id).State == (int)MemberState.Active,
    "ending sessions does not suspend employee");
var credentialId = Guid.NewGuid();
db.Credentials.Add(new CredentialRow { Id = credentialId, OrganizationId = orgId, CreatorId = ceoId,
    RelyingPartyId = "example.test", AccountLabel = "Synthetic passkey", State = (int)CredentialState.Active });
await db.SaveChangesAsync();
await management.SetAssignmentAsync(ceoId, credentialId, member.Id, true);
Check((await management.ListVirtualVaultsAsync(ceoId)).Single(v => v.MemberId == member.Id).ActiveCredentialCount == 1,
    "admin sees employee vault assignment count");
Check((await management.ListVirtualVaultsAsync(member.Id)).Count == 1 &&
    (await management.ListVirtualVaultsAsync(member.Id)).Single().MemberId == member.Id,
    "employee sees only own vault");
var secondMemberId = Guid.NewGuid();
db.Members.Add(new MemberRow { Id = secondMemberId, OrganizationId = orgId,
    Username = "bob", PasswordHash = "synthetic-hash", Role = (int)MemberRole.Employee,
    State = (int)MemberState.Active });
await db.SaveChangesAsync();
await management.TransferAssignmentAsync(ceoId, credentialId, member.Id, secondMemberId);
Check(!await management.CanUseCredentialAsync(member.Id, credentialId) &&
    await management.CanUseCredentialAsync(secondMemberId, credentialId), "transfer atomically changes access");
try
{
    await management.TransferAssignmentAsync(ceoId, credentialId, member.Id, ceoId);
    throw new Exception("stale source transfer succeeded");
}
catch (InvalidOperationException) { }
Check(!await management.CanUseCredentialAsync(ceoId, Guid.NewGuid()) &&
    await management.CanUseCredentialAsync(secondMemberId, credentialId), "stale transfer leaves destination intact");
await management.TransferAssignmentAsync(ceoId, credentialId, secondMemberId, member.Id);
Check(await management.CanUseCredentialAsync(member.Id, credentialId), "transfer restores original assignment");
await management.ReplaceAssignmentsAsync(ceoId, credentialId, [member.Id], [secondMemberId]);
Check(!await management.CanUseCredentialAsync(member.Id, credentialId) &&
    await management.CanUseCredentialAsync(secondMemberId, credentialId), "replacement changes complete assignment set");
try
{
    await management.ReplaceAssignmentsAsync(ceoId, credentialId, [member.Id], [ceoId]);
    throw new Exception("stale replacement succeeded");
}
catch (InvalidOperationException) { }
Check(await management.CanUseCredentialAsync(secondMemberId, credentialId), "stale replacement keeps assignments");
try
{
    await management.ReplaceAssignmentsAsync(ceoId, credentialId, [secondMemberId], [member.Id, Guid.NewGuid()]);
    throw new Exception("invalid destination accepted");
}
catch (ArgumentException) { }
Check(await management.CanUseCredentialAsync(secondMemberId, credentialId) &&
    !await management.CanUseCredentialAsync(member.Id, credentialId), "invalid batch has no partial grants");
await management.ReplaceAssignmentsAsync(ceoId, credentialId, [secondMemberId], [member.Id]);
Check(await management.CanUseCredentialAsync(member.Id, credentialId), "assigned employee can use active credential");
Check((await management.ListCredentialsAsync(member.Id)).Single().Id == credentialId,
    "employee sees assigned active credential metadata");
await management.SetCredentialVisibilityAsync(ceoId, credentialId, true);
Check(await management.CanUseCredentialAsync(member.Id, credentialId) &&
    !await management.CanUseCredentialAsync(secondMemberId, credentialId),
    "public vault metadata alone does not grant an unassigned employee native credential use");
db.ExternalVaultBindings.Add(new ExternalVaultBindingRow
{
    CredentialId = credentialId,
    OrganizationId = orgId,
    ProviderOrigin = "https://example.test",
    BitwardenOrganizationId = "synthetic-organization",
    BitwardenCollectionId = "synthetic-collection",
    BitwardenCipherId = "synthetic-cipher",
    State = (int)ExternalVaultBindingState.Observed,
    LastObservedAtUnixSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
});
await db.SaveChangesAsync();
Check(await management.CanUseCredentialAsync(member.Id, credentialId) &&
    await management.CanUseCredentialAsync(secondMemberId, credentialId),
    "observed native organization binding authorizes public vault use");
Check((await management.ListCredentialsAsync(secondMemberId, publicOnly: true)).Single(c => c.Id == credentialId).IsPublic,
    "public vault metadata is visible to another employee");
Check((await management.ListVirtualVaultsAsync(secondMemberId)).Single(v => v.IsPublic).ActiveCredentialCount == 1,
    "employee sees the company public vault");
await management.SetCredentialVisibilityAsync(ceoId, credentialId, false);
Check(await management.CanUseCredentialAsync(member.Id, credentialId) &&
    !await management.CanUseCredentialAsync(secondMemberId, credentialId),
    "removing public visibility restores explicit assignment enforcement");
await management.SetCredentialStateAsync(ceoId, credentialId, CredentialState.Disabled);
Check(!await management.CanUseCredentialAsync(member.Id, credentialId), "disabled credential cannot be used");
Check((await management.ListCredentialsAsync(member.Id)).Count == 0,
    "disabled credential hidden from employee");
await management.SetCredentialStateAsync(ceoId, credentialId, CredentialState.Active);
await management.SetAssignmentAsync(ceoId, credentialId, member.Id, false);
Check((await management.ListVirtualVaultsAsync(member.Id)).Single().ActiveCredentialCount == 0,
    "unassigned credential removed from employee vault");
Check(!await management.CanUseCredentialAsync(member.Id, credentialId), "unassigned employee cannot use credential");
Check((await management.ListCredentialsAsync(member.Id)).Count == 0,
    "unassigned credential hidden from employee");
try
{
    await management.ChangeEmployeeStateAsync(ceoId, ceoId, MemberState.Suspended);
    throw new Exception("last administrator suspended");
}
catch (InvalidOperationException) { }
var profileSession = await sessions.CreateAsync(member.Id);
var replacementUsername = "alice-renamed";
await management.ChangeOwnCredentialsAsync(member.Id, permanent, replacementUsername, "");
Check(await sessions.ResolveAsync(profileSession) is null, "profile change revokes session");
Check((await management.ListEmployeesAsync(ceoId)).Single(e => e.Id == member.Id).Username == replacementUsername,
    "username changes without changing member ID");
var ownAudit = await management.ListOwnAuditAsync(member.Id);
Check(ownAudit.Any(a => a.Action == "employee.profile_change"), "employee sees own activity");
Check(!ownAudit.Any(a => a.Action == "credential.assign"), "employee cannot see unrelated admin activity");
await management.ResetEmployeePasswordAsync(ceoId, member.Id,
    Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
Check((await management.ListEmployeesAsync(ceoId)).Single(e => e.Id == member.Id).State == MemberState.Invited,
    "admin reset requires first password change");
Check((await management.ListAuditAsync(ceoId)).Count >= 8, "management actions audited");
var otherOrgId = Guid.NewGuid();
var otherMemberId = Guid.NewGuid();
db.Organizations.Add(new OrganizationRow { Id = otherOrgId, Name = "Other synthetic organization" });
db.Members.Add(new MemberRow { Id = otherMemberId, OrganizationId = otherOrgId,
    Username = "outsider", PasswordHash = "synthetic-hash", Role = (int)MemberRole.Employee,
    State = (int)MemberState.Active });
await db.SaveChangesAsync();
Check(!(await management.ListVirtualVaultsAsync(ceoId)).Any(v => v.MemberId == otherMemberId),
    "other organization vault hidden");
Check(!await management.CanUseCredentialAsync(otherMemberId, credentialId), "other organization cannot use credential");
try
{
    await management.ChangeEmployeeStateAsync(ceoId, otherMemberId, MemberState.Suspended);
    throw new Exception("cross-organization state change succeeded");
}
catch (KeyNotFoundException) { }
try
{
    await management.SetAssignmentAsync(ceoId, credentialId, otherMemberId, true);
    throw new Exception("cross-organization assignment succeeded");
}
catch (KeyNotFoundException) { }
try
{
    await management.ChangeRoleAsync(ceoId, ceoId, MemberRole.Employee);
    throw new Exception("last administrator demoted");
}
catch (InvalidOperationException) { }
Check((await management.ListEmployeesAsync(ceoId)).Count == 3, "other organization not listed");
var employeeTemp = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
try
{
    await service.CreateEmployeeAsync(member.Id, "other", employeeTemp);
    throw new Exception("employee gained admin rights");
}
catch (UnauthorizedAccessException) { }
var inventory = await management.ListCredentialsAsync(ceoId);
Check((await management.CredentialSummaryAsync(ceoId)).TotalCredentials == inventory.Count, "summary counts full visible inventory");
Check((await management.ListCredentialsAsync(ceoId, limit: 1)).Count == Math.Min(1, inventory.Count), "credential page bounded");
Check((await management.ListCredentialsAsync(ceoId, search: "no-match.example.invalid")).Count == 0, "credential search filtered in database");
Check(!(await management.ListCredentialsAsync(ceoId, assigneeId: otherMemberId)).Any(), "foreign vault inventory hidden");
try { await management.ListCredentialsAsync(ceoId, limit: 101); throw new Exception("unbounded page accepted"); }
catch (ArgumentException) { }
var copySourceId = Guid.NewGuid();
var copyDestinationId = Guid.NewGuid();
db.Members.AddRange(
    new MemberRow { Id = copySourceId, OrganizationId = orgId, Username = "copy-source", PasswordHash = "synthetic-hash",
        Role = (int)MemberRole.Employee, State = (int)MemberState.Active },
    new MemberRow { Id = copyDestinationId, OrganizationId = orgId, Username = "copy-destination", PasswordHash = "synthetic-hash",
        Role = (int)MemberRole.Employee, State = (int)MemberState.Active });
var copyCredentialId = Guid.NewGuid();
db.Credentials.Add(new CredentialRow { Id = copyCredentialId, OrganizationId = orgId, CreatorId = copySourceId,
    RelyingPartyId = "example.test", AccountLabel = "Copy acceptance credential", State = (int)CredentialState.Active });
db.Assignments.Add(new AssignmentRow { OrganizationId = orgId, CredentialId = copyCredentialId, MemberId = copySourceId });
await db.SaveChangesAsync();
var transfers = new CredentialTransferService(db, TimeProvider.System);
var preparedCopy = await transfers.PrepareAsync(ceoId, CredentialTransferKind.IndividualCopy,
    copySourceId, copyDestinationId, [copyCredentialId]);
Check(preparedCopy.State == CredentialTransferState.AwaitingImport && preparedCopy.RequestedCount == 1 &&
    preparedCopy.Items.Single().State == CredentialTransferItemState.Pending, "native copy starts awaiting import");
Check(await db.Assignments.AnyAsync(a => a.CredentialId == copyCredentialId && a.MemberId == copySourceId) &&
    !await db.Assignments.AnyAsync(a => a.CredentialId == copyCredentialId && a.MemberId == copyDestinationId),
    "copy preserves source and does not grant destination early");
var retriedCopy = await transfers.PrepareAsync(ceoId, CredentialTransferKind.IndividualCopy,
    copySourceId, copyDestinationId, [copyCredentialId]);
Check(retriedCopy.Id == preparedCopy.Id && retriedCopy.Items.Count == 1,
    "an interrupted individual copy reuses the existing transfer without duplicating it");
var secondCopyCredentialId = Guid.NewGuid();
db.Credentials.Add(new CredentialRow { Id = secondCopyCredentialId, OrganizationId = orgId, CreatorId = copySourceId,
    RelyingPartyId = "second.example.test", AccountLabel = "Second copy acceptance credential", State = (int)CredentialState.Active });
db.Assignments.Add(new AssignmentRow { OrganizationId = orgId, CredentialId = secondCopyCredentialId, MemberId = copySourceId });
await db.SaveChangesAsync();
var fullRetry = await transfers.PrepareAsync(ceoId, CredentialTransferKind.FullVaultCopy,
    copySourceId, copyDestinationId, null);
Check(fullRetry.Items.Count == 1 && fullRetry.Items[0].CredentialId == secondCopyCredentialId,
    "full-vault retry targets only the credential not already pending or verified");
var ceoCopy = await transfers.PrepareAsync(ceoId, CredentialTransferKind.IndividualCopy,
    copySourceId, ceoId, [copyCredentialId]);
Check(ceoCopy.DestinationMemberId == ceoId &&
    await db.Assignments.AnyAsync(a => a.CredentialId == copyCredentialId && a.MemberId == copySourceId),
    "CEO can be an authorized native-copy destination without removing the source");
await transfers.CancelAsync(ceoId, ceoCopy.Id);
await transfers.CancelAsync(ceoId, preparedCopy.Id);
Check((await transfers.GetAsync(ceoId, preparedCopy.Id)).State == CredentialTransferState.Cancelled,
    "administrator can cancel an unverified copy");
var publicCredentialId = Guid.NewGuid();
db.Credentials.Add(new CredentialRow { Id = publicCredentialId, OrganizationId = orgId, CreatorId = copySourceId,
    RelyingPartyId = "public.example.test", AccountLabel = "Public copy acceptance credential", State = (int)CredentialState.Active, IsPublic = true });
db.Assignments.Add(new AssignmentRow { OrganizationId = orgId, CredentialId = publicCredentialId, MemberId = copySourceId });
await db.SaveChangesAsync();
var publicTransfer = await transfers.PrepareAsync(ceoId, CredentialTransferKind.PublicVaultCopy,
    null, null, [publicCredentialId]);
Check(await db.Credentials.Where(c => c.Id == publicCredentialId).Select(c => c.IsPublic).SingleAsync() &&
    publicTransfer.Items.Count >= 1 && publicTransfer.Items.All(i => i.State == CredentialTransferItemState.Pending) &&
    publicTransfer.Items.All(i => i.DestinationMemberId != copySourceId),
    "public copy creates pending native items only for employees without the credential");
Check(await management.CanUseCredentialAsync(copyDestinationId, publicCredentialId) == false,
    "public copy does not grant use before native observation");
var newlyEligibleId = Guid.NewGuid();
db.Members.Add(new MemberRow { Id = newlyEligibleId, OrganizationId = orgId, Username = "public-new-employee",
    PasswordHash = "synthetic-hash", Role = (int)MemberRole.Employee, State = (int)MemberState.Active });
await db.SaveChangesAsync();
var incrementalPublic = await transfers.PrepareAsync(ceoId, CredentialTransferKind.PublicVaultCopy,
    null, null, [publicCredentialId]);
Check(incrementalPublic.Items.Count == 1 && incrementalPublic.Items[0].DestinationMemberId == newlyEligibleId,
    "public copy retry targets only a newly eligible destination");
await transfers.CancelAsync(ceoId, incrementalPublic.Id);
await transfers.CancelAsync(ceoId, publicTransfer.Id);
Check((await transfers.GetAsync(ceoId, publicTransfer.Id)).State == CredentialTransferState.Cancelled,
    "public copy cancellation leaves provider credentials untouched");
var oldAuditId = Guid.NewGuid();
db.Audit.Add(new AuditRow { Id = oldAuditId, OrganizationId = orgId, ActorId = ceoId, TargetId = ceoId,
    Action = "synthetic.old", Result = "success", OccurredAtUtc = DateTimeOffset.UtcNow.AddDays(-31) });
await db.SaveChangesAsync();
Check(await AuditRetentionHostedService.PurgeBatchAsync(db, DateTimeOffset.UtcNow, 30) == 1 &&
    !await db.Audit.AnyAsync(a => a.Id == oldAuditId), "opt-in audit retention purges only expired rows");
Console.WriteLine("SPRE application checks passed (77 assertions).");

static void Check(bool condition, string name)
{
    if (!condition) throw new Exception($"Failed: {name}");
}
