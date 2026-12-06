using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Spre.Domain;
using Spre.Persistence;

namespace Spre.Application;

public sealed record EmployeeView(Guid Id, string Username, MemberRole Role, MemberState State, bool MustChangePassword);
public sealed record CredentialSummary(int TotalCredentials, int ActiveCredentials, int DisabledCredentials, int UnassignedCredentials);
public sealed record CredentialView(Guid Id, string RelyingPartyId, string AccountLabel,
    CredentialState State, Guid CreatorId, IReadOnlyList<Guid> AssignedMemberIds, bool HasProtectedKey = false,
    DateTimeOffset? DeletionAvailableAtUtc = null, bool IsPublic = false,
    string ExternalBindingState = "unlinked", bool ProviderUseReady = false);
public sealed record AuditView(Guid Id, Guid ActorId, Guid TargetId, string Action, string Result, DateTimeOffset OccurredAtUtc);
public sealed record AuditFilter(string? Action = null, Guid? ActorId = null, DateTimeOffset? FromUtc = null, DateTimeOffset? ToUtc = null);
public sealed record VirtualVaultView(Guid MemberId, string Name, int ActiveCredentialCount, bool IsPublic = false);

/// <summary>Organization-scoped management. Actor IDs must come from resolved server sessions.</summary>
public sealed class OrganizationManagementService(
    EnterpriseDbContext database,
    IPasswordHasher<MemberRow> passwordHasher,
    SessionService sessions,
    TimeProvider timeProvider)
{
    public async Task<bool> VerifyAdministratorPasswordAsync(Guid actorId, string? password)
    {
        if (string.IsNullOrEmpty(password)) return false;
        var actor = await database.Members.SingleOrDefaultAsync(m => m.Id == actorId &&
            m.Role == (int)MemberRole.Administrator && m.State == (int)MemberState.Active &&
            !m.MustChangePassword);
        if (actor is null) return false;
        return passwordHasher.VerifyHashedPassword(actor, actor.PasswordHash, password)
            != PasswordVerificationResult.Failed;
    }
    public async Task<IReadOnlyList<EmployeeView>> ListEmployeesAsync(Guid actorId)
    {
        var actor = await RequireAdministratorAsync(actorId);
        var rows = await database.Members.AsNoTracking()
            .Where(m => m.OrganizationId == actor.OrganizationId)
            .OrderBy(m => m.Username).ToListAsync();
        return rows.Select(View).ToArray();
    }

    public async Task<CredentialSummary> CredentialSummaryAsync(Guid actorId)
    {
        var actor = await RequireActiveAsync(actorId);
        var query = VisibleCredentials(actor);
        return new CredentialSummary(await query.CountAsync(),
            await query.CountAsync(c => c.State == (int)CredentialState.Active),
            await query.CountAsync(c => c.State == (int)CredentialState.Disabled || c.State == (int)CredentialState.Quarantined),
            await query.CountAsync(c => c.State != (int)CredentialState.Deleted && !c.IsPublic && !database.Assignments.Any(a =>
                a.OrganizationId == actor.OrganizationId && a.CredentialId == c.Id)));
    }

    private IQueryable<CredentialRow> VisibleCredentials(MemberRow actor) => database.Credentials.AsNoTracking()
        .Where(c => c.OrganizationId == actor.OrganizationId &&
            (actor.Role == (int)MemberRole.Administrator || (c.State == (int)CredentialState.Active &&
                (c.IsPublic || database.Assignments.Any(a =>
                    a.OrganizationId == actor.OrganizationId && a.CredentialId == c.Id && a.MemberId == actor.Id)))));

    public async Task<IReadOnlyList<CredentialView>> ListCredentialsAsync(Guid actorId, int offset = 0, int limit = 100,
        string? search = null, Guid? assigneeId = null, bool publicOnly = false)
    {
        if (offset is < 0 or > 1000000 || limit is < 1 or > 100 || search?.Length > 320 || search?.Any(char.IsControl) == true)
            throw new ArgumentException("Invalid credential page.");
        var actor = await RequireActiveAsync(actorId);
        var isAdmin = actor.Role == (int)MemberRole.Administrator;
        if (!isAdmin && assigneeId is not null && assigneeId != actor.Id) throw new UnauthorizedAccessException();
        var query = VisibleCredentials(actor);
        if (publicOnly) query = query.Where(c => c.IsPublic);
        if (!string.IsNullOrWhiteSpace(search)) query = query.Where(c => c.AccountLabel.Contains(search) || c.RelyingPartyId.Contains(search));
        if (assigneeId is not null) query = query.Where(c => database.Assignments.Any(a =>
            a.OrganizationId == actor.OrganizationId && a.CredentialId == c.Id && a.MemberId == assigneeId));
        var credentials = await query.OrderBy(c => c.RelyingPartyId).ThenBy(c => c.AccountLabel).ThenBy(c => c.Id)
            .Skip(offset).Take(limit).ToListAsync();
        var ids = credentials.Select(c => c.Id).ToArray();
        var assignments = await database.Assignments.AsNoTracking()
            .Where(a => a.OrganizationId == actor.OrganizationId && ids.Contains(a.CredentialId))
            .ToListAsync();
        var protectedIds = await database.ProtectedPasskeys.AsNoTracking().Where(k => k.OrganizationId == actor.OrganizationId && ids.Contains(k.Id))
            .Select(k => k.Id).ToListAsync();
        var bindings = await database.ExternalVaultBindings.AsNoTracking()
            .Where(b => b.OrganizationId == actor.OrganizationId && ids.Contains(b.CredentialId))
            .ToDictionaryAsync(b => b.CredentialId);
        return credentials.Select(c => new CredentialView(c.Id, c.RelyingPartyId, c.AccountLabel,
            (CredentialState)c.State, c.CreatorId,
            isAdmin ? assignments.Where(a => a.CredentialId == c.Id).Select(a => a.MemberId).ToArray() : [actor.Id], protectedIds.Contains(c.Id),
            c.DeletionRequestedAtUnixSeconds is { } requestedAt ? DateTimeOffset.FromUnixTimeSeconds(requestedAt).AddDays(7) : null,
            c.IsPublic,
            bindings.TryGetValue(c.Id, out var binding) ? ((ExternalVaultBindingState)binding.State).ToString().ToLowerInvariant() : "unlinked",
            binding is not null && (ExternalVaultBindingState)binding.State == ExternalVaultBindingState.Observed))
            .ToArray();
    }

    public async Task<bool> CanUseCredentialAsync(Guid actorId, Guid credentialId)
    {
        var actor = await database.Members.AsNoTracking().SingleOrDefaultAsync(m => m.Id == actorId &&
            m.State == (int)MemberState.Active && !m.MustChangePassword);
        if (actor is null) return false;
        if (await database.MemberPermissions.AsNoTracking().AnyAsync(p => p.MemberId == actor.Id &&
            p.OrganizationId == actor.OrganizationId && !p.CanUse)) return false;
        var activeCredential = await database.Credentials.AsNoTracking().AnyAsync(c =>
            c.Id == credentialId && c.OrganizationId == actor.OrganizationId &&
            c.State == (int)CredentialState.Active);
        if (!activeCredential) return false;
        if (actor.Role == (int)MemberRole.Administrator) return true;
        var explicitlyAssigned = await database.Assignments.AsNoTracking().AnyAsync(a =>
            a.OrganizationId == actor.OrganizationId && a.CredentialId == credentialId && a.MemberId == actor.Id);
        if (explicitlyAssigned) return true;
        if (await (from c in database.Credentials.AsNoTracking()
                   join b in database.ExternalVaultBindings.AsNoTracking() on new { c.OrganizationId, CredentialId = c.Id }
                       equals new { b.OrganizationId, CredentialId = b.CredentialId }
                   where c.Id == credentialId && c.OrganizationId == actor.OrganizationId && c.IsPublic &&
                       b.State == (int)ExternalVaultBindingState.Observed &&
                       !database.CredentialTransferItems.Any(i => i.OrganizationId == actor.OrganizationId &&
                           i.CredentialId == credentialId && (i.State == (int)CredentialTransferItemState.Pending ||
                               i.State == (int)CredentialTransferItemState.Verified))
                   select c).AnyAsync())
            return true;
        return await (from c in database.Credentials.AsNoTracking()
                      join b in database.ExternalVaultCopyBindings.AsNoTracking() on new { c.OrganizationId, CredentialId = c.Id }
                          equals new { b.OrganizationId, CredentialId = b.CredentialId }
                      where c.Id == credentialId && c.OrganizationId == actor.OrganizationId && c.IsPublic &&
                          b.MemberId == actor.Id && b.State == (int)ExternalVaultBindingState.Observed &&
                          database.CredentialTransferItems.Any(i => i.OrganizationId == actor.OrganizationId &&
                              i.CredentialId == credentialId && i.DestinationMemberId == actor.Id &&
                              i.State == (int)CredentialTransferItemState.Verified)
                      select c).AnyAsync();
    }

    public async Task<IReadOnlyList<VirtualVaultView>> ListVirtualVaultsAsync(Guid actorId)
    {
        var actor = await RequireActiveAsync(actorId);
        var isAdmin = actor.Role == (int)MemberRole.Administrator;
        var members = await database.Members.AsNoTracking().Where(m =>
            m.OrganizationId == actor.OrganizationId && m.State == (int)MemberState.Active &&
            (isAdmin || m.Id == actor.Id)).OrderBy(m => m.Username).ToListAsync();
        var assigned = await database.Assignments.AsNoTracking().Where(a =>
            a.OrganizationId == actor.OrganizationId &&
            database.Credentials.Any(c => c.Id == a.CredentialId &&
                c.OrganizationId == actor.OrganizationId && c.State == (int)CredentialState.Active && !c.IsPublic))
            .GroupBy(a => a.MemberId).Select(g => new { MemberId = g.Key, Count = g.Count() })
            .ToListAsync();
        var publicCountQuery = database.Credentials.AsNoTracking().Where(c =>
            c.OrganizationId == actor.OrganizationId && c.IsPublic && c.State == (int)CredentialState.Active);
        if (!isAdmin)
            publicCountQuery = publicCountQuery.Where(c =>
                database.Assignments.Any(a => a.OrganizationId == actor.OrganizationId &&
                    a.CredentialId == c.Id && a.MemberId == actor.Id) ||
                (!database.CredentialTransferItems.Any(i => i.OrganizationId == actor.OrganizationId &&
                    i.CredentialId == c.Id && (i.State == (int)CredentialTransferItemState.Pending ||
                        i.State == (int)CredentialTransferItemState.Verified)) &&
                 database.ExternalVaultBindings.Any(b => b.OrganizationId == actor.OrganizationId &&
                    b.CredentialId == c.Id && b.State == (int)ExternalVaultBindingState.Observed)) ||
                (database.CredentialTransferItems.Any(i => i.OrganizationId == actor.OrganizationId &&
                    i.CredentialId == c.Id && i.DestinationMemberId == actor.Id &&
                    i.State == (int)CredentialTransferItemState.Verified) &&
                 database.ExternalVaultCopyBindings.Any(b => b.OrganizationId == actor.OrganizationId &&
                    b.CredentialId == c.Id && b.MemberId == actor.Id && b.State == (int)ExternalVaultBindingState.Observed)));
        var publicCount = await publicCountQuery.CountAsync();
        var result = members.Select(m => new VirtualVaultView(m.Id, m.Username,
            assigned.FirstOrDefault(a => a.MemberId == m.Id)?.Count ?? 0, false)).ToList();
        if (publicCount > 0 || isAdmin)
            result.Insert(0, new VirtualVaultView(Guid.Empty, "Company public vault", publicCount, true));
        return result;
    }

    public async Task<EmployeeView> ChangeEmployeeStateAsync(Guid actorId, Guid targetId, MemberState state)
    {
        if (state is not (MemberState.Active or MemberState.Suspended or MemberState.Removed))
            throw new ArgumentException("Invalid state.");
        var actor = await RequireAdministratorAsync(actorId);
        var target = await RequireMemberInOrganizationAsync(actor.OrganizationId, targetId);
        if (target.State == (int)MemberState.Removed || target.State == (int)MemberState.Invited ||
            (state == MemberState.Active && target.MustChangePassword))
            throw new InvalidOperationException("Invalid transition.");
        if (target.Role == (int)MemberRole.Administrator && state != MemberState.Active)
            await EnsureAnotherActiveAdministratorAsync(actor.OrganizationId, target.Id);
        target.State = (int)state;
        if (state != MemberState.Active) await sessions.RevokeMemberAsync(target.Id);
        AddAudit(actor, target.Id, $"employee.{state.ToString().ToLowerInvariant()}");
        await database.SaveChangesAsync();
        return View(target);
    }

    public async Task<EmployeeView> ChangeRoleAsync(Guid actorId, Guid targetId, MemberRole role)
    {
        if (role is not (MemberRole.Employee or MemberRole.Administrator))
            throw new ArgumentException("Invalid role.");
        var actor = await RequireAdministratorAsync(actorId);
        var target = await RequireMemberInOrganizationAsync(actor.OrganizationId, targetId);
        if (target.State != (int)MemberState.Active || target.MustChangePassword)
            throw new InvalidOperationException("Only active members can change role.");
        if (target.Role == (int)MemberRole.Administrator && role == MemberRole.Employee)
            await EnsureAnotherActiveAdministratorAsync(actor.OrganizationId, target.Id);
        target.Role = (int)role;
        await sessions.RevokeMemberAsync(target.Id);
        AddAudit(actor, target.Id, $"employee.role.{role.ToString().ToLowerInvariant()}");
        await database.SaveChangesAsync();
        return View(target);
    }

    public async Task ResetEmployeePasswordAsync(Guid actorId, Guid targetId, string temporaryPassword)
    {
        ValidatePassword(temporaryPassword);
        var actor = await RequireAdministratorAsync(actorId);
        var target = await RequireMemberInOrganizationAsync(actor.OrganizationId, targetId);
        if (target.State == (int)MemberState.Removed || target.Role == (int)MemberRole.Administrator)
            throw new InvalidOperationException("This reset is unavailable.");
        target.PasswordHash = passwordHasher.HashPassword(target, temporaryPassword);
        target.MustChangePassword = true;
        target.TemporaryPasswordExpiresUtc = timeProvider.GetUtcNow().AddHours(24);
        target.State = (int)MemberState.Invited;
        await sessions.RevokeMemberAsync(target.Id);
        AddAudit(actor, target.Id, "employee.password_reset");
        await database.SaveChangesAsync();
    }

    public async Task RevokeEmployeeSessionsAsync(Guid actorId, Guid targetId)
    {
        var actor = await RequireAdministratorAsync(actorId);
        var target = await RequireMemberInOrganizationAsync(actor.OrganizationId, targetId);
        await sessions.RevokeMemberAsync(target.Id);
        AddAudit(actor, target.Id, "employee.sessions_revoked");
        await database.SaveChangesAsync();
    }

    public async Task ResetEmployeeMfaAsync(Guid actorId, Guid targetId)
    {
        var actor = await RequireAdministratorAsync(actorId);
        var target = await RequireMemberInOrganizationAsync(actor.OrganizationId, targetId);
        if (target.State != (int)MemberState.Suspended || target.Role == (int)MemberRole.Administrator)
            throw new InvalidOperationException("Suspend the employee before resetting MFA. Administrator recovery is separate.");
        await using var transaction = await database.Database.BeginTransactionAsync();
        await sessions.RevokeMemberAsync(targetId);
        await database.RecoveryCodes.Where(c => c.MemberId == targetId).ExecuteDeleteAsync();
        await database.Mfa.Where(m => m.MemberId == targetId).ExecuteDeleteAsync();
        await database.Devices.Where(d => d.MemberId == targetId).ExecuteUpdateAsync(setters => setters.SetProperty(d => d.State, 2));
        AddAudit(actor, targetId, "employee.mfa_reset");
        await database.SaveChangesAsync(); await transaction.CommitAsync();
    }

    public async Task<EmployeeView> ChangeOwnCredentialsAsync(Guid actorId, string currentPassword,
        string username, string newPassword)
    {
        var actor = await RequireActiveAsync(actorId);
        if (passwordHasher.VerifyHashedPassword(actor, actor.PasswordHash, currentPassword)
            == PasswordVerificationResult.Failed) throw new UnauthorizedAccessException();
        var normalized = NormalizeUsername(username);
        if (string.IsNullOrEmpty(newPassword) && normalized == actor.Username)
            throw new ArgumentException("No change requested.");
        if (!string.IsNullOrEmpty(newPassword))
        {
            ValidatePassword(newPassword);
            actor.PasswordHash = passwordHasher.HashPassword(actor, newPassword);
        }
        if (normalized != actor.Username)
        {
            if (await database.Members.AnyAsync(m => m.OrganizationId == actor.OrganizationId &&
                m.Username == normalized && m.Id != actor.Id)) throw new InvalidOperationException("Username unavailable.");
            actor.Username = normalized;
        }
        AddAudit(actor, actor.Id, "employee.profile_change");
        await database.SaveChangesAsync();
        await sessions.RevokeMemberAsync(actor.Id);
        return View(actor);
    }

    public async Task SetAssignmentAsync(Guid actorId, Guid credentialId, Guid memberId, bool assigned)
    {
        var actor = await RequireAdministratorAsync(actorId);
        var credential = await database.Credentials.SingleOrDefaultAsync(c => c.Id == credentialId &&
            c.OrganizationId == actor.OrganizationId) ?? throw new KeyNotFoundException();
        var member = await RequireMemberInOrganizationAsync(actor.OrganizationId, memberId);
        if (credential.State != (int)CredentialState.Active || member.State != (int)MemberState.Active)
            throw new InvalidOperationException("Only active credentials and members can be assigned.");
        var existing = await database.Assignments.SingleOrDefaultAsync(a =>
            a.OrganizationId == actor.OrganizationId && a.CredentialId == credentialId && a.MemberId == memberId);
        if (assigned && existing is null)
            database.Assignments.Add(new AssignmentRow { OrganizationId = actor.OrganizationId,
                CredentialId = credentialId, MemberId = memberId });
        if (!assigned && existing is not null) database.Assignments.Remove(existing);
        if ((assigned && existing is null) || (!assigned && existing is not null))
        {
            AddAudit(actor, credentialId, assigned ? "credential.assign" : "credential.unassign");
            await database.SaveChangesAsync();
        }
    }

    public async Task TransferAssignmentAsync(Guid actorId, Guid credentialId, Guid fromMemberId, Guid toMemberId)
    {
        if (fromMemberId == toMemberId) throw new ArgumentException("Source and destination must differ.");
        var actor = await RequireAdministratorAsync(actorId);
        var credential = await database.Credentials.AsNoTracking().SingleOrDefaultAsync(c =>
            c.Id == credentialId && c.OrganizationId == actor.OrganizationId) ?? throw new KeyNotFoundException();
        await RequireMemberInOrganizationAsync(actor.OrganizationId, fromMemberId);
        var destination = await RequireMemberInOrganizationAsync(actor.OrganizationId, toMemberId);
        if (credential.State != (int)CredentialState.Active ||
            destination.State != (int)MemberState.Active)
            throw new InvalidOperationException("Transfer requires active credential and destination.");
        await using var transaction = await database.Database.BeginTransactionAsync();
        var sourceAssignment = await database.Assignments.SingleOrDefaultAsync(a =>
            a.OrganizationId == actor.OrganizationId && a.CredentialId == credentialId &&
            a.MemberId == fromMemberId);
        if (sourceAssignment is null) throw new InvalidOperationException("Source assignment changed.");
        if (await database.Assignments.AnyAsync(a => a.OrganizationId == actor.OrganizationId &&
            a.CredentialId == credentialId && a.MemberId == toMemberId))
            throw new InvalidOperationException("Destination already assigned.");
        database.Assignments.Remove(sourceAssignment);
        await database.SaveChangesAsync();
        database.Assignments.Add(new AssignmentRow { OrganizationId = actor.OrganizationId,
            CredentialId = credentialId, MemberId = toMemberId });
        AddAudit(actor, credentialId, "credential.transfer");
        await database.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    public async Task ReplaceAssignmentsAsync(Guid actorId, Guid credentialId,
        IReadOnlyList<Guid> expectedMemberIds, IReadOnlyList<Guid> memberIds)
    {
        if (expectedMemberIds is null || memberIds is null || expectedMemberIds.Count > 1000 || memberIds.Count > 1000 ||
            expectedMemberIds.Distinct().Count() != expectedMemberIds.Count || memberIds.Distinct().Count() != memberIds.Count)
            throw new ArgumentException("Invalid assignment list.");
        var actor = await RequireAdministratorAsync(actorId);
        await using var transaction = await database.Database.BeginTransactionAsync();
        var credential = await database.Credentials.AsNoTracking().SingleOrDefaultAsync(c =>
            c.Id == credentialId && c.OrganizationId == actor.OrganizationId) ?? throw new KeyNotFoundException();
        if (credential.State != (int)CredentialState.Active) throw new InvalidOperationException("Credential inactive.");
        var existing = await database.Assignments.Where(a => a.OrganizationId == actor.OrganizationId &&
            a.CredentialId == credentialId).ToListAsync();
        var current = existing.Select(a => a.MemberId).ToHashSet();
        if (!current.SetEquals(expectedMemberIds)) throw new InvalidOperationException("Assignments changed.");
        var wanted = memberIds.ToHashSet();
        // Existing inactive assignments may be retained or removed, but new grants require active membership.
        var added = wanted.Except(current).ToArray();
        if (await database.Members.CountAsync(m => m.OrganizationId == actor.OrganizationId && added.Contains(m.Id) &&
            m.State == (int)MemberState.Active && !m.MustChangePassword) != added.Length)
            throw new ArgumentException("Destination unavailable.");
        database.Assignments.RemoveRange(existing.Where(a => !wanted.Contains(a.MemberId)));
        database.Assignments.AddRange(added.Select(id => new AssignmentRow { OrganizationId = actor.OrganizationId,
            CredentialId = credentialId, MemberId = id }));
        if (!current.SetEquals(wanted)) AddAudit(actor, credentialId, "credential.assignments_replace");
        await database.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    public async Task<CredentialView> SetCredentialStateAsync(Guid actorId, Guid credentialId, CredentialState state)
    {
        if (state is not (CredentialState.Active or CredentialState.Disabled or CredentialState.Quarantined))
            throw new ArgumentException("Invalid state.");
        var actor = await RequireAdministratorAsync(actorId);
        var credential = await database.Credentials.SingleOrDefaultAsync(c => c.Id == credentialId &&
            c.OrganizationId == actor.OrganizationId) ?? throw new KeyNotFoundException();
        if (credential.State is (int)CredentialState.Deleted or (int)CredentialState.PendingDeletion)
            throw new InvalidOperationException("Invalid transition.");
        credential.State = (int)state;
        AddAudit(actor, credentialId, $"credential.{state.ToString().ToLowerInvariant()}");
        await database.SaveChangesAsync();
        var ids = await database.Assignments.AsNoTracking().Where(a => a.OrganizationId == actor.OrganizationId &&
            a.CredentialId == credentialId).Select(a => a.MemberId).ToArrayAsync();
        return new CredentialView(credential.Id, credential.RelyingPartyId, credential.AccountLabel,
            (CredentialState)credential.State, credential.CreatorId, ids,
            await database.ProtectedPasskeys.AnyAsync(k => k.Id == credential.Id && k.OrganizationId == actor.OrganizationId),
            IsPublic: credential.IsPublic,
            ExternalBindingState: await ExternalBindingStateAsync(actor.OrganizationId, credential.Id),
            ProviderUseReady: await ExternalBindingReadyAsync(actor.OrganizationId, credential.Id));
    }

    public async Task<CredentialView> SetCredentialVisibilityAsync(Guid actorId, Guid credentialId, bool isPublic)
    {
        var actor = await RequireAdministratorAsync(actorId);
        var credential = await database.Credentials.SingleOrDefaultAsync(c => c.Id == credentialId &&
            c.OrganizationId == actor.OrganizationId) ?? throw new KeyNotFoundException();
        if (credential.State is (int)CredentialState.Deleted or (int)CredentialState.PendingDeletion)
            throw new InvalidOperationException("Invalid transition.");
        if (credential.IsPublic != isPublic)
        {
            credential.IsPublic = isPublic;
            AddAudit(actor, credentialId, isPublic ? "credential.public" : "credential.private");
            await database.SaveChangesAsync();
        }
        var ids = await database.Assignments.AsNoTracking().Where(a => a.OrganizationId == actor.OrganizationId &&
            a.CredentialId == credentialId).Select(a => a.MemberId).ToArrayAsync();
        return new CredentialView(credential.Id, credential.RelyingPartyId, credential.AccountLabel,
            (CredentialState)credential.State, credential.CreatorId, ids,
            await database.ProtectedPasskeys.AnyAsync(k => k.Id == credential.Id && k.OrganizationId == actor.OrganizationId),
            IsPublic: credential.IsPublic,
            ExternalBindingState: await ExternalBindingStateAsync(actor.OrganizationId, credential.Id),
            ProviderUseReady: await ExternalBindingReadyAsync(actor.OrganizationId, credential.Id));
    }

    public async Task<IReadOnlyList<AuditView>> ListAuditAsync(Guid actorId, int offset = 0, int limit = 100,
        AuditFilter? filter = null)
    {
        ValidateAuditPage(offset, limit);
        var actor = await RequireAdministratorAsync(actorId);
        return await FilterAudit(actor.OrganizationId, filter)
            .OrderByDescending(a => a.OccurredAtUtc).ThenByDescending(a => a.Id).Skip(offset).Take(limit)
            .Select(a => new AuditView(a.Id, a.ActorId, a.TargetId, a.Action, a.Result, a.OccurredAtUtc))
            .ToArrayAsync();
    }

    public async Task<IReadOnlyList<AuditView>> ExportAuditAsync(Guid actorId, AuditFilter? filter = null,
        int maximumRows = 10000)
    {
        if (maximumRows is < 1 or > 10000) throw new ArgumentException("Invalid audit export limit.");
        var actor = await RequireAdministratorAsync(actorId);
        var rows = await FilterAudit(actor.OrganizationId, filter)
            .OrderByDescending(a => a.OccurredAtUtc).ThenByDescending(a => a.Id)
            .Take(maximumRows + 1)
            .Select(a => new AuditView(a.Id, a.ActorId, a.TargetId, a.Action, a.Result, a.OccurredAtUtc))
            .ToArrayAsync();
        if (rows.Length > maximumRows) throw new InvalidOperationException("Audit export is too large; narrow the filter.");
        return rows;
    }

    public async Task RequestCredentialDeletionAsync(Guid actorId, Guid credentialId, bool alternativeAccessAcknowledged)
    {
        if (!alternativeAccessAcknowledged) throw new ArgumentException("Acknowledge alternative access or intentional account closure.");
        var actor = await RequireAdministratorAsync(actorId);
        var credential = await database.Credentials.SingleOrDefaultAsync(c => c.Id == credentialId && c.OrganizationId == actor.OrganizationId)
            ?? throw new KeyNotFoundException();
        if (credential.State is not ((int)CredentialState.Disabled or (int)CredentialState.Quarantined))
            throw new InvalidOperationException("Disable the credential before requesting deletion.");
        credential.State = (int)CredentialState.PendingDeletion;
        credential.DeletionRequestedAtUnixSeconds = timeProvider.GetUtcNow().ToUnixTimeSeconds();
        AddAudit(actor, credentialId, "credential.deletion_request");
        await database.SaveChangesAsync();
    }
    public async Task CancelCredentialDeletionAsync(Guid actorId, Guid credentialId)
    {
        var actor = await RequireAdministratorAsync(actorId);
        var credential = await database.Credentials.SingleOrDefaultAsync(c => c.Id == credentialId && c.OrganizationId == actor.OrganizationId)
            ?? throw new KeyNotFoundException();
        if (credential.State != (int)CredentialState.PendingDeletion) throw new InvalidOperationException("No pending deletion.");
        credential.State = (int)CredentialState.Disabled; credential.DeletionRequestedAtUnixSeconds = null;
        AddAudit(actor, credentialId, "credential.deletion_cancel"); await database.SaveChangesAsync();
    }
    public async Task FinalizeCredentialDeletionAsync(Guid actorId, Guid credentialId, string confirmationLabel, bool alternativeAccessAcknowledged)
    {
        var actor = await RequireAdministratorAsync(actorId);
        await using var transaction = await database.Database.BeginTransactionAsync();
        var credential = await database.Credentials.SingleOrDefaultAsync(c => c.Id == credentialId && c.OrganizationId == actor.OrganizationId)
            ?? throw new KeyNotFoundException();
        if (credential.State != (int)CredentialState.PendingDeletion || credential.DeletionRequestedAtUnixSeconds is not { } requested ||
            DateTimeOffset.FromUnixTimeSeconds(requested).AddDays(7) > timeProvider.GetUtcNow())
            throw new InvalidOperationException("Deletion requires a seven-day retention interval.");
        if (!alternativeAccessAcknowledged || confirmationLabel != credential.AccountLabel) throw new ArgumentException("Deletion confirmation mismatch.");
        await database.ProtectedPasskeys.Where(k => k.Id == credentialId && k.OrganizationId == actor.OrganizationId).ExecuteDeleteAsync();
        await database.Assignments.Where(a => a.CredentialId == credentialId && a.OrganizationId == actor.OrganizationId).ExecuteDeleteAsync();
        await database.ManagedOperations.Where(o => o.CredentialId == credentialId && !o.Used)
            .ExecuteUpdateAsync(setters => setters.SetProperty(o => o.Used, true).SetProperty(o => o.ProtectedPayload, ""));
        credential.State = (int)CredentialState.Deleted;
        AddAudit(actor, credentialId, "credential.local_key_delete");
        await database.SaveChangesAsync(); await transaction.CommitAsync();
    }

    public async Task<IReadOnlyList<AuditView>> ListOwnAuditAsync(Guid actorId, int offset = 0, int limit = 100)
    {
        ValidateAuditPage(offset, limit);
        var actor = await RequireActiveAsync(actorId);
        return await database.Audit.AsNoTracking().Where(a =>
            a.OrganizationId == actor.OrganizationId && (a.ActorId == actor.Id || a.TargetId == actor.Id))
            .OrderByDescending(a => a.OccurredAtUtc).ThenByDescending(a => a.Id).Skip(offset).Take(limit)
            .Select(a => new AuditView(a.Id, a.ActorId, a.TargetId, a.Action, a.Result, a.OccurredAtUtc))
            .ToArrayAsync();
    }

    private static void ValidateAuditPage(int offset, int limit)
    {
        if (offset is < 0 or > 10000 || limit is < 1 or > 100) throw new ArgumentException("Invalid audit page.");
    }

    private IQueryable<AuditRow> FilterAudit(Guid organizationId, AuditFilter? filter)
    {
        if (filter?.Action?.Length > 160 || filter?.Action?.Any(char.IsControl) == true)
            throw new ArgumentException("Invalid audit action filter.");
        if (filter?.FromUtc is { } from && filter?.ToUtc is { } to && from > to)
            throw new ArgumentException("Invalid audit time range.");
        var query = database.Audit.AsNoTracking().Where(a => a.OrganizationId == organizationId);
        if (!string.IsNullOrWhiteSpace(filter?.Action)) query = query.Where(a => a.Action == filter.Action);
        if (filter?.ActorId is { } actorId) query = query.Where(a => a.ActorId == actorId);
        if (filter?.FromUtc is { } fromUtc) query = query.Where(a => a.OccurredAtUtc >= fromUtc);
        if (filter?.ToUtc is { } toUtc) query = query.Where(a => a.OccurredAtUtc <= toUtc);
        return query;
    }

    private async Task<MemberRow> RequireActiveAsync(Guid id) =>
        await database.Members.SingleOrDefaultAsync(m => m.Id == id && m.State == (int)MemberState.Active &&
            !m.MustChangePassword) ?? throw new UnauthorizedAccessException();

    private async Task<MemberRow> RequireAdministratorAsync(Guid id)
    {
        var actor = await RequireActiveAsync(id);
        return actor.Role == (int)MemberRole.Administrator ? actor : throw new UnauthorizedAccessException();
    }

    private async Task<MemberRow> RequireMemberInOrganizationAsync(Guid organizationId, Guid memberId) =>
        await database.Members.SingleOrDefaultAsync(m => m.Id == memberId && m.OrganizationId == organizationId)
            ?? throw new KeyNotFoundException();

    private async Task EnsureAnotherActiveAdministratorAsync(Guid organizationId, Guid excludedId)
    {
        if (!await database.Members.AnyAsync(m => m.OrganizationId == organizationId && m.Id != excludedId &&
            m.Role == (int)MemberRole.Administrator && m.State == (int)MemberState.Active &&
            !m.MustChangePassword)) throw new InvalidOperationException("Cannot remove the last administrator.");
    }

    private void AddAudit(MemberRow actor, Guid targetId, string action) => database.Audit.Add(new AuditRow
    {
        Id = Guid.NewGuid(), OrganizationId = actor.OrganizationId, ActorId = actor.Id,
        TargetId = targetId, Action = action, Result = "success", OccurredAtUtc = timeProvider.GetUtcNow()
    });

    private async Task<string> ExternalBindingStateAsync(Guid organizationId, Guid credentialId)
    {
        var state = await database.ExternalVaultBindings.AsNoTracking()
            .Where(b => b.OrganizationId == organizationId && b.CredentialId == credentialId)
            .Select(b => (int?)b.State).SingleOrDefaultAsync();
        return state is null ? "unlinked" : ((ExternalVaultBindingState)state.Value).ToString().ToLowerInvariant();
    }

    private Task<bool> ExternalBindingReadyAsync(Guid organizationId, Guid credentialId) =>
        database.ExternalVaultBindings.AsNoTracking().AnyAsync(b => b.OrganizationId == organizationId &&
            b.CredentialId == credentialId && b.State == (int)ExternalVaultBindingState.Observed);

    private static EmployeeView View(MemberRow member) => new(member.Id, member.Username,
        (MemberRole)member.Role, (MemberState)member.State, member.MustChangePassword);

    private static string NormalizeUsername(string username)
    {
        var value = username.Trim().ToLowerInvariant();
        if (value.Length is < 3 or > 128 || value.Any(char.IsControl))
            throw new ArgumentException("Invalid username.");
        return value;
    }

    private static void ValidatePassword(string password)
    {
        if (password.Length is < 15 or > 1024) throw new ArgumentException("Invalid password.");
    }
}
