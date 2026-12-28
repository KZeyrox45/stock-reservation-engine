namespace StockReservation.Api.Domain;

/// <summary>Validation rules for channels. Channel codes and names follow the same rules as SKU codes and names.</summary>
public static class ChannelRules
{
    public static string? ValidateCode(string? code) => SkuRules.ValidateCode(code);

    public static string? ValidateName(string? name) => SkuRules.ValidateName(name);
}
