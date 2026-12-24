using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StockReservation.Api.Domain;

namespace StockReservation.Api.Data.Configurations;

public sealed class SkuConfiguration : IEntityTypeConfiguration<Sku>
{
    public void Configure(EntityTypeBuilder<Sku> builder)
    {
        builder.ToTable("skus");

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        builder.Property(s => s.Code).HasColumnName("code").IsRequired();
        builder.Property(s => s.Name).HasColumnName("name").IsRequired();
        builder.Property(s => s.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");

        builder.HasIndex(s => s.Code).IsUnique().HasDatabaseName("ux_skus_code");

        builder.HasOne(s => s.StockLevel)
            .WithOne(l => l.Sku)
            .HasForeignKey<StockLevel>(l => l.SkuId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
