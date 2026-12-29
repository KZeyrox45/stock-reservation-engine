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

    /// <summary>Creates a SKU and receives the given quantity into stock.</summary>
    public static async Task<string> CreateStockedSkuAsync(HttpClient client, int quantity)
    {
        var code = await CreateSkuAsync(client);
        var response = await PostMovementAsync(client, code, "RECEIPT", quantity);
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

    /// <summary>Sends a reservation request. By default it sends a fresh Idempotency-Key header.</summary>
    public static Task<HttpResponseMessage> PostReservationAsync(
        HttpClient client,
        string? channelCode,
        string? skuCode,
        int quantity,
        int? ttlSeconds = null,
        string? idempotencyKey = null,
        bool sendKey = true)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/reservations")
        {
            Content = JsonContent.Create(new { channelCode, skuCode, quantity, ttlSeconds }),
        };

        if (sendKey)
        {
            request.Headers.Add("Idempotency-Key", idempotencyKey ?? Guid.NewGuid().ToString());
        }

        return client.SendAsync(request);
    }
}
