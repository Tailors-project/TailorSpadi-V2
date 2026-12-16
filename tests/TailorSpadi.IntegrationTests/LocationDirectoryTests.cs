using System.Net;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.IntegrationTests.Support;

namespace TailorSpadi.IntegrationTests;

public sealed class LocationDirectoryTests(PostgresFixture postgres) : DatabaseTestBase(postgres)
{
    [Fact]
    public async Task OnboardingDefaultsCountryAndChecksStateCityPair()
    {
        var owner = await App.RegisterTailorAsync();
        var session = await App.LoginAsync("localhost", owner);
        var business = new
        {
            businessName = "Ada Tailoring", description = "", phone = "+2348031234567", whatsApp = "",
            email = owner.Email, address = "", city = "Ikeja", state = "Lagos"
        };

        var saved = await App.PutAsync("localhost", "/api/onboarding/business", business, session.AccessToken);
        Assert.Equal(HttpStatusCode.OK, saved.Status);
        Assert.Equal("Nigeria", saved.Str("business", "country"));

        var invalid = await App.PutAsync("localhost", "/api/onboarding/business",
            business with { state = "Sokoto" }, session.AccessToken);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.Status);
        Assert.Equal("invalid_location", invalid.Code);

        await App.WithDbAsync(async db =>
        {
            var draft = await db.Tenants.SingleAsync();
            draft.City = "Previously saved locality";
            await db.SaveChangesAsync();
        });
        var legacy = await App.PutAsync("localhost", "/api/onboarding/business",
            business with { city = "Previously saved locality", description = "Updated" }, session.AccessToken);
        Assert.Equal(HttpStatusCode.OK, legacy.Status);
    }
    [Fact]
    public async Task CitiesAreRestoredOnlyWhenTheTableIsEmpty()
    {
        var initial = await App.GetAsync("localhost", "/api/locations/nigeria");
        Assert.Equal(HttpStatusCode.OK, initial.Status);
        Assert.Equal(37, initial.Json.GetArrayLength());

        await App.WithDbAsync(async db =>
            await db.Database.ExecuteSqlRawAsync("""DELETE FROM "NigerianCities" WHERE "State" = 'Lagos'"""));
        var partial = await App.GetAsync("localhost", "/api/locations/nigeria");
        Assert.Empty(partial.Json.EnumerateArray().Single(row => row.GetProperty("state").GetString() == "Lagos")
            .GetProperty("cities").EnumerateArray());

        await App.WithDbAsync(async db => await db.Database.ExecuteSqlRawAsync("""DELETE FROM "NigerianCities" """));
        var restored = await App.GetAsync("localhost", "/api/locations/nigeria");
        Assert.Equal(initial.Body, restored.Body);
    }
}
