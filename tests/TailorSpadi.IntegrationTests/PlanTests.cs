using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Features.Catalog;
using TailorSpadi.Application.Features.Commerce;
using TailorSpadi.Application.Features.Subscriptions;
using TailorSpadi.Domain.Tenancy;
using TailorSpadi.Application.Features.Tenants;
using TailorSpadi.IntegrationTests.Support;

namespace TailorSpadi.IntegrationTests;

public sealed class PlanTests(PostgresFixture postgres) : DatabaseTestBase(postgres)
{
    private readonly MutableTimeProvider _clock = new();
    protected override TimeProvider Clock => _clock;
    private const string Plans = "/api/admin/plans";
    private const string Subscription = "/api/backoffice/subscription";
    private const string Orders = "/api/backoffice/orders";

    [Fact]
    public async Task StorageReviewKeepsMissingBytesAndAuditsEachTransitionOnce()
    {
        const string path = "/api/admin/settings/storage";
        var account = await App.CreateAdminAsync();
        string admin = (await App.LoginAsync("localhost", account, "/api/admin/auth/login")).AccessToken;
        await App.OnboardTenantAsync();
        await App.WithDbAsync(async db =>
        {
            var shop = await db.Tenants.SingleAsync();
            shop.LogoStorageKey = $"logos/{shop.Id:N}/missing.png";
            shop.LogoBytes = 125;
            await db.SaveChangesAsync();
        });
        for (int i = 0; i < 2; i++)
        {
            var result = await App.PostAsync("localhost", path, bearer: admin);
            Assert.Equal(HttpStatusCode.OK, result.Status);
            Assert.Equal(1, result.Json.GetProperty("issues").GetArrayLength());
        }
        await App.WithDbAsync(async db =>
        {
            var shop = await db.Tenants.SingleAsync();
            Assert.Equal(125, shop.LogoBytes);
            Assert.Equal(1, await db.AuditLog.CountAsync(e => e.Action == "storage.unavailable"));
            shop.LogoStorageKey = null;
            await db.SaveChangesAsync();
        });
        Assert.Equal(HttpStatusCode.OK, (await App.PostAsync("localhost", path, bearer: admin)).Status);
        await App.WithDbAsync(async db =>
        {
            Assert.Equal(0, (await db.Tenants.SingleAsync()).LogoBytes);
            Assert.True(await db.AuditLog.AnyAsync(e => e.Action == "storage.resolved"));
            Assert.True(await db.AuditLog.AnyAsync(e => e.Action == "storage.corrected"));
        });
    }

    [Fact]
    public void UsageAlertsChooseHighestThresholdAndRearmBelowThreeQuarters()
    {
        Assert.Equal(100, PlanUsage.Warning(1, 1, 0, false));
        Assert.Equal(90, PlanUsage.Warning(9, 10, 0, false));
        Assert.Equal(80, PlanUsage.Warning(4, 5, 0, false));
        Assert.Equal(100, PlanUsage.Warning(75, 100, 100, false));
        Assert.Equal(0, PlanUsage.Warning(74, 100, 100, false));
        Assert.Equal(90, PlanUsage.Warning(0, 100, 90, true));
    }

    [Fact]
    public void AssignmentsCannotRestoreProductionPermissionsOnCustomPlans()
    {
        var plan = PlanTerms.Defaults()[1];
        var restricted = plan with { Features = plan.Features.Except(["Production"]).ToArray() };
        string[] permissions = ["AssignWork", "ViewAssignedWork", "ManageFittings", "ManageAssignedFittings",
            "QualityChecks", "UpdateCutting", "ManageProduction", "ViewCustomers"];
        Assert.Equal(["ViewCustomers"], PlanUsage.Allowed(permissions, restricted));
        Assert.Equal(permissions, PlanUsage.Allowed(permissions, plan));
    }

    [Fact]
    public async Task PlanEditingIsVersionedAndDoesNotLaunchSubscriptions()
    {
        var account = await App.CreateAdminAsync();
        string admin = (await App.LoginAsync("localhost", account, "/api/admin/auth/login")).AccessToken;
        var shop = await App.OnboardTenantAsync();
        string host = shop.Subdomain + ".localhost";
        string owner = (await App.LoginAsync(host, shop.Owner)).AccessToken;
        Assert.False((await App.GetAsync(host, Plans, owner)).Status == HttpStatusCode.OK);
        var plans = await App.GetAsync("localhost", Plans, admin);
        Assert.Equal(4, plans.Json.GetProperty("plans").GetArrayLength());
        var starter = PlanTerms.Defaults()[1];
        var invalid = new PlanChange(0, starter with { Prices = [new(1, -1, true)] });
        Assert.Equal(HttpStatusCode.BadRequest, (await App.PutAsync("localhost", Plans, invalid, admin)).Status);
        var edit = new PlanChange(0, starter with { Prices = [new(1, 1000, true), new(3, 2500, false)] });
        Assert.Equal(HttpStatusCode.OK, (await App.PutAsync("localhost", Plans, edit, admin)).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await App.PutAsync("localhost", Plans, edit, admin)).Status);
        var trial = new PlanChange(1, null, "professional", 14);
        Assert.Equal(HttpStatusCode.OK, (await App.PutAsync("localhost", Plans, trial, admin)).Status);
        var summary = await App.GetAsync(host, Subscription, owner);
        Assert.Equal(JsonValueKind.Null, summary.Json.GetProperty("current").ValueKind);
        Assert.Equal(14, summary.Json.GetProperty("trialDays").GetInt32());
        Assert.Equal(HttpStatusCode.OK, (await App.GetAsync(host, Orders + "/reports", owner)).Status);
    }

    [Fact]
    public async Task PlatformMidnightChangesReportsDashboardAndOrderAllowanceTogether()
    {
        var shop = await App.OnboardTenantAsync();
        string host = shop.Subdomain + ".localhost";
        string owner = (await App.LoginAsync(host, shop.Owner)).AccessToken;
        string admin = (await App.LoginAsync("localhost", await App.CreateAdminAsync(), "/api/admin/auth/login")).AccessToken;
        await Activate(PlanTerms.Defaults()[0] with { Features = PlanTerms.All });
        var customer = await App.PostAsync(host, "/api/backoffice/customers", new { name = "Ada", unit = "in" }, owner);
        _clock.Advance(new DateTimeOffset(2030, 12, 31, 22, 30, 0, TimeSpan.Zero) - _clock.GetUtcNow());
        var order = await App.PostAsync(host, Orders, new WalkInOrderInput(Guid.NewGuid(), Guid.Parse(customer.Str("id")),
            [new WalkInGarment("Coat", 5000, new DateOnly(2099, 6, 1), null, FabricProvider: "tailor")]), owner);
        Assert.True(order.Status is HttpStatusCode.OK or HttpStatusCode.Created);
        _clock.Advance(TimeSpan.FromHours(1));

        async Task VerifyAsync(string today, int orders)
        {
            var report = await App.GetAsync(host, Orders + "/reports?period=today", owner);
            Assert.Equal(today, report.Str("to"));
            Assert.Equal(orders, report.Json.GetProperty("orderCount").GetInt32());
            var dashboard = await App.GetAsync(host, Orders + "/dashboard?period=today", owner);
            Assert.Equal(today, dashboard.Str("to"));
            var summary = await App.GetAsync(host, Subscription, owner);
            Assert.Equal(orders, summary.Json.GetProperty("usage").GetProperty("orders").GetInt32());
        }

        await VerifyAsync("2031-01-01", 0);
        const string path = "/api/admin/settings";
        var settings = new PlatformSettings { TimeZone = "UTC" };
        var change = new SettingsChange(0, true, settings);
        Assert.Equal(HttpStatusCode.BadRequest, (await App.PutAsync("localhost", path, change with { Confirm = false }, admin)).Status);
        Assert.Equal(HttpStatusCode.OK, (await App.PutAsync("localhost", path, change, admin)).Status);
        await VerifyAsync("2030-12-31", 1);
        await App.WithDbAsync(async db =>
        {
            Assert.True(await db.AuditLog.AnyAsync(e => e.Action == "admin.settings" && e.Detail == "TimeZone"));
            Assert.Equal(22, (await db.Orders.IgnoreQueryFilters().SingleAsync()).SubmittedAtUtc.Hour);
        });
    }

    [Fact]
    public async Task LastOrderSlotIsAtomicAndExistingRecordsRemainAccessible()
    {
        var shop = await App.OnboardTenantAsync();
        string host = shop.Subdomain + ".localhost";
        string owner = (await App.LoginAsync(host, shop.Owner)).AccessToken;
        await Activate(PlanTerms.Defaults()[0] with { Limits = new(0, 0, 0, 0, 1, 1, 0, 1) });
        var customer = await App.PostAsync(host, "/api/backoffice/customers", new { name = "Ada", unit = "in" }, owner);
        var id = Guid.Parse(customer.Str("id"));
        Assert.Equal(HttpStatusCode.Conflict, (await App.PostAsync(host, "/api/backoffice/customers",
            new { name = "Ada Two", unit = "in" }, owner)).Status);
        Task<ApiResult> Order() => App.PostAsync(host, Orders, new WalkInOrderInput(Guid.NewGuid(), id,
            [new WalkInGarment("Coat", 5000, new DateOnly(2099, 6, 1), null, FabricProvider: "tailor")]), owner);
        var attempts = await Task.WhenAll(Order(), Order());
        Assert.Single(attempts, item => item.Status == HttpStatusCode.Conflict);
        var accepted = Assert.Single(attempts, item => item.Status is HttpStatusCode.OK or HttpStatusCode.Created);
        Assert.Equal(HttpStatusCode.OK, (await App.GetAsync(host, Orders + "/" + accepted.Str("id"), owner)).Status);
        var usage = (await App.GetAsync(host, Subscription, owner)).Json.GetProperty("usage");
        Assert.Equal(1, usage.GetProperty("orders").GetInt32());
        Assert.Equal(1, usage.GetProperty("customers").GetInt32());
        Assert.Equal(0, usage.GetProperty("staff").GetInt32());
        Assert.Equal(HttpStatusCode.Forbidden, (await App.GetAsync(host, Orders + "/reports", owner)).Status);
        await App.WithDbAsync(async db => Assert.True(await db.Notifications.IgnoreQueryFilters()
            .AnyAsync(n => n.Path == "/backoffice/subscription")));
    }

    [Fact]
    public async Task FirstQuotesCountOnceAndValidOffersSurviveTheOrderCap()
    {
        var shop = await App.OnboardTenantAsync();
        string host = shop.Subdomain + ".localhost";
        string buyer = (await App.LoginAsync(host, await App.RegisterCustomerAsync(host))).AccessToken;
        string owner = (await App.LoginAsync(host, shop.Owner)).AccessToken;
        await Activate(PlanTerms.Defaults()[0] with { Limits = new(10, 3, 0, 0, 1, 3, 100) });
        var due = new DateOnly(2099, 6, 1);
        const string customer = "/api/customer/orders/designs";
        async Task<Guid> Submit()
        {
            var input = new DesignInput(Guid.NewGuid(), "Gown", "Lace sleeves", 2, due, "Ada Obi", "in",
                new() { ["Bust"] = 36 }, [Convert.ToBase64String(TestImages.Png())]);
            var response = await App.PostAsync(host, customer, input, buyer);
            return response.Json.GetProperty("request").GetProperty("id").GetGuid();
        }
        Task<ApiResult> Quote(Guid id, int revision) => App.PostAsync(host, $"{Orders}/designs/{id}/quotes",
            new QuoteInput(revision, 50000, due, "customer", RequiredMeasurements: ["Bust"]), owner);
        Task<ApiResult> Accept(Guid id, int revision) => App.PostAsync(host, $"{customer}/{id}/answer",
            new QuoteDecision(revision, true), buyer);
        var first = await Submit();
        var second = await Submit();
        Assert.Equal(HttpStatusCode.OK, (await Quote(first, 1)).Status);
        Assert.Equal(HttpStatusCode.OK, (await Quote(first, 2)).Status);
        Assert.Equal(HttpStatusCode.OK, (await Quote(second, 1)).Status);
        async Task<long> StoredBytesAsync() => (await App.GetAsync(host, Subscription, owner))
            .Json.GetProperty("usage").GetProperty("storageBytes").GetInt64();
        long before = await StoredBytesAsync();
        Assert.True(before > 0);
        Assert.Equal(HttpStatusCode.OK, (await Accept(first, 3)).Status);
        Assert.Equal(before, await StoredBytesAsync());
        Assert.Equal(HttpStatusCode.Conflict, (await Quote(await Submit(), 1)).Status);
        Assert.Equal(HttpStatusCode.OK, (await Accept(second, 2)).Status);
        var usage = (await App.GetAsync(host, Subscription, owner)).Json.GetProperty("usage");
        Assert.Equal(2, usage.GetProperty("orders").GetInt32());
        Assert.Equal(2, usage.GetProperty("quotes").GetInt32());

        _clock.Advance(TimeSpan.FromDays(32));
        var next = (await App.GetAsync(host, Subscription, owner)).Json.GetProperty("usage");
        Assert.Equal(0, next.GetProperty("orders").GetInt32());
        Assert.Equal(0, next.GetProperty("quotes").GetInt32());
    }

    [Fact]
    public async Task PaidTermsOnlyReceiveExplicitIncreasesAndStorageRejectsExcess()
    {
        var shop = await App.OnboardTenantAsync();
        var account = await App.CreateAdminAsync();
        string admin = (await App.LoginAsync("localhost", account, "/api/admin/auth/login")).AccessToken;
        await Activate(PlanTerms.Defaults()[0]);
        var paid = PlanTerms.Defaults()[1] with { Limits = new(10, 5, 2, 2, 50, 20, 1), Prices = [new(1, 100, true)] };
        await App.WithDbAsync(async db =>
        {
            var tenant = await db.Tenants.SingleAsync(t => t.Subdomain == shop.Subdomain);
            tenant.PlanSnapshotJson = JsonSerializer.Serialize(paid);
            tenant.PlanEndsAtUtc = new DateTime(2099, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            await db.SaveChangesAsync();
            tenant.LogoBytes = PlanUsage.Megabyte;
            await db.SaveChangesAsync();
            var notice = Assert.Single(await db.Notifications.IgnoreQueryFilters().Where(n => n.Path == "/backoffice/subscription").ToListAsync());
            Assert.Contains("100%", notice.Message);
            Assert.NotNull(notice.NextAttemptUtc);
            tenant.LogoBytes++;
            await Assert.ThrowsAsync<TailorSpadi.Application.Common.ProblemException>(() => db.SaveChangesAsync());
        });
        var edit = new PlanChange(0, paid with { Limits = paid.Limits with { Staff = 1, Orders = 100 },
            Prices = [new(1, 200, true)], Features = PlanTerms.Core }, ApplyIncreases: true);
        Assert.Equal(HttpStatusCode.OK, (await App.PutAsync("localhost", Plans, edit, admin)).Status);
        await App.WithDbAsync(async db =>
        {
            var tenant = await db.Tenants.SingleAsync(t => t.Subdomain == shop.Subdomain);
            var terms = JsonSerializer.Deserialize<PlanTerms>(tenant.PlanSnapshotJson!)!;
            Assert.Equal(2, terms.Limits.Staff);
            Assert.Equal(100, terms.Limits.Orders);
            Assert.True(terms.Has("Reports"));
            Assert.Equal(100, terms.Prices.Single().Amount);
            Assert.Equal(PlanUsage.Megabyte, tenant.LogoBytes);
        });
    }

    [Fact]
    public async Task StaffCapacityIsCheckedAtAcceptanceAndFreeSuspensionSurvivesAnUpgrade()
    {
        var shop = await App.OnboardTenantAsync();
        string host = shop.Subdomain + ".localhost";
        string owner = (await App.LoginAsync(host, shop.Owner)).AccessToken;
        var person = await App.RegisterCustomerAsync(host);
        string token = (await App.LoginAsync("localhost", person)).AccessToken;
        await Activate(PlanTerms.Defaults()[0]);
        const string invites = "/api/backoffice/staff/invitations";
        const string respond = "/api/staff/invitations/respond";
        var input = new { person.Email, roles = new[] { "Cutter" }, employmentType = "Full-time" };
        Assert.Equal(HttpStatusCode.Forbidden, (await App.PostAsync(host, invites, input, owner)).Status);

        Task SetCapacity(int? staff) => App.WithDbAsync(async db =>
        {
            var tenant = await db.Tenants.SingleAsync(t => t.Subdomain == shop.Subdomain);
            var paid = PlanTerms.Defaults()[1];
            tenant.PlanSnapshotJson = staff == null ? null :
                JsonSerializer.Serialize(paid with { Limits = paid.Limits with { Staff = staff } });
            tenant.PlanEndsAtUtc = staff == null ? null : new DateTime(2099, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            await db.SaveChangesAsync();
        });
        await SetCapacity(0);
        var invitation = await App.PostAsync(host, invites, input, owner);
        var linkId = Guid.Parse(invitation.Str("link").Split('=').Last());
        await App.PostAsync("localhost", respond, new { linkId, action = "code" }, token);
        string code = Factory.Emails.Messages.Last().TextBody.Split('\n').Single(line => line.Length == 8 && line.All(char.IsDigit));
        var accept = new { linkId, action = "accept", code, workPhone = "08012345678" };
        Assert.Equal(HttpStatusCode.Conflict, (await App.PostAsync("localhost", respond, accept, token)).Status);
        await SetCapacity(1);
        Assert.Equal(HttpStatusCode.OK, (await App.PostAsync("localhost", respond, accept, token)).Status);
        string employee = (await App.LoginAsync(host, person)).AccessToken;
        await SetCapacity(null);
        await SetCapacity(1);
        Assert.Equal(HttpStatusCode.Unauthorized, (await App.GetAsync(host, "/api/backoffice/staff/access", employee)).Status);
        Assert.Equal(HttpStatusCode.OK, (await App.GetAsync("localhost", "/api/staff/membership", token)).Status);
        await App.WithDbAsync(async db =>
        {
            Assert.Null((await db.StaffEmployments.IgnoreQueryFilters().SingleAsync()).EndedAtUtc);
            Assert.False((await db.TenantMemberships.IgnoreQueryFilters().SingleAsync(m =>
                m.Role == TailorSpadi.Domain.Identity.TenantRole.TenantStaff)).IsActive);
        });
    }

    [Fact]
    public async Task DraftsDoNotTakePublishedSlotsAndUnpublishingReleasesOne()
    {
        var shop = await App.OnboardTenantAsync();
        string host = shop.Subdomain + ".localhost";
        string owner = (await App.LoginAsync(host, shop.Owner)).AccessToken;
        await Activate(PlanTerms.Defaults()[0] with { Limits = new(1, 1, 0, 0, 1, 1, 100) });
        const string styles = "/api/backoffice/catalog/styles";
        async Task<(string Path, int Version)> Draft(string name)
        {
            var draft = (await App.PostAsync(host, styles, bearer: owner)).Json;
            Assert.Equal(1, draft.GetProperty("photoLimit").GetInt32());
            var path = styles + "/" + draft.GetProperty("id").GetGuid();
            var upload = await App.UploadAsync(host, path + "/photos", TestImages.Png(), "coat.png", "image/png", owner);
            var details = StyleDetails.Empty with { Name = name, Price = 18000, Photos = [new(Guid.Parse(upload.Str("id")), name, 50, 30)] };
            var version = draft.GetProperty("version").GetInt32();
            var extra = await App.UploadAsync(host, path + "/photos", TestImages.Png(), "extra.png", "image/png", owner);
            var over = details with { Photos = [.. details.Photos, new(Guid.Parse(extra.Str("id")), "Extra", 50, 30)] };
            Assert.Equal(HttpStatusCode.BadRequest, (await App.PutAsync(host, path, new { version, details = over }, owner)).Status);
            var result = await App.PutAsync(host, path, new { version, details }, owner);
            return (path, result.Json.GetProperty("version").GetInt32());
        }
        var a = await Draft("Coat");
        var b = await Draft("Shirt");
        var live = await App.PostAsync(host, a.Path + "/publish", new { a.Version }, owner);
        Assert.Equal(HttpStatusCode.OK, live.Status);
        Assert.Equal(HttpStatusCode.Conflict, (await App.PostAsync(host, b.Path + "/publish", new { b.Version }, owner)).Status);
        await App.PostAsync(host, a.Path + "/unpublish", new { version = live.Json.GetProperty("version").GetInt32() }, owner);
        Assert.Equal(HttpStatusCode.OK, (await App.PostAsync(host, b.Path + "/publish", new { b.Version }, owner)).Status);
    }

    private Task Activate(PlanTerms free) => App.WithDbAsync(async db =>
    {
        var plans = PlanTerms.Defaults();
        plans[0] = free;
        db.PlanCatalogs.Add(new PlanCatalog { ActivatedAtUtc = DateTime.UnixEpoch, PlansJson = JsonSerializer.Serialize(plans) });
        await db.SaveChangesAsync();
    });
}
