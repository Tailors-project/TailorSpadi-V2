using System.Net;
using TailorSpadi.IntegrationTests.Support;

namespace TailorSpadi.IntegrationTests;

public sealed class PlatformAdministrationTests(PostgresFixture postgres) : DatabaseTestBase(postgres)
{
    private const string Accounts = "/api/admin/accounts";
    private const string Overview = "/api/admin/overview";
    private const string Directory = "/api/admin/businesses";
    private readonly MutableTimeProvider _clock = new();
    protected override TimeProvider Clock => _clock;

    private Task<Session> Login(Account user) => App.LoginAsync("localhost", user, "/api/admin/auth/login");
    private Task<ApiResult> Change(Session admin, object body) => App.PostAsync("localhost", Accounts, body, admin.AccessToken);
    private Task<ApiResult> Accept(string token) => App.PostAsync("localhost", "/api/admin/auth/accept", new { token, password = TestApp.StrongPassword });

    private async Task<Guid> Id(Session admin, string email, string group = "accounts")
    {
        var result = await App.GetAsync("localhost", Accounts, admin.AccessToken);
        return result.Json.GetProperty(group).EnumerateArray().Single(row => row.GetProperty("email").GetString() == email)
            .GetProperty("id").GetGuid();
    }

    private string Token(string email) => Uri.UnescapeDataString(Factory.Emails.Messages.Last(m => m.To == email).TextBody.Split("#token=")[1]);

    [Fact]
    public async Task InvitesExpireRotateCancelAndVerifyOnce()
    {
        var seed = await App.CreateAdminAsync();
        var admin = await Login(seed);
        string email = TestApp.NewEmail();
        var input = new { action = "invite", email, role = "Support" };
        Assert.Equal(HttpStatusCode.OK, (await Change(admin, input)).Status);
        string original = Token(email);
        Assert.Contains("Verify email", Factory.Emails.Messages.Last().HtmlBody);
        var id = await Id(admin, email, "invitations");
        Assert.Equal(HttpStatusCode.OK, (await Change(admin, new { action = "resend", id })).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await Accept(original)).Status);
        _clock.Advance(TimeSpan.FromHours(24));
        Assert.Equal(HttpStatusCode.BadRequest, (await Accept(Token(email))).Status);
        // JWT lifetime validation uses wall time. Restore it after testing invitation expiry.
        _clock.Reset();
        Assert.Equal(HttpStatusCode.OK, (await Change(admin, new { action = "resend", id })).Status);
        Assert.Equal(HttpStatusCode.OK, (await Change(admin, new { action = "cancel", id })).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await Accept(Token(email))).Status);
        Assert.Equal(HttpStatusCode.OK, (await Change(admin, input)).Status);
        var attempts = await Task.WhenAll(Accept(Token(email)), Accept(Token(email)));
        Assert.Single(attempts, result => result.Status == HttpStatusCode.OK);
        Assert.Single(attempts, result => result.Status == HttpStatusCode.BadRequest);
        Assert.Equal(HttpStatusCode.BadRequest, (await Change(admin, input)).Status);
    }

    [Fact]
    public async Task DirectoryIsScopedAndRevocationSurvivesReactivation()
    {
        var shop = await App.OnboardTenantAsync();
        var seed = await App.CreateAdminAsync();
        var admin = await Login(seed);
        string email = TestApp.NewEmail();
        Assert.Equal(HttpStatusCode.BadRequest, (await Change(admin, new { action = "invite", shop.Owner.Email, role = "Support" })).Status);
        Assert.Equal(HttpStatusCode.OK, (await Change(admin, new { action = "invite", email, role = "Support" })).Status);
        Assert.Equal(HttpStatusCode.OK, (await Accept(Token(email))).Status);
        var account = new Account(email, TestApp.StrongPassword);
        var support = await Login(account);
        var id = await Id(admin, email);
        Assert.Equal(HttpStatusCode.Forbidden, (await Change(support, new { action = "role", id, role = "Super" })).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await App.GetAsync("localhost", "/api/admin/catalog/categories", support.AccessToken)).Status);
        Assert.NotEqual(HttpStatusCode.OK, (await App.GetAsync("localhost", Directory, shop.PlatformToken)).Status);
        var found = await App.GetAsync("localhost", Directory + "?status=Active&complete=true&search=" + shop.Owner.Email, support.AccessToken);
        Assert.Equal(1, found.Json.GetProperty("total").GetInt32());
        var profile = await App.GetAsync("localhost", Directory + "/" + shop.TenantId, support.AccessToken);
        Assert.Equal(shop.Owner.Email, profile.Str("overview", "ownerEmail"));
        Assert.DoesNotContain("passwordHash", profile.Body);
        Assert.DoesNotContain("payments", profile.Body);
        Assert.DoesNotContain("measurements", profile.Body);
        Assert.Equal(HttpStatusCode.OK, (await Change(admin, new { action = "role", id, role = "Subscription" })).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await App.GetAsync("localhost", Overview, support.AccessToken)).Status);
        var billing = await Login(account);
        Assert.Equal(HttpStatusCode.Forbidden, (await App.PostAsync("localhost", "/api/admin/support/access/" + shop.TenantId,
            new { reason = "Check account" }, billing.AccessToken)).Status);
        var summary = await App.GetAsync("localhost", Overview, billing.AccessToken);
        Assert.Equal("Subscription", summary.Str("role"));
        Assert.DoesNotContain("publishedStyles", summary.Body);
        Assert.DoesNotContain("admin.invite", summary.Body);
        Assert.Equal(HttpStatusCode.OK, (await Change(admin, new { action = "deactivate", id })).Status);
        Assert.Equal(HttpStatusCode.OK, (await Change(admin, new { action = "reactivate", id })).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await App.GetAsync("localhost", Overview, billing.AccessToken)).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await App.PostAsync("localhost", "/api/admin/auth/refresh",
            cookie: billing.RefreshCookie, cookieGuard: true)).Status);
        var restored = await Login(account);
        Assert.Equal(HttpStatusCode.OK, (await Change(admin, new { action = "archive", id })).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await App.GetAsync("localhost", Overview, restored.AccessToken)).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await Change(admin, new { action = "reactivate", id })).Status);
        Assert.Contains("admin.archive", (await App.GetAsync("localhost", Overview, admin.AccessToken)).Body);
    }

    [Fact]
    public async Task DeliveryFailureCanBeRetriedAndOperationsCannotManageAccounts()
    {
        var admin = await Login(await App.CreateAdminAsync());
        string email = TestApp.NewEmail();
        Factory.Emails.FailNextSend();
        var result = await Change(admin, new { action = "invite", email, role = "Operations" });
        Assert.True(result.Json.GetProperty("deliveryFailed").GetBoolean());
        var id = await Id(admin, email, "invitations");
        Assert.Equal(HttpStatusCode.OK, (await Change(admin, new { action = "resend", id })).Status);
        Assert.Equal(HttpStatusCode.OK, (await Accept(Token(email))).Status);
        var operations = await Login(new Account(email, TestApp.StrongPassword));
        Assert.Equal(HttpStatusCode.Forbidden, (await App.GetAsync("localhost", "/api/admin/support", operations.AccessToken)).Status);
        Assert.Equal("Operations", (await App.GetAsync("localhost", Overview, operations.AccessToken)).Str("role"));
        Assert.Equal(HttpStatusCode.Forbidden, (await App.GetAsync("localhost", Accounts, operations.AccessToken)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await App.PostAsync("localhost", "/api/admin/style-gallery", new { }, operations.AccessToken)).Status);
    }

    [Fact]
    public async Task ConcurrentDemotionsPreserveOneActiveSuperAdmin()
    {
        var first = await App.CreateAdminAsync();
        var admin = await Login(first);
        var id = await Id(admin, first.Email);
        foreach (string action in new[] { "deactivate", "archive", "role" })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await Change(admin, new { action, id, role = "Operations" })).Status);
        }
        var second = await App.CreateAdminAsync();
        var other = await Login(second);
        var secondId = await Id(admin, second.Email);
        var results = await Task.WhenAll(Change(admin, new { action = "role", id, role = "Operations" }),
            Change(other, new { action = "role", id = secondId, role = "Operations" }));
        Assert.Single(results, result => result.Status == HttpStatusCode.OK);
        Assert.Single(results, result => result.Status == HttpStatusCode.BadRequest);
    }
}
