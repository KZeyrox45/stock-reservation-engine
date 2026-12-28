using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StockReservation.Api.Domain;

namespace StockReservation.Api.Data.Configurations;

public sealed class StockMovementConfiguration : IEntityTypeConfiguration<StockMovement>
{
    public void Configure(EntityTypeBuilder<StockMovement> builder)
    {
        builder.ToTable("stock_movements", t =>
        {
            t.HasCheckConstraint(
                "ck_stock_movements_type",
                "movement_type IN ('RECEIPT', 'ISSUE', 'ADJUSTMENT')");
            t.HasCheckConstraint("ck_stock_movements_delta_not_zero", "quantity_delta <> 0");
            t.HasCheckConstraint(
                "ck_stock_movements_delta_matches_type",
                "(movement_type = 'RECEIPT' AND quantity_delta > 0) " +
                "OR (movement_type = 'ISSUE' AND quantity_delta < 0) " +
                "OR movement_type = 'ADJUSTMENT'");
        });

        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        builder.Property(m => m.SkuId).HasColumnName("sku_id");

        // Stored as upper-case text (RECEIPT, ISSUE, ADJUSTMENT) to match the data model document.
        builder.Property(m => m.Type)
            .HasColumnName("movement_type")
            .HasConversion(
                value => value.ToString().ToUpperInvariant(),
                text => Enum.Parse<MovementType>(text, true))
            .IsRequired();

        builder.Property(m => m.QuantityDelta).HasColumnName("quantity_delta");

        builder.Property(m => m.ReservationId).HasColumnName("reservation_id");
        builder.Property(m => m.Note).HasColumnName("note");
        builder.Property(m => m.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");

        builder.HasIndex(m => new { m.SkuId, m.CreatedAt })
            .HasDatabaseName("ix_stock_movements_sku_id_created_at");

        builder.HasOne<Sku>()
            .WithMany()
            .HasForeignKey(m => m.SkuId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Reservation>()
            .WithMany()
            .HasForeignKey(m => m.ReservationId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
