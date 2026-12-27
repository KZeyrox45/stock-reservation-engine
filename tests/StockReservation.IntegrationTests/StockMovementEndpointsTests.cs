using System.Net;
using System.Net.Http.Json;
using StockReservation.Api.Contracts;
using static StockReservation.IntegrationTests.TestHelpers;

namespace StockReservation.IntegrationTests;

[Collection("api")]
public class StockMovementEndpointsTests(ApiFixture fixture)
{
    private readonly HttpClient _client = fixture.CreateClient();

    [Fact]
    public async Task Receipt_IncreasesOnHandAndRecordsAMovement()
    {
        var code = await CreateSkuAsync(_client);

        var response = await PostMovementAsync(_client, code, "RECEIPT", 10, "First delivery");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<StockMovementCreatedResponse>();
        Assert.NotNull(body);
        Assert.Equal(new StockLevelsResponse(10, 0, 10), body.Stock);
        Assert.Equal("RECEIPT", body.Movement.Type);
        Assert.Equal(10, body.Movement.QuantityDelta);
        Assert.Equal("First delivery", body.Movement.Note);

        var sku = await _client.GetFromJsonAsync<SkuResponse>($"/api/v1/skus/{code}");
        Assert.Equal(new StockLevelsResponse(10, 0, 10), sku?.Stock);
    }

    [Fact]
    public async Task Adjustment_BeyondAvailableStock_ReturnsConflictAndChangesNothing()
    {
        var code = await CreateSkuAsync(_client);
        await PostMovementAsync(_client, code, "RECEIPT", 5);

        var response = await PostMovementAsync(_client, code, "ADJUSTMENT", -6);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemBody>();
        Assert.Equal("/problems/insufficient-stock", problem?.Type);

        var sku = await _client.GetFromJsonAsync<SkuResponse>($"/api/v1/skus/{code}");
        Assert.Equal(new StockLevelsResponse(5, 0, 5), sku?.Stock);

        var page = await _client.GetFromJsonAsync<StockMovementPageResponse>($"/api/v1/skus/{code}/stock-movements");
        Assert.Single(page!.Items);
    }

    [Theory]
    [InlineData("ISSUE", -1)]
    [InlineData("RECEIPT", -1)]
    public async Task InvalidMovement_ReturnsBadRequest(string type, int quantityDelta)
    {
        var code = await CreateSkuAsync(_client);

        var response = await PostMovementAsync(_client, code, type, quantityDelta);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemBody>();
        Assert.Equal("/problems/validation-error", problem?.Type);
    }

    [Fact]
    public async Task Movement_ForUnknownSku_ReturnsNotFound()
    {
        var response = await PostMovementAsync(_client, NewSkuCode(), "RECEIPT", 1);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task ListMovements_ReturnsNewestFirstAndPaginates()
    {
        var code = await CreateSkuAsync(_client);
        await PostMovementAsync(_client, code, "RECEIPT", 1);
        await PostMovementAsync(_client, code, "RECEIPT", 2);
        await PostMovementAsync(_client, code, "RECEIPT", 3);

        var first = await _client.GetFromJsonAsync<StockMovementPageResponse>(
            $"/api/v1/skus/{code}/stock-movements?limit=2");

        Assert.NotNull(first);
        Assert.Equal([3, 2], first.Items.Select(m => m.QuantityDelta));
        Assert.NotNull(first.NextBefore);

        var second = await _client.GetFromJsonAsync<StockMovementPageResponse>(
            $"/api/v1/skus/{code}/stock-movements?limit=2&before={first.NextBefore}");

        Assert.NotNull(second);
        Assert.Equal([1], second.Items.Select(m => m.QuantityDelta));
        Assert.Null(second.NextBefore);
    }
}
