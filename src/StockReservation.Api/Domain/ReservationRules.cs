namespace StockReservation.Api.Domain;

/// <summary>Validation rules for creating a reservation. Each method returns an error message, or null when valid.</summary>
public static class ReservationRules
{
    public const int DefaultTtlSeconds = 900;

    public const int MinTtlSeconds = 30;

    public const int MaxTtlSeconds = 86_400;

    public const int MaxQuantity = 1_000_000;

    public const int MaxIdempotencyKeyLength = 255;

    public static string? ValidateRequest(string? channelCode, string? skuCode, int quantity, int? ttlSeconds)
    {
        if (string.IsNullOrEmpty(channelCode))
        {
            return "channelCode is required.";
        }

        if (string.IsNullOrEmpty(skuCode))
        {
            return "skuCode is required.";
        }

        if (quantity < 1 || quantity > MaxQuantity)
        {
            return $"quantity must be between 1 and {MaxQuantity}.";
        }

        if (ttlSeconds is { } ttl && (ttl < MinTtlSeconds || ttl > MaxTtlSeconds))
        {
            return $"ttlSeconds must be between {MinTtlSeconds} and {MaxTtlSeconds}.";
        }

        return null;
    }

    public static int ResolveTtlSeconds(int? ttlSeconds) => ttlSeconds ?? DefaultTtlSeconds;

    public static string? ValidateIdempotencyKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return "The Idempotency-Key header is required.";
        }

        if (key.Length > MaxIdempotencyKeyLength)
        {
            return $"The Idempotency-Key header must be at most {MaxIdempotencyKeyLength} characters.";
        }

        return null;
    }
}
