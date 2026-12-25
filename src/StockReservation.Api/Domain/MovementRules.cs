namespace StockReservation.Api.Domain;

/// <summary>Validation rules for stock movements recorded directly through the API.</summary>
public static class MovementRules
{
    public const int MaxAbsoluteDelta = 1_000_000;

    public const int MaxNoteLength = 500;

    /// <summary>
    /// Parses the movement type sent by a client. Only receipts and adjustments can be recorded directly;
    /// issues are created by confirming a reservation.
    /// </summary>
    public static bool TryParseRequestedType(string? text, out MovementType type)
    {
        if (string.Equals(text, "RECEIPT", StringComparison.OrdinalIgnoreCase))
        {
            type = MovementType.Receipt;
            return true;
        }

        if (string.Equals(text, "ADJUSTMENT", StringComparison.OrdinalIgnoreCase))
        {
            type = MovementType.Adjustment;
            return true;
        }

        type = default;
        return false;
    }

    public static string? Validate(MovementType type, int quantityDelta, string? note)
    {
        if (type == MovementType.Issue)
        {
            return "Issue movements are created by confirming a reservation and cannot be recorded directly.";
        }

        if (quantityDelta == 0)
        {
            return "quantityDelta must not be zero.";
        }

        if (Math.Abs((long)quantityDelta) > MaxAbsoluteDelta)
        {
            return $"quantityDelta must be between -{MaxAbsoluteDelta} and {MaxAbsoluteDelta}.";
        }

        if (type == MovementType.Receipt && quantityDelta < 0)
        {
            return "A receipt must have a positive quantityDelta.";
        }

        if (note is not null && note.Length > MaxNoteLength)
        {
            return $"note must be at most {MaxNoteLength} characters.";
        }

        return null;
    }
}
