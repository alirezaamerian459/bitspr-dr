using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Spre.Domain;
using Spre.Persistence;

namespace Spre.Application;

public sealed record MemberSummary(Guid Id, Guid OrganizationId, string Username, MemberRole Role, MemberState State);

/// <summary>Identity workflow core. Callers must resolve actorId from an authenticated server session.</summary>
public sealed class EmployeeIdentityService(
    EnterpriseDbContext database,
    IPasswordHasher<MemberRow> passwordHasher,
    TimeProvider timeProvider)
{
    public async Task<MemberSummary> CreateEmployeeAsync(
        Guid actorId, string username, string temporaryPassword, CancellationToken cancellationToken = default)
    {
        var actor = await RequireActiveAdministratorAsync(actorId, cancellationToken);
        var normalized = NormalizeUsername(username);
        ValidatePassword(temporaryPassword);
        var member = new MemberRow
        {
            Id = Guid.NewGuid(),
            OrganizationId = actor.OrganizationId,
            Username = normalized,
            PasswordHash = "",
            Role = (int)MemberRole.Employee,
            State = (int)MemberState.Invited,
            MustChangePassword = true,
            TemporaryPasswordExpiresUtc = timeProvider.GetUtcNow().AddHours(24)
        };
        member.PasswordHash = passwordHasher.HashPassword(member, temporaryPassword);
        database.Members.Add(member);
        database.Audit.Add(NewAudit(actor.OrganizationId, actor.Id, member.Id, "employee.create"));
        await database.SaveChangesAsync(cancellationToken);
        return new MemberSummary(member.Id, member.OrganizationId, member.Username, MemberRole.Employee, MemberState.Invited);
    }

    public async Task<bool> VerifyInitialCredentialsAsync(
        Guid organizationId, string username, string password, CancellationToken cancellationToken = default)
    {
        var normalized = NormalizeUsername(username);
        var member = await database.Members.SingleOrDefaultAsync(
            m => m.OrganizationId == organizationId && m.Username == normalized, cancellationToken);
        if (member is null || member.State != (int)MemberState.Invited || !member.MustChangePassword ||
            member.TemporaryPasswordExpiresUtc <= timeProvider.GetUtcNow())
            return false;
        return passwordHasher.VerifyHashedPassword(member, member.PasswordHash, password)
            != PasswordVerificationResult.Failed;
    }

    public async Task<MemberSummary?> VerifyActiveCredentialsAsync(
        Guid organizationId, string username, string password, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password)) return null;
        string normalized;
        try { normalized = NormalizeUsername(username); }
        catch (ArgumentException) { return null; }
        var member = await database.Members.SingleOrDefaultAsync(
            m => m.OrganizationId == organizationId && m.Username == normalized, cancellationToken);
        if (member is null || member.State != (int)MemberState.Active || member.MustChangePassword ||
            passwordHasher.VerifyHashedPassword(member, member.PasswordHash, password)
                == PasswordVerificationResult.Failed)
            return null;
        return new MemberSummary(member.Id, member.OrganizationId, member.Username, (MemberRole)member.Role, MemberState.Active);
    }

    public async Task ChangeInitialPasswordAsync(
        Guid memberId, string temporaryPassword, string newPassword,
        CancellationToken cancellationToken = default)
    {
        ValidatePassword(newPassword);
        var member = await database.Members.SingleOrDefaultAsync(m => m.Id == memberId, cancellationToken)
            ?? throw new UnauthorizedAccessException();
        if (member.State != (int)MemberState.Invited || !member.MustChangePassword ||
            member.TemporaryPasswordExpiresUtc <= timeProvider.GetUtcNow() ||
            passwordHasher.VerifyHashedPassword(member, member.PasswordHash, temporaryPassword)
                == PasswordVerificationResult.Failed)
            throw new UnauthorizedAccessException();
        member.PasswordHash = passwordHasher.HashPassword(member, newPassword);
        member.MustChangePassword = false;
        member.TemporaryPasswordExpiresUtc = null;
        member.State = (int)MemberState.Active;
        database.Audit.Add(NewAudit(member.OrganizationId, member.Id, member.Id, "employee.first_password_change"));
        await database.SaveChangesAsync(cancellationToken);
    }

    private async Task<MemberRow> RequireActiveAdministratorAsync(Guid actorId, CancellationToken token)
    {
        var actor = await database.Members.SingleOrDefaultAsync(m => m.Id == actorId, token);
        return actor is { Role: (int)MemberRole.Administrator, State: (int)MemberState.Active }
            ? actor : throw new UnauthorizedAccessException();
    }

    private AuditRow NewAudit(Guid organizationId, Guid actorId, Guid targetId, string action) =>
        new()
        {
            Id = Guid.NewGuid(), OrganizationId = organizationId, ActorId = actorId,
            TargetId = targetId, Action = action, Result = "success",
            OccurredAtUtc = timeProvider.GetUtcNow()
        };

    private static string NormalizeUsername(string username)
    {
        var value = username.Trim().ToLowerInvariant();
        if (value.Length is < 3 or > 128 || value.Any(char.IsControl))
            throw new ArgumentException("Invalid username.");
        return value;
    }

    private static void ValidatePassword(string password)
    {
        if (password.Length is < 15 or > 1024)
            throw new ArgumentException("Password must contain at least 15 characters.");
    }
}
