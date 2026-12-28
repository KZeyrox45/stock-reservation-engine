using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StockReservation.Api.Domain;

namespace StockReservation.Api.Data.Configurations;

public sealed class ReservationConfiguration : IEntityTypeConfiguration<Reservation>
{
    public void Configure(EntityTypeBuilder<Reservation> builder)
    {
        builder.ToTable("reservations", t =>
        {
            t.HasCheckConstraint("ck_reservations_quantity_positive", "quantity > 0");
            t.HasCheckConstraint(
                "ck_reservations_status",
                "status IN ('ACTIVE', 'CONFIRMED', 'CANCELLED', 'EXPIRED')");
            t.HasCheckConstraint(
                "ck_reservations_resolved_matches_status",
                "(status = 'ACTIVE') = (resolved_at IS NULL)");
        });

        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
        builder.Property(r => r.SkuId).HasColumnName("sku_id");
        builder.Property(r => r.ChannelId).HasColumnName("channel_id");
        builder.Property(r => r.Quantity).HasColumnName("quantity");

        // Stored as upper-case text (ACTIVE, CONFIRMED, CANCELLED, EXPIRED) to match the data model document.
        builder.Property(r => r.Status)
            .HasColumnName("status")
            .HasConversion(
                value => value.ToString().ToUpperInvariant(),
                text => Enum.Parse<ReservationStatus>(text, true))
            .IsRequired();

        builder.Property(r => r.ExpiresAt).HasColumnName("expires_at");
        builder.Property(r => r.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
        builder.Property(r => r.ResolvedAt).HasColumnName("resolved_at");

        // Partial indexes: only active reservations are ever scanned by the expiry job and the consistency checks.
        builder.HasIndex(r => r.ExpiresAt)
            .HasFilter("status = 'ACTIVE'")
            .HasDatabaseName("ix_reservations_active_expiry");
        builder.HasIndex(r => r.SkuId)
            .HasFilter("status = 'ACTIVE'")
            .HasDatabaseName("ix_reservations_active_sku");

        builder.HasOne<Sku>()
            .WithMany()
            .HasForeignKey(r => r.SkuId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Channel>()
            .WithMany()
            .HasForeignKey(r => r.ChannelId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
