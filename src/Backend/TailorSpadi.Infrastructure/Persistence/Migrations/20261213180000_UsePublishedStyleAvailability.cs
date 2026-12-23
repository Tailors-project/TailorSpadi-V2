using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace TailorSpadi.Infrastructure.Persistence.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261213180000_UsePublishedStyleAvailability")]
public partial class UsePublishedStyleAvailability : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""
            UPDATE "CatalogStyles"
            SET "Orderable" = ("PublishedJson"::jsonb ->> 'Available')::boolean
            WHERE "PublishedJson" IS NOT NULL
              AND "Orderable" IS DISTINCT FROM ("PublishedJson"::jsonb ->> 'Available')::boolean;
            """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""
            UPDATE "CatalogStyles"
            SET "Orderable" = ("PublishedJson"::jsonb ->> 'Available')::boolean
                AND NOT EXISTS (
                    SELECT 1 FROM jsonb_array_elements("PublishedJson"::jsonb -> 'Options') AS g
                    WHERE NOT EXISTS (
                        SELECT 1 FROM jsonb_array_elements(g -> 'Values') AS v
                        WHERE (v ->> 'Available')::boolean))
            WHERE "PublishedJson" IS NOT NULL;
            """);
}
