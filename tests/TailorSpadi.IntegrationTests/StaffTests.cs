using System.Net;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.IntegrationTests.Support;

namespace TailorSpadi.IntegrationTests;

public sealed class StaffTests(PostgresFixture postgres) : DatabaseTestBase(postgres)
{
    private const string Staff = "/api/backoffice/staff";
    private const string Respond = "/api/staff/invitations/respond";
    private const string Personal = "/api/staff/membership";

    [Fact]
    public async Task OnlyInvitedMailboxCanJoinAndMembershipChangesRevokeOldShopSessions()
    {
        var shop = await App.OnboardTenantAsync("Bella Fashion");
        string host = shop.Subdomain + ".localhost";
        string owner = (await App.LoginAsync(host, shop.Owner)).AccessToken;
        var person = await App.RegisterCustomerAsync(host);
        string token = (await App.LoginAsync("localhost", person)).AccessToken;
        var input = new { person.Email, roles = new[] { "Cutter" }, employmentType = "Full-time", message = "<b>Welcome</b>" };
        var invited = await App.PostAsync(host, Staff + "/invitations", input, owner);
        Assert.Equal(HttpStatusCode.OK, invited.Status);
        var message = Factory.Emails.Messages.Last();
        Assert.Contains("Bella Fashion", message.HtmlBody);
        Assert.DoesNotContain("<b>Welcome</b>", message.HtmlBody);
        string path = Staff + "/invitations/" + invited.Str("id");
        Assert.Equal(HttpStatusCode.Conflict, (await App.PostAsync(host, Staff + "/invitations", input, owner)).Status);
        var resend = await App.PostAsync(host, path + "/resend", bearer: owner);
        Assert.Equal(HttpStatusCode.NotFound, (await App.PostAsync("localhost", Respond,
            new { linkId = Link(invited), action = "review" }, token)).Status);
        var linkId = Link(resend);
        Assert.Equal(HttpStatusCode.NotFound, (await App.PostAsync("localhost", Respond,
            new { linkId, action = "code" }, shop.PlatformToken)).Status);
        Assert.Equal(HttpStatusCode.OK, (await App.PostAsync("localhost", Respond, new { linkId, action = "code" }, token)).Status);
        string code = ReadCode();
        Assert.Equal(HttpStatusCode.BadRequest, (await App.PostAsync("localhost", Respond,
            new { linkId, action = "accept", code = "invalid" }, token)).Status);
        var accept = new { linkId, action = "accept", code, workPhone = "08012345678" };
        var attempts = await Task.WhenAll(App.PostAsync("localhost", Respond, accept, token),
            App.PostAsync("localhost", Respond, accept, token));
        var joined = Assert.Single(attempts, result => result.Status == HttpStatusCode.OK);
        Assert.Single(attempts, result => result.Status == HttpStatusCode.NotFound);
        Assert.Equal("BF-0001", joined.Str("staffId"));
        Assert.Equal(HttpStatusCode.NotFound, (await App.PostAsync("localhost", Respond, accept, token)).Status);
        string member = (await App.LoginAsync(host, person)).AccessToken;
        Assert.Equal(HttpStatusCode.Forbidden, (await App.GetAsync(host, Staff, member)).Status);
        var profile = await App.GetAsync("localhost", Personal, token);
        string id = profile.Str("membership", "id");
        string photo = $"{Personal}/{id}/photo";
        Assert.Equal(HttpStatusCode.NoContent, (await App.UploadAsync("localhost", photo, TestImages.Png(), "staff.png", "image/png", token)).Status);
        Assert.Equal(HttpStatusCode.OK, (await App.GetAsync(host, $"{Staff}/{id}/photo", owner)).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await App.PostAsync(host, $"{Staff}/{id}/profile",
            new { workPhone = "08012345678", internalNotes = "Private owner notes" }, owner)).Status);
        Assert.DoesNotContain("Private owner notes", (await App.GetAsync("localhost", Personal, token)).Body);
        Assert.Equal(HttpStatusCode.NoContent, (await App.PostAsync(host, $"{Staff}/{id}/deactivate", new { }, owner)).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await App.GetAsync("localhost", photo, token)).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await App.GetAsync(host, "/api/auth/me", member)).Status);
        Assert.Equal("Deactivated", (await App.GetAsync("localhost", Personal, token)).Str("membership", "status"));
        Assert.Equal(HttpStatusCode.NoContent, (await App.PostAsync(host, $"{Staff}/{id}/reactivate", new { }, owner)).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await App.GetAsync(host, "/api/auth/me", member)).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await App.PostAsync("localhost", $"{Personal}/{id}/leave",
            new { person.Password }, token)).Status);
        string buyer = (await App.LoginAsync(host, person)).AccessToken;
        Assert.Equal("Customer", (await App.GetAsync(host, "/api/auth/me", buyer)).Str("role"));
        var rehire = await App.PostAsync(host, Staff + "/invitations",
            new { person.Email, roles = new[] { "Receptionist" }, employmentType = "Contract", sendEmail = false }, owner);
        linkId = Link(rehire);
        await App.PostAsync("localhost", Respond, new { linkId, action = "code" }, token);
        var hired = await App.PostAsync("localhost", Respond, new { linkId, action = "accept", code = ReadCode(), accept.workPhone }, token);
        Assert.Equal("BF-0001", hired.Str("staffId"));
        var roster = await App.GetAsync(host, Staff, owner);
        Assert.Equal(2, roster.Json.GetProperty("members").GetArrayLength());
        Assert.DoesNotContain("codeHash", roster.Body);
    }

    [Fact]
    public async Task CancellationAndAcceptingAnotherBusinessCloseOutstandingLinks()
    {
        var a = await App.OnboardTenantAsync("Alpha House");
        var b = await App.OnboardTenantAsync("Beta House");
        var person = await App.RegisterTailorAsync();
        string token = (await App.LoginAsync("localhost", person)).AccessToken;
        string host = a.Subdomain + ".localhost";
        string other = b.Subdomain + ".localhost";
        string owner = (await App.LoginAsync(host, a.Owner)).AccessToken;
        string ownerB = (await App.LoginAsync(other, b.Owner)).AccessToken;
        var input = new { person.Email, roles = new[] { "Manager" }, employmentType = "Full-time" };
        Factory.Emails.FailNextSend();
        var first = await App.PostAsync(host, Staff + "/invitations", input, owner);
        Assert.True(first.Json.GetProperty("deliveryFailed").GetBoolean());
        string path = Staff + "/invitations/" + first.Str("id") + "/cancel";
        Assert.Equal(HttpStatusCode.NotFound, (await App.PostAsync(other, path, bearer: ownerB)).Status);
        Assert.Equal(HttpStatusCode.OK, (await App.PostAsync(host, path, bearer: owner)).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await App.PostAsync("localhost", Respond,
            new { linkId = Link(first), action = "review" }, token)).Status);
        var pending = await App.PostAsync(host, Staff + "/invitations", input, owner);
        var linkId = Link(await App.PostAsync(other, Staff + "/invitations", input, ownerB));
        await App.PostAsync("localhost", Respond, new { linkId, action = "code" }, token);
        var accepted = await App.PostAsync("localhost", Respond, new { linkId, action = "accept", code = ReadCode(), workPhone = "08012345678" }, token);
        Assert.Equal(HttpStatusCode.OK, accepted.Status);
        Assert.Equal(HttpStatusCode.NotFound, (await App.PostAsync("localhost", Respond,
            new { linkId = Link(pending), action = "review" }, token)).Status);
        var directory = await App.GetAsync(host, Staff, owner);
        Assert.Contains("Unavailable", directory.Body);
        Assert.DoesNotContain("Beta House", directory.Body);
    }

    [Fact]
    public async Task ExpiredInvitationRequiresResendAndDeclineClosesTheNewLink()
    {
        var shop = await App.OnboardTenantAsync("Bella Studio");
        string host = shop.Subdomain + ".localhost";
        string owner = (await App.LoginAsync(host, shop.Owner)).AccessToken;
        var person = await App.RegisterTailorAsync();
        string token = (await App.LoginAsync("localhost", person)).AccessToken;
        var invitation = await App.PostAsync(host, Staff + "/invitations",
            new { person.Email, roles = new[] { "Cutter" }, employmentType = "Contract" }, owner);
        var linkId = Link(invitation);
        await App.WithDbAsync(async db =>
        {
            var invite = await db.StaffInvitations.IgnoreQueryFilters().SingleAsync(row => row.LinkId == linkId);
            invite.ExpiresAtUtc = DateTime.UtcNow.AddMinutes(-1);
            await db.SaveChangesAsync();
        });
        Assert.Equal(HttpStatusCode.NotFound, (await App.PostAsync("localhost", Respond,
            new { linkId, action = "code" }, token)).Status);
        var renewed = await App.PostAsync(host, Staff + "/invitations/" + invitation.Str("id") + "/resend", bearer: owner);
        Assert.NotEqual(linkId, Link(renewed));
        linkId = Link(renewed);
        await App.PostAsync("localhost", Respond, new { linkId, action = "code" }, token);
        Assert.Equal(HttpStatusCode.OK, (await App.PostAsync("localhost", Respond,
            new { linkId, action = "decline", code = ReadCode() }, token)).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await App.PostAsync("localhost", Respond,
            new { linkId, action = "review" }, token)).Status);
    }

    private string ReadCode() => Factory.Emails.Messages.Last().TextBody.Split('\n').Single(line => line.Length == 8 && line.All(char.IsDigit));
    private static Guid Link(ApiResult result) => Guid.Parse(result.Str("link").Split('=').Last());
}
