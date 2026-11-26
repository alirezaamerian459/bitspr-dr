using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Spre.Domain;
using Spre.Persistence;

namespace Spre.Application;

public sealed class SessionService(EnterpriseDbContext database, TimeProvider timeProvider)
{
    public async Task<string> CreateAsync(Guid memberId, CancellationToken cancellationToken = default)
    {
        var member = await database.Members.SingleOrDefaultAsync(m => m.Id == memberId, cancellationToken);
        if (member is null || member.State != (int)MemberState.Active || member.MustChangePassword)
            throw new UnauthorizedAccessException();
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        database.Sessions.Add(new SessionRow
        {
            Id = Guid.NewGuid(), OrganizationId = member.OrganizationId, MemberId = member.Id,
            TokenHash = Hash(token), ExpiresAtUnixSeconds = timeProvider.GetUtcNow().AddHours(8).ToUnixTimeSeconds()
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
        var session = await database.Sessions.SingleOrDefaultAsync(
            s => s.TokenHash == hash && s.RevokedAtUnixSeconds == null && s.ExpiresAtUnixSeconds > now,
            cancellationToken);
        if (session is null) return null;
        var member = await database.Members.SingleOrDefaultAsync(m => m.Id == session.MemberId, cancellationToken);
        return member is { State: (int)MemberState.Active, MustChangePassword: false }
            ? new MemberSummary(member.Id, member.OrganizationId, member.Username, (MemberRole)member.Role, MemberState.Active)
            : null;
    }

    public async Task RevokeMemberAsync(Guid memberId, CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow().ToUnixTimeSeconds();
        await database.Sessions.Where(s => s.MemberId == memberId && s.RevokedAtUnixSeconds == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(s => s.RevokedAtUnixSeconds, now), cancellationToken);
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
