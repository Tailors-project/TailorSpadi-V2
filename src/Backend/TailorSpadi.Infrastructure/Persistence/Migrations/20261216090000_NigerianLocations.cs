using System.Text.Json;
using TailorSpadi.Application.Abstractions;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace TailorSpadi.Infrastructure.Persistence.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261216090000_NigerianLocations")]
public sealed class NigerianLocations : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE TABLE "NigerianStates" ("Name" text PRIMARY KEY);
            CREATE TABLE "NigerianCities" (
                "State" text NOT NULL REFERENCES "NigerianStates" ("Name"),
                "Name" text NOT NULL,
                PRIMARY KEY ("State", "Name")
            );
            """);
        using var resource = typeof(NigerianLocations).Assembly.GetManifestResourceStream("nigerian-locations.json")
            ?? throw new InvalidOperationException("The Nigerian location seed is missing.");
        var states = JsonSerializer.Deserialize<List<StateLocations>>(resource, JsonSerializerOptions.Web)
            ?? throw new InvalidOperationException("The Nigerian location seed is empty.");
        foreach (var state in states)
        {
            migrationBuilder.InsertData("NigerianStates", ["Name"], ["text"], [state.State]);
            foreach (var city in state.Cities)
            {
                migrationBuilder.InsertData("NigerianCities", ["State", "Name"], ["text", "text"], [state.State, city]);
            }
        }
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""DROP TABLE "NigerianCities", "NigerianStates";""");
}
