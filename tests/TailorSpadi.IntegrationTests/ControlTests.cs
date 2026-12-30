using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TailorSpadi.Application.Features.Tenants;
using TailorSpadi.Domain.Tenancy;
using TailorSpadi.IntegrationTests.Support;

namespace TailorSpadi.IntegrationTests;

public sealed class ControlTests(PostgresFixture postgres) : DatabaseTestBase(postgres)
{
    private readonly MutableTimeProvider _clock = new();
    protected override TimeProvider Clock => _clock;
    private const string Path = "/api/admin/settings";
    private const string Host = "localhost";

    private async Task<string> Admin() =>
        (await App.LoginAsync(Host, await App.CreateAdminAsync(), "/api/admin/auth/login")).AccessToken;

    [Fact]
    public async Task MaintenanceNeedsConfirmationAndKeepsAdminAccess()
    {
        var token = await Admin();
        var revision = (await App.GetAsync(Host, Path, token)).Json.GetProperty("revision").GetInt32();
        var settings = new PlatformSettings { Maintenance = true, Announcement = "Updating" };
        Assert.Equal(HttpStatusCode.BadRequest, (await App.PutAsync(Host, Path, new SettingsChange(revision, false, settings), token)).Status);
        Assert.Equal(HttpStatusCode.OK, (await App.PutAsync(Host, Path, new SettingsChange(revision, true, settings), token)).Status);
        Assert.Equal("Updating", (await App.GetAsync(Host, "/api/platform/settings")).Str("announcement"));
        Assert.Equal(HttpStatusCode.Forbidden, (await App.PostAsync(Host, "/api/auth/login", new { })).Status);
        Assert.Equal(HttpStatusCode.OK, (await App.GetAsync(Host, Path, token)).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await App.PutAsync(Host, Path, new SettingsChange(revision, true, settings), token)).Status);
    }

    [Fact]
    public async Task SuspensionDeadlineUsesTheConfiguredZone()
    {
        var shop = await App.OnboardTenantAsync();
        string admin = await Admin();
        string path = $"/api/admin/businesses/{shop.TenantId}/controls";
        var version = (await App.GetAsync(Host, path, admin)).Json.GetProperty("version").GetGuid();
        var local = new DateTime(2099, 1, 2, 0, 30, 0, DateTimeKind.Unspecified);
        var suspend = new BusinessAction("suspend", version, "Review pending", "Security concern", LocalUntil: local);
        Assert.Equal(HttpStatusCode.OK, (await App.PostAsync(Host, path, suspend, admin)).Status);
        await App.WithDbAsync(async db => Assert.Equal(new DateTime(2099, 1, 1, 23, 30, 0, DateTimeKind.Utc),
            (await db.Tenants.SingleAsync()).SuspensionEndsUtc));
    }

    [Fact]
    public async Task ScheduledReactivationRestoresShopButNotSession()
    {
        var shop = await App.OnboardTenantAsync();
        var host = shop.Subdomain + ".localhost";
        var owner = (await App.LoginAsync(host, shop.Owner)).AccessToken;
        var admin = await Admin();
        var path = $"/api/admin/businesses/{shop.TenantId}/controls";
        var version = (await App.GetAsync(Host, path, admin)).Json.GetProperty("version").GetGuid();
        var suspend = new BusinessAction("suspend", version, "Review pending", "Security concern", _clock.GetUtcNow().AddMinutes(1));
        Assert.Equal(HttpStatusCode.OK, (await App.PostAsync(Host, path, suspend, admin)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await App.GetAsync(host, "/api/tenant/current")).Status);
        _clock.Advance(TimeSpan.FromMinutes(2));
        using var scope = Factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<BusinessControls>().ReactivateDue(default);
        Assert.Equal(HttpStatusCode.OK, (await App.GetAsync(host, "/api/tenant/current")).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await App.GetAsync(host, "/api/auth/me", owner)).Status);
    }

    [Fact]
    public async Task VoluntaryClosureRequiresConsentAndSuperAdminAndReservesAddress()
    {
        var shop = await App.OnboardTenantAsync();
        var host = shop.Subdomain + ".localhost";
        var owner = (await App.LoginAsync(host, shop.Owner)).AccessToken;
        var admin = await Admin();
        const string path = "/api/backoffice/settings";
        var controls = $"/api/admin/businesses/{shop.TenantId}/controls";
        var version = (await App.GetAsync(host, path, owner)).Json.GetProperty("version").GetGuid();
        var request = new BusinessAction("request", version);
        Assert.Equal(HttpStatusCode.BadRequest, (await App.PostAsync(host, path, request, owner)).Status);
        Assert.Equal(HttpStatusCode.OK, (await App.PostAsync(host, path, request with { Confirm = true }, owner)).Status);
        var review = (await App.GetAsync(Host, controls, admin)).Json;
        Assert.True(review.GetProperty("closureRequestedUtc").GetDateTime() > DateTime.UnixEpoch);
        var close = new BusinessAction("close", review.GetProperty("version").GetGuid(), "Verified request", Confirm: true);
        Assert.Equal(HttpStatusCode.Forbidden, (await App.PostAsync(host, path, close, owner)).Status);
        Assert.Equal(HttpStatusCode.OK, (await App.PostAsync(Host, controls, close, admin)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await App.GetAsync(host, "/api/tenant/current")).Status);
        var history = await App.GetAsync(Host, "/api/admin/audit?page=1&search=tenant.close", admin);
        Assert.Equal("tenant.close", Assert.Single(history.Json.EnumerateArray()).GetProperty("action").GetString());
        await App.WithDbAsync(async db =>
        {
            var tenant = await db.Tenants.SingleAsync(t => t.Id == shop.TenantId);
            Assert.Equal(TenantStatus.Deactivated, tenant.Status);
            Assert.Equal(shop.Subdomain, tenant.Subdomain);
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LaunchGrantsOnlyOneExistingPeriod(bool existing)
    {
        var shop = existing ? await App.OnboardTenantAsync() : null;
        var token = await Admin();
        await App.WithDbAsync(async db =>
        {
            if (shop != null)
            {
                (await db.Tenants.SingleAsync(t => t.Id == shop.TenantId)).LaunchEligible = true;
            }
            var plans = PlanTerms.Defaults();
            plans[1] = plans[1] with { Prices = [new(1, 3100, true)] };
            var bank = new BankAccount(Guid.NewGuid(), "Sample Bank", "Test", "0123456789", true, true);
            db.PlanCatalogs.Add(new PlanCatalog { PlansJson = JsonSerializer.Serialize(plans),
                AccountsJson = JsonSerializer.Serialize(new[] { bank }) });
            await db.SaveChangesAsync();
        });
        var revision = (await App.GetAsync(Host, Path, token)).Json.GetProperty("revision").GetInt32();
        for (int i = 0; i < 2; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await App.PostAsync(Host, Path + "/activate", new SettingsChange(revision, true), token)).Status);
        }
        await App.WithDbAsync(async db =>
        {
            Assert.NotNull((await db.PlanCatalogs.SingleAsync()).ActivatedAtUtc);
            if (shop == null)
            {
                Assert.False(await db.Tenants.AnyAsync());
                return;
            }
            var tenant = await db.Tenants.SingleAsync(t => t.Id == shop.TenantId);
            var period = Assert.Single(Subscription.Read(tenant.SubscriptionJson).Periods);
            Assert.Equal("Complimentary", period.Kind);
        });
    }
}
