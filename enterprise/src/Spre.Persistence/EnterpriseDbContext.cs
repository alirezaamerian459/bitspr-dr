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
            e.HasIndex(x => new { x.OrganizationId, x.RelyingPartyId });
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
    public int State { get; set; }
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
}
