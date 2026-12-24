namespace StockReservation.Api.Domain;

/// <summary>One sellable item variant, identified publicly by its code.</summary>
public sealed class Sku
{
    public long Id { get; set; }

    public required string Code { get; set; }

    public required string Name { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public StockLevel? StockLevel { get; set; }
}
