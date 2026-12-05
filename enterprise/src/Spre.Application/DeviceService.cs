using System.Text.Json;
using Fido2NetLib;
using Fido2NetLib.Objects;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Spre.Domain;
using Spre.Persistence;

namespace Spre.Application;

public sealed record DevicePolicy(string? Origin);
public sealed record DeviceView(Guid Id, Guid MemberId, string Name, int State, bool BackupEligible, DateTimeOffset CreatedAtUtc);
public sealed record DeviceOptions(Guid CeremonyId, JsonElement PublicKey);

/// <summary>Enrolled WebAuthn authenticators, not MAC addresses or guaranteed physical installations.</summary>
public sealed class DeviceService(EnterpriseDbContext database, SessionService sessions,
    IPasswordHasher<MemberRow> passwords, DevicePolicy policy, TimeProvider clock)
{
    public bool Available => policy.Origin is not null;
    private IFido2 Verifier
    {
        get
        {
            if (policy.Origin is null) throw new NotSupportedException("HTTPS server origin must be configured.");
            var origin = new Uri(policy.Origin);
            return new Fido2(new Fido2Configuration { RPID = origin.Host, RPName = "SPR Enterprise",
                Origins = new HashSet<string> { origin.GetLeftPart(UriPartial.Authority) } });
        }
    }

    public async Task<IReadOnlyList<DeviceView>> ListAsync(Guid actorId)
    {
        var actor = await RequireMemberAsync(actorId);
        var admin = actor.Role == (int)MemberRole.Administrator;
        var rows = await database.Devices.AsNoTracking().Where(d => d.OrganizationId == actor.OrganizationId &&
            (admin || d.MemberId == actorId)).OrderByDescending(d => d.CreatedAtUnixSeconds).Take(200).ToListAsync();
        return rows.Select(View).ToArray();
    }

    public async Task<DeviceOptions> BeginRegistrationAsync(Guid actorId, string token, string name, string password)
    {
        var actor = await RequireMemberAsync(actorId);
        var sessionId = await RequireMfaSessionAsync(actorId, token);
        if (string.IsNullOrWhiteSpace(password) || passwords.VerifyHashedPassword(actor, actor.PasswordHash, password) == PasswordVerificationResult.Failed)
            throw new UnauthorizedAccessException();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 80 || name.Any(char.IsControl)) throw new ArgumentException("Invalid device label.");
        if (await database.Devices.CountAsync(d => d.MemberId == actorId && d.State != 2) >= 10)
            throw new InvalidOperationException("Revoke an existing authenticator before adding another.");
        var existing = await database.Devices.AsNoTracking().Where(d => d.MemberId == actorId).Select(d => d.CredentialId).ToListAsync();
        var options = Verifier.RequestNewCredential(new RequestNewCredentialParams {
            User = new Fido2User { Id = actorId.ToByteArray(), Name = actor.Username, DisplayName = actor.Username },
            ExcludeCredentials = existing.Select(id => new PublicKeyCredentialDescriptor(Convert.FromBase64String(id))).ToArray(),
            AuthenticatorSelection = new AuthenticatorSelection { UserVerification = UserVerificationRequirement.Required,
                ResidentKey = ResidentKeyRequirement.Preferred },
            AttestationPreference = AttestationConveyancePreference.None });
        var ceremony = new DeviceCeremonyRow { Id = Guid.NewGuid(), OrganizationId = actor.OrganizationId, MemberId = actorId,
            SessionId = sessionId, Name = name.Trim(), OptionsJson = options.ToJson(), Registration = true,
            ExpiresAtUnixSeconds = clock.GetUtcNow().AddMinutes(2).ToUnixTimeSeconds() };
        database.DeviceCeremonies.Add(ceremony);
        await database.SaveChangesAsync();
        return Options(ceremony);
    }

    public async Task<DeviceView> CompleteRegistrationAsync(Guid actorId, string token, Guid ceremonyId,
        AuthenticatorAttestationRawResponse response)
    {
        var sessionId = await RequireMfaSessionAsync(actorId, token);
        await using var transaction = await database.Database.BeginTransactionAsync();
        var ceremony = await RequireCeremonyAsync(actorId, sessionId, ceremonyId, registration: true);
        await ClaimAsync(ceremony);
        var result = await Verifier.MakeNewCredentialAsync(new MakeNewCredentialParams {
            AttestationResponse = response, OriginalOptions = CredentialCreateOptions.FromJson(ceremony.OptionsJson),
            IsCredentialIdUniqueToUserCallback = async (args, ct) => !await database.Devices.AnyAsync(d =>
                d.CredentialId == Convert.ToBase64String(args.CredentialId), ct) });
        var device = new DeviceRow { Id = Guid.NewGuid(), OrganizationId = ceremony.OrganizationId, MemberId = actorId,
            Name = ceremony.Name, CredentialId = Convert.ToBase64String(result.Id), PublicKey = result.PublicKey,
            SignCount = result.SignCount, BackupEligible = result.IsBackupEligible, State = 0,
            CreatedAtUnixSeconds = clock.GetUtcNow().ToUnixTimeSeconds() };
        database.Devices.Add(device);
        AddAudit(actorId, ceremony.OrganizationId, device.Id, "device.enroll");
        await database.SaveChangesAsync();
        await transaction.CommitAsync();
        return View(device);
    }

    public async Task ChangeStateAsync(Guid actorId, Guid deviceId, int state)
    {
        if (state is not (1 or 2)) throw new ArgumentException("Invalid device state.");
        var actor = await RequireMemberAsync(actorId);
        if (actor.Role != (int)MemberRole.Administrator) throw new UnauthorizedAccessException();
        await using var transaction = await database.Database.BeginTransactionAsync();
        var device = await database.Devices.SingleOrDefaultAsync(d => d.Id == deviceId && d.OrganizationId == actor.OrganizationId)
            ?? throw new KeyNotFoundException();
        if (device.State == 2) throw new InvalidOperationException("Revoked authenticators must be enrolled again.");
        if (state == 1 && (device.BackupEligible || !await database.Members.AnyAsync(m => m.Id == device.MemberId &&
            m.State == (int)MemberState.Active && !m.MustChangePassword)))
            throw new InvalidOperationException("Approval requires an active member and an authenticator that is not syncable.");
        device.State = state;
        if (state == 2)
        {
            var now = clock.GetUtcNow().ToUnixTimeSeconds();
            await database.Sessions.Where(s => s.DeviceId == deviceId && s.RevokedAtUnixSeconds == null)
                .ExecuteUpdateAsync(setters => setters.SetProperty(s => s.RevokedAtUnixSeconds, now));
            await database.DeviceCeremonies.Where(c => c.DeviceId == deviceId && !c.Used)
                .ExecuteUpdateAsync(setters => setters.SetProperty(c => c.Used, true));
        }
        AddAudit(actor.Id, actor.OrganizationId, device.Id, state == 1 ? "device.approve" : "device.revoke");
        await database.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    public async Task<DeviceOptions> BeginBindingAsync(Guid actorId, string token, Guid deviceId)
    {
        var actor = await RequireMemberAsync(actorId);
        var sessionId = await RequireMfaSessionAsync(actorId, token);
        var device = await database.Devices.AsNoTracking().SingleOrDefaultAsync(d => d.Id == deviceId && d.MemberId == actorId &&
            d.OrganizationId == actor.OrganizationId && d.State == 1) ?? throw new KeyNotFoundException();
        var options = Verifier.GetAssertionOptions(new GetAssertionOptionsParams {
            AllowedCredentials = [new PublicKeyCredentialDescriptor(Convert.FromBase64String(device.CredentialId))],
            UserVerification = UserVerificationRequirement.Required });
        var ceremony = new DeviceCeremonyRow { Id = Guid.NewGuid(), OrganizationId = actor.OrganizationId, MemberId = actorId,
            DeviceId = deviceId, SessionId = sessionId, Name = device.Name, OptionsJson = options.ToJson(), Registration = false,
            ExpiresAtUnixSeconds = clock.GetUtcNow().AddMinutes(2).ToUnixTimeSeconds() };
        database.DeviceCeremonies.Add(ceremony);
        await database.SaveChangesAsync();
        return Options(ceremony);
    }

    public async Task CompleteBindingAsync(Guid actorId, string token, Guid ceremonyId, AuthenticatorAssertionRawResponse response)
    {
        var sessionId = await RequireMfaSessionAsync(actorId, token);
        await using var transaction = await database.Database.BeginTransactionAsync();
        var ceremony = await RequireCeremonyAsync(actorId, sessionId, ceremonyId, registration: false);
        await ClaimAsync(ceremony);
        var device = await database.Devices.SingleOrDefaultAsync(d => d.Id == ceremony.DeviceId &&
            d.MemberId == actorId && d.OrganizationId == ceremony.OrganizationId && d.State == 1) ?? throw new KeyNotFoundException();
        await VerifyOperationProofAsync(device, ceremony.OptionsJson, response, actorId);
        var changed = await database.Sessions.Where(s => s.Id == sessionId && s.MemberId == actorId && s.RevokedAtUnixSeconds == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(s => s.DeviceId, device.Id));
        if (changed != 1) throw new UnauthorizedAccessException();
        AddAudit(actorId, ceremony.OrganizationId, device.Id, "device.bind_session");
        await database.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    internal AssertionOptions OperationOptions(DeviceRow device) => Verifier.GetAssertionOptions(new GetAssertionOptionsParams {
        AllowedCredentials = [new PublicKeyCredentialDescriptor(Convert.FromBase64String(device.CredentialId))],
        UserVerification = UserVerificationRequirement.Required });

    internal AssertionOptions LoginOptions(IEnumerable<DeviceRow> devices) => Verifier.GetAssertionOptions(new GetAssertionOptionsParams {
        AllowedCredentials = devices.Select(device => new PublicKeyCredentialDescriptor(Convert.FromBase64String(device.CredentialId))).ToArray(),
        UserVerification = UserVerificationRequirement.Required });

    internal CredentialCreateOptions LoginRegistrationOptions(Guid memberId, string username,
        IEnumerable<DeviceRow> devices) => Verifier.RequestNewCredential(new RequestNewCredentialParams {
            User = new Fido2User { Id = memberId.ToByteArray(), Name = username, DisplayName = username },
            ExcludeCredentials = devices.Select(device => new PublicKeyCredentialDescriptor(Convert.FromBase64String(device.CredentialId))).ToArray(),
            AuthenticatorSelection = new AuthenticatorSelection { UserVerification = UserVerificationRequirement.Required,
                AuthenticatorAttachment = AuthenticatorAttachment.Platform,
                ResidentKey = ResidentKeyRequirement.Preferred },
            AttestationPreference = AttestationConveyancePreference.None });

    internal async Task<(DeviceRow Device, bool AutoApproved)> CreateLoginDeviceAsync(MemberRow member,
        string optionsJson, AuthenticatorAttestationRawResponse response)
    {
        var result = await Verifier.MakeNewCredentialAsync(new MakeNewCredentialParams {
            AttestationResponse = response,
            OriginalOptions = CredentialCreateOptions.FromJson(optionsJson),
            IsCredentialIdUniqueToUserCallback = async (args, ct) => !await database.Devices.AnyAsync(d =>
                d.CredentialId == Convert.ToBase64String(args.CredentialId), ct) });
        var autoApprove = member.Role == (int)MemberRole.Administrator &&
            !await database.Devices.AnyAsync(d => d.OrganizationId == member.OrganizationId && d.State == 1);
        var device = new DeviceRow { Id = Guid.NewGuid(), OrganizationId = member.OrganizationId, MemberId = member.Id,
            Name = "Windows Hello", CredentialId = Convert.ToBase64String(result.Id), PublicKey = result.PublicKey,
            SignCount = result.SignCount, BackupEligible = result.IsBackupEligible, State = autoApprove ? 1 : 0,
            CreatedAtUnixSeconds = clock.GetUtcNow().ToUnixTimeSeconds() };
        if (device.BackupEligible) throw new InvalidOperationException("Syncable authenticators cannot be used for company login.");
        database.Devices.Add(device);
        return (device, autoApprove);
    }

    /// <summary>
    /// Verifies a native Windows Hello assertion during login. Pending devices may
    /// authenticate the company account, but they do not authorize managed passkey
    /// operations until an administrator approves them.
    /// </summary>
    internal async Task VerifyLoginProofAsync(DeviceRow device, string optionsJson,
        AuthenticatorAssertionRawResponse response, Guid memberId)
    {
        if (device.State == 2 || device.BackupEligible || device.MemberId != memberId ||
            Convert.ToBase64String(response.RawId) != device.CredentialId) throw new UnauthorizedAccessException();
        var result = await Verifier.MakeAssertionAsync(new MakeAssertionParams { AssertionResponse = response,
            OriginalOptions = AssertionOptions.FromJson(optionsJson), StoredPublicKey = device.PublicKey,
            StoredSignatureCounter = checked((uint)device.SignCount),
            IsUserHandleOwnerOfCredentialIdCallback = (args, _) => Task.FromResult(
                (args.UserHandle is null || args.UserHandle.SequenceEqual(memberId.ToByteArray())) &&
                Convert.ToBase64String(args.CredentialId) == device.CredentialId) });
        device.SignCount = result.SignCount;
    }

    internal async Task VerifyOperationProofAsync(DeviceRow device, string optionsJson, AuthenticatorAssertionRawResponse response, Guid memberId)
    {
        if (device.State != 1 || device.BackupEligible || device.MemberId != memberId ||
            Convert.ToBase64String(response.RawId) != device.CredentialId) throw new UnauthorizedAccessException();
        var result = await Verifier.MakeAssertionAsync(new MakeAssertionParams { AssertionResponse = response,
            OriginalOptions = AssertionOptions.FromJson(optionsJson), StoredPublicKey = device.PublicKey,
            StoredSignatureCounter = checked((uint)device.SignCount),
            IsUserHandleOwnerOfCredentialIdCallback = (args, _) => Task.FromResult(
                (args.UserHandle is null || args.UserHandle.SequenceEqual(memberId.ToByteArray())) &&
                Convert.ToBase64String(args.CredentialId) == device.CredentialId) });
        device.SignCount = result.SignCount;
    }

    private async Task<Guid> RequireMfaSessionAsync(Guid actorId, string token)
    {
        var sessionId = await sessions.RequireCurrentSessionIdAsync(actorId, token);
        if (!await database.Sessions.AnyAsync(s => s.Id == sessionId && s.MfaVerified)) throw new UnauthorizedAccessException();
        return sessionId;
    }
    private async Task<MemberRow> RequireMemberAsync(Guid id) => await database.Members.SingleOrDefaultAsync(m => m.Id == id &&
        m.State == (int)MemberState.Active && !m.MustChangePassword) ?? throw new UnauthorizedAccessException();
    private async Task<DeviceCeremonyRow> RequireCeremonyAsync(Guid actorId, Guid sessionId, Guid id, bool registration)
    {
        var now = clock.GetUtcNow().ToUnixTimeSeconds();
        return await database.DeviceCeremonies.SingleOrDefaultAsync(c => c.Id == id && c.MemberId == actorId &&
            c.SessionId == sessionId && c.Registration == registration && !c.Used && c.ExpiresAtUnixSeconds > now)
            ?? throw new UnauthorizedAccessException();
    }
    private async Task ClaimAsync(DeviceCeremonyRow ceremony)
    {
        if (await database.DeviceCeremonies.Where(c => c.Id == ceremony.Id && !c.Used)
            .ExecuteUpdateAsync(setters => setters.SetProperty(c => c.Used, true)) != 1) throw new UnauthorizedAccessException();
    }
    private static DeviceOptions Options(DeviceCeremonyRow row) => new(row.Id, JsonSerializer.Deserialize<JsonElement>(row.OptionsJson));
    private static DeviceView View(DeviceRow row) => new(row.Id, row.MemberId, row.Name, row.State, row.BackupEligible,
        DateTimeOffset.FromUnixTimeSeconds(row.CreatedAtUnixSeconds));
    private void AddAudit(Guid actorId, Guid organizationId, Guid targetId, string action) => database.Audit.Add(new AuditRow {
        Id = Guid.NewGuid(), OrganizationId = organizationId, ActorId = actorId, TargetId = targetId,
        Action = action, Result = "success", OccurredAtUtc = clock.GetUtcNow() });
}
