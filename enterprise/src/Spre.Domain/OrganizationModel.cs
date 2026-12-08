namespace Spre.Domain;

public enum MemberRole { Employee, Administrator }
public enum MemberState { Invited, Active, Suspended, Removed }
public enum CredentialState { Pending, Active, Disabled, Quarantined, PendingDeletion, Deleted }
/// <summary>
/// Non-secret observation state for a native Bitwarden organization cipher.
/// This is deliberately not a provider-revocation state: SPR cannot remove a
/// passkey from Microsoft/PlayStation or erase an employee's offline cache.
/// </summary>
public enum ExternalVaultBindingState { Pending, Observed, Stale, Revoked, Failed }
/// <summary>State of an explicitly enrolled Bitwarden account identity.</summary>
public enum BitwardenAccountBindingState { Pending, Approved, Revoked }
/// <summary>Safe coordination states for a native Bitwarden export/import copy.</summary>
public enum CredentialTransferKind { IndividualCopy, SelectedCopy, FullVaultCopy, PublicVaultCopy }
public enum CredentialTransferState { AwaitingImport, PartiallyVerified, Verified, Cancelled, Failed }
public enum CredentialTransferItemState { Pending, Verified, Failed, Skipped }
/// <summary>One-time native copy authorization lifecycle.</summary>
public enum NativeTransferAuthorizationState { Issued, Consumed, Completed, Failed, Expired }
public enum ManagedAction { ViewAssigned, UseAssigned, Register, ViewOrganization, ManageMembers, ManageAssignments, ManageCredentials }

public sealed record Member(Guid Id, Guid OrganizationId, string Username, MemberRole Role, MemberState State);
public sealed record Credential(Guid Id, Guid OrganizationId, Guid CreatorId, string RelyingPartyId, string AccountLabel, CredentialState State);
public sealed record Assignment(Guid CredentialId, Guid MemberId);

public static class OrganizationAuthorization
{
    public static bool Can(
        Member? actor,
        ManagedAction action,
        Guid organizationId,
        Credential? credential = null,
        IReadOnlyCollection<Assignment>? assignments = null)
    {
        if (actor is null || actor.State != MemberState.Active || actor.OrganizationId != organizationId)
            return false;
        if (credential is not null && credential.OrganizationId != organizationId)
            return false;
        if (action == ManagedAction.UseAssigned && credential?.State != CredentialState.Active)
            return false;

        if (actor.Role == MemberRole.Administrator)
            return true;

        if (action == ManagedAction.Register)
            return true;
        if (action is not (ManagedAction.ViewAssigned or ManagedAction.UseAssigned))
            return false;
        if (credential is null || credential.State != CredentialState.Active)
            return false;
        return assignments?.Any(a => a.CredentialId == credential.Id && a.MemberId == actor.Id) == true;
    }
}
