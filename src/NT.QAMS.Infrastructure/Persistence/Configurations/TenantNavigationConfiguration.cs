using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NT.QAMS.Domain.Navigation;
using NT.QAMS.Domain.Tenancy;

namespace NT.QAMS.Infrastructure.Persistence.Configurations;

/// <summary>
/// Control-plane table <c>saas.tenant_navigation</c>: the menu view each client
/// is on, at most one row per client. Like <c>saas.menu_view</c> it is outside
/// RLS — the platform writes it and a client's users only read the menu resolved
/// from it. A view that clients are on cannot be deleted from under them.
/// </summary>
public sealed class TenantNavigationConfiguration : IEntityTypeConfiguration<TenantNavigation>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public void Configure(EntityTypeBuilder<TenantNavigation> builder)
    {
        builder.ToTable("tenant_navigation", "saas");

        builder.HasKey(n => n.Id);

        builder.Property(n => n.ClientId).HasColumnName("tenant_id");
        builder.HasIndex(n => n.ClientId).IsUnique().HasDatabaseName("ux_tenant_navigation_tenant_id");

        builder.HasOne<Tenant>().WithMany().HasForeignKey(n => n.ClientId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<MenuView>().WithMany().HasForeignKey(n => n.MenuViewId).OnDelete(DeleteBehavior.Restrict);

        // The client's own arrangement: one jsonb document, read and written whole.
        builder.Property(n => n.Customization)
            .HasColumnName("overrides")
            .HasColumnType("jsonb")
            .HasConversion(
                customization => customization == null ? null : JsonSerializer.Serialize(customization, Json),
                json => json == null ? null : JsonSerializer.Deserialize<MenuCustomization>(json, Json),
                new ValueComparer<MenuCustomization?>(
                    (left, right) => JsonSerializer.Serialize(left, Json) == JsonSerializer.Serialize(right, Json),
                    customization => JsonSerializer.Serialize(customization, Json).GetHashCode(),
                    customization => customization == null
                        ? null
                        : JsonSerializer.Deserialize<MenuCustomization>(JsonSerializer.Serialize(customization, Json), Json)));

        builder.Property(n => n.ChangeReason).HasMaxLength(MenuCustomizationRules.MaxReasonLength);

        builder.Ignore(n => n.DomainEvents);
    }
}
