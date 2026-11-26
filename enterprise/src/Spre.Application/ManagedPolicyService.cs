using Microsoft.EntityFrameworkCore;
using Spre.Domain;
using Spre.Persistence;

namespace Spre.Application;

public sealed record PermissionView(Guid MemberId, bool CanRegister, bool CanUse);
public sealed record RelyingPartyRuleView(string RelyingPartyId, string Origin);

public sealed class ManagedPolicyService(EnterpriseDbContext database, TimeProvider clock)
{
    public async Task<PermissionView> OwnPermissionsAsync(Guid memberId)
    {
        var member = await RequireMemberAsync(memberId);
        var permission = await database.MemberPermissions.AsNoTracking().SingleOrDefaultAsync(p => p.MemberId == memberId && p.OrganizationId == member.OrganizationId);
        return new PermissionView(memberId, permission?.CanRegister ?? true, permission?.CanUse ?? true);
    }
    public async Task<IReadOnlyList<PermissionView>> ListPermissionsAsync(Guid actorId)
    {
        var actor = await RequireAdminAsync(actorId);
        var members = await database.Members.AsNoTracking().Where(m => m.OrganizationId == actor.OrganizationId).Select(m => m.Id).ToListAsync();
        var permissions = await database.MemberPermissions.AsNoTracking().Where(p => p.OrganizationId == actor.OrganizationId).ToListAsync();
        return members.Select(id => new PermissionView(id, permissions.FirstOrDefault(p => p.MemberId == id)?.CanRegister ?? true,
            permissions.FirstOrDefault(p => p.MemberId == id)?.CanUse ?? true)).ToArray();
    }
    public async Task SetPermissionsAsync(Guid actorId, Guid memberId, bool canRegister, bool canUse)
    {
        var actor = await RequireAdminAsync(actorId);
        if (!await database.Members.AnyAsync(m => m.Id == memberId && m.OrganizationId == actor.OrganizationId)) throw new KeyNotFoundException();
        await using var transaction = await database.Database.BeginTransactionAsync();
        var row = await database.MemberPermissions.SingleOrDefaultAsync(p => p.MemberId == memberId);
        if (row is null)
        {
            row = new MemberPermissionRow { MemberId = memberId, OrganizationId = actor.OrganizationId };
            database.MemberPermissions.Add(row);
        }
        row.CanRegister = canRegister; row.CanUse = canUse;
        if (!canRegister || !canUse)
            await database.ManagedOperations.Where(o => o.MemberId == memberId && !o.Used &&
                (o.Registration ? !canRegister : !canUse)).ExecuteUpdateAsync(setters =>
                    setters.SetProperty(o => o.Used, true).SetProperty(o => o.ProtectedPayload, ""));
        AddAudit(actor, memberId, "employee.permissions_change");
        await database.SaveChangesAsync(); await transaction.CommitAsync();
    }
    public async Task<IReadOnlyList<RelyingPartyRuleView>> ListRulesAsync(Guid actorId)
    {
        var actor = await RequireAdminAsync(actorId);
        return await database.RelyingPartyRules.AsNoTracking().Where(r => r.OrganizationId == actor.OrganizationId)
            .OrderBy(r => r.RelyingPartyId).Select(r => new RelyingPartyRuleView(r.RelyingPartyId, r.Origin)).Take(100).ToArrayAsync();
    }
    public async Task SetRuleAsync(Guid actorId, string rpId, string origin, bool enabled)
    {
        var actor = await RequireAdminAsync(actorId);
        var canonical = ManagedCredentialService.CanonicalOrigin(origin);
        var host = new Uri(canonical).IdnHost;
        if (string.IsNullOrEmpty(rpId) || rpId.Length > 253 || rpId != rpId.ToLowerInvariant() ||
            Uri.CheckHostName(rpId) != UriHostNameType.Dns || !rpId.Contains('.') ||
            (host != rpId && !host.EndsWith("." + rpId, StringComparison.Ordinal))) throw new ArgumentException("Invalid RP/origin rule.");
        await using var transaction = await database.Database.BeginTransactionAsync();
        var existing = await database.RelyingPartyRules.SingleOrDefaultAsync(r => r.OrganizationId == actor.OrganizationId && r.RelyingPartyId == rpId && r.Origin == canonical);
        if (enabled && existing is null) database.RelyingPartyRules.Add(new RelyingPartyRuleRow {
            OrganizationId = actor.OrganizationId, RelyingPartyId = rpId, Origin = canonical });
        else if (!enabled && existing is not null)
        {
            database.RelyingPartyRules.Remove(existing);
            await database.ManagedOperations.Where(o => o.OrganizationId == actor.OrganizationId && o.RelyingPartyId == rpId && o.Origin == canonical && !o.Used)
                .ExecuteUpdateAsync(setters => setters.SetProperty(o => o.Used, true).SetProperty(o => o.ProtectedPayload, ""));
        }
        if ((enabled && existing is null) || (!enabled && existing is not null)) AddAudit(actor, actor.OrganizationId, enabled ? "rp.allow" : "rp.deny");
        await database.SaveChangesAsync(); await transaction.CommitAsync();
    }
    private async Task<MemberRow> RequireMemberAsync(Guid id) => await database.Members.SingleOrDefaultAsync(m => m.Id == id &&
        m.State == (int)MemberState.Active && !m.MustChangePassword) ?? throw new UnauthorizedAccessException();
    private async Task<MemberRow> RequireAdminAsync(Guid id)
    {
        var member = await RequireMemberAsync(id);
        return member.Role == (int)MemberRole.Administrator ? member : throw new UnauthorizedAccessException();
    }
    private void AddAudit(MemberRow actor, Guid targetId, string action) => database.Audit.Add(new AuditRow {
        Id = Guid.NewGuid(), OrganizationId = actor.OrganizationId, ActorId = actor.Id, TargetId = targetId,
        Action = action, Result = "success", OccurredAtUtc = clock.GetUtcNow() });
}
