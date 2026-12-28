using System.Net;
using System.Text.Json;
using TailorSpadi.Application.Features.Commerce;
using TailorSpadi.IntegrationTests.Support;

namespace TailorSpadi.IntegrationTests;

public sealed class WorkshopTests(PostgresFixture postgres) : DatabaseTestBase(postgres)
{
    private readonly MutableTimeProvider _clock = new();
    protected override TimeProvider Clock => _clock;

    [Fact]
    public async Task RemindersSeparateLocalDatesAndRetainMeasurementBlockers()
    {
        const string orders = "/api/backoffice/orders";
        var shop = await App.OnboardTenantAsync();
        string host = shop.Subdomain + ".localhost";
        string owner = (await App.LoginAsync(host, shop.Owner)).AccessToken;
        var person = Read<CustomerEntry>(await App.PostAsync(host, "/api/backoffice/customers",
            new { name = "Bisi", unit = "in" }, owner));
        // Anchor the two shop days away from midnight, even on a late-night test run.
        var now = _clock.GetUtcNow().UtcDateTime;
        var yesterdayNoon = now.Date.AddDays(-1).AddHours(11);
        _clock.Advance(yesterdayNoon - now);
        var yesterday = DateOnly.FromDateTime(yesterdayNoon);
        int[] offsets = [0, 1, 2, 3, 8, 9];
        var garments = offsets.Select(day => new WalkInGarment($"Shirt {day}", 5000, yesterday.AddDays(day),
            null, RequiredMeasurements: ["Chest"], Defer: true)).ToArray();
        Read<OrderSummary>(await App.PostAsync(host, orders, new WalkInOrderInput(Guid.NewGuid(), person.Id, garments), owner));

        _clock.Advance(TimeSpan.FromDays(1));
        var queue = Read<WorkshopPage>(await App.GetAsync(host, orders + "/workshop", owner));
        Assert.Equal(1, queue.Reminders["Overdue"]);
        Assert.Equal(1, queue.Reminders["Today"]);
        Assert.Equal(1, queue.Reminders["Tomorrow"]);
        Assert.Equal(2, queue.Reminders["Upcoming"]);
        Assert.Null(queue.Rows.Single(row => row.Name == "Shirt 9").Reminder);
        Assert.All(queue.Rows, row => Assert.Equal("Measurements pending", row.Blocker));
    }

    [Fact]
    public async Task MixedProductionProtectsHeldAndCollectedWorkAndSeparatesAlterations()
    {
        const string business = "/api/backoffice/orders";
        const string customer = "/api/customer/orders";
        var due = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(1)).AddDays(3);
        var shop = await App.OnboardTenantAsync();
        string host = shop.Subdomain + ".localhost";
        string buyer = (await App.LoginAsync(host, await App.RegisterCustomerAsync(host))).AccessToken;
        string owner = (await App.LoginAsync(host, shop.Owner)).AccessToken;
        var design = Read<DesignView>(await App.PostAsync(host, customer + "/designs",
            new DesignInput(Guid.NewGuid(), "Gown", "Lace sleeves", 3, due, "Ada Obi", null, null, []), buyer));
        string path = $"/designs/{design.Request.Id}";
        Read<DesignView>(await App.PostAsync(host, business + path + "/quotes",
            new QuoteInput(1, 50000, due, "undecided", RequiredMeasurements: ["Bust"]), owner));
        var accepted = Read<DesignView>(await App.PostAsync(host, customer + path + "/answer", new QuoteDecision(2, true), buyer));
        string order = business + "/" + accepted.Request.OrderId;
        string mine = customer + "/" + accepted.Request.OrderId;
        async Task<OrderView> ReloadAsync() => Read<OrderView>(await App.GetAsync(host, order, owner));
        var view = await ReloadAsync();
        var sheets = Read<DocumentBatch>(await App.GetAsync(host, order + "/documents/sheet", owner)).Records;
        Assert.Equal(3, sheets.Count);
        Assert.Distinct(sheets.Select(sheet => sheet.Versions[0].Content.GetProperty("number").GetString()));
        var original = Assert.Single(sheets[0].Versions);
        Assert.Equal("Customer", original.By);
        Assert.Equal("Ada Obi", original.Content.GetProperty("wearer").GetString());
        Assert.False(original.Content.TryGetProperty("price", out _));
        Assert.False(original.Content.TryGetProperty("phone", out _));
        string sheetPath = order + "/documents/sheet";
        Assert.Equal(HttpStatusCode.Unauthorized, (await App.GetAsync(host, sheetPath)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await App.GetAsync(host, sheetPath, buyer)).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await App.GetAsync(host, mine + "/documents/sheet", buyer)).Status);
        var confirmation = Assert.Single(Read<DocumentBatch>(await App.GetAsync(host, mine + "/documents/confirmation", buyer)).Records);
        Assert.Equal(150000, Assert.Single(confirmation.Versions).Content.GetProperty("total").GetDecimal());
        var outsider = await App.LoginAsync(host, await App.RegisterCustomerAsync(host));
        Assert.Equal(HttpStatusCode.NotFound, (await App.GetAsync(host, mine + "/documents/confirmation", outsider.AccessToken)).Status);
        var other = await App.OnboardTenantAsync("Second Workshop", "second-workshop");
        string second = other.Subdomain + ".localhost";
        Assert.Equal(HttpStatusCode.NotFound, (await App.GetAsync(second, sheetPath, (await App.LoginAsync(second, other.Owner)).AccessToken)).Status);

        async Task ChangeAsync(bool manager, string action, int? index, Guid? alteration = null, decimal amount = 0)
        {
            var input = new ChangeInput(Guid.NewGuid(), view.Revision, action, index, "Sleeve length", amount, due, AlterationId: alteration);
            view = Read<OrderView>(await App.PostAsync(host, (manager ? order : mine) + "/changes", input, manager ? owner : buyer));
        }

        async Task<StageResult[]> MoveAsync(string stage, StageTarget[] targets, string? reason = null)
        {
            var response = await App.PostAsync(host, order + "/stages", new StageInput(view.Revision, targets, stage, reason, true, view.Order.Total), owner);
            view = await ReloadAsync();
            return Read<StageResult[]>(response);
        }

        const string ready = "Ready for collection";
        Assert.False(Assert.Single(await MoveAsync(ready, [new(0, "tailor")])).Updated);
        var prepare = new PreparationInput(view.Revision, "Ada Obi", ["Bust"], new() { ["Bust"] = 36 }, "in", "undecided", false, null, null);
        view = Read<OrderView>(await App.PutAsync(host, order + "/garments/0", prepare, owner));
        Assert.False(Assert.Single(await MoveAsync(ready, [new(0)])).Updated);
        Assert.False(Assert.Single(await MoveAsync(ready, [new(0, "customer")])).Updated);
        await ChangeAsync(false, "Request cancellation", 1);
        await ChangeAsync(true, "Mark urgent", null);
        var privateView = Read<OrderView>(await App.GetAsync(host, mine, buyer));
        Assert.False(privateView.Urgent);
        Assert.DoesNotContain(privateView.History, row => row.Status == "Mark urgent");
        var mixed = await MoveAsync(ready, [new(0, "customer", true), new(1), new(2)]);
        Assert.True(mixed[0].Updated);
        Assert.Contains("hold", mixed[1].Message);
        Assert.False(mixed[2].Updated);
        Assert.NotNull(view.Garments[0].Preparation!.ReceivedBy);
        Assert.False(Assert.Single(await MoveAsync("Sewing", [new(0)])).Updated);
        Assert.True(Assert.Single(await MoveAsync("Sewing", [new(0)], "Repair hem")).Updated);
        var correction = prepare with { Revision = view.Revision, FabricProvider = "customer", Measurements = new() { ["Bust"] = 38 } };
        Assert.Equal(HttpStatusCode.BadRequest, (await App.PutAsync(host, order + "/garments/0", correction, owner)).Status);
        view = Read<OrderView>(await App.PutAsync(host, order + "/garments/0", correction with { CorrectionReason = "Refit" }, owner));
        var updated = Read<DocumentBatch>(await App.GetAsync(host, order + "/documents/sheet", owner)).Records;
        Assert.True(updated[0].Versions[0].Superseded);
        Assert.Single(updated[2].Versions);
        var latest = updated[0].Versions[^1];
        Assert.False(latest.Superseded);
        Assert.Equal(38, latest.Content.GetProperty("measurements").GetProperty("Bust").GetDecimal());
        Assert.Equal("Measurements corrected", latest.Action);
        var label = Read<DocumentBatch>(await App.GetAsync(host, order + "/documents/label", owner)).Records[0];
        Assert.Equal(original.Content.GetProperty("number").GetString(), label.Versions[0].Content.GetProperty("number").GetString());
        string garmentNumber = view.Garments[0].Number;
        var exact = Read<WorkshopPage>(await App.GetAsync(host, business + "/workshop?search=" + garmentNumber, owner));
        Assert.Equal(garmentNumber, Assert.Single(exact.Rows).Number);
        Assert.False(Assert.Single(label.Versions).Content.TryGetProperty("measurements", out _));
        Assert.Equal(36, Assert.Single(view.History, row => row.Previous != null).Previous!.Values["Bust"]);
        await MoveAsync(ready, [new(0)]);
        var unconfirmed = new StageInput(view.Revision, [new(0)], "Collected or delivered", Confirmed: true);
        Assert.Equal(HttpStatusCode.Conflict, (await App.PostAsync(host, order + "/stages", unconfirmed, owner)).Status);
        await MoveAsync("Collected or delivered", [new(0)]);
        Assert.Equal("Partially fulfilled", view.Progress);
        Assert.Equal(HttpStatusCode.BadRequest, (await App.PostAsync(host, order + "/changes",
            new ChangeInput(Guid.NewGuid(), view.Revision, "Cancel", null, "Closed", Confirmed: true), owner)).Status);
        await ChangeAsync(false, "Request alteration", 0);
        Guid id = Assert.Single(view.Alterations).Id;
        await ChangeAsync(true, "Accept alteration", 0, id, 5000);
        Assert.Equal("Awaiting approval", Assert.Single(view.Alterations).Status);
        await ChangeAsync(false, "Decline alteration", 0, id);
        Assert.Equal("Declined", Assert.Single(view.Alterations).Status);
        Assert.Equal(150000, view.Order.Total);
        Assert.All(view.History, row => Assert.Null(row.Previous));
        var queue = Read<WorkshopPage>(await App.GetAsync(host, business + "/workshop?urgent=true&search=Ada", owner));
        Assert.Equal(2, queue.Rows.Count);
        Assert.Equal(2, queue.Reminders["Upcoming"]);
        await ChangeAsync(true, "Accept alteration", 0);
        var free = Assert.Single(view.Alterations, row => row.Active);
        Assert.Equal("In progress", free.Status);
        await ChangeAsync(true, "Complete alteration", 0, free.Id);
        var external = new ChangeInput(Guid.NewGuid(), view.Revision, "Accept alteration", 0, "New hem", 2500, due, Confirmed: true);
        view = Read<OrderView>(await App.PostAsync(host, order + "/changes", external, owner));
        Assert.True(Assert.Single(view.Alterations, row => row.Active).ExternalAgreement);
        var alteration = Assert.Single(view.Alterations, row => row.Active);
        var payment = new PaymentInput(Guid.NewGuid(), view.Revision, 2500, alteration.Id);
        var paid = Read<PaymentView>(await App.PostAsync(host, order + "/payments", payment, owner));
        Assert.Equal(0, Assert.Single(paid.Alterations).Balance.Outstanding);
        Assert.Equal(150000, paid.Order.Balance.Outstanding);
        view = await ReloadAsync();
        var duplicate = new ChangeInput(external.RequestId, view.Revision, "Request alteration", 0, "New sleeve");
        view = Read<OrderView>(await App.PostAsync(host, mine + "/changes", duplicate, buyer));
        Assert.Distinct(view.Alterations.Select(row => row.Id));
        Assert.Equal(150000, view.Order.Total);
        Assert.Equal(HttpStatusCode.Forbidden, (await App.GetAsync(host, business + "/workshop", buyer)).Status);
    }

    [Fact]
    public async Task CustomerTrackingFollowsEarliestOpenStageAndKeepsWorkshopActivityPrivate()
    {
        const string business = "/api/backoffice/orders";
        const string customer = "/api/customer/orders";
        var due = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(7);
        var shop = await App.OnboardTenantAsync();
        string host = shop.Subdomain + ".localhost";
        string buyer = (await App.LoginAsync(host, await App.RegisterCustomerAsync(host))).AccessToken;
        string owner = (await App.LoginAsync(host, shop.Owner)).AccessToken;
        var design = Read<DesignView>(await App.PostAsync(host, customer + "/designs",
            new DesignInput(Guid.NewGuid(), "Gown", "Lace sleeves", 1, due, "Ada Obi", null, null, []), buyer));
        string path = $"/designs/{design.Request.Id}";
        Read<DesignView>(await App.PostAsync(host, business + path + "/quotes",
            new QuoteInput(1, 50000, due, "tailor"), owner));
        var accepted = Read<DesignView>(await App.PostAsync(host, customer + path + "/answer", new QuoteDecision(2, true), buyer));
        string order = business + "/" + accepted.Request.OrderId;
        string mine = customer + "/" + accepted.Request.OrderId;
        async Task Act(string stage, string action)
        {
            var current = Read<OrderView>(await App.GetAsync(host, order, owner));
            var result = await App.PostAsync(host, order + "/tasks", new WorkInput(current.Revision, [new(0, stage)], action,
                Note: "Internal workshop note", Category: "Other", Priority: "High"), owner);
            Assert.True(result.Status == HttpStatusCode.OK, result.Body);
        }
        await Act("Cutting", "start");
        await Act("Cutting", "issue");
        await Act("Sewing", "taskPriority");
        await Act("Sewing", "overlap");
        await Act("Sewing", "complete");
        var tracking = await App.GetAsync(host, mine, buyer);
        Assert.Equal("Cutting", Read<OrderView>(tracking).Garments[0].Stage);
        Assert.DoesNotContain("Internal workshop note", tracking.Body);
        Assert.DoesNotContain("High", tracking.Body);
        Assert.Equal(HttpStatusCode.Forbidden, (await App.GetAsync(host, business + "/tasks", buyer)).Status);
        await Act("Cutting", "complete");
        Assert.Equal("Fitting", Read<OrderView>(await App.GetAsync(host, mine, buyer)).Garments[0].Stage);
        var inbox = await App.GetAsync(host, "/api/notifications", buyer);
        Assert.Equal(HttpStatusCode.OK, inbox.Status);
        Assert.Contains("Ready for fitting", inbox.Body);
        Assert.DoesNotContain("Issue reported", inbox.Body);
    }

    private static T Read<T>(ApiResult result)
    {
        Assert.Equal(HttpStatusCode.OK, result.Status);
        return JsonSerializer.Deserialize<T>(result.Body, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
    }
}
