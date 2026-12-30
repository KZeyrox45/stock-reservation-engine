using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using StockReservation.Api.Contracts;
using static StockReservation.IntegrationTests.TestHelpers;

namespace StockReservation.IntegrationTests;

[Collection("api")]
public class ReservationExpiryTests(ApiFixture fixture)
{
    private readonly HttpClient _client = fixture.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ExpireDue_MarksTheReservationExpiredAndReleasesItsStock()
    {
        var sku = await CreateStockedSkuAsync(_client, 10);
        var reservation = await ReserveAsync(sku, await CreateChannelAsync(_client), 3);
        await BackdateAsync(reservation.Id);

        await DrainAsync();

        var body = await GetReservationAsync(reservation.Id);
        Assert.Equal("EXPIRED", body.Status);
        Assert.NotNull(body.ResolvedAt);
        Assert.Equal(new StockLevelsResponse(10, 0, 10), await GetStockAsync(sku));
    }

    [Fact]
    public async Task ExpireDue_LeavesReservationsThatAreNotDue()
    {
        var sku = await CreateStockedSkuAsync(_client, 10);
        var reservation = await ReserveAsync(sku, await CreateChannelAsync(_client), 3);

        await DrainAsync();

        Assert.Equal("ACTIVE", (await GetReservationAsync(reservation.Id)).Status);
        Assert.Equal(new StockLevelsResponse(10, 3, 7), await GetStockAsync(sku));
    }

    [Fact]
    public async Task ExpireDue_LeavesCancelledReservationsAlone()
    {
        var sku = await CreateStockedSkuAsync(_client, 10);
        var reservation = await ReserveAsync(sku, await CreateChannelAsync(_client), 3);
        await _client.PostAsync($"/api/v1/reservations/{reservation.Id}/cancel", null, Ct);
        await BackdateAsync(reservation.Id);

        await DrainAsync();

        // The stock was released by the cancel; expiring it again would release it twice.
        Assert.Equal("CANCELLED", (await GetReservationAsync(reservation.Id)).Status);
        Assert.Equal(new StockLevelsResponse(10, 0, 10), await GetStockAsync(sku));
    }

    [Fact]
    public async Task Confirm_AfterExpiry_ReturnsConflict()
    {
        var sku = await CreateStockedSkuAsync(_client, 10);
        var reservation = await ReserveAsync(sku, await CreateChannelAsync(_client), 3);
        await BackdateAsync(reservation.Id);
        await DrainAsync();

        var response = await _client.PostAsync($"/api/v1/reservations/{reservation.Id}/confirm", null, Ct);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemBody>(Ct);
        Assert.Equal("/problems/reservation-not-active", problem?.Type);
        Assert.Equal(new StockLevelsResponse(10, 0, 10), await GetStockAsync(sku));
    }

    [Fact]
    public async Task ExpireDue_RespectsTheBatchSize()
    {
        await DrainAsync();
        var sku = await CreateStockedSkuAsync(_client, 10);
        var channel = await CreateChannelAsync(_client);
        for (var i = 0; i < 5; i++)
        {
            await ReserveAsync(sku, channel, 1);
        }

        await BackdateSkuAsync(sku);

        var counts = new List<int>();
        int count;
        do
        {
            count = await fixture.ExpireDueReservationsAsync(batchSize: 2, ct: Ct);
            counts.Add(count);
        }
        while (count > 0);

        Assert.Equal([2, 2, 1, 0], counts);
        Assert.Equal(new StockLevelsResponse(10, 0, 10), await GetStockAsync(sku));
    }

    [Fact]
    public async Task ConcurrentExpiryRuns_ExpireEveryReservationExactlyOnce()
    {
        const int skuCount = 3;
        const int reservationsPerSku = 6;

        await DrainAsync();
        var channel = await CreateChannelAsync(_client);
        var skus = new List<string>();
        for (var s = 0; s < skuCount; s++)
        {
            var sku = await CreateStockedSkuAsync(_client, reservationsPerSku);
            for (var i = 0; i < reservationsPerSku; i++)
            {
                await ReserveAsync(sku, channel, 1);
            }

            await BackdateSkuAsync(sku);
            skus.Add(sku);
        }

        // Several expiry runs at the same time, over reservations of several SKUs.
        var concurrent = await Task.WhenAll(
            Enumerable.Range(0, 4).Select(_ => fixture.ExpireDueReservationsAsync(batchSize: 4, ct: Ct)));
        var total = concurrent.Sum() + await DrainAsync();

        // No reservation was expired twice, and none was missed.
        Assert.Equal(skuCount * reservationsPerSku, total);
        foreach (var sku in skus)
        {
            Assert.Equal(
                new StockLevelsResponse(reservationsPerSku, 0, reservationsPerSku),
                await GetStockAsync(sku));
        }
    }

    /// <summary>Runs the expiry job until nothing is due any more and returns how many reservations it expired.</summary>
    private async Task<int> DrainAsync()
    {
        var total = 0;
        int count;
        do
        {
            count = await fixture.ExpireDueReservationsAsync(ct: Ct);
            total += count;
        }
        while (count > 0);

        return total;
    }

    /// <summary>Moves the expiry of a reservation into the past, as if its time to live had run out.</summary>
    private Task<int> BackdateAsync(Guid reservationId) =>
        fixture.QueryAsync(db => db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE reservations SET expires_at = now() - interval '1 minute' WHERE id = {reservationId}",
            Ct));

    private Task<int> BackdateSkuAsync(string skuCode) =>
        fixture.QueryAsync(db => db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            UPDATE reservations
            SET expires_at = now() - interval '1 minute'
            WHERE sku_id = (SELECT id FROM skus WHERE code = {skuCode})
            """,
            Ct));

    private async Task<ReservationResponse> ReserveAsync(string sku, string channel, int quantity)
    {
        var response = await PostReservationAsync(_client, channel, sku, quantity, ttlSeconds: 30);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<ReservationResponse>(Ct);
        return body!;
    }

    private async Task<ReservationResponse> GetReservationAsync(Guid id)
    {
        var body = await _client.GetFromJsonAsync<ReservationResponse>($"/api/v1/reservations/{id}", Ct);
        return body!;
    }

    private async Task<StockLevelsResponse> GetStockAsync(string sku)
    {
        var body = await _client.GetFromJsonAsync<SkuResponse>($"/api/v1/skus/{sku}", Ct);
        return body!.Stock;
    }
}
