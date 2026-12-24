namespace StockReservation.Api.Domain;

/// <summary>One immutable ledger entry describing a change to the on-hand quantity.</summary>
public sealed class StockMovement
{
    public long Id { get; set; }

    public long SkuId { get; set; }

    public MovementType Type { get; set; }

    /// <summary>Signed change to the on-hand quantity. Never zero.</summary>
    public int QuantityDelta { get; set; }

    /// <summary>Set for the issue created by confirming a reservation.</summary>
    public Guid? ReservationId { get; set; }

    public string? Note { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
