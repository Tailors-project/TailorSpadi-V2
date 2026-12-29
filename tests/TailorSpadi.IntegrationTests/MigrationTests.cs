using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using TailorSpadi.Domain.Commerce;
using TailorSpadi.Domain.Identity;
using TailorSpadi.Infrastructure.Persistence;
using TailorSpadi.IntegrationTests.Support;

namespace TailorSpadi.IntegrationTests;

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
