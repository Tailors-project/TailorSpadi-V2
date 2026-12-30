using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using TailorSpadi.Application.Features.Commerce;
using TailorSpadi.Domain.Commerce;
using TailorSpadi.Domain.Identity;
using TailorSpadi.Infrastructure.Persistence;
using TailorSpadi.IntegrationTests.Support;

namespace TailorSpadi.IntegrationTests;

public sealed class PhaseFourUpgradeTests(PostgresFixture postgres) : DatabaseTestBase(postgres)
{
    [Fact]
    public async Task PhaseThreeBusinessAndManualReceiptSurviveRepeatedMigrationWithoutActivation()
    {
        var shop = await App.OnboardTenantAsync();
        var host = shop.Subdomain + ".localhost";
        var owner = (await App.LoginAsync(host, shop.Owner)).AccessToken;
        var customer = await App.PostAsync(host, "/api/backoffice/customers", new { name = "Ada", unit = "in" }, owner);
        const string orders = "/api/backoffice/orders";
        var created = await App.PostAsync(host, orders, new WalkInOrderInput(Guid.NewGuid(), Guid.Parse(customer.Str("id")),
            [new WalkInGarment("Coat", 5000, new DateOnly(2099, 6, 1), null, FabricProvider: "tailor")]), owner);
        var orderId = Guid.Parse(created.Str("id"));
        var path = orders + "/" + orderId;
        var revision = (await App.GetAsync(host, path, owner)).Json.GetProperty("revision").GetInt32();
        var receipt = await App.PostAsync(host, path + "/payments", new PaymentInput(Guid.NewGuid(), revision, 1500), owner);
        Assert.Equal(System.Net.HttpStatusCode.OK, receipt.Status);

        await App.WithDbAsync(async db =>
        {
            var original = await db.Tenants.AsNoTracking().SingleAsync(t => t.Id == shop.TenantId);
            var order = await db.Orders.IgnoreQueryFilters().AsNoTracking().SingleAsync(o => o.Id == orderId);
            Assert.False(string.IsNullOrEmpty(order.PaymentsJson));
            // Use only this disposable test database. Remove Phase 4 columns before exercising the upgrade.
            const string phaseThree = "20261225031144_NotificationMembership";
            await db.GetService<IMigrator>().MigrateAsync(phaseThree);
            Assert.Equal(phaseThree, (await db.Database.GetAppliedMigrationsAsync()).Last());
            await db.Database.MigrateAsync();
            await db.Database.MigrateAsync();

            var upgraded = await db.Tenants.SingleAsync(t => t.Id == shop.TenantId);
            Assert.Equal(original.Subdomain, upgraded.Subdomain);
            Assert.Equal(original.CreatedByUserId, upgraded.CreatedByUserId);
            Assert.Equal(original.BusinessName, upgraded.BusinessName);
            Assert.Equal(original.PrimaryColor, upgraded.PrimaryColor);
            Assert.Equal(original.MeasurementSettingsJson, upgraded.MeasurementSettingsJson);
            Assert.True(upgraded.LaunchEligible);
            Assert.Null(upgraded.SubscriptionJson);
            Assert.False(await db.PlanCatalogs.AnyAsync(c => c.ActivatedAtUtc != null));
            var saved = await db.Orders.IgnoreQueryFilters().SingleAsync(o => o.Id == orderId);
            Assert.Equal(order.ItemsJson, saved.ItemsJson);
            Assert.Equal(order.PaymentsJson, saved.PaymentsJson);
            Assert.Equal(order.WalkInId, saved.WalkInId);
            Assert.Equal(order.Total, saved.Total);
        });
        var fresh = (await App.LoginAsync(host, shop.Owner)).AccessToken;
        Assert.Equal(System.Net.HttpStatusCode.OK, (await App.GetAsync(host, path, fresh)).Status);
    }
}

/// <summary>Applies the committed migrations to an empty database; fails until InitialIdentityAndTenancy exists.</summary>
[Collection(DatabaseCollection.Name)]
[Trait("Category", "Database")]
public sealed class MigrationTests(PostgresFixture postgres)
{
    [Fact]
    public async Task PhaseTwoSchemaPreservesExistingCustomersAndEnablesMeasurementProfiles()
    {
        string connectionString = await postgres.CreateDatabaseAsync();
        await using var factory = new ApiFactory(connectionString);
        using IServiceScope scope = factory.Services.CreateScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        string previous = db.Database.GetMigrations().Single(name =>
            name.EndsWith("EnforceIdentityRelationships", StringComparison.Ordinal));
        await db.GetService<IMigrator>().MigrateAsync(previous);

        var existing = new User
        {
            Id = Guid.NewGuid(),
            Email = "returning@example.test",
            NormalizedEmail = "RETURNING@EXAMPLE.TEST",
            FirstName = "Ada",
            LastName = "Okafor",
            CreatedAtUtc = DateTime.UtcNow
        };
        // Seed the historical schema without referencing columns introduced by later migrations.
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "Users" ("Id", "Email", "NormalizedEmail", "Phone", "FirstName", "LastName",
                "PasswordHash", "SecurityStamp", "IsActive", "EmailConfirmed", "IsPlatformAdmin", "CreatedAtUtc", "FailedLoginCount")
            VALUES ({existing.Id}, {existing.Email}, {existing.NormalizedEmail}, '', 'Ada', 'Okafor', '', {existing.SecurityStamp},
                true, true, false, {existing.CreatedAtUtc}, 0),
                ({Guid.NewGuid()}, 'seed@example.test', 'SEED@EXAMPLE.TEST', '', 'Platform', 'Admin', '', {User.NewSecurityStamp()},
                true, true, true, {existing.CreatedAtUtc}, 0)
            """);

        await db.Database.MigrateAsync();
        db.ChangeTracker.Clear();
        Assert.Equal(AdminRole.Super, (await db.Users.SingleAsync(user => user.IsPlatformAdmin)).AdminRole);
        Assert.Null((await db.Users.SingleAsync(user => user.Id == existing.Id)).AdminRole);
        Assert.Equal("Ada", (await db.Users.SingleAsync(user => user.Id == existing.Id)).FirstName);
        db.MeasurementProfiles.Add(new MeasurementProfile { UserId = existing.Id, Name = "Everyday" });
        await db.SaveChangesAsync();
        Assert.Equal(1, await db.MeasurementProfiles.CountAsync(profile => profile.UserId == existing.Id));
        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task InitialIdentityAndTenancyMigrationAppliesAndMatchesTheModel()
    {
        string connectionString = await postgres.CreateDatabaseAsync();
        await using var factory = new ApiFactory(connectionString);
        using IServiceScope scope = factory.Services.CreateScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.Contains(db.Database.GetMigrations(), name => name.EndsWith("InitialIdentityAndTenancy", StringComparison.Ordinal));
        await db.Database.MigrateAsync();
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.False(db.Database.HasPendingModelChanges());

        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT count(*) FROM pg_indexes WHERE indexname ILIKE '%NormalizedEmail%' OR indexname ILIKE '%Subdomain%'", connection);
        Assert.True((long)(await command.ExecuteScalarAsync())! >= 2);
    }
}
