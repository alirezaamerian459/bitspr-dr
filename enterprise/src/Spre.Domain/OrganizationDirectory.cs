namespace Spre.Domain;

/// <summary>In-memory domain prototype. Persistence, identity proof and server sessions belong to later layers.</summary>
public sealed class OrganizationDirectory
{
    private readonly Dictionary<Guid, Member> members = [];
    private readonly Dictionary<Guid, Credential> credentials = [];
    private readonly HashSet<Assignment> assignments = [];

    public IReadOnlyCollection<Assignment> Assignments => assignments.ToArray();

    public Member AddEmployee(Member actor, string username)
    {
        Require(actor, ManagedAction.ManageMembers);
        var normalized = NormalizeUsername(username);
        if (members.Values.Any(m => m.OrganizationId == actor.OrganizationId &&
                                    m.State != MemberState.Removed &&
                                    m.Username == normalized))
            throw new InvalidOperationException("Username already exists.");
        var member = new Member(Guid.NewGuid(), actor.OrganizationId, normalized,
            MemberRole.Employee, MemberState.Invited);
        members.Add(member.Id, member);
        return member;
    }

    public void AddExistingMember(Member member)
    {
        if (member.Id == Guid.Empty || member.OrganizationId == Guid.Empty)
            throw new ArgumentException("Stable identifiers are required.");
        members.Add(member.Id, member);
    }

    public Member ChangeUsername(Member actor, Member target, string username)
    {
        if (actor.Id != target.Id) Require(actor, ManagedAction.ManageMembers);
        var current = CurrentMember(target);
        var normalized = NormalizeUsername(username);
        if (members.Values.Any(m => m.Id != current.Id && m.OrganizationId == current.OrganizationId &&
                                    m.State != MemberState.Removed && m.Username == normalized))
            throw new InvalidOperationException("Username already exists.");
        var updated = current with { Username = normalized };
        members[current.Id] = updated;
        return updated;
    }

    public Member SetState(Member actor, Member target, MemberState state)
    {
        Require(actor, ManagedAction.ManageMembers);
        var current = CurrentMember(target);
        if (current.OrganizationId != actor.OrganizationId)
            throw new UnauthorizedAccessException();
        if (current.Role == MemberRole.Administrator && state is MemberState.Suspended or MemberState.Removed &&
            members.Values.Count(m => m.OrganizationId == current.OrganizationId &&
                                      m.Role == MemberRole.Administrator && m.State == MemberState.Active) <= 1)
            throw new InvalidOperationException("Cannot disable the last active administrator.");
        var updated = current with { State = state };
        members[current.Id] = updated;
        if (state == MemberState.Removed)
            assignments.RemoveWhere(a => a.MemberId == current.Id);
        return updated;
    }

    public Credential AddCredential(Member actor, string rpId, string accountLabel)
    {
        Require(actor, ManagedAction.Register);
        if (string.IsNullOrWhiteSpace(rpId) || string.IsNullOrWhiteSpace(accountLabel))
            throw new ArgumentException("Credential metadata is required.");
        var credential = new Credential(Guid.NewGuid(), actor.OrganizationId, actor.Id,
            rpId, accountLabel, CredentialState.Pending);
        credentials.Add(credential.Id, credential);
        return credential;
    }

    public Credential SetCredentialState(Member actor, Credential credential, CredentialState state)
    {
        Require(actor, ManagedAction.ManageCredentials);
        var current = CurrentCredential(credential);
        if (current.OrganizationId != actor.OrganizationId)
            throw new UnauthorizedAccessException();
        var updated = current with { State = state };
        credentials[current.Id] = updated;
        return updated;
    }

    public void Assign(Member actor, Credential credential, Member target)
    {
        Require(actor, ManagedAction.ManageAssignments);
        var currentCredential = CurrentCredential(credential);
        var currentTarget = CurrentMember(target);
        if (currentCredential.OrganizationId != actor.OrganizationId ||
            currentTarget.OrganizationId != actor.OrganizationId ||
            currentTarget.State != MemberState.Active ||
            currentCredential.State != CredentialState.Active)
            throw new UnauthorizedAccessException();
        assignments.Add(new Assignment(currentCredential.Id, currentTarget.Id));
    }

    public void Unassign(Member actor, Credential credential, Member target)
    {
        Require(actor, ManagedAction.ManageAssignments);
        if (CurrentCredential(credential).OrganizationId != actor.OrganizationId ||
            CurrentMember(target).OrganizationId != actor.OrganizationId)
            throw new UnauthorizedAccessException();
        assignments.Remove(new Assignment(credential.Id, target.Id));
    }

    public bool CanUse(Member actor, Credential credential) =>
        OrganizationAuthorization.Can(CurrentMember(actor), ManagedAction.UseAssigned,
            credential.OrganizationId, CurrentCredential(credential), assignments);

    private void Require(Member actor, ManagedAction action)
    {
        if (!OrganizationAuthorization.Can(CurrentMember(actor), action, actor.OrganizationId))
            throw new UnauthorizedAccessException();
    }

    private Member CurrentMember(Member member) =>
        members.TryGetValue(member.Id, out var current) ? current : throw new UnauthorizedAccessException();

    private Credential CurrentCredential(Credential credential) =>
        credentials.TryGetValue(credential.Id, out var current) ? current : throw new UnauthorizedAccessException();

    private static string NormalizeUsername(string username)
    {
        var normalized = username.Trim().ToLowerInvariant();
        if (normalized.Length is < 3 or > 128 || normalized.Any(char.IsControl))
            throw new ArgumentException("Invalid username.");
        return normalized;
    }
}
