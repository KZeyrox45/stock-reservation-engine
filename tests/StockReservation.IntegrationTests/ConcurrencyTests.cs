using System.Net;
using System.Net.Http.Json;
using StockReservation.Api.Contracts;
using static StockReservation.IntegrationTests.TestHelpers;

namespace StockReservation.IntegrationTests;

[Collection("api")]
public class ConcurrencyTests(ApiFixture fixture)
{
    private readonly HttpClient _client = fixture.CreateClient();

    [Fact]
    public async Task ConcurrentAdjustments_NeverTakeMoreStockThanExists()
    {
        const int stock = 10;
        const int requests = 50;

        var code = await CreateSkuAsync(_client);
        await PostMovementAsync(_client, code, "RECEIPT", stock);

        // Fire all requests at the same time; each tries to remove one unit.
        var responses = await Task.WhenAll(
            Enumerable.Range(0, requests).Select(_ => PostMovementAsync(_client, code, "ADJUSTMENT", -1)));

        Assert.Equal(stock, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(requests - stock, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));

        var sku = await _client.GetFromJsonAsync<SkuResponse>($"/api/v1/skus/{code}");
        Assert.Equal(new StockLevelsResponse(0, 0, 0), sku?.Stock);

        // The ledger must agree with the counter: on-hand equals the sum of all movements.
        var page = await _client.GetFromJsonAsync<StockMovementPageResponse>(
            $"/api/v1/skus/{code}/stock-movements?limit=100");
        Assert.Equal(1 + stock, page!.Items.Count);
        Assert.Equal(sku!.Stock.OnHand, page.Items.Sum(m => m.QuantityDelta));
    }
}
