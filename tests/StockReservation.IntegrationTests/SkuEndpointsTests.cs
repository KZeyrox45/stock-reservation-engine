using System.Net;
using System.Net.Http.Json;
using StockReservation.Api.Contracts;
using static StockReservation.IntegrationTests.TestHelpers;

namespace StockReservation.IntegrationTests;

[Collection("api")]
public class SkuEndpointsTests(ApiFixture fixture)
{
    private readonly HttpClient _client = fixture.CreateClient();

    [Fact]
    public async Task CreateSku_ReturnsCreatedWithZeroStock()
    {
        var code = NewSkuCode();

        var response = await _client.PostAsJsonAsync("/api/v1/skus", new { code, name = "Test item" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal($"/api/v1/skus/{code}", response.Headers.Location?.ToString());
        var body = await response.Content.ReadFromJsonAsync<SkuResponse>();
        Assert.NotNull(body);
        Assert.Equal(code, body.Code);
        Assert.Equal(new StockLevelsResponse(0, 0, 0), body.Stock);
    }

    [Fact]
    public async Task CreateSku_WithExistingCode_ReturnsConflict()
    {
        var code = await CreateSkuAsync(_client);

        var response = await _client.PostAsJsonAsync("/api/v1/skus", new { code, name = "Another name" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ProblemBody>();
        Assert.Equal("/problems/duplicate-sku", problem?.Type);
    }

    [Theory]
    [InlineData("bad code")]
    [InlineData("")]
    [InlineData("café")]
    public async Task CreateSku_WithInvalidCode_ReturnsBadRequest(string code)
    {
        var response = await _client.PostAsJsonAsync("/api/v1/skus", new { code, name = "Test item" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemBody>();
        Assert.Equal("/problems/validation-error", problem?.Type);
    }

    [Fact]
    public async Task GetSku_ReturnsTheSkuWithItsStock()
    {
        var code = await CreateSkuAsync(_client);

        var body = await _client.GetFromJsonAsync<SkuResponse>($"/api/v1/skus/{code}");

        Assert.NotNull(body);
        Assert.Equal(code, body.Code);
        Assert.Equal(new StockLevelsResponse(0, 0, 0), body.Stock);
    }

    [Fact]
    public async Task GetSku_WithUnknownCode_ReturnsNotFound()
    {
        var response = await _client.GetAsync($"/api/v1/skus/{NewSkuCode()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemBody>();
        Assert.Equal("/problems/not-found", problem?.Type);
    }
}
