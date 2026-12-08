using System.Buffers.Binary;
using System.Formats.Cbor;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Fido2NetLib;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Spre.Domain;
using Spre.Persistence;

namespace Spre.Application;

public sealed record ManagedRegistrationRequest(string RelyingPartyId, string ClientDataJson, string UserHandle,
    string UserName, int[] Algorithms, string[]? ExcludeCredentialIds = null,
    bool RequireResidentKey = false, bool RequireUserVerification = true);
public sealed record ManagedAssertionRequest(Guid CredentialId, string RelyingPartyId, string ClientDataJson,
    string[]? AllowCredentialIds = null, bool RequireUserVerification = true);
public sealed record ManagedCandidate(Guid Id, string RelyingPartyId, string UserName, string WebAuthnCredentialId);
public sealed record ManagedCandidatePage(IReadOnlyList<ManagedCandidate> Candidates, int Offset, int Limit, bool HasMore,
    string? DiagnosticCode = null);
public sealed record ManagedOperationView(Guid Id, bool Registration, string RelyingPartyId, string Origin,
    string AccountLabel, DateTimeOffset ExpiresAtUtc, DeviceOptions Approval);
public sealed record ManagedCredentialResult(Guid Id, string CredentialId, string AuthenticatorData,
    string? AttestationObject = null, string? PublicKey = null, string? Signature = null, string? UserHandle = null);
public sealed record ExternalCredentialAuthorization(bool HasManagedMetadata);
public sealed record ExternalVaultBindingView(Guid CredentialId, string State, bool ProviderUseReady,
    string ProviderOrigin, string OrganizationId, string CollectionId, DateTimeOffset LastObservedAtUtc);
public sealed record ExternalCredentialObservation(string RelyingPartyId, string Origin, string AccountLabel,
    string ProviderCredentialId, string CipherId, string OrganizationId, string[] CollectionIds);

/// <summary>Safe, non-sensitive authorization classification for managed requests.</summary>
public sealed class ManagedAccessException(string code) : UnauthorizedAccessException
{
    public string Code { get; } = code;
}

/// <summary>
/// Development central authenticator component. No raw-hash signing primitive is exposed.
/// Each operation is bound to a server challenge verified against an approved company authenticator.
/// Live provider compatibility and independent protocol review remain required.
/// </summary>
public sealed class ManagedCredentialService(EnterpriseDbContext database, SessionService sessions,
    DeviceService devices, OrganizationManagementService management, CredentialTransferService transfers,
    IDataProtectionProvider protection, TimeProvider clock)
{
    /// <summary>
    /// Records company ownership metadata after the native Bitwarden authenticator has
    /// completed provider registration. No provider credential, private key, or WebAuthn
    /// response is accepted or stored here.
    /// </summary>
    public async Task<Guid> RegisterExternalCredentialAsync(Guid actorId, string token, string rpId,
        string origin, string accountLabel, string? providerCredentialId = null)
    {
        var (member, _, _) = await RequireDeviceSessionAsync(actorId, token);
        await RequirePermissionAsync(member, registration: true);
        await RequireRuleAsync(member.OrganizationId, rpId, origin);
        ValidateAccountLabel(accountLabel);
        ValidateOpaqueIdentifier(providerCredentialId, 512, allowEmpty: true);

        // Replays after a successful provider registration must not create an unbounded
        // stream of duplicate company records. Multiple distinct provider passkeys for
        // the same account remain representable by separate native vault entries; SPR
        // intentionally stores only an ownership/assignment record.
        var existing = string.IsNullOrWhiteSpace(providerCredentialId)
            ? null
            : await database.Credentials.SingleOrDefaultAsync(c => c.OrganizationId == member.OrganizationId &&
                c.WebAuthnCredentialId == providerCredentialId);
        existing ??= await database.Credentials
            .Where(c => c.OrganizationId == member.OrganizationId && c.CreatorId == member.Id &&
                c.RelyingPartyId == rpId && c.AccountLabel == accountLabel && c.State == (int)CredentialState.Active)
            .OrderByDescending(c => c.Id)
            .FirstOrDefaultAsync();
        if (existing is not null)
        {
            var changed = false;
            if (!string.IsNullOrWhiteSpace(providerCredentialId) && existing.WebAuthnCredentialId is null)
            {
                existing.WebAuthnCredentialId = providerCredentialId;
                changed = true;
            }
            if (!await database.Assignments.AnyAsync(a => a.OrganizationId == member.OrganizationId &&
                a.CredentialId == existing.Id && a.MemberId == member.Id))
            {
                database.Assignments.Add(new AssignmentRow { OrganizationId = member.OrganizationId,
                    CredentialId = existing.Id, MemberId = member.Id });
                changed = true;
            }
            if (changed) await database.SaveChangesAsync();
            return existing.Id;
        }

        var id = Guid.NewGuid();
        database.Credentials.Add(new CredentialRow { Id = id, OrganizationId = member.OrganizationId,
            CreatorId = member.Id, RelyingPartyId = rpId, AccountLabel = accountLabel,
            State = (int)CredentialState.Active, WebAuthnCredentialId = providerCredentialId });
        database.Assignments.Add(new AssignmentRow { OrganizationId = member.OrganizationId,
            CredentialId = id, MemberId = member.Id });
        database.Audit.Add(new AuditRow { Id = Guid.NewGuid(), OrganizationId = member.OrganizationId,
            ActorId = member.Id, TargetId = id, Action = "credential.external_register", Result = "success",
            OccurredAtUtc = clock.GetUtcNow() });
        await database.SaveChangesAsync();
        return id;
    }

    /// <summary>
    /// Records an observation made by the native Bitwarden client after it has
    /// successfully used a credential. The client supplies only opaque cipher,
    /// organization and collection identifiers; no cipher payload or key crosses
    /// this boundary. This is an observation of local encrypted-vault state, not
    /// proof that a provider passkey was revoked or that an offline cache is gone.
    /// </summary>
    public async Task<ExternalVaultBindingView> ObserveExternalBindingAsync(Guid actorId, string token,
        ExternalCredentialObservation observation)
    {
        var (member, _, _) = await RequireDeviceSessionAsync(actorId, token);
        await RequirePermissionAsync(member, registration: false);
        await RequireRuleAsync(member.OrganizationId, observation.RelyingPartyId, observation.Origin);
        ValidateAccountLabel(observation.AccountLabel);
        ValidateOpaqueIdentifier(observation.ProviderCredentialId, 512);
        ValidateOpaqueIdentifier(observation.CipherId, 128);
        ValidateOpaqueIdentifier(observation.OrganizationId, 128);
        if (observation.CollectionIds is null || observation.CollectionIds.Length is < 1 or > 64)
            throw new ArgumentException("A native organization cipher must have at least one collection.");
        foreach (var id in observation.CollectionIds) ValidateOpaqueIdentifier(id, 128);

        var credential = await database.Credentials.SingleOrDefaultAsync(c =>
            c.OrganizationId == member.OrganizationId &&
            c.WebAuthnCredentialId == observation.ProviderCredentialId);
        if (credential is null)
        {
            var fallback = await database.Credentials.Where(c =>
                c.OrganizationId == member.OrganizationId && c.CreatorId == member.Id &&
                c.RelyingPartyId == observation.RelyingPartyId && c.AccountLabel == observation.AccountLabel &&
                c.State != (int)CredentialState.Deleted).Take(2).ToArrayAsync();
            if (fallback.Length > 1) throw new InvalidOperationException("Credential observation is ambiguous.");
            credential = fallback.SingleOrDefault();
        }
        if (credential is null) throw new KeyNotFoundException();

        credential.WebAuthnCredentialId ??= observation.ProviderCredentialId;
        var now = clock.GetUtcNow();
        var binding = await database.ExternalVaultBindings.SingleOrDefaultAsync(b =>
            b.OrganizationId == member.OrganizationId && b.CredentialId == credential.Id);
        if (binding is null)
        {
            binding = new ExternalVaultBindingRow
            {
                CredentialId = credential.Id,
                OrganizationId = member.OrganizationId,
                ProviderOrigin = observation.Origin,
                BitwardenOrganizationId = observation.OrganizationId,
                BitwardenCollectionId = observation.CollectionIds[0],
                BitwardenCipherId = observation.CipherId,
                State = (int)ExternalVaultBindingState.Observed,
                LastObservedAtUnixSeconds = now.ToUnixTimeSeconds()
            };
            database.ExternalVaultBindings.Add(binding);
        }
        else
        {
            binding.ProviderOrigin = observation.Origin;
            binding.BitwardenOrganizationId = observation.OrganizationId;
            binding.BitwardenCollectionId = observation.CollectionIds[0];
            binding.BitwardenCipherId = observation.CipherId;
            binding.State = (int)ExternalVaultBindingState.Observed;
            binding.LastObservedAtUnixSeconds = now.ToUnixTimeSeconds();
            binding.LastErrorCode = null;
        }
        var copyBinding = await database.ExternalVaultCopyBindings.SingleOrDefaultAsync(b =>
            b.OrganizationId == member.OrganizationId && b.CredentialId == credential.Id && b.MemberId == member.Id);
        if (copyBinding is null)
        {
            database.ExternalVaultCopyBindings.Add(new ExternalVaultCopyBindingRow
            {
                OrganizationId = member.OrganizationId, CredentialId = credential.Id, MemberId = member.Id,
                ProviderOrigin = observation.Origin, BitwardenOrganizationId = observation.OrganizationId,
                BitwardenCollectionId = observation.CollectionIds[0], BitwardenCipherId = observation.CipherId,
                State = (int)ExternalVaultBindingState.Observed, LastObservedAtUnixSeconds = now.ToUnixTimeSeconds()
            });
        }
        else
        {
            copyBinding.ProviderOrigin = observation.Origin;
            copyBinding.BitwardenOrganizationId = observation.OrganizationId;
            copyBinding.BitwardenCollectionId = observation.CollectionIds[0];
            copyBinding.BitwardenCipherId = observation.CipherId;
            copyBinding.State = (int)ExternalVaultBindingState.Observed;
            copyBinding.LastObservedAtUnixSeconds = now.ToUnixTimeSeconds();
            copyBinding.LastErrorCode = null;
        }
        // A native observation is the only event that can complete a transfer.
        // The browser never posts a claim such as "imported=true" and no vault
        // export/private-key material is accepted here.
        var pendingItems = await database.CredentialTransferItems.Where(i =>
            i.OrganizationId == member.OrganizationId && i.CredentialId == credential.Id &&
            i.DestinationMemberId == member.Id && i.State == (int)CredentialTransferItemState.Pending)
            .ToListAsync();
        var assignmentAlreadyExists = credential.IsPublic || await database.Assignments.AnyAsync(a =>
            a.OrganizationId == member.OrganizationId && a.CredentialId == credential.Id && a.MemberId == member.Id);
        foreach (var item in pendingItems)
        {
            item.State = (int)CredentialTransferItemState.Verified;
            item.VerifiedAtUnixSeconds = now.ToUnixTimeSeconds();
            item.LastErrorCode = null;
            if (!assignmentAlreadyExists)
            {
                database.Assignments.Add(new AssignmentRow { OrganizationId = member.OrganizationId,
                    CredentialId = credential.Id, MemberId = member.Id });
                assignmentAlreadyExists = true;
            }
        }
        foreach (var transferId in pendingItems.Select(i => i.TransferId).Distinct())
        {
            var transfer = await database.CredentialTransfers.SingleAsync(t => t.Id == transferId);
            transfer.VerifiedCount = await database.CredentialTransferItems.CountAsync(i => i.TransferId == transferId &&
                i.State == (int)CredentialTransferItemState.Verified) +
                pendingItems.Count(i => i.TransferId == transferId);
            if (transfer.VerifiedCount >= transfer.RequestedCount)
            {
                transfer.State = (int)CredentialTransferState.Verified;
                transfer.CompletedAtUnixSeconds = now.ToUnixTimeSeconds();
            }
            else transfer.State = (int)CredentialTransferState.PartiallyVerified;
            database.Audit.Add(new AuditRow { Id = Guid.NewGuid(), OrganizationId = member.OrganizationId,
                ActorId = member.Id, TargetId = transferId, Action = "credential.transfer.item_verified",
                Result = "success", OccurredAtUtc = now });
        }
        database.Audit.Add(new AuditRow { Id = Guid.NewGuid(), OrganizationId = member.OrganizationId,
            ActorId = member.Id, TargetId = credential.Id, Action = "credential.external_binding_observed",
            Result = "success", OccurredAtUtc = now });
        await database.SaveChangesAsync();
        // Once the native client has observed the employee's company credential,
        // raise the CEO Master Vault request in native-copy mode. This never reads
        // vault material and does not attempt the copy on the employee's behalf.
        await transfers.EnsureCeoMasterCopyPendingAsync(member.Id, credential.Id);
        return View(binding);
    }

    public async Task<ExternalVaultBindingView?> GetExternalBindingAsync(Guid actorId, Guid credentialId)
    {
        var actor = await RequireActiveAsync(actorId);
        var credential = await database.Credentials.AsNoTracking().SingleOrDefaultAsync(c =>
            c.Id == credentialId && c.OrganizationId == actor.OrganizationId);
        if (credential is null) return null;
        if (actor.Role != (int)MemberRole.Administrator &&
            !await database.Assignments.AsNoTracking().AnyAsync(a => a.OrganizationId == actor.OrganizationId &&
                a.CredentialId == credentialId && a.MemberId == actor.Id) && !credential.IsPublic)
            return null;
        var binding = await database.ExternalVaultBindings.AsNoTracking().SingleOrDefaultAsync(b =>
            b.OrganizationId == actor.OrganizationId && b.CredentialId == credentialId);
        return binding is null ? null : View(binding);
    }

    /// <summary>
    /// Re-checks company session, permissions and exact website policy before a native
    /// Bitwarden assertion. If metadata exists for an RP, an account hint must be assigned
    /// and active, or be in the administrator-controlled company public vault; if no
    /// metadata exists yet, legacy personal-vault use remains compatible.
    /// </summary>
    public async Task<ExternalCredentialAuthorization> AuthorizeExternalUseAsync(Guid actorId, string token,
        string rpId, string origin, string? accountHint)
    {
        var (member, _, _) = await RequireDeviceSessionAsync(actorId, token);
        await RequirePermissionAsync(member, registration: false);
        await RequireRuleAsync(member.OrganizationId, rpId, origin);
        if (accountHint?.Length > 320 || accountHint?.Any(char.IsControl) == true)
            throw new ArgumentException("Invalid selection hint.");

        var allMetadata = database.Credentials.Where(c => c.OrganizationId == member.OrganizationId &&
            c.RelyingPartyId == rpId && c.State != (int)CredentialState.Deleted &&
            !database.ProtectedPasskeys.Any(k => k.OrganizationId == member.OrganizationId && k.Id == c.Id));
        if (!await allMetadata.AnyAsync()) return new ExternalCredentialAuthorization(false);

        var metadata = allMetadata.Where(c => c.State == (int)CredentialState.Active &&
            (member.Role == (int)MemberRole.Administrator ||
             (c.IsPublic && database.ExternalVaultBindings.Any(b => b.OrganizationId == member.OrganizationId &&
                 b.CredentialId == c.Id && b.State == (int)ExternalVaultBindingState.Observed)) || database.Assignments.Any(a =>
                a.OrganizationId == member.OrganizationId && a.CredentialId == c.Id && a.MemberId == member.Id)));
        if (!await metadata.AnyAsync())
            throw new ManagedAccessException("no_eligible_company_credential");
        if (!string.IsNullOrEmpty(accountHint) && !await metadata.AnyAsync(c => c.AccountLabel == accountHint))
            throw new ManagedAccessException("account_hint_no_match");
        return new ExternalCredentialAuthorization(true);
    }

    public async Task<IReadOnlyList<ManagedCandidate>> CandidatesAsync(Guid actorId, string token, string rpId,
        string origin, string[]? allowCredentialIds, string? accountHint = null)
    {
        var (member, _, _) = await RequireDeviceSessionAsync(actorId, token);
        await RequirePermissionAsync(member, registration: false);
        await RequireRuleAsync(member.OrganizationId, rpId, origin);
        var allowed = NormalizeIds(allowCredentialIds);
        if (accountHint?.Length > 320 || accountHint?.Any(char.IsControl) == true) throw new ArgumentException("Invalid selection hint.");
        var query = CandidateQuery(member, rpId, allowed, accountHint);
        // Keep the legacy response bounded for older clients. New clients should use the
        // paged endpoint below instead of receiving an ambiguous truncated inventory.
        var results = await query.OrderBy(c => c.Id).Take(101).ToArrayAsync();
        if (results.Length > 100) throw new InvalidOperationException("Narrow the account selection before trying again.");
        return results.Select(c => new ManagedCandidate(c.Id, rpId, c.UserName, c.WebAuthnCredentialId)).ToArray();
    }

    public async Task<ManagedCandidatePage> CandidatesPageAsync(Guid actorId, string token, string rpId,
        string origin, string[]? allowCredentialIds, string? accountHint = null, int offset = 0, int limit = 100)
    {
        if (offset is < 0 or > 10000 || limit is < 1 or > 100) throw new ArgumentException("Invalid candidate page.");
        var (member, _, _) = await RequireDeviceSessionAsync(actorId, token);
        await RequirePermissionAsync(member, registration: false);
        await RequireRuleAsync(member.OrganizationId, rpId, origin);
        var allowed = NormalizeIds(allowCredentialIds);
        if (accountHint?.Length > 320 || accountHint?.Any(char.IsControl) == true) throw new ArgumentException("Invalid selection hint.");
        var query = CandidateQuery(member, rpId, allowed, accountHint);
        var rows = await query.OrderBy(c => c.Id).Skip(offset).Take(limit + 1).ToArrayAsync();
        var hasMore = rows.Length > limit;
        var page = rows.Take(limit)
            .Select(c => new ManagedCandidate(c.Id, rpId, c.UserName, c.WebAuthnCredentialId))
            .ToArray();
        var diagnosticCode = offset == 0 && page.Length == 0
            ? await CandidateDiagnosticCodeAsync(member, rpId, allowed, accountHint)
            : null;
        return new ManagedCandidatePage(page, offset, limit, hasMore, diagnosticCode);
    }

    public async Task<ManagedOperationView> BeginRegistrationAsync(Guid actorId, string token, ManagedRegistrationRequest request)
    {
        var (member, session, device) = await RequireDeviceSessionAsync(actorId, token);
        await RequirePermissionAsync(member, registration: true);
        var client = ParseClientData(request.ClientDataJson, "webauthn.create");
        await RequireRuleAsync(member.OrganizationId, request.RelyingPartyId, client.Origin);
        var handle = Decode(request.UserHandle, 64);
        if (handle.Length == 0 || string.IsNullOrWhiteSpace(request.UserName) || request.UserName.Length > 320 ||
            request.UserName.Any(char.IsControl) || request.Algorithms is null || !request.Algorithms.Contains(-7))
            throw new ArgumentException("Unsupported registration.");
        var excluded = NormalizeIds(request.ExcludeCredentialIds);
        if (await (from key in database.ProtectedPasskeys join credential in database.Credentials on key.Id equals credential.Id
            where key.OrganizationId == member.OrganizationId && credential.RelyingPartyId == request.RelyingPartyId &&
                excluded.Contains(key.WebAuthnCredentialId) select key.Id).AnyAsync())
            throw new InvalidOperationException("Excluded credential already exists.");
        return await StoreOperationAsync(member, session, device, true, request.RelyingPartyId, client.Origin,
            request.UserName, JsonSerializer.Serialize(request), null);
    }

    public async Task<ManagedOperationView> BeginAssertionAsync(Guid actorId, string token, ManagedAssertionRequest request)
    {
        var (member, session, device) = await RequireDeviceSessionAsync(actorId, token);
        await RequirePermissionAsync(member, registration: false);
        var client = ParseClientData(request.ClientDataJson, "webauthn.get");
        await RequireRuleAsync(member.OrganizationId, request.RelyingPartyId, client.Origin);
        var credential = await RequireCredentialAsync(actorId, member.OrganizationId, request.CredentialId, request.RelyingPartyId,
            NormalizeIds(request.AllowCredentialIds));
        return await StoreOperationAsync(member, session, device, false, request.RelyingPartyId, client.Origin,
            credential.UserName, JsonSerializer.Serialize(request), credential.Id);
    }

    public async Task<ManagedOperationView> GetOperationAsync(Guid actorId, string token, Guid operationId)
    {
        var (member, session, device) = await RequireDeviceSessionAsync(actorId, token);
        var operation = await RequireOperationAsync(member, session, device, operationId);
        return View(operation);
    }

    public async Task CancelAsync(Guid actorId, string token, Guid operationId)
    {
        var (member, session, device) = await RequireDeviceSessionAsync(actorId, token);
        var operation = await RequireOperationAsync(member, session, device, operationId);
        await database.ManagedOperations.Where(o => o.Id == operation.Id && !o.Used)
            .ExecuteUpdateAsync(setters => setters.SetProperty(o => o.Used, true).SetProperty(o => o.ProtectedPayload, ""));
    }

    public async Task<ManagedCredentialResult> CompleteAsync(Guid actorId, string token, Guid operationId, AuthenticatorAssertionRawResponse proof)
    {
        await using var transaction = await database.Database.BeginTransactionAsync();
        var (member, session, device) = await RequireDeviceSessionAsync(actorId, token);
        var operation = await RequireOperationAsync(member, session, device, operationId);
        await RequirePermissionAsync(member, operation.Registration);
        await RequireRuleAsync(member.OrganizationId, operation.RelyingPartyId, operation.Origin);
        var claimed = await database.ManagedOperations.Where(o => o.Id == operationId && !o.Used)
            .ExecuteUpdateAsync(setters => setters.SetProperty(o => o.Used, true));
        if (claimed != 1) throw new UnauthorizedAccessException();
        var envelope = JsonSerializer.Deserialize<ProtectedOperationEnvelope>(OperationProtector(operation.Id).Unprotect(operation.ProtectedPayload))
            ?? throw new UnauthorizedAccessException();
        if (envelope.MemberId != member.Id || envelope.SessionId != session || envelope.DeviceId != device.Id ||
            envelope.Registration != operation.Registration || envelope.DeviceOptionsJson != operation.DeviceOptionsJson)
            throw new UnauthorizedAccessException();
        await devices.VerifyOperationProofAsync(device, operation.DeviceOptionsJson, proof, member.Id);
        var payload = envelope.Payload;
        ManagedCredentialResult result;
        if (operation.Registration)
        {
            var request = JsonSerializer.Deserialize<ManagedRegistrationRequest>(payload) ?? throw new InvalidOperationException();
            var client = ParseClientData(request.ClientDataJson, "webauthn.create");
            if (request.RelyingPartyId != operation.RelyingPartyId || client.Origin != operation.Origin || request.UserName != operation.AccountLabel)
                throw new UnauthorizedAccessException();
            // Exclusions and permission are checked again at the transaction boundary.
            var excluded = NormalizeIds(request.ExcludeCredentialIds);
            if (await (from key in database.ProtectedPasskeys join credential in database.Credentials on key.Id equals credential.Id
                where key.OrganizationId == member.OrganizationId && credential.RelyingPartyId == operation.RelyingPartyId &&
                    excluded.Contains(key.WebAuthnCredentialId) select key.Id).AnyAsync()) throw new InvalidOperationException("Excluded credential exists.");
            result = CreateCredential(member, request);
        }
        else
        {
            var request = JsonSerializer.Deserialize<ManagedAssertionRequest>(payload) ?? throw new InvalidOperationException();
            if (request.CredentialId != operation.CredentialId || request.RelyingPartyId != operation.RelyingPartyId)
                throw new UnauthorizedAccessException();
            var key = await RequireCredentialAsync(actorId, member.OrganizationId, request.CredentialId, operation.RelyingPartyId,
                NormalizeIds(request.AllowCredentialIds));
            var client = ParseClientData(request.ClientDataJson, "webauthn.get");
            if (client.Origin != operation.Origin || key.UserName != operation.AccountLabel) throw new UnauthorizedAccessException();
            result = SignAssertion(key, operation.RelyingPartyId, client.Bytes, request.RequireUserVerification);
        }
        operation.ProtectedPayload = "";
        database.Audit.Add(new AuditRow { Id = Guid.NewGuid(), OrganizationId = member.OrganizationId, ActorId = member.Id,
            TargetId = result.Id, Action = operation.Registration ? "credential.authenticator_create" : "credential.assertion_create",
            Result = "success", OccurredAtUtc = clock.GetUtcNow() });
        await database.SaveChangesAsync();
        await transaction.CommitAsync();
        return result;
    }

    private ManagedCredentialResult CreateCredential(MemberRow member, ManagedRegistrationRequest request)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var id = Guid.NewGuid();
        var webId = RandomNumberGenerator.GetBytes(32);
        // Store the compact SEC1 ECPrivateKey form. On Windows, the CNG provider
        // reliably round-trips this form while PKCS#8 import can fail with a
        // misleading "file not found" error on otherwise valid P-256 keys.
        var privateBytes = key.ExportECPrivateKey();
        string encrypted;
        try { encrypted = Convert.ToBase64String(KeyProtector(member.OrganizationId, id).Protect(privateBytes)); }
        finally { CryptographicOperations.ZeroMemory(privateBytes); }
        var publicKey = key.ExportSubjectPublicKeyInfo();
        var handle = Decode(request.UserHandle, 64);
        database.Credentials.Add(new CredentialRow { Id = id, OrganizationId = member.OrganizationId, CreatorId = member.Id,
            RelyingPartyId = request.RelyingPartyId, AccountLabel = request.UserName, State = (int)CredentialState.Pending });
        database.ProtectedPasskeys.Add(new ProtectedPasskeyRow { Id = id, OrganizationId = member.OrganizationId,
            WebAuthnCredentialId = Encode(webId), ProtectedPrivateKey = encrypted, PublicKey = publicKey,
            UserHandle = handle, UserName = request.UserName });
        database.Assignments.Add(new AssignmentRow { OrganizationId = member.OrganizationId, CredentialId = id, MemberId = member.Id });
        var parameters = key.ExportParameters(false);
        var cose = new CborWriter();
        cose.WriteStartMap(5);
        cose.WriteInt32(1); cose.WriteInt32(2); cose.WriteInt32(3); cose.WriteInt32(-7);
        cose.WriteInt32(-1); cose.WriteInt32(1);
        cose.WriteInt32(-2); cose.WriteByteString(parameters.Q.X!);
        cose.WriteInt32(-3); cose.WriteByteString(parameters.Q.Y!); cose.WriteEndMap();
        var length = new byte[2]; BinaryPrimitives.WriteUInt16BigEndian(length, (ushort)webId.Length);
        // This managed software credential does not claim backup eligibility. It is held by the
        // company service and is not a platform-synced authenticator.
        // Preserve the relying party's effective UV requirement instead of silently claiming
        // user verification for requests that explicitly discourage it. The company approval
        // ceremony still requires UV independently at the management origin.
        var flags = (byte)(0x41 | (request.RequireUserVerification ? 0x04 : 0)); // UP + AT (+ UV)
        var data = AuthenticatorData(request.RelyingPartyId, flags).Concat(new byte[16]).Concat(length).Concat(webId).Concat(cose.Encode()).ToArray();
        var attestation = new CborWriter();
        attestation.WriteStartMap(3); attestation.WriteTextString("fmt"); attestation.WriteTextString("none");
        attestation.WriteTextString("attStmt"); attestation.WriteStartMap(0); attestation.WriteEndMap();
        attestation.WriteTextString("authData"); attestation.WriteByteString(data); attestation.WriteEndMap();
        return new ManagedCredentialResult(id, Encode(webId), Encode(data), Encode(attestation.Encode()), Encode(publicKey));
    }

    private ManagedCredentialResult SignAssertion(ProtectedPasskeyRow row, string rpId, byte[] clientData,
        bool requireUserVerification)
    {
        var bytes = KeyProtector(row.OrganizationId, row.Id).Unprotect(Convert.FromBase64String(row.ProtectedPrivateKey));
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        try { ImportStoredPrivateKey(key, bytes); }
        finally { CryptographicOperations.ZeroMemory(bytes); }
        var flags = (byte)(0x01 | (requireUserVerification ? 0x04 : 0)); // UP (+ UV)
        var data = AuthenticatorData(rpId, flags);
        var signature = key.SignData(data.Concat(SHA256.HashData(clientData)).ToArray(), HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
        return new ManagedCredentialResult(row.Id, row.WebAuthnCredentialId, Encode(data), Signature: Encode(signature), UserHandle: Encode(row.UserHandle));
    }

    private async Task<ManagedOperationView> StoreOperationAsync(MemberRow member, Guid sessionId, DeviceRow device,
        bool registration, string rpId, string origin, string label, string payload, Guid? credentialId)
    {
        var now = clock.GetUtcNow().ToUnixTimeSeconds();
        await database.ManagedOperations.Where(o => o.OrganizationId == member.OrganizationId && o.ExpiresAtUnixSeconds <= now && o.ProtectedPayload != "")
            .ExecuteUpdateAsync(setters => setters.SetProperty(o => o.Used, true).SetProperty(o => o.ProtectedPayload, ""));
        if (await database.ManagedOperations.CountAsync(o => o.MemberId == member.Id && !o.Used && o.ExpiresAtUnixSeconds > now) >= 10)
            throw new InvalidOperationException("Too many pending operations.");
        var id = Guid.NewGuid();
        var options = devices.OperationOptions(device);
        var row = new ManagedOperationRow { Id = id, OrganizationId = member.OrganizationId, MemberId = member.Id,
            SessionId = sessionId, DeviceId = device.Id, CredentialId = credentialId, Registration = registration,
            RelyingPartyId = rpId, Origin = origin, AccountLabel = label,
            ProtectedPayload = OperationProtector(id).Protect(JsonSerializer.Serialize(new ProtectedOperationEnvelope(payload, options.ToJson(), member.Id, sessionId, device.Id, registration))),
            DeviceOptionsJson = options.ToJson(), ExpiresAtUnixSeconds = clock.GetUtcNow().AddMinutes(2).ToUnixTimeSeconds() };
        database.ManagedOperations.Add(row); await database.SaveChangesAsync(); return View(row);
    }
    private async Task<(MemberRow, Guid, DeviceRow)> RequireDeviceSessionAsync(Guid memberId, string token)
    {
        var sessionId = await sessions.RequireCurrentSessionIdAsync(memberId, token);
        var session = await database.Sessions.AsNoTracking().SingleAsync(s => s.Id == sessionId);
        if (!session.MfaVerified || session.DeviceId is null) throw new ManagedAccessException("device_not_approved");
        var member = await database.Members.AsNoTracking().SingleAsync(m => m.Id == memberId);
        var device = await database.Devices.SingleOrDefaultAsync(d => d.Id == session.DeviceId && d.MemberId == memberId &&
            d.OrganizationId == member.OrganizationId && d.State == 1 && !d.BackupEligible)
            ?? throw new ManagedAccessException("device_not_approved");
        return (member, sessionId, device);
    }
    private async Task<ManagedOperationRow> RequireOperationAsync(MemberRow member, Guid sessionId, DeviceRow device, Guid id)
    {
        var now = clock.GetUtcNow().ToUnixTimeSeconds();
        return await database.ManagedOperations.SingleOrDefaultAsync(o => o.Id == id && o.OrganizationId == member.OrganizationId &&
            o.MemberId == member.Id && o.SessionId == sessionId && o.DeviceId == device.Id && !o.Used && o.ExpiresAtUnixSeconds > now)
            ?? throw new ManagedAccessException("operation_expired");
    }
    private async Task RequirePermissionAsync(MemberRow member, bool registration)
    {
        var rule = await database.MemberPermissions.AsNoTracking().SingleOrDefaultAsync(p => p.MemberId == member.Id && p.OrganizationId == member.OrganizationId);
        if (rule is not null && !(registration ? rule.CanRegister : rule.CanUse))
            throw new ManagedAccessException("employee_permission_denied");
    }
    private static void ValidateAccountLabel(string accountLabel)
    {
        if (string.IsNullOrWhiteSpace(accountLabel) || accountLabel.Length > 320 || accountLabel.Any(char.IsControl))
            throw new ArgumentException("Invalid account label.");
    }
    private static void ValidateOpaqueIdentifier(string? value, int maximum, bool allowEmpty = false)
    {
        if (string.IsNullOrEmpty(value) && allowEmpty) return;
        if (string.IsNullOrWhiteSpace(value) || value.Length > maximum || value.Any(char.IsControl) ||
            value.Any(ch => ch is ' ' or '\t' or '\r' or '\n'))
            throw new ArgumentException("Invalid external vault identifier.");
    }
    private async Task RequireRuleAsync(Guid orgId, string rpId, string origin)
    {
        if (string.IsNullOrEmpty(rpId) || rpId.Length > 253 || Uri.CheckHostName(rpId) != UriHostNameType.Dns ||
            !rpId.Contains('.') || rpId != rpId.ToLowerInvariant()) throw new ArgumentException("Invalid RP ID.");
        var normalized = CanonicalOrigin(origin);
        var host = new Uri(normalized).IdnHost;
        if (host != rpId && !host.EndsWith("." + rpId, StringComparison.Ordinal))
            throw new ManagedAccessException("website_policy_denied");
        if (!await database.RelyingPartyRules.AnyAsync(p => p.OrganizationId == orgId && p.RelyingPartyId == rpId && p.Origin == normalized))
            throw new ManagedAccessException("website_policy_denied");
    }

    private async Task<MemberRow> RequireActiveAsync(Guid memberId) =>
        await database.Members.SingleOrDefaultAsync(m => m.Id == memberId &&
            m.State == (int)MemberState.Active && !m.MustChangePassword)
        ?? throw new UnauthorizedAccessException();

    private async Task<ProtectedPasskeyRow> RequireCredentialAsync(Guid memberId, Guid orgId, Guid id, string rpId, string[] allowed)
    {
        if (!await management.CanUseCredentialAsync(memberId, id))
            throw new ManagedAccessException("credential_not_authorized");
        return await (from key in database.ProtectedPasskeys.AsNoTracking() join credential in database.Credentials.AsNoTracking() on key.Id equals credential.Id
            where key.Id == id && key.OrganizationId == orgId && credential.RelyingPartyId == rpId &&
                (allowed.Length == 0 || allowed.Contains(key.WebAuthnCredentialId)) select key).SingleOrDefaultAsync()
            ?? throw new ManagedAccessException("credential_not_authorized");
    }
    private static (byte[] Bytes, string Origin) ParseClientData(string json, string expectedType)
    {
        var bytes = Decode(json, 8192);
        using var parsed = JsonDocument.Parse(bytes);
        var value = parsed.RootElement;
        if (!value.TryGetProperty("type", out var type) || type.GetString() != expectedType ||
            !value.TryGetProperty("origin", out var origin) || !value.TryGetProperty("challenge", out var challenge) ||
            (value.TryGetProperty("crossOrigin", out var cross) && cross.ValueKind != JsonValueKind.False))
            throw new ArgumentException("Invalid client data.");
        if (Decode(challenge.GetString()!, 1024).Length < 16) throw new ArgumentException("Challenge too short.");
        return (bytes, CanonicalOrigin(origin.GetString()!));
    }
    internal static string CanonicalOrigin(string origin)
    {
        if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri) || uri.Scheme != "https" || uri.AbsolutePath != "/" ||
            !string.IsNullOrEmpty(uri.UserInfo + uri.Query + uri.Fragment)) throw new ArgumentException("Invalid HTTPS origin.");
        return uri.GetLeftPart(UriPartial.Authority);
    }
    private static byte[] Decode(string value, int maximum)
    {
        if (string.IsNullOrEmpty(value) || value.Length > maximum * 2) throw new ArgumentException("Invalid binary input.");
        byte[] bytes;
        try { bytes = WebEncoders.Base64UrlDecode(value); } catch (FormatException) { throw new ArgumentException("Invalid encoding."); }
        if (bytes.Length > maximum) throw new ArgumentException("Input too large.");
        return bytes;
    }
    private static string[] NormalizeIds(string[]? ids)
    {
        if (ids is null) return [];
        if (ids.Length > 100) throw new ArgumentException("Too many credential descriptors.");
        return ids.Select(id => Encode(Decode(id, 1024))).Distinct().ToArray();
    }
    private static string Encode(byte[] value) => WebEncoders.Base64UrlEncode(value);

    private IQueryable<ProtectedPasskeyRow> CandidateBaseQuery(MemberRow member, string rpId, string[] allowed)
    {
        var admin = member.Role == (int)MemberRole.Administrator;
        var query = database.ProtectedPasskeys.AsNoTracking().Where(key =>
            key.OrganizationId == member.OrganizationId &&
            database.Credentials.Any(credential => credential.Id == key.Id && credential.RelyingPartyId == rpId &&
                credential.State == (int)CredentialState.Active) &&
            (allowed.Length == 0 || allowed.Contains(key.WebAuthnCredentialId)));
        if (admin) return query;
        return query.Where(key => database.Assignments.Any(a => a.OrganizationId == member.OrganizationId &&
            a.CredentialId == key.Id && a.MemberId == member.Id) ||
            database.Credentials.Any(c => c.Id == key.Id && c.IsPublic &&
                ((!database.CredentialTransferItems.Any(i => i.OrganizationId == member.OrganizationId &&
                    i.CredentialId == key.Id && (i.State == (int)CredentialTransferItemState.Pending ||
                        i.State == (int)CredentialTransferItemState.Verified)) &&
                  database.ExternalVaultBindings.Any(b => b.OrganizationId == member.OrganizationId &&
                    b.CredentialId == key.Id && b.State == (int)ExternalVaultBindingState.Observed)) ||
                 (database.CredentialTransferItems.Any(i => i.OrganizationId == member.OrganizationId &&
                    i.CredentialId == key.Id && i.DestinationMemberId == member.Id &&
                    i.State == (int)CredentialTransferItemState.Verified) &&
                  database.ExternalVaultCopyBindings.Any(b => b.OrganizationId == member.OrganizationId &&
                    b.CredentialId == key.Id && b.MemberId == member.Id &&
                    b.State == (int)ExternalVaultBindingState.Observed)))));
    }

    private IQueryable<ProtectedPasskeyRow> CandidateQuery(MemberRow member, string rpId,
        string[] allowed, string? accountHint)
    {
        var query = CandidateBaseQuery(member, rpId, allowed);
        // An account hint is a strict selector. Never fall back to another account when
        // the provider's hint does not match an authorized company credential.
        if (!string.IsNullOrEmpty(accountHint)) query = query.Where(c => c.UserName == accountHint);
        return query;
    }

    private async Task<string> CandidateDiagnosticCodeAsync(MemberRow member, string rpId, string[] allowed,
        string? accountHint)
    {
        var unrestricted = CandidateBaseQuery(member, rpId, []);
        var hasAny = await unrestricted.AnyAsync();
        if (!hasAny) return "no_eligible_company_credential";
        if (!string.IsNullOrEmpty(accountHint) && !await unrestricted.AnyAsync(c => c.UserName == accountHint))
            return "account_hint_no_match";
        if (allowed.Length > 0 && !await CandidateBaseQuery(member, rpId, allowed).AnyAsync() &&
            hasAny)
            return "allow_list_no_match";
        return "no_eligible_company_credential";
    }
    private static byte[] AuthenticatorData(string rpId, byte flags)
    {
        var data = new byte[37]; SHA256.HashData(Encoding.UTF8.GetBytes(rpId)).CopyTo(data, 0); data[32] = flags;
        // Zero counter is used because this software authenticator does not maintain a sign counter.
        return data;
    }
    private static void ImportStoredPrivateKey(ECDsa key, byte[] bytes)
    {
        try { key.ImportECPrivateKey(bytes, out _); return; }
        catch (CryptographicException) { /* Older records used PKCS#8. */ }
        try { key.ImportPkcs8PrivateKey(bytes, out _); }
        catch (CryptographicException error) { throw new CryptographicException("Stored managed credential key is invalid.", error); }
    }
    private IDataProtector KeyProtector(Guid orgId, Guid id) => protection.CreateProtector("SPR.Passkey.v1", orgId.ToString("N"), id.ToString("N"));
    private IDataProtector OperationProtector(Guid id) => protection.CreateProtector("SPR.ManagedOperation.v1", id.ToString("N"));
    private static ManagedOperationView View(ManagedOperationRow row) => new(row.Id, row.Registration, row.RelyingPartyId,
        row.Origin, row.AccountLabel, DateTimeOffset.FromUnixTimeSeconds(row.ExpiresAtUnixSeconds),
        new DeviceOptions(row.Id, JsonSerializer.Deserialize<JsonElement>(row.DeviceOptionsJson)));
    private static ExternalVaultBindingView View(ExternalVaultBindingRow row) => new(
        row.CredentialId,
        ((ExternalVaultBindingState)row.State).ToString().ToLowerInvariant(),
        (ExternalVaultBindingState)row.State == ExternalVaultBindingState.Observed,
        row.ProviderOrigin,
        row.BitwardenOrganizationId,
        row.BitwardenCollectionId,
        DateTimeOffset.FromUnixTimeSeconds(row.LastObservedAtUnixSeconds));
    private sealed record ProtectedOperationEnvelope(string Payload, string DeviceOptionsJson, Guid MemberId, Guid SessionId, Guid DeviceId, bool Registration);
}
