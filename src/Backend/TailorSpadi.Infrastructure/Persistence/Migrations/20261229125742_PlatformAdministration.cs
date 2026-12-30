using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorSpadi.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class PlatformAdministration : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "AdminRole",
            table: "Users",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "ArchivedAtUtc",
            table: "Users",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.Sql("""UPDATE "Users" SET "AdminRole" = 0 WHERE "IsPlatformAdmin";""");

        migrationBuilder.CreateTable(
            name: "AdminInvitations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Email = table.Column<string>(type: "text", nullable: false),
                NormalizedEmail = table.Column<string>(type: "text", nullable: false),
                Role = table.Column<int>(type: "integer", nullable: false),
                TokenHash = table.Column<string>(type: "text", nullable: false),
                ExpiresAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                ClosedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AdminInvitations", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_AdminInvitations_NormalizedEmail",
            table: "AdminInvitations",
            column: "NormalizedEmail",
            unique: true,
            filter: "\"ClosedAtUtc\" IS NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "AdminInvitations");

        migrationBuilder.DropColumn(
            name: "AdminRole",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "ArchivedAtUtc",
            table: "Users");
    }
}
