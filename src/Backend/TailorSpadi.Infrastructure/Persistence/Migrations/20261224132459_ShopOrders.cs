using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorSpadi.Infrastructure.Persistence.Migrations;
/// <inheritdoc />
public partial class ShopOrders : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ShopOrders",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: true),
                WalkInId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                RequestId = table.Column<Guid>(type: "uuid", nullable: false),
                Number = table.Column<string>(type: "text", nullable: false),
                CustomerName = table.Column<string>(type: "text", nullable: false),
                Phone = table.Column<string>(type: "text", nullable: false),
                Email = table.Column<string>(type: "text", nullable: false),
                Currency = table.Column<string>(type: "text", nullable: false),
                Total = table.Column<decimal>(type: "numeric(20,2)", precision: 20, scale: 2, nullable: false),
                Quantity = table.Column<int>(type: "integer", nullable: false),
                PreferredDate = table.Column<DateOnly>(type: "date", nullable: true),
                SubmittedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                ItemsJson = table.Column<string>(type: "jsonb", nullable: false),
                Status = table.Column<string>(type: "text", nullable: false),
                ReviewedBy = table.Column<Guid>(type: "uuid", nullable: true),
                ReviewedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                DeclineReason = table.Column<string>(type: "text", nullable: true),
                CompletionDates = table.Column<DateOnly[]>(type: "date[]", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ShopOrders", x => x.Id);
                table.CheckConstraint("CK_ShopOrders_Customer", "(\"UserId\" IS NULL) <> (\"WalkInId\" IS NULL)");
                table.ForeignKey(
                    name: "FK_ShopOrders_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ShopOrders_TenantId_CreatedBy_RequestId",
            table: "ShopOrders",
            columns: new[] { "TenantId", "CreatedBy", "RequestId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ShopOrders_TenantId_Number",
            table: "ShopOrders",
            columns: new[] { "TenantId", "Number" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ShopOrders_TenantId_SubmittedAtUtc",
            table: "ShopOrders",
            columns: new[] { "TenantId", "SubmittedAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_ShopOrders_TenantId_UserId_SubmittedAtUtc",
            table: "ShopOrders",
            columns: new[] { "TenantId", "UserId", "SubmittedAtUtc" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ShopOrders");
    }
}
