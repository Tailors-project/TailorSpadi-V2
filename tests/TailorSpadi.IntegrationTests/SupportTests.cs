using System.Net;
using TailorSpadi.Application.Features.Commerce;
using TailorSpadi.IntegrationTests.Support;

namespace TailorSpadi.IntegrationTests;

public sealed class SupportTests(PostgresFixture postgres) : DatabaseTestBase(postgres)
{
    private const string Admin = "/api/admin/support";
    private const string Owner = "/api/backoffice/support";
    private const string Public = "/api/support";
    private const string Host = "localhost";
    private readonly MutableTimeProvider _clock = new();
    protected override TimeProvider Clock => _clock;
    private async Task<string> AdminToken(Account account) => (await App.LoginAsync(Host, account, "/api/admin/auth/login")).AccessToken;

    [Fact]
    public async Task OwnerTicketSeparatesShopsAndNeverConfersAccess()
    {
        var shop = await App.OnboardTenantAsync();
        string host = shop.Subdomain + ".localhost";
        var owner = (await App.LoginAsync(host, shop.Owner)).AccessToken;
        var other = await App.OnboardTenantAsync("Another Shop");
        string elsewhere = other.Subdomain + ".localhost";
        var stranger = (await App.LoginAsync(elsewhere, other.Owner)).AccessToken;
        var admin = await AdminToken(await App.CreateAdminAsync());
        var request = new { subject = "Check progress", category = "Orders and production", description = "Order delayed" };
        Assert.Equal(HttpStatusCode.BadRequest, (await App.PostAsync(host, Owner,
            new { request.subject, request.category, request.description, screenshots = new[] { "ZmFrZQ==" } }, owner)).Status);
        var ticket = await App.PostAsync(host, Owner, request, owner);
        Assert.Equal(HttpStatusCode.OK, ticket.Status);
        string path = "/" + ticket.Str("id");
        Assert.StartsWith("TS-", ticket.Str("reference"));
        Assert.Equal(HttpStatusCode.Forbidden, (await App.GetAsync(elsewhere, Owner + path, stranger)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await App.PostAsync(host, Owner + path, new { status = "Resolved" }, owner)).Status);
        Assert.Empty((await App.GetAsync(Host, Admin + "/access?shop=" + shop.TenantId, admin)).Json.EnumerateArray());
        Assert.Equal(HttpStatusCode.OK, (await App.PostAsync(Host, Admin + path,
            new { status = "Awaiting Response", message = "Please confirm" }, admin)).Status);
        var read = await App.GetAsync(host, Owner + path, owner);
        Assert.Equal("Awaiting Response", read.Str("status"));
        Assert.Contains("Please confirm", read.Body);
        Assert.Equal(HttpStatusCode.OK, (await App.PostAsync(host, Owner + path, new { message = "Confirmed" }, owner)).Status);
        Assert.Contains("Confirmed", (await App.GetAsync(Host, Admin + path, admin)).Body);
        Assert.Equal(HttpStatusCode.OK, (await App.PostAsync(Host, Admin + path, new { status = "Closed" }, admin)).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await App.PostAsync(host, Owner + path, new { message = "More" }, owner)).Status);
    }

    [Fact]
    public async Task ViewingRequiresNamedAdminOwnerSelectedScopeAndLiveApproval()
    {
        var shop = await App.OnboardTenantAsync();
        string host = shop.Subdomain + ".localhost";
        var owner = (await App.LoginAsync(host, shop.Owner)).AccessToken;
        var first = await App.CreateAdminAsync();
        var admin = await AdminToken(first);
        var other = await AdminToken(await App.CreateAdminAsync());
        var request = Admin + "/access/" + shop.TenantId;
        Assert.Equal(HttpStatusCode.BadRequest, (await App.PostAsync(Host, request, new { reason = "" }, admin)).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await App.PostAsync(Host, request, new { reason = "Check delivery setup" }, admin)).Status);
        var history = await App.GetAsync(host, Owner + "/access", owner);
        string id = history.Json[0].GetProperty("id").GetString()!;
        var decision = Owner + "/access/" + id;
        var lookup = Admin + "/access/" + id + "/view";
        var area = new { area = "Business settings" };
        var approve = new { action = "approve", areas = new[] { area.area }, minutes = 30 };
        Assert.Equal(HttpStatusCode.Forbidden, (await App.PostAsync(Host, lookup, area, admin)).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await App.PostAsync(host, decision, new { approve.action, approve.areas, minutes = 61 }, owner)).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await App.PostAsync(host, decision, approve, owner)).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await App.PostAsync(host, decision, approve, owner)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await App.PostAsync(Host, lookup, area, other)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await App.PostAsync(Host, lookup, new { area = "Payments", key = "A" }, admin)).Status);
        Assert.Contains("Delivery", (await App.PostAsync(Host, lookup, area, admin)).Body);
        Assert.Contains("Business settings", (await App.GetAsync(host, Owner + "/access", owner)).Json[0].GetProperty("reads")[0].GetProperty("detail").GetString());
        _clock.Advance(TimeSpan.FromMinutes(30));
        Assert.Equal(HttpStatusCode.Forbidden, (await App.PostAsync(Host, lookup, area, admin)).Status);
        _clock.Reset();
        var result = await Task.WhenAll(App.PostAsync(host, decision, new { action = "revoke" }, owner),
            App.PostAsync(Host, lookup, area, admin));
        Assert.Equal(HttpStatusCode.NoContent, result[0].Status);
        Assert.True(result[1].Status is HttpStatusCode.OK or HttpStatusCode.Forbidden);
        Assert.Equal(HttpStatusCode.Forbidden, (await App.PostAsync(Host, lookup, area, admin)).Status);

        Assert.Equal(HttpStatusCode.NoContent, (await App.PostAsync(Host, request, new { reason = "Follow up" }, admin)).Status);
        history = await App.GetAsync(host, Owner + "/access", owner);
        string second = history.Json[0].GetProperty("id").GetString()!;
        Assert.Equal(HttpStatusCode.NoContent, (await App.PostAsync(host, Owner + "/access/" + second, approve, owner)).Status);
        var account = (await App.GetAsync(Host, "/api/admin/accounts", other)).Json.GetProperty("accounts").EnumerateArray()
            .Single(row => row.GetProperty("email").GetString() == first.Email).GetProperty("id").GetGuid();
        foreach (var action in new[] { "deactivate", "reactivate" })
        {
            Assert.Equal(HttpStatusCode.OK, (await App.PostAsync(Host, "/api/admin/accounts", new { action, id = account }, other)).Status);
        }
        Assert.Equal(HttpStatusCode.Forbidden, (await App.PostAsync(Host, Admin + "/access/" + second + "/view", area, await AdminToken(first))).Status);
    }

    [Fact]
    public async Task OrderScopeDoesNotRevealOtherAreasOrOtherBusinesses()
    {
        var shop = await App.OnboardTenantAsync();
        string host = shop.Subdomain + ".localhost";
        var owner = (await App.LoginAsync(host, shop.Owner)).AccessToken;
        var admin = await AdminToken(await App.CreateAdminAsync());
        var customer = await App.PostAsync(host, "/api/backoffice/customers", new { name = "Private Client", unit = "in" }, owner);
        var created = await App.PostAsync(host, "/api/backoffice/orders", new WalkInOrderInput(Guid.NewGuid(), Guid.Parse(customer.Str("id")),
            [new WalkInGarment("Coat", 75231, new DateOnly(2099, 6, 1), "Private instructions", FabricProvider: "tailor")]), owner);
        var order = await App.GetAsync(host, "/api/backoffice/orders/" + created.Str("id"), owner);
        var lookup = new { area = "Orders", key = order.Str("order", "number") };

        async Task<string> Approve(OnboardedTenant tenant, string token)
        {
            string domain = tenant.Subdomain + ".localhost";
            var request = Admin + "/access/" + tenant.TenantId;
            Assert.Equal(HttpStatusCode.NoContent, (await App.PostAsync(Host, request, new { reason = "Check status" }, admin)).Status);
            var list = await App.GetAsync(domain, Owner + "/access", token);
            string id = list.Json[0].GetProperty("id").GetString()!;
            var decision = new { action = "approve", areas = new[] { "Orders" }, minutes = 240 };
            Assert.Equal(HttpStatusCode.NoContent, (await App.PostAsync(domain, Owner + "/access/" + id, decision, token)).Status);
            return Admin + "/access/" + id + "/view";
        }

        string path = await Approve(shop, owner);
        var record = await App.PostAsync(Host, path, lookup, admin);
        Assert.Contains("Coat", record.Body);
        Assert.DoesNotContain("Private", record.Body);
        Assert.DoesNotContain("75231", record.Body);
        Assert.Equal(HttpStatusCode.Forbidden, (await App.PostAsync(Host, path, new { area = "Production", lookup.key }, admin)).Status);
        var other = await App.OnboardTenantAsync("Second Studio");
        var otherOwner = await App.LoginAsync(other.Subdomain + ".localhost", other.Owner);
        string otherPath = await Approve(other, otherOwner.AccessToken);
        Assert.Equal(HttpStatusCode.NotFound, (await App.PostAsync(Host, otherPath, lookup, admin)).Status);
    }

    [Fact]
    public async Task PublicSupportRequiresMailboxVerificationAndRotatesLinks()
    {
        var admin = await AdminToken(await App.CreateAdminAsync());
        string email = TestApp.NewEmail();
        var request = new { name = "Grace", email, category = "Account and login", description = "Cannot sign in" };
        Assert.Equal(HttpStatusCode.Accepted, (await App.PostAsync(Host, Public, request)).Status);
        Assert.Empty((await App.GetAsync(Host, Admin, admin)).Json.EnumerateArray());
        string Token() => Uri.UnescapeDataString(Factory.Emails.Messages.Last(m => m.To == email).TextBody.Split("#token=")[1]);
        string token = Token();
        var verified = await App.PostAsync(Host, Public + "/verify", new { token });
        Assert.StartsWith("TS-", verified.Str("reference"));
        var row = (await App.GetAsync(Host, Admin, admin)).Json[0];
        string path = Admin + "/" + row.GetProperty("id").GetString();
        Factory.Emails.FailNextSend();
        var failed = await App.PostAsync(Host, path, new { message = "Follow up" }, admin);
        Assert.True(failed.Json.GetProperty("deliveryFailed").GetBoolean());
        Assert.Contains("Follow up", (await App.PostAsync(Host, Public + "/verify", new { token })).Body);
        Assert.True((await App.GetAsync(Host, Admin, admin)).Json[0].GetProperty("awaitingSupport").GetBoolean());
        Assert.Equal(HttpStatusCode.OK, (await App.PostAsync(Host, path, new { message = "Please try again" }, admin)).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await App.PostAsync(Host, Public + "/verify", new { token })).Status);
        Assert.Contains("Please try again", Factory.Emails.Messages.Last().HtmlBody);
        Assert.Equal(HttpStatusCode.OK, (await App.PostAsync(Host, Public + "/verify", new { token = Token(), message = "It works" })).Status);
        Assert.Contains("It works", (await App.GetAsync(Host, path, admin)).Body);
    }
}
