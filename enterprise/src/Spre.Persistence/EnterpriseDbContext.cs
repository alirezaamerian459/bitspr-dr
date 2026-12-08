using Microsoft.EntityFrameworkCore;

namespace Spre.Persistence;

public sealed class EnterpriseDbContext(DbContextOptions<EnterpriseDbContext> options) : DbContext(options)
{
    public DbSet<OrganizationRow> Organizations => Set<OrganizationRow>();
    public DbSet<MemberRow> Members => Set<MemberRow>();
    public DbSet<CredentialRow> Credentials => Set<CredentialRow>();
    public DbSet<AssignmentRow> Assignments => Set<AssignmentRow>();
    public DbSet<AuditRow> Audit => Set<AuditRow>();
    public DbSet<SessionRow> Sessions => Set<SessionRow>();
    public DbSet<MfaRow> Mfa => Set<MfaRow>();
    public DbSet<LoginChallengeRow> LoginChallenges => Set<LoginChallengeRow>();
    public DbSet<RecoveryCodeRow> RecoveryCodes => Set<RecoveryCodeRow>();
    public DbSet<DeviceRow> Devices => Set<DeviceRow>();
    public DbSet<DeviceCeremonyRow> DeviceCeremonies => Set<DeviceCeremonyRow>();
    public DbSet<RelyingPartyRuleRow> RelyingPartyRules => Set<RelyingPartyRuleRow>();
    public DbSet<MemberPermissionRow> MemberPermissions => Set<MemberPermissionRow>();
    public DbSet<ProtectedPasskeyRow> ProtectedPasskeys => Set<ProtectedPasskeyRow>();
    public DbSet<ManagedOperationRow> ManagedOperations => Set<ManagedOperationRow>();
    public DbSet<ExternalVaultBindingRow> ExternalVaultBindings => Set<ExternalVaultBindingRow>();
    public DbSet<ExternalVaultCopyBindingRow> ExternalVaultCopyBindings => Set<ExternalVaultCopyBindingRow>();
    public DbSet<CredentialTransferRow> CredentialTransfers => Set<CredentialTransferRow>();
    public DbSet<CredentialTransferItemRow> CredentialTransferItems => Set<CredentialTransferItemRow>();
    public DbSet<BitwardenAccountBindingRow> BitwardenAccountBindings => Set<BitwardenAccountBindingRow>();
    public DbSet<NativeTransferAuthorizationRow> NativeTransferAuthorizations => Set<NativeTransferAuthorizationRow>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<OrganizationRow>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(160).IsRequired();
        });
        model.Entity<MemberRow>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasAlternateKey(x => new { x.OrganizationId, x.Id });
            e.Property(x => x.Username).HasMaxLength(128).IsRequired();
            e.Property(x => x.PasswordHash).IsRequired();
            e.HasIndex(x => new { x.OrganizationId, x.Username }).IsUnique();
            e.HasOne<OrganizationRow>().WithMany().HasForeignKey(x => x.OrganizationId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<CredentialRow>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasAlternateKey(x => new { x.OrganizationId, x.Id });
            e.Property(x => x.RelyingPartyId).HasMaxLength(253).IsRequired();
            e.Property(x => x.AccountLabel).HasMaxLength(320).IsRequired();
            e.Property(x => x.WebAuthnCredentialId).HasMaxLength(512);
            e.HasIndex(x => new { x.OrganizationId, x.RelyingPartyId });
            e.HasIndex(x => new { x.OrganizationId, x.WebAuthnCredentialId }).IsUnique();
            e.HasOne<OrganizationRow>().WithMany().HasForeignKey(x => x.OrganizationId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<MemberRow>().WithMany()
                .HasForeignKey(x => new { x.OrganizationId, x.CreatorId })
                .HasPrincipalKey(x => new { x.OrganizationId, x.Id })
                .OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<AssignmentRow>(e =>
        {
            e.HasKey(x => new { x.OrganizationId, x.CredentialId, x.MemberId });
            e.HasOne<CredentialRow>().WithMany()
                .HasForeignKey(x => new { x.OrganizationId, x.CredentialId })
                .HasPrincipalKey(x => new { x.OrganizationId, x.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<MemberRow>().WithMany()
                .HasForeignKey(x => new { x.OrganizationId, x.MemberId })
                .HasPrincipalKey(x => new { x.OrganizationId, x.Id })
                .OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<AuditRow>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Action).HasMaxLength(80).IsRequired();
            e.Property(x => x.Result).HasMaxLength(32).IsRequired();
            e.Property(x => x.OccurredAtUtc).HasConversion(value => value.ToUnixTimeMilliseconds(), value => DateTimeOffset.FromUnixTimeMilliseconds(value));
            e.HasIndex(x => new { x.OrganizationId, x.OccurredAtUtc });
            e.HasOne<OrganizationRow>().WithMany().HasForeignKey(x => x.OrganizationId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<SessionRow>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.TokenHash).HasMaxLength(64).IsRequired();
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasIndex(x => new { x.MemberId, x.ExpiresAtUnixSeconds });
            e.HasOne<MemberRow>().WithMany().HasForeignKey(x => new { x.OrganizationId, x.MemberId })
                .HasPrincipalKey(x => new { x.OrganizationId, x.Id })
                .OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<MfaRow>(e =>
        {
            e.HasKey(x => x.MemberId);
            e.Property(x => x.ProtectedSecret).IsRequired();
            e.Property(x => x.LastUsedStep).IsConcurrencyToken();
            e.Property(x => x.FailedAttempts).IsConcurrencyToken();
            e.HasOne<MemberRow>().WithMany().HasForeignKey(x => new { x.OrganizationId, x.MemberId })
                .HasPrincipalKey(x => new { x.OrganizationId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<LoginChallengeRow>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.Property(x => x.TokenHash).HasMaxLength(64).IsRequired();
            e.Property(x => x.WebAuthnOptionsJson).IsRequired(false);
            e.HasOne<MemberRow>().WithMany().HasForeignKey(x => new { x.OrganizationId, x.MemberId })
                .HasPrincipalKey(x => new { x.OrganizationId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<RecoveryCodeRow>(e =>
        {
            e.HasKey(x => new { x.MemberId, x.CodeHash });
            e.Property(x => x.CodeHash).HasMaxLength(64).IsRequired();
            e.HasOne<MemberRow>().WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<DeviceRow>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasAlternateKey(x => new { x.OrganizationId, x.MemberId, x.Id });
            e.HasIndex(x => x.CredentialId).IsUnique();
            e.Property(x => x.Name).HasMaxLength(80).IsRequired();
            e.Property(x => x.CredentialId).IsRequired();
            e.Property(x => x.PublicKey).IsRequired();
            e.Property(x => x.SignCount).IsConcurrencyToken();
            e.HasOne<MemberRow>().WithMany().HasForeignKey(x => new { x.OrganizationId, x.MemberId })
                .HasPrincipalKey(x => new { x.OrganizationId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<DeviceCeremonyRow>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.OptionsJson).IsRequired();
            e.HasOne<MemberRow>().WithMany().HasForeignKey(x => new { x.OrganizationId, x.MemberId })
                .HasPrincipalKey(x => new { x.OrganizationId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<SessionRow>().HasOne<DeviceRow>().WithMany()
            .HasForeignKey(x => new { x.OrganizationId, x.MemberId, x.DeviceId })
            .HasPrincipalKey(x => new { x.OrganizationId, x.MemberId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        model.Entity<RelyingPartyRuleRow>(e =>
        {
            e.HasKey(x => new { x.OrganizationId, x.RelyingPartyId, x.Origin });
            e.HasOne<OrganizationRow>().WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<MemberPermissionRow>(e =>
        {
            e.HasKey(x => x.MemberId);
            e.HasOne<MemberRow>().WithMany().HasForeignKey(x => new { x.OrganizationId, x.MemberId })
                .HasPrincipalKey(x => new { x.OrganizationId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<ProtectedPasskeyRow>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.WebAuthnCredentialId).IsUnique();
            e.HasOne<CredentialRow>().WithMany().HasForeignKey(x => new { x.OrganizationId, x.Id })
                .HasPrincipalKey(x => new { x.OrganizationId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<ManagedOperationRow>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasOne<MemberRow>().WithMany().HasForeignKey(x => new { x.OrganizationId, x.MemberId })
                .HasPrincipalKey(x => new { x.OrganizationId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<DeviceRow>().WithMany().HasForeignKey(x => new { x.OrganizationId, x.MemberId, x.DeviceId })
                .HasPrincipalKey(x => new { x.OrganizationId, x.MemberId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<ExternalVaultBindingRow>(e =>
        {
            e.HasKey(x => x.CredentialId);
            e.Property(x => x.ProviderOrigin).HasMaxLength(512).IsRequired();
            e.Property(x => x.BitwardenOrganizationId).HasMaxLength(128).IsRequired();
            e.Property(x => x.BitwardenCollectionId).HasMaxLength(128).IsRequired();
            e.Property(x => x.BitwardenCipherId).HasMaxLength(128).IsRequired();
            e.Property(x => x.LastErrorCode).HasMaxLength(80);
            e.HasIndex(x => new { x.OrganizationId, x.BitwardenOrganizationId, x.BitwardenCipherId }).IsUnique();
            e.HasOne<CredentialRow>().WithMany()
                .HasForeignKey(x => new { x.OrganizationId, x.CredentialId })
                .HasPrincipalKey(x => new { x.OrganizationId, x.Id })
                .OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<ExternalVaultCopyBindingRow>(e =>
        {
            e.HasKey(x => new { x.OrganizationId, x.CredentialId, x.MemberId });
            e.Property(x => x.ProviderOrigin).HasMaxLength(512).IsRequired();
            e.Property(x => x.BitwardenOrganizationId).HasMaxLength(128).IsRequired();
            e.Property(x => x.BitwardenCollectionId).HasMaxLength(128).IsRequired();
            e.Property(x => x.BitwardenCipherId).HasMaxLength(128).IsRequired();
            e.Property(x => x.LastErrorCode).HasMaxLength(80);
            e.HasIndex(x => new { x.OrganizationId, x.MemberId, x.State });
            e.HasOne<CredentialRow>().WithMany()
                .HasForeignKey(x => new { x.OrganizationId, x.CredentialId })
                .HasPrincipalKey(x => new { x.OrganizationId, x.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<MemberRow>().WithMany()
                .HasForeignKey(x => new { x.OrganizationId, x.MemberId })
                .HasPrincipalKey(x => new { x.OrganizationId, x.Id })
                .OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<CredentialTransferRow>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.LastErrorCode).HasMaxLength(80);
            e.HasIndex(x => new { x.OrganizationId, x.State, x.CreatedAtUnixSeconds });
            e.HasOne<OrganizationRow>().WithMany().HasForeignKey(x => x.OrganizationId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<CredentialTransferItemRow>(e =>
        {
            e.HasKey(x => new { x.TransferId, x.CredentialId, x.DestinationMemberId });
            e.Property(x => x.LastErrorCode).HasMaxLength(80);
            e.HasIndex(x => new { x.OrganizationId, x.CredentialId, x.DestinationMemberId, x.State });
            e.HasOne<CredentialTransferRow>().WithMany()
                .HasForeignKey(x => x.TransferId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne<CredentialRow>().WithMany()
                .HasForeignKey(x => new { x.OrganizationId, x.CredentialId })
                .HasPrincipalKey(x => new { x.OrganizationId, x.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<MemberRow>().WithMany()
                .HasForeignKey(x => new { x.OrganizationId, x.DestinationMemberId })
                .HasPrincipalKey(x => new { x.OrganizationId, x.Id })
                .OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<BitwardenAccountBindingRow>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.BitwardenUserId).HasMaxLength(128).IsRequired();
            e.Property(x => x.AccountEmail).HasMaxLength(320).IsRequired();
            e.HasIndex(x => new { x.OrganizationId, x.MemberId }).IsUnique();
            e.HasIndex(x => new { x.OrganizationId, x.BitwardenUserId }).IsUnique();
            e.HasOne<MemberRow>().WithMany().HasForeignKey(x => new { x.OrganizationId, x.MemberId })
                .HasPrincipalKey(x => new { x.OrganizationId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<NativeTransferAuthorizationRow>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.TokenHash).HasMaxLength(64).IsRequired();
            e.Property(x => x.SourceBitwardenUserId).HasMaxLength(128).IsRequired();
            e.Property(x => x.DestinationBitwardenUserId).HasMaxLength(128).IsRequired();
            e.Property(x => x.SourceCipherId).HasMaxLength(128).IsRequired();
            e.Property(x => x.ProviderCredentialId).HasMaxLength(512);
            e.Property(x => x.RelyingPartyId).HasMaxLength(253).IsRequired();
            e.Property(x => x.DestinationCollectionIdsJson).HasMaxLength(8192).IsRequired();
            e.Property(x => x.DestinationCipherId).HasMaxLength(128);
            e.Property(x => x.CopyOutcome).HasMaxLength(32);
            e.Property(x => x.LastErrorCode).HasMaxLength(80);
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasIndex(x => new { x.OrganizationId, x.CredentialId });
            e.HasIndex(x => x.TransferId);
            e.HasIndex(x => new { x.OrganizationId, x.TransferId, x.State });
            e.HasOne<CredentialTransferRow>().WithMany().HasForeignKey(x => x.TransferId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne<CredentialRow>().WithMany().HasForeignKey(x => new { x.OrganizationId, x.CredentialId })
                .HasPrincipalKey(x => new { x.OrganizationId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        });
    }
}

public sealed class OrganizationRow
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
}

public sealed class MemberRow
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public required string Username { get; set; }
    public required string PasswordHash { get; set; }
    public int Role { get; set; }
    public int State { get; set; }
    public bool MustChangePassword { get; set; }
    public DateTimeOffset? TemporaryPasswordExpiresUtc { get; set; }
}

public sealed class CredentialRow
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid CreatorId { get; set; }
    public required string RelyingPartyId { get; set; }
    public required string AccountLabel { get; set; }
    /// <summary>Public WebAuthn credential identifier observed from native Bitwarden.</summary>
    public string? WebAuthnCredentialId { get; set; }
    public int State { get; set; }
    /// <summary>
    /// Places this metadata record in the company public vault. This grants
    /// active employees a metadata/authorization view; it never moves or
    /// copies the native Bitwarden private key.
    /// </summary>
    public bool IsPublic { get; set; }
    public long? DeletionRequestedAtUnixSeconds { get; set; }
}

/// <summary>
/// Opaque references to a native Bitwarden organization cipher. No encrypted
/// cipher payload, vault key or provider private key is stored by SPR.
/// </summary>
public sealed class ExternalVaultBindingRow
{
    public Guid CredentialId { get; set; }
    public Guid OrganizationId { get; set; }
    public required string ProviderOrigin { get; set; }
    public required string BitwardenOrganizationId { get; set; }
    public required string BitwardenCollectionId { get; set; }
    public required string BitwardenCipherId { get; set; }
    public int State { get; set; }
    public long LastObservedAtUnixSeconds { get; set; }
    public string? LastErrorCode { get; set; }
}

/// <summary>
/// Per-employee observation of an encrypted native Bitwarden organization
/// cipher. These are opaque identifiers only; no vault payload, key or private
/// WebAuthn material is stored by SPR.
/// </summary>
public sealed class ExternalVaultCopyBindingRow
{
    public Guid OrganizationId { get; set; }
    public Guid CredentialId { get; set; }
    public Guid MemberId { get; set; }
    public required string ProviderOrigin { get; set; }
    public required string BitwardenOrganizationId { get; set; }
    public required string BitwardenCollectionId { get; set; }
    public required string BitwardenCipherId { get; set; }
    public int State { get; set; }
    public long LastObservedAtUnixSeconds { get; set; }
    public string? LastErrorCode { get; set; }
}

/// <summary>Server-side coordination record for an owner-authorized native copy.</summary>
public sealed class CredentialTransferRow
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid InitiatedByMemberId { get; set; }
    public Guid? SourceMemberId { get; set; }
    public Guid? DestinationMemberId { get; set; }
    public int Kind { get; set; }
    public int State { get; set; }
    public int RequestedCount { get; set; }
    public int VerifiedCount { get; set; }
    public long CreatedAtUnixSeconds { get; set; }
    public long? CompletedAtUnixSeconds { get; set; }
    public string? LastErrorCode { get; set; }
}

public sealed class CredentialTransferItemRow
{
    public Guid TransferId { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid CredentialId { get; set; }
    public Guid DestinationMemberId { get; set; }
    public int State { get; set; }
    public long? VerifiedAtUnixSeconds { get; set; }
    public string? LastErrorCode { get; set; }
}

/// <summary>
/// Explicit, administrator-reviewable mapping between an SPR member and one native Bitwarden
/// account. Only opaque account identity and display metadata are stored; no password, key or
/// unlocked session is stored.
/// </summary>
public sealed class BitwardenAccountBindingRow
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid MemberId { get; set; }
    public required string BitwardenUserId { get; set; }
    public required string AccountEmail { get; set; }
    public int State { get; set; }
    public long CreatedAtUnixSeconds { get; set; }
    public long LastSeenAtUnixSeconds { get; set; }
    public Guid? ApprovedByMemberId { get; set; }
    public long? ApprovedAtUnixSeconds { get; set; }
    public long? RevokedAtUnixSeconds { get; set; }
}

/// <summary>
/// Hashed, one-time authorization for a native client-side credential copy. The bearer token is
/// returned only to the already authorized extension and is never stored in plaintext.
/// </summary>
public sealed class NativeTransferAuthorizationRow
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid TransferId { get; set; }
    public Guid CredentialId { get; set; }
    public Guid SourceMemberId { get; set; }
    public Guid DestinationMemberId { get; set; }
    public required string SourceBitwardenUserId { get; set; }
    public required string DestinationBitwardenUserId { get; set; }
    public required string SourceCipherId { get; set; }
    public string? ProviderCredentialId { get; set; }
    public required string RelyingPartyId { get; set; }
    public string? DestinationOrganizationId { get; set; }
    public required string DestinationCollectionIdsJson { get; set; }
    public string? DestinationCipherId { get; set; }
    public string? CopyOutcome { get; set; }
    public required string TokenHash { get; set; }
    public int State { get; set; }
    public long IssuedAtUnixSeconds { get; set; }
    public long ExpiresAtUnixSeconds { get; set; }
    public long? ConsumedAtUnixSeconds { get; set; }
    public long? CompletedAtUnixSeconds { get; set; }
    public string? LastErrorCode { get; set; }
}

public sealed class AssignmentRow
{
    public Guid OrganizationId { get; set; }
    public Guid CredentialId { get; set; }
    public Guid MemberId { get; set; }
}

public sealed class AuditRow
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid ActorId { get; set; }
    public Guid TargetId { get; set; }
    public required string Action { get; set; }
    public required string Result { get; set; }
    public DateTimeOffset OccurredAtUtc { get; set; }
}

public sealed class SessionRow
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid MemberId { get; set; }
    public required string TokenHash { get; set; }
    public long ExpiresAtUnixSeconds { get; set; }
    public long? RevokedAtUnixSeconds { get; set; }
    public bool MfaVerified { get; set; }
    public Guid? DeviceId { get; set; }
}

public sealed class MfaRow
{
    public Guid MemberId { get; set; }
    public Guid OrganizationId { get; set; }
    public required string ProtectedSecret { get; set; }
    public bool Enabled { get; set; }
    public long SetupExpiresAtUnixSeconds { get; set; }
    public long LastUsedStep { get; set; } = -1;
    public int FailedAttempts { get; set; }
    public long LockedUntilUnixSeconds { get; set; }
}

public sealed class LoginChallengeRow
{
    public Guid Id { get; set; }
    public Guid MemberId { get; set; }
    public Guid OrganizationId { get; set; }
    public required string TokenHash { get; set; }
    public bool Enrollment { get; set; }
    public int Attempts { get; set; }
    public long ExpiresAtUnixSeconds { get; set; }
    public bool Used { get; set; }
    /// <summary>True when this ticket is for a native WebAuthn login/enrollment rather than TOTP.</summary>
    public bool WebAuthn { get; set; }
    public string? WebAuthnOptionsJson { get; set; }
}

public sealed class RecoveryCodeRow
{
    public Guid MemberId { get; set; }
    public required string CodeHash { get; set; }
}

public sealed class DeviceRow
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid MemberId { get; set; }
    public required string Name { get; set; }
    public required string CredentialId { get; set; }
    public required byte[] PublicKey { get; set; }
    public long SignCount { get; set; }
    public bool BackupEligible { get; set; }
    public int State { get; set; } // 0 pending, 1 approved, 2 revoked
    public long CreatedAtUnixSeconds { get; set; }
}

public sealed class DeviceCeremonyRow
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid MemberId { get; set; }
    public Guid? DeviceId { get; set; }
    public Guid? SessionId { get; set; }
    public required string Name { get; set; }
    public required string OptionsJson { get; set; }
    public bool Registration { get; set; }
    public bool Used { get; set; }
    public long ExpiresAtUnixSeconds { get; set; }
}

public sealed class RelyingPartyRuleRow
{
    public Guid OrganizationId { get; set; }
    public required string RelyingPartyId { get; set; }
    public required string Origin { get; set; }
}
public sealed class MemberPermissionRow
{
    public Guid MemberId { get; set; }
    public Guid OrganizationId { get; set; }
    public bool CanRegister { get; set; } = true;
    public bool CanUse { get; set; } = true;
}
public sealed class ProtectedPasskeyRow
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public required string WebAuthnCredentialId { get; set; }
    public required byte[] PublicKey { get; set; }
    public required string ProtectedPrivateKey { get; set; }
    public required byte[] UserHandle { get; set; }
    public required string UserName { get; set; }
}
public sealed class ManagedOperationRow
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid MemberId { get; set; }
    public Guid SessionId { get; set; }
    public Guid DeviceId { get; set; }
    public Guid? CredentialId { get; set; }
    public bool Registration { get; set; }
    public required string RelyingPartyId { get; set; }
    public required string Origin { get; set; }
    public required string AccountLabel { get; set; }
    public required string ProtectedPayload { get; set; }
    public required string DeviceOptionsJson { get; set; }
    public long ExpiresAtUnixSeconds { get; set; }
    public bool Used { get; set; }
}
