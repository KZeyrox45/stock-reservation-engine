using StockReservation.Api.Domain;

namespace StockReservation.Tests;

public class ReservationRulesTests
{
    [Theory]
    [InlineData("MARKETPLACE-A", "TSHIRT-M-BLACK", 1, null)]
    [InlineData("MARKETPLACE-A", "TSHIRT-M-BLACK", ReservationRules.MaxQuantity, ReservationRules.MinTtlSeconds)]
    [InlineData("MARKETPLACE-A", "TSHIRT-M-BLACK", 1, ReservationRules.MaxTtlSeconds)]
    public void ValidateRequest_AcceptsValidRequests(string channelCode, string skuCode, int quantity, int? ttlSeconds)
    {
        Assert.Null(ReservationRules.ValidateRequest(channelCode, skuCode, quantity, ttlSeconds));
    }

    [Theory]
    [InlineData(null, "TSHIRT-M-BLACK", 1, null)]
    [InlineData("", "TSHIRT-M-BLACK", 1, null)]
    [InlineData("MARKETPLACE-A", null, 1, null)]
    [InlineData("MARKETPLACE-A", "", 1, null)]
    [InlineData("MARKETPLACE-A", "TSHIRT-M-BLACK", 0, null)]
    [InlineData("MARKETPLACE-A", "TSHIRT-M-BLACK", -5, null)]
    [InlineData("MARKETPLACE-A", "TSHIRT-M-BLACK", ReservationRules.MaxQuantity + 1, null)]
    [InlineData("MARKETPLACE-A", "TSHIRT-M-BLACK", 1, ReservationRules.MinTtlSeconds - 1)]
    [InlineData("MARKETPLACE-A", "TSHIRT-M-BLACK", 1, ReservationRules.MaxTtlSeconds + 1)]
    public void ValidateRequest_RejectsInvalidRequests(string? channelCode, string? skuCode, int quantity, int? ttlSeconds)
    {
        Assert.NotNull(ReservationRules.ValidateRequest(channelCode, skuCode, quantity, ttlSeconds));
    }

    [Fact]
    public void ResolveTtlSeconds_UsesTheDefaultWhenNoValueIsGiven()
    {
        Assert.Equal(ReservationRules.DefaultTtlSeconds, ReservationRules.ResolveTtlSeconds(null));
    }

    [Fact]
    public void ResolveTtlSeconds_UsesTheRequestedValue()
    {
        Assert.Equal(60, ReservationRules.ResolveTtlSeconds(60));
    }

    [Theory]
    [InlineData("6f1d3a52-0000-4000-8000-000000000001")]
    [InlineData("a")]
    public void ValidateIdempotencyKey_AcceptsNormalKeys(string key)
    {
        Assert.Null(ReservationRules.ValidateIdempotencyKey(key));
    }

    [Fact]
    public void ValidateIdempotencyKey_AcceptsKeyOfMaximumLength()
    {
        Assert.Null(ReservationRules.ValidateIdempotencyKey(new string('k', ReservationRules.MaxIdempotencyKeyLength)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ValidateIdempotencyKey_RejectsMissingKeys(string? key)
    {
        Assert.NotNull(ReservationRules.ValidateIdempotencyKey(key));
    }

    [Fact]
    public void ValidateIdempotencyKey_RejectsKeyLongerThanMaximum()
    {
        Assert.NotNull(ReservationRules.ValidateIdempotencyKey(new string('k', ReservationRules.MaxIdempotencyKeyLength + 1)));
    }
}
