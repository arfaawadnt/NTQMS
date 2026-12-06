using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NT.QAMS.Domain.Improvement;
using NT.QAMS.Domain.Registers;

namespace NT.QAMS.Infrastructure.Persistence.Configurations;

/// <summary>
/// Control-plane table <c>saas.register_definition</c>: one row per version of a
/// shipped register. Not tenant-scoped, so it carries no tenant column and no
/// RLS, like <c>saas.menu_view</c>. The description is one jsonb document.
/// </summary>
public sealed class RegisterDefinitionConfiguration : IEntityTypeConfiguration<RegisterDefinition>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public void Configure(EntityTypeBuilder<RegisterDefinition> builder)
    {
        builder.ToTable("register_definition", "saas");

        builder.HasKey(d => d.Id);

        builder.Property(d => d.Code).HasMaxLength(RegisterDefinition.MaxCodeLength);
        builder.HasIndex(d => new { d.Code, d.Version }).IsUnique()
            .HasDatabaseName("ux_register_definition_code_version");

        builder.Property(d => d.Spec)
            .HasColumnName("definition")
            .HasColumnType("jsonb")
            .HasConversion(
                spec => JsonSerializer.Serialize(spec, Json),
                json => JsonSerializer.Deserialize<RegisterSpec>(json, Json)!,
                new ValueComparer<RegisterSpec>(
                    (left, right) => JsonSerializer.Serialize(left, Json) == JsonSerializer.Serialize(right, Json),
                    spec => JsonSerializer.Serialize(spec, Json).GetHashCode(),
                    spec => JsonSerializer.Deserialize<RegisterSpec>(JsonSerializer.Serialize(spec, Json), Json)!));

        builder.Ignore(d => d.FirstStage);
        builder.Ignore(d => d.FinalStage);
        builder.Ignore(d => d.DomainEvents);
    }
}

/// <summary>
/// EF mapping for a register record. Tenant-first composite key, the field values
/// as one jsonb document, and an owned stage-history child with a shadow tenant
/// column and composite ownership FK. FORCE RLS, the status and source CHECK
/// constraints and the frozen-record trigger are added in the migrations.
/// </summary>
public sealed class RegisterRecordConfiguration : IEntityTypeConfiguration<RegisterRecord>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public void Configure(EntityTypeBuilder<RegisterRecord> builder)
    {
        builder.ToTable("register_record", "qams");
        builder.HasKey(r => new { r.TenantId, r.Id });

        // The definition is a control-plane row with no tenant, so this is a plain FK.
        builder.HasOne<RegisterDefinition>().WithMany().HasForeignKey(r => r.DefinitionId).OnDelete(DeleteBehavior.Restrict);

        builder.Property(r => r.RegisterCode).HasMaxLength(RegisterDefinition.MaxCodeLength);
        builder.Property(r => r.RecordRef).HasMaxLength(RegisterRecord.MaxRefLength);
        builder.Property(r => r.Title).HasMaxLength(RegisterRecord.MaxTitleLength);
        builder.Property(r => r.StageKey).HasMaxLength(RegisterDefinition.MaxCodeLength);
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(r => r.VoidReason);
        builder.Property(r => r.LinkedNcRef).HasMaxLength(RegisterRecord.MaxRefLength);

        // The source is one of several kinds of record, so it cannot be a foreign key: the
        // create handler checks it exists for this client, and the record keeps its label.
        builder.Property(r => r.SourceKind).HasConversion<string>().HasMaxLength(30);
        builder.Property(r => r.SourceRef).HasMaxLength(RegisterRecord.MaxSourceRefLength);
        builder.HasIndex(r => new { r.TenantId, r.SourceKind, r.SourceId })
            .HasDatabaseName("ix_register_record_tenant_source");

        // Tenant-composite: a record can only point at a nonconformance of its own client.
        builder.HasOne<Nonconformance>().WithMany()
            .HasForeignKey(r => new { r.TenantId, r.LinkedNcId })
            .HasPrincipalKey(n => new { n.TenantId, n.Id })
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_register_record_linked_nonconformance");

        builder.Property(r => r.Values)
            .HasColumnName("field_values")
            .HasColumnType("jsonb")
            .HasConversion(
                values => JsonSerializer.Serialize(values, Json),
                json => JsonSerializer.Deserialize<Dictionary<string, string>>(json, Json) ?? new Dictionary<string, string>(),
                new ValueComparer<IReadOnlyDictionary<string, string>>(
                    (left, right) => JsonSerializer.Serialize(left, Json) == JsonSerializer.Serialize(right, Json),
                    values => JsonSerializer.Serialize(values, Json).GetHashCode(),
                    values => JsonSerializer.Deserialize<Dictionary<string, string>>(JsonSerializer.Serialize(values, Json), Json)!));

        builder.HasIndex(r => new { r.TenantId, r.RecordRef }).IsUnique()
            .HasDatabaseName("ux_register_record_tenant_id_record_ref");
        builder.HasIndex(r => new { r.TenantId, r.RegisterCode, r.Status });

        builder.OwnsMany(r => r.History, h =>
        {
            h.ToTable("register_stage_change", "qams");
            h.Property<Guid>("TenantId");
            // Pinned: the EF-default name is truncated mid-word at the 62-character limit.
            h.WithOwner().HasForeignKey("TenantId", "register_record_id")
                .HasConstraintName("fk_register_stage_change_record");
            h.HasKey("TenantId", "Id");
            h.Property(x => x.FromStage).HasMaxLength(RegisterDefinition.MaxCodeLength);
            h.Property(x => x.ToStage).HasMaxLength(RegisterDefinition.MaxCodeLength);
            h.Property(x => x.Comment);
        });

        builder.OwnsMany(r => r.Evidence, e =>
        {
            e.ToTable("register_evidence", "qams");
            e.Property<Guid>("TenantId");
            e.WithOwner().HasForeignKey("TenantId", "register_record_id")
                .HasConstraintName("fk_register_evidence_record");
            e.HasKey("TenantId", "Id");
            e.Property(x => x.FileName).HasMaxLength(RegisterRecord.MaxFileNameLength);
            // One row per file per record — the aggregate guard (REG-043) is first-line.
            e.HasIndex("TenantId", "register_record_id", nameof(RegisterEvidence.FileId)).IsUnique()
                .HasDatabaseName("ux_register_evidence_tenant_record_file");
        });

        builder.Ignore(r => r.DomainEvents);
    }
}
