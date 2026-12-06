using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NT.QAMS.Domain.ObservationAudits;

namespace NT.QAMS.Infrastructure.Persistence.Configurations;

/// <summary>
/// EF mapping for an observation audit and its per-criterion lines. Tenant-first
/// composite key; the lines are an owned child with a shadow tenant column and a
/// composite ownership FK. FORCE RLS, the status domain and the count CHECK
/// constraints are added in the migration.
/// </summary>
public sealed class ObservationAuditConfiguration : IEntityTypeConfiguration<ObservationAudit>
{
    public void Configure(EntityTypeBuilder<ObservationAudit> builder)
    {
        builder.ToTable("observation_audit", "qams");
        builder.HasKey(a => new { a.TenantId, a.Id });

        builder.Property(a => a.AuditRef).HasMaxLength(ObservationAudit.MaxRefLength);
        builder.Property(a => a.ToolCode).HasMaxLength(50);
        builder.Property(a => a.Unit).HasMaxLength(ObservationAudit.MaxUnitLength);
        // Free text is unbounded in the database; the validators hold the length.
        builder.Property(a => a.Notes);
        builder.Property(a => a.VoidReason);
        builder.Property(a => a.Status).HasConversion<string>().HasMaxLength(20);

        builder.HasIndex(a => new { a.TenantId, a.AuditRef }).IsUnique()
            .HasDatabaseName("ux_observation_audit_tenant_id_audit_ref");
        builder.HasIndex(a => new { a.TenantId, a.ToolCode, a.ObservedOn });

        builder.OwnsMany(a => a.Lines, l =>
        {
            l.ToTable("observation_line", "qams");
            l.Property<Guid>("TenantId");
            l.WithOwner().HasForeignKey("TenantId", "observation_audit_id")
                .HasConstraintName("fk_observation_line_audit");
            l.HasKey("TenantId", "Id");
            l.Property(x => x.CriterionKey).HasMaxLength(50);
            // One line per criterion per audit — the aggregate guard (OBS-003) is first-line.
            l.HasIndex("TenantId", "observation_audit_id", nameof(ObservationLine.CriterionKey)).IsUnique()
                .HasDatabaseName("ux_observation_line_tenant_audit_criterion");
        });

        builder.Ignore(a => a.CompliancePercent);
        builder.Ignore(a => a.DomainEvents);
    }
}
