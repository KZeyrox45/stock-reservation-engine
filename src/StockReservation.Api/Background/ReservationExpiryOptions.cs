using System.ComponentModel.DataAnnotations;

namespace StockReservation.Api.Background;

/// <summary>Settings of the background job that expires reservations (configuration section "ReservationExpiry").</summary>
public sealed class ReservationExpiryOptions
{
    public const string SectionName = "ReservationExpiry";

    /// <summary>Seconds between two runs of the job.</summary>
    [Range(1, 3600)]
    public int IntervalSeconds { get; set; } = 5;

    /// <summary>Maximum number of reservations expired in one transaction.</summary>
    [Range(1, 10_000)]
    public int BatchSize { get; set; } = 100;
}
