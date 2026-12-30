using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorSpadi.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class StorageVerification : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid[]>(
            name: "MissingImages",
            table: "Tenants",
            type: "uuid[]",
            nullable: false,
            defaultValue: Array.Empty<Guid>());

        migrationBuilder.AddColumn<DateTime>(
            name: "StorageCheckedAtUtc",
            table: "Tenants",
            type: "timestamp with time zone",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "MissingImages",
            table: "Tenants");

        migrationBuilder.DropColumn(
            name: "StorageCheckedAtUtc",
            table: "Tenants");
    }
}
