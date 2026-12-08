using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Spre.Domain;
using Spre.Persistence;

namespace Spre.Application;

public sealed record BitwardenAccountBindingRequest(string BitwardenUserId, string AccountEmail);
public sealed record BitwardenAccountBindingView(Guid Id, Guid MemberId, string BitwardenUserId,
    string AccountEmail, BitwardenAccountBindingState State, DateTimeOffset LastSeenAtUtc,
    DateTimeOffset? ApprovedAtUtc);

public sealed record NativeTransferAuthorizationRequest(Guid TransferId, Guid CredentialId,
    Guid DestinationMemberId);

public sealed record NativeTransferCopyRequest(string Authorization, Guid TransferId, Guid CredentialId,
    Guid SourceMemberId, Guid DestinationMemberId, string SourceBitwardenUserId,
    string DestinationBitwardenUserId, string SourceCipherId, string? ProviderCredentialId,
    string RelyingPartyId, string? DestinationOrganizationId, string[] DestinationCollectionIds);

public sealed record NativeTransferAuthorizationView(string Authorization, Guid TransferId,
    Guid CredentialId, Guid SourceMemberId, Guid DestinationMemberId, string SourceBitwardenUserId,
    string DestinationBitwardenUserId, string SourceCipherId, string? ProviderCredentialId,
    string RelyingPartyId, string? DestinationOrganizationId, IReadOnlyList<string> DestinationCollectionIds,
    DateTimeOffset ExpiresAtUtc);

/// <summary>
/// Owns the non-secret control plane for native client-side credential copies. It never receives a
/// vault key, password, cipher payload or WebAuthn private key. Bearer authorizations are stored as
/// hashes, expire quickly and are bound to the exact transfer item and enrolled native accounts.
/// </summary>
public sealed class NativeTransferAuthorizationService(
    EnterpriseDbContext database,
    SessionService sessions,
    TimeProvider clock)
{
    private const int MaxOpaqueIdentifier = 128;
    private static readonly TimeSpan AuthorizationLifetime = TimeSpan.FromMinutes(2);

    public async Task<BitwardenAccountBindingView> EnrollAccountAsync(Guid actorId, string token,
        BitwardenAccountBindingRequest request)
    {
        var member = await RequireApprovedDeviceSessionAsync(actorId, token);
        ValidateUserId(request.BitwardenUserId);
        ValidateEmail(request.AccountEmail);
        var now = clock.GetUtcNow();
        var binding = await database.BitwardenAccountBindings.SingleOrDefaultAsync(b =>
            b.OrganizationId == member.OrganizationId && b.MemberId == member.Id);
        if (binding is not null && (BitwardenAccountBindingState)binding.State == BitwardenAccountBindingState.Approved &&
            !string.Equals(binding.BitwardenUserId, request.BitwardenUserId, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("An approved Bitwarden account is already bound to this member.");

        var conflicting = await database.BitwardenAccountBindings.AnyAsync(b =>
            b.OrganizationId == member.OrganizationId && b.BitwardenUserId == request.BitwardenUserId &&
            b.MemberId != member.Id && b.State != (int)BitwardenAccountBindingState.Revoked);
        if (conflicting) throw new InvalidOperationException("That Bitwarden account is already bound.");

        if (binding is null)
        {
            binding = new BitwardenAccountBindingRow
            {
                Id = Guid.NewGuid(), OrganizationId = member.OrganizationId, MemberId = member.Id,
                BitwardenUserId = request.BitwardenUserId.Trim(), AccountEmail = request.AccountEmail.Trim().ToLowerInvariant(),
                State = (int)BitwardenAccountBindingState.Pending,
                CreatedAtUnixSeconds = now.ToUnixTimeSeconds(), LastSeenAtUnixSeconds = now.ToUnixTimeSeconds()
            };
            database.BitwardenAccountBindings.Add(binding);
        }
        else
        {
            binding.BitwardenUserId = request.BitwardenUserId.Trim();
            binding.AccountEmail = request.AccountEmail.Trim().ToLowerInvariant();
            binding.LastSeenAtUnixSeconds = now.ToUnixTimeSeconds();
            if ((BitwardenAccountBindingState)binding.State == BitwardenAccountBindingState.Revoked)
                binding.State = (int)BitwardenAccountBindingState.Pending;
        }
        database.Audit.Add(new AuditRow { Id = Guid.NewGuid(), OrganizationId = member.OrganizationId,
            ActorId = member.Id, TargetId = binding.Id, Action = "bitwarden_account_binding.enroll",
            Result = "success", OccurredAtUtc = now });
        await database.SaveChangesAsync();
        return View(binding);
    }

    public async Task<IReadOnlyList<BitwardenAccountBindingView>> ListBindingsAsync(Guid actorId)
    {
        var actor = await RequireAdministratorAsync(actorId);
        var rows = await database.BitwardenAccountBindings.AsNoTracking()
            .Where(b => b.OrganizationId == actor.OrganizationId)
            .OrderBy(b => b.AccountEmail).ToListAsync();
        return rows.Select(View).ToArray();
    }

    public async Task SetBindingStateAsync(Guid actorId, Guid bindingId, BitwardenAccountBindingState state)
    {
        var actor = await RequireAdministratorAsync(actorId);
        if (state is not (BitwardenAccountBindingState.Approved or BitwardenAccountBindingState.Revoked))
            throw new ArgumentException("Only approval or revocation is supported.");
        var binding = await database.BitwardenAccountBindings.SingleOrDefaultAsync(b =>
            b.Id == bindingId && b.OrganizationId == actor.OrganizationId)
            ?? throw new KeyNotFoundException();
        var now = clock.GetUtcNow();
        binding.State = (int)state;
        binding.ApprovedByMemberId = state == BitwardenAccountBindingState.Approved ? actor.Id : null;
        binding.ApprovedAtUnixSeconds = state == BitwardenAccountBindingState.Approved ? now.ToUnixTimeSeconds() : null;
        binding.RevokedAtUnixSeconds = state == BitwardenAccountBindingState.Revoked ? now.ToUnixTimeSeconds() : null;
        database.Audit.Add(new AuditRow { Id = Guid.NewGuid(), OrganizationId = actor.OrganizationId,
            ActorId = actor.Id, TargetId = bindingId, Action = "bitwarden_account_binding.state",
            Result = state == BitwardenAccountBindingState.Approved ? "approved" : "revoked", OccurredAtUtc = now });
        await database.SaveChangesAsync();
    }

    public async Task<NativeTransferAuthorizationView> AuthorizeAsync(Guid actorId,
        NativeTransferAuthorizationRequest request)
    {
        var actor = await RequireAdministratorAsync(actorId);
        var item = await database.CredentialTransferItems.SingleOrDefaultAsync(i =>
            i.TransferId == request.TransferId && i.CredentialId == request.CredentialId &&
            i.DestinationMemberId == request.DestinationMemberId &&
            i.OrganizationId == actor.OrganizationId && i.State == (int)CredentialTransferItemState.Pending)
            ?? throw new InvalidOperationException("The transfer item is not pending.");
        var transfer = await database.CredentialTransfers.SingleAsync(t => t.Id == request.TransferId);
        if ((CredentialTransferState)transfer.State is CredentialTransferState.Cancelled or CredentialTransferState.Verified)
            throw new InvalidOperationException("The transfer is closed.");
        var credential = await database.Credentials.SingleAsync(c => c.Id == request.CredentialId && c.OrganizationId == actor.OrganizationId);
        if ((CredentialState)credential.State != CredentialState.Active)
            throw new InvalidOperationException("The credential is not active.");
        if (string.IsNullOrWhiteSpace(credential.WebAuthnCredentialId))
            throw new InvalidOperationException("The provider credential identifier has not been observed.");
        var sourceMemberId = transfer.SourceMemberId ?? credential.CreatorId;
        if (sourceMemberId == request.DestinationMemberId)
            throw new ArgumentException("Source and destination must differ.");
        var sourceBinding = await database.BitwardenAccountBindings.AsNoTracking().SingleOrDefaultAsync(b =>
            b.OrganizationId == actor.OrganizationId && b.MemberId == sourceMemberId &&
            b.State == (int)BitwardenAccountBindingState.Approved &&
            database.Members.Any(m => m.OrganizationId == b.OrganizationId && m.Id == b.MemberId &&
                m.State == (int)MemberState.Active)) ?? throw new InvalidOperationException("Source account is not approved.");
        var destinationBinding = await database.BitwardenAccountBindings.AsNoTracking().SingleOrDefaultAsync(b =>
            b.OrganizationId == actor.OrganizationId && b.MemberId == request.DestinationMemberId &&
            b.State == (int)BitwardenAccountBindingState.Approved &&
            database.Members.Any(m => m.OrganizationId == b.OrganizationId && m.Id == b.MemberId &&
                m.State == (int)MemberState.Active)) ?? throw new InvalidOperationException("Destination account is not approved.");
        var native = await database.ExternalVaultCopyBindings.AsNoTracking()
            .Where(b => b.OrganizationId == actor.OrganizationId && b.CredentialId == credential.Id &&
                b.MemberId == sourceMemberId && b.State == (int)ExternalVaultBindingState.Observed)
            .Select(b => new NativeBinding(b.BitwardenOrganizationId, b.BitwardenCollectionId, b.BitwardenCipherId))
            .SingleOrDefaultAsync();
        native ??= await database.ExternalVaultBindings.AsNoTracking()
            .Where(b => b.OrganizationId == actor.OrganizationId && b.CredentialId == credential.Id &&
                b.State == (int)ExternalVaultBindingState.Observed)
            .Select(b => new NativeBinding(b.BitwardenOrganizationId, b.BitwardenCollectionId, b.BitwardenCipherId))
            .SingleOrDefaultAsync();
        if (native is null) throw new InvalidOperationException("The source native cipher has not been observed.");
        var now = clock.GetUtcNow();
        var existingAuthorization = await database.NativeTransferAuthorizations.AnyAsync(a =>
            a.TransferId == transfer.Id && a.CredentialId == credential.Id &&
            a.DestinationMemberId == item.DestinationMemberId &&
            ((a.State == (int)NativeTransferAuthorizationState.Issued &&
              a.ExpiresAtUnixSeconds > now.ToUnixTimeSeconds()) ||
             a.State == (int)NativeTransferAuthorizationState.Consumed ||
             a.State == (int)NativeTransferAuthorizationState.Completed));
        if (existingAuthorization)
            throw new InvalidOperationException("A native copy authorization already exists for this transfer item.");

        var token = WebToken();
        var expires = now.Add(AuthorizationLifetime);
        var row = new NativeTransferAuthorizationRow
        {
            Id = Guid.NewGuid(), OrganizationId = actor.OrganizationId, TransferId = transfer.Id,
            CredentialId = credential.Id, SourceMemberId = sourceMemberId, DestinationMemberId = item.DestinationMemberId,
            SourceBitwardenUserId = sourceBinding.BitwardenUserId, DestinationBitwardenUserId = destinationBinding.BitwardenUserId,
            SourceCipherId = native.BitwardenCipherId, ProviderCredentialId = credential.WebAuthnCredentialId,
            RelyingPartyId = credential.RelyingPartyId, DestinationOrganizationId = native.BitwardenOrganizationId,
            DestinationCollectionIdsJson = JsonSerializer.Serialize(new[] { native.BitwardenCollectionId }),
            TokenHash = Hash(token), State = (int)NativeTransferAuthorizationState.Issued,
            IssuedAtUnixSeconds = now.ToUnixTimeSeconds(), ExpiresAtUnixSeconds = expires.ToUnixTimeSeconds()
        };
        database.NativeTransferAuthorizations.Add(row);
        database.Audit.Add(new AuditRow { Id = Guid.NewGuid(), OrganizationId = actor.OrganizationId,
            ActorId = actor.Id, TargetId = transfer.Id, Action = "credential.transfer.native_authorized",
            Result = "issued", OccurredAtUtc = now });
        await database.SaveChangesAsync();
        return View(row, token);
    }

    public async Task ConsumeAsync(NativeTransferCopyRequest request)
    {
        ValidateCopyRequest(request);
        var now = clock.GetUtcNow();
        var updated = await database.NativeTransferAuthorizations
            .Where(r => r.TokenHash == Hash(request.Authorization) &&
                r.State == (int)NativeTransferAuthorizationState.Issued &&
                r.ExpiresAtUnixSeconds > now.ToUnixTimeSeconds())
            .Where(r => r.TransferId == request.TransferId && r.CredentialId == request.CredentialId &&
                r.SourceMemberId == request.SourceMemberId && r.DestinationMemberId == request.DestinationMemberId &&
                r.SourceBitwardenUserId == request.SourceBitwardenUserId &&
                r.DestinationBitwardenUserId == request.DestinationBitwardenUserId &&
                r.SourceCipherId == request.SourceCipherId && r.ProviderCredentialId == request.ProviderCredentialId &&
                r.RelyingPartyId == request.RelyingPartyId &&
                r.DestinationOrganizationId == request.DestinationOrganizationId &&
                r.DestinationCollectionIdsJson == JsonSerializer.Serialize(request.DestinationCollectionIds))
            .Where(r => database.CredentialTransfers.Any(t => t.Id == r.TransferId &&
                t.State != (int)CredentialTransferState.Cancelled &&
                t.State != (int)CredentialTransferState.Verified))
            .Where(r => database.CredentialTransferItems.Any(i => i.TransferId == r.TransferId &&
                i.CredentialId == r.CredentialId && i.DestinationMemberId == r.DestinationMemberId &&
                i.State == (int)CredentialTransferItemState.Pending))
            .Where(r => database.Members.Any(m => m.OrganizationId == r.OrganizationId &&
                m.Id == r.SourceMemberId && m.State == (int)MemberState.Active))
            .Where(r => database.Members.Any(m => m.OrganizationId == r.OrganizationId &&
                m.Id == r.DestinationMemberId && m.State == (int)MemberState.Active))
            .Where(r => database.BitwardenAccountBindings.Any(b => b.OrganizationId == r.OrganizationId &&
                b.MemberId == r.SourceMemberId && b.BitwardenUserId == r.SourceBitwardenUserId &&
                b.State == (int)BitwardenAccountBindingState.Approved))
            .Where(r => database.BitwardenAccountBindings.Any(b => b.OrganizationId == r.OrganizationId &&
                b.MemberId == r.DestinationMemberId && b.BitwardenUserId == r.DestinationBitwardenUserId &&
                b.State == (int)BitwardenAccountBindingState.Approved))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(r => r.State, (int)NativeTransferAuthorizationState.Consumed)
                .SetProperty(r => r.ConsumedAtUnixSeconds, now.ToUnixTimeSeconds()));
        if (updated != 1) throw new InvalidOperationException("The native copy authorization is expired, mismatched or already used.");
    }

    public async Task CompleteAsync(string token, string destinationCipherId, string providerCredentialId,
        string relyingPartyId, string outcome)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 128 ||
            string.IsNullOrWhiteSpace(destinationCipherId) || destinationCipherId.Length > MaxOpaqueIdentifier ||
            string.IsNullOrWhiteSpace(providerCredentialId) || providerCredentialId.Length > 512 ||
            string.IsNullOrWhiteSpace(relyingPartyId) || relyingPartyId.Length > 253 ||
            outcome is not ("created" or "already_present")) throw new ArgumentException("Invalid completion.");
        var now = clock.GetUtcNow();
        // ConsumeAsync uses ExecuteUpdateAsync, which intentionally bypasses EF's change tracker.
        // Read completion state without tracking so a scoped DbContext cannot observe the stale
        // Issued instance created during authorization.
        var row = await database.NativeTransferAuthorizations.AsNoTracking()
            .SingleOrDefaultAsync(r => r.TokenHash == Hash(token));
        if (row is null) throw new InvalidOperationException("The native copy authorization is not consumable.");
        if (!string.Equals(row.ProviderCredentialId, providerCredentialId, StringComparison.Ordinal) ||
            !string.Equals(row.RelyingPartyId, relyingPartyId, StringComparison.Ordinal))
            throw new UnauthorizedAccessException();
        // The browser may have completed the native write but lose the response while reporting
        // it. Accept an exact replay of the same evidence so the transfer can be reconciled
        // without issuing another copy. Any different evidence remains a hard failure.
        if ((NativeTransferAuthorizationState)row.State == NativeTransferAuthorizationState.Completed)
        {
            if (string.Equals(row.DestinationCipherId, destinationCipherId, StringComparison.Ordinal) &&
                string.Equals(row.CopyOutcome, outcome, StringComparison.Ordinal))
            {
                await EnsureDestinationAssignmentAsync(row);
                return;
            }
            throw new InvalidOperationException("The native copy authorization is already closed.");
        }
        if ((NativeTransferAuthorizationState)row.State != NativeTransferAuthorizationState.Consumed ||
            row.ExpiresAtUnixSeconds <= now.ToUnixTimeSeconds()) throw new InvalidOperationException("The native copy authorization is not consumable.");
        var updated = await database.NativeTransferAuthorizations
            .Where(r => r.Id == row.Id && r.State == (int)NativeTransferAuthorizationState.Consumed)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(r => r.State, (int)NativeTransferAuthorizationState.Completed)
                .SetProperty(r => r.CompletedAtUnixSeconds, now.ToUnixTimeSeconds())
                .SetProperty(r => r.DestinationCipherId, destinationCipherId)
                .SetProperty(r => r.CopyOutcome, outcome));
        if (updated != 1) throw new InvalidOperationException("The native copy authorization is already closed.");
        // The native client has confirmed that the destination cipher exists. Grant the managed
        // assignment now so the destination can reach the normal provider-authentication path;
        // ExternalVaultCopyBinding observation still remains the only event that verifies the
        // provider-facing credential for transfer reporting.
        await EnsureDestinationAssignmentAsync(row);
        database.Audit.Add(new AuditRow { Id = Guid.NewGuid(), OrganizationId = row.OrganizationId,
            ActorId = row.DestinationMemberId, TargetId = row.TransferId, Action = "credential.transfer.native_copy",
            Result = "completed", OccurredAtUtc = now });
        await database.SaveChangesAsync();
    }

    public async Task FailAsync(string token, string errorCode)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 128 || string.IsNullOrWhiteSpace(errorCode) ||
            errorCode.Length > 80 || errorCode.Any(char.IsControl)) throw new ArgumentException("Invalid failure.");
        var row = await database.NativeTransferAuthorizations.AsNoTracking()
            .SingleOrDefaultAsync(r => r.TokenHash == Hash(token));
        if (row is null || (NativeTransferAuthorizationState)row.State != NativeTransferAuthorizationState.Consumed)
            throw new InvalidOperationException("The native copy authorization is not active.");
        var updated = await database.NativeTransferAuthorizations
            .Where(r => r.Id == row.Id && r.State == (int)NativeTransferAuthorizationState.Consumed)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(r => r.State, (int)NativeTransferAuthorizationState.Failed)
                .SetProperty(r => r.LastErrorCode, errorCode));
        if (updated != 1) throw new InvalidOperationException("The native copy authorization is already closed.");
        var item = await database.CredentialTransferItems.SingleOrDefaultAsync(i =>
            i.TransferId == row.TransferId && i.CredentialId == row.CredentialId &&
            i.DestinationMemberId == row.DestinationMemberId);
        if (item is not null && (CredentialTransferItemState)item.State == CredentialTransferItemState.Pending)
        {
            item.State = (int)CredentialTransferItemState.Failed;
            item.LastErrorCode = errorCode;
        }
        var transfer = await database.CredentialTransfers.SingleOrDefaultAsync(t => t.Id == row.TransferId);
        if (transfer is not null && (CredentialTransferState)transfer.State is not
            (CredentialTransferState.Cancelled or CredentialTransferState.Verified))
        {
            transfer.VerifiedCount = await database.CredentialTransferItems.CountAsync(i =>
                i.TransferId == transfer.Id && i.State == (int)CredentialTransferItemState.Verified);
            var pending = await database.CredentialTransferItems.CountAsync(i =>
                i.TransferId == transfer.Id && i.State == (int)CredentialTransferItemState.Pending);
            if (item is not null && (CredentialTransferItemState)item.State == CredentialTransferItemState.Failed)
                pending = Math.Max(0, pending - 1);
            transfer.State = pending == 0
                ? (transfer.VerifiedCount >= transfer.RequestedCount
                    ? (int)CredentialTransferState.Verified
                    : (int)CredentialTransferState.Failed)
                : (transfer.VerifiedCount > 0
                    ? (int)CredentialTransferState.PartiallyVerified
                    : (int)CredentialTransferState.AwaitingImport);
            transfer.LastErrorCode = errorCode;
        }
        database.Audit.Add(new AuditRow { Id = Guid.NewGuid(), OrganizationId = row.OrganizationId,
            ActorId = row.DestinationMemberId, TargetId = row.TransferId, Action = "credential.transfer.native_copy",
            Result = "failed", OccurredAtUtc = clock.GetUtcNow() });
        await database.SaveChangesAsync();
    }

    private async Task EnsureDestinationAssignmentAsync(NativeTransferAuthorizationRow row)
    {
        if (await database.Assignments.AnyAsync(a => a.OrganizationId == row.OrganizationId &&
            a.CredentialId == row.CredentialId && a.MemberId == row.DestinationMemberId)) return;
        database.Assignments.Add(new AssignmentRow
        {
            OrganizationId = row.OrganizationId,
            CredentialId = row.CredentialId,
            MemberId = row.DestinationMemberId
        });
        await database.SaveChangesAsync();
    }

    private async Task<MemberRow> RequireApprovedDeviceSessionAsync(Guid actorId, string token)
    {
        var actor = await sessions.ResolveAsync(token);
        if (actor?.Id != actorId) throw new UnauthorizedAccessException();
        var sessionId = await sessions.RequireCurrentSessionIdAsync(actorId, token);
        var session = await database.Sessions.AsNoTracking().SingleAsync(s => s.Id == sessionId);
        if (!session.MfaVerified || session.DeviceId is null || !await database.Devices.AnyAsync(d =>
            d.Id == session.DeviceId && d.OrganizationId == actor.OrganizationId && d.MemberId == actorId && d.State == 1))
            throw new ManagedAccessException("device_not_approved");
        return await database.Members.SingleAsync(m => m.Id == actorId);
    }

    private async Task<MemberRow> RequireAdministratorAsync(Guid actorId) =>
        await database.Members.SingleOrDefaultAsync(m => m.Id == actorId && m.Role == (int)MemberRole.Administrator &&
            m.State == (int)MemberState.Active && !m.MustChangePassword) ?? throw new UnauthorizedAccessException();

    private static BitwardenAccountBindingView View(BitwardenAccountBindingRow row) => new(row.Id, row.MemberId,
        row.BitwardenUserId, row.AccountEmail, (BitwardenAccountBindingState)row.State,
        DateTimeOffset.FromUnixTimeSeconds(row.LastSeenAtUnixSeconds), row.ApprovedAtUnixSeconds is { } approved
            ? DateTimeOffset.FromUnixTimeSeconds(approved) : null);

    private static NativeTransferAuthorizationView View(NativeTransferAuthorizationRow row, string token) =>
        new(token, row.TransferId, row.CredentialId, row.SourceMemberId, row.DestinationMemberId,
            row.SourceBitwardenUserId, row.DestinationBitwardenUserId, row.SourceCipherId,
            row.ProviderCredentialId, row.RelyingPartyId, row.DestinationOrganizationId,
            JsonSerializer.Deserialize<string[]>(row.DestinationCollectionIdsJson) ?? [],
            DateTimeOffset.FromUnixTimeSeconds(row.ExpiresAtUnixSeconds));

    private static void ValidateCopyRequest(NativeTransferCopyRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Authorization) || request.Authorization.Length > 128 ||
            request.DestinationCollectionIds is null or { Length: > 64 } ||
            request.DestinationCollectionIds.Any(string.IsNullOrWhiteSpace)) throw new ArgumentException("Invalid native copy request.");
        ValidateUserId(request.SourceBitwardenUserId); ValidateUserId(request.DestinationBitwardenUserId);
        ValidateOpaque(request.SourceCipherId, MaxOpaqueIdentifier); ValidateOpaque(request.RelyingPartyId, 253);
        if (request.ProviderCredentialId is not null) ValidateOpaque(request.ProviderCredentialId, 512);
        if (request.DestinationOrganizationId is not null) ValidateOpaque(request.DestinationOrganizationId, MaxOpaqueIdentifier);
        foreach (var id in request.DestinationCollectionIds) ValidateOpaque(id, MaxOpaqueIdentifier);
    }

    private static void ValidateUserId(string value)
    {
        if (!Guid.TryParse(value, out _) || value.Length > MaxOpaqueIdentifier) throw new ArgumentException("Invalid Bitwarden user ID.");
    }
    private static void ValidateEmail(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 320 || value.Any(char.IsControl) || !value.Contains('@'))
            throw new ArgumentException("Invalid account email.");
    }
    private static void ValidateOpaque(string value, int max)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > max || value.Any(char.IsControl) || value.Any(char.IsWhiteSpace))
            throw new ArgumentException("Invalid opaque identifier.");
    }
    private static string WebToken() => Microsoft.AspNetCore.WebUtilities.WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private sealed record NativeBinding(string BitwardenOrganizationId, string BitwardenCollectionId,
        string BitwardenCipherId);
}
