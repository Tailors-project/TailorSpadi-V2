using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorSpadi.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class StaffAccess : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "StaffRolesJson",
            table: "Tenants",
            type: "text",
            nullable: false,
            defaultValue: "[]");

        migrationBuilder.AddColumn<string[]>(
            name: "Grants",
            table: "StaffEmployments",
            type: "text[]",
            nullable: false,
            defaultValue: new string[0]);

        migrationBuilder.AddColumn<string[]>(
            name: "Restrictions",
            table: "StaffEmployments",
            type: "text[]",
            nullable: false,
            defaultValue: new string[0]);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "StaffRolesJson",
            table: "Tenants");

        migrationBuilder.DropColumn(
            name: "Grants",
            table: "StaffEmployments");

        migrationBuilder.DropColumn(
            name: "Restrictions",
            table: "StaffEmployments");
    }
}
