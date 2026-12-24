namespace StockReservation.Api.Domain;

/// <summary>The kind of change a stock movement makes to the on-hand quantity.</summary>
public enum MovementType
{
    Receipt,
    Issue,
    Adjustment,
}
