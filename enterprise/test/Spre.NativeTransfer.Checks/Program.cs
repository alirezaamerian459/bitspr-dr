using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Spre.Application;
using Spre.Domain;
using Spre.Persistence;

using var connection = new SqliteConnection("Data Source=:memory:");
connection.Open();
var options = new DbContextOptionsBuilder<EnterpriseDbContext>().UseSqlite(connection).Options;
await using var db = new EnterpriseDbContext(options);
await db.Database.EnsureCreatedAsync();

var orgId = Guid.NewGuid();
var ceoId = Guid.NewGuid();
var sourceId = Guid.NewGuid();
var destinationId = Guid.NewGuid();
var credentialId = Guid.NewGuid();
var transferId = Guid.NewGuid();
db.Organizations.Add(new OrganizationRow { Id = orgId, Name = "Synthetic SCME organization" });
db.Members.AddRange(
    Member(ceoId, "ceo", MemberRole.Administrator),
    Member(sourceId, "source", MemberRole.Employee),
    Member(destinationId, "destination", MemberRole.Employee));
db.Credentials.Add(new CredentialRow
{
    Id = credentialId, OrganizationId = orgId, CreatorId = sourceId,
    RelyingPartyId = "example.test", AccountLabel = "Synthetic passkey",
    WebAuthnCredentialId = "provider-credential", State = (int)CredentialState.Active
});
db.Assignments.Add(new AssignmentRow { OrganizationId = orgId, CredentialId = credentialId, MemberId = sourceId });
db.ExternalVaultCopyBindings.Add(new ExternalVaultCopyBindingRow
{
    OrganizationId = orgId, CredentialId = credentialId, MemberId = sourceId,
    ProviderOrigin = "https://example.test", BitwardenOrganizationId = "org-native",
    BitwardenCollectionId = "collection-native", BitwardenCipherId = "cipher-source",
    State = (int)ExternalVaultBindingState.Observed,
    LastObservedAtUnixSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
});
db.BitwardenAccountBindings.AddRange(
    Binding(orgId, sourceId, "11111111-1111-4111-8111-111111111111", "source@example.test"),
    Binding(orgId, destinationId, "22222222-2222-4222-8222-222222222222", "destination@example.test"));
db.CredentialTransfers.Add(new CredentialTransferRow
{
    Id = transferId, OrganizationId = orgId, InitiatedByMemberId = ceoId,
    SourceMemberId = sourceId, DestinationMemberId = destinationId,
    Kind = (int)CredentialTransferKind.IndividualCopy,
    State = (int)CredentialTransferState.AwaitingImport, RequestedCount = 1,
    CreatedAtUnixSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
});
db.CredentialTransferItems.Add(new CredentialTransferItemRow
{
    TransferId = transferId, OrganizationId = orgId, CredentialId = credentialId,
    DestinationMemberId = destinationId, State = (int)CredentialTransferItemState.Pending
});
await db.SaveChangesAsync();

var service = new NativeTransferAuthorizationService(db, new SessionService(db, TimeProvider.System), TimeProvider.System);
var authorization = await service.AuthorizeAsync(ceoId,
    new NativeTransferAuthorizationRequest(transferId, credentialId, destinationId));
Check(authorization.Authorization.Length >= 40, "authorization is an opaque one-time token");
Check(authorization.SourceBitwardenUserId != authorization.DestinationBitwardenUserId,
    "source and destination identities are distinct");

var copy = new NativeTransferCopyRequest(authorization.Authorization, transferId, credentialId,
    sourceId, destinationId, authorization.SourceBitwardenUserId, authorization.DestinationBitwardenUserId,
    authorization.SourceCipherId, authorization.ProviderCredentialId, authorization.RelyingPartyId,
    authorization.DestinationOrganizationId, authorization.DestinationCollectionIds.ToArray());
await service.ConsumeAsync(copy);
await service.CompleteAsync(authorization.Authorization, "cipher-destination", "provider-credential",
    "example.test", "created");
await service.CompleteAsync(authorization.Authorization, "cipher-destination", "provider-credential",
    "example.test", "created");
var stored = await db.NativeTransferAuthorizations.AsNoTracking().SingleAsync();
Check((NativeTransferAuthorizationState)stored.State == NativeTransferAuthorizationState.Completed,
    "native copy transitions to completed exactly once");
Check(stored.DestinationCipherId == "cipher-destination" && stored.CopyOutcome == "created",
    "completion records only opaque destination evidence");
Check(await db.Assignments.AnyAsync(a => a.OrganizationId == orgId && a.CredentialId == credentialId &&
    a.MemberId == destinationId), "completed native copy grants destination managed assignment");
try
{
    await service.ConsumeAsync(copy);
    throw new Exception("replay was accepted");
}
catch (InvalidOperationException) { }
try
{
    await service.AuthorizeAsync(ceoId,
        new NativeTransferAuthorizationRequest(transferId, credentialId, destinationId));
    throw new Exception("duplicate authorization was accepted");
}
catch (InvalidOperationException) { }
var priorNativeCopyFlag = Environment.GetEnvironmentVariable("SPRE_ENABLE_NATIVE_COPY");
Environment.SetEnvironmentVariable("SPRE_ENABLE_NATIVE_COPY", "false");
Check(!await new CredentialTransferService(db, TimeProvider.System)
    .EnsureCeoMasterCopyPendingAsync(sourceId, credentialId),
    "native-copy feature flag keeps automatic CEO request disabled");
Environment.SetEnvironmentVariable("SPRE_ENABLE_NATIVE_COPY", "true");
var ceoRequestCreated = await new CredentialTransferService(db, TimeProvider.System)
    .EnsureCeoMasterCopyPendingAsync(sourceId, credentialId);
Environment.SetEnvironmentVariable("SPRE_ENABLE_NATIVE_COPY", priorNativeCopyFlag);
Check(ceoRequestCreated, "observed company credential creates a pending CEO Master Vault request");
Check(await db.CredentialTransferItems.AnyAsync(i => i.CredentialId == credentialId &&
    i.DestinationMemberId == ceoId && i.State == (int)CredentialTransferItemState.Pending),
    "CEO Master Vault request remains pending until native destination authorization");
var reopened = await new CredentialTransferService(db, TimeProvider.System).PrepareAsync(ceoId,
    CredentialTransferKind.IndividualCopy, sourceId, ceoId, [credentialId]);
Check(reopened.Items.Count == 1 && reopened.Items[0].CredentialId == credentialId &&
    reopened.Items[0].DestinationMemberId == ceoId,
    "existing Transfer action reopens the exact pending CEO request");
var retry = await new CredentialTransferService(db, TimeProvider.System).PrepareAsync(ceoId,
    CredentialTransferKind.IndividualCopy, sourceId, destinationId, [credentialId]);
Check(retry.Id == transferId, "an interrupted native copy reuses the original transfer safely");
var failedTransferId = Guid.NewGuid();
db.CredentialTransfers.Add(new CredentialTransferRow
{
    Id = failedTransferId, OrganizationId = orgId, InitiatedByMemberId = ceoId,
    SourceMemberId = sourceId, DestinationMemberId = destinationId,
    Kind = (int)CredentialTransferKind.IndividualCopy,
    State = (int)CredentialTransferState.AwaitingImport, RequestedCount = 1,
    CreatedAtUnixSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
});
db.CredentialTransferItems.Add(new CredentialTransferItemRow
{
    TransferId = failedTransferId, OrganizationId = orgId, CredentialId = credentialId,
    DestinationMemberId = destinationId, State = (int)CredentialTransferItemState.Pending
});
await db.SaveChangesAsync();
var failedAuthorization = await service.AuthorizeAsync(ceoId,
    new NativeTransferAuthorizationRequest(failedTransferId, credentialId, destinationId));
var failedCopy = new NativeTransferCopyRequest(failedAuthorization.Authorization, failedTransferId, credentialId,
    sourceId, destinationId, failedAuthorization.SourceBitwardenUserId, failedAuthorization.DestinationBitwardenUserId,
    failedAuthorization.SourceCipherId, failedAuthorization.ProviderCredentialId, failedAuthorization.RelyingPartyId,
    failedAuthorization.DestinationOrganizationId, failedAuthorization.DestinationCollectionIds.ToArray());
await service.ConsumeAsync(failedCopy);
await service.FailAsync(failedAuthorization.Authorization, "vault_locked");
Check(await db.CredentialTransferItems.AnyAsync(i => i.TransferId == failedTransferId &&
    i.State == (int)CredentialTransferItemState.Failed && i.LastErrorCode == "vault_locked"),
    "failed native copy records the item error");
Check(await db.CredentialTransfers.Where(t => t.Id == failedTransferId)
    .Select(t => t.State).SingleAsync() == (int)CredentialTransferState.Failed,
    "failed native copy updates transfer status");
Console.WriteLine("SCME native transfer checks passed (15 assertions).");

MemberRow Member(Guid id, string username, MemberRole role) => new()
{
    Id = id, OrganizationId = orgId, Username = username, PasswordHash = "synthetic",
    Role = (int)role, State = (int)MemberState.Active
};

BitwardenAccountBindingRow Binding(Guid organizationId, Guid memberId, string userId, string email) => new()
{
    Id = Guid.NewGuid(), OrganizationId = organizationId, MemberId = memberId,
    BitwardenUserId = userId, AccountEmail = email,
    State = (int)BitwardenAccountBindingState.Approved,
    CreatedAtUnixSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
    LastSeenAtUnixSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
    ApprovedByMemberId = ceoId, ApprovedAtUnixSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
};

static void Check(bool condition, string name)
{
    if (!condition) throw new Exception($"Failed: {name}");
}
