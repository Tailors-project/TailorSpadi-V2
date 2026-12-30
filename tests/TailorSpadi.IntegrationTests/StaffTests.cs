using System.Net;
using Microsoft.Extensions.DependencyInjection;
using TailorSpadi.Application.Features.Staff;
using TailorSpadi.Application.Features.Commerce;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.IntegrationTests.Support;

namespace TailorSpadi.IntegrationTests;

public sealed class StaffTests(PostgresFixture postgres) : DatabaseTestBase(postgres)
{
    [Fact]
    public async Task PersonalEmailRequiresPasswordAndAddressBoundCodeThenRevokesBothSessions()
    {
        var shop = await App.OnboardTenantAsync("Personal Shop");
        string host = shop.Subdomain + ".localhost";
        var person = await App.RegisterCustomerAsync(host);
        string token = (await App.LoginAsync("localhost", person)).AccessToken;
        string customer = (await App.LoginAsync(host, person)).AccessToken;
        const string path = "/api/auth/profile";
        const string change = path + "/email";
        const string email = "changed@example.com";
        Assert.Equal(HttpStatusCode.BadRequest, (await App.PostAsync("localhost", change, new { email, password = "wrong" }, token)).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await App.PostAsync("localhost", change, new { shop.Owner.Email, person.Password }, token)).Status);
        Assert.Equal(HttpStatusCode.OK, (await App.PostAsync("localhost", change, new { email, person.Password }, token)).Status);
        var message = Factory.Emails.Messages.Last();
        Assert.Equal(email, message.To);
        string code = message.TextBody.Split("Your code is ")[1][..8];
        Assert.Equal(person.Email, (await App.GetAsync(host, path, customer)).Str("email"));
        Assert.Equal(HttpStatusCode.BadRequest, (await App.PostAsync("localhost", change, new { email = "different@example.com", code }, token)).Status);
        Assert.Equal(HttpStatusCode.OK, (await App.PostAsync("localhost", change, new { email, code }, token)).Status);
        Assert.Equal(person.Email, Factory.Emails.Messages.Last().To);
        Assert.Equal(HttpStatusCode.Unauthorized, (await App.GetAsync(host, path, customer)).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await App.GetAsync("localhost", path, token)).Status);
        await App.LoginAsync(host, new Account(email, person.Password));
    }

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
        Assert.Equal(HttpStatusCode.OK, (await App.UploadAsync("localhost", "/api/auth/profile/photo",
            TestImages.Png(), "mine.png", "image/png", token)).Status);
        var accept = new { linkId, action = "accept", code, copyPhoto = true, workPhone = "08012345678" };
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
        Assert.Equal(HttpStatusCode.OK, (await App.GetAsync("localhost", photo, token)).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await App.PutAsync("localhost", "/api/auth/profile",
            new { firstName = "Updated", lastName = "Person" }, token)).Status);
        Assert.Equal(shop.Owner.Email, Factory.Emails.Messages.Last().To);
        Factory.Emails.CancelNextSend();
        Assert.Equal(HttpStatusCode.NoContent, (await App.PutAsync("localhost", "/api/auth/profile",
            new { firstName = "Updated", lastName = "Person Two" }, token)).Status);
        await App.WithDbAsync(async db => Assert.True(await db.AuditLog.AnyAsync(row => row.Action == "user.notice-failed")));
        Assert.Contains("Updated Person Two", (await App.GetAsync(host, Staff, owner)).Body);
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

    [Fact]
    public async Task RolePreviewRequiresConfirmationAndRestrictionsApplyToTheCurrentSession()
    {
        var shop = await App.OnboardTenantAsync("Access Studio");
        string host = shop.Subdomain + ".localhost";
        string owner = (await App.LoginAsync(host, shop.Owner)).AccessToken;
        var person = await App.RegisterTailorAsync();
        string token = (await App.LoginAsync("localhost", person)).AccessToken;
        var invitation = await App.PostAsync(host, Staff + "/invitations",
            new { person.Email, roles = new[] { "Cutter" }, employmentType = "Contract" }, owner);
        var linkId = Link(invitation);
        await App.PostAsync("localhost", Respond, new { linkId, action = "code" }, token);
        await App.PostAsync("localhost", Respond, new { linkId, action = "accept", code = ReadCode(), workPhone = "08012345678" }, token);
        string employee = (await App.LoginAsync(host, person)).AccessToken;
        const string path = Staff + "/access";
        var state = await App.GetAsync(host, path, owner);
        string version = state.Str("version");
        string member = state.Json.GetProperty("members")[0].GetProperty("id").GetString()!;
        var edit = new { version, name = "Cutter", permissions = new[] { "EditStaff", "ManageInternalNotes" } };
        Assert.Equal(HttpStatusCode.Conflict, (await App.PostAsync(host, path,
            new { version, edit.name, edit.permissions, create = true }, owner)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await App.PostAsync(host, path, edit, employee)).Status);
        var preview = await App.PostAsync(host, path, edit, owner);
        Assert.Contains("ViewStaff", preview.Body);
        Assert.Equal(HttpStatusCode.Forbidden, (await App.GetAsync(host, Staff, employee)).Status);
        var confirm = new { version, edit.name, edit.permissions, confirmation = preview.Str("confirmation") };
        Assert.Equal(HttpStatusCode.OK, (await App.PostAsync(host, path, confirm, owner)).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await App.PostAsync(host, path, confirm, owner)).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await App.PostAsync(host, $"{Staff}/{member}/profile",
            new { workPhone = "08012345678", internalNotes = "Hidden review" }, owner)).Status);
        var directory = await App.GetAsync(host, Staff, employee);
        Assert.Equal(HttpStatusCode.OK, directory.Status);
        Assert.DoesNotContain("Hidden review", directory.Body);
        version = (await App.GetAsync(host, path, owner)).Str("version");
        var restrict = new { version, member, name = "", roles = new[] { "Cutter" }, permissions = new[] { "EditStaff" },
            restrictions = new[] { "ViewStaff" } };
        preview = await App.PostAsync(host, path, restrict, owner);
        var confirmed = new { version, member, restrict.name, restrict.roles, restrict.permissions, restrict.restrictions,
            confirmation = preview.Str("confirmation") };
        Assert.Equal(HttpStatusCode.OK, (await App.PostAsync(host, path, confirmed, owner)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await App.GetAsync(host, Staff, employee)).Status);
    }

    [Fact]
    public async Task RetiringCustomRoleRequiresReplacementAndRenewsPendingInvitations()
    {
        var shop = await App.OnboardTenantAsync("Role Studio");
        string host = shop.Subdomain + ".localhost";
        string owner = (await App.LoginAsync(host, shop.Owner)).AccessToken;
        const string path = Staff + "/access";
        string version = (await App.GetAsync(host, path, owner)).Str("version");
        string name = "Desk assistant";
        string[] permissions = ["ViewStaff"];
        var preview = await App.PostAsync(host, path, new { version, name, permissions, create = true }, owner);
        Assert.Equal(HttpStatusCode.OK, (await App.PostAsync(host, path,
            new { version, name, permissions, create = true, confirmation = preview.Str("confirmation") }, owner)).Status);
        var person = await App.RegisterTailorAsync();
        var invitation = await App.PostAsync(host, Staff + "/invitations",
            new { person.Email, roles = new[] { name }, employmentType = "Contract" }, owner);
        var original = Link(invitation);
        version = (await App.GetAsync(host, path, owner)).Str("version");
        Assert.Equal(HttpStatusCode.Conflict, (await App.PostAsync(host, path, new { version, name, permissions, disabled = true }, owner)).Status);
        const string replacement = "Receptionist";
        preview = await App.PostAsync(host, path, new { version, name, permissions, disabled = true, replacement }, owner);
        Assert.Equal(1, preview.Json.GetProperty("pendingCount").GetInt32());
        var change = new { version, name, permissions, disabled = true, replacement, confirmation = preview.Str("confirmation") };
        Assert.Equal(HttpStatusCode.OK, (await App.PostAsync(host, path, change, owner)).Status);
        var directory = await App.GetAsync(host, Staff, owner);
        Assert.DoesNotContain(original.ToString(), directory.Body);
        Assert.Contains(replacement, directory.Body);
        var token = (await App.LoginAsync("localhost", person)).AccessToken;
        Assert.Equal(HttpStatusCode.NotFound, (await App.PostAsync("localhost", Respond,
            new { linkId = original, action = "review" }, token)).Status);
    }

    [Fact]
    public async Task DelegationSeparatesPaymentsAndReportsAndRechecksAnExistingSession()
    {
        const string orders = "/api/backoffice/orders";
        const string customers = "/api/backoffice/customers";
        var shop = await App.OnboardTenantAsync("Work Studio");
        string host = shop.Subdomain + ".localhost";
        string owner = (await App.LoginAsync(host, shop.Owner)).AccessToken;
        var person = await App.RegisterTailorAsync();
        var token = (await App.LoginAsync("localhost", person)).AccessToken;
        var invite = await App.PostAsync(host, Staff + "/invitations",
            new { person.Email, roles = new[] { "Receptionist" }, employmentType = "Full-time" }, owner);
        var linkId = Link(invite);
        await App.PostAsync("localhost", Respond, new { linkId, action = "code" }, token);
        await App.PostAsync("localhost", Respond, new { linkId, action = "accept", code = ReadCode(), workPhone = "08012345678" }, token);
        string employee = (await App.LoginAsync(host, person)).AccessToken;
        string id = (await App.GetAsync("localhost", Personal, token)).Str("membership", "id");

        async Task Assign(string role, params string[] restrictions)
        {
            const string path = Staff + "/access";
            var version = (await App.GetAsync(host, path, owner)).Str("version");
            var roles = new[] { role };
            string[] permissions = [];
            var preview = await App.PostAsync(host, path, new { version, name = "", roles, member = id, permissions, restrictions }, owner);
            var confirmation = preview.Str("confirmation");
            var result = await App.PostAsync(host, path, new { version, name = "", roles, member = id, permissions, restrictions, confirmation }, owner);
            Assert.Equal(HttpStatusCode.OK, result.Status);
        }

        var customer = await App.PostAsync(host, customers,
            new { name = "Bisi", unit = "in", phone = "08012345678", email = "client@example.test" }, employee);
        Assert.Equal(HttpStatusCode.OK, customer.Status);
        var created = await App.PostAsync(host, orders, new WalkInOrderInput(Guid.NewGuid(), Guid.Parse(customer.Str("id")),
            [new WalkInGarment("Shirt", 5000, new DateOnly(2099, 1, 1), null, FabricProvider: "tailor")]), employee);
        Assert.Equal(HttpStatusCode.OK, created.Status);
        string path = orders + "/" + created.Str("id");
        var view = await App.GetAsync(host, path, employee);
        int revision = view.Json.GetProperty("revision").GetInt32();
        var payment = new PaymentInput(Guid.NewGuid(), revision, 1000, Note: "Do not print");
        var saved = await App.PostAsync(host, path + "/payments", payment, employee);
        Assert.Equal(HttpStatusCode.OK, saved.Status);
        var receipt = saved.Json.GetProperty("order").GetProperty("history")[0].GetProperty("id").GetGuid();
        string print = $"{path}/payments/{receipt}/receipt";
        var printed = await App.GetAsync(host, print, employee);
        Assert.Equal(HttpStatusCode.OK, printed.Status);
        Assert.DoesNotContain("Do not print", printed.Body);
        Assert.Equal(HttpStatusCode.Forbidden, (await App.PostAsync(host, path + "/payments", payment with { Corrects = receipt }, employee)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await App.PostAsync(host, path + "/changes",
            new ChangeInput(Guid.NewGuid(), revision, "Discount", Amount: 50), employee)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await App.GetAsync(host, orders + "/reports", employee)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await App.GetAsync(host, "/api/backoffice/catalog/styles", employee)).Status);

        Assert.Equal(HttpStatusCode.Forbidden, (await App.GetAsync(host, orders + "/dashboard", employee)).Status);
        await Assign("Manager");
        var dashboard = await App.GetAsync(host, orders + "/dashboard?detail=received", employee);
        Assert.Equal(HttpStatusCode.OK, dashboard.Status);
        Assert.Empty(dashboard.Json.GetProperty("rows").EnumerateArray());
        Assert.False(dashboard.Json.GetProperty("figures").TryGetProperty("value", out _));
        var report = await App.GetAsync(host, orders + "/reports", employee);
        Assert.Equal(HttpStatusCode.OK, report.Status);
        Assert.DoesNotContain("5000", report.Body);
        Assert.DoesNotContain("payments", report.Body);
        Assert.Equal(HttpStatusCode.Forbidden, (await App.GetAsync(host, orders + "/payments", employee)).Status);
        Assert.Equal(HttpStatusCode.OK, (await App.GetAsync(host, "/api/backoffice/catalog/styles", employee)).Status);
        Assert.Equal(HttpStatusCode.OK, (await App.GetAsync(host, orders + "/workshop", employee)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await App.PutAsync(host, orders + "/payments/settings", new PaymentSettings(false, null, 0), employee)).Status);

        await Assign("Manager", "ViewBalances", "ViewCustomers");
        var limited = await App.GetAsync(host, path, employee);
        Assert.Equal(HttpStatusCode.OK, limited.Status);
        var search = await App.GetAsync(host, orders + "/workshop?search=08012345678", employee);
        Assert.Equal(0, search.Json.GetProperty("rows").GetArrayLength());
        Assert.DoesNotContain("client@example.test", limited.Body);
        Assert.DoesNotContain("08012345678", limited.Body);
        Assert.DoesNotContain("payments", limited.Body);
        Assert.Equal(HttpStatusCode.Forbidden, (await App.GetAsync(host, print, employee)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await App.PostAsync(host, path + "/payments", payment, employee)).Status);
        await Assign("Cutter");
        foreach (var url in new[] { customers, orders, path, orders + "/workshop", orders + "/reports", "/api/backoffice/catalog/styles" })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await App.GetAsync(host, url, employee)).Status);
        }
        var other = await App.OnboardTenantAsync("Other Studio");
        Assert.Equal(HttpStatusCode.Unauthorized, (await App.GetAsync(other.Subdomain + ".localhost", path, employee)).Status);
    }

    [Fact]
    public async Task OnlyTheAssignedSupervisorCanRecommendAndOnlyTheOwnerCanComplete()
    {
        var shop = await App.OnboardTenantAsync("Supervision Studio");
        string host = shop.Subdomain + ".localhost";
        string owner = (await App.LoginAsync(host, shop.Owner)).AccessToken;
        const string path = Staff + "/training";
        async Task<string> Join(string role, string type)
        {
            var person = await App.RegisterTailorAsync();
            string token = (await App.LoginAsync("localhost", person)).AccessToken;
            var invite = await App.PostAsync(host, Staff + "/invitations",
                new { person.Email, roles = new[] { role }, employmentType = type }, owner);
            var linkId = Link(invite);
            await App.PostAsync("localhost", Respond, new { linkId, action = "code" }, token);
            await App.PostAsync("localhost", Respond,
                new { linkId, action = "accept", code = ReadCode(), workPhone = "08012345678" }, token);
            return (await App.LoginAsync(host, person)).AccessToken;
        }
        string supervisor = await Join("Cutter", "Contract");
        await Join("Learner", "Apprentice");
        var state = await App.GetAsync(host, Staff + "/access", owner);
        var edit = new { version = state.Str("version"), name = "Cutter", permissions = new[] { "SuperviseLearners" } };
        var preview = await App.PostAsync(host, Staff + "/access", edit, owner);
        var save = new { edit.version, edit.name, edit.permissions, confirmation = preview.Str("confirmation") };
        Assert.Equal(HttpStatusCode.OK, (await App.PostAsync(host, Staff + "/access", save, owner)).Status);
        var directory = await App.GetAsync(host, path, owner);
        var trainer = directory.Json.GetProperty("supervisors")[0].GetProperty("id");
        Assert.Empty((await App.GetAsync(host, path, supervisor)).Json.GetProperty("learners").EnumerateArray());
        async Task<HttpStatusCode> Change(string actor, string action, string expected = "2025-01-01")
        {
            var row = (await App.GetAsync(host, path, owner)).Json.GetProperty("learners")[0];
            return (await App.PostAsync(host, path + "/" + row.GetProperty("id").GetString(), new
            {
                revision = row.GetProperty("revision"), action, start = "2024-01-01", expected,
                specialization = "Sewing", text = "Assessment", skills = "Cutting", supervisor = trainer
            }, actor)).Status;
        }
        Assert.Equal(HttpStatusCode.NotFound, await Change(supervisor, "recommend"));
        Assert.Equal(HttpStatusCode.OK, await Change(owner, "plan"));
        Assert.Equal(HttpStatusCode.Forbidden, await Change(owner, "release"));
        Assert.Equal(HttpStatusCode.OK, await Change(supervisor, "recommend"));
        Assert.Equal(HttpStatusCode.Forbidden, await Change(supervisor, "release"));
        Assert.Equal(HttpStatusCode.OK, await Change(owner, "return"));
        Assert.Equal(HttpStatusCode.OK, await Change(supervisor, "recommend"));
        Assert.Equal(HttpStatusCode.OK, await Change(owner, "extend", "2026-01-01"));
        Assert.Equal(HttpStatusCode.Forbidden, await Change(owner, "release"));
        Assert.Equal(HttpStatusCode.OK, await Change(supervisor, "recommend"));
        Assert.Equal(HttpStatusCode.OK, await Change(owner, "release"));
        Assert.Empty((await App.GetAsync(host, path, supervisor)).Json.GetProperty("learners").EnumerateArray());
    }

    [Theory]
    [InlineData("accept")]
    [InlineData("decline")]
    [InlineData("expire")]
    [InlineData("release")]
    public async Task LearnerCompletionRequiresOwnerAndRevokesShopAccess(string decision)
    {
        var shop = await App.OnboardTenantAsync("Learning Studio");
        string host = shop.Subdomain + ".localhost";
        string owner = (await App.LoginAsync(host, shop.Owner)).AccessToken;
        var person = await App.RegisterTailorAsync();
        string token = (await App.LoginAsync("localhost", person)).AccessToken;
        var invitation = await App.PostAsync(host, Staff + "/invitations",
            new { person.Email, roles = new[] { "Learner" }, employmentType = "Apprentice" }, owner);
        var linkId = Link(invitation);
        await App.PostAsync("localhost", Respond, new { linkId, action = "code" }, token);
        var joined = await App.PostAsync("localhost", Respond,
            new { linkId, action = "accept", code = ReadCode(), workPhone = "08012345678" }, token);
        string employee = (await App.LoginAsync(host, person)).AccessToken;
        const string path = Staff + "/training";
        async Task<System.Text.Json.JsonElement> Record() =>
            (await App.GetAsync(host, path, owner)).Json.GetProperty("learners")[0];
        var row = await Record();
        string id = row.GetProperty("id").GetString()!;
        string url = path + "/" + id;
        async Task<ApiResult> Change(string action, string actor, string? taskId = null) =>
            await App.PostAsync(host, url, new
            {
                revision = (await Record()).GetProperty("revision"), action, taskId, start = "2024-01-01", expected = "2024-12-31",
                specialization = "Sewing", text = "Finished seams", skills = "Hemming", roles = new[] { "Cutter" }, employmentType = "Contract"
            }, actor);
        Assert.Equal(HttpStatusCode.OK, (await Change("plan", owner)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await Change("release", employee)).Status);
        Assert.Equal(HttpStatusCode.OK, (await Change("task", owner)).Status);
        string task = (await Record()).GetProperty("training").GetProperty("tasks")[0].GetProperty("id").GetString()!;
        Assert.Equal(HttpStatusCode.OK, (await Change("submit", employee, task)).Status);
        Assert.Equal(HttpStatusCode.OK, (await Change("review", owner, task)).Status);
        Assert.Equal(HttpStatusCode.OK, (await Change(decision == "release" ? "release" : "offer", owner)).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await App.GetAsync(host, path, employee)).Status);
        if (decision == "expire")
        {
            await App.WithDbAsync(async db =>
            {
                var job = await db.StaffEmployments.IgnoreQueryFilters().SingleAsync();
                var training = Training.Read(job);
                Assert.Equal(TimeSpan.FromDays(7), training.Offer!.ExpiresAtUtc - training.Offer.OfferedAtUtc);
                training.Offer = training.Offer with { ExpiresAtUtc = DateTime.UtcNow.AddMinutes(-1) };
                training.Store(job);
                await db.SaveChangesAsync();
            });
            using var scope = Factory.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<LearnerManagement>().ExpireAsync(CancellationToken.None);
        }
        else if (decision != "release")
        {
            Assert.Equal(HttpStatusCode.Conflict, (await App.PostAsync(host, Staff + "/" + id + "/reactivate", new { }, owner)).Status);
            Assert.Contains("Review offer", Factory.Emails.Messages.Last().HtmlBody);
            Assert.Contains("Cutter", (await App.GetAsync("localhost", Personal, token)).Body);
            string response = Personal + "/" + id + "/offer/" + decision;
            Assert.Equal(HttpStatusCode.NotFound, (await App.PostAsync("localhost", response, new { }, shop.PlatformToken)).Status);
            Assert.Equal(HttpStatusCode.NoContent, (await App.PostAsync("localhost", response, new { }, token)).Status);
            Assert.Equal(HttpStatusCode.NotFound, (await App.PostAsync("localhost", response, new { }, token)).Status);
        }
        var membership = (await App.GetAsync("localhost", Personal, token)).Json.GetProperty("membership");
        if (decision == "accept")
        {
            Assert.Equal(joined.Str("staffId"), membership.GetProperty("staffId").GetString());
            Assert.Equal("Contract", membership.GetProperty("employmentType").GetString());
            Assert.Equal("Cutter", membership.GetProperty("roles")[0].GetString());
        }
        else
        {
            Assert.Equal(System.Text.Json.JsonValueKind.Null, membership.ValueKind);
        }
        Assert.Equal("Finished seams", (await Record()).GetProperty("training").GetProperty("assessment").GetString());
    }

    [Fact]
    public async Task AssignedWorkIsPrivateAndEnforcesBlockingOverlapAndRelease()
    {
        var shop = await App.OnboardTenantAsync("Production House");
        string host = shop.Subdomain + ".localhost";
        string owner = (await App.LoginAsync(host, shop.Owner)).AccessToken;
        const string orders = "/api/backoffice/orders";
        async Task<(string Token, Guid Id)> Join(string role)
        {
            var person = await App.RegisterTailorAsync();
            var personal = (await App.LoginAsync("localhost", person)).AccessToken;
            var invitation = await App.PostAsync(host, Staff + "/invitations",
                new { person.Email, roles = new[] { role }, employmentType = "Contract" }, owner);
            var linkId = Link(invitation);
            await App.PostAsync("localhost", Respond, new { linkId, action = "code" }, personal);
            await App.PostAsync("localhost", Respond,
                new { linkId, action = "accept", code = ReadCode(), workPhone = "08012345678" }, personal);
            var membership = await App.GetAsync("localhost", Personal, personal);
            return ((await App.LoginAsync(host, person)).AccessToken, Guid.Parse(membership.Str("membership", "id")));
        }
        var cutter = await Join("Cutter");
        var helper = await Join("Cutter");
        var sewer = await Join("Tailor/Sewer");
        var customer = await App.PostAsync(host, "/api/backoffice/customers",
            new { name = "Private customer", unit = "in", phone = "08012345678" }, owner);
        var created = await App.PostAsync(host, orders, new WalkInOrderInput(Guid.NewGuid(), Guid.Parse(customer.Str("id")),
            [new WalkInGarment("Shirt", 5000, new DateOnly(2099, 1, 12), "Red buttons", FabricProvider: "tailor", Quantity: 2)]), owner);
        string path = orders + "/" + created.Str("id");
        async Task<int> Revision() => (await App.GetAsync(host, path, owner)).Json.GetProperty("revision").GetInt32();
        async Task<ApiResult> Update(string actor, string action, string stage = "Cutting", Guid? employee = null,
            Guid? issue = null, string? priority = null, DateOnly? deadline = null) =>
            await App.PostAsync(host, path + "/tasks", new WorkInput(await Revision(), [new(0, stage)], action, employee,
                Note: "Internal detail", Category: "Other", Blocking: true, Issue: issue, Priority: priority, Deadline: deadline), actor);
        async Task<ApiResult> Mine(string actor) => await App.GetAsync(host, orders + "/tasks", actor);
        Assert.Empty((await Mine(cutter.Token)).Json.GetProperty("tasks").EnumerateArray());
        Assert.Equal(HttpStatusCode.Forbidden, (await App.GetAsync(host, orders + "/tasks?all=true", cutter.Token)).Status);
        var mixed = await App.PostAsync(host, path + "/tasks", new WorkInput(await Revision(),
            [new(0, "Cutting"), new(0, "Sewing")], "assign", cutter.Id), owner);
        Assert.True(mixed.Status == HttpStatusCode.OK, mixed.Body);
        Assert.Equal(1, mixed.Json.GetProperty("updated").GetInt32());
        async Task<int> Total(string key) => (await App.GetAsync(host, orders + "/dashboard", owner))
            .Json.GetProperty("figures").GetProperty(key).GetInt32();
        Assert.Equal(9, await Total("unassigned"));
        var mine = await Mine(cutter.Token);
        Assert.Contains("Red buttons", mine.Body);
        Assert.DoesNotContain("Private customer", mine.Body);
        Assert.DoesNotContain("08012345678", mine.Body);
        Assert.DoesNotContain("price", mine.Body);
        Assert.Equal(HttpStatusCode.OK, (await Update(owner, "assist", employee: helper.Id)).Status);
        Assert.Equal(1, await Total("workload"));
        Assert.Equal(HttpStatusCode.Forbidden, (await Update(helper.Token, "complete")).Status);
        Assert.Equal(HttpStatusCode.OK, (await Update(owner, "assign", "Sewing", sewer.Id)).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await Update(sewer.Token, "start", "Sewing")).Status);
        Assert.Equal(HttpStatusCode.OK, (await Update(owner, "orderPriority", priority: "Urgent")).Status);
        Assert.Equal(HttpStatusCode.OK, (await Update(owner, "taskPriority", priority: "Normal")).Status);
        Assert.Contains("Normal", (await Mine(cutter.Token)).Body);
        Assert.Contains("Urgent", (await Mine(sewer.Token)).Body);
        Assert.Equal(HttpStatusCode.BadRequest, (await Update(owner, "deadline", deadline: new DateOnly(2099, 1, 15))).Status);
        Assert.Equal(HttpStatusCode.OK, (await Update(owner, "deadline", deadline: new DateOnly(2099, 1, 10))).Status);
        var dates = await App.GetAsync(host, path + "/task-dates?garment=0&date=2099-01-08", owner);
        Assert.Contains("2099-01-10", dates.Body);
        var reschedule = new ChangeInput(Guid.NewGuid(), await Revision(), "Reschedule", 0, "Earlier", Date: new DateOnly(2099, 1, 8));
        Assert.Equal(HttpStatusCode.BadRequest, (await App.PostAsync(host, path + "/changes", reschedule, owner)).Status);
        Assert.Equal(HttpStatusCode.OK, (await App.PostAsync(host, path + "/changes", reschedule with { Confirmed = true }, owner)).Status);
        Assert.Contains("2099-01-08", (await Mine(cutter.Token)).Body);
        Assert.Equal(HttpStatusCode.OK, (await Update(cutter.Token, "start")).Status);
        Assert.Equal(HttpStatusCode.OK, (await Update(helper.Token, "issue")).Status);
        Assert.Equal(1, await Total("blocked"));
        var issue = (await Mine(helper.Token)).Json.GetProperty("tasks")[0].GetProperty("issues")[0].GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.BadRequest, (await Update(cutter.Token, "complete")).Status);
        Assert.Equal(HttpStatusCode.OK, (await Update(owner, "overlap", "Sewing")).Status);
        Assert.Equal(HttpStatusCode.OK, (await Update(sewer.Token, "complete", "Sewing")).Status);
        var order = await App.GetAsync(host, path, owner);
        Assert.Equal("Cutting", order.Json.GetProperty("garments")[0].GetProperty("stage").GetString());
        Assert.DoesNotContain("Internal detail", order.Body);
        Assert.Equal(HttpStatusCode.OK, (await Update(helper.Token, "resolve", issue: issue)).Status);
        Assert.Equal(HttpStatusCode.OK, (await Update(cutter.Token, "complete")).Status);
        Assert.Equal(HttpStatusCode.OK, (await Update(owner, "assign", "Fitting", sewer.Id)).Status);
        // Scheduling rights and assigned fittings do not permit completing another person's fitting.
        string version = (await App.GetAsync(host, Staff + "/access", owner)).Str("version");
        var edit = new
        {
            version, member = helper.Id, name = "", roles = new[] { "Cutter" },
            permissions = new[] { "AssignWork", "ManageProduction", "ManageAssignedFittings" }
        };
        var preview = await App.PostAsync(host, Staff + "/access", edit, owner);
        var save = new { edit.version, edit.member, edit.name, edit.roles, edit.permissions, confirmation = preview.Str("confirmation") };
        Assert.Equal(HttpStatusCode.OK, (await App.PostAsync(host, Staff + "/access", save, owner)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await Update(helper.Token, "complete", "Fitting")).Status);
        Assert.Equal(HttpStatusCode.OK, (await App.PostAsync(host, path + "/stages",
            new StageInput(await Revision(), [new(1)], "Fitting"), owner)).Status);
        foreach (int garment in new[] { 0, 1 })
        {
            var bypass = new StageInput(await Revision(), [new(garment)], "Finishing");
            Assert.Equal(HttpStatusCode.Forbidden, (await App.PostAsync(host, path + "/stages", bypass, helper.Token)).Status);
        }
        Assert.Equal(HttpStatusCode.OK, (await Update(sewer.Token, "request", "Fitting")).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await Update(sewer.Token, "complete", "Fitting")).Status);
        Assert.Equal(HttpStatusCode.OK, (await Update(owner, "decline", "Fitting")).Status);
        Assert.Equal(HttpStatusCode.OK, (await Update(sewer.Token, "correct", "Fitting")).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await App.PostAsync(host, Staff + "/" + sewer.Id + "/remove", new { }, owner)).Status);
        var tasks = (await App.GetAsync(host, orders + "/tasks?all=true", owner)).Json.GetProperty("tasks");
        Assert.Equal(System.Text.Json.JsonValueKind.Null, tasks[1].GetProperty("primary").ValueKind);
        Assert.Equal(System.Text.Json.JsonValueKind.Null, tasks[2].GetProperty("primary").ValueKind);
    }

    private string ReadCode() => Factory.Emails.Messages.Last().TextBody.Split('\n').Single(line => line.Length == 8 && line.All(char.IsDigit));
    private static Guid Link(ApiResult result) => Guid.Parse(result.Str("link").Split('=').Last());
}
