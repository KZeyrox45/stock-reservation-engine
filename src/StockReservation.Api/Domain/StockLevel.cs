namespace StockReservation.Api.Domain;

/// <summary>Counters for one SKU. Created together with the SKU, with zero quantities.</summary>
public sealed class StockLevel
{
    public long SkuId { get; set; }

    public int OnHand { get; set; }

    public int Reserved { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public Sku Sku { get; set; } = null!;

    /// <summary>Quantity that can still be promised to a new reservation. Not stored in the database.</summary>
    public int Available => OnHand - Reserved;
}
