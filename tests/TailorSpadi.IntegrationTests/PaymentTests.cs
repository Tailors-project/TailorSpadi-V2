using System.Net;
using System.Text.Json;
using TailorSpadi.Application.Features.Commerce;
using TailorSpadi.IntegrationTests.Support;

namespace TailorSpadi.IntegrationTests;

public sealed class PaymentTests(PostgresFixture postgres) : DatabaseTestBase(postgres)
{
    private const string Business = "/api/backoffice/orders";
    private const string Customer = "/api/customer/orders";
    private const string Dashboard = Business + "/payments";
    private static readonly DateOnly Due = new(2099, 6, 1);

    [Fact]
    public async Task DashboardReconcilesManualReceiptsAndHonoursTrackingAndDates()
    {
        var shop = await App.OnboardTenantAsync();
        string host = shop.Subdomain + ".localhost";
        string owner = (await App.LoginAsync(host, shop.Owner)).AccessToken;
        const string home = Business + "/dashboard";
        var customer = await App.PostAsync(host, "/api/backoffice/customers", new { name = "Ada", unit = "in" }, owner);
        var created = await App.PostAsync(host, Business, new WalkInOrderInput(Guid.NewGuid(), Guid.Parse(customer.Str("id")),
            [new WalkInGarment("Coat", 5000, Due, null, FabricProvider: "tailor")]), owner);
        string path = Business + "/" + created.Str("id");
        var order = Read<OrderView>(await App.GetAsync(host, path, owner));
        var deposit = Read<PaymentView>(await App.PostAsync(host, path + "/deposit", new PaymentInput(Guid.NewGuid(), order.Revision, 1000), owner));
        var receipt = Read<PaymentView>(await App.PostAsync(host, path + "/payments", new PaymentInput(Guid.NewGuid(), deposit.Revision, 1500), owner));
        Read<PaymentView>(await App.PostAsync(host, path + "/deposit", new PaymentInput(Guid.NewGuid(), receipt.Revision, 0), owner));
        Assert.Single(Read<DashboardView>(await App.GetAsync(host, home + "?detail=record", owner)).Rows);
        var summary = Read<DashboardView>(await App.GetAsync(host, home + "?detail=received", owner));
        var report = Read<ReportSummary>(await App.GetAsync(host, Business + "/reports", owner));
        Assert.Equal(report.OrderCount, summary.Figures["accepted"]);
        Assert.Equal(report.OrderValue, summary.Figures["value"]);
        Assert.Equal(report.Payments!.Received, summary.Figures["received"]);
        Assert.Equal(report.Payments.Outstanding, summary.Figures["outstanding"]);
        Assert.Equal(1000, summary.Figures["deposits"]);
        Assert.Equal(1500, Assert.Single(summary.Rows).Amount);
        Assert.False(summary.Team);
        Assert.DoesNotContain("workload", summary.Figures.Keys);
        var past = Read<DashboardView>(await App.GetAsync(host, home + "?period=custom&from=2000-01-01&to=2000-01-02", owner));
        Assert.Equal(0, past.Figures["accepted"]);
        Assert.Equal(0, past.Figures["received"]);
        Assert.Equal(HttpStatusCode.BadRequest, (await App.GetAsync(host, home + "?period=custom", owner)).Status);
        Read<PaymentSettings>(await App.PutAsync(host, Dashboard + "/settings", new PaymentSettings(false, null, 0), owner));
        var off = Read<DashboardView>(await App.GetAsync(host, home + "?detail=received", owner));
        Assert.False(off.Tracking);
        Assert.Empty(off.Rows);
        Assert.DoesNotContain("received", off.Figures.Keys);
        Assert.Equal(5000, off.Figures["value"]);
    }

    [Fact]
    public async Task ManualReceiptsProtectHistoryAndCustomerPrivacyAcrossTrackingChanges()
    {
        var shop = await App.OnboardTenantAsync();
        string host = shop.Subdomain + ".localhost";
        string owner = (await App.LoginAsync(host, shop.Owner)).AccessToken;
        string buyer = (await App.LoginAsync(host, await App.RegisterCustomerAsync(host))).AccessToken;
        var dashboard = Read<PaymentDashboard>(await App.GetAsync(host, Dashboard, owner));
        Assert.True(dashboard.Settings.Enabled);
        Assert.Null(dashboard.Settings.DefaultPercent);
        var settings = Read<PaymentSettings>(await App.PutAsync(host, Dashboard + "/settings", new PaymentSettings(true, 60, 0), owner));
        var design = Read<DesignView>(await App.PostAsync(host, Customer + "/designs",
            new DesignInput(Guid.NewGuid(), "Gown", "Lace sleeves", 2, Due, "Ada Obi", null, null, []), buyer));
        string path = $"/designs/{design.Request.Id}";
        Read<DesignView>(await App.PostAsync(host, Business + path + "/quotes",
            new QuoteInput(1, 50000, Due, "tailor"), owner));
        var accepted = Read<DesignView>(await App.PostAsync(host, Customer + path + "/answer", new QuoteDecision(2, true), buyer));
        string order = Business + "/" + accepted.Request.OrderId;
        string mine = Customer + "/" + accepted.Request.OrderId;
        string payments = order + "/payments";
        async Task<OrderView> ReloadAsync() => Read<OrderView>(await App.GetAsync(host, order, owner));
        var view = await ReloadAsync();
        Assert.Equal(60000, view.Payments!.Order.Balance.Deposit);
        var input = new PaymentInput(Guid.NewGuid(), view.Revision, 40000, Note: "Private shelf");
        Assert.Equal(HttpStatusCode.Forbidden, (await App.PostAsync(host, payments, input, buyer)).Status);
        var first = Read<PaymentView>(await App.PostAsync(host, payments, input, owner));
        var retry = Read<PaymentView>(await App.PostAsync(host, payments, input, owner));
        Assert.Equal(first.Revision, retry.Revision);
        Assert.Equal(HttpStatusCode.Conflict, (await App.PostAsync(host, payments, input with { Amount = 20000 }, owner)).Status);
        var receipt = Assert.Single(retry.Order.History);
        Assert.Equal(20000, first.Order.Balance.DepositRemaining);
        Assert.Equal(60000, first.Order.Balance.Outstanding);
        var correction = new PaymentInput(Guid.NewGuid(), first.Revision, 50000, Corrects: receipt.Id);
        Assert.Equal(HttpStatusCode.BadRequest, (await App.PostAsync(host, payments, correction, owner)).Status);
        var corrected = Read<PaymentView>(await App.PostAsync(host, payments, correction with { Reason = "Incorrect entry" }, owner));
        Assert.Equal([40000m, -40000m, 50000m], corrected.Order.History.Select(row => row.Amount).ToArray());
        var visible = Read<OrderView>(await App.GetAsync(host, mine, buyer)).Payments!.Order;
        Assert.Equal(50000, visible.Balance.Outstanding);
        const string reports = Business + "/reports";
        var report = Read<ReportSummary>(await App.GetAsync(host, reports, owner));
        Assert.Equal(100000, report.OrderValue);
        Assert.Equal(new ReportPayments(50000, 50000, 1), report.Payments);
        Assert.Equal(HttpStatusCode.Forbidden, (await App.GetAsync(host, reports, buyer)).Status);
        var other = await App.OnboardTenantAsync("Second report studio");
        string otherHost = other.Subdomain + ".localhost";
        string otherOwner = (await App.LoginAsync(otherHost, other.Owner)).AccessToken;
        Assert.Equal(0, Read<ReportSummary>(await App.GetAsync(otherHost, reports, otherOwner)).OrderCount);
        const string activity = "/api/tenant/activity?category=payments";
        var events = (await App.GetAsync(host, activity, owner)).Json.GetProperty("items").EnumerateArray().ToArray();
        Assert.Equal(2, events.Length);
        var correctedEvent = Assert.Single(events, item => item.GetProperty("action").GetString() == "payment.corrected");
        Assert.Equal("₦40,000.00", correctedEvent.GetProperty("previousValue").GetString());
        Assert.Equal("₦50,000.00", correctedEvent.GetProperty("newValue").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, (await App.GetAsync(host, activity, buyer)).Status);
        Assert.Equal(0, (await App.GetAsync(otherHost, activity, otherOwner)).Json.GetProperty("items").GetArrayLength());
        Assert.NotEqual(HttpStatusCode.OK, (await App.GetAsync(otherHost, reports, owner)).Status);
        Assert.All(visible.History, row =>
        {
            Assert.Null(row.Note);
            Assert.Null(row.Actor);
            Assert.Null(row.Reason);
            Assert.False(row.CanCorrect);
        });
        var over = new PaymentInput(Guid.NewGuid(), corrected.Revision, 50001);
        Assert.Equal(HttpStatusCode.BadRequest, (await App.PostAsync(host, payments, over, owner)).Status);
        settings = Read<PaymentSettings>(await App.PutAsync(host, Dashboard + "/settings", settings with { Enabled = false }, owner));
        Assert.Null((await ReloadAsync()).Payments);
        Assert.Equal(0, (await App.GetAsync(host, activity, owner)).Json.GetProperty("items").GetArrayLength());
        Assert.Null(Read<OrderView>(await App.GetAsync(host, mine, buyer)).Payments);
        Assert.Null(Read<ReportSummary>(await App.GetAsync(host, reports, owner)).Payments);
        Assert.Null(Read<PaymentDashboard>(await App.GetAsync(host, Dashboard, owner)).Summary);
        Assert.Equal(HttpStatusCode.Conflict, (await App.PostAsync(host, payments, over with { Amount = 100 }, owner)).Status);
        string document = mine + "/documents/confirmation";
        var hidden = Assert.Single(Read<DocumentBatch>(await App.GetAsync(host, document, buyer)).Records);
        Assert.Null(Assert.Single(hidden.Versions).Paid);
        settings = Read<PaymentSettings>(await App.PutAsync(host, Dashboard + "/settings", settings with { Enabled = true }, owner));
        Assert.Equal(50000, (await ReloadAsync()).Payments!.Order.Balance.Paid);
        var discount = new ChangeInput(Guid.NewGuid(), corrected.Revision, "Discount", Amount: 10000);
        view = Read<OrderView>(await App.PostAsync(host, order + "/changes", discount, owner));
        var cancel = new ChangeInput(Guid.NewGuid(), view.Revision, "Cancel", 0, "Change of plans", Confirmed: true);
        Read<OrderView>(await App.PostAsync(host, order + "/changes", cancel, owner));
        var revised = (await ReloadAsync()).Payments!.Order.Balance;
        Assert.Equal(45000, revised.Deposit);
        Assert.Equal(5000, revised.Excess);
        Assert.Equal(0, revised.Outstanding);
        var summary = Read<PaymentDashboard>(await App.GetAsync(host, Dashboard, owner)).Summary!;
        Assert.Equal(50000, summary.Today);
        Assert.Equal(50000, summary.Month);
        Assert.Equal(0, summary.CustomersOwing);
        Assert.Equal(5000, Assert.Single(summary.Rows).Excess);
        var original = Assert.Single(Read<DocumentBatch>(await App.GetAsync(host, document, buyer)).Records).Versions;
        Assert.Equal(50000, original[^1].Paid);
        settings = Read<PaymentSettings>(await App.PutAsync(host, Dashboard + "/settings", settings with { Enabled = false }, owner));
        foreach (var (documentPath, token) in new[] { (document, buyer), (order + "/documents/confirmation", owner) })
        {
            var versions = Assert.Single(Read<DocumentBatch>(await App.GetAsync(host, documentPath, token)).Records).Versions;
            Assert.Equal(new[] { 1, original[^2].Version, original[^1].Version }, versions.Select(row => row.Version));
            Assert.All(versions, row => Assert.Null(row.Paid));
            Assert.True(versions[^2].Superseded);
            Assert.False(versions[^1].Superseded);
        }

        await App.PutAsync(host, Dashboard + "/settings", settings with { Enabled = true }, owner);
        var restored = Assert.Single(Read<DocumentBatch>(await App.GetAsync(host, document, buyer)).Records).Versions;
        Assert.Equal(original.Select(row => (row.Version, row.Action, row.Paid)), restored.Select(row => (row.Version, row.Action, row.Paid)));
    }

    [Fact]
    public async Task ConcurrentFinalPaymentsOnlySettleOnce()
    {
        var shop = await App.OnboardTenantAsync();
        string host = shop.Subdomain + ".localhost";
        string owner = (await App.LoginAsync(host, shop.Owner)).AccessToken;
        string buyer = (await App.LoginAsync(host, await App.RegisterCustomerAsync(host))).AccessToken;
        var design = Read<DesignView>(await App.PostAsync(host, Customer + "/designs",
            new DesignInput(Guid.NewGuid(), "Shirt", "Long sleeves", 1, Due, "Ada Obi", null, null, []), buyer));
        string path = $"/designs/{design.Request.Id}";
        Read<DesignView>(await App.PostAsync(host, Business + path + "/quotes", new QuoteInput(1, 10000, Due, "tailor"), owner));
        var accepted = Read<DesignView>(await App.PostAsync(host, Customer + path + "/answer", new QuoteDecision(2, true), buyer));
        string order = Business + "/" + accepted.Request.OrderId;
        var view = Read<OrderView>(await App.GetAsync(host, order, owner));
        var deposit = Read<PaymentView>(await App.PostAsync(host, order + "/deposit", new PaymentInput(Guid.NewGuid(), view.Revision, 3000), owner));
        Assert.Equal(3000, deposit.Order.Balance.Deposit);
        var results = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => App.PostAsync(host,
            order + "/payments", new PaymentInput(Guid.NewGuid(), deposit.Revision, 10000), owner)));
        Assert.Single(results, row => row.Status == HttpStatusCode.Conflict);
        var paid = Read<PaymentView>(Assert.Single(results, row => row.Status == HttpStatusCode.OK));
        Assert.Equal("Fully paid", paid.Order.Balance.Status);
        Assert.Single(paid.Order.History);
    }

    private static T Read<T>(ApiResult result)
    {
        Assert.Equal(HttpStatusCode.OK, result.Status);
        return JsonSerializer.Deserialize<T>(result.Body, JsonSerializerOptions.Web)!;
    }
}
