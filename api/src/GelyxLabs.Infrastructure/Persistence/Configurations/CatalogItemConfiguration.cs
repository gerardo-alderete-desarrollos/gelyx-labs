using GelyxLabs.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GelyxLabs.Infrastructure.Persistence.Configurations;

public sealed class CatalogItemConfiguration : IEntityTypeConfiguration<CatalogItem>
{
    public void Configure(EntityTypeBuilder<CatalogItem> builder)
    {
        builder.ToTable("catalog_items");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Kind).HasMaxLength(20).IsRequired();
        builder.Property(item => item.Key).HasMaxLength(100).IsRequired();
        builder.Property(item => item.Name).HasMaxLength(200).IsRequired();
        builder.Property(item => item.Price).HasPrecision(12, 2);
        builder.Property(item => item.IsActive).IsRequired();
        builder.Property(item => item.SortOrder).IsRequired();
        builder.HasIndex(item => new { item.Kind, item.Key }).IsUnique();
        builder.HasIndex(item => new { item.Kind, item.SortOrder });
    }
}
