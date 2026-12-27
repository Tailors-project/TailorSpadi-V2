using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorSpadi.Infrastructure.Persistence.Migrations;
/// <inheritdoc />
public partial class CustomWorkAndChanges : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "ChangesJson",
            table: "ShopOrders",
            type: "text",
            nullable: false,
            defaultValue: "{}");

        migrationBuilder.CreateTable(
            name: "DesignRequests",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                RequestId = table.Column<Guid>(type: "uuid", nullable: false),
                CustomerName = table.Column<string>(type: "text", nullable: false),
                Name = table.Column<string>(type: "text", nullable: false),
                DesignJson = table.Column<string>(type: "jsonb", nullable: false),
                PreferredDate = table.Column<DateOnly>(type: "date", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                Revision = table.Column<int>(type: "integer", nullable: false),
                QuotesJson = table.Column<string>(type: "jsonb", nullable: false),
                OrderId = table.Column<Guid>(type: "uuid", nullable: true),
                ExpiresAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                RespondedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DesignRequests", x => x.Id);
                table.ForeignKey(
                    name: "FK_DesignRequests_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_DesignRequests_TenantId_CreatedAtUtc",
            table: "DesignRequests",
            columns: new[] { "TenantId", "CreatedAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_DesignRequests_TenantId_UserId_RequestId",
            table: "DesignRequests",
            columns: new[] { "TenantId", "UserId", "RequestId" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "DesignRequests");

        migrationBuilder.DropColumn(
            name: "ChangesJson",
            table: "ShopOrders");
    }
}
