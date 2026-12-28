namespace StockReservation.Api.Domain;

/// <summary>A promise to hold a quantity of one SKU for a channel.</summary>
public sealed class Reservation
{
    public Guid Id { get; set; }

    public long SkuId { get; set; }

    public long ChannelId { get; set; }

    public int Quantity { get; set; }

    public ReservationStatus Status { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Null while the reservation is active; set when the status becomes final.</summary>
    public DateTimeOffset? ResolvedAt { get; set; }
}
