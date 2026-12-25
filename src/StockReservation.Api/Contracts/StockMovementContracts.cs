using StockReservation.Api.Domain;

namespace StockReservation.Api.Contracts;

public sealed record CreateStockMovementRequest(string? Type, int QuantityDelta, string? Note);

public sealed record StockMovementResponse(
    long Id,
    string SkuCode,
    string Type,
    int QuantityDelta,
    Guid? ReservationId,
    string? Note,
    DateTimeOffset CreatedAt)
{
    public static StockMovementResponse From(string skuCode, StockMovement movement) =>
        new(
            movement.Id,
            skuCode,
            movement.Type.ToString().ToUpperInvariant(),
            movement.QuantityDelta,
            movement.ReservationId,
            movement.Note,
            movement.CreatedAt);
}

public sealed record StockMovementCreatedResponse(StockMovementResponse Movement, StockLevelsResponse Stock);

public sealed record StockMovementPageResponse(IReadOnlyList<StockMovementResponse> Items, long? NextBefore);
