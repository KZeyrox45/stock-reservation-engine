using StockReservation.Api.Domain;

namespace StockReservation.Tests;

public class SkuRulesTests
{
    [Theory]
    [InlineData("TSHIRT-M-BLACK")]
    [InlineData("a")]
    [InlineData("sku_1.2-3")]
    public void ValidateCode_AcceptsValidCodes(string code)
    {
        Assert.Null(SkuRules.ValidateCode(code));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("has space")]
    [InlineData("bad/char")]
    [InlineData("café")]
    public void ValidateCode_RejectsInvalidCodes(string? code)
    {
        Assert.NotNull(SkuRules.ValidateCode(code));
    }

    [Fact]
    public void ValidateCode_AcceptsCodeOfMaximumLength()
    {
        Assert.Null(SkuRules.ValidateCode(new string('A', SkuRules.MaxCodeLength)));
    }

    [Fact]
    public void ValidateCode_RejectsCodeLongerThanMaximum()
    {
        Assert.NotNull(SkuRules.ValidateCode(new string('A', SkuRules.MaxCodeLength + 1)));
    }

    [Theory]
    [InlineData("T-shirt, size M, black")]
    [InlineData("  padded  ")]
    public void ValidateName_AcceptsValidNames(string name)
    {
        Assert.Null(SkuRules.ValidateName(name));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ValidateName_RejectsMissingNames(string? name)
    {
        Assert.NotNull(SkuRules.ValidateName(name));
    }

    [Fact]
    public void ValidateName_RejectsNameLongerThanMaximum()
    {
        Assert.NotNull(SkuRules.ValidateName(new string('N', SkuRules.MaxNameLength + 1)));
    }
}
