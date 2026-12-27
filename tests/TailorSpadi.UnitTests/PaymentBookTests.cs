using TailorSpadi.Domain.Commerce;

namespace TailorSpadi.UnitTests;

public sealed class PaymentBookTests
{
    [Fact]
    public void ACorrectionRestatesTheOriginalDayAndRetainsTheReversal()
    {
        var book = new PaymentBook { Deposit = 6000 };
        var received = new DateTime(2026, 1, 31, 10, 0, 0, DateTimeKind.Utc);
        var first = new PaymentEntry(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null, 8000, received, received,
            "Cash", "", "");
        book.Record(first, null);
        var replacement = first with
        {
            Id = Guid.NewGuid(), RequestId = Guid.NewGuid(), Corrects = first.Id, RecordedAtUtc = received.AddDays(1),
            Reason = "Wrong amount entered", Amount = 4000
        };
        book.Record(replacement, first);
        Assert.Null(book.Correctable(first.Id, null));
        Assert.Same(replacement, book.Correctable(replacement.Id, null));
        Assert.Equal(-8000, book.Entries[1].Amount);
        Assert.All(book.Entries, row => Assert.Equal(received, row.ReceivedAtUtc));
        Assert.Equal(2000, book.Balance(10000).DepositRemaining);
        Assert.Equal(6000, book.Balance(10000).Outstanding);
    }

    [Fact]
    public void ExcessReceiptsAreNotAvailableForAlterations()
    {
        var book = new PaymentBook { Deposit = 60000 };
        var order = new ShopOrder { Total = 45000 };
        var alteration = Guid.NewGuid();
        book.Alterations.Add(alteration, 5000);
        book.Record(new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null, 50000, DateTime.UtcNow, DateTime.UtcNow, "", "", ""), null);
        book.Save(order);
        var saved = PaymentBook.Read(order);
        var balance = saved.Balance(order.Total);
        Assert.Equal(45000, balance.Deposit);
        Assert.Equal(0, balance.Outstanding);
        Assert.Equal(5000, balance.Excess);
        Assert.Equal(5000, saved.Balance(order.Total, alteration).Outstanding);
    }
}
