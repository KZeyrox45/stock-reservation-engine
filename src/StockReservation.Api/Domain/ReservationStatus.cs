namespace StockReservation.Api.Domain;

/// <summary>Lifecycle state of a reservation. Only <see cref="Active"/> can change; the other states are final.</summary>
public enum ReservationStatus
{
    Active,
    Confirmed,
    Cancelled,
    Expired,
}
