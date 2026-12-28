using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StockReservation.Api.Domain;

namespace StockReservation.Api.Data.Configurations;

public sealed class ChannelConfiguration : IEntityTypeConfiguration<Channel>
{
    public void Configure(EntityTypeBuilder<Channel> builder)
    {
        builder.ToTable("channels");

        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        builder.Property(c => c.Code).HasColumnName("code").IsRequired();
        builder.Property(c => c.Name).HasColumnName("name").IsRequired();

        builder.HasIndex(c => c.Code).IsUnique().HasDatabaseName("ux_channels_code");
    }
}
