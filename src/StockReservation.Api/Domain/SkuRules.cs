using System.Text.RegularExpressions;

namespace StockReservation.Api.Domain;

/// <summary>Validation rules for SKU input. Each method returns an error message, or null when the value is valid.</summary>
public static partial class SkuRules
{
    public const int MaxCodeLength = 64;

    public const int MaxNameLength = 200;

    [GeneratedRegex("^[A-Za-z0-9._-]+$")]
    private static partial Regex CodePattern();

    public static string? ValidateCode(string? code)
    {
        if (string.IsNullOrEmpty(code))
        {
            return "code is required.";
        }

        if (code.Length > MaxCodeLength)
        {
            return $"code must be at most {MaxCodeLength} characters.";
        }

        if (!CodePattern().IsMatch(code))
        {
            return "code may only contain letters, digits, '.', '_' and '-'.";
        }

        return null;
    }

    public static string? ValidateName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return "name is required.";
        }

        if (name.Trim().Length > MaxNameLength)
        {
            return $"name must be at most {MaxNameLength} characters.";
        }

        return null;
    }
}
