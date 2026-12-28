namespace StockReservation.Api.Domain;

/// <summary>A source of reservations, for example a marketplace or a live-stream shop.</summary>
public sealed class Channel
{
    public long Id { get; set; }

    public required string Code { get; set; }

    public required string Name { get; set; }
}
