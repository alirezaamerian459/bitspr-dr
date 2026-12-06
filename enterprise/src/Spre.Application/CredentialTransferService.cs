using Microsoft.EntityFrameworkCore;
using Spre.Domain;
using Spre.Persistence;

namespace Spre.Application;

public sealed record CredentialTransferItemView(Guid CredentialId, Guid DestinationMemberId,
    string DestinationUsername, CredentialTransferItemState State, DateTimeOffset? VerifiedAtUtc,
    string? LastErrorCode);

public sealed record CredentialTransferView(Guid Id, CredentialTransferKind Kind,
    CredentialTransferState State, Guid? SourceMemberId, Guid? DestinationMemberId,
    int RequestedCount, int VerifiedCount, DateTimeOffset CreatedAtUtc,
    DateTimeOffset? CompletedAtUtc, string? LastErrorCode,
    IReadOnlyList<CredentialTransferItemView> Items);

/// <summary>
/// Coordinates owner-authorized native Bitwarden export/import copies. This
/// service never receives an export file, vault key, cipher payload or private
/// WebAuthn key. A transfer becomes verified only after the native client has
/// observed the destination organization's encrypted cipher.
/// </summary>
public sealed class CredentialTransferService(
    EnterpriseDbContext database,
    TimeProvider clock)
{
    public async Task<CredentialTransferView> PrepareAsync(Guid actorId, CredentialTransferKind kind,
        Guid? sourceMemberId, Guid? destinationMemberId, IReadOnlyList<Guid>? requestedCredentialIds)
    {
        var actor = await RequireAdministratorAsync(actorId);
        if (!Enum.IsDefined(kind)) throw new ArgumentException("Invalid transfer kind.");
        if (sourceMemberId == actor.Id) throw new ArgumentException("The CEO is not an employee source vault.");
        if (sourceMemberId is not null && destinationMemberId == sourceMemberId)
            throw new ArgumentException("Source and destination must differ.");

        var destinationIds = await ResolveDestinationsAsync(actor.OrganizationId, kind, destinationMemberId);
        var credentialIds = await ResolveCredentialsAsync(actor.OrganizationId, kind, sourceMemberId, requestedCredentialIds);
        if (credentialIds.Count == 0) throw new InvalidOperationException("No eligible credentials were selected.");
        if (credentialIds.Count > 1000 || destinationIds.Count > 1000 || credentialIds.Count * destinationIds.Count > 1000)
            throw new ArgumentException("The transfer is limited to 1,000 credential copies.");

        var requestedPairs = credentialIds.SelectMany(credentialId => destinationIds,
            (credentialId, destinationId) => new TransferPair(credentialId, destinationId)).ToArray();
        var existingPairs = await database.CredentialTransferItems.AsNoTracking()
            .Where(i => i.OrganizationId == actor.OrganizationId && credentialIds.Contains(i.CredentialId) &&
                destinationIds.Contains(i.DestinationMemberId) &&
                (i.State == (int)CredentialTransferItemState.Pending ||
                 i.State == (int)CredentialTransferItemState.Verified))
            .Select(i => new TransferPair(i.CredentialId, i.DestinationMemberId)).ToArrayAsync();
        if (existingPairs.Length > 0 && kind != CredentialTransferKind.PublicVaultCopy)
            throw new InvalidOperationException("A native copy is already pending or verified for this destination.");
        var existingSet = existingPairs.ToHashSet();
        var transferPairs = kind == CredentialTransferKind.PublicVaultCopy
            ? requestedPairs.Where(pair => !existingSet.Contains(pair)).ToArray()
            : requestedPairs;
        if (transferPairs.Length == 0)
            throw new InvalidOperationException("All eligible Public Vault destinations already have a pending or verified copy.");

        var now = clock.GetUtcNow();
        var transfer = new CredentialTransferRow
        {
            Id = Guid.NewGuid(), OrganizationId = actor.OrganizationId,
            InitiatedByMemberId = actor.Id, SourceMemberId = sourceMemberId,
            DestinationMemberId = kind == CredentialTransferKind.PublicVaultCopy ? null : destinationIds.Single(),
            Kind = (int)kind, State = (int)CredentialTransferState.AwaitingImport,
            RequestedCount = transferPairs.Length,
            CreatedAtUnixSeconds = now.ToUnixTimeSeconds()
        };
        database.CredentialTransfers.Add(transfer);
        foreach (var pair in transferPairs)
            database.CredentialTransferItems.Add(new CredentialTransferItemRow
            {
                TransferId = transfer.Id, OrganizationId = actor.OrganizationId,
                CredentialId = pair.CredentialId, DestinationMemberId = pair.DestinationMemberId,
                State = (int)CredentialTransferItemState.Pending
            });

        database.Audit.Add(new AuditRow
        {
            Id = Guid.NewGuid(), OrganizationId = actor.OrganizationId, ActorId = actor.Id,
            TargetId = transfer.Id, Action = "credential.transfer.prepared", Result = "success",
            OccurredAtUtc = now
        });
        await database.SaveChangesAsync();
        return await GetAsync(actorId, transfer.Id);
    }

    public async Task<IReadOnlyList<CredentialTransferView>> ListAsync(Guid actorId, int offset = 0, int limit = 50)
    {
        if (offset is < 0 or > 100000 || limit is < 1 or > 100)
            throw new ArgumentException("Invalid transfer page.");
        var actor = await RequireAdministratorAsync(actorId);
        var transfers = await database.CredentialTransfers.AsNoTracking()
            .Where(t => t.OrganizationId == actor.OrganizationId)
            .OrderByDescending(t => t.CreatedAtUnixSeconds).ThenByDescending(t => t.Id)
            .Skip(offset).Take(limit).ToListAsync();
        return await ViewsAsync(actor.OrganizationId, transfers);
    }

    public async Task<CredentialTransferView> GetAsync(Guid actorId, Guid transferId)
    {
        var actor = await RequireAdministratorAsync(actorId);
        var transfer = await database.CredentialTransfers.AsNoTracking().SingleOrDefaultAsync(t =>
            t.Id == transferId && t.OrganizationId == actor.OrganizationId)
            ?? throw new KeyNotFoundException();
        return (await ViewsAsync(actor.OrganizationId, [transfer])).Single();
    }

    public async Task CancelAsync(Guid actorId, Guid transferId)
    {
        var actor = await RequireAdministratorAsync(actorId);
        var transfer = await database.CredentialTransfers.SingleOrDefaultAsync(t =>
            t.Id == transferId && t.OrganizationId == actor.OrganizationId)
            ?? throw new KeyNotFoundException();
        var state = (CredentialTransferState)transfer.State;
        if (state is CredentialTransferState.Cancelled or CredentialTransferState.Verified)
            throw new InvalidOperationException("This transfer is already closed.");
        transfer.State = (int)CredentialTransferState.Cancelled;
        transfer.LastErrorCode = "cancelled_by_administrator";
        await database.CredentialTransferItems.Where(i => i.TransferId == transfer.Id &&
            i.State == (int)CredentialTransferItemState.Pending)
            .ExecuteUpdateAsync(setters => setters.SetProperty(i => i.State, (int)CredentialTransferItemState.Skipped)
                .SetProperty(i => i.LastErrorCode, "cancelled_by_administrator"));
        database.Audit.Add(new AuditRow
        {
            Id = Guid.NewGuid(), OrganizationId = actor.OrganizationId, ActorId = actor.Id,
            TargetId = transfer.Id, Action = "credential.transfer.cancelled", Result = "success",
            OccurredAtUtc = clock.GetUtcNow()
        });
        await database.SaveChangesAsync();
    }

    private async Task<IReadOnlyList<Guid>> ResolveDestinationsAsync(Guid organizationId,
        CredentialTransferKind kind, Guid? destinationMemberId)
    {
        if (kind == CredentialTransferKind.PublicVaultCopy)
        {
            var members = await database.Members.AsNoTracking().Where(m => m.OrganizationId == organizationId &&
                m.Role == (int)MemberRole.Employee && m.State == (int)MemberState.Active && !m.MustChangePassword &&
                !database.MemberPermissions.Any(p => p.OrganizationId == organizationId && p.MemberId == m.Id && !p.CanUse))
                .Select(m => m.Id).ToArrayAsync();
            if (members.Length == 0) throw new InvalidOperationException("No active employee destinations are available.");
            return members;
        }
        if (destinationMemberId is null) throw new ArgumentException("A destination employee is required.");
        var destination = await database.Members.AsNoTracking().SingleOrDefaultAsync(m =>
            m.OrganizationId == organizationId && m.Id == destinationMemberId &&
            m.State == (int)MemberState.Active && !m.MustChangePassword)
            ?? throw new KeyNotFoundException();
        return [destination.Id];
    }

    private async Task<IReadOnlyList<Guid>> ResolveCredentialsAsync(Guid organizationId,
        CredentialTransferKind kind, Guid? sourceMemberId, IReadOnlyList<Guid>? requestedCredentialIds)
    {
        if (kind != CredentialTransferKind.PublicVaultCopy && sourceMemberId is null)
            throw new ArgumentException("A source employee is required.");
        if (sourceMemberId is { } source && !await database.Members.AnyAsync(m => m.OrganizationId == organizationId &&
            m.Id == source && m.Role == (int)MemberRole.Employee && m.State == (int)MemberState.Active && !m.MustChangePassword))
            throw new KeyNotFoundException();

        IQueryable<CredentialRow> query = database.Credentials.AsNoTracking().Where(c =>
            c.OrganizationId == organizationId && c.State == (int)CredentialState.Active);
        if (sourceMemberId is { } memberId)
            query = query.Where(c => database.Assignments.Any(a => a.OrganizationId == organizationId &&
                a.CredentialId == c.Id && a.MemberId == memberId));
        if (kind == CredentialTransferKind.PublicVaultCopy)
            query = query.Where(c => c.IsPublic);
        if (kind is CredentialTransferKind.IndividualCopy or CredentialTransferKind.SelectedCopy or CredentialTransferKind.PublicVaultCopy)
        {
            if (requestedCredentialIds is null || requestedCredentialIds.Count == 0)
                throw new ArgumentException("Select at least one credential.");
            if (requestedCredentialIds.Count > 1000 || requestedCredentialIds.Distinct().Count() != requestedCredentialIds.Count)
                throw new ArgumentException("Invalid credential selection.");
            query = query.Where(c => requestedCredentialIds.Contains(c.Id));
            if (kind == CredentialTransferKind.IndividualCopy && requestedCredentialIds.Count != 1)
                throw new ArgumentException("Individual copy requires one credential.");
        }
        var result = await query.Select(c => c.Id).ToArrayAsync();
        if (result.Length != (kind == CredentialTransferKind.FullVaultCopy ? result.Length : requestedCredentialIds?.Count ?? 0))
            throw new InvalidOperationException("One or more credentials are not active or are not assigned to the source.");
        return result;
    }

    private async Task<IReadOnlyList<CredentialTransferView>> ViewsAsync(Guid organizationId,
        IReadOnlyList<CredentialTransferRow> transfers)
    {
        var ids = transfers.Select(t => t.Id).ToArray();
        var items = await database.CredentialTransferItems.AsNoTracking()
            .Where(i => ids.Contains(i.TransferId)).ToListAsync();
        var memberIds = items.Select(i => i.DestinationMemberId).Distinct().ToArray();
        var names = await database.Members.AsNoTracking().Where(m => memberIds.Contains(m.Id))
            .ToDictionaryAsync(m => m.Id, m => m.Username);
        return transfers.Select(t => new CredentialTransferView(t.Id, (CredentialTransferKind)t.Kind,
            (CredentialTransferState)t.State, t.SourceMemberId, t.DestinationMemberId, t.RequestedCount,
            t.VerifiedCount, DateTimeOffset.FromUnixTimeSeconds(t.CreatedAtUnixSeconds),
            t.CompletedAtUnixSeconds is { } completed ? DateTimeOffset.FromUnixTimeSeconds(completed) : null,
            t.LastErrorCode, items.Where(i => i.TransferId == t.Id).Select(i => new CredentialTransferItemView(
                i.CredentialId, i.DestinationMemberId, names.GetValueOrDefault(i.DestinationMemberId, "Former member"),
                (CredentialTransferItemState)i.State,
                i.VerifiedAtUnixSeconds is { } verified ? DateTimeOffset.FromUnixTimeSeconds(verified) : null,
                i.LastErrorCode)).ToArray())).ToArray();
    }

    private async Task<MemberRow> RequireAdministratorAsync(Guid id) =>
        await database.Members.SingleOrDefaultAsync(m => m.Id == id && m.Role == (int)MemberRole.Administrator &&
            m.State == (int)MemberState.Active && !m.MustChangePassword)
        ?? throw new UnauthorizedAccessException();

    private readonly record struct TransferPair(Guid CredentialId, Guid DestinationMemberId);
}
