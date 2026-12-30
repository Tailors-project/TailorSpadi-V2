using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TailorSpadi.Application.Features.Subscriptions;
using TailorSpadi.Domain.Identity;
using TailorSpadi.Domain.Tenancy;
using TailorSpadi.IntegrationTests.Support;

namespace TailorSpadi.IntegrationTests;

public sealed class BillingTests(PostgresFixture postgres) : DatabaseTestBase(postgres)
{
    private const string Path = "/api/backoffice/subscription/billing";
    private const string Admin = "/api/admin/subscriptions";
    private readonly MutableTimeProvider _clock = new();
    protected override TimeProvider Clock => _clock;
    private string _host = "";
    private string _owner = "";
    private string _admin = "";
    private string _review = "";
    private readonly BankAccount _bank = new(Guid.NewGuid(), "Sample Bank", "TailorSpadi", "0123456789", true, true);

    private async Task Setup()
    {
        var shop = await App.OnboardTenantAsync();
        _host = shop.Subdomain + ".localhost";
        _review = Admin + "/" + shop.TenantId;
        _owner = (await App.LoginAsync(_host, shop.Owner)).AccessToken;
        _admin = (await App.LoginAsync("localhost", await App.CreateAdminAsync(), "/api/admin/auth/login")).AccessToken;
        Assert.False((await Read()).GetProperty("active").GetBoolean());
        await App.WithDbAsync(async db =>
        {
            var plans = PlanTerms.Defaults();
            plans[1] = plans[1] with { Prices = [new(1, 3100, true)] };
            plans[2] = plans[2] with { Prices = [new(1, 6200, true)] };
            db.PlanCatalogs.Add(new PlanCatalog
            {
                ActivatedAtUtc = DateTime.UnixEpoch, PlansJson = JsonSerializer.Serialize(plans),
                AccountsJson = JsonSerializer.Serialize(new[] { _bank })
            });
            await db.SaveChangesAsync();
        });
    }

    private async Task<JsonElement> Read() => (await App.GetAsync(_host, Path, _owner)).Json;

    private async Task<ApiResult> Act(string action, bool admin = false, string? plan = null, string? reason = null,
        Guid? payment = null, string reference = "XYZ", decimal amount = 3100, byte[]? proof = null,
        HttpStatusCode expected = HttpStatusCode.OK)
    {
        var data = await Read();
        var command = new BillingAction(action, data.GetProperty("revision").GetGuid(),
            data.GetProperty("catalogRevision").GetInt32(), plan, 1, _bank.Id, reference, proof, amount, payment, reason, 5);
        var result = admin ? await App.PostAsync("localhost", _review, command, _admin)
            : await App.PostAsync(_host, Path, command, _owner);
        Assert.Equal(expected, result.Status);
        return result;
    }

    private async Task Advance(TimeSpan by)
    {
        _clock.Advance(by);
        using var scope = Factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<SubscriptionLifecycle>().ProcessDue(default);
    }

    [Fact]
    public async Task OneTrialWithAuditedExtensionAndNonRepeatingReminders()
    {
        await Setup();
        await Act("trial");
        await Act("trial", expected: HttpStatusCode.BadRequest);
        await Act("extend", true, expected: HttpStatusCode.BadRequest);
        await Act("extend", true, reason: "Training delayed");
        Assert.Equal(35, (await Read()).GetProperty("days").GetInt32());
        await Advance(TimeSpan.FromDays(28));
        await Advance(TimeSpan.Zero);
        await Advance(TimeSpan.FromDays(4));
        await Advance(TimeSpan.FromDays(2));
        await Advance(TimeSpan.FromDays(1));
        var data = await Read();
        Assert.Equal(JsonValueKind.Null, data.GetProperty("current").ValueKind);
        Assert.False(data.GetProperty("trialAvailable").GetBoolean());
        await Act("trial", expected: HttpStatusCode.BadRequest);
        await App.WithDbAsync(async db =>
        {
            var messages = await db.Notifications.IgnoreQueryFilters().Where(n => n.Path == "/backoffice/subscription")
                .Select(n => n.Message).ToArrayAsync();
            Assert.Equal(3, messages.Count(m => m.Contains("trial ends in", StringComparison.Ordinal)));
            Assert.Single(messages, m => m.Contains("trial ended", StringComparison.Ordinal));
        });
    }

    [Fact]
    public async Task ManualReviewKeepsBankAndProofAndRestoresPriorAccessOnReversal()
    {
        await Setup();
        await Act("Purchase", plan: "starter", amount: 1, expected: HttpStatusCode.Conflict);
        await Act("Purchase", plan: "starter", proof: TestImages.Png());
        var submitted = await Read();
        var id = submitted.GetProperty("pending").GetGuid();
        Assert.Equal(JsonValueKind.Null, submitted.GetProperty("current").ValueKind);
        await Act("Purchase", plan: "starter", expected: HttpStatusCode.Conflict);
        Assert.Equal(HttpStatusCode.OK, (await App.GetAsync("localhost", Admin + "/proof/" + id, _admin)).Status);
        var edit = new BankChange(0, _bank with { Name = "New name" });
        Assert.True((await App.PutAsync("localhost", Admin + "/bank", edit, _admin)).Response.IsSuccessStatusCode);
        Assert.Equal(_bank.Name, (await Read()).GetProperty("history")[0].GetProperty("bank").GetProperty("name").GetString());
        await Act("reject", true, payment: id, expected: HttpStatusCode.BadRequest);
        await Act("reject", true, payment: id, reason: "No match");
        await Act("trial");
        await Act("Purchase", plan: "starter", reference: "paid");
        id = (await Read()).GetProperty("pending").GetGuid();
        await Act("approve", true, payment: id);
        await Act("approve", true, payment: id, expected: HttpStatusCode.Conflict);
        await Act("reverse", true, payment: id, reason: "Duplicate", expected: HttpStatusCode.BadRequest);
        await Act("preview", true, payment: id);
        await Act("reverse", true, payment: id, reason: "Duplicate");
        var overview = (await App.GetAsync("localhost", "/api/admin/overview", _admin)).Json.GetProperty("subscriptions");
        Assert.Equal(0m, overview.GetProperty("received").GetDecimal());
        Assert.Equal(1, overview.GetProperty("trials").GetInt32());
        var restored = await Read();
        Assert.Equal("Trial", restored.GetProperty("current").GetProperty("kind").GetString());
        Assert.Equal("Duplicate", restored.GetProperty("history")[0].GetProperty("reversal").GetProperty("reason").GetString());
        await Act("reverse", true, payment: id, reason: "Again", expected: HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task ReversingCurrentPaymentPreservesPrepaidRenewalAndPreventsOverlap()
    {
        await Setup();
        await Act("Purchase", plan: "starter");
        var first = (await Read()).GetProperty("pending").GetGuid();
        await Act("approve", true, payment: first);
        await Act("Renewal", plan: "starter", reference: "prepaid");
        await Act("approve", true, payment: (await Read()).GetProperty("pending").GetGuid());
        var prepaid = (await Read()).GetProperty("upcoming")[0];
        await Act("preview", true, payment: first);
        await Act("reverse", true, payment: first, reason: "Incorrect transfer");
        var gap = await Read();
        Assert.False(gap.GetProperty("trialAvailable").GetBoolean());
        Assert.All(gap.GetProperty("offers").EnumerateArray(), offer => Assert.Equal("Renewal", offer.GetProperty("kind").GetString()));
        await Act("trial", expected: HttpStatusCode.BadRequest);
        await Act("Renewal", plan: "starter", reference: "after-reversal");
        await Act("approve", true, payment: (await Read()).GetProperty("pending").GetGuid());
        var upcoming = (await Read()).GetProperty("upcoming");
        Assert.Equal(prepaid.GetProperty("id").GetGuid(), upcoming[0].GetProperty("id").GetGuid());
        Assert.Equal(prepaid.GetProperty("end").GetDateTime(), upcoming[1].GetProperty("start").GetDateTime());
    }

    [Fact]
    public async Task EarlyRenewalKeepsPurchasedPeriodAndProratedUpgradeKeepsExpiry()
    {
        await Setup();
        await Act("Purchase", plan: "starter");
        await Act("approve", true, payment: (await Read()).GetProperty("pending").GetGuid());
        var end = (await Read()).GetProperty("current").GetProperty("end").GetDateTime();
        await Act("schedule", plan: "free");
        await Act("withdraw");
        await Advance(TimeSpan.FromDays(10));
        var upgrade = (await Read()).GetProperty("offers").EnumerateArray().Single(p => p.GetProperty("kind").GetString() == "Upgrade");
        var amount = upgrade.GetProperty("amount").GetDecimal();
        Assert.InRange(amount, 1, 3099);
        await Act("Upgrade", plan: "professional", reference: "upgrade", amount: amount);
        await Act("approve", true, payment: (await Read()).GetProperty("pending").GetGuid());
        Assert.Equal(end, (await Read()).GetProperty("current").GetProperty("end").GetDateTime());
        await Act("schedule", plan: "starter");
        await Act("Renewal", plan: "starter", reference: "next");
        await Act("approve", true, payment: (await Read()).GetProperty("pending").GetGuid());
        Assert.Equal(end, (await Read()).GetProperty("upcoming")[0].GetProperty("start").GetDateTime());
        var changed = PlanTerms.Defaults()[1] with { Prices = [new(1, 4000, true)] };
        Assert.Equal(HttpStatusCode.OK, (await App.PutAsync("localhost", "/api/admin/plans", new PlanChange(0, changed), _admin)).Status);
        await Advance(end - _clock.GetUtcNow().UtcDateTime + TimeSpan.FromHours(1));
        Assert.Equal(3100m, (await Read()).GetProperty("current").GetProperty("price").GetDecimal());
    }

    [Fact]
    public async Task SubscriptionAdminReviewsTransfersButCannotReverseOrEditBanks()
    {
        await Setup();
        await Act("Purchase", plan: "starter");
        var id = (await Read()).GetProperty("pending").GetGuid();
        var account = await App.CreateAdminAsync();
        async Task<string> Login(AdminRole role)
        {
            await App.WithDbAsync(async db =>
            {
                var user = await db.Users.SingleAsync(u => u.Email == account.Email);
                user.AdminRole = role;
                await db.SaveChangesAsync();
            });
            return (await App.LoginAsync("localhost", account, "/api/admin/auth/login")).AccessToken;
        }
        var operations = await Login(AdminRole.Operations);
        Assert.Equal(HttpStatusCode.Forbidden, (await App.GetAsync("localhost", _review, operations)).Status);
        _admin = await Login(AdminRole.Subscription);
        var before = await App.GetAsync("localhost", "/api/admin/overview", _admin);
        Assert.Equal(3100m, before.Json.GetProperty("subscriptions").GetProperty("pending").GetDecimal());
        Assert.Equal(HttpStatusCode.Forbidden, (await App.PutAsync("localhost", Admin + "/bank", new BankChange(0, _bank), _admin)).Status);
        await Act("approve", true, payment: id);
        await Act("preview", true, payment: id, expected: HttpStatusCode.Forbidden);
        var after = await App.GetAsync("localhost", "/api/admin/overview", _admin);
        Assert.Equal(3100m, after.Json.GetProperty("subscriptions").GetProperty("received").GetDecimal());
        var directory = await App.GetAsync("localhost", "/api/admin/businesses?plan=starter&subscriptionStatus=Paid", _admin);
        Assert.Equal(1, directory.Json.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task PaidCancellationHonoursThePeriodAndRemindersAndMonthEnd()
    {
        await Setup();
        using var scope = Factory.Services.CreateScope();
        var lifecycle = scope.ServiceProvider.GetRequiredService<SubscriptionLifecycle>();
        var january = new DateTime(2028, 1, 31, 10, 30, 0, DateTimeKind.Utc);
        Assert.Equal(new DateTime(2028, 2, 29, 10, 30, 0, DateTimeKind.Utc), lifecycle.PeriodEnd(january, 1));
        await Act("Purchase", plan: "starter");
        await Act("approve", true, payment: (await Read()).GetProperty("pending").GetGuid());
        var end = (await Read()).GetProperty("current").GetProperty("end").GetDateTime();
        foreach (int days in new[] { 14, 7, 3, 1 })
        {
            await Advance(end.AddDays(-days) - _clock.GetUtcNow().UtcDateTime + TimeSpan.FromMinutes(1));
            Assert.Equal(days, (await Read()).GetProperty("days").GetInt32());
        }
        await Act("schedule", plan: "free", reason: "Closing for holidays");
        Assert.Equal(end, (await Read()).GetProperty("current").GetProperty("end").GetDateTime());
        await Advance(TimeSpan.FromDays(1));
        var expired = await Read();
        Assert.Equal(JsonValueKind.Null, expired.GetProperty("current").ValueKind);
        Assert.Equal(JsonValueKind.Null, expired.GetProperty("schedule").ValueKind);
        Assert.Single(expired.GetProperty("history").EnumerateArray());
        await App.WithDbAsync(async db =>
        {
            var notices = await db.Notifications.IgnoreQueryFilters().CountAsync(n => n.Message.Contains("subscription ends in"));
            Assert.Equal(4, notices);
            Assert.True(await db.AuditLog.AnyAsync(a => a.Action == "subscription.schedule" && a.Detail == "Closing for holidays"));
        });
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public async Task RenewalGraceEndsAfterThreeDays(int days)
    {
        await Setup();
        await Act("Purchase", plan: "starter");
        await Act("approve", true, payment: (await Read()).GetProperty("pending").GetGuid());
        var end = (await Read()).GetProperty("current").GetProperty("end").GetDateTime();
        await Act("Renewal", plan: "starter", reference: "renew");
        await Advance(end - _clock.GetUtcNow().UtcDateTime + TimeSpan.FromDays(days));
        var data = await Read();
        Assert.Equal(days == 1, data.GetProperty("current").ValueKind != JsonValueKind.Null);
        var now = _clock.GetUtcNow().UtcDateTime;
        await Act("approve", true, payment: data.GetProperty("pending").GetGuid());
        var start = (await Read()).GetProperty("current").GetProperty("start").GetDateTime();
        Assert.True(days == 1 ? start == end : start >= now);
    }
}
