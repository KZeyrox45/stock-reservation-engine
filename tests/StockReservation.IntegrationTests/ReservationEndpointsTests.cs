using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using StockReservation.Api.Contracts;
using StockReservation.Api.Domain;
using static StockReservation.IntegrationTests.TestHelpers;

namespace StockReservation.IntegrationTests;

[Collection("api")]
public class ReservationEndpointsTests(ApiFixture fixture)
{
    private readonly HttpClient _client = fixture.CreateClient();

    [Fact]
    public async Task Reserve_ReturnsCreatedAndReservesStock()
    {
        var sku = await CreateStockedSkuAsync(_client, 10);
        var channel = await CreateChannelAsync(_client);

        var response = await PostReservationAsync(_client, channel, sku, 3);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ReservationResponse>();
        Assert.NotNull(body);
        Assert.Equal($"/api/v1/reservations/{body.Id}", response.Headers.Location?.ToString());
        Assert.Equal(sku, body.SkuCode);
        Assert.Equal(channel, body.ChannelCode);
        Assert.Equal(3, body.Quantity);
        Assert.Equal("ACTIVE", body.Status);
        Assert.Null(body.ResolvedAt);
        Assert.Equal(TimeSpan.FromSeconds(ReservationRules.DefaultTtlSeconds), body.ExpiresAt - body.CreatedAt);

        var skuBody = await _client.GetFromJsonAsync<SkuResponse>($"/api/v1/skus/{sku}");
        Assert.Equal(new StockLevelsResponse(10, 3, 7), skuBody?.Stock);
    }

    [Fact]
    public async Task Reserve_UsesTheRequestedTtl()
    {
        var sku = await CreateStockedSkuAsync(_client, 5);
        var channel = await CreateChannelAsync(_client);

        var response = await PostReservationAsync(_client, channel, sku, 1, ttlSeconds: 60);

        var body = await response.Content.ReadFromJsonAsync<ReservationResponse>();
        Assert.NotNull(body);
        Assert.Equal(TimeSpan.FromSeconds(60), body.ExpiresAt - body.CreatedAt);
    }

    [Fact]
    public async Task Reserve_BeyondAvailableStock_ReturnsConflictAndChangesNothing()
    {
        var sku = await CreateStockedSkuAsync(_client, 5);
        var channel = await CreateChannelAsync(_client);

        var response = await PostReservationAsync(_client, channel, sku, 6);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemBody>();
        Assert.Equal("/problems/insufficient-stock", problem?.Type);

        var skuBody = await _client.GetFromJsonAsync<SkuResponse>($"/api/v1/skus/{sku}");
        Assert.Equal(new StockLevelsResponse(5, 0, 5), skuBody?.Stock);
    }

    [Fact]
    public async Task Reserve_ForUnknownSku_ReturnsNotFound()
    {
        var channel = await CreateChannelAsync(_client);

        var response = await PostReservationAsync(_client, channel, NewSkuCode(), 1);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Reserve_ForUnknownChannel_ReturnsNotFoundAndChangesNothing()
    {
        var sku = await CreateStockedSkuAsync(_client, 5);

        var response = await PostReservationAsync(_client, NewChannelCode(), sku, 1);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var skuBody = await _client.GetFromJsonAsync<SkuResponse>($"/api/v1/skus/{sku}");
        Assert.Equal(new StockLevelsResponse(5, 0, 5), skuBody?.Stock);
    }

    [Fact]
    public async Task Reserve_WithoutIdempotencyKey_ReturnsBadRequest()
    {
        var sku = await CreateStockedSkuAsync(_client, 5);
        var channel = await CreateChannelAsync(_client);

        var response = await PostReservationAsync(_client, channel, sku, 1, sendKey: false);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemBody>();
        Assert.Equal("/problems/validation-error", problem?.Type);
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(-1, null)]
    [InlineData(1_000_001, null)]
    [InlineData(1, 29)]
    [InlineData(1, 86_401)]
    public async Task Reserve_WithInvalidQuantityOrTtl_ReturnsBadRequest(int quantity, int? ttlSeconds)
    {
        var sku = await CreateStockedSkuAsync(_client, 5);
        var channel = await CreateChannelAsync(_client);

        var response = await PostReservationAsync(_client, channel, sku, quantity, ttlSeconds);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var skuBody = await _client.GetFromJsonAsync<SkuResponse>($"/api/v1/skus/{sku}");
        Assert.Equal(new StockLevelsResponse(5, 0, 5), skuBody?.Stock);
    }

    [Fact]
    public async Task Reserve_WithoutCodes_ReturnsBadRequest()
    {
        var response = await PostReservationAsync(_client, channelCode: null, skuCode: null, quantity: 1);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GetReservation_ReturnsTheReservation()
    {
        var sku = await CreateStockedSkuAsync(_client, 5);
        var channel = await CreateChannelAsync(_client);
        var created = await (await PostReservationAsync(_client, channel, sku, 2))
            .Content.ReadFromJsonAsync<ReservationResponse>();
        Assert.NotNull(created);

        var fetched = await _client.GetFromJsonAsync<ReservationResponse>($"/api/v1/reservations/{created.Id}");

        Assert.Equal(created, fetched);
    }

    [Fact]
    public async Task GetReservation_WithUnknownId_ReturnsNotFound()
    {
        var response = await _client.GetAsync($"/api/v1/reservations/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemBody>();
        Assert.Equal("/problems/not-found", problem?.Type);
    }

    [Fact]
    public async Task GetReservation_WithInvalidId_ReturnsBadRequest()
    {
        var response = await _client.GetAsync("/api/v1/reservations/not-a-guid");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ConcurrentReservations_NeverReserveMoreThanAvailable()
    {
        const int stock = 10;
        const int requests = 50;

        var sku = await CreateStockedSkuAsync(_client, stock);
        var channel = await CreateChannelAsync(_client);

        // Fire all requests at the same time; each tries to reserve one unit.
        var responses = await Task.WhenAll(
            Enumerable.Range(0, requests).Select(_ => PostReservationAsync(_client, channel, sku, 1)));

        Assert.Equal(stock, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(requests - stock, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));

        var skuBody = await _client.GetFromJsonAsync<SkuResponse>($"/api/v1/skus/{sku}");
        Assert.Equal(new StockLevelsResponse(stock, stock, 0), skuBody?.Stock);

        // The counter must agree with the reservations: reserved equals the sum of the active ones.
        var activeQuantity = await fixture.QueryAsync(async db =>
        {
            var skuId = await db.Skus.Where(s => s.Code == sku).Select(s => s.Id).SingleAsync();
            return await db.Reservations
                .Where(r => r.SkuId == skuId && r.Status == ReservationStatus.Active)
                .SumAsync(r => r.Quantity);
        });
        Assert.Equal(stock, activeQuantity);
    }
}
