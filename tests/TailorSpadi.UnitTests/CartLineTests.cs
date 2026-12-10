using TailorSpadi.Domain.Commerce;

namespace TailorSpadi.UnitTests;

public sealed class CartLineTests
{
    [Fact]
    public void MergeMatchesAllSelectionsRegardlessOfDictionaryOrder()
    {
        CartLine original = Shirt();
        var same = original with { Id = Guid.NewGuid(), Quantity = 2, Options = new() { ["Size"] = "M", ["Color"] = "Navy" } };
        Assert.True(original.Matches(same));
        Assert.False(original.Matches(same with { StyleId = Guid.NewGuid() }));
        Assert.False(original.Matches(same with { ProfileId = Guid.NewGuid() }));
        Assert.False(original.Matches(same with { Instructions = "Right pocket" }));
        Assert.False(original.Matches(same with { Options = new() { ["Color"] = "Cream", ["Size"] = "M" } }));
    }

    [Fact]
    public void DuplicatingStartsFreshInstructionsWhileSeparatingPreservesThem()
    {
        CartLine original = Shirt();
        var duplicate = original.Duplicate();
        var separate = original.SeparateOne();
        Assert.Null(duplicate.ProfileId);
        Assert.Empty(duplicate.Instructions);
        Assert.Equal(original.Options, duplicate.Options);
        Assert.Equal(original.ProfileId, separate.ProfileId);
        Assert.Equal(original.Instructions, separate.Instructions);
        Assert.Equal(1, separate.Quantity);
        Assert.NotEqual(original.Id, separate.Id);
        Assert.NotEqual(original.Id, duplicate.Id);
        Assert.Null(duplicate.MergedLineIds);
        Assert.Null(separate.MergedLineIds);
    }

    [Theory]
    [InlineData(100, 120, 100, 120)]
    [InlineData(120, 100, 100, 120)]
    [InlineData(100, 100, 100, 100)]
    public void MergePreservesPendingPriceConfirmationAndSignInReturnLink(
        int savedPrice, int guestPrice, int livePrice, int expectedPrice)
    {
        var saved = Shirt() with { AcceptedPrice = savedPrice };
        var guest = saved with { Id = Guid.NewGuid(), AcceptedPrice = guestPrice, Quantity = 1 };
        CartLine merged = saved.CombineWith(guest, livePrice);
        Assert.Equal(3, merged.Quantity);
        Assert.Equal(expectedPrice, merged.AcceptedPrice);
        Assert.Contains(guest.Id, merged.MergedLineIds!);
    }

    private static CartLine Shirt() => new(Guid.NewGuid(), Guid.NewGuid(), "Linen shirt", "linen-shirt", 12500, 2,
        new() { ["Color"] = "Navy", ["Size"] = "M" }, "Left pocket", Guid.NewGuid());
}
