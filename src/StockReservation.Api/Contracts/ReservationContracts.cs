using StockReservation.Api.Domain;

namespace StockReservation.Api.Contracts;

public sealed record CreateReservationRequest(string? ChannelCode, string? SkuCode, int Quantity, int? TtlSeconds);

public sealed record ReservationResponse(
    Guid Id,
    string SkuCode,
    string ChannelCode,
    int Quantity,
    string Status,
    DateTimeOffset ExpiresAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ResolvedAt)
{
    public static ReservationResponse From(string skuCode, string channelCode, Reservation reservation) =>
        new(
            reservation.Id,
            skuCode,
            channelCode,
            reservation.Quantity,
            reservation.Status.ToString().ToUpperInvariant(),
            reservation.ExpiresAt,
            reservation.CreatedAt,
            reservation.ResolvedAt);
}
