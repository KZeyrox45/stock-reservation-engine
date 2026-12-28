using System.Net.Http.Json;

namespace StockReservation.IntegrationTests;

/// <summary>The fields of a Problem Details response that the tests assert on.</summary>
public sealed record ProblemBody(string? Type, string? Title, int? Status, string? Detail);

public static class TestHelpers
{
    /// <summary>A unique SKU code, so tests that share one database never collide.</summary>
    public static string NewSkuCode() => $"T-{Guid.NewGuid():N}";

    /// <summary>A unique channel code, so tests that share one database never collide.</summary>
    public static string NewChannelCode() => $"C-{Guid.NewGuid():N}";

    public static async Task<string> CreateSkuAsync(HttpClient client, string? code = null)
    {
        code ??= NewSkuCode();
        var response = await client.PostAsJsonAsync("/api/v1/skus", new { code, name = "Test item" });
        response.EnsureSuccessStatusCode();
        return code;
    }

    public static async Task<string> CreateChannelAsync(HttpClient client, string? code = null)
    {
        code ??= NewChannelCode();
        var response = await client.PostAsJsonAsync("/api/v1/channels", new { code, name = "Test channel" });
        response.EnsureSuccessStatusCode();
        return code;
    }

    public static Task<HttpResponseMessage> PostMovementAsync(
        HttpClient client,
        string code,
        string type,
        int quantityDelta,
        string? note = null) =>
        client.PostAsJsonAsync($"/api/v1/skus/{code}/stock-movements", new { type, quantityDelta, note });
}
