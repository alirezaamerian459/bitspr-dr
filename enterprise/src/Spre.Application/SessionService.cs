using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Spre.Domain;
using Spre.Persistence;

namespace Spre.Application;

public sealed record SessionView(Guid Id, DateTimeOffset ExpiresAtUtc, bool IsCurrent, Guid? DeviceId = null);
public sealed record SessionPolicy(bool RequireMfa);

public sealed class SessionService(EnterpriseDbContext database, TimeProvider timeProvider, SessionPolicy? policy = null)
{
    public async Task<IReadOnlyList<SessionView>> ListOwnAsync(Guid memberId, string currentToken)
    {
        var actor = await ResolveAsync(currentToken);
        if (actor?.Id != memberId) throw new UnauthorizedAccessException();
        var hash = Hash(currentToken);
        var now = timeProvider.GetUtcNow().ToUnixTimeSeconds();
        var rows = await database.Sessions.AsNoTracking().Where(s =>
            s.OrganizationId == actor.OrganizationId && s.MemberId == memberId &&
            s.RevokedAtUnixSeconds == null && s.ExpiresAtUnixSeconds > now)
            .OrderByDescending(s => s.ExpiresAtUnixSeconds).ThenBy(s => s.Id).Take(100).ToListAsync();
        return rows.Select(s => new SessionView(s.Id,
            DateTimeOffset.FromUnixTimeSeconds(s.ExpiresAtUnixSeconds), s.TokenHash == hash, s.DeviceId)).ToArray();
    }

    public async Task<bool> RevokeOwnAsync(string currentToken, Guid sessionId)
    {
        var actor = await ResolveAsync(currentToken) ?? throw new UnauthorizedAccessException();
        await using var transaction = await database.Database.BeginTransactionAsync();
        var now = timeProvider.GetUtcNow().ToUnixTimeSeconds();
        var changed = await database.Sessions.Where(s => s.Id == sessionId &&
            s.OrganizationId == actor.OrganizationId && s.MemberId == actor.Id &&
            s.RevokedAtUnixSeconds == null && s.ExpiresAtUnixSeconds > now)
            .ExecuteUpdateAsync(setters => setters.SetProperty(s => s.RevokedAtUnixSeconds, now));
        if (changed == 0) return false;
        database.Audit.Add(new AuditRow { Id = Guid.NewGuid(), OrganizationId = actor.OrganizationId,
            ActorId = actor.Id, TargetId = actor.Id, Action = "session.revoke_own", Result = "success",
            OccurredAtUtc = timeProvider.GetUtcNow() });
        await database.SaveChangesAsync();
        await transaction.CommitAsync();
        return true;
    }

    public async Task<string> CreateAsync(Guid memberId, CancellationToken cancellationToken = default,
        bool mfaVerified = false, Guid? deviceId = null)
    {
        var member = await database.Members.SingleOrDefaultAsync(m => m.Id == memberId, cancellationToken);
        if (member is null || member.State != (int)MemberState.Active || member.MustChangePassword ||
            (policy?.RequireMfa == true && !mfaVerified))
            throw new UnauthorizedAccessException();
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        database.Sessions.Add(new SessionRow
        {
            Id = Guid.NewGuid(), OrganizationId = member.OrganizationId, MemberId = member.Id,
            TokenHash = Hash(token), ExpiresAtUnixSeconds = timeProvider.GetUtcNow().AddHours(8).ToUnixTimeSeconds(),
            MfaVerified = mfaVerified, DeviceId = deviceId
        });
        await database.SaveChangesAsync(cancellationToken);
        return token;
    }

    public async Task<MemberSummary?> ResolveAsync(string? token, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 128)
            return null;
        var hash = Hash(token);
        var now = timeProvider.GetUtcNow().ToUnixTimeSeconds();
        var session = await database.Sessions.AsNoTracking().SingleOrDefaultAsync(
            s => s.TokenHash == hash && s.RevokedAtUnixSeconds == null && s.ExpiresAtUnixSeconds > now,
            cancellationToken);
        if (session is null) return null;
        if (!session.MfaVerified && (policy?.RequireMfa == true ||
            await database.Mfa.AnyAsync(m => m.MemberId == session.MemberId && m.Enabled, cancellationToken))) return null;
        if (session.DeviceId is { } deviceId && !await database.Devices.AnyAsync(d =>
            d.Id == deviceId && d.OrganizationId == session.OrganizationId && d.MemberId == session.MemberId && d.State == 1, cancellationToken)) return null;
        var member = await database.Members.AsNoTracking().SingleOrDefaultAsync(m => m.Id == session.MemberId, cancellationToken);
        return member is { State: (int)MemberState.Active, MustChangePassword: false }
            ? new MemberSummary(member.Id, member.OrganizationId, member.Username, (MemberRole)member.Role, MemberState.Active)
            : null;
    }

    public async Task RevokeMemberAsync(Guid memberId, CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow().ToUnixTimeSeconds();
        await database.Sessions.Where(s => s.MemberId == memberId && s.RevokedAtUnixSeconds == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(s => s.RevokedAtUnixSeconds, now), cancellationToken);
        await database.LoginChallenges.Where(c => c.MemberId == memberId && !c.Used)
            .ExecuteUpdateAsync(setters => setters.SetProperty(c => c.Used, true), cancellationToken);
        await database.DeviceCeremonies.Where(c => c.MemberId == memberId && !c.Used)
            .ExecuteUpdateAsync(setters => setters.SetProperty(c => c.Used, true), cancellationToken);
        await database.ManagedOperations.Where(c => c.MemberId == memberId && !c.Used)
            .ExecuteUpdateAsync(setters => setters.SetProperty(c => c.Used, true).SetProperty(c => c.ProtectedPayload, ""), cancellationToken);
    }

    public async Task<Guid> RequireCurrentSessionIdAsync(Guid memberId, string token)
    {
        if ((await ResolveAsync(token))?.Id != memberId) throw new UnauthorizedAccessException();
        var hash = Hash(token);
        return await database.Sessions.Where(s => s.TokenHash == hash && s.MemberId == memberId).Select(s => s.Id).SingleAsync();
    }

    public async Task RevokeTokenAsync(string token, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 128) return;
        var hash = Hash(token);
        var now = timeProvider.GetUtcNow().ToUnixTimeSeconds();
        await database.Sessions.Where(s => s.TokenHash == hash && s.RevokedAtUnixSeconds == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(s => s.RevokedAtUnixSeconds, now), cancellationToken);
    }

    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(token)));
}
