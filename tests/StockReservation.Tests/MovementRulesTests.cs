using StockReservation.Api.Domain;

namespace StockReservation.Tests;

public class MovementRulesTests
{
    [Theory]
    [InlineData(MovementType.Receipt, 5)]
    [InlineData(MovementType.Receipt, 1)]
    [InlineData(MovementType.Adjustment, 3)]
    [InlineData(MovementType.Adjustment, -3)]
    public void Validate_AcceptsValidMovements(MovementType type, int delta)
    {
        Assert.Null(MovementRules.Validate(type, delta, note: null));
    }

    [Theory]
    [InlineData(MovementType.Receipt, 0)]
    [InlineData(MovementType.Receipt, -1)]
    [InlineData(MovementType.Adjustment, 0)]
    public void Validate_RejectsZeroAndNegativeReceipts(MovementType type, int delta)
    {
        Assert.NotNull(MovementRules.Validate(type, delta, note: null));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void Validate_RejectsIssueMovements(int delta)
    {
        Assert.NotNull(MovementRules.Validate(MovementType.Issue, delta, note: null));
    }

    [Theory]
    [InlineData(MovementRules.MaxAbsoluteDelta + 1)]
    [InlineData(-MovementRules.MaxAbsoluteDelta - 1)]
    [InlineData(int.MinValue)]
    public void Validate_RejectsDeltaOutsideTheAllowedRange(int delta)
    {
        Assert.NotNull(MovementRules.Validate(MovementType.Adjustment, delta, note: null));
    }

    [Fact]
    public void Validate_AcceptsDeltaAtTheLimit()
    {
        Assert.Null(MovementRules.Validate(MovementType.Receipt, MovementRules.MaxAbsoluteDelta, note: null));
    }

    [Fact]
    public void Validate_RejectsNoteLongerThanMaximum()
    {
        var note = new string('x', MovementRules.MaxNoteLength + 1);

        Assert.NotNull(MovementRules.Validate(MovementType.Receipt, 1, note));
    }

    [Theory]
    [InlineData("RECEIPT", MovementType.Receipt)]
    [InlineData("receipt", MovementType.Receipt)]
    [InlineData("ADJUSTMENT", MovementType.Adjustment)]
    public void TryParseRequestedType_AcceptsReceiptAndAdjustment(string text, MovementType expected)
    {
        Assert.True(MovementRules.TryParseRequestedType(text, out var type));
        Assert.Equal(expected, type);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ISSUE")]
    [InlineData("1")]
    [InlineData("unknown")]
    public void TryParseRequestedType_RejectsEverythingElse(string? text)
    {
        Assert.False(MovementRules.TryParseRequestedType(text, out _));
    }
}
