using StockReservation.Api.Domain;

namespace StockReservation.Api.Contracts;

public sealed record CreateSkuRequest(string? Code, string? Name);

public sealed record StockLevelsResponse(int OnHand, int Reserved, int Available)
{
    public static StockLevelsResponse From(StockLevel level) =>
        new(level.OnHand, level.Reserved, level.Available);
}

public sealed record SkuResponse(string Code, string Name, DateTimeOffset CreatedAt, StockLevelsResponse Stock)
{
    public static SkuResponse From(Sku sku) =>
        new(sku.Code, sku.Name, sku.CreatedAt, StockLevelsResponse.From(sku.StockLevel!));
}
