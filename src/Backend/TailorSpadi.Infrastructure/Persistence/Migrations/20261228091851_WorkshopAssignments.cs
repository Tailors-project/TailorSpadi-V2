using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorSpadi.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class WorkshopAssignments : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "WorkJson",
            table: "ShopOrders",
            type: "text",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "WorkJson",
            table: "ShopOrders");
    }
}
