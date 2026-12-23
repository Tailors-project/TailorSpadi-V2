using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;

namespace TailorSpadi.Infrastructure.Persistence;

public sealed class LocationDirectory(AppDbContext db) : ILocationDirectory
{
    private const string SeedRequired = """
        SELECT NOT EXISTS (SELECT FROM "NigerianStates")
            OR NOT EXISTS (SELECT FROM "NigerianCities") AS "Value"
        """;

    public async Task<List<StateLocations>> ReadAsync(CancellationToken cancellationToken)
    {
        if (await db.Database.SqlQueryRaw<bool>(SeedRequired).SingleAsync(cancellationToken))
        {
            await SeedAsync(cancellationToken);
        }

        return await db.Database.SqlQueryRaw<StateLocations>("""
            SELECT s."Name" AS "State",
                   ARRAY(SELECT c."Name" FROM "NigerianCities" c
                         WHERE c."State" = s."Name" ORDER BY c."Name") AS "Cities"
            FROM "NigerianStates" s ORDER BY s."Name"
            """).ToListAsync(cancellationToken);
    }

    private async Task SeedAsync(CancellationToken cancellationToken)
    {
        using var resource = typeof(LocationDirectory).Assembly.GetManifestResourceStream("nigerian-locations.json")
            ?? throw new InvalidOperationException("The Nigerian location seed is missing.");
        using var reader = new StreamReader(resource);
        string json = await reader.ReadToEndAsync(cancellationToken);
        await using var transaction = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(cancellationToken) : null;
        await db.Database.ExecuteSqlRawAsync(
            """LOCK TABLE "NigerianStates", "NigerianCities" IN SHARE ROW EXCLUSIVE MODE""", cancellationToken);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "NigerianStates" ("Name")
            SELECT entry->>'state' FROM jsonb_array_elements({json}::jsonb) entry
            WHERE NOT EXISTS (SELECT FROM "NigerianStates");
            INSERT INTO "NigerianCities" ("State", "Name")
            SELECT s."Name", city FROM jsonb_array_elements({json}::jsonb) entry
            JOIN "NigerianStates" s ON s."Name" = entry->>'state'
            CROSS JOIN LATERAL jsonb_array_elements_text(entry->'cities') city
            WHERE NOT EXISTS (SELECT FROM "NigerianCities");
            """, cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }
    }
}
