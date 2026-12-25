using System.Net;
using System.Text.Json;
using TailorSpadi.Application.Features.Commerce;
using TailorSpadi.IntegrationTests.Support;

namespace TailorSpadi.IntegrationTests;

public sealed class NotificationTests(PostgresFixture postgres) : DatabaseTestBase(postgres)
{
    [Fact]
    public async Task OnlyTheRecipientCanSeeAndMarkTheNotification()
    {
        const string inbox = "/api/notifications";
        var shop = await App.OnboardTenantAsync();
        string host = shop.Subdomain + ".localhost";
        string owner = (await App.LoginAsync(host, shop.Owner)).AccessToken;
        string buyer = (await App.LoginAsync(host, await App.RegisterCustomerAsync(host))).AccessToken;

        async Task<InboxPage> ReadAsync(string token)
        {
            var response = await App.GetAsync(host, inbox, token);
            Assert.Equal(HttpStatusCode.OK, response.Status);
            return JsonSerializer.Deserialize<InboxPage>(response.Body, JsonSerializerOptions.Web)!;
        }

        var request = new DesignInput(Guid.NewGuid(), "Gown", "Private instructions", 1,
            new DateOnly(2099, 6, 1), "Ada Obi", null, null, []);
        App.Factory.Emails.FailNextSend();
        var design = await App.PostAsync(host, "/api/customer/orders/designs", request, buyer);
        Assert.Equal(HttpStatusCode.OK, design.Status);
        var notice = Assert.Single((await ReadAsync(owner)).Items);
        Assert.StartsWith("/backoffice/orders/designs/", notice.Path);
        Assert.DoesNotContain("Private instructions", notice.Message);
        Assert.Empty((await ReadAsync(buyer)).Items);
        string mark = $"{inbox}/{notice.Id}/read";
        await App.PostAsync(host, mark, new { }, buyer);
        Assert.Equal(1, (await ReadAsync(owner)).Unread);
        Assert.Equal(HttpStatusCode.NoContent, (await App.PostAsync(host, mark, new { }, owner)).Status);
        Assert.Equal(0, (await ReadAsync(owner)).Unread);
        // The worker must retry the failed send without creating a second inbox item.
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        while (!App.Factory.Emails.Messages.Any(m => m.TextBody.Contains(notice.Path, StringComparison.Ordinal)))
        {
            await Task.Delay(250, timeout.Token);
        }

        var email = Assert.Single(App.Factory.Emails.Messages, m => m.TextBody.Contains(notice.Path, StringComparison.Ordinal));
        Assert.Equal(shop.Owner.Email, email.To);
        Assert.DoesNotContain("Private instructions", email.TextBody);
        Assert.Single((await ReadAsync(owner)).Items);
        Assert.Equal(HttpStatusCode.NoContent, (await App.PutAsync(host, inbox + "/email", new { enabled = false }, owner)).Status);
        Assert.False((await ReadAsync(owner)).EmailEnabled);
        Assert.True((await ReadAsync(buyer)).EmailEnabled);
    }
}
