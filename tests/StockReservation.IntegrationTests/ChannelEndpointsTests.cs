using System.Net;
using System.Net.Http.Json;
using StockReservation.Api.Contracts;
using static StockReservation.IntegrationTests.TestHelpers;

namespace StockReservation.IntegrationTests;

[Collection("api")]
public class ChannelEndpointsTests(ApiFixture fixture)
{
    private readonly HttpClient _client = fixture.CreateClient();

    [Fact]
    public async Task CreateChannel_ReturnsCreatedWithLocation()
    {
        var code = NewChannelCode();

        var response = await _client.PostAsJsonAsync("/api/v1/channels", new { code, name = "Test channel" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal($"/api/v1/channels/{code}", response.Headers.Location?.ToString());
        var body = await response.Content.ReadFromJsonAsync<ChannelResponse>();
        Assert.Equal(new ChannelResponse(code, "Test channel"), body);
    }

    [Fact]
    public async Task CreateChannel_WithExistingCode_ReturnsConflict()
    {
        var code = await CreateChannelAsync(_client);

        var response = await _client.PostAsJsonAsync("/api/v1/channels", new { code, name = "Another name" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemBody>();
        Assert.Equal("/problems/duplicate-channel", problem?.Type);
    }

    [Theory]
    [InlineData("bad code")]
    [InlineData("")]
    [InlineData("café")]
    public async Task CreateChannel_WithInvalidCode_ReturnsBadRequest(string code)
    {
        var response = await _client.PostAsJsonAsync("/api/v1/channels", new { code, name = "Test channel" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemBody>();
        Assert.Equal("/problems/validation-error", problem?.Type);
    }

    [Fact]
    public async Task GetChannel_ReturnsTheChannel()
    {
        var code = await CreateChannelAsync(_client);

        var body = await _client.GetFromJsonAsync<ChannelResponse>($"/api/v1/channels/{code}");

        Assert.Equal(new ChannelResponse(code, "Test channel"), body);
    }

    [Fact]
    public async Task GetChannel_WithUnknownCode_ReturnsNotFound()
    {
        var response = await _client.GetAsync($"/api/v1/channels/{NewChannelCode()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemBody>();
        Assert.Equal("/problems/not-found", problem?.Type);
    }
}
