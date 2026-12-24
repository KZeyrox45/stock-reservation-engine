using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StockReservation.Api.Domain;

namespace StockReservation.Api.Data.Configurations;

public sealed class StockLevelConfiguration : IEntityTypeConfiguration<StockLevel>
{
    public void Configure(EntityTypeBuilder<StockLevel> builder)
    {
        builder.ToTable("stock_levels", t =>
        {
            t.HasCheckConstraint("ck_stock_levels_on_hand_non_negative", "on_hand >= 0");
            t.HasCheckConstraint("ck_stock_levels_reserved_non_negative", "reserved >= 0");
            // Defence in depth: available stock can never be negative, even if application code has a bug.
            t.HasCheckConstraint("ck_stock_levels_reserved_within_on_hand", "reserved <= on_hand");
        });

        builder.HasKey(l => l.SkuId);
        builder.Property(l => l.SkuId).HasColumnName("sku_id").ValueGeneratedNever();
        builder.Property(l => l.OnHand).HasColumnName("on_hand");
        builder.Property(l => l.Reserved).HasColumnName("reserved").HasDefaultValue(0);
        builder.Property(l => l.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("now()");
    }
}
