using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using StockReservation.Api.Contracts;
using static StockReservation.IntegrationTests.TestHelpers;

namespace StockReservation.IntegrationTests;

[Collection("api")]
public class ReservationTransitionTests(ApiFixture fixture)
{
    private readonly HttpClient _client = fixture.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Confirm_IssuesTheStock()
    {
        var sku = await CreateStockedSkuAsync(_client, 10);
        var reservation = await ReserveAsync(sku, await CreateChannelAsync(_client), 3);

        var response = await ConfirmAsync(reservation.Id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ReservationResponse>(Ct);
        Assert.Equal("CONFIRMED", body?.Status);
        Assert.NotNull(body?.ResolvedAt);

        Assert.Equal(new StockLevelsResponse(7, 0, 7), await GetStockAsync(sku));

        var movements = await GetMovementsAsync(sku);
        Assert.Equal(2, movements.Count);
        Assert.Equal("ISSUE", movements[0].Type);
        Assert.Equal(-3, movements[0].QuantityDelta);
        Assert.Equal(reservation.Id, movements[0].ReservationId);
    }

    [Fact]
    public async Task Confirm_Twice_ReturnsOkAndIssuesOnlyOnce()
    {
        var sku = await CreateStockedSkuAsync(_client, 10);
        var reservation = await ReserveAsync(sku, await CreateChannelAsync(_client), 3);

        await ConfirmAsync(reservation.Id);
        var second = await ConfirmAsync(reservation.Id);

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        var body = await second.Content.ReadFromJsonAsync<ReservationResponse>(Ct);
        Assert.Equal("CONFIRMED", body?.Status);
        Assert.Equal(new StockLevelsResponse(7, 0, 7), await GetStockAsync(sku));
        Assert.Equal(2, (await GetMovementsAsync(sku)).Count);
    }

    [Fact]
    public async Task Confirm_CancelledReservation_ReturnsConflict()
    {
        var sku = await CreateStockedSkuAsync(_client, 10);
        var reservation = await ReserveAsync(sku, await CreateChannelAsync(_client), 3);
        await CancelAsync(reservation.Id);

        var response = await ConfirmAsync(reservation.Id);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemBody>(Ct);
        Assert.Equal("/problems/reservation-not-active", problem?.Type);
        Assert.Equal(new StockLevelsResponse(10, 0, 10), await GetStockAsync(sku));
    }

    [Fact]
    public async Task Confirm_ExpiredReservation_ReturnsConflictAndKeepsTheReservedStock()
    {
        var sku = await CreateStockedSkuAsync(_client, 10);
        var reservation = await ReserveAsync(sku, await CreateChannelAsync(_client), 3, ttlSeconds: 30);

        // Move the expiry into the past, as if the time to live had run out.
        await fixture.QueryAsync(db => db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE reservations SET expires_at = now() - interval '1 minute' WHERE id = {reservation.Id}",
            Ct));

        var response = await ConfirmAsync(reservation.Id);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemBody>(Ct);
        Assert.Equal("/problems/reservation-not-active", problem?.Type);

        // The stock is released by the expiry job, not by the rejected confirm.
        Assert.Equal(new StockLevelsResponse(10, 3, 7), await GetStockAsync(sku));
    }

    [Fact]
    public async Task Cancel_ReleasesTheStock()
    {
        var sku = await CreateStockedSkuAsync(_client, 10);
        var reservation = await ReserveAsync(sku, await CreateChannelAsync(_client), 3);

        var response = await CancelAsync(reservation.Id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ReservationResponse>(Ct);
        Assert.Equal("CANCELLED", body?.Status);
        Assert.NotNull(body?.ResolvedAt);

        Assert.Equal(new StockLevelsResponse(10, 0, 10), await GetStockAsync(sku));
        Assert.Single(await GetMovementsAsync(sku));
    }

    [Fact]
    public async Task Cancel_Twice_ReturnsOkAndReleasesOnlyOnce()
    {
        var sku = await CreateStockedSkuAsync(_client, 10);
        var reservation = await ReserveAsync(sku, await CreateChannelAsync(_client), 3);

        await CancelAsync(reservation.Id);
        var second = await CancelAsync(reservation.Id);

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        var body = await second.Content.ReadFromJsonAsync<ReservationResponse>(Ct);
        Assert.Equal("CANCELLED", body?.Status);
        Assert.Equal(new StockLevelsResponse(10, 0, 10), await GetStockAsync(sku));
    }

    [Fact]
    public async Task Cancel_ConfirmedReservation_ReturnsConflict()
    {
        var sku = await CreateStockedSkuAsync(_client, 10);
        var reservation = await ReserveAsync(sku, await CreateChannelAsync(_client), 3);
        await ConfirmAsync(reservation.Id);

        var response = await CancelAsync(reservation.Id);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemBody>(Ct);
        Assert.Equal("/problems/reservation-not-active", problem?.Type);
        Assert.Equal(new StockLevelsResponse(7, 0, 7), await GetStockAsync(sku));
    }

    [Theory]
    [InlineData("confirm")]
    [InlineData("cancel")]
    public async Task Transition_WithUnknownId_ReturnsNotFound(string action)
    {
        var response = await _client.PostAsync($"/api/v1/reservations/{Guid.NewGuid()}/{action}", null, Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemBody>(Ct);
        Assert.Equal("/problems/not-found", problem?.Type);
    }

    [Theory]
    [InlineData("confirm")]
    [InlineData("cancel")]
    public async Task Transition_WithInvalidId_ReturnsBadRequest(string action)
    {
        var response = await _client.PostAsync($"/api/v1/reservations/not-a-guid/{action}", null, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ConcurrentConfirms_IssueTheStockOnce()
    {
        var sku = await CreateStockedSkuAsync(_client, 10);
        var reservation = await ReserveAsync(sku, await CreateChannelAsync(_client), 3);

        var responses = await Task.WhenAll(
            Enumerable.Range(0, 20).Select(_ => ConfirmAsync(reservation.Id)));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        Assert.Equal(new StockLevelsResponse(7, 0, 7), await GetStockAsync(sku));

        var movements = await GetMovementsAsync(sku);
        Assert.Single(movements, m => m.Type == "ISSUE");
    }

    [Fact]
    public async Task ConcurrentConfirmAndCancel_ExactlyOneWins()
    {
        var sku = await CreateStockedSkuAsync(_client, 1);
        var reservation = await ReserveAsync(sku, await CreateChannelAsync(_client), 1);

        // Even indexes confirm, odd indexes cancel, all at the same time.
        var responses = await Task.WhenAll(
            Enumerable.Range(0, 20).Select(i => i % 2 == 0 ? ConfirmAsync(reservation.Id) : CancelAsync(reservation.Id)));
        var confirms = responses.Where((_, i) => i % 2 == 0).ToList();
        var cancels = responses.Where((_, i) => i % 2 == 1).ToList();

        var final = await _client.GetFromJsonAsync<ReservationResponse>($"/api/v1/reservations/{reservation.Id}", Ct);
        Assert.NotNull(final);

        if (final.Status == "CONFIRMED")
        {
            Assert.All(confirms, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
            Assert.All(cancels, r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
            Assert.Equal(new StockLevelsResponse(0, 0, 0), await GetStockAsync(sku));
        }
        else
        {
            Assert.Equal("CANCELLED", final.Status);
            Assert.All(cancels, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
            Assert.All(confirms, r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
            Assert.Equal(new StockLevelsResponse(1, 0, 1), await GetStockAsync(sku));
        }
    }

    private async Task<ReservationResponse> ReserveAsync(string sku, string channel, int quantity, int? ttlSeconds = null)
    {
        var response = await PostReservationAsync(_client, channel, sku, quantity, ttlSeconds);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<ReservationResponse>(Ct);
        return body!;
    }

    private Task<HttpResponseMessage> ConfirmAsync(Guid id) =>
        _client.PostAsync($"/api/v1/reservations/{id}/confirm", null, Ct);

    private Task<HttpResponseMessage> CancelAsync(Guid id) =>
        _client.PostAsync($"/api/v1/reservations/{id}/cancel", null, Ct);

    private async Task<StockLevelsResponse> GetStockAsync(string sku)
    {
        var body = await _client.GetFromJsonAsync<SkuResponse>($"/api/v1/skus/{sku}", Ct);
        return body!.Stock;
    }

    private async Task<IReadOnlyList<StockMovementResponse>> GetMovementsAsync(string sku)
    {
        var page = await _client.GetFromJsonAsync<StockMovementPageResponse>(
            $"/api/v1/skus/{sku}/stock-movements?limit=100",
            Ct);
        return page!.Items;
    }
}
