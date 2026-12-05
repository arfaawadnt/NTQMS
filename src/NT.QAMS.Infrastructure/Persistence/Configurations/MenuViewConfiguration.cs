using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NT.QAMS.Domain.Navigation;

namespace NT.QAMS.Infrastructure.Persistence.Configurations;

/// <summary>
/// Control-plane table <c>saas.menu_view</c>. Not tenant-scoped, so it carries no
/// tenant column and no RLS, like <c>saas.tenant</c>. The arrangement is one
/// jsonb document: a view is always read and written whole.
/// </summary>
public sealed class MenuViewConfiguration : IEntityTypeConfiguration<MenuView>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public void Configure(EntityTypeBuilder<MenuView> builder)
    {
        builder.ToTable("menu_view", "saas");

        builder.HasKey(v => v.Id);

        builder.Property(v => v.Code).HasMaxLength(MenuView.MaxCodeLength);
        builder.HasIndex(v => v.Code).IsUnique().HasDatabaseName("ux_menu_view_code");

        builder.Property(v => v.Name).HasMaxLength(MenuView.MaxNameLength);

        builder.Property(v => v.Groups)
            .HasColumnName("definition")
            .HasColumnType("jsonb")
            .HasConversion(
                groups => JsonSerializer.Serialize(groups, Json),
                json => JsonSerializer.Deserialize<List<MenuViewGroup>>(json, Json) ?? new List<MenuViewGroup>(),
                new ValueComparer<IReadOnlyList<MenuViewGroup>>(
                    (left, right) => JsonSerializer.Serialize(left, Json) == JsonSerializer.Serialize(right, Json),
                    groups => JsonSerializer.Serialize(groups, Json).GetHashCode(),
                    groups => JsonSerializer.Deserialize<List<MenuViewGroup>>(JsonSerializer.Serialize(groups, Json), Json)!));

        builder.Ignore(v => v.DomainEvents);
    }
}
