using System.Text.Json;
using Microsoft.Extensions.Options;
using TailorSpadi.Application.Common;
using TailorSpadi.Application.Features.Commerce;
using TailorSpadi.Application.Time;
using TailorSpadi.Domain.Commerce;

namespace TailorSpadi.UnitTests;

public sealed class ReportTests
{
    private static readonly BusinessTime Lagos = new(Options.Create(new BusinessTimeOptions()));
    private static readonly DateTime Accepted = new(2026, 1, 31, 22, 59, 59, DateTimeKind.Utc);
    private static readonly DateTime February = Accepted.AddSeconds(1);
    private static readonly Guid Customer = Guid.NewGuid();
    private static readonly DateOnly January = new(2026, 1, 1);

    [Fact]
    public void LocalMidnightSeparatesReceiptsAndLaterCorrectionsRestateTheOriginalDay()
    {
        var changes = new OrderChanges();
        Confirm(changes, Accepted, 100000);
        var book = new PaymentBook();
        var receipt = Payment(50000, Accepted);
        book.Record(receipt, null);
        book.Record(Payment(40000, Accepted) with { Corrects = receipt.Id, RecordedAtUtc = February }, receipt);
        book.Record(Payment(60000, February), null);
        var first = new ReportTotals(January, January.AddDays(30), Lagos, true);
        var second = new ReportTotals(January.AddMonths(1), January.AddMonths(1), Lagos, true);
        foreach (var period in new[] { first, second })
        {
            period.Add(Customer, Accepted, JsonSerializer.Serialize(changes), "[]", JsonSerializer.Serialize(book));
        }

        Assert.Equal(100000, first.Summary().OrderValue);
        Assert.Equal(new ReportPayments(40000, 60000, 1), first.Summary().Payments);
        Assert.Equal(0, second.Summary().OrderValue);
        Assert.Equal(new ReportPayments(60000, 0, 0), second.Summary().Payments);
    }

    [Fact]
    public void DeliveryChangesAffectClosingDebtButDoNotCreateAnotherOrder()
    {
        var changes = new OrderChanges();
        Confirm(changes, Accepted, 100000);
        Confirm(changes, February, 103000, 0, 3000);
        var january = new ReportTotals(January, January.AddDays(30), Lagos, true);
        var february = new ReportTotals(January.AddMonths(1), January.AddMonths(1), Lagos, true);
        var combined = new ReportTotals(January, January.AddMonths(1), Lagos, true);
        foreach (var period in new[] { january, february, combined })
        {
            period.Add(Customer, Accepted, JsonSerializer.Serialize(changes), "[]", null);
        }

        Assert.Equal(100000, january.Summary().Payments!.Outstanding);
        Assert.Equal(103000, february.Summary().Payments!.Outstanding);
        Assert.Equal(0, february.Summary().OrderCount);
        Assert.Equal(3000, combined.Summary().DeliveryCharges);
        Assert.Equal(103000, combined.Summary().OrderValue);
    }

    [Fact]
    public void UseClosingPricesAndCountEachDebtorOnceEvenWithSeveralOrdersAndAlterations()
    {
        var changes = new OrderChanges();
        Confirm(changes, Accepted, 92000, 10000, 2000);
        Confirm(changes, February, 47000, 5000, 2000);
        var id = Guid.NewGuid();
        changes.Alterations.Add(new(id, 0, "Hem", [], "Completed", Charge: 3000));
        changes.Events.Add(new(Guid.NewGuid(), Customer, false, February, "Approve alteration", 0, "", AlterationId: id));
        var json = JsonSerializer.Serialize(changes);
        var first = new ReportTotals(January, January.AddDays(30), Lagos, true);
        first.Add(Customer, Accepted, json, "[]", null);
        Assert.Equal(92000, first.Summary().Payments!.Outstanding);
        var both = new ReportTotals(January, January.AddMonths(1), Lagos, true);
        both.Add(Customer, Accepted, json, "[]", null);
        both.Add(Customer, Accepted, json, "[]", null);
        Assert.Equal(new ReportSummary(January, January.AddMonths(1), 2, 94000, 10000, 4000,
            new(0, 100000, 1)), both.Summary());
    }

    [Fact]
    public void LegacyCancellationIsDatedAndDisabledTrackingOmitsPaymentData()
    {
        var changes = new OrderChanges();
        changes.Events.Add(new(Guid.NewGuid(), Customer, true, February, "Cancel", null, "Cancelled"));
        var json = JsonSerializer.Serialize(changes);
        const string items = """[{"Price":7000,"Quantity":1}]""";
        var first = new ReportTotals(January, January.AddDays(30), Lagos, false);
        first.Add(Customer, Accepted, json, items, null);
        Assert.Equal(7000, first.Summary().OrderValue);
        Assert.Null(first.Summary().Payments);
        Assert.DoesNotContain("Payments", JsonSerializer.Serialize(first.Summary()));
        var both = new ReportTotals(January, January.AddMonths(1), Lagos, true);
        both.Add(Customer, Accepted, json, items, null);
        Assert.Equal(0, both.Summary().OrderCount);
        Assert.Equal(0, both.Summary().Payments!.Outstanding);
    }

    [Fact]
    public void WeeksStartMondayAndCustomDatesMustBeOrdered()
    {
        Assert.Equal(January.AddDays(-3), new ShopReport("week", null, null).Dates(January).From);
        Assert.Throws<ProblemException>(() => new ShopReport("custom", January, January.AddDays(-1)).Dates(January));
    }

    private static void Confirm(OrderChanges changes, DateTime at, decimal total, decimal discount = 0, decimal deliveryFee = 0)
    {
        changes.Documents.Add(new("confirmation", null, at, Customer, true, "Updated",
            JsonSerializer.SerializeToElement(new { total, discount, deliveryFee, cancelled = false })));
    }

    private static PaymentEntry Payment(decimal amount, DateTime at) =>
        new(Guid.NewGuid(), Guid.NewGuid(), Customer, null, amount, at, at, "Cash", "", "");
}
